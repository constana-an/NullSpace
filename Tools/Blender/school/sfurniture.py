"""School furniture and lettering for the room compiler (chapter 4, School_v1, P1c).

Furniture: level-JSON Block fixtures whose id starts with a look name (`<Look>_<room>_<nn>`, Documentation/GDD/c4/
Furniture_v0.1.md) are drawn INSIDE their block box (the collider; relief rule: at most 5 mm outside), facing the
direction the furniture manifest gives (id -> faces), else toward the room's blackboard wall. Looks:
  SchoolDesk     double desk (wood top, book box, steel tube legs) + two four-legged stools behind it
  SchoolPodium   low teacher's platform (floor boards, painted carcass, rounded nosing)
  SchoolLectern  teacher's desk (讲桌) standing on the podium: framed front, drawers, chalk box, eraser
  LabBench       lab bench: black top with a recessed sink and tap, white cabinet doors with handles
  SchoolCabinet  cabinet: framed upper doors with shelves of bottles behind them, solid lower doors
  DeskStack      two desks stacked (the upper one upside down), stools behind
All are fine models from smodels.py primitives (bevels, round legs, lathed bottles), lit per vertex.
Board_* blocks (display boards) stay in compile_school_room.display_boards.

Lettering (contract §2.7): Noto Sans SC Regular / Bold static instances made by font_instances.py from the local
variable font, and the motto 止於至善 from LocalFonts/SEU_Motto/motto_horizontal.svg (the four characters' paths only).
Sources are local only and never copied into Assets; the compiled meshes are. A missing source raises.
Coordinates: Blender room-local (x = Unity x, y = Unity z, z = up), origin = floor centre.
"""
import math
import os

import bpy
from mathutils import Matrix, Vector

import sgeom as G
import smodels as M
import spalette as P

V = Vector
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "../../.."))
FONT_DIR = os.path.join(ROOT, "LocalFonts/NotoSansSC/instances")
MOTTO_SVG = os.path.join(ROOT, "LocalFonts/SEU_Motto/motto_horizontal.svg")
FACING = {"North": V((0, 1, 0)), "South": V((0, -1, 0)), "East": V((1, 0, 0)), "West": V((-1, 0, 0))}
LOOKS = ("SchoolDesk", "SchoolPodium", "SchoolLectern", "LabBench", "SchoolCabinet", "DeskStack")


def look_of(fixture_id):
    head = fixture_id.split("_", 1)[0]
    return head if head in LOOKS else None


# ------------------------------------------------------------------------------------------------ frame

def item_frame(fixture, faces):
    """(Xf, length, width, height) of a fixture block: x = the facing (front = +x), y across, z up; origin = bottom
    centre of the block (the collider)."""
    c, s = fixture["center"], fixture["size"]
    base = V((c["x"], c["z"], c["y"] - s["y"] / 2))
    f = FACING.get(faces or "", V((-1, 0, 0)))
    along_x = abs(f.x) > 0.5
    length = s["x"] if along_x else s["z"]
    width = s["z"] if along_x else s["x"]
    return M.Xf(base, f, V((-f.y, f.x, 0)), (0, 0, 1)), length, width, s["y"]


# ------------------------------------------------------------------------------------------------ looks
# Every look is modelled INSIDE its block (checked by the compiler, 5 mm). Dimensions in metres.

DESK_DEPTH = 0.44
DESK_H = 0.75
STOOL_H = 0.45


def desk(buf, xf, W, u1):
    """A double desk (双人课桌) whose front edge is at x = u1: wooden top with an eased edge, a wooden book box
    (桌斗) open toward the pupils with a middle divider, four square steel tube legs with foot caps, side rails
    and a front stretcher."""
    u0 = u1 - DESK_DEPTH
    hw = W / 2
    zt = DESK_H
    M.rbox(buf, xf, (u0, -hw, zt - 0.022), (u1, hw, zt), "desk_wood", r=0.006, cell=(0.11, 0.12, None), skip=("-z",))
    # book box: bottom, front (class side), two ends, divider; open at -x. 12 mm boards, touching the top's underside
    b0, b1 = zt - 0.022 - 0.15, zt - 0.022
    bu0, bu1, ba = u0 + 0.03, u1 - 0.025, hw - 0.05
    th = 0.012
    M.rbox(buf, xf, (bu0, -ba, b0), (bu1, ba, b0 + th), "desk_box", r=0.0, cell=(0.2, 0.28, None))
    M.rbox(buf, xf, (bu1 - th, -ba, b0 + th), (bu1, ba, b1), "desk_box", r=0.0, cell=(None, 0.28, None), skip=("-z", "+z"))
    for a in (-ba, -th / 2, ba - th):
        M.rbox(buf, xf, (bu0, a, b0 + th), (bu1 - th, a + th, b1), "desk_box", r=0.0, cell=(0.2, None, None), skip=("-z", "+z", "+x"))
    # legs: 25 mm square tube, under the book box
    lg = 0.025
    for sa in (-1, 1):
        a0 = sa * (ba - 0.035) - lg / 2
        for ux in (bu0 + 0.02, bu1 - 0.02 - lg):
            M.rbox(buf, xf, (ux, a0, 0.012), (ux + lg, a0 + lg, b0), "desk_steel", r=0.0, cell=(None, None, 0.3), skip=("-z", "+z"))
            M.rbox(buf, xf, (ux - 0.002, a0 - 0.002, 0.0), (ux + lg + 0.002, a0 + lg + 0.002, 0.012), "rubber", r=0.0, skip=("-z",))
        # side rail between the two legs
        M.rbox(buf, xf, (bu0 + 0.02 + lg, a0 + 0.003, 0.11), (bu1 - 0.02 - lg, a0 + lg - 0.003, 0.13), "desk_steel", r=0.0,
               cell=(0.2, None, None), skip=("-x", "+x"))
    # front stretcher between the two front legs
    ux = bu1 - 0.02 - lg
    M.rbox(buf, xf, (ux + 0.003, -(ba - 0.035) + lg / 2, 0.11), (ux + lg - 0.003, (ba - 0.035) - lg / 2, 0.13), "desk_steel",
           r=0.0, cell=(None, 0.4, None), skip=("-y", "+y"))


def stool(buf, xf):
    """A square stool (方凳), origin = centre on the floor: wooden seat, four splayed round steel legs with rubber
    feet, a ring of stretchers."""
    su, sa = 0.13, 0.15           # seat half size
    M.rbox(buf, xf, (-su, -sa, STOOL_H - 0.024), (su, sa, STOOL_H), "desk_wood", r=0.007, cell=(0.13, 0.15, None), skip=("-z",))
    # apron under the seat
    M.rbox(buf, xf, (-su + 0.02, -sa + 0.02, STOOL_H - 0.054), (su - 0.02, sa - 0.02, STOOL_H - 0.024), "desk_steel", r=0.0,
           skip=("+z",))
    tops, feet = [], []
    for qx in (-1, 1):
        for qy in (-1, 1):
            top = V((qx * (su - 0.032), qy * (sa - 0.032), STOOL_H - 0.054))
            foot = V((qx * (su - 0.006), qy * (sa - 0.006), 0.012))
            M.cyl(buf, xf, foot, top, 0.011, "desk_steel", seg=6, ring=0.5, caps=(False, False))
            M.cyl(buf, xf, (foot.x, foot.y, 0.0), foot, 0.014, "rubber", seg=6, caps=(False, True))
            tops.append(top)
            feet.append(foot)
    # stretchers at 0.16 m
    k = (0.16 - 0.012) / (STOOL_H - 0.054 - 0.012)
    pts = [feet[i] + (tops[i] - feet[i]) * k for i in range(4)]
    for (i, j) in ((0, 1), (1, 3), (3, 2), (2, 0)):
        d = (pts[j] - pts[i]).normalized()
        M.cyl(buf, xf, pts[i] + d * 0.011, pts[j] - d * 0.011, 0.007, "desk_steel", seg=5, ring=1.0, caps=(False, False))


def school_desk(buf, xf, L, W, H):
    desk(buf, xf, W, L / 2)
    for s in (-1, 1):
        stool(buf, xf.at((-L / 2 + 0.145, s * W / 4, 0)))


def podium(buf, xf, L, W, H):
    """Teacher's platform (讲台): a painted carcass, floor boards running along it with narrow gaps, a rounded
    nosing on the front edge."""
    M.rbox(buf, xf, (-L / 2, -W / 2, 0), (L / 2, W / 2, H - 0.022), "podium_side", r=0.003, cell=(0.3, 0.3, None),
           keys={"+z": "lectern_dark"}, skip=("-z",))
    n = max(4, round((L - 0.07) / 0.115))
    bw = (L - 0.07) / n
    for i in range(n):
        x0 = -L / 2 + i * bw
        M.rbox(buf, xf, (x0 + 0.0015, -W / 2, H - 0.022), (x0 + bw - 0.0015, W / 2, H), "podium_top", r=0.0015,
               cell=(None, 0.2, None), skip=("-z",))
    M.rbox(buf, xf, (L / 2 - 0.07 + 0.0015, -W / 2, H - 0.03), (L / 2, W / 2, H), "podium_nosing", r=0.01, seg=2,
           cell=(None, 0.2, None), skip=("-z",))


def pull(buf, xf, p, along, out, length=0.09, key="nosing"):
    """A bow handle: two posts and a bar, standing `out` from the surface at p, running `along`."""
    p, a, o = V(p), V(along).normalized(), V(out).normalized()
    h = length / 2
    M.tube(buf, xf, [p - a * h, p - a * h + o * 0.022, p + a * h + o * 0.022, p + a * h], 0.004, key, seg=6, bend=0.008,
           caps=(False, False))


def lectern(buf, xf, L, W, H):
    """Teacher's desk (讲桌) on the podium: an overhanging top with a round edge, a framed two-panel front toward the
    class, a drawer row and an open shelf on the teacher's side, a dark plinth; a chalk box and an eraser on top
    (the top sits 4.5 cm below the block's top so they stay inside the block)."""
    ht = H - 0.045
    M.rbox(buf, xf, (-L / 2, -W / 2, ht - 0.03), (L / 2, W / 2, ht), "lectern_top", r=0.009, seg=2, cell=(0.1, 0.1, None))
    x0, x1, hw = -L / 2 + 0.035, L / 2 - 0.03, W / 2 - 0.035
    z0, z1 = 0.06, ht - 0.03
    th = 0.018
    M.rbox(buf, xf, (x0 + 0.03, -hw + 0.03, 0), (x1 - 0.03, hw - 0.03, z0), "lectern_dark", r=0.002, skip=("-z", "+z"))
    for a in (-hw, hw - th):                                                     # sides
        M.rbox(buf, xf, (x0, a, z0), (x1, a + th, z1), "lectern", r=0.003, cell=(0.2, None, 0.2))
    M.rbox(buf, xf, (x1 - th, -hw + th, z0), (x1, hw - th, z1), "lectern", r=0.0, skip=("+x", "-y", "+y"))   # front (back face)
    # the two front panels as seen inside the raised frame (no corner under the frame: vertex light stays clean)
    for (a0, a1) in ((-hw + 0.004 + 0.055, -0.0275), (0.0275, hw - 0.004 - 0.055)):
        M.plate(buf, xf, (x1, a0, z0 + 0.075), (0, a1 - a0, 0), (0, 0, z1 - z0 - 0.15), "lectern", cell=0.2, normal=(1, 0, 0))
    M.rbox(buf, xf, (x0, -hw + th, z0), (x1 - th, hw - th, z0 + th), "lectern", r=0.002, cell=(0.2, 0.3, None))  # bottom
    # raised frame on the front: two panels
    fw, fp = 0.055, 0.008
    for (a0, a1, c0, c1) in ((-hw, hw, z0 + 0.02, z0 + 0.02 + fw), (-hw, hw, z1 - 0.02 - fw, z1 - 0.02)):
        M.rbox(buf, xf, (x1, a0 + 0.004, c0), (x1 + fp, a1 - 0.004, c1), "lectern_trim", r=0.003, cell=(None, 0.3, None), skip=("-x",))
    for a in (-hw + 0.004, -fw / 2, hw - 0.004 - fw):
        M.rbox(buf, xf, (x1, a, z0 + 0.02 + fw), (x1 + fp, a + fw, z1 - 0.02 - fw), "lectern_trim", r=0.003,
               cell=(None, None, 0.3), skip=("-x",))
    # teacher's side: drawer row over an open shelf
    dz0 = z1 - 0.15
    M.rbox(buf, xf, (x0, -hw + th, dz0 - th), (x1 - th, hw - th, dz0), "lectern", r=0.002, cell=(0.2, 0.3, None))
    M.rbox(buf, xf, (x0 + 0.02, -hw + th, 0.42), (x1 - th, hw - th, 0.42 + th), "lectern", r=0.002, cell=(0.2, 0.3, None))
    dw = (2 * hw - 2 * th - 0.012) / 2
    for k in range(2):
        a0 = -hw + th + 0.004 + k * (dw + 0.004)
        M.rbox(buf, xf, (x0, a0, dz0 + 0.004), (x0 + th, a0 + dw - 0.004, z1 - 0.004), "lectern_top", r=0.003, cell=(None, 0.2, None))
        pull(buf, xf, (x0, a0 + dw / 2, (dz0 + z1) / 2), (0, 1, 0), (-1, 0, 0))
    # chalk box (open, sticks inside) and an eraser on the top
    cx, ca = -0.05, hw - 0.28
    bx, ba_, bh, t = 0.05, 0.035, 0.032, 0.004
    for (lo, hi) in (((cx - bx, ca - ba_, ht), (cx + bx, ca + ba_, ht + t)),
                     ((cx - bx, ca - ba_, ht + t), (cx - bx + t, ca + ba_, ht + bh)), ((cx + bx - t, ca - ba_, ht + t), (cx + bx, ca + ba_, ht + bh)),
                     ((cx - bx + t, ca - ba_, ht + t), (cx + bx - t, ca - ba_ + t, ht + bh)),
                     ((cx - bx + t, ca + ba_ - t, ht + t), (cx + bx - t, ca + ba_, ht + bh))):
        M.rbox(buf, xf, lo, hi, "chalk_box", r=0.0)
    for i, key in enumerate(("chalk", "chalk", "chalk_yellow", "chalk", "chalk_pink")):
        a = ca - ba_ + t + 0.007 + i * 0.0115
        M.cyl(buf, xf, (cx - bx + t + 0.004, a, ht + t + 0.0055), (cx + bx - t - 0.012 - 0.006 * (i % 3), a, ht + t + 0.0055), 0.005,
              key, seg=6, ring=1.0)
    ex, ea = 0.08, hw - 0.5
    M.rbox(buf, xf, (ex - 0.055, ea - 0.025, ht), (ex + 0.055, ea + 0.025, ht + 0.014), "felt", r=0.003)
    M.rbox(buf, xf, (ex - 0.055, ea - 0.025, ht + 0.014), (ex + 0.055, ea + 0.025, ht + 0.03), "lectern", r=0.004)


def lab_bench(buf, xf, L, W, H):
    """A double-sided lab bench: a black epoxy top with a chamfered rim and a real recessed sink (drain, a gooseneck
    tap that stays below the top), white cabinet doors with bow handles on both long sides, a recessed plinth."""
    tz = H - 0.035
    hole = (-0.19, 0.19, W / 2 - 0.66, W / 2 - 0.24)
    M.slab_with_hole(buf, xf, (-L / 2, -W / 2, tz), (L / 2, W / 2, H), hole, "lab_top", ch=0.005, cell=0.15, under=True)
    M.basin(buf, xf, hole, H, 0.17, "lab_sink")
    M.lathe(buf, xf, (0, (hole[2] + hole[3]) / 2, H - 0.17), (0, 0, 1), [(0.0, 0.002), (0.022, 0.002), (0.028, 0.0005)], "nosing", seg=12)
    # tap: rises at the back of the sink, bows over it
    ty = hole[3] - 0.035
    M.tube(buf, xf, [(0, ty, H - 0.17), (0, ty, H - 0.03), (0, ty - 0.13, H - 0.03), (0, ty - 0.13, H - 0.075)], 0.009, "nosing",
           seg=8, bend=0.04)
    M.cyl(buf, xf, (-0.03, ty, H - 0.1), (0.03, ty, H - 0.1), 0.006, "nosing", seg=6, ring=1.0)
    # gas / power plates (flush steel discs) on the top
    for a in (-W / 2 + 0.5, -0.1):
        M.lathe(buf, xf, (0, a, H), (0, 0, 1), [(0.0, 0.003), (0.035, 0.003), (0.04, 0.0)], "nosing", seg=14)
    # carcass, doors, plinth
    cx, cw = L / 2 - 0.07, W / 2 - 0.07
    M.rbox(buf, xf, (-cx, -cw, 0.1), (cx, cw, tz), "lab_cab", r=0.002, cell=(0.3, 0.4, 0.3), skip=("+z",))
    M.rbox(buf, xf, (-cx + 0.05, -cw + 0.03, 0), (cx - 0.05, cw - 0.03, 0.1), "lab_plinth", r=0.0, skip=("+z", "-z"))
    n = max(2, round(2 * cw / 0.58))
    dw = 2 * cw / n
    for side in (-1, 1):
        for k in range(n):
            a0 = -cw + k * dw + 0.003
            xs = (cx, cx + 0.016) if side > 0 else (-cx - 0.016, -cx)
            M.rbox(buf, xf, (xs[0], a0, 0.115), (xs[1], a0 + dw - 0.006, tz - 0.012), "lab_door", r=0.004,
                   cell=(None, 0.3, 0.3), skip=("-x",) if side > 0 else ("+x",))
            hx = cx + 0.016 if side > 0 else -cx - 0.016
            ha = a0 + (dw - 0.006) * (0.82 if k % 2 == 0 else 0.18)
            pull(buf, xf, (hx, ha, tz - 0.14), (0, 0, 1), (side, 0, 0), length=0.1)


def _bottle(buf, xf, p, kind, key):
    if kind == 0:      # reagent bottle with a stopper
        M.lathe(buf, xf, p, (0, 0, 1), [(0.0, 0.0), (0.032, 0.0), (0.034, 0.008), (0.034, 0.1), (0.014, 0.125), (0.014, 0.145),
                                        (0.018, 0.148), (0.018, 0.16), (0.0, 0.16)], key, seg=10, keys={5: "bottle_cap", 6: "bottle_cap", 7: "bottle_cap"})
    elif kind == 1:    # conical flask
        M.lathe(buf, xf, p, (0, 0, 1), [(0.0, 0.0), (0.042, 0.0), (0.045, 0.01), (0.014, 0.1), (0.014, 0.14), (0.017, 0.145), (0.012, 0.145)],
                key, seg=10)
    elif kind == 2:    # beaker
        M.lathe(buf, xf, p, (0, 0, 1), [(0.0, 0.0), (0.036, 0.0), (0.036, 0.09), (0.039, 0.095), (0.033, 0.095), (0.033, 0.006), (0.0, 0.006)],
                key, seg=10)
    else:              # tall jar (specimen)
        M.lathe(buf, xf, p, (0, 0, 1), [(0.0, 0.0), (0.045, 0.0), (0.045, 0.19), (0.04, 0.2), (0.047, 0.2), (0.047, 0.215), (0.0, 0.215)],
                key, seg=10, keys={4: "bottle_cap", 5: "bottle_cap"})


def cabinet(buf, xf, L, W, H, seed=0):
    """A wall cabinet: carcass with a recessed plinth, solid lower doors with bar handles, framed (glazed) upper doors
    with a glazing bar and knobs, shelves with bottles, flasks, beakers and jars behind them."""
    import random
    rng = random.Random(seed)
    th = 0.018
    x0, x1, hw = -L / 2, L / 2 - 0.05, W / 2      # doors 2 cm and handles 2.2 cm in front of x1 stay inside the block
    split = 0.82
    for a in (-hw, hw - th):
        M.rbox(buf, xf, (x0, a, 0.0), (x1, a + th, H), "cabinet", r=0.003, cell=(0.25, None, 0.3))
    M.rbox(buf, xf, (x0, -hw + th, H - th), (x1, hw - th, H), "cabinet", r=0.002, cell=(0.25, 0.3, None))
    M.rbox(buf, xf, (x0, -hw + th, 0.08), (x1, hw - th, 0.08 + th), "cabinet", r=0.002, cell=(0.25, 0.3, None))
    M.rbox(buf, xf, (x0, -hw + th, split - th), (x1, hw - th, split), "cabinet", r=0.002, cell=(0.25, 0.3, None))
    M.rbox(buf, xf, (x0, -hw + th, 0.08 + th), (x0 + 0.008, hw - th, H - th), "cabinet_back", r=0.0, cell=(None, 0.3, 0.3),
           skip=("-x",))
    M.rbox(buf, xf, (x0 + 0.02, -hw + th, 0.0), (x1 - 0.04, hw - th, 0.08), "lab_plinth", r=0.0, skip=("+z", "-z", "-x"))
    inner = 2 * hw - 2 * th
    nd = max(2, 2 * round(inner / 1.0)) if inner > 0.75 else 1
    dw = inner / nd
    shelves = [split + (H - th - split) * k / 3 for k in (1, 2)]
    for zs in shelves:
        M.rbox(buf, xf, (x0 + 0.008, -hw + th, zs - 0.014), (x1 - 0.03, hw - th, zs), "cabinet", r=0.0, cell=(0.2, 0.3, None))
    keys = ("bottle_brown", "bottle_clear", "bottle_blue", "bottle_green")
    for zs in [split] + shelves:
        a = -hw + th + 0.07
        while a < hw - th - 0.07:
            kind = rng.randrange(4)
            if zs + 0.24 < H - th or kind != 3:
                _bottle(buf, xf, (x0 + 0.1 + rng.uniform(0.0, 0.22), a, zs), kind, keys[rng.randrange(4)])
            a += rng.uniform(0.1, 0.19)
    fx0, fx1 = x1, x1 + 0.02
    for k in range(nd):
        a0, a1 = -hw + th + k * dw + 0.002, -hw + th + (k + 1) * dw - 0.002
        # lower solid door
        M.rbox(buf, xf, (fx0, a0, 0.085), (fx1, a1, split - 0.003), "cabinet_door", r=0.004, cell=(None, 0.3, 0.3), skip=("-x",))
        hinge_left = (k % 2 == 0) or nd == 1
        ha = a1 - 0.05 if hinge_left else a0 + 0.05
        pull(buf, xf, (fx1, ha, split - 0.2), (0, 0, 1), (1, 0, 0), length=0.11)
        # upper framed door: stiles, rails, one glazing bar
        z0, z1 = split + 0.003, H - 0.004
        st = 0.045
        for (b0, b1) in ((a0, a0 + st), (a1 - st, a1)):
            M.rbox(buf, xf, (fx0, b0, z0), (fx1, b1, z1), "cabinet_door", r=0.003, cell=(None, None, 0.3))
        for (c0, c1) in ((z0, z0 + st), (z1 - st, z1), ((z0 + z1) / 2 - 0.012, (z0 + z1) / 2 + 0.012)):
            M.rbox(buf, xf, (fx0 + 0.001, a0 + st, c0), (fx1 - 0.001, a1 - st, c1), "cabinet_door", r=0.003, cell=(None, 0.3, None),
                   skip=("-y", "+y"))
        M.lathe(buf, xf, (fx1, ha + (0.027 if not hinge_left else -0.027), (z0 + z1) / 2 - 0.1), (1, 0, 0),
                [(0.005, 0.0), (0.005, 0.012), (0.011, 0.014), (0.011, 0.02), (0.0, 0.022)], "nosing", seg=10)


def desk_stack(buf, xf, L, W, H):
    """Desks pushed aside: one desk, a second upside down on it, two stools behind with two more upturned on them."""
    desk(buf, xf, W, L / 2)
    if H >= 1.5:
        desk(buf, M.Xf(xf.P((0, 0, 2 * DESK_H)), xf.x, xf.y, -xf.z), W, L / 2)
    for s in (-1, 1):
        p = (-L / 2 + 0.145, s * W / 4, 0)
        stool(buf, xf.at(p))
        if H >= 2 * STOOL_H:
            top = xf.at((p[0], p[1], 2 * STOOL_H))
            stool(buf, M.Xf(top.o, top.x, top.y, -top.z))


BUILDERS = {"SchoolDesk": school_desk, "SchoolPodium": podium, "SchoolLectern": lectern, "LabBench": lab_bench,
            "SchoolCabinet": cabinet, "DeskStack": desk_stack}


def place_furniture(R, buf, manifest_room, report):
    """Draws every look fixture of the room; returns the drawn ids (Unity hides their plain block renderer)."""
    faces = {it["id"]: it.get("faces") for it in (manifest_room or {}).get("items", [])}
    board = (manifest_room or {}).get("boardWall")
    drawn, fallback = [], []
    for f in R.fixtures:
        if f.get("type", "Block") != "Block":
            continue
        look = f.get("look") or look_of(f["id"])
        if look not in BUILDERS:
            continue
        side = faces.get(f["id"])
        if side is None:
            side = board or "West"
            fallback.append(f["id"])
        xf, length, width, height = item_frame(f, side)
        if look == "SchoolCabinet":
            cabinet(buf, xf, length, width, height, seed=sum(map(ord, f["id"])))
        else:
            BUILDERS[look](buf, xf, length, width, height)
        drawn.append(f["id"])
    report["furnitureFacingFallback"] = fallback
    return drawn


# ------------------------------------------------------------------------------------------------ lettering

_FONTS = {}


def font(bold):
    name = "NotoSansSC-Bold.ttf" if bold else "NotoSansSC-Regular.ttf"
    path = os.path.join(FONT_DIR, name)
    if not os.path.exists(path):
        raise FileNotFoundError(f"lettering source missing: {path} (run python3 Tools/Blender/school/font_instances.py; "
                                f"the variable font itself is LocalFonts/NotoSansSC/NotoSansSC-wght.ttf)")
    if name not in _FONTS:
        _FONTS[name] = bpy.data.fonts.load(path, check_existing=True)
    return _FONTS[name]


def _mesh_of(ob):
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    me.calc_loop_triangles()
    return me


def text_tris(text, bold=False):
    """Triangles of a text line in em units (x right, y up), with the line's bounds; raises on missing glyphs."""
    f = font(bold)
    tofu = _glyph_sig("", f)
    missing = sorted(ch for ch in set(text) if not ch.isspace() and _glyph_sig(ch, f) == tofu)
    if missing:
        raise ValueError(f"font {f.name} lacks {''.join(missing)} in {text!r}")
    return _nonzero_tris(text, f)


def _nonzero_tris(text, f):
    """Text fill with the NONZERO rule. The variable font's instances keep overlapping stroke contours, and Blender
    fills curves even-odd (overlaps became holes: strokes went missing). Each contour becomes a thin prism; outer
    contours (clockwise in TrueType) are unioned, counters (counter-clockwise) subtracted, and the top faces kept."""
    cu = bpy.data.curves.new("txt", "FONT")
    cu.body = text
    cu.font = f
    cu.size = 1.0
    cu.align_x = "CENTER"
    cu.resolution_u = 4
    ob = bpy.data.objects.new("txt", cu)
    bpy.context.scene.collection.objects.link(ob)
    curve = bpy.data.curves.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get())) \
        if hasattr(bpy.data.curves, "new_from_object") else None
    contours = []
    if curve is None:
        # convert through the operator (works in background mode with a view layer)
        bpy.ops.object.select_all(action="DESELECT")
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.convert(target="CURVE")
        curve = ob.data
    for sp in curve.splines:
        pts = [(p.co.x, p.co.y) for p in sp.bezier_points] if sp.type == "BEZIER" else [(p.co.x, p.co.y) for p in sp.points]
        if len(pts) < 3:
            continue
        if sp.type == "BEZIER":
            # sample the Bezier segments (resolution 4)
            bp = sp.bezier_points
            pts = []
            n = len(bp)
            for i in range(n):
                p0, p1, p2, p3 = bp[i].co, bp[i].handle_right, bp[(i + 1) % n].handle_left, bp[(i + 1) % n].co
                for k in range(3):
                    t = k / 3
                    q = (1 - t) ** 3 * p0 + 3 * (1 - t) ** 2 * t * p1 + 3 * (1 - t) * t * t * p2 + t ** 3 * p3
                    pts.append((q.x, q.y))
        area = sum(pts[i][0] * pts[(i + 1) % len(pts)][1] - pts[(i + 1) % len(pts)][0] * pts[i][1] for i in range(len(pts))) / 2
        contours.append((pts, area))
    bpy.data.objects.remove(ob)
    if not contours:
        return []
    # orientation of outer contours: the sign of the largest contour
    outer_sign = 1 if max(contours, key=lambda c: abs(c[1]))[1] > 0 else -1

    def prism(pts, name, h):
        me = bpy.data.meshes.new(name)
        n = len(pts)
        verts = [(x, y, 0.0) for x, y in pts] + [(x, y, h) for x, y in pts]
        faces = [list(range(n))[::-1], list(range(n, 2 * n))] + [[i, (i + 1) % n, n + (i + 1) % n, n + i] for i in range(n)]
        me.from_pydata(verts, [], faces)
        me.update()
        o = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(o)
        return o
    outers = [prism(p, "o", 1.0) for (p, a) in contours if a * outer_sign > 0]
    holes = [prism(p, "h", 1.0) for (p, a) in contours if a * outer_sign <= 0]
    for o in outers + holes:   # consistent outward normals (orientation of the source contour varies)
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.select_all(action="DESELECT")
        o.select_set(True)
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.mesh.normals_make_consistent(inside=False)
        bpy.ops.object.mode_set(mode="OBJECT")
    base = outers[0]
    col_o = bpy.data.collections.new("outers")
    for o in outers[1:]:
        col_o.objects.link(o)
    if outers[1:]:
        m = base.modifiers.new("u", "BOOLEAN")
        m.operation, m.solver, m.operand_type, m.collection = "UNION", "EXACT", "COLLECTION", col_o
    if holes:
        col_h = bpy.data.collections.new("holes")
        for o in holes:
            col_h.objects.link(o)
        m = base.modifiers.new("d", "BOOLEAN")
        m.operation, m.solver, m.operand_type, m.collection = "DIFFERENCE", "EXACT", "COLLECTION", col_h
    me = bpy.data.meshes.new_from_object(base.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    me.calc_loop_triangles()
    tris = []
    for t in me.loop_triangles:
        if t.normal.z > 0.99 and all(abs(me.vertices[i].co.z - 1.0) < 1e-4 for i in t.vertices):
            tris.append([(me.vertices[i].co.x, me.vertices[i].co.y) for i in t.vertices])
    for o in outers + holes:
        bpy.data.objects.remove(o)
    return tris


def _glyph_sig(ch, f):
    cu = bpy.data.curves.new("probe", "FONT")
    cu.body = ch
    cu.font = f
    ob = bpy.data.objects.new("probe", cu)
    bpy.context.scene.collection.objects.link(ob)
    me = _mesh_of(ob)
    sig = (len(me.vertices), tuple(round(sum(v.co[i] for v in me.vertices), 3) for i in range(2)))
    bpy.data.objects.remove(ob)
    return sig


_MOTTO = None


def motto_tris():
    """The four characters 止於至善 from the SEU outline SVG: triangles in a unit-height frame (x centred)."""
    global _MOTTO
    if _MOTTO is not None:
        return _MOTTO
    if not os.path.exists(MOTTO_SVG):
        raise FileNotFoundError(f"motto source missing: {MOTTO_SVG}")
    before = set(bpy.data.objects)
    bpy.ops.import_curve.svg(filepath=MOTTO_SVG)
    new = [o for o in bpy.data.objects if o not in before and o.type == "CURVE"]
    tris = []
    for o in new:
        o.data.fill_mode = "BOTH"
        me = _mesh_of(o)
        mw = o.matrix_world
        for t in me.loop_triangles:
            tris.append([(mw @ me.vertices[i].co).to_2d() for i in t.vertices])
    for o in [o for o in bpy.data.objects if o not in before]:
        bpy.data.objects.remove(o)
    xs = [p.x for t in tris for p in t]
    ys = [p.y for t in tris for p in t]
    x0, x1, y0, y1 = min(xs), max(xs), min(ys), max(ys)
    h = y1 - y0
    _MOTTO = ([[((p.x - (x0 + x1) / 2) / h, (p.y - y0) / h) for p in t] for t in tris], (x1 - x0) / h, len(new))
    return _MOTTO


def put_tris(buf, w, tris, u_centre, v_base, scale, key, depth, y_shift=0.0):
    """Lay 2D triangles (x along the wall, y up) on wall w at `depth` in front of it."""
    n = V(w.OUT) * -1
    for t in tris:
        pts = [V(w.P(u_centre + x * scale, v_base + (y + y_shift) * scale, -depth)) for (x, y) in t]
        buf.poly(pts, key, n, P.BAKED, (V(w.U), V((0, 0, 1))))


def text_on_wall(buf, w, text, u_centre, v_base, cap, key, depth=0.004, bold=False):
    tris = text_tris(text, bold)
    ys = [y for t in tris for (_, y) in t] or [0, 1]
    y0 = min(ys)
    h = max(ys) - y0 or 1.0
    put_tris(buf, w, tris, u_centre, v_base, cap / h, key, depth, y_shift=-y0)
    xs = [x for t in tris for (x, _) in t] or [0, 0]
    return (max(xs) - min(xs)) * cap / h


def motto_on_wall(buf, w, u_centre, v_base, height, key, depth=0.004):
    tris, aspect, paths = motto_tris()
    put_tris(buf, w, tris, u_centre, v_base, height, key, depth)
    return aspect * height, paths
