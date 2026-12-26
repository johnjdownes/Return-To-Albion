using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using Refii.Launcher.Core;

namespace Refii.Core;

/// <summary>
/// WHAT EACH RAY TRACING EFFECT COSTS: the built-in benchmark's route flown once with everything off, once per effect,
/// once with all of them, then with DLSS and frame generation if the player uses them, and once more with everything
/// off. The result is one table in <c>benchmarks/</c>. <c>GameBenchmark</c> flies the runs; this is the plan and the sums.
/// </summary>
/// <remarks>
/// <para>THE PLAYER'S FILE IS NOT TOUCHED: each run's settings are only laid over it in memory
/// (<see cref="Engine_RefiiConfig.SetTemporary"/>). V-Sync, the frame limit and dynamic resolution are off in every run,
/// since each of them would hide a cost.</para>
/// <para>THE LAST RUN REPEATS THE FIRST, because the game's day goes on meanwhile: how far those two are apart is how far
/// any other two can be apart without meaning anything.</para>
/// </remarks>
public sealed class Engine_BenchmarkComparison
{
	/// <summary>The JSON layout's version.</summary>
	public const int FormatVersion = 1;

	/// <summary>The command-line flag the launcher's comparison button passes to the game.</summary>
	public const string CommandLineFlag = "--benchmark-compare";

	/// <summary>One run: its name in the table, the words of the notice (an <c>Engine_OwnWords</c> key and an optional value), and the settings it lays over the player's.</summary>
	public sealed record Step(string Name, string LabelKey, string ValueKey, IReadOnlyDictionary<string, string> Settings);

	/// <summary>One finished run.</summary>
	/// <param name="ShownFps">Frames shown each second, generated ones too.</param>
	public sealed record Result(Step Step, Engine_BenchmarkReport Report, double ShownFps);

	/// <summary>What the game can do now, as the plan needs it.</summary>
	/// <param name="SunRays">The engine's word on the sun's rays; "on" when they run.</param>
	/// <param name="SceneRays">The engine's word on all other rays.</param>
	/// <param name="Dlss">Whether DLSS runs when asked.</param>
	/// <param name="Fsr4">Whether FSR 4 runs when asked.</param>
	/// <param name="GeneratedFramesMax">The most frames the card puts between two drawn ones.</param>
	/// <param name="RayReconstruction">Whether Ray Reconstruction runs when asked.</param>
	public readonly record struct Abilities(string SunRays, string SceneRays, bool Dlss, bool Fsr4, int GeneratedFramesMax, bool RayReconstruction = false);

	private const string PresetWords = "REFII_SET_RAY_TRACING_PRESET";
	private readonly List<Result> _results = new();
	private Dictionary<string, string>? _temporary;

	private Engine_BenchmarkComparison(List<Step> steps, List<KeyValuePair<string, string>> skipped)
	{
		Steps = steps;
		Skipped = skipped;
	}

	/// <summary>The runs, in order. Empty when no effect can run.</summary>
	public IReadOnlyList<Step> Steps { get; }

	/// <summary>The effects left out, each with the reason.</summary>
	public IReadOnlyList<KeyValuePair<string, string>> Skipped { get; }

	/// <summary>The finished runs.</summary>
	public IReadOnlyList<Result> Results => _results;

	/// <summary>The run to fly now, or null once all are done.</summary>
	public Step? Next => _results.Count < Steps.Count ? Steps[_results.Count] : null;

	/// <summary>Plans the runs from the player's own settings: an effect that is off is measured at Medium. Pure.</summary>
	/// <param name="value">The player's value of a setting, by its key.</param>
	/// <param name="can">What runs on this computer.</param>
	public static Engine_BenchmarkComparison Plan(Func<string, string> value, Abilities can)
	{
		// DLSS or FSR 4 gets a run of its own, after the others with FSR 2.2.
		string scaler = value("render_scaler").Trim().Trim('"').ToLowerInvariant();
		bool usesScaler = Engine_Rtx.NeedsLaunchSwitch("render_scaler", scaler);
		string scalerName = scaler == Engine_Rtx.Fsr4Scaler ? "FSR 4" : "DLSS";
		bool usesFrames = Engine_Rtx.NeedsLaunchSwitch(Engine_Rtx.FrameGenerationKey, value(Engine_Rtx.FrameGenerationKey));
		var none = new Dictionary<string, string>(RayTracingPresets.Values(RayTracingPresets.Off)!, StringComparer.Ordinal)
		{
			["vsync_mode"] = "off",
			["max_fps"] = "0",
			[Engine_DynamicResolution.EnabledKey] = "false",
			[Engine_Rtx.FrameGenerationKey] = "off",
		};
		if (usesScaler)
		{
			none["render_scaler"] = "fsr2";
			none[Engine_Rtx.RayReconstructionKey] = "false";
		}

		Dictionary<string, string> With(IReadOnlyDictionary<string, string> under, params (string Key, string Value)[] more)
		{
			var settings = new Dictionary<string, string>(under, StringComparer.Ordinal);
			foreach ((string key, string wanted) in more)
			{
				settings[key] = wanted;
			}

			return settings;
		}

		string Chosen(string key) => Engine_Rtx.NeedsLaunchSwitch(key, value(key)) ? value(key).Trim().Trim('"').ToLowerInvariant()
			: key is Engine_Rtx.LeafShadowsKey or Engine_Rtx.LightShaftsKey or Engine_Rtx.WaterKey ? "true" : "medium";

		var steps = new List<Step> { new("No ray tracing", PresetWords, "REFII_SET_VALUE_OFF", none) };
		var skipped = new List<KeyValuePair<string, string>>();
		var all = new Dictionary<string, string>(none, StringComparer.Ordinal);
		int effects = 0;
		foreach (string key in Engine_Rtx.RayTracingKeys)
		{
			string name = SettingConflictRules.LabelOf(key);
			string wanted = Chosen(key);
			// Leaves only show in the sun's traced shadows, so that run has both.
			string sun = Chosen(Engine_Rtx.SunShadowsKey);
			(string, string)[] settings = key == Engine_Rtx.LeafShadowsKey
				? new[] { (Engine_Rtx.SunShadowsKey, sun), (key, wanted) }
				: new[] { (key, wanted) };
			string engine = key == Engine_Rtx.SunShadowsKey || key == Engine_Rtx.LeafShadowsKey && can.SunRays != Engine_Rtx.Running
				? can.SunRays : can.SceneRays;
			string missing = Engine_Rtx.DescribeNeeds(key, asked => key == Engine_Rtx.LeafShadowsKey && asked == Engine_Rtx.SunShadowsKey ? sun : value(asked));
			if (missing.Length == 0 && key == Engine_Rtx.LeafShadowsKey)
			{
				missing = Engine_Rtx.DescribeNeeds(Engine_Rtx.SunShadowsKey, value); // Without the sun's own shadows its leaves have none.
			}

			if (engine != Engine_Rtx.Running || missing.Length != 0)
			{
				skipped.Add(new(name, engine != Engine_Rtx.Running ? engine : missing));
				continue;
			}

			string shown = SettingConflictRules.FormatValue(key, wanted);
			steps.Add(new(key == Engine_Rtx.LeafShadowsKey ? $"{name} + sun ({sun})" : wanted == "true" ? name : $"{name} ({shown})",
				WordsOf(key), string.Empty, With(none, settings)));
			all[key] = wanted;
			++effects;
		}

		if (effects == 0)
		{
			return new(new List<Step>(), skipped);
		}

		string together = "All of these together";
		if (effects > 1)
		{
			steps.Add(new(together, PresetWords, string.Empty, all));
		}
		else
		{
			together = steps[^1].Name;
		}

		if (usesScaler && !(scaler == Engine_Rtx.Fsr4Scaler ? can.Fsr4 : can.Dlss))
		{
			skipped.Add(new(scalerName, "does not run here"));
		}
		else if (usesScaler)
		{
			all = With(all, ("render_scaler", scaler));
			together += " + " + scalerName;
			steps.Add(new(together, "REFII_SET_RENDER_SCALER", string.Empty, all));
		}

		// It cleans up the rays' work, so it is only worth a run with all of them.
		bool reconstructs = scaler == Engine_Rtx.DlssScaler && Engine_Rtx.NeedsLaunchSwitch(Engine_Rtx.RayReconstructionKey, value(Engine_Rtx.RayReconstructionKey));
		if (reconstructs && !(can.Dlss && can.RayReconstruction))
		{
			skipped.Add(new("Ray Reconstruction", "does not run here"));
		}
		else if (reconstructs)
		{
			all = With(all, (Engine_Rtx.RayReconstructionKey, "true"));
			together += " + Ray Reconstruction";
			steps.Add(new(together, WordsOf(Engine_Rtx.RayReconstructionKey), string.Empty, all));
		}

		if (usesFrames && can.GeneratedFramesMax < 1)
		{
			skipped.Add(new("Frame Generation", "does not run here"));
		}
		else if (usesFrames)
		{
			for (int frames = 1; frames <= Math.Min(3, can.GeneratedFramesMax); ++frames)
			{
				string times = $"{frames + 1}x";
				steps.Add(new($"{together} + {times} frames", WordsOf(Engine_Rtx.FrameGenerationKey), times,
					With(all, (Engine_Rtx.FrameGenerationKey, times))));
			}
		}

		steps.Add(steps[0] with { Name = "No ray tracing, again" });
		return new(steps, skipped);
	}

	/// <summary>The in-game settings page's words for <paramref name="key"/>.</summary>
	private static string WordsOf(string key) => "REFII_SET_" + key.ToUpperInvariant();

	/// <summary>Lays the next run's settings over the player's. Call before the run is started.</summary>
	public void ApplyNext()
	{
		if (Next is { } step)
		{
			_temporary = new Dictionary<string, string>(step.Settings, StringComparer.Ordinal);
			Engine_RefiiConfig.SetTemporary(_temporary);
		}
	}

	/// <summary>Gives the player's own settings back. Harmless when none were laid over.</summary>
	public void Restore()
	{
		if (_temporary is not null)
		{
			_temporary = null;
			Engine_RefiiConfig.SetTemporary(null);
		}
	}

	/// <summary>Takes the finished run of <see cref="Next"/>.</summary>
	/// <param name="shownFps">Frames shown each second, or 0 when the engine did not count them.</param>
	public void Add(Engine_BenchmarkReport report, double shownFps)
	{
		if (Next is { } step)
		{
			_results.Add(new(step, report, shownFps > 0.0 ? shownFps : report.AverageFps));
		}
	}

	/// <summary>The frame time without ray tracing: the mean of the runs that had none. NaN before the first.</summary>
	public double BaselineMs
	{
		get
		{
			double sum = 0.0;
			int runs = 0;
			foreach (Result result in _results)
			{
				if (ReferenceEquals(result.Step.Settings, Steps[0].Settings))
				{
					sum += result.Report.AverageFrameMs;
					++runs;
				}
			}

			return runs == 0 ? double.NaN : sum / runs;
		}
	}

	/// <summary>The table as a short English text page.</summary>
	public string ToText()
	{
		if (_results.Count == 0)
		{
			return string.Empty;
		}

		Engine_BenchmarkReport first = _results[0].Report;
		double baseline = BaselineMs;
		int width = 24;
		foreach (Result result in _results)
		{
			width = Math.Max(width, result.Step.Name.Length + 2);
		}

		var text = new StringBuilder();
		text.Append("Refii ray tracing comparison: ").Append(first.Title).Append(", route \"").Append(first.Route).Append("\"\n");
		text.Append("Started ").Append(first.StartedUtc.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))
			.Append(" UTC. Every line is one ").Append(F(first.Seconds, 0)).Append(" s flight of the same route.\n");
		if (_results.Count < Steps.Count)
		{
			text.Append("Stopped after ").Append(_results.Count.ToString(CultureInfo.InvariantCulture)).Append(" of ")
				.Append(Steps.Count.ToString(CultureInfo.InvariantCulture)).Append(" runs.\n");
		}

		text.Append('\n').Append(string.Empty.PadRight(width));
		foreach (string heading in new[] { "FPS", "1% low", "Shown", "Frame ms", "GPU ms", "Cost ms", "FPS +/-" })
		{
			text.Append(heading.PadLeft(10));
		}

		text.Append('\n');
		foreach (Result result in _results)
		{
			Engine_BenchmarkReport report = result.Report;
			bool isBaseline = ReferenceEquals(result.Step.Settings, Steps[0].Settings);
			text.Append(result.Step.Name.PadRight(width))
				.Append(F(report.AverageFps, 1).PadLeft(10))
				.Append(F(report.OnePercentLowFps, 1).PadLeft(10))
				.Append(F(result.ShownFps, 1).PadLeft(10))
				.Append(F(report.AverageFrameMs, 2).PadLeft(10))
				.Append(F(report.AverageGpuMs, 2).PadLeft(10))
				.Append((isBaseline ? "-" : Signed(report.AverageFrameMs - baseline, 2)).PadLeft(10))
				.Append((isBaseline ? "-" : Signed((baseline / report.AverageFrameMs - 1.0) * 100.0, 0) + "%").PadLeft(10))
				.Append('\n');
		}

		text.Append("\nFPS counts drawn frames, Shown counts generated ones too. Cost is the time added to each frame.\n");
		double drift = DriftMs;
		text.Append(double.IsFinite(drift)
			? $"The two runs without ray tracing were {F(drift, 2)} ms apart: a cost smaller than that says nothing.\n"
			: "The run without ray tracing was not repeated, so it is not known how much two equal runs differ.\n");
		if (Skipped.Count != 0)
		{
			text.Append("\nNot measured\n");
			foreach (KeyValuePair<string, string> skip in Skipped)
			{
				text.Append("  ").Append(skip.Key).Append(": ").Append(skip.Value).Append('\n');
			}
		}

		Engine_BenchmarkReport.Section(text, "Settings of the first run", first.Settings);
		Engine_BenchmarkReport.Section(text, "Machine", first.Machine);
		return text.ToString();
	}

	/// <summary>How far the first and the last run, which are the same, are apart; NaN until both are there.</summary>
	public double DriftMs => _results.Count > 1 && ReferenceEquals(_results[^1].Step.Settings, Steps[0].Settings)
		? Math.Abs(_results[^1].Report.AverageFrameMs - _results[0].Report.AverageFrameMs)
		: double.NaN;

	/// <summary>The same as JSON, with each run's settings.</summary>
	public string ToJson()
	{
		using var stream = new MemoryStream();
		using (var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
		{
			json.WriteStartObject();
			json.WriteNumber("format", FormatVersion);
			json.WriteBoolean("complete", _results.Count == Steps.Count);
			if (_results.Count != 0)
			{
				Engine_BenchmarkReport first = _results[0].Report;
				json.WriteString("title", first.Title);
				json.WriteString("route", first.Route);
				json.WriteString("started_utc", first.StartedUtc.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture));
				Engine_BenchmarkReport.Pairs(json, "settings", first.Settings);
				Engine_BenchmarkReport.Pairs(json, "machine", first.Machine);
			}

			double baseline = BaselineMs;
			Engine_BenchmarkReport.Number(json, "baseline_frame_ms", baseline);
			Engine_BenchmarkReport.Number(json, "baseline_drift_ms", DriftMs);
			json.WriteStartArray("runs");
			foreach (Result result in _results)
			{
				json.WriteStartObject();
				json.WriteString("name", result.Step.Name);
				Engine_BenchmarkReport.Number(json, "fps", result.Report.AverageFps);
				Engine_BenchmarkReport.Number(json, "fps_low_1_percent", result.Report.OnePercentLowFps);
				Engine_BenchmarkReport.Number(json, "fps_shown", result.ShownFps);
				Engine_BenchmarkReport.Number(json, "frame_ms", result.Report.AverageFrameMs);
				Engine_BenchmarkReport.Number(json, "gpu_ms", result.Report.AverageGpuMs);
				Engine_BenchmarkReport.Number(json, "cost_ms", result.Report.AverageFrameMs - baseline);
				Engine_BenchmarkReport.Pairs(json, "changed", new List<KeyValuePair<string, string>>(result.Step.Settings));
				json.WriteEndObject();
			}

			json.WriteEndArray();
			Engine_BenchmarkReport.Pairs(json, "not_measured", Skipped);
			json.WriteEndObject();
		}

		return Encoding.UTF8.GetString(stream.ToArray());
	}

	/// <summary>Writes both files into <paramref name="directory"/> and answers the text file's path.</summary>
	public string Write(string directory) => _results.Count == 0
		? throw new InvalidOperationException("Nothing was measured.")
		: Path.ChangeExtension(
			Engine_BenchmarkReport.WriteFiles(directory, _results[0].Report.FileStem + "-comparison", ToJson(), ToText()), ".txt");

	private static string F(double value, int decimals) => Engine_BenchmarkReport.F(value, decimals);

	private static string Signed(double value, int decimals) => (value > 0.0 ? "+" : string.Empty) + F(value, decimals);
}
