# Handover: Fable 2 UI, world map and graphics work on `claude/modest-cray-arrjhj`

Updated 16 Dec 2026. Read this first, then `.AGENTS` at the repository root, then
`docs/fable2-world-map.md` (the world map plan, with a "built so far / still open" section).

## 1. Where things stand

- **Repository:** `johnjdownes/Return-To-Albion` (Refii, a native PC remake of Fable 2 and 3).
  - C# host in `Godot/` (our Godot 4.9 .NET from `tools/godot-engine`, .NET 10).
  - Recompiled guest under `Fable2/src`.
- **Branch:** `claude/modest-cray-arrjhj`, all work pushed. No pull request is open.
- **Scope:** Fable 2 on PC only (`.AGENTS` 9.1).
- **Not seen in the game:** nothing on this branch has been run in the game. Every batch was planned, built and reviewed, compiles with 0 warnings and passes its tests. Section 4 lists what to check on screen.

### Done, in commit order

| Commit | What it does |
|---|---|
| `5ed869d4` | Hides the mouse cursor on menus while a controller is in use. |
| `c165323a` | Scroll windows grow into free space below them. |
| `de31f357` | The top box's A button no longer shakes while held. |
| `d314b7a0` | On keyboard and mouse, menu rows stay still and full size, with a straight scroll bar. |
| `49167694` | Shop comparison: buy rows show each stat's difference from what's equipped. |
| `367135d2` | First build of the picture world map. |
| `99c3e43e` | Adds four missing launcher `.uid` sidecars. It also, by mistake in the same commit, removed the old drawn map, its generator and its `.import`; `c508ed37` completed that swap. |
| `d67ad0c1` | Distant people keep walking instead of sliding. |
| `d630bb59` | Fixes see-through fur, feathers and fringe (DXT3 alpha decoded as DXT5); also both-sides culling, parallax on cut-outs, the clothing pedestal. |
| `3e9c3a36` | Mips we make for alpha-tested textures keep their cut-out coverage, so fur and hair don't vanish at range. |
| `c508ed37` | The user's Albion map with 18 medallions; the Map row first in Quests/Maps. |
| `dcf51948` | Stop pop-up with Back; key and property badges; the `world_map_picture_first` setting; mod overlay. |

More detail on the last three commits:

- **`d630bb59` (see-through fixes):**
  - **Main fix:** codec-1 textures carry DXT3 explicit alpha. They now decode as `Bc2`, and mixed blocks keep their per-texel alpha. This is the cause of the Hobbe mage, bandit leader and furry clothing holes.
  - **Both sides:** a surface counts as both-sided only when about 98% of its triangles are twinned.
  - **Parallax:** off for cut-out and blended surfaces, the hero's dyed clothing included.
  - **Pedestal:** translucent surfaces draw as two passes.
  - **Cache:** converter version 6.
- **`3e9c3a36` (distance coverage):**
  - Applies to mips the converter makes for alpha-tested textures: header flag 0x20, not 0x80.
  - Shipped mips are left as authored.
  - Converter version 7.
- **`c508ed37` (the user's map):**
  - The map art is `Godot/assets/ui/worldmap/albion.jpg`, 1254x1254.
  - Medallions are in `icons/`, with faded copies, cut by `tools/worldmap/cut_medallions.py`. Positions are in `albion.json`, written by `place_medallions.py`.
  - 14 regions are on the map. A bottom dock holds the 4 DLC regions (snowglobe, cursed_skull, tattered_spire, colosseum) plus any guest region without a medallion.
  - Medallions grow on hover. The Map row is first in Quests/Maps.

## 2. Open follow-ups

1. **Guest distance checks (gliding, Classic mode)** — needs the live game.
   - The host now passes the entity draw-distance scale to native code (`refii_bridge_entity_distance_scale`), but nothing reads it yet.
   - The guest's own distance checks still use the unscaled reach, so some Classic-mode NPCs between the original and the 2x reach may still slide.
   - Needs the compare in `pose_gate_hook.cpp` / `sub_822142E8` (RigInView), `rex_lhVisibility_Refresh`, `rex_lhCreature_LodTier` and `rex_lhAnim_WithinLodDistance`. Find where each compares a distance, then scale that compare in our hook code.
   - Modern mode is covered by the host fix.
2. **Do shipped mips thin out?** Only mips we synthesize are coverage-corrected.
   - A census of shipped `MipLevels` against the full chain for 0x20 textures, using the `MipCost` / `TexMipProbe` tools, would show whether shipped levels are also a cause of thinning.
   - If they are, decide whether to re-derive them from level 0.
3. **Quest and family badges on the map.**
   - Quest, job, sale and family rows (types 42-45) and the minimap fill state no region, so these badges are not built. The art and flags exist.
   - Needs a region source found in the live game.
4. **Property per region.** The property list has no region field.
   - **Current behaviour:** properties are matched to regions by building name through the alias table. The log line "N of M properties placed in a region by their building name" shows how well that works.
   - **If it works poorly:** add a region index to the native property list (`Fable2/src/hooks/src/property_list_hooks.cpp`).
   - **Not yet on the card:** the rented, lived-in, empty and shop counts from the plan.
5. **Combat experience multiplier, shown live.** Not started; needs the live game (see section 5).
6. **A Fable 3-wide fix:** z-fighting may appear on cut-out surfaces that are only partly two-sided (50-97% twinned). This is a side effect of the 98% bar.
7. **Android only (out of scope):** codec-1 textures fall back to RGBA8 on GPUs without BC.

## 3. Unknowns the code logs on first run

- **Region binding:** `[worldmap-picture] N region row(s) bound; rows with no marker: …; markers with no row: …`. Fix `Engine_UiWorldMapPicture.Aliases` from it.
- **Region page fields:** `[worldmap-picture] region <id> stated: …` shows each element path of the region page and what the card took it for.
- **Page placement:** `[worldmap-picture] the page stands at …` shows where the picture was placed on the right-hand page.
- **Properties:** "N of M properties placed in a region by their building name".
- **The stop chooser:** it is armed by firing a region row's A from the picture and expires after 3 s. Check that:
  - the MenuBox over screen 23 is the travel stop chooser;
  - `MenuBoxAnswer:0` cancels it.

## 4. Check in the game

- **Menus:**
  - controller cursor hidden;
  - scroll windows grow;
  - no A-button shake;
  - full-size still rows on keyboard and mouse;
  - shop comparison colours and the caption width.
- **World map:**
  - the Map row opens on the picture;
  - medallions are in the right places and grow on hover;
  - the dock and its names;
  - the card text size;
  - the stop pop-up and Back with mouse, pad and touch;
  - the setting off: the list first and the readout on region rows;
  - Esc leaves the map;
  - no hitch when it first opens.
- **Graphics:**
  - no holes on the Hobbe mage, bandit leaders or fur and feather clothing;
  - no blue back faces on the pedestal;
  - fur and hair hold at distance;
  - the first launch rebuilds the texture cache, so expect a slower first load.
- **People:**
  - distant NPCs walk, in both Classic and Modern;
  - NPCs near indoor/outdoor boundaries keep walking.

## 5. Live-game tooling

- **MCP server:** refii-live, set up in `.mcp.json` (`python3 tools/refii_mcp/__main__.py`). See `tools/refii_mcp/README.md` and `.claude/skills/refii-test/SKILL.md`.
- **Enabling it:** launcher Developer → Debug Overlays & Inspection → "Loopback Debug Channel" (cvar `debug_channel`), or `REFII_DEBUG_PORT=1`.
- **Handshake file:** `~/.cache/refii-scratch/refii-debug.json`.

## 6. Rules and commands

- **Text:** every in-game word in 13 languages through an `Engine_OwnWords` partial chained into `Shared`.
- **New files:** every new `.cs` gets a `.cs.uid` (`uid://` plus base-34 characters from `abcdefghijklmnopqrstuvwxy012345678`).
- **New settings:** each needs a `RuntimeCVarDefinition` plus a `SettingMetadata` entry.
- **Tests:** never skip one.
  - Godot objects in tests need `[RequireGodotRuntime]`.
  - Godot natives in static initialisers need `Lazy<>`.
- **Shared code:** no title switch (`TitleBoundaryTests`).
- **Frame cost:** no per-frame allocations.
- **Names:** no AI model names in code or commits.
- **Godot binary:** build our Godot 4.9 (`tools/godot-engine`) into `tools/godot/` (gitignored). Use an absolute `GODOT_BIN` path with `REFII_NO_BUILD_CACHE=1`; a relative path makes GdUnit match no tests. It also re-imports assets headless:

```bash
tools/godot/Godot_v4.9-refii_mono_linux.x86_64 --headless --path Godot --import
```

Build check (0 warnings):

```bash
dotnet build Godot/refii-launcher.csproj -nologo -v:q -warnaserror -p:REFII_NO_TESTS=1
```

Run one suite:

```bash
REFII_FORCE_TESTS=1 dotnet test Godot/tests/Refii.Tests/Refii.Tests.csproj -nologo -v:minimal -p:TreatWarningsAsErrors=false --filter "FullyQualifiedName~.WorldMapPopupTests."
```

Suites touched on this branch:

| Area | Suites |
|---|---|
| World map | `WorldMapPictureTests`, `WorldMapPopupTests` |
| Text and menus | `TextTruncateTests`, `ShopCompareTests`, `StillRowsOnKeyboardMouseTests`, `ScrollWindowGrowTests` |
| Graphics | `TransparencyFixTests`, `AlphaCoverageTests`, `CharacterShadingTests` |
| People | `EntityPoseReachTests` |
| Words, templates and settings | `OwnWordsTests`, `TitleBoundaryTests`, `ModUiDispatchTests`, `SettingConflictsAndInfoTests`, `EngineUiSettingsPageTests` |

Debug scene: `Godot/debug/worldmap_shot.tscn` (via `WorldMapShot.cs`) renders the map page headless for a screenshot.
