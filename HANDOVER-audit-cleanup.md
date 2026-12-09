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
- **Shared code (changed during Step 8B).** If a change is in code Fable 3 or Android also use, make it for every title and platform: no title switch, no variant. This replaced the older rule (an `Engine_TitleGame` capability, off by default, on in `Fable2Title.cs`) from Step 8 item 7 on. Items 1 and 2 of Step 8 were done under the old rule and are still Fable 2 only; whether to open them up is an open question. `TitleBoundaryTests` still forbids `Refii.Titles.*` in shared code.
- **WIP features.** Never delete one without the user's approval.
- **Tests.**
  - Never skip, disable or quarantine a test.
  - Two failures are known and must not be "fixed" by skipping:
    - `AndroidLogBundleTests.TestAnUnreadableSaveFileFailsTheExportAndLeavesNothing` always fails when run as root.
    - `HudMeterInterpolationTests.PolledMeterGlidesAcross15HzIntervalWithoutFreezing` is wall-clock flaky.
    - Lua-compile suites (`CoopLuaSaveSafeTests`, `Fable3SaveCompatLuaTests`) need `refii-luac32` under `out/build/*/tools/`. Without a CMake build, compile it directly: `clang++ -std=c++23 -O2 -w -I Fable2/src/lua/src/tools/luadec -I Fable2/src/lua/thirdparty/lua512/src Fable2/src/lua/src/tools/luadec/{luac32_main,luadec_chunk,luadec,luadec_oracle}.cpp -o out/build/local/tools/refii-luac32`.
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
- **Broad test filters match nothing** without a Godot binary in `tools/godot`. Run one suite per filter (`FullyQualifiedName~.ClassName.`). The sweep script used for this branch runs every `[TestSuite]` class that way, four at a time.
- **C++ without the full build.** The runtime test (`refii_p0_runtime_test`) needs the rexglue build. The new runtime tests here were also run standalone: compile the test functions with `audio_state.cpp` or `mod_bus.cpp` and a stub `rex/logging.h` that defines `REXLOG_*` as no-ops. Each was also checked to fail against the previous code.
- **Static initializers.** Ones that call Godot natives crash the test host; wrap them in `Lazy<>`.

## Status: the whole list is done

Every item from the user's list is fixed, committed and pushed on `audit-cleanup`. Nothing below is still uncommitted.

| Commit | What |
|---|---|
| d68766b4 | `REFII_TOOL_OUTPUT_DIR` before the tool subdirectories; desktop pipeline cache `save_chunk_size_mb=0.25`; `BuildHygieneTests`. |
| b5cf038a | Merged main (kept our `.agents/setup.sh`, `--jobs 8`). |
| e6fc7af9 | Security: `GameElevatedLaunch` deletes only its own request file, never through a reparse point; arguments and environment allowlisted; the child's PATH is rebuilt (fixes the Path/PATH collision). `ElevatedRelayRequestTests`. |
| 19af02d4 | Step 7B perf (FX shader warm-up, worker decal decode, decal textures kept across regions, `GcFrames` 8192, descriptions). `PerfAuditTests`. |
| 9a601ffb | Stage 6 input and UI (items 5–10, S6-01/02/03/04/08/09). Details below. |
| 0692445f | Stage 6 tests (`Stage6RegressionTests`, 10). Item 11 `Engine_SaveSnapshots` (whole marker, restore inside the try, durable copies, lock held across `Stage`). Item 12 `Engine_F2ModPackage` bounds (`F2ModPackageBoundsTests`). |
| 5c65e0d6 | Item 13 `Engine_TexUploadCache.Load` disposes on a `SetData` throw. Item 14 `godot_audio_effect.cpp` snapshots pairs and ratio once per step. Item 15 `GuestRangeFits`; `ForEachGuestPage` zero-fills past 4 GiB; `CopyGuest`/`StoreGuest` reject null and out-of-range. |
| e5c1e3ed | `audio_state.cpp`: any sink change waits for in-flight credits; `RunCredit` releases from a guard; consumer flag set under the ring lock. Runtime test added. |
| 9b252915 | S5-03: `AtomicFile` full GUID and deletes only its own temporary; `RuntimeConfig` reads with ReadWrite/Delete sharing; every `Ini.Save()` result handled (`NativeModConsent.Grant` returns bool and the Modding panel reports a failed save; game path and selected title log it); `.uid` for `AtomicFile.cs` and `BackgroundWork.cs`. |
| a59474f7 | S5-06 Modding panel editor reports only while the panel is valid. S3-30 memory tier and headroom take min(/proc/meminfo, GC) on desktop Linux. |
| 2cfda04e | `mod_bus.cpp` truncated answers drop the `'\0'` (runtime test). `mod_commands.cpp` inventory keeps counting `total` and pages a cut entry; expressions counts only whole entries. `Engine_UiLoadingStill` hides layers inside the try. `.AGENTS` and the culling skill name `SetOracleCullVisibility`. |
| 757f1505 | Siblings: `LoadVia` on all 14 nested GUI stub chains; `[ThreadStatic]` HUD scratch; FNV-1 copies use `Engine_GameHash.Fnv1`; the five save/mod writers go through `AtomicFile`, which now sweeps its target's temporaries older than 10 minutes. |
| 50597b99 | Level caches call `Engine_ModernDecals.ClearTextures()` explicitly when decal textures are not kept (found by the full sweep; behaviour unchanged). |
| de1c0f76 | S5-05: a failed title-update install deletes each partial file on its own, so one locked file does not stop the cleanup. |
| ccc80639 | S6-05: `Engine_UiNavigationClock.Tick` ignores negative, NaN and infinite deltas (new test fails on the old code). |
| ccc4d2e3 | `SwfCacheTests` reads the deflated round trip with `ReadExactly`. |

The last three close follow-ups that the tracker sheet listed as "running in 6C" but that were not on the original list.

### Tracker sheet

The Google tracker has a **Step 6C Bug Fixes** tab (S6C-01 to S6C-28) and a **Manual Test Log** tab (T-01 to T-34: every check that needs the game, hardware, Windows, a Godot binary or the rexglue build). The Execution Checklist marks 6C, 7A and 7B Done. Fill in the test log's Result, Tester and Date as checks are run.

### Test state at handover

Full per-suite sweep, 661 `[TestSuite]` classes, four at a time:
- 614 pass.
- 4 failed; none is open: the root-user `AndroidLogBundleTests` case, the flaky `HudMeterInterpolationTests` case, `CoopLuaSaveSafeTests` (no `refii-luac32`, passes once built), and `P5CacheLeaksAndModeBoundaryTests` (fixed in 50597b99, passes).
- 40 suites match no tests because they hold `[RequireGodotRuntime]` cases and there is no Godot binary here. Among them `TexUploadCacheTests` (item 13) and `MemoryHygieneTests`: run them where Godot is installed.
- 3 entries are helper classes (`Base`, `Derived`, `Holder` in `Engine_JsonTests.cs`), not suites.

### Stage 6 details worth knowing

- **Sticks.** `Engine_TitleGame.GuestStickDeadzones` is null by default; Fable 2 returns (7849, 8689). The right stick is shaped per axis, the left stays radial. `PadState.Active` uses raw values, so drift is not input. The four stick settings carry `OwnerTitle: Fable2`.
- **Mouse look.** `g_lock_refused` clears a lock's refusal when unlocked or on a camera change. The pad camera turns at the guest's RotateSpeed (snapshot index 19, `kMouseLookValues` 20): **rebuild the C++ runtime and the Fable 2 payload.**
- **Options UI.** Wheel walks rows on host pages and on guest pages off a value row; the Controls page keeps its description slot; a description that cannot fit is cut at a word with an ellipsis.
- **Display.** `IsIntelArc` covers Iris Xe and "Intel(R) Graphics"; the vsync settle check also logs on D3D12; Ultra needs a restart (`SettingMetadata.NeedsRestart`) and is hidden in game on mobile; `Engine_TickClock.Pin` removed (metrics key `marginCapTicks`).

## Needs checking in game or on hardware

- Audio > Speakers description: the cut text is still useful, or move `DescriptionBottom` instead.
- Pad camera turn rate against the original at several RotateSpeed values.
- D3D12 vsync: what the settle log reports for a mailbox request.
- Intel Arc / Iris Xe detection on real hardware.

## Not done, by choice

- The launcher's low-latency choice list still offers Ultra on Android (Android is out of scope).
- Memory tier on desktop Linux now follows cgroup limits for every title, Fable 3 included. It is a platform fix, not a title behaviour, so it is not gated.

## Open questions to bring to the user

- Fable 3 loses the (miscalibrated) stick shaping. Alternatively, give Fable 3 an override of 9830 in its own title class, which is outside the agreed scope.
- `loh_compaction_defer_seconds` now honestly says it has no effect. Removing the setting would need approval.
- AAA-05 (the Intel Arc LOD strip) stays opt-in only, unchanged. Retest on Arc in 10B.
- WIP-16 stays unwired.

## Step 8B (branch `ccr-fd2e926e-9lwuks`, from `audit-cleanup` at 693f8ec6)

8B is closed. Each item's status is on the tracker's "Step 8 Graphics Audit" tab. Its last row lists everything left, from Step 8 and from earlier steps.

- **Commits:** 80f10972, 94e9f4ba, 88bd8f7d, ca34103b, 6e08bd10, 19a324de, f61944ad, 8d3c0b34, 217b0111, 0409ae37, 8a90c05d.
- **Done:** items 1, 2 (with Toksvig), 3, 4, 6, 7, 8, 10, 11, and warm-up W-1 to W-7.
- **Partly done:**
  - 15: BC7 is used for packed ORM maps on desktop (`Engine_Bc7Encoder`, modes 5 and 6). Colour maps are not done.
  - 16: reviewed. The launcher model UI and the `REFII_BUILD_UPSCALER` packaging decision are the user's call.
- **Deferred** (each needs a GPU, the game, a probe or a check by eye): 5, 9, 12 to 14, 17 to 23, and W-8.
  - Item 17 (POM) waits for item 5's sign probe (T-39).
- **Presets:** FSR 2 stays opt-in on every preset, so High and Ultra use TAA. Preset revision is 32.
- **Godot binary:** Godot 4.7.1 .NET can run in the cloud container.
  - With `GODOT_BIN` set and `REFII_NO_BUILD_CACHE=1`, the 40 `[RequireGodotRuntime]` suites run: 390 of 390 pass.
  - `res://debug/shader_check.tscn` runs under xvfb with lavapipe (`VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json`): 0 failed.
  - `anim_timing_lab.tscn` runs headless.
- **Test gate:** 4,484 of 4,491 pass. The 7 failures are environmental:
  - `AndroidLogBundleTests` (fails as root)
  - 5 Lua tests (no `refii-luac32`)
  - `RuntimeCVarOwnerTests.ANativeCVarIsOwnedWhereItIsDefined`
