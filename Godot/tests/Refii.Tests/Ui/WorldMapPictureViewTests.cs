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
		Engine_UiWorldMapPicture.Full(new Rect2(-640f, -360f, 1280f, 720f), new Vector2(1254f, 1007f), 200f, 510f);

	private static MeshInstance3D Part(Node view, string name) => (MeshInstance3D)view.GetNode(name);

	[TestCase, RequireGodotRuntime]
	public void TheOpenMapStandsABackdropOverTheWholeCanvasAndNoBoxesForTheList()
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
			view.FeedFull(
				new Engine_UiWorldMapPictureView.FullStage(layout, 1f / 60f), pins, null, null, string.Empty, null);

			AssertThat(view.Visible).IsTrue();
			MeshInstance3D backdrop = Part(view, "Backdrop");
			AssertThat(backdrop.Visible).IsTrue();
			AssertThat(backdrop.Scale.X).IsEqual(layout.Canvas.Size.X);
			AssertThat(backdrop.Scale.Y).IsEqual(layout.Canvas.Size.Y);

			// The list is the pause widget, not this view's: no list boxes, bar, rule or scroll bar are made here.
			foreach (string gone in new[] { "ListBack", "PanelBack", "RowBar", "GroupRule", "ScrollThumb", "ScrollTrack" })
			{
				AssertThat(view.GetNodeOrNull(gone)).OverrideFailureMessage(gone).IsNull();
			}

			// A medallion and its badges are medallion-shader quads (one for the icon-less seal's rings here).
			AssertThat(view.GetNodeOrNull("Medallion0")).IsNotNull();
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
				new Engine_UiWorldMapPictureView.FullStage(layout, 1f / 60f), pins, null, null, string.Empty, null);
			AssertThat(Part(view, "Backdrop").Visible).IsTrue();

			(Rect2 map, Rect2 prompt) = Engine_UiWorldMapPicture.Preview(new Rect2(0f, -300f, 480f, 600f), new Vector2(1254f, 1007f), 30f);
			view.FeedPreview(map, prompt, "<a_img> Open map", null);
			AssertThat(view.Visible).IsTrue();
			AssertThat(Part(view, "Backdrop").Visible).IsFalse();
			AssertThat(Part(view, "PanelRule").Visible).IsFalse();

			view.TakeDown();
			AssertThat(view.Visible).IsFalse();
			view.FeedFull(
				new Engine_UiWorldMapPictureView.FullStage(layout, 1f / 60f), pins, null, null, string.Empty, null);
			AssertThat(view.Visible).IsTrue();
			AssertThat(Part(view, "Backdrop").Visible).IsTrue();
		}
		finally
		{
			space.QueueFree();
		}
	}

	[TestCase, RequireGodotRuntime]
	public void WithoutTheBackdropPictureTheFlatColourStandsAndTheBadgeFilesAreNamed()
	{
		var space = new Node3D();
		var tree = (SceneTree)Engine.GetMainLoop();
		tree.Root.AddChild(space);
		try
		{
			var view = new Engine_UiWorldMapPictureView();
			space.AddChild(view);
			view.FeedFull(
				new Engine_UiWorldMapPictureView.FullStage(Layout(), 1f / 60f), new List<Engine_UiWorldMapPictureView.Pin>(),
				null, null, string.Empty, null);

			// The test host's res:// is not the game project, so the picture is not found here and the flat colour draws.
			AssertThat(view.HasBackdropPicture).IsFalse();
			AssertThat(Part(view, "Backdrop").Visible).IsTrue();
			AssertThat(view.GetNodeOrNull("BackdropArt")).IsNull();
		}
		finally
		{
			space.QueueFree();
		}

		AssertThat(Engine_UiWorldMapPictureView.BadgeFile(Engine_UiWorldMapPictureView.Badge.Quest))
			.IsEqual("res://assets/ui/worldmap/badges/quest.png");
		AssertThat(Engine_UiWorldMapPictureView.BadgeFile(Engine_UiWorldMapPictureView.Badge.Key))
			.IsEqual("res://assets/ui/worldmap/badges/key.png");
	}

	[TestCase, RequireGodotRuntime]
	public void TheShippedBackdropAndBadgeArtDecodeAsSixteenByNineAndSquare()
	{
		string folder = System.IO.Path.Combine(RepoSourceHelper.RepoRoot, "Godot", "assets", "ui", "worldmap");
		Image? backdrop = Engine_UiWorldMapPictureView.LoadRawImage(System.IO.Path.Combine(folder, "backdrop.webp"));
		AssertThat(backdrop).IsNotNull();
		AssertThat(backdrop!.GetWidth() * 9).IsEqual(backdrop.GetHeight() * 16);
		foreach (string badge in new[] { "quest", "key", "repair", "family" })
		{
			Image? art = Engine_UiWorldMapPictureView.LoadRawImage(System.IO.Path.Combine(folder, "badges", badge + ".png"));
			AssertThat(art).OverrideFailureMessage(badge).IsNotNull();
			AssertThat(art!.GetWidth()).OverrideFailureMessage(badge).IsEqual(art.GetHeight());
		}
	}

	[TestCase]
	public void TheMedallionShaderIsShippedWithItsSidecarAndStatesEveryRing()
	{
		string path = System.IO.Path.Combine(
			RepoSourceHelper.RepoRoot, "Godot", "src", "Titles", "Fable2", "ui", "ui_worldmap_medallion.gdshader");
		AssertThat(System.IO.File.Exists(path + ".uid")).IsTrue();
		string text = System.IO.File.ReadAllText(path);
		foreach (string needle in new[]
		{
			"unshaded", "blend_mix", "depth_draw_never", "cull_disabled", "fwidth", "uniform float inner",
			"uniform float ring_width", "uniform vec4 ring_colour", "outer_ring_colour", "outer_ring_width", "uniform vec4 tint",
			"uniform sampler2D tex",
		})
		{
			AssertThat(text.Contains(needle)).OverrideFailureMessage(needle).IsTrue();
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
				new Engine_UiWorldMapPictureView.FullStage(layout, 1f / 60f), pins, null, null, string.Empty, null);
			AssertThat(view.DrawnRadius(0, 20f)).IsEqual(20f);

			// Selected, it eases up towards its grown size.
			pins[0] = pins[0] with { Selected = true };
			for (int i = 0; i < 30; ++i)
			{
				view.FeedFull(
					new Engine_UiWorldMapPictureView.FullStage(layout, 1f / 60f), pins, null, null, string.Empty, null);
			}

			AssertThat(Mathf.IsEqualApprox(view.DrawnRadius(0, 20f), 20f * Engine_UiWorldMapPicture.GrowTo)).IsTrue();
		}
		finally
		{
			space.QueueFree();
		}
	}
}
