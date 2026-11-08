"""Engine-equivalent preview of any compiled room (generalises preview_compiled.py): Room.fbx + Light.exr as
emission = lightmap x vertex albedo, AgX MHC view, from a free camera (Blender axes: x = Unity x, y = Unity z).

Blender -b --factory-startup -P Tools/Blender/hero/tools/preview_room.py -- <compiled room dir> <out.png>
        --cam px,py,pz --look lx,ly,lz [--lens 16] [--level] [--res 1280x720] [--exposure 0.25]
"""
import os
import sys

import bpy
from mathutils import Vector

a = sys.argv[sys.argv.index("--") + 1:]
folder, out = os.path.abspath(a[0]), os.path.abspath(a[1])


def opt(k, d=None):
    return a[a.index(k) + 1] if k in a else d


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
sc.view_settings.exposure = float(opt("--exposure", "0.25"))
sc.world = bpy.data.worlds.new("W")
sc.world.use_nodes = True
sc.world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.45, 0.6, 0.85, 1)
bpy.ops.import_scene.fbx(filepath=os.path.join(folder, "Room.fbx"))
img = bpy.data.images.load(os.path.join(folder, "Light.exr"))
m = bpy.data.materials.new("Engine")
m.use_nodes = True
nt = m.node_tree
for n in list(nt.nodes):
    if n.bl_idname != "ShaderNodeOutputMaterial":
        nt.nodes.remove(n)
tex = nt.nodes.new("ShaderNodeTexImage")
tex.image = img
col = nt.nodes.new("ShaderNodeVertexColor")
col.layer_name = "Albedo"
mul = nt.nodes.new("ShaderNodeMix")
mul.data_type, mul.blend_type = "RGBA", "MULTIPLY"
mul.inputs["Factor"].default_value = 1.0
nt.links.new(tex.outputs["Color"], mul.inputs["A"])
nt.links.new(col.outputs["Color"], mul.inputs["B"])
em = nt.nodes.new("ShaderNodeEmission")
nt.links.new(mul.outputs["Result"], em.inputs["Color"])
nt.links.new(em.outputs["Emission"], nt.nodes["Material Output"].inputs["Surface"])
for o in bpy.data.objects:
    if o.type == "MESH":
        o.data.materials.clear()
        o.data.materials.append(m)
cd = bpy.data.cameras.new("C")
cd.lens = float(opt("--lens", "16"))
co = bpy.data.objects.new("C", cd)
sc.collection.objects.link(co)
co.location = vec(opt("--cam"))
d = vec(opt("--look")) - co.location
if "--level" in a:
    d.z = 0
co.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
sc.camera = co
sc.render.filepath = out
bpy.ops.render.render(write_still=True)
