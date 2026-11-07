"""S13 chapter-3+ visual-language CONCEPT renders (ArtBible §15). Concept stage only: not the Unity pipeline.

Headless:  Blender -b --factory-startup -P Tools/Blender/s13_concepts.py -- <direction 1|2|3> <shot 1|2|3> <out.png> [--preview]

Three radically different architectural grammars, each rendered from the same three framings:
  shot 1  room interior: a Fixed door (connected, open membrane) and a Reconfigurable door (sealed), an offline door on
          the side wall with its power lamp off, cable to a tray + pressure plate, a movable box, door labels, EXIT
  shot 2  the rotatable 8 m cube mid-rotation (45 deg about X): safety band round the axis, axis disc, a door
  shot 3  a window onto the exterior / vista
Directions:
  1 CLOISTER   load-bearing stone: round arches, barrel vault + ribs, glazed tile, warm sun, painterly (no ink line)
  2 LANTERN    thin translucent paper planes on slender battens, pleated folded ceiling, light from within, hairline
  3 ARCHIVE    machine-library: drawer walls, book galleries, iron trusses, brass mechanisms, chiaroscuro, ink line
Collision-honesty rules used in modelling (S13 brief): touchable surfaces within 3 cm of the collision plane (relief
<= 3 cm below 3.0 m), deep forms only above reach; in the rotatable cube everything is flat inlay (<= 3 cm);
door openings 2.2 x 2.2 m at the specified places.
Coordinates: x right, y forward (depth), z up; room interior x in [-W/2, W/2], y in [0, D], z in [0, H].
"""
import math
import sys

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["1", "1", "/tmp/s13.png"]
DIRECTION, SHOT, OUT = int(argv[0]), int(argv[1]), argv[2]
PREVIEW = "--preview" in argv
T = 0.25          # wall thickness
OPEN = 2.2        # door opening


def hexc(h, a=1.0):
    h = h.lstrip("#")
    srgb = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    lin = [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in srgb]
    return (*lin, a)


# ------------------------------------------------------------------------------------------------ scene / helpers

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    prefs.compute_device_type = "METAL"
    prefs.get_devices()
    for d in prefs.devices:
        d.use = d.type == "METAL"
    sc.cycles.device = "GPU"
    sc.cycles.samples = 24 if PREVIEW else 64
    sc.cycles.use_denoising = True
    sc.render.resolution_x, sc.render.resolution_y = (960, 540) if PREVIEW else (1920, 1080)
    sc.render.resolution_percentage = 100
    sc.view_settings.view_transform = "AgX"
    sc.view_settings.look = "AgX - Medium High Contrast"
    sc.render.film_transparent = False
    world = bpy.data.worlds.new("World")
    sc.world = world
    return sc


def mat(name, color, rough=0.6, metal=0.0, emit=None, emit_strength=0.0, transmission=0.0, alpha=1.0, sss=0.0,
        coat=0.0, spec=0.5):
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = hexc(color) if isinstance(color, str) else color
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    b.inputs["Transmission Weight"].default_value = transmission
    b.inputs["Alpha"].default_value = alpha
    b.inputs["Subsurface Weight"].default_value = sss
    b.inputs["Coat Weight"].default_value = coat
    b.inputs["Specular IOR Level"].default_value = spec
    if emit:
        b.inputs["Emission Color"].default_value = hexc(emit)
        b.inputs["Emission Strength"].default_value = emit_strength
    return m


def tex_mat(name, kind, c1, c2, scale=4.0, mortar=None, rough=0.6, extra=None, emit=None, emit_strength=0.0):
    """Procedural pattern material: kind = brick | checker | wave | voronoi | stripes."""
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    b.inputs["Roughness"].default_value = rough
    coord = nt.nodes.new("ShaderNodeTexCoord")
    mapping = nt.nodes.new("ShaderNodeMapping")
    mapping.inputs["Scale"].default_value = (scale, scale, scale)
    nt.links.new(coord.outputs["Object"], mapping.inputs["Vector"])
    if kind == "brick":
        t = nt.nodes.new("ShaderNodeTexBrick")
        t.inputs["Color1"].default_value = hexc(c1)
        t.inputs["Color2"].default_value = hexc(c2)
        t.inputs["Mortar"].default_value = hexc(mortar or c2)
        t.inputs["Scale"].default_value = 1.0
        t.inputs["Mortar Size"].default_value = 0.015
        t.offset = 0.5 if not extra else extra
        nt.links.new(mapping.outputs["Vector"], t.inputs["Vector"])
        nt.links.new(t.outputs["Color"], b.inputs["Base Color"])
    elif kind == "checker":
        t = nt.nodes.new("ShaderNodeTexChecker")
        t.inputs["Color1"].default_value = hexc(c1)
        t.inputs["Color2"].default_value = hexc(c2)
        t.inputs["Scale"].default_value = 1.0
        nt.links.new(mapping.outputs["Vector"], t.inputs["Vector"])
        nt.links.new(t.outputs["Color"], b.inputs["Base Color"])
    else:
        if kind == "wave":
            t = nt.nodes.new("ShaderNodeTexWave")
            t.inputs["Distortion"].default_value = 2.0
            t.inputs["Detail"].default_value = 3.0
        elif kind == "stripes":
            t = nt.nodes.new("ShaderNodeTexWave")
            t.wave_profile = "SAW"
            t.inputs["Distortion"].default_value = 0.0
        else:
            t = nt.nodes.new("ShaderNodeTexVoronoi")
        t.inputs["Scale"].default_value = 1.0
        nt.links.new(mapping.outputs["Vector"], t.inputs["Vector"])
        ramp = nt.nodes.new("ShaderNodeValToRGB")
        ramp.color_ramp.elements[0].color = hexc(c1)
        ramp.color_ramp.elements[1].color = hexc(c2)
        if kind == "stripes":
            ramp.color_ramp.interpolation = "CONSTANT"
            ramp.color_ramp.elements[1].position = 0.5
        nt.links.new(t.outputs["Fac" if kind != "voronoi" else "Distance"], ramp.inputs["Fac"])
        nt.links.new(ramp.outputs["Color"], b.inputs["Base Color"])
    if emit:
        b.inputs["Emission Color"].default_value = hexc(emit)
        b.inputs["Emission Strength"].default_value = emit_strength
    return m


def link(obj, parent=None):
    bpy.context.scene.collection.objects.link(obj)
    if parent is not None:
        obj.parent = parent
    return obj


def mesh_obj(name, bm, material, parent=None, smooth=False):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    if smooth:
        for p in me.polygons:
            p.use_smooth = True
    ob = bpy.data.objects.new(name, me)
    if material is not None:
        ob.data.materials.append(material)
    return link(ob, parent)


def box(name, center, size, material, parent=None, rot=None, bevel=0.0):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
    ob = mesh_obj(name, bm, material, parent)
    ob.location = Vector(center)
    if rot:
        ob.rotation_euler = Euler(rot)
    if bevel > 0:
        mod = ob.modifiers.new("bevel", "BEVEL")
        mod.width = bevel
        mod.segments = 2
    return ob


def cyl(name, center, radius, depth, material, parent=None, rot=(0, 0, 0), verts=48, ring=None):
    bm = bmesh.new()
    if ring:
        # annulus (ring) of given inner radius
        outer = bmesh.ops.create_circle(bm, cap_ends=False, radius=radius, segments=verts)["verts"]
        inner = bmesh.ops.create_circle(bm, cap_ends=False, radius=ring, segments=verts)["verts"]
        for i in range(verts):
            bm.faces.new((outer[i], outer[(i + 1) % verts], inner[(i + 1) % verts], inner[i]))
        geom = bm.faces[:]
        ext = bmesh.ops.extrude_face_region(bm, geom=geom)
        bmesh.ops.translate(bm, vec=(0, 0, depth), verts=[v for v in ext["geom"] if isinstance(v, bmesh.types.BMVert)])
        bmesh.ops.translate(bm, vec=(0, 0, -depth / 2), verts=bm.verts)
    else:
        bmesh.ops.create_cone(bm, cap_ends=True, segments=verts, radius1=radius, radius2=radius, depth=depth)
    ob = mesh_obj(name, bm, material, parent, smooth=True)
    ob.location = Vector(center)
    ob.rotation_euler = Euler(rot)
    return ob


def arch_ring(name, center, radius, thickness, depth, material, parent=None, start=0.0, end=math.pi, segs=32,
              axis="y"):
    """A flat arch (annulus sector) in the x-z plane (axis y = facing y) or y-z plane (axis x)."""
    bm = bmesh.new()
    vs_out, vs_in = [], []
    for i in range(segs + 1):
        a = start + (end - start) * i / segs
        c, s = math.cos(a), math.sin(a)
        if axis == "y":
            vs_out.append(bm.verts.new((radius * c, 0, radius * s)))
            vs_in.append(bm.verts.new(((radius - thickness) * c, 0, (radius - thickness) * s)))
        else:
            vs_out.append(bm.verts.new((0, radius * c, radius * s)))
            vs_in.append(bm.verts.new((0, (radius - thickness) * c, (radius - thickness) * s)))
    for i in range(segs):
        bm.faces.new((vs_out[i], vs_out[i + 1], vs_in[i + 1], vs_in[i]))
    ext = bmesh.ops.extrude_face_region(bm, geom=bm.faces[:])
    d = (0, depth, 0) if axis == "y" else (depth, 0, 0)
    bmesh.ops.translate(bm, vec=d, verts=[v for v in ext["geom"] if isinstance(v, bmesh.types.BMVert)])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    ob = mesh_obj(name, bm, material, parent)
    ob.location = Vector(center)
    return ob


def text(name, body, center, size, material, rot=(math.pi / 2, 0, 0), parent=None, extrude=0.004):
    cu = bpy.data.curves.new(name, "FONT")
    cu.body = body
    cu.size = size
    cu.align_x = "CENTER"
    cu.align_y = "CENTER"
    cu.extrude = extrude
    ob = bpy.data.objects.new(name, cu)
    ob.data.materials.append(material)
    link(ob, parent)
    ob.location = Vector(center)
    ob.rotation_euler = Euler(rot)
    return ob


def wall_with_holes(name, plane, coord, u_range, v_range, holes, material, parent=None, thickness=T, outward=1):
    """A wall slab in a plane ('x' = constant x, 'y' = constant y, 'z' = floor/ceiling) with rectangular holes
    (u0, u1, v0, v1). u/v are the in-plane axes (y,z for 'x'; x,z for 'y'; x,y for 'z')."""
    us = sorted({u_range[0], u_range[1], *[h[0] for h in holes], *[h[1] for h in holes]})
    vs = sorted({v_range[0], v_range[1], *[h[2] for h in holes], *[h[3] for h in holes]})
    pieces = []
    for i in range(len(us) - 1):
        for j in range(len(vs) - 1):
            cu, cv = (us[i] + us[i + 1]) / 2, (vs[j] + vs[j + 1]) / 2
            if any(h[0] <= cu <= h[1] and h[2] <= cv <= h[3] for h in holes):
                continue
            su, sv = us[i + 1] - us[i], vs[j + 1] - vs[j]
            c = coord + outward * thickness / 2
            if plane == "x":
                pieces.append(box(f"{name}_{i}_{j}", (c, cu, cv), (thickness, su, sv), material, parent))
            elif plane == "y":
                pieces.append(box(f"{name}_{i}_{j}", (cu, c, cv), (su, thickness, sv), material, parent))
            else:
                pieces.append(box(f"{name}_{i}_{j}", (cu, cv, c), (su, sv, thickness), material, parent))
    return pieces


def label_text(name, body, size, material, o, f, r, up, local):
    """Readable text on a door: faces into the room (+f), reads left-to-right for someone looking at the door."""
    t = text(name, body, (0, 0, 0), size, material)
    m = Matrix((r, f, up)).transposed()
    # text is built in its XY plane facing +Z: X -> right, Y -> up, Z -> into the room
    rot = Matrix((r, up, f)).transposed()
    t.matrix_world = Matrix.Translation(o + m @ Vector(local)) @ rot.to_4x4()
    return t


def camera(loc, look_at, lens=20.0, roll=0.0):
    cam = bpy.data.cameras.new("Cam")
    cam.lens = lens
    cam.clip_end = 2000
    ob = bpy.data.objects.new("Cam", cam)
    link(ob)
    ob.location = Vector(loc)
    d = Vector(look_at) - Vector(loc)
    q = d.to_track_quat("-Z", "Y")
    ob.rotation_euler = q.to_euler()
    if roll:
        ob.rotation_euler.rotate_axis("Z", roll)
    bpy.context.scene.camera = ob
    return ob


def sun(direction_deg, strength, color, angle=2.0):
    l = bpy.data.lights.new("Sun", "SUN")
    l.energy = strength
    l.color = hexc(color)[:3]
    l.angle = math.radians(angle)
    ob = bpy.data.objects.new("Sun", l)
    link(ob)
    ob.rotation_euler = Euler(tuple(math.radians(a) for a in direction_deg))
    return ob


def area(name, loc, size, power, color, rot=(0, 0, 0), shape="RECTANGLE", size_y=None):
    l = bpy.data.lights.new(name, "AREA")
    l.energy = power
    l.color = hexc(color)[:3]
    l.shape = shape
    l.size = size
    if size_y:
        l.size_y = size_y
    ob = bpy.data.objects.new(name, l)
    link(ob)
    ob.location = Vector(loc)
    ob.rotation_euler = Euler(rot)
    return ob


def point(name, loc, power, color, radius=0.1):
    l = bpy.data.lights.new(name, "POINT")
    l.energy = power
    l.color = hexc(color)[:3]
    l.shadow_soft_size = radius
    ob = bpy.data.objects.new(name, l)
    link(ob)
    ob.location = Vector(loc)
    return ob


def world_gradient(zenith, horizon, ground, strength=1.0):
    w = bpy.context.scene.world
    w.use_nodes = True
    nt = w.node_tree
    bg = nt.nodes["Background"]
    bg.inputs["Strength"].default_value = strength
    coord = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(coord.outputs["Generated"], sep.inputs["Vector"])
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.45
    ramp.color_ramp.elements[0].color = hexc(ground)
    ramp.color_ramp.elements[1].position = 0.75
    ramp.color_ramp.elements[1].color = hexc(zenith)
    mid = ramp.color_ramp.elements.new(0.52)
    mid.color = hexc(horizon)
    nt.links.new(sep.outputs["Z"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], bg.inputs["Color"])


def freestyle(thickness, color, crease=134.0):
    sc = bpy.context.scene
    sc.render.use_freestyle = True
    sc.render.line_thickness_mode = "ABSOLUTE"
    sc.render.line_thickness = thickness
    vl = sc.view_layers[0]
    vl.use_freestyle = True
    fs = vl.freestyle_settings
    fs.crease_angle = math.radians(crease)
    ls = fs.linesets[0] if fs.linesets else fs.linesets.new("Lines")
    ls.select_by_visibility = True
    ls.select_by_edge_types = True
    ls.select_silhouette = True
    ls.select_border = True
    ls.select_crease = True
    if ls.linestyle is None:
        ls.linestyle = bpy.data.linestyles.new("Ink")
    ls.linestyle.color = hexc(color)[:3]
    ls.linestyle.thickness = thickness


# ------------------------------------------------------------------------------------------------ direction kits

class Kit:
    """Per-direction language. Every method builds one function-spec element at a given place / orientation."""

    def __init__(self):
        self.parent = None

    # door opening: centre of the sill on the wall plane; 'facing' = unit vector into the room (wall normal)


def door_basis(sill, facing):
    f = Vector(facing).normalized()
    up = Vector((0, 0, 1))
    right = up.cross(f).normalized()  # into-room f, right-hand side when looking at the door from inside
    return Vector(sill), f, right, up


def place(ob, origin, f, right, up, local):
    """Places an object built in door-local coordinates (x = right, y = into room, z = up)."""
    m = Matrix((right, f, up)).transposed()
    ob.matrix_world = Matrix.Translation(origin + m @ Vector(local)) @ m.to_4x4()
    return ob


# ---- 1 CLOISTER ---------------------------------------------------------------------------------------------------

class Cloister(Kit):
    name = "CLOISTER"

    def __init__(self):
        super().__init__()
        self.stone = mat("stone", "#D8B88E", rough=0.85)
        self.stone_dark = mat("stone_dark", "#B89468", rough=0.9)
        self.plaster = mat("plaster", "#F1E8D8", rough=0.95)
        self.tile_band = tex_mat("tile_band", "checker", "#1F4E8C", "#EFE6D2", scale=5.0, rough=0.25)
        self.floor = tex_mat("floor", "brick", "#B5603E", "#A9553A", scale=1.6, mortar="#E3D2B6", rough=0.7)
        self.cobalt = mat("cobalt", "#1F4E8C", rough=0.2, coat=0.6)
        self.vermilion = mat("vermilion", "#D9472B", rough=0.25, coat=0.7)
        self.gold = mat("gold", "#C9A24A", rough=0.3, metal=1.0)
        self.gold_glow = mat("gold_glow", "#E8C46A", emit="#FFD27A", emit_strength=6.0)
        self.alabaster = tex_mat("alabaster", "voronoi", "#C9AE86", "#E6D6BA", scale=2.5, rough=0.6)
        self.open_light = mat("open_light", "#FFE2B0", emit="#FFD9A0", emit_strength=9.0)
        self.offline = mat("offline", "#1A2433", rough=0.6)
        self.lattice = mat("lattice", "#2B3A52", rough=0.6)
        self.wood = mat("chest", "#6B4528", rough=0.7)
        self.copper = mat("copper", "#B8683A", rough=0.35, metal=1.0)
        self.lamp_off = mat("lamp_off", "#3A3A3A", rough=0.4)
        self.exit = mat("exit", "#FFF1C8", emit="#FFE7A8", emit_strength=8.0)

    def room(self, W, D, H, holes):
        P = None
        wall_with_holes("Floor", "z", 0, (-W / 2, W / 2), (0, D), [], self.floor, P, outward=-1)
        for side, x in (("W", -W / 2), ("E", W / 2)):
            o = -1 if side == "W" else 1
            wall_with_holes(f"Wall{side}", "x", x, (0, D), (0, H), holes.get(side, []), self.plaster, P, outward=o)
            # dado + tile band (flat, <= 3 cm proud)
            band = [h for h in holes.get(side, [])]
            for (u0, u1) in self._segments(0, D, band):
                box(f"Dado{side}{u0}", (x - o * 0.012, (u0 + u1) / 2, 0.45), (0.024, u1 - u0, 0.9), self.stone_dark)
                box(f"Band{side}{u0}", (x - o * 0.014, (u0 + u1) / 2, 1.0), (0.028, u1 - u0, 0.2), self.tile_band)
            # blind arcade: shallow pilasters (2.5 cm) and arches; capitals above reach (deep)
            for k in range(int(D // 3) + 1):
                y = 1.5 + k * 3.0
                if y > D - 0.5 or any(h[0] - 0.6 < y < h[1] + 0.6 for h in band):
                    continue
                box(f"Pil{side}{k}", (x - o * 0.0125, y, 1.6), (0.025, 0.35, 3.2), self.stone)
                box(f"Cap{side}{k}", (x - o * 0.12, y, 3.3), (0.24, 0.5, 0.2), self.stone, bevel=0.02)
            for k in range(int(D // 3)):
                y = 3.0 + k * 3.0
                if y > D - 1.4 or any(h[0] - 1.6 < y < h[1] + 1.6 for h in band):
                    continue
                a = arch_ring(f"Arcade{side}{k}", (x - o * 0.02, y, 3.4), 1.32, 0.22, -o * 0.0 + 0.04, self.stone, axis="x")
                a.location.x = x - o * 0.04
        for side, y in (("S", 0.0), ("N", D)):
            o = -1 if side == "S" else 1
            wall_with_holes(f"Wall{side}", "y", y, (-W / 2, W / 2), (0, H), holes.get(side, []), self.plaster, P, outward=o)
            for (u0, u1) in self._segments(-W / 2, W / 2, holes.get(side, [])):
                box(f"Dado{side}{u0}", ((u0 + u1) / 2, y - o * 0.012, 0.45), (u1 - u0, 0.024, 0.9), self.stone_dark)
                box(f"Band{side}{u0}", ((u0 + u1) / 2, y - o * 0.014, 1.0), (u1 - u0, 0.028, 0.2), self.tile_band)
        # barrel vault (above reach: springs at 3.4 m, crown at H) + transverse ribs; the collision ceiling is at H
        spring, r = 3.4, W / 2
        bm = bmesh.new()
        segs = 40
        rows = []
        for j in range(2):
            row = []
            for i in range(segs + 1):
                a = math.pi * i / segs
                z = spring + (H - spring) * math.sin(a)
                row.append(bm.verts.new((-r * math.cos(a), j * D, z)))
            rows.append(row)
        for i in range(segs):
            bm.faces.new((rows[0][i], rows[1][i], rows[1][i + 1], rows[0][i + 1]))
        vault = mesh_obj("Vault", bm, self.plaster, smooth=True)
        for k in range(int(D // 3) + 1):
            y = 1.5 + k * 3.0
            if y > D - 0.3:
                continue
            ring = self._ellipse_rib(f"Rib{k}", W, spring, H, y)
        # cornice at the springing line (above reach)
        for x in (-W / 2 + 0.15, W / 2 - 0.15):
            box(f"Cornice{x}", (x, D / 2, spring), (0.3, D, 0.18), self.stone, bevel=0.02)

    def _ellipse_rib(self, name, W, spring, H, y):
        bm = bmesh.new()
        segs, r, th, dep = 32, W / 2, 0.28, 0.35
        outer, inner = [], []
        for i in range(segs + 1):
            a = math.pi * i / segs
            outer.append(bm.verts.new((-r * math.cos(a), 0, spring + (H - spring) * math.sin(a))))
            inner.append(bm.verts.new((-(r - th) * math.cos(a), 0, spring + (H - spring - th) * math.sin(a))))
        for i in range(segs):
            bm.faces.new((outer[i], outer[i + 1], inner[i + 1], inner[i]))
        ext = bmesh.ops.extrude_face_region(bm, geom=bm.faces[:])
        bmesh.ops.translate(bm, vec=(0, dep, 0), verts=[v for v in ext["geom"] if isinstance(v, bmesh.types.BMVert)])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        ob = mesh_obj(name, bm, self.stone)
        ob.location = (0, y - dep / 2, 0)
        return ob

    @staticmethod
    def _segments(a, b, holes):
        cuts = sorted([(h[0], h[1]) for h in holes if h[2] < 1.2])
        segs, cur = [], a
        for (u0, u1) in cuts:
            if u0 > cur:
                segs.append((cur, u0))
            cur = max(cur, u1)
        if cur < b:
            segs.append((cur, b))
        return segs

    def door(self, name, sill, facing, kind, state, label):
        o, f, r, up = door_basis(sill, facing)
        frame = self.vermilion if kind == "R" else self.stone
        w = 0.28
        # flat portal frame (<= 3 cm proud) + round arch tympanum above (above 2.2 m, deeper)
        for side in (-1, 1):
            place(box(f"{name}_jamb{side}", (0, 0, 0), (w, 0.03, OPEN + w), frame), o, f, r, up,
                  (side * (OPEN / 2 + w / 2), 0.015, (OPEN + w) / 2))
        place(box(f"{name}_head", (0, 0, 0), (OPEN + 2 * w, 0.03, w), frame), o, f, r, up, (0, 0.015, OPEN + w / 2))
        a = arch_ring(f"{name}_arch", (0, 0, 0), OPEN / 2 + w, w, 0.12, frame)
        place(a, o, f, r, up, (0, 0.0, OPEN + w))
        tymp = mat(f"tymp_{kind}", "#2B3A52" if kind == "F" else "#1F4E8C", rough=0.5)
        # tympanum: a solid half-disc above the square opening (above reach), lattice-coloured tile
        half = arch_ring(f"{name}_tymp", (0, 0, 0), OPEN / 2 + 0.001, OPEN / 2, 0.04, tymp)
        place(half, o, f, r, up, (0, -0.035, OPEN + w))
        if kind == "R":
            # interactive: gold inlay rim that glows, and a lit gold rosette in the tympanum
            for side in (-1, 1):
                place(box(f"{name}_inlay{side}", (0, 0, 0), (0.04, 0.034, OPEN + 0.04), self.gold_glow), o, f, r, up,
                      (side * (OPEN / 2 + 0.02), 0.017, OPEN / 2))
            place(box(f"{name}_inlayh", (0, 0, 0), (OPEN + 0.08, 0.034, 0.04), self.gold_glow), o, f, r, up,
                  (0, 0.017, OPEN + 0.02))
            ros = cyl(f"{name}_rosette", (0, 0, 0), 0.42, 0.05, self.gold if state == "offline" else self.gold_glow, verts=12)
            place(ros, o, f, r, up, (0, 0.02, OPEN + w + 0.5))
            ros.rotation_euler.rotate_axis("X", math.pi / 2)
        mem = {"open": self.open_light, "sealed": self.alabaster, "offline": self.offline}[state]
        place(box(f"{name}_membrane", (0, 0, 0), (OPEN, 0.03, OPEN), mem), o, f, r, up, (0, -0.06, OPEN / 2))
        if state == "offline":
            for k in range(-4, 5):
                place(box(f"{name}_lat{k}", (0, 0, 0), (0.035, 0.02, OPEN), self.lattice), o, f, r, up,
                      (k * 0.24, -0.04, OPEN / 2)).rotation_euler.rotate_axis("Y", math.pi / 4)
        # label: cobalt tile plaque with gold numerals, under the tympanum ring
        lz = OPEN + w + OPEN / 2 + w + 0.25
        place(box(f"{name}_plaque", (0, 0, 0), (0.8, 0.02, 0.3), self.cobalt), o, f, r, up, (0, 0.03, lz))
        label_text(f"{name}_label", label, 0.2, self.gold, o, f, r, up, (0, 0.045, lz))
        return o, f, r, up

    def power_lamp(self, name, at, lit):
        m = self.gold_glow if lit else self.lamp_off
        cyl(f"{name}_lantern", at, 0.12, 0.3, m, verts=8)
        cyl(f"{name}_cap", (at[0], at[1], at[2] + 0.2), 0.16, 0.06, self.gold, verts=8)

    def cable(self, name, pts):
        for i in range(len(pts) - 1):
            a, b = Vector(pts[i]), Vector(pts[i + 1])
            c, d = (a + b) / 2, b - a
            size = (abs(d.x) + 0.05, abs(d.y) + 0.05, abs(d.z) + 0.05)
            size = tuple(min(s, 0.05) if s < 0.06 else s for s in size)
            box(f"{name}_{i}", c, size, self.copper)

    def box_obj(self, at):
        box("Chest", (at[0], at[1], 0.5), (1, 1, 1), self.wood, bevel=0.03)
        for sx in (-1, 1):
            for sy in (-1, 1):
                box(f"ChestCorner{sx}{sy}", (at[0] + sx * 0.48, at[1] + sy * 0.48, 0.5), (0.06, 0.06, 1.02), self.gold)

    def tray_plate(self, at):
        x, y = at
        for (cx, cy, sx, sy) in ((0, -0.8, 1.7, 0.1), (0, 0.8, 1.7, 0.1), (-0.8, 0, 0.1, 1.7), (0.8, 0, 0.1, 1.7)):
            box(f"Tray{cx}{cy}", (x + cx, y + cy, 0.05), (sx, sy, 0.1), self.stone)
        cyl("Plate", (x, y, 0.015), 0.55, 0.03, self.copper, verts=12)
        cyl("PlateStar", (x, y, 0.032), 0.3, 0.01, self.gold, verts=8)

    def exit_pad(self, at):
        for k in range(2):
            ob = box(f"ExitStar{k}", (at[0], at[1], 0.012), (1.6, 1.6, 0.024), self.exit)
            ob.rotation_euler = (0, 0, k * math.pi / 4)
        cyl("ExitRim", (at[0], at[1], 0.01), 1.25, 0.02, self.cobalt, verts=48, ring=1.15)

    def cube_room(self, s):
        """Rotatable cube: everything flat inlay (<= 3 cm): star-tiled faces, chevron safety band, brass astrolabe."""
        P = bpy.data.objects.new("Cube", None)
        link(P)
        faces = tex_mat("cube_tile", "checker", "#EFE6D2", "#2C5E9E", scale=1.5, rough=0.3)
        h = s / 2
        for (c, sz) in (((0, 0, -h - T / 2), (s + 2 * T, s + 2 * T, T)), ((0, 0, h + T / 2), (s + 2 * T, s + 2 * T, T)),
                        ((-h - T / 2, 0, 0), (T, s, s)), ((h + T / 2, 0, 0), (T, s, s)),
                        ((0, h + T / 2, 0), (s, T, s))):
            box("CubeFace", c, sz, faces, P)
        # south wall with a door hole
        for (c, sz) in (((-(OPEN / 2 + (h - OPEN / 2) / 2), -h - T / 2, 0), (h - OPEN / 2, T, s)),
                        (((OPEN / 2 + (h - OPEN / 2) / 2), -h - T / 2, 0), (h - OPEN / 2, T, s)),
                        ((0, -h - T / 2, (OPEN - h + h) / 2), (OPEN, T, h - OPEN))):
            box("CubeSouth", c, sz, faces, P)
        # safety band: chevron tiles round the axis (x = 0), on floor, ceiling, N and S faces
        band = tex_mat("band", "stripes", "#D9472B", "#F3E9D6", scale=3.0, rough=0.25)
        for (c, sz) in (((0, 0, -h + 0.012), (1.2, s, 0.024)), ((0, 0, h - 0.012), (1.2, s, 0.024)),
                        ((0, h - 0.012, 0), (1.2, 0.024, s))):
            box("Band", c, sz, band, P)
        # axis discs: brass astrolabe on both axis walls (x = +-h), flat
        for sx in (-1, 1):
            d = cyl(f"Astro{sx}", (sx * (h - 0.015), 0, 0), 1.3, 0.03, self.gold, P, rot=(0, math.pi / 2, 0), verts=64)
            cyl(f"AstroRing{sx}", (sx * (h - 0.03), 0, 0), 1.0, 0.02, self.cobalt, P, rot=(0, math.pi / 2, 0), verts=64, ring=0.9)
            cyl(f"AstroHub{sx}", (sx * (h - 0.03), 0, 0), 0.25, 0.03, self.vermilion, P, rot=(0, math.pi / 2, 0), verts=24)
        # a reconfigurable door on the north wall (flat portal, no tympanum depth in a rotating room)
        for side in (-1, 1):
            box("CubeJamb", (side * (OPEN / 2 + 0.14), h - 0.015, -h + OPEN / 2), (0.28, 0.03, OPEN), self.vermilion, P)
        box("CubeHead", (0, h - 0.015, -h + OPEN + 0.14), (OPEN + 0.56, 0.03, 0.28), self.vermilion, P)
        box("CubeMem", (0, h - 0.04, -h + OPEN / 2), (OPEN, 0.02, OPEN), self.alabaster, P)
        box("CubeLamp", (0, 0, h - 0.06), (1.2, 1.2, 0.06), self.gold_glow, P)
        return P

    def exterior(self):
        """Courtyard beyond the window: arcade round a long pool, domes, palms; warm sun."""
        water = mat("water", "#3D6E8C", rough=0.05, metal=0.0, coat=1.0)
        box("Court", (0, 30, -0.15), (60, 60, 0.3), self.floor)
        box("Pool", (0, 30, 0.02), (6, 40, 0.04), water)
        for side in (-1, 1):
            for k in range(14):
                y = 12 + k * 3
                box(f"Col{side}{k}", (side * 9, y, 2.0), (0.5, 0.5, 4.0), self.stone)
                a = arch_ring(f"Arc{side}{k}", (side * 9, y + 1.5, 4.0), 1.5, 0.35, 0.5, self.stone, axis="x")
                a.rotation_euler = (0, 0, 0)
            box(f"Attic{side}", (side * 9, 32, 6.3), (0.6, 44, 1.2), self.plaster)
            box(f"Roof{side}", (side * 12, 32, 6.5), (6, 44, 0.3), mat("roofT", "#A9553A"))
        for (x, y, r) in ((0, 58, 7), (-16, 50, 4), (15, 47, 3.5)):
            box(f"Drum{x}", (x, y, r * 0.6), (r * 1.6, r * 1.6, r * 1.2), self.stone)
            bpy.ops.mesh.primitive_uv_sphere_add(radius=r, location=(x, y, r * 1.2), segments=48, ring_count=24)
            dome = bpy.context.active_object
            dome.data.materials.append(self.cobalt if x == 0 else self.gold)
            bpy.ops.object.shade_smooth()
        leaf = mat("palm", "#3E6B3A", rough=0.8)
        trunk = mat("trunk", "#7A5A3A")
        for (x, y) in ((-5, 18), (5, 22), (-5, 30), (5, 34)):
            cyl(f"Trunk{x}{y}", (x, y, 3), 0.18, 6, trunk, verts=8)
            for k in range(7):
                l = box(f"Frond{x}{y}{k}", (x, y, 6), (3.2, 0.5, 0.05), leaf)
                l.rotation_euler = (0, math.radians(18), k * math.tau / 7)


# ---- 2 LANTERN ----------------------------------------------------------------------------------------------------

class Lantern(Kit):
    name = "LANTERN"

    def __init__(self):
        super().__init__()
        self.paper = mat("paper", "#F2EBDD", rough=0.9, sss=0.3, emit="#FFD9A8", emit_strength=0.45)
        self.paper_dim = mat("paper_dim", "#B9AD99", rough=0.9)
        self.batten = mat("batten", "#C9B79A", rough=0.7)
        self.ink = mat("ink", "#38363D", rough=0.8)
        self.floor = tex_mat("ash", "brick", "#9C8A70", "#8E7C63", scale=0.9, mortar="#6E604C", rough=0.5, extra=0.3)
        self.persimmon = mat("persimmon", "#E2643B", rough=0.5, emit="#FF7A45", emit_strength=2.5)
        self.persimmon_flat = mat("persimmon_flat", "#E2643B", rough=0.6)
        self.open_light = mat("open_light", "#FFF2DC", emit="#FFE9C6", emit_strength=14.0)
        self.sealed = mat("sealed_paper", "#E8E2D6", rough=0.95)
        self.offline = mat("offline_paper", "#6B6875", rough=0.95)
        self.lamp_lit = mat("lamp_lit", "#FFE2B0", emit="#FFD08A", emit_strength=10.0)
        self.lamp_off = mat("lamp_off", "#B9B4AC", rough=0.9)
        self.exit = mat("exit", "#FFF8EA", emit="#FFF1D6", emit_strength=12.0)

    def _shoji(self, name, plane, coord, u0, u1, v0, v1, o):
        """Translucent paper panel on a batten grid (<= 3 cm proud)."""
        if plane == "x":
            box(f"{name}_p", (coord - o * 0.005, (u0 + u1) / 2, (v0 + v1) / 2), (0.01, u1 - u0, v1 - v0), self.paper)
        else:
            box(f"{name}_p", ((u0 + u1) / 2, coord - o * 0.005, (v0 + v1) / 2), (u1 - u0, 0.01, v1 - v0), self.paper)
        u = u0
        k = 0
        while u <= u1 + 1e-3:
            c = (coord - o * 0.015, u, (v0 + v1) / 2) if plane == "x" else (u, coord - o * 0.015, (v0 + v1) / 2)
            s = (0.03, 0.04, v1 - v0) if plane == "x" else (0.04, 0.03, v1 - v0)
            box(f"{name}_bu{k}", c, s, self.batten)
            u += 0.9
            k += 1
        v = v0
        while v <= v1 + 1e-3:
            c = (coord - o * 0.015, (u0 + u1) / 2, v) if plane == "x" else ((u0 + u1) / 2, coord - o * 0.015, v)
            s = (0.03, u1 - u0, 0.04) if plane == "x" else (u1 - u0, 0.03, 0.04)
            box(f"{name}_bv{v}", c, s, self.batten)
            v += 0.6
        return

    def room(self, W, D, H, holes):
        wall_with_holes("Floor", "z", 0, (-W / 2, W / 2), (0, D), [], self.floor, outward=-1)
        for side, x in (("W", -W / 2), ("E", W / 2)):
            o = -1 if side == "W" else 1
            wall_with_holes(f"Wall{side}", "x", x, (0, D), (0, H), holes.get(side, []), self.paper_dim, outward=o)
            for (u0, u1) in Cloister._segments(0, D, holes.get(side, [])):
                if u1 - u0 > 0.5:
                    self._shoji(f"Sh{side}{u0}", "x", x, u0 + 0.05, u1 - 0.05, 0.1, 3.0, o)
        for side, y in (("S", 0.0), ("N", D)):
            o = -1 if side == "S" else 1
            wall_with_holes(f"Wall{side}", "y", y, (-W / 2, W / 2), (0, H), holes.get(side, []), self.paper_dim, outward=o)
            for (u0, u1) in Cloister._segments(-W / 2, W / 2, holes.get(side, [])):
                if u1 - u0 > 0.5:
                    self._shoji(f"Sh{side}{u0}", "y", y, u0 + 0.05, u1 - 0.05, 0.1, 3.0, o)
        # pleated folded ceiling (accordion of paper prisms, above reach), lit from above through the paper
        n = int(W / 0.8)
        bm = bmesh.new()
        for i in range(n):
            x0, x1 = -W / 2 + i * W / n, -W / 2 + (i + 1) * W / n
            xm = (x0 + x1) / 2
            a = [bm.verts.new((x0, 0, H)), bm.verts.new((xm, 0, H - 0.45)), bm.verts.new((x1, 0, H))]
            b = [bm.verts.new((x0, D, H)), bm.verts.new((xm, D, H - 0.45)), bm.verts.new((x1, D, H))]
            bm.faces.new((a[0], a[1], b[1], b[0]))
            bm.faces.new((a[1], a[2], b[2], b[1]))
        mesh_obj("Pleats", bm, self.paper)
        # a band of light between wall paper and pleats (3.0 .. H-0.45)
        for side, x in (("W", -W / 2), ("E", W / 2)):
            o = -1 if side == "W" else 1
            box(f"Glow{side}", (x - o * 0.01, D / 2, 3.6), (0.01, D, 0.9), mat("glowband", "#FFE2B8", emit="#FFD9A0", emit_strength=3.0))

    def door(self, name, sill, facing, kind, state, label):
        o, f, r, up = door_basis(sill, facing)
        if kind == "F":
            # Fixed: a plain thick folded-paper frame with an ink hairline
            for side in (-1, 1):
                place(box(f"{name}_j{side}", (0, 0, 0), (0.18, 0.03, OPEN + 0.18), self.paper_dim, bevel=0.01), o, f, r, up,
                      (side * (OPEN / 2 + 0.09), 0.015, (OPEN + 0.18) / 2))
            place(box(f"{name}_h", (0, 0, 0), (OPEN + 0.36, 0.03, 0.18), self.paper_dim, bevel=0.01), o, f, r, up,
                  (0, 0.015, OPEN + 0.09))
            for side in (-1, 1):
                place(box(f"{name}_ink{side}", (0, 0, 0), (0.015, 0.032, OPEN), self.ink), o, f, r, up,
                      (side * (OPEN / 2 + 0.008), 0.016, OPEN / 2))
        else:
            # Reconfigurable: an origami frame of glowing persimmon pleats (saw-tooth), lit from within
            for side in (-1, 1):
                for k in range(8):
                    z = 0.15 + k * (OPEN + 0.1) / 8
                    t = place(box(f"{name}_pl{side}{k}", (0, 0, 0), (0.22, 0.03, 0.22), self.persimmon), o, f, r, up,
                              (side * (OPEN / 2 + 0.16), 0.015, z))
                    t.rotation_euler.rotate_axis("Y", math.pi / 4)
            for k in range(10):
                x = -OPEN / 2 - 0.1 + k * (OPEN + 0.2) / 9
                t = place(box(f"{name}_ph{k}", (0, 0, 0), (0.22, 0.03, 0.22), self.persimmon), o, f, r, up,
                          (x, 0.015, OPEN + 0.18))
                t.rotation_euler.rotate_axis("Y", math.pi / 4)
        mem = {"open": self.open_light, "sealed": self.sealed, "offline": self.offline}[state]
        place(box(f"{name}_mem", (0, 0, 0), (OPEN, 0.02, OPEN), mem), o, f, r, up, (0, -0.05, OPEN / 2))
        if state == "sealed":
            for k in (-1, 1):
                l = place(box(f"{name}_crease{k}", (0, 0, 0), (0.01, 0.022, OPEN * 1.38), self.paper_dim), o, f, r, up,
                          (0, -0.035, OPEN / 2))
                l.rotation_euler.rotate_axis("Y", k * math.pi / 4)
        if state == "offline":
            for k in range(6):
                place(box(f"{name}_dash{k}", (0, 0, 0), (0.25, 0.022, 0.03), self.ink), o, f, r, up,
                      (-OPEN / 2 + 0.3 + k * 0.33, -0.035, OPEN / 2))
        # label: a paper tag hanging on a thread
        place(box(f"{name}_thread", (0, 0, 0), (0.005, 0.005, 0.35), self.ink), o, f, r, up, (0.0, 0.04, OPEN + 0.55))
        place(box(f"{name}_tag", (0, 0, 0), (0.42, 0.012, 0.24), self.paper_dim), o, f, r, up, (0.0, 0.05, OPEN + 0.3))
        label_text(f"{name}_label", label, 0.13, self.ink, o, f, r, up, (0, 0.058, OPEN + 0.3))
        return o, f, r, up

    def power_lamp(self, name, at, lit):
        bpy.ops.mesh.primitive_uv_sphere_add(radius=0.17, location=at, segments=24, ring_count=12)
        s = bpy.context.active_object
        s.scale = (1, 1, 1.25)
        s.data.materials.append(self.lamp_lit if lit else self.lamp_off)
        bpy.ops.object.shade_smooth()

    def cable(self, name, pts):
        thread = mat("thread", "#C2452A", rough=0.6)
        for i in range(len(pts) - 1):
            a, b = Vector(pts[i]), Vector(pts[i + 1])
            d = b - a
            box(f"{name}_{i}", (a + b) / 2, (max(abs(d.x), 0.012), max(abs(d.y), 0.012), max(abs(d.z), 0.012)), thread)

    def box_obj(self, at):
        box("PaperBox", (at[0], at[1], 0.5), (1, 1, 1), self.paper_dim, bevel=0.01)
        for k in (-1, 1):
            l = box(f"BoxCrease{k}", (at[0], at[1] - 0.505, 0.5), (1.38, 0.01, 0.012), self.ink)
            l.rotation_euler = (0, k * math.pi / 4, 0)

    def tray_plate(self, at):
        x, y = at
        for (cx, cy, sx, sy) in ((0, -0.8, 1.7, 0.08), (0, 0.8, 1.7, 0.08), (-0.8, 0, 0.08, 1.7), (0.8, 0, 0.08, 1.7)):
            box(f"Tray{cx}{cy}", (x + cx, y + cy, 0.04), (sx, sy, 0.08), self.batten)
        for k in range(12):
            l = box(f"Fan{k}", (x, y, 0.02 + k * 0.0005), (1.1, 0.12, 0.02), self.persimmon_flat)
            l.rotation_euler = (0, 0, k * math.pi / 12)

    def exit_pad(self, at):
        cyl("ExitDisc", (at[0], at[1], 0.01), 1.1, 0.02, self.exit, verts=64)
        for k in range(16):
            l = box(f"ExitRay{k}", (at[0], at[1], 0.022), (2.6, 0.02, 0.004), self.batten)
            l.rotation_euler = (0, 0, k * math.pi / 16)

    def cube_room(self, s):
        P = bpy.data.objects.new("Cube", None)
        link(P)
        h = s / 2
        for (c, sz) in (((0, 0, -h - T / 2), (s + 2 * T, s + 2 * T, T)), ((0, 0, h + T / 2), (s + 2 * T, s + 2 * T, T)),
                        ((-h - T / 2, 0, 0), (T, s, s)), ((h + T / 2, 0, 0), (T, s, s)), ((0, h + T / 2, 0), (s, T, s)),
                        ((0, -h - T / 2, 0), (s, T, s))):
            box("CubeFace", c, sz, self.paper, P)
        grid = 1.0
        for k in range(int(s / grid) + 1):
            u = -h + k * grid
            for (c, sz) in (((u, 0, -h + 0.015), (0.03, s, 0.03)), ((0, u, -h + 0.015), (s, 0.03, 0.03)),
                            ((u, 0, h - 0.015), (0.03, s, 0.03)), ((0, u, h - 0.015), (s, 0.03, 0.03)),
                            ((-h + 0.015, u, 0), (0.03, 0.03, s)), ((-h + 0.015, 0, u), (0.03, s, 0.03)),
                            ((h - 0.015, u, 0), (0.03, 0.03, s)), ((h - 0.015, 0, u), (0.03, s, 0.03)),
                            ((u, h - 0.015, 0), (0.03, 0.03, s)), ((0, h - 0.015, u), (s, 0.03, 0.03))):
                box("CubeBatten", c, sz, self.batten, P)
        # safety band: persimmon triangular pleats (flat), round the axis
        for k in range(int(s / 0.5)):
            u = -h + 0.25 + k * 0.5
            for (c, ax) in (((0, u, -h + 0.02), "X"), ((0, u, h - 0.02), "X"), ((0, h - 0.02, u), "Y")):
                t = box("BandPleat", c, (0.9, 0.35, 0.02) if ax == "X" else (0.9, 0.02, 0.35), self.persimmon_flat, P)
                t.rotation_euler = (0, 0, math.pi / 4) if ax == "X" else (0, math.pi / 4, 0)
        for sx in (-1, 1):
            for k in range(16):
                l = box(f"AxisFan{sx}{k}", (sx * (h - 0.02), 0, 0), (0.02, 2.4, 0.16), self.persimmon, P)
                l.rotation_euler = (k * math.pi / 16, 0, 0)
        box("CubeMemN", (0, h - 0.03, -h + OPEN / 2), (OPEN, 0.02, OPEN), self.sealed, P)
        for side in (-1, 1):
            box("CubeDoorJ", (side * (OPEN / 2 + 0.12), h - 0.02, -h + OPEN / 2), (0.24, 0.03, OPEN), self.persimmon, P)
        return P

    def exterior(self):
        """Layered paper mountains in mist, floating lanterns."""
        for k, (dist, height, col) in enumerate(((30, 9, "#C9C4D6"), (55, 16, "#D8D2E0"), (90, 26, "#E6E1EA"),
                                                 (140, 40, "#EFEBF0"))):
            bm = bmesh.new()
            pts = []
            n = 40
            for i in range(n + 1):
                x = -160 + 320 * i / n
                y = height * (0.55 + 0.45 * math.sin(i * 0.9 + k) * math.cos(i * 0.37 + k * 2))
                pts.append((x, y))
            vs_top = [bm.verts.new((x, dist, z)) for (x, z) in pts]
            vs_bot = [bm.verts.new((x, dist, -5)) for (x, _) in pts]
            for i in range(n):
                bm.faces.new((vs_bot[i], vs_bot[i + 1], vs_top[i + 1], vs_top[i]))
            mesh_obj(f"Ridge{k}", bm, mat(f"ridge{k}", col, rough=1.0, emit=col, emit_strength=0.6))
        for (x, y, z) in ((-6, 18, 6), (4, 24, 9), (10, 34, 5), (-12, 40, 11), (0, 46, 14), (14, 60, 8)):
            bpy.ops.mesh.primitive_uv_sphere_add(radius=0.6, location=(x, y, z), segments=24, ring_count=12)
            s = bpy.context.active_object
            s.scale = (1, 1, 1.3)
            s.data.materials.append(self.lamp_lit)


# ---- 3 ARCHIVE ----------------------------------------------------------------------------------------------------

class Archive(Kit):
    name = "ARCHIVE"

    def __init__(self):
        super().__init__()
        self.walnut = mat("walnut", "#3B2A20", rough=0.55)
        self.drawer = mat("drawer", "#5A3E2B", rough=0.5)
        self.card = mat("card", "#EDE3CC", rough=0.8)
        self.brass = mat("brass", "#C49A45", rough=0.3, metal=1.0)
        self.iron = mat("iron", "#2E3236", rough=0.5, metal=0.8)
        self.oxblood = mat("oxblood", "#6E2A2A", rough=0.6)
        self.floor = tex_mat("parquet", "brick", "#7A5235", "#6B4630", scale=2.2, mortar="#3B2A20", rough=0.45, extra=0.5)
        self.amber = mat("amber", "#FFB347", emit="#FFA436", emit_strength=12.0)
        self.amber_off = mat("amber_off", "#4A3A2A", rough=0.3)
        self.open_light = mat("open_light", "#FFE6BE", emit="#FFDFB0", emit_strength=10.0)
        self.shutter = tex_mat("shutter", "stripes", "#3A3F44", "#565C62", scale=6.0, rough=0.5)
        self.hazard = tex_mat("hazard", "stripes", "#E8B531", "#1E1E1E", scale=4.0, rough=0.5)
        self.books = tex_mat("books", "stripes", "#6E2A2A", "#2F4A5A", scale=9.0, rough=0.7)
        self.exit = mat("exit", "#FFF0D0", emit="#FFE2A8", emit_strength=9.0)

    def _drawers(self, name, plane, coord, u0, u1, v0, v1, o):
        if plane == "x":
            box(f"{name}_b", (coord - o * 0.005, (u0 + u1) / 2, (v0 + v1) / 2), (0.01, u1 - u0, v1 - v0), self.walnut)
        else:
            box(f"{name}_b", ((u0 + u1) / 2, coord - o * 0.005, (v0 + v1) / 2), (u1 - u0, 0.01, v1 - v0), self.walnut)
        du, dv = 0.5, 0.32
        nu, nv = int((u1 - u0) / du), int((v1 - v0) / dv)
        for i in range(nu):
            for j in range(nv):
                cu, cv = u0 + (i + 0.5) * du, v0 + (j + 0.5) * dv
                if plane == "x":
                    box(f"{name}_d", (coord - o * 0.015, cu, cv), (0.02, du - 0.03, dv - 0.03), self.drawer)
                    box(f"{name}_c", (coord - o * 0.026, cu, cv + 0.06), (0.004, 0.14, 0.07), self.card)
                    box(f"{name}_k", (coord - o * 0.028, cu, cv - 0.05), (0.01, 0.06, 0.02), self.brass)
                else:
                    box(f"{name}_d", (cu, coord - o * 0.015, cv), (du - 0.03, 0.02, dv - 0.03), self.drawer)
                    box(f"{name}_c", (cu, coord - o * 0.026, cv + 0.06), (0.14, 0.004, 0.07), self.card)
                    box(f"{name}_k", (cu, coord - o * 0.028, cv - 0.05), (0.06, 0.01, 0.02), self.brass)

    def room(self, W, D, H, holes):
        wall_with_holes("Floor", "z", 0, (-W / 2, W / 2), (0, D), [], self.floor, outward=-1)
        for side, x in (("W", -W / 2), ("E", W / 2)):
            o = -1 if side == "W" else 1
            wall_with_holes(f"Wall{side}", "x", x, (0, D), (0, H), holes.get(side, []), self.walnut, outward=o)
            for (u0, u1) in Cloister._segments(0, D, holes.get(side, [])):
                if u1 - u0 > 0.6:
                    self._drawers(f"Dr{side}{u0}", "x", x, u0 + 0.05, u1 - 0.05, 0.05, 2.65, o)
            # book gallery above reach: shelves stand proud (deep), a brass rail
            box(f"Gallery{side}", (x - o * 0.3, D / 2, 3.05), (0.6, D, 0.08), self.walnut)
            box(f"Books{side}", (x - o * 0.15, D / 2, 3.55), (0.28, D, 0.9), self.books)
            box(f"Rail{side}", (x - o * 0.58, D / 2, 3.35), (0.04, D, 0.04), self.brass)
            for k in range(int(D // 2)):
                box(f"Strut{side}{k}", (x - o * 0.3, 1 + k * 2, 3.25), (0.04, 0.04, 0.4), self.brass)
        for side, y in (("S", 0.0), ("N", D)):
            o = -1 if side == "S" else 1
            wall_with_holes(f"Wall{side}", "y", y, (-W / 2, W / 2), (0, H), holes.get(side, []), self.walnut, outward=o)
            for (u0, u1) in Cloister._segments(-W / 2, W / 2, holes.get(side, [])):
                if u1 - u0 > 0.6:
                    self._drawers(f"Dr{side}{u0}", "y", y, u0 + 0.05, u1 - 0.05, 0.05, 2.65, o)
        # iron trusses + coffers + hanging lamps (above reach)
        for k in range(int(D // 2.5) + 1):
            y = 1.25 + k * 2.5
            if y > D:
                continue
            box(f"Chord{k}", (0, y, H - 0.15), (W, 0.12, 0.3), self.iron)
            for j in range(9):
                x = -W / 2 + (j + 0.5) * W / 9
                d = box(f"Diag{k}{j}", (x, y, H - 0.45), (0.06, 0.08, 0.7), self.iron)
                d.rotation_euler = (0, math.radians(35 if j % 2 else -35), 0)
            box(f"Bottom{k}", (0, y, H - 0.75), (W, 0.1, 0.08), self.iron)
            for x in (-W / 4, W / 4):
                box(f"Cord{k}{x}", (x, y, H - 1.2), (0.01, 0.01, 0.9), self.iron)
                cyl(f"Shade{k}{x}", (x, y, H - 1.7), 0.3, 0.2, self.brass, verts=24)
                cyl(f"Bulb{k}{x}", (x, y, H - 1.82), 0.12, 0.06, self.amber, verts=16)
                point(f"Lamp{k}{x}", (x, y, H - 1.95), 120, "#FFB866", radius=0.12)

    def door(self, name, sill, facing, kind, state, label):
        o, f, r, up = door_basis(sill, facing)
        if kind == "F":
            fr = self.iron
            for side in (-1, 1):
                place(box(f"{name}_j{side}", (0, 0, 0), (0.24, 0.03, OPEN + 0.24), fr), o, f, r, up,
                      (side * (OPEN / 2 + 0.12), 0.015, (OPEN + 0.24) / 2))
                for k in range(6):
                    place(cyl(f"{name}_rv{side}{k}", (0, 0, 0), 0.025, 0.02, self.iron, verts=8), o, f, r, up,
                          (side * (OPEN / 2 + 0.12), 0.035, 0.2 + k * 0.4)).rotation_euler.rotate_axis("X", math.pi / 2)
            place(box(f"{name}_h", (0, 0, 0), (OPEN + 0.48, 0.03, 0.24), fr), o, f, r, up, (0, 0.015, OPEN + 0.12))
        else:
            # Reconfigurable: brass gear-tooth frame with amber dial indicators — a mechanism you can operate
            for side in (-1, 1):
                place(box(f"{name}_j{side}", (0, 0, 0), (0.26, 0.03, OPEN + 0.26), self.brass), o, f, r, up,
                      (side * (OPEN / 2 + 0.13), 0.015, (OPEN + 0.26) / 2))
                for k in range(9):
                    place(box(f"{name}_tooth{side}{k}", (0, 0, 0), (0.08, 0.03, 0.1), self.brass), o, f, r, up,
                          (side * (OPEN / 2 + 0.3), 0.015, 0.15 + k * 0.27))
            place(box(f"{name}_h", (0, 0, 0), (OPEN + 0.52, 0.03, 0.26), self.brass), o, f, r, up, (0, 0.015, OPEN + 0.13))
            for k in (-1, 0, 1):
                dial = cyl(f"{name}_dial{k}", (0, 0, 0), 0.13, 0.03, self.amber, verts=24)
                place(dial, o, f, r, up, (k * 0.55, 0.035, OPEN + 0.13))
                dial.rotation_euler.rotate_axis("X", math.pi / 2)
            gear = cyl(f"{name}_gear", (0, 0, 0), 0.45, 0.04, self.brass, verts=16)
            place(gear, o, f, r, up, (OPEN / 2 + 0.35, 0.03, OPEN + 0.4))
            gear.rotation_euler.rotate_axis("X", math.pi / 2)
        if state == "open":
            place(box(f"{name}_mem", (0, 0, 0), (OPEN, 0.02, OPEN), self.open_light), o, f, r, up, (0, -0.05, OPEN / 2))
        else:
            place(box(f"{name}_mem", (0, 0, 0), (OPEN, 0.02, OPEN), self.shutter), o, f, r, up, (0, -0.05, OPEN / 2))
            if state == "offline":
                place(box(f"{name}_haz", (0, 0, 0), (OPEN, 0.024, 0.18), self.hazard), o, f, r, up, (0, -0.035, OPEN / 2))
        place(box(f"{name}_plaque", (0, 0, 0), (0.6, 0.02, 0.22), self.brass), o, f, r, up, (0, 0.04, OPEN + 0.55))
        label_text(f"{name}_label", label, 0.15, self.oxblood, o, f, r, up, (0, 0.052, OPEN + 0.55))
        return o, f, r, up

    def power_lamp(self, name, at, lit):
        cyl(f"{name}_bulb", at, 0.09, 0.18, self.amber if lit else self.amber_off, verts=16)
        for k in range(4):
            c = box(f"{name}_cage{k}", at, (0.01, 0.2, 0.22), self.iron)
            c.rotation_euler = (0, 0, k * math.pi / 4)

    def cable(self, name, pts):
        for i in range(len(pts) - 1):
            a, b = Vector(pts[i]), Vector(pts[i + 1])
            d = b - a
            box(f"{name}_{i}", (a + b) / 2, (max(abs(d.x), 0.04), max(abs(d.y), 0.04), max(abs(d.z), 0.04)), self.brass)

    def box_obj(self, at):
        box("Trunk", (at[0], at[1], 0.5), (1, 1, 1), self.oxblood, bevel=0.02)
        for z in (0.2, 0.8):
            box(f"TrunkBand{z}", (at[0], at[1], z), (1.02, 1.02, 0.06), self.brass)
        box("TrunkCard", (at[0], at[1] - 0.511, 0.55), (0.3, 0.01, 0.16), self.card)

    def tray_plate(self, at):
        x, y = at
        for (cx, cy, sx, sy) in ((0, -0.8, 1.7, 0.1), (0, 0.8, 1.7, 0.1), (-0.8, 0, 0.1, 1.7), (0.8, 0, 0.1, 1.7)):
            box(f"Tray{cx}{cy}", (x + cx, y + cy, 0.05), (sx, sy, 0.1), self.iron)
        cyl("Plate", (x, y, 0.015), 0.6, 0.03, self.brass, verts=32)
        cyl("PlateDial", (x, y, 0.032), 0.25, 0.01, self.card, verts=32)
        box("PlateNeedle", (x + 0.08, y, 0.04), (0.18, 0.02, 0.01), self.oxblood)

    def exit_pad(self, at):
        cyl("ExitGlow", (at[0], at[1], 0.01), 1.0, 0.02, self.exit, verts=64)
        cyl("ExitRim", (at[0], at[1], 0.012), 1.2, 0.03, self.brass, verts=64, ring=1.0)
        for k in range(12):
            l = box(f"ExitTick{k}", (at[0], at[1], 0.03), (2.3, 0.03, 0.01), self.brass)
            l.rotation_euler = (0, 0, k * math.pi / 12)

    def cube_room(self, s):
        P = bpy.data.objects.new("Cube", None)
        link(P)
        h = s / 2
        for (c, sz) in (((0, 0, -h - T / 2), (s + 2 * T, s + 2 * T, T)), ((0, 0, h + T / 2), (s + 2 * T, s + 2 * T, T)),
                        ((-h - T / 2, 0, 0), (T, s, s)), ((h + T / 2, 0, 0), (T, s, s)), ((0, h + T / 2, 0), (s, T, s)),
                        ((0, -h - T / 2, 0), (s, T, s))):
            box("CubeFace", c, sz, self.walnut, P)
        # drawers on the four faces round the axis (flat, <= 3 cm)
        du = 1.0
        for i in range(int(s / du)):
            for j in range(int(s / 0.5)):
                u, v = -h + (i + 0.5) * du, -h + (j + 0.25) * 0.5 * 2 / 2
                v = -h + (j + 0.5) * 0.5
                for (c, sz) in (((u, v, -h + 0.012), (du - 0.04, 0.46, 0.02)), ((u, v, h - 0.012), (du - 0.04, 0.46, 0.02)),
                                ((u, h - 0.012, v), (du - 0.04, 0.02, 0.46)), ((u, -h + 0.012, v), (du - 0.04, 0.02, 0.46))):
                    box("CubeDrawer", c, sz, self.drawer, P)
        # safety band: a brass rail strip with oxblood chevrons round the axis
        chev = tex_mat("chev", "stripes", "#6E2A2A", "#C49A45", scale=4.0, rough=0.35)
        for (c, sz) in (((0, 0, -h + 0.026), (1.3, s, 0.01)), ((0, 0, h - 0.026), (1.3, s, 0.01)),
                        ((0, h - 0.026, 0), (1.3, 0.01, s)), ((0, -h + 0.026, 0), (1.3, 0.01, s))):
            box("Band", c, sz, chev, P)
        # axis discs: concentric brass gear rings on the two axis walls
        for sx in (-1, 1):
            for (r0, r1, m) in ((3.2, 2.9, self.brass), (2.2, 1.9, self.brass), (1.2, 0.9, self.brass)):
                cyl(f"GearRing{sx}{r0}", (sx * (h - 0.015), 0, 0), r0, 0.03, m, P, rot=(0, math.pi / 2, 0), verts=64, ring=r1)
            for k in range(24):
                t = box(f"GearTooth{sx}{k}", (sx * (h - 0.015), 3.3 * math.cos(k * math.tau / 24), 3.3 * math.sin(k * math.tau / 24)),
                        (0.03, 0.25, 0.25), self.brass, P)
                t.rotation_euler = (k * math.tau / 24, 0, 0)
            cyl(f"Hub{sx}", (sx * (h - 0.02), 0, 0), 0.45, 0.03, self.amber, P, rot=(0, math.pi / 2, 0), verts=24)
        return P

    def exterior(self):
        """A vast atrium of stacked shelving galleries receding, bridges, shafts of light."""
        for level in range(9):
            z = -20 + level * 6
            for side in (-1, 1):
                box(f"Stack{level}{side}", (side * 16, 60, z + 2.5), (6, 120, 5), self.books)
                box(f"Floor{level}{side}", (side * 12.5, 60, z), (3, 120, 0.3), self.walnut)
                box(f"Railx{level}{side}", (side * 11, 60, z + 1.0), (0.05, 120, 0.05), self.brass)
            if level % 2 == 0:
                for k in range(4):
                    box(f"Bridge{level}{k}", (0, 15 + k * 25 + level * 2, z), (22, 2, 0.3), self.iron)
        for k in range(6):
            area(f"Shaft{k}", (0, 15 + k * 20, 40), 4, 30000, "#FFD7A0", size_y=4)
        for level in range(0, 9, 2):
            for k in range(5):
                point(f"Glow{level}{k}", (0, 12 + k * 22, -20 + level * 6 + 3), 2500, "#FFB866", radius=1.0)


# ------------------------------------------------------------------------------------------------ shots

KITS = {1: Cloister, 2: Lantern, 3: Archive}


def lighting(kit, shot):
    if isinstance(kit, Cloister):
        world_gradient("#9CC3DE", "#F4E2C2", "#C79B6B", strength=0.8)
        sun((52, 0, 35), 4.5, "#FFE4BE", angle=1.5)
    elif isinstance(kit, Lantern):
        world_gradient("#9C98AE", "#D9D0C8", "#6E6878", strength=0.35)
        sun((60, 0, -20), 0.4, "#FFF4E6", angle=12)
    else:
        world_gradient("#2A2420", "#4A3A2C", "#1A1512", strength=0.25)
        sun((70, 0, 30), 0.6, "#FFD9A0", angle=3)
    if isinstance(kit, Archive):
        freestyle(1.6, "#120D0A", crease=140)
    elif isinstance(kit, Lantern):
        freestyle(0.8, "#8E8794", crease=150)


def shot_room(kit):
    W, D, H = 10.0, 12.0, 5.0
    holes = {"N": [(-2.5 - OPEN / 2, -2.5 + OPEN / 2, 0, OPEN), (2.5 - OPEN / 2, 2.5 + OPEN / 2, 0, OPEN)],
             "E": [(7.0 - OPEN / 2, 7.0 + OPEN / 2, 0, OPEN)],
             "W": [(5.0 - 1.5, 5.0 + 1.5, 1.0, 3.0)]}
    kit.room(W, D, H, holes)
    kit.door("DoorF", (-2.5, D, 0), (0, -1, 0), "F", "open", "C-01")
    kit.door("DoorR", (2.5, D, 0), (0, -1, 0), "R", "sealed", "C-02")
    kit.door("DoorO", (W / 2, 7.0, 0), (-1, 0, 0), "R", "offline", "C-03")
    kit.power_lamp("LampO", (W / 2 - 0.15, 7.0, OPEN + 0.95), False)
    kit.power_lamp("LampR", (2.5, D - 0.15, OPEN + 0.95), True)
    kit.cable("Cable", [(W / 2 - 0.02, 5.6, 0.02), (W / 2 - 0.02, 4.6, 0.02), (3.3, 4.6, 0.02)])
    kit.tray_plate((2.4, 4.6))
    kit.box_obj((-2.8, 7.4))
    kit.exit_pad((-1.6, 4.6))
    # behind the open membrane: a hint of the connected room's light
    area("BeyondF", (-2.5, D + 1.5, 1.2), 2.0, 300, "#FFE1B0", rot=(math.radians(-90), 0, 0))
    lighting(kit, 1)
    if isinstance(kit, Cloister):
        area("Fill", (0, 6, 4.5), 6, 400, "#FFE9CC", rot=(0, 0, 0))
    elif isinstance(kit, Lantern):
        area("Fill", (0, 6, 4.4), 8, 150, "#FFF2E0")
    camera((0.6, 0.6, 1.65), (-0.2, 12, 2.1), lens=17)


def shot_cube(kit):
    s = 8.0
    P = kit.cube_room(s)
    P.location = (0, 0, s / 2)
    P.rotation_euler = (math.radians(45), 0, 0)
    lighting(kit, 2)
    for o in list(bpy.data.objects):
        if o.type == "LIGHT" and o.data.type == "SUN":
            o.data.energy *= 0.0
    if isinstance(kit, Cloister):
        point("CubeLamp", (0, 0, 6.5), 900, "#FFE2B4", radius=0.8)
    elif isinstance(kit, Lantern):
        point("CubeLamp", (0, 0, 4.5), 180, "#FFEBD0", radius=1.5)
    else:
        point("CubeLamp", (0, 0, 6.0), 700, "#FFB866", radius=0.3)
        point("CubeLamp2", (2.5, 2.5, 2.0), 150, "#FFB866", radius=0.2)
    # look at the +X axis wall: the disc stays put while the room's planes stand at 45 deg round it
    camera((-2.6, -1.2, 2.2), (4.0, 0.3, 4.0), lens=15)


def shot_window(kit):
    W, D, H = 8.0, 6.0, 5.0
    holes = {"N": [(-1.8, 1.8, 0.9, 3.6)]}
    kit.room(W, D, H, holes)
    # window frame + glass
    glass = mat("glass", "#FFFFFF", rough=0.02, transmission=1.0, alpha=1.0)
    frame = getattr(kit, "stone", None) or getattr(kit, "batten", None) or getattr(kit, "iron")
    for (c, sz) in (((-1.85, D, 2.25), (0.1, 0.3, 2.8)), ((1.85, D, 2.25), (0.1, 0.3, 2.8)),
                    ((0, D, 0.85), (3.8, 0.3, 0.1)), ((0, D, 3.65), (3.8, 0.3, 0.1)), ((0, D, 2.25), (0.06, 0.3, 2.7))):
        box("WinFrame", c, sz, frame)
    kit.exterior()
    lighting(kit, 3)
    if isinstance(kit, Archive):
        point("Desk", (2.5, 2.0, 1.4), 120, "#FFB866")
        point("Desk2", (-2.5, 3.0, 2.0), 90, "#FFB866")
        bpy.context.scene.world.node_tree.nodes["Background"].inputs["Strength"].default_value = 1.2
    elif isinstance(kit, Cloister):
        area("Fill", (0, 3, 4.6), 6, 350, "#FFE9CC")
    camera((0.8, 0.8, 1.65), (-0.1, 6.0, 2.6), lens=18)


def main():
    reset()
    kit = KITS[DIRECTION]()
    {1: shot_room, 2: shot_cube, 3: shot_window}[SHOT](kit)
    sc = bpy.context.scene
    sc.render.filepath = OUT
    bpy.ops.render.render(write_still=True)
    print(f"[s13] wrote {OUT} ({kit.name} shot {SHOT}), objects {len(bpy.data.objects)}")


main()
