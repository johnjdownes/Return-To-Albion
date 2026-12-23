# Godot 4.7.1 patches for the Windows template

Direct3D 12 ray tracing, which stock Godot 4.7.1 only has on Vulkan. **Work in progress:** not yet
run on a graphics card, and not used by the game's build, which still ships the official template.

| Patch | What it does | Source |
|---|---|---|
| `0001-d3d12-ray-tracing.diff` | Ray queries and ray tracing pipelines in the Direct3D 12 driver | godotengine/godot#118654 (`2ac2c17`, by Skyth), moved to 4.7.1, with the fixes below |
| `mesa/01_godot_nir_goodies.patch` | Godot's changes to Mesa, its Direct3D shader compiler, with ray tracing added | `raytracing` branch (`5f65626`) of blueskythlikesclouds/godot-nir-static |
| `mesa/02_iris_xe_barrier.patch` | A fix for Intel graphics that 4.7.1's own Mesa has and that branch lacks | godotengine/godot-nir-static#30 |
| `mesa/03_ray_query_fixes.patch` | In ray queries, the instance's custom index and its position were swapped, and "is the candidate opaque" was inverted | Ours |

Fixes in `0001` on top of the pull request:

- Push constants reach ray tracing shaders; the call only raised an error.
- Barriers that cover nothing but acceleration structures are no longer dropped, so a trace waits for the build before it.
- Ray queries in vertex and fragment shaders wait for the build too.
- Scratch memory and shader tables are aligned as Direct3D requires, also where the driver packs buffers tightly.
- Without enhanced barriers, all three shader tables are transitioned, and a missing one no longer crashes.
- Room for the 8 bytes of triangle barycentrics is always reserved.
- The shader cache format has a new version, so the official engine's cached shaders are not misread.

`build-templates.py` builds the template; its header lists what it needs.
