namespace Refii.Tests.Core;

using System;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;
using Refii.Core;
using Refii.Lighting;

/// <summary>
/// THE ZERO-GC FRAME LOOP (9B-4 AAA-06): the functions every frame runs, measured with
/// <see cref="GC.GetAllocatedBytesForCurrentThread"/> over many calls after a warm-up call, allocate nothing.
/// A new allocation in one of them shows here before it shows as a GC pause in play.
/// </summary>
[TestSuite]
public class FrameLoopAllocationTests
{
	private const int Calls = 2000;

	/// <summary>Bytes <paramref name="body"/> allocates over <see cref="Calls"/> calls, after one warm-up call.</summary>
	private static long Allocated(Action<int> body)
	{
		body(0);
		long before = GC.GetAllocatedBytesForCurrentThread();
		for (int i = 1; i <= Calls; ++i)
		{
			body(i);
		}

		return GC.GetAllocatedBytesForCurrentThread() - before;
	}

	private static void AssertNone(string what, Action<int> body)
	{
		long bytes = Allocated(body);
		AssertThat(bytes).OverrideFailureMessage($"{what} allocated {bytes} bytes over {Calls} calls").IsEqual(0L);
	}

	[TestCase]
	public void ThePhaseTimerAllocatesNothing()
	{
		AssertNone("Engine_FramePhases.Measure", _ =>
		{
			using (Engine_FramePhases.Measure("alloc-test.phase"))
			{
			}
		});
	}

	[TestCase]
	public void TheFrameStatisticsAllocateNothing()
	{
		var stats = new Engine_FrameTimeStats(256);
		AssertNone("Engine_FrameTimeStats.Add", i => stats.Add(16.0 + i % 7, 9.0));
		double sink = 0;
		AssertNone("Engine_FrameTimeStats lows", i =>
		{
			sink += stats.AverageMs() + stats.AverageGpuMs() + stats.OnePercentLowFps() + stats.PointOnePercentLowFps();
		});
		AssertThat(sink > 0).IsTrue();
	}

	[TestCase]
	public void TheGcFrameRecorderAllocatesNothingBetweenCollections()
	{
		Engine_GcFrames.FrameStart(1, 0.0);
		int gen0 = GC.CollectionCount(0);
		long bytes = Allocated(i => Engine_GcFrames.FrameStart(2 + i, 16.6));
		// A collection during the run records its details (and may allocate); without one, nothing.
		if (GC.CollectionCount(0) == gen0)
		{
			AssertThat(bytes).OverrideFailureMessage($"Engine_GcFrames.FrameStart allocated {bytes} bytes").IsEqual(0L);
		}
	}

	[TestCase]
	public void TheTickClockAllocatesNothing()
	{
		double now = 1_000_000.0;
		AssertNone("Engine_TickClock.BeginFrame", _ => Engine_TickClock.BeginFrame(now += 16_667.0));
	}

	[TestCase]
	public void DynamicResolutionAllocatesNothing()
	{
		var drs = new Engine_DynamicResolution(60, 50, 100);
		double now = 0;
		AssertNone("Engine_DynamicResolution.Feed", i => drs.Feed(now += 1.0 / 60.0, 16.6, i % 3 == 0 ? 25.0 : 10.0));
	}

	[TestCase]
	public void TheBenchmarkAllocatesNothingWhileItFlies()
	{
		Engine_BenchmarkRoute route = Refii.Titles.Fable2.Fable2BenchmarkRoute.Route;
		var run = new Engine_Benchmark(route, "fable2");
		run.Begin(Transform3D.Identity, 0);
		Transform3D sum = default;
		AssertNone("Engine_Benchmark.Tick and CameraTransform", i =>
		{
			run.Tick(16.6, 9.0, new Engine_Benchmark.GcCounters(0, 0, 0, 0.0, 0L));
			sum.Origin += run.CameraTransform().Origin;
		});
		AssertNone("Engine_BenchmarkRoute.CameraAt", i => sum.Origin += route.CameraAt(Transform3D.Identity, i * 0.01).Origin);
	}

	[TestCase]
	public void TheWarmupCountersAllocateNothing()
	{
		var progress = new Engine_WarmupProgress(() => 0.0);
		progress.Begin(Engine_WarmupProgress.Step.Textures, 1, 3);
		AssertNone("Engine_WarmupProgress.Report", i => progress.Report(i, Calls + 1));
	}

	[TestCase]
	public void TheShadowChoicesAllocateNothing()
	{
		Span<bool> holding = stackalloc bool[64];
		Span<bool> chosen = stackalloc bool[64];
		for (int i = 0; i < holding.Length; i += 3)
		{
			holding[i] = true;
		}

		bool[] holdingArray = holding.ToArray();
		bool[] chosenArray = chosen.ToArray();
		float total = 0f;
		AssertNone("Engine_LightShadowBudget selection and scores", i =>
		{
			total += Engine_LightShadowBudget.SelectSticky(holdingArray, 8, 4, chosenArray);
			total += Engine_LightShadowBudget.ScoreDynamicEntityShadowLight(
				new Vector3(i, 1, 2), Vector3.Zero, 12f, 1.5f, false, false, false, 0u, 0u);
			total += Engine_ShadowReach.CalculateShadowReach(4f + i % 5, 1f);
			total += Engine_ShadowReach.ShouldCastShadowWithFrustum(3f, i % 90, 80f, i % 2 == 0, 20f) ? 1f : 0f;
		});
		AssertThat(float.IsFinite(total) || total == float.MaxValue || float.IsInfinity(total)).IsTrue();
	}
}
