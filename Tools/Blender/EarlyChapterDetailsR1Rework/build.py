"""Early-R1 rework (2026-12-07): three small props rebuilt from scratch after the R1 acceptance review.

  C3_CitrusDish     chapter 3 comic (Level_C3_T1_FirstCrease / Room_P north window sill): a long cream dish (33 x 13 cm)
                    with a navy rim and three 9.5 cm mandarins in a row, dark calyx dots, two leaves on the middle one.
                    Flat slot colours (the comic toon shader colours by slot), smooth normals, no texture, no UV2.
  C4_ArmySatchel    chapter 4 school (Level_C4_School / Room_304): a 1990s army-green canvas satchel (军挎包,
                    30 x 24 x 9.5 cm) standing on a pupil's stool: one big flap, one centre tab into a steel buckle, a
                    faded embroidered star, side rings, a slack shoulder strap that lies on the seat, wraps the seat's
                    front edge and hangs in a twisted loop. Origin = top centre of the stool seat.
  C4_BroomAndPan    chapter 4 school (Level_C4_School / Room_503): a sorghum broom (1.25 m, flat 0.30 m fan, three
                    nylon binding rows + neck wrap) and a long-handled painted-steel dustpan (0.90 m, 28 x 23 cm pan,
                    10 cm back wall, tapering side walls). Both lean 10 degrees into the wall, handle tops touching it,
                    feet 15-25 cm out. Origin = floor at the wall line, wall plane = +Y (y = 0), room toward -Y.

Chapter 4 parts get one unique UV0 atlas and one baked colour map each (procedural albedo x ray-traced AO, Cycles), so
wear and contact darkening live in the colour map (ArtParts reads colour + one constant smoothness per slot, no
roughness maps, no UV2). Run:
  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 -P build.py [-- --only C4_ArmySatchel]
Writes <name>.blend, export/SM_EarlyR1R_<name>.fbx, Textures/T_EarlyR1R_<name>_Color.png, Budget.json, Materials.json.
"""
import json
import math
import sys
from math import cos, pi, sin, tau
from pathlib import Path

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = Path(__file__).resolve().parent
EXPORT = HERE / "export"
TEX = HERE / "Textures"
PREFIX = "EarlyR1R"
V = Vector

# ------------------------------------------------------------------------------------------------ palette / finishes
# Comic slots: the ArtParts entry sets the slot colours (chapter 3 palette, cpalette.py); these are the authored ones.
COMIC = {
    "ComicCream": "#F3E6C4",   # plate body (north wall cream)
    "ComicNavy": "#27406F",    # plate rim band (navy frames)
    "ComicFruit": "#D9733F",   # mandarin = cpalette "pot" / "mesa" (the most orange swatch; not the box's #D99A4E)
    "ComicLeaf": "#6FAE4E",    # leaves
    "ComicLeafShade": "#588B49",  # calyx
    "ComicInk": "#1D1B20",     # stem dot (style ink)
}
# School slots: smoothness is one constant per slot (Unity reads no roughness map); metallic per slot.
SCHOOL = {
    "Canvas": (0.10, 0.0),     # army-green duck canvas
    "Webbing": (0.14, 0.0),    # cotton webbing strap, centre tab
    "Star": (0.12, 0.0),       # embroidered star
    "Steel": (0.42, 0.55),     # buckle, rings (tarnished)
    "Wood": (0.30, 0.0),       # varnished handles (worn)
    "Fibre": (0.08, 0.0),      # sorghum straw
    "Cord": (0.18, 0.0),       # nylon binding
    "Paint": (0.38, 0.0),      # painted sheet steel pan
}


def hex_lin(h):
    h = h.lstrip("#")
    c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple(x / 12.92 if x < 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c)


def material(key):
    name = f"M_{PREFIX}_{key}"
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m["finish"] = key
    if key in COMIC:
        m.diffuse_color = hex_lin(COMIC[key]) + (1,)
    m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    if key in COMIC:
        bsdf.inputs["Base Color"].default_value = m.diffuse_color
        bsdf.inputs["Roughness"].default_value = 0.9
    return m


# ------------------------------------------------------------------------------------------------ mesh helpers
def mesh_obj(name, verts, faces, key, smooth=False):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in verts], [], faces)
    me.validate()
    me.update()
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    me.materials.append(material(key))
    for p in me.polygons:
        p.use_smooth = smooth
    return ob


def recalc(ob):
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(ob.data)
    bm.free()
    return ob


def lathe(name, profile, key, seg=32, at=(0, 0, 0), smooth=True, cap0=True, cap1=True, sx=1.0, sy=1.0):
    """Surface of revolution about +Z; profile = [(r, z)] from bottom to top."""
    vs, fs = [], []
    for r, z in profile:
        for i in range(seg):
            a = tau * i / seg
            vs.append(V((at[0] + sx * r * cos(a), at[1] + sy * r * sin(a), at[2] + z)))
    n = len(profile)
    for j in range(n - 1):
        for i in range(seg):
            a, b = j * seg + i, j * seg + (i + 1) % seg
            fs.append((a, b, b + seg, a + seg))
    if cap0:
        c = len(vs); vs.append(V((at[0], at[1], at[2] + profile[0][1])))
        fs += [(c, (i + 1) % seg, i) for i in range(seg)]
    if cap1:
        c = len(vs); vs.append(V((at[0], at[1], at[2] + profile[-1][1])))
        top = (n - 1) * seg
        fs += [(c, top + i, top + (i + 1) % seg) for i in range(seg)]
    return recalc(mesh_obj(name, vs, fs, key, smooth))


def sphere(name, c, r, key, seg=20, rings=12, squash=1.0, smooth=True):
    vs, fs = [V((c[0], c[1], c[2] - r * squash))], []
    for j in range(1, rings):
        t = pi * j / rings
        for i in range(seg):
            a = tau * i / seg
            vs.append(V((c[0] + r * sin(t) * cos(a), c[1] + r * sin(t) * sin(a), c[2] - r * squash * cos(t))))
    vs.append(V((c[0], c[1], c[2] + r * squash)))
    top = len(vs) - 1
    fs += [(0, 1 + (i + 1) % seg, 1 + i) for i in range(seg)]
    for j in range(rings - 2):
        for i in range(seg):
            a, b = 1 + j * seg + i, 1 + j * seg + (i + 1) % seg
            fs.append((a, b, b + seg, a + seg))
    last = 1 + (rings - 2) * seg
    fs += [(last + i, last + (i + 1) % seg, top) for i in range(seg)]
    return recalc(mesh_obj(name, vs, fs, key, smooth))


def frames(pts, up=None):
    """Parallel-transport frames along a polyline: (tangent, normal, binormal) per point."""
    out, n = [], None
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        if n is None:
            ref = up or (V((0, 0, 1)) if abs(t.z) < 0.9 else V((1, 0, 0)))
            n = (ref - t * ref.dot(t)).normalized()
        else:
            n = (n - t * n.dot(t)).normalized()
        out.append((t, n, t.cross(n)))
    return out


def tube(name, pts, radius, key, seg=10, caps=True, smooth=True, up=None):
    pts = [V(p) for p in pts]
    rs = radius if isinstance(radius, (list, tuple)) else [radius] * len(pts)
    vs, fs = [], []
    for p, (t, n, b), r in zip(pts, frames(pts, up), rs):
        vs += [p + r * (n * cos(tau * j / seg) + b * sin(tau * j / seg)) for j in range(seg)]
    for i in range(len(pts) - 1):
        for j in range(seg):
            a, b2 = i * seg + j, i * seg + (j + 1) % seg
            fs.append((a, b2, b2 + seg, a + seg))
    if caps:
        c0 = len(vs); vs.append(pts[0])
        fs += [(c0, (j + 1) % seg, j) for j in range(seg)]
        c1 = len(vs); vs.append(pts[-1])
        o = (len(pts) - 1) * seg
        fs += [(c1, o + j, o + (j + 1) % seg) for j in range(seg)]
    return recalc(mesh_obj(name, vs, fs, key, smooth))


def ribbon(name, pts, normals, width, thick, key, smooth=True):
    """A flat strap with a rectangular section: its broad face's normal follows `normals` (orthogonalised)."""
    pts = [V(p) for p in pts]
    vs, fs = [], []
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        n = V(normals[i]).normalized()
        n = (n - t * n.dot(t)).normalized()
        w = t.cross(n).normalized()
        hw = width / 2
        vs += [p + w * hw + n * thick / 2, p - w * hw + n * thick / 2, p - w * hw - n * thick / 2, p + w * hw - n * thick / 2]
    for i in range(len(pts) - 1):
        for j in range(4):
            a, b = 4 * i + j, 4 * i + (j + 1) % 4
            fs.append((a, b, b + 4, a + 4))
    fs += [(3, 2, 1, 0), tuple(range(len(vs) - 4, len(vs)))]
    ob = recalc(mesh_obj(name, vs, fs, key, smooth))
    # keep the strap's four long edges crisp so it reads as webbing, the run between them smooth
    return ob


def rbox(name, center, size, key, bevel=0.003, segs=2, cuts=0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=center)
    ob = bpy.context.object
    ob.name = name
    ob.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if cuts:
        # grid only along X and Z (the broad faces), keeping every cut wider apart than the bevel
        bm = bmesh.new(); bm.from_mesh(ob.data)
        edges = [e for e in bm.edges if abs((e.verts[0].co - e.verts[1].co).normalized().y) < 0.5]
        bmesh.ops.subdivide_edges(bm, edges=edges, cuts=cuts, use_grid_fill=True)
        bm.to_mesh(ob.data); bm.free()
    if bevel:
        m = ob.modifiers.new("Bevel", "BEVEL")
        m.width = bevel
        m.segments = segs
        m.limit_method = "ANGLE"
        bpy.ops.object.modifier_apply(modifier=m.name)
    ob.data.materials.append(material(key))
    return ob


def sheet(name, grid, thick, key, smooth=True):
    """A thin closed sheet from a grid of base-surface points grid[s][u]; offset along the surface normal."""
    ns, nu = len(grid), len(grid[0])
    nrm = [[None] * nu for _ in range(ns)]
    for s in range(ns):
        for u in range(nu):
            du = grid[s][min(u + 1, nu - 1)] - grid[s][max(u - 1, 0)]
            ds = grid[min(s + 1, ns - 1)][u] - grid[max(s - 1, 0)][u]
            nrm[s][u] = du.cross(ds).normalized()
    vs = [grid[s][u] + nrm[s][u] * thick for s in range(ns) for u in range(nu)]
    vs += [grid[s][u] for s in range(ns) for u in range(nu)]
    off = ns * nu
    fs = []
    for s in range(ns - 1):
        for u in range(nu - 1):
            a = s * nu + u
            fs.append((a, a + 1, a + nu + 1, a + nu))
            fs.append((off + a, off + a + nu, off + a + nu + 1, off + a + 1))
    ring = [u for u in range(nu)] + [s * nu + nu - 1 for s in range(1, ns)] + \
           [(ns - 1) * nu + u for u in range(nu - 2, -1, -1)] + [s * nu for s in range(ns - 2, 0, -1)]
    for a, b in zip(ring, ring[1:] + ring[:1]):
        fs.append((b, a, off + a, off + b))
    return recalc(mesh_obj(name, vs, fs, key, smooth))


def prism(name, outline, origin, axis_u, axis_v, normal, depth, key, bottom=True):
    """Flat extruded polygon (convex fan from its centre): outline in (u, v), extruded along normal by depth."""
    o = V(origin); U = V(axis_u); W = V(axis_v); N = V(normal).normalized()
    ring = [o + U * u + W * v for u, v in outline]
    n = len(ring)
    vs = ring + [p + N * depth for p in ring] + [o + N * depth, o]
    c1, c0 = 2 * n, 2 * n + 1
    if not bottom:
        vs = vs[:-1]
    fs = [(c1, n + i, n + (i + 1) % n) for i in range(n)]
    if bottom:   # leave the bottom out when it is buried in the surface it sits on (hidden back-to-back faces)
        fs += [(c0, (i + 1) % n, i) for i in range(n)]
    fs += [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
    ob = mesh_obj(name, vs, fs, key, False)
    return recalc(ob) if bottom else ob


def rotate_objects(obs, angle, axis, pivot):
    R = Matrix.Translation(pivot) @ Matrix.Rotation(angle, 4, axis) @ Matrix.Translation(-V(pivot))
    for ob in obs:
        ob.data.transform(R)
        ob.data.update()


def smooth_by_angle(ob, deg):
    for p in ob.data.polygons:
        p.use_smooth = True
    ob.data.set_sharp_from_angle(angle=math.radians(deg))


# ------------------------------------------------------------------------------------------------ C3 citrus dish
FRUIT_R = 0.0475  # 9.5 cm mandarin


PLATE_A, PLATE_B = 0.165, 0.064   # outer half-length / half-width of the long dish (33 x 12.8 cm)


def oval_ring(d, z, n=40, e=0.55):
    """Ring of a rounded-rectangle (superellipse) dish at inset d from the outer rim, height z."""
    A, B = PLATE_A - d, PLATE_B - d
    out = []
    for i in range(n):
        a = tau * i / n
        c, s = cos(a), sin(a)
        out.append(V((A * math.copysign(abs(c) ** e, c), B * math.copysign(abs(s) ** e, s), z)))
    return out


def citrus_dish():
    """A long ceramic dish (33 x 13 cm, 4.4 cm tall) that fits the 13 cm deep window sill, with three 9.5 cm mandarins
    in a row resting on its sloped inner walls; each fruit has a dark calyx dot, the middle one a stem with two leaves.
    Origin = centre of the dish's foot on the sill."""
    prof = [(0.048, 0.0), (0.043, 0.0), (0.040, 0.004), (0.038, 0.008), (0.030, 0.010), (0.018, 0.020), (0.008, 0.032),
            (0.002, 0.040), (0.0, 0.044), (0.005, 0.0445), (0.011, 0.037), (0.021, 0.027), (0.033, 0.018),
            (0.044, 0.0125), (0.054, 0.012)]
    n = 40
    vs, fs = [], []
    for d, z in prof:
        vs += oval_ring(d, z, n)
    for j in range(len(prof) - 1):
        for i in range(n):
            a, b = j * n + i, j * n + (i + 1) % n
            fs.append((a, b, b + n, a + n))
    c0 = len(vs); vs.append(V((0, 0, 0.0)))
    fs += [(c0, (i + 1) % n, i) for i in range(n)]
    c1 = len(vs); vs.append(V((0, 0, 0.012)))
    t = (len(prof) - 1) * n
    fs += [(c1, t + i, t + (i + 1) % n) for i in range(n)]
    plate = recalc(mesh_obj("Long ceramic dish", vs, fs, "ComicCream", True))
    # navy rim band: a thin closed ring riding on the rim top (own slot = own flat colour)
    rim = [(-0.001, 0.0385), (-0.0015, 0.0445), (0.002, 0.0468), (0.0065, 0.0452), (0.0045, 0.040)]
    vs, fs = [], []
    for d, z in rim:
        vs += oval_ring(d, z, n)
    m = len(rim)
    for j in range(m):
        for i in range(n):
            a, b = j * n + i, j * n + (i + 1) % n
            a2, b2 = ((j + 1) % m) * n + i, ((j + 1) % m) * n + (i + 1) % n
            fs.append((a, b, b2, a2))
    band = recalc(mesh_obj("Navy rim band", vs, fs, "ComicNavy", True))
    obs = [plate, band]
    # inner surface section (y, z) across the short axis, to seat the fruit on the sloped walls
    inner = [(PLATE_B - d, z) for d, z in prof[8:]]
    ry, rz = FRUIT_R, FRUIT_R * 0.93
    zc = 0.012 + rz
    while zc > 0.0:
        if any((y / ry) ** 2 + ((z - zc) / rz) ** 2 < 1.0 for y, z in inner):
            break
        zc -= 0.0005
    zc += 0.0005 - 0.0012   # touching, pressed 1.2 mm into the glaze
    centres = [V((-0.0965, 0.004, zc)), V((0.0, -0.005, zc)), V((0.0965, 0.003, zc))]
    calyx_dirs = [V((0.2, -0.25, 1)), V((0.0, -0.1, 1)), V((-0.15, -0.3, 1))]
    for i, (c, d) in enumerate(zip(centres, calyx_dirs)):
        obs.append(sphere(f"Mandarin {i}", c, FRUIT_R, "ComicFruit", seg=18, rings=12, squash=0.93))
        d = d.normalized()
        tip = c + V((d.x * FRUIT_R, d.y * FRUIT_R, d.z * FRUIT_R * 0.93))
        # calyx: a small dark rosette pressed onto the skin with an ink stem nub
        u = d.cross(V((1, 0, 0))).normalized(); w = d.cross(u)
        lobes = []
        for k in range(10):
            a = tau * k / 10
            r = 0.0066 if k % 2 == 0 else 0.0048
            lobes.append((r * cos(a), r * sin(a)))
        obs.append(prism(f"Calyx {i}", lobes, tip - d * 0.0012, u, w, d, 0.0022, "ComicLeafShade", bottom=False))
        stem = 0.0055 if i != 1 else 0.011
        obs.append(tube(f"Stem {i}", [tip - d * 0.004, tip + d * stem], [0.0026, 0.0021], "ComicInk", seg=8))
        if i == 1:
            for side, ang, ln in ((1, -1.05, 0.07), (-1, -2.35, 0.058)):
                obs.append(leaf(f"Leaf {side}", c, tip, d, ang, ln))
    for ob in obs:
        if ob.data.materials[0].name.endswith(("ComicFruit", "ComicCream", "ComicNavy")):
            smooth_by_angle(ob, 50)
    return obs


def leaf(name, fruit_c, tip, d, ang, length):
    """A citrus leaf (lanceolate, slight midrib fold), attached at the stem, lying on the fruit and lifting at its tip."""
    out = V((cos(ang), sin(ang), 0.0))
    side = d.cross(out).normalized()
    ns, nu = 9, 5
    grid = []
    for s in range(ns):
        t = s / (ns - 1)
        # follow the fruit surface then lift 6 mm at the tip
        along = 0.006 + t * length
        p = tip + out * along
        dirc = (p - fruit_c)
        dirc = V((dirc.x, dirc.y, dirc.z / 0.93)).normalized()
        surf = fruit_c + V((dirc.x * FRUIT_R, dirc.y * FRUIT_R, dirc.z * FRUIT_R * 0.93))
        lift = 0.0016 + 0.010 * t * t
        base = surf + dirc * lift
        hw = 0.016 * math.sin(pi * min(1.0, t * 1.05)) ** 0.8 * (length / 0.068) + 0.0015
        row = []
        for u in range(nu):
            k = (u / (nu - 1)) * 2 - 1
            fold = 0.0025 * abs(k) * math.sin(pi * t)  # leaf halves raised along the midrib
            row.append(base + side * (k * hw) + dirc * fold)
        grid.append(row)
    return sheet(name, grid, 0.0016, "ComicLeaf")


# ------------------------------------------------------------------------------------------------ C4 army satchel
BAG_W, BAG_D, BAG_H = 0.30, 0.095, 0.24
BAG_Y = 0.035           # bag centre (y) on the seat; front faces -Y; seat spans y +-0.13, x +-0.15
SEAT_FRONT = -0.13


def bulge(x, z):
    return 0.007 * max(0.0, 1 - (2 * x / BAG_W) ** 2) * max(0.0, 1 - ((z - BAG_H / 2) / (BAG_H / 2)) ** 2)


def army_satchel():
    obs = []
    # body: stacked rounded-rectangle rings (soft canvas box), rounded off at top and bottom edges, a gentle belly on
    # front and back, the bottom spreading 3 % where it sits
    re_, n = 0.022, 36
    zs = [0.0, 0.0015, 0.006, 0.013, 0.022] + [0.022 + (BAG_H - 0.044) * k / 6 for k in range(1, 6)] + \
         [BAG_H - 0.022, BAG_H - 0.013, BAG_H - 0.006, BAG_H - 0.0015, BAG_H]
    vs, fs = [], []
    for z in zs:
        dz = max(0.0, re_ - z, z - (BAG_H - re_))
        shrink = re_ - math.sqrt(max(0.0, re_ * re_ - dz * dz))
        spread = 1 + 0.03 * max(0.0, 0.03 - z) / 0.03
        A, B = BAG_W / 2 * spread - shrink, BAG_D / 2 - shrink
        for i in range(n):
            t = tau * i / n
            c, s_ = cos(t), sin(t)
            x = A * math.copysign(abs(c) ** 0.3, c)
            y = B * math.copysign(abs(s_) ** 0.3, s_)
            y += math.copysign(bulge(x, z) * (1 - shrink / re_), y)
            vs.append(V((x, BAG_Y + y, z)))
    for j in range(len(zs) - 1):
        for i in range(n):
            a_, b_ = j * n + i, j * n + (i + 1) % n
            fs.append((a_, b_, b_ + n, a_ + n))
    c0 = len(vs); vs.append(V((0, BAG_Y, 0.0)))
    fs += [(c0, (i + 1) % n, i) for i in range(n)]
    c1 = len(vs); vs.append(V((0, BAG_Y, BAG_H)))
    t0 = (len(zs) - 1) * n
    fs += [(c1, t0 + i, t0 + (i + 1) % n) for i in range(n)]
    body = recalc(mesh_obj("Canvas bag body", vs, fs, "Canvas", True))
    smooth_by_angle(body, 40)
    obs.append(body)
    # flap: from 4 cm down the back, over the top, down the front to 3.5 cm above the bottom; rounded bottom corners
    off, fr = 0.0025, 0.045
    front_y = BAG_Y - BAG_D / 2
    back_y = BAG_Y + BAG_D / 2
    path = []
    r_e = 0.022
    for k in range(4):
        z = BAG_H - 0.045 + (0.045 - r_e) * k / 4
        path.append(("b", z))
    for k in range(7):
        a = (pi / 2) * k / 6
        path.append(("rb", a))
    for k in range(1, 6):
        path.append(("t", k / 6))
    for k in range(7):
        a = (pi / 2) * k / 6
        path.append(("rf", a))
    ztop_f = BAG_H - 0.022
    z_end = 0.036
    nf = 14
    for k in range(1, nf + 1):
        path.append(("f", ztop_f - (ztop_f - z_end) * k / nf))
    nu = 13
    grid = []
    for kind, val in path:
        row = []
        for ui in range(nu):
            x = (ui / (nu - 1) * 2 - 1) * (BAG_W / 2 + 0.004)
            if kind == "b":
                p = V((x, back_y + off + bulge(x, val), val))
            elif kind == "rb":
                c = V((x, back_y - r_e, BAG_H - r_e))
                p = c + V((0, sin(pi / 2 - val), cos(pi / 2 - val))) * (r_e + off)
            elif kind == "t":
                p = V((x, back_y - r_e - (BAG_D - 2 * r_e) * val, BAG_H + off))
            elif kind == "rf":
                c = V((x, front_y + r_e, BAG_H - r_e))
                p = c + V((0, -sin(val), cos(val))) * (r_e + off)
            else:
                z = val
                # rounded bottom corners: pull the outer columns in near the flap's lower edge
                dz = z - z_end
                if dz < fr:
                    ex = fr - math.sqrt(max(0.0, fr * fr - (fr - dz) ** 2))
                    x = x * (1 - ex / (BAG_W / 2 + 0.004)) if abs(x) > 1e-6 else x
                p = V((x, front_y - off - bulge(x, z) - 0.001, z))
            row.append(p)
        grid.append(row)
    # sheet() offsets along +normal; flip the grid order so the thickness grows outward
    flap = sheet("Canvas flap", [list(reversed(r)) for r in grid], 0.0035, "Canvas")
    smooth_by_angle(flap, 40)
    obs.append(flap)
    fy = lambda x, z: front_y - off - bulge(x, z) - 0.001 - 0.0035  # outer face of the flap
    # embroidered star, upper middle of the flap
    star = []
    for k in range(10):
        a = pi / 2 + tau * k / 10
        r = 0.030 if k % 2 == 0 else 0.0125
        star.append((r * cos(a), r * sin(a)))
    sz = 0.150
    obs.append(prism("Embroidered star", star, (0, fy(0, sz) + 0.0006, sz), (1, 0, 0), (0, 0, 1), (0, -1, 0), 0.0026, "Star", bottom=False))
    # centre tab from under the flap edge down into the buckle on the body
    bz = 0.022
    tab_pts = [V((0, fy(0, 0.085) - 0.0016, 0.085)), V((0, fy(0, 0.05) - 0.0016, 0.05)),
               V((0, fy(0, z_end) - 0.0018, z_end + 0.002)), V((0, front_y - bulge(0, 0.03) - 0.0045, 0.030)),
               V((0, front_y - bulge(0, bz) - 0.0045, bz))]
    obs.append(ribbon("Centre tab", tab_pts, [(0, -1, 0)] * len(tab_pts), 0.026, 0.003, "Webbing"))
    # buckle: rectangular steel frame around the tab, with a centre bar, on a short anchor strap
    by = front_y - bulge(0, bz) - 0.006
    loop = [V((-0.018, by, bz - 0.012)), V((0.018, by, bz - 0.012)), V((0.018, by, bz + 0.012)), V((-0.018, by, bz + 0.012))]
    for i in range(4):
        a, b = loop[i], loop[(i + 1) % 4]
        obs.append(tube(f"Buckle bar {i}", [a, b], 0.0022, "Steel", seg=6, smooth=False))
    for c in loop:
        obs.append(sphere(f"Buckle corner {c.x:+.2f}{c.z:+.2f}", c, 0.0022, "Steel", seg=6, rings=4))
    obs.append(tube("Buckle prong bar", [V((-0.018, by, bz)), V((0.018, by, bz))], 0.0016, "Steel", seg=6, smooth=False))
    # side tabs + steel rings at the top of both gussets
    ring_z = BAG_H - 0.035
    for s in (-1, 1):
        sx = s * (BAG_W / 2 + 0.002)
        obs.append(rbox(f"Gusset tab {s}", (sx + s * 0.002, BAG_Y, ring_z + 0.012), (0.004, 0.03, 0.03), "Webbing", bevel=0.0012, segs=1))
        ring = []
        for k in range(12):
            a = tau * k / 12
            ring.append(V((sx + s * 0.006, BAG_Y + 0.016 * cos(a), ring_z - 0.006 + 0.010 * sin(a))))
        obs.append(tube(f"Side ring {s}", ring + [ring[0]], 0.0022, "Steel", seg=6, caps=False))
    obs += shoulder_strap(ring_z)
    return obs


def shoulder_strap(ring_z):
    """One 3.8 cm webbing strap, both ends looped through the side rings. It falls over the flap's front corners onto
    the seat, runs forward, wraps the seat's front edge and hangs below it in one loop that twists on the way down."""
    obs = []
    hang_y = SEAT_FRONT - 0.0035
    pts_l, nrm_l = [], []

    def add(p, n):
        pts_l.append(V(p)); nrm_l.append(V(n))

    x0 = -(BAG_W / 2 + 0.008)
    fy = BAG_Y - BAG_D / 2
    add((x0, BAG_Y - 0.008, ring_z - 0.014), (-1, 0, 0))
    add((x0 - 0.002, BAG_Y - 0.030, ring_z - 0.020), (-0.8, -0.6, 0))
    add((x0 + 0.004, fy - 0.009, ring_z - 0.040), (-0.3, -1, 0))
    add((x0 + 0.010, fy - 0.010, 0.120), (0, -1, 0))
    add((x0 + 0.016, fy - 0.010, 0.060), (0, -1, 0))
    add((x0 + 0.024, fy - 0.012, 0.016), (0, -1, 0.3))
    add((x0 + 0.032, fy - 0.026, 0.0028), (0, -0.4, 1))
    add((x0 + 0.040, fy - 0.055, 0.0020), (0, 0, 1))
    add((x0 + 0.052, -0.095, 0.0020), (0, 0, 1))
    add((x0 + 0.060, -0.118, 0.0020), (0, 0, 1))
    # wrap the seat's bevelled front edge (bevel radius 7 mm)
    for k in range(1, 5):
        t = (pi / 2) * k / 4
        R = 0.007 + 0.0018
        add((x0 + 0.062 + 0.002 * k, SEAT_FRONT + 0.007 - R * sin(t), -0.007 + R * cos(t)), (0, -sin(t), cos(t)))
    # hang, twisting from facing front to facing sideways, toward the loop's bottom at x = 0
    add((x0 + 0.074, hang_y, -0.030), (0, -1, 0))
    add((x0 + 0.080, hang_y - 0.001, -0.075), (-0.25, -1, 0))
    add((x0 + 0.090, hang_y - 0.002, -0.130), (-0.7, -0.7, -0.1))
    add((x0 + 0.104, hang_y - 0.003, -0.180), (-0.95, -0.25, -0.3))
    add((-0.032, hang_y - 0.003, -0.222), (-0.75, 0, -0.65))
    add((-0.012, hang_y - 0.003, -0.238), (-0.3, 0, -0.95))
    # mirror the left half for the right one (x -> -x), joined at the loop's bottom
    mid = (V((0, hang_y - 0.003, -0.242)), V((0, 0, -1)))
    right = [(V((-p.x, p.y, p.z)), V((-n.x, n.y, n.z))) for p, n in zip(pts_l, nrm_l)]
    pts = pts_l + [mid[0]] + [p for p, _ in reversed(right)]
    nrms = nrm_l + [mid[1]] + [n for _, n in reversed(right)]
    strap = ribbon("Shoulder strap", pts, nrms, 0.038, 0.0028, "Webbing")
    smooth_by_angle(strap, 60)
    obs.append(strap)
    # strap ends folded back through the rings and stitched
    for s in (-1, 1):
        x = s * (BAG_W / 2 + 0.0125)
        obs.append(rbox(f"Strap end {s}", (x, BAG_Y - 0.010, ring_z - 0.030), (0.003, 0.034, 0.03), "Webbing", bevel=0.001, segs=1))
    return obs


# ------------------------------------------------------------------------------------------------ C4 broom + dustpan
LEAN = math.radians(10.0)


def broom(x0):
    """Sorghum broom, built upright with the fan's bottom centre at (x0, 0, 0), then leaned. Fan 0.30 m wide at the
    tips, 5 cm thick, 0.42 m tall; neck wrapped; three rows of nylon stitching; straight 2.6 cm handle."""
    obs = []
    H_FAN = 0.42
    rows = [  # (z, half width, half thickness)
        (0.000, 0.150, 0.026), (0.020, 0.152, 0.025), (0.060, 0.148, 0.024), (0.120, 0.135, 0.022),
        (0.190, 0.112, 0.020), (0.260, 0.082, 0.019), (0.320, 0.052, 0.020), (0.365, 0.032, 0.021),
        (0.395, 0.024, 0.021), (0.420, 0.020, 0.019)]
    seg = 28
    vs, fs = [], []
    for j, (z, hw, ht) in enumerate(rows):
        for i in range(seg):
            a = tau * i / seg
            # superellipse section: flat faces, rounded sides
            c, s = cos(a), sin(a)
            px = hw * math.copysign(abs(c) ** 0.55, c)
            py = ht * math.copysign(abs(s) ** 0.8, s)
            zz = z
            if j == 0:  # ragged bristle tips
                zz += 0.006 * (0.5 + 0.5 * sin(11 * a)) + 0.003 * sin(23 * a + 1.3)
            vs.append(V((x0 + px, py, zz)))
    for j in range(len(rows) - 1):
        for i in range(seg):
            a, b = j * seg + i, j * seg + (i + 1) % seg
            fs.append((a, b, b + seg, a + seg))
    c0 = len(vs); vs.append(V((x0, 0, 0.004)))
    fs += [(c0, (i + 1) % seg, i) for i in range(seg)]
    c1 = len(vs); vs.append(V((x0, 0, H_FAN)))
    t0 = (len(rows) - 1) * seg
    fs += [(c1, t0 + i, t0 + (i + 1) % seg) for i in range(seg)]
    fan = recalc(mesh_obj("Sorghum fan", vs, fs, "Fibre", True))
    smooth_by_angle(fan, 70)
    obs.append(fan)

    def section(z):
        for (z0, w0, t0_), (z1, w1, t1) in zip(rows, rows[1:]):
            if z0 <= z <= z1:
                k = (z - z0) / (z1 - z0)
                return w0 + (w1 - w0) * k, t0_ + (t1 - t0_) * k
        return rows[-1][1], rows[-1][2]
    # three stitched binding rows across the fan (nylon cord) + the wrapped neck (ridged band)
    def ring_at(z, grow, n):
        hw, ht = section(z)
        out = []
        for i in range(n):
            a = tau * i / n
            c, s = cos(a), sin(a)
            out.append(V((x0 + (hw + grow) * math.copysign(abs(c) ** 0.55, c), (ht + grow) * math.copysign(abs(s) ** 0.8, s), z)))
        return out
    for z in (0.17, 0.245, 0.315):
        r = ring_at(z, 0.0010, 16)
        obs.append(tube(f"Binding row {z:.2f}", r + [r[0]], 0.0030, "Cord", seg=4, caps=False, smooth=False))
    zs = [0.344 + 0.0072 * k for k in range(10)]
    vs, fs = [], []
    n = 16
    grows = [-0.002] + [0.0045 if j % 2 else 0.0022 for j in range(len(zs))] + [-0.002]
    zs = [zs[0]] + zs + [zs[-1]]
    for z, g in zip(zs, grows):
        vs += ring_at(z, g, n)
    for j in range(len(zs) - 1):
        for i in range(n):
            a, b = j * n + i, j * n + (i + 1) % n
            fs.append((a, b, b + n, a + n))
    obs.append(recalc(mesh_obj("Neck wrap", vs, fs, "Cord", True)))
    # handle: straight, 2.6 cm, rounded top, from inside the neck to 1.25 m overall
    L = 1.25
    obs.append(tube("Broom handle", [V((x0, 0, 0.33)), V((x0, 0, L - 0.013))], 0.013, "Wood", seg=14))
    obs.append(sphere("Broom handle cap", V((x0, 0, L - 0.013)), 0.013, "Wood", seg=14, rings=8))
    return obs, L


def dustpan(x0):
    """Long-handled dustpan, built upright: pan floor on z = 0 spanning y from 0 (back) to -0.23 (lip), 0.28 m wide;
    10 cm back wall, side walls tapering to 3 cm at the lip, 1.5 mm sheet with rolled top edges; a stamped socket on
    the back wall; a straight 2.4 cm handle to 0.90 m overall."""
    obs = []
    W, Dp, Hb, Hf, th = 0.28, 0.23, 0.10, 0.03, 0.003
    # floor (slightly dished toward the lip so it reads as a scoop) as a sheet grid
    nu, nv = 9, 7
    floor = []
    for j in range(nv):
        y = -0.0015 - (Dp - 0.0015) * j / (nv - 1)   # back edge buried mid-slab in the back wall
        row = []
        for i in range(nu):
            x = (-W / 2 + W * i / (nu - 1)) * (1 - 0.003 / W)   # side edges 1.5 mm inside the side walls
            # lip narrows slightly, a 4 mm bend down at the lip
            xs = x * (1 - 0.04 * j / (nv - 1))
            z = 0.0 if j < nv - 1 else -0.0005
            row.append(V((x0 + xs, y, z + th)))
        floor.append(row)
    obs.append(sheet("Pan floor", [list(reversed(r)) for r in floor], th, "Paint", smooth=False))
    # back wall (vertical, slight outward lean) and two tapering side walls, each a thin sheet
    zb = 0.0045   # wall bottoms buried mid-slab in the floor (floor sheet z 0.003-0.006): no coplanar faces
    back = [[V((x0 - W / 2 + W * i / (nu - 1), 0.0 + 0.012 * (k / 4), zb + (Hb - zb) * k / 4)) for i in range(nu)] for k in range(5)]
    obs.append(sheet("Pan back wall", back, th, "Paint", smooth=False))
    for s in (-1, 1):
        g = []
        for k in range(5):
            row = []
            for j in range(nv):
                y = -0.0015 - (Dp - 0.0015) * j / (nv - 1)   # front end buried mid-slab in the back wall
                h = Hb + (Hf - Hb) * (j / (nv - 1)) ** 0.85
                xs = s * (W / 2) * (1 - 0.04 * j / (nv - 1))
                z = zb + (h - zb) * k / 4
                row.append(V((x0 + xs + s * 0.006 * k / 4, y + 0.012 * (k / 4) * (1 - j / (nv - 1)), z)))
            g.append(row if s > 0 else list(reversed(row)))
        obs.append(sheet(f"Pan side wall {s}", g, th, "Paint", smooth=False))
    # rolled top edges (wire-rolled sheet): a 3.5 mm tube along back and side tops
    top = [V((x0 - W / 2 - 0.006, 0.012, Hb)), V((x0 + W / 2 + 0.006, 0.012, Hb))]
    obs.append(tube("Rolled back edge", top, 0.0035, "Paint", seg=8))
    for s in (-1, 1):
        rim = []
        for j in range(nv):
            y = -Dp * j / (nv - 1)
            h = Hb + (Hf - Hb) * (j / (nv - 1)) ** 0.85
            xs = s * (W / 2) * (1 - 0.04 * j / (nv - 1))
            rim.append(V((x0 + xs + s * 0.006, y + 0.012 * (1 - j / (nv - 1)), h)))
        obs.append(tube(f"Rolled side edge {s}", rim, 0.0033, "Paint", seg=8))
    # stamped socket on the back wall + handle
    obs.append(rbox("Handle socket plate", (x0, 0.0105, 0.058), (0.06, 0.004, 0.07), "Paint", bevel=0.0012, segs=1))
    obs.append(lathe("Handle socket", [(0.0175, 0.0), (0.0175, 0.012), (0.0150, 0.055), (0.0135, 0.075)], "Paint",
                     seg=14, at=(x0, 0.018, 0.045), cap0=True, cap1=False))
    L = 0.90
    obs.append(tube("Dustpan handle", [V((x0, 0.018, 0.10)), V((x0, 0.018, L - 0.012))], 0.012, "Wood", seg=14))
    obs.append(sphere("Dustpan handle cap", V((x0, 0.018, L - 0.012)), 0.012, "Wood", seg=14, rings=8))
    return obs, L


def broom_and_pan():
    """Both built upright on the floor and then leaned 10 degrees about the wall-parallel X axis so their handle tops
    just touch the wall plane y = 0. Broom on +X (toward the podium), dustpan on -X (toward the corner)."""
    obs = []
    b_obs, bl = broom(0.0)
    p_obs, pl = dustpan(0.0)
    # broom: foot (fan bottom centre) at y = -d; the handle top (cap sphere, r 13 mm) touches y = 0 after the lean
    for pivot_y, group, L, r, roll, xs in ((0.0, b_obs, bl, 0.013, math.radians(2.5), 0.19),
                                          (0.0, p_obs, pl, 0.012, math.radians(-2.0), -0.22)):
        # lean about the pivot on the floor (broom: tip line centre; pan: back-bottom edge) toward +Y
        rotate_objects(group, -LEAN, "X", V((0, pivot_y, 0)))
        rotate_objects(group, roll, "Y", V((0, 0, 0)))
        top = max((v.co for ob in group for v in ob.data.vertices), key=lambda c: c.y)
        dy = -top.y - 0.0008           # 0.8 mm short of the wall plane (contact, no z-fight)
        for ob in group:
            ob.data.transform(Matrix.Translation(V((xs, dy, 0))))
        lowest = min(v.co.z for ob in group for v in ob.data.vertices)
        for ob in group:
            ob.data.transform(Matrix.Translation(V((0, 0, -lowest))))
        foot = [v.co for ob in group for v in ob.data.vertices if v.co.z < 0.004]
        print(f"[EarlyR1R] lean group foot y range {min(c.y for c in foot):.3f}..{max(c.y for c in foot):.3f}, top y {max(v.co.y for ob in group for v in ob.data.vertices):.4f}")
        obs += group
    return obs


# ------------------------------------------------------------------------------------------------ texture bake (C4)
def albedo_nodes(m):
    """Procedural albedo per finish, in object space (metres). Feeds the Principled base colour."""
    key = m["finish"]
    nt = m.node_tree
    N, L = nt.nodes, nt.links
    bsdf = next(n for n in N if n.type == "BSDF_PRINCIPLED")
    coord = N.new("ShaderNodeTexCoord")
    obj = coord.outputs["Object"]

    def noise(scale, detail=4.0, rough=0.55, src=obj):
        n = N.new("ShaderNodeTexNoise")
        n.inputs["Scale"].default_value = scale
        n.inputs["Detail"].default_value = detail
        n.inputs["Roughness"].default_value = rough
        L.new(src, n.inputs["Vector"])
        return n.outputs["Fac"]

    def ramp(fac, stops):
        r = N.new("ShaderNodeValToRGB")
        cr = r.color_ramp
        for i, (pos, col) in enumerate(stops):
            e = cr.elements[i] if i < 2 else cr.elements.new(pos)
            e.position = pos
            e.color = hex_lin(col) + (1,)
        L.new(fac, r.inputs["Fac"])
        return r.outputs["Color"]

    def mix(a, b, fac, mode="MIX"):
        mx = N.new("ShaderNodeMix")
        mx.data_type = "RGBA"
        mx.blend_type = mode
        if isinstance(fac, float):
            mx.inputs["Factor"].default_value = fac
        else:
            L.new(fac, mx.inputs["Factor"])
        L.new(a, mx.inputs[6]); L.new(b, mx.inputs[7])
        return mx.outputs[2]

    def wave(scale, direction, distortion=2.0, src=obj, profile="SIN"):
        w = N.new("ShaderNodeTexWave")
        w.wave_type = "BANDS"
        w.bands_direction = direction
        w.wave_profile = profile
        w.inputs["Scale"].default_value = scale
        w.inputs["Distortion"].default_value = distortion
        w.inputs["Detail"].default_value = 3
        L.new(src, w.inputs["Vector"])
        return w.outputs["Fac"]

    def edge_mask(radius, gain):
        bev = N.new("ShaderNodeBevel")
        bev.inputs["Radius"].default_value = radius
        geo = N.new("ShaderNodeNewGeometry")
        dot = N.new("ShaderNodeVectorMath"); dot.operation = "DOT_PRODUCT"
        L.new(bev.outputs["Normal"], dot.inputs[0]); L.new(geo.outputs["Normal"], dot.inputs[1])
        inv = N.new("ShaderNodeMath"); inv.operation = "SUBTRACT"; inv.inputs[0].default_value = 1.0
        L.new(dot.outputs["Value"], inv.inputs[1])
        mul = N.new("ShaderNodeMath"); mul.operation = "MULTIPLY"; mul.use_clamp = True
        mul.inputs[1].default_value = gain
        L.new(inv.outputs[0], mul.inputs[0])
        return mul.outputs[0]

    def height_mask(z0, z1):
        sep = N.new("ShaderNodeSeparateXYZ"); L.new(obj, sep.inputs[0])
        mr = N.new("ShaderNodeMapRange"); mr.clamp = True
        mr.inputs["From Min"].default_value = z0; mr.inputs["From Max"].default_value = z1
        L.new(sep.outputs["Z"], mr.inputs["Value"])
        return mr.outputs["Result"]

    if key in ("Canvas", "Webbing", "Star"):
        base = {"Canvas": ("#626842", "#737954", "#858A64"), "Webbing": ("#565C3B", "#676D49", "#777C58"),
                "Star": ("#7A2F27", "#8E3A2F", "#9A4A3C")}[key]
        mottle = ramp(noise(9.0, 6, 0.6), [(0.3, base[0]), (0.55, base[1]), (0.8, base[2])])
        # weave: two fine band sets (canvas ~1.6 mm, webbing ~2.2 mm ribs)
        sc = 300 if key != "Webbing" else 220
        w1 = wave(sc, "X", 0.4); w2 = wave(sc, "Z", 0.4)
        wv = N.new("ShaderNodeMath"); wv.operation = "MULTIPLY"
        L.new(w1, wv.inputs[0]); L.new(w2, wv.inputs[1])
        weave = ramp(wv.outputs[0], [(0.0, "#C8C8C8"), (1.0, "#FFFFFF")])
        col = mix(mottle, weave, 0.55 if key == "Canvas" else 0.45, "MULTIPLY")
        # sun-faded, rubbed edges lighter; grime toward the bottom
        fade = edge_mask(0.006, 3.0)
        col = mix(col, ramp(noise(40.0), [(0.3, "#8A8C6A"), (0.7, "#9A9878")]) if key != "Star" else
                  ramp(noise(40.0), [(0.3, "#A8645A"), (0.7, "#B07A6A")]), fade)
        dirt = height_mask(0.05, -0.02)
        col = mix(col, ramp(noise(30.0), [(0.3, "#3A3828"), (0.7, "#4A4632")]), dirt)
        L.new(col, bsdf.inputs["Base Color"])
    elif key == "Steel":
        c = ramp(noise(60.0, 6, 0.7), [(0.35, "#3E3E3A"), (0.55, "#5C5C56"), (0.75, "#6E6B60")])
        rust = ramp(noise(25.0, 4, 0.6), [(0.62, "#000000"), (0.72, "#FFFFFF")])
        c = mix(c, ramp(noise(80.0), [(0.3, "#5E3A26"), (0.7, "#7A4A2C")]), rust)
        L.new(c, bsdf.inputs["Base Color"])
    elif key == "Wood":
        # varnished pale wood, grain along the handle (handles are near-vertical: bands along Z with distortion)
        g = wave(9.0, "X", 6.0)
        grain = ramp(g, [(0.0, "#9A7246"), (0.5, "#B48A57"), (1.0, "#C49B66")])
        fine = ramp(noise(120.0, 3, 0.5), [(0.3, "#E0E0E0"), (0.7, "#FFFFFF")])
        col = mix(grain, fine, 0.6, "MULTIPLY")
        # hand-worn, darker grip band near the top
        grip = height_mask(0.78, 1.0)
        col = mix(col, ramp(noise(30.0), [(0.3, "#6E5232"), (0.7, "#7E5E3A")]), grip)
        L.new(col, bsdf.inputs["Base Color"])
    elif key == "Fibre":
        # sorghum straw: streaks along the stalks (vertical), darker reddish tips toward the bottom
        mp = N.new("ShaderNodeMapping"); L.new(obj, mp.inputs["Vector"])
        mp.inputs["Scale"].default_value = (1.0, 1.0, 0.04)
        streak = wave(70.0, "X", 1.5)
        s2 = noise(220.0, 2, 0.5, src=mp.outputs["Vector"])
        a = ramp(streak, [(0.0, "#8E7444"), (0.5, "#B19456"), (1.0, "#C9AE6C")])
        b = ramp(s2, [(0.0, "#D8D8D8"), (1.0, "#FFFFFF")])
        col = mix(a, b, 0.7, "MULTIPLY")
        tips = height_mask(0.10, 0.0)
        col = mix(col, ramp(noise(50.0), [(0.3, "#6A4A2C"), (0.7, "#7C5A36")]), tips)
        L.new(col, bsdf.inputs["Base Color"])
    elif key == "Cord":
        c = ramp(noise(90.0, 3, 0.5), [(0.3, "#2F4660"), (0.7, "#3F5A78")])
        L.new(c, bsdf.inputs["Base Color"])
    elif key == "Paint":
        # faded green enamel paint on sheet steel; chipped at the rolled edges and the lip, scuffed floor
        paint = ramp(noise(12.0, 5, 0.6), [(0.3, "#3F5F80"), (0.55, "#4D6F93"), (0.8, "#5F80A2")])
        e = edge_mask(0.005, 2.5)
        chipn = N.new("ShaderNodeMath"); chipn.operation = "MULTIPLY"
        L.new(e, chipn.inputs[0]); L.new(noise(55.0, 6, 0.7), chipn.inputs[1])
        chip = ramp(chipn.outputs[0], [(0.28, "#000000"), (0.36, "#FFFFFF")])
        steel = ramp(noise(80.0), [(0.3, "#3A3A36"), (0.6, "#5A4E40"), (0.8, "#6A4A30")])
        col = mix(paint, steel, chip)
        scuff = ramp(noise(150.0, 2, 0.4), [(0.7, "#000000"), (0.85, "#FFFFFF")])
        col = mix(col, ramp(noise(20.0), [(0.3, "#7C8A98"), (0.7, "#8A96A2")]), scuff)
        L.new(col, bsdf.inputs["Base Color"])


def unwrap_atlas(ob, margin_px=6, size=1024):
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    me = ob.data
    for layer in list(me.uv_layers):
        me.uv_layers.remove(layer)
    me.uv_layers.new(name="UV0")
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(52), island_margin=0.0, correct_aspect=True, scale_to_bounds=False)
    bpy.ops.uv.average_islands_scale()
    bpy.ops.uv.pack_islands(rotate=True, margin_method="FRACTION", margin=margin_px / size)
    bpy.ops.object.mode_set(mode="OBJECT")


def bake_colour(ob, name, size=1024):
    """Albedo (DIFFUSE colour) x AO (Cycles), written to Textures/T_<prefix>_<name>_Color.png (sRGB)."""
    scn = bpy.context.scene
    scn.render.engine = "CYCLES"
    scn.cycles.device = "CPU"
    scn.cycles.samples = 64
    world = bpy.data.worlds.new("BakeWorld"); scn.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (1, 1, 1, 1)
    world.light_settings.distance = 0.12
    imgs = {}
    for pas in ("DIFFUSE", "AO"):
        img = bpy.data.images.new(f"bake_{name}_{pas}", size, size, alpha=False, float_buffer=True)
        imgs[pas] = img
        for m in ob.data.materials:
            nt = m.node_tree
            for n in list(nt.nodes):
                if n.type == "TEX_IMAGE" and n.name.startswith("BAKE"):
                    nt.nodes.remove(n)
            t = nt.nodes.new("ShaderNodeTexImage"); t.name = "BAKE"; t.image = img
            nt.nodes.active = t
        bpy.ops.object.select_all(action="DESELECT")
        ob.select_set(True); bpy.context.view_layer.objects.active = ob
        scn.render.bake.margin = 8
        scn.render.bake.margin_type = "EXTEND"
        if pas == "DIFFUSE":
            scn.cycles.samples = 16
            bpy.ops.object.bake(type="DIFFUSE", pass_filter={"COLOR"}, use_clear=True)
        else:
            scn.cycles.samples = 96
            bpy.ops.object.bake(type="AO", use_clear=True)
    alb = np.array(imgs["DIFFUSE"].pixels[:], dtype=np.float32).reshape(size, size, 4)[..., :3]
    ao = np.array(imgs["AO"].pixels[:], dtype=np.float32).reshape(size, size, 4)[..., :1]
    lin = alb * (0.42 + 0.58 * np.clip(ao, 0, 1) ** 0.9)
    srgb = np.where(lin <= 0.0031308, lin * 12.92, 1.055 * np.power(np.clip(lin, 0, None), 1 / 2.4) - 0.055)
    out = np.concatenate([np.clip(srgb, 0, 1), np.ones((size, size, 1), np.float32)], axis=2)
    TEX.mkdir(exist_ok=True)
    path = TEX / f"T_{PREFIX}_{name}_Color.png"
    im = bpy.data.images.new(path.stem, size, size, alpha=False, float_buffer=False)
    im.colorspace_settings.name = "sRGB"
    im.pixels.foreach_set(out.ravel())
    im.filepath_raw = str(path); im.file_format = "PNG"; im.save()
    for m in ob.data.materials:
        for n in list(m.node_tree.nodes):
            if n.name.startswith("BAKE"):
                m.node_tree.nodes.remove(n)
    return path


# ------------------------------------------------------------------------------------------------ assemble / export
PROPS = {"C3_CitrusDish": citrus_dish, "C4_ArmySatchel": army_satchel, "C4_BroomAndPan": broom_and_pan}


def assemble(name, obs):
    bpy.ops.object.select_all(action="DESELECT")
    for ob in obs:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
    bpy.ops.object.join()
    ob = bpy.context.object
    ob.name = ob.data.name = f"SM_{PREFIX}_{name}"
    bm = bmesh.new(); bm.from_mesh(ob.data)
    bmesh.ops.triangulate(bm, faces=bm.faces, quad_method="BEAUTY", ngon_method="BEAUTY")
    bm.to_mesh(ob.data); bm.free()
    ob.data.update()
    return ob


def build(name, recipes, budget):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    obs = PROPS[name]()
    ob = assemble(name, obs)
    if name.startswith("C4_"):
        for m in ob.data.materials:
            albedo_nodes(m)
        unwrap_atlas(ob)
        tex = bake_colour(ob, name)
        for m in ob.data.materials:
            k = m["finish"]
            sm, met = SCHOOL[k]
            recipes[m.name] = {"baseColorSRGB": "#FFFFFF", "smoothness": sm, "metallic": met,
                               "baseMap": f"Textures/{tex.name}"}
    else:
        # comic: one UV set only (projection), no texture; slot colours come from the ArtParts entry
        unwrap_atlas(ob, margin_px=4)
    ob["用途"] = "静止美术细节：不含碰撞、玩法或文字"
    budget[name] = {"tris": len(ob.data.polygons), "size_m": [round(d, 4) for d in ob.dimensions],
                    "materials": [m.name for m in ob.data.materials]}
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE / f"{PREFIX}_{name}.blend"), compress=True)
    EXPORT.mkdir(exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(EXPORT / f"{ob.name}.fbx"), use_selection=True, axis_forward="-Z", axis_up="Y",
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=True,
                             use_triangles=True, mesh_smooth_type="FACE", add_leaf_bones=False, path_mode="STRIP",
                             embed_textures=False, bake_anim=False, use_custom_props=False)
    print(f"[EarlyR1R] {name}: {budget[name]}")


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    only = argv[argv.index("--only") + 1].split(",") if "--only" in argv else list(PROPS)
    bpath, mpath = HERE / "Budget.json", HERE / "Materials.json"
    budget = json.loads(bpath.read_text()) if bpath.exists() else {}
    recipes = json.loads(mpath.read_text())["materialRecipes"] if mpath.exists() else {}
    for name in only:
        build(name, recipes, budget)
    bpath.write_text(json.dumps(budget, indent=2, ensure_ascii=False) + "\n")
    mpath.write_text(json.dumps({"materialRecipes": recipes}, indent=2) + "\n")


if __name__ == "__main__":
    main()
