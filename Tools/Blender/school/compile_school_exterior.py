"""School exterior compiler (chapter 4, School_v1, P1 minimal): the courtyard, the north wing around the level's
north-wing rooms, the playground, a perimeter wall, trees, distant housing and the sky, so views out of windows and
the open galleries are not a void.

  Blender -b --factory-startup -P Tools/Blender/school/compile_school_exterior.py -- <level.json> [--samples 1024]
        (writes Assets/_Project/Art/CompiledSchool/<levelId>/Exterior/{Exterior.fbx, Light.exr, manifest.json})

Level space (Blender x = Unity x, Blender y = Unity z, Blender z = Unity y). Same vertex layout as the rooms
(sgeom.py). Two kinds of surface:
  baked (mode 0)  the near ground and the north-wing massing: Cycles bake with the level sun, sky and every room as a
                  solid occluder box (so the teaching block's shadow falls across the courtyard)
  unlit (mode 2)  far ground, playground, wall, trees, housing, sky dome: the tint already carries a simple sun term
Nothing is placed inside any room's box (walls included): checked, raises. The north-wing massing is cut around the
real rooms of the north wing (N3G, N301, N302) and the bridge (BR3).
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
import sgeom as G  # noqa: E402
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
    """Outer boxes (lo, hi) of every room, Blender level space."""
    out = []
    for r in level["rooms"]:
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


def ground(near, far, rooms, sun_to):
    """Near ground (baked): x [-40, 70], z [-34, 64] minus room footprints at ground level; courtyard paving between
    the blocks. Far ground (unlit) out to 400 m, the playground south of the school."""
    x0, x1, y0, y1 = -40.0, 70.0, -34.0, 64.0
    holes = []
    for (_, lo, hi) in rooms:
        if lo.z < 1.0:
            holes.append((lo.x - x0, hi.x - x0, lo.y - y0, hi.y - y0))
    cuts_u = [u for h in holes for u in h[:2]] + [x * 5.0 - x0 for x in range(-7, 14)]
    cuts_v = [v for h in holes for v in h[2:]] + [z * 5.0 - y0 for z in range(-6, 13)]

    def key(u, v):
        x, z = u + x0, v + y0
        if -4.6 < x < 30.0 and 7.75 < z < 19.75:
            return "courtyard"
        return "ground"
    # overlapping holes would leave a cell twice cut: grid() drops any cell whose centre is in any hole
    G.grid(near, (x0, y0, GROUND_Y), (1, 0, 0), (0, 1, 0), x1 - x0, y1 - y0, holes, key, (0, 0, 1),
           ucuts=cuts_u, vcuts=cuts_v)
    U = Unlit(far, sun_to)
    R = 400.0
    for (a0, a1, b0, b1) in ((-R, x0, -R, R), (x1, R, -R, R), (x0, x1, -R, y0), (x0, x1, y1, R)):
        U.quad((a0, b0, GROUND_Y - 0.02), (a1 - a0, 0, 0), (0, b1 - b0, 0), "ground", (0, 0, 1))
    # playground south of the school: red track round a green field (rectangle in P1)
    for (a0, a1, b0, b1, k, dz) in ((-14, 52, -32, -12, "track", 0.01), (-8, 46, -28.5, -15.5, "grass", 0.02)):
        U.quad((a0, b0, GROUND_Y + dz), (a1 - a0, 0, 0), (0, b1 - b0, 0), k, (0, 0, 1))
    for i in range(1, 6):
        b = -32 + i * 0.6
        U.quad((-14, b, GROUND_Y + 0.015), (66, 0, 0), (0, 0.06, 0), "lane", (0, 0, 1))


def north_wing(near, rooms):
    """Massing of the north wing round the real north-wing rooms: gallery side facing the courtyard (parapet, coping,
    columns, a recessed classroom wall with dark windows), white strip-tile walls, a flat roof with a parapet."""
    by = {rid: (lo, hi) for (rid, lo, hi) in rooms}
    if "Room_N3G" not in by:
        return 0
    glo, ghi = by["Room_N3G"]
    x0, x1 = glo.x, ghi.x            # 4.25 .. 29.75
    zg0, zg1 = glo.y, ghi.y          # gallery 19.75 .. 23.25
    zb1 = max(by[r][1].y for r in ("Room_N301", "Room_N302") if r in by)  # back of the classrooms
    real_floor = int(round(glo.z + 0.25)) // 4   # storey index of the real rooms (2 = third floor)
    n = 0
    for f in range(5):
        y0 = f * 4.0 - 0.25 if f else GROUND_Y
        y1 = f * 4.0 + 3.75
        if f == real_floor:
            # only the part west of the real classrooms (a stair / toilet core), behind the real gallery
            xs = min(by[r][0].x for r in ("Room_N301", "Room_N302") if r in by)
            G.box(near, ((x0 + xs) / 2 - 0.01, (zg1 + zb1) / 2 + 0.01, (glo.z + ghi.z) / 2), (xs - x0 - 0.04, zb1 - zg1 - 0.04, ghi.z - glo.z),
                  "outer", skip=("-y",))
            n += 1
            continue
        h = y1 - y0
        # classroom block behind the gallery
        G.box(near, ((x0 + x1) / 2, (zg1 + zb1) / 2, (y0 + y1) / 2), (x1 - x0, zb1 - zg1, h), "outer", skip=("-y",))
        # recessed classroom wall (the gallery's back wall) with dark windows and doors
        G.grid(near, (x0, zg1, y0), (1, 0, 0), (0, 0, 1), x1 - x0, h,
               [(u, u + 2.4, 1.3, 2.8) for u in (2.0, 6.0, 10.5, 14.5, 19.0, 23.0)] +
               [(u, u + 1.1, 0.25, 2.45) for u in (4.6, 13.1, 21.6)],
               lambda u, v: "plaster" if v > 1.45 else ("rgb", P.dado(f + 1), P.TEX["DadoPaint"]), (0, -1, 0),
               vcuts=[1.45])
        for u in (2.0, 6.0, 10.5, 14.5, 19.0, 23.0):
            near.quad((x0 + u, zg1 + 0.12, y0 + 1.3), (2.4, 0, 0), (0, 0, 1.5), "glass_dark", (0, -1, 0))
        for u in (4.6, 13.1, 21.6):
            near.quad((x0 + u, zg1 + 0.1, y0 + 0.25), (1.1, 0, 0), (0, 0, 2.2), "notice_frame", (0, -1, 0))
        # gallery floor slab + ceiling (underside of the next slab)
        G.box(near, ((x0 + x1) / 2, (zg0 + zg1) / 2, y0 + 0.125), (x1 - x0, zg1 - zg0, 0.25), "terrazzo", skip=("-z",))
        G.box(near, ((x0 + x1) / 2, (zg0 + zg1) / 2, y1 - 0.15), (x1 - x0, zg1 - zg0, 0.3), "ceiling", skip=("+z",))
        # parapet 1.1 m + coping, and columns every ~8.5 m
        G.box(near, ((x0 + x1) / 2, zg0 + 0.12, y0 + 0.25 + 0.55), (x1 - x0, 0.24, 1.1), "outer")
        G.box(near, ((x0 + x1) / 2, zg0 + 0.12, y0 + 0.25 + 1.13), (x1 - x0, 0.36, 0.06), "coping")
        for k in range(4):
            cx = x0 + 0.2 + k * (x1 - x0 - 0.4) / 3
            G.box(near, (cx, zg0 + 0.2, (y0 + y1) / 2), (0.4, 0.4, h), "outer")
        # slab edge band
        G.box(near, ((x0 + x1) / 2, zg0 + 0.15, y1 - 0.15), (x1 - x0, 0.3, 0.3), "facade_band")
        n += 1
    # roof + parapet
    top = 20.0
    G.box(near, ((x0 + x1) / 2, (zg0 + zb1) / 2, top + 0.1), (x1 - x0, zb1 - zg0, 0.2), "roof")
    for (cx, cy, sx, sy) in (((x0 + x1) / 2, zg0 + 0.1, x1 - x0, 0.2), ((x0 + x1) / 2, zb1 - 0.1, x1 - x0, 0.2),
                             (x0 + 0.1, (zg0 + zb1) / 2, 0.2, zb1 - zg0), (x1 - 0.1, (zg0 + zb1) / 2, 0.2, zb1 - zg0)):
        G.box(near, (cx, cy, top + 0.6), (sx, sy, 0.8), "facade_band")
    return n


def far_things(far, sun_to, level):
    U = Unlit(far, sun_to)
    rng = random.Random(4)
    # perimeter wall (围墙) with a coping
    for (x0, x1, z0, z1) in ((-45, 75, -40, -39.7), (-45, 75, 70, 70.3), (-45, -44.7, -40, 70), (74.7, 75, -40, 70)):
        U.box(((x0 + x1) / 2, (z0 + z1) / 2, GROUND_Y + 1.1), (x1 - x0, z1 - z0, 2.2), "wall_grey")
    # trees: round crowns on trunks, along the playground and the street
    spots = [(x, -36.5) for x in range(-40, 72, 7)] + [(x, -9.5) for x in (-12, -4, 36, 44, 52)] + \
            [(-41.5, z) for z in range(-30, 66, 8)] + [(71.5, z) for z in range(-30, 66, 8)] + [(x, 67) for x in range(-40, 72, 8)]
    for (x, z) in spots:
        h = rng.uniform(3.5, 5.0)
        U.box((x, z, GROUND_Y + h / 2), (0.3, 0.3, h), "trunk")
        r = rng.uniform(1.4, 2.0)
        bm = G.Buf("tmp")
        G.disc(bm, (0, 0, 0), (0, 0, 1), 1, "leaf")
        for k in range(3):
            U.box((x, z, GROUND_Y + h + r * (0.4 + 0.5 * k) - 0.3), (2 * r * (1 - 0.22 * k), 2 * r * (1 - 0.22 * k), r * 0.75), "leaf")
    # housing blocks outside the wall: 6-7 storeys, window rows
    blocks = [(-80, -60, 30, 22), (-20, -75, 40, 20), (45, -78, 36, 24), (105, -20, 24, 40), (110, 40, 26, 36),
              (-90, 20, 22, 44), (0, 105, 50, 22), (70, 110, 40, 22), (-70, 95, 30, 22)]
    for i, (cx, cz, sx, sz) in enumerate(blocks):
        h = 3.0 * rng.choice((6, 7, 8, 11))
        key = "far_block" if i % 2 else "far_block2"
        U.box((cx, cz, GROUND_Y + h / 2), (sx, sz, h), key)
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
    rings, segs = 10, 36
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
    near, far, sky = G.Buf("near"), G.Buf("far"), G.Buf("sky")
    ground(near, far, rooms, sun_to)
    wings = north_wing(near, rooms)
    far_things(far, sun_to, level)
    sky_dome(sky, sun_to)
    check_outside_rooms([near, far], rooms)
    occ = G.Buf("RoomBoxes")
    for (_, lo, hi) in rooms:
        G.box(occ, (lo + hi) / 2, hi - lo, "outer")
    objs = {k: b.build() for k, b in (("near", near), ("far", far), ("sky", sky))}
    res, got, area = C.unwrap([objs["near"]], 4.0)
    print(f"ATLAS {res} density {got:.1f} texels/m area {area:.0f} m2")

    class _R:   # the bake's ground plane sits under the level, below everything
        pos = (0.0, 0.0, 0.0)
    occ_obj = occ.build()
    tb = time.time()
    objs["sky"].hide_render = True    # the dome would block the sun and the sky light
    img = C.bake([objs["near"]], [occ_obj], level, _R, [], res, samples)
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
                    texelsPerMetre=round(got, 1), triangles=tris, northWingFloors=wings, samples=samples,
                    bakeSeconds=round(bake_s, 1), totalSeconds=round(time.time() - t0, 1))
    with open(os.path.join(out, "manifest.json"), "w") as f:
        json.dump(manifest, f, indent=1)
    print("COMPILED", json.dumps(manifest))


if __name__ == "__main__":
    main()
