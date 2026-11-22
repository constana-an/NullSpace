"""Room forms of the Boullee compiler: the dome hall (concept ch5_04_dome_night) and a plain stone box room.

Every form fills three buffers: "lm" (light-mapped faces, each in a chart), "vx" (faces lit per corner: coffers,
columns, fine parts) and "fx" (emissive stars, the unlit sky in the oculus), plus "occ" (bake-only occluders: the dark
closet behind each door opening). It returns the opening markers, the bake's light rigs and the fixture blocks the
shell draws. Room data is the level JSON (Unity axes, converted here); look parameters are Data/Styles/BoulleeRooms.json.
"""
import math

from mathutils import Vector

import bgeom as G
import bpal as P

V = Vector
OPEN_MARGIN = 0.01


class Room:
    """A level JSON room in Blender axes (x east, y north, z up), room-local."""

    def __init__(self, data):
        self.id = data["roomId"]
        s = data["size"]
        self.sx, self.sy, self.H = s["x"], s["z"], s["y"]
        p = data.get("position", {"x": 0, "y": 0, "z": 0})
        self.pos = (p["x"], p["z"], p["y"])
        self.t = data.get("wallThickness", 0.25)
        self.ceiling = bool(data.get("ceiling", False))
        self.doors = data.get("doors", [])
        self.fixtures = data.get("fixtures", [])
        self.windows = data.get("windows", [])
        g = data.get("gravity", {"x": 0, "y": -1, "z": 0})
        rot = data.get("rotation", {}) or {}
        if rot.get("allowedAxes"):
            raise ValueError(f"{self.id}: rotatable rooms are not compiled (the bake would be wrong after a turn)")
        if abs(g.get("y", -1) + 1) > 1e-3:
            raise ValueError(f"{self.id}: only rooms with gravity -Y are compiled")
        if self.windows:
            raise ValueError(f"{self.id}: windows are not supported by Boullee_v1 yet")
        for d in self.doors:
            if d.get("wall") not in ("North", "South", "East", "West"):
                raise ValueError(f"{self.id}: door {d.get('socketId')} on {d.get('wall')}: only wall doors are supported")

    def wall_frame(self, wall):
        """(inner-face origin at the wall's -U end on the floor, U along the wall (offset axis), outward normal, length)."""
        hx, hy = self.sx / 2, self.sy / 2
        if wall == "North":
            return V((-hx, hy, 0)), V((1, 0, 0)), V((0, 1, 0)), self.sx
        if wall == "South":
            return V((-hx, -hy, 0)), V((1, 0, 0)), V((0, -1, 0)), self.sx
        if wall == "East":
            return V((hx, -hy, 0)), V((0, 1, 0)), V((1, 0, 0)), self.sy
        return V((-hx, -hy, 0)), V((0, 1, 0)), V((-1, 0, 0)), self.sy

    def door_holes(self, wall, origin_u=0.0):
        """(u0, u1, v0, v1) per door on the wall, u measured from the wall's -U end minus origin_u."""
        L = self.wall_frame(wall)[3]
        out = []
        for d in self.doors:
            if d["wall"] != wall:
                continue
            w, h = d.get("width", 2.2), d.get("height", 2.2)
            c = d.get("offset", 0.0) + L / 2 - origin_u
            out.append((c - w / 2, c + w / 2, 0.0, h, d))
        return out

    def openings(self):
        """Opening markers: (socketId, centre 1 cm inside the inner face, inward normal)."""
        out = []
        for d in self.doors:
            o, U, N, L = self.wall_frame(d["wall"])
            c = o + U * (d.get("offset", 0.0) + L / 2) + V((0, 0, d.get("height", 2.2) / 2)) - N * OPEN_MARGIN
            out.append((d["socketId"], c, -N))
        return out


def door_reveals_and_closets(B, R, wall, origin, U, N, holes):
    """Reveal faces through the wall thickness and a dark closet behind each opening (bake occluder)."""
    for (u0, u1, v0, v1, d) in holes:
        a, b = origin + U * u0, origin + U * u1
        Z = V((0, 0, 1))
        t = R.t
        G.planar(B["lm"], [a, a + N * t, a + N * t + Z * v1, a + Z * v1], "wall", U, N, Z, ("rev", d["socketId"], "l"))
        G.planar(B["lm"], [b, b + N * t, b + N * t + Z * v1, b + Z * v1], "wall", -U, N, Z, ("rev", d["socketId"], "r"))
        G.planar(B["lm"], [a + Z * v1, b + Z * v1, b + Z * v1 + N * t, a + Z * v1 + N * t], "wall", -Z, U, N,
                 ("rev", d["socketId"], "t"))
        # closet: 2 m deep, dark, closed (keeps sky light out of the bake; the membrane is drawn by the game)
        c = (a + b) / 2 + N * (t + 1.0) + Z * (v1 / 2)
        size = V((abs(U.x) * (u1 - u0 + 0.4) + abs(N.x) * 2.0, abs(U.y) * (u1 - u0 + 0.4) + abs(N.y) * 2.0, v1 + 0.4))
        G.box(B["occ"], c, size, "band", mode=P.VERTEX)


# ------------------------------------------------------------------------------------------------ box room

def box_room(B, R, cfg):
    hx, hy, H = R.sx / 2, R.sy / 2, R.H
    floor_key = cfg.get("floor", "slab_floor")
    G.grid_rect(B["lm"], (-hx, -hy, 0), (1, 0, 0), (0, 1, 0), R.sx, R.sy, [], floor_key, (0, 0, 1), "floor")
    band_z, band_h = H - 0.45, 0.12      # a dark cornice line under the ceiling (Boullee's entablature band)
    for wall in ("North", "South", "East", "West"):
        o, U, N, L = R.wall_frame(wall)
        holes = R.door_holes(wall)
        if any(h[3] > band_z - 0.2 for h in holes):
            raise ValueError(f"{R.id}: a door on {wall} reaches the cornice band")
        Zv = V((0, 0, 1))
        G.grid_rect(B["lm"], o, U, Zv, L, band_z, [h[:4] for h in holes], "wall", -N, ("wall", wall))
        G.grid_rect(B["lm"], o + Zv * band_z, U, Zv, L, band_h, [], "band", -N, ("wall", wall))
        G.grid_rect(B["lm"], o + Zv * (band_z + band_h), U, Zv, L, H - band_z - band_h, [], "wall", -N, ("wall", wall))
        door_reveals_and_closets(B, R, wall, o, U, N, holes)
    if R.ceiling:
        G.grid_rect(B["lm"], (-hx, -hy, H), (1, 0, 0), (0, 1, 0), R.sx, R.sy, [], "ceiling", (0, 0, -1), "ceiling")
    else:
        raise ValueError(f"{R.id}: box rooms need a ceiling (open rooms have no sky model yet)")
    lights = [dict(kind="area", pos=(0, 0, H - 0.05), dir=(0, 0, -1), size=min(R.sx, R.sy) * 0.5,
                   power=cfg.get("lampPower", 260.0), colour=(1.0, 0.92, 0.80))]
    return dict(lights=lights, sky=False, sun=False, hidden_fixtures=[])


# ------------------------------------------------------------------------------------------------ dome hall

def dome_hall(B, R, cfg):
    RF = cfg.get("floorRadius", 10.0)
    H0 = cfg.get("plinthHeight", 4.0)
    NT = cfg.get("tiers", 10)
    RISE = cfg.get("rise", 1.0)
    TREAD = cfg.get("tread", 1.2)
    RD = cfg.get("domeRadius", 24.0)
    ZD = cfg.get("springing", 24.5)
    NCOL = cfg.get("columns", 40)
    OC = math.radians(cfg.get("oculusDeg", 84.0))
    BAYW = cfg.get("bayWidth", 10.0)
    BAYH = cfg.get("bayCeiling", 3.75)
    N = cfg.get("segments", 192)
    star_prob = cfg.get("stars", 0.5)
    star_size = cfg.get("starSize", 0.1)
    depth = cfg.get("cofferDepth", 0.9)
    seed = cfg.get("seed", 5)
    lm, vx, fx, vault = B["lm"], B["vx"], B["fx"], B["vault"]
    back_y = R.sy / 2
    if R.H > H0 + 1e-3:
        raise ValueError(f"{R.id}: room height {R.H} above the plinth {H0}")
    if R.ceiling:
        raise ValueError(f"{R.id}: a dome hall has no gameplay ceiling")
    if back_y < RF or R.sx / 2 < RF:
        raise ValueError(f"{R.id}: room box smaller than the floor disc")
    for d in R.doors:
        w = d.get("width", 2.2)
        if d["wall"] != "North" or abs(d.get("offset", 0)) + w / 2 > BAYW / 2 - 0.3 or d.get("height", 2.2) > BAYH - 0.6:
            raise ValueError(f"{R.id}: door {d['socketId']} must open in the north bay ({BAYW} m wide)")
        # the gameplay nameplate block sits 0.5 m over the door and is 0.9 m tall (GreyboxRoomBuilder.AddNameplate)
        if d.get("height", 2.2) + 0.5 + 0.9 + 0.1 > BAYH:
            raise ValueError(f"{R.id}: bayCeiling {BAYH} m cuts door {d['socketId']}'s nameplate (needs >= "
                             f"{d.get('height', 2.2) + 1.5:.2f} m)")
    dt = 2 * math.pi / N
    half = math.asin(BAYW / 2 / RF)
    k_lo, k_hi = round((math.pi / 2 - half) / dt), round((math.pi / 2 + half) / dt)
    if abs(RF * math.cos(k_lo * dt) - BAYW / 2) > 1e-3:
        raise ValueError(f"{R.id}: bay edge {BAYW / 2} m is not on a lathe segment (pick segments / width)")
    t_lo, t_hi = k_lo * dt, k_hi * dt
    yb = RF * math.sin(t_lo)

    # floor: polar disc + bay floor, one chart; texture = the hall floor (rings round the centre)
    span = P.HALL_FLOOR_SPAN
    fuv = lambda p: (p.x / span + 0.5, p.y / span + 0.5)
    # one square grid from the south edge of the disc to the bay's back wall (corners outside r = RF lie under the
    # plinth, never seen): even cells bake cleanly where a polar fan's slivers at the centre did not
    n_u, n_v = int(round(2 * RF)), int(math.ceil(RF + back_y))
    for i in range(n_u):
        for j in range(n_v):
            x0, x1 = -RF + 2 * RF * i / n_u, -RF + 2 * RF * (i + 1) / n_u
            y0, y1 = -RF + (RF + back_y) * j / n_v, -RF + (RF + back_y) * (j + 1) / n_v
            if math.hypot(min(abs(x0), abs(x1)) if x0 * x1 > 0 else 0, min(abs(y0), abs(y1)) if y0 * y1 > 0 else 0) > RF \
                    and not (abs(x0) <= BAYW / 2 + 1e-6 and abs(x1) <= BAYW / 2 + 1e-6 and y0 > 0):
                continue      # entirely behind the plinth
            pts = [V((x0, y0, 0)), V((x1, y0, 0)), V((x1, y1, 0)), V((x0, y1, 0))]
            G.planar(lm, pts, "hall_floor", (0, 0, 1), (1, 0, 0), (0, 1, 0), "floor", uv_fn=fuv)
    for k in range(k_lo, k_hi):
        a, b = k * dt, (k + 1) * dt
        pa, pb = V((RF * math.cos(a), RF * math.sin(a), 0)), V((RF * math.cos(b), RF * math.sin(b), 0))
        pts = [pa, pb, V((pb.x, back_y, 0)), V((pa.x, back_y, 0))]
        # bay ceiling (the lintel slab's soffit)
        G.planar(lm, [q + V((0, 0, BAYH)) for q in pts], "wall", (0, 0, -1), (1, 0, 0), (0, 1, 0), "bay_ceiling")

    # plinth: full height outside the bay; over the bay only the lintel, with the dark band
    out_ranges = [(t_hi, t_lo + 2 * math.pi)]
    G.lathe(lm, [(RF, 0.0, RF, H0, "plinth", 1, 0)], N, out_ranges, "plinth")
    # the dark band is the lintel's face (0.3 m, or what is left above a high soffit, never under 0.12 m)
    band_lo = min(H0 - 0.45, BAYH)
    lintel = [(RF, BAYH, RF, band_lo, "plinth", 1, 0)] if band_lo > BAYH + 1e-6 else []
    lintel += [(RF, band_lo, RF, H0 - 0.12, "band", 1, 0), (RF, H0 - 0.12, RF, H0, "plinth", 1, 0)]
    G.lathe(lm, lintel, N, [(t_lo, t_hi)], "lintel")
    # bay sides (x = +-BAYW/2) and the back wall with the door openings
    Z = V((0, 0, 1))
    for s in (-1, 1):
        x = s * BAYW / 2
        pts = [V((x, yb, 0)), V((x, back_y, 0)), V((x, back_y, BAYH)), V((x, yb, BAYH))]
        G.planar(lm, pts, "wall", (-s, 0, 0), (0, 1, 0), Z, ("bay_side", s))
    holes = R.door_holes("North", origin_u=R.sx / 2 - BAYW / 2)
    o = V((-BAYW / 2, back_y, 0))
    G.grid_rect(lm, o, (1, 0, 0), Z, BAYW, BAYH, [h[:4] for h in holes], "wall", (0, -1, 0), "bay_back")
    door_reveals_and_closets(B, R, "North", o, V((1, 0, 0)), V((0, 1, 0)), holes)

    # tiers: tread out, riser up; the top platform; the drum wall; the entablature ring
    segs = []
    r, z = RF, H0
    for k in range(NT):
        segs.append((r, z, r + TREAD, z, "tread", 1, k))
        segs.append((r + TREAD, z, r + TREAD, z + RISE, "riser", 1, k))
        r, z = r + TREAD, z + RISE
    RT, ZT = r, z
    RW = RD + 1.0
    segs.append((RT, ZT, RW, ZT, "tread", 1, NT))
    E0, E1 = ZD - 1.6, ZD + 0.2
    segs.append((RW, ZT, RW, E0, "drum", 1, 0))
    segs += [(RT - 0.3, E0, RW, E0, "entab", -1, 0),
             (RT - 0.3, E0, RT - 0.3, ZD - 1.35, "entab", 1, 0),
             (RT - 0.3, ZD - 1.35, RT - 0.3, ZD - 1.0, "band", 1, 0),
             (RT - 0.3, ZD - 1.0, RT - 0.3, ZD - 0.4, "entab", 1, 0),
             (RT - 0.3, ZD - 0.4, RD, ZD - 0.4, "entab", 1, 0),
             (RD, ZD - 0.4, RD, E1, "entab", 1, 0)]
    G.lathe(lm, segs, N, [(0.0, 2 * math.pi)], "bowl")

    # peristyle: columns on the top platform (lit per vertex: round, many small faces)
    col_h = E0 - ZT
    rc = RT + 0.9
    for i in range(NCOL):
        a = 2 * math.pi * (i + 0.5) / NCOL
        cx, cy = rc * math.cos(a), rc * math.sin(a)
        column(vx, V((cx, cy, ZT)), col_h, 0.55)

    # coffered dome (inside surface), star holes; plain band; oculus lip; sky disc
    C = V((0, 0, E1))
    phis, phi = [], 0.0
    while phi < math.radians(72):
        phis.append(phi)
        phi += 2 * math.pi * math.cos(phi) / NCOL * 1.05
    plain_from = len(phis)
    phis += [math.radians(78), OC]
    grid = [[C + RD * V((math.cos(p) * math.cos(2 * math.pi * i / NCOL), math.cos(p) * math.sin(2 * math.pi * i / NCOL),
                         math.sin(p))) for i in range(NCOL)] for p in phis]
    import random
    rng = random.Random(seed)
    stars = 0
    for j in range(len(phis) - 1):
        for i in range(NCOL):
            q = [grid[j][i], grid[j][(i + 1) % NCOL], grid[j + 1][(i + 1) % NCOL], grid[j + 1][i]]
            if j >= plain_from - 1:
                dome_face(vault, q, C)
                continue
            stars += coffer(vault, fx, q, C, depth, rng.random() < star_prob, star_size, occ=B["occ"])
    oc_r, oc_z = RD * math.cos(OC), C.z + RD * math.sin(OC)
    lip_top = C.z + RD + 2.5
    G.lathe(vx, [(oc_r, oc_z, oc_r, lip_top, "entab", 1, 0)], 64, [(0.0, 2 * math.pi)], "lip", mode=P.VERTEX)
    sky = [V((oc_r * 1.3 * math.cos(2 * math.pi * i / 48), oc_r * 1.3 * math.sin(2 * math.pi * i / 48), lip_top))
           for i in range(48)]
    fx.poly(sky, "sky", [(0, 0)] * 48, (0, 0, -1), P.UNLIT)

    hidden = [f["id"] for f in R.fixtures if f.get("type") == "Block" and f["id"].startswith(cfg.get("plinthPrefix", "Plinth_"))]
    lights = [dict(kind="area", pos=(0, 0, cfg.get("fillHeight", 20.0)), dir=(0, 0, -1), size=cfg.get("fillSize", 30.0),
                   power=cfg.get("fillPower", 1800.0), colour=(0.93, 0.92, 0.90)),
              dict(kind="area", pos=(0, 0, 0.6), dir=(0, 0, 1), size=cfg.get("bounceSize", 16.0),
                   power=cfg.get("bouncePower", 2600.0), colour=(0.97, 0.90, 0.80)),
              # the concept lights the vault with a fill only it receives: an upward glow from the hall (the sunlit floor,
              # exaggerated) baked in the vault's own pass, so the coffers' downward-facing steps read as lit rims and
              # the upward-facing ones stay dark, without brightening anything else
              dict(kind="area", pos=(0, 0, 2.0), dir=(0, 0, 1), size=cfg.get("vaultSize", 18.0),
                   power=cfg.get("vaultPower", 6000.0), colour=(0.97, 0.90, 0.80), receivers="vault")]
    report = dict(stars=stars, cofferRows=plain_from - 1, tiersTop=ZT, oculus=dict(r=round(oc_r, 3), z=round(oc_z, 3)))
    return dict(lights=lights, sky=True, sun=True, hidden_fixtures=hidden, report=report)


def column(buf, base, h, r, sides=24):
    """Shaft (smooth, rings about every metre) between a square base and capital (2.5 r wide, 0.3 m)."""
    bw = 2.5 * r
    G.box(buf, base + V((0, 0, 0.15)), V((bw, bw, 0.3)), "column", skip=("-z",))
    G.box(buf, base + V((0, 0, h - 0.15)), V((bw, bw, 0.3)), "column", skip=("+z",))
    z0, z1 = 0.3, h - 0.3
    nr = max(2, round((z1 - z0) / 1.0))
    t = P.tile("column")
    for k in range(sides):
        a, b = 2 * math.pi * k / sides, 2 * math.pi * (k + 1) / sides
        for j in range(nr):
            za, zb = z0 + (z1 - z0) * j / nr, z0 + (z1 - z0) * (j + 1) / nr
            pa, pb = V((r * math.cos(a), r * math.sin(a), 0)), V((r * math.cos(b), r * math.sin(b), 0))
            pts = [base + pa + V((0, 0, za)), base + pb + V((0, 0, za)), base + pb + V((0, 0, zb)), base + pa + V((0, 0, zb))]
            ua, ub = a * r / t[0], b * r / t[0]
            uv = [(ua, (base.z + za) / t[1]), (ub, (base.z + za) / t[1]), (ub, (base.z + zb) / t[1]), (ua, (base.z + zb) / t[1])]
            buf.poly(pts, "column", uv, (pa + pb) / 2, P.VERTEX, smooth=True)


def _dome_uv(p, C):
    d = (p - C).normalized()
    t = P.tile("dome")
    return (math.atan2(d.y, d.x) * 24.0 / t[0], math.asin(max(-1, min(1, d.z))) * 24.0 / t[1])


def dome_face(buf, q, C):
    buf.poly(q, "dome", [_dome_uv(p, C) for p in q], C - sum(q, V()) / 4, P.VERTEX)


def _inset(q, t):
    """Corners of quad q moved inward so every edge moves t (in the quad's plane, convex quads)."""
    n = (q[1] - q[0]).cross(q[3] - q[0]).normalized()
    out = []
    for i in range(4):
        p, a, b = q[i], q[i - 1], q[(i + 1) % 4]
        e1, e2 = (p - a).normalized(), (b - p).normalized()
        n1, n2 = n.cross(e1).normalized(), n.cross(e2).normalized()
        c = (q[0] + q[1] + q[2] + q[3]) / 4
        if n1.dot(c - p) < 0:
            n1, n2 = -n1, -n2
        m = n1 + n2
        out.append(p + m * (t / max(0.2, 1 + n1.dot(n2))))
    return out


def coffer(vx, fx, q, C, depth, star, star_size, f1=0.14, f2=0.12, occ=None):
    """Two-step coffer: two sloped rings, each pushed depth/2 away from the hall centre, then the coffer's back face,
    with a tiny emissive square (a star hole) at its centre when `star`. Returns 1 when a star was made.
    The stars are hidden in the bake, so each hole also gets a bake-only plug in `occ`: an open hole is a pinhole
    camera that projects a round sky spot onto the floor and the tiers."""
    size = min((q[1] - q[0]).length, (q[2] - q[1]).length, (q[3] - q[2]).length, (q[0] - q[3]).length)
    rings = [q]
    for f in (f1, f2):
        nxt = _inset(rings[-1], size * f)
        nxt = [p + (p - C).normalized() * depth / 2 for p in nxt]
        rings.append(nxt)
    inward = lambda pts: C - sum(pts, V()) / len(pts)
    for a, b in zip(rings[:-1], rings[1:]):
        for i in range(4):
            face = [a[i], a[(i + 1) % 4], b[(i + 1) % 4], b[i]]
            vx.poly(face, "dome", [_dome_uv(p, C) for p in face], inward(face), P.VERTEX)
    back = rings[-1]
    if not star:
        vx.poly(back, "dome", [_dome_uv(p, C) for p in back], inward(back), P.VERTEX)
        return 0
    c = sum(back, V()) / 4
    sq = [c + (p - c).normalized() * star_size for p in back]
    for i in range(4):
        face = [back[i], back[(i + 1) % 4], sq[(i + 1) % 4], sq[i]]
        vx.poly(face, "dome", [_dome_uv(p, C) for p in face], inward(face), P.VERTEX)
    fx.poly(sq, "star", [(0, 0)] * 4, inward(sq), P.EMISSIVE)
    if occ is not None:
        occ.poly(sq, "band", [(0, 0)] * 4, inward(sq), P.VERTEX)
    return 1


FORMS = {"domeHall": dome_hall, "box": box_room}
