"""SnowInn_v1 parts shared by the room and exterior compilers: tatami / coffer patterns, shoji panels, hip roofs with
rounded snow lips, stone lanterns, pines, snow mounds, rocks, the hearth, the hanging lamp, cushions.
Blender coordinates (x East, y North, z up), metres. ArtBible/Chapter6_SnowInn_Direction.md §4.
"""
import math
import random

from mathutils import Matrix, Vector

import igeom as G

V = Vector
MAT, HERI = 0.9, 0.025         # tatami short side, border cloth width (review r1 P0-6: halved)


# ------------------------------------------------------------------------------------------------ floor / ceiling paint

def tatami_layout(w, d):
    """Mats (x0, x1, y0, y1, along_x) for a w x d floor centred on 0: 1.8 m blocks whose two mats alternate
    orientation (reads as tatami, not brickwork); the leftover border is wood."""
    nx, ny = int(w // 1.8 + 1e-6), int(d // 1.8 + 1e-6)
    x0, y0 = -nx * 0.9, -ny * 0.9
    mats = []
    for i in range(nx):
        for j in range(ny):
            bx, by = x0 + i * 1.8, y0 + j * 1.8
            along_x = (i + j) % 2 == 0
            for k in range(2):
                if along_x:
                    mats.append((bx, bx + 1.8, by + k * 0.9, by + (k + 1) * 0.9, True))
                else:
                    mats.append((bx + k * 0.9, bx + (k + 1) * 0.9, by, by + 1.8, False))
    return mats, (x0, -x0, y0, -y0)


def tatami_key(mats, bounds):
    """key(x, y) for a floor point: heri on a mat's long edges, tatami inside, wood outside the mat area."""
    def key(x, y):
        for (a, b, c, e, along_x) in mats:
            if a <= x <= b and c <= y <= e:
                if along_x and (y - c < HERI or e - y < HERI):
                    return "heri"
                if not along_x and (x - a < HERI or b - x < HERI):
                    return "heri"
                return "tatami"
        return "wood_l"
    return key


def tatami_cuts(mats):
    xs, ys = set(), set()
    for (a, b, c, e, along_x) in mats:
        xs.update((a, b))
        ys.update((c, e))
        if along_x:
            ys.update((c + HERI, e - HERI))
        else:
            xs.update((a + HERI, b - HERI))
    return xs, ys


def coffer_key(cell=0.9, bar=0.07):
    def key(u, v):
        fu, fv = (u % cell), (v % cell)
        if fu < bar / 2 or fu > cell - bar / 2 or fv < bar / 2 or fv > cell - bar / 2:
            return "wood_m"
        return "coffer"
    return key


def coffer_cuts(length, cell=0.9, bar=0.07):
    cuts = set()
    n = int(length / cell) + 2
    for i in range(n):
        c = i * cell
        cuts.update((c - bar / 2, c + bar / 2))
    return cuts


# ------------------------------------------------------------------------------------------------ shoji

def shoji(buf, origin, U, Vv, ulen, vlen, normal, paper="paper", cell_u=0.36, cell_v=0.42, bar=0.025, frame=0.045,
          proud=0.0):
    """A shoji panel in a plane: paper rectangle + kumiko lattice + frame drawn as thin quads `proud` in front
    (proud 0: lattice painted into the paper plane, for faces that must stay flat)."""
    origin, U, Vv, N = V(origin), V(U), V(Vv), V(normal).normalized()
    lift = N * max(proud, 0.0)

    def key(u, v):
        if u < frame or u > ulen - frame or v < frame or v > vlen - frame:
            return "lattice"
        iu, iv = (u - frame), (v - frame)
        nu = max(1, round((ulen - 2 * frame) / cell_u))
        nv = max(1, round((vlen - 2 * frame) / cell_v))
        su, sv = (ulen - 2 * frame) / nu, (vlen - 2 * frame) / nv
        if abs((iu + bar / 2) % su) < bar or abs((iv + bar / 2) % sv) < bar:
            return "lattice"
        return paper

    nu = max(1, round((ulen - 2 * frame) / cell_u))
    nv = max(1, round((vlen - 2 * frame) / cell_v))
    su, sv = (ulen - 2 * frame) / nu, (vlen - 2 * frame) / nv
    ucuts = {frame, ulen - frame} | {frame + i * su + s for i in range(1, nu) for s in (-bar / 2, bar / 2)}
    vcuts = {frame, vlen - frame} | {frame + i * sv + s for i in range(1, nv) for s in (-bar / 2, bar / 2)}
    G.grid(buf, origin + lift, U, Vv, ulen, vlen, [], key, N, ucuts, vcuts)
    if proud > 0.0:      # the panel's edges, so it reads as a separate board
        G.reveal(buf, origin, U, Vv, N, (0, ulen, 0, vlen), proud, "lattice")


# ------------------------------------------------------------------------------------------------ roofs and snow

def hip_roof(buf, center, w, d, h, overhang=1.0, eave=0.3, lip=0.35, snow="snow", edge="roof_edge", slab=0.42):
    """Hip roof: dark eave band, a thick snow slab (review r1 P1-7: 0.35-0.5 m, seen from the ground), the snow lid on
    top of it, and rounded lips that droop over the eave band on every side."""
    cx, cy, cz = center
    W2, D2 = w / 2 + overhang, d / 2 + overhang
    G.box(buf, (cx, cy, cz + eave / 2), (2 * W2, 2 * D2, eave), edge)
    z = cz + eave
    G.box(buf, (cx, cy, z + slab / 2), (2 * W2 - 0.04, 2 * D2 - 0.04, slab), snow, skip=("-z",))
    z += slab
    r = max(W2 - D2, 0.0)
    v = [V((cx - W2, cy - D2, z)), V((cx + W2, cy - D2, z)), V((cx + W2, cy + D2, z)), V((cx - W2, cy + D2, z)),
         V((cx - r, cy, z + h)), V((cx + r, cy, z + h))]
    buf.poly([v[0], v[1], v[5], v[4]], snow, (0, -1, 1))
    buf.poly([v[2], v[3], v[4], v[5]], snow, (0, 1, 1))
    buf.poly([v[1], v[2], v[5]], snow, (1, 0, 1))
    buf.poly([v[3], v[0], v[4]], snow, (-1, 0, 1))
    zl = z - lip * 0.62          # the lip's bottom hangs ~0.2 m below the slab's base, over the dark eave band
    G.lip(buf, (cx - W2, cy - D2, zl), (cx + W2, cy - D2, zl), lip, snow, out=(0, -1, 0))
    G.lip(buf, (cx + W2, cy + D2, zl), (cx - W2, cy + D2, zl), lip, snow, out=(0, 1, 0))
    G.lip(buf, (cx + W2, cy - D2, zl), (cx + W2, cy + D2, zl), lip, snow, out=(1, 0, 0))
    G.lip(buf, (cx - W2, cy + D2, zl), (cx - W2, cy - D2, zl), lip, snow, out=(-1, 0, 0))


def snow_cap(buf, center, sx, sy, thick=0.14, lip=None):
    """Snow lying on a flat top (sx x sy), with soft rounded edges."""
    cx, cy, cz = center
    G.box(buf, (cx, cy, cz + thick / 2), (sx, sy, thick), "snow", skip=("-z",))
    r = lip if lip is not None else thick * 0.55
    z = cz + thick - r * 0.9
    G.lip(buf, (cx - sx / 2, cy - sy / 2, z), (cx + sx / 2, cy - sy / 2, z), r, "snow", out=(0, -1, 0))
    G.lip(buf, (cx + sx / 2, cy + sy / 2, z), (cx - sx / 2, cy + sy / 2, z), r, "snow", out=(0, 1, 0))


# ------------------------------------------------------------------------------------------------ props

def stone_lantern(buf, base, rng, h=1.8, lit=True):
    """Tōrō: footing, post, platform, an OPEN firebox (four corner posts under the cap, review r1 P0-2: the light was shut
    in a closed box) with a small glowing flame, wide cap with a snow mound, finial. Returns the bake light positions:
    one just inside each opening, so the light reaches the snow on all four sides (callers add ~50 W each)."""
    x, y, z = base
    G.box(buf, (x, y, z + 0.08), (0.62, 0.62, 0.16), "stone_d", skip=("-z",))
    G.cyl(buf, (x, y, z + 0.16 + 0.35), 0.11, 0.7, "stone", segs=8)
    G.box(buf, (x, y, z + 0.93), (0.56, 0.56, 0.16), "stone_d")
    for sx, sy in ((1, 1), (1, -1), (-1, 1), (-1, -1)):      # corner posts of the firebox
        G.box(buf, (x + sx * 0.15, y + sy * 0.15, z + 1.2), (0.07, 0.07, 0.38), "stone")
    G.box(buf, (x, y, z + 1.37), (0.38, 0.38, 0.04), "stone")
    G.box(buf, (x, y, z + 1.07), (0.12, 0.12, 0.12) if lit else (0.1, 0.1, 0.08), "amber" if lit else "black")
    cap_z = z + 1.39
    G.cone(buf, (x, y, cap_z), 0.5, 0.26, "stone_d", segs=6, top_r=0.08, rot=0.26, bottom=True)
    G.blob(buf, (x, y, cap_z + 0.12), (0.46, 0.46, 0.2), "snow", rng, subdiv=1)
    G.cone(buf, (x, y, cap_z + 0.26), 0.07, 0.16, "stone", segs=6)
    if not lit:
        return []
    return [(x + sx * 0.13, y + sy * 0.13, z + 1.2) for sx, sy in ((1, 0), (-1, 0), (0, 1), (0, -1))]


def pine(buf, base, h, rng, trunk_w=0.22):
    """Low-poly pine: trunk + three needle tiers each with a snow hat (ArtBible §4)."""
    x, y, z = base
    G.box(buf, (x, y, z + h * 0.16), (trunk_w, trunk_w, h * 0.32), "bark")
    for i, (r, t) in enumerate(((0.36, 0.18), (0.28, 0.42), (0.19, 0.64))):
        zb = z + h * t
        rot = i * 0.5 + rng.uniform(0, 0.4)
        G.cone(buf, (x, y, zb), h * r, h * 0.34, "needle", segs=6, rot=rot, bottom=True)
        G.cone(buf, (x, y, zb + h * 0.15), h * r * 0.6, h * 0.19, "snow", segs=6, rot=rot, bottom=True)


def rock(buf, center, size, rng, snow=True):
    cx, cy, cz = center
    G.blob(buf, (cx, cy, cz), (size[0] / 2, size[1] / 2, size[2]), "stone", rng, subdiv=1)
    if snow:
        G.blob(buf, (cx, cy, cz + size[2] * 0.55), (size[0] * 0.42, size[1] * 0.42, size[2] * 0.5), "snow", rng, subdiv=1)


def mound(buf, center, r, rng, height=0.45):
    G.blob(buf, center, (r, r * rng.uniform(0.7, 1.0), r * height), "snow", rng, subdiv=1)


def irori(buf, center, rng, z=0.0):
    """Sunken hearth flush with the floor (no step: gameplay has no collider here): wood rim, ash bed, coals half buried
    in low ash drifts (review r1 P1-6: ash between the coals, embers dimmer)."""
    x, y = center
    s = 1.5
    G.grid(buf, (x - s / 2, y - s / 2, z + 0.002), V((1, 0, 0)), V((0, 1, 0)), s, s, [],
           lambda u, v: "wood" if min(u, v, s - u, s - v) < 0.14 else "ash", (0, 0, 1), {0.14, s - 0.14}, {0.14, s - 0.14})
    for i in range(7):
        G.box(buf, (x + rng.uniform(-0.25, 0.25), y + rng.uniform(-0.25, 0.25), z + 0.025),
              (0.12, 0.08, 0.04), "ember", rot=Matrix.Rotation(rng.uniform(0, 3), 3, "Z"), skip=("-z",))
    for i in range(9):                 # ash drifts round and between the coals
        a = rng.uniform(0, 6.283)
        rr = rng.uniform(0.12, 0.5)
        G.blob(buf, (x + rr * math.cos(a), y + rr * math.sin(a), z + 0.0), (rng.uniform(0.1, 0.18), rng.uniform(0.08, 0.14),
               rng.uniform(0.03, 0.05)), "ash_l", rng, subdiv=1)
    return V((x, y, z))


def kettle(buf, center, top):
    x, y, z = center
    G.box(buf, (x, y, (z + 0.75 + top) / 2), (0.035, 0.035, top - z - 0.75), "wood")
    G.box(buf, (x, y, z + 0.82), (0.32, 0.05, 0.05), "wood")
    G.cyl(buf, (x, y, z + 0.58), 0.19, 0.26, "navy", segs=10)
    G.cyl(buf, (x, y, z + 0.73), 0.07, 0.05, "navy", segs=8)


def zabuton(buf, center, rot=0.0):
    """Zabuton (review r1 P1-6): a soft cushion - bevelled base, a domed top inset from the edge, a centre tuft; brighter
    indigo so it reads against the tatami."""
    x, y, z = center
    m = Matrix.Rotation(rot, 3, "Z")
    G.box(buf, (x, y, z + 0.035), (0.66, 0.7, 0.07), "indigo_l", rot=m, skip=("-z",))
    G.box(buf, (x, y, z + 0.075), (0.6, 0.64, 0.03), "indigo_l", rot=m, skip=("-z",))
    G.blob(buf, (x, y, z + 0.08), (0.27, 0.29, 0.045), "indigo_l",
           random.Random(round(x * 97 + y * 13)), subdiv=2, rot=rot)
    G.box(buf, (x, y, z + 0.128), (0.05, 0.05, 0.015), "indigo", rot=m, skip=("-z",))


def andon(buf, center, cord_top=None, size=0.62, height=0.55):
    """Hanging square lamp: wood frame + amber paper sides (emissive) + a cord to the ceiling."""
    x, y, z = center
    s, h = size / 2, height / 2
    for sx in (-1, 1):
        for sy in (-1, 1):
            G.box(buf, (x + sx * s, y + sy * s, z), (0.04, 0.04, height + 0.04), "wood")
    for sz in (-1, 1):
        G.box(buf, (x, y + s, z + sz * h), (size, 0.04, 0.04), "wood")
        G.box(buf, (x, y - s, z + sz * h), (size, 0.04, 0.04), "wood")
        G.box(buf, (x + s, y, z + sz * h), (0.04, size, 0.04), "wood")
        G.box(buf, (x - s, y, z + sz * h), (0.04, size, 0.04), "wood")
    G.box(buf, (x, y, z), (size - 0.02, size - 0.02, height - 0.04), "amber")
    if cord_top is not None:
        G.box(buf, (x, y, (z + h + cord_top) / 2), (0.025, 0.025, cord_top - z - h), "wood")


def scroll(buf, origin, U, N, height=1.5, width=0.62):
    """Hanging scroll on a wall (review r2 P2): ivory paper on a narrow wood-brown mount, dark rods at top and bottom
    with end knobs, a faint ink stroke (origin = top centre on the wall face)."""
    o, U, N = V(origin), V(U).normalized(), V(N).normalized()
    up = V((0, 0, 1))
    buf.quad(o + N * 0.012 - U * (width / 2) - up * height, U * width, up * height, "wood_l", N)
    buf.quad(o + N * 0.016 - U * (width / 2 - 0.05) - up * (height - 0.12), U * (width - 0.1), up * (height - 0.26), "scroll", N)
    buf.quad(o + N * 0.018 - U * 0.03 - up * (height * 0.62), U * 0.06, up * (height * 0.36), "ink", N)
    along_x = abs(U.x) > 0.5
    for zz in (0.0, height):
        G.box(buf, o + N * 0.022 - up * zz, (width + 0.12 if along_x else 0.035, 0.035 if along_x else width + 0.12, 0.035), "black")


# ------------------------------------------------------------------------------------------------ stage-1 proxies

_DRESSING_PALETTE = {
    "proxy_hinoki_bench": "hinoki", "proxy_low_wash_pair": "hinoki_d", "proxy_wall_wash_panels": "stone_l",
    "proxy_hinoki_rack": "hinoki", "proxy_low_baskets": "hinoki_d", "proxy_luggage_group": "wood_m",
    "proxy_low_chest": "wood_m", "proxy_small_vase": "stone_l", "proxy_wall_hanging": "indigo",
}


def room_dressing_proxies(buf, entries):
    """Box proxies only. Scene authoring stays Unity XYZ; convert to Blender East/North/up here."""
    ids = set()
    for item in entries:
        identifier = item["id"]
        if identifier in ids:
            raise ValueError(f"Duplicate room proxy {identifier}")
        ids.add(identifier)
        o,s = item["position"],item["size"]
        w,d,h = [float(s[a]) for a in "xzy"]
        if min(w,d,h) <= 0:
            raise ValueError(f"Non-positive room proxy dimensions: {identifier}")
        angle = -math.radians(float(item.get("yaw", 0)))
        transform = Matrix.Rotation(angle,3,"Z")
        origin = V((o["x"],o["z"],o["y"]))

        def put(x,y,z,width,depth,height,key,skip=()):
            center = origin + transform @ V((x,y,z))
            G.box(buf,center,(width,depth,height),key,rot=transform,skip=skip)

        family=item["fn"]
        if family == "proxy_static_bath":
            # South basin: four slab sides, an unlit-by-itself water sample, no mechanical hardware.
            rim=.16
            for sign in (-1, 1):
                put(0,sign*(d-rim)/2,h/2,w,rim,h,"coping",skip=("-z",))
                put(sign*(w-rim)/2,0,h/2,rim,d-2*rim,h,"bath_stone",skip=("-z",))
            o = origin+transform@V((-w/2+rim,-d/2+rim,h-.15))
            buf.quad(o,transform@V((w-2*rim,0,0)),transform@V((0,d-2*rim,0)),"water")
        elif family == "proxy_wood_soaking_tub":
            rim=.12
            for sign in (-1,1):
                put(0,sign*(d-rim)/2,h/2,w,rim,h,"hinoki",skip=("-z",))
                put(sign*(w-rim)/2,0,h/2,rim,d-2*rim,h,"hinoki_d",skip=("-z",))
                put(0,sign*(d-.035)/2,h*.69,w,.045,.045,"wood")
            q = origin+transform@V((-w/2+rim,-d/2+rim,h-.14))
            buf.quad(q,transform@V((w-2*rim,0,0)),transform@V((0,d-2*rim,0)),"water")
        elif family == "proxy_frosted_clerestory":
            # Closed visual insert only: no change to the existing room wall or collision.
            put(0,0,h/2,w,d,h,"wood")
            put(0,-d*.54,h/2,w-.14,.018,h-.12,"ice")
            for m in (-1,0,1):
                put(m*w*.24,-d*.66,h/2,.028,.024,h-.12,"wood")
        elif family == "proxy_west_hanging":
            put(0,0,h/2,w,d,h,"indigo")
            put(.022,0,h-.04,.033,d+.07,.044,"wood")
        elif family == "proxy_zabuton":
            put(0,0,h*.47,w,d,h*.94,"indigo_l",skip=("-z",))
            put(0,0,h*.82,w*.93,d*.90,h*.28,"indigo",skip=("-z",))
        elif family in ("proxy_low_wash_pair","proxy_luggage_group"):
            mat=_DRESSING_PALETTE[family]
            put(-w*.255,0,h/2,w*.475,d,h,mat,skip=("-z",))
            put(w*.255,d*.09,h*.37,w*.43,d*.79,h*.74,mat,skip=("-z",))
        else:
            put(0,0,h/2,w,d,h,_DRESSING_PALETTE[family],skip=("-z",) if origin.z==0 else ())
