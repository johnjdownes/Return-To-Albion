#!/usr/bin/env python3
"""Build the Windows x86_64 export template from Godot 4.7.1-stable with this folder's patches.

    build-templates.py --godot-source DIR --nir-source DIR --out FILE [--jobs N] [--mingw]

--godot-source is a Godot 4.7.1-stable source tree, and --nir-source a checkout of
godotengine/godot-nir-static at tag 25.3.1-3 with its mesa submodule. Mesa is the shader compiler
Godot's Direct3D 12 driver links; it is always built here, from source, because the ray tracing
patch needs a changed one. The patches are applied in name order, and a tree that already carries
them is left as it is. --out receives the template: a stand-in for the official
windows_release_x86_64.exe.

Needs SCons, git, bash and Python on PATH, with the Python packages mako, pyyaml and packaging, and
either Visual Studio's C++ tools or, with --mingw (the only choice on Linux), MinGW-w64 GCC with
posix threads. The Agility SDK is fetched from nuget.org and checked against its SHA-256. Screen
reader, ANGLE and WinRT support come from Godot's own install scripts, as in the official build.
"""
import argparse, hashlib, os, shutil, subprocess, sys, urllib.request, zipfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
GODOT_COMMIT = "a13da4f"  # 4.7.1-stable
AGILITY_URL = "https://api.nuget.org/v3-flatcontainer/microsoft.direct3d.d3d12/1.618.5/microsoft.direct3d.d3d12.1.618.5.nupkg"
AGILITY_SHA256 = "0027fc24f947c48dbded13ada7d280be221eb651644e23a8a476f0f1f0a079dd"
MESA_PATCHES = HERE / "mesa"


def run(command: list, cwd: Path) -> None:
    print("+", " ".join(map(str, command)), flush=True)
    subprocess.run([str(part) for part in command], cwd=cwd, check=True)


def apply_patches(source: Path) -> None:
    """Applies this folder's engine patches in name order, leaving out those the tree already carries."""
    head = subprocess.run(["git", "rev-parse", "HEAD"], cwd=source, capture_output=True, text=True, check=True)
    if not head.stdout.startswith(GODOT_COMMIT):
        raise SystemExit(f"{source} is not at Godot 4.7.1-stable ({GODOT_COMMIT})")
    for patch in sorted(HERE.glob("*.diff")):
        reverse = subprocess.run(["git", "apply", "--reverse", "--check", str(patch)], cwd=source, capture_output=True)
        if reverse.returncode == 0:
            print(f"already applied: {patch.name}")
            continue
        run(["git", "apply", "--check", patch], source)
        run(["git", "apply", patch], source)


def build_nir(source: Path, scons: str, jobs: int, mingw: bool) -> None:
    """Generates godot-nir-static's Mesa tree with the patches in mesa/ in place of its own, and builds it."""
    folder = source / "godot-patches"
    for old in folder.glob("*.patch"):
        old.unlink()
    # As one file: update_mesa.sh applies its patches in directory order, and goes on when one fails.
    patches = sorted(MESA_PATCHES.glob("*.patch"))
    (folder / "refii.patch").write_bytes(b"".join(patch.read_bytes() for patch in patches))
    run(["bash", "update_mesa.sh"], source)
    run(["git", "apply", "--reverse", "--check", patches[-1]], source)
    run([scons, "platform=windows", "arch=x86_64", f"use_mingw={'yes' if mingw else 'no'}", f"-j{jobs}"], source)


def fetch_agility(target: Path) -> None:
    if (target / "build").is_dir():
        return
    target.mkdir(parents=True, exist_ok=True)
    archive = target / "agility.zip"
    urllib.request.urlretrieve(AGILITY_URL, archive)
    digest = hashlib.sha256(archive.read_bytes()).hexdigest()
    if digest != AGILITY_SHA256:
        raise SystemExit(f"Agility SDK checksum mismatch: {digest}")
    with zipfile.ZipFile(archive) as package:
        package.extractall(target)
    archive.unlink()


def install_optional(source: Path) -> None:
    """The libraries the official template has besides Direct3D 12, from the scripts in Godot's own tree."""
    for name in ("accesskit", "angle", "winrt"):
        run([sys.executable, f"misc/scripts/install_{name}.py"], source)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--godot-source", type=Path, required=True)
    parser.add_argument("--nir-source", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--scons", default="scons")
    parser.add_argument("--jobs", type=int, default=os.cpu_count() or 4)
    parser.add_argument("--mingw", action="store_true", default=os.name != "nt")
    args = parser.parse_args()
    godot, nir = args.godot_source.resolve(), args.nir_source.resolve()

    apply_patches(godot)
    build_nir(nir, args.scons, args.jobs, args.mingw)
    agility = godot / "bin" / "agility_sdk"
    fetch_agility(agility)
    install_optional(godot)
    run([args.scons, "platform=windows", "arch=x86_64", "target=template_release", "module_mono_enabled=yes",
         "production=yes", "d3d12=yes", f"use_mingw={'yes' if args.mingw else 'no'}", f"mesa_libs={nir}",
         f"agility_sdk_path={agility}", f"-j{args.jobs}"], godot)
    built = godot / "bin" / "godot.windows.template_release.x86_64.mono.exe"
    if not built.is_file():
        raise SystemExit(f"no template at {built}")
    args.out.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(built, args.out)
    print(f"template -> {args.out}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
