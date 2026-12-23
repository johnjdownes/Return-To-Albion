using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;

namespace Refii.Core;

/// <summary>
/// ONE BENCHMARK RUN'S RESULT (9B-4 AAA-15), and its two files in <c>benchmarks/</c>: a JSON document for
/// tools and comparisons (<see cref="ToJson"/>, format <see cref="FormatVersion"/>) and a short text page a
/// person reads (<see cref="ToText"/>). Both carry the same figures: frame rate (average, 1% and 0.1%
/// lows, as PresentMon and CapFrameX define them), frame times, hitches, GPU time, the garbage collector's
/// collections, pauses and allocations over the measured window, and the settings and hardware it ran on.
/// </summary>
/// <remarks>
/// <para>WRITTEN BY HAND WITH <see cref="Utf8JsonWriter"/>, not by reflection: the order of the fields is
/// the format, numbers are invariant-culture, and nothing depends on trimming-sensitive serializers.</para>
/// <para>Numbers that are not known (no GPU timestamps on this renderer) are written as JSON null and as
/// "n/a" in the text, never as 0, which would read as infinitely fast.</para>
/// </remarks>
public sealed record Engine_BenchmarkReport
{
	/// <summary>The JSON layout's version; bump it when a field changes meaning or goes.</summary>
	public const int FormatVersion = 1;

	/// <summary>The folder name under the app's root.</summary>
	public const string FolderName = "benchmarks";

	public string Title { get; init; } = string.Empty;
	public string Route { get; init; } = string.Empty;
	public DateTime StartedUtc { get; init; }
	public double Seconds { get; init; }
	public long Frames { get; init; }
	public double AverageFps { get; init; }
	public double OnePercentLowFps { get; init; }
	public double PointOnePercentLowFps { get; init; }
	public double AverageFrameMs { get; init; }
	public double MedianFrameMs { get; init; }
	public double P95FrameMs { get; init; }
	public double P99FrameMs { get; init; }
	public double MaxFrameMs { get; init; }

	/// <summary>Frames over <see cref="Engine_Benchmark.HitchFactor"/> times the running average.</summary>
	public int Hitches { get; init; }

	/// <summary>Average GPU time per frame in ms; NaN when the renderer gave none.</summary>
	public double AverageGpuMs { get; init; } = double.NaN;

	public int Gen0 { get; init; }
	public int Gen1 { get; init; }
	public int Gen2 { get; init; }
	public double GcPauseMs { get; init; }
	public double GcMaxPauseMs { get; init; }
	public double AllocatedMB { get; init; }

	/// <summary>The settings the run used, in the order to print.</summary>
	public IReadOnlyList<KeyValuePair<string, string>> Settings { get; init; } = Array.Empty<KeyValuePair<string, string>>();

	/// <summary>The machine: OS, CPU, GPU, VRAM, driver.</summary>
	public IReadOnlyList<KeyValuePair<string, string>> Machine { get; init; } = Array.Empty<KeyValuePair<string, string>>();

	/// <summary>The GPU's slowest passes (name, average ms), when the renderer times them.</summary>
	public IReadOnlyList<KeyValuePair<string, double>> GpuPasses { get; init; } = Array.Empty<KeyValuePair<string, double>>();

	/// <summary>The files' shared name: title, then the start time in UTC to the second (sorts by time).</summary>
	public string FileStem =>
		$"{Sanitise(Title)}-{StartedUtc.ToUniversalTime().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}";

	/// <summary>The report as JSON (indented, UTF-8).</summary>
	public string ToJson()
	{
		using var stream = new MemoryStream();
		using (var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
		{
			json.WriteStartObject();
			json.WriteNumber("format", FormatVersion);
			json.WriteString("title", Title);
			json.WriteString("route", Route);
			json.WriteString("started_utc", StartedUtc.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture));
			Number(json, "seconds", Seconds);
			json.WriteNumber("frames", Frames);

			json.WriteStartObject("fps");
			Number(json, "average", AverageFps);
			Number(json, "low_1_percent", OnePercentLowFps);
			Number(json, "low_0_1_percent", PointOnePercentLowFps);
			json.WriteEndObject();

			json.WriteStartObject("frame_ms");
			Number(json, "average", AverageFrameMs);
			Number(json, "median", MedianFrameMs);
			Number(json, "p95", P95FrameMs);
			Number(json, "p99", P99FrameMs);
			Number(json, "max", MaxFrameMs);
			json.WriteEndObject();
			json.WriteNumber("hitches", Hitches);

			json.WriteStartObject("gpu");
			Number(json, "average_ms", AverageGpuMs);
			json.WriteStartArray("passes");
			foreach (KeyValuePair<string, double> pass in GpuPasses)
			{
				json.WriteStartObject();
				json.WriteString("name", pass.Key);
				Number(json, "ms", pass.Value);
				json.WriteEndObject();
			}

			json.WriteEndArray();
			json.WriteEndObject();

			json.WriteStartObject("gc");
			json.WriteNumber("gen0", Gen0);
			json.WriteNumber("gen1", Gen1);
			json.WriteNumber("gen2", Gen2);
			Number(json, "pause_ms_total", GcPauseMs);
			Number(json, "pause_ms_max", GcMaxPauseMs);
			Number(json, "allocated_mb", AllocatedMB);
			json.WriteEndObject();

			Pairs(json, "settings", Settings);
			Pairs(json, "machine", Machine);
			json.WriteEndObject();
		}

		return Encoding.UTF8.GetString(stream.ToArray());
	}

	/// <summary>The report as a short English text page (a developer figure sheet, like the overlay's readout).</summary>
	public string ToText()
	{
		var text = new StringBuilder();
		text.Append("Refii benchmark — ").Append(Title).Append(", route \"").Append(Route).Append("\"\n");
		text.Append("Started ").Append(StartedUtc.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))
			.Append(" UTC, ").Append(F(Seconds, 1)).Append(" s, ").Append(Frames.ToString(CultureInfo.InvariantCulture))
			.Append(" frames\n\n");
		text.Append("Frame rate   average ").Append(F(AverageFps, 1)).Append("   1% low ").Append(F(OnePercentLowFps, 1))
			.Append("   0.1% low ").Append(F(PointOnePercentLowFps, 1)).Append(" FPS\n");
		text.Append("Frame time   average ").Append(F(AverageFrameMs, 2)).Append("   median ").Append(F(MedianFrameMs, 2))
			.Append("   95% ").Append(F(P95FrameMs, 2)).Append("   99% ").Append(F(P99FrameMs, 2))
			.Append("   max ").Append(F(MaxFrameMs, 2)).Append(" ms\n");
		text.Append("Hitches      ").Append(Hitches.ToString(CultureInfo.InvariantCulture))
			.Append(" (frames over ").Append(F(Engine_Benchmark.HitchFactor, 1)).Append("x the average)\n");
		text.Append("GPU          average ").Append(F(AverageGpuMs, 2)).Append(" ms\n");
		text.Append("GC           gen0 ").Append(Gen0.ToString(CultureInfo.InvariantCulture))
			.Append("   gen1 ").Append(Gen1.ToString(CultureInfo.InvariantCulture))
			.Append("   gen2 ").Append(Gen2.ToString(CultureInfo.InvariantCulture))
			.Append("   pauses ").Append(F(GcPauseMs, 1)).Append(" ms (longest ").Append(F(GcMaxPauseMs, 1))
			.Append(" ms)   allocated ").Append(F(AllocatedMB, 1)).Append(" MB\n");

		if (GpuPasses.Count > 0)
		{
			text.Append("\nSlowest GPU passes\n");
			foreach (KeyValuePair<string, double> pass in GpuPasses)
			{
				text.Append("  ").Append(pass.Key).Append("  ").Append(F(pass.Value, 2)).Append(" ms\n");
			}
		}

		Section(text, "Settings", Settings);
		Section(text, "Machine", Machine);
		return text.ToString();
	}

	/// <summary>
	/// Writes <c>&lt;stem&gt;.json</c> and <c>&lt;stem&gt;.txt</c> into <paramref name="directory"/> (made if
	/// missing) and answers the JSON file's path. A name already taken (two runs in one second) gets a
	/// counter rather than overwriting the earlier report.
	/// </summary>
	public string Write(string directory) => WriteFiles(directory, FileStem, ToJson(), ToText());

	/// <summary>Writes a report's two files as <see cref="Write"/> describes and answers the JSON file's path.</summary>
	internal static string WriteFiles(string directory, string stem, string jsonText, string pageText)
	{
		Directory.CreateDirectory(directory);
		string json = Path.Combine(directory, stem + ".json");
		for (int n = 2; File.Exists(json) || File.Exists(Path.ChangeExtension(json, ".txt")); ++n)
		{
			json = Path.Combine(directory, $"{stem}-{n.ToString(CultureInfo.InvariantCulture)}.json");
		}

		File.WriteAllText(json, jsonText, new UTF8Encoding(false));
		File.WriteAllText(Path.ChangeExtension(json, ".txt"), pageText, new UTF8Encoding(false));
		return json;
	}

	/// <summary>A number to three decimals, or null when it is not known.</summary>
	internal static void Number(Utf8JsonWriter json, string name, double value)
	{
		if (double.IsFinite(value))
		{
			json.WriteNumber(name, Math.Round(value, 3));
		}
		else
		{
			json.WriteNull(name);
		}
	}

	/// <summary>An object of strings, in the order given.</summary>
	internal static void Pairs(Utf8JsonWriter json, string name, IReadOnlyList<KeyValuePair<string, string>> pairs)
	{
		json.WriteStartObject(name);
		foreach (KeyValuePair<string, string> pair in pairs)
		{
			json.WriteString(pair.Key, pair.Value);
		}

		json.WriteEndObject();
	}

	/// <summary>A heading and its "key = value" lines; nothing when there are none.</summary>
	internal static void Section(StringBuilder text, string heading, IReadOnlyList<KeyValuePair<string, string>> pairs)
	{
		if (pairs.Count == 0)
		{
			return;
		}

		text.Append('\n').Append(heading).Append('\n');
		foreach (KeyValuePair<string, string> pair in pairs)
		{
			text.Append("  ").Append(pair.Key).Append(" = ").Append(pair.Value).Append('\n');
		}
	}

	/// <summary>A number for the text page, "n/a" when it is not known.</summary>
	internal static string F(double value, int decimals) =>
		double.IsFinite(value) ? value.ToString("F" + decimals.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture) : "n/a";

	private static string Sanitise(string text)
	{
		var clean = new StringBuilder(text.Length);
		foreach (char c in text)
		{
			clean.Append(char.IsLetterOrDigit(c) || c is '-' or '_' ? char.ToLowerInvariant(c) : '_');
		}

		return clean.Length == 0 ? "game" : clean.ToString();
	}
}
