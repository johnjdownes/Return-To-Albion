using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using GdUnit4;
using Refii.Core;
using Refii.Launcher.Core;
using static GdUnit4.Assertions;

namespace Refii.Tests.Launcher;

/// <summary>The File menu's "Save Test Report": what goes in, what stays out, and that nothing in it names the player.</summary>
[TestSuite]
public class TestReportTests
{
	private const string Home = @"C:\Users\Zoë Player";

	private static string App()
	{
		string root = Path.Combine(TestTemp.Root, "test-report-" + Guid.NewGuid().ToString("N"));
		void Put(string name, string text)
		{
			string path = Path.Combine(root, name);
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			File.WriteAllText(path, text);
		}

		Put("logs/refii-launcher.log", "started in C:\\Users\\Zoë Player\\Games, c:/users/zoë player/games, C:\\\\Users\\\\Zoë Player\\\\Games é\n");
		Put("logs/Fable2/godot.log", "game");
		Put("logs/Fable2/refii_001.log.1", "guest");
		Put("logs/Fable2/surfaces.txt", "steel");
		Put("logs/Fable2/hang.dmp", "memory");
		Put("logs/old-report.zip", "zip");
		Put("logs/Fable3/godot.log", "game 3");
		Put("refii.toml", "vsync = true\nrexnet_display_name = \"Zoe\"\nmsaa = 0\n");
		Put("refii.surfaces.txt", "a = metal");
		Put("benchmarks/run.json", "{}");
		Put("assets/saves/default/hero.sav", "save");
		Put("user/godot.log", "launcher");
		Put("notes.txt", "mine");
		return root;
	}

	private static string Read(ZipArchive zip, string name)
	{
		using var reader = new StreamReader(zip.GetEntry(name)!.Open(), Encoding.UTF8);
		return reader.ReadToEnd();
	}

	/// <summary>Logs, settings, surface lists and results of both games go in; saves, dumps and other files do not.</summary>
	[TestCase]
	public void HoldsWhatATestNeedsAndNothingPrivate()
	{
		string root = App();
		string path = TestReport.Write(root, Path.Combine(root, "user"), Path.Combine(root, "logs"), $"Folder {Home}\\x", Home, new DateTime(2026, 12, 24, 9, 5, 7));
		AssertThat(Path.GetFileName(path)).IsEqual("refii-test-report-2026-12-24_09-05-07.zip");

		using ZipArchive zip = ZipFile.OpenRead(path);
		AssertThat(zip.Entries.Select(entry => entry.FullName).OrderBy(name => name, StringComparer.Ordinal).ToArray()).IsEqual(new[]
		{
			"benchmarks/run.json", "launcher/godot.log", "logs/Fable2/godot.log", "logs/Fable2/refii_001.log.1", "logs/Fable2/surfaces.txt",
			"logs/Fable3/godot.log", "logs/refii-launcher.log", "refii.surfaces.txt", "refii.toml", "system.txt",
		});
		AssertThat(Read(zip, "system.txt")).IsEqual(@"Folder ~\x");
		AssertThat(Read(zip, "logs/refii-launcher.log")).IsEqual("started in ~\\Games, ~/games, ~\\\\Games é\n");
		AssertThat(Read(zip, "refii.toml")).IsEqual("vsync = true\nrexnet_display_name = \"\"\nmsaa = 0\n");
	}

	/// <summary>Only the newest logs of a folder go in, and a log that is still being written does not stop the report.</summary>
	[TestCase]
	public void TakesTheNewestLogsEvenWhileTheyAreWritten()
	{
		string root = App();
		for (int i = 0; i < TestReport.NewestKept + 3; i++)
		{
			string log = Path.Combine(root, "logs", "Fable3", $"refiii_{i:000}.log");
			File.WriteAllText(log, "x");
			File.SetLastWriteTimeUtc(log, new DateTime(2030, 1, 1).AddMinutes(i));
		}

		using var open = new FileStream(Path.Combine(root, "logs", "Fable2", "godot.log"), FileMode.Append, FileAccess.Write, FileShare.Read);
		using ZipArchive zip = ZipFile.OpenRead(TestReport.Write(root, Path.Combine(root, "none"), Path.Combine(root, "logs"), "", "", DateTime.Now));
		string[] newest = zip.Entries.Select(entry => entry.FullName).Where(name => name.StartsWith("logs/Fable3/", StringComparison.Ordinal)).ToArray();
		AssertThat(newest.Length).IsEqual(TestReport.NewestKept);
		AssertThat(newest[0]).IsEqual($"logs/Fable3/refiii_{TestReport.NewestKept + 2:000}.log");
		AssertThat(Read(zip, "logs/Fable2/godot.log")).IsEqual("game");
	}

	/// <summary>A very long log keeps its start and its end, cut at whole lines.</summary>
	[TestCase]
	public void ALongLogKeepsBothEnds()
	{
		string path = Path.Combine(App(), "logs", "long.log");
		File.WriteAllText(path, "first\nsecond\nthird\nfourth\nfifth\n");
		AssertThat(Encoding.UTF8.GetString(TestReport.ReadEnds(path, 9, 9))).IsEqual("first\n... the middle of this file was left out ...\nfifth\n");
		AssertThat(TestReport.ReadEnds(path, 100, 100).Length).IsEqual(32);
	}

	/// <summary>A folder that is a whole drive, or not known, replaces nothing.</summary>
	[TestCase]
	public void AnUnknownHomeReplacesNothing()
	{
		AssertThat(TestReport.WithoutHome(@"C:\Games", @"C:\")).IsEqual(@"C:\Games");
		AssertThat(TestReport.WithoutHome("/root/x", "/")).IsEqual("/root/x");
		AssertThat(TestReport.WithoutHome("/root/x", "")).IsEqual("/root/x");
	}

	/// <summary>Non-ASCII home names match case-insensitively in UTF-8 logs, and binary rotated suffixes stay out.</summary>
	[TestCase]
	public void ScrubsUnicodeCaseAndSkipsNonNumericRotatedLogs()
	{
		string root = App();
		File.WriteAllText(Path.Combine(root, "logs", "Fable2", "unicode.log"), @"path c:\users\élodie\Games\x");
		File.WriteAllText(Path.Combine(root, "logs", "Fable2", "crash.log.dmp"), "dump");
		File.WriteAllText(Path.Combine(root, "logs", "Fable2", "old.txt.zip"), "zip");
		DateTime when = new(2026, 12, 24, 10, 0, 0);
		string first = TestReport.Write(root, Path.Combine(root, "none"), Path.Combine(root, "logs"), "", @"C:\Users\Élodie", when);
		string second = TestReport.Write(root, Path.Combine(root, "none"), Path.Combine(root, "logs"), "", @"C:\Users\Élodie", when);
		AssertThat(Path.GetFileName(second)).IsEqual("refii-test-report-2026-12-24_10-00-00-2.zip");

		using ZipArchive zip = ZipFile.OpenRead(first);
		AssertThat(Read(zip, "logs/Fable2/unicode.log")).IsEqual(@"path ~\Games\x");
		AssertThat(zip.GetEntry("logs/Fable2/crash.log.dmp")).IsNull();
		AssertThat(zip.GetEntry("logs/Fable2/old.txt.zip")).IsNull();
		AssertThat(zip.GetEntry("logs/Fable2/refii_001.log.1")).IsNotNull();
	}

	/// <summary>Single-line files without newlines keep their start chunk, and display name scrubbing handles CRLF and casing.</summary>
	[TestCase]
	public void KeepsSingleLineStartAndScrubsCrlfDisplayName()
	{
		string path = Path.Combine(App(), "logs", "oneline.log");
		File.WriteAllText(path, "0123456789abcdefghijklmnopqrstuvwxyz");
		AssertThat(Encoding.UTF8.GetString(TestReport.ReadEnds(path, 6, 6)))
			.IsEqual("012345... the middle of this file was left out ...\nuvwxyz");

		AssertThat(TestReport.WithoutDisplayName("REXNET_DISPLAY_NAME = \"Zoe\"\r\nrexnet_display_name_extra = \"keep\"\r\n"))
			.IsEqual("rexnet_display_name = \"\"\r\nrexnet_display_name_extra = \"keep\"\r\n");
	}
}
