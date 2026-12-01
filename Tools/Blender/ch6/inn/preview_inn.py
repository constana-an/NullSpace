"""Quick look at compiled SnowInn_v1 output in Blender (not part of the hash): imports Room.fbx / Exterior.fbx folders,
shows albedo x baked light x exposure + emission (what SHD_SnowInn_Compiled draws), renders one camera.

  Blender -b --factory-startup -P Tools/Blender/ch6/inn/preview_inn.py -- <out.png> <camX,camY,camZ> <atX,atY,atZ>
          <lens> <folder> [<folder> <offsetX,offsetY,offsetZ>]...
Folder positions: Unity level position of the room (x, y, z) -> placed at Blender (x, z, y).
"""
import os
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import igeom as G  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:]
out = argv[0]
cam = Vector(map(float, argv[1].split(",")))
at = Vector(map(float, argv[2].split(",")))
lens = float(argv[3])
pairs = argv[4:]
EXPOSURE = float(os.environ.get("EXPOSURE", "1.0"))

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
for i in range(0, len(pairs), 2):
    folder = pairs[i]
    ux, uy, uz = map(float, pairs[i + 1].split(","))
    fbx = [f for f in os.listdir(folder) if f.endswith(".fbx")][0]
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(folder, fbx))
    img = bpy.data.images.load(os.path.join(folder, "Light.exr"))
    m = bpy.data.materials.new("prev")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    o = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    at_ = nt.nodes.new("ShaderNodeAttribute"); at_.attribute_name = "Col"
    uvn = nt.nodes.new("ShaderNodeUVMap"); uvn.uv_map = "Light"
    tex = nt.nodes.new("ShaderNodeTexImage"); tex.image = img; tex.interpolation = "Linear"
    nt.links.new(uvn.outputs[0], tex.inputs[0])
    mul = nt.nodes.new("ShaderNodeVectorMath"); mul.operation = "MULTIPLY"
    nt.links.new(at_.outputs["Color"], mul.inputs[0]); nt.links.new(tex.outputs["Color"], mul.inputs[1])
    sc_ = nt.nodes.new("ShaderNodeVectorMath"); sc_.operation = "SCALE"; sc_.inputs["Scale"].default_value = EXPOSURE
    nt.links.new(mul.outputs[0], sc_.inputs[0])
    ea = nt.nodes.new("ShaderNodeMath"); ea.operation = "MULTIPLY"; ea.inputs[1].default_value = 8.0
    nt.links.new(at_.outputs["Alpha"], ea.inputs[0])
    es = nt.nodes.new("ShaderNodeVectorMath"); es.operation = "SCALE"
    nt.links.new(at_.outputs["Color"], es.inputs[0]); nt.links.new(ea.outputs[0], es.inputs["Scale"])
    add = nt.nodes.new("ShaderNodeVectorMath"); add.operation = "ADD"
    nt.links.new(sc_.outputs[0], add.inputs[0]); nt.links.new(es.outputs[0], add.inputs[1])
    nt.links.new(add.outputs[0], em.inputs["Color"])
    nt.links.new(em.outputs[0], o.inputs["Surface"])
    root = bpy.data.objects.new("root", None)
    sc.collection.objects.link(root)
    root.location = (ux, uz, uy)
    for ob in set(bpy.data.objects) - before - {root}:
        if ob.type == "MESH":
            if ob.name.startswith("Axis_"):
                ob.hide_render = True
            ob.data.materials.clear()
            ob.data.materials.append(m)
        if ob.parent is None and ob is not root:
            ob.parent = root
G.dusk_world(1.0)
sc.render.engine = "BLENDER_EEVEE"
sc.render.resolution_x, sc.render.resolution_y = 1280, 720
sc.view_settings.view_transform = "AgX"
cd = bpy.data.cameras.new("cam")
cd.lens = lens
co = bpy.data.objects.new("cam", cd)
sc.collection.objects.link(co)
co.location = cam
co.rotation_euler = (at - cam).to_track_quat("-Z", "Y").to_euler()
sc.camera = co
sc.render.filepath = out
bpy.ops.render.render(write_still=True)
