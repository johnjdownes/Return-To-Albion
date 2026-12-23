using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using GdUnit4;
using Refii.Launcher.Updates;
using static GdUnit4.Assertions;

namespace Refii.Tests.Launcher;

/// <summary>
/// Delta updates: a new package's directory and hash list are read by byte ranges, and only the
/// files that differ from the install are downloaded, staged and swapped in; anything that cannot
/// be trusted falls back to the whole package.
/// </summary>
[TestSuite]
public class DeltaUpdateTests
{
    /// <summary>One file of a test package; <c>Stored</c> picks method 0 over method 8.</summary>
    private sealed record Item(string Name, byte[] Data, bool Stored = false)
    {
        public Item(string name, string text, bool Stored = false) : this(name, Encoding.UTF8.GetBytes(text), Stored) { }
    }

    /// <summary>A local zip served as ranges, counting what is asked of it.</summary>
    private sealed class FileRangeSource : IRangeSource
    {
        private readonly string _path;

        public FileRangeSource(string path) => _path = path;

        public bool RefuseRanges { get; set; }
        public long CorruptAt { get; set; } = -1;
        public int Requests { get; private set; }
        public long BytesServed { get; private set; }
        public List<(long Offset, long Length)> Ranges { get; } = new();

        /// <summary>After this many range requests, serve from <see cref="SwitchTo"/> instead: the package was re-uploaded.</summary>
        public int SwitchAfter { get; set; } = -1;
        public string? SwitchTo { get; set; }

        public Task<long?> GetLengthAsync(CancellationToken cancel) =>
            Task.FromResult<long?>(RefuseRanges ? null : new FileInfo(_path).Length);

        public Task<Stream> OpenRangeAsync(long offset, long length, CancellationToken cancel)
        {
            string path = _path;
            lock (this)
            {
                if (SwitchAfter >= 0 && SwitchTo is not null && Requests >= SwitchAfter)
                {
                    path = SwitchTo;
                }

                Requests++;
                BytesServed += length;
                Ranges.Add((offset, length));
            }

            var bytes = new byte[length];
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                file.Seek(offset, SeekOrigin.Begin);
                file.ReadExactly(bytes);
            }

            if (CorruptAt >= offset && CorruptAt < offset + length)
            {
                bytes[CorruptAt - offset] ^= 0xFF;
            }

            return Task.FromResult<Stream>(new MemoryStream(bytes));
        }
    }

    private static string NewScratch() => Path.Combine(Path.GetTempPath(), "refii-delta-" + Path.GetRandomFileName());

    private static void Clean(string scratch)
    {
        if (Directory.Exists(scratch))
        {
            Directory.Delete(scratch, recursive: true);
        }
    }

    private static string Hex(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();

    /// <summary>Writes a package under top folder <c>App/</c> and, unless asked not to, its hash list.</summary>
    private static string Package(string folder, string name, bool hashList, params Item[] items)
    {
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, name);
        using (var stream = new FileStream(path, FileMode.Create))
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
        {
            foreach (Item item in items)
            {
                ZipArchiveEntry entry = zip.CreateEntry("App/" + item.Name,
                    item.Stored ? CompressionLevel.NoCompression : CompressionLevel.Optimal);
                using Stream data = entry.Open();
                data.Write(item.Data);
            }

            if (hashList)
            {
                var list = new StringBuilder();
                foreach (Item item in items)
                {
                    list.Append(Hex(item.Data)).Append("  ").Append(item.Name).Append('\n');
                }

                using Stream data = zip.CreateEntry("App/" + PackageIntegrity.HashesName, CompressionLevel.Optimal).Open();
                data.Write(Encoding.UTF8.GetBytes(list.ToString()));
            }
        }

        return path;
    }

    private static byte[] Random(int length, int seed)
    {
        var data = new byte[length];
        new Random(seed).NextBytes(data);
        return data;
    }

    /// <summary>Puts the package in as the launcher does, then checks the install is marked checked.</summary>
    private static void InstallFull(string package, string install)
    {
        AssertThat(ReleaseInstaller.Extract(package, install)).IsEqual(string.Empty);
        AssertThat(PackageIntegrity.IsDue(install)).IsFalse();
    }

    private static string Read(string install, string relative) => File.ReadAllText(Path.Combine(install, relative));

    private static Item[] Base(string changing)
    {
        return new[]
        {
            new Item("first.txt", "first " + changing, Stored: true),
            new Item("big.bin", Random(400_000, 1), Stored: true),
            new Item("keep.txt", "keep one"),
            new Item("last.txt", "last one", Stored: true),
        };
    }

    [TestCase]
    public async Task TheDirectoryOfAZipIsReadWithoutTheZip()
    {
        string scratch = NewScratch();
        try
        {
            string zip = Package(scratch, "p.zip", true,
                new Item("stored.txt", "stored text", Stored: true), new Item("deflated.txt", new string('d', 5000)));
            var source = new FileRangeSource(zip);
            RemoteZip? remote = await RemoteZip.OpenAsync(source);

            AssertThat(remote).IsNotNull();
            AssertThat(remote!.Entries.Select(e => e.Name).ToArray()).IsEqual(
                new[] { "App/stored.txt", "App/deflated.txt", "App/" + PackageIntegrity.HashesName });
            AssertThat(remote.Entries[0].Method).IsEqual(0);
            AssertThat(remote.Entries[1].Method).IsEqual(8);
            AssertThat(remote.Entries[1].Size).IsEqual(5000L);
            AssertThat(remote.Entries[1].CompressedSize < 5000).IsTrue();
            AssertThat(remote.Entries.All(remote.CanRead)).IsTrue();

            // The extents tile the file from its start up to the directory.
            long expected = 0;
            foreach (RemoteZip.Entry entry in remote.Entries.OrderBy(e => e.LocalOffset))
            {
                AssertThat(entry.LocalOffset).IsEqual(expected);
                expected += entry.Extent;
            }

            AssertThat(expected < remote.Length).IsTrue();

            foreach ((int index, string text) in new[] { (0, "stored text"), (1, new string('d', 5000)) })
            {
                RemoteZip.Entry entry = remote.Entries[index];
                await using Stream range = await source.OpenRangeAsync(entry.LocalOffset, entry.Extent, CancellationToken.None);
                using var reader = new StreamReader(RemoteZip.OpenEntryData(range, entry));
                AssertThat(await reader.ReadToEndAsync()).IsEqual(text);
            }

            // A source that cannot serve ranges is not a zip to read in parts.
            source.RefuseRanges = true;
            AssertThat(await RemoteZip.OpenAsync(source)).IsNull();
        }
        finally
        {
            Clean(scratch);
        }
    }

    [TestCase]
    public void FoldersEmptiedByDroppedFilesArePrunedUpToTheRoot()
    {
        string scratch = NewScratch();
        try
        {
            string root = Path.Combine(scratch, "install");
            Directory.CreateDirectory(Path.Combine(root, "a", "b"));
            Directory.CreateDirectory(Path.Combine(root, "d", "e"));
            File.WriteAllText(Path.Combine(root, "d", "sibling.txt"), "kept");

            // The files themselves have already been moved aside.
            ReleaseInstaller.PruneEmptyParents(root, new[] { "a/b/c.txt", "a/b/other.txt", "d/e/f.txt", "top.txt" });

            AssertThat(Directory.Exists(Path.Combine(root, "a"))).IsFalse();
            AssertThat(Directory.Exists(Path.Combine(root, "d", "e"))).IsFalse();
            AssertThat(File.Exists(Path.Combine(root, "d", "sibling.txt"))).IsTrue();
            AssertThat(Directory.Exists(root)).IsTrue();

            // Nothing outside the root is touched, and root stays when it is left empty.
            string outside = Path.Combine(scratch, "outside", "empty");
            Directory.CreateDirectory(outside);
            File.Delete(Path.Combine(root, "d", "sibling.txt"));
            ReleaseInstaller.PruneEmptyParents(root, new[] { "../outside/empty/f.txt", "d/sibling.txt" });
            AssertThat(Directory.Exists(outside)).IsTrue();
            AssertThat(Directory.Exists(root)).IsTrue();
        }
        finally
        {
            Clean(scratch);
        }
    }

    [TestCase]
    public void AFullInstallOfAPackageWithAListIsMarkedChecked()
    {
        string scratch = NewScratch();
        try
        {
            string install = Path.Combine(scratch, "install");
            InstallFull(Package(scratch, "v1.zip", true, Base("one")), install);
            AssertThat(File.Exists(Path.Combine(ReleaseInstaller.WorkDirectory(install), PackageIntegrity.VerifiedName))).IsTrue();
            AssertThat(PackageIntegrity.IsVerified(install)).IsTrue();
        }
        finally
        {
            Clean(scratch);
        }
    }

    [TestCase]
    public async Task ADeltaFetchesOnlyWhatChangedAndLeavesTheRestAlone()
    {
        string scratch = NewScratch();
        try
        {
            string install = Path.Combine(scratch, "install");
            InstallFull(Package(scratch, "v1.zip", true, Base("one").Append(new Item("gone.txt", "gone")).ToArray()), install);
            var old = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            foreach (string kept in new[] { "big.bin", "keep.txt", "last.txt" })
            {
                File.SetLastWriteTimeUtc(Path.Combine(install, kept), old);
            }

            string v2 = Package(scratch, "v2.zip", true,
                new Item("first.txt", "first two"), new Item("big.bin", Random(400_000, 1), Stored: true),
                new Item("keep.txt", "keep one"), new Item("last.txt", "last one", Stored: true),
                new Item("added.txt", "added two"));
            var source = new FileRangeSource(v2);
            var progress = new ManagedDownloadProgress();
            string? result = await ReleaseInstaller.InstallDeltaAsync(source, install, progress);

            AssertThat(result).IsEqual(string.Empty);
            AssertThat(source.BytesServed < new FileInfo(v2).Length - 300_000).IsTrue();
            AssertThat(progress.GetNote()).Contains("Downloaded 2 changed files");
            AssertThat(progress.TotalFiles).IsEqual(3);
            AssertThat(Read(install, "first.txt")).IsEqual("first two");
            AssertThat(Read(install, "added.txt")).IsEqual("added two");
            AssertThat(File.Exists(Path.Combine(install, "gone.txt"))).IsFalse();
            foreach (string kept in new[] { "big.bin", "keep.txt", "last.txt" })
            {
                AssertThat(File.GetLastWriteTimeUtc(Path.Combine(install, kept))).IsEqual(old);
            }

            string work = ReleaseInstaller.WorkDirectory(install);
            AssertThat(File.ReadAllLines(Path.Combine(work, ReleaseInstaller.ManifestName)).OrderBy(x => x).ToArray())
                .IsEqual(new[] { "added.txt", "big.bin", "first.txt", "keep.txt", "last.txt", PackageIntegrity.HashesName });
            AssertThat(PackageIntegrity.IsDue(install)).IsFalse();
            AssertThat(PackageIntegrity.VerifyInstall(install)!.Passed).IsTrue();
            AssertThat(Directory.Exists(Path.Combine(work, "staged"))).IsFalse();
        }
        finally
        {
            Clean(scratch);
        }
    }

    /// <summary>An install of v1 and a v2 package that changes one file.</summary>
    private static (string Install, string V2, string Work) Setup(string scratch, bool v2HasList = true)
    {
        string install = Path.Combine(scratch, "install");
        InstallFull(Package(scratch, "v1.zip", true, Base("one")), install);
        string v2 = Package(scratch, "v2.zip", v2HasList, Base("two"));
        return (install, v2, ReleaseInstaller.WorkDirectory(install));
    }

    private static async Task AssertFallsBack(string install, string v2, string note, FileRangeSource? source = null)
    {
        var progress = new ManagedDownloadProgress();
        string? result = await ReleaseInstaller.InstallDeltaAsync(source ?? new FileRangeSource(v2), install, progress);
        AssertThat(result).IsNull();
        AssertThat(progress.GetNote()).Contains("Downloading the whole package: ").Contains(note);
        AssertThat(Read(install, "first.txt")).IsEqual("first one");
        AssertThat(Directory.Exists(Path.Combine(ReleaseInstaller.WorkDirectory(install), "staged"))).IsFalse();
    }

    [TestCase]
    public async Task ADeltaIsNotUsedWhenTheInstallCannotVouchForItself()
    {
        string scratch = NewScratch();
        try
        {
            (string install, string v2, string work) = Setup(scratch);
            File.Delete(Path.Combine(work, PackageIntegrity.VerifiedName));
            await AssertFallsBack(install, v2, "have not been checked");
            Clean(scratch);

            (install, v2, work) = Setup(scratch);
            File.Delete(Path.Combine(work, ReleaseInstaller.ManifestName));
            await AssertFallsBack(install, v2, "not put in place by the launcher");
            Clean(scratch);

            (install, v2, work) = Setup(scratch);
            File.Delete(Path.Combine(install, PackageIntegrity.HashesName));
            await AssertFallsBack(install, v2, "no file list");
        }
        finally
        {
            Clean(scratch);
        }
    }

    [TestCase]
    public async Task ADeltaIsNotUsedWhenThePackageCannotBeReadInParts()
    {
        string scratch = NewScratch();
        try
        {
            (string install, string v2, _) = Setup(scratch);
            await AssertFallsBack(install, v2, "read in parts", new FileRangeSource(v2) { RefuseRanges = true });
            Clean(scratch);

            (install, v2, _) = Setup(scratch, v2HasList: false);
            await AssertFallsBack(install, v2, "no file list");
        }
        finally
        {
            Clean(scratch);
        }
    }

    [TestCase]
    public async Task AFetchedFileThatDoesNotMatchItsListFallsBack()
    {
        string scratch = NewScratch();
        try
        {
            (string install, string v2, _) = Setup(scratch);
            var source = new FileRangeSource(v2);
            RemoteZip zip = (await RemoteZip.OpenAsync(source))!;
            // first.txt is Stored (see Base): a flipped byte in its data is a plain content mismatch.
            RemoteZip.Entry first = zip.Entries.First(e => e.Name == "App/first.txt");
            source.CorruptAt = first.LocalOffset + first.Extent - 2;
            await AssertFallsBack(install, v2, "did not match", source);
        }
        finally
        {
            Clean(scratch);
        }
    }

    [TestCase]
    public async Task AnEditedSdkFileIsRestoredAndAnUntouchedOneIsNotFetched()
    {
        string scratch = NewScratch();
        try
        {
            string install = Path.Combine(scratch, "install");
            Item[] Items(string changing) => new[]
            {
                new Item("first.txt", "first " + changing),
                new Item("sdk/edited.txt", "sdk original"),
                new Item("sdk/untouched.bin", Random(400_000, 2), Stored: true),
                new Item("tail.txt", "tail"),
            };

            InstallFull(Package(scratch, "v1.zip", true, Items("one")), install);
            File.WriteAllText(Path.Combine(install, "sdk", "edited.txt"), "sdk ORIGINAL");
            string v2 = Package(scratch, "v2.zip", true, Items("two"));
            var source = new FileRangeSource(v2);

            AssertThat(await ReleaseInstaller.InstallDeltaAsync(source, install, new ManagedDownloadProgress())).IsEqual(string.Empty);

            AssertThat(Read(install, "sdk/edited.txt")).IsEqual("sdk original");
            AssertThat(Read(install, "first.txt")).IsEqual("first two");
            // Fetching the 400 KB file would be one request at least that long; the directory and
            // the list's tail reads are far shorter.
            AssertThat(source.Ranges.Any(r => r.Length >= 300_000)).IsFalse();
        }
        finally
        {
            Clean(scratch);
        }
    }

    [TestCase]
    public async Task AnUnchangedFileWithAnotherSizeOnDiskIsFetchedAgain()
    {
        string scratch = NewScratch();
        try
        {
            (string install, string v2, _) = Setup(scratch);
            // Same hash in both lists, but the file is no longer what the check passed.
            File.WriteAllText(Path.Combine(install, "keep.txt"), "keep one, grown longer");

            AssertThat(await ReleaseInstaller.InstallDeltaAsync(new FileRangeSource(v2), install, new ManagedDownloadProgress()))
                .IsEqual(string.Empty);
            AssertThat(Read(install, "keep.txt")).IsEqual("keep one");
        }
        finally
        {
            Clean(scratch);
        }
    }

    [TestCase]
    public async Task APackageWhoseListNamesAFileItLacksIsNotUsedAsADelta()
    {
        string scratch = NewScratch();
        try
        {
            string install = Path.Combine(scratch, "install");
            InstallFull(Package(scratch, "v1.zip", true, Base("one")), install);
            Item[] files = Base("two");
            string list = string.Concat(files.Select(f => Hex(f.Data) + "  " + f.Name + "\n"))
                + Hex(Encoding.UTF8.GetBytes("x")) + "  ghost.txt\n";
            string v2 = Package(scratch, "v2.zip", false, files.Append(new Item(PackageIntegrity.HashesName, list)).ToArray());

            await AssertFallsBack(install, v2, "names files the package does not hold");
        }
        finally
        {
            Clean(scratch);
        }
    }

    [TestCase]
    public async Task AFileMissingFromTheInstallIsFetchedEvenWhenItsHashIsUnchanged()
    {
        string scratch = NewScratch();
        try
        {
            (string install, string v2, _) = Setup(scratch);
            File.Delete(Path.Combine(install, "keep.txt"));

            AssertThat(await ReleaseInstaller.InstallDeltaAsync(new FileRangeSource(v2), install, new ManagedDownloadProgress()))
                .IsEqual(string.Empty);
            AssertThat(Read(install, "keep.txt")).IsEqual("keep one");
            AssertThat(PackageIntegrity.VerifyInstall(install)!.Passed).IsTrue();
        }
        finally
        {
            Clean(scratch);
        }
    }

    [TestCase]
    public async Task AFailedDeltaApplyPutsBackOnlyWhatItMoved()
    {
        string scratch = NewScratch();
        try
        {
            string install = Path.Combine(scratch, "install");
            InstallFull(Package(scratch, "v1.zip", true, Base("one")), install);
            Directory.CreateDirectory(Path.Combine(install, "zz-blocked"));
            File.WriteAllText(Path.Combine(install, "zz-blocked", "keep.txt"), "the player's");
            var old = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(Path.Combine(install, "keep.txt"), old);

            string v2 = Package(scratch, "v2.zip", true, Base("two").Append(new Item("zz-blocked", "in the way")).ToArray());
            string? result = await ReleaseInstaller.InstallDeltaAsync(new FileRangeSource(v2), install, new ManagedDownloadProgress());

            AssertThat(result).Contains("previous build was put back");
            AssertThat(Read(install, "first.txt")).IsEqual("first one");
            AssertThat(Read(install, "keep.txt")).IsEqual("keep one");
            AssertThat(File.GetLastWriteTimeUtc(Path.Combine(install, "keep.txt"))).IsEqual(old);
            AssertThat(Read(install, "zz-blocked/keep.txt")).IsEqual("the player's");
            string work = ReleaseInstaller.WorkDirectory(install);
            AssertThat(File.ReadAllLines(Path.Combine(work, ReleaseInstaller.ManifestName)).Length).IsEqual(Base("one").Length + 1);
            AssertThat(File.Exists(Path.Combine(work, ReleaseInstaller.PlanName))).IsFalse();
            AssertThat(PackageIntegrity.IsDue(install)).IsFalse();
        }
        finally
        {
            Clean(scratch);
        }
    }

    [TestCase]
    public void AParallelExtractInstallsEveryFile()
    {
        string scratch = NewScratch();
        try
        {
            string install = Path.Combine(scratch, "install");
            Item[] items = Enumerable.Range(0, 80)
                .Select(i => new Item("d" + i % 7 + "/file" + i + ".txt", "content " + i + new string('x', i * 10), Stored: i % 3 == 0))
                .ToArray();
            var progress = new ManagedDownloadProgress();

            AssertThat(ReleaseInstaller.Extract(Package(scratch, "p.zip", true, items), install, progress)).IsEqual(string.Empty);

            AssertThat(progress.TotalFiles).IsEqual(81);
            AssertThat(progress.FilesExtracted).IsEqual(progress.TotalFiles);
            foreach (Item item in items)
            {
                AssertThat(File.ReadAllBytes(Path.Combine(install, item.Name))).IsEqual(item.Data);
            }

            AssertThat(PackageIntegrity.IsDue(install)).IsFalse();
        }
        finally
        {
            Clean(scratch);
        }
    }

    [TestCase]
    public void AHashListParsesAndASubsetIsCheckedAlone()
    {
        string scratch = NewScratch();
        try
        {
            string a = Hex(Encoding.UTF8.GetBytes("a"));
            string text = a + "  a.txt\r\n" + Hex(Encoding.UTF8.GetBytes("b")).ToUpperInvariant() + "  sub/b.txt\n"
                + a + "  " + PackageIntegrity.HashesName + "\nnot a line\n" + a + "  ../escape.txt\n";
            Dictionary<string, string> hashes = PackageIntegrity.ParseHashes(text);
            AssertThat(hashes.Count).IsEqual(2);
            AssertThat(hashes["a.txt"]).IsEqual(a);
            AssertThat(hashes["sub/b.txt"]).IsEqual(Hex(Encoding.UTF8.GetBytes("b")));

            Directory.CreateDirectory(Path.Combine(scratch, "sub"));
            File.WriteAllText(Path.Combine(scratch, "a.txt"), "a");
            File.WriteAllText(Path.Combine(scratch, "sub", "b.txt"), "WRONG");
            string list = Path.Combine(scratch, "list.txt");
            File.WriteAllText(list, text);

            AssertThat(PackageIntegrity.Verify(scratch, list)!.Changed.ToArray()).IsEqual(new[] { "sub/b.txt" });
            PackageIntegrity.Report onlyA = PackageIntegrity.Verify(scratch, list, new[] { "a.txt", "not-listed.txt" })!;
            AssertThat(onlyA.Passed).IsTrue();
            AssertThat(onlyA.Checked).IsEqual(1);
            AssertThat(PackageIntegrity.Verify(scratch, list, new[] { "sub/b.txt" })!.Changed.ToArray()).IsEqual(new[] { "sub/b.txt" });
            AssertThat(PackageIntegrity.Verify(scratch, list, new[] { "not-listed.txt" })).IsNull();
        }
        finally
        {
            Clean(scratch);
        }
    }

    [TestCase]
    public async Task APackageReplacedMidUpdateFallsBack()
    {
        string scratch = NewScratch();
        try
        {
            (string install, string v2, _) = Setup(scratch);
            string replaced = Package(scratch, "v2b.zip", true, Base("three!"));
            // Two reads open the directory, the third is the list; the group fetch finds another package.
            var source = new FileRangeSource(v2) { SwitchAfter = 3, SwitchTo = replaced };
            await AssertFallsBack(install, v2, "Downloading", source);
            AssertThat(PackageIntegrity.IsVerified(install)).IsTrue();
        }
        finally
        {
            Clean(scratch);
        }
    }

    /// <summary>A server for one resource that answers ranges, with switches for each way it can misbehave.</summary>
    private sealed class StubHandler : HttpMessageHandler
    {
        public byte[] Body = Enumerable.Range(0, 200).Select(i => (byte)i).ToArray();
        public string? AnswerEtag = "\"v1\"";
        public int Status = 206;
        public long? TotalOverride;
        public long? FromOverride;
        public int Truncate;
        public int FailTransport;
        public int Calls;
        public List<string> IfMatch = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            if (FailTransport > 0)
            {
                FailTransport--;
                throw new HttpRequestException("connection reset");
            }

            if (request.Headers.IfMatch.Count != 0)
            {
                IfMatch.Add(request.Headers.IfMatch.First().ToString());
            }

            long from = request.Headers.Range!.Ranges.First().From!.Value;
            long to = request.Headers.Range.Ranges.First().To!.Value;
            var response = new HttpResponseMessage((System.Net.HttpStatusCode)Status);
            if (Status == 206)
            {
                int length = (int)(to - from + 1);
                byte[] part = Body.Skip((int)from).Take(length - Truncate).ToArray();
                response.Content = new ByteArrayContent(part);
                response.Content.Headers.ContentRange = new System.Net.Http.Headers.ContentRangeHeaderValue(
                    FromOverride ?? from, (FromOverride ?? from) + length - 1, TotalOverride ?? Body.Length);
            }
            else
            {
                response.Content = new ByteArrayContent(Body);
            }

            if (AnswerEtag is not null)
            {
                response.Headers.ETag = new System.Net.Http.Headers.EntityTagHeaderValue(AnswerEtag);
            }

            return Task.FromResult(response);
        }
    }

    [TestCase]
    public async Task TheHttpSourceAcceptsOnlyTheExactRangeOfTheSamePackage()
    {
        var stub = new StubHandler();
        using var client = new HttpClient(stub);
        var source = new HttpRangeSource(client, "https://example.invalid/p.zip", 200);
        AssertThat(await source.GetLengthAsync(CancellationToken.None)).IsEqual(200L);

        await using (Stream good = await source.OpenRangeAsync(10, 20, CancellationToken.None))
        {
            var buffer = new byte[20];
            await good.ReadExactlyAsync(buffer);
            AssertThat(buffer[0]).IsEqual((byte)10);
            AssertThat(await good.ReadAsync(new byte[1])).IsEqual(0);
        }

        // The stored tag is sent as If-Match.
        AssertThat(stub.IfMatch.Last()).IsEqual("\"v1\"");

        // Each refusal is final: one request, no retry.
        async Task Refused(Action change, Action undo, string message)
        {
            change();
            int before = stub.Calls;
            bool threw = false;
            try
            {
                (await source.OpenRangeAsync(10, 20, CancellationToken.None)).Dispose();
            }
            catch (IOException exception)
            {
                threw = exception.Message.Contains(message);
            }

            undo();
            AssertThat(threw).IsTrue();
            AssertThat(stub.Calls - before).IsEqual(1);
        }

        await Refused(() => stub.Status = 200, () => stub.Status = 206, "package changed");
        await Refused(() => stub.Status = 412, () => stub.Status = 206, "package changed");
        await Refused(() => stub.Status = 404, () => stub.Status = 206, "HTTP 404");
        await Refused(() => stub.FromOverride = 11, () => stub.FromOverride = null, "wrong part");
        await Refused(() => stub.TotalOverride = 300, () => stub.TotalOverride = null, "package changed");
        await Refused(() => stub.AnswerEtag = "\"v2\"", () => stub.AnswerEtag = "\"v1\"", "package changed");

        // The listed size must match what the server reports, or the asset changed since listing.
        AssertThat(await new HttpRangeSource(client, "https://example.invalid/p.zip", 199).GetLengthAsync(CancellationToken.None)).IsNull();
        stub.Status = 200;
        AssertThat(await new HttpRangeSource(client, "https://example.invalid/p.zip", 200).GetLengthAsync(CancellationToken.None)).IsNull();
    }

    [TestCase]
    public async Task TheHttpSourceFailsOnAShortBodyAndRetriesATransportErrorOnce()
    {
        var stub = new StubHandler();
        using var client = new HttpClient(stub);
        var source = new HttpRangeSource(client, "https://example.invalid/p.zip", 0);
        await source.GetLengthAsync(CancellationToken.None);

        stub.Truncate = 5;
        bool ended = false;
        try
        {
            await using Stream bad = await source.OpenRangeAsync(0, 20, CancellationToken.None);
            await bad.ReadExactlyAsync(new byte[20]);
        }
        catch (IOException exception)
        {
            ended = exception.Message.Contains("ended early");
        }

        AssertThat(ended).IsTrue();
        stub.Truncate = 0;

        stub.Calls = 0;
        stub.FailTransport = 1;
        (await source.OpenRangeAsync(0, 20, CancellationToken.None)).Dispose();
        AssertThat(stub.Calls).IsEqual(2);

        stub.Calls = 0;
        stub.FailTransport = 2;
        bool threw = false;
        try
        {
            (await source.OpenRangeAsync(0, 20, CancellationToken.None)).Dispose();
        }
        catch (HttpRequestException)
        {
            threw = true;
        }

        AssertThat(threw).IsTrue();
        AssertThat(stub.Calls).IsEqual(2);
    }

    [TestCase]
    public void AnUnreadableEarlyEntryFailsTheExtractAndLeavesNothingStaged()
    {
        string scratch = NewScratch();
        try
        {
            string install = Path.Combine(scratch, "install");
            // Many small entries: the broken first one fails at once, and the other workers must
            // stop at their next entry instead of unpacking their whole share.
            Item[] items = Enumerable.Range(0, 4000).Select(i => new Item("f" + i + ".bin", "entry " + i, Stored: true)).ToArray();
            string zip = Package(scratch, "p.zip", true, items);
            byte[] bytes = File.ReadAllBytes(zip);
            // The first entry's local header signature: reading it fails while the directory stays readable.
            Array.Fill(bytes, (byte)0xFF, 0, 4);
            File.WriteAllBytes(zip, bytes);
            var progress = new ManagedDownloadProgress();

            string error = ReleaseInstaller.Extract(zip, install, progress);

            AssertThat(error).Contains("The app was not changed");
            AssertThat(Directory.Exists(Path.Combine(ReleaseInstaller.WorkDirectory(install), "staged"))).IsFalse();
            // Without the stop, the three other workers unpack about three quarters of the 4001 files.
            AssertThat(progress.FilesExtracted < items.Length / 4).IsTrue();
        }
        finally
        {
            Clean(scratch);
        }
    }

    [TestCase]
    public async Task DeltaPreservesUnixExecuteModeAndRejectsSymlinks()
    {
        string scratch = NewScratch();
        try
        {
            string install = Path.Combine(scratch, "install");
            string oldZip = Package(scratch, "v1.zip", true,
                new Item("bin/tool", "old-tool", Stored: true),
                new Item("keep.txt", "same", Stored: true));
            AssertThat(ReleaseInstaller.Extract(oldZip, install)).IsEqual(string.Empty);

            string newZip = Path.Combine(scratch, "v2.zip");
            byte[] newTool = Encoding.UTF8.GetBytes("new-tool");
            byte[] keepBytes = Encoding.UTF8.GetBytes("same");
            using (var stream = new FileStream(newZip, FileMode.Create))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                ZipArchiveEntry tool = zip.CreateEntry("App/bin/tool", CompressionLevel.NoCompression);
                tool.ExternalAttributes = (0x81ED << 16); // 0100755
                using (Stream s = tool.Open()) s.Write(newTool);

                ZipArchiveEntry keep = zip.CreateEntry("App/keep.txt", CompressionLevel.NoCompression);
                using (Stream s = keep.Open()) s.Write(keepBytes);

                var list = new StringBuilder();
                list.Append(Hex(newTool)).Append("  bin/tool\n");
                list.Append(Hex(keepBytes)).Append("  keep.txt\n");
                using Stream hs = zip.CreateEntry("App/" + PackageIntegrity.HashesName, CompressionLevel.Optimal).Open();
                hs.Write(Encoding.UTF8.GetBytes(list.ToString()));
            }

            // Stamp versionMadeBy high byte = 3 (Unix) on bin/tool's central directory header.
            byte[] zipBytes = File.ReadAllBytes(newZip);
            for (int i = 0; i + 46 <= zipBytes.Length; i++)
            {
                if (zipBytes[i] == 0x50 && zipBytes[i + 1] == 0x4B && zipBytes[i + 2] == 0x01 && zipBytes[i + 3] == 0x02)
                {
                    int nameLen = zipBytes[i + 28] | (zipBytes[i + 29] << 8);
                    string entryName = Encoding.UTF8.GetString(zipBytes, i + 46, nameLen);
                    if (entryName == "App/bin/tool")
                    {
                        zipBytes[i + 5] = 3; // Unix creator OS
                    }
                }
            }

            File.WriteAllBytes(newZip, zipBytes);

            string? deltaError = await ReleaseInstaller.InstallDeltaAsync(new FileRangeSource(newZip), install, null);
            AssertThat(deltaError).IsEqual(string.Empty);
            AssertThat(File.ReadAllText(Path.Combine(install, "bin/tool"))).IsEqual("new-tool");
            if (!OperatingSystem.IsWindows())
            {
                UnixFileMode mode = File.GetUnixFileMode(Path.Combine(install, "bin/tool"));
                AssertThat((mode & UnixFileMode.UserExecute) != 0).IsTrue();
            }

            // A Unix symlink entry (0120777 = 0xA1FF) must be rejected so delta falls back to full extract.
            for (int i = 0; i + 46 <= zipBytes.Length; i++)
            {
                if (zipBytes[i] == 0x50 && zipBytes[i + 1] == 0x4B && zipBytes[i + 2] == 0x01 && zipBytes[i + 3] == 0x02)
                {
                    int nameLen = zipBytes[i + 28] | (zipBytes[i + 29] << 8);
                    string entryName = Encoding.UTF8.GetString(zipBytes, i + 46, nameLen);
                    if (entryName == "App/bin/tool")
                    {
                        zipBytes[i + 40] = 0xFF;
                        zipBytes[i + 41] = 0xA1;
                    }
                }
            }

            string symlinkZip = Path.Combine(scratch, "v2-symlink.zip");
            File.WriteAllBytes(symlinkZip, zipBytes);
            DeltaUpdate.Result symlinkResult = await DeltaUpdate.StageAsync(new FileRangeSource(symlinkZip), install, null);
            AssertThat(symlinkResult.Staged).IsNull();
        }
        finally
        {
            Clean(scratch);
        }
    }

    [TestCase]
    public async Task DeltaRejectsCorruptedSdkFileAndEmptyHashList()
    {
        string scratch = NewScratch();
        try
        {
            string install = Path.Combine(scratch, "install");
            string oldZip = Package(scratch, "v1.zip", true,
                new Item("sdk/project.csproj", "old-sdk", Stored: true),
                new Item("keep.txt", "same", Stored: true));
            AssertThat(ReleaseInstaller.Extract(oldZip, install)).IsEqual(string.Empty);

            // Corrupt the newly staged sdk/ file in transit: delta must catch it (checkEditable: true).
            string newZip = Package(scratch, "v2.zip", true,
                new Item("sdk/project.csproj", "new-sdk-payload", Stored: true),
                new Item("keep.txt", "same", Stored: true));
            byte[] newBytes = File.ReadAllBytes(newZip);
            // Latin1: one character a byte, whatever the time and checksum in the header look like.
            int payloadAt = Encoding.Latin1.GetString(newBytes).IndexOf("new-sdk-payload", StringComparison.Ordinal);
            AssertThat(payloadAt).IsGreater(-1);
            var corruptSource = new FileRangeSource(newZip) { CorruptAt = payloadAt };
            DeltaUpdate.Result corruptResult = await DeltaUpdate.StageAsync(corruptSource, install, null);
            AssertThat(corruptResult.Staged).IsNull();

            // An empty package-hashes.txt must fall back instead of passing verification with null report.
            string emptyListZip = Path.Combine(scratch, "empty-list.zip");
            using (var stream = new FileStream(emptyListZip, FileMode.Create))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                using (Stream s = zip.CreateEntry("App/keep.txt", CompressionLevel.NoCompression).Open())
                    s.Write(Encoding.UTF8.GetBytes("tampered"));
                using (Stream hs = zip.CreateEntry("App/" + PackageIntegrity.HashesName, CompressionLevel.NoCompression).Open())
                    hs.Write(Array.Empty<byte>());
            }

            DeltaUpdate.Result emptyResult = await DeltaUpdate.StageAsync(new FileRangeSource(emptyListZip), install, null);
            AssertThat(emptyResult.Staged).IsNull();
        }
        finally
        {
            Clean(scratch);
        }
    }

    [TestCase]
    public async Task RemoteZipHandlesEocdSignatureInArchiveComment()
    {
        string scratch = NewScratch();
        try
        {
            string zipPath = Package(scratch, "comment.zip", true, new Item("a.txt", "hello", Stored: true));
            byte[] bytes = File.ReadAllBytes(zipPath);
            // Append an archive comment containing the 4-byte EOCD signature 50 4B 05 06.
            byte[] comment = new byte[] { 0x50, 0x4B, 0x05, 0x06, (byte)'x', (byte)'y' };
            int eocd = bytes.Length - 22;
            bytes[eocd + 20] = (byte)(comment.Length & 0xFF);
            bytes[eocd + 21] = (byte)(comment.Length >> 8);
            byte[] withComment = bytes.Concat(comment).ToArray();
            string commentedPath = Path.Combine(scratch, "commented.zip");
            File.WriteAllBytes(commentedPath, withComment);

            RemoteZip? parsed = await RemoteZip.OpenAsync(new FileRangeSource(commentedPath));
            AssertThat(parsed).IsNotNull();
            AssertThat(parsed!.Entries.Count).IsEqual(2);
        }
        finally
        {
            Clean(scratch);
        }
    }

    [TestCase]
    public void SafePathRejectsRootedPaths()
    {
        AssertThat(Refii.Launcher.Core.SafePath.IsSafeRelativePath("/etc/passwd", out _)).IsFalse();
        AssertThat(Refii.Launcher.Core.SafePath.IsSafeRelativePath("\\Windows\\System32\\cmd.exe", out _)).IsFalse();
        AssertThat(Refii.Launcher.Core.SafePath.IsSafeRelativePath("a/b/c.txt", out _)).IsTrue();
    }
}
