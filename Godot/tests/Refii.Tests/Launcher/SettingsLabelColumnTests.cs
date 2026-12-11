namespace Refii.Tests.Launcher;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using Refii.Launcher;
using Refii.Launcher.Core;
using static GdUnit4.Assertions;

/// <summary>
/// Setting names must stay readable: the name wraps instead of being trimmed, its badges sit on a line
/// of their own under it, and the settings tabs wrap onto a second line instead of clipping their text.
/// </summary>
[TestSuite]
public sealed class SettingsLabelColumnTests
{
	private static IEnumerable<Node> Descendants(Node root)
	{
		foreach (Node child in root.GetChildren())
		{
			yield return child;
			foreach (Node deeper in Descendants(child))
			{
				yield return deeper;
			}
		}
	}

	private static async Task<SettingsPanel> Open(SceneTree tree, Control holder)
	{
		var panel = new SettingsPanel { Size = new Vector2(900, 700) };
		holder.AddChild(panel);
		tree.Root.AddChild(holder);
		panel.Configure(null, 16, SmartStyle.FromTheme(Colors.White, Colors.Black));
		await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
		return panel;
	}

	[TestCase, RequireGodotRuntime]
	public async Task TheNameWrapsInsteadOfTrimmingAndBadgesSitUnderIt()
	{
		var tree = (SceneTree)Engine.GetMainLoop();
		var holder = new Control { Size = new Vector2(900, 700) };
		try
		{
			SettingsPanel panel = await Open(tree, holder);
			const string text = "Cloth & Banner Wind Distance";
			var badgeA = new Label { Text = "CPU" };
			var badgeB = new Label { Text = "GPU" };
			var column = (VBoxContainer)panel.BuildSettingLabelColumn(text, "tip", badgeA, null, badgeB);
			holder.AddChild(column);

			Label name = column.GetChildren().OfType<Label>().Single();
			AssertThat(name.Text).IsEqual(text);
			AssertThat(name.TextOverrunBehavior).IsEqual(TextServer.OverrunBehavior.NoTrimming);
			AssertThat(name.AutowrapMode).IsNotEqual(TextServer.AutowrapMode.Off);
			AssertThat(name.TooltipText).IsEqual("tip");

			HBoxContainer badgeRow = column.GetChildren().OfType<HBoxContainer>().Single();
			AssertThat(badgeRow.GetParent()).IsEqual(column);
			AssertThat(badgeRow.GetChildren().Cast<Node>().ToArray()).IsEqual(new Node[] { badgeA, badgeB });
			AssertThat(name.GetParent()).OverrideFailureMessage("badges are not on the name's line").IsEqual(column);
		}
		finally
		{
			holder.QueueFree();
		}
	}

	[TestCase, RequireGodotRuntime]
	public async Task NoBadgeRowIsAddedWithoutBadges()
	{
		var tree = (SceneTree)Engine.GetMainLoop();
		var holder = new Control { Size = new Vector2(900, 700) };
		try
		{
			SettingsPanel panel = await Open(tree, holder);
			Control none = panel.BuildSettingLabelColumn("Name", "tip");
			Control onlyNull = panel.BuildSettingLabelColumn("Name", "tip", null, null);
			foreach (Control column in new[] { none, onlyNull })
			{
				AssertThat(column.GetChildCount()).IsEqual(1);
				AssertThat(column.GetChild(0) is Label).IsTrue();
				column.Free();
			}
		}
		finally
		{
			holder.QueueFree();
		}
	}

	[TestCase, RequireGodotRuntime]
	public async Task TheTabBarWrapsAndItsButtonsDoNotClip()
	{
		var tree = (SceneTree)Engine.GetMainLoop();
		var holder = new Control { Size = new Vector2(900, 700) };
		try
		{
			SettingsPanel panel = await Open(tree, holder);
			HFlowContainer tabBar = Descendants(panel).OfType<HFlowContainer>().First();
			List<Button> buttons = tabBar.GetChildren().OfType<Button>().Where(b => !b.IsQueuedForDeletion()).ToList();
			AssertThat(buttons.Count).IsGreater(1);
			foreach (Button button in buttons)
			{
				AssertThat(button.ClipText).OverrideFailureMessage($"tab '{button.Text}' clips").IsFalse();
			}
		}
		finally
		{
			holder.QueueFree();
		}
	}
}
