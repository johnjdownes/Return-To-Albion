using System;
using System.Linq;
using GdUnit4;
using Refii.Launcher.Core;
using static GdUnit4.Assertions;

namespace Refii.Tests.Launcher;

/// <summary>Launcher settings fixes: key slot edits keep what the row hides, and a row's reset follows the active preset.</summary>
[TestSuite]
public sealed class LauncherSettingsFixTests
{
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
}
