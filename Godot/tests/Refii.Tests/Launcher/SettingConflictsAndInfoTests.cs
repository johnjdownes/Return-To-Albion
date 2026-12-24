using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using Refii.Core;
using Refii.Game;
using Refii.Hero;
using Refii.Launcher;
using Refii.Launcher.Core;
using Refii.Net;
using static GdUnit4.Assertions;

namespace Refii.Tests.Launcher;

[TestSuite]
public class SettingConflictsAndInfoTests
{
	private string? _rootWas;
	private string _tempRoot = string.Empty;

	[BeforeTest]
	public void SetUpIsolatedRoot()
	{
		SettingMetadata.CapabilitiesOverride = SettingMetadata.DesktopForwardPlus;
		_rootWas = System.Environment.GetEnvironmentVariable(Engine_AppRoot.EnvironmentVariable);
		_tempRoot = Path.Combine(Path.GetTempPath(), "refii-conflict-tests-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_tempRoot);
		System.Environment.SetEnvironmentVariable(Engine_AppRoot.EnvironmentVariable, _tempRoot);
		Engine_AppRoot.Invalidate();
	}

	[AfterTest]
	public void RestoreEnvironment()
	{
		SettingMetadata.CapabilitiesOverride = null;
		System.Environment.SetEnvironmentVariable(Engine_AppRoot.EnvironmentVariable, _rootWas);
		Engine_AppRoot.Invalidate();
		if (!string.IsNullOrEmpty(_tempRoot) && Directory.Exists(_tempRoot))
		{
			try
			{
				Directory.Delete(_tempRoot, recursive: true);
			}
			catch
			{
				// Best-effort cleanup of temp scratch folder.
			}
		}
	}

	private static Dictionary<string, string> DefaultMap(params (string Key, string Value)[] overrides)
	{
		var map = new Dictionary<string, string>(StringComparer.Ordinal);
		foreach (RuntimeCVarDefinition def in RuntimeCVarSet.All)
		{
			map[def.Name] = def.DefaultValue;
		}

		foreach ((string k, string v) in overrides)
		{
			map[k] = v;
		}

		return map;
	}

	private static void AssertHasRule(IReadOnlyList<SettingConflict> conflicts, string expectedRuleId)
	{
		bool found = conflicts.Any(c => c.RuleId == expectedRuleId);
		AssertThat(found)
			.OverrideFailureMessage($"Expected rule '{expectedRuleId}', got [{string.Join(", ", conflicts.Select(c => c.RuleId))}]")
			.IsTrue();
	}

	[TestCase]
	public void RtxSettingsNameWhatTheyCannotRunWith()
	{
		string frames = Refii.Core.Engine_Rtx.FrameGenerationKey;
		string sun = Refii.Core.Engine_Rtx.SunShadowsKey;
		var smooth = DefaultMap(("taa", "true"), ("msaa", "4"), ("screen_space_aa", "fxaa"));
		AssertHasRule(SettingConflictRules.DetectConflicts(smooth, "render_scaler", "dlss", true, false), "dlss_vs_aa");
		var dlss = DefaultMap(("render_scaler", "dlss"), ("rendering_driver", "d3d12"), ("taa", "false"), ("msaa", "0"), ("screen_space_aa", "off"));
		AssertThat(SettingConflictRules.DetectConflicts(dlss, "fsr_quality", "quality", true, false).Count).IsEqual(0);
		AssertHasRule(SettingConflictRules.DetectConflicts(dlss, "taa", "true", true, false), "dlss_vs_aa");
		AssertHasRule(SettingConflictRules.DetectConflicts(dlss, "render_scale_percent", "150", true, false), "dlss_vs_supersample");
		AssertHasRule(SettingConflictRules.DetectConflicts(dlss, "drs_enabled", "true", true, false), "rtx_vs_drs");
		AssertHasRule(SettingConflictRules.DetectConflicts(dlss, "rendering_driver", "vulkan", true, false), "rtx_vs_vulkan");
		var both = new Dictionary<string, string>(dlss) { [frames] = "2x", ["drs_enabled"] = "false" };
		AssertThat(SettingConflictRules.DetectConflicts(both, "drs_enabled", "true", true, false).Single(c => c.RuleId == "rtx_vs_drs")
			.ConflictingSettings.Select(other => other.Key).ToArray()).IsEqual(new[] { "render_scaler", frames });
		AssertThat(SettingConflictRules.DetectConflicts(both, "rendering_driver", "vulkan", true, false).Single(c => c.RuleId == "rtx_vs_vulkan")
			.ConflictingSettings.Select(other => $"{other.Key}={other.SuggestedValue}").ToArray())
			.IsEqual(new[] { "render_scaler=bilinear", $"{frames}=off" });
		var bothVulkan = new Dictionary<string, string>(both) { ["rendering_driver"] = "vulkan" };
		AssertThat(SettingConflictRules.Standing(bothVulkan, "rendering_driver", true, false).Single(c => c.RuleId == "rtx_vs_vulkan")
			.ConflictingSettings.Select(other => other.Key).ToArray()).IsEqual(new[] { "render_scaler", frames });

		var fsr4 = DefaultMap(("render_scaler", "fsr4"), ("rendering_driver", "d3d12"), ("taa", "false"), ("msaa", "0"), ("screen_space_aa", "off"), ("drs_enabled", "false"));
		AssertThat(SettingConflictRules.DetectConflicts(fsr4, "fsr_quality", "quality", true, false).Count).IsEqual(0);
		AssertThat(SettingConflictRules.DetectConflicts(fsr4, "fsr_sharpness", "1", true, false).Count).IsEqual(0);
		AssertThat(SettingConflictRules.DetectConflicts(fsr4, "taa", "true", true, false).Single(c => c.RuleId == "dlss_vs_aa").Title).Contains("FSR 4");
		AssertHasRule(SettingConflictRules.DetectConflicts(fsr4, "drs_enabled", "true", true, false), "rtx_vs_drs");
		AssertHasRule(SettingConflictRules.DetectConflicts(fsr4, "rendering_driver", "vulkan", true, false), "rtx_vs_vulkan");

		var hdr = DefaultMap(("hdr_output", "true"), ("hdr_2d", "true"), ("rendering_driver", "d3d12"), ("drs_enabled", "false"));
		AssertThat(SettingConflictRules.DetectConflicts(hdr, frames, "2x", true, false).Count).IsEqual(0);

		AssertHasRule(SettingConflictRules.DetectConflicts(DefaultMap(("lighting_model", "classic")), sun, "high", true, false),
			"ray_tracing_vs_classic");
		string leaves = Refii.Core.Engine_Rtx.LeafShadowsKey;
		var classicToBe = DefaultMap((Refii.Core.Engine_Rtx.WaterKey, "true"), (Refii.Core.Engine_Rtx.ReflectionsKey, "low"));
		IReadOnlyList<SettingConflict> found = SettingConflictRules.DetectConflicts(classicToBe, "lighting_model", "classic", true, false);
		AssertThat(found.First(c => c.RuleId == "ray_tracing_vs_classic").ConflictingSettings.Select(a => $"{a.Key}={a.SuggestedValue}").ToArray())
			.IsEqual(new[] { "ray_traced_reflections=off", "ray_traced_water=false" });
		AssertHasRule(SettingConflictRules.DetectConflicts(DefaultMap((sun, "off")), leaves, "true", true, false), "ray_traced_leaves_vs_sun");
		AssertThat(SettingConflictRules.DetectConflicts(DefaultMap((sun, "low")), leaves, "true", true, false).Count).IsEqual(0);
	}

	/// <summary>Ray Reconstruction is a part of DLSS that cleans up what rays draw: it says so when either is missing, from both sides.</summary>
	[TestCase]
	public void RayReconstructionNamesDlssAndTheRaysItNeeds()
	{
		string rr = Refii.Core.Engine_Rtx.RayReconstructionKey;
		string sun = Refii.Core.Engine_Rtx.SunShadowsKey;
		string[] Fixes(Dictionary<string, string> map, string key, string value) => SettingConflictRules.DetectConflicts(map, key, value, true, false)
			.Where(c => c.RuleId.StartsWith("ray_reconstruction", System.StringComparison.Ordinal))
			.SelectMany(c => c.ConflictingSettings).Select(a => $"{a.Key}={a.SuggestedValue}").ToArray();

		AssertThat(Fixes(DefaultMap(), rr, "true")).IsEqual(new[] { "render_scaler=dlss", $"{sun}=medium" });
		var ready = DefaultMap(("render_scaler", "dlss"), (sun, "low"), (rr, "true"), ("lighting_model", "modern"));
		AssertThat(Fixes(ready, rr, "true").Length).IsEqual(0);
		AssertThat(Fixes(ready, "render_scaler", "fsr4")).IsEqual(new[] { $"{rr}=false" });
		AssertThat(Fixes(ready, sun, "off")).IsEqual(new[] { $"{rr}=false" });
		AssertThat(Fixes(ready, sun, "high").Length).IsEqual(0);
	}

	/// <summary>
	/// A ray tracing effect that builds on an ordinary setting says so from both sides: turning it on asks for that
	/// setting, and turning that setting off, alone or by a preset, asks to turn the effect off.
	/// </summary>
	[TestCase]
	public void RayTracingNamesTheSettingsItBuildsOn()
	{
		(string Rule, string Ray, string On, string Off, string Need, string Missing, string Wanted)[] cases =
		[
			("ray_traced_sun_needs_sun_shadows", Refii.Core.Engine_Rtx.SunShadowsKey, "high", "off", "sun_shadows", "false", "true"),
			("ray_traced_sun_needs_sun_shadows", Refii.Core.Engine_Rtx.SunShadowsKey, "low", "off", "sun_shadow_distance", "0", "200"),
			("ray_traced_lamps_need_lamp_shadows", Refii.Core.Engine_Rtx.LampShadowsKey, "low", "off", "placed_light_shadows", "false", "true"),
			("ray_traced_shafts_need_fog", Refii.Core.Engine_Rtx.LightShaftsKey, "true", "false", "volumetric_fog", "false", "true"),
			("ray_traced_reflections_need_full_shaders", Refii.Core.Engine_Rtx.ReflectionsKey, "medium", "off", Refii.Models.Engine_ShaderVariant.Key, "lite", "full"),
			("ray_traced_water_needs_water_quality", Refii.Core.Engine_Rtx.WaterKey, "true", "false", "water_quality", "low", "balanced"),
		];

		static string[] Suggested(IReadOnlyList<SettingConflict> found, string rule)
		{
			AssertHasRule(found, rule);
			return found.First(c => c.RuleId == rule).ConflictingSettings.Select(a => $"{a.Key}={a.SuggestedValue}").ToArray();
		}

		foreach (var c in cases)
		{
			AssertThat(Suggested(SettingConflictRules.DetectConflicts(DefaultMap((c.Need, c.Missing)), c.Ray, c.On, true, false), c.Rule))
				.IsEqual(new[] { $"{c.Need}={c.Wanted}" });
			AssertThat(Suggested(SettingConflictRules.DetectConflicts(DefaultMap((c.Ray, c.On)), c.Need, c.Missing, true, false), c.Rule))
				.IsEqual(new[] { $"{c.Ray}={c.Off}" });

			// Nothing to say while the effect is off, both are there, or the edit has nothing to do with them.
			AssertThat(SettingConflictRules.DetectConflicts(DefaultMap(), c.Need, c.Missing, true, false).Any(f => f.RuleId == c.Rule)).IsFalse();
			AssertThat(SettingConflictRules.DetectConflicts(DefaultMap(), c.Ray, c.On, true, false).Any(f => f.RuleId == c.Rule)).IsFalse();
			AssertThat(SettingConflictRules.DetectConflicts(DefaultMap((c.Ray, c.On), (c.Need, c.Missing)), "bloom_scale", "0.5", true, false).Count).IsEqual(0);
		}

		var all = DefaultMap(cases.Where(c => c.Need != "sun_shadow_distance").Select(c => (c.Ray, c.On)).ToArray());
		string[] Rules(string preset) => SettingConflictRules.DetectBatchConflicts(
			all, GraphicsPresets.Writes(preset, new Dictionary<string, string>(all, StringComparer.Ordinal))!, true, false).Select(c => c.RuleId).Order().ToArray();
		AssertThat(Rules(GraphicsPresets.UltraLow)).IsEqual(cases.Select(c => c.Rule).Distinct().Order().ToArray());
		AssertThat(Rules(GraphicsPresets.Low)).IsEqual(new[]
		{
			"ray_traced_reflections_need_full_shaders", "ray_traced_shafts_need_fog", "ray_traced_water_needs_water_quality",
		});
		AssertThat(Rules(GraphicsPresets.High).Length).IsEqual(0);
	}

	/// <summary>The one ray tracing setting asks for everything its effects build on, the modern lighting first of all.</summary>
	[TestCase]
	public void TheRayTracingPresetNamesTheSettingsItBuildsOn()
	{
		string[] Rules(string preset, params (string, string)[] values) => SettingConflictRules.DetectBatchConflicts(
			DefaultMap(values), RayTracingPresets.Values(preset)!, true, false).Select(c => c.RuleId).Order().ToArray();
		AssertThat(Rules("high").Length).IsEqual(0);
		AssertThat(Rules("off", ("lighting_model", "classic")).Length).IsEqual(0);
		AssertThat(Rules("low", ("volumetric_fog", "false")).Length).IsEqual(0);
		AssertThat(Rules("medium", ("volumetric_fog", "false"), ("water_quality", "low")))
			.IsEqual(new[] { "ray_traced_shafts_need_fog", "ray_traced_water_needs_water_quality" });

		SettingConflict classic = SettingConflictRules.DetectBatchConflicts(
			DefaultMap(("lighting_model", "classic")), RayTracingPresets.Values("low")!, true, false).Single(c => c.RuleId == "ray_tracing_vs_classic");
		AssertThat(classic.ConflictingSettings.Select(a => $"{a.Key}={a.SuggestedValue}").ToArray()).IsEqual(new[] { "lighting_model=modern" });
	}

	[TestCase]
	public void Fsr2ConflictsWithTaaMsaaAndSsaaBidirectionally()
	{
		// Multiple conflicts returned individually when enabling FSR 2 with TAA + MSAA + FXAA active.
		var cur = DefaultMap(("render_scaler", "bilinear"), ("taa", "true"), ("msaa", "4"), ("screen_space_aa", "fxaa"));
		IReadOnlyList<SettingConflict> multi = SettingConflictRules.DetectConflicts(cur, "render_scaler", "fsr2", isWindows: true, isMobileRenderer: false);
		AssertThat(multi.Count).IsEqual(3);
		AssertHasRule(multi, "fsr2_vs_taa");
		AssertHasRule(multi, "fsr2_vs_msaa");
		AssertHasRule(multi, "ssaa_vs_temporal");
		AssertThat(multi.First(c => c.RuleId == "fsr2_vs_taa").ConflictingSettings[0].SuggestedValue).IsEqual("false");
		AssertThat(multi.First(c => c.RuleId == "fsr2_vs_msaa").ConflictingSettings[0].SuggestedValue).IsEqual("0");
		AssertThat(multi.First(c => c.RuleId == "ssaa_vs_temporal").ConflictingSettings[0].Key).IsEqual("screen_space_aa");
		AssertThat(multi.First(c => c.RuleId == "ssaa_vs_temporal").ConflictingSettings[0].SuggestedValue).IsEqual("off");

		// Reverse directions back towards bilinear / off
		var fsr2Active = DefaultMap(("render_scaler", "fsr2"), ("taa", "false"), ("msaa", "0"), ("screen_space_aa", "off"));
		AssertHasRule(SettingConflictRules.DetectConflicts(fsr2Active, "taa", "true", true, false), "fsr2_vs_taa");
		AssertHasRule(SettingConflictRules.DetectConflicts(fsr2Active, "msaa", "2", true, false), "fsr2_vs_msaa");
		AssertHasRule(SettingConflictRules.DetectConflicts(fsr2Active, "screen_space_aa", "fxaa", true, false), "ssaa_vs_fsr2");

		var taaActive = DefaultMap(("render_scaler", "bilinear"), ("taa", "true"), ("screen_space_aa", "off"));
		AssertHasRule(SettingConflictRules.DetectConflicts(taaActive, "screen_space_aa", "fxaa", true, false), "ssaa_vs_taa");

		var fxaaActive = DefaultMap(("render_scaler", "bilinear"), ("taa", "false"), ("screen_space_aa", "fxaa"));
		AssertHasRule(SettingConflictRules.DetectConflicts(fxaaActive, "taa", "true", true, false), "ssaa_vs_temporal");
	}

	[TestCase]
	public void ScalerAndDynamicResolutionConflictsAreBidirectional()
	{
		AssertHasRule(
			SettingConflictRules.DetectConflicts(DefaultMap(("render_scaler", "fsr"), ("render_scale_percent", "75")), "render_scale_percent", "150", true, false),
			"scaler_vs_supersample");
		AssertHasRule(
			SettingConflictRules.DetectConflicts(DefaultMap(("render_scaler", "fsr"), ("render_scale_percent", "75")), "render_scale_percent", "100", true, false),
			"fsr1_nearest_at_100");
		AssertHasRule(
			SettingConflictRules.DetectConflicts(DefaultMap(("render_scaler", "bilinear"), ("render_scale_percent", "100")), "render_scaler", "nearest", true, false),
			"fsr1_nearest_at_100");
		AssertHasRule(
			SettingConflictRules.DetectConflicts(DefaultMap(("fsr_quality", "native"), ("render_scaler", "fsr2")), "render_scaler", "fsr", true, false),
			"fsr1_vs_native");

		AssertHasRule(
			SettingConflictRules.DetectConflicts(DefaultMap(("render_scaler", "fsr"), ("fsr_quality", "quality"), (Engine_DynamicResolution.EnabledKey, "false")), Engine_DynamicResolution.EnabledKey, "true", true, false),
			"drs_vs_fsr_quality");
		AssertHasRule(
			SettingConflictRules.DetectConflicts(DefaultMap((Engine_DynamicResolution.EnabledKey, "true"), (Engine_DynamicResolution.MinKey, "70"), (Engine_DynamicResolution.MaxKey, "100")), Engine_DynamicResolution.MaxKey, "50", true, false),
			"drs_min_above_max");
	}

	[TestCase]
	public void LatencyHdrAndDriverConflictsAreDetectedAccurately()
	{
		AssertHasRule(
			SettingConflictRules.DetectConflicts(DefaultMap(("render_thread", "true"), (Engine_LowLatency.Key, Engine_LowLatency.Low)), Engine_LowLatency.Key, Engine_LowLatency.Ultra, true, false),
			"ultra_latency_vs_render_thread");
		AssertHasRule(
			SettingConflictRules.DetectConflicts(DefaultMap((Engine_LowLatency.Key, Engine_LowLatency.Low), ("draw_latency_ticks", "0")), "draw_latency_ticks", "2.0", true, false),
			"draw_latency_vs_low_latency");

		// Windows HDR requires D3D12, whereas Linux/macOS do not trigger windows_hdr_vs_vulkan.
		IReadOnlyList<SettingConflict> winHdr = SettingConflictRules.DetectConflicts(
			DefaultMap(("rendering_driver", "vulkan"), ("hdr_output", "false"), ("hdr_2d", "false")),
			"hdr_output",
			"true",
			isWindows: true,
			isMobileRenderer: false);
		AssertHasRule(winHdr, "windows_hdr_vs_vulkan");
		AssertHasRule(winHdr, "hdr_output_vs_hdr2d");

		IReadOnlyList<SettingConflict> linuxHdr = SettingConflictRules.DetectConflicts(
			DefaultMap(("rendering_driver", "vulkan"), ("hdr_output", "false"), ("hdr_2d", "true")),
			"hdr_output",
			"true",
			isWindows: false,
			isMobileRenderer: false);
		AssertThat(linuxHdr.Any(c => c.RuleId == "windows_hdr_vs_vulkan")).IsFalse();

		AssertHasRule(
			SettingConflictRules.DetectConflicts(DefaultMap(("hdr_peak_nits", "400"), ("hdr_reference_nits", "200")), "hdr_reference_nits", "500", true, false),
			"hdr_white_above_peak");
		AssertHasRule(
			SettingConflictRules.DetectConflicts(DefaultMap(("vsync_mode", "adaptive"), ("rendering_driver", "vulkan")), "rendering_driver", "d3d12", true, false),
			"d3d12_vs_adaptive_vsync");
		AssertHasRule(
			SettingConflictRules.DetectConflicts(DefaultMap(("renderdoc", "true"), ("rendering_driver", "vulkan")), "rendering_driver", "d3d12", true, false),
			"renderdoc_vs_d3d12");
	}

	[TestCase]
	public void ClassicModernShadersLightingAndTextureConflictsWork()
	{
		var modernActive = DefaultMap(
			("lighting_model", "modern"),
			("sdfgi_enabled", "true"),
			("dynamic_sky_and_weather", "true"),
			("dynamic_sky_lighting_override", "true"),
			("dynamic_sky_cloud_shadows", "true"));
		IReadOnlyList<SettingConflict> toClassic = SettingConflictRules.DetectConflicts(modernActive, "lighting_model", "classic", true, false);
		AssertHasRule(toClassic, "classic_vs_sdfgi");
		AssertHasRule(toClassic, "classic_vs_cloud_shadows");

		AssertHasRule(
			SettingConflictRules.DetectConflicts(DefaultMap(("lighting_model", "classic"), ("prop_probe_bake_weight", "true")), "lighting_model", "modern", true, false),
			"modern_vs_prop_probe_weight");
		AssertHasRule(
			SettingConflictRules.DetectConflicts(DefaultMap(("shader_variant", "full"), ("dynamic_sky_and_weather", "true"), ("dynamic_sky_surface_weather", "true")), "shader_variant", "lite", true, false),
			"lite_vs_surface_weather");
		AssertHasRule(
			SettingConflictRules.DetectConflicts(DefaultMap(("shader_variant", "lite"), ("terrain_normal_maps", "true")), "shader_variant", "lite_flat", true, false),
			"flat_terrain_vs_normal_maps");
		AssertHasRule(
			SettingConflictRules.DetectConflicts(DefaultMap(("shader_variant", "lite"), ("sun_shadows", "true"), ("lite_shadowless", "false")), "lite_shadowless", "true", true, false),
			"shadowless_vs_sun_shadows");
		AssertHasRule(
			SettingConflictRules.DetectConflicts(DefaultMap(("shader_variant", "full"), ("lite_shadowless", "false")), "lite_shadowless", "true", true, false),
			"shadowless_vs_full_variant");

		// sun_shadows=true vs sun_shadow_distance=0 conflicts, while sun_shadows=false + 200 does NOT conflict.
		AssertHasRule(
			SettingConflictRules.DetectConflicts(DefaultMap(("sun_shadows", "false"), ("sun_shadow_distance", "0")), "sun_shadows", "true", true, false),
			"sun_shadows_vs_zero_distance");
		IReadOnlyList<SettingConflict> validThemeGated = SettingConflictRules.DetectConflicts(
			DefaultMap(("sun_shadows", "true"), ("sun_shadow_distance", "200")),
			"sun_shadows",
			"false",
			isWindows: true,
			isMobileRenderer: true);
		AssertThat(validThemeGated.Any(c => c.RuleId == "sun_shadows_vs_zero_distance")).IsFalse();

		AssertHasRule(
			SettingConflictRules.DetectConflicts(DefaultMap(("shader_variant", "full"), ("dynamic_sky_and_weather", "true"), ("dynamic_sky_lighting_override", "false"), ("dynamic_sky_cloud_shadows", "false")), "dynamic_sky_cloud_shadows", "true", true, false),
			"cloud_shadows_vs_lighting_override");

		AssertHasRule(
			SettingConflictRules.DetectConflicts(DefaultMap(("texture_orm_enabled", "true"), ("texture_orm_height_enabled", "true")), "texture_orm_enabled", "false", true, false),
			"orm_off_vs_height");
		AssertHasRule(
			SettingConflictRules.DetectConflicts(DefaultMap(("texture_orm_enabled", "true"), ("texture_orm_height_enabled", "true"), ("parallax_quality", "medium")), "texture_orm_height_enabled", "false", true, false),
			"parallax_vs_orm_height");
		AssertHasRule(
			SettingConflictRules.DetectConflicts(DefaultMap(("texture_upscaling_enabled", "false"), ("texture_upscaling_when", "off")), "texture_upscaling_enabled", "true", true, false),
			"upscale_enabled_vs_when_off");
		AssertHasRule(
			SettingConflictRules.DetectConflicts(DefaultMap(("texture_upscaling_enabled", "false"), ("texture_compression_quality", "standard")), "texture_compression_quality", "high", true, false),
			"bc7_vs_upscale_off");
		AssertHasRule(
			SettingConflictRules.DetectConflicts(DefaultMap(("mouse_input", "true"), ("mouse_lock", "true")), "mouse_input", "false", true, false),
			"mouse_off_vs_lock");
		AssertHasRule(
			SettingConflictRules.DetectConflicts(DefaultMap(("rexnet", "false"), (Engine_CoopChat.Key, "false")), Engine_CoopChat.Key, "true", true, false),
			"coop_chat_vs_rexnet");
		AssertHasRule(
			SettingConflictRules.DetectConflicts(DefaultMap(("tracy", "false"), ("tracy_advanced", "false")), "tracy_advanced", "true", true, false),
			"tracy_advanced_vs_tracy");
	}

	[TestCase]
	public void EveryBuiltInPresetHasZeroBatchConflictsAcrossDesktopAndMobile()
	{
		string[] presets =
		{
			GraphicsPresets.UltraLow,
			GraphicsPresets.Low,
			GraphicsPresets.Balanced,
			GraphicsPresets.High,
			GraphicsPresets.Ultra,
		};

		foreach (bool mobile in new[] { false, true })
		{
			SettingMetadata.CapabilitiesOverride = mobile ? SettingMetadata.MobilePhone : SettingMetadata.DesktopForwardPlus;
			Dictionary<string, string> baseline = DefaultMap(
				("shader_variant", mobile ? "lite" : "full"),
				("taa", "false"),
				("render_scaler", "bilinear"),
				("fsr_quality", "custom"),
				("dynamic_sky_lighting_override", "true"),
				("dynamic_sky_cloud_shadows", "false"),
				("dynamic_sky_surface_weather", "false"),
				("parallax_quality", "off"),
				(Engine_SkinSurfaces.Key, "false"),
				("terrain_normal_maps", "true"),
				("sun_shadow_distance", "200"),
				("texture_orm_enabled", "true"),
				("texture_orm_height_enabled", "false"));

			foreach (string preset in presets)
			{
				IReadOnlyDictionary<string, string>? changes = GraphicsPresets.Values(preset);
				AssertThat(changes).IsNotNull();
				IReadOnlyList<SettingConflict> conflicts = SettingConflictRules.DetectBatchConflicts(
					baseline,
					changes!,
					isWindows: !mobile,
					isMobileRenderer: mobile);
				AssertThat(conflicts.Count)
					.OverrideFailureMessage($"Preset {preset} on {(mobile ? "Mobile" : "Desktop")} had conflicts: {string.Join(", ", conflicts.Select(c => c.RuleId))}")
					.IsEqual(0);
			}
		}
	}

	[TestCase]
	public void EveryCVarAndCompositeControlHasPlainHelpAndCompleteOptionCoverage()
	{
		AssertThat(SettingHelpText.ForLook()).Contains("Modern (Fable)");
		AssertThat(SettingHelpText.ForLook()).Contains("Modern (Filmic)");
		AssertThat(SettingHelpText.ForLook()).Contains("Classic");
		AssertThat(SettingHelpText.ForGraphicsPreset()).Contains("Balanced");
		AssertThat(SettingHelpText.ForWindowMode()).Contains("Windowed");
		AssertThat(SettingHelpText.ForWindowMode()).Contains("Borderless Windowed");
		AssertThat(SettingHelpText.ForHdrPeakNits()).Contains("1000");
		AssertThat(SettingHelpText.ForHdrReferenceNits()).Contains("200");

		var missing = new HashSet<string>(StringComparer.Ordinal);
		foreach (bool mobile in new[] { false, true })
		{
			SettingMetadata.CapabilitiesOverride = mobile ? SettingMetadata.MobilePhone : SettingMetadata.DesktopForwardPlus;
			foreach (RuntimeCVarDefinition def in RuntimeCVarSet.All)
			{
				string help = SettingHelpText.ForSetting(def, null);
				AssertThat(string.IsNullOrWhiteSpace(help)).IsFalse();
				AssertThat(help).Contains("Key: " + def.Name);
				if (!SettingHelpText.CoversAllAllowedOptions(def))
				{
					missing.Add(def.Name);
				}
			}
		}

		AssertThat(missing.Count)
			.OverrideFailureMessage($"Missing per-option help entries for: [{string.Join(", ", missing.OrderBy(k => k))}]")
			.IsEqual(0);
	}

	[TestCase, RequireGodotRuntime]
	public async Task AllLauncherSettingsRenderHoverInfoIconsAndCustomTooltips()
	{
		SettingMetadata.CapabilitiesOverride = SettingMetadata.DesktopForwardPlus;
		var model = new RuntimeSettingsModel();
		model.Reload();
		model.Save();

		var tree = (SceneTree)Engine.GetMainLoop();
		var holder = new Control { Size = new Vector2(1000, 760) };
		var panel = new SettingsPanel { Size = new Vector2(1000, 760) };
		holder.AddChild(panel);
		tree.Root.AddChild(holder);
		try
		{
			panel.Configure(null, 16, SmartStyle.FromTheme(Colors.White, Colors.Black));
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

			var collectedKeys = new HashSet<string>(StringComparer.Ordinal);
			Button[] initialTabs = panel.TabBar.GetChildren()
				.OfType<Button>()
				.Where(b => !b.IsQueuedForDeletion())
				.ToArray();
			AssertThat(initialTabs.Length).IsGreater(0);

			for (int i = 0; i < initialTabs.Length; i++)
			{
				// Re-fetch live tab buttons each iteration because clicking a tab rebuilds TabBar.
				Button tabBtn = panel.TabBar.GetChildren()
					.OfType<Button>()
					.Where(b => !b.IsQueuedForDeletion())
					.ElementAt(i);
				string tabLabel = tabBtn.Text;
				tabBtn.EmitSignal(BaseButton.SignalName.Pressed);
				await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
				await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

				// Expand any collapsed Advanced accordion in the active tab so every control row is inspected.
				int advCount = CollectDescendants<Button>(panel)
					.Count(b => !b.IsQueuedForDeletion() && b.Text.Contains("Advanced", StringComparison.Ordinal));
				for (int j = 0; j < advCount; j++)
				{
					Button adv = CollectDescendants<Button>(panel)
						.Where(b => !b.IsQueuedForDeletion() && b.Text.Contains("Advanced", StringComparison.Ordinal))
						.ElementAt(j);
					adv.EmitSignal(BaseButton.SignalName.Pressed);
					await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
				}

				List<SettingInfoIcon> icons = CollectDescendants<SettingInfoIcon>(panel);
				int cardCount = CollectDescendants<VBoxContainer>(panel).Count;
				int controlCount = CollectDescendants<Control>(panel).Count;
				AssertThat(icons.Count)
					.OverrideFailureMessage($"Tab {panel.ActiveTab} (i={i}, text='{tabLabel}', vboxes={cardCount}, controls={controlCount}, labels=[{string.Join(", ", CollectDescendants<Label>(panel).Select(l => l.Text))}]) had 0 info icons.")
					.IsGreater(0);
				foreach (SettingInfoIcon icon in icons)
				{
					AssertThat(string.IsNullOrWhiteSpace(icon.TooltipText))
						.OverrideFailureMessage($"Empty TooltipText on SettingInfoIcon '{icon.SettingKey}'")
						.IsFalse();
					collectedKeys.Add(icon.SettingKey);
				}
			}

			AssertThat(collectedKeys.Contains("visual_look")).IsTrue();
			AssertThat(collectedKeys.Contains(GraphicsPresets.Key)).IsTrue();
			AssertThat(collectedKeys.Contains("window_mode")).IsTrue();
			AssertThat(collectedKeys.Contains("render_scaler")).IsTrue();
			AssertThat(collectedKeys.Contains(Refii.Audio.Engine_AudioSettings.MasterVolumeKey)).IsTrue();
			AssertThat(collectedKeys.Contains(Refii.Audio.Engine_AudioSettings.MuteKey)).IsTrue();

			SettingInfoIcon sample = CollectDescendants<SettingInfoIcon>(panel).First();
			var tooltipNode = (Control)sample._MakeCustomTooltip(sample.TooltipText);
			try
			{
				AssertThat(tooltipNode is PanelContainer).IsTrue();
				Label? tipLabel = CollectDescendants<Label>(tooltipNode).FirstOrDefault();
				AssertThat(tipLabel).IsNotNull();
				AssertThat(tipLabel!.Text).IsEqual(sample.TooltipText);
			}
			finally
			{
				tooltipNode.QueueFree();
			}

			// Verify LightingSettingsDialog info icons
			var lightingDialog = new LightingSettingsDialog(model, SmartStyle.FromTheme(Colors.White, Colors.Black), null, 16, () => { });
			holder.AddChild(lightingDialog);
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			List<SettingInfoIcon> lightingIcons = CollectDescendants<SettingInfoIcon>(lightingDialog);
			AssertThat(lightingIcons.Count).IsGreater(20);
			AssertThat(lightingIcons.Any(i => i.SettingKey == "placed_light_range")).IsTrue();
			AssertThat(lightingIcons.Any(i => i.SettingKey == "placed_shadow_range")).IsTrue();
			AssertThat(lightingIcons.Any(i => i.SettingKey == "sun_shadows")).IsTrue();
			foreach (SettingInfoIcon icon in lightingIcons)
			{
				AssertThat(string.IsNullOrWhiteSpace(icon.TooltipText)).IsFalse();
			}

			// Verify HdrSettingsDialog info icons
			var hdrDialog = new HdrSettingsDialog(model, SmartStyle.FromTheme(Colors.White, Colors.Black), null, 16, () => { });
			holder.AddChild(hdrDialog);
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			List<SettingInfoIcon> hdrIcons = CollectDescendants<SettingInfoIcon>(hdrDialog);
			AssertThat(hdrIcons.Count).IsEqual(2);
			AssertThat(hdrIcons.Any(i => i.SettingKey == "hdr_peak_nits")).IsTrue();
			AssertThat(hdrIcons.Any(i => i.SettingKey == "hdr_reference_nits")).IsTrue();
			foreach (SettingInfoIcon icon in hdrIcons)
			{
				AssertThat(string.IsNullOrWhiteSpace(icon.TooltipText)).IsFalse();
			}
		}
		finally
		{
			panel.ActiveConflictDialog?.QueueFree();
			holder.QueueFree();
		}
	}

	[TestCase, RequireGodotRuntime]
	public async Task SettingsPanelConflictDialogCancelOverrideAndResolveWorkEndToEnd()
	{
		SettingMetadata.CapabilitiesOverride = SettingMetadata.DesktopForwardPlus;

		var seed = new RuntimeSettingsModel();
		seed.Reload();
		seed.Values["render_scaler"] = "bilinear";
		seed.Values["taa"] = "true";
		seed.Values["msaa"] = "4";
		seed.Values["screen_space_aa"] = "off";
		seed.Save();

		var tree = (SceneTree)Engine.GetMainLoop();
		var holder = new Control { Size = new Vector2(1000, 760) };
		var panel = new SettingsPanel { Size = new Vector2(1000, 760) };
		holder.AddChild(panel);
		tree.Root.AddChild(holder);
		try
		{
			panel.Configure(null, 16, SmartStyle.FromTheme(Colors.White, Colors.Black));
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

			// Open Display tab where TAA, MSAA, and Render Scaler live.
			string displayFullTitle = SettingMetadata.TabFullName(SettingsTab.Display);
			Button displayBtn = panel.TabBar.GetChildren().OfType<Button>().First(b => b.TooltipText == displayFullTitle);
			displayBtn.EmitSignal(BaseButton.SignalName.Pressed);
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

			RuntimeCVarDefinition scalerDef = RuntimeCVarSet.All.First(d => d.Name == "render_scaler");
			List<RuntimeCVarOption> scalerOptions = RuntimeSettingsModel.OptionsFor(scalerDef, seed.Values);
			int bilinearIdx = scalerOptions.FindIndex(o => o.Value == "bilinear");
			int fsr2Idx = scalerOptions.FindIndex(o => o.Value == "fsr2");
			AssertThat(bilinearIdx).IsGreaterEqual(0);
			AssertThat(fsr2Idx).IsGreaterEqual(0);

			// 1. Cancel reverts selection and keeps saved values unchanged.
			OptionButton scalerDropdown = FindRowEditor<OptionButton>(panel, "render_scaler");
			scalerDropdown.Select(fsr2Idx);
			scalerDropdown.EmitSignal(OptionButton.SignalName.ItemSelected, fsr2Idx);
			AssertThat(panel.ActiveConflictDialog).IsNotNull();
			AssertThat(panel.ActiveConflictDialog!.ConflictCount).IsEqual(2);

			panel.ActiveConflictDialog.TriggerCancelForTest();
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			AssertThat(panel.ActiveConflictDialog).IsNull();
			AssertThat(FindRowEditor<OptionButton>(panel, "render_scaler").Selected).IsEqual(bilinearIdx);

			var check = new RuntimeSettingsModel();
			check.Reload();
			AssertThat(check.Values["render_scaler"]).IsEqual("bilinear");
			AssertThat(check.Values["taa"]).IsEqual("true");
			AssertThat(check.Values["msaa"]).IsEqual("4");

			// 2. Override applies render_scaler=fsr2 without modifying taa or msaa.
			scalerDropdown = FindRowEditor<OptionButton>(panel, "render_scaler");
			scalerDropdown.Select(fsr2Idx);
			scalerDropdown.EmitSignal(OptionButton.SignalName.ItemSelected, fsr2Idx);
			AssertThat(panel.ActiveConflictDialog).IsNotNull();
			panel.ActiveConflictDialog!.TriggerOverrideForTest();
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			AssertThat(panel.ActiveConflictDialog).IsNull();

			check.Reload();
			AssertThat(check.Values["render_scaler"]).IsEqual("fsr2");
			AssertThat(check.Values["taa"]).IsEqual("true");
			AssertThat(check.Values["msaa"]).IsEqual("4");

			// Switch back to bilinear (no conflicts) so we can test Resolve & Apply cleanly.
			scalerDropdown = FindRowEditor<OptionButton>(panel, "render_scaler");
			scalerDropdown.Select(bilinearIdx);
			scalerDropdown.EmitSignal(OptionButton.SignalName.ItemSelected, bilinearIdx);
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			AssertThat(panel.ActiveConflictDialog).IsNull();

			// 3. Resolve & Apply enables fsr2 AND turns taa=false and msaa=0.
			scalerDropdown = FindRowEditor<OptionButton>(panel, "render_scaler");
			scalerDropdown.Select(fsr2Idx);
			scalerDropdown.EmitSignal(OptionButton.SignalName.ItemSelected, fsr2Idx);
			AssertThat(panel.ActiveConflictDialog).IsNotNull();
			AssertThat(panel.ActiveConflictDialog!.ConflictCount).IsEqual(2);

			panel.ActiveConflictDialog.TriggerResolveForTest();
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			AssertThat(panel.ActiveConflictDialog).IsNull();

			check.Reload();
			AssertThat(check.Values["render_scaler"]).IsEqual("fsr2");
			AssertThat(check.Values["taa"]).IsEqual("false");
			AssertThat(check.Values["msaa"]).IsEqual("0");
		}
		finally
		{
			panel.ActiveConflictDialog?.QueueFree();
			holder.QueueFree();
		}
	}

	[TestCase, RequireGodotRuntime]
	public async Task HdrAndLightingDialogsDetectConflictsCancelAndResolve()
	{
		SettingMetadata.CapabilitiesOverride = SettingMetadata.DesktopForwardPlus;

		var model = new RuntimeSettingsModel();
		model.Reload();
		model.Values["hdr_peak_nits"] = "400";
		model.Values["hdr_reference_nits"] = "200";
		model.Values["sun_shadows"] = "false";
		model.Values["sun_shadow_distance"] = "0";
		model.Save();

		var tree = (SceneTree)Engine.GetMainLoop();
		var holder = new Control { Size = new Vector2(1000, 760) };
		tree.Root.AddChild(holder);
		try
		{
			// HDR modal conflict: Paper White 500 > Peak 400
			var hdrDialog = new HdrSettingsDialog(model, SmartStyle.FromTheme(Colors.White, Colors.Black), null, 16, () => { });
			holder.AddChild(hdrDialog);
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

			List<SpinBox> hdrSpins = CollectDescendants<SpinBox>(hdrDialog);
			AssertThat(hdrSpins.Count).IsEqual(2);
			SpinBox peakSpin = hdrSpins[0];
			SpinBox whiteSpin = hdrSpins[1];

			whiteSpin.Value = 500;
			AssertThat(hdrDialog.ActiveConflictDialog).IsNotNull();
			hdrDialog.ActiveConflictDialog!.TriggerCancelForTest();
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			AssertThat(whiteSpin.Value).IsEqual(200);
			AssertThat(model.Values["hdr_reference_nits"]).IsEqual("200");

			whiteSpin.Value = 500;
			AssertThat(hdrDialog.ActiveConflictDialog).IsNotNull();
			hdrDialog.ActiveConflictDialog!.TriggerResolveForTest();
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			AssertThat(model.Values["hdr_reference_nits"]).IsEqual("500");
			AssertThat(model.Values["hdr_peak_nits"]).IsEqual("500");
			AssertThat(peakSpin.Value).IsEqual(500);

			// Lighting modal conflict: enabling sun_shadows with sun_shadow_distance = 0
			var lightingDialog = new LightingSettingsDialog(model, SmartStyle.FromTheme(Colors.White, Colors.Black), null, 16, () => { });
			holder.AddChild(lightingDialog);
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

			SettingInfoIcon sunIcon = CollectDescendants<SettingInfoIcon>(lightingDialog).First(i => i.SettingKey == "sun_shadows");
			CheckBox sunToggle = sunIcon.GetParent()!.GetChildren().OfType<CheckBox>().Single();
			sunToggle.ButtonPressed = true;
			AssertThat(lightingDialog.ActiveConflictDialog).IsNotNull();
			lightingDialog.ActiveConflictDialog!.TriggerResolveForTest();
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

			AssertThat(model.Values["sun_shadows"]).IsEqual("true");
			AssertThat(model.Values["sun_shadow_distance"]).IsEqual("200");
		}
		finally
		{
			holder.QueueFree();
		}
	}

	[TestCase]
	public void UnrelatedEditsDoNotRetriggerPreExistingOverriddenConflicts()
	{
		// H2: Pre-existing overridden conflict (fsr2 + msaa=4, mouse_input=false + mouse_lock=true)
		// must not fire when editing an unrelated setting.
		Dictionary<string, string> cur = DefaultMap(
			("render_scaler", "fsr2"),
			("msaa", "4"),
			("mouse_input", "false"),
			("mouse_lock", "true"),
			("tracy", "false"),
			("tracy_advanced", "true"));

		IReadOnlyList<SettingConflict> unrelated = SettingConflictRules.DetectConflicts(
			cur, "fov", "80", isWindows: true, isMobileRenderer: false);
		AssertThat(unrelated.Count).IsEqual(0);
	}

	[TestCase]
	public void DisablingSubOptionsWhileParentIsOffProducesZeroConflicts()
	{
		// M9: Turning sub-options OFF or to 0 while their parent is OFF must not suggest turning the parent ON.
		AssertThat(SettingConflictRules.DetectConflicts(
			DefaultMap(("sdfgi_enabled", "false"), ("gi_half_resolution", "true")),
			"gi_half_resolution", "false", true, false).Count).IsEqual(0);
		AssertThat(SettingConflictRules.DetectConflicts(
			DefaultMap(("placed_light_shadows", "false"), ("placed_shadow_limit", "4")),
			"placed_shadow_limit", "0", true, false).Count).IsEqual(0);
		AssertThat(SettingConflictRules.DetectConflicts(
			DefaultMap(("video_skip", "false"), ("video_skip_after", "5")),
			"video_skip_after", "0", true, false).Count).IsEqual(0);
		AssertThat(SettingConflictRules.DetectConflicts(
			DefaultMap(("render_scaler", "bilinear"), ("fsr_sharpness", "0.5")),
			"fsr_sharpness", "0", true, false).Count).IsEqual(0);
		AssertThat(SettingConflictRules.DetectConflicts(
			DefaultMap(("dynamic_sky_and_weather", "false"), ("dynamic_sky_cloud_shadows", "true")),
			"dynamic_sky_cloud_shadows", "false", true, false).Count).IsEqual(0);
	}

	[TestCase]
	public void LiteVsSurfaceWeatherRequiresDynamicSkyAndResolutionsAvoidSecondaryConflicts()
	{
		// M10: lite_vs_surface_weather should not fire when dynamic_sky_and_weather is false.
		IReadOnlyList<SettingConflict> noDynSky = SettingConflictRules.DetectConflicts(
			DefaultMap(("shader_variant", "full"), ("dynamic_sky_and_weather", "false"), ("dynamic_sky_surface_weather", "true")),
			"shader_variant", "lite", true, false);
		AssertThat(noDynSky.Any(c => c.RuleId == "lite_vs_surface_weather")).IsFalse();

		// M13a: Windows d3d12 + hdr_output=true + vsync_mode->adaptive must suggest vsync_mode=mailbox (not vulkan).
		IReadOnlyList<SettingConflict> hdrAdaptive = SettingConflictRules.DetectConflicts(
			DefaultMap(("rendering_driver", "d3d12"), ("hdr_output", "true"), ("hdr_2d", "true"), ("vsync_mode", "mailbox")),
			"vsync_mode", "adaptive", isWindows: true, isMobileRenderer: false);
		AssertHasRule(hdrAdaptive, "d3d12_vs_adaptive_vsync");
		SettingConflict adaptiveConflict = hdrAdaptive.First(c => c.RuleId == "d3d12_vs_adaptive_vsync");
		AssertThat(adaptiveConflict.ConflictingSettings.Any(a => a.Key == "vsync_mode" && a.SuggestedValue == "mailbox")).IsTrue();
		AssertThat(adaptiveConflict.ConflictingSettings.Any(a => a.Key == "rendering_driver" && a.SuggestedValue == "vulkan")).IsFalse();

		// M13b: Windows vulkan + vsync_mode=adaptive + hdr_output->true suggests both d3d12 and vsync_mode=mailbox.
		IReadOnlyList<SettingConflict> hdrOnVulkan = SettingConflictRules.DetectConflicts(
			DefaultMap(("rendering_driver", "vulkan"), ("vsync_mode", "adaptive"), ("hdr_output", "false"), ("hdr_2d", "true")),
			"hdr_output", "true", isWindows: true, isMobileRenderer: false);
		AssertHasRule(hdrOnVulkan, "windows_hdr_vs_vulkan");
		SettingConflict hdrConflict = hdrOnVulkan.First(c => c.RuleId == "windows_hdr_vs_vulkan");
		AssertThat(hdrConflict.ConflictingSettings.Any(a => a.Key == "rendering_driver" && a.SuggestedValue == "d3d12")).IsTrue();
		AssertThat(hdrConflict.ConflictingSettings.Any(a => a.Key == "vsync_mode" && a.SuggestedValue == "mailbox")).IsTrue();

		// M13c: Resolving lite_vs_parallax to full also clears lite_shadowless=true so no secondary conflict arises.
		IReadOnlyList<SettingConflict> liteShadowlessParallax = SettingConflictRules.DetectConflicts(
			DefaultMap(("shader_variant", "lite"), ("lite_shadowless", "true"), ("parallax_quality", "off")),
			"parallax_quality", "medium", isWindows: true, isMobileRenderer: false);
		AssertHasRule(liteShadowlessParallax, "lite_vs_parallax");
		SettingConflict parallaxConflict = liteShadowlessParallax.First(c => c.RuleId == "lite_vs_parallax");
		AssertThat(parallaxConflict.ConflictingSettings.Any(a => a.Key == "shader_variant" && a.SuggestedValue == "full")).IsTrue();
		AssertThat(parallaxConflict.ConflictingSettings.Any(a => a.Key == "lite_shadowless" && a.SuggestedValue == "false")).IsTrue();
	}

	private static T FindRowEditor<T>(Node root, string settingKey) where T : Control
	{
		SettingInfoIcon icon = CollectDescendants<SettingInfoIcon>(root)
			.First(i => i.SettingKey == settingKey);
		Node row = icon.GetParent()!;
		T? direct = row.GetChildren().OfType<T>().FirstOrDefault();
		if (direct is not null)
		{
			return direct;
		}

		T? nested = CollectDescendants<T>(row).FirstOrDefault();
		if (nested is null)
		{
			throw new InvalidOperationException($"Could not find {typeof(T).Name} in row '{settingKey}'.");
		}

		return nested;
	}

	private static List<T> CollectDescendants<T>(Node root) where T : Node
	{
		var results = new List<T>();
		void Visit(Node current)
		{
			foreach (Node child in current.GetChildren())
			{
				if (child.IsQueuedForDeletion())
				{
					continue;
				}

				if (child is T match)
				{
					results.Add(match);
				}

				Visit(child);
			}
		}

		Visit(root);
		return results;
	}
}
