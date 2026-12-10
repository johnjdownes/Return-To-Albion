namespace Refii.Tests.Core;

using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Core;
using Refii.Text;

/// <summary>
/// The start-up screen's progress, time left and Skip (9B-4 AAA-07) on a fake prebuild: a fake clock and
/// reports stand in for the material, texture and terrain sweeps. The estimate waits for enough to go on,
/// follows the measured rate, and resets per step; Skip is offered only for a background sweep and races
/// the sweep's finish so the blocking collection never runs after the player went into the game.
/// </summary>
[TestSuite]
public class WarmupProgressTests
{
	private sealed class FakeClock
	{
		public double Now;
	}

	private static (Engine_WarmupProgress Progress, FakeClock Clock) Make()
	{
		var clock = new FakeClock();
		return (new Engine_WarmupProgress(() => clock.Now), clock);
	}

	[TestCase]
	public void TheFractionFollowsTheReportsAndClampsToTheTotal()
	{
		(Engine_WarmupProgress progress, _) = Make();
		progress.Begin(Engine_WarmupProgress.Step.Materials, 1, 1);
		AssertThat(progress.Fraction).IsEqual(0.0);
		progress.Report(250, 1000);
		AssertThat(progress.Fraction).IsEqualApprox(0.25, 1e-12);
		progress.Report(5000, 1000);
		AssertThat(progress.Fraction).IsEqual(1.0);
		// A count that goes backwards (a late report from another worker) is ignored.
		progress.Report(10, 1000);
		AssertThat(progress.Fraction).IsEqual(1.0);
	}

	[TestCase]
	public void NoEstimateUntilTheStepHasRunLongEnoughAndDoneEnough()
	{
		(Engine_WarmupProgress progress, FakeClock clock) = Make();
		progress.Begin(Engine_WarmupProgress.Step.Materials, 1, 1);
		progress.Report(0, 1000);
		clock.Now = 1.0;
		progress.Report(100, 1000);
		AssertThat(progress.SecondsLeft.HasValue).IsFalse();

		clock.Now = 2.0;
		progress.Report(200, 1000);
		// 100 items a second measured over two samples: 800 items left is 8 s.
		AssertThat(progress.SecondsLeft!.Value).IsEqualApprox(8.0, 1e-9);
	}

	[TestCase]
	public void TheEstimateFollowsAChangedRateSmoothly()
	{
		(Engine_WarmupProgress progress, FakeClock clock) = Make();
		progress.Begin(Engine_WarmupProgress.Step.Textures, 2, 3);
		progress.Report(0, 10_000);
		for (int second = 1; second <= 10; ++second)
		{
			clock.Now = second;
			progress.Report(second * 100, 10_000);
		}

		AssertThat(progress.SecondsLeft!.Value).IsEqualApprox(90.0, 1e-6);

		// The sweep reaches harder items and slows to 50 a second: the estimate rises towards the
		// new rate without jumping all the way at once.
		int done = 1000;
		clock.Now = 11.0;
		done += 50;
		progress.Report(done, 10_000);
		double afterOne = progress.SecondsLeft!.Value;
		AssertThat(afterOne).IsGreater(90.0);
		AssertThat(afterOne).IsLess((10_000 - done) / 50.0);

		for (int second = 12; second <= 40; ++second)
		{
			clock.Now = second;
			done += 50;
			progress.Report(done, 10_000);
		}

		AssertThat(progress.SecondsLeft!.Value).IsEqualApprox((10_000 - done) / 50.0, 2.0);
	}

	[TestCase]
	public void ANewStepStartsItsCountsAndEstimateAfresh()
	{
		(Engine_WarmupProgress progress, FakeClock clock) = Make();
		progress.Begin(Engine_WarmupProgress.Step.Materials, 1, 3);
		for (int second = 0; second <= 5; ++second)
		{
			clock.Now = second;
			progress.Report(second * 100, 500);
		}

		AssertThat(progress.SecondsLeft!.Value).IsEqual(0.0);
		progress.Begin(Engine_WarmupProgress.Step.Terrain, 3, 3);
		AssertThat(progress.Fraction).IsEqual(0.0);
		AssertThat(progress.SecondsLeft.HasValue).IsFalse();
		(Engine_WarmupProgress.Step step, int index, int count, int done, int total) = progress.Snapshot();
		AssertThat(step).IsEqual(Engine_WarmupProgress.Step.Terrain);
		AssertThat(index).IsEqual(3);
		AssertThat(count).IsEqual(3);
		AssertThat(done).IsEqual(0);
		AssertThat(total).IsEqual(0);

		// A step index past the count is clamped, so the line never reads "4 of 3".
		progress.Begin(Engine_WarmupProgress.Step.Terrain, 4, 3);
		AssertThat(progress.Snapshot().Index).IsEqual(3);
	}

	[TestCase]
	public void TheShaderStepCannotBeSkipped()
	{
		(Engine_WarmupProgress progress, _) = Make();
		progress.Begin(Engine_WarmupProgress.Step.Shaders, 1, 1);
		AssertThat(progress.CanSkip).IsFalse();
		AssertThat(progress.TryRequestSkip()).IsFalse();
		AssertThat(progress.Skipped).IsFalse();
	}

	[TestCase]
	public void ASkippedSweepDoesNotFinishBehindTheScreen()
	{
		(Engine_WarmupProgress progress, _) = Make();
		progress.Begin(Engine_WarmupProgress.Step.Materials, 1, 1);
		AssertThat(progress.CanSkip).IsTrue();
		AssertThat(progress.TryRequestSkip()).IsTrue();
		AssertThat(progress.Skipped).IsTrue();
		AssertThat(progress.CanSkip).IsFalse();
		// The worker finishes later, during play: no blocking collection.
		AssertThat(progress.TryFinishBehindScreen()).IsFalse();
		AssertThat(progress.Sweep).IsEqual(Engine_WarmupProgress.SweepState.Skipped);
		// A second press changes nothing.
		AssertThat(progress.TryRequestSkip()).IsFalse();
	}

	[TestCase]
	public void ASkipAfterTheSweepFinishedIsIgnored()
	{
		(Engine_WarmupProgress progress, _) = Make();
		progress.Begin(Engine_WarmupProgress.Step.Materials, 1, 1);
		AssertThat(progress.TryFinishBehindScreen()).IsTrue();
		AssertThat(progress.CanSkip).IsFalse();
		AssertThat(progress.TryRequestSkip()).IsFalse();
		AssertThat(progress.Skipped).IsFalse();
	}

	[TestCase]
	public void SkipAndFinishRacingFromTwoThreadsHaveExactlyOneWinner()
	{
		for (int round = 0; round < 200; ++round)
		{
			(Engine_WarmupProgress progress, _) = Make();
			progress.Begin(Engine_WarmupProgress.Step.Materials, 1, 1);
			bool skipped = false;
			bool finished = false;
			Parallel.Invoke(
				() => skipped = progress.TryRequestSkip(),
				() => finished = progress.TryFinishBehindScreen());
			AssertThat(skipped ^ finished).IsTrue();
		}
	}

	[TestCase]
	public void TimeLeftReadsTheSameInEveryLanguage()
	{
		AssertThat(Engine_WarmupProgress.FormatDuration(0.2)).IsEqual("0:01");
		AssertThat(Engine_WarmupProgress.FormatDuration(59.1)).IsEqual("1:00");
		AssertThat(Engine_WarmupProgress.FormatDuration(185.0)).IsEqual("3:05");
		AssertThat(Engine_WarmupProgress.FormatDuration(3725.0)).IsEqual("1:02:05");
	}

	[TestCase]
	public void TheLineNamesTheStepCountsAndTimeLeftInEveryLanguage()
	{
		Engine_GameCulture.ResetForTests();
		try
		{
			(Engine_WarmupProgress progress, FakeClock clock) = Make();
			progress.Begin(Engine_WarmupProgress.Step.Textures, 2, 3);
			progress.Report(0, 2000);
			clock.Now = 3.0;
			progress.Report(300, 2000);
			string english = progress.StatusLine();
			AssertThat(english).IsEqual("Enhancing textures (step 2 of 3)   300 of 2,000   about 0:17 left");

			foreach (string culture in Engine_OwnWords.Cultures)
			{
				Engine_GameCulture.Set(culture);
				string line = progress.StatusLine();
				AssertThat(line).Contains("2,000");
				AssertThat(line).Contains("0:17");
				AssertThat(line.Contains("REFII_", System.StringComparison.Ordinal)).IsFalse();
				AssertThat(line.Contains('{')).IsFalse();
			}

			// One step alone and no size yet: just its name.
			progress.Begin(Engine_WarmupProgress.Step.Materials, 1, 1);
			Engine_GameCulture.Set("de-de");
			AssertThat(progress.StatusLine()).IsEqual("Materialien werden vorbereitet");
		}
		finally
		{
			Engine_GameCulture.ResetForTests();
		}
	}

	[TestCase]
	public void EveryWarmupKeyHasEveryLanguage()
	{
		string[] keys =
		{
			"REFII_WARMUP_SHADERS", "REFII_WARMUP_MATERIALS", "REFII_WARMUP_TEXTURES", "REFII_WARMUP_TERRAIN",
			"REFII_WARMUP_PREPARING", "REFII_WARMUP_STEP", "REFII_WARMUP_COUNT", "REFII_WARMUP_TIME_LEFT",
			"REFII_WARMUP_SKIP", "REFII_WARMUP_SKIP_DESC",
		};
		foreach (string key in keys)
		{
			AssertThat(Engine_OwnWords.Shared.Has(key)).IsTrue();
			foreach (string culture in Engine_OwnWords.Cultures)
			{
				AssertThat(string.IsNullOrWhiteSpace(Engine_OwnWords.Shared.Get(key, culture))).IsFalse();
			}
		}
	}

	[TestCase]
	public void TheSweepThrottleIsFreeWhenOffAndOneAtATimeWhenOn()
	{
		bool was = Refii.Textures.Engine_TexPrebuild.Background;
		try
		{
			Refii.Textures.Engine_TexPrebuild.Background = false;
			using (Refii.Textures.Engine_TexPrebuild.Slot free = Refii.Textures.Engine_TexPrebuild.TakeSlot())
			{
				AssertThat(free.Held).IsFalse();
			}

			Refii.Textures.Engine_TexPrebuild.Background = true;
			int inside = 0;
			int most = 0;
			object gate = new();
			Parallel.For(0, 64, new ParallelOptions { MaxDegreeOfParallelism = 4 }, _ =>
			{
				using Refii.Textures.Engine_TexPrebuild.Slot slot = Refii.Textures.Engine_TexPrebuild.TakeSlot();
				lock (gate)
				{
					most = System.Math.Max(most, ++inside);
				}

				System.Threading.Thread.SpinWait(2000);
				lock (gate)
				{
					--inside;
				}
			});
			AssertThat(most).IsEqual(1);
		}
		finally
		{
			Refii.Textures.Engine_TexPrebuild.Background = was;
		}
	}

	[TestCase, RequireGodotRuntime]
	public async Task TheScreenShowsTheBarAndSkipAndSkipRunsOnce()
	{
		var tree = (SceneTree)Godot.Engine.GetMainLoop();
		Refii.Models.Engine_ShaderWarmup.BeginStartupScreen(tree.Root, "test");
		try
		{
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			Node? screen = tree.Root.GetNodeOrNull("StartupScreen");
			AssertThat(screen is not null).IsTrue();
			var bar = (Control)screen!.FindChild("WarmupProgress", true, false);
			var skip = (Button)screen.FindChild("WarmupSkip", true, false);
			AssertThat(bar.Visible).IsFalse();
			AssertThat(skip.Visible).IsFalse();

			Refii.Models.Engine_ShaderWarmup.SetProgress(0.5);
			AssertThat(bar.Visible).IsTrue();
			Refii.Models.Engine_ShaderWarmup.SetProgress(-1.0);
			AssertThat(bar.Visible).IsFalse();

			int pressed = 0;
			Refii.Models.Engine_ShaderWarmup.OfferSkip("Skip", "note", () => ++pressed);
			AssertThat(skip.Visible).IsTrue();
			AssertThat(skip.Text).IsEqual("Skip");
			skip.EmitSignal(BaseButton.SignalName.Pressed);
			skip.EmitSignal(BaseButton.SignalName.Pressed);
			AssertThat(pressed).IsEqual(1);
			AssertThat(skip.Visible).IsFalse();

			// Withdrawn: shown no more, and a press does nothing.
			Refii.Models.Engine_ShaderWarmup.OfferSkip("Skip", "note", () => ++pressed);
			Refii.Models.Engine_ShaderWarmup.OfferSkip(string.Empty, string.Empty, null);
			AssertThat(skip.Visible).IsFalse();
			skip.EmitSignal(BaseButton.SignalName.Pressed);
			AssertThat(pressed).IsEqual(1);
		}
		finally
		{
			Refii.Models.Engine_ShaderWarmup.ReleaseScreen();
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
		}
	}
}
