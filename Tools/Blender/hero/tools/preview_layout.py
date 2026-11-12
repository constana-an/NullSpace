"""Quick look at a paper room as the compiler would build it (layout, before any bake), built exactly like compile_room.py does, rendered from inside (no bake).

  Blender -b --factory-startup -P Tools/Blender/hero/tools/preview_layout.py -- <level.json> <roomId> <out_dir>
        [--samples 32] [--size 640x360]

Writes <out_dir>/<levelId>_<roomId>_{N,E,S,W,UP}.png: eye height 1.65 m at the room centre, looking north / east /
south / west (level camera, verticals stay vertical) and one up at the ceiling. For checking geometry and layout
(doors, windows, hatches, vault / ceiling) without Unity; the lighting is the hero sun + sky, not the baked result.
Does not write anything under Assets/. Lives in tools/ so it is not part of the compiler hash
(compile_room.script_version hashes only the top-level .py files). Engine look of a finished bake: tools/preview_room.py.
"""
import os
import sys

HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))   # the compiler scripts, one level up
sys.path.insert(0, HERE)

if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:]
    LEVEL_JSON, ROOM_ID, OUT_DIR = os.path.abspath(argv[0]), argv[1], os.path.abspath(argv[2])
    SAMPLES = int(argv[argv.index("--samples") + 1]) if "--samples" in argv else 32
    SIZE = argv[argv.index("--size") + 1] if "--size" in argv else "640x360"
    sys.argv = [sys.argv[0], "--", "compile", "/tmp/_unused.png", "--skycam", "0.45"]

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

import build_hero  # noqa: E402
import layout as L  # noqa: E402


def main():
    level, room = L.load(LEVEL_JSON, ROOM_ID)
    os.makedirs(OUT_DIR, exist_ok=True)
    bh = build_hero
    sc = bh.common.reset(True)
    sc.cycles.samples = SAMPLES
    w, h = (int(v) for v in SIZE.split("x"))
    sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = w, h, 100
    P = bh.materials.palette()
    bh.room_shell.build_floor(P)
    _, ring_a = bh.room_shell.build_walls(P)
    bh.vault.build_vault(P, ring_a)
    import doors
    import vista
    doors.build(P, "compile")
    for i, W in enumerate(L.WINDOWS):
        vista.window(P, W, i)
    if L.ROTATABLE:
        import compile_room
        compile_room.dark_world(sc)
    else:
        bh.lights(sc)
        import vista_compile
        before = set(bpy.data.objects)
        vista_compile.populate(level)
        rp = room["position"]
        shift = Vector((-rp["x"], -rp["z"], -rp["y"]))
        for o in set(bpy.data.objects) - before:
            o.location += shift
    sc.view_settings.exposure = 0.25
    eye = (0.0, 0.0, 1.65)
    views = {"N": (0.0, 10.0, 1.65), "E": (10.0, 0.0, 1.65), "S": (0.0, -10.0, 1.65), "W": (-10.0, 0.0, 1.65)}
    for name, target in views.items():
        cam = bh.level_camera(eye, target, 14.0, 0.0)
        sc.camera = cam
        sc.render.filepath = os.path.join(OUT_DIR, f"{level['levelId']}_{ROOM_ID}_{name}.png")
        bpy.ops.render.render(write_still=True)
    sc.camera = bh.camera((0.3, -0.4, 1.65), (0.0, 0.2, 9.0), 12.0)
    sc.render.filepath = os.path.join(OUT_DIR, f"{level['levelId']}_{ROOM_ID}_UP.png")
    bpy.ops.render.render(write_still=True)
    print("PREVIEW", OUT_DIR)


if __name__ == "__main__":
    main()
