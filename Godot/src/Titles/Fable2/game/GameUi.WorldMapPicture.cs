using System;
using System.Collections.Generic;
using Godot;
using Refii.Game;
using Refii.Ui;

namespace Refii.Titles.Fable2;

/// <summary>
/// The picture world map's drive (<see cref="Engine_UiWorldMapPicture"/>): a frame of the page that stands
/// first on the world map's `WorldMap` row and on a region row. It binds the guest's region rows to the
/// drawn medallions (the Regions folder's rows, whether the folder is open or shut), moves the list's
/// highlight onto the medallion the mouse is over or the pad has jumped to (the lever a list click uses,
/// <see cref="Engine_FrontEndMenuView.PointAt"/>, after opening the Regions folder, so the guest fills that
/// region's own page), takes a click on a visited medallion as that row's own A (the guest's stop chooser;
/// travel stays its code), and words the hover card from the statement the guest made.
///
/// THE ITEMS. Every medallion the page shows is one item: the data's on-map regions, the data's dock regions
/// (the downloadable content's, which have no place on the map), and any guest region row no medallion claimed
/// (a region the data does not know, or an alias miss), which is listed in the dock with the fallback seal so
/// every stop the guest offers can be reached from the picture. Dock items work as map items do: hover, click,
/// A, and the pad's jump.
/// </summary>
public partial class GameUi
{
	/// <summary>One medallion the page shows: a region of the data, or a guest row the data has no region for.</summary>
	private sealed class WorldItem
	{
		public string Id = string.Empty;

		/// <summary>The data's label, or the row's own name for a row the data does not know.</summary>
		public string Label = string.Empty;

		/// <summary>The guest's own words for the region, resolved when the item was made; empty for none.</summary>
		public string Resolved = string.Empty;

		public string Icon = string.Empty;

		public Vector2 Design;

		public bool Dock;

		public Engine_UiExpandableMenu.Item? Row;

		/// <summary>The name to show: the guest's stated label while it has one, else the words resolved from its tag, else the data's.</summary>
		public string Name => Row?.StatedLabel ?? (Resolved.Length != 0 ? Resolved : Label);
	}

	private Engine_UiWorldMapPictureView? _worldMapView;

	private Engine_UiWorldMapPicture.Binding? _worldBinding;

	private Engine_UiExpandableMenu.Item? _worldBindingFolder;

	private Engine_UiExpandableMenu.Item? _worldBindingFirst;

	private int _worldBindingCount = -1;

	private Engine_UiWorldMapPicture.MapData? _worldBindingData;

	private string _worldBindingSaid = string.Empty;

	private readonly List<WorldItem> _worldItems = new();

	/// <summary>The `WorldMap` row the pad goes back up to from the picture, found with the folder.</summary>
	private Engine_UiExpandableMenu.Item? _worldMapRow;

	private readonly List<Vector2> _worldPlaced = new();

	private readonly List<Vector2> _worldDesign = new();

	private readonly List<bool> _worldReachable = new();

	private readonly List<float> _worldRadii = new();

	private readonly List<Engine_UiWorldMapPictureView.Pin> _worldPins = new();

	private Engine_UiWorldMapPicture.Stepper _worldStepper;

	/// <summary>The medallion the mouse last moved onto, or -1, and the one the highlight is still to be put on (<see cref="Engine_UiWorldMapPicture.HoverStep"/>).</summary>
	private int _worldHover = -1;

	private int _worldWant = -1;

	/// <summary>The medallion the list's highlight was on last frame, to tell a move of the cursor by another route.</summary>
	private int _worldSelectedWas = -1;

	private Vector2 _worldPointerWas;

	private uint _worldHereKey;

	private string? _worldHereId;

	/// <summary>What the card was last worded from, compared field by field so the check allocates nothing.</summary>
	private int _worldCardItem = -1;

	private object? _worldCardStatement;

	private Engine_UiWorldMapCard.PropertyTotals? _worldCardProps;

	private bool _worldCardVisited;

	private bool _worldCardHere;

	private string _worldCardCulture = string.Empty;

	private string _worldCardName = string.Empty;

	private string _worldCardText = string.Empty;

	/// <summary>The page's rectangle in the contents' units, measured once the page is at rest.</summary>
	private Rect2 _worldPage;

	private ulong _worldPageFor;

	private bool _worldPageSet;

	private double _worldPageWait;

	/// <summary>The default span of the page when it cannot be measured, in page units.</summary>
	private const float WorldMapFallbackSpan = 240f;

	/// <summary>
	/// Whether the world map's picture owns the up/down push this frame (so the list does not also step): on a
	/// region row, where the stick moves between medallions. On the `WorldMap` row (and the Regions header) the
	/// list keeps its own push, so the pad can still walk off the picture to the other categories.
	/// </summary>
	private bool WorldMapPictureOwnsDirection(uint screenId) =>
		screenId == WorldMapScreenId && _screenMenu?.Script.Highlighted is { } row &&
		Engine_UiWorldMapPage.RegionOf(row) >= 0 && Engine_UiWorldMapPicture.Standing(row);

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

		// The picture's own row (or the Regions header) stands it, and the region row a medallion picks next must
		// open on the picture, not on a readout the player once turned to.
		Engine_UiWorldMapPicture.NoteRow(row);

		// The box the last frame's A opened has closed (this drive runs only while no box is up): it is no longer ours to draw.
		if (_worldBoxSeen)
		{
			_worldBoxSeen = false;
			_worldChooserArmed = false;
		}

		BindWorldMapRows(data, row);
		if (!WorldMapPage(book, contents, delta, out Rect2 page))
		{
			// The page is still sliding in: it is measured when it rests.
			_worldMapView.TakeDown();
			return true;
		}

		int docked = 0;
		foreach (WorldItem item in _worldItems)
		{
			if (item.Dock)
			{
				++docked;
			}
		}

		Engine_UiTheme? theme = _presentation?.Theme;
		Engine_UiWorldMapPicture.PageLayout layout = Engine_UiWorldMapPicture.Layout(
			page, data.Size, docked, _worldMapView.LabelHeight(theme), data.DockBand);
		PlaceWorldItems(data, layout, page.GetCenter().X);

		// What the guest stated for the highlighted row is kept per region, before the card reads it.
		Engine_UiExpandableMenu.Item? highlighted = _screenMenu?.Script.Highlighted;
		Engine_UiWorldMapCard.Remember(highlighted);
		int selected = IndexOfRow(highlighted);

		DriveWorldMapPointer(contents, selected);
		DriveWorldMapPad(highlighted, selected, delta);
		if (Fable2Input.MenuAcceptPressed && Engine_UiWorldMapPage.RegionOf(highlighted) >= 0 &&
			highlighted is { Ghosted: false })
		{
			ArmWorldChooser();
		}

		DriveWorldMapClick(contents, book, highlighted);
		selected = IndexOfRow(_screenMenu?.Script.Highlighted);
		int focus = _worldHover >= 0 ? _worldHover : selected;
		FeedWorldMap(data, page, layout, focus, book, (float)delta);
		return true;
	}

	/// <summary>
	/// The guest's region rows, bound to the data's regions, and the items made of them; rebuilt when the
	/// folder's rows change. The rows are the Regions folder's, found from the highlighted row whether the folder
	/// is open or shut, so the picture binds on the `WorldMap` row too.
	/// </summary>
	private void BindWorldMapRows(Engine_UiWorldMapPicture.MapData data, Engine_UiExpandableMenu.Item row)
	{
		Engine_UiExpandableMenu.Item? folder = Engine_UiWorldMapPicture.RegionFolder(row);
		Engine_UiExpandableMenu.Item? first = folder is { Children.Count: > 0 } ? folder.Children[0] : null;
		int count = folder?.Children.Count ?? 0;
		if (_worldBinding is not null && ReferenceEquals(folder, _worldBindingFolder) &&
			ReferenceEquals(first, _worldBindingFirst) && count == _worldBindingCount &&
			ReferenceEquals(data, _worldBindingData))
		{
			return;
		}

		_worldBindingFolder = folder;
		_worldBindingFirst = first;
		_worldBindingCount = count;
		_worldBindingData = data;
		_worldMapRow = FindMapRow(folder?.Parent ?? row.Parent);
		_worldBinding = Engine_UiWorldMapPicture.Bind(
			data, folder?.Children ?? (IReadOnlyList<Engine_UiExpandableMenu.Item>)System.Array.Empty<Engine_UiExpandableMenu.Item>(),
			tag => _screenMenuView?.Resolve(tag) ?? tag);
		MakeWorldItems(data, _worldBinding);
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

	private static Engine_UiExpandableMenu.Item? FindMapRow(Engine_UiExpandableMenu.Item? root)
	{
		if (root is null)
		{
			return null;
		}

		foreach (Engine_UiExpandableMenu.Item entry in root.Children)
		{
			if (Engine_UiWorldMapPicture.IsMapRow(entry))
			{
				return entry;
			}
		}

		return null;
	}

	/// <summary>The items: the data's regions in the file's order with the rows bound to them, then each row the data has no region for.</summary>
	private void MakeWorldItems(Engine_UiWorldMapPicture.MapData data, Engine_UiWorldMapPicture.Binding binding)
	{
		_worldItems.Clear();
		foreach (Engine_UiWorldMapPicture.Region region in data.Regions)
		{
			binding.Rows.TryGetValue(region.Id, out Engine_UiExpandableMenu.Item? bound);
			_worldItems.Add(new WorldItem
			{
				Id = region.Id, Label = region.Label, Icon = region.IconPath, Design = region.Design,
				Dock = region.Dock, Row = bound,
				Resolved = bound is null ? string.Empty : _screenMenuView?.Resolve(bound.TextTag) ?? string.Empty,
			});
		}

		foreach (Engine_UiExpandableMenu.Item extra in binding.Extras)
		{
			string resolved = _screenMenuView?.Resolve(extra.TextTag) ?? string.Empty;
			_worldItems.Add(new WorldItem
			{
				Id = extra.Name, Label = resolved.Length != 0 ? resolved : extra.Name, Resolved = resolved, Dock = true,
				Row = extra,
			});
		}
	}

	/// <summary>
	/// The page's own rectangle in the contents' units (y up). The right-hand page is the half of the book's
	/// spread that lies right of its spine, measured from the book's drawn art once, when the page's contents
	/// rest at their authored place (they slide in, and a rectangle measured mid-slide would be shifted by the
	/// slide); where the book's bounds cannot be read it is the minimap image's frame. False while the page is
	/// still sliding in.
	/// </summary>
	private bool WorldMapPage(Engine_UiOwnedBook book, Node3D contents, double delta, out Rect2 page)
	{
		ulong id = contents.GetInstanceId();
		if (id != _worldPageFor)
		{
			_worldPageFor = id;
			_worldPageSet = false;
			_worldPageWait = 0.0;
		}

		page = _worldPage;
		if (_worldPageSet)
		{
			return true;
		}

		_worldPageWait += delta;
		bool atRest = book.AuthoredPosition(Engine_UiMinimapPage.Contents) is not { } authored ||
			new Vector2(contents.Position.X - authored.X, contents.Position.Y - authored.Y).Length() < 1f;
		if (!atRest && _worldPageWait < 1.5)
		{
			return false;
		}

		_worldPage = MeasureWorldMapPage(book, contents);
		_worldPageSet = true;
		GD.Print($"[worldmap-picture] the page stands at {_worldPage} in the contents' units");
		page = _worldPage;
		return true;
	}

	private Rect2 MeasureWorldMapPage(Engine_UiOwnedBook book, Node3D contents)
	{
		// The picture's own art must not stretch the book it is measured against.
		bool shown = _worldMapView?.Visible ?? false;
		_worldMapView?.TakeDown();
		Rect2? spread = (book.NodeFor("Foreground.Book") ?? book.Find("Book")) is { } paper
			? Engine_UiPointer.CanvasBounds(paper)
			: null;
		if (shown && _worldMapView is not null)
		{
			_worldMapView.Visible = true;
		}

		if (spread is { } bounds && (book.NodeFor("Foreground.Book.Pages") ?? book.Find("Pages")) is { } pages)
		{
			// The spine: where the pages' own layout has x = 0, found from two points of the line.
			float at0 = Engine_UiSeats.PointToLayout(pages, Vector2.Zero).X;
			float slope = Engine_UiSeats.PointToLayout(pages, Vector2.Right).X - at0;
			float spine = Mathf.Abs(slope) > 0.0001f ? -at0 / slope : bounds.GetCenter().X;
			var right = new Rect2(spine, bounds.Position.Y, bounds.End.X - spine, bounds.Size.Y);
			Transform3D inverse = contents.GlobalTransform.AffineInverse();
			float z = contents.GlobalPosition.Z;
			Vector3 a = inverse * new Vector3(right.Position.X, right.Position.Y, z);
			Vector3 b = inverse * new Vector3(right.End.X, right.End.Y, z);
			var local = new Rect2(
				Mathf.Min(a.X, b.X), Mathf.Min(a.Y, b.Y), Mathf.Abs(b.X - a.X), Mathf.Abs(b.Y - a.Y));
			if (local.Size.X >= 100f && local.Size.Y >= 100f)
			{
				return local;
			}
		}

		return WorldMapSlot(book, contents);
	}

	/// <summary>The minimap image's frame in the contents' units, as a page: the fallback when the book's own bounds cannot be read.</summary>
	private static Rect2 WorldMapSlot(Engine_UiOwnedBook book, Node3D contents)
	{
		string path = "Foreground.Book.Pages." + Engine_UiMinimapPage.MapImage;
		if (book.NodeFor(path) is MeshInstance3D { Mesh: not null } image)
		{
			Aabb box = contents.GlobalTransform.AffineInverse() * image.GlobalTransform * image.GetAabb();
			if (box.Size.X > 1f)
			{
				return new Rect2(box.Position.X, box.Position.Y, box.Size.X, box.Size.Y);
			}
		}

		Vector3 at = book.AuthoredPosition(path) ?? Vector3.Zero;
		return new Rect2(
			at.X - (WorldMapFallbackSpan * 0.5f), at.Y - (WorldMapFallbackSpan * 0.5f), WorldMapFallbackSpan,
			WorldMapFallbackSpan);
	}

	/// <summary>Every item's place in the contents' units and in design units (the pad's jump reads the latter), and the radius it is hit within.</summary>
	private void PlaceWorldItems(
		Engine_UiWorldMapPicture.MapData data, in Engine_UiWorldMapPicture.PageLayout layout, float centreX)
	{
		_worldPlaced.Clear();
		_worldDesign.Clear();
		_worldReachable.Clear();
		_worldRadii.Clear();
		int dockCount = 0;
		foreach (WorldItem item in _worldItems)
		{
			if (item.Dock)
			{
				++dockCount;
			}
		}

		int dock = 0;
		float mapRadius = data.Medallion * 0.5f * layout.Unit;
		for (int i = 0; i < _worldItems.Count; ++i)
		{
			WorldItem item = _worldItems[i];
			Vector2 at;
			float radius;
			if (item.Dock)
			{
				at = Engine_UiWorldMapPicture.DockAt(layout, centreX, dock++, dockCount);
				radius = layout.DockRadius;
			}
			else
			{
				at = Engine_UiWorldMapPicture.Place(layout.Map, data.Size, item.Design);
				radius = mapRadius;
			}

			_worldPlaced.Add(at);

			// The pad reads design units (y down). A dock item stands in the art's painted bottom strip when it
			// has one (else below the map); the same mapping states both.
			_worldDesign.Add(Engine_UiWorldMapPicture.ToDesign(layout.Map, data.Size, at));
			_worldReachable.Add(item.Row is not null);
			_worldRadii.Add(_worldMapView!.DrawnRadius(i, radius));
		}
	}

	private int IndexOfRow(Engine_UiExpandableMenu.Item? row)
	{
		if (row is null)
		{
			return -1;
		}

		for (int i = 0; i < _worldItems.Count; ++i)
		{
			if (ReferenceEquals(_worldItems[i].Row, row))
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
	/// Makes an item's row a visible row of the list, so the highlight (or a click) can land on it: the
	/// Regions folder is opened without a press, as the pad's own steps would have to do, and the cursor stays
	/// where it was until the highlight is moved on purpose. The view is not refreshed here: the highlight that
	/// follows in the same frame refreshes it once, and a refresh between the two would start the list's slide
	/// and make the highlight wait a frame (or never, for a push that is gone by then).
	/// </summary>
	private void RevealWorldRow(Engine_UiExpandableMenu.Item row)
	{
		if (row.Parent is { IsOpen: false } folder)
		{
			_screenMenu?.Unfold(folder);
		}
	}

	/// <summary>
	/// The mouse over a medallion highlights its row, as a list click does (the Regions folder opening first
	/// if it is shut) — on the frames the pointer moves, and again until the highlight has landed
	/// (<see cref="Engine_UiWorldMapPicture.HoverStep"/>); a mouse at rest does nothing, so it neither fights the
	/// pad nor undoes a Back. A medallion with no row (not yet visited) is hovered for its card and highlights
	/// nothing.
	/// </summary>
	private void DriveWorldMapPointer(Node3D contents, int selected)
	{
		if (WorldMapPointer(contents) is not { } pointer || Engine_UiPointer.Canvas is not { } canvas)
		{
			_worldHover = -1;
			_worldWant = -1;
			_worldSelectedWas = selected;
			return;
		}

		bool moved = canvas.DistanceSquaredTo(_worldPointerWas) > 0.25f;
		_worldPointerWas = canvas;
		int hit = moved ? Engine_UiWorldMapPicture.MarkerAt(_worldPlaced, _worldRadii, pointer) : -1;
		Engine_UiWorldMapPicture.HoverState next = Engine_UiWorldMapPicture.HoverStep(
			new Engine_UiWorldMapPicture.HoverState(_worldHover, _worldWant), moved, hit,
			hit >= 0 && hit < _worldItems.Count && _worldItems[hit].Row is not null, selected, _worldSelectedWas);
		_worldHover = next.Hover;
		_worldWant = next.Want;
		_worldSelectedWas = selected;
		if (_worldWant >= 0 && _worldWant < _worldItems.Count && _worldItems[_worldWant].Row is { } wanted)
		{
			Engine_UiWorldMapPicture.Prefer();
			RevealWorldRow(wanted);
			_screenMenuView!.PointAt(wanted);
		}
	}

	/// <summary>Forgets the pointer's hover and what it wanted: the screen is left, so a reopened one starts from where its list's cursor is.</summary>
	private void ForgetWorldMapPointer()
	{
		_worldHover = -1;
		_worldWant = -1;
		_worldSelectedWas = -1;
		_worldPointerWas = Vector2.Zero;
	}

	/// <summary>
	/// The stick or d-pad jumps to the nearest medallion in its direction. Off the `WorldMap` row only a push
	/// to the side enters the picture (up and down are the list's, so the pad can still reach Quests and the
	/// rest). On a medallion: off the last one to the right the page turns on to the readout, and up from the
	/// top goes back to the `WorldMap` row.
	/// </summary>
	private void DriveWorldMapPad(Engine_UiExpandableMenu.Item? highlighted, int selected, double delta)
	{
		int x = Fable2Input.MenuHorizontal;
		int y = Fable2Input.MenuDirection;

		// A on the picture's own row is a push into the picture, as a push to the side is.
		if (x == 0 && Fable2Input.MenuAcceptPressed && Engine_UiWorldMapPicture.IsMapRow(highlighted))
		{
			x = 1;
			_worldStepper = default;
		}

		bool listOwnsVertical = selected < 0 || Engine_UiWorldMapPicture.IsMapRow(highlighted);
		if (listOwnsVertical)
		{
			y = 0;
		}

		if (!_worldStepper.Step(x, y, (float)delta))
		{
			return;
		}

		int target = selected >= 0
			? Engine_UiWorldMapPicture.Nearest(_worldDesign, _worldReachable, selected, new Vector2(x, y))
			: x != 0 ? EntryWorldMarker() : -1;
		if (target >= 0 && _worldItems[target].Row is { } row)
		{
			// The highlight is wanted on it until it lands: a push that finds the list sliding is not lost.
			_worldHover = -1;
			_worldWant = target;
			Engine_UiWorldMapPicture.Prefer();
			RevealWorldRow(row);
			_screenMenuView!.PointAt(row);
		}
		else if (selected >= 0 && x == 0 && y < 0 && _worldMapRow is { } mapRow)
		{
			_worldHover = -1;
			_worldWant = -1;
			_screenMenuView!.PointAt(mapRow);
		}
		else if (selected >= 0 && x > 0 && y == 0 && Engine_UiWorldMapPicture.CanTurn)
		{
			Engine_UiWorldMapPicture.LeavePicture();
		}
	}

	/// <summary>The medallion a push into the picture lands on: where the hero stands, else the first with a row.</summary>
	private int EntryWorldMarker()
	{
		string? here = _worldHereId;
		int first = -1;
		for (int i = 0; i < _worldItems.Count; ++i)
		{
			if (_worldItems[i].Row is null)
			{
				continue;
			}

			if (here is not null && _worldItems[i].Id == here)
			{
				return i;
			}

			if (first < 0 && !_worldItems[i].Dock)
			{
				first = i;
			}
		}

		return first >= 0 ? first : FirstReachableWorldMarker();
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
	/// A click on a visited medallion is the row's own A once the carousel lets it through (the list's click
	/// path, <see cref="ClickDue"/>); on one not yet visited it does nothing; elsewhere on the page, from a
	/// region row, it turns on to the readout. True when the click was a medallion's.
	/// </summary>
	private bool DriveWorldMapClick(Node3D contents, Engine_UiOwnedBook book, Engine_UiExpandableMenu.Item? highlighted)
	{
		if (!Engine_UiPointer.LeftPressed || WorldMapPointer(contents) is not { } pointer)
		{
			return false;
		}

		int hit = Engine_UiWorldMapPicture.MarkerAt(_worldPlaced, _worldRadii, pointer);
		if (hit < 0)
		{
			if (Engine_UiWorldMapPage.RegionOf(highlighted) >= 0 && Engine_UiWorldMapPicture.CanTurn &&
				PageClicked(book))
			{
				Engine_UiWorldMapPicture.LeavePicture();
			}

			return false;
		}

		Engine_UiPointer.TakeLeft();
		if (_worldItems[hit].Row is { Ghosted: false } row && _screenMenuView is not null)
		{
			_worldHover = hit;
			Engine_UiWorldMapPicture.Prefer();
			ArmWorldChooser();
			RevealWorldRow(row);
			_clickView = _screenMenuView;
			_clickItem = row;
			_clickPointed = false;
			_clickAt = Time.GetTicksMsec();
		}

		return true;
	}

	private Func<Vector2, int>? _worldChooserRowAt;

	private Func<bool>? _worldChooserCanDraw;

	/// <summary>The row's A was fired from the picture (a click on a medallion, or A on a region row), so the box that opens next is the stop chooser.</summary>
	private bool _worldChooserArmed;

	private ulong _worldChooserArmedAt;

	/// <summary>The armed box has been seen up; its closing clears the arming.</summary>
	private bool _worldBoxSeen;

	/// <summary>How long an arming waits for its box to open.</summary>
	private const ulong WorldChooserArmedMs = 3000;

	private void ArmWorldChooser()
	{
		_worldChooserArmed = true;
		_worldChooserArmedAt = Time.GetTicksMsec();
	}

	/// <summary>
	/// Whether the MenuBox that is up is the stop chooser and the picture can draw it this frame (the surface asks
	/// each frame): armed by the row's A from the picture, over the world map, with the picture standing as the page
	/// that shows (not taken down for the readout, the minimap or a slide), its data loaded and a theme to word it.
	/// Otherwise the box keeps its own art — so does any other box a mod raises over the map.
	/// </summary>
	private bool WorldMapChooserCanDraw()
	{
		if (_worldChooserArmed && !_worldBoxSeen && Time.GetTicksMsec() - _worldChooserArmedAt > WorldChooserArmedMs)
		{
			_worldChooserArmed = false;
		}

		if (!_worldChooserArmed || _modal is not { ScreenId: WorldMapScreenId } || Engine_UiWorldMapPicture.Data is null ||
			_worldMapView is null || !GodotObject.IsInstanceValid(_worldMapView) || !_worldMapView.Visible ||
			_presentation?.Theme is null)
		{
			return false;
		}

		_worldBoxSeen = true;
		return true;
	}

	/// <summary>Wires the surface's question once.</summary>
	private void WireWorldChooser() => _surfaces.MenuBox.DrawsChooser ??= _worldChooserCanDraw ??= WorldMapChooserCanDraw;

	/// <summary>
	/// The stop pop-up's frame, run while the guest's chooser box is up over the world map (the surface owns the
	/// frame then, so the page's own drive does not run): the box's stated rows drawn beside the medallion that
	/// was picked, with a Back row of ours (<see cref="Engine_UiMenuChooser"/>). The surface answers; this only draws
	/// it and tells the surface where its rows are.
	/// </summary>
	private void DriveWorldMapChooser()
	{
		if (!_surfaces.MenuBox.ChooserUp || Engine_UiMenuChooser.Current is not { } chooser || _worldMapView is null ||
			!GodotObject.IsInstanceValid(_worldMapView) || _modal is not { ScreenId: WorldMapScreenId })
		{
			return;
		}

		int picked = IndexOfRow(_screenMenu?.Script.Highlighted);
		if (picked < 0)
		{
			picked = _worldCardItem;
		}

		Vector2 marker = picked >= 0 && picked < _worldPlaced.Count ? _worldPlaced[picked] : _worldPage.GetCenter();
		_worldMapView.FeedChooser(
			chooser, Refii.Text.Engine_OwnWords.Say("REFII_MENUBOX_BACK"), _worldPage, marker, _presentation?.Theme);
		Engine_UiMenuChooser.RowAt = _worldChooserRowAt ??= WorldChooserRowAt;
	}

	/// <summary>The pop-up row under a canvas point, found in the view's own units.</summary>
	private int WorldChooserRowAt(Vector2 canvas)
	{
		if (_worldMapView is null || !GodotObject.IsInstanceValid(_worldMapView))
		{
			return -1;
		}

		Vector3 local = _worldMapView.GlobalTransform.AffineInverse() *
			new Vector3(canvas.X, canvas.Y, _worldMapView.GlobalPosition.Z);
		return _worldMapView.ChooserRowAt(new Vector2(local.X, local.Y));
	}

	/// <summary>Words the card for the focused medallion and hands the frame to the view.</summary>
	private void FeedWorldMap(
		Engine_UiWorldMapPicture.MapData data, Rect2 page, in Engine_UiWorldMapPicture.PageLayout layout, int focus,
		Engine_UiOwnedBook book, float delta)
	{
		string? hereId = WorldMapHereId(data);
		Dictionary<string, Engine_UiWorldMapCard.PropertyTotals> props = WorldMapProperties(data);
		_worldPins.Clear();
		for (int i = 0; i < _worldItems.Count; ++i)
		{
			WorldItem item = _worldItems[i];
			_worldPins.Add(new Engine_UiWorldMapPictureView.Pin(
				_worldPlaced[i], item.Dock ? layout.DockRadius : data.Medallion * 0.5f * layout.Unit, item.Icon,
				item.Row is { Ghosted: false }, hereId is not null && item.Id == hereId, i == focus,
				BadgesOf(item, props), item.Dock ? item.Name : null));
		}

		string? card = null;
		Vector2 marker = Vector2.Zero;
		if (focus >= 0 && focus < _worldItems.Count)
		{
			card = WorldMapCardText(data, focus, hereId, book, props);
			marker = _worldPlaced[focus];
		}

		_worldMapView!.Feed(
			new Engine_UiWorldMapPictureView.Stage(page, layout.Map, delta, layout.DockStep * 0.98f, layout.SingleLine), _worldPins, card,
			marker, _presentation?.Theme);
	}

	private uint _worldPropsGeneration = uint.MaxValue;

	private Engine_UiWorldMapPicture.MapData? _worldPropsData;

	private Dictionary<string, Engine_UiWorldMapCard.PropertyTotals> _worldProps = new();

	private static readonly Dictionary<string, Engine_UiWorldMapCard.PropertyTotals> NoProperties = new();

	/// <summary>
	/// What the player owns per region, regrouped only when the guest's UI data generation moves (never per frame).
	/// The bridge's property list has no region field, so a property's region is read from its building name; one
	/// whose name states none is left out, and the first grouping after a change logs how many were placed.
	/// </summary>
	private Dictionary<string, Engine_UiWorldMapCard.PropertyTotals> WorldMapProperties(
		Engine_UiWorldMapPicture.MapData data)
	{
		uint generation = Fable2Bridge.UiDataGeneration();
		if (generation == _worldPropsGeneration && ReferenceEquals(data, _worldPropsData))
		{
			return _worldProps;
		}

		_worldPropsGeneration = generation;
		_worldPropsData = data;
		var facts = new List<Engine_UiWorldMapCard.PropertyFacts>();
		foreach (Refii.Host.HostBridge.Property property in Fable2Bridge.GetProperties(0))
		{
			facts.Add(new Engine_UiWorldMapCard.PropertyFacts(
				property.NameTag, Engine_UiPropertySource.Name(property), property.Income, property.Value,
				Engine_UiPropertySource.IsRepairable(property), property.RepairCost));
		}

		int unmatched = 0;
		_worldProps = facts.Count == 0
			? NoProperties
			: Engine_UiWorldMapPicture.PropertiesByRegion(data, facts, out unmatched);
		if (facts.Count != 0)
		{
			GD.Print($"[worldmap-picture] {facts.Count - unmatched} of {facts.Count} properties placed in a region by their building name");
		}

		return _worldProps;
	}

	/// <summary>A medallion's badges: Key while silver keys are left to find, Repair while an owned property there needs it. Quest and Family are not given: the guest's quest and family rows state no region.</summary>
	private static Engine_UiWorldMapPictureView.Badge BadgesOf(
		WorldItem item, Dictionary<string, Engine_UiWorldMapCard.PropertyTotals> props)
	{
		var badges = Engine_UiWorldMapPictureView.Badge.None;
		int index = Engine_UiWorldMapPage.RegionOf(item.Row);
		if (item.Row is { Ghosted: false } && index >= 0 && Engine_UiWorldMapCard.KeysLeft(Engine_UiWorldMapCard.Last(index)))
		{
			badges |= Engine_UiWorldMapPictureView.Badge.Key;
		}

		if (props.TryGetValue(item.Id, out Engine_UiWorldMapCard.PropertyTotals own) && own.NeedRepair > 0)
		{
			badges |= Engine_UiWorldMapPictureView.Badge.Repair;
		}

		return badges;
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

	/// <summary>The card's text for a medallion, rebuilt only when what it is made of changes (the fields are compared, no key is built).</summary>
	private string WorldMapCardText(
		Engine_UiWorldMapPicture.MapData data, int region, string? hereId, Engine_UiOwnedBook book,
		Dictionary<string, Engine_UiWorldMapCard.PropertyTotals> props)
	{
		WorldItem item = _worldItems[region];
		Engine_UiExpandableMenu.Item? row = item.Row;
		int index = Engine_UiWorldMapPage.RegionOf(row);
		Engine_UiWorldMapCard.Statement? statement = index >= 0 ? Engine_UiWorldMapCard.Last(index) : null;
		bool visited = row is { Ghosted: false };
		bool here = hereId is not null && item.Id == hereId;
		string name = item.Name;
		string culture = Refii.Text.Engine_GameCulture.Current;
		Engine_UiWorldMapCard.PropertyTotals? owned = props.TryGetValue(item.Id, out Engine_UiWorldMapCard.PropertyTotals found)
			? found
			: null;
		if (region == _worldCardItem && owned == _worldCardProps && ReferenceEquals(statement, _worldCardStatement) &&
			visited == _worldCardVisited && here == _worldCardHere && culture == _worldCardCulture &&
			name == _worldCardName)
		{
			return _worldCardText;
		}

		string reason = book.Book?.Strings is { } strings &&
			strings.TryGetString("GUI_SCREEN_WORLD_MAP_CANNOT_FAST_TRAVEL", out string said) && said.Length > 0
				? said
				: Refii.Text.Engine_OwnWords.Say("REFII_WORLDMAP_CANNOT_TRAVEL");
		_worldCardItem = region;
		_worldCardProps = owned;
		_worldCardStatement = statement;
		_worldCardVisited = visited;
		_worldCardHere = here;
		_worldCardCulture = culture;
		_worldCardName = name;
		_worldCardText = string.Join(
			"\n", Engine_UiWorldMapCard.Lines(
				name, statement, visited, here, reason, Refii.Text.Engine_OwnWords.Say, owned));
		return _worldCardText;
	}
}
