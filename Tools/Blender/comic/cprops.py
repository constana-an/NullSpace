"""Props for compiled comic rooms (concept G: pendant lamp, high shelf with crates, framed desert poster, wall clock,
hanging plant, pipe run, vent).

Placement rule (presentation layer, no colliders, walkable space unchanged):
  * walls below RELIEF_TOP (2.2 m) carry at most FLAT_RELIEF (2 cm) of relief: posters, boards;
  * deeper wall things (shelf, crates, pipe, clock) sit with their bottom at or above HIGH_BOTTOM (3.0 m): above the
    eye of a player at the top of a jump;
  * ceiling things (lamp, hanging plant) keep their lowest point at or above HANG_BOTTOM (2.75 m; lead rule >= 2.6 m);
  * every door (its nameplate, gate sign, power lamp), window, aperture and fold / cut panel keeps a clear margin;
    walls next to raised doors or ledges keep their whole height clear;
  * rotating rooms (any face may become the floor): only flat things (<= 2 cm) on every face, nothing hanging.
Floor furniture (bench, crates, plant pot of the concept) would need colliders: not here (see the compiler report).
"""
import math
import random

from mathutils import Vector

import cgeom as G
import cpalette as P

V = Vector

RELIEF_TOP = 2.2
FLAT_RELIEF = 0.02
HIGH_BOTTOM = 3.0
HANG_BOTTOM = 2.75


class WallSpace:
    """Free rectangles on one wall (u along the wall left->right seen from inside, v up from the floor)."""

    def __init__(self, wall, height):
        self.wall, self.height = wall, height
        self.blocked = []

    def block(self, u0, u1, v0, v1):
        self.blocked.append((u0, u1, v0, v1))

    def free(self, u0, u1, v0, v1, margin=0.0):
        if u0 < 0.35 or u1 > self.wall.length - 0.35 or v0 < 0 or v1 > self.height:
            return False
        return not any(u0 < b1 + margin and b0 < u1 + margin and v0 < c1 + margin and c0 < v1 + margin
                       for (b0, b1, c0, c1) in self.blocked)

    def best(self, width, v0, v1, margin=0.25):
        """Centre u of a free span `width` wide in [v0, v1], as far as possible from blocked spans (None if none)."""
        best, score = None, -1.0
        u = width / 2 + 0.35
        while u + width / 2 <= self.wall.length - 0.35 + 1e-6:
            if self.free(u - width / 2, u + width / 2, v0, v1, margin):
                d = min([abs(u - (b0 + b1) / 2) - (b1 - b0) / 2 for (b0, b1, c0, c1) in self.blocked
                         if c0 < v1 and v0 < c1] + [u, self.wall.length - u])
                if d > score + 1e-6:
                    best, score = u, d
            u += 0.125
        return best

    def P(self, u, v, d=0.0):
        """Point on the wall; d > 0 = into the room."""
        return self.wall.P(u, v, -d)


def place(ctx, bufs):
    """ctx: dict from the compiler (walls, height, rotatable, beams, ceiling holes, lamp spot, seed)."""
    rnd = random.Random(ctx["seed"])
    spaces = ctx["spaces"]
    props, hanging = bufs["wallprops"], bufs["props"]
    placed = []
    H = ctx["height"]

    order = sorted(spaces, key=lambda k: -spaces[k].wall.length)
    if ctx["rotatable"]:
        # flat only: a poster on two faces, a clock face painted flat on a third
        posters = []
        for k in order:
            if len(posters) == 2:
                break
            u = spaces[k].best(1.3, 1.1, 2.3)
            if u is not None:
                poster(props, spaces[k], u, 1.7, rnd)
                spaces[k].block(u - 0.65, u + 0.65, 1.2, 2.2)
                placed.append(("poster", k))
                posters.append(k)
        for k in [k for k in order if k not in posters]:
            u = spaces[k].best(0.6, 2.4, 3.1)
            if u is not None:
                clock(props, spaces[k], u, 2.75, depth=0.015)
                placed.append(("clock", k))
                break
        return placed

    # 1. pendant lamp (also the bake's lamp light)
    if ctx.get("lamp"):
        lamp(hanging, ctx["lamp"], H, ctx["lamp_drop"])
        placed.append(("lamp", None))

    # 2. high shelf with crates (and a little plant) on the longest wall that has room above HIGH_BOTTOM
    shelf_wall = None
    if H - HIGH_BOTTOM >= 0.6:
        for k in order:
            u = spaces[k].best(2.0, HIGH_BOTTOM - 0.15, H - 0.05, margin=0.2)
            if u is not None:
                shelf(props, spaces[k], u, HIGH_BOTTOM, H, rnd)
                spaces[k].block(u - 1.0, u + 1.0, HIGH_BOTTOM - 0.4, H)
                shelf_wall = k
                placed.append(("shelf", k))
                break

    # 3. framed desert poster on another wall, at eye height (1.5 cm relief)
    for k in order:
        if k == shelf_wall:
            continue
        u = spaces[k].best(1.3, 1.15, 2.25)
        if u is not None:
            poster(props, spaces[k], u, 1.7, rnd)
            spaces[k].block(u - 0.65, u + 0.65, 1.15, 2.25)
            placed.append(("poster", k))
            break

    # 4. wall clock high up (allowed depth: bottom above HIGH_BOTTOM - 0.25 is still above the jump eye height)
    for k in order[::-1]:
        u = spaces[k].best(0.6, HIGH_BOTTOM - 0.05, HIGH_BOTTOM + 0.6)
        if u is not None and H - HIGH_BOTTOM >= 0.75:
            clock(props, spaces[k], u, HIGH_BOTTOM + 0.3, depth=0.05)
            spaces[k].block(u - 0.3, u + 0.3, HIGH_BOTTOM - 0.05, HIGH_BOTTOM + 0.6)
            placed.append(("clock", k))
            break

    # 5. pipe run with a vent along the top of a wall without the shelf
    for k in order:
        if k == shelf_wall or H < 3.5:
            continue
        v = H - 0.22
        u = spaces[k].best(spaces[k].wall.length - 1.0, v - 0.15, v + 0.12, margin=0.0)
        if u is not None:
            pipe(props, spaces[k], 0.45, spaces[k].wall.length - 0.45, v)
            placed.append(("pipe", k))
            break

    # 6. hanging plant in a free corner
    if ctx.get("plant"):
        hanging_plant(hanging, ctx["plant"], H, rnd)
        placed.append(("plant", None))
    return placed


# ------------------------------------------------------------------------------------------------ prop builders

def lamp(buf, spot, H, drop):
    """Pendant lamp: navy cord from the ceiling, teal cone shade, pale bulb disc. spot = (x, y)."""
    x, y = spot
    top = V((x, y, H))
    shade_top = H - drop + 0.26
    G.cylinder(buf, V((x, y, shade_top)), (0, 0, 1), 0.012, H - shade_top, "frame", segments=8, caps=(False, False))
    G.cylinder(buf, V((x, y, shade_top - 0.04)), (0, 0, 1), 0.05, 0.05, "frame", segments=12)
    G.cone(buf, V((x, y, shade_top - 0.02)), (0, 0, -1), 0.07, 0.34, 0.26, "lamp", inner_key="lamp_in")
    G.disc(buf, V((x, y, shade_top - 0.15)), (0, 0, -1), 0.07, "lamp_in", segments=16, mode=P.UNLIT)
    _ = top


def lamp_light_point(spot, H, drop):
    x, y = spot
    return V((x, y, H - drop + 0.06))


def shelf(buf, sp, u, bottom, H, rnd):
    """Board on two navy brackets, crates with bands, a small potted plant."""
    depth, thick, length = 0.36, 0.05, 2.0
    vb = bottom
    board_c = sp.P(u, vb + thick / 2, depth / 2)
    R = _wall_rot(sp)
    G.box(buf, board_c, (length, depth, thick), "shelf", rot=R, skip=("+y",))
    for s in (-0.7, 0.7):   # brackets: navy plates under the board, flush to the wall
        G.box(buf, sp.P(u + s, vb - 0.13, depth * 0.4), (0.04, depth * 0.8, 0.26), "frame", rot=R, skip=("+y",))
    # crates: two stacked-looking boxes and one small
    x0 = u - 0.55
    crates = [(x0, 0.42), (x0 + 0.5, 0.34)]
    top = vb + thick
    for i, (cu, s) in enumerate(crates):
        c = sp.P(cu, top + s / 2, depth / 2 + 0.01)
        G.box(buf, c, (s, s, s), "crate", rot=R)
        G.box(buf, c, (s + 0.012, s + 0.012, 0.06), "crate_band", rot=R, skip=("+z", "-z"))
        G.box(buf, c, (0.06, s + 0.014, s + 0.014), "crate_band", rot=R, skip=("+x", "-x"))
    # small potted plant at the other end of the shelf
    pc = sp.P(u + 0.62, top, depth / 2)
    G.cylinder(buf, pc, (0, 0, 1), 0.13, 0.2, "pot", segments=16, caps=(False, True), smooth=True, cap_key="crate_band")
    for k, (du, dz, r) in enumerate(((0.0, 0.33, 0.17), (0.11, 0.42, 0.12), (-0.1, 0.4, 0.11))):
        G.blob(buf, sp.P(u + 0.62 + du, top + dz, depth / 2 + 0.02 * k), r, "leaves" if k == 0 else "leaves_b", squash=0.85)


def poster(buf, sp, u, vc, rnd, w=1.3, h=1.0):
    """Framed desert picture, 1.5 cm proud: navy frame, sky, sun, ground, two mesas."""
    R = _wall_rot(sp)
    d0 = 0.004
    G.box(buf, sp.P(u, vc, d0 + 0.004), (w, 0.008, h), "frame", rot=R, skip=("+y",))
    iw, ih = w - 0.14, h - 0.14
    z1 = d0 + 0.009
    G.box(buf, sp.P(u, vc + ih * 0.12, z1), (iw, 0.004, ih * 0.76), "poster_sky", rot=R, skip=("+y",))
    G.box(buf, sp.P(u, vc - ih * 0.38, z1), (iw, 0.004, ih * 0.24), "poster_ground", rot=R, skip=("+y",))
    G.disc(buf, sp.P(u + iw * 0.22, vc + ih * 0.22, z1 + 0.004), -sp.wall.OUT, ih * 0.14, "poster_sun", segments=24)
    # mesas: flat trapezoids standing on the ground line
    gl = vc - ih * 0.26
    for (cu, bw, tw, mh) in ((-0.22, 0.42, 0.26, 0.26), (0.05, 0.22, 0.12, 0.16)):
        pts = [sp.P(u + cu * iw - bw / 2, gl, z1 + 0.005), sp.P(u + cu * iw + bw / 2, gl, z1 + 0.005),
               sp.P(u + cu * iw + tw / 2, gl + mh, z1 + 0.005), sp.P(u + cu * iw - tw / 2, gl + mh, z1 + 0.005)]
        buf.poly(pts, "poster_mesa", -sp.wall.OUT)


def clock(buf, sp, u, vc, depth=0.05):
    n = -sp.wall.OUT
    c = sp.P(u, vc, 0.0)
    G.cylinder(buf, c, n, 0.27, depth, "frame", segments=32, caps=(False, False))
    G.disc(buf, c + n * depth, n, 0.27, "frame", segments=32)
    G.disc(buf, c + n * (depth + 0.003), n, 0.22, "clock_face", segments=32)
    # hands (ink) at ten past ten
    for ang, ln, wd in ((math.radians(60), 0.15, 0.025), (math.radians(-60), 0.11, 0.03)):
        dvec = sp.wall.U * math.sin(ang) + V((0, 0, 1)) * math.cos(ang)
        side = dvec.cross(n).normalized() * wd / 2
        p = c + n * (depth + 0.006)
        buf.poly([p - side, p + side, p + side + dvec * ln, p - side + dvec * ln], "ink", n)


def pipe(buf, sp, u0, u1, v):
    n = -sp.wall.OUT
    a = sp.P(u0, v, 0.1)
    G.cylinder(buf, a, sp.wall.U, 0.055, u1 - u0, "pipe", segments=14, caps=(True, True))
    k = int((u1 - u0) / 1.5)
    for i in range(k + 1):
        uu = u0 + 0.2 + i * (u1 - u0 - 0.4) / max(1, k)
        G.box(buf, sp.P(uu, v, 0.05), (0.06, 0.1, 0.16), "frame", rot=_wall_rot(sp), skip=("+y",))
    # a vent grille under the pipe near one end: flat box with slats
    R = _wall_rot(sp)
    vc = v - 0.38
    uc = u0 + 0.9
    G.box(buf, sp.P(uc, vc, 0.01), (0.6, 0.02, 0.3), "vent", rot=R, skip=("+y",))
    for i in range(4):
        G.box(buf, sp.P(uc, vc - 0.105 + i * 0.07, 0.022), (0.5, 0.006, 0.018), "frame", rot=R, skip=("+y",))
    _ = n


def hanging_plant(buf, spot, H, rnd):
    x, y = spot
    bottom = max(HANG_BOTTOM, H - 1.05)
    pot_h, pot_r = 0.24, 0.2
    pot_base = V((x, y, bottom + 0.2))
    G.cylinder(buf, pot_base, (0, 0, 1), pot_r, pot_h, "pot", segments=18, caps=(True, True), smooth=True,
               cap_key="crate_band")
    for k in range(3):
        a = 2 * math.pi * k / 3
        p0 = pot_base + V((math.cos(a) * pot_r * 0.95, math.sin(a) * pot_r * 0.95, pot_h))
        p1 = V((x, y, H))
        G.cylinder(buf, p0, p1 - p0, 0.008, (p1 - p0).length, "frame", segments=6, caps=(False, False))
    for k, (dx, dy, dz, r) in enumerate(((0, 0, pot_h + 0.1, 0.24), (0.2, 0.06, pot_h - 0.02, 0.15),
                                          (-0.17, -0.1, pot_h + 0.0, 0.15), (0.05, -0.2, 0.02, 0.12),
                                          (-0.06, 0.2, -0.02, 0.11))):
        z = pot_base.z + dz
        if z - r < bottom:
            z = bottom + r
        G.blob(buf, V((x + dx, y + dy, z)), r, "leaves" if k % 2 == 0 else "leaves_b", squash=0.85)


def _wall_rot(sp):
    """3x3 rotation taking box axes (x along the wall, y into the wall, z up) to the wall's frame."""
    from mathutils import Matrix
    U = sp.wall.U.normalized()
    OUT = sp.wall.OUT.normalized()
    return Matrix((U, OUT, V((0, 0, 1)))).transposed()
