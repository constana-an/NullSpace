"""Comic exterior (chapter 3, concept G window view): level JSON -> a flat Moebius-like desert round the level.

  Blender -b --factory-startup -P Tools/Blender/comic/compile_comic_exterior.py -- <level.json> [--out <dir>]
        (default Assets/_Project/Art/CompiledComic/<levelId>/Exterior)

Writes Exterior.fbx (object "Exterior", level space; same vertex layout as the rooms: colour = flat albedo, UV1 =
(outline id, mode 2 = lit / shade by the world key light)) + two axis markers, and manifest.json (hash = level JSON +
"Exterior" + style + these scripts). Sand flats just below the lowest floor slab, stepped two-tier mesas in a ring
outside the level's bounds (near: orange with a light cap; far: lavender), one thin spire. Nothing within 18 m of a
room, so nothing ever crosses walkable space; no colliders (Unity side).
"""
import hashlib
import json
import math
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "../../.."))
sys.path.insert(0, HERE)

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

import cgeom as G  # noqa: E402
import cpalette as P  # noqa: E402

V = Vector
STYLE_VERSION = "comic-compiled-1"
EXTERIOR_SCRIPTS = ["comic/cgeom.py", "comic/compile_comic_exterior.py", "comic/cpalette.py"]


def _lf(path):
    with open(path, "rb") as f:
        return f.read().replace(b"\r\n", b"\n")


def ext_hash(level_json):
    s = hashlib.sha256()
    for rel in EXTERIOR_SCRIPTS:
        s.update(os.path.basename(rel).encode() + b"\n" + _lf(os.path.join(HERE, "..", rel)) + b"\n")
    h = hashlib.sha256()
    h.update(_lf(level_json) + b"\nExterior\n" + STYLE_VERSION.encode() + b"\n" + s.hexdigest().encode())
    return h.hexdigest()


def prism(buf, poly, z0, z1, side, top):
    n = len(poly)
    for i in range(n):
        a, b = poly[i], poly[(i + 1) % n]
        buf.poly([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)], side,
                 V((b[1] - a[1], -(b[0] - a[0]), 0)) * (1 if _ccw(poly) else -1), P.WORLD)
    buf.poly([(x, y, z1) for x, y in poly], top, (0, 0, 1), P.WORLD)


def _ccw(poly):
    return sum(poly[i][0] * poly[(i + 1) % len(poly)][1] - poly[(i + 1) % len(poly)][0] * poly[i][1] for i in range(len(poly))) > 0


def blobpoly(cx, cy, rx, ry, n, rnd, jag=0.16):
    pts = []
    for i in range(n):
        a = 2 * math.pi * i / n
        r = 1.0 + rnd.uniform(-jag, jag)
        pts.append((cx + rx * r * math.cos(a), cy + ry * r * math.sin(a)))
    return pts


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    level_json = os.path.abspath(argv[0])
    level = json.load(open(level_json))
    P.apply_theme(level["levelId"])   # per-wing palette (cpalette.THEMES)
    out = os.path.abspath(argv[argv.index("--out") + 1]) if "--out" in argv else os.path.join(
        ROOT, "Assets/_Project/Art/CompiledComic", level["levelId"], "Exterior")
    os.makedirs(out, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    rooms = [r for r in level["rooms"] if str(r.get("type", "")).lower() != "exterior"]
    xs, ys, zs = [], [], []
    for r in rooms:
        p, s = r["position"], r["size"]
        t = float(r.get("wallThickness", 0.25))
        xs += [p["x"] - s["x"] / 2 - t, p["x"] + s["x"] / 2 + t]
        ys += [p["z"] - s["z"] / 2 - t, p["z"] + s["z"] / 2 + t]
        zs += [p["y"] - t]
    cx, cy = (min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2
    r0 = math.hypot(max(xs) - min(xs), max(ys) - min(ys)) / 2 + 18.0
    ground = min(zs) - 0.12
    rnd = random.Random(sum(ord(c) for c in level["levelId"]))
    buf = G.Buf("Exterior")
    # sand: a 64-gon 700 m across, centred on the level
    poly = [(cx + 700 * math.cos(2 * math.pi * i / 64), cy + 700 * math.sin(2 * math.pi * i / 64)) for i in range(64)]
    buf.poly([(x, y, ground) for x, y in poly], "sand", (0, 0, 1), P.WORLD)
    # near ring: stepped orange mesas; far ring: big lavender ones
    count = 0
    for ring, (n, dmin, dmax, hmin, hmax, rmin, rmax) in enumerate(((7, 12, 45, 3.0, 9.0, 3.0, 9.0),
                                                                     (9, 90, 170, 14.0, 34.0, 14.0, 34.0))):
        base = rnd.uniform(0, 2 * math.pi)
        for i in range(n):
            a = base + 2 * math.pi * (i + rnd.uniform(-0.3, 0.3)) / n
            d = r0 + rnd.uniform(dmin, dmax)
            mx, my = cx + d * math.cos(a), cy + d * math.sin(a)
            rx, ry = rnd.uniform(rmin, rmax), rnd.uniform(rmin, rmax) * 0.7
            h = rnd.uniform(hmin, hmax)
            body = blobpoly(mx, my, rx, ry, 9, rnd)
            if ring == 0:
                side = "mesa" if i % 2 == 0 else "mesa_b"
                prism(buf, body, ground - 0.2, ground + h * 0.62, side, "mesa_cap")
                cap = [(mx + (x - mx) * 0.72, my + (y - my) * 0.72) for x, y in body]
                prism(buf, cap, ground + h * 0.62, ground + h, side, "mesa_cap")
            else:
                prism(buf, body, ground - 0.2, ground + h * 0.7, "mesa_far", "mesa_cap")
                cap = [(mx + (x - mx) * 0.66, my + (y - my) * 0.66) for x, y in body]
                prism(buf, cap, ground + h * 0.7, ground + h, "mesa_far", "mesa_cap")
            count += 1
    # one thin spire
    a = rnd.uniform(0, 2 * math.pi)
    sx, sy = cx + (r0 + 30) * math.cos(a), cy + (r0 + 30) * math.sin(a)
    prism(buf, [(sx + 0.8 * math.cos(k * math.pi / 3), sy + 0.8 * math.sin(k * math.pi / 3)) for k in range(6)],
          ground - 0.2, ground + 14.0, "mesa_b", "mesa_cap")
    ob = buf.build()
    objs = [ob]
    for name, c in (("Axis_X", V((1.0, 0.0, 0.5))), ("Axis_Z", V((0.0, 1.0, 0.5)))):
        b = G.Buf(name)
        G.disc(b, c, (0, 0, 1), 0.02, "ink", segments=4, mode=P.UNLIT)
        objs.append(b.build())
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, "Exterior.fbx"), use_selection=True,
                             apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                             mesh_smooth_type="FACE", bake_space_transform=True, use_tspace=False,
                             colors_type="SRGB", path_mode="STRIP", use_custom_props=False)
    manifest = dict(levelId=level["levelId"], hash=ext_hash(level_json), styleVersion=STYLE_VERSION, mesas=count,
                    ground=round(ground, 3), triangles=sum(len(p.vertices) - 2 for p in ob.data.polygons))
    with open(os.path.join(out, "manifest.json"), "w") as f:
        json.dump(manifest, f, indent=1)
    print("COMPILED", json.dumps(manifest))


main()
