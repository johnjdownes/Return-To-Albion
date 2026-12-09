using System;
using System.Collections.Generic;
using System.Globalization;
using Refii.Text;

namespace Refii.Ui;

/// <summary>
/// IN-GAME HDR CALIBRATION (9B-1b AAA-14): the display's peak brightness and the brightness of
/// white (<c>hdr_peak_nits</c>, <c>hdr_reference_nits</c>), set against test patterns drawn in the
/// HDR swap chain (<see cref="Engine_UiHdrCalibrationOverlay"/>) rather than typed as numbers.
/// </summary>
/// <remarks>
/// <para>PEAK: a sun drawn at the row's brightness inside a square drawn far brighter than any
/// display (<see cref="SurroundNits"/>). While the row is below the display's real peak the sun
/// shows darker than its surround; at or above it both clip to the same light and the sun
/// disappears. The player raises the row until it just goes.</para>
/// <para>PAPER WHITE: a white square and an 18% grey card at the row's white, applied to the window
/// as the row moves, so the menus around them change too.</para>
/// <para>BLACK: a strip of near-black squares (<see cref="BlackSteps"/>) for the TV's own brightness
/// control. There is no black-level setting (decided in 9A).</para>
/// <para>A settings page like the Display and Graphics pages: A saves both rows and tells the game,
/// whose HDR listener applies them; B leaves, and the overlay puts the window back as it was.
/// Shared by every title. Fable 2 opens it from Options › Video. The launcher keeps its sliders.</para>
/// </remarks>
public sealed class Engine_UiHdrCalibration : Engine_UiSettingsPage
{
	public const string OpenCommand = "options:hdr_calibration";

	public const string PeakKey = "hdr_peak_nits";
	public const string PaperKey = "hdr_reference_nits";

	/// <summary>The peak row's range, in nits.</summary>
	public const int PeakMin = 400, PeakMax = 4000, PeakStep = 50;

	/// <summary>The paper-white row's range, in nits.</summary>
	public const int PaperMin = 80, PaperMax = 500, PaperStep = 10;

	/// <summary>Where each row starts when its setting is 0 (follow the display or the OS): the launcher's defaults.</summary>
	public const int PeakStart = 1000, PaperStart = 200;

	/// <summary>The peak pattern's surround: brighter than any consumer display, so it always clips.</summary>
	public const float SurroundNits = 10000f;

	/// <summary>The near-black steps, as shares of paper white: 0, then 0.25% to 2%.</summary>
	public static readonly float[] BlackSteps = { 0f, 0.0025f, 0.005f, 0.01f, 0.02f };

	/// <summary>The grey card beside the white square: 18% reflectance.</summary>
	public const float GreyCard = 0.18f;

	public static Engine_UiHdrCalibration Page { get; } = new();

	private Engine_UiHdrCalibration()
		: base("HdrCalibration", "REFII_HDR_CAL", PageRows())
	{
	}

	/// <summary>The page's rows: peak, then paper white.</summary>
	public static IReadOnlyList<RowSpec> PageRows() => new[]
	{
		new RowSpec(PeakKey, "REFII_HDR_CAL_PEAK", "REFII_HDR_CAL_PEAK_DESC")
		{
			Choices = _ => Nits(PeakMin, PeakMax, PeakStep),
			Stored = values => Snap(values, PeakKey, PeakMin, PeakMax, PeakStep, PeakStart),
		},
		new RowSpec(PaperKey, "REFII_HDR_CAL_PAPER", "REFII_HDR_CAL_PAPER_DESC")
		{
			Choices = _ => Nits(PaperMin, PaperMax, PaperStep),
			Stored = values => Snap(values, PaperKey, PaperMin, PaperMax, PaperStep, PaperStart),
		},
	};

	/// <summary>A row's choices: <paramref name="min"/> to <paramref name="max"/> by <paramref name="step"/>, captioned in nits.</summary>
	public static List<Choice> Nits(int min, int max, int step)
	{
		var choices = new List<Choice>((max - min) / step + 1);
		for (int nits = min; nits <= max; nits += step)
		{
			string value = nits.ToString(CultureInfo.InvariantCulture);
			choices.Add(new Choice(value, Engine_OwnWords.Say("REFII_SET_NITS", value)));
		}

		return choices;
	}

	/// <summary>The stored value on the row's grid: 0 or unset starts at <paramref name="start"/>; anything else is clamped and rounded to the step.</summary>
	public static string Snap(IReadOnlyDictionary<string, string> values, string key, int min, int max, int step, int start)
	{
		double stored = values.TryGetValue(key, out string? text) &&
			double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed)
			? parsed
			: 0;
		double nits = stored > 0 ? stored : start;
		int snapped = min + (int)Math.Round((Math.Clamp(nits, min, max) - min) / step) * step;
		return Math.Min(max, snapped).ToString(CultureInfo.InvariantCulture);
	}

	/// <summary>The pending peak and paper white, in nits, as the overlay draws them.</summary>
	public (float Peak, float Paper) Pending() =>
		(Parse(PendingOf(PeakKey), PeakStart), Parse(PendingOf(PaperKey), PaperStart));

	private static float Parse(string? text, float fallback) =>
		float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) && value > 0 ? value : fallback;

	public override int[] Read()
	{
		int[] read = base.Read();
		Engine_UiHdrCalibrationOverlay.Ensure();
		return read;
	}

	public override string Description(int row)
	{
		string text = base.Description(row);
		return Engine_UiHdrCalibrationOverlay.HdrActive
			? text
			: Engine_OwnWords.Say("REFII_HDR_CAL_OFF") + (text.Length == 0 ? string.Empty : "\n" + text);
	}

	// ---------------------------------------------------------------------------------------
	// THE PATTERNS' LIGHT, in the canvas's linear units (1.0 is paper white in HDR 2D).
	// ---------------------------------------------------------------------------------------

	/// <summary><paramref name="nits"/> as a linear canvas value when white is <paramref name="paperNits"/>.</summary>
	public static float Linear(float nits, float paperNits) => nits / Math.Max(1f, paperNits);

	/// <summary>The peak pattern's surround.</summary>
	public static float SurroundValue(float paperNits) => Linear(SurroundNits, paperNits);

	/// <summary>The peak pattern's sun at the pending peak.</summary>
	public static float SunValue(float peakNits, float paperNits) => Linear(peakNits, paperNits);

	/// <summary>Black step <paramref name="index"/>.</summary>
	public static float BlackValue(int index) => BlackSteps[Math.Clamp(index, 0, BlackSteps.Length - 1)];
}
