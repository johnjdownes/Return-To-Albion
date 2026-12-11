using System;
using System.Collections.Generic;

namespace Refii.Ui;

/// <summary>
/// achievement_toast_mode (9B-6a AAA-36), one setting for what an unlock does: <c>full</c> shows the
/// toast and plays a short chime, <c>silent</c> shows the toast alone, <c>off</c> shows nothing (the
/// unlock is still kept and listed on the achievements page). It governs unlock toasts only: a
/// Multiplayer notice (an ask to join, an invitation) always shows, since the player must answer it.
///
/// The game has no unlock sound of its own (the console's guide blade played it), so the chime is
/// made here: two bell-like notes, a fifth apart (<see cref="ChimeSamples"/>).
/// </summary>
public static class Engine_AchievementToastMode
{
	public const string Key = "achievement_toast_mode";

	public const string Full = "full";
	public const string Silent = "silent";
	public const string Off = "off";

	public const string AllowedValues = "full|Toast and chime,silent|Toast only,off|Off";

	/// <summary>The chime's sample rate, and its length in seconds.</summary>
	public const int ChimeRate = 22050;

	public const float ChimeSeconds = 0.9f;

	/// <summary>The mode a stored value names; anything unknown is <see cref="Full"/>, the default.</summary>
	public static string Normalize(string? value) =>
		(value ?? string.Empty).Trim().ToLowerInvariant() switch
		{
			Silent => Silent,
			Off => Off,
			_ => Full,
		};

	/// <summary>The mode in a configuration.</summary>
	public static string Of(IReadOnlyDictionary<string, string> values) =>
		Normalize(values.TryGetValue(Key, out string? value) ? value : null);

	/// <summary>Whether an unlock shows its toast.</summary>
	public static bool ShowsToast(string mode) => Normalize(mode) != Off;

	/// <summary>Whether an unlock's toast plays the chime.</summary>
	public static bool PlaysChime(string mode) => Normalize(mode) == Full;

	/// <summary>
	/// The chime as 16-bit mono PCM, little-endian at <see cref="ChimeRate"/>: a note at 784 Hz (G5)
	/// and, 0.12 s later, one at 1175 Hz (D6), each a sine with a quieter octave above it, struck and
	/// fading away. Peaks stay under half of full scale, so it sits under the game's own sound.
	/// </summary>
	public static byte[] ChimeSamples()
	{
		int count = (int)(ChimeRate * ChimeSeconds);
		var data = new byte[count * 2];
		for (int i = 0; i < count; i++)
		{
			double t = (double)i / ChimeRate;
			double sample = Note(t, 783.99, 0.0) + Note(t, 1174.66, 0.12);
			short value = (short)Math.Clamp(Math.Round(sample * 0.45 * short.MaxValue), short.MinValue, short.MaxValue);
			data[i * 2] = (byte)(value & 0xFF);
			data[i * 2 + 1] = (byte)((value >> 8) & 0xFF);
		}

		return data;
	}

	/// <summary>One struck note starting at <paramref name="start"/> seconds: a 4 ms rise, then an exponential fade.</summary>
	private static double Note(double t, double frequency, double start)
	{
		double local = t - start;
		if (local < 0)
		{
			return 0;
		}

		double attack = Math.Min(1.0, local / 0.004);
		double envelope = attack * Math.Exp(-local * 5.5);
		double phase = 2.0 * Math.PI * frequency * local;
		return envelope * (0.42 * Math.Sin(phase) + 0.12 * Math.Sin(2.0 * phase));
	}
}
