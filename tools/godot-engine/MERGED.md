# Community changes in our engine

207 pull requests to godotengine/godot that were still open at our pinned commit, merged into this engine.
They are their authors' work, under Godot's MIT licence. Each number is a pull request there, for example
https://github.com/godotengine/godot/pull/114656. Some needed changes to fit together, so what is here may differ from the pull request.

## Scene nodes, resources and interface

| Number | What it does | Author |
|---|---|---|
| 81886 | Show warning in Scene Dock on node when native type and Script inherited type do not match | Micky |
| 110176 | Range: Only use the snapped value if it is different enough | Aaron Franke |
| 116716 | Adds VirtualController | Kazox61 |
| 119479 | Wayland: Fix logical and physical window size handling on KDE Plasma | Naoto Kondo |
| 119613 | Select the first visible item in PopupMenu when pressing Enter while searching | Hugo Locurcio |
| 120359 | [BaseButton] Emit `button_down/up` signals when button is activated by screen reader command. | Pāvels Nadtočajevs |
| 120484 | Fix popup menus not following window on move | Jordon |
| 120507 | add grabber_anchored | neclor |
| 120582 | Avoid zero division in PrimitiveMesh | Silc Lizard (Tokage) Renew |
| 121102 | Deduplicate Area2D/3D space override enum | Aaron Franke |
| 121127 | Do not propagate window focus events from/to edited scene. | Pāvels Nadtočajevs |
| 121811 | Replace `TextEdit.get_rect_at_column` Add `get_grapheme_rect` and `get_column_position` Deprecate `get_rect_at_column` and `get_pos_at_line_column` | kit |
| 121814 | Fix exponents in Range for exponential ratio when min_val equals 0.0 | Kyzzsa |
| 121875 | Fix exclusive fullscreen being toggled back to fullscreen with built-in shortcut | Hugo Locurcio |
| 122296 | [Wayland] Fix transient window crash if created visible. | Pāvels Nadtočajevs |
| 122503 | [CanvasItem] Simplify "oversampling with scale" propagation. | Pāvels Nadtočajevs |
| 122553 | Fix RigidBody2D sync with moving parent | benioriginal |
| 122735 | [RTL] Fix `[rli]` bbcode tag inserting wrong character. | Pāvels Nadtočajevs |
| 122814 | Clamp Process (Physics) Priority to valid 32-bit range in the inspector | Hugo Locurcio |
| 123237 | Fix sign mismatches in layer/mask/flag flip to fix sanitizer errors | Aaron Franke |
| 123395 | Prevent setting a remote property's value using a non-remote object | Michael Alexsander |
| 123560 | Expose `SplitContainer` set and get split offset This allows changing individual split offsets without needing to use `split_offsets`. | kit |
| 123674 | Don't generate unnecessary uniforms and texture reads in BaseMaterial3D. | Dario |
| 123858 | Fix Output showing multiple selections with collapse duplicates on | Luna Kim |
| 124121 | Ensure scaling for remain time decrement is applied after update frame | Silc Lizard (Tokage) Renew |
| 124232 | Fix `ItemList` ignoring scrollbars when calculating internal size | Michael Alexsander |
| 124247 | Hide StreamedTexture2D valid texture types where incompatible in the editor | Hugo Locurcio |
| 124298 | Fix input issues with 3D plugins when using a custom navigation scheme | Michael Alexsander |
| 124368 | Fix key deletion by optimize if speeds are same but directions differ | Silc Lizard (Tokage) Renew |
| 124455 | core: Add SubViewportContainer child viewport transform virtual | Stuart Carnie |
| 124845 | A few more animation optimizations | Clay John |
| 124862 | Fix AnimationTree edge delta calculation | Silc Lizard (Tokage) Renew |
| 124868 | Change AnimationMixer root motion clear timing to deferred | Silc Lizard (Tokage) Renew |
| 124899 | [Label] Do not resize `resize_font_to_fit` labels below minimum font size. | Pāvels Nadtočajevs |
| 125137 | Adopt SpringBoneCollision to fti | Silc Lizard (Tokage) Renew |
| 125322 | Fix bugs when setting a temporary pivot in the game view | Michael Alexsander |
| 125366 | Fix `CanvasLayer.get_final_transform()` incorrectly offseting the scale | Michael Alexsander |
| 125407 | [PopupMenu] Fix theme sound playback on touch input | Anish Kumar |
| 125458 | Fix scale turning negative when resizing a `Node2D` to 0 in the editor | Michael Alexsander |
| 125525 | Fix crash decoding Basis Universal ctex when Basis Universal is disabled | Aaron Franke |
| 125650 | Apply Zstd supercompression to VRAM textures | DeeJayLSP |
| 125706 | Fix dragging `SkeletonModification2DJiggle` default joint properties in the inspector | Divaker-26 |
| 126032 | Redraw global menu when `prefer_global_menu` is changed. | Pāvels Nadtočajevs |
| 126547 | Defer resolving node path properties until nested scene is fully instantiated | Raul Santos |
| 126756 | TextEdit: Fix Folded EOL icon position | NoNormalDev |
| 126775 | [TextEdit] Scale inline icons with text size. | Pāvels Nadtočajevs |
| 126789 | Fix Animation track popups auto-close after opening when using touch | Anish Kumar |

## Editor

| Number | What it does | Author |
|---|---|---|
| 109598 | Use R/F keys for local up/down and Space/Ctrl for global up/down | Aaron Franke |
| 112086 | Add an easy way to reload editor addons | Dexter |
| 115746 | Editor: Play AudioStreams when selected in Quick Load with Instant Preview | Malcolm Anderson |
| 115942 | GDScript: Fix enum documentation tooltips by correctly identifying parent class | Rareș-Constantin Rîjniță |
| 116392 | Add curve auto-tangent button for Path2D and Path3D | christiano.christakou |
| 116707 | unify tapered gizmo set handle | Gabriel Zerbib |
| 117400 | Add editor setting to disable zooming with ctrl Mouse wheel | kit |
| 117700 | Refactor EditorToaster, adding Toast class and Actions | Jayden Sipe |
| 118766 | Add default shortcut for "Emoji & Symbols". | Pāvels Nadtočajevs |
| 119453 | [Editor] Do not close embedded process host window when "x" is pressed. | Pāvels Nadtočajevs |
| 119477 | Add class filtering for file system | Quatzy |
| 120307 | Increase size of insert marker popup | Alfred |
| 120308 | Preprocess shader code before passing it to `get_shader_type()` | mechalynx |
| 120383 | Change Toggle Camera3D Preview shortcut to Shift + P to avoid conflict with Quick Open | Hugo Locurcio |
| 121074 | Fix language server host being overridden by debugger host | cpl-s-matsuyama |
| 121130 | Script Editor: Properly update EditorHelp pages after script rename | NoNormalDev |
| 121389 | Fix missing reparent node highlight on first dialog open | D4r3N |
| 121599 | Changed used signal to "file_removed" and "folder_removed" instead of "resource_removed", fixes error when Saving As on a audio bus layout. | bluebirdsan |
| 122472 | Expose additional `EditorSettings` property metadata methods | AR-DEV-1 |
| 122587 | Update editor/animation/animation_bezier_editor.cpp | Purv |
| 122705 | Fix pasting nodes in the `CanvasItem` editor not ignoring parent's transform | Michael Alexsander |
| 122758 | Fix remote deploy with network filesystem not detecting resource UIDs. | Pāvels Nadtočajevs |
| 123155 | [Editor] Fix `AnimationStateMachineEditor` pans | Adam Scott |
| 123182 | Prevent unexpected scene interactions in scene painter | kobewi |
| 123294 | Fix remote tree auto scrolling when clicking its items | Michael Alexsander |
| 123310 | Enhance script editor diagnostic hover tooltips with severity icons, copy button | Shiva Kar |
| 123324 | Fix: Make editing scene in inspector mark currently opened scene as unsaved. | Leandro (cerberus1746) Benedet Garcia |
| 123671 | Sync editor settings with EditorFileDialog's hidden files button | kobewi |
| 123785 | Fix theming issues in the theme manager dialog | Michael Alexsander |
| 123986 | Fix wrong separation values in the `ItemList` and `Tree` theming | Michael Alexsander |
| 123999 | LibGodot: Reset singleton pointers on reinitialization | Gabor Koncz |
| 124437 | [Project Manager] Fix project title resizing condition to include equal size check | CarrotOfPower |
| 124440 | Add debug symbols to export template manager | kobewi |
| 124576 | Fix Bezier handle mode for new tracks from the Inspector | Soungmin Ryu |
| 125111 | [Docs] Allow embedded SVGs in the documentation. | Pāvels Nadtočajevs |
| 125584 | Fix translation update issues in some editor dialogs | Michael Alexsander |
| 125887 | Remove editor debugger session limit | SleepyMode |
| 126095 | Fix orphan action when pasting nodes to a rootless scene | Michael Alexsander |
| 126106 | Convert editor layout loading to use async editor progress API | David Snopek |
| 126349 | fix About Godot dialog not opening in Project Manager | yedpodtrzitko |
| 126376 | Update android_sdk_manager.cpp | SheepYhangCN |
| 126484 | Reset scroll when updating HelpBit | kobewi |
| 126532 | Fix Game view in window mode not closing with multiple instances | Michael Alexsander |
| 126773 | Fix project manager quick setting docs/icons init. | Pāvels Nadtočajevs |

## Modules (scripting, importing, XR and more)

| Number | What it does | Author |
|---|---|---|
| 76792 | Add get_display_name() to Script | kobewi |
| 97298 | Use GDShader when referring to the Godot Shading/Shader Language | DeeJayLSP |
| 112866 | GLTF: Support MultiMesh objects using EXT_mesh_gpu_instancing | Aaron Franke |
| 115219 | Fix edit being applied to the wrong tile when switching between them | Michael Alexsander |
| 116938 | Fix UID support for script extends paths | kobewi |
| 117826 | Add tree filtering to Advanced Import Settings * Implements node and resource filtering in the scene import settings dialog. * Moved TreeSortAndFilterBar class from ObjectDB Profiler module to the `editor/` folder so its available for every other Tree in the editor that has filtering. | Jeronimo Schreyer |
| 119729 | Improve SVG color map handling. | Pāvels Nadtočajevs |
| 119780 | Fix C# caught exceptions not reaching custom loggers | Nông Văn Tình |
| 120232 | [TextServer] Always include minimal set of ICU data for emoji handling. | Pāvels Nadtočajevs |
| 120404 | Fix errors with unique `VisualShader`s when something triggers an update | Michael Alexsander |
| 120461 | Skip callback on hole in the height map by detecting NaN vertex | Silc Lizard (Tokage) Renew |
| 120793 | GDScript: Remove unnecessary CoW where possible | DeeJayLSP |
| 121581 | [TextServer] Clamp outline size, when font size is clamped. | Pāvels Nadtočajevs |
| 122720 | .NET: Fix delegate name in generated XML doc reference | Raul Santos |
| 123275 | OpenXR: Add support for spatial entities image tracking | Bastiaan Olij |
| 123353 | Automatically add a line break before each admonition in GDScript doc comments | Hugo Locurcio |
| 123872 | Fix build error when 3D physics are excluded from the build. | siliconspecter |
| 123955 | Call `OS::get_ticks_usec_raw()` where appropriate. | lawnjelly |
| 124013 | .NET: Free PackedScene instance when type cast fails | Raul Santos |
| 124242 | GDScript: Rework ownership of external parsers | HolonProduction |
| 124525 | [.NET] Implement `get_method` on ManagedCallable | Raul Santos |
| 124632 | [C#] Always validate assembly name, update invalid character list to include iOS reserved symbols. | Pāvels Nadtočajevs |
| 124905 | Fix ternary integer bitness mismatches | Aaron Franke |
| 125009 | [.NET] Add `CancellationToken` parameter to SignalAwaiter | Raul Santos |
| 125168 | [.NET] Fix double-disposing and throw when accesing disposed objects | Raul Santos |
| 125277 | OpenXR: Add support for mesh tracking | Bastiaan Olij |
| 125295 | GLTF: Introduce GLTFItem as a common base class | Aaron Franke |
| 125330 | Restrict Built-in types from appearing inside shader group menu | quunarc |
| 125501 | Filter stale `AudioStreamInteractive` on access. | Lukas Tenbrink |
| 125835 | [Apple] Enable support for Hierarchical Variable Fonts. | Pāvels Nadtočajevs |
| 126073 | [.NET] Improve error when emitting signal with wrong argument count | Raul Santos |
| 126220 | OpenXR: Add object tracking support | Bastiaan Olij |
| 126281 | WS: Fix wslay messages reassembling | Fabio Alessandrelli |
| 126282 | WS: Allow reading pending messages in CLOSING state | Fabio Alessandrelli |
| 126315 | Fix inactivity decay being applied more than expected. | Trevor Davenport |
| 126730 | Fix a deadlock during occluder updates when WTP is starved | Arseny Kapoulkine |
| 126796 | Fix Embree when compiling with `-march=x86_64-v3` | Aaron Franke |

## Platforms

| Number | What it does | Author |
|---|---|---|
| 120081 | [macOS] Check for resource fork when loading fonts. | Pāvels Nadtočajevs |
| 121242 | Fix wrong environment variable used for rcodesign password. | Pāvels Nadtočajevs |
| 122500 | [macOS] Set embedded process activation policy to background and launch it as headless. | Pāvels Nadtočajevs |
| 122801 | [Linux] Do not overwrite inverse scancode map entries. | Pāvels Nadtočajevs |
| 123170 | [macOS] Allow `generate_bundle` to make single architecture editor bundles. | Pāvels Nadtočajevs |
| 123299 | [Windows] Fix root path string leak in native file dialog. | Pāvels Nadtočajevs |
| 123901 | [macOS] Generate key presses for some text edit commands when original key event is suppressed by IME. | Pāvels Nadtočajevs |
| 123941 | [macOS] Fix `NativeMenuMacOS::_menu_close_cb` crash. | Pāvels Nadtočajevs |
| 124426 | [Windows] Fix `get_stdin_buffer` returning uninitialized buffer. | Pāvels Nadtočajevs |
| 124558 | Code cleanup: Split the editor host capabilities by moving them into a new `GodotEditorHost` interface | Fredia Huya-Kouadio |
| 124944 | [Windows] Do not apply window style changes when setting on top flag in full-screen. | bruvzg |
| 125107 | [macOS] Fix `extend_to_title` and `borderless` flags interactions. | Pāvels Nadtočajevs |
| 125172 | [macOS] Keep track of individual modifier keys, instead of relying on event `modifierFlags`. | Pāvels Nadtočajevs |
| 125380 | [Windows] Set pipe buffer size to 64K. | Pāvels Nadtočajevs |
| 125509 | [Windows] Improve `OS::execute`, `OS::execute_with_pipe`, and `OS::create_process` command line escaping. | Pāvels Nadtočajevs |
| 125799 | macOS: Mitigate mixed-DPI scaling artifacts in embedded game | Mikael Hermansson |
| 125867 | [macOS] Ignore helper executables when sandboxing is disabled. | Pāvels Nadtočajevs |
| 125902 | Android: Use activity context to retrieve theme colors | Anish Kumar |
| 125957 | Remove `R128_STDC_ONLY` from clang-cl builds. | Skyth |
| 126117 | Remove the workaround added in https://github.com/godotengine/godot/pull/125274 to handle transitioning from full space (FSM) to home space (HSM) | Fredia Huya-Kouadio |
| 126554 | [macOS] Respect menu shortcuts set/overridden by OS setting. | Pāvels Nadtočajevs |
| 126645 | [macOS] Fix native file dialog file name validation when filters are empty. | Pāvels Nadtočajevs |
| 126792 | GDExtension: On Android, use the library path of the source, rather than the copy | David Snopek |
| 126804 | Follow up to https://github.com/godotengine/godot/pull/125104 | Fredia Huya-Kouadio |

## Rendering, audio and physics servers

| Number | What it does | Author |
|---|---|---|
| 114656 | Fix visibility range check for Omni/Spot light shadow culling | rpg |
| 117339 | Optimized copy shader bank read/writes | Soft Lattice |
| 117963 | Improved forward+ luminance reduce shader | Soft Lattice |
| 123663 | Add per-physics-tick allocation warnings for specific classes | Ricardo Buring |
| 123844 | taa reconstruct motion vectors | Ansraer |
| 123884 | Fix invalid version_get_shader() crash | Rudolph Bester |
| 124287 | Fix crash when movie directory is invalid | kobewi |
| 124722 | Clean up use of normals in scene shaders in all renderers | Clay John |
| 125234 | precompute zbin bitmasks | Ansraer |
| 125255 | forward+ vertex optimize instance data load | Ansraer |
| 125553 | Clear instance uniform slots when the block is allocated | Claire Blackshaw |
| 125577 | Fix positional shadows redrawing every frame when no better atlas slot is free | Ryan McClelland |
| 125592 | Fix crash when a ReflectionProbe renders with roughness layers set to 1 | Jack Hinderager |
| 125728 | Only mark shadows as dirty if the mesh that changed casts shadows from the light. | Ben Lubar |
| 125987 | Upload Skeleton3D bone transforms in a single RenderingServer call | Hasan Nahleh |
| 126330 | Fix emitter clearing emission buffer when at higher fps than subemitter | Qbieshay |
| 126467 | Fix invalid VRS map issues | Bastiaan Olij |
| 126600 | Metal: Fix Forward+ cluster build regression from per-fragment atomics | Stuart Carnie |
| 126771 | fixes | aberguecio |
| 126774 | Move AudioDriverManager to dedicated file | smix8 |
| 126797 | Fix texture/mesh debug usage functions crashing with separate render thread. | Skyth |
| 126810 | Fix shadow cascade radius computation to be camera transform-invariant | Arseny Kapoulkine |

## Graphics and platform drivers

| Number | What it does | Author |
|---|---|---|
| 114926 | Add user-defined exclusion list to RenderingDevice based on device names. | Dario |
| 122942 | Fix compiling for Linux Arm64 GCC in GLES3 mesh storage | Aaron Franke |
| 122994 | D3D12: add nir_opt_peephole | kirillP |
| 124566 | Remove variants ffrom Compatibility scene shader | Clay John |
| 124992 | Simplify usage of dynamic offsets in RD drivers. | Dario |
| 124997 | Add secondary command buffers support to RenderingDeviceGraph. | Dario |
| 125392 | [iOS] Fixes NAN pressure values on non pressure sensitive events. | Pāvels Nadtočajevs |
| 125619 | Fix incorrect `#define strcpy strcpy_s` on MinGW | Aaron Franke |
| 126732 | [macOS/iOS] Fix image atomics check on VM and Apple5 devices. | Pāvels Nadtočajevs |

## Documentation

| Number | What it does | Author |
|---|---|---|
| 116184 | Add support for AIFF audio files | DeeJayLSP |
| 120061 | Improve documentation on VRAM Compressed and Basis Universal | Hugo Locurcio |
| 120358 | [Docs] Add supported screen reader commands to the node descriptions. | Pāvels Nadtočajevs |
| 123197 | Clarify how the `NavigationAgent.velocity_computed` signal is emitted | Hugo Locurcio |
| 123686 | Document GDScript raw string literals in String | Hugo Locurcio |
| 123836 | Document ProjectSettings viewport settings only affecting the root Viewport | Hugo Locurcio |
| 124677 | Improve documentation on alpha antialiasing in BaseMaterial3D | Hugo Locurcio |
| 125391 | [iOS] Add support for Pan and Magnify gestures. | Pāvels Nadtočajevs |

## Core

| Number | What it does | Author |
|---|---|---|
| 121025 | Remove possible Deadlock and Redundant Guard Token | Deltachange |
| 121359 | [Resource] Disallow setting overriding cached path if resource is already cached with different load path. | Pāvels Nadtočajevs |
| 123173 | Make call stack select node in the remote tree | NoctemCat |
| 126036 | Fix threaded load running a load task again after it finished | Anas EL FERACHI |
| 126277 | Re-order `Object` dynamic setters/getters such that scripts and extensions cannot override/shadow builtin, since it is not supported otherwise. | Lukas Tenbrink |
| 126674 | Fix WorkerThreadPool shutdown hang with queued low-priority tasks | SPatel1709 |
| 126805 | GDExtension: Make unloading extensions safer | David Snopek |

## Libraries

| Number | What it does | Author |
|---|---|---|
| 125251 | embree: Update to 4.4.1 | Rémi Verschelde |
| 125283 | libjpeg-turbo: Update to 3.1.4.1 | Rémi Verschelde |
| 125286 | tinyexr: Update to 3.4.0 | Rémi Verschelde |

## Tests

| Number | What it does | Author |
|---|---|---|
| 117336 | Core: Fix VariantCallable comparison using identity instead of hash only | arthurmtro |
| 123236 | Fix `Math::rand()` type mismatch in TestMethodBind | Aaron Franke |
| 124275 | Define the result as -INF when a negative value is passed to linear2db | Silc Lizard (Tokage) Renew |

## Tools

| Number | What it does | Author |
|---|---|---|
| 122850 | [macOS/iOS] Use `application/run/use_game_mode` to enable/disable game mode on export. | Pāvels Nadtočajevs |
| 123742 | Update MIME type list to use IANA-registered names | Aaron Franke |

## Startup

| Number | What it does | Author |
|---|---|---|
| 126538 | Fix a deadlock where exit_languages_threads can hang | Arseny Kapoulkine |
