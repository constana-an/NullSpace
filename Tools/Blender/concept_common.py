"""Shared helpers for the Blender concept renders (chapter art directions): Cycles setup, materials (flat, CC0
textured box-projected, window glass), boxes / cylinders / text, walls with holes, sky, sun, haze, camera.
Imported by Tools/Blender/c3_directions.py. Coordinates: x east, y north, z up."""
import math
import os

import bmesh
import bpy
from mathutils import Euler, Vector

PREVIEW = False
TEX = "."
T = 0.25
OPEN = 2.2
W, D, H = 8.0, 10.0, 4.0


def hexc(h, a=1.0):
    h = h.lstrip("#")
    srgb = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return (*[c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in srgb], a)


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
    sc.cycles.samples = 32 if PREVIEW else 128
    sc.cycles.use_denoising = True
    sc.cycles.max_bounces = 8
    sc.render.resolution_x, sc.render.resolution_y = (960, 540) if PREVIEW else (1920, 1080)
    sc.view_settings.view_transform = "AgX"
    sc.view_settings.look = "AgX - Medium High Contrast"
    sc.world = bpy.data.worlds.new("World")
    return sc


# ------------------------------------------------------------------------------------------------ materials

def principled(name):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    return m, m.node_tree, m.node_tree.nodes["Principled BSDF"]


def flat(name, color, rough=0.6, metal=0.0, emit=None, strength=0.0, coat=0.0, alpha=1.0, transmission=0.0):
    m, nt, b = principled(name)
    b.inputs["Base Color"].default_value = hexc(color)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    b.inputs["Coat Weight"].default_value = coat
    b.inputs["Alpha"].default_value = alpha
    b.inputs["Transmission Weight"].default_value = transmission
    if emit:
        b.inputs["Emission Color"].default_value = hexc(emit)
        b.inputs["Emission Strength"].default_value = strength
    return m


def window_glass(name, tint="#DDE8E6"):
    """Transparent to shadow rays (so the sun gets in), with a faint reflection."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.remove(nt.nodes["Principled BSDF"])
    tr = nt.nodes.new("ShaderNodeBsdfTransparent")
    tr.inputs["Color"].default_value = hexc(tint)
    gl = nt.nodes.new("ShaderNodeBsdfGlossy")
    gl.inputs["Roughness"].default_value = 0.02
    mix = nt.nodes.new("ShaderNodeMixShader")
    mix.inputs["Fac"].default_value = 0.08
    nt.links.new(tr.outputs[0], mix.inputs[1])
    nt.links.new(gl.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], nt.nodes["Material Output"].inputs["Surface"])
    return m


def textured(name, tex_id, metres, tint=None, tint_mix=1.0, rough_scale=1.0, coat=0.0, bump=0.3):
    """Box-projected ambientCG material in object space; one texture tile = `metres` m."""
    m, nt, b = principled(name)
    folder = os.path.join(TEX, tex_id)
    def img(kind, colour=True):
        p = os.path.join(folder, f"{tex_id}_1K-JPG_{kind}.jpg")
        if not os.path.exists(p):
            return None
        n = nt.nodes.new("ShaderNodeTexImage")
        n.image = bpy.data.images.load(p)
        if not colour:
            n.image.colorspace_settings.name = "Non-Color"
        n.projection = "BOX"
        n.projection_blend = 0.2
        nt.links.new(mapping.outputs["Vector"], n.inputs["Vector"])
        return n
    coord = nt.nodes.new("ShaderNodeTexCoord")
    mapping = nt.nodes.new("ShaderNodeMapping")
    mapping.inputs["Scale"].default_value = (1 / metres,) * 3
    nt.links.new(coord.outputs["Object"], mapping.inputs["Vector"])
    col = img("Color")
    if tint:
        mix = nt.nodes.new("ShaderNodeMix")
        mix.data_type = "RGBA"
        mix.blend_type = "MULTIPLY" if tint_mix >= 0 else "MIX"
        mix.inputs["Factor"].default_value = abs(tint_mix)
        a_in = [i for i in mix.inputs if i.name == "A" and i.type == "RGBA"][0]
        b_in = [i for i in mix.inputs if i.name == "B" and i.type == "RGBA"][0]
        out = [o for o in mix.outputs if o.name == "Result" and o.type == "RGBA"][0]
        nt.links.new(col.outputs["Color"], a_in)
        b_in.default_value = hexc(tint)
        nt.links.new(out, b.inputs["Base Color"])
    else:
        nt.links.new(col.outputs["Color"], b.inputs["Base Color"])
    rough = img("Roughness", colour=False)
    if rough:
        mul = nt.nodes.new("ShaderNodeMath")
        mul.operation = "MULTIPLY"
        mul.inputs[1].default_value = rough_scale
        nt.links.new(rough.outputs["Color"], mul.inputs[0])
        nt.links.new(mul.outputs["Value"], b.inputs["Roughness"])
    nrm = img("NormalGL", colour=False)
    if nrm:
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nm.inputs["Strength"].default_value = bump
        nt.links.new(nrm.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], b.inputs["Normal"])
    b.inputs["Coat Weight"].default_value = coat
    b.inputs["Coat Roughness"].default_value = 0.15
    return m


# ------------------------------------------------------------------------------------------------ geometry helpers

def link(ob):
    bpy.context.scene.collection.objects.link(ob)
    return ob


def box(name, center, size, material, rot=None, bevel=0.0):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = link(bpy.data.objects.new(name, me))
    ob.data.materials.append(material)
    ob.location = Vector(center)
    if rot:
        ob.rotation_euler = Euler(rot)
    if bevel:
        mod = ob.modifiers.new("bevel", "BEVEL")
        mod.width = bevel
        mod.segments = 2
    return ob


def cyl(name, center, radius, depth, material, rot=(0, 0, 0), verts=32):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=verts, radius1=radius, radius2=radius, depth=depth)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    ob = link(bpy.data.objects.new(name, me))
    ob.data.materials.append(material)
    ob.location = Vector(center)
    ob.rotation_euler = Euler(rot)
    return ob


def text(name, body, center, size, material, rot, extrude=0.003, font=None):
    cu = bpy.data.curves.new(name, "FONT")
    cu.body = body
    cu.size = size
    cu.align_x = "CENTER"
    cu.align_y = "CENTER"
    cu.extrude = extrude
    if font:
        cu.font = font
    ob = link(bpy.data.objects.new(name, cu))
    ob.data.materials.append(material)
    ob.location = Vector(center)
    ob.rotation_euler = Euler(rot)
    return ob


def wall_with_holes(name, plane, coord, u_range, v_range, holes, material, outward=1, thickness=T):
    """Slab in plane 'x' (u=y, v=z) or 'y' (u=x, v=z) or 'z' (u=x, v=y) with rectangular holes (u0, u1, v0, v1)."""
    holes = [(h[0], h[1], max(h[2], v_range[0]), min(h[3], v_range[1])) for h in holes if h[3] > v_range[0] and h[2] < v_range[1]]
    us = sorted({u_range[0], u_range[1], *[h[0] for h in holes], *[h[1] for h in holes]})
    vs = sorted({v_range[0], v_range[1], *[h[2] for h in holes], *[h[3] for h in holes]})
    c = coord + outward * thickness / 2
    for i in range(len(us) - 1):
        for j in range(len(vs) - 1):
            cu, cv = (us[i] + us[i + 1]) / 2, (vs[j] + vs[j + 1]) / 2
            if any(h[0] <= cu <= h[1] and h[2] <= cv <= h[3] for h in holes):
                continue
            su, sv = us[i + 1] - us[i], vs[j + 1] - vs[j]
            if plane == "x":
                box(f"{name}_{i}_{j}", (c, cu, cv), (thickness, su, sv), material)
            elif plane == "y":
                box(f"{name}_{i}_{j}", (cu, c, cv), (su, thickness, sv), material)
            else:
                box(f"{name}_{i}_{j}", (cu, cv, c), (su, sv, thickness), material)


def world(strength=1.0):
    w = bpy.context.scene.world
    w.use_nodes = True
    nt = w.node_tree
    sky = nt.nodes.new("ShaderNodeTexSky")
    try:
        sky.sun_elevation = math.radians(28)
        sky.sun_rotation = math.radians(250)
        sky.sun_disc = False
    except Exception:
        pass
    nt.links.new(sky.outputs["Color"], nt.nodes["Background"].inputs["Color"])
    nt.nodes["Background"].inputs["Strength"].default_value = 0.35 * strength


def sun(elev_deg, azim_deg, strength, color):
    l = bpy.data.lights.new("Sun", "SUN")
    l.energy = strength
    l.color = hexc(color)[:3]
    l.angle = math.radians(0.6)
    ob = link(bpy.data.objects.new("Sun", l))
    # light travels along -Z of the object; point it from azimuth/elevation into the room
    ob.rotation_euler = Euler((math.radians(90 - elev_deg), 0, math.radians(azim_deg)), "XYZ")
    return ob


def haze(density):
    """Faint dust in the room so the sun shafts read (the beam mechanic)."""
    m = bpy.data.materials.new("haze")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.remove(nt.nodes["Principled BSDF"])
    v = nt.nodes.new("ShaderNodeVolumePrincipled")
    v.inputs["Density"].default_value = density
    v.inputs["Color"].default_value = hexc("#FFF4E4")
    nt.links.new(v.outputs["Volume"], nt.nodes["Material Output"].inputs["Volume"])
    box("haze", (0, D / 2, H / 2), (W - 0.05, D - 0.05, H - 0.05), m)


def camera(loc, look_at, lens=18.0):
    cam = bpy.data.cameras.new("Cam")
    cam.lens = lens
    cam.clip_end = 500
    ob = link(bpy.data.objects.new("Cam", cam))
    ob.location = Vector(loc)
    ob.rotation_euler = (Vector(look_at) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.camera = ob


