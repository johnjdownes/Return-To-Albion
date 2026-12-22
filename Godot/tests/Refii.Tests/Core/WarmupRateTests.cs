namespace Refii.Tests.Core;

using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Core;

/// <summary>
/// The start-up screen's time left when the rate changes (B-11), on a fake clock. Kept apart from
/// <see cref="WarmupProgressTests"/>, whose screen case needs the Godot runtime, so these run without it.
/// </summary>
[TestSuite]
public class WarmupRateTests
{
	private sealed class FakeClock
	{
		public double Now;
	}

	private static (Engine_WarmupProgress Progress, FakeClock Clock) Make()
	{
		var clock = new FakeClock();
		var progress = new Engine_WarmupProgress(() => clock.Now);
		progress.Begin(Engine_WarmupProgress.Step.Materials, 1, 1);
		return (progress, clock);
	}

	[TestCase]
	public void ARunOfCheapItemsAtTheStartLeavesTheEstimateOnceTheWindowHasPassed()
	{
		(Engine_WarmupProgress progress, FakeClock clock) = Make();
		int done = 0;
		progress.Report(done, 5000);
		for (int second = 1; second <= 70; ++second)
		{
			clock.Now = second;
			done += second <= 10 ? 100 : 10;
			progress.Report(done, 5000);
		}

		double expected = (5000 - done) / 10.0;
		AssertThat(progress.SecondsLeft!.Value).IsEqualApprox(expected, expected * 0.15);
	}

	[TestCase]
	public void AShortBurstOfCheapItemsDoesNotPromiseItsOwnRate()
	{
		(Engine_WarmupProgress progress, FakeClock clock) = Make();
		int done = 0;
		progress.Report(done, 6000);
		for (int second = 1; second <= 63; ++second)
		{
			clock.Now = second;
			done += second <= 60 ? 10 : 100;
			progress.Report(done, 6000);
		}

		AssertThat(progress.SecondsLeft!.Value).IsGreater(2.0 * (6000 - done) / 100.0);
	}

	[TestCase]
	public void AStallWithNoReportsRaisesTheEstimate()
	{
		(Engine_WarmupProgress progress, FakeClock clock) = Make();
		progress.Report(0, 10_000);
		for (int second = 1; second <= 40; ++second)
		{
			clock.Now = second;
			progress.Report(second * 100, 10_000);
		}

		double before = progress.SecondsLeft!.Value;
		clock.Now = 60.0;
		double stalled = progress.SecondsLeft!.Value;
		AssertThat(stalled).IsGreater(before);

		// Longer than the window: the estimate stays, and keeps rising.
		clock.Now = 100.0;
		AssertThat(progress.SecondsLeft!.Value).IsGreater(stalled);
	}

	[TestCase]
	public void AStallThatKeepsReportingTheSameCountKeepsItsEstimate()
	{
		(Engine_WarmupProgress progress, FakeClock clock) = Make();
		progress.Report(0, 10_000);
		for (int second = 1; second <= 40; ++second)
		{
			clock.Now = second;
			progress.Report(second * 100, 10_000);
		}

		double? early = null;
		for (int half = 81; half <= 180; ++half)
		{
			clock.Now = half * 0.5;
			progress.Report(4000, 10_000);
			if (half == 90)
			{
				early = progress.SecondsLeft;
			}
		}

		AssertThat(progress.SecondsLeft.HasValue).IsTrue();
		AssertThat(progress.SecondsLeft!.Value).IsGreater(early!.Value);
	}
}
