<div align="center">

<img src="Godot/assets/launcher/fable.png" alt="Fable: Return to Albion Icon" width="128" height="128" />

# Fable: Return to Albion

**A native PC and Android remake of Fable II and Fable III**

[![Platform](https://img.shields.io/badge/Platform-Windows%20%7C%20Linux%20%7C%20Android%20ARM64-blue.svg)](#supported-titles)
[![Engine](https://img.shields.io/badge/Engine-Godot%204.7.1%20.NET-478cbf?logo=godotengine&logoColor=white)](https://godotengine.org)
[![C++](https://img.shields.io/badge/C%2B%2B-23-00599C?logo=cplusplus&logoColor=white)](#prerequisites)
[![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)](#prerequisites)
[![Rust](https://img.shields.io/badge/RexNet-Rust%201.88%2B-dea584?logo=rust&logoColor=white)](#prerequisites)
[![Recompiler](https://img.shields.io/badge/Recompiler-ReXGlue%20SDK-ff69b4)](https://github.com/rexglue/rexglue-sdk)
[![License](https://img.shields.io/badge/License-GPL--2.0%20%2F%20MIT-green.svg)](#licensing)

[![Linux x86_64](https://github.com/johnjdownes/Return-To-Albion/actions/workflows/linux-x86_64.yml/badge.svg?branch=main)](https://github.com/johnjdownes/Return-To-Albion/actions/workflows/linux-x86_64.yml)
[![Linux ARM64](https://github.com/johnjdownes/Return-To-Albion/actions/workflows/linux-arm64.yml/badge.svg?branch=main)](https://github.com/johnjdownes/Return-To-Albion/actions/workflows/linux-arm64.yml)
[![Windows x86_64](https://github.com/johnjdownes/Return-To-Albion/actions/workflows/windows-x86_64.yml/badge.svg?branch=main)](https://github.com/johnjdownes/Return-To-Albion/actions/workflows/windows-x86_64.yml)
[![Windows ARM64](https://github.com/johnjdownes/Return-To-Albion/actions/workflows/windows-arm64.yml/badge.svg?branch=main)](https://github.com/johnjdownes/Return-To-Albion/actions/workflows/windows-arm64.yml)
[![Latest build](https://img.shields.io/github/v/release/johnjdownes/Return-To-Albion?include_prereleases&label=latest%20build)](https://github.com/johnjdownes/Return-To-Albion/releases)

<p align="center">
  <a href="#about-the-project">About</a> •
  <a href="#features">Features</a> •
  <a href="#supported-titles">Supported titles</a> •
  <a href="#quick-start-for-players">Quick start</a> •
  <a href="#building-from-source">Building from source</a> •
  <a href="#build-settings">Build settings</a> •
  <a href="#contributing">Contributing</a>
</p>

</div>

> [!NOTE]
> This project is based on [Fable: Return to Albion](https://github.com/Fable2Recomp/Fable-Return-to-Albion) by the [Fable2Recomp](https://github.com/Fable2Recomp) team. Ryan Matthew Fisher ([Loreaxe](https://github.com/Loreaxe)), Matthew ([adarec1994](https://github.com/adarec1994)) and [Mirai-Miki](https://github.com/Mirai-Miki) created it with the other Return to Albion contributors. The recompiled game code, the Godot engine layer, the launcher and the build system all come from their work. This repository continues from their code, and their copyright notice in [LICENSE](LICENSE) still applies.

---

## About the project

Return to Albion is a source-level remake and static recompilation of Lionhead's Fable II and Fable III. It runs on PC (Windows or Linux) and on Android ARM64 devices.

It isn't an emulator. The original Xbox 360 PowerPC code is decompiled and recompiled ahead of time into native machine code with the [ReXGlue](https://github.com/rexglue/rexglue-sdk) SDK. Quests, character progression, AI behaviour trees, physics and world state all run as that native code.

Everything around the simulation is new and lives in Godot 4.7.1 (.NET). That covers rendering, the frame rate (decoupled from the game logic, so high-refresh monitors work), 21:9 and 32:9 ultrawide support, menus, input mapping, accessibility settings, co-op through the Rust RexNet netplay library, and hot-reloadable mods.

```mermaid
flowchart LR
    subgraph Input ["Player's Game Files"]
        ISO["Fable 2 / 3 ISO or Disc"]
        TU["Title Update (.xexp)"]
    end

    subgraph Launcher ["Return to Albion Launcher"]
        Wizard["Title Selector & Setup Wizard"]
        Codegen["ReXGlue Recompiler Engine"]
        Zig["Bundled Zig / Clang Toolchain"]
    end

    subgraph Runtime ["Native Execution Closure"]
        NativeLib["librefii_generated (.dll / .so)"]
        RexNet["RexNet Multiplayer Module"]
        Godot["Godot 4.7.1 .NET Engine"]
    end

    subgraph Output ["Experience"]
        Display["High-FPS Display (120Hz+ / 4K)"]
        AudioInput["Spatial Audio & Modern Controls"]
    end

    ISO --> Wizard
    TU --> Wizard
    Wizard --> Codegen
    Codegen --> Zig
    Zig --> NativeLib
    NativeLib <--> Godot
    RexNet <--> Godot
    Godot --> Display
    Godot --> AudioInput
```

> [!IMPORTANT]
> Return to Albion ships no game assets and no proprietary code. You need your own legitimately acquired copy of Fable II or Fable III and its title update. The launcher compiles the game code from those files on your own machine.

---

## Features

### Graphics

Rendering is scene-referred HDR with physically based materials. Lighting follows the time of day and the weather, and there's volumetric fog, light shafts, an animated sky and simulated water.

There are five presets (Ultra Low, Low, Balanced, High and Ultra), and you can change any setting on its own after picking one. Among the options:

- FSR 1.0 and FSR 2.2 upscaling
- TAA with specular anti-aliasing (on by default at High and Ultra)
- GTAO ambient occlusion
- SDFGI global illumination, with a separate quality setting for its probe rays and convergence speed
- light shaft quality, so quarter-resolution shafts can take more samples
- dynamic resolution with a target frame rate
- an estimated VRAM bar that updates as you change settings
- an HDR calibration screen

Game textures can be upscaled with Real-ESRGAN models (not yet in the Windows ARM64 build). You add or remove models from Manage Models in the launcher's settings. On Ultra the upscaled textures are compressed to BC7.

Shaders are compiled on a warm-up screen before you reach the world, so there's less stutter the first time an effect appears. The built-in benchmark records frame times along with the settings that produced them.

#### DLSS, Frame Generation and ray-traced shadows (experimental)

Three more graphics options need a patched version of the Godot engine. The normal downloads don't have them, and they're all off by default:

| Option | What it does | Needs |
| :--- | :--- | :--- |
| NVIDIA DLSS | Upscaling, or anti-aliasing at full resolution (DLAA) | An RTX card |
| Frame Generation | Adds 1, 2 or 3 generated frames for every drawn one (2x, 3x, 4x) | RTX 40 series for 2x, RTX 50 series for 3x and 4x |
| Ray-traced sun shadows | Finds the sun's shadows by tracing rays, at three quality levels | A card with ray tracing, any make |

They only work on Windows x86_64 with Direct3D 12. Without the right card, the game falls back to FSR 2.2 and ordinary shadows.

So far they've only been tested in software, never on a real graphics card, and NVIDIA's licence terms still have to be settled before a public release. To try them, see [Building with the patched engine](#building-with-the-patched-engine).

### Photo mode

Photo mode can render at a higher resolution than the screen (supersampling), and has depth of field, composition guides and an in-game gallery of your shots.

### Controls and accessibility

- Keyboard and mouse, Xbox, PlayStation and Steam Deck controls, with on-screen button glyphs to match the device
- Vibration strength, gyro aiming on DualSense, and a gamepad camera response curve
- A low-latency mode
- Field of view, camera distance and camera shake settings
- HUD scale and safe zone, subtitles, and a colour-blind filter with adjustable strength
- An audio tab with a dynamic range setting
- A size setting for the launcher itself

### Saves

Press F9 to quicksave and F8 to quickload. The launcher's Saves tab lets you manage save slots, and every save is written atomically, so a crash part-way through can't corrupt the file you already had.

### Co-op

Fable II supports local two-player co-op on a shared screen and online co-op over RexNet, a peer-to-peer library written in Rust. Online sessions use join codes. There's a connection quality badge, a way to rejoin after a drop, a block list and text chat.

### Mods

Mods use the native `.f2mod` format, with conflict detection and archetype inheritance. Title update patches (`.gdb.tu`) and Babel localisation overlays (`.babel.csv`) are supported, and code hooks, assets and shaders reload while the game runs. Mod loadouts let you save a set of mods and switch between sets.

### Android

The Android ARM64 build needs Android 12 or later and roughly a Snapdragon 855 or better. You can play with touch controls, which can be rearranged, or with a Bluetooth Xbox or PlayStation controller.

---

## Supported titles

| Title | Supported version / media ID | Title update | Status |
| :--- | :--- | :--- | :--- |
| Fable II (GOTY / Standard) | `716F0A0D` (USA / Europe)<br>`05FBECEA` (Russia)<br>`1358B1A4` (France)<br>`772E8EE8` (Spain)<br>`51F48E54` (Italy)<br>`1D1F480C` (Germany, untested) | `TU_16L61VH_0000038000000.000000000008Q`<br>`TU_16L61VH_0000044000000.0000000000091`<br>`TU_16L61VH_000003C000000.000000000008R` (untested)<br>`TU_16L61VH_000003K000000.000000000008T`<br>`TU_16L61VH_000003O000000.000000000008U`<br>`TU_16L61VH_000003G000000.000000000008S` (untested)<br>*(or standalone `default.xexp`)* | Fully playable |
| Fable III | `4D5308D6` / `0299632C` | Title Update 1 / 2 | In development |

More regional pressings and languages will be added over time.

---

## Quick start for players

1. Download the latest release archive (`Fable Return to Albion-<platform>-<arch>.zip`) from the [Releases](https://github.com/johnjdownes/Return-To-Albion/releases) page.
2. Extract it to any folder.
3. Run `Fable Return to Albion.exe` on Windows or `./Fable Return to Albion.x86_64` on Linux.
4. Pick Fable II or Fable III.
5. Point the setup wizard at your dumped disc image (`.iso`) and title update (`default.xexp` or the TU package).
6. Click Install & Recompile. The launcher extracts the assets, verifies them, generates the code and compiles your native build of the game. This takes a while the first time.
7. Click Launch Game.

---

## Building from source

### Prerequisites

| Tool | Version | Used for |
| :--- | :--- | :--- |
| Clang / LLVM | `20.0+` (`clang` and `clang++`) | The native C++ engine libraries and the ReXGlue core |
| CMake | `3.25+` | Build configuration |
| Ninja | `1.11+` | Running the build |
| .NET SDK | `8.0+` | The Godot launcher and the test suite |
| Rust | `1.88+` (`cargo` and `rustc`) | The `rexnet-core` multiplayer module |
| Git | `2.30+` | Source control and submodules |

> [!NOTE]
> The first build downloads, checksums and caches everything else in `tools/`, including the pinned Godot 4.7.1 (.NET) binary, its export templates and the Zig 0.16 toolchain.

### 1. Clone the repository

Clone recursively so you get the ReXGlue SDK and the other dependencies:

```bash
git clone --recursive https://github.com/johnjdownes/Return-To-Albion.git
cd Return-To-Albion
```

If you cloned without `--recursive`, fetch the submodules with:

```bash
git submodule update --init --recursive
```

### 2. Configure with a CMake preset

Windows (x86_64):

```powershell
cmake --preset win-amd64-debug-netplay
```

Linux (x86_64):

```bash
cmake --preset linux-amd64-debug-netplay
```

The full list of presets:

- `win-amd64-{debug,release,relwithdebinfo}-netplay`
- `win-arm64-{debug,release,relwithdebinfo}-netplay`
- `linux-amd64-{debug,release,relwithdebinfo}-netplay`
- `linux-arm64-{debug,release,relwithdebinfo}-netplay`

### 3. Build and package

```bash
cmake --build --preset win-amd64-debug-netplay
```

A preset build compiles the native libraries, stages the Godot runtime into `Godot/build/x86_64/`, runs the tests and writes the distributable zip to `out/package/`.

### Building with the patched engine

The game runs on the official Godot 4.7.1 (.NET). For DLSS, Frame Generation and ray-traced shadows, only the Windows export template is swapped for one built from the same Godot version with our patches; the editor stays the official one.

1. Build the template with `tools/windows/godot-patches/build-templates.py`. The [README beside it](tools/windows/godot-patches/README.md) lists the patches and what the script needs.
2. Package the game with it:

   ```powershell
   cmake --preset win-amd64-release-netplay -DREFII_RTX_TEMPLATE=C:/path/to/windows_release_x86_64.exe
   cmake --build --preset win-amd64-release-netplay
   ```

The build downloads NVIDIA's DLLs, checks them against a fixed hash and puts them beside the game. They're never committed to this repository. What to test, and the open licence questions, are in [docs/dlss-plan.md](docs/dlss-plan.md).

---

## Build settings

Builds go through a content-addressed cache in `tools/build_cache`, so a rebuild with nothing changed takes about a second. These CMake variables and environment variables change what a build does.

### CMake variables

| CMake variable | Default | What it does |
| :--- | :--- | :--- |
| `-DREFII_PACKAGE=OFF` | `ON` | Skips the Godot release export and the zip. This cuts an iteration from about 15 minutes to about 4 seconds, which is what you want while editing C++ hooks or host bridge code. |
| `-DREFII_STAGE_GODOT_BUILD=ON` | `ON` | Copies the built `.dll` / `.so` libraries into `Godot/build/<arch>/bin`, where the Godot editor and the launcher pick them up straight away. |
| `-DREFII_CHECK_SHADERS=ON` | `OFF` | Compiles every `.gdshader` file during the build, so shader errors fail the build instead of showing up in game. |
| `-DREFII_RTX_TEMPLATE=<path>` | empty | Packages with a patched Godot export template and NVIDIA's DLLs (Windows x86_64 only). See [Building with the patched engine](#building-with-the-patched-engine). |
| `-DREFII_BUILD_TRACY_CAPTURE=ON` | `OFF` | Builds the standalone `tracy-capture` tool for CPU and GPU timeline profiling. |
| `-DREFII_DEV_SKIP_GAMECODE_REBUILD=ON` | `OFF` | For developers. Lets the launcher reuse a game build you already have instead of recompiling the game code. |

### Environment variables

| Environment variable | What it does |
| :--- | :--- |
| `REFII_NO_BUILD_CACHE=1` | Turns off the test and packaging cache, so the export, staging and zip all run from scratch. |
| `REFII_FORCE_TESTS=1` | Runs every test even when the cache says nothing has changed since the last pass. |
| `REFII_NO_TESTS=1` | Skips the GdUnit4 tests during MSBuild (`dotnet build Godot/refii-launcher.csproj -p:REFII_NO_TESTS=1`) and, when set in the environment, before packaging. The GitHub builds set it. Local builds leave it unset and run the tests. |
| `REFII_GODOT_IMPORT_TIMEOUT_SECONDS=<n>` | Time limit in seconds for the Godot asset import during packaging. Default 900 (15 minutes). If it runs out, the import is stopped and packaging carries on. A value that isn't a whole number from 1 to 86400 uses the default. |
| `REFII_GODOT_EXPORT_TIMEOUT_SECONDS=<n>` | Time limit in seconds for the Godot release export during packaging. Default 900 (15 minutes). If it runs out, packaging fails unless the exported files check out. Same rules for the value as above. |
| `REFII_DEBUG_PORT=1` | Opens the local debug channel when the game starts (see below). |

### Tests

C# and C++ both build with warnings treated as errors (`-warnaserror`).

```powershell
# Run the whole test suite (about 4,800 tests)
dotnet test Godot/

# Build the launcher and run the tests through the test cache
dotnet build Godot/refii-launcher.csproj -warnaserror
```

### Debugging a running game

The game has a debug channel that is off by default. Start the game with `REFII_DEBUG_PORT=1`, or set `debug_channel = true` in the runtime config, and it listens on a local port. `tools/refii_debug.py` talks to it. For example, `python tools/refii_debug.py tangentframe` reports which way the normal-map tangents face on the meshes currently loaded.

---

## Discord presence

While the game runs, Discord shows which title you're playing (Fable 2: Return to Albion or Fable 3: Return to Albion) and where you are, such as Bowerstone Market or Oakfield.

To turn it off, set this in `refii.toml` or `config.cfg`:

```toml
discord_presence = false
```

---

## Contributing

Contributions are welcome at any level. Shader work, PowerPC decompilation, UI, recreating gameplay and documentation all need people.

1. Fork the repository and create a feature branch (`git checkout -b feature/my-change`).
2. Follow the coding standards. C# targets .NET 8, stays NativeAOT-compatible and avoids allocations on hot paths. C++ is C++23, formatted with clang-format. All tests must pass with 0 warnings (`-warnaserror`).
3. Open a pull request that says what you changed and how you tested it.

---

## Licensing

- The Refii engine and launcher are under the [MIT License](LICENSE).
- The ReXGlue SDK includes the GNU binutils PowerPC disassembler, which is GPL-2.0-or-later.
- License notices for Godot, SDL3, Tracy and the other bundled libraries are in `THIRD_PARTY_NOTICES.txt`.
