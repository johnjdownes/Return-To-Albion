namespace Refii.Tests.Core;

using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Core;

/// <summary>
/// The frame-time window behind the overlay's graph and lows (9B-1a S-5): the average frame rate is
/// frames over their time, the 1% and 0.1% lows are the 99th and 99.9th percentile frame times as
/// frame rates (nearest rank), and the window keeps only its newest frames.
/// </summary>
[TestSuite]
public class EngineFrameTimeStatsTests
{
	[TestCase]
	public void AnEmptyWindowHasNoFigures()
	{
		var stats = new Engine_FrameTimeStats();
		AssertThat(double.IsNaN(stats.AverageMs())).IsTrue();
		AssertThat(double.IsNaN(stats.OnePercentLowFps())).IsTrue();
		AssertThat(double.IsNaN(stats.FrameAgo(0))).IsTrue();
	}

	[TestCase]
	public void TheLowsAreTheSlowestFrames()
	{
		var stats = new Engine_FrameTimeStats();
		for (int i = 0; i < 1000; ++i)
		{
			stats.Add(i < 989 ? 10.0 : i < 998 ? 25.0 : 100.0);
		}

		AssertThat(stats.Count).IsEqual(1000);
		AssertThat(stats.AverageMs()).IsEqualApprox(10.315, 1e-9);
		AssertThat(stats.AverageFps()).IsEqualApprox(1000.0 / 10.315, 1e-9);
		AssertThat(stats.PercentileMs(50.0)).IsEqual(10.0);
		AssertThat(stats.OnePercentLowFps()).IsEqualApprox(40.0, 1e-9);
		AssertThat(stats.PointOnePercentLowFps()).IsEqualApprox(10.0, 1e-9);
		AssertThat(stats.FrameAgo(0)).IsEqual(100.0);
		AssertThat(stats.FrameAgo(2)).IsEqual(25.0);
	}

	[TestCase]
	public void TheWindowKeepsItsNewestFramesAndDropsNonFrames()
	{
		var stats = new Engine_FrameTimeStats(4);
		stats.Add(0.0);
		stats.Add(-1.0);
		stats.Add(double.NaN);
		AssertThat(stats.Count).IsEqual(0);
		foreach (double ms in new[] { 100.0, 100.0, 10.0, 10.0, 10.0, 10.0 })
		{
			stats.Add(ms, 5.0);
		}

		AssertThat(stats.Count).IsEqual(4);
		AssertThat(stats.AverageMs()).IsEqual(10.0);
		AssertThat(stats.AverageGpuMs()).IsEqual(5.0);
		stats.Clear();
		AssertThat(stats.Count).IsEqual(0);
	}
}
