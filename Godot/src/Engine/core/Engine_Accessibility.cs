using System;
using System.Collections.Generic;
using Godot;

namespace Refii.Core;

/// <summary>
/// THE PLAYER'S ACCESSIBILITY AND INTERFACE SETTINGS, read once and again on each live change: HUD size
/// and safe zone, the menu text size, the colour-blind correction, fewer screen flashes, hold-to-toggle, and the subtitle
/// style. Every title and platform reads the same keys; each consumer asks here (the HUD's scale and
/// anchors, the colour-blind overlay, the drunk warp and lightning, the input fold, the subtitle block).
/// </summary>
/// <remarks>
/// The pure parts (<see cref="From"/>, <see cref="SafeAnchor"/>, <see cref="ColorblindMatrix"/>,
/// <see cref="SubtitleScale"/>, <see cref="BackdropFill"/>) take their inputs, so the tests run them
/// without a config file or a scene.
/// </remarks>
public static class Engine_Accessibility
{
	public const string HudScaleKey = "hud_scale";
	public const string HudSafeZoneKey = "hud_safe_zone";
	public const string MenuTextScaleKey = "menu_text_scale";
	public const string ColorblindModeKey = "colorblind_mode";
	public const string ColorblindStrengthKey = "colorblind_strength";
	public const string ReduceFlashesKey = "reduce_screen_flashes";
	public const string HoldToggleSprintKey = "hold_to_toggle_sprint";
	public const string HoldToggleLockOnKey = "hold_to_toggle_lock_on";
	public const string HoldToggleAimKey = "hold_to_toggle_aim";
	public const string HoldToggleWheelsKey = "hold_to_toggle_wheels";
	public const string SubtitleSizeKey = "subtitle_size";
	public const string SubtitleBackdropKey = "subtitle_backdrop";

	/// <summary>Every key read here, for the live listener.</summary>
	public static readonly string[] Keys =
	{
		HudScaleKey, HudSafeZoneKey, ColorblindModeKey, ColorblindStrengthKey, ReduceFlashesKey,
		HoldToggleSprintKey, HoldToggleLockOnKey, HoldToggleAimKey, HoldToggleWheelsKey,
		SubtitleSizeKey, SubtitleBackdropKey, MenuTextScaleKey,
	};

	public const int MinHudScale = 75;
	public const int MaxHudScale = 150;
	public const int MinMenuTextScale = 75;
	public const int MaxMenuTextScale = 125;
	public const int MinSafeZone = 80;
	public const int MaxSafeZone = 100;

	/// <summary>How much of a flash stays with fewer screen flashes on (lightning).</summary>
	public const float ReducedFlash = 0.25f;

	public enum Colorblind { Off, Protanopia, Deuteranopia, Tritanopia }

	public enum SubtitleSize { Small, Default, Large, Larger }

	public enum SubtitleBackdrop { Off, Light, Solid }

	/// <summary>The hold-to-toggle groups.</summary>
	[Flags]
	public enum Toggle
	{
		None = 0,
		Sprint = 1,
		LockOn = 2,
		Aim = 4,
		Wheels = 8,
	}

	/// <summary>Every setting as read, each held to its range.</summary>
	public readonly record struct Settings(
		float HudScale,
		float SafeZone,
		Colorblind ColorblindMode,
		float ColorblindStrength,
		bool ReduceFlashes,
		Toggle Toggles,
		SubtitleSize Subtitles,
		SubtitleBackdrop Backdrop,
		float MenuTextScale = 1f)
	{
		public static readonly Settings Default = new(1f, 1f, Colorblind.Off, 1f, false, Toggle.None,
			SubtitleSize.Default, SubtitleBackdrop.Light, 1f);
	}

	static Engine_Accessibility()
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

	/// <summary>Moves on each live change, so a consumer that caches can tell.</summary>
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
		Toggle toggles = Toggle.None;
		if (Engine_RefiiConfig.Bool(values, HoldToggleSprintKey, false)) toggles |= Toggle.Sprint;
		if (Engine_RefiiConfig.Bool(values, HoldToggleLockOnKey, false)) toggles |= Toggle.LockOn;
		if (Engine_RefiiConfig.Bool(values, HoldToggleAimKey, false)) toggles |= Toggle.Aim;
		if (Engine_RefiiConfig.Bool(values, HoldToggleWheelsKey, false)) toggles |= Toggle.Wheels;
		return new Settings(
			Math.Clamp(Engine_RefiiConfig.Int(values, HudScaleKey, 100), MinHudScale, MaxHudScale) / 100f,
			Math.Clamp(Engine_RefiiConfig.Int(values, HudSafeZoneKey, 100), MinSafeZone, MaxSafeZone) / 100f,
			Engine_RefiiConfig.String(values, ColorblindModeKey, "off").ToLowerInvariant() switch
			{
				"protanopia" => Colorblind.Protanopia,
				"deuteranopia" => Colorblind.Deuteranopia,
				"tritanopia" => Colorblind.Tritanopia,
				_ => Colorblind.Off,
			},
			Math.Clamp(Engine_RefiiConfig.Int(values, ColorblindStrengthKey, 100), 0, 100) / 100f,
			Engine_RefiiConfig.Bool(values, ReduceFlashesKey, false),
			toggles,
			Engine_RefiiConfig.String(values, SubtitleSizeKey, "default").ToLowerInvariant() switch
			{
				"small" => SubtitleSize.Small,
				"large" => SubtitleSize.Large,
				"larger" => SubtitleSize.Larger,
				_ => SubtitleSize.Default,
			},
			Engine_RefiiConfig.String(values, SubtitleBackdropKey, "light").ToLowerInvariant() switch
			{
				"off" => SubtitleBackdrop.Off,
				"solid" => SubtitleBackdrop.Solid,
				_ => SubtitleBackdrop.Light,
			},
			Math.Clamp(Engine_RefiiConfig.Int(values, MenuTextScaleKey, 100), MinMenuTextScale, MaxMenuTextScale) / 100f);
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

	/// <summary>The HUD's size, 1 at 100%.</summary>
	public static float HudScale => Current.HudScale;

	/// <summary>The menu text's size against the authored one, 1 at 100%.</summary>
	public static float MenuTextScale => Current.MenuTextScale;

	/// <summary>
	/// An anchor (0..1 of the view) pulled toward the centre so the anchor frame is
	/// <paramref name="zone"/> of the view (1 = the whole view). Pure.
	/// </summary>
	public static float SafeAnchor(float anchor, float zone) => 0.5f + ((anchor - 0.5f) * Math.Clamp(zone, 0.5f, 1f));

	/// <summary>How much of a screen flash stays (lightning): all of it, or <see cref="ReducedFlash"/>.</summary>
	public static float FlashScale => Current.ReduceFlashes ? ReducedFlash : 1f;

	/// <summary>Whether the drunk screen warp is drawn.</summary>
	public static bool DrunkWarp => !Current.ReduceFlashes;

	/// <summary>Whether the hold-to-toggle group is on.</summary>
	public static bool Toggles(Toggle group) => (Current.Toggles & group) != 0;

	/// <summary>The subtitle block's size against its default. Pure.</summary>
	public static float SubtitleScale(SubtitleSize size) => size switch
	{
		SubtitleSize.Small => 0.85f,
		SubtitleSize.Large => 1.25f,
		SubtitleSize.Larger => 1.5f,
		_ => 1f,
	};

	/// <summary>The panel behind the subtitles: none, the HUD's translucent panel, or a near-solid one. Pure.</summary>
	public static Color? BackdropFill(SubtitleBackdrop backdrop) => backdrop switch
	{
		SubtitleBackdrop.Off => null,
		SubtitleBackdrop.Solid => new Color(0.02f, 0.015f, 0.01f, 0.9f),
		_ => new Color(0.04f, 0.03f, 0.02f, 0.62f),
	};

	// Machado, Oliveira and Fernandes (2009), severity 1.0, linear RGB: how each deficiency sees a colour.
	private static readonly Basis SimProtanopia = Rows(
		0.152286f, 1.052583f, -0.204868f,
		0.114503f, 0.786281f, 0.099216f,
		-0.003882f, -0.048116f, 1.051998f);

	private static readonly Basis SimDeuteranopia = Rows(
		0.367322f, 0.860646f, -0.227968f,
		0.280085f, 0.672501f, 0.047413f,
		-0.011820f, 0.042940f, 0.968881f);

	private static readonly Basis SimTritanopia = Rows(
		1.255528f, -0.076749f, -0.178779f,
		-0.078411f, 0.930809f, 0.147602f,
		0.004733f, 0.691367f, 0.303900f);

	// Where the lost difference is moved (daltonisation, after Fidaner et al.): red–green into green and blue.
	private static readonly Basis ShiftRedGreen = Rows(
		0f, 0f, 0f,
		0.7f, 1f, 0f,
		0.7f, 0f, 1f);

	// The lost blue–yellow (S-cone) difference is moved onto the red–green axis a tritan viewer still sees.
	// A colour that loses blue (errB > 0, a blue the tritan eye sees as greenish) loses red, one that gains
	// it (yellow, errB < 0) gains red, and green takes part of the red and blue error, so blue/green and
	// yellow/grey separate instead of merging. Greys are untouched: each simulation row sums to 1, so a grey
	// has no error.
	private static readonly Basis ShiftBlueYellow = Rows(
		0f, 0f, -1.4f,
		0.5f, 0f, 0.3f,
		0f, 0f, 0f);

	/// <summary>A matrix from its rows (a Basis is stored by columns).</summary>
	private static Basis Rows(float a, float b, float c, float d, float e, float f, float g, float h, float i) =>
		new(new Vector3(a, d, g), new Vector3(b, e, h), new Vector3(c, f, i));

	/// <summary>
	/// The correction for <paramref name="mode"/> at <paramref name="strength"/> (0..1), linear RGB:
	/// <c>I + s · Shift · (I − Sim)</c>, so colours a deficiency confuses are pushed apart along the
	/// channels it still sees. Off, or strength 0, is the identity. Pure.
	/// </summary>
	public static Basis ColorblindMatrix(Colorblind mode, float strength)
	{
		float s = Math.Clamp(float.IsFinite(strength) ? strength : 0f, 0f, 1f);
		if (mode == Colorblind.Off || s <= 0f)
		{
			return Basis.Identity;
		}

		(Basis sim, Basis shift) = mode switch
		{
			Colorblind.Protanopia => (SimProtanopia, ShiftRedGreen),
			Colorblind.Deuteranopia => (SimDeuteranopia, ShiftRedGreen),
			_ => (SimTritanopia, ShiftBlueYellow),
		};
		Basis error = Subtract(Basis.Identity, sim);
		Basis correction = shift * error;
		return Add(Basis.Identity, Scale(correction, s));
	}

	/// <summary>
	/// A colour through a correction matrix, as the filter shader applies it: kept non-negative, and no
	/// channel above the higher of 1 and its source value. Pure.
	/// </summary>
	public static Vector3 Correct(Basis matrix, Vector3 linear)
	{
		Vector3 c = matrix * linear;
		return new Vector3(
			Math.Min(Math.Max(c.X, 0f), Math.Max(linear.X, 1f)),
			Math.Min(Math.Max(c.Y, 0f), Math.Max(linear.Y, 1f)),
			Math.Min(Math.Max(c.Z, 0f), Math.Max(linear.Z, 1f)));
	}

	/// <summary>A colour as <paramref name="mode"/> sees it (severity 1). Pure; for the tests.</summary>
	public static Vector3 Simulate(Colorblind mode, Vector3 linear) => mode switch
	{
		Colorblind.Protanopia => SimProtanopia * linear,
		Colorblind.Deuteranopia => SimDeuteranopia * linear,
		Colorblind.Tritanopia => SimTritanopia * linear,
		_ => linear,
	};

	private static Basis Subtract(Basis a, Basis b) => new(a.Column0 - b.Column0, a.Column1 - b.Column1, a.Column2 - b.Column2);

	private static Basis Add(Basis a, Basis b) => new(a.Column0 + b.Column0, a.Column1 + b.Column1, a.Column2 + b.Column2);

	private static Basis Scale(Basis a, float s) => new(a.Column0 * s, a.Column1 * s, a.Column2 * s);
}
