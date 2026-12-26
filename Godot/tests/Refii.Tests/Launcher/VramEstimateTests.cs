namespace Refii.Tests.Launcher;

using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Core;
using Refii.Launcher.Core;
using Refii.Ui;

/// <summary>
/// The VRAM estimate and budget bar (9B-1b S-7, AAA-26): turning any setting up never lowers the
/// estimate, the named presets come out in order at every size, the reading against a GPU says fits,
/// tight or over, and the cost table rates every setting the desktop shows in front and every row of
/// the in-game Display and Graphics pages.
/// </summary>
[TestSuite]
public class VramEstimateTests
{
	private const long Gb = 1L << 30;

	private static Dictionary<string, string> Preset(string name)
	{
		SettingMetadata.CapabilitiesOverride = SettingMetadata.DesktopForwardPlus;
		try
		{
			return new Dictionary<string, string>(GraphicsPresets.Values(name)!, StringComparer.Ordinal);
		}
		finally
		{
			SettingMetadata.CapabilitiesOverride = null;
		}
	}

	private static long At(Dictionary<string, string> values, string key, string value, int width = 2560, int height = 1440)
	{
		var changed = new Dictionary<string, string>(values, StringComparer.Ordinal) { [key] = value };
		return VramEstimate.Estimate(changed, width, height).Total;
	}

	[TestCase]
	public void EachSettingRaisesTheEstimateAsItIsTurnedUp()
	{
		Dictionary<string, string> balanced = Preset(GraphicsPresets.Balanced);
		(string Key, string[] Rising)[] ladders =
		{
			("render_scale_percent", new[] { "50", "75", "100", "150" }),
			("msaa", new[] { "0", "2", "4", "8" }),
			("taa", new[] { "false", "true" }),
			("hdr_2d", new[] { "false", "true" }),
			("sun_shadows", new[] { "false", "true" }),
			("sun_shadow_map", new[] { "2048", "4096", "8192" }),
			("placed_light_shadows", new[] { "false", "true" }),
			("placed_shadow_limit", new[] { "1", "2", "4", "8" }),
			("static_shadow_resolution", new[] { "2048", "4096" }),
			("terrain_ao_resolution", new[] { "2048", "4096", "8192" }),
			("sdfgi_enabled", new[] { "false", "true" }),
			("volumetric_fog", new[] { "false", "true" }),
			("water_quality", new[] { "low", "balanced", "high", "ultra" }),
			("texture_upscaling_enabled", new[] { "false", "true" }),
			("texture_orm_enabled", new[] { "false", "true" }),
			("texture_orm_height_enabled", new[] { "false", "true" }),
		};

		foreach ((string key, string[] rising) in ladders)
		{
			for (int i = 1; i < rising.Length; ++i)
			{
				AssertThat(At(balanced, key, rising[i]) > At(balanced, key, rising[i - 1]))
					.OverrideFailureMessage($"{key}: {rising[i]} should cost more than {rising[i - 1]}")
					.IsTrue();
			}
		}

		var sdfgiOn = new Dictionary<string, string>(balanced) { ["sdfgi_enabled"] = "true" };
		AssertThat(At(sdfgiOn, "gi_half_resolution", "false") > At(sdfgiOn, "gi_half_resolution", "true")).IsTrue();
		AssertThat(VramEstimate.Estimate(balanced, 3840, 2160).Total > VramEstimate.Estimate(balanced, 1920, 1080).Total).IsTrue();
	}

	/// <summary>An upscaler's quality mode decides how many pixels are drawn, and so does every ray tracing effect how much each keeps.</summary>
	[TestCase]
	public void UpscalingSavesMemoryAndRayTracingTakesIt()
	{
		Dictionary<string, string> values = Preset(GraphicsPresets.Balanced);
		values["render_scale_percent"] = "100";
		values["drs_enabled"] = "false";
		values["render_scaler"] = "bilinear";
		values["fsr_quality"] = "performance";
		long native = VramEstimate.Estimate(values, 3840, 2160).Total;
		values["render_scaler"] = "dlss";
		long performance = VramEstimate.Estimate(values, 3840, 2160).Total;
		values["fsr_quality"] = "quality";
		long quality = VramEstimate.Estimate(values, 3840, 2160).Total;
		AssertThat(performance < quality && quality < native).IsTrue();

		long last = quality;
		foreach (string preset in new[] { "low", "medium", "high" })
		{
			RayTracingPresets.Apply(preset, values);
			long traced = VramEstimate.Estimate(values, 3840, 2160).Total;
			AssertThat(traced >= last).OverrideFailureMessage(preset).IsTrue();
			AssertThat(traced - quality > VramEstimate.RayTracingBytes).IsTrue();
			last = traced;
		}
	}

	[TestCase]
	public void ThePresetsComeOutInOrderAtEverySize()
	{
		foreach ((int width, int height) in new[] { (1280, 800), (1920, 1080), (2560, 1440), (3840, 2160) })
		{
			long[] totals = GraphicsPresets.Order.Select(name => VramEstimate.Estimate(Preset(name), width, height).Total).ToArray();
			for (int i = 1; i < totals.Length; ++i)
			{
				AssertThat(totals[i] >= totals[i - 1])
					.OverrideFailureMessage($"{GraphicsPresets.Order[i]} at {width}x{height} estimated below {GraphicsPresets.Order[i - 1]}")
					.IsTrue();
			}

			AssertThat(totals[^1] > totals[0]).IsTrue();
		}
	}

	/// <summary>
	/// BC7 colour maps (texture_compression_quality = high) cost more only while textures are
	/// enhanced: our encoder re-encodes the enhanced output alone, so with enhancement off (either
	/// switch) high and standard estimate the same. Turning the setting up never lowers it.
	/// </summary>
	[TestCase]
	public void HighTextureCompressionCostsMoreOnlyWithEnhancement()
	{
		foreach (string preset in GraphicsPresets.Order)
		{
			var enhanced = new Dictionary<string, string>(Preset(preset), StringComparer.Ordinal)
			{
				["texture_upscaling_enabled"] = "true",
				["texture_upscaling_when"] = "boot",
			};
			long standard = At(enhanced, "texture_compression_quality", "standard");
			long high = At(enhanced, "texture_compression_quality", "high");
			AssertThat(high > standard).OverrideFailureMessage($"{preset}: high should cost more than standard").IsTrue();

			var switchedOff = new Dictionary<string, string>(enhanced) { ["texture_upscaling_enabled"] = "false" };
			AssertThat(At(switchedOff, "texture_compression_quality", "high"))
				.IsEqual(At(switchedOff, "texture_compression_quality", "standard"));

			var neverRun = new Dictionary<string, string>(enhanced) { ["texture_upscaling_when"] = "off" };
			AssertThat(At(neverRun, "texture_compression_quality", "high"))
				.IsEqual(At(neverRun, "texture_compression_quality", "standard"));
		}
	}

	/// <summary>The BC7 share is added on top: the standard texture term is what it was before the setting existed.</summary>
	[TestCase]
	public void StandardCompressionLeavesTheTextureTermAsItWas()
	{
		var values = new Dictionary<string, string>(Preset(GraphicsPresets.Balanced), StringComparer.Ordinal)
		{
			["texture_upscaling_enabled"] = "true",
			["texture_upscaling_when"] = "boot",
			["texture_orm_enabled"] = "true",
			["texture_orm_height_enabled"] = "true",
			["texture_compression_quality"] = "standard",
		};
		long standard = VramEstimate.Estimate(values, 2560, 1440).Total;

		// The texture term the pre-BC7 formula gave, written out: 900 MiB x 2.5 (enhanced) x 1.25
		// (ORM with height) = 2,949,120,000 bytes, and x 1.125 without height = 2,654,208,000.
		AssertThat(VramEstimate.Estimate(values, 2560, 1440).Textures).IsEqual(2_949_120_000L);
		values["texture_orm_height_enabled"] = "false";
		AssertThat(VramEstimate.Estimate(values, 2560, 1440).Textures).IsEqual(2_654_208_000L);
		values["texture_orm_height_enabled"] = "true";

		values["texture_compression_quality"] = "high";
		long high = VramEstimate.Estimate(values, 2560, 1440).Total;
		double colour = VramEstimate.TextureBytes * VramEstimate.EnhancedTextureFactor;
		AssertThat(Math.Abs((high - standard) - (colour * VramEstimate.HighCompressionColourShare)) <= 2).IsTrue();
	}

	[TestCase]
	public void TheChosenResolutionIsTheSizeElseTheFallback()
	{
		var values = new Dictionary<string, string> { ["display_resolution"] = "3840x2160" };
		AssertThat(VramEstimate.Resolution(values, 1920, 1080)).IsEqual((3840, 2160));
		values["display_resolution"] = "native";
		AssertThat(VramEstimate.Resolution(values, 1920, 1080)).IsEqual((1920, 1080));
		values["display_resolution"] = "0x0";
		AssertThat(VramEstimate.Resolution(values, 1280, 800)).IsEqual((1280, 800));
	}

	[TestCase]
	public void TheReadingSaysFitsTightOrOver()
	{
		var estimate = new VramBreakdown(1 * Gb, 2 * Gb, 1 * Gb, 0, 0);
		var card = new GpuMemoryInfo("Test", GpuKind.Discrete, 8 * Gb, 0, 0, "test");
		AssertThat(VramEstimate.Read(estimate, card).Fit).IsEqual(VramFit.Fits);
		AssertThat(VramEstimate.Read(estimate, card).Share).IsEqualApprox(0.5, 1e-9);
		AssertThat(VramEstimate.Read(estimate, card with { BudgetBytes = 4 * Gb + Gb / 4 }).Fit).IsEqual(VramFit.Tight);
		AssertThat(VramEstimate.Read(estimate, card with { BudgetBytes = 3 * Gb }).Fit).IsEqual(VramFit.Over);
		AssertThat(VramEstimate.Read(estimate, card with { BudgetBytes = 3 * Gb }).Share).IsEqual(1.0);
		AssertThat(VramEstimate.Read(estimate, GpuMemoryInfo.Unknown).Fit).IsEqual(VramFit.Unknown);
		AssertThat(VramEstimate.Gigabytes(5 * Gb + Gb / 10)).IsEqual("5.1");
	}

	[TestCase]
	public void TheCostTableRatesEveryFrontSettingAndEveryPageRow()
	{
		SettingMetadata.CapabilitiesOverride = SettingMetadata.DesktopForwardPlus;
		var missing = new List<string>();
		try
		{
			foreach (RuntimeCVarDefinition definition in RuntimeCVarSet.All)
			{
				SettingPresentation place = SettingMetadata.Classify(definition);
				if (place.Tab is SettingsTab.Display or SettingsTab.Graphics &&
					place.Tier == SettingTier.Essential &&
					SettingMetadata.CostOf(definition.Name) is null)
				{
					missing.Add(definition.Name);
				}
			}
		}
		finally
		{
			SettingMetadata.CapabilitiesOverride = null;
		}

		foreach (Engine_UiSettingsPage.RowSpec row in Engine_UiDisplayOptions.PageRows().Concat(Engine_UiGraphicsOptions.PageRows()))
		{
			if (SettingMetadata.CostOf(row.Key) is null && SettingMetadata.CostOf(row.Definition) is null)
			{
				missing.Add(row.Key);
			}
		}

		AssertThat(string.Join(", ", missing)).IsEqual(string.Empty);
		foreach (string key in SettingMetadata.CostedKeys)
		{
			AssertThat(RuntimeCVarSet.TryGet(key, out _)).OverrideFailureMessage($"{key} is rated but not defined").IsTrue();
		}
	}

	[TestCase]
	public void TheBadgeNamesOnlyWhatCosts()
	{
		AssertThat(new SettingCost(CostLevel.None, CostLevel.High, CostLevel.Medium).Badge()).IsEqual("GPU ●●● · VRAM ●●");
		AssertThat(new SettingCost(CostLevel.Low, CostLevel.None, CostLevel.None).Badge()).IsEqual("CPU ●");
		AssertThat(new SettingCost(CostLevel.None, CostLevel.None, CostLevel.None).Any).IsFalse();
		AssertThat(new SettingCost(CostLevel.None, CostLevel.None, CostLevel.None).Describe()).IsEqual("No performance cost.");
		AssertThat(SettingMetadata.CostOf("msaa")).IsEqual(new SettingCost(CostLevel.None, CostLevel.High, CostLevel.High));
	}

	[TestCase]
	public void TheInGameCostAndMemoryLinesAreInEveryLanguage()
	{
		string[] keys =
		{
			"REFII_SET_COST", "REFII_SET_COST_NONE", "REFII_SET_COST_LOW", "REFII_SET_COST_MEDIUM", "REFII_SET_COST_HIGH",
			"REFII_SET_VRAM", "REFII_SET_VRAM_ESTIMATE", "REFII_SET_VRAM_TIGHT", "REFII_SET_VRAM_OVER",
		};
		foreach (string culture in Refii.Text.Engine_OwnWords.Cultures)
		{
			foreach (string key in keys)
			{
				string? line = Refii.Text.Engine_OwnWords.Find(key, culture);
				AssertThat(string.IsNullOrWhiteSpace(line)).OverrideFailureMessage($"{key} has no {culture} line").IsFalse();
				if (key is "REFII_SET_COST" or "REFII_SET_VRAM")
				{
					AssertThat(line!.Contains("{0}") && line.Contains("{1}")).OverrideFailureMessage($"{key} {culture}").IsTrue();
				}
			}
		}

		AssertThat(Engine_UiSettingsPage.CostWords(new SettingCost(CostLevel.None, CostLevel.None, CostLevel.None))).IsEqual(string.Empty);
		AssertThat(Engine_UiSettingsPage.CostWords(null)).IsEqual(string.Empty);
	}
}
