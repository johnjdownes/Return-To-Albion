using Godot;
using GdUnit4;
using Refii.Game;
using static GdUnit4.Assertions;

namespace Refii.Tests;

/// <summary>
/// Where the F5 readout stands, on phones and multi-monitor desktops, in each of its four corners; its
/// layouts, its lows and its rebindable key (9B-1a AAA-30).
/// </summary>
[TestSuite]
public sealed class PerfOverlayPlacementTests
{
    /// <summary>A phone's cutout in the left edge pushes the panel past it.</summary>
    [TestCase]
    public void PhoneCutoutMovesThePanelPastIt()
    {
        var window = new Rect2I(0, 0, 2340, 1080);
        var safe = new Rect2I(80, 0, 2260, 1080);
        AssertThat(GamePerfOverlay.SafeAreaOffset(safe, window)).IsEqual(new Vector2I(80, 0));
    }

    /// <summary>A screen with no cutout leaves the panel at the window's corner.</summary>
    [TestCase]
    public void WholeScreenSafeAreaLeavesThePanelAtTheCorner()
    {
        var window = new Rect2I(0, 0, 2560, 1440);
        AssertThat(GamePerfOverlay.SafeAreaOffset(window, window)).IsEqual(Vector2I.Zero);
    }

    /// <summary>A fullscreen window on a primary screen placed at (2560, 1440) keeps the panel on screen.</summary>
    [TestCase]
    public void PrimaryScreenAwayFromTheDesktopOriginKeepsThePanelInTheWindow()
    {
        var window = new Rect2I(2560, 1440, 2560, 1440);
        var safe = new Rect2I(2560, 1440, 2560, 1440);
        AssertThat(GamePerfOverlay.SafeAreaOffset(safe, window)).IsEqual(Vector2I.Zero);
    }

    /// <summary>A window on another monitor than the safe area's ignores it.</summary>
    [TestCase]
    public void WindowOnAnotherMonitorIgnoresTheSafeArea()
    {
        var window = new Rect2I(0, 1440, 2560, 1440);
        var safe = new Rect2I(2560, 1440, 2560, 1440);
        AssertThat(GamePerfOverlay.SafeAreaOffset(safe, window)).IsEqual(Vector2I.Zero);
    }

    /// <summary>A desktop panel along the top of the screen moves a fullscreen window's readout below it.</summary>
    [TestCase]
    public void TopTaskbarMovesThePanelBelowIt()
    {
        var window = new Rect2I(2560, 1440, 2560, 1440);
        var safe = new Rect2I(2560, 1484, 2560, 1396);
        AssertThat(GamePerfOverlay.SafeAreaOffset(safe, window)).IsEqual(new Vector2I(0, 44));
    }

    /// <summary>An empty safe area or window leaves the panel at the corner.</summary>
    [TestCase]
    public void EmptyRectanglesLeaveThePanelAtTheCorner()
    {
        var window = new Rect2I(0, 0, 1280, 720);
        AssertThat(GamePerfOverlay.SafeAreaOffset(new Rect2I(0, 0, 0, 0), window)).IsEqual(Vector2I.Zero);
        AssertThat(GamePerfOverlay.SafeAreaOffset(window, new Rect2I(0, 0, 0, 0))).IsEqual(Vector2I.Zero);
    }

    /// <summary>The far side of a cutout on the right keeps a right-hand panel clear of it.</summary>
    [TestCase]
    public void FarSafeAreaMarginIsTheCutoutOnTheOtherSide()
    {
        var window = new Rect2I(0, 0, 2340, 1080);
        AssertThat(GamePerfOverlay.SafeAreaFarOffset(new Rect2I(0, 0, 2260, 1040), window)).IsEqual(new Vector2I(80, 40));
        AssertThat(GamePerfOverlay.SafeAreaFarOffset(window, window)).IsEqual(Vector2I.Zero);
        AssertThat(GamePerfOverlay.SafeAreaFarOffset(new Rect2I(0, 0, 0, 0), window)).IsEqual(Vector2I.Zero);
    }

    /// <summary>Each of the four corners stands the panel 12 units in from it, inside the safe area (AAA-30).</summary>
    [TestCase]
    public void EachCornerPlacesThePanelInsideTheSafeArea()
    {
        var panel = new Vector2(200, 100);
        var canvas = new Vector2(1920, 1080);
        var near = new Vector2(40, 0);
        var far = new Vector2(0, 30);
        AssertThat(GamePerfOverlay.CornerPosition(GamePerfOverlay.TopLeft, panel, canvas, near, far)).IsEqual(new Vector2(52, 12));
        AssertThat(GamePerfOverlay.CornerPosition(GamePerfOverlay.TopRight, panel, canvas, near, far)).IsEqual(new Vector2(1708, 12));
        AssertThat(GamePerfOverlay.CornerPosition(GamePerfOverlay.BottomLeft, panel, canvas, near, far)).IsEqual(new Vector2(52, 938));
        AssertThat(GamePerfOverlay.CornerPosition(GamePerfOverlay.BottomRight, panel, canvas, near, far)).IsEqual(new Vector2(1708, 938));
        // A panel larger than the canvas still starts on it.
        AssertThat(GamePerfOverlay.CornerPosition(GamePerfOverlay.BottomRight, new Vector2(4000, 4000), canvas, near, far)).IsEqual(Vector2.Zero);
    }

    /// <summary>A stored layout or corner reads as one the overlay knows; anything else as the default.</summary>
    [TestCase]
    public void StoredLayoutAndCornerReadAsKnownOnes()
    {
        AssertThat(GamePerfOverlay.ModeOf("\"GRAPH\"")).IsEqual(GamePerfOverlay.Graph);
        AssertThat(GamePerfOverlay.ModeOf("compact")).IsEqual(GamePerfOverlay.Compact);
        AssertThat(GamePerfOverlay.ModeOf("bogus")).IsEqual(GamePerfOverlay.Detailed);
        AssertThat(GamePerfOverlay.ModeOf(null)).IsEqual(GamePerfOverlay.Detailed);
        AssertThat(GamePerfOverlay.CornerOf("bottom_right")).IsEqual(GamePerfOverlay.BottomRight);
        AssertThat(GamePerfOverlay.CornerOf("middle")).IsEqual(GamePerfOverlay.TopLeft);
        // The launcher's lists offer exactly these.
        AssertThat(Refii.Launcher.Core.RuntimeCVarSet.TryGet(GamePerfOverlay.ModeKey, out var mode)).IsTrue();
        AssertThat(mode!.AllowedValues).IsEqual("compact|Compact,detailed|Detailed,graph|Graph");
        AssertThat(mode.DefaultValue).IsEqual(GamePerfOverlay.Detailed);
        AssertThat(mode.ApplyTiming).IsEqual(Refii.Launcher.Core.SettingApplyTiming.Live);
        AssertThat(Refii.Launcher.Core.RuntimeCVarSet.TryGet(GamePerfOverlay.CornerKey, out var corner)).IsTrue();
        AssertThat(corner!.DefaultValue).IsEqual(GamePerfOverlay.TopLeft);
        var shown = Refii.Launcher.Core.SettingMetadata.Classify(corner);
        AssertThat(shown.Tab).IsEqual(Refii.Launcher.Core.SettingsTab.Display);
        AssertThat(shown.Section).IsEqual("Advanced Display");
        AssertThat(shown.Tier).IsEqual(Refii.Launcher.Core.SettingTier.Advanced);
    }

    /// <summary>The compact and graph lines read the frame-time window's average and lows.</summary>
    [TestCase]
    public void TheLinesCarryTheAverageAndTheLows()
    {
        var stats = new Refii.Core.Engine_FrameTimeStats();
        AssertThat(GamePerfOverlay.CompactLine(stats)).IsEqual("-- fps");
        // 989 frames of 10 ms, 9 of 25 ms and 2 of 100 ms: the 1% low is a 25 ms frame, the 0.1% low a 100 ms one.
        for (int i = 0; i < 1000; ++i)
        {
            stats.Add(i < 989 ? 10.0 : i < 998 ? 25.0 : 100.0);
        }

        AssertThat(GamePerfOverlay.CompactLine(stats)).IsEqual("97 fps   10.3 ms   1% low 40");
        AssertThat(GamePerfOverlay.LowsLine(stats)).IsEqual("97 fps avg   1% low 40   0.1% low 10");
    }

    /// <summary>The overlay's key is F5 in every title, rebindable as key_perf_overlay, and the launcher's text says F5.</summary>
    [TestCase]
    [RequireGodotRuntime]
    public void TheOverlaysKeyIsF5InEveryTitle()
    {
        AssertThat(GameInput.PerfOverlayAction.Name).IsEqual("perf_overlay");
        AssertThat(GameInput.PerfOverlayAction.Defaults).IsEqual("F5");
        AssertThat(GameInput.PerfOverlayAction.Press).IsEqual(GameInput.KeyPress.None);
        AssertThat(System.Array.Exists(GameInput.DefaultKeyActions, action => action.Name == "perf_overlay")).IsTrue();
        AssertThat(System.Array.Exists(new Refii.Titles.Fable3.Fable3Input().KeyActions, action => action.Name == "perf_overlay")).IsTrue();
        AssertThat(Refii.Launcher.Core.RuntimeCVarSet.TryGet("key_perf_overlay", out var key)).IsTrue();
        AssertThat(key!.DefaultValue).IsEqual("F5");
        var shown = Refii.Launcher.Core.SettingMetadata.Classify(key);
        AssertThat(shown.Tab).IsEqual(Refii.Launcher.Core.SettingsTab.Keybindings);
        AssertThat(shown.Tier).IsEqual(Refii.Launcher.Core.SettingTier.Essential);
        AssertThat(Refii.Launcher.Core.RuntimeCVarSet.TryGet("perf_overlay", out var overlay)).IsTrue();
        AssertThat(overlay!.Type).IsEqual(Refii.Launcher.Core.RuntimeCVarType.Bool);
        AssertThat(overlay.Description).Contains("F5").NotContains("F3");
        AssertThat(Refii.Launcher.Core.SettingMetadata.Classify(overlay).Label).Contains("F5");

        var f5 = new InputEventKey { Pressed = true, Keycode = Key.F5 };
        AssertThat(GameInput.Pressed(GameInput.PerfOverlayAction, f5)).IsTrue();
        AssertThat(GameInput.Pressed(GameInput.PerfOverlayAction, new InputEventKey { Pressed = true, Keycode = Key.F3 })).IsFalse();
        AssertThat(GameInput.Pressed(GameInput.PerfOverlayAction, new InputEventKey { Pressed = false, Keycode = Key.F5 })).IsFalse();
    }

	/// <summary>The readouts are as designed up to 1080p and grow with the screen above it, so they read the same at 4K.</summary>
	[TestCase]
	[RequireGodotRuntime]
	public void TheReadoutsGrowWithTheScreen()
	{
		AssertThat(GameOverlayScale.For(600f)).IsEqual(1f);
		AssertThat(GameOverlayScale.For(1080f)).IsEqual(1f);
		AssertThat(GameOverlayScale.For(1440f)).IsBetween(1.33f, 1.34f);
		AssertThat(GameOverlayScale.For(2160f)).IsEqual(2f);
		AssertThat(GameOverlayScale.For(0f)).IsEqual(1f);

		var label = AutoFree(new Godot.Label())!;
		GameOverlayScale.Size(label, 18, 5, 2f);
		AssertThat(label.GetThemeFontSize("font_size")).IsEqual(36);
		AssertThat(label.GetThemeConstant("outline_size")).IsEqual(10);
	}
}
