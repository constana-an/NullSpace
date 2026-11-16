"""Quick look at compiled school rooms in Blender (development aid; Unity captures are the evidence).

  Blender -b --factory-startup -P Tools/Blender/school/preview_room.py -- <levelId> <out.png> <eye x,y,z (Unity)> <yaw> <pitch> [roomId ...]

Imports each room's Room.fbx at its level position, shades it like SHD_School_Compiled (texture x tint x Light.exr x
exposure, emissive faces glow, same tone curve) as an emission-only Cycles render, so what you see is the bake.
"""
import json
import math
import os
import sys

import bpy
from mathutils import Euler, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "../../.."))
sys.path.insert(0, HERE)
import spalette as P  # noqa: E402

EXPOSURE = 1.0


def material(room_dir, name):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    col = nt.nodes.new("ShaderNodeVertexColor")
    col.layer_name = "Col"
    uv_tex = nt.nodes.new("ShaderNodeUVMap")
    uv_tex.uv_map = "Tex"
    uv_light = nt.nodes.new("ShaderNodeUVMap")
    uv_light.uv_map = "Light"
    uv_id = nt.nodes.new("ShaderNodeUVMap")
    uv_id.uv_map = "Id"
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(uv_id.outputs["UV"], sep.inputs[0])
    light = nt.nodes.new("ShaderNodeTexImage")
    light.image = bpy.data.images.load(os.path.join(room_dir, "Light.exr"))
    light.image.colorspace_settings.name = "Non-Color"
    light.interpolation = "Linear"
    light.extension = "EXTEND"
    nt.links.new(uv_light.outputs["UV"], light.inputs["Vector"])
    # texture select: sum over ids of (id == k) * tex_k
    acc = None
    for k, (tname, _, _) in enumerate(P.TEXTURES + [("Flat", 1, 1)]):
        if tname == "Flat":
            t_out = None
        else:
            tn = nt.nodes.new("ShaderNodeTexImage")
            tn.image = bpy.data.images.load(os.path.join(ROOT, f"Assets/_Project/Art/Textures/School/TEX_School_{tname}.png"), check_existing=True)
            nt.links.new(uv_tex.outputs["UV"], tn.inputs["Vector"])
            t_out = tn.outputs["Color"]
        cmp = nt.nodes.new("ShaderNodeMath")
        cmp.operation = "COMPARE"
        cmp.inputs[1].default_value = float(k)
        cmp.inputs[2].default_value = 0.25
        nt.links.new(sep.outputs["X"], cmp.inputs[0])
        mix = nt.nodes.new("ShaderNodeMix")
        mix.data_type = "RGBA"
        mix.blend_type = "MULTIPLY"
        mix.inputs["Factor"].default_value = 1.0
        if t_out is not None:
            nt.links.new(t_out, mix.inputs["A"])
        else:
            mix.inputs["A"].default_value = (1, 1, 1, 1)
        nt.links.new(cmp.outputs[0], mix.inputs["B"]) if False else None
        sc = nt.nodes.new("ShaderNodeVectorMath")
        sc.operation = "SCALE"
        nt.links.new(mix.outputs["Result"] if t_out is None else t_out, sc.inputs[0])
        nt.links.new(cmp.outputs[0], sc.inputs["Scale"])
        if acc is None:
            acc = sc.outputs[0]
        else:
            add = nt.nodes.new("ShaderNodeVectorMath")
            add.operation = "ADD"
            nt.links.new(acc, add.inputs[0])
            nt.links.new(sc.outputs[0], add.inputs[1])
            acc = add.outputs[0]
    alb = nt.nodes.new("ShaderNodeVectorMath")
    alb.operation = "MULTIPLY"
    nt.links.new(acc, alb.inputs[0])
    nt.links.new(col.outputs["Color"], alb.inputs[1])
    lit = nt.nodes.new("ShaderNodeVectorMath")
    lit.operation = "MULTIPLY"
    nt.links.new(alb.outputs[0], lit.inputs[0])
    if os.environ.get("PREVIEW_NOLIGHT"):
        lit.inputs[1].default_value = (1, 1, 1)
    else:
        nt.links.new(light.outputs["Color"], lit.inputs[1])
    # mode: 0 baked -> lit; 1 emissive -> tint x 3; 2 unlit -> tint
    m0 = nt.nodes.new("ShaderNodeMath")
    m0.operation = "COMPARE"
    m0.inputs[1].default_value = 0.0
    m0.inputs[2].default_value = 0.25
    nt.links.new(sep.outputs["Y"], m0.inputs[0])
    sel = nt.nodes.new("ShaderNodeMix")
    sel.data_type = "RGBA"
    nt.links.new(m0.outputs[0], sel.inputs["Factor"])
    glow = nt.nodes.new("ShaderNodeVectorMath")
    glow.operation = "SCALE"
    m1 = nt.nodes.new("ShaderNodeMath")
    m1.operation = "COMPARE"
    m1.inputs[1].default_value = 1.0
    m1.inputs[2].default_value = 0.25
    nt.links.new(sep.outputs["Y"], m1.inputs[0])
    k = nt.nodes.new("ShaderNodeMath")
    k.operation = "MULTIPLY_ADD"
    k.inputs[1].default_value = 2.0
    k.inputs[2].default_value = 1.0
    nt.links.new(m1.outputs[0], k.inputs[0])
    nt.links.new(k.outputs[0], glow.inputs["Scale"])
    nt.links.new(alb.outputs[0], glow.inputs[0])
    nt.links.new(glow.outputs[0], sel.inputs["A"])
    nt.links.new(lit.outputs[0], sel.inputs["B"])
    nt.links.new(sel.outputs["Result"], em.inputs["Color"])
    em.inputs["Strength"].default_value = EXPOSURE
    nt.links.new(em.outputs[0], out.inputs["Surface"])
    return m


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    level, out = argv[0], os.path.abspath(argv[1])
    eye = [float(x) for x in argv[2].split(",")]
    yaw, pitch = float(argv[3]), float(argv[4])
    rooms = argv[5:]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.samples = 16
    sc.cycles.max_bounces = 0
    sc.render.resolution_x, sc.render.resolution_y = 1280, 720
    sc.view_settings.view_transform = "AgX"
    sc.view_settings.look = "AgX - Base Contrast"
    w = bpy.data.worlds.new("W")
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs["Color"].default_value = (0.45, 0.6, 0.9, 1)
    sc.world = w
    data = json.load(open(os.path.join(ROOT, f"Assets/_Project/Data/Levels/{level}.json")))
    pos = {r["roomId"]: r["position"] for r in data["rooms"]}
    for rid in rooms:
        d = os.environ.get("PREVIEW_DIR") or os.path.join(ROOT, "Assets/_Project/Art/CompiledSchool", level, rid)
        bpy.ops.import_scene.fbx(filepath=os.path.join(d, "Exterior.fbx" if rid == "Exterior" else "Room.fbx"))
        mat = material(d, rid)
        for o in bpy.context.selected_objects:
            if o.type != "MESH" or not (o.name.startswith("Shell") or o.name.startswith("Exterior")):
                bpy.data.objects.remove(o)
                continue
            p = pos.get(rid, {"x": 0, "y": 0, "z": 0})
            o.location = (p["x"], p["z"], p["y"])
            o.data.materials.clear()
            o.data.materials.append(mat)
    cam = bpy.data.cameras.new("C")
    cam.angle = math.radians(60) * 16 / 9 if False else 2 * math.atan(math.tan(math.radians(30)) * 16 / 9)
    co = bpy.data.objects.new("C", cam)
    co.location = (eye[0], eye[2], eye[1])
    co.rotation_euler = Euler((math.radians(90 + pitch), 0, math.radians(-yaw)), "XYZ")
    sc.collection.objects.link(co)
    sc.camera = co
    sc.render.filepath = out
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    main()
