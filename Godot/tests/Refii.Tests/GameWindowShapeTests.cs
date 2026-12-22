using GdUnit4;
using Godot;
using Refii.Game;
using static GdUnit4.Assertions;

namespace Refii.Tests;

/// <summary>The window's size check after it is shaped (a frame dropped on Windows grows the client area).</summary>
[TestSuite]
public sealed class GameWindowShapeTests
{
    [TestCase]
    public void AWindowTheOsMadeBiggerIsAskedAgain()
    {
        AssertThat(GameWindow.WindowNeedsReassert(new Vector2I(3840, 2160), new Vector2I(3862, 2216), false)).IsTrue();
        AssertThat(GameWindow.WindowNeedsReassert(new Vector2I(1280, 720), new Vector2I(1280, 700), false)).IsTrue();
    }

    [TestCase]
    public void AWindowOfTheAskedSizeOrAFullscreenOneIsLeftAlone()
    {
        AssertThat(GameWindow.WindowNeedsReassert(new Vector2I(1920, 1080), new Vector2I(1920, 1080), false)).IsFalse();
        AssertThat(GameWindow.WindowNeedsReassert(new Vector2I(3840, 2160), new Vector2I(3862, 2216), true)).IsFalse();
        AssertThat(GameWindow.WindowNeedsReassert(Vector2I.Zero, new Vector2I(800, 600), false)).IsFalse();
    }

    [TestCase, RequireGodotRuntime]
    public void LeavingTheTreeGivesTheCollectorItsModeBack()
    {
        const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        System.Runtime.GCLatencyMode before = System.Runtime.GCSettings.LatencyMode;
        var window = new GameWindow();
        try
        {
            typeof(GameWindow).GetField("_gcLowLatency", Hidden)!.SetValue(window, true);
            typeof(GameWindow).GetField("_gcStartMode", Hidden)!.SetValue(window, System.Runtime.GCLatencyMode.Interactive);
            System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency;

            window._ExitTree();

            AssertThat(System.Runtime.GCSettings.LatencyMode == System.Runtime.GCLatencyMode.Interactive).IsTrue();
        }
        finally
        {
            System.Runtime.GCSettings.LatencyMode = before;
            window.Free();
        }
    }
}
