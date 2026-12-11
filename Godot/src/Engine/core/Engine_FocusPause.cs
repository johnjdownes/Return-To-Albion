namespace Refii.Core;

/// <summary>
/// pause_on_focus_loss (9B-6a AAA-36): when the game's window loses focus in an offline
/// single-player game, it pauses as if the player had pressed Start. It never pauses a co-op
/// game (a partner would be stopped too) and never resumes by itself: coming back to the window
/// finds the pause menu up, which is what a player who stepped away wants to see.
///
/// One decision, fed by the one window-focus handler (GameWindow's <c>_Notification</c>) on each
/// focus change: it pauses on the edge from focused to unfocused only, so a focus event that
/// repeats (the window and the application both report it) pauses once.
/// </summary>
public sealed class Engine_FocusPause
{
	public const string Key = "pause_on_focus_loss";

	private bool _focused = true;

	/// <summary>Whether the window has focus, as the last change stated it.</summary>
	public bool Focused => _focused;

	/// <summary>
	/// The window's focus changed to <paramref name="focused"/>: true when the game should pause now.
	/// </summary>
	/// <param name="enabled">The setting.</param>
	/// <param name="nativeWindow">The platform host owns the window (a phone): focus is not ours to read.</param>
	/// <param name="coop">A partner is in the game: local co-op, a joined peer, or this machine a client.</param>
	/// <param name="inPlay">The world has the input (not a menu, a loading screen, Photo Mode or a held pause).</param>
	public bool Changed(bool focused, bool enabled, bool nativeWindow, bool coop, bool inPlay)
	{
		bool lost = _focused && !focused;
		_focused = focused;
		return lost && enabled && !nativeWindow && !coop && inPlay;
	}
}
