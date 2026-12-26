namespace Refii.Tests.Launcher;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Core;
using Refii.Launcher.Core;

/// <summary>Settings can be taken back, listed when changed, and carried in a file that holds nothing private.</summary>
[TestSuite]
public class SettingsUndoAndFileTests
{
	private string _folder = string.Empty;
	private long _now;
	private Engine_Title _active = Engine_Title.Fable2;

	/// <summary>A folder with fresh settings files for each test.</summary>
	[BeforeTest]
	public void SetUp()
	{
		_active = Engine_Title.Active;
		_folder = Path.Combine(Refii.Tests.TestTemp.Root, "refii_settings_undo_" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_folder);
	}

	/// <summary>Puts everything back.</summary>
	[AfterTest]
	public void TearDown()
	{
		SettingMetadata.CapabilitiesOverride = null;
		Engine_Title.Active = _active;
		RuntimeCVarSet.Refresh();
		Directory.Delete(_folder, true);
	}

	private RuntimeSettingsModel Model()
	{
		SettingMetadata.CapabilitiesOverride = SettingMetadata.DesktopForwardPlus;
		var model = new RuntimeSettingsModel { Clock = () => _now += 1000 };
		model.ReloadFromPaths(Path.Combine(_folder, "refii.toml"), Path.Combine(_folder, "refiii.toml"), ensureDefaults: false);
		foreach (RuntimeCVarDefinition definition in RuntimeCVarSet.All)
		{
			model.Values.TryAdd(definition.Name, definition.DefaultValue);
		}

		model.Save();
		model.ReloadFromPaths(Path.Combine(_folder, "refii.toml"), Path.Combine(_folder, "refiii.toml"), ensureDefaults: false);
		return model;
	}

	private static void Set(RuntimeSettingsModel model, string key, string value)
	{
		model.Values[key] = value;
		model.RefreshGraphicsPreset(key);
		model.Save();
	}

	/// <summary>Changes come back one at a time, newest first; a slider's steps are one change; the file follows.</summary>
	[TestCase]
	public void ChangesComeBackOneByOne()
	{
		RuntimeSettingsModel model = Model();
		AssertThat(model.UndoKeys.Count).IsEqual(0);
		string bloom = model.Values["bloom_scale"], fps = model.Values["max_fps"];
		Set(model, "bloom_scale", "0.3");
		Set(model, "bloom_scale", "0.4");
		Set(model, "max_fps", "77");
		AssertThat(model.UndoKeys.Single()).IsEqual("max_fps");

		model.Undo();
		AssertThat(model.Values["max_fps"]).IsEqual(fps);
		AssertThat(model.Values["bloom_scale"]).IsEqual("0.4");
		model.Undo();
		AssertThat(model.Values["bloom_scale"]).IsEqual(bloom);
		AssertThat(GraphicsPresets.SameValue(RuntimeConfig.ReadValues(Path.Combine(_folder, "refii.toml"))["bloom_scale"], bloom)).IsTrue();
		AssertThat(model.UndoKeys.Count).IsEqual(0);
		AssertThat(model.Undo().Count).IsEqual(0);
	}

	/// <summary>A preset, or several settings set together, is one change, and the preset's name comes back with it.</summary>
	[TestCase]
	public void APresetIsOneChange()
	{
		RuntimeSettingsModel model = Model();
		model.ApplyGraphicsPreset(GraphicsPresets.Balanced);
		model.Save();
		var before = new Dictionary<string, string>(model.Values);
		model.ApplyGraphicsPreset(GraphicsPresets.High);
		model.Save();
		AssertThat(model.UndoKeys.Count > 1).IsTrue();
		model.Undo();
		AssertThat(before.Where(pair => !GraphicsPresets.SameValue(model.Values[pair.Key], pair.Value)).Select(pair => pair.Key).ToList()).IsEmpty();

		model.Apply(new Dictionary<string, string> { ["bloom_scale"] = "0.3", ["max_fps"] = "77" });
		AssertThat(model.UndoKeys.Count).IsEqual(2);
	}

	/// <summary>Settings saved in the same moment, as when a clash changes a second one, are one change; a change put back by hand is none.</summary>
	[TestCase]
	public void SavesOfTheSameMomentAreOneChange()
	{
		RuntimeSettingsModel model = Model();
		string fps = model.Values["max_fps"];
		model.Clock = () => _now;
		_now += 1000;
		Set(model, "bloom_scale", "0.3");
		Set(model, "max_fps", "77");
		AssertThat(model.UndoKeys.Count).IsEqual(2);
		_now += 1000;
		model.Undo();
		AssertThat(model.UndoKeys.Count).IsEqual(0);

		_now += 1000;
		Set(model, "max_fps", "88");
		_now += 1000;
		Set(model, "max_fps", fps);
		AssertThat(model.UndoKeys.Count).IsEqual(0);
	}

	/// <summary>The list of changed settings holds what differs from the preset and nothing else.</summary>
	[TestCase]
	public void TheListOfChangedSettingsHoldsWhatDiffers()
	{
		RuntimeSettingsModel model = Model();
		model.ApplyGraphicsPreset(GraphicsPresets.High);
		model.ResetAllToDefaults();
		AssertThat(model.ChangedByPlayer(false).SelectMany(group => group.Rows).Select(row => row.Name).ToList()).IsEmpty();
		Set(model, "bloom_scale", "0.3");
		AssertThat(model.ChangedByPlayer(false).SelectMany(group => group.Rows).Single().Name).IsEqual("bloom_scale");
	}

	/// <summary>What goes into the file comes out of it, without folders, names or anything else of one PC.</summary>
	[TestCase]
	public void TheFileCarriesSettingsAndNothingPrivate()
	{
		RuntimeSettingsModel model = Model();
		model.Values["bloom_scale"] = "0.3";
		model.Values["key_sprint"] = "Shift,V";
		model.Values["display_resolution"] = "2560x1440";
		foreach (RuntimeCVarDefinition definition in RuntimeCVarSet.All.Where(d => d.Type == RuntimeCVarType.String && !SettingsFile.Holds(d)))
		{
			model.Values[definition.Name] = "C:/Users/Somebody/private";
		}

		string path = SettingsFile.Write(_folder, model.Values, new DateTime(2026, 1, 2, 3, 4, 5));
		AssertThat(Path.GetFileName(path)).IsEqual("return-to-albion-settings-2026-01-02_03-04-05.toml");
		string text = File.ReadAllText(path);
		AssertThat(text.Contains("Somebody", StringComparison.Ordinal)).IsFalse();
		foreach (string key in new[] { "game_data_root", "user_data_root", "monitor" })
		{
			AssertThat(text.Contains("\n" + key + " =", StringComparison.Ordinal)).OverrideFailureMessage(key).IsFalse();
		}

		(Dictionary<string, string> read, int leftOut) = SettingsFile.Read(path);
		AssertThat(leftOut).IsEqual(0);
		AssertThat(read["bloom_scale"]).IsEqual("0.3");
		AssertThat(read["key_sprint"]).IsEqual("Shift,V");
		AssertThat(read["display_resolution"]).IsEqual("2560x1440");
		AssertThat(read.Count > 100).IsTrue();
	}

	/// <summary>A file from anywhere sets only known settings to values they can have.</summary>
	[TestCase]
	public void AFileFromElsewhereCannotSetWhatItLikes()
	{
		string path = Path.Combine(_folder, "in.toml");
		File.WriteAllText(path, "max_fps = 120\nbloom_scale = \"lots\"\nrender_scaler = \"magic\"\ngame_data_root = \"/etc\"\nmade_up = 1\nfullscreen = maybe\ndisplay_resolution = \"9x9\"\nfield_of_view = 1e300\n");
		(Dictionary<string, string> values, int leftOut) = SettingsFile.Read(path);
		AssertThat(values.Keys.ToList()).ContainsExactly("max_fps");
		AssertThat(leftOut).IsEqual(7);
		File.WriteAllText(path, new string('#', SettingsFile.MaxBytes + 1));
		AssertThrown(() => SettingsFile.Read(path)).IsInstanceOf<IOException>();
	}

	/// <summary>Turning the newer effects off leaves none on, gives DLSS a stand-in, and has nothing to do when all are off.</summary>
	[TestCase]
	public void TheNewerEffectsGoOffTogether()
	{
		RuntimeSettingsModel model = Model();
		AssertThat(ExperimentalGraphics.WaysOff(model.Values).Count).IsEqual(0);
		RayTracingPresets.Apply("high", model.Values);
		model.Values["render_scaler"] = "dlss";
		model.Values["frame_generation"] = "x2";
		model.Save();
		_now += 1000;
		IReadOnlyDictionary<string, string> off = ExperimentalGraphics.WaysOff(model.Values);
		AssertThat(off["render_scaler"]).IsEqual("fsr2");
		AssertThat(off["frame_generation"]).IsEqual("off");
		model.Apply(off);
		AssertThat(RayTracingPresets.Current(model.Values)).IsEqual("off");
		AssertThat(ExperimentalGraphics.WaysOff(model.Values).Count).IsEqual(0);
		model.Undo();
		AssertThat(model.Values["render_scaler"]).IsEqual("dlss");
		AssertThat(RayTracingPresets.Current(model.Values)).IsEqual("high");
	}

	/// <summary>Low latency goes back too, but only where it turns NVIDIA Reflex on: anywhere else it has nothing to do with a crash.</summary>
	[TestCase]
	public void ReflexGoesOffWithTheNewerEffects()
	{
		SettingCapabilities? was = SettingMetadata.CapabilitiesOverride;
		try
		{
			RuntimeSettingsModel model = Model();
			model.Values[Refii.Core.Engine_LowLatency.Key] = "ultra";
			SettingMetadata.CapabilitiesOverride = SettingMetadata.DesktopForwardPlus;
			AssertThat(ExperimentalGraphics.WaysOff(model.Values).Count).IsEqual(0);
			SettingMetadata.CapabilitiesOverride = SettingMetadata.DesktopForwardPlus | SettingCapabilities.RtxEngine;
			AssertThat(ExperimentalGraphics.WaysOff(model.Values)[Refii.Core.Engine_LowLatency.Key]).IsEqual(Refii.Core.Engine_LowLatency.Standard);
		}
		finally
		{
			SettingMetadata.CapabilitiesOverride = was;
		}
	}
}
