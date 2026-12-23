# Godot 4.7.1 patches for the Windows template

Direct3D 12 ray tracing, which stock Godot 4.7.1 only has on Vulkan. The game's build does not use
these yet: it still ships the official template, and nothing in the game traces rays.

| Patch | What it does | Source |
|---|---|---|
| `0001-d3d12-ray-tracing.diff` | Ray queries and ray tracing pipelines in the Direct3D 12 driver | godotengine/godot#118654 (`2ac2c17`, by Skyth), moved to 4.7.1, with the fixes below |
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

## Testing

`test/` is a Godot project of 55 checks against values worked out on the CPU. Run it from its folder with a patched
engine: `<engine> --rendering-driver d3d12`. It prints `PASS` or `FAIL` per check and exits with 1 if any failed.

On 23 Dec 2026 it passed with and without enhanced barriers, and Microsoft's validator (`dxv`, DXC 1.8.2505)
accepted all 197 shaders. That was in software: Wine, vkd3d-proton 3.2 and Mesa's CPU renderer. **It has not run on a
graphics card or on Windows.** That run also needed `platform/windows/os_windows.cpp` to pass a pointer to
`VirtualProtect` where Godot passes null, which Wine 9 does not accept; the change is not in the patch.

## Building

`build-templates.py` builds the template; its header lists what it needs.

## On a Godot upgrade

1. If godotengine/godot#118654 has been merged, check the fixes above against it and drop what it has.
2. Otherwise `git apply --check` the rest on the new tag, rebuild, and run the test.
