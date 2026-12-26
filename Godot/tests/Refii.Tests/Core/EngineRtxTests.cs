using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Refii.Core;
using Refii.Launcher.Core;
using static GdUnit4.Assertions;

namespace Refii.Tests.Core;

/// <summary>What the patched engine adds, and what a stock engine or another card gets instead (<see cref="Engine_Rtx"/>).</summary>
[TestSuite]
public sealed class EngineRtxTests
{
	[TestCase]
	public void ValuesReadAsTheEngineTakesThem()
	{
		AssertThat(new[] { "off", "2x", "3X", " \"4x\" ", "8x", "", null }.Select(Engine_Rtx.ParseGeneratedFrames).ToArray())
			.IsEqual(new[] { 0, 1, 2, 3, 0, 0, 0 });
		AssertThat(new[] { "off", "low", "Medium", "high", "true", null }.Select(Engine_Rtx.ParseRayQuality).ToArray())
			.IsEqual(new[] { 0, 1, 2, 3, 0, 0 });
	}

	/// <summary>Frames are only generated where the picture has one camera's motion to follow.</summary>
	[TestCase]
	public void FramesAreGeneratedOnlyInTheWorldForOneCamera()
	{
		AssertThat(Engine_Rtx.GeneratesNow(1, worldShown: true, menuUp: false, splitScreen: false)).IsTrue();
		AssertThat(Engine_Rtx.GeneratesNow(0, true, false, false)).IsFalse();
		AssertThat(Engine_Rtx.GeneratesNow(3, false, false, false)).IsFalse();
		AssertThat(Engine_Rtx.GeneratesNow(3, true, true, false)).IsFalse();
		AssertThat(Engine_Rtx.GeneratesNow(3, true, false, true)).IsFalse();
	}

	/// <summary>Without the patched engine nothing is available, and the choices for it are not offered.</summary>
	[TestCase]
	public void AStockEngineOffersNoneOfIt()
	{
		AssertThat(Engine_Rtx.EngineBuilt).IsFalse();
		AssertThat(Engine_Rtx.DlssAvailable).IsFalse();
		AssertThat(Engine_Rtx.GeneratedFramesMax).IsEqual(0);

		SettingCapabilities? was = SettingMetadata.CapabilitiesOverride;
		try
		{
			SettingMetadata.CapabilitiesOverride = SettingMetadata.DesktopForwardPlus;
			AssertThat(SettingMetadata.OffersOption("render_scaler", "dlss")).IsFalse();
			AssertThat(SettingMetadata.OffersOption("render_scaler", "fsr4")).IsFalse();
			AssertThat(SettingMetadata.OffersOption("render_scaler", "fsr2")).IsTrue();
			AssertThat(Engine_Rtx.RayTracingBuilt).IsFalse();
			AssertThat(Engine_Rtx.RayTracingKeys.Length).IsEqual(8);
			foreach (string key in Engine_Rtx.RayTracingKeys.Append(Engine_Rtx.FrameGenerationKey))
			{
				AssertThat(RuntimeCVarSet.TryGet(key, out RuntimeCVarDefinition? definition)).OverrideFailureMessage(key).IsTrue();
				AssertThat(definition!.DefaultValue).IsEqual(definition.Type == RuntimeCVarType.Bool ? "false" : "off");
				AssertThat(definition.IsSupportedBy(SettingMetadata.DesktopForwardPlus)).IsFalse();
				AssertThat(definition.IsSupportedBy(SettingMetadata.DesktopForwardPlus | (key == Engine_Rtx.FrameGenerationKey
					? SettingCapabilities.RtxEngine : SettingCapabilities.RayTracingEngine))).IsTrue();
			}

			SettingMetadata.CapabilitiesOverride = SettingMetadata.DesktopForwardPlus | SettingCapabilities.RtxEngine;
			AssertThat(SettingMetadata.OffersOption("render_scaler", "dlss")).IsTrue();
			AssertThat(SettingMetadata.OffersOption("render_scaler", "fsr4")).IsFalse();
			SettingMetadata.CapabilitiesOverride = SettingMetadata.DesktopForwardPlus | SettingCapabilities.FsrEngine;
			AssertThat(SettingMetadata.OffersOption("render_scaler", "fsr4")).IsTrue();
		}
		finally
		{
			SettingMetadata.CapabilitiesOverride = was;
		}
	}

	/// <summary>
	/// A choice the engine must be started for says so; the others do not. On a stock engine no launch would start
	/// it, so nothing is promised.
	/// </summary>
	[TestCase]
	public void ChoicesTheEngineStartedWithoutWaitForTheNextLaunch()
	{
		SettingCapabilities? was = SettingMetadata.CapabilitiesOverride;
		try
		{
			SettingMetadata.CapabilitiesOverride = SettingMetadata.DesktopForwardPlus;
			AssertThat(SettingMetadata.NeedsRestartAt("render_scaler", "dlss")).IsFalse();
			AssertThat(SettingMetadata.NeedsRestartAt("render_scaler", "fsr4")).IsFalse();
			AssertThat(SettingMetadata.NeedsRestartAt(Engine_Rtx.FrameGenerationKey, "2x")).IsFalse();
			SettingMetadata.CapabilitiesOverride = SettingMetadata.DesktopForwardPlus | SettingCapabilities.RtxEngine |
				SettingCapabilities.FsrEngine | SettingCapabilities.RayTracingEngine;
			AssertWaitsForLaunch();
		}
		finally
		{
			SettingMetadata.CapabilitiesOverride = was;
		}
	}

	private static void AssertWaitsForLaunch()
	{
		AssertThat(SettingMetadata.NeedsRestartAt("render_scaler", "dlss")).IsTrue();
		AssertThat(SettingMetadata.NeedsRestartAt("render_scaler", "fsr4")).IsTrue();
		AssertThat(SettingMetadata.NeedsRestartAt("render_scaler", "fsr2")).IsFalse();
		AssertThat(SettingMetadata.NeedsRestartAt(Engine_Rtx.FrameGenerationKey, "2x")).IsTrue();
		AssertThat(SettingMetadata.NeedsRestartAt(Engine_Rtx.FrameGenerationKey, "off")).IsFalse();
		AssertThat(SettingMetadata.NeedsRestartAt(Engine_Rtx.RayReconstructionKey, "true")).IsTrue();
		AssertThat(SettingMetadata.NeedsRestartAt(Engine_Rtx.RayReconstructionKey, "false")).IsFalse();
		AssertThat(SettingMetadata.NeedsRestartAt(Engine_Rtx.LatePostKey, "true")).IsFalse();
		AssertThat(SettingMetadata.NeedsRestartAt(Engine_Rtx.SunShadowsKey, "low")).IsTrue();
		AssertThat(SettingMetadata.NeedsRestartAt(Engine_Rtx.SunShadowsKey, "off")).IsFalse();
		AssertThat(SettingMetadata.NeedsRestartAt(Engine_Rtx.ReflectionsKey, "high")).IsTrue();
		AssertThat(SettingMetadata.NeedsRestartAt(Engine_Rtx.WaterKey, "true")).IsTrue();
		AssertThat(SettingMetadata.NeedsRestartAt(Engine_Rtx.WaterKey, "false")).IsFalse();
	}

	/// <summary>The log line gives the reason when something chosen does not run.</summary>
	[TestCase]
	public void TheLogSaysWhatRunsAndWhyNot()
	{
		AssertThat(Engine_Rtx.Describe(false, "off", 0, 0, "off", default, "off", "off"))
			.IsEqual("[rtx] DLSS not chosen; frame generation off; ray-traced sun shadows off");
		AssertThat(Engine_Rtx.Describe(true, "on", 1, 0, "scheduling is off", Sun(3), "on", "off"))
			.IsEqual("[rtx] DLSS on; frame generation 2x asked, scheduling is off; ray-traced sun shadows 3, on");
		AssertThat(Engine_Rtx.Describe(true, "on", 3, 1, "on", default, "off", "off"))
			.IsEqual("[rtx] DLSS on; frame generation 4x asked, 2x is the most this card does, on; ray-traced sun shadows off");
		AssertThat(Engine_Rtx.Describe(true, "on", 3, 3, "on", default, "off", "off")).Contains("frame generation 4x, on;");
		AssertThat(Engine_Rtx.Describe(false, "off", 0, 0, "off", default, "off", "off", "on, FSR 3.1.6")).StartsWith("[rtx] FSR 4 on, FSR 3.1.6; frame");
		var rays = Sun(1) with { LeafShadows = true, Reflections = 2, Water = true };
		AssertThat(Engine_Rtx.Describe(false, "off", 0, 0, "off", rays, "on", "the card has no ray tracing"))
			.EndsWith("ray-traced sun shadows 1, on; other ray tracing reflections 2, water, leaf shadows, the card has no ray tracing");
	}

	/// <summary>
	/// Our own effects only make way for rays that are really there. On a card without ray tracing the engine keeps its
	/// setting and says no in its status, and the picture has to stay what it was.
	/// </summary>
	[TestCase]
	public void OurEffectsStayWhereNoRaysAreTraced()
	{
		var all = Sun(3) with { AmbientOcclusion = 1, Reflections = 1, Water = true, LightShafts = true };
		AssertThat(Engine_Rtx.Traced(all, "on")).IsEqual((true, true, true, true));
		AssertThat(Engine_Rtx.Traced(default, "on")).IsEqual((false, false, false, false));
		foreach (string status in new[] { "off", "unsupported: the graphics card or driver has no ray queries", string.Empty })
		{
			AssertThat(Engine_Rtx.Traced(all, status)).OverrideFailureMessage($"\"{status}\"").IsEqual((false, false, false, false));
		}
	}

	private static Engine_Rtx.RayTracing Sun(int quality) => default(Engine_Rtx.RayTracing) with { SunShadows = quality };

	/// <summary>The Classic lighting keeps the original's look whatever is chosen, and leaves need the sun's rays.</summary>
	[TestCase]
	public void RayTracingChoicesAreReadTogether()
	{
		var config = new System.Collections.Generic.Dictionary<string, string>
		{
			[Engine_Rtx.LeafShadowsKey] = "true", [Engine_Rtx.LampShadowsKey] = "medium", [Engine_Rtx.LightShaftsKey] = "true",
		};
		Engine_Rtx.RayTracing rays = Engine_Rtx.RayTracing.From(config, classicLighting: false);
		AssertThat(rays.LampShadows).IsEqual(2);
		AssertThat(rays.ShaderRays).IsTrue();
		AssertThat(rays.Scene).IsTrue();
		AssertThat(Engine_Rtx.RayTracing.From(config, classicLighting: true)).IsEqual(default(Engine_Rtx.RayTracing));
		AssertThat((default(Engine_Rtx.RayTracing) with { LeafShadows = true }).Scene).IsFalse();
		AssertThat((Sun(1) with { LeafShadows = true }).Scene).IsTrue();
		// Glass sends its own rays for its reflections; ambient occlusion and the rest need none from materials.
		AssertThat((default(Engine_Rtx.RayTracing) with { Reflections = 1 }).ShaderRays).IsTrue();
		AssertThat((Sun(3) with { AmbientOcclusion = 3, LampShadows = 3, BouncedLight = 3 }).ShaderRays).IsFalse();
	}

	private static string HelpOf(RuntimeCVarDefinition definition) => SettingHelpText.ForSetting(definition);

	/// <summary>The help text lists the choices the setting offers, and no others.</summary>
	[TestCase]
	public void TheHelpNamesDlssOnlyWhereItIsOffered()
	{
		SettingCapabilities? was = SettingMetadata.CapabilitiesOverride;
		try
		{
			AssertThat(RuntimeCVarSet.TryGet("render_scaler", out RuntimeCVarDefinition? scaler)).IsTrue();
			AssertThat(RuntimeCVarSet.TryGet("fsr_quality", out RuntimeCVarDefinition? quality)).IsTrue();
			SettingMetadata.CapabilitiesOverride = SettingMetadata.DesktopForwardPlus;
			AssertThat(HelpOf(scaler!)).NotContains("DLSS").Contains("FSR 2.2");
			AssertThat(HelpOf(quality!)).NotContains("DLSS");
			SettingMetadata.CapabilitiesOverride = SettingMetadata.DesktopForwardPlus | SettingCapabilities.RtxEngine;
			AssertThat(HelpOf(scaler!)).Contains("NVIDIA DLSS");
		}
		finally
		{
			SettingMetadata.CapabilitiesOverride = was;
		}
	}

	[TestCase]
	public void TheCounterShowsBothRatesWhileFramesAreGenerated()
	{
		AssertThat(Refii.Game.GameFpsCounter.Count(60.2, 0.0)).IsEqual("60");
		AssertThat(Refii.Game.GameFpsCounter.Count(60.2, 240.4)).IsEqual("60 (240)");
	}

	/// <summary>Each preset sets every effect and is found again from what it set; anything else is Custom.</summary>
	[TestCase]
	public void TheOneRayTracingSettingFollowsItsEffects()
	{
		var values = new Dictionary<string, string>();
		AssertThat(RayTracingPresets.Current(values)).IsEqual(RayTracingPresets.Off);
		foreach (string preset in new[] { "low", "medium", "high", RayTracingPresets.Off })
		{
			AssertThat(RayTracingPresets.Values(preset)!.Keys.ToArray()).IsEqual(Engine_Rtx.RayTracingKeys);
			AssertThat(RayTracingPresets.Apply(preset, values)).IsTrue();
			AssertThat(values[Engine_Rtx.PresetKey]).IsEqual(preset);
			AssertThat(RayTracingPresets.Current(values)).IsEqual(preset);
			foreach ((string key, string value) in RayTracingPresets.Values(preset)!)
			{
				AssertThat(RuntimeCVarSet.TryGet(key, out RuntimeCVarDefinition? definition)).IsTrue();
				AssertThat(RuntimeSettingsModel.OptionsFor(definition!, values).Any(option => option.Value == value) || value is "true" or "false")
					.OverrideFailureMessage($"{preset}: {key}={value}").IsTrue();
			}
		}

		values[Engine_Rtx.WaterKey] = "true";
		AssertThat(RayTracingPresets.Current(values)).IsEqual(RayTracingPresets.Custom);
		AssertThat(RayTracingPresets.Apply(RayTracingPresets.Custom, values)).IsFalse();
		AssertThat(values[Engine_Rtx.WaterKey]).IsEqual("true");
		AssertThat(Engine_Rtx.NeedsLaunchSwitch(Engine_Rtx.PresetKey, "low")).IsTrue();
		AssertThat(Engine_Rtx.NeedsLaunchSwitch(Engine_Rtx.PresetKey, "off")).IsFalse();
	}

	private static System.Func<string, string> Settings(params (string Key, string Value)[] set) =>
		key => set.Where(one => one.Key == key).Select(one => one.Value).FirstOrDefault() ?? RuntimeCVarSet.DefaultOf(key);

	/// <summary>The readout names every feature that was chosen, and for one that does nothing the reason.</summary>
	[TestCase]
	public void TheReadoutSaysWhatRunsAndWhyNot()
	{
		AssertThat(Engine_Rtx.StatusLines(Settings(), "off", 0, "off", "off", "off").Count).IsEqual(0);

		var all = Settings(("render_scaler", "dlss"), (Engine_Rtx.FrameGenerationKey, "4x"),
			(Engine_Rtx.SunShadowsKey, "high"), (Engine_Rtx.WaterKey, "true"), ("water_quality", "low"));
		string[] lines = Engine_Rtx.StatusLines(all, "on", 1, "on: 2x", "on", "on").ToArray();
		AssertThat(lines.Length).IsEqual(4);
		AssertThat(lines[0]).IsEqual("DLSS: on");
		AssertThat(lines[1]).IsEqual("Frame Generation: 2x, the most this card does");
		AssertThat(lines[2]).IsEqual($"{SettingConflictRules.LabelOf(Engine_Rtx.SunShadowsKey)}: high");
		AssertThat(lines[3]).Contains("no effect, needs").Contains(SettingConflictRules.LabelOf("water_quality"));

		lines = Engine_Rtx.StatusLines(all, "off", 0, "off", "unsupported: no ray queries", "off").ToArray();
		AssertThat(lines[0]).IsEqual("DLSS: starts at the next launch, FSR 2.2 instead");
		AssertThat(lines[1]).IsEqual("Frame Generation: 4x not running, starts at the next launch");
		AssertThat(lines[2]).EndsWith("not running, unsupported: no ray queries");
		AssertThat(lines[3]).EndsWith("not running, starts at the next launch");

		string Reconstruct(string status, params (string, string)[] set) => Engine_Rtx.StatusLines(
			Settings(set.Append((Engine_Rtx.RayReconstructionKey, "true")).ToArray()), "on", 0, "off", "on", "on", "", status)
			.Single(line => line.StartsWith("Ray Reconstruction", System.StringComparison.Ordinal));
		(string, string) rtx = ("render_scaler", "dlss"), sun = (Engine_Rtx.SunShadowsKey, "low");
		AssertThat(Reconstruct("on", rtx, sun)).IsEqual("Ray Reconstruction: on");
		AssertThat(Reconstruct("ready", rtx, sun)).EndsWith("no ray-traced effect in this view");
		AssertThat(Reconstruct("unsupported: no files", rtx, sun)).EndsWith("not running, unsupported: no files");
		AssertThat(Reconstruct("on", rtx)).EndsWith("no effect, needs a ray-traced effect");
		AssertThat(Reconstruct("on", sun)).EndsWith("no effect, needs DLSS");

		var fsr4 = Settings(("render_scaler", "fsr4"));
		AssertThat(Engine_Rtx.StatusLines(fsr4, "off", 0, "off", "off", "off", "on, FSR 4.1.2").Single()).IsEqual("FSR 4: on, FSR 4.1.2");
		AssertThat(Engine_Rtx.StatusLines(fsr4, "off", 0, "off", "off", "off", "available").Single()).IsEqual("FSR 4: available");
		AssertThat(Engine_Rtx.StatusLines(fsr4, "off", 0, "off", "off", "off", "off").Single()).IsEqual("FSR 4: starts at the next launch, FSR 2.2 instead");

		// HDR output does not stand in the way: the engine shows HDR10 while it makes frames.
		var hdr = Settings((Engine_Rtx.FrameGenerationKey, "2x"), ("hdr_output", "true"));
		AssertThat(Engine_Rtx.StatusLines(hdr, "on", 1, "on: 2x", "off", "off").Single()).IsEqual("Frame Generation: 2x");
	}

	/// <summary>Low and Ultra latency start NVIDIA Reflex, with or without DLSS, and only an engine that has it says so.</summary>
	[TestCase]
	public void LowLatencyTurnsReflexOn()
	{
		AssertThat(new[] { "standard", "low", "ultra", "junk" }.Select(Engine_LowLatency.ReflexMode).ToArray()).IsEqual(new[] { 0, 1, 2, 0 });
		string Launch(string mode) => Engine_Rtx.LaunchSettings(new Dictionary<string, string> { [Engine_LowLatency.Key] = mode }, classicLighting: true);
		AssertThat(Launch("standard")).IsEqual(string.Empty);
		AssertThat(Launch("low")).IsEqual("streamline/enabled=true\n");
		AssertThat(Launch("ultra")).IsEqual("streamline/enabled=true\n");

		var ultra = Settings((Engine_LowLatency.Key, "ultra"));
		AssertThat(Engine_Rtx.StatusLines(ultra, "on", 0, "off", "off", "off").Count).IsEqual(0);
		string Line(string status) => Engine_Rtx.StatusLines(ultra, "on", 0, "off", "off", "off", reflexStatus: status).Single();
		AssertThat(Line("on")).IsEqual("NVIDIA Reflex: on");
		AssertThat(Line("off")).IsEqual("NVIDIA Reflex: not running, starts at the next launch");
		AssertThat(Engine_Rtx.Describe(false, "on", 0, 0, "off", default, "off", "off", reflexStatus: "on"))
			.IsEqual("[rtx] DLSS not chosen; frame generation off; Reflex on; ray-traced sun shadows off");

		SettingCapabilities? was = SettingMetadata.CapabilitiesOverride;
		try
		{
			AssertThat(RuntimeCVarSet.TryGet(Engine_LowLatency.Key, out RuntimeCVarDefinition? latency)).IsTrue();
			SettingMetadata.CapabilitiesOverride = SettingMetadata.DesktopForwardPlus;
			AssertThat(HelpOf(latency!)).NotContains("Reflex");
			AssertThat(SettingMetadata.NeedsRestartAt(Engine_LowLatency.Key, "low")).IsFalse();
			SettingMetadata.CapabilitiesOverride = SettingMetadata.DesktopForwardPlus | SettingCapabilities.RtxEngine;
			AssertThat(HelpOf(latency!)).Contains("NVIDIA Reflex");
			AssertThat(SettingMetadata.NeedsRestartAt(Engine_LowLatency.Key, "low")).IsTrue();
			AssertThat(SettingMetadata.NeedsRestartAt(Engine_LowLatency.Key, "standard")).IsFalse();
			AssertThat(Refii.Ui.Engine_UiDisplayOptions.DescriptionKey(Engine_LowLatency.Key)).IsEqual("REFII_DISPLAY_LOW_LATENCY_REFLEX_DESC");
		}
		finally
		{
			SettingMetadata.CapabilitiesOverride = was;
		}
	}

	/// <summary>
	/// Reflections take a surface for metal by the sum that packs the metallic map, and never by the exponent alone: the
	/// shipped materials all state the same one, so that made mirrors of skin, cloth and wood.
	/// </summary>
	[TestCase]
	public void ReflectionsKnowMetalAsTheTexturePackerDoes()
	{
		string Source(string file) => System.IO.File.ReadAllText(System.IO.Path.Combine(RepoSourceHelper.RepoRoot, "Godot", "src", "Engine", file));
		static (string, string)[] Ramps(string text) => System.Text.RegularExpressions.Regex
			.Matches(text, @"[sS]moothstep\((0\.\d+)f?, (0\.\d+)f?,").Select(m => (m.Groups[1].Value, m.Groups[2].Value)).ToArray();
		static string Body(string text, string start) => text[text.IndexOf(start, System.StringComparison.Ordinal)..] is var rest
			? rest[..rest.IndexOf("\n}", System.StringComparison.Ordinal)] : string.Empty;

		string shader = Source("material/standard_material_body.gdshaderinc").Replace("\r\n", "\n");
		string packer = Source("tex/Engine_TexOrm.cs").Replace("\r\n", "\n");
		packer = packer[packer.IndexOf("byte Metallic(", System.StringComparison.Ordinal)..packer.IndexOf("float Smoothstep(", System.StringComparison.Ordinal)];
		AssertThat(Ramps(packer).Length).IsEqual(2);
		AssertThat(Ramps(Body(shader, "float fable_metal("))).IsEqual(Ramps(packer));
		AssertThat(shader).Contains("has_envmap && traced_finish == 0 ? 1.0 : fable_traced_gloss(sqrt(spec_colour), spec_power)");
		AssertThat(shader).Contains("if (FABLE_IS_PBR && traced_finish != 1)");
		AssertThat(shader).Contains($"uniform int {Refii.Models.Engine_SurfaceFinish.ShaderParameter} = 0;");
	}
}
