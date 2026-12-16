using GdUnit4;
using Godot;
using Refii.Game;
using Refii.Ui;
using static GdUnit4.Assertions;
using Refii.Titles.Fable2;

namespace Refii.Tests;

/// <summary>A touchscreen as an input device: the UI's touch mode and the wheel's levels its controls follow.</summary>
[TestSuite]
public sealed class GameInputTouchTests
{
    /// <summary>The wheel's two levels: a top-level select enters a group; inside one, Back returns and anything else performs.</summary>
    [TestCase]
    public void WheelSelectsFollowTheLevel()
    {
        AssertThat(GameUi.WheelSelectStep(false, 2)).IsEqual((true, false));  // Fun: into the group
        AssertThat(GameUi.WheelSelectStep(true, 3)).IsEqual((true, true));    // Dance: performed
        AssertThat(GameUi.WheelSelectStep(true, 7)).IsEqual((false, false));  // Back: to the top
        AssertThat(GameUi.WheelSelectStep(true, -1)).IsEqual((true, false));  // nothing pointed
    }

    /// <summary>Touch is a pointer for the menus but keeps the pad's prompts; a key or a pad takes the mode back.</summary>
    [TestCase]
    public void TouchModeKeepsPadPrompts()
    {
        bool savedKeys = Engine_UiInputMode.KeyboardMouse, savedTouch = Engine_UiInputMode.Touch;
        try
        {
            Engine_UiInputMode.KeyboardMouse = false;
            int generation = Engine_UiInputMode.Generation;
            Engine_UiInputMode.Touch = true;
            AssertThat(Engine_UiInputMode.KeyboardMouse).IsTrue();
            AssertThat(Engine_UiInputMode.Keycaps).IsFalse();
            AssertThat(Engine_UiInputMode.Generation).IsEqual(generation + 1);
            Engine_UiInputMode.KeyboardMouse = true;
            AssertThat(Engine_UiInputMode.Touch).IsFalse();
            AssertThat(Engine_UiInputMode.Keycaps).IsTrue();
            Engine_UiInputMode.Touch = true;
            Engine_UiInputMode.KeyboardMouse = false;
            AssertThat(Engine_UiInputMode.Touch).IsFalse();
            AssertThat(Engine_UiInputMode.KeyboardMouse).IsFalse();
        }
        finally
        {
            Engine_UiInputMode.KeyboardMouse = savedKeys;
            if (savedTouch) Engine_UiInputMode.Touch = true;
        }
    }

    /// <summary>The menus' ring cursor, with its A, stands for the pad and for touch; the keyboard and mouse go without it.</summary>
    [TestCase]
    public void TouchKeepsTheMenuCursor()
    {
        bool savedKeys = Engine_UiInputMode.KeyboardMouse, savedTouch = Engine_UiInputMode.Touch;
        try
        {
            Engine_UiInputMode.KeyboardMouse = false;
            AssertThat(Engine_FrontEndMenuView.CursorForDevice).IsTrue();
            Engine_UiInputMode.Touch = true;
            AssertThat(Engine_FrontEndMenuView.CursorForDevice).IsTrue();
            Engine_UiInputMode.KeyboardMouse = true;
            AssertThat(Engine_FrontEndMenuView.CursorForDevice).IsFalse();
        }
        finally
        {
            Engine_UiInputMode.KeyboardMouse = savedKeys;
            if (savedTouch) Engine_UiInputMode.Touch = true;
        }
    }

    /// <summary>The cursor is captured in play whichever device is used, when nothing else takes it.</summary>
    [TestCase]
    public void MouseCapturedInPlayForEitherDevice()
    {
        AssertThat(GameInput.ShouldCaptureMouse(mouseInput: true, mouseLock: true, devices: true, playing: true, mapHasMouse: false, overlay: false, keyboardMouse: true, blocksInput: false, keyboardCaptured: false, touch: false)).IsTrue();
        AssertThat(GameInput.ShouldCaptureMouse(mouseInput: true, mouseLock: true, devices: true, playing: true, mapHasMouse: false, overlay: false, keyboardMouse: false, blocksInput: false, keyboardCaptured: false, touch: false)).IsTrue();
    }

    /// <summary>An overlay (RT spell blade, wheel) keeps the cursor hidden with a controller, and frees it for the mouse.</summary>
    [TestCase]
    public void OverlayFreesCursorOnlyForKeyboardMouse()
    {
        AssertThat(GameInput.ShouldCaptureMouse(mouseInput: true, mouseLock: true, devices: true, playing: true, mapHasMouse: false, overlay: true, keyboardMouse: false, blocksInput: false, keyboardCaptured: false, touch: false)).IsTrue();
        AssertThat(GameInput.ShouldCaptureMouse(mouseInput: true, mouseLock: true, devices: true, playing: true, mapHasMouse: false, overlay: true, keyboardMouse: true, blocksInput: false, keyboardCaptured: false, touch: false)).IsFalse();
    }

    /// <summary>Touch, a blocking dev menu, its keyboard, and the disabled mouse, lock or devices all release the cursor.</summary>
    [TestCase]
    public void MouseReleasedWhenSomethingElseTakesIt()
    {
        AssertThat(GameInput.ShouldCaptureMouse(mouseInput: true, mouseLock: true, devices: true, playing: true, mapHasMouse: false, overlay: false, keyboardMouse: true, blocksInput: false, keyboardCaptured: false, touch: true)).IsFalse();
        AssertThat(GameInput.ShouldCaptureMouse(mouseInput: true, mouseLock: true, devices: true, playing: true, mapHasMouse: false, overlay: false, keyboardMouse: true, blocksInput: true, keyboardCaptured: false, touch: false)).IsFalse();
        AssertThat(GameInput.ShouldCaptureMouse(mouseInput: true, mouseLock: true, devices: true, playing: true, mapHasMouse: false, overlay: false, keyboardMouse: true, blocksInput: false, keyboardCaptured: true, touch: false)).IsFalse();
        AssertThat(GameInput.ShouldCaptureMouse(mouseInput: false, mouseLock: true, devices: true, playing: true, mapHasMouse: false, overlay: false, keyboardMouse: true, blocksInput: false, keyboardCaptured: false, touch: false)).IsFalse();
        AssertThat(GameInput.ShouldCaptureMouse(mouseInput: true, mouseLock: false, devices: true, playing: true, mapHasMouse: false, overlay: false, keyboardMouse: true, blocksInput: false, keyboardCaptured: false, touch: false)).IsFalse();
        AssertThat(GameInput.ShouldCaptureMouse(mouseInput: true, mouseLock: true, devices: false, playing: true, mapHasMouse: false, overlay: false, keyboardMouse: true, blocksInput: false, keyboardCaptured: false, touch: false)).IsFalse();
    }

    /// <summary>Outside play the cursor is captured only for a guest map the mouse drives.</summary>
    [TestCase]
    public void MouseCapturedOutsidePlayOnlyForMap()
    {
        AssertThat(GameInput.ShouldCaptureMouse(mouseInput: true, mouseLock: true, devices: true, playing: false, mapHasMouse: false, overlay: false, keyboardMouse: true, blocksInput: false, keyboardCaptured: false, touch: false)).IsFalse();
        AssertThat(GameInput.ShouldCaptureMouse(mouseInput: true, mouseLock: true, devices: true, playing: false, mapHasMouse: true, overlay: false, keyboardMouse: true, blocksInput: false, keyboardCaptured: false, touch: false)).IsTrue();
    }

    /// <summary>A free cursor is hidden only for a focused controller user with no dev tool or touchscreen.</summary>
    [TestCase]
    public void FreeCursorHiddenOnlyForController()
    {
        const Godot.Input.MouseModeEnum hidden = Godot.Input.MouseModeEnum.Hidden;
        const Godot.Input.MouseModeEnum visible = Godot.Input.MouseModeEnum.Visible;
        AssertThat(GameInput.FreeCursorMode(mouseInput: true, keyboardMouse: false, touch: false, devices: true, blocksInput: false, keyboardCaptured: false)).IsEqual(hidden);
        AssertThat(GameInput.FreeCursorMode(mouseInput: true, keyboardMouse: true, touch: false, devices: true, blocksInput: false, keyboardCaptured: false)).IsEqual(visible);
        AssertThat(GameInput.FreeCursorMode(mouseInput: true, keyboardMouse: true, touch: true, devices: true, blocksInput: false, keyboardCaptured: false)).IsEqual(visible);
        AssertThat(GameInput.FreeCursorMode(mouseInput: true, keyboardMouse: false, touch: false, devices: false, blocksInput: false, keyboardCaptured: false)).IsEqual(visible);
        AssertThat(GameInput.FreeCursorMode(mouseInput: true, keyboardMouse: false, touch: false, devices: true, blocksInput: true, keyboardCaptured: false)).IsEqual(visible);
        AssertThat(GameInput.FreeCursorMode(mouseInput: true, keyboardMouse: false, touch: false, devices: true, blocksInput: false, keyboardCaptured: true)).IsEqual(visible);
        AssertThat(GameInput.FreeCursorMode(mouseInput: false, keyboardMouse: false, touch: false, devices: true, blocksInput: false, keyboardCaptured: false)).IsEqual(visible);
    }

    /// <summary>The press that reveals a hidden cursor is swallowed, so it never clicks a menu row.</summary>
    [TestCase]
    public void RevealClickSwallowedOnlyWhileHiddenForController()
    {
        AssertThat(GameInput.SwallowsRevealClick(true, false, Godot.Input.MouseModeEnum.Hidden)).IsTrue();
        AssertThat(GameInput.SwallowsRevealClick(false, false, Godot.Input.MouseModeEnum.Hidden)).IsFalse();
        AssertThat(GameInput.SwallowsRevealClick(true, true, Godot.Input.MouseModeEnum.Hidden)).IsFalse();
        AssertThat(GameInput.SwallowsRevealClick(true, false, Godot.Input.MouseModeEnum.Visible)).IsFalse();
        AssertThat(GameInput.SwallowsRevealClick(true, false, Godot.Input.MouseModeEnum.Captured)).IsFalse();
    }

    /// <summary>A trigger rest or a light touch at or below the game's 30/255 press threshold keeps the device.</summary>
    [TestCase]
    public void LightTriggerBelowThresholdDoesNotSwitchToPad()
    {
        AssertThat(GameInput.AxisSwitchesToPad(axis: JoyAxis.TriggerRight, value: 0f)).IsFalse();
        AssertThat(GameInput.AxisSwitchesToPad(axis: JoyAxis.TriggerRight, value: 0.10f)).IsFalse();
        AssertThat(GameInput.AxisSwitchesToPad(axis: JoyAxis.TriggerRight, value: 30f / 255f)).IsFalse();
    }

    /// <summary>A pressed-once press outlives its hold time until a publish carried it, then ends; a new press re-arms.</summary>
    [TestCase]
    public void PressedOnceStaysDownUntilPublished()
    {
        var hold = new GameInput.PressOnceHold();
        hold.Arm(buttons: 8, now: 0, holdMs: 120);
        // Unpublished: held past its 120 ms (a slow background frame), up to the wait limit.
        AssertThat(hold.Held(now: 500)).IsEqual(8u);
        AssertThat(hold.Held(now: GameInput.PressOnceMaxWaitMs)).IsEqual(0u);
        // The hold runs from the first publish: published at 500, still down at 600, gone at 620.
        hold.NotePublished(now: 500);
        AssertThat(hold.Held(now: 600)).IsEqual(8u);
        AssertThat(hold.Held(now: 620)).IsEqual(0u);
        // A later publish does not extend it; a new press re-arms.
        hold.NotePublished(now: 610);
        AssertThat(hold.Held(now: 625)).IsEqual(0u);
        hold.Arm(buttons: 4, now: 10000, holdMs: 120);
        AssertThat(hold.Held(now: 10500)).IsEqual(4u);
    }

    /// <summary>A first trigger pull past the threshold claims a free pad, like a button; a rest, a light touch and nothing do not.</summary>
    [TestCase]
    public void TriggerPastThresholdClaimsAFreePad()
    {
        AssertThat(GameInput.ClaimsFreePad(buttons: 0, leftTrigger: 0, rightTrigger: 31)).IsTrue();
        AssertThat(GameInput.ClaimsFreePad(buttons: 0, leftTrigger: 31, rightTrigger: 0)).IsTrue();
        AssertThat(GameInput.ClaimsFreePad(buttons: 0, leftTrigger: 30, rightTrigger: 30)).IsFalse();
        AssertThat(GameInput.ClaimsFreePad(buttons: 0, leftTrigger: 0, rightTrigger: 0)).IsFalse();
        AssertThat(GameInput.ClaimsFreePad(buttons: 1, leftTrigger: 0, rightTrigger: 0)).IsTrue();
    }

    /// <summary>A trigger just past the press threshold makes the controller the device, on either trigger.</summary>
    [TestCase]
    public void TriggerPastThresholdSwitchesToPad()
    {
        AssertThat(GameInput.AxisSwitchesToPad(axis: JoyAxis.TriggerRight, value: 0.125f)).IsTrue();
        AssertThat(GameInput.AxisSwitchesToPad(axis: JoyAxis.TriggerLeft, value: 0.2f)).IsTrue();
    }

    /// <summary>Sticks still need a deliberate push past half travel, in either direction.</summary>
    [TestCase]
    public void SticksNeedADeliberatePush()
    {
        AssertThat(GameInput.AxisSwitchesToPad(axis: JoyAxis.LeftX, value: 0.3f)).IsFalse();
        AssertThat(GameInput.AxisSwitchesToPad(axis: JoyAxis.LeftX, value: -0.6f)).IsTrue();
        AssertThat(GameInput.AxisSwitchesToPad(axis: JoyAxis.RightY, value: 0.49f)).IsFalse();
    }

    /// <summary>The pad is the device no later than the guest counts the right trigger as held (the spell blade).</summary>
    [TestCase]
    public void PadIsTheDeviceNoLaterThanTheTriggerCountsAsHeld()
    {
        for (var b = 0; b <= 255; b++)
        {
            var value = b / 255f;
            if (Mathf.RoundToInt(value * 255f) > 30)
                AssertThat(GameInput.AxisSwitchesToPad(axis: JoyAxis.TriggerRight, value: value)).IsTrue();
        }
    }
}
