#!/usr/bin/env bash
# Idempotent, non-interactive Linux cloud environment setup for Fable: Return to Albion.
# Installs Clang/LLVM 20 and SDL3/Vulkan/Godot system dependencies, initializes git
# submodules, stages the pinned Godot .NET editor + export template, configures the
# native CMake preset, builds the Lua helper targets used by Refii.Tests, and restores
# NuGet packages.
set -euo pipefail

REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$REPO_ROOT"

# Allow non-interactive bash shells (via BASH_ENV) to pick up any ~/.bashrc exports.
if [ -f "$HOME/.bashrc" ]; then
  sed -i '/case \$- in/,/esac/d' "$HOME/.bashrc" 2>/dev/null || true
fi

# Install required Linux build and runtime packages if any are missing.
if command -v apt-get >/dev/null 2>&1; then
  APT_PACKAGES=(
    clang-20
    lld-20
    llvm-20
    cmake
    ninja-build
    pkg-config
    python3
    ccache
    unzip
    xvfb
    mesa-vulkan-drivers
    libvulkan1
    libvulkan-dev
    libx11-dev
    libx11-xcb-dev
    libxcb1-dev
    libxext-dev
    libxrandr-dev
    libxcursor-dev
    libxfixes-dev
    libxi-dev
    libxss-dev
    libxtst-dev
    libxkbcommon-dev
    libxcursor1
    libxinerama1
    libxrandr2
    libxi6
    libxkbcommon0
    libfontconfig1
    libgl1
    libwayland-dev
    wayland-protocols
    libdecor-0-dev
    libdrm-dev
    libgbm-dev
    libgl1-mesa-dev
    libgles2-mesa-dev
    libegl1-mesa-dev
    libasound2-dev
    libpulse-dev
    libpipewire-0.3-dev
    libdbus-1-dev
    libudev-dev
  )

  # The game targets .NET 10. Left alone where an SDK is installed another way, or this system has no package of it.
  if ! dotnet --list-sdks 2>/dev/null | grep -q '^10\.' && apt-cache show dotnet-sdk-10.0 >/dev/null 2>&1; then
    APT_PACKAGES+=(dotnet-sdk-10.0)
  fi

  MISSING_PACKAGES=()
  for pkg in "${APT_PACKAGES[@]}"; do
    if ! dpkg-query -W -f='${Status}\n' "$pkg" 2>/dev/null | grep -q '^install ok installed$'; then
      MISSING_PACKAGES+=("$pkg")
    fi
  done

  if [ "${#MISSING_PACKAGES[@]}" -gt 0 ]; then
    sudo apt-get update
    sudo DEBIAN_FRONTEND=noninteractive apt-get install -y --no-install-recommends "${MISSING_PACKAGES[@]}"
  fi
fi

# Initialize all git submodules recursively (parallelized for faster cold checkouts).
git submodule update --init --recursive --depth 1 --jobs 8

# Map host architecture to the CMake preset and Godot fetch architecture names.
case "$(uname -m)" in
  x86_64|amd64)
    GODOT_ARCH="x86_64"
    CMAKE_PRESET="linux-amd64-debug-netplay"
    ;;
  aarch64|arm64)
    GODOT_ARCH="arm64"
    CMAKE_PRESET="linux-arm64-debug-netplay"
    ;;
  *)
    echo "Unsupported Linux architecture: $(uname -m)" >&2
    exit 1
    ;;
esac

# Stage the pinned Godot .NET editor and Linux export template into tools/godot/.
# refii_fetch_godot.cmake verifies SHA-256 checksums and uses a stamp file for idempotency.
tmp_cmake="$(mktemp --suffix=.cmake)"
trap 'rm -f "$tmp_cmake"' EXIT
cat > "$tmp_cmake" <<'EOF'
include("${REPO_ROOT}/cmake/refii_fetch_godot.cmake")
refii_fetch_godot("linux" "${GODOT_ARCH}" "linux" "${GODOT_ARCH}" "${REPO_ROOT}/tools/godot" "${REPO_ROOT}/tools/cache" _godot)
message(STATUS "Staged Godot: ${_godot}")
EOF
# The engine is our own build (tools/godot-engine): from REFII_GODOT_ENGINE_DIR, or from its release once there is one.
# Without it the native code still builds, but the C# does not: Godot's packages come with the editor.
GODOT_STAGED=1
cmake -DREPO_ROOT="$REPO_ROOT" -DGODOT_ARCH="$GODOT_ARCH" -P "$tmp_cmake" || GODOT_STAGED=0

# Configure the native CMake preset and build the fast Lua tool targets required by Refii.Tests.
cmake --preset "$CMAKE_PRESET"
cmake --build --preset "$CMAKE_PRESET" --target refii_luadec refii-luac32

# Restore NuGet dependencies for the Godot launcher, build cache tool, and test suite.
if [ "$GODOT_STAGED" = 1 ]; then
  dotnet restore Godot/refii-launcher.sln
else
  echo "setup: no engine to stage, so the C# projects were not restored. Build one with tools/godot-engine/build.py" \
       "and set REFII_GODOT_ENGINE_DIR to its output folder." >&2
fi
