"""Chapter 3 art direction CONCEPT, round 3 — E: PASTEL DREAM ARCHITECTURE (after Alexis Christodoulou, Bofill's
La Muralla Roja, Monument Valley). Concept render only (Cycles), not the Unity pipeline.

Picture language: smooth matte plaster in pale pink / peach / pale blue / butter yellow, pastel terrazzo floor,
arches and round openings, a shallow round reflecting pool (3 cm, flush with the floor), stairs that go nowhere
(above 3 m inside, outside the room), globes outside, a flat pastel sky. Light beam = sharp sun shaft through a round
ceiling oculus onto the floor sensor. Coral red only on the Reconfigurable door frame (game-critical).

Game rules respected: 8 x 10 x 4 m interior, North wall doors 2.2 m square at x = -2.2 (sealed, red frame) and
x = +2.2 (connected, light membrane), plates H-1 / H-2, flat floor (pool is a 3 cm recess), deep forms above 3 m or
outside (stair, half-moon arches, oculus), EXIT marker, floor sensor.

Headless:  Blender -b --factory-startup -P Tools/Blender/c3_style_E_pastel.py -- <shot 1|2> <out.png> [--preview]
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import concept_common as cc  # noqa: E402
from concept_common import box, cyl, flat, hexc, text  # noqa: E402
import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Euler, Vector  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:]
SHOT, OUT = int(argv[0]), argv[1]
cc.PREVIEW = "--preview" in argv
W, D, H, OPEN, T = cc.W, cc.D, cc.H, cc.OPEN, cc.T
FONT = "/Library/Fonts/Arial Unicode.ttf"

# palette
PINK = "#F4C9C4"
PINK_DEEP = "#E9AFA9"
PEACH = "#F7D3B5"
BLUE = "#AFD0EC"
BLUE_DEEP = "#9EC3E0"
BUTTER = "#F8E3A0"
IVORY = "#FBF1E6"
MINT = "#BFE3D3"
CORAL = "#E0483A"

SENSOR = (-0.9, 5.4)
SUN_ELEV, SUN_AZIM = 60.0, -110.0


# ------------------------------------------------------------------------------------------------ materials

def plaster(name, color, rough=0.9, noise=0.03):
    """Matte, slightly velvety plaster: a whisper of large-scale tonal variation, no grime."""
    m, nt, b = cc.principled(name)
    tc = nt.nodes.new("ShaderNodeTexCoord")
    nz = nt.nodes.new("ShaderNodeTexNoise")
    nz.inputs["Scale"].default_value = 0.6
    nt.links.new(tc.outputs["Object"], nz.inputs["Vector"])
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    mix.blend_type = "OVERLAY"
    mix.inputs["Factor"].default_value = noise
    a = [i for i in mix.inputs if i.name == "A" and i.type == "RGBA"][0]
    bb = [i for i in mix.inputs if i.name == "B" and i.type == "RGBA"][0]
    out = [o for o in mix.outputs if o.name == "Result" and o.type == "RGBA"][0]
    a.default_value = hexc(color)
    nt.links.new(nz.outputs["Color"], bb)
    nt.links.new(out, b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = rough
    b.inputs["Sheen Weight"].default_value = 0.15
    return m


def terrazzo(name, base, chips, scale=26.0, coat=0.35):
    """Pastel terrazzo: Voronoi cells, each cell either base or one of the chip colours (by cell random)."""
    m, nt, b = cc.principled(name)
    tc = nt.nodes.new("ShaderNodeTexCoord")
    vor = nt.nodes.new("ShaderNodeTexVoronoi")
    vor.inputs["Scale"].default_value = scale
    vor.inputs["Randomness"].default_value = 1.0
    nt.links.new(tc.outputs["Object"], vor.inputs["Vector"])
    # chip mask: small distance-to-centre within a random subset of cells
    sep = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(vor.outputs["Color"], sep.inputs["Color"])
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    cr = ramp.color_ramp
    cr.interpolation = "CONSTANT"
    stops = [(0.0, base)] + [(0.5 + 0.5 * i / len(chips), c) for i, c in enumerate(chips)]
    cr.elements[0].position, cr.elements[0].color = stops[0][0], hexc(stops[0][1])
    cr.elements[1].position, cr.elements[1].color = stops[1][0], hexc(stops[1][1])
    for p, c in stops[2:]:
        e = cr.elements.new(p)
        e.color = hexc(c)
    nt.links.new(sep.outputs["Red"], ramp.inputs["Fac"])
    # chip shape: the cell interior (distance < 0.42), so chips get irregular base-coloured gaps
    lt = nt.nodes.new("ShaderNodeMath")
    lt.operation = "LESS_THAN"
    lt.inputs[1].default_value = 0.40
    nt.links.new(vor.outputs["Distance"], lt.inputs[0])
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    a = [i for i in mix.inputs if i.name == "A" and i.type == "RGBA"][0]
    bb = [i for i in mix.inputs if i.name == "B" and i.type == "RGBA"][0]
    out = [o for o in mix.outputs if o.name == "Result" and o.type == "RGBA"][0]
    a.default_value = hexc(base)
    nt.links.new(lt.outputs[0], mix.inputs["Factor"])
    nt.links.new(ramp.outputs["Color"], bb)
    nt.links.new(out, b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = 0.35
    b.inputs["Coat Weight"].default_value = coat
    b.inputs["Coat Roughness"].default_value = 0.12
    return m


def water(name):
    """Mirror-still pool: pale aqua base under a glassy coat (reads as water over a blue terrazzo bottom)."""
    m, nt, b = cc.principled(name)
    b.inputs["Base Color"].default_value = hexc("#86C3DE")
    b.inputs["Roughness"].default_value = 0.1
    b.inputs["Coat Weight"].default_value = 1.0
    b.inputs["Coat Roughness"].default_value = 0.0
    b.inputs["Coat IOR"].default_value = 1.6
    return m


def emissive(name, color, strength):
    return flat(name, color, rough=0.5, emit=color, strength=strength)


# ------------------------------------------------------------------------------------------------ geometry

def poly_prism(name, pts, depth, material, plane="y", at=0.0, bevel=0.0, smooth=False):
    """Extrude a 2D outline. plane 'y': (u, v) -> (x, z), extruded along -y from y=at (into the room for North at=D);
    plane 'x': (u, v) -> (y, z) extruded along +x from x=at; plane 'z': (u, v) -> (x, y) extruded up from z=at."""
    bm = bmesh.new()
    vs = []
    for u, v in pts:
        if plane == "y":
            vs.append(bm.verts.new((u, at, v)))
        elif plane == "x":
            vs.append(bm.verts.new((at, u, v)))
        else:
            vs.append(bm.verts.new((u, v, at)))
    f = bm.faces.new(vs)
    vec = {"y": (0, -depth, 0), "x": (depth, 0, 0), "z": (0, 0, depth)}[plane]
    ext = bmesh.ops.extrude_face_region(bm, geom=[f])
    bmesh.ops.translate(bm, vec=vec, verts=[e for e in ext["geom"] if isinstance(e, bmesh.types.BMVert)])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = cc.link(bpy.data.objects.new(name, me))
    ob.data.materials.append(material)
    if bevel:
        mod = ob.modifiers.new("bevel", "BEVEL")
        mod.width = bevel
        mod.segments = 3
        mod.limit_method = "ANGLE"
    if smooth:
        for p in me.polygons:
            p.use_smooth = True
    return ob


def arc(cx, cy, r, a0, a1, n=48):
    return [(cx + r * math.cos(a0 + (a1 - a0) * i / n), cy + r * math.sin(a0 + (a1 - a0) * i / n)) for i in range(n + 1)]


def half_moon(cx, base, r, n=48):
    return arc(cx, base, r, 0, math.pi, n)


def rounded_rect(cx, cy, w, h, r, n=8):
    pts = []
    for (qx, qy, a0) in ((cx + w / 2 - r, cy - h / 2 + r, -math.pi / 2), (cx + w / 2 - r, cy + h / 2 - r, 0),
                         (cx - w / 2 + r, cy + h / 2 - r, math.pi / 2), (cx - w / 2 + r, cy - h / 2 + r, math.pi)):
        pts += arc(qx, qy, r, a0, a0 + math.pi / 2, n)
    return pts


def cut(target, cutter):
    cutter.hide_render = True
    cutter.hide_viewport = True
    mod = target.modifiers.new("cut", "BOOLEAN")
    mod.operation = "DIFFERENCE"
    mod.solver = "EXACT"
    mod.object = cutter


def cutter_box(name, center, size):
    return box(name, center, size, flat("cutter", "#000000"))


def cutter_cyl(name, center, r, depth, rot):
    return cyl(name, center, r, depth, flat("cutter", "#000000"), rot=rot, verts=96)


def uv_sphere(name, center, r, material):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=64, v_segments=32, radius=r)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    ob = cc.link(bpy.data.objects.new(name, me))
    ob.data.materials.append(material)
    ob.location = center
    return ob


def sun_dir():
    e, a = math.radians(SUN_ELEV), math.radians(SUN_AZIM)
    return Vector((-math.sin(a) * math.cos(e), math.cos(a) * math.cos(e), -math.sin(e)))


# ------------------------------------------------------------------------------------------------ scene

def build(font):
    wall_pink = plaster("wall_pink", PINK)
    wall_peach = plaster("wall_peach", PEACH)
    wall_blue = plaster("wall_blue", BLUE)
    ceil = flat("ceil", "#BFD9EF", rough=0.9, emit="#BFD9EF", strength=0.12)
    butter = plaster("butter", BUTTER)
    ivory = plaster("ivory", IVORY, rough=0.7)
    deep = plaster("pink_deep", PINK_DEEP)
    floor_m = terrazzo("terrazzo", "#F6E7DC", ["#F2A9A0", "#9EC8E6", "#F6D77E", "#A9DCC6", "#E9B7D8"])

    # floor with a round 3 cm pool recess
    pool_c, pool_r = (1.7, 4.1), 1.25
    fl = box("floor", (0, D / 2, -T / 2), (W + 2 * T, D + 2 * T, T), floor_m)
    cut(fl, cutter_cyl("pool_cut", (pool_c[0], pool_c[1], 0.0), pool_r, 0.06, (0, 0, 0)))
    cyl("pool_water", (pool_c[0], pool_c[1], -0.006), pool_r - 0.002, 0.004, water("water"), verts=96)
    ring = plaster("pool_ring", BUTTER, rough=0.5)
    r_out = cyl("pool_lip", (pool_c[0], pool_c[1], 0.001), pool_r + 0.12, 0.002, ring, verts=96)
    cut(r_out, cutter_cyl("pool_lip_cut", (pool_c[0], pool_c[1], 0.0), pool_r, 0.05, (0, 0, 0)))

    # ceiling with a round oculus above the sensor (sun shaft)
    d = sun_dir()
    t = H / -d.z
    ocx, ocy = SENSOR[0] - d.x * t, SENSOR[1] - d.y * t
    ceiling = box("ceiling", (0, D / 2, H + T / 2), (W + 2 * T, D + 2 * T, T), ceil)
    cut(ceiling, cutter_cyl("oculus_cut", (ocx, ocy, H + T / 2), 0.5, 1.0, (0, 0, 0)))
    # a butter-yellow ring around the oculus
    drum = cyl("drum", (ocx, ocy, H - 0.01), 0.78, 0.02, butter, verts=96)
    cut(drum, cutter_cyl("drum_cut", (ocx, ocy, H), 0.5, 0.2, (0, 0, 0)))

    # walls (each a box with boolean openings)
    def wall(name, center, size, mat):
        return box(name, center, size, mat)
    north = wall("wall_N", (0, D + T / 2, H / 2), (W + 2 * T, T, H), wall_pink)
    south = wall("wall_S", (0, -T / 2, H / 2), (W + 2 * T, T, H), wall_pink)
    west = wall("wall_W", (-W / 2 - T / 2, D / 2, H / 2), (T, D, H), wall_peach)
    east = wall("wall_E", (W / 2 + T / 2, D / 2, H / 2), (T, D, H), wall_peach)
    for x in (-2.2, 2.2):
        cut(north, cutter_box(f"door_cut{x}", (x, D + T / 2, OPEN / 2), (OPEN, T * 3, OPEN)))
    # West: a tall round-arched window (sill 0.5 m), East: a big round window
    arch_y, arch_w = 4.6, 2.0
    aw = poly_prism("arch_cutter", [(arch_y - arch_w / 2, 0.5), (arch_y + arch_w / 2, 0.5)]
                    + arc(arch_y, 2.6, arch_w / 2, 0, math.pi)[1:-1], 1.0, flat("cutter", "#000000"), plane="x", at=-W / 2 - 0.6)
    aw.hide_render = aw.hide_viewport = True
    cut(west, aw)
    cut(east, cutter_cyl("east_round", (W / 2 + T / 2, 6.6, 2.35), 1.0, 1.0, (0, math.pi / 2, 0)))
    cut(east, cutter_cyl("east_round2", (W / 2 + T / 2, 2.6, 2.6), 0.45, 1.0, (0, math.pi / 2, 0)))

    # soft cove fillets in the vertical corners (pure plaster, makes the room read "moulded")
    for (cx, cy, a0) in ((-W / 2, D, -math.pi / 2), (W / 2, D, math.pi), (-W / 2, 0, 0), (W / 2, 0, math.pi / 2)):
        r = 0.45
        sx = 1 if cx < 0 else -1
        sy = 1 if cy == 0 else -1
        pts = [(cx, cy)]
        for i in range(17):
            ang = i / 16 * math.pi / 2
            pts.append((cx + sx * (r - r * math.sin(ang)), cy + sy * (r - r * math.cos(ang))))
        poly_prism(f"cove_{cx}_{cy}", pts, H, wall_pink if cy == D else wall_peach, plane="z", at=0.0)

    # dado band: pale blue lower 1.0 m on the side walls (flat paint, 0 mm relief)
    box("dado_W", (-W / 2 + 0.002, D / 2, 0.5), (0.004, D, 1.0), wall_blue)
    box("dado_E", (W / 2 - 0.002, D / 2, 0.5), (0.004, D, 1.0), wall_blue)
    for x0, x1 in ((-W / 2, -3.3), (-1.1, 1.1), (3.3, W / 2)):
        box(f"dado_N{x0}", ((x0 + x1) / 2, D - 0.002, 0.5), (x1 - x0, 0.004, 1.0), wall_blue)

    # North wall: half-moon arches above each door (proud 3 cm, above 2.2 m is fine), plates inside them
    plate_m = plaster("plate", IVORY, rough=0.5)
    letters = flat("letters", "#3C5B85", rough=0.4)
    red = flat("coral", CORAL, rough=0.45, emit=CORAL, strength=0.25)
    neutral = plaster("frame_ivory", IVORY, rough=0.6)
    for x, name, frame, sealed in ((-2.2, "H-1", red, True), (2.2, "H-2", neutral, False)):
        fw = 0.16
        # frame: two jambs + head, slightly proud, rounded
        for s in (-1, 1):
            box(f"jamb_{name}{s}", (x + s * (OPEN / 2 + fw / 2), D - 0.02, (OPEN + fw) / 2), (fw, 0.06, OPEN + fw), frame, bevel=0.03)
        box(f"head_{name}", (x, D - 0.02, OPEN + fw / 2), (OPEN + 2 * fw, 0.06, fw), frame, bevel=0.03)
        # half-moon above (deep pink lunette with a smaller butter disc)
        poly_prism(f"lunette_{name}", half_moon(x, OPEN + fw, OPEN / 2 + fw), 0.025, deep, plane="y", at=D)
        poly_prism(f"lunette_in_{name}", half_moon(x, OPEN + fw, 0.62), 0.035, butter, plane="y", at=D)
        # name plate: rounded ivory tablet, navy-blue letters
        pz = OPEN + fw + 0.36
        poly_prism(f"plate_{name}", rounded_rect(x, pz, 0.78, 0.36, 0.16), 0.05, plate_m, plane="y", at=D, bevel=0.012)
        text(f"plate_t_{name}", name, (x, D - 0.055, pz), 0.25, letters, rot=(math.pi / 2, 0, 0), font=font, extrude=0.004)
        if sealed:
            # sealed: a smooth pink plaster leaf set in the opening with a soft round relief (closed, no glow)
            box(f"leaf_{name}", (x, D + 0.04, OPEN / 2), (OPEN, 0.08, OPEN), plaster("leaf", "#F1BDB6"))
            cyl(f"leaf_disc_{name}", (x, D - 0.005, OPEN / 2 + 0.05), 0.62, 0.03, plaster("leaf_disc", "#EBA9A1"), rot=(math.pi / 2, 0, 0), verts=96)
            cyl(f"leaf_disc2_{name}", (x, D - 0.02, OPEN / 2 + 0.05), 0.36, 0.03, plaster("leaf_disc2", "#F6CFC9"), rot=(math.pi / 2, 0, 0), verts=96)
        else:
            # connected: luminous membrane, pale gold to blush
            box(f"membrane_{name}", (x, D + 0.02, OPEN / 2), (OPEN, 0.01, OPEN), emissive("membrane", "#FFF2DE", 7.0))

    # stairs to nowhere between the doors: butter-yellow cantilevered treads from 3.0 m up into the ceiling
    n = 6
    for i in range(n):
        z = 3.0 + i * 0.17
        xx = -0.85 + i * 0.3
        box(f"tread{i}", (xx, D - 0.18, z), (0.3, 0.36, 0.17), butter, bevel=0.01)

    # EXIT: mint round floor medallion (flush) + a mint arched niche in the West wall with soft glowing EXIT
    ex = (-2.3, 7.7)
    cyl("exit_pad", (ex[0], ex[1], 0.002), 0.7, 0.004, emissive("exit_pad", "#BFF0D8", 1.6), verts=96)
    cyl("exit_pad_in", (ex[0], ex[1], 0.005), 0.55, 0.004, plaster("exit_pad_in", "#E9FAF1", rough=0.5), verts=96)
    exit_l = emissive("exit_letters", "#2E9C72", 1.0)
    text("exit_floor_t", "EXIT", (ex[0], ex[1], 0.008), 0.32, exit_l, rot=(0, 0, 0), font=font, extrude=0.002)
    # a floating pastel-neon EXIT sign hovering over the pad (2.6 m, out of reach)
    text("exit_float_t", "EXIT", (ex[0], ex[1], 2.75), 0.42, emissive("exit_float", "#3FBF8E", 2.2),
         rot=(math.pi / 2, 0, 0.35), font=font, extrude=0.03)
    text("exit_float_t2", "出口", (ex[0], ex[1], 2.4), 0.28, emissive("exit_float2", "#3FBF8E", 2.2),
         rot=(math.pi / 2, 0, 0.35), font=font, extrude=0.03)
    poly_prism("exit_niche", [(7.6, 0.0), (9.2, 0.0)] + arc(8.4, 1.6, 0.8, 0, math.pi),
               0.03, plaster("mint", MINT), plane="x", at=-W / 2)
    text("exit_wall_t", "EXIT", (-W / 2 + 0.04, 8.4, 1.95), 0.3, emissive("exit_wall_letters", "#2E9C72", 1.2),
         rot=(math.pi / 2, 0, -math.pi / 2), font=font, extrude=0.004)
    text("exit_wall_t2", "出口", (-W / 2 + 0.04, 8.4, 1.6), 0.24, emissive("exit_wall_letters2", "#2E9C72", 1.2),
         rot=(math.pi / 2, 0, -math.pi / 2), font=font, extrude=0.004)

    # the sun shaft: a local haze tube around the shaft (in Unity: a beam mesh with a hand-written additive shader)
    tube = bpy.data.materials.new("shaft_haze")
    tube.use_nodes = True
    tnt = tube.node_tree
    tnt.nodes.remove(tnt.nodes["Principled BSDF"])
    vv = tnt.nodes.new("ShaderNodeVolumePrincipled")
    vv.inputs["Density"].default_value = 0.08
    vv.inputs["Emission Color"].default_value = hexc("#FFE8C4")
    vv.inputs["Emission Strength"].default_value = 0.85
    vv.inputs["Anisotropy"].default_value = 0.55
    vv.inputs["Color"].default_value = hexc("#FFF4E6")
    tnt.links.new(vv.outputs["Volume"], tnt.nodes["Material Output"].inputs["Volume"])
    mid = Vector((SENSOR[0], SENSOR[1], 0.0)) - d * (t / 2)
    bo = cyl("shaft_haze", tuple(mid), 0.5, t - 0.02, tube, verts=96)
    bo.rotation_euler = d.to_track_quat("Z", "Y").to_euler()

    # light sensor: round ivory plate with a butter-yellow lens (flush, 2 cm)
    cyl("sensor", (SENSOR[0], SENSOR[1], 0.01), 0.3, 0.02, plaster("sensor_m", IVORY, rough=0.3), verts=64)
    cyl("sensor_ring", (SENSOR[0], SENSOR[1], 0.021), 0.22, 0.002, plaster("sensor_ring", BLUE_DEEP, rough=0.3), verts=64)
    cyl("sensor_eye", (SENSOR[0], SENSOR[1], 0.023), 0.13, 0.003, emissive("sensor_eye", "#FFD86B", 6.0), verts=64)

    # hanging globe lamp above 3 m and a pale-blue globe sitting in the East round window
    uv_sphere("globe_lamp", (2.6, 2.4, 3.35), 0.32, emissive("globe_lamp", "#FFF3E2", 3.0))
    cyl("globe_rod", (2.6, 2.4, 3.83), 0.008, 0.36, ivory)

    # ---------------------------------------------------------------- outside: dream courtyard
    ground = plaster("ground", "#F5D8C4")
    box("ground", (0, D / 2, -0.3), (80, 80, 0.4), ground)
    # pink walls with stairs to nowhere, west side
    box("out_wall_W", (-11.0, 4.0, 3.5), (0.6, 14, 7), plaster("out_pink", "#F2B8B0"))
    for i in range(11):
        box(f"out_stair{i}", (-6.6, 1.6 + i * 0.5, 0.2 + i * 0.4), (1.2, 0.5, 0.4), butter)
    box("out_stair_wall", (-7.6, 4.4, 2.6), (0.6, 6.0, 5.2), plaster("out_coral", "#F4A99F"))
    box("out_wall_W2", (-8.0, 10.5, 2.2), (4, 0.6, 4.4), plaster("out_peach", PEACH))
    poly_prism("out_arch_frame", [(-9.8, 0), (-6.2, 0), (-6.2, 4.4), (-9.8, 4.4)], 0.02, plaster("x", "#F2B8B0"), plane="y", at=10.2)
    uv_sphere("out_globe_W", (-5.6, 7.6, 0.9), 0.9, plaster("out_globe", BLUE_DEEP, rough=0.5))
    uv_sphere("out_globe_W2", (-8.4, 2.4, 0.5), 0.5, plaster("out_globe2", BUTTER, rough=0.5))
    box("out_tower", (-14, 8.0, 6.0), (3, 3, 12), plaster("out_tower", BLUE))
    # east side seen through the round window: blue wall, yellow stair climbing to nothing, a pink globe
    box("out_wall_E", (11.0, 6.0, 4.0), (0.6, 16, 8), plaster("out_blue", BLUE))
    for i in range(12):
        box(f"out_stairE{i}", (10.3, 9.0 - i * 0.45, 0.6 + i * 0.36), (0.8, 0.45, 0.36), plaster("out_coral_soft", "#F4A79D"))
    uv_sphere("out_globe_E", (6.9, 9.6, 2.0), 1.6, plaster("out_globe_E", "#F7C9D8", rough=0.5))
    # sky: flat pastel gradient (no sun disc, no clouds — deliberately fake)
    w = bpy.context.scene.world
    w.use_nodes = True
    nt = w.node_tree
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(tc.outputs["Generated"], sep.inputs["Vector"])
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position, ramp.color_ramp.elements[0].color = 0.0, hexc("#FBE3D6")
    ramp.color_ramp.elements[1].position, ramp.color_ramp.elements[1].color = 0.35, hexc("#A9CFEA")
    nt.links.new(sep.outputs["Z"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], nt.nodes["Background"].inputs["Color"])
    nt.nodes["Background"].inputs["Strength"].default_value = 1.2

    # light: crisp sun (the shaft), soft warm bounce, faint haze so the shaft reads
    s = cc.sun(SUN_ELEV, SUN_AZIM, 9.0, "#FFF1DC")
    s.data.angle = math.radians(0.3)
    area = bpy.data.lights.new("fill", "AREA")
    area.energy, area.shape, area.size, area.size_y = 90, "RECTANGLE", 7.0, 9.0
    area.color = hexc("#FFE9E2")[:3]
    ob = cc.link(bpy.data.objects.new("fill", area))
    ob.location = (0, D / 2, H - 0.02)
    hz = bpy.data.materials.new("haze")
    hz.use_nodes = True
    hnt = hz.node_tree
    hnt.nodes.remove(hnt.nodes["Principled BSDF"])
    v = hnt.nodes.new("ShaderNodeVolumePrincipled")
    v.inputs["Density"].default_value = 0.008
    v.inputs["Color"].default_value = hexc("#FFF2E6")
    hnt.links.new(v.outputs["Volume"], hnt.nodes["Material Output"].inputs["Volume"])
    # (no room-wide haze: the dream air is perfectly clear, only the shaft glows)


def main():
    sc = cc.reset()
    sc.view_settings.view_transform = "Khronos PBR Neutral"
    sc.view_settings.look = "None"
    sc.view_settings.exposure = -0.2
    sc.cycles.max_bounces = 10
    sc.cycles.volume_bounces = 1
    font = bpy.data.fonts.load(FONT) if os.path.exists(FONT) else None
    build(font)
    if SHOT == 1:
        cc.camera((1.9, 0.6, 1.65), (-0.7, 9.0, 1.7), lens=16)
    else:
        cc.camera((0.0, 5.0, 1.65), (0.0, 10.0, 2.05), lens=17)
    sc.render.filepath = OUT
    bpy.ops.render.render(write_still=True)


main()
