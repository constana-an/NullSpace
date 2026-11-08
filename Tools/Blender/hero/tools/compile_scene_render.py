"""Ablation: render (not bake) the compile_room scene from a hero camera, to separate scene differences from bake loss.
Blender -b --factory-startup -P Tools/Blender/hero/tools/compile_scene_render.py -- <shot a|b> <out.png> [--doors]"""
import os, sys
HERE = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
sys.path.insert(0, HERE)
a = sys.argv[sys.argv.index("--") + 1:]
shot, out = a[0], a[1]
sys.argv = [sys.argv[0], "--", shot, out, "--preview", "--samples", "96"] + [x for x in a[2:] if x not in ("--oldwindow", "--withvista", "--withprops", "--overheadonly")]
import bpy, build_hero, layout as L
L.load(os.path.join(HERE, "../../../Assets/_Project/Data/Levels/Sandbox_Paper_01.json"), "Room_H")
if "--oldwindow" in a:
    L.WINDOW.update(v0=1.0, v1=2.6, w=3.0, splay=(0.36, 0.30, 0.26, 0.30))
if "--nofill" in a:
    pass
bh = build_hero
sc = bh.common.reset(True)
sc.cycles.samples = 96
P = bh.materials.palette()
bh.room_shell.build_floor(P)
_, ra = bh.room_shell.build_walls(P)
bh.vault.build_vault(P, ra)
import doors, vista
doors.build(P, "compile")
vista.window(P)
if "--withvista" in a:
    vista.build(P, shot)
if "--overheadonly" in a:      # only the 40 cubes the hero places overhead (30-120 m, 35-80 deg)
    import random
    from mathutils import Vector
    small = [vista.cube_room(f"CubeSmallX{i}", sp, False) for i, sp in enumerate(vista.SPECS)]
    vista.field(random.Random(2026), 40, 30, 120, 180, 35, 80, 5.0, 9.0, small, Vector((0, 0, 0)), 0)
if "--withprops" in a:
    import props
    props.build(P, shot)
bh.lights(sc)
if shot == "a":
    bh.level_camera((3.25, -3.45, 1.55), (-3.3, 3.5, 1.6), 16.0, 0.13)
else:
    bh.camera((1.4, -2.9, 1.55), (-0.3, 0.6, 7.0), 13.0)
sc.view_settings.exposure = 0.25
sc.render.filepath = os.path.abspath(out)
bpy.ops.render.render(write_still=True)
