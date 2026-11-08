"""NULL SPACE hero room H (chapter 3 paper benchmark). Headless:

  Blender -b --factory-startup -P Tools/Blender/hero/build_hero.py -- <shot a|a_tilt|b|c> <out.png> [--preview]
        [--save-blend path.blend] [--samples N]

Shots: a = door wall from the reference camera; a_tilt = same with the tilted reference-like floor;
b = looking up at the vault; c = exterior vista through the east window.
"""
import importlib
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

import common  # noqa: E402
import materials  # noqa: E402
import room_shell  # noqa: E402
import vault  # noqa: E402

OPTIONAL = ["doors", "props", "vista"]   # modules added step by step; missing ones are skipped

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["a", "/tmp/hero.png"]
SHOT, OUT = argv[0], argv[1]
PREVIEW = "--preview" in argv


def opt(name, default=None):
    return argv[argv.index(name) + 1] if name in argv else default


def camera(loc, look, lens, shift_y=0.0):
    cam = bpy.data.cameras.new("Cam")
    cam.lens = lens
    cam.shift_y = shift_y
    ob = common.link(bpy.data.objects.new("Cam", cam))
    ob.location = loc
    d = Vector(look) - Vector(loc)
    ob.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.camera = ob
    return ob


def level_camera(loc, yaw_target, lens, shift_y):
    """Level camera (vertical lines stay vertical) aimed at a target's heading."""
    d = Vector(yaw_target) - Vector(loc)
    d.z = 0
    ob = camera(loc, Vector(loc) + d, lens, shift_y)
    return ob


def lights(sc):
    sun = bpy.data.lights.new("Sun", "SUN")
    sun.energy = float(opt("--sun", "9.0" if SHOT != "c" else "12.0"))
    sun.angle = math.radians(2.5)
    sun.color = (1.0, 0.84, 0.72)
    ob = common.link(bpy.data.objects.new("Sun", sun))
    travel = Vector((-0.55, 0.62, -1.75)).normalized() if SHOT != "c" else Vector((0.55, -0.7, -1.0)).normalized()
    if opt("--suntravel"):   # e.g. "0.45,0.55,-1.75": from the west, so it enters the skylight but not an east loggia
        travel = Vector([float(x) for x in opt("--suntravel").split(",")]).normalized()   # from high south-east: patch lands north-west
    ob.rotation_euler = travel.to_track_quat("-Z", "Y").to_euler()
    sky = bpy.data.lights.new("SkylightFill", "AREA")
    sky.shape = "DISK"
    sky.size = 2.4
    sky.energy = float(opt("--fill", "700"))
    sky.color = (0.84, 0.89, 1.0)
    ob2 = common.link(bpy.data.objects.new("SkylightFill", sky))
    ob2.location = (0.0, 0.0, 6.9)
    key = bpy.data.lights.new("Key", "AREA")
    key.shape = "RECTANGLE"
    key.size, key.size_y = 1.4, 1.4
    key.energy = float(opt("--key", "0"))
    key.color = (1.0, 0.9, 0.78)
    ok = common.link(bpy.data.objects.new("Key", key))
    ok.location = (1.7, -1.9, 4.5)
    ok.rotation_euler = (Vector((-1.4, 1.6, 2.6)) - ok.location).to_track_quat("-Z", "Y").to_euler()
    ok.visible_camera = False
    ok.visible_glossy = False
    materials.sky(sc.world, strength=float(opt("--sky", "0.45")), camera_strength=float(opt("--skycam", "1.0")))


def main():
    sc = common.reset(PREVIEW)
    if opt("--samples"):
        sc.cycles.samples = int(opt("--samples"))
    P = materials.palette()
    if SHOT == "c":   # vista proposal: the east window widened into a loggia opening (5.4 x 2.6 m)
        import layout
        layout.WINDOW.update(w=5.4, v0=0.25, v1=2.85, splay=(0.42, 0.15, 0.38, 0.1))
        layout.SLITS["E"] = []
    room_shell.build_floor(P, tilted=SHOT == "a_tilt")
    _, ringA = room_shell.build_walls(P)
    vault.build_vault(P, ringA)
    for name in OPTIONAL:
        if os.path.exists(os.path.join(HERE, name + ".py")):
            importlib.import_module(name).build(P, SHOT)
    lights(sc)
    if SHOT in ("a", "a_tilt", "a_d"):
        level_camera((3.25, -3.45, 1.55), (-3.3, 3.5, 1.6), 16.0, 0.13)
    elif SHOT == "b":
        camera((1.4, -2.9, 1.55), (-0.3, 0.6, 7.0), 13.0)
    elif SHOT == "d":
        camera((1.3, 0.3, 1.6), (-2.2, 4.6, 1.5), 24.0)
    elif SHOT == "dbg":
        camera((-0.5, 1.0, 2.2), (-1.5, 4.0, 3.7), 20.0)
    else:
        camera((1.9, -1.7, 1.65), (40.0, 3.0, 4.5), 17.0)
    sc.view_settings.exposure = float(opt("--exposure", "0.25" if SHOT != "c" else "0.05"))
    if opt("--save-blend"):
        bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(opt("--save-blend")), compress=True)
    sc.render.filepath = os.path.abspath(OUT)
    sc.render.image_settings.file_format = "PNG"
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    main()
