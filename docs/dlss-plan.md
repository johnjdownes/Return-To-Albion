# DLSS, Ray Reconstruction, Frame Generation and ray-traced sun shadows

NVIDIA DLSS (upscaling and DLAA), DLSS Ray Reconstruction, DLSS Frame Generation at 2x, 3x and 4x, and sun shadows found by
tracing rays.
Everything is built and switched off by default. **None of it has run on a graphics card yet.** The next step is the
play test below, on Windows with an RTX card.

**For:** Windows x86_64, Direct3D 12, the Modern lighting. **Left out:** DLSS 5 neural rendering (not in NVIDIA's public
download), automatic downloads of newer DLSS versions, Linux, Windows ARM64.

## What there is

| Part | Where | State |
|---|---|---|
| Our engine, and the script that builds it | `tools/godot-engine/` | Built; tested in software |
| Settings, fallback and restart notes | `Godot/src/Engine/core/Engine_Rtx.cs`, the launcher and in-game graphics pages | Built; unit tested |
| NVIDIA's DLLs | The launcher's **Install DLSS Files...** button, beside the Upscaler setting (`DlssFiles.cs`) | Built; unit tested. No package has the DLLs, and without them there is no DLSS choice |

The settings on the graphics page:

| Setting | Values | Needs |
|---|---|---|
| Upscaler: NVIDIA DLSS (`render_scaler = "dlss"`) | Same quality steps as FSR; Native is DLAA | An RTX card |
| Ray Reconstruction (`ray_reconstruction`) | On or off. NVIDIA's trained filter cleans the traced effects and upscales in one step, in place of ours | An RTX card, DLSS, and at least one traced effect |
| Frame Generation (`frame_generation`) | `off`, `2x`, `3x`, `4x`. Limited to what the card reports | RTX 40 for 2x, RTX 50 for 3x and 4x |
| Ray-Traced Sun Shadows (`ray_traced_sun_shadows`) | `off`, `low`, `medium`, `high` | A card with ray tracing, any make |

## Rules

1. **Players who choose none of it get today's behaviour.** Streamline replaces how Godot creates its Direct3D 12
   device, on every graphics card. So it is loaded only when DLSS or Frame Generation was chosen before the launch.
   Turning one on in a running game takes effect at the next launch; after that, changes are immediate.
2. **Only what is used.** The engine loads DLSS, Ray Reconstruction, Frame Generation, Reflex (Frame Generation requires it) and nothing else.
3. **Fall back, never fail.** Without a suitable card, driver or file, the game uses FSR 2.2, draws no extra frames, or
   keeps its shadow maps, and says why in one log line that starts with `[rtx]`.
4. **NVIDIA's files load only from beside the executable, and only with NVIDIA's signature.** They are never committed
   and never packaged: the launcher downloads them from NVIDIA's release page when the player asks.

Known limits: Frame Generation is off in menus, videos, loading screens and split screen. Dynamic
resolution is off with DLSS, with FSR 4 and with Frame Generation. While Frame Generation and HDR output are both on, the
screen gets HDR10 in place of the wider format Windows prefers, because Frame Generation takes nothing else. The Classic lighting keeps its own shadows.
While Ray Reconstruction runs, the post effects (bloom, depth of field, sun rays, colours, tone mapping) are drawn after the
upscaler, because it needs the light as it is before them. `post_effects_after_upscaling` in the launcher's advanced settings
does the same for DLSS, FSR 4, FSR 2 and TAA. It is off by default until it has been seen on a card: those effects then read a
depth picture that is smaller than the screen and moves a little every frame.
With Vulkan, DLSS, FSR 4 and Frame Generation do not run; ray tracing does. The settings pages warn about that.

## Make a package to test

1. Build our engine, or use one that is already built, and set `REFII_GODOT_ENGINE_DIR` to its folder.
   `tools/godot-engine/README.md` has the steps.
2. Configure and build:

   ```powershell
   cmake --preset win-amd64-release-netplay
   cmake --build --preset win-amd64-release-netplay
   ```
3. Start the launcher, open Settings > Display and press **Install DLSS Files...** beside Upscaler. It downloads NVIDIA's
   ten DLLs (58 MB, each checked against a fixed hash) and puts them beside the game. Delete them to undo it.
4. In Windows, turn on Settings > System > Display > Graphics > Hardware-accelerated GPU scheduling. Frame Generation
   needs it.

## The play test

Change one thing at a time. Restart the game after turning a setting on for the first time.

| Step | Settings | Look at |
|---|---|---|
| 1 | All three off | The game looks and runs as in a normal package. Nothing else is worth testing until it does |
| 2 | Upscaler: DLSS, Quality | Log says DLSS is on. Compare with FSR 2.2 Quality: frame time, sharpness, shimmer |
| 3 | DLSS, Native (DLAA) | Compare with TAA |
| 4 | DLSS; turn the camera fast, run, roll, swing a sword | Ghost trails on the hero and enemies |
| 5 | DLSS; spells, fire, rain, fog, trees, hair, water | Smearing and flicker: particles have no motion vectors, so DLSS is told where they are and to trust them less there |
| 6 | DLSS; cutscene cuts, fast travel, doors | A flash of the previous picture |
| 7 | Frame Generation 2x, then 3x, then 4x | The frame counter shows both rates, such as "60 (240)". Interface text stays still and sharp |
| 8 | Frame Generation; open and close menus, resize, alt-tab | It pauses and comes back; no crash |
| 9 | Ray-Traced Sun Shadows, each quality | Hero, trees and buildings cast shadows that match their shape. Check foliage, and frame time |
| 10 | Everything on, for half an hour | Crashes, memory growing |
| 11 | Split screen, photo mode | Falls back as the limits above say |
| 12 | HDR output, then Frame Generation with it, switched on and off | Brightness and colours stay the same; menus are not too bright or grey |
| 13 | DLSS and Ray Tracing on; then Ray Reconstruction on and off | Noise and smearing in reflections, corners, lamp and sun shadows, still and in motion; sharpness; frame time |
| 14 | `post_effects_after_upscaling` with DLSS, on and off | Halos and flicker around bright lights; shimmer at the edges of depth of field and sun rays; brightness stays the same |
| 15 | Upscaler: FSR 4, after **Install FSR 4 Files...** | The readout names the version. A GeForce gets FSR 3.1: compare with DLSS and FSR 2.2 |

The **Compare...** button beside Ray Tracing in the launcher's settings measures all of it at once: it flies the benchmark's route without ray
tracing, with each effect alone and with all of them, plus DLSS and Frame Generation if they are chosen, and writes one table
to `benchmarks/`. That takes about 10 minutes (13 with DLSS and Frame Generation), and no setting is changed. For proof on screen that frames are generated, NVIDIA's indicator can be turned on
in the registry: `HKLM\SOFTWARE\NVIDIA Corporation\Global\NGXCore`, dword `DLSSG_IndicatorText` = 2.

If something does not run, the detailed performance readout (F5) says why, and so does the log line that starts with `[rtx]`.

## Keep it or drop it

- **Off:** frame time no worse than in the last release on the official Godot 4.7.1, and no new crashes. If this fails, nothing ships.
- **DLSS:** at the same quality step, frame time within 5% of FSR 2.2's or better, and you prefer its picture in at least
  7 of 10 side-by-side scenes without knowing which is which.
- **Ray Reconstruction:** less noise or smearing than our own filters in most scenes, at a cost you would accept.
- **Post effects after upscaling:** no new shimmer, and the same or fewer halos. Then it can become the default.
- **Frame Generation:** you would leave it on, with a drawn rate of at least 50 to 60.
- **Ray-traced sun shadows:** clearly better than the shadow maps at a cost you would accept.

## Risks

| Risk | What to do |
|---|---|
| The post effects tone-map the picture before upscaling, while DLSS is told it gets HDR light. This may flicker or show halos | Look for it in steps 2 to 5, then try `post_effects_after_upscaling` (step 14) |
| With Streamline loaded, Godot skips its newer Direct3D 12 device setup (the Agility SDK) | Step 10 |
| Every Godot update means moving our changes | The engine's README has the steps, and each part has its own test |
| The engine is a development version of Godot with many changes nobody has tried together | Steps 1 and 10 |

## Ray tracing beyond the sun

The other effects are built too: ambient occlusion, lamp shadows, reflections, water reflections, bounced light, and exact
shadows through leaves. `godot-engine-plan.md` has their state and what to look at on a real card.
