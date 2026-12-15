"""Procedural hero props for Hunter: Awakening. Each prop is one mesh object (origin at its base centre, front
along -Y) with named materials that Unity remaps to its own palette."""
import bpy, bmesh, math, random, sys
from mathutils import Matrix, Vector, Euler

OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "//props.blend"

COLORS = {
    "Hull": (0.2, 0.35, 0.55), "HullWhite": (0.86, 0.86, 0.82), "Bottom": (0.55, 0.16, 0.12), "Trim": (0.9, 0.85, 0.7),
    "Wood": (0.42, 0.3, 0.2), "DarkWood": (0.25, 0.17, 0.11), "Plaster": (0.88, 0.85, 0.78), "Timber": (0.3, 0.2, 0.13),
    "Roof": (0.62, 0.22, 0.16), "Stone": (0.5, 0.48, 0.45), "DarkStone": (0.3, 0.29, 0.28), "Glass": (0.12, 0.16, 0.2),
    "Metal": (0.25, 0.25, 0.27), "Accent": (0.85, 0.35, 0.1), "Lamp": (1.0, 0.8, 0.45), "Bark": (0.3, 0.27, 0.22),
    "Flowers": (0.85, 0.3, 0.45), "Leaves": (0.25, 0.45, 0.18),
    "Clothes": (0.3, 0.45, 0.6), "Pants": (0.22, 0.22, 0.28), "Skin": (0.85, 0.66, 0.52), "Hair": (0.15, 0.1, 0.07),
    "Shoes": (0.12, 0.1, 0.09), "Badge": (0.95, 0.95, 0.92),
}

def material(name):
    m = bpy.data.materials.get(name)
    if m is None:
        m = bpy.data.materials.new(name)
        c = COLORS.get(name, (0.7, 0.7, 0.7))
        m.diffuse_color = (*c, 1.0)
    return m

class Builder:
    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()
        self.mats = []

    def mi(self, mat):
        if mat not in self.mats:
            self.mats.append(mat)
        return self.mats.index(mat)

    def _tag(self, before, mat):
        idx = self.mi(mat)
        new = [f for f in self.bm.faces if f not in before]
        for f in new:
            f.material_index = idx
        return new

    def box(self, center, size, mat, rot=(0, 0, 0)):
        before = set(self.bm.faces)
        m = Matrix.Translation(Vector(center)) @ Euler(rot).to_matrix().to_4x4() @ Matrix.Diagonal((*size, 1.0))
        bmesh.ops.create_cube(self.bm, size=1.0, matrix=m)
        return self._tag(before, mat)

    def cyl(self, center, r1, r2, depth, mat, segs=12, rot=(0, 0, 0)):
        before = set(self.bm.faces)
        m = Matrix.Translation(Vector(center)) @ Euler(rot).to_matrix().to_4x4()
        bmesh.ops.create_cone(self.bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r1, radius2=r2, depth=depth, matrix=m)
        return self._tag(before, mat)

    def sphere(self, center, r, mat, scale=(1, 1, 1), segs=10):
        before = set(self.bm.faces)
        m = Matrix.Translation(Vector(center)) @ Matrix.Diagonal((*scale, 1.0))
        bmesh.ops.create_uvsphere(self.bm, u_segments=segs, v_segments=max(4, segs // 2), radius=r, matrix=m)
        return self._tag(before, mat)

    def torus(self, center, R, r, mat, rot=(0, 0, 0), segs=16, ring=6):
        before = set(self.bm.faces)
        M = Matrix.Translation(Vector(center)) @ Euler(rot).to_matrix().to_4x4()
        rows = []
        for i in range(segs):
            a = 2 * math.pi * i / segs
            row = []
            for j in range(ring):
                b = 2 * math.pi * j / ring
                p = Vector(((R + r * math.cos(b)) * math.cos(a), (R + r * math.cos(b)) * math.sin(a), r * math.sin(b)))
                row.append(self.bm.verts.new(M @ p))
            rows.append(row)
        for i in range(segs):
            for j in range(ring):
                a, b = rows[i], rows[(i + 1) % segs]
                self.bm.faces.new((a[j], b[j], b[(j + 1) % ring], a[(j + 1) % ring]))
        return self._tag(before, mat)

    def tube(self, points, radii, mat, segs=6):
        """A tapered tube through points (gnarled branches, rails)."""
        before = set(self.bm.faces)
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
                ring.append(self.bm.verts.new(p + (side * math.cos(a) + up * math.sin(a)) * radii[i]))
            rings.append(ring)
        for i in range(len(rings) - 1):
            for k in range(segs):
                a, b = rings[i], rings[i + 1]
                self.bm.faces.new((a[k], a[(k + 1) % segs], b[(k + 1) % segs], b[k]))
        self.bm.faces.new(list(reversed(rings[0])))
        self.bm.faces.new(rings[-1])
        return self._tag(before, mat)

    def poly(self, verts, mat):
        before = set(self.bm.faces)
        self.bm.faces.new([self.bm.verts.new(Vector(v)) for v in verts])
        return self._tag(before, mat)

    def finish(self, smooth_angle=None):
        bmesh.ops.remove_doubles(self.bm, verts=self.bm.verts, dist=0.0005)
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        mesh = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(mesh)
        self.bm.free()
        for m in self.mats:
            mesh.materials.append(material(m))
        obj = bpy.data.objects.new(self.name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        if smooth_angle:
            for p in mesh.polygons:
                p.use_smooth = True
            bpy.context.view_layer.objects.active = obj
            obj.select_set(True)
            bpy.ops.object.shade_smooth_by_angle(angle=math.radians(smooth_angle))
            obj.select_set(False)
        return obj

# ------------------------------------------------------------------ Boats

def hull(b, length, beam, depth, sheer, hull_mat, waterline=0.0, sections=18, ring=9):
    """A lofted hull along Y (bow at -Y, the Unity forward after export). Stern transom at +Y."""
    secs = []
    for i in range(sections + 1):
        t = i / sections                       # 0 = stern, 1 = bow
        y = (0.5 - t) * length
        w = beam / 2 * min(1.0, 1.12 * math.sqrt(max(0.0, 1 - t ** 2.4)))
        d = depth * (1 - 0.35 * t ** 3)
        s = sheer * t ** 2.2
        ring_pts = []
        for j in range(-ring, ring + 1):
            u = abs(j) / ring
            x = math.copysign(w * math.sin(u * math.pi / 2) ** 0.75, j) if j else 0.0
            z = -d * math.cos(u * math.pi / 2) ** 1.4 + s
            ring_pts.append(b.bm.verts.new((x, y, z)))
        secs.append(ring_pts)
    idx = {m: b.mi(m) for m in (hull_mat, "Bottom", "Trim", "Wood")}
    for i in range(sections):
        a, c = secs[i], secs[i + 1]
        for j in range(2 * ring):
            f = b.bm.faces.new((a[j], c[j], c[j + 1], a[j + 1]))
            zc = sum(v.co.z for v in f.verts) / 4
            top = min(abs(j - ring), abs(j + 1 - ring))
            f.material_index = idx["Bottom"] if zc < waterline else (idx["Trim"] if top >= ring - 1 else idx[hull_mat])
    deck = b.bm.faces.new([s[0] for s in secs] + [s[-1] for s in reversed(secs)])
    deck.material_index = idx["Wood"]
    transom = b.bm.faces.new(list(reversed(secs[0])))
    transom.material_index = idx[hull_mat]
    # A rub rail along the sheer.
    for side in (0, -1):
        pts = [secs[i][side].co.copy() + Vector((0, 0, 0.08)) for i in range(0, sections + 1)]
        b.tube(pts, [0.07] * len(pts), "Trim", segs=5)

def fishing_boat():
    b = Builder("SM_FishingBoat")
    hull(b, 7.0, 2.4, 1.0, 0.55, "Hull", waterline=-0.45)
    b.box((0, 0.8, 0.75), (1.5, 1.8, 1.5), "Plaster")             # wheelhouse
    b.box((0, 0.8, 1.6), (1.8, 2.1, 0.12), "Roof")
    for x in (-0.76, 0.76):
        b.box((x, 0.6, 1.0), (0.04, 1.0, 0.5), "Glass")
    b.box((0, -0.12, 1.0), (1.1, 0.04, 0.5), "Glass")
    b.cyl((0, -1.6, 2.4), 0.07, 0.05, 4.8, "Wood", segs=8)        # mast
    b.cyl((0, -0.5, 1.4), 0.05, 0.05, 2.4, "Wood", segs=6, rot=(math.radians(80), 0, 0))  # boom
    for y in (-2.2, -1.2, 2.0):                                    # buoys and crates on deck
        b.sphere((0.75, y, 0.35), 0.18, "Accent")
    b.box((-0.5, 2.3, 0.3), (0.6, 0.5, 0.4), "Wood")
    b.box((-0.4, -0.6, 0.25), (0.5, 0.5, 0.3), "Wood")
    for i in range(6):                                             # fenders hanging over the side
        y = -2.0 + i * 0.8
        b.cyl((1.18, y, -0.05), 0.09, 0.09, 0.35, "Metal", segs=6)
    return b.finish(smooth_angle=40)

def rowboat():
    b = Builder("SM_Rowboat")
    hull(b, 3.6, 1.3, 0.5, 0.25, "Hull", waterline=-0.25, sections=12, ring=6)
    for y in (-0.4, 0.5):
        b.box((0, y, 0.0), (1.1, 0.25, 0.05), "Wood")
    for s in (-1, 1):
        b.cyl((s * 0.9, 0.1, 0.1), 0.03, 0.03, 2.2, "Wood", segs=5, rot=(math.radians(90), 0, math.radians(s * 15)))
    return b.finish(smooth_angle=40)

def ferry():
    b = Builder("SM_Ferry")
    hull(b, 14.0, 4.6, 1.6, 0.8, "HullWhite", waterline=-0.7, sections=22, ring=10)
    b.box((0, 1.0, 1.1), (3.4, 7.0, 2.2), "Plaster")              # cabin
    b.box((0, 1.0, 2.25), (3.8, 7.6, 0.14), "Roof")
    for x in (-1.71, 1.71):
        for k in range(6):
            b.box((x, -1.6 + k * 1.05, 1.35), (0.04, 0.7, 0.7), "Glass")
    b.box((0, 2.0, 3.1), (2.4, 2.8, 1.6), "Plaster")              # bridge
    b.box((0, 2.0, 3.95), (2.8, 3.2, 0.12), "Roof")
    b.box((0, 0.58, 3.25), (2.0, 0.04, 0.7), "Glass")
    b.cyl((0, 4.0, 3.6), 0.45, 0.4, 2.4, "HullWhite", segs=12)   # funnel
    b.cyl((0, 4.0, 4.4), 0.47, 0.47, 0.5, "Accent", segs=12)
    # Deck railing round the bow and stern.
    for side in (-1, 1):
        posts = []
        for k in range(12):
            t = k / 11
            y = -6.3 + t * 3.6
            x = side * (2.3 * min(1.0, 1.12 * math.sqrt(max(0.0, 1 - ((0.5 - y / 14.0)) ** 2.4))) - 0.25)
            posts.append(Vector((x, y, 0.0)))
        for p in posts:
            b.cyl(p + Vector((0, 0, 0.55)), 0.04, 0.04, 1.0, "Metal", segs=5)
        b.tube([p + Vector((0, 0, 1.05)) for p in posts], [0.05] * len(posts), "Metal", segs=5)
    b.torus((1.75, 3.5, 1.4), 0.35, 0.09, "Accent", rot=(0, math.radians(90), 0))
    b.torus((-1.75, -0.5, 1.4), 0.35, 0.09, "Accent", rot=(0, math.radians(90), 0))
    return b.finish(smooth_angle=40)

# ------------------------------------------------------------------ Houses

def house(name, w, d, h, roof_pitch, timber=True, porch=False, dormer=False, roof_mat="Roof"):
    """Origin at the front-centre of the plinth's base; the door faces -Y."""
    b = Builder(name)
    b.box((0, d / 2, 0.25), (w + 0.4, d + 0.4, 0.5), "Stone")                       # plinth
    b.box((0, d / 2, 0.5 + h / 2), (w, d, h), "Plaster")                           # walls
    top = 0.5 + h
    rise = (w / 2) * math.tan(math.radians(roof_pitch))
    # Gable ends (plaster triangles) front and back.
    for y in (0.0, d):
        b.poly([(-w / 2, y, top), (w / 2, y, top), (0, y, top + rise)] if y else [(w / 2, y, top), (-w / 2, y, top), (0, y, top + rise)], "Plaster")
    # Roof slabs with overhang and thickness.
    over = 0.45
    slope = math.hypot(w / 2 + over, rise + over * math.tan(math.radians(roof_pitch)))
    ang = math.radians(roof_pitch)
    for s in (-1, 1):
        cx = s * (w / 4 + over / 2) * 1.0
        cz = top + rise / 2 - over * math.tan(ang) / 2 + 0.12
        b.box((cx, d / 2, cz), (slope, d + 2 * over, 0.16), roof_mat, rot=(0, s * ang, 0))
    b.box((0, d / 2, top + rise + 0.1), (0.22, d + 2 * over + 0.1, 0.22), "Timber")    # ridge
    # Chimney.
    b.box((w * 0.25, d * 0.65, top + rise * 0.8), (0.7, 0.7, rise * 1.2 + 1.0), "Stone")
    b.box((w * 0.25, d * 0.65, top + rise * 1.4 + 0.55), (0.85, 0.85, 0.12), "DarkStone")
    if timber:
        for x in (-w / 2, w / 2):                                                       # corner posts
            for y in (0.0, d):
                b.box((x, y, 0.5 + h / 2), (0.22, 0.22, h), "Timber")
        for z in (0.55, 0.5 + h / 2, 0.5 + h - 0.08):                                   # rails front and back
            for y in (-0.03, d + 0.03):
                b.box((0, y, z), (w, 0.08, 0.16), "Timber")
        for s in (-1, 1):                                                               # braces
            b.box((s * (w / 2 - 0.55), -0.03, 0.5 + h * 0.75), (0.12, 0.06, math.hypot(0.9, h / 2) ), "Timber", rot=(0, s * math.atan2(0.9, h / 2), 0))
    # Door with a frame and a step.
    b.box((0, -0.04, 0.5 + 1.05), (1.1, 0.1, 2.1), "DarkWood")
    b.box((0, -0.07, 0.5 + 2.15), (1.4, 0.12, 0.14), "Timber")
    b.box((0, -0.45, 0.12), (1.5, 0.6, 0.24), "Stone")
    # Windows: frame, glass, shutters, sill and a flower box.
    rows = [0.5 + h * 0.55] if h < 4 else [0.5 + h * 0.3, 0.5 + h * 0.75]
    for z in rows:
        for x in (-w * 0.3, w * 0.3):
            if z < 0.5 + h * 0.5 and abs(x) < 0.9:
                continue
            b.box((x, -0.03, z), (0.9, 0.06, 0.95), "Glass")
            b.box((x, -0.06, z), (1.0, 0.05, 0.08), "Timber")
            b.box((x, -0.06, z), (0.08, 0.05, 1.05), "Timber")
            for s in (-1, 1):
                b.box((x + s * 0.72, -0.07, z), (0.42, 0.05, 1.0), roof_mat)
            b.box((x, -0.2, z - 0.55), (1.0, 0.3, 0.2), "DarkWood")
            for k in range(5):
                b.sphere((x - 0.4 + k * 0.2, -0.22, z - 0.4), 0.12, "Flowers" if k % 2 else "Leaves", segs=6)
    # Back and side windows, glass only.
    for x in (-w * 0.25, w * 0.25):
        b.box((x, d + 0.03, 0.5 + h * 0.55), (0.8, 0.06, 0.8), "Glass")
    b.box((w / 2 + 0.03, d / 2, 0.5 + h * 0.55), (0.06, 0.8, 0.8), "Glass")
    if porch:
        for x in (-1.1, 1.1):
            b.box((x, -1.6, 0.5 + 1.25), (0.16, 0.16, 2.5), "Timber")
        b.box((0, -0.9, 0.5 + 2.65), (3.0, 2.0, 0.12), roof_mat, rot=(math.radians(-12), 0, 0))
        b.box((0, -0.9, 0.35), (3.0, 1.8, 0.2), "Wood")
    if dormer:
        b.box((-w * 0.18, d * 0.3, top + rise * 0.45), (1.3, 1.2, 1.1), "Plaster")
        b.box((-w * 0.18, d * 0.3 - 0.61, top + rise * 0.45), (0.7, 0.04, 0.6), "Glass")
        b.box((-w * 0.18, d * 0.3, top + rise * 0.45 + 0.65), (1.6, 1.5, 0.12), roof_mat)
    return b.finish()

# ------------------------------------------------------------------ Village clutter

def barrel():
    b = Builder("SM_Barrel")
    rings = 8
    pts = [(0, 0, 0.0)]
    for i in range(rings + 1):
        z = i / rings * 1.0
        r = 0.33 + 0.07 * math.sin(math.pi * i / rings)
        pts.append((r, z))
    before = set(b.bm.faces)
    segs = 12
    vs = []
    for i in range(rings + 1):
        z = i / rings
        r = 0.33 + 0.07 * math.sin(math.pi * i / rings)
        vs.append([b.bm.verts.new((r * math.cos(2 * math.pi * k / segs), r * math.sin(2 * math.pi * k / segs), z)) for k in range(segs)])
    for i in range(rings):
        for k in range(segs):
            b.bm.faces.new((vs[i][k], vs[i][(k + 1) % segs], vs[i + 1][(k + 1) % segs], vs[i + 1][k]))
    b.bm.faces.new(list(reversed(vs[0])))
    b.bm.faces.new(vs[-1])
    b._tag(before, "Wood")
    for z in (0.12, 0.88):
        b.torus((0, 0, z), 0.37, 0.025, "Metal", segs=14, ring=4)
    b.torus((0, 0, 0.5), 0.4, 0.025, "Metal", segs=14, ring=4)
    return b.finish(smooth_angle=50)

def crate():
    b = Builder("SM_Crate")
    b.box((0, 0, 0.4), (0.76, 0.76, 0.76), "Wood")
    for s in (-1, 1):
        for axis in range(3):
            pass
    for x in (-0.39, 0.39):
        for y in (-0.39, 0.39):
            b.box((x, y, 0.4), (0.08, 0.08, 0.8), "DarkWood")
    for z in (0.02, 0.78):
        for y in (-0.39, 0.39):
            b.box((0, y, z), (0.8, 0.08, 0.08), "DarkWood")
        for x in (-0.39, 0.39):
            b.box((x, 0, z), (0.08, 0.8, 0.08), "DarkWood")
    for s in (-1, 1):
        b.box((0, s * 0.395, 0.4), (0.06, 0.04, 1.0), "DarkWood", rot=(0, math.radians(45), 0))
    return b.finish()

def lamp_post():
    b = Builder("SM_LampPost")
    b.cyl((0, 0, 0.15), 0.22, 0.2, 0.3, "DarkStone", segs=8)
    b.cyl((0, 0, 1.75), 0.07, 0.06, 3.2, "Metal", segs=8)
    b.box((0, -0.35, 3.25), (0.06, 0.7, 0.06), "Metal")
    b.box((0, -0.65, 2.95), (0.32, 0.32, 0.45), "Lamp")
    b.cyl((0, -0.65, 3.27), 0.28, 0.02, 0.22, "Metal", segs=4, rot=(0, 0, math.radians(45)))
    return b.finish()

# ------------------------------------------------------------------ Exam site

def exam_tower():
    """A stone keep: 38 m drum (r 9 -> 8), buttresses, string courses, arrow slits, a corbelled crown with
    merlons. The walkable top (y = 38) is a separate floor in Unity."""
    b = Builder("SM_ExamTower")
    H, R0, R1, segs = 38.0, 9.0, 8.0, 24
    b.cyl((0, 0, H / 2), R0, R1, H, "Stone", segs=segs)
    for k in range(1, 6):                                                  # string courses
        z = k * H / 6
        r = R0 + (R1 - R0) * z / H + 0.18
        b.cyl((0, 0, z), r, r, 0.35, "DarkStone", segs=segs)
    # The stair: a ramp spiralling 2.25 turns up the outside, railing on the open side. It starts by the door
    # (south, -Y) and arrives at the crown at ARRIVE.
    turns, width, a0 = 2.25, 2.6, -math.pi / 2 + 0.35
    arrive = a0 + turns * 2 * math.pi
    n = 180
    inner, outer, inner_b, outer_b, rail = [], [], [], [], []
    for i in range(n + 1):
        t = i / n
        a, z = a0 + t * turns * 2 * math.pi, t * H + 0.02
        rw = R0 + (R1 - R0) * z / H - 0.05
        d = Vector((math.cos(a), math.sin(a), 0))
        inner.append(b.bm.verts.new(d * rw + Vector((0, 0, z))))
        outer.append(b.bm.verts.new(d * (rw + width) + Vector((0, 0, z))))
        inner_b.append(b.bm.verts.new(d * rw + Vector((0, 0, z - 0.45))))
        outer_b.append(b.bm.verts.new(d * (rw + width) + Vector((0, 0, z - 0.45))))
        rail.append(d * (rw + width - 0.1) + Vector((0, 0, z + 1.0)))
    before = set(b.bm.faces)
    for i in range(n):
        b.bm.faces.new((inner[i], outer[i], outer[i + 1], inner[i + 1]))           # tread
        b.bm.faces.new((outer[i], outer_b[i], outer_b[i + 1], outer[i + 1]))       # edge
        b.bm.faces.new((inner_b[i + 1], outer_b[i + 1], outer_b[i], inner_b[i]))   # underside
    b._tag(before, "Stone")
    b.tube(rail, [0.06] * len(rail), "DarkWood", segs=5)
    for i in range(0, n + 1, 4):
        p = rail[i]
        b.cyl((p.x, p.y, p.z - 0.5), 0.06, 0.06, 1.0, "DarkWood", segs=5)
    def near_arrival(a):
        return abs((a - arrive + math.pi) % (2 * math.pi) - math.pi) < 0.45
    for k in range(12):                                                    # arrow slits in two tiers
        a = 2 * math.pi * k / 12 + (0.26 if k % 2 else 0)
        for z in (14.0, 27.0):
            r = R0 + (R1 - R0) * z / H
            c = Vector((math.cos(a), math.sin(a), 0)) * (r - 0.02)
            b.box((c.x, c.y, z), (0.35, 0.2, 2.2), "Glass", rot=(0, 0, a + math.pi / 2))
    b.box((0, -R0 - 0.05, 2.3), (2.6, 0.5, 4.6), "DarkWood")               # great door
    b.box((0, -R0 - 0.2, 4.85), (3.4, 0.6, 0.5), "DarkStone")
    # Crown: corbels, a wider ring and merlons.
    for k in range(segs):
        a = 2 * math.pi * k / segs
        if near_arrival(a):
            continue
        c = Vector((math.cos(a), math.sin(a), 0)) * (R1 + 0.5)
        b.box((c.x, c.y, H - 0.9), (0.6, 1.0, 1.2), "DarkStone", rot=(0, 0, a + math.pi / 2))
    b.cyl((0, 0, H - 0.15), R1 + 1.3, R1 + 1.3, 0.5, "Stone", segs=segs)
    for k in range(segs):
        if k % 2:
            continue
        a = 2 * math.pi * (k + 0.5) / segs
        if near_arrival(a):
            continue
        c = Vector((math.cos(a), math.sin(a), 0)) * (R1 + 1.0)
        b.box((c.x, c.y, H + 0.75), (1.5, 0.6, 1.4), "Stone", rot=(0, 0, a + math.pi / 2))
    return b.finish()

def dead_tree(name, seed, height):
    rnd = random.Random(seed)
    b = Builder(name)
    def branch(start, direction, length, radius, depth):
        pts, radii = [start], [radius]
        p, d = Vector(start), Vector(direction).normalized()
        steps = 5
        for i in range(steps):
            d = (d + Vector((rnd.uniform(-0.35, 0.35), rnd.uniform(-0.35, 0.35), rnd.uniform(-0.1, 0.2)))).normalized()
            p = p + d * length / steps
            pts.append(p.copy())
            radii.append(radius * (1 - (i + 1) / (steps + 0.6)))
        b.tube(pts, radii, "Bark", segs=7 if depth == 0 else 5)
        if depth < 2:
            for k in range(rnd.randint(2, 3) if depth == 0 else rnd.randint(1, 2)):
                j = rnd.randint(2, steps - 1)
                a = rnd.uniform(0, 2 * math.pi)
                nd = (d * 0.4 + Vector((math.cos(a), math.sin(a), rnd.uniform(0.1, 0.7)))).normalized()
                branch(pts[j], nd, length * rnd.uniform(0.4, 0.6), radii[j] * 0.7, depth + 1)
    lean = Vector((rnd.uniform(-0.2, 0.2), rnd.uniform(-0.2, 0.2), 1))
    branch((0, 0, -0.3), lean, height, 0.38 * height / 7, 0)
    for k in range(5):                                                      # flared roots
        a = 2 * math.pi * k / 5 + rnd.uniform(-0.3, 0.3)
        out = Vector((math.cos(a), math.sin(a), 0))
        b.tube([(0, 0, 0.9), tuple(out * 0.7 + Vector((0, 0, 0.25))), tuple(out * 1.5 + Vector((0, 0, -0.2)))], [0.22, 0.14, 0.05], "Bark", segs=5)
    return b.finish(smooth_angle=60)


# ------------------------------------------------------------------ Figures

def figure(name, scale=1.0, girth=1.0, examiner=False):
    """A stylised person in parts so Unity can swing the limbs: an empty root with Body, LegL/R (pivot at the hip)
    and ArmL/R (pivot at the shoulder). Faces -Y (Unity +Z)."""
    root = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(root)
    hip, shoulder = 0.95 * scale, 1.42 * scale
    sx = 0.13 * girth * scale

    def part(pname, pivot, build):
        b = Builder(f"{name}_{pname}")
        build(b)
        o = b.finish(smooth_angle=45)
        o.name = f"{name}_{pname}"
        o.location = pivot
        o.parent = root
        return o

    def body(b):
        torso_mat = "Clothes"
        b.cyl((0, 0, hip + 0.02 * scale), 0.2 * girth * scale, 0.19 * girth * scale, 0.14 * scale, "Pants", segs=10)
        b.cyl((0, 0, (hip + shoulder) / 2 + 0.03 * scale), 0.2 * girth * scale, 0.25 * girth * scale, (shoulder - hip) * 0.95, torso_mat, segs=10)
        b.cyl((0, 0, shoulder + 0.05 * scale), 0.06 * scale, 0.055 * scale, 0.12 * scale, "Skin", segs=8)
        b.sphere((0, 0, shoulder + 0.22 * scale), 0.13 * scale, "Skin", scale=(1, 1.05, 1.15), segs=12)
        b.sphere((0, 0.035 * scale, shoulder + 0.3 * scale), 0.136 * scale, "Hair", scale=(1.02, 1.0, 0.75), segs=12)
        if examiner:
            b.box((0, -0.235 * girth * scale, shoulder - 0.15 * scale), (0.07 * scale, 0.03, 0.3 * scale), "Accent")   # tie
            b.cyl((0, 0, shoulder + 0.37 * scale), 0.17 * scale, 0.17 * scale, 0.03 * scale, "Pants", segs=14)       # hat brim
            b.cyl((0, 0, shoulder + 0.45 * scale), 0.11 * scale, 0.1 * scale, 0.16 * scale, "Pants", segs=14)
        else:
            b.box((0.09 * scale, -0.235 * girth * scale, shoulder - 0.17 * scale), (0.11 * scale, 0.02, 0.08 * scale), "Badge")
            b.box((0, 0.2 * girth * scale, (hip + shoulder) / 2 + 0.05 * scale), (0.28 * girth * scale, 0.14 * scale, 0.34 * scale), "Wood")  # pack

    def leg(b):
        b.cyl((0, 0, -0.43 * scale), sx * 0.8, sx * 0.62, 0.86 * scale, "Pants", segs=8)
        b.box((0, -0.06 * scale, -0.9 * scale), (0.13 * scale, 0.27 * scale, 0.1 * scale), "Shoes")

    def arm(b):
        b.cyl((0, 0, -0.28 * scale), 0.065 * girth * scale, 0.05 * girth * scale, 0.56 * scale, "Clothes", segs=8)
        b.sphere((0, 0, -0.6 * scale), 0.055 * scale, "Skin", segs=8)

    part("Body", (0, 0, 0), body)
    for s, side in ((-1, "L"), (1, "R")):
        part("Leg" + side, (s * 0.1 * girth * scale, 0, hip), leg)
        part("Arm" + side, (s * 0.27 * girth * scale, 0, shoulder), arm)
    return root

# ------------------------------------------------------------------ Build

for o in list(bpy.data.objects):
    bpy.data.objects.remove(o)
made = [fishing_boat(), rowboat(), ferry(),
        house("SM_HouseA", 5.6, 5.0, 4.8, 38, timber=True, dormer=True),
        house("SM_HouseB", 6.4, 4.6, 3.2, 32, timber=False, porch=True),
        house("SM_HouseC", 4.6, 5.4, 5.6, 45, timber=True),
        barrel(), crate(), lamp_post(), exam_tower(),
        dead_tree("SM_DeadTree1", 3, 7.0), dead_tree("SM_DeadTree2", 11, 8.5), dead_tree("SM_DeadTree3", 29, 6.0),
        figure("SM_Candidate"), figure("SM_CandidateBig", 1.12, 1.35), figure("SM_CandidateSlim", 0.95, 0.8),
        figure("SM_Examiner", 1.1, 0.85, examiner=True)]
for i, o in enumerate(made):
    o.location.x = i * 25.0  # spread out for review; the batch export re-centres each one
bpy.ops.wm.save_as_mainfile(filepath=OUT)
print({"made": [o.name for o in made]})
