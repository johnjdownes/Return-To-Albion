using System;
using System.Collections.Generic;
using Godot;

namespace Refii.Core;

/// <summary>
/// THE BUILT-IN BENCHMARK (9B-4 AAA-15): one run of a title's camera route, measured. It settles for
/// <see cref="SettleSeconds"/> (the camera's first move streams new scenery), then flies the route while
/// each frame's time and GPU time go into an <see cref="Engine_FrameTimeStats"/> window sized for the
/// whole run, and the garbage collector's counts and pauses are read at each end. The result is an
/// <see cref="Engine_BenchmarkReport"/>, written as JSON and text into <c>benchmarks/</c>.
/// </summary>
/// <remarks>
/// <para>PURE STATE AND MATHS; THE GAME DRIVES IT. <c>GameBenchmark</c> arms a run from
/// <c>--benchmark</c> or the in-game row, starts it once the world is up and the menus are closed, feeds
/// <see cref="Tick"/> every frame and writes the files; the world's camera code asks
/// <see cref="CameraTransform"/> where to put the camera while a run is <see cref="Driving"/>. Tests run a
/// whole benchmark on a fake frame feed.</para>
/// <para>CANCELLED, NOT SKEWED: a pause, Photo Mode or a level change during the run ends it with no
/// report, because a window that includes a paused menu reads as a fast run that never happened.</para>
/// <para>ROUTE TIME IS FRAME TIME: the camera advances by each frame's own length, so a slow machine
/// flies the same path in the same wall time with fewer frames, as an external capture would see it.</para>
/// </remarks>
public sealed class Engine_Benchmark
{
	/// <summary>Where a run is.</summary>
	public enum Phase
	{
		/// <summary>Waiting for the world and closed menus.</summary>
		Armed,

		/// <summary>On the route's first key, not yet measured.</summary>
		Settling,

		/// <summary>Flying the route, every frame measured.</summary>
		Measuring,

		/// <summary>Done; the report is ready.</summary>
		Finished,

		/// <summary>Ended early; no report.</summary>
		Cancelled,
	}

	/// <summary>Seconds on the first key before measuring starts.</summary>
	public const double SettleSeconds = 3.0;

	/// <summary>The fastest frame rate the window is sized for: frames past it are still averaged but the ring wraps.</summary>
	public const int MaxFramesPerSecond = 500;

	/// <summary>The GC's own counters, read at each end of the measured window.</summary>
	public readonly record struct GcCounters(int Gen0, int Gen1, int Gen2, double PauseMs, long AllocatedBytes)
	{
		/// <summary>The process's counters now.</summary>
		public static GcCounters Now() => new(
			GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2),
			GC.GetTotalPauseDuration().TotalMilliseconds, GC.GetTotalAllocatedBytes(precise: false));
	}

	private readonly Engine_FrameTimeStats _frames;
	private Transform3D _anchor = Transform3D.Identity;
	private bool _anchored;
	private double _phaseSeconds;
	private double _measuredMs;
	private double _maxFrameMs;
	private int _hitches;
	private long _frameCount;
	private GcCounters _gcStart;
	private GcCounters _gcEnd;
	private long _gcStartFrame = -1;

	/// <summary>A run of <paramref name="route"/> for <paramref name="title"/>, armed.</summary>
	public Engine_Benchmark(Engine_BenchmarkRoute route, string title)
	{
		Route = route ?? throw new ArgumentNullException(nameof(route));
		Title = title ?? string.Empty;
		int capacity = (int)Math.Clamp(Math.Ceiling(route.Duration * MaxFramesPerSecond), 64, 1_000_000);
		_frames = new Engine_FrameTimeStats(capacity);
	}

	/// <summary>The route flown.</summary>
	public Engine_BenchmarkRoute Route { get; }

	/// <summary>The title's key, for the report.</summary>
	public string Title { get; }

	/// <summary>Where the run is.</summary>
	public Phase State { get; private set; } = Phase.Armed;

	/// <summary>Why a cancelled run ended.</summary>
	public string CancelReason { get; private set; } = string.Empty;

	/// <summary>True while the run owns the camera (settling or measuring).</summary>
	public bool Driving => State is Phase.Settling or Phase.Measuring;

	/// <summary>Seconds into the measured route (0 while settling).</summary>
	public double RouteSeconds => State == Phase.Measuring ? _phaseSeconds : 0.0;

	/// <summary>The share of the run done, 0..1, for a progress line.</summary>
	public double Fraction => State switch
	{
		Phase.Settling => 0.0,
		Phase.Measuring => Math.Clamp(_phaseSeconds / Route.Duration, 0.0, 1.0),
		Phase.Finished => 1.0,
		_ => 0.0,
	};

	/// <summary>The frames measured.</summary>
	public long Frames => _frameCount;

	/// <summary>The measured window (the run's own; read it for the report).</summary>
	public Engine_FrameTimeStats Window => _frames;

	/// <summary>A frame slower than this many times the run's average so far counts as a hitch.</summary>
	public const double HitchFactor = 2.5;

	/// <summary>
	/// Starts the run from <paramref name="anchor"/>, the player's camera now: settling begins.
	/// <paramref name="gcFrame"/> is the GC frame ring's latest frame, for reading collections back.
	/// </summary>
	public void Begin(Transform3D anchor, long gcFrame = -1)
	{
		if (State != Phase.Armed)
		{
			return;
		}

		_anchor = anchor;
		_anchored = true;
		_gcStartFrame = gcFrame;
		State = Phase.Settling;
		_phaseSeconds = 0.0;
	}

	/// <summary>Where the camera goes this frame while <see cref="Driving"/>; the anchor otherwise.</summary>
	public Transform3D CameraTransform() =>
		_anchored ? Route.CameraAt(_anchor, RouteSeconds) : _anchor;

	/// <summary>
	/// One frame: <paramref name="frameMs"/> its length, <paramref name="gpuMs"/> the GPU's for it (NaN when
	/// unknown), <paramref name="gc"/> the GC's counters now. Advances settling and the route; at the
	/// route's end the run is <see cref="Phase.Finished"/>.
	/// </summary>
	public void Tick(double frameMs, double gpuMs, GcCounters gc)
	{
		if (!Driving || !double.IsFinite(frameMs) || frameMs <= 0.0)
		{
			return;
		}

		double seconds = frameMs / 1000.0;
		if (State == Phase.Settling)
		{
			_phaseSeconds += seconds;
			if (_phaseSeconds >= SettleSeconds - 1e-9)
			{
				State = Phase.Measuring;
				_phaseSeconds = 0.0;
				_gcStart = gc;
			}

			return;
		}

		double average = _frameCount == 0 ? frameMs : _measuredMs / _frameCount;
		if (_frameCount >= 30 && frameMs > average * HitchFactor)
		{
			++_hitches;
		}

		_frames.Add(frameMs, gpuMs);
		_measuredMs += frameMs;
		_maxFrameMs = Math.Max(_maxFrameMs, frameMs);
		++_frameCount;
		_phaseSeconds += seconds;
		_gcEnd = gc;
		if (_phaseSeconds >= Route.Duration - 1e-9)
		{
			State = Phase.Finished;
		}
	}

	/// <summary>Ends the run early with <paramref name="reason"/>; no report. A finished run stays finished.</summary>
	public void Cancel(string reason)
	{
		if (State is Phase.Finished or Phase.Cancelled)
		{
			return;
		}

		State = Phase.Cancelled;
		CancelReason = reason ?? string.Empty;
	}

	/// <summary>
	/// The finished run's report. <paramref name="startedUtc"/> stamps it; <paramref name="settings"/> and
	/// <paramref name="machine"/> are the settings and hardware lines the report repeats (any order kept);
	/// <paramref name="gcPauses"/> the measured window's collection pauses in ms when known (their maximum
	/// is reported), <paramref name="gpuPasses"/> the GPU's slowest passes as (name, ms), when known.
	/// </summary>
	public Engine_BenchmarkReport Report(DateTime startedUtc,
		IReadOnlyList<KeyValuePair<string, string>> settings,
		IReadOnlyList<KeyValuePair<string, string>> machine,
		IReadOnlyList<double>? gcPauses = null,
		IReadOnlyList<KeyValuePair<string, double>>? gpuPasses = null)
	{
		if (State != Phase.Finished)
		{
			throw new InvalidOperationException("Only a finished run has a report.");
		}

		double maxPause = 0.0;
		if (gcPauses is not null)
		{
			foreach (double pause in gcPauses)
			{
				maxPause = Math.Max(maxPause, pause);
			}
		}

		double gpu = _frames.AverageGpuMs();
		return new Engine_BenchmarkReport
		{
			Title = Title,
			Route = Route.Name,
			StartedUtc = startedUtc,
			Seconds = _measuredMs / 1000.0,
			Frames = _frameCount,
			AverageFps = _frames.AverageFps(),
			OnePercentLowFps = _frames.OnePercentLowFps(),
			PointOnePercentLowFps = _frames.PointOnePercentLowFps(),
			AverageFrameMs = _frames.AverageMs(),
			MedianFrameMs = _frames.PercentileMs(50.0),
			P95FrameMs = _frames.PercentileMs(95.0),
			P99FrameMs = _frames.PercentileMs(99.0),
			MaxFrameMs = _maxFrameMs,
			Hitches = _hitches,
			AverageGpuMs = gpu,
			Gen0 = Math.Max(0, _gcEnd.Gen0 - _gcStart.Gen0),
			Gen1 = Math.Max(0, _gcEnd.Gen1 - _gcStart.Gen1),
			Gen2 = Math.Max(0, _gcEnd.Gen2 - _gcStart.Gen2),
			GcPauseMs = Math.Max(0.0, _gcEnd.PauseMs - _gcStart.PauseMs),
			GcMaxPauseMs = maxPause,
			AllocatedMB = Math.Max(0L, _gcEnd.AllocatedBytes - _gcStart.AllocatedBytes) / (1024.0 * 1024.0),
			Settings = settings ?? Array.Empty<KeyValuePair<string, string>>(),
			Machine = machine ?? Array.Empty<KeyValuePair<string, string>>(),
			GpuPasses = gpuPasses ?? Array.Empty<KeyValuePair<string, double>>(),
		};
	}

	/// <summary>The GC frame ring's frame the run began on (-1 when unknown), to read its collections back.</summary>
	public long GcStartFrame => _gcStartFrame;

	// ── The one run, shared by the game's driver, the camera code and the in-game row ──

	/// <summary>The run armed or in progress, or the last one finished or cancelled; null before any.</summary>
	public static Engine_Benchmark? Current { get; private set; }

	/// <summary>The last finished run's report, for the in-game row's description.</summary>
	public static Engine_BenchmarkReport? LastReport { get; set; }

	/// <summary>Where the last report was written (the JSON file), or empty.</summary>
	public static string LastReportPath { get; set; } = string.Empty;

	/// <summary>True while a run owns the camera.</summary>
	public static bool CameraOwned => Current is { Driving: true };

	/// <summary>
	/// Arms a run of <paramref name="route"/> for <paramref name="title"/>. False (nothing changes) when the
	/// title has no route or a run is already armed or going.
	/// </summary>
	public static bool Arm(Engine_BenchmarkRoute? route, string title)
	{
		if (route is null || Current is { State: Phase.Armed or Phase.Settling or Phase.Measuring })
		{
			return false;
		}

		Current = new Engine_Benchmark(route, title);
		return true;
	}

	/// <summary>The command-line flag the launcher's Benchmark button passes to the game.</summary>
	public const string CommandLineFlag = "--benchmark";

	/// <summary>True when <paramref name="arguments"/> hold <paramref name="flag"/> (<see cref="CommandLineFlag"/> by default) exactly.</summary>
	public static bool RequestedOnCommandLine(IReadOnlyList<string> arguments, string flag = CommandLineFlag)
	{
		foreach (string argument in arguments)
		{
			if (string.Equals(argument, flag, StringComparison.Ordinal))
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>The config keys the report repeats, in order.</summary>
	public static readonly string[] ReportedSettings =
	{
		"graphics_preset", "display_resolution", "window_mode", "vsync", "max_fps",
		"render_scaler", Engine_Rtx.RayReconstructionKey, Engine_Rtx.LatePostKey, Engine_Rtx.FrameGenerationKey, "fsr_quality", "render_scale_percent", "drs_enabled", "drs_target_fps", "drs_min_scale",
		"drs_max_scale", "taa", "screen_space_aa", "msaa", "anisotropic_filtering", "screen_space_ao",
		"sdfgi_enabled", "sdfgi_quality", "volumetric_fog", "shaft_quality", "sun_shadows", Engine_Rtx.SunShadowsKey,
		Engine_Rtx.LeafShadowsKey, Engine_Rtx.LampShadowsKey, Engine_Rtx.LightShaftsKey, Engine_Rtx.AmbientOcclusionKey,
		Engine_Rtx.BouncedLightKey, Engine_Rtx.ReflectionsKey, Engine_Rtx.WaterKey, "placed_light_shadows", "placed_shadow_limit",
		"water_quality", "hdr_output", "rendering_driver", "low_latency_mode",
	};

	/// <summary>The settings the report repeats: each of <see cref="ReportedSettings"/>'s saved value in <paramref name="config"/>, or "default".</summary>
	public static List<KeyValuePair<string, string>> SettingsFrom(IReadOnlyDictionary<string, string> config)
	{
		var settings = new List<KeyValuePair<string, string>>(ReportedSettings.Length);
		foreach (string key in ReportedSettings)
		{
			settings.Add(new(key, config.TryGetValue(key, out string? value) && value.Length > 0 ? value : "default"));
		}

		return settings;
	}

	/// <summary>Arms a run of the active title's route (<see cref="Engine_TitleGame.BenchmarkRoute"/>).</summary>
	public static bool ArmForActiveTitle() =>
		Arm(Engine_TitleGame.Active.BenchmarkRoute, Engine_Title.Active.Key);

	/// <summary>Forgets the shared run (tests; a session ending).</summary>
	public static void Reset()
	{
		Current = null;
		LastReport = null;
		LastReportPath = string.Empty;
	}
}
