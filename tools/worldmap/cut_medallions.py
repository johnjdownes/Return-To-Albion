"""Cuts the region medallions out of the medallion sheet for Fable 2's picture world map.

Usage: cut_medallions.py <sheet.png> <out_dir>

The sheet is the 1536x1024 original or an upscale of it at the same 3:2 shape (the shipped icons are cut
from the 4096x2731 upscale in tools/worldmap/source/medallions_4096.webp); CIRCLES are in the original's
pixels and are scaled to the sheet given.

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

SIZE = 512
# How far the faded copy's colour is drawn out (0 keeps it, 1 is grey); the luma weights are the game's.
FADE = 0.85
# Rim radius to the outer edge of the gold, beyond the fitted rim centre line.
RIM_OUTSET = 5.0
# The gold rim's width, in the original sheet's pixels (where an upscale's specks are cleaned).
RIM_BAND = 9.0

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


def refine(sheet: Image.Image, cx: float, cy: float, radius: float) -> tuple[float, float, float]:
    """The disc's own centre and outer radius on an upscaled sheet.

    An upscale does not keep the original's geometry (the discs drift by tens of pixels and sit in a dark
    haze), so the scaled CIRCLES only say where to look. Each row through the disc's middle is walked in
    from both dark sides to the first bright pixel, the rim's outer edge; a circle is then fitted to those
    chords by least squares. Walking in from outside ignores dark detail inside the picture; the rows near
    the top and bottom, where the upscaler's specks sit, are left out.
    """
    half = radius * 1.2
    box = (round(cx - half), round(cy - half), round(cx + half), round(cy + half))
    lum = np.asarray(sheet.crop(box).convert("L"), dtype=np.float32)
    bright = lum > 50.0
    mid = lum.shape[0] / 2.0
    ys, lefts, rights = [], [], []
    for y in range(lum.shape[0]):
        if abs(y - mid) > radius * 0.8:
            continue
        on = np.nonzero(bright[y])[0]
        if on.size:
            ys.append(y)
            lefts.append(on[0])
            rights.append(on[-1] + 1)
    if len(ys) < 10:
        return cx, cy, radius
    y = np.asarray(ys, dtype=np.float64)
    left = np.asarray(lefts, dtype=np.float64)
    right = np.asarray(rights, dtype=np.float64)
    centre_x = float(np.median((left + right) / 2.0))
    w = (right - left) / 2.0
    # w^2 = R^2 - (y - cy)^2  ->  w^2 + y^2 = 2*cy*y + (R^2 - cy^2), linear in (cy, R^2 - cy^2).
    design = np.stack([2.0 * y, np.ones_like(y)], axis=1)
    (centre_y, c), *_ = np.linalg.lstsq(design, w * w + y * y, rcond=None)
    r = float(np.sqrt(max(c + centre_y * centre_y, 1.0)))
    return box[0] + centre_x, box[1] + float(centre_y), r


def cut(sheet: Image.Image, cx: float, cy: float, radius: float, k: float) -> Image.Image:
    if k == 1.0:
        edge = radius + RIM_OUTSET
    else:
        # Fitted to the disc's outer edge, then pulled in a few pixels of the original: the upscaler's haze
        # and specks sit on the rim's outermost pixels.
        cx, cy, edge = refine(sheet, cx * k, cy * k, (radius + RIM_OUTSET) * k)
        edge -= 3.0 * k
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
    if k != 1.0:
        _clean_rim(rgba, cx - box[0], cy - box[1], edge, RIM_BAND * k)
    rgba[..., 3] = (a * 255).round().astype(np.uint8)
    return Image.fromarray(rgba).resize((SIZE, SIZE), Image.LANCZOS)


def _clean_rim(rgba: np.ndarray, cx: float, cy: float, edge: float, band: float) -> None:
    """Repaints the red and yellow specks an upscaler leaves along the rim in the rim's own colour.

    Only the outer band (the gold rim) is touched: a pixel there that is much redder or yellower than the
    rim (a warm, strongly saturated hue the brown-gold rim never has) takes the band's median colour.
    """
    h, w = rgba.shape[:2]
    ys, xs = np.mgrid[0:h, 0:w]
    d = np.hypot(xs + 0.5 - cx, ys + 0.5 - cy)
    ring = (d <= edge + 1.0) & (d >= edge - band)
    r, g, b = (rgba[..., i].astype(np.int32) for i in range(3))
    speck = ring & (((r > 150) & (r - g > 70) & (b < 100)) | ((r > 170) & (g > 150) & (b < 90) & (g - b > 80)))
    keep = ring & ~speck
    if not keep.any():
        return
    rgba[speck, :3] = np.median(rgba[keep, :3], axis=0).astype(np.uint8)


def fade(image: Image.Image) -> Image.Image:
    rgba = np.asarray(image).astype(np.float32)
    grey = rgba[..., 0] * 0.299 + rgba[..., 1] * 0.587 + rgba[..., 2] * 0.114
    for channel in range(3):
        rgba[..., channel] += (grey - rgba[..., channel]) * FADE
    return Image.fromarray(np.clip(rgba + 0.5, 0, 255).astype(np.uint8))


def main() -> None:
    sheet = Image.open(sys.argv[1]).convert("RGBA")
    k = sheet.size[0] / 1536.0
    if abs(sheet.size[1] - 1024.0 * k) > 2.0:
        raise SystemExit(f"expected the 1536x1024 sheet or a same-shape upscale, got {sheet.size}")
    for name, cx, cy, radius in CIRCLES:
        medallion = cut(sheet, cx, cy, radius, k)
        medallion.save(f"{sys.argv[2]}/{name}.png", optimize=True)
        fade(medallion).save(f"{sys.argv[2]}/{name}_faded.png", optimize=True)


if __name__ == "__main__":
    main()
