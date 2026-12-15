"""Draws the Albion map for the Fable 2 picture world map, in a paper-and-ink style.

Writes an SVG and a JSON of region marker positions (keyed by an id), so the layout can be
corrected without redrawing. Everything is procedural and seeded, so a rerun gives the same map.

Usage: draw_albion.py <out.svg> <out.json> [--preview]

Without --preview the SVG is the game's art: land, sea, terrain, roads, title and compass. The
markers, names and badges are left out because the game draws them live (visited, here, quests).
With --preview they are drawn too, with example badges, to see the whole thing in one picture.
"""
import json
import math
import random
import sys

W, H = 1600, 1100
INK = "#4a3320"
INK_SOFT = "#6b4a2e"
SEA = "#9fb3a8"
rng = random.Random(7)

# Layout reference: the user's map of Albion (15 Dec 2026), 900x900. REF() maps its pixels here.
def REF(x, y):
    return (round(1.78 * x), round(1.222 * y))


def REFS(points):
    return [REF(x, y) for x, y in points]


# Region marker positions, from the reference where it names the region.
_R = [
    ("bowerstone_market", "Bowerstone Market", 470, 335),
    ("bowerstone_old_town", "Bowerstone Old Town", 405, 318),
    ("bowerstone_industrial", "Bowerstone Industrial", 410, 372),
    ("fairfax_castle", "Fairfax Castle", 510, 295),
    ("gypsy_camp", "Gypsy Camp", 545, 395),
    ("rookridge", "Rookridge", 440, 250),
    ("oakfield", "Oakfield", 545, 168),
    ("westcliff", "Westcliff", 350, 410),
    ("bower_lake", "Bower Lake", 650, 360),
    ("brightwood", "Brightwood", 650, 478),
    ("wraithmarsh", "Wraithmarsh", 360, 590),
    ("bloodstone", "Bloodstone", 275, 680),
    ("tattered_spire", "The Spire", 175, 300),
]
REGIONS = [(rid, label) + REF(x, y) for rid, label, x, y in _R]
# Where each label stands from its marker (dx, dy, text-anchor); the default is centred below.
LABELS = {
    "bowerstone_old_town": (-24, 6, "end"),
    "fairfax_castle": (24, 8, "start"),
    "bowerstone_market": (0, 44, "middle"),
    "rookridge": (0, -28, "middle"),
    "bowerstone_industrial": (-24, 8, "end"),
    "gypsy_camp": (24, 8, "start"),
}
ROADS = [
    ("bowerstone_market", "bowerstone_old_town"),
    ("bowerstone_old_town", "bowerstone_industrial"),
    ("bowerstone_market", "fairfax_castle"),
    ("bowerstone_market", "gypsy_camp"),
    ("bowerstone_old_town", "rookridge"),
    ("rookridge", "oakfield"),
    ("bowerstone_market", "bower_lake"),
    ("bower_lake", "brightwood"),
    ("bowerstone_industrial", "westcliff"),
    ("westcliff", "wraithmarsh"),
    ("wraithmarsh", "bloodstone"),
]
# Example badges for the draft only: what the live map would mark.
BADGES = {
    "bowerstone_market": ["quest", "repair"],
    "bower_lake": ["family", "key"],
    "oakfield": ["key"],
    "westcliff": ["repair"],
}
VISITED = {"bowerstone_market", "bowerstone_old_town", "fairfax_castle", "gypsy_camp", "rookridge",
           "brightwood", "bower_lake", "oakfield", "westcliff", "bloodstone"}
HERE = "bowerstone_market"

pos = {r[0]: (r[2], r[3]) for r in REGIONS}
out = []
add = out.append


def wobble_path(points, amp, closed=True, steps=6):
    """A hand-drawn line through points: each edge split and jittered."""
    pts = []
    n = len(points)
    for i in range(n if closed else n - 1):
        (x0, y0), (x1, y1) = points[i], points[(i + 1) % n]
        for s in range(steps):
            t = s / steps
            x = x0 + (x1 - x0) * t + rng.uniform(-amp, amp)
            y = y0 + (y1 - y0) * t + rng.uniform(-amp, amp)
            pts.append((x, y))
    if not closed:
        pts.append(points[-1])
    d = f"M{pts[0][0]:.1f},{pts[0][1]:.1f} "
    for i in range(1, len(pts) - 1, 2):
        cx, cy = pts[i]
        ex, ey = pts[i + 1]
        d += f"Q{cx:.1f},{cy:.1f} {ex:.1f},{ey:.1f} "
    if closed:
        d += "Z"
    return d


def road(a, b):
    (x0, y0), (x1, y1) = pos[a], pos[b]
    mx, my = (x0 + x1) / 2, (y0 + y1) / 2
    dx, dy = x1 - x0, y1 - y0
    length = math.hypot(dx, dy)
    bend = rng.uniform(-0.12, 0.12) * length
    cx, cy = mx - dy / length * bend, my + dx / length * bend
    return f"M{x0},{y0} Q{cx:.1f},{cy:.1f} {x1},{y1}"


def tree(x, y, s):
    return (f'<path d="M{x},{y - 9 * s} L{x - 6 * s},{y + 4 * s} L{x + 6 * s},{y + 4 * s} Z" '
            f'fill="#7d8a5a" fill-opacity="0.55" stroke="{INK_SOFT}" stroke-width="1.1"/>'
            f'<line x1="{x}" y1="{y + 4 * s}" x2="{x}" y2="{y + 8 * s}" stroke="{INK_SOFT}" stroke-width="1.1"/>')


def mountain(x, y, s):
    return (f'<path d="M{x - 18 * s},{y} L{x - 3 * s},{y - 26 * s} L{x + 4 * s},{y - 16 * s} '
            f'L{x + 9 * s},{y - 22 * s} L{x + 20 * s},{y} Z" fill="#cdb98f" stroke="{INK}" '
            f'stroke-width="1.4" stroke-linejoin="round"/>'
            f'<path d="M{x - 3 * s},{y - 26 * s} L{x + 1 * s},{y - 8 * s} L{x - 6 * s},{y}" '
            f'fill="none" stroke="{INK_SOFT}" stroke-width="0.9"/>')


def reed(x, y):
    return (f'<path d="M{x},{y} q-2,-8 -5,-12 M{x},{y} q1,-9 0,-14 M{x},{y} q3,-7 6,-10" '
            f'fill="none" stroke="#5c5a3a" stroke-width="1"/>')


add(f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}">')
add("""<defs>
  <radialGradient id="paper" cx="50%" cy="45%" r="75%">
    <stop offset="0%" stop-color="#efe2c4"/><stop offset="70%" stop-color="#e2cfa6"/>
    <stop offset="100%" stop-color="#b99a6a"/>
  </radialGradient>
  <filter id="grain"><feTurbulence type="fractalNoise" baseFrequency="0.9" numOctaves="2" seed="3"/>
    <feColorMatrix values="0 0 0 0 0.35  0 0 0 0 0.25  0 0 0 0 0.12  0 0 0 0.09 0"/></filter>
  <filter id="blotch"><feTurbulence type="fractalNoise" baseFrequency="0.012" numOctaves="3" seed="9"/>
    <feColorMatrix values="0 0 0 0 0.45  0 0 0 0 0.32  0 0 0 0 0.15  0 0 0 0.18 0"/></filter>
  <pattern id="waves" width="46" height="22" patternUnits="userSpaceOnUse">
    <path d="M2,12 q6,-6 12,0 t12,0" fill="none" stroke="#5f7a70" stroke-width="1" opacity="0.55"/>
  </pattern>
  <pattern id="marsh" width="26" height="18" patternUnits="userSpaceOnUse">
    <path d="M3,12 h8 M14,6 h8" stroke="#5c6650" stroke-width="1" opacity="0.6"/>
  </pattern>
</defs>""")
add(f'<rect width="{W}" height="{H}" fill="url(#paper)"/>')
add(f'<rect width="{W}" height="{H}" filter="url(#blotch)"/>')

# Sea everywhere; the land is drawn over it, traced from the reference.
add(f'<rect width="{W}" height="{H}" fill="{SEA}" opacity="0.45"/>')
add(f'<rect width="{W}" height="{H}" fill="url(#waves)"/>')
MAINLAND = [(560, -30), (930, -30), (930, 930), (860, 880), (760, 790), (700, 745), (610, 735),
            (560, 712), (520, 690), (470, 655), (440, 668), (460, 700), (420, 718), (330, 708),
            (255, 702), (238, 650), (262, 575), (305, 548), (400, 538), (440, 548), (468, 520),
            (482, 470), (476, 420), (470, 395), (440, 520), (390, 525), (335, 505), (318, 440),
            (330, 380), (365, 345), (380, 300), (378, 262), (395, 232), (425, 212), (470, 190),
            (500, 176), (515, 150), (545, 132), (555, 80)]
ISLANDS = [
    [(210, 70), (290, 40), (340, 110), (330, 200), (270, 240), (220, 200)],
    [(100, 0), (150, 10), (150, 120), (115, 180), (95, 110)],
    [(150, 265), (230, 250), (250, 320), (210, 370), (160, 360), (140, 310)],
    [(150, 430), (230, 415), (290, 450), (280, 505), (200, 520), (145, 490)],
    [(290, 810), (360, 800), (375, 850), (330, 880), (285, 860)],
    [(690, 830), (930, 800), (930, 930), (680, 930)],
]
land_d = wobble_path(REFS(MAINLAND), 10)
add(f'<path d="{land_d}" fill="url(#paper)" stroke="{INK}" stroke-width="2.6"/>')
add(f'<path d="{land_d}" fill="none" stroke="{INK_SOFT}" stroke-width="1" opacity="0.5" '
    f'transform="translate(-7,4)"/>')
for island in ISLANDS:
    d = wobble_path(REFS(island), 7)
    add(f'<path d="{d}" fill="url(#paper)" stroke="{INK}" stroke-width="2.2"/>')

# The firth between Rookridge and Bowerstone, and the river east to the mountains.
river = REFS([(380, 290), (450, 285), (520, 280), (600, 270), (700, 250), (760, 240)])
d = "M" + " L".join(f"{x},{y}" for x, y in river)
add(f'<path d="{d}" fill="none" stroke="{SEA}" stroke-width="14" stroke-linecap="round" stroke-linejoin="round"/>')
add(f'<path d="{d}" fill="none" stroke="{INK}" stroke-width="1.2" opacity="0.6"/>')

# Bower Lake.
lake = wobble_path(REFS([(610, 330), (680, 322), (700, 350), (670, 385), (620, 380)]), 6)
add(f'<path d="{lake}" fill="{SEA}" stroke="{INK}" stroke-width="1.8"/>')
add(f'<path d="{lake}" fill="url(#waves)"/>')

# Wraithmarsh's swamp.
swamp = wobble_path(REFS([(300, 560), (440, 560), (445, 625), (360, 645), (295, 625)]), 6)
add(f'<path d="{swamp}" fill="#8c9474" fill-opacity="0.45" stroke="{INK_SOFT}" stroke-width="1.2" '
    f'stroke-dasharray="6 4"/>')
add(f'<path d="{swamp}" fill="url(#marsh)"/>')
for _ in range(40):
    x, y = REF(rng.uniform(310, 435), rng.uniform(570, 630))
    add(reed(x, y))

# Mountains down the east, and a few on the south-west lobe.
for _ in range(60):
    x, y = REF(rng.uniform(720, 900), rng.uniform(40, 760))
    add(mountain(x, y, rng.uniform(0.9, 1.5)))
for _ in range(8):
    x, y = REF(rng.uniform(380, 460), rng.uniform(590, 650))
    add(mountain(x, y, rng.uniform(0.7, 1.0)))

# Forests: round Oakfield, Bower Lake, Brightwood and the southern woods.
def forest(cx, cy, rx, ry, n):
    for _ in range(n):
        a = rng.uniform(0, 2 * math.pi)
        r = math.sqrt(rng.random())
        x, y = REF(cx + math.cos(a) * rx * r, cy + math.sin(a) * ry * r)
        add(tree(x, y, rng.uniform(1.0, 1.4)))


forest(600, 200, 60, 50, 50)
forest(570, 400, 60, 50, 45)
forest(690, 520, 50, 40, 45)
forest(660, 640, 55, 35, 35)

# Roads, dashed ink.
for a, b in ROADS:
    add(f'<path d="{road(a, b)}" fill="none" stroke="{INK}" stroke-width="2.2" '
        f'stroke-dasharray="10 6" stroke-linecap="round"/>')

PREVIEW = "--preview" in sys.argv
if PREVIEW:
    # Region markers: a seal for visited, a faint ring for not yet visited.
    BADGE_ART = {
        "quest": ("#c8a03a", "!"),
        "repair": ("#9b3b2a", "&#9874;"),
        "family": ("#7a4a7a", "&#9829;"),
        "key": ("#8a8f98", "&#9911;"),
    }
    for rid, label, x, y in REGIONS:
        visited = rid in VISITED
        if visited:
            add(f'<circle cx="{x}" cy="{y}" r="17" fill="#8e2f22" stroke="{INK}" stroke-width="2"/>')
            add(f'<circle cx="{x}" cy="{y}" r="11" fill="none" stroke="#e9c99a" stroke-width="1.4"/>')
            add(f'<circle cx="{x}" cy="{y}" r="4" fill="#e9c99a"/>')
        else:
            add(f'<circle cx="{x}" cy="{y}" r="14" fill="#e6d6b2" stroke="{INK_SOFT}" stroke-width="1.6" '
                f'stroke-dasharray="4 3" opacity="0.8"/>')
        if rid == HERE:
            add(f'<circle cx="{x}" cy="{y}" r="27" fill="none" stroke="#c8a03a" stroke-width="3"/>')
        for i, badge in enumerate(BADGES.get(rid, [])):
            colour, glyph = BADGE_ART[badge]
            bx, by = x + 20 + i * 20, y - 20
            add(f'<circle cx="{bx}" cy="{by}" r="9" fill="{colour}" stroke="{INK}" stroke-width="1.2"/>')
            add(f'<text x="{bx}" y="{by + 4}" font-family="Georgia, serif" font-size="12" font-weight="bold" '
                f'fill="#fbf1dc" text-anchor="middle">{glyph}</text>')
        opacity = "1" if visited else "0.6"
        dx, dy, anchor = LABELS.get(rid, (0, 38, "middle"))
        add(f'<text x="{x + dx}" y="{y + dy}" font-family="Georgia, \'Palatino Linotype\', serif" font-size="21" '
            f'fill="{INK}" fill-opacity="{opacity}" text-anchor="{anchor}" stroke="#efe2c4" stroke-width="5" '
            f'paint-order="stroke" font-style="italic">{label}</text>')


# Title cartouche and compass.
add(f'<g transform="translate(770,78)">'
    f'<path d="M-180,-55 h360 q20,0 20,20 v70 q0,20 -20,20 h-360 q-20,0 -20,-20 v-70 q0,-20 20,-20 Z" '
    f'fill="#efe2c4" stroke="{INK}" stroke-width="2.4"/>'
    f'<path d="M-170,-45 h340 v90 h-340 Z" fill="none" stroke="{INK_SOFT}" stroke-width="1"/>'
    f'<text x="0" y="12" font-family="Georgia, serif" font-size="52" fill="{INK}" text-anchor="middle" '
    f'letter-spacing="10">ALBION</text></g>')
add(f'<g transform="translate(150,960)" stroke="{INK}" stroke-width="1.6">'
    f'<circle r="54" fill="none"/><circle r="46" fill="none" stroke-width="0.8"/>'
    f'<path d="M0,-70 L10,0 L0,70 L-10,0 Z" fill="#c8a03a"/>'
    f'<path d="M-70,0 L0,10 L70,0 L0,-10 Z" fill="#efe2c4"/>'
    f'<text y="-78" font-family="Georgia, serif" font-size="22" fill="{INK}" stroke="none" '
    f'text-anchor="middle">N</text></g>')

if PREVIEW:
    # Legend for the draft's badges.
    add(f'<g transform="translate(990,1060)" font-family="Georgia, serif" font-size="17" fill="{INK}">')
    x = 0
    for badge, text in [("quest", "Current quest"), ("repair", "Needs repair"), ("family", "Family"),
                        ("key", "Silver keys left")]:
        colour, glyph = BADGE_ART[badge]
        add(f'<circle cx="{x}" cy="0" r="9" fill="{colour}" stroke="{INK}" stroke-width="1.2"/>'
            f'<text x="{x}" y="4" font-size="12" font-weight="bold" fill="#fbf1dc" text-anchor="middle">{glyph}</text>'
            f'<text x="{x + 16}" y="6">{text}</text>')
        x += 150
    add('</g>')


# Paper grain and a darkened edge over everything.
add(f'<rect width="{W}" height="{H}" filter="url(#grain)"/>')
add(f'<rect x="6" y="6" width="{W - 12}" height="{H - 12}" fill="none" stroke="{INK}" stroke-width="3"/>')
add(f'<rect x="16" y="16" width="{W - 32}" height="{H - 32}" fill="none" stroke="{INK_SOFT}" stroke-width="1"/>')
add('</svg>')

svg_path, json_path = sys.argv[1], sys.argv[2]
with open(svg_path, "w") as f:
    f.write("\n".join(out))
with open(json_path, "w") as f:
    json.dump({"size": [W, H], "regions": [
        {"id": rid, "label": label, "x": x, "y": y} for rid, label, x, y in REGIONS],
        "roads": [list(r) for r in ROADS]}, f, indent=2)
