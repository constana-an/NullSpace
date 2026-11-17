"""School room compiler (chapter 4, School_v1): level JSON + roomId -> a compiled, light-baked room for Unity.

  Blender -b --factory-startup -P Tools/Blender/school/compile_school_room.py -- <level.json> <roomId>
        [--density 16] [--samples 512] [--out <dir>]   (default Assets/_Project/Art/CompiledSchool/<levelId>/<roomId>)

Contract: Documentation/ArtBible/Chapter4_School_Direction.md section 2. Same architecture as the chapter 3 comic
compiler (an FBX + manifest whose hash covers the level JSON, the room id, the style version and these scripts;
Unity's Editor/SchoolLevelStyle.cs uses the room only while the hash matches, otherwise the base style's room stays).
Collision is never here.

Writes <out>/ :
  Room.fbx       object "Shell" (room-local metres; Blender x = Unity x, Blender y = Unity z, up = Unity y):
                   vertex colour = tint (sRGB), UV0 = metric texture coordinates, UV1 = light-map atlas,
                   UV2 = (texture id, surface mode 0 light-mapped / 1 emissive / 2 unlit / 4 vertex-lit),
                   UV3.x = blue of the vertex light (mode 4: red, green are in UV1). Walls, floor, ceiling and the
                   boards' writing surfaces are light-mapped; furniture, windows, lamps, frames are fine models
                   (smodels.py) lit per vertex
                 plus "Opening_<socketId>" marker quads and "Axis_X" / "Axis_Z" markers (FBX axis check in Unity)
  Light.exr      half-float irradiance (Cycles: the level's sun + sky + the room's lamps + bounce light), linear;
                 the shader multiplies albedo (texture x tint) by it. Neighbouring rooms are in the bake as hollow
                 shells (they block and bounce light), so a window that faces another room gets no sun.
  manifest.json  hash, sizes, timings, which windows are open bays / frosted, furniture blocks drawn by the shell

Room roles (by data, no per-room tables): gallery (Room_G*, N3G, BR3: open bays without glass, parapet + coping),
classroom (everything else 8 x 8: blackboard on a wall without openings, motto, clock, notice board), fixture Blocks
with an id starting "Board_" are drawn as display boards inside their block box.
Relief rule (contract section 1): nothing below 3 m stands more than 3 cm proud of a wall; hanging things stay
above 2.6 m; nothing enters a door opening's walk-through volume (checked, raises).
"""
import json
import math
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "../../.."))
sys.path.insert(0, HERE)

import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

import sfurniture as F  # noqa: E402
import sgeom as G  # noqa: E402
import smodels as M  # noqa: E402
import shash as H  # noqa: E402
import slayout as L  # noqa: E402
import spalette as P  # noqa: E402

V = Vector
STYLE_VERSION = H.STYLE_VERSION          # = SchoolLevelStyle.StyleVersion

DADO = 1.2           # dado height (contract: 1.2 m, a darker line on top)
DADO_LINE = 0.04
RELIEF = 0.03        # max relief below 3 m
HANG_MIN = 2.6
VERTEX_LIT = ("props", "furniture")     # buffers of fine parts, lit per vertex
BRASS_STEP = 1.0     # terrazzo brass grid (m)
BRASS_W = 0.008
FRAME_DEPTH = 0.05   # steel window frame depth (centred in the wall)


def _lf(path):
    return H.lf(path)


def script_version():
    return H.script_version(H.ROOM_SCRIPTS)


def room_hash(level_json, room_id):
    return H.input_hash(level_json, room_id)


FURNITURE_MANIFEST = os.path.join(ROOT, H.FURNITURE_MANIFEST)


def load_furniture_manifest():
    """{roomId: {kind, boardWall, backWall, slogan, items: [{id, look, faces, ...}]}} or {} when absent."""
    if not os.path.exists(FURNITURE_MANIFEST):
        return {}
    with open(FURNITURE_MANIFEST, encoding="utf-8") as f:
        return json.load(f).get("rooms", {})


def sun_travel(level):
    """Direction the sunlight travels, Blender axes (level sun.direction is Unity, toward the ground)."""
    d = level.get("sun", {}).get("direction", {"x": 0.5, "y": -1.0, "z": 0.5})
    return V((d["x"], d["z"], d["y"])).normalized()


# ------------------------------------------------------------------------------------------------ shell

def dado_keys(R):
    rgb = P.dado(R.floor_no)
    return ("rgb", rgb, P.TEX["DadoPaint"]), ("rgb", P.dado_line(R.floor_no), P.FLAT)


def outside_covered(R, others, p_local):
    """True when the point just outside the room (room-local) lies inside another room's outer box."""
    w = V(R.pos) + V(p_local)
    for o in others:
        lo = V(o.pos) - V((o.hx + o.t, o.hy + o.t, o.t))
        hi = V(o.pos) + V((o.hx + o.t, o.hy + o.t, o.H + o.t))
        if all(lo[i] - 1e-3 < w[i] < hi[i] + 1e-3 for i in range(3)):
            return True
    return False


def build_shell(R, B, others):
    hx, hy, H, t = R.hx, R.hy, R.H, R.t
    shell, frames = B["shell"], B["props"]
    dado, line = dado_keys(R)
    # floor: terrazzo, brass strips on a room-centred grid
    fh = [(h["x0"] + hx, h["x1"] + hx, h["y0"] + hy, h["y1"] + hy) for h in R.floor_holes]
    nx, ny = max(1, round(2 * hx / BRASS_STEP)), max(1, round(2 * hy / BRASS_STEP))
    sx, sy = 2 * hx / nx, 2 * hy / ny
    cx_ = [i * sx for i in range(1, nx)]
    cy_ = [j * sy for j in range(1, ny)]
    hw = BRASS_W / 2
    # brass strips are floor cells (same plane, same light-map island as the terrazzo they divide)
    ucut = [c + d for c in cx_ for d in (-hw, hw)]
    vcut = [c + d for c in cy_ for d in (-hw, hw)]

    plain = R.rot or R.side_gravity      # the cube turns, the shaft falls sideways: no floor finish on "the floor"

    def floor_key(u, v):
        if plain:
            return "plaster"
        if any(abs(u - c) < hw for c in cx_) or any(abs(v - c) < hw for c in cy_):
            return "brass"
        return "terrazzo"
    G.grid(shell, (-hx, -hy, 0), (1, 0, 0), (0, 1, 0), 2 * hx, 2 * hy, fh, floor_key, (0, 0, 1), ucuts=ucut, vcuts=vcut)
    for h in R.floor_holes:
        G.reveal(shell, (-hx, -hy, 0), (1, 0, 0), (0, 1, 0), (0, 0, -1),
                 (h["x0"] + hx, h["x1"] + hx, h["y0"] + hy, h["y1"] + hy), t, "reveal")
    # ceiling
    ch = [(h["x0"] + hx, h["x1"] + hx, h["y0"] + hy, h["y1"] + hy) for h in R.ceil_holes]
    G.grid(shell, (-hx, -hy, H), (1, 0, 0), (0, 1, 0), 2 * hx, 2 * hy, ch, lambda u, v: "ceiling", (0, 0, -1),
           ucuts=cx_, vcuts=cy_)
    for h in R.ceil_holes:
        G.reveal(shell, (-hx, -hy, H), (1, 0, 0), (0, 1, 0), (0, 0, 1),
                 (h["x0"] + hx, h["x1"] + hx, h["y0"] + hy, h["y1"] + hy), t, "reveal")
    # walls: plaster above the dado, floor colour paint below, a dark line on top of the dado
    for key in L.ORDER:
        w = R.walls[key]
        open_side = R.gallery and any(h.get("look") == "open" for h in R.wall_holes[key])

        def color(u, v, open_side=open_side, key=key):
            if R.side_gravity:     # decorated for its own gravity: the wall you land on is the terrazzo floor
                g = V(R.gravity)
                return "terrazzo" if V(R.walls[key].OUT).dot(g) > 0.5 else "plaster"
            if open_side or R.rot:
                return "plaster"   # parapet and columns: plain plaster inside; the cube: six faces alike
            if v < DADO - DADO_LINE:
                return dado
            if v < DADO:
                return line
            return "plaster"
        n_u = max(1, round(w.length / 1.0))
        G.grid(shell, w.o, w.U, (0, 0, 1), w.length, H, R.holes_uv(key), color, V(w.OUT) * -1,
               ucuts=[w.length * i / n_u for i in range(1, n_u)], vcuts=[DADO - DADO_LINE, DADO, 2.2, 3.2])
        for h in R.wall_holes[key]:
            rect = (h["u0"], h["u1"], h["v0"], h["v1"])
            floor_door = h["v0"] < 1e-3
            keys = {}
            if floor_door:
                keys["bottom"] = "terrazzo"
            if h["kind"] == "window":
                keys["bottom"] = "coping" if h["look"] == "open" else "sill"
            G.reveal(shell, w.o, w.U, (0, 0, 1), w.OUT, rect, t, "reveal", keys=keys)
            if h["kind"] == "window":
                window_frame(frames, R, w, h)
    # outside of the box: white strip tiles; skipped where a neighbouring room covers it. The cube's outside is
    # unlit (its bake has no sun or sky: it turns)
    out_mode = P.UNLIT if R.rot else P.BAKED
    for key in L.ORDER:
        w = R.walls[key]
        mid = w.P(w.length / 2, H / 2, t + 0.05)
        if outside_covered(R, others, mid):
            continue
        o = V(w.o) + V(w.OUT) * t - V(w.U) * t + V((0, 0, -t))
        holes = [(h["u0"] + t, h["u1"] + t, h["v0"] + t, h["v1"] + t) for h in R.wall_holes[key]]
        band = [t + H + t - 0.3]
        G.grid(shell, o, w.U, (0, 0, 1), w.length + 2 * t, H + 2 * t, holes,
               lambda u, v: "facade_band" if v > band[0] else "outer", w.OUT, vcuts=band, mode=out_mode)
        if R.gallery:
            for h in R.wall_holes[key]:
                if h.get("look") == "open":
                    gallery_coping(frames, w, h, t)
    if not outside_covered(R, others, (0, 0, H + t + 0.05)):
        rh = [(h["x0"] + hx + t, h["x1"] + hx + t, h["y0"] + hy + t, h["y1"] + hy + t) for h in R.ceil_holes]
        G.grid(shell, (-hx - t, -hy - t, H + t), (1, 0, 0), (0, 1, 0), 2 * (hx + t), 2 * (hy + t), rh,
               lambda u, v: "roof", (0, 0, 1), mode=out_mode)
    if not outside_covered(R, others, (0, 0, -t - 0.05)) and R.pos[2] > 0.5:
        bh = [(h["x0"] + hx + t, h["x1"] + hx + t, h["y0"] + hy + t, h["y1"] + hy + t) for h in R.floor_holes]
        G.grid(shell, (-hx - t, -hy - t, -t), (1, 0, 0), (0, 1, 0), 2 * (hx + t), 2 * (hy + t), bh,
               lambda u, v: "outer", (0, 0, -1), mode=out_mode)


def gallery_coping(buf, w, h, t):
    """Concrete coping on the parapet of an open gallery bay: 2.5 cm proud inside (relief rule), 6 cm outside."""
    rot = G.wall_rot(w)
    u0, u1, v0 = h["u0"], h["u1"], h["v0"]
    d0, d1 = -0.025, t + 0.06
    G.box(buf, w.P((u0 + u1) / 2, v0 + 0.03, (d0 + d1) / 2), (u1 - u0, d1 - d0, 0.06), "coping", rot=rot)


def window_frame(buf, R, w, h):
    """Steel window (钢窗) in the middle of the wall: an outer frame, mullions about every 0.75 m, a transom with
    fixed top lights, and under it one casement sash per bay (its own frame set toward the room, a glazing bar,
    two hinges and a lever handle). High corridor windows are fixed lights; frosted ones get opaque panes. An
    interior sill nosing (2.8 cm, relief rule) under windows that start below 2 m. Open gallery bays get nothing
    (their parapet coping is on the outside pass). Bars touch, they do not run through each other (vertex light)."""
    if h["look"] == "open":
        return
    xf = M.Xf(w.o, w.U, w.OUT, (0, 0, 1))        # x = along the wall, y = depth outward from the inner face, z = up
    u0, u1, v0, v1 = h["u0"], h["u1"], h["v0"], h["v1"]
    d = R.t / 2
    f, m, fd = 0.045, 0.04, FRAME_DEPTH
    width, height = u1 - u0, v1 - v0

    def bar(a0, a1, b0, b1, key="steel", dc=d, dd=fd, r=0.004, skip=()):
        M.rbox(buf, xf, (a0, dc - dd / 2, b0), (a1, dc + dd / 2, b1), key, r=r, cell=(0.7, None, 0.7), skip=skip)
    bar(u0, u1, v0, v0 + f)
    bar(u0, u1, v1 - f, v1)
    bar(u0, u0 + f, v0 + f, v1 - f, skip=("-z", "+z"))
    bar(u1 - f, u1, v0 + f, v1 - f, skip=("-z", "+z"))
    n = max(1, round(width / 0.75))
    edges = [u0 + f + (width - 2 * f) * i / n for i in range(n + 1)]
    vt = None
    if height > 1.2:
        vt = v1 - min(0.6, height * 0.28)
        bar(u0 + f, u1 - f, vt - m / 2, vt + m / 2, skip=("-x", "+x"))
    spans = [(v0 + f, vt - m / 2), (vt + m / 2, v1 - f)] if vt else [(v0 + f, v1 - f)]
    for i in range(1, n):
        for (b0, b1) in spans:
            bar(edges[i] - m / 2, edges[i] + m / 2, b0, b1, skip=("-z", "+z"))
    if vt:
        s, sd, sy = 0.032, 0.036, d - 0.014      # sash bars, set 14 mm toward the room
        for i in range(n):
            a0 = edges[i] + (m / 2 if i > 0 else 0) + 0.004
            a1 = edges[i + 1] - (m / 2 if i < n - 1 else 0) - 0.004
            b0, b1 = v0 + f + 0.004, vt - m / 2 - 0.004
            bar(a0, a1, b0, b0 + s, "sash", sy, sd, 0.003)
            bar(a0, a1, b1 - s, b1, "sash", sy, sd, 0.003)
            bar(a0, a0 + s, b0 + s, b1 - s, "sash", sy, sd, 0.003, ("-z", "+z"))
            bar(a1 - s, a1, b0 + s, b1 - s, "sash", sy, sd, 0.003, ("-z", "+z"))
            if b1 - b0 > 1.0:
                mid = (b0 + b1) / 2
                bar(a0 + s, a1 - s, mid - 0.009, mid + 0.009, "sash", sy, 0.022, 0.002, ("-x", "+x"))
            hinge_left = i % 2 == 0
            yi = sy - sd / 2                      # the sash's room-side face
            hu = (a0 + s / 2) if hinge_left else (a1 - s / 2)
            for hz in (b0 + 0.16, b1 - 0.16):
                M.cyl(buf, xf, (hu, yi - 0.006, hz - 0.03), (hu, yi - 0.006, hz + 0.03), 0.006, "sash", seg=8, ring=1.0)
            lu = (a1 - s / 2) if hinge_left else (a0 + s / 2)
            lz = b0 + min(0.75, (b1 - b0) * 0.45)
            M.rbox(buf, xf, (lu - 0.009, yi - 0.005, lz - 0.035), (lu + 0.009, yi, lz + 0.035), "handle", r=0.002, skip=("+y",))
            M.tube(buf, xf, [(lu, yi - 0.005, lz), (lu, yi - 0.024, lz), (lu, yi - 0.024, lz - 0.085)], 0.0045, "handle",
                   seg=6, bend=0.01, caps=(False, True))
    if h["look"] == "frosted":
        for side in (-1, 1):
            M.plate(buf, xf, (u0 + f, d + side * 0.006, v0 + f), (width - 2 * f, 0, 0), (0, 0, height - 2 * f), "frosted",
                    normal=(0, side, 0), mode=P.UNLIT)     # back-lit by the corridor: its own soft glow
    if v0 < 2.0:
        M.rbox(buf, xf, (u0 - 0.05, -0.028, v0 - 0.04), (u1 + 0.05, 0.0, v0), "sill", r=0.008, seg=2, cell=(0.4, None, None),
               skip=("+y",))


# ------------------------------------------------------------------------------------------------ props

def free_walls(R):
    """Walls without any opening, longest first."""
    return sorted([k for k in L.ORDER if not R.wall_holes[k]], key=lambda k: -R.walls[k].length)


WALL_KEY = {"North": "N", "East": "E", "South": "S", "West": "W"}


def wall_spans(R, key, v0, v1, margin=0.35):
    """Free stretches (u0, u1) of a wall between heights v0 and v1 (openings plus a margin cut out)."""
    w = R.walls[key]
    span = [(0.3, w.length - 0.3)]
    for h in R.wall_holes[key]:
        if h["v0"] < v1 and h["v1"] > v0:
            span = _cut(span, h["u0"] - margin, h["u1"] + margin)
    for z in R.label_zones[key]:           # nameplates, signs, progress lamps (Unity's own labels)
        if z["v0"] < v1 + 0.08 and z["v1"] > v0 - 0.08:
            span = _cut(span, z["u0"] - 0.12, z["u1"] + 0.12)
    return span


def board_box(B, w, c, bw, b0, b1, surface="board", seed=0):
    """A wall-hung board (<= 3 cm proud): the writing surface (light-mapped), an aluminium frame with eased edges,
    a chalk tray with a lip, chalk sticks and an eraser lying in it."""
    xf = M.wall_xf(w)                       # x = along the wall, y = into the room, z = up
    p = B["props"]
    B["shell"].quad(w.P(c - bw / 2 - 0.005, b0 - 0.005, -0.014), V(w.U) * (bw + 0.01), V((0, 0, b1 - b0 + 0.01)), surface, V(w.OUT) * -1)
    fw, fd = 0.045, 0.026
    for (z0, z1) in ((b1, b1 + fw), (b0 - fw, b0)):
        M.rbox(p, xf, (c - bw / 2 - fw, 0, z0), (c + bw / 2 + fw, fd, z1), "alu", r=0.005, seg=2, cell=(0.5, None, None), skip=("-y",))
    for (x0, x1) in ((c - bw / 2 - fw, c - bw / 2), (c + bw / 2, c + bw / 2 + fw)):
        M.rbox(p, xf, (x0, 0, b0), (x1, fd, b1), "alu", r=0.005, seg=2, cell=(None, None, 0.5), skip=("-y", "-z", "+z"))
    tz = b0 - fw - 0.02                      # tray: a ledge and a front lip
    M.rbox(p, xf, (c - bw / 2, 0, tz), (c + bw / 2, 0.03, tz + 0.01), "alu", r=0.002, cell=(0.5, None, None), skip=("-y",))
    M.rbox(p, xf, (c - bw / 2, 0.026, tz + 0.01), (c + bw / 2, 0.03, tz + 0.02), "alu", r=0.001, cell=(0.5, None, None), skip=("-z",))
    import random
    rng = random.Random(seed)
    for key in ("chalk", "chalk", "chalk_yellow", "chalk_pink", "chalk"):
        x = c + rng.uniform(-bw / 2 + 0.15, bw / 2 - 0.5)
        ln = rng.uniform(0.035, 0.075)
        M.cyl(p, xf, (x, 0.012, tz + 0.0147), (x + ln, 0.012 + rng.uniform(-0.004, 0.004), tz + 0.0147), 0.0045, key, seg=6, ring=1.0)
    ex = c + bw / 2 - 0.3
    M.rbox(p, xf, (ex, 0.003, tz + 0.01), (ex + 0.11, 0.025, tz + 0.02), "felt", r=0.002, skip=("-z",))
    M.rbox(p, xf, (ex, 0.003, tz + 0.02), (ex + 0.11, 0.025, tz + 0.034), "eraser_wood", r=0.003, skip=("-z",))


def wall_clock(p, w, c, cz, hour=3, minute=40):
    """A round wall clock: lathed rim and bezel, face, twelve hour marks, two hands, a centre cap."""
    xf = M.wall_xf(w)
    M.lathe(p, xf, (c, 0, cz), (0, 1, 0), [(0.205, 0.0), (0.205, 0.026), (0.197, 0.04), (0.18, 0.04), (0.172, 0.028), (0.09, 0.028),
                                           (0.0125, 0.028)], "clock_rim", seg=40, keys={4: "clock_face", 5: "clock_face"})
    for k in range(12):
        ang = 2 * math.pi * k / 12
        fr = xf.at((c, 0.0296, cz), x=(math.sin(ang), 0, math.cos(ang)), y=(0, 1, 0), z=(math.cos(ang), 0, -math.sin(ang)))
        wdt = 0.013 if k % 3 == 0 else 0.006
        M.plate(p, fr, (0.132, 0, -wdt / 2), (0.028 if k % 3 == 0 else 0.02, 0, 0), (0, 0, wdt), "clock_tick", normal=(0, 1, 0))
    for (ang, ln, wdt, y) in ((2 * math.pi * ((hour % 12) + minute / 60) / 12, 0.085, 0.014, 0.031),
                              (2 * math.pi * minute / 60, 0.125, 0.009, 0.0325)):
        fr = xf.at((c, y, cz), x=(math.sin(ang), 0, math.cos(ang)), y=(0, 1, 0), z=(math.cos(ang), 0, -math.sin(ang)))
        M.plate(p, fr, (0.014, 0, -wdt / 2), (ln - 0.014, 0, 0), (0, 0, wdt), "clock_tick", normal=(0, 1, 0))
    M.lathe(p, xf, (c, 0.028, cz), (0, 1, 0), [(0.012, 0.0), (0.012, 0.006), (0.0, 0.008)], "clock_tick", seg=12)


# chalk on the front board: housekeeping, never puzzle content (the board is decoration, not a hint)
# (text, cap height m, (left edge as a fraction of the board width from its centre, baseline as a fraction of its height))
FRONT_CHALK = [("11月15日  星期日", 0.17, (-0.47, 0.78)), ("值日生：第三组", 0.14, (-0.47, 0.56)),
               ("今日作业", 0.19, (0.04, 0.76)), ("1. 数学练习册 第23页", 0.13, (0.04, 0.52)),
               ("2. 背诵课文第三段", 0.13, (0.04, 0.32))]


def front_board(R, B, report, key, clock=True):
    """Front blackboard with chalk writing, the motto 止於至善 above it (calligraphy outlines) and a clock."""
    w = R.walls[key]
    rot = G.wall_rot(w)
    p = B["props"]
    spans = [s for s in wall_spans(R, key, 0.9, min(R.H, 3.4)) if s[1] - s[0] >= 2.6]
    if not spans:
        report["blackboard"] = None
        return
    a, b = max(spans, key=lambda s: s[1] - s[0])
    c = (a + b) / 2
    bw, b0, b1 = min(4.2, b - a - 0.4), 0.95, 2.15
    board_box(B, w, c, bw, b0, b1, seed=sum(map(ord, R.id)))
    for (text, cap, (fu, fv)) in FRONT_CHALK:
        width = sum(1.0 if ord(ch) > 0x2E80 else 0.55 for ch in text) * cap
        u = c + fu * bw + width / 2      # left-aligned at fu
        F.text_on_wall(B["decal"], w, text, u, b0 + (b1 - b0) * fv, cap, "chalk", depth=0.0255)
    # motto: dark brown-red calligraphy (never the signal red)
    mh = 0.3 if R.H >= 3.9 else 0.26
    mw, paths = F.motto_on_wall(B["decal"], w, c, b1 + 0.22, mh, "motto")
    report["motto"] = dict(text="止於至善", source="SEU_Motto/motto_horizontal.svg", paths=paths, width=round(mw, 2))
    # clock above the motto
    cz = b1 + 0.22 + mh + 0.36
    if clock and cz + 0.2 < R.H - 0.1:
        wall_clock(p, w, c, cz)
    report["blackboard"] = key


def back_board(R, B, report, key, slogan):
    """黑板报 on the back wall: a blackboard with a coloured chalk title, chalk-ruled panels and lines of small text,
    and the class slogan above it in gold letters on a wine-red board (not the signal red)."""
    w = R.walls[key]
    rot = G.wall_rot(w)
    p = B["props"]
    spans = [s for s in wall_spans(R, key, 0.9, 3.0) if s[1] - s[0] >= 2.2]
    if not spans:
        return False
    a, b = max(spans, key=lambda s: s[1] - s[0])
    c = (a + b) / 2
    bw, b0, b1 = min(3.6, b - a - 0.4), 0.95, 2.25
    board_box(B, w, c, bw, b0, b1, seed=sum(map(ord, R.id)) + 3)
    F.text_on_wall(B["decal"], w, "学习园地", c - bw / 2 + 0.55, b1 - 0.27, 0.17, "chalk_yellow", depth=0.0255, bold=True)
    import random
    rng = random.Random(sum(map(ord, R.id)) + 7)
    cols = ("chalk_pink", "chalk_blue", "chalk_yellow", "chalk")
    panels = [(-bw / 2 + 0.08, -bw / 2 + 1.1, b0 + 0.08, b1 - 0.36), (-bw / 2 + 1.2, bw / 2 - 1.2, b0 + 0.08, b1 - 0.1),
              (bw / 2 - 1.1, bw / 2 - 0.08, b0 + 0.08, b1 - 0.1)]
    for i, (u0, u1, v0, v1) in enumerate(panels):
        if u1 - u0 < 0.3:
            continue
        k = cols[i % len(cols)]
        for (x0, x1, y0, y1) in ((u0, u1, v1 - 0.012, v1), (u0, u1, v0, v0 + 0.012), (u0, u0 + 0.012, v0, v1), (u1 - 0.012, u1, v0, v1)):
            G.box(B["decal"], w.P(c + (x0 + x1) / 2, (y0 + y1) / 2, -0.0255), (x1 - x0, 0.002, y1 - y0), k, rot=rot, skip=("+y",))
        for line in range(int((v1 - v0 - 0.2) / 0.09)):
            y = v1 - 0.12 - line * 0.09
            ln = (u1 - u0 - 0.16) * rng.uniform(0.55, 0.95)
            G.box(B["decal"], w.P(c + u0 + 0.08 + ln / 2, y, -0.0255), (ln, 0.002, 0.018), "chalk", rot=rot, skip=("+y",))
    if slogan:
        strip(R, B, w, rot, c, slogan, 2.45)
    report["backBoard"] = key
    return True


def strip(R, B, w, rot, c, slogan, v0):
    """Gold letters on a wine-red board with a thin gold edge (slogan strip), sized to the text."""
    p = B["props"]
    xf = M.wall_xf(w)
    cap = 0.2
    width = sum(1.0 if ord(ch) > 0x2E80 else 0.55 for ch in slogan) * cap * 1.02 + 0.35
    hgt = cap + 0.16
    if v0 + hgt > R.H - 0.25:
        v0 = R.H - 0.25 - hgt
    # light-mapped (the lettering on it takes the light of the surface behind it)
    G.box(B["shell"], w.P(c, v0 + hgt / 2, -0.008), (width, 0.016, hgt), "slogan_board", rot=rot, skip=("+y",))
    for (z0, z1) in ((v0 + 0.018, v0 + 0.024), (v0 + hgt - 0.024, v0 + hgt - 0.018)):
        M.plate(B["decal"], xf, (c - width / 2 + 0.02, 0.0165, z0), (width - 0.04, 0, 0), (0, 0, z1 - z0), "slogan_gold", normal=(0, 1, 0))
    F.text_on_wall(B["decal"], w, slogan, c, v0 + 0.08, cap, "slogan_gold", depth=0.018, bold=True)
    return width


def banner(R, B, report, slogan, board_wall):
    """Classrooms whose back wall is taken by gameplay (502): the slogan strip hangs above 2.6 m on the widest free
    stretch of another wall (the wall opposite the blackboard first), clear of every opening."""
    cap = 0.2
    width = sum(1.0 if ord(ch) > 0x2E80 else 0.55 for ch in slogan) * cap * 1.02 + 0.35
    opposite = {"W": "E", "E": "W", "N": "S", "S": "N"}.get(board_wall)
    order = ([opposite] if opposite else []) + [k for k in L.ORDER if k not in (board_wall, opposite)]
    top = R.H - 0.2
    for key in order:
        spans = [s_ for s_ in wall_spans(R, key, 2.55, top, margin=0.25) if s_[1] - s_[0] >= width + 0.2]
        if not spans:
            continue
        a, b = max(spans, key=lambda s_: s_[1] - s_[0])
        w = R.walls[key]
        strip(R, B, w, G.wall_rot(w), (a + b) / 2, slogan, 2.64)
        report["banner"] = key
        return True
    return False


def plaque(R, B, report, slogan):
    """Rooms without boards (prep, store, specimen): the slogan as a white plate with dark red letters at 1.7 m."""
    best = None
    for key in L.ORDER:
        for (a, b) in wall_spans(R, key, 1.3, 2.2):
            if best is None or b - a > best[2] - best[1]:
                best = (key, a, b)
    if best is None:
        return
    key, a, b = best
    w = R.walls[key]
    p = B["props"]
    cap = 0.13
    width = sum(1.0 if ord(ch) > 0x2E80 else 0.55 for ch in slogan) * cap + 0.3
    if width > b - a:
        return
    c = (a + b) / 2
    G.box(B["shell"], w.P(c, 1.75, -0.006), (width, 0.012, cap + 0.14), "plaque", rot=G.wall_rot(w), skip=("+y",))
    F.text_on_wall(B["decal"], w, slogan, c, 1.75 - cap / 2, cap, "plaque_text", depth=0.014, bold=True)
    report["plaque"] = key


def room_lettering(R, B, report, info):
    """Boards, motto and slogans from the furniture manifest (Documentation/GDD/c4/Furniture_v0.1.json); rooms the
    manifest does not list keep the P1 rule (a blackboard on the longest wall without openings)."""
    if info is None:
        return         # no manifest entry (corridors, the cube: six faces alike, director 2026-11-16): no boards
    report["kind"] = info.get("kind")
    slogan = info.get("slogan")
    if info.get("boardWall"):
        front_board(R, B, report, WALL_KEY[info["boardWall"]])
    if info.get("backWall") and back_board(R, B, report, WALL_KEY[info["backWall"]], slogan):
        return
    if slogan and info.get("boardWall") and banner(R, B, report, slogan, WALL_KEY[info["boardWall"]]):
        return
    if slogan:
        plaque(R, B, report, slogan)
        if "plaque" not in report:
            banner(R, B, report, slogan, None)


def _cut(spans, a, b):
    out = []
    for (s0, s1) in spans:
        if b <= s0 or a >= s1:
            out.append((s0, s1))
            continue
        if a > s0:
            out.append((s0, a))
        if b < s1:
            out.append((b, s1))
    return out


def display_boards(R, B, report):
    """Fixture Blocks named Board_*: a floor-standing display board (posters both sides) drawn inside the block box;
    Unity hides the block's plain renderer (manifest 'furniture'). Legs are not modelled (v0.3 section 11)."""
    drawn = []
    for f in R.fixtures:
        if f.get("type", "Block") != "Block" or not f["id"].startswith("Board_"):
            continue
        c, s = f["center"], f["size"]
        lo = V((c["x"] - s["x"] / 2, c["z"] - s["z"] / 2, c["y"] - s["y"] / 2))
        hi = V((c["x"] + s["x"] / 2, c["z"] + s["z"] / 2, c["y"] + s["y"] / 2))
        size = hi - lo
        ctr = (lo + hi) / 2
        fb = B["furniture"]
        thin = 0 if size.x < size.y else 1      # axis of the board's thickness (Blender x or y)
        core = V(size)
        core[thin] -= 0.012                     # posters sit on the core, inside the block box
        M.rbox(fb, M.Xf(), tuple(ctr - core / 2), tuple(ctr + core / 2), "stand_panel", r=0.004, cell=(0.3, 0.3, 0.3))
        along = 1 - thin
        # floor-standing (director 2026-11-16: it read as a cupboard hanging in the air): a steel post under each
        # end, down to a foot plate. Posts are visual only (the block starts 1 m up: the beam passes under it).
        if lo.z > 0.2:
            for end in (0, 1):
                pc = V(ctr)
                pc[along] = lo[along] + 0.035 if end == 0 else hi[along] - 0.035
                if any(o is not f and o["id"].startswith("Board_") and max(o["size"]["x"], o["size"]["z"]) > size[along]
                       and abs(pc.x - o["center"]["x"]) <= o["size"]["x"] / 2 + 0.05 and abs(pc.y - o["center"]["z"]) <= o["size"]["z"] / 2 + 0.05
                       for o in R.fixtures if "center" in o):
                    continue           # the other board's end stands here
                pl, ph = V((pc.x - 0.025, pc.y - 0.025, 0.012)), V((pc.x + 0.025, pc.y + 0.025, lo.z))
                M.rbox(fb, M.Xf(), tuple(pl), tuple(ph), "desk_steel", r=0.004, cell=(None, None, 0.25), skip=("+z", "-z"))
                fl, fh = V((pc.x - 0.03, pc.y - 0.03, 0.0)), V((pc.x + 0.03, pc.y + 0.03, 0.012))
                fl[thin] -= 0.11
                fh[thin] += 0.11
                M.rbox(fb, M.Xf(), tuple(fl), tuple(fh), "desk_steel", r=0.003, skip=("-z",))
                R.visual_only.append((fl - V((0.006, 0.006, 0.006)), V((fh.x, fh.y, lo.z)) + V((0.006, 0.006, 0.006))))
        # poster panels on both faces, 4 mm proud, inside the block box (shrink the frame box by 6 mm)
        for side in (-1, 1):
            n = V((0, 0, 0))
            n[thin] = side
            for k in range(max(1, int(size[along] / 0.9))):
                pos = V(ctr)
                pos[thin] = ctr[thin] + side * (size[thin] / 2 - 0.002)
                cnt = max(1, int(size[along] / 0.9))
                pos[along] = lo[along] + size[along] * (k + 0.5) / cnt
                pos.z = ctr.z + 0.15
                sz = V((0, 0, 0))
                sz[thin] = 0.003
                sz[along] = size[along] / cnt - 0.12
                sz.z = min(1.6, size.z - 0.5)
                nrm = [0, 0, 0]
                nrm[thin] = side
                keep = ("+" if side > 0 else "-") + "xy"[thin]
                M.rbox(fb, M.Xf(), tuple(pos - sz / 2), tuple(pos + sz / 2), "paper" if k % 2 == 0 else "notice", r=0.0,
                       cell=(0.3, 0.3, 0.3), skip=tuple(n_ for n_ in ("+x", "-x", "+y", "-y", "+z", "-z") if n_ != keep))
        drawn.append(f["id"])
    report["furniture"] = drawn
    return drawn


def lamps(R, B, level, report):
    """Fluorescent battens on rods (classrooms: 2 x 3, perpendicular to the blackboard; galleries: one every ~4 m along
    the axis). Each batten = an emissive tube face + an area light for the bake. Kept clear of ceiling holes and of the
    gameplay beam's column below each ceiling aperture."""
    if R.rot or R.side_gravity:
        return flush_lamps(R, B, report)
    H = R.H
    drop = 0.7 if H >= 3.9 else 0.55
    zb = H - drop
    if zb < HANG_MIN + 0.05:
        zb = HANG_MIN + 0.05
    sun = sun_travel(level)
    beams = []
    for h in R.ceil_holes:
        if h["kind"] != "aperture":
            continue
        a = V(((h["x0"] + h["x1"]) / 2, (h["y0"] + h["y1"]) / 2, H))
        beams.append((a, a + sun * ((H - 0.0) / -sun.z)))

    def in_door_volume(x, y):
        for wk in L.ORDER:
            w = R.walls[wk]
            rel = V((x, y, 0)) - V(w.o)
            u, d_in = rel.dot(V(w.U)), -rel.dot(V(w.OUT))
            for h in R.wall_holes[wk]:
                if h["kind"] == "door" and h["v1"] > zb - 0.15 and h["u0"] - 0.1 < u < h["u1"] + 0.1 and d_in < 1.35:
                    return True
        return False

    def clear(x, y, along_x=True):
        ends = [(x + s * 0.65, y) if along_x else (x, y + s * 0.65) for s in (-1, 0, 1)]
        if any(in_door_volume(a, b) for (a, b) in ends):
            return False
        if abs(x) > R.hx - 0.6 or abs(y) > R.hy - 0.6:
            return False
        for h in R.ceil_holes + R.floor_holes:
            if h["x0"] - 0.8 < x < h["x1"] + 0.8 and h["y0"] - 0.8 < y < h["y1"] + 0.8:
                return False
        for (a, b) in beams:
            d = b - a
            tt = max(0.0, min(1.0, ((x - a.x) * d.x + (y - a.y) * d.y) / max(1e-6, d.x * d.x + d.y * d.y)))
            if math.hypot(x - a.x - tt * d.x, y - a.y - tt * d.y) < 1.0:
                return False
        return True
    spots = []
    if R.gallery:
        along_x = R.rx >= R.ry
        n = max(1, round(max(R.rx, R.ry) / 4.2))
        L_ = max(R.rx, R.ry)
        for i in range(n):
            s = -L_ / 2 + L_ * (i + 0.5) / n
            spots.append(((s, 0.0) if along_x else (0.0, s), along_x))
    else:
        board = report.get("blackboard") or "W"
        along_x = board in ("E", "W")      # tubes perpendicular to the blackboard wall
        for i in (-1, 0, 1):
            for j in (-1, 1):
                a, b = i * R.rx / 3.2, j * R.ry / 4.2
                if not along_x:
                    a, b = j * R.rx / 4.2, i * R.ry / 3.2
                spots.append(((a, b), along_x))
    lights = []
    p, g = B["props"], B["glow"]
    for ((x, y), along_x) in spots:
        if not clear(x, y, along_x):
            continue
        ln = 1.26
        xf = M.Xf((x, y, zb), (1, 0, 0) if along_x else (0, 1, 0), (0, 1, 0) if along_x else (-1, 0, 0), (0, 0, 1))
        hl = ln / 2
        M.rbox(p, xf, (-hl, -0.07, 0.0), (hl, 0.07, 0.05), "lamp_body", r=0.006, cell=(0.32, None, None))
        for s in (-1, 1):
            # reflector wings (both sides drawn), tube holders, the tube itself (emissive)
            for nz in (1, -1):
                M.plate(p, xf, (-hl, s * 0.07, 0.0), (ln, 0, 0), (0, s * 0.055, -0.032), "lamp_body", cell=0.32,
                        normal=(0, s * 0.5 * nz, nz))
            for e in (-1, 1):
                M.rbox(p, xf, (e * (hl - 0.012) - 0.012, s * 0.04 - 0.014, -0.034), (e * (hl - 0.012) + 0.012, s * 0.04 + 0.014, 0.0),
                       "lamp_body", r=0.002, skip=("+z",))
            M.cyl(g, xf, (-hl + 0.024, s * 0.04, -0.018), (hl - 0.024, s * 0.04, -0.018), 0.013, "tube", seg=8, ring=2.0,
                  caps=(False, False), mode=P.EMISSIVE)
        for s in (-0.42, 0.42):
            top = H - zb
            M.cyl(p, xf, (s * ln, 0, 0.05), (s * ln, 0, top - 0.022), 0.005, "lamp_rod", seg=6, ring=0.5, caps=(False, False))
            M.lathe(p, xf, (s * ln, 0, top), (0, 0, -1), [(0.032, 0.0), (0.032, 0.008), (0.012, 0.022), (0.0, 0.022)], "lamp_body", seg=12)
        tube = (ln - 0.06, 0.1) if along_x else (0.1, ln - 0.06)
        lights.append(((x, y, zb - 0.04), tube))
    report["lamps"] = len(lights)
    return lights


def flush_lamps(R, B, report):
    """Rooms without a fixed 'down': flush light panels (2.2 cm proud, relief rule) instead of pendant battens.
    The cube gets one on each of its six faces (they turn with the shell, contract section 2.4); the shaft gets
    a row along the wall opposite its gravity. Returns (position, size, direction) for the bake's area lights."""
    hx, hy, H = R.hx, R.hy, R.H
    faces = []     # (origin of the face frame, x tangent, y tangent, inward normal, half extents, holes in (x, y))
    if R.rot:
        faces.append((V((0, 0, 0)), V((1, 0, 0)), V((0, 1, 0)), V((0, 0, 1)), (hx, hy),
                      [(h["x0"], h["x1"], h["y0"], h["y1"]) for h in R.floor_holes]))
        faces.append((V((0, 0, H)), V((1, 0, 0)), V((0, 1, 0)), V((0, 0, -1)), (hx, hy),
                      [(h["x0"], h["x1"], h["y0"], h["y1"]) for h in R.ceil_holes]))
    for key in L.ORDER:
        w = R.walls[key]
        if R.side_gravity and V(w.OUT).dot(V(R.gravity)) > -0.5:
            continue
        faces.append((V(w.P(w.length / 2, H / 2, 0)), V(w.U), V((0, 0, 1)), V(w.OUT) * -1, (w.length / 2, H / 2),
                      [(h["u0"] - w.length / 2, h["u1"] - w.length / 2, h["v0"] - H / 2, h["v1"] - H / 2)
                       for h in R.wall_holes[key] + R.label_zones[key]]))
    lights = []
    p, g = B["props"], B["glow"]
    for (o, tx, ty, n, (ex, ey), holes) in faces:
        if R.side_gravity:
            spots = [(0.0, -ey + 2.0 + 4.0 * k) for k in range(int((2 * ey - 1.0) / 4.0) + 1)]
        else:
            spots = [(0.0, 0.0)]
        for (sx, sy) in spots:
            cands = [(sx, sy), (sx + 2.0, sy), (sx - 2.0, sy), (sx, sy + 2.0), (sx, sy - 2.0), (sx + 2.0, sy + 2.0), (sx - 2.0, sy - 2.0)]
            spot = next(((a, b) for (a, b) in cands if abs(a) < ex - 0.9 and abs(b) < ey - 0.5 and
                         not any(h0 - 0.9 < a < h1 + 0.9 and k0 - 0.5 < b < k1 + 0.5 for (h0, h1, k0, k1) in holes)), None)
            if spot is None:
                continue
            xf = M.Xf(o + tx * spot[0] + ty * spot[1], tx, ty, n)
            M.rbox(p, xf, (-0.62, -0.16, 0.0), (0.62, 0.16, 0.022), "lamp_body", r=0.005, cell=(0.32, None, None), skip=("-z",))
            M.plate(g, xf, (-0.57, -0.11, 0.0225), (1.14, 0, 0), (0, 0.22, 0), "tube", mode=P.EMISSIVE, normal=(0, 0, 1))
            lights.append((tuple(xf.P((0, 0, 0.03))), (1.14, 0.22), tuple(n)))
    report["lamps"] = len(lights)
    return lights


def label_hits(R, B):
    """Unity labels (nameplates, signs, lamp rows) that some wall prop or lettering of this room reaches into."""
    hits = set()
    for key in L.ORDER:
        w = R.walls[key]
        for z in R.label_zones[key]:
            for name in ("props", "decal", "furniture"):
                for v in B[name].verts:
                    rel = V(v) - V(w.o)
                    u, d_in = rel.dot(V(w.U)), -rel.dot(V(w.OUT))
                    if z["u0"] < u < z["u1"] and z["v0"] < v.z < z["v1"] and -0.05 < d_in < (0.6 if name == "furniture" else 0.1):
                        hits.add(f"{z['name']} ({name})")
                        break
    return sorted(hits)


def check_clearance(R, B, eps=1e-3):
    """Relief rule on every prop vertex (raises): below 3 m nothing more than 3 cm in front of a wall face;
    hanging things (more than 3 cm from every wall) at least 2.6 m up; nothing inside a door's walk-through volume."""
    hx, hy, H = R.hx, R.hy, R.H
    bad = []
    for key in ("props", "decal"):
        for v in B[key].verts:
            wall_d = min(v.x + hx, hx - v.x, v.y + hy, hy - v.y)
            floor_d = v.z
            if wall_d <= RELIEF + eps or floor_d <= (RELIEF if R.rot else 0.003) or v.z >= H - (RELIEF if R.rot else 0.02) - eps:
                pass
            elif v.z < HANG_MIN - eps:
                bad.append(("props", "free-standing below 2.6 m", tuple(round(c, 3) for c in v)))
            if floor_d <= (RELIEF if R.rot else 0.003):
                continue   # flush floor inlay (brass strips; the cube's light panels)
            for wk in L.ORDER:
                w = R.walls[wk]
                rel = V(v) - V(w.o)
                u, d_in = rel.dot(V(w.U)), -rel.dot(V(w.OUT))
                for h in R.wall_holes[wk]:
                    if h["kind"] == "door" and h["u0"] - 0.02 < u < h["u1"] + 0.02 and h["v0"] - 0.02 < v.z < h["v1"] + 0.02 \
                            and RELIEF < d_in < 1.2:
                        bad.append(("props", f"in door opening {h['socket']}", tuple(round(c, 3) for c in v)))
    for v in B["furniture"].verts:
        ok = any(all(a[i] <= v[i] <= b[i] for i in range(3)) for (a, b) in R.visual_only)
        for f in R.fixtures:
            if "center" not in f or "size" not in f:
                continue       # sensors, trays and other fixtures without a box
            c, s = f["center"], f["size"]
            if all(abs(v[i] - (c["x"], c["z"], c["y"])[i]) <= (s["x"], s["z"], s["y"])[i] / 2 + 0.005 for i in range(3)):
                ok = True
        if not ok:
            bad.append(("furniture", "outside its block", tuple(round(c, 3) for c in v)))
    if bad:
        raise RuntimeError(f"compile_school_room {R.id}: relief / clearance rule broken: {bad[:6]} (+{max(0, len(bad) - 6)})")


# ------------------------------------------------------------------------------------------------ neighbours

def neighbour_shells(level, R, radius=40.0):
    """Every other room within `radius` as a hollow shell (walls / floor / ceiling slabs with their openings): the bake
    sees them as occluders and bouncers. Room-local coordinates of R."""
    others = []
    buf = G.Buf("Occluders")
    for r in level["rooms"]:
        if r["roomId"] == R.id:
            continue
        if str(r.get("type", "Room")).lower() == "exterior":
            continue    # an exterior cell (the playground) is open ground: no shell, no cover (the backdrop draws it)
        o = L.Room(level, r)
        others.append(o)
        d = V(o.pos) - V(R.pos)
        if d.length > radius + max(o.rx, o.ry, o.H):
            continue
        t, H = o.t, o.H
        for key in L.ORDER:
            w = o.walls[key]
            # mid-plane of the wall slab, as a box per grid cell would be overkill: two faces (inner + outer)
            for depth, nrm in ((0.0, V(w.OUT) * -1), (t, V(w.OUT))):
                org = d + V(w.o) + V(w.OUT) * depth + (V((0, 0, -t)) if depth > 0 else V((0, 0, 0))) - (V(w.U) * t if depth > 0 else V((0, 0, 0)))
                ln = w.length + (2 * t if depth > 0 else 0)
                hh = H + (2 * t if depth > 0 else 0)
                sh = t if depth > 0 else 0.0
                holes = [(h["u0"] + sh, h["u1"] + sh, h["v0"] + sh, h["v1"] + sh) for h in o.wall_holes[key]]
                G.grid(buf, org, w.U, (0, 0, 1), ln, hh, holes, lambda u, v: "wall_grey", nrm)
        for (z, nrm, holes) in ((0.0, (0, 0, 1), o.floor_holes), (H, (0, 0, -1), o.ceil_holes),
                                (H + t, (0, 0, 1), o.ceil_holes), (-t, (0, 0, -1), o.floor_holes)):
            ext = t if z in (H + t, -t) else 0.0
            hs = [(h["x0"] + o.hx + ext, h["x1"] + o.hx + ext, h["y0"] + o.hy + ext, h["y1"] + o.hy + ext) for h in holes]
            G.grid(buf, d + V((-o.hx - ext, -o.hy - ext, z)), (1, 0, 0), (0, 1, 0), o.rx + 2 * ext, o.ry + 2 * ext, hs,
                   lambda u, v: "wall_grey" if z > 0 else "terrazzo", nrm)
    return others, buf


# ------------------------------------------------------------------------------------------------ bake

def albedo_material():
    m = bpy.data.materials.new("BakeAlbedo")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    d = nt.nodes.new("ShaderNodeBsdfDiffuse")
    a = nt.nodes.new("ShaderNodeAttribute")
    a.attribute_name = "Alb"
    nt.links.new(a.outputs["Color"], d.inputs["Color"])
    nt.links.new(d.outputs["BSDF"], out.inputs["Surface"])
    return m


# Afternoon sun, exposed for the room (director, P1c review: "too dark"): the sun patch stays the brightest thing,
# but the sky and the lit battens fill the room so white walls and the terrazzo read light (patch : shaded wall
# about 10 : 1 in the bake; SHD_School_Compiled then exposes the shaded wall to a light grey).
SUN_STRENGTH = 14.0     # W/m2 (Blender sun) at normal incidence
SUN_COLOUR = (1.0, 0.80, 0.56)   # warm afternoon: the patch must stay warm after the tone curve
SKY_TOP = (0.30, 0.48, 0.90)
SKY_HORIZON = (0.80, 0.85, 0.92)
SKY_STRENGTH = 2.2
GROUND = (0.45, 0.43, 0.40)
LAMP_POWER = 6.0       # W per batten: the lights are on, as in a real classroom in the afternoon


def setup_world(sc):
    w = bpy.data.worlds.new("Sky")
    w.use_nodes = True
    nt = w.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputWorld")
    bg = nt.nodes.new("ShaderNodeBackground")
    geo = nt.nodes.new("ShaderNodeNewGeometry")   # Incoming points back along the ray: sky direction = -Incoming
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    fac = nt.nodes.new("ShaderNodeMath")
    fac.operation = "MULTIPLY_ADD"
    fac.inputs[1].default_value = -0.5
    fac.inputs[2].default_value = 0.5
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    nt.links.new(geo.outputs["Incoming"], sep.inputs[0])
    nt.links.new(sep.outputs["Z"], fac.inputs[0])
    nt.links.new(fac.outputs[0], ramp.inputs["Fac"])
    ramp.color_ramp.interpolation = "LINEAR"
    e = ramp.color_ramp.elements
    e[0].position, e[0].color = 0.47, (*GROUND, 1)
    e[1].position, e[1].color = 1.0, (*SKY_TOP, 1)
    m = e.new(0.51)
    m.color = (*SKY_HORIZON, 1)
    nt.links.new(ramp.outputs["Color"], bg.inputs["Color"])
    bg.inputs["Strength"].default_value = SKY_STRENGTH
    nt.links.new(bg.outputs["Background"], out.inputs["Surface"])
    sc.world = w


def bake_vertex_light(vobjs):
    """Cycles light (direct + indirect, no albedo) to the face corners of the fine-part objects, then into their UVs:
    red, green -> "Light" (those faces have no atlas island), blue -> "VL" (SHD_School_Compiled mode 4)."""
    import numpy as np
    sc = bpy.context.scene
    bk = sc.render.bake
    bpy.ops.object.select_all(action="DESELECT")
    for o in vobjs:
        me = o.data
        vl = me.color_attributes.new("VLc", "FLOAT_COLOR", "CORNER")
        me.color_attributes.active_color = vl
        o.select_set(True)
    bpy.context.view_layer.objects.active = vobjs[0]
    bk.target = "VERTEX_COLORS"
    bk.use_pass_direct, bk.use_pass_indirect, bk.use_pass_color = True, True, False
    bpy.ops.object.bake(type="DIFFUSE")
    bk.target = "IMAGE_TEXTURES"
    stats = []
    for o in vobjs:
        me = o.data
        n = len(me.loops)
        c = np.empty(n * 4, np.float32)
        me.color_attributes["VLc"].data.foreach_get("color", c)
        c = np.nan_to_num(c.reshape(n, 4)[:, :3], nan=0.0, posinf=0.0, neginf=0.0)
        me.uv_layers["Light"].data.foreach_set("uv", c[:, :2].ravel())
        b = np.zeros((n, 2), np.float32)
        b[:, 0] = c[:, 2]
        me.uv_layers["VL"].data.foreach_set("uv", b.ravel())
        me.color_attributes.remove(me.color_attributes["VLc"])
        stats.append((o.name, n, float(c.mean()), float(np.percentile(c.mean(axis=1), 50)), float(c.max())))
    for (name, n, mean, med, mx) in stats:
        print(f"BAKE vertex {name}: corners {n} mean {mean:.3f} median {med:.3f} max {mx:.2f}")


def bake(targets, occluders, level, R, lamp_lights, res, samples, vertex_objs=()):
    import numpy as np
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    try:
        prefs = bpy.context.preferences.addons["cycles"].preferences
        prefs.compute_device_type = "METAL"
        prefs.get_devices()
        for d in prefs.devices:
            d.use = d.type == "METAL"
        sc.cycles.device = "GPU"
    except Exception:
        sc.cycles.device = "CPU"
    sc.cycles.samples = samples
    sc.cycles.use_denoising = False
    sc.cycles.use_adaptive_sampling = False
    sc.cycles.max_bounces = 6
    sc.cycles.diffuse_bounces = 4
    sc.cycles.seed = 11
    setup_world(sc)
    mat = albedo_material()
    img = bpy.data.images.new("Light", res, res, alpha=False, float_buffer=True)
    texn = mat.node_tree.nodes.new("ShaderNodeTexImage")
    texn.image = img
    mat.node_tree.nodes.active = texn
    for o in targets + occluders + list(vertex_objs):
        o.data.materials.clear()
        o.data.materials.append(mat)
    turning = bool(getattr(R, "rot", False))     # the cube turns under the sun: only its own lamps are baked
    if turning:
        sc.world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.0
    sun = bpy.data.lights.new("Sun", "SUN")
    sun.energy = 0.0 if turning else SUN_STRENGTH
    sun.color = SUN_COLOUR
    sun.angle = math.radians(0.6)
    so = bpy.data.objects.new("Sun", sun)
    so.rotation_euler = sun_travel(level).to_track_quat("-Z", "Y").to_euler()
    sc.collection.objects.link(so)
    for i, spec in enumerate(lamp_lights if LAMP_POWER > 0 else []):
        pos, size = spec[0], spec[1]
        ld = bpy.data.lights.new(f"Batten{i}", "AREA")
        ld.shape = "RECTANGLE"
        ld.size, ld.size_y = size
        ld.energy = LAMP_POWER * (2.5 if turning else 1.0)
        ld.color = (0.97, 0.98, 1.0)
        lo = bpy.data.objects.new(f"Batten{i}", ld)
        lo.location = pos          # area lights point down (-Z) by default
        if len(spec) > 2:
            lo.rotation_euler = V(spec[2]).to_track_quat("-Z", "Y").to_euler()
        sc.collection.objects.link(lo)
    # the courtyard / street ground (bounce light from below the windows)
    gnd = G.Buf("Ground")
    gz = -R.pos[2] - 0.3
    gnd.quad((-200, -200, gz), (400, 0, 0), (0, 400, 0), "ground", (0, 0, 1))
    go = gnd.build()
    go.data.materials.append(mat)
    bk = sc.render.bake
    bk.margin = 0
    bk.use_clear = False
    bpy.ops.object.select_all(action="DESELECT")
    for o in targets:
        o.select_set(True)
        o.data.uv_layers.active = o.data.uv_layers["Light"]
    bpy.context.view_layer.objects.active = targets[0]

    def run(pass_direct, pass_indirect):
        img.pixels.foreach_set(np.full(res * res * 4, -1.0, np.float32))   # -1 = not covered by any face
        bk.use_pass_direct, bk.use_pass_indirect, bk.use_pass_color = pass_direct, pass_indirect, False
        bpy.ops.object.bake(type="DIFFUSE")
        px = np.empty(res * res * 4, np.float32)
        img.pixels.foreach_get(px)
        return px.reshape(res, res, 4)[..., :3].copy()
    light = run(True, True)
    if vertex_objs:
        bake_vertex_light(list(vertex_objs))
        bpy.ops.object.select_all(action="DESELECT")
        for o in targets:
            o.select_set(True)
        bpy.context.view_layer.objects.active = targets[0]
    # validity pass: the share of each texel's hemisphere that sees a back face. Edge texels whose bake point fell just
    # outside their face (inside a wall's thickness) see the room's walls from behind; their light is wrong (black
    # or sky-bright blobs along corners) and is replaced from valid neighbours below.
    bf = bpy.data.materials.new("BakeBackface")
    bf.use_nodes = True
    nt = bf.node_tree
    nt.nodes.clear()
    o_ = nt.nodes.new("ShaderNodeOutputMaterial")
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    mix = nt.nodes.new("ShaderNodeMixShader")
    dif = nt.nodes.new("ShaderNodeBsdfDiffuse")
    dif.inputs["Color"].default_value = (1, 1, 1, 1)
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Strength"].default_value = 1.0
    nt.links.new(geo.outputs["Backfacing"], mix.inputs["Fac"])
    nt.links.new(dif.outputs[0], mix.inputs[1])
    nt.links.new(em.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], o_.inputs["Surface"])
    t2 = nt.nodes.new("ShaderNodeTexImage")
    t2.image = img
    nt.nodes.active = t2
    for o in targets + occluders + [go] + list(vertex_objs):
        o.data.materials.clear()
        o.data.materials.append(bf)
    for ob in sc.objects:
        if ob.type == "LIGHT":
            ob.hide_render = True
    sc.world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.0
    sc.cycles.samples = max(64, samples // 8)
    sc.cycles.max_bounces = 1
    back = run(False, True)[..., 0]
    covered = light[..., 0] >= 0
    valid = covered & (back < 0.08)
    out = np.where(valid[..., None], light, 0.0).astype(np.float32)
    # edge-preserving smoothing of the Monte Carlo noise (2 passes, 3 x 3, valid texels only): neighbours count less
    # the more their brightness differs, so sun-patch edges stay sharp while the low indirect light loses its mottling
    lum = out.mean(axis=2)
    for _ in range(2):
        acc = np.zeros_like(out)
        wsum = np.zeros_like(lum)
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                nb = np.roll(np.roll(out, dy, 0), dx, 1)
                nv = np.roll(np.roll(valid, dy, 0), dx, 1)
                nl = nb.mean(axis=2)
                wgt = nv * np.exp(-((nl - lum) / (0.15 * lum + 0.03)) ** 2)
                acc += nb * wgt[..., None]
                wsum += wgt
        sm = acc / np.maximum(wsum, 1e-6)[..., None]
        out = np.where(valid[..., None], sm, 0.0).astype(np.float32)
        lum = out.mean(axis=2)
    w = valid.astype(np.float32)
    invalid_in = int((covered & ~valid).sum())
    # dilate valid texels outwards (8-neighbour mean), 10 rings: refills invalid edge texels and makes the margin
    for _ in range(10):
        acc = np.zeros_like(out)
        cnt = np.zeros_like(w)
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                if dx == 0 and dy == 0:
                    continue
                acc += np.roll(np.roll(out * w[..., None], dy, 0), dx, 1)
                cnt += np.roll(np.roll(w, dy, 0), dx, 1)
        grow = (w == 0) & (cnt > 0)
        out[grow] = acc[grow] / cnt[grow][:, None]
        w = np.where(grow, 1.0, w)
    rgba = np.ones((res, res, 4), np.float32)
    rgba[..., :3] = out
    img.pixels.foreach_set(rgba.ravel())
    lv = out[valid].mean(axis=1)
    print(f"BAKE max {out.max():.3f} mean {lv.mean():.4f} p10 {np.percentile(lv, 10):.3f} p50 {np.percentile(lv, 50):.3f} "
          f"p90 {np.percentile(lv, 90):.3f} p99 {np.percentile(lv, 99):.3f} covered {int(covered.sum())} invalid {invalid_in}")
    return img


def save_exr(img, path):
    sc = bpy.context.scene
    s = sc.render.image_settings
    s.file_format = "OPEN_EXR"
    s.color_mode = "RGB"
    s.color_depth = "16"
    s.exr_codec = "ZIP"
    sc.view_settings.view_transform = "Standard"
    img.save_render(path, scene=sc)


def unwrap(objs, density):
    """Smart-project the light-map UVs, then pack into the smallest power-of-two atlas whose packed density reaches 80 %
    of the target (many small furniture islands pack loosely, so the size is found by packing, not from the area)."""
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
        o.data.uv_layers.active = o.data.uv_layers["Light"]
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(30), island_margin=0.0, area_weight=0.0,
                             correct_aspect=True, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    area = sum(p.area for o in objs for p in o.data.polygons)
    res = 256
    while res < 4096 and res * res * 0.6 < area * density ** 2:
        res *= 2
    while True:
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.select_all(action="SELECT")
        bpy.ops.uv.pack_islands(rotate=True, rotate_method="AXIS_ALIGNED", margin=6.0 / res)
        bpy.ops.object.mode_set(mode="OBJECT")
        uv_area = 0.0
        for o in objs:
            uv = o.data.uv_layers["Light"].data
            for p in o.data.polygons:
                pts = [uv[li].uv for li in p.loop_indices]
                for j in range(1, len(pts) - 1):
                    uv_area += abs((pts[j] - pts[0]).cross(pts[j + 1] - pts[0])) / 2
        got = res * math.sqrt(uv_area / area) if area > 0 else 0
        if got >= 0.8 * density or res >= 4096:
            return res, got, area
        res *= 2


def transfer_light_uv(decal, surfaces):
    """Lettering and chalk strokes are far smaller than a light-map texel: as their own atlas islands they baked black.
    They are not baked; each corner takes the light-map UV of the nearest point on the surface behind it (the board,
    plate or wall it is painted on), interpolated barycentrically."""
    from mathutils.bvhtree import BVHTree
    from mathutils.geometry import barycentric_transform
    trees = []
    for o in surfaces:
        me = o.data
        me.calc_loop_triangles()
        tri_of = {}
        for t in me.loop_triangles:
            tri_of.setdefault(t.polygon_index, []).append(t)
        trees.append((BVHTree.FromObject(o, bpy.context.evaluated_depsgraph_get()), me, tri_of))
    uv = decal.data.uv_layers["Light"].data
    for poly in decal.data.polygons:
        for li in poly.loop_indices:
            p = decal.data.vertices[decal.data.loops[li].vertex_index].co
            best = None
            for (tree, me, tri_of) in trees:
                hit = tree.find_nearest(p)
                if hit[0] is not None and (best is None or hit[3] < best[0]):
                    best = (hit[3], hit[0], hit[2], me, tri_of)
            if best is None:
                continue
            _, loc, face, me, tri_of = best
            luv = me.uv_layers["Light"].data
            # the polygon's BVH index is a polygon index (FromObject builds on evaluated polygons; meshes here are
            # unmodified, so indices match)
            tris = tri_of.get(face, [])
            chosen = None
            for t in tris:
                a, b, c = (me.vertices[i].co for i in t.vertices)
                w_ = barycentric_transform(loc, a, b, c, V((1, 0, 0)), V((0, 1, 0)), V((0, 0, 1)))
                if min(w_) > -1e-3:
                    chosen = (t, w_)
                    break
            if chosen is None and tris:
                t = tris[0]
                a, b, c = (me.vertices[i].co for i in t.vertices)
                chosen = (t, barycentric_transform(loc, a, b, c, V((1, 0, 0)), V((0, 1, 0)), V((0, 0, 1))))
            if chosen is None:
                continue
            t, w_ = chosen
            u = sum((luv[t.loops[k]].uv * w_[k] for k in range(3)), V((0.0, 0.0)))
            uv[li].uv = u


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    level_json, room_id = os.path.abspath(argv[0]), argv[1]
    density = float(argv[argv.index("--density") + 1]) if "--density" in argv else 16.0
    samples = int(argv[argv.index("--samples") + 1]) if "--samples" in argv else 2048
    t0 = time.time()
    level, R = L.load(level_json, room_id)
    R.load_labels(os.path.join(os.path.dirname(os.path.abspath(__file__)), "labels", level["levelId"] + ".json"))
    out = os.path.abspath(argv[argv.index("--out") + 1]) if "--out" in argv else os.path.join(
        ROOT, "Assets/_Project/Art/CompiledSchool", level["levelId"], room_id)
    os.makedirs(out, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    report = {}
    B = {k: G.Buf(k, R.pos) for k in ("shell", "props", "furniture", "glow", "decal")}
    others, occ = neighbour_shells(level, R)
    build_shell(R, B, others)
    furniture_info = load_furniture_manifest().get(R.id)
    room_lettering(R, B, report, furniture_info)
    display_boards(R, B, report)
    report["furniture"] = report.get("furniture", []) + F.place_furniture(R, B["furniture"], furniture_info, report)
    lamp_lights = lamps(R, B, level, report)
    check_clearance(R, B)
    hits = label_hits(R, B)
    report["labelHits"] = hits
    if hits:
        print("LABEL HITS " + R.id + ": " + ", ".join(hits))
    for k in VERTEX_LIT:      # fine parts: light per vertex (their faces are smaller than a light-map texel)
        B[k].modes = [P.VERTEX if m == P.BAKED else m for m in B[k].modes]
    objs = {k: b.build() for k, b in B.items() if not b.empty()}
    part_tris = {k: sum(len(p.vertices) - 2 for p in o.data.polygons) for k, o in objs.items()}
    baked = [objs["shell"]]                                    # light-mapped; "decal" and "glow" are not baked
    vertex_lit = [objs[k] for k in VERTEX_LIT if k in objs]
    for o in vertex_lit:
        o.data.set_sharp_from_angle(angle=math.radians(50))    # between smooth faces only (lathe profile corners)
    res, got, area = unwrap(baked, density)
    if "decal" in objs:
        transfer_light_uv(objs["decal"], baked)
    print(f"ATLAS {res} density {got:.1f} texels/m area {area:.0f} m2")
    occ_obj = occ.build() if not occ.empty() else None
    tb = time.time()
    img = bake(baked, [occ_obj] if occ_obj else [], level, R, lamp_lights, res, samples, vertex_lit)
    bake_s = time.time() - tb
    save_exr(img, os.path.join(out, "Light.exr"))
    if occ_obj:
        bpy.data.objects.remove(occ_obj)
    for o in list(bpy.context.scene.objects):
        if o.type == "MESH" and o.name == "Ground":
            bpy.data.objects.remove(o)
    # markers (FBX axis check in Unity): a 2 cm quad at each opening centre, and two asymmetric axis markers
    markers = []
    for (sock, c, n) in R.openings:
        b = G.Buf(f"Opening_{sock}")
        G.disc(b, V(c) + V(n) * 0.01, n, 0.02, "plaster", segments=4, mode=P.UNLIT)
        markers.append(b.build())
    for name, c in (("Axis_X", V((1.0, 0.0, 0.5))), ("Axis_Z", V((0.0, 1.0, 0.5)))):
        b = G.Buf(name)
        G.disc(b, c, (0, 0, 1), 0.02, "plaster", segments=4, mode=P.UNLIT)
        markers.append(b.build())
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs.values():
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs["shell"]
    bpy.ops.object.join()
    shell = bpy.context.active_object
    shell.name = shell.data.name = "Shell"
    shell.data.materials.clear()
    for o in [shell] + markers:
        a = o.data.color_attributes.get("Alb")
        if a is not None:
            o.data.color_attributes.remove(a)
        o.data.color_attributes.active_color = o.data.color_attributes["Col"]
    tris = sum(len(p.vertices) - 2 for p in shell.data.polygons)
    bpy.ops.object.select_all(action="DESELECT")
    shell.select_set(True)
    for o in markers:
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, "Room.fbx"), use_selection=True,
                             apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                             mesh_smooth_type="FACE", bake_space_transform=True, use_tspace=False,
                             colors_type="SRGB", path_mode="STRIP", use_custom_props=False)
    windows = [dict(name=h["name"], look=h["look"]) for k in L.ORDER for h in R.wall_holes[k] if h["kind"] == "window"]
    manifest = dict(levelId=level["levelId"], roomId=room_id, hash=room_hash(level_json, room_id),
                    styleVersion=STYLE_VERSION, scriptVersion=script_version(), lightmap=res,
                    texelsPerMetre=round(got, 1), triangles=tris, partTriangles=part_tris, floor=R.floor_no, dadoSet=P.DADO_SET,
                    windows=windows, furniture=report.get("furniture", []), lamps=report.get("lamps", 0),
                    blackboard=report.get("blackboard"), kind=report.get("kind"), backBoard=report.get("backBoard"),
                    plaque=report.get("plaque"), banner=report.get("banner"), motto=report.get("motto"),
                    furnitureFacingFallback=report.get("furnitureFacingFallback", []),
                    openings=[o[0] for o in R.openings], size=dict(x=R.rx, y=R.H, z=R.ry),
                    samples=samples, bakeSeconds=round(bake_s, 1), totalSeconds=round(time.time() - t0, 1))
    with open(os.path.join(out, "manifest.json"), "w") as f:
        json.dump(manifest, f, indent=1, ensure_ascii=False)
    print("COMPILED", json.dumps(manifest, ensure_ascii=False))


if __name__ == "__main__":
    main()
