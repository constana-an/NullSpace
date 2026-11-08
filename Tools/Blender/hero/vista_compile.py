"""Paper-level exterior vista compiler (the D2_paper_2 look as an engine layer).

  Blender -b --factory-startup -P Tools/Blender/hero/vista_compile.py -- <level.json> [--pano 4096] [--samples 128]

Writes Assets/_Project/Art/Compiled/<levelId>/Vista/:
  Pano.exr     equirectangular HDR (linear) of the FAR layers (> 110 m: lattice clusters, scatter, haze, sky), from the
               level centre -> Unity skybox (Skybox/Panoramic). No parallax needed at that distance.
  Near.fbx     the NEAR / MID layer (25-110 m): open-fronted cube rooms facing the level, charcoal door frames / grey
               slabs on their back walls; per-face albedo in vertex colour -> real geometry with SHD_PaperVista
               (sun + sky + distance haze matched to the panorama).
  manifest.json  hash (same rule as rooms, roomId = "Vista"), counts, timings.
"""
import json
import math
import os
import random
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "../../.."))
sys.path.insert(0, HERE)

import bpy  # noqa: E402
from mathutils import Euler, Vector  # noqa: E402

NEAR_MAX = 110.0
if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:]
    LEVEL_JSON = os.path.abspath(argv[0])
    PANO = int(argv[argv.index("--pano") + 1]) if "--pano" in argv else 4096
    SAMPLES = int(argv[argv.index("--samples") + 1]) if "--samples" in argv else 128
    sys.argv = [sys.argv[0], "--", "vista_compile", "/tmp/_unused.png"]
import build_hero  # noqa: E402
import compile_room  # noqa: E402  (hash helpers only; its main() runs only under -P)
import vista  # noqa: E402


def level_frame(level):
    """Centre (Blender axes) and half extents of all rooms, Unity (x, y, z) -> Blender (x, z, y)."""
    lo, hi = Vector((1e9, 1e9, 1e9)), Vector((-1e9, -1e9, -1e9))
    for r in level["rooms"]:
        p, s = r["position"], r["size"]
        c = Vector((p["x"], p["z"], p["y"] + s["y"] / 2))
        h = Vector((s["x"] / 2 + 1, s["z"] / 2 + 1, s["y"] / 2 + 1))
        lo = Vector(map(min, lo, c - h))
        hi = Vector(map(max, hi, c + h))
    return (lo + hi) / 2, (hi - lo) / 2


def clear_of(p, centre, half, margin):
    d = p - centre
    return any(abs(d[i]) > half[i] + margin for i in range(3))


def populate(level):
    """Place the exterior (same seed / layout every time): returns (near objects, eye). Used by main() and by
    compile_room.py, which bakes rooms with these cubes present (they occlude the sky as they will in game)."""
    existing = set(bpy.data.objects)
    centre, half = level_frame(level)
    eye = centre.copy()
    eye.z = 1.7
    vista.VIEW = eye
    rnd = random.Random(sum(map(ord, level["levelId"])))
    import materials as M
    M.hazed("X_paper", "#F2F1EE", k=430.0)      # lighter haze for the far panorama (cached before cube_room)
    M.hazed("X_char", "#3E3F44", k=430.0)
    M.hazed("X_grey", "#8D9096", k=430.0)
    specs = [("open", "door_c", "solid", "win", "solid", "solid"), ("open", "door_g", "win", "solid", "solid", "solid"),
             ("open", "door", "solid", "solid", "win", "solid"), ("open", "door_c", "door", "solid", "solid", "solid")]
    heroes = [vista.cube_room(f"VNear{i}", sp, True) for i, sp in enumerate(specs)]
    small = [vista.cube_room(f"VFar{i}", sp, False) for i, sp in enumerate(vista.SPECS)]
    near = []
    # near / mid: open-fronted rooms on a loose shell around the level, facing the eye
    tries = 0
    while len(near) < 70 and tries < 4000:
        tries += 1
        d = rnd.uniform(28.0, NEAR_MAX)
        a = rnd.uniform(0, math.tau)
        e = math.radians(rnd.uniform(-22, 32))
        p = eye + Vector((math.cos(a) * math.cos(e), math.sin(a) * math.cos(e), math.sin(e))) * d
        size = rnd.uniform(5.0, 9.0) * (d / 50.0) ** 0.3
        if not clear_of(p, centre, half, 10.0 + size):
            continue
        if any((p - q.location).length < (size + q.scale.x) * 0.9 for q in near):
            continue
        tilt = Euler([math.radians(rnd.uniform(-14, 14)) for _ in range(3)])
        near.append(vista.place(rnd.choice(heroes if d < 70 else small), p, size, tilt, face_view=1.0))
    # far: lattice clusters + scatter (panorama only)
    for yaw0 in (0, 90, 180, 270):
        vista.clusters(rnd, 36, 130, 620, small, eye, yaw0, el=(-28, 26), cell_size=(6.0, 13.0))
    for o in [o for o in bpy.data.objects if o.type == "MESH" and o not in near and o not in existing]:
        if (o.location - eye).length < NEAR_MAX + 10:
            bpy.data.objects.remove(o)
    vista.field(rnd, 650, 160, 750, 180, -30, 30, 7.0, 14.0, small, eye, 0)
    return near, eye


def main():
    t0 = time.time()
    with open(LEVEL_JSON) as f:
        level = json.load(f)
    out = os.path.join(ROOT, "Assets/_Project/Art/Compiled", level["levelId"], "Vista")
    os.makedirs(out, exist_ok=True)
    sc = build_hero.common.reset(False)
    sc.cycles.samples = SAMPLES
    build_hero.SHOT = "a"
    build_hero.lights(sc)
    for o in list(bpy.data.objects):          # the interior fill light has no place outside
        if o.name == "SkylightFill":
            bpy.data.objects.remove(o)
    near, eye = populate(level)
    n_far = sum(1 for o in bpy.data.objects if o.type == "MESH") - len(near)

    # 1) panorama of the far layers (near cubes hidden)
    for o in near:
        o.hide_render = True
    cam = bpy.data.cameras.new("Pano")
    cam.type = "PANO"
    cam.panorama_type = "EQUIRECTANGULAR"
    cob = build_hero.common.link(bpy.data.objects.new("Pano", cam))
    cob.location = eye
    cob.rotation_euler = (math.pi / 2, 0, -math.pi / 2)    # equirect centre looks along +X, up = +Z
    sc.camera = cob
    sc.render.resolution_x, sc.render.resolution_y = PANO, PANO // 2
    ims = sc.render.image_settings
    ims.file_format, ims.color_depth, ims.exr_codec = "OPEN_EXR", "16", "DWAA"
    sc.render.filepath = os.path.join(out, "Pano.exr")
    tp = time.time()
    bpy.ops.render.render(write_still=True)
    pano_s = time.time() - tp
    # 2) near layer as real geometry (vertex-colour albedo), relative to the level origin
    for o in near:
        o.hide_render = False
    bpy.ops.object.select_all(action="DESELECT")
    for o in near:
        o.select_set(True)
    bpy.context.view_layer.objects.active = near[0]
    bpy.ops.object.make_single_user(object=True, obdata=True)
    bpy.ops.object.convert(target="MESH")
    bpy.ops.object.join()
    ob = bpy.context.active_object
    ob.name = ob.data.name = "VistaNear"
    me = ob.data
    col = me.color_attributes.new("Albedo", "BYTE_COLOR", "CORNER")
    tint = {"X_paper": "#F2F1EE", "X_char": "#3E3F44", "X_grey": "#8D9096"}
    for p in me.polygons:
        hx = tint.get(me.materials[p.material_index].name, "#F2F1EE").lstrip("#")
        rgb = [int(hx[i:i + 2], 16) / 255 for i in (0, 2, 4)]
        for li in p.loop_indices:
            col.data[li].color_srgb = (*rgb, 1.0)
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, "Near.fbx"), use_selection=True,
                             apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                             mesh_smooth_type="FACE", bake_space_transform=True, use_tspace=False,
                             colors_type="SRGB", path_mode="STRIP", use_custom_props=False)
    tris = sum(len(p.vertices) - 2 for p in me.polygons)
    eye_unity = [eye.x, eye.z, eye.y]
    manifest = dict(levelId=level["levelId"], roomId="Vista", hash=compile_room.room_hash(LEVEL_JSON, "Vista"),
                    styleVersion=compile_room.STYLE_VERSION, scriptVersion=compile_room.script_version(),
                    pano=[PANO, PANO // 2], samples=SAMPLES, panoSeconds=round(pano_s, 1), nearRooms=len(near),
                    nearTriangles=tris, farObjects=n_far, eye=eye_unity, haze="#C2D7F2",
                    totalSeconds=round(time.time() - t0, 1))
    with open(os.path.join(out, "manifest.json"), "w") as f:
        json.dump(manifest, f, indent=1)
    print("VISTA", json.dumps(manifest))


if __name__ == "__main__":
    main()
