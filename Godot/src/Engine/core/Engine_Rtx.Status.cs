using System;
using System.Collections.Generic;
using Refii.Launcher.Core;

namespace Refii.Core;

/// <summary>WHAT RUNS NOW, AND WHY SOMETHING DOES NOT: the lines the performance readout and the benchmark comparison show.</summary>
public static partial class Engine_Rtx
{
	/// <summary>What a line says of an effect that is at work.</summary>
	internal const string Running = "on";

	/// <summary>
	/// What <paramref name="rayKey"/> builds on and does not have: the settings to change, with the value each needs.
	/// Empty when nothing is missing, whether or not the effect is chosen. Pure.
	/// </summary>
	/// <param name="rayKey">One of <see cref="RayTracingKeys"/>.</param>
	/// <param name="value">A setting's value in force, by its key.</param>
	public static List<(string Key, string Value)> Needs(string rayKey, Func<string, string> value)
	{
		var needs = new List<(string, string)>();
		void Need(string key, string wanted, bool met)
		{
			if (!met)
			{
				needs.Add((key, wanted));
			}
		}

		bool On(string key) => RuntimeConfig.NormalizeBoolValue(value(key)) == "true";
		string shaders = Token(value(Refii.Models.Engine_ShaderVariant.Key));
		Need("lighting_model", "modern", Token(value("lighting_model")) is not ("classic" or "fable"));
		switch (rayKey)
		{
			case SunShadowsKey:
				Need("sun_shadows", "true", On("sun_shadows"));
				Need("sun_shadow_distance", "200", RuntimeSettingsModel.ParseDouble(value("sun_shadow_distance"), "200") > 0.001);
				break;
			case LeafShadowsKey:
				Need(SunShadowsKey, "medium", ParseRayQuality(value(SunShadowsKey)) > 0);
				break;
			case LampShadowsKey:
				Need("placed_light_shadows", "true", On("placed_light_shadows"));
				break;
			case LightShaftsKey:
				Need("volumetric_fog", "true", On("volumetric_fog"));
				Need(Refii.Models.Engine_ShaderVariant.Key, "full", shaders is not ("ultra_low" or "ultralow"));
				break;
			case ReflectionsKey:
				Need(Refii.Models.Engine_ShaderVariant.Key, "full", shaders is "full" or "");
				break;
			case WaterKey:
				Need("water_quality", "balanced", Token(value("water_quality")) is not ("low" or "0"));
				break;
		}

		return needs;
	}

	/// <summary><see cref="Needs"/> in words, or empty: "needs Dynamic Torch &amp; Lamp Shadows: On". Pure.</summary>
	internal static string DescribeNeeds(string rayKey, Func<string, string> value)
	{
		List<(string Key, string Value)> needs = Needs(rayKey, value);
		return needs.Count == 0 ? string.Empty : "needs " + string.Join(", ", needs.ConvertAll(
			need => $"{SettingConflictRules.LabelOf(need.Key)}: {SettingConflictRules.FormatValue(need.Key, need.Value)}"));
	}

	/// <summary>
	/// One line for DLSS or FSR 4, frame generation and each ray tracing effect that is chosen: "name: what it does now or why it
	/// does nothing". Empty when none is chosen. Pure.
	/// </summary>
	/// <param name="value">A setting's value in force, by its key.</param>
	/// <param name="dlssStatus">The engine's word on DLSS.</param>
	/// <param name="frames">The generated frames asked of the engine now.</param>
	/// <param name="framesStatus">The engine's word on frame generation.</param>
	/// <param name="sunStatus">The engine's word on the sun's rays.</param>
	/// <param name="sceneStatus">The engine's word on its scene for all other rays.</param>
	/// <param name="fsr4Status">The engine's word on AMD's FSR.</param>
	/// <param name="reconstructStatus">The engine's word on Ray Reconstruction.</param>
	/// <param name="reflexStatus">The engine's word on Reflex, or null to leave it out: Low Latency Mode does more than that.</param>
	internal static List<string> StatusLines(
		Func<string, string> value, string dlssStatus, int frames, string framesStatus, string sunStatus, string sceneStatus, string fsr4Status = "",
		string reconstructStatus = "", string? reflexStatus = null)
	{
		var lines = new List<string>();
		string scaler = Token(value("render_scaler"));
		if (scaler == Fsr4Scaler)
		{
			lines.Add("FSR 4: " + (fsr4Status.StartsWith(Running, StringComparison.Ordinal) || fsr4Status == "available"
				? fsr4Status
				: Reason(fsr4Status) + ", FSR 2.2 instead"));
		}
		else if (scaler == DlssScaler)
		{
			lines.Add("DLSS: " + (dlssStatus == Running ? Running : Reason(dlssStatus) + ", FSR 2.2 instead"));
		}

		if (NeedsLaunchSwitch(RayReconstructionKey, value(RayReconstructionKey)))
		{
			bool noisy = Array.Exists(NoisyKeys, key => ParseRayQuality(value(key)) > 0);
			lines.Add("Ray Reconstruction: " + (scaler != DlssScaler ? "no effect, needs DLSS"
				: !noisy ? "no effect, needs a ray-traced effect"
				: reconstructStatus == Running ? Running
				: "not running, " + (reconstructStatus == "ready" ? "no ray-traced effect in this view" : Reason(reconstructStatus))));
		}

		int asked = ParseGeneratedFrames(value(FrameGenerationKey));
		if (asked > 0)
		{
			lines.Add("Frame Generation: " + (frames == 0 ? $"{asked + 1}x not running, {Reason(framesStatus)}"
				: !framesStatus.StartsWith(Running, StringComparison.Ordinal) ? $"{frames + 1}x, {framesStatus}"
				: frames < asked ? $"{frames + 1}x, the most this card does"
				: $"{frames + 1}x"));
		}

		if (reflexStatus is not null && NeedsLaunchSwitch(Engine_LowLatency.Key, value(Engine_LowLatency.Key)))
		{
			lines.Add("NVIDIA Reflex: " + (reflexStatus == Running ? Running : "not running, " + Reason(reflexStatus)));
		}

		foreach (string key in RayTracingKeys)
		{
			if (!NeedsLaunchSwitch(key, value(key)))
			{
				continue;
			}

			string status = key == SunShadowsKey ? sunStatus : sceneStatus;
			string missing = DescribeNeeds(key, value);
			lines.Add($"{SettingConflictRules.LabelOf(key)}: " + (
				status != Running ? "not running, " + Reason(status)
				: missing.Length != 0 ? "no effect, " + missing
				: SettingConflictRules.FormatValue(key, value(key)).ToLowerInvariant()));
		}

		return lines;
	}

	/// <summary>The effects whose noise Ray Reconstruction takes out.</summary>
	internal static readonly string[] NoisyKeys = { SunShadowsKey, LampShadowsKey, AmbientOcclusionKey, BouncedLightKey, ReflectionsKey };

	/// <summary>The engine's status as the reason something does not run: "off" means it was not asked at launch.</summary>
	private static string Reason(string status) => status is "off" or "" ? "starts at the next launch" : status;

	/// <summary>What a comparison of the effects can run here (<see cref="Engine_BenchmarkComparison.Plan"/>). Main thread.</summary>
	public static Engine_BenchmarkComparison.Abilities AbilitiesNow() => new(
		RayTracingBuilt ? SunShadowStatus : NotBuilt, RayTracingBuilt ? RaySceneStatus : NotBuilt, DlssAvailable, Fsr4Available, GeneratedFramesMax, RayReconstructionAvailable);

	private const string NotBuilt = "not in this engine";

	/// <summary><see cref="StatusLines"/> of the running game. Main thread.</summary>
	public static List<string> StatusNow()
	{
		IReadOnlyDictionary<string, string> config = Engine_RefiiConfig.Read(out _);
		Godot.GodotObject? engine = Streamline.Value;
		const string NoFiles = "NVIDIA's files are not installed";
		return StatusLines(
			key => Engine_RefiiConfig.String(config, key, RuntimeCVarSet.DefaultOf(key)),
			engine?.Call(Names.GetStatus).AsString() ?? NoFiles,
			_generated,
			engine?.Call(Names.GetFrameGenerationStatus).AsString() ?? NoFiles,
			RayTracingBuilt ? SunShadowStatus : NotBuilt,
			RayTracingBuilt ? RaySceneStatus : NotBuilt,
			Fsr4Status ?? "AMD's files are not installed",
			engine is null ? NoFiles : RayReconstructionStatus,
			engine is null ? null : ReflexStatus);
	}
}
