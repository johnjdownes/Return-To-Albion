# Engine patches for the Android templates

The Android templates are built from our own Godot 4.9 (`tools/godot-engine`), the same source as the desktop, with the
eleven patches in `4.9/` on top, in name order. The table below lists all seventeen there were for Godot 4.7.1: 0002 and
0004 to 0008 are in our engine already, and `4.9/` has the rest. The files beside this one are the 4.7.1 originals, kept
for reference; `build-templates.py` does not use them.

The engine compiles for Android with all of them and has not run on a phone yet. With the Mobile renderer on Linux, each
switch, on or off, draws the same picture as the engine without them.

Most of them exist for Godot's separate render thread (`rendering/driver/threads/thread_model = 2`),
which lets the main thread run the next frame while the last one draws: about 20% more frames on
a GPU-bound Galaxy S10e, measured on 4.7.1. Stock 4.7.1 is not safe with it on Android. Four fix races in the C#
bindings that the render thread and a compacting GC expose; they are not Android-specific, only
much rarer on the desktop.

| Patch | Bug and fix | Upstream |
|---|---|---|
| `0001-android-resize-syncs-render-thread.diff` | `GodotLib_resize` calls `reset_window()` on the main thread while the render thread may still be drawing into the swapchain it frees, which crashes (SIGTRAP on `VkThread`) on resume. The resize now syncs the render thread first. | Not fixed or reported. |
| `0002-shader-parameter-list-sync.diff` | `instance_geometry_get_shader_parameter_list` and `canvas_item_get_instance_shader_parameter_list` are queued commands that write through a list on the caller's stack after it is gone; `Node.Duplicate()` of a 3D node reaches them. Both are made synchronous. | Fixed in 4.7.2 (godotengine/godot#120858): drop on upgrade. |
| `0003-swappy-interval-keeps-max-fps.diff` | Every swapchain rebuild (startup, a vsync change, resume, rotation) resets Swappy's swap interval, so `max_fps` stops pacing the display after the first rebuild and frame times alternate. The rebuild now keeps the cap's interval. | Not fixed or reported. |
| `0004-csharp-destroy-off-managed-heap.diff` | GodotSharp destroys `StringName`, `NodePath`, `Array`, `Dictionary` and `Variant` values through a pointer into the unpinned managed wrapper, and the destructors read it again after the refcount drop; a compacting GC in between makes them read another object. The value is now copied to native storage first. | Not reported. |
| `0005-csharp-binding-replacement-locked.diff` | Replacing a collected object's C# wrapper skips the binding lock (upstream's own "Possible data race?" TODO), so two threads loading the same cached resource make two wrappers and trip `CRASH_COND(!is_released())`. The replacement and the finalizer's release now take the lock. | Not reported. |
| `0006-canvas-item-property-list-without-material.diff` | `CanvasItem::_get_property_list` asks the rendering server for instance shader parameters (a synchronous render-thread round trip) even for an item with no material. Skipped when there is none; it made duplicating Flash clips very slow. | Not reported. |
| `0007-csharp-refcounted-dispose-unreference-last.diff` | `godotsharp_internal_refcounted_disposed` drops its reference before reading the instance binding, so another holder (such as a queued texture update) can delete the object in between. The binding is now read and released first, and the reference dropped last. | Not reported. |
| `0008-csharp-binding-swap-locked.diff` | The reference callback swaps a RefCounted's wrapper handle between strong and weak without the release lock, so two threads can free the same GCHandle and a later lookup returns the wrong object (`InvalidCastException` on `GetChild`). The swap now takes `script_gchandle_release_mutex`. | Not reported. |
| `0009-shader-code-on-demand.diff` | Every shader with specialization constants keeps a parsed re-spirv copy of each stage for the whole run, and the driver keeps a copy in its unused base module: about 330 MB of native memory on a phone. Graphics stages now keep only their compressed code, and parse it and make a module as each pipeline is created. | Not sent |
| `0010-shader-cache-saved-when-compiled.diff` | `ShaderRD` compiles a shader version's groups on worker threads but writes them to the shader cache only when one of the group's variants is first used or the version is freed. A group compiled during a load and not used before the process ends (the player swipes the game away, or it is killed in the background) was compiled again on every launch: about 8 s of a Galaxy S10e's region load. The last variant to compile now saves the group. | Not reported. |
| `0011-mobile-light-loop-ends-at-empty-slot.diff` | Mobile's omni, spot and area loops test for the `0xFF` end marker only from slot 1, so a draw none of whose lights are in this frame's light buffer still shades entry 255 once per light type on every pixel. Slot 0 now ends the loop too, as the decal and reflection-probe loops already do. Same picture. | Not reported. |
| `0012-mobile-opaque-front-to-back.diff` | Mobile sorts its opaque pass by shader and material and by distance only last, so an Adreno shades overdraw it could have rejected. `rendering/renderer/opaque_front_to_back_mobile` (default off) sorts by a coarse distance band first. The game sets it from `android_opaque_front_to_back`. | Not sent; a game-specific switch. |
| `0013-mobile-tonemap-skips-loading-its-target.diff` | Mobile's tone-map pass loads the render target it then overwrites in full. It now begins with `RD::DRAW_IGNORE_COLOR_ALL`. Same picture. Always on. | Not sent. |
| `0014-mobile-light-and-sun-shadow-skips.diff` | Four switches (default off, read each frame) that skip light work with a known result: the sun's shadow lookup past its fade-out, and on faces turned away from the sun in materials with a custom `light()`; an omni or spot light's function at zero attenuation; and black or zero-energy lights in the light buffer. The game sets them from `android_sun_shadow_skip_beyond_fade`, `android_sun_shadow_skip_facing_away`, `android_lamp_skip_out_of_range` and `android_lamp_buffer_skips_unlit`; every preset turns the first three on. | Not sent; game-specific switches. |
| `0015-mobile-front-to-back-near-bands.diff` | On top of 0012: `rendering/renderer/opaque_front_to_back_reach_mobile` (metres, default 0 = all) leaves everything past it in the stock order, for fewer pipeline and material binds. Set from `android_opaque_front_to_back_reach`. | Not sent; a game-specific switch. |
| `0016-mobile-depth-not-stored.diff` | Mobile writes its 3D depth buffer back to memory after every pass though the next frame clears it. `rendering/renderer/depth_not_stored_mobile` (default off) marks it discardable when nothing later in the frame reads it. Set from `android_depth_not_stored`. | A gated redo of part of godotengine/godot#113781. |
| `0017-mobile-cutout-depth-prepass.diff` | Mobile has no depth pre-pass, and on an Adreno 640 a cut-out's depth test runs after its shader, so every layer of a hedge is shaded. `rendering/renderer/cutout_depth_prepass_mobile` (default off) draws cut-out surfaces depth-only first, then shades them with an equal-or-closer depth test. Same picture. Set from `android_cutout_depth_prepass`. | Not sent; a game-specific switch. |

## Building

```
tools/android/godot-patches/build-templates.py --work <folder, about 5 GB> --out <templates>
```

It needs `ANDROID_HOME` with NDK 29.0.14206865, build-tools 36.1.0, platform 36 and platform-tools, `JAVA_HOME` with
JDK 17, SCons and .NET 10. `--gradle-archive` takes Gradle's zip from a file where its own site cannot be reached. It fetches
the engine source, applies the patches, and builds the arm64 debug template and the Gradle project, because the export
runs `--export-debug`. A second run with the same patches builds only what changed.

Then export with `tools/android/export-apk.py --templates <templates> ...` (`build-apk.py` does both).

The game reads `android_render_thread = true` from refii.toml and writes the thread model into
`user://renderer.cfg` for the next launch (`AndroidRenderThread`). Leave it off with templates built without
these patches: the resume crash is in the engine.

## On a Godot upgrade

1. Check whether upstream fixed each bug, and delete the patches it did.
2. `git apply --check` the rest on the new tag and rebuild.
3. On a phone, relaunch with `android_render_thread = true`, background and resume the game a
   dozen times, and confirm the process survives (logcat's crash buffer stays empty).
