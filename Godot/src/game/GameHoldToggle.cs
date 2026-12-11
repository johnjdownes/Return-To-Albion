using System.Collections.Generic;
using Refii.Core;

namespace Refii.Game;

/// <summary>
/// HOLD-TO-TOGGLE (hold_to_toggle_sprint, _lock_on, _aim, _wheels): an input the game wants held is
/// pressed once to start and once more to stop. The guest still sees a held button; only the person's
/// hand is spared.
/// </summary>
/// <remarks>
/// <para>WHICH INPUTS. On the keyboard: sprint (Shift), the target lock, the first-person aim view, and the
/// expression wheel and spell menu. On a controller: the left trigger (lock on), the left bumper (aim),
/// and Back and the right trigger (the wheels). A controller's sprint is A, which is also every confirm
/// and talk press, so sprint toggles on the keyboard only.</para>
/// <para>ONLY IN PLAY. Out of play (a menu, a choice, the title screen) a latched input lets go and the
/// raw state passes, so a latched trigger never holds a menu down.</para>
/// </remarks>
public static class GameHoldToggle
{
	/// <summary>One input's latch. Pure: no clock, no Godot.</summary>
	public sealed class Latch
	{
		private bool _was;
		private bool _latched;

		/// <summary>Whether it is latched now.</summary>
		public bool Latched => _latched;

		/// <summary>
		/// The state the guest sees for this frame: the raw <paramref name="down"/> while the toggle is off
		/// or out of play; else a press flips the latch, and the latch is what is held.
		/// </summary>
		public bool Step(bool down, bool on, bool playing)
		{
			bool rising = down && !_was;
			_was = down;
			if (!on || !playing)
			{
				_latched = false;
				return down;
			}

			if (rising)
			{
				_latched = !_latched;
			}

			return _latched;
		}
	}

	/// <summary>The toggle group a keyboard action belongs to, or None.</summary>
	public static Engine_Accessibility.Toggle GroupOfAction(string action) => action switch
	{
		"sprint" => Engine_Accessibility.Toggle.Sprint,
		"target_lock" => Engine_Accessibility.Toggle.LockOn,
		"first_person" => Engine_Accessibility.Toggle.Aim,
		"expression_wheel" or "spells_menu" => Engine_Accessibility.Toggle.Wheels,
		_ => Engine_Accessibility.Toggle.None,
	};

	private static readonly Dictionary<string, Latch> KeyLatches = new();

	/// <summary>A keyboard action's state for the pad this frame, through its latch when it toggles.</summary>
	public static bool KeyHeld(string action, bool down, bool playing)
	{
		Engine_Accessibility.Toggle group = GroupOfAction(action);
		if (group == Engine_Accessibility.Toggle.None)
		{
			return down;
		}

		if (!KeyLatches.TryGetValue(action, out Latch? latch))
		{
			latch = new Latch();
			KeyLatches[action] = latch;
		}

		return latch.Step(down, Engine_Accessibility.Toggles(group), playing);
	}

	/// <summary>A controller's four toggled inputs: LT, LB, RT, Back.</summary>
	private sealed class PadLatches
	{
		public readonly Latch LeftTrigger = new();
		public readonly Latch LeftShoulder = new();
		public readonly Latch RightTrigger = new();
		public readonly Latch Back = new();
	}

	private static readonly Dictionary<int, PadLatches> Pads = new();

	/// <summary>A trigger reads as held past this (of 255), as the guest's own threshold.</summary>
	public const uint TriggerDown = 30;

	/// <summary>
	/// One controller's buttons and triggers through its latches: the toggled inputs read held (all the
	/// way) while latched. Pure apart from the latches it keeps per <paramref name="joypad"/>.
	/// </summary>
	public static void Apply(int joypad, ref uint buttons, ref uint leftTrigger, ref uint rightTrigger,
		Engine_Accessibility.Toggle toggles, bool playing, uint leftShoulderBit, uint backBit)
	{
		if (toggles == Engine_Accessibility.Toggle.None && !Pads.ContainsKey(joypad))
		{
			return;
		}

		if (!Pads.TryGetValue(joypad, out PadLatches? latches))
		{
			latches = new PadLatches();
			Pads[joypad] = latches;
		}

		bool lockOn = (toggles & Engine_Accessibility.Toggle.LockOn) != 0;
		bool aim = (toggles & Engine_Accessibility.Toggle.Aim) != 0;
		bool wheels = (toggles & Engine_Accessibility.Toggle.Wheels) != 0;

		leftTrigger = Trigger(latches.LeftTrigger, leftTrigger, lockOn, playing);
		rightTrigger = Trigger(latches.RightTrigger, rightTrigger, wheels, playing);
		buttons = Bit(latches.LeftShoulder, buttons, leftShoulderBit, aim, playing);
		buttons = Bit(latches.Back, buttons, backBit, wheels, playing);
	}

	private static uint Trigger(Latch latch, uint value, bool on, bool playing)
	{
		bool held = latch.Step(value > TriggerDown, on, playing);
		return on && playing ? (held ? 255u : 0u) : value;
	}

	private static uint Bit(Latch latch, uint buttons, uint bit, bool on, bool playing)
	{
		bool held = latch.Step((buttons & bit) != 0u, on, playing);
		return on && playing ? (held ? buttons | bit : buttons & ~bit) : buttons;
	}

	/// <summary>Lets every latch go (a session's end; tests).</summary>
	public static void Reset()
	{
		KeyLatches.Clear();
		Pads.Clear();
	}
}
