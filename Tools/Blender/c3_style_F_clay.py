"""Chapter 3 art direction CONCEPT, round 3 — F: HAND-MADE CLAY / STOP-MOTION DIORAMA (after The Midnight Walk,
Aardman). Concept render only (Cycles), not the Unity pipeline.

Picture language: every surface is plasticine — walls stacked from soft rounded slabs (visible seams between them),
chunky bevels, subsurface clay shading, oversized fingerprint whorls and spatula strokes (procedural bump), saturated
earthy clay colours, a skylight with a rolled-clay rim whose warm shaft lands on the sensor, clay hills / clouds / sun outside, and a
shallow depth of field so the room reads as a tabletop model while the camera stays at eye height.
One clay red only on the Reconfigurable door frame (game-critical).

Game rules respected: 8 x 10 x 4 m interior, North wall doors 2.2 m square at x = -2.2 (sealed, red frame) and
x = +2.2 (connected, light membrane), plates H-1 / H-2, floor tiles with <= 2 cm seams, slab relief <= 2 cm below 3 m,
deep forms (beams, skylight rim, sign) above 3 m or outside, EXIT marker, floor sensor.

Headless:  Blender -b --factory-startup -P Tools/Blender/c3_style_F_clay.py -- <shot 1|2> <out.png> [--preview]
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import concept_common as cc  # noqa: E402
from concept_common import hexc  # noqa: E402
import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Euler, Vector  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:]
SHOT, OUT = int(argv[0]), argv[1]
cc.PREVIEW = "--preview" in argv
W, D, H, OPEN, T = cc.W, cc.D, cc.H, cc.OPEN, cc.T
FONT = "/Library/Fonts/Arial Unicode.ttf"
rng = random.Random(7)

SENSOR = (-2.0, 4.0)
SKY = (-1.35, 6.2, 0.8)    # skylight centre x, y and side (m) between the beams
DOORS = (-2.2, 2.2)
EAST_WINDOWS = [(3.0, 5.0), (6.6, 8.6)]   # y ranges, sill 1.0, head 2.8


# ------------------------------------------------------------------------------------------------ clay material

def _mix(nt, a, b, fac, blend="MIX"):
    m = nt.nodes.new("ShaderNodeMix")
    m.data_type = "RGBA"
    m.blend_type = blend
    ai = [i for i in m.inputs if i.name == "A" and i.type == "RGBA"][0]
    bi = [i for i in m.inputs if i.name == "B" and i.type == "RGBA"][0]
    out = [o for o in m.outputs if o.name == "Result" and o.type == "RGBA"][0]
    for sock, v in ((ai, a), (bi, b)):
        if isinstance(v, tuple):
            sock.default_value = v
        else:
            nt.links.new(v, sock)
    if isinstance(fac, float):
        m.inputs["Factor"].default_value = fac
    else:
        nt.links.new(fac, m.inputs["Factor"])
    return out


def _math(nt, op, a, b=None):
    n = nt.nodes.new("ShaderNodeMath")
    n.operation = op
    for i, v in enumerate((a, b)):
        if v is None:
            continue
        if isinstance(v, (int, float)):
            n.inputs[i].default_value = v
        else:
            nt.links.new(v, n.inputs[i])
    return n.outputs[0]


def clay(name, color, rough=0.5, sss=0.35, prints=1.0, emit=None, strength=0.0):
    """Plasticine: subsurface, low-frequency colour mottling, fingerprint whorls (rings around Voronoi centres),
    spatula strokes (stretched noise) and small lumps — all as bump, in object space so seams between pieces show."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    tc = nt.nodes.new("ShaderNodeTexCoord")
    co = tc.outputs["Object"]
    # colour mottling
    mot = nt.nodes.new("ShaderNodeTexNoise")
    mot.inputs["Scale"].default_value = 1.4
    mot.inputs["Detail"].default_value = 3.0
    nt.links.new(co, mot.inputs["Vector"])
    base = hexc(color)
    dark = tuple(c * 0.7 for c in base[:3]) + (1.0,)
    lite = tuple(min(1.0, c * 1.12) for c in base[:3]) + (1.0,)
    col = _mix(nt, dark, lite, _math(nt, "MULTIPLY", mot.outputs["Fac"], 1.3))
    col = _mix(nt, col, base, 0.3)
    nt.links.new(col, b.inputs["Base Color"])
    b.inputs["Subsurface Weight"].default_value = sss
    b.inputs["Subsurface Radius"].default_value = (1.0, 0.45, 0.25)
    b.inputs["Subsurface Scale"].default_value = 0.04
    b.inputs["Roughness"].default_value = rough
    b.inputs["Sheen Weight"].default_value = 0.2
    if emit:
        b.inputs["Emission Color"].default_value = hexc(emit)
        b.inputs["Emission Strength"].default_value = strength
    # fingerprints: Voronoi cells ~0.5 m (huge, because the "room" is a 30 cm model), rings 3 cm apart near centres
    vor = nt.nodes.new("ShaderNodeTexVoronoi")
    vor.inputs["Scale"].default_value = 1.3
    vor.inputs["Randomness"].default_value = 0.9
    warp = nt.nodes.new("ShaderNodeTexNoise")
    warp.inputs["Scale"].default_value = 6.0
    nt.links.new(co, warp.inputs["Vector"])
    wv = nt.nodes.new("ShaderNodeVectorMath")
    wv.operation = "MULTIPLY_ADD"
    wv.inputs[1].default_value = (0.05, 0.05, 0.05)
    nt.links.new(warp.outputs["Color"], wv.inputs[0])
    nt.links.new(co, wv.inputs[2])
    ov = nt.nodes.new("ShaderNodeMapping")
    ov.inputs["Scale"].default_value = (1.0, 1.0, 1.55)
    ov.inputs["Rotation"].default_value = (0.0, 0.5, 0.3)
    nt.links.new(wv.outputs[0], ov.inputs["Vector"])
    nt.links.new(ov.outputs[0], vor.inputs["Vector"])
    dist = vor.outputs["Distance"]
    rings = _math(nt, "SINE", _math(nt, "MULTIPLY", dist, 95.0))
    mask = _math(nt, "MULTIPLY", _math(nt, "LESS_THAN", dist, 0.3), _math(nt, "GREATER_THAN", dist, 0.08))
    sepc = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(vor.outputs["Color"], sepc.inputs["Color"])
    keep = _math(nt, "GREATER_THAN", sepc.outputs["Red"], 0.35)   # only some cells carry a print
    print_h = _math(nt, "MULTIPLY", _math(nt, "MULTIPLY", rings, mask), keep)
    # spatula strokes: noise stretched along one axis
    mp = nt.nodes.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (1.0, 9.0, 2.5)
    mp.inputs["Rotation"].default_value = (0.3, 0.2, 0.6)
    nt.links.new(co, mp.inputs["Vector"])
    stroke = nt.nodes.new("ShaderNodeTexNoise")
    stroke.inputs["Scale"].default_value = 1.2
    stroke.inputs["Detail"].default_value = 1.0
    nt.links.new(mp.outputs[0], stroke.inputs["Vector"])
    lumps = nt.nodes.new("ShaderNodeTexNoise")
    lumps.inputs["Scale"].default_value = 3.0
    lumps.inputs["Detail"].default_value = 4.0
    nt.links.new(co, lumps.inputs["Vector"])
    # thumb presses: shallow round dents (smooth F1), the most legible "hand-made" cue at room scale
    # (Voronoi dents read as cheese holes; broad smoothed undulation instead)
    dent = nt.nodes.new("ShaderNodeTexNoise")
    dent.inputs["Scale"].default_value = 1.1
    dent.inputs["Detail"].default_value = 0.0
    nt.links.new(wv.outputs[0], dent.inputs["Vector"])
    dents = dent.outputs["Fac"]
    height = _math(nt, "ADD", _math(nt, "MULTIPLY", print_h, 0.35 * prints),
                   _math(nt, "ADD", _math(nt, "MULTIPLY", stroke.outputs["Fac"], 1.4),
                         _math(nt, "ADD", _math(nt, "MULTIPLY", lumps.outputs["Fac"], 1.2),
                               _math(nt, "MULTIPLY", dents, 2.5 * prints))))
    bump = nt.nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.85
    bump.inputs["Distance"].default_value = 0.02
    nt.links.new(height, bump.inputs["Height"])
    nt.links.new(bump.outputs["Normal"], b.inputs["Normal"])
    return m


def glow(name, color, strength):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.remove(nt.nodes["Principled BSDF"])
    e = nt.nodes.new("ShaderNodeEmission")
    e.inputs["Color"].default_value = hexc(color)
    e.inputs["Strength"].default_value = strength
    nt.links.new(e.outputs[0], nt.nodes["Material Output"].inputs["Surface"])
    return m


# ------------------------------------------------------------------------------------------------ clay geometry

_LUMP = None


def lump_texture():
    global _LUMP
    if _LUMP is None:
        _LUMP = bpy.data.textures.new("lumps", "CLOUDS")
        _LUMP.noise_scale = 0.45
        _LUMP.noise_depth = 2
    return _LUMP


def blob(name, center, size, mat, r=0.06, rot=None, wobble=0.0, lumpy=0.012):
    """A rounded clay piece: box + soft bevel + subdivision + low-frequency displacement (pressed by hand);
    optional small random lean (hand-placed)."""
    ob = cc.box(name, center, size, mat)
    mod = ob.modifiers.new("bevel", "BEVEL")
    mod.width = min(r, min(size) * 0.45)
    mod.segments = 3
    mod.profile = 0.6
    if lumpy:
        sub = ob.modifiers.new("subsurf", "SUBSURF")
        sub.levels = sub.render_levels = 2
        dsp = ob.modifiers.new("lumps", "DISPLACE")
        dsp.texture = lump_texture()
        dsp.texture_coords = "GLOBAL"
        dsp.strength = lumpy
        dsp.mid_level = 0.5
    for p in ob.data.polygons:
        p.use_smooth = True
    if rot:
        ob.rotation_euler = Euler(rot)
    if wobble:
        ob.rotation_euler = Euler((ob.rotation_euler.x + rng.uniform(-wobble, wobble),
                                   ob.rotation_euler.y + rng.uniform(-wobble, wobble),
                                   ob.rotation_euler.z + rng.uniform(-wobble, wobble)))
    return ob


def clay_cyl(name, center, radius, depth, mat, rot=(0, 0, 0), verts=48, bevel=0.03):
    ob = cc.cyl(name, center, radius, depth, mat, rot=rot, verts=verts)
    mod = ob.modifiers.new("bevel", "BEVEL")
    mod.width = min(bevel, depth * 0.45)
    mod.segments = 4
    mod.limit_method = "ANGLE"
    mod.harden_normals = False
    return ob


def clay_text(name, body, center, size, mat, rot, depth=0.02, bevel=0.008):
    ob = cc.text(name, body, center, size, mat, rot=rot, extrude=depth, font=FONT_OBJ)
    ob.data.bevel_depth = bevel
    ob.data.bevel_resolution = 3
    return ob


def sphere(name, center, r, mat, scale=(1, 1, 1)):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=48, v_segments=24, radius=r)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    ob = cc.link(bpy.data.objects.new(name, me))
    ob.data.materials.append(mat)
    ob.location = center
    ob.scale = scale
    return ob


def clay_panel(name, center, size, mat, grid=0.16, bevel=0.05, lump=0.04):
    """A continuous hand-pressed clay panel: a box cut into a ~grid m lattice (so it can bend), rounded edges,
    low-frequency lumps (world space, so neighbouring panels share the swell and only their seams show)."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
    for axis in range(3):
        n = int(size[axis] / grid)
        for i in range(1, n):
            co = -size[axis] / 2 + i * size[axis] / n
            no = [0, 0, 0]
            no[axis] = 1
            geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
            bmesh.ops.bisect_plane(bm, geom=geom, plane_co=Vector([co if k == axis else 0 for k in range(3)]), plane_no=Vector(no))
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    ob = cc.link(bpy.data.objects.new(name, me))
    ob.data.materials.append(mat)
    ob.location = Vector(center)
    bv = ob.modifiers.new("bevel", "BEVEL")
    bv.width = min(bevel, min(size) * 0.45)
    bv.segments = 3
    bv.limit_method = "ANGLE"
    dsp = ob.modifiers.new("lumps", "DISPLACE")
    dsp.texture = lump_texture()
    dsp.texture_coords = "GLOBAL"
    dsp.strength = lump
    dsp.mid_level = 0.5
    sub = ob.modifiers.new("subsurf", "SUBSURF")
    sub.levels = sub.render_levels = 1
    return ob


def coil(name, pts, r, mat, squash=None, jitter=0.012):
    """A rolled clay snake along pts (smooth poly), slightly uneven; squash = (sx, sy, sz) flattens it on a wall."""
    cu = bpy.data.curves.new(name, "CURVE")
    cu.dimensions = "3D"
    cu.bevel_depth = r
    cu.bevel_resolution = 4
    cu.use_fill_caps = True
    sp = cu.splines.new("NURBS")
    sp.points.add(len(pts) - 1)
    for i, p in enumerate(pts):
        j = Vector((rng.uniform(-jitter, jitter), rng.uniform(-jitter, jitter), rng.uniform(-jitter, jitter)))
        sp.points[i].co = (*(Vector(p) + j), 1.0)
        sp.points[i].radius = rng.uniform(0.85, 1.15)
    sp.order_u = 3
    sp.use_endpoint_u = True
    ob = cc.link(bpy.data.objects.new(name, cu))
    ob.data.materials.append(mat)
    if squash:
        # scale around the curve's own points: put the origin on the first point
        o = Vector(pts[0])
        for pt in sp.points:
            pt.co = (*(Vector(pt.co[:3]) - o), 1.0)
        ob.location = o
        ob.scale = squash
    return ob


def frame_pts(plane, coord, u0, u1, top, step=0.18, corner=0.18):
    """Points up one jamb, across the head and down the other (rounded corners), on a wall plane."""
    pts = []
    def add(u, v):
        pts.append((u, coord, v) if plane == "y" else (coord, u, v))
    v = 0.0
    while v < top - corner:
        add(u0, v)
        v += step
    for i in range(5):
        a = math.pi - i / 4 * math.pi / 2
        add(u0 + corner + corner * math.cos(a), top - corner + corner * math.sin(a))
    u = u0 + corner + step
    while u < u1 - corner:
        add(u, top)
        u += step
    for i in range(5):
        a = math.pi / 2 - i / 4 * math.pi / 2
        add(u1 - corner + corner * math.cos(a), top - corner + corner * math.sin(a))
    v = top - corner - step
    while v > 0.0:
        add(u1, v)
        v -= step
    add(u1, 0.0)
    return pts


def panel_wall(name, plane, coord, out, u_range, holes, mat, z0, z1, proud, seam=(1.6, 3.0), mats=None):
    """Wall as a few big lumpy clay panels split at hole edges and at random 'sculpting seams'."""
    us = {u_range[0], u_range[1]}
    for h in holes:
        us |= {h[0], h[1]}
    u = u_range[0] + rng.uniform(*seam)
    while u < u_range[1] - 0.6:
        if all(abs(u - x) > 0.4 for x in us):
            us.add(u)
        u += rng.uniform(*seam)
    us = sorted(x for x in us if u_range[0] <= x <= u_range[1])
    vs = sorted({z0, z1, *[v for h in holes for v in (h[2], h[3]) if z0 < v < z1]})
    depth = T + proud
    c = coord + out * (T - proud) / 2   # outer face at coord + out*T, inner face at coord - out*proud
    k = 0
    for i in range(len(us) - 1):
        for j in range(len(vs) - 1):
            cu, cv = (us[i] + us[i + 1]) / 2, (vs[j] + vs[j + 1]) / 2
            if any(h[0] < cu < h[1] and h[2] < cv < h[3] for h in holes):
                continue
            su, sv = us[i + 1] - us[i] - rng.uniform(0.02, 0.035), vs[j + 1] - vs[j] - rng.uniform(0.02, 0.035)
            m = mats[k % len(mats)] if mats else mat
            tilt = rng.uniform(-0.006, 0.006)                       # hand-placed: slightly off square
            lean = rng.uniform(-0.004, 0.004)
            if plane == "y":
                ob = clay_panel(f"{name}_{k}", (cu, c, cv), (su, depth, sv), m)
                ob.rotation_euler = (lean, tilt, 0)
            else:
                ob = clay_panel(f"{name}_{k}", (c, cu, cv), (depth, su, sv), m)
                ob.rotation_euler = (tilt, lean, 0)
            k += 1


def run_along_wall(plane, coord, out, u_range, holes, v, step, fn):
    """Call fn(position, i) every `step` m along a wall at height v, skipping holes."""
    u, i = u_range[0] + step / 2, 0
    while u < u_range[1]:
        if not any(h[0] - 0.05 < u < h[1] + 0.05 and h[2] <= v <= h[3] for h in holes):
            p = (u, coord, v) if plane == "y" else (coord, u, v)
            fn(p, i)
            i += 1
        u += step


def slab_wall(name, plane, coord, inward, u_range, holes, mats, rows, z0=0.0, z1=H, proud=0.015):
    """A wall built from stacked rounded clay slabs. plane 'y': u = x (North/South), 'x': u = y (East/West);
    `inward` is the sign of the outward normal (+1 North/East, -1 South/West).
    holes: (u0, u1, v0, v1). Slabs alternate colours from mats and stand up to `proud` m into the room."""
    zs = [z0]
    for h in rows:
        zs.append(zs[-1] + h)
    zs[-1] = z1
    # rows must break exactly at hole tops / sills, otherwise a row that straddles a hole edge leaves a gap
    breaks = sorted({v for h in holes for v in (h[2], h[3]) if z0 + 1e-3 < v < z1 - 1e-3})
    if breaks:
        zs = sorted({z0, z1, *breaks, *[z for z in zs if all(abs(z - b) > 0.2 for b in breaks)]})
    k = 0
    for ri in range(len(zs) - 1):
        za, zb = zs[ri], zs[ri + 1]
        # cut points along u: hole edges overlapping this row + random slab lengths
        blocked = [(h[0], h[1]) for h in holes if h[2] < zb - 1e-3 and h[3] > za + 1e-3]
        u = u_range[0]
        while u < u_range[1] - 1e-3:
            inside = [b for b in blocked if b[0] - 1e-3 <= u < b[1] - 1e-3]
            if inside:
                u = inside[0][1]
                continue
            nxt = u + rng.uniform(0.9, 2.2)
            for b in blocked:
                if u < b[0] < nxt:
                    nxt = b[0]
            nxt = min(nxt, u_range[1])
            if u_range[1] - nxt < 0.4:
                nxt = u_range[1]
            cu, su, cv, sv = (u + nxt) / 2, nxt - u, (za + zb) / 2, zb - za
            depth = T + rng.uniform(0.0, proud)
            c = coord + inward * (2 * T - depth) / 2   # outer face at coord + out*T, inner face proud by depth - T
            mat = mats[(k + ri) % len(mats)] if rng.random() > 0.25 else mats[rng.randrange(len(mats))]
            if plane == "y":
                blob(f"{name}_{k}", (cu, c, cv), (su - 0.025, depth, sv - 0.025), mat, r=0.1, wobble=0.006)
            else:
                blob(f"{name}_{k}", (c, cu, cv), (depth, su - 0.025, sv - 0.025), mat, r=0.1, wobble=0.006)
            k += 1
            u = nxt


# ------------------------------------------------------------------------------------------------ scene

def build():
    mustard = clay("mustard", "#D99B3A")
    mustard2 = clay("mustard2", "#E3AE52")
    ochre = clay("ochre", "#C98A34")
    olive = clay("olive", "#76873A")
    olive2 = clay("olive2", "#869847")
    floor_a = clay("floor_a", "#3F7C7A", rough=0.6)
    floor_b = clay("floor_b", "#4B8A84", rough=0.6)
    floor_c = clay("floor_c", "#367069", rough=0.6)
    choc = clay("choc", "#6A4129", rough=0.6)
    choc2 = clay("choc2", "#7B4E31", rough=0.6)
    cream = clay("cream", "#EEDDB8", rough=0.5)
    brown_dark = clay("brown_dark", "#4A2C1D", rough=0.5)
    red = clay("clay_red", "#C9302A", rough=0.45, sss=0.4, emit="#C9302A", strength=0.15)
    leaf = clay("leaf", "#8A5536", rough=0.55)
    green = clay("exit_green", "#2E9E57", rough=0.45, emit="#2E9E57", strength=0.6)
    plum = clay("plum", "#5B3A5E", rough=0.4)

    # floor: chunky rounded clay tiles (top at z = 0, seams 2 cm)
    n = 0
    for i in range(9):
        for j in range(11):
            x0, y0 = -W / 2 + i * (W / 9), j * (D / 11)
            c = (x0 + W / 18 + rng.uniform(-0.008, 0.008), y0 + D / 22 + rng.uniform(-0.008, 0.008), -0.06 + rng.uniform(-0.006, 0.006))
            blob(f"tile_{n}", c, (W / 9 - 0.035, D / 11 - 0.035, 0.12), rng.choice([floor_a, floor_b, floor_c]), r=0.05,
                 rot=(rng.uniform(-0.006, 0.006), rng.uniform(-0.006, 0.006), rng.uniform(-0.014, 0.014)), lumpy=0.02)
            n += 1
    cc.box("floor_under", (0, D / 2, -0.15), (W + 1, D + 1, 0.1), brown_dark)

    # walls: one dark backing shell (so seams read dark) + lumpy mustard panels + olive wainscot panels (proud 2 cm)
    door_holes = [(x - OPEN / 2, x + OPEN / 2, 0.0, OPEN) for x in DOORS]
    win_holes = [(y0, y1, 1.0, 2.8) for y0, y1 in EAST_WINDOWS]
    walls = {"N": ("y", D, 1, (-W / 2, W / 2), door_holes),
             "S": ("y", 0.0, -1, (-W / 2, W / 2), []),
             "E": ("x", W / 2, 1, (0, D), win_holes),
             "W": ("x", -W / 2, -1, (0, D), [])}
    for key, (plane, coord, out, ur, holes) in walls.items():
        cc.wall_with_holes(f"back_{key}", plane, coord + out * T, ur, (0, H), holes, brown_dark, outward=out, thickness=0.06)
        panel_wall(f"wall_{key}", plane, coord, out, ur, holes, mustard, 1.1, H, 0.0, mats=[mustard, mustard2, ochre])
        panel_wall(f"wains_{key}", plane, coord, out, ur, holes, olive, 0.0, 1.1, 0.02, seam=(1.0, 2.0), mats=[olive, olive2])
        sq = (1, 0.4, 1) if plane == "y" else (0.4, 1, 1)
        inner = coord - out * 0.02
        # skirting coil (proud <= 3 cm), pellet frieze on top of the wainscot (proud 2 cm), fat cornice coil above 3 m
        segs, start = [], ur[0]
        for h in sorted(holes):
            if h[2] <= 0.05:
                segs.append((start, h[0]))
                start = h[1]
        segs.append((start, ur[1]))
        for si, (a, b) in enumerate(segs):
            if b - a > 0.3:
                n = max(2, int((b - a) / 0.3))
                pts = [((a + (b - a) * t / n), inner, 0.06) if plane == "y" else (inner, a + (b - a) * t / n, 0.06) for t in range(n + 1)]
                coil(f"skirt_{key}{si}", pts, 0.07, choc, squash=sq)
        def pellet(p, i):
            sphere(f"pellet_{key}{i}", p, 0.055, cream if i % 2 else choc2,
                   scale=(1, 0.38, 1) if plane == "y" else (0.38, 1, 1))
        run_along_wall(plane, inner, out, ur, holes, 1.16, 0.26, pellet)
        n = int((ur[1] - ur[0]) / 0.3)
        pts = [((ur[0] + (ur[1] - ur[0]) * t / n), coord - out * 0.05, 3.3) if plane == "y" else (coord - out * 0.05, ur[0] + (ur[1] - ur[0]) * t / n, 3.3) for t in range(n + 1)]
        coil(f"cornice_{key}", pts, 0.12, choc)
    # chunky corner posts (rounded) hide the panel ends
    for x, y in ((-W / 2, 0), (W / 2, 0), (-W / 2, D), (W / 2, D)):
        clay_panel(f"corner_{x}_{y}", (x, y, H / 2), (0.34, 0.34, H + 0.1), choc, bevel=0.12)

    # ceiling: chocolate planks + chunky beams (above 3 m)
    sx0, sx1 = SKY[0] - SKY[2] / 2, SKY[0] + SKY[2] / 2
    sy0, sy1 = SKY[1] - SKY[2] / 2, SKY[1] + SKY[2] / 2
    for i in range(16):
        ya, yb = i * D / 16, (i + 1) * D / 16
        spans = [(-W / 2 - 0.2, W / 2 + 0.2)]
        if ya < sy1 and yb > sy0:
            spans = [(-W / 2 - 0.2, sx0), (sx1, W / 2 + 0.2)]
        for k, (a, b) in enumerate(spans):
            blob(f"plank_{i}_{k}", ((a + b) / 2, (ya + yb) / 2, H + 0.08), (b - a, D / 16 - 0.03, 0.16),
                 rng.choice([choc, choc2]), r=0.05, lumpy=0.02)
    # the planks are 0.625 m wide: rows that only partly overlap the hole are trimmed by a hole-shaped liner
    pw = D / 16
    gy0, gy1 = math.floor(sy0 / pw) * pw, math.ceil(sy1 / pw) * pw
    for k, (y0_, y1_) in enumerate(((gy0, sy0), (sy1, gy1))):
        if y1_ - y0_ > 0.01:
            blob(f"sky_liner{k}", (SKY[0], (y0_ + y1_) / 2, H + 0.08), (SKY[2] + 0.02, y1_ - y0_ + 0.02, 0.16),
                 rng.choice([choc, choc2]), r=0.04, lumpy=0.0)
    # rolled clay rim round the skylight + a warm glowing "sky" card above it
    rim = [(sx0, sy0, H - 0.02), (sx1, sy0, H - 0.02), (sx1, sy1, H - 0.02), (sx0, sy1, H - 0.02), (sx0, sy0, H - 0.02)]
    dense = []
    for a, b in zip(rim, rim[1:]):
        for t in range(6):
            dense.append(tuple(a[q] + (b[q] - a[q]) * t / 6 for q in range(3)))
    dense.append(rim[0])
    coil("sky_rim", dense, 0.07, cream, jitter=0.01)
    cc.box("sky_card", (SKY[0], SKY[1], H + 0.9), (SKY[2] + 0.6, SKY[2] + 0.6, 0.02), glow("skycard", "#FFE6B0", 4.0))
    for x in (-2.7, 0.0, 2.7):
        blob(f"beam_{x}", (x, D / 2, H - 0.14), (0.32, D + 0.2, 0.3), brown_dark, r=0.1, wobble=0.004)

    # doors on the North wall
    plate_m = cream
    letters = brown_dark
    for x, name, sealed in ((-2.2, "H-1", True), (2.2, "H-2", False)):
        fw, frame = 0.2, (red if sealed else cream)
        r = 0.12
        pts = frame_pts("y", D - 0.01, x - OPEN / 2 - r, x + OPEN / 2 + r, OPEN + r)
        coil(f"frame_{name}", pts, r, frame, squash=(1, 0.33, 1), jitter=0.01)
        # name plate: cream clay tablet, raised chocolate letters, two clay "nails"
        pz = OPEN + fw + 0.32
        blob(f"plate_{name}", (x, D - 0.05, pz), (1.05, 0.06, 0.5), plate_m, r=0.03, wobble=0.02)
        clay_text(f"plate_t_{name}", name, (x, D - 0.09, pz - 0.02), 0.34, letters, rot=(math.pi / 2, 0, 0), depth=0.01, bevel=0.006)
        for s in (-1, 1):
            clay_cyl(f"nail_{name}{s}", (x + s * 0.44, D - 0.09, pz + 0.12), 0.025, 0.02, brown_dark, rot=(math.pi / 2, 0, 0), verts=16, bevel=0.008)
        if sealed:
            # sealed: three fat brown clay planks + clay cross-braces + a lumpy knob (clearly shut, no light)
            for i in range(3):
                blob(f"leaf_{name}{i}", (x - OPEN / 3 + i * OPEN / 3, D + 0.02, OPEN / 2), (OPEN / 3 - 0.02, 0.12, OPEN - 0.02), leaf, r=0.05, wobble=0.004)
            for zz in (0.55, 1.65):
                blob(f"brace_{name}{zz}", (x, D - 0.05, zz), (OPEN - 0.1, 0.06, 0.2), brown_dark, r=0.04, wobble=0.01)
            sphere(f"knob_{name}", (x + 0.75, D - 0.09, 1.05), 0.08, cream)
        else:
            # connected: a glowing membrane filling the opening, set slightly back, warm-white
            cc.box(f"membrane_{name}", (x, D + 0.04, OPEN / 2), (OPEN, 0.01, OPEN), glow("membrane", "#FFE7BE", 2.2))

    # East windows with chunky cream frames; outside: clay hills, cotton clouds, a clay sun
    for y0, y1 in EAST_WINDOWS:
        yc = (y0 + y1) / 2
        for s in (-1, 1):
            blob(f"wjamb_{yc}{s}", (W / 2, yc + s * ((y1 - y0) / 2 + 0.08), 1.9), (T + 0.06, 0.16, 2.12), cream, r=0.06)
        blob(f"wsill_{yc}", (W / 2 - 0.03, yc, 0.92), (T + 0.12, y1 - y0 + 0.34, 0.14), cream, r=0.06, wobble=0.01)
        blob(f"whead_{yc}", (W / 2, yc, 2.88), (T + 0.06, y1 - y0 + 0.34, 0.14), cream, r=0.06)
        blob(f"wmullion_{yc}", (W / 2 + 0.05, yc, 1.9), (0.08, 0.08, 1.85), cream, r=0.03)
    hill = clay("hill", "#5E9A45", rough=0.6)
    hill2 = clay("hill2", "#7DB052", rough=0.6)
    for i, (y, z, r, mat) in enumerate(((2.0, -3.0, 6.0, hill), (9.0, -4.0, 7.0, hill2), (5.5, -6.0, 8.0, hill))):
        sphere(f"hill{i}", (14 + i * 4, y, z), r, mat, scale=(1, 1.6, 0.8))
    cloud = clay("cloud", "#F4EEE6", rough=0.7, sss=0.6)
    for i, (y, z) in enumerate(((3.0, 7.0), (8.5, 6.0))):
        for k in range(4):
            sphere(f"cloud{i}_{k}", (16, y + k * 0.9 - 1.3, z + (0.4 if k in (1, 2) else 0)), 0.9 if k in (1, 2) else 0.65, cloud)
    sphere("clay_sun", (22, 6.0, 9.0), 1.6, clay("sunclay", "#F7C548", rough=0.5, emit="#F7C548", strength=2.0))
    cc.box("ground_out", (30, D / 2, -0.4), (40, 60, 0.4), hill2)

    # sky: flat painted backdrop colour (stop-motion cyclorama)
    w = bpy.context.scene.world
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs["Color"].default_value = hexc("#8EC3D8")
    w.node_tree.nodes["Background"].inputs["Strength"].default_value = 1.0

    # EXIT: green clay sign hanging from the beam + a cream/green clay floor mat (flush) below it
    ex = (2.6, 6.2)
    blob("exit_sign", (ex[0], ex[1], 3.05), (1.0, 0.1, 0.42), green, r=0.04, wobble=0.03)
    clay_text("exit_t", "EXIT", (ex[0], ex[1] - 0.07, 3.05), 0.26, cream, rot=(math.pi / 2, 0, 0), depth=0.01, bevel=0.007)
    for s in (-1, 1):
        clay_cyl(f"exit_rope{s}", (ex[0] + s * 0.4, ex[1], 3.45), 0.015, 0.6, brown_dark, verts=8, bevel=0.005)
    blob("exit_mat", (ex[0], ex[1], 0.008), (1.6, 1.1, 0.02), green, r=0.01)
    clay_text("exit_mat_t", "EXIT", (ex[0], ex[1] - 0.12, 0.024), 0.42, cream, rot=(0, 0, 0), depth=0.006, bevel=0.004)

    # light sensor: plum clay disc with a yellow clay eye
    clay_cyl("sensor", (SENSOR[0], SENSOR[1], 0.012), 0.32, 0.024, plum, bevel=0.012)
    clay_cyl("sensor_eye", (SENSOR[0], SENSOR[1], 0.026), 0.14, 0.01, clay("eye", "#F5C542", emit="#F5C542", strength=1.5), bevel=0.004)

    # sun shaft: through the skylight onto the sensor (exact cone volume + matching spot)
    tgt = Vector((SENSOR[0], SENSOR[1], 0.0))
    lamp_at = Vector((SKY[0], SKY[1], H + 0.6))
    d = (tgt - lamp_at).normalized()
    length = (tgt - lamp_at).length
    q = d.to_track_quat("-Z", "Y")
    r_floor = 0.42
    sp = bpy.data.lights.new("lamp_spot", "SPOT")
    sp.energy = 3400
    sp.color = hexc("#FFD9A0")[:3]
    sp.spot_size = 2 * math.atan(r_floor / length) + math.radians(0.5)
    sp.spot_blend = 0.08
    sp.shadow_soft_size = 0.0
    so = cc.link(bpy.data.objects.new("lamp_spot", sp))
    so.location = lamp_at - d * 0.0
    so.rotation_euler = q.to_euler()
    # cone volume (frustum from the shade mouth to the floor spot)
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=48, radius1=r_floor, radius2=0.36, depth=length - 0.62)
    me = bpy.data.meshes.new("beam")
    bm.to_mesh(me)
    bm.free()
    beam = cc.link(bpy.data.objects.new("beam", me))
    vm = bpy.data.materials.new("beam_vol")
    vm.use_nodes = True
    vnt = vm.node_tree
    vnt.nodes.remove(vnt.nodes["Principled BSDF"])
    v = vnt.nodes.new("ShaderNodeVolumePrincipled")
    v.inputs["Density"].default_value = 0.06
    v.inputs["Emission Color"].default_value = hexc("#FFD9A0")
    v.inputs["Emission Strength"].default_value = 0.45
    vnt.links.new(v.outputs["Volume"], vnt.nodes["Material Output"].inputs["Volume"])
    beam.data.materials.append(vm)
    beam.location = lamp_at + d * (0.62 + (length - 0.62) / 2)
    beam.rotation_euler = (-d).to_track_quat("Z", "Y").to_euler()

    # a little clay bird on the beam and a clay clock above the South-wall (decor above 3 m)
    sphere("bird_body", (0.0, 3.0, H - 0.2 + 0.18), 0.16, clay("bird", "#3A6FB0"), scale=(1.3, 1, 1))
    sphere("bird_head", (0.17, 3.0, H - 0.2 + 0.32), 0.09, clay("bird2", "#3A6FB0"))
    clay_cyl("bird_beak", (0.27, 3.0, H - 0.2 + 0.32), 0.03, 0.08, clay("beak", "#F2A23A"), rot=(0, math.pi / 2, 0), verts=12, bevel=0.01)

    # lights: warm key through the East windows (late sun), cool fill, warm bounce
    s = cc.sun(20, -80, 4.0, "#FFD3A0")    # from the east, traveling west
    s.data.angle = math.radians(2.0)
    a = bpy.data.lights.new("fill", "AREA")
    a.energy, a.shape, a.size, a.size_y = 70, "RECTANGLE", 6.0, 8.0
    a.color = hexc("#CFE2FF")[:3]
    ob = cc.link(bpy.data.objects.new("fill", a))
    ob.location = (0, D / 2, H - 0.45)
    # warm raking light along the North (door) wall from the West, so the clay relief reads
    rk = bpy.data.lights.new("rake", "AREA")
    rk.energy, rk.shape, rk.size, rk.size_y = 130, "RECTANGLE", 0.6, 2.4
    rk.color = hexc("#FFC27A")[:3]
    ro = cc.link(bpy.data.objects.new("rake", rk))
    ro.location = (-3.75, D - 0.5, 2.9)
    ro.rotation_euler = Vector((1.0, 0.25, -0.15)).to_track_quat("-Z", "Y").to_euler()
    for (x, y) in ((-2.5, 2.5), (2.5, 2.5)):
        pl = bpy.data.lights.new("warm", "POINT")
        pl.energy, pl.color, pl.shadow_soft_size = 60, hexc("#FFC98A")[:3], 0.6
        po = cc.link(bpy.data.objects.new("warm", pl))
        po.location = (x, y, 2.6)


def main():
    global FONT_OBJ
    sc = cc.reset()
    sc.cycles.volume_bounces = 1
    sc.view_settings.look = "AgX - Medium High Contrast"
    sc.view_settings.exposure = 0.35
    FONT_OBJ = bpy.data.fonts.load(FONT) if os.path.exists(FONT) else None
    build()
    if SHOT == 1:
        cc.camera((1.4, 0.7, 1.65), (-0.6, 9.0, 1.55), lens=16)
        focus = 8.2
    else:
        cc.camera((0.0, 5.0, 1.65), (0.0, 10.0, 2.0), lens=17)
        focus = 5.1
    cam = sc.camera.data
    cam.dof.use_dof = True
    cam.dof.focus_distance = focus
    cam.dof.aperture_fstop = 0.14
    cam.dof.aperture_blades = 7
    sc.render.filepath = OUT
    bpy.ops.render.render(write_still=True)


FONT_OBJ = None
main()
