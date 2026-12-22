# Review Fixes Progress Log (`a5db3443..56959626`, PRs #16–#31)

- **Branch:** `fix/review-last-8-days` (branched from `main` @ `569596265b81d6c112f89548ae887d33414a5240`)
- **Purpose:** Persistent, git-tracked checklist of every bug and improvement identified in the 8-day code review (PRs #16–#31). Updated and committed after every batch so work can seamlessly continue in a new session if usage limits are hit.
- **Test command:**
  ```bash
  GODOT_BIN="$PWD/tools/godot/Godot_v4.7.1-stable_mono_linux.x86_64" REFII_NO_SHARED_COMPILATION=1 \
    xvfb-run -a dotnet test Godot/tests/Refii.Tests/Refii.Tests.csproj --no-restore -p:TreatWarningsAsErrors=true --logger "console;verbosity=minimal"
  ```

Legend: `[~]` = code committed, verification pending · `[ ]` Pending · `[~]` In Progress · `[x]` Done (with commit hash) · `[-]` Deferred / Needs User Decision

---

## Batch 1 — Launcher Delta Updates, Integrity & Path Safety
- [x] **C1** (`RemoteZip.cs`, `DeltaUpdate.cs`): Parse Unix mode bits (`versionMadeBy`, `externalAttrs`), reject symlink entries in `CanRead` (clean full-ZIP fallback), restore POSIX permissions via `File.SetUnixFileMode` on non-Windows.
- [x] **H3** (`PackageIntegrity.cs`, `DeltaUpdate.cs`, `ManagedDownloadProgress.cs`): Add `checkEditable` parameter to `Verify` (pass `true` for staged updates so downloaded `sdk/` files are SHA-256 verified), reject empty `package-hashes.txt` (`newHashes.Count == 0`), fail if `Verify` returns `null` when hashed entries were staged.
- [x] **H4** (`SafePath.cs`, `ManagedDownloadProgress.cs`): Reject rooted paths (`/` / `\` / `Path.IsPathRooted`) in `IsSafeRelativePath`, and validate `IsSafeDestinationUnderBase` before `File.Delete` in `RollBack`.
- [x] **M12** (`RemoteZip.cs`, `ManagedDownloadProgress.cs`): Check EOCD comment length, make `OpenEntryDataAsync` async (no sync `.Read()` ignoring `CancellationToken`), add per-range timeout on delta range fetches.

## Batch 2 — `Engine_RefiiHost`, First-Person, Co-op Joiners, Android Emotes & Mod Session
- [x] **C2** (`Engine_RefiiHost.cs`, `Fable2FirstPerson.cs`): Always check `HasConnections(signal)` in `ComputeMask()` even when `ScriptsRoot.GetChildCount() == 0`; include `HeroKinds`/`LuaReadyKind` for core C# consumers (`Fable2FirstPerson`, `Fable2QuickSave`); poll `QueryCoopState()` whenever `HostBridge.IsInGame`; react to `(coop_mode, split_screen)` changes in `Fable2FirstPerson._Process()`.
- [x] **C3** (`GameWorld.CameraAndClock.cs`, `GameWorld.Streaming.cs`, `GameEntities.cs`): Use `ModInput.PadPlayer(1)` (and `PlayerTwoPosition` when player 2) instead of hardcoded `1` for view 0 on online co-op joiners.
- [x] **H8** (`Engine_FirstPersonEffectFade.cs`): Decouple effect fade from `Engine_FirstPersonEye.Weight > 0.5f` so `first_person_body_follow <= 50` does not disable `first_person_effect_fade`.
- [x] **H9 + M3-PR31** (`Engine_CameraTransition.cs`, `Engine_FirstPersonEye.cs`, `GameWorld.Streaming.cs`): Only defer head hiding via `NearHead` during entering blends; clear `HasHeadWorld` when leaving first person; reset `Engine_FirstPersonEye` on world/save unload; validate `skeletonBasis` finiteness.
- [x] **H14** (`Fable2Input.cs`, `Fable2SpellWheelGame.cs`): Exclude touch input (`GameInput.Touch` / `Engine_UiInputMode.Touch`) from Spell Wheel Back interception so Android `"Emotes"` pill keeps opening Expression Wheel.
- [x] **M14** (`Engine_CameraTransition.cs`): Immediately `Snap` on `aimFlip` so aim cuts never blend.
- [x] **M15** (`Engine_ModSession.cs`, `Engine_ModBundled.cs`): Require mods in `Installs` as well as `Order.Enabled`; check `&& !IsActive` when `!Directory.Exists(modsRoot)`; drop missing bundled mods from `load_order.json` in `RetireOne`.

## Batch 3 — Core, Graphics/Shaders/Stage Cache, Pub Games & Async Snapshots
- [x] **H1** (`Engine_BitmapFontTexture.cs`): Capture `isRg8` before `RetireTransientImage(ownedUpload)`.
- [x] **H13** (`Engine_UiStageMaterial.cs`, `Engine_TexLibrary.cs`): Add `Engine_TexLibrary.IsLibraryTexture(Texture2D)` and accept it in `Engine_UiStageMaterial.Shared()`.
- [x] **H15** (`Engine_RefiiHost.cs`, `Engine_SaveSnapshots.cs`): Serialize `FinishSnapshotLoad` restore with `SnapshotLock`/`SnapshotChainLock` before clearing `_staged`; block `SaveSnapshot` while `_staged is not null`; verify file metadata stability before/after background copy; guard replaced-host `snapshot_load_failed` emit.
- [x] **H10** (`Engine_TexImage.cs`): Apply BC2/BC3 alpha-coverage rescaling to scratch `gray1` instead of mutating `gray0` in place before next downscale.
- [x] **H5 + M18-DX10** (`Engine_SwfAssets.cs`): Only BC-compress SWF bitmaps when upscaled dimensions are multiples of 4; check `dxgiFormat` for DX10 DDS; hash `bitmap.Tag.Data` when substitute falls back; dispose `Image` on `LoadDdsFromBuffer` failure.
- [x] **H6 + M18-PubReady** (`GamePubGames.cs`, `KeystoneHost.cs`, `MageDiceHost.cs`, `WizardsTowerHost.cs`): Call `_host.SetProcess(false)` + detach `_link` in `Teardown()`; guard `_Process()` with `IsQueuedForDeletion()`; wrap `Load()` in `_Ready()` with `try/catch -> FailStart`.
- [x] **H7** (`Engine_FramePhases.cs`): Require `HitchLogThresholdMs > 0.0` in `LogHitch`; allow explicit `hitch_log_ms <= 0` in `ReadHitchLogThreshold()` to disable hitch logging.
- [x] **H11** (`Engine_UiPreviewObject.cs`): Require `_liveKey == 0` in `Show` fast path, include `_liveKey != 0` in reset condition, clear `_dyeSignature`/`_loadPath` in `ShowLive`.
- [x] **H12** (`Engine_UiSettingsPage.cs`): Bounds-check `previousValues[i]` in `Changed()`.

## Batch 4 — Launcher Setting Conflict Rules & Dialogs
> Verified: all `Launcher` tests pass (365/365) with `-p:TreatWarningsAsErrors=true`. Also includes Lows: `SettingsPanel.cs` `NotifyCommitted` for resolved keys, `LightingSettingsDialog.cs` shadow range text.
- [x] **H2** (`SettingConflictRules.cs`): Guard all 24 unguarded `else` branches with `else if (IsChanged(...))` so "Override Anyway" is not re-triggered by unrelated edits.
- [x] **M9** (`SettingConflictRules.cs`): Guard Section 29 sub-option rules so turning sub-options OFF / 0 does not suggest turning parents ON.
- [x] **M10** (`SettingConflictRules.cs`, `SettingConflictsAndInfoTests.cs`): Require `dynSky && surfaceWeather` in Rule 17 (`lite_vs_surface_weather`).
- [x] **M11** (`SettingsPanel.cs`, `HdrSettingsDialog.cs`, `LightingSettingsDialog.cs`): Settings sliders keep live per-step saves but Cancel restores the pre-drag value; Lighting sliders commit on drag end; `HdrSettingsDialog` checks conflicts against the other control's displayed value (overlaying the edited key made `DetectConflicts` treat it as a no-op).
- [x] **M13** (`SettingConflictRules.cs`): Prevent secondary conflicts on Windows `d3d12 + hdr_output` vs `vsync_mode = adaptive` and `lite_shadowless`.

## Batch 5 — World Map, Spell Wheel, Photo/DRS/Window, Core/Graphics Mediums & Lows
- [x] **M1** `82d77513` (`Engine_FrontEndMenuView.cs`): Cache `_cursorLeft` as offset relative to `LayoutOrigin.X`.
- [x] **M2** `82d77513` (`GameUi.cs`, `GameUi.WorldMapPicture.cs`): Call `CloseWorldMapFull(false)` before `Engine_UiWorldMapPicture.Reset()`; clear `_worldReturnRow` in `ForgetWorldMapPointer()`.
- [x] **M3** `82d77513` (`GameUi.cs`): Hide full-screen world map in `DriveFrontEndHostBox`/`DriveHostModMenu` and `DisplayBoxScreen` early returns.
- [x] **M4** `82d77513` (`Engine_UiOwnedSurfaces.cs`): Invalidate `_shown` on `ShowConcealed()` / `_chooser` transitions.
- [x] **M5** `82d77513` (`GameUi.WorldMapPicture.cs`): Fix `repairStated` condition so Repair badge fallback line works when property lines are suppressed.
- [x] **M6** `82d77513` (`GameUi.WorldMapList.cs`): Assign `_worldDropPending = item` after `CloseWorldDrop()`.
- [x] **M7** `82d77513` (`GameUi.WorldMapList.cs`): Do not latch `_worldClickItem` when chooser click is ignored by throttle.
- [x] **M8** `82d77513` (`GameUi.WorldMapPicture.cs`): Collapse unfolded Regions folder directly in `CloseWorldMapFull(true)`.
- [x] **M1-PR31** `e7681682` (`Fable2SpellWheel.cs`): Clear `Keep*` on fresh edge press while `seat.Open` before computing `Hide*`.
- [x] **M2-PR31** `e7681682` (`Fable2SpellWheelGame.cs`, `Fable2SpellWheel.cs`): Clear stale `Known`/`Pending` on `ok != true` and on world/save unload.
- [x] **M4-PR31** `e7681682` (`Engine_UiStageWarmup.cs`): Bind minimal 1-bone `Skeleton3D`/`Skin` for skinned warmup meshes, use `Engine_MdlSurfaceArrays.Add`, clear `Materials` in catch block.
- [-] **M5-PR31** (`Fable3HostOptions.cs`; out of scope, Fable 3 only): Skip `page.IsHeader(row)` in `Enter`/`Match`/`Drive`/`PointAt`.
- [x] **M6-PR31** `e7681682` (`Engine_UiHostOptionsPage.cs`): Guard `if (direction == 0) return row;` in `NextRow`.
- [x] **M7-PR31** `e7681682` (`GamePhotoMode.cs`, `GamePhotoMode.Touch.cs`, `GameScreenshot.cs`): Add `IsInstanceValid`/`IsInsideTree` and null checks after `await`s and in `finally`.
- [x] **M8-PR31** `e7681682` (`GameWindow.cs`): Restore `GCSettings.LatencyMode = _gcStartMode` in `_ExitTree()`.
- [x] **M9-PR31** `e7681682` (`Engine_DynamicResolution.cs`): Move `_hitchRun` inside settle guard, reset on scale change, evaluate hitch promotion before `MinFrames` check.
- [x] **M16** `e7681682` (`GameDebugServer.WorldAndCulling.cs`): Resolve path before `_flightGate.TryBegin()` and release gate in `catch` around `Task.Run`.
- [x] **M17** `e7681682` (`Engine_MdlTangents.cs`): Weight tangents by `MathF.Sign(det)` instead of `/ det`, and check `float.IsFinite(v.LengthSquared())` in `IsUsable`.
- [x] **M18-Core/Tex/Coop** `e7681682` (`Engine_TexLibrary.cs`, `Engine_TextureUpload.cs`, `Engine_VramPressure.cs`, `CoopHeroLua.cs`, `Engine_TexWriter.cs`): Serialize `TrimToBudget` `TracedMemory.Free` under `Gate`; advance barrier epoch for same-frame uploads; run UI/aux VRAM trims even when `LiveBytes == 0`; guard negative tick deltas in `CoopHeroLua`; remove/fix dead `Bc2` branch in `Engine_TexWriter`.
- [x] **Low / Polish batch** `71910a53`: `GameInput.cs` (`SetInputAsHandled` on reveal-click), `Fable2FirstPerson.cs` & `GameUiFirstPerson.cs` (clamp `_arrivedFov`, `OrdinalIgnoreCase`), `fp_spell_aim_pick.h` (sight-test `previous` without starvation), `mouse_look.cpp` (clear stale `g_fp_aim_hero`/`g_fp_camera_hero` when `!current`), `Engine_UiItemCompare.cs` (`Culture` in `_targetsFor`), `Engine_UiWorldMapPictureView.cs` (dispose transient `Image`s), `tools/worldmap/place_medallions.py` (`1254x1007` + `albion.webp`), `Engine_MdlPartSplit.cs` (bounds-check triangle indices), `Engine_TexLibrary.cs` (`IsInstanceValid` in `Entry.Target`, `TrackUi` leak, `evictedCount` log), `Engine_TexAlphaCoverage.cs` (`cutoff <= 0` guard), `Engine_SkyEnvironmentNode.Themes.cs` (`moon_dir_world` cache sync), `PubGameAsyncLoad.cs` (observe faulted discarded task), `Engine_RefiiConfig.cs` (`NotifySaved` case/dedup/found flag), `Engine_SwfAssets.cs` (lock `bitmap.Enhanced` & `face.Pack.Document`), `Fable2WheelPrompts.cs` / `GameUi.SpellWheel.cs` (KB/M keycaps, pause screen check, `_spellChooserView.Ensure`), `Engine_UiFigureStage.cs` (`Resize` in `Frame`), `Engine_UiOwnedBook.cs` (`FlowDownOnly` tail anchor), `UiStudioModalsView.cs` (remove `"alternate"` on message), `GameWorld.Streaming.cs` (reset `_gpuWaitSince`), `GameWindow.cs` (`PrepareDynamicResolution` in `ApplyDisplaySettings`), `GameLaunchDock.cs` (preserve Install face on resize), `GamePhotoMode.cs` (show `"Saving..."` on 1x), `SavesPanel.Manager.cs` (`_working` guard), `LightingSettingsDialog.cs` (shadow range text), `SettingsPanel.cs` (`NotifyCommitted` for resolved keys).

---

## Session Activity Log
- **2026-12-22:** Branch `fix/review-last-8-days` created from `main` (`56959626`). Baseline `Refii.Tests`: 5,456/5,456 passed. Starting Batch 1.
- **2026-12-22:** Batches 1–3 committed (`bc8e36f1`, `3c3edb8d`, `9c152f88`), tests green. Batch 4 committed as WIP (1 failing dialog test: HDR cancel/resolve; M11 drag-deferral suspected). Branch pushed to `origin/fix/review-last-8-days`. Batch 5 not started.
- **2026-12-22:** Batch 4 finished: fixed HDR dialog conflict detection and restored live slider saves with pre-drag Cancel revert. `Launcher` tests 365/365 passed. Next: Batch 5A (world map & UI M1–M8).
- **2026-12-22:** Batch 2 had left `HudCutsceneTests` failing (it searched for source text that moved into `OwnMask`); it now tests the mask itself (`878f0223`). Batch 5A done (`82d77513`), 12 test cases added: full suite 5,479, one failure, `AndroidLogBundleTests.TestAnUnreadableSaveFileFailsTheExportAndLeavesNothing`, which only fails when run as root. M2's call order, M3 and M7's use in `GameUi` are source-text checks only. Not run in the game. Next: 5B (the PR31 items, M16–M18). `M5-PR31` is Fable 3 only and `GamePhotoMode.Touch.cs` Android only: both out of scope.
- **2026-12-22:** Batch 5B done (`e7681682`), 16 test cases added: full suite 5,495, only the known root-only failure. No behaviour test (needs live frames, the guest or a real GPU): the load/cutscene split in `SyncWheels`, the validity checks after awaits in photo/screenshot, the debug server gate, `Engine_VramPressure.Pump`, and `C.TicksSince` in the co-op Lua (source text and compile only). Not run in the game. To look at in game: a hero who has never learned a spell pressing Back may get no "no spells" notice (`refii_mod_spells_known` may answer not-ok). Next: 5C, the Low / Polish batch, plus three small finds from the 5B review.
- **2026-12-22:** Batch 5C done (`71910a53`): the Low / Polish list plus three finds from the 5B review (the abilities book's spells across a load, screenshot layers when the node goes mid-shot, `Engine_TexLibrary.Clear` tracing under the gate). 23 C# cases and `tools/tests/fp_spell_aim_pick_test.cpp` (standalone `g++ -std=c++20`) added: full suite 5,518, only the known root-only failure. Every batch on this list is done; `M5-PR31` stays out of scope (Fable 3 only).
  - Not compiled: `mouse_look.cpp` (needs the full native build).
  - No behaviour test: the wheel closing under the pause menu, `DriveSpellChooser`'s early `Ensure`, the "found, default empty" flag in `NotifySaved`, world map image retiring, `Engine_SwfAssets` locks, `_gpuWaitSince`, `ApplyDisplaySettings` with dynamic resolution, "Saving" at 1x.
  - Nothing in Batch 5 has been run in the game. Look at first: the native build; B on the full-screen map; a map click on another place while the stop chooser is up; the abilities book's spell chooser on its first frame; the spell wheel with the pause menu; a photo at 1x; changing a Display setting with dynamic resolution on; Back with a hero who knows no spell.
  - Running tests in parallel: keep every `RequireGodotRuntime` suite in one process and compare the total. Two Godot-backed test processes at once silently drop tests.
