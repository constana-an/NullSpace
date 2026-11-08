"""What the doors look into. nest: a lattice of open paper cube-cells behind a CONNECTED orange door (reference's best
feature). proxy_room_r: the rotatable cube R behind the H_02 vellum (flat paper, safety band, orange axis discs,
R_02 open to the sky, its own light). Both are fake set dressing for the hero; in the engine these would be an
interior-mapped bake on the membrane (no portal rendering, GDD 11.1)."""
import math
import random

import bpy
from mathutils import Euler, Vector

import layout as L
from common import V, box, link


def build(P, w, c, d0):
    import vista
    rnd = random.Random(11)
    specs = [("win",) * 6, ("win", "win", "open", "win", "win", "win"), ("win", "open", "win", "win", "win", "win"),
             ("win", "win", "win", "win", "open", "win")]
    protos = [vista.cube_room(f"NestCell{i}", sp, False) for i, sp in enumerate(specs)]
    base = w.P(c, 0.0, d0 + 1.0)
    s = 1.25
    for i in range(-7, 3):              # along the wall (u)
        for j in range(0, 9):           # away from the wall (depth)
            for k in range(-3, 7):      # up
                if rnd.random() < 0.5:
                    continue
                u = i * s * 1.04 + rnd.uniform(-0.15, 0.15)
                dd = j * s * 1.05 + 0.4
                z = k * s * 1.03 - 0.6 + rnd.uniform(-0.12, 0.12)
                p = base + w.U * u + w.OUT * dd + V((0, 0, z))
                if p.x > -1.2:          # keep clear of room R's proxy
                    continue
                ob = vista.place(rnd.choice(protos), p, s * rnd.uniform(0.85, 1.0),
                                 Euler((rnd.uniform(-0.12, 0.12), rnd.uniform(-0.12, 0.12), rnd.uniform(-0.15, 0.15))))
                ob.rotation_euler.z += math.pi * rnd.choice((0, 0.5, 1, 1.5))
    li = bpy.data.lights.new("NestFill", "AREA")
    li.size, li.energy, li.color = 8.0, 4000.0, (0.82, 0.9, 1.0)
    ob = link(bpy.data.objects.new("NestFill", li))
    ob.location = base + w.OUT * 5.0 + V((0, 0, 7.5))


def proxy_room_r(P, w, c, d0):
    sx, sy, sz, t = 6.0, 8.0, 8.0, 0.1
    cx, y0 = w.P(c, 0, 0).x + 1.0, w.P(c, 0, d0).y
    cy = y0 + sy / 2
    pw = P["wall"]
    box("R_floor", (cx, cy, -t / 2), (sx, sy, t), P["floor"][1])
    box("R_ceil", (cx, cy, sz + t / 2), (sx, sy, t), pw[0])
    box("R_E", (cx + sx / 2 + t / 2, cy, sz / 2), (t, sy, sz), pw[2])
    box("R_W", (cx - sx / 2 - t / 2, cy, sz / 2), (t, sy, sz), pw[1])
    dx = w.P(c, 0, 0).x - cx                      # door centre relative to the proxy centre (south wall)
    for nm, yy, ox in (("S", y0 - t / 2, dx), ("N", y0 + sy + t / 2, 0.0)):
        l0, l1 = cx - sx / 2, cx + ox - 1.1
        r0, r1 = cx + ox + 1.1, cx + sx / 2
        box(f"R_{nm}_l", ((l0 + l1) / 2, yy, sz / 2), (l1 - l0, t, sz), pw[0])
        box(f"R_{nm}_r", ((r0 + r1) / 2, yy, sz / 2), (r1 - r0, t, sz), pw[1])
        box(f"R_{nm}_t", (cx + ox, yy, (L.OPEN + sz) / 2), (2.2, t, sz - L.OPEN), pw[0])
    band = P["boxp"][1]
    box("R_band_F", (cx, cy, 0.004), (0.8, sy, 0.008), band)
    box("R_band_C", (cx, cy, sz - 0.004), (0.8, sy, 0.008), band)
    box("R_band_N", (cx, y0 + sy - 0.004, sz / 2), (0.8, 0.008, sz), band)
    for sgn in (-1, 1):
        bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=0.6, depth=0.014,
                                            location=(cx + sgn * (sx / 2 - 0.007), cy, sz / 2), rotation=(0, math.pi / 2, 0))
        bpy.context.active_object.data.materials.append(P["orange"][0])
    li = bpy.data.lights.new("R_light", "AREA")
    li.size, li.energy, li.color = 3.0, 260.0, (0.8, 0.88, 1.0)
    ob = link(bpy.data.objects.new("R_light", li))
    ob.location = (cx, cy + 1.0, sz - 0.3)
