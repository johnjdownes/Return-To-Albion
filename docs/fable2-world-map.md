# Plan: Fable 2 picture world map with fast travel and hover details

Status: approved by the user (15 Dec 2026) with the decisions below. Batches 2 to 5 are built (see "Built so far / still open" at the end); the property region field and the Quest/Family badges are still open.

## What the player gets

A new page in the pause menu's Quests/Maps book: a drawn map of Albion with a marker for
each region. The player points at a region with the mouse or moves between regions with the
stick or d-pad, and a card shows what that region holds for them. A (or a click) on a region
the player has already visited opens a pop-up listing that region's travel stops (several
regions have more than one), plus a Back row that closes the pop-up and returns to the map.
Picking a stop travels there with the game's own fast travel and its usual time cost. A
region with a single stop still shows the pop-up, so travel is always one deliberate
confirm. Regions not yet visited are shown faded, with no travel.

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
2. **Where it opens:** the first page of Quests/Maps.
3. **Travel rules:** Fable 2's own (time passes, only visited regions, only player one travels
   in co-op).
4. **Stops:** a pop-up to choose the stop in a region, with a Back option.

## Built so far / still open

Built:
- The picture page: our map art, region medallions (faded until visited), the dock for the downloadable-content
  regions (a row standing inside the empty strip painted along the art's foot, `dock_band` in `albion.json`;
  an art with no band keeps the row in a strip of its own below it), hover card, pad jump, click, and the `Map` row at the top of Quests/Maps.
- The stop pop-up: when the guest's stop chooser opens from a medallion's A, the title draws it beside that
  medallion with a Back row of ours (mouse, pad, touch). It is drawn only when the picture is the page showing
  and can draw it; every other menu box keeps its own art. Back answers the guest's cancel and is ghosted when the
  box cannot be cancelled.
- The card: region name, economy, buildings, collectibles still to find, the travel line, and (when a property's
  name states its region) what is owned, its value and rent, and what needs repair. Key badge for silver keys
  left; Repair badge when an owned property there needs it.
- `world_map_picture_first` (Gameplay page): off, regions open on the readout and the screen opens on Quests.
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
