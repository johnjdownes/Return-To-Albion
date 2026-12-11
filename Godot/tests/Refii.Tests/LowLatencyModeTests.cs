using System.Collections.Generic;
using GdUnit4;
using Refii.Core;
using static GdUnit4.Assertions;

namespace Refii.Tests;

/// <summary>
/// `low_latency_mode` (<see cref="Engine_LowLatency"/>): the shared playhead's margin cap per mode,
/// the `draw_latency_ticks` override, Ultra's main-thread renderer, and the cap holding the drawn
/// world closer to the simulation when ticks arrive late.
/// </summary>
[TestSuite]
public class LowLatencyModeTests
{
	[TestCase]
	public void EachModeCapsTheMargin()
	{
		AssertThat(Engine_LowLatency.MarginCapTicks("standard", 0.0)).IsEqual(Engine_PairPlayhead.MaxMarginTicks);
		AssertThat(Engine_LowLatency.MarginCapTicks("low", 0.0)).IsEqual(0.20);
		AssertThat(Engine_LowLatency.MarginCapTicks("ultra", 0.0)).IsEqual(0.10);
		AssertThat(Engine_LowLatency.MarginCapTicks(" ULTRA ", 0.0)).IsEqual(0.10);
		AssertThat(Engine_LowLatency.MarginCapTicks("bogus", 0.0)).IsEqual(Engine_PairPlayhead.MaxMarginTicks);
		AssertThat(Engine_LowLatency.MarginCapTicks(null, 0.0)).IsEqual(Engine_PairPlayhead.MaxMarginTicks);
	}

	[TestCase]
	public void DrawLatencyTicksOverridesTheModeUpToTheMaximum()
	{
		AssertThat(Engine_LowLatency.MarginCapTicks("ultra", 0.25)).IsEqual(0.25);
		AssertThat(Engine_LowLatency.MarginCapTicks("standard", 0.05)).IsEqual(0.05);
		AssertThat(Engine_LowLatency.MarginCapTicks("low", 2.0)).IsEqual(Engine_PairPlayhead.MaxMarginTicks);
		AssertThat(Engine_LowLatency.MarginCapTicks("low", double.NaN)).IsEqual(0.20);
	}

	[TestCase]
	public void UltraDrawsOnTheMainThread()
	{
		AssertThat(Engine_LowLatency.SeparateRenderThread(new Dictionary<string, string>())).IsTrue();
		AssertThat(Engine_LowLatency.SeparateRenderThread(new Dictionary<string, string> { ["low_latency_mode"] = "low" })).IsTrue();
		AssertThat(Engine_LowLatency.SeparateRenderThread(new Dictionary<string, string> { ["low_latency_mode"] = "ultra" })).IsFalse();
		AssertThat(Engine_LowLatency.SeparateRenderThread(new Dictionary<string, string>
		{
			["low_latency_mode"] = "standard",
			["render_thread"] = "false",
		})).IsFalse();
	}

	[TestCase]
	public void TheCapIsClamped()
	{
		var playhead = new Engine_PairPlayhead(66_666.667);
		AssertThat(playhead.MarginCapTicks).IsEqual(Engine_PairPlayhead.MaxMarginTicks);
		playhead.MarginCapTicks = 3.0;
		AssertThat(playhead.MarginCapTicks).IsEqual(Engine_PairPlayhead.MaxMarginTicks);
		playhead.MarginCapTicks = -1.0;
		AssertThat(playhead.MarginCapTicks).IsEqual(0.0);
		playhead.MarginCapTicks = double.NaN;
		AssertThat(playhead.MarginCapTicks).IsEqual(Engine_PairPlayhead.MaxMarginTicks);
	}

	/// <summary>
	/// 15 Hz ticks arriving up to 0.6 of a tick late, drawn at 120 Hz for 20 seconds; the
	/// largest margin the playhead took.
	/// </summary>
	private static double MarginUnderLateTicks(double capTicks)
	{
		const double tickUsec = 1_000_000.0 / 15.0;
		const double frameUsec = 1_000_000.0 / 120.0;
		var playhead = new Engine_PairPlayhead(tickUsec, carry: true) { MarginCapTicks = capTicks };
		double now = 1_000_000.0;
		double nextTick = now;
		int tick = 0;
		uint seed = 12345u;
		double worst = 0.0;
		for (int frame = 0; frame < 120 * 20; ++frame)
		{
			playhead.BeginFrame(now);
			if (now >= nextTick)
			{
				playhead.Swap(now);
				++tick;
				seed = (seed * 1664525u) + 1013904223u;
				double late = (seed >> 8) / (double)(1u << 24) * (tickUsec * 0.6);
				nextTick = 1_000_000.0 + (tick * tickUsec) + late;
			}

			_ = playhead.DrawAlpha(now);
			worst = System.Math.Max(worst, playhead.MarginTicks);
			now += frameUsec;
		}

		return worst;
	}

	[TestCase]
	public void UnderLateTicksTheMarginStaysWithinTheCap()
	{
		double standard = MarginUnderLateTicks(Engine_LowLatency.MarginCapTicks("standard", 0.0));
		double low = MarginUnderLateTicks(Engine_LowLatency.MarginCapTicks("low", 0.0));
		double ultra = MarginUnderLateTicks(Engine_LowLatency.MarginCapTicks("ultra", 0.0));

		AssertThat(standard).IsGreater(0.20);
		AssertThat(low).IsLessEqual(0.20 + 1e-9);
		AssertThat(low).IsGreater(0.15);
		AssertThat(ultra).IsLessEqual(0.10 + 1e-9);
	}

	/// <summary>
	/// Step 6C: a phone offers no Ultra, on the launcher's list as on the in-game row, and a saved
	/// Ultra there reads as Low. A platform rule, not a title's.
	/// </summary>
	[TestCase]
	public void APhoneOffersNoUltraAndReadsASavedOneAsLow()
	{
		AssertThat(Refii.Launcher.Core.RuntimeCVarSet.TryGet(Engine_LowLatency.Key, out var definition)).IsTrue();
		var desktop = Refii.Launcher.Core.RuntimeSettingsModel.LowLatencyOptions(definition!, mobileOs: false);
		var phone = Refii.Launcher.Core.RuntimeSettingsModel.LowLatencyOptions(definition!, mobileOs: true);
		AssertThat(desktop.ConvertAll(option => option.Value).ToArray()).IsEqual(new[] { "standard", "low", "ultra" });
		AssertThat(phone.ConvertAll(option => option.Value).ToArray()).IsEqual(new[] { "standard", "low" });
		AssertThat(phone[1].Label).IsEqual("Low");

		AssertThat(Engine_LowLatency.Normalize("ultra", mobileOs: true)).IsEqual(Engine_LowLatency.Low);
		AssertThat(Engine_LowLatency.Normalize("ultra", mobileOs: false)).IsEqual(Engine_LowLatency.Ultra);
		AssertThat(Engine_LowLatency.Normalize("standard", mobileOs: true)).IsEqual(Engine_LowLatency.Standard);
		AssertThat(Engine_LowLatency.MarginCapTicks(Engine_LowLatency.Normalize("ultra", mobileOs: true), 0.0)).IsEqual(0.20);

		// No title switch in the rule: the source reads the platform, never the title.
		string source = System.IO.File.ReadAllText(System.IO.Path.Combine(
			RepoSourceHelper.RepoRoot, "Godot", "src", "Engine", "core", "Engine_LowLatency.cs"));
		AssertThat(source).NotContains("Engine_Title");
	}
}
