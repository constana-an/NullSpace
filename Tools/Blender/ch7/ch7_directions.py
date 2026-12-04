"""Chapter 7 CONCEPT renders: five candidate art directions (Cycles; concept stage only, not the Unity pipeline).

The user asked for five directions, no archive. Each shot is first-person (eye 1.7 m) and contains the game's own
grammar so it can be judged as NULL SPACE, not as a pretty picture: 2.2 m square doors, Signal Red frames only on
reconfigurable doors, a lit membrane on a connected door, and one "impossible" view per shot.

  1 GLASSHOUSE  玻璃宫   cast-iron palm house, afternoon sun through the vault; outside, a second glasshouse lies on
                         its side in the mist.
  2 GARDEN      园林     whitewashed walls, grey tile copings, moon gate, lattice leak windows, bamboo shadows; the
                         moon gate frames the same courtyard again.
  3 STEPWELL    阶梯井   sandstone pit of zig-zag flights, arcaded gallery, sun from above; stairs that go both ways.
  4 COAST       白色海岸  whitewashed cubes down a cliff, blue domes, bougainvillea, noon sea; a door frame stands
                         alone on a terrace, its membrane shows a night sky.
  5 STATION     夜车站   tiled underground platform at night, strip lights, teal band; the opposite platform is this
                         one again (same sign, same red door).

Headless:  Blender -b --factory-startup -P Tools/Blender/ch7/ch7_directions.py -- <1-5> <out.png> [--preview]
Coordinates: x east, y north, z up, metres. Procedural materials only (no texture library on this machine).
"""
import math
import os
import random
import sys

import bmesh

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
import concept_common as cc  # noqa: E402
from concept_common import hexc  # noqa: E402
import bpy  # noqa: E402
from mathutils import Euler, Matrix, Vector  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
SHOT, OUT = int(argv[0]), argv[1]
cc.PREVIEW = "--preview" in argv
OPEN = 2.2
RED = "#C8322B"
NAVY = "#1F2A3C"
PEACH = "#F2B48C"
IVORY = "#F2EBDD"
rng = random.Random(7)


# ------------------------------------------------------------------------------------------------ mesh batching

class Batch:
    """Accumulates many boxes into one mesh object per material (thousands of steps / tiles / ribs stay fast)."""

    def __init__(self, name, material):
        self.name, self.material, self.bm = name, material, bmesh.new()

    def box(self, center, size, rot=None):
        geom = bmesh.ops.create_cube(self.bm, size=1.0)
        vs = geom["verts"]
        m = Matrix.Diagonal((*size, 1.0))
        if rot is not None:
            m = Euler(rot).to_matrix().to_4x4() @ m
        bmesh.ops.transform(self.bm, matrix=Matrix.Translation(Vector(center)) @ m, verts=vs)
        return self

    def done(self, smooth=False):
        me = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(me)
        self.bm.free()
        if smooth:
            for p in me.polygons:
                p.use_smooth = True
        ob = cc.link(bpy.data.objects.new(self.name, me))
        ob.data.materials.append(self.material)
        return ob


def box(name, center, size, mat, rot=None, bevel=0.0):
    return cc.box(name, center, size, mat, rot=rot, bevel=bevel)


def blob(name, center, radius, mat, squash=(1, 1, 1), rough=0.35, subdiv=3, seed=0):
    """Displaced icosphere: rocks, foliage clumps, bougainvillea."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=radius)
    r = random.Random(seed)
    off = Vector((r.random() * 50, r.random() * 50, r.random() * 50))
    from mathutils import noise
    for v in bm.verts:
        n = noise.noise(v.co * (2.2 / max(radius, 0.1)) + off)
        v.co *= 1 + rough * n
        v.co.x *= squash[0]
        v.co.y *= squash[1]
        v.co.z *= squash[2]
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    ob = cc.link(bpy.data.objects.new(name, me))
    ob.data.materials.append(mat)
    ob.location = Vector(center)
    return ob


# ------------------------------------------------------------------------------------------------ materials

def _coord(nt, scale=1.0):
    tc = nt.nodes.new("ShaderNodeTexCoord")
    mp = nt.nodes.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (scale, scale, scale)
    nt.links.new(tc.outputs["Object"], mp.inputs["Vector"])
    return mp.outputs["Vector"]


def plaster(name, color, var="#000000", var_amt=0.08, scale=3.0, rough=0.85, bump=0.15):
    """Noise-varied matte plaster / stone with a little bump (reads as hand-finished, not CG flat)."""
    m, nt, b = cc.principled(name)
    v = _coord(nt)
    nz = nt.nodes.new("ShaderNodeTexNoise")
    nz.inputs["Scale"].default_value = scale
    nz.inputs["Detail"].default_value = 8
    nt.links.new(v, nz.inputs["Vector"])
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    a_in = [i for i in mix.inputs if i.name == "A" and i.type == "RGBA"][0]
    b_in = [i for i in mix.inputs if i.name == "B" and i.type == "RGBA"][0]
    out = [o for o in mix.outputs if o.name == "Result" and o.type == "RGBA"][0]
    a_in.default_value = hexc(color)
    b_in.default_value = hexc(var)
    mr = nt.nodes.new("ShaderNodeMapRange")
    mr.inputs["From Min"].default_value = 0.35
    mr.inputs["From Max"].default_value = 0.75
    mr.inputs["To Max"].default_value = var_amt
    nt.links.new(nz.outputs["Fac"], mr.inputs["Value"])
    nt.links.new(mr.outputs["Result"], mix.inputs["Factor"])
    nt.links.new(out, b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = rough
    if bump:
        bp = nt.nodes.new("ShaderNodeBump")
        bp.inputs["Strength"].default_value = bump
        nz2 = nt.nodes.new("ShaderNodeTexNoise")
        nz2.inputs["Scale"].default_value = scale * 12
        nt.links.new(v, nz2.inputs["Vector"])
        nt.links.new(nz2.outputs["Fac"], bp.inputs["Height"])
        nt.links.new(bp.outputs["Normal"], b.inputs["Normal"])
    return m


def tiles(name, plane, w, h, fill, mortar, mortar_w=0.04, fill2=None, rough=0.4, coat=0.0, offset=0.5):
    """Brick-texture tiling in object space on a plane (xy floor / xz wall facing y / yz wall facing x)."""
    m, nt, b = cc.principled(name)
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    com = nt.nodes.new("ShaderNodeCombineXYZ")
    nt.links.new(tc.outputs["Object"], sep.inputs[0])
    a, c = {"xy": ("X", "Y"), "xz": ("X", "Z"), "yz": ("Y", "Z")}[plane]
    nt.links.new(sep.outputs[a], com.inputs["X"])
    nt.links.new(sep.outputs[c], com.inputs["Y"])
    br = nt.nodes.new("ShaderNodeTexBrick")
    br.offset = offset
    br.inputs["Color1"].default_value = hexc(fill)
    br.inputs["Color2"].default_value = hexc(fill2 or fill)
    br.inputs["Mortar"].default_value = hexc(mortar)
    br.inputs["Scale"].default_value = 1.0
    br.inputs["Mortar Size"].default_value = mortar_w * min(w, h)
    br.inputs["Mortar Smooth"].default_value = 0.1
    br.inputs["Brick Width"].default_value = w
    br.inputs["Row Height"].default_value = h
    br.inputs["Bias"].default_value = 0.0
    nt.links.new(com.outputs[0], br.inputs["Vector"])
    nt.links.new(br.outputs["Color"], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = rough
    b.inputs["Coat Weight"].default_value = coat
    bp = nt.nodes.new("ShaderNodeBump")
    bp.inputs["Strength"].default_value = 0.25
    bp.invert = True
    nt.links.new(br.outputs["Fac"], bp.inputs["Height"])
    nt.links.new(bp.outputs["Normal"], b.inputs["Normal"])
    return m


def checker(name, s, c1, c2, rough=0.35, coat=0.3):
    m, nt, b = cc.principled(name)
    ck = nt.nodes.new("ShaderNodeTexChecker")
    ck.inputs["Scale"].default_value = 1.0
    ck.inputs["Color1"].default_value = hexc(c1)
    ck.inputs["Color2"].default_value = hexc(c2)
    nt.links.new(_coord(nt, 1.0 / s), ck.inputs["Vector"])
    nt.links.new(ck.outputs["Color"], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = rough
    b.inputs["Coat Weight"].default_value = coat
    return m


def leaves(name, color, var="#1E3A1A", sss=0.15):
    m = plaster(name, color, var=var, var_amt=0.5, scale=6, rough=0.6, bump=0.4)
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Subsurface Weight"].default_value = sss
    return m


def emit(name, color, strength):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.remove(nt.nodes["Principled BSDF"])
    e = nt.nodes.new("ShaderNodeEmission")
    e.inputs["Color"].default_value = hexc(color)
    e.inputs["Strength"].default_value = strength
    nt.links.new(e.outputs[0], nt.nodes["Material Output"].inputs["Surface"])
    return m


def volume_box(center, size, density, color="#FFF4E4", anis=0.4):
    m = bpy.data.materials.new("vol")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.remove(nt.nodes["Principled BSDF"])
    v = nt.nodes.new("ShaderNodeVolumePrincipled")
    v.inputs["Density"].default_value = density
    v.inputs["Color"].default_value = hexc(color)
    v.inputs["Anisotropy"].default_value = anis
    nt.links.new(v.outputs["Volume"], nt.nodes["Material Output"].inputs["Volume"])
    return box("haze", center, size, m)


def sky(top, horizon, below=None, strength=1.0, sun_glow=None):
    """Gradient sky by elevation (+ optional glow towards a direction)."""
    w = bpy.context.scene.world
    w.use_nodes = True
    nt = w.node_tree
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(tc.outputs["Generated"], sep.inputs[0])
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    el = ramp.color_ramp.elements
    el[0].position, el[0].color = 0.0, hexc(below or horizon)
    el[1].position, el[1].color = 1.0, hexc(top)
    mid = el.new(0.5)
    mid.color = hexc(horizon)
    hi = el.new(0.62)
    hi.color = hexc(top) if False else tuple((a * 0.5 + b * 0.5) for a, b in zip(hexc(top), hexc(horizon)))
    mr = nt.nodes.new("ShaderNodeMapRange")
    mr.inputs["From Min"].default_value = -1
    mr.inputs["From Max"].default_value = 1
    nt.links.new(sep.outputs["Z"], mr.inputs["Value"])
    nt.links.new(mr.outputs["Result"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], nt.nodes["Background"].inputs["Color"])
    nt.nodes["Background"].inputs["Strength"].default_value = strength


def area(name, center, size, energy, color, rot=(0, 0, 0)):
    l = bpy.data.lights.new(name, "AREA")
    l.shape = "RECTANGLE"
    l.size, l.size_y = size
    l.energy = energy
    l.color = hexc(color)[:3]
    ob = cc.link(bpy.data.objects.new(name, l))
    ob.location = Vector(center)
    ob.rotation_euler = Euler(rot)
    return ob


def point(name, center, energy, color, radius=0.1):
    l = bpy.data.lights.new(name, "POINT")
    l.energy = energy
    l.color = hexc(color)[:3]
    l.shadow_soft_size = radius
    ob = cc.link(bpy.data.objects.new(name, l))
    ob.location = Vector(center)
    return ob


# ------------------------------------------------------------------------------------------------ NULL SPACE door

def door(name, base, facing, frame_mat, membrane=None, depth=0.3, frame_w=0.16):
    """2.2 m square opening frame standing on `base` (sill centre), opening normal along x ('x') or y ('y').
    membrane: material for a lit (connected) membrane, or None for an open hole."""
    x, y, z = base
    h, w, f = OPEN, OPEN, frame_w
    if facing == "y":
        box(f"{name}_L", (x - w / 2 - f / 2, y, z + h / 2 + f / 2), (f, depth, h + f), frame_mat, bevel=0.01)
        box(f"{name}_R", (x + w / 2 + f / 2, y, z + h / 2 + f / 2), (f, depth, h + f), frame_mat, bevel=0.01)
        box(f"{name}_T", (x, y, z + h + f / 2), (w + 2 * f, depth, f), frame_mat, bevel=0.01)
        if membrane:
            box(f"{name}_M", (x, y, z + h / 2), (w, 0.02, h), membrane)
    else:
        box(f"{name}_L", (x, y - w / 2 - f / 2, z + h / 2 + f / 2), (depth, f, h + f), frame_mat, bevel=0.01)
        box(f"{name}_R", (x, y + w / 2 + f / 2, z + h / 2 + f / 2), (depth, f, h + f), frame_mat, bevel=0.01)
        box(f"{name}_T", (x, y, z + h + f / 2), (depth, w + 2 * f, f), frame_mat, bevel=0.01)
        if membrane:
            box(f"{name}_M", (x, y, z + h / 2), (0.02, w, h), membrane)


def membrane(name, top, bottom, strength=1.6):
    """Unlit membrane that shows 'the other side' as a soft vertical gradient (a stand-in for the through-view)."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.remove(nt.nodes["Principled BSDF"])
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(tc.outputs["Generated"], sep.inputs[0])
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].color = hexc(bottom)
    ramp.color_ramp.elements[1].color = hexc(top)
    nt.links.new(sep.outputs["Z"], ramp.inputs["Fac"])
    e = nt.nodes.new("ShaderNodeEmission")
    e.inputs["Strength"].default_value = strength
    nt.links.new(ramp.outputs["Color"], e.inputs["Color"])
    nt.links.new(e.outputs[0], nt.nodes["Material Output"].inputs["Surface"])
    return m


# ================================================================================================ 1 GLASSHOUSE

def arch_points(radius, cx, cz, segs, a0=0.0, a1=math.pi):
    return [(cx + radius * math.cos(a0 + (a1 - a0) * i / segs), cz + radius * math.sin(a0 + (a1 - a0) * i / segs))
            for i in range(segs + 1)]


def glasshouse(origin, length, width, wall_h, iron, glass, rot_z=0.0, tilt=None, name="GH", floor=None,
               interior=True):
    """A palm-house nave along local +y: iron ribs every 3 m on a semicircular vault over vertical side walls,
    longitudinal purlins, glazing. Built in local space, then the whole thing is placed (and optionally tilted)."""
    objs = []
    R = width / 2
    ribs = Batch(f"{name}_ribs", iron)
    pur = Batch(f"{name}_purlins", iron)
    gl = Batch(f"{name}_glass", glass)
    segs = 20
    pts = arch_points(R, 0.0, wall_h, segs)
    n_bays = int(length / 3)
    for k in range(n_bays + 1):
        y = -length / 2 + k * length / n_bays
        # side posts
        for sx in (-R, R):
            ribs.box((sx, y, wall_h / 2), (0.18, 0.12, wall_h))
        for i in range(segs):
            (x0, z0), (x1, z1) = pts[i], pts[i + 1]
            L = math.hypot(x1 - x0, z1 - z0)
            ang = math.atan2(z1 - z0, x1 - x0)
            ribs.box(((x0 + x1) / 2, y, (z0 + z1) / 2), (L + 0.02, 0.1, 0.16), rot=(0, -ang, 0))
    # purlins along the vault and the walls
    for i in range(0, segs + 1, 2):
        x, z = pts[i]
        pur.box((x, 0, z), (0.06, length, 0.06))
    for zz in (1.2, 2.6, 4.0):
        if zz < wall_h:
            for sx in (-R, R):
                pur.box((sx, 0, zz), (0.07, length, 0.07))
    # glazing: vault facets + side walls + end walls (end walls skipped where interior camera looks out? keep)
    for i in range(segs):
        (x0, z0), (x1, z1) = pts[i], pts[i + 1]
        L = math.hypot(x1 - x0, z1 - z0)
        ang = math.atan2(z1 - z0, x1 - x0)
        nx, nz = -(z1 - z0) / L, (x1 - x0) / L
        gl.box(((x0 + x1) / 2 + nx * 0.06, 0, (z0 + z1) / 2 + nz * 0.06), (L, length, 0.012), rot=(0, -ang, 0))
    for sx in (-R, R):
        gl.box((sx + math.copysign(0.06, sx), 0, wall_h / 2), (0.012, length, wall_h))
    objs += [ribs.done(), pur.done(), gl.done()]
    if floor:
        objs.append(box(f"{name}_floor", (0, 0, -0.05), (width, length, 0.1), floor))
    root = cc.link(bpy.data.objects.new(f"{name}_root", None))
    for o in objs:
        o.parent = root
    root.location = Vector(origin)
    root.rotation_euler = Euler(tilt or (0, 0, rot_z))
    return root


def palm(name, base, height, trunk_mat, leaf_mat, n=11, seed=0):
    r = random.Random(seed)
    lean = Vector(((r.random() - 0.5) * 0.25, (r.random() - 0.5) * 0.25, 1.0)).normalized()
    top = Vector(base) + lean * height
    t = cc.cyl(f"{name}_trunk", ((Vector(base) + top) / 2)[:], 0.17, height, trunk_mat, verts=12)
    t.rotation_euler = lean.to_track_quat("Z", "Y").to_euler()
    rb = Batch(f"{name}_rings", trunk_mat)
    for i in range(int(height / 0.35)):
        c = Vector(base) + lean * (0.35 * i + 0.2)
        rb.box(c[:], (0.42, 0.42, 0.07), rot=(0, 0, i * 0.7))
    rb.done()
    lb = Batch(f"{name}_fronds", leaf_mat)
    for k in range(n):
        a = 2 * math.pi * k / n + r.random() * 0.5
        L = 2.4 + r.random() * 1.3
        droop = 0.25 + r.random() * 0.5
        rise = 0.6 + r.random() * 0.4
        def at(t):
            return top + Vector((math.cos(a) * L * t, math.sin(a) * L * t, rise * t - (droop + rise) * t * t))
        for j in range(14):
            t0, t1 = j / 14, (j + 1) / 14
            c0, c1 = at(t0), at(t1)
            d = c1 - c0
            pitch = math.atan2(d.z, math.hypot(d.x, d.y))
            lb.box(((c0 + c1) / 2)[:], (d.length * 1.05, 0.04, 0.03), rot=(0, -pitch, a))
            ll = 0.75 * math.sin(math.pi * min(0.95, (t0 + 0.08))) + 0.12
            for sgn in (-1, 1):
                off = Vector((-math.sin(a), math.cos(a), 0)) * sgn * ll / 2
                lb.box(((c0 + c1) / 2 + off + Vector((0, 0, -0.12 * ll)))[:], (0.07, ll, 0.012),
                       rot=(sgn * -0.45, -pitch, a))
    lb.done()


def monstera(name, base, size, mat, seed=0):
    """A dome of big leaf cards: reads as dense tropical undergrowth."""
    r = random.Random(seed)
    lb = Batch(name, mat)
    for k in range(int(26 * size)):
        az = r.uniform(0, 2 * math.pi)
        el = r.uniform(0.1, 1.2)
        rad = size * r.uniform(0.4, 1.0)
        c = Vector(base) + Vector((math.cos(az) * math.cos(el) * rad, math.sin(az) * math.cos(el) * rad,
                                   math.sin(el) * rad * 0.8 + 0.1))
        w = r.uniform(0.35, 0.6) * size
        lb.box(c[:], (w, w * 0.8, 0.01), rot=(r.uniform(-0.5, 0.5), -el + r.uniform(-0.3, 0.3), az))
    lb.done()


def fern(name, base, size, mat, seed=0):
    r = random.Random(seed)
    lb = Batch(name, mat)
    for k in range(14):
        a = 2 * math.pi * k / 14 + r.random() * 0.3
        L = size * (0.7 + r.random() * 0.4)
        for j in range(4):
            t0, t1 = j / 4, (j + 1) / 4
            def at(t):
                return Vector(base) + Vector((math.cos(a) * L * t, math.sin(a) * L * t, 0.9 * L * t - 1.2 * L * t * t))
            c0, c1 = at(t0), at(t1)
            d = c1 - c0
            pitch = math.atan2(d.z, math.hypot(d.x, d.y))
            lb.box(((c0 + c1) / 2)[:], (d.length * 1.1, 0.18 * (1 - t0) + 0.04, 0.015), rot=(0, -pitch, a))
    lb.done()


def shot_glasshouse():
    iron = cc.flat("iron", "#ECE8DE", rough=0.4)           # white-painted cast iron
    iron_dark = cc.flat("iron_dark", "#26302B", rough=0.5)
    glass = cc.window_glass("glass", tint="#E9F2EC")
    floor = checker("encaustic", 0.42, "#B5603C", "#ECE1CA", rough=0.35)
    border = tiles("border", "xy", 0.3, 0.3, "#2D3A36", "#1A201E", mortar_w=0.06)
    soil = plaster("soil", "#33251A", var="#1E140C", var_amt=0.5, scale=8, bump=0.5)
    stone = plaster("kerb", "#C6BDAA", var="#7E7666", var_amt=0.25)
    trunk = plaster("trunk", "#7A6550", var="#3B2E22", var_amt=0.6, scale=14, bump=0.8)
    leaf = leaves("leaf", "#3F7A3A", var="#1C3A1C")
    leaf2 = leaves("leaf2", "#79A544", var="#2E4A1A")
    leaf3 = leaves("leaf3", "#2E5E46", var="#13301F")
    red = cc.flat("red", RED, rough=0.35, coat=0.4)
    L, Wd, wall = 30.0, 16.0, 5.0
    glasshouse((0, 0, 0), L, Wd, wall, iron, glass, name="Nave")
    box("aisle", (0, 0, -0.05), (4.4, L, 0.1), floor)
    for sx in (-1, 1):
        box(f"aisleB{sx}", (sx * 2.35, 0, -0.04), (0.3, L, 0.1), border)
        box(f"bed{sx}", (sx * 5.25, 0, 0.12), (5.5, L, 0.24), soil)
        box(f"kerb{sx}", (sx * 2.6, 0, 0.18), (0.2, L, 0.36), stone, bevel=0.02)
    for k in range(8):
        y = -13 + k * 3.6 + rng.random()
        for sx in (-1, 1):
            if rng.random() < 0.8:
                palm(f"palm{k}{sx}", (sx * (4.0 + rng.random() * 2.6), y, 0.24), 4.0 + rng.random() * 5.0,
                     trunk, rng.choice([leaf, leaf3]), seed=k * 7 + sx)
            for j in range(2):
                monstera(f"mon{k}{sx}{j}", (sx * (3.4 + rng.random() * 3.8), y + rng.uniform(-1.6, 1.6), 0.24),
                         rng.uniform(0.8, 1.4), rng.choice([leaf, leaf3, leaf2]), seed=k * 31 + j + sx * 5)
            for j in range(3):
                fern(f"fern{k}{sx}{j}", (sx * (2.9 + rng.random() * 4.8), y + rng.uniform(-1.8, 1.8), 0.24),
                     0.8 + rng.random() * 0.6, rng.choice([leaf2, leaf]), seed=k * 41 + j + sx)
    for k in range(4):
        y = -9 + k * 6
        cc.cyl(f"chain{k}", (0, y, 8.6), 0.01, 3.2, iron_dark)
        monstera(f"basket{k}", (0, y, 6.6), 0.6, leaf2, seed=90 + k)
        cc.cyl(f"pot{k}", (0, y, 6.85), 0.35, 0.3, iron_dark)
    # end wall: iron screen with the red reconfigurable door (connected: the membrane shows warm misty light)
    endy = L / 2 - 0.2
    scr = Batch("endscreen", iron)
    for x in [-8 + i * 1.0 for i in range(17)]:
        if abs(x) > 1.4:
            scr.box((x, endy, 6), (0.06, 0.08, 12))
    for z in (2.6, 4.2, 6.0, 8.0, 10.0):
        scr.box((0, endy, z), (16, 0.08, 0.06))
    scr.done()
    door("RedDoor", (0, endy - 0.1, 0.0), "y", red, membrane("mem_gh", "#FFE9C8", "#E2A26E", strength=1.2),
         frame_w=0.2)
    # outside, right: a second glasshouse lying on its side (its floor is a wall) — the impossible view
    glasshouse((19, 6, 8.2), 26, 14, 4.5, iron, glass, tilt=(0, math.radians(90), math.radians(-8)),
               name="Sideways", floor=floor)
    glasshouse((-36, 30, 0), 34, 14, 4.5, iron, glass, rot_z=math.radians(70), name="Far")
    box("ground", (0, 0, -0.2), (400, 400, 0.2), plaster("lawn", "#5D7A4A", var="#3E5634", var_amt=0.4, scale=0.3))
    sky("#8FB2C9", "#F3E4C6", below="#D8CDB4", strength=0.9)
    cc.sun(34, 252, 7.0, "#FFDDB0")
    volume_box((0, 0, 6), (Wd - 0.4, L - 0.4, 12), 0.007, color="#FFF2DD", anis=0.65)
    volume_box((0, 30, 10), (220, 120, 40), 0.0015, color="#F4EAD8", anis=0.2)
    cc.camera((-0.6, -8.0, 1.7), (0.5, 12.0, 3.6), lens=21)


# ================================================================================================ 2 GARDEN

def tile_roof_wall(name, x0, x1, y, h, thick, plaster_mat, tile_mat, ridge_mat, axis="x"):
    """Whitewashed wall with a grey-tile coping (two pitched slabs + ridge)."""
    L = x1 - x0
    c = (x0 + x1) / 2
    if axis == "x":
        box(f"{name}_wall", (c, y, h / 2), (L, thick, h), plaster_mat)
        for s in (-1, 1):
            box(f"{name}_slope{s}", (c, y + s * 0.28, h + 0.12), (L + 0.3, 0.62, 0.07), tile_mat, rot=(s * -0.42, 0, 0))
        box(f"{name}_ridge", (c, y, h + 0.26), (L + 0.36, 0.16, 0.12), ridge_mat)
    else:
        box(f"{name}_wall", (y, c, h / 2), (thick, L, h), plaster_mat)
        for s in (-1, 1):
            box(f"{name}_slope{s}", (y + s * 0.28, c, h + 0.12), (0.62, L + 0.3, 0.07), tile_mat, rot=(0, s * 0.42, 0))
        box(f"{name}_ridge", (y, c, h + 0.26), (0.16, L + 0.36, 0.12), ridge_mat)


def cut(target, cutter):
    mod = target.modifiers.new("cut", "BOOLEAN")
    mod.operation = "DIFFERENCE"
    mod.object = cutter
    mod.solver = "EXACT"
    cutter.hide_render = True
    cutter.display_type = "WIRE"
    return mod


def bamboo(name, base, n, stem_mat, leaf_mat, seed=0):
    r = random.Random(seed)
    sb = Batch(f"{name}_stems", stem_mat)
    lb = Batch(f"{name}_leaves", leaf_mat)
    for i in range(n):
        p = Vector(base) + Vector((r.uniform(-0.9, 0.9), r.uniform(-0.35, 0.35), 0))
        h = r.uniform(3.8, 6.2)
        tilt = Vector((r.uniform(-0.08, 0.08), r.uniform(-0.05, 0.05), 1)).normalized()
        for k in range(int(h / 0.45)):
            c = p + tilt * (0.45 * k + 0.22)
            sb.box(c[:], (0.05, 0.05, 0.44), rot=(-tilt.y, tilt.x, 0))
        for k in range(int(h * 14)):
            z = r.uniform(h * 0.4, h)
            c = p + tilt * z + Vector((r.uniform(-0.6, 0.6), r.uniform(-0.25, 0.25), r.uniform(-0.1, 0.1)))
            lb.box(c[:], (0.42, 0.07, 0.008), rot=(r.uniform(-0.3, 0.3), r.uniform(-0.6, 0.2), r.uniform(0, 6.28)))
    sb.done()
    lb.done()


def tree(name, base, h, trunk_mat, canopy_mats, spread=2.6, seed=0):
    r = random.Random(seed)
    cc.cyl(f"{name}_trunk", (base[0], base[1], base[2] + h * 0.4), 0.2, h * 0.8, trunk_mat, verts=12)
    bb = Batch(f"{name}_branches", trunk_mat)
    for i in range(7):
        a = r.uniform(0, 6.28)
        z = base[2] + h * r.uniform(0.45, 0.8)
        L = r.uniform(1.0, spread)
        c = Vector(base) + Vector((math.cos(a) * L / 2, math.sin(a) * L / 2, z - base[2] + L * 0.25))
        bb.box(c[:], (L, 0.08, 0.08), rot=(0, -0.45, a))
    bb.done()
    for m_i, mat in enumerate(canopy_mats):
        lb = Batch(f"{name}_leaves{m_i}", mat)
        for i in range(2600):
            az, el = r.uniform(0, 6.28), r.uniform(-0.3, 1.3)
            rad = spread * (r.random() ** 0.4)
            c = Vector((base[0] + math.cos(az) * math.cos(el) * rad, base[1] + math.sin(az) * math.cos(el) * rad,
                        base[2] + h * 0.78 + math.sin(el) * rad * 0.7))
            lb.box(c[:], (0.13, 0.11, 0.006), rot=(r.uniform(0, 6.28), r.uniform(0, 6.28), r.uniform(0, 6.28)))
        lb.done()


def lattice_window(name, center, size, plane, mat, wall):
    """Square leak window (漏窗): cut the hole, then a dark-tile lattice of diagonal bars."""
    x, y, z = center
    s = size
    cutter = box(f"{name}_cut", center, (s, 1.0, s) if plane == "y" else (1.0, s, s), mat)
    cut(wall, cutter)
    lb = Batch(f"{name}_lat", mat)
    n = 6
    for i in range(-n, n + 1):
        off = i * s / n
        for sgn in (1, -1):
            L = s * 1.414 - abs(off) * 1.414
            if L <= 0.05:
                continue
            if plane == "y":
                lb.box((x + off / 2, y, z + sgn * off / 2 * 0 ), (L, 0.06, 0.04), rot=(0, sgn * math.pi / 4, 0))
            else:
                lb.box((x, y + off / 2, z), (0.06, L, 0.04), rot=(sgn * math.pi / 4, 0, 0))
    lb.done()
    # frame
    fm = Batch(f"{name}_frame", mat)
    t = 0.09
    if plane == "y":
        fm.box((x, y, z + s / 2), (s + t, 0.3, t)).box((x, y, z - s / 2), (s + t, 0.3, t))
        fm.box((x - s / 2, y, z), (t, 0.3, s)).box((x + s / 2, y, z), (t, 0.3, s))
    else:
        fm.box((x, y, z + s / 2), (0.3, s + t, t)).box((x, y, z - s / 2), (0.3, s + t, t))
        fm.box((x, y - s / 2, z), (0.3, t, s)).box((x, y + s / 2, z), (0.3, t, s))
    fm.done()


def courtyard(oy, plaster_mat, tile_mat, ridge, paving, rock, leafs, trunk, stem, bleaf, red, wood, with_door=True,
              seed=0):
    """One courtyard (14 x 14) whose north wall has a moon gate. oy = y of its south edge."""
    H = 4.2
    # north wall with moon gate
    n_wall = box(f"N{oy}", (0, oy + 14, H / 2), (16, 0.4, H), plaster_mat)
    gate = cc.cyl(f"gate{oy}", (0, oy + 14, 1.45), 1.45, 1.0, plaster_mat, rot=(math.pi / 2, 0, 0), verts=96)
    cut(n_wall, gate)
    for s in (-1, 1):
        box(f"Ncap{oy}{s}", (0, oy + 14 + s * 0.28, H + 0.12), (16.3, 0.62, 0.07), tile_mat, rot=(s * -0.42, 0, 0))
    box(f"Nridge{oy}", (0, oy + 14, H + 0.26), (16.4, 0.16, 0.12), ridge)
    ring = bpy.data.objects.new(f"gatering{oy}", None)
    # grey-brick ring round the moon gate
    rb = Batch(f"gate_ring{oy}", ridge)
    for i in range(64):
        a = 2 * math.pi * i / 64
        rb.box((math.cos(a) * 1.5, oy + 14, 1.45 + math.sin(a) * 1.5), (0.16, 0.46, 0.12), rot=(0, -a, 0))
    rb.done()
    # leak windows in the north wall
    for k, x in enumerate((-5.2, 5.2)):
        if k == 0 or not with_door:
            lattice_window(f"leak{oy}{k}", (x, oy + 14, 1.9), 1.1, "y", ridge, n_wall)
    if with_door:
        dc = box(f"Ncut{oy}", (4.6, oy + 14, OPEN / 2), (OPEN, 1.0, OPEN), plaster_mat)
        cut(n_wall, dc)
        door(f"Ndoor{oy}", (4.6, oy + 13.78, 0), "y", red, membrane(f"mem_gd{oy}", "#F2C46A", "#8A6A52", 1.1))
    # stone plinth along the walls
    box(f"plinthN{oy}", (0, oy + 13.78, 0.2), (16, 0.08, 0.4), ridge)
    # east wall (with the red reconfigurable door) and west corridor
    e_wall = box(f"E{oy}", (7.8, oy + 7, H / 2), (0.4, 14, H), plaster_mat)
    for s in (-1, 1):
        box(f"Ecap{oy}{s}", (7.8 + s * 0.28, oy + 7, H + 0.12), (0.62, 14.3, 0.07), tile_mat, rot=(0, s * 0.42, 0))
    box(f"Eridge{oy}", (7.8, oy + 7, H + 0.26), (0.16, 14.4, 0.12), ridge)
    lattice_window(f"leakE{oy}", (7.8, oy + 3.5, 1.9), 1.1, "x", ridge, e_wall)
    # west covered corridor: lacquered columns, tile roof, bench rail
    for k in range(6):
        y = oy + 1 + k * 2.4
        cc.cyl(f"col{oy}{k}", (-5.6, y, 1.4), 0.11, 2.8, wood)
        cc.cyl(f"colw{oy}{k}", (-7.6, y, 1.4), 0.11, 2.8, wood)
    box(f"corr_roof{oy}", (-6.4, oy + 7, 3.05), (3.2, 14.6, 0.08), tile_mat, rot=(0, -0.28, 0))
    box(f"corr_beam{oy}", (-5.6, oy + 7, 2.78), (0.2, 14.4, 0.2), wood)
    box(f"bench{oy}", (-5.6, oy + 7, 0.5), (0.45, 14.2, 0.08), wood)
    box(f"benchbase{oy}", (-5.6, oy + 7, 0.25), (0.25, 14.2, 0.5), plaster_mat)
    box(f"Wwall{oy}", (-7.9, oy + 7, H / 2), (0.4, 14, H), plaster_mat)
    box(f"corr_floor{oy}", (-6.6, oy + 7, 0.08), (2.6, 14, 0.16), ridge)
    # paving + plants + rocks
    box(f"pave{oy}", (0, oy + 7, -0.05), (16, 14.4, 0.1), paving)
    bamboo(f"bam{oy}", (6.6, oy + 10.0, 0), 18, stem, bleaf, seed=seed + 1)
    for i in range(4):
        blob(f"rock{oy}{i}", (-3.6 + i * 0.6 + rng.uniform(-0.2, 0.2), oy + 12.4 + rng.uniform(-0.3, 0.3),
                               0.3 + rng.random() * 0.6), 0.35 + rng.random() * 0.3, rock,
             squash=(0.7, 0.6, 1.9), rough=0.7, seed=seed * 10 + i)
    box(f"bed{oy}", (-3.0, oy + 12.4, 0.15), (3.2, 1.6, 0.3), ridge)
    tree(f"ginkgo{oy}", (-3.4, oy + 11.0, 0), 7.5, trunk, leafs, spread=3.0, seed=seed + 3)
    cc.cyl(f"table{oy}", (1.6, oy + 6.5, 0.4), 0.55, 0.08, rock)
    cc.cyl(f"tleg{oy}", (1.6, oy + 6.5, 0.2), 0.22, 0.4, rock)
    for k in range(4):
        a = k * math.pi / 2 + 0.4
        cc.cyl(f"stool{oy}{k}", (1.6 + math.cos(a) * 0.95, oy + 6.5 + math.sin(a) * 0.95, 0.22), 0.18, 0.44, rock)
    for k, x in enumerate((-1.2, 0.0)):
        box(f"stand{oy}{k}", (x, oy + 13.5, 0.35), (0.5, 0.5, 0.7), ridge)
        cc.cyl(f"pot{oy}{k}", (x, oy + 13.5, 0.8), 0.22, 0.2, cc.flat(f"potm{oy}{k}", "#5E7C8A", rough=0.3, coat=0.5))
        blob(f"bonsai{oy}{k}", (x, oy + 13.5, 1.15), 0.32, bleaf, squash=(1.4, 1, 0.6), rough=0.5, seed=k)


def shot_garden():
    plaster_mat = plaster("whitewash", "#EDEBE4", var="#B9B4A8", var_amt=0.22, scale=1.5, bump=0.08)
    tile_mat = tiles("rooftile", "xy", 0.22, 0.22, "#3E4246", "#2A2D30", mortar_w=0.15, offset=0.0, rough=0.7)
    ridge = plaster("greybrick", "#55595C", var="#2F3235", var_amt=0.35)
    paving = tiles("paving", "xy", 0.48, 0.24, "#8B8D88", "#5C5E5A", mortar_w=0.08, fill2="#7D807B", rough=0.8)
    rock = plaster("taihu", "#B9B6AA", var="#5E5C55", var_amt=0.6, scale=4, bump=0.9)
    trunk = plaster("bark", "#4A3A2C", var="#22190F", var_amt=0.5, scale=12, bump=0.6)
    gold = leaves("ginkgo", "#E3B23C", var="#9C6A12", sss=0.3)
    gold2 = leaves("ginkgo2", "#F0C95A", var="#B07A1C", sss=0.3)
    stem = cc.flat("bamboo", "#6E8A3E", rough=0.4)
    bleaf = leaves("bambooleaf", "#5D8A3A", var="#2E4A1C")
    red = cc.flat("lacquer", RED, rough=0.3, coat=0.5)
    wood = cc.flat("lacquer_dark", "#5A2420", rough=0.35, coat=0.3)
    courtyard(0, plaster_mat, tile_mat, ridge, paving, rock, [gold, gold2], trunk, stem, bleaf, red, wood, seed=1)
    courtyard(14.4, plaster_mat, tile_mat, ridge, paving, rock, [gold, gold2], trunk, stem, bleaf, red, wood, seed=1)
    courtyard(28.8, plaster_mat, tile_mat, ridge, paving, rock, [gold, gold2], trunk, stem, bleaf, red, wood, seed=1)
    box("ground", (0, 20, -0.15), (200, 200, 0.1), plaster("earth", "#6F6A5E"))
    sky("#9EB6CF", "#EDE6DA", below="#CFC8BA", strength=1.1)
    cc.sun(36, 30, 5.0, "#FFF0D8")
    volume_box((0, 20, 5), (40, 60, 12), 0.003, color="#FFF6E8")
    cc.camera((-1.4, 1.4, 1.7), (1.0, 16.0, 1.9), lens=22)


# ================================================================================================ 3 STEPWELL

def shot_stepwell():
    sand = plaster("sandstone", "#C98E5A", var="#8A5A34", var_amt=0.35, scale=2.0, bump=0.35)
    sand_l = plaster("sandstone_l", "#DDA978", var="#9A6A40", var_amt=0.3, scale=2.0, bump=0.35)
    water = cc.flat("well_water", "#2E5B4E", rough=0.05)
    red = cc.flat("red", RED, rough=0.35, coat=0.3)
    S = 28.0                 # pit width at the rim
    levels = 11
    lh = 1.6                 # one terrace = one storey of flights
    inset = 1.0              # each terrace steps 1 m inward
    step_h, step_d = 0.2, 0.28
    n_steps = int(lh / step_h)
    run = n_steps * step_d
    solid = Batch("terraces", sand)
    steps = Batch("flights", sand_l)
    for lv in range(levels):
        z = -lv * lh                       # top of terrace lv
        half = S / 2 - lv * inset          # inner edge of terrace lv
        outer = S / 2 + 6
        # solid ring band (N, E, W) from the inner edge out to the rim, one terrace tall
        th = lh
        solid.box((0, (half + outer) / 2, z - th / 2), (2 * outer, outer - half, th))
        solid.box(((half + outer) / 2, -S / 4, z - th / 2), (outer - half, S / 2 + 2 * half, th))
        solid.box((-(half + outer) / 2, -S / 4, z - th / 2), (outer - half, S / 2 + 2 * half, th))
        if lv == levels - 1:
            break
        # '^' flights on the riser face of terrace lv: they climb from terrace lv+1 (z - lh) up to z
        nh = half - inset
        span = 2 * nh - 2.0
        n_pairs = max(1, int(span / (2 * run + 0.8)))
        for side in ("N", "E", "W"):
            for p in range(n_pairs):
                u0 = -span / 2 + (p + 0.5) * span / n_pairs
                for sgn in (-1, 1):
                    for st in range(n_steps):
                        u = u0 + sgn * (run - st * step_d - step_d / 2)
                        top = z - lh + (st + 1) * step_h
                        d = 0.42                       # flight depth (out from the riser)
                        if side == "N":
                            steps.box((u, half - d / 2, top - step_h * (st + 1) / 2), (step_d, d, step_h * (st + 1)))
                        elif side == "E":
                            steps.box((half - d / 2, u, top - step_h * (st + 1) / 2), (d, step_d, step_h * (st + 1)))
                        else:
                            steps.box((-half + d / 2, u, top - step_h * (st + 1) / 2), (d, step_d, step_h * (st + 1)))
    solid.done()
    steps.done()
    bottom = -(levels - 1) * lh
    inner = S - 2 * (levels - 1) * inset
    box("pool", (0, 0, bottom - 0.6), (inner, inner, 0.1), water)
    # south side: a five-storey arcaded gallery (the camera stands in it)
    gal = Batch("gallery", sand_l)
    back = Batch("gallery_back", sand)
    y0 = -S / 2
    for st in range(5):
        z0 = -st * 3.6
        gal.box((0, y0 - 1.8, z0 - 0.15), (S + 12, 3.6, 0.3))
        for i in range(11):
            x = -S / 2 + i * S / 10
            gal.box((x, y0, z0 + 1.45), (0.5, 0.5, 2.9))
            gal.box((x, y0, z0 + 3.05), (0.85, 0.75, 0.3))
        gal.box((0, y0, z0 + 3.35), (S + 2, 0.8, 0.3))
        back.box((0, y0 - 3.7, z0 + 1.8), (S + 12, 0.3, 3.6))
    gal.done()
    back.done()
    # the red door: a connected 2.2 m door cut into the north riser, five terraces down
    lv = 5
    zt = -lv * lh - lh
    door("RedDoor", (0, S / 2 - lv * inset - 0.02 - 0.15, -(lv + 1) * lh), "y", red,
         membrane("mem_sw", "#BFE0F0", "#F6E2B8", 1.3), frame_w=0.22)
    # rim pavilions
    for i, x in enumerate((-9, 9)):
        for dx in (-1.3, 1.3):
            for dy in (-1.3, 1.3):
                cc.cyl(f"chh{i}{dx}{dy}", (x + dx, S / 2 + 3 + dy, 1.4), 0.15, 2.8, sand_l)
        box(f"chhroof{i}", (x, S / 2 + 3, 2.9), (3.4, 3.4, 0.25), sand)
        blob(f"dome{i}", (x, S / 2 + 3, 3.0), 1.35, sand_l, squash=(1, 1, 0.8), rough=0.02, subdiv=4)
    sky("#5F95D0", "#EFD9BC", below="#C99A6A", strength=0.9)
    cc.sun(48, 210, 8.0, "#FFE2BC")
    volume_box((0, 0, -9), (S, S, 20), 0.004, color="#FFE9CC", anis=0.6)
    cc.camera((1.6, y0 - 1.6, -3.6 * 1 + 1.7), (-1.0, 6.0, -9.0), lens=16)


# ================================================================================================ 4 COAST

def house(name, c, size, white, blue, dome=False, door_side="e", seed=0, wood=None):
    x, y, z = c
    sx, sy, sz = size
    r = random.Random(seed)
    box(name, (x, y, z + sz / 2), size, white, bevel=0.15)
    box(f"{name}_parapet", (x, y, z + sz + 0.1), (sx + 0.05, sy + 0.05, 0.2), white, bevel=0.07)
    if r.random() < 0.45:     # a smaller second storey set back
        ux, uy = sx * r.uniform(0.4, 0.6), sy * r.uniform(0.4, 0.7)
        box(f"{name}_up", (x - sx / 2 + ux / 2, y + r.uniform(-1, 1) * (sy - uy) / 2, z + sz + 1.2), (ux, uy, 2.4),
            white, bevel=0.15)
    if dome:
        cc.cyl(f"{name}_drum", (x, y, z + sz + 0.35), min(sx, sy) * 0.33, 0.7, white)
        blob(f"{name}_dome", (x, y, z + sz + 0.7), min(sx, sy) * 0.33, blue, squash=(1, 1, 0.95), rough=0.0, subdiv=4)
    if r.random() < 0.5:
        box(f"{name}_chim", (x + r.uniform(-1, 1), y + r.uniform(-1, 1), z + sz + 0.55), (0.45, 0.45, 0.9), white,
            bevel=0.08)
    if wood and r.random() < 0.3:   # roof pergola
        px, py = x + sx / 4, y
        for dx in (-0.9, 0.9):
            for dy in (-1.0, 1.0):
                box(f"{name}_pp{dx}{dy}", (px + dx, py + dy, z + sz + 1.1), (0.1, 0.1, 2.2), wood)
        for k in range(6):
            box(f"{name}_pb{k}", (px, py - 1.1 + k * 0.44, z + sz + 2.2), (2.1, 0.08, 0.08), wood)
    fx = x + sx / 2 + 0.02 if door_side == "e" else x - sx / 2 - 0.02
    box(f"{name}_door", (fx, y + r.uniform(-sy / 4, sy / 4), z + 1.0), (0.06, 0.95, 2.0), blue)
    for k in range(r.randint(1, 3)):
        box(f"{name}_win{k}", (fx, y + r.uniform(-sy / 2.6, sy / 2.6), z + r.choice((1.4, sz * 0.62))),
            (0.06, 0.6, 0.8), blue)


def shot_coast():
    white = plaster("lime", "#E9E5DC", var="#B9B1A2", var_amt=0.18, scale=2.5, bump=0.12)
    wood = plaster("pergola", "#7A5A3A", var="#4A3420", var_amt=0.4)
    blue = cc.flat("cyclades_blue", "#1F5FA8", rough=0.3, coat=0.4)
    sea = plaster("sea", "#1D5A86", var="#0B3152", var_amt=0.55, scale=0.08, rough=0.06, bump=0.5)
    rock = plaster("cliff", "#9A8670", var="#5E5040", var_amt=0.5, scale=0.6, bump=0.8)
    pink = leaves("bougainvillea", "#D63C8C", var="#7E1E52", sss=0.2)
    green = leaves("olive", "#7A8A50", var="#3A4526")
    red = cc.flat("red", RED, rough=0.35, coat=0.4)
    step_mat = plaster("lime_steps", "#EDE8DE", var="#B8B0A0", var_amt=0.2, scale=4)
    # the hillside: terraces step down to the west, 2.4 m each; the sea is 30 m below the camera roof
    for k in range(10):
        x = -k * 6.0
        z = -k * 2.4
        box(f"terrace{k}", (x, 0, z - 8), (6.2, 120, 16), white if k < 7 else rock, bevel=0.1)
    box("cliffface", (-64, 0, -26), (12, 120, 20), rock, bevel=0.5)
    box("sea", (-220, 0, -30), (300, 700, 0.2), sea)
    for k in range(8):
        x0 = -k * 6.0
        z0 = -k * 2.4
        y = -50.0
        while y < 50:
            w = rng.uniform(2.6, 4.6)
            lane = (abs(y + w / 2) < 1.6 and k >= 1) or (k == 0 and abs(y + w / 2) < 14)
            if not lane:
                house(f"h{k}_{y:.0f}", (x0 + rng.uniform(-1.2, 0.4), y + w / 2, z0),
                      (rng.uniform(2.8, 4.4), w, rng.uniform(2.4, 3.2)), white, blue,
                      dome=rng.random() < 0.08, seed=int(y * 10 + k), wood=wood)
                if rng.random() < 0.35:
                    blob(f"bg{k}{y:.0f}", (x0 - 2.6, y + w / 2 + rng.uniform(-1, 1), z0 + 1.6), rng.uniform(0.7, 1.2),
                         pink, squash=(0.6, 1.5, 1.1), rough=0.7, seed=int(y * 7 + k))
            y += w + rng.uniform(0.3, 1.2)
    # the church: a big blue dome on terrace 3
    house("church", (-18.0, 9.0, -7.2), (6.0, 6.0, 4.2), white, blue, dome=True, seed=3, wood=None)
    box("belfry", (-15.6, 5.8, -1.6), (1.4, 1.4, 3.2), white, bevel=0.06)
    # the stair lane down the hill
    st = Batch("stairs", step_mat)
    for k in range(1, 9):
        for s_ in range(12):
            st.box((-k * 6.0 + 3.0 - s_ * 0.5 - 0.25, 0.0, -k * 2.4 + 2.4 - (s_ + 1) * 0.2 + 0.1), (0.5, 3.0, 0.2))
    st.done()
    for i in range(5):
        blob(f"ol{i}", (-rng.uniform(30, 52), rng.uniform(-30, 30), -16 + rng.uniform(0, 3)), 1.6, green,
             squash=(1.2, 1.2, 0.8), rough=0.7, seed=40 + i)
    # the camera's roof terrace (on top of terrace -1) and the lone door: its membrane shows a night sky
    box("roof", (6.0, 0, 3.9), (6.2, 16, 0.2), white, bevel=0.05)
    box("roofhouse", (6.0, 0, -3.2), (6.0, 16, 14), white, bevel=0.1)
    for y in (-7.6, 7.6):
        box(f"parapet{y}", (6.0, y, 4.45), (6.2, 0.3, 0.9), white, bevel=0.08)
    box("parapet_w", (3.05, 5.4, 4.3), (0.3, 4.4, 0.6), white, bevel=0.08)
    box("bench", (4.6, 6.6, 4.25), (2.4, 0.5, 0.5), blue, bevel=0.05)
    for k in range(3):
        blob(f"rpot{k}", (3.5 + k * 0.1, 3.4 + k * 1.1, 4.45), 0.45, pink, squash=(1, 1, 0.9), rough=0.6, seed=60 + k)
        cc.cyl(f"rpotc{k}", (3.5 + k * 0.1, 3.4 + k * 1.1, 4.2), 0.3, 0.4, white)
    door("LoneDoor", (-8.8, 0.0, -2.4), "x", red, membrane("mem_coast", "#1B2452", "#3A3D78", 1.4), frame_w=0.2)
    for i in range(18):
        cc.cyl(f"star{i}", (-8.82, rng.uniform(-0.95, 0.95), -2.2 + rng.uniform(0.2, 1.9)), 0.03, 0.01,
               emit(f"st{i}", "#FFFFFF", 40.0), rot=(0, math.pi / 2, 0), verts=8)
    sky("#2A74C6", "#D3E8F6", below="#1D5A86", strength=1.15)
    cc.sun(40, 200, 5.0, "#FFF2DC")
    volume_box((-120, 0, -10), (260, 500, 40), 0.0012, color="#DDEEFF", anis=0.1)
    cc.camera((3.0, -0.4, 5.9), (-30.0, 1.0, -7.5), lens=26)


# ================================================================================================ 5 STATION

def platform(side, y0, white_tile, band, floor, edge, pillar, tube, red, sign_mat, text_mat, length=70):
    """One platform along x at y0 (side = +1: wall at +y)."""
    wall_y = y0 + side * 4.0
    box(f"pf{side}", (0, y0, -0.5), (length, 8.0, 1.0), floor)
    box(f"edge{side}", (0, y0 - side * 3.9, 0.005), (length, 0.25, 0.01), edge)
    box(f"wall{side}", (0, wall_y + side * 0.1, 3.0), (length, 0.2, 6.0), white_tile)
    box(f"band{side}", (0, wall_y - side * 0.0, 2.6), (length, 0.05, 0.42), band)
    # station sign panels on the band
    for k, x in enumerate((-22, 0, 22)):
        box(f"sign{side}{k}", (x, wall_y - side * 0.05, 2.6), (4.6, 0.04, 0.6), sign_mat)
        cc.text(f"txt{side}{k}", "第七站  STATION 07", (x, wall_y - side * 0.08, 2.6), 0.32, text_mat,
                rot=(math.pi / 2, 0, 0 if side > 0 else math.pi))
    # maintenance door: 2.2 m, red frame (reconfigurable), membrane lit = connected
    dx = 8.0
    door(f"maint{side}", (dx, wall_y - side * 0.15, 0.0), "y", red,
         membrane(f"mem_st{side}", "#FFD9A8", "#C98F5A", 1.4))
    # pillars and ceiling tubes
    for k in range(-6, 7):
        box(f"pil{side}{k}", (k * 5.5, y0 - side * 1.2, 2.5), (0.6, 0.6, 5.0), pillar, bevel=0.03)
        box(f"pilb{side}{k}", (k * 5.5, y0 - side * 1.2, 0.6), (0.64, 0.64, 1.2), band, bevel=0.02)
        box(f"tube{side}{k}", (k * 5.5 + 2.75, y0, 4.6), (3.6, 0.12, 0.06), tube if (k + side) % 4 else
            cc.flat("tube_off", "#5A5E62", rough=0.3))


def shot_station():
    white_tile = tiles("subway", "xz", 0.1, 0.05, "#E7E6DE", "#9C9A90", mortar_w=0.12, rough=0.15, coat=0.4)
    band = tiles("band", "xz", 0.1, 0.05, "#1E8C86", "#0E4A47", mortar_w=0.12, rough=0.15, coat=0.4)
    floor = tiles("terrazzo", "xy", 0.6, 0.6, "#9A968C", "#5E5B55", mortar_w=0.02, fill2="#8E8A80", rough=0.35, coat=0.2)
    edge = cc.flat("edge", "#E8C33A", rough=0.5)
    pillar = cc.flat("pillar", "#DAD7CC", rough=0.25, coat=0.3)
    tube = emit("tube", "#EAF4FF", 22.0)
    red = cc.flat("red", RED, rough=0.35, coat=0.4)
    sign = cc.flat("signpanel", NAVY, rough=0.4)
    txt = emit("signtext", "#F2EBDD", 3.0)
    ballast = plaster("ballast", "#3A3734", var="#1C1A18", var_amt=0.6, scale=20, bump=0.6)
    rail = cc.flat("rail", "#8E8F91", rough=0.25, metal=1.0)
    ceil = plaster("ceiling", "#2B2E31", var="#16181A", var_amt=0.4)
    # two platforms facing each other across the track: the far one is this one again
    platform(-1, -5.6, white_tile, band, floor, edge, pillar, tube, red, sign, txt)
    platform(+1, 5.6, white_tile, band, floor, edge, pillar, tube, red, sign, txt)
    box("trackbed", (0, 0, -1.4), (70, 3.4, 0.2), ballast)
    for y in (-0.72, 0.72):
        box(f"rail{y}", (0, y, -1.22), (70, 0.08, 0.16), rail)
    sl = Batch("sleepers", plaster("sleeper", "#4A4440"))
    for k in range(-58, 59):
        sl.box((k * 0.6, 0, -1.28), (0.22, 2.4, 0.12))
    sl.done()
    box("ceiling", (0, 0, 5.2), (70, 20, 0.2), ceil)
    # the far end: a tiled stair that goes up on the left and down on the right, both to the same landing
    st = Batch("endstairs", floor)
    for s in range(14):
        st.box((-30 - s * 0.32, -7.4, s * 0.18 + 0.09), (0.32, 2.4, 0.18))
        st.box((-30 - s * 0.32, 7.4, -s * 0.18 + 0.09 - 0.18), (0.32, 2.4, 0.18))
    st.done()
    box("endwall", (-35.5, 0, 2.5), (0.3, 20, 7.0), white_tile)
    # vending machine glow on the far platform
    box("vend", (-4.0, 9.2, 0.95), (1.0, 0.7, 1.9), cc.flat("vend", "#C8322B", rough=0.4))
    box("vendlight", (-4.0, 8.84, 1.2), (0.8, 0.02, 1.0), emit("vendl", "#FFE6C2", 6.0))
    # light
    for k in range(-6, 7):
        area(f"a{k}", (k * 5.5 + 2.75, 0, 4.9), (8.0, 9.0), 170 if k % 3 else 40, "#E6F0FF", rot=(math.pi, 0, 0))
    point("doorglow", (8.0, -9.2, 1.2), 120, "#FFB070", radius=0.8)
    point("doorglow2", (8.0, 9.2, 1.2), 120, "#FFB070", radius=0.8)
    sky("#05070A", "#0A0D12", strength=0.2)
    volume_box((0, 0, 2.2), (70, 19, 6.6), 0.004, color="#E8F2FF", anis=0.2)
    cc.camera((14.0, -6.8, 1.7), (-10.0, 1.6, 1.4), lens=20)


# ================================================================================================ main

SHOTS = {1: shot_glasshouse, 2: shot_garden, 3: shot_stepwell, 4: shot_coast, 5: shot_station}
sc = cc.reset()
sc.view_settings.look = "AgX - Base Contrast" if SHOT in (2, 4) else "AgX - Medium High Contrast"
sc.cycles.samples = 32 if cc.PREVIEW else 160
sc.cycles.max_bounces = 6
SHOTS[SHOT]()
if SHOT == 4:
    sc.view_settings.exposure = -0.35
sc.render.filepath = OUT
bpy.ops.render.render(write_still=True)
print("WROTE", OUT)
