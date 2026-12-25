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
			var column = (VBoxContainer)panel.BuildSettingLabelColumn(text, "tip", 0, badgeA, null, badgeB);
			holder.AddChild(column);

			Label name = column.GetChildren().OfType<Label>().Single();
			AssertThat(name.Text).IsEqual(text);
			AssertThat(name.TextOverrunBehavior).IsEqual(TextServer.OverrunBehavior.NoTrimming);
			AssertThat(name.AutowrapMode).IsNotEqual(TextServer.AutowrapMode.Off);
			AssertThat(name.TooltipText).IsEqual("tip");

			HBoxContainer badgeRow = column.GetChildren().OfType<HBoxContainer>().Single();
			AssertThat(badgeRow.GetIndex()).OverrideFailureMessage("badges are not under the name").IsGreater(name.GetIndex());
			AssertThat(badgeRow.GetChildren().Cast<Node>().ToArray()).IsEqual(new Node[] { badgeA, badgeB });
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
			Control none = panel.BuildSettingLabelColumn("Name", "tip", 0);
			Control onlyNull = panel.BuildSettingLabelColumn("Name", "tip", 0, null, null);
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
			HFlowContainer tabBar = panel.TabBar;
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

	private static Label FindLabel(Node root, string text) =>
		Descendants(root).OfType<Label>().First(l => l.Text == text);

	private static void AssertWrapsWithoutTrimming(Label name)
	{
		AssertThat(name.TextOverrunBehavior).IsEqual(TextServer.OverrunBehavior.NoTrimming);
		AssertThat(name.AutowrapMode).IsNotEqual(TextServer.AutowrapMode.Off);
	}

	/// <summary>The row's children other than its name column must not stretch to the taller row.</summary>
	private static void AssertSiblingsShrinkCenter(HBoxContainer row, Control nameControl)
	{
		List<Control> others = row.GetChildren().OfType<Control>().Where(c => c != nameControl).ToList();
		AssertThat(others.Count).IsGreater(0);
		foreach (Control other in others)
		{
			AssertThat(other.SizeFlagsVertical)
				.OverrideFailureMessage($"{other.GetType().Name} in the row stretches vertically")
				.IsEqual(Control.SizeFlags.ShrinkCenter);
		}
	}

	[TestCase, RequireGodotRuntime]
	public async Task ACostedSettingsRowWrapsItsNameAndKeepsItsControlsCentered()
	{
		var tree = (SceneTree)Engine.GetMainLoop();
		var holder = new Control { Size = new Vector2(900, 700) };
		try
		{
			SettingsPanel panel = await Open(tree, holder);
			RuntimeCVarDefinition def = RuntimeCVarSet.All.First(d =>
				d.Name is not ("lighting_preset" or "hdr_output" or "texture_upscaling_weights")
				&& SettingMetadata.CostOf(d.Name) is { Any: true }
				&& SettingMetadata.Classify(d).ContextualParentKey is null);
			var card = new VBoxContainer();
			holder.AddChild(card);
			panel.AddModernSettingRow(card, def);

			var row = (HBoxContainer)card.GetChild(0);
			Label name = FindLabel(row, SettingMetadata.Classify(def).Label);
			AssertWrapsWithoutTrimming(name);
			var column = (VBoxContainer)name.GetParent();
			AssertThat(column.GetParent()).IsEqual(row);
			// The explanation area says the cost; a touch layout, which has none, keeps the badges under the name.
			AssertThat(column.GetChildren().OfType<HBoxContainer>().Count()).IsEqual(0);
			panel.Highlight(def.Name);
			AssertThat(panel.DetailsText.Cost).IsEqual(SettingMetadata.CostOf(def.Name)!.Value.Badge());
			AssertSiblingsShrinkCenter(row, column);
		}
		finally
		{
			holder.QueueFree();
		}
	}

	[TestCase, RequireGodotRuntime]
	public async Task AKeybindingRowWrapsItsNameAndKeepsItsControlsCentered()
	{
		var tree = (SceneTree)Engine.GetMainLoop();
		var holder = new Control { Size = new Vector2(900, 700) };
		try
		{
			SettingsPanel panel = await Open(tree, holder);
			RuntimeCVarDefinition def = RuntimeCVarSet.All.First(d => d.Name == "key_move_forward");
			var card = new VBoxContainer();
			holder.AddChild(card);
			panel.AddKeybindingRowForDefinition(card, def);

			var row = (HBoxContainer)card.GetChild(0);
			Label name = FindLabel(row, SettingMetadata.Classify(def).Label);
			AssertWrapsWithoutTrimming(name);
			var column = (VBoxContainer)name.GetParent();
			AssertThat(column.GetParent()).IsEqual(row);
			AssertSiblingsShrinkCenter(row, column);
			HBoxContainer slotGroup = row.GetChildren().OfType<HBoxContainer>().Single();
			foreach (Button slot in slotGroup.GetChildren().OfType<Button>())
			{
				AssertThat(slot.SizeFlagsVertical).IsEqual(Control.SizeFlags.ShrinkCenter);
			}
		}
		finally
		{
			holder.QueueFree();
		}
	}

	[TestCase, RequireGodotRuntime]
	public async Task TheWindowModeRowWrapsItsNameAndKeepsItsControlsCentered()
	{
		var tree = (SceneTree)Engine.GetMainLoop();
		var holder = new Control { Size = new Vector2(900, 700) };
		try
		{
			SettingsPanel panel = await Open(tree, holder);
			var card = new VBoxContainer();
			holder.AddChild(card);
			panel.AddWindowModeRow(card);

			var row = (HBoxContainer)card.GetChild(0);
			Label name = row.GetChildren().OfType<Label>().Single();
			AssertWrapsWithoutTrimming(name);
			AssertThat(row.GetChildren().OfType<OptionButton>().Count()).IsEqual(1);
			AssertSiblingsShrinkCenter(row, name);
		}
		finally
		{
			holder.QueueFree();
		}
	}

	[TestCase, RequireGodotRuntime]
	public async Task AContextualChildRowIsIndentedWithAMarginNotSpaces()
	{
		var tree = (SceneTree)Engine.GetMainLoop();
		var holder = new Control { Size = new Vector2(900, 700) };
		try
		{
			SettingsPanel panel = await Open(tree, holder);
			RuntimeCVarDefinition def = RuntimeCVarSet.All.First(d => d.Name == "fsr_quality");
			AssertThat(SettingMetadata.Classify(def).ContextualParentKey).IsNotNull();
			var card = new VBoxContainer();
			holder.AddChild(card);
			panel.AddModernSettingRow(card, def);

			var row = (HBoxContainer)card.GetChild(0);
			var margin = row.GetChildren().OfType<MarginContainer>().Single();
			AssertThat(margin.SizeFlagsHorizontal).IsEqual(Control.SizeFlags.ExpandFill);
			AssertThat(margin.SizeFlagsVertical).IsEqual(Control.SizeFlags.ShrinkCenter);
			AssertThat(margin.GetThemeConstant("margin_left")).IsGreater(0);
			Label name = Descendants(margin).OfType<Label>().First();
			AssertThat(name.Text.StartsWith(' ')).IsFalse();
			AssertThat(name.Text.StartsWith("\u21B3 ")).IsTrue();
			AssertWrapsWithoutTrimming(name);
			AssertSiblingsShrinkCenter(row, margin);
		}
		finally
		{
			holder.QueueFree();
		}
	}
}
