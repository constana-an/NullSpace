"""School exterior compiler (chapter 4, School_v1, P4): everything outside the level's rooms, so views out of windows
and the open galleries read as a school: the courtyard (paving, planted beds, flag platform, table-tennis tables,
notice boards), the north wing round the level's north-wing rooms, dressing on the teaching block's courtyard front
(slab bands, rainwater pipes, roof parapet), the bridge's columns and expansion joint, the playground (oval track,
pitch, ball court), a perimeter wall, trees, distant housing and the sky.

  Blender -b --factory-startup -P Tools/Blender/school/compile_school_exterior.py -- <level.json> [--samples 1024]
        (writes Assets/_Project/Art/CompiledSchool/<levelId>/Exterior/{Exterior.fbx, Light.exr, manifest.json})

Level space (Blender x = Unity x, Blender y = Unity z, Blender z = Unity y). Same vertex layout as the rooms
(sgeom.py). Three kinds of surface:
  baked (mode 0)   the near ground and the massing: Cycles bake with the level sun, sky and every room as a solid
                   occluder box (so the teaching block's shadow falls across the courtyard)
  vertex (mode 4)  fine near parts (window bars, joint lines, pipes, kerbs, hedges, tables, the flag pole): light
                   baked per vertex, as the rooms' furniture
  unlit (mode 2)   far ground, playground, wall, street trees, housing, sky dome: the tint carries a simple sun term
Nothing is placed inside any room's box (walls included): checked, raises. The north-wing massing is cut around the
real rooms of the north wing (N3G, N301, N302) and the bridge (BR3). Only this file changes the exterior's hash:
exterior-only tints live here (rgbk), not in spalette.py, which is hashed into all 41 rooms.
"""
import json
import math
import os
import random
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "../../.."))
sys.path.insert(0, HERE)

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

import compile_school_room as C  # noqa: E402
import sfurniture as F  # noqa: E402
import sgeom as G  # noqa: E402
import smodels as M  # noqa: E402
import shash as H  # noqa: E402
import slayout as L  # noqa: E402
import spalette as P  # noqa: E402

V = Vector
GROUND_Y = -0.15
SKY_R = 450.0


def ext_script_version():
    return H.script_version(H.EXTERIOR_SCRIPTS)


def ext_hash(level_json):
    return H.input_hash(level_json, "Exterior")


def boxes_of(level):
    """Outer boxes (lo, hi) of every room, Blender level space. Exterior cells (the playground) are open ground, not
    building: they are left out (no ground hole, no tree / dressing clearance, no occluder)."""
    out = []
    for r in level["rooms"]:
        if str(r.get("type", "Room")).lower() == "exterior":
            continue
        o = L.Room(level, r)
        p = V(o.pos)
        out.append((o.id, p - V((o.hx + o.t, o.hy + o.t, o.t)), p + V((o.hx + o.t, o.hy + o.t, o.H + o.t))))
    return out


def fake_lit(key, normal, sun_to):
    """Unlit surfaces: tint x (sky + sun N.L), back to sRGB for the vertex colour."""
    n = V(normal).normalized()
    k = 0.62 + 0.18 * max(0.0, n.z) + 0.75 * max(0.0, n.dot(sun_to))
    lin = [c * k for c in P.lin(P.tint(key))]
    srgb = tuple(min(1.0, (c * 12.92) if c <= 0.0031308 else 1.055 * c ** (1 / 2.4) - 0.055) for c in lin)
    return ("rgb", srgb, P.tex(key))


class Unlit:
    """Wraps a Buf: every face gets a fake-lit tint and mode UNLIT."""

    def __init__(self, buf, sun_to):
        self.buf, self.sun_to = buf, sun_to

    def box(self, center, size, key, skip=()):
        c, h = V(center), V(size) / 2
        for n in ((1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)):
            name = ("+" if sum(n) > 0 else "-") + "xyz"[[abs(x) for x in n].index(1)]
            if name in skip:
                continue
            G.box(self.buf, center, size, fake_lit(key, n, self.sun_to), mode=P.UNLIT,
                  skip=tuple(s for s in ("+x", "-x", "+y", "-y", "+z", "-z") if s != name))

    def quad(self, o, a, b, key, normal):
        self.buf.quad(o, a, b, fake_lit(key, normal, self.sun_to), normal, mode=P.UNLIT)


def relight(tmp, far, sun_to):
    """Moves the faces of a scratch Buf into the far buffer, each tinted by its own sun term (unlit)."""
    for fi, face in enumerate(tmp.faces):
        pts = [tmp.verts[i] for i in face]
        n = V((0, 0, 0))
        for k in range(1, len(pts) - 1):
            n += (pts[k] - pts[0]).cross(pts[k + 1] - pts[0])
        if n.length < 1e-12:
            continue
        far.poly(pts, fake_lit(tmp.keys[fi], n, sun_to), n, P.UNLIT)


def tree(far, sun_to, x, z, rng):
    """A street tree, unlit: the sun term is taken from a normal bent halfway to the zenith, so a crown is one soft
    mass (lit side, shaded side) and not a set of facets."""
    tmp = G.Buf("tree")
    tree_into(tmp, x, z, rng, detail=1)
    for fi, face in enumerate(tmp.faces):
        pts = [tmp.verts[i] for i in face]
        n = V((0, 0, 0))
        for k in range(1, len(pts) - 1):
            n += (pts[k] - pts[0]).cross(pts[k + 1] - pts[0])
        if n.length < 1e-12:
            continue
        far.poly(pts, fake_lit(tmp.keys[fi], n.normalized() * 0.45 + V((0, 0, 0.55)), sun_to), n, P.UNLIT)


def rgbk(hexs, tex=P.FLAT):
    """A palette key local to the exterior (spalette.py is hashed into every room: not touched for exterior tints)."""
    return ("rgb", P.srgb(hexs), tex)


TERRA = rgbk("#A88E7C", P.TEX["FacadeTile"])    # muted terracotta tile (not the gameplay signal red)
GLASS = rgbk("#86BCC4")                           # blue-green glass
JOINT = rgbk("#A4A8A3")                           # tile joint / drip lines
PAVE_A = rgbk("#C9C4B8", P.TEX["Terrazzo"])
PAVE_B = rgbk("#BDB7AB", P.TEX["Terrazzo"])
GROUND_NEAR = rgbk("#6E6A64")                     # cement yard, baked: in full sun it must stay a mid grey
GROUND_FAR = rgbk("#B8B4AC")                      # the same yard past the baked square (unlit sun term is weaker)
HEDGE = rgbk("#86A85C")
HEDGE_TOP = rgbk("#9BBB6A")
DOOR_DARK = rgbk("#5E3F2A")
SHED = rgbk("#8FA3A0")
MOTTO = rgbk("#4A2A1E")                           # the motto's deep brown-red, as indoors (never the signal red)
INK = rgbk("#3F4A46")
LOW_BLOCKS = [rgbk(h) for h in ("#C9C2B4", "#BDB6AA", "#D2CABC", "#B8B0A2")]
PATH = rgbk("#A29D93")
KERB = rgbk("#D6D2C8")
CONCRETE = rgbk("#BEBAAF")
POLE = rgbk("#DCDEDC")
COURT = rgbk("#4F8A72")
BOARD_ROOF = rgbk("#4E7268")
SHEETS = [rgbk(h) for h in ("#F1E9D2", "#DCE8F0", "#F3DDBF", "#E3EEDD", "#F6F3EA")]
COURTYARD = (-4.25, 29.75, 7.75, 19.75)          # x0, x1, y0, y1 between the two blocks


def clear_of(rooms, lo, hi, eps=0.02):
    """True when the box lo..hi does not reach into any room's outer box."""
    for (_, rl, rh) in rooms:
        if all(lo[i] < rh[i] - eps and hi[i] > rl[i] + eps for i in range(3)):
            return False
    return True


def bx(buf, lo, hi, key, rooms=None, **kw):
    lo, hi = V(lo), V(hi)
    if rooms is not None and not clear_of(rooms, lo, hi):
        return False
    G.box(buf, (lo + hi) / 2, hi - lo, key, **kw)
    return True


def move(tmp, dst, mode):
    """Moves the faces of a scratch Buf into another buffer with one surface mode."""
    for fi, face in enumerate(tmp.faces):
        dst.poly([tmp.verts[i] for i in face], tmp.keys[fi], None, mode, tmp.uvax[fi], tmp.smooth[fi])


def ground(near, far, rooms, sun_to):
    """Near ground (baked): x [-40, 70], z [-34, 64] minus room footprints at ground level; two-tone paving slabs in
    the courtyard, a path along the south front. Far ground (unlit) out to 400 m."""
    x0, x1, y0, y1 = -40.0, 70.0, -34.0, 64.0
    holes = []
    for (_, lo, hi) in rooms:
        if lo.z < 1.0:
            holes.append((lo.x - x0, hi.x - x0, lo.y - y0, hi.y - y0))
    cx0, cx1, cy0, cy1 = COURTYARD
    cuts_u = [u for h in holes for u in h[:2]] + [x * 5.0 - x0 for x in range(-7, 14)] + \
             [cx0 + 2.0 * i - x0 for i in range(18)]
    cuts_v = [v for h in holes for v in h[2:]] + [z * 5.0 - y0 for z in range(-6, 13)] + \
             [cy0 + 2.0 * i - y0 for i in range(7)] + [-9.0 - y0, -4.25 - y0]

    def key(u, v):
        x, z = u + x0, v + y0
        if cx0 < x < cx1 and cy0 < z < cy1:
            return PAVE_A if (int((x - cx0) // 2.0) + int((z - cy0) // 2.0)) % 2 == 0 else PAVE_B
        if -10.0 < x < 45.0 and -9.0 < z < -4.25:
            return PATH
        return GROUND_NEAR
    # overlapping holes would leave a cell twice cut: grid() drops any cell whose centre is in any hole
    G.grid(near, (x0, y0, GROUND_Y), (1, 0, 0), (0, 1, 0), x1 - x0, y1 - y0, holes, key, (0, 0, 1),
           ucuts=cuts_u, vcuts=cuts_v)
    U = Unlit(far, sun_to)
    R = 400.0
    for (a0, a1, b0, b1) in ((-R, x0, -R, R), (x1, R, -R, R), (x0, x1, -R, y0), (x0, x1, y1, R)):
        U.quad((a0, b0, GROUND_Y - 0.02), (a1 - a0, 0, 0), (0, b1 - b0, 0), GROUND_FAR, (0, 0, 1))


def stadium(cx, cy, a, r, n=14):
    """Outline of a running-track shape: two straights of half-length a, two half circles of radius r."""
    pts = []
    for k in range(n + 1):
        t = -math.pi / 2 + math.pi * k / n
        pts.append((cx + a + r * math.cos(t), cy + r * math.sin(t)))
    for k in range(n + 1):
        t = math.pi / 2 + math.pi * k / n
        pts.append((cx - a + r * math.cos(t), cy + r * math.sin(t)))
    return pts


YARD_COURT = (53.0, 68.0, -35.0, -11.0)
YARD_HEDGE = (-44.15, 74.15, -9.6, -9.01, (34.25, 37.75))     # x0, x1, y0, y1 (Blender y = Unity z), porch gap
RAIL = rgbk("#3E4A44")                                          # painted steel railing


def front_hedge(fine):
    """The playground's north edge (gen_c4_school.yard_room Yard_Fence_*: 1.8 m tall, 0.6 m deep): a kerb, a low
    clipped hedge on the playground side and a steel railing behind it (see-through, too tall to climb), open in front
    of the porch doorway."""
    x0, x1, y0, y1, (ga, gb) = YARD_HEDGE
    rail_y = y1 - 0.1
    for (xa, xb) in ((x0, ga), (gb, x1)):
        M.rbox(fine, M.Xf(), (xa, y0 - 0.05, GROUND_Y), (xb, y1 + 0.05, GROUND_Y + 0.2), KERB, r=0.015,
               cell=(2.0, None, None), skip=("-z",))
        M.rbox(fine, M.Xf(), (xa + 0.05, y0, GROUND_Y + 0.2), (xb - 0.05, y0 + 0.4, GROUND_Y + 0.9), HEDGE, r=0.07, seg=2,
               cell=(1.4, None, None), skip=("-z",), keys={"+z": HEDGE_TOP})
        n_posts = max(1, int(round((xb - xa) / 2.5)))
        for k in range(n_posts + 1):
            px = xa + 0.05 + (xb - xa - 0.1) * k / n_posts
            M.rbox(fine, M.Xf(), (px - 0.03, rail_y - 0.03, GROUND_Y + 0.2), (px + 0.03, rail_y + 0.03, GROUND_Y + 1.8),
                   RAIL, r=0.0, skip=("-z",))
        for z in (0.32, 1.7):
            M.rbox(fine, M.Xf(), (xa + 0.05, rail_y - 0.02, GROUND_Y + z), (xb - 0.05, rail_y + 0.02, GROUND_Y + z + 0.04),
                   RAIL, r=0.0, cell=(5.0, None, None))
        n_bars = int((xb - xa - 0.1) / 0.15)
        for k in range(1, n_bars):
            px = xa + 0.05 + k * (xb - xa - 0.1) / n_bars
            M.rbox(fine, M.Xf(), (px - 0.009, rail_y - 0.009, GROUND_Y + 0.36), (px + 0.009, rail_y + 0.009, GROUND_Y + 1.78),
                   RAIL, r=0.0, skip=("-z", "+z"))


def playground(far, sun_to):
    """South of the school: an oval red track (5 lanes) round a grass field with pitch lines and two goals, a ball
    court with hoops to the east. Unlit (open ground in full sun)."""
    U = Unlit(far, sun_to)
    up = (0, 0, 1)
    cx, cy, a = 19.0, -22.5, 21.0

    def flat(pts, z, key):
        far.poly([(x, y, GROUND_Y + z) for (x, y) in pts], fake_lit(key, up, sun_to), up, P.UNLIT)

    def ring(r0, r1, z, key):
        o, i = stadium(cx, cy, a, r1), stadium(cx, cy, a, r0)
        for k in range(len(o)):
            j = (k + 1) % len(o)
            flat([i[k], o[k], o[j], i[j]], z, key)
    r_in, lane = 6.2, 0.95
    ring(r_in, r_in + 5 * lane, 0.03, "track")
    for k in range(6):
        ring(r_in + k * lane - 0.03, r_in + k * lane + 0.03, 0.06, "lane")
    flat(stadium(cx, cy, a, r_in - 0.03), 0.03, "grass")
    # pitch lines: touch lines, half-way line, centre circle, two goals
    w, h = 17.5, 5.0
    for (x0_, y0_, sx, sy) in ((cx - w, cy - h, 2 * w, 0.08), (cx - w, cy + h - 0.08, 2 * w, 0.08), (cx - w, cy - h, 0.08, 2 * h),
                               (cx + w - 0.08, cy - h, 0.08, 2 * h), (cx - 0.04, cy - h, 0.08, 2 * h)):
        U.quad((x0_, y0_, GROUND_Y + 0.06), (sx, 0, 0), (0, sy, 0), "lane", up)
    n = 20
    for k in range(n):
        t0, t1 = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n
        flat([(cx + 1.8 * math.cos(t0), cy + 1.8 * math.sin(t0)), (cx + 1.88 * math.cos(t0), cy + 1.88 * math.sin(t0)),
              (cx + 1.88 * math.cos(t1), cy + 1.88 * math.sin(t1)), (cx + 1.8 * math.cos(t1), cy + 1.8 * math.sin(t1))], 0.06, "lane")
    tmp = G.Buf("goals")
    for s_ in (-1, 1):
        gx = cx + s_ * w
        M.tube(tmp, M.Xf((gx, cy, GROUND_Y)), [(0, -1.5, 0), (0, -1.5, 2.0), (0, 1.5, 2.0), (0, 1.5, 0)], 0.05, POLE, seg=5, bend=0.05)
    # ball court east of the track: green surface, white lines, two hoops
    bx0, bx1, by0, by1 = YARD_COURT            # keep in step with gen_c4_school.COURT (hoop poles are blocks there)
    U.quad((bx0, by0, GROUND_Y + 0.03), (bx1 - bx0, 0, 0), (0, by1 - by0, 0), COURT, up)
    for (x0_, y0_, sx, sy) in ((bx0 + 0.5, by0 + 0.5, bx1 - bx0 - 1.0, 0.08), (bx0 + 0.5, by1 - 0.58, bx1 - bx0 - 1.0, 0.08),
                               (bx0 + 0.5, by0 + 0.5, 0.08, by1 - by0 - 1.0), (bx1 - 0.58, by0 + 0.5, 0.08, by1 - by0 - 1.0),
                               (bx0 + 0.5, (by0 + by1) / 2 - 0.04, bx1 - bx0 - 1.0, 0.08)):
        U.quad((x0_, y0_, GROUND_Y + 0.06), (sx, 0, 0), (0, sy, 0), "lane", up)
    for s_ in (-1, 1):
        hy_ = (by0 + by1) / 2 + s_ * ((by1 - by0) / 2 - 0.3)
        xf = M.Xf(((bx0 + bx1) / 2, hy_, GROUND_Y))
        M.tube(tmp, xf, [(0, 0, 0), (0, 0, 2.9), (0, -s_ * 1.0, 3.2)], 0.07, POLE, seg=5, bend=0.3)
        M.rbox(tmp, xf, (-0.9, -s_ * 1.0 - 0.03, 2.8), (0.9, -s_ * 1.0 + 0.03, 3.85), "lane", r=0.0)
    relight(tmp, far, sun_to)


def main_block(near, fine, level, rooms):
    """Dressing hung on the teaching block's courtyard front, all of it OUTSIDE the room boxes: projecting slab-edge
    bands at every floor line, rainwater pipes down three piers, a roof parapet with a coping."""
    front = 7.75                                   # north face of the galleries (Blender y)
    n = 0
    for f in range(1, 5):
        z = 4.0 * f
        for (xa, xb) in ((-8.75, -4.25), (-4.25, 4.75), (4.75, 8.25), (8.25, 29.75), (29.75, 34.25)):
            n += bool(bx(near, (xa, front, z - 0.45), (xb, front + 0.08, z + 0.05), "facade_band", rooms, skip=("-y",)))
            if clear_of(rooms, V((xa, front, z - 0.5)), V((xb, front + 0.1, z - 0.45))):
                fine.quad((xa, front + 0.1, z - 0.2), (xb - xa, 0, 0), (0, 0, 0.025), JOINT, (0, 1, 0))
    for x in (3.9, 12.75, 21.25):
        M.cyl(fine, M.Xf((x, front + 0.2, GROUND_Y)), (0, 0, 0), (0, 0, 20.3 - GROUND_Y), 0.055, JOINT, seg=6, ring=2.0)
        for z in (3.0, 7.0, 11.0, 15.0, 19.0):     # brackets back to the wall
            M.rbox(fine, M.Xf((x, front + 0.085, z)), (-0.02, 0, -0.02), (0.02, 0.07, 0.02), JOINT, r=0.0)
    # roof parapet + coping round the classroom range (the stair tower at the west end is taller)
    top, xa, xb, ya, yb = 20.25, -4.25, 34.25, -4.25, 7.75
    for (lo, hi) in (((xa, yb - 0.24, top), (xb, yb, top + 0.9)), ((xa, ya, top), (xb, ya + 0.24, top + 0.9)),
                     ((xa, ya + 0.24, top), (xa + 0.24, yb - 0.24, top + 0.9)), ((xb - 0.24, ya + 0.24, top), (xb, yb - 0.24, top + 0.9))):
        bx(near, lo, hi, "outer", rooms, skip=("-z",))
    bx(near, (xa - 0.05, yb - 0.3, top + 0.9), (xb + 0.05, yb + 0.06, top + 0.97), "coping", rooms)
    return n


STEEL = rgbk("#C7CCCF")                           # stainless water tanks
SOLAR = rgbk("#2E3F4C")                           # evacuated-tube panels (dark blue-grey glass)
TANK_W = rgbk("#E6E2D8")                          # painted heater tanks / bulkhead
ROOF_TOP = 20.25                                  # roof slab top of the classroom range (Blender z)
NOT_601 = ((21.0, 30.0), (-4.5, 4.5))             # impossible spaces #12: in the copy, 601 stands here; keep it empty


def roof_dressing(near, fine, rooms):
    """What a real school roof carries, so that 601's windows (impossible spaces #12, a storey above this roof in the
    copy) look down on *our own* roof: a stair bulkhead, a pair of water tanks on plinths, three solar water heaters,
    an aerial and vent stacks. Nothing over 601's footprint (NOT_601) nor on the sun's way into 502's skylight (the
    beam rises south-west from x 11.75, y -3.1)."""
    z0 = ROOF_TOP
    n = 0
    for (x0, x1), (y0, y1) in [((-3.6, -0.6), (4.6, 7.3))]:          # stair bulkhead over the west end of G5
        n += bx(near, (x0, y0, z0), (x1, y1, z0 + 2.6), "plaster", rooms)
        n += bx(near, (x0 - 0.1, y0 - 0.1, z0 + 2.6), (x1 + 0.1, y1 + 0.1, z0 + 2.75), "coping", rooms)
        fine.quad((x0 + 0.9, y0 - 0.01, z0), (1.0, 0, 0), (0, 0, 2.05), DOOR_DARK, (0, -1, 0))
    for y in (3.6, 5.6):                                             # water tanks: plinths + horizontal steel drums
        for x in (1.2, 4.4):
            n += bx(near, (x - 0.25, y - 0.6, z0), (x + 0.25, y + 0.6, z0 + 0.45), "coping", rooms)
        M.cyl(fine, M.Xf((0.6, y, z0 + 1.2)), (0, 0, 0), (4.4, 0, 0), 0.72, STEEL, seg=16, ring=0.6)
        for x in (1.6, 2.8, 4.0):                                    # hoops
            M.cyl(fine, M.Xf((x, y, z0 + 1.2)), (0, 0, 0), (0.06, 0, 0), 0.75, JOINT, seg=16, ring=0.03)
    for x0 in (13.0, 15.6, 18.2):                                    # solar water heaters facing south, tilted 40 deg
        c, s_ = math.cos(math.radians(40)), math.sin(math.radians(40))
        base = M.Xf((x0, -0.2, z0 + 0.35), (1, 0, 0), (0, c, s_), (0, -s_, c))
        M.rbox(fine, base, (0.0, 0.0, 0.0), (2.0, 1.7, 0.06), SOLAR, r=0.0)
        for i in range(12):                                          # tube ribs
            M.rbox(fine, base, (0.08 + i * 0.16, 0.0, 0.06), (0.12 + i * 0.16, 1.7, 0.08), GLASS, r=0.0)
        top = base.P((0.0, 1.7, 0.0))
        M.cyl(fine, M.Xf((x0 - 0.05, top[1] + 0.15, top[2] + 0.15)), (0, 0, 0), (2.1, 0, 0), 0.22, TANK_W, seg=12, ring=0.4)
        for dx in (0.15, 1.85):                                      # legs
            M.rbox(fine, M.Xf((x0 + dx, 0.0, z0)), (-0.03, -0.25, 0.0), (0.03, 1.55, 0.35 + 1.1), JOINT, r=0.0)
    M.cyl(fine, M.Xf((6.5, 6.9, z0)), (0, 0, 0), (0, 0, 4.2), 0.05, POLE, seg=6, ring=2.0)     # aerial mast
    for dz in (3.2, 3.7):
        M.cyl(fine, M.Xf((6.0, 6.9, z0 + dz)), (0, 0, 0), (1.0, 0, 0), 0.015, POLE, seg=4, ring=2.0)
    for x in (9.2, 16.8, 19.6):                                      # vent stacks along the north edge
        n += bx(near, (x - 0.3, 6.4, z0), (x + 0.3, 7.0, z0 + 0.9), "plaster", rooms)
        n += bx(near, (x - 0.38, 6.32, z0 + 0.9), (x + 0.38, 7.08, z0 + 1.0), "coping", rooms)
    return n


def bridge(near, fine, rooms):
    """Under and behind the third-floor bridge: two pairs of columns with a beam, and the expansion joint between
    the bridge's end and the north wing (a 0.5 m gap in the level data) closed by a metal sleeve."""
    by = {rid: (lo, hi) for (rid, lo, hi) in rooms}
    if "Room_BR3" not in by or "Room_N3G" not in by:
        return
    lo, hi = by["Room_BR3"]
    for y in (lo.y + 3.2, hi.y - 3.2):
        for x in (lo.x + 0.1, hi.x - 0.5):
            bx(near, (x, y - 0.2, GROUND_Y), (x + 0.4, y + 0.2, lo.z - 0.45), "outer", skip=("-z", "+z"))
        bx(near, (lo.x + 0.1, y - 0.2, lo.z - 0.45), (hi.x - 0.1, y + 0.2, lo.z), "facade_band", skip=("+z",))
    ya, yb = hi.y, by["Room_N3G"][0].y              # the gap: 19.25 .. 19.75
    if yb - ya < 0.05:
        return
    steel = rgbk("#AEB3B1")
    dark = rgbk("#4A4F4E")
    for (o, a_, b_, n) in (((lo.x, ya, lo.z), (0, 0, hi.z - lo.z), (0, yb - ya, 0), (-1, 0, 0)),
                           ((hi.x, ya, lo.z), (0, 0, hi.z - lo.z), (0, yb - ya, 0), (1, 0, 0)),
                           ((lo.x, ya, hi.z), (hi.x - lo.x, 0, 0), (0, yb - ya, 0), (0, 0, 1)),
                           ((lo.x, ya, lo.z), (hi.x - lo.x, 0, 0), (0, yb - ya, 0), (0, 0, -1))):
        o, a_, b_, n = V(o), V(a_), V(b_), V(n)
        for side in (1, -1):                         # outside and inside of the sleeve
            M.plate(fine, M.Xf(), o, a_, b_, steel, cell=1.0, normal=n * side)
        M.plate(fine, M.Xf(), o + b_ * 0.42 + n * 0.02, a_, b_ * 0.16, dark, cell=1.0, normal=n)


def courtyard(near, fine, rooms, rng):
    """Between the blocks: two planted beds (kerb, grass, clipped hedge, a tree), the flag platform and pole between
    them, concrete table-tennis tables, a row of roofed notice boards at the open west end."""
    z0 = GROUND_Y
    for (xa, xb) in ((10.5, 16.5), (21.5, 27.5)):
        ya, yb = 11.0, 16.5
        for (lo, hi) in (((xa, ya, z0), (xb, ya + 0.2, z0 + 0.3)), ((xa, yb - 0.2, z0), (xb, yb, z0 + 0.3)),
                         ((xa, ya + 0.2, z0), (xa + 0.2, yb - 0.2, z0 + 0.3)), ((xb - 0.2, ya + 0.2, z0), (xb, yb - 0.2, z0 + 0.3))):
            M.rbox(fine, M.Xf(), lo, hi, KERB, r=0.015, cell=(1.0, 1.0, None), skip=("-z",))
        G.grid(near, (xa + 0.2, ya + 0.2, z0 + 0.24), (1, 0, 0), (0, 1, 0), xb - xa - 0.4, yb - ya - 0.4, [],
               lambda u, v: "grass", (0, 0, 1), ucuts=[1.4, 2.8, 4.2], vcuts=[1.7, 3.4])
        for (ha, hb) in ((ya + 0.45, ya + 1.05), (yb - 1.05, yb - 0.45)):      # clipped hedges along the long sides
            M.rbox(fine, M.Xf(), (xa + 0.45, ha, z0 + 0.24), (xb - 0.45, hb, z0 + 0.95), HEDGE, r=0.07, seg=2,
                   cell=(0.7, None, None), skip=("-z",), keys={"+z": HEDGE_TOP})
        tmp = G.Buf("tree")
        tree_into(tmp, (xa + xb) / 2, (ya + yb) / 2, rng, z=z0 + 0.24, scale=0.85, detail=2)
        move(tmp, fine, P.VERTEX)
    # flag platform: two steps and a steel pole (the flag is down for the afternoon)
    fx, fy = 19.0, 13.75
    M.rbox(fine, M.Xf(), (fx - 1.6, fy - 1.6, z0), (fx + 1.6, fy + 1.6, z0 + 0.18), CONCRETE, r=0.02, cell=(0.8, 0.8, None), skip=("-z",))
    M.rbox(fine, M.Xf(), (fx - 1.1, fy - 1.1, z0 + 0.18), (fx + 1.1, fy + 1.1, z0 + 0.36), KERB, r=0.02, cell=(0.55, 0.55, None), skip=("-z",))
    M.cyl(fine, M.Xf((fx, fy, z0 + 0.36)), (0, 0, 0), (0, 0, 8.0), 0.075, POLE, r1=0.05, seg=8, ring=1.5)
    M.lathe(fine, M.Xf((fx, fy, z0 + 8.36)), (0, 0, 0), (0, 0, 1), [(0.0, 0.0), (0.12, 0.06), (0.12, 0.14), (0.0, 0.22)], rgbk("#C9A24A"), seg=8)
    # table-tennis tables (cast concrete): a slab on two walls, a low concrete "net"
    for (tx, ty) in ((-1.6, 11.0), (-1.6, 15.6), (2.1, 13.3)):
        xf = M.Xf((tx, ty, z0))
        M.rbox(fine, xf, (-0.76, -1.37, 0.68), (0.76, 1.37, 0.76), CONCRETE, r=0.01, cell=(0.5, 0.5, None))
        for s_ in (-1, 1):
            M.rbox(fine, xf, (-0.6, s_ * 0.85 - 0.06, 0.0), (0.6, s_ * 0.85 + 0.06, 0.68), CONCRETE, r=0.0, cell=(0.6, None, 0.34),
                   skip=("-z", "+z"))
        M.rbox(fine, xf, (-0.76, -0.03, 0.76), (0.76, 0.03, 0.9), KERB, r=0.0, skip=("-z",))
    # notice boards facing east at the west end: a title, sheets with rows of "text"
    for bi, (ny, title) in enumerate(((9.7, "宣传栏"), (13.75, "光荣榜"), (17.8, "校务公开"))):
        xf = M.Xf((-3.9, ny - 1.7, z0))
        for py in (0.0, 3.4):
            M.rbox(fine, xf, (-0.04, py - 0.04, 0.0), (0.04, py + 0.04, 2.5), BOARD_ROOF, r=0.0, cell=(None, None, 0.8), skip=("-z",))
        M.rbox(fine, xf, (-0.03, 0.04, 0.85), (0.03, 3.36, 2.3), SHEETS[4], r=0.0, cell=(None, 0.6, 0.45))
        M.rbox(fine, xf, (-0.12, -0.15, 2.5), (0.3, 3.55, 2.55), BOARD_ROOF, r=0.0, cell=(0.4, 0.6, None))
        wall = L.Wall("board", (-3.9 + 0.03, ny - 1.7, z0), (0.0, 1.0, 0.0), (-1.0, 0.0, 0.0), 3.4)
        F.text_on_wall(fine, wall, title, 1.7, 2.02, 0.2, BOARD_ROOF, depth=0.02, bold=True)
        for i in range(5):
            c = SHEETS[(i + bi) % 4]
            y_, zb = 0.25 + i * 0.62, 1.0 + 0.06 * (i % 2)
            fine.quad(xf.P((0.05, y_, zb)), (0, 0.5, 0), (0, 0, 0.8), c, (1, 0, 0))
            for r_ in range(6):
                wd = 0.4 if r_ else 0.26
                fine.quad(xf.P((0.07, y_ + 0.05, zb + 0.68 - r_ * 0.11)), (0, wd, 0), (0, 0, 0.03 if r_ else 0.05), INK, (1, 0, 0))


def bike_shed(fine):
    """West yard: a cycle shed (a thin roof on steel posts, a rail to lean bicycles on)."""
    xa, xb, ya, yb, z0 = -17.5, -13.5, 8.5, 20.5, GROUND_Y
    for i in range(5):
        y = ya + 0.3 + i * (yb - ya - 0.6) / 4
        for x in (xa + 0.3, xb - 0.3):
            M.rbox(fine, M.Xf((x, y, z0)), (-0.04, -0.04, 0), (0.04, 0.04, 2.3), POLE, r=0.0, cell=(None, None, 1.15), skip=("-z", "+z"))
    M.rbox(fine, M.Xf(), (xa, ya, z0 + 2.3), (xb, yb, z0 + 2.36), SHED, r=0.0, cell=(1.0, 1.0, None))
    M.cyl(fine, M.Xf(((xa + xb) / 2, ya + 0.3, z0 + 0.8)), (0, 0, 0), (0, yb - ya - 0.6, 0), 0.025, POLE, seg=5, ring=1.5)


LEAF_DARK, LEAF_LIGHT = P.srgb("#5F8040"), P.srgb("#9DBE68")


def leaf_key(h, shift=0.0):
    k = max(0.0, min(1.0, h * 1.15 - 0.1 + shift))
    k = round(k * 6) / 6          # a few steps: faces of one band share a key
    return ("rgb", tuple(LEAF_DARK[i] + (LEAF_LIGHT[i] - LEAF_DARK[i]) * k for i in range(3)), P.FLAT)


def tree_into(tmp, x, y, rng, z=None, scale=1.0, detail=2):
    """A tree into a scratch buffer: tapered trunk, a fork of branches, a crown of smooth lumpy balls, lighter on top."""
    xf = M.Xf((x, y, GROUND_Y if z is None else z))
    h = rng.uniform(2.6, 3.6) * scale
    M.cyl(tmp, xf, (0, 0, 0), (0, 0, h), 0.17 * scale, "trunk", r1=0.11 * scale, seg=7, ring=2.0, caps=(False, False))
    r = rng.uniform(1.5, 2.1) * scale
    top = V((0, 0, h))
    balls = [(V((0, 0, r * 0.75)), 1.0)]
    n = rng.randint(4, 5)
    for k in range(n):
        a = 2 * math.pi * (k + rng.uniform(-0.2, 0.2)) / n
        balls.append((V((math.cos(a) * r * 0.62, math.sin(a) * r * 0.62, r * rng.uniform(0.25, 0.6))), rng.uniform(0.62, 0.8)))
    for i, (c, k) in enumerate(balls):
        if i > 0:
            M.cyl(tmp, xf, top - V((0, 0, 0.3)), top + c * 0.8, 0.06, "trunk", r1=0.03, seg=5, ring=2.0, caps=(False, False))
        shift = rng.uniform(-0.12, 0.12) + (0.1 if i == 0 else -0.05)
        key = leaf_key(0.55, shift)
        crown(tmp, xf, top + c, r * k, lambda hh, key=key: key, seed=rng.uniform(0, 9), detail=detail)


def north_wing(near, fine, rooms):
    """The north wing round its real rooms: a gallery front facing the courtyard on every storey (tile parapet with
    joint lines and a coping, terracotta-tiled columns, a projecting slab band), the classroom wall behind it (dado,
    wood doors, steel windows with blue-green glass), a stair block at the west end with a tall glazed strip, a flat
    roof with a parapet, a stair bulkhead and a water tank."""
    by = {rid: (lo, hi) for (rid, lo, hi) in rooms}
    if "Room_N3G" not in by:
        return 0
    glo, ghi = by["Room_N3G"]
    x0, x1 = glo.x, ghi.x            # 4.25 .. 29.75
    zg0, zg1 = glo.y, ghi.y          # gallery 19.75 .. 23.25
    zb1 = max(by[r][1].y for r in ("Room_N301", "Room_N302") if r in by)  # back of the classrooms
    real_floor = int(round(glo.z + 0.25)) // 4   # storey index of the real rooms (2 = third floor)
    bay = (x1 - x0) / 3
    wins = [b * bay + u for b in range(3) for u in (2.7, 5.6)]       # 2.5 m windows, two per classroom
    doors = [b * bay + 0.9 for b in range(3)]
    # piers where the real gallery (N3G) has them, so the storeys read as one building
    cols = [(x0 + 0.375, 0.75), (x0 + 8.5, 1.5), (x0 + 17.0, 1.5), (x1 - 0.375, 0.75)]
    n = 0
    for f in range(5):
        y0 = f * 4.0 - 0.25 if f else GROUND_Y
        y1 = f * 4.0 + 3.75
        fl = f * 4.0                  # finished floor
        if f == real_floor:
            # only the part west of the real classrooms (a stair / toilet core), behind the real gallery
            xs = min(by[r][0].x for r in ("Room_N301", "Room_N302") if r in by)
            G.box(near, ((x0 + xs) / 2 - 0.01, (zg1 + zb1) / 2 + 0.01, (glo.z + ghi.z) / 2), (xs - x0 - 0.04, zb1 - zg1 - 0.04, ghi.z - glo.z),
                  "outer", skip=("-y",))
            # the slab band and the joint lines run on across the real gallery's front (outside its box)
            bx(near, (x0, zg0 - 0.08, y1 - 0.45), (x1, zg0, y1), "facade_band", skip=("+y",))
            for zz in (0.35, 0.6, 0.85):
                fine.quad((x0 + 4.0, zg0 - 0.02, fl + zz), (x1 - x0 - 4.0, 0, 0), (0, 0, 0.022), JOINT, (0, -1, 0))
            for (cx, cw) in cols[1:]:               # terracotta facing on the real piers (outside the room's box)
                bx(near, (cx - cw / 2, zg0 - 0.05, fl + 1.16), (cx + cw / 2, zg0, y1 - 0.45), TERRA, skip=("+y", "-z", "+z"))
            n += 1
            continue
        h = y1 - y0
        # classroom block behind the gallery
        G.box(near, ((x0 + x1) / 2, (zg1 + zb1) / 2, (y0 + y1) / 2), (x1 - x0, zb1 - zg1, h), "outer", skip=("-y",))
        # the classroom wall (the gallery's back wall): dado, windows, doors
        G.grid(near, (x0, zg1, y0), (1, 0, 0), (0, 0, 1), x1 - x0, h,
               [(u, u + 2.5, fl + 1.05 - y0, fl + 2.75 - y0) for u in wins] + [(u, u + 1.1, fl - y0, fl + 2.2 - y0) for u in doors],
               lambda u, v: "plaster" if v > fl + 1.2 - y0 else ("rgb", P.dado(f + 1), P.TEX["DadoPaint"]), (0, -1, 0),
               vcuts=[fl + 1.2 - y0], ucuts=[(x1 - x0) * i / 12 for i in range(1, 12)])
        for u in wins:
            near.quad((x0 + u, zg1 + 0.08, fl + 1.05), (2.5, 0, 0), (0, 0, 1.7), GLASS, (0, -1, 0))
            for k in range(4):      # steel frame, two mullions, a transom, in front of the glass
                ux = (0.0, 0.81, 1.64, 2.45)[k]
                fine.quad((x0 + u + ux, zg1 + 0.03, fl + 1.05), (0.05, 0, 0), (0, 0, 1.7), "steel", (0, -1, 0))
            for zz in (1.05, 2.25, 2.70):
                fine.quad((x0 + u, zg1 + 0.03, fl + zz), (2.5, 0, 0), (0, 0, 0.05), "steel", (0, -1, 0))
        for u in doors:
            near.quad((x0 + u, zg1 + 0.06, fl), (1.1, 0, 0), (0, 0, 2.2), "door_wood", (0, -1, 0))
        # gallery floor slab + ceiling (underside of the next slab)
        G.box(near, ((x0 + x1) / 2, (zg0 + zg1) / 2, y0 + 0.125), (x1 - x0, zg1 - zg0, 0.25), "terrazzo", skip=("-z",))
        G.box(near, ((x0 + x1) / 2, (zg0 + zg1) / 2, y1 - 0.15), (x1 - x0, zg1 - zg0, 0.3), "ceiling", skip=("+z",))
        # parapet 1.1 m + coping + three joint lines, terracotta columns standing 4 cm proud
        G.box(near, ((x0 + x1) / 2, zg0 + 0.12, fl + 0.55), (x1 - x0, 0.24, 1.1), "outer")
        G.box(near, ((x0 + x1) / 2, zg0 + 0.12, fl + 1.13), (x1 - x0, 0.36, 0.06), "coping")
        for zz in (0.35, 0.6, 0.85):
            fine.quad((x0, zg0 - 0.02, fl + zz), (x1 - x0, 0, 0), (0, 0, 0.022), JOINT, (0, -1, 0))
        for (cx, cw) in cols:
            G.box(near, (cx, zg0 + 0.15, (fl + 1.16 + y1 - 0.45) / 2), (cw, 0.4, y1 - 0.45 - fl - 1.16), TERRA, skip=("-z", "+z"))
        # slab edge band, proud of the parapet
        G.box(near, ((x0 + x1) / 2, zg0 + 0.11, y1 - 0.225), (x1 - x0, 0.38, 0.45), "facade_band")
        n += 1
    # stair block at the west end: tile walls, a tall glazed strip with bars at every landing, a door
    xw = COURTYARD[0] - 0.35
    top = 19.75                      # = the top storey's slab: no gap under the roof
    G.box(near, ((xw + x0) / 2, (zg0 + zb1) / 2, (GROUND_Y + top) / 2), (x0 - xw - 0.02, zb1 - zg0, top - GROUND_Y), "outer", skip=("-z", "+z"))
    sx = (xw + x0) / 2
    near.quad((sx - 1.0, zg0 - 0.02, 2.6), (2.0, 0, 0), (0, 0, 16.2), GLASS, (0, -1, 0))
    for k in range(17):
        fine.quad((sx - 1.0, zg0 - 0.05, 2.6 + k * 1.0125 - 0.025), (2.0, 0, 0), (0, 0, 0.05), "steel", (0, -1, 0))
    for ux in (-1.0, -0.025, 0.95):
        fine.quad((sx + ux, zg0 - 0.05, 2.6), (0.05, 0, 0), (0, 0, 16.2), "steel", (0, -1, 0))
    near.quad((sx - 0.8, zg0 - 0.02, GROUND_Y), (1.6, 0, 0), (0, 0, 2.25), DOOR_DARK, (0, -1, 0))
    for (ux, w_) in ((-0.86, 0.06), (0.8, 0.06), (-0.02, 0.04)):
        fine.quad((sx + ux, zg0 - 0.05, GROUND_Y), (w_, 0, 0), (0, 0, 2.3), "steel", (0, -1, 0))
    for f in range(1, 5):
        for (ua, ub) in ((xw, sx - 1.0), (sx + 1.0, x0)):
            fine.quad((ua, zg0 - 0.02, f * 4.0 - 0.2), (ub - ua, 0, 0), (0, 0, 0.03), JOINT, (0, -1, 0))
    # the motto down the stair block (vertical, east of the glazed strip) and a clock above it
    tower_lettering(fine, sx + 1.0 + (x0 - sx - 1.0) / 2, zg0)
    # roof + parapet, a stair bulkhead and a water tank on legs
    G.box(near, ((xw + x1) / 2, (zg0 + zb1) / 2, top + 0.1), (x1 - xw, zb1 - zg0, 0.2), "roof")
    for (cx, cy, sx_, sy) in (((xw + x1) / 2, zg0 + 0.1, x1 - xw, 0.2), ((xw + x1) / 2, zb1 - 0.1, x1 - xw, 0.2),
                              (xw + 0.1, (zg0 + zb1) / 2, 0.2, zb1 - zg0), (x1 - 0.1, (zg0 + zb1) / 2, 0.2, zb1 - zg0)):
        G.box(near, (cx, cy, top + 0.6), (sx_, sy, 0.8), "facade_band")
    G.box(near, (sx, zg0 + 4.5, top + 1.5), (5.0, 5.0, 2.6), "outer", skip=("-z",))
    tx, ty = x0 + 15.0, zg0 + 5.5
    for (dx, dy) in ((-0.8, -0.8), (0.8, -0.8), (-0.8, 0.8), (0.8, 0.8)):
        M.rbox(fine, M.Xf((tx + dx, ty + dy, top + 0.2)), (-0.08, -0.08, 0), (0.08, 0.08, 0.9), CONCRETE, r=0.0, skip=("-z",))
    M.cyl(fine, M.Xf((tx, ty, top + 1.1)), (0, 0, 0), (0, 0, 1.9), 1.25, rgbk("#C8CCCB"), seg=14, ring=0.8)
    return n


def motto_chars():
    """The motto's four characters as separate triangle sets (each centred on its own box, common scale: the row's
    height = 1), split at the gaps between characters in the horizontal source."""
    tris, aspect, _ = F.motto_tris()
    spans = sorted((min(p[0] for p in t), max(p[0] for p in t)) for t in tris)
    groups = [list(spans[0])]
    for (a, b) in spans[1:]:
        if a > groups[-1][1] + 0.02:
            groups.append([a, b])
        else:
            groups[-1][1] = max(groups[-1][1], b)
    if len(groups) != 4:      # strokes overlap between characters: fall back to four equal columns
        groups = [[-aspect / 2 + aspect * i / 4, -aspect / 2 + aspect * (i + 1) / 4] for i in range(4)]
    out = []
    for (a, b) in groups:
        mine = [t for t in tris if a - 1e-6 <= sum(p[0] for p in t) / 3 <= b + 1e-6]
        ys = [p[1] for t in mine for p in t]
        cx, cy = (a + b) / 2, (min(ys) + max(ys)) / 2
        out.append([[(p[0] - cx, p[1] - cy) for p in t] for t in mine])
    return out


def tower_lettering(fine, x, y):
    wall = L.Wall("tower", (0.0, y, 0.0), (1.0, 0.0, 0.0), (0.0, 1.0, 0.0), 1.0)     # faces south; d < 0 = in front
    size, pitch, z_top = 1.7, 2.15, 15.6
    for i, tris in enumerate(motto_chars()):
        F.put_tris(fine, wall, tris, x, z_top - i * pitch, size, MOTTO, 0.03)
    cz, r, d = 17.75, 0.85, y - 0.03
    G.disc(fine, (x, d, cz), (0, -1, 0), r, rgbk("#F3F1EA"), segments=28)
    for k in range(28):
        a0, a1 = 2 * math.pi * k / 28, 2 * math.pi * (k + 1) / 28
        fine.poly([(x + math.cos(a) * rr, d - 0.02, cz + math.sin(a) * rr) for (a, rr) in ((a0, r), (a1, r), (a1, r + 0.09), (a0, r + 0.09))],
                  INK, (0, -1, 0))
    for k in range(12):
        a = 2 * math.pi * k / 12
        c, s_ = math.cos(a), math.sin(a)
        fine.poly([(x + c * 0.68 - s_ * 0.025, d - 0.02, cz + s_ * 0.68 + c * 0.025), (x + c * 0.8 - s_ * 0.025, d - 0.02, cz + s_ * 0.8 + c * 0.025),
                   (x + c * 0.8 + s_ * 0.025, d - 0.02, cz + s_ * 0.8 - c * 0.025), (x + c * 0.68 + s_ * 0.025, d - 0.02, cz + s_ * 0.68 - c * 0.025)],
                  INK, (0, -1, 0))
    for (ang, ln, wd) in ((math.radians(90 - 3.67 * 30), 0.42, 0.035), (math.radians(90 - 40 * 6), 0.62, 0.025)):   # 3:40
        c, s_ = math.cos(ang), math.sin(ang)
        fine.poly([(x - s_ * wd, d - 0.03, cz + c * wd), (x + c * ln - s_ * wd, d - 0.03, cz + s_ * ln + c * wd),
                   (x + c * ln + s_ * wd, d - 0.03, cz + s_ * ln - c * wd), (x + s_ * wd, d - 0.03, cz - c * wd)], INK, (0, -1, 0))


def crown(buf, xf, c, radius, key_of, seed=0, squash=0.82, detail=2):
    """A smooth lumpy ball (tree crown): as smodels.blob, but smooth-shaded and keyed by height (key_of(0..1), bottom
    to top), so a crown reads as a rounded mass, darker underneath."""
    t = (1 + 5 ** 0.5) / 2
    vs = [V(p).normalized() for p in ((-1, t, 0), (1, t, 0), (-1, -t, 0), (1, -t, 0), (0, -1, t), (0, 1, t), (0, -1, -t),
                                      (0, 1, -t), (t, 0, -1), (t, 0, 1), (-t, 0, -1), (-t, 0, 1))]
    fs = [(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6),
          (7, 1, 8), (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)]
    tris = [tuple(vs[i] for i in f) for f in fs]
    for _ in range(detail):
        nxt = []
        for (a, b, c_) in tris:
            ab, bc, ca = (a + b).normalized(), (b + c_).normalized(), (c_ + a).normalized()
            nxt += [(a, ab, ca), (b, bc, ab), (c_, ca, bc), (ab, bc, ca)]
        tris = nxt

    def push(d):
        h = math.sin(d.x * 4.1 + seed) * math.sin(d.y * 3.7 + seed * 1.7) * math.sin(d.z * 4.6 + seed * 0.6)
        k = 1.0 + 0.16 * h
        return V((d.x * k, d.y * k, d.z * k * squash)) * radius
    c = V(c)
    for (a, b, c_) in tris:
        pa, pb, pc = push(a), push(b), push(c_)
        n = (pb - pa).cross(pc - pa)
        if n.dot(pa + pb + pc) < 0:
            n = -n
        hgt = ((a.z + b.z + c_.z) / 3 + 1) / 2
        buf.poly([xf.P(c + pa), xf.P(c + pb), xf.P(c + pc)], key_of(hgt), xf.D(n), smooth=True)


def low_town(far, sun_to, rng):
    """Two- and three-storey shop rows just outside the perimeter wall, so the tall housing behind does not stand
    with its feet in the haze."""
    U = Unlit(far, sun_to)
    rows = [(-52, 82, -52, -46, 0), (-52, 82, 76, 82, 0), (-58, -52, -52, 82, 1), (82, 88, -52, 82, 1)]
    for (xa, xb, ya, yb, along_y) in rows:
        t = ya if along_y else xa
        end = yb if along_y else xb
        while t < end - 4:
            ln = min(rng.uniform(9, 18), end - t)
            h = 3.3 * rng.choice((2, 2, 3))
            key = LOW_BLOCKS[rng.randrange(4)]
            if along_y:
                lo, hi = (xa, t, GROUND_Y), (xb, t + ln - 0.6, GROUND_Y + h)
            else:
                lo, hi = (t, ya, GROUND_Y), (t + ln - 0.6, yb, GROUND_Y + h)
            U.box(((lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, (lo[2] + hi[2]) / 2), (hi[0] - lo[0], hi[1] - lo[1], h), key)
            t += ln


def far_things(far, sun_to, level):
    U = Unlit(far, sun_to)
    rng = random.Random(4)
    # perimeter wall (围墙) with a coping
    # The south, west and east runs are the playground's edge: drawn on the yard's wall blocks (gen_c4_school.yard_room,
    # Yard_Wall_*: 0.3 m inside the yard's interior x [-44.45, 74.45], z [-39.45, ...]) so the wall you touch is the wall
    # you see.
    for (x0, x1, z0, z1) in ((-44.44, 74.44, -39.44, -39.15), (-44.44, 74.44, 70, 70.3), (-44.44, -44.15, -39.44, 70),
                             (74.15, 74.44, -39.44, 70)):
        U.box(((x0 + x1) / 2, (z0 + z1) / 2, GROUND_Y + 1.1), (x1 - x0, z1 - z0, 2.2), "wall_grey")
    # trees: round crowns on trunks, along the playground and the street
    spots = [(x, -36.5) for x in range(-40, 72, 7)] + [(x, -9.5) for x in (-12, -4, 44, 52)] + \
            [(-41.5, z) for z in range(-30, 66, 8)] + [(71.5, z) for z in range(-30, 66, 8)] + [(x, 67) for x in range(-40, 72, 8)]
    low_town(far, sun_to, rng)
    rooms = boxes_of(level)
    for (x, z) in spots:
        # a crown reaches about 3 m: no tree within that of any room (the check below would raise)
        if any(lo.x - 3.2 < x < hi.x + 3.2 and lo.y - 3.2 < z < hi.y + 3.2 for (_, lo, hi) in rooms):
            continue
        tree(far, sun_to, x, z, rng)
    # housing blocks outside the wall: 6-7 storeys, window rows
    blocks = [(-80, -60, 30, 22), (-20, -75, 40, 20), (45, -78, 36, 24), (105, -20, 24, 40), (110, 40, 26, 36),
              (-90, 20, 22, 44), (0, 105, 50, 22), (70, 110, 40, 22), (-70, 95, 30, 22)]
    for i, (cx, cz, sx, sz) in enumerate(blocks):
        h = 3.0 * rng.choice((6, 7, 8, 11))
        key = "far_block" if i % 2 else "far_block2"
        U.box((cx, cz, GROUND_Y + h / 2), (sx, sz, h), key)
        # roof: a parapet band, a stair bulkhead and a water tank; storey lines on the walls
        U.box((cx, cz, GROUND_Y + h + 0.35), (sx + 0.3, sz + 0.3, 0.7), "far_band")
        U.box((cx - sx * 0.25, cz, GROUND_Y + h + 1.9), (4.0, 5.0, 2.4), key)
        U.box((cx + sx * 0.2, cz + sz * 0.15, GROUND_Y + h + 1.5), (2.4, 2.4, 1.6), "far_band")
        for fl in range(1, int(h / 3.0)):
            y = GROUND_Y + fl * 3.0
            for s_ in (-1, 1):
                U.quad((cx - sx / 2, cz + s_ * (sz / 2 + 0.03), y - 0.12), (sx, 0, 0), (0, 0, 0.24), "far_band", (0, s_, 0))
                U.quad((cx + s_ * (sx / 2 + 0.03), cz - sz / 2, y - 0.12), (0, sz, 0), (0, 0, 0.24), "far_band", (s_, 0, 0))
        # punched windows (1.3 x 1.4 m every 3.2 m, 2 cm proud), not continuous bands: bands read as blinds
        for s_ in (-1, 1):
            for fl in range(int(h / 3.0)):
                y = GROUND_Y + 1.0 + fl * 3.0
                for k in range(int((sx - 1.6) / 3.2)):
                    U.quad((cx - sx / 2 + 1.2 + k * 3.2, cz + s_ * (sz / 2 + 0.02), y), (1.3, 0, 0), (0, 0, 1.4), "far_window", (0, s_, 0))
                for k in range(int((sz - 1.6) / 3.2)):
                    U.quad((cx + s_ * (sx / 2 + 0.02), cz - sz / 2 + 1.2 + k * 3.2, y), (0, 1.3, 0), (0, 0, 1.4), "far_window", (s_, 0, 0))


def sky_dome(sky, sun_to):
    """A low-poly dome (unlit), colour by elevation: hazy horizon to blue zenith."""
    rings, segs = 32, 48
    top, hor = P.srgb("#6E9FD8"), P.srgb("#D9E4EE")
    for i in range(rings):
        a0, a1 = math.radians(-6 + 96 * i / rings), math.radians(-6 + 96 * (i + 1) / rings)
        for j in range(segs):
            b0, b1 = 2 * math.pi * j / segs, 2 * math.pi * (j + 1) / segs
            pts = [V((math.cos(a) * math.cos(b), math.cos(a) * math.sin(b), math.sin(a))) * SKY_R
                   for (a, b) in ((a0, b0), (a0, b1), (a1, b1), (a1, b0))]
            t = max(0.0, min(1.0, ((a0 + a1) / 2) / math.radians(60))) ** 0.7
            c = tuple(hor[k] + (top[k] - hor[k]) * t for k in range(3))
            sky.poly(pts, ("rgb", c, P.FLAT), normal=-(pts[0] + pts[2]) / 2, mode=P.SKY)


def clouds(sky, rnd, count=12):
    """Flat-bottomed cumulus on the dome (2026-11-17 polish: "the sky has no clouds"). Each cloud is a cluster of
    discs in the dome's tangent plane, a little inside it (front puffs nearer, so none fight), bottoms cut flat at the
    cloud's base; the lower puffs a cool grey, the upper ones white. Low elevations only (8-28 degrees): that is the sky a
    player sees over the parapets and the playground."""
    white, shade = P.srgb("#F8FAFD"), P.srgb("#DCE4EE")
    placed = []
    tries = 0
    while len(placed) < count and tries < 400:
        tries += 1
        az = rnd.uniform(0, 2 * math.pi)
        el = math.radians(rnd.uniform(8, 28))
        if any(abs(math.atan2(math.sin(az - a), math.cos(az - a))) < 0.45 and abs(el - e) < 0.2 for (a, e) in placed):
            continue
        placed.append((az, el))
        d = V((math.cos(el) * math.cos(az), math.cos(el) * math.sin(az), math.sin(el)))
        u = V((-math.sin(az), math.cos(az), 0.0))            # along the horizon
        v = d.cross(u).normalized() * -1 if d.cross(u).z < 0 else d.cross(u).normalized()   # up along the dome
        width = rnd.uniform(70, 140) * (1.0 - 0.4 * (el / math.radians(28)))
        base = -width * 0.12
        puffs = rnd.randint(5, 8)
        for k in range(puffs):
            x = (k / (puffs - 1) - 0.5) * width * 0.8 + rnd.uniform(-3, 3)
            r = width * rnd.uniform(0.16, 0.26) * (1.0 - abs(x) / width)
            y = base + r * rnd.uniform(0.35, 0.8)
            col = white if y > base + width * 0.1 else shade
            rad = SKY_R * 0.965 - k % 3 * 0.6 - (1.2 if col is white else 0.0)
            pts = []
            for j in range(18):
                t = 2 * math.pi * j / 18
                px, py = x + math.cos(t) * r, max(base, y + math.sin(t) * r * 0.8)
                pts.append((d * rad + u * px + v * py).normalized() * rad)
            sky.poly(pts, ("rgb", col, P.FLAT), normal=-d, mode=P.SKY)


def check_outside_rooms(bufs, rooms):
    bad = []
    for b in bufs:
        for v in b.verts:
            for (rid, lo, hi) in rooms:
                if all(lo[i] + 0.02 < v[i] < hi[i] - 0.02 for i in range(3)):
                    bad.append((b.name, rid, tuple(round(c, 2) for c in v)))
    if bad:
        raise RuntimeError(f"exterior geometry inside rooms: {bad[:6]} (+{max(0, len(bad) - 6)})")


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    level_json = os.path.abspath(argv[0])
    samples = int(argv[argv.index("--samples") + 1]) if "--samples" in argv else 1024
    t0 = time.time()
    with open(level_json, encoding="utf-8") as f:
        level = json.load(f)
    out = os.path.join(ROOT, "Assets/_Project/Art/CompiledSchool", level["levelId"], "Exterior")
    os.makedirs(out, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    rooms = boxes_of(level)
    sun_to = -C.sun_travel(level)
    near, fine, far, sky = G.Buf("near"), G.Buf("fine"), G.Buf("far"), G.Buf("sky")
    ground(near, far, rooms, sun_to)
    wings = north_wing(near, fine, rooms)
    bands = main_block(near, fine, level, rooms)
    roof_dressing(near, fine, rooms)
    bridge(near, fine, rooms)
    courtyard(near, fine, rooms, random.Random(9))
    bike_shed(fine)
    front_hedge(fine)
    playground(far, sun_to)
    far_things(far, sun_to, level)
    sky_dome(sky, sun_to)
    clouds(sky, random.Random(17))
    check_outside_rooms([near, fine, far], rooms)
    fine.modes = [P.VERTEX] * len(fine.modes)     # fine parts: light per vertex (smaller than a light-map texel)
    occ = G.Buf("RoomBoxes")
    for (_, lo, hi) in rooms:
        G.box(occ, (lo + hi) / 2, hi - lo, "outer")
    objs = {k: b.build() for k, b in (("near", near), ("fine", fine), ("far", far), ("sky", sky))}
    part_tris = {k: sum(len(p.vertices) - 2 for p in o.data.polygons) for k, o in objs.items()}
    objs["fine"].data.set_sharp_from_angle(angle=math.radians(50))
    res, got, area = C.unwrap([objs["near"]], 4.0)
    print(f"ATLAS {res} density {got:.1f} texels/m area {area:.0f} m2")

    class _R:   # the bake's ground plane sits under the level, below everything
        pos = (0.0, 0.0, 0.0)
    occ_obj = occ.build()
    tb = time.time()
    objs["sky"].hide_render = True    # the dome would block the sun and the sky light
    img = C.bake([objs["near"]], [occ_obj], level, _R, [], res, samples, [objs["fine"]])
    objs["sky"].hide_render = False
    bake_s = time.time() - tb
    C.save_exr(img, os.path.join(out, "Light.exr"))
    bpy.data.objects.remove(occ_obj)
    for o in list(bpy.context.scene.objects):
        if o.type == "MESH" and o.name == "Ground":
            bpy.data.objects.remove(o)
    markers = []
    for name, c in (("Axis_X", V((1.0, 0.0, 0.5))), ("Axis_Z", V((0.0, 1.0, 0.5)))):
        b = G.Buf(name)
        G.disc(b, c, (0, 0, 1), 0.02, "plaster", segments=4, mode=P.UNLIT)
        markers.append(b.build())
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs.values():
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs["near"]
    bpy.ops.object.join()
    ext = bpy.context.active_object
    ext.name = ext.data.name = "Exterior"
    ext.data.materials.clear()
    for o in [ext] + markers:
        a = o.data.color_attributes.get("Alb")
        if a is not None:
            o.data.color_attributes.remove(a)
        o.data.color_attributes.active_color = o.data.color_attributes["Col"]
    tris = sum(len(p.vertices) - 2 for p in ext.data.polygons)
    bpy.ops.object.select_all(action="DESELECT")
    ext.select_set(True)
    for o in markers:
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, "Exterior.fbx"), use_selection=True,
                             apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                             mesh_smooth_type="FACE", bake_space_transform=True, use_tspace=False,
                             colors_type="SRGB", path_mode="STRIP", use_custom_props=False)
    manifest = dict(levelId=level["levelId"], roomId="Exterior", hash=ext_hash(level_json),
                    styleVersion=C.STYLE_VERSION, scriptVersion=ext_script_version(), lightmap=res,
                    texelsPerMetre=round(got, 1), triangles=tris, partTriangles=part_tris, northWingFloors=wings, mainBlockBands=bands, samples=samples,
                    bakeSeconds=round(bake_s, 1), totalSeconds=round(time.time() - t0, 1))
    with open(os.path.join(out, "manifest.json"), "w") as f:
        json.dump(manifest, f, indent=1)
    print("COMPILED", json.dumps(manifest))


if __name__ == "__main__":
    main()
