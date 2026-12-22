# Plan: Fable 2 picture world map with fast travel and hover details

Status: approved by the user (15 Dec 2026) with the decisions below. Batches 2 to 5 are built (see "Built so far / still open"); the property region field and the Quest/Family badges are still open.

**Superseded in part (17 Dec 2026):** the picture no longer stands in the book's right-hand page. It opens full screen, with the places listed down the left. See "Full-screen redesign" at the end; where it disagrees with the sections above, it wins.

## What the player gets

A new page in the pause menu's Quests/Maps book: a drawn map of Albion with a marker for
each region. The player points at a region with the mouse or moves between regions with the
stick or d-pad, and a card shows what that region holds for them. A (or a click) on a region
the player has already visited opens a pop-up listing that region's travel stops (several
regions have more than one), plus a Back row that closes the pop-up and returns to the map.
Picking a stop travels there with the game's own fast travel and its usual time cost. A
region with a single stop still shows the pop-up, so travel is always one deliberate
confirm. Regions not yet visited are not shown at all (neither in the list nor as a medallion); they appear
after the player's first visit there.

The existing Regions list stays as it is. The picture map is another way into the same rows,
so travel, the stop chooser, co-op rules (only player one travels) and the "cannot fast
travel now" refusals all stay the game's own.

## What is already there (checked in the code)

- The world map screen (screen 23) lists regions as rows of type 41, with id `index + 999`
  (`Engine_UiWorldMapPage`, `gui_screen_stub_world_map.cpp`). Travel is that row's A-button and
  the guest's region stop chooser. Fable 2's `DisplayFastTravelScreen` native is an empty stub,
  so travel must go through the row, not a separate call.
- When a region row is highlighted the guest fills its region page (`Page1`) with:
  - the economy rating (stars);
  - buildings owned in the region;
  - silver keys found, gargoyles destroyed, chests opened, dig spots dug and dive spots
    searched, each with the region's total;
  - the merchants list.
  
  It also fills its minimap page (`Page2`): the map image, the legend, and quest and family
  markers.
- Our own Properties list (`Engine_UiPropertySource`) reads every owned property through
  `Fable2Bridge.GetProperties`. Each property carries its name, whether it is a home, rented,
  has tenants, is a shop with workers or is shared with a partner, plus its rent income, value,
  price paid, condition and repair cost.
- Quest (42), job (43), sale (44) and family (45) rows each have their own page fill.
- The game already has the stop chooser: the map's decision tree opens the guest's own menu
  box for a region's stops (h+392 "stop chooser is up"). When the box closes, it is either
  cancelled (`sub_8236FE38`, nothing happens) or answered, in which case the chosen stop's
  travel runs (`sub_826C8C98`). The pop-up is that box, drawn as a pop-up over the map, with
  its cancel shown as a Back row, so the travel itself stays the guest's code.

## What the hover card shows

Chosen for what a player decides with the map open: where to go, what needs attention and
what is worth buying.

1. **Header:** region name, economy stars, and "You are here" or "Not yet visited".
2. **Your property here:**
   - number owned;
   - total value;
   - rent per payout (Fable 2 pays every 5 minutes of play);
   - how many are rented, lived in, empty or shops;
   - how many need repair, and the total repair bill.
   
   Example line: "4 owned · 31,200 value · 412 gold rent · 1 needs repair (380)".
3. **Quests here:** the active quest objective if it is in this region, plus how many other
   quests, jobs and sales are there. The names come from the existing rows.
4. **Family:** a spouse or child living in this region, with their home.
5. **Collectibles left:** silver keys, gargoyles, chests, dig spots and dive spots, shown as
   found/total, and only the ones not finished. Fully cleared regions get a small tick on their
   marker.
6. **Travel line:** "A Travel" when the player may travel, otherwise the game's own reason
   (`GUI_SCREEN_WORLD_MAP_CANNOT_FAST_TRAVEL`).

The markers also carry small badges, so the map reads at a glance without hovering: the
active quest's region, regions with property needing repair, family, and uncollected silver
keys.

## Data work

- **Collectibles, stars, buildings owned:** today these are stated only for the highlighted
  row. The picture map highlights the region row under the cursor (the same lever the list
  uses), so the guest fills the page for that region and we read the statement; nothing is
  computed on our side. Keep the last statement per region so moving back is instant.
- **Property by region:** `HostBridge.Property` has no region. Add one to the native property
  list (`property_list_hooks.cpp`). Each property record belongs to a building in a level;
  record the level's region index when the list is built. This is the one new bridge field.
  Fallback if it can't be found cheaply: group by the region named in the property's
  `NameTag`.
- **Quests, jobs, sales, family by region:** each row's fill already names its region for the
  minimap markers. Group the rows by that.

## The map art

Fable 2 has no single picture of all of Albion in its menus; each region has only its own
round minimap. Options:

- **A. Our own drawn map (recommended).** A new illustrated Albion map, drawn in the game's
  paper-and-ink style and shipped as a host asset, with region marker positions in a small data
  file that mods can extend. It looks like it belongs in the book, and mods can add regions.
- **B. Schematic map.** Region medallions (each region's own minimap image as a round token)
  joined by road lines on the book's paper. Needs no new art, but looks more like a diagram
  than a map.

No art from other games is used either way.

## Controls

- **Mouse:** hover shows the card; click opens the stop pop-up; the wheel or a scroll bar moves the card if it
  is long. (It uses the new grow-to-fit scroll windows.)
- **Pad:** the stick or d-pad jumps to the nearest region in that direction, A opens the
  stop pop-up, B goes back (in the pop-up, B or the Back row returns to the map), and the right stick scrolls the card.
- **Touch:** tap shows the card; a second tap opens the stop pop-up.

## Build batches

1. **Bridge:** the property's region index (native and C#), with tests.
2. **The page:** a new right-hand page on the world map book, with the map art, markers,
   badges and region rows bound to markers. Hovering a marker highlights its row, and A or a
   click runs the row's own A, which opens the stop chooser.
3. **The stop pop-up:** the guest's stop chooser box drawn as a pop-up over the map, with one
   row per stop and a Back row (the box's cancel). It must work with the mouse, the pad and
   touch.
4. **The card:**
   - property totals;
   - the stated region page values;
   - quests, jobs and family;
   - the travel line;
   - text in all 13 languages through `Engine_OwnWords`.
5. **Settings:**
   - one setting to open the world map on the picture map or on the list (a
     `RuntimeCVarDefinition` plus a `SettingMetadata` entry);
   - mod data for marker positions.

## Decisions (user, 15 Dec 2026)

1. **Map art:** our own drawn map of Albion in the game's paper-and-ink style, kept in the
   repository with the marker data.
2. **Where it opens:** the first page of Quests/Maps. (Changed 21 Dec 2026: the map opens only from its `Map` row; see "Map row only" at the end.)
3. **Travel rules:** Fable 2's own (time passes, only visited regions, only player one travels
   in co-op).
4. **Stops:** a pop-up to choose the stop in a region, with a Back option.

## Built so far / still open

Built:
- The picture page: our map art, region medallions (none until visited), the dock for the downloadable-content
  regions (a row standing inside the empty strip painted along the art's foot, `dock_band` in `albion.json`;
  an art with no band keeps the row in a strip of its own below it), hover card, pad jump, click, and the `Map` row at the top of Quests/Maps.
- The stop pop-up: when the guest's stop chooser opens from a medallion's A, the title draws it beside that
  medallion with a Back row of ours (mouse, pad, touch). It is drawn only when the picture is the page showing
  and can draw it; every other menu box keeps its own art. Back answers the guest's cancel and is ghosted when the
  box cannot be cancelled.
- The card: region name, economy, buildings, collectibles still to find, the travel line, and (when a property's
  name states its region) what is owned, its value and rent, and what needs repair. Key badge for silver keys
  left; Repair badge when an owned property there needs it.
- ~~`world_map_picture_first` (Gameplay page)~~: removed 21 Dec 2026, see "Map row only".
- Mod overlay: an enabled mod's `ui/worldmap/albion.json` adds or replaces regions by id, with icons under
  `ui/worldmap/` in its package.

Still open:
- The property's region index from the native list (`property_list_hooks.cpp`). Until then a property is placed by
  the region its building name states, and one whose name states none is left out; the log says how many were placed.
- Quest and Family badges: the quest, job, sale and family fills state text and stars, and the minimap fill's
  icons are a texture, a world point and a facing for the hero's own region only, so no region is readable for them.
- Whether the guest states "stop chooser is up" (h+392) to the host: until it does the pop-up is keyed on the
  medallion's A having been fired from the picture.
- A live check of the pop-up in the running game (the box's screen id, the picture staying up under the modal).

## Full-screen redesign (user, 17 Dec 2026)

### Why

The user's first play of the page version found:

- The list jumped about. The picture moved the game's own Quests/Maps list highlight onto a region row to get
  its details, so the Regions folder opened, the list slid and blanked, and rows drew over each other.
- The brown compass ring and arrow around the map were the minimap page's own frame, never hidden.
- The map filled only the right-hand page, and the art (1254 px JPEG) was stretched and pixelated.
- The DLC names under the map were small grey text on painted sea.
- The card ran off the right of the screen.
- The stop chooser showed as the game's own big box, not our pop-up.

### What the player gets

- ~~**Quests/Maps opens straight onto a full-screen map.**~~ Superseded 21 Dec 2026: the screen opens on Quests and
  only the `Map` row (A or a click) opens the map. See "Map row only".
- **The map fills most of the screen.** Our own opaque backdrop covers the whole book, so the game's list, the
  pages and the compass ring are out of sight.
- **Every visited place is listed down the left**, in one column: the Albion places in alphabetical order, a thin rule,
  then the DLC places (they are not on the map art). Each row shows the name, a "you are here" mark, and the
  Key and Repair badges. Places not yet visited are not offered at all (no row, no medallion, not reached by the pad
  or a click); they join after the player's first visit there, and with none visited nothing is selected.
- **Under the list, a fixed info panel** shows the selected place's details: name, here or not visited, economy,
  buildings, collectibles left, property, and the travel line. It never leaves the screen.
- **A on a visited place opens its stops in that panel**, as rows with a Back row (the guest's own chooser,
  drawn by us). B or Back closes them.
- **A prompt line under the map:** `A  Travel     B  Close`, or `A  Choose     B  Back` while the stops are up.
- **B closes the map** and returns to the `Map` row on the Quests/Maps list.
- **Pad:** up/down walks the list. Left/right jumps to the nearest place on the map that way.
- **Mouse:** pointing at a list row or a medallion selects it, a click opens its stops, and the wheel over the
  list steps through it. A right click is B.
- **With the map closed and the `Map` row highlighted**, the right-hand page shows the art as a preview with
  `A  Open map` under it (the page's own contents and the ring are hidden).
- **Region rows in the plain list** show the game's own region page and minimap again, as before the picture
  existed. The picture is no longer a region row's first page.

### The art

- `Godot/assets/ui/worldmap/albion.webp`: 2560 x 2055, lossless. Made by `tools/worldmap/export_map.py` from the
  user's 4096 px upscale (`tools/worldmap/source/albion_4096.webp`): the empty sea strip at the foot is cut off
  below its divider line, which becomes the frame's bottom edge.
- `albion.json` keeps the 1254-unit design space, so no marker moves. Its `size` is now `[1254, 1007]` (the
  cropped height in those units) and `dock_band` is gone. `dock: true` now means "not on the map, listed only".

### How it is built

The guest's list stays the source of truth and the lever: the selection still moves the guest's highlight onto
the region row (`PointAt`, opening the Regions folder with `Unfold`) so the guest fills that region's page for
the info panel, and A still commits that row so travel stays the game's. What changes is that the player never
sees that list while the map is open, and every input goes to the map instead.

The view stands on the UI's menu layer (`_presentation.MenuLayer`, canvas units, y up, origin at the centre),
not under `Page2.Contents`. Its depth is just under the host panels (`Engine_UiSurface.PanelDepth`), so it covers
the mirrored slabs and the book while a host box (the stop chooser's concealed MenuBox, any other) stays above.

Batches:

1. **Everything above in one build**, with the stop chooser drawn in the info panel. Tests for every pure part.
   Built 17 Dec 2026 and reviewed; the pause banner hides while the map is open, a host or mod screen raised
   over it hides it, and long text is fitted (the panel's body shrinks to 14 pt at least, row names are cut).
2. **Live check by the user** (no game runs in the cloud container): open, list, pad, mouse, stops, B, the
   preview, leaving the screen, a box raised over the map. The chooser now logs why it is not drawn as ours, so
   a run's log answers the "game's own box" problem if it is still there.

## Second pass (user, 17 Dec 2026)

Feedback on the full-screen map, built as:

- **The list is the pause menu's own widget.** `GameUi.WorldMapList.cs` stands an `Engine_FrontEndMenuView` over an
  `Engine_FrontEndMenu`, dressed from the pause presentation's pattern book exactly as the pause list is (same tab
  faces, label font and cursor), on the menu layer 12 units in front of the map view. One root item per VISITED place in the
  existing order (on-map places by name, then the downloadable content's), labelled with the resolved name; a place
  not yet visited has no root, and the list is rebuilt (and the layout follows) when a place's visited state changes
  (`RefreshWorldVisited`; `Engine_UiWorldMapPicture.VisitedChanged / VisitedOrder / FirstVisited`). The rows wear the
  places' leather face whether a place or a stop (`LockedRowsSlate`; only a ghosted stop wears the slate) and the row
  art's rating strip is hidden (`HideRatingStrip`). Up/down go through the widget's own navigation and repeat clock; the
  highlighted root is the selected place. Left/right still jump between medallions. The mouse is the widget's own
  (`PointerList`: wheel as a pad step, scroll bar, click = highlight then A; pointing at a row also selects it). The column width comes from the row art
  as drawn (measured once from the highlighted row; the authored 424 x 1.025 until then) plus the carousel's bow (56)
  and the stops' indent (20): `Engine_UiWorldMapPicture.Full(canvas, design, listWidth)`. The view's
  `ClipRect` is the list rectangle (whole rows only).
- **The list is drawn at 0.8.** `Engine_FrontEndMenuView.RowsScale` scales the whole list uniformly (the world map's
  `WorldListScale`), so the column is about 410 units wide and the map takes the full height beside it.
- **Stops are a drop-down.** A on a place is the guest's own travel flow. When the guest's stop chooser (a concealed
  MenuBox) is up, its stops become indented child rows under the place (`Engine_UiWorldMapPicture.SetStops`, rebuilt
  from the statement each time), opened through the model's select, highlight on the first stop. The surface keeps the
  cursor and the answers; up/down are now held inside the stops (`Engine_UiMenuChooser.Move` clamps and never lands on
  Back). B, A on the place's row, or a click on the place or any other place is Back (the click on another place then
  selects it). When the chooser closes the children go. The in-panel chooser drawing is gone; the game's own box is
  still the fallback when our drawing cannot take it.
- **Button icons in the prompts.** REFII_WORLDMAP_TRAVEL / CLOSE / CHOOSE / BACK / OPEN lead with `<a_img>` / `<b_img>`
  in every culture; the theme meshes the icons (swapped for the player's glyph style or keycaps) and measures them in
  the line's width, so the centred prompt stays centred.
- **The info panel** has no box and no travel line (the prompt bar says it): the list's label colour on the backdrop, a
  larger title under a thin rule. The reason line stays when the guest will not travel. Badge lines (quest, repair,
  family) are worded only where the card does not already say it (`Engine_UiWorldMapCard.BadgeLines`); today only the
  repair badge is raised and the property lines already state it.
- **Crisp rings.** `ui_worldmap_medallion.gdshader` draws the medallion's icon inside a radius and the rim, selected and
  "you are here" rings as analytic bands with `fwidth` anti-aliasing, so they stay sharp however far a medallion grows.
  Badges are drawn as the player's art `assets/ui/worldmap/badges/<quest|repair|family|key>.png` as it is when it
  exists, else a shader disc with a 128 px mark. Medallion icons may be any size (nothing assumes 256).
- **The backdrop.** `assets/ui/worldmap/backdrop.webp` (`Engine_UiWorldMapPicture.BackdropAsset`) is drawn
  full-canvas with the cover fit (`CoverRect`) and darkened to 85%; the flat colour is the fallback.

## Map row only (user, 21 Dec 2026)

Opening Quests/Maps went straight to the full-screen map, so quests, properties and the other lists could not be
reached. The map is now only a row of the Quests/Maps list:

- The screen always opens on its lists, with the highlight on Quests (the row under `Map`).
- The full-screen map opens only from the `Map` row: its A, a click on it, or a click on its preview.
- B on the map closes it and returns to the `Map` row.
- The `world_map_picture_first` setting is gone (its cvar, metadata, Gameplay page row and text), and so is the
  "B on the opening map goes back to the pause menu" leave, which only that opening used.

## Fixes after the test PC (22 Dec 2026)

- The list uses still rows on every device (`StillRowsOnEveryDevice`): it scrolls only when the highlight would leave
  it, and an open place stays above its stops while they fit (`KeepOpenGroupInView`).
- The info panel has a fixed share of the column (`PanelShare`) and states a place only once the guest's region
  statement has landed (the name alone until then). If it cannot hold every line at the smallest text size, the least important
  lines are left out (`Engine_UiWorldMapCard.FitBody`).
- Pointing at a list row selects it, as a medallion does.
- The Bowerstone Market and Old Town medallions stand clear of the name banners painted into the art.
