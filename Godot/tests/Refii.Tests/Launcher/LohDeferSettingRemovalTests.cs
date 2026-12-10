namespace Refii.Tests.Launcher;

using System;
using System.Collections.Generic;
using System.IO;
using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Core;
using Refii.Launcher.Core;

/// <summary>
/// Step 6C (approved 9 Dec 2026): <c>loh_compaction_defer_seconds</c> was removed because nothing read it. A
/// player's file written before the removal still holds the line; it must load, save after a change, and
/// save again, with no error, the removed key left as the file had it (unknown keys are kept as they stand)
/// and every other value intact.
/// </summary>
[TestSuite]
public class LohDeferSettingRemovalTests
{
	private string _tempDir = string.Empty;
	private Engine_Title _savedActive = Engine_Title.Fable2;

	[BeforeTest]
	public void SetUp()
	{
		_savedActive = Engine_Title.Active;
		Engine_Title.Active = Engine_Title.Fable2;
		_tempDir = Path.Combine(Refii.Tests.TestTemp.Root, "refii_loh_defer_" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_tempDir);
	}

	[AfterTest]
	public void TearDown()
	{
		Engine_Title.Active = _savedActive;
		RuntimeCVarSet.Refresh();
		if (_tempDir.Length != 0 && Directory.Exists(_tempDir))
		{
			try
			{
				Directory.Delete(_tempDir, recursive: true);
			}
			catch (Exception)
			{
			}
		}
	}

	[TestCase]
	public void AnOldFileHoldingTheRemovedKeyLoadsAndSaves()
	{
		string f2Path = Path.Combine(_tempDir, "refii.toml");
		string f3Path = Path.Combine(_tempDir, "refiii.toml");
		File.WriteAllText(f2Path,
			"# Engine & Streaming Internals\n" +
			"loh_compaction_defer_seconds = 30\n" +
			"max_fps = 60\n" +
			"display_resolution = \"1920x1080\"\n");
		File.WriteAllText(f3Path, "max_fps = 60\n");

		var model = new RuntimeSettingsModel();
		model.ReloadFromPaths(f2Path, f3Path, ensureDefaults: false);
		AssertThat(model.Values["max_fps"]).IsEqual("60");

		model.Values["max_fps"] = "120";
		model.Save();
		SortedDictionary<string, string> saved = RuntimeConfig.ReadValues(f2Path);
		AssertThat(saved["max_fps"]).IsEqual("120");
		AssertThat(saved["display_resolution"]).IsEqual("1920x1080");
		AssertThat(saved["loh_compaction_defer_seconds"]).IsEqual("30");

		// RuntimeConfig.ReadValues is also the game's reader (Engine_RefiiConfig.Read), so the game takes it too.

		// A second load, with the defaults pass a launch runs, and a second save are as quiet.
		var again = new RuntimeSettingsModel();
		again.ReloadFromPaths(f2Path, f3Path, ensureDefaults: true);
		again.Values["max_fps"] = "144";
		again.Save();
		AssertThat(RuntimeConfig.ReadValues(f2Path)["max_fps"]).IsEqual("144");
	}
}
