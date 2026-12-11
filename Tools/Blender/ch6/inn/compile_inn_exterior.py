"""SnowInn_v1 exterior compiler (chapter 6): level JSON -> the compiled, Cycles-baked outdoor world for Unity.

  Blender -b --factory-startup -P Tools/Blender/ch6/inn/compile_inn_exterior.py -- <level.json>
          [--density 12] [--samples 128] [--out <dir>]

Output: Assets/_Project/Art/CompiledSnowInn/<levelId>/Exterior/{Exterior.fbx, Light.exr, manifest.json}, level
space. Draws the exterior room's snow ground and its Block fixtures (Yard_Wall_* plaster walls with snow caps,
Yard_Fence_* bamboo fences, Lantern_* stone lanterns, Pine_* pines, Rock_* rocks: manifest "furniture", whose plain
Greybox renderers Unity hides; colliders stay), a snow cap on every standing door, the inn around the rooms that
stand on the ground (wings, upper storey, hip roof), an open-air bath with its steam points (manifest "steam"),
pines, mounds and mountains. Never a collider. ArtBible/Chapter6_SnowInn_Direction.md §3-§4.
"""
import json
import math
import os
import sys
import time

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import igeom as G  # noqa: E402
import ihash  # noqa: E402
import iparts as Pt  # noqa: E402

V = Vector
ROOT = os.path.abspath(os.path.join(HERE, "../../../.."))
MOON = V((0, -math.cos(math.radians(9)), -math.sin(math.radians(9))))   # = SnowInnLevelStyle.MoonDirection (Blender)


def vec(d, k, default=(0.0, 0.0, 0.0)):
    v = d.get(k)
    return (v["x"], v["y"], v["z"]) if v else default


def b(u):
    """Unity (x, y, z) -> Blender (x, z, y)."""
    return V((u[0], u[2], u[1]))


class Rect:
    def __init__(self, x0, x1, y0, y1):
        self.x0, self.x1, self.y0, self.y1 = x0, x1, y0, y1

    def inside(self, x, y, m=0.0):
        return self.x0 - m <= x <= self.x1 + m and self.y0 - m <= y <= self.y1 + m


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    level_json = os.path.abspath(argv[0])
    opt = lambda k, d: type(d)(argv[argv.index(k) + 1]) if k in argv else d
    density, samples = opt("--density", 12.0), opt("--samples", 128)
    t0 = time.time()
    level = json.load(open(level_json))
    # Open-air rooms (review v2 2026-12-09, the "black lid"): exterior rooms, rooms without a ceiling (POND) and the
    # footprint courtyards (SIDE / BFRONT / BYARD, compile_inn_room.py courtyard mode) show the sky, so the inn must not
    # roof them. Read from the full level JSON: ihash.level_inputs drops "ceiling" / "footprints" for these rooms and
    # widening it would re-hash (re-bake) every compiled room; flipping one of these flags therefore does not mark the
    # exterior stale by itself - recompile it (compile_level.sh <level> Exterior) when a room opens or closes.
    open_air = [r.get("type", "").lower() == "exterior" or not r.get("ceiling", False) or bool(r.get("footprints"))
                for r in level["rooms"]]
    descent = next((vec(r, "position") for r in level["rooms"] if r.get("roomId") == "Room_DESCENT"), None)
    out = os.path.abspath(opt("--out", os.path.join(ROOT, "Assets/_Project/Art/CompiledSnowInn", level["levelId"], "Exterior")))
    level = dict(ihash.level_inputs(level, "Exterior"), levelId=level["levelId"])
    assert len(level["rooms"]) == len(open_air)          # level_inputs keeps every room, in order (no roomId on rooms)
    for r, is_open in zip(level["rooms"], open_air):
        r["_openAir"] = is_open
    os.makedirs(out, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    rng = G.rng(6)
    yard = next(r for r in level["rooms"] if r.get("type", "").lower() == "exterior")
    yp = vec(yard, "position")
    ys = vec(yard, "size")
    Y = Rect(yp[0] - ys[0] / 2, yp[0] + ys[0] / 2, yp[2] - ys[2] / 2, yp[2] + ys[2] / 2)
    # rooms standing on the ground (their plinth / walls reach y = 0 .. a few metres): the inn is built around them
    grounded, below_grade = [], []
    for r in level["rooms"]:
        if r is yard:
            continue
        p, s, t = vec(r, "position"), vec(r, "size"), r.get("wallThickness", 0.25)
        footprint = Rect(p[0] - s[0] / 2 - t, p[0] + s[0] / 2 + t, p[2] - s[2] / 2 - t, p[2] + s[2] / 2 + t)
        if -0.5 < p[1] < 4.0:
            grounded.append((r, footprint, p[1] + s[1] + t))
        elif r["_openAir"] and p[1] <= -0.5 and p[1] + s[1] > 0:
            # An open stair/basin can start below grade but still intersect the backdrop's zero plane.
            # It needs a cutout, not an inn annex or a hole over an enclosed underground room.
            below_grade.append(footprint)
    if descent is not None:
        # The renderer-only banks and skyline are wider than the 6 m collision room. A room-sized
        # hole leaves two wings of the level-wide zero plane floating halfway up the ravine.
        x, _, z = descent
        below_grade.append(Rect(x - 40.0, x + 40.0, z - 52.0, z + 16.0))
    # the inn wraps the rooms just behind the yard's north edge; other grounded rooms are annexes (own roof)
    attached = [gr for gr in grounded if not gr[0]["_openAir"] and gr[1].x1 > Y.x0 and gr[1].x0 < Y.x1 and Y.y1 - 0.5 <= gr[1].y0 <= Y.y1 + 3.0]
    annexes = [gr for gr in grounded if gr not in attached]
    inn = attached or [(None, Rect(Y.x0 + 3.0, Y.x1 - 3.0, Y.y1 + 1.2, Y.y1 + 9.0), 4.2)]   # decorative inn if none
    blocks = [g for (_, g, _) in grounded] + below_grade + [g for (_, g, _) in inn]

    B = {k: G.Buf(k, w) for k, w in (("near", 1.0), ("build", 0.7), ("mid", 0.25), ("far", 0.05))}
    furniture, steam, lights = [], [], []
    pool = None          # Onsen_* Blocks (the rim): one bath inside their bounding box

    # ---- ground: near rectangle (yard + margin) at full density, rings coarser outward; holes under the rooms
    #      standing on the ground (the snow would cut through their floors and bake black inside their occluders)
    near = Rect(Y.x0 - 6, Y.x1 + 14, Y.y0 - 5, Y.y1 + 12)
    mid = Rect(-70, 70, -60, 80)

    # Every snow ring is coplanar with the playable floor. Subtract room
    # footprints from *all* rings, including rooms that cross a ring boundary.
    # Ranges extending outside a ring are valid in G.grid().
    far = Rect(-320, 320, -320, 320)
    for buf, rect, inner in ((B["near"], near, None), (B["mid"], mid, near), (B["far"], far, mid)):
        footprints = [g for (_, g, _) in grounded] + below_grade
        if inner is not None:
            footprints.append(inner)
        holes = [(g.x0 - rect.x0, g.x1 - rect.x0, g.y0 - rect.y0, g.y1 - rect.y0)
                 for g in footprints
                 if g.x0 < rect.x1 and g.x1 > rect.x0 and g.y0 < rect.y1 and g.y1 > rect.y0]
        G.grid(buf, (rect.x0, rect.y0, 0), V((1, 0, 0)), V((0, 1, 0)),
               rect.x1 - rect.x0, rect.y1 - rect.y0, holes, "snow", (0, 0, 1))
    clear = lambda x0, x1, y0, y1: not any(g.x1 > x0 - 1.5 and g.x0 < x1 + 1.5 and g.y1 > y0 - 1.5 and g.y0 < y1 + 1.5
                                           for g in blocks)

    # ---- the exterior room's Block fixtures
    for f in yard.get("fixtures", []):
        if f.get("type", "Block") != "Block":
            continue
        c = b(V(vec(f, "center")) + V(yp))
        s = b(vec(f, "size"))
        fid = f["id"]
        base = V((c.x, c.y, c.z - s.z / 2))
        if fid.startswith("Yard_Wall"):
            yard_wall(B["near"], c, s, rng)
        elif fid.startswith("Yard_Fence"):
            bamboo_fence(B["near"], c, s)
        elif fid.startswith("Lantern"):
            for k, lp in enumerate(Pt.stone_lantern(B["near"], base, rng)):
                lights.append(("point", (f"L_{fid}_{k}", lp, 50.0, "#FFC27A", 0.05)))
            for k in range(3):        # review r1 P2: snow drifted up round the lantern's foot
                a = rng.uniform(0, 6.283)
                Pt.mound(B["near"], (base.x + 0.42 * math.cos(a), base.y + 0.42 * math.sin(a), 0), rng.uniform(0.3, 0.42),
                         rng, height=0.45)
        elif fid.startswith("Pine"):
            yard_pine(B["near"], base, s, rng)
        elif fid.startswith("Rock"):
            Pt.rock(B["near"], base, (s.x, s.y, s.z), rng)
        elif fid.startswith("Onsen"):
            lo, hi = c - s / 2, c + s / 2
            pool = (min(pool[0], lo.x), max(pool[1], hi.x), min(pool[2], lo.y), max(pool[3], hi.y),
                    max(pool[4], s.z), min(pool[5], min(s.x, s.y))) if pool else (lo.x, hi.x, lo.y, hi.y, s.z, min(s.x, s.y))
            rim_rocks(B["near"], c, s, rng)
        else:
            continue
        furniture.append(fid)

    # ---- standing doors: a little gable roof with snow on the head (never lower than 2.38 m, eaves within 0.35 m of
    #      the door plane so a jumping player does not poke through), stone footings and a sill, drifts at the feet
    for sd in yard.get("standingDoors", []):
        c = b(V(vec(sd, "center")) + V(yp))
        along_x = sd.get("facing", "North") in ("North", "South")
        wx, wy = (2.7, 0.7) if along_x else (0.7, 2.7)
        G.box(B["near"], (c.x, c.y, 2.40), (wx - 0.3, wy - 0.5, 0.06) if along_x else (wx - 0.5, wy - 0.3, 0.06), "wood")
        G.box(B["near"], (c.x, c.y, 2.46), (wx, wy, 0.06), "roof_edge")
        Pt.snow_cap(B["near"], (c.x, c.y, 2.49), wx - 0.06, wy - 0.06, thick=0.14)
        G.box(B["near"], (c.x, c.y, 0.015), (2.5, 0.2, 0.03) if along_x else (0.2, 2.5, 0.03), "wood_m")
        for sgn in (-1, 1):
            off = V((sgn * 1.175, 0, 0)) if along_x else V((0, sgn * 1.175, 0))
            G.blob(B["near"], (c + off).to_tuple(), (0.3, 0.3, 0.04), "stone", rng, subdiv=1)
        for sgn in (-1, 1):
            off = V((sgn * 1.3, 0, 0)) if along_x else V((0, sgn * 1.3, 0))
            Pt.mound(B["near"], c + off, 0.45, rng, height=0.35)

    # ---- stepping stones from the spawn to the door and round it
    sp = b(vec(level["playerSpawn"], "position"))
    doors = [b(V(vec(sd, "center")) + V(yp)) for sd in yard.get("standingDoors", [])]
    path = [sp] + ([doors[0] + V((-1.6, -1.6, 0)), doors[0] + V((-2.0, 1.4, 0)), doors[0] + V((-0.6, 2.2, 0))] if doors else [])
    # review r1 P1-2: fewer, larger stones (0.5-0.6 m) at irregular 0.9-1.3 m spacing, a thin snow crust on each
    for a, c in zip(path, path[1:]):
        L = (c - a).length
        d = rng.uniform(0.3, 0.6)
        side = 1
        while d < L - 0.3:
            p = a.lerp(c, d / L)
            perp = V((-(c - a).y, (c - a).x, 0)).normalized() * (0.12 * side + rng.uniform(-0.05, 0.05))
            q = p + perp
            sx, sy = rng.uniform(0.5, 0.6), rng.uniform(0.42, 0.52)
            G.blob(B["near"], (q.x, q.y, 0.0), (sx / 2, sy / 2, 0.07), "stone_l", rng, subdiv=1)
            if rng.random() < 0.6:          # a thin crust on most, off-centre: the stone still reads round it
                G.blob(B["near"], (q.x + rng.uniform(-0.08, 0.08), q.y + rng.uniform(-0.08, 0.08), 0.05),
                       (sx * 0.16, sy * 0.14, 0.022), "snow", rng, subdiv=1)
            side = -side
            d += rng.uniform(0.9, 1.3)

    # ---- snow mounds hugging the yard walls (inside: low, off the walking lines)
    for i in range(14):
        side = i % 4
        t = rng.uniform(0.1, 0.9)
        x, y = {0: (Y.x0 + 0.6, Y.y0 + t * (Y.y1 - Y.y0)), 1: (Y.x1 - 0.6, Y.y0 + t * (Y.y1 - Y.y0)),
                2: (Y.x0 + t * (Y.x1 - Y.x0), Y.y0 + 0.6), 3: (Y.x0 + t * (Y.x1 - Y.x0), Y.y1 - 0.6)}[side]
        if any((V((x, y, 0)) - d).length < 2.2 for d in doors) or (V((x, y, 0)) - sp).length < 1.5:
            continue
        Pt.mound(B["near"], (x, y, 0), rng.uniform(0.5, 1.0), rng, height=0.3)

    # ---- the inn: wings beside every grounded room, an upper storey over them, one hip roof
    build_inn(B, inn, lights, rng)
    for (r, g, top) in annexes:      # rooms away from the yard: a hip roof of their own (never over an open-air one)
        if r["_openAir"]:
            continue
        Pt.hip_roof(B["build"], ((g.x0 + g.x1) / 2, (g.y0 + g.y1) / 2, top), g.x1 - g.x0, g.y1 - g.y0,
                    min(2.4, 0.3 * min(g.x1 - g.x0, g.y1 - g.y0)), overhang=0.8, eave=0.28, lip=0.3)

    # ---- the open-air bath: inside the yard when the level has an Onsen_* rim, else east of the yard (behind the fence)
    if pool:
        bath_in_yard(B, pool, rng, steam, lights)
        if clear(Y.x1 + 2.0, Y.x1 + 7.0, (Y.y0 + Y.y1) / 2 - 4, (Y.y0 + Y.y1) / 2 + 4):
            bathhouse(B, (Y.x1 + 4.5, (Y.y0 + Y.y1) / 2))
    elif clear(Y.x1 + 1.5, Y.x1 + 23.0, (Y.y0 + Y.y1) / 2 - 6.5, (Y.y0 + Y.y1) / 2 + 6.5):
        onsen(B, (Y.x1 + 6.5, (Y.y0 + Y.y1) / 2), rng, steam, lights)

    # ---- tea house west of the yard, glowing toward it
    if clear(Y.x0 - 10.0, Y.x0 - 4.0, (Y.y0 + Y.y1) / 2 - 3.5, (Y.y0 + Y.y1) / 2 + 1.5):
        tea_house(B["build"], (Y.x0 - 7.0, (Y.y0 + Y.y1) / 2 - 1.0), lights)

    # ---- outside the yard: mounds, pines, a lane of lanterns to the south
    for i in range(40):
        x, y = rng.uniform(mid.x0 + 5, mid.x1 - 5), rng.uniform(mid.y0 + 5, mid.y1 - 5)
        if near.inside(x, y, 2) or any(g.inside(x, y, 3) for g in blocks):
            continue
        Pt.mound(B["mid"], (x, y, 0), rng.uniform(0.8, 2.2), rng, height=0.4)
    for i, x in enumerate(range(int(Y.x0) - 2, int(Y.x1) + 4, 5)):
        if not clear(x, x + 0.6, Y.y0 - 3.5, Y.y0 - 2.9):
            continue
        for k, lp in enumerate(Pt.stone_lantern(B["near"], (x + 0.3, Y.y0 - 3.2, 0), rng, lit=i % 2 == 0)):
            lights.append(("point", (f"Lane{i}_{k}", lp, 40.0, "#FFC27A", 0.05)))
    placed = 0
    while placed < 70:
        a = rng.uniform(0, math.tau)
        r = rng.uniform(26, 75)
        x, y = r * math.cos(a), 8 + r * math.sin(a) * 0.9
        if near.inside(x, y, 4) or any(g.inside(x, y, 6) for g in blocks):
            continue
        Pt.pine(B["mid"] if r < 45 else B["far"], (x, y, 0), rng.uniform(6, 13), rng)
        placed += 1
    for i in range(9):                                      # yard-side pines just outside the walls
        a = rng.uniform(0, math.tau)
        x, y = rng.uniform(Y.x0 - 10, Y.x1 + 3), rng.uniform(Y.y0 - 9, Y.y0 - 4)
        if not clear(x - 1.5, x + 1.5, y - 1.5, y + 1.5):
            continue
        Pt.pine(B["near"], (x, y, 0), rng.uniform(4, 7), rng)

    # ---- mountains all round (navy, snow caps), farther than the fog start
    for i in range(22):
        a = i / 22 * math.tau + rng.uniform(-0.08, 0.08)
        r = rng.uniform(190, 280)
        h = rng.uniform(30, 70)
        x, y = r * math.cos(a), r * math.sin(a)
        rad = h * rng.uniform(1.3, 1.8)
        G.cone(B["far"], (x, y, -2), rad, h, "mountain", segs=6, rot=rng.uniform(0, 1))
        G.cone(B["far"], (x, y, -2 + h * 0.62), rad * 0.385, h * 0.385, "snow", segs=6, rot=rng.uniform(0, 1))

    objs = [B[k].build() for k in ("near", "build", "mid", "far") if not B[k].empty()]
    # occluders for the bake only: every room's outer box (their shells are compiled separately)
    occ = G.Buf("Occluders")
    for r in level["rooms"]:
        if r is yard:
            continue
        p, s, t = vec(r, "position"), vec(r, "size"), r.get("wallThickness", 0.25)
        G.box(occ, b(V(p) + V((0, s[1] / 2, 0))), (s[0] + 2 * t, s[2] + 2 * t, s[1] + 2 * t), "plaster_out")
        if 0.05 < p[1] < 4.0:      # its plinth
            G.box(occ, (p[0], p[2], p[1] / 2), (s[0] + 2 * t + 0.3, s[2] + 2 * t + 0.3, p[1]), "plinth")
    # review r1 P1-3: the standing doors' Unity frames (jambs + lintel, real-time lacquer / navy) shade the snow too
    for sd in yard.get("standingDoors", []):
        c = b(V(vec(sd, "center")) + V(yp))
        along_x = sd.get("facing", "North") in ("North", "South")
        for sgn in (-1, 1):
            off = V((sgn * 1.2, 0, 0)) if along_x else V((0, sgn * 1.2, 0))
            G.box(occ, (c + off + V((0, 0, 1.15))).to_tuple(), (0.2, 0.3, 2.3) if along_x else (0.3, 0.2, 2.3), "wood")
        G.box(occ, (c.x, c.y, 2.3), (2.6, 0.3, 0.2) if along_x else (0.3, 2.6, 0.2), "wood")
    occluders = [occ.build()]
    # the lit windows of grounded rooms spill warm light onto the snow
    for (r, g, top) in grounded:
        for wdw in r.get("windows", []):
            p = vec(r, "position")
            side = wdw["wall"]
            n = {"South": V((0, -1, 0)), "North": V((0, 1, 0)), "East": V((1, 0, 0)), "West": V((-1, 0, 0))}[side]
            off = wdw.get("offset", 0.0)
            cy = p[1] + wdw.get("elevation", 1.0) + wdw["height"] / 2
            c = V((p[0] + (off if side in ("North", "South") else 0), p[2] + (off if side in ("East", "West") else 0), cy))
            c += n * ((g.y1 - g.y0) / 2 if side in ("North", "South") else (g.x1 - g.x0) / 2)
            lights.append(("area", ("Spill", c + n * 0.3, c + n * 3 - V((0, 0, 1.5)), 260.0, wdw["width"], "#FFC27A")))

    res, got = G.pack(objs, density)
    G.dusk_world(1.0)
    G.sun(MOON, 1.4, "#C9B8F2", angle_deg=1.5)
    for kind, args in lights:
        (G.point if kind == "point" else G.area)(*args)
    tb = time.time()
    img = G.bake(objs, occluders, res, samples, bounces=3)
    bake_s = time.time() - tb
    G.save_exr(img, os.path.join(out, "Light.exr"))
    for o in occluders:
        bpy.data.objects.remove(o)
    ext = G.join(objs, "Exterior")
    tris = sum(len(p.vertices) - 2 for p in ext.data.polygons)
    G.export_fbx(os.path.join(out, "Exterior.fbx"), [ext] + G.axis_markers())
    manifest = dict(levelId=level["levelId"], roomId="Exterior", hash=ihash.input_hash(level_json, "Exterior"),
                    styleVersion=ihash.STYLE_VERSION, lightmap=res, texelsPerMetre=round(got, 1), triangles=tris,
                    furniture=furniture, exteriorRoom=yard["roomId"],
                    steam=[round(v, 3) for s in steam for v in (s[0], s[2], s[1], s[3])],   # flat: Unity x, y, z, radius per vent
                    samples=samples, bakeSeconds=round(bake_s, 1), totalSeconds=round(time.time() - t0, 1))
    with open(os.path.join(out, "manifest.json"), "w") as f:
        json.dump(manifest, f, indent=2)
    print(f"COMPILED Exterior: {tris} tris, atlas {res} ({got:.1f} texels/m), bake {bake_s:.0f}s")


# ------------------------------------------------------------------------------------------------ pieces

def yard_wall(buf, c, s, rng):
    """Plaster garden wall (tsuiji): stone footing, plaster body = the collider box, dark cap, snow with lips."""
    G.box(buf, c, s, "plaster_out", skip=("-z", "+z"))
    G.box(buf, (c.x, c.y, 0.15), (s.x + 0.04, s.y + 0.04, 0.3), "stone_d", skip=("-z", "+z"))
    top = c.z + s.z / 2
    cw = (s.x + 0.5, s.y + 0.5) if s.x < s.y else (s.x + 0.5, s.y + 0.5)
    G.box(buf, (c.x, c.y, top + 0.06), (cw[0], cw[1], 0.12), "roof_edge")
    Pt.snow_cap(buf, (c.x, c.y, top + 0.12), cw[0] - 0.06, cw[1] - 0.06, thick=0.16)
    if s.x >= s.y:
        G.lip(buf, (c.x - cw[0] / 2, c.y + cw[1] / 2, top + 0.2), (c.x - cw[0] / 2, c.y - cw[1] / 2, top + 0.2), 0.09, "snow",
              out=(-1, 0, 0))
        G.lip(buf, (c.x + cw[0] / 2, c.y - cw[1] / 2, top + 0.2), (c.x + cw[0] / 2, c.y + cw[1] / 2, top + 0.2), 0.09, "snow",
              out=(1, 0, 0))
    # posts every 2.7 m along the wall (a touch proud)
    L = max(s.x, s.y)
    n = max(1, round(L / 2.7))
    for i in range(n + 1):
        u = -L / 2 + i * L / n
        u = max(min(u, L / 2 - 0.1), -L / 2 + 0.1)
        if s.x >= s.y:
            G.box(buf, (c.x + u, c.y, c.z), (0.16, s.y + 0.06, s.z), "wood", skip=("-z",))
        else:
            G.box(buf, (c.x, c.y + u, c.z), (s.x + 0.06, 0.16, s.z), "wood", skip=("-z",))


def bamboo_fence(buf, c, s):
    """Bamboo fence (the collider box stays solid): posts, three rails, upright poles with gaps you can see through."""
    along_y = s.y > s.x
    L = s.y if along_y else s.x
    h = s.z
    ax = V((0, 1, 0)) if along_y else V((1, 0, 0))
    base = V((c.x, c.y, 0)) - ax * (L / 2)
    n = max(1, round(L / 1.8))
    for i in range(n + 1):
        p = base + ax * (min(max(i * L / n, 0.08), L - 0.08))
        G.box(buf, (p.x, p.y, h / 2 + 0.05), (0.12, 0.12, h + 0.1), "wood")
        Pt.snow_cap(buf, (p.x, p.y, h + 0.1), 0.16, 0.16, thick=0.08)
    for z in (0.35, h * 0.55, h - 0.12):
        mid = base + ax * (L / 2)
        G.box(buf, (mid.x, mid.y, z), (L if not along_y else 0.08, L if along_y else 0.08, 0.06), "wood_l")
    Pt.snow_cap(buf, ((base + ax * (L / 2)).x, (base + ax * (L / 2)).y, h - 0.09),
                L if not along_y else 0.1, L if along_y else 0.1, thick=0.06)
    k = 0
    u = 0.1
    while u < L - 0.1:
        p = base + ax * u
        G.cyl(buf, (p.x, p.y, (h - 0.15) / 2 + 0.03), 0.035, h - 0.2 + (0.06 if k % 3 == 0 else 0), "bamboo", segs=5)
        u += 0.13
        k += 1


def yard_pine(buf, base, s, rng):
    """A yard pine: the Block is the trunk (collider); needles start above head height."""
    x, y, z = base
    h = s.z
    G.box(buf, (x, y, z + h / 2 + 0.4), (s.x * 0.55, s.y * 0.55, h + 0.8), "bark")
    for i, (r, zb, hh) in enumerate(((1.8, 2.3, 1.9), (1.35, 3.3, 1.6), (0.9, 4.2, 1.4))):
        rot = i * 0.5 + rng.uniform(0, 0.4)
        G.cone(buf, (x, y, zb), r, hh, "needle", segs=6, rot=rot, bottom=True)
        G.cone(buf, (x, y, zb + hh * 0.45), r * 0.62, hh * 0.55, "snow", segs=6, rot=rot, bottom=True)


def build_inn(B, grounded, lights, rng):
    """Wings either side of the grounded rooms, an upper storey and a hip roof over all of them (the rooms draw
    their own ground-floor facade; nothing here overlaps them)."""
    x0 = min(g.x0 for (_, g, _) in grounded) - 11.5
    x1 = max(g.x1 for (_, g, _) in grounded) + 11.5
    y0 = min(g.y0 for (_, g, _) in grounded)
    y1 = max(g.y1 for (_, g, _) in grounded)
    top = max(t for (_, _, t) in grounded)
    holes = sorted((g.x0, g.x1) for (_, g, _) in grounded)
    spans, cur = [], x0
    for (a, c) in holes:
        if a > cur + 0.1:
            spans.append((cur, a))
        cur = max(cur, c)
    if x1 > cur + 0.1:
        spans.append((cur, x1))
    buf = B["build"]
    storey2 = 3.4
    for (a, c) in spans:             # ground floor wings (plinth + plaster + shoji glow on the south face)
        G.box(buf, ((a + c) / 2, (y0 + y1) / 2, top / 2), (c - a, y1 - y0, top), "plaster_out", skip=("-z",))
        facade(buf, a, c, y0, 1.25, top, rng, lights, entrance=(c - a) > 8 and a > 0)
        G.box(buf, ((a + c) / 2, y0 - 0.02, 0.6), (c - a, 0.06, 1.2), "plinth")
    # upper storey over everything
    G.box(buf, ((x0 + x1) / 2, (y0 + y1) / 2, top + storey2 / 2), (x1 - x0, y1 - y0, storey2), "plaster_out", skip=("-z",))
    facade(buf, x0, x1, y0, top + 0.4, top + storey2, rng, lights, upper=True)
    # pent roof between the storeys (snow covered), balcony
    G.box(buf, ((x0 + x1) / 2, y0 - 0.6, top + 0.05), (x1 - x0 + 0.4, 1.2, 0.12), "roof_edge")
    Pt.snow_cap(buf, ((x0 + x1) / 2, y0 - 0.6, top + 0.11), x1 - x0 + 0.3, 1.15, thick=0.18)
    G.box(buf, ((x0 + x1) / 2, y0 - 0.35, top + 1.0), (x1 - x0, 0.08, 0.08), "wood_l")
    for i in range(int((x1 - x0) / 1.2) + 1):
        G.box(buf, (x0 + i * 1.2, y0 - 0.35, top + 0.65), (0.06, 0.06, 0.7), "wood_l")
    # side and back faces of the block (plaster with posts)
    Pt.hip_roof(buf, ((x0 + x1) / 2, (y0 + y1) / 2, top + storey2), x1 - x0, y1 - y0, 3.6, overhang=1.4, eave=0.32,
                lip=0.34)


def facade(buf, a, c, y, z0, z1, rng, lights, upper=False, entrance=False):
    """South facade of one storey: posts, a sill band, shoji panels glowing amber (a few rooms dark)."""
    L = c - a
    bays = max(1, int(L // 3.0))
    for i in range(bays + 1):
        x = a + i * L / bays
        x = min(max(x, a + 0.12), c - 0.12)
        G.box(buf, (x, y - 0.08, (z0 + z1) / 2), (0.22, 0.16, z1 - z0), "wood")
    G.box(buf, ((a + c) / 2, y - 0.07, z0 - 0.05), (L, 0.14, 0.16), "wood")
    G.box(buf, ((a + c) / 2, y - 0.07, z1 - 0.12), (L, 0.14, 0.2), "wood")
    for i in range(bays):
        xa, xc = a + i * L / bays + 0.25, a + (i + 1) * L / bays - 0.25
        lit = rng.random() > 0.22
        if entrance and i == bays // 2:
            # warm doorway with an indigo noren
            G.box(buf, ((xa + xc) / 2, y - 0.03, z0 + 1.2), (xc - xa, 0.04, 2.4), "amber")
            for k in range(3):
                w = (xc - xa) / 3
                G.box(buf, (xa + w * (k + 0.5), y - 0.2, z0 + 2.0), (w - 0.06, 0.03, 0.9), "indigo")
            lights.append(("point", ("Entrance", ((xa + xc) / 2, y - 1.4, z0 + 1.8), 160.0, "#FFC27A", 0.6)))
            continue
        # a shoji window per bay (about half the bay), plaster round it: rhythm, not a wall of light
        w = (xc - xa) * 0.62
        xm = (xa + xc) / 2 + (rng.uniform(-0.25, 0.25) if not upper else 0.0)
        zb = z0 + (0.55 if upper else 0.9)
        zt = min(z1 - 0.45, zb + (1.5 if upper else 1.7))
        G.box(buf, (xm, y - 0.05, (zb + zt) / 2), (w + 0.16, 0.1, zt - zb + 0.16), "wood")
        Pt.shoji(buf, (xm - w / 2, y - 0.11, zb), V((1, 0, 0)), V((0, 0, 1)), w, zt - zb, (0, -1, 0),
                 paper="shoji_out" if lit else "paper", cell_u=0.52, cell_v=0.58, bar=0.04)   # r1 P1-7: no maze


def onsen(B, centre, rng, steam, lights):
    cx, cy = centre
    buf = B["near"]
    rx, ry = 4.2, 5.2
    # water (a touch below the snow) and a dark rim under it
    n = 28
    pts = [V((cx + rx * math.cos(i / n * math.tau), cy + ry * math.sin(i / n * math.tau), -0.12)) for i in range(n)]
    buf.poly(pts, "water", (0, 0, 1))
    for i in range(46):
        a = i / 46 * math.tau
        x, y = cx + (rx + 0.3) * math.cos(a), cy + (ry + 0.3) * math.sin(a)
        s = rng.uniform(0.6, 1.1)
        Pt.rock(buf, (x, y, -0.15), (s * 1.6, s * 1.3, s * 0.55), rng)
    for i in range(5):
        a = rng.uniform(0, math.tau)
        r = rng.uniform(0.3, 0.7)
        steam.append((cx + rx * r * math.cos(a), cy + ry * r * math.sin(a), 0.0, rng.uniform(1.2, 2.0)))
    for k, lp in enumerate(Pt.stone_lantern(buf, (cx - rx - 1.2, cy + ry * 0.6, 0), rng)):
        lights.append(("point", (f"OnsenL{k}", lp, 50.0, "#FFC27A", 0.05)))
    Pt.pine(buf, (cx + rx + 1.6, cy - ry * 0.4, 0), 6.5, rng)
    Pt.pine(buf, (cx + rx + 0.8, cy + ry + 0.6, 0), 5.0, rng)
    # a bathhouse behind it, shoji glowing toward the water
    bx = cx + rx + 5.5
    G.box(B["build"], (bx, cy, 1.7), (6.0, 8.0, 3.4), "plaster_out", skip=("-z",))
    Pt.shoji(B["build"], (bx - 3.02, cy - 3.0, 0.4), V((0, 1, 0)), V((0, 0, 1)), 6.0, 2.4, (-1, 0, 0),
             paper="shoji_out", cell_u=0.52, cell_v=0.58, bar=0.04)
    for k in range(5):
        G.box(B["build"], (bx - 3.08, cy - 4 + k * 2, 1.7), (0.16, 0.2, 3.4), "wood")
    Pt.hip_roof(B["build"], (bx, cy, 3.4), 6.0, 8.0, 2.2, overhang=1.0)


def rim_rocks(buf, c, s, rng):
    """Rocks filling one Onsen_* rim Block (its collision): never outside its box, up to its height."""
    along_x = s.x >= s.y
    L, T = (s.x, s.y) if along_x else (s.y, s.x)
    n = max(1, int(L / 0.55))
    for i in range(n):
        t = -L / 2 + (i + 0.5) * L / n
        k = rng.uniform(0.85, 1.0)
        size = (L / n * 1.05, T * k, s.z * rng.uniform(0.75, 1.0))
        p = (c.x + t, c.y, 0.0) if along_x else (c.x, c.y + t, 0.0)
        Pt.rock(buf, p, size if along_x else (size[1], size[0], size[2]), rng)


def bath_in_yard(B, pool, rng, steam, lights):
    """Water inside the rim (a little below its top), a dark bed, steam vents over the water, a lantern by it."""
    x0, x1, y0, y1, h, rim = pool
    buf = B["near"]
    wx0, wx1, wy0, wy1 = x0 + rim * 0.8, x1 - rim * 0.8, y0 + rim * 0.8, y1 - rim * 0.8
    zw = h * 0.62
    G.box(buf, ((wx0 + wx1) / 2, (wy0 + wy1) / 2, zw / 2), (wx1 - wx0, wy1 - wy0, zw), "water", skip=("-z",))
    for i in range(4):
        u, v = (i + 0.5) / 4, rng.uniform(0.3, 0.7)
        steam.append((wx0 + (wx1 - wx0) * u, wy0 + (wy1 - wy0) * v, zw, rng.uniform(0.7, 1.1)))


def bathhouse(B, centre):
    bx, cy = centre
    G.box(B["build"], (bx, cy, 1.7), (5.0, 8.0, 3.4), "plaster_out", skip=("-z",))
    Pt.shoji(B["build"], (bx - 2.52, cy - 3.0, 0.4), V((0, 1, 0)), V((0, 0, 1)), 6.0, 2.4, (-1, 0, 0),
             paper="shoji_out", cell_u=0.52, cell_v=0.58, bar=0.04)
    for k in range(5):
        G.box(B["build"], (bx - 2.58, cy - 4 + k * 2, 1.7), (0.16, 0.2, 3.4), "wood")
    Pt.hip_roof(B["build"], (bx, cy, 3.4), 5.0, 8.0, 2.0, overhang=1.0)


def tea_house(buf, centre, lights):
    x, y = centre
    G.box(buf, (x, y, 1.6), (6.0, 5.0, 3.2), "plaster_out", skip=("-z",))
    Pt.shoji(buf, (x + 3.02, y - 2.0, 0.5), V((0, 1, 0)), V((0, 0, 1)), 4.0, 2.2, (1, 0, 0),
             paper="shoji_out", cell_u=0.52, cell_v=0.58, bar=0.04)
    for k in range(4):
        G.box(buf, (x + 3.08, y - 2.5 + k * 5 / 3, 1.6), (0.16, 0.2, 3.2), "wood")
    Pt.hip_roof(buf, (x, y, 3.2), 6.0, 5.0, 2.0, overhang=0.9)


if __name__ == "__main__":
    main()
