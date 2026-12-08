# Handover: `audit-cleanup` branch (Step 7B and the audit fix list)

The branch is `audit-cleanup`. Push with `git push origin audit-cleanup` and never force-push. Commit one stage at a time.

## Ground rules (from the user, still in force)

- **Scope.** Fable 2 desktop only. Ignore:
  - `Fable3/`
  - `Godot/src/Titles/Fable3/`
  - `Godot/src/android/`
  - `Godot/src/Engine/renderer/mobile/`
  - `tools/android/`
  - `rexglue-net/`
- **Shared code.** If a change would also affect Fable 3, keep Fable 3's behaviour unchanged. Use an `Engine_TitleGame` virtual capability that defaults off and is overridden in `Godot/src/Titles/Fable2/Fable2Title.cs`. `TitleBoundaryTests` forbids `Refii.Titles.*` in shared code.
- **WIP features.** Never delete one without the user's approval.
- **Tests.**
  - Never skip, disable or quarantine a test.
  - Two failures are known and must not be "fixed" by skipping:
    - `AndroidLogBundleTests.TestAnUnreadableSaveFileFailsTheExportAndLeavesNothing` always fails when run as root.
    - `HudMeterInterpolationTests.PolledMeterGlidesAcross15HzIntervalWithoutFreezing` is wall-clock flaky.
- **Godot `.uid` sidecars.** Commit every new `.cs` file with its sidecar. The format is `uid://` followed by base-34 characters from `abcdefghijklmnopqrstuvwxy012345678`. A generator script is in the transcript; it is a few lines of Python.
- **New settings.** Each one needs a `RuntimeCVarDefinition` and a `SettingMetadata` entry with a precise description. If it is shown in game, it also needs text in all 13 languages via `Engine_OwnWords`.
- **Menu records.** If records in `Fable2UiTemplates.cs` change, regenerate `Engine_UiGameTemplates.cs`. Run `ModUiDispatchTests.TheGamesTemplatesFileComposesToTheAuthoredRecords` with `REFII_WRITE_GAME_TEMPLATES=<path>`, then paste the output in.
- **C++ build.** Configure with `-DREFII_PACKAGE=OFF`.
- **Commit messages.** End each with the two attribution lines the user set:
  ```
  Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
  Claude-Session: https://claude.ai/code/session_013jgxVZCE2KPV2xaxzH9Whr
  ```
  Put no model IDs in commits or code.
- **Running tests.** Use:
  ```bash
  REFII_FORCE_TESTS=1 dotnet test Godot/tests/Refii.Tests/Refii.Tests.csproj -nologo -v:minimal -p:TreatWarningsAsErrors=false --filter "FullyQualifiedName~<Suite>"
  ```
  To compile with warnings as errors, run `dotnet build Godot/refii-launcher.csproj -warnaserror`. Its post-build test gate fails on the known failures above, so treat 0 warnings as the compile pass.
- **Static initializers.** Ones that call Godot natives crash the test host; wrap them in `Lazy<>`.

## Done and committed

| Commit | What |
|---|---|
| d68766b4 | Moved `REFII_TOOL_OUTPUT_DIR` before the tool subdirectories in CMakeLists. Set the pipeline cache's `save_chunk_size_mb=0.25` on desktop (the hard exit skips the final save). Added `BuildHygieneTests`. |
| b5cf038a | Merged main. In the `.agents/setup.sh` conflict we kept ours (`--jobs 8`). |
| e6fc7af9 | Security fixes in `GameElevatedLaunch`. The relay deletes only its own `user://elevated-launch.json`, and never through a reparse point. Arguments and environment are allowlisted (`SanitizeArguments`/`SanitizeEnvironment`). The child's PATH is rebuilt, which also fixes the Path/PATH collision. Tests are in `ElevatedRelayRequestTests`. |
| 19af02d4 | Step 7B perf work, with tests in `PerfAuditTests`. For Fable 2 only, the shader warm-up now draws the code-built FX shaders: the FX_HARD builds, recipe glow and ember process, magic-circle motes and the UI glint quad. Decal misses decode on a worker during play. Fable 2 keeps decal textures across regions (misses dropped, capped at 128, not on low-RAM). `GcFrames` capacity is now 8192. LOD and `loh_compaction_defer_seconds` descriptions corrected. Capabilities: `KeepsDecalTexturesAcrossRegions`, `WarmsEffectPipelines`. |

## Committed in the handover commit: written, but NOT compiled or tested

**Run the build and tests first.** The session ended before these changes were compiled.

### Stage 6 input and UI

1. **Item 5, diagonal right-stick dead zones** (`Engine_StickShaping`).
   - Added a `Shape(..., perAxis)` overload. The right stick encodes each axis's share of the shaped radial travel past the guest's axial deadzone, so `PastGuestDeadzone` recovers that travel exactly.
   - `GameInput.PadState.Merge` uses `perAxis: true` for the right stick. The left stick stays radial, because whether the guest's left deadzone is axial is unverified.
2. **Item 10, stick shaping** (`GameInput.cs`, `Engine_TitleGame`, `Fable2Title.cs`).
   - Guest deadzones now come from `Engine_TitleGame.GuestStickDeadzones`, which is null by default. Fable 2 returns (7849, 8689). Where it is null, the sticks pass through unshaped.
   - **Fable 3 impact:** Fable 3 no longer gets the wrongly calibrated shaping. It has no UI for these settings; they could only be set by editing the config. This needs the user's sign-off.
   - `PadState` gained `RawLeftX/Y` and `RawRightX/Y`, set in `Merge` and folded in `Fold`. `Active` now uses the raw values, so pad drift no longer counts as a person's input.
   - `Fable2Input.PublishMenu` now decodes with `Engine_StickShaping.PastGuestDeadzone`, which is the same math as before but from one source.
   - `gamepad_host_camera`, both deadzone settings and `gamepad_camera_curve` now carry `OwnerTitle: Fable2` in `RuntimeCVarSet.cs`.
3. **Item 6, `g_refused` stuck after Target Lock** (`Fable2/src/vfs/src/hooks/mouse_look.cpp`). A new `g_lock_refused` records a refusal made under a lock. When `!locked`, it clears `g_refused` if the refusal was the lock's. It is also reset on a camera change.
4. **S6-04, pad camera** (`Fable2Input.TurnCameraWithPad`).
   - It is now ineligible under `GameDevMenu.BlocksInput`, `Engine_StatedPause.Latched` or `GameWorld.CoverHeld`.
   - The turn rate is the guest-stated RotateSpeed. The path:
     - `mouse_look.cpp` calls the new `refii_bridge_mouse_look_rotate_speed`, declared in `payload_bridge.h` and implemented in `mouse_look_state.cpp`;
     - that sets snapshot value index 19 (`kMouseLookValues` 19→20);
     - C# reads it as `MouseLookValues` 20, into `MouseLookState.RotateSpeed`, then `GameWorld.MouseLookRotateSpeed`;
     - `Engine_PadHostCamera.Route(..., rotateSpeed, ...)` uses it, falling back to 120 when it is 0.
   - Rebuild the C++ runtime and the Fable 2 payload for this.
5. **S6-08.** `Engine_UiControllerSticksOptions.Commit` calls `GameInput.RereadControlSettings()`.
6. **Item 7, mouse can't reach row 4 in Options > Game** (`Engine_UiScreenLevel.Pointer`). The wheel now walks the cursor on host pages, and on guest pages when the pointer is not over a value row. Added `WheelRow` and `Engine_UiOptionsPending.Rows`.
7. **Item 9, Controls toggling 4↔5 rows.** `Engine_UiOptionsPageModel.RowSlots` keeps the description slot whenever the layout describes and the page is open. `SettingExplanationsTests` was updated to the new required behaviour (the row with no explanation now expects 4).
8. **Item 8, Audio > Speakers description overlapping Cancel** (`Engine_UiOptionsPageView`). If the text still does not fit at the smallest size, it is cut at a word with an ellipsis (`Engine_UiOptionsDescriptionFit.Cut`). Check in game that the Speakers text is still useful; you may prefer moving `DescriptionBottom` or the Audio placements instead.
9. **S6-01** (`GameWindow.cs`).
   - `IsIntelArc` now also matches Iris Xe and plain "Intel(R) Graphics"; tests added in `GameWindowScalingTests`.
   - The mailbox remarks were reworded. How Godot's D3D12 driver presents a mailbox request is unverified, so the settle check now runs on D3D12 too. There it only logs the settled mode.
10. **S6-02/03, Ultra.**
    - `Engine_TickClock.Pin` was orphaned; it is removed. The metrics key `pin` became `marginCapTicks`.
    - Descriptions now say a late step extrapolates up to 0.5 tick (the `Engine_PairPlayhead.Ceiling` carry) before holding.
    - New `SettingMetadata.NeedsRestart(key, before, after)` and `NeedsRestartAt(key, value)`: entering or leaving Ultra needs a restart. `ChangesNeedRestart` and `SettingsPanel` use them.
    - render_thread text in both the cvar and the metadata says Ultra overrides it.
    - `Engine_LowLatency.ModesFor(mobileOs)` hides Ultra in the in-game row on mobile. **Not done:** the launcher's choice list still offers Ultra on Android.
11. **S6-09** (`Engine_OwnWords`). `REFII_DISPLAY_LOW_LATENCY_DESC` now reads "one frame less" in EN/DE/IT/RU. `REFII_DISPLAY_VSYNC_DESC` gained "may tear" for Off in the 10 languages that lacked it. The matching `SettingMetadata` text was updated too.

### Tests still to add for the uncommitted work

- Per-axis `Shape` on a diagonal: each axis is greater than 8689, and `PastGuestDeadzone` round-trips the travel.
- Fable 3 `GuestStickDeadzones` is null.
- `PadState.Active` ignores shaped drift.
- `WheelRow`.
- `Engine_UiOptionsDescriptionFit.Cut`.
- `NeedsRestart("low_latency_mode", "low", "ultra")` is true, and `("standard", "low")` is false.
- `ModesFor(true)` has no Ultra.
- `Engine_PadHostCamera.RateFor`.
- A source test that `mouse_look.cpp` clears `g_refused` via `g_lock_refused` when unlocked.
- Existing suites to check: `StickShapingTests`, `PadHostCameraTests`, `SettingExplanationsTests`, `GameWindowScalingTests`, the Settings/OwnWords suites and `TitleBoundaryTests`.

## Not started (the rest of the user's list)

### Critical/High, D (Stage 3/5)

- **(11) `Engine_SaveSnapshots`.**
  - The line-300 gate `else if (staged is not null)` orphans `failquestsave.bin`.
  - `Stage()` calls `Restore()` outside the try (line 169) and unguarded in the catch (line 232).
  - `File.Copy` is not atomic.
  - `refii_staged.txt` is written without `Flush(true)`.
  - `Engine_RefiiHost` releases `SnapshotLock` before `Stage()`.
- **(12) `Engine_F2ModPackage.TryOpen`.**
  - `indexOffset + 4UL` can wrap around (line 106).
  - `(int)metaLength` cast (line 96).
  - Out-of-range offsets are skipped silently.
  - Entry (offset, size) is not validated against fileLength.
  - The same bugs are in `TryReadMetadata` (lines 192–196).
- **(13) `Engine_TexUploadCache.Load`** leaks its `new Image()` if `SetData` throws.
- **(14) `godot_audio_effect.cpp` `Process()`** loads `mix_rate` twice. Snapshot the ratio and pairs once per step.
- **(15) `guest_access.cpp`.**
  - `CopyGuest` has no null-`out` check.
  - `CopyGuest`, `StoreGuest` and `ForEachGuestPage` don't guard `address + size > 0x100000000`.

### Medium

- **S5-06.** `ModdingPanel.cs`: the worker's `CallDeferred` lacks an `IsInstanceValid(this)` check in `OnEditor`.
- **`audio_state.cpp`.**
  - Replacing a sink in the same context doesn't wait for `crediting == 0`.
  - `RunCredit` has no RAII guard.
  - `SetHostAudioConsumerAttached(false)` writes outside `ring.mutex`.
- **S5-03.**
  - `RuntimeConfig.ReadValues`: `File.ReadLines` file sharing on Windows.
  - `AtomicFile.Write` uses an 8-character GUID, and its catch deletes the temp file even when `CreateNew` collided.
  - None of the 11 callers checks `Ini.Save()`'s return (for example `NativeModConsent.Grant`).
  - `AtomicFile.cs` and `BackgroundWork.cs` have no `.cs.uid`.
- **S3-30.** `Engine_MemoryTier` should use min(procMem, gcMem) on desktop Linux, because of cgroups.
- **`mod_bus.cpp` (S3-13):** the truncation byte.
- **`mod_commands.cpp` (S3-27).**
  - `inventory`: `wrote <= 0` skew.
  - `expressions`: the count is checked before truncation, and the reserve is 2 bytes short.
- **`Engine_UiLoadingStill.cs`:** `Taking = true` and the layer-hiding foreach sit outside the try.
- **Docs.** `.AGENTS` and `.agent/skills/refii-culling/SKILL.md` still require the deleted `Engine_ShadowSkeletons.SetOracleShadowSuppressed`.

### Siblings

- 14 unchecked nested `LoadU32(base, LoadU32(...))` chains in `Fable2/src/vfs/src/hooks/gui_screen_stub_*.cpp`, including `gui_screen_stub_query.cpp:121` `DispatchQuery`.
- `HostBridge.UiAndHud.cs`: `_hudPulserModes`, `_hudTextHashes` and `_hudTextBytes` need `[ThreadStatic]`.
- Allocating FNV-1 duplicates in `Engine_ModSaveFilter.cs:450` and `Engine_SaveHero.cs:233`. Reuse `Engine_EnvironmentTextures.Hash`, or a span-based FNV.
- Non-atomic writers to move onto `AtomicFile`:
  - `Engine_ModLoadOrder.cs`
  - `Engine_ModSaveGate.cs`
  - `Engine_SaveProfiles.cs`
  - `Engine_SaveSidecar.cs`
  - `Engine_SaveStream.cs`

## Open questions to bring to the user

- Fable 3 loses the (miscalibrated) stick shaping. Alternatively, give Fable 3 an override of 9830 in its own title class, which is outside the agreed scope.
- `loh_compaction_defer_seconds` now honestly says it has no effect. Removing the setting would need approval.
- AAA-05 (the Intel Arc LOD strip) stays opt-in only, unchanged. Retest on Arc in 10B.
- WIP-16 stays unwired.
