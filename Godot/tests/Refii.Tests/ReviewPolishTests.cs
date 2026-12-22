using System.Collections.Generic;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using Refii.Assets.UI;
using Refii.Core;
using Refii.Game;
using Refii.Launcher;
using Refii.Launcher.Core;
using Refii.Level;
using Refii.Ui;
using static GdUnit4.Assertions;

namespace Refii.Tests;

/// <summary>Small faults of input, restyling and leftovers, each on the node that had it.</summary>
[TestSuite]
public sealed class ReviewPolishTests
{
	private const System.Reflection.BindingFlags Hidden =
		System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

	private static SceneTree Tree => (SceneTree)Godot.Engine.GetMainLoop();

	private static T Get<T>(object on, string name) => (T)on.GetType().GetField(name, Hidden)!.GetValue(on)!;

	private static void Set(object on, string name, object? value) => on.GetType().GetField(name, Hidden)!.SetValue(on, value);

	private static object? Call(object on, string name, params object?[] args) =>
		on.GetType().GetMethod(name, Hidden)!.Invoke(on, args);

	[TestCase, RequireGodotRuntime]
	public void APressThatOnlyBringsTheCursorBackReachesNoControl()
	{
		bool keyboard = Engine_UiInputMode.KeyboardMouse;
		var viewport = new SubViewport { Size = new Vector2I(200, 200), GuiDisableInput = false };
		int pressed = 0;
		try
		{
			Tree.Root.AddChild(viewport);
			var button = new Button { Size = new Vector2(200f, 200f) };
			button.ButtonDown += () => ++pressed;
			viewport.AddChild(button);
			viewport.AddChild(new GameInput());

			void Press()
			{
				foreach (bool down in new[] { true, false })
				{
					viewport.PushInput(new InputEventMouseButton
					{
						ButtonIndex = MouseButton.Left, Pressed = down,
						Position = new Vector2(50f, 50f), GlobalPosition = new Vector2(50f, 50f),
					});
				}
			}

			Engine_UiInputMode.KeyboardMouse = false;
			GameInput.RevealMouseModeOverride = Godot.Input.MouseModeEnum.Hidden;
			Press();
			AssertThat(pressed).IsEqual(0);
			// The press still switched the device, so the next one is a click.
			AssertThat(Engine_UiInputMode.KeyboardMouse).IsTrue();
			Press();
			AssertThat(pressed).IsEqual(1);
		}
		finally
		{
			GameInput.RevealMouseModeOverride = null;
			// The second press reached the UI pointer: its click is not left for another test.
			Engine_UiPointer.TakeLeft();
			Engine_UiInputMode.KeyboardMouse = keyboard;
			viewport.Free();
		}
	}

	[TestCase, RequireGodotRuntime]
	public void ANewSkyMaterialIsGivenTheStandingMoon()
	{
		var sky = new Engine_SkyEnvironmentNode();
		try
		{
			var moon = new Vector3(0.1f, 0.5f, 0.2f);
			var first = new ShaderMaterial();
			var second = new ShaderMaterial();
			Call(sky, "StateMoonDirection", first, moon);
			Call(sky, "StateMoonDirection", second, moon);
			AssertThat(second.GetShaderParameter("moon_dir_world").AsVector3()).IsEqual(moon);
		}
		finally
		{
			sky.Free();
		}
	}

	[TestCase, RequireGodotRuntime]
	public void ARecordSwitchedToAMessageDropsItsAlternate()
	{
		var docs = new UiStudioDocs();
		var record = new JsonObject { ["kind"] = "query", ["confirm"] = 36, ["alternate"] = 75, ["confirm_button"] = "y" };
		docs.Templates[Engine_UiModals.Section] = new JsonObject { ["20"] = record };
		var view = new UiStudioModalsView(docs);
		try
		{
			Tree.Root.AddChild(view);
			Call(view, "Fill", "20");
			Get<OptionButton>(view, "_kind").Select(1);
			Call(view, "WriteRecord");

			AssertThat((string?)record["kind"]).IsEqual("message");
			AssertThat(record.ContainsKey("alternate")).IsFalse();
		}
		finally
		{
			view.Free();
		}
	}

	[TestCase, RequireGodotRuntime]
	public void ARestyleKeepsTheInstallButtonsFace()
	{
		var dock = new GameLaunchDock();
		try
		{
			TitleCardState state = GameLaunchDock.EvaluateCardState(
				title: Engine_Title.Fable2, assetsExist: false, titleRuntimeExists: false, needsBuild: false);
			AssertThat(state.Action).IsEqual(TitleCardActionKind.Install);
			dock.UpdateStates(new Dictionary<Engine_Title, TitleCardState> { [Engine_Title.Fable2] = state },
				false, string.Empty, 0f, false, false, false);

			dock.ApplyStylesAndScale();

			var cards = (System.Collections.IDictionary)Get<object>(dock, "_cards");
			var button = Get<Button>(cards[Engine_Title.Fable2]!, "ActionButton", System.Reflection.BindingFlags.Public);
			StyleBoxFlat[] install = Get<StyleBoxFlat[]>(dock, "_installFace");
			AssertThat(button.GetThemeStylebox("normal")).IsSame(install[0]);
		}
		finally
		{
			dock.Free();
		}
	}

	private static T Get<T>(object on, string name, System.Reflection.BindingFlags visibility) =>
		(T)on.GetType().GetField(name, visibility | System.Reflection.BindingFlags.Instance)!.GetValue(on)!;

	[TestCase, RequireGodotRuntime]
	public void NoExportStartsBesideAnotherSaveJob()
	{
		var panel = new SavesPanel();
		var status = new Label();
		try
		{
			Set(panel, "_status", status);
			Set(panel, "_working", true);
			Call(panel, "ExportSaves");
			// Not even the look at the profile's saves, whose answer would be said here.
			AssertThat(status.Text).IsEqual(string.Empty);
		}
		finally
		{
			status.Free();
			panel.Free();
		}
	}

	[TestCase, RequireGodotRuntime]
	public void AScreenshotNodeLeavingMidShotShowsTheLayersItHidOnce()
	{
		var shots = new GameScreenshot();
		var layer = new CanvasLayer();
		try
		{
			Tree.Root.AddChild(layer);
			Tree.Root.AddChild(shots);
			Set(shots, "_hideHud", true);
			// The shot waits for two frames, which do not come before the node is gone.
			var shot = (Task)Call(shots, "Take")!;
			AssertThat(layer.Visible).IsFalse();
			AssertThat(shot.IsCompleted).IsFalse();

			Tree.Root.RemoveChild(shots);
			AssertThat(layer.Visible).IsTrue();

			// Hidden by something else since: not shown again.
			layer.Visible = false;
			Tree.Root.AddChild(shots);
			Tree.Root.RemoveChild(shots);
			AssertThat(layer.Visible).IsFalse();
		}
		finally
		{
			shots.Free();
			layer.Free();
		}
	}
}
