# Handover: Fable 2 UI work on `claude/modest-cray-arrjhj`

Written 15 Dec 2026 for the next agent (Antigravity) to continue. Read this first, then the
project rules in `.AGENTS` at the repository root, then `docs/fable2-world-map.md` (the approved
world map plan).

## 1. Where things stand

- **Repository:** `johnjdownes/Return-To-Albion` (Refii, a native PC remake of Fable 2 and 3).
  The C# host is in `Godot/` (Godot 4.7.1 .NET, C# .NET 8). The recompiled guest is under
  `Fable2/src`.
- **Branch:** `claude/modest-cray-arrjhj`. Every commit below is pushed there. No pull request
  has been opened; don't open one unless the user asks.
- **Scope:** Fable 2 on PC only (`.AGENTS` section 9.1). Shared code has no title switch.
- **Nothing on this branch has been run in the game.** The work was done in a cloud container
  with no Godot binary and no game. Everything compiles with 0 warnings and its unit tests pass,
  but every change still needs checking on screen (section 4).

### Commits on the branch, oldest first

| Commit | What it does | Status |
|---|---|---|
| `5ed869d4` | Hides the mouse cursor on menus and pop-ups while a controller is in use. A click that reveals the cursor is not fed to the menu. | Reviewed |
| `625b9c4e` | Adds the approved world map plan, `docs/fable2-world-map.md`. | Plan only |
| `c165323a` | Scroll windows grow down into free space below them, keeping a 3% gap from the next box (`Engine_UiOwnedBook`, `Engine_UiCloneBinding.WindowGrow`). | Reviewed |
| `de31f357` | Stops the top box's A button shaking while A is held (`Engine_UiHudTopBox`: the `RightTopButtonHeld`/`LeftTopButtonHeld` slides are never set). | Reviewed |
| `a267c749` | Adds the drawn Albion map art (`Godot/assets/ui/worldmap/albion.{jpg,svg,json}`) and its generator (`tools/worldmap/`). | Done |
| `d314b7a0` | Fable 2 menu rows on keyboard and mouse: every row full size, evenly spaced, with a straight scroll bar (`Engine_FrontEndMenuView.StillRowsOnKeyboardMouse`). The controller keeps the console carousel. | Reviewed |
| `49167694` | Shop comparison: a buy row's stats show the difference from the equipped weapon or worn garment, e.g. `48 <s2>(+12)</s2>` (`Engine_UiItemCompare`). | Reviewed |
| `367135d2` | World map picture page, batch A. | **Not reviewed** (section 2) |

## 2. Fix next: world map batch A

The latest commit is the first build of the picture world map. It compiles and its 21 pure tests
pass (`WorldMapPictureTests`), but the review was cut off by a container restart and never
finished, and nothing has run in Godot.

### Files in the batch

- `Godot/src/Titles/Fable2/ui/Engine_UiWorldMapPicture.cs`. The pure logic:
  - loading and parsing `albion.json`;
  - design-unit placement with a y-up flip (`Fit`, `Place`, `ToDesign`);
  - the hit test (`MarkerAt`) and the pad's nearest marker in a direction (`Nearest`);
  - keeping the card on the page (`CardOrigin`);
  - binding region rows to map ids (`Aliases`, `Normalise`, `IdFor`, `Bind`);
  - the "you are here" id (`HereId`) and the page-turn state (`Active`, `LeavePicture`, `ReturnToPicture`).
- `Godot/src/Titles/Fable2/ui/Engine_UiWorldMapCard.cs`: reads the guest's `row.region` page
  statement, keeps the last one per region, and words the card (`Lines()`).
- `Godot/src/Titles/Fable2/ui/Engine_UiWorldMapGlyphs.cs`: the marker art drawn as pixels:
  - the red seal (visited);
  - the faded dashed ring (not visited);
  - the gold ring (here);
  - the selection ring;
  - the badge discs.
- `Godot/src/Titles/Fable2/ui/Engine_UiWorldMapPictureView.cs`: the nodes (map quad, pooled
  markers, card). The constants `SealRadius` 10, `HitRadius` 13, `CardPad` 6 and `CardGap` 14 are
  guesses.
- `Godot/src/Titles/Fable2/game/GameUi.WorldMapPicture.cs`: the per-frame drive:
  - hovering a marker (or a pad jump to one) moves the list highlight to its row with `view.PointAt`;
  - a click on a visited marker goes through the existing `_clickView`/`_clickItem` path, so it
    runs the row's own A and the guest's stop chooser.
- Edits to existing files:
  - `GameUi.cs`: `DriveMinimap` hosts the picture, and `Navigate` is guarded so the pad's up/down
    does not step the list while the picture shows.
  - `Fable2PageProviders.cs`: `WorldMapProvider.Active` merges the picture's page switches.
  - `Engine_OwnWords.cs`: `WithWorldMapWords(` is added to the `Shared` chain.
- `Godot/src/Engine/text/Engine_OwnWords.WorldMap.cs`: 11 text keys in all 13 languages.
- `Godot/assets/ui/worldmap/albion.jpg.import`: copied from a sibling import. The view falls back
  to loading the raw jpg if the import is missing.
- `Godot/tests/Refii.Tests/Ui/WorldMapPictureTests.cs`, plus the `.cs.uid` sidecars.

### 2.1 Review it first

Check these before building on it:
1. **The existing world map (screen 23):**
   - The Regions list, the Page1 region readout, the Page2 minimap and travel through the row's A
     must work exactly as before, including when a non-region row is highlighted.
   - The pad's up/down must not be blocked when the picture is not showing.
2. **Clicks:** none swallowed or sent to the wrong row. A marker click must never travel without
   the guest's stop chooser.
3. **Nodes:** freed when the book closes, and not duplicated when it reopens.
4. **Per-frame cost:** no per-frame file reads (`albion.json`, the texture) and no per-frame
   allocations in hot paths (`.AGENTS` section 5).
5. **The asset import:** `albion.jpg.import` must be valid for Godot 4.7 (uid, md5 path,
   `dest_files`). Let the editor re-import it and commit what it writes.
6. **Logic:** `Nearest` and `MarkerAt` must be right with the y-up flip, and the card must stay
   inside the page.

### 2.2 Things the user asked for that batch A does not do yet

1. **It is not the first page of Quests/Maps.** The picture only appears once the Regions folder
   is open and a region row is highlighted. Page order is then picture, readout (Page1), minimap
   (Page2). The user decided the map is the *first page* of Quests/Maps. Recommended fix: a
   host-only "Map" row at the top of Quests/Maps that opens straight onto the picture, or open
   the book on the picture.
2. **The picture is minimap-sized.** It is placed in the minimap's Page2 slot, sized from the
   minimap image quad, with a 240-unit fallback. It should fill the right-hand page. Rework the
   placement, then retune `SealRadius`, `HitRadius`, `CardPad` and `CardGap` on screen.
3. **Page turns:** because the stick now jumps between markers, stick-right off the last marker or
   a click on empty page turns to the readout. Check this feels right with the user.

### 2.3 Unknowns to settle in the running game

The code logs what it finds, so run it once and read the log:
- **Region names:** the line starting `[worldmap-picture] N region row(s) bound; rows with no marker: …; markers with no row: …`
  shows any unmatched rows. The guest's region text tags are not in the repo; the alias table in
  `Engine_UiWorldMapPicture.Aliases` is a guess at `TEXT_REGION_*`, `TEXT_LEVEL_*`, level keys
  and plain names. Fix it from that log line.
- **Region page elements:** `[worldmap-picture] region <id> stated: …` logs each element path of
  the guest's region page and how the card classified it. The card finds buildings and
  collectibles by words in the path (`building`/`owned`, `key`, `gargoyle`, `chest`, `dig`,
  `dive`) and reads "n/m". Replace the guesses with the real element names. Only `PageTitle` and
  `Text.StarRating` are confirmed.
- **Unvisited regions:** "visited" currently means the row exists and isn't ghosted. Check
  whether the guest lists unvisited regions at all.
- **You are here:** the current region comes from `GameWhereabouts.Current` (level key, then
  display name). Caves and interiors map to no region.
- **Text:** the card's text size is 18 pt host theme text. Its z order, and whether text units
  match page units, are unverified.

## 3. Remaining world map batches (from the plan)

1. **Batch B, the stop pop-up with Back.** Draw the guest's own stop chooser box as a pop-up over
   the map: one row per stop and a Back row that is the box's cancel. It must work with mouse, pad
   and touch.
   - The guest's chooser state is h+392 ("stop chooser is up").
   - Cancel runs `sub_8236FE38` (nothing happens).
   - A chosen stop runs `sub_826C8C98` (travel).
   - Fable 2's `DisplayFastTravelScreen` native is an empty stub, so travel must stay the row's
     own path (`Fable2/src/vfs/src/hooks/gui_screen_stub_world_map.cpp`).
   - Show the pop-up even for a single-stop region, so travel is always one deliberate confirm.
2. **Bridge: property region.** `HostBridge.Property` and the native record (PlayerBuildingData,
   0x44 bytes, `Fable2/src/hooks/src/property_list_hooks.cpp`) have no region. The guest's
   region page computes "buildings owned" per region, so a mapping exists in the guest; find it
   in the live game and record the level's region index when the list is built. Fallback: group
   by the region named in the property's `NameTag`. This feeds:
   - the card's property line, e.g. "4 owned · 31,200 value · 412 gold rent · 1 needs repair (380)";
   - the repair badge.
3. **Card: quests, jobs, family.** Group quest, job, sale and family rows (types 42 to 45) by
   region. Batch A found no region field on those rows yet. This feeds the quest and family
   badges. The badge art and `Badge` flags already exist; only the data is missing.
4. **Settings.**
   - A setting for whether the world map opens on the picture or the list. It needs a
     `RuntimeCVarDefinition`, a `SettingMetadata` entry and 13-language text.
   - Mod data for marker positions.

### The map art

- The art is generated by `tools/worldmap/draw_albion.py <out.svg> <out.json> [--preview]` and
  rendered to JPEG by `tools/worldmap/render_map.js <in.svg> <out.jpg>` (Playwright, 2x).
- `albion.json` holds the region ids, labels and positions in 1600x1100 design units (y down),
  plus the roads. Move a marker by editing the JSON or the `REF` table in the generator. The
  layout follows a reference map the user supplied (only as a layout guide; nothing was copied).
- `--preview` draws the intended marker look, which the game should match:
  - a red seal for visited;
  - a faded dashed ring for not visited;
  - a gold ring for here;
  - badges for quest, repair, family and silver key.
- `docs/fable2-world-map-preview.jpg` is a local preview and is gitignored.

## 4. Check in the game: the other commits

None of these could be run here. Check each, and fix what's wrong.

- **Controller cursor (`5ed869d4`):**
  - with a pad, the cursor is hidden on menus and pop-ups;
  - moving the mouse brings it back;
  - the first click after it reappears does not press a row.
- **Scroll windows (`c165323a`):** the box under the map in the pause menu should use the space
  below it before scrolling, and keep a sensible gap.
- **A button (`de31f357`):** holding A to skip dialogue or confirm no longer shakes the button at
  the top of the screen.
- **Menu rows (`d314b7a0`):** on keyboard and mouse:
  - every row is full size with no rough strip or textureless rows;
  - the cursor ring marks the highlighted row;
  - the scroll bar is straight;
  - switching to a pad brings back the carousel at once.
- **Shop comparison (`49167694`):**
  - the colours show on the shop page;
  - the caption "Stats — compared with {item}" fits, especially in Russian and Hungarian (the
    item name is cut to 22 characters);
  - clothing compares against the right worn piece (the worn hashes are assumed to be in the same
    id space as the shop item);
  - tattoos, makeup and accessories, and player two in local co-op, show plain stats by design.

  Possible follow-up: use the game's own translated "Stats" word plus a short "vs {0}". Its
  Babel tag wasn't found; `GUI_SCREEN_LOGBOOK_STATS` was only a guess. Also, if a stat value
  element has a `truncate` width, `Engine_UiTextTruncate` counts raw characters and could cut
  inside a `<s1>`/`<s2>` tag; watch for broken colour tags.

## 5. Not started: live combat experience multiplier

The user wants the combat experience multiplier shown live during combat, before the fight ends.
No host code reads it yet, so it has to be found in the running game. Use the refii-live MCP
server (`.mcp.json` runs `python3 tools/refii_mcp/__main__.py`; see `tools/refii_mcp/README.md`
and `.claude/skills/refii-test/SKILL.md`).

To find it:
1. Turn on the loopback debug channel: launcher Developer → Debug Overlays & Inspection →
   "Loopback Debug Channel" (cvar `debug_channel`), or set `REFII_DEBUG_PORT=1`. The handshake
   file is `~/.cache/refii-scratch/refii-debug.json`.
2. Load a save near enemies.
3. Find where the multiplier lives as combat runs, and record what you find in
   `docs/combat-multiplier.md`:
   - the guest state or function that holds it;
   - how it changes per hit or kill;
   - when it resets.
4. Then plan a HUD readout. Any new text needs all 13 languages; any new setting needs a cvar
   and a `SettingMetadata` entry.

## 6. Project rules to keep (summary of `.AGENTS`)

- **Text:** in-game text in all 13 languages, through an `Engine_OwnWords` partial chained into
  `Shared` (see `Engine_OwnWords.Shop.cs` and `Engine_OwnWords.WorldMap.cs`).
- **New `.cs` files:** each needs a `.cs.uid` sidecar: `uid://` plus base-34 characters from
  `abcdefghijklmnopqrstuvwxy012345678`.
- **New settings:** each needs a `RuntimeCVarDefinition` and a `SettingMetadata` entry.
- **Tests:**
  - Never skip, disable or quarantine a test.
  - Tests that make Godot objects need `[RequireGodotRuntime]`.
  - A static initializer calling Godot natives needs `Lazy<>`.
- **No title switches in shared code:** `TitleBoundaryTests` checks this.
- **No AI model names** in code, comments or commit messages.
- **Host-first, no guest polling:** see section 8 of `.AGENTS`.
- **Work in batches:** plan → build → review → commit.

### Commands

Build check (0 warnings is the pass; the post-build test gate fails without `GODOT_BIN`):

```bash
dotnet build Godot/refii-launcher.csproj -nologo -v:q -warnaserror
```

Run one test suite:

```bash
REFII_FORCE_TESTS=1 dotnet test Godot/tests/Refii.Tests/Refii.Tests.csproj -nologo -v:minimal -p:TreatWarningsAsErrors=false --filter "FullyQualifiedName~.WorldMapPictureTests."
```

Suites touched on this branch:

| Area | Suites |
|---|---|
| World map | `WorldMapPictureTests` |
| Shop comparison | `ShopCompareTests` |
| Menu rows | `StillRowsOnKeyboardMouseTests`, `Fable3OneArrangementTests` |
| Scroll windows | `ScrollWindowGrowTests` |
| A button | `HudTopBoxTests` |
| Cursor | `GameInputTouchTests`, `HostInputFixTests` |
| Words and title boundary | `OwnWordsTests`, `TitleBoundaryTests`, `PageFillsTests` |
