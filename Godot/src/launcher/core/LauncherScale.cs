using System;
using System.Globalization;
using Godot;

namespace Refii.Launcher.Core;

/// <summary>
/// Fluid scale: every size in the launcher derives from the viewport, like a
/// responsive site. Design base is 1440x840 (Unit 1.0); bigger windows and
/// higher-DPI displays scale everything up, smaller windows scale down to a
/// readable floor. Fonts re-rasterize at the target size, so scaling stays crisp.
/// The player's own Launcher Size setting (<c>launcher_ui_scale</c>, 85 to 150 percent) multiplies the
/// result, and the floor and the ceiling scale with it.
/// </summary>
public static class LauncherScale
{
	public const float BaseWidth = 1440.0f;
	public const float BaseHeight = 840.0f;

	// Floors and ceilings keep type legible at extreme window sizes.
	private const float MinUnit = 0.8f;
	private const float MaxUnit = 2.2f;

	/// <summary>The settings key of the player's Launcher Size.</summary>
	public const string UserScaleKey = "launcher_ui_scale";

	/// <summary>The smallest Launcher Size the player can choose, in percent.</summary>
	public const int UserScaleMin = 85;

	/// <summary>The largest Launcher Size the player can choose, in percent.</summary>
	public const int UserScaleMax = 150;

	/// <summary>The step of the Launcher Size slider, in percent.</summary>
	public const int UserScaleStep = 5;

	/// <summary>The Launcher Size that fits the window as designed, in percent.</summary>
	public const int UserScaleDefault = 100;

	public static float Unit { get; private set; } = 1.0f;

	/// <summary>The player's Launcher Size in percent (<c>launcher_ui_scale</c>), applied by <see cref="Update"/>.</summary>
	public static int UserScalePercent { get; private set; } = UserScaleDefault;

	/// <summary>
	/// <paramref name="percent"/> held to 85 to 150 and snapped to the nearest 5 (a tie goes up), so a
	/// hand-edited value in the config file is still one the slider shows.
	/// </summary>
	public static int ClampUserScale(int percent)
	{
		int held = Math.Clamp(percent, UserScaleMin, UserScaleMax);
		return (int)Math.Floor((held / (double)UserScaleStep) + 0.5) * UserScaleStep;
	}

	/// <summary>The Launcher Size a config value means: <see cref="UserScaleDefault"/> for empty or unreadable text, else <see cref="ClampUserScale"/>.</summary>
	public static int ParseUserScale(string? raw)
	{
		if (string.IsNullOrWhiteSpace(raw))
		{
			return UserScaleDefault;
		}

		string text = raw.Trim().Trim('"');
		if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int whole))
		{
			return ClampUserScale(whole);
		}

		return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double fraction)
			&& !double.IsNaN(fraction) && !double.IsInfinity(fraction)
			? ClampUserScale((int)Math.Round(Math.Clamp(fraction, -1000.0, 1000.0), MidpointRounding.AwayFromZero))
			: UserScaleDefault;
	}

	/// <summary>Stores the Launcher Size (clamped); true when it differs from what it was, so the caller lays out again.</summary>
	public static bool SetUserScale(int percent)
	{
		int next = ClampUserScale(percent);
		if (next == UserScalePercent)
		{
			return false;
		}

		UserScalePercent = next;
		return true;
	}

	public static void Update(Vector2 viewport)
	{
		float fit = Mathf.Clamp(Mathf.Min(viewport.X / BaseWidth, viewport.Y / BaseHeight), MinUnit, MaxUnit);
		float unit = fit * UserScalePercent / 100.0f;
		Unit = Mathf.Clamp(unit, MinUnit * (UserScaleMin / 100.0f), MaxUnit * (UserScaleMax / 100.0f));
	}

	/// <summary>Scaled layout unit (pixels, rounded).</summary>
	public static int Px(float designPx) =>
		Mathf.Max(1, Mathf.RoundToInt(designPx * Unit));

	/// <summary>Scaled font size with a legibility floor.</summary>
	public static int Font(float designPx) =>
		Mathf.Max(10, Mathf.RoundToInt(designPx * Unit));

	/// <summary>The smallest launcher window whose text can still be read: two thirds of the design size.</summary>
	public static readonly Vector2I MinWindow = new(960, 560);

	/// <summary>
	/// The size the launcher opens at on a screen with <paramref name="usable"/> pixels free: the design size (1440x840)
	/// where it fits, less on a small screen so that nothing hangs over the edge, and on a large one the share of the
	/// screen it has at 1080p, or it would be a stamp on a 4K screen. Pure.
	/// </summary>
	public static Vector2I OpeningWindow(Vector2I usable)
	{
		if (usable.X <= 0 || usable.Y <= 0)
		{
			return new Vector2I((int)BaseWidth, (int)BaseHeight);
		}

		// The room left over is for the title bar.
		float fits = Mathf.Min(usable.X * 0.98f / BaseWidth, usable.Y * 0.92f / BaseHeight);
		float share = Mathf.Min(usable.X * 0.75f / BaseWidth, usable.Y * 0.8f / BaseHeight);
		float scale = Mathf.Max(Mathf.Min(1.0f, fits), share);
		return new Vector2I(Mathf.RoundToInt(BaseWidth * scale), Mathf.RoundToInt(BaseHeight * scale));
	}

	/// <summary>
	/// Sizes <paramref name="window"/> for the screen it is on (<see cref="OpeningWindow"/>), centred, and keeps it from
	/// being dragged smaller than <see cref="MinWindow"/>. A window that something else sized already keeps its size.
	/// </summary>
	public static void OpenWindow(Window window)
	{
		if (DisplayServer.GetName() == "headless" || window.Mode != Window.ModeEnum.Windowed)
		{
			return;
		}

		Rect2I usable = DisplayServer.ScreenGetUsableRect(window.CurrentScreen);
		if (usable.Size.X <= 0 || usable.Size.Y <= 0)
		{
			return;
		}

		if (window.Size == new Vector2I((int)BaseWidth, (int)BaseHeight))
		{
			Vector2I size = OpeningWindow(usable.Size);
			window.Size = size;
			window.Position = usable.Position + ((usable.Size - size) / 2);
		}

		window.MinSize = MinWindow.Min(window.Size);
	}
}
