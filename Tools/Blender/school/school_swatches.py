"""Dado colour per floor: a lit swatch sheet (Cycles) for the director to choose a set (spalette.DADO_SETS).

  Blender -b --factory-startup -P Tools/Blender/school/school_swatches.py -- <out dir>
Writes <out dir>/swatch_<set>_<floor>.png (one classroom corner per colour: terrazzo floor, plaster, the dado with its
dark top line, afternoon sun through a steel window from the south-west, sky and bounce light). The sheet is assembled
with PIL by the caller (Tools/Blender/school/swatch_sheet.py).
"""
import math
import os
import sys

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "../../.."))
sys.path.insert(0, HERE)
import spalette as P  # noqa: E402

TEX = os.path.join(ROOT, "Assets/_Project/Art/Textures/School")


def mat(name, key_rgb, texname, metres):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    b.inputs["Roughness"].default_value = 0.7
    tint = nt.nodes.new("ShaderNodeRGB")
    tint.name = "Tint"
    tint.outputs[0].default_value = (*P.lin(key_rgb), 1)
    if texname:
        tc = nt.nodes.new("ShaderNodeTexCoord")
        mp = nt.nodes.new("ShaderNodeMapping")
        mp.inputs["Scale"].default_value = (1 / metres, 1 / metres, 1 / metres)
        nt.links.new(tc.outputs["Object"], mp.inputs["Vector"])
        tx = nt.nodes.new("ShaderNodeTexImage")
        tx.image = bpy.data.images.load(os.path.join(TEX, f"TEX_School_{texname}.png"), check_existing=True)
        tx.projection = "BOX"
        tx.projection_blend = 0.1
        nt.links.new(mp.outputs["Vector"], tx.inputs["Vector"])
        mul = nt.nodes.new("ShaderNodeMix")
        mul.data_type = "RGBA"
        mul.blend_type = "MULTIPLY"
        mul.inputs["Factor"].default_value = 1.0
        nt.links.new(tx.outputs["Color"], mul.inputs["A"])
        nt.links.new(tint.outputs[0], mul.inputs["B"])
        nt.links.new(mul.outputs["Result"], b.inputs["Base Color"])
    else:
        nt.links.new(tint.outputs[0], b.inputs["Base Color"])
    return m


def box(name, c, s, m):
    bpy.ops.mesh.primitive_cube_add(location=c)
    o = bpy.context.active_object
    o.name = name
    o.scale = (s[0] / 2, s[1] / 2, s[2] / 2)
    bpy.ops.object.transform_apply(scale=True)
    o.data.materials.append(m)
    return o


def main():
    out = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
    os.makedirs(out, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    prefs.compute_device_type = "METAL"
    prefs.get_devices()
    for d in prefs.devices:
        d.use = d.type == "METAL"
    sc.cycles.device = "GPU"
    sc.cycles.samples = 96
    sc.cycles.use_denoising = True
    sc.render.resolution_x, sc.render.resolution_y = 480, 360
    sc.view_settings.view_transform = "AgX"
    sc.view_settings.look = "AgX - Base Contrast"
    w = bpy.data.worlds.new("Sky")
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs["Color"].default_value = (0.45, 0.6, 0.9, 1)
    w.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.9
    sc.world = w
    # a 4 x 4 x 4 m corner: west wall (dado faces the camera), south wall with a window, floor, ceiling
    terr = mat("terr", P.srgb("#E4E0D6"), "Terrazzo", 1.6)
    plas = mat("plas", P.srgb("#FFFFFF"), "Plaster", 2.0)
    dado = mat("dado", P.srgb("#5F9E80"), "DadoPaint", 1.5)
    line = mat("line", P.srgb("#335744"), None, 1)
    steel = mat("steel", P.srgb("#6F9F94"), None, 1)
    box("floor", (0, 0, -0.05), (6, 6, 0.1), terr)
    box("ceil", (0, 0, 4.05), (6, 6, 0.1), plas)
    box("west_dado", (-2.05, 0, 0.58), (0.1, 6, 1.16), dado)
    box("west_line", (-2.05, 0, 1.18), (0.1, 6, 0.04), line)
    box("west_plaster", (-2.05, 0, 2.6), (0.1, 6, 2.8), plas)
    box("north", (0, 2.05, 2), (6, 0.1, 4), plas)
    # south wall with a 2.4 x 2.2 window opening from 0.9 m
    for (c, s) in (((-1.6, -2.05, 2), (0.8, 0.1, 4)), ((2.2, -2.05, 2), (1.6, 0.1, 4)), ((0.2, -2.05, 0.45), (2.4, 0.1, 0.9)),
                   ((0.2, -2.05, 3.55), (2.4, 0.1, 0.9))):
        box("south", c, s, plas)
    box("south_dado", (-1.6, -1.99, 0.58), (0.8, 0.02, 1.16), dado)
    for x in (-1.0, 0.2, 1.4):
        box("mullion", (x, -2.05, 2.0), (0.04, 0.06, 2.2), steel)
    sun = bpy.data.lights.new("Sun", "SUN")
    sun.energy = 4.0
    sun.color = (1.0, 0.93, 0.82)
    sun.angle = math.radians(0.6)
    so = bpy.data.objects.new("Sun", sun)
    so.rotation_euler = Vector((0.5, 0.5, -1.0)).normalized().to_track_quat("-Z", "Y").to_euler()
    sc.collection.objects.link(so)
    lamp = bpy.data.lights.new("Batten", "AREA")
    lamp.shape = "RECTANGLE"
    lamp.size, lamp.size_y = 1.2, 0.1
    lamp.energy = 28
    lo = bpy.data.objects.new("Batten", lamp)
    lo.location = (0.3, 0.3, 3.3)
    sc.collection.objects.link(lo)
    cam = bpy.data.cameras.new("C")
    cam.lens = 20
    co = bpy.data.objects.new("C", cam)
    co.location = (1.6, 1.4, 1.5)
    co.rotation_euler = (math.radians(84), 0, math.radians(128))
    sc.collection.objects.link(co)
    sc.camera = co
    for set_name, floors in P.DADO_SETS.items():
        for f, hexc in floors.items():
            rgb = P.srgb(hexc)
            for m_, c in ((dado, rgb), (line, tuple(x * P.DADO_LINE_DARKEN for x in rgb))):
                m_.node_tree.nodes["Tint"].outputs[0].default_value = (*P.lin(c), 1)
            sc.render.filepath = os.path.join(out, f"swatch_{set_name}_{f}.png")
            bpy.ops.render.render(write_still=True)
    print("SWATCHES", out)


if __name__ == "__main__":
    main()
