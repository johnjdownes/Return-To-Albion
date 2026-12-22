namespace Refii.Tests.Core;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Core;
using Refii.Game;
using Refii.Launcher.Core;
using Refii.Ui;

/// <summary>
/// Dynamic resolution (9B-4 AAA-29): the controller against a fake frame-time feed moves the scale in 5%
/// steps, at most once every two seconds, with a gap between dropping and rising; it prefers the GPU's time,
/// keeps to its range, and resolves its target; the settings, the window, the VRAM estimate and the
/// Graphics page all carry it.
/// </summary>
[TestSuite]
public class DynamicResolutionTests
{
	private const double Frame = 1.0 / 60.0;

	/// <summary>Feeds <paramref name="seconds"/> of frames costing <paramref name="cost"/> at the scale (cost(percent) in ms).</summary>
	private static List<(double At, int Percent)> Run(Engine_DynamicResolution drs, ref double now, double seconds, Func<int, double> cost, bool gpu = true)
	{
		var changes = new List<(double, int)>();
		double end = now + seconds;
		while (now < end)
		{
			now += Frame;
			double ms = cost(drs.Percent);
			if (gpu ? drs.Feed(now, 1000.0 * Frame, ms) : drs.Feed(now, ms, double.NaN))
			{
				changes.Add((now, drs.Percent));
			}
		}

		return changes;
	}

	/// <summary>A GPU whose cost grows with the pixel count: <paramref name="fullMs"/> at 100%.</summary>
	private static Func<int, double> Pixels(double fullMs) => percent => fullMs * (percent / 100.0) * (percent / 100.0);

	[TestCase]
	public void AnOverloadedGpuStepsDownFivePercentAtATimeNoFasterThanEveryTwoSeconds()
	{
		var drs = new Engine_DynamicResolution(60, 50, 100);
		double now = 0;
		List<(double At, int Percent)> changes = Run(drs, ref now, 30, Pixels(24.0));

		AssertThat(changes.Count >= 3).IsTrue();
		int previous = 100;
		double last = 0;
		foreach ((double at, int percent) in changes)
		{
			AssertThat(previous - percent).IsEqual(Engine_DynamicResolution.StepPercent);
			AssertThat(at - last >= Engine_DynamicResolution.MinSecondsBetweenChanges - 1e-9).IsTrue();
			previous = percent;
			last = at;
		}

		// 24 ms at 100% fits 16.7 ms * 0.95 below about 81%: it settles there and stays.
		AssertThat(drs.Percent).IsEqual(80);
		AssertThat(Run(drs, ref now, 20, Pixels(24.0))).IsEmpty();
	}

	[TestCase]
	public void ItRisesBackWhenTheLoadLiftsAndHoldsInTheGap()
	{
		var drs = new Engine_DynamicResolution(60, 50, 100);
		double now = 0;
		Run(drs, ref now, 30, Pixels(24.0));
		AssertThat(drs.Percent < 100).IsTrue();

		// The load lifts: back up, a step at a time, to the top.
		List<(double At, int Percent)> rising = Run(drs, ref now, 30, Pixels(8.0));
		AssertThat(rising.All(change => change.Percent % 5 == 0)).IsTrue();
		AssertThat(drs.Percent).IsEqual(100);

		// HYSTERESIS: a cost between the two thresholds (over 80% of the budget at the next step, under 95% now)
		// moves nothing either way.
		var held = new Engine_DynamicResolution(60, 50, 100);
		double t = 0;
		Run(held, ref t, 30, Pixels(24.0));
		int settled = held.Percent;
		double budget = held.BudgetMs;
		double here = budget * 0.88;
		AssertThat(Run(held, ref t, 20, _ => here)).IsEmpty();
		AssertThat(held.Percent).IsEqual(settled);
	}

	[TestCase]
	public void TheDecisionDropsAboveNinetyFiveAndRisesOnlyBelowEightyAtTheNextStep()
	{
		var drs = new Engine_DynamicResolution(50, 50, 100); // a 20 ms budget
		AssertThat(drs.BudgetMs).IsEqualApprox(20.0, 1e-9);
		AssertThat(drs.Decide(19.1)).IsEqual(95);
		AssertThat(drs.Decide(18.9)).IsEqual(100);

		double now = 0;
		Run(drs, ref now, 2.5, _ => 19.5);
		AssertThat(drs.Percent).IsEqual(95);
		// At 95% the next step costs (100/95)^2 more: rises below 16 / 1.108 = 14.44 ms.
		AssertThat(drs.Decide(14.3)).IsEqual(100);
		AssertThat(drs.Decide(14.6)).IsEqual(95);
	}

	[TestCase]
	public void ItKeepsToItsRangeAndStartsAtTheTop()
	{
		var drs = new Engine_DynamicResolution(60, 70, 85);
		AssertThat(drs.Percent).IsEqual(85);
		double now = 0;
		Run(drs, ref now, 60, _ => 100.0);
		AssertThat(drs.Percent).IsEqual(70);
		Run(drs, ref now, 60, _ => 1.0);
		AssertThat(drs.Percent).IsEqual(85);

		AssertThat(Engine_DynamicResolution.ClampRange(90, 80)).IsEqual((80, 80));
		AssertThat(Engine_DynamicResolution.ClampRange(10, 300)).IsEqual((50, 100));
		AssertThat(Engine_DynamicResolution.ClampRange(70, 20)).IsEqual((70, 70));
		var pinned = new Engine_DynamicResolution(60, 90, 80);
		AssertThat(pinned.MinPercent).IsEqual(80);
		AssertThat(pinned.Decide(1000)).IsEqual(80);
	}

	[TestCase]
	public void TheGpuTimeIsPreferredSoACappedFrameStillShowsRoomToRise()
	{
		// Under vsync every frame lasts the budget, whatever the GPU did.
		var capped = new Engine_DynamicResolution(60, 50, 100);
		double now = 0;
		Run(capped, ref now, 30, Pixels(24.0));
		int low = capped.Percent;
		for (int i = 0; i < 600; ++i)
		{
			now += Frame;
			capped.Feed(now, 1000.0 * Frame, 4.0);
		}

		AssertThat(capped.Percent > low).IsTrue();

		// Without a GPU time the frame time stands in.
		var frameOnly = new Engine_DynamicResolution(60, 50, 100);
		double t = 0;
		Run(frameOnly, ref t, 10, Pixels(24.0), gpu: false);
		AssertThat(frameOnly.Percent < 100).IsTrue();

		// Nothing usable changes nothing.
		AssertThat(frameOnly.Feed(t + 10, double.NaN, double.NaN)).IsFalse();
		AssertThat(frameOnly.Feed(t + 10, 0, 0)).IsFalse();
	}

	[TestCase]
	public void HoldLeavesOutTheFramesThatFollowAndKeepsTheScale()
	{
		var drs = new Engine_DynamicResolution(60, 50, 100);
		double now = 0;
		Run(drs, ref now, 30, Pixels(24.0));
		int scale = drs.Percent;

		// A load: a second of 200 ms hitches straight after Hold is no reason to drop at once.
		drs.Hold(now);
		AssertThat(drs.Percent).IsEqual(scale);
		bool changedEarly = false;
		for (int i = 0; i < 10; ++i)
		{
			now += 0.02;
			changedEarly |= drs.Feed(now, 20, 200);
		}

		AssertThat(changedEarly).IsFalse();
	}

	/// <summary>One frame of <paramref name="ms"/> of GPU time, one display frame later; true when the scale moved.</summary>
	private static bool Step(Engine_DynamicResolution drs, ref double now, double ms)
	{
		now += Frame;
		return drs.Feed(now, 1000.0 * Frame, ms);
	}

	[TestCase]
	public void TheStallAfterAStepDoesNotAskForAnother()
	{
		var drs = new Engine_DynamicResolution(60, 50, 100);
		double now = 0;
		while (!Step(drs, ref now, 20.0))
		{
		}

		AssertThat(drs.Percent).IsEqual(95);
		foreach (double stall in new[] { 70.0, 180.0, 150.0 })
		{
			now += stall / 1000.0;
			AssertThat(drs.Feed(now, stall, stall)).IsFalse();
		}

		AssertThat(Run(drs, ref now, 30, _ => drs.BudgetMs * 0.80)).IsEmpty();
		AssertThat(drs.Percent).IsEqual(95);
	}

	[TestCase]
	public void SettlingLeavesOutTenFramesHoweverLongTheyTake()
	{
		var drs = new Engine_DynamicResolution(60, 50, 100);
		drs.Hold(0);
		double now = 0;
		// Ten over-budget frames a second apart are all settling: the on-budget ones after them decide.
		for (int i = 0; i < Engine_DynamicResolution.SettleFrames; ++i)
		{
			now += 1.0;
			AssertThat(drs.Feed(now, 40.0, 40.0)).IsFalse();
		}

		AssertThat(Run(drs, ref now, 10, _ => 14.0)).IsEmpty();
	}

	[TestCase]
	public void ASingleHitchIsNotLoadButALongRunIs()
	{
		var drs = new Engine_DynamicResolution(60, 50, 100);
		double now = 0;
		Run(drs, ref now, 1, _ => 15.0);
		AssertThat(Step(drs, ref now, 200.0)).IsFalse();
		AssertThat(drs.Hitches).IsEqual(1);
		AssertThat(Run(drs, ref now, 10, _ => 15.0)).IsEmpty();
		AssertThat(drs.Percent).IsEqual(100);

		// A GPU that really is over three budgets every frame still steps down.
		Run(drs, ref now, 10, _ => 80.0);
		AssertThat(drs.Percent < 100).IsTrue();
	}

	[TestCase]
	public void HeavyFramesThatKeepComingBetweenGoodOnesCount()
	{
		var drs = new Engine_DynamicResolution(60, 50, 100);
		double now = 0;
		int frame = 0;
		Run(drs, ref now, 20, _ => (++frame & 1) == 0 ? 60.0 : 14.0);
		AssertThat(drs.Percent < 100).IsTrue();
	}

	[TestCase]
	public void AnOscillatingLoadIsHeldOffForLongerEachTime()
	{
		var drs = new Engine_DynamicResolution(60, 50, 100);
		double now = 0;
		Func<int, double> cost = percent => percent >= 100 ? 20.0 : 8.0;
		List<(double At, int Percent)> first = Run(drs, ref now, 11, cost);
		AssertThat(first.Count).IsEqual(1);
		AssertThat(first[0].Percent).IsEqual(95);
		AssertThat(drs.RiseHoldSeconds).IsEqual(Engine_DynamicResolution.RiseHoldStart);

		// The rise comes once the hold is over, the drop follows it, and the hold doubles.
		List<(double At, int Percent)> next = Run(drs, ref now, 8, cost);
		AssertThat(next.Select(change => change.Percent)).ContainsExactly(100, 95);
		AssertThat(next[0].At - first[0].At >= Engine_DynamicResolution.RiseHoldStart).IsTrue();
		AssertThat(drs.RiseHoldSeconds).IsEqual(2 * Engine_DynamicResolution.RiseHoldStart);
		AssertThat(Run(drs, ref now, 15, cost)).IsEmpty();

		// It never passes the cap, and a quiet minute puts it back.
		Run(drs, ref now, 900, cost);
		AssertThat(drs.RiseHoldSeconds <= Engine_DynamicResolution.RiseHoldMax).IsTrue();
		Run(drs, ref now, Engine_DynamicResolution.RiseHoldMax + Engine_DynamicResolution.QuietSeconds + 5, _ => 14.0);
		AssertThat(drs.RiseHoldSeconds).IsEqual(Engine_DynamicResolution.RiseHoldStart);
	}

	[TestCase]
	public void WhileItIsOnTheWorldsMsaaIsOff()
	{
		var values = new Dictionary<string, string> { ["msaa"] = "8", [Engine_DynamicResolution.EnabledKey] = "true" };
		GameWindowSettings on = GameWindowSettings.FromValues(values, "test.toml");
		var size = new Godot.Vector2I(1920, 1080);
		AssertThat(on.ResolveRoot3DQuality(size, activeWorld: true, isMobileRenderer: false).MsaaMode).IsEqual(Godot.Viewport.Msaa.Disabled);
		AssertThat(on.MsaaInWorld(isMobileRenderer: false)).IsEqual(Godot.Viewport.Msaa.Disabled);
		AssertThat(on.ResolveRoot3DQuality(size, activeWorld: true, isMobileRenderer: true).MsaaMode).IsEqual(Godot.Viewport.Msaa.Msaa8X);

		values[Engine_DynamicResolution.EnabledKey] = "false";
		GameWindowSettings off = GameWindowSettings.FromValues(values, "test.toml");
		AssertThat(off.ResolveRoot3DQuality(size, activeWorld: true, isMobileRenderer: false).MsaaMode).IsEqual(Godot.Viewport.Msaa.Msaa8X);
	}

	[TestCase]
	public void TheVramEstimateDropsMsaaWhileItIsOn()
	{
		var values = new Dictionary<string, string> { ["msaa"] = "8", [Engine_DynamicResolution.EnabledKey] = "true" };
		long eight = VramEstimate.Estimate(values, 2560, 1440).Total;
		values["msaa"] = "0";
		AssertThat(VramEstimate.Estimate(values, 2560, 1440).Total).IsEqual(eight);
	}

	[TestCase]
	public void TheTargetIsTheSettingElseTheFrameLimitElseTheDisplay()
	{
		AssertThat(Engine_DynamicResolution.ResolveTargetFps(90, 144, 165)).IsEqual(90);
		AssertThat(Engine_DynamicResolution.ResolveTargetFps(0, 144, 165)).IsEqual(144);
		AssertThat(Engine_DynamicResolution.ResolveTargetFps(0, 0, 165.0)).IsEqual(165);
		AssertThat(Engine_DynamicResolution.ResolveTargetFps(0, 0, 59.94)).IsEqual(60);
		AssertThat(Engine_DynamicResolution.ResolveTargetFps(0, 0, -1)).IsEqual(60);
		AssertThat(Engine_DynamicResolution.ResolveTargetFps(0, 0, double.NaN)).IsEqual(60);
		AssertThat(Engine_DynamicResolution.ResolveTargetFps(10, 0, 0)).IsEqual(30);
		AssertThat(Engine_DynamicResolution.ResolveTargetFps(0, 1000, 0)).IsEqual(240);
	}

	[TestCase]
	public void TheFourSettingsAreDefinedAndPresented()
	{
		string[] keys =
		{
			Engine_DynamicResolution.EnabledKey, Engine_DynamicResolution.TargetKey,
			Engine_DynamicResolution.MinKey, Engine_DynamicResolution.MaxKey,
		};
		foreach (string key in keys)
		{
			RuntimeCVarDefinition? definition = RuntimeCVarSet.All.FirstOrDefault(d => d.Name == key);
			AssertThat(definition).OverrideFailureMessage($"{key} is not defined").IsNotNull();
			AssertThat(definition!.ApplyTiming).IsEqual(SettingApplyTiming.Live);
			AssertThat(definition.Capabilities).IsEqual(SettingCapabilities.ForwardPlus);
			AssertThat(SettingMetadata.HasExplicit(key)).OverrideFailureMessage($"{key} has no presentation").IsTrue();
			AssertThat(SettingMetadata.CostOf(key).HasValue).OverrideFailureMessage($"{key} has no cost").IsTrue();
			AssertThat(GameWindow.RelevantWindowConfigKeys.Contains(key)).OverrideFailureMessage($"{key} does not reach the window").IsTrue();
		}

		AssertThat(SettingMetadata.Classify(RuntimeCVarSet.All.First(d => d.Name == Engine_DynamicResolution.EnabledKey)).Tier)
			.IsEqual(SettingTier.Essential);
		AssertThat(RuntimeCVarSet.All.First(d => d.Name == Engine_DynamicResolution.EnabledKey).DefaultValue).IsEqual("false");

		// The range settings show only while it is on.
		RuntimeCVarDefinition min = RuntimeCVarSet.All.First(d => d.Name == Engine_DynamicResolution.MinKey);
		AssertThat(SettingMetadata.IsContextuallyVisible(min, new Dictionary<string, string>())).IsFalse();
		AssertThat(SettingMetadata.IsContextuallyVisible(min, new Dictionary<string, string> { [Engine_DynamicResolution.EnabledKey] = "true" })).IsTrue();
	}

	[TestCase]
	public void TheWindowUsesTheChosenScaleInPlaceOfTheRenderScaleWhileItIsOn()
	{
		var values = new Dictionary<string, string>
		{
			["display_resolution"] = "1920x1080",
			["render_scale_percent"] = "60",
			[Engine_DynamicResolution.EnabledKey] = "true",
			[Engine_DynamicResolution.TargetKey] = "75",
			[Engine_DynamicResolution.MinKey] = "55",
			[Engine_DynamicResolution.MaxKey] = "90",
		};
		GameWindowSettings settings = GameWindowSettings.FromValues(values, "test.toml");
		AssertThat(settings.DrsEnabled).IsTrue();
		AssertThat(settings.DrsTargetFps).IsEqual(75);
		AssertThat(settings.DrsMinScale).IsEqual(55);
		AssertThat(settings.DrsMaxScale).IsEqual(90);
		AssertThat(settings.DynamicScalePercent).IsEqual(0);

		var size = new Godot.Vector2I(1920, 1080);
		AssertThat(settings.ComputeViewport3DParameters(size).Scaling3D).IsEqualApprox(0.6f, 1e-5f);
		GameWindowSettings dynamic = settings with { DynamicScalePercent = 85 };
		AssertThat(dynamic.ComputeViewport3DParameters(size).Scaling3D).IsEqualApprox(0.85f, 1e-5f);
		AssertThat(dynamic.ResolveRoot3DQuality(size, activeWorld: true, isMobileRenderer: false).ScalingScale).IsEqualApprox(0.85f, 1e-5f);
		// The Mobile renderer keeps the player's scale; no world keeps full scale.
		AssertThat(dynamic.ResolveRoot3DQuality(size, activeWorld: true, isMobileRenderer: true).ScalingScale).IsEqualApprox(0.6f, 1e-5f);
		AssertThat(dynamic.ResolveRoot3DQuality(size, activeWorld: false, isMobileRenderer: false).ScalingScale).IsEqual(1.0f);

		// Off by default.
		GameWindowSettings plain = GameWindowSettings.FromValues(new Dictionary<string, string> { ["display_resolution"] = "1920x1080" }, "test.toml");
		AssertThat(plain.DrsEnabled).IsFalse();
		AssertThat(plain.DrsMinScale).IsEqual(Engine_DynamicResolution.DefaultMinScale);
		AssertThat(plain.DrsMaxScale).IsEqual(Engine_DynamicResolution.DefaultMaxScale);
	}

	[TestCase]
	public void TheWindowFeedsTheControllerEveryFrameWithTheGpuTime()
	{
		string source = File.ReadAllText(Path.Combine(RepoSourceHelper.RepoRoot, "Godot", "src", "game", "GameWindow.cs"));
		AssertThat(source).Contains("StepDynamicResolution(delta);");
		AssertThat(source).Contains("Engine_RenderStats.Of(view)");
		AssertThat(source).Contains("_windowSettings = PrepareDynamicResolution(GameWindowSettings.Load());");
	}

	[TestCase]
	public void TheVramEstimateUsesTheTopOfTheRangeWhileItIsOn()
	{
		var values = new Dictionary<string, string> { ["render_scale_percent"] = "50" };
		long half = VramEstimate.Estimate(values, 2560, 1440).Total;
		values[Engine_DynamicResolution.EnabledKey] = "true";
		long dynamicFull = VramEstimate.Estimate(values, 2560, 1440).Total;
		AssertThat(dynamicFull > half).IsTrue();
		values[Engine_DynamicResolution.MaxKey] = "80";
		long dynamic80 = VramEstimate.Estimate(values, 2560, 1440).Total;
		AssertThat(dynamic80 < dynamicFull && dynamic80 > half).IsTrue();
		values[Engine_DynamicResolution.MinKey] = "50";
		AssertThat(VramEstimate.Estimate(values, 2560, 1440).Total).IsEqual(dynamic80);
	}

	[TestCase]
	public void TheGraphicsPageShowsTheFourRowsInEveryCulture()
	{
		string[] keys =
		{
			Engine_DynamicResolution.EnabledKey, Engine_DynamicResolution.TargetKey,
			Engine_DynamicResolution.MinKey, Engine_DynamicResolution.MaxKey,
		};
		List<string> rows = Engine_UiGraphicsOptions.PageRows().Select(row => row.Key).ToList();
		int at = rows.IndexOf("render_scale_percent");
		for (int i = 0; i < keys.Length; ++i)
		{
			AssertThat(rows[at + 1 + i]).IsEqual(keys[i]);
		}

		foreach (string key in keys)
		{
			string token = "REFII_SET_" + Engine_UiSettingsPage.Token(key);
			foreach (string word in new[] { token, token + "_DESC" })
			{
				AssertThat(Refii.Text.Engine_OwnWords.Cultures.All(culture => Refii.Text.Engine_OwnWords.Find(word, culture) is { Length: > 0 }))
					.OverrideFailureMessage($"{word} is missing in a culture")
					.IsTrue();
			}
		}

		RuntimeCVarDefinition target = RuntimeCVarSet.All.First(d => d.Name == Engine_DynamicResolution.TargetKey);
		List<Engine_UiSettingsPage.Choice> choices = Engine_UiSettingsPage.DefaultChoices(
			Engine_UiGraphicsOptions.PageRows().First(row => row.Key == Engine_DynamicResolution.TargetKey), target);
		AssertThat(choices[0].Value).IsEqual("0");
		AssertThat(choices[0].Caption).IsEqual(Refii.Text.Engine_OwnWords.Find("REFII_SET_VALUE_AUTO")!);
		AssertThat(choices.Any(choice => choice.Value == "60" && choice.Caption == "60")).IsTrue();

		RuntimeCVarDefinition max = RuntimeCVarSet.All.First(d => d.Name == Engine_DynamicResolution.MaxKey);
		List<Engine_UiSettingsPage.Choice> maxChoices = Engine_UiSettingsPage.DefaultChoices(
			Engine_UiGraphicsOptions.PageRows().First(row => row.Key == Engine_DynamicResolution.MaxKey), max);
		AssertThat(maxChoices.Select(choice => choice.Value)).ContainsExactly("70", "75", "80", "85", "90", "95", "100");
	}

	/// <summary>One frame that lasts and costs <paramref name="ms"/>.</summary>
	private static bool Slow(Engine_DynamicResolution drs, ref double now, double ms)
	{
		now += ms / 1000.0;
		return drs.Feed(now, ms, ms);
	}

	[TestCase]
	public void HitchesWhileSettlingAreNoPartOfARun()
	{
		var drs = new Engine_DynamicResolution(60, 50, 100);
		drs.Hold(0);
		double now = 0;
		for (int i = 0; i < Engine_DynamicResolution.SettleFrames; ++i)
		{
			Slow(drs, ref now, 200.0);
		}

		// The first hitch after settling is one, however many the settling had.
		Slow(drs, ref now, 200.0);
		AssertThat(drs.Hitches).IsEqual(1);
	}

	[TestCase]
	public void AScaleChangeEndsTheRunOfHitches()
	{
		var drs = new Engine_DynamicResolution(60, 50, 100);
		double now = 0;
		while (!Slow(drs, ref now, 100.0))
		{
		}

		int before = drs.Hitches;
		for (int i = 0; i < Engine_DynamicResolution.SettleFrames; ++i)
		{
			Slow(drs, ref now, 100.0);
		}

		Slow(drs, ref now, 100.0);
		AssertThat(drs.Hitches).IsEqual(before + 1);
	}

	[TestCase]
	public void AGpuSoSlowThatMostFramesAreHitchesStillDrops()
	{
		var drs = new Engine_DynamicResolution(60, 50, 100);
		double now = 0;
		int frame = 0;
		while (now < 4.0)
		{
			Slow(drs, ref now, ++frame % 6 == 0 ? 40.0 : 100.0);
		}

		AssertThat(drs.Percent < 100).IsTrue();
	}
}
