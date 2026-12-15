"""The original playable Hunter: an anime-proportioned teen body, built from code.

Lofted parts (torso, limbs, head, hands, feet) are unioned into one watertight skin by a voxel remesh and smoothed,
clothes are material zones cut on clean planes (shirt, trousers, boots), the face is a painted decal (alpha-cut
anime eyes, brows and mouth) laid onto the head, and the hair is a cap with tapered spikes. A Mixamo-named skeleton
(Unity's Humanoid mapping knows the names, so every shared Mixamo clip plays on it) is bound with heat weights;
face and hair ride the head bone. Exports Rivals/Hunter/Hunter.fbx and renders previews.

Every material is a customization slot named for what it is (Skin, Top, Bottom, Shoes, Hair, Face): the game tints
them per hunter.

Usage: blender -b --factory-startup --python build_hunter.py -- OUT_BLEND OUT_FBX PREVIEW_DIR
"""
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT_BLEND = args[0] if len(args) > 0 else "//hunter.blend"
OUT_FBX = args[1] if len(args) > 1 else "//Hunter.fbx"
PREVIEW = args[2] if len(args) > 2 else "//preview"

H = 1.65            # standing height, metres (the game rescales)
ARM, LEG = 1.22, 1.12  # limb thickness: slim, but solid enough to read at gameplay distance
CHIN = 1.395        # the head runs from the chin to the crown at H
P = "mixamorig:"

# ---------------------------------------------------------------- helpers

def clear():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for coll in (bpy.data.meshes, bpy.data.materials, bpy.data.images, bpy.data.armatures, bpy.data.cameras,
                 bpy.data.lights):
        for d in list(coll):
            coll.remove(d)


def catmull(points, per=4):
    """Densifies a list of key tuples (each a tuple of floats) with Catmull-Rom so lofts stay smooth."""
    pts = [np.array(p, dtype=float) for p in points]
    out = []
    for i in range(len(pts) - 1):
        p0 = pts[max(i - 1, 0)]; p1 = pts[i]; p2 = pts[i + 1]; p3 = pts[min(i + 2, len(pts) - 1)]
        for k in range(per):
            t = k / per
            t2, t3 = t * t, t * t * t
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3))
    out.append(pts[-1])
    return out


def loft(name, sections, axis_a, axis_b, sides=24, per=4):
    """A closed tube through elliptical sections (centre Vector, radius along axis_a, radius along axis_b)."""
    keys = [(c.x, c.y, c.z, ra, rb) for c, ra, rb in sections]
    dense = catmull(keys, per)
    bm = bmesh.new()
    rings = []
    a, b = Vector(axis_a), Vector(axis_b)
    for x, y, z, ra, rb in dense:
        c = Vector((x, y, z))
        ring = []
        for s in range(sides):
            t = 2 * math.pi * s / sides
            ring.append(bm.verts.new(c + a * (math.cos(t) * max(ra, 1e-4)) + b * (math.sin(t) * max(rb, 1e-4))))
        rings.append(ring)
    for r0, r1 in zip(rings, rings[1:]):
        for s in range(sides):
            bm.faces.new((r0[s], r0[(s + 1) % sides], r1[(s + 1) % sides], r1[s]))
    for ring, flip in ((rings[0], True), (rings[-1], False)):
        f = bm.faces.new(ring[::-1] if flip else ring)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def V(x, y, z):
    return Vector((x, y, z))


def material(name, color, texture=None):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*color, 1)
    bsdf.inputs["Roughness"].default_value = 0.8
    if texture is not None:
        tex = m.node_tree.nodes.new("ShaderNodeTexImage")
        tex.image = texture
        m.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
        m.node_tree.links.new(tex.outputs["Alpha"], bsdf.inputs["Alpha"])
        m.surface_render_method = "DITHERED"
    return m


def srgb(h):
    h = h.lstrip("#")
    c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c)

# ---------------------------------------------------------------- the body

# Head along Z from chin to crown: (height above chin, half-width, half-depth, forward offset of the centre).
# A big rounded cranium (with a real back to it) narrowing to a small pointed chin: the anime "V" jaw.
HEAD = [(0.0, 0.01, 0.01, 0.056), (0.012, 0.03, 0.026, 0.052), (0.03, 0.053, 0.047, 0.041), (0.055, 0.071, 0.07, 0.027),
        (0.085, 0.085, 0.092, 0.01), (0.115, 0.094, 0.106, -0.001), (0.15, 0.099, 0.115, -0.008), (0.185, 0.097, 0.113, -0.012),
        (0.215, 0.085, 0.097, -0.013), (0.238, 0.06, 0.066, -0.011), (0.25, 0.03, 0.032, -0.009), (0.256, 0.006, 0.006, -0.008)]

# Joints (character faces -Y, its left is +X). Everything below is measured off these.
J = {
    "Hips": V(0, 0.0, 0.90),
    "Spine": V(0, -0.005, 0.98),
    "Spine1": V(0, -0.01, 1.08),
    "Spine2": V(0, -0.01, 1.19),
    "Neck": V(0, 0.0, 1.34),
    "Head": V(0, 0.0, 1.43),
    "HeadTop_End": V(0, 0.0, H),
}
for side, sx in (("Left", 1), ("Right", -1)):
    J[side + "Shoulder"] = V(0.045 * sx, 0.0, 1.30)
    J[side + "Arm"] = V(0.165 * sx, 0.005, 1.295)
    J[side + "ForeArm"] = V(0.425 * sx, 0.01, 1.29)
    J[side + "Hand"] = V(0.655 * sx, 0.0, 1.285)
    J[side + "HandEnd"] = V(0.815 * sx, -0.005, 1.28)
    J[side + "UpLeg"] = V(0.088 * sx, 0.0, 0.84)
    J[side + "Leg"] = V(0.092 * sx, -0.005, 0.455)
    J[side + "Foot"] = V(0.094 * sx, 0.012, 0.085)
    J[side + "ToeBase"] = V(0.096 * sx, -0.085, 0.025)
    J[side + "Toe_End"] = V(0.097 * sx, -0.15, 0.02)


def build_body():
    parts = []
    # Torso along Z: (z, half-width, half-depth, forward offset). Slim, athletic, a narrow waist.
    torso = [(0.78, 0.09, 0.075, -0.004), (0.84, 0.136, 0.097, -0.013), (0.90, 0.142, 0.096, -0.01), (0.97, 0.121, 0.083, -0.002),
             (1.03, 0.111, 0.079, 0.004), (1.10, 0.121, 0.088, 0.011), (1.17, 0.133, 0.096, 0.015),
             (1.24, 0.137, 0.092, 0.01), (1.29, 0.128, 0.08, 0.004), (1.33, 0.092, 0.063, 0.004), (1.355, 0.052, 0.047, 0.006)]
    parts.append(loft("Torso", [(V(0, -f, z), w, d) for z, w, d, f in torso], (1, 0, 0), (0, 1, 0)))
    parts.append(loft("Neck", [(V(0, 0.01, z), r, r * 1.05) for z, r in ((1.30, 0.052), (1.36, 0.046), (1.42, 0.044), (1.47, 0.043))],
                      (1, 0, 0), (0, 1, 0)))
    # Head along Z from chin to crown: (height above chin, half-width, half-depth, forward offset of the centre).
    # A rounded cranium narrowing to a small pointed chin: the anime "V" jaw.
    head = HEAD
    parts.append(loft("Head", [(V(0, -f, CHIN + z), w, d) for z, w, d, f in head], (1, 0, 0), (0, 1, 0), sides=32))
    # Nose: barely there, a small soft wedge (anime noses are a hint of shadow).
    parts.append(loft("Nose", [(V(0, -0.088 + dy, CHIN + z), w, d) for z, w, d, dy in
                               ((0.058, 0.004, 0.004, 0.0), (0.064, 0.007, 0.008, -0.006), (0.072, 0.005, 0.006, -0.004), (0.086, 0.003, 0.003, 0.0))],
                      (1, 0, 0), (0, 1, 0), sides=12))
    # The skull alone (no ears), for laying the hair on.
    skull = loft("Skull", [(V(0, -f, CHIN + z), w, d) for z, w, d, f in head], (1, 0, 0), (0, 1, 0), sides=32)
    for side, sx in (("L", 1), ("R", -1)):
        # Ear: a small flattened lobe at eye height.
        parts.append(loft("Ear" + side, [(V(0.094 * sx, 0.014, CHIN + z), r, r * 0.45) for z, r in
                                          ((0.068, 0.004), (0.08, 0.015), (0.105, 0.019), (0.128, 0.016), (0.14, 0.004))], (0, 1, 0), (1, 0, 0), sides=12))
        # Arm along X in a T-pose: (x, half-depth y, half-height z, z).
        arm = [(0.09, 0.05, 0.055, 1.3), (0.165, 0.05, 0.055, 1.295), (0.23, 0.042, 0.044, 1.293), (0.32, 0.036, 0.037, 1.292),
               (0.41, 0.031, 0.031, 1.29), (0.47, 0.035, 0.033, 1.29), (0.56, 0.029, 0.026, 1.288), (0.65, 0.024, 0.018, 1.286),
               (0.665, 0.024, 0.017, 1.286)]
        parts.append(loft("Arm" + side, [(V(x * sx, 0.005, z), d * ARM, h * ARM) for x, d, h, z in arm], (0, 1, 0), (0, 0, 1), sides=16))
        # Leg along Z: (z, half-width, half-depth, x, back offset). Long legs, a calf bulging behind.
        leg = [(0.86, 0.066, 0.075, 0.078, 0.0), (0.76, 0.071, 0.074, 0.085, 0.0), (0.62, 0.062, 0.064, 0.091, -0.002),
               (0.49, 0.048, 0.05, 0.092, -0.004), (0.43, 0.047, 0.048, 0.092, -0.002), (0.34, 0.05, 0.056, 0.093, 0.01),
               (0.24, 0.042, 0.045, 0.094, 0.006), (0.14, 0.033, 0.036, 0.094, 0.004), (0.09, 0.031, 0.034, 0.094, 0.008)]
        parts.append(loft("Leg" + side, [(V(x * sx, b, z), w * LEG, d * LEG) for z, w, d, x, b in leg], (1, 0, 0), (0, 1, 0), sides=20))
        # Foot along -Y (heel to toe): (y, half-width, half-height, z of the centre).
        foot = [(0.055, 0.028, 0.032, 0.048), (0.035, 0.037, 0.046, 0.052), (-0.01, 0.041, 0.043, 0.047), (-0.06, 0.045, 0.034, 0.036),
                (-0.11, 0.043, 0.026, 0.028), (-0.145, 0.034, 0.02, 0.024), (-0.162, 0.016, 0.012, 0.021)]
        parts.append(loft("Foot" + side, [(V(0.095 * sx, y, z), w, h) for y, w, h, z in foot], (1, 0, 0), (0, 0, 1), sides=16))

    bpy.ops.object.select_all(action="DESELECT")
    for o in parts:
        o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    body = bpy.context.view_layer.objects.active
    body.name = "Body"
    body.data.name = "Body"
    rm = body.modifiers.new("Remesh", "REMESH")
    rm.mode = "VOXEL"
    rm.voxel_size = 0.0075
    rm.adaptivity = 0.0
    sm = body.modifiers.new("Smooth", "CORRECTIVE_SMOOTH")
    sm.iterations = 6
    sm.smooth_type = "LENGTH_WEIGHTED"
    sm.use_only_smooth = True
    bpy.ops.object.modifier_apply(modifier="Remesh")
    bpy.ops.object.modifier_apply(modifier="Smooth")
    dm = body.modifiers.new("Decimate", "DECIMATE")
    dm.ratio = 0.35
    bpy.ops.object.modifier_apply(modifier="Decimate")
    return body, skull


def dress(body, mats):
    """Clothes as material zones on the one skin, cut on clean planes so every hem is a straight edge."""
    bm = bmesh.new()
    bm.from_mesh(body.data)
    cuts = [((0, 0, 0.30), (0, 0, 1)), ((0, 0, 0.955), (0, 0, 1)), ((0, 0, 1.352), (0, 0, 1)),
            ((0.30, 0, 0), (1, 0, 0)), ((-0.30, 0, 0), (1, 0, 0)), ((0, 0, 0.06), (0, 0, 1)),
            ((0.075, 0, 0), (1, 0, 0)), ((-0.075, 0, 0), (1, 0, 0))]
    for co, no in cuts:
        geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
        bmesh.ops.bisect_plane(bm, geom=geom, plane_co=co, plane_no=no)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    slots = {name: i for i, name in enumerate(mats)}
    for f in bm.faces:
        c = f.calc_center_median()
        ax = abs(c.x)
        if c.z < 0.30:
            f.material_index = slots["Shoes"]
        elif c.z < 0.955 and ax < 0.25:
            f.material_index = slots["Bottom"]
        elif ax < 0.30 and c.z > 0.9 and (c.z < 1.352 or (ax > 0.075 and c.z < 1.45)):  # shoulder tops too
            f.material_index = slots["Top"]
        else:
            f.material_index = slots["Skin"]
    # Cloth stands a few millimetres off the skin; hems keep a small lip where it meets bare skin.
    push = {slots["Top"]: 0.005, slots["Bottom"]: 0.004, slots["Shoes"]: 0.007}
    bm.normal_update()
    moves = {}
    for v in bm.verts:
        idx = {f.material_index for f in v.link_faces}
        if len(idx) == 1:
            d = push.get(next(iter(idx)), 0.0)
            if d:
                moves[v] = v.normal * d
    for v, d in moves.items():
        v.co += d
    bm.to_mesh(body.data)
    bm.free()
    for name in mats:
        body.data.materials.append(mats[name])
    for p in body.data.polygons:
        p.use_smooth = True

# ---------------------------------------------------------------- hands and clothing details

def build_hands():
    """Real hands (not remeshed, so the fingers stay apart): a palm, four slightly curled fingers and a thumb."""
    objs = []
    for sx in (1, -1):
        palm = [(0.646, 0.026, 0.017), (0.668, 0.036, 0.019), (0.698, 0.041, 0.019), (0.724, 0.042, 0.016), (0.736, 0.037, 0.012)]
        objs.append(loft("Palm", [(V(x * sx, 0.0, 1.283), w, t) for x, w, t in palm], (0, 1, 0), (0, 0, 1), sides=14, per=3))
        for y, length, r in ((-0.028, 0.062, 0.0088), (-0.0095, 0.068, 0.0092), (0.0095, 0.064, 0.0088), (0.027, 0.05, 0.0076)):
            pts, pos, angle = [], Vector((0.722, y, 1.284)), 0.0
            for k, (seg, bend) in enumerate(((0.42, 8), (0.33, 14), (0.25, 16))):
                pts.append(pos.copy())
                angle += math.radians(bend)
                pos = pos + Vector((math.cos(angle), 0, -math.sin(angle))) * length * seg
            pts.append(pos)
            radii = (r, r * 0.95, r * 0.86, r * 0.72)
            secs = [(V(c.x * sx, c.y, c.z), rr, rr * 0.85) for c, rr in zip(pts, radii)]
            tip = pts[-1] + Vector((math.cos(angle), 0, -math.sin(angle))) * r * 0.6
            secs.append((V(tip.x * sx, tip.y, tip.z), r * 0.3, r * 0.25))
            objs.append(loft("Finger", secs, (0, 1, 0), (0, 0, 1), sides=10, per=3))
        thumb = [(0.662, -0.018, 1.28, 0.0135), (0.68, -0.036, 1.277, 0.0125), (0.697, -0.049, 1.273, 0.011),
                 (0.712, -0.056, 1.27, 0.0098), (0.722, -0.059, 1.269, 0.0085), (0.727, -0.06, 1.269, 0.005)]
        objs.append(loft("Thumb", [(V(x * sx, y, z), r, r * 0.85) for x, y, z, r in thumb], (0, 0, 1), (1, 0, 0), sides=10, per=3))
    return objs


def band(tree, centre, axis, height, offset, thick, sides=48):
    """A closed band hugging the body around an axis: rays cast outward from inside find the surface all round."""
    a = Vector(axis).normalized()
    e1 = a.cross(Vector((0, 0, 1)) if abs(a.z) < 0.9 else Vector((1, 0, 0))).normalized()
    e2 = a.cross(e1).normalized()
    bm = bmesh.new()
    rings = []
    for h in (-height / 2, height / 2):
        o = centre + a * h
        outer, inner = [], []
        for k in range(sides):
            t = 2 * math.pi * k / sides
            d = e1 * math.cos(t) + e2 * math.sin(t)
            hit, _, _, dist = tree.ray_cast(o, d, 0.2)
            r = dist if hit is not None else None
            outer.append(r)
        known = [r for r in outer if r is not None]
        fallback = sorted(known)[len(known) // 2] if known else 0.03
        radii, outer = [r if r is not None else fallback for r in outer], []
        for k in range(sides):
            t = 2 * math.pi * k / sides
            d = e1 * math.cos(t) + e2 * math.sin(t)
            r = radii[k]
            outer.append(bm.verts.new(o + d * (r + offset + thick)))
            inner.append(bm.verts.new(o + d * max(r - 0.004, 0.001)))
        rings.append((outer, inner))
    (o0, i0), (o1, i1) = rings
    n = sides
    for k in range(n):
        k2 = (k + 1) % n
        bm.faces.new((o0[k], o0[k2], o1[k2], o1[k]))
        bm.faces.new((i0[k2], i0[k], i1[k], i1[k2]))
        bm.faces.new((o0[k2], o0[k], i0[k], i0[k2]))
        bm.faces.new((o1[k], o1[k2], i1[k2], i1[k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new("Band")
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new("Band", me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def box(centre, size, name="Box"):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2])) + centre
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    bev = ob.modifiers.new("Bevel", "BEVEL")
    bev.width = min(size) * 0.25
    bev.segments = 2
    return ob


def add_details(body, mats):
    """Hands, then the clothes' edges as real geometry: collar, sleeve cuffs, a belt with a buckle, wristbands,
    boot rims and soles. Everything joins the body mesh, so one heat-weighted skin carries it all."""
    deps = bpy.context.evaluated_depsgraph_get()
    tree = BVHTree.FromObject(body, deps)
    order = list(mats)
    pieces = []

    def put(ob, slot):
        ob.data.materials.clear()
        for m in mats.values():
            ob.data.materials.append(m)
        for p in ob.data.polygons:
            p.material_index = order.index(slot)
        pieces.append(ob)

    for ob in build_hands():
        put(ob, "Skin")
    hands, pieces = pieces, []
    put(band(tree, Vector((0, 0.008, 1.352)), (0, 0, 1), 0.014, 0.002, 0.006), "Top")           # collar
    put(band(tree, Vector((0, 0.0, 0.94)), (0, 0, 1), 0.03, 0.003, 0.006), "Accent")            # belt
    hit, normal, _, _ = tree.ray_cast(Vector((0.0, -0.4, 0.94)), Vector((0, 1, 0)), 1.0)
    if hit is not None:
        put(box(hit + Vector((0, -0.011, 0)), (0.036, 0.008, 0.026), "Buckle"), "Metal")
    for sx in (1, -1):
        put(band(tree, Vector((0.30 * sx, 0.005, 1.292)), (1, 0, 0), 0.016, 0.001, 0.006), "Top")     # sleeve cuff
        put(band(tree, Vector((0.615 * sx, 0.004, 1.287)), (1, 0, 0), 0.03, 0.002, 0.007), "Accent")  # wristband
        put(band(tree, Vector((0.094 * sx, 0.004, 0.30)), (0, 0, 1), 0.032, 0.002, 0.008), "Shoes")   # boot rim
        sole = [(0.06, 0.03), (0.035, 0.04), (-0.01, 0.045), (-0.06, 0.049), (-0.11, 0.047), (-0.145, 0.038), (-0.166, 0.018)]
        put(loft("Sole", [(V(0.095 * sx, y, 0.009), w, 0.009) for y, w in sole], (1, 0, 0), (0, 0, 1), sides=16, per=3), "Sole")

    for ob in pieces:
        bpy.context.view_layer.objects.active = ob
        for mod in list(ob.modifiers):
            bpy.ops.object.modifier_apply(modifier=mod.name)
    join_into(body, hands)
    # The trims are loose rings, which heat weighting can't reach: they are skinned after the body (see skin_trims).
    return pieces


def join_into(body, pieces):
    bpy.ops.object.select_all(action="DESELECT")
    for ob in pieces:
        ob.select_set(True)
    body.select_set(True)
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.join()
    for p in body.data.polygons:
        p.use_smooth = True


def skin_trims(body, trims):
    """Each trim vertex takes the blended weights of the nearest skin vertices, so it moves with the cloth under it."""
    kd = KDTree(len(body.data.vertices))
    for v in body.data.vertices:
        kd.insert(v.co, v.index)
    kd.balance()
    names = {g.index: g.name for g in body.vertex_groups}
    for ob in trims:
        groups = {}
        for v in ob.data.vertices:
            acc, total = {}, 0.0
            for co, i, d in kd.find_n(v.co, 6):
                w = 1.0 / max(d, 1e-4)
                total += w
                for g in body.data.vertices[i].groups:
                    acc[g.group] = acc.get(g.group, 0.0) + g.weight * w
            for gi, val in acc.items():
                name = names[gi]
                g = groups.get(name) or ob.vertex_groups.new(name=name)
                groups[name] = g
                g.add([v.index], val / total, "REPLACE")
    join_into(body, trims)

# ---------------------------------------------------------------- the face

def paint_face(size=1024):
    """Anime eyes, brows, nose tick and mouth on a transparent canvas covering x in [-0.08, 0.08], z in the face."""
    img = np.zeros((size, size, 4), dtype=np.float32)
    ys, xs = np.mgrid[0:size, 0:size]
    u = (xs + 0.5) / size * 0.16 - 0.08          # metres across the face (+ = character's left)
    v = (ys + 0.5) / size * 0.16 + CHIN - 0.005  # metres up

    def over(mask, color, alpha=1.0):
        a = np.clip(mask, 0, 1)[..., None] * alpha
        img[..., :3] = img[..., :3] * (1 - a) + np.array(color, dtype=np.float32) * a
        img[..., 3:] = img[..., 3:] * (1 - a) + a

    def ellipse(cx, cz, rx, rz, soft=0.0012, rot=0.0):
        dx, dz = u - cx, v - cz
        c, s = math.cos(rot), math.sin(rot)
        x, z = dx * c + dz * s, -dx * s + dz * c
        d = np.sqrt((x / rx) ** 2 + (z / rz) ** 2)
        return np.clip((1 - d) * min(rx, rz) / soft + 0.5, 0, 1)

    def arc(cx, cz, rx, rz, t0, t1, width, taper=True):
        """A thick stroke along an elliptical arc (angles in radians, 0 = right), tapering at both ends."""
        out = np.zeros_like(u)
        n = 64
        for i in range(n):
            t = t0 + (t1 - t0) * i / (n - 1)
            px, pz = cx + rx * math.cos(t), cz + rz * math.sin(t)
            w = width * (math.sin(math.pi * i / (n - 1)) ** 0.6 if taper else 1.0) + 1e-4
            d = np.sqrt((u - px) ** 2 + (v - pz) ** 2)
            out = np.maximum(out, np.clip((w - d) / 0.0008 + 0.5, 0, 1))
        return out

    skin_shadow = (0.83, 0.55, 0.45)
    line = (0.13, 0.08, 0.08)
    eye_z = CHIN + 0.098
    for sx in (1, -1):
        ex = 0.038 * sx
        # White of the eye, then a tall iris with a darker top band and a pupil, then two highlights.
        over(ellipse(ex, eye_z, 0.017, 0.019), (0.97, 0.96, 0.95))
        iris = ellipse(ex - 0.002 * sx, eye_z - 0.001, 0.0115, 0.0165)
        over(iris, (0.52, 0.32, 0.16))
        over(iris * ellipse(ex - 0.002 * sx, eye_z + 0.008, 0.013, 0.01, soft=0.004), (0.27, 0.15, 0.08))
        over(iris * ellipse(ex - 0.002 * sx, eye_z - 0.007, 0.009, 0.007, soft=0.004), (0.8, 0.55, 0.3), 0.7)
        over(ellipse(ex - 0.002 * sx, eye_z, 0.005, 0.008), (0.1, 0.05, 0.04))
        over(ellipse(ex + 0.003 * sx, eye_z + 0.007, 0.0035, 0.0045), (1, 1, 1))
        over(ellipse(ex - 0.006 * sx, eye_z - 0.007, 0.0018, 0.0018), (1, 1, 1))
        # Upper lash: a heavy line over the eye, flicking out at the corner; a light lower lash.
        over(arc(ex, eye_z - 0.004, 0.0195, 0.024, math.radians(25), math.radians(165), 0.0026), line)
        over(arc(ex, eye_z + 0.006, 0.014, 0.022, math.radians(240), math.radians(300), 0.0008), line, 0.7)
        # Brow: a thin, slightly raised stroke.
        over(arc(ex - 0.002 * sx, eye_z + 0.012, 0.02, 0.014, math.radians(55), math.radians(125), 0.0017), (0.2, 0.14, 0.11))
    # Nose: a small shadow tick; mouth: a short line with a faint lower lip shadow.
    over(arc(0.003, CHIN + 0.067, 0.004, 0.006, math.radians(200), math.radians(290), 0.0011), skin_shadow, 0.8)
    # Mouth: one clear, gently smiling stroke halfway between the nose and the chin.
    over(arc(0.0, CHIN + 0.047, 0.012, 0.009, math.radians(228), math.radians(312), 0.0015), (0.36, 0.14, 0.13))
    image = bpy.data.images.new("HunterFace", size, size, alpha=True)
    image.pixels.foreach_set(img.ravel())
    # Saved beside the FBX (Textures/HunterFace.png): Unity finds it by name when it imports the model.
    path = os.path.join(os.path.dirname(OUT_FBX), "Textures", "HunterFace.png")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    image.filepath_raw = path
    image.file_format = "PNG"
    image.save()
    return image


def build_face(body, mat):
    """A grid laid onto the front of the head by ray casts, so the painted face hugs the surface."""
    deps = bpy.context.evaluated_depsgraph_get()
    tree = BVHTree.FromObject(body, deps)
    n = 48
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    grid = {}
    for i in range(n + 1):
        for j in range(n + 1):
            x = -0.08 + 0.16 * i / n
            z = CHIN - 0.005 + 0.16 * j / n
            hit, normal, _, _ = tree.ray_cast(Vector((x, -0.4, z)), Vector((0, 1, 0)), 1.0)
            if hit is None or normal.y > -0.25 or hit.y > 0.0:
                continue
            grid[i, j] = bm.verts.new(hit + normal * 0.0012)
    for i in range(n):
        for j in range(n):
            q = [grid.get(k) for k in ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))]
            if all(q):
                f = bm.faces.new(q)
                for loop, (a, b) in zip(f.loops, ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))):
                    loop[uv_layer].uv = (a / n, b / n)
    me = bpy.data.meshes.new("Face")
    bm.to_mesh(me)
    bm.free()
    face = bpy.data.objects.new("Face", me)
    bpy.context.scene.collection.objects.link(face)
    me.materials.append(mat)
    for p in me.polygons:
        p.use_smooth = True
    return face

# ---------------------------------------------------------------- the hair

def build_hair(skull, mat, style="shonen"):
    """Broad clumps that flow over the scalp from a crown whorl, lifting off at their tips, over a cap.

    Each clump marches across the head: its direction is the flow away from the crown, kept on the head's surface by a
    ray cast at every step, with a gap that grows along its length (so tips lift into points). Front clumps fall over
    the forehead as a fringe; back ones fall to the nape.
    """
    rng = np.random.default_rng(11)
    deps = bpy.context.evaluated_depsgraph_get()
    tree = BVHTree.FromObject(skull, deps)
    centre = Vector((0, 0.0, CHIN + 0.135))
    crown = (Vector((0, 0.05, CHIN + 0.27)) - centre).normalized()
    bm = bmesh.new()

    def on_head(direction, lift):
        direction = direction.normalized()
        hit, normal, _, _ = tree.ray_cast(centre + direction * 0.45, -direction, 0.6)
        if hit is None:
            return centre + direction * (0.11 + lift), direction
        return hit + direction * lift, normal

    def clump(start, length, width, thick, lift, flow_bias=Vector((0, 0, 0)), sides=8, segs=9, lowest=-0.3):
        d = start.normalized()
        pts = []
        for s in range(segs + 1):
            t = s / segs
            pos, normal = on_head(d, 0.006 + lift * t ** 1.6)
            if len(pts) >= 2:
                a, b = pts[-1][0] - pts[-2][0], pos - pts[-1][0]
                if b.length < 1e-4 or a.normalized().dot(b.normalized()) < 0.6:
                    break  # the path folds back on itself: end the clump rather than crumple it
            pts.append((pos, normal))
            # Flow: away from the crown, along the surface, nudged by the style's bias.
            away = (d - crown * d.dot(crown))
            if away.length < 1e-4:
                away = Vector((0, -1, 0))
            flow = (away.normalized() + flow_bias).normalized()
            flow = (flow - d * flow.dot(d)).normalized()
            d = (d + flow * (length / segs) / 0.11).normalized()
            if s >= 3 and (d.z < lowest or (pos - centre).length < 0.075):
                break  # never down into the neck or in under the jaw: the clump ends there
        rings = []
        segs = len(pts) - 1
        for s, (pos, normal) in enumerate(pts):
            t = s / segs
            ahead = pts[min(s + 1, segs)][0] - pts[max(s - 1, 0)][0]
            ahead.normalize()
            side = normal.cross(ahead).normalized()
            up = ahead.cross(side).normalized()
            w = width * (1 - t) ** 0.75 + 0.0012
            h = thick * (1 - t) ** 0.6 + 0.0008
            ring = []
            for k in range(sides):
                a = 2 * math.pi * k / sides
                ring.append(bm.verts.new(pos + side * (math.cos(a) * w) + up * (math.sin(a) * h)))
            rings.append(ring)
        for r0, r1 in zip(rings, rings[1:]):
            for k in range(sides):
                bm.faces.new((r0[k], r0[(k + 1) % sides], r1[(k + 1) % sides], r1[k]))
        bm.faces.new(rings[0][::-1])
        tip = bm.verts.new(pts[-1][0] + (pts[-1][0] - pts[-2][0]) * 0.6)
        for k in range(sides):
            bm.faces.new((rings[-1][k], rings[-1][(k + 1) % sides], tip))

    def sph(azimuth, elevation):
        """Direction from the head's centre: azimuth 0 = the face (-Y), 90 = the character's left (+X)."""
        a, e = math.radians(azimuth), math.radians(elevation)
        return Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e)))

    # Cap: the scalp under the clumps, down to a hairline that sits high on the forehead and low at the nape.
    cap = loft("HairCap", [(V(0, -f, CHIN + z + 0.004 * (z > 0.2)), w + 0.007, d + 0.007) for z, w, d, f in HEAD if z >= 0.035],
               (1, 0, 0), (0, 1, 0), sides=32)
    cbm = bmesh.new()
    cbm.from_mesh(cap.data)
    # One clean cut for the hairline: high on the forehead, lower over the ears; the back runs down to the nape.
    co, no = Vector((0, 0.035, CHIN + 0.12)), Vector((0, -0.25, -1)).normalized()
    geom = cbm.verts[:] + cbm.edges[:] + cbm.faces[:]
    bmesh.ops.bisect_plane(cbm, geom=geom, plane_co=co, plane_no=no)
    doomed = [f for f in cbm.faces if (f.calc_center_median() - co).dot(no) > 0 and f.calc_center_median().y < 0.04]
    bmesh.ops.delete(cbm, geom=doomed, context="FACES")
    cbm.to_mesh(cap.data)
    cbm.free()

    # Rings of clumps around the crown. Front ones become the fringe, side ones fall past the ears, back ones to the nape.
    for elev, count, length, width in ((64, 7, 0.12, 0.036), (40, 11, 0.12, 0.034), (16, 13, 0.12, 0.032)):
        for k in range(count):
            az = 360 * k / count + rng.uniform(-8, 8) + (15 if elev == 38 else 0)
            front = math.cos(math.radians(az)) > 0.55
            if front and elev < 30:
                continue  # the forehead and face stay clear; the fringe comes from higher up
            L = length * (0.95 if front else 1.0) * rng.uniform(0.85, 1.15)
            lift = rng.uniform(0.02, 0.045) if not front else rng.uniform(0.008, 0.016)
            side = abs(math.sin(math.radians(az))) > 0.6 and math.cos(math.radians(az)) > -0.3
            bias = Vector((0, 0, -0.8)) if front else Vector((0, 0.9, -0.1)) if side else Vector((0, 0, 0))
            clump(sph(az, elev), L, width * rng.uniform(0.85, 1.15), 0.011, lift, bias)
    # The nape: clumps from the back of the head falling down over the cap's lower edge.
    for az in (140, 165, 190, 215, 245, 120):
        clump(sph(az + rng.uniform(-6, 6), 8), rng.uniform(0.08, 0.1), 0.036, 0.011, 0.012, Vector((0, 0.2, -0.6)), lowest=-0.75)
    # Side locks: from the temples straight down in front of the ears.
    for sx in (1, -1):
        for az, L in ((62, 0.1), (78, 0.085)):
            clump(sph(az * sx, 34), L, 0.03, 0.011, 0.012, Vector((0, -0.15, -1.2)))
    # A few crown spikes standing up and back for a messy top.
    for az in (160, 215):
        clump(sph(az, 80), 0.07, 0.03, 0.012, 0.035, Vector((0, 0.3, 0.6)))
    me = bpy.data.meshes.new("HairClumps")
    bm.to_mesh(me)
    bm.free()
    clumps = bpy.data.objects.new("HairClumps", me)
    bpy.context.scene.collection.objects.link(clumps)
    bpy.ops.object.select_all(action="DESELECT")
    cap.select_set(True)
    clumps.select_set(True)
    bpy.context.view_layer.objects.active = cap
    bpy.ops.object.join()
    hair = bpy.context.view_layer.objects.active
    hair.name = "Hair"
    hair.data.name = "Hair"
    hair.data.materials.append(mat)
    for p in hair.data.polygons:
        p.use_smooth = True
    return hair

# ---------------------------------------------------------------- the skeleton

CHAIN = [("Hips", None), ("Spine", "Hips"), ("Spine1", "Spine"), ("Spine2", "Spine1"), ("Neck", "Spine2"),
         ("Head", "Neck"), ("HeadTop_End", "Head")]
for s in ("Left", "Right"):
    CHAIN += [(s + "Shoulder", "Spine2"), (s + "Arm", s + "Shoulder"), (s + "ForeArm", s + "Arm"), (s + "Hand", s + "ForeArm"),
              (s + "HandEnd", s + "Hand"),
              (s + "UpLeg", "Hips"), (s + "Leg", s + "UpLeg"), (s + "Foot", s + "Leg"), (s + "ToeBase", s + "Foot"),
              (s + "Toe_End", s + "ToeBase")]
TAIL_OF = {"Hips": "Spine", "Spine": "Spine1", "Spine1": "Spine2", "Spine2": "Neck", "Neck": "Head", "Head": "HeadTop_End"}
for s in ("Left", "Right"):
    TAIL_OF.update({s + "Shoulder": s + "Arm", s + "Arm": s + "ForeArm", s + "ForeArm": s + "Hand", s + "Hand": s + "HandEnd",
                    s + "UpLeg": s + "Leg", s + "Leg": s + "Foot", s + "Foot": s + "ToeBase", s + "ToeBase": s + "Toe_End"})
LEAVES = {"HeadTop_End", "LeftHandEnd", "RightHandEnd", "LeftToe_End", "RightToe_End"}


def build_armature():
    data = bpy.data.armatures.new("Armature")
    arm = bpy.data.objects.new("Armature", data)
    bpy.context.scene.collection.objects.link(arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    bones = {}
    for name, parent in CHAIN:
        b = data.edit_bones.new(P + name)
        b.head = J[name]
        if name in TAIL_OF:
            b.tail = J[TAIL_OF[name]]
        else:
            pdir = (J[name] - J[parent]).normalized()
            b.tail = J[name] + pdir * 0.04
        if parent:
            b.parent = bones[parent]
            b.use_connect = False
        b.use_deform = name not in LEAVES
        bones[name] = b
    bpy.ops.object.mode_set(mode="OBJECT")
    return arm


def bind(arm, body, rigid):
    bpy.ops.object.select_all(action="DESELECT")
    body.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    missing = [v.index for v in body.data.vertices if not v.groups]
    if missing:
        # Heat weighting misses a few vertices on any real mesh: give them their nearest bone.
        deform = [(b.name, b.head_local, b.tail_local) for b in arm.data.bones if b.use_deform]
        groups = {g.name: g for g in body.vertex_groups}
        for i in missing:
            p = body.data.vertices[i].co
            best = min(deform, key=lambda t: _seg(p, t[1], t[2]))
            g = groups.get(best[0]) or body.vertex_groups.new(name=best[0])
            groups[best[0]] = g
            g.add([i], 1.0, "REPLACE")
    for ob in rigid:
        ob.parent = arm
        g = ob.vertex_groups.new(name=P + "Head")
        g.add([v.index for v in ob.data.vertices], 1.0, "REPLACE")
        mod = ob.modifiers.new("Armature", "ARMATURE")
        mod.object = arm
    return len(missing)


def _seg(p, a, b):
    ab = b - a
    t = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.dot(ab), 1e-9)))
    return (a + ab * t - p).length

def face_normals(obs):
    """Anime faces are lit as one smooth surface: on the front of the head the normals bend toward 'forward', so
    cel shading moves across the whole face at once instead of cutting a hard terminator down the nose and cheek."""
    fwd = Vector((0, -1, 0.25)).normalized()

    def smooth(a, b, x):
        t = max(0.0, min(1.0, (x - a) / (b - a)))
        return t * t * (3 - 2 * t)

    for ob in obs:
        me = ob.data
        current = [Vector(n.vector) for n in me.corner_normals]
        out = []
        for li, loop in enumerate(me.loops):
            co = me.vertices[loop.vertex_index].co
            n = current[li]
            region = smooth(CHIN + 0.0, CHIN + 0.025, co.z) * (1 - smooth(CHIN + 0.17, CHIN + 0.2, co.z)) \
                     * (1 - smooth(0.0, 0.03, co.y)) * (1 - smooth(0.09, 0.11, abs(co.x)))
            m = region * smooth(-0.25, 0.2, -n.y)
            if m <= 0:
                out.append(n)
                continue
            target = Vector((0.0, fwd.y, n.z * 0.05 + fwd.z)).normalized()
            out.append(n.lerp(target, m * 0.97).normalized())
        me.normals_split_custom_set(out)

# ---------------------------------------------------------------- previews

def setup_render():
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE"
    sc.render.resolution_x, sc.render.resolution_y = 900, 1100
    sc.render.film_transparent = False
    world = bpy.data.worlds.new("W") if not sc.world else sc.world
    sc.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.55, 0.62, 0.7, 1)
    world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.9
    sun = bpy.data.lights.new("Sun", "SUN")
    sun.energy = 3.0
    so = bpy.data.objects.new("Sun", sun)
    sc.collection.objects.link(so)
    so.rotation_euler = (math.radians(50), 0, math.radians(-30))
    cam = bpy.data.cameras.new("Cam")
    cam.lens = 70
    co = bpy.data.objects.new("Cam", cam)
    sc.collection.objects.link(co)
    sc.camera = co
    return co


def shoot(cam, name, yaw, target, dist, height=None):
    a = math.radians(yaw)
    pos = target + Vector((math.sin(a) * dist, -math.cos(a) * dist, 0 if height is None else height))
    cam.location = pos
    cam.rotation_euler = (target - pos).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.render.filepath = os.path.join(PREVIEW, name + ".png")
    bpy.ops.render.render(write_still=True)


def pose(arm, rotations):
    for pb in arm.pose.bones:
        pb.rotation_mode = "XYZ"
        pb.rotation_euler = (0, 0, 0)
    for bone, (x, y, z) in rotations.items():
        pb = arm.pose.bones[P + bone]
        pb.rotation_euler = (math.radians(x), math.radians(y), math.radians(z))
    bpy.context.view_layer.update()

# ---------------------------------------------------------------- main

def main():
    clear()
    mats = {
        "Skin": material("Skin", srgb("#f3cdb0")),
        "Top": material("Top", srgb("#2f6f5e")),
        "Bottom": material("Bottom", srgb("#33384a")),
        "Shoes": material("Shoes", srgb("#7a4a2c")),
        "Accent": material("Accent", srgb("#2c2a2e")),
        "Sole": material("Sole", srgb("#221c19")),
        "Metal": material("Metal", srgb("#cdb57a")),
    }
    hair_mat = material("Hair", srgb("#2a2421"))
    face_mat = material("Face", (1, 1, 1), paint_face())
    body, skull = build_body()
    dress(body, mats)
    face = build_face(body, face_mat)
    trims = add_details(body, mats)
    hair = build_hair(skull, hair_mat)
    bpy.data.objects.remove(skull, do_unlink=True)
    arm = build_armature()
    missing = bind(arm, body, [face, hair])
    skin_trims(body, trims)
    face_normals([body, face])
    tris = sum(len(p.vertices) - 2 for o in (body, face, hair) for p in o.data.polygons)
    print(f"HUNTER tris {tris} (body {len(body.data.polygons)} faces) unweighted-fixed {missing}")

    os.makedirs(PREVIEW, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    cam = setup_render()
    mid = Vector((0, 0, H * 0.52))
    shoot(cam, "hunter_front", 0, mid, 5.2)
    shoot(cam, "hunter_side", 90, mid, 5.2)
    shoot(cam, "hunter_34", 35, mid, 5.2)
    shoot(cam, "hunter_face", 15, Vector((0, 0, CHIN + 0.12)), 1.3)
    shoot(cam, "hunter_headside", 75, Vector((0, 0, CHIN + 0.12)), 1.3)
    shoot(cam, "hunter_hand", 20, Vector((0.7, 0, 1.28)), 0.45, 0.2)
    shoot(cam, "hunter_back", 180, Vector((0, 0, CHIN + 0.1)), 1.4)
    # Stress pose: arms down at the sides, elbows and knees bent, head turned.
    pose(arm, {"LeftArm": (0, 0, -70), "RightArm": (0, 0, 70), "LeftForeArm": (0, -60, 0), "RightForeArm": (0, 60, 0),
               "LeftUpLeg": (-50, 0, 0), "LeftLeg": (70, 0, 0), "RightUpLeg": (20, 0, 0), "Spine1": (10, 0, 0), "Head": (0, 25, 0)})
    shoot(cam, "hunter_pose", 30, mid, 5.2)
    pose(arm, {})

    bpy.ops.object.select_all(action="DESELECT")
    for o in (arm, body, face, hair):
        o.select_set(True)
    os.makedirs(os.path.dirname(OUT_FBX), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=OUT_FBX, use_selection=True, object_types={"ARMATURE", "MESH"},
        use_mesh_modifiers=True, mesh_smooth_type="FACE", use_armature_deform_only=False, add_leaf_bones=False,
        primary_bone_axis="Y", secondary_bone_axis="X", apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z", axis_up="Y", path_mode="STRIP", embed_textures=False, bake_anim=False)
    print("EXPORTED", OUT_FBX)


main()
