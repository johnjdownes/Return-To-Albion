# `claude/pensive-lamport-5zy4lo` Review Fixes Log

- **Branch:** `claude/pensive-lamport-5zy4lo`
- **Starting commit:** `e9a3e398` (`Save Test Report: the launcher's own engine logs go in too`)
- **Scope:** Initial branch code review + audit of newer commits `05de130c` and `e9a3e398`.

## Already addressed in `05de130c` / `e9a3e398`
- `rtx_vs_drs` bidirectional adjustment in `Godot/src/launcher/settings/SettingConflictRules.cs`
- `"polished_steel"` handling in `Godot/src/Engine/material/Engine_SurfaceFinish.cs`
- `params.inputs.blended_scale = 0.9f;` for FSR 4 in `tools/godot-engine/engine.patch`
- "Save Test Report" (`TestReport.cs`, `LauncherApp.TestReport.cs`, `TestReportTests.cs`) including launcher engine logs (`launcher/`)
- `MOCK_DUMP` support in `tools/godot-engine/tests/dlss/stand-in/interposer.cpp`

## Verification Status / Environment Constraint
- `tools/godot` on this VM contains Godot `4.7.1`, whereas this branch targets `Godot.NET.Sdk/4.9.0-refii` (configured via `Godot/nuget.config` -> `../tools/godot/GodotSharp/Tools/nupkgs`).
- We do **not** downgrade `.csproj` files or alter `tools/godot`.
- Full `Godot/refii-launcher.csproj` / `Godot/tests/Refii.Tests/Refii.Tests.csproj` compilation and `dotnet test` require the `4.9.0-refii` engine NuGet packages.
- Local verification performed here:
  - `dotnet build tools/build_cache/Refii.BuildCache.csproj`
  - Unified diff integrity validation of `tools/godot-engine/engine.patch` (headers, line counts, sequential offsets)
  - Standalone scratch compile/test verification for pure C# helpers where feasible (without modifying repo `.csproj` files)

---

## Batch 1 — Core RTX Status, FPS Counter, PostFX Safety, Surface Finish & Shader Override
> Status: Done (`f3c19878`) — note: full Godot 4.9-refii compilation not available in this VM.

- [x] `Godot/src/Engine/core/Engine_Rtx.Status.cs`: Match Frame Generation `"on: 2x"` / `"on: 3x"` / `"on: 4x"` with `StartsWith(Running, ...)` and treat FSR 4 `"available"` cleanly instead of claiming FSR 2.2 fallback.
- [x] `Godot/tests/Refii.Tests/Core/EngineRtxTests.cs`: Test `"on: 2x"` (both capped and matching) and FSR 4 `"available"` in `TheReadoutSaysWhatRunsAndWhyNot`.
- [x] `Godot/src/game/GameFpsCounter.cs`: Guard `Shown()` against `ulong` underflow (`now <= _shownAt || frames < _shownFrames`).
- [x] `Godot/src/Engine/Lighting/Engine_PostFxEffect.Layers.cs`: Release `_volShaftsSceneSet` when `rays` turns off and guard against invalid `_volShaftsSceneSet.Set` before binding/dispatching `_volShaftsRaysPipeline`.
- [x] `Godot/src/Engine/material/standard_material_body.gdshaderinc`: Change `if (FABLE_IS_PBR)` to `if (FABLE_IS_PBR && traced_finish != 1)` so explicit `dull` overrides apply to PBR/HD materials too.
- [x] `Godot/src/Engine/material/Engine_SurfaceFinish.cs`: Defer `logs/surfaces.txt` scheduling until `Engine_Rtx.ReflectionsTraced` is active (subscribe to `Engine_Rtx.TracedChanged` once; keep `Of()` returning `found.Finish` whenever `RayTracingBuilt`).
- [x] `Godot/tests/Refii.Tests/Core/EngineRtxTests.cs`: Assert `if (FABLE_IS_PBR && traced_finish != 1)` in `ReflectionsKnowMetalAsTheTexturePackerDoes`.

## Batch 2 — Launcher Conflicts, In-Game Settings UI Sync, Editor Picker, Vendor Offer
> Status: Done (`e7028bb7`)

- [x] `Godot/src/launcher/settings/SettingConflictRules.cs`: Make `rtx_vs_vulkan` bidirectional (matching `rtx_vs_drs`).
- [x] `Godot/tests/Refii.Tests/Launcher/SettingConflictsAndInfoTests.cs`: Test switching `rendering_driver` to `vulkan` with DLSS + Frame Generation enabled, and test `Standing(..., "rendering_driver", ...)`.
- [x] `Godot/src/Engine/ui/Engine_UiSettingsPage.cs`: Sync pending ray tracing preset/member rows in `Changed()` (via pure `SyncRayTracingPending` helper) and update `RayTracingPresets.Current(...)` in `Revert()`.
- [x] `Godot/tests/Refii.Tests/Ui/EngineUiSettingsPageTests.cs`: Test pending row sync for ray tracing preset <-> member rows.
- [x] `Godot/src/launcher/editor/EditorWorkspace.cs`: Extract `PickEditor(...)` to prefer GUI `.exe` over `_console.exe` on Windows (falling back to `_console.exe` only if alone).
- [x] `Godot/tests/Refii.Tests/Launcher/ModdingAndDrawerScopeTests.cs`: Test `PickEditor` Windows GUI vs `_console.exe` precedence.
- [x] `Godot/src/launcher/settings/SettingsPanel.cs` & `README.md`: Offer only AMD FSR files on non-NVIDIA GPUs (keep DLSS first then FSR on NVIDIA).

## Batch 3 — `TestReport.cs` & `interposer.cpp` Fixes
> Status: Done (`e0f11fdb`)

- [x] `Godot/src/launcher/core/TestReport.cs`: Strict UTF-8 decode with Latin-1 fallback for Unicode case-insensitive `WithoutHome`.
- [x] `Godot/src/launcher/core/TestReport.cs`: Preserve start chunk in `ReadEnds` when no `\n` is present.
- [x] `Godot/src/launcher/core/TestReport.cs`: Extract strict `IsTextLog` helper so rotated logs must end with numeric suffix (excluding `.log.dmp`, `.txt.zip`).
- [x] `Godot/src/launcher/core/TestReport.cs`: Make `WithoutDisplayName` case-insensitive with exact key boundary and CRLF preservation.
- [x] `Godot/src/launcher/core/TestReport.cs`: Avoid same-second filename collision in `Write` by appending `-2`, `-3`, etc.
- [x] `Godot/tests/Refii.Tests/Launcher/TestReportTests.cs`: Add unit tests for all 5 `TestReport` fixes.
- [x] `tools/godot-engine/tests/dlss/stand-in/interposer.cpp`: Null-check `hudless` and `o`, unmap/release/null readback buffer in `dumpHudless()`.

## Batch 4 — `tools/godot-engine/engine.patch` & `tests/dlss/main.gd`
> Status: Done (`3abe03b6`)

- [x] `drivers/fidelityfx/fidelityfx.cpp`: Swap `cameraNear`/`cameraFar` for inverted depth, null-check `sdk` in `_destroy_context`, set `status = "on"` unconditionally on `context_create` success, enable `FFX_UPSCALE_ENABLE_DEBUG_CHECKING` in debug/verbose runs.
- [x] `servers/rendering/renderer_rd/effects/rt_scene.cpp`: Return `-1` for cut-out materials with `layer == NONE` and non-empty texture even when `tiles_free` is empty; check `pending_tiles.size() >= TILES_PER_FRAME` before popping `tiles_free` in `_get_tile`.
- [x] `servers/rendering/renderer_rd/effects/dlss.h`, `dlss.cpp`, `forward_clustered/render_forward_clustered.cpp`: Share `TemporalInputs::Textures` when FSR 4 upscaling + DLSS Frame Generation run together.
- [x] `tools/godot-engine/tests/dlss/main.gd`: Toggle `hdr_output_requested` directly while Frame Generation (`2x`) stays active.
- [x] Validate entire `tools/godot-engine/engine.patch` unified diff integrity with Python script (`927 file sections and 3068 hunks; errors: 0`).
- [x] Final verification & summary:
  - `dotnet build tools/build_cache/Refii.BuildCache.csproj` -> succeeded (`0 Warning(s), 0 Error(s)` on `net10.0`).
  - Standalone `net10.0` scratch test (`TreatWarningsAsErrors=true`) compiling and running `Godot/src/launcher/core/TestReport.cs` -> `ALL TESTREPORT CHECKS PASSED` (Unicode case-insensitive home scrubbing, Latin-1 binary fallback preserving raw high bytes, CRLF/case-insensitive `WithoutDisplayName`, no-newline `ReadEnds`, strict numeric rotated-log matching, same-second zip collision suffixing).
  - Full `Godot/refii-launcher.csproj` / `Godot/tests/Refii.Tests/Refii.Tests.csproj` build & GdUnit4 test run and real-GPU engine rebuild/tests still need to be run in an environment with `Godot.NET.Sdk/4.9.0-refii` built (`tools/godot-engine/build.py`).
