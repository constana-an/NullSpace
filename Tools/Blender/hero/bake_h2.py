"""H2: bake the hero room's Cycles lighting into one texture atlas and export FBX + textures for Unity.

  Blender -b --factory-startup -P Tools/Blender/hero/bake_h2.py -- <out_dir> [--res 4096] [--samples 256]

Output (out_dir): HeroRoom.fbx (opaque static room, one mesh, UV0 = atlas), HeroRoom_Baked.png (combined light x
albedo, view transform baked in = display-ready, shown unlit), HeroMembranes.fbx (vellum / glow / EXIT, rendered
real-time), bake_stats.json (tris, bake seconds, texture size).
Coordinates: exported with Unity axes (FBX -Z forward, Y up), metres; the room pivot = floor centre, as in the game.
"""
import json
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import bpy  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["/tmp/h2"]
OUT = os.path.abspath(argv[0])
RES = int(argv[argv.index("--res") + 1]) if "--res" in argv else 4096
SAMPLES = int(argv[argv.index("--samples") + 1]) if "--samples" in argv else 256
os.makedirs(OUT, exist_ok=True)

# build the scene exactly like shot a, without the exterior field (the vista stays real-time / separate)
sys.argv = [sys.argv[0], "--", "a", os.path.join(OUT, "_unused.png"), "--preview"]
import build_hero  # noqa: E402,F401  (module import builds nothing: main() is guarded below)

TRANSPARENT = ("Membrane_", "Glow_", "Exit_glow", "Ink_", "LabelT_", "Exit_text")


def build_scene():
    bh = build_hero
    sc = bh.common.reset(False)
    P = bh.materials.palette()
    bh.room_shell.build_floor(P)
    _, ringA = bh.room_shell.build_walls(P)
    bh.vault.build_vault(P, ringA)
    import doors
    import props
    doors.build(P, "a")
    props.build(P, "a")
    bh.lights(sc)
    return sc


def main():
    t0 = time.time()
    sc = build_scene()
    sc.cycles.samples = SAMPLES
    sc.cycles.use_denoising = True
    sc.view_settings.exposure = 0.25
    # text -> mesh so it can be baked/exported
    for ob in list(bpy.data.objects):
        if ob.type == "FONT":
            bpy.context.view_layer.objects.active = ob
            ob.select_set(True)
            bpy.ops.object.convert(target="MESH")
            ob.select_set(False)
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    clear = [o for o in meshes if o.name.startswith(TRANSPARENT)]
    opaque = [o for o in meshes if o not in clear and not o.name.startswith(("R_", "Nest"))]
    proxy = [o for o in meshes if o.name.startswith("R_")]
    # apply modifiers, join opaque into one object
    for o in opaque:                       # solidify shells are never seen from inside: drop them for the bake
        for m in list(o.modifiers):
            if m.type == "SOLIDIFY":
                o.modifiers.remove(m)
    bpy.ops.object.select_all(action="DESELECT")
    for o in opaque:
        o.select_set(True)
    bpy.context.view_layer.objects.active = opaque[0]
    bpy.ops.object.convert(target="MESH")
    bpy.ops.object.join()
    room = bpy.context.active_object
    room.name = "HeroRoom"
    me = room.data
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(me)
    hidden = [f for f in bm.faces if (f.normal.z < -0.99 and f.calc_center_median().z < 0.05) or f.calc_center_median().z < -0.001]   # under-floor / caps
    bmesh.ops.delete(bm, geom=hidden, context="FACES")
    bm.to_mesh(me)
    bm.free()
    tris = sum(len(p.vertices) - 2 for p in me.polygons)
    # atlas UVs
    while len(me.uv_layers):
        me.uv_layers.remove(me.uv_layers[0])
    me.uv_layers.new(name="Atlas")
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    import math
    bpy.ops.uv.smart_project(angle_limit=math.radians(30), island_margin=0.0, area_weight=1.0,
                             correct_aspect=True, scale_to_bounds=False)
    bpy.ops.uv.pack_islands(rotate=True, margin=0.004)
    bpy.ops.object.mode_set(mode="OBJECT")
    img = bpy.data.images.new("HeroRoom_Baked", RES, RES, alpha=False, float_buffer=True)
    for m in me.materials:
        nt = m.node_tree
        n = nt.nodes.new("ShaderNodeTexImage")
        n.image = img
        nt.nodes.active = n
    t_bake = time.time()
    sc.cycles.bake_type = "COMBINED"
    sc.render.bake.margin = 6
    bpy.ops.object.select_all(action="DESELECT")
    room.select_set(True)
    bpy.context.view_layer.objects.active = room
    bpy.ops.object.bake(type="COMBINED")
    bake_s = time.time() - t_bake
    # report faces that baked black although their material is not dark (= wrong-facing normal)
    px = img.pixels[:]
    uvl = me.uv_layers.active.data
    bad = []
    for p in me.polygons:
        u = sum(uvl[li].uv[0] for li in p.loop_indices) / p.loop_total
        v = sum(uvl[li].uv[1] for li in p.loop_indices) / p.loop_total
        i = (min(RES - 1, int(v * RES)) * RES + min(RES - 1, int(u * RES))) * 4
        lum = 0.2126 * px[i] + 0.7152 * px[i + 1] + 0.0722 * px[i + 2]
        mname = me.materials[p.material_index].name
        if lum < 0.01 and "char" not in mname:
            bad.append((p.index, mname, tuple(round(c, 2) for c in p.center), tuple(round(c, 2) for c in p.normal)))
    print("H2BLACK", len(bad), bad[:12])
    # save display-ready (view transform + exposure baked in) and the linear EXR for reference
    png = os.path.join(OUT, "HeroRoom_Baked.png")
    img.save_render(png, scene=sc)
    sc.render.image_settings.file_format = "OPEN_EXR"
    img.filepath_raw = os.path.join(OUT, "HeroRoom_Baked_linear.exr")
    img.file_format = "OPEN_EXR"
    img.save()
    # export
    def export(objs, path):
        bpy.ops.object.select_all(action="DESELECT")
        for o in objs:
            o.select_set(True)
        bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_scale_options="FBX_SCALE_UNITS",
                                 axis_forward="-Z", axis_up="Y", mesh_smooth_type="FACE", use_custom_props=False,
                                 bake_space_transform=True, use_tspace=False, path_mode="STRIP")
    export([room], os.path.join(OUT, "HeroRoom.fbx"))
    export(clear, os.path.join(OUT, "HeroMembranes.fbx"))
    stats = dict(room_tris=tris, membrane_objects=len(clear), proxy_room_objects=len(proxy), atlas=RES,
                 samples=SAMPLES, bake_seconds=round(bake_s, 1), total_seconds=round(time.time() - t0, 1),
                 png_bytes=os.path.getsize(png))
    with open(os.path.join(OUT, "bake_stats.json"), "w") as f:
        json.dump(stats, f, indent=1)
    print("H2STATS", json.dumps(stats))


main()
