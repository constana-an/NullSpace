"""Walls (0 - WALL_TOP), corner folds, V slits, floor, flat ceiling. Returns ring A (the wall-top loop) for the vault."""
import random

from mathutils.geometry import delaunay_2d_cdt

import layout as L
from common import MeshBuf, V, point_in_poly

ROOM_C = V((0, 0, 2.0))


def _tones(tris, weights, seed):
    """Per-triangle tone: weighted random, avoiding the tone of already-coloured edge neighbours."""
    rnd = random.Random(seed)
    edge_owner, tone = {}, []
    for i, t in enumerate(tris):
        nb = set()
        for a, b in ((t[0], t[1]), (t[1], t[2]), (t[2], t[0])):
            k = (min(a, b), max(a, b))
            for j in edge_owner.get(k, []):
                nb.add(tone[j])
            edge_owner.setdefault(k, []).append(i)
        options = [k for k in range(len(weights)) if k not in nb] or list(range(len(weights)))
        w = [weights[k] for k in options]
        tone.append(rnd.choices(options, w)[0])
    return tone


def _cdt(outer, holes, interior, eps=1e-5, lines=()):
    pts, edges, polys = [], [], [outer] + holes
    for a, b in lines:
        pts += [V(a), V(b)]
        edges.append((len(pts) - 2, len(pts) - 1))
    for poly in polys:
        base = len(pts)
        pts += [V(p) for p in poly]
        n = len(poly)
        edges += [(base + i, base + (i + 1) % n) for i in range(n)]
    pts += [V(p) for p in interior]
    verts, _, faces, *_ = delaunay_2d_cdt(pts, edges, [], 0, eps)
    keep = []
    for f in faces:
        c = sum((verts[i] for i in f), V((0, 0))) / 3
        if point_in_poly(c, outer) and not any(point_in_poly(c, h) for h in holes):
            keep.append(tuple(f))
    return verts, keep


def _wall_top_us(key):
    n = L.WALLS[key].length
    us = [L.CORNER_W1, n - L.CORNER_W1]
    for (u, _, hw, _) in L.SLITS.get(key, []):
        us += [u - hw, u + hw]
    rnd = random.Random(ord(key) * 7 + 3)   # stable: str hash() is randomised per process
    u = 1.0
    while u < n - 0.8:
        if all(abs(u - x) > 0.45 for x in us):
            us.append(u + rnd.uniform(-0.15, 0.15))
        u += 1.7
    return sorted(us)


def _interior_points(key, holes):
    rnd = random.Random(1000 + ord(key))
    pts = []
    for _ in range(400):
        p = (rnd.uniform(0.5, L.WALLS[key].length - 0.5), rnd.uniform(0.35, L.WALL_TOP - 0.35))
        if any(point_in_poly(p, h) for h in holes):
            continue
        if any((V(p) - V(q)).length < 0.35 for h in holes for q in h):
            continue
        if all((V(p) - V(q)).length > 2.5 for q in pts):
            pts.append(p)
    return pts


FOLDS = {"N": [(0.66, 0.86)], "E": [(2.05, 1.55), (6.15, 6.6)], "S": [(2.75, 3.25), (5.3, 4.75)],
         "W": [(3.95, 3.8)]}
PANEL_TILT = 11.0


def folds(key):
    """The hero's fold lines (8 m walls), scaled along the wall's real length."""
    k = L.WALLS[key].length / L.ROOM
    return [(ub * k, ut * k) for ub, ut in FOLDS.get(key, [])]


def _panel(key, q):
    """Panel index of a wall point: how many fold lines / slits lie to its left."""
    k = 0
    for ub, ut in folds(key):
        if q[0] > ub + (ut - ub) * q[1] / L.WALL_TOP:
            k += 1
    for (u, _, _, _) in L.SLITS.get(key, []):
        if q[0] > u:
            k += 1
    return k


def build_walls(P, tilt=PANEL_TILT):
    import math
    from mathutils import Matrix
    mb = MeshBuf("Walls")
    ringA = []
    for wi, key in enumerate(L.ORDER):
        w = L.WALLS[key]
        wl = w.length
        top = sorted(set(_wall_top_us(key) + [ut for _, ut in folds(key)]))
        outer = [(L.CORNER_W0, 0.0), (wl - L.CORNER_W0, 0.0)] + [(u, L.WALL_TOP) for u in reversed(top)]
        hs = L.holes(key)
        lines = [((ub, 0.0), (ut, L.WALL_TOP)) for ub, ut in folds(key)]
        verts, tris = _cdt(outer, hs, [], lines=lines)
        for t in tris:
            c = sum((verts[i] for i in t), V((0, 0))) / 3
            k = _panel(key, c) + wi
            yaw = math.radians(tilt * (1 if k % 2 else -1))
            pitch = math.radians(3.0 * (1 if (k // 2) % 2 else -1))
            n = Matrix.Rotation(yaw, 3, "Z") @ (Matrix.Rotation(pitch, 3, w.U) @ w.inward)
            pts = [w.P(verts[i].x, verts[i].y, 0.0) for i in t]
            mb.poly(pts, (0, 1, 0, 2)[k % 4], toward=ROOM_C, shade=n)
        # V slits
        for si, (u, apex, hw, dtop) in enumerate(L.SLITS.get(key, [])):
            A, TL, TR = w.P(u, apex), w.P(u - hw, L.WALL_TOP), w.P(u + hw, L.WALL_TOP)
            C = w.P(u + 0.03, L.WALL_TOP, dtop)
            inside = w.P(u, 1.5, -2.0)
            mb.poly([A, TL, C], 0, toward=inside)
            mb.poly([A, C, TR], 2, toward=inside)
        # ring A along this wall's top (slit creases inserted between their edges)
        slit_by_left = {round(u - hw, 4): (u, dtop) for (u, _, hw, dtop) in L.SLITS.get(key, [])}
        for u in top:
            ringA.append(w.P(u, L.WALL_TOP))
            s = slit_by_left.get(round(u, 4))
            if s:
                ringA.append(w.P(s[0] + 0.03, L.WALL_TOP, s[1]))
        # corner fold to the next wall
        nxt = L.WALLS[L.ORDER[(wi + 1) % 4]]
        corner0, corner1 = w.P(wl, 0.0), w.P(wl, L.WALL_TOP)
        X0 = corner0 + (w.OUT + nxt.OUT) * L.CORNER_D0
        X1 = corner1 + (w.OUT + nxt.OUT) * L.CORNER_D1
        A0, A1 = w.P(wl - L.CORNER_W0, 0.0), w.P(wl - L.CORNER_W1, L.WALL_TOP)
        B0, B1 = nxt.P(L.CORNER_W0, 0.0), nxt.P(L.CORNER_W1, L.WALL_TOP)
        mb.poly([A0, A1, X1], 0, toward=ROOM_C)
        mb.poly([A0, X1, X0], 0, toward=ROOM_C)
        mb.poly([X0, X1, B1], 2, toward=ROOM_C)
        mb.poly([X0, B1, B0], 2, toward=ROOM_C)
        ringA.append(X1)
    return mb.build(P["wall"]), ringA


HUBS = [(-0.6, -0.9), (1.9, 1.8), (-2.3, 2.1), (2.5, -2.5), (-2.7, -2.3), (0.4, 2.9), (3.0, 0.4), (-3.0, 0.1)]


def _hubs(hx, hy):
    """The hero's 8 floor hubs scaled to the room; bigger rooms get extra hubs (about one per 8 m^2)."""
    pts = [(x * hx / 4, y * hy / 4) for x, y in HUBS]
    want = int(4 * hx * hy / 8.0)
    rnd = random.Random(int(hx * 100 + hy))
    tries = 0
    while len(pts) < want and tries < 2000:
        tries += 1
        p = (rnd.uniform(-hx + 0.6, hx - 0.6), rnd.uniform(-hy + 0.6, hy - 0.6))
        if all((V(p) - V(q)).length > 2.2 for q in pts):
            pts.append(p)
    return pts


def hatch_outline(hc, grow=0.0):
    """Floor-hatch opening (plus `grow` all round) as a CCW polygon in floor (x, y)."""
    h = L.OPEN / 2 + grow
    x, y = hc["cx"], hc["cy"]
    return [(x - h, y - h), (x + h, y - h), (x + h, y + h), (x - h, y + h)]


def build_floor(P, tilted=False, tilt=8.0):
    rnd = random.Random(5)
    hx, hy = L.RX / 2, L.RY / 2
    outer = []
    for side in range(4):
        n = max(2, round((L.RX if side % 2 == 0 else L.RY) / 2))
        for k in range(n):
            t = (k + (rnd.uniform(-0.25, 0.25) if k else 0)) / n
            outer.append({0: (-hx + L.RX * t, -hy), 1: (hx, -hy + L.RY * t),
                          2: (hx - L.RX * t, hy), 3: (-hx, hy - L.RY * t)}[side])
    holes = [hatch_outline(hc, L.HATCH_RING_W[hc["kind"]]) for hc in L.HATCHES]   # the ring owns this much
    hubs = [p for p in _hubs(hx, hy) if not any(point_in_poly(p, hp) for hp in
                                                 [hatch_outline(hc, 0.6) for hc in L.HATCHES])]
    verts, tris = _cdt(outer, holes, hubs)
    tones = _tones(tris, (0.4, 0.35, 0.25), 77)
    lift = {}
    mb = MeshBuf("Floor")
    for ti, (t, tone) in enumerate(zip(tris, tones)):
        pts = []
        for i in t:
            q = verts[i]
            z = 0.0
            if tilted and abs(abs(q.x) - hx) > 1e-3 and abs(abs(q.y) - hy) > 1e-3:
                z = lift.setdefault(i, rnd.uniform(0.05, 0.17))
            elif not tilted:
                z = 0.001 + 0.003 * ((ti * 37) % 5) / 4      # stacked sheets: 1-4 mm steps at the seams
            pts.append(V((q.x, q.y, z)))
        mb.poly(pts, tone, normal_dir=(0, 0, 1), tilt=0.0 if tilted else tilt, seed=ti * 31 + 7)
    if not L.HATCHES:
        mb.poly([(-hx, -hy, -0.002), (hx, -hy, -0.002), (hx, hy, -0.002), (-hx, hy, -0.002)], 1, normal_dir=(0, 0, 1))
    else:   # backing sheet with the hatch openings cut out
        bv, bt = _cdt([(-hx, -hy), (hx, -hy), (hx, hy), (-hx, hy)], [hatch_outline(hc) for hc in L.HATCHES], [])
        for t in bt:
            mb.poly([V((bv[i].x, bv[i].y, -0.002)) for i in t], 1, normal_dir=(0, 0, 1))
    return mb.build(P["floor"])


LANTERN = 1.6           # flat-ceiling rooms: square soft lantern under the ceiling (the bake's light source)
CEIL_OUT = 0.45         # the flat ceiling runs this far beyond the wall planes (caps the deep corner folds / slits)


def lantern_centre():
    """Room centre, or the free quadrant centre farthest from every ceiling hatch (0.5 m clear of each opening)."""
    hx, hy = L.RX / 2, L.RY / 2
    keep = L.OPEN / 2 + 0.5 + LANTERN / 2
    cands = [(0.0, 0.0), (hx / 2, hy / 2), (-hx / 2, hy / 2), (-hx / 2, -hy / 2), (hx / 2, -hy / 2)]

    def clear(c):
        return min([max(abs(c[0] - h["cx"]), abs(c[1] - h["cy"])) for h in L.CEILING_HATCHES] or [99.0])
    ok = [c for c in cands if clear(c) >= keep]
    return ok[0] if ok else max(cands, key=clear)


def build_ceiling(P, energy=260.0):
    """Flat-ceiling rooms (ceiling hatch, or no room for the vault): a paper ceiling at the room height facing down,
    folded like the floor (shading tilt only, the surface stays flat), with the ceiling hatch openings cut out and
    a soft square area light under it as the bake's light source (no skylight in these rooms)."""
    import math
    import bpy
    rnd = random.Random(11)
    hx, hy = L.RX / 2 + CEIL_OUT, L.RY / 2 + CEIL_OUT
    z = L.H_COLL
    outer = [(-hx, -hy), (hx, -hy), (hx, hy), (-hx, hy)]
    holes = [hatch_outline(hc, L.HATCH_RING_W[hc["kind"]]) for hc in L.CEILING_HATCHES]
    hubs = [p for p in _hubs(L.RX / 2, L.RY / 2) if not any(point_in_poly(p, hp) for hp in
                                                            [hatch_outline(hc, 0.6) for hc in L.CEILING_HATCHES])]
    verts, tris = _cdt(outer, holes, hubs)
    tones = _tones(tris, (0.5, 0.5), 91)
    mb = MeshBuf("CeilingFlat")
    for ti, (t, tone) in enumerate(zip(tris, tones)):
        pts = [V((verts[i].x, verts[i].y, z - 0.001 - 0.003 * ((ti * 37) % 5) / 4)) for i in t]
        mb.poly(pts, tone, normal_dir=(0, 0, -1), tilt=7.0, seed=ti * 29 + 5)
    ob = mb.build(P["vault"])
    if L.ROTATABLE:   # the only light in a closed cube (no sun, no sky): brighter, like the engine's shell lamp
        energy *= 2.4
    light = bpy.data.lights.new("CeilingLantern", "AREA")
    light.shape, light.size, light.energy = "SQUARE", LANTERN, energy
    light.color = (0.93, 0.96, 1.0)
    lo = bpy.data.objects.new("CeilingLantern", light)
    bpy.context.scene.collection.objects.link(lo)
    cx, cy = lantern_centre()
    lo.location = (cx, cy, z - 0.15)
    lo.rotation_euler = (0.0, 0.0, math.radians(rnd.uniform(-6, 6)))   # area lights face -Z by default
    return ob
