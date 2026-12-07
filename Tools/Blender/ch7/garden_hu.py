"""Chapter 7 CONCEPT renders, direction 园林 (Chinese garden), signature moment「壶中天地」(the world inside a gourd).

Concept stage only (Cycles, not the Unity pipeline). Three first-person shots (eye 1.7 m), all in the game's grammar:
2.2 m square doors, dark frames on fixed doors, Signal Red frames on reconfigurable doors, lit membranes on connected
doors. Membranes are real through-views: the far side is rendered first from the camera moved by the door's rigid
mapping (scene-referred EXR) and mapped back onto the membrane in screen space, so the perspective is exact.

  1 LANE      巷口  a 4.4 m walled yard at the end of a dusk lane; its gate (plaque 壶中天地) opens on a whole lake garden
                    in afternoon sun.
  2 LAKE      湖上  on the zig-zag bridge in that garden, looking back: a lone wall by the water, and through its door
                    the narrow blue lane you came from.
  3 SEASONS   游廊  a covered gallery with four red doors; each opens on the same pavilion in a different season
                    (移步换景, the chapter's puzzle idea: the doors CONNECT to four times of year of one place).

Headless:  Blender -b --factory-startup -P Tools/Blender/ch7/garden_hu.py -- <1-3> <out.png> [--preview]
Coordinates: x east, y north, z up, metres. Regions sit far apart: garden x≈0, lane x≈1000, vignette x≈2000,
gallery x≈3000; every render hides the regions it should not see.
"""
import math
import os
import random
import sys
import tempfile

import bmesh

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
import concept_common as cc  # noqa: E402
from concept_common import hexc  # noqa: E402
import bpy  # noqa: E402
from mathutils import Euler, Matrix, Vector, noise  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
SHOT, OUT = int(argv[0]), argv[1]
cc.PREVIEW = "--preview" in argv
OPEN = 2.2
RED = "#C8322B"
rng = random.Random(11)
TMP = tempfile.mkdtemp(prefix="garden_hu_")


# ================================================================================================ helpers

class Batch:
    def __init__(self, name, material):
        self.name, self.material, self.bm = name, material, bmesh.new()

    def box(self, center, size, rot=None):
        geom = bmesh.ops.create_cube(self.bm, size=1.0)
        m = Matrix.Diagonal((*size, 1.0))
        if rot is not None:
            m = Euler(rot).to_matrix().to_4x4() @ m
        bmesh.ops.transform(self.bm, matrix=Matrix.Translation(Vector(center)) @ m, verts=geom["verts"])
        return self

    def done(self, smooth=False):
        me = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(me)
        self.bm.free()
        ob = cc.link(bpy.data.objects.new(self.name, me))
        ob.data.materials.append(self.material)
        return ob


box = cc.box
cyl = cc.cyl


def cone(name, center, r1, r2, depth, mat, segs=6, rot_z=0.0):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=segs, radius1=r1, radius2=r2, depth=depth)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = cc.link(bpy.data.objects.new(name, me))
    ob.data.materials.append(mat)
    ob.location = Vector(center)
    ob.rotation_euler = Euler((0, 0, rot_z))
    return ob


def blob(name, center, radius, mat, squash=(1, 1, 1), rough=0.35, subdiv=3, seed=0):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=radius)
    r = random.Random(seed)
    off = Vector((r.random() * 50, r.random() * 50, r.random() * 50))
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


def _coord(nt, scale=1.0):
    tc = nt.nodes.new("ShaderNodeTexCoord")
    mp = nt.nodes.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (scale, scale, scale)
    nt.links.new(tc.outputs["Object"], mp.inputs["Vector"])
    return mp.outputs["Vector"]


def plaster(name, color, var="#000000", var_amt=0.08, scale=3.0, rough=0.85, bump=0.15):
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
    m["_a"] = a_in.name  # marker: base colour lives in the mix A input
    return m


def set_plaster(m, color, var=None):
    for n in m.node_tree.nodes:
        if n.bl_idname == "ShaderNodeMix":
            ins = [i for i in n.inputs if i.type == "RGBA"]
            ins[0].default_value = hexc(color)
            if var:
                ins[1].default_value = hexc(var)


def tiles(name, plane, w, h, fill, mortar, mortar_w=0.04, fill2=None, rough=0.4, offset=0.5):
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
    br.inputs["Brick Width"].default_value = w
    br.inputs["Row Height"].default_value = h
    nt.links.new(com.outputs[0], br.inputs["Vector"])
    nt.links.new(br.outputs["Color"], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = rough
    bp = nt.nodes.new("ShaderNodeBump")
    bp.inputs["Strength"].default_value = 0.25
    bp.invert = True
    nt.links.new(br.outputs["Fac"], bp.inputs["Height"])
    nt.links.new(bp.outputs["Normal"], b.inputs["Normal"])
    return m


def leaves(name, color, var="#1E3A1A", sss=0.15):
    m = plaster(name, color, var=var, var_amt=0.5, scale=6, rough=0.6, bump=0.4)
    m.node_tree.nodes["Principled BSDF"].inputs["Subsurface Weight"].default_value = sss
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


def water(name, color="#1E3B3A", rough=0.04):
    m, nt, b = cc.principled(name)
    b.inputs["Base Color"].default_value = hexc(color)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Coat Weight"].default_value = 0.6
    v = _coord(nt, 1.0)
    nz = nt.nodes.new("ShaderNodeTexNoise")
    nz.inputs["Scale"].default_value = 0.8
    nz.inputs["Detail"].default_value = 4
    nt.links.new(v, nz.inputs["Vector"])
    bp = nt.nodes.new("ShaderNodeBump")
    bp.inputs["Strength"].default_value = 0.04
    nt.links.new(nz.outputs["Fac"], bp.inputs["Height"])
    nt.links.new(bp.outputs["Normal"], b.inputs["Normal"])
    return m


def volume_box(name, center, size, density, color="#FFF4E4", anis=0.3):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.remove(nt.nodes["Principled BSDF"])
    v = nt.nodes.new("ShaderNodeVolumePrincipled")
    v.inputs["Density"].default_value = density
    v.inputs["Color"].default_value = hexc(color)
    v.inputs["Anisotropy"].default_value = anis
    nt.links.new(v.outputs["Volume"], nt.nodes["Material Output"].inputs["Volume"])
    return box(name, center, size, m)


def set_sky(top, horizon, below=None, strength=1.0):
    w = bpy.context.scene.world
    w.use_nodes = True
    nt = w.node_tree
    for n in list(nt.nodes):
        if n.bl_idname not in ("ShaderNodeBackground", "ShaderNodeOutputWorld"):
            nt.nodes.remove(n)
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(tc.outputs["Generated"], sep.inputs[0])
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    el = ramp.color_ramp.elements
    el[0].position, el[0].color = 0.0, hexc(below or horizon)
    el[1].position, el[1].color = 1.0, hexc(top)
    mid = el.new(0.5)
    mid.color = hexc(horizon)
    hi = el.new(0.6)
    hi.color = tuple((a + b) / 2 for a, b in zip(hexc(top), hexc(horizon)))
    mr = nt.nodes.new("ShaderNodeMapRange")
    mr.inputs["From Min"].default_value = -1
    mr.inputs["From Max"].default_value = 1
    nt.links.new(sep.outputs["Z"], mr.inputs["Value"])
    nt.links.new(mr.outputs["Result"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], nt.nodes["Background"].inputs["Color"])
    nt.nodes["Background"].inputs["Strength"].default_value = strength


SUN = None


def set_sun(elev, azim, strength, color):
    global SUN
    if SUN is None:
        SUN = cc.sun(elev, azim, strength, color)
    SUN.data.energy = strength
    SUN.data.color = hexc(color)[:3]
    SUN.rotation_euler = Euler((math.radians(90 - elev), 0, math.radians(azim)), "XYZ")


def point(name, center, energy, color, radius=0.1):
    l = bpy.data.lights.new(name, "POINT")
    l.energy = energy
    l.color = hexc(color)[:3]
    l.shadow_soft_size = radius
    ob = cc.link(bpy.data.objects.new(name, l))
    ob.location = Vector(center)
    return ob


# ------------------------------------------------------------------------------------------------ regions

class Region:
    """Collects every object created inside the `with` block into its own collection (hide per render)."""
    all = {}

    def __init__(self, name):
        self.name = name
        self.col = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(self.col)
        Region.all[name] = self

    def __enter__(self):
        self.before = set(bpy.data.objects)
        return self

    def __exit__(self, *a):
        for ob in set(bpy.data.objects) - self.before:
            for c in list(ob.users_collection):
                c.objects.unlink(ob)
            self.col.objects.link(ob)

    def show(self, on):
        self.col.hide_render = not on


def only(*names):
    for n, r in Region.all.items():
        r.show(n in names)


# ------------------------------------------------------------------------------------------------ garden parts

def coping(name, c, length, y_or_x, h, axis, tile_mat, ridge_mat, snow=None):
    """Grey-tile wall coping (two pitched slabs + ridge) along x (axis='x', y_or_x = y) or y."""
    if axis == "x":
        for s in (-1, 1):
            box(f"{name}_s{s}", (c, y_or_x + s * 0.24, h + 0.1), (length + 0.3, 0.55, 0.06), tile_mat, rot=(s * -0.42, 0, 0))
        box(f"{name}_r", (c, y_or_x, h + 0.22), (length + 0.36, 0.14, 0.11), ridge_mat)
        if snow:
            box(f"{name}_snow", (c, y_or_x, h + 0.25), (length + 0.3, 0.7, 0.12), snow, bevel=0.04)
    else:
        for s in (-1, 1):
            box(f"{name}_s{s}", (y_or_x + s * 0.24, c, h + 0.1), (0.55, length + 0.3, 0.06), tile_mat, rot=(0, s * 0.42, 0))
        box(f"{name}_r", (y_or_x, c, h + 0.22), (0.14, length + 0.36, 0.11), ridge_mat)
        if snow:
            box(f"{name}_snow", (y_or_x, c, h + 0.25), (0.7, length + 0.3, 0.12), snow, bevel=0.04)


def wall_x(name, x0, x1, y, h, thick, mat, holes=()):
    """Wall along x at y with rectangular holes (u0, u1, v0, v1) in world x / z."""
    cc.wall_with_holes(name, "y", y - thick / 2, (x0, x1), (0, h), list(holes), mat, outward=1, thickness=thick)


def door_frame(name, x, y, mat, membrane=None, depth=0.36, f=0.16):
    """2.2 m square opening (sill centre (x, y, 0)), opening normal along y."""
    h = w = OPEN
    box(f"{name}_L", (x - w / 2 - f / 2, y, h / 2 + f / 2), (f, depth, h + f), mat, bevel=0.01)
    box(f"{name}_R", (x + w / 2 + f / 2, y, h / 2 + f / 2), (f, depth, h + f), mat, bevel=0.01)
    box(f"{name}_T", (x, y, h + f / 2), (w + 2 * f, depth, f), mat, bevel=0.01)
    box(f"{name}_sill", (x, y, 0.02), (w + 2 * f, depth + 0.1, 0.04), mat)
    if membrane:
        box(f"{name}_M", (x, y, h / 2), (w, 0.01, h), membrane)


def lattice(name, cx, y, cz, s, mat):
    """Square leak window lattice (漏窗) in a hole already left in a wall along x."""
    lb = Batch(f"{name}_lat", mat)
    n = 5
    for i in range(-n, n + 1):
        off = i * s / n
        for sgn in (1, -1):
            L = (s - abs(off)) * 1.414
            if L > 0.05:
                lb.box((cx + off / 2, y, cz + sgn * off / 2), (L, 0.05, 0.035), rot=(0, sgn * math.pi / 4, 0))
    t = 0.09
    lb.box((cx, y, cz + s / 2), (s + t, 0.32, t)).box((cx, y, cz - s / 2), (s + t, 0.32, t))
    lb.box((cx - s / 2, y, cz), (t, 0.32, s)).box((cx + s / 2, y, cz), (t, 0.32, s))
    lb.done()


def willow(name, base, h, trunk_mat, leaf_mat, seed=0):
    r = random.Random(seed)
    x, y, z = base
    lean = Vector((r.uniform(-0.25, 0.25), r.uniform(-0.25, 0.25), 1)).normalized()
    tb = Batch(f"{name}_trunk", trunk_mat)
    for k in range(int(h * 0.6 / 0.5)):
        c = Vector(base) + lean * (0.5 * k + 0.25)
        rad = 0.3 - 0.02 * k
        tb.box(c[:], (max(rad, 0.12), max(rad, 0.12), 0.52), rot=(-lean.y, lean.x, 0))
    top = Vector(base) + lean * h * 0.6
    lb = Batch(f"{name}_strands", leaf_mat)
    for i in range(14):
        a = r.uniform(0, 6.28)
        L = r.uniform(1.5, 3.2)
        e = top + Vector((math.cos(a) * L, math.sin(a) * L, L * 0.45))
        mid = (top + e) / 2
        tb.box(mid[:], (L * 1.05, 0.1, 0.1), rot=(0, -math.atan2(e.z - top.z, L), a))
        # hanging strands from along the branch
        for k in range(40):
            t = r.uniform(0.25, 1.0)
            p = top.lerp(e, t) + Vector((r.uniform(-0.6, 0.6), r.uniform(-0.6, 0.6), r.uniform(-0.2, 0.4)))
            sl = r.uniform(1.6, 4.2) * (0.6 + 0.4 * t)
            sl = min(sl, p.z - z - 0.4)
            if sl < 0.3:
                continue
            sway = Vector((r.uniform(-0.15, 0.15), r.uniform(-0.15, 0.15), 0))
            n_seg = max(2, int(sl / 0.35))
            for j in range(n_seg):
                t2 = (j + 0.5) / n_seg
                c = p + Vector((0, 0, -sl * t2)) + sway * t2 * t2
                lb.box(c[:], (0.035, 0.035, sl / n_seg + 0.02), rot=(r.uniform(-0.05, 0.05), 0, 0))
    tb.done()
    lb.done()


def tree(name, base, h, trunk_mat, canopy, spread=2.8, seed=0, n=2400):
    """Broadleaf tree; canopy = {key: material} built as separate leaf objects (seasons switch them)."""
    r = random.Random(seed)
    cyl(f"{name}_trunk", (base[0], base[1], base[2] + h * 0.35), 0.24, h * 0.7, trunk_mat, verts=12)
    bb = Batch(f"{name}_branches", trunk_mat)
    for i in range(16):
        a = r.uniform(0, 6.28)
        z = base[2] + h * r.uniform(0.4, 0.75)
        L = r.uniform(1.2, spread * 1.1)
        c = Vector(base) + Vector((math.cos(a) * L / 2, math.sin(a) * L / 2, z - base[2] + L * 0.3))
        bb.box(c[:], (L, 0.1 * (1.3 - L / spread / 2), 0.1), rot=(0, -0.55, a))
        for k in range(3):
            a2 = a + r.uniform(-0.7, 0.7)
            L2 = r.uniform(0.5, 1.2)
            c2 = Vector(base) + Vector((math.cos(a) * L * 0.9, math.sin(a) * L * 0.9, z - base[2] + L * 0.55))
            bb.box((c2 + Vector((math.cos(a2) * L2 / 2, math.sin(a2) * L2 / 2, L2 * 0.4)))[:], (L2, 0.04, 0.04),
                   rot=(0, -0.7, a2))
    bb.done()
    out = {}
    for key, (mat, size) in canopy.items():
        rr = random.Random(seed * 7 + 1)
        lb = Batch(f"{name}_{key}", mat)
        for i in range(n):
            az, el = rr.uniform(0, 6.28), rr.uniform(-0.35, 1.3)
            rad = spread * (rr.random() ** 0.35)
            c = Vector((base[0] + math.cos(az) * math.cos(el) * rad, base[1] + math.sin(az) * math.cos(el) * rad,
                        base[2] + h * 0.78 + math.sin(el) * rad * 0.65))
            lb.box(c[:], (size, size * 0.85, 0.006), rot=(rr.uniform(0, 6.28), rr.uniform(0, 6.28), rr.uniform(0, 6.28)))
        out[key] = lb.done()
    return out


def pavilion(name, c, r, col_mat, roof_mat, base_mat, wood_mat, snow=None):
    x, y, z = c
    cyl(f"{name}_base", (x, y, z + 0.25), r + 0.7, 0.5, base_mat, verts=6)
    cyl(f"{name}_step", (x, y, z + 0.08), r + 1.1, 0.16, base_mat, verts=6)
    zt = z + 0.5
    for i in range(6):
        a = i * math.pi / 3
        cyl(f"{name}_col{i}", (x + math.cos(a) * r, y + math.sin(a) * r, zt + 1.45), 0.12, 2.9, col_mat, verts=12)
        a2 = a + math.pi / 6
        side = r * math.cos(math.pi / 6) * 2 / math.sqrt(3)
        mx, my = x + math.cos(a2) * r * math.cos(math.pi / 6), y + math.sin(a2) * r * math.cos(math.pi / 6)
        box(f"{name}_beam{i}", (mx, my, zt + 2.85), (side + 0.1, 0.18, 0.26), col_mat, rot=(0, 0, a2 + math.pi / 2))
        box(f"{name}_seat{i}", (mx, my, zt + 0.48), (side, 0.36, 0.07), wood_mat, rot=(0, 0, a2 + math.pi / 2))
        box(f"{name}_lat{i}", (mx, my, zt + 2.55), (side - 0.25, 0.04, 0.3), wood_mat, rot=(0, 0, a2 + math.pi / 2))
    zr = zt + 3.0
    cone(f"{name}_eave", (x, y, zr + 0.18), r + 1.55, r + 0.55, 0.36, roof_mat, rot_z=0)
    cone(f"{name}_roof", (x, y, zr + 1.35), r + 0.65, 0.08, 2.0, roof_mat)
    cyl(f"{name}_fin", (x, y, zr + 2.5), 0.12, 0.5, wood_mat, verts=10)
    # upturned eave tips
    for i in range(6):
        a = i * math.pi / 3
        R = (r + 1.55) / math.cos(0) * 1.0
        box(f"{name}_tip{i}", (x + math.cos(a) * (R - 0.1), y + math.sin(a) * (R - 0.1), zr + 0.42),
            (0.9, 0.16, 0.1), roof_mat, rot=(0, -0.55, a))
    if snow:
        cone(f"{name}_snowroof", (x, y, zr + 1.42), r + 0.62, 0.05, 1.95, snow)
        cone(f"{name}_snoweave", (x, y, zr + 0.26), r + 1.5, r + 0.6, 0.3, snow)


def zigzag_bridge(name, pts, slab_mat, rail_mat):
    sb = Batch(f"{name}_slab", slab_mat)
    rb = Batch(f"{name}_rail", rail_mat)
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        dx, dy = x1 - x0, y1 - y0
        L = math.hypot(dx, dy)
        a = math.atan2(dy, dx)
        cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
        sb.box((cx, cy, 0.0), (L + 1.6, 1.7, 0.18), rot=(0, 0, a))
        nx, ny = -math.sin(a), math.cos(a)
        for s in (-1, 1):
            rb.box((cx + nx * 0.8 * s, cy + ny * 0.8 * s, 0.48), (L + 1.4, 0.12, 0.08), rot=(0, 0, a))
            n = int(L / 1.6) + 1
            for k in range(n + 1):
                t = k / n
                rb.box((x0 + dx * t + nx * 0.8 * s, y0 + dy * t + ny * 0.8 * s, 0.28), (0.14, 0.14, 0.46))
        for k in range(int(L / 4) + 1):
            t = (k + 0.5) / (int(L / 4) + 1)
            sb.box((x0 + dx * t, y0 + dy * t, -0.5), (0.5, 1.2, 0.9))
    sb.done()
    rb.done()


def hall(name, cx, cy, w, d, h, plaster_mat, roof_mat, ridge_mat, wood_mat, col_mat):
    """A garden hall: lacquered columns, lattice front, big hipped grey-tile roof."""
    box(f"{name}_plinth", (cx, cy, 0.3), (w + 1.2, d + 1.2, 0.6), ridge_mat)
    box(f"{name}_back", (cx, cy + d / 2 - 0.15, 0.6 + h / 2), (w, 0.3, h), plaster_mat)
    for s in (-1, 1):
        box(f"{name}_side{s}", (cx + s * (w / 2 - 0.15), cy, 0.6 + h / 2), (0.3, d, h), plaster_mat)
    n = 6
    for k in range(n + 1):
        x = cx - w / 2 + w * k / n
        cyl(f"{name}_c{k}", (x, cy - d / 2, 0.6 + h / 2), 0.14, h, col_mat, verts=12)
        if k < n:
            box(f"{name}_lat{k}", (x + w / n / 2, cy - d / 2 + 0.6, 0.6 + h * 0.55), (w / n - 0.3, 0.08, h * 0.8),
                wood_mat)
    zr = 0.6 + h
    box(f"{name}_r1", (cx, cy - d / 4 - 0.4, zr + 0.9), (w + 2.4, d / 2 + 2.0, 0.14), roof_mat, rot=(0.55, 0, 0))
    box(f"{name}_r2", (cx, cy + d / 4 + 0.4, zr + 0.9), (w + 2.4, d / 2 + 2.0, 0.14), roof_mat, rot=(-0.55, 0, 0))
    box(f"{name}_ridge", (cx, cy, zr + 1.95), (w + 2.2, 0.3, 0.4), ridge_mat)
    for s in (-1, 1):
        box(f"{name}_ridgeend{s}", (cx + s * (w / 2 + 1.0), cy, zr + 2.2), (0.3, 0.3, 0.7), ridge_mat,
            rot=(0, s * -0.3, 0))


def lane_house(name, x0, x1, y_face, depth, h, side, plaster_mat, roof_mat, ridge_mat, wood_mat, seed=0):
    """Whitewashed two-storey lane house, stepped horse-head gable walls (马头墙) at both ends.
    side = -1 if the house lies south of its face (face looks north), +1 if north (face looks south)."""
    r = random.Random(seed)
    cx = (x0 + x1) / 2
    cy = y_face + side * depth / 2
    w = x1 - x0
    box(f"{name}_body", (cx, cy, h / 2), (w, depth, h), plaster_mat)
    box(f"{name}_skirt", (cx, y_face - side * 0.02, 0.35), (w, 0.06, 0.7), ridge_mat)
    # pitched roof between the gables
    for s in (-1, 1):
        box(f"{name}_roof{s}", (cx, cy + s * depth / 4, h + depth / 4 * 0.5), (w - 0.4, depth / 2 + 0.6, 0.1),
            roof_mat, rot=(s * -0.45, 0, 0))
    # horse-head gables
    for gx in (x0 + 0.2, x1 - 0.2):
        steps = [(depth + 0.2, h + 0.9), (depth * 0.66, h + 1.7), (depth * 0.3, h + 2.4)]
        for k, (dd, top) in enumerate(steps):
            box(f"{name}_g{gx:.0f}_{k}", (gx, cy, top / 2), (0.4, dd, top), plaster_mat)
            box(f"{name}_gc{gx:.0f}_{k}", (gx, cy, top + 0.08), (0.62, dd + 0.15, 0.16), ridge_mat)
            box(f"{name}_gt{gx:.0f}_{k}", (gx, cy + dd / 2, top + 0.2), (0.3, 0.5, 0.18), ridge_mat,
                rot=(-0.4 * 0, 0, 0))
    # windows and a door on the lane face
    n = max(1, int(w / 2.6))
    for k in range(n):
        x = x0 + w * (k + 0.5) / n
        box(f"{name}_win{k}", (x, y_face - side * 0.03, 4.2), (1.1, 0.08, 1.0), wood_mat)
        box(f"{name}_winsill{k}", (x, y_face - side * 0.08, 3.65), (1.3, 0.16, 0.08), ridge_mat)
        if k % 2 == seed % 2:
            box(f"{name}_door{k}", (x, y_face - side * 0.03, 1.15), (1.2, 0.08, 2.3), wood_mat)
            box(f"{name}_lintel{k}", (x, y_face - side * 0.12, 2.45), (1.6, 0.24, 0.12), ridge_mat)
        else:
            box(f"{name}_win1{k}", (x, y_face - side * 0.03, 1.7), (0.9, 0.08, 0.8), wood_mat)


def lantern(name, c, red_mat, energy=40):
    x, y, z = c
    cyl(f"{name}_body", (x, y, z), 0.24, 0.42, red_mat, verts=16)
    for s_ in (-1, 1):
        cyl(f"{name}_cap{s_}", (x, y, z + s_ * 0.23), 0.14, 0.05, bpy.data.materials["darkwood"], verts=16)
    box(f"{name}_cord", (x, y, z + 0.5), (0.02, 0.02, 0.6), red_mat)
    point(f"{name}_light", (x, y, z), energy, "#FFB060", radius=0.2)


# ================================================================================================ build

def materials():
    M = {}
    M["white"] = plaster("whitewash", "#EDEBE4", var="#B4AFA3", var_amt=0.25, scale=1.4, bump=0.08)
    M["tile"] = tiles("rooftile", "xy", 0.22, 0.22, "#3E4246", "#26292C", mortar_w=0.15, offset=0.0, rough=0.7)
    M["grey"] = plaster("greybrick", "#55595C", var="#2F3235", var_amt=0.35)
    M["pave"] = tiles("paving", "xy", 0.5, 0.25, "#8E908A", "#5C5E5A", mortar_w=0.08, fill2="#80837E", rough=0.8)
    M["lanepave"] = tiles("lanepave", "xy", 0.9, 0.45, "#77797A", "#4A4C4D", mortar_w=0.05, fill2="#6A6D6E",
                          rough=0.22)
    M["warmwin"] = emit("warmwin", "#FFB36A", 2.2)
    M["rock"] = plaster("taihu", "#9C998E", var="#55534C", var_amt=0.6, scale=4, bump=0.9)
    M["bark"] = plaster("bark", "#4A3A2C", var="#22190F", var_amt=0.5, scale=12, bump=0.6)
    M["willow"] = leaves("willowleaf", "#9DBA5A", var="#5E7E2C", sss=0.35)
    M["green"] = leaves("green", "#4E7A34", var="#2A4A1C")
    M["gold"] = leaves("ginkgo", "#E3B23C", var="#9C6A12", sss=0.3)
    M["blossom"] = leaves("blossom", "#F2BFCB", var="#D98AA0", sss=0.35)
    M["lotus"] = leaves("lotus", "#5F8F3C", var="#3B5F22")
    M["lacquer"] = cc.flat("lacquer", "#7A2A22", rough=0.35, coat=0.4)
    M["red"] = cc.flat("signalred", RED, rough=0.3, coat=0.5)
    M["wood"] = cc.flat("darkwood", "#3A2A20", rough=0.5)
    M["frame"] = cc.flat("fixedframe", "#2A2522", rough=0.45)
    M["water"] = water("lake")
    M["hill1"] = plaster("hill1", "#7C8C86", var="#5A6A66", var_amt=0.4, scale=0.05, bump=0.0)
    M["hill2"] = plaster("hill2", "#9AA8A4", var="#7F8E8A", var_amt=0.4, scale=0.04, bump=0.0)
    M["grass"] = plaster("grass", "#6F8A45", var="#4A6230", var_amt=0.5, scale=2, bump=0.3)
    M["snow"] = plaster("snow", "#F4F6F8", var="#C9D3DE", var_amt=0.3, scale=2, rough=0.6, bump=0.15)
    M["shore"] = plaster("shore", "#6E6B63", var="#3E3C37", var_amt=0.5, scale=4, bump=0.6)
    M["gold_text"] = cc.flat("goldtext", "#D9B25A", rough=0.3, metal=0.8)
    return M


def build_garden(M):
    """The lake garden (x≈0). The arrival wall with door D_G stands at y = 0, opening facing +y."""
    with Region("G_gate"):
        wall_x("Gwall", -4.6, 4.6, 0.0, 3.4, 0.4, M["white"],
               holes=[(-OPEN / 2, OPEN / 2, 0, OPEN), (-3.4, -2.3, 1.05, 2.15), (2.3, 3.4, 1.05, 2.15)])
        lattice("Gleak_w", -2.85, 0.0, 1.6, 1.1, M["grey"])
        lattice("Gleak_e", 2.85, 0.0, 1.6, 1.1, M["grey"])
        coping("Gcop", 0, 9.2, 0.0, 3.4, "x", M["tile"], M["grey"])
        for s_ in (-1, 1):
            box(f"Gplinth{s_}", (s_ * 2.95, 0, 0.18), (3.3, 0.5, 0.36), M["grey"])
    with Region("G"):
        # terrace and shore
        box("terrace", (0, 0, -0.05), (40, 14, 0.1), M["pave"])
        box("lakebed", (0, 70, -1.6), (300, 130, 0.2), cc.flat("lakebed", "#1A2A26", rough=0.9))
        box("lake", (0, 75, -0.42), (320, 140, 0.02), M["water"])
        box("ground", (0, -40, -0.15), (320, 70, 0.1), M["grass"])
        for i in range(40):
            x = -40 + i * 2.1 + rng.uniform(-0.4, 0.4)
            blob(f"shore{i}", (x, 7.0 + rng.uniform(-0.3, 0.3), -0.25), 0.6 + rng.random() * 0.5, M["shore"],
                 squash=(1.4, 1.0, 0.6), rough=0.5, seed=100 + i)
        # rockery (假山) and trees behind the gate wall, well clear of the door's view line
        for i in range(9):
            blob(f"rockery{i}", (-14 + i * 3.4 + rng.uniform(-1, 1), -14 + rng.uniform(-2, 2), 1.0 + rng.random() * 1.5),
                 1.6 + rng.random() * 1.2, M["rock"], squash=(1.0, 0.8, 1.6), rough=0.7, seed=200 + i)
        tree("Gtree_a", (-11, -10, 0), 9, M["bark"], {"green": (M["green"], 0.16)}, spread=4.0, seed=3)
        tree("Gtree_b", (12, -11, 0), 8, M["bark"], {"green": (M["gold"], 0.15)}, spread=3.6, seed=5)
        # zig-zag bridge to the pavilion island
        pts = [(0.5, 6.5), (2.5, 12), (-2.5, 18), (-0.5, 24), (-5.0, 29), (-6.0, 33)]
        zigzag_bridge("bridge", pts, M["pave"], M["grey"])
        blob("island", (-6.5, 38, -0.9), 5.5, M["shore"], squash=(1.3, 1.1, 0.35), rough=0.4, seed=7)
        box("island_top", (-6.5, 38, 0.05), (8, 7, 0.3), M["pave"])
        pavilion("pav", (-6.5, 38.5, 0.2), 2.3, M["lacquer"], M["tile"], M["grey"], M["wood"])
        willow("will_a", (-5.0, 10.5, 0), 7.5, M["bark"], M["willow"], seed=1)
        willow("will_b", (10.5, 13.0, 0), 8, M["bark"], M["willow"], seed=2)
        willow("will_c", (-1.5, 40, 0), 7, M["bark"], M["willow"], seed=3)
        willow("will_d", (-22, 30, 0), 8, M["bark"], M["willow"], seed=4)
        willow("will_e", (20, 24, 0), 7.5, M["bark"], M["willow"], seed=5)
        box("isle_w", (-22, 30, -0.3), (8, 8, 0.6), M["grass"])
        box("isle_e", (20, 24, -0.3), (7, 7, 0.6), M["grass"])
        # lotus pads
        lb = Batch("lotus_pads", M["lotus"])
        for i in range(500):
            x, y = rng.uniform(-24, 24), rng.uniform(9, 40)
            if abs(x) < 9 + (y - 9) * 0.3 and rng.random() < 0.9:
                continue
            r = rng.uniform(0.25, 0.55)
            lb.box((x, y, -0.39), (r, r, 0.01), rot=(0, 0, rng.uniform(0, 3.14)))
        lb.done()
        for i in range(6):
            blob(f"waterrock{i}", (rng.choice((-1, 1)) * rng.uniform(12, 24), rng.uniform(14, 40), 0.2), 0.8 + rng.random() * 0.8,
                 M["rock"], squash=(0.8, 0.7, 2.0), rough=0.7, seed=300 + i)
        # far shore: long white wall, halls, trees
        wall_x("farwall", -120, 120, 104, 3.0, 0.4, M["white"],
               holes=[(x - 0.6, x + 0.6, 1.0, 2.0) for x in range(-110, 111, 8)])
        coping("farcop", 0, 240, 104, 3.0, "x", M["tile"], M["grey"])
        box("farshore", (0, 102, -0.2), (260, 8, 0.4), M["pave"])
        hall("hall_a", -40, 96, 14, 7, 4.2, M["white"], M["tile"], M["grey"], M["wood"], M["lacquer"])
        hall("hall_b", 30, 95, 10, 6, 3.8, M["white"], M["tile"], M["grey"], M["wood"], M["lacquer"])
        for i, x in enumerate((-60, -26, 8, 16, 44, 60)):
            tree(f"far_t{i}", (x, 108 + rng.uniform(-1, 3), 0), rng.uniform(8, 12), M["bark"],
                 {"c": ((M["green"], M["gold"])[i % 2], 0.22)}, spread=4.5, seed=20 + i, n=1600)
        # distant hills and a pagoda
        for i in range(10):
            x = -300 + i * 66 + rng.uniform(-15, 15)
            blob(f"hillA{i}", (x, 250 + rng.uniform(-20, 30), -10), 70 + rng.random() * 30, M["hill2"],
                 squash=(1.4, 0.8, 1.0), rough=0.35, subdiv=4, seed=400 + i)
        for i in range(7):
            x = -150 + i * 48 + rng.uniform(-10, 10)
            blob(f"hillB{i}", (x, 140 + rng.uniform(-10, 10), -8), 30 + rng.random() * 16, M["hill1"],
                 squash=(1.3, 0.9, 1.25), rough=0.4, subdiv=4, seed=500 + i)
        px, py, pz = -30, 132, 28
        for k in range(7):
            rr = 3.2 - k * 0.32
            cyl(f"pag{k}", (px, py, pz + k * 3.0 + 1.2), rr, 2.4, M["white"], verts=8)
            cone(f"pagr{k}", (px, py, pz + k * 3.0 + 2.6), rr + 1.2, rr * 0.6, 0.6, M["tile"], segs=8)
        cyl("pagfin", (px, py, pz + 22.5), 0.2, 3.0, M["grey"], verts=8)
        volume_box("Gmist", (0, 160, 26), (620, 290, 60), 0.0032, color="#FFEBD0", anis=0.55)


def build_lane(M):
    """Dusk lane (x≈1000). The tiny walled yard: x 997.8..1002.2, y 0..4.4; its gate D_L at (1000, 0), facing +y."""
    O = 1000.0
    with Region("L_court"):
        H = 3.3
        wall_x("Lsouth", O - 2.2, O + 2.2, 0.0, H, 0.3, M["white"], holes=[(O - OPEN / 2, O + OPEN / 2, 0, OPEN)])
        box("Lnorth", (O, 4.4, H / 2), (4.4, 0.3, H), M["white"])
        box("Least", (O + 2.2, 2.2, H / 2), (0.3, 4.7, H), M["white"])
        box("Lwest", (O - 2.2, 2.2, H / 2), (0.3, 4.7, H), M["white"])
        coping("Lcs", O, 4.4, 0.0, H, "x", M["tile"], M["grey"])
        coping("Lcn", O, 4.4, 4.4, H, "x", M["tile"], M["grey"])
        coping("Lce", 2.2, 4.4, O + 2.2, H, "y", M["tile"], M["grey"])
        coping("Lcw", 2.2, 4.4, O - 2.2, H, "y", M["tile"], M["grey"])
        box("Lskirt", (O, -0.17, 0.3), (4.5, 0.04, 0.6), M["grey"])
        box("Lskirt_e", (O + 2.37, 2.2, 0.3), (0.04, 4.8, 0.6), M["grey"])
        # plaque 壶中天地 above the gate
        box("plaque", (O, -0.22, 2.78), (1.6, 0.08, 0.5), M["wood"], bevel=0.02)
        box("plaque_rim", (O, -0.19, 2.78), (1.72, 0.04, 0.62), M["gold_text"])
        font = None
        for p in ("/System/Library/Fonts/Supplemental/Songti.ttc", "/System/Library/Fonts/STHeiti Medium.ttc",
                  "/System/Library/Fonts/Hiragino Sans GB.ttc"):
            try:
                font = bpy.data.fonts.load(p)
                break
            except Exception:
                pass
        cc.text("plaque_txt", "壶中天地", (O, -0.27, 2.78), 0.3, M["gold_text"], (math.pi / 2, 0, 0), extrude=0.01,
                font=font)
        box("alleyback", (O, 9.6, 3.5), (12, 0.4, 7), M["white"])
        coping("alleycop", O, 12, 9.6, 7, "x", M["tile"], M["grey"])
        # a small plum tree behind the yard, seen over the wall from the lane
        tree("Lplum", (O + 0.5, 2.6, 0), 4.6, M["bark"], {"b": (M["blossom"], 0.1)}, spread=1.8, seed=9, n=900)
    with Region("L_north"):
        # north side houses flank the yard, leaving a 1.6 m alley each side so its 4.4 m depth reads
        lane_house("hn_w", O - 22, O - 3.8, 0.0, 9, 6.0, 1, M["white"], M["tile"], M["grey"], M["wood"], seed=1)
        lane_house("hn_e", O + 3.8, O + 22, 0.0, 9, 6.4, 1, M["white"], M["tile"], M["grey"], M["wood"], seed=2)
    with Region("L"):
        box("lanefloor", (O, -3, -0.05), (60, 24, 0.1), M["lanepave"])
        box("lanedrain", (O, -6.6, -0.02), (60, 0.3, 0.06), M["grey"])
        # south side houses (face y = -7, house lies south)
        x = O - 26
        k = 0
        for w in (7.5, 6.0, 8.5, 6.5, 7.0, 9.0):
            lane_house(f"hs{k}", x, x + w - 0.2, -7.0, 7, 5.6 + (k % 3) * 0.5, -1, M["white"], M["tile"], M["grey"],
                       M["wood"], seed=k)
            x += w
            k += 1
        for i, (lx, ly) in enumerate(((O - 7, -6.4), (O + 8, -6.4), (O - 14, -0.35), (O - 1.85, -0.5), (O + 1.85, -0.5))):
            lantern(f"lan{i}", (lx, ly, 2.75 if abs(lx - O) < 3 else 3.2), emit(f"lanred{i}", "#FF6A3A", 1.6),
                    energy=35)
        for i, (wx, wy, wz, side) in enumerate(((O - 10, -7.0, 4.2, -1), (O + 12.5, -7.0, 1.7, -1),
                                                 (O - 18, 0.0, 4.2, 1), (O + 9, 0.0, 4.2, 1), (O - 2, -7.0, 4.2, -1))):
            box(f"warm{i}", (wx, wy - side * 0.08, wz), (1.0, 0.04, 0.9), M["warmwin"])
        for i in range(3):
            box(f"pot{i}", (O - 3.2 + i * 0.4, -0.5, 0.2), (0.32, 0.32, 0.4), M["grey"])
        box("oppdoor", (O + 0.3, -6.96, 1.2), (1.3, 0.04, 2.4), M["warmwin"])
        box("oppdoor_l", (O + 0.3, -6.9, 2.5), (1.8, 0.2, 0.15), M["grey"])
        for s_ in (-1, 1):
            lantern(f"opplan{s_}", (O + 0.3 + s_ * 1.15, -6.6, 2.15), emit(f"oppred{s_}", "#FF6A3A", 1.6), energy=30)
        point("lanefill", (O, -3.5, 3.0), 60, "#9FB0E0", radius=1.5)


def build_vignette(M):
    """Seasonal vignette (x≈2000), seen through the gallery doors. Anchor = (2000, 0) facing +y."""
    O = 2000.0
    V = {}
    with Region("V"):
        V["ground"] = M["vground"] = plaster("vground", "#6F8A45", var="#4A6230", var_amt=0.5, scale=2, bump=0.3)
        box("vground", (O, 10, -0.05), (120, 80, 0.1), M["vground"])
        V["pond"] = M["vpond"] = water("vpond", "#1E3B3A")
        box("vpond", (O + 1, 8, -0.12), (14, 7, 0.02), M["vpond"])
        box("vpond_bed", (O + 1, 8, -0.6), (14, 7, 0.1), cc.flat("vbed", "#1A2A26"))
        for i in range(22):
            a = i / 22 * 6.28
            blob(f"vedge{i}", (O + 1 + math.cos(a) * 7.3, 8 + math.sin(a) * 3.8, -0.05), 0.45, M["rock"],
                 squash=(1.3, 1, 0.5), rough=0.5, seed=600 + i)
        pavilion("vpav", (O + 0.8, 17.5, 0.0), 2.0, M["lacquer"], M["tile"], M["grey"], M["wood"])
        wall_x("vwall", O - 30, O + 30, 25, 4.0, 0.4, M["white"],
               holes=[(O + x - 0.6, O + x + 0.6, 1.4, 2.6) for x in (-12, -4, 12)])
        coping("vcop", O, 60, 25, 4.0, "x", M["tile"], M["grey"])
        for i in range(4):
            blob(f"vrock{i}", (O + 4 + i * 1.1, 14 + rng.uniform(-0.5, 0.5), 0.6), 0.6 + rng.random() * 0.4,
                 M["rock"], squash=(0.7, 0.6, 2.0), rough=0.7, seed=700 + i)
        for i in range(8):
            x = O - 120 + i * 34
            blob(f"vhill{i}", (x, 140, -10), 45, M["hill2"], squash=(1.5, 0.8, 0.7), rough=0.35, subdiv=4,
                 seed=800 + i)
    with Region("V_tree"):
        M["maple"] = leaves("maple", "#C8462A", var="#8A2214", sss=0.3)
        V["leaves"] = tree("vtree", (O - 1.4, 4.2, 0), 3.0, M["bark"],
                           {"spring": (M["blossom"], 0.1), "summer": (M["green"], 0.13), "autumn": (M["maple"], 0.12)},
                           spread=2.1, seed=31, n=1800)
        M["vshrub"] = leaves("vshrub", "#F2A8C0", var="#C86A8A", sss=0.3)
        for i, (sx, sy) in enumerate(((-3.2, 3.0), (2.6, 2.6), (3.8, 4.4), (-4.4, 5.6), (1.2, 12.6), (-2.6, 12.2),
                                      (5.6, 11.0), (-6.4, 10.4))):
            blob(f"vshrub{i}", (O + sx, sy, 0.45), 0.75, M["vshrub"], squash=(1.4, 1.1, 0.8), rough=0.45,
                 seed=1000 + i)
    with Region("V_lotus"):
        lb = Batch("vlotus", M["lotus"])
        for i in range(70):
            r = rng.uniform(0.25, 0.5)
            lb.box((O + 1 + rng.uniform(-6, 6), 8 + rng.uniform(-3.0, 3.0), -0.09), (r, r, 0.01),
                   rot=(0, 0, rng.uniform(0, 3.14)))
        lb.done()
    with Region("V_snow"):
        pass
    snow_col = Region.all["V_snow"]
    before = set(bpy.data.objects)
    cone("vsnowroof", (O + 0.8, 17.5, 0.5 + 3.0 + 1.42), 2.0 + 0.62, 0.05, 1.95, M["snow"])
    cone("vsnoweave", (O + 0.8, 17.5, 0.5 + 3.0 + 0.26), 2.0 + 1.5, 2.0 + 0.6, 0.3, M["snow"])
    box("vsnowcop", (O, 25, 4.3), (60.3, 0.72, 0.12), M["snow"], bevel=0.04)
    for i in range(4):
        blob(f"vsnowrock{i}", (O + 4 + i * 1.1, 14, 1.7), 0.35, M["snow"], squash=(1.2, 1.2, 0.4), rough=0.3,
             seed=900 + i)
    for ob in set(bpy.data.objects) - before:
        for c in list(ob.users_collection):
            c.objects.unlink(ob)
        snow_col.col.objects.link(ob)
    return V


def season(M, V, which):
    leaves = V["leaves"]
    for k, ob in leaves.items():
        ob.hide_render = k != which
    Region.all["V_lotus"].show(which == "summer")
    Region.all["V_snow"].show(which == "winter")
    pond = M["vpond"].node_tree.nodes["Principled BSDF"]
    set_plaster(M["vshrub"], *{"spring": ("#F2A0BC", "#C8608A"), "summer": ("#3F6E2C", "#24461A"),
                               "autumn": ("#D24A22", "#9A2A12"), "winter": ("#F2F5F8", "#C8D2DC")}[which])
    if which == "winter":
        set_plaster(M["vground"], "#EEF2F6", "#C8D2DC")
        pond.inputs["Base Color"].default_value = hexc("#B9C8D2")
        pond.inputs["Roughness"].default_value = 0.25
        set_sky("#AEB8C4", "#DCE0E4", below="#C8CDD2", strength=1.2)
        set_sun(18, 210, 1.2, "#E8EEF8")
    else:
        pond.inputs["Base Color"].default_value = hexc("#1E3B3A")
        pond.inputs["Roughness"].default_value = 0.04
        if which == "spring":
            set_plaster(M["vground"], "#8CAA5C", "#E8B4C4")
            set_sky("#B9CBE0", "#F2ECE6", below="#D8D4CC", strength=1.2)
            set_sun(40, 200, 3.5, "#FFF4E6")
        elif which == "summer":
            set_plaster(M["vground"], "#4F7A30", "#30521C")
            set_sky("#5E93CF", "#D9E6F0", below="#C4CCC8", strength=1.3)
            set_sun(62, 190, 6.0, "#FFFAF0")
        else:
            set_plaster(M["vground"], "#B8862E", "#8A4A1C")
            set_sky("#8EA6C2", "#F2D8B4", below="#D0B898", strength=1.1)
            set_sun(16, 235, 5.0, "#FFC880")


def build_gallery(M, membranes):
    """Covered gallery (x≈3000): north wall y = 0 with four red doors facing -y, leak windows between."""
    O = 3000.0
    doors = [O + 0.0, O + 3.8, O + 7.6, O + 11.4]
    with Region("C"):
        holes = [(d - OPEN / 2, d + OPEN / 2, 0, OPEN) for d in doors]
        leaks = [O - 2.6, O + 14.0]
        holes += [(x - 0.5, x + 0.5, 1.15, 2.15) for x in leaks]
        wall_x("Cwall", O - 8, O + 22, 0.2, 3.6, 0.4, M["white"], holes=holes)
        coping("Ccop", O + 7, 30, 0.0, 3.6, "x", M["tile"], M["grey"])
        for x in leaks:
            lattice(f"Cleak{x:.0f}", x, 0.0, 1.65, 1.0, M["grey"])
        for k, d in enumerate(doors):
            door_frame(f"Cdoor{k}", d, -0.02, M["red"], membranes[k])
        box("Cfloor", (O + 7, -1.8, 0.0), (30, 3.6, 0.12), M["pave"])
        box("Cplinth", (O + 7, -3.6, 0.12), (30, 0.3, 0.36), M["grey"])
        for k in range(14):
            x = O - 6 + k * 2.3
            cyl(f"Ccol{k}", (x, -3.4, 1.55), 0.11, 2.9, M["lacquer"], verts=12)
            box(f"Cbench{k}", (x + 1.15, -3.4, 0.5), (2.1, 0.32, 0.06), M["lacquer"])
            box(f"Cfret{k}", (x + 1.15, -3.4, 2.75), (2.0, 0.05, 0.22), M["lacquer"])
        box("Cbeam", (O + 7, -3.4, 3.0), (30, 0.2, 0.2), M["lacquer"])
        box("Croof", (O + 7, -1.6, 3.55), (30.6, 4.6, 0.1), M["tile"], rot=(-0.22, 0, 0))
        box("Cceil", (O + 7, -1.7, 3.15), (30, 3.5, 0.04), cc.flat("ceilwood", "#8A6A4C", rough=0.6))
        # small court south of the gallery
        box("Ccourt", (O + 7, -8, -0.04), (34, 10, 0.08), M["pave"])
        box("Cbackwall", (O + 7, -12.5, 2.0), (34, 0.4, 4.0), M["white"])
        coping("Cbcop", O + 7, 34, -12.5, 4.0, "x", M["tile"], M["grey"])
        for i in range(5):
            blob(f"Crock{i}", (O - 2 + i * 1.0, -9 + rng.uniform(-0.4, 0.4), 0.6), 0.5 + rng.random() * 0.4,
                 M["rock"], squash=(0.7, 0.6, 2.0), rough=0.7, seed=950 + i)
        for i in range(4):
            tree(f"Cst{i}", (O - 2 + i * 7.5, -14.5, 0), 7.5, M["bark"], {"c": (M["green"], 0.17)}, spread=3.2,
                 seed=60 + i, n=1400)
        # greenery north of the wall, seen through the leak windows
        box("Cnorthgrd", (O + 7, 5, -0.04), (34, 10, 0.08), M["grass"])
        for i in range(6):
            blob(f"Cshrub{i}", (O - 4 + i * 4.6, 2.2, 1.0), 1.4, M["green"], squash=(1.4, 1, 1), rough=0.5, seed=990 + i)
    return doors


def portal_material(name, image_path, veil="#EDE6DA", veil_amt=0.06):
    """Lit membrane: the far side's scene-referred render mapped in screen space, a faint veil on top."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.remove(nt.nodes["Principled BSDF"])
    tc = nt.nodes.new("ShaderNodeTexCoord")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(image_path)
    tex.image.colorspace_settings.name = "Linear Rec.709"
    tex.extension = "EXTEND"
    nt.links.new(tc.outputs["Window"], tex.inputs["Vector"])
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    ins = [i for i in mix.inputs if i.type == "RGBA"]
    out = [o for o in mix.outputs if o.type == "RGBA"][0]
    nt.links.new(tex.outputs["Color"], ins[0])
    ins[1].default_value = hexc(veil)
    mix.inputs["Factor"].default_value = veil_amt
    e = nt.nodes.new("ShaderNodeEmission")
    e.inputs["Strength"].default_value = 1.0
    nt.links.new(out, e.inputs["Color"])
    nt.links.new(e.outputs[0], nt.nodes["Material Output"].inputs["Surface"])
    return m


def placeholder(name):
    return emit(name, "#000000", 0.0)


def set_camera(loc, look, lens):
    sc = bpy.context.scene
    if sc.camera is None:
        cc.camera(loc, look, lens)
    cam = sc.camera
    cam.data.lens = lens
    cam.data.clip_start = 0.05
    cam.data.clip_end = 900
    cam.location = Vector(loc)
    cam.rotation_euler = (Vector(look) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()


def render(path, exr=False):
    sc = bpy.context.scene
    if exr:
        sc.render.image_settings.file_format = "OPEN_EXR"
        sc.render.image_settings.color_depth = "16"
    else:
        sc.render.image_settings.file_format = "PNG"
        sc.render.image_settings.color_depth = "8"
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("WROTE", path)
    return path


# ================================================================================================ shots

def light_garden():
    set_sky("#8FB0D2", "#F4E3C8", below="#D9C9AE", strength=1.15)
    set_sun(20, 235, 7.0, "#FFD9A8")


def light_lane():
    set_sky("#24365A", "#7E86A8", below="#3E4256", strength=1.0)
    set_sun(8, 300, 0.6, "#A8B4D8")


def shot_lane(M):
    O = 1000.0
    cam, look, lens = (O + 1.3, -6.4, 1.7), (O - 0.4, 2.0, 2.05), 24
    build_garden(M)
    mem = placeholder("memL")
    build_lane(M)
    # D_L membrane sits in the yard's gate (part of L_court)
    with Region("L_mem"):
        door_frame("Ldoor", O, 0.0, M["frame"], mem)
    # far side: the garden, camera moved by the door's rigid map (x - 1000), gate wall hidden
    only("G")
    light_garden()
    set_camera((cam[0] - O, cam[1], cam[2]), (look[0] - O, look[1], look[2]), lens)
    img = render(os.path.join(TMP, "portal_garden.exr"), exr=True)
    new = portal_material("memL_view", img, veil="#F4E3C8", veil_amt=0.05)
    bpy.data.objects["Ldoor_M"].data.materials[0] = new
    only("L", "L_north", "L_court", "L_mem")
    light_lane()
    set_camera(cam, look, lens)


def shot_lake(M):
    O = 1000.0
    cam, look, lens = (6.6, 8.2, 1.75), (-0.6, 0.0, 1.9), 24
    build_lane(M)
    mem = placeholder("memG")
    build_garden(M)
    with Region("G_mem"):
        door_frame("Gdoor", 0.0, 0.0, M["frame"], mem)
    # far side: the lane, seen from behind the yard's gate (yard walls hidden)
    only("L")
    light_lane()
    set_camera((cam[0] + O, cam[1], cam[2]), (look[0] + O, look[1], look[2]), lens)
    img = render(os.path.join(TMP, "portal_lane.exr"), exr=True)
    bpy.data.objects["Gdoor_M"].data.materials[0] = portal_material("memG_view", img, veil="#8C8FA6", veil_amt=0.05)
    only("G", "G_gate", "G_mem")
    light_garden()
    set_camera(cam, look, lens)


def shot_seasons(M):
    O = 3000.0
    cam, look, lens = (O + 5.7, -7.6, 1.7), (O + 5.7, 0.0, 1.85), 17
    V = build_vignette(M)
    mems = [placeholder(f"memC{k}") for k in range(4)]
    doors = build_gallery(M, mems)
    seasons = ["spring", "summer", "autumn", "winter"]
    veils = ["#F2ECE6", "#D9E6F0", "#F2D8B4", "#DCE0E4"]
    only("V", "V_tree", "V_lotus", "V_snow")
    for k, d in enumerate(doors):
        season(M, V, seasons[k])
        # rigid map with a turn: each door's line of sight lands on the vignette's axis (+y through (2000, 0))
        D = Vector((d, 0.0, 0.0))
        to_door = D - Vector(cam)
        th = math.atan2(to_door.x, to_door.y)
        Rz = Matrix.Rotation(th, 4, "Z")
        T = Matrix.Translation(Vector((2000.0, 0.0, 0.0))) @ Rz @ Matrix.Translation(-D)
        set_camera(cam, look, lens)
        bpy.context.view_layer.update()
        cam_obj = bpy.context.scene.camera
        cam_obj.matrix_world = T @ cam_obj.matrix_world
        img = render(os.path.join(TMP, f"portal_{seasons[k]}.exr"), exr=True)
        bpy.data.objects[f"Cdoor{k}_M"].data.materials[0] = portal_material(f"memC{k}_view", img, veil=veils[k],
                                                                            veil_amt=0.05)
    only("C")
    set_sky("#A9BCD0", "#EFE8DC", below="#CFC8BA", strength=1.0)
    set_sun(34, 200, 3.2, "#FFF0D8")
    set_camera(cam, look, lens)


# ================================================================================================ main

sc = cc.reset()
sc.view_settings.look = "AgX - Base Contrast"
sc.cycles.samples = 32 if cc.PREVIEW else 96
sc.cycles.max_bounces = 6
sc.cycles.volume_bounces = 0
sc.cycles.volume_step_rate = 4.0
MAT = materials()
{1: shot_lane, 2: shot_lake, 3: shot_seasons}[SHOT](MAT)
render(OUT)
