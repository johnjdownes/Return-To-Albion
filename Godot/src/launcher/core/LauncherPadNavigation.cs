using System;
using System.Collections.Generic;
using Godot;

namespace Refii.Launcher.Core;

/// <summary>
/// THE LAUNCHER ON A CONTROLLER (9B-2b AAA-37), for the Steam Deck and other handhelds where there is no mouse:
/// <list type="bullet">
/// <item>every button, list, slider and text box under the launcher takes focus, and a scroll list follows it;</item>
/// <item>the left stick moves focus as the d-pad does (<see cref="EnsureStickActions"/>);</item>
/// <item>the first controller press with nothing focused focuses the first control (Play, when it shows);</item>
/// <item>the bumpers step through the settings tabs, or the open drawer's tabs;</item>
/// <item>B closes the open drawer.</item>
/// </list>
/// Added under the launcher; the launcher only, every title.
/// </summary>
public partial class LauncherPadNavigation : Node
{
	/// <summary>What to focus first, when it shows: the launcher's Play button.</summary>
	public Func<Control?>? FirstFocus { get; set; }

	/// <summary>The settings panel, while it shows.</summary>
	public Func<Refii.Launcher.SettingsPanel?>? Settings { get; set; }

	/// <summary>The open drawer's own tab bar, while it shows.</summary>
	public Func<TabBar?>? Tabs { get; set; }

	/// <summary>The open drawer's close button, while it shows.</summary>
	public Func<BaseButton?>? Back { get; set; }

	/// <summary>A stick push past this counts as a press.</summary>
	public const float StickPress = 0.5f;

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;
		EnsureStickActions();
		if (GetParent() is { } launcher)
		{
			MakeReachable(launcher);
		}

		GetTree().NodeAdded += OnNodeAdded;
	}

	public override void _ExitTree()
	{
		if (IsInsideTree())
		{
			GetTree().NodeAdded -= OnNodeAdded;
		}
	}

	private void OnNodeAdded(Node node)
	{
		if (GetParent() is { } launcher && launcher.IsAncestorOf(node))
		{
			Prepare(node);
		}
	}

	/// <summary>
	/// The <c>ui_left</c>, <c>ui_right</c>, <c>ui_up</c> and <c>ui_down</c> actions take the left stick as well as
	/// the d-pad, where they do not already.
	/// </summary>
	public static void EnsureStickActions()
	{
		(string Action, JoyAxis Axis, float Direction)[] wanted =
		{
			("ui_left", JoyAxis.LeftX, -1f), ("ui_right", JoyAxis.LeftX, 1f),
			("ui_up", JoyAxis.LeftY, -1f), ("ui_down", JoyAxis.LeftY, 1f),
		};
		foreach ((string action, JoyAxis axis, float direction) in wanted)
		{
			if (!InputMap.HasAction(action))
			{
				continue;
			}

			bool has = false;
			foreach (InputEvent existing in InputMap.ActionGetEvents(action))
			{
				if (existing is InputEventJoypadMotion motion && motion.Axis == axis && Math.Sign(motion.AxisValue) == Math.Sign(direction))
				{
					has = true;
					break;
				}
			}

			if (!has)
			{
				InputMap.ActionAddEvent(action, new InputEventJoypadMotion { Axis = axis, AxisValue = direction, Device = -1 });
			}
		}
	}

	/// <summary>Whether <paramref name="control"/> is one a player works: a button, list, slider, text box or tab bar.</summary>
	public static bool IsInteractive(Control control) =>
		control is BaseButton or Godot.Range { } and not ProgressBar and not ScrollBar or LineEdit or TextEdit or TabBar or ItemList or Tree;

	/// <summary>Makes <paramref name="node"/> reachable: an interactive control takes focus; a scroll list follows it.</summary>
	public static void Prepare(Node node)
	{
		if (node is ScrollContainer scroll)
		{
			scroll.FollowFocus = true;
		}
		else if (node is Control control && IsInteractive(control) && control.FocusMode == Control.FocusModeEnum.None)
		{
			control.FocusMode = Control.FocusModeEnum.All;
		}
	}

	/// <summary><see cref="Prepare"/> on <paramref name="root"/> and everything under it.</summary>
	public static void MakeReachable(Node root)
	{
		Prepare(root);
		foreach (Node child in root.GetChildren())
		{
			MakeReachable(child);
		}
	}

	/// <summary>The interactive controls under <paramref name="root"/> that showing, enabled, still take no focus.</summary>
	public static List<Control> Unreachable(Node root)
	{
		var found = new List<Control>();
		Collect(root, found);
		return found;

		static void Collect(Node node, List<Control> found)
		{
			if (node is Control { } control && IsInteractive(control) && control.FocusMode == Control.FocusModeEnum.None
				&& !(control is BaseButton { Disabled: true }))
			{
				found.Add(control);
			}

			foreach (Node child in node.GetChildren())
			{
				Collect(child, found);
			}
		}
	}

	/// <summary>The first control under <paramref name="root"/> that shows and takes focus, depth first.</summary>
	public static Control? FirstFocusable(Node root)
	{
		if (root is Control { } control && control.IsVisibleInTree() && control.FocusMode != Control.FocusModeEnum.None
			&& IsInteractive(control) && !(control is BaseButton { Disabled: true }))
		{
			return control;
		}

		foreach (Node child in root.GetChildren())
		{
			if (child is CanvasItem { Visible: false })
			{
				continue;
			}

			if (FirstFocusable(child) is { } found)
			{
				return found;
			}
		}

		return null;
	}

	/// <summary><paramref name="current"/>'s neighbour <paramref name="step"/> places along <paramref name="items"/>, wrapping.</summary>
	public static T Step<T>(IReadOnlyList<T> items, T current, int step)
	{
		if (items.Count == 0)
		{
			return current;
		}

		int index = -1;
		for (int i = 0; i < items.Count; ++i)
		{
			if (EqualityComparer<T>.Default.Equals(items[i], current))
			{
				index = i;
				break;
			}
		}

		if (index < 0)
		{
			return items[0];
		}

		int next = ((index + step) % items.Count + items.Count) % items.Count;
		return items[next];
	}

	/// <summary>Whether <paramref name="event"/> is a controller press: a button down or a stick past <see cref="StickPress"/>.</summary>
	public static bool IsPadPress(InputEvent @event) => @event switch
	{
		InputEventJoypadButton button => button.Pressed,
		InputEventJoypadMotion motion => Math.Abs(motion.AxisValue) >= StickPress
			&& motion.Axis is JoyAxis.LeftX or JoyAxis.LeftY,
		_ => false,
	};

	public override void _UnhandledInput(InputEvent @event)
	{
		if (!IsPadPress(@event) || Settings?.Invoke() is { Capturing: true })
		{
			return;
		}

		Viewport viewport = GetViewport();
		if (@event is InputEventJoypadButton { ButtonIndex: JoyButton.LeftShoulder or JoyButton.RightShoulder } bumper)
		{
			int step = bumper.ButtonIndex == JoyButton.LeftShoulder ? -1 : 1;
			if (Settings?.Invoke() is { } settings && settings.IsVisibleInTree())
			{
				settings.CycleTab(step);
				viewport.SetInputAsHandled();
				return;
			}

			if (Tabs?.Invoke() is { } tabs && tabs.IsVisibleInTree() && tabs.TabCount > 0)
			{
				tabs.CurrentTab = ((tabs.CurrentTab + step) % tabs.TabCount + tabs.TabCount) % tabs.TabCount;
				viewport.SetInputAsHandled();
				return;
			}
		}

		if (@event is InputEventJoypadButton { ButtonIndex: JoyButton.B } && Back?.Invoke() is { } back
			&& back.IsVisibleInTree() && !back.Disabled)
		{
			back.EmitSignal(BaseButton.SignalName.Pressed);
			viewport.SetInputAsHandled();
			return;
		}

		Control? owner = viewport.GuiGetFocusOwner();
		if (owner is null || !owner.IsVisibleInTree())
		{
			Control? first = FirstFocus?.Invoke() is { } preferred && preferred.IsVisibleInTree() && preferred.FocusMode != Control.FocusModeEnum.None
				? preferred
				: GetParent() is { } launcher ? FirstFocusable(launcher) : null;
			if (first is not null)
			{
				first.GrabFocus();
				viewport.SetInputAsHandled();
			}
		}
	}
}
