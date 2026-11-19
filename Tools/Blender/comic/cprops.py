"""Props for compiled comic rooms (concept G: pendant lamp, framed desert poster, wall clock; Comic_v4 dropped the
high shelf, pipe run and hanging plant: at most two wall props per room).

Placement rule (presentation layer, no colliders, walkable space unchanged):
  * walls below RELIEF_TOP (2.2 m) carry at most FLAT_RELIEF (2 cm) of relief: posters, boards;
  * deeper wall things (the clock) sit with their bottom at or above HIGH_BOTTOM (3.0 m): above the
    eye of a player at the top of a jump;
  * ceiling things (the lamp) keep their lowest point at or above HANG_BOTTOM (2.75 m; lead rule >= 2.6 m);
  * every door (its nameplate, gate sign, power lamp), window, aperture and fold / cut panel keeps a clear margin;
    walls next to raised doors or ledges keep their whole height clear;
  * rotating rooms (any face may become the floor): only flat things (<= 2 cm) on every face, nothing hanging.
Floor furniture (bench, crates, potted plant, shelf of the concept) is drawn only for level-JSON Block fixtures with a
"look" (place_furniture): the Block is the gameplay collider, the model is fitted inside its box (checked).
"""
import math
import random

from mathutils import Vector

import cgeom as G
import cpalette as P
import cpictures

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
    """ctx: dict from the compiler (walls, height, rotatable, ceiling holes, lamp spot, seed)."""
    rnd = random.Random(ctx["seed"])
    spaces = ctx["spaces"]
    props, hanging = bufs["wallprops"], bufs["props"]
    placed = []
    H = ctx["height"]

    order = sorted(spaces, key=lambda k: -spaces[k].wall.length)
    # 0. the level numeral (Data/Styles/LevelNumerals.json): drawn first, its wall span kept clear of other props
    num = ctx.get("numeral")
    if num and not ctx["rotatable"]:
        sp = spaces[num["wall"]]
        w = numeral_width(num["text"], num["height"])
        numeral(props, sp, num["u"], num["centreY"], num["text"], num["height"])
        sp.block(num["u"] - w / 2, num["u"] + w / 2, 0.0, H)
        placed.append(("numeral", num["wall"]))
    if ctx["rotatable"]:
        # flat only: ONE poster (a landmark: which wall is which after a turn), a clock face painted flat on another
        posters = []
        for k in order:
            if len(posters) == 1:
                break
            u = spaces[k].best(1.3, 1.1, 2.3)
            if u is not None:
                # 2026-11-19: a listed cube hangs its own picture (cpictures), the others keep the desert poster
                if ctx.get("picture"):
                    cpictures.draw(props, spaces[k], u, 1.7, ctx["picture"])
                    ctx["picture_at"] = cpictures.where(spaces[k], u, 1.7, ctx["picture"])
                    placed.append(("picture:" + ctx["picture"], k))
                else:
                    poster(props, spaces[k], u, 1.7, rnd)
                    placed.append(("poster", k))
                spaces[k].block(u - 0.65, u + 0.65, 1.2, 2.2)
                posters.append(k)
        for k in [k for k in order if k not in posters]:
            u = spaces[k].best(0.6, 2.4, 3.1)
            if u is not None:
                clock(props, spaces[k], u, 2.75, depth=0.015)
                placed.append(("clock", k))
                break
        return placed

    # Comic_v4 (user 2026-11-13: closer to the concept): the pendant lamp, then at most two wall props, a framed
    # picture at eye height and a clock high up on another wall. No high shelves, pipe runs or hanging plants.
    # 1. pendant lamp (also the bake's lamp light)
    if ctx.get("lamp"):
        lamp(hanging, ctx["lamp"], H, ctx["lamp_drop"])
        placed.append(("lamp", None))

    # 2. a framed picture at eye height (2 cm relief), only in the rooms listed in ComicPictures.json (2026-11-19: the
    #    picture names a room the player keeps coming back to; the desert poster everywhere made rooms look alike)
    poster_wall = None
    for k in order if ctx.get("picture") else []:
        u = spaces[k].best(1.3, 1.15, 2.25)
        if u is not None:
            cpictures.draw(props, spaces[k], u, 1.7, ctx["picture"])
            ctx["picture_at"] = cpictures.where(spaces[k], u, 1.7, ctx["picture"])
            spaces[k].block(u - 0.65, u + 0.65, 1.15, 2.25)
            placed.append(("picture:" + ctx["picture"], k))
            poster_wall = k
            break

    # 3. wall clock high up on another wall (bottom above HIGH_BOTTOM - 0.25: above the jump eye height)
    if H - HIGH_BOTTOM >= 0.75:
        for k in order[::-1]:
            if k == poster_wall:
                continue
            u = spaces[k].best(0.6, HIGH_BOTTOM - 0.05, HIGH_BOTTOM + 0.6)
            if u is not None:
                clock(props, spaces[k], u, HIGH_BOTTOM + 0.3, depth=0.05)
                spaces[k].block(u - 0.3, u + 0.3, HIGH_BOTTOM - 0.05, HIGH_BOTTOM + 0.6)
                placed.append(("clock", k))
                break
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


# Level numeral glyphs (= ArtLevelNumeral.Glyphs: stroke centre lines on a 4 x 6 grid, cap height 6).
NUMERAL_GLYPHS = {
    "0": [[(1, 0), (3, 0), (4, 1), (4, 5), (3, 6), (1, 6), (0, 5), (0, 1), (1, 0)]],
    "1": [[(1, 5), (2, 6), (2, 0)], [(0.8, 0), (3.2, 0)]],
    "2": [[(0, 5), (1, 6), (3, 6), (4, 5), (4, 4), (0, 0), (4, 0)]],
    "3": [[(0, 5), (1, 6), (3, 6), (4, 5), (4, 4), (3, 3), (4, 2), (4, 1), (3, 0), (1, 0), (0, 1)], [(1.6, 3), (3, 3)]],
    "A": [[(0, 0), (0, 4), (2, 6), (4, 4), (4, 0)], [(0, 2.5), (4, 2.5)]],
    "B": [[(0, 0), (0, 6), (3, 6), (4, 5), (4, 4), (3, 3), (4, 2), (4, 1), (3, 0), (0, 0)], [(0, 3), (3, 3)]],
    "C": [[(4, 5), (3, 6), (1, 6), (0, 5), (0, 1), (1, 0), (3, 0), (4, 1)]],
    "F": [[(4, 6), (0, 6), (0, 0)], [(0, 3), (3, 3)]],
    "T": [[(0, 6), (4, 6)], [(2, 6), (2, 0)]],
}
NUMERAL_STROKE, NUMERAL_ADVANCE, NUMERAL_BOX = 0.15, 0.86, 4.0 / 6.0


def numeral_width(text, h):
    return (len(text) * NUMERAL_ADVANCE - (NUMERAL_ADVANCE - NUMERAL_BOX)) * h


def numeral(buf, sp, uc, vc, text, h, key="frame"):
    """The level's number painted wall-size (2026-11-17: chapter 3 had none; chapters 1-2 have ArtLevelNumeral).
    Flat strokes 6 mm proud, square caps (overlapping joints, one key), centred on (uc, vc), reading left to right."""
    n = -sp.wall.OUT
    hw = NUMERAL_STROKE * h / 2
    x0 = uc - numeral_width(text, h) / 2
    for i, ch in enumerate(text):
        ox = x0 + i * NUMERAL_ADVANCE * h
        for line in NUMERAL_GLYPHS[ch]:
            pts = [(ox + gx / 6.0 * h, vc - h / 2 + gy / 6.0 * h) for (gx, gy) in line]
            for (au, av), (bu, bv) in zip(pts, pts[1:]):
                du, dv = bu - au, bv - av
                ln = math.hypot(du, dv)
                if ln < 1e-6:
                    continue
                tu, tv = du / ln * hw, dv / ln * hw          # half a stroke along the segment (square caps)
                nu, nv = -tv, tu                              # half a stroke across it
                q = [(au - tu + nu, av - tv + nv), (au - tu - nu, av - tv - nv), (bu + tu - nu, bv + tv - nv), (bu + tu + nu, bv + tv + nv)]
                buf.poly([sp.P(u, v, 0.006) for (u, v) in q], key, n)


def _wall_rot(sp):
    """3x3 rotation taking box axes (x along the wall, y into the wall, z up) to the wall's frame."""
    from mathutils import Matrix
    U = sp.wall.U.normalized()
    OUT = sp.wall.OUT.normalized()
    return Matrix((U, OUT, V((0, 0, 1)))).transposed()


# ------------------------------------------------------------------------------------------------ floor furniture

def block_box(f):
    """Room-local (Blender x, y, z) min / max of a Block fixture (JSON: x, y = up, z = north)."""
    c, sz = f["center"], f["size"]
    lo = V((c["x"] - sz["x"] / 2, c["z"] - sz["z"] / 2, c["y"] - sz["y"] / 2))
    hi = V((c["x"] + sz["x"] / 2, c["z"] + sz["z"] / 2, c["y"] + sz["y"] / 2))
    return lo, hi


LOOKS = ("bench", "crates", "plant", "shelf")   # = FixtureLayout.Looks


def place_furniture(fixtures, buf, rotatable, where):
    """Draws every Block with a look; returns their ids. Same rules as FixtureLayout.Validate (raises, naming the
    level / room / fixture): looks only on Blocks, known looks only, none in a rotatable room."""
    out = []
    for f in fixtures:
        look = f.get("look")
        if not look:
            continue
        if f.get("type", "Block") != "Block":
            raise ValueError(f"{where}: fixture {f.get('id')} has a look but is not a Block")
        if look not in LOOKS:
            raise ValueError(f"{where}: fixture {f.get('id')} has unknown look '{look}' ({' | '.join(LOOKS)})")
        if rotatable:
            raise ValueError(f"{where}: fixture {f.get('id')}: no furniture in a rotatable room")
        lo, hi = block_box(f)
        {"bench": bench, "crates": crates, "plant": potted_plant, "shelf": standing_shelf}[look](buf, lo, hi)
        out.append(f["id"])
    return out


def _axes(lo, hi):
    """(long axis vector, short axis vector, long length, short length) of a footprint."""
    sx, sy = hi.x - lo.x, hi.y - lo.y
    if sx >= sy:
        return V((1, 0, 0)), V((0, 1, 0)), sx, sy
    return V((0, 1, 0)), V((1, 0, 0)), sy, sx


def _abs(v):
    return V((abs(v.x), abs(v.y), abs(v.z)))


def bench(buf, lo, hi):
    """Concept G_1 bench: a thick wooden plank on two chunky navy legs, a navy stretcher between them."""
    c = (lo + hi) / 2
    a, b, la, lb = _axes(lo, hi)
    h = hi.z - lo.z
    plank = min(0.08, h * 0.25)
    G.box(buf, V((c.x, c.y, hi.z - plank / 2)), _abs(a) * la + _abs(b) * lb + V((0, 0, plank)), "shelf")
    leg_h = h - plank
    for s in (-1, 1):
        p = c + a * (s * (la / 2 - min(0.3, la * 0.14)))
        G.box(buf, V((p.x, p.y, lo.z + leg_h / 2)), _abs(a) * 0.14 + _abs(b) * (lb - 0.08) + V((0, 0, leg_h)), "frame",
              skip=("+z",))
    G.box(buf, V((c.x, c.y, lo.z + leg_h * 0.45)), _abs(a) * (la - 2 * min(0.3, la * 0.14)) + _abs(b) * 0.05 + V((0, 0, 0.06)),
          "frame")


def _crate(buf, center_bottom, size, height, keys=("crate", "crate_band")):
    cx, cy, z0 = center_bottom
    c = V((cx, cy, z0 + height / 2))
    G.box(buf, c, V((size.x, size.y, height)), keys[0])
    e = 0.008   # bands 8 mm proud (inside the 1 cm furniture tolerance)
    # one band per crate (concept G_1; two read as a stack of planks)
    G.box(buf, V((cx, cy, z0 + height * 0.6)), V((size.x + 2 * e, size.y + 2 * e, 0.07)), keys[1], skip=("+z", "-z"))
    # a lid rim (top) with a slightly inset top board
    G.box(buf, V((cx, cy, z0 + height + 0.004)), V((size.x - 0.12, size.y - 0.12, 0.008)), keys[1], skip=("-z",))


def crates(buf, lo, hi):
    """The "crates" look (name kept: it is level data). Since 2026-11-17 a painted cupboard, not a crate stack: the
    stack was the puzzle box's shape and colour (review item 6). Body in cupboard paint, a wooden top that overhangs,
    two door panels and round-ish knobs on the face toward the room centre, a dark plinth. Inside the Block."""
    c = (lo + hi) / 2
    a, b, la, lb = _axes(lo, hi)
    h = hi.z - lo.z
    plinth, top = 0.08, 0.05
    body_h = h - plinth - top
    G.box(buf, V((c.x, c.y, lo.z + plinth / 2)), _abs(a) * (la - 0.06) + _abs(b) * (lb - 0.06) + V((0, 0, plinth)), "crate_band")
    G.box(buf, V((c.x, c.y, lo.z + plinth + body_h / 2)), _abs(a) * (la - 0.012) + _abs(b) * (lb - 0.012) + V((0, 0, body_h)), "crate",
          skip=("+z",))
    G.box(buf, V((c.x, c.y, hi.z - top / 2)), _abs(a) * la + _abs(b) * lb + V((0, 0, top)), "shelf")
    # the door face: the long side facing the room centre (room origin is the floor centre)
    toward = b if (V((0, 0, 0)) - c).dot(b) > 0 else -b
    face = c + toward * (lb / 2 - 0.006 + 0.004)
    e = 0.008
    doors = 2 if la > 0.9 else 1
    w = (la - 0.16 - (doors - 1) * 0.04) / doors
    for k in range(doors):
        u = -la / 2 + 0.08 + w / 2 + k * (w + 0.04)
        p = face + a * u
        G.box(buf, V((p.x, p.y, lo.z + plinth + body_h / 2)), _abs(a) * w + _abs(toward) * e + V((0, 0, body_h - 0.14)), "crate_band")
        # flat knob: stays within the 1 cm furniture tolerance outside the Block
        knob = p + a * ((w / 2 - 0.08) * (1 if (doors == 1 or k == 0) else -1)) + toward * 0.004
        G.box(buf, V((knob.x, knob.y, lo.z + plinth + body_h * 0.55)), _abs(a) * 0.05 + _abs(toward) * 0.008 + V((0, 0, 0.05)), "frame")


def potted_plant(buf, lo, hi):
    """Concept G_1 / G_2 plant: a teal pot with a navy rim and a bush of four big round leaf clumps (two low side by
    side, one behind and higher, a crown), every vertex inside the box. The clumps are smooth (subdivided spheres)
    and lit by the world key light direction (one clean shade crescent each, no baked blotches); the edge pass inks
    each clump's silhouette where it overlaps another."""
    c = (lo + hi) / 2
    r = min(hi.x - lo.x, hi.y - lo.y) / 2
    h = hi.z - lo.z
    pot_h, pot_r = min(0.5, h * 0.3), r * 0.62
    G.cylinder(buf, V((c.x, c.y, lo.z)), (0, 0, 1), pot_r, pot_h, "pot_teal", segments=32, caps=(False, True),
               smooth=True, cap_key="crate_band")
    G.cylinder(buf, V((c.x, c.y, lo.z + pot_h - 0.07)), (0, 0, 1), pot_r + 0.008, 0.07, "frame", segments=32,
               caps=(False, False), smooth=True)
    top, sq = hi.z, 0.9
    bush_h = top - (lo.z + pot_h)
    rr = r * 0.98
    rb = min(rr * 0.68, bush_h * 0.3)
    # toward the room centre = the side the player sees: two big clumps low in front, one behind, two on top
    toward = V((-c.x, -c.y, 0))
    toward = toward.normalized() if toward.length > 1e-6 else V((0, -1, 0))
    side = V((-toward.y, toward.x, 0))
    z0 = lo.z + pot_h
    blobs = [  # (direction in the footprint (reach scaled to stay inside), centre height, radius, key)
        (toward * 0.55 - side * 0.65, z0 + rb * 0.75, rb, "leaves"),
        (toward * 0.45 + side * 0.75, z0 + rb * 0.85, rb * 0.92, "leaves_b"),
        (-toward * 0.8 + side * 0.1, z0 + bush_h * 0.45, rb * 0.95, "leaves_b"),
        (-side * 0.55 - toward * 0.2, top - rb * 0.95 * sq, rb * 0.95, "leaves"),
        (side * 0.6 + toward * 0.15, top - rb * 0.85 * sq - bush_h * 0.08, rb * 0.85, "leaves_b"),
    ]
    for (d, z, rad, key) in blobs:
        reach = max(0.0, rr - rad)
        off = d.normalized() * min(d.length, 1.0) * reach if d.length > 1e-6 else d
        G.blob(buf, V((c.x + off.x, c.y + off.y, z)), rad, key, squash=sq, subdiv=4, mode=P.WORLD)


def standing_shelf(buf, lo, hi):
    """An open wooden shelf unit (two sides, top, three boards) holding books; navy plinth."""
    c = (lo + hi) / 2
    a, b, la, lb = _axes(lo, hi)
    h = hi.z - lo.z
    t = 0.05
    for s in (-1, 1):
        p = c + a * (s * (la / 2 - t / 2))
        G.box(buf, V((p.x, p.y, lo.z + h / 2)), _abs(a) * t + _abs(b) * lb + V((0, 0, h)), "shelf")
    G.box(buf, V((c.x, c.y, lo.z + 0.05)), _abs(a) * (la - 2 * t) + _abs(b) * (lb - 0.04) + V((0, 0, 0.1)), "frame")
    levels = [0.1 + (h - 0.1 - t) * k / 3 for k in range(1, 4)]
    for z in levels:
        G.box(buf, V((c.x, c.y, lo.z + z + t / 2)), _abs(a) * (la - 2 * t) + _abs(b) * lb + V((0, 0, t)), "shelf")
    # books (2026-11-17: the small crates read as puzzle boxes): a leaning row per board, colours from the posters
    keys = ("poster_sky", "poster_mesa", "board", "poster_sun", "pot_teal")
    rnd = random.Random(int((c.x * 100 + c.y * 37) * 10) & 0xFFFF)
    gap = levels[0] - 0.1
    for k, z in enumerate([0.1] + levels[:-1]):
        z0 = lo.z + z + (t if k else 0.0)
        depth = min(lb * 0.75, 0.24)
        u = -(la - 2 * t) / 2 + 0.04 + (k % 2) * 0.12
        end = (la - 2 * t) / 2 - 0.06 - ((k + 1) % 2) * 0.18
        while u < end:
            bw = rnd.uniform(0.03, 0.06)
            bh = min(gap - 0.06, rnd.uniform(0.18, 0.28))
            p = c + a * (u + bw / 2)
            G.box(buf, V((p.x, p.y, z0 + bh / 2)), _abs(a) * bw + _abs(b) * depth + V((0, 0, bh)), keys[rnd.randrange(len(keys))])
            u += bw + 0.004
