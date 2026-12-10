using System;
using Godot;

namespace Refii.Core;

/// <summary>
/// THE SCREENSHOT KEY (9B-6a AAA-36): <c>key_screenshot</c>, F12 by default, saves the screen as a
/// PNG into the photo folder, named as Photo Mode names its photos, so the in-game gallery lists
/// it. <c>screenshot_hide_hud</c> takes it without the game's HUD and menus.
///
/// RENDERDOC: while the RenderDoc capture layer is armed (<see cref="Engine_RenderDoc.Armed"/>)
/// F12 and Print Screen are its capture keys, so a screenshot bound to either stands down and
/// <see cref="FallbackKey"/> (F7) takes it instead; a binding to any other key still works.
/// </summary>
public static class Engine_Screenshot
{
	public const string HideHudKey = "screenshot_hide_hud";

	/// <summary>The key that takes a screenshot while RenderDoc holds F12.</summary>
	public const Key FallbackKey = Key.F7;

	/// <summary>Whether RenderDoc's capture layer reads <paramref name="key"/> as its own.</summary>
	public static bool RenderDocOwns(Key key) => key is Key.F12 or Key.Print;

	/// <summary>
	/// Whether a key event takes a screenshot: <paramref name="bound"/> says it matched key_screenshot,
	/// <paramref name="key"/> is the key pressed (<see cref="Key.None"/> for a mouse button).
	/// </summary>
	public static bool Takes(bool bound, Key key, bool renderDocArmed) =>
		renderDocArmed
			? (bound && !RenderDocOwns(key)) || key == FallbackKey
			: bound;

	/// <summary>A screenshot's file name: Photo Mode's, so the gallery lists screenshots with photos.</summary>
	public static string FileName(string titleFolder, DateTime when, string unique) =>
		Engine_PhotoMode.PhotoName(titleFolder, when, unique);
}
