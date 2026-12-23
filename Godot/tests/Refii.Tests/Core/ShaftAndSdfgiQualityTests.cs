namespace Refii.Tests.Core;

using System.IO;
using GdUnit4;
using Godot;
using Refii.Launcher.Core;
using Refii.Lighting;
using static GdUnit4.Assertions;

/// <summary>
/// `shaft_quality` (12 shaft steps at quarter resolution) and `sdfgi_quality` (SDFGI rays, convergence and
/// light updates): both default to auto, which is how the engine behaved before they existed.
/// </summary>
[TestSuite]
public class ShaftAndSdfgiQualityTests
{
	private static System.Collections.Generic.IReadOnlyDictionary<string, string> Desktop(string preset) =>
		GraphicsPresets.Values(preset, SettingMetadata.DesktopForwardPlus)!;

	[TestCase]
	public void AutoTracesEightStepsAtEitherResolution()
	{
		AssertThat(Engine_PostFxEffect.ResolveShaftSteps(2, "auto")).IsEqual(8);
		AssertThat(Engine_PostFxEffect.ResolveShaftSteps(4, "auto")).IsEqual(8);
		AssertThat(Engine_PostFxEffect.ResolveShaftSteps(4, null)).IsEqual(8);
	}

	[TestCase]
	public void FineTracesTwelveStepsOnlyAtQuarterResolution()
	{
		AssertThat(Engine_PostFxEffect.ResolveShaftSteps(4, "fine")).IsEqual(12);
		AssertThat(Engine_PostFxEffect.ResolveShaftSteps(2, "fine")).IsEqual(8);
		AssertThat(Engine_PostFxEffect.ResolveShaftSteps(4, "FINE ")).IsEqual(12);
	}

	[TestCase]
	public void UnknownShaftQualityCountsAsAuto()
	{
		AssertThat(Engine_PostFxEffect.ResolveShaftSteps(4, "ultra")).IsEqual(8);
		AssertThat(Engine_PostFxEffect.ResolveShaftSteps(4, "")).IsEqual(8);
	}

	[TestCase]
	public void SdfgiAutoNullAndJunkLeaveTheProjectValuesAlone()
	{
		AssertThat(Engine_SdfgiTuning.Resolve("auto")).IsNull();
		AssertThat(Engine_SdfgiTuning.Resolve(null)).IsNull();
		AssertThat(Engine_SdfgiTuning.Resolve("junk")).IsNull();
	}

	[TestCase]
	public void EverySdfgiTierGivesTheDocumentedValues()
	{
		Engine_SdfgiTuning.Tier low = Engine_SdfgiTuning.Resolve("low")!.Value;
		AssertThat(low.RayCount).IsEqual(RenderingServer.EnvironmentSdfgiRayCount.Count8);
		AssertThat(low.FramesToConverge).IsEqual(RenderingServer.EnvironmentSdfgiFramesToConverge.In30Frames);
		AssertThat(low.FramesToUpdateLight).IsEqual(RenderingServer.EnvironmentSdfgiFramesToUpdateLight.In8Frames);

		Engine_SdfgiTuning.Tier medium = Engine_SdfgiTuning.Resolve("Medium ")!.Value;
		AssertThat(medium.RayCount).IsEqual(RenderingServer.EnvironmentSdfgiRayCount.Count16);
		AssertThat(medium.FramesToConverge).IsEqual(RenderingServer.EnvironmentSdfgiFramesToConverge.In20Frames);
		AssertThat(medium.FramesToUpdateLight).IsEqual(RenderingServer.EnvironmentSdfgiFramesToUpdateLight.In4Frames);

		Engine_SdfgiTuning.Tier high = Engine_SdfgiTuning.Resolve("high")!.Value;
		AssertThat(high.RayCount).IsEqual(RenderingServer.EnvironmentSdfgiRayCount.Count32);
		AssertThat(high.FramesToConverge).IsEqual(RenderingServer.EnvironmentSdfgiFramesToConverge.In15Frames);
		AssertThat(high.FramesToUpdateLight).IsEqual(RenderingServer.EnvironmentSdfgiFramesToUpdateLight.In2Frames);

		Engine_SdfgiTuning.Tier ultra = Engine_SdfgiTuning.Resolve("ultra")!.Value;
		AssertThat(ultra.RayCount).IsEqual(RenderingServer.EnvironmentSdfgiRayCount.Count64);
		AssertThat(ultra.FramesToConverge).IsEqual(RenderingServer.EnvironmentSdfgiFramesToConverge.In10Frames);
		AssertThat(ultra.FramesToUpdateLight).IsEqual(RenderingServer.EnvironmentSdfgiFramesToUpdateLight.In1Frame);
	}

	[TestCase]
	public void SdfgiTiersRiseInRaysAndFallInSettleAndUpdateFrames()
	{
		string[] order = { "low", "medium", "high", "ultra" };
		for (int i = 1; i < order.Length; i++)
		{
			Engine_SdfgiTuning.Tier a = Engine_SdfgiTuning.Resolve(order[i - 1])!.Value;
			Engine_SdfgiTuning.Tier b = Engine_SdfgiTuning.Resolve(order[i])!.Value;
			AssertThat((int)b.RayCount > (int)a.RayCount).OverrideFailureMessage(order[i]).IsTrue();
			AssertThat((int)b.FramesToConverge < (int)a.FramesToConverge).OverrideFailureMessage(order[i]).IsTrue();
			AssertThat((int)b.FramesToUpdateLight < (int)a.FramesToUpdateLight).OverrideFailureMessage(order[i]).IsTrue();
		}
	}

	[TestCase]
	public void BothSettingsAreRegisteredWithAutoDefaultsAndMetadata()
	{
		Check("shaft_quality", "auto|Auto,fine|Fine");
		Check("sdfgi_quality", "auto|Auto,low|Low,medium|Medium,high|High,ultra|Ultra");
	}

	private static void Check(string key, string allowed)
	{
		AssertThat(RuntimeCVarSet.TryGet(key, out RuntimeCVarDefinition? def)).OverrideFailureMessage(key).IsTrue();
		AssertThat(def!.DefaultValue).IsEqual("auto");
		AssertThat(def.AllowedValues).IsEqual(allowed);
		SettingPresentation meta = SettingMetadata.Classify(def);
		AssertThat(meta.Tab).IsEqual(SettingsTab.Graphics);
		AssertThat(meta.Tier).IsEqual(SettingTier.Advanced);
		AssertThat(meta.HandledByLightingModal).IsTrue();
	}

	[TestCase]
	public void EveryDesktopPresetStatesBothAsAutoAtRevision34()
	{
		AssertThat(GraphicsPresets.Revision).IsGreaterEqual(34);
		foreach (string preset in GraphicsPresets.Order)
		{
			AssertThat(Desktop(preset)["shaft_quality"]).OverrideFailureMessage(preset).IsEqual("auto");
			AssertThat(Desktop(preset)["sdfgi_quality"]).OverrideFailureMessage(preset).IsEqual("auto");
		}
	}

	[TestCase]
	public void TheShaftShaderTakesItsStepCountFromThePushConstant()
	{
		string source = File.ReadAllText(Path.Combine(RepoSourceHelper.RepoRoot,
			"Godot", "src", "Engine", "Lighting", "fable_postfx_volumetric_shafts.glslinc"));
		AssertThat(source).Contains("push.ray_steps");
		AssertThat(source).Contains("int ray_steps;");
		AssertThat(source).NotContains("const int RAY_STEPS = 8");
		AssertThat(source).NotContains("s < RAY_STEPS");
	}

	[TestCase]
	public void SdfgiDecisionWritesOnlyOnChangeAndRestoresOnceAfterATier()
	{
		Engine_SdfgiTuning.Tier? none = null;
		Engine_SdfgiTuning.Tier? low = Engine_SdfgiTuning.Resolve("low");
		Engine_SdfgiTuning.Tier? high = Engine_SdfgiTuning.Resolve("high");

		AssertThat(Engine_SdfgiTuning.Decide(none, none)).IsEqual(Engine_SdfgiTuning.Action.None);
		AssertThat(Engine_SdfgiTuning.Decide(low, none)).IsEqual(Engine_SdfgiTuning.Action.WriteTier);
		AssertThat(Engine_SdfgiTuning.Decide(low, low)).IsEqual(Engine_SdfgiTuning.Action.None);
		AssertThat(Engine_SdfgiTuning.Decide(high, low)).IsEqual(Engine_SdfgiTuning.Action.WriteTier);
		AssertThat(Engine_SdfgiTuning.Decide(none, high)).IsEqual(Engine_SdfgiTuning.Action.RestoreProject);
		AssertThat(Engine_SdfgiTuning.Decide(none, none)).IsEqual(Engine_SdfgiTuning.Action.None);
	}

	[TestCase]
	public void TheShaftPushConstantCarriesTheResolvedStepCountAtOffset44()
	{
		string source = File.ReadAllText(Path.Combine(RepoSourceHelper.RepoRoot,
			"Godot", "src", "Engine", "Lighting", "Engine_PostFxEffect.Layers.cs"));
		AssertThat(source).Contains("pushShaft.Slice(44, 4), ResolveShaftSteps(_shaftDiv, Engine_PostFxParams.ShaftQuality)");
	}
}
