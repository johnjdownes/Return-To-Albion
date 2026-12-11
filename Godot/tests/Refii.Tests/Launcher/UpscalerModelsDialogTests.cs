namespace Refii.Tests.Launcher;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using Refii.Launcher;
using Refii.Launcher.Core;
using static GdUnit4.Assertions;

/// <summary>
/// The texture upscaler's model manager on a real scene tree: it builds, says what the game will
/// load, offers the published catalog model with its Download button enabled, and closes
/// on Done. Each test points the dialog at its own temporary models folder, so what is installed on
/// the machine running it changes nothing.
/// </summary>
[TestSuite]
public class UpscalerModelsDialogTests
{
	/// <summary>The dialog builds its sections, reads the choice from the settings and closes on Done.</summary>
	[TestCase, RequireGodotRuntime]
	public async Task TheDialogShowsTheChoiceAndThePublishedModel()
	{
		var tree = (SceneTree)Engine.GetMainLoop();
		var model = new RuntimeSettingsModel();
		model.Values["texture_upscaling_model"] = "realesrgan";
		model.Values["texture_upscaling_weights"] = "some-model-x2";
		model.Values["texture_upscaling_enabled"] = "false";
		string models = Fixture();
		var dialog = new UpscalerModelsDialog(model, SmartStyle.FromTheme(Colors.White, Colors.Black), null, 16, () => { })
		{
			ModelsDirectory = models,
			SearchDirectories = [models],
		};
		tree.Root.AddChild(dialog);
		try
		{
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			List<string> labels = All<Label>(dialog).Select(label => label.Text).ToList();
			AssertThat(labels).Contains("Texture Upscaler Models", "No model installed - the game uses the classical filter",
				"No models installed.",
				"Changes apply the next time the game starts.",
				"Texture enhancement is off: turn on HD Enhanced Textures to use a model.");
			AssertThat(labels.Any(text => text.StartsWith("Neural upscaler: ", StringComparison.Ordinal))).IsTrue();

			// Nothing is installed, so every catalog model is offered, and each is published:
			// its Download button is enabled and there is no unpublished note.
			List<Button> downloads = All<Button>(dialog).Where(button => button.Text == "Download").ToList();
			AssertThat(downloads.Count).IsEqual(UpscalerModelCatalog.Models.Count);
			AssertThat(downloads.Count > 0).IsTrue();
			foreach (Button download in downloads)
			{
				AssertThat(download.Disabled).IsFalse();
			}

			AssertThat(labels.Any(text => text.StartsWith("Not published yet", StringComparison.Ordinal))).IsFalse();

			AssertThat(All<Button>(dialog).Select(button => button.Text).ToList())
				.Contains("Add from Folder...", "Use Classical Filter", "Open Models Folder", "Done");

			All<Button>(dialog).First(button => button.Text == "Done").EmitSignal(BaseButton.SignalName.Pressed);
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			AssertThat(GodotObject.IsInstanceValid(dialog)).IsFalse();
		}
		finally
		{
			if (GodotObject.IsInstanceValid(dialog))
			{
				dialog.QueueFree();
			}

			Directory.Delete(models, recursive: true);
		}
	}

	/// <summary>
	/// With the configured model missing and another installed, the dialog names the one the game
	/// falls back to, marks its row In use, and leaves its Use button pressable so it can be pinned.
	/// </summary>
	[TestCase, RequireGodotRuntime]
	public async Task TheDialogNamesTheModelTheGameFallsBackTo()
	{
		var tree = (SceneTree)Engine.GetMainLoop();
		var model = new RuntimeSettingsModel();
		model.Values["texture_upscaling_model"] = "realesrgan";
		model.Values["texture_upscaling_weights"] = "some-model-x2";
		string models = Fixture();
		File.WriteAllBytes(Path.Combine(models, "4xFoo.param"), new byte[1]);
		File.WriteAllBytes(Path.Combine(models, "4xFoo.bin"), new byte[1]);
		var dialog = new UpscalerModelsDialog(model, SmartStyle.FromTheme(Colors.White, Colors.Black), null, 16, () => { })
		{
			ModelsDirectory = models,
			SearchDirectories = [models],
		};
		tree.Root.AddChild(dialog);
		try
		{
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			List<string> labels = All<Label>(dialog).Select(label => label.Text).ToList();
			AssertThat(labels).Contains("In use: 4xFoo (neural) - some-model-x2 is not installed");
			AssertThat(labels.Any(text => text.StartsWith("4xFoo ", StringComparison.Ordinal) && text.EndsWith("In use", StringComparison.Ordinal))).IsTrue();

			Button use = All<Button>(dialog).Single(button => button.Text == "Use");
			AssertThat(use.Disabled).IsFalse();
		}
		finally
		{
			if (GodotObject.IsInstanceValid(dialog))
			{
				dialog.QueueFree();
			}

			Directory.Delete(models, recursive: true);
		}
	}

	private static string Fixture()
	{
		string root = Path.Combine(Path.GetTempPath(), "refii-upscaler-dialog-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(root);
		return root;
	}

	private static IEnumerable<T> All<T>(Node node)
		where T : Node
	{
		foreach (Node child in node.GetChildren())
		{
			if (child is T match)
			{
				yield return match;
			}

			foreach (T inner in All<T>(child))
			{
				yield return inner;
			}
		}
	}
}
