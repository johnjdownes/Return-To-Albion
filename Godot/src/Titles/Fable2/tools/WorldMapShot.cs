using System.Collections.Generic;
using Godot;

namespace Refii.Titles.Fable2;

/// <summary>
/// Renders the open full-screen world map to a PNG, so the layout can be looked at without the game: the shipped
/// art and data, the layout the drive computes for a 16:9 canvas, a mix of visited and unvisited places, the hero's
/// ring, one selected medallion grown, the list down the left with its rule between the places on the map and the
/// listed-only ones. There is no theme here (the game's fonts come from the game's own files), so no text is drawn.
///
/// Run under a software renderer, as the shader check is:
/// `VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -a godot --path Godot res://debug/worldmap_shot.tscn`;
/// the output is `REFII_WORLDMAP_SHOT` or `user://worldmap_page.png`.
/// </summary>
public partial class WorldMapShot : Node
{
	private const int Frames = 40;

	private static readonly Vector2I Pixels = new(1280, 720);

	private SubViewport? _viewport;

	private Engine_UiWorldMapPictureView? _view;

	private readonly List<Engine_UiWorldMapPictureView.Pin> _pins = new();

	private readonly List<Engine_UiWorldMapPictureView.Row> _rows = new();

	private int _frame;

	public override void _Ready()
	{
		_viewport = new SubViewport { Size = Pixels, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
		AddChild(_viewport);
		_viewport.AddChild(new Camera3D
		{
			Projection = Camera3D.ProjectionType.Orthogonal, Size = 720f, Position = new Vector3(0f, 0f, 50f),
			Far = 200f,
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

		var canvas = new Rect2(-640f, -360f, 1280f, 720f);
		Engine_UiWorldMapPicture.FullLayout layout = Engine_UiWorldMapPicture.Full(canvas, data.Size, 0f);
		var unvisited = new HashSet<string> { "wraithmarsh", "bloodstone", "colosseum", "snowglobe", "fairfax_gardens" };
		float mapRadius = data.Medallion * 0.5f * (layout.Map.Size.X / data.Size.X);
		_pins.Clear();
		_rows.Clear();
		var names = new List<string>();
		var docks = new List<bool>();
		foreach (Engine_UiWorldMapPicture.Region region in data.Regions)
		{
			names.Add(region.Label);
			docks.Add(region.Dock);
			if (region.Dock)
			{
				continue;
			}

			_pins.Add(new Engine_UiWorldMapPictureView.Pin(
				Engine_UiWorldMapPicture.Place(layout.Map, data.Size, region.Design), mapRadius, region.IconPath,
				!unvisited.Contains(region.Id), region.Id == "bowerstone_market", region.Id == "oakfield",
				region.Id == "rookridge"
					? Engine_UiWorldMapPictureView.Badge.Quest | Engine_UiWorldMapPictureView.Badge.Key
					: Engine_UiWorldMapPictureView.Badge.None));
		}

		var order = new List<int>();
		Engine_UiWorldMapPicture.ListOrder(names, docks, System.Globalization.CultureInfo.InvariantCulture, order);
		for (int d = 0; d < order.Count; ++d)
		{
			Engine_UiWorldMapPicture.Region region = data.Regions[order[d]];
			_rows.Add(new Engine_UiWorldMapPictureView.Row(
				region.Label, !unvisited.Contains(region.Id), region.Id == "bowerstone_market",
				Engine_UiWorldMapPictureView.Badge.None, region.Dock && (d == 0 || !data.Regions[order[d - 1]].Dock)));
		}

		_view!.FeedFull(
			new Engine_UiWorldMapPictureView.FullStage(layout, delta), _pins, _rows, 2, 0, null, null, string.Empty, null);
	}
}
