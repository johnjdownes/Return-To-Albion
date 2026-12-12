using System;
using System.Collections.Generic;
using GdUnit4;
using Refii.Core;
using Refii.Game;
using Refii.Ui;
using static GdUnit4.Assertions;

namespace Refii.Tests.Input;

/// <summary>
/// Host-side input decisions kept pure so they run without a window: the host's own presses past the focus gate,
/// who writes the mouse mode, the longest-prefix options page lookup and the confirm swap on mod button reads.
/// </summary>
[TestSuite]
public sealed class HostInputFixTests
{
	/// <summary>The focus-loss pause's Start has to reach pad 0 while the devices are muted.</summary>
	[TestCase]
	public void AHostPressReachesTheBothButtonMasks()
	{
		var state = new GameInput.PadState { Buttons = GameInput.ButtonA, PhysicalButtons = GameInput.ButtonA };
		GameInput.FoldHostPress(ref state, GameInput.PadStart);
		AssertThat(state.Buttons).IsEqual(GameInput.ButtonA | GameInput.PadStart);
		AssertThat(state.PhysicalButtons).IsEqual(GameInput.ButtonA | GameInput.PadStart);

		var idle = new GameInput.PadState();
		GameInput.FoldHostPress(ref idle, 0u);
		AssertThat(idle.Buttons).IsEqual(0u);
	}

	/// <summary>Photo Mode and a title's device-owning interaction manage the mouse mode themselves.</summary>
	[TestCase]
	public void TheMouseModeIsLeftToItsOtherOwners()
	{
		AssertThat(GameInput.WritesMouseMode(false, false, false)).IsTrue();
		AssertThat(GameInput.WritesMouseMode(true, false, false)).IsFalse();
		AssertThat(GameInput.WritesMouseMode(false, true, false)).IsFalse();
		AssertThat(GameInput.WritesMouseMode(false, false, true)).IsFalse();
	}

	/// <summary>A prefix of another prefix, registered first, must not shadow it.</summary>
	[TestCase]
	public void TheLongestRegisteredPrefixWins()
	{
		Func<string, Engine_UiHostOptionsPage?> shortOne = _ => null;
		Func<string, Engine_UiHostOptionsPage?> longOne = _ => null;
		var openers = new List<KeyValuePair<string, Func<string, Engine_UiHostOptionsPage?>>>
		{
			new("options:controller", shortOne),
			new("options:controller-sticks", longOne),
		};

		var sticks = Engine_UiHostOptionsPage.Longest(openers, "options:controller-sticks");
		AssertThat(sticks!.Value.Prefix).IsEqual("options:controller-sticks");
		AssertThat(ReferenceEquals(sticks.Value.Resolve, longOne)).IsTrue();

		var controller = Engine_UiHostOptionsPage.Longest(openers, "options:controller");
		AssertThat(controller!.Value.Prefix).IsEqual("options:controller");
		AssertThat(Engine_UiHostOptionsPage.Longest(openers, "options:audio")).IsNull();
	}

	/// <summary>A mod's button read goes through the same swap and remap as the guest's pad.</summary>
	[TestCase]
	public void TheConfirmSwapAppliesBeforeTheRemap()
	{
		const uint a = 0x1000u, b = 0x2000u;
		var remap = new Engine_PadRemap();
		uint buttons = a, left = 0, right = 0;
		GameInput.SwapAndRemap(true, remap, ref buttons, ref left, ref right);
		AssertThat(buttons).IsEqual(b);

		buttons = a;
		GameInput.SwapAndRemap(false, remap, ref buttons, ref left, ref right);
		AssertThat(buttons).IsEqual(a);

		// The remap sees the swapped button: B pressing X, so a Nintendo A (south bit) ends up on X.
		remap.Set(PadInput.X, new[] { PadInput.B });
		buttons = a;
		GameInput.SwapAndRemap(true, remap, ref buttons, ref left, ref right);
		AssertThat((buttons & 0x4000u) != 0u).IsTrue();
	}
}
