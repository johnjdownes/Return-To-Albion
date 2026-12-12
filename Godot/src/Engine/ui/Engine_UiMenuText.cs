using System;
using System.Collections.Generic;
using System.Linq;

namespace Refii.Ui;

/// <summary>
/// WHICH SCREENS TAKE THE PLAYER'S MENU TEXT SIZE (`menu_text_scale`). The host lays every
/// Gameface string out itself, through <see cref="Engine_UiTextMesh"/> (wrap, line advance, widths
/// and glyphs from one residual scale), so the size goes in as a factor on that scale, in the scene
/// builder and in the theme, and a smaller size wraps to fewer lines and stacks them closer.
/// </summary>
/// <remarks>
/// A single-line text with a truncate limit keeps its authored limit (in font units), so at a
/// larger size it can run past it; wrapped text is unaffected.
/// </remarks>
public static class Engine_UiMenuText
{
	/// <summary>The factor for a presentation: the player's setting for a menu screen, 1 for the rest. Pure given the setting.</summary>
	/// <param name="presentation">The presentation's name.</param>
	/// <param name="setting">The player's setting, 1 at 100%.</param>
	/// <returns><paramref name="setting"/> when the presentation takes it, else 1.</returns>
	public static float For(string presentation, float setting) => AppliesTo(presentation) ? setting : 1f;

	/// <summary>
	/// Whether a presentation takes the menu text size. Not the HUD (`hud`, `hud_*`: its own size
	/// setting, and the host theme it draws through measures at 1), the credits, the loading screens,
	/// the front end (`frontend*`: its rows draw through the host theme at 1, and the setting is for
	/// the in-game menus) and the pause banner (`menucycler`: its title is written through the host
	/// theme at 1, so banner art and title stay consistent). Pure.
	/// </summary>
	/// <param name="presentation">The presentation's name.</param>
	/// <returns>False for the excluded ones, true for every in-game menu.</returns>
	public static bool AppliesTo(string presentation) =>
		!presentation.Equals("hud", StringComparison.OrdinalIgnoreCase) &&
		!presentation.StartsWith("hud_", StringComparison.OrdinalIgnoreCase) &&
		!presentation.Equals("creditsscreen", StringComparison.OrdinalIgnoreCase) &&
		!presentation.StartsWith("loading", StringComparison.OrdinalIgnoreCase) &&
		!presentation.StartsWith("frontend", StringComparison.OrdinalIgnoreCase) &&
		!presentation.Equals("menucycler", StringComparison.OrdinalIgnoreCase);

	/// <summary>The names among <paramref name="cached"/> that take the size, for the release. Pure.</summary>
	/// <param name="cached">The cached presentation names.</param>
	/// <returns>The menu names only.</returns>
	public static string[] MenuNames(IEnumerable<string> cached) => cached.Where(AppliesTo).ToArray();
}
