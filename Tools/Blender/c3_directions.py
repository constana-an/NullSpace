"""Chapter 3 art direction CONCEPTS, round 2 (2026-11-12; paper dropped, school moved to chapter 4).
Concept stage only (Cycles), not the Unity pipeline. Game rules: 4 m rooms, 2.2 m square door openings, flat floors
(touchable relief <= 3 cm), visual-only decor.

Headless:  Blender -b --factory-startup -P Tools/Blender/c3_directions.py -- <P|M|S> <shot 1|2> <out.png> <texdir> [--preview]
  P  POOL     indoor swimming hall: small white tile everywhere, a flooded deck (2 cm water), skylight shafts
  M  MUSEUM   science museum / planetarium hall: dark blue, star ceiling, brass armillary (dual axis), meridian line
  S  SUBWAY   metro concourse: glazed tile with a line-colour band, steel columns, slat ceiling, platform screen doors
  Round 2 (user dropped P, kept M and S):
  C  CINEMA   old cinema / auditorium: velvet seats, stage curtains, the projector beam
  H  HOTEL    1990s hotel hall: patterned carpet, wood dado, striped paper, sconces, numbered doors
  F  FACTORY  old factory hall: red brick, steel trusses, sawtooth roof lights, slogan, roller shutters
  G  GARDEN   Suzhou garden hall: lime walls, diagonal grey tiles, timber, lattice windows, moon gates
  L  LIBRARY  old library stacks: compact shelving, green banker lamps, card catalogue, tall windows
Each direction: shot 1 = the room, shot 2 = the door wall (Reconfigurable sealed + Fixed connected) and EXIT.
Textures: ambientCG CC0 already downloaded (Terrazzo005, PaintedPlaster017, Paint004, Tiles039).
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import concept_common as cc  # noqa: E402
from concept_common import box, cyl, flat, hexc, text, textured, wall_with_holes, window_glass  # noqa: E402
import bpy  # noqa: E402
from mathutils import Euler, Vector  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:]
DIR, SHOT, OUT, cc.TEX = argv[0], int(argv[1]), argv[2], argv[3]
cc.PREVIEW = "--preview" in argv
W, D, H, OPEN, T = cc.W, cc.D, cc.H, cc.OPEN, cc.T
FONT = "/Library/Fonts/Arial Unicode.ttf"


def tiles(name, color, grout, tile_m, coat=0.6, rough=0.15, band=None):
    """Crisp procedural tile: a generated grid image (with grout), box-projected; one image = 4 x 4 tiles."""
    n, px = 4, 512
    c, g = hexc(color), hexc(grout)
    img = bpy.data.images.new(name + "_img", px, px)
    cell, line = px // n, max(2, px // 160)
    pixels = []
    for y in range(px):
        gy = (y % cell) < line
        for x in range(px):
            col = g if gy or (x % cell) < line else c
            pixels.extend(col)
    img.pixels = pixels
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    coord = nt.nodes.new("ShaderNodeTexCoord")
    mapping = nt.nodes.new("ShaderNodeMapping")
    mapping.inputs["Scale"].default_value = (1 / (n * tile_m),) * 3
    nt.links.new(coord.outputs["Object"], mapping.inputs["Vector"])
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image = img
    t.projection = "BOX"
    t.projection_blend = 0.05
    t.interpolation = "Closest"
    nt.links.new(mapping.outputs["Vector"], t.inputs["Vector"])
    nt.links.new(t.outputs["Color"], b.inputs["Base Color"])
    bump = nt.nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.25
    bump.inputs["Distance"].default_value = 0.002
    nt.links.new(t.outputs["Color"], bump.inputs["Height"])
    nt.links.new(bump.outputs["Normal"], b.inputs["Normal"])
    b.inputs["Roughness"].default_value = rough
    b.inputs["Coat Weight"].default_value = coat
    b.inputs["Coat Roughness"].default_value = 0.05
    return m


def pattern(name, fn, size_m, px=256, rough=0.6, coat=0.0, bump=0.2, metal=0.0):
    """Material from a generated image: fn(u, v) -> hex colour for u, v in [0, 1); one image = size_m metres,
    box-projected in object space (walls, floors and ceilings alike)."""
    cache = {}
    pixels = []
    for y in range(px):
        for x in range(px):
            h = fn(x / px, y / px)
            if h not in cache:
                cache[h] = hexc(h)
            pixels.extend(cache[h])
    img = bpy.data.images.new(name + "_img", px, px)
    img.pixels = pixels
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    coord = nt.nodes.new("ShaderNodeTexCoord")
    mapping = nt.nodes.new("ShaderNodeMapping")
    mapping.inputs["Scale"].default_value = (1 / size_m,) * 3
    nt.links.new(coord.outputs["Object"], mapping.inputs["Vector"])
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image = img
    t.projection = "BOX"
    t.projection_blend = 0.05
    nt.links.new(mapping.outputs["Vector"], t.inputs["Vector"])
    nt.links.new(t.outputs["Color"], b.inputs["Base Color"])
    if bump:
        bn = nt.nodes.new("ShaderNodeBump")
        bn.inputs["Strength"].default_value = bump
        bn.inputs["Distance"].default_value = 0.003
        nt.links.new(t.outputs["Color"], bn.inputs["Height"])
        nt.links.new(bn.outputs["Normal"], b.inputs["Normal"])
    b.inputs["Roughness"].default_value = rough
    b.inputs["Coat Weight"].default_value = coat
    b.inputs["Metallic"].default_value = metal
    return m


def brick_fn(brick, mortar, alt=None, rows=8, cols=4, joint=0.06):
    def f(u, v):
        r = int(v * rows)
        off = 0.5 if r % 2 else 0.0
        cu = (u * cols + off) % 1.0
        cv = (v * rows) % 1.0
        if cv < joint or cu < joint * rows / cols:
            return mortar
        if alt and (int(u * cols + off) * 7 + r * 3) % 5 == 0:
            return alt
        return brick
    return f


def shell(floor, wall, ceiling, doors, ceiling_holes=(), windows=()):
    """windows: (wall, u0, u1, z0, z1) openings (u along the wall: y for East/West, x for North/South)."""
    box("floor", (0, D / 2, -T / 2), (W + 2 * T, D + 2 * T, T), floor)
    wall_with_holes("ceiling", "z", H, (-W / 2, W / 2), (0, D), list(ceiling_holes), ceiling, outward=1)
    walls = {"West": ("x", -W / 2, (0, D), -1), "East": ("x", W / 2, (0, D), 1),
             "South": ("y", 0.0, (-W / 2, W / 2), -1), "North": ("y", D, (-W / 2, W / 2), 1)}
    for name, (plane, coord, urange, out) in walls.items():
        holes = [(o - OPEN / 2, o + OPEN / 2, 0.0, OPEN) for (w, o) in doors if w == name]
        holes += [(u0, u1, z0, z1) for (w, u0, u1, z0, z1) in windows if w == name]
        wall_with_holes(f"wall_{name}", plane, coord, urange, (0, H), holes, wall, outward=out)


def north_door(name, offset, frame, frame_w, sealed_builder, open_state, plate_text, font, plate_mats, plate_y=None):
    """A door in the North wall (y = D) at x = offset; frame flush (<= 4 cm proud)."""
    y = D
    for s in (-1, 1):
        box(f"{name}_jamb{s}", (offset + s * (OPEN / 2 + frame_w / 2), y + T / 2 - 0.02, OPEN / 2 + frame_w / 2),
            (frame_w, 0.04 + T, OPEN + frame_w), frame)
    box(f"{name}_head", (offset, y + T / 2 - 0.02, OPEN + frame_w / 2), (OPEN + 2 * frame_w, 0.04 + T, frame_w), frame)
    if open_state:
        box(f"{name}_film", (offset, y, OPEN / 2), (OPEN, 0.01, OPEN), flat(f"{name}_film_m", "#FFF6E2", emit="#FFF3DA", strength=6.0))
    else:
        sealed_builder(name, offset, y)
    plate, letters = plate_mats
    pz = plate_y if plate_y is not None else OPEN + 0.45
    box(f"{name}_plate", (offset, y - 0.03, pz), (0.62, 0.03, 0.3), plate)
    text(f"{name}_plate_t", plate_text, (offset, y - 0.05, pz), 0.16, letters, rot=(math.pi / 2, 0, 0), font=font)


def exit_sign(at, font):
    g = flat("exit_green", "#1E9E55", emit="#2BC46B", strength=7.0)
    wmat = flat("exit_white", "#FFFFFF", emit="#FFFFFF", strength=7.0)
    box("exit_box", at, (0.42, 0.06, 0.16), g)
    text("exit_t", "安全出口  EXIT", (at[0], at[1] - 0.035, at[2]), 0.055, wmat, rot=(math.pi / 2, 0, 0), font=font)


def fill(power, color, loc, rot, size=(8, 3)):
    l = bpy.data.lights.new("fill", "AREA")
    l.energy = power
    l.shape, l.size, l.size_y = "RECTANGLE", size[0], size[1]
    l.color = hexc(color)[:3]
    ob = cc.link(bpy.data.objects.new("fill", l))
    ob.location = loc
    ob.rotation_euler = Euler(rot)


def spot(name, loc, target, power, color, angle=25, blend=0.4):
    l = bpy.data.lights.new(name, "SPOT")
    l.energy = power
    l.color = hexc(color)[:3]
    l.spot_size = math.radians(angle)
    l.spot_blend = blend
    l.shadow_soft_size = 0.05
    ob = cc.link(bpy.data.objects.new(name, l))
    ob.location = loc
    ob.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()


# ------------------------------------------------------------------------------------------------ P: POOL HALL

def pool(font):
    tile = tiles("tile_white", "#F2F5F4", "#B9C4C4", 0.15)
    tile_aqua = tiles("tile_aqua", "#6EC3CB", "#4F9AA2", 0.15)
    tile_floor = tiles("tile_floor", "#E3EAEA", "#A9B5B6", 0.3, coat=0.2, rough=0.4)
    lane = flat("lane", "#1F4F8C", rough=0.3, coat=0.6)
    shell(tile_floor, tile, flat("ceil", "#EEF2F2", rough=0.8), [("North", -2.2), ("North", 2.2)],
          ceiling_holes=[(-3.0, 3.0, y, y + 0.7) for y in (2.0, 4.5, 7.0)])
    # skylight glass + steel ribs over the holes (above 3 m)
    glass = window_glass("sky_glass", "#EAF4F6")
    rib = flat("rib", "#D9DEDF", rough=0.4, metal=0.6)
    for y in (2.0, 4.5, 7.0):
        box(f"skyglass_{y}", (0, y + 0.35, H + T), (6.0, 0.7, 0.01), glass)
        for x in range(-3, 4):
            box(f"skyrib_{y}_{x}", (x, y + 0.35, H + T - 0.02), (0.04, 0.72, 0.04), rib)
    # the "pool": aqua tiles, lane lines, and 2 cm of water over it (a flooded deck: floor stays flat)
    box("pool_bed", (0, 5.0, 0.002), (6.4, 7.0, 0.004), tile_aqua)
    for x in (-2.0, 0.0, 2.0):
        box(f"lane_{x}", (x, 5.0, 0.005), (0.2, 6.2, 0.002), lane)
        box(f"lane_t_{x}", (x, 1.9, 0.005), (0.8, 0.2, 0.002), lane)
    water = bpy.data.materials.new("water")
    water.use_nodes = True
    nt = water.node_tree
    b = nt.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = hexc("#BFEFF2")
    b.inputs["Roughness"].default_value = 0.02
    b.inputs["Transmission Weight"].default_value = 1.0
    b.inputs["IOR"].default_value = 1.33
    noise = nt.nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 3.0
    bump = nt.nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.08
    nt.links.new(noise.outputs["Fac"], bump.inputs["Height"])
    nt.links.new(bump.outputs["Normal"], b.inputs["Normal"])
    box("water", (0, 5.0, 0.015), (W - 0.02, D - 0.4, 0.02), water)
    # wall band: aqua tile stripe and depth markings
    for name, (c, size) in {"band_W": ((-W / 2 + 0.006, D / 2, 1.05), (0.012, D, 0.15)),
                            "band_E": ((W / 2 - 0.006, D / 2, 1.05), (0.012, D, 0.15)),
                            "band_S": ((0, 0.006, 1.05), (W, 0.012, 0.15))}.items():
        box(name, c, size, tile_aqua)
    blue = flat("depth_blue", "#1F4F8C", rough=0.4)
    text("depth1", "1.2m  深水区", (W / 2 - 0.02, 3.0, 1.5), 0.2, blue, rot=(math.pi / 2, 0, -math.pi / 2), font=font)
    text("depth2", "1.4m", (-W / 2 + 0.02, 6.5, 1.5), 0.24, blue, rot=(math.pi / 2, 0, math.pi / 2), font=font)
    # starting blocks along the south edge (props) and a lifeguard chair
    steel = flat("steel", "#C8CDD0", rough=0.25, metal=1.0)
    for x in (-3.0, -1.0, 1.0, 3.0):
        box(f"block_{x}", (x, 1.4, 0.35), (0.5, 0.55, 0.06), flat("block_top", "#E8ECEC", rough=0.5))
        box(f"blockleg_{x}", (x, 1.45, 0.17), (0.3, 0.3, 0.34), steel)
        text(f"blocknum_{x}", str(int((x + 5) / 2)), (x, 1.12, 0.36), 0.1, blue, rot=(math.pi / 2, 0, 0), font=font)
    for s in (-1, 1):
        cyl(f"ladder_{s}", (3.6 + s * 0.2, 8.2, 0.6), 0.025, 1.2, steel)
    # doors: Reconfigurable = red frame, sealed = frosted glass; Fixed = stainless, connected
    red = flat("red", "#C8322B", rough=0.3, coat=0.6)
    frosted = flat("frosted", "#E6EEF0", rough=0.6, transmission=0.6)

    def sealed(name, x, y):
        for s in (-1, 1):
            box(f"{name}_leaf{s}", (x + s * OPEN / 4, y, OPEN / 2), (OPEN / 2 - 0.02, 0.04, OPEN), frosted)
            box(f"{name}_bar{s}", (x + s * 0.12, y - 0.05, 1.05), (0.03, 0.03, 0.8), steel)
    plate_mats = (flat("plate", "#1F4F8C", rough=0.4), flat("plate_t", "#FFFFFF", emit="#FFFFFF", strength=1.0))
    north_door("dR", -2.2, red, 0.14, sealed, False, "H-1", font, plate_mats)
    north_door("dF", 2.2, steel, 0.12, sealed, True, "H-2", font, plate_mats)
    exit_sign((2.2, D - 0.05, OPEN + 0.95), font)
    # sensor: a brass disc on the deck where a shaft lands
    cyl("sensor", (-1.2, 4.6, 0.03), 0.25, 0.02, flat("sensor_m", "#3A3F42", rough=0.2, metal=0.6))
    cyl("sensor_eye", (-1.2, 4.6, 0.042), 0.12, 0.004, flat("sensor_eye", "#FFD27A", emit="#FFC45A", strength=10))
    cc.world(1.2)
    cc.sun(62, 200, 6.0, "#FFF1DC")
    cc.haze(0.035)
    fill(90, "#D8EEF2", (0, D / 2, H - 0.3), (0, 0, 0))
    if SHOT == 1:
        cc.camera((-3.4, 0.5, 1.7), (1.5, 8.5, 1.0), lens=17)
    else:
        cc.camera((0.4, 4.0, 1.65), (0, 10, 1.9), lens=20)


# ------------------------------------------------------------------------------------------------ M: SCIENCE MUSEUM

def museum(font):
    wall = textured("wall_navy", "PaintedPlaster017", 2.0, tint="#22304F", tint_mix=0.92, bump=0.15)
    floor = textured("floor_dark", "Terrazzo005", 1.2, tint="#5E6470", tint_mix=0.7, rough_scale=0.4, coat=0.5)
    # star ceiling: dark with emissive points
    stars = bpy.data.materials.new("stars")
    stars.use_nodes = True
    nt = stars.node_tree
    b = nt.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = hexc("#0D1426")
    vor = nt.nodes.new("ShaderNodeTexVoronoi")
    vor.inputs["Scale"].default_value = 9.0
    ramp = nt.nodes.new("ShaderNodeMapRange")
    ramp.inputs["From Min"].default_value = 0.0
    ramp.inputs["From Max"].default_value = 0.08
    ramp.inputs["To Min"].default_value = 25.0
    ramp.inputs["To Max"].default_value = 0.0
    nt.links.new(vor.outputs["Distance"], ramp.inputs["Value"])
    b.inputs["Emission Color"].default_value = hexc("#DDE6FF")
    nt.links.new(ramp.outputs["Result"], b.inputs["Emission Strength"])
    shell(floor, wall, stars, [("North", -2.2), ("North", 2.2)], ceiling_holes=[(-0.06, 0.06, 0.9, 1.5)])
    brass = flat("brass", "#C49A45", rough=0.25, metal=1.0)
    # meridian line: a brass strip inlaid down the floor with tick marks and the slot's sun spot on it
    box("meridian", (0, 5.0, 0.002), (0.05, 9.0, 0.004), brass)
    for i in range(19):
        y = 0.6 + i * 0.5
        box(f"tick_{i}", (0, y, 0.002), (0.3 if i % 2 == 0 else 0.16, 0.012, 0.004), brass)
    ivory = flat("ivory", "#E8E1CC", rough=0.6)
    for i, m in enumerate(["冬至", "春分", "夏至"]):
        text(f"meridian_t{i}", m, (0.35, 2.0 + i * 3.0, 0.004), 0.16, ivory, rot=(0, 0, 0), font=font, extrude=0.001)
    # armillary sphere on a plinth (dual-axis rotation), lit by a spot
    plinth = flat("plinth", "#1A2238", rough=0.5)
    box("plinth", (-2.3, 6.0, 0.45), (1.2, 1.2, 0.9), plinth)
    cx, cy, cz = -2.3, 6.0, 1.75
    for i, (rx, ry) in enumerate([(0, 0), (math.pi / 2, 0), (math.pi / 2, math.pi / 2), (math.radians(23.4), 0)]):
        bpy.ops.mesh.primitive_torus_add(major_radius=0.62 - i * 0.04, minor_radius=0.018, location=(cx, cy, cz),
                                         rotation=(rx, ry, 0), major_segments=96)
        bpy.context.active_object.data.materials.append(brass)
    cyl("arm_axis", (cx, cy, cz), 0.012, 1.5, brass, rot=(math.radians(23.4), 0, 0))
    bpy.ops.mesh.primitive_uv_sphere_add(radius=0.12, location=(cx, cy, cz))
    bpy.context.active_object.data.materials.append(flat("earth", "#3E6C9C", rough=0.4))
    # wall exhibit panels with lit captions
    panel = flat("panel", "#E8E1CC", emit="#F3ECD8", strength=1.2)
    dark_t = flat("dark_t", "#1A2238", rough=0.5)
    for i, y in enumerate((2.5, 6.5)):
        box(f"panel_{i}", (W / 2 - 0.02, y, 1.6), (0.02, 1.6, 1.0), panel)
        text(f"panel_t{i}", ["天球与地平", "日影与子午线"][i], (W / 2 - 0.04, y, 1.85), 0.12, dark_t,
             rot=(math.pi / 2, 0, -math.pi / 2), font=font)
    # doors: Reconfigurable red frame, sealed = dark curtain; Fixed = brass frame, connected
    red = flat("red", "#C8322B", rough=0.3, coat=0.5, emit="#C8322B", strength=0.4)
    curtain = flat("curtain", "#5A2430", rough=0.9, coat=0.0)

    def sealed(name, x, y):
        for i in range(11):
            box(f"{name}_fold{i}", (x - OPEN / 2 + 0.1 + i * 0.2, y - 0.01 + (0.02 if i % 2 else 0), OPEN / 2), (0.2, 0.03, OPEN), curtain)
    plate_mats = (flat("plate", "#C49A45", rough=0.3, metal=1.0), flat("plate_t", "#1A2238", rough=0.5))
    north_door("dR", -2.2, red, 0.14, sealed, False, "H-1", font, plate_mats)
    north_door("dF", 2.2, brass, 0.1, sealed, True, "H-2", font, plate_mats)
    exit_sign((2.2, D - 0.05, OPEN + 0.95), font)
    cyl("sensor", (0, 4.3, 0.006), 0.2, 0.012, flat("sensor_m", "#2A2F33", rough=0.2, metal=0.5))
    cyl("sensor_eye", (0, 4.3, 0.013), 0.1, 0.004, flat("sensor_eye", "#FFD27A", emit="#FFC45A", strength=10))
    cc.world(0.6)
    fill(140, "#9FB0D8", (0, D / 2, H - 0.3), (0, 0, 0))
    cc.sun(52, 0, 30.0, "#FFE9C8")        # through the meridian slot
    cc.haze(0.04)
    spot("spot_arm", (-0.8, 4.5, H - 0.05), (cx, cy, cz), 600, "#FFD9A0", angle=24)
    for y in (2.5, 6.5):
        spot(f"spot_p{y}", (W / 2 - 1.2, y, H - 0.05), (W / 2, y, 1.6), 250, "#FFE6C0", angle=40)
    spot("spot_doors", (0, 7.0, H - 0.05), (0, D, 1.4), 500, "#FFE6C0", angle=70)
    if SHOT == 1:
        cc.camera((2.8, 0.6, 1.7), (-1.6, 7.0, 1.2), lens=18)
    else:
        cc.camera((0.3, 4.6, 1.65), (0, 10, 1.9), lens=20)


# ------------------------------------------------------------------------------------------------ S: SUBWAY

def subway(font):
    wall = tiles("wall_tile", "#EEE8D8", "#BDB6A5", 0.3)
    band = tiles("band_tile", "#2E6DB4", "#22528A", 0.3)
    floor = textured("granite", "Terrazzo005", 0.8, tint="#C9C7C0", tint_mix=0.35, rough_scale=0.6, coat=0.2)
    slat = flat("slat", "#C9CCCE", rough=0.35, metal=0.8)
    shell(floor, wall, flat("ceil_void", "#2B2E31", rough=0.9), [("North", -2.2), ("North", 2.2)])
    for name, (c, size) in {"band_W": ((-W / 2 + 0.008, D / 2, 2.55), (0.016, D, 0.5)),
                            "band_E": ((W / 2 - 0.008, D / 2, 2.55), (0.016, D, 0.5)),
                            "band_S": ((0, 0.008, 2.55), (W, 0.016, 0.5))}.items():
        box(name, c, size, band)
    # slat ceiling at 3.4 m with light lines
    for i in range(40):
        x = -W / 2 + 0.1 + i * 0.2
        box(f"slat_{i}", (x, D / 2, 3.42), (0.05, D, 0.12), slat)
    light = flat("light_line", "#FFFFFF", emit="#F0F6FF", strength=9.0)
    for x in (-2.0, 2.0):
        box(f"lightline_{x}", (x, D / 2, 3.37), (0.12, D - 0.6, 0.03), light)
    # steel columns (round, clad) and tactile paving
    steel = flat("steel", "#B9BEC2", rough=0.38, metal=1.0)
    for y in (3.2, 6.8):
        cyl(f"col_{y}", (0, y, 1.7), 0.32, 3.4, steel, verts=48)
    yellow = flat("tactile", "#E3B425", rough=0.6)
    box("tactile", (0, 8.6, 0.002), (W - 0.4, 0.3, 0.004), yellow)
    for i in range(34):
        box(f"tact_rib_{i}", (-W / 2 + 0.35 + i * 0.22, 8.6, 0.004), (0.03, 0.26, 0.004), flat("tactr", "#C99A1E", rough=0.6))
    # station name sign + line roundel on the south wall
    dark = flat("sign_dark", "#2B2F33", rough=0.4)
    white = flat("sign_white", "#FFFFFF", emit="#FFFFFF", strength=1.5)
    box("station", (0, 0.03, 2.55), (3.6, 0.04, 0.6), dark)
    text("station_t", "虚 空 路   Xukong Rd", (0, 0.055, 2.55), 0.26, white, rot=(math.pi / 2, 0, math.pi), font=font)
    cyl("roundel", (-2.4, 0.06, 2.55), 0.22, 0.03, band, rot=(math.pi / 2, 0, 0))
    text("roundel_t", "3", (-2.4, 0.08, 2.55), 0.26, white, rot=(math.pi / 2, 0, math.pi), font=font)
    # platform screen doors on the north wall: glass leaves; red indicator for Reconfigurable
    red = flat("red", "#C8322B", rough=0.3, coat=0.5)
    glass = window_glass("psd_glass", "#CFE3E8")

    def sealed(name, x, y):
        for s in (-1, 1):
            box(f"{name}_leaf{s}", (x + s * OPEN / 4, y, OPEN / 2), (OPEN / 2 - 0.03, 0.03, OPEN - 0.05), glass)
            lx = x + s * OPEN / 4
            for e in (-1, 1):
                box(f"{name}_leafedge{s}{e}", (lx + e * (OPEN / 4 - 0.03), y - 0.02, OPEN / 2), (0.05, 0.02, OPEN - 0.05), steel)
            box(f"{name}_leafrail{s}", (lx, y - 0.02, 1.0), (OPEN / 2 - 0.05, 0.02, 0.05), steel)
        box(f"{name}_tunnel", (x, y + 0.6, OPEN / 2), (OPEN + 0.4, 0.05, OPEN + 0.4), flat("tunnel", "#151719", rough=0.9))
    plate_mats = (dark, white)
    north_door("dR", -2.2, red, 0.12, sealed, False, "H-1", font, plate_mats, plate_y=OPEN + 0.32)
    north_door("dF", 2.2, steel, 0.12, sealed, True, "H-2", font, plate_mats, plate_y=OPEN + 0.32)
    for x, on in ((-2.2, True), (2.2, False)):
        box(f"psd_lamp_{x}", (x, D - 0.06, OPEN + 0.62), (0.5, 0.04, 0.08),
            flat(f"lamp{x}", "#E34E5B" if on else "#5A5F63", emit="#FF5A5A" if on else None, strength=6.0 if on else 0.0))
    # yellow exit sign (metro style) + green 安全出口
    ysign = flat("ysign", "#E3B425", emit="#F3C640", strength=2.5)
    box("exit_y", (W / 2 - 0.03, 5.0, 3.0), (0.04, 1.8, 0.4), ysign)
    text("exit_y_t", "出口  EXIT  A →", (W / 2 - 0.055, 5.0, 3.0), 0.16, dark, rot=(math.pi / 2, 0, -math.pi / 2), font=font)
    exit_sign((2.2, D - 0.05, OPEN + 1.0), font)
    cc.world(0.05)
    cc.haze(0.006)
    fill(80, "#E6EEF5", (0, D / 2, 3.3), (0, 0, 0))
    if SHOT == 1:
        cc.camera((-3.2, 1.0, 1.7), (2.0, 9.0, 1.4), lens=17)
    else:
        cc.camera((-1.1, 7.4, 1.65), (-0.2, 10, 1.9), lens=17)


# ------------------------------------------------------------------------------------------------ round 2 (five more)

def generic_doors(font, red, fixed, sealed, plate_mats, plate_y=None, exit_z=None):
    north_door("dR", -2.2, red, 0.14, sealed, False, "H-1", font, plate_mats, plate_y)
    north_door("dF", 2.2, fixed, 0.12, sealed, True, "H-2", font, plate_mats, plate_y)
    exit_sign((2.2, D - 0.05, exit_z or OPEN + 0.95), font)


def sensor(at):
    cyl("sensor", at, 0.22, 0.02, flat("sensor_m", "#2A2F33", rough=0.2, metal=0.5))
    cyl("sensor_eye", (at[0], at[1], at[2] + 0.011), 0.1, 0.004, flat("sensor_eye", "#FFD27A", emit="#FFC45A", strength=10))


def door_cams(shot1, look1, lens1=18):
    if SHOT == 1:
        cc.camera(shot1, look1, lens=lens1)
    else:
        cc.camera((0.3, 4.6, 1.65), (0, 10, 1.9), lens=20)


def cinema(font):
    """C: old cinema / auditorium. Screen on the South wall, projector booth window over the doors (North)."""
    wood = pattern("wood_panel", lambda u, v: "#6B3A26" if (u * 8) % 1 > 0.04 else "#4A2618", 2.0, rough=0.45, coat=0.4)
    fabric = pattern("fabric", lambda u, v: "#5C1F28" if ((u * 40) % 1 > 0.5) ^ ((v * 40) % 1 > 0.5) else "#531A23", 1.0, rough=0.95, bump=0.1)
    floor = pattern("carpet", lambda u, v: "#7A1E25" if (u * 6 + v * 6) % 1 > 0.1 else "#5E161C", 1.5, rough=0.95, bump=0.05)
    shell(floor, fabric, flat("ceil", "#2B2024", rough=0.9), [("North", -2.2), ("North", 2.2)],
          windows=[("North", -0.5, 0.5, 3.2, 3.7)])
    for wall, (c, size) in {"W": ((-W / 2 + 0.015, D / 2, 0.6), (0.03, D, 1.2)), "E": ((W / 2 - 0.015, D / 2, 0.6), (0.03, D, 1.2))}.items():
        box(f"wainscot_{wall}", c, size, wood)
    # screen + curtains on the South wall
    screen = flat("screen", "#E8ECF0", rough=0.9, emit="#BFD3FF", strength=0.6)
    box("screen", (0, 0.04, 2.2), (5.2, 0.02, 2.6), screen)
    velvet = flat("velvet", "#8E1B24", rough=0.85)
    gold = flat("gold", "#C9A24A", rough=0.3, metal=1.0)
    for s in (-1, 1):
        for i in range(6):
            box(f"curtain_{s}_{i}", (s * (2.75 + i * 0.12), 0.08 + (0.03 if i % 2 else 0), 2.0), (0.12, 0.05, 4.0), velvet)
    box("valance", (0, 0.1, 3.75), (W, 0.08, 0.5), velvet)
    box("fringe", (0, 0.14, 3.48), (W, 0.02, 0.06), gold)
    text("screen_t", "放 映 厅", (0, 0.06, 2.2), 0.4, flat("screen_text", "#9FB4D8", emit="#9FB4D8", strength=0.4), rot=(math.pi / 2, 0, math.pi), font=font)
    # seat rows (folding wooden seats, red cushions)
    seat = flat("seat", "#A0242C", rough=0.8)
    for r in range(4):
        for c in range(-6, 7):
            if abs(c) == 0:
                continue
            x, y = c * 0.55, 2.0 + r * 1.05
            box(f"back_{r}_{c}", (x, y + 0.22, 0.75), (0.5, 0.06, 0.6), seat)
            box(f"cush_{r}_{c}", (x, y, 0.45), (0.48, 0.42, 0.08), seat)
            box(f"arm_{r}_{c}", (x - 0.27, y, 0.55), (0.04, 0.45, 0.06), wood)
    # sealed = red velvet padded doors with brass studs
    def sealed(name, x, y):
        for k in (-1, 1):
            box(f"{name}_leaf{k}", (x + k * OPEN / 4, y, OPEN / 2), (OPEN / 2 - 0.02, 0.06, OPEN), velvet)
            for i in range(4):
                for j in range(6):
                    cyl(f"{name}_stud{k}{i}{j}", (x + k * OPEN / 4 - 0.33 + i * 0.22, y - 0.035, 0.35 + j * 0.3), 0.015, 0.01, gold, rot=(math.pi / 2, 0, 0), verts=8)
    plate_mats = (flat("plate", "#1E1416", rough=0.4), flat("plate_t", "#E6C47A", emit="#E6C47A", strength=1.5))
    generic_doors(font, flat("red", "#D23A2E", rough=0.3, coat=0.5, emit="#D23A2E", strength=0.3), gold, sealed, plate_mats)
    for x in (-3.6, 3.6):
        for y in (2.5, 6.5):
            point = bpy.data.lights.new(f"sconce{x}{y}", "POINT")
            point.energy, point.color, point.shadow_soft_size = 25, hexc("#FFB46A")[:3], 0.1
            ob = cc.link(bpy.data.objects.new(f"sconce{x}{y}", point))
            ob.location = (x, y, 2.4)
            box(f"sconce_shade{x}{y}", (x + (0.05 if x < 0 else -0.05), y, 2.4), (0.06, 0.25, 0.35), flat("shade", "#FFD7A0", emit="#FFB46A", strength=4))
    cc.world(0.0)
    cc.haze(0.05)
    spot("projector", (0, D - 0.3, 3.45), (0, 0.05, 2.2), 4000, "#DCE6FF", angle=20, blend=0.05)
    box("booth_lens", (0, D - 0.12, 3.45), (0.3, 0.05, 0.2), flat("lens", "#DCE6FF", emit="#DCE6FF", strength=20))
    sensor((-1.5, 1.2, 0.02))
    if SHOT == 1:
        cc.camera((2.6, 8.9, 1.7), (-0.6, 0.0, 1.8), lens=17)
    else:
        cc.camera((0.3, 5.7, 1.65), (0, 10, 1.9), lens=18)


def hotel(font):
    """H: a 1990s hotel corridor-hall: patterned carpet, wood dado, striped wallpaper, sconces, numbered doors."""
    def carpet(u, v):
        a, b = (u * 4) % 1, (v * 4) % 1
        d = abs(a - 0.5) + abs(b - 0.5)
        if 0.38 < d < 0.44:
            return "#D9A441"
        if d < 0.16:
            return "#2F5A4A"
        return "#8A2A2A" if d < 0.38 else "#6E1F22"
    floor = pattern("carpet", carpet, 1.6, px=320, rough=0.95, bump=0.05)
    paper = pattern("wallpaper", lambda u, v: "#D8C9A4" if (u * 12) % 1 < 0.6 else "#CDBA90", 1.2, rough=0.8, bump=0.05)
    wood = pattern("dado", lambda u, v: "#5A3420" if (u * 6) % 1 > 0.03 else "#3E2316", 1.2, rough=0.4, coat=0.5)
    shell(floor, paper, flat("ceil", "#EFE6D2", rough=0.9), [("North", -2.2), ("North", 2.2)])
    for wall, (c, size) in {"W": ((-W / 2 + 0.015, D / 2, 0.5), (0.03, D, 1.0)), "E": ((W / 2 - 0.015, D / 2, 0.5), (0.03, D, 1.0)),
                            "S": ((0, 0.015, 0.5), (W, 0.03, 1.0)), "N": ((0, D - 0.015, 0.5), (W, 0.03, 1.0))}.items():
        box(f"dado_{wall}", c, size, wood)
    brass = flat("brass", "#C49A45", rough=0.3, metal=1.0)
    # sealed = a hotel room door: varnished wood, brass number, peephole, handle
    door_wood = flat("door_wood", "#6E3E24", rough=0.35, coat=0.6)
    def sealed(name, x, y):
        box(f"{name}_leaf", (x, y, OPEN / 2), (OPEN - 0.02, 0.05, OPEN), door_wood)
        for k in (-1, 1):
            box(f"{name}_panel{k}", (x + k * 0.5, y - 0.03, 1.2), (0.8, 0.01, 1.6), flat("panel_in", "#7A4629", rough=0.3, coat=0.6))
        cyl(f"{name}_peep", (x, y - 0.035, 1.6), 0.02, 0.01, brass, rot=(math.pi / 2, 0, 0))
        box(f"{name}_handle", (x + 0.8, y - 0.06, 1.0), (0.14, 0.03, 0.03), brass)
    plate_mats = (brass, flat("plate_t", "#2A1A10", rough=0.4))
    generic_doors(font, flat("red", "#B8302A", rough=0.3, coat=0.6), flat("fixed", "#3E2316", rough=0.4, coat=0.5), sealed, plate_mats)
    text("num1", "1207", (-2.2, D - 0.06, 1.95), 0.16, brass, rot=(math.pi / 2, 0, 0), font=font)
    # sconces + console table, a framed picture
    for x in (-3.98, 3.98):
        for y in (2.5, 7.5):
            pl = bpy.data.lights.new(f"sc{x}{y}", "POINT")
            pl.energy, pl.color, pl.shadow_soft_size = 60, hexc("#FFB36B")[:3], 0.12
            ob = cc.link(bpy.data.objects.new(f"sc{x}{y}", pl))
            ob.location = (x * 0.96, y, 2.1)
            cyl(f"scs{x}{y}", (x * 0.97, y, 2.1), 0.1, 0.26, flat("shade", "#F6D9A8", emit="#FFB36B", strength=5))
    box("console", (W / 2 - 0.25, 5.0, 0.8), (0.4, 1.4, 0.05), door_wood)
    box("console_leg", (W / 2 - 0.25, 5.0, 0.4), (0.3, 1.2, 0.78), flat("console_b", "#4A2A18", rough=0.5))
    cyl("vase", (W / 2 - 0.25, 4.7, 1.05), 0.08, 0.45, flat("vase", "#2F5A4A", rough=0.2, coat=0.6))
    box("picture", (W / 2 - 0.02, 5.0, 1.8), (0.03, 1.0, 0.7), flat("pic", "#3A4B3E", rough=0.6))
    box("picture_frame", (W / 2 - 0.015, 5.0, 1.8), (0.02, 1.1, 0.8), brass)
    for y in (2.5, 5.0, 7.5):
        cyl(f"ceilinglamp{y}", (0, y, H - 0.02), 0.22, 0.04, flat("ceil_lamp", "#FFF1D6", emit="#FFE2B0", strength=4))
    cc.world(0.0)
    cc.haze(0.01)
    sensor((0, 1.2, 0.02))
    door_cams((-3.0, 0.6, 1.65), (1.0, 9.0, 1.3), 18)


def factory(font):
    """F: old factory hall: red brick, steel trusses, sawtooth roof lights, painted slogan, roller shutter doors."""
    brick = pattern("brick", brick_fn("#9C4A34", "#C9BBA7", alt="#86402D", rows=16, cols=6), 1.2, px=384, rough=0.9, bump=0.4)
    floor = pattern("concrete", lambda u, v: "#8E8B84" if (u * 3) % 1 > 0.006 and (v * 3) % 1 > 0.006 else "#6E6B65", 3.0, rough=0.8, bump=0.1)
    holes = [(-3.6, 3.6, y, y + 0.9) for y in (1.6, 4.4, 7.2)]
    shell(floor, brick, flat("ceil", "#5B5F63", rough=0.8), [("North", -2.2), ("North", 2.2)], ceiling_holes=holes)
    steel = flat("steel", "#3E4A52", rough=0.5, metal=0.7)
    glass = window_glass("saw_glass", "#E2ECEE")
    for y in (1.6, 4.4, 7.2):
        # sawtooth: a tilted glazing plane above each slot (outside the room box)
        g = box(f"saw_{y}", (0, y + 0.45, H + 0.8), (7.2, 1.7, 0.01), glass, rot=(math.radians(-60), 0, 0))
        for x in range(-3, 4):
            box(f"truss_{y}_{x}", (x * 1.1, y + 0.45, H - 0.15), (0.06, 1.0, 0.3), steel)
    for y in (3.0, 5.8, 8.6):
        box(f"beam_{y}", (0, y, H - 0.25), (W, 0.18, 0.4), steel)
        for x in range(-4, 5):
            box(f"web_{y}_{x}", (x * 0.85, y, H - 0.6), (0.04, 0.12, 0.7), steel, rot=(0, math.radians(35 if x % 2 else -35), 0))
    yellow = flat("safety", "#E3B425", rough=0.6)
    for x in (-3.0, 3.0):
        box(f"line_{x}", (x, 5.0, 0.002), (0.12, 9.4, 0.004), yellow)
    red = flat("slogan", "#B8302A", rough=0.8)
    text("slogan", "安 全 生 产", (-W / 2 + 0.03, 5.0, 2.9), 0.55, red, rot=(math.pi / 2, 0, math.pi / 2), font=font)
    # machines (props) and a crate
    green_m = flat("machine", "#4E6E5E", rough=0.5, metal=0.3)
    box("lathe", (-2.6, 4.5, 0.55), (0.9, 2.4, 1.1), green_m, bevel=0.03)
    box("lathe_top", (-2.6, 4.5, 1.2), (0.5, 1.6, 0.3), flat("machine_d", "#2F3B36", rough=0.4, metal=0.5))
    box("crate", (2.4, 3.0, 0.4), (0.8, 0.8, 0.8), flat("crate", "#9C7A4E", rough=0.8))
    corr = pattern("shutter", lambda u, v: "#7B8084" if (v * 30) % 1 > 0.5 else "#5E6367", 1.0, rough=0.5, metal=0.6, bump=0.6)
    def sealed(name, x, y):
        box(f"{name}_shutter", (x, y, OPEN / 2), (OPEN, 0.04, OPEN), corr)
        box(f"{name}_box", (x, y - 0.12, OPEN + 0.12), (OPEN + 0.1, 0.24, 0.24), flat("shutter_box", "#5E6367", rough=0.5, metal=0.5))
    plate_mats = (flat("plate", "#E8E2D2", rough=0.5), flat("plate_t", "#2A2A2A", rough=0.5))
    generic_doors(font, flat("red", "#C8322B", rough=0.4, coat=0.3), steel, sealed, plate_mats, plate_y=OPEN + 0.55)
    cc.world(0.9)
    cc.sun(55, 15, 7.5, "#FFE9CE")
    cc.haze(0.03)
    fill(220, "#DCE6EE", (0, D / 2, H - 0.6), (0, 0, 0))
    sensor((0.6, 6.3, 0.02))
    door_cams((3.2, 0.6, 1.7), (-1.5, 8.5, 1.6), 17)


def garden(font):
    """G: Suzhou garden hall: white lime walls, grey square floor tiles laid diagonally, dark timber, lattice
    windows (漏窗) casting patterned light, moon-gate surrounds, lattice leaf doors."""
    def tiles45(u, v):
        a, b = (u + v) * 3 % 1, (u - v) * 3 % 1
        return "#55585A" if a < 0.025 or b < 0.025 else "#7D8083"
    floor = pattern("fangzhuan", tiles45, 2.0, px=384, rough=0.7, bump=0.15)
    lime = pattern("lime", lambda u, v: "#F1EEE6" if (u * 37 + v * 13) % 1 > 0.02 else "#E9E5DB", 2.0, rough=0.95, bump=0.05)
    timber = flat("timber", "#3A2A20", rough=0.6, coat=0.2)
    wins = [("East", y0, y0 + 1.6, 1.1, 2.7) for y0 in (1.4, 4.2, 7.0)]
    shell(floor, lime, flat("ceil_board", "#5A4636", rough=0.8), [("North", -2.2), ("North", 2.2)], windows=wins)
    # lattice in each window: a grid of thin timber bars with a diamond in the middle (light pattern)
    for (_, u0, u1, z0, z1) in wins:
        cy, cz = (u0 + u1) / 2, (z0 + z1) / 2
        for k in (-1, 1):
            box(f"lat_fv_{u0}_{k}", (W / 2 - 0.02, cy + k * ((u1 - u0) / 2 + 0.03), cz), (0.08, 0.08, z1 - z0 + 0.16), timber)
            box(f"lat_fh_{u0}_{k}", (W / 2 - 0.02, cy, cz + k * ((z1 - z0) / 2 + 0.03)), (0.08, u1 - u0 + 0.16, 0.08), timber)
        for i in range(1, 8):
            box(f"lat_v_{u0}_{i}", (W / 2, u0 + (u1 - u0) * i / 8, cz), (0.05, 0.03, z1 - z0), timber)
            box(f"lat_h_{u0}_{i}", (W / 2, cy, z0 + (z1 - z0) * i / 8), (0.05, u1 - u0, 0.03), timber)
        for k in (-1, 1):
            box(f"lat_d_{u0}_{k}", (W / 2, cy, cz), (0.05, 0.03, 1.4), timber, rot=(math.radians(45 * k), 0, 0))
    # ceiling beams, plinth line in grey brick
    for y in (1.5, 4.0, 6.5, 9.0):
        box(f"beam_{y}", (0, y, H - 0.15), (W, 0.24, 0.3), timber)
    for name, (c, size) in {"W": ((-W / 2 + 0.01, D / 2, 0.15), (0.02, D, 0.3)), "S": ((0, 0.01, 0.15), (W, 0.02, 0.3))}.items():
        box(f"plinth_{name}", c, size, flat("plinth", "#6E7174", rough=0.8))
    # moon-gate surrounds around the doors (visual ring on the wall), lattice leaf doors when sealed
    def ring(name, x, mat):
        bpy.ops.mesh.primitive_torus_add(major_radius=1.75, minor_radius=0.09, location=(x, D - 0.03, 1.25),
                                         rotation=(math.pi / 2, 0, 0), major_segments=96, minor_segments=8)
        bpy.context.active_object.data.materials.append(mat)
    def sealed(name, x, y):
        for k in range(4):
            lx = x - OPEN / 2 + OPEN / 8 + k * OPEN / 4
            box(f"{name}_leaf{k}", (lx, y, OPEN / 2), (OPEN / 4 - 0.02, 0.05, OPEN), timber)
            for i in range(6):
                box(f"{name}_lat{k}{i}", (lx, y - 0.03, 1.2 + i * 0.15), (OPEN / 4 - 0.1, 0.01, 0.02), flat("paper", "#EDE3C8", rough=0.9))
    red = flat("lacquer", "#A3272A", rough=0.3, coat=0.7)
    ring("ringR", -2.2, red)
    ring("ringF", 2.2, timber)
    plate_mats = (flat("plaque", "#2A211B", rough=0.4, coat=0.5), flat("plaque_t", "#D9B66A", rough=0.3, metal=0.8))
    generic_doors(font, red, timber, sealed, plate_mats, plate_y=OPEN + 0.95, exit_z=OPEN + 1.35)
    # a stone table + stools, a scholar's rock silhouette by the window
    stone = flat("stone", "#9A9C98", rough=0.7)
    cyl("table", (-1.6, 4.5, 0.75), 0.5, 0.08, stone, verts=48)
    cyl("table_base", (-1.6, 4.5, 0.37), 0.22, 0.74, stone, verts=32)
    for k in range(4):
        a = k * math.pi / 2
        cyl(f"stool{k}", (-1.6 + 0.85 * math.cos(a), 4.5 + 0.85 * math.sin(a), 0.22), 0.18, 0.44, stone, verts=24)
    cc.world(1.1)
    cc.sun(35, 105, 8.0, "#FFE6C4")
    fill(120, "#E8EEF2", (0, D / 2, H - 0.5), (0, 0, 0))
    cc.haze(0.02)
    sensor((0.8, 3.2, 0.02))
    door_cams((-3.0, 0.7, 1.65), (2.0, 7.0, 1.4), 17)


def library(font):
    """L: an old library stack room: compact shelving with hand wheels, green banker lamps, card catalogue,
    tall west windows, terrazzo floor, cream walls with a green dado."""
    floor = textured("terrazzo", "Terrazzo005", 1.2, tint="#CFCBBE", tint_mix=0.35, rough_scale=0.5, coat=0.3)
    wall = textured("plaster", "PaintedPlaster017", 2.0, tint="#EDE6D3", tint_mix=0.3, bump=0.1)
    wins = [("West", y0, y0 + 1.5, 1.0, 3.5) for y0 in (1.0, 4.2, 7.4)]
    shell(floor, wall, flat("ceil", "#EAE4D4", rough=0.9), [("North", -2.2), ("North", 2.2)], windows=wins)
    steel = flat("shelf", "#8C948F", rough=0.45, metal=0.4)
    glass = window_glass("glass", "#E7EEEA")
    for (_, u0, u1, z0, z1) in wins:
        box(f"glass_{u0}", (-W / 2, (u0 + u1) / 2, (z0 + z1) / 2), (0.01, u1 - u0, z1 - z0), glass)
        for z in (z0 + 0.8, z0 + 1.6):
            box(f"mull_{u0}_{z}", (-W / 2 + 0.02, (u0 + u1) / 2, z), (0.05, u1 - u0, 0.04), flat("winframe", "#6F7F78", rough=0.5))
        box(f"mullv_{u0}", (-W / 2 + 0.02, (u0 + u1) / 2, (z0 + z1) / 2), (0.05, 0.04, z1 - z0), flat("winframe", "#6F7F78", rough=0.5))
    # compact shelving: rows along x with end panels + hand wheels, book spines
    spine_cols = ["#7A2E2A", "#2E4B6A", "#C9B27C", "#3F5E3A", "#8A6B3E", "#5B3A5E", "#D8CFB8", "#2A2A2A"]
    for r, x in enumerate((-3.1, -1.9, 1.9, 3.1)):
        box(f"shelf_{r}", (x, 5.0, 1.1), (0.6, 4.6, 2.2), steel)
        box(f"endpanel_{r}", (x, 2.67, 1.1), (0.64, 0.05, 2.24), flat("endpanel", "#A9B3AC", rough=0.4, metal=0.3))
        cyl(f"wheel_{r}", (x, 2.62, 1.1), 0.16, 0.03, flat("wheel", "#2F3A35", rough=0.3, metal=0.6), rot=(math.pi / 2, 0, 0), verts=24)
        text(f"shelfno_{r}", f"{r + 1:02d}", (x, 2.64, 1.75), 0.14, flat("shelfno", "#2E4B3A", rough=0.5), rot=(math.pi / 2, 0, 0), font=font)
        for side in (-1, 1):
            for lvl in range(5):
                y = 2.8
                i = 0
                while y < 7.2:
                    w = 0.035 + ((r * 7 + lvl * 3 + i * 5) % 4) * 0.012
                    hgt = 0.26 + ((r + lvl + i) % 3) * 0.04
                    box(f"book_{r}_{side}_{lvl}_{i}", (x + side * 0.31, y + w / 2, 0.12 + lvl * 0.42 + hgt / 2), (0.02, w, hgt),
                        flat(f"sp{(r + lvl + i) % 8}", spine_cols[(r + lvl + i) % 8], rough=0.7))
                    y += w + 0.004
                    i += 1
    # reading table with green banker lamps near the windows
    wood = flat("table_wood", "#8A5A35", rough=0.45, coat=0.4)
    box("rtable", (0, 1.3, 0.76), (2.6, 0.9, 0.05), wood)
    box("rtable_b", (0, 1.3, 0.38), (2.4, 0.7, 0.74), flat("table_dark", "#5E3D24", rough=0.5))
    for y in (-0.7, 0.7):
        box(f"lamp_shade{y}", (y, 1.3, 1.15), (0.36, 0.16, 0.1), flat("lamp_green", "#1F6A44", rough=0.2, coat=0.8, emit="#E8FFE0", strength=0.4))
        cyl(f"lamp_stem{y}", (y, 1.3, 0.95), 0.015, 0.35, flat("brass", "#C49A45", rough=0.3, metal=1.0))
        pl = bpy.data.lights.new(f"lamp{y}", "POINT")
        pl.energy, pl.color, pl.shadow_soft_size = 20, hexc("#FFD9A0")[:3], 0.05
        cc.link(bpy.data.objects.new(f"lamp{y}", pl)).location = (y, 1.3, 1.05)
    box("catalogue", (3.6, 8.6, 0.65), (0.6, 1.4, 1.3), wood)
    for i in range(5):
        for j in range(3):
            box(f"drawer_{i}_{j}", (3.29, 8.1 + j * 0.47, 0.2 + i * 0.24), (0.01, 0.4, 0.2), flat("drawer", "#9C6A42", rough=0.4))
    dado = flat("dado", "#4F7A64", rough=0.4, coat=0.4)
    for name, (c, size) in {"E": ((W / 2 - 0.01, D / 2, 0.6), (0.02, D, 1.2)), "S": ((0, 0.01, 0.6), (W, 0.02, 1.2))}.items():
        box(f"dado_{name}", c, size, dado)
    grey = flat("fire_door", "#8A8F8C", rough=0.4, metal=0.3)
    def sealed(name, x, y):
        box(f"{name}_leaf", (x, y, OPEN / 2), (OPEN - 0.02, 0.05, OPEN), grey)
        box(f"{name}_bar", (x, y - 0.05, 1.05), (1.6, 0.04, 0.05), flat("bar", "#C8CCC8", rough=0.3, metal=0.8))
        box(f"{name}_win", (x - 0.5, y - 0.03, 1.6), (0.25, 0.01, 0.5), glass)
    plate_mats = (flat("plate", "#EFE9D8", rough=0.5), flat("plate_t", "#2E4B3A", rough=0.5))
    generic_doors(font, flat("red", "#C8322B", rough=0.35, coat=0.5), flat("fixed", "#5E3D24", rough=0.4, coat=0.4), sealed, plate_mats)
    text("stack_sign", "书 库  STACKS", (0, D - 0.04, 3.4), 0.22, flat("sign_t", "#2E4B3A", rough=0.5), rot=(math.pi / 2, 0, 0), font=font)
    cc.world(0.9)
    cc.sun(28, 275, 6.0, "#FFDDB0")
    cc.haze(0.025)
    fill(70, "#E6EEF0", (0, D / 2, H - 0.3), (0, 0, 0))
    sensor((-0.4, 4.0, 0.02))
    if SHOT == 1:
        cc.camera((0.5, 0.5, 1.65), (-0.8, 9.0, 1.3), lens=17)
    else:
        cc.camera((0.3, 7.5, 1.65), (0, 10, 1.9), lens=14)


def main():
    sc = cc.reset()
    font = bpy.data.fonts.load(FONT) if os.path.exists(FONT) else None
    {"P": pool, "M": museum, "S": subway, "C": cinema, "H": hotel, "F": factory, "G": garden, "L": library}[DIR](font)
    sc.render.filepath = OUT
    bpy.ops.render.render(write_still=True)


main()
