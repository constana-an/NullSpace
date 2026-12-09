"""SnowInn_v1 room compiler (chapter 6): level JSON + roomId -> a compiled, Cycles-baked room for Unity.

  Blender -b --factory-startup -P Tools/Blender/ch6/inn/compile_inn_room.py -- <level.json> <roomId>
          [--density 20] [--samples 256] [--out <dir>]

Output: Assets/_Project/Art/CompiledSnowInn/<levelId>/<roomId>/{Room.fbx, Light.exr, manifest.json}.
The shell replaces Greybox's walls / floor / ceiling / window frames (SnowInnLevelStyle); door frames, membranes,
glass, the safety band and the axis disc stay gameplay renderers (restyled in Unity). Never a collider.

Inside: plaster walls with posts, nageshi and skirting, coffered ceiling, tatami floor (painted into the floor plane:
the safety band of a rotatable cube is 8 mm proud, so its four band faces stay flat), shoji, hearth, hanging lamp,
cushions, tokonoma for a "Toko*" Block. Outside: plaster with posts, a stone plinth under a raised floor.
Light: Cycles DIFFUSE (direct + indirect, no colour) into one atlas; lamps fixed to the shell (they turn with it).
"""
import json
import math
import os
import sys
import time

import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import igeom as G  # noqa: E402
import ihash  # noqa: E402
import iparts as Pt  # noqa: E402

V = Vector
ROOT = os.path.abspath(os.path.join(HERE, "../../../.."))
OPEN = 2.2

# C6-03：高窗和光池是烘焙外观，无开口、运行时灯具和自发光材质。
# side, wall offset (ratio), landing (x,z ratios), watts, opening angle.
C6_MAIN_GALLERIES = {
    "reception": (("North", -.25, -.17, .03, 230, 30), ("West", -.29, -.31, -.19, 88, 27)),
    "ice_gallery": (("North", -.23, -.24, .03, 154, 29), ("South", .27, .27, -.10, 137, 28)),
    "upper_gallery": (("North", .27, .25, .14, 150, 29), ("South", -.27, -.24, -.10, 105, 25)),
    "bath_entry": (("North", -.28, -.18, .06, 205, 31), ("East", -.32, .20, -.19, 104, 26)),
    "service_gallery": (("West", -.28, -.05, -.23, 133, 29), ("East", .34, .03, .27, 140, 30)),
}
C6_KEYS = {**C6_MAIN_GALLERIES, "guest_corridor": (("North", .26, .20, -.08, 132, 29),)}
# C6-L1 chapter lighting (the act look at runtime splits the bake by warmth: cool = moon, neutral = fills, warm =
# lamps; see Rendering/SnowInnActLook.cs - keep the three colour families apart). Moon beam through a clerestory: a
# collimated rectangle (crisp parallelogram), cool; a dimmer second beam from the same window lands on the opposite
# wall; the fill is near-neutral and dim (the old 84-100 W ceiling fill made walls and ceilings as bright as the floor);
# ice-slot ends get hard warm lamp pools.
MOON_BEAM = "#7E97FF"
BEAM_SPREAD = 1.2          # degrees: the patch keeps the clerestory's shape, edges crisp
BEAM_GAIN = 0.068
BEAM_WALL = 0.2            # the second patch (opposite wall), relative to the floor patch (review 2026-12-08 c: was 0.42)
# Review 2026-12-08 c (art direction: "some light reads like gallery lighting, not like it grew out of this place"): one
# clerestory per room keeps a clear window-grid patch (bake-only bars in front of its beam = the pane's mullions and
# transom); every other clerestory beam is dimmed and loses its shaft; the fills drop so the cabinet bottoms and the
# beam corners stay properly dark.
BEAM_SECONDARY = 0.35      # the other clerestories' floor beams, relative to their old power
GRID = []                  # bake-only occluder boxes (centre, size): the primary beam's window grid, never exported
BEAM_SIZE = (1.62, .64)    # the lit rectangle (= the pane)
FILL = "#FFEFE0"           # near-neutral (the act look's neutral band)
FILL_W = {"main": 30.0, "guest": 28.0}    # review 2026-12-08 c: was 40 / 34
DUSK_WORLD_C6 = 0.10       # the dusk sky through the door gaps (was 0.19)
LAMP_POOL = "#FFD6A8"      # warm white-amber lamp pools (the act look's warm band; less orange than the lamps)
# a lamp pool = a crisp-edged dim cone + a narrower soft-edged bright core: brightest under the lamp, fading out to a
# clean edge (light, not a painted disc)
LAMP_POOL_EDGE = (30.0, .06, 80.0)        # angle, blend, W
LAMP_POOL_CORE = (24.0, .85, 150.0)
# the clerestory pane is the moon's source: cool bright glass (the evening sky), self-lit, two dark mullions (no grid)
G.P.HEX["moon_glass"] = "#B2C2F4"
G.P.EMIT["moon_glass"] = 1.3

# C6-L2 light layers. The bake is no longer one mixed atlas: every bake light belongs to one of three layers, each layer
# is baked on its own (white light, OIDN), reduced to luminance and packed into one channel of Light.exr -
#   R = sun   low dusk sun through windows and clerestories (crisp collimated beams) + the open-air low sun
#   G = sky   soft daylight: window / clerestory panes as area lights, the room fills, the sky through door gaps
#   B = lamp  paper wall lanterns, andon, ice-slot lamp pools, pool lanterns, embers, lit shoji of a yard
# SHD_SnowInn_Compiled mixes them per act (Rendering/SnowInnActLook.cs): dusk = warm sun beams + mauve sky + dim lamps,
# night = no sun, a dim blue sky (moon), the lamps lead; dawn = bright cool white sky, lamps out. Same size as before
# (one RGB atlas). Layer colours come from the act look, so a bake light's own colour no longer matters (luminance).
LAYERS = ("sun", "sky", "lamp")
LAYER_VERSION = "sun,sky,lamp"
SUN_STRETCH = 1.3          # dusk: the clerestory beam lands 1.3x farther from its wall (lower sun, longer patch)
WINDOW_SUN_ELEV = 27.0     # dusk sun through a real window: elevation (deg) of the collimated beam
WINDOW_SUN_W = 11.0        # W per m^2 of window
PANE_SKY_W = 26.0          # soft sky from a clerestory pane (area light at the glass)
LANTERN_W = 95.0           # paper wall lantern (lamp layer)
LANTERN_SIZE = (.34, .48)  # box; paper .26 x .40, 3 cm proud, centre 2.0 m (under the nageshi)
LANTERN_V = 2.0


def layer_of(kind, args):
    if kind in ("beam", "sunarea"):
        return "sun"
    if kind in ("point", "pool", "spot"):
        return "lamp"
    if kind == "rect":
        return "sky"
    c = args[-1].lstrip("#")
    return "lamp" if int(c[0:2], 16) - int(c[4:6], 16) > 0x40 else "sky"   # warm area (lit yard shoji) = lamp


def wall_lanterns(R, B, count, avoid=()):
    """Flush paper lanterns on free wall (lamp layer): the night's main light. Collision free, 3 cm proud, below the
    nageshi, never on doors / windows / shoji, nor near a prop or a Block standing against the wall. Greedy: each pick is
    as far as possible from `avoid` (the sun patches) and from earlier picks. Returns bake lights."""
    props = [vec(p, "position") for p in R.dressing.get("props", [])]
    blocks = [(vec(f, "center"), vec(f, "size")) for f in R.fixtures if f.get("type", "Block") == "Block"]
    cands = []
    for side in ("North", "South", "East", "West"):
        o, U, Vv, N, ulen, ush, _, _ = wall_frame(R, side, True)
        holes = [(a + ush, b + ush) for (a, b, v0, v1, _, _) in R.wall_holes(side)
                 if v0 < LANTERN_V + .4 and v1 > LANTERN_V - .4]
        holes += [(a + ush, b + ush) for (a, b, v0, v1) in R.shoji_rects(side)]
        u = 0.9
        while u <= ulen - 0.9:
            p = o + U * u + Vv * LANTERN_V
            ok = all(not (a - .45 < u < b + .45) for a, b in holes)
            for (px, py, pz) in props:
                q = V((px, pz, py))
                if (q - p).dot(N) < 1.3 and abs((q - p).dot(U)) < 1.0:
                    ok = False
            for (c, s) in blocks:
                q = V((c[0], c[2], c[1]))
                ext_n = (abs(N.x) * s[0] + abs(N.y) * s[2]) / 2
                ext_u = (abs(U.x) * s[0] + abs(U.y) * s[2]) / 2
                if (q - p).dot(N) - ext_n < .6 and abs((q - p).dot(U)) < ext_u + .5 and c[1] + s[1] / 2 > 1.2:
                    ok = False
            if ok:
                cands.append((side, u, p, U, Vv, N))
            u += 0.25
    picks = []
    for _ in range(count):
        best, score = None, -1.0
        for cd in cands:
            d = min([(cd[2] - q).length for q in avoid] + [(cd[2] - k[2]).length for k in picks] + [99.0])
            if d > score:
                best, score = cd, d
        if best is None:
            break
        picks.append(best)
    lights = []
    for side, u, p, U, Vv, N in picks:
        bw, bh = LANTERN_SIZE
        G.box(B["relief"], p + N * 0.015, _size(U, Vv, N, bw, bh, 0.03), "wood", skip=_back(N))
        G.box(B["relief"], p + N * 0.032, _size(U, Vv, N, bw - .08, bh - .08, 0.006), "shoji_out", skip=_back(N))
        G.box(B["relief"], p + Vv * (bh / 2 + .03) + N * .03, _size(U, Vv, N, bw + .06, .04, .06), "wood_m", skip=_back(N))
        lights.append(("point", (f"Lantern_{side}_{u:.2f}", (p + N * 0.26).to_tuple(), LANTERN_W, "#FFFFFF", 0.07)))
    return lights


def window_sun(R):
    """Dusk sun through every real window: a collimated window-shaped beam, low (WINDOW_SUN_ELEV), landing deep in the
    room (sun layer). Returns (bake lights, shaft specs (pane centre, floor target, along, up, width, height))."""
    lights, shafts = [], []
    W, D = R.W, R.D
    for wdw in R.windows:
        side = wdw["wall"]
        n = {"South": V((0, -1, 0)), "North": V((0, 1, 0)), "East": V((1, 0, 0)), "West": V((-1, 0, 0))}[side]
        along = V((1, 0, 0)) if side in ("North", "South") else V((0, 1, 0))
        off, e, h, w = wdw.get("offset", 0.0), wdw.get("elevation", 1.0), wdw["height"], wdw["width"]
        half = D / 2 if side in ("North", "South") else W / 2
        c = along * off + n * half + V((0, 0, e + h / 2))           # pane centre on the inner face
        reach = min((e + h / 2) / math.tan(math.radians(WINDOW_SUN_ELEV)), 2 * half - .6)
        tgt = c - n * reach
        tgt.z = 0.0
        src = c + (c - tgt).normalized() * .5
        lights.append(("beam", (f"SunWindow_{side}_{off:.1f}", src, tgt.to_tuple(), along.to_tuple(),
                                WINDOW_SUN_W * w * h, (w, h), "#FFFFFF")))
        shafts.append((c.copy(), tgt.copy(), along.copy(), w * .85, h * .85))
    return lights, shafts


SHAFTS = []   # (pane centre, floor target, along, width, height): filled by dressing(), drawn by shaft_mesh()


def shaft_mesh(shafts):
    """Light shafts (SHD_SnowInn_Shaft, never baked, never a collider): per beam, crossed parallelogram slices from the pane
    to the floor patch - SLICES along the pane's width and SLICES across it. UV0 = (across 0..1, along 0..1),
    UV1 = (beam length m, slice width m) for the shader's soft edges and fades. Returns None without beams."""
    if not shafts:
        return None
    import bmesh
    me = bpy.data.meshes.new("LightShafts")
    bm = bmesh.new()
    uv0 = bm.loops.layers.uv.new("UVMap")
    uv1 = bm.loops.layers.uv.new("UVLen")
    for (c, tgt, along, w, h) in shafts:
        d = tgt - c
        length = d.length
        dn = d.normalized()
        a = (along - dn * along.dot(dn)).normalized()
        b = dn.cross(a).normalized()
        for axis, other, ext, oext in ((a, b, w, h), (b, a, h, w)):
            for k in range(3):
                o = other * (oext * (k - 1) / 3.0)
                p0, p1 = c + o - axis * ext / 2, c + o + axis * ext / 2
                vs = [bm.verts.new(p) for p in (p0, p1, p1 + d, p0 + d)]
                f = bm.faces.new(vs)
                for loop, (u, v) in zip(f.loops, ((0, 0), (1, 0), (1, 1), (0, 1))):
                    loop[uv0].uv = (u, v)
                    loop[uv1].uv = (length, ext)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new("LightShafts", me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def vec(d, k, default=(0.0, 0.0, 0.0)):
    v = d.get(k)
    return (v["x"], v["y"], v["z"]) if v else default


# ------------------------------------------------------------------------------------------------ room model

class Room:
    def __init__(self, room, dressing=None):
        self.room = room
        self.dressing = dressing or {}
        self.kind = self.dressing.get("kind", "")
        # C6-B1 room options (SnowInnDressing.json, hashed with the room's dressing): a yard whose footprint lanterns are
        # drawn by ArtParts keeps their light and snow mounds but not the stone geometry (two lanterns overlapped in
        # Room_BYARD); windowShoji false leaves out the slid-aside shoji beside windows (it read as a paper door, ⑦).
        self.lantern_geometry = bool(self.dressing.get("lanternGeometry", True))
        self.window_shoji = bool(self.dressing.get("windowShoji", True))
        if self.kind not in ("", "bath", "guest_corridor", *C6_MAIN_GALLERIES):
            raise ValueError(f"Unknown Snow Inn room dressing kind: {self.kind}")
        sx, sy, sz = vec(room, "size")
        self.W, self.H, self.D = sx, sy, sz           # Blender x, z, y extents
        self.t = room.get("wallThickness", 0.25)
        self.pos = vec(room, "position")
        rot = room.get("rotation") or {}
        self.axes = [a.upper() for a in rot.get("allowedAxes", [])]
        self.rot = bool(self.axes)
        self.doors = room.get("doors", [])
        self.windows = room.get("windows", [])
        self.fixtures = room.get("fixtures", [])
        # Ch6 P2 footprints: a room with a footprint trail is a walled snow courtyard (snow floor, open to the sky,
        # the inn's facades with eaves all round); its ceiling stays collision only
        self.yard = bool(room.get("footprints")) and not self.rot
        self.shoji = room.get("shoji", [])
        # Ch6 P2 §9 water: a room with pools is a bath hall (stone pool floor, stone decks with a coping and hinoki
        # boards, lanterns over the water) instead of a tatami room
        self.pools = room.get("pools", [])
        self.bath = (bool(self.pools) or self.kind == "bath") and not self.rot and not self.yard

    def shoji_rects(self, side):
        """Ch6 P2 shoji panels on this wall: (along0, along1, v0, v1) in Unity wall coordinates; the gameplay renderers
        (paper + frame) sit 4 cm proud, so the wall relief must stop at them (the paper hides the painted plaster)."""
        out = []
        for s in self.shoji:
            if s.get("wall") != side:
                continue
            off, w, e, h = s.get("offset", 0.0), s["width"], s.get("elevation", 0.0), s["height"]
            out.append((off - w / 2 - 0.05, off + w / 2 + 0.05, e, e + h + 0.05))
        return out

    def flat(self, face):
        """Faces that carry the safety band in a rotatable room (normal perpendicular to an axis) stay flat."""
        if not self.rot:
            return False
        normal_axis = {"Floor": "Y", "Ceiling": "Y", "North": "Z", "South": "Z", "East": "X", "West": "X"}[face]
        return any(a != normal_axis for a in self.axes)

    def wall_holes(self, side):
        """(along0, along1, v0, v1) in Unity wall coordinates (along = tangent offset from the wall centre)."""
        holes = []
        for d in self.doors:
            if d.get("wall") != side:
                continue
            w, h = d.get("width", OPEN), d.get("height", OPEN)
            f = d.get("frameThickness", 0.15)
            e = d.get("elevation", 0.0)
            if d.get("up") not in (None, "", "Up"):
                raise ValueError(f"{self.room['roomId']}: door {d['socketId']} with a sideways up is not supported yet")
            off = d.get("offset", 0.0)
            holes.append((off - w / 2 - f, off + w / 2 + f, e, e + h + f, "door", d))
        for wdw in self.windows:
            if wdw.get("wall") != side:
                continue
            f = wdw.get("frameThickness", 0.1)
            off, w, h, e = wdw.get("offset", 0.0), wdw["width"], wdw["height"], wdw.get("elevation", 1.0)
            holes.append((off - w / 2 - f, off + w / 2 + f, e - f, e + h + f, "window", wdw))
        return holes

    def hatch(self, side):
        for d in self.doors:
            if d.get("wall") == side:
                f = d.get("frameThickness", 0.15)
                w, h = d.get("width", OPEN), d.get("height", OPEN)
                cx, cz = d.get("offset", 0.0), d.get("offsetZ", 0.0)
                half = max(w, h) / 2 + f          # square doors (v1.1 Q3)
                return (cx - half, cx + half, cz - half, cz + half, d)
        return None


def wall_frame(R, side, inner):
    """(origin, U, Vv, N, ulen, u_shift, v_shift): plane origin, along axis, up, normal (into the room for the inner
    face, out of it for the outer), length; u = along + u_shift, v = vert + v_shift."""
    W, D, H, t = R.W, R.D, R.H, R.t
    up = V((0, 0, 1))
    if side in ("North", "South"):
        s = 1 if side == "North" else -1
        if inner:
            return V((-W / 2, s * D / 2, 0)), V((1, 0, 0)), up, V((0, -s, 0)), W, W / 2, 0.0, H
        return V((-W / 2 - t, s * (D / 2 + t), -t)), V((1, 0, 0)), up, V((0, s, 0)), W + 2 * t, W / 2 + t, t, H + 2 * t
    s = 1 if side == "East" else -1
    if inner:
        return V((s * W / 2, -D / 2, 0)), V((0, 1, 0)), up, V((-s, 0, 0)), D, D / 2, 0.0, H
    return V((s * (W / 2 + t), -D / 2 - t, -t)), V((0, 1, 0)), up, V((s, 0, 0)), D + 2 * t, D / 2 + t, t, H + 2 * t


# ------------------------------------------------------------------------------------------------ shell

NAGESHI = (2.35, 2.51)
SKIRT = 0.08


def wall_inner(R, B, side):
    o, U, Vv, N, ulen, ush, _, vlen = wall_frame(R, side, True)
    holes = [(a + ush, b + ush, v0, v1) for (a, b, v0, v1, _, _) in R.wall_holes(side)]
    panels = [(a + ush, b + ush, v0, v1) for (a, b, v0, v1) in R.shoji_rects(side)]
    flat = R.flat(side)
    posts = post_positions(ulen, holes + panels, R, side)
    nag = NAGESHI if R.H >= 3.2 else None

    # a flat face (it carries a rotatable room's safety band) gets the same posts / nageshi / skirting PAINTED flush
    # into the plaster (lead r3 cube_before: the blank face read as an empty washed-out panel); no relief, no proud parts
    layer = R.kind in C6_MAIN_GALLERIES and not flat
    courses = (.37, .69, 1.01)
    blocks = sorted({.59 + i * 1.03 + o for i in range(math.ceil(ulen / 1.03)) for o in (0, .515)})
    def key(u, v):
        if v < SKIRT:
            return "wood"
        if nag and nag[0] <= v <= nag[1]:
            return "wood"
        if any(abs(u - p) <= 0.07 for p in posts):
            return "wood"
        if layer and v < 1.05:
            band = sum(v > h for h in courses)
            if any(abs(v-h) < .0051 for h in courses) or any(
                    abs(u-x) < .0041 and i%2 == band%2 for i,x in enumerate(blocks)):
                return "dado_seam"
            return "dado"
        return "plaster"

    ucuts = {c for p in posts for c in (p - 0.07, p + 0.07)}
    vcuts = {SKIRT} | (set(nag) if nag else set())
    if layer:
        ucuts.update(c for x in blocks for c in (x-.004,x+.004))
        vcuts.update({1.05} | {c for h in courses for c in (h-.005,h+.005)})
    G.grid(B["shell"], o, U, Vv, ulen, vlen, holes, key, N, ucuts, vcuts)
    # reveals: wall thickness inside every hole (door frames cover theirs; windows show wood)
    for (a, b, v0, v1, kind, _) in R.wall_holes(side):
        G.reveal(B["shell"], o, U, Vv, -N, (a + ush, b + ush, v0, v1), R.t, "wood_l" if kind == "window" else "plaster")
    if flat:
        return
    # relief: posts, nageshi, skirting (stopping at holes and shoji panels)
    holes = holes + panels
    for p in posts:
        spans = [(0.0, vlen)]
        for (u0, u1, v0, v1) in holes:
            if u0 - 0.08 < p < u1 + 0.08:
                spans = [s for (a, b) in spans for s in ((a, min(b, v0)), (max(a, v1), b)) if s[1] - s[0] > 0.05]
        for (a, b) in spans:
            G.box(B["relief"], o + U * p + Vv * ((a + b) / 2) + N * 0.03, _size(U, Vv, N, 0.14, b - a, 0.06), "wood",
                  skip=_back(N))
    bands = ([(NAGESHI[0], NAGESHI[1], .08, "wood")] if nag else []) + [(0.0, SKIRT, .02, "wood")]
    if layer:
        bands += [(1.035, 1.09, .037, "wood_l"), (R.H-.34, R.H-.26, .105, "wood_m"),
                  (R.H-.26, R.H-.15, .16, "wood"), (R.H-.15, R.H, .22, "roof_edge")]
    for (v0, v1, proud, k) in bands:
        for (a, b) in runs(ulen, [(u0, u1) for (u0, u1, hv0, hv1) in holes if hv0 < v1 and hv1 > v0]):
            G.box(B["relief"], o + U * ((a + b) / 2) + Vv * ((v0 + v1) / 2) + N * (proud / 2),
                  _size(U, Vv, N, b - a, v1 - v0, proud), k, skip=_back(N))


def yard_wall(R, B, side):
    """Courtyard mode: the wall seen from the snow is the inn's outside - a stone plinth, dark posts, plaster, a row of
    warm-lit shoji windows between the posts, and the eaves overhanging the yard (above any jump: collision free)."""
    o, U, Vv, N, ulen, ush, _, vlen = wall_frame(R, side, True)
    holes = [(a + ush, b + ush, v0, v1) for (a, b, v0, v1, _, _) in R.wall_holes(side)]
    G.grid(B["shell"], o, U, Vv, ulen, vlen, holes, lambda u, v: "plinth" if v < 0.45 else "plaster_out", N, set(), {0.45})
    for (a, b, v0, v1, kind, _) in R.wall_holes(side):
        G.reveal(B["shell"], o, U, Vv, -N, (a + ush, b + ush, v0, v1), R.t, "wood_l" if kind == "window" else "plaster")
    n = max(1, round(ulen / 1.8))
    posts = [min(max(i * ulen / n, 0.09), ulen - 0.09) for i in range(n + 1)]
    posts = [p for p in posts if not any(u0 - 0.1 < p < u1 + 0.1 for (u0, u1, v0, _) in holes if v0 < 0.3)]
    for (u0, u1, v0, _) in holes:
        if v0 < 0.3:
            posts += [u0 - 0.1, u1 + 0.1]
    posts = sorted(p for p in posts if 0.05 < p < ulen - 0.05)
    lights = []
    for p in posts:
        G.box(B["relief"], o + U * p + Vv * (vlen / 2) + N * 0.05, _size(U, Vv, N, 0.18, vlen, 0.1), "wood", skip=_back(N))
    # sill (dark wood) on the plinth, a wood band under the eaves
    for (v0, v1) in ((0.45, 0.6), (vlen - 0.55, vlen - 0.35)):
        for (a, b) in runs(ulen, [(u0, u1) for (u0, u1, hv0, hv1) in holes if hv0 < v1 and hv1 > v0]):
            G.box(B["relief"], o + U * ((a + b) / 2) + Vv * ((v0 + v1) / 2) + N * 0.06, _size(U, Vv, N, b - a, v1 - v0, 0.12),
                  "wood", skip=_back(N))
    # warm shoji windows between the posts (not over doors)
    for a, b in zip(posts, posts[1:]):
        if b - a < 1.0 or any(u0 - 0.1 < (a + b) / 2 < u1 + 0.1 or (a < u1 and b > u0) for (u0, u1, v0, _) in holes if v0 < 2.2):
            continue
        # about half the rooms round the yard are lit (a whole ring of glowing windows washed the snow orange)
        lit = (round(a * 7.3) + len(side)) % 5 in (0, 2)
        Pt.shoji(B["relief"], o + U * (a + 0.17) + Vv * 1.0 + N * 0.03, U, Vv, b - a - 0.34, 1.35, N,
                 paper="shoji_out" if lit else "paper", cell_u=0.52, cell_v=0.58, bar=0.04, proud=0.03)
        if lit:
            c = o + U * ((a + b) / 2) + Vv * 1.7 + N * 0.6
            lights.append(("area", (c.to_tuple(), (c + N * 3.0 - Vv * 1.7).to_tuple(), 3.5 * (b - a), b - a - 0.4, "#FFC890")))
    # eaves: a 0.8 m overhang of dark rafters + fascia just under the top, snow lying on it
    E = 0.8
    G.box(B["relief"], o + U * (ulen / 2) + Vv * (vlen - 0.12) + N * (E / 2), _size(U, Vv, N, ulen, 0.08, E), "wood")
    G.box(B["relief"], o + U * (ulen / 2) + Vv * (vlen - 0.2) + N * (E - 0.05), _size(U, Vv, N, ulen, 0.22, 0.1), "wood_m")
    G.box(B["relief"], o + U * (ulen / 2) + Vv * (vlen - 0.02) + N * (E / 2), _size(U, Vv, N, ulen, 0.12, E + 0.06), "snow")
    k = max(2, round(ulen / 0.6))
    for i in range(1, k):
        G.box(B["relief"], o + U * (i * ulen / k) + Vv * (vlen - 0.2) + N * (E / 2), _size(U, Vv, N, 0.06, 0.08, E), "wood")
    return lights


def yard_floor(R, B, rng):
    """Courtyard snow: one flat sheet at y = 0 (footprints are drawn on it) with a low drift along each wall foot."""
    W, D, t = R.W, R.D, R.t
    G.grid(B["shell"], V((-W / 2, -D / 2, 0)), V((1, 0, 0)), V((0, 1, 0)), W, D, [], "snow", (0, 0, 1))
    for side in ("North", "South", "East", "West"):
        o, U, Vv, N, ulen, _, _, _ = wall_frame(R, side, True)
        holes = [(a + ulen / 2, b + ulen / 2) for (a, b, v0, v1, _, _) in R.wall_holes(side) if v0 < 0.3]
        for (a, b) in runs(ulen, [(a - 0.1, b + 0.1) for (a, b) in holes]):
            G.lip(B["relief"], o + U * a + N * 0.0 - V((0, 0, 0.1)), o + U * b - V((0, 0, 0.1)), 0.2, "snow", out=tuple(N))
    # underside (seen from nowhere, but keeps the slab closed for the bake)
    G.grid(B["shell"], V((-W / 2 - t, -D / 2 - t, -t)), V((1, 0, 0)), V((0, 1, 0)), W + 2 * t, D + 2 * t, [], "plinth", (0, 0, -1))


def yard_lantern(R, B, rng):
    """The footprint trails' stone lanterns (the gameplay lantern's renderers are hidden by the style; its collider stays)."""
    lights = []
    stone = B["relief"] if R.lantern_geometry else G.Buf("discarded_lanterns")   # same rng draws either way
    for fp in R.room.get("footprints", []):
        x, _, z = vec(fp, "lantern")
        for k, lp in enumerate(Pt.stone_lantern(stone, (x, z, 0.0), rng, h=1.3)):
            lights.append(("point", (f"FP_{fp['id']}_{k}", lp, 30.0, "#FFC27A", 0.05)))
        for k in range(3):
            a = rng.uniform(0, math.tau)
            Pt.mound(B["relief"], (x + 0.42 * math.cos(a), z + 0.42 * math.sin(a), 0), rng.uniform(0.25, 0.34), rng, height=0.3)
    return lights


def _size(U, Vv, N, su, sv, sn):
    s = [0.0, 0.0, 0.0]
    for vec_, val in ((U, su), (Vv, sv), (N, sn)):
        ax = max(range(3), key=lambda i: abs(vec_[i]))
        s[ax] = val
    return s


def _back(N):
    ax = max(range(3), key=lambda i: abs(N[i]))
    return ("-" if N[ax] > 0 else "+") + "xyz"[ax],


def runs(length, cuts):
    """[0, length] minus the (a, b) intervals."""
    out, cur = [], 0.0
    for (a, b) in sorted(cuts):
        if a > cur + 0.02:
            out.append((cur, min(a, length)))
        cur = max(cur, b)
    if length - cur > 0.02:
        out.append((cur, length))
    return out


def post_positions(ulen, holes, R, side):
    n = max(1, round(ulen / 1.8))
    ps = [i * ulen / n for i in range(n + 1)]
    ps[0], ps[-1] = 0.07, ulen - 0.07
    for (u0, u1, v0, v1) in holes:            # posts frame every opening
        if v0 < 0.3:                          # doors: their frame is the post (gameplay renderer)
            continue
        ps += [u0 - 0.07, u1 + 0.07]
    out = []
    for p in sorted(ps):
        if any(u0 - 0.06 < p < u1 + 0.06 and v0 < 0.3 for (u0, u1, v0, v1) in holes):
            continue
        if R.rot and side in ("East", "West") and abs(p - ulen / 2) < 0.9:   # the axis disc
            continue
        if out and p - out[-1] < 0.5:
            continue
        out.append(p)
    return out


def wall_outer(R, B, side):
    o, U, Vv, N, ulen, ush, vsh, vlen = wall_frame(R, side, False)
    holes = [(a + ush, b + ush, v0 + vsh, v1 + vsh) for (a, b, v0, v1, _, _) in R.wall_holes(side)]
    G.grid(B["shell"], o, U, Vv, ulen, vlen, holes, "plaster_out", N)
    if R.rot:
        return
    n = max(1, round(ulen / 1.8))
    for i in range(n + 1):
        p = min(max(i * ulen / n, 0.09), ulen - 0.09)
        if any(u0 - 0.1 < p < u1 + 0.1 for (u0, u1, _, _) in holes):
            continue
        G.box(B["relief"], o + U * p + Vv * (vlen / 2) + N * 0.04, _size(U, Vv, N, 0.18, vlen, 0.08), "wood", skip=_back(N))
    # sill / eave bands on the outside (wood), interrupted by openings
    for (v0, v1) in ((0.0, 0.2), (vlen - 0.3, vlen)):
        for (a, b) in runs(ulen, [(u0, u1) for (u0, u1, hv0, hv1) in holes if hv0 < v1 and hv1 > v0]):
            G.box(B["relief"], o + U * ((a + b) / 2) + Vv * ((v0 + v1) / 2) + N * 0.05,
                  _size(U, Vv, N, b - a, v1 - v0, 0.1), "wood", skip=_back(N))


def c6_work_floor(R, B):
    """Long staggered matte timber for the three working rooms, on the original walk plane."""
    along_z = R.kind == "service_gallery"
    long, wide = (R.D, R.W) if along_z else (R.W, R.D)
    origin = V((-R.W / 2, -R.D / 2, 0))
    U, T = (V((0, 1, 0)), V((1, 0, 0))) if along_z else (V((1, 0, 0)), V((0, 1, 0)))
    span = 4.4 if along_z else 4.0
    n = max(1, round(wide / .245))
    w = wide / n
    tones = ("work_oak", "work_oak_alt")
    for j in range(n):
        o = origin + T * (j * w)
        joints = [a for i in range(math.ceil(long / span) + 1)
                  if .14 < (a := (i + (j % 3)*.31)*span) < long-.14]
        cuts = [k for q in joints for k in (q-.002, q+.002)]
        def key(u, v):
            if v > w-.004 or any(abs(u-q) < .0020001 for q in joints):
                return "work_seam"
            segment = sum(u > q for q in joints)
            return tones[(j*7+segment*3+j//4) % len(tones)]
        G.grid(B["shell"], o, U, T, long, w, [], key, (0,0,1), cuts, (w-.004,))


def slabs(R, B):
    W, D, H, t = R.W, R.D, R.H, R.t
    # floor (tatami painted into the plane; mats cut by a hatch turn into boards)
    fh = R.hatch("Floor")
    holes = [(fh[0] + W / 2, fh[1] + W / 2, fh[2] + D / 2, fh[3] + D / 2)] if fh else []
    if R.kind == "bath":
        # Subtle staggered slabs in the existing chapter-six bath stone palette.
        tile = 0.8
        for j in range(math.ceil(D / tile)):
            y0, y1 = j * tile, min((j + 1) * tile, D)
            xs = sorted({0.0, W} | {x for i in range(math.ceil(W / 1.2) + 1)
                                   if 0 < (x := i * 1.2 + (j % 2) * .6) < W})
            for i, (x0, x1) in enumerate(zip(xs, xs[1:])):
                rim = .006
                o = V((x0 - W / 2 + rim, y0 - D / 2 + rim, 0))
                G.grid(B["shell"], o, V((1,0,0)), V((0,1,0)), x1-x0-2*rim, y1-y0-2*rim,
                       [(a-x0-rim,b-x0-rim,c-y0-rim,e-y0-rim) for a,b,c,e in holes],
                       "bath_stone", (0,0,1))
        G.grid(B["shell"], V((-W/2,-D/2,-.012)), V((1,0,0)), V((0,1,0)), W,D,
               holes,"stone_d",(0,0,1))
    elif R.bath:
        # bath hall: 0.6 m stone tiles in two close tones (the pool bottoms are this floor; the water shader darkens it)
        tile = 0.6
        G.grid(B["shell"], V((-W / 2, -D / 2, 0)), V((1, 0, 0)), V((0, 1, 0)), W, D, holes,
               lambda u, v: "pool_tile" if (int(u // tile) + int(v // tile)) % 2 == 0 else "pool_tile2", (0, 0, 1),
               [tile * i for i in range(1, int(W / tile) + 1)], [tile * i for i in range(1, int(D / tile) + 1)])
    elif R.kind in ("ice_gallery", "bath_entry", "service_gallery") and not fh:
        c6_work_floor(R, B)
    else:
        mats, _ = Pt.tatami_layout(W, D)
        if fh:
            mats = [m for m in mats if m[1] <= fh[0] or m[0] >= fh[1] or m[3] <= fh[2] or m[2] >= fh[3]]
        key = Pt.tatami_key(mats, None)
        xs, ys = Pt.tatami_cuts(mats)
        G.grid(B["shell"], V((-W / 2, -D / 2, 0)), V((1, 0, 0)), V((0, 1, 0)), W, D, holes,
               lambda u, v: key(u - W / 2, v - D / 2), (0, 0, 1), {x + W / 2 for x in xs}, {y + D / 2 for y in ys})
    if fh:
        G.reveal(B["shell"], V((-W / 2, -D / 2, 0)), V((1, 0, 0)), V((0, 1, 0)), V((0, 0, -1)), holes[0], t, "wood")
    # ceiling (coffers)
    ch = R.hatch("Ceiling")
    choles = [(ch[0] + W / 2, ch[1] + W / 2, ch[2] + D / 2, ch[3] + D / 2)] if ch else []
    if R.flat("Ceiling"):
        # review 2026-12-08 c (45-degree half-turn check): a band face can become the floor, so no relief, but the old
        # single-colour plane read as a sheet the moment the room turned; paint the coffer grid in (flush, like the tatami)
        G.grid(B["shell"], V((-W / 2, -D / 2, H)), V((1, 0, 0)), V((0, 1, 0)), W, D, choles, Pt.coffer_key(), (0, 0, -1),
               Pt.coffer_cuts(W), Pt.coffer_cuts(D))
    else:
        G.grid(B["shell"], V((-W / 2, -D / 2, H)), V((1, 0, 0)), V((0, 1, 0)), W, D, choles, Pt.coffer_key(), (0, 0, -1),
               Pt.coffer_cuts(W), Pt.coffer_cuts(D))
    if ch:
        G.reveal(B["shell"], V((-W / 2, -D / 2, H)), V((1, 0, 0)), V((0, 1, 0)), V((0, 0, 1)), choles[0], t, "wood")
    if not R.flat("Ceiling"):
        n = max(1, round(W / 1.8))
        for i in range(1, n):
            x = -W / 2 + i * W / n
            cuts = [(ch[2] + D / 2 - 0.05, ch[3] + D / 2 + 0.05)] if ch and ch[0] - 0.1 < x < ch[1] + 0.1 else []
            for (a, b) in runs(D, cuts):
                G.box(B["relief"], (x, -D / 2 + (a + b) / 2, H - 0.07), (0.15, b - a, 0.14), "wood", skip=("+z",))
    # outside: roof (flat; the exterior draws real roofs) and underside
    outer_holes = lambda h: [(h[0] + W / 2 + t, h[1] + W / 2 + t, h[2] + D / 2 + t, h[3] + D / 2 + t)] if h else []
    G.grid(B["shell"], V((-W / 2 - t, -D / 2 - t, H + t)), V((1, 0, 0)), V((0, 1, 0)), W + 2 * t, D + 2 * t,
           outer_holes(ch), "plaster_out" if R.rot else "roof_edge", (0, 0, 1))
    G.grid(B["shell"], V((-W / 2 - t, -D / 2 - t, -t)), V((1, 0, 0)), V((0, 1, 0)), W + 2 * t, D + 2 * t,
           outer_holes(fh), "plaster_out" if R.rot else "plinth", (0, 0, -1))


def window_dress(R, B, side):
    """Wood frame and sill inside every window, plus a slid-open shoji panel beside it."""
    o, U, Vv, N, ulen, ush, _, _ = wall_frame(R, side, True)
    for (a, b, v0, v1, kind, wdw) in R.wall_holes(side):
        if kind != "window":
            continue
        a, b = a + ush, b + ush
        for (cu, cv, su, sv) in (((a + b) / 2, v1 - 0.05, b - a + 0.1, 0.1), ((a + b) / 2, v0 + 0.05, b - a + 0.1, 0.1),
                                 (a + 0.05, (v0 + v1) / 2, 0.1, v1 - v0), (b - 0.05, (v0 + v1) / 2, 0.1, v1 - v0)):
            G.box(B["relief"], o + U * cu + Vv * cv + N * 0.035, _size(U, Vv, N, su, sv, 0.07), "wood", skip=_back(N))
        G.box(B["relief"], o + U * ((a + b) / 2) + Vv * (v0 - 0.02) + N * 0.11, _size(U, Vv, N, b - a + 0.2, 0.04, 0.22), "wood_l")
        # shoji slid aside: on the longer free stretch of wall next to the window, below the nageshi
        left, right = a - 0.15, ulen - b - 0.15
        pw = min(1.7, max(left, right) - 0.2)
        if pw > 0.6 and R.window_shoji:
            u0 = a - 0.15 - pw if left >= right else b + 0.15
            Pt.shoji(B["relief"], o + U * u0 + Vv * v0 + N * 0.045, U, Vv, pw, min(NAGESHI[0] - 0.05, v1) - v0, N,
                     proud=0.03)


BATH_WAINSCOT = 0.82


def bath_wainscot(R, B, side):
    """Bath hall: a stone wainscot up to just above the full water (0.8 m) on every wall, 5 cm proud (over the post
    feet), cut round door openings; plaster never stands in the water."""
    o, U, Vv, N, ulen, ush, _, _ = wall_frame(R, side, True)
    cuts = [(a + ush, b + ush) for (a, b, v0, v1, _, _) in R.wall_holes(side) if v0 < BATH_WAINSCOT]
    for (a, b) in runs(ulen, cuts):
        G.box(B["relief"], o + U * ((a + b) / 2) + Vv * (BATH_WAINSCOT / 2) + N * 0.025,
              _size(U, Vv, N, b - a, BATH_WAINSCOT, 0.05), "bath_stone", skip=_back(N))
        G.box(B["relief"], o + U * ((a + b) / 2) + Vv * (BATH_WAINSCOT + 0.02) + N * 0.035,
              _size(U, Vv, N, b - a, 0.04, 0.07), "coping", skip=_back(N))


def bath_block(B, f):
    """A Block in a bath hall, exactly at its collision box: a stone body, a 0.22 m stone coping round the top and
    hinoki boards inside it (the pool rims read apart from the water and the decks); a "Screen*" is a slatted hinoki
    screen (its slats 1 cm proud of the box, no collider)."""
    cx, cy, cz = vec(f, "center")
    sx, sy, sz = vec(f, "size")
    top, bot = cy + sy / 2, cy - sy / 2
    if f["id"].startswith("Screen"):
        G.box(B["relief"], (cx, cz, cy), (sx, sz, sy), "wood")
        thin_x = sx < sz
        span = sz if thin_x else sx
        n = max(2, int(span / 0.16))
        for i in range(n):
            o = -span / 2 + (i + 0.5) * span / n
            px, py = (cx, cz + o) if thin_x else (cx + o, cz)
            G.box(B["relief"], (px, py, cy), (sx + 0.02, 0.06, sy - 0.12) if thin_x else (0.06, sz + 0.02, sy - 0.12), "hinoki")
        return
    cap = 0.06
    G.box(B["relief"], (cx, cz, cy - cap / 2), (sx, sz, sy - cap), "bath_stone",
          skip=("+z", "-z") if bot < 0.01 else ("+z",))
    rim = min(0.22, sx / 4, sz / 4)
    zc = top - cap / 2
    for (px, py, ssx, ssy) in ((cx, cz - sz / 2 + rim / 2, sx, rim), (cx, cz + sz / 2 - rim / 2, sx, rim),
                               (cx - sx / 2 + rim / 2, cz, rim, sz - 2 * rim), (cx + sx / 2 - rim / 2, cz, rim, sz - 2 * rim)):
        G.box(B["relief"], (px, py, zc), (ssx, ssy, cap), "coping", skip=("-z",))
    iw, idp = sx - 2 * rim, sz - 2 * rim
    along_x = iw >= idp                         # boards run along the deck's long side
    across = idp if along_x else iw
    n = max(1, round(across / 0.15))
    for i in range(n):
        o = -across / 2 + (i + 0.5) * across / n
        key = "hinoki" if i % 2 == 0 else "hinoki_d"
        if along_x:
            G.box(B["relief"], (cx, cz + o, zc), (iw, across / n, cap), key, skip=("-z",))
        else:
            G.box(B["relief"], (cx + o, cz, zc), (across / n, idp, cap), key, skip=("-z",))


def fixtures(R, B, drawn):
    for f in R.fixtures:
        if f.get("type", "Block") != "Block" or f["id"].startswith("Irori"):
            continue
        if R.bath:
            bath_block(B, f)
            drawn.append(f["id"])
            continue
        if not f["id"].startswith("Toko"):
            # any other Block (slots, steps, pockets...): dark wood exactly at its collision box, top edge lighter
            cx, cy, cz = vec(f, "center")
            sx, sy, sz = vec(f, "size")
            G.box(B["relief"], (cx, cz, cy), (sx, sz, sy), "wood_m", skip=("-z",) if cy - sy / 2 < 0.01 else ())
            drawn.append(f["id"])
            continue
        cx, cy, cz = vec(f, "center")
        sx, sy, sz = vec(f, "size")
        # tokonoma dais: Block centre/size are room-local Unity (y up): Blender (cx, cz, cy)
        G.box(B["relief"], (cx, cz, cy), (sx, sz, sy), "wood_l", skip=("-z",))
        G.box(B["relief"], (cx, cz, cy + sy / 2 + 0.005), (sx - 0.08, sz - 0.08, 0.01), "tatami", skip=("-z",))
        # which wall is it against? the nearest one: scroll + vase there
        wall_y = R.D / 2 if cz > 0 else -R.D / 2
        n = V((0, -1 if cz > 0 else 1, 0))
        Pt.scroll(B["relief"], (cx, wall_y, 2.2), (1, 0, 0), n, height=1.4)
        G.cyl(B["relief"], (cx + sx * 0.3, cz, cy + sy / 2 + 0.16), 0.08, 0.3, "navy", segs=8)
        # a pine sprig in the vase (review r1 P2): a bent bark twig with three small needle tufts
        vz = cy + sy / 2 + 0.31
        G.box(B["relief"], (cx + sx * 0.3, cz, vz + 0.2), (0.02, 0.02, 0.4), "bark")
        G.box(B["relief"], (cx + sx * 0.3 + 0.1, cz, vz + 0.36), (0.2, 0.018, 0.018), "bark")
        for (dx, dz, r) in ((0.0, 0.42, 0.11), (0.2, 0.38, 0.09), (-0.06, 0.24, 0.08)):
            G.cone(B["relief"], (cx + sx * 0.3 + dx, cz, vz + dz), r, r * 0.7, "needle", segs=6, bottom=True)
        G.box(B["relief"], (cx - sx / 2 - 0.07, cz - sz / 2 + 0.07, R.H / 2), (0.14, 0.14, R.H), "wood")   # tokobashira
        drawn.append(f["id"])


# ------------------------------------------------------------------------------------------------ dressing + light

DISC_R, DISC_HUB, DISC_BACK = 1.2, 0.6, 1.5   # bearing: red ring 1.2 m, iron hub 0.6 m (inner = 0.5R), wood backing 1.5 m


def axis_disc(B, o, U, Vv, N, ulen, H):
    """The rotation axis' mark on an axis wall, a bearing (user 2026-11-30, review r1 P0-1: never a solid red circle):
    a dark-wood backing board parting it from the plaster, a lacquer-red ring, an iron hub with six brass studs, a
    proud axle cap with a brass boss. Relief stays within 7 cm (a turned room walks over it; no collider)."""
    c = o + U * (ulen / 2) + Vv * (H / 2)
    ax = "X" if abs(N[0]) > 0.5 else "Y"
    G.cyl(B["relief"], c + N * 0.010, DISC_BACK, 0.020, "wood", axis=ax, segs=56)
    G.cyl(B["relief"], c + N * 0.0175, DISC_R, 0.035, "red", axis=ax, segs=56)
    G.cyl(B["relief"], c + N * 0.0225, DISC_HUB, 0.045, "iron", axis=ax, segs=40)
    for k in range(6):
        a = k * math.pi / 3 + math.pi / 6
        p = c + (U * math.cos(a) + Vv * math.sin(a)) * ((DISC_R + DISC_HUB) / 2)
        G.cyl(B["relief"], p + N * 0.0275, 0.06, 0.055, "brass", axis=ax, segs=12)
    for k in range(6):
        a = k * math.pi / 3
        p = c + (U * math.cos(a) + Vv * math.sin(a)) * (DISC_HUB * 0.72)
        G.cyl(B["relief"], p + N * 0.03, 0.035, 0.06, "brass", axis=ax, segs=10)
    G.cyl(B["relief"], c + N * 0.0325, 0.22, 0.065, "iron", axis=ax, segs=32)
    G.cyl(B["relief"], c + N * 0.035, 0.08, 0.07, "brass", axis=ax, segs=16)


def dressing(R, B, rng, drawn):
    """Lamps (and, where the level has an Irori* Block, the hearth, kettle and cushions); returns bake lights.
    Everything here is collision-free, so nothing stands in the walkable space unless the JSON gives it a Block:
    hanging lamps stay above a jumping player's head, a rotatable room only gets flush wall lanterns (a hanging
    lamp would end up at head height after a turn), the hearth is flush with the floor."""
    W, D, H = R.W, R.D, R.H
    lights = []
    # review r1 P1-4: cool moonlight through every window, landing as a cold window-shaped patch on the tatami (the
    # warm / cool contrast comes from outside, the room light itself stays neutral-warm)
    for wdw in R.windows:
        side = wdw["wall"]
        n = {"South": V((0, -1, 0)), "North": V((0, 1, 0)), "East": V((1, 0, 0)), "West": V((-1, 0, 0))}[side]
        off, e, h = wdw.get("offset", 0.0), wdw.get("elevation", 1.0), wdw["height"]
        half = D / 2 if side in ("North", "South") else W / 2
        c = (V((off, 0, 0)) if side in ("North", "South") else V((0, off, 0))) + n * (half + R.t + 0.6) + V((0, 0, e + h + 0.5))
        lights.append(("area", ((c.x, c.y, c.z), (c - n * 3.0 - V((0, 0, e + h + 0.5))).to_tuple(), 60.0 * wdw["width"],
                                wdw["width"], "#B4B0EE")))
    if not R.rot:                                   # C6-L2: the dusk sun through the same windows (sun layer) + shafts
        sun, shafts = window_sun(R)
        lights += sun
        SHAFTS.extend(shafts)
    if R.rot:
        cool = ("area", ((-W * 0.25, -D * 0.3, H - 0.6), (W * 0.1, D * 0.2, 0.0), 90.0, 3.0, "#9C9AD8"))   # review r1 P1-5: halved
        lights.append(cool)
        lights.append(("area", ((0.0, 0.0, H / 2), (0.0, 0.0, 0.0), 220.0, W * 0.5, "#FFF0DC")))
        # shoji bands on the axis walls (never band faces): sealed, faintly lit from behind; disc; flush lanterns
        for side in ("East", "West", "North", "South"):
            if R.flat(side):
                continue
            o, U, Vv, N, ulen, ush, _, _ = wall_frame(R, side, True)
            axis_disc(B, o, U, Vv, N, ulen, H)
            holes = [(a + ush, b + ush) for (a, b, v0, v1, _, _) in R.wall_holes(side) if v0 < 2.3]
            gap = DISC_BACK + 0.2 if H / 2 - DISC_BACK < 2.4 else 0.9
            for (a, b) in runs(ulen, [(a - 0.2, b + 0.2) for (a, b) in holes] + [(ulen / 2 - gap, ulen / 2 + gap)]):
                if b - a > 0.8:
                    Pt.shoji(B["relief"], o + U * (a + 0.1) + Vv * 0.12 + N * 0.04, U, Vv, b - a - 0.2, 2.1, N, proud=0.03)
            for u in (1.3, ulen - 1.3):                  # flush lanterns high near the corners (paper, 3 cm proud)
                c = o + U * u + Vv * (H - 1.1)
                G.box(B["relief"], c + N * 0.015, _size(U, Vv, N, 0.5, 0.7, 0.03), "wood", skip=_back(N))
                G.box(B["relief"], c + N * 0.032, _size(U, Vv, N, 0.4, 0.6, 0.006), "shoji_out", skip=_back(N))
                lights.append(("point", (f"Lantern{side}{u:.0f}", c + N * 0.3, 110.0, "#FFDDB0", 0.25)))   # r3: 160 W washed the flat walls
    elif R.kind == "bath":
        # Neutral diffuse only in the bake; live time-of-day treatment supplies the colour.
        # C6-L1: the neutral fills halved, so the pool lanterns and the clerestory patch lead
        lights.append(("area", ((1.9, -1.9, H - 0.24), (-1.6, -2.4, 0.0), 100.0, min(W,D)*.54, "#FFFFFF")))
        lights.append(("area", ((3.85, 3.45, H - 0.45), (3.4,4.15,.45), 45.0, 2.4, "#FFFFFF")))
        # The sealed decorative clerestory: one directional patch from its frosted pane.
        for prop in R.dressing.get("props", []):
            if prop["id"] == "NorthClerestory":
                v = prop["position"]
                y = v["y"] + .32
                lights.append(("sunarea", ((v["x"], v["z"]-.13,y), (v["x"]-1.2, .45, .24),
                                           430.0, 1.2, "#B9D8F2")))   # C6-L2: a sun patch (sun layer)
        lights += wall_lanterns(R, B, 3)            # C6-L2: the bath had no lamp of its own (dark at night)
    elif R.kind in C6_KEYS:
        # C6-L1: one dominant light per room. The clerestory (cool self-lit glass) throws a crisp window-shaped patch of
        # moonlight onto the floor and a dimmer one onto the opposite wall; the room itself only gets a dim
        # near-neutral fill, so the ceiling and the upper corners fall off. Nothing here is a runtime light.
        fill = FILL_W["guest" if R.kind == "guest_corridor" else "main"]
        lights.append(("area", ((0, 0, H - .58), (0, 0, 0), fill, min(W, D) * .68, FILL)))
        if R.kind == "reception":
            lights.append(("area", ((-1.0, .80, H-.86), (-1.21, 3.52, 1.45), 20.0, 2.3, FILL)))   # review 2026-12-08 c: was 36
        elif R.kind == "service_gallery":
            lights.append(("area", ((.26, -.32*D, H-.90), (-1.79, -.28*D, 1.12), 18.0, 1.35, FILL)))
        pw, ph = BEAM_SIZE
        sun_spots = []
        for idx, (side, ratio, tx, tz, power, angle) in enumerate(C6_KEYS[R.kind]):
            primary = idx == 0
            o, U, Vv, N, length, _, _, _ = wall_frame(R, side, True)
            c = o + U * (length*(.5+ratio)) + Vv * (H-.86)
            G.box(B["relief"], c + N*.025, _size(U,Vv,N,pw+.16,ph+.14,.05), "wood", skip=_back(N))
            G.box(B["relief"], c + N*.06, _size(U,Vv,N,pw,ph,.022), "moon_glass", skip=_back(N))
            for k in (-1, 1):                                   # two mullions, dark (no paper grid)
                G.box(B["relief"], c + U*(k*pw/6) + N*.072, _size(U,Vv,N,.045,ph,.03), "wood", skip=_back(N))
            G.box(B["relief"], c + N*.074, _size(U,Vv,N,pw,.04,.026), "wood", skip=_back(N))   # transom (review 2026-12-08 c)
            G.box(B["relief"], c - Vv*(ph/2+.08) + N*.042, _size(U,Vv,N,pw+.24,.05,.084), "wood_l", skip=_back(N))
            src = c + N*.36
            # C6-L2: the clerestory beam is the dusk sun (sun layer), lower than L1's moon: the patch lands SUN_STRETCH
            # times farther from the wall (longer); the pane itself is also a soft sky source (sky layer); a shaft joins
            # the pane to the patch
            foot = V((c.x, c.y, 0.0))
            land = foot + (V((W*tx, D*tz, 0.0)) - foot) * SUN_STRETCH
            land = V((max(-W/2 + .5, min(W/2 - .5, land.x)), max(-D/2 + .5, min(D/2 - .5, land.y)), .015))
            lights.append(("beam", (f"C6_SunBeam_{side}", src, land.to_tuple(), U,
                                    power * BEAM_GAIN * (1.0 if primary else BEAM_SECONDARY), BEAM_SIZE, MOON_BEAM)))
            lights.append(("rect", (f"C6_PaneSky_{side}", c + N*.09, (c + N*3.0 - Vv*1.4).to_tuple(), U, PANE_SKY_W, BEAM_SIZE)))
            if primary:
                # the window grid in the beam: the pane's two mullions and its transom, just in front of the source
                # (bake-only occluders; the collimated beam turns them into a crisp grid on the floor patch)
                g = src + N * .1
                for k in (-1, 1):
                    GRID.append((g + U * (k * pw / 6), _size(U, Vv, N, .05, ph + .2, .02)))
                GRID.append((g, _size(U, Vv, N, pw + .2, .045, .02)))
                SHAFTS.append((c + N*.07, land.copy(), U.copy(), pw*.85, ph*.85))
            sun_spots.append(land)
            far = c + N * (D if side in ("North", "South") else W)          # N points into the room: the opposite wall
            wall = V((max(-W/2 + .9, min(W/2 - .9, far.x)), max(-D/2 + .9, min(D/2 - .9, far.y)), 1.15))
            lights.append(("beam", (f"C6_MoonWall_{side}", src, wall.to_tuple(), U,
                                    power * BEAM_GAIN * BEAM_WALL, BEAM_SIZE, MOON_BEAM)))
        # C6-L2: the night's main light - paper wall lanterns away from the sun patches (lamp layer)
        lights += wall_lanterns(R, B, 1 if W * D <= 40 else 2, avoid=sun_spots)
    elif R.bath:
        lights.append(("area", ((0.0, 0.0, H - 0.3), (0.0, 0.0, 0.0), 100.0, min(W, D) * 0.6, FILL)))   # C6-L1: was 200
    else:
        lamp = V((W * 0.18, D * 0.2, min(H - 0.45, 3.3) if H >= 3.6 else H - 0.4))
        Pt.andon(B["relief"], lamp, cord_top=H)
        # C6-L1: a small source (crisp shadows, a readable pool under the andon) and half the ceiling fill
        lights.append(("point", ("Andon", lamp, 300.0, "#FFDDB0", 0.08)))
        lights.append(("area", ((0.0, 0.0, H - 0.3), (0.0, 0.0, 0.0), 120.0, min(W, D) * 0.7, FILL)))
    if R.bath:
        # a paper lantern hanging over every pool: a warm pool of light on the water and the rims (the reflection's
        # brightest thing apart from the doors), cord to the ceiling, above a jumping player's head
        for pool in R.pools:
            px, py, pz = vec(pool, "center")
            lz = H - 0.75                       # 5.25 m in a 6 m hall: clear of a jump from the raised float
            lamp = V((px, pz, lz))
            Pt.andon(B["relief"], lamp, cord_top=H)
            lights.append(("point", (f"Pool{pool['id']}", lamp, 240.0, "#FFDDB0", 0.1)))   # C6-L1: crisper (was r 0.3)
    for f in R.fixtures:
        if f.get("type", "Block") != "Block" or not f["id"].startswith("Irori"):
            continue
        cx, cy, cz = vec(f, "center")
        sx, sy, sz = vec(f, "size")
        hx, hy = cx, cz                                  # Blender (x, y) = Unity (x, z)
        hearth = Pt.irori(B["relief"], (hx, hy), rng)
        # the kettle sits on a trivet in the hearth, inside the Block (its collision)
        top = cy + sy / 2
        G.box(B["relief"], (hx, hy, 0.05), (min(sx, 0.4), min(sz, 0.4), 0.1), "stone_d", skip=("-z",))
        G.cyl(B["relief"], (hx, hy, 0.1 + (top - 0.1) * 0.45), min(sx, sz) * 0.42, (top - 0.1) * 0.9, "navy", segs=12)
        G.box(B["relief"], (hx, hy, top - 0.03), (0.04, min(sz, 0.36), 0.04), "wood")
        for i, (dx, dy) in enumerate(((1.15, 0), (-1.15, 0), (0, 1.15), (0, -1.15))):
            px, py = hx + dx, hy + dy
            if abs(px) > W / 2 - 0.45 or abs(py) > D / 2 - 0.45:
                continue
            Pt.zabuton(B["relief"], (px, py, 0.0), rot=0.08 * (i - 1.5))
        # review r1 P1-6: the embers are dimmer, the light they throw is what shows - a low warm light on the ash and the
        # hearth's wood rim, and a wider one that reaches the tatami and the walls round the hearth
        lights.append(("point", ("Ember", hearth + V((0, 0, 0.18)), 70.0, "#FF8A4A", 0.25)))
        lights.append(("point", ("EmberWide", hearth + V((0, 0, 0.6)), 120.0, "#FF9A5A", 0.4)))
        drawn.append(f["id"])
    # review r1 second phase: a warm pool of light at both ends of every long ice slot (a downlight just under the
    # ceiling), so where a slide starts and stops reads at a glance; the transparent ice sheet shows it through
    if not R.rot:
        for ice in R.room.get("iceFloors", []):
            if ice.get("face", "Floor") != "Floor":
                continue
            cx, _, cz = vec(ice, "center")
            sx, _, sz = vec(ice, "size")
            if max(sx, sz) < 2.5 * min(sx, sz):
                continue
            along = V((1, 0, 0)) if sx >= sz else V((0, 1, 0))
            half = max(sx, sz) / 2 - 0.9          # inset: a pool on the floor, not a hot spot on the end wall
            for k, sgn in enumerate((-1, 1)):
                p = V((cx, cz, H - 0.3)) + along * (sgn * half)
                # C6-L1: two stacked spots - a crisp-edged dim cone + a soft bright core (lamp layer)
                for tag, (ang, blend, w) in (("Edge", LAMP_POOL_EDGE), ("Core", LAMP_POOL_CORE)):
                    lights.append(("pool", (f"IcePool{tag}{k}_{ice.get('id', '')}", p.to_tuple(), (p.x, p.y, 0.0), w,
                                            ang, LAMP_POOL, blend)))
    return lights


def door_fillers(R):
    """Bake-only paper panes in every door opening (the membranes are gameplay renderers; without these the sky would
    pour in through the open holes)."""
    b = G.Buf("Fillers")
    for side in ("North", "South", "East", "West"):
        o, U, Vv, N, ulen, ush, _, _ = wall_frame(R, side, True)
        for (a, bb, v0, v1, kind, _) in R.wall_holes(side):
            if kind == "door":
                b.quad(o + U * (a + ush) + Vv * v0 - N * (R.t / 2), U * (bb - a), Vv * (v1 - v0), "plaster", N)
    for side, z in (("Floor", -R.t / 2), ("Ceiling", R.H + R.t / 2)):
        h = R.hatch(side)
        if h:
            b.quad((h[0], h[2], z), (h[1] - h[0], 0, 0), (0, h[3] - h[2], 0), "plaster", (0, 0, 1 if side == "Floor" else -1))
    return b.build() if not b.empty() else None


def bake_layers(objs, occluders, res, samples, made, world, path):
    """C6-L2: bake each light layer on its own (OIDN-denoised), reduce it to luminance and pack sun / sky / lamp into the
    R / G / B of one half-float EXR at `path`. The sky layer also carries the world (the sky through the door gaps)."""
    import tempfile
    import numpy as np
    bg = world.node_tree.nodes["Background"].inputs["Strength"]
    world_strength = bg.default_value
    tmp = tempfile.mkdtemp(prefix="inn_layers_")
    packed = np.zeros((res * res, 4), dtype=np.float32)
    packed[:, 3] = 1.0
    for ch, name in enumerate(LAYERS):
        for ob in objs + list(occluders):
            ob.hide_render = False
        for ob, layer in made:
            ob.hide_render = layer != name
        bg.default_value = world_strength if name == "sky" else 0.0
        if not any(layer == name for _, layer in made) and bg.default_value == 0.0:
            print(f"LAYER {name}: no lights")
            continue
        img = G.bake(objs, occluders, res, samples)
        lp = os.path.join(tmp, f"{name}.exr")
        G.save_exr(img, lp)                      # OIDN; hides every object afterwards (restored above next round)
        den = bpy.data.images.load(lp)
        px = np.empty(res * res * 4, dtype=np.float32)
        den.pixels.foreach_get(px)
        px = px.reshape(-1, 4)
        packed[:, ch] = np.maximum(px[:, 0] * .2126 + px[:, 1] * .7152 + px[:, 2] * .0722, 0.0)
        print(f"LAYER {name}: mean {packed[:, ch].mean():.4f} p99 {np.percentile(packed[:, ch], 99):.3f}")
    for ob in objs + list(occluders):
        ob.hide_render = False
    out = bpy.data.images.new("LightLayers", res, res, alpha=False, float_buffer=True)
    out.pixels.foreach_set(packed.ravel())
    G.save_exr(out, path, denoise=False)
    return out


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    level_json, room_id = os.path.abspath(argv[0]), argv[1]
    opt = lambda k, d: type(d)(argv[argv.index(k) + 1]) if k in argv else d
    density, samples = opt("--density", 20.0), opt("--samples", 256)
    t0 = time.time()
    level = json.load(open(level_json))
    room = ihash.level_inputs(level, room_id)
    if room.get("type", "Room").lower() == "exterior":
        raise SystemExit("exterior rooms are compiled by compile_inn_exterior.py")
    out = os.path.abspath(opt("--out", os.path.join(ROOT, "Assets/_Project/Art/CompiledSnowInn", level["levelId"], room_id)))
    os.makedirs(out, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    with open(os.path.join(HERE, ihash.DRESSING_FILE), encoding="utf-8-sig") as f:
        options = json.load(f).get("levels", {}).get(level["levelId"], {}).get(room_id, {})
    R = Room(room, options)
    rng = G.rng(sum(map(ord, room_id)))
    B = {"shell": G.Buf("shell"), "relief": G.Buf("relief")}
    lights = []
    drawn, dressing_audit = [], {}
    if R.yard:
        for side in ("North", "South", "East", "West"):
            lights += yard_wall(R, B, side)
            wall_outer(R, B, side)
        yard_floor(R, B, rng)
        fixtures(R, B, drawn)
        lights += yard_lantern(R, B, rng)
        # moonlight from straight above the open yard + a soft cool fill
        lights.append(("area", ((0.0, 0.0, R.H + 4.0), (0.0, 0.0, 0.0), 170.0, min(R.W, R.D) * 0.8, "#A9A4EC")))
    else:
        for side in ("North", "South", "East", "West"):
            wall_inner(R, B, side)
            wall_outer(R, B, side)
            window_dress(R, B, side)
            if R.bath:
                bath_wainscot(R, B, side)
        slabs(R, B)
        fixtures(R, B, drawn)
        lights = dressing(R, B, rng, drawn)
        dressing_audit = Pt.room_dressing_assets(B["relief"], R.dressing.get("props", []))
    if R.pos[1] > 0.05 and not R.rot:            # raised floor: stone plinth down to the ground (world y = 0)
        W, D, t = R.W, R.D, R.t
        G.box(B["relief"], (0, 0, (-R.pos[1] - t) / 2), (W + 2 * t + 0.3, D + 2 * t + 0.3, R.pos[1] - t), "plinth",
              skip=("+z", "-z"))
        G.box(B["relief"], (0, 0, -R.pos[1] + 0.06), (W + 2 * t + 0.5, D + 2 * t + 0.5, 0.12), "stone_d", skip=("-z",))
    objs = [B[k].build() for k in ("shell", "relief") if not B[k].empty()]
    fill = door_fillers(R)
    grid = None
    if GRID:                                     # review 2026-12-08 c: bake-only window-grid bars
        gb = G.Buf("Grid")
        for c, size in GRID:
            G.box(gb, c, size, "wood")
        grid = gb.build()

    res, got = G.pack(objs, density)
    neutral_interior = R.kind == "guest_corridor" or R.kind in C6_MAIN_GALLERIES
    world = G.dusk_world(0.0 if R.rot else (DUSK_WORLD_C6 if neutral_interior else 0.35 if R.yard else 0.9))
    made = []                                    # (light object, layer)
    if not R.rot and not neutral_interior:
        made.append((G.sun(V((0, -math.cos(math.radians(9)), -math.sin(math.radians(9)))), 0.5 if R.yard else 1.4,
                           "#C9B8F2"), "sun"))
    for kind, args in lights:
        layer = layer_of(kind, args)
        if kind == "point":
            ob = G.point(*args)
        elif kind in ("spot", "pool"):
            if kind == "spot":
                name, loc, target, energy, angle, colour = args
                blend, soft = .42, .19
            else:
                name, loc, target, energy, angle, colour, blend = args
                soft = .03
            lamp = bpy.data.lights.new(name, "SPOT")
            lamp.energy, lamp.color = energy, G.hexlin(colour)
            lamp.spot_size, lamp.spot_blend, lamp.shadow_soft_size = math.radians(angle), blend, soft
            ob = bpy.data.objects.new(name, lamp)
            bpy.context.scene.collection.objects.link(ob)
            ob.location = loc
            ob.rotation_euler = (V(target) - V(loc)).to_track_quat("-Z", "Y").to_euler()
        elif kind in ("beam", "rect"):
            if kind == "beam":
                name, loc, target, along, energy, (sx, sy), colour = args
            else:
                name, loc, target, along, energy, (sx, sy) = args
                colour = "#FFFFFF"
            lamp = bpy.data.lights.new(name, "AREA")
            lamp.shape, lamp.size, lamp.size_y = "RECTANGLE", sx, sy
            if kind == "beam":
                lamp.spread = math.radians(BEAM_SPREAD)
            lamp.energy, lamp.color = energy, G.hexlin(colour)
            ob = bpy.data.objects.new(name, lamp)
            bpy.context.scene.collection.objects.link(ob)
            ob.location = loc
            ob.rotation_euler = (V(target) - V(loc)).to_track_quat("-Z", "X").to_euler()
            # local X (the rectangle's long side) along the wall: roll the light about its axis until it lines up
            fwd = (V(target) - V(loc)).normalized()
            x_now = ob.rotation_euler.to_matrix() @ V((1, 0, 0))
            want = (V(along) - fwd * V(along).dot(fwd)).normalized()
            ang = math.atan2(fwd.dot(x_now.cross(want)), x_now.dot(want))
            ob.rotation_euler = (Matrix.Rotation(ang, 3, fwd) @ ob.rotation_euler.to_matrix()).to_euler()
        else:                                    # "area" / "sunarea"
            ob = G.area("Fill", *args)
        made.append((ob, layer))
    tb = time.time()
    img = bake_layers(objs, [o for o in (fill, grid) if o], res, samples, made, world, os.path.join(out, "Light.exr"))
    bake_s = time.time() - tb
    for o in (fill, grid):
        if o:
            bpy.data.objects.remove(o)
    shafts = shaft_mesh(SHAFTS)
    shell = G.join(objs, "Shell")
    tris = sum(len(p.vertices) - 2 for p in shell.data.polygons)
    markers = G.axis_markers()
    G.export_fbx(os.path.join(out, "Room.fbx"), [shell] + markers + ([shafts] if shafts else []))
    manifest = dict(levelId=level["levelId"], roomId=room_id, hash=ihash.input_hash(level_json, room_id),
                    styleVersion=ihash.STYLE_VERSION, lightmap=res, texelsPerMetre=round(got, 1), triangles=tris,
                    rotatable=R.rot, lightLayers=LAYER_VERSION, shafts=len(SHAFTS), furniture=drawn, dressingKind=R.kind, dressingAssets=dressing_audit, samples=samples, bakeSeconds=round(bake_s, 1),
                    totalSeconds=round(time.time() - t0, 1))
    with open(os.path.join(out, "manifest.json"), "w") as f:
        json.dump(manifest, f, indent=2)
    print(f"COMPILED {room_id}: {tris} tris, atlas {res} ({got:.1f} texels/m), bake {bake_s:.0f}s")


if __name__ == "__main__":
    main()
