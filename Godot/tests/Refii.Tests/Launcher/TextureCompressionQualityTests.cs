namespace Refii.Tests.Launcher;

using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Refii.Launcher.Core;
using static GdUnit4.Assertions;

/// <summary>
/// <c>texture_compression_quality</c> (BC7 colour maps for enhanced textures): its definition and
/// launcher metadata, its place in every desktop preset and in none of the mobile ones, and the
/// revision 33 upgrade that carries it into saved named presets while a custom config keeps its values.
/// </summary>
[TestSuite]
public sealed class TextureCompressionQualityTests
{
	private const string Key = "texture_compression_quality";

	/// <summary>Desktop Forward+ for every test, as a saved desktop config is upgraded.</summary>
	[BeforeTest]
	public void StandInForADesktop() => SettingMetadata.CapabilitiesOverride = SettingMetadata.DesktopForwardPlus;

	/// <summary>Back to the detected platform for the next suite.</summary>
	[AfterTest]
	public void RestorePlatform() => SettingMetadata.CapabilitiesOverride = null;

	/// <summary>Revision 34 added the setting to saved presets; later revisions only move it on.</summary>
	[TestCase]
	public void TheRevisionIsAtLeast34() => AssertThat(GraphicsPresets.Revision).IsGreaterEqual(34);

	/// <summary>A saved Ultra at revision 32 picks up high, stays Ultra and moves to the current revision.</summary>
	[TestCase]
	public void SavedUltraPicksUpHigh()
	{
		try
		{
			Dictionary<string, string> values = Saved(GraphicsPresets.Ultra);
			AssertThat(GraphicsPresets.Upgrade(values, SettingMetadata.DesktopForwardPlus)).IsTrue();
			AssertThat(values[Key]).IsEqual("high");
			AssertThat(values[GraphicsPresets.RevisionKey]).IsEqual(GraphicsPresets.Revision.ToString(System.Globalization.CultureInfo.InvariantCulture));
			AssertThat(values[GraphicsPresets.Key]).IsEqual(GraphicsPresets.Ultra);
		}
		finally
		{
			SettingMetadata.CapabilitiesOverride = null;
		}
	}

	/// <summary>A saved High at revision 32 states standard after the upgrade.</summary>
	[TestCase]
	public void SavedHighStatesStandard()
	{
		try
		{
			Dictionary<string, string> values = Saved(GraphicsPresets.High);
			AssertThat(GraphicsPresets.Upgrade(values, SettingMetadata.DesktopForwardPlus)).IsTrue();
			AssertThat(values[Key]).IsEqual("standard");
			AssertThat(values[GraphicsPresets.RevisionKey]).IsEqual(GraphicsPresets.Revision.ToString(System.Globalization.CultureInfo.InvariantCulture));
			AssertThat(values[GraphicsPresets.Key]).IsEqual(GraphicsPresets.High);
		}
		finally
		{
			SettingMetadata.CapabilitiesOverride = null;
		}
	}

	/// <summary>A custom config keeps its own values: the setting is not added, only the revision moves.</summary>
	[TestCase]
	public void CustomKeepsItsValuesAndOnlyGetsTheRevision()
	{
		try
		{
			var values = new Dictionary<string, string>(StringComparer.Ordinal)
			{
				[GraphicsPresets.Key] = GraphicsPresets.Custom,
				[GraphicsPresets.RevisionKey] = "32",
				["msaa"] = "8",
			};
			AssertThat(GraphicsPresets.Upgrade(values, SettingMetadata.DesktopForwardPlus)).IsTrue();
			AssertThat(values.TryGetValue(Key, out string? quality) ? quality : "standard").IsEqual("standard");
			AssertThat(values[GraphicsPresets.Key]).IsEqual(GraphicsPresets.Custom);
			AssertThat(values[GraphicsPresets.RevisionKey]).IsEqual(GraphicsPresets.Revision.ToString(System.Globalization.CultureInfo.InvariantCulture));
			AssertThat(values["msaa"]).IsEqual("8");
		}
		finally
		{
			SettingMetadata.CapabilitiesOverride = null;
		}
	}

	/// <summary>Every desktop preset states the key (so switching always sets it); Ultra alone says high.</summary>
	[TestCase]
	public void EveryDesktopPresetStatesIt()
	{
		foreach (string preset in GraphicsPresets.Order)
		{
			IReadOnlyDictionary<string, string> values = GraphicsPresets.Values(preset, SettingMetadata.DesktopForwardPlus)!;
			AssertThat(values.ContainsKey(Key)).OverrideFailureMessage($"{preset} does not state {Key}").IsTrue();
			AssertThat(values[Key]).IsEqual(preset == GraphicsPresets.Ultra ? "high" : "standard");
		}
	}

	/// <summary>Phones, tablets and the Mobile renderer keep BC3/ASTC: no mobile or touch preset names the key.</summary>
	[TestCase]
	public void NoMobileOrTouchPresetContainsIt()
	{
		SettingCapabilities[] mobile =
		{
			SettingMetadata.MobilePhone,
			SettingCapabilities.MobileRenderer | SettingCapabilities.DesktopWindow,
		};
		foreach (SettingCapabilities capabilities in mobile)
		{
			foreach (string preset in GraphicsPresets.Order)
			{
				IReadOnlyDictionary<string, string> values = GraphicsPresets.Values(preset, capabilities)!;
				AssertThat(values.ContainsKey(Key)).OverrideFailureMessage($"{preset} ({capabilities}) names {Key}").IsFalse();
			}
		}
	}

	/// <summary>The definition: a string, standard by default, standard or high, Forward+ only, next level load.</summary>
	[TestCase]
	public void TheDefinitionIsWhatTheLauncherShows()
	{
		AssertThat(RuntimeCVarSet.TryGet(Key, out RuntimeCVarDefinition? definition)).IsTrue();
		AssertThat(definition!.Type).IsEqual(RuntimeCVarType.String);
		AssertThat(definition.DefaultValue).IsEqual("standard");
		string[] allowed = definition.AllowedValues!.Split(',').Select(option => option.Split('|')[0]).ToArray();
		AssertThat(allowed).ContainsExactly("standard", "high");
		AssertThat(definition.Capabilities).IsEqual(SettingCapabilities.ForwardPlus);
		AssertThat(definition.ApplyTiming).IsEqual(SettingApplyTiming.NextLevelLoad);
		AssertThat(definition.OwnerTitle).IsNull();

		SettingPresentation presentation = SettingMetadata.Classify(definition);
		AssertThat(presentation.Tier).IsEqual(SettingTier.Advanced);
		AssertThat(presentation.Section).IsEqual("Advanced Texture & Material Tuning");
		AssertThat(presentation.Label).IsEqual("Texture Compression Quality");
		AssertThat(presentation.Order).IsEqual(645);
	}

	/// <summary>A config saved at revision 32 under <paramref name="preset"/>, holding that preset's values minus the new key.</summary>
	private static Dictionary<string, string> Saved(string preset)
	{
		var values = new Dictionary<string, string>(
			GraphicsPresets.Values(preset, SettingMetadata.DesktopForwardPlus)!, StringComparer.Ordinal)
		{
			[GraphicsPresets.Key] = preset,
			[GraphicsPresets.RevisionKey] = "32",
		};
		values.Remove(Key);
		return values;
	}
}
