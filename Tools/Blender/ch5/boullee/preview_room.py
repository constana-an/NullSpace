"""Preview a compiled Boullee room in Blender as SHD_Boullee_Compiled would draw it (albedo x baked light x exposure,
stars emissive, sky unlit), from given cameras. For tuning the bake without a Unity round trip.

  Blender -b --factory-startup -P Tools/Blender/ch5/boullee/preview_room.py -- <compiled room dir> <out prefix>
        [--exposure 2.0] [--cam name:x,y,z,tx,ty,tz,lens ...]     (Blender axes; eye height included)
"""
import math
import os
import sys

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "../../../.."))
sys.path.insert(0, HERE)
import bpal as P  # noqa: E402

MEAN = 0.62
TEXDIR = os.path.join(ROOT, "Assets/_Project/Art/Textures/Boullee")
# the build-tour poses (Tools/BuildTour/c5_boullee.json): feet x, z(north), yaw, pitch(up +) -> Blender cameras
TOUR = {"bay_up": (-1.8, -3.8, 0, 24), "dome": (0, -8, 0, 62), "doors": (-1.2, 1.5, 0, 6), "tiers_south": (0, 7, 180, 22)}


def tour_cam(x, z, yaw, pitch, eye=1.6):
    d = Vector((math.sin(math.radians(yaw)) * math.cos(math.radians(pitch)), math.cos(math.radians(yaw)) * math.cos(math.radians(pitch)),
                math.sin(math.radians(pitch))))
    p = Vector((x, z, eye))
    return (p, p + d, None)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    room_dir, prefix = argv[0], argv[1]
    exposure = float(argv[argv.index("--exposure") + 1]) if "--exposure" in argv else 2.0
    cams = {k: tour_cam(*v) for k, v in TOUR.items()}
    cams["concept"] = (Vector((0.6, -17.8, 11.6)), Vector((0.4, -8.4, 15.1)), 9.0)
    for a in argv:
        if a.startswith("cam="):
            n, v = a[4:].split(":")
            f = [float(x) for x in v.split(",")]
            cams[n] = (Vector(f[0:3]), Vector(f[3:6]), f[6])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(room_dir, "Room.fbx"))
    shell = bpy.data.objects["Shell"]
    # C5M: parts drawn on gameplay renderers (Stone_<fixture>, Conceal_<socket>) are part of the room's look too
    parts = [o for o in bpy.data.objects if o.type == "MESH" and o.name.startswith(("Stone_", "Conceal_", "Roof"))]
    for o in list(bpy.data.objects):
        if o.name != "Shell" and o not in parts:
            bpy.data.objects.remove(o)
    if parts:
        bpy.ops.object.select_all(action="DESELECT")
        for o in parts + [shell]:
            o.select_set(True)
        bpy.context.view_layer.objects.active = shell
        bpy.ops.object.join()
    me = shell.data
    uvn = [u.name for u in me.uv_layers]
    m = bpy.data.materials.new("Prev")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    L = lambda a, b: nt.links.new(a, b)
    def uv(i):
        n = nt.nodes.new("ShaderNodeUVMap"); n.uv_map = uvn[i]; return n.outputs[0]
    def sep(s):
        n = nt.nodes.new("ShaderNodeSeparateXYZ"); L(s, n.inputs[0]); return n.outputs
    ids = sep(uv(2))
    col = nt.nodes.new("ShaderNodeVertexColor"); col.layer_name = me.color_attributes[0].name
    light = nt.nodes.new("ShaderNodeTexImage")
    light.image = bpy.data.images.load(os.path.join(room_dir, "Light.exr"))
    light.image.colorspace_settings.name = "Non-Color"
    light.interpolation = "Linear"
    L(uv(1), light.inputs[0])
    vlrg = sep(uv(1)); vlb = sep(uv(3))
    comb = nt.nodes.new("ShaderNodeCombineXYZ"); L(vlrg[0], comb.inputs[0]); L(vlrg[1], comb.inputs[1]); L(vlb[0], comb.inputs[2])
    def cmp(val, x):
        n = nt.nodes.new("ShaderNodeMath"); n.operation = "COMPARE"; n.inputs[1].default_value = x; n.inputs[2].default_value = 0.5
        L(val, n.inputs[0]); return n.outputs[0]
    def mixc(f, a, b):
        n = nt.nodes.new("ShaderNodeMix"); n.data_type = "RGBA"; L(f, n.inputs[0]); L(a, n.inputs[6]); L(b, n.inputs[7]); return n.outputs[2]
    def mulc(a, b):
        n = nt.nodes.new("ShaderNodeMix"); n.data_type = "RGBA"; n.blend_type = "MULTIPLY"; n.inputs[0].default_value = 1
        L(a, n.inputs[6]); L(b, n.inputs[7]) if not isinstance(b, tuple) else None
        if isinstance(b, tuple): n.inputs[7].default_value = b
        return n.outputs[2]
    # albedo texture by id
    tex = None
    for i, name in enumerate(P.TEXTURES):
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(os.path.join(TEXDIR, f"TEX_Boullee_{name}.png"))
        L(uv(0), t.inputs[0])
        g = mulc(t.outputs[0], (1 / MEAN, 1 / MEAN, 1 / MEAN, 1))
        tex = g if tex is None else mixc(cmp(ids[0], float(i)), tex, g)
    flat = cmp(ids[0], 7.0)
    white = nt.nodes.new("ShaderNodeRGB")
    white.outputs[0].default_value = (1, 1, 1, 1)
    tex = mixc(flat, tex, white.outputs[0])
    alb = mulc(tex, col.outputs[0])
    lit = mixc(cmp(ids[1], 4.0), light.outputs[0], comb.outputs[0])
    c = mulc(alb, lit)
    c = mulc(c, (exposure, exposure, exposure, 1))
    c = mixc(cmp(ids[1], 1.0), c, mulc(col.outputs[0], (12, 12, 12, 1)))
    c = mixc(cmp(ids[1], 2.0), c, col.outputs[0])
    em = nt.nodes.new("ShaderNodeEmission"); L(c, em.inputs[0]); L(em.outputs[0], out.inputs["Surface"])
    me.materials.clear(); me.materials.append(m)
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE"
    sc.render.resolution_x, sc.render.resolution_y = 1280, 720
    sc.view_settings.view_transform = "AgX"
    sc.world = bpy.data.worlds.new("w"); sc.world.color = (0, 0, 0)
    for name, (p, t, lens) in cams.items():
        cd = bpy.data.cameras.new(name)
        if lens:
            cd.lens = lens
        else:
            cd.sensor_fit = "VERTICAL"; cd.angle = math.radians(60)
        cd.clip_end = 300
        co = bpy.data.objects.new(name, cd); sc.collection.objects.link(co)
        co.location = p
        co.rotation_euler = (t - p).to_track_quat("-Z", "Y").to_euler()
        sc.camera = co
        sc.render.filepath = f"{prefix}_{name}.png"
        bpy.ops.render.render(write_still=True)
        print("PREVIEW", sc.render.filepath)


main()
