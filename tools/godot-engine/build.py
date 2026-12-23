#!/usr/bin/env python3
"""Build our Godot engine: the .NET editor and export template the game is made with.

    build.py --work DIR --out DIR [--platforms linux,windows] [--arch x86_64] [--jobs N] [--quick] [--tracy DIR]

    build.py --join DIR --out DIR          one release from the output folders of several machines

--work is a folder for the sources and what is compiled, kept between runs so that a second build only does what
changed; allow 25 GB. --out receives the archives, named and laid out as Godot's own releases are, with SHA256SUMS:

    Godot_v4.9-refii_mono_linux_x86_64.zip         the editor for Linux
    Godot_v4.9-refii_mono_win64.zip                the editor for Windows
    Godot_v4.9-refii_mono_export_templates.tpz     the export templates of every platform built

Set REFII_GODOT_ENGINE_DIR to that folder and build the game as usual.

The engine is godotengine/godot at GODOT_COMMIT with engine.patch applied. On Windows, Mesa, the shader compiler of
Godot's Direct3D 12 driver, is built from source too, because ray tracing needs a changed one.

Needs git, Python with the packages scons, mako, pyyaml and packaging, and the .NET 10 SDK. On Linux: GCC or Clang with
Godot's usual development packages and, to build for Windows as well, MinGW-w64 GCC with posix threads, bison and flex.
On Windows, where only the Windows engine is built: Visual Studio's C++ tools, bash, bison and flex. ccache is used when
it is on PATH. --quick leaves out link-time optimisation, for trying a change. --tracy builds in the
Tracy profiler, from a folder with its source; such an engine is for measuring, not for players.

What is downloaded besides Godot is checked against its SHA-256: Microsoft's Agility SDK from nuget.org and the headers
of NVIDIA's Streamline from its GitHub release. None of NVIDIA's DLLs go into the engine.
"""
import argparse, hashlib, os, shutil, stat, subprocess, sys, tempfile, urllib.request, zipfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
VERSION = "4.9-refii"
TEMPLATE_VERSION = "4.9.refii.mono"
GODOT_URL = "https://github.com/godotengine/godot"
GODOT_COMMIT = "1d0a6fe97e8e19781f4915dafa6f745f795ce73e"  # 4.9-dev, 22 December 2026
NIR_URL = "https://github.com/godotengine/godot-nir-static"
NIR_TAG = "25.3.1-3"
AGILITY_URL = "https://api.nuget.org/v3-flatcontainer/microsoft.direct3d.d3d12/1.618.5/microsoft.direct3d.d3d12.1.618.5.nupkg"
AGILITY_SHA256 = "0027fc24f947c48dbded13ada7d280be221eb651644e23a8a476f0f1f0a079dd"
STREAMLINE_URL = "https://github.com/NVIDIA-RTX/Streamline/releases/download/v2.14.16/streamline-sdk-v2.14.16.zip"
STREAMLINE_SHA256 = "32041e51db0cab709a271b72a352281b690c2abbd669a827809401a5dd23956b"
STAMP = ".refii-patch"


def run(command: list, cwd: Path) -> None:
    print("+", " ".join(map(str, command)), flush=True)
    subprocess.run([str(part) for part in command], cwd=cwd, check=True)


def sha256(path: Path) -> str:
    with open(path, "rb") as file:
        return hashlib.file_digest(file, "sha256").hexdigest()


def fetch_godot(source: Path) -> None:
    """Checks Godot out at the pinned commit and applies engine.patch, unless the tree carries this version of it."""
    patch = HERE / "engine.patch"
    digest = sha256(patch)
    stamp = source / STAMP
    if stamp.is_file() and stamp.read_text().strip() == digest:
        return
    if not (source / ".git").is_dir():
        source.mkdir(parents=True, exist_ok=True)
        run(["git", "init", "-q"], source)
        run(["git", "config", "core.autocrlf", "false"], source)
        run(["git", "fetch", "--depth", "1", GODOT_URL, GODOT_COMMIT], source)
    elif not stamp.is_file():
        # Only a tree this script made may be reset below.
        raise SystemExit(f"{source} is not a tree this script made; name another --work folder")
    stamp.write_text("incomplete\n")
    run(["git", "checkout", "-q", "--force", "--detach", GODOT_COMMIT], source)
    run(["git", "clean", "-qfd", "-e", STAMP], source)  # Without -x: bin/ and the compiled objects are ignored files.
    run(["git", "apply", "--whitespace=nowarn", patch], source)
    stamp.write_text(digest + "\n")


def fetch_sdk(name: str, url: str, digest: str, target: Path, wanted: str) -> None:
    """Downloads an SDK, checks it against its SHA-256 and extracts the folder `wanted` of it, or all of it if empty."""
    if (target / (wanted or "build")).is_dir():
        return
    target.mkdir(parents=True, exist_ok=True)
    archive = target / "sdk.zip"
    urllib.request.urlretrieve(url, archive)
    found = sha256(archive)
    if found != digest:
        archive.unlink()
        raise SystemExit(f"{name} checksum mismatch: {found}")
    with zipfile.ZipFile(archive) as package:
        package.extractall(target, [entry for entry in package.namelist() if entry.startswith(wanted)])
    archive.unlink()


def build_nir(source: Path, arch: str, jobs: int, mingw: bool) -> None:
    """Generates godot-nir-static's Mesa tree with the patches in mesa/ in place of its own, and builds it."""
    patches = sorted((HERE / "mesa").glob("*.patch"))
    joined = b"".join(patch.read_bytes() for patch in patches)
    digest = hashlib.sha256(joined).hexdigest()
    stamp = source / STAMP
    if not (stamp.is_file() and stamp.read_text().strip() == digest):
        if not (source / ".git").is_dir():
            run(["git", "clone", "-q", "--depth", "1", "--branch", NIR_TAG, NIR_URL, source], source.parent)
        run(["git", "submodule", "update", "--init", "--depth", "1"], source)  # Mesa. Goes on after a download that broke off.
        folder = source / "godot-patches"
        for old in folder.glob("*.patch"):
            old.unlink()
        # As one file: update_mesa.sh applies its patches in directory order, and goes on when one fails.
        (folder / "refii.patch").write_bytes(joined)
        run(["bash", "update_mesa.sh"], source)
        run(["git", "apply", "--reverse", "--check", patches[-1]], source)
        stamp.write_text(digest + "\n")
    run([*scons(), "platform=windows", f"arch={arch}", f"use_mingw={'yes' if mingw else 'no'}", f"-j{jobs}"], source)


def scons() -> list:
    """SCons from this Python, so that one installed with pip works without its script being on PATH."""
    return [sys.executable, "-m", "SCons"]


def build_target(godot: Path, platform: str, arch: str, target: str, jobs: int, quick: bool, options: list) -> Path:
    """Compiles one binary and returns its path."""
    launcher = "ccache" if shutil.which("ccache") else ""
    command = [*scons(), f"platform={platform}", f"arch={arch}", f"target={target}", "module_mono_enabled=yes",
               *(["optimize=speed", "lto=none", "debug_symbols=no"] if quick else ["production=yes"]), *options, f"-j{jobs}"]
    if launcher:
        command += [f"c_compiler_launcher={launcher}", f"cpp_compiler_launcher={launcher}"]
    run(command, godot)
    built = godot / "bin" / f"godot.{platform}.{target}.{arch}.mono{'.exe' if platform == 'windows' else ''}"
    if not built.is_file():
        raise SystemExit(f"no engine at {built}")
    return built


def build_assemblies(godot: Path, editor: Path, platform: str) -> Path:
    """The C# side of the editor for a platform: Godot's API, the editor tools and the NuGet packages games build with."""
    glue = godot / "modules" / "mono" / "glue"
    if platform == host():
        run([editor, "--headless", "--generate-mono-glue", glue], godot)
    # Packages from an earlier build have the same version, and NuGet would go on using the copy it kept.
    packages = Path(os.environ.get("NUGET_PACKAGES", Path.home() / ".nuget" / "packages"))
    for name in ("godot.net.sdk", "godot.sourcegenerators", "godotsharp", "godotsharpeditor"):
        shutil.rmtree(packages / name / "4.9.0-refii", ignore_errors=True)
    # Not a folder for each platform: the editor tools look for the API in bin/ wherever the output goes.
    out = godot / "bin"
    shutil.rmtree(out / "GodotSharp", ignore_errors=True)
    run([sys.executable, "modules/mono/build_scripts/build_assemblies.py", f"--godot-output-dir={out}",
         f"--godot-platform={platform}"], godot)
    return out / "GodotSharp"


def host() -> str:
    return "windows" if os.name == "nt" else "linuxbsd"


def add(package: zipfile.ZipFile, path: Path, name: str, executable: bool = False) -> None:
    info = zipfile.ZipInfo.from_file(path, name)
    info.compress_type = zipfile.ZIP_DEFLATED
    info.external_attr = (stat.S_IFREG | (0o755 if executable else 0o644)) << 16
    with open(path, "rb") as source, package.open(info, "w", force_zip64=True) as target:
        shutil.copyfileobj(source, target, 1 << 20)


def package_editor(out: Path, platform: str, arch: str, files: dict, sharp: Path, godot: Path) -> Path:
    """Zips an editor the way Godot's releases are: one folder with the binaries and GodotSharp beside them."""
    if platform == "windows":
        folder = f"Godot_v{VERSION}_mono_" + ("win64" if arch == "x86_64" else f"windows_{arch}")
    else:
        folder = f"Godot_v{VERSION}_mono_linux_{arch}"
    archive = out / f"{folder}.zip"
    with zipfile.ZipFile(archive, "w", compresslevel=6) as package:
        for name, path in files.items():
            add(package, path, f"{folder}/{name}", True)
        for path in sorted(sharp.rglob("*")):
            if path.is_file():
                add(package, path, f"{folder}/GodotSharp/{path.relative_to(sharp).as_posix()}")
        for name in ("LICENSE.txt", "COPYRIGHT.txt", "AUTHORS.md"):
            add(package, godot / name, f"{folder}/{name}")
        add(package, HERE / "MERGED.md", f"{folder}/MERGED.md")
    return archive


def write_templates(out: Path, templates: dict) -> Path:
    """Packs export templates, given as {name: path}, the way Godot's releases are."""
    archive = out / f"Godot_v{VERSION}_mono_export_templates.tpz"
    with zipfile.ZipFile(archive, "w", compresslevel=6) as package:
        package.writestr("templates/version.txt", TEMPLATE_VERSION + "\n", zipfile.ZIP_DEFLATED)
        for name, path in sorted(templates.items()):
            add(package, path, f"templates/{name}", True)
    return archive


def write_sums(out: Path, archives: list) -> None:
    with open(out / "SHA256SUMS", "w", newline="\n") as sums:
        for archive in archives:
            line = f"{sha256(archive)}  {archive.name}"
            print(line)
            sums.write(line + "\n")


def join(parts: Path, out: Path) -> None:
    """Puts the editors of several builds together, with one templates archive that has every platform's."""
    archives = []
    for editor in sorted(parts.rglob("*.zip")):
        archives.append(Path(shutil.copy2(editor, out / editor.name)))
    with tempfile.TemporaryDirectory(dir=out) as work:
        templates = {}
        for part in sorted(parts.rglob("*.tpz")):
            with zipfile.ZipFile(part) as package:
                for entry in package.namelist():
                    name = entry.removeprefix("templates/")
                    if name != "version.txt":
                        templates[name] = Path(work) / Path(name).name
                        with package.open(entry) as source, open(templates[name], "wb") as target:
                            shutil.copyfileobj(source, target, 1 << 20)
        if not archives or not templates:
            raise SystemExit(f"{parts} has no engine builds in it")
        archives.append(write_templates(out, templates))
    write_sums(out, archives)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--work", type=Path)
    parser.add_argument("--join", type=Path)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--platforms", default="windows" if os.name == "nt" else "linux,windows")
    parser.add_argument("--arch", default="x86_64", choices=["x86_64", "arm64"])
    parser.add_argument("--jobs", type=int, default=os.cpu_count() or 4)
    parser.add_argument("--quick", action="store_true")
    parser.add_argument("--tracy", type=Path)
    args = parser.parse_args()
    out = args.out.resolve()
    out.mkdir(parents=True, exist_ok=True)
    if args.join:
        join(args.join.resolve(), out)
        return 0
    if not args.work:
        parser.error("--work is required")
    work = args.work.resolve()
    platforms = ["linuxbsd" if name.strip() == "linux" else name.strip() for name in args.platforms.split(",")]
    if not set(platforms) <= {"linuxbsd", "windows"} or host() not in platforms:
        # The C# glue is written by the editor itself, so one that runs here has to be among them.
        parser.error("--platforms takes linux and windows, and must include the one this runs on")
    platforms.sort(key=lambda name: name != host())
    work.mkdir(parents=True, exist_ok=True)

    godot = work / "godot"
    fetch_godot(godot)
    archives, templates = [], {}
    for platform in platforms:
        profiler = ["profiler=tracy", f"profiler_path={args.tracy.resolve()}"] if args.tracy else []
        options = []
        if platform == "windows":
            mingw = os.name != "nt"
            nir, agility, streamline = work / "nir", work / "agility_sdk", work / "streamline_sdk"
            build_nir(nir, args.arch, args.jobs, mingw)
            fetch_sdk("Agility SDK", AGILITY_URL, AGILITY_SHA256, agility, "")
            fetch_sdk("Streamline SDK", STREAMLINE_URL, STREAMLINE_SHA256, streamline, "include")
            if not mingw:
                # Google's OpenGL on Direct3D, only for a card without Vulkan and Direct3D 12. The ready-made library does
                # not link with the C runtime of the MinGW that Linux distributions have.
                run([sys.executable, "misc/scripts/install_angle.py"], godot)
            options = [f"use_mingw={'yes' if mingw else 'no'}", "d3d12=yes", f"angle={'no' if mingw else 'yes'}", f"mesa_libs={nir}",
                       f"agility_sdk_path={agility}", f"streamline_sdk_path={streamline}"]
        run([sys.executable, "misc/scripts/install_accesskit.py"], godot)
        options += profiler
        editor = build_target(godot, platform, args.arch, "editor", args.jobs, args.quick, options)
        template = build_target(godot, platform, args.arch, "template_release", args.jobs, args.quick, options)
        sharp = build_assemblies(godot, editor, platform)
        if platform == "windows":
            suffix = "win64" if args.arch == "x86_64" else f"windows_{args.arch}"
            files = {f"Godot_v{VERSION}_mono_{suffix}.exe": editor,
                     f"Godot_v{VERSION}_mono_{suffix}_console.exe": editor.with_suffix(".console.exe")}
            templates[f"windows_release_{args.arch}.exe"] = template
        else:
            files = {f"Godot_v{VERSION}_mono_linux.{args.arch}": editor}
            templates[f"linux_release.{args.arch}"] = template
        archives.append(package_editor(out, platform, args.arch, files, sharp, godot))

    archives.append(write_templates(out, templates))
    write_sums(out, archives)
    return 0


if __name__ == "__main__":
    sys.exit(main())
