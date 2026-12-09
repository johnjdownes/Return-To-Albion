using System;
using System.Collections.Generic;
using Godot;
using Refii.Text;

namespace Refii.Ui;

/// <summary>
/// Asks <see cref="Engine_KeepChanges"/> in game: a host question ("Keep these display settings?
/// Reverting in 15 s.") with Keep (A) and Revert (B), its text counting down each second
/// (<see cref="Engine_UiHostBoxes.Reword"/>), and the revert run on B or when the time is up.
/// The clock is the scene tree's frame, so it counts under any menu.
/// </summary>
/// <remarks>
/// A second change while one is waiting joins it: the older values are the ones put back, and the
/// count starts again. A title that has no presenter for host questions answers at once as withdrawn;
/// the change is then kept, since nobody could be asked. Main thread.
/// </remarks>
public static class Engine_KeepChangesPrompt
{
	/// <summary>The key the question is asked under.</summary>
	public const string BoxKey = "refii.keep-changes";

	private static Engine_KeepChanges? _waiting;
	private static Action<IReadOnlyDictionary<string, string>>? _revert;
	private static SceneTree? _tree;
	private static Action? _onFrame;
	private static int _shownSeconds = -1;

	/// <summary>Whether a change is waiting for its answer.</summary>
	public static bool Waiting => _waiting is { State: Engine_KeepChanges.Outcome.Waiting };

	/// <summary>The question's words at <paramref name="seconds"/> left.</summary>
	public static string Body(int seconds) => Engine_OwnWords.Say("REFII_SET_KEEP_BODY", seconds);

	/// <summary>
	/// Starts the countdown for a change whose old values are <paramref name="before"/>;
	/// <paramref name="revert"/> writes them back.
	/// </summary>
	public static void Begin(IReadOnlyDictionary<string, string> before, Action<IReadOnlyDictionary<string, string>> revert)
	{
		if (Engine.GetMainLoop() is not SceneTree tree)
		{
			return;
		}

		var merged = new Dictionary<string, string>(before, StringComparer.Ordinal);
		if (Waiting)
		{
			foreach ((string key, string value) in _waiting!.Before)
			{
				merged[key] = value;
			}

			Engine_UiHostBoxes.Withdraw(BoxKey);
		}

		Unhook();
		var waiting = new Engine_KeepChanges(merged);
		_waiting = waiting;
		_revert = revert;
		_tree = tree;
		_shownSeconds = waiting.SecondsLeft;
		_onFrame = () => Tick(waiting);
		tree.ProcessFrame += _onFrame;
		Engine_UiHostBoxes.Ask(Body(_shownSeconds), answer => Answered(waiting, answer),
			Engine_OwnWords.Say("REFII_SET_KEEP"), Engine_OwnWords.Say("REFII_SET_REVERT"), BoxKey);
	}

	private static void Answered(Engine_KeepChanges waiting, int answer)
	{
		if (!ReferenceEquals(waiting, _waiting))
		{
			return;
		}

		if (answer == 1)
		{
			if (waiting.Revert())
			{
				Finish(waiting);
			}
		}
		else if (answer == 0 || waiting.State == Engine_KeepChanges.Outcome.Waiting)
		{
			// A, or withdrawn with nobody to ask: keep.
			waiting.Keep();
			Finish(waiting);
		}
	}

	private static void Tick(Engine_KeepChanges waiting)
	{
		if (!ReferenceEquals(waiting, _waiting) || _tree is null)
		{
			return;
		}

		if (waiting.Tick(_tree.Root.GetProcessDeltaTime()))
		{
			Engine_UiHostBoxes.Withdraw(BoxKey);
			Finish(waiting);
			return;
		}

		if (waiting.SecondsLeft != _shownSeconds)
		{
			_shownSeconds = waiting.SecondsLeft;
			Engine_UiHostBoxes.Reword(BoxKey, Body(_shownSeconds));
		}
	}

	private static void Finish(Engine_KeepChanges waiting)
	{
		Action<IReadOnlyDictionary<string, string>>? revert = _revert;
		Unhook();
		_waiting = null;
		_revert = null;
		GD.Print($"[keep-changes] {waiting.State}");
		if (waiting.State == Engine_KeepChanges.Outcome.Reverted)
		{
			revert?.Invoke(waiting.Before);
		}
	}

	private static void Unhook()
	{
		if (_tree is not null && _onFrame is not null && GodotObject.IsInstanceValid(_tree))
		{
			_tree.ProcessFrame -= _onFrame;
		}

		_tree = null;
		_onFrame = null;
	}
}
