#!/usr/bin/env python3
"""Export the Fable 2 world map art the game loads from the upscaled source.

The source (`source/albion_4096.webp`) is the user's illustrated Albion map, upscaled to 4096 x 4096. It is
square with an empty sea strip painted along its foot (where the downloadable-content places once stood).
The full-screen map lists those places beside the map instead, so the strip is cut off just below the
divider line, which then serves as the frame's bottom edge, and the rest is scaled to 2560 pixels wide:
sharp on a 4K screen while costing about a third of the source's video memory.

The marker data (`Godot/assets/ui/worldmap/albion.json`) keeps its design units from the 1254-pixel
original: its `size` is that original's width and the cropped height in the same units (1254 x 1007), so
no marker moves.

Usage: python3 tools/worldmap/export_map.py
"""

from pathlib import Path

from PIL import Image

HERE = Path(__file__).resolve().parent
SOURCE = HERE / "source" / "albion_4096.webp"
TARGET = HERE.parent.parent / "Godot" / "assets" / "ui" / "worldmap" / "albion.webp"

# The first source row below the divider line over the empty strip (the line spans rows ~3252-3286).
CROP_BOTTOM = 3288
WIDTH = 2560


def main() -> None:
    art = Image.open(SOURCE).convert("RGB")
    cropped = art.crop((0, 0, art.width, CROP_BOTTOM))
    height = round(CROP_BOTTOM * WIDTH / art.width)
    out = cropped.resize((WIDTH, height), Image.LANCZOS)
    out.save(TARGET, lossless=True, quality=100, method=6)
    print(f"wrote {TARGET} ({WIDTH} x {height})")


if __name__ == "__main__":
    main()
