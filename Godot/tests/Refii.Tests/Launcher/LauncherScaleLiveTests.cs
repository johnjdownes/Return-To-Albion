namespace Refii.Tests.Launcher;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using Refii.Core;
using Refii.Launcher;
using Refii.Launcher.Core;
using static GdUnit4.Assertions;

/// <summary>
/// The Launcher Size row in a real settings panel: a committed value is saved and announced once, a drag
/// commits when it is let go, and the rebuilt panel keeps its tab, its value and its place.
/// </summary>
[TestSuite]
public sealed class LauncherScaleLiveTests
{
	private string _root = string.Empty;
	private string? _rootWas;

	[BeforeTest]
	public void UseATempConfigRoot()
	{
		_root = Path.Combine(TestTemp.Root, "refii-launcher-scale-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_root);
		_rootWas = System.Environment.GetEnvironmentVariable(Engine_AppRoot.EnvironmentVariable);
		System.Environment.SetEnvironmentVariable(Engine_AppRoot.EnvironmentVariable, _root);
		Engine_AppRoot.Invalidate();
		Ini.LoadFromText(string.Empty, Path.Combine(TestTemp.Root, "refii-launcher-scale-test.ini"));
		SettingMetadata.CapabilitiesOverride = SettingMetadata.DesktopForwardPlus;
	}

	[AfterTest]
	public void PutEverythingBack()
	{
		LauncherScale.SetUserScale(LauncherScale.UserScaleDefault);
		LauncherScale.Update(new Vector2(1440, 840));
		SettingMetadata.CapabilitiesOverride = null;
		Ini.LoadFromText(string.Empty, Path.Combine(TestTemp.Root, "refii-launcher-scale-test.ini"));
		System.Environment.SetEnvironmentVariable(Engine_AppRoot.EnvironmentVariable, _rootWas);
		Engine_AppRoot.Invalidate();
		if (Directory.Exists(_root))
		{
			Directory.Delete(_root, true);
		}
	}

	private static IEnumerable<Node> Descendants(Node root)
	{
		foreach (Node child in root.GetChildren())
		{
			if (child.IsQueuedForDeletion())
			{
				continue;
			}

			yield return child;
			foreach (Node deeper in Descendants(child))
			{
				yield return deeper;
			}
		}
	}

	private static HSlider LauncherSizeSlider(Node panel) =>
		Descendants(panel).OfType<HSlider>().Single(s =>
			s.HasMeta(SettingsPanel.SliderKeyMeta) && s.GetMeta(SettingsPanel.SliderKeyMeta).AsString() == LauncherScale.UserScaleKey);

	[TestCase, RequireGodotRuntime]
	public async Task ACommittedLauncherSizeIsSavedAndAnnouncedOnce()
	{
		var tree = (SceneTree)Engine.GetMainLoop();
		var holder = new Control { Size = new Vector2(900, 700) };
		var panel = new SettingsPanel { Size = new Vector2(900, 700) };
		holder.AddChild(panel);
		tree.Root.AddChild(holder);
		try
		{
			var committed = new List<(string Key, string Value)>();
			panel.LauncherSettingCommitted += (key, value) => committed.Add((key, value));
			panel.Configure(null, 16, SmartStyle.FromTheme(Colors.White, Colors.Black));
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

			AssertThat(Descendants(panel).OfType<Label>().Any(label => label.Text == "Launcher Size")).IsTrue();
			HSlider slider = LauncherSizeSlider(panel);
			AssertThat(slider.Value).IsEqual(100.0);
			AssertThat(slider.Step).IsEqual(5.0);

			slider.Value = 120;
			AssertThat(committed.Count).IsEqual(1);
			AssertThat(committed[0].Key).IsEqual("launcher_ui_scale");
			AssertThat(committed[0].Value).IsEqual("120");
			AssertThat(panel.ValueOf("launcher_ui_scale")).IsEqual("120");
			AssertThat(RuntimeConfig.ReadValues(Engine_Title.Fable2.ConfigPath)["launcher_ui_scale"]).IsEqual("120");
		}
		finally
		{
			holder.QueueFree();
		}
	}

	[TestCase, RequireGodotRuntime]
	public async Task ADragCommitsWhenItIsLetGo()
	{
		var tree = (SceneTree)Engine.GetMainLoop();
		var holder = new Control { Size = new Vector2(900, 700) };
		var panel = new SettingsPanel { Size = new Vector2(900, 700) };
		holder.AddChild(panel);
		tree.Root.AddChild(holder);
		try
		{
			var committed = new List<(string Key, string Value)>();
			panel.LauncherSettingCommitted += (key, value) => committed.Add((key, value));
			panel.Configure(null, 16, SmartStyle.FromTheme(Colors.White, Colors.Black));
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

			HSlider slider = LauncherSizeSlider(panel);
			slider.EmitSignal(Slider.SignalName.DragStarted);
			slider.Value = 110;
			slider.Value = 130;
			AssertThat(committed.Count).OverrideFailureMessage("nothing is announced while it is dragged").IsEqual(0);
			AssertThat(panel.ValueOf("launcher_ui_scale")).OverrideFailureMessage("but each step is saved").IsEqual("130");

			slider.EmitSignal(Slider.SignalName.DragEnded, true);
			AssertThat(committed.Count).IsEqual(1);
			AssertThat(committed[0].Value).IsEqual("130");

			// A drag let go where it began changes nothing.
			slider.EmitSignal(Slider.SignalName.DragStarted);
			slider.EmitSignal(Slider.SignalName.DragEnded, false);
			AssertThat(committed.Count).IsEqual(1);
		}
		finally
		{
			holder.QueueFree();
		}
	}

	[TestCase, RequireGodotRuntime]
	public async Task TheRebuiltPanelKeepsItsTabItsValueAndItsPlace()
	{
		var tree = (SceneTree)Engine.GetMainLoop();
		var holder = new Control { Size = new Vector2(900, 320) };
		var panel = new SettingsPanel { Size = new Vector2(900, 320) };
		holder.AddChild(panel);
		tree.Root.AddChild(holder);
		try
		{
			panel.Configure(null, 16, SmartStyle.FromTheme(Colors.White, Colors.Black));
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

			SettingsTab tab = panel.ActiveTab;
			HSlider slider = LauncherSizeSlider(panel);
			slider.Value = 120;
			LauncherScale.SetUserScale(120);
			ScrollContainer scroll = Descendants(panel).OfType<ScrollContainer>().First();
			scroll.ScrollVertical = 60;
			AssertThat(scroll.ScrollVertical).OverrideFailureMessage("the Display tab is taller than the panel").IsEqual(60);

			panel.Configure(null, 20, SmartStyle.FromTheme(Colors.White, Colors.Black));
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

			AssertThat(panel.ActiveTab).IsEqual(tab);
			AssertThat(LauncherSizeSlider(panel).Value).IsEqual(120.0);
			ScrollContainer rebuilt = Descendants(panel).OfType<ScrollContainer>().First();
			AssertThat(rebuilt.ScrollVertical).IsEqual(60);
		}
		finally
		{
			holder.QueueFree();
		}
	}

	/// <summary>
	/// Row heights follow the scale, so a saved pixel offset would leave the row just used off screen after a
	/// shrink: the offset is scaled and the focused row is brought into view.
	/// </summary>
	[TestCase, RequireGodotRuntime]
	public async Task TheRowJustUsedStaysInViewWhenTheScaleShrinks()
	{
		var tree = (SceneTree)Engine.GetMainLoop();
		var viewport = new Vector2(1440, 840);
		var holder = new Control { Size = new Vector2(900, 320) };
		var panel = new SettingsPanel { Size = new Vector2(900, 320) };
		holder.AddChild(panel);
		tree.Root.AddChild(holder);
		try
		{
			LauncherScale.SetUserScale(150);
			LauncherScale.Update(viewport);
			panel.Configure(null, LauncherScale.Font(18), SmartStyle.FromTheme(Colors.White, Colors.Black));
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

			ScrollContainer scroll = Descendants(panel).OfType<ScrollContainer>().First();
			HSlider slider = LauncherSizeSlider(panel);
			slider.GrabFocus();
			scroll.EnsureControlVisible(slider);
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			AssertThat(scroll.ScrollVertical).OverrideFailureMessage("the row is below the fold at 150%").IsGreater(0);

			LauncherScale.SetUserScale(85);
			LauncherScale.Update(viewport);
			panel.Configure(null, LauncherScale.Font(18), SmartStyle.FromTheme(Colors.White, Colors.Black));
			for (int frame = 0; frame < 5; frame++)
			{
				await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			}

			scroll = Descendants(panel).OfType<ScrollContainer>().First();
			slider = LauncherSizeSlider(panel);
			Rect2 view = scroll.GetGlobalRect();
			Rect2 row = slider.GetGlobalRect();
			AssertThat(row.Position.Y >= view.Position.Y - 1.0f && row.End.Y <= view.End.Y + 1.0f)
				.OverrideFailureMessage($"row {row} outside view {view}").IsTrue();
		}
		finally
		{
			holder.QueueFree();
		}
	}

	/// <summary>
	/// A second rebuild in the same frame (a title switch, a window being dragged) must not read the new list's
	/// clamped offset: the first rebuild's target carries over.
	/// </summary>
	[TestCase, RequireGodotRuntime]
	public async Task TwoRebuildsInOneFrameKeepTheOriginalPosition()
	{
		var tree = (SceneTree)Engine.GetMainLoop();
		var holder = new Control { Size = new Vector2(900, 320) };
		var panel = new SettingsPanel { Size = new Vector2(900, 320) };
		holder.AddChild(panel);
		tree.Root.AddChild(holder);
		try
		{
			LauncherScale.Update(new Vector2(1440, 840));
			panel.Configure(null, 18, SmartStyle.FromTheme(Colors.White, Colors.Black));
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			ScrollContainer scroll = Descendants(panel).OfType<ScrollContainer>().First();
			scroll.ScrollVertical = 240;
			AssertThat(scroll.ScrollVertical).OverrideFailureMessage("the Display tab is taller than the panel").IsEqual(240);

			panel.Configure(null, 18, SmartStyle.FromTheme(Colors.White, Colors.Black));
			panel.Configure(null, 18, SmartStyle.FromTheme(Colors.White, Colors.Black));
			for (int frame = 0; frame < 4; frame++)
			{
				await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			}

			AssertThat(Descendants(panel).OfType<ScrollContainer>().First().ScrollVertical).IsEqual(240);
		}
		finally
		{
			holder.QueueFree();
		}
	}
}
