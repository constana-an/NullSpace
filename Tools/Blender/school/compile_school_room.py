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
                   UV2 = (texture id, surface mode 0 baked / 1 emissive / 2 unlit)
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
import shash as H  # noqa: E402
import slayout as L  # noqa: E402
import spalette as P  # noqa: E402

V = Vector
STYLE_VERSION = H.STYLE_VERSION          # = SchoolLevelStyle.StyleVersion

DADO = 1.2           # dado height (contract: 1.2 m, a darker line on top)
DADO_LINE = 0.04
RELIEF = 0.03        # max relief below 3 m
HANG_MIN = 2.6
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

    def floor_key(u, v):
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

        def color(u, v, open_side=open_side):
            if open_side:
                return "plaster"   # parapet and columns: plain plaster inside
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
    # outside of the box: white strip tiles; skipped where a neighbouring room covers it
    for key in L.ORDER:
        w = R.walls[key]
        mid = w.P(w.length / 2, H / 2, t + 0.05)
        if outside_covered(R, others, mid):
            continue
        o = V(w.o) + V(w.OUT) * t - V(w.U) * t + V((0, 0, -t))
        holes = [(h["u0"] + t, h["u1"] + t, h["v0"] + t, h["v1"] + t) for h in R.wall_holes[key]]
        band = [t + H + t - 0.3]
        G.grid(shell, o, w.U, (0, 0, 1), w.length + 2 * t, H + 2 * t, holes,
               lambda u, v: "facade_band" if v > band[0] else "outer", w.OUT, vcuts=band)
        if R.gallery:
            for h in R.wall_holes[key]:
                if h.get("look") == "open":
                    gallery_coping(frames, w, h, t)
    if not outside_covered(R, others, (0, 0, H + t + 0.05)):
        rh = [(h["x0"] + hx + t, h["x1"] + hx + t, h["y0"] + hy + t, h["y1"] + hy + t) for h in R.ceil_holes]
        G.grid(shell, (-hx - t, -hy - t, H + t), (1, 0, 0), (0, 1, 0), 2 * (hx + t), 2 * (hy + t), rh,
               lambda u, v: "roof", (0, 0, 1))
    if not outside_covered(R, others, (0, 0, -t - 0.05)) and R.pos[2] > 0.5:
        bh = [(h["x0"] + hx + t, h["x1"] + hx + t, h["y0"] + hy + t, h["y1"] + hy + t) for h in R.floor_holes]
        G.grid(shell, (-hx - t, -hy - t, -t), (1, 0, 0), (0, 1, 0), 2 * (hx + t), 2 * (hy + t), bh,
               lambda u, v: "outer", (0, 0, -1))


def gallery_coping(buf, w, h, t):
    """Concrete coping on the parapet of an open gallery bay: 2.5 cm proud inside (relief rule), 6 cm outside."""
    rot = G.wall_rot(w)
    u0, u1, v0 = h["u0"], h["u1"], h["v0"]
    d0, d1 = -0.025, t + 0.06
    G.box(buf, w.P((u0 + u1) / 2, v0 + 0.03, (d0 + d1) / 2), (u1 - u0, d1 - d0, 0.06), "coping", rot=rot)


def window_frame(buf, R, w, h):
    """Steel window in the middle of the wall: perimeter frame, mullions about every 0.75 m, a transom; frosted
    corridor windows get an opaque pane. Open gallery bays get nothing (the parapet coping is on the outside pass)."""
    if h["look"] == "open":
        return
    rot = G.wall_rot(w)
    u0, u1, v0, v1 = h["u0"], h["u1"], h["v0"], h["v1"]
    d = R.t / 2
    f = 0.05     # perimeter bar
    m = 0.035    # mullion
    fd = FRAME_DEPTH
    for (a0, a1, b0, b1) in ((u0, u1, v0, v0 + f), (u0, u1, v1 - f, v1), (u0, u0 + f, v0, v1), (u1 - f, u1, v0, v1)):
        G.box(buf, w.P((a0 + a1) / 2, (b0 + b1) / 2, d), (a1 - a0, fd, b1 - b0), "steel", rot=rot)
    width, height = u1 - u0, v1 - v0
    n = max(1, round(width / 0.75))
    for i in range(1, n):
        u = u0 + width * i / n
        G.box(buf, w.P(u, (v0 + v1) / 2, d), (m, fd * 0.8, height - 2 * f), "steel", rot=rot)
    if height > 1.2:
        G.box(buf, w.P((u0 + u1) / 2, v1 - min(0.6, height * 0.28), d), (width - 2 * f, fd * 0.8, m), "steel", rot=rot)
    elif height > 0.6:
        G.box(buf, w.P((u0 + u1) / 2, (v0 + v1) / 2, d), (width - 2 * f, fd * 0.8, m), "steel", rot=rot)
    if h["look"] == "frosted":
        for side in (-1, 1):
            G.box(buf, w.P((u0 + u1) / 2, (v0 + v1) / 2, d + side * 0.006), (width - 2 * f, 0.004, height - 2 * f),
                  "frosted", rot=rot, skip=("+y",) if side < 0 else ("-y",))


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
    return span


def board_box(p, w, rot, c, bw, b0, b1, surface="board"):
    """A wall-hung board (<= 3 cm proud): surface, aluminium frame, chalk tray."""
    G.box(p, w.P(c, (b0 + b1) / 2, -0.012), (bw, 0.024, b1 - b0), surface, rot=rot, skip=("+y",))
    for (a0, a1, c0, c1) in ((-bw / 2 - 0.04, bw / 2 + 0.04, b1, b1 + 0.04), (-bw / 2 - 0.04, bw / 2 + 0.04, b0 - 0.04, b0),
                             (-bw / 2 - 0.04, -bw / 2, b0, b1), (bw / 2, bw / 2 + 0.04, b0, b1)):
        G.box(p, w.P(c + (a0 + a1) / 2, (c0 + c1) / 2, -0.014), (a1 - a0, 0.028, c1 - c0), "board_frame", rot=rot, skip=("+y",))
    G.box(p, w.P(c, b0 - 0.07, -0.014), (bw, 0.028, 0.025), "board_frame", rot=rot, skip=("+y",))   # chalk tray


# chalk on the front board: housekeeping, never puzzle content (the board is decoration, not a hint)
FRONT_CHALK = [("11月15日  星期日", 0.11, (-0.47, 0.80)), ("值日生：第三组", 0.1, (-0.47, 0.60)),
               ("今日作业", 0.11, (0.08, 0.80)), ("1. 数学练习册 第23页", 0.09, (0.08, 0.60)),
               ("2. 背诵课文第三段", 0.09, (0.08, 0.43))]


def front_board(R, B, report, key):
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
    board_box(p, w, rot, c, bw, b0, b1)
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
    if cz + 0.2 < R.H - 0.1:
        G.disc(p, w.P(c, cz, -0.022), V(w.OUT) * -1, 0.17, "clock_face")
        for k in range(16):
            ang = 2 * math.pi * k / 16
            G.box(p, w.P(c + 0.185 * math.cos(ang), cz + 0.185 * math.sin(ang), -0.012), (0.075, 0.024, 0.03), "clock_rim",
                  rot=rot @ Matrix.Rotation(ang + math.pi / 2, 3, "Y"), skip=("+y",))
        G.box(p, w.P(c, cz + 0.05, -0.024), (0.012, 0.004, 0.11), "clock_rim", rot=rot, skip=("+y",))
        G.box(p, w.P(c + 0.035, cz, -0.025), (0.08, 0.004, 0.012), "clock_rim", rot=rot, skip=("+y",))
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
    board_box(p, w, rot, c, bw, b0, b1)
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
    """Gold letters on a wine-red board (slogan strip), sized to the text."""
    p = B["props"]
    cap = 0.2
    width = sum(1.0 if ord(ch) > 0x2E80 else 0.55 for ch in slogan) * cap * 1.02 + 0.35
    hgt = cap + 0.16
    if v0 + hgt > R.H - 0.25:
        v0 = R.H - 0.25 - hgt
    G.box(p, w.P(c, v0 + hgt / 2, -0.008), (width, 0.016, hgt), "slogan_board", rot=rot, skip=("+y",))
    F.text_on_wall(B["decal"], w, slogan, c, v0 + 0.08, cap, "slogan_gold", depth=0.018, bold=True)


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
    rot = G.wall_rot(w)
    p = B["props"]
    cap = 0.13
    width = sum(1.0 if ord(ch) > 0x2E80 else 0.55 for ch in slogan) * cap + 0.3
    if width > b - a:
        return
    c = (a + b) / 2
    G.box(p, w.P(c, 1.75, -0.006), (width, 0.012, cap + 0.14), "plaque", rot=rot, skip=("+y",))
    F.text_on_wall(B["decal"], w, slogan, c, 1.75 - cap / 2, cap, "plaque_text", depth=0.014, bold=True)
    report["plaque"] = key


def room_lettering(R, B, report, info):
    """Boards, motto and slogans from the furniture manifest (Documentation/GDD/c4/Furniture_v0.1.json); rooms the
    manifest does not list keep the P1 rule (a blackboard on the longest wall without openings)."""
    if info is None:
        if not R.gallery and min(R.rx, R.ry) >= 6.0:
            walls = free_walls(R)
            if walls:
                front_board(R, B, report, "W" if "W" in walls else walls[0])
        return
    report["kind"] = info.get("kind")
    slogan = info.get("slogan")
    if info.get("boardWall"):
        front_board(R, B, report, WALL_KEY[info["boardWall"]])
    if info.get("backWall") and back_board(R, B, report, WALL_KEY[info["backWall"]], slogan):
        return
    if slogan:
        plaque(R, B, report, slogan)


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
        G.box(fb, ctr, core, "notice_frame")
        along = 1 - thin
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
                G.box(fb, pos, sz, "paper" if k % 2 == 0 else "notice")
        drawn.append(f["id"])
    report["furniture"] = drawn
    return drawn


def lamps(R, B, level, report):
    """Fluorescent battens on rods (classrooms: 2 x 3, perpendicular to the blackboard; galleries: one every ~4 m along
    the axis). Each batten = an emissive tube face + an area light for the bake. Kept clear of ceiling holes and of the
    gameplay beam's column below each ceiling aperture."""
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
        ln = 1.25
        sz = (ln, 0.16, 0.06) if along_x else (0.16, ln, 0.06)
        G.box(p, (x, y, zb), sz, "lamp_body", skip=("-z",))
        tube = (ln - 0.06, 0.1) if along_x else (0.1, ln - 0.06)
        g.quad((x - tube[0] / 2, y - tube[1] / 2, zb - 0.031), (tube[0], 0, 0), (0, tube[1], 0), "tube", (0, 0, -1), mode=P.EMISSIVE)
        # side lips of the batten (below the body) so the tube reads as recessed
        for s in (-1, 1):
            off = (0, s * 0.075, -0.045) if along_x else (s * 0.075, 0, -0.045)
            G.box(p, (x + off[0], y + off[1], zb + off[2]), (ln, 0.01, 0.03) if along_x else (0.01, ln, 0.03), "lamp_body")
        for s in (-0.45, 0.45):
            rx, ry = (x + s * ln, y) if along_x else (x, y + s * ln)
            G.cylinder(p, (rx, ry, zb + 0.03), (0, 0, 1), 0.006, H - zb - 0.03, "lamp_rod", segments=6, caps=(False, False))
        lights.append(((x, y, zb - 0.035), tube))
    report["lamps"] = len(lights)
    return lights


def check_clearance(R, B, eps=1e-3):
    """Relief rule on every prop vertex (raises): below 3 m nothing more than 3 cm in front of a wall face;
    hanging things (more than 3 cm from every wall) at least 2.6 m up; nothing inside a door's walk-through volume."""
    hx, hy, H = R.hx, R.hy, R.H
    bad = []
    for key in ("props", "decal"):
        for v in B[key].verts:
            wall_d = min(v.x + hx, hx - v.x, v.y + hy, hy - v.y)
            floor_d = v.z
            if wall_d <= RELIEF + eps or floor_d <= 0.003 or v.z >= H - 0.02 - eps:
                pass
            elif v.z < HANG_MIN - eps:
                bad.append(("props", "free-standing below 2.6 m", tuple(round(c, 3) for c in v)))
            if floor_d <= 0.003:
                continue   # flush floor inlay (brass strips)
            for wk in L.ORDER:
                w = R.walls[wk]
                rel = V(v) - V(w.o)
                u, d_in = rel.dot(V(w.U)), -rel.dot(V(w.OUT))
                for h in R.wall_holes[wk]:
                    if h["kind"] == "door" and h["u0"] - 0.02 < u < h["u1"] + 0.02 and h["v0"] - 0.02 < v.z < h["v1"] + 0.02 \
                            and RELIEF < d_in < 1.2:
                        bad.append(("props", f"in door opening {h['socket']}", tuple(round(c, 3) for c in v)))
    for v in B["furniture"].verts:
        ok = False
        for f in R.fixtures:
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


SUN_STRENGTH = 9.0      # W/m2 (Blender sun) at normal incidence: the sun patch is the brightest thing in a room
SUN_COLOUR = (1.0, 0.88, 0.72)
SKY_TOP = (0.18, 0.36, 0.90)
SKY_HORIZON = (0.62, 0.70, 0.82)
SKY_STRENGTH = 0.45
GROUND = (0.22, 0.21, 0.19)
LAMP_POWER = 0.0        # daytime: battens off (the tube face is a dim emissive in Unity)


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


def bake(targets, occluders, level, R, lamp_lights, res, samples):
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
    for o in targets + occluders:
        o.data.materials.clear()
        o.data.materials.append(mat)
    sun = bpy.data.lights.new("Sun", "SUN")
    sun.energy = SUN_STRENGTH
    sun.color = SUN_COLOUR
    sun.angle = math.radians(0.6)
    so = bpy.data.objects.new("Sun", sun)
    so.rotation_euler = sun_travel(level).to_track_quat("-Z", "Y").to_euler()
    sc.collection.objects.link(so)
    for i, (pos, size) in enumerate(lamp_lights if LAMP_POWER > 0 else []):
        ld = bpy.data.lights.new(f"Batten{i}", "AREA")
        ld.shape = "RECTANGLE"
        ld.size, ld.size_y = size
        ld.energy = LAMP_POWER
        ld.color = (0.97, 0.98, 1.0)
        lo = bpy.data.objects.new(f"Batten{i}", ld)
        lo.location = pos          # area lights point down (-Z) by default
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
    for o in targets + occluders + [go]:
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
    print(f"BAKE max {out.max():.3f} mean {out[valid].mean():.4f} p99 {np.percentile(out[valid], 99):.3f} "
          f"covered {int(covered.sum())} invalid {invalid_in}")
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
    if R.rot:
        raise ValueError(f"{room_id}: rotatable rooms are not supported by the P1 school compiler (P2)")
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
    objs = {k: b.build() for k, b in B.items() if not b.empty()}
    baked = [objs[k] for k in ("shell", "props", "furniture") if k in objs]   # "decal" and "glow" are not baked
    res, got, area = unwrap(baked, density)
    if "decal" in objs:
        transfer_light_uv(objs["decal"], baked)
    print(f"ATLAS {res} density {got:.1f} texels/m area {area:.0f} m2")
    occ_obj = occ.build() if not occ.empty() else None
    tb = time.time()
    img = bake(baked, [occ_obj] if occ_obj else [], level, R, lamp_lights, res, samples)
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
                    texelsPerMetre=round(got, 1), triangles=tris, floor=R.floor_no, dadoSet=P.DADO_SET,
                    windows=windows, furniture=report.get("furniture", []), lamps=report.get("lamps", 0),
                    blackboard=report.get("blackboard"), kind=report.get("kind"), backBoard=report.get("backBoard"),
                    plaque=report.get("plaque"), motto=report.get("motto"),
                    furnitureFacingFallback=report.get("furnitureFacingFallback", []),
                    openings=[o[0] for o in R.openings], size=dict(x=R.rx, y=R.H, z=R.ry),
                    samples=samples, bakeSeconds=round(bake_s, 1), totalSeconds=round(time.time() - t0, 1))
    with open(os.path.join(out, "manifest.json"), "w") as f:
        json.dump(manifest, f, indent=1, ensure_ascii=False)
    print("COMPILED", json.dumps(manifest, ensure_ascii=False))


if __name__ == "__main__":
    main()
