"""Training-yard props for Hunter: Awakening: the gym shed over the Lift Rack, fence and gate, training dummies and
arena benches. Reuses the helpers in build_props.py (everything above its "Build" section).
Unity: -Y here is the prop's front (+Z in Unity); origin at the base centre."""
import os, sys, math

HERE = os.path.dirname(os.path.abspath(__file__))
src = open(os.path.join(HERE, "build_props.py"), encoding="utf8").read()
exec(src.split("# ------------------------------------------------------------------ Build")[0])

OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "//gym.blend"
COLORS.update({
    "Canvas": (0.62, 0.52, 0.36), "Rubber": (0.14, 0.14, 0.15), "Straw": (0.78, 0.66, 0.38), "Rope": (0.55, 0.45, 0.3),
    "Sign": (0.82, 0.74, 0.55), "Iron": (0.16, 0.16, 0.17), "Paint": (0.75, 0.22, 0.16),
})


def gym_shed():
    """An open-fronted timber shed over the Lift Rack. The open side faces Unity -Z (Blender +Y), where the player
    stands and the camera looks in; the back wall carries a dumbbell rack, a heavy bag hangs at the left."""
    b = Builder("SM_GymShed")
    W, front, back, hf, hb = 7.0, 1.9, -3.4, 3.4, 2.7
    # Rubber floor mats.
    b.box((0, (front + back) / 2, 0.015), (W - 0.4, front - back - 0.3, 0.03), "Rubber")
    # Corner and mid posts.
    for x in (-W / 2, W / 2):
        for y, h in ((front, hf), (back, hb), ((front + back) / 2, (hf + hb) / 2)):
            b.box((x, y, h / 2), (0.2, 0.2, h), "DarkWood")
    # Beams under the roof.
    b.box((0, front, hf - 0.12), (W + 0.2, 0.22, 0.24), "DarkWood")
    b.box((0, back, hb - 0.12), (W + 0.2, 0.22, 0.24), "DarkWood")
    for x in (-W / 2, 0.0, W / 2):
        L = math.hypot(front - back, hf - hb)
        ang = math.atan2(hf - hb, front - back)
        b.box((x, (front + back) / 2, (hf + hb) / 2 - 0.1), (0.16, L, 0.2), "Wood", rot=(ang, 0, 0))
    # Roof: a single pitch, higher at the open front, with an overhang.
    L = math.hypot(front - back, hf - hb) + 1.0
    ang = math.atan2(hf - hb, front - back)
    b.box((0, (front + back) / 2, (hf + hb) / 2 + 0.08), (W + 0.9, L, 0.1), "Roof", rot=(ang, 0, 0))
    # Back wall of planks, with gaps.
    for i in range(14):
        x = -W / 2 + 0.25 + i * (W - 0.5) / 13
        b.box((x, back - 0.05, (hb - 0.25) / 2), (0.46, 0.06, hb - 0.25), "Wood")
    # Side walls: waist-high planks on the back half.
    for x in (-W / 2, W / 2):
        for k in range(3):
            b.box((x, back + 1.25, 0.25 + k * 0.38), (0.06, 2.5, 0.3), "Wood")
    # Dumbbell rack against the back wall (right of centre).
    for z in (0.45, 0.9):
        b.box((2.0, back + 0.35, z), (1.9, 0.42, 0.05), "Iron")
    for x in (1.15, 2.85):
        b.box((x, back + 0.35, 0.47), (0.06, 0.42, 0.94), "Iron")
    for row, z in enumerate((0.52, 0.97)):
        for k in range(4):
            x = 1.35 + k * 0.43
            r = 0.07 + 0.015 * (k + row * 2)
            b.cyl((x, back + 0.35, z + r), 0.018, 0.018, 0.34, "Metal", segs=6, rot=(0, math.pi / 2, 0))
            for s in (-1, 1):
                b.cyl((x + s * 0.14, back + 0.35, z + r), r, r, 0.07, "Iron", segs=10, rot=(0, math.pi / 2, 0))
    # Kettlebells on the floor.
    for k, x in enumerate((-0.6, -0.25, 0.1)):
        r = 0.11 + 0.02 * k
        b.sphere((x - 1.6, back + 0.45, r), r, "Iron", segs=10)
        b.torus((x - 1.6, back + 0.45, 2 * r + 0.04), 0.06, 0.017, "Iron", rot=(math.pi / 2, 0, 0), segs=10, ring=5)
    # Heavy bag hanging from the left rafter, on a chain.
    bx, by = -W / 2 + 1.0, back + 1.6
    rafter_z = hb + (hf - hb) * (by - back) / (front - back) - 0.25
    b.cyl((bx, by, rafter_z - 0.45), 0.015, 0.015, 0.9, "Metal", segs=5)
    b.cyl((bx, by, rafter_z - 1.45), 0.2, 0.2, 1.1, "Canvas", segs=12)
    b.cyl((bx, by, rafter_z - 0.88), 0.21, 0.21, 0.06, "Rubber", segs=12)
    b.cyl((bx, by, rafter_z - 2.02), 0.21, 0.21, 0.06, "Rubber", segs=12)
    # A water bucket and a towel on a peg by the front-right post.
    b.cyl((W / 2 - 0.45, front - 0.4, 0.17), 0.17, 0.14, 0.34, "Wood", segs=10)
    b.box((W / 2 - 0.08, front - 0.6, 1.3), (0.03, 0.35, 0.55), "Sign")
    # Sign board on the front beam (text added in Unity).
    b.box((0, front + 0.13, hf + 0.3), (2.4, 0.06, 0.55), "Sign")
    b.box((0, front + 0.11, hf + 0.3), (2.55, 0.04, 0.68), "DarkWood")
    return b.finish()


def fence_section():
    """3 m of post-and-rail fence along X (posts at both ends: sections share them)."""
    b = Builder("SM_FenceSection")
    for x in (-1.5, 1.5):
        b.box((x, 0, 0.6), (0.14, 0.14, 1.2), "DarkWood")
        b.box((x, 0, 1.22), (0.18, 0.18, 0.05), "DarkWood")
    for z in (0.45, 0.95):
        b.box((0, 0, z), (3.0, 0.06, 0.12), "Wood")
    return b.finish()


def gate_arch():
    """The yard's gate: two stout posts, a crossbeam with a small roof and a hanging sign (text in Unity)."""
    b = Builder("SM_GateArch")
    for x in (-2.3, 2.3):
        b.box((x, 0, 1.75), (0.32, 0.32, 3.5), "DarkWood")
        b.box((x, 0, 0.15), (0.5, 0.5, 0.3), "Stone")
    b.box((0, 0, 3.45), (5.4, 0.3, 0.3), "DarkWood")
    for s in (-1, 1):
        b.box((0, s * 0.32, 3.78), (5.9, 0.55, 0.07), "Roof", rot=(s * math.radians(-28), 0, 0))
    for x in (-0.9, 0.9):
        b.cyl((x, 0, 3.08), 0.015, 0.015, 0.45, "Metal", segs=5)
    b.box((0, 0, 2.62), (2.6, 0.08, 0.5), "Sign")
    b.box((0, 0, 2.62), (2.72, 0.05, 0.6), "DarkWood")
    # Diagonal braces.
    for s in (-1, 1):
        b.box((s * 1.95, 0, 3.05), (0.12, 0.14, 0.9), "DarkWood", rot=(0, s * math.radians(-45), 0))
    return b.finish()


def training_dummy():
    """A wooden striking post: a cross-footed stand, a straw-wrapped torso, a sack head and two stub arms."""
    b = Builder("SM_TrainingDummy")
    b.box((0, 0, 0.06), (1.0, 0.14, 0.12), "DarkWood")
    b.box((0, 0, 0.06), (0.14, 1.0, 0.12), "DarkWood")
    b.cyl((0, 0, 0.8), 0.07, 0.07, 1.5, "Wood", segs=8)
    b.cyl((0, 0, 1.15), 0.24, 0.21, 0.75, "Straw", segs=12)
    for z in (0.92, 1.15, 1.38):
        b.cyl((0, 0, z), 0.245, 0.245, 0.04, "Rope", segs=12)
    b.sphere((0, 0, 1.72), 0.17, "Canvas", scale=(1, 1, 1.1), segs=10)
    b.box((0, 0, 1.33), (0.9, 0.08, 0.08), "Wood")
    for s in (-1, 1):
        b.cyl((s * 0.46, 0, 1.33), 0.06, 0.06, 0.18, "Canvas", segs=8, rot=(0, math.pi / 2, 0))
    return b.finish()


def spectator_bench():
    """A two-step wooden bleacher, 4 m long along X; people sit facing -Y (Unity +Z)."""
    b = Builder("SM_SpectatorBench")
    for x in (-1.85, -0.6, 0.6, 1.85):
        b.box((x, 0.2, 0.22), (0.1, 0.1, 0.44), "DarkWood")
        b.box((x, 0.75, 0.45), (0.1, 0.1, 0.9), "DarkWood")
        b.box((x, 0.47, 0.42), (0.08, 0.7, 0.06), "DarkWood", rot=(math.radians(-38), 0, 0))
    for y, z in ((0.2, 0.46), (0.75, 0.92)):
        b.box((0, y, z), (4.0, 0.42, 0.06), "Wood")
    b.box((0, 0.42, 0.18), (4.0, 0.04, 0.3), "Wood")
    return b.finish()


def weight_stone():
    """A round lifting stone and a tractor tyre: yard clutter for strongmen."""
    b = Builder("SM_TyreStack")
    for k in range(2):
        b.torus((0.15 * k, 0.1 * k, 0.16 + 0.3 * k), 0.55, 0.16, "Rubber", segs=18, ring=8)
    b.sphere((1.2, -0.3, 0.28), 0.3, "Stone", scale=(1, 1, 0.92), segs=12)
    return b.finish()


for o in list(bpy.data.objects):
    bpy.data.objects.remove(o)
made = [gym_shed(), fence_section(), gate_arch(), training_dummy(), spectator_bench(), weight_stone()]
for i, o in enumerate(made):
    o.location.x = i * 12.0
bpy.ops.wm.save_as_mainfile(filepath=OUT)
print({"made": [o.name for o in made]})
