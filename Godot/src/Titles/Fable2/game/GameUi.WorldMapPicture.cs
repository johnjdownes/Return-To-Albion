using System;
using System.Collections.Generic;
using Godot;
using Refii.Game;
using Refii.Ui;

namespace Refii.Titles.Fable2;

/// <summary>
/// The picture world map's drive (<see cref="Engine_UiWorldMapPicture"/>): the frame of the full-screen map
/// that the `WorldMap` row opens (and the screen's opening, with `world_map_picture_first`), and of the preview
/// the closed row's page shows. It binds the guest's region rows to the drawn places, lists every place down the
/// left as the pause menu's own list widget (<see cref="Engine_FrontEndMenuView"/>, see `GameUi.WorldMapList`; the ones
/// on the map by name, then the ones listed only), takes the pad, the mouse and the buttons itself
/// while the map is open (the list under the backdrop acts on none of them), moves the list's highlight onto the
/// selected place's row (the lever a list click uses, <see cref="Engine_FrontEndMenuView.PointAt"/>, opening the
/// Regions folder first, so the guest fills that region's own page for the info panel), takes A on a visited
/// place as that row's own A (the guest's stop chooser, drawn as a drop-down of indented stop rows under the region;
/// travel stays its code), and words the
/// panel from the statement the guest made.
///
/// THE ITEMS. Every place is one item: the data's regions (on the map, or listed only for the downloadable
/// content's), and any guest region row no region claimed (a region the data does not know, or an alias miss),
/// listed after the places on the map with the fallback seal's name, so every stop the guest offers can be
/// reached from the screen. Items that are listed only have no medallion.
/// </summary>
public partial class GameUi
{
	/// <summary>One place the screen shows: a region of the data, or a guest row the data has no region for.</summary>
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

	/// <summary>
	/// How far in front of the book the full-screen map stands: above the mirrored slabs (they stack 1000 apart)
	/// and the book's list, below the host panels (<see cref="Engine_UiSurface{TView}.PanelDepth"/>), so the MenuBox
	/// and any host panel a mod raises stay on top of the map.
	/// </summary>
	private const float WorldMapDepth = Engine_UiSurface<Engine_UiMenuBox>.PanelDepth - 50f;

	private Engine_UiWorldMapPictureView? _worldMapView;

	private Engine_UiWorldMapPicture.Binding? _worldBinding;

	private Engine_UiExpandableMenu.Item? _worldBindingFolder;

	private Engine_UiExpandableMenu.Item? _worldBindingFirst;

	private int _worldBindingCount = -1;

	private Engine_UiWorldMapPicture.MapData? _worldBindingData;

	private string _worldBindingSaid = string.Empty;

	private readonly List<WorldItem> _worldItems = new();

	/// <summary>Each item's visited state as of the last build of the list (by item index); a difference rebuilds the list and the layout.</summary>
	private readonly List<bool> _worldVisited = new();

	/// <summary>This frame's visited states, filled in place and compared against <see cref="_worldVisited"/> (no per-frame allocation).</summary>
	private readonly List<bool> _worldVisitedNow = new();

	/// <summary>
	/// Whether a place has been visited: its guest row is enabled. The one rule for the card, the accept, the pins and the
	/// list; a place not yet visited is not offered at all and appears after the player's first visit.
	/// </summary>
	/// <param name="item">The place.</param>
	/// <returns>True when its guest row is enabled.</returns>
	private static bool IsVisited(WorldItem item) => item.Row is { Ghosted: false };

	/// <summary>
	/// Brings the visited signature up to date; when a place became visited (or the items changed) the list is rebuilt
	/// (its roots are only the visited places) and the layout, which runs every frame, follows.
	/// </summary>
	private void RefreshWorldVisited()
	{
		_worldVisitedNow.Clear();
		for (int i = 0; i < _worldItems.Count; ++i)
		{
			_worldVisitedNow.Add(IsVisited(_worldItems[i]));
		}

		if (Engine_UiWorldMapPicture.VisitedChanged(_worldVisited, _worldVisitedNow))
		{
			_worldListDirty = true;
		}
	}

	/// <summary>The `WorldMap` row the map goes back to on B, found with the folder.</summary>
	private Engine_UiExpandableMenu.Item? _worldMapRow;

	// The on-map items, by pin: where each stands on the canvas and in design units, whether the pad reaches it,
	// the radius it is hit within and which item it is. Listed-only items have no pin.
	private readonly List<Vector2> _worldPlaced = new();

	private readonly List<Vector2> _worldDesign = new();

	private readonly List<bool> _worldReachable = new();

	private readonly List<float> _worldRadii = new();

	private readonly List<int> _worldPinItem = new();

	private readonly List<Engine_UiWorldMapPictureView.Pin> _worldPins = new();

	// The list's order: the places on the map by name, then the listed-only ones by name (display position -> item).
	private readonly List<int> _worldOrder = new();

	private readonly List<string> _worldNames = new();

	private readonly List<bool> _worldDockFlags = new();

	private readonly List<string> _worldOrderNames = new();

	private string _worldOrderCulture = string.Empty;

	private int _worldOrderItems = -1;

	private Engine_UiWorldMapPicture.Stepper _worldStepper;

	/// <summary>The selected item (an index into <see cref="_worldItems"/>), or -1.</summary>
	private int _worldSelected = -1;

	/// <summary>The drive opened the Regions folder with <see cref="Engine_UiScreenMenu.Unfold"/>, so it shuts it on B.</summary>
	private bool _worldUnfolded;

	/// <summary>The item the guest's highlight is still to be put on (-1 for none): asked again each frame until it lands.</summary>
	private int _worldWant = -1;

	/// <summary>An A waiting for the guest's highlight to land on its row, and when it was pressed.</summary>
	private Engine_UiExpandableMenu.Item? _worldAcceptRow;

	private ulong _worldAcceptAt;

	internal const ulong WorldAcceptWaitMs = 1500;

	/// <summary>The row B goes back to, until the highlight is on it (a move is refused while the list slides).</summary>
	private Engine_UiExpandableMenu.Item? _worldReturnRow;

	private ulong _worldReturnAt;

	/// <summary>The map was driven this frame, so the list under it must act on none of the frame's input (set by the minimap drive, read by the list's).</summary>
	private bool _worldFullFrame;

	/// <summary>Whether the view is up (a managed copy of its visibility, so the per-frame checks off this screen read no engine property).</summary>
	private bool _worldViewShown;

	/// <summary>The process frame the map was opened on: its input is skipped that frame (the A that opened it must not also act in it).</summary>
	private ulong _worldOpenedFrame = ulong.MaxValue;

	/// <summary>The game's language as a culture, for the list's order; cached by the language's name.</summary>
	private System.Globalization.CultureInfo _worldCulture = System.Globalization.CultureInfo.InvariantCulture;

	private string _worldCultureName = string.Empty;

	private Engine_UiWorldMapPicture.FullLayout _worldLayout;

	private bool _worldLayoutSet;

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

	/// <summary>The card split into the panel's title (its first line) and body, rebuilt when the card's text is.</summary>
	private string? _worldCardSplitFrom;

	private string _worldCardTitle = string.Empty;

	private string _worldCardBody = string.Empty;

	/// <summary>The prompt line's words, rebuilt when what they depend on changes.</summary>
	private string _worldPrompt = string.Empty;

	private int _worldPromptKey = -1;

	private string _worldPromptCulture = string.Empty;

	/// <summary>The right-hand page's rectangle in canvas units, measured once the page is at rest (the preview's).</summary>
	private Rect2 _worldPage;

	private ulong _worldPageFor;

	private bool _worldPageSet;

	/// <summary>The page was measured (false when neither the spread nor the minimap image could be read).</summary>
	private bool _worldPageOk;

	private double _worldPageWait;

	private const string WorldPromptGap = "     ";

	/// <summary>
	/// Whether the open map owns the pad's up/down push this frame (so the list under it does not also step), also on the
	/// frame its B closed the map.
	/// </summary>
	private bool WorldMapPictureOwnsDirection(uint screenId) =>
		screenId == WorldMapScreenId && (Engine_UiWorldMapPicture.Open || _worldFullFrame);

	/// <summary>The map's view, made and stood on the menu layer at the map's depth; false with no presentation to stand it in.</summary>
	private bool EnsureWorldMapView()
	{
		if (_presentation is null)
		{
			return false;
		}

		if (_worldMapView is null || !GodotObject.IsInstanceValid(_worldMapView))
		{
			_worldMapView = new Engine_UiWorldMapPictureView { Name = "WorldMapPicture" };
		}

		Node3D layer = _presentation.MenuLayer;
		if (_worldMapView.GetParent() != layer)
		{
			_worldMapView.GetParent()?.RemoveChild(_worldMapView);
			layer.AddChild(_worldMapView);
		}

		_worldMapView.Position = new Vector3(0f, 0f, WorldMapDepth);
		return true;
	}

	private bool WorldMapViewValid => _worldMapView is not null && GodotObject.IsInstanceValid(_worldMapView);

	/// <summary>Takes the view down (it is fed again from nothing next time).</summary>
	private void TakeDownWorldView()
	{
		_worldViewShown = false;
		HideWorldList();
		if (WorldMapViewValid)
		{
			_worldMapView!.TakeDown();
		}
	}

	/// <summary>Hides the view with its state kept: the next frame that feeds it shows it again.</summary>
	private void HideWorldView()
	{
		if (!_worldViewShown)
		{
			return;
		}

		_worldViewShown = false;
		HideWorldList();
		if (WorldMapViewValid)
		{
			_worldMapView!.Visible = false;
		}
	}

	/// <summary>
	/// A host or mod screen took the frame over the open map: the view stands down (its state kept, the next list
	/// frame shows it again).
	/// </summary>
	private void HideWorldMapUnderHostScreen() => HideWorldView();

	// ---------------------------------------------------------------------------------------
	// OPENING AND CLOSING
	// ---------------------------------------------------------------------------------------

	/// <summary>
	/// Opens the full-screen map: selects where the hero stands, else the first visited place on the map, else the
	/// first visited place (none when nothing is visited), and aims the guest's highlight at it.
	/// </summary>
	/// <param name="asOpening">The screen's own opening (nothing came before it), so B goes back to the pause menu rather than to the `Map` row.</param>
	private void OpenWorldMapFull(bool asOpening)
	{
		if (Engine_UiWorldMapPicture.Data is not { } data)
		{
			return;
		}

		Engine_UiWorldMapPicture.OpenMap();
		_worldOpenedAsOpening = asOpening;
		ClearWorldLeave();
		_worldOpenedFrame = Godot.Engine.GetProcessFrames();
		_worldSelected = -1;
		_worldWant = -1;
		_worldDrop = -1;
		_worldDropPending = -1;
		_worldClickItem = -1;
		_worldClickAt = 0;
		_worldAcceptRow = null;
		_worldReturnRow = null;
		_worldStepper = default;
		if (_screenMenu?.Script.Highlighted is { } highlighted)
		{
			BindWorldMapRows(data, highlighted);
			BuildWorldOrder();
			RefreshWorldVisited();
			ChooseWorldEntry(data);
		}

		GD.Print("[worldmap-picture] the full-screen map is open");
	}

	/// <summary>Where the map opens: the hero's place if visited, else the first visited place on the map, else the first visited place in the list; with none visited, nothing is selected.</summary>
	private void ChooseWorldEntry(Engine_UiWorldMapPicture.MapData data)
	{
		if (_worldItems.Count == 0)
		{
			return;
		}

		string? here = WorldMapHereId(data);
		int visited = -1;
		for (int i = 0; i < _worldItems.Count; ++i)
		{
			WorldItem item = _worldItems[i];
			if (!IsVisited(item))
			{
				continue;
			}

			if (here is not null && item.Id == here)
			{
				SelectWorldItem(i);
				return;
			}

			if (visited < 0 && !item.Dock)
			{
				visited = i;
			}
		}

		if (visited < 0)
		{
			visited = Engine_UiWorldMapPicture.FirstVisited(_worldOrder, _worldVisited);
		}

		if (visited < 0)
		{
			// Nothing visited yet: nothing to offer, nothing selected.
			_worldSelected = -1;
			_worldWant = -1;
			return;
		}

		SelectWorldItem(visited);
	}

	/// <summary>
	/// Shuts the full-screen map and takes its view down. With <paramref name="backToMapRow"/> (B) the list is put
	/// back as it was: a Regions folder the map opened is shut, and the highlight goes to the `Map` row.
	/// </summary>
	private void CloseWorldMapFull(bool backToMapRow)
	{
		if (!backToMapRow)
		{
			// The screen is left or the map dropped: no leave may outlive it.
			_worldOpenedAsOpening = false;
			ClearWorldLeave();
		}

		bool wasOpen = Engine_UiWorldMapPicture.Open;
		HideWorldList();
		CloseWorldDrop();
		_worldClickItem = -1;
		_worldClickAt = 0;
		if (!wasOpen && !_worldViewShown)
		{
			return;
		}

		Engine_UiWorldMapPicture.CloseMap();
		if (_worldViewShown)
		{
			TakeDownWorldView();
		}

		ForgetWorldMapPointer();
		if (backToMapRow && wasOpen && _screenMenu is { } menu && _screenMenuView is not null)
		{
			if (_worldUnfolded && Engine_UiWorldMapPage.RegionOf(menu.Script.Highlighted) >= 0)
			{
				menu.Collapse();
			}

			if (_worldMapRow is { } mapRow && !_screenMenuView.PointAt(mapRow))
			{
				_worldReturnRow = mapRow;
				_worldReturnAt = Time.GetTicksMsec();
			}
		}

		_worldUnfolded = false;
	}

	/// <summary>The map was opened as the screen's opening, so B goes back to the pause menu it came from.</summary>
	private bool _worldOpenedAsOpening;

	/// <summary>B closed a map that was the opening: the screen is to be left to the pause menu through the list's own B once the list is back at its root.</summary>
	private bool _worldLeavePending;

	private ulong _worldLeaveFrame;

	private ulong _worldLeaveAt;

	private void ClearWorldLeave() => _worldLeavePending = false;

	/// <summary>
	/// B on the open map. Shuts it as ever (the Regions folder it unfolded, the highlight back on the `Map` row);
	/// when the map was the screen's opening it also asks for the leave to the pause menu, fired by
	/// <see cref="TakeWorldMapLeave"/> on a later frame.
	/// </summary>
	private void CloseWorldMapFullByBack()
	{
		bool opening = _worldOpenedAsOpening;
		CloseWorldMapFull(true);
		if (opening)
		{
			_worldLeavePending = true;
			_worldLeaveFrame = Godot.Engine.GetProcessFrames();
			_worldLeaveAt = Time.GetTicksMsec();
		}
	}

	/// <summary>
	/// Whether the leave B asked for is to fire now: the map is shut, a later frame than the close (the collapse and
	/// the fold depth, stated at the top of each list frame, are then in), and the `Map` row is highlighted with the
	/// stated fold at the root. Never on a timeout: a B forwarded below the root would collapse whatever folder the
	/// player has opened since (see <see cref="WorldLeaveExpired"/>).
	/// </summary>
	internal static bool WorldLeaveDue(bool pending, bool mapOpen, ulong frame, ulong closedFrame, bool atRoot) =>
		pending && !mapOpen && frame > closedFrame && atRoot;

	/// <summary>Whether a pending leave that never found the list at its root is dropped: the player is left on the list, as before this existed.</summary>
	internal static bool WorldLeaveExpired(ulong msSinceClose) => msSinceClose > WorldAcceptWaitMs;

	/// <summary>True once when the pending leave is due, for the list's B path to act as a B at the root. It never fires on another screen.</summary>
	private bool TakeWorldMapLeave(uint screenId)
	{
		if (!_worldLeavePending)
		{
			return false;
		}

		if (screenId != WorldMapScreenId)
		{
			ClearWorldLeave();
			return false;
		}

		bool atRoot = _worldMapRow is { } mapRow && ReferenceEquals(_screenMenu?.Script.Highlighted, mapRow) &&
			_statedFold.Screen == WorldMapScreenId && _statedFold.Depth == 0;
		if (!WorldLeaveDue(true, Engine_UiWorldMapPicture.Open, Godot.Engine.GetProcessFrames(), _worldLeaveFrame, atRoot))
		{
			if (WorldLeaveExpired(Time.GetTicksMsec() - _worldLeaveAt))
			{
				ClearWorldLeave();
			}

			return false;
		}

		ClearWorldLeave();
		return true;
	}

	/// <summary>Forgets the selection's pending asks: the screen is left, so a reopened one starts afresh.</summary>
	private void ForgetWorldMapPointer()
	{
		_worldWant = -1;
		_worldAcceptRow = null;
	}

	/// <summary>Keeps trying to put the highlight on the `Map` row B returned to, until it is there (or it has waited long enough).</summary>
	private void DriveWorldMapReturn()
	{
		if (_worldReturnRow is not { } row)
		{
			return;
		}

		if (ReferenceEquals(_screenMenu?.Script.Highlighted, row) || Time.GetTicksMsec() - _worldReturnAt > WorldAcceptWaitMs ||
			(_screenMenuView?.PointAt(row) ?? true))
		{
			_worldReturnRow = null;
		}
	}

	// ---------------------------------------------------------------------------------------
	// THE PREVIEW
	// ---------------------------------------------------------------------------------------

	/// <summary>
	/// The preview's frame, run while the closed map's own row is highlighted: the art on the right-hand page with
	/// its prompt under it; a click on the page opens the map. False when it could not stand (no data, no page yet).
	/// </summary>
	private bool DriveWorldMapPreview(Engine_UiOwnedBook book, double delta)
	{
		if (Engine_UiWorldMapPicture.Data is not { } data)
		{
			return false;
		}

		if (book.NodeFor(Engine_UiMinimapPage.Contents) is not { } contents || _screenMenuView is null ||
			!EnsureWorldMapView())
		{
			TakeDownWorldView();
			return false;
		}

		if (!WorldMapPage(book, contents, delta, out Rect2 page))
		{
			// The page is still sliding in: it is measured when it rests.
			TakeDownWorldView();
			return true;
		}

		if (!_worldPageOk)
		{
			// Neither the book's spread nor its minimap image could be measured: no preview stands.
			TakeDownWorldView();
			return false;
		}

		float scale = Engine_UiPointer.VisibleCanvas is { } canvas ? canvas.Size.Y / Engine_UiWorldMapPicture.DesignHeight : 1f;
		(Rect2 map, Rect2 prompt) = Engine_UiWorldMapPicture.Preview(page, data.Size, 34f * scale);
		_worldMapView!.FeedPreview(map, prompt, Refii.Text.Engine_OwnWords.Say("REFII_WORLDMAP_OPEN"), _presentation?.Theme);
		_worldViewShown = true;
		if (Engine_UiPointer.LeftPressed && Engine_UiPointer.Canvas is { } at && page.HasPoint(at))
		{
			Engine_UiPointer.TakeLeft();
			OpenWorldMapFull(false);
		}

		return true;
	}

	/// <summary>
	/// The right-hand page's own rectangle in canvas units (y up): the half of the book's spread that lies right of
	/// its spine, measured from the book's drawn art once, when the page's contents rest at their authored place (they
	/// slide in, and a rectangle measured mid-slide would be shifted by the slide); where the book's bounds cannot be
	/// read it is the minimap image's frame, and where neither can <see cref="_worldPageOk"/> is false. False while the
	/// page is still sliding in.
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

		Rect2? measured = MeasureWorldMapPage(book);
		_worldPage = measured ?? default;
		_worldPageOk = measured is not null;
		_worldPageSet = true;
		GD.Print(_worldPageOk
			? $"[worldmap-picture] the page stands at {_worldPage} in canvas units"
			: "[worldmap-picture] the page could not be measured — no preview stands");
		page = _worldPage;
		return true;
	}

	/// <summary>
	/// Measures the right-hand page in canvas units: the half of the book's drawn spread right of its spine, else the
	/// minimap image's frame; null when neither can be read. The view is taken down while the book is measured, so its
	/// own art does not stretch the bounds.
	/// </summary>
	private Rect2? MeasureWorldMapPage(Engine_UiOwnedBook book)
	{
		bool shown = _worldViewShown && WorldMapViewValid;
		if (shown)
		{
			_worldMapView!.TakeDown();
		}

		Rect2? spread = (book.NodeFor("Foreground.Book") ?? book.Find("Book")) is { } paper
			? Engine_UiPointer.CanvasBounds(paper)
			: null;
		if (shown)
		{
			_worldMapView!.Visible = true;
		}

		if (spread is { } bounds && (book.NodeFor("Foreground.Book.Pages") ?? book.Find("Pages")) is { } pages)
		{
			// The spine: where the pages' own layout has x = 0, found from two points of the line.
			float at0 = Engine_UiSeats.PointToLayout(pages, Vector2.Zero).X;
			float slope = Engine_UiSeats.PointToLayout(pages, Vector2.Right).X - at0;
			float spine = Mathf.Abs(slope) > 0.0001f ? -at0 / slope : bounds.GetCenter().X;
			var right = new Rect2(spine, bounds.Position.Y, bounds.End.X - spine, bounds.Size.Y);
			if (right.Size.X >= 100f && right.Size.Y >= 100f)
			{
				return right;
			}
		}

		return WorldMapSlot(book);
	}

	/// <summary>The minimap image's frame in canvas units, as a page: the fallback when the book's own bounds cannot be read; null when the image cannot be measured either.</summary>
	private static Rect2? WorldMapSlot(Engine_UiOwnedBook book)
	{
		string path = "Foreground.Book.Pages." + Engine_UiMinimapPage.MapImage;
		if (book.NodeFor(path) is MeshInstance3D { Mesh: not null } image)
		{
			Aabb box = image.GlobalTransform * image.GetAabb();
			if (box.Size.X > 1f)
			{
				return new Rect2(box.Position.X, box.Position.Y, box.Size.X, box.Size.Y);
			}
		}

		return null;
	}

	// ---------------------------------------------------------------------------------------
	// THE ROWS
	// ---------------------------------------------------------------------------------------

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

	/// <summary>The host-only `Map` row among a root's entries (found by name, so a mod that reorders the list keeps it), or null.</summary>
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
		_worldListDirty = true;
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

	// ---------------------------------------------------------------------------------------
	// THE OPEN MAP
	// ---------------------------------------------------------------------------------------

	/// <summary>
	/// The open map's frame, run from the minimap drive every list frame while the map is open: binds the rows,
	/// takes the pad, the mouse and the buttons, keeps the guest's highlight on the selected place, and hands the
	/// frame to the view. The list under the backdrop acts on none of this frame's input (the screen's drive returns
	/// once this has run).
	/// </summary>
	private void DriveWorldMapFull(Engine_UiOwnedBook book, double delta)
	{
		_worldFullFrame = true;

		// The frame the map opened on: its input is the opening's own (the A that opened it must not also act in it).
		bool justOpened = _worldOpenedFrame == Godot.Engine.GetProcessFrames();

		// B shuts the map even on a frame the rest of the drive cannot run.
		if (!justOpened && Fable2Input.MenuBackPressed)
		{
			CloseWorldMapFullByBack();
			return;
		}

		if (Engine_UiWorldMapPicture.Data is not { } data)
		{
			// No data, no map: the plain lists stand, as they did before the picture existed.
			CloseWorldMapFull(false);
			return;
		}

		if (!EnsureWorldMapView() || Engine_UiPointer.VisibleCanvas is not { } canvas ||
			_screenMenu?.Script.Highlighted is not { } highlighted)
		{
			TakeDownWorldView();
			return;
		}

		// The box the last frame's A opened has closed (this drive runs only while no box is up): it is no longer ours to draw,
		// and the stops that dropped down under its region go (travelled, or the guest cancelled).
		if (_worldBoxSeen)
		{
			_worldBoxSeen = false;
			_worldChooserArmed = false;
		}

		CloseWorldDrop();

		BindWorldMapRows(data, highlighted);
		Engine_UiTheme? theme = _presentation?.Theme;
		Engine_UiWorldMapCard.Remember(highlighted);
		BuildWorldOrder();
		RefreshWorldVisited();
		if (_worldSelected < 0 || _worldSelected >= _worldItems.Count || !IsVisited(_worldItems[_worldSelected]))
		{
			ChooseWorldEntry(data);
		}

		if (!SyncWorldList())
		{
			TakeDownWorldView();
			return;
		}

		TakePendingWorldClick();

		string? hereId = WorldMapHereId(data);
		Dictionary<string, Engine_UiWorldMapCard.PropertyTotals> props = WorldMapProperties(data);
		int shownFor = _worldSelected;
		LayOutWorldMap(book, data, canvas, theme, hereId, props);

		// Input, against the layout just made.
		DriveWorldMapAim();
		if (!justOpened)
		{
			DriveWorldMapPad(delta);
			DriveWorldMapPointer();
			if (Fable2Input.MenuAcceptPressed)
			{
				AcceptWorldItem(_worldSelected);
			}
		}

		DriveWorldMapAccept();
		AimWorldList();
		if (_worldSelected != shownFor)
		{
			LayOutWorldMap(book, data, canvas, theme, hereId, props);
		}

		FeedWorldMap(data, hereId, props, (float)delta, theme);
		_worldViewShown = true;
	}

	/// <summary>The display order of the items: rebuilt when the items, the culture or a name change.</summary>
	private void BuildWorldOrder()
	{
		string culture = Refii.Text.Engine_GameCulture.Current;
		bool changed = _worldOrderItems != _worldItems.Count || _worldOrderCulture != culture ||
			_worldOrderNames.Count != _worldItems.Count;
		for (int i = 0; !changed && i < _worldItems.Count; ++i)
		{
			changed = !ReferenceEquals(_worldOrderNames[i], _worldItems[i].Name);
		}

		if (!changed)
		{
			return;
		}

		_worldListDirty = true;
		_worldOrderItems = _worldItems.Count;
		_worldOrderCulture = culture;
		_worldNames.Clear();
		_worldDockFlags.Clear();
		_worldOrderNames.Clear();
		foreach (WorldItem item in _worldItems)
		{
			string name = item.Name;
			_worldNames.Add(name);
			_worldOrderNames.Add(name);
			_worldDockFlags.Add(item.Dock);
		}

		Engine_UiWorldMapPicture.ListOrder(_worldNames, _worldDockFlags, WorldCulture(), _worldOrder);
	}

	/// <summary>The game's language as a culture (the invariant one when the game's name is not a culture), cached by its name.</summary>
	private System.Globalization.CultureInfo WorldCulture()
	{
		string name = Refii.Text.Engine_GameCulture.Current;
		if (name != _worldCultureName)
		{
			_worldCultureName = name;
			try
			{
				_worldCulture = System.Globalization.CultureInfo.GetCultureInfo(name);
			}
			catch (System.Globalization.CultureNotFoundException)
			{
				_worldCulture = System.Globalization.CultureInfo.InvariantCulture;
			}
		}

		return _worldCulture;
	}

	/// <summary>The pin (the on-map item's place in the pin lists) of an item, or -1 for one that is listed only.</summary>
	private int PinOf(int item)
	{
		for (int i = 0; i < _worldPinItem.Count; ++i)
		{
			if (_worldPinItem[i] == item)
			{
				return i;
			}
		}

		return -1;
	}

	/// <summary>
	/// The layout for the selected place's panel text, and every on-map item's place on the canvas. Run before the
	/// input (so hit tests use it) and again if the selection moved (so the panel is as tall as its new text).
	/// </summary>
	private void LayOutWorldMap(
		Engine_UiOwnedBook book, Engine_UiWorldMapPicture.MapData data, Rect2 canvas, Engine_UiTheme? theme,
		string? hereId, Dictionary<string, Engine_UiWorldMapCard.PropertyTotals> props)
	{
		if (_worldSelected >= 0 && _worldSelected < _worldItems.Count)
		{
			SplitWorldCard(WorldMapCardText(data, _worldSelected, hereId, book, props));
		}
		else
		{
			_worldCardTitle = string.Empty;
			_worldCardBody = string.Empty;
		}

		Engine_UiWorldMapPictureView view = _worldMapView!;
		_worldLayout = Engine_UiWorldMapPicture.Full(
			canvas, data.Size, view.PanelHeight(_worldCardTitle, _worldCardBody, theme), WorldListColumnWidth());
		_worldLayoutSet = true;
		view.Measure(_worldLayout, theme);
		PlaceWorldList(_worldLayout);

		_worldPlaced.Clear();
		_worldDesign.Clear();
		_worldReachable.Clear();
		_worldRadii.Clear();
		_worldPinItem.Clear();
		float mapRadius = data.Medallion * 0.5f * (_worldLayout.Map.Size.X / data.Size.X);
		for (int i = 0; i < _worldItems.Count; ++i)
		{
			WorldItem item = _worldItems[i];
			if (item.Dock || !IsVisited(item))
			{
				continue;
			}

			_worldRadii.Add(view.DrawnRadius(_worldPlaced.Count, mapRadius));
			_worldPlaced.Add(Engine_UiWorldMapPicture.Place(_worldLayout.Map, data.Size, item.Design));
			_worldDesign.Add(item.Design);
			_worldReachable.Add(true);
			_worldPinItem.Add(i);
		}
	}

	/// <summary>The card split into its first line (the panel's title) and the rest, rebuilt only when the card's text is.</summary>
	private void SplitWorldCard(string text)
	{
		if (ReferenceEquals(text, _worldCardSplitFrom))
		{
			return;
		}

		_worldCardSplitFrom = text;
		int line = text.IndexOf('\n');
		_worldCardTitle = line < 0 ? text : text[..line];
		_worldCardBody = line < 0 ? string.Empty : text[(line + 1)..];
	}

	/// <summary>Makes an item the selected place and wants the guest's highlight on its row (a place not yet visited has none, and leaves it where it is).</summary>
	private void SelectWorldItem(int item)
	{
		if (item < 0 || item >= _worldItems.Count || !IsVisited(_worldItems[item]))
		{
			return;
		}

		if (item != _worldSelected)
		{
			_worldSelected = item;
			_worldAcceptRow = null;
		}

		_worldWant = _worldItems[item].Row is not null ? item : -1;
	}

	/// <summary>
	/// Keeps the guest's highlight going to the wanted place's row until it lands: the Regions folder is opened without
	/// a press if it is shut (and remembered, so B shuts it), and a move refused mid-slide is asked again.
	/// </summary>
	private void DriveWorldMapAim()
	{
		if (_worldWant < 0 || _worldWant >= _worldItems.Count || _worldItems[_worldWant].Row is not { } row ||
			_screenMenu is null || _screenMenuView is null)
		{
			_worldWant = -1;
			return;
		}

		if (ReferenceEquals(_screenMenu.Script.Highlighted, row))
		{
			_worldWant = -1;
			return;
		}

		if (row.Parent is { IsOpen: false } folder && _screenMenu.Unfold(folder))
		{
			_worldUnfolded = true;
		}

		_screenMenuView.PointAt(row);
	}

	/// <summary>An A on a visited place: the row's own A once the guest's highlight is on it; on a place with no row, or a ghosted one, nothing.</summary>
	private void AcceptWorldItem(int item)
	{
		if (item < 0 || item >= _worldItems.Count || !IsVisited(_worldItems[item]) || _worldItems[item].Row is not { } row)
		{
			return;
		}

		SelectWorldItem(item);
		if (ReferenceEquals(_screenMenu?.Script.Highlighted, row))
		{
			CommitWorldRow();
		}
		else
		{
			_worldAcceptRow = row;
			_worldAcceptAt = Time.GetTicksMsec();
		}
	}

	/// <summary>Commits a waiting A on the first frame the highlight has landed on its row; drops it after a while.</summary>
	private void DriveWorldMapAccept()
	{
		if (_worldAcceptRow is not { } row)
		{
			return;
		}

		if (ReferenceEquals(_screenMenu?.Script.Highlighted, row))
		{
			_worldAcceptRow = null;
			CommitWorldRow();
		}
		else if (Time.GetTicksMsec() - _worldAcceptAt > WorldAcceptWaitMs)
		{
			_worldAcceptRow = null;
		}
	}

	/// <summary>The highlighted region row's own A, with the stop chooser armed to drop its stops down under the region.</summary>
	private void CommitWorldRow()
	{
		ArmWorldChooser();
		CommitHighlightedScreenRow(WorldMapScreenId);
	}

	/// <summary>
	/// The pad: up and down walk the list through the widget's own navigation and repeat clock (no wrap; the
	/// highlighted place becomes the selection), left and right jump to the nearest place on the map that way (from a
	/// place that is not on the map, to where the hero stands, else the first on the map) on this drive's stepper.
	/// </summary>
	private void DriveWorldMapPad(double delta)
	{
		int x = Fable2Input.MenuHorizontal;
		int y = Fable2Input.MenuDirection;
		if (_worldListView is { } list && GodotObject.IsInstanceValid(list) && list.Navigate(y, delta))
		{
			SelectFromWorldList();
		}

		if (!_worldStepper.Step(y != 0 ? 0 : x, 0, (float)delta))
		{
			return;
		}

		int pin = PinOf(_worldSelected);
		if (pin < 0)
		{
			SelectWorldItem(EntryMapItem());
			return;
		}

		int target = Engine_UiWorldMapPicture.Nearest(_worldDesign, _worldReachable, pin, new Vector2(x, 0f));
		if (target >= 0)
		{
			SelectWorldItem(_worldPinItem[target]);
		}
	}

	/// <summary>The place on the map a sideways push from a listed-only place lands on: where the hero stands, else the first on the map.</summary>
	private int EntryMapItem()
	{
		int first = -1;
		for (int i = 0; i < _worldItems.Count; ++i)
		{
			if (_worldItems[i].Dock || !IsVisited(_worldItems[i]))
			{
				continue;
			}

			if (_worldHereId is not null && _worldItems[i].Id == _worldHereId)
			{
				return i;
			}

			if (first < 0)
			{
				first = i;
			}
		}

		return first;
	}

	/// <summary>
	/// The mouse. The list is the pause widget, so its own pointer rules apply (<see cref="PointerList"/>: the wheel is
	/// a pad step, the scroll bar walks the highlight, a click on a row highlights it and is due as A once the carousel
	/// has settled): a click due on a place selects it and accepts it. On a frame the pointer moved, the medallion
	/// under it becomes the selection; a click on a medallion selects and accepts it. A click elsewhere does nothing
	/// (and nothing under the backdrop gets it).
	/// </summary>
	private void DriveWorldMapPointer()
	{
		if (!_worldLayoutSet || _worldListView is not { } list || !GodotObject.IsInstanceValid(list))
		{
			return;
		}

		if (PointerList(list) && list.Menu?.Highlighted is { } row && WorldItemOfRoot(row) is var picked and >= 0)
		{
			SelectWorldItem(picked);
			AcceptWorldItem(picked);
			return;
		}

		if (Engine_UiPointer.Canvas is not { } at)
		{
			return;
		}

		bool click = Engine_UiPointer.LeftPressed;
		if (!Engine_UiPointer.Moved && !click)
		{
			return;
		}

		int hit = -1;
		if (Engine_UiWorldMapPicture.MarkerAt(_worldPlaced, _worldRadii, at) is var pin and >= 0)
		{
			hit = _worldPinItem[pin];
		}

		if (hit >= 0)
		{
			SelectWorldItem(hit);
		}

		if (click)
		{
			Engine_UiPointer.TakeLeft();
			if (hit >= 0)
			{
				AcceptWorldItem(hit);
			}
		}
	}

	/// <summary>States the frame to the view: the medallions, the list in display order, the panel and the prompt.</summary>
	private void FeedWorldMap(
		Engine_UiWorldMapPicture.MapData data, string? hereId,
		Dictionary<string, Engine_UiWorldMapCard.PropertyTotals> props, float delta, Engine_UiTheme? theme)
	{
		Engine_UiWorldMapPictureView view = _worldMapView!;
		float mapRadius = data.Medallion * 0.5f * (_worldLayout.Map.Size.X / data.Size.X);
		_worldPins.Clear();
		for (int k = 0; k < _worldPinItem.Count; ++k)
		{
			int i = _worldPinItem[k];
			WorldItem item = _worldItems[i];
			_worldPins.Add(new Engine_UiWorldMapPictureView.Pin(
				_worldPlaced[k], mapRadius, item.Icon, IsVisited(item),
				hereId is not null && item.Id == hereId, i == _worldSelected, BadgesOf(item, props)));
		}

		view.FeedFull(
			new Engine_UiWorldMapPictureView.FullStage(_worldLayout, delta), _worldPins, _worldCardTitle, _worldCardBody,
			WorldPromptText(false), theme);
	}

	/// <summary>
	/// The prompt line: Travel and Close when the selected place can be travelled to, Close alone otherwise; while the
	/// stops are up, Choose and Back. Joined once per change of what it depends on (never per frame).
	/// </summary>
	private string WorldPromptText(bool stops)
	{
		bool back = Engine_UiMenuChooser.Current?.Cancelable ?? true;
		bool travel = !stops && _worldSelected >= 0 && _worldSelected < _worldItems.Count &&
			IsVisited(_worldItems[_worldSelected]) && _worldItems[_worldSelected].Row is { } row &&
			Engine_UiWorldMapCard.Last(Engine_UiWorldMapPage.RegionOf(row)) is not { TravelShown: false };
		int key = stops ? (back ? 2 : 3) : travel ? 1 : 0;
		string culture = Refii.Text.Engine_GameCulture.Current;
		if (key == _worldPromptKey && culture == _worldPromptCulture)
		{
			return _worldPrompt;
		}

		_worldPromptKey = key;
		_worldPromptCulture = culture;
		_worldPrompt = key switch
		{
			2 => Refii.Text.Engine_OwnWords.Say("REFII_WORLDMAP_CHOOSE") + WorldPromptGap +
				Refii.Text.Engine_OwnWords.Say("REFII_WORLDMAP_BACK"),
			3 => Refii.Text.Engine_OwnWords.Say("REFII_WORLDMAP_CHOOSE"),
			1 => Refii.Text.Engine_OwnWords.Say("REFII_WORLDMAP_TRAVEL") + WorldPromptGap +
				Refii.Text.Engine_OwnWords.Say("REFII_WORLDMAP_CLOSE"),
			_ => Refii.Text.Engine_OwnWords.Say("REFII_WORLDMAP_CLOSE"),
		};
		return _worldPrompt;
	}

	// ---------------------------------------------------------------------------------------
	// THE STOP CHOOSER
	// ---------------------------------------------------------------------------------------

	private Func<Vector2, int>? _worldChooserRowAt;

	private Func<Vector2, int>? _worldChooserClickAt;

	private Func<bool>? _worldChooserCanDraw;

	/// <summary>The row's A was fired from the map, so the box that opens next is the stop chooser.</summary>
	private bool _worldChooserArmed;

	private ulong _worldChooserArmedAt;

	/// <summary>The armed box has been seen up; its closing clears the arming.</summary>
	private bool _worldBoxSeen;

	/// <summary>The reason the armed box was last left to the game's own art, so each distinct reason is logged once.</summary>
	private string _worldChooserWhy = string.Empty;

	/// <summary>How long an arming waits for its box to open.</summary>
	private const ulong WorldChooserArmedMs = 3000;

	private void ArmWorldChooser()
	{
		_worldChooserArmed = true;
		_worldChooserArmedAt = Time.GetTicksMsec();
		_worldChooserWhy = string.Empty;
	}

	/// <summary>
	/// Whether the MenuBox that is up is the stop chooser and the map can draw it this frame (the surface asks
	/// each frame): armed by the row's A from the map, over the world map, with the full map standing, its data loaded,
	/// the list to drop the stops down in and a theme to word it. Otherwise the box keeps its own art — so does any other box a mod raises over the map.
	/// An armed box that is left to the game says why, once per distinct reason.
	/// </summary>
	private bool WorldMapChooserCanDraw()
	{
		if (_worldChooserArmed && !_worldBoxSeen && Time.GetTicksMsec() - _worldChooserArmedAt > WorldChooserArmedMs)
		{
			_worldChooserArmed = false;
			NoteWorldChooserNotDrawn("the arming expired");
			return false;
		}

		if (!_worldChooserArmed)
		{
			return false;
		}

		string? why = _modal is not { ScreenId: WorldMapScreenId } ? "the modal is not screen 23"
			: Engine_UiWorldMapPicture.Data is null ? "no data"
			: _worldMapView is null || !GodotObject.IsInstanceValid(_worldMapView) ? "no view"
			: !_worldMapView.Visible || !Engine_UiWorldMapPicture.Open ? "the view is down"
			: !WorldListValid ? "no list"
			: _presentation?.Theme is null ? "no theme"
			: null;
		if (why is not null)
		{
			NoteWorldChooserNotDrawn(why);
			return false;
		}

		_worldBoxSeen = true;
		return true;
	}

	private void NoteWorldChooserNotDrawn(string why)
	{
		if (why != _worldChooserWhy)
		{
			_worldChooserWhy = why;
			GD.Print($"[worldmap-picture] the stop chooser is the game's own box: {why}");
		}
	}

	/// <summary>Wires the surface's question once.</summary>
	private void WireWorldChooser()
	{
		_surfaces.MenuBox.DrawsChooser ??= _worldChooserCanDraw ??= WorldMapChooserCanDraw;
		_surfaces.MenuBox.ChooserGone ??= _worldChooserGone ??= () => !WorldMapViewValid || !WorldListValid;
	}

	/// <summary>The surface's "the chooser's view or list no longer exists" question, made once.</summary>
	private Func<bool>? _worldChooserGone;

	/// <summary>
	/// A box that is not the stop chooser is up over the open map or the `Map` row's preview: the view stands down (its
	/// state kept, the next list frame shows it again), so a box we do not draw is never hidden under it. The preview
	/// counts too: it stands at the map's depth, above the mirrored slabs a box is drawn in.
	/// </summary>
	/// <param name="pause">The pause state this frame, for the linger rule.</param>
	/// <param name="allowLinger">True only on the list drive's path (no surface owns the frame): there a modal flag lingering
	/// after the chooser closed keeps the map up. On the owned-surface path a box is really up and the map must not cover it.</param>
	private void HideWorldMapUnderForeignModal(Engine_UiModel.PauseState? pause = null, bool allowLinger = false)
	{
		if (_worldViewShown && !_surfaces.MenuBox.ChooserUp && !(allowLinger && WorldChooserLingers(pause)))
		{
			HideWorldView();
		}
	}

	/// <summary>
	/// The longest a lingering modal keeps the map up after the stop chooser's box has closed. A time, not a frame count:
	/// the player may run uncapped, where 30 frames can be 0.15 s, yet a slow run (about 13 fps with the guest at about
	/// 6.5 ticks a second) needs a few guest ticks, which can pass 600 ms. The linger ends anyway the moment the modal
	/// drops, a box opens or the screen changes, so a long bound costs nothing in the normal case; the logged real
	/// length of the linger tunes it.
	/// </summary>
	internal const ulong WorldChooserLingerMs = 1500;

	/// <summary>The tick (ms) the stop chooser was last up over the map, or 0 when never; it stands in for "the last box to close was the chooser".</summary>
	private ulong _worldChooserSeenMs;

	/// <summary>Whether a linger is holding the map up now (for its one log line and its one-time collapse).</summary>
	private bool _worldLingering;

	/// <summary>
	/// Whether the map stays up over a pause state that still says a modal is up after the stop chooser's box has closed.
	/// On Back the box is gone but the guest's pause state keeps its modal flag for some frames; taking the map down then
	/// flashes the game's own list under it and replays the list's slide. It holds only while the modal stays up with no
	/// box open on the same screen, within a short time limit (so it can never stick); a box opening (of any kind), a screen
	/// change or the modal dropping ends it. Used only on the list drive's path, where no surface owns the frame.
	/// </summary>
	/// <param name="modalUp">Whether the pause state still says a modal is up.</param>
	/// <param name="boxOpen">Whether any menu box is open now.</param>
	/// <param name="sameScreen">Whether the pause state is still on the map's screen.</param>
	/// <param name="msSinceClose">Milliseconds since the chooser was last up; the stamp existing at all stands in for "the last box to close was the stop chooser".</param>
	/// <returns>True when the map view is kept up.</returns>
	internal static bool KeepMapUp(bool modalUp, bool boxOpen, bool sameScreen, ulong msSinceClose) =>
		modalUp && !boxOpen && sameScreen && msSinceClose <= WorldChooserLingerMs;

	/// <summary>The lingering-modal rule applied to this frame; on its first held frame the dropped stops are closed and the prompt reset, so their collapse does not play after the map is back.</summary>
	/// <param name="pause">The pause state this frame.</param>
	/// <returns>True when the map is to be kept up.</returns>
	private bool WorldChooserLingers(Engine_UiModel.PauseState? pause)
	{
		if (!WorldLingerHolds(pause))
		{
			return false;
		}

		if (!_worldLingering)
		{
			_worldLingering = true;

			// The chooser's arming goes with its box: a different box (a notice, a refusal) opening on this screen during
			// the linger must not be taken for the stop chooser. The player's A re-arms the normal way
			// (CommitWorldRow, from DriveWorldMapFull once the map's own drive runs again).
			_worldChooserArmed = false;
			_worldBoxSeen = false;
			CloseWorldDrop();
			if (WorldMapViewValid)
			{
				_worldMapView!.SetPrompt(WorldPromptText(false), _presentation?.Theme);
			}
		}

		return true;
	}

	/// <summary>Whether the linger rule holds this frame, from the real state.</summary>
	/// <param name="pause">The pause state this frame.</param>
	/// <returns>True when the map is to be kept up.</returns>
	private bool WorldLingerHolds(Engine_UiModel.PauseState? pause)
	{
		ulong seen = _worldChooserSeenMs;
		return seen != 0 && KeepMapUp(
			pause is { ModalUp: true }, Engine_UiSource.Current.GetMenuBox() is not null,
			pause is { ScreenId: WorldMapScreenId }, Time.GetTicksMsec() - seen);
	}

	/// <summary>
	/// Run once every frame at the top of the process body, before the surfaces: when a linger that was holding ends (the
	/// modal dropped, a box opened, the screen changed, or the bound ran out) prints how long it actually lasted on the frame
	/// it ended. Also forgets the chooser's stamp when the chooser closed with no modal left, so a later non-box modal
	/// within the bound does not keep the map up.
	/// </summary>
	/// <param name="pause">The pause state this frame.</param>
	private void TrackWorldLinger(Engine_UiModel.PauseState? pause)
	{
		if (!_worldLingering)
		{
			if (_worldChooserSeenMs != 0 && !_surfaces.MenuBox.ChooserUp && pause is not { ModalUp: true })
			{
				_worldChooserSeenMs = 0;
			}

			return;
		}

		if (WorldLingerHolds(pause))
		{
			return;
		}

		ulong ms = Time.GetTicksMsec() - _worldChooserSeenMs;
		GD.Print($"[worldmap-picture] chooser modal lingered {ms} ms after the box closed ({(ms > WorldChooserLingerMs ? "ran out" : "held")})");
		_worldLingering = false;
		_worldChooserSeenMs = 0;
	}

	/// <summary>
	/// The stop chooser's frame, run while the guest's chooser box is up over the world map (the surface owns the
	/// frame then, so the map's own drive does not run): the box's stated stops drop down as indented rows under the
	/// region in the list (<see cref="SetWorldDrop"/>), the list's highlight follows the surface's own cursor, and the
	/// prompt is reworded (Choose, Back). The surface answers (a stop is `MenuBoxAnswer:{i+1}`, the region row and
	/// every other place are its Back); this only draws it and tells the surface where its rows are.
	/// </summary>
	private void DriveWorldMapChooser()
	{
		if (!_surfaces.MenuBox.ChooserUp || Engine_UiMenuChooser.Current is not { } chooser || !WorldMapViewValid ||
			!_worldLayoutSet || _modal is not { ScreenId: WorldMapScreenId } || !WorldListValid)
		{
			return;
		}

		_worldChooserSeenMs = Time.GetTicksMsec();
		_worldLingering = false;
		SetWorldDrop(chooser);
		_worldMapView!.SetPrompt(WorldPromptText(true), _presentation?.Theme);
		Engine_UiMenuChooser.RowAt = _worldChooserRowAt ??= WorldChooserHoverAt;
		Engine_UiMenuChooser.ClickRowAt = _worldChooserClickAt ??= WorldChooserClickAt;
	}

	/// <summary>The stop under a canvas point, or -1: what hovering means (nothing else moves the chooser's cursor).</summary>
	private int WorldChooserHoverAt(Vector2 canvas)
	{
		if (!WorldListValid || _worldDrop < 0 || WorldRootOf(_worldDrop) is not { } region)
		{
			return -1;
		}

		return Engine_UiWorldMapPicture.StopIndex(region, _worldListView!.EntryAt(canvas));
	}

	/// <summary>
	/// The chooser row a click at a canvas point answers: a stop's index, or the Back position (the stop count) for a click
	/// on the region row itself or on any other place of the list, so it cancels the chooser (and
	/// <see cref="TakePendingWorldClick"/> then selects the place clicked); -1 elsewhere.
	/// </summary>
	private int WorldChooserClickAt(Vector2 canvas)
	{
		if (!WorldListValid || _worldDrop < 0 || WorldRootOf(_worldDrop) is not { } region ||
			_worldListView!.EntryAt(canvas) is not { } entry)
		{
			return -1;
		}

		int stop = Engine_UiWorldMapPicture.StopIndex(region, entry);
		return stop >= 0 ? stop : Engine_UiMenuChooser.Current?.Count ?? -1;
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
			if (unmatched > 0)
			{
				// So the building names no alias reads a region from can be added later.
				var missed = new List<string>(unmatched);
				foreach (Engine_UiWorldMapCard.PropertyFacts fact in facts)
				{
					if (Engine_UiWorldMapPicture.IdFor(data, fact.Name) is null && Engine_UiWorldMapPicture.IdFor(data, fact.Tag) is null)
					{
						missed.Add($"'{fact.Name}' ({fact.Tag})");
					}
				}

				GD.Print($"[worldmap-picture] {unmatched} properties named no region: {string.Join(", ", missed)}");
			}
		}

		return _worldProps;
	}

	/// <summary>A medallion's badges: Key while silver keys are left to find, Repair while an owned property there needs it. Quest and Family are not given: the guest's quest and family rows state no region.</summary>
	private static Engine_UiWorldMapPictureView.Badge BadgesOf(
		WorldItem item, Dictionary<string, Engine_UiWorldMapCard.PropertyTotals> props)
	{
		var badges = Engine_UiWorldMapPictureView.Badge.None;
		int index = Engine_UiWorldMapPage.RegionOf(item.Row);
		if (IsVisited(item) && index >= 0 && Engine_UiWorldMapCard.KeysLeft(Engine_UiWorldMapCard.Last(index)))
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
		bool visited = IsVisited(item);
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
		List<string> lines = Engine_UiWorldMapCard.Lines(
			name, statement, visited, here, reason, Refii.Text.Engine_OwnWords.Say, owned);
		if (visited)
		{
			// The badges the list used to carry, as lines where the statement does not already say them.
			Engine_UiWorldMapPictureView.Badge badges = BadgesOf(item, props);
			Engine_UiWorldMapCard.BadgeLines(
				(badges & Engine_UiWorldMapPictureView.Badge.Quest) != 0, 0,
				(badges & Engine_UiWorldMapPictureView.Badge.Repair) != 0, owned is { NeedRepair: > 0 },
				(badges & Engine_UiWorldMapPictureView.Badge.Family) != 0, Refii.Text.Engine_OwnWords.Say, lines);
		}

		_worldCardText = string.Join("\n", lines);
		return _worldCardText;
	}
}
