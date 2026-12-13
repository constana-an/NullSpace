"""Chapter 3 art direction CONCEPT: a Chinese school teaching building (playtest 2026-11-12, user's new direction).
Concept stage only (Cycles render), not the Unity pipeline. Built to game rules: 4 m rooms, 2.2 m square door
openings, touchable relief <= 3 cm below 3 m, floor flat.

Headless:  Blender -b --factory-startup -P Tools/Blender/c3_school_concept.py -- <shot 1|2|3> <out.png> <texdir> [--preview]
  shot 1  classroom interior toward the blackboard: corridor-side wall with a Reconfigurable door (sealed = closed
          painted door leaves) and a Fixed door (connected = lit film), class plates above, east steel windows
  shot 2  afternoon sun through the steel windows across the terrazzo onto a light sensor (beam mechanic), EXIT sign
  shot 3  out of the window: the courtyard and the opposite teaching block (white tile, blue glass, open corridors)
Textures: ambientCG CC0 (Terrazzo005, PaintedPlaster017, Paint004, Tiles039) in <texdir>/<id>/<id>_1K-JPG_*.jpg.
Coordinates: x right (east), y forward (north), z up; room interior x in [-W/2, W/2], y in [0, D], z in [0, H].
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Euler, Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["1", "/tmp/school.png", "."]
SHOT, OUT, TEX = int(argv[0]), argv[1], argv[2]
PREVIEW = "--preview" in argv
FONT = "/Library/Fonts/Arial Unicode.ttf"   # concept only (has CJK); not shipped
W, D, H = 8.0, 10.0, 4.0
T = 0.25
OPEN = 2.2


def hexc(h, a=1.0):
    h = h.lstrip("#")
    srgb = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return (*[c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in srgb], a)


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    prefs.compute_device_type = "METAL"
    prefs.get_devices()
    for d in prefs.devices:
        d.use = d.type == "METAL"
    sc.cycles.device = "GPU"
    sc.cycles.samples = 32 if PREVIEW else 128
    sc.cycles.use_denoising = True
    sc.cycles.max_bounces = 8
    sc.render.resolution_x, sc.render.resolution_y = (960, 540) if PREVIEW else (1920, 1080)
    sc.view_settings.view_transform = "AgX"
    sc.view_settings.look = "AgX - Medium High Contrast"
    sc.world = bpy.data.worlds.new("World")
    return sc


# ------------------------------------------------------------------------------------------------ materials

def principled(name):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    return m, m.node_tree, m.node_tree.nodes["Principled BSDF"]


def flat(name, color, rough=0.6, metal=0.0, emit=None, strength=0.0, coat=0.0, alpha=1.0, transmission=0.0):
    m, nt, b = principled(name)
    b.inputs["Base Color"].default_value = hexc(color)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    b.inputs["Coat Weight"].default_value = coat
    b.inputs["Alpha"].default_value = alpha
    b.inputs["Transmission Weight"].default_value = transmission
    if emit:
        b.inputs["Emission Color"].default_value = hexc(emit)
        b.inputs["Emission Strength"].default_value = strength
    return m


def window_glass(name, tint="#DDE8E6"):
    """Transparent to shadow rays (so the sun gets in), with a faint reflection."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.remove(nt.nodes["Principled BSDF"])
    tr = nt.nodes.new("ShaderNodeBsdfTransparent")
    tr.inputs["Color"].default_value = hexc(tint)
    gl = nt.nodes.new("ShaderNodeBsdfGlossy")
    gl.inputs["Roughness"].default_value = 0.02
    mix = nt.nodes.new("ShaderNodeMixShader")
    mix.inputs["Fac"].default_value = 0.08
    nt.links.new(tr.outputs[0], mix.inputs[1])
    nt.links.new(gl.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], nt.nodes["Material Output"].inputs["Surface"])
    return m


def textured(name, tex_id, metres, tint=None, tint_mix=1.0, rough_scale=1.0, coat=0.0, bump=0.3):
    """Box-projected ambientCG material in object space; one texture tile = `metres` m."""
    m, nt, b = principled(name)
    folder = os.path.join(TEX, tex_id)
    def img(kind, colour=True):
        p = os.path.join(folder, f"{tex_id}_1K-JPG_{kind}.jpg")
        if not os.path.exists(p):
            return None
        n = nt.nodes.new("ShaderNodeTexImage")
        n.image = bpy.data.images.load(p)
        if not colour:
            n.image.colorspace_settings.name = "Non-Color"
        n.projection = "BOX"
        n.projection_blend = 0.2
        nt.links.new(mapping.outputs["Vector"], n.inputs["Vector"])
        return n
    coord = nt.nodes.new("ShaderNodeTexCoord")
    mapping = nt.nodes.new("ShaderNodeMapping")
    mapping.inputs["Scale"].default_value = (1 / metres,) * 3
    nt.links.new(coord.outputs["Object"], mapping.inputs["Vector"])
    col = img("Color")
    if tint:
        mix = nt.nodes.new("ShaderNodeMix")
        mix.data_type = "RGBA"
        mix.blend_type = "MULTIPLY" if tint_mix >= 0 else "MIX"
        mix.inputs["Factor"].default_value = abs(tint_mix)
        a_in = [i for i in mix.inputs if i.name == "A" and i.type == "RGBA"][0]
        b_in = [i for i in mix.inputs if i.name == "B" and i.type == "RGBA"][0]
        out = [o for o in mix.outputs if o.name == "Result" and o.type == "RGBA"][0]
        nt.links.new(col.outputs["Color"], a_in)
        b_in.default_value = hexc(tint)
        nt.links.new(out, b.inputs["Base Color"])
    else:
        nt.links.new(col.outputs["Color"], b.inputs["Base Color"])
    rough = img("Roughness", colour=False)
    if rough:
        mul = nt.nodes.new("ShaderNodeMath")
        mul.operation = "MULTIPLY"
        mul.inputs[1].default_value = rough_scale
        nt.links.new(rough.outputs["Color"], mul.inputs[0])
        nt.links.new(mul.outputs["Value"], b.inputs["Roughness"])
    nrm = img("NormalGL", colour=False)
    if nrm:
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nm.inputs["Strength"].default_value = bump
        nt.links.new(nrm.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], b.inputs["Normal"])
    b.inputs["Coat Weight"].default_value = coat
    b.inputs["Coat Roughness"].default_value = 0.15
    return m


# ------------------------------------------------------------------------------------------------ geometry helpers

def link(ob):
    bpy.context.scene.collection.objects.link(ob)
    return ob


def box(name, center, size, material, rot=None, bevel=0.0):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = link(bpy.data.objects.new(name, me))
    ob.data.materials.append(material)
    ob.location = Vector(center)
    if rot:
        ob.rotation_euler = Euler(rot)
    if bevel:
        mod = ob.modifiers.new("bevel", "BEVEL")
        mod.width = bevel
        mod.segments = 2
    return ob


def cyl(name, center, radius, depth, material, rot=(0, 0, 0), verts=32):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=verts, radius1=radius, radius2=radius, depth=depth)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    ob = link(bpy.data.objects.new(name, me))
    ob.data.materials.append(material)
    ob.location = Vector(center)
    ob.rotation_euler = Euler(rot)
    return ob


def text(name, body, center, size, material, rot, extrude=0.003, font=None):
    cu = bpy.data.curves.new(name, "FONT")
    cu.body = body
    cu.size = size
    cu.align_x = "CENTER"
    cu.align_y = "CENTER"
    cu.extrude = extrude
    if font:
        cu.font = font
    ob = link(bpy.data.objects.new(name, cu))
    ob.data.materials.append(material)
    ob.location = Vector(center)
    ob.rotation_euler = Euler(rot)
    return ob


def wall_with_holes(name, plane, coord, u_range, v_range, holes, material, outward=1, thickness=T):
    """Slab in plane 'x' (u=y, v=z) or 'y' (u=x, v=z) or 'z' (u=x, v=y) with rectangular holes (u0, u1, v0, v1)."""
    holes = [(h[0], h[1], max(h[2], v_range[0]), min(h[3], v_range[1])) for h in holes if h[3] > v_range[0] and h[2] < v_range[1]]
    us = sorted({u_range[0], u_range[1], *[h[0] for h in holes], *[h[1] for h in holes]})
    vs = sorted({v_range[0], v_range[1], *[h[2] for h in holes], *[h[3] for h in holes]})
    c = coord + outward * thickness / 2
    for i in range(len(us) - 1):
        for j in range(len(vs) - 1):
            cu, cv = (us[i] + us[i + 1]) / 2, (vs[j] + vs[j + 1]) / 2
            if any(h[0] <= cu <= h[1] and h[2] <= cv <= h[3] for h in holes):
                continue
            su, sv = us[i + 1] - us[i], vs[j + 1] - vs[j]
            if plane == "x":
                box(f"{name}_{i}_{j}", (c, cu, cv), (thickness, su, sv), material)
            elif plane == "y":
                box(f"{name}_{i}_{j}", (cu, c, cv), (su, thickness, sv), material)
            else:
                box(f"{name}_{i}_{j}", (cu, cv, c), (su, sv, thickness), material)


# ------------------------------------------------------------------------------------------------ the school kit

class School:
    WAINSCOT = 1.2           # green oil-paint dado height
    def __init__(self):
        self.font = bpy.data.fonts.load(FONT) if os.path.exists(FONT) else None
        self.terrazzo = textured("terrazzo", "Terrazzo005", 1.2, tint="#D9D6CC", tint_mix=0.35, rough_scale=0.55, coat=0.35)
        self.plaster = textured("plaster", "PaintedPlaster017", 2.0, tint="#F4F1E8", tint_mix=0.25, bump=0.15)
        self.green = textured("dado_green", "Paint004", 1.5, tint="#5F9E80", tint_mix=0.92, rough_scale=0.45, coat=0.4, bump=0.1)
        self.green_line = flat("dado_line", "#2F5E49", rough=0.35, coat=0.3)
        self.tile = textured("facade_tile", "Tiles039", 0.9, tint="#F2F0EA", tint_mix=0.2, coat=0.2)
        self.brass = flat("brass_strip", "#B08A4A", rough=0.3, metal=1.0)
        self.steel = flat("window_steel", "#7FA9A0", rough=0.45, metal=0.2, coat=0.2)   # painted steel window frames
        self.glass = window_glass("glass")
        self.blue_glass = flat("blue_glass", "#6F9DB8", rough=0.08, metal=0.4)
        self.board = flat("blackboard", "#2E4A3E", rough=0.85)
        self.board_frame = flat("board_frame", "#8E9A9A", rough=0.4, metal=0.6)
        self.chalk = flat("chalk", "#E8E6DE", rough=0.9, emit="#E8E6DE", strength=0.15)
        self.red = flat("signal_red", "#C8322B", rough=0.35, coat=0.5)        # Reconfigurable: red-painted door frame
        self.fixed = flat("fixed_frame", "#5B4636", rough=0.4, coat=0.4)      # Fixed: brown-varnished wood frame
        self.leaf = flat("door_leaf", "#A1523A", rough=0.4, coat=0.5)         # sealed: closed painted door leaves
        self.leaf_fixed = flat("door_leaf_fixed", "#6B5442", rough=0.4, coat=0.5)
        self.film = flat("film_open", "#FFF6E2", emit="#FFF3DA", strength=6.0)
        self.plate = flat("plate_white", "#F3F1EA", rough=0.5)
        self.plate_red = flat("plate_red", "#B8302A", rough=0.4)
        self.ink = flat("ink", "#202020", rough=0.6)
        self.tube = flat("tube", "#FFFFFF", emit="#F3F7FF", strength=6.0)
        self.fixture = flat("fixture", "#E9E9E4", rough=0.4, metal=0.3)
        self.exit_green = flat("exit_green", "#1E9E55", emit="#2BC46B", strength=7.0)
        self.exit_white = flat("exit_white", "#FFFFFF", emit="#FFFFFF", strength=7.0)
        self.sensor = flat("sensor", "#2A2F33", rough=0.2, metal=0.5)
        self.sensor_lit = flat("sensor_lit", "#FFD27A", emit="#FFC45A", strength=12.0)
        self.desk_wood = flat("desk_wood", "#C99A63", rough=0.5, coat=0.3)
        self.desk_steel = flat("desk_steel", "#3D5B55", rough=0.5, metal=0.5)
        self.red_text = flat("red_text", "#C0302A", rough=0.5)
        self.yellow_tape = flat("tape", "#E2B530", rough=0.6)

    # room shell -------------------------------------------------------------------------------------------------
    def room(self, doors, windows):
        """doors: list of (wall, offset) ; windows: list of (wall, u0, u1, z0, z1)."""
        box("floor", (0, D / 2, -T / 2), (W + 2 * T, D + 2 * T, T), self.terrazzo)
        # brass divider strips every 1.2 m (flush inlay)
        for i in range(-3, 4):
            box(f"strip_x{i}", (i * 1.2, D / 2, 0.001), (0.012, D, 0.002), self.brass)
        for j in range(1, 9):
            box(f"strip_y{j}", (0, j * 1.2, 0.001), (W, 0.012, 0.002), self.brass)
        box("ceiling", (0, D / 2, H + T / 2), (W + 2 * T, D + 2 * T, T), self.plaster)
        walls = {"West": ("x", -W / 2, (0, D), -1), "East": ("x", W / 2, (0, D), 1),
                 "South": ("y", 0.0, (-W / 2, W / 2), -1), "North": ("y", D, (-W / 2, W / 2), 1)}
        for wall, (plane, coord, urange, out) in walls.items():
            holes = [(o - OPEN / 2, o + OPEN / 2, 0.0, OPEN) for (w, o) in doors if w == wall]
            holes += [(u0, u1, z0, z1) for (w, u0, u1, z0, z1) in windows if w == wall]
            # structure slab (white), then the green dado skin and the dado line, flush (2 cm, honest relief)
            wall_with_holes(f"wall_{wall}", plane, coord, urange, (0, H), holes, self.plaster, outward=out)
            skin_holes = [h for h in holes if h[2] < self.WAINSCOT]
            wall_with_holes(f"dado_{wall}", plane, coord - out * 0.0, urange, (0, self.WAINSCOT), skin_holes, self.green,
                            outward=-out, thickness=0.02)
            wall_with_holes(f"dadoline_{wall}", plane, coord, urange, (self.WAINSCOT, self.WAINSCOT + 0.05),
                            [h for h in holes if h[2] < self.WAINSCOT + 0.05 and h[3] > self.WAINSCOT], self.green_line,
                            outward=-out, thickness=0.025)

    # door (2.2 m square opening, game rule) ---------------------------------------------------------------------
    def door(self, name, wall, offset, kind, state, label, link_text):
        """kind: 'Fixed' | 'Reconfigurable'; state: 'open' (connected film) | 'sealed' (closed painted leaves)."""
        frame = self.red if kind == "Reconfigurable" else self.fixed
        leaf = self.leaf if kind == "Reconfigurable" else self.leaf_fixed
        x = -W / 2 if wall == "West" else W / 2
        inward = 1 if wall == "West" else -1
        fx = x + inward * (0.02 - T / 2)
        ft = 0.12
        # frame: jambs + head, flush architrave 2 cm proud of the wall (honest)
        for s in (-1, 1):
            box(f"{name}_jamb{s}", (fx, offset + s * (OPEN / 2 + ft / 2), OPEN / 2 + ft / 2), (0.04 + T, ft, OPEN + ft), frame)
        box(f"{name}_head", (fx, offset, OPEN + ft / 2), (0.04 + T, OPEN + 2 * ft, ft), frame)
        if state == "sealed":
            # two closed leaves, each with the classic small high glass pane and a kick plate
            for s in (-1, 1):
                cy = offset + s * OPEN / 4
                box(f"{name}_leaf{s}", (x, cy, OPEN / 2), (0.05, OPEN / 2 - 0.01, OPEN), leaf)
                box(f"{name}_pane{s}", (x + inward * 0.03, cy, 1.55), (0.01, 0.45, 0.5), self.glass)
                box(f"{name}_pane_frame{s}", (x + inward * 0.028, cy, 1.55), (0.008, 0.52, 0.57), frame)
                box(f"{name}_kick{s}", (x + inward * 0.03, cy, 0.12), (0.006, OPEN / 2 - 0.12, 0.2), self.brass)
                cyl(f"{name}_handle{s}", (x + inward * 0.06, offset + s * 0.1, 1.0), 0.015, 0.14, self.brass, rot=(0, 0, 0))
        else:
            box(f"{name}_film", (x, offset, OPEN / 2), (0.01, OPEN, OPEN), self.film)
        # class plate: sticks out of the wall above the door, perpendicular (classic 班牌), white with red header
        py = offset + OPEN / 2 + 0.1
        pz = OPEN + 0.55
        px = x + inward * 0.33
        box(f"{name}_plate_arm", (x + inward * 0.06, py, pz + 0.24), (0.12, 0.03, 0.03), self.board_frame)
        box(f"{name}_plate", (px, py, pz), (0.5, 0.03, 0.42), self.plate)
        box(f"{name}_plate_head", (px, py, pz + 0.15), (0.5, 0.032, 0.12), self.plate_red)
        for side in (-1, 1):
            text(f"{name}_label{side}", label, (px, py + side * 0.018, pz - 0.05), 0.17, self.ink,
                 rot=(math.pi / 2, 0, 0 if side < 0 else math.pi), font=self.font)
            text(f"{name}_link{side}", link_text, (px, py + side * 0.018, pz + 0.15), 0.07, self.plate,
                 rot=(math.pi / 2, 0, 0 if side < 0 else math.pi), font=self.font)

    def windows(self, wall, u0, u1, z0, z1, panes=4):
        """Steel window band in the East wall: painted frames, 2 x panes lights, a sill."""
        x = W / 2
        box(f"sill_{u0}", (x - 0.1, (u0 + u1) / 2, z0 - 0.03), (0.22, u1 - u0 + 0.1, 0.06), self.terrazzo)
        box(f"glass_{u0}", (x, (u0 + u1) / 2, (z0 + z1) / 2), (0.01, u1 - u0, z1 - z0), self.glass)
        n = panes
        for i in range(n + 1):
            y = u0 + (u1 - u0) * i / n
            box(f"mull_{u0}_{i}", (x - 0.02, y, (z0 + z1) / 2), (0.06, 0.05, z1 - z0), self.steel)
        for z in (z0, z0 + (z1 - z0) * 0.62, z1):
            box(f"tran_{u0}_{z}", (x - 0.02, (u0 + u1) / 2, z), (0.06, u1 - u0, 0.05), self.steel)

    def blackboard(self):
        y = D - 0.02
        box("board", (0.6, y, 1.65), (4.2, 0.03, 1.25), self.board)
        box("board_frame_b", (0.6, y - 0.01, 1.0), (4.3, 0.06, 0.06), self.board_frame)   # chalk ledge (3 cm proud)
        box("board_frame_t", (0.6, y - 0.005, 2.3), (4.3, 0.03, 0.04), self.board_frame)
        text("chalk1", "3-2  展开 / 折叠", (0.0, y - 0.02, 1.95), 0.16, self.chalk, rot=(math.pi / 2, 0, 0), font=self.font)
        text("chalk2", "H-1 → R-2 ?", (1.2, y - 0.02, 1.55), 0.13, self.chalk, rot=(math.pi / 2, 0, 0), font=self.font)
        # motto in red characters above the board
        text("motto", "勤 奋   求 实   创 新", (0.6, y - 0.02, 3.15), 0.26, self.red_text, rot=(math.pi / 2, 0, 0), font=self.font)
        # clock
        cyl("clock", (0.6, y - 0.03, 2.75), 0.17, 0.04, self.plate, rot=(math.pi / 2, 0, 0))
        cyl("clock_rim", (0.6, y - 0.025, 2.75), 0.19, 0.03, self.ink, rot=(math.pi / 2, 0, 0))

    def lights(self):
        for y in (2.5, 5.0, 7.5):
            for x in (-1.8, 1.8):
                box(f"fix_{x}_{y}", (x, y, H - 0.42), (0.18, 1.3, 0.04), self.fixture)
                for s in (-1, 1):
                    cyl(f"tube_{x}_{y}_{s}", (x + s * 0.05, y, H - 0.46), 0.016, 1.22, self.tube, rot=(math.pi / 2, 0, 0))
                for s in (-1, 1):
                    box(f"rod_{x}_{y}_{s}", (x, y + s * 0.5, H - 0.2), (0.01, 0.01, 0.42), self.fixture)

    def desks(self, rows=3, cols=3):
        for r in range(rows):
            for c in range(cols):
                x, y = -1.9 + c * 1.6, 3.0 + r * 1.5
                box(f"desk_{r}_{c}", (x, y, 0.74), (1.1, 0.45, 0.03), self.desk_wood, bevel=0.005)
                box(f"desk_box_{r}_{c}", (x, y + 0.02, 0.62), (1.05, 0.4, 0.2), self.desk_steel)
                for sx in (-0.5, 0.5):
                    box(f"desk_leg_{r}_{c}_{sx}", (x + sx, y, 0.36), (0.03, 0.4, 0.72), self.desk_steel)
                for sx in (-0.27, 0.27):
                    box(f"stool_{r}_{c}_{sx}", (x + sx, y - 0.45, 0.44), (0.32, 0.28, 0.03), self.desk_wood)
                    box(f"stool_leg_{r}_{c}_{sx}", (x + sx, y - 0.45, 0.22), (0.26, 0.22, 0.44), self.desk_steel)

    def exit_sign(self, at, rot):
        box("exit_box", at, (0.36, 0.06, 0.15), self.exit_green, rot=rot)
        text("exit_text", "安全出口  EXIT", (at[0] + 0.035, at[1], at[2]), 0.05, self.exit_white, rot=(math.pi / 2, 0, rot[2]), font=self.font)

    def sensor_plate(self, at):
        cyl("sensor_base", at, 0.28, 0.02, self.sensor)
        cyl("sensor_eye", (at[0], at[1], at[2] + 0.012), 0.14, 0.006, self.sensor_lit)
        for i in range(4):
            a = i * math.pi / 2
            box(f"tape_{i}", (at[0] + 0.55 * math.cos(a), at[1] + 0.55 * math.sin(a), 0.001),
                (0.6 if i % 2 == 0 else 0.06, 0.06 if i % 2 == 0 else 0.6, 0.002), self.yellow_tape, rot=(0, 0, a + math.pi / 2 if i % 2 else 0))


def exterior(k):
    """Courtyard + the opposite teaching block east of the room (white tile, blue glass, open corridors)."""
    box("ground", (40, 20, -0.06), (90, 120, 0.1), flat("asphalt", "#7C7A74", rough=0.9))
    box("track", (28, 20, -0.005), (22, 80, 0.01), flat("track", "#B5523F", rough=0.9))
    for i in range(6):
        box(f"lane_{i}", (18.5 + i * 3.8, 20, 0.002), (0.08, 80, 0.004), flat(f"lane{i}", "#EDEBE4", rough=0.8))
    bx = 48.0
    floors, fh = 5, 3.6
    box("block", (bx + 6, 10, floors * fh / 2), (12, 60, floors * fh), k.tile)
    for f in range(floors):
        z = f * fh
        box(f"slab_{f}", (bx - 1.0, 10, z + 0.1), (2.2, 60, 0.2), k.plaster)               # open corridor floor
        box(f"rail_{f}", (bx - 2.05, 10, z + 0.65), (0.12, 60, 1.1), k.tile)                 # parapet
        box(f"railcap_{f}", (bx - 2.05, 10, z + 1.22), (0.18, 60, 0.06), flat(f"cap{f}", "#7FA9A0", rough=0.5))
        for i in range(12):
            y = -18 + i * 5
            box(f"win_{f}_{i}", (bx + 0.01, y, z + 1.9), (0.04, 3.2, 1.6), k.blue_glass)
            box(f"door_{f}_{i}", (bx + 0.01, y + 2.2, z + 1.2), (0.05, 0.9, 2.1), k.leaf)
    box("stair_core", (bx + 1, 42, floors * fh / 2 + 1), (5, 6, floors * fh + 2), flat("brick", "#B5654A", rough=0.85))
    text("banner", "好好学习  天天向上", (bx - 2.2, 10, floors * fh + 0.9), 1.4, k.red_text, rot=(math.pi / 2, 0, -math.pi / 2), font=k.font)
    box("roof_rail", (bx + 6, 10, floors * fh + 0.5), (12.2, 60.2, 1.0), k.plaster)
    # flagpole + trees
    cyl("pole", (34, 2, 7), 0.07, 14, flat("pole", "#D0D0D0", metal=1, rough=0.2))
    box("flag", (34.8, 2, 13), (1.6, 0.02, 1.0), flat("flag", "#D02A26", rough=0.6))
    leaf = flat("leaf", "#5E7F3E", rough=0.8)
    bark = flat("bark", "#6A5A48", rough=0.9)
    for i, y in enumerate(range(-20, 60, 7)):
        cyl(f"trunk_{i}", (42, y, 2.5), 0.15, 5, bark)
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=3, radius=1.0, location=(42, y, 7.0))
        s = bpy.context.active_object
        s.scale = (1.4, 1.4, 2.6)
        s.data.materials.append(leaf)


def world(strength=1.0):
    w = bpy.context.scene.world
    w.use_nodes = True
    nt = w.node_tree
    sky = nt.nodes.new("ShaderNodeTexSky")
    try:
        sky.sun_elevation = math.radians(28)
        sky.sun_rotation = math.radians(250)
        sky.sun_disc = False
    except Exception:
        pass
    nt.links.new(sky.outputs["Color"], nt.nodes["Background"].inputs["Color"])
    nt.nodes["Background"].inputs["Strength"].default_value = 0.35 * strength


def sun(elev_deg, azim_deg, strength, color):
    l = bpy.data.lights.new("Sun", "SUN")
    l.energy = strength
    l.color = hexc(color)[:3]
    l.angle = math.radians(0.6)
    ob = link(bpy.data.objects.new("Sun", l))
    # light travels along -Z of the object; point it from azimuth/elevation into the room
    ob.rotation_euler = Euler((math.radians(90 - elev_deg), 0, math.radians(azim_deg)), "XYZ")
    return ob


def haze(density):
    """Faint dust in the room so the sun shafts read (the beam mechanic)."""
    m = bpy.data.materials.new("haze")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.remove(nt.nodes["Principled BSDF"])
    v = nt.nodes.new("ShaderNodeVolumePrincipled")
    v.inputs["Density"].default_value = density
    v.inputs["Color"].default_value = hexc("#FFF4E4")
    nt.links.new(v.outputs["Volume"], nt.nodes["Material Output"].inputs["Volume"])
    box("haze", (0, D / 2, H / 2), (W - 0.05, D - 0.05, H - 0.05), m)


def camera(loc, look_at, lens=18.0):
    cam = bpy.data.cameras.new("Cam")
    cam.lens = lens
    cam.clip_end = 500
    ob = link(bpy.data.objects.new("Cam", cam))
    ob.location = Vector(loc)
    ob.rotation_euler = (Vector(look_at) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.camera = ob


def build():
    sc = reset()
    k = School()
    doors = [("West", 7.6), ("West", 2.4)]
    wins = [("East", y0, y0 + 2.6, 0.9, 3.0) for y0 in (0.9, 3.9, 6.9)]
    k.room(doors, wins)
    for (_, u0, u1, z0, z1) in wins:
        k.windows("East", u0, u1, z0, z1)
    k.door("door_front", "West", 7.6, "Reconfigurable", "sealed", "H-1", "→ —")
    k.door("door_back", "West", 2.4, "Fixed", "open", "H-2", "→ R-1")
    k.blackboard()
    k.lights()
    k.desks()
    k.exit_sign((-W / 2 + 0.06, 2.4, OPEN + 0.25), (0, 0, math.pi / 2))
    k.sensor_plate((-1.6, 1.4, 0.01))
    # high corridor-side windows (clerestory) over the west wall would be here; kept plain for readability
    exterior(k)
    world()
    sun(25, 112, 9.0, "#FFD9A8")      # low afternoon sun from the east-south-east, through the steel windows
    haze(0.03 if SHOT == 2 else 0.01)
    # fill: a soft bounce from the windows
    l = bpy.data.lights.new("fill", "AREA")
    l.energy = 120
    l.size, l.shape, l.size_y = 9.0, "RECTANGLE", 2.0
    l.color = hexc("#DDE8F0")[:3]
    f = link(bpy.data.objects.new("fill", l))
    f.location = (W / 2 - 0.3, D / 2, 2.0)
    f.rotation_euler = Euler((0, math.radians(90), 0))
    if SHOT == 1:
        camera((2.9, 0.6, 1.65), (-2.2, 8.2, 1.7), lens=17)
    elif SHOT == 2:
        camera((-3.4, 8.8, 1.7), (1.5, 1.5, 0.6), lens=18)
    else:
        camera((2.6, 5.4, 1.65), (30, 12, 5.5), lens=22)
    sc.render.filepath = OUT
    bpy.ops.render.render(write_still=True)


build()
