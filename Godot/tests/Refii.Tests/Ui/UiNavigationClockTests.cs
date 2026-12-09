using System.Collections.Generic;
using GdUnit4;
using Refii.Ui;
using static GdUnit4.Assertions;

namespace Refii.Tests.Ui;

/// <summary>
/// The menus' held-direction auto-repeat (`GUI:CanNavigate` / `GUI:DoNavigate`): a tap moves at
/// once, the first repeat follows after the first interval, and the repeats after it run at the
/// subsequent interval at any display rate rather than rounding up to whole frames.
/// </summary>
[TestSuite]
public class UiNavigationClockTests
{
	/// <summary>The times, in seconds from the press, at which a direction held for <paramref name="seconds"/> stepped.</summary>
	private static List<double> HeldSteps(double hz, double seconds, Engine_UiNavigationClock? clock = null)
	{
		clock ??= new Engine_UiNavigationClock();
		var times = new List<double>();
		double delta = 1.0 / hz;
		int frames = (int)System.Math.Round(seconds * hz);
		for (int frame = 0; frame < frames; ++frame)
		{
			if (clock.Steps(1, delta) > 0)
			{
				times.Add(frame * delta);
			}
		}

		return times;
	}

	private static double MeanRepeat(List<double> times)
	{
		// From the second repeat on: the first interval is the long one.
		return (times[^1] - times[1]) / (times.Count - 2);
	}

	[TestCase]
	public void ATapMovesOnTheFrameItIsPressed()
	{
		List<double> times = HeldSteps(60.0, 0.05);
		AssertThat(times.Count).IsEqual(1);
		AssertThat(times[0]).IsEqual(0.0);
	}

	[TestCase]
	public void TheFirstRepeatWaitsTheWholeFirstIntervalFromThePress()
	{
		foreach (double hz in new[] { 60.0, 144.0, 240.0 })
		{
			List<double> times = HeldSteps(hz, 1.0);
			double first = times[1] - times[0];
			AssertThat(first >= Engine_UiGuiConstants.FirstNavigateInterval - 1e-9).IsTrue();
			AssertThat(first < Engine_UiGuiConstants.FirstNavigateInterval + (1.0 / hz) + 1e-9).IsTrue();
		}
	}

	[TestCase]
	public void HeldRepeatsRunAtTheStatedIntervalAtAnyRefreshRate()
	{
		foreach (double hz in new[] { 30.0, 60.0, 144.0, 240.0 })
		{
			double mean = MeanRepeat(HeldSteps(hz, 6.0));
			AssertThat(System.Math.Abs(mean - Engine_UiGuiConstants.SubsequentNavigateInterval) < 0.002).IsTrue();
		}
	}

	[TestCase]
	public void APagesFasterRepeatIsAlsoExact()
	{
		foreach (double hz in new[] { 60.0, 144.0 })
		{
			var clock = new Engine_UiNavigationClock { SubsequentInterval = 0.12 };
			double mean = MeanRepeat(HeldSteps(hz, 6.0, clock));
			AssertThat(System.Math.Abs(mean - 0.12) < 0.002).IsTrue();
		}
	}

	[TestCase]
	public void AHitchDoesNotFireABurstOfRepeats()
	{
		var clock = new Engine_UiNavigationClock();
		AssertThat(clock.Steps(1, 1.0 / 60.0)).IsEqual(1);
		AssertThat(clock.Steps(1, 1.0)).IsEqual(1);
		AssertThat(clock.Steps(1, 1.0 / 60.0)).IsEqual(0);
	}

	[TestCase]
	public void ABadFrameDeltaCountsAsNoTimeAndTheRepeatCarriesOn()
	{
		foreach (double bad in new[] { double.NaN, -1.0, double.PositiveInfinity })
		{
			var clock = new Engine_UiNavigationClock();
			AssertThat(clock.Steps(1, 1.0 / 60.0)).IsEqual(1);
			AssertThat(clock.Steps(1, bad)).IsEqual(0);
			List<double> after = HeldSteps(60.0, 2.0, clock);
			AssertThat(after.Count).IsGreater(2);
		}
	}

	[TestCase]
	public void AReleaseMakesTheNextTapInstant()
	{
		var clock = new Engine_UiNavigationClock();
		AssertThat(clock.Steps(1, 1.0 / 60.0)).IsEqual(1);
		AssertThat(clock.Steps(0, 1.0 / 60.0)).IsEqual(0);
		AssertThat(clock.Steps(1, 1.0 / 60.0)).IsEqual(1);
	}
}
