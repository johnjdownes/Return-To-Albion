namespace Refii.Titles.Fable2;

/// <summary>
/// WHO OWNS THE FROZEN WORLD while the spell wheel is open: when to take the world
/// hold and when, and how far, to let it go without undoing photo mode's or the pause book's.
/// </summary>
public static class Fable2WheelFreeze
{
	/// <summary>The setting: freeze time while the spell wheel is open.</summary>
	public const string Key = "wheel_freeze_time";

	/// <summary>What the caller does with the holds.</summary>
	public enum Step
	{
		/// <summary>Nothing changes.</summary>
		None,

		/// <summary>Take the title's world hold and the drawn world's.</summary>
		Take,

		/// <summary>Release both.</summary>
		Release,

		/// <summary>Release the drawn world's only: the pause book is up and pops the guest's hold itself.</summary>
		ReleaseDrawn,
	}

	/// <summary>The setting's value, kept from the config.</summary>
	public static bool Enabled { get; set; } = true;

	/// <summary>Whether the wheel holds the world now.</summary>
	public static bool Held { get; private set; }

	/// <summary>What took the wheel down that the settings pause the game for.</summary>
	public enum Loss
	{
		/// <summary>Nothing.</summary>
		None,

		/// <summary>Player one's controller went away (pause_on_pad_disconnect).</summary>
		Pad,

		/// <summary>The window lost focus (pause_on_focus_loss).</summary>
		Focus,
	}

	/// <summary>
	/// How long after the release the pause's Start is pressed: the press the loss itself posted was swallowed
	/// while the world was held, and a new one needs a publish with Start up between them.
	/// </summary>
	public const long PauseDelayMs = 250;

	private static long _pauseAt;

	/// <summary>The hold was released because of <paramref name="loss"/>: owes the pause its setting asks for.</summary>
	public static void ReleasedBy(Loss loss, bool padSetting, bool focusSetting, bool coop, long now)
	{
		if ((loss == Loss.Pad && padSetting) || (loss == Loss.Focus && focusSetting && !coop))
		{
			_pauseAt = now + PauseDelayMs;
		}
	}

	/// <summary>Takes the owed pause once it is due.</summary>
	public static bool TakePause(long now)
	{
		if (_pauseAt == 0 || now < _pauseAt)
		{
			return false;
		}

		_pauseAt = 0;
		return true;
	}

	/// <summary>
	/// One frame. <paramref name="open"/>: the wheel is open. Online co-op never holds. While
	/// <paramref name="photoMode"/> is up the holds are photo mode's: this forgets its own and releases nothing.
	/// </summary>
	public static Step Sync(bool open, bool onlineCoop, bool photoMode, bool pauseBook)
	{
		bool wanted = open && Enabled && !onlineCoop;
		if (!Held)
		{
			if (!wanted || photoMode || pauseBook)
			{
				return Step.None;
			}

			Held = true;
			return Step.Take;
		}

		if (photoMode)
		{
			Held = false;
			return Step.None;
		}

		if (wanted && !pauseBook)
		{
			return Step.None;
		}

		Held = false;
		return pauseBook ? Step.ReleaseDrawn : Step.Release;
	}

	/// <summary>Forgets the hold without saying anything (the HUD going away, and tests).</summary>
	public static void Reset()
	{
		Held = false;
		_pauseAt = 0;
	}
}
