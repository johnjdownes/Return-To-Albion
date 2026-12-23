# DLSS, Frame Generation and ray-traced sun shadows

NVIDIA DLSS (upscaling and DLAA), DLSS Frame Generation at 2x, 3x and 4x, and sun shadows found by tracing rays.
Everything is built and switched off by default. **None of it has run on a graphics card yet.** The next step is the
play test below, on Windows with an RTX card.

**For:** Windows x86_64, Direct3D 12, the Modern lighting. **Left out:** DLSS 5 neural rendering (not in NVIDIA's public
download), Ray Reconstruction, automatic downloads of newer DLSS versions, Linux, Windows ARM64.

## What there is

| Part | Where | State |
|---|---|---|
| Engine patches for Godot 4.7.1 and the script that builds the Windows template | `tools/windows/godot-patches/` | Built; tested in software. With everything off, its picture is identical to stock Godot's |
| Settings, fallback and restart notes | `Godot/src/Engine/core/Engine_Rtx.cs`, the launcher and in-game graphics pages | Built; unit tested |
| Packaging with the patched template and NVIDIA's DLLs | CMake option `REFII_RTX_TEMPLATE` | Built; the launcher runs on it under Wine. No complete Windows package made yet |
| A normal build | Official template | Unchanged: no DLSS choice, no extra files |

The three settings on the graphics page:

| Setting | Values | Needs |
|---|---|---|
| Upscaler: NVIDIA DLSS (`render_scaler = "dlss"`) | Same quality steps as FSR; Native is DLAA | An RTX card |
| Frame Generation (`frame_generation`) | `off`, `2x`, `3x`, `4x`. Limited to what the card reports | RTX 40 for 2x, RTX 50 for 3x and 4x |
| Ray-Traced Sun Shadows (`ray_traced_sun_shadows`) | `off`, `low`, `medium`, `high` | A card with ray tracing, any make |

## Rules

1. **Players who choose none of it get today's behaviour.** Streamline replaces how Godot creates its Direct3D 12
   device, on every graphics card. So it is loaded only when DLSS or Frame Generation was chosen before the launch.
   Turning one on in a running game takes effect at the next launch; after that, changes are immediate.
2. **Only what is used.** The engine loads DLSS, Frame Generation, Reflex (Frame Generation requires it) and nothing else.
3. **Fall back, never fail.** Without a suitable card, driver or file, the game uses FSR 2.2, draws no extra frames, or
   keeps its shadow maps, and says why in one log line that starts with `[rtx]`.
4. **NVIDIA's files load only from beside the executable, and only with NVIDIA's signature.** They are never committed.
5. **No public release until the licence questions below are answered.**

Known limits: Frame Generation is off in menus, videos, loading screens and split screen, and with HDR output. Dynamic
resolution is off with DLSS and with Frame Generation. The Classic lighting keeps its own shadows.
With Vulkan none of the three runs. The launcher warns about that; the in-game page only says to restart.

## Make a package to test

1. Build the patched template, or use one that is already built. `tools/windows/godot-patches/README.md` has the steps.
2. Configure and build with its path:

   ```powershell
   cmake --preset win-amd64-release-netplay -DREFII_RTX_TEMPLATE=C:/path/to/windows_release_x86_64.exe
   cmake --build --preset win-amd64-release-netplay
   ```

   This downloads NVIDIA's files (276 MB, checked against a fixed hash) and puts eight DLLs beside the game. The zip's name ends in `-rtx`, so it cannot be
   mistaken for the ordinary one.
3. In Windows, turn on Settings > System > Display > Graphics > Hardware-accelerated GPU scheduling. Frame Generation
   needs it.

To go back to a normal package, configure again with `-DREFII_RTX_TEMPLATE=`.

## The play test

Change one thing at a time. Restart the game after turning a setting on for the first time.

| Step | Settings | Look at |
|---|---|---|
| 1 | All three off | The game looks and runs as in a normal package. Nothing else is worth testing until it does |
| 2 | Upscaler: DLSS, Quality | Log says DLSS is on. Compare with FSR 2.2 Quality: frame time, sharpness, shimmer |
| 3 | DLSS, Native (DLAA) | Compare with TAA |
| 4 | DLSS; turn the camera fast, run, roll, swing a sword | Ghost trails on the hero and enemies |
| 5 | DLSS; spells, fire, rain, fog, trees, hair, water | Smearing and flicker: particles have no motion vectors |
| 6 | DLSS; cutscene cuts, fast travel, doors | A flash of the previous picture |
| 7 | Frame Generation 2x, then 3x, then 4x | The frame counter shows both rates, such as "60 (240)". Interface text stays still and sharp |
| 8 | Frame Generation; open and close menus, resize, alt-tab | It pauses and comes back; no crash |
| 9 | Ray-Traced Sun Shadows, each quality | Hero, trees and buildings cast shadows that match their shape. Check foliage, and frame time |
| 10 | Everything on, for half an hour | Crashes, memory growing |
| 11 | Split screen, HDR output, photo mode | Falls back as the limits above say; no wrong brightness |

Use the built-in benchmark for numbers. For proof on screen that frames are generated, NVIDIA's indicator can be turned on
in the registry: `HKLM\SOFTWARE\NVIDIA Corporation\Global\NGXCore`, dword `DLSSG_IndicatorText` = 2.

If something does not run, the log line that starts with `[rtx]` says why.

## Keep it or drop it

- **Off:** frame time within 1% of the official engine, and no new crashes. If this fails, nothing ships.
- **DLSS:** at the same quality step, frame time within 5% of FSR 2.2's or better, and you prefer its picture in at least
  7 of 10 side-by-side scenes without knowing which is which.
- **Frame Generation:** you would leave it on, with a drawn rate of at least 50 to 60.
- **Ray-traced sun shadows:** clearly better than the shadow maps at a cost you would accept.

## Risks

| Risk | What to do |
|---|---|
| The post effects tone-map the picture before upscaling, while DLSS is told it gets HDR light. This may flicker or show halos | Look for it in steps 2 to 5. Moving the tone map after the upscaler is a much larger change; stop and decide |
| With Streamline loaded, Godot skips its newer Direct3D 12 device setup (the Agility SDK) | Step 10 |
| Every Godot update means moving the patches | They are separate files with their own tests. Drop DLSS or ray tracing from them once Godot has it |
| The template was built with MinGW, the official one too, but on another machine with another compiler version | Step 1 |

## Licence questions, before any public build

This is a reading of the terms, not legal advice.

- NVIDIA requires its marks on the splash screen, in the about box and in the credits. These are not in the game yet.
- NVIDIA forbids any use that would put its SDK under an open-source licence. The recompiler library contains GPL code
  (the binutils disassembler). It is a separate library; confirm that this separation is enough.
- NVIDIA must be told before a commercial release. Confirm whether a free release needs anything.
- Streamline asks each application to identify itself. The patch sends its own project id; ask NVIDIA whether a
  registered application id is needed.

## Ray tracing beyond the sun

- **Godot itself:** Direct3D 12 ray tracing was not in Godot 4.7.1, 4.8 or the 4.9 development code of 22 Dec 2026.
  godotengine/godot#118654 would add it; our patch is that work with its faults fixed.
- **What to trace next:** not the whole picture. Much of the game's lighting is baked and written as `EMISSION`, which a path
  tracer reads as a light source. Ambient occlusion leaves the baked light alone, so it is the next candidate.
