#!/usr/bin/env python3
"""Build Android export templates from our own Godot engine with this folder's patches.

    build-templates.py --work DIR --out DIR [--jobs N]

--work is a folder of its own for the engine's source and what is compiled, kept between runs; allow 15 GB. Do not give it
the desktop engine's folder: the patches here change shared code. The source is what tools/godot-engine/build.py uses
(Godot at its pinned commit with engine.patch), with the patches of 4.9/ applied in name order. --out receives
android_debug.apk, android_source.zip and version.txt, for arm64. tools/android/export-apk.py exports with --export-debug, so
the debug library is the only one the game ships.

The build needs Python with SCons, JDK 17 as JAVA_HOME or on PATH, and ANDROID_HOME pointing at an SDK with NDK r29
(29.0.14206865), platform 36 and build-tools 36.1.0. Swappy (frame pacing) is downloaded from Godot's own release of it.
"""
import argparse, hashlib, importlib.util, os, re, shutil, sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
PATCHES = HERE / "4.9"
# Beside the templates: the patches they were built with. build-apk.py compares it with this folder's,
# so a patch added later is not left out of every APK by templates built before it.
PATCHES_RECORD = "patches.txt"
ENGINE = HERE.parents[1] / "godot-engine"


def patch_record() -> str:
    """The patches as the templates record them, the engine's own first: one "<sha256>  <name>" line each."""
    return "".join(f"{hashlib.sha256(patch.read_bytes()).hexdigest()}  {patch.name}\n"
                   for patch in [ENGINE / "engine.patch", *sorted(PATCHES.glob("*.diff"))])


def engine_tool():
    """tools/godot-engine/build.py as a module."""
    spec = importlib.util.spec_from_file_location("godot_engine_build", ENGINE / "build.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def fetch(engine, source: Path) -> None:
    """The engine's source with this folder's patches, unless the tree carries this version of both."""
    stamp = source / ".refii-android-patches"
    record = patch_record()
    if stamp.is_file() and stamp.read_text(encoding="utf-8") == record:
        return
    stamp.unlink(missing_ok=True)
    if (source / engine.STAMP).is_file():
        (source / engine.STAMP).write_text("incomplete\n")  # So that it takes the old patches out first.
    engine.fetch_godot(source)
    for patch in sorted(PATCHES.glob("*.diff")):
        engine.run(["git", "apply", "--whitespace=nowarn", patch], source)
    stamp.write_text(record, encoding="utf-8")


def build(engine, source: Path, jobs: int, gradle_archive: Path | None) -> Path:
    """Compiles the arm64 library and packs the templates with Gradle, from its own archive if there is one here. Returns the folder they are in."""
    if not (source / "thirdparty/swappy-frame-pacing/arm64-v8a/libswappy_static.a").is_file():
        engine.run([sys.executable, "misc/scripts/install_swappy_android.py"], source)
    launcher = "ccache" if shutil.which("ccache") else ""
    options = [f"c_compiler_launcher={launcher}", f"cpp_compiler_launcher={launcher}"] if launcher else []
    engine.run([*engine.scons(), "platform=android", "arch=arm64", "target=template_debug", "module_mono_enabled=yes",
                "production=yes", "swappy=yes", *options, f"-j{jobs}"], source)
    lib = source / "platform/android/java/lib/libs/debug/arm64-v8a/libgodot_android.so"
    if not lib.is_file():
        raise SystemExit(f"no library at {lib}")
    java = source / "platform/android/java"
    if gradle_archive:
        wrapper = java / "gradle/wrapper/gradle-wrapper.properties"
        wrapper.write_text(re.sub(r"(?m)^distributionUrl=.*$", "distributionUrl=" + gradle_archive.resolve().as_uri(),
                                  wrapper.read_text(encoding="utf-8")), encoding="utf-8")
    gradle = ["cmd", "/c", "gradlew.bat"] if os.name == "nt" else ["sh", "./gradlew"]
    engine.run([*gradle, "--no-daemon", "generateGodotMonoTemplates"], java)
    return source / "bin"


def collect(built: Path, out: Path, version: str) -> None:
    """The templates under the names Godot's exporter looks for."""
    out.mkdir(parents=True, exist_ok=True)
    shutil.copy2(built / "android_monoDebug.apk", out / "android_debug.apk")
    shutil.copy2(built / "android_source.zip", out / "android_source.zip")
    (out / "version.txt").write_text(version + "\n", encoding="utf-8")
    (out / PATCHES_RECORD).write_text(patch_record(), encoding="utf-8")
    print(f"templates -> {out}")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--work", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--gradle-archive", type=Path, help="a gradle-8.14.5-bin.zip, for a machine that cannot download it")
    parser.add_argument("--jobs", type=int, default=os.cpu_count() or 4)
    args = parser.parse_args()
    if not os.environ.get("ANDROID_HOME"):
        raise SystemExit("set ANDROID_HOME to an Android SDK with NDK r29")
    engine = engine_tool()
    source = args.work.resolve() / "godot"
    fetch(engine, source)
    collect(build(engine, source, args.jobs, args.gradle_archive), args.out, engine.TEMPLATE_VERSION)
    return 0


if __name__ == "__main__":
    sys.exit(main())
