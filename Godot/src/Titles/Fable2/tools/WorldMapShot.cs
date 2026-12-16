using System.Collections.Generic;
using Godot;

namespace Refii.Titles.Fable2;

/// <summary>
/// Renders the picture world map's page to a PNG, so the picture can be looked at without the game: the
/// shipped art and data, the layout the drive computes for a page of the book's proportions, a mix of visited
/// and unvisited regions, the hero's ring, one picked medallion grown, the dock with the fallback seal for two
/// guest rows the data has no region for. There is no theme here (the game's fonts come from the game's own
/// files), so the hover card and the dock's names are not drawn.
///
/// Run under a software renderer, as the shader check is:
/// `VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -a godot --path Godot res://debug/worldmap_shot.tscn`;
/// the output is `REFII_WORLDMAP_SHOT` or `user://worldmap_page.png`.
/// </summary>
public partial class WorldMapShot : Node
{
	private const int Frames = 40;

	private static readonly Vector2I Pixels = new(660, 960);

	private SubViewport? _viewport;

	private Engine_UiWorldMapPictureView? _view;

	private readonly List<Engine_UiWorldMapPictureView.Pin> _pins = new();

	private int _frame;

	public override void _Ready()
	{
		_viewport = new SubViewport { Size = Pixels, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
		AddChild(_viewport);
		_viewport.AddChild(new Camera3D
		{
			Projection = Camera3D.ProjectionType.Orthogonal, Size = 480f, Position = new Vector3(0f, 0f, 50f),
			Far = 200f,
		});
		_viewport.AddChild(new MeshInstance3D
		{
			Mesh = new QuadMesh { Size = new Vector2(330f, 480f) },
			Position = new Vector3(0f, 0f, 0.5f),
			MaterialOverride = new StandardMaterial3D
			{
				ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
				AlbedoColor = new Color(0.90f, 0.84f, 0.70f),
			},
		});
		_view = new Engine_UiWorldMapPictureView();
		_viewport.AddChild(_view);
	}

	public override void _Process(double delta)
	{
		if (_view is null || _viewport is null)
		{
			return;
		}

		FeedFrame(1f / 60f);
		if (++_frame < Frames)
		{
			return;
		}

		string path = System.Environment.GetEnvironmentVariable("REFII_WORLDMAP_SHOT") is { Length: > 0 } given
			? given
			: ProjectSettings.GlobalizePath("user://worldmap_page.png");
		Error result = _viewport.GetTexture().GetImage().SavePng(path);
		GD.Print($"[worldmap-shot] saved {path}: {result}");
		GetTree().Quit(result == Error.Ok ? 0 : 1);
	}

	private void FeedFrame(float delta)
	{
		Engine_UiWorldMapPicture.MapData? data = Engine_UiWorldMapPicture.Parse(
			System.Text.Encoding.UTF8.GetString(FileAccess.GetFileAsBytes(Engine_UiWorldMapPicture.DataAsset)));
		if (data is null)
		{
			GD.Print("[worldmap-shot] the data file did not parse");
			GetTree().Quit(1);
			return;
		}

		var page = new Rect2(-165f, -240f, 330f, 480f);
		int docked = data.DockCount + 2;
		Engine_UiWorldMapPicture.PageLayout layout = Engine_UiWorldMapPicture.Layout(
			page, data.Size, docked, 30f);
		var unvisited = new HashSet<string> { "wraithmarsh", "bloodstone", "colosseum", "snowglobe", "fairfax_gardens" };
		float mapRadius = data.Medallion * 0.5f * layout.Unit;
		_pins.Clear();
		int dock = 0;
		foreach (Engine_UiWorldMapPicture.Region region in data.Regions)
		{
			Vector2 at = region.Dock
				? Engine_UiWorldMapPicture.DockAt(layout, page.GetCenter().X, dock++, docked)
				: Engine_UiWorldMapPicture.Place(layout.Map, data.Size, region.Design);
			_pins.Add(new Engine_UiWorldMapPictureView.Pin(
				at, region.Dock ? layout.DockRadius : mapRadius, region.IconPath, !unvisited.Contains(region.Id),
				region.Id == "bowerstone_market", region.Id == "oakfield",
				region.Id == "rookridge"
					? Engine_UiWorldMapPictureView.Badge.Quest | Engine_UiWorldMapPictureView.Badge.Key
					: Engine_UiWorldMapPictureView.Badge.None,
				region.Dock ? region.Label : null));
		}

		for (int extra = 0; extra < 2; ++extra)
		{
			_pins.Add(new Engine_UiWorldMapPictureView.Pin(
				Engine_UiWorldMapPicture.DockAt(layout, page.GetCenter().X, dock++, docked), layout.DockRadius,
				string.Empty, true, false, false, Engine_UiWorldMapPictureView.Badge.None, "Extra"));
		}

		_view!.Feed(
			new Engine_UiWorldMapPictureView.Stage(page, layout.Map, delta, layout.DockStep * 0.98f), _pins, null,
			Vector2.Zero, null);
	}
}
