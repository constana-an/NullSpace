"""Engine-equivalent preview of a compiled room inside Blender (no Unity, no lock): Room.fbx + Light.exr shown as
emission = lightmap x vertex albedo (exactly what SHD_PaperCompiled outputs before post), rendered from a hero camera
through Blender's AgX view (exposure 0.25), so it compares 1:1 with the hero renders.

Blender -b --factory-startup -P Tools/Blender/hero/tools/preview_compiled.py -- <compiled room dir> <shot a|b> <out.png>
"""
import math
import os
import sys

import bpy
from mathutils import Vector

a = sys.argv[sys.argv.index("--") + 1:]
folder, shot, out = os.path.abspath(a[0]), a[1], os.path.abspath(a[2])
EXPOSURE = float(a[3]) if len(a) > 3 else 0.25
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = "CYCLES"
sc.cycles.samples = 16
sc.cycles.use_denoising = False
sc.render.resolution_x, sc.render.resolution_y = 1920, 1080
sc.view_settings.view_transform = "AgX"
sc.view_settings.look = "AgX - Medium High Contrast"
sc.view_settings.exposure = EXPOSURE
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
tex.interpolation = "Linear"
col = nt.nodes.new("ShaderNodeVertexColor")
col.layer_name = "Albedo"
mul = nt.nodes.new("ShaderNodeMix")
mul.data_type = "RGBA"
mul.blend_type = "MULTIPLY"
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
cams = {"a": ((3.25, -3.45, 1.55), (-3.3, 3.5, 1.55), 16.0, 0.13, True),
        "b": ((1.4, -2.9, 1.55), (-0.3, 0.6, 7.0), 13.0, 0.0, False)}
pos, look, lens, shift, level = cams[shot]
cd = bpy.data.cameras.new("C")
cd.lens, cd.shift_y = lens, shift
co = bpy.data.objects.new("C", cd)
sc.collection.objects.link(co)
co.location = pos
d = Vector(look) - Vector(pos)
if level:
    d.z = 0
co.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
sc.camera = co
sc.render.filepath = out
bpy.ops.render.render(write_still=True)
