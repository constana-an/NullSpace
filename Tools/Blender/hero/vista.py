"""East window (folded splay + reveal + paper frame) and the exterior: floating open cube-rooms in a pale sky,
hand-placed hero cubes near the window, then mid field, lattice clusters and far scatter fading into haze."""
import math
import random

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

import layout as L
import materials as M
from common import MeshBuf, V, link
from doors import wbox


# ---------------------------------------------------------------------------------------------- window
def window(P, W=None, idx=0):
    """One wall window (W = a layout.WINDOWS entry; default the first). idx > 0 suffixes the object names."""
    W = L.WINDOW if W is None else W
    w = L.WALLS[W["wall"]]
    sfx = f"_{idx}" if idx else ""
    c, h, v0, v1, D = W["c"], W["w"] / 2, W["v0"], W["v1"], W["depth"]
    o = [V(p) for p in L.window_outline(W)]                   # BL, BR, TR, TL
    inner = [V((c - h, v0)), V((c + h, v0)), V((c + h, v1)), V((c - h, v1))]
    front = w.P(c, (v0 + v1) / 2, -2.5)
    mb = MeshBuf("WindowSplay" + sfx)
    for si, (a, b) in enumerate(((0, 1), (1, 2), (2, 3), (3, 0))):
        oa, ob, ia, ib = o[a], o[b], inner[a], inner[b]
        ca, cb = oa.lerp(ia, 0.5), ob.lerp(ib, 0.5)
        dc = D * 0.5 + 0.05
        Q = lambda q, dd: w.P(q.x, q.y, dd)
        mb.poly([Q(oa, 0), Q(ob, 0), Q(cb, dc)], si % 2, toward=front)
        mb.poly([Q(oa, 0), Q(cb, dc), Q(ca, dc)], 1 - si % 2, toward=front)
        mb.poly([Q(ca, dc), Q(cb, dc), Q(ib, D)], 2 if si % 2 else 0, toward=front)
        mb.poly([Q(ca, dc), Q(ib, D), Q(ia, D)], 1, toward=front)
    T = D + 0.2
    ax = lambda: w.P(c, (v0 + v1) / 2, D)
    for a, b in ((0, 1), (1, 2), (2, 3), (3, 0)):
        ia, ib = inner[a], inner[b]
        mb.poly([w.P(ia.x, ia.y, D), w.P(ib.x, ib.y, D), w.P(ib.x, ib.y, T), w.P(ia.x, ia.y, T)], 0, toward=ax())
    mb.build(P["wall"])
    f = 0.035   # thin paper frame + one mullion
    for nm, u0, u1, a0, a1 in (("L", c - h, c - h + f, v0, v1), ("R", c + h - f, c + h, v0, v1),
                               ("T", c - h, c + h, v1 - f, v1), ("B", c - h, c + h, v0, v0 + f)):
        wbox(f"WinFrame_{nm}{sfx}", w, u0, u1, a0, a1, D - 0.01, D + 0.03, P["edge"])


# ---------------------------------------------------------------------------------------------- cube rooms
def _add_box(bm, center, size, mi):
    r = bmesh.ops.create_cube(bm, size=1.0)
    m = Matrix.Translation(Vector(center)) @ Matrix.Diagonal((*size, 1.0))
    bmesh.ops.transform(bm, matrix=m, verts=r["verts"])
    for f in {f for v in r["verts"] for f in v.link_faces}:
        f.material_index = mi


def cube_room(name, spec, detail=False, s=1.0):
    """Unit open cube-room. spec: 6 entries for (+x,-x,+y,-y,+z,-z): open|solid|door|door_c|door_g|win."""
    bm = bmesh.new()
    t, hs = 0.035 * s, s / 2
    for k, kind in enumerate(spec):
        if kind == "open":
            continue
        a, sg = k // 2, (1 if k % 2 == 0 else -1)
        b, c = [i for i in range(3) if i != a]
        up = 2 if a != 2 else 1          # door "up" axis
        side = c if up == b else b

        def put(lo_s, hi_s, lo_u, hi_u, mi=0, dd=0.0, th=t):
            cen, size = [0, 0, 0], [0, 0, 0]
            cen[a], size[a] = sg * (hs - th / 2) + sg * dd, th
            cen[side], size[side] = (lo_s + hi_s) / 2, hi_s - lo_s
            cen[up], size[up] = (lo_u + hi_u) / 2, hi_u - lo_u
            if min(size) > 1e-4:
                _add_box(bm, cen, size, mi)

        if kind == "solid":
            put(-hs, hs, -hs, hs)
            continue
        if kind == "win":
            q = 0.2 * s
            put(-hs, -q, -hs, hs); put(q, hs, -hs, hs); put(-q, q, -hs, -q); put(-q, q, q, hs)
            continue
        dw, dh, bot = 0.3 * s, 0.44 * s, -hs + t
        put(-hs, -dw / 2, -hs, hs); put(dw / 2, hs, -hs, hs); put(-dw / 2, dw / 2, -hs, bot); put(-dw / 2, dw / 2, bot + dh, hs)
        if kind == "door_c":
            fr = 0.05 * s
            put(-dw / 2 - fr, -dw / 2, bot, bot + dh + fr, 1, 0.012 * s, t * 1.4)
            put(dw / 2, dw / 2 + fr, bot, bot + dh + fr, 1, 0.012 * s, t * 1.4)
            put(-dw / 2 - fr, dw / 2 + fr, bot + dh, bot + dh + fr, 1, 0.012 * s, t * 1.4)
        elif kind == "door_g":
            put(-dw / 2, dw / 2, bot, bot + dh, 2, -0.01 * s, t * 0.5)
    if detail:   # interior corner folds: chamfer triangles along two inner edges of the back
        e = hs - t
        for (p1, p2, p3) in (((-e, e, e), (-e, e - 0.16 * s, e), (-e + 0.16 * s, e, e)),
                             ((e, e, -e), (e - 0.14 * s, e, -e), (e, e, -e + 0.2 * s)),
                             ((-e, e, -e), (-e, e - 0.12 * s, -e), (-e, e, -e + 0.22 * s))):
            vs = [bm.verts.new(p) for p in (p1, p2, p3)]
            f = bm.faces.new(vs)
            f.material_index = 0
    me = bpy.data.meshes.new(name)
    me["spec"] = list(spec)
    bm.to_mesh(me)
    bm.free()
    for m in (M.hazed("X_paper", "#F2F1EE"), M.hazed("X_char", "#3E3F44"), M.hazed("X_grey", "#8D9096")):
        me.materials.append(m)
    return me


SPECS = [
    ("open", "solid", "door", "open", "solid", "solid"),
    ("solid", "open", "door_c", "open", "solid", "solid"),
    ("door_g", "solid", "open", "solid", "open", "solid"),
    ("open", "door", "solid", "solid", "win", "solid"),
    ("solid", "solid", "open", "door_c", "solid", "open"),
    ("win", "open", "solid", "door", "solid", "solid"),
    ("open", "solid", "open", "solid", "door", "solid"),
    ("door", "open", "win", "solid", "solid", "solid"),
]


NORMALS = [Vector(v) for v in ((1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1))]
VIEW = Vector((3.05, 0.1, 1.8))


def place(me, loc, size, rot, face_view=0.0, rnd=None):
    """face_view > 0: turn the cube's first open face toward the viewer, then add rot as a tilt (radians)."""
    ob = link(bpy.data.objects.new(me.name + "_i", me))
    ob.location = loc
    ob.scale = (size, size, size)
    if face_view and "open" in me["spec"]:
        n = NORMALS[list(me["spec"]).index("open")]
        to_cam = (VIEW - Vector(loc)).normalized()
        q = n.rotation_difference(to_cam)
        tilt = Euler([x * face_view for x in rot]).to_quaternion()
        ob.rotation_mode = "QUATERNION"
        ob.rotation_quaternion = q @ tilt
    else:
        ob.rotation_euler = rot
    return ob


def field(rnd, n, dmin, dmax, h_span, v_lo, v_hi, smin, smax, protos, origin, yaw0):
    for _ in range(n):
        d = dmin * (dmax / dmin) ** rnd.random()
        a = math.radians(yaw0 + rnd.uniform(-h_span, h_span))
        e = math.radians(rnd.uniform(v_lo, v_hi))
        loc = origin + Vector((math.cos(a) * math.cos(e), math.sin(a) * math.cos(e), math.sin(e))) * d
        tilt = 0.35 if rnd.random() < 0.3 else 0.08
        r = Euler((rnd.uniform(-tilt, tilt), rnd.uniform(-tilt, tilt), rnd.uniform(0, math.tau)))
        if rnd.random() < 0.55:
            r = Euler((rnd.uniform(-0.6, 0.6), rnd.uniform(-0.6, 0.6), rnd.uniform(-0.6, 0.6)))
            place(rnd.choice(protos), loc, rnd.uniform(smin, smax) * (d / 60) ** 0.35, r, face_view=1.0)
        else:
            place(rnd.choice(protos), loc, rnd.uniform(smin, smax) * (d / 60) ** 0.35, r)


def clusters(rnd, n, dmin, dmax, protos, origin, yaw0, el=(-9, 13), cell_size=(4.0, 9.0)):
    for _ in range(n):
        d = rnd.uniform(dmin, dmax)
        a = math.radians(yaw0 + rnd.uniform(-75, 75))
        e = math.radians(rnd.uniform(*el))
        c0 = origin + Vector((math.cos(a) * math.cos(e), math.sin(a) * math.cos(e), math.sin(e))) * d
        s = rnd.uniform(*cell_size)
        rot = Euler((rnd.uniform(-0.1, 0.1), rnd.uniform(-0.1, 0.1), rnd.uniform(0, math.tau)))
        cells, cur = {(0, 0, 0)}, [0, 0, 0]
        for _ in range(rnd.randint(14, 48)):
            k = rnd.randrange(3)
            cur[k] += rnd.choice((-1, 1))
            cells.add(tuple(cur))
        for cell in cells:
            off = rot.to_matrix() @ (Vector(cell) * s * 1.02)
            place(rnd.choice(protos), c0 + off, s, rot)


def build(P, shot):
    window(P)
    rnd = random.Random(2026)
    hero = [cube_room(f"CubeHero{i}", sp, True) for i, sp in enumerate(SPECS)]
    small = [cube_room(f"CubeSmall{i}", sp, False) for i, sp in enumerate(SPECS)]
    global VIEW
    cam = VIEW = Vector((1.9, -1.7, 1.65))
    heroes = [cube_room(f"CubeHeroD{i}", sp, True) for i, sp in enumerate((
        ("open", "door_c", "solid", "win", "solid", "solid"), ("open", "door_g", "win", "solid", "solid", "solid"),
        ("open", "door", "solid", "solid", "win", "solid"), ("open", "door_c", "door", "solid", "solid", "solid")))]
    for d, yaw, el, s, r, k in ((30, 20, 5, 7.0, (8, -6, 6), 0), (37, -12, 13, 7.5, (-10, 10, -8), 1),
                                (46, 4, -7, 7.0, (4, 6, 14), 2), (54, 34, 17, 8.0, (16, -8, 4), 3),
                                (62, -30, -1, 8.0, (-6, 8, 12), 2), (74, 12, 21, 9.0, (10, 14, -10), 1),
                                (86, -6, 7, 8.5, (2, -10, 6), 0), (98, 26, -9, 10.0, (-8, 4, 16), 3)):
        a, e = math.radians(yaw), math.radians(el)
        loc = cam + Vector((math.cos(a) * math.cos(e), math.sin(a) * math.cos(e), math.sin(e))) * d
        place(heroes[k], loc, s, Euler([math.radians(x) for x in r]), face_view=1.0)
    field(rnd, 55, 70, 220, 55, -25, 28, 4.0, 8.0, small, cam, 0)
    clusters(rnd, 75, 120, 650, small, cam, 0)
    field(rnd, 420, 240, 800, 85, -14, 18, 5.0, 10.0, small, cam, 0)
    # a few cubes overhead / behind for skylight and reflections
    field(rnd, 40, 30, 120, 180, 35, 80, 5.0, 9.0, small, Vector((0, 0, 0)), 0)
