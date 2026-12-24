using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Refii.Launcher.Core;

/// <summary>A single setting adjustment proposed to resolve an active configuration conflict.</summary>
public readonly record struct SettingAdjustment(
	string Key,
	string CurrentValue,
	string SuggestedValue,
	string SettingLabel,
	string CurrentDisplay,
	string SuggestedDisplay);

/// <summary>An individual setting conflict with its explanation and concrete resolution(s).</summary>
public sealed record SettingConflict(
	string RuleId,
	string Title,
	string Explanation,
	IReadOnlyList<SettingAdjustment> ConflictingSettings);

/// <summary>
/// Pure-C# interaction and conflict rules across runtime settings so the launcher can warn players
/// clearly, explain each conflict individually, and let them resolve or override before saving.
/// </summary>
public static class SettingConflictRules
{
	/// <summary>Detects conflicts introduced by changing <paramref name="changedKey"/> to <paramref name="proposedValue"/>.</summary>
	public static IReadOnlyList<SettingConflict> DetectConflicts(
		IReadOnlyDictionary<string, string> currentValues,
		string changedKey,
		string proposedValue,
		bool isWindows,
		bool isMobileRenderer)
	{
		if (string.IsNullOrWhiteSpace(changedKey))
		{
			return Array.Empty<SettingConflict>();
		}

		string prev = ValueOf(currentValues, changedKey);
		if (SameSettingValue(changedKey, prev, proposedValue))
		{
			return Array.Empty<SettingConflict>();
		}

		var proposed = new Dictionary<string, string>(StringComparer.Ordinal)
		{
			[changedKey] = proposedValue,
		};
		return EvaluateConflicts(currentValues, proposed, changedKey, proposedValue, isWindows, isMobileRenderer);
	}

	/// <summary>
	/// The conflicts that <paramref name="key"/> has as things stand, each with what else could change instead of it.
	/// Unlike <see cref="DetectConflicts"/>, which is asked before a change, this describes values that are already chosen.
	/// </summary>
	public static IReadOnlyList<SettingConflict> Standing(
		IReadOnlyDictionary<string, string> values, string key, bool isWindows, bool isMobileRenderer)
	{
		string value = ValueOf(values, key);
		var chosen = new Dictionary<string, string>(StringComparer.Ordinal) { [key] = value };
		return EvaluateConflicts(values, chosen, key, value, isWindows, isMobileRenderer)
			.Select(conflict => conflict with { ConflictingSettings = conflict.ConflictingSettings.Where(other => other.Key != key).ToList() })
			.Where(conflict => conflict.ConflictingSettings.Count != 0)
			.ToList();
	}

	/// <summary>Detects conflicts between a batch of proposed changes (such as a Look or Graphics Preset) and remaining settings.</summary>
	public static IReadOnlyList<SettingConflict> DetectBatchConflicts(
		IReadOnlyDictionary<string, string> currentValues,
		IReadOnlyDictionary<string, string> proposedChanges,
		bool isWindows,
		bool isMobileRenderer)
	{
		if (proposedChanges.Count == 0)
		{
			return Array.Empty<SettingConflict>();
		}

		return EvaluateConflicts(currentValues, proposedChanges, singleChangedKey: null, singleProposedValue: null, isWindows, isMobileRenderer);
	}

	/// <summary>Friendly UI label for a CVar or synthetic conflict key.</summary>
	public static string LabelOf(string key)
	{
		if (SettingMetadata.Label(key) is { } plain && plain.Length != 0)
		{
			return plain;
		}

		if (RuntimeCVarSet.TryGet(key, out RuntimeCVarDefinition? def))
		{
			return SettingMetadata.Classify(def).Label;
		}

		return key;
	}

	/// <summary>Human-readable display value for <paramref name="key"/> and raw value <paramref name="rawValue"/>.</summary>
	public static string FormatValue(string key, string rawValue)
	{
		string trimmed = (rawValue ?? string.Empty).Trim().Trim('"');
		if (RuntimeCVarSet.TryGet(key, out RuntimeCVarDefinition? def))
		{
			if (def.Type == RuntimeCVarType.Bool)
			{
				return NormalizeBool(trimmed) ? "On" : "Off";
			}

			List<RuntimeCVarOption> options = RuntimeSettingsModel.ParseAllowedValues(def.AllowedValues);
			for (int i = 0; i < options.Count; i++)
			{
				if (string.Equals(options[i].Value, trimmed, StringComparison.OrdinalIgnoreCase))
				{
					return options[i].Label;
				}
			}

			if (key == "display_resolution" && string.Equals(trimmed, "native", StringComparison.OrdinalIgnoreCase))
			{
				return "Match Window";
			}

			SettingPresentation meta = SettingMetadata.Classify(def);
			if (meta.Range is { } range &&
				double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out double numeric))
			{
				if (range.ZeroLabel is not null && Math.Abs(numeric) < 1e-6)
				{
					return range.ZeroLabel;
				}

				string formattedNum = def.Type == RuntimeCVarType.Int
					? ((int)Math.Round(numeric)).ToString(CultureInfo.InvariantCulture)
					: numeric.ToString("0.##", CultureInfo.InvariantCulture);
				return formattedNum + range.Suffix;
			}
		}
		else if (string.Equals(trimmed, "true", StringComparison.OrdinalIgnoreCase))
		{
			return "On";
		}
		else if (string.Equals(trimmed, "false", StringComparison.OrdinalIgnoreCase))
		{
			return "Off";
		}

		return trimmed;
	}

	private static IReadOnlyList<SettingConflict> EvaluateConflicts(
		IReadOnlyDictionary<string, string> currentValues,
		IReadOnlyDictionary<string, string> proposedChanges,
		string? singleChangedKey,
		string? singleProposedValue,
		bool isWindows,
		bool isMobileRenderer)
	{
		var merged = new Dictionary<string, string>(currentValues, StringComparer.Ordinal);
		foreach ((string key, string val) in proposedChanges)
		{
			merged[key] = val;
		}

		bool IsChanged(string key) => proposedChanges.ContainsKey(key);
		bool SingleEdit(string key) => string.Equals(singleChangedKey, key, StringComparison.Ordinal);

		string Get(string key) => ValueOf(merged, key);
		bool GetBool(string key) => NormalizeBool(Get(key));
		int GetInt(string key, int fallback = 0) => RuntimeSettingsModel.ParseInt(Get(key), fallback.ToString(CultureInfo.InvariantCulture));
		double GetDouble(string key, double fallback = 0.0) => RuntimeSettingsModel.ParseDouble(Get(key), fallback.ToString(CultureInfo.InvariantCulture));
		string GetToken(string key) => Get(key).Trim().Trim('"').ToLowerInvariant();

		var conflicts = new List<SettingConflict>();
		var seenIds = new HashSet<string>(StringComparer.Ordinal);

		SettingAdjustment Adj(string key, string suggestedValue)
		{
			string cur = Get(key);
			return new SettingAdjustment(
				key,
				cur,
				suggestedValue,
				LabelOf(key),
				FormatValue(key, cur),
				FormatValue(key, suggestedValue));
		}

		void AddConflict(string ruleId, string title, string explanation, params SettingAdjustment[] adjustments)
		{
			if (!seenIds.Add(ruleId))
			{
				return;
			}

			// Do not ask to change keys that were already explicitly submitted in the same batch when no other key resolves it,
			// or drop adjustments pointing at keys already holding that suggested value.
			var filtered = new List<SettingAdjustment>(adjustments.Length);
			for (int i = 0; i < adjustments.Length; i++)
			{
				SettingAdjustment a = adjustments[i];
				if (SameSettingValue(a.Key, a.CurrentValue, a.SuggestedValue))
				{
					continue;
				}
				filtered.Add(a);
			}

			if (filtered.Count == 0)
			{
				return;
			}

			// In a batch edit (preset / look), skip internal contradictions between two keys both written in the batch.
			if (singleChangedKey is null && filtered.All(a => proposedChanges.ContainsKey(a.Key)))
			{
				return;
			}

			conflicts.Add(new SettingConflict(ruleId, title, explanation, filtered));
		}

		string scaler = GetToken("render_scaler");
		string fsrQuality = GetToken("fsr_quality");
		bool drsEnabled = GetBool(Refii.Core.Engine_DynamicResolution.EnabledKey);
		int drsMin = GetInt(Refii.Core.Engine_DynamicResolution.MinKey, Refii.Core.Engine_DynamicResolution.DefaultMinScale);
		int drsMax = GetInt(Refii.Core.Engine_DynamicResolution.MaxKey, Refii.Core.Engine_DynamicResolution.DefaultMaxScale);
		int renderScale = GetInt("render_scale_percent", 100);
		bool taa = GetBool("taa");
		int msaa = GetInt("msaa", 0);
		string ssaa = GetToken("screen_space_aa");
		string lowLatency = Refii.Core.Engine_LowLatency.Normalize(Get(Refii.Core.Engine_LowLatency.Key));
		bool renderThread = GetBool("render_thread");
		double drawLatencyTicks = GetDouble("draw_latency_ticks", 0.0);
		bool hdrOutput = GetBool("hdr_output");
		bool hdr2D = GetBool("hdr_2d");
		double hdrRef = GetDouble("hdr_reference_nits", 200.0);
		double hdrPeak = GetDouble("hdr_peak_nits", 1000.0);
		string driver = GetToken("rendering_driver");
		string vsyncMode = GetToken("vsync_mode");
		bool renderDoc = GetBool("renderdoc");

		string lightingModelRaw = GetToken("lighting_model");
		bool classicLighting = lightingModelRaw is "classic" or "fable";

		string shaderVariant = GetToken(Refii.Models.Engine_ShaderVariant.Key);
		if (shaderVariant.Length == 0) shaderVariant = "full";
		bool liteShaders = shaderVariant != "full";
		bool flatTerrainVariant = shaderVariant is "lite_flat" or "ultra_low" or "ultralow";
		bool terrainNormals = GetBool("terrain_normal_maps");
		bool liteShadowless = GetBool(Refii.Models.Engine_ShaderSpecialisation.ShadowlessKey);
		bool sunShadows = GetBool("sun_shadows");
		double sunShadowDist = GetDouble("sun_shadow_distance", 200.0);
		bool placedShadows = GetBool("placed_light_shadows");

		bool dynSky = GetBool("dynamic_sky_and_weather");
		bool cloudShadows = GetBool("dynamic_sky_cloud_shadows");
		bool skyLightingOverride = GetBool("dynamic_sky_lighting_override");
		bool surfaceWeather = GetBool("dynamic_sky_surface_weather");

		bool ormEnabled = GetBool("texture_orm_enabled");
		bool ormHeight = GetBool("texture_orm_height_enabled");
		string parallax = GetToken(Refii.Models.Engine_ParallaxQuality.Key);
		if (parallax.Length == 0) parallax = "offset";
		bool skinScattering = GetBool(Refii.Hero.Engine_SkinSurfaces.Key);

		bool upscalingEnabled = GetBool("texture_upscaling_enabled");
		string upscalingWhen = GetToken("texture_upscaling_when");
		string compressionQuality = GetToken("texture_compression_quality");

		bool mouseInput = GetBool("mouse_input");
		bool mouseLock = GetBool("mouse_lock");
		bool coopChat = GetBool(Refii.Net.Engine_CoopChat.Key);
		bool rexnet = GetBool("rexnet");
		bool tracy = GetBool("tracy");
		bool tracyAdvanced = GetBool("tracy_advanced");

		// 1. FSR 2.2 vs Temporal AA (Forward+ only)
		if (!isMobileRenderer && scaler == "fsr2" && taa)
		{
			if (IsChanged("taa") && !IsChanged("render_scaler"))
			{
				AddConflict(
					"fsr2_vs_taa",
					"FSR 2.2 Already Performs Temporal Anti-Aliasing",
					"FSR 2.2 includes its own temporal anti-aliasing pass, so Godot ignores the separate Temporal AA switch while FSR 2.2 is selected.",
					Adj("render_scaler", "bilinear"));
			}
			else if (IsChanged("render_scaler") || IsChanged("taa"))
			{
				AddConflict(
					"fsr2_vs_taa",
					"FSR 2.2 Replaces Separate Temporal AA",
					"FSR 2.2 performs temporal reconstruction and anti-aliasing on its own, so separate Temporal AA is redundant and ignored.",
					Adj("taa", "false"));
			}
		}

		// 2. FSR 2.2 vs MSAA (Forward+ only)
		if (!isMobileRenderer && scaler == "fsr2" && msaa > 0)
		{
			if (IsChanged("msaa") && !IsChanged("render_scaler"))
			{
				AddConflict(
					"fsr2_vs_msaa",
					"MSAA Conflicts with FSR 2.2 Upscaling",
					"FSR 2.2 works best on jittered single-sample depth and color buffers; hardware MSAA adds heavy resolve cost and interferes with temporal upscaling.",
					Adj("render_scaler", "bilinear"));
			}
			else if (IsChanged("render_scaler") || IsChanged("msaa"))
			{
				AddConflict(
					"fsr2_vs_msaa",
					"FSR 2.2 Conflicts with Hardware MSAA",
					"FSR 2.2 expects a non-MSAA scene buffer for temporal upscaling; leaving MSAA enabled adds unnecessary GPU bandwidth cost.",
					Adj("msaa", "0"));
			}
		}

		// 3. Post-Process AA (FXAA/SMAA) vs Temporal AA / FSR 2.2 (Forward+ only)
		if (!isMobileRenderer && ssaa is "fxaa" or "smaa" && (taa || scaler == "fsr2"))
		{
			if (IsChanged("screen_space_aa") && !IsChanged("taa") && !IsChanged("render_scaler"))
			{
				if (taa)
				{
					AddConflict(
						"ssaa_vs_taa",
						"Post-Process AA Stacks Over Temporal AA",
						"Running FXAA or SMAA on top of Temporal AA blurs edges twice and wastes GPU frame time.",
						Adj("taa", "false"));
				}
				if (scaler == "fsr2")
				{
					AddConflict(
						"ssaa_vs_fsr2",
						"Post-Process AA Stacks Over FSR 2.2",
						"Running FXAA or SMAA before FSR 2.2 softens fine detail that FSR 2.2 relies on for crisp temporal reconstruction.",
						Adj("render_scaler", "bilinear"));
				}
			}
			else if (IsChanged("taa") || IsChanged("render_scaler") || IsChanged("screen_space_aa"))
			{
				AddConflict(
					"ssaa_vs_temporal",
					"Temporal AA Does Not Need FXAA / SMAA",
					"Because temporal anti-aliasing already smooths aliasing and shimmer, leaving FXAA or SMAA enabled adds blur and extra GPU work.",
					Adj("screen_space_aa", "off"));
			}
		}

		// 4. Upscaler (FSR / FSR2 / Nearest) vs 3D Render Scale (Forward+ only, when DRS is off and manual scale is active)
		bool manualScaleActive = !drsEnabled && (scaler == "nearest" || (scaler is "fsr" or "fsr2" && fsrQuality == "custom"));
		bool scalerOrScaleChanged = IsChanged("render_scale_percent") || IsChanged("render_scaler") ||
			IsChanged("fsr_quality") || IsChanged(Refii.Core.Engine_DynamicResolution.EnabledKey);
		if (!isMobileRenderer && manualScaleActive && scaler is "fsr" or "fsr2" or "nearest" && scalerOrScaleChanged)
		{
			if (renderScale > 100)
			{
				if (IsChanged("render_scale_percent") && !IsChanged("render_scaler"))
				{
					AddConflict(
						"scaler_vs_supersample",
						"Supersampling Is Not Supported by This Upscaler",
						"FSR 1.0, FSR 2.2, and Nearest only upscale resolutions at or below 100%, so supersampling above 100% automatically falls back to Bilinear.",
						Adj("render_scaler", "bilinear"));
				}
				else
				{
					string targetScale = scaler == "fsr2" ? "100" : "75";
					AddConflict(
						"scaler_vs_supersample",
						"Upscaler Requires Render Scale At or Below 100%",
						"Godot cannot use FSR or Nearest when 3D Render Scale is above 100%, so scaling falls back to Bilinear.",
						Adj("render_scale_percent", targetScale));
				}
			}
			else if (renderScale == 100 && scaler is "fsr" or "nearest")
			{
				if (IsChanged("render_scale_percent") && !IsChanged("render_scaler"))
				{
					AddConflict(
						"fsr1_nearest_at_100",
						"FSR 1.0 and Nearest Have No Effect at 100%",
						"At 100% native resolution there is nothing to upscale, so FSR 1.0 and Nearest fall back to Bilinear.",
						Adj("render_scaler", "bilinear"));
				}
				else
				{
					AddConflict(
						"fsr1_nearest_at_100",
						"Upscaler Needs a Render Scale Below 100%",
						"At 100% resolution FSR 1.0 and Nearest do nothing and fall back to Bilinear (unlike FSR 2.2 Native).",
						Adj("render_scale_percent", "75"));
				}
			}
		}

		// 4b. DLSS, frame generation and ray tracing (Forward+ only)
		if (!isMobileRenderer)
		{
			bool dlss = scaler is Refii.Core.Engine_Rtx.DlssScaler or Refii.Core.Engine_Rtx.Fsr4Scaler;
			bool generates = Refii.Core.Engine_Rtx.ParseGeneratedFrames(Get(Refii.Core.Engine_Rtx.FrameGenerationKey)) > 0;
			bool Traces(string key) => Refii.Core.Engine_Rtx.NeedsLaunchSwitch(key, Get(key));
			bool rtxChanged = IsChanged("render_scaler") || IsChanged(Refii.Core.Engine_Rtx.FrameGenerationKey);
			string what = scaler == Refii.Core.Engine_Rtx.Fsr4Scaler ? "FSR 4" : dlss ? "DLSS" : "Frame Generation";

			if (dlss && (taa || msaa > 0 || ssaa is "fxaa" or "smaa") &&
				(IsChanged("render_scaler") || IsChanged("taa") || IsChanged("msaa") || IsChanged("screen_space_aa")))
			{
				AddConflict(
					"dlss_vs_aa",
					$"{what} Already Smooths Edges",
					$"{what} is anti-aliasing as well as upscaling, so Temporal AA, MSAA, FXAA and SMAA are not used while it is on.",
					IsChanged("render_scaler")
						? new[] { Adj("taa", "false"), Adj("msaa", "0"), Adj("screen_space_aa", "off") }
						: new[] { Adj("render_scaler", "bilinear") });
			}

			if (dlss && !drsEnabled && fsrQuality == "custom" && renderScale > 100 && scalerOrScaleChanged)
			{
				AddConflict(
					"dlss_vs_supersample",
					$"{what} Requires Render Scale At or Below 100%",
					$"{what} cannot shrink a larger picture, so above 100% scaling falls back to Bilinear.",
					IsChanged("render_scaler") ? Adj("render_scale_percent", "100") : Adj("render_scaler", "bilinear"));
			}

			if ((dlss || generates) && drsEnabled &&
				(rtxChanged || IsChanged(Refii.Core.Engine_DynamicResolution.EnabledKey)))
			{
				AddConflict(
					"rtx_vs_drs",
					$"{what} Turns Dynamic Resolution Off",
					$"Every change of resolution makes {what} start over, so Dynamic Resolution does nothing while it is on.",
					rtxChanged ? [Adj(Refii.Core.Engine_DynamicResolution.EnabledKey, "false")]
						: !dlss ? [Adj(Refii.Core.Engine_Rtx.FrameGenerationKey, "off")]
						: !generates ? [Adj("render_scaler", "bilinear")]
						: [Adj("render_scaler", "bilinear"), Adj(Refii.Core.Engine_Rtx.FrameGenerationKey, "off")]);
			}

			if ((dlss || generates) && driver == "vulkan" && (rtxChanged || IsChanged("rendering_driver")))
			{
				AddConflict(
					"rtx_vs_vulkan",
					$"{what} Needs Direct3D 12",
					$"{what} only works with the Direct3D 12 renderer. With Vulkan it stays off.",
					rtxChanged ? [Adj("rendering_driver", "d3d12")]
						: !dlss ? [Adj(Refii.Core.Engine_Rtx.FrameGenerationKey, "off")]
						: !generates ? [Adj("render_scaler", "bilinear")]
						: [Adj("render_scaler", "bilinear"), Adj(Refii.Core.Engine_Rtx.FrameGenerationKey, "off")]);
			}

			if (Traces(Refii.Core.Engine_Rtx.RayReconstructionKey))
			{
				bool chosen = IsChanged(Refii.Core.Engine_Rtx.RayReconstructionKey);
				SettingAdjustment off = Adj(Refii.Core.Engine_Rtx.RayReconstructionKey, "false");
				if (scaler != Refii.Core.Engine_Rtx.DlssScaler && (chosen || IsChanged("render_scaler")))
				{
					AddConflict(
						"ray_reconstruction_needs_dlss",
						"Ray Reconstruction Needs DLSS",
						"Ray Reconstruction is a part of DLSS, so it does nothing with another upscaler.",
						chosen ? Adj("render_scaler", Refii.Core.Engine_Rtx.DlssScaler) : off);
				}

				if (!classicLighting && !Array.Exists(Refii.Core.Engine_Rtx.NoisyKeys, Traces) &&
					(chosen || Array.Exists(Refii.Core.Engine_Rtx.NoisyKeys, IsChanged)))
				{
					AddConflict(
						"ray_reconstruction_needs_rays",
						"Ray Reconstruction Needs a Ray-Traced Effect",
						"It cleans up what rays draw. Without ray-traced sun or lamp shadows, ambient occlusion, bounced light or reflections, plain DLSS runs.",
						chosen ? Adj(Refii.Core.Engine_Rtx.SunShadowsKey, "medium") : off);
				}
			}

			if (classicLighting)
			{
				string[] traced = Array.FindAll(
					Refii.Core.Engine_Rtx.RayTracingKeys, key => Traces(key) && (IsChanged(key) || IsChanged("lighting_model")));
				if (traced.Length > 0)
				{
					AddConflict(
						"ray_tracing_vs_classic",
						"Ray Tracing Needs the Modern Lighting",
						"The Classic look keeps the original game's light and shadows, so ray tracing does nothing with it.",
						IsChanged("lighting_model")
							? Array.ConvertAll(traced, key => Adj(key, Get(key) is "true" ? "false" : "off"))
							: [Adj("lighting_model", "modern")]);
				}
			}
			else if (Traces(Refii.Core.Engine_Rtx.LeafShadowsKey) && !Traces(Refii.Core.Engine_Rtx.SunShadowsKey) &&
				(IsChanged(Refii.Core.Engine_Rtx.LeafShadowsKey) || IsChanged(Refii.Core.Engine_Rtx.SunShadowsKey)))
			{
				AddConflict(
					"ray_traced_leaves_vs_sun",
					"Ray-Traced Leaf Shadows Need Ray-Traced Sun Shadows",
					"Leaf shadows are part of the sun's traced shadow, so they do nothing while Ray-Traced Sun Shadows is off.",
					IsChanged(Refii.Core.Engine_Rtx.LeafShadowsKey)
						? Adj(Refii.Core.Engine_Rtx.SunShadowsKey, "medium")
						: Adj(Refii.Core.Engine_Rtx.LeafShadowsKey, "false"));
			}

			// What an effect builds on (Engine_Rtx.Needs): turning the effect on asks for it, taking it away (also by a
			// preset) asks to turn the effect off.
			void Builds(string ruleId, string rayKey, string title, string explanation)
			{
				if (classicLighting || !Traces(rayKey))
				{
					return;
				}

				List<(string Key, string Value)> needs = Refii.Core.Engine_Rtx.Needs(rayKey, Get);
				if (needs.Count != 0 && (IsChanged(rayKey) || needs.Exists(need => IsChanged(need.Key))))
				{
					AddConflict(ruleId, title, explanation, IsChanged(rayKey)
						? needs.ConvertAll(need => Adj(need.Key, need.Value)).ToArray()
						: [Adj(rayKey, Get(rayKey) is "true" ? "false" : "off")]);
				}
			}

			Builds("ray_traced_sun_needs_sun_shadows", Refii.Core.Engine_Rtx.SunShadowsKey,
				"Ray-Traced Sun Shadows Need Sun Shadows",
				"Rays only replace the shadows the sun already casts. With Directional Sun & Moon Shadows off, or their distance at 0, there are none to replace in most places.");
			Builds("ray_traced_lamps_need_lamp_shadows", Refii.Core.Engine_Rtx.LampShadowsKey,
				"Ray-Traced Lamp Shadows Need Lamp Shadows",
				"Rays only replace the shadows lamps already cast. With Dynamic Torch & Lamp Shadows off, only a few of the original lamps cast any.");
			Builds("ray_traced_shafts_need_fog", Refii.Core.Engine_Rtx.LightShaftsKey,
				"Ray-Traced Lamp Shafts Need Volumetric Fog",
				"The glow in the air around lamps is part of 3D Volumetric Fog & Light Rays, and the Ultra Low surface shaders leave it out. Without it, there is nothing for rays to cut into.");
			Builds("ray_traced_reflections_need_full_shaders", Refii.Core.Engine_Rtx.ReflectionsKey,
				"Ray-Traced Reflections Need Full Surface Shaders",
				"The Lite and Ultra Low surface shaders leave reflections out, so rays have nothing to show them on.");
			Builds("ray_traced_water_needs_water_quality", Refii.Core.Engine_Rtx.WaterKey,
				"Ray-Traced Water Needs Better Water",
				"Low water has a simpler surface without true reflections, so rays have nothing to show them on.");
		}

		// 5. FSR 1.0 vs FSR Native Quality
		if (!isMobileRenderer && scaler == "fsr" && fsrQuality == "native")
		{
			if (IsChanged("fsr_quality") && !IsChanged("render_scaler"))
			{
				AddConflict(
					"fsr1_vs_native",
					"Native (100%) Only Applies to FSR 2.2",
					"FSR 1.0 does nothing at 100% Native scale, whereas FSR 2.2 uses Native mode as full-resolution temporal anti-aliasing.",
					Adj("render_scaler", "fsr2"));
			}
			else if (IsChanged("render_scaler") || IsChanged("fsr_quality"))
			{
				AddConflict(
					"fsr1_vs_native",
					"FSR 1.0 Cannot Use Native (100%) Mode",
					"FSR 1.0 requires a sub-native render scale to sharpen and upscale; Native (100%) does nothing on FSR 1.0.",
					Adj("fsr_quality", "quality"));
			}
		}

		// 6. Dynamic Resolution vs fixed FSR Quality Mode or manual Render Scale (Forward+ only)
		if (!isMobileRenderer && drsEnabled)
		{
			if (scaler is "fsr" or "fsr2" && fsrQuality != "custom")
			{
				if (IsChanged("fsr_quality") && !IsChanged(Refii.Core.Engine_DynamicResolution.EnabledKey))
				{
					AddConflict(
						"drs_vs_fsr_quality",
						"Fixed FSR Quality Mode Overrides Dynamic Resolution",
						"Choosing a fixed FSR quality preset locks the internal resolution scale, which conflicts with Dynamic Resolution.",
						Adj(Refii.Core.Engine_DynamicResolution.EnabledKey, "false"));
				}
				else if (IsChanged(Refii.Core.Engine_DynamicResolution.EnabledKey) || IsChanged("render_scaler") || IsChanged("fsr_quality"))
				{
					AddConflict(
						"drs_vs_fsr_quality",
						"Dynamic Resolution Overrides Fixed FSR Quality Mode",
						"While Dynamic Resolution is enabled, it dynamically adjusts 3D scale and overrides fixed FSR Quality Mode presets.",
						Adj("fsr_quality", "custom"));
				}
			}

			if (SingleEdit("render_scale_percent"))
			{
				AddConflict(
					"drs_vs_manual_scale",
					"Dynamic Resolution Controls 3D Render Scale Automatically",
					"Dynamic Resolution automatically varies 3D resolution between its Minimum and Maximum limits, ignoring the manual 3D Render Scale slider.",
					Adj(Refii.Core.Engine_DynamicResolution.EnabledKey, "false"));
			}
		}

		// 7. Dynamic Resolution Minimum > Maximum
		if (!isMobileRenderer && drsMin > drsMax)
		{
			if (IsChanged(Refii.Core.Engine_DynamicResolution.MaxKey) && !IsChanged(Refii.Core.Engine_DynamicResolution.MinKey))
			{
				AddConflict(
					"drs_min_above_max",
					"Dynamic Resolution Minimum Exceeds Maximum",
					"Dynamic Resolution Minimum cannot be higher than Maximum; the engine clamps Minimum down to Maximum.",
					Adj(Refii.Core.Engine_DynamicResolution.MinKey, drsMax.ToString(CultureInfo.InvariantCulture)));
			}
			else if (IsChanged(Refii.Core.Engine_DynamicResolution.MinKey) || IsChanged(Refii.Core.Engine_DynamicResolution.MaxKey))
			{
				AddConflict(
					"drs_min_above_max",
					"Dynamic Resolution Minimum Exceeds Maximum",
					"Dynamic Resolution Minimum must be at or below Maximum so the scaler has a valid range.",
					Adj(Refii.Core.Engine_DynamicResolution.MaxKey, drsMin.ToString(CultureInfo.InvariantCulture)));
			}
		}

		// 8. Low Latency Ultra vs Multi-Threaded Renderer
		if (lowLatency == Refii.Core.Engine_LowLatency.Ultra && renderThread)
		{
			if (IsChanged("render_thread") && !IsChanged(Refii.Core.Engine_LowLatency.Key))
			{
				AddConflict(
					"ultra_latency_vs_render_thread",
					"Low Latency Mode Ultra Forces Single-Threaded Rendering",
					"Ultra Low Latency renders on the main thread at launch to avoid an extra queued frame and overrides Multi-Threaded Renderer.",
					Adj(Refii.Core.Engine_LowLatency.Key, Refii.Core.Engine_LowLatency.Low));
			}
			else if (IsChanged(Refii.Core.Engine_LowLatency.Key) || IsChanged("render_thread"))
			{
				AddConflict(
					"ultra_latency_vs_render_thread",
					"Low Latency Mode Ultra Disables Multi-Threaded Renderer",
					"Ultra Low Latency draws on the main thread instead of a separate render thread on the next launch.",
					Adj("render_thread", "false"));
			}
		}

		// 9. Late-Step Margin Override vs Low Latency Mode
		if (drawLatencyTicks > 0.001 && lowLatency != Refii.Core.Engine_LowLatency.Standard)
		{
			if (IsChanged(Refii.Core.Engine_LowLatency.Key) && !IsChanged("draw_latency_ticks"))
			{
				AddConflict(
					"draw_latency_vs_low_latency",
					"Manual Late-Step Margin Override Is Active",
					"Late-Step Margin Override is non-zero, so it overrides Low Latency Mode's smoothing margin until set back to Auto (0).",
					Adj("draw_latency_ticks", "0"));
			}
			else if (IsChanged("draw_latency_ticks") || IsChanged(Refii.Core.Engine_LowLatency.Key))
			{
				AddConflict(
					"draw_latency_vs_low_latency",
					"Late-Step Margin Override Replaces Low Latency Mode Margin",
					"Setting a custom Late-Step Margin overrides the delay margin configured by Low Latency Mode.",
					Adj(Refii.Core.Engine_LowLatency.Key, Refii.Core.Engine_LowLatency.Standard));
			}
		}

		// 10. Windows HDR Output vs Vulkan
		if (!isMobileRenderer && isWindows && hdrOutput && driver == "vulkan")
		{
			if (IsChanged("rendering_driver") && !IsChanged("hdr_output"))
			{
				AddConflict(
					"windows_hdr_vs_vulkan",
					"HDR Output on Windows Requires Direct3D 12",
					"Switching to Vulkan on Windows prevents HDR display output; Direct3D 12 is required for Windows HDR.",
					Adj("hdr_output", "false"));
			}
			else if (IsChanged("hdr_output") || IsChanged("rendering_driver"))
			{
				var adjustments = new List<SettingAdjustment> { Adj("rendering_driver", "d3d12") };
				if (vsyncMode == "adaptive")
				{
					adjustments.Add(Adj("vsync_mode", "mailbox"));
				}

				AddConflict(
					"windows_hdr_vs_vulkan",
					"HDR Output Requires Direct3D 12 on Windows",
					"HDR display output on Windows only works with the Direct3D 12 graphics API, not Vulkan.",
					adjustments.ToArray());
			}
		}

		// 11. HDR Output vs Low-Precision 2D Buffer (hdr_2d = false)
		if (!isMobileRenderer && hdrOutput && !hdr2D)
		{
			if (IsChanged("hdr_2d") && !IsChanged("hdr_output"))
			{
				AddConflict(
					"hdr_output_vs_hdr2d",
					"HDR Output Forces High-Precision Colour Buffers",
					"Turning off High-Precision Colour (hdr_2d) has no effect while HDR Display Output is enabled, because HDR requires half-float buffers.",
					Adj("hdr_output", "false"));
			}
			else if (IsChanged("hdr_output") || IsChanged("hdr_2d"))
			{
				AddConflict(
					"hdr_output_vs_hdr2d",
					"HDR Output Requires High-Precision Colour Buffers",
					"HDR Display Output needs half-float colour buffers (hdr_2d enabled) so bright highlights are not clipped.",
					Adj("hdr_2d", "true"));
			}
		}

		// 12. HDR Paper White > Peak Brightness
		if (!isMobileRenderer && hdrRef > 0.0 && hdrPeak > 0.0 && hdrRef > hdrPeak)
		{
			if (IsChanged("hdr_peak_nits") && !IsChanged("hdr_reference_nits"))
			{
				AddConflict(
					"hdr_white_above_peak",
					"Paper White Exceeds Peak Brightness",
					"Paper White nits should not exceed your display's Peak Brightness, or SDR diffuse surfaces will clip before highlights.",
					Adj("hdr_reference_nits", Math.Round(hdrPeak).ToString(CultureInfo.InvariantCulture)));
			}
			else if (IsChanged("hdr_reference_nits") || IsChanged("hdr_peak_nits"))
			{
				AddConflict(
					"hdr_white_above_peak",
					"Paper White Exceeds Peak Brightness",
					"Paper White nits is higher than Peak Brightness, leaving no headroom for HDR highlights.",
					Adj("hdr_peak_nits", Math.Round(hdrRef).ToString(CultureInfo.InvariantCulture)));
			}
		}

		// 13. Windows Adaptive VSync vs Direct3D 12
		if (!isMobileRenderer && isWindows && vsyncMode == "adaptive" && driver == "d3d12")
		{
			if ((IsChanged("rendering_driver") && !IsChanged("vsync_mode")) || (hdrOutput && IsChanged("vsync_mode")))
			{
				AddConflict(
					"d3d12_vs_adaptive_vsync",
					"Direct3D 12 Does Not Support Adaptive VSync",
					"Under Direct3D 12, Adaptive VSync silently falls back to standard VSync On. Switch VSync to Mailbox (required alongside Windows HDR) or use Vulkan without HDR.",
					Adj("vsync_mode", "mailbox"));
			}
			else if (IsChanged("vsync_mode") || IsChanged("rendering_driver"))
			{
				AddConflict(
					"d3d12_vs_adaptive_vsync",
					"Adaptive VSync Is Unavailable on Direct3D 12",
					"Direct3D 12 does not support Adaptive VSync and falls back to On. Switch Graphics API to Vulkan or use Mailbox/Off instead.",
					Adj("rendering_driver", "vulkan"));
			}
		}

		// 14. Windows RenderDoc vs Direct3D 12
		if (!isMobileRenderer && isWindows && renderDoc && driver == "d3d12")
		{
			if (IsChanged("rendering_driver") && !IsChanged("renderdoc"))
			{
				AddConflict(
					"renderdoc_vs_d3d12",
					"RenderDoc Capture Layer Is Configured for Vulkan",
					"The launcher arms RenderDoc's Vulkan capture layer, so it will not capture Direct3D 12 frames.",
					Adj("renderdoc", "false"));
			}
			else if (IsChanged("renderdoc") || IsChanged("rendering_driver"))
			{
				AddConflict(
					"renderdoc_vs_d3d12",
					"RenderDoc Capture Layer Requires Vulkan",
					"The launcher arms RenderDoc's Vulkan capture layer; switch Graphics API to Vulkan on Windows to capture frames.",
					Adj("rendering_driver", "vulkan"));
			}
		}

		// 15. Classic Lighting vs Modern-Only Features
		if (classicLighting)
		{
			bool enablingClassic = IsChanged("lighting_model");
			void CheckModernFeature(
				string key,
				bool isActive,
				string resetValue,
				string ruleId,
				string title,
				string desc)
			{
				if (!isActive)
				{
					return;
				}
				// Skip capabilities unavailable on mobile when evaluating preset switches on mobile.
				if (isMobileRenderer && key is "sdfgi_enabled" or "volumetric_fog" or "parallax_quality" or "skin_scattering")
				{
					return;
				}

				if (enablingClassic && !IsChanged(key))
				{
					AddConflict(ruleId, title, desc, Adj(key, resetValue));
				}
				else if (IsChanged(key) && !IsChanged("lighting_model"))
				{
					AddConflict(ruleId, title, desc, Adj("lighting_model", "modern"));
				}
			}

			CheckModernFeature(
				"sdfgi_enabled", GetBool("sdfgi_enabled"), "false",
				"classic_vs_sdfgi",
				"Global Illumination (SDFGI) Requires Modern Lighting",
				"Real-time bounced global illumination (SDFGI) is only used by the Modern lighting pipeline.");
			CheckModernFeature(
				"volumetric_fog", GetBool("volumetric_fog"), "false",
				"classic_vs_volumetric_fog",
				"3D Volumetric Fog Requires Modern Lighting",
				"Godot's 3D Volumetric Fog and light shafts only run in the Modern lighting pipeline.");
			CheckModernFeature(
				"screen_space_ao", GetBool("screen_space_ao"), "false",
				"classic_vs_ssao",
				"GTAO / SSAO Requires Modern Lighting",
				"Screen-space horizon ambient occlusion (GTAO) only runs in the Modern lighting pipeline.");
			CheckModernFeature(
				"baked_ao_enabled", GetBool("baked_ao_enabled"), "false",
				"classic_vs_baked_ao",
				"Baked Ambient Occlusion Requires Modern Lighting",
				"Baked ground contact AO and vertex AO are disabled in the Classic 2008 lighting pipeline.");
			CheckModernFeature(
				"texture_orm_enabled", ormEnabled, "false",
				"classic_vs_orm",
				"Modern PBR Surface Detail Requires Modern Lighting",
				"Packed ORM materials (cavity occlusion, roughness, metallic, height) are only used by the Modern lighting pipeline.");
			CheckModernFeature(
				Refii.Hero.Engine_SkinSurfaces.Key, skinScattering, "false",
				"classic_vs_skin_scattering",
				"Skin Scattering Requires Modern Lighting",
				"Subsurface skin scattering only runs under the Modern lighting pipeline.");
			CheckModernFeature(
				"colour_grading", GetToken("colour_grading") != "original", "original",
				"classic_vs_colour_grading",
				"Colour Grading Presets Require Modern Lighting",
				"Colour Grading looks (Natural, Storybook, Muted) only apply in Modern mode; Classic keeps the original 2008 output.");
			CheckModernFeature(
				Refii.Models.Engine_ParallaxQuality.Key, parallax != "off", "off",
				"classic_vs_parallax",
				"Parallax Quality Requires Modern Lighting",
				"Parallax surface relief is ignored by the Classic 2008 shaders.");
			CheckModernFeature(
				"water_quality", GetToken("water_quality") != "low", "low",
				"classic_vs_water_quality",
				"High/Balanced Water Quality Requires Modern Lighting",
				"Planar water reflections and screen-space water effects only apply in the Modern lighting pipeline.");
			CheckModernFeature(
				"dynamic_sky_cloud_shadows", cloudShadows, "false",
				"classic_vs_cloud_shadows",
				"Moving Cloud Shadows Require Modern Lighting",
				"Projected cloud shadows from Dynamic Sky are only applied in the Modern lighting pipeline.");
			CheckModernFeature(
				"modern_depth_of_field", GetBool("modern_depth_of_field"), "false",
				"classic_vs_modern_dof",
				"Modern Depth of Field Switch Is Ignored in Classic",
				"Classic lighting always uses the original 2008 depth of field instead of the Modern Depth of Field toggle.");
			CheckModernFeature(
				Refii.Level.Engine_AtmosphereExtinctionLut.FogKey, GetToken(Refii.Level.Engine_AtmosphereExtinctionLut.FogKey) == "table", "lean",
				"classic_vs_lut_fog",
				"LUT Distance Fog Falls Back to Lean in Classic",
				"The 1D atmospheric extinction lookup table is only faster in Modern lighting; Classic lighting falls back to Lean evaluation.");
		}

		// 16. Modern Lighting vs Classic-Only Prop Probe Bake Weight
		if (!classicLighting && GetBool("prop_probe_bake_weight"))
		{
			if (IsChanged("lighting_model") && !IsChanged("prop_probe_bake_weight"))
			{
				AddConflict(
					"modern_vs_prop_probe_weight",
					"Fable Static Prop Bake Weight Is Classic-Only",
					"The Modern lighting model derives ambient from the live sky rather than 2008 probe bakes, so Prop Probe Bake Weight is ignored.",
					Adj("prop_probe_bake_weight", "false"));
			}
			else if (IsChanged("prop_probe_bake_weight") && !IsChanged("lighting_model"))
			{
				AddConflict(
					"modern_vs_prop_probe_weight",
					"Fable Static Prop Bake Weight Only Applies to Classic Lighting",
					"This setting only weights unbaked static prop probes under the Classic 2008 lighting model.",
					Adj("lighting_model", "classic"));
			}
		}

		// 17. Lite / Ultra Low Shaders vs Dynamic Surface Weather & Cloud Shadows
		if (liteShaders)
		{
			if (dynSky && surfaceWeather)
			{
				if (IsChanged(Refii.Models.Engine_ShaderVariant.Key) && !IsChanged("dynamic_sky_surface_weather"))
				{
					AddConflict(
						"lite_vs_surface_weather",
						"Dynamic Surface Weather Forces Full Shaders",
						"Rain puddles and snow accumulation are compiled out of Lite/Ultra Low shaders, so keeping Surface Weather on forces Full shaders at launch.",
						Adj("dynamic_sky_surface_weather", "false"));
				}
				else if (IsChanged("dynamic_sky_surface_weather") || IsChanged("dynamic_sky_and_weather") || IsChanged(Refii.Models.Engine_ShaderVariant.Key))
				{
					var adjustments = new List<SettingAdjustment> { Adj(Refii.Models.Engine_ShaderVariant.Key, "full") };
					if (liteShadowless) adjustments.Add(Adj(Refii.Models.Engine_ShaderSpecialisation.ShadowlessKey, "false"));
					AddConflict(
						"lite_vs_surface_weather",
						"Dynamic Surface Weather Requires Full Surface Shaders",
						"Lite and Ultra Low shaders compile out puddle/snow surface weather; enabling Surface Weather forces Full shaders at launch.",
						adjustments.ToArray());
				}
			}

			if (dynSky && cloudShadows)
			{
				if (IsChanged(Refii.Models.Engine_ShaderVariant.Key) && !IsChanged("dynamic_sky_cloud_shadows"))
				{
					AddConflict(
						"lite_vs_cloud_shadows",
						"Moving Cloud Shadows Force Full Shaders",
						"Moving cloud shadows are compiled out of Lite/Ultra Low shaders, so leaving Cloud Shadows on refuses Lite shaders and uses Full shaders.",
						Adj("dynamic_sky_cloud_shadows", "false"));
				}
				else if (IsChanged("dynamic_sky_cloud_shadows") || IsChanged("dynamic_sky_and_weather") || IsChanged(Refii.Models.Engine_ShaderVariant.Key))
				{
					var adjustments = new List<SettingAdjustment> { Adj(Refii.Models.Engine_ShaderVariant.Key, "full") };
					if (liteShadowless) adjustments.Add(Adj(Refii.Models.Engine_ShaderSpecialisation.ShadowlessKey, "false"));
					AddConflict(
						"lite_vs_cloud_shadows",
						"Moving Cloud Shadows Require Full Surface Shaders",
						"Lite and Ultra Low shaders compile out dynamic cloud shadow sampling and force Full shaders when Cloud Shadows are enabled.",
						adjustments.ToArray());
				}
			}

			// 18. Lite Shaders vs Skin Scattering & Parallax Quality (Forward+ only)
			if (!isMobileRenderer && skinScattering)
			{
				if (IsChanged(Refii.Models.Engine_ShaderVariant.Key) && !IsChanged(Refii.Hero.Engine_SkinSurfaces.Key))
				{
					AddConflict(
						"lite_vs_skin_scattering",
						"Lite Shaders Disable Skin Scattering",
						"Lite and Ultra Low shader builds compile out subsurface skin scattering.",
						Adj(Refii.Hero.Engine_SkinSurfaces.Key, "false"));
				}
				else if (IsChanged(Refii.Hero.Engine_SkinSurfaces.Key) || IsChanged(Refii.Models.Engine_ShaderVariant.Key))
				{
					var adjustments = new List<SettingAdjustment> { Adj(Refii.Models.Engine_ShaderVariant.Key, "full") };
					if (liteShadowless) adjustments.Add(Adj(Refii.Models.Engine_ShaderSpecialisation.ShadowlessKey, "false"));
					AddConflict(
						"lite_vs_skin_scattering",
						"Skin Scattering Requires Full Surface Shaders",
						"Lite and Ultra Low shaders compile out skin scattering, so this option has no effect without Full shaders.",
						adjustments.ToArray());
				}
			}

			if (!isMobileRenderer && parallax != "off")
			{
				if (IsChanged(Refii.Models.Engine_ShaderVariant.Key) && !IsChanged(Refii.Models.Engine_ParallaxQuality.Key))
				{
					AddConflict(
						"lite_vs_parallax",
						"Lite Shaders Compile Out Parallax Relief",
						"Lite and Ultra Low shader builds omit parallax height mapping so surface parallax becomes inactive.",
						Adj(Refii.Models.Engine_ParallaxQuality.Key, "off"));
				}
				else if (IsChanged(Refii.Models.Engine_ParallaxQuality.Key) || IsChanged(Refii.Models.Engine_ShaderVariant.Key))
				{
					var adjustments = new List<SettingAdjustment> { Adj(Refii.Models.Engine_ShaderVariant.Key, "full") };
					if (liteShadowless) adjustments.Add(Adj(Refii.Models.Engine_ShaderSpecialisation.ShadowlessKey, "false"));
					AddConflict(
						"lite_vs_parallax",
						"Parallax Quality Requires Full Surface Shaders",
						"Lite and Ultra Low shaders compile out all parallax relief; switch Surface Shaders to Full to see Parallax Quality.",
						adjustments.ToArray());
				}
			}
		}

		// 19. Lite (Flat Ground) / Ultra Low vs Terrain Normal Maps
		if (flatTerrainVariant && terrainNormals)
		{
			if (IsChanged("terrain_normal_maps") && !IsChanged(Refii.Models.Engine_ShaderVariant.Key))
			{
				AddConflict(
					"flat_terrain_vs_normal_maps",
					"Terrain Normal Maps Are Compiled Out in This Shader Variant",
					"Lite (Flat Ground) and Ultra Low strip terrain bump maps at shader build time; switch to Lite or Full to draw terrain bumps.",
					Adj(Refii.Models.Engine_ShaderVariant.Key, "lite"));
			}
			else if (IsChanged(Refii.Models.Engine_ShaderVariant.Key) || IsChanged("terrain_normal_maps"))
			{
				AddConflict(
					"flat_terrain_vs_normal_maps",
					"This Shader Variant Drops Terrain Normal Maps",
					"Lite (Flat Ground) and Ultra Low compile out ground bump maps to save shader registers and texture fetches.",
					Adj("terrain_normal_maps", "false"));
			}
		}

		// 20. Shadowless Lite Shaders (`lite_shadowless`) vs Full shaders & active shadows
		if (liteShadowless)
		{
			if (!liteShaders)
			{
				if (IsChanged(Refii.Models.Engine_ShaderSpecialisation.ShadowlessKey) && !IsChanged(Refii.Models.Engine_ShaderVariant.Key))
				{
					AddConflict(
						"shadowless_vs_full_variant",
						"Shadowless Shaders Only Apply to Lite Variants",
						"Shadowless shader specialization has no effect while Surface Shader Variant is set to Full.",
						Adj(Refii.Models.Engine_ShaderVariant.Key, "lite"));
				}
				else if (IsChanged(Refii.Models.Engine_ShaderVariant.Key) && !IsChanged(Refii.Models.Engine_ShaderSpecialisation.ShadowlessKey))
				{
					AddConflict(
						"shadowless_vs_full_variant",
						"Full Shaders Do Not Use Shadowless Specialization",
						"Turning Surface Shaders back to Full stops using Shadowless Lite shaders.",
						Adj(Refii.Models.Engine_ShaderSpecialisation.ShadowlessKey, "false"));
				}
			}

			bool changingShadowless = IsChanged(Refii.Models.Engine_ShaderSpecialisation.ShadowlessKey);
			if (sunShadows)
			{
				if (changingShadowless && !IsChanged("sun_shadows"))
				{
					AddConflict(
						"shadowless_vs_sun_shadows",
						"Shadowless Shaders Conflict with Directional Sun Shadows",
						"Lite shaders only strip shadow sampling when no shadows are active; Directional Sun & Moon Shadows is currently enabled.",
						Adj("sun_shadows", "false"));
				}
				else if (IsChanged("sun_shadows") && !changingShadowless)
				{
					AddConflict(
						"shadowless_vs_sun_shadows",
						"Directional Sun Shadows Conflict with Shadowless Shaders",
						"Turning on Sun Shadows requires shaders with shadow sampling enabled.",
						Adj(Refii.Models.Engine_ShaderSpecialisation.ShadowlessKey, "false"));
				}
			}

			if (sunShadowDist > 0.001)
			{
				if (changingShadowless && !IsChanged("sun_shadow_distance"))
				{
					AddConflict(
						"shadowless_vs_sun_distance",
						"Shadowless Shaders Require Sun Shadow Distance = Off (0)",
						"Shadowless Lite shaders refuse to activate while Sun Shadow Distance is greater than 0 metres.",
						Adj("sun_shadow_distance", "0"));
				}
				else if (IsChanged("sun_shadow_distance") && !changingShadowless)
				{
					AddConflict(
						"shadowless_vs_sun_distance",
						"Non-Zero Sun Shadow Distance Disables Shadowless Shaders",
						"Shadowless Lite shaders stay off while Sun Shadow Distance is above 0.",
						Adj(Refii.Models.Engine_ShaderSpecialisation.ShadowlessKey, "false"));
				}
			}

			if (placedShadows)
			{
				if (changingShadowless && !IsChanged("placed_light_shadows"))
				{
					AddConflict(
						"shadowless_vs_placed_shadows",
						"Shadowless Shaders Conflict with Lamp Shadows",
						"Dynamic Torch & Lamp Shadows keeps shadow passes enabled, preventing Shadowless Lite shaders from activating.",
						Adj("placed_light_shadows", "false"));
				}
				else if (IsChanged("placed_light_shadows") && !changingShadowless)
				{
					AddConflict(
						"shadowless_vs_placed_shadows",
						"Lamp Shadows Disable Shadowless Shaders",
						"Enabling Dynamic Torch & Lamp Shadows requires shaders that can sample shadows.",
						Adj(Refii.Models.Engine_ShaderSpecialisation.ShadowlessKey, "false"));
				}
			}
		}

		// 21. Directional Sun Shadows (Everywhere) vs Sun Shadow Distance = 0
		if (sunShadows && sunShadowDist <= 0.001)
		{
			if (IsChanged("sun_shadow_distance") && !IsChanged("sun_shadows"))
			{
				AddConflict(
					"sun_shadows_vs_zero_distance",
					"Zero Shadow Distance Disables All Sun Shadows",
					"Setting Sun Shadow Distance to 0 turns dynamic sun and moon shadows off even when Sun Shadows Everywhere is on.",
					Adj("sun_shadows", "false"));
			}
			else if (IsChanged("sun_shadows") || IsChanged("sun_shadow_distance"))
			{
				AddConflict(
					"sun_shadows_vs_zero_distance",
					"Sun Shadows Cannot Draw at 0 m Distance",
					"Directional Sun & Moon Shadows needs a Sun Shadow Distance greater than 0 metres to be visible.",
					Adj("sun_shadow_distance", "200"));
			}
		}

		// 22. Moving Cloud Shadows vs Procedural Sunlight Override
		if (cloudShadows && !skyLightingOverride)
		{
			if (IsChanged("dynamic_sky_lighting_override") && !IsChanged("dynamic_sky_cloud_shadows"))
			{
				AddConflict(
					"cloud_shadows_vs_lighting_override",
					"Moving Cloud Shadows Need Procedural Sunlight Override",
					"Turning off Procedural Sunlight Override disables Moving Cloud Shadows because cloud projection follows the procedural sun.",
					Adj("dynamic_sky_cloud_shadows", "false"));
			}
			else if (IsChanged("dynamic_sky_cloud_shadows") || IsChanged("dynamic_sky_lighting_override"))
			{
				AddConflict(
					"cloud_shadows_vs_lighting_override",
					"Moving Cloud Shadows Require Procedural Sunlight Override",
					"Moving Cloud Shadows project shadows along the procedural sky's sun, so Procedural Sunlight Override must be enabled.",
					Adj("dynamic_sky_lighting_override", "true"));
			}
		}

		// 23. Modern PBR Surface Detail (ORM) off vs Height Maps / AO / Metallic / Parallax
		if (!ormEnabled)
		{
			if (ormHeight)
			{
				if (IsChanged("texture_orm_enabled") && !IsChanged("texture_orm_height_enabled"))
				{
					AddConflict(
						"orm_off_vs_height",
						"Surface Parallax Height Maps Require PBR ORM",
						"Height fields are packed into the ORM texture's alpha channel, so disabling ORM disables Surface Parallax Height Maps.",
						Adj("texture_orm_height_enabled", "false"));
				}
				else if (IsChanged("texture_orm_height_enabled") && !IsChanged("texture_orm_enabled"))
				{
					AddConflict(
						"orm_off_vs_height",
						"Surface Parallax Height Maps Require PBR ORM",
						"Enable Modern PBR Surface Detail (ORM) so height maps can be packed and sampled.",
						Adj("texture_orm_enabled", "true"));
				}
			}

			if (!isMobileRenderer && parallax != "off")
			{
				if (IsChanged("texture_orm_enabled") && !IsChanged(Refii.Models.Engine_ParallaxQuality.Key))
				{
					AddConflict(
						"orm_off_vs_parallax",
						"Parallax Quality Requires PBR ORM",
						"Parallax relief reads heights from the ORM map, so turning off ORM leaves surfaces flat.",
						Adj(Refii.Models.Engine_ParallaxQuality.Key, "off"));
				}
				else if (IsChanged(Refii.Models.Engine_ParallaxQuality.Key) && !IsChanged("texture_orm_enabled"))
				{
					AddConflict(
						"orm_off_vs_parallax",
						"Parallax Quality Needs PBR ORM Enabled",
						"Enable Modern PBR Surface Detail (ORM) so materials carry surface height maps for parallax.",
						Adj("texture_orm_enabled", "true"));
				}
			}

			if (SingleEdit("texture_orm_ao_strength_percent") && GetInt("texture_orm_ao_strength_percent", 0) > 0)
			{
				AddConflict(
					"orm_off_vs_ao_strength",
					"Material Cavity AO Strength Needs PBR ORM Enabled",
					"Material cavity AO lives inside the ORM map, so adjusting its strength does nothing while PBR ORM is off.",
					Adj("texture_orm_enabled", "true"));
			}

			if (SingleEdit("texture_orm_metallic_strength_percent") && GetInt("texture_orm_metallic_strength_percent", 0) > 0)
			{
				AddConflict(
					"orm_off_vs_metallic_strength",
					"Material Metallic Strength Needs PBR ORM Enabled",
					"Derived metallic values are packed into the ORM map, so adjusting metallic strength requires PBR ORM enabled.",
					Adj("texture_orm_enabled", "true"));
			}
		}

		// 24. Parallax Quality vs Surface Parallax Height Maps (Forward+ only)
		if (!isMobileRenderer && parallax != "off" && !ormHeight)
		{
			if (IsChanged("texture_orm_height_enabled") && !IsChanged(Refii.Models.Engine_ParallaxQuality.Key))
			{
				AddConflict(
					"parallax_vs_orm_height",
					"Disabling Surface Parallax Height Maps Flattens Relief",
					"Without height maps solved in the ORM alpha channel, Parallax Quality has no height data and draws flat.",
					Adj(Refii.Models.Engine_ParallaxQuality.Key, "off"));
			}
			else if (IsChanged(Refii.Models.Engine_ParallaxQuality.Key) || IsChanged("texture_orm_height_enabled"))
			{
				AddConflict(
					"parallax_vs_orm_height",
					"Parallax Quality Needs Surface Parallax Height Maps",
					"Surface Parallax Height Maps must be enabled so the ORM alpha channel supplies depth heights for parallax mapping.",
					Adj("texture_orm_height_enabled", "true"));
			}
		}

		// 25. HD Enhanced Textures vs Timing = Off & High Compression (BC7)
		if (upscalingEnabled && upscalingWhen == "off")
		{
			if (IsChanged("texture_upscaling_when") && !IsChanged("texture_upscaling_enabled"))
			{
				AddConflict(
					"upscale_enabled_vs_when_off",
					"Setting Enhancement Timing to Off Disables Upscaling",
					"Choosing Off for Texture Enhancement Timing turns off runtime texture upscaling everywhere.",
					Adj("texture_upscaling_enabled", "false"));
			}
			else if (IsChanged("texture_upscaling_enabled") || IsChanged("texture_upscaling_when"))
			{
				AddConflict(
					"upscale_enabled_vs_when_off",
					"Texture Enhancement Timing Is Currently Off",
					"Runtime texture upscaling will stay inactive until Texture Enhancement Timing is switched to Boot or Play.",
					Adj("texture_upscaling_when", "boot"));
			}
		}

		if (!isMobileRenderer && compressionQuality == "high" && (!upscalingEnabled || upscalingWhen == "off"))
		{
			if (IsChanged("texture_compression_quality") && !IsChanged("texture_upscaling_enabled"))
			{
				var list = new List<SettingAdjustment>();
				if (!upscalingEnabled) list.Add(Adj("texture_upscaling_enabled", "true"));
				if (upscalingWhen == "off") list.Add(Adj("texture_upscaling_when", "boot"));
				AddConflict(
					"bc7_vs_upscale_off",
					"BC7 Compression Only Applies to Enhanced Textures",
					"High (BC7) compression only re-encodes enhanced textures, so it has no effect while HD Enhanced Textures are off.",
					list.ToArray());
			}
			else if ((IsChanged("texture_upscaling_enabled") || IsChanged("texture_upscaling_when")) && !IsChanged("texture_compression_quality"))
			{
				AddConflict(
					"bc7_vs_upscale_off",
					"High (BC7) Compression Is Left Enabled Without Upscaling",
					"With texture enhancement off, High (BC7) texture compression has nothing to compress.",
					Adj("texture_compression_quality", "standard"));
			}
		}

		// 26. Mouse Input Off vs Confine Mouse Cursor
		if (!mouseInput && mouseLock)
		{
			if (IsChanged("mouse_input") && !IsChanged("mouse_lock"))
			{
				AddConflict(
					"mouse_off_vs_lock",
					"Confine Mouse Cursor Has No Purpose with Mouse Input Off",
					"Disabling mouse input while keeping cursor confinement enabled can trap or conflict with pointer focus.",
					Adj("mouse_lock", "false"));
			}
			else if (IsChanged("mouse_lock") || IsChanged("mouse_input"))
			{
				AddConflict(
					"mouse_off_vs_lock",
					"Confine Mouse Cursor Needs Mouse Input Enabled",
					"Cursor locking is intended for active mouse look and menu control; enable mouse input to use cursor confinement.",
					Adj("mouse_input", "true"));
			}
		}

		// 27. Co-op Text Chat vs RexNet Online Play
		if (coopChat && !rexnet)
		{
			if (IsChanged("rexnet") && !IsChanged(Refii.Net.Engine_CoopChat.Key))
			{
				AddConflict(
					"coop_chat_vs_rexnet",
					"Disabling RexNet Stops Online Co-op Text Chat",
					"Co-op Text Chat only works over RexNet online sessions.",
					Adj(Refii.Net.Engine_CoopChat.Key, "false"));
			}
			else if (IsChanged(Refii.Net.Engine_CoopChat.Key) || IsChanged("rexnet"))
			{
				AddConflict(
					"coop_chat_vs_rexnet",
					"Co-op Text Chat Requires RexNet Online Play",
					"Turn on RexNet Online Orbs & Co-op to send and receive co-op chat messages.",
					Adj("rexnet", "true"));
			}
		}

		// 28. Tracy Call-Stack Sampling vs Tracy Profiler
		if (tracyAdvanced && !tracy)
		{
			if (IsChanged("tracy") && !IsChanged("tracy_advanced"))
			{
				AddConflict(
					"tracy_advanced_vs_tracy",
					"Disabling Tracy Also Disables Call-Stack Sampling",
					"Tracy Call-Stack Sampling only collects data while the Tracy Frame Profiler is enabled.",
					Adj("tracy_advanced", "false"));
			}
			else if (IsChanged("tracy_advanced") || IsChanged("tracy"))
			{
				AddConflict(
					"tracy_advanced_vs_tracy",
					"Tracy Call-Stack Sampling Requires Tracy Frame Profiler",
					"Enable Tracy Frame Profiler so call-stack and context-switch sampling can attach at next launch.",
					Adj("tracy", "true"));
			}
		}

		// 29. Dependent sub-options & Lite-only tuning knobs when actively edited by the user (single-setting edits only)
		if (singleChangedKey is not null)
		{
			if (!isMobileRenderer && !GetBool("sdfgi_enabled"))
			{
				if ((SingleEdit("sdfgi_quality") && GetToken("sdfgi_quality") != "auto") ||
					(SingleEdit("gi_half_resolution") && GetBool("gi_half_resolution")))
				{
					AddConflict(
						"sdfgi_sub_requires_sdfgi",
						"Global Illumination (SDFGI) Is Currently Off",
						"This GI setting has no effect until Global Illumination (SDFGI) is turned on.",
						Adj("sdfgi_enabled", "true"));
				}
			}

			if (!GetBool("screen_space_ao") && SingleEdit("ssao_quality") && GetToken("ssao_quality") != "auto")
			{
				AddConflict(
					"ssao_quality_requires_ssao",
					"GTAO / SSAO Is Currently Off",
					"GTAO Quality only applies while Screen-Space AO (GTAO / SSAO) is enabled.",
					Adj("screen_space_ao", "true"));
			}

			if (!placedShadows &&
				((SingleEdit("placed_shadow_limit") && GetInt("placed_shadow_limit", 0) > 0) ||
				 (SingleEdit("placed_shadow_range") && GetDouble("placed_shadow_range", 0.0) > 0.001)))
			{
				AddConflict(
					"placed_shadow_sub_requires_parent",
					"Dynamic Torch & Lamp Shadows Are Currently Off",
					"Lamp shadow limits and distances only take effect when Dynamic Torch & Lamp Shadows is enabled.",
					Adj("placed_light_shadows", "true"));
			}

			if (GetBool("pubgame_vector_shapes") && SingleEdit("pubgame_raster_scale_percent") && GetInt("pubgame_raster_scale_percent", 100) != 100)
			{
				AddConflict(
					"pubgame_raster_ignored_with_vectors",
					"Vector Shapes Ignore Bitmap Raster Scale",
					"Pub Games Bitmap Scale is ignored while Sharp Vector Pub Games Artwork is enabled.",
					Adj("pubgame_vector_shapes", "false"));
			}

			if (!GetBool("controller_vibration") && SingleEdit(Refii.Game.GameInput.VibrationStrengthKey) && GetInt(Refii.Game.GameInput.VibrationStrengthKey, 100) > 0)
			{
				AddConflict(
					"vibration_strength_requires_vibration",
					"Controller Rumble Is Currently Off",
					"Vibration Strength has no effect while Controller Rumble / Vibration is turned off.",
					Adj("controller_vibration", "true"));
			}

			if (!GetBool("video_skip") && SingleEdit("video_skip_after") && GetDouble("video_skip_after", 0.0) > 0.001)
			{
				AddConflict(
					"video_skip_after_requires_skip",
					"Cutscene Video Skipping Is Currently Off",
					"Movie Skip Safety Delay is only used when Skip Cutscene Videos on Click / A is enabled.",
					Adj("video_skip", "true"));
			}

			if (GetBool(Refii.Audio.Engine_AudioSettings.MuteKey) && SingleEdit(Refii.Audio.Engine_AudioSettings.MasterVolumeKey) && GetInt(Refii.Audio.Engine_AudioSettings.MasterVolumeKey, 100) > 0)
			{
				AddConflict(
					"master_volume_while_muted",
					"Game Audio Is Currently Muted",
					"Raising Master Volume will not be heard while Mute is enabled.",
					Adj(Refii.Audio.Engine_AudioSettings.MuteKey, "false"));
			}

			if (!isMobileRenderer && !drsEnabled &&
				(SingleEdit(Refii.Core.Engine_DynamicResolution.TargetKey) ||
				 SingleEdit(Refii.Core.Engine_DynamicResolution.MinKey) ||
				 SingleEdit(Refii.Core.Engine_DynamicResolution.MaxKey)))
			{
				AddConflict(
					"drs_target_requires_drs",
					"Dynamic Resolution Is Currently Off",
					"Dynamic Resolution bounds and target FPS only take effect while Dynamic Resolution is enabled.",
					Adj(Refii.Core.Engine_DynamicResolution.EnabledKey, "true"));
			}

			if (!isMobileRenderer && scaler is not ("fsr" or "fsr2" or Refii.Core.Engine_Rtx.Fsr4Scaler) &&
				((SingleEdit("fsr_quality") && fsrQuality != "custom" && scaler != Refii.Core.Engine_Rtx.DlssScaler) ||
				 (SingleEdit("fsr_sharpness") && GetDouble("fsr_sharpness", 0.0) > 0.001)))
			{
				AddConflict(
					"fsr_option_requires_fsr",
					"Selected Upscaler Is Not FSR",
					"FSR Quality Mode and FSR Sharpness only apply when Upscaler is set to FSR 1.0 or FSR 2.2.",
					Adj("render_scaler", "fsr2"));
			}

			if (!dynSky && singleChangedKey.StartsWith("dynamic_sky_", StringComparison.Ordinal) &&
				singleChangedKey != "dynamic_sky_and_weather" &&
				GetToken(singleChangedKey) is not ("false" or "0" or "off"))
			{
				AddConflict(
					"dynamic_sky_sub_requires_parent",
					"Dynamic Procedural Sky & Weather Is Off",
					"This setting only takes effect when Dynamic Procedural Sky & Weather is enabled.",
					Adj("dynamic_sky_and_weather", "true"));
			}

			if (SingleEdit("far_rig_pose_spread") && GetBool("far_rig_pose_spread") && GetDouble("far_rig_pose_hz", 0.0) <= 0.001)
			{
				AddConflict(
					"far_pose_spread_needs_hz",
					"Distant Animation Rate Is Currently Set to Game Default (0)",
					"Staggering distant character poses only activates when Distant Animation Rate (Hz) is set above 0.",
					Adj("far_rig_pose_hz", "15"));
			}

			if (SingleEdit(Refii.Models.Engine_VertexLitProps.NoSpecularKey) && GetBool(Refii.Models.Engine_VertexLitProps.NoSpecularKey) &&
				!GetBool(Refii.Models.Engine_VertexLitProps.Key))
			{
				AddConflict(
					"vertex_lit_no_spec_needs_vertex_lit",
					"Corner Lighting Without Highlights Needs Vertex-Lit Props",
					"Skipping per-corner specular highlights requires Simpler Object Lighting (lite_vertex_lit_props) to be enabled.",
					Adj(Refii.Models.Engine_VertexLitProps.Key, "true"));
			}

			if (!GetBool("tree_card_lod") &&
				((SingleEdit("tree_card_far_levels") && GetBool("tree_card_far_levels")) ||
				 (SingleEdit(Refii.Models.Engine_TreeCardLods.ClusterKey) && GetBool(Refii.Models.Engine_TreeCardLods.ClusterKey))))
			{
				AddConflict(
					"tree_card_sub_requires_tree_card_lod",
					"Thin Distant Tree Leaf Cards Is Off",
					"This tree thinning option only applies when Thin Distant Tree Leaf Cards (tree_card_lod) is enabled.",
					Adj("tree_card_lod", "true"));
			}

			if (!GetBool("mesh_auto_lod") &&
				((SingleEdit(Refii.Models.Engine_TreeCardLods.TrunkKey) && GetBool(Refii.Models.Engine_TreeCardLods.TrunkKey)) ||
				 (SingleEdit(Refii.Models.Engine_MdlAutoLod.FarKey) && GetBool(Refii.Models.Engine_MdlAutoLod.FarKey))))
			{
				AddConflict(
					"auto_lod_sub_requires_mesh_auto_lod",
					"Automatic Mesh LOD Generation Is Off",
					"Generating extra far LOD levels requires mesh_auto_lod to be enabled.",
					Adj("mesh_auto_lod", "true"));
			}

			if (!liteShaders && IsLiteOnlyTuningEdit(singleChangedKey, Get(singleChangedKey)))
			{
				AddConflict(
					"lite_knob_on_full_shaders",
					"Lite Shader Option Has No Effect on Full Shaders",
					"This optimization only compiles into Lite or Ultra Low surface shaders and is ignored while Surface Shader Variant is Full.",
					Adj(Refii.Models.Engine_ShaderVariant.Key, "lite"));
			}
		}

		return conflicts;
	}

	private static bool IsLiteOnlyTuningEdit(string key, string rawValue)
	{
		string token = rawValue.Trim().Trim('"').ToLowerInvariant();
		if (key == Refii.Models.Engine_ShaderVariant.NormalMapsKey)
		{
			return token != "full";
		}

		if (key is "prop_far_shading_metres" or Refii.Entities.Engine_CharacterLevers.FarShadingKey)
		{
			return RuntimeSettingsModel.ParseDouble(token, "0") > 0.001;
		}

		if (key is Refii.Models.Engine_FlatLeaves.Key
			or Refii.Models.Engine_FlatCutouts.Key
			or Refii.Models.Engine_FlatCutouts.SwayingKey
			or Refii.Models.Engine_VertexLitProps.Key
			or Refii.Models.Engine_ShaderVariant.HalfPrecisionLightingKey
			or Refii.Models.Engine_CharacterShading.LiteKey
			or Refii.Models.Engine_CharacterCull.Key
			or Refii.Models.Engine_LeanVaryings.FragmentWorldKey
			or Refii.Models.Engine_LeanVaryings.TerrainViewFrameKey
			or Refii.Models.Engine_LeanVaryings.MediumpKey
			or Refii.Models.Engine_LeanVaryings.PropFragmentWorldKey
			or Refii.Models.Engine_LeanVaryings.PackLightmapUvKey
			or Refii.Models.Engine_ShaderVariant.WorldVertexKey
			or Refii.Lighting.Engine_ModernAmbientFold.Key
			or Refii.Models.Engine_ShaderSpecialisation.TerrainTrilinearKey
			or Refii.Models.Engine_ShaderSpecialisation.TerrainVertexFogKey)
		{
			return NormalizeBool(token);
		}

		return false;
	}

	private static string ValueOf(IReadOnlyDictionary<string, string> values, string key) =>
		values.TryGetValue(key, out string? v) && !string.IsNullOrEmpty(v) ? v : RuntimeCVarSet.DefaultOf(key);

	private static bool NormalizeBool(string raw) =>
		RuntimeConfig.NormalizeBoolValue(raw) == "true";

	private static bool SameSettingValue(string key, string left, string right)
	{
		if (RuntimeCVarSet.TryGet(key, out RuntimeCVarDefinition? def))
		{
			if (def.Type == RuntimeCVarType.Bool)
			{
				return NormalizeBool(left) == NormalizeBool(right);
			}

			if (def.Type == RuntimeCVarType.Int &&
				int.TryParse(left, NumberStyles.Integer, CultureInfo.InvariantCulture, out int li) &&
				int.TryParse(right, NumberStyles.Integer, CultureInfo.InvariantCulture, out int ri))
			{
				return li == ri;
			}

			if (def.Type == RuntimeCVarType.Double &&
				double.TryParse(left, NumberStyles.Float, CultureInfo.InvariantCulture, out double ld) &&
				double.TryParse(right, NumberStyles.Float, CultureInfo.InvariantCulture, out double rd))
			{
				return Math.Abs(ld - rd) < 1e-6;
			}
		}

		return string.Equals(left.Trim().Trim('"'), right.Trim().Trim('"'), StringComparison.OrdinalIgnoreCase);
	}
}
