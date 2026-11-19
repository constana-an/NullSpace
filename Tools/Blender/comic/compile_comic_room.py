"""Comic room compiler (chapter 3, ligne claire concept G): level JSON + roomId -> a compiled room for Unity.

  Blender -b --factory-startup -P Tools/Blender/comic/compile_comic_room.py -- <level.json> <roomId>
        [--density 40] [--out <dir>]   (default Assets/_Project/Art/CompiledComic/<levelId>/<roomId>)

Same architecture as the paper compiler (Tools/Blender/hero/compile_room.py, whose level-JSON parsing layout.py is
reused): per room an FBX + manifest whose hash covers the level JSON, the room id, the style version and these scripts;
Unity (Editor/ComicCompiledStyle.cs) uses the room only while the hash matches, otherwise it keeps the Comic_v1
real-time room. Collision is never here.

Writes <out>/ :
  Room.fbx       one object "Shell" (room-local metres, Blender x = Unity x, Blender y = Unity z, up = Unity y) with
                 vertex colour = flat albedo (sRGB), UV0 = light-mask atlas, UV1 = (outline id / 32, surface mode)
                 and objects "Opening_<socketId>" (tiny marker quads at each door opening centre, for the axis check)
  Light.png      light mask, linear 8 bit: R = room-fixed key light (N.L with hard shadows from props), G = lamp
                 (point light at the pendant, hard shadows). The Unity shader thresholds them into lit / shade:
                 the tones are fixed to the room, so a rotating room keeps them after it turns.
  manifest.json  hash, sizes, props, timings

Supported: rooms of any size the paper layout accepts (non-rotating 3.5-8 m high, 4-16 m sides; rotating cubes), wall
doors of every kind (opening + reveal; frames, fold / cut panels, membranes and plates stay real-time in Unity),
windows (navy frame + mullions), floor / ceiling hatches, light apertures, the Comic_v1 skylight.
"""
import hashlib
import json
import math
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "../../.."))
HERO = os.path.join(HERE, "..", "hero")
sys.path.insert(0, HERE)
sys.path.insert(1, HERO)

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

import cgeom as G  # noqa: E402
import cpalette as P  # noqa: E402
import cprops  # noqa: E402
import cpictures  # noqa: E402
import layout as L  # noqa: E402  (hero/layout.py: level JSON -> walls, doors, windows, hatches)

V = Vector
STYLE_VERSION = "comic-compiled-1"     # = ComicCompiledStyle.StyleVersion
# the scripts whose text goes into the room hash (= ComicCompiledStyle.RoomScripts)
ROOM_SCRIPTS = ["comic/cgeom.py", "comic/compile_comic_room.py", "comic/cpalette.py", "comic/cprops.py",
                "hero/common.py", "hero/layout.py", "../../Assets/_Project/Data/Styles/LevelNumerals.json",
                "comic/cpictures.py", "../../Assets/_Project/Data/Styles/ComicPictures.json"]
NUMERALS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", "Assets/_Project/Data/Styles/LevelNumerals.json")

DADO = 0.9                      # dado band height (concept 0.9 m)
TILE = 4.0 / 3.0                # target floor tile (m); the count is rounded so tiles fit the floor exactly
OPEN = 2.2
# key light, room space (Blender axes), direction TOWARD the light: = -Comic_v1 ShaftTravel (Unity (-0.18,-1,0.22))
KEY = V((0.18, -0.22, 1.0)).normalized()
SHAFT_TRAVEL_UNITY = V((-0.18, -1.0, 0.22)).normalized()
SKY_HALF = 0.5
# lamp: G = 0.5 where the lamp's N.L / d^2 equals that of a face it looks straight at from LAMP_REACH metres
LAMP_REACH = 1.6


def _lf(path):
    with open(path, "rb") as f:
        return f.read().replace(b"\r\n", b"\n")


def script_version():
    h = hashlib.sha256()
    for rel in ROOM_SCRIPTS:
        h.update(os.path.basename(rel).encode() + b"\n" + _lf(os.path.join(HERE, "..", rel)) + b"\n")
    return h.hexdigest()


def room_hash(level_json, room_id):
    h = hashlib.sha256()
    h.update(_lf(level_json) + b"\n" + room_id.encode() + b"\n" + STYLE_VERSION.encode() + b"\n" +
             script_version().encode())
    return h.hexdigest()


# ------------------------------------------------------------------------------------------------ room data

class Room:
    def __init__(self, level, room):
        self.level, self.room = level, room
        self.id = room["roomId"]
        self.hx, self.hy, self.H = L.RX / 2, L.RY / 2, L.H_COLL
        self.t = float(room.get("wallThickness", 0.25))
        self.rot = L.ROTATABLE
        self.walls = L.WALLS
        self.wall_holes = {k: [] for k in L.ORDER}      # (u0, u1, v0, v1, kind)
        self.floor_holes, self.ceil_holes = [], []      # (x0, x1, y0, y1) room-local Blender x / y
        self.openings = []                              # (socketId, centre (Blender), normal)
        for d in L.DOORS:
            e = d.get("e", 0.0)
            self.wall_holes[d["wall"]].append((d["c"] - OPEN / 2, d["c"] + OPEN / 2, e, e + OPEN, "door"))
            w = self.walls[d["wall"]]
            self.openings.append((d["socket"], w.P(d["c"], e + OPEN / 2, 0.0), -w.OUT))
        for w in L.WINDOWS:
            self.wall_holes[w["wall"]].append((w["c"] - w["w"] / 2, w["c"] + w["w"] / 2, w["v0"], w["v1"], "window"))
        for hc in L.HATCHES:
            self.floor_holes.append((hc["cx"] - OPEN / 2, hc["cx"] + OPEN / 2, hc["cy"] - OPEN / 2, hc["cy"] + OPEN / 2))
            self.openings.append((hc["socket"], V((hc["cx"], hc["cy"], 0.0)), V((0, 0, 1))))
        for hc in L.CEILING_HATCHES:
            self.ceil_holes.append((hc["cx"] - OPEN / 2, hc["cx"] + OPEN / 2, hc["cy"] - OPEN / 2, hc["cy"] + OPEN / 2))
            self.openings.append((hc["socket"], V((hc["cx"], hc["cy"], self.H)), V((0, 0, -1))))
        self.aperture_slabs = []   # (side, rect) of floor / ceiling apertures, for their sun-yellow ring
        for a in room.get("apertures", []):
            s = float(a.get("size", 0.6))
            side = a["wall"]
            if side in ("Floor", "Ceiling"):
                cx, cy = float(a.get("offset", 0.0)), float(a.get("offsetZ", 0.0))
                rect = (cx - s / 2, cx + s / 2, cy - s / 2, cy + s / 2)
                (self.floor_holes if side == "Floor" else self.ceil_holes).append(rect)
                self.aperture_slabs.append((side, rect))
            else:
                key = L.WALL_OF[side]
                u = L.wall_u(key, float(a.get("offset", 0.0)))
                v = float(a.get("elevation", self.H / 2))
                self.wall_holes[key].append((u - s / 2, u + s / 2, v - s / 2, v + s / 2, "aperture"))
        # Comic_v1 skylight (same rule and position as ComicLevelStyle.AddSkylightShaft, so the real-time shaft fits)
        self.skylight = None
        chosen = None
        # Comic_v4: no decorative skylight in a light-beam level (the gameplay beam is the only shaft)
        beams = "sun" in level and any(r.get("apertures") for r in level["rooms"])   # = ComicBeamDecor.HasBeams
        if room.get("ceiling") and not self.rot and not beams and not any(d["wall"] == "Ceiling" for d in room["doors"]):
            chosen = self.choose_patch()
        if chosen is not None:
            px, pz = chosen
            drop = self.H / -SHAFT_TRAVEL_UNITY.y
            sx = px - SHAFT_TRAVEL_UNITY.x * drop
            sz = pz - SHAFT_TRAVEL_UNITY.z * drop
            self.skylight = (sx, sz)   # Blender x, y
            self.ceil_holes.append((sx - SKY_HALF, sx + SKY_HALF, sz - SKY_HALF, sz + SKY_HALF))
        self.fixtures = room.get("fixtures", [])

    def patch_center(self):
        """= ComicLevelStyle.PatchCenter (Unity x, z)."""
        s = self.room["size"]
        px, pz = -s["x"] * 0.12, s["z"] * 0.12
        g = self.level.get("goal")
        if g and g.get("roomId") == self.id and not g.get("ending"):
            c, sz = g["center"], g["size"]
            x0, x1 = c["x"] - sz["x"] * 0.5 - 0.6, c["x"] + sz["x"] * 0.5 + 0.6
            z0, z1 = c["z"] - sz["z"] * 0.5 - 0.6, c["z"] + sz["z"] * 0.5 + 0.6
            if x0 <= px < x1 and z0 <= pz < z1:   # Rect.Contains: min inclusive, max exclusive
                px = x0 - 0.1
        return px, pz

    def choose_patch(self):
        """Comic_v4: where the decorative shaft lands, or None (no decorative shaft in this room).

        Candidates: a 0.25 m grid of patch spots whose patch and skylight squares sit 0.9 m inside the room and clear of
        the goal (0.6 m) and fixtures (0.3 m). A candidate is valid only if the slanted shaft column (the skylight square
        at every height, from the patch on the floor to the skylight in the ceiling) crosses no sightline from any
        viewpoint to any opening: viewpoints = a 3 x 3 grid 0.8 m in from the walls (corners, wall midpoints, centre) at eye height (1.65 m),
        plus a spot 1.2 m inside every wall door; openings = every wall door of any kind (fixed / reconfigurable /
        fold / cut panels), every window and every floor hatch, sampled over their whole rectangle. It must also stay
        1 m (in plan) from every viewpoint but the centre, so it never fills an overview camera. Of the valid spots, the one nearest
        the Comic_v1 default wins (the shaft stays near the middle, concept G_1). Unity reads the result from the
        manifest; None means the room has no decorative shaft."""
        default = self.patch_center()
        s = self.room["size"]
        hx, hz, H = s["x"] / 2, s["z"] / 2, self.H
        drop = H / -SHAFT_TRAVEL_UNITY.y
        dx, dz = -SHAFT_TRAVEL_UNITY.x * drop, -SHAFT_TRAVEL_UNITY.z * drop   # sky = patch + (dx, dz)
        eye = 1.65
        # a 3 x 3 grid 0.8 m in from the walls (corners, wall midpoints, centre = index 4) at eye height
        views = [(gx * (hx - 0.8), gz * (hz - 0.8), eye) for gx in (-1, 0, 1) for gz in (-1, 0, 1)]
        for key in L.ORDER:
            w = self.walls[key]
            for (u0, u1, v0, v1, kind) in self.wall_holes[key]:
                if kind == "door" and v0 < 0.5:
                    q = w.P((u0 + u1) / 2, 0, -1.2)
                    views.append((q.x, q.y, eye))
        targets = []   # 3D sample points on every opening
        for key in L.ORDER:
            w = self.walls[key]
            for (u0, u1, v0, v1, kind) in self.wall_holes[key]:
                if kind == "aperture":
                    continue
                for a in range(5):
                    for b in range(3):
                        q = w.P(u0 + (u1 - u0) * a / 4, v0 + (v1 - v0) * b / 2, 0)
                        targets.append((q.x, q.y, q.z))
        for (x0, x1, y0, y1) in self.floor_holes:
            for a in range(3):
                for b in range(3):
                    targets.append((x0 + (x1 - x0) * a / 2, y0 + (y1 - y0) * b / 2, 0.0))
        rects = []
        for f in self.room.get("fixtures", []):
            c = f["center"]
            if f.get("type", "Block") == "Block":
                sz = f["size"]
                rects.append((c["x"] - sz["x"] / 2 - 0.3, c["x"] + sz["x"] / 2 + 0.3, c["z"] - sz["z"] / 2 - 0.3, c["z"] + sz["z"] / 2 + 0.3))
            else:
                h = 1.2
                rects.append((c["x"] - h, c["x"] + h, c["z"] - h, c["z"] + h))
        g = self.level.get("goal")
        if g and g.get("roomId") == self.id:
            c, sz = g["center"], g["size"]
            rects.append((c["x"] - sz["x"] / 2 - 0.6, c["x"] + sz["x"] / 2 + 0.6, c["z"] - sz["z"] / 2 - 0.6, c["z"] + sz["z"] / 2 + 0.6))
        half = SKY_HALF + 0.15
        steps = 24

        def blocks(px, pz):
            for n, (vx, vy, vz) in enumerate(views):
                # corner / arrival viewpoints (not the centre): keep 1 m between the eye and the shaft column in plan
                t = max(0.0, min(1.0, ((vx - px) * dx + (vy - pz) * dz) / (dx * dx + dz * dz)))
                ex = max(0.0, abs(vx - px - t * dx) - SKY_HALF)
                ey = max(0.0, abs(vy - pz - t * dz) - SKY_HALF)
                if n != 4 and math.hypot(ex, ey) < 1.0:
                    return True
                for (tx, ty, tz) in targets:
                    for k in range(1, steps):
                        f = k / steps
                        x, y, z = vx + (tx - vx) * f, vy + (ty - vy) * f, vz + (tz - vz) * f
                        if z < 0 or z > H:
                            continue
                        r = z / H
                        if abs(x - (px + dx * r)) < half and abs(y - (pz + dz * r)) < half:
                            return True
            return False

        cands = []
        m = 0.9
        for i in range(-int(hx * 4), int(hx * 4) + 1):
            for j in range(-int(hz * 4), int(hz * 4) + 1):
                px, pz = i * 0.25, j * 0.25
                sx, sz2 = px + dx, pz + dz
                if max(abs(px), abs(sx)) > hx - m or max(abs(pz), abs(sz2)) > hz - m:
                    continue
                if any(x0 < px + SKY_HALF and px - SKY_HALF < x1 and z0 < pz + SKY_HALF and pz - SKY_HALF < z1 for (x0, x1, z0, z1) in rects):
                    continue
                cands.append((round(math.hypot(px - default[0], pz - default[1]), 3), px, pz))
        for (_, px, pz) in sorted(cands):
            if not blocks(px, pz):
                return (px, pz)
        return None

    def face_key(self, side):
        if self.rot:
            return {"N": "rot_n", "S": "rot_s", "E": "rot_e", "W": "rot_w", "C": "rot_c"}[side]
        return {"N": "wall_n", "S": "wall_s", "E": "wall_e", "W": "wall_w", "C": "ceiling"}[side]


# ------------------------------------------------------------------------------------------------ shell

def build_shell(R, B):
    hx, hy, H, t = R.hx, R.hy, R.H, R.t
    shell, flat, props = B["shell"], B["flat"], B["wallprops"]
    # floor: checker that fits the floor exactly
    nx, ny = max(2, round(2 * hx / TILE)), max(2, round(2 * hy / TILE))
    tx, ty = 2 * hx / nx, 2 * hy / ny
    fh = [(x0 + hx, x1 + hx, y0 + hy, y1 + hy) for (x0, x1, y0, y1) in R.floor_holes]
    checker = lambda u, v: "floor_a" if (int(u // tx) + int(v // ty)) % 2 == 0 else "floor_b"
    G.grid(shell, (-hx, -hy, 0), (1, 0, 0), (0, 1, 0), 2 * hx, 2 * hy, fh, checker, (0, 0, 1),
           ucuts=[i * tx for i in range(1, nx)], vcuts=[j * ty for j in range(1, ny)])
    # ceiling: plain lit cream #F6EED6, no beams and (in a rotating cube) no painted stripes; only the ink line at the
    # wall edge (user 2026-11-13 after the chapter 3 playtest: "the ceiling beams are ugly", variant A). UNLIT, so the
    # ceiling never falls into the grey-lavender shade tone. A turned cube is read from the dado (initial walls only)
    # and the checker floor face.
    ch = [(x0 + hx, x1 + hx, y0 + hy, y1 + hy) for (x0, x1, y0, y1) in R.ceil_holes]
    ck = R.face_key("C")
    G.grid(shell, (-hx, -hy, H), (1, 0, 0), (0, 1, 0), 2 * hx, 2 * hy, ch, lambda u, v: ck, (0, 0, -1), mode=P.UNLIT)
    # walls (inside): face colour above the dado, teal band below
    for key in L.ORDER:
        w = R.walls[key]
        holes = [h[:4] for h in R.wall_holes[key]]
        fk = R.face_key(key)
        G.grid(shell, w.o, w.U, (0, 0, 1), w.length, H, holes, lambda u, v, fk=fk: "dado" if v < DADO else fk,
               -w.OUT, vcuts=[DADO])
        # reveals: the cut wall thickness
        for (u0, u1, v0, v1, kind) in R.wall_holes[key]:
            G.reveal(shell, w.o, w.U, (0, 0, 1), w.OUT, (u0, u1, v0, v1), t, "cut", skip=("bottom",) if v0 < 1e-3 else ())
            if v0 < 1e-3:   # floor-level door: the threshold carries the floor colour
                G.reveal(shell, w.o, w.U, (0, 0, 1), w.OUT, (u0, u1, v0, v1), t, "floor_a", skip=("top", "left", "right"))
            if kind == "window":
                window_frame(props, w, (u0, u1, v0, v1), t)
            elif kind == "aperture":
                aperture_ring(props, w, (u0, u1, v0, v1))
    for (x0, x1, y0, y1) in R.floor_holes:
        G.reveal(shell, (-hx, -hy, 0), (1, 0, 0), (0, 1, 0), (0, 0, -1), (x0 + hx, x1 + hx, y0 + hy, y1 + hy), t, "cut")
    for (x0, x1, y0, y1) in R.ceil_holes:
        depth = t + (0.45 if R.skylight and abs((x0 + x1) / 2 - R.skylight[0]) < 1e-6 and abs((y0 + y1) / 2 - R.skylight[1]) < 1e-6 else 0.0)
        G.reveal(shell, (-hx, -hy, H), (1, 0, 0), (0, 1, 0), (0, 0, 1), (x0 + hx, x1 + hx, y0 + hy, y1 + hy), depth, "cut")
        if depth > t:   # the skylight lantern standing on the roof (outside): four thin walls
            k, hgt = 0.08, depth - t
            zc = H + t + hgt / 2
            for (cx, cy, sx, sy) in (((x0 + x1) / 2, y0 - k / 2, x1 - x0 + 2 * k, k), ((x0 + x1) / 2, y1 + k / 2, x1 - x0 + 2 * k, k),
                                     (x0 - k / 2, (y0 + y1) / 2, k, y1 - y0), (x1 + k / 2, (y0 + y1) / 2, k, y1 - y0)):
                G.box(flat, (cx, cy, zc), (sx, sy, hgt), "ext_trim", mode=P.WORLD, skip=("-z",))
    for (side, (x0, x1, y0, y1)) in R.aperture_slabs:
        # floor / ceiling paint (shell: walked on, no wall-relief rule); 4 mm on the floor, 1.2 cm on the ceiling
        proud = APERTURE_RING_PROUD if side == "Ceiling" else 0.004
        z, d = (H - proud / 2, -1) if side == "Ceiling" else (proud / 2, 1)
        b = APERTURE_RING
        for (cx, cy, sx, sy) in (((x0 + x1) / 2, y0 - b / 2, x1 - x0 + 2 * b, b), ((x0 + x1) / 2, y1 + b / 2, x1 - x0 + 2 * b, b),
                                 (x0 - b / 2, (y0 + y1) / 2, b, y1 - y0), (x1 + b / 2, (y0 + y1) / 2, b, y1 - y0)):
            G.box(shell, (cx, cy, z), (sx, sy, proud), "poster_sun", mode=P.UNLIT,
                  skip=("+z",) if d < 0 else ("-z",))
    # outside of the box (seen through other rooms' windows): world-lit
    for key in L.ORDER:
        w = R.walls[key]
        o = w.o + w.OUT * t - w.U * t + V((0, 0, -t))
        holes = [(u0 + t, u1 + t, v0 + t, v1 + t) for (u0, u1, v0, v1, _) in R.wall_holes[key]]
        G.grid(flat, o, w.U, (0, 0, 1), w.length + 2 * t, H + 2 * t, holes,
               lambda u, v: "ext_base" if v < DADO + t else ("ext_trim" if v > H + 2 * t - 0.22 else "ext_wall"),
               w.OUT, vcuts=[DADO + t, H + 2 * t - 0.22], mode=P.WORLD)
        for (u0, u1, v0, v1, kind) in R.wall_holes[key]:
            if kind == "window":   # navy trim round the window outside
                for (a0, a1, b0, b1) in ((u0 - 0.12, u1 + 0.12, v0 - 0.12, v0), (u0 - 0.12, u1 + 0.12, v1, v1 + 0.12),
                                         (u0 - 0.12, u0, v0, v1), (u1, u1 + 0.12, v0, v1)):
                    G.box(flat, w.P((a0 + a1) / 2, (b0 + b1) / 2, t + 0.006), _wl(w, a1 - a0, 0.012, b1 - b0), "frame",
                          rot=_wall_rot(w), skip=("-y",), mode=P.WORLD)
    rh = [(x0 + hx + t, x1 + hx + t, y0 + hy + t, y1 + hy + t) for (x0, x1, y0, y1) in R.ceil_holes]
    G.grid(flat, (-hx - t, -hy - t, H + t), (1, 0, 0), (0, 1, 0), 2 * (hx + t), 2 * (hy + t), rh,
           lambda u, v: "ext_roof", (0, 0, 1), mode=P.WORLD)
    bh = [(x0 + hx + t, x1 + hx + t, y0 + hy + t, y1 + hy + t) for (x0, x1, y0, y1) in R.floor_holes]
    G.grid(flat, (-hx - t, -hy - t, -t), (1, 0, 0), (0, 1, 0), 2 * (hx + t), 2 * (hy + t), bh,
           lambda u, v: "ext_roof", (0, 0, -1), mode=P.WORLD)


def _wl(w, along, depth, up):
    return (along, depth, up)


def _wall_rot(w):
    from mathutils import Matrix
    return Matrix((w.U.normalized(), w.OUT.normalized(), V((0, 0, 1)))).transposed()


APERTURE_RING = 0.09          # sun-yellow ring round every light / sight aperture (2026-11-17, review item 6)
APERTURE_RING_PROUD = 0.012


def aperture_ring(buf, w, rect):
    """Flat sun-yellow ring on the inside face round a wall aperture: every hole that light or sight goes through looks
    the same, and nothing else in the chapter (clocks, posters) does."""
    u0, u1, v0, v1 = rect
    R = _wall_rot(w)
    b = APERTURE_RING
    for (a0, a1, c0, c1) in ((u0 - b, u1 + b, v0 - b, v0), (u0 - b, u1 + b, v1, v1 + b), (u0 - b, u0, v0, v1), (u1, u1 + b, v0, v1)):
        G.box(buf, w.P((a0 + a1) / 2, (c0 + c1) / 2, -APERTURE_RING_PROUD / 2), (a1 - a0, APERTURE_RING_PROUD, c1 - c0), "poster_sun",
              rot=R, skip=("+y",), mode=P.UNLIT)


def window_frame(buf, w, rect, t):
    """Navy trim round the opening on the inside face (1.2 cm proud) and mullions in the opening's centre plane."""
    u0, u1, v0, v1 = rect
    R = _wall_rot(w)
    b = 0.12
    for (a0, a1, c0, c1) in ((u0 - b, u1 + b, v0 - b, v0), (u0 - b, u1 + b, v1, v1 + b), (u0 - b, u0, v0, v1), (u1, u1 + b, v0, v1)):
        G.box(buf, w.P((a0 + a1) / 2, (c0 + c1) / 2, -0.006), (a1 - a0, 0.012, c1 - c0), "frame", rot=R, skip=("+y",))
    width, height = u1 - u0, v1 - v0
    m = 0.06
    if width >= 1.2:
        G.box(buf, w.P((u0 + u1) / 2, (v0 + v1) / 2, t / 2), (m, m, height), "frame", rot=R, skip=("+z", "-z"))
    if height >= 1.2:
        G.box(buf, w.P((u0 + u1) / 2, v0 + height * 0.62, t / 2), (width, m, m), "frame", rot=R, skip=("+x", "-x"))
    # a thin sill board inside (2 cm proud, below the window: relief rule <= 2 cm below 2.2 m)
    G.box(buf, w.P((u0 + u1) / 2, v0 - 0.02, -0.01), (width + 0.3, 0.02, 0.04), "frame", rot=R, skip=("+y",))


# ------------------------------------------------------------------------------------------------ props context

def prop_context(R):
    H = R.H
    spaces = {}
    for key in L.ORDER:
        sp = cprops.WallSpace(R.walls[key], H)
        for (u0, u1, v0, v1, kind) in R.wall_holes[key]:
            if kind == "door":
                m = 2.8 if v0 > 0.5 else 1.75     # nameplate above / beside, gate sign, power lamp
                sp.block(u0 - (m - 1.1), u1 + (m - 1.1), 0.0, H)
            else:
                sp.block(u0 - 0.35, u1 + 0.35, max(0.0, v0 - 0.4), min(H, v1 + 0.45))
        for f in R.fixtures:   # ledges / blocks: the wall around them is walkable space higher up
            if f.get("type") == "Block":
                c, s = f["center"], f["size"]
                lo = V((c["x"] - s["x"] / 2, c["z"] - s["z"] / 2, 0))
                hi = V((c["x"] + s["x"] / 2, c["z"] + s["z"] / 2, 0))
                pts = [R.walls[key].o]
                w = R.walls[key]
                # project the footprint onto the wall's u axis if the block is within 1 m of the wall
                corners = [V((x, y, 0)) for x in (lo.x, hi.x) for y in (lo.y, hi.y)]
                dist = min((-(p - w.o).dot(w.OUT)) for p in corners)
                if dist < 1.0:
                    us = [(p - w.o).dot(w.U) for p in corners]
                    sp.block(min(us) - 0.5, max(us) + 0.5, 0.0, H)
                _ = pts
        spaces[key] = sp
    raised = [k for k in L.ORDER if any(v0 > 0.5 for (_, _, v0, _, kind) in R.wall_holes[k] if kind == "door")]
    ctx = dict(spaces=spaces, height=H, rotatable=R.rot, seed=sum(ord(c) for c in R.id + R.level["levelId"]),
               picture=cpictures.picture_for(R.level["levelId"], R.id))
    with open(NUMERALS, encoding="utf-8") as f:
        for e in json.load(f)["numerals"]:
            if e["levelId"] == R.level["levelId"] and e["roomId"] == R.id:
                key = L.WALL_OF[e["wall"]]
                ctx["numeral"] = dict(wall=key, u=L.wall_u(key, float(e.get("offset", 0.0))), text=e["text"],
                                      height=float(e.get("height", 1.7)), centreY=float(e.get("centreY", 2.35)))
    if R.rot:
        return ctx
    # ceiling spots: away from the skylight, holes, raised-door walls, ledges
    hx, hy = R.hx, R.hy

    def ok(x, y, clear):
        if abs(x) > hx - clear or abs(y) > hy - clear:
            return False
        for (x0, x1, y0, y1) in R.ceil_holes:
            if x0 - clear < x < x1 + clear and y0 - clear < y < y1 + clear:
                return False
        if R.skylight and math.hypot(x - R.skylight[0], y - R.skylight[1]) < 1.6:
            return False
        for k in raised:
            w = R.walls[k]
            if -(V((x, y, 0)) - w.o).dot(w.OUT) < 1.6:
                return False
        for f in R.fixtures:
            if f.get("type") == "Block":
                c, s = f["center"], f["size"]
                if abs(x - c["x"]) < s["x"] / 2 + 1.0 and abs(y - c["z"]) < s["z"] / 2 + 1.0:
                    return False
        return True

    cands = [(x * 0.25, y * 0.25) for x in range(-int(hx * 4), int(hx * 4) + 1) for y in range(-int(hy * 4), int(hy * 4) + 1)]
    sky = R.skylight or (0.0, 0.0)
    lamp = [p for p in cands if ok(p[0], p[1], 1.2)]
    if lamp:
        # concept G: the lamp hangs ~1.7 m in front of the door wall, to one side of the doors, away from the skylight
        def score(key):
            w = R.walls[key]
            n = sum(1 for h in R.wall_holes[key] if h[4] == "door" and h[2] < 0.5)
            return (n, sum(1 for h in R.wall_holes[key] if h[4] == "door"), w.length)
        door_wall = max(L.ORDER, key=score)
        w = R.walls[door_wall]
        doors = [((h[0] + h[1]) / 2) for h in R.wall_holes[door_wall] if h[4] == "door"] or [w.length / 2]
        # along the wall: clear of the doors (their nameplates hang above them), then away from the skylight
        best_u, best_s = w.length / 2, -1e9
        u = 1.6
        while u <= w.length - 1.6 + 1e-6:
            q = w.P(u, 0, -1.7)
            sc = min([abs(u - c) for c in doors] + [2.4]) + 0.25 * math.hypot(q.x - sky[0], q.y - sky[1])
            if sc > best_s:
                best_u, best_s = u, sc
            u += 0.25
        target = w.P(best_u, 0, -1.7)
        lamp.sort(key=lambda p: math.hypot(p[0] - target.x, p[1] - target.y))
        ctx["lamp"] = lamp[0]
        ctx["lamp_drop"] = max(0.45, min(1.0, R.H - 3.0))
    return ctx


# ------------------------------------------------------------------------------------------------ clearance

def check_clearance(R, B, eps=1e-3):
    """The presentation-layer rule, checked on every prop vertex (raises): no colliders exist for any of this, so
    nothing may reach into walkable space.
      wall props: below RELIEF_TOP at most FLAT_RELIEF (2 cm) in front of a wall (or inside the wall / outside the box);
      hanging props: lowest point >= 2.6 m;
      rotating rooms: every prop vertex within 2 cm of a face;
      no prop vertex inside a door opening's walk-through volume (opening rect, 1.2 m into the room)."""
    hx, hy, H = R.hx, R.hy, R.H
    bad = []

    def depth_in(p):
        """Distance into the room from the nearest face (negative = inside a wall / outside the box)."""
        return min(p.x + hx, hx - p.x, p.y + hy, hy - p.y, p.z, H - p.z)

    def wall_depth(p):
        return min(p.x + hx, hx - p.x, p.y + hy, hy - p.y)

    for key in ("wallprops", "props"):
        for v in B[key].verts:
            d = depth_in(v)
            if d <= eps:
                continue   # inside a wall / the reveal / outside
            if R.rot and d > cprops.FLAT_RELIEF + eps:
                bad.append((key, "rotating room relief", tuple(round(c, 3) for c in v)))
            elif key == "wallprops" and v.z < cprops.RELIEF_TOP and wall_depth(v) > cprops.FLAT_RELIEF + eps:
                bad.append((key, "relief below 2.2 m", tuple(round(c, 3) for c in v)))
            elif key == "props" and v.z < 2.6 - eps:
                bad.append((key, "hanging below 2.6 m", tuple(round(c, 3) for c in v)))
            for wk in L.ORDER:
                w = R.walls[wk]
                rel = v - w.o
                u, d_in = rel.dot(w.U), -rel.dot(w.OUT)
                for (u0, u1, v0, v1, kind) in R.wall_holes[wk]:
                    if kind == "door" and u0 - 0.05 < u < u1 + 0.05 and v0 - 0.05 < v.z < v1 + 0.05 and 0 < d_in < 1.2:
                        bad.append((key, f"in door opening on {wk}", tuple(round(c, 3) for c in v)))
    # furniture: drawn inside its Block's box (the gameplay collider), at most 1 cm outside it
    boxes = [cprops.block_box(f) for f in R.fixtures if f.get("type") == "Block" and f.get("look")]
    for v in B["furniture"].verts:
        if not any(all(lo[i] - 0.01 - eps <= v[i] <= hi[i] + 0.01 + eps for i in range(3)) for (lo, hi) in boxes):
            bad.append(("furniture", "outside its block box", tuple(round(c, 3) for c in v)))
    if bad:
        raise RuntimeError(f"compile_comic_room {R.id}: props break the clearance rule: {bad[:6]} (+{max(0, len(bad) - 6)})")


# ------------------------------------------------------------------------------------------------ bake

def bake_mask(objs, key_casters, res, lamp_pos, samples=16):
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
    sc.cycles.max_bounces = 1
    sc.cycles.diffuse_bounces = 0
    w = bpy.data.worlds.new("Black")
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.0
    sc.world = w
    mat = bpy.data.materials.new("BakeWhite")
    mat.use_nodes = True
    img = bpy.data.images.new("Mask", res, res, alpha=False, float_buffer=True)
    tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image = img
    mat.node_tree.nodes.active = tex
    for o in objs:
        o.data.materials.clear()
        o.data.materials.append(mat)
    # lights
    sun = bpy.data.lights.new("Key", "SUN")
    sun.energy = math.pi            # diffuse direct (no colour) = N.L
    sun.angle = 0.0
    sun_ob = bpy.data.objects.new("Key", sun)
    sc.collection.objects.link(sun_ob)
    sun_ob.rotation_euler = (-KEY).to_track_quat("-Z", "Y").to_euler()
    lamp = bpy.data.lights.new("Lamp", "POINT")
    lamp.shadow_soft_size = 0.0
    # value = P * cos / (4 pi^2 d^2) ; G = 0.5 * value -> 0.5 at LAMP_REACH facing: P = 4 pi^2 R^2
    lamp.energy = 4 * math.pi ** 2 * LAMP_REACH ** 2
    lamp_ob = bpy.data.objects.new("Lamp", lamp)
    sc.collection.objects.link(lamp_ob)
    lamp_ob.location = lamp_pos if lamp_pos is not None else V((0, 0, 0))
    bake = sc.render.bake
    bake.use_pass_direct, bake.use_pass_indirect, bake.use_pass_color = True, False, False
    bake.margin = 6
    bake.margin_type = "EXTEND"
    bake.use_clear = False
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    out = np.zeros((res, res, 3), np.float32)
    passes = [("R", sun_ob, key_casters)]
    if lamp_pos is not None:
        passes.append(("G", lamp_ob, None))
    for ch, light, casters in passes:
        sun_ob.hide_render = light is not sun_ob
        lamp_ob.hide_render = light is not lamp_ob
        for o in bpy.context.scene.objects:
            if o.type == "MESH":
                o.visible_shadow = casters is None or o in casters
        img.pixels.foreach_set([0.0] * (res * res * 4))
        bpy.ops.object.bake(type="DIFFUSE")
        px = np.empty(res * res * 4, np.float32)
        img.pixels.foreach_get(px)
        px = px.reshape(res, res, 4)[..., 0]
        print(f"BAKE {ch} max {px.max():.3f} mean {px.mean():.4f}")
        out[..., "RG".index(ch)] = np.clip(px * (1.0 if ch == "R" else 0.5), 0, 1)
    for o in bpy.context.scene.objects:
        if o.type == "MESH":
            o.visible_shadow = True
    return out


def write_png(path, rgb):
    """8-bit RGB PNG (rows top to bottom), no external modules."""
    import struct
    import zlib
    h, w, _ = rgb.shape
    raw = b"".join(b"\x00" + rgb[y].tobytes() for y in range(h))

    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)
    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0)) +
                chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


def unwrap(objs, density):
    import numpy as np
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
    # smallest atlas that reaches 80 % of the target density (a power of two up costs 4x)
    while res < 4096 and res * res * 0.55 < area * (0.8 * density) ** 2:
        res *= 2
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, margin=4.0 / res)
    bpy.ops.object.mode_set(mode="OBJECT")
    uv_area = 0.0
    for o in objs:
        uv = o.data.uv_layers["Light"].data
        for p in o.data.polygons:
            pts = [uv[li].uv for li in p.loop_indices]
            for j in range(1, len(pts) - 1):
                uv_area += abs((pts[j] - pts[0]).cross(pts[j + 1] - pts[0])) / 2
    got = res * math.sqrt(uv_area / area) if area > 0 else 0
    _ = np
    return res, got, area


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    level_json, room_id = os.path.abspath(argv[0]), argv[1]
    density = float(argv[argv.index("--density") + 1]) if "--density" in argv else 40.0
    t0 = time.time()
    level, room = L.load(level_json, room_id)
    P.apply_theme(level["levelId"])   # per-wing palette (cpalette.THEMES)
    out = os.path.abspath(argv[argv.index("--out") + 1]) if "--out" in argv else os.path.join(
        ROOT, "Assets/_Project/Art/CompiledComic", level["levelId"], room_id)
    os.makedirs(out, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    R = Room(level, room)
    # props = hanging things (the only casters for the room key light: a lamp's shadow on the floor); wallprops =
    # wall-mounted things and window frames (cast for the lamp only: a key shadow under a shelf ran 1.6 m down the wall)
    B = {k: G.Buf(k) for k in ("shell", "props", "wallprops", "furniture", "flat")}
    build_shell(R, B)
    ctx = prop_context(R)
    placed = cprops.place(ctx, B)
    furniture = cprops.place_furniture(R.fixtures, B["furniture"], R.rot, f"{level['levelId']}/{R.id}")
    lamp_pos = cprops.lamp_light_point(ctx["lamp"], R.H, ctx["lamp_drop"]) if ctx.get("lamp") else None
    check_clearance(R, B)
    objs = {k: b.build() for k, b in B.items() if not b.empty()}
    baked = [objs[k] for k in ("shell", "props", "wallprops", "furniture") if k in objs]
    res, got, area = unwrap(baked, density)
    print(f"ATLAS {res} density {got:.1f} texels/m area {area:.0f} m2")
    tb = time.time()
    # key-light casters: hanging props (a lamp's shadow on the floor) and floor furniture (its hard shadow)
    mask = bake_mask(baked, {objs[k] for k in ("props", "furniture") if k in objs}, res, lamp_pos)
    bake_s = time.time() - tb
    import numpy as np
    write_png(os.path.join(out, "Light.png"), (np.clip(mask, 0, 1) * 255 + 0.5).astype(np.uint8)[::-1])
    # opening markers (axis check in Unity): a 2 cm quad at each opening centre, facing into the room
    mk = G.Buf("Markers")
    marker_objs = []
    for (sock, c, n) in R.openings:
        b = G.Buf(f"Opening_{sock}")
        G.disc(b, c + n * 0.01, n, 0.02, "ink", segments=4, mode=P.UNLIT)
        marker_objs.append(b.build())
    _ = mk
    # two asymmetric axis markers (Unity expects them at (1, 0.5, 0) and (0, 0.5, 1)): fix the FBX axes unambiguously
    for name, c in (("Axis_X", V((1.0, 0.0, 0.5))), ("Axis_Z", V((0.0, 1.0, 0.5)))):
        b = G.Buf(name)
        G.disc(b, c, (0, 0, 1), 0.02, "ink", segments=4, mode=P.UNLIT)
        marker_objs.append(b.build())
    # one Shell object
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs.values():
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs["shell"]
    bpy.ops.object.join()
    shell = bpy.context.active_object
    shell.name = shell.data.name = "Shell"
    shell.data.materials.clear()
    tris = sum(len(p.vertices) - 2 for p in shell.data.polygons)
    bpy.ops.object.select_all(action="DESELECT")
    shell.select_set(True)
    for o in marker_objs:
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, "Room.fbx"), use_selection=True,
                             apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                             mesh_smooth_type="FACE", bake_space_transform=True, use_tspace=False,
                             colors_type="SRGB", path_mode="STRIP", use_custom_props=False)
    manifest = dict(levelId=level["levelId"], roomId=room_id, hash=room_hash(level_json, room_id),
                    styleVersion=STYLE_VERSION, scriptVersion=script_version(), lightmap=res,
                    texelsPerMetre=round(got, 1), triangles=tris, rotatable=R.rot,
                    skylight=list(R.skylight) if R.skylight else None,
                    lamp=list(ctx["lamp"]) if ctx.get("lamp") else None, props=[p[0] for p in placed],
                    furniture=furniture, picture=ctx.get("picture_at"),
                    openings=[o[0] for o in R.openings],
                    size=dict(x=L.RX, y=L.H_COLL, z=L.RY), bakeSeconds=round(bake_s, 1),
                    totalSeconds=round(time.time() - t0, 1))
    with open(os.path.join(out, "manifest.json"), "w") as f:
        json.dump(manifest, f, indent=1)
    print("COMPILED", json.dumps(manifest))


if __name__ == "__main__":
    main()
