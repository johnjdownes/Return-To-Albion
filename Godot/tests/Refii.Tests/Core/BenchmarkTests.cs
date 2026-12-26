namespace Refii.Tests.Core;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;
using Refii.Core;
using Refii.Game;
using Refii.Ui;

/// <summary>
/// The built-in benchmark (9B-4 AAA-15): the camera route's maths, a whole run on a fake frame feed
/// (settling, measuring, hitches, the GC's counters, cancelling), the report's JSON and text format and
/// its files, the in-game row's caption, Fable 2's route data and the launcher's <c>--benchmark</c> flag.
/// </summary>
[TestSuite]
public class BenchmarkTests
{
	private static Engine_BenchmarkRoute Straight() => new("straight", new Engine_BenchmarkRoute.Key[]
	{
		new(0.0, new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, -10f)),
		new(10.0, new Vector3(0f, 0f, -10f), new Vector3(0f, 0f, -20f)),
		new(20.0, new Vector3(10f, 0f, -10f), new Vector3(20f, 0f, -10f)),
	});

	[TestCase]
	public void TheRoutePassesThroughEveryKeyAndClampsOutsideIt()
	{
		Engine_BenchmarkRoute route = Straight();
		AssertThat(route.Duration).IsEqual(20.0);
		foreach (Engine_BenchmarkRoute.Key key in route.Keys)
		{
			(Vector3 position, Vector3 look) = route.Sample(key.Seconds);
			AssertThat(position.DistanceTo(key.Position)).IsLess(1e-4f);
			AssertThat(look.DistanceTo(key.LookAt)).IsLess(1e-4f);
		}

		AssertThat(route.Sample(-5.0).Position).IsEqual(route.Keys[0].Position);
		AssertThat(route.Sample(double.NaN).Position).IsEqual(route.Keys[0].Position);
		AssertThat(route.Sample(99.0).Position).IsEqual(route.Keys[^1].Position);
	}

	[TestCase]
	public void TheRouteHasNoJumpsBetweenFrames()
	{
		Engine_BenchmarkRoute route = Straight();
		Vector3 previous = route.Sample(0.0).Position;
		for (double t = 1.0 / 60.0; t <= route.Duration; t += 1.0 / 60.0)
		{
			Vector3 now = route.Sample(t).Position;
			// At most ~1.2 m/s * 1/60 s here; a jump would be metres.
			AssertThat(now.DistanceTo(previous)).IsLess(0.1f);
			previous = now;
		}
	}

	[TestCase]
	public void ARouteNeedsTwoRisingKeysFromZero()
	{
		AssertThrown(() => new Engine_BenchmarkRoute("one", new Engine_BenchmarkRoute.Key[] { new(0.0, Vector3.Zero, Vector3.Forward) }))
			.IsInstanceOf<ArgumentException>();
		AssertThrown(() => new Engine_BenchmarkRoute("late", new Engine_BenchmarkRoute.Key[]
		{
			new(1.0, Vector3.Zero, Vector3.Forward), new(2.0, Vector3.Zero, Vector3.Forward),
		})).IsInstanceOf<ArgumentException>();
		AssertThrown(() => new Engine_BenchmarkRoute("back", new Engine_BenchmarkRoute.Key[]
		{
			new(0.0, Vector3.Zero, Vector3.Forward), new(2.0, Vector3.Zero, Vector3.Forward),
			new(2.0, Vector3.Zero, Vector3.Forward),
		})).IsInstanceOf<ArgumentException>();
	}

	[TestCase]
	public void TheRouteTurnsWithTheAnchorsHeadingButNotItsPitch()
	{
		Engine_BenchmarkRoute route = Straight();
		// An anchor at (100, 5, 50) facing +X (yaw -90 degrees), pitched down 30 degrees.
		var basis = new Basis(Vector3.Up, -Mathf.Pi / 2f) * new Basis(Vector3.Right, -Mathf.Pi / 6f);
		var anchor = new Transform3D(basis, new Vector3(100f, 5f, 50f));
		Transform3D start = route.CameraAt(anchor, 0.0);
		AssertThat(start.Origin.DistanceTo(anchor.Origin)).IsLess(1e-4f);
		// The route's -Z (forward) became the anchor's facing, level: +X.
		Vector3 forward = -start.Basis.Z;
		AssertThat(forward.DistanceTo(new Vector3(1f, 0f, 0f))).IsLess(1e-3f);
		Transform3D at10 = route.CameraAt(anchor, 10.0);
		AssertThat(at10.Origin.DistanceTo(new Vector3(110f, 5f, 50f))).IsLess(1e-3f);
	}

	[TestCase]
	public void Fable2sRouteIsLongEnoughAndAlwaysLooksSomewhere()
	{
		Engine_BenchmarkRoute route = Refii.Titles.Fable2.Fable2BenchmarkRoute.Route;
		AssertThat(route.Duration).IsEqual(45.0);
		AssertThat(route.Name).IsEqual(Refii.Titles.Fable2.Fable2BenchmarkRoute.Name);
		for (double t = 0.0; t <= route.Duration; t += 0.25)
		{
			(Vector3 position, Vector3 look) = route.Sample(t);
			AssertThat((look - position).Length()).IsGreater(1f);
			Transform3D camera = route.CameraAt(Transform3D.Identity, t);
			AssertThat(camera.Basis.IsFinite()).IsTrue();
		}

		AssertThat(new Refii.Titles.Fable2.Fable2Title().BenchmarkRoute).IsSame(route);
	}

	private static Engine_Benchmark.GcCounters Gc(int gen0, double pauseMs, long bytes) =>
		new(gen0, gen0 / 4, gen0 / 16, pauseMs, bytes);

	/// <summary>Feeds <paramref name="seconds"/> of <paramref name="frameMs"/> frames, every 100th a <paramref name="spikeMs"/> one.</summary>
	private static int Feed(Engine_Benchmark run, double seconds, double frameMs, double spikeMs, ref int gen0)
	{
		int frames = 0;
		double elapsed = 0.0;
		while (elapsed < seconds * 1000.0 && run.Driving)
		{
			double ms = frames % 100 == 99 ? spikeMs : frameMs;
			if (frames % 50 == 0)
			{
				++gen0;
			}

			run.Tick(ms, ms * 0.6, Gc(gen0, gen0 * 0.5, gen0 * 1024L * 1024L));
			elapsed += ms;
			++frames;
		}

		return frames;
	}

	[TestCase]
	public void ARunSettlesThenMeasuresTheWholeRouteOnAFakeFeed()
	{
		var run = new Engine_Benchmark(Straight(), "fable2");
		AssertThat(run.State).IsEqual(Engine_Benchmark.Phase.Armed);
		AssertThat(run.Driving).IsFalse();
		run.Tick(16.0, 10.0, Gc(0, 0, 0));
		AssertThat(run.State).IsEqual(Engine_Benchmark.Phase.Armed);

		run.Begin(Transform3D.Identity);
		AssertThat(run.State).IsEqual(Engine_Benchmark.Phase.Settling);
		AssertThat(run.Driving).IsTrue();
		int gen0 = 10;
		Feed(run, Engine_Benchmark.SettleSeconds, 10.0, 10.0, ref gen0);
		AssertThat(run.State).IsEqual(Engine_Benchmark.Phase.Measuring);
		AssertThat(run.Frames).IsEqual(0L);
		int startGen0 = gen0;

		Feed(run, 30.0, 10.0, 40.0, ref gen0);
		AssertThat(run.State).IsEqual(Engine_Benchmark.Phase.Finished);
		AssertThat(run.Driving).IsFalse();
		AssertThat(run.Fraction).IsEqual(1.0);

		Engine_BenchmarkReport report = run.Report(new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc),
			new[] { new KeyValuePair<string, string>("taa", "true") },
			new[] { new KeyValuePair<string, string>("gpu", "Test GPU") },
			new[] { 1.5, 7.25, 3.0 },
			new[] { new KeyValuePair<string, double>("shadows", 1.25) });

		// 20 s of route at 10 ms frames with every 100th at 40 ms: about 1,940 frames. The spikes are just
		// under 1% of them, so the 1% low is the ordinary frame and the 0.1% low is a spike.
		AssertThat(report.Seconds).IsEqualApprox(20.0, 0.05);
		AssertThat(report.Frames).IsBetween(1930L, 1950L);
		AssertThat(report.Hitches).IsBetween(18, 20);
		AssertThat(report.MaxFrameMs).IsEqual(40.0);
		AssertThat(report.MedianFrameMs).IsEqual(10.0);
		AssertThat(report.OnePercentLowFps).IsEqualApprox(100.0, 1e-9);
		AssertThat(report.PointOnePercentLowFps).IsEqualApprox(25.0, 1e-9);
		AssertThat(report.AverageFps).IsEqualApprox(report.Frames / report.Seconds, 1e-6);
		AssertThat(report.AverageGpuMs).IsEqualApprox(report.AverageFrameMs * 0.6, 1e-9);
		AssertThat(report.Gen0).IsEqual(gen0 - startGen0);
		AssertThat(report.GcPauseMs).IsEqualApprox((gen0 - startGen0) * 0.5, 1e-9);
		AssertThat(report.GcMaxPauseMs).IsEqual(7.25);
		AssertThat(report.AllocatedMB).IsEqualApprox(gen0 - startGen0, 1e-9);
		AssertThat(report.Title).IsEqual("fable2");
		AssertThat(report.Route).IsEqual("straight");
	}

	[TestCase]
	public void ACancelledRunHasNoReportAndStaysCancelled()
	{
		var run = new Engine_Benchmark(Straight(), "fable2");
		run.Begin(Transform3D.Identity);
		int gen0 = 0;
		Feed(run, 5.0, 10.0, 10.0, ref gen0);
		run.Cancel("paused");
		AssertThat(run.State).IsEqual(Engine_Benchmark.Phase.Cancelled);
		AssertThat(run.CancelReason).IsEqual("paused");
		AssertThat(run.Driving).IsFalse();
		long frames = run.Frames;
		run.Tick(10.0, 5.0, Gc(0, 0, 0));
		AssertThat(run.Frames).IsEqual(frames);
		AssertThrown(() => run.Report(DateTime.UtcNow, Array.Empty<KeyValuePair<string, string>>(),
			Array.Empty<KeyValuePair<string, string>>())).IsInstanceOf<InvalidOperationException>();
	}

	[TestCase]
	public void OnlyOneSharedRunIsArmedAtATime()
	{
		Engine_Benchmark.Reset();
		try
		{
			AssertThat(Engine_Benchmark.Arm(null, "fable3")).IsFalse();
			AssertThat(Engine_Benchmark.Current is null).IsTrue();
			AssertThat(Engine_Benchmark.Arm(Straight(), "fable2")).IsTrue();
			Engine_Benchmark first = Engine_Benchmark.Current!;
			AssertThat(Engine_Benchmark.Arm(Straight(), "fable2")).IsFalse();
			AssertThat(Engine_Benchmark.Current).IsSame(first);
			first.Begin(Transform3D.Identity);
			AssertThat(Engine_Benchmark.CameraOwned).IsTrue();
			first.Cancel("test");
			AssertThat(Engine_Benchmark.CameraOwned).IsFalse();
			AssertThat(Engine_Benchmark.Arm(Straight(), "fable2")).IsTrue();
			AssertThat(Engine_Benchmark.Current).IsNotSame(first);
		}
		finally
		{
			Engine_Benchmark.Reset();
		}
	}

	private static Engine_BenchmarkReport Sample(double gpu = 7.5) => new()
	{
		Title = "fable2",
		Route = "fable2-orbit-and-horizon",
		StartedUtc = new DateTime(2026, 12, 10, 9, 8, 7, DateTimeKind.Utc),
		Seconds = 45.0,
		Frames = 2700,
		AverageFps = 60.0,
		OnePercentLowFps = 48.26,
		PointOnePercentLowFps = 41.0,
		AverageFrameMs = 16.667,
		MedianFrameMs = 16.5,
		P95FrameMs = 18.0,
		P99FrameMs = 20.7,
		MaxFrameMs = 33.1,
		Hitches = 2,
		AverageGpuMs = gpu,
		Gen0 = 12,
		Gen1 = 3,
		Gen2 = 0,
		GcPauseMs = 9.5,
		GcMaxPauseMs = 2.26,
		AllocatedMB = 384.0,
		Settings = new[] { new KeyValuePair<string, string>("graphics_preset", "high") },
		Machine = new[] { new KeyValuePair<string, string>("gpu", "Test GPU") },
		GpuPasses = new[] { new KeyValuePair<string, double>("shadows", 2.5) },
	};

	[TestCase]
	public void TheJsonReportHasTheDocumentedShape()
	{
		using JsonDocument document = JsonDocument.Parse(Sample().ToJson());
		JsonElement root = document.RootElement;
		AssertThat(root.GetProperty("format").GetInt32()).IsEqual(Engine_BenchmarkReport.FormatVersion);
		AssertThat(root.GetProperty("title").GetString()).IsEqual("fable2");
		AssertThat(root.GetProperty("route").GetString()).IsEqual("fable2-orbit-and-horizon");
		AssertThat(root.GetProperty("started_utc").GetString()).IsEqual("2026-12-10T09:08:07.0000000Z");
		AssertThat(root.GetProperty("frames").GetInt64()).IsEqual(2700L);
		AssertThat(root.GetProperty("fps").GetProperty("average").GetDouble()).IsEqual(60.0);
		AssertThat(root.GetProperty("fps").GetProperty("low_1_percent").GetDouble()).IsEqual(48.26);
		AssertThat(root.GetProperty("fps").GetProperty("low_0_1_percent").GetDouble()).IsEqual(41.0);
		AssertThat(root.GetProperty("frame_ms").GetProperty("p99").GetDouble()).IsEqual(20.7);
		AssertThat(root.GetProperty("hitches").GetInt32()).IsEqual(2);
		AssertThat(root.GetProperty("gpu").GetProperty("average_ms").GetDouble()).IsEqual(7.5);
		AssertThat(root.GetProperty("gpu").GetProperty("passes")[0].GetProperty("name").GetString()).IsEqual("shadows");
		AssertThat(root.GetProperty("gc").GetProperty("gen0").GetInt32()).IsEqual(12);
		AssertThat(root.GetProperty("gc").GetProperty("pause_ms_max").GetDouble()).IsEqual(2.26);
		AssertThat(root.GetProperty("settings").GetProperty("graphics_preset").GetString()).IsEqual("high");
		AssertThat(root.GetProperty("machine").GetProperty("gpu").GetString()).IsEqual("Test GPU");
	}

	[TestCase]
	public void AnUnknownFigureIsNullInJsonAndNotApplicableInText()
	{
		Engine_BenchmarkReport report = Sample(double.NaN);
		using JsonDocument document = JsonDocument.Parse(report.ToJson());
		AssertThat(document.RootElement.GetProperty("gpu").GetProperty("average_ms").ValueKind).IsEqual(JsonValueKind.Null);
		AssertThat(report.ToText()).Contains("GPU          average n/a ms");
	}

	[TestCase]
	public void TheTextReportReadsTheSameFigures()
	{
		string text = Sample().ToText();
		AssertThat(text).StartsWith("Refii benchmark — fable2, route \"fable2-orbit-and-horizon\"\n");
		AssertThat(text).Contains("Started 2026-12-10 09:08:07 UTC, 45.0 s, 2700 frames");
		AssertThat(text).Contains("Frame rate   average 60.0   1% low 48.3   0.1% low 41.0 FPS");
		AssertThat(text).Contains("Hitches      2 (frames over 2.5x the average)");
		AssertThat(text).Contains("GC           gen0 12   gen1 3   gen2 0   pauses 9.5 ms (longest 2.3 ms)   allocated 384.0 MB");
		AssertThat(text).Contains("  shadows  2.50 ms");
		AssertThat(text).Contains("  graphics_preset = high");
		AssertThat(text).Contains("  gpu = Test GPU");
	}

	[TestCase]
	public void TheFilesAreNamedByTitleAndTimeAndNeverOverwritten()
	{
		string directory = Path.Combine(Path.GetTempPath(), "refii-bench-" + Guid.NewGuid().ToString("N"));
		try
		{
			Engine_BenchmarkReport report = Sample();
			AssertThat(report.FileStem).IsEqual("fable2-20261210-090807");
			string first = report.Write(directory);
			string second = report.Write(directory);
			AssertThat(Path.GetFileName(first)).IsEqual("fable2-20261210-090807.json");
			AssertThat(Path.GetFileName(second)).IsEqual("fable2-20261210-090807-2.json");
			AssertThat(File.Exists(Path.ChangeExtension(first, ".txt"))).IsTrue();
			AssertThat(File.Exists(Path.ChangeExtension(second, ".txt"))).IsTrue();
			using JsonDocument document = JsonDocument.Parse(File.ReadAllText(first));
			AssertThat(document.RootElement.GetProperty("frames").GetInt64()).IsEqual(2700L);
		}
		finally
		{
			if (Directory.Exists(directory))
			{
				Directory.Delete(directory, true);
			}
		}
	}

	[TestCase]
	public void TheReportRepeatsEveryReportedSettingAndMarksDefaults()
	{
		var config = new Dictionary<string, string> { ["taa"] = "false", ["drs_enabled"] = "true" };
		List<KeyValuePair<string, string>> settings = Engine_Benchmark.SettingsFrom(config);
		AssertThat(settings.Count).IsEqual(Engine_Benchmark.ReportedSettings.Length);
		AssertThat(settings.Find(pair => pair.Key == "taa").Value).IsEqual("false");
		AssertThat(settings.Find(pair => pair.Key == "drs_enabled").Value).IsEqual("true");
		AssertThat(settings.Find(pair => pair.Key == "msaa").Value).IsEqual("default");
	}

	[TestCase]
	public void TheLaunchersFlagIsRecognisedAndPassesTheElevatedRelay()
	{
		AssertThat(Engine_Benchmark.RequestedOnCommandLine(new[] { "--rendering-driver", "vulkan", "--benchmark" })).IsTrue();
		AssertThat(Engine_Benchmark.RequestedOnCommandLine(new[] { "--benchmarks" })).IsFalse();
		AssertThat(Engine_Benchmark.RequestedOnCommandLine(Array.Empty<string>())).IsFalse();
		List<string>? kept = GameElevatedLaunch.SanitizeArguments(
			new[] { "--rendering-driver", "vulkan", Engine_Benchmark.CommandLineFlag }, null, Array.Empty<string>(), false, out string reason);
		AssertThat(reason).IsEqual(string.Empty);
		AssertThat(kept).Contains(Engine_Benchmark.CommandLineFlag);

		string compare = Engine_BenchmarkComparison.CommandLineFlag;
		AssertThat(Engine_Benchmark.RequestedOnCommandLine(new[] { compare })).IsFalse();
		AssertThat(Engine_Benchmark.RequestedOnCommandLine(new[] { compare }, compare)).IsTrue();
		AssertThat(GameElevatedLaunch.SanitizeArguments(new[] { compare }, null, Array.Empty<string>(), false, out _)).Contains(compare);
	}

	private static Func<string, string> Settings(params (string Key, string Value)[] set) => key =>
	{
		foreach ((string one, string value) in set)
		{
			if (one == key)
			{
				return value;
			}
		}

		return Refii.Launcher.Core.RuntimeCVarSet.DefaultOf(key);
	};

	private static readonly Engine_BenchmarkComparison.Abilities Everything = new("on", "on", true, true, 3);

	/// <summary>The comparison flies the same route without ray tracing, with each effect alone, with all, and without again.</summary>
	[TestCase]
	public void TheComparisonMeasuresEachEffectAlone()
	{
		var plan = Engine_BenchmarkComparison.Plan(Settings((Engine_Rtx.LampShadowsKey, "high")), Everything);
		AssertThat(plan.Skipped.Count).IsEqual(0);
		AssertThat(plan.Steps.Count).IsEqual(1 + Engine_Rtx.RayTracingKeys.Length + 1 + 1);
		foreach (Engine_BenchmarkComparison.Step step in plan.Steps)
		{
			AssertThat(step.Settings["vsync_mode"]).IsEqual("off");
			AssertThat(step.Settings["max_fps"]).IsEqual("0");
			AssertThat(step.Settings["drs_enabled"]).IsEqual("false");
			AssertThat(Refii.Text.Engine_OwnWords.Shared.Get(step.LabelKey, "en-us")).IsNotEmpty();
			foreach (string key in step.Settings.Keys)
			{
				AssertThat(Refii.Launcher.Core.RuntimeCVarSet.TryGet(key, out _)).OverrideFailureMessage(key).IsTrue();
			}
		}

		int On(int step) => Array.FindAll(Engine_Rtx.RayTracingKeys, key => Engine_Rtx.NeedsLaunchSwitch(key, plan.Steps[step].Settings[key])).Length;
		AssertThat(On(0)).IsEqual(0);
		for (int i = 0; i < Engine_Rtx.RayTracingKeys.Length; ++i)
		{
			// The leaves need the sun's rays to show in.
			AssertThat(On(i + 1)).IsEqual(Engine_Rtx.RayTracingKeys[i] == Engine_Rtx.LeafShadowsKey ? 2 : 1);
			AssertThat(Engine_Rtx.NeedsLaunchSwitch(Engine_Rtx.RayTracingKeys[i], plan.Steps[i + 1].Settings[Engine_Rtx.RayTracingKeys[i]])).IsTrue();
		}

		AssertThat(plan.Steps[3].Settings[Engine_Rtx.LampShadowsKey]).IsEqual("high");
		AssertThat(plan.Steps[1].Settings[Engine_Rtx.SunShadowsKey]).IsEqual("medium");
		AssertThat(On(9)).IsEqual(8);
		AssertThat(On(10)).IsEqual(0);
	}

	/// <summary>Leaf shadows show in the sun's traced ones, so without the sun's shadows neither is measured.</summary>
	[TestCase]
	public void TheComparisonLeavesOutTheLeavesWithoutTheSunsShadows()
	{
		var plan = Engine_BenchmarkComparison.Plan(Settings(("sun_shadows", "false")), Everything);
		AssertThat(plan.Steps.Count).IsLess(1 + Engine_Rtx.RayTracingKeys.Length + 1);
		foreach (Engine_BenchmarkComparison.Step step in plan.Steps)
		{
			AssertThat(Engine_Rtx.NeedsLaunchSwitch(Engine_Rtx.SunShadowsKey, step.Settings[Engine_Rtx.SunShadowsKey])).IsFalse();
			AssertThat(Engine_Rtx.NeedsLaunchSwitch(Engine_Rtx.LeafShadowsKey, step.Settings[Engine_Rtx.LeafShadowsKey])).IsFalse();
		}
	}

	[TestCase]
	public void TheComparisonAddsDlssAndFramesOnlyForThoseWhoUseThem()
	{
		var uses = Settings(("render_scaler", "dlss"), (Engine_Rtx.FrameGenerationKey, "2x"));
		var plan = Engine_BenchmarkComparison.Plan(uses, Everything);
		AssertThat(plan.Steps.Count).IsEqual(11 + 1 + 3);
		AssertThat(plan.Steps[0].Settings["render_scaler"]).IsEqual("fsr2");
		AssertThat(plan.Steps[10].Settings["render_scaler"]).IsEqual("dlss");
		AssertThat(plan.Steps[10].Settings[Engine_Rtx.FrameGenerationKey]).IsEqual("off");
		AssertThat(plan.Steps[13].Settings[Engine_Rtx.FrameGenerationKey]).IsEqual("4x");
		AssertThat(Engine_BenchmarkComparison.Plan(Settings(), Everything).Steps[0].Settings.ContainsKey("render_scaler")).IsFalse();

		var reconstructs = Settings(("render_scaler", "dlss"), (Engine_Rtx.RayReconstructionKey, "true"));
		plan = Engine_BenchmarkComparison.Plan(reconstructs, Everything with { RayReconstruction = true });
		AssertThat(plan.Steps.Count).IsEqual(11 + 1 + 1);
		AssertThat(plan.Steps[10].Settings[Engine_Rtx.RayReconstructionKey]).IsEqual("false");
		AssertThat(plan.Steps[11].Settings[Engine_Rtx.RayReconstructionKey]).IsEqual("true");
		AssertThat(Engine_BenchmarkComparison.Plan(reconstructs, Everything).Skipped.Count).IsEqual(1);

		plan = Engine_BenchmarkComparison.Plan(uses, new("on", "on", false, true, 0));
		AssertThat(plan.Steps.Count).IsEqual(11);
		AssertThat(plan.Skipped.Count).IsEqual(2);

		plan = Engine_BenchmarkComparison.Plan(Settings(("render_scaler", "fsr4")), new("on", "on", false, true, 0));
		AssertThat(plan.Steps[0].Settings["render_scaler"]).IsEqual("fsr2");
		AssertThat(plan.Steps[10].Settings["render_scaler"]).IsEqual("fsr4");
		AssertThat(plan.Steps[10].Name).EndsWith("+ FSR 4");
		AssertThat(plan.Skipped.Count).IsEqual(0);
	}

	[TestCase]
	public void TheComparisonLeavesOutWhatCannotRunAndSaysWhy()
	{
		const string NoRays = "unsupported: no ray queries";
		var plan = Engine_BenchmarkComparison.Plan(Settings(), new(NoRays, NoRays, false, false, 0));
		AssertThat(plan.Steps.Count).IsEqual(0);
		AssertThat(plan.Skipped.Count).IsEqual(8);
		AssertThat(plan.Skipped[0].Value).IsEqual(NoRays);
		AssertThat(Engine_BenchmarkComparison.Plan(Settings(("lighting_model", "classic")), Everything).Steps.Count).IsEqual(0);

		plan = Engine_BenchmarkComparison.Plan(Settings(("water_quality", "low")), Everything);
		AssertThat(plan.Steps.Count).IsEqual(10);
		AssertThat(plan.Skipped.Count).IsEqual(1);
		AssertThat(plan.Skipped[0].Value).StartsWith("needs ");
	}

	/// <summary>The costs are against the mean of the two runs without ray tracing, and the page says how far those were apart.</summary>
	[TestCase]
	public void TheComparisonsTableSaysWhatEachEffectCosts()
	{
		var plan = Engine_BenchmarkComparison.Plan(Settings(), Everything);
		AssertThat(plan.ToText()).IsEqual(string.Empty);
		Engine_BenchmarkReport At(double ms) => Sample() with { AverageFrameMs = ms, AverageFps = 1000.0 / ms };
		plan.Add(At(10.0), 0.0);
		plan.Add(At(12.5), 160.0);
		AssertThat(double.IsNaN(plan.DriftMs)).IsTrue();
		AssertThat(plan.ToText()).Contains($"Stopped after 2 of {plan.Steps.Count} runs").Contains("+2.50").Contains("-20%").Contains("160.0");
		while (plan.Next is not null)
		{
			plan.Add(At(plan.Results.Count == plan.Steps.Count - 1 ? 11.0 : 12.5), 0.0);
		}

		AssertThat(plan.BaselineMs).IsEqual(10.5);
		AssertThat(plan.DriftMs).IsEqual(1.0);
		AssertThat(plan.ToText()).Contains("+2.00").Contains("1.00 ms apart").NotContains("Stopped after");

		string folder = Path.Combine(Path.GetTempPath(), "refii-compare-" + Guid.NewGuid().ToString("N"));
		try
		{
			string page = plan.Write(folder);
			AssertThat(page).EndsWith("-comparison.txt");
			AssertThat(File.ReadAllText(page)).IsEqual(plan.ToText());
			using JsonDocument json = JsonDocument.Parse(File.ReadAllText(Path.ChangeExtension(page, ".json")));
			AssertThat(json.RootElement.GetProperty("complete").GetBoolean()).IsTrue();
			AssertThat(json.RootElement.GetProperty("runs").GetArrayLength()).IsEqual(plan.Steps.Count);
			AssertThat(json.RootElement.GetProperty("runs")[1].GetProperty("cost_ms").GetDouble()).IsEqual(2.0);
		}
		finally
		{
			Directory.Delete(folder, recursive: true);
		}
	}

	/// <summary>A run's settings lie over the player's in memory, listeners hear only real changes, and all go away again.</summary>
	[TestCase]
	public void ARunsSettingsAreOnlyLaidOverThePlayers()
	{
		const string Key = Engine_Rtx.BouncedLightKey;
		string Now() => Engine_RefiiConfig.String(Engine_RefiiConfig.Read(out _), Key, "off");
		string before = Now();
		string other = before == "low" ? "high" : "low";
		var heard = new List<string>();
		void Hear(string key, string value) => heard.Add($"{key}={value}");
		Engine_RefiiConfig.OnConfigChanged += Hear;
		try
		{
			Engine_RefiiConfig.SetTemporary(new Dictionary<string, string> { [Key] = other });
			AssertThat(Now()).IsEqual(other);
			Engine_RefiiConfig.SetTemporary(new Dictionary<string, string> { [Key] = other });
			Engine_RefiiConfig.SetTemporary(null);
			AssertThat(Now()).IsEqual(before);
			Engine_RefiiConfig.SetTemporary(null);
			AssertThat(heard.FindAll(line => line.StartsWith(Key, StringComparison.Ordinal))).ContainsExactly($"{Key}={other}", $"{Key}={before}");
		}
		finally
		{
			Engine_RefiiConfig.OnConfigChanged -= Hear;
			Engine_RefiiConfig.SetTemporary(null);
		}
	}

	/// <summary>The engine takes its ray tracing switches only at launch, so a comparison starts with all of them.</summary>
	[TestCase]
	public void AComparisonStartsTheEngineWithEveryRay()
	{
		var config = new Dictionary<string, string> { ["taa"] = "true" };
		string lines = Engine_Rtx.LaunchSettings(GameChildProcess.WithAllRays(config), classicLighting: false);
		AssertThat(lines).Contains("ray_traced/enabled=true").Contains("ray_tracing/enabled=true").NotContains("streamline");
		AssertThat(config.Count).IsEqual(1);
	}

	[TestCase]
	public void TheRowSaysWhereTheRunIs()
	{
		AssertThat(Engine_UiBenchmarkPage.CaptionKey(false, null)).IsEqual("REFII_BENCHMARK_UNAVAILABLE");
		AssertThat(Engine_UiBenchmarkPage.CaptionKey(true, null)).IsEqual("REFII_BENCHMARK_START");
		AssertThat(Engine_UiBenchmarkPage.CaptionKey(true, Engine_Benchmark.Phase.Armed)).IsEqual("REFII_BENCHMARK_ARMED");
		AssertThat(Engine_UiBenchmarkPage.CaptionKey(true, Engine_Benchmark.Phase.Measuring)).IsEqual("REFII_BENCHMARK_RUNNING");
		AssertThat(Engine_UiBenchmarkPage.CaptionKey(true, Engine_Benchmark.Phase.Finished)).IsEqual("REFII_BENCHMARK_START");
		AssertThat(Engine_UiHostOptionsPage.For(Engine_UiBenchmarkPage.OpenCommand)).IsSame(Engine_UiBenchmarkPage.Page);
		AssertThat(Engine_UiBenchmarkPage.Page.Commits).IsFalse();
		AssertThat(Engine_UiBenchmarkPage.Page.RowsTakeAccept).IsTrue();
	}

	[TestCase]
	public void EveryBenchmarkKeyHasEveryLanguage()
	{
		foreach (string key in Refii.Text.Engine_OwnWords.Shared.Keys)
		{
			if (!key.StartsWith("REFII_BENCHMARK", StringComparison.Ordinal))
			{
				continue;
			}

			foreach (string culture in Refii.Text.Engine_OwnWords.Cultures)
			{
				AssertThat(string.IsNullOrWhiteSpace(Refii.Text.Engine_OwnWords.Shared.Get(key, culture))).IsFalse();
			}
		}
	}
}
