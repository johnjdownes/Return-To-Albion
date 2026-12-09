using GdUnit4;
using Refii.Core;
using Refii.Game;
using static GdUnit4.Assertions;

namespace Refii.Tests.Game;

/// <summary>
/// HOLD-TO-TOGGLE (9B-2a AAA-33): a press latches and the next lets go; off, or out of play, the raw
/// input passes and the latch clears; a controller's triggers and buttons read held while latched.
/// </summary>
[TestSuite]
public class GameHoldToggleTests
{
	private const uint LeftShoulder = 1u << 8;
	private const uint Back = 1u << 5;

	[TestCase]
	public void APressLatchesAndTheNextLetsGo()
	{
		var latch = new GameHoldToggle.Latch();
		AssertThat(latch.Step(true, on: true, playing: true)).IsTrue();
		AssertThat(latch.Step(false, on: true, playing: true)).IsTrue();
		AssertThat(latch.Step(false, on: true, playing: true)).IsTrue();
		AssertThat(latch.Step(true, on: true, playing: true)).IsFalse();
		AssertThat(latch.Step(true, on: true, playing: true)).IsFalse();
		AssertThat(latch.Step(false, on: true, playing: true)).IsFalse();
	}

	[TestCase]
	public void OffOrOutOfPlayTheRawInputPassesAndTheLatchClears()
	{
		var latch = new GameHoldToggle.Latch();
		AssertThat(latch.Step(true, on: false, playing: true)).IsTrue();
		AssertThat(latch.Step(false, on: false, playing: true)).IsFalse();

		latch.Step(true, on: true, playing: true);
		latch.Step(false, on: true, playing: true);
		AssertThat(latch.Latched).IsTrue();
		AssertThat(latch.Step(false, on: true, playing: false)).IsFalse();
		AssertThat(latch.Latched).IsFalse();

		// Back in play, nothing is held until a fresh press.
		AssertThat(latch.Step(false, on: true, playing: true)).IsFalse();
	}

	[TestCase]
	public void AHeldPressCarriedIntoPlayDoesNotLatch()
	{
		var latch = new GameHoldToggle.Latch();
		latch.Step(true, on: true, playing: false);
		AssertThat(latch.Step(true, on: true, playing: true)).IsFalse();
		AssertThat(latch.Step(false, on: true, playing: true)).IsFalse();
	}

	[TestCase]
	public void TheKeyboardActionsBelongToTheirGroups()
	{
		AssertThat(GameHoldToggle.GroupOfAction("sprint")).IsEqual(Engine_Accessibility.Toggle.Sprint);
		AssertThat(GameHoldToggle.GroupOfAction("target_lock")).IsEqual(Engine_Accessibility.Toggle.LockOn);
		AssertThat(GameHoldToggle.GroupOfAction("first_person")).IsEqual(Engine_Accessibility.Toggle.Aim);
		AssertThat(GameHoldToggle.GroupOfAction("spells_menu")).IsEqual(Engine_Accessibility.Toggle.Wheels);
		AssertThat(GameHoldToggle.GroupOfAction("expression_wheel")).IsEqual(Engine_Accessibility.Toggle.Wheels);
		AssertThat(GameHoldToggle.GroupOfAction("jump")).IsEqual(Engine_Accessibility.Toggle.None);
	}

	[TestCase]
	public void AControllersTriggersAndButtonsLatch()
	{
		GameHoldToggle.Reset();
		try
		{
			var toggles = Engine_Accessibility.Toggle.LockOn | Engine_Accessibility.Toggle.Aim;
			uint buttons = LeftShoulder, lt = 200, rt = 200;
			GameHoldToggle.Apply(7, ref buttons, ref lt, ref rt, toggles, true, LeftShoulder, Back);
			AssertThat(lt).IsEqual(255u);
			AssertThat(buttons & LeftShoulder).IsEqual(LeftShoulder);
			AssertThat(rt).IsEqual(200u);

			// Let go: the latched inputs stay held; the right trigger, not toggled, follows the hand.
			buttons = 0; lt = 0; rt = 0;
			GameHoldToggle.Apply(7, ref buttons, ref lt, ref rt, toggles, true, LeftShoulder, Back);
			AssertThat(lt).IsEqual(255u);
			AssertThat(buttons & LeftShoulder).IsEqual(LeftShoulder);
			AssertThat(rt).IsEqual(0u);

			// A trigger under the guest's threshold is not a press.
			lt = GameHoldToggle.TriggerDown;
			GameHoldToggle.Apply(7, ref buttons, ref lt, ref rt, toggles, true, LeftShoulder, Back);
			AssertThat(lt).IsEqual(255u);

			// A second press lets go.
			buttons = LeftShoulder; lt = 255;
			GameHoldToggle.Apply(7, ref buttons, ref lt, ref rt, toggles, true, LeftShoulder, Back);
			AssertThat(lt).IsEqual(0u);
			AssertThat(buttons & LeftShoulder).IsEqual(0u);

			// Out of play the raw state passes.
			buttons = 0; lt = 90;
			GameHoldToggle.Apply(7, ref buttons, ref lt, ref rt, toggles, false, LeftShoulder, Back);
			AssertThat(lt).IsEqual(90u);
		}
		finally
		{
			GameHoldToggle.Reset();
		}
	}

	[TestCase]
	public void WithNoTogglesTheControllerIsUntouched()
	{
		GameHoldToggle.Reset();
		uint buttons = Back | LeftShoulder, lt = 120, rt = 40;
		GameHoldToggle.Apply(3, ref buttons, ref lt, ref rt, Engine_Accessibility.Toggle.None, true, LeftShoulder, Back);
		AssertThat(buttons).IsEqual(Back | LeftShoulder);
		AssertThat(lt).IsEqual(120u);
		AssertThat(rt).IsEqual(40u);
	}
}
