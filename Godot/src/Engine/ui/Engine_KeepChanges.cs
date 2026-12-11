using System;
using System.Collections.Generic;

namespace Refii.Ui;

/// <summary>
/// "KEEP THESE CHANGES?" — the countdown after a display change that can leave the player looking
/// at nothing (a window mode, monitor, aspect or resolution the screen cannot show, HDR on a
/// display without it). The settings before the change are held; A keeps the new ones, and B or
/// <see cref="Seconds"/> without an answer puts the old ones back. 9B-1a S-3; AAA-25 and AAA-14
/// use it.
/// </summary>
/// <remarks>
/// Pure: the clock is handed in (<see cref="Tick"/>), so the rules are held by tests. The prompt
/// that asks it in game is <see cref="Engine_KeepChangesPrompt"/>.
/// </remarks>
public sealed class Engine_KeepChanges
{
	/// <summary>How long the player has to say keep.</summary>
	public const double Seconds = 15.0;

	public enum Outcome
	{
		/// <summary>Still counting down.</summary>
		Waiting,

		/// <summary>The player kept the new settings.</summary>
		Kept,

		/// <summary>B, or the time ran out: the old settings go back.</summary>
		Reverted,
	}

	public Engine_KeepChanges(IReadOnlyDictionary<string, string> before, double seconds = Seconds)
	{
		Before = new Dictionary<string, string>(before, StringComparer.Ordinal);
		Remaining = Math.Max(0.0, seconds);
	}

	/// <summary>The settings to put back on a revert, by key, as they were stored.</summary>
	public IReadOnlyDictionary<string, string> Before { get; }

	/// <summary>Seconds left before the revert.</summary>
	public double Remaining { get; private set; }

	/// <summary>The whole seconds left, as the prompt says them (15 … 1).</summary>
	public int SecondsLeft => (int)Math.Ceiling(Remaining);

	public Outcome State { get; private set; } = Outcome.Waiting;

	/// <summary>
	/// <paramref name="delta"/> seconds pass. True on the tick the time runs out (the state is then
	/// <see cref="Outcome.Reverted"/>); a negative, NaN or infinite delta counts as no time.
	/// </summary>
	public bool Tick(double delta)
	{
		if (State != Outcome.Waiting)
		{
			return false;
		}

		if (double.IsFinite(delta) && delta > 0.0)
		{
			Remaining = Math.Max(0.0, Remaining - delta);
		}

		if (Remaining > 0.0)
		{
			return false;
		}

		State = Outcome.Reverted;
		return true;
	}

	/// <summary>A: keep. False once it is already decided.</summary>
	public bool Keep()
	{
		if (State != Outcome.Waiting)
		{
			return false;
		}

		State = Outcome.Kept;
		return true;
	}

	/// <summary>B: revert now. False once it is already decided.</summary>
	public bool Revert()
	{
		if (State != Outcome.Waiting)
		{
			return false;
		}

		State = Outcome.Reverted;
		return true;
	}
}
