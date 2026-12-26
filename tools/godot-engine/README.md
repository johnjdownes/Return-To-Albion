# Our Godot engine

The game runs on its own build of Godot: the 4.9 development code of 22 December 2026 (`1d0a6fe97e`), with our changes and
207 community changes that Godot had not merged yet. Everything new that changes the picture is off until a project
setting turns it on.

| File | What it is |
|---|---|
| `engine.patch` | Every change to Godot, as one patch on the pinned commit |
| `MERGED.md` | The community changes in it, with their authors |
| `mesa/` | Changes to the shader compiler of the Direct3D 12 driver |
| `build.py` | Builds the editor, export templates and C# packages. Its header lists what it needs |
| `tests/` | Test projects for what we added |

## Building it

```
python tools/godot-engine/build.py --work <folder for sources, 25 GB> --out <folder for the result>
```

Set `REFII_GODOT_ENGINE_DIR` to the `--out` folder, in the environment or as a CMake option, and build the game as usual.
`--quick` leaves out link-time optimisation, for trying a change. `--tracy <Tracy's source folder>` builds in the Tracy
profiler.

The `Engine` workflow on GitHub builds all four platforms and drafts a release. The game's own builds download that
release; its address and hashes go into `cmake/refii_fetch_godot.cmake`.

## What we added

### Ray tracing

It needs a card with ray tracing, any make, and Vulkan or Direct3D 12. `rendering/ray_tracing/enabled` is read at launch;
the rest can change at any time. Without a suitable card the ordinary effects are used, and `status` says why.

| Setting under `rendering/ray_tracing/` | What it does |
|---|---|
| `ambient_occlusion/quality` | Darkens corners and creases, in place of SSAO |
| `lamp_shadows/quality` | Shadows of the most important omni and spot lights near the camera |
| `reflections/quality` | Reflections that also show what is off screen, in place of SSR |
| `bounced_light/quality` | Light from one surface onto another, in place of SDFGI, VoxelGI and SSIL |
| `leaf_shadows` | Exact sunlight through leaves and fences |
| `shader_rays` | `trace_light(origin, direction, max_distance)` in spatial shaders, `trace_veil(origin, direction, max_distance)` for what is see-through on the way (`rgb` is the light it adds, `a` how much of what is behind comes through; `trace_glow()` is its `rgb`), and `RenderSceneBuffersRD.get_ray_tracing_scene()` for compositor effects |
| `distance`, `bias` | How far from the camera rays see, and how far they start from a surface |

Quality is 0 (off) to 3. Sun shadows have their own settings, under
`rendering/lights_and_shadows/directional_shadow/ray_traced/`: `enabled`, `quality`, `sun_angle_degrees`, `bias`, `status`.

Reflections follow what they show, not the surface, so they stay sharp while the camera moves. The rougher the surface, the
wider the search in the last frame. Above a roughness of 0.7 the ordinary reflections take over. What the effects keep between
frames is counted per effect, about 190 bytes a pixel with all of them at Medium or High; it follows the size the scene is
drawn at, not the window's.

A material tells rays about itself by the names of its uniforms:

| Uniform | Meaning |
|---|---|
| `ray_traced_albedo`, `ray_traced_albedo_texture` | The colour a ray sees |
| `ray_traced_cutout` | The surface has holes |
| `ray_traced_rest_pose` | Its vertex shader's movement can be ignored |
| `ray_traced_exact_pose` | Its vertex shader's movement matters |
| `ray_traced_solid_caster` | It discards, but only casts shadows and casts them as if solid |
| `ray_traced_see_through` | It is blended, and reflections show it by its colour and alpha. `StandardMaterial3D` needs no such word |
| `ray_traced_absorption` | A see-through surface that is water: this much a meter is what it takes away, so it hides more the deeper it is. The alpha of `ray_traced_albedo` is how much it hides at no depth. It mirrors the sky, and rays from below miss it |
| `ray_traced_mirror` | How strongly that water mirrors; 1 is real water |

Three methods of `RenderingServer` tell rays about fire, smoke and haze:

| Method | What it does |
|---|---|
| `light_set_ray_traced_shadow(light, enabled, source_size, clear_radius, near_caster_mask)` | The light competes for one of the eight traced shadows without having a shadow map. `source_size` is the radius of the flame. Nearer to it than `clear_radius` only casters on `near_caster_mask` count, so the bowl it burns in does not put it out |
| `scenario_set_ray_traced_glow(scenario, sprites, textures)` | Sprites that reflections show: flames, smoke, ribbons, rings. Twenty numbers each. They face the ray or keep a direction, add light or take it away, hide, or both |
| `scenario_set_ray_traced_haze(scenario, haze)` | The haze that the project's own shaders draw. 64 numbers: the curve, the near colour, and sixteen far colours by the angle to the sun. A reflection then has the haze between the mirror and what it shows, not the one towards the camera |

Omni and spot lights off screen light what reflections and bounced light find there. A light on no visual layer does only that.
The two that matter most at a place each get a ray to see what is in the way; one ray, to one picked at random, stands for all
the others.

See-through things never block light. Reflections show the nearest four along a ray in order and the rest as one. A see-through
surface whose shader traces rays gets the traced lamp shadows too, with hard edges. Left out: materials that subtract or
multiply, particles (the project describes them as sprites), and the engine's own fog.

A material that calls `screen_occlusion()` or `screen_reflection()` applies the result itself.

### DLSS and Frame Generation (Windows, Direct3D 12)

- `rendering/streamline/enabled` is off by default and read at launch. While it is off, NVIDIA's files are not opened.
- `sl.interposer.dll` and its companions load only from beside the executable, and only with NVIDIA's signature. They are
  not part of the engine. NVIDIA's own update downloads are not used.
- `Viewport.scaling_3d_mode = 6` is DLSS. Where it is not available, or stops working, the engine uses FSR 2.
- The `Streamline` singleton has the rest: `is_dlss_available()`, `get_status()`, `generated_frames` (0 to 3, so up to 4x),
  `frame_generation_paused`, `hud_layer`, `dlss_preset`, `get_frame_generation_max()`, `get_frame_generation_status()`,
  `is_frame_generation_vsync_supported()` and `get_displayed_frames()`. C# reaches it with
  `Engine.GetSingleton("Streamline").Call(...)`.
- Frame Generation follows one 3D view of the main window, pauses while no 3D is drawn, and needs Reflex, which is switched
  on with it. With HDR output the window switches to HDR10 while frames are generated.
- `low_latency` (0 off, 1 on, 2 with boost) runs Reflex without Frame Generation too. `is_low_latency_available()` and
  `is_low_latency_running()` say whether it can and does.
- The render size follows what DLSS accepts for the window, and so does the sharpness of textures.
- `ray_reconstruction` (off by default) hands the unfiltered light of the ray tracing effects to DLSS Ray Reconstruction, which
  cleans it and upscales in one step. `is_ray_reconstruction_available()` and `get_ray_reconstruction_status()` say whether it
  can run and does. It needs DLSS, at least one traced effect that is noisy, and no VoxelGI; otherwise the engine's own
  filters and plain DLSS are used, also when it stops working.
- `particle_bias` (0 to 1) tells DLSS how much less to trust its history where blended particles were drawn.

### FSR 4 (Windows, Direct3D 12)

- `rendering/fidelityfx/enabled` is off by default and read at launch. While it is off, AMD's files are not opened.
- `amd_fidelityfx_loader_dx12.dll` and `amd_fidelityfx_upscaler_dx12.dll` load only from beside the executable. They are not
  part of the engine. AMD's library picks FSR 4 or FSR 3.1 by the card.
- Blended particles are marked for it at up to 0.9, the most AMD advises.
- `Viewport.scaling_3d_mode = 7` turns it on. Where it is not available, or stops working, the engine uses FSR 2.
- The `FidelityFX` singleton has `is_upscaler_available()`, `get_status()` and `get_upscaler_version()`.

### Compositor effects after upscaling

`CompositorEffect.EFFECT_CALLBACK_TYPE_POST_UPSCALE` runs a compositor effect after TAA, FSR 2, DLSS, Ray Reconstruction or FSR 4,
on the picture at its final size and still in HDR. Depth and the other buffers keep the size the scene was drawn at.
Without a temporal upscaler, and on the Mobile renderer, it runs right after `POST_TRANSPARENT`.

### When the graphics driver stops (Windows, Direct3D 12)

Godot went on drawing with a device that was gone, without a word. Now it ends like the Vulkan renderer does, with the
reason in the log. With `rendering/rendering_device/d3d12/record_device_stops` (off by default, read at launch) the log
also has the rendering step the card was in, from Microsoft's Device Removed Extended Data. That costs a little speed; the
game turns it on for the run after such a stop, or when `REFII_D3D12_RECORD_STOPS=1` is set.

### Two calls Godot lacks

| Call on `RenderingServer` | What it does |
|---|---|
| `viewport_drop_temporal_history(viewport)` | Starts TAA, FSR 2, MetalFX, DLSS and the ray tracing effects over after a camera cut |
| `viewport_refresh_sdfgi(viewport, area)` | Has SDFGI take in geometry that arrived late, without losing the light it has |

### Fixes

Faults that Godot had open on the pinned commit, with the issue where there is one:

- Loading on several threads could freeze for good (#126500, #125989, #125988).
- Compiling shaders on several threads could corrupt memory on Windows (#124928).
- C# scripts loaded on several threads could lose their type (#126658).
- C# objects were freed twice, mixed up, or freed while a call still used them, when garbage collection overlapped with other
  threads (#83762 covers part of this). The Android patches had four of these fixes first.
- Windows could mark the game as not responding while it ran (#126646).
- Awaiting a signal from C# could free its awaiter twice.
- Direct3D 12 ray tracing, on top of #118654: ray queries compile at all, barriers that cover only acceleration structures are
  kept, scratch memory and shader tables are aligned, and in ray queries the instance's index and position are no longer
  swapped.
- Shader compiler (`mesa/03_ray_tracing_fixes.patch`): hit and miss shaders that use no payload compile, and Microsoft's
  validator accepts the result.

Known limit: in ray tracing pipelines on Direct3D 12, `nonuniformEXT` indices into arrays of textures are not marked as
such. Ray queries, which all our effects use, are not affected.

## Testing

Run each from its folder with a built editor: `<engine> --rendering-driver d3d12` or `vulkan`.

| Project | What it checks |
|---|---|
| `tests/d3d12-rays` | 55 ray tracing results against values worked out on the CPU. Exits with 1 if any failed |
| `tests/rays` | Every ray tracing effect in one room; saves a picture of each |
| `tests/rays`, scene `veils.tscn` | 62 checks of flames, smoke, glass, water, haze, many lamps and shadows from a flame in a bowl, against worked-out colours. Exits with 1 if any failed |
| `tests/rays`, scene `sizes.tscn` | The effects at odd, tiny, wide and 4K sizes, with each upscaler, and while the size changes, against a settled picture. `-- only=sizes,scales,resize,large`. Exits with 1 if any failed |
| `tests/rays`, scene `switch.tscn` | Changing an effect's quality while running ends in the picture that quality gives from the start. Exits with 1 if any failed |
| `tests/rays`, scene `moving.tscn` | How far the picture is from the settled one while the camera moves, one line per effect. `-- rough=0.1` sets the floor's roughness |
| `tests/rays`, scene `speed.tscn` | Time per frame and bytes of images per pixel of each effect |
| `tests/refresh` | The two calls above: late geometry and camera cuts. Exits with 1 if any failed |
| `tests/upscale` | A compositor effect after upscaling, with each scaling mode. Exits with 1 if it missed the shown picture |
| `tests/sun` | Traced sun shadows against shadow maps, with `-- stress`: bending, new and freed meshes, copies, a second view |
| `tests/dlss` | What a player can change while DLSS and Frame Generation run, with `-- mode=6 scale=0.6 steps`; `rr=1` adds Ray Reconstruction with every traced effect, which have to be on in `override.cfg`; `hdr` switches HDR with them, `mode=7 fsr` does the same for FSR 4. `mode=0 fg=1 hold=400` stands still, to compare the stand-in's `MOCK_DUMP` with the screen |

`tests/dlss/stand-in/` replaces NVIDIA's library on a machine without an RTX card. It is not signed, so the engine has to be
built with the signature check in `streamline.cpp` taken out to load it.

**What has been tested, as of 24 December 2026.** Everything ran in software only: Vulkan on lavapipe, and Direct3D 12 on
the Windows engine under Wine, with the archives `build.py` makes. The game exported with them starts on both, and the Windows editor
itself imported, compiled and packaged the whole game. All 55 ray tracing results are right, every effect draws the same room on both, and the
temporal history and SDFGI calls do what they say. DLSS and Frame Generation ran only against the stand-in, without a broken
Streamline rule, also with a separate render thread. With NVIDIA's real library and no RTX card the engine says so and goes
on without. HDR10 with Frame Generation ran against the stand-in on a screen that was only declared to be HDR. The
picture without the HUD that goes to Frame Generation is the one on the screen, in both. AMD's real
library ran, as FSR 3.1.6, through resizes, changes of mode and camera cuts, with a picture as close to full resolution as
FSR 2's; FSR 4 itself needs a Radeon card. Ray Reconstruction ran only against the stand-in: on, off, stopped by an error and unsupported, with
Frame Generation and a separate render thread. What it is handed (colours, reflectance, normals, roughness, hit distances, motion)
was read back and is right, but its picture has never been seen. An effect after upscaling gets the full-size picture in every
scaling mode. Godot's own unit tests pass, except one that needs IPv6.

**Nothing has run on a real graphics card yet.** So speed, picture quality, NVIDIA's own DLLs at work and the behaviour of
real drivers are not known.

## What was left out

| Change | Why |
|---|---|
| HDDAGI, Godot's planned replacement for SDFGI (#119869) | Its author says it is not ready |
| #126647, #116540, #118803, #119867, #112954, #119862, #122401, #117557, #114612, #122204, #122143, #122469, #117621, #102004, #122557, #120315, #120317, #119486, #119437 | They conflict with changes that are in, or the gain for this game did not justify the risk |
| #106221 | Reports of crashes on Direct3D 12 |
| #121743, #126339 | Still drafts |
| #122322 | Changes the engine's core types in ways that conflict with the C# fixes |
| #126516, #126577, #122348, #122904, #123298, #125047 | Android, macOS and VR only |
| #119167, #120368, #121137, #120753, #120755 | Replaced by something newer that is in |
| Resizing a texture in use on Direct3D 12, reading a mesh back without a stall | No fix exists yet; the game works around both |

## Moving to a newer Godot

1. Merge the new commit into a tree with `engine.patch` applied, and drop what Godot now has itself. `MERGED.md` lists what
   to look for.
2. Write the new `engine.patch` (`git diff --binary <commit>`), and set the commit in `build.py`.
3. Build, run the tests above and the game's own, and compare pictures with everything off against the official engine.
