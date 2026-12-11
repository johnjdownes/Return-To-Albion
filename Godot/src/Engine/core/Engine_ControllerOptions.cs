using System;
using System.Collections.Generic;
using Godot;

namespace Refii.Core;

/// <summary>
/// THE CONTROLLER OPTIONS (9B-2b AAA-34): gyro aiming and its sensitivity, the DualSense light bar,
/// southpaw sticks, the Nintendo confirm swap and pausing when the controller goes away. Read once
/// and again on each live change, as <see cref="Engine_Accessibility"/> is; every title and platform
/// reads the same settings. The pure parts (the gyro's turn, the light's colour, the button swap) are
/// what the tests cover; <c>GameInput</c> makes the Godot calls.
/// </summary>
/// <remarks>
/// <para>GYRO. Godot 4.7 reads a pad's motion sensors (<c>Input.GetJoyGyroscope</c>, radians a second).
/// The turn it makes is posted as the mouse's is, so it goes through the guest's own mouse look:
/// nothing about the camera is new. Turning the pad left turns the camera left (yaw about the pad's
/// up axis), tilting its top up looks up (pitch). A slow drift under <see cref="GyroDeadband"/> is
/// dropped, so a pad lying on a table does not creep.</para>
/// <para>LIGHT BAR. A pad with a light (<c>Input.HasJoyLight</c>: the DualSense and DualShock 4)
/// shows the hero's health, red at nothing to green at full, or their morality, red for evil to
/// blue-white for good. Off leaves the light as the system set it.</para>
/// <para>CONFIRM SWAP. A Nintendo pad prints A on its east button and B on its south one. Godot and
/// the guest read buttons by position, so the game's confirm (A) is the south button, the one
/// labelled B. With the swap on, a Nintendo pad's south and east buttons trade places before the
/// remap, and its prompts trade with them, so the button labelled A confirms.</para>
/// </remarks>
public static class Engine_ControllerOptions
{
	public const string GyroModeKey = "gyro_aim_mode";
	public const string GyroSensitivityKey = "gyro_sensitivity";
	public const string LightbarKey = "dualsense_lightbar";
	public const string SouthpawKey = "stick_swap_southpaw";
	public const string ConfirmSwapKey = "nintendo_confirm_swap";
	public const string PauseOnDisconnectKey = "pause_on_pad_disconnect";

	/// <summary>Every key read here, for the live listener.</summary>
	public static readonly string[] Keys =
	{
		GyroModeKey, GyroSensitivityKey, LightbarKey, SouthpawKey, ConfirmSwapKey, PauseOnDisconnectKey,
	};

	public const float MinGyroSensitivity = 0.1f;
	public const float MaxGyroSensitivity = 4f;

	/// <summary>Degrees of camera turn per degree the pad turns, at sensitivity 1.</summary>
	public const float GyroGain = 1f;

	/// <summary>Turns slower than this (degrees a second) are drift, not a hand.</summary>
	public const float GyroDeadband = 1.5f;

	/// <summary>The light is restated at most this often (seconds): it is a report sent to the pad.</summary>
	public const double LightInterval = 0.25;

	/// <summary>Off for the light bar: the colour SDL gives player one's light, restored when switched off.</summary>
	public static readonly Color SystemLight = new(0f, 0f, 0.25f);

	public enum GyroMode { Off, Aim, Always }

	public enum Lightbar { Off, Health, Morality }

	/// <summary>Every setting as read, each held to its range.</summary>
	public readonly record struct Settings(
		GyroMode Gyro,
		float GyroSensitivity,
		Lightbar Light,
		bool Southpaw,
		bool ConfirmSwap,
		bool PauseOnDisconnect)
	{
		public static readonly Settings Default = new(GyroMode.Off, 1f, Lightbar.Health, false, false, true);
	}

	static Engine_ControllerOptions()
	{
		Engine_RefiiConfig.OnConfigChanged += (name, _) =>
		{
			foreach (string key in Keys)
			{
				if (name.Equals(key, StringComparison.OrdinalIgnoreCase))
				{
					Current = Read();
					++Generation;
					return;
				}
			}
		};
	}

	/// <summary>The settings as last read: at start-up, then on each live change.</summary>
	public static Settings Current { get; private set; } = Read();

	/// <summary>Moves on each live change, so a consumer that caches (the prompt glyphs) can tell.</summary>
	public static int Generation { get; private set; }

	/// <summary>Test seam: replaces <see cref="Current"/> (null reads the config again).</summary>
	internal static void Override(Settings? settings)
	{
		Current = settings ?? Read();
		++Generation;
	}

	/// <summary>The settings from a config's values. Pure.</summary>
	public static Settings From(IReadOnlyDictionary<string, string> values)
	{
		float sensitivity = Engine_RefiiConfig.Float(values, GyroSensitivityKey, 1f);
		return new Settings(
			Engine_RefiiConfig.String(values, GyroModeKey, "off").Trim().ToLowerInvariant() switch
			{
				"aim" => GyroMode.Aim,
				"always" => GyroMode.Always,
				_ => GyroMode.Off,
			},
			float.IsFinite(sensitivity) ? Math.Clamp(sensitivity, MinGyroSensitivity, MaxGyroSensitivity) : 1f,
			Engine_RefiiConfig.String(values, LightbarKey, "health").Trim().ToLowerInvariant() switch
			{
				"off" => Lightbar.Off,
				"morality" => Lightbar.Morality,
				_ => Lightbar.Health,
			},
			Engine_RefiiConfig.Bool(values, SouthpawKey, false),
			Engine_RefiiConfig.Bool(values, ConfirmSwapKey, false),
			Engine_RefiiConfig.Bool(values, PauseOnDisconnectKey, true));
	}

	private static Settings Read()
	{
		try
		{
			return From(Engine_RefiiConfig.Read(out _));
		}
		catch (Exception)
		{
			return Settings.Default;
		}
	}

	/// <summary>Whether the gyro turns the camera now. Pure.</summary>
	public static bool GyroActive(GyroMode mode, bool aiming) =>
		mode == GyroMode.Always || (mode == GyroMode.Aim && aiming);

	/// <summary>
	/// The camera turn (right, up) in degrees for one frame of <paramref name="gyro"/> (radians a second,
	/// Godot's axes: X pitch, Y yaw) over <paramref name="seconds"/>. A turn slower than
	/// <see cref="GyroDeadband"/> is dropped. Pure.
	/// </summary>
	public static Vector2 GyroDegrees(Vector3 gyro, float seconds, float sensitivity, bool invertX)
	{
		if (!(seconds > 0f) || !float.IsFinite(seconds) || !float.IsFinite(gyro.X) || !float.IsFinite(gyro.Y))
		{
			return Vector2.Zero;
		}

		float yaw = Mathf.RadToDeg(gyro.Y), pitch = Mathf.RadToDeg(gyro.X);
		if (Mathf.Sqrt((yaw * yaw) + (pitch * pitch)) < GyroDeadband)
		{
			return Vector2.Zero;
		}

		float scale = GyroGain * sensitivity * Math.Min(seconds, 0.1f);
		float right = -yaw * scale * (invertX ? -1f : 1f);
		return new Vector2(right, pitch * scale);
	}

	/// <summary>The light for a health fraction: red empty, amber half, green full. Pure.</summary>
	public static Color HealthLight(float fraction)
	{
		float f = float.IsFinite(fraction) ? Math.Clamp(fraction, 0f, 1f) : 1f;
		return f < 0.5f
			? new Color(1f, f * 2f * 0.6f, 0f)
			: new Color(1f - ((f - 0.5f) * 2f), 0.6f + ((f - 0.5f) * 0.8f), 0f);
	}

	/// <summary>
	/// The light for morality between <paramref name="min"/> (evil) and <paramref name="max"/> (good):
	/// red, through a dim violet, to a blue-white. Pure.
	/// </summary>
	public static Color MoralityLight(float morality, float min, float max)
	{
		float span = max - min;
		float t = span > 0f && float.IsFinite(morality) ? Math.Clamp((morality - min) / span, 0f, 1f) : 0.5f;
		return new Color(1f, 0.05f, 0.05f).Lerp(new Color(0.55f, 0.75f, 1f), t);
	}

	/// <summary>The south (A) and east (B) buttons traded in the guest's XInput bits. Pure.</summary>
	public static uint SwapConfirm(uint buttons)
	{
		const uint a = 0x1000u, b = 0x2000u;
		uint swapped = buttons & ~(a | b);
		if ((buttons & a) != 0u) swapped |= b;
		if ((buttons & b) != 0u) swapped |= a;
		return swapped;
	}

	/// <summary>The physical input a prompt shows with the confirm swap applied to a Nintendo pad. Pure.</summary>
	public static PadInput? SwappedPrompt(PadInput? shown, bool swap, ControllerFamily family) =>
		swap && family == ControllerFamily.Nintendo
			? shown switch
			{
				PadInput.A => PadInput.B,
				PadInput.B => PadInput.A,
				_ => shown,
			}
			: shown;

	/// <summary>
	/// Whether losing a controller pauses: the setting is on, it was player one's, the game is in play,
	/// and no other controller has already taken player one's place. Pure.
	/// </summary>
	public static bool PausesOnLoss(bool setting, bool wasPlayerOne, bool playing, bool replaced) =>
		setting && wasPlayerOne && playing && !replaced;
}
