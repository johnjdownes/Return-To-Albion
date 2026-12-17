namespace Refii.Tests.Ui;

using System.Collections.Generic;
using Godot;
using GdUnit4;
using Refii.Titles.Fable2;
using static GdUnit4.Assertions;

/// <summary>
/// The picture map's nodes (Engine_UiWorldMapPictureView) fed with no theme (no game fonts here, so no text is
/// meshed): which parts stand for the open map and which for the preview, the backdrop over the whole canvas, and
/// the list's measures.
/// </summary>
[TestSuite]
public sealed class WorldMapPictureViewTests
{
	private static Engine_UiWorldMapPicture.FullLayout Layout() =>
		Engine_UiWorldMapPicture.Full(new Rect2(-640f, -360f, 1280f, 720f), new Vector2(1254f, 1007f), 200f);

	private static MeshInstance3D Part(Node view, string name) => (MeshInstance3D)view.GetNode(name);

	private static IReadOnlyList<Engine_UiWorldMapPictureView.Row> Rows(int count)
	{
		var rows = new List<Engine_UiWorldMapPictureView.Row>();
		for (int i = 0; i < count; ++i)
		{
			rows.Add(new Engine_UiWorldMapPictureView.Row(
				"Place " + i, i % 2 == 0, i == 1, Engine_UiWorldMapPictureView.Badge.Key, i == 12));
		}

		return rows;
	}

	[TestCase, RequireGodotRuntime]
	public void TheOpenMapStandsABackdropOverTheWholeCanvasAndTheListAndPanelBacks()
	{
		var space = new Node3D();
		var tree = (SceneTree)Engine.GetMainLoop();
		tree.Root.AddChild(space);
		try
		{
			var view = new Engine_UiWorldMapPictureView();
			space.AddChild(view);
			Engine_UiWorldMapPicture.FullLayout layout = Layout();
			var pins = new List<Engine_UiWorldMapPictureView.Pin>
			{
				new(layout.Map.GetCenter(), 20f, string.Empty, true, true, true, Engine_UiWorldMapPictureView.Badge.None),
			};
			IReadOnlyList<Engine_UiWorldMapPictureView.Row> rows = Rows(30);
			view.FeedFull(
				new Engine_UiWorldMapPictureView.FullStage(layout, 1f / 60f), pins, rows, 2, 0, null, null, string.Empty, null);

			AssertThat(view.Visible).IsTrue();
			MeshInstance3D backdrop = Part(view, "Backdrop");
			AssertThat(backdrop.Visible).IsTrue();
			AssertThat(backdrop.Scale.X).IsEqual(layout.Canvas.Size.X);
			AssertThat(backdrop.Scale.Y).IsEqual(layout.Canvas.Size.Y);
			AssertThat(Part(view, "ListBack").Visible).IsTrue();
			AssertThat(Part(view, "PanelBack").Visible).IsTrue();
			AssertThat(Part(view, "RowBar").Visible).IsTrue();

			// More rows than fit: the bar shows, and the rule stands only where the first listed-only row is in sight.
			AssertThat(view.VisibleRows).IsLess(rows.Count);
			AssertThat(view.VisibleRows).IsGreater(5);
			AssertThat(view.RowHeight).IsGreater(0f);
			AssertThat(Mathf.IsEqualApprox(view.VisibleRows, Mathf.Floor(layout.List.Size.Y / view.RowHeight))).IsTrue();
			AssertThat(Part(view, "ScrollThumb").Visible).IsTrue();
			AssertThat(Part(view, "GroupRule").Visible).IsFalse();

			// Scrolled to the group's start (row 12 is on the second line of the list): the rule shows.
			view.FeedFull(
				new Engine_UiWorldMapPictureView.FullStage(layout, 1f / 60f), pins, rows, 12, 10, null, null, string.Empty, null);
			AssertThat(Part(view, "GroupRule").Visible).IsTrue();

			// A list that fits has no scroll bar.
			view.FeedFull(
				new Engine_UiWorldMapPictureView.FullStage(layout, 1f / 60f), pins, Rows(4), 0, 0, null, null, string.Empty, null);
			AssertThat(Part(view, "ScrollThumb").Visible).IsFalse();
		}
		finally
		{
			space.QueueFree();
		}
	}

	[TestCase, RequireGodotRuntime]
	public void ThePreviewIsTheArtAndNothingElseAndTheNextFullFrameBringsTheRestBack()
	{
		var space = new Node3D();
		var tree = (SceneTree)Engine.GetMainLoop();
		tree.Root.AddChild(space);
		try
		{
			var view = new Engine_UiWorldMapPictureView();
			space.AddChild(view);
			Engine_UiWorldMapPicture.FullLayout layout = Layout();
			var pins = new List<Engine_UiWorldMapPictureView.Pin>();
			view.FeedFull(
				new Engine_UiWorldMapPictureView.FullStage(layout, 1f / 60f), pins, Rows(5), 0, 0, null, null, string.Empty, null);
			AssertThat(Part(view, "Backdrop").Visible).IsTrue();

			(Rect2 map, Rect2 prompt) = Engine_UiWorldMapPicture.Preview(new Rect2(0f, -300f, 480f, 600f), new Vector2(1254f, 1007f), 30f);
			view.FeedPreview(map, prompt, "A  Open map", null);
			AssertThat(view.Visible).IsTrue();
			AssertThat(Part(view, "Backdrop").Visible).IsFalse();
			AssertThat(Part(view, "ListBack").Visible).IsFalse();
			AssertThat(Part(view, "PanelBack").Visible).IsFalse();
			AssertThat(Part(view, "RowBar").Visible).IsFalse();
			// The test host's res:// is not the game project, so the view cannot load the art itself here (HasArt is
			// false and the art quad stays down); the art's own decode is proved on its real file below.

			view.TakeDown();
			AssertThat(view.Visible).IsFalse();
			view.FeedFull(
				new Engine_UiWorldMapPictureView.FullStage(layout, 1f / 60f), pins, Rows(5), 0, 0, null, null, string.Empty, null);
			AssertThat(view.Visible).IsTrue();
			AssertThat(Part(view, "Backdrop").Visible).IsTrue();
		}
		finally
		{
			space.QueueFree();
		}
	}

	[TestCase, RequireGodotRuntime]
	public void TheShippedMapArtDecodesAtItsFullSize()
	{
		string path = System.IO.Path.Combine(RepoSourceHelper.RepoRoot, "Godot", "assets", "ui", "worldmap", "albion.webp");
		Image? image = Engine_UiWorldMapPictureView.LoadRawImage(path);
		AssertThat(image).IsNotNull();
		AssertThat(image!.GetWidth()).IsEqual(2560);
		AssertThat(image.GetHeight()).IsEqual(2055);
	}

	[TestCase, RequireGodotRuntime]
	public void AMedallionIsHitWithinTheRadiusItIsDrawnAt()
	{
		var space = new Node3D();
		var tree = (SceneTree)Engine.GetMainLoop();
		tree.Root.AddChild(space);
		try
		{
			var view = new Engine_UiWorldMapPictureView();
			space.AddChild(view);
			Engine_UiWorldMapPicture.FullLayout layout = Layout();
			var pins = new List<Engine_UiWorldMapPictureView.Pin>
			{
				new(layout.Map.GetCenter(), 20f, string.Empty, true, false, false, Engine_UiWorldMapPictureView.Badge.None),
			};
			AssertThat(view.DrawnRadius(0, 20f)).IsEqual(20f);
			view.FeedFull(
				new Engine_UiWorldMapPictureView.FullStage(layout, 1f / 60f), pins, Rows(2), 0, 0, null, null, string.Empty, null);
			AssertThat(view.DrawnRadius(0, 20f)).IsEqual(20f);

			// Selected, it eases up towards its grown size.
			pins[0] = pins[0] with { Selected = true };
			for (int i = 0; i < 30; ++i)
			{
				view.FeedFull(
					new Engine_UiWorldMapPictureView.FullStage(layout, 1f / 60f), pins, Rows(2), 0, 0, null, null, string.Empty, null);
			}

			AssertThat(Mathf.IsEqualApprox(view.DrawnRadius(0, 20f), 20f * Engine_UiWorldMapPicture.GrowTo)).IsTrue();
		}
		finally
		{
			space.QueueFree();
		}
	}
}
