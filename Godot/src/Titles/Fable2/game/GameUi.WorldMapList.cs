using System.Collections.Generic;
using Godot;
using Refii.Ui;

namespace Refii.Titles.Fable2;

/// <summary>
/// The full-screen world map's list of places: the pause menu's own widget (<see cref="Engine_FrontEndMenuView"/>
/// over <see cref="Engine_FrontEndMenu"/>), dressed from the pause presentation's pattern book exactly as the pause
/// list is, so it is the same art (tab faces, the game's label font, the highlight cursor), standing on the menu
/// layer a little in front of the map view's backdrop.
///
/// ROOTS. One item per VISITED place, in the list's order; its label is the place's resolved name. A place not yet
/// visited is not offered at all: it has no root, and joins the list (a rebuild) when its first visit is stated. The
/// highlighted root is the selected place. The faces follow locked, not depth (<see cref="Engine_FrontEndMenuView.LockedRowsSlate"/>):
/// leather for every enabled row, slate only for a ghosted stop; the rating strip is hidden.
///
/// THE DROP-DOWN. A on a place is the guest's own travel flow; when the guest's stop chooser opens (a concealed
/// MenuBox), its stops are added as children of that place's item, the item is opened through the model, and the
/// highlight stands on the first stop. The surface keeps the cursor and the answers (a stop answers its number, the
/// place's own row and any other place are Back); this follows its cursor. When the chooser closes the children go.
/// </summary>
public partial class GameUi
{
	/// <summary>How far in front of the map view the list stands, so its rows draw over the backdrop (the panel's depth is 50 further).</summary>
	private const float WorldListLift = 12f;

	/// <summary>The bow of the carousel's slots (x runs 0..56): room left of the highlighted row so a bowed row stays in the column.</summary>
	private const float WorldListBow = 56f;

	/// <summary>The extra indent of a stop row under its place (tab offsets -65 against -46).</summary>
	private const float WorldListIndent = 20f;

	/// <summary>Half a row's height (the art is about 66 tall): where the first row stands below the list's top and the band's foot.</summary>
	private const float WorldListHalfRow = 34f;

	/// <summary>The authored row art's width until the real row is measured (x[-444..-20] is 424, times the heading's scale).</summary>
	private const float WorldListAuthoredWidth = 424f * Engine_FrontEndMenuView.HeaderScale;

	/// <summary>
	/// The scale the list is drawn at (<see cref="Engine_FrontEndMenuView.RowsScale"/>): chosen so the column
	/// (row art, bow and indent) fits beside a full-height map on a 16:9 canvas.
	/// </summary>
	internal const float WorldListScale = 0.8f;

	private Engine_FrontEndMenu? _worldListMenu;

	private Engine_FrontEndMenuView? _worldListView;

	/// <summary>The pattern book the list was dressed from; a different one (the mount changed) rebuilds the view.</summary>
	private Engine_UiTheme? _worldListBook;

	/// <summary>The root item of each place, by world item index (null for one not in the list).</summary>
	private readonly List<Engine_UiExpandableMenu.Item?> _worldListRoots = new();

	private bool _worldListDirty = true;

	/// <summary>The visited places in display order, refilled on each rebuild of the list.</summary>
	private readonly List<int> _worldVisitedOrder = new();

	/// <summary>A highlighted row's art as measured once drawn: its width and its left edge against the view's origin, in the view's own (unscaled) units.</summary>
	private float _worldListRowWidth = WorldListAuthoredWidth;

	private float _worldListRowLeft = Engine_FrontEndMenuView.Slots[Engine_FrontEndMenuView.HighlightSlot - 1].X +
		Engine_FrontEndMenuView.TabOffset - (444f * Engine_FrontEndMenuView.HeaderScale);

	private bool _worldListMeasured;

	/// <summary>The place whose stops are dropped down (an item index), or -1.</summary>
	private int _worldDrop = -1;

	/// <summary>The chooser statement's version the stops were built from.</summary>
	private int _worldDropVersion = -1;

	/// <summary>A place clicked while the chooser was up: selected once the chooser has closed (the click was its Back).</summary>
	private int _worldClickItem = -1;

	private ulong _worldClickAt;

	/// <summary>The place whose stops were written but whose region may not be open yet (the open waits on the list's slide).</summary>
	private int _worldDropPending = -1;

	/// <summary>Whether the list is shown (a managed copy, so a hidden list costs nothing each frame).</summary>
	private bool _worldListShown;

	/// <summary>The position and band the list was last placed at: it is laid out again only when they change.</summary>
	private Vector3 _worldListAt;

	private Rect2 _worldListBand;

	private bool WorldListValid => _worldListView is not null && GodotObject.IsInstanceValid(_worldListView);

	/// <summary>The list's view, made (dressed from the pause book, as the pause list is) and stood on the menu layer; false with no presentation.</summary>
	private bool EnsureWorldListView()
	{
		if (_presentation is null)
		{
			return false;
		}

		Engine_UiTheme? book = _presentation.PatternBookFor(PausePresentation);
		if (WorldListValid && !ReferenceEquals(book, _worldListBook))
		{
			FreeWorldListView();
		}

		if (!WorldListValid)
		{
			_worldListBook = book;
			_worldListMenu = new Engine_FrontEndMenu();
			Engine_FrontEndMenuView view = Engine_FrontEndMenuView.Dressed(
				"WorldMapList", book, true, _presentation.DocumentFor(PausePresentation), null);

			// Still rows on every device: the window moves only when the highlight would leave it, so no row is pinned
			// under empty space, and a place stays in view above its stops.
			view.StillRowsOnEveryDevice = true;
			view.KeepOpenGroupInView = true;

			// The face follows LOCKED, not depth: every enabled row, place or stop, wears the places' leather and only a
			// ghosted stop the slate. The map has no ratings, so the row art's star strip (a dash at a stop's right end)
			// goes.
			view.LockedRowsSlate = true;
			view.HideRatingStrip = true;
			view.RowsScale = WorldListScale;
			view.StatedEndFades = () => StatedMenuEndFades(_pauseAddress);

			// The scroll bar's press and drag are sent as pad steps (BarTo), so they reach Navigate and the selection
			// follows the highlight; with our own cursor the view would walk the highlight by itself and nothing here
			// would adopt it.
			view.GuestCursor = true;
			view.ProcessMode = ProcessModeEnum.Disabled;
			_worldListShown = false;
			view.Visible = false;
			_presentation.MenuLayer.AddChild(view);
			view.Bind(_worldListMenu);
			_worldListView = view;
			_worldListDirty = true;
			_worldListMeasured = false;
			_worldDrop = -1;

			// A new view comes dressed at the pause list's spot and clip: forget the last placing so the next frame
			// moves it into the map's column.
			_worldListAt = default;
			_worldListBand = default;
		}

		return true;
	}

	/// <summary>Frees the list's view (the pattern book it was dressed from is retired); the next frame of the map dresses it again.</summary>
	private void FreeWorldListView()
	{
		FreeView(ref _worldListView);
		_worldListMenu = null;
		_worldListBook = null;
		_worldListRoots.Clear();
		_worldListDirty = true;
		_worldListMeasured = false;
		_worldDrop = -1;
		_worldDropPending = -1;
		_worldDropVersion = -1;
		_worldListShown = false;
	}

	/// <summary>Takes the list down with the map (its state is kept: the next map frame shows it again).</summary>
	private void HideWorldList()
	{
		if (!_worldListShown)
		{
			return;
		}

		_worldListShown = false;
		if (WorldListValid)
		{
			_worldListView!.Visible = false;
			_worldListView.ProcessMode = ProcessModeEnum.Disabled;
		}
	}

	/// <summary>The list's column width for the layout: the row art, the bow and the stops' indent, in canvas units.</summary>
	private float WorldListColumnWidth() =>
		Engine_UiWorldMapPicture.ListColumnWidth(_worldListRowWidth, WorldListBow, WorldListIndent, WorldListScale);

	/// <summary>The root item of a world item, or null.</summary>
	private Engine_UiExpandableMenu.Item? WorldRootOf(int item) =>
		item >= 0 && item < _worldListRoots.Count ? _worldListRoots[item] : null;

	/// <summary>The world item a root row stands for, or -1.</summary>
	private int WorldItemOfRoot(Engine_UiExpandableMenu.Item? row)
	{
		for (int i = 0; row is not null && i < _worldListRoots.Count; ++i)
		{
			if (ReferenceEquals(_worldListRoots[i], row))
			{
				return i;
			}
		}

		return -1;
	}

	/// <summary>
	/// Keeps the list standing for this frame: makes the view, rebuilds the roots when the places or their names
	/// changed or a place was first visited (the highlight goes to the selected place at once, with no slide), shows
	/// it and measures the real row once it is drawn. False when no presentation can stand it.
	/// </summary>
	private bool SyncWorldList()
	{
		if (!EnsureWorldListView())
		{
			return false;
		}

		Engine_FrontEndMenuView view = _worldListView!;
		Engine_FrontEndMenu menu = _worldListMenu!;
		if (_worldListDirty)
		{
			_worldListDirty = false;
			_worldDrop = -1;
			menu.Clear();
			_worldListRoots.Clear();
			for (int i = 0; i < _worldItems.Count; ++i)
			{
				_worldListRoots.Add(null);
			}

			// A place not yet visited is not offered: it has no root until its first visit rebuilds the list.
			Engine_UiWorldMapPicture.VisitedOrder(_worldOrder, _worldVisited, _worldVisitedOrder);
			foreach (int index in _worldVisitedOrder)
			{
				WorldItem place = _worldItems[index];
				var root = new Engine_UiExpandableMenu.Item(place.Id, place.Id)
				{
					StatedLabel = place.Name,
				};
				menu.Add(root);
				_worldListRoots[index] = root;
			}

			if (WorldRootOf(_worldSelected) is { } selected && menu.Model.VisibleIndexOf(selected) is var at and > 0)
			{
				menu.Model.Highlight(at);
			}

			view.Refresh();
		}

		if (!_worldListShown)
		{
			_worldListShown = true;
			view.ProcessMode = ProcessModeEnum.Inherit;
			view.Visible = true;
		}

		MeasureWorldListRow();
		return true;
	}

	/// <summary>
	/// Measures the real row art once, from the highlighted root as drawn at rest: its width and where its left edge
	/// stands against the view's origin. The authored numbers stand in until then; the map's layout takes the width from
	/// here, so the column always fits the art the game actually drew.
	/// </summary>
	private void MeasureWorldListRow()
	{
		if (_worldListMeasured || _worldListView is not { Sliding: false } view ||
			view.Menu?.Highlighted is not { Depth: 1 } row || view.BoundsOf(row.Name) is not { } bounds ||
			bounds.Size.X / WorldListScale < 200f || bounds.Size.X / WorldListScale > 900f)
		{
			return;
		}

		// The bounds are canvas units of the scaled list; the stored numbers are the view's own.
		_worldListMeasured = true;
		_worldListRowWidth = bounds.Size.X / WorldListScale;
		_worldListRowLeft = (bounds.Position.X - view.GlobalPosition.X) / WorldListScale;
		GD.Print($"[worldmap-picture] the list's row art measures {_worldListRowWidth:0} wide (unscaled), its left edge {_worldListRowLeft:0} from the view's origin");
	}

	/// <summary>
	/// Stands the list in the layout's column: its row art's left edge at the column's left (less the carousel's bow, so a
	/// bowed row stays inside), the first slot just under the list's top, in front of the map view, with the band the
	/// rows may draw in (whole rows only) set to the list's rectangle.
	/// </summary>
	private void PlaceWorldList(in Engine_UiWorldMapPicture.FullLayout layout)
	{
		if (!WorldListValid)
		{
			return;
		}

		Engine_FrontEndMenuView view = _worldListView!;
		float topSlot = Engine_FrontEndMenuView.SlotY(
			Engine_UiExpandableMenu.StillTopSlot,
			Engine_FrontEndMenuView.PitchFor(null, true, Engine_FrontEndMenuView.StillPitch));
		Rect2 list = layout.List;
		var at = new Vector3(
			list.Position.X + (WorldListScale * (WorldListBow - _worldListRowLeft)),
			list.End.Y - (WorldListScale * (WorldListHalfRow + topSlot)),
			WorldMapDepth + WorldListLift);
		var band = new Rect2(
			list.Position.X, list.Position.Y + (WorldListScale * WorldListHalfRow), list.Size.X,
			Mathf.Max(1f, list.Size.Y - (WorldListScale * WorldListHalfRow)));

		// A still list lays its window out from its position and band, so a change of either (the panel grew, the
		// row was measured, the first frame) must lay it out again, or the highlighted row stands outside the band.
		if (at != _worldListAt || band != _worldListBand || view.ClipRect is null)
		{
			_worldListAt = at;
			_worldListBand = band;
			view.Position = at;
			view.ClipRect = band;
			view.Refresh();
		}
	}

	/// <summary>The highlighted place becomes the selection (after the list moved by itself: the pad, the wheel).</summary>
	private void SelectFromWorldList()
	{
		if (_worldListView?.Menu?.Highlighted is { } row && WorldItemOfRoot(row) is var item and >= 0 && item != _worldSelected)
		{
			SelectWorldItem(item);
		}
	}

	/// <summary>Keeps the list's highlight on the selected place (a move is refused while the list slides, and asked again next frame).</summary>
	private void AimWorldList()
	{
		if (_worldDrop >= 0 || !WorldListValid || WorldRootOf(_worldSelected) is not { } root ||
			ReferenceEquals(_worldListView!.Menu?.Highlighted, root))
		{
			return;
		}

		_worldListView.PointAt(root);
	}

	/// <summary>
	/// Drops the chooser's stops down under the selected place and follows the surface's cursor. The stops are built
	/// from the statement each time it changes (never cached across openings); the place is opened through the model's
	/// own select (never a hand-made toggle), which puts the highlight on the first stop. A press the model swallows
	/// (the list is sliding) is asked again next frame. The cursor 0..count-1 is a stop; the count is Back, which is
	/// the place's own row.
	/// </summary>
	private void SetWorldDrop(Engine_UiMenuChooser.Snapshot chooser)
	{
		int item = _worldSelected;
		if (WorldRootOf(item) is not { } region || _worldListView is not { Menu: { } menu } view)
		{
			return;
		}

		if (_worldDrop != item || !region.IsOpen)
		{
			// Another place's stops go first, open or still waiting to open.
			if ((_worldDrop >= 0 && _worldDrop != item) || (_worldDropPending >= 0 && _worldDropPending != item))
			{
				CloseWorldDrop();
			}

			// Noted after that close (which forgets it), so a chooser that shuts before the place opens still clears these.
			_worldDropPending = item;
			Engine_UiWorldMapPicture.SetStops(region, chooser.Labels, chooser.Count, chooser.EnabledMask);
			menu.Model.DirtyLayout();
			if (!ReferenceEquals(menu.Highlighted, region))
			{
				view.PointAt(region);
				return;
			}

			view.Activate();
			if (!region.IsOpen)
			{
				return;
			}

			_worldDrop = item;
			_worldDropVersion = chooser.Version;
		}
		else if (_worldDropVersion != chooser.Version)
		{
			Engine_UiWorldMapPicture.SetStops(region, chooser.Labels, chooser.Count, chooser.EnabledMask);
			_worldDropVersion = chooser.Version;
			menu.Model.DirtyLayout();
			view.Refresh();
		}

		Engine_UiExpandableMenu.Item target = chooser.Selected >= 0 && chooser.Selected < region.Children.Count
			? region.Children[chooser.Selected]
			: region;
		int index = menu.Model.VisibleIndexOf(target);
		if (index > 0 && index != menu.Model.CurrentHighlightIdx)
		{
			int direction = index > menu.Model.CurrentHighlightIdx ? 1 : -1;
			menu.Model.Highlight(index);
			view.Refresh();
			if (!Engine_UiPointer.Moved)
			{
				MoveCue(direction);
			}
		}
	}

	/// <summary>
	/// The chooser has closed (travelled, or cancelled): the stops go, the place is shut and the highlight is on it. Also
	/// clears a region whose stops were written but which never got to open (the chooser closed first).
	/// </summary>
	private void CloseWorldDrop()
	{
		if (_worldDrop < 0 && _worldDropPending < 0)
		{
			return;
		}

		int open = _worldDrop;
		int pending = _worldDropPending;
		_worldDrop = -1;
		_worldDropPending = -1;
		_worldDropVersion = -1;
		if (!WorldListValid || _worldListView!.Menu is not { } menu)
		{
			return;
		}

		foreach (int item in open == pending || pending < 0 ? new[] { open } : new[] { open, pending })
		{
			if (WorldRootOf(item) is { } region)
			{
				Engine_UiWorldMapPicture.CollapseStops(menu.Model, region);
			}
		}

		_worldListView.Refresh();
	}

	/// <summary>
	/// A click on another place while the chooser is up is that chooser's Back (the surface answers it through
	/// <see cref="WorldChooserClickAt"/>); it is remembered here, before the surface takes the click, so the place is
	/// selected once the chooser has closed ("B, then select"). A click the chooser will ignore is not remembered.
	/// </summary>
	private void NoteWorldChooserClick()
	{
		if (!_surfaces.MenuBox.ChooserTakesClick || !Engine_UiPointer.LeftPressed || Engine_UiPointer.Canvas is not { } at ||
			!WorldListValid || _worldDrop < 0 || Engine_UiMenuChooser.Current is not { Cancelable: true })
		{
			return;
		}

		int item = WorldItemOfRoot(_worldListView!.EntryAt(at));
		if (item >= 0 && item != _worldDrop)
		{
			_worldClickItem = item;
			_worldClickAt = Time.GetTicksMsec();
		}
	}

	/// <summary>Selects the place clicked while the chooser was up, now that the chooser has closed.</summary>
	private void TakePendingWorldClick()
	{
		if (_worldClickItem < 0)
		{
			return;
		}

		if (Time.GetTicksMsec() - _worldClickAt < 3000UL)
		{
			SelectWorldItem(_worldClickItem);
		}

		_worldClickItem = -1;
	}
}
