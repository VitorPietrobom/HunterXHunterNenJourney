"""Props for the places round Whale Cove and along the Hunter Exam course: the lighthouse, the windmill and its sails,
the fish market, net racks, the summit shrine and lookout, fingerposts, farm fields, haystacks and a scarecrow,
driftwood; and at the exam site the arrival lift, the badge desk, the cavern's bridge and crystals, ruin columns and
arches, stilt huts, the fallen giant tree and stone lanterns.
Reuses the helpers in build_props.py (everything above its "Build" section).
Unity: -Y here is the prop's front (+Z in Unity); origin at the base centre.

    blender -b --factory-startup --python Blender/build_places.py -- <out.blend> [<Assets/_Project/Art/Props>]

With the second path, every prop is also exported there as <name>.fbx (Y up, forward -Z, transforms applied: the
same axes as the existing props). Then run Hunter Awakening -> Build All Areas."""
import os, sys, math, random

HERE = os.path.dirname(os.path.abspath(__file__))
src = open(os.path.join(HERE, "build_props.py"), encoding="utf8").read()
exec(src.split("# ------------------------------------------------------------------ Build")[0])

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = ARGS[0] if ARGS else "//places.blend"
EXPORT = ARGS[1] if len(ARGS) > 1 else None
COLORS.update({
    "Canvas": (0.86, 0.8, 0.66), "Straw": (0.78, 0.66, 0.38), "Rope": (0.55, 0.45, 0.3), "Sign": (0.82, 0.74, 0.55),
    "Iron": (0.16, 0.16, 0.17), "Paint": (0.7, 0.16, 0.12), "Moss": (0.24, 0.34, 0.15), "Fish": (0.62, 0.68, 0.72),
    "FishDark": (0.3, 0.4, 0.5), "Ice": (0.85, 0.92, 0.95), "Net": (0.3, 0.28, 0.22), "Soil": (0.33, 0.24, 0.16),
    "Crop": (0.3, 0.52, 0.2), "Wheat": (0.86, 0.72, 0.36), "Thatch": (0.42, 0.36, 0.22), "Crystal": (0.45, 0.8, 1.0),
    "Driftwood": (0.6, 0.55, 0.46), "Bark": (0.26, 0.23, 0.19),
})
rnd = random.Random(1717)


def R(a, b):
    return rnd.uniform(a, b)


# ------------------------------------------------------------------ Shared pieces

def gable_roof(b, w, d, base, pitch, mat, over=0.35, courses=5, ridge_mat="Timber"):
    """A pitched roof, ridge along X, slopes falling to -Y and +Y, laid in overlapping courses (shingles/slates)."""
    ang = math.radians(pitch)
    half = d / 2 + over
    rise = (d / 2) * math.tan(ang)
    slope = half / math.cos(ang)
    for s in (-1, 1):
        for k in range(courses):
            t0, t1 = k / courses, (k + 1) / courses
            mid = (t0 + t1) / 2
            # Along the slope from the ridge (t = 0) to the eave (t = 1); each course sits a little proud of the last.
            y = s * half * mid
            z = base + rise - (rise + over * math.tan(ang)) * mid + 0.06 + 0.025 * k
            b.box((0, y, z), (w + 2 * over, slope / courses + 0.22, 0.09), mat, rot=(-s * ang, 0, 0))
    b.box((0, 0, base + rise + 0.1), (w + 2 * over + 0.1, 0.2, 0.2), ridge_mat)
    return rise


def plank_wall(b, x0, x1, y, z0, z1, mat, width=0.22, gap=0.03, thick=0.06, skip=None):
    """Vertical boards side by side along X at depth y. skip(x) -> True leaves a board out (doorways, rot)."""
    x = x0
    while x < x1 - 0.01:
        bw = min(width, x1 - x)
        cx = x + bw / 2
        if not (skip and skip(cx)):
            b.box((cx, y, (z0 + z1) / 2 + R(-0.02, 0.02)), (bw - gap, thick, z1 - z0 + R(-0.05, 0.05)), mat)
        x += bw


def plank_wall_y(b, x, y0, y1, z0, z1, mat, width=0.22, gap=0.03, thick=0.06, skip=None):
    y = y0
    while y < y1 - 0.01:
        bw = min(width, y1 - y)
        cy = y + bw / 2
        if not (skip and skip(cy)):
            b.box((x, cy, (z0 + z1) / 2 + R(-0.02, 0.02)), (thick, bw - gap, z1 - z0 + R(-0.05, 0.05)), mat)
        y += bw


def stone_lantern(b, at, scale=1.0, mat="Stone"):
    """A stone lantern: foot, shaft, a firebox with a glowing window each side, a hipped cap and a finial."""
    x, y, z = at
    s = scale
    b.cyl((x, y, z + 0.08 * s), 0.32 * s, 0.3 * s, 0.16 * s, mat, segs=6)
    b.cyl((x, y, z + 0.55 * s), 0.11 * s, 0.13 * s, 0.8 * s, mat, segs=8)
    b.box((x, y, z + 1.0 * s), (0.5 * s, 0.5 * s, 0.1 * s), mat)
    b.box((x, y, z + 1.25 * s), (0.36 * s, 0.36 * s, 0.4 * s), mat)
    for rot in (0, math.pi / 2):
        b.box((x, y, z + 1.25 * s), (0.2 * s, 0.38 * s, 0.22 * s), "Lamp", rot=(0, 0, rot))
    b.cyl((x, y, z + 1.55 * s), 0.42 * s, 0.08 * s, 0.26 * s, mat, segs=4, rot=(0, 0, math.pi / 4))
    b.sphere((x, y, z + 1.72 * s), 0.07 * s, mat, segs=6)


def railing_ring(b, center, radius, height, mat, posts=16):
    cx, cy, cz = center
    pts = []
    for k in range(posts + 1):
        a = 2 * math.pi * k / posts
        p = (cx + radius * math.cos(a), cy + radius * math.sin(a), cz)
        pts.append((p[0], p[1], cz + height))
        if k < posts:
            b.cyl((p[0], p[1], cz + height / 2), 0.035, 0.035, height, mat, segs=5)
    b.tube(pts, [0.04] * len(pts), mat, segs=5)
    b.tube([(p[0], p[1], cz + height * 0.5) for p in pts], [0.025] * len(pts), mat, segs=4)


# ------------------------------------------------------------------ Whale Cove

def lighthouse():
    """A tapering tower in white and red bands on a stone plinth, a gallery with railings, a glazed lantern room
    and a domed cap. 21 m tall; the door faces -Y. The lantern's glass is the "Lamp" slot (it glows after dark)."""
    b = Builder("SM_Lighthouse")
    b.cyl((0, 0, 0.35), 2.7, 2.55, 0.7, "Stone", segs=16)                      # plinth
    b.cyl((0, 0, 0.75), 2.45, 2.4, 0.1, "DarkStone", segs=16)
    H, r0, r1, bands = 17.0, 2.0, 1.45, 5
    for k in range(bands):
        z0, z1 = 0.8 + H * k / bands, 0.8 + H * (k + 1) / bands
        ra, rb = r0 + (r1 - r0) * k / bands, r0 + (r1 - r0) * (k + 1) / bands
        b.cyl((0, 0, (z0 + z1) / 2), ra, rb, z1 - z0, "Plaster" if k % 2 == 0 else "Paint", segs=20)
    # Door with a stone surround and a little gabled hood; windows up a spiral.
    b.box((0, -r0 - 0.02, 1.85), (0.95, 0.12, 1.9), "DarkWood")
    b.box((0, -r0 - 0.06, 2.9), (1.35, 0.18, 0.2), "Stone")
    for s in (-1, 1):
        b.box((s * 0.6, -r0 - 0.06, 1.85), (0.2, 0.18, 2.1), "Stone")
        b.box((s * 0.38, -r0 - 0.35, 3.15), (0.85, 0.7, 0.07), "Paint", rot=(0, s * math.radians(30), 0))
    for k in range(5):
        z = 4.5 + k * 2.7
        a = -math.pi / 2 + 0.9 * (k + 1)
        r = r0 + (r1 - r0) * (z - 0.8) / H
        c = (math.cos(a) * r, math.sin(a) * r)
        b.box((c[0], c[1], z), (0.4, 0.14, 0.7), "Glass", rot=(0, 0, a + math.pi / 2))
        b.box((c[0] * 1.02, c[1] * 1.02, z - 0.42), (0.55, 0.16, 0.08), "Stone", rot=(0, 0, a + math.pi / 2))
    top = 0.8 + H
    # Corbels under the gallery, the gallery floor and its railing.
    for k in range(16):
        a = 2 * math.pi * k / 16
        c = (math.cos(a) * (r1 + 0.25), math.sin(a) * (r1 + 0.25))
        b.box((c[0], c[1], top - 0.3), (0.3, 0.45, 0.6), "Stone", rot=(0, 0, a + math.pi / 2))
    b.cyl((0, 0, top + 0.08), 2.3, 2.3, 0.16, "DarkStone", segs=20)
    railing_ring(b, (0, 0, top + 0.16), 2.2, 1.0, "Iron", posts=20)
    # Lantern room: a low wall, glazing between iron mullions, the lamp inside.
    b.cyl((0, 0, top + 0.5), 1.25, 1.25, 0.7, "Plaster", segs=12)
    b.cyl((0, 0, top + 1.6), 1.15, 1.15, 1.5, "Lamp", segs=12)
    for k in range(8):
        a = 2 * math.pi * k / 8
        b.box((math.cos(a) * 1.18, math.sin(a) * 1.18, top + 1.6), (0.08, 0.08, 1.55), "Iron")
    b.cyl((0, 0, top + 2.42), 1.4, 1.4, 0.14, "Iron", segs=16)
    # Domed cap, ventilator ball and a weather vane.
    b.sphere((0, 0, top + 2.45), 1.25, "Paint", scale=(1, 1, 0.75), segs=16)
    b.cyl((0, 0, top + 3.55), 0.12, 0.1, 0.5, "Iron", segs=8)
    b.sphere((0, 0, top + 3.9), 0.2, "Iron", segs=8)
    b.cyl((0, 0, top + 4.4), 0.025, 0.025, 0.8, "Iron", segs=5)
    b.box((0.25, 0, top + 4.6), (0.6, 0.02, 0.18), "Iron")
    return b.finish(smooth_angle=35)


def windmill():
    """A tapering eight-sided stone tower mill with a boat-shaped wooden cap; the sails are their own prop
    (SM_WindmillSails, hub at (0, -2.55, 7.6) in this prop's space) so they can turn."""
    b = Builder("SM_Windmill")
    b.cyl((0, 0, 0.2), 2.7, 2.7, 0.4, "Stone", segs=8, rot=(0, 0, math.pi / 8))
    b.cyl((0, 0, 4.2), 2.35, 1.7, 7.6, "Plaster", segs=8, rot=(0, 0, math.pi / 8))
    for z in (2.6, 5.2):                                                         # string courses
        r = 2.35 + (1.7 - 2.35) * (z - 0.4) / 7.6 + 0.06
        b.cyl((0, 0, z), r, r, 0.14, "Stone", segs=8, rot=(0, 0, math.pi / 8))
    b.cyl((0, 0, 8.1), 1.95, 1.95, 0.2, "DarkWood", segs=16)                     # curb
    # Cap: a gabled wooden hood, ridge running front to back, boarded gable ends.
    ang, half, base = math.radians(40), 1.15, 8.2
    rise = half * math.tan(ang)
    for s in (-1, 1):
        b.box((s * (half / 2 + 0.08), 0.1, base + rise / 2 + 0.05), (half / math.cos(ang) + 0.3, 4.1, 0.12), "Roof", rot=(0, s * ang, 0))
    b.box((0, 0.1, base + rise + 0.08), (0.18, 4.2, 0.18), "Timber")
    for y, flip in ((-1.85, False), (2.05, True)):
        tri = [(-half, y, base), (half, y, base), (0, y, base + rise)]
        b.poly(list(reversed(tri)) if flip else tri, "Wood")
        b.box((0, y, base + 0.05), (2 * half + 0.1, 0.12, 0.12), "DarkWood")
    b.cyl((0, -1.6, 7.6), 0.18, 0.18, 1.6, "DarkWood", segs=8, rot=(math.radians(90), 0, 0))   # windshaft
    # Tail pole and its brace, out the back.
    b.tube([(0, 2.0, 8.4), (0, 3.6, 4.5), (0, 4.4, 1.0)], [0.12, 0.1, 0.08], "DarkWood", segs=6)
    b.box((0, 4.4, 0.5), (0.5, 0.5, 1.0), "Wood")
    # Door, windows, a sack by the door.
    b.box((0, -2.33, 1.4), (1.0, 0.1, 2.0), "DarkWood")
    b.box((0, -2.36, 2.5), (1.3, 0.12, 0.18), "Stone")
    for (x, z) in ((0.55, 4.3), (-0.4, 6.4)):
        r = 2.35 + (1.7 - 2.35) * (z - 0.4) / 7.6
        b.box((x, -r * 0.93, z), (0.5, 0.1, 0.7), "Glass")
        b.box((x, -r * 0.95, z - 0.4), (0.62, 0.14, 0.08), "Stone")
    b.sphere((1.0, -2.6, 0.35), 0.35, "Canvas", scale=(1, 0.9, 1.1), segs=8)
    return b.finish(smooth_angle=30)


def windmill_sails():
    """Four lattice sails on a hub, in the XZ plane facing -Y; origin at the hub. Turns about Y in Blender
    (local Z in Unity)."""
    b = Builder("SM_WindmillSails")
    b.cyl((0, -0.1, 0), 0.32, 0.28, 0.5, "DarkWood", segs=10, rot=(math.radians(90), 0, 0))
    b.sphere((0, -0.38, 0), 0.2, "Iron", segs=8)
    for k in range(4):
        a = math.radians(90 * k + 20)
        d = (math.cos(a), math.sin(a))          # along the sail, in the XZ plane
        n = (-d[1], d[0])                       # across it
        rot = (0, -a + math.pi / 2, 0)
        L = 5.6
        b.box((d[0] * L / 2, 0, d[1] * L / 2), (0.14, 0.14, L), "DarkWood", rot=rot)             # stock
        # The lattice on one side of the stock: rails along, bars across, cloth behind.
        for off in (0.25, 0.95):
            c = (d[0] * (L / 2 + 0.6) + n[0] * off, d[1] * (L / 2 + 0.6) + n[1] * off)
            b.box((c[0], 0.05, c[1]), (0.06, 0.06, L - 1.4), "Wood", rot=rot)
        for i in range(9):
            t = 1.1 + i * (L - 1.3) / 8
            c = (d[0] * t + n[0] * 0.6, d[1] * t + n[1] * 0.6)
            b.box((c[0], 0.05, c[1]), (0.05, 0.05, 0.9), "Wood", rot=(0, -a, 0))
        c = (d[0] * (L / 2 + 0.6) + n[0] * 0.6, d[1] * (L / 2 + 0.6) + n[1] * 0.6)
        b.box((c[0], 0.12, c[1]), (0.66, 0.02, L - 1.6), "Canvas", rot=rot)
    return b.finish()


def fish_market():
    """An open market shed: posts, a slate roof, a plank back wall, a counter of fish on ice, crates, a hanging
    sign board (the lettering is added in Unity). Customers stand on the -Y side."""
    b = Builder("SM_FishMarket")
    W, D = 6.4, 3.6
    b.box((0, 0, 0.08), (W + 0.4, D + 0.4, 0.16), "Stone")                       # paved base
    for x in (-W / 2, 0, W / 2):
        for y in (-D / 2, D / 2):
            b.box((x, y, 1.4), (0.18, 0.18, 2.6), "DarkWood")
            b.box((x, y, 0.22), (0.3, 0.3, 0.12), "Stone")
    for y in (-D / 2, D / 2):
        b.box((0, y, 2.7), (W + 0.3, 0.2, 0.22), "DarkWood")
    for x in (-W / 2, 0, W / 2):
        b.box((x, 0, 2.75), (0.16, D + 0.3, 0.18), "DarkWood")
    gable_roof(b, W, D, 2.8, 26, "Roof", over=0.45, courses=5)
    for x in (-W / 2, W / 2):                                                    # gable infill
        rise = (D / 2) * math.tan(math.radians(26))
        b.poly([(x, -D / 2, 2.8), (x, D / 2, 2.8), (x, 0, 2.8 + rise)] if x < 0 else [(x, D / 2, 2.8), (x, -D / 2, 2.8), (x, 0, 2.8 + rise)], "Wood")
    plank_wall(b, -W / 2, W / 2, D / 2 - 0.05, 0.16, 2.6, "Wood")
    # The counter: a planked front, a top, ice and fish.
    b.box((0, -1.0, 0.55), (W - 0.6, 0.8, 0.9), "Wood")
    plank_wall(b, -W / 2 + 0.3, W / 2 - 0.3, -1.42, 0.16, 0.95, "DarkWood", width=0.3)
    b.box((0, -1.0, 1.04), (W - 0.4, 0.95, 0.08), "DarkWood")
    b.box((0, -1.0, 1.1), (W - 0.8, 0.75, 0.06), "Ice")
    for i in range(18):
        x = -W / 2 + 0.7 + i * (W - 1.4) / 17
        y = -1.0 + (0.18 if i % 2 else -0.18)
        fish(b, (x + R(-0.05, 0.05), y, 1.17), R(-0.3, 0.3), "FishDark" if i % 4 == 0 else "Fish")
    # A scale on a post and a slate of prices.
    b.cyl((W / 2 - 0.5, -1.0, 1.4), 0.03, 0.03, 0.6, "Iron", segs=5)
    b.cyl((W / 2 - 0.5, -1.0, 1.25), 0.22, 0.18, 0.06, "Metal", segs=10)
    b.box((-W / 2 + 0.6, -1.3, 1.35), (0.5, 0.05, 0.4), "DarkStone", rot=(math.radians(-15), 0, 0))
    # Crates and a barrel behind the counter, lobster pots stacked at one end.
    for (x, y, z) in ((-2.2, 0.9, 0.5), (-1.4, 1.0, 0.5), (-1.8, 0.95, 1.25), (2.3, 0.8, 0.5)):
        b.box((x, y, z), (0.7, 0.6, 0.65), "Wood")
        b.box((x, y - 0.31, z), (0.72, 0.02, 0.1), "DarkWood")
    for k in range(3):
        b.cyl((W / 2 + 0.6, -0.6 + k * 0.7, 0.4), 0.3, 0.3, 0.6, "Rope", segs=8, rot=(0, math.radians(90), 0))
    # Hanging sign under the front beam.
    b.box((0, -D / 2 - 0.05, 2.25), (2.6, 0.08, 0.55), "Sign")
    for x in (-1.0, 1.0):
        b.cyl((x, -D / 2 - 0.05, 2.55), 0.015, 0.015, 0.3, "Iron", segs=4)
    return b.finish(smooth_angle=40)


def fish(b, at, yaw, mat):
    """A small fish lying on its side: a stretched body and a forked tail."""
    x, y, z = at
    b.sphere((x, y, z), 0.06, mat, scale=(3.2, 1.0, 0.7), segs=8)
    tx, ty = x + math.cos(yaw) * 0.22, y + math.sin(yaw) * 0.22
    b.poly([(tx, ty, z), (tx + math.cos(yaw + 0.5) * 0.12, ty + math.sin(yaw + 0.5) * 0.12, z + 0.01),
            (tx + math.cos(yaw - 0.5) * 0.12, ty + math.sin(yaw - 0.5) * 0.12, z + 0.01)], mat)


def net_rack():
    """Two posts and a bar with a fishing net hung to dry: a sagging mesh of cord with floats along the top."""
    b = Builder("SM_NetRack")
    for x in (-1.4, 1.4):
        b.box((x, 0, 1.15), (0.14, 0.14, 2.3), "DarkWood")
        b.box((x, 0, 0.08), (0.4, 0.4, 0.16), "Stone")
        b.box((x * 0.8, 0, 0.65), (0.08, 0.08, 1.2), "DarkWood", rot=(0, math.copysign(math.radians(30), -x), 0))
    b.box((0, 0, 2.25), (3.1, 0.12, 0.12), "Wood")
    cols, rows, w, top, drop = 13, 8, 2.5, 2.15, 1.5
    def p(i, j):
        u = i / (cols - 1)
        sag = 0.25 * math.sin(math.pi * u) * (j / (rows - 1))
        return (-w / 2 + u * w, 0.04 * math.sin(i * 1.3 + j), top - j * drop / (rows - 1) - sag)
    for j in range(rows):
        b.tube([p(i, j) for i in range(cols)], [0.012] * cols, "Net", segs=3)
    for i in range(cols):
        b.tube([p(i, j) for j in range(rows)], [0.012] * rows, "Net", segs=3)
    for i in range(0, cols, 2):
        x, y, z = p(i, 0)
        b.sphere((x, y - 0.04, z - 0.03), 0.07, "Accent", segs=6)
    # A coil of rope at the foot of one post.
    b.torus((1.4, -0.35, 0.06), 0.25, 0.05, "Rope", segs=12, ring=4)
    b.torus((1.4, -0.35, 0.15), 0.22, 0.05, "Rope", segs=12, ring=4)
    return b.finish(smooth_angle=50)


def shrine():
    """The summit shrine: a red gate (two posts, a tie beam and an upswept top beam) at -Y, a small roofed altar
    behind on a stone step, a stone lantern each side, an offering box."""
    b = Builder("SM_Shrine")
    gy = -2.4
    for s in (-1, 1):
        b.cyl((s * 1.45, gy, 1.65), 0.17, 0.14, 3.3, "Paint", segs=10)
        b.cyl((s * 1.45, gy, 0.12), 0.25, 0.25, 0.24, "DarkStone", segs=10)
    b.box((0, gy, 2.75), (3.6, 0.2, 0.2), "Paint")                               # tie beam
    b.box((0, gy, 3.05), (0.2, 0.16, 0.5), "Paint")                               # strut
    top = [(x, gy, 3.35 + 0.012 * x ** 4) for x in (-2.3, -1.6, -0.8, 0, 0.8, 1.6, 2.3)]
    b.tube(top, [0.17] * len(top), "Paint", segs=6)
    b.tube([(x, gy, z + 0.2) for (x, _, z) in top], [0.13] * len(top), "DarkWood", segs=6)
    # The altar house.
    b.box((0, 0.6, 0.2), (2.6, 2.2, 0.4), "Stone")
    b.box((0, 0.7, 0.33), (2.0, 0.4, 0.26), "Stone")                              # step
    b.box((0, 1.0, 1.15), (1.5, 1.2, 1.5), "Wood")
    b.box((0, 0.38, 1.15), (0.8, 0.05, 1.0), "DarkWood")
    for x in (-0.75, 0.75):
        for y in (0.4, 1.6):
            b.box((x, y, 1.15), (0.12, 0.12, 1.5), "Paint")
    gable_roof(b, 1.6, 1.4, 1.9, 32, "DarkStone", over=0.35, courses=3, ridge_mat="Paint")
    b.box((0, -0.25, 0.7), (0.9, 0.5, 0.6), "DarkWood")                          # offering box
    for k in range(4):
        b.box((-0.3 + k * 0.2, -0.25, 1.0), (0.05, 0.5, 0.02), "Wood")
    stone_lantern(b, (-2.2, -0.8, 0.0))
    stone_lantern(b, (2.2, -0.8, 0.0))
    return b.finish(smooth_angle=40)


def lookout():
    """The summit lookout: a round paved platform, a low stone parapet round three quarters (open to the -Y side,
    where the trail arrives), a bench and a coin telescope on the seaward side."""
    b = Builder("SM_Lookout")
    b.cyl((0, 0, 0.15), 5.6, 5.8, 0.3, "Stone", segs=24)
    for k in range(24):                                                          # paving rings
        a = 2 * math.pi * k / 24
        b.box((math.cos(a) * 3.2, math.sin(a) * 3.2, 0.31), (0.06, 2.6, 0.02), "DarkStone", rot=(0, 0, a))
    b.cyl((0, 0, 0.31), 1.6, 1.6, 0.03, "DarkStone", segs=16)
    for k in range(18):
        ang = -math.pi / 2 + 0.45 + k * (2 * math.pi - 0.9) / 17                  # a gap at -Y for the trail
        c = (math.cos(ang) * 5.3, math.sin(ang) * 5.3)
        b.box((c[0], c[1], 0.75), (1.05, 0.5, 0.9 + R(-0.06, 0.06)), "Stone", rot=(0, 0, ang + math.pi / 2))
        b.box((c[0], c[1], 1.25), (1.1, 0.6, 0.1), "DarkStone", rot=(0, 0, ang + math.pi / 2))
    # Telescope on a post, looking out +Y.
    b.cyl((0.8, 4.2, 0.85), 0.08, 0.06, 1.1, "Iron", segs=8)
    b.cyl((0.8, 4.2, 0.32), 0.25, 0.25, 0.04, "Iron", segs=8)
    b.cyl((0.8, 4.3, 1.45), 0.1, 0.13, 0.7, "Metal", segs=10, rot=(math.radians(-80), 0, 0))
    b.box((0.8, 4.0, 1.4), (0.12, 0.2, 0.18), "Iron")
    return b.finish(smooth_angle=40)


def sign_post():
    """A fingerpost's post: square, with a pyramid cap; the arms (SM_SignArm) are placed on it in Unity."""
    b = Builder("SM_SignPost")
    b.box((0, 0, 1.4), (0.14, 0.14, 2.8), "DarkWood")
    b.cyl((0, 0, 2.88), 0.14, 0.01, 0.18, "DarkWood", segs=4, rot=(0, 0, math.pi / 4))
    b.box((0, 0, 0.1), (0.35, 0.35, 0.2), "Stone")
    return b.finish()


def sign_arm():
    """One fingerpost arm: a painted board pointing along +X from the post, a pointed tip, a dark edge."""
    b = Builder("SM_SignArm")
    b.box((0.85, 0, 0), (1.45, 0.05, 0.28), "Sign")
    b.poly([(1.575, -0.025, 0.14), (1.575, -0.025, -0.14), (1.78, -0.025, 0.0)], "Sign")
    b.poly([(1.575, 0.025, -0.14), (1.575, 0.025, 0.14), (1.78, 0.025, 0.0)], "Sign")
    b.poly([(1.575, -0.025, 0.14), (1.78, -0.025, 0.0), (1.78, 0.025, 0.0), (1.575, 0.025, 0.14)], "Sign")
    b.poly([(1.78, -0.025, 0.0), (1.575, -0.025, -0.14), (1.575, 0.025, -0.14), (1.78, 0.025, 0.0)], "Sign")
    for z in (-0.15, 0.15):
        b.box((0.85, 0, z), (1.45, 0.07, 0.03), "DarkWood")
    b.box((0.12, 0, 0), (0.1, 0.18, 0.36), "Iron")                              # bracket
    return b.finish()


def field(name, crop):
    """A 12 x 8 m field: tilled soil in ridges, six rows of plants along X. crop: "veg" or "wheat"."""
    b = Builder(name)
    b.box((0, 0, 0.05), (12, 8, 0.1), "Soil")
    for i in range(6):
        y = -3 + i * 1.2
        b.cyl((0, y, 0.1), 0.32, 0.32, 11.6, "Soil", segs=6, rot=(0, math.radians(90), 0))
        x = -5.6
        while x < 5.6:
            if crop == "wheat":
                h = R(0.75, 0.95)
                for k in range(3):
                    sx, sy = x + R(-0.12, 0.12), y + R(-0.15, 0.15)
                    b.cyl((sx, sy, 0.25 + h / 2), 0.015, 0.01, h, "Straw", segs=3)
                    b.sphere((sx, sy, 0.25 + h + 0.06), 0.045, "Wheat", scale=(1, 1, 2.6), segs=5)
                x += R(0.22, 0.3)
            else:
                b.sphere((x, y, 0.42), R(0.2, 0.28), "Crop", scale=(1.15, 1.0, 0.8), segs=6)
                b.sphere((x + 0.1, y - 0.05, 0.55), 0.14, "Leaves", segs=5)
                x += R(0.45, 0.6)
    return b.finish(smooth_angle=50)


def haystack():
    """Three round straw bales, two below and one on top, with their twine bands."""
    b = Builder("SM_Haystack")
    for (x, y, z) in ((-0.65, 0, 0.6), (0.65, 0.1, 0.6), (0.0, 0.05, 1.65)):
        b.cyl((x, y, z), 0.62, 0.62, 1.2, "Straw", segs=14, rot=(math.radians(90), 0, 0))
        for off in (-0.3, 0.3):
            b.torus((x, y + off, z), 0.63, 0.02, "Rope", rot=(math.radians(90), 0, 0), segs=14, ring=3)
    return b.finish(smooth_angle=40)


def scarecrow():
    """A scarecrow: a pole and crossbar, a patched coat, a sack head and a wide straw hat."""
    b = Builder("SM_Scarecrow")
    b.box((0, 0, 1.1), (0.1, 0.1, 2.2), "DarkWood")
    b.box((0, 0, 1.55), (1.7, 0.08, 0.08), "DarkWood")
    b.cyl((0, 0, 1.25), 0.25, 0.3, 0.75, "Hull", segs=8)
    for s in (-1, 1):
        b.cyl((s * 0.5, 0, 1.52), 0.09, 0.11, 0.65, "Hull", segs=6, rot=(0, math.radians(90), 0))
        b.sphere((s * 0.85, 0, 1.5), 0.09, "Straw", scale=(1.4, 1, 1), segs=6)
    b.box((0.12, -0.27, 1.3), (0.18, 0.02, 0.18), "Accent")
    b.sphere((0, 0, 1.95), 0.2, "Canvas", scale=(1, 1, 1.15), segs=8)
    b.cyl((0, 0, 2.15), 0.42, 0.42, 0.03, "Straw", segs=12)
    b.cyl((0, 0, 2.27), 0.18, 0.15, 0.22, "Straw", segs=10)
    return b.finish(smooth_angle=40)


def driftwood(name, seed):
    """A bleached, bent log with a stub branch or two."""
    r2 = random.Random(seed)
    b = Builder(name)
    L = r2.uniform(2.2, 3.4)
    pts = [(-L / 2 + L * t, r2.uniform(-0.15, 0.15), 0.18 + 0.05 * math.sin(t * 5)) for t in [i / 6 for i in range(7)]]
    b.tube(pts, [0.2, 0.22, 0.2, 0.18, 0.16, 0.13, 0.08], "Driftwood", segs=7)
    for k in range(2):
        p = pts[2 + 2 * k]
        b.tube([p, (p[0] + 0.3, p[1] + (0.4 if k else -0.4), p[2] + 0.2)], [0.08, 0.04], "Driftwood", segs=5)
    return b.finish(smooth_angle=60)


# ------------------------------------------------------------------ The exam site

def arrival_lift():
    """The lift the candidates came down in, set into the plaza's cliff: a carved frame and lintel, a dark shaft,
    an iron cage door, a lamp over it. The face sits at y = 0 (the cliff face); the shaft runs back into +Y."""
    b = Builder("SM_ArrivalLift")
    b.box((0, 0.5, 2.5), (4.6, 1.0, 5.0), "Glass")                               # the dark of the shaft
    for s in (-1, 1):
        b.box((s * 2.75, -0.1, 2.75), (0.9, 0.6, 5.5), "Stone")
        b.box((s * 2.75, -0.15, 0.25), (1.2, 0.75, 0.5), "DarkStone")
        for z in (1.4, 2.8, 4.2):
            b.box((s * 2.75, -0.42, z), (0.95, 0.06, 0.08), "DarkStone")
    b.box((0, -0.15, 5.85), (6.6, 0.8, 0.9), "Stone")
    b.box((0, -0.2, 6.4), (7.0, 0.9, 0.2), "DarkStone")
    b.box((0, -0.58, 5.85), (2.2, 0.04, 0.5), "Accent")                          # a gilt plate (the Hunter cross is in Unity)
    # The cage: an iron frame, bars, cross rails, a hand wheel.
    for x in (-2.2, 2.2):
        b.box((x, -0.15, 2.5), (0.12, 0.12, 5.0), "Iron")
    for k in range(17):
        b.cyl((-2.0 + k * 0.25, -0.15, 2.45), 0.022, 0.022, 4.9, "Iron", segs=5)
    for z in (0.08, 1.6, 3.2, 4.92):
        b.box((0, -0.15, z), (4.5, 0.08, 0.1), "Iron")
    b.torus((2.95, -0.55, 1.4), 0.28, 0.03, "Iron", rot=(math.radians(90), 0, 0), segs=12, ring=4)
    b.box((2.95, -0.47, 1.4), (0.06, 0.18, 0.06), "Iron")
    # Lamp on a bracket over the lintel.
    b.box((0, -0.65, 6.15), (0.08, 0.5, 0.08), "Iron")
    b.box((0, -0.9, 5.95), (0.32, 0.32, 0.42), "Lamp")
    b.cyl((0, -0.9, 6.24), 0.26, 0.02, 0.18, "Iron", segs=4, rot=(0, 0, math.pi / 4))
    return b.finish()


def badge_desk():
    """The registration desk: a panelled wooden desk, a ledger, trays of numbered badges, a little bell, a
    stool behind; the clerk stands at +Y, candidates at -Y."""
    b = Builder("SM_BadgeDesk")
    b.box((0, 0, 0.5), (3.0, 0.9, 1.0), "DarkWood")
    for x in (-1.0, 0.0, 1.0):
        b.box((x, -0.46, 0.5), (0.85, 0.04, 0.7), "Wood")
    b.box((0, 0, 1.03), (3.2, 1.05, 0.06), "Wood")
    b.box((-0.9, 0.05, 1.08), (0.6, 0.45, 0.04), "Canvas")                       # ledger
    b.box((-0.9, 0.05, 1.1), (0.02, 0.45, 0.04), "DarkWood")
    for t in range(2):
        b.box((0.4 + t * 0.7, 0.05, 1.08), (0.55, 0.4, 0.04), "Metal")
        for i in range(3):
            for j in range(2):
                b.cyl((0.24 + t * 0.7 + i * 0.16, -0.05 + j * 0.18, 1.11), 0.06, 0.06, 0.012, "Badge", segs=10)
    b.cyl((1.35, -0.2, 1.11), 0.07, 0.02, 0.08, "Accent", segs=8)
    b.cyl((0, 0.95, 0.35), 0.22, 0.2, 0.06, "Wood", segs=10)
    for k in range(3):
        a = 2 * math.pi * k / 3
        b.cyl((math.cos(a) * 0.15, 0.95 + math.sin(a) * 0.15, 0.17), 0.025, 0.025, 0.34, "DarkWood", segs=5)
    return b.finish(smooth_angle=40)


def stone_bridge():
    """A low arched footbridge for the cavern's stream: a curved deck rising 0.5 m over 9.5 m (gentle enough to
    run over), parapets with copings, an arch ring underneath. Runs along Y; 6 m wide."""
    b = Builder("SM_StoneBridge")
    W, L, rise, n = 6.0, 9.5, 0.5, 12
    def deck_z(y):
        u = y / (L / 2)
        return rise * (1 - u * u)
    for i in range(n):
        y0, y1 = -L / 2 + L * i / n, -L / 2 + L * (i + 1) / n
        z0, z1 = deck_z(y0), deck_z(y1)
        ang = math.atan2(z1 - z0, y1 - y0)
        b.box((0, (y0 + y1) / 2, (z0 + z1) / 2 - 0.15), (W, (y1 - y0) / math.cos(ang) + 0.02, 0.3), "Stone", rot=(ang, 0, 0))
        for s in (-1, 1):
            b.box((s * (W / 2 - 0.18), (y0 + y1) / 2, (z0 + z1) / 2 + 0.35), (0.36, (y1 - y0) / math.cos(ang) + 0.02, 0.7), "DarkStone", rot=(ang, 0, 0))
            b.box((s * (W / 2 - 0.18), (y0 + y1) / 2, (z0 + z1) / 2 + 0.74), (0.46, (y1 - y0) / math.cos(ang) + 0.04, 0.1), "Stone", rot=(ang, 0, 0))
    # The arch ring and spandrels over the water (the stream runs along X under the middle).
    for s in (-1, 1):
        pts = [(s * (W / 2 - 0.01), 2.2 * math.cos(math.pi * t), -0.3 + 0.55 * math.sin(math.pi * t)) for t in [k / 10 for k in range(11)]]
        b.tube(pts, [0.16] * len(pts), "DarkStone", segs=5)
    return b.finish()


def crystals():
    """A cluster of six-sided crystals with pointed tips, glowing (the "Crystal" slot), from a rocky base."""
    b = Builder("SM_Crystals")
    b.sphere((0, 0, 0.05), 0.75, "DarkStone", scale=(1.2, 1.0, 0.45), segs=8)
    for k in range(9):
        a = R(0, 2 * math.pi)
        tilt = R(0.0, 0.55) if k else 0.0
        h, r = R(0.7, 2.2) if k else 2.6, R(0.1, 0.22) if k else 0.26
        base = (math.cos(a) * R(0.0, 0.5), math.sin(a) * R(0.0, 0.5), 0.15)
        dirv = (math.sin(tilt) * math.cos(a), math.sin(tilt) * math.sin(a), math.cos(tilt))
        mid = tuple(base[i] + dirv[i] * h / 2 for i in range(3))
        rot = (-tilt * math.sin(a), tilt * math.cos(a), 0)                      # tips the Z axis towards dirv
        b.cyl(mid, r, r * 0.92, h, "Crystal", segs=6, rot=rot)
        tip_mid = tuple(base[i] + dirv[i] * (h + r * 1.1) for i in range(3))
        b.cyl(tip_mid, r * 0.92, 0.0, r * 2.2, "Crystal", segs=6, rot=rot)
    return b.finish()


def ruin_column(name, height, broken, capital):
    """A fluted stone column on a square base; broken ones end in a jagged top, whole ones carry a capital.
    Moss in the flutes near the foot."""
    b = Builder(name)
    b.box((0, 0, 0.25), (1.7, 1.7, 0.5), "DarkStone")
    b.cyl((0, 0, 0.62), 0.75, 0.7, 0.24, "Stone", segs=16)
    shaft = height - (1.0 if capital else 0.8)
    b.cyl((0, 0, 0.74 + shaft / 2), 0.6, 0.54, shaft, "Stone", segs=16)
    for k in range(12):                                                          # flutes
        a = 2 * math.pi * k / 12
        b.box((math.cos(a) * 0.56, math.sin(a) * 0.56, 0.74 + shaft / 2), (0.07, 0.07, shaft - 0.2), "DarkStone", rot=(0, 0, a))
    for k in range(3):                                                           # moss creeping up from the foot
        a = R(0, 2 * math.pi)
        z = R(0.85, min(1.6, 0.6 + shaft * 0.5))
        b.sphere((math.cos(a) * 0.58, math.sin(a) * 0.58, z), R(0.12, 0.2), "Moss", scale=(1, 1, 1.8), segs=6)
    top = 0.74 + shaft
    if capital:
        b.cyl((0, 0, top + 0.15), 0.56, 0.8, 0.3, "Stone", segs=16)
        b.box((0, 0, top + 0.45), (1.75, 1.75, 0.3), "Stone")
    if broken:
        # A jagged top: chunks at different heights round the rim.
        for k in range(7):
            a = 2 * math.pi * k / 7 + R(-0.2, 0.2)
            h = R(0.05, 0.55)
            b.box((math.cos(a) * 0.32, math.sin(a) * 0.32, top + h / 2), (0.42, 0.42, h), "Stone", rot=(R(-0.2, 0.2), R(-0.2, 0.2), a))
        b.sphere((0, 0, top + 0.05), 0.4, "Moss", scale=(1.1, 1.1, 0.3), segs=8)
    return b.finish(smooth_angle=30)


def fallen_column():
    """Three drums of a toppled column lying in a row along X, the last cracked across, with its capital."""
    b = Builder("SM_RuinColumnFallen")
    for k, (x, yaw) in enumerate(((-2.1, 0.0), (0.05, 0.12), (2.2, -0.2))):
        b.cyl((x, 0, 0.56), 0.6, 0.58, 1.95, "Stone", segs=16, rot=(0, math.radians(90), yaw))
        for f in range(12):
            a = 2 * math.pi * f / 12
            b.box((x, math.cos(a) * 0.58, 0.56 + math.sin(a) * 0.58), (1.8, 0.07, 0.07), "DarkStone", rot=(a, 0, yaw))
    b.box((3.8, 0.2, 0.62), (1.6, 1.6, 0.5), "Stone", rot=(0.4, 0.1, 0.3))
    b.sphere((-1.2, 0.5, 0.1), 0.6, "Moss", scale=(1.6, 1.0, 0.3), segs=8)
    return b.finish(smooth_angle=30)


def ruin_arch(name, broken):
    """Two piers and a round arch of wedge stones, 4.4 m clear between the piers; the broken one has lost the
    stones on one side and its keystone (they lie at its foot)."""
    b = Builder(name)
    span, pier_h = 4.4, 4.0
    for s in (-1, 1):
        b.box((s * (span / 2 + 0.55), 0, pier_h / 2), (1.1, 1.2, pier_h), "Stone")
        b.box((s * (span / 2 + 0.55), 0, 0.2), (1.4, 1.5, 0.4), "DarkStone")
        b.box((s * (span / 2 + 0.55), 0, pier_h - 0.1), (1.3, 1.4, 0.2), "DarkStone")
    r = span / 2 + 0.3
    n = 11
    for k in range(n):
        a0, a1 = math.pi * k / n, math.pi * (k + 1) / n
        if broken and k >= 6:
            continue
        a = (a0 + a1) / 2
        c = (math.cos(a) * r, 0, pier_h + math.sin(a) * r)
        b.box(c, (0.6, 1.15, r * (a1 - a0) - 0.04), "Stone" if k != n // 2 else "DarkStone", rot=(0, -a, 0))
    if broken:
        for k in range(4):
            b.box((R(-1.5, 2.5), R(-1.2, 1.2), 0.25), (0.6, 1.0, 0.5), "Stone", rot=(R(-0.4, 0.4), R(-0.4, 0.4), R(0, 3)))
    b.sphere((-(span / 2 + 0.55), -0.6, 1.0), 0.45, "Moss", scale=(1.2, 0.5, 2.0), segs=6)
    return b.finish(smooth_angle=30)


def stilt_hut(name, seed, ruined):
    """A swamp hut on stilts: braced stilts, a plank floor and porch, plank walls with a doorway, a thatch roof
    with a sag; the ruined one has gaps in the walls, a slumped roof and a broken ladder. Door at -Y."""
    global rnd
    keep = rnd
    rnd = random.Random(seed)
    b = Builder(name)
    W, D, floor = 4.0, 3.6, 1.8
    for x in (-W / 2 + 0.2, W / 2 - 0.2):
        for y in (-D / 2 - 0.9, -D / 2 + 0.2, D / 2 - 0.2):
            b.cyl((x + R(-0.05, 0.05), y, floor / 2 - 0.3), 0.12, 0.1, floor + 0.6, "Bark", segs=6, rot=(R(-0.05, 0.05), R(-0.05, 0.05), 0))
        b.box((x, -0.6, 0.8), (0.07, D + 1.0, 0.1), "Bark", rot=(math.radians(25), 0, 0))
    y = -D / 2 - 1.1
    while y < D / 2:
        b.box((0, y + 0.11, floor), (W, 0.19, 0.08), "Wood", rot=(0, R(-0.03, 0.03), 0))
        y += 0.22
    gaps = (lambda c: rnd.random() < 0.25) if ruined else None
    plank_wall(b, -W / 2, W / 2, D / 2, floor, floor + 2.2, "DarkWood", skip=gaps)
    plank_wall(b, -W / 2, W / 2, -D / 2, floor, floor + 2.2, "DarkWood", skip=lambda c: abs(c) < 0.5 or (gaps and gaps(c)))
    plank_wall_y(b, -W / 2, -D / 2, D / 2, floor, floor + 2.2, "DarkWood", skip=gaps)
    plank_wall_y(b, W / 2, -D / 2, D / 2, floor, floor + 2.2, "DarkWood", skip=gaps)
    for (x, y) in ((-W / 2, -D / 2), (W / 2, -D / 2), (-W / 2, D / 2), (W / 2, D / 2)):
        b.box((x, y, floor + 1.1), (0.14, 0.14, 2.3), "Bark")
    # Thatch: layered bundles on two slopes, sagging in the middle (more so on the ruined one).
    sag = 0.35 if ruined else 0.12
    for s in (-1, 1):
        for k in range(4):
            t = (k + 0.5) / 4
            yy = s * (D / 2 + 0.4) * t
            zz = floor + 2.2 + 1.2 * (1 - t) + 0.06 * k
            pts = [(-W / 2 - 0.4 + (W + 0.8) * u, yy, zz - sag * math.sin(math.pi * u) * (1 - 0.5 * t)) for u in [i / 6 for i in range(7)]]
            b.tube(pts, [0.2] * len(pts), "Thatch", segs=5)
    b.tube([(-W / 2 - 0.3, 0, floor + 3.45), (0, 0, floor + 3.45 - sag), (W / 2 + 0.3, 0, floor + 3.45)], [0.14] * 3, "Bark", segs=5)
    # Ladder down from the porch.
    rails = [(-0.3, -D / 2 - 1.1, floor), (-0.3, -D / 2 - 2.0, 0.0)]
    for dx in (0.0, 0.6):
        b.tube([(p[0] + dx, p[1], p[2]) for p in rails], [0.05, 0.05], "Bark", segs=5)
    for k in range(5 if not ruined else 3):
        t = (k + 0.5) / 5
        b.box((0.0, -D / 2 - 1.1 - 0.9 * t, floor * (1 - t)), (0.62, 0.05, 0.05), "Wood")
    b.sphere((W / 2 - 0.3, D / 2 + 0.2, 0.1), 0.5, "Moss", scale=(1.4, 1.0, 0.3), segs=6)
    rnd = keep
    return b.finish(smooth_angle=45)


def fallen_tree():
    """A giant dead tree fallen along +Y: a tapering, gnarled trunk 26 m long, its root plate reared up at -Y with
    roots splayed out, broken limbs, moss along the top."""
    r2 = random.Random(77)
    b = Builder("SM_FallenTree")
    pts, radii = [], []
    for i in range(10):
        t = i / 9
        pts.append((r2.uniform(-0.3, 0.3) + 0.8 * math.sin(t * 2.5), -11 + 25 * t, 1.6 - 0.9 * t + 0.2 * math.sin(t * 7)))
        radii.append(1.7 * (1 - 0.75 * t))
    b.tube(pts, radii, "Bark", segs=10)
    # Root plate: a ragged disc of earth and roots standing up at the butt end.
    b.sphere((0, -12.0, 3.0), 1.0, "Soil", scale=(4.2, 0.7, 3.6), segs=12)
    for k in range(14):
        a = 2 * math.pi * k / 14 + r2.uniform(-0.15, 0.15)
        out = (math.cos(a), math.sin(a))
        L = r2.uniform(3.0, 5.0)
        b.tube([(out[0] * 1.2, -11.6, 3.0 + out[1] * 1.2), (out[0] * L * 0.6, -12.2 + r2.uniform(-0.3, 0.3), 3.0 + out[1] * L * 0.55),
                (out[0] * L, -12.0 + r2.uniform(-0.6, 0.6), max(0.1, 3.0 + out[1] * L * 0.8))], [0.45, 0.25, 0.06], "Bark", segs=5)
    # Broken limbs: some up, some jammed into the ground.
    for (t, side, up) in ((0.35, 1, 0.9), (0.5, -1, -0.4), (0.62, 1, 0.5), (0.78, -1, 1.0), (0.9, 1, -0.6)):
        i = int(t * 9)
        p = pts[i]
        L = r2.uniform(3.0, 5.5)
        end = (p[0] + side * L * 0.8, p[1] + r2.uniform(0.5, 2.0), max(0.0, p[2] + up * L * 0.6))
        midp = ((p[0] + end[0]) / 2, (p[1] + end[1]) / 2 + 0.3, (p[2] + end[2]) / 2 + 0.3)
        b.tube([p, midp, end], [radii[i] * 0.4, radii[i] * 0.25, 0.08], "Bark", segs=6)
    for i in range(1, 8):                                                        # moss along the top
        p = pts[i]
        b.sphere((p[0], p[1], p[2] + radii[i] * 0.85), radii[i] * 0.6, "Moss", scale=(1.2, 2.2, 0.35), segs=8)
    return b.finish(smooth_angle=60)


def standalone_lantern():
    """A stone lantern on its own (the causeway's)."""
    b = Builder("SM_StoneLantern")
    stone_lantern(b, (0, 0, 0), 1.0)
    b.sphere((0.25, 0.1, 0.05), 0.22, "Moss", scale=(1.3, 1.0, 0.4), segs=6)
    return b.finish(smooth_angle=40)


# ------------------------------------------------------------------ Build

for o in list(bpy.data.objects):
    bpy.data.objects.remove(o)
made = [lighthouse(), windmill(), windmill_sails(), fish_market(), net_rack(), shrine(), lookout(), sign_post(), sign_arm(),
        field("SM_FieldVeg", "veg"), field("SM_FieldWheat", "wheat"), haystack(), scarecrow(),
        driftwood("SM_Driftwood1", 5), driftwood("SM_Driftwood2", 9),
        arrival_lift(), badge_desk(), stone_bridge(), crystals(),
        ruin_column("SM_RuinColumn", 6.0, False, True), ruin_column("SM_RuinColumnBroken", 3.4, True, False),
        ruin_column("SM_RuinColumnStump", 1.8, True, False), fallen_column(),
        ruin_arch("SM_RuinArch", False), ruin_arch("SM_RuinArchBroken", True),
        stilt_hut("SM_StiltHut", 3, False), stilt_hut("SM_StiltHutRuined", 8, True),
        fallen_tree(), standalone_lantern()]
for i, o in enumerate(made):
    o.location.x = i * 30.0  # spread out for review; the export re-centres each one
bpy.ops.wm.save_as_mainfile(filepath=OUT)

if EXPORT:
    os.makedirs(EXPORT, exist_ok=True)
    for o in made:
        bpy.ops.object.select_all(action="DESELECT")
        keep = o.location.copy()
        o.location = (0, 0, 0)
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        bpy.ops.export_scene.fbx(filepath=os.path.join(EXPORT, o.name + ".fbx"), use_selection=True,
                                 object_types={"MESH"}, axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                                 apply_unit_scale=True, mesh_smooth_type="OFF", add_leaf_bones=False, bake_anim=False)
        o.location = keep
print({"made": [o.name for o in made], "exported_to": EXPORT})
