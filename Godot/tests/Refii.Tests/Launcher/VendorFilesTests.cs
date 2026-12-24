namespace Refii.Tests.Launcher;

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using Refii.Core;
using Refii.Launcher;
using Refii.Launcher.Core;
using Refii.Launcher.Updates;
using static GdUnit4.Assertions;

/// <summary>
/// The launcher's download of NVIDIA's files: all of them or none, only the exact ones, and only from the parts of
/// the archive they lie in. A small archive on disk stands in for NVIDIA's, so nothing here needs the network.
/// </summary>
[TestSuite]
public sealed class VendorFilesTests
{
	private const string Marker = Engine_Rtx.LibraryName;

	/// <summary>An archive read in parts, as NVIDIA's is, counting what was asked for.</summary>
	private sealed class Archive(byte[] bytes) : IRangeSource
	{
		public long Served { get; private set; }

		/// <summary>Called before each part is served.</summary>
		public Action<int>? OnPart { get; set; }

		private int _parts;

		public Task<long?> GetLengthAsync(CancellationToken cancel) => Task.FromResult<long?>(bytes.Length);

		public Task<Stream> OpenRangeAsync(long offset, long length, CancellationToken cancel)
		{
			OnPart?.Invoke(_parts++);
			cancel.ThrowIfCancellationRequested();
			Served += length;
			return Task.FromResult<Stream>(new MemoryStream(bytes, (int)offset, (int)length));
		}
	}

	private static byte[] Content(string name, string salt = "")
	{
		var data = new byte[20_000];
		new Random((name + salt).Aggregate(7, (seed, c) => (seed * 31) + c)).NextBytes(data);
		return data;
	}

	private static List<VendorFile> Files() => new[] { "nvngx_dlss.dll", "sl.common.dll", Marker }
		.Select(name => new VendorFile(name, 20_000, Engine_Hash.Sha256Hex(new MemoryStream(Content(name))))).ToList();

	/// <summary>An archive like NVIDIA's: the files, a watermarked build of each beside them, and much we do not want.</summary>
	private static Archive Build(IEnumerable<VendorFile> files, string? broken = null)
	{
		using var stream = new MemoryStream();
		using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
		{
			void Add(string name, byte[] data)
			{
				using Stream entry = zip.CreateEntry(name).Open();
				entry.Write(data);
			}

			Add("docs/guide.pdf", Enumerable.Range(0, 20).SelectMany(i => Content("guide", i.ToString())).ToArray());
			foreach (VendorFile file in files)
			{
				Add("bin/x64/development/" + file.Name, Content(file.Name, "development"));
				Add("bin/x64/" + file.Name, Content(file.Name, file.Name == broken ? "broken" : ""));
			}
		}

		return new Archive(stream.ToArray());
	}

	private static async Task InFolder(Func<string, Task> test)
	{
		string folder = Path.Combine(TestTemp.Root, "dlss-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(folder);
		try
		{
			await test(folder);
		}
		finally
		{
			Directory.Delete(folder, recursive: true);
		}
	}

	private static string[] In(string folder) => Directory.GetFiles(folder).Select(path => Path.GetFileName(path)!).Order().ToArray();

	/// <summary>The right files arrive whole, without downloading the rest of the archive.</summary>
	[TestCase]
	public async Task TheFilesArriveWithoutTheRestOfTheArchive() => await InFolder(async folder =>
	{
		List<VendorFile> files = Files();
		Archive archive = Build(files);
		long done = 0, total = 0;

		AssertThat(VendorFiles.Installed(folder, files)).IsFalse();
		AssertThat(await DlssFiles.InstallAsync(archive, files, folder, (d, t) => (done, total) = (d, t), CancellationToken.None)).IsEqual(string.Empty);

		AssertThat(In(folder)).ContainsExactly(files.Select(file => file.Name).Order().ToArray());
		foreach (VendorFile file in files)
		{
			AssertThat(File.ReadAllBytes(Path.Combine(folder, file.Name)).SequenceEqual(Content(file.Name))).OverrideFailureMessage(file.Name).IsTrue();
		}

		AssertThat(VendorFiles.Installed(folder, files)).IsTrue();
		AssertThat(done).IsEqual(60_000L);
		AssertThat(total).IsEqual(60_000L);
		AssertThat(archive.Served).IsLess(200_000L);
	});

	/// <summary>One wrong file stops all of them, and what was there before stays.</summary>
	[TestCase]
	public async Task AWrongFileInstallsNothing() => await InFolder(async folder =>
	{
		List<VendorFile> files = Files();
		File.WriteAllText(Path.Combine(folder, Marker), "older");

		AssertThat(await DlssFiles.InstallAsync(Build(files, broken: "sl.common.dll"), files, folder, null, CancellationToken.None))
			.IsEqual(VendorFiles.ChangedError("NVIDIA"));
		AssertThat(await DlssFiles.InstallAsync(Build(files.Skip(1)), files, folder, null, CancellationToken.None))
			.IsEqual(VendorFiles.ChangedError("NVIDIA"));

		AssertThat(In(folder)).ContainsExactly(Marker);
		AssertThat(File.ReadAllText(Path.Combine(folder, Marker))).IsEqual("older");
		AssertThat(VendorFiles.Installed(folder, files)).IsFalse();
	});

	/// <summary>A cancelled or broken-off download leaves nothing behind.</summary>
	[TestCase]
	public async Task AStoppedDownloadLeavesNothing() => await InFolder(async folder =>
	{
		List<VendorFile> files = Files();
		using var cancel = new CancellationTokenSource();
		Archive cancelled = Build(files);
		cancelled.OnPart = part =>
		{
			if (part == 4)
			{
				cancel.Cancel();
			}
		};
		AssertThat(await DlssFiles.InstallAsync(cancelled, files, folder, null, cancel.Token)).IsEqual("The download was cancelled.");
		AssertThat(In(folder).Length).IsEqual(0);

		Archive lost = Build(files);
		lost.OnPart = part =>
		{
			if (part == 4)
			{
				throw new IOException("connection lost");
			}
		};
		AssertThat(await DlssFiles.InstallAsync(lost, files, folder, null, CancellationToken.None)).Contains("connection lost");
		AssertThat(In(folder).Length).IsEqual(0);
	});

	/// <summary>
	/// When a file cannot be replaced, as while the launcher has it loaded, the one the engine looks for is gone, so
	/// a mixed set is never used.
	/// </summary>
	[TestCase]
	public async Task AFileThatCannotBeReplacedLeavesNoSetToLoad() => await InFolder(async folder =>
	{
		List<VendorFile> files = Files();
		File.WriteAllText(Path.Combine(folder, Marker), "older");
		Directory.CreateDirectory(Path.Combine(folder, "sl.common.dll"));

		AssertThat(await DlssFiles.InstallAsync(Build(files), files, folder, null, CancellationToken.None)).StartsWith("The files could not be put in place");
		AssertThat(File.Exists(Path.Combine(folder, Marker))).IsFalse();
		AssertThat(In(folder).Any(name => name.EndsWith(VendorFiles.TempSuffix, StringComparison.Ordinal))).IsFalse();
	});

	/// <summary>The files are the ones of the release the engine is built with, and the engine's own one is placed last.</summary>
	[TestCase]
	public void TheReleaseIsTheOneTheEngineIsBuiltWith()
	{
		AssertThat(DlssFiles.All.Count).IsEqual(10);
		AssertThat(DlssFiles.All[^1].Name).IsEqual(Marker);
		foreach (VendorFile file in DlssFiles.All)
		{
			AssertThat(Regex.IsMatch(file.Sha256, "^[0-9a-f]{64}$")).OverrideFailureMessage(file.Name).IsTrue();
		}

		string? root = AppContext.BaseDirectory;
		while (root is not null && !File.Exists(Path.Combine(root, "tools", "godot-engine", "build.py")))
		{
			root = Path.GetDirectoryName(root);
		}

		AssertThat(root).IsNotNull();
		AssertThat(File.ReadAllText(Path.Combine(root!, "tools", "godot-engine", "build.py"))).Contains(DlssFiles.ArchiveUrl);
	}

	/// <summary>AMD's two files come one by one: a wrong one places nothing, right ones are placed with the loader last.</summary>
	[TestCase]
	public async Task AmdFilesArePlacedTogetherOrNotAtAll() => await InFolder(async folder =>
	{
		byte[][] data = [[1, 2, 3], [4, 5]];
		VendorFile[] files = data.Select((bytes, i) =>
			new VendorFile(FsrFiles.All[i].Name, bytes.Length, System.Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)))).ToArray();
		Task<Stream> Open(string name, CancellationToken cancel) => Task.FromResult<Stream>(new MemoryStream(data[name == files[0].Name ? 0 : 1]));

		AssertThat(await FsrFiles.InstallAsync(Open, files, folder, null, CancellationToken.None)).IsEqual(string.Empty);
		AssertThat(VendorFiles.Installed(folder, files)).IsTrue();
		AssertThat(File.ReadAllBytes(Path.Combine(folder, Refii.Core.Engine_Rtx.FsrLibraryName))).IsEqual(data[1]);
		File.Delete(Path.Combine(folder, files[1].Name));
		data[1] = [4, 6];
		AssertThat(await FsrFiles.InstallAsync(Open, files, folder, null, CancellationToken.None)).IsEqual(VendorFiles.ChangedError("AMD"));
		AssertThat(Directory.GetFiles(folder).Select(Path.GetFileName).ToArray()).IsEqual(new[] { files[0].Name });

		AssertThat(FsrFiles.All[^1].Name).IsEqual(Refii.Core.Engine_Rtx.FsrLibraryName);
		AssertThat(FsrFiles.All.Sum(file => file.Size) / 1_000_000).IsEqual(FsrFiles.DownloadMegabytes - 1L);
	});

	/// <summary>The dialog runs the download, shows a failure, lets the player try again, and says when it is done.</summary>
	[TestCase, RequireGodotRuntime]
	public async Task TheDialogInstallsAndSaysSo()
	{
		var tree = (SceneTree)Engine.GetMainLoop();
		int installed = 0;
		var results = new Queue<string>(["No connection.", string.Empty]);
		var dialog = new VendorFilesDialog(VendorFiles.Dlss, SmartStyle.FromTheme(Colors.White, Colors.Black), null, 16, () => installed++)
		{
			Directory = "somewhere",
			Install = (_, progress, _) =>
			{
				progress?.Invoke(50, 100);
				return Task.FromResult(results.Dequeue());
			},
		};
		tree.Root.AddChild(dialog);
		try
		{
			async Task<string> PressAsync(string button)
			{
				Buttons(dialog).First(b => b.Visible && b.Text == button).EmitSignal(BaseButton.SignalName.Pressed);
				for (int i = 0; i < 200 && Buttons(dialog).Any(b => b.Disabled); i++)
				{
					await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
				}

				return string.Join("\n", dialog.FindChildren("*", nameof(Label), owned: false).Cast<Label>().Select(label => label.Text));
			}

			AssertThat(await PressAsync("Download and Install")).Contains("No connection.");
			AssertThat(installed).IsEqual(0);
			AssertThat(await PressAsync("Try Again")).Contains("Installed.");
			AssertThat(installed).IsEqual(1);

			await PressAsync("Done");
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			AssertThat(GodotObject.IsInstanceValid(dialog)).IsFalse();
		}
		finally
		{
			if (GodotObject.IsInstanceValid(dialog))
			{
				dialog.QueueFree();
			}
		}
	}

	private static IEnumerable<Button> Buttons(Node dialog) => dialog.FindChildren("*", nameof(Button), owned: false).Cast<Button>();
}
