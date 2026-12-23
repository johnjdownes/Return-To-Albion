# DLSS upscaling: the plan

NVIDIA DLSS Super Resolution as an optional upscaler beside FSR 2.2, for players with an RTX card. This is a
prototype first: it ships only if it clearly beats FSR 2.2 (see "Keep it or drop it"). Nothing here is built yet.

**In scope:** DLSS upscaling and DLAA (the same model at 100%), Fable 2, Windows x86_64, Direct3D 12.
**Out of scope:** DLSS 5 neural rendering, Frame Generation, Ray Reconstruction, Reflex, Linux, Windows ARM64.
Ray tracing is a separate piece of work; what is known about it is at the end.

## What was checked (22 Dec 2026)

| Finding | Where it comes from |
|---|---|
| Stock Godot has no DLSS, and an add-on cannot supply it: the upscaling step is a fixed list inside the renderer. The engine itself must be patched | Godot 4.7.1 and 4.8 source |
| NVIDIA's Godot fork has working DLSS code for Direct3D 12. It is based on 4.8-dev | `NVIDIA-RTX/godot`, branch `nvidia-pt-dlss`, commit `49a825d` on top of `9b854be` |
| Of the 20 files and folders its DLSS code touches, 18 apply to 4.7.1 unchanged. `render_forward_clustered.cpp` and `rendering_device_commons.h` need merging by hand. This is a patch check only: nothing has been compiled | `git apply --check` against `4.7.1-stable` |
| The public Streamline 2.14.16 download has the DLSS files. It does not have the DLSS 5 ones | Contents of the release zip |
| The game already produces what DLSS needs (jitter, depth, motion vectors), because FSR 2.2 uses the same inputs | `GameWindowSettings.cs`, `render_forward_clustered.cpp` |

## Rules for the prototype

1. **Players who do not choose DLSS get today's behaviour.** Streamline replaces how Godot creates its Direct3D 12
   device, on every graphics card. So it is loaded only when DLSS is the chosen upscaler, and the choice takes effect
   at the next launch.
2. **DLSS only.** NVIDIA's code also starts Frame Generation, Reflex, Ray Reconstruction and automatic model downloads.
   The patch leaves all of these out.
3. **Fall back, never fail.** No RTX card, an old driver or missing files means FSR 2.2 and one line in the log.
4. **No public release until the licence questions below are answered.**

## Stage 1: an engine that can do DLSS

The desktop uses Godot's official binaries. Only the Windows export template changes; the official editor still does
the export, as with the Android templates.

- Add `0002-dlss-super-resolution.diff` to `tools/windows/godot-patches/`, which has the ray tracing patch, a `README.md` and
  `build-templates.py`. Record the source commit above in the README.
- Take from the fork: `drivers/streamline`, `effects/dlss.*`, `motion_vector_decode.glsl`, the `SCALING_3D_MODE_DLSS`
  value (6), and the hooks in the viewport, render buffers, `main.cpp`, the Direct3D 12 driver and
  `render_forward_clustered.cpp`. Leave out path tracing, Aftermath, PIX markers and the crash handler changes.
- Change NVIDIA's code in these places:
  - `StreamlineContext::initialize` loads only `kFeatureDLSS` and drops `eAllowOTA` and `eLoadDownloadedPlugins`.
  - It uses the fork's own application id (`0x90d07004`). Find out which id this project should use.
  - `load_functions` loads `sl.interposer.dll` by bare name. Load it by full path from beside the executable, after
    `sl::security::verifyEmbeddedSignature`, so a planted DLL is not picked up.
  - A new project setting, `rendering/streamline/enabled` (default off), gates all of it.
  - `reset_accumulation` is fixed to false. Add a per-viewport "start history over" call for camera cuts.
- Build with `platform=windows arch=x86_64 target=template_release module_mono_enabled=yes production=yes d3d12=yes`
  in a GitHub Actions job on a Windows runner, triggered by a push to the prototype branch.
- `refii_fetch_godot.cmake` gets an optional path to the patched template. Unset, the build is exactly today's.

**Done when:** the game runs on the patched engine with DLSS off and looks and performs as it does now.
**Check first:** C# talks to the engine through the official 4.7.1 bindings. The new mode is passed as
`(Viewport.Scaling3DModeEnum)6` and the `Streamline` object is reached by name, so no bindings are regenerated. If this
fails, the job must also build the C# assemblies, and the plan needs another look.

## Stage 2: DLSS on screen

- `GameWindowSettings`: accept `render_scaler = "dlss"` in `ResolveRoot3DQuality`, `RenderScale`, `TemporalInWorld` and
  `ResolveTextureMipmapBias`. It counts as temporal, so TAA, MSAA, FXAA and SMAA are off with it, as with FSR 2.2.
- One helper decides whether DLSS is available: Windows, Direct3D 12, the `Streamline` object exists and reports DLSS.
  Otherwise the mode resolves to FSR 2.2. Value 6 is never sent to a stock engine, which rejects it.
- `GameChildProcess.BuildRendererSettingsContent` writes `rendering/streamline/enabled` when DLSS is chosen.
- `Engine_TemporalHistoryEffect.Drop`: DLSS uses the new history call. FSR 2.2 keeps its present workaround.
- `StagePackageCommand` puts `sl.interposer.dll`, `sl.common.dll`, `sl.dlss.dll` and `nvngx_dlss.dll` (about 61 MB) beside
  the executable, from a download pinned by SHA-256. They are never committed. Off by default.

**Done when:** DLSS shows in the log and on screen in single player and split screen, with HDR on and off.

## Stage 3: settings

- `render_scaler` gains `dlss|NVIDIA DLSS`. It needs a restart; changing between the other upscalers stays immediate.
- Reuse `fsr_quality`, shown as "Upscaler Quality", rather than add a second setting. With DLSS, Native is DLAA and Ultra
  Quality is hidden. FSR Sharpness is hidden too.
- `SettingConflictRules`: DLSS against TAA, MSAA, FXAA/SMAA, scales over 100%, Vulkan, and dynamic resolution (not
  combined in the prototype, because each scale change rebuilds the history).
- `render_scaler` is also on the in-game graphics page, so its new words are needed in all 13 languages.
- Tests: `GameWindowScalingTests`, `SettingConflictsAndInfoTests`, the launch settings, packaging, and the fallback on a
  stock engine.

## Stage 4: test on an RTX PC

The cloud machine has no graphics card, so everything here is a play test. Use the built-in benchmark for numbers.

| Compare | Look at |
|---|---|
| DLSS Quality against FSR 2.2 Quality; DLAA against TAA, both at native | Frame time, sharpness, shimmer |
| Fast camera turns, running, sword swings, rolling | Ghost trails on the hero and enemies |
| Spells, fire, the halo, rain, fog | Smearing: particles have no motion vectors |
| Trees, grass, hair, fur, fences, water | Flicker and crawling edges |
| Cutscene cuts, fast travel, doors, loading | A flash of the previous picture |
| Split screen, HDR, resizing, alt-tab, photo mode | Crashes, wrong size, wrong brightness |
| A PC with an AMD or Intel card | Falls back to FSR 2.2; nothing else changed |

## Keep it or drop it

Keep it only if all of these hold:

- At the same quality step, its frame time is within 5% of FSR 2.2's, or better.
- You prefer the DLSS picture in at least 7 of 10 side-by-side scenes without knowing which is which.
- With DLSS off, frame time is within 1% of the official engine, with no new crashes.

## Risks

| Risk | What to do |
|---|---|
| The post effects tone-map the picture before upscaling. DLSS is told it gets HDR light, which may cause flicker or halos | Test both of DLSS's colour settings in stage 2. Moving the tone map after the upscaler is a much larger change; stop and decide if it is needed |
| With Streamline loaded, Godot skips its newer Direct3D 12 device setup (the Agility SDK) | Log which runtime loads; check shader compilation and stability early in stage 1 |
| Every Godot update means re-merging the patch | The patch is small and separate. Drop it if Godot adds DLSS |
| NVIDIA's code is new and changes often | Pin the commit and the Streamline version |

## Licence questions, before any public build

This is a reading of the terms, not legal advice.

- NVIDIA requires its marks on the splash screen, in the about box and in the credits.
- NVIDIA forbids any use that would put its SDK under an open-source licence. The recompiler library contains GPL code
  (the binutils disassembler). It is a separate library; confirm that this separation is enough.
- NVIDIA must be told before a commercial release. Confirm whether a free release needs anything.

## Ray tracing on Direct3D 12

- **State:** not in Godot 4.7.1, 4.8 or the 4.9 development code of 22 Dec 2026. No date was found.
- **Pull request godotengine/godot#118654** ("Implement raytracing in D3D12 driver") adds it. Its latest version dates from
  April 2026, and ray queries, the part the game would use first, could not compile in it.
- **Our version is in `tools/windows/godot-patches/`:** moved to 4.7.1, with that and other faults fixed, and its shader
  compiler (Mesa) built from source. Its test passes in software on Linux; it still has to run on an RTX card.
- **Vulkan:** ray tracing works on the stock engine there, and the launcher already offers Vulkan. Windows then has no HDR,
  because Godot switches it off for all cards over a fault on some systems with integrated graphics. A patched engine
  could switch it back on; that is untested.
- **What to trace:** not the whole picture. Much of the game's lighting is baked and written as `EMISSION`, which a path
  tracer reads as a light source. Start with sun shadows or ambient occlusion, which leave the baked light alone.
- **When:** after stage 1, since both need the same patched engine build. It is a separate trial with its own go-ahead.
