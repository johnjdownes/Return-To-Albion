using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using Refii.Core;
using Refii.Text;

namespace Refii.Game;

/// <summary>
/// DRIVES THE BUILT-IN BENCHMARK IN THE GAME (9B-4 AAA-15). Arms a run from the launcher's
/// <c>--benchmark</c> (<see cref="Engine_Benchmark.CommandLineFlag"/>) start or the in-game Benchmark row, starts it once the world is up, unpaused and no
/// menu or Photo Mode is open (<see cref="ReadySeconds"/> in a row), feeds every frame to
/// <see cref="Engine_Benchmark"/>, and when the route ends writes the JSON and text report into
/// <c>benchmarks/</c> beside the logs and posts the result as a notice. The world's camera code places
/// the camera from <see cref="Engine_Benchmark.CameraTransform"/> while the run owns it.
/// </summary>
/// <remarks>
/// <para>A PAUSE ENDS THE RUN. Opening the menu, Photo Mode, a load screen or leaving the game cancels it
/// with a notice and no report: figures with a paused menu in them would describe nothing.</para>
/// <para>THE COMPARISON (<see cref="Engine_BenchmarkComparison.CommandLineFlag"/>) is the same run once per effect: every
/// run starts from the first one's camera, <see cref="ReadySeconds"/> after its settings were laid over the player's.
/// Those are given back when it ends, however it ends, and what was measured until then is written.</para>
/// <para>CHEAP WHEN IDLE: with no run armed, <see cref="_Process"/> is one null check. While measuring
/// it reads the GC's counters (plain reads, no allocation) once a frame.</para>
/// </remarks>
public partial class GameBenchmark : Node
{
	/// <summary>Seconds the world must stay ready before a run starts (lets the level settle after a load).</summary>
	public const double ReadySeconds = 5.0;

	private double _ready;
	private DateTime _startedUtc;
	private Engine_Benchmark? _reported;

	/// <summary>How far the player may stray between two runs of a comparison: farther off, other scenery is loaded.</summary>
	private const float MaxStray = 10f;

	private bool _compare;
	private Engine_BenchmarkComparison? _comparison;
	private Transform3D _anchor;
	private ulong _shownFrames;
	private Engine_Benchmark? _counting;

	/// <summary>Arms a run of the active title's route; false when the title has none or one is going.</summary>
	public static bool ArmForActiveTitle() => Engine_Benchmark.ArmForActiveTitle();

	public override void _Ready()
	{
		if (Engine_Benchmark.RequestedOnCommandLine(OS.GetCmdlineArgs()) ||
			Engine_Benchmark.RequestedOnCommandLine(OS.GetCmdlineUserArgs()))
		{
			GD.Print(ArmForActiveTitle()
				? "[benchmark] armed from the command line: it starts once the world is loaded"
				: "[benchmark] this title has no benchmark route");
		}
		else if (Engine_Benchmark.RequestedOnCommandLine(OS.GetCmdlineArgs(), Engine_BenchmarkComparison.CommandLineFlag) ||
			Engine_Benchmark.RequestedOnCommandLine(OS.GetCmdlineUserArgs(), Engine_BenchmarkComparison.CommandLineFlag))
		{
			_compare = ArmForActiveTitle();
			GD.Print(_compare
				? "[benchmark] comparison armed from the command line: it starts once the world is loaded"
				: "[benchmark] this title has no benchmark route");
		}
	}

	public override void _ExitTree() => _comparison?.Restore();

	public override void _Process(double delta)
	{
		if (Engine_Benchmark.Current is not { } run || ReferenceEquals(run, _reported))
		{
			return;
		}

		bool ready = WorldReady();
		switch (run.State)
		{
			case Engine_Benchmark.Phase.Armed:
				_ready = ready ? _ready + delta : 0.0;
				if (_ready >= ReadySeconds &&
					Engine_Views.Primary(GetViewport()?.GetCamera3D()) is { } camera && IsInstanceValid(camera))
				{
					_ready = 0.0;
					if (_compare && !ReadyToCompare(run, camera.GlobalTransform))
					{
						return;
					}

					_startedUtc = DateTime.UtcNow;
					run.Begin(_comparison is null ? camera.GlobalTransform : _anchor, Engine_GcFrames.LatestFrame);
					GD.Print($"[benchmark] started: route {run.Route.Name}, {run.Route.Duration:F0} s" +
						(_comparison?.Next is { } step ? $", {step.Name}" : string.Empty));
					if (_comparison is null)
					{
						Notice("REFII_BENCHMARK_STARTED_TEXT");
					}
				}

				return;

			case Engine_Benchmark.Phase.Settling:
			case Engine_Benchmark.Phase.Measuring:
				if (!ready)
				{
					run.Cancel("the game was paused or left the world");
					return;
				}

				run.Tick(delta * 1000.0, GpuMs(), Engine_Benchmark.GcCounters.Now());
				if (run.State == Engine_Benchmark.Phase.Measuring && !ReferenceEquals(run, _counting))
				{
					_counting = run;
					_shownFrames = Engine_Rtx.DisplayedFrames;
				}

				return;

			case Engine_Benchmark.Phase.Finished:
				_reported = run;
				Finish(run);
				return;

			case Engine_Benchmark.Phase.Cancelled:
				_reported = run;
				GD.Print($"[benchmark] cancelled: {run.CancelReason}");
				if (_comparison is { } comparison)
				{
					EndComparison(comparison);
				}
				else
				{
					Notice("REFII_BENCHMARK_CANCELLED_TEXT");
				}

				return;
		}
	}

	/// <summary>The world is up and nothing is paused or covering it.</summary>
	private static bool WorldReady() =>
		Refii.Host.HostBridge.IsInGame && GameWorld.HasActiveWorld && !GameWorld.CoverHeld &&
		GameSession.Current is { Paused: false } && !GamePhotoMode.Active &&
		!Refii.Ui.Engine_UiHostOptionsPage.Open;

	/// <summary>The renderer's own sum of its passes where it times them, else what the whole view took; NaN when neither is known.</summary>
	private double GpuMs()
	{
		if (Engine_GpuPasses.Available)
		{
			return Engine_GpuPasses.LastTotalMs;
		}

		return GetViewport() is { } viewport && Engine_RenderStats.Of(viewport).GpuMs is > 0.0 and var ms ? ms : double.NaN;
	}

	/// <summary>
	/// Plans the comparison when its first run is due and lays that run's settings over the player's, so the run waits
	/// another <see cref="ReadySeconds"/>. True once the run can start.
	/// </summary>
	private bool ReadyToCompare(Engine_Benchmark run, Transform3D camera)
	{
		if (_comparison is null)
		{
			IReadOnlyDictionary<string, string> config = Engine_RefiiConfig.Read(out _);
			var planned = Engine_BenchmarkComparison.Plan(
				key => Engine_RefiiConfig.String(config, key, Launcher.Core.RuntimeCVarSet.DefaultOf(key)), Engine_Rtx.AbilitiesNow());
			foreach (KeyValuePair<string, string> skip in planned.Skipped)
			{
				GD.Print($"[benchmark] {skip.Key} is left out: {skip.Value}");
			}

			if (planned.Steps.Count == 0)
			{
				_compare = false;
				_reported = run;
				run.Cancel("no ray tracing effect can run");
				Notice("REFII_BENCHMARK_COMPARE_NONE_TEXT");
				return false;
			}

			_comparison = planned;
			_anchor = camera;
			Prepare(planned);
			return false;
		}

		if (camera.Origin.DistanceTo(_anchor.Origin) > MaxStray)
		{
			run.Cancel("the hero has left the place the first run started from");
			return false;
		}

		return true;
	}

	/// <summary>Lays the next run's settings over the player's and says which run it is.</summary>
	private static void Prepare(Engine_BenchmarkComparison comparison)
	{
		if (comparison.Next is not { } step)
		{
			return;
		}

		comparison.ApplyNext();
		string value = step.ValueKey.StartsWith("REFII_", StringComparison.Ordinal) ? Engine_OwnWords.Say(step.ValueKey) : step.ValueKey;
		Refii.Ui.Engine_UiNotices.Post(0, 0, Engine_OwnWords.Say("REFII_BENCHMARK"),
			$"{comparison.Results.Count + 1}/{comparison.Steps.Count}: {Engine_OwnWords.Say(step.LabelKey)}" +
			(value.Length == 0 ? string.Empty : $" ({value})"), 4f);
	}

	/// <summary>Gives the player's settings back and writes the table, if there is anything to compare.</summary>
	private void EndComparison(Engine_BenchmarkComparison comparison)
	{
		_compare = false;
		_comparison = null;
		comparison.Restore();
		if (comparison.Results.Count < 2)
		{
			Notice("REFII_BENCHMARK_CANCELLED_TEXT");
			return;
		}

		try
		{
			string path = comparison.Write(System.IO.Path.Combine(Engine_AppRoot.Path, Engine_BenchmarkReport.FolderName));
			GD.Print($"[benchmark] comparison written to {path}\n{comparison.ToText()}");
			Notice(comparison.Next is null ? "REFII_BENCHMARK_COMPARED_TEXT" : "REFII_BENCHMARK_COMPARE_STOPPED_TEXT");
		}
		catch (Exception exception)
		{
			GD.PushWarning($"[benchmark] the comparison could not be written: {exception.Message}");
			Notice("REFII_BENCHMARK_CANCELLED_TEXT");
		}
	}

	private void Finish(Engine_Benchmark run)
	{
		var pauses = new List<double>();
		if (run.GcStartFrame >= 0)
		{
			foreach (Engine_GcFrames.Collection collection in Engine_GcFrames.CollectionsSince(run.GcStartFrame))
			{
				pauses.Add(collection.PauseMs);
			}
		}

		Engine_BenchmarkReport report = run.Report(_startedUtc, Engine_Benchmark.SettingsFrom(Engine_RefiiConfig.Read(out _)), Machine(), pauses);
		if (_comparison is { } comparison)
		{
			ulong shown = Engine_Rtx.DisplayedFrames;
			comparison.Add(report, Engine_Rtx.GeneratedFrames > 0 && shown > _shownFrames && report.Seconds > 0.0
				? (shown - _shownFrames) / report.Seconds : 0.0);
			if (comparison.Next is not null && ArmForActiveTitle())
			{
				Prepare(comparison);
			}
			else
			{
				EndComparison(comparison);
			}

			return;
		}

		Engine_Benchmark.LastReport = report;
		try
		{
			string path = report.Write(System.IO.Path.Combine(Engine_AppRoot.Path, Engine_BenchmarkReport.FolderName));
			Engine_Benchmark.LastReportPath = path;
			GD.Print($"[benchmark] finished: {report.AverageFps:F1} FPS average, {report.OnePercentLowFps:F1} " +
				$"1% low, {report.Frames} frames; report {path}");
		}
		catch (Exception exception)
		{
			GD.PushWarning($"[benchmark] the report could not be written: {exception.Message}");
		}

		Refii.Ui.Engine_UiNotices.Post(0, 0, Engine_OwnWords.Say("REFII_BENCHMARK"),
			Engine_OwnWords.Say("REFII_BENCHMARK_DONE_TEXT",
				report.AverageFps.ToString("F0", CultureInfo.InvariantCulture),
				report.OnePercentLowFps.ToString("F0", CultureInfo.InvariantCulture)), 8f);
	}

	private static void Notice(string key) =>
		Refii.Ui.Engine_UiNotices.Post(0, 0, Engine_OwnWords.Say("REFII_BENCHMARK"), Engine_OwnWords.Say(key), 4f);

	private List<KeyValuePair<string, string>> Machine()
	{
		Vector2I size = GetViewport() is { } viewport ? (Vector2I)viewport.GetVisibleRect().Size : Vector2I.Zero;
		GpuMemoryInfo gpu = Engine_GpuMemory.Current;
		return new List<KeyValuePair<string, string>>
		{
			new("os", $"{OS.GetName()} {OS.GetVersion()}"),
			new("cpu", OS.GetProcessorName()),
			new("cpu_threads", OS.GetProcessorCount().ToString(CultureInfo.InvariantCulture)),
			new("gpu", RenderingServer.GetVideoAdapterName()),
			new("gpu_vendor", RenderingServer.GetVideoAdapterVendor()),
			new("gpu_api", RenderingServer.GetVideoAdapterApiVersion()),
			new("vram", Engine_GpuMemory.Describe(gpu)),
			new("renderer", Engine_Platform.IsMobileRenderer ? "mobile" : "forward_plus"),
			new("window", $"{size.X}x{size.Y}"),
		};
	}
}
