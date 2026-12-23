namespace Refii.Tests.Camera;

using System;
using System.IO;
using System.Linq;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// A co-op view that draws again (the halves at a split, the window at a merge or when player two leaves)
/// starts its temporal history over and continues the tone history of the view it replaces. Read from the
/// source (the effects are Godot runtime types); the run is the game lane's (NOTES.md).
/// </summary>
[TestSuite]
public class CoopViewHistoryTests
{
	private static string? RepoRoot()
	{
		string? at = AppContext.BaseDirectory;
		for (int i = 0; i < 12 && at != null; i++)
		{
			if (File.Exists(Path.Combine(at, "Fable2", "versions", "Fable2TU1", "refii_config.toml")))
			{
				return at;
			}

			at = Path.GetDirectoryName(at);
		}

		return null;
	}

	private static string Read(string root, params string[] parts) => File.ReadAllText(Path.Combine(new[] { root }.Concat(parts).ToArray()));

	private static string Body(string source, string head)
	{
		int at = source.IndexOf(head, StringComparison.Ordinal);
		AssertThat(at >= 0).OverrideFailureMessage(head).IsTrue();
		int end = source.IndexOf("\n\t}\n", at, StringComparison.Ordinal);
		return source.Substring(at, end - at);
	}

	private static void InOrder(string body, params string[] steps)
	{
		int last = -1;
		foreach (string step in steps)
		{
			int at = body.IndexOf(step, last + 1, StringComparison.Ordinal);
			AssertThat(at > last).OverrideFailureMessage(step).IsTrue();
			last = at;
		}
	}

	[TestCase]
	public void TheToneHistoryHandedOnStopsAtTheTrapsScalars()
	{
		AssertThat(Refii.Lighting.Engine_PostFxState.ToneBytes).IsEqual(Refii.Lighting.Engine_PostFxState.TrapPrevMean * sizeof(float));
		AssertThat(Refii.Lighting.Engine_PostFxState.ToneBytes).IsLess(Refii.Lighting.Engine_PostFxState.Bytes);
	}

	/// <summary>
	/// The history goes through the engine's one call for it, which every temporal effect heeds, not through the names of
	/// the engine's own textures (they change with the engine) or by building the view's buffers again (that loses its GI).
	/// </summary>
	[TestCase]
	public void TheTemporalResetIsTheEnginesOwn()
	{
		if (RepoRoot() is not { } root)
		{
			return;
		}

		string history = Read(root, "Godot", "src", "Engine", "Lighting", "Engine_TemporalHistory.cs");
		InOrder(Body(history, "public static void Drop(Camera3D? camera)"), "GodotObject.IsInstanceValid(camera)", "Drop(camera.GetViewport());");
		InOrder(Body(history, "public static void Drop(Viewport? view)"), "RenderingServer.ViewportDropTemporalHistory(view.GetViewportRid());");
		AssertThat(history.Contains("ClearContext(", StringComparison.Ordinal)).IsFalse();
		AssertThat(history.Contains("ViewportSetFsrSharpness(", StringComparison.Ordinal)).IsFalse();

		// A camera cut drops it too: on the view that draws player one.
		string streaming = Read(root, "Godot", "src", "game", "GameWorld.Streaming.cs");
		InOrder(streaming, "bool cut = drawnManager!.Cuts != _cameraCutsSeen;", "Refii.Lighting.Engine_TemporalHistory.Drop(_split.OwnView ?? GetViewport());");
	}

	[TestCase]
	public void OnlyTheCoopScreenResumesAView()
	{
		if (RepoRoot() is not { } root)
		{
			return;
		}

		// Nothing else asks for a hand-on, or for a camera's drop (a cut drops a viewport's).
		foreach (string file in Directory.EnumerateFiles(Path.Combine(root, "Godot", "src"), "*.cs", SearchOption.AllDirectories))
		{
			string text = File.ReadAllText(file);
			if (Path.GetFileName(file) is "GameSplitView.cs" or "Engine_TemporalHistory.cs" or "Engine_PostFxEffect.cs")
			{
				continue;
			}

			AssertThat(text.Contains("Engine_TemporalHistory.Drop(camera", StringComparison.Ordinal)).OverrideFailureMessage(file).IsFalse();
			AssertThat(text.Contains("Engine_PostFxEffect.Continue(", StringComparison.Ordinal)).OverrideFailureMessage(file).IsFalse();
		}

		string split = Read(root, "Godot", "src", "game", "GameSplitView.cs");
		InOrder(Body(split, "private void Draw(bool on"),
			"GetViewport().Disable3D = on;",
			"Resume(_cameras[player], _window);",
			"Resume(_window, _cameras[0]);");
		InOrder(Body(split, "private void Close()"),
			"if (Active)",
			"Resume(_window, _cameras[0]);",
			"Refii.Lighting.Engine_LevelLighting.ReleaseCompositor(_cameras[player], releaseStaticFallbacks: false);");
		InOrder(Body(split, "private static void Resume("),
			"Refii.Lighting.Engine_TemporalHistory.Drop(camera);",
			"Refii.Lighting.Engine_PostFxEffect.Continue(from, camera);");
		AssertThat(split.Contains("MatchWindow();", StringComparison.Ordinal)).IsTrue();

		string postFx = Read(root, "Godot", "src", "Engine", "Lighting", "Engine_PostFxEffect.cs");
		InOrder(postFx,
			"private void TakeStateOf(Engine_PostFxEffect source)",
			"source._firstFrame",
			"_rd.BufferCopy(source._stateBuffer, _stateBuffer, 0u, 0u, (uint)Engine_PostFxState.ToneBytes);",
			"_rd.BufferCopy(source._histogramBuffer, _histogramBuffer, 0u, 0u, (uint)HistogramBytes);",
			"_firstFrame = false;",
			"_historyResetSeen = source._historyResetSeen;");
	}
}
