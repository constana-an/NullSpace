"""Blender room compiler v1 (chapter-3 paper rooms): level JSON + roomId -> baked room for Unity.

  Blender -b --factory-startup -P Tools/Blender/hero/compile_room.py -- <level.json> <roomId> [--res 2048] [--samples 128]

Writes Assets/_Project/Art/Compiled/<levelId>/<roomId>/ :
  Room.fbx       objects "Shell" + "DoorFrame_<socketId>_Baked" (room-local, metres); UV0 = lightmap atlas;
                 vertex colour (sRGB) = per-face paper albedo (tone)
  Light.exr      lighting only (diffuse direct + indirect, no albedo), linear half float
  manifest.json  hash = sha256(level JSON (LF) + roomId + STYLE_VERSION + script version), stats
Shown in Unity by SHD_PaperCompiled: light x vertex albedo x shared tileable fibre (TEX_PaperFibre).
Collision is never here: LevelGameplayBuilder owns it. Membranes, box, tray, EXIT, lamps stay real-time.
"""
import hashlib
import json
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "../../.."))
sys.path.insert(0, HERE)

import bpy  # noqa: E402

STYLE_VERSION = "paper-compiled-1"

if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:]
    LEVEL_JSON, ROOM_ID = os.path.abspath(argv[0]), argv[1]
    RES = int(argv[argv.index("--res") + 1]) if "--res" in argv else 2048
    SAMPLES = int(argv[argv.index("--samples") + 1]) if "--samples" in argv else 128
    # bake rays leaving a surface count as camera rays in Cycles: without this the world's camera-only sky boost
    # (materials.sky camera_strength) would light the bake ~2x brighter and flatten every fold
    sys.argv = [sys.argv[0], "--", "compile", "/tmp/_unused.png", "--skycam", "0.45"]

import build_hero  # noqa: E402
import layout as L  # noqa: E402


def _lf(path):
    with open(path, "rb") as f:
        return f.read().replace(b"\r\n", b"\n")


def script_version():
    h = hashlib.sha256()
    for name in sorted(n for n in os.listdir(HERE) if n.endswith(".py")):
        h.update(name.encode() + b"\n" + _lf(os.path.join(HERE, name)) + b"\n")
    return h.hexdigest()


def room_hash(level_json, room_id):
    h = hashlib.sha256()
    h.update(_lf(level_json) + b"\n" + room_id.encode() + b"\n" + STYLE_VERSION.encode() + b"\n" +
             script_version().encode())
    return h.hexdigest()


def albedo_hex(mat):
    return mat.get("albedo", "#808080")


def main():
    t0 = time.time()
    level, room = L.load(LEVEL_JSON, ROOM_ID)
    out = os.path.join(ROOT, "Assets/_Project/Art/Compiled", level["levelId"], ROOM_ID)
    os.makedirs(out, exist_ok=True)
    bh = build_hero
    sc = bh.common.reset(False)
    sc.cycles.samples = SAMPLES
    P = bh.materials.palette()
    bh.room_shell.build_floor(P)
    _, ringA = bh.room_shell.build_walls(P)
    bh.vault.build_vault(P, ringA)
    import doors
    import vista
    doors.build(P, "compile")
    if L.WINDOW["wall"]:
        vista.window(P)
    bh.lights(sc)
    # the exterior exists in game (near cubes + panorama): bake with it so the sky is occluded the same way
    import vista_compile
    vista_compile.populate(level)
    occluders = {o for o in bpy.data.objects if o.type == "MESH" and o.data.name.startswith(("VNear", "VFar"))}

    meshes = [o for o in bpy.data.objects if o.type == "MESH" and o not in occluders]
    plugs = [o for o in meshes if o.name.startswith("BakePlug_")]
    groups = {"Shell": []}
    for d in L.DOORS:
        groups[f"DoorFrame_{d['socket']}_Baked"] = []
    allowed = ("Floor", "Walls", "Vault", "SkyShaft", "Band_", "BandEdge_", "Head_", "Sill_", "Frame_", "Reveal_",
               "WindowSplay", "WinFrame_")
    stray = [o.name for o in meshes if o not in plugs and not o.name.startswith(allowed)]
    if stray:
        raise RuntimeError(f"compile_room: unexpected objects in the room build: {stray}")
    for o in meshes:
        if o in plugs:
            continue
        key = "Shell"
        for d in L.DOORS:
            if o.name in (f"Band_{d['id']}", f"BandEdge_{d['id']}") or (
                    o.name.startswith("Frame_") and o.name.endswith("_" + d["id"])):
                key = f"DoorFrame_{d['socket']}_Baked"
        groups[key].append(o)
    import bmesh
    finals = []
    for name, objs in groups.items():
        if not objs:
            continue
        for o in objs:
            for m in list(o.modifiers):
                if m.type == "SOLIDIFY":
                    o.modifiers.remove(m)
        bpy.ops.object.select_all(action="DESELECT")
        for o in objs:
            o.select_set(True)
        bpy.context.view_layer.objects.active = objs[0]
        bpy.ops.object.convert(target="MESH")
        if len(objs) > 1:
            bpy.ops.object.join()
        ob = bpy.context.active_object
        ob.name = ob.data.name = name
        # the shading normals ARE the design (tilted panels, crisp folds): keep them across the face deletion
        # (a bmesh round trip drops custom normals and the bake would see smooth, averaged normals)
        me0 = ob.data
        key = lambda co, c: (round(co.x, 4), round(co.y, 4), round(co.z, 4), round(c.x, 3), round(c.y, 3), round(c.z, 3))
        keep = {}
        for p in me0.polygons:
            for li in p.loop_indices:
                keep[key(me0.vertices[me0.loops[li].vertex_index].co, p.center)] = me0.corner_normals[li].vector.copy()
        bm = bmesh.new()
        bm.from_mesh(me0)
        hidden = [f for f in bm.faces if (f.normal.z < -0.99 and f.calc_center_median().z < 0.05)
                  or f.calc_center_median().z < -0.001]
        bmesh.ops.delete(bm, geom=hidden, context="FACES")
        bm.to_mesh(me0)
        bm.free()
        loops = [None] * len(me0.loops)
        for p in me0.polygons:
            p.use_smooth = True
            for li in p.loop_indices:
                loops[li] = keep.get(key(me0.vertices[me0.loops[li].vertex_index].co, p.center), p.normal)
        me0.normals_split_custom_set([tuple(n) for n in loops])
        # per-corner albedo (sRGB bytes): the tone lives in the vertex colour, not in the lightmap
        me = ob.data
        col = me.color_attributes.new("Albedo", "BYTE_COLOR", "CORNER")
        for p in me.polygons:
            hx = albedo_hex(me.materials[p.material_index]).lstrip("#")
            rgb = [int(hx[i:i + 2], 16) / 255 for i in (0, 2, 4)]
            for li in p.loop_indices:
                col.data[li].color_srgb = (*rgb, 1.0)
        while len(me.uv_layers):
            me.uv_layers.remove(me.uv_layers[0])
        me.uv_layers.new(name="Lightmap")
        finals.append(ob)
    # one atlas for all objects
    import math
    bpy.ops.object.select_all(action="DESELECT")
    for o in finals:
        o.select_set(True)
    bpy.context.view_layer.objects.active = finals[0]
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(30), island_margin=0.0, area_weight=1.0,
                             correct_aspect=True, scale_to_bounds=False)
    bpy.ops.uv.pack_islands(rotate=True, margin=0.006)
    bpy.ops.object.mode_set(mode="OBJECT")
    img = bpy.data.images.new("Light", RES, RES, alpha=False, float_buffer=True)
    for o in finals:
        for m in o.data.materials:
            n = m.node_tree.nodes.new("ShaderNodeTexImage")
            n.image = img
            m.node_tree.nodes.active = n
    tb = time.time()
    bake = sc.render.bake
    bake.use_pass_direct, bake.use_pass_indirect, bake.use_pass_color = True, True, False
    bake.margin = 16
    bpy.ops.object.bake(type="DIFFUSE")
    bake_s = time.time() - tb
    ims = sc.render.image_settings
    ims.file_format, ims.color_depth, ims.exr_codec = "OPEN_EXR", "16", "ZIP"
    img.save_render(os.path.join(out, "Light.exr"), scene=sc)
    # Cycles does not denoise bakes: OpenImageDenoise via the compositor in a separate Blender process
    import subprocess
    light = os.path.join(out, "Light.exr")
    td = time.time()
    subprocess.run([bpy.app.binary_path, "-b", "--factory-startup", "-P", os.path.join(HERE, "tools", "denoise_exr.py"),
                    "--", light, light], check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    denoise_s = time.time() - td
    # export (room-local metres; Unity's importer axis fix-up is checked by the Unity side against the sockets)
    bpy.ops.object.select_all(action="DESELECT")
    for o in finals:
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, "Room.fbx"), use_selection=True,
                             apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                             mesh_smooth_type="FACE", bake_space_transform=True, use_tspace=False,
                             colors_type="SRGB", path_mode="STRIP", use_custom_props=False)
    tris = {o.name: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in finals}
    manifest = dict(levelId=level["levelId"], roomId=ROOM_ID, hash=room_hash(LEVEL_JSON, ROOM_ID),
                    styleVersion=STYLE_VERSION, scriptVersion=script_version(), lightmap=RES, samples=SAMPLES,
                    bakeSeconds=round(bake_s, 1), denoiseSeconds=round(denoise_s, 1), totalSeconds=round(time.time() - t0, 1),
                    triangles=sum(tris.values()), objects=sorted(tris),
                    window=dict(wall=L.WINDOW["wall"], width=L.WINDOW["w"], v0=L.WINDOW["v0"], v1=L.WINDOW["v1"]))
    with open(os.path.join(out, "manifest.json"), "w") as f:
        json.dump(manifest, f, indent=1)
    print("COMPILED", json.dumps(manifest))


if __name__ == "__main__":
    main()
