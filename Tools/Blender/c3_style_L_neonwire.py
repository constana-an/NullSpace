"""Chapter 3 art direction CONCEPT, round 4 — L: NEON WIREFRAME VOID (1980s vector-display graphics, synthwave).
Concept render only (Cycles + an in-Blender numpy post pass), not the Unity pipeline.

Picture language: the room is a near-black solid box whose every edge is a thin glowing neon line (cyan structure,
magenta upper band), faint 1 m grids on the walls and a bright cyan floor grid that runs on under the walls and out
to the horizon. Through a west window and a high slot (3.25-3.75 m) you see a striped wireframe sun setting behind
wireframe mountains and floating wireframe solids. Surfaces are glossy near-black and mirror the lines. The light
shaft is a volumetric white-cyan wedge with drifting particles, the brightest thing in the room, landing on a ring
sensor. Post: soft bloom, a slight radial chromatic fringe, very faint static scanlines and a vignette (no flicker).
Signal red is used ONLY on the Reconfigurable door frame. Plates and EXIT use a single-stroke vector font drawn as
polylines (H, -, 1, 2, E, X, I, T).

Game rules respected: 8 x 10 x 4 m interior, North wall doors 2.2 m square at x = -2.2 (sealed, red frame) and
x = +2.2 (connected, solid glowing white membrane), plates H-1 / H-2, flat floor, no relief below 3 m (lines are
light tubes <= 1.5 cm), openings above 3 m or windows, EXIT marker, floor sensor.

Headless:  Blender -b --factory-startup -P Tools/Blender/c3_style_L_neonwire.py -- <shot 1|2> <out.png> [--preview]
"""
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import concept_common as cc  # noqa: E402
from concept_common import box, flat, hexc  # noqa: E402
import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:]
SHOT, OUT = int(argv[0]), argv[1]
cc.PREVIEW = "--preview" in argv
W, D, H, OPEN, T = cc.W, cc.D, cc.H, cc.OPEN, cc.T

CYAN = "#22E6FF"
MAGENTA = "#FF2BD6"
RED = "#FF2A1E"          # Signal Red as light (the only red)
WHITE = "#EAFBFF"
GREEN = "#5CFF9E"
AMBER = "#FFB347"

SUN_ELEV, SUN_AZIM = 58.0, 180.0     # light travels south (-y), steeply down
SKY_C = (0.0, 9.2)                 # skylight centre in the ceiling
SKY_S = 1.3                          # skylight side (m)
SLOT = (3.25, 3.75)                  # high window band


def sun_dir():
    e, a = math.radians(SUN_ELEV), math.radians(SUN_AZIM)
    return Vector((-math.sin(a) * math.cos(e), math.cos(a) * math.cos(e), -math.sin(e)))


_d = sun_dir()
SENSOR = (SKY_C[0] + _d.x * H / -_d.z, SKY_C[1] + _d.y * H / -_d.z)


# ------------------------------------------------------------------------------------------------ materials

def neon_mat(name, color, strength):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.remove(nt.nodes["Principled BSDF"])
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = hexc(color)
    em.inputs["Strength"].default_value = strength
    nt.links.new(em.outputs[0], nt.nodes["Material Output"].inputs["Surface"])
    return m


def grid_mat(name, base, rough, lines, spec=0.6):
    """Near-black glossy surface with emissive world-space grid lines.
    lines: list of (axes 'xyz' subset, spacing, offset, half_width, colour, strength)."""
    m, nt, b = cc.principled(name)
    b.inputs["Base Color"].default_value = hexc(base)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Specular IOR Level"].default_value = spec
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(geo.outputs["Position"], sep.inputs["Vector"])
    total = None
    for axes, sp, off, hw, col, strength in lines:
        mask = None
        for ax in axes:
            n1 = nt.nodes.new("ShaderNodeMath")       # p / s - off / s + 0.5
            n1.operation = "MULTIPLY_ADD"
            n1.inputs[1].default_value = 1.0 / sp
            n1.inputs[2].default_value = 0.5 - off / sp
            nt.links.new(sep.outputs[ax.upper()], n1.inputs[0])
            n2 = nt.nodes.new("ShaderNodeMath")
            n2.operation = "FRACT"
            nt.links.new(n1.outputs[0], n2.inputs[0])
            n3 = nt.nodes.new("ShaderNodeMath")
            n3.operation = "SUBTRACT"
            n3.inputs[1].default_value = 0.5
            nt.links.new(n2.outputs[0], n3.inputs[0])
            n4 = nt.nodes.new("ShaderNodeMath")
            n4.operation = "ABSOLUTE"
            nt.links.new(n3.outputs[0], n4.inputs[0])
            n5 = nt.nodes.new("ShaderNodeMath")
            n5.operation = "LESS_THAN"
            n5.inputs[1].default_value = hw / sp
            nt.links.new(n4.outputs[0], n5.inputs[0])
            if mask is None:
                mask = n5
            else:
                mx = nt.nodes.new("ShaderNodeMath")
                mx.operation = "MAXIMUM"
                nt.links.new(mask.outputs[0], mx.inputs[0])
                nt.links.new(n5.outputs[0], mx.inputs[1])
                mask = mx
        col_mul = nt.nodes.new("ShaderNodeMix")
        col_mul.data_type = "RGBA"
        a_in = [i for i in col_mul.inputs if i.name == "A" and i.type == "RGBA"][0]
        b_in = [i for i in col_mul.inputs if i.name == "B" and i.type == "RGBA"][0]
        out = [o for o in col_mul.outputs if o.name == "Result" and o.type == "RGBA"][0]
        a_in.default_value = (0, 0, 0, 1)
        b_in.default_value = tuple(c * strength for c in hexc(col)[:3]) + (1,)
        nt.links.new(mask.outputs[0], col_mul.inputs["Factor"])
        if total is None:
            total = out
        else:
            add = nt.nodes.new("ShaderNodeMix")
            add.data_type = "RGBA"
            add.blend_type = "ADD"
            add.inputs["Factor"].default_value = 1.0
            aa = [i for i in add.inputs if i.name == "A" and i.type == "RGBA"][0]
            bb = [i for i in add.inputs if i.name == "B" and i.type == "RGBA"][0]
            oo = [o for o in add.outputs if o.name == "Result" and o.type == "RGBA"][0]
            nt.links.new(total, aa)
            nt.links.new(out, bb)
            total = oo
    nt.links.new(total, b.inputs["Emission Color"])
    b.inputs["Emission Strength"].default_value = 1.0
    return m


# ------------------------------------------------------------------------------------------------ geometry

def neon(name, pts, mat, r=0.012, closed=False):
    cu = bpy.data.curves.new(name, "CURVE")
    cu.dimensions = "3D"
    sp = cu.splines.new("POLY")
    sp.points.add(len(pts) - 1)
    for i, p in enumerate(pts):
        sp.points[i].co = (p[0], p[1], p[2], 1.0)
    sp.use_cyclic_u = closed
    cu.bevel_depth = r
    cu.bevel_resolution = 2
    ob = cc.link(bpy.data.objects.new(name, cu))
    ob.data.materials.append(mat)
    return ob


def rect_pts(plane, c, u0, u1, v0, v1):
    """Closed rectangle in a wall plane. plane 'y' at y=c: (u, v) = (x, z); 'x' at x=c: (y, z); 'z' at z=c: (x, y)."""
    corners = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
    return [to3(plane, c, u, v) for u, v in corners]


def to3(plane, c, u, v):
    return {"y": (u, c, v), "x": (c, u, v), "z": (u, v, c)}[plane]


GLYPHS = {   # single-stroke vector font on a 4 x 6 grid
    "H": [[(0, 0), (0, 6)], [(4, 0), (4, 6)], [(0, 3), (4, 3)]],
    "-": [[(0.8, 3), (3.2, 3)]],
    "1": [[(0.8, 4.8), (2, 6), (2, 0)], [(0.8, 0), (3.2, 0)]],
    "2": [[(0, 4.8), (1, 6), (3, 6), (4, 4.8), (4, 3.8), (0, 0), (4, 0)]],
    "E": [[(4, 6), (0, 6), (0, 0), (4, 0)], [(0, 3), (3, 3)]],
    "X": [[(0, 0), (4, 6)], [(0, 6), (4, 0)]],
    "I": [[(2, 0), (2, 6)], [(0.8, 0), (3.2, 0)], [(0.8, 6), (3.2, 6)]],
    "T": [[(0, 6), (4, 6)], [(2, 6), (2, 0)]],
}


def vtext(name, s, mapper, height, mat, r=0.008):
    """mapper(u, v) -> world point; text centred on (0, 0) in (u, v), height = glyph height in metres."""
    k = height / 6.0
    adv = 6.0
    width = (len(s) * adv - 2.0) * k
    for ci, ch in enumerate(s):
        for si, stroke in enumerate(GLYPHS[ch]):
            pts = [mapper(-width / 2 + (ci * adv + gx) * k, -height / 2 + gy * k) for gx, gy in stroke]
            neon(f"{name}_{ci}_{si}", pts, mat, r=r)


def circle(c, r, n=96, plane="z"):
    pts = []
    for i in range(n):
        a = 2 * math.pi * i / n
        u, v = r * math.cos(a), r * math.sin(a)
        pts.append({"z": (c[0] + u, c[1] + v, c[2]), "x": (c[0], c[1] + u, c[2] + v)}[plane])
    return pts


# ------------------------------------------------------------------------------------------------ scene

def build():
    cyan = neon_mat("neon_cyan", CYAN, 14.0)
    cyan_dim = neon_mat("neon_cyan_dim", CYAN, 5.0)
    magenta = neon_mat("neon_magenta", MAGENTA, 12.0)
    red = neon_mat("neon_red", RED, 30.0)
    white = neon_mat("neon_white", WHITE, 18.0)
    green = neon_mat("neon_green", GREEN, 12.0)

    # one ground plane, inside and out: the floor grid runs on under the walls to the horizon
    floor = grid_mat("floor_grid", "#030407", 0.12, [
        ("xy", 1.0, 0.5, 0.012, CYAN, 2.2),
        ("xy", 0.25, 0.125, 0.004, "#1B6CFF", 0.25),
    ])
    box("ground", (0, 0, -0.05), (900, 900, 0.1), floor)

    wall_m = grid_mat("wall_grid", "#020206", 0.42, [("xyz", 1.0, 0.5, 0.006, CYAN, 0.35)], spec=0.25)
    ceil_m = grid_mat("ceil_grid", "#020206", 0.5, [("xy", 1.0, 0.5, 0.006, MAGENTA, 0.45)], spec=0.25)

    # walls (cut: doors, west window, high slot band) and ceiling (skylight)
    hx0, hx1 = -W / 2 + 0.4, W / 2 - 0.4
    win = (2.4, 5.8, 0.9, 2.6)
    cc.wall_with_holes("wall_N", "y", D, (-W / 2 - T, W / 2 + T), (0, H),
                       [(x - OPEN / 2, x + OPEN / 2, 0, OPEN) for x in (-2.2, 2.2)] + [(hx0, hx1, *SLOT)], wall_m, outward=1)
    cc.wall_with_holes("wall_S", "y", 0, (-W / 2 - T, W / 2 + T), (0, H), [], wall_m, outward=-1)
    cc.wall_with_holes("wall_W", "x", -W / 2, (0, D), (0, H), [win, (0.4, D - 0.4, *SLOT)], wall_m, outward=-1)
    cc.wall_with_holes("wall_E", "x", W / 2, (0, D), (0, H), [(0.4, D - 0.4, *SLOT)], wall_m, outward=1)
    s2 = SKY_S / 2
    cc.wall_with_holes("ceiling", "z", H, (-W / 2 - T, W / 2 + T), (-T, D + T),
                       [(SKY_C[0] - s2, SKY_C[0] + s2, SKY_C[1] - s2, SKY_C[1] + s2)], ceil_m, outward=1)

    # ---------------------------------------------------------------- the edges of the box, as light
    e = 0.012
    x0, x1, y0, y1 = -W / 2 + e, W / 2 - e, e, D - e
    neon("edge_floor", [(x0, y0, e), (x1, y0, e), (x1, y1, e), (x0, y1, e)], cyan, closed=True)
    neon("edge_ceil", [(x0, y0, H - e), (x1, y0, H - e), (x1, y1, H - e), (x0, y1, H - e)], cyan, closed=True)
    for (x, y) in ((x0, y0), (x1, y0), (x1, y1), (x0, y1)):
        neon(f"edge_v{x}{y}", [(x, y, 0), (x, y, H)], cyan)
    # magenta band at 3.0 m (the line where "the room" stops and the void above begins)
    neon("band3", [(x0, y0, 3.0), (x1, y0, 3.0), (x1, y1, 3.0), (x0, y1, 3.0)], magenta, r=0.008, closed=True)
    # slot outlines (magenta) and the west window (cyan)
    neon("slotN", rect_pts("y", y1, hx0, hx1, *SLOT), magenta, r=0.008, closed=True)
    neon("slotW", rect_pts("x", x0, 0.4, D - 0.4, *SLOT), magenta, r=0.008, closed=True)
    neon("slotE", rect_pts("x", x1, 0.4, D - 0.4, *SLOT), magenta, r=0.008, closed=True)
    neon("winW", rect_pts("x", x0, *win), cyan, closed=True)
    neon("winW_out", rect_pts("x", -W / 2 - T + 0.01, *win), cyan_dim, r=0.006, closed=True)
    # skylight rim (white-cyan, the light source)
    neon("sky_rim", rect_pts("z", H - e, SKY_C[0] - s2, SKY_C[0] + s2, SKY_C[1] - s2, SKY_C[1] + s2), white, closed=True)
    neon("sky_rim_top", rect_pts("z", H + T, SKY_C[0] - s2, SKY_C[0] + s2, SKY_C[1] - s2, SKY_C[1] + s2), cyan_dim, closed=True)

    # ---------------------------------------------------------------- doors
    for x, name, sealed in ((-2.2, "H-1", True), (2.2, "H-2", False)):
        u0, u1 = x - OPEN / 2, x + OPEN / 2
        if sealed:
            # Signal Red: a double neon frame, the only red in the world
            neon(f"door_{name}_a", rect_pts("y", y1, u0 - 0.03, u1 + 0.03, 0.0, OPEN + 0.03), red, r=0.016, closed=True)
            neon(f"door_{name}_b", rect_pts("y", y1, u0 - 0.13, u1 + 0.13, 0.0, OPEN + 0.13), red, r=0.009, closed=True)
            # sealed: a black glossy slab inside the opening with faint red scan lines
            seal = grid_mat("seal", "#050304", 0.2, [("z", 0.18, 0.09, 0.004, RED, 0.6)])
            box(f"seal_{name}", (x, D + 0.08, OPEN / 2), (OPEN, 0.06, OPEN), seal)
            neon(f"seal_x_{name}", [(u0 + 0.35, D + 0.045, 0.35), (u1 - 0.35, D + 0.045, OPEN - 0.35)], red, r=0.006)
            neon(f"seal_x2_{name}", [(u0 + 0.35, D + 0.045, OPEN - 0.35), (u1 - 0.35, D + 0.045, 0.35)], red, r=0.006)
        else:
            neon(f"door_{name}_a", rect_pts("y", y1, u0 - 0.03, u1 + 0.03, 0.0, OPEN + 0.03), cyan, r=0.014, closed=True)
            box(f"membrane_{name}", (x, D + 0.05, OPEN / 2), (OPEN, 0.01, OPEN), neon_mat("membrane", WHITE, 4.0))
        # reveal edges through the wall thickness
        for u in (u0, u1):
            neon(f"rev_{name}{u}", [(u, D, OPEN), (u, D + T, OPEN)], red if sealed else cyan, r=0.006)
        # plate: neon rectangle + vector letters
        pz = 2.62
        neon(f"plate_{name}", rect_pts("y", y1, x - 0.48, x + 0.48, pz - 0.2, pz + 0.2), cyan, r=0.007, closed=True)
        vtext(f"plate_t_{name}", name, lambda u, v, x=x: (x + u, y1 - 0.005, pz + v), 0.22, white, r=0.009)

    # ---------------------------------------------------------------- EXIT (West wall + floor pad), vector green
    ey = 8.4
    vtext("exit_wall", "EXIT", lambda u, v: (x0 + 0.005, ey + u, 2.3 + v), 0.28, green, r=0.01)
    neon("exit_wall_box", rect_pts("x", x0 + 0.005, ey - 0.75, ey + 0.75, 2.05, 2.55), green, r=0.007, closed=True)
    ex = (-2.75, 8.4)
    neon("exit_pad", [(ex[0] - 0.7, ex[1] - 0.7, 0.012), (ex[0] + 0.7, ex[1] - 0.7, 0.012), (ex[0] + 0.7, ex[1] + 0.7, 0.012),
                      (ex[0] - 0.7, ex[1] + 0.7, 0.012)], green, r=0.012, closed=True)
    neon("exit_pad2", [(ex[0] - 0.58, ex[1] - 0.58, 0.012), (ex[0] + 0.58, ex[1] - 0.58, 0.012), (ex[0] + 0.58, ex[1] + 0.58, 0.012),
                       (ex[0] - 0.58, ex[1] + 0.58, 0.012)], green, r=0.006, closed=True)
    vtext("exit_floor", "EXIT", lambda u, v: (ex[0] + u, ex[1] + v, 0.012), 0.3, green, r=0.01)

    # ---------------------------------------------------------------- shaft + sensor
    d = sun_dir()
    t = H / -d.z
    shaft = bpy.data.materials.new("shaft")
    shaft.use_nodes = True
    nt = shaft.node_tree
    nt.nodes.remove(nt.nodes["Principled BSDF"])
    vol = nt.nodes.new("ShaderNodeVolumePrincipled")
    vol.inputs["Density"].default_value = 0.025
    vol.inputs["Color"].default_value = hexc("#DFFBFF")
    vol.inputs["Emission Color"].default_value = hexc("#BFF6FF")
    tc = nt.nodes.new("ShaderNodeTexCoord")
    nz = nt.nodes.new("ShaderNodeTexNoise")
    nz.inputs["Scale"].default_value = 30.0
    nz.inputs["Detail"].default_value = 0.0
    nt.links.new(tc.outputs["Object"], nz.inputs["Vector"])
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position, ramp.color_ramp.elements[0].color = 0.815, (0.22, 0.22, 0.22, 1)
    ramp.color_ramp.elements[1].position, ramp.color_ramp.elements[1].color = 0.825, (70, 70, 70, 1)
    nt.links.new(nz.outputs["Fac"], ramp.inputs["Fac"])
    sepc = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(ramp.outputs["Color"], sepc.inputs["Color"])
    nt.links.new(sepc.outputs["Red"], vol.inputs["Emission Strength"])
    nt.links.new(vol.outputs["Volume"], nt.nodes["Material Output"].inputs["Volume"])
    mid = Vector((SENSOR[0], SENSOR[1], 0.0)) - d * (t / 2)
    bo = box("shaft", tuple(mid), (SKY_S - 0.04, SKY_S - 0.04, t - 0.05), shaft)
    bo.rotation_euler = d.to_track_quat("Z", "Y").to_euler()
    # wedge edges: four thin white lines from the skylight corners down to the floor (vector-display "beam")
    for cx, cy in ((-s2, -s2), (s2, -s2), (s2, s2), (-s2, s2)):
        top = Vector((SKY_C[0] + cx, SKY_C[1] + cy, H))
        neon(f"beam_edge{cx}{cy}", [tuple(top), tuple(top + d * t)], neon_mat("beam_edge", WHITE, 4.0), r=0.004)
    sx, sy = SENSOR
    for k, (rr, mat, w) in enumerate(((0.62, cyan, 0.01), (0.45, white, 0.012), (0.3, cyan, 0.008))):
        neon(f"sensor_ring{k}", circle((sx, sy, 0.012), rr), mat, r=w, closed=True)
    for i in range(8):
        a = i * math.pi / 4
        neon(f"sensor_tick{i}", [(sx + 0.66 * math.cos(a), sy + 0.66 * math.sin(a), 0.012),
                                 (sx + 0.82 * math.cos(a), sy + 0.82 * math.sin(a), 0.012)], cyan, r=0.008)
    bpy.ops.mesh.primitive_circle_add(vertices=64, radius=0.2, fill_type="NGON", location=(sx, sy, 0.006))
    bpy.context.active_object.data.materials.append(neon_mat("sensor_core", WHITE, 12.0))

    # ---------------------------------------------------------------- outside: wireframe sun, mountains, solids
    # low striped sun to the west-north-west (seen through the west window)
    sc_ = (-160.0, 88.0, 4.0)
    R = 34.0
    sun_cols = [neon_mat(f"sun{k}", c, 9.0) for k, c in enumerate((AMBER, "#FF7A6B", "#FF4FA8", MAGENTA))]
    neon("sun_ring", circle(sc_, R, n=160, plane="x"), sun_cols[1], r=0.35, closed=True)
    for i in range(1, 15):
        z = -R + i * (2 * R / 15)
        half = math.sqrt(max(R * R - z * z, 0))
        col = sun_cols[min(3, int((R - z) / (2 * R) * 4))]
        if z < 8 and i % 2 == 0:
            continue
        neon(f"sun_l{i}", [(sc_[0], sc_[1] - half, sc_[2] + z), (sc_[0], sc_[1] + half, sc_[2] + z)], col, r=0.3)
    # wireframe mountain ranges (west and north horizons)
    import random
    rng = random.Random(3)
    for (fixed, axis, a0, a1, step, hmax, col) in ((-110.0, "x", -120, 200, 9.0, 22, MAGENTA), (140.0, "y", -160, 160, 10.0, 26, MAGENTA)):
        pts, base = [], []
        u = a0
        while u <= a1:
            hgt = 0 if rng.random() < 0.15 else rng.uniform(4, hmax)
            pts.append((fixed, u, hgt) if axis == "x" else (u, fixed, hgt))
            base.append((fixed, u, 0) if axis == "x" else (u, fixed, 0))
            u += step
        m = neon_mat(f"mount{axis}", col, 6.0)
        neon(f"ridge{axis}", pts, m, r=0.18)
        for i, (p, q) in enumerate(zip(pts, base)):
            if i % 2 == 0:
                neon(f"mrib{axis}{i}", [p, q], neon_mat(f"mrib{axis}", "#7A1BFF", 3.0), r=0.1)
    # floating wireframe solids
    def octa(name, c, r, mat, rad):
        v = [Vector(c) + Vector(o) * r for o in ((1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1))]
        for i, j in ((0, 2), (2, 1), (1, 3), (3, 0), (0, 4), (1, 4), (2, 4), (3, 4), (0, 5), (1, 5), (2, 5), (3, 5)):
            neon(f"{name}{i}{j}", [tuple(v[i]), tuple(v[j])], mat, r=rad)
    def pyramid(name, c, r, h, mat, rad):
        b = [Vector(c) + Vector((r * math.cos(a), r * math.sin(a), 0)) for a in (0.3, 0.3 + math.pi / 2, 0.3 + math.pi, 0.3 + 1.5 * math.pi)]
        top = Vector(c) + Vector((0, 0, h))
        neon(f"{name}_b", [tuple(p) for p in b], mat, r=rad, closed=True)
        for k, p in enumerate(b):
            neon(f"{name}_e{k}", [tuple(p), tuple(top)], mat, r=rad)
    octa("octa_N", (-1.5, 34.0, 12.5), 3.2, neon_mat("octa", CYAN, 10.0), 0.05)
    pyramid("pyr_NE", (14.0, 30.0, 16.0), 3.0, 5.0, neon_mat("pyr", MAGENTA, 10.0), 0.05)
    octa("octa_W", (-26.0, 9.0, 9.0), 2.4, neon_mat("octa2", MAGENTA, 10.0), 0.04)
    pyramid("pyr_W", (-40.0, 1.0, 14.0), 4.0, 6.0, neon_mat("pyr2", CYAN, 10.0), 0.06)
    octa("octa_E", (24.0, 6.0, 11.0), 2.4, neon_mat("octa3", CYAN, 10.0), 0.04)

    # world: black void with a faint magenta horizon glow
    w = bpy.context.scene.world
    w.use_nodes = True
    wnt = w.node_tree
    tc = wnt.nodes.new("ShaderNodeTexCoord")
    sep = wnt.nodes.new("ShaderNodeSeparateXYZ")
    wnt.links.new(tc.outputs["Generated"], sep.inputs["Vector"])
    ab = wnt.nodes.new("ShaderNodeMath")
    ab.operation = "ABSOLUTE"
    wnt.links.new(sep.outputs["Z"], ab.inputs[0])
    ramp = wnt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position, ramp.color_ramp.elements[0].color = 0.0, hexc("#2A0A3A")
    ramp.color_ramp.elements[1].position, ramp.color_ramp.elements[1].color = 0.22, hexc("#020208")
    wnt.links.new(ab.outputs[0], ramp.inputs["Fac"])
    wnt.links.new(ramp.outputs["Color"], wnt.nodes["Background"].inputs["Color"])
    wnt.nodes["Background"].inputs["Strength"].default_value = 1.0

    # the shaft's light (white-cyan sun, only enters through the skylight; windows face away from it)
    s = cc.sun(SUN_ELEV, SUN_AZIM, 9.0, "#DDF8FF")
    # the high north slot faces the sun: a shadow-only blocker keeps the shaft the only sunlight in the room
    # (in Unity: the slot is simply not a light opening — the beam is a mesh + additive shader, not a shadow map)
    blk = box("slot_sun_blocker", (0, D + T + 0.05, sum(SLOT) / 2), (W + 1, 0.05, SLOT[1] - SLOT[0] + 0.2), flat("blk", "#000000"))
    for attr in ("visible_camera", "visible_diffuse", "visible_glossy", "visible_transmission", "visible_volume_scatter"):
        setattr(blk, attr, False)
    s.data.angle = math.radians(0.2)


# ------------------------------------------------------------------------------------------------ post (numpy)

def _blur1(a, r, axis):
    if r < 1:
        return a
    pad = [(0, 0)] * a.ndim
    pad[axis] = (r + 1, r)
    c = np.cumsum(np.pad(a, pad, mode="edge"), axis=axis)
    n = a.shape[axis]
    hi = np.take(c, np.arange(2 * r + 1, 2 * r + 1 + n), axis=axis)
    lo = np.take(c, np.arange(0, n), axis=axis)
    return (hi - lo) / (2 * r + 1)


def blur(a, r):
    for _ in range(3):
        a = _blur1(_blur1(a, r, 0), r, 1)
    return a


def post(exr, out):
    img = bpy.data.images.load(exr)
    w, h = img.size
    buf = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(buf)
    a = buf.reshape(h, w, 4)[::-1, :, :3].astype(np.float64)    # top row first, linear scene-referred
    s = w / 1920.0
    # bloom: three radii of the bright part (URP: the standard downsample/upsample bloom chain)
    lum = a @ np.array([0.2126, 0.7152, 0.0722])
    bright = a * np.clip((lum - 1.2) / 3.0, 0, 1)[..., None]
    small = bright[::2, ::2]
    bl = np.zeros_like(a)
    for r, wgt in ((3, 0.25), (10, 0.18), (30, 0.12)):
        b2 = blur(small, max(1, int(r * s)))
        bl += wgt * np.repeat(np.repeat(b2, 2, 0), 2, 1)[:h, :w]
    a = a + bl
    # radial chromatic fringe: R sampled slightly outward, B slightly inward (max ~2.5 px at the corners)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float64)
    cx, cy = (w - 1) / 2, (h - 1) / 2
    k = 2.5 * s / math.hypot(cx, cy)
    def samp(ch, f):
        sx = np.clip(np.rint(cx + (xx - cx) * (1 + f * k)), 0, w - 1).astype(int)
        sy = np.clip(np.rint(cy + (yy - cy) * (1 + f * k)), 0, h - 1).astype(int)
        return a[sy, sx, ch]
    a = np.stack([samp(0, -1.0), a[..., 1], samp(2, 1.0)], -1)
    # tone map (soft shoulder) + exposure
    a = 1.0 - np.exp(-a * 1.15)
    # vignette + very faint static scanlines (every 3rd row 5 % darker; no flicker)
    r2 = ((xx - cx) / cx) ** 2 + ((yy - cy) / cy) ** 2
    a *= (1.0 - 0.28 * np.clip(r2 / 2.0, 0, 1) ** 1.2)[..., None]
    if h >= 720:
        a[(np.arange(h) % 3) == 0] *= 0.95
    a = np.clip(a, 0, 1)
    a = np.where(a <= 0.0031308, a * 12.92, 1.055 * a ** (1 / 2.4) - 0.055)
    outimg = bpy.data.images.new("post", w, h, alpha=False, float_buffer=False)
    outimg.colorspace_settings.name = "sRGB"
    rgba = np.concatenate([a[::-1], np.ones((h, w, 1))], -1).astype(np.float32).ravel()
    outimg.pixels.foreach_set(rgba)
    outimg.filepath_raw = out
    outimg.file_format = "PNG"
    outimg.save()


def main():
    sc = cc.reset()
    sc.view_settings.view_transform = "Standard"
    sc.view_settings.look = "None"
    sc.cycles.max_bounces = 6
    sc.cycles.volume_bounces = 1
    sc.cycles.samples = 64 if cc.PREVIEW else 160
    build()
    if SHOT == 1:
        cc.camera((1.9, 0.6, 1.65), (-0.7, 9.0, 1.9), lens=16)
    else:
        cc.camera((0.0, 5.0, 1.65), (0.0, 10.0, 2.05), lens=17)
    tmp = os.path.join(os.path.dirname(os.path.abspath(OUT)), f"_L_raw_{SHOT}.exr")
    scratch = os.environ.get("L_SCRATCH")
    if scratch:
        tmp = os.path.join(scratch, f"_L_raw_{SHOT}.exr")
    sc.render.image_settings.file_format = "OPEN_EXR"
    sc.render.image_settings.color_depth = "32"
    sc.render.filepath = tmp
    bpy.ops.render.render(write_still=True)
    post(tmp, OUT)
    if not scratch:
        os.remove(tmp)


main()
