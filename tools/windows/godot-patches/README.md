# Godot 4.7.1 patches for the Windows template

Ray tracing on Direct3D 12, ray-traced sun shadows, and NVIDIA DLSS with Frame Generation. Stock Godot 4.7.1 has
none of these. All of them are off until a project setting turns them on, and only the export template changes:
the editor stays the official one. The normal build still ships the official template; the CMake option
`REFII_RTX_TEMPLATE` packages with this one.

| Patch | What it does | Source |
|---|---|---|
| `0001-d3d12-ray-tracing.diff` | Ray queries and ray tracing pipelines in the Direct3D 12 driver | godotengine/godot#118654 (`2ac2c17`, by Skyth), moved to 4.7.1, with the fixes below |
| `0002-ray-traced-sun-shadows.diff` | The sun's shadow found by tracing rays instead of reading shadow maps | Ours |
| `0003-dlss-and-frame-generation.diff` | DLSS Super Resolution and DLAA, DLSS Frame Generation and Reflex, through NVIDIA Streamline 2.14.16 | Ours; NVIDIA-RTX/godot (`49a825d`) was the guide |
| `mesa/01_godot_nir_goodies.patch` | Godot's changes to Mesa, its Direct3D shader compiler, with ray tracing added | `raytracing` branch (`5f65626`) of blueskythlikesclouds/godot-nir-static |
| `mesa/02_iris_xe_barrier.patch` | A fix for Intel graphics that 4.7.1's own Mesa has and that branch lacks | godotengine/godot-nir-static (`0c0b719`) |
| `mesa/03_ray_tracing_fixes.patch` | The shader compiler fixes below | Ours |

Fixed in the engine (`0001`), on top of the pull request:

- Ray queries compile at all: they need shader model 6.5, and the driver never asked for more than 6.3.
  Ray tracing is now reported only when the card has the shader model it needs.
- Push constants reach ray tracing shaders; the call only raised an error.
- Barriers that cover nothing but acceleration structures are no longer dropped, so a trace waits for the build before it.
- Ray queries in vertex and fragment shaders wait for the build too.
- Scratch memory and shader tables are aligned as Direct3D requires, also where the driver packs buffers tightly.
- Without enhanced barriers, all three shader tables are transitioned, and a missing one no longer crashes.
- The pipeline's payload size covers what ray generation shaders send, and its attribute size the 8 bytes a triangle has.
- Ray tracing stages are no longer linked to each other as if they were vertex and fragment shaders.
- The shader cache format has a new version, so the official engine's cached shaders are not misread.

Fixed in the shader compiler (`mesa/03`):

- In ray queries, the instance's custom index and its position were swapped, and "is the candidate opaque" was inverted.
- Hit and miss shaders that do not use the payload or the hit attributes compile. An any-hit shader that
  only ignores hits is one.
- Resources a ray tracing shader declares but does not use are left out, and names are stored once. Without these,
  Microsoft's validator rejects the shader.

Known limit: in ray tracing pipelines, `nonuniformEXT` indices into arrays of textures are not marked as such. Ray
queries in compute and fragment shaders are not affected.

## Ray-traced sun shadows (`0002`)

Project settings, under `rendering/lights_and_shadows/directional_shadow/ray_traced/`:

| Setting | Meaning |
|---|---|
| `enabled` | Off by default. Read once, at launch |
| `quality` | 0 uses the shadow maps, 1 to 3 trace more rays. Can change at any time |
| `sun_angle_degrees`, `bias` | The sun's width, which sets how soft shadows get with distance (0.53), and the ray's offset (0.01) |
| `status` | Written by the engine: `on`, or why not |

Without a card that can do it, the shadow maps are used. Shadow maps are still drawn, because glass, fog and
anything else that is not solid reads them. A material that uses `discard` keeps its shadow-map shadow, unless it
only casts and declares `uniform bool ray_traced_solid_caster`.

## DLSS and Frame Generation (`0003`)

- `rendering/streamline/enabled` is off by default and read at launch. While it is off, NVIDIA's files are not opened.
- `sl.interposer.dll` and its companions are loaded from beside the executable only, and only with NVIDIA's signature.
  NVIDIA's own update downloads are not used.
- `Viewport.scaling_3d_mode = 6` is DLSS. When DLSS is not available, or stops working, the engine uses FSR 2.
- The `Streamline` engine singleton has the rest: `is_dlss_available()`, `get_status()`, `generated_frames` (0 to 3, so
  up to 4x), `frame_generation_paused`, `hud_layer`, `dlss_preset`, `get_frame_generation_max()`,
  `get_frame_generation_status()`, `is_frame_generation_vsync_supported()` and `get_displayed_frames()`.
- The singleton is registered as an internal class, because the official C# assemblies do not know it and fail on an
  exposed one. C# reaches it with `Engine.GetSingleton("Streamline").Call(...)`.
- `RenderingServer.viewport_drop_temporal_history(viewport)` starts the picture's history over after a cut.
- Frame Generation follows one 3D view of the main window. It pauses while no 3D is drawn, and it needs Reflex, which
  is switched on with it.

`build-templates.py` downloads the Streamline headers. The DLLs are not part of the template.

## Testing

Run each from its own folder with a patched engine: `<engine> --rendering-driver d3d12`.

| Project | What it checks |
|---|---|
| `test/` | 55 ray tracing results against values worked out on the CPU. Exits with 1 if any failed |
| `test-sun/` | Traced shadows against shadow maps, with `-- stress`: bending, new and freed meshes, copies, a second view |
| `test-dlss/` | The changes a player can make while DLSS and Frame Generation run, with `-- mode=6 scale=0.6 steps` |

`test-dlss/stand-in/` is a replacement for NVIDIA's library, for a machine without an RTX card. It is not signed, so the
engine has to be built with the signature check in `streamline.cpp` taken out to load it.

`test-dlss/` also passes with `--render-thread separate`, which the game uses. With all of it off, 4.7.1 and the patched
engine drew the same picture to the pixel (Vulkan, six scaling and anti-aliasing modes), and the game's launcher,
exported by the official editor, ran on the template.

On 23 Dec 2026 all three passed with and without enhanced barriers, and Microsoft's validator (`dxv`, DXC 1.8.2505)
accepted every shader. NVIDIA's real library was loaded too, found no RTX card, and the engine used FSR 2. That was
in software: Wine, vkd3d-proton 3.2 and Mesa's CPU renderer. **None of it has run on a graphics card or on Windows, so
no picture made by DLSS has been seen yet.** Those runs also needed `platform/windows/os_windows.cpp` to pass a pointer
to `VirtualProtect` where Godot passes null, which Wine 9 does not accept; the change is not in the patches.

## Building

`build-templates.py` builds the template; its header lists what it needs. A first build takes a while: 11 minutes for the
engine on a 4-core Linux machine with MinGW, plus Mesa. Then package the game with it:

```
cmake --preset win-amd64-release-netplay -DREFII_RTX_TEMPLATE=<path to the template>
```

The package gets the pinned official editor in a folder of its own (`tools/godot-rtx`), this template, and NVIDIA's DLLs
with their licences (`cmake/refii_fetch_streamline.cmake`). `docs/dlss-plan.md` has the play test and what must be settled
before a public release.

## On a Godot upgrade

1. If godotengine/godot#118654 has been merged, check the fixes above against it and drop what it has.
2. Otherwise `git apply --check` the rest on the new tag, rebuild, and run the tests.
