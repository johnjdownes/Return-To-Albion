"""Cuts the region medallions out of the medallion sheet for Fable 2's picture world map.

Usage: cut_medallions.py <sheet.png> <out_dir>

Each medallion is a gold-rimmed disc on the sheet. CIRCLES gives each disc's centre and rim
radius in sheet pixels (1536x1024 sheet), measured by fitting a circle to the gold rim. Each is
cropped just outside the rim, given a smooth round alpha edge so the sheet's backdrop is gone,
and written as <out_dir>/<id>.png at SIZE x SIZE, with <out_dir>/<id>_faded.png beside it: the same
medallion with its colour drawn out, for a region not yet visited. Both are made here so the game reads
imported textures and does no pixel work when the map opens.
"""
import sys

import numpy as np
from PIL import Image

SIZE = 128
# How far the faded copy's colour is drawn out (0 keeps it, 1 is grey); the luma weights are the game's.
FADE = 0.85
# Rim radius to the outer edge of the gold, beyond the fitted rim centre line.
RIM_OUTSET = 5.0

# (id, centre x, centre y, rim radius) in sheet pixels, in the sheet's reading order.
CIRCLES = [
    ("bandit_coast", 183.0, 129.2, 119.0),
    ("bloodstone", 478.8, 128.5, 120.2),
    ("bower_lake", 765.8, 131.2, 119.8),
    ("bowerstone_cemetery", 1054.5, 131.2, 120.5),
    ("bowerstone_market", 1344.0, 132.0, 120.5),
    ("bowerstone_old_town", 183.8, 386.2, 119.8),
    ("brightwood", 480.0, 386.2, 119.0),
    ("fairfax_gardens", 765.8, 387.0, 119.8),
    ("guild_cave", 1054.5, 387.0, 120.5),
    ("oakfield", 1345.5, 387.8, 120.5),
    ("rookridge", 184.5, 642.8, 120.5),
    ("westcliff", 480.0, 640.8, 120.5),
    ("wraithmarsh", 766.5, 642.8, 120.5),
    ("knothole_island", 1055.2, 642.8, 119.2),
    ("snowglobe", 1345.5, 643.5, 120.5),
    ("cursed_skull", 480.8, 896.5, 119.8),
    ("tattered_spire", 767.2, 898.5, 119.8),
    ("colosseum", 1054.5, 896.5, 120.5),
]


def cut(sheet: Image.Image, cx: float, cy: float, radius: float) -> Image.Image:
    edge = radius + RIM_OUTSET
    half = edge + 2.0
    box = (round(cx - half), round(cy - half), round(cx + half), round(cy + half))
    crop = sheet.crop(box).convert("RGBA")
    # Supersampled round mask: 1 inside the rim's outer edge, a one-pixel soft fall-off.
    scale = 4
    w, h = crop.size
    ys, xs = np.mgrid[0 : h * scale, 0 : w * scale]
    lx = (xs + 0.5) / scale - (cx - box[0])
    ly = (ys + 0.5) / scale - (cy - box[1])
    d = np.sqrt(lx * lx + ly * ly)
    a = np.clip(edge - d + 0.5, 0.0, 1.0)
    a = a.reshape(h, scale, w, scale).mean(axis=(1, 3))
    rgba = np.asarray(crop).copy()
    rgba[..., 3] = (a * 255).round().astype(np.uint8)
    return Image.fromarray(rgba).resize((SIZE, SIZE), Image.LANCZOS)


def fade(image: Image.Image) -> Image.Image:
    rgba = np.asarray(image).astype(np.float32)
    grey = rgba[..., 0] * 0.299 + rgba[..., 1] * 0.587 + rgba[..., 2] * 0.114
    for channel in range(3):
        rgba[..., channel] += (grey - rgba[..., channel]) * FADE
    return Image.fromarray(np.clip(rgba + 0.5, 0, 255).astype(np.uint8))


def main() -> None:
    sheet = Image.open(sys.argv[1]).convert("RGBA")
    if sheet.size != (1536, 1024):
        raise SystemExit(f"expected the 1536x1024 sheet, got {sheet.size}")
    for name, cx, cy, radius in CIRCLES:
        medallion = cut(sheet, cx, cy, radius)
        medallion.save(f"{sys.argv[2]}/{name}.png", optimize=True)
        fade(medallion).save(f"{sys.argv[2]}/{name}_faded.png", optimize=True)


if __name__ == "__main__":
    main()
