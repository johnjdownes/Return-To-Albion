# archive/

Snapshots of work retired from the build, taken at `98ba332d` on 2026-08-18 (and `d5b604b7f`
on 2026-10-03 for the shader tools).

Godot is the shell now: it drives display, hosts the guest in-process and owns the UI. The
retired pieces belong to the layout before that. Nothing in the build or the runtime depends
on these zips.

| zip | what it is | status |
|---|---|---|
| `imgui-launcher-*.zip` | `src/launcher` — the GLFW + ImGui launcher executable | replaced by the Godot launcher in `Godot/src/launcher`; source removed from the tree |
| `renderer-*.zip` | `src/renderer` — the D3D9/GTL renderer and its Plume backends | Godot renders; the guest never draws. Source removed from the tree |
| `renderer-untracked-recovered-*.zip` | untracked renderer files recovered at the same time | as above |
| `appimage-flatpak-*.zip` | the AppImage/Flatpak CMake logic and `refii.desktop` | packaged the standalone `refii` exe and the ImGui launcher, so it could not outlive them |
| `shader-tools-*.zip` | a standalone copy of `src/shader` — the `.sbk` shader extractor and Xenos translator, with its own CMake root and README (includes the vendored zlib, but not the DXC binaries, which are fetched at configure time) | handed to someone outside the project pursuing the translated-shader route. **`src/shader` itself is still live**: `REFII_BUILD_SHADER_PIPELINE` is ON, the launcher runs it at install and from Reinstall → "Classic shaders" (`Godot/src/launcher/shaders/`), and `Engine_ClassicShaders` reads its output for the Classic renderer |

## These zips ARE the record

`98ba332d` and `d5b604b7f` predate this repository's history (it starts at `e19efedf`), so
`git show 98ba332d:<path>` does not work here. For `src/launcher`, `src/renderer` and the
AppImage logic the zips are the only copy in this repository. Do not delete them without first
moving them somewhere durable (for example, a GitHub release asset).

The zips were built from `git ls-files`, so they contain the committed state and nothing
untracked or generated (except `renderer-untracked-recovered-*`, which is exactly that).

## What is NOT in the zips

- **Vendored submodules.** `src/launcher/vendors` (glfw, imgui, stb) and
  `src/renderer/thirdparty` (Plume, Vulkan-Headers, D3D12MemoryAllocator, …) were git
  submodules; their URLs and pinned commits are in `retired-submodules.txt`.

## Turning any of it back on

The build flags that used to switch these on (`REFII_BUILD_LAUNCHER`, `REFII_BUILD_STANDALONE`,
`REFII_BUILD_RENDERER_HOOKS`, `REFII_BUILD_APPIMAGE`) no longer exist in `CMakeLists.txt`.
Restoring one means unzipping its tree back under `src/`, restoring its submodules from
`retired-submodules.txt`, and re-adding its CMake wiring.
