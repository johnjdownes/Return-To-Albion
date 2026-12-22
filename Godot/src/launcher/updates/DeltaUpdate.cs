using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Refii.Launcher.Core;

namespace Refii.Launcher.Updates;

/// <summary>
/// Stages only the files of a new package that differ from the install, fetched from the
/// published zip by byte ranges.
/// </summary>
/// <remarks>
/// <para>WHY. Between consecutive builds a few dozen of ~27,000 files change. Both the old and the
/// new package ship their hash list (<see cref="PackageIntegrity.HashesName"/>), so what differs
/// is known from the list alone: the new zip's directory and list are read remotely, and only
/// the entries that differ are downloaded and unpacked.</para>
/// <para>ONLY WHEN IT CAN BE TRUSTED. The install must have passed its check against its own list
/// (otherwise "same hash in both lists" says nothing about the file on disk) and must have been
/// put there by the launcher (its record of installed files exists, so the apply knows what to
/// drop). Anything that cannot be read in parts, or fails its check, returns a reason and the
/// caller downloads the whole package: a delta problem is never a failed update.</para>
/// <para><c>sdk/</c> FILES. The file check ignores their contents because players edit them, but a
/// full update overwrites them, so a delta compares them on disk and fetches an edited one.</para>
/// </remarks>
public static class DeltaUpdate
{
	/// <summary>Neighbouring fetched entries this close together share one request; the gap is skipped.</summary>
	private const long MergeGap = 256 * 1024;

	/// <summary>A request's longest span (a single entry larger than this still goes whole), so work spreads over connections.</summary>
	private const long MaxGroup = 32L << 20;

	/// <summary>What a delta staged.</summary>
	/// <param name="PackageFiles">Every install path the new package holds, in entry order.</param>
	/// <param name="StagedFiles">The subset now under <c>cache/update/staged</c>.</param>
	/// <param name="FetchedBytes">Compressed bytes requested for the staged files.</param>
	/// <param name="PackageBytes">The whole zip's length.</param>
	public sealed record Staging(
		IReadOnlyList<string> PackageFiles, IReadOnlyList<string> StagedFiles, long FetchedBytes, long PackageBytes);

	/// <summary>Why a delta was not used, or the staging; exactly one is set.</summary>
	/// <param name="Staged">The staged files, when the delta was used.</param>
	/// <param name="NotUsed">A short reason for the log, empty when used.</param>
	public sealed record Result(Staging? Staged, string NotUsed);

	/// <summary>
	/// Stages the changed files of the package behind <paramref name="source"/> for the install at
	/// <paramref name="installRoot"/>. Updates <paramref name="progress"/>'s byte counts.
	/// </summary>
	/// <param name="source">The new package, read in ranges.</param>
	/// <param name="installRoot">The install the delta is for.</param>
	/// <param name="progress">Receives the byte counts; may be null.</param>
	/// <param name="cancel">Stops the work; the staged folder is removed and the cancellation rethrown.</param>
	/// <returns>The staging, or the reason the whole package must be downloaded instead.</returns>
	public static async Task<Result> StageAsync(
		IRangeSource source, string installRoot, ManagedDownloadProgress? progress, CancellationToken cancel = default)
	{
		string root = Path.GetFullPath(installRoot);
		string work = ReleaseInstaller.WorkDirectory(root);
		string listPath = Path.Combine(root, PackageIntegrity.HashesName);
		if (!File.Exists(listPath))
		{
			return NotUsed("this install has no file list");
		}

		if (!PackageIntegrity.IsVerified(root))
		{
			return NotUsed("this install's files have not been checked yet");
		}

		if (!File.Exists(Path.Combine(work, ReleaseInstaller.ManifestName)))
		{
			return NotUsed("this install was not put in place by the launcher");
		}

		string staged = Path.Combine(work, "staged");
		try
		{
			Result result = await StageCoreAsync(source, root, listPath, staged, progress, cancel).ConfigureAwait(false);
			if (result.Staged is null)
			{
				TryDeleteDirectory(staged);
			}

			return result;
		}
		catch (OperationCanceledException) when (cancel.IsCancellationRequested)
		{
			TryDeleteDirectory(staged);
			throw;
		}
		catch (Exception exception)
		{
			TryDeleteDirectory(staged);
			// Parallel loops wrap the cause; the cause is what the log needs.
			return NotUsed((exception is AggregateException { InnerException: { } inner } ? inner : exception).Message);
		}
	}

	private static Result NotUsed(string reason) => new(null, reason);

	private static async Task<Result> StageCoreAsync(
		IRangeSource source, string root, string listPath, string staged,
		ManagedDownloadProgress? progress, CancellationToken cancel)
	{
		RemoteZip? zip = await RemoteZip.OpenAsync(source, cancel).ConfigureAwait(false);
		if (zip is null)
		{
			return NotUsed("the package cannot be read in parts");
		}

		var packageFiles = new List<string>();
		var entryOf = new Dictionary<string, RemoteZip.Entry>(StringComparer.Ordinal);
		var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (RemoteZip.Entry entry in zip.Entries)
		{
			string relative = ReleaseInstaller.InstallPath(entry.Name);
			if (relative.Length == 0 || !seen.Add(relative))
			{
				continue;
			}

			string destination = Path.GetFullPath(Path.Combine(root, relative));
			if (!SafePath.IsSafeDestinationUnderBase(destination, root, out string unsafeReason))
			{
				return NotUsed(unsafeReason);
			}

			if (!zip.CanRead(entry))
			{
				return NotUsed("the package holds an entry that cannot be read in parts");
			}

			packageFiles.Add(relative);
			entryOf[relative] = entry;
		}

		if (!entryOf.TryGetValue(PackageIntegrity.HashesName, out RemoteZip.Entry? listEntry))
		{
			return NotUsed("the new package has no file list");
		}

		// The list is read once and its bytes are what gets staged: a second fetch could be of a
		// re-uploaded package, and the files chosen here must be judged by the list installed.
		byte[] newList = await ReadBytesAsync(source, listEntry, cancel).ConfigureAwait(false);
		TryDeleteDirectory(staged);
		Directory.CreateDirectory(staged);
		await File.WriteAllBytesAsync(Path.Combine(staged, PackageIntegrity.HashesName), newList, cancel).ConfigureAwait(false);
		Dictionary<string, string> newHashes = PackageIntegrity.ParseHashes(DecodeText(newList));
		if (newHashes.Count == 0)
		{
			return NotUsed("the new package's file list is empty");
		}

		Dictionary<string, string> oldHashes = PackageIntegrity.ParseHashes(File.ReadAllText(listPath));

		// A list naming a file the zip lacks is a broken package: the full path refuses it, and a
		// delta must not mark an install that lacks that file as checked.
		if (newHashes.Keys.Any(path => !entryOf.ContainsKey(path)))
		{
			return NotUsed("the new package's file list names files the package does not hold");
		}

		// Everything not provably identical is fetched, so a delta installs what a full update would.
		var fetch = new List<string>();
		var editable = new List<string>();
		foreach (string relative in packageFiles)
		{
			// A size that differs from the package's is a file changed since the install was
			// checked, whatever the lists say.
			var onDisk = new FileInfo(Path.Combine(root, relative));
			bool sameList = newHashes.TryGetValue(relative, out string? hash)
				&& oldHashes.TryGetValue(relative, out string? oldHash) && oldHash == hash
				&& onDisk.Exists && onDisk.Length == entryOf[relative].Size;
			if (!sameList)
			{
				fetch.Add(relative);
			}
			else if (relative.StartsWith("sdk/", StringComparison.Ordinal))
			{
				editable.Add(relative);
			}
		}

		if (editable.Count != 0)
		{
			var edited = new System.Collections.Concurrent.ConcurrentBag<string>();
			Parallel.ForEach(editable, new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = cancel }, relative =>
			{
				try
				{
					using var stream = new FileStream(Path.Combine(root, relative), FileMode.Open, FileAccess.Read,
						FileShare.Read, 1 << 16, FileOptions.SequentialScan);
					string actual = Convert.ToHexString(Refii.Core.Engine_Hash.Sha256(stream));
					if (!string.Equals(actual, newHashes[relative], StringComparison.OrdinalIgnoreCase))
					{
						edited.Add(relative);
					}
				}
				catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
				{
					edited.Add(relative);
				}
			});

			if (!edited.IsEmpty)
			{
				var set = new HashSet<string>(edited, StringComparer.Ordinal);
				fetch.AddRange(editable.Where(set.Contains));
			}
		}

		var fetchSet = new HashSet<string>(fetch, StringComparer.Ordinal);
		var stagedFiles = packageFiles.Where(fetchSet.Contains).ToList();

		long unpacked = 0;
		foreach (string relative in stagedFiles)
		{
			unpacked += entryOf[relative].Size;
		}

		string space = ReleaseInstaller.SpaceError(unpacked + ReleaseInstaller.SpaceMargin, ReleaseInstaller.FreeBytes(root));
		if (space.Length != 0)
		{
			return NotUsed(space);
		}

		// The list is already staged.
		List<List<(string Relative, RemoteZip.Entry Entry)>> groups =
			Group(stagedFiles.Where(file => file != PackageIntegrity.HashesName).ToList(), entryOf);
		long fetched = 0;
		foreach (List<(string Relative, RemoteZip.Entry Entry)> group in groups)
		{
			fetched += GroupEnd(group) - group[0].Entry.LocalOffset;
		}

		if (progress is not null)
		{
			Interlocked.Exchange(ref progress.TotalBytes, fetched);
			Interlocked.Exchange(ref progress.BytesDownloaded, 0);
		}

		await Parallel.ForEachAsync(groups, new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = cancel },
			async (group, token) => await FetchGroupAsync(source, group, staged, progress, token).ConfigureAwait(false))
			.ConfigureAwait(false);

		PackageIntegrity.Report? report = PackageIntegrity.Verify(
			staged, Path.Combine(staged, PackageIntegrity.HashesName), stagedFiles, checkEditable: true);
		bool expectsVerification = stagedFiles.Any(newHashes.ContainsKey);
		if (report is { Passed: false } || (report is null && expectsVerification))
		{
			return NotUsed("parts of the package did not match its file list");
		}

		return new Result(new Staging(packageFiles, stagedFiles, fetched, zip.Length), string.Empty);
	}

	private static long GroupEnd(List<(string Relative, RemoteZip.Entry Entry)> group)
	{
		RemoteZip.Entry last = group[^1].Entry;
		return last.LocalOffset + last.Extent;
	}

	/// <summary>Fetched entries by offset, joined into requests where they touch or sit within the merge gap.</summary>
	private static List<List<(string Relative, RemoteZip.Entry Entry)>> Group(
		List<string> files, Dictionary<string, RemoteZip.Entry> entryOf)
	{
		var groups = new List<List<(string, RemoteZip.Entry)>>();
		List<(string, RemoteZip.Entry)>? current = null;
		foreach ((string relative, RemoteZip.Entry entry) in files
			.Select(file => (file, entryOf[file])).OrderBy(pair => pair.Item2.LocalOffset))
		{
			if (current is not null
				&& entry.LocalOffset - GroupEnd(current) <= MergeGap
				&& entry.LocalOffset + entry.Extent - current[0].Item2.LocalOffset <= MaxGroup)
			{
				current.Add((relative, entry));
			}
			else
			{
				current = new List<(string, RemoteZip.Entry)> { (relative, entry) };
				groups.Add(current);
			}
		}

		return groups;
	}

	private static async Task<byte[]> ReadBytesAsync(IRangeSource source, RemoteZip.Entry entry, CancellationToken cancel)
	{
		await using Stream raw = await source.OpenRangeAsync(entry.LocalOffset, entry.Extent, cancel).ConfigureAwait(false);
		await using Stream data = await RemoteZip.OpenEntryDataAsync(raw, entry, cancel).ConfigureAwait(false);
		using var memory = new MemoryStream();
		await data.CopyToAsync(memory, cancel).ConfigureAwait(false);
		return memory.ToArray();
	}

	/// <summary>Decodes list bytes as <c>File.ReadAllText</c> does: UTF-8, a byte-order mark dropped.</summary>
	private static string DecodeText(byte[] bytes)
	{
		int skip = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
		return System.Text.Encoding.UTF8.GetString(bytes, skip, bytes.Length - skip);
	}

	private static async Task FetchGroupAsync(
		IRangeSource source, List<(string Relative, RemoteZip.Entry Entry)> group, string staged,
		ManagedDownloadProgress? progress, CancellationToken cancel)
	{
		long start = group[0].Entry.LocalOffset;
		await using Stream range = await source.OpenRangeAsync(start, GroupEnd(group) - start, cancel).ConfigureAwait(false);
		var counted = new CountingStream(range, progress);
		var scratch = new byte[1 << 16];
		foreach ((string relative, RemoteZip.Entry entry) in group)
		{
			await SkipToAsync(counted, entry.LocalOffset - start, scratch, cancel).ConfigureAwait(false);
			string target = Path.Combine(staged, relative);
			Directory.CreateDirectory(Path.GetDirectoryName(target)!);
			await using (Stream data = await RemoteZip.OpenEntryDataAsync(counted, entry, cancel).ConfigureAwait(false))
			await using (var file = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16, useAsync: true))
			{
				await data.CopyToAsync(file, 1 << 16, cancel).ConfigureAwait(false);
			}

			int permissions = entry.UnixMode & 0x1FF;
			if (!OperatingSystem.IsWindows() && permissions != 0)
			{
				File.SetUnixFileMode(target, (UnixFileMode)permissions);
			}
		}
	}

	/// <summary>Reads and drops bytes until the stream stands at <paramref name="position"/>; a stream already past it is damaged.</summary>
	private static async Task SkipToAsync(CountingStream stream, long position, byte[] scratch, CancellationToken cancel)
	{
		if (stream.Position > position)
		{
			throw new InvalidDataException("A part of the package overlaps another");
		}

		while (stream.Position < position)
		{
			int want = (int)Math.Min(scratch.Length, position - stream.Position);
			int read = await stream.ReadAsync(scratch.AsMemory(0, want), cancel).ConfigureAwait(false);
			if (read <= 0)
			{
				throw new IOException("The download ended early");
			}
		}
	}

	private static void TryDeleteDirectory(string path)
	{
		try
		{
			if (Directory.Exists(path))
			{
				Directory.Delete(path, recursive: true);
			}
		}
		catch (Exception)
		{
		}
	}

	/// <summary>Counts what is read, for the position within a range and for the progress bar.</summary>
	private sealed class CountingStream : Stream
	{
		private readonly Stream _inner;
		private readonly ManagedDownloadProgress? _progress;
		private long _position;

		public CountingStream(Stream inner, ManagedDownloadProgress? progress)
		{
			_inner = inner;
			_progress = progress;
		}

		public override bool CanRead => true;
		public override bool CanSeek => false;
		public override bool CanWrite => false;
		public override long Length => throw new NotSupportedException();
		public override long Position { get => _position; set => throw new NotSupportedException(); }
		public override void Flush() { }
		public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
		public override void SetLength(long value) => throw new NotSupportedException();
		public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

		public override int Read(byte[] buffer, int offset, int count) => Count(_inner.Read(buffer, offset, count));

		public override int Read(Span<byte> buffer) => Count(_inner.Read(buffer));

		public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
			Count(await _inner.ReadAsync(buffer, cancellationToken).ConfigureAwait(false));

		public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
			ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

		private int Count(int read)
		{
			if (read > 0)
			{
				_position += read;
				if (_progress is not null)
				{
					Interlocked.Add(ref _progress.BytesDownloaded, read);
				}
			}

			return read;
		}
	}
}
