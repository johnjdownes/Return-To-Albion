namespace Refii.Tests.Launcher;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Core;
using Refii.Launcher;
using Refii.Launcher.Core;
using Refii.Launcher.Install;
using Refii.Launcher.Xiso;

/// <summary>A crash is told from a normal end, play time is kept, and an install that cannot fit changes nothing.</summary>
[TestSuite]
public class GameEndAndPlayTimeTests
{
	private string _folder = string.Empty;

	/// <summary>A folder for each test.</summary>
	[BeforeTest]
	public void SetUp()
	{
		_folder = Path.Combine(Refii.Tests.TestTemp.Root, "refii_game_end_" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_folder);
	}

	/// <summary>Removes it.</summary>
	[AfterTest]
	public void TearDown() => Directory.Delete(_folder, true);

	/// <summary>Quitting, Ctrl+C and a log-off are no crash; every other code is, named after the log.</summary>
	[TestCase]
	public void OnlyARealFailureIsACrash()
	{
		AssertThat(GameEnding.CauseOf(0, "device was lost", true)).IsEqual(GameEndCause.Normal);
		AssertThat(GameEnding.CauseOf(null, "", true)).IsEqual(GameEndCause.Normal);
		AssertThat(GameEnding.CauseOf(unchecked((int)0xC000013A), "", true)).IsEqual(GameEndCause.Normal);
		AssertThat(GameEnding.CauseOf(0x40010004, "", true)).IsEqual(GameEndCause.Normal);
		AssertThat(GameEnding.CauseOf(143, "", false)).IsEqual(GameEndCause.Normal);
		AssertThat(GameEnding.CauseOf(139, "x\n" + Refii.Game.GameExit.QuittingLine + "\nhandle_crash: signal 11", false)).IsEqual(GameEndCause.Normal);

		AssertThat(GameEnding.CauseOf(unchecked((int)0xC0000005), "", true)).IsEqual(GameEndCause.Error);
		AssertThat(GameEnding.CauseOf(139, "", false)).IsEqual(GameEndCause.Error);
		AssertThat(GameEnding.CauseOf(137, "", false)).IsEqual(GameEndCause.OutOfMemory);
		AssertThat(GameEnding.CauseOf(137, "", true)).IsEqual(GameEndCause.Error);
		AssertThat(GameEnding.CauseOf(1, "Unhandled exception. System.OutOfMemoryException: x", true)).IsEqual(GameEndCause.OutOfMemory);

		const string hung = "ERROR: Direct3D 12 device was lost. This could be a driver issue. Reason: DXGI_ERROR_DEVICE_HUNG: the card did not finish.";
		const string full = "ERROR: Direct3D 12 device was lost. This could be a driver issue. Reason: E_OUTOFMEMORY: out of video memory or memory.";
		AssertThat(GameEnding.CauseOf(unchecked((int)0xC000001D), hung, true)).IsEqual(GameEndCause.GraphicsDriver);
		AssertThat(GameEnding.CauseOf(unchecked((int)0xC000001D), full, true)).IsEqual(GameEndCause.OutOfMemory);
		AssertThat(GameEnding.CauseOf(132, "Vulkan device was lost.", false)).IsEqual(GameEndCause.GraphicsDriver);

		AssertThat(GameEnding.CodeText(unchecked((int)0xC0000005))).IsEqual("0xC0000005");
		AssertThat(GameEnding.CodeText(139)).IsEqual("139");
	}

	/// <summary>Only the end of this run's own log is read.</summary>
	[TestCase]
	public void TheLogOfAnEarlierRunIsNotRead()
	{
		string log = Path.Combine(_folder, "godot.log");
		AssertThat(GameEnding.LogTail(log, DateTime.UtcNow)).IsEqual("");
		File.WriteAllText(log, new string('x', GameEnding.TailBytes) + "the end");
		string tail = GameEnding.LogTail(log, DateTime.UtcNow.AddMinutes(-1));
		AssertThat(tail.Length).IsEqual(GameEnding.TailBytes);
		AssertThat(tail.EndsWith("the end", StringComparison.Ordinal)).IsTrue();
		AssertThat(GameEnding.LogTail(log, DateTime.UtcNow.AddMinutes(1))).IsEqual("");
	}

	/// <summary>Runs add up for each game, survive a restart, and a damaged file only loses its damaged lines.</summary>
	[TestCase]
	public void PlayTimeAddsUpAndSurvivesARestart()
	{
		var start = new DateTime(2026, 5, 1, 20, 0, 0, DateTimeKind.Utc);
		var played = new PlayTime(_folder);
		AssertThat(played.Of(Engine_Title.Fable2).LastPlayedUtc is null).IsTrue();
		AssertThat(played.Add(Engine_Title.Fable2, start, start.AddMinutes(50), GameEndCause.GraphicsDriver)).IsTrue();
		AssertThat(new PlayTime(_folder).Of(Engine_Title.Fable2).GraphicsDriverStopped).IsTrue();
		played.Add(Engine_Title.Fable2, start, start.AddMinutes(25), GameEndCause.Normal);
		played.Add(Engine_Title.Fable3, start, start.AddMinutes(-5), GameEndCause.Normal);

		var again = new PlayTime(_folder);
		AssertThat(again.Of(Engine_Title.Fable2)).IsEqual(new PlayRecord(75 * 60, start.AddMinutes(25), false));
		AssertThat(again.Of(Engine_Title.Fable3).Seconds).IsEqual(0L);
		AssertThat(PlayTime.Describe(75 * 60)).IsEqual("1 h 15 min");
		AssertThat(PlayTime.Describe(59)).IsEqual("");
		AssertThat(PlayTime.Describe(120)).IsEqual("2 min");

		Dictionary<string, PlayRecord> read = PlayTime.Parse("rubbish\nfable2\t-5\t2026-05-01T20:00:00Z\nfable3\t60\t2026-05-01T20:00:00Z\r\n");
		AssertThat(read.Count).IsEqual(1);
		AssertThat(read["fable3"].Seconds).IsEqual(60L);
	}

	/// <summary>The card of a game that is ready says how long it was played.</summary>
	[TestCase]
	public void TheCardSaysThePlayTime()
	{
		AssertThat(GameLaunchDock.EvaluateCardState(Engine_Title.Fable2, true, true, false, played: "3 h 5 min").StatusText).IsEqual("Ready to play · 3 h 5 min played");
		AssertThat(GameLaunchDock.EvaluateCardState(Engine_Title.Fable2, true, true, false).StatusText).IsEqual("Ready to play");
	}

	/// <summary>The size asked for is what is not there yet, a bad image is refused, and neither check writes anything.</summary>
	[TestCase]
	public void AnInstallThatCannotFitIsRefusedBeforeItTouchesAnything()
	{
		string image = Path.Combine(_folder, "disc.iso"), game = Path.Combine(_folder, "game");
		File.WriteAllBytes(image, Image());
		AssertThat(XisoExtractor.MeasureImage(image, game, out long total, out long overwritten, out _)).IsTrue();
		AssertThat(total).IsEqual(1028L);
		AssertThat(overwritten).IsEqual(0L);
		AssertThat(Directory.Exists(game)).IsFalse();

		Directory.CreateDirectory(game);
		File.WriteAllBytes(Path.Combine(game, "default.xex"), new byte[600]);
		XisoExtractor.MeasureImage(image, game, out _, out overwritten, out _);
		AssertThat(overwritten).IsEqual(600L);

		AssertThat(InstallPipeline.InstallRefusal(image, game, null)).IsEqual("");
		AssertThat(Refii.Launcher.Updates.ReleaseInstaller.FreeBytes(Path.Combine(_folder, "not", "there", "yet")) > 0).IsTrue();
		AssertThat(InstallPipeline.InstallRefusal(image, game, InstallPipeline.InstallSpareBytes + 428)).IsEqual("");
		AssertThat(InstallPipeline.InstallRefusal(image, game, InstallPipeline.InstallSpareBytes + 427).Contains("Not enough free disk space: the game needs 2.0 GB", StringComparison.Ordinal)).IsTrue();
		File.WriteAllText(image, "not a disc");
		AssertThat(InstallPipeline.InstallRefusal(image, game, long.MaxValue).Length > 0).IsTrue();
		AssertThat(Directory.GetFileSystemEntries(game).Length).IsEqual(1);
	}

	/// <summary>A question's buttons can be read: dark text on a light button, light text on a dark one.</summary>
	[TestCase]
	public void AQuestionsButtonsCanBeRead()
	{
		AssertThat(ChoiceDialog.TextOn(LauncherTokens.Emerald, LauncherTokens.Walnut)).IsEqual(LauncherTokens.Cream);
		AssertThat(ChoiceDialog.TextOn(LauncherTokens.Parchment, LauncherTokens.Walnut)).IsEqual(LauncherTokens.Walnut);
	}

	private static byte[] Image()
	{
		byte[] data = new byte[44 * 2048];
		byte[] signature = Encoding.ASCII.GetBytes("MICROSOFT*XBOX*MEDIA");
		signature.CopyTo(data, 0x10000);
		signature.CopyTo(data, 0x107ec);
		BitConverter.GetBytes(40U).CopyTo(data, 0x10014);
		BitConverter.GetBytes(2048U).CopyTo(data, 0x10018);
		Entry(data, 40 * 2048, "default.xex", 41, 1024, false, 7);
		Entry(data, 40 * 2048 + 28, "data", 42, 2048, true, 0);
		Entry(data, 42 * 2048, "bank.bnk", 43, 4, false, 0);
		return data;
	}

	private static void Entry(byte[] data, int at, string name, uint sector, uint size, bool directory, ushort right)
	{
		BitConverter.GetBytes(right).CopyTo(data, at + 2);
		BitConverter.GetBytes(sector).CopyTo(data, at + 4);
		BitConverter.GetBytes(size).CopyTo(data, at + 8);
		data[at + 12] = directory ? (byte)0x10 : (byte)0;
		data[at + 13] = (byte)name.Length;
		Encoding.ASCII.GetBytes(name).CopyTo(data, at + 14);
	}
}
