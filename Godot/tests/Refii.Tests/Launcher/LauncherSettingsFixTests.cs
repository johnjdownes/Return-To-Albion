using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GdUnit4;
using Refii.Launcher.Core;
using static GdUnit4.Assertions;

namespace Refii.Tests.Launcher;

/// <summary>Launcher settings fixes: key slot edits keep what the row hides, and a row's reset follows the active preset.</summary>
[TestSuite]
public sealed class LauncherSettingsFixTests
{
	[TestCase]
	public void UnattendedModeStartsTheGameOnceAndNeverAfterItCloses()
	{
		bool seen = false;
		// Busy installing or building: wait. Idle with no game yet: press.
		AssertThat(Refii.Launcher.LauncherApp.UnattendedShouldPress(gameOpen: false, busy: true, ref seen)).IsFalse();
		AssertThat(Refii.Launcher.LauncherApp.UnattendedShouldPress(gameOpen: false, busy: false, ref seen)).IsTrue();
		AssertThat(seen).IsFalse();

		AssertThat(Refii.Launcher.LauncherApp.UnattendedShouldPress(gameOpen: true, busy: false, ref seen)).IsFalse();
		AssertThat(seen).IsTrue();

		// The player closed it: no press, then or ever after.
		for (int i = 0; i < 3; i++)
		{
			AssertThat(Refii.Launcher.LauncherApp.UnattendedShouldPress(gameOpen: false, busy: false, ref seen)).IsFalse();
		}
	}

	[BeforeTest]
	public void OnADesktop() => SettingMetadata.CapabilitiesOverride = SettingMetadata.DesktopForwardPlus;

	[AfterTest]
	public void BackToThisPlatform() => SettingMetadata.CapabilitiesOverride = null;

	/// <summary>The built-in action's read: its own defaults when the stored keys mean the default.</summary>
	private static string BoundWithDefaults(string stored, string defaults)
	{
		string keys = Refii.Core.Engine_PadActionBinding.KeysOf(stored);
		return keys.Length == 0 ? defaults : keys;
	}

	[TestCase]
	public void RebindingPrimaryKeepsThePadComboAndTheDefaultSecondKey()
	{
		string stored = "Pad:LB+A"; // stored in any order; written back in the pad names' own order
		string result = KeybindingSlotHelper.EditSlot(stored, "W,Up", false, null, s => BoundWithDefaults(s, "W,Up"), 0, "I");
		AssertThat(result).IsEqual("I,Up,Pad:A+LB");
	}

	[TestCase]
	public void RebindingSecondaryKeepsThePadCombo()
	{
		string result = KeybindingSlotHelper.EditSlot("W,Pad:LB", "W,Up", false, null, s => BoundWithDefaults(s, "W,Up"), 1, "E");
		AssertThat(result).IsEqual("W,E,Pad:LB");
	}

	[TestCase]
	public void ClearingEveryKeyLeavesTheComboAlone()
	{
		string result = KeybindingSlotHelper.EditSlot("W,Pad:LB", "W,Up", false, null, s => BoundWithDefaults(s, "W,Up"), 0, null);
		AssertThat(result).IsEqual("none,Pad:LB");
	}

	[TestCase]
	public void AnEmptyModBindingEditsFromTheModsOwnKeys()
	{
		// Clearing slot 2 leaves F bound, not the whole binding off.
		AssertThat(KeybindingSlotHelper.EditSlot("", "", true, "F,G", null, 1, null)).IsEqual("F");
		// Binding slot 2 keeps F.
		AssertThat(KeybindingSlotHelper.EditSlot("", "", true, "F,G", null, 1, "H")).IsEqual("F,H");
		// Display and edit read one list.
		AssertThat(KeybindingSlotHelper.DisplayTokens("", "", true, "F,G", null).SequenceEqual(new[] { "F", "G" })).IsTrue();
		// No hint, nothing stored: binding slot 1 stores just that key.
		AssertThat(KeybindingSlotHelper.EditSlot("", "", true, null, null, 0, "H")).IsEqual("H");
	}

	[TestCase]
	public void ARowResetFollowsTheActivePreset()
	{
		var balanced = GraphicsPresets.Values(GraphicsPresets.Balanced)!;
		var high = GraphicsPresets.Values(GraphicsPresets.High)!;
		string key = balanced.Keys.First(k => high.TryGetValue(k, out string? v) && v != balanced[k]);

		AssertThat(SettingMetadata.Baseline(key, GraphicsPresets.High)).IsEqual(high[key]);
		AssertThat(SettingMetadata.Baseline(key, GraphicsPresets.Balanced)).IsEqual(balanced[key]);
		// Custom, or no preset, falls back to the default preset.
		AssertThat(SettingMetadata.Baseline(key, GraphicsPresets.Custom)).IsEqual(balanced[key]);
		AssertThat(SettingMetadata.Baseline(key, null)).IsEqual(balanced[key]);
	}

	private static string TempDir()
	{
		string dir = Path.Combine(Refii.Tests.TestTemp.Root, "refii-presetbase-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(dir);
		return dir;
	}

	private static RuntimeSettingsModel ModelIn(string dir)
	{
		var model = new RuntimeSettingsModel();
		model.ReloadFromPaths(Path.Combine(dir, "refii.toml"), Path.Combine(dir, "refiii.toml"), ensureDefaults: false);
		return model;
	}

	/// <summary>A shown member whose High and Balanced values differ, with its High and Balanced values and its tab.</summary>
	private static (string Key, string High, string Balanced, SettingsTab Tab) DifferingMember()
	{
		var balanced = GraphicsPresets.Values(GraphicsPresets.Balanced)!;
		var high = GraphicsPresets.Values(GraphicsPresets.High)!;
		foreach (string key in balanced.Keys)
		{
			if (!high.TryGetValue(key, out string? h) || h == balanced[key]) continue;
			RuntimeCVarDefinition? def = RuntimeCVarSet.All.FirstOrDefault(d => d.Name == key);
			if (def is null || !RuntimeConfig.ShouldShowCVar(def)) continue;
			return (key, h, balanced[key], SettingMetadata.Classify(def).Tab);
		}

		throw new InvalidOperationException("no member differs between High and Balanced");
	}

	[TestCase]
	public void ACustomPresetRemembersTheOneItWasSetFrom()
	{
		string dir = TempDir();
		try
		{
			RuntimeSettingsModel model = ModelIn(dir);
			(string key, string high, string balanced, _) = DifferingMember();
			AssertThat(model.ApplyGraphicsPreset(GraphicsPresets.High)).IsTrue();
			model.Values[key] = balanced;
			model.RefreshGraphicsPreset(key);

			AssertThat(model.CurrentGraphicsPreset()).IsEqual(GraphicsPresets.Custom);
			AssertThat(model.BaseGraphicsPreset()).IsEqual(GraphicsPresets.High);
			AssertThat(SettingMetadata.Baseline(key, model.BaseGraphicsPreset())).IsEqual(high);
		}
		finally
		{
			Directory.Delete(dir, true);
		}
	}

	[TestCase]
	public void ATabResetGoesBackToThePresetTheSettingsWereSetFrom()
	{
		string dir = TempDir();
		try
		{
			RuntimeSettingsModel model = ModelIn(dir);
			(string key, string high, string balanced, SettingsTab tab) = DifferingMember();
			model.ApplyGraphicsPreset(GraphicsPresets.High);
			model.Values[key] = balanced;
			model.RefreshGraphicsPreset(key);
			AssertThat(model.CurrentGraphicsPreset()).IsEqual(GraphicsPresets.Custom);

			model.ResetTabToDefaults(tab);

			AssertThat(model.Values[key]).IsEqual(high);
			AssertThat(model.CurrentGraphicsPreset()).IsEqual(GraphicsPresets.High);
		}
		finally
		{
			Directory.Delete(dir, true);
		}
	}

	/// <summary>Settings edited by hand until they match a preset make that preset the base for the next edit.</summary>
	[TestCase]
	public void SettingsEditedToMatchAPresetMakeItTheBase()
	{
		string dir = TempDir();
		try
		{
			RuntimeSettingsModel model = ModelIn(dir);
			(string key, string high, string balanced, _) = DifferingMember();
			model.ApplyGraphicsPreset(GraphicsPresets.High);
			foreach ((string member, string value) in GraphicsPresets.Values(GraphicsPresets.Balanced)!)
			{
				model.Values[member] = value;
			}

			model.RefreshGraphicsPreset();
			AssertThat(model.CurrentGraphicsPreset()).IsEqual(GraphicsPresets.Balanced);

			model.Values[key] = high;
			model.RefreshGraphicsPreset(key);
			AssertThat(model.CurrentGraphicsPreset()).IsEqual(GraphicsPresets.Custom);
			AssertThat(model.BaseGraphicsPreset()).IsEqual(GraphicsPresets.Balanced);
			AssertThat(SettingMetadata.Baseline(key, model.BaseGraphicsPreset())).IsEqual(balanced);
		}
		finally
		{
			Directory.Delete(dir, true);
		}
	}

	/// <summary>A configuration on a named preset with no base yet: a save with nothing changed writes neither file.</summary>
	[TestCase]
	public void AConfigWithNoBaseIsNotRewrittenByASaveWithNothingChanged()
	{
		string dir = TempDir();
		try
		{
			(string key, _, string balanced, _) = DifferingMember();
			var values = new Dictionary<string, string>(StringComparer.Ordinal);
			GraphicsPresets.Apply(GraphicsPresets.High, values);
			values.Remove(GraphicsPresets.BaseKey);
			values[key] = balanced;
			string file = Path.Combine(dir, "refii.toml");
			File.WriteAllText(file, string.Join("\n", values.Select(p => $"{p.Key} = \"{p.Value}\"")) + "\n");
			byte[] before = File.ReadAllBytes(file);

			RuntimeSettingsModel model = ModelIn(dir);
			model.Save();

			AssertThat(File.ReadAllBytes(file).SequenceEqual(before)).IsTrue();
			AssertThat(File.Exists(Path.Combine(dir, "refiii.toml"))).IsFalse();
			AssertThat(model.BaseGraphicsPreset()).IsEqual(GraphicsPresets.High);
		}
		finally
		{
			Directory.Delete(dir, true);
		}
	}

	/// <summary>The base is written with the preset: after a member edit and a fresh load it is still the preset picked.</summary>
	[TestCase]
	public void TheBaseSurvivesAReload()
	{
		string dir = TempDir();
		try
		{
			RuntimeSettingsModel model = ModelIn(dir);
			(string key, _, string balanced, _) = DifferingMember();
			model.ApplyGraphicsPreset(GraphicsPresets.High);
			model.Values[key] = balanced;
			model.RefreshGraphicsPreset(key);

			RuntimeSettingsModel reloaded = ModelIn(dir);
			AssertThat(reloaded.CurrentGraphicsPreset()).IsEqual(GraphicsPresets.Custom);
			AssertThat(reloaded.BaseGraphicsPreset()).IsEqual(GraphicsPresets.High);
			AssertThat(RuntimeConfig.ReadValues(Path.Combine(dir, "refii.toml"))[GraphicsPresets.BaseKey]).IsEqual(GraphicsPresets.High);
		}
		finally
		{
			Directory.Delete(dir, true);
		}
	}

	[TestCase]
	public void AConfigWrittenBeforeTheBaseWasRecordedKeepsItsPresetAsItsBase()
	{
		string dir = TempDir();
		try
		{
			(string key, _, string balanced, _) = DifferingMember();
			var values = new Dictionary<string, string>(StringComparer.Ordinal);
			GraphicsPresets.Apply(GraphicsPresets.High, values);
			values.Remove(GraphicsPresets.BaseKey);
			values[key] = balanced;
			File.WriteAllText(Path.Combine(dir, "refii.toml"),
				string.Join("\n", values.Select(p => $"{p.Key} = \"{p.Value}\"")) + "\n");

			RuntimeSettingsModel model = ModelIn(dir);

			AssertThat(model.CurrentGraphicsPreset()).IsEqual(GraphicsPresets.Custom);
			AssertThat(model.BaseGraphicsPreset()).IsEqual(GraphicsPresets.High);
		}
		finally
		{
			Directory.Delete(dir, true);
		}
	}

	[TestCase]
	public void AJunkBaseFallsBackToTheDefaultPreset()
	{
		(string key, _, string balanced, _) = DifferingMember();
		var values = new Dictionary<string, string>(StringComparer.Ordinal);
		GraphicsPresets.Apply(GraphicsPresets.High, values);
		values[key] = balanced;
		values[GraphicsPresets.BaseKey] = "no_such_preset";
		AssertThat(GraphicsPresets.Current(values)).IsEqual(GraphicsPresets.Custom);
		AssertThat(GraphicsPresets.Base(values)).IsEqual(GraphicsPresets.DefaultPreset);
		values[GraphicsPresets.BaseKey] = GraphicsPresets.Custom;
		AssertThat(GraphicsPresets.Base(values)).IsEqual(GraphicsPresets.DefaultPreset);
	}

	[TestCase]
	public void ApplyingAPresetRecordsItAsTheBase()
	{
		var values = new Dictionary<string, string>(StringComparer.Ordinal);
		AssertThat(GraphicsPresets.Apply(GraphicsPresets.Low, values)).IsTrue();
		AssertThat(values[GraphicsPresets.BaseKey]).IsEqual(GraphicsPresets.Low);
	}
}
