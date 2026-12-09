namespace Refii.Tests.Launcher;

using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using Refii.Launcher;
using Refii.Launcher.Core;
using static GdUnit4.Assertions;

/// <summary>
/// THE LAUNCHER ON A CONTROLLER (9B-2b AAA-37): the bumpers' wrap, what counts as a controller press, the left
/// stick on the ui actions, and every control of the settings panel reachable by focus.
/// </summary>
[TestSuite]
public class LauncherPadNavigationTests
{
	[TestCase]
	public void TheBumpersWrapAroundTheTabs()
	{
		string[] tabs = { "Display", "Graphics", "Audio" };
		AssertThat(LauncherPadNavigation.Step(tabs, "Display", 1)).IsEqual("Graphics");
		AssertThat(LauncherPadNavigation.Step(tabs, "Audio", 1)).IsEqual("Display");
		AssertThat(LauncherPadNavigation.Step(tabs, "Display", -1)).IsEqual("Audio");
		AssertThat(LauncherPadNavigation.Step(tabs, "Hidden", 1)).IsEqual("Display");
		AssertThat(LauncherPadNavigation.Step(System.Array.Empty<string>(), "Display", 1)).IsEqual("Display");
	}

	[TestCase, RequireGodotRuntime]
	public void AControllerPressIsAButtonDownOrALeftStickPushed()
	{
		AssertThat(LauncherPadNavigation.IsPadPress(new InputEventJoypadButton { ButtonIndex = JoyButton.A, Pressed = true })).IsTrue();
		AssertThat(LauncherPadNavigation.IsPadPress(new InputEventJoypadButton { ButtonIndex = JoyButton.A, Pressed = false })).IsFalse();
		AssertThat(LauncherPadNavigation.IsPadPress(new InputEventJoypadMotion { Axis = JoyAxis.LeftY, AxisValue = 0.8f })).IsTrue();
		AssertThat(LauncherPadNavigation.IsPadPress(new InputEventJoypadMotion { Axis = JoyAxis.LeftY, AxisValue = 0.2f })).IsFalse();
		AssertThat(LauncherPadNavigation.IsPadPress(new InputEventJoypadMotion { Axis = JoyAxis.TriggerRight, AxisValue = 1f })).IsFalse();
		AssertThat(LauncherPadNavigation.IsPadPress(new InputEventKey { Keycode = Key.Enter, Pressed = true })).IsFalse();
	}

	[TestCase, RequireGodotRuntime]
	public void TheLeftStickMovesFocusAsTheDpadDoes()
	{
		LauncherPadNavigation.EnsureStickActions();
		LauncherPadNavigation.EnsureStickActions();
		foreach ((string action, JoyAxis axis, float direction) in new[]
		{
			("ui_left", JoyAxis.LeftX, -1f), ("ui_right", JoyAxis.LeftX, 1f),
			("ui_up", JoyAxis.LeftY, -1f), ("ui_down", JoyAxis.LeftY, 1f),
		})
		{
			int matches = InputMap.ActionGetEvents(action).OfType<InputEventJoypadMotion>()
				.Count(motion => motion.Axis == axis && Mathf.Sign(motion.AxisValue) == Mathf.Sign(direction));
			AssertThat(matches).OverrideFailureMessage($"{action} has {matches} left-stick events").IsEqual(1);
		}
	}

	[TestCase, RequireGodotRuntime]
	public void AButtonWithoutFocusIsMadeReachableAndAScrollListFollowsFocus()
	{
		var holder = new VBoxContainer();
		var button = new Button { FocusMode = Control.FocusModeEnum.None };
		var scroll = new ScrollContainer();
		holder.AddChild(button);
		holder.AddChild(scroll);
		AssertThat(LauncherPadNavigation.Unreachable(holder).Count).IsEqual(1);
		LauncherPadNavigation.MakeReachable(holder);
		AssertThat(button.FocusMode).IsEqual(Control.FocusModeEnum.All);
		AssertThat(scroll.FollowFocus).IsTrue();
		AssertThat(LauncherPadNavigation.Unreachable(holder).Count).IsEqual(0);
		holder.Free();
	}

	[TestCase, RequireGodotRuntime]
	public async Task EverySettingsControlIsReachableAndTheBumpersStepTheTabs()
	{
		var tree = (SceneTree)Engine.GetMainLoop();
		var holder = new Control { Size = new Vector2(900, 700) };
		var panel = new SettingsPanel { Size = new Vector2(900, 700) };
		holder.AddChild(panel);
		tree.Root.AddChild(holder);
		try
		{
			panel.Configure(null, 16, SmartStyle.FromTheme(Colors.White, Colors.Black));
			holder.AddChild(new LauncherPadNavigation { Settings = () => panel });
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

			AssertThat(LauncherPadNavigation.Unreachable(holder).Select(c => c.GetPath().ToString()).ToList()).IsEmpty();
			AssertThat(LauncherPadNavigation.FirstFocusable(holder)).IsNotNull();

			var tabs = panel.ShownTabs();
			SettingsTab first = panel.ActiveTab;
			panel.CycleTab(1);
			AssertThat(panel.ActiveTab).IsEqual(LauncherPadNavigation.Step(tabs, first, 1));
			panel.CycleTab(-1);
			AssertThat(panel.ActiveTab).IsEqual(first);
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			AssertThat(LauncherPadNavigation.Unreachable(holder).Count).IsEqual(0);
		}
		finally
		{
			holder.QueueFree();
		}
	}
}
