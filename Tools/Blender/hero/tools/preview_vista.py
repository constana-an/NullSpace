"""Engine-equivalent preview of a compiled vista: Near.fbx as NearLight x vertex albedo + the panorama's distance haze
(SHD_PaperVista, baked path) over Pano.exr as the world, AgX MHC, from a free camera (Blender axes).

Blender -b --factory-startup -P Tools/Blender/hero/tools/preview_vista.py -- <Vista dir> <out.png>
        [--cam 1.9,-1.7,1.65] [--look 40,3,4.5] [--lens 17] [--exposure 0.05] [--res 1280x720]
        [--room <compiled room dir>]   (also draw that room, lightmap x albedo, at the origin)
"""
import math
import os
import sys

import bpy
from mathutils import Vector

a = sys.argv[sys.argv.index("--") + 1:]
folder, out = os.path.abspath(a[0]), os.path.abspath(a[1])
opt = lambda k, d=None: a[a.index(k) + 1] if k in a else d
vec = lambda s: Vector([float(x) for x in s.split(",")])
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = "CYCLES"
sc.cycles.samples = 16
sc.cycles.use_denoising = False
rx, ry = (int(x) for x in opt("--res", "1280x720").split("x"))
sc.render.resolution_x, sc.render.resolution_y = rx, ry
sc.view_settings.view_transform = "AgX"
sc.view_settings.look = "AgX - Medium High Contrast"
sc.view_settings.exposure = float(opt("--exposure", "0.05"))
w = bpy.data.worlds.new("W")
sc.world = w
w.use_nodes = True
env = w.node_tree.nodes.new("ShaderNodeTexEnvironment")
env.image = bpy.data.images.load(os.path.join(folder, "Pano.exr"))
w.node_tree.links.new(env.outputs["Color"], w.node_tree.nodes["Background"].inputs["Color"])


AMBIENT_FLOOR = tuple(float(x) for x in (opt("--add", "0.30,0.33,0.38") + ",1").split(","))   # = SHD_PaperVista _AmbientAdd


def engine_mat(name, light, haze):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        if n.bl_idname != "ShaderNodeOutputMaterial":
            nt.nodes.remove(n)
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(light)
    col = nt.nodes.new("ShaderNodeVertexColor")
    col.layer_name = "Albedo"
    mul = nt.nodes.new("ShaderNodeMix")
    mul.data_type, mul.blend_type = "RGBA", "MULTIPLY"
    mul.inputs["Factor"].default_value = 1.0
    light_out = tex.outputs["Color"]
    if haze:   # SHD_PaperVista baked path: light = baked + _AmbientAdd (lifts backlit faces / enclosed rims)
        mx = nt.nodes.new("ShaderNodeMix")
        mx.data_type, mx.blend_type = "RGBA", "ADD"
        mx.inputs["Factor"].default_value = 1.0
        nt.links.new(light_out, mx.inputs["A"])
        mx.inputs["B"].default_value = AMBIENT_FLOOR
        light_out = mx.outputs["Result"]
    nt.links.new(light_out, mul.inputs["A"])
    nt.links.new(col.outputs["Color"], mul.inputs["B"])
    src = mul.outputs["Result"]
    if haze:   # f = 1 - exp(-max(d - 15, 0) / 430), colour #C2D7F2
        cam = nt.nodes.new("ShaderNodeCameraData")
        m1 = nt.nodes.new("ShaderNodeMath"); m1.operation = "SUBTRACT"; m1.inputs[1].default_value = 15.0
        m2 = nt.nodes.new("ShaderNodeMath"); m2.operation = "MAXIMUM"; m2.inputs[1].default_value = 0.0
        m3 = nt.nodes.new("ShaderNodeMath"); m3.operation = "MULTIPLY"; m3.inputs[1].default_value = -1 / 430.0
        m4 = nt.nodes.new("ShaderNodeMath"); m4.operation = "EXPONENT"
        m5 = nt.nodes.new("ShaderNodeMath"); m5.operation = "SUBTRACT"; m5.inputs[0].default_value = 1.0
        for x, y in ((cam.outputs["View Distance"], m1.inputs[0]), (m1.outputs[0], m2.inputs[0]),
                     (m2.outputs[0], m3.inputs[0]), (m3.outputs[0], m4.inputs[0]), (m4.outputs[0], m5.inputs[1])):
            nt.links.new(x, y)
        hz = nt.nodes.new("ShaderNodeMix")
        hz.data_type = "RGBA"
        nt.links.new(m5.outputs[0], hz.inputs["Factor"])
        nt.links.new(src, hz.inputs["A"])
        hz.inputs["B"].default_value = (0.539, 0.680, 0.888, 1)   # #C2D7F2 linear
        src = hz.outputs["Result"]
    em = nt.nodes.new("ShaderNodeEmission")
    nt.links.new(src, em.inputs["Color"])
    nt.links.new(em.outputs["Emission"], nt.nodes["Material Output"].inputs["Surface"])
    return m


def load(fbx, mat):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=fbx)
    for o in set(bpy.data.objects) - before:
        if o.type == "MESH":
            o.data.materials.clear()
            o.data.materials.append(mat)


load(os.path.join(folder, "Near.fbx"), engine_mat("Near", os.path.join(folder, "NearLight.exr"), True))
if opt("--room"):
    r = os.path.abspath(opt("--room"))
    load(os.path.join(r, "Room.fbx"), engine_mat("Room", os.path.join(r, "Light.exr"), False))
cd = bpy.data.cameras.new("C")
cd.lens = float(opt("--lens", "17"))
co = bpy.data.objects.new("C", cd)
sc.collection.objects.link(co)
co.location = vec(opt("--cam", "1.9,-1.7,1.65"))
co.rotation_euler = (vec(opt("--look", "40,3,4.5")) - co.location).to_track_quat("-Z", "Y").to_euler()
sc.camera = co
sc.render.filepath = out
bpy.ops.render.render(write_still=True)
