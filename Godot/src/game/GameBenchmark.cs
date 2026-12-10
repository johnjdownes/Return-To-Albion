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
	}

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
					_startedUtc = DateTime.UtcNow;
					run.Begin(camera.GlobalTransform, Engine_GcFrames.LatestFrame);
					GD.Print($"[benchmark] started: route {run.Route.Name}, {run.Route.Duration:F0} s");
					Notice("REFII_BENCHMARK_STARTED_TEXT");
				}

				return;

			case Engine_Benchmark.Phase.Settling:
			case Engine_Benchmark.Phase.Measuring:
				if (!ready)
				{
					run.Cancel("the game was paused or left the world");
					return;
				}

				run.Tick(delta * 1000.0, Engine_GpuPasses.Available ? Engine_GpuPasses.LastTotalMs : double.NaN,
					Engine_Benchmark.GcCounters.Now());
				return;

			case Engine_Benchmark.Phase.Finished:
				_reported = run;
				Finish(run);
				return;

			case Engine_Benchmark.Phase.Cancelled:
				_reported = run;
				GD.Print($"[benchmark] cancelled: {run.CancelReason}");
				Notice("REFII_BENCHMARK_CANCELLED_TEXT");
				return;
		}
	}

	/// <summary>The world is up and nothing is paused or covering it.</summary>
	private static bool WorldReady() =>
		Refii.Host.HostBridge.IsInGame && GameWorld.HasActiveWorld && !GameWorld.CoverHeld &&
		GameSession.Current is { Paused: false } && !GamePhotoMode.Active &&
		!Refii.Ui.Engine_UiHostOptionsPage.Open;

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
