"""Direction A 「光匣」 round 2 — impossible space #1 "Bigger on the Inside" (小屋大厅), trailer shot.

A walled concrete courtyard (cool, open sky only — no landscape: the first view of the outside stays in 06) with
a 3.6 x 3.6 x 3.2 m concrete shed in the middle.  Its Navy door is CONNECTED and its membrane shows a warm
24 x 32 x 10 m columned hall with sun shafts and the 3.5 m dividing wall.

How the through-view is made (same idea as the game's membrane view, exact parallax):
  pass 1  render the hall alone from the camera displaced by the door->door offset (the hall sits 200 m below);
  pass 2  render the courtyard; the membrane emits that image looked up in WINDOW (screen) coordinates.

Headless: Blender -b --factory-startup -P Tools/Blender/ch1_redo/ch1r_A2_shed.py -- <out.png> [--preview] [--samples N]
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ch1r_common as C  # noqa: E402
from ch1r_common import box, cc, hexc, math_, mixrgb, node, ws_uv  # noqa: E402
from ch1r_A_concrete import concrete, oak  # noqa: E402
import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

OFF = Vector((0, 0, -200))      # hall = shed-door frame + OFF (hall door threshold at the shed door threshold + OFF)
CAM = Vector((-2.4, -3.9, 1.65))
TGT = Vector((0.5, 2.0, 2.3))
LENS = 17.0
SHED = 3.6
SH_H = 3.2
DOOR = (-1.1, 1.1)


def track(fn):
    before = set(bpy.data.objects)
    fn()
    return [o for o in bpy.data.objects if o not in before]


def water(name):
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; b = nt.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = hexc("#1C2226")
    b.inputs["Roughness"].default_value = 0.02
    b.inputs["Coat Weight"].default_value = 1.0
    nz = node(nt, "ShaderNodeTexNoise", Scale=1.4, Detail=4)
    bm = node(nt, "ShaderNodeBump", Strength=0.04)
    nt.links.new(nz.outputs["Fac"], bm.inputs["Height"]); nt.links.new(bm.outputs["Normal"], b.inputs["Normal"])
    return m


def build_court(M):
    wall, pav, navy, glass_steel = M["wall"], M["pav"], M["navy"], M["steel"]
    # ground: concrete pavers, a dark basalt surround, a shallow reflecting pool along the east wall
    box("Court_ground", (0, 0, -0.15), (24, 24, 0.3), pav)
    box("Pool_basin", (7.2, 0.0, -0.06), (3.0, 16.0, 0.12), M["basalt"])
    box("Pool_water", (7.2, 0.0, -0.03), (2.8, 15.8, 0.02), water("MAT_Water"))
    # enclosing walls 5 m (only sky beyond)
    for nm, c, s in (("N", (0, 11.15, 2.5), (24.6, 0.3, 5.0)), ("S", (0, -11.15, 2.5), (24.6, 0.3, 5.0)),
                     ("W", (-11.15, 0, 2.5), (0.3, 22.0, 5.0)), ("E", (11.15, 0, 2.5), (0.3, 22.0, 5.0))):
        box(f"CourtWall_{nm}", c, s, wall)
    # the shed: hollow concrete box, flat roof with a thin steel fascia, Navy door on the south face
    t = 0.25
    cc.wall_with_holes("Shed_S", "y", 0.0, (-SHED / 2, SHED / 2), (0, SH_H), [(DOOR[0], DOOR[1], 0, 2.2)], wall, outward=1, thickness=t)
    box("Shed_N", (0, SHED - t / 2, SH_H / 2), (SHED, t, SH_H), wall)
    box("Shed_W", (-SHED / 2 + t / 2, SHED / 2, SH_H / 2), (t, SHED - 2 * t, SH_H), wall)
    box("Shed_E", (SHED / 2 - t / 2, SHED / 2, SH_H / 2), (t, SHED - 2 * t, SH_H), wall)
    box("Shed_roof", (0, SHED / 2, SH_H + 0.1), (SHED + 0.1, SHED + 0.1, 0.2), wall)
    box("Shed_fascia", (0, SHED / 2, SH_H + 0.21), (SHED + 0.14, SHED + 0.14, 0.04), glass_steel)
    C.door_frame("Shed_DF", "y", t / 2, DOOR[0], DOOR[1], 0, 1, navy, depth=t + 0.06, face=0.1)
    # small brass plate by the door ("Y" for the court, like the room letters in 01)
    font = bpy.data.fonts.load("/System/Library/Fonts/Supplemental/Futura.ttc") if os.path.exists("/System/Library/Fonts/Supplemental/Futura.ttc") else None
    cc.text("Shed_plate", "Y-01", (1.45, -0.005, 1.6), 0.13, M["brass"], (math.radians(90), 0, 0), extrude=0.003, font=font)
    # a single planted tree-like accent is out of style; instead a low concrete bench along the west wall
    box("Bench", (-9.6, -2.0, 0.22), (0.6, 5.0, 0.44), wall, bevel=0.01)


def build_hall(M):
    """24 x 32 x 10 m columned concrete hall; its south door threshold at OFF (door centre x = 0)."""
    wall, oakm = M["hall_wall"], M["oak"]
    o = OFF
    W, D, H = 24.0, 32.0, 10.0
    box("H_floor", (o.x, o.y + D / 2, o.z - 0.15), (W + 0.6, D + 0.6, 0.3), oakm)
    cc.wall_with_holes("H_S", "y", o.y, (o.x - W / 2 - 0.3, o.x + W / 2 + 0.3), (o.z, o.z + H), [(DOOR[0], DOOR[1], o.z, o.z + 2.2)], wall, outward=-1, thickness=0.3)
    box("H_N", (o.x, o.y + D + 0.15, o.z + H / 2), (W + 0.6, 0.3, H), wall)
    # high west windows (slots) -> sun shafts across the columns
    holes = [(o.y + 3 + 5 * k, o.y + 5.2 + 5 * k, o.z + 6.4, o.z + 9.4) for k in range(6)]
    cc.wall_with_holes("H_W", "x", o.x - W / 2, (o.y, o.y + D), (o.z, o.z + H), holes, wall, outward=-1, thickness=0.6)
    cc.wall_with_holes("H_E", "x", o.x + W / 2, (o.y, o.y + D), (o.z, o.z + H), [], wall, outward=1, thickness=0.3)
    # roof: three long light slots between the column rows (the hall's own sun comes through them)
    cc.wall_with_holes("H_ceil", "z", o.z + H, (o.x - W / 2 - 0.3, o.x + W / 2 + 0.3), (o.y - 0.3, o.y + D + 0.3),
                       [(o.x + sx - 0.6, o.x + sx + 0.6, o.y + 1.0, o.y + D - 1.0) for sx in (-6.0, 0.0, 6.0)], wall, outward=1, thickness=0.3)
    # columns 0.9 m square on a 6 m grid
    for ix in (-9, -3, 3, 9):
        for iy in range(5):
            y = o.y + 4 + iy * 6
            box(f"Col_{ix}_{iy}", (o.x + ix, y, o.z + H / 2), (0.9, 0.9, H), wall, bevel=0.01)
    # the 3.5 m dividing wall (you can't get past it inside)
    box("Barrier", (o.x, o.y + 17.0, o.z + 1.75), (W, 0.4, 3.5), wall)
    box("Barrier_cap", (o.x, o.y + 17.0, o.z + 3.52), (W, 0.46, 0.04), M["brass"])
    # warm glow beyond the barrier (the EXIT is over there)
    C.point("H_exit_glow", (o.x, o.y + 22, o.z + 0.8), 400, "#FFC69E", radius=1.0)
    C.area("H_fill", (o.x, o.y + D / 2, o.z + H - 0.2), (0, 0, -1), 6, 20.0, size_y=28.0, color="#FFE2C0")
    hz = C.haze_box("H_haze", (o.x, o.y + D / 2, o.z + H / 2), (W - 0.2, D - 0.2, H - 0.2), 0.007, "#FFE9D2", 0.45)
    return hz


def build():
    sc = C.reset()
    out = C.OUT
    M = dict(wall=concrete("MAT_Concrete"), hall_wall=concrete("MAT_Concrete_Hall", base="#ABA59A"),
             pav=concrete("MAT_Pavers", base="#9E9D99", panel=(1.8, 0.9), holes=False),
             basalt=cc.flat("MAT_Basalt", "#2B2C2E", rough=0.5),
             navy=cc.flat("MAT_Steel_Navy", "#1E2236", rough=0.38, metal=0.55),
             steel=cc.flat("MAT_Steel", "#2A2B2D", rough=0.4, metal=0.7),
             brass=cc.flat("MAT_Brass", "#C9A266", rough=0.3, metal=1.0), oak=oak("MAT_Oak", base="#B88A5C"))
    court = track(lambda: build_court(M))
    hall = track(lambda: build_hall(M))
    # light: low warm sun from the west-south-west; it rakes the court and comes through the hall's west slots
    sun = C.sun((0.93, 0.34, -0.12), 8.0, "#FFB97E", angle=0.8)
    C.sky_world(0.22, elev=6, rot=250)
    cam = C._camera(tuple(CAM + OFF), tuple(TGT + OFF), LENS)
    # ---- pass 1: hall only, with the hall's own steep sun (the court's low sun is off)
    sun.hide_render = True
    hall_sun = C.sun((0.30, -0.42, -0.86), 14.0, "#FFD9A8", angle=0.6)
    for o in court:
        o.hide_render = True
    hall_s = [o for o in hall if o.name.startswith("H_S_")]   # the hall's own south wall would hide its inside
    for o in hall_s:
        o.hide_render = True
    sc.render.image_settings.file_format = "OPEN_EXR"
    sc.render.image_settings.color_depth = "32"
    hall_img = os.path.splitext(os.path.abspath(out))[0] + "_hallpass.exr"
    sc.render.filepath = hall_img
    sc.view_settings.view_transform = "Standard"
    sc.view_settings.look = "None"
    bpy.ops.render.render(write_still=True)
    # ---- pass 2: court with the membrane showing pass 1 in screen space
    for o in court:
        o.hide_render = False
    for o in hall:
        o.hide_render = True
    hall_sun.hide_render = True
    sun.hide_render = False
    cam.location = CAM
    cam.rotation_euler = (TGT - CAM).to_track_quat("-Z", "Y").to_euler()
    m = bpy.data.materials.new("MAT_Membrane_View"); m.use_nodes = True
    nt = m.node_tree
    nt.nodes.remove(nt.nodes["Principled BSDF"])
    tc = nt.nodes.new("ShaderNodeTexCoord")
    im = nt.nodes.new("ShaderNodeTexImage")
    im.image = bpy.data.images.load(hall_img)
    im.image.colorspace_settings.name = "Linear Rec.709"
    im.extension = "EXTEND"
    nt.links.new(tc.outputs["Window"], im.inputs["Vector"])
    em = node(nt, "ShaderNodeEmission", Strength=1.0)
    nt.links.new(im.outputs["Color"], em.inputs["Color"])
    gauze = node(nt, "ShaderNodeEmission", Color=hexc("#FFE2C4"), Strength=0.08)
    add = nt.nodes.new("ShaderNodeAddShader")
    nt.links.new(em.outputs[0], add.inputs[0]); nt.links.new(gauze.outputs[0], add.inputs[1])
    nt.links.new(add.outputs[0], nt.nodes["Material Output"].inputs["Surface"])
    mem = box("Membrane_Shed", (0, 0.02, 1.1), (2.2, 0.01, 2.2), m)
    mem.visible_shadow = False
    mem.visible_diffuse = False
    # warm spill from the door onto the court paving (the hall light "coming out")
    C.area("DoorSpill", (0, 0.3, 1.1), (0, -1, -0.1), 90, 2.2, size_y=2.2, color="#FFCF9E")
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_depth = "8"
    sc.view_settings.view_transform = "AgX"
    C.render(sc, exposure=0.9)


if __name__ == "__main__":
    build()
