using System.Collections.Generic;
using Godot;
using Refii.Game;
using Refii.Ui;

namespace Refii.Titles.Fable2;

/// <summary>
/// The picture world map's drive (<see cref="Engine_UiWorldMapPicture"/>): a frame of the page that stands
/// first on a region row of the world map screen. It binds the guest's region rows to the drawn markers,
/// moves the list's highlight onto the marker the mouse is over or the pad has jumped to (the lever a list
/// click uses, <see cref="Engine_FrontEndMenuView.PointAt"/>, so the guest fills that region's own page), takes
/// a click on a visited marker as that row's own A (the guest's stop chooser; travel stays its code), and
/// words the hover card from the statement the guest made.
/// </summary>
public partial class GameUi
{
	private Engine_UiWorldMapPictureView? _worldMapView;

	private Engine_UiWorldMapPicture.Binding? _worldBinding;

	private Engine_UiExpandableMenu.Item? _worldBindingParent;

	private int _worldBindingCount = -1;

	private string _worldBindingSaid = string.Empty;

	private readonly List<Vector2> _worldPlaced = new();

	private readonly List<Vector2> _worldDesign = new();

	private readonly List<bool> _worldReachable = new();

	private readonly List<Engine_UiExpandableMenu.Item?> _worldRows = new();

	private readonly List<Engine_UiWorldMapPictureView.Pin> _worldPins = new();

	private Engine_UiWorldMapPicture.Stepper _worldStepper;

	/// <summary>The marker the mouse last moved onto, or -1 (the pad's jump and the pointer leaving a marker clear it).</summary>
	private int _worldHover = -1;

	private Vector2 _worldPointerWas;

	private string _worldCardKey = string.Empty;

	private string _worldCardText = string.Empty;

	private uint _worldHereKey;

	private string? _worldHereId;

	/// <summary>The default span of the picture when the minimap's image cannot be measured, in page units.</summary>
	private const float WorldMapFallbackSpan = 240f;

	/// <summary>Whether the world map's picture owns the up/down push this frame (so the list does not also step).</summary>
	private bool WorldMapPictureOwnsDirection(uint screenId) =>
		screenId == WorldMapScreenId && Engine_UiWorldMapPicture.Standing(_screenMenu?.Script.Highlighted);

	/// <summary>
	/// The picture's frame. True when the picture stood this frame (so the minimap's own turn and markers
	/// stand down); false when the page is the readout or the minimap, or the data did not load.
	/// </summary>
	private bool DriveWorldMapPicture(Engine_UiOwnedBook book, Engine_UiExpandableMenu.Item row, double delta)
	{
		if (Engine_UiWorldMapPicture.Data is not { } data)
		{
			// No data, no picture: the readout stands, as it did before the picture existed.
			Engine_UiWorldMapPicture.LeavePicture();
			return false;
		}

		if (book.NodeFor(Engine_UiMinimapPage.Contents) is not { } contents || _screenMenuView is null)
		{
			_worldMapView?.TakeDown();
			return false;
		}

		if (_worldMapView is null || !GodotObject.IsInstanceValid(_worldMapView))
		{
			_worldMapView = new Engine_UiWorldMapPictureView { Name = "WorldMapPicture" };
		}

		if (_worldMapView.GetParent() != contents)
		{
			_worldMapView.GetParent()?.RemoveChild(_worldMapView);
			contents.AddChild(_worldMapView);
		}

		BindWorldMapRows(data, row);
		Rect2 rect = Engine_UiWorldMapPicture.Fit(
			WorldMapCentre(book, contents, out float width), width, data.Size);
		int count = data.Regions.Count;
		PlaceWorldMarkers(data, rect, count);

		// What the guest stated for the highlighted row is kept per region, before the card reads it.
		Engine_UiExpandableMenu.Item? highlighted = _screenMenu?.Script.Highlighted;
		Engine_UiWorldMapCard.Remember(highlighted);
		int selected = IndexOfRow(highlighted);

		DriveWorldMapPointer(contents, selected);
		DriveWorldMapPad(selected, delta);
		DriveWorldMapClick(contents, book);
		selected = IndexOfRow(_screenMenu?.Script.Highlighted);
		int focus = _worldHover >= 0 ? _worldHover : selected;
		FeedWorldMap(data, rect, focus, selected, book);
		return true;
	}

	/// <summary>The guest's region rows beside the highlighted one, bound to the data's regions; rebuilt when the list's rows change.</summary>
	private void BindWorldMapRows(Engine_UiWorldMapPicture.MapData data, Engine_UiExpandableMenu.Item row)
	{
		Engine_UiExpandableMenu.Item? parent = row.Parent;
		IReadOnlyList<Engine_UiExpandableMenu.Item> siblings = parent?.Children ?? new List<Engine_UiExpandableMenu.Item> { row };
		if (_worldBinding is not null && ReferenceEquals(parent, _worldBindingParent) &&
			siblings.Count == _worldBindingCount)
		{
			return;
		}

		_worldBindingParent = parent;
		_worldBindingCount = siblings.Count;
		_worldBinding = Engine_UiWorldMapPicture.Bind(data, siblings, tag => _screenMenuView?.Resolve(tag) ?? tag);
		string complaint = _worldBinding.Complaint();
		if (complaint != _worldBindingSaid)
		{
			_worldBindingSaid = complaint;
			if (complaint.Length > 0)
			{
				GD.Print(complaint);
			}
		}
	}

	/// <summary>The minimap image's frame in the contents' units: its centre, and its width as the picture's span.</summary>
	private static Vector2 WorldMapCentre(Engine_UiOwnedBook book, Node3D contents, out float width)
	{
		width = WorldMapFallbackSpan;
		string path = "Foreground.Book.Pages." + Engine_UiMinimapPage.MapImage;
		if (book.NodeFor(path) is MeshInstance3D { Mesh: not null } image)
		{
			Aabb box = contents.GlobalTransform.AffineInverse() * image.GlobalTransform * image.GetAabb();
			if (box.Size.X > 1f)
			{
				width = box.Size.X;
				return new Vector2(box.Position.X + (box.Size.X * 0.5f), box.Position.Y + (box.Size.Y * 0.5f));
			}
		}

		return book.AuthoredPosition(path) is { } at ? new Vector2(at.X, at.Y) : Vector2.Zero;
	}

	/// <summary>Every marker's place in the contents' units and in design units, with the row it is bound to.</summary>
	private void PlaceWorldMarkers(Engine_UiWorldMapPicture.MapData data, Rect2 rect, int count)
	{
		_worldPlaced.Clear();
		_worldDesign.Clear();
		_worldReachable.Clear();
		_worldRows.Clear();
		for (int i = 0; i < count; ++i)
		{
			Engine_UiWorldMapPicture.Region region = data.Regions[i];
			_worldPlaced.Add(Engine_UiWorldMapPicture.Place(rect, data.Size, region.Design));
			_worldDesign.Add(region.Design);
			Engine_UiExpandableMenu.Item? bound = null;
			if (_worldBinding is { } binding && binding.Rows.TryGetValue(region.Id, out Engine_UiExpandableMenu.Item? found))
			{
				bound = found;
			}

			_worldRows.Add(bound);
			_worldReachable.Add(bound is not null);
		}
	}

	private int IndexOfRow(Engine_UiExpandableMenu.Item? row)
	{
		if (row is null)
		{
			return -1;
		}

		for (int i = 0; i < _worldRows.Count; ++i)
		{
			if (ReferenceEquals(_worldRows[i], row))
			{
				return i;
			}
		}

		return -1;
	}

	/// <summary>The pointer in the view's own units, or null when the pad has the menu.</summary>
	private Vector2? WorldMapPointer(Node3D contents)
	{
		if (Engine_UiPointer.Canvas is not { } canvas || _worldMapView is null)
		{
			return null;
		}

		Vector3 local = _worldMapView.GlobalTransform.AffineInverse() *
			new Vector3(canvas.X, canvas.Y, _worldMapView.GlobalPosition.Z);
		return new Vector2(local.X, local.Y);
	}

	/// <summary>
	/// The mouse over a marker highlights its row, as a list click does; only a pointer that has moved counts,
	/// so a mouse at rest does not fight the pad. A marker with no row (not yet visited) is hovered for its card
	/// and highlights nothing.
	/// </summary>
	private void DriveWorldMapPointer(Node3D contents, int selected)
	{
		if (WorldMapPointer(contents) is not { } pointer || Engine_UiPointer.Canvas is not { } canvas)
		{
			_worldHover = -1;
			return;
		}

		bool moved = canvas.DistanceSquaredTo(_worldPointerWas) > 0.25f;
		_worldPointerWas = canvas;
		if (moved)
		{
			_worldHover = Engine_UiWorldMapPicture.MarkerAt(
				_worldPlaced, pointer, Engine_UiWorldMapPictureView.HitRadius);
		}

		if (_worldHover >= 0 && _worldHover != selected && _worldRows[_worldHover] is { } hovered)
		{
			_screenMenuView!.PointAt(hovered);
		}
	}

	/// <summary>The stick or d-pad jumps to the nearest marker in its direction; off the last marker to the right, the page turns on.</summary>
	private void DriveWorldMapPad(int selected, double delta)
	{
		int x = Fable2Input.MenuHorizontal;
		int y = Fable2Input.MenuDirection;
		if (!_worldStepper.Step(x, y, (float)delta))
		{
			return;
		}

		int target = selected >= 0
			? Engine_UiWorldMapPicture.Nearest(_worldDesign, _worldReachable, selected, new Vector2(x, y))
			: FirstReachableWorldMarker();
		if (target >= 0 && _worldRows[target] is { } row)
		{
			_worldHover = -1;
			_screenMenuView!.PointAt(row);
		}
		else if (x > 0 && y == 0 && Engine_UiWorldMapPicture.CanTurn)
		{
			Engine_UiWorldMapPicture.LeavePicture();
		}
	}

	private int FirstReachableWorldMarker()
	{
		for (int i = 0; i < _worldReachable.Count; ++i)
		{
			if (_worldReachable[i])
			{
				return i;
			}
		}

		return -1;
	}

	/// <summary>
	/// A click on a visited marker is the row's own A once the carousel lets it through (the list's click path,
	/// <see cref="ClickDue"/>); on a marker not yet visited it does nothing; elsewhere on the page it turns on to
	/// the readout. True when the click was a marker's.
	/// </summary>
	private bool DriveWorldMapClick(Node3D contents, Engine_UiOwnedBook book)
	{
		if (!Engine_UiPointer.LeftPressed || WorldMapPointer(contents) is not { } pointer)
		{
			return false;
		}

		int hit = Engine_UiWorldMapPicture.MarkerAt(_worldPlaced, pointer, Engine_UiWorldMapPictureView.HitRadius);
		if (hit < 0)
		{
			if (Engine_UiWorldMapPicture.CanTurn && PageClicked(book))
			{
				Engine_UiWorldMapPicture.LeavePicture();
			}

			return false;
		}

		Engine_UiPointer.TakeLeft();
		if (_worldRows[hit] is { Ghosted: false } row && _screenMenuView is not null)
		{
			_worldHover = hit;
			_clickView = _screenMenuView;
			_clickItem = row;
			_clickPointed = false;
			_clickAt = Time.GetTicksMsec();
		}

		return true;
	}

	/// <summary>Words the card for the focused marker and hands the frame to the view.</summary>
	private void FeedWorldMap(
		Engine_UiWorldMapPicture.MapData data, Rect2 rect, int focus, int selected, Engine_UiOwnedBook book)
	{
		string? hereId = WorldMapHereId(data);
		_worldPins.Clear();
		for (int i = 0; i < data.Regions.Count; ++i)
		{
			_worldPins.Add(new Engine_UiWorldMapPictureView.Pin(
				_worldPlaced[i], _worldRows[i] is { Ghosted: false }, data.Regions[i].Id == hereId,
				i == focus, Engine_UiWorldMapPictureView.Badge.None));
		}

		string? card = null;
		Vector2 marker = Vector2.Zero;
		if (focus >= 0)
		{
			card = WorldMapCardText(data, focus, hereId, book);
			marker = _worldPlaced[focus];
		}

		_worldMapView!.Feed(rect, _worldPins, card, marker, _presentation?.Theme);
	}

	/// <summary>The region the hero stands in, from the guest's level; cached by the level's key.</summary>
	private string? WorldMapHereId(Engine_UiWorldMapPicture.MapData data)
	{
		if (GameWhereabouts.Current is not { } place)
		{
			return null;
		}

		if (place.Key != _worldHereKey)
		{
			_worldHereKey = place.Key;
			_worldHereId = Engine_UiWorldMapPicture.HereId(data, place.LevelKey, place.DisplayName);
			GD.Print($"[worldmap-picture] the hero's level '{place.LevelKey}' ({place.DisplayName}) is " +
				$"{(_worldHereId is null ? "no region of the map" : "region " + _worldHereId)}");
		}

		return _worldHereId;
	}

	/// <summary>The card's text for a region, rebuilt only when what it is made of changes.</summary>
	private string WorldMapCardText(
		Engine_UiWorldMapPicture.MapData data, int region, string? hereId, Engine_UiOwnedBook book)
	{
		Engine_UiExpandableMenu.Item? row = _worldRows[region];
		int index = Engine_UiWorldMapPage.RegionOf(row);
		Engine_UiWorldMapCard.Statement? statement = index >= 0 ? Engine_UiWorldMapCard.Last(index) : null;
		bool visited = row is { Ghosted: false };
		bool here = data.Regions[region].Id == hereId;
		string key = string.Concat(
			data.Regions[region].Id, "|", statement is null ? "0" : System.Runtime.CompilerServices.RuntimeHelpers
				.GetHashCode(statement).ToString(System.Globalization.CultureInfo.InvariantCulture),
			visited ? "v" : "n", here ? "h" : "-", Refii.Text.Engine_GameCulture.Current);
		if (key == _worldCardKey)
		{
			return _worldCardText;
		}

		string name = row is null
			? data.Regions[region].Label
			: row.StatedLabel ?? _screenMenuView?.Resolve(row.TextTag) ?? data.Regions[region].Label;
		string reason = book.Book?.Strings is { } strings &&
			strings.TryGetString("GUI_SCREEN_WORLD_MAP_CANNOT_FAST_TRAVEL", out string said) && said.Length > 0
				? said
				: Refii.Text.Engine_OwnWords.Say("REFII_WORLDMAP_CANNOT_TRAVEL");
		_worldCardKey = key;
		_worldCardText = string.Join(
			"\n", Engine_UiWorldMapCard.Lines(
				name, statement, visited, here, reason, Refii.Text.Engine_OwnWords.Say));
		return _worldCardText;
	}
}
