using System;
using Godot;

namespace Refii.Game;

/// <summary>
/// The size of the small readouts drawn over the game (frame rate, performance, battery, dev menu). The game's canvas is
/// one unit a pixel, so what is easy to read at 1080p would be half as large at 4K: above 1080p they grow with the screen.
/// </summary>
public static class GameOverlayScale
{
	/// <summary>How much larger than designed to draw on a canvas <paramref name="canvasHeight"/> high; never smaller. Pure.</summary>
	public static float For(float canvasHeight) => Math.Clamp(canvasHeight / 1080f, 1f, 4f);

	/// <summary>Gives <paramref name="label"/> its text and outline size at <paramref name="scale"/>.</summary>
	public static void Size(Label label, int font, int outline, float scale)
	{
		label.AddThemeFontSizeOverride("font_size", Mathf.RoundToInt(font * scale));
		label.AddThemeConstantOverride("outline_size", Mathf.RoundToInt(outline * scale));
	}
}
