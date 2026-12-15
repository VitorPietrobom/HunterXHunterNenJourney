"""The Hunter Exam's swamp beast: a hunched predator built in parts so Unity can animate it (see BeastAnimator.cs).
Reuses the helpers in build_props.py (everything above its "Build" section).
An empty root SM_SwampBeast with Body, Head (pivot at the neck), Jaw (pivot at the hinge),
LegFL/FR/BL/BR (pivot at shoulder/hip) and Tail (pivot at its root). Faces -Y (Unity +Z); feet on z = 0."""
import os, sys, math, json

HERE = os.path.dirname(os.path.abspath(__file__))
src = open(os.path.join(HERE, "build_props.py"), encoding="utf8").read()
exec(src.split("# ------------------------------------------------------------------ Build")[0])

OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "//beast.blend"
COLORS.update({
    "Hide": (0.26, 0.21, 0.15), "HideDark": (0.12, 0.1, 0.08), "Belly": (0.4, 0.33, 0.24), "Bone": (0.86, 0.8, 0.66),
    "BeastEye": (1.0, 0.55, 0.15), "Moss": (0.24, 0.33, 0.15), "Claw": (0.1, 0.09, 0.08), "Mouth": (0.35, 0.08, 0.07),
})


def loft(b, points, widths, heights, mat, segs=12):
    """An elliptical tube through points (along the body): widths are the x radii, heights the z radii."""
    before = set(b.bm.faces)
    rings = []
    for i, p in enumerate(points):
        p = Vector(p)
        d = (Vector(points[min(i + 1, len(points) - 1)]) - Vector(points[max(i - 1, 0)])).normalized()
        side = d.cross(Vector((0, 0, 1)))
        if side.length < 1e-3:
            side = Vector((1, 0, 0))
        side.normalize()
        up = side.cross(d).normalized()
        ring = []
        for k in range(segs):
            a = 2 * math.pi * k / segs
            ring.append(b.bm.verts.new(p + side * math.cos(a) * widths[i] + up * math.sin(a) * heights[i]))
        rings.append(ring)
    for i in range(len(rings) - 1):
        for k in range(segs):
            r0, r1 = rings[i], rings[i + 1]
            b.bm.faces.new((r0[k], r0[(k + 1) % segs], r1[(k + 1) % segs], r1[k]))
    b.bm.faces.new(list(reversed(rings[0])))
    b.bm.faces.new(rings[-1])
    return b._tag(before, mat)


def cone_to(b, base, tip, r, mat, segs=6):
    """A spike from base to tip."""
    base, tip = Vector(base), Vector(tip)
    d = tip - base
    rot = Vector((0, 0, 1)).rotation_difference(d.normalized()).to_euler()
    b.cyl((base + tip) / 2, r, 0.0, d.length, mat, segs=segs, rot=rot)


def swamp_beast(name="SM_SwampBeast"):
    root = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(root)

    def part(pname, pivot, build, parent=None):
        b = Builder(f"{name}_{pname}")
        build(b)
        o = b.finish(smooth_angle=50)
        o.name = f"{name}_{pname}"
        o.parent = parent or root
        o.location = pivot
        return o

    # ---- Body: a heavy forequarter tapering to lean hips, a spined ridge, moss on the back. Pivot mid-back.
    body_pivot = (0, 0.05, 0.95)

    def body(b):
        spine = [(0, 0.78, -0.08), (0, 0.55, -0.02), (0, 0.25, 0.04), (0, -0.1, 0.12), (0, -0.42, 0.14), (0, -0.66, 0.06), (0, -0.8, -0.04)]
        widths = [0.16, 0.27, 0.32, 0.4, 0.44, 0.36, 0.2]
        heights = [0.14, 0.27, 0.32, 0.4, 0.43, 0.36, 0.2]
        loft(b, spine, widths, heights, "Hide", segs=14)
        # A paler belly slung under the chest.
        b.sphere((0, -0.2, -0.22), 0.3, "Belly", scale=(1.0, 1.6, 0.55), segs=14)
        # Shoulder hump of darker, shaggier hide.
        b.sphere((0, -0.38, 0.3), 0.36, "HideDark", scale=(1.1, 1.25, 0.6), segs=14)
        # Bony spines along the ridge, tallest over the shoulders.
        for i, (y, h) in enumerate([(-0.62, 0.2), (-0.46, 0.3), (-0.3, 0.34), (-0.14, 0.3), (0.02, 0.24), (0.18, 0.2), (0.34, 0.15), (0.5, 0.11), (0.64, 0.08)]):
            z = 0.52 if y < -0.1 else 0.52 - (y + 0.1) * 0.55
            lean = 0.08 + 0.02 * i
            cone_to(b, (0, y, z - 0.06), (0, y + lean, z + h), 0.055 - 0.003 * i, "Bone", segs=6)
        # Moss tufts and a few warts on the back and flanks.
        for (x, y, z, s) in [(0.24, -0.25, 0.36, 0.13), (-0.27, -0.05, 0.31, 0.11), (0.2, 0.3, 0.2, 0.1), (-0.18, 0.5, 0.12, 0.08),
                             (-0.3, -0.48, 0.3, 0.1), (0.33, 0.05, 0.18, 0.08)]:
            b.sphere((x, y, z), s, "Moss", scale=(1.2, 1.3, 0.45), segs=8)
        for (x, y, z) in [(0.38, -0.3, 0.05), (-0.39, -0.18, 0.02), (0.3, 0.32, -0.02), (-0.28, 0.42, -0.05)]:
            b.sphere((x, y, z), 0.045, "HideDark", segs=6)

    body_o = part("Body", body_pivot, body)

    # ---- Head (child of Body, pivot at the neck): a long skull, brow ridge, swept-back horns, glowing eyes.
    def head(b):
        b.sphere((0, -0.18, 0.03), 0.31, "Hide", scale=(1.0, 1.2, 0.9), segs=16)            # skull
        loft(b, [(0, -0.3, -0.02), (0, -0.56, -0.07), (0, -0.74, -0.1)], [0.21, 0.16, 0.11], [0.16, 0.12, 0.085], "Hide", segs=12)  # snout
        b.sphere((0, -0.76, -0.08), 0.095, "HideDark", scale=(1.2, 0.8, 0.8), segs=8)          # nose pad
        for s in (-1, 1):
            b.sphere((s * 0.04, -0.83, -0.07), 0.026, "Claw", segs=6)                         # nostrils
            b.box((s * 0.14, -0.36, 0.16), (0.13, 0.2, 0.06), "HideDark", rot=(0.2, 0, s * 0.35))  # brow ridge
            b.sphere((s * 0.165, -0.4, 0.09), 0.052, "BeastEye", segs=8)                       # eyes
            b.tube([(s * 0.15, -0.16, 0.22), (s * 0.3, -0.1, 0.32), (s * 0.4, 0.0, 0.46), (s * 0.38, 0.08, 0.6)],
                   [0.08, 0.062, 0.04, 0.012], "Bone", segs=8)                                    # horns
            b.sphere((s * 0.27, -0.02, 0.1), 0.08, "HideDark", scale=(0.6, 1.0, 1.3), segs=8)  # ears
            cone_to(b, (s * 0.11, -0.58, -0.11), (s * 0.15, -0.62, 0.06), 0.04, "Bone", segs=6)  # upper tusks
        # Shaggy mane where the head meets the hump.
        for (x, z) in [(-0.16, 0.12), (0.0, 0.2), (0.16, 0.12)]:
            b.sphere((x, 0.08, z), 0.12, "HideDark", scale=(1, 1.3, 0.8), segs=8)

    # Every part hangs straight off the root (the FBX export garbles nested parts); Unity re-nests them (BeastAnimator).
    head_o = part("Head", (0, -0.73, 1.07), head)

    # ---- Jaw (child of Head, pivot at the hinge): opens on a wind-up.
    def jaw(b):
        loft(b, [(0, 0.0, 0.0), (0, -0.28, -0.03), (0, -0.55, -0.02)], [0.18, 0.14, 0.085], [0.08, 0.07, 0.045], "Hide", segs=10)
        b.box((0, -0.28, 0.04), (0.19, 0.48, 0.02), "Mouth")
        for s in (-1, 1):
            cone_to(b, (s * 0.12, -0.42, 0.02), (s * 0.18, -0.48, 0.27), 0.045, "Bone", segs=7)  # big lower tusks
            for k in range(3):
                cone_to(b, (s * (0.05 + 0.025 * k), -0.44 + 0.08 * k, 0.03), (s * (0.05 + 0.025 * k), -0.44 + 0.08 * k, 0.09), 0.015, "Bone", segs=4)

    part("Jaw", (0, -0.97, 0.95), jaw)

    # ---- Legs: thick forelegs with clawed paws; hind legs with a backward hock.
    def foreleg(b):
        b.tube([(0, 0, 0.05), (0, 0.02, -0.4), (0, -0.04, -0.68), (0, -0.1, -0.86)], [0.2, 0.16, 0.11, 0.1], "Hide", segs=10)
        b.sphere((0, -0.02, -0.12), 0.2, "Hide", scale=(0.9, 1.1, 1.35), segs=10)          # shoulder muscle
        b.sphere((0, -0.13, -0.9), 0.11, "HideDark", scale=(1.0, 1.35, 0.55), segs=10)        # paw
        for dx in (-0.06, 0.0, 0.06):
            cone_to(b, (dx, -0.22, -0.9), (dx, -0.33, -0.94), 0.025, "Claw", segs=5)

    def hindleg(b):
        b.tube([(0, 0, 0.05), (0, -0.12, -0.36), (0, 0.1, -0.64), (0, 0.0, -0.83)], [0.21, 0.15, 0.1, 0.09], "Hide", segs=10)
        b.sphere((0, -0.02, -0.14), 0.22, "Hide", scale=(0.85, 1.25, 1.3), segs=10)            # haunch
        b.sphere((0, -0.06, -0.87), 0.1, "HideDark", scale=(1.0, 1.3, 0.5), segs=10)
        for dx in (-0.05, 0.05):
            cone_to(b, (dx, -0.14, -0.87), (dx, -0.24, -0.91), 0.022, "Claw", segs=5)

    for s, side in ((-1, "L"), (1, "R")):
        part("LegF" + side, (s * 0.3, -0.5, 0.93), foreleg)
        part("LegB" + side, (s * 0.26, 0.58, 0.9), hindleg)

    # ---- Tail: a thick, low-slung tail ending in a bony club.
    def tail(b):
        b.tube([(0, 0, 0), (0, 0.22, 0.0), (0, 0.42, -0.12), (0, 0.55, -0.3)], [0.13, 0.1, 0.07, 0.045], "Hide", segs=8)
        b.sphere((0, 0.58, -0.34), 0.085, "Bone", scale=(1, 1.2, 1), segs=8)
        for (y, z) in [(0.18, 0.08), (0.36, -0.02)]:
            cone_to(b, (0, y, z), (0, y + 0.08, z + 0.1), 0.03, "Bone", segs=5)

    part("Tail", (0, 0.85, 0.87), tail)
    return root


for o in list(bpy.data.objects):
    bpy.data.objects.remove(o)
beast = swamp_beast()
bpy.ops.wm.save_as_mainfile(filepath=OUT)
print("@@JSON@@" + json.dumps({"ok": True, "made": [beast.name] + [c.name for c in beast.children_recursive]}))
