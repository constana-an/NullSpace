"""Chapter 3 art direction CONCEPT round 3, style A: PIRANESI ETCHING ("Carceri d'invenzione").
Concept stage only (Cycles + Python post), not the Unity pipeline.

The game room (8 x 10 x 4 m, flat floor, two 2.2 m doors in the North wall) is a pit at the bottom of an impossible
prison hall: above the 4 m cornice the hall rises to a 44 m vault, with transverse arcades receding north, stairs,
bridges, chains and a pulley wheel (all above 4.5 m). A high west window throws one sun shaft down onto the floor
light sensor. Everything is rendered in grey (beauty) plus three 1-sample data passes (world position, world normal,
class id); Tools/Blender/c3_style_A_hatch.py turns them into a copper-plate etching (world-space hatching that
follows the surfaces, stone joints, ink outlines, paper, one Signal Red accent).

Headless:  Blender -b --factory-startup -P Tools/Blender/c3_style_A_piranesi.py -- <shot 1|2> <passdir> [--preview]
Writes <passdir>/A<shot>_{beauty,pos,nrm,id}.png ; then
           python3 Tools/Blender/c3_style_A_hatch.py <passdir> <shot> <out.png>
Class ids (object pass_index): 0 masonry (joints drawn), 1 RED accent (hatched on a red wash), 2 solid ink
(letters), 3 paper / glow (no hatching: membrane, plates, EXIT plaque), 4 RED glow (sensor eye), 5 plain hatched
(wood, iron, no joints).
"""
import math
import os
import sys

import bmesh

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import concept_common as cc  # noqa: E402
from concept_common import box, cyl, flat, hexc, text, wall_with_holes  # noqa: E402
import bpy  # noqa: E402
from mathutils import Euler, Vector  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:]
SHOT, PASSDIR = int(argv[0]), argv[1]
cc.PREVIEW = "--preview" in argv
W, D, H, OPEN, T = cc.W, cc.D, cc.H, cc.OPEN, cc.T
FONT = "/System/Library/Fonts/Supplemental/BigCaslon.ttf"
FONT_PLATE = "/System/Library/Fonts/Supplemental/Times New Roman Bold.ttf"   # lining figures: 1 must not read as I
POS_C, POS_R = Vector((0.0, 25.0, 20.0)), 60.0     # position pass encoding: p = (P - C) / R * 0.5 + 0.5

SENSOR = (1.2, 7.0)
HALL_X, HALL_Y0, HALL_Y1, GAL_Z = 14.0, -8.0, 64.0, 4.5
ROWS = (14.0, 26.0, 38.0, 50.0)
WIN = (-HALL_X, 7.4, 27.0)                       # west window centre (x, y, z); sun shaft -> sensor


def tag(ob, cls):
    ob.pass_index = cls
    return ob


def tagged(prefix, cls):
    for ob in bpy.data.objects:
        if ob.name.startswith(prefix):
            ob.pass_index = cls


def extrude_xz(name, pts, y0, y1, mat, cls=0):
    """Prism: polygon pts [(x, z)...] in the xz plane, extruded from y0 to y1 (the ngon may be concave)."""
    bm = bmesh.new()
    vs = [bm.verts.new((x, y0, z)) for x, z in pts]
    f = bm.faces.new(vs)
    r = bmesh.ops.extrude_face_region(bm, geom=[f])
    moved = [e for e in r["geom"] if isinstance(e, bmesh.types.BMVert)]
    bmesh.ops.translate(bm, vec=(0, y1 - y0, 0), verts=moved)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = cc.link(bpy.data.objects.new(name, me))
    ob.data.materials.append(mat)
    return tag(ob, cls)


def extrude_yz(name, pts, x0, x1, mat, cls=0):
    bm = bmesh.new()
    vs = [bm.verts.new((x0, y, z)) for y, z in pts]
    f = bm.faces.new(vs)
    r = bmesh.ops.extrude_face_region(bm, geom=[f])
    moved = [e for e in r["geom"] if isinstance(e, bmesh.types.BMVert)]
    bmesh.ops.translate(bm, vec=(x1 - x0, 0, 0), verts=moved)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = cc.link(bpy.data.objects.new(name, me))
    ob.data.materials.append(mat)
    return tag(ob, cls)


def arch_block(name, cx, r_in, r_out_x, z_spring, z_top, y0, y1, mat, seg=28):
    """Wall block with a semicircular arch opening (soffit) cut from below."""
    pts = [(cx - r_in, z_spring)]
    for i in range(1, seg):
        a = math.pi - math.pi * i / seg
        pts.append((cx + r_in * math.cos(a), z_spring + r_in * math.sin(a)))
    pts += [(cx + r_in, z_spring), (cx + r_out_x, z_spring), (cx + r_out_x, z_top), (cx - r_out_x, z_top),
            (cx - r_out_x, z_spring)]
    return extrude_xz(name, pts, y0, y1, mat)


def stair(name, start, axis, sign, n, width, mat, rise=0.25, run=0.36, stringer=True):
    """Cantilevered flight: n steps from start (x, y, z of the first riser foot) going `sign` along `axis`."""
    x, y, z = start
    for i in range(n):
        u = (i + 0.5) * run * sign
        c = (x + u, y, z + (i + 0.5) * rise) if axis == "x" else (x, y + u, z + (i + 0.5) * rise)
        size = (run, width, rise) if axis == "x" else (width, run, rise)
        tag(box(f"{name}_s{i}", c, size, mat), 0)
    if stringer:
        L = n * run
        ang = math.atan2(n * rise, L)
        hyp = math.hypot(L, n * rise)
        mid = (x + sign * L / 2, y, z + n * rise / 2 - 0.35) if axis == "x" else (x, y + sign * L / 2, z + n * rise / 2 - 0.35)
        if axis == "x":
            tag(box(f"{name}_str", mid, (hyp, width, 0.35), mat, rot=(0, -sign * ang, 0)), 0)
        else:
            tag(box(f"{name}_str", mid, (width, hyp, 0.35), mat, rot=(sign * ang, 0, 0)), 0)


def balustrade(name, a, b, z, mat, step=0.5):
    a, b = Vector(a), Vector(b)
    L = (b - a).length
    n = max(2, int(L / step))
    d = (b - a).normalized()
    ang = math.atan2(d.y, d.x)
    tag(box(f"{name}_rail", ((a + b) / 2).to_tuple()[:2] + (z + 1.0,), (L, 0.18, 0.12), mat, rot=(0, 0, ang)), 0)
    for i in range(n + 1):
        p = a + (b - a) * (i / n)
        tag(cyl(f"{name}_p{i}", (p.x, p.y, z + 0.47), 0.06, 0.94, mat, verts=10), 0)


def chain(name, top, length, mat, link_l=0.32):
    n = int(length / (link_l * 0.8))
    for i in range(n):
        z = top[2] - i * link_l * 0.8
        rot = (0, 0, 0) if i % 2 else (0, 0, math.pi / 2)
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=False, segments=12, radius1=0.09, radius2=0.09, depth=link_l)
        me = bpy.data.meshes.new(f"{name}_{i}")
        bm.to_mesh(me)
        bm.free()
        ob = cc.link(bpy.data.objects.new(f"{name}_{i}", me))
        ob.data.materials.append(mat)
        ob.location = (top[0], top[1], z)
        ob.rotation_euler = Euler(rot)
        ob.scale = (1.0, 0.35, 1.0)
        tag(ob, 5)


def wheel(name, c, r, mat):
    """Pulley / treadwheel (Carceri plate IX): rim ring + spokes, axis along y."""
    bm = bmesh.new()
    bmesh.ops.create_circle(bm, cap_ends=False, segments=48, radius=r)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = cc.link(bpy.data.objects.new(name, me))
    ob.data.materials.append(mat)
    ob.location = c
    ob.rotation_euler = (math.pi / 2, 0, 0)
    mod = ob.modifiers.new("solid", "SOLIDIFY")
    mod.thickness = 0.5
    sk = ob.modifiers.new("skin", "WIREFRAME")
    sk.thickness = 0.28
    tag(ob, 5)
    for i in range(8):
        a = i * math.pi / 8
        tag(box(f"{name}_sp{i}", c, (2 * r, 0.18, 0.18), mat, rot=(0, a, 0)), 5)
    tag(cyl(f"{name}_hub", c, 0.35, 0.8, mat, rot=(math.pi / 2, 0, 0)), 5)


def build():
    stone = flat("stone", "#A8A49C", rough=0.9)
    stone_dark = flat("stone_dark", "#8E8980", rough=0.9)
    wood = flat("wood", "#6E6458", rough=0.8)
    iron = flat("iron", "#3A3835", rough=0.5, metal=0.6)
    red_m = flat("red_frame", "#9A9590", rough=0.8)          # grey in the beauty; the post paints it red
    plate_m = flat("plate", "#E8E2D6", rough=0.8, emit="#FFFFFF", strength=0.35)
    ink_m = flat("ink", "#141210", rough=0.9)

    # ---- the game room (pit): walls 0..4 m, flat floor, cornice above 4 m
    tag(box("floor", (0, D / 2, -T / 2), (W + 2 * T, D + 2 * T, T), stone), 0)
    walls = {"West": ("x", -W / 2, (0, D), -1), "East": ("x", W / 2, (0, D), 1),
             "South": ("y", 0.0, (-W / 2, W / 2), -1), "North": ("y", D, (-W / 2, W / 2), 1)}
    for nm, (plane, coord, urange, out) in walls.items():
        holes = [(o - OPEN / 2, o + OPEN / 2, 0.0, OPEN) for o in ((-2.2, 2.2) if nm == "North" else ())]
        wall_with_holes(f"wall_{nm}", plane, coord, urange, (0, GAL_Z), holes, stone, outward=out)
    tagged("wall_", 0)
    # cornice: two stepped courses (above 4 m), overhanging the pit
    for i, (z, o, h) in enumerate(((4.0, 0.18, 0.22), (4.22, 0.36, 0.28))):
        tag(box(f"corn{i}_N", (0, D - o / 2, z + h / 2), (W, o, h), stone_dark), 0)
        tag(box(f"corn{i}_S", (0, o / 2, z + h / 2), (W, o, h), stone_dark), 0)
        tag(box(f"corn{i}_W", (-W / 2 + o / 2, D / 2, z + h / 2), (o, D, h), stone_dark), 0)
        tag(box(f"corn{i}_E", (W / 2 - o / 2, D / 2, z + h / 2), (o, D, h), stone_dark), 0)
    # gallery floor of the hall around the pit (z = 4.5)
    gz = GAL_Z - 0.3
    tag(box("gal_W", (-(HALL_X + W / 2 + T) / 2, (HALL_Y0 + HALL_Y1) / 2, gz), (HALL_X - W / 2 - T, HALL_Y1 - HALL_Y0, 0.6), stone), 0)
    tag(box("gal_E", ((HALL_X + W / 2 + T) / 2, (HALL_Y0 + HALL_Y1) / 2, gz), (HALL_X - W / 2 - T, HALL_Y1 - HALL_Y0, 0.6), stone), 0)
    tag(box("gal_S", (0, (HALL_Y0 - T) / 2, gz), (W + 2 * T, -HALL_Y0 - T, 0.6), stone), 0)
    tag(box("gal_N", (0, (D + T + HALL_Y1) / 2, gz), (W + 2 * T, HALL_Y1 - D - T, 0.6), stone), 0)

    # ---- the hall: side walls with windows, end walls, barrel vault
    top = 30.0
    win_holes = [(WIN[1] - 1.1, WIN[1] + 1.1, WIN[2] - 2.0, WIN[2] + 2.0), (19.0, 21.2, 25.0, 29.0), (31.0, 33.4, 23.0, 28.0), (43.0, 45.2, 25.0, 29.0), (55.0, 57.4, 22.0, 27.0)]
    wall_with_holes("hallW", "x", -HALL_X, (HALL_Y0, HALL_Y1), (GAL_Z, top), win_holes, stone, outward=-1, thickness=1.2)
    wall_with_holes("hallE", "x", HALL_X, (HALL_Y0, HALL_Y1), (GAL_Z, top), [(19.0, 21.0, 20.0, 25.0)], stone, outward=1, thickness=1.2)
    tag(box("hallS", (0, HALL_Y0 - 0.6, (GAL_Z + top) / 2), (2 * HALL_X + 2.4, 1.2, top - GAL_Z), stone), 0)
    # far end: a bright arched opening (the endless beyond)
    arch_block("hallN_arch", 0, 4.0, HALL_X + 1.2, 14.0, top, HALL_Y1, HALL_Y1 + 1.2, stone)
    for s in (-1, 1):
        tag(box(f"hallN_pier{s}", (s * (HALL_X + 4.0 + 1.2) / 2, HALL_Y1 + 0.6, (GAL_Z + 14) / 2), (HALL_X - 4.0 + 1.2, 1.2, 14 - GAL_Z), stone), 0)
    tagged("hallW", 0)
    tagged("hallE", 0)
    # window splays/sills (deep reveals catch the light)
    vault = [(-HALL_X - 1.2, top)]
    for i in range(41):
        a = math.pi - math.pi * i / 40
        vault.append((HALL_X * math.cos(a), top + HALL_X * 0.72 * math.sin(a)))
    vault += [(HALL_X + 1.2, top), (HALL_X + 1.2, top + 13), (-HALL_X - 1.2, top + 13)]
    extrude_xz("vault", vault, HALL_Y0 - 1.2, HALL_Y1 + 1.2, stone_dark)
    # vault ribs (transverse) at each row
    for y in ROWS + (2.0,):
        rib = []
        for i in range(41):
            a = math.pi - math.pi * i / 40
            rib.append(((HALL_X - 0.01) * math.cos(a), top + (HALL_X - 0.01) * 0.72 * math.sin(a)))
        inner = [(x * 0.93, top + (z - top) * 0.88) for x, z in rib[::-1]]
        extrude_xz(f"vrib_{y}", rib + inner, y - 0.8, y + 0.8, stone)

    # ---- transverse arcades receding north (2 arches per row, central pier)
    for k, y in enumerate(ROWS):
        y0, y1 = y - 1.2, y + 1.2
        for cx in (-6.6, 6.6):
            arch_block(f"row{k}_arch{cx}", cx, 5.8, 6.6, 16.0, top, y0, y1, stone)
        tag(box(f"row{k}_pierC", (0, y, (GAL_Z + 16) / 2), (1.6, 2.4, 16 - GAL_Z), stone), 0)
        for s in (-1, 1):
            tag(box(f"row{k}_pierW{s}", (s * (HALL_X - 0.8), y, (GAL_Z + 16) / 2), (1.6, 2.4, 16 - GAL_Z), stone), 0)
            # impost blocks
            tag(box(f"row{k}_imp{s}", (s * 0.0 + s * 1.05, y, 16.15), (0.5, 2.6, 0.3), stone_dark), 0)
        tag(box(f"row{k}_plinth", (0, y, GAL_Z + 0.6), (2.2, 3.0, 1.2), stone_dark), 0)

    # ---- stairs and bridges (all above 4.5 m)
    # 1: long cantilever flight across the face of row 0, rising west, to a landing on the central pier
    stair("st1", (11.5, ROWS[0] - 1.9, GAL_Z), "x", -1, 30, 1.4, stone)
    tag(box("land1", (0.0, ROWS[0] - 1.9, GAL_Z + 7.5 - 0.15), (2.6, 1.4, 0.3), stone), 0)
    balustrade("bal1", (11.5, ROWS[0] - 2.55), (1.3, ROWS[0] - 2.55), GAL_Z + 0.2, iron, step=0.9)
    # 2: continues from the landing upward, rising west, then into the left arch
    stair("st2", (-1.3, ROWS[0] - 1.9, GAL_Z + 7.5), "x", -1, 22, 1.4, stone)
    # 3: bridge at 12.5 m across the left bay (between row 0 and row 1)
    tag(box("bridge1", (-6.6, (ROWS[0] + ROWS[1]) / 2, 12.3), (2.2, ROWS[1] - ROWS[0] - 2.4, 0.6), stone), 0)
    extrude_yz("bridge1_arch", [(ROWS[0] + 1.2, 12.0), (ROWS[1] - 1.2, 12.0), (ROWS[1] - 1.2, 9.5),
                                (ROWS[1] - 3.0, 11.2), ((ROWS[0] + ROWS[1]) / 2, 11.6), (ROWS[0] + 3.0, 11.2), (ROWS[0] + 1.2, 9.5)],
               -7.5, -5.7, stone)
    balustrade("bal_b1", (-7.6, ROWS[0] + 1.2), (-7.6, ROWS[1] - 1.2), 12.6, iron, step=0.8)
    # 4: high bridge at 20 m through the right bay, and a flight down from it along y
    tag(box("bridge2", (6.6, (ROWS[0] + ROWS[1]) / 2, 20.2), (2.0, ROWS[1] - ROWS[0] + 2.4, 0.5), stone), 0)
    stair("st3", (5.8, ROWS[1] + 1.2, GAL_Z + 0.0), "y", 1, 34, 1.6, stone)
    stair("st4", (-4.0, ROWS[2] + 1.2, 8.0), "y", 1, 28, 1.6, stone)
    tag(box("bridge3", (0, ROWS[2] - 0.0, 18.0), (2 * HALL_X, 1.6, 0.5), stone), 0)
    # 5: timber beam, ropes, chains, pulley wheel
    tag(box("beam2", (-9.0, ROWS[1] - 0.6, 21.0), (9.0, 0.5, 0.5), wood, rot=(0, math.radians(20), 0)), 5)
    wheel("wheel", (8.0, ROWS[0] - 1.5, 21.0), 2.6, wood)
    for i, (x, y, zt, L) in enumerate(((-3.5, ROWS[0] - 1.6, 26.0, 13.0), (3.0, ROWS[0] - 1.6, 25.0, 9.0),
                                       (-9.5, ROWS[1] - 1.6, 23.0, 11.0), (10.0, ROWS[1] - 1.6, 26.0, 16.0))):
        chain(f"chain{i}", (x, y, zt), L, iron)
    for i, (x, y, z0, z1) in enumerate(((8.0 - 2.4, ROWS[0] - 1.5, 6.0, 21.0), (8.0 + 2.5, ROWS[0] - 1.5, 10.0, 21.0))):
        tag(cyl(f"rope{i}", (x, y, (z0 + z1) / 2), 0.04, z1 - z0, wood, verts=8), 5)
    # lantern hanging over the pit
    tag(cyl("lantern_rope", (-1.0, 7.0, 16.5), 0.03, 15.0, iron, verts=8), 5)
    tag(box("lantern", (-1.0, 7.0, 8.7), (0.5, 0.5, 0.8), iron), 5)

    # ---- the doors
    door_frame = 0.22
    for off, mat, cls in ((-2.2, red_m, 1), (2.2, stone_dark, 0)):
        nm = "dR" if off < 0 else "dF"
        for s in (-1, 1):
            tag(box(f"{nm}_jamb{s}", (off + s * (OPEN / 2 + door_frame / 2), D + T / 2 - 0.02, (OPEN + door_frame) / 2),
                    (door_frame, T + 0.06, OPEN + door_frame), mat), cls)
        tag(box(f"{nm}_head", (off, D + T / 2 - 0.02, OPEN + door_frame / 2), (OPEN + 2 * door_frame, T + 0.06, door_frame), mat), cls)
        # keystone over each door (flush, <= 3 cm)
        tag(box(f"{nm}_key", (off, D - 0.03, OPEN + door_frame + 0.02), (0.3, 0.06, 0.3), mat, rot=(0, 0, 0)), cls)
    # sealed reconfigurable door: heavy planked door, iron straps and studs (relief <= 3 cm)
    xs = -2.2
    for i in range(6):
        tag(box(f"dR_plank{i}", (xs - OPEN / 2 + OPEN / 12 + i * OPEN / 6, D + 0.04, OPEN / 2), (OPEN / 6 - 0.012, 0.06, OPEN), wood), 5)
    for z in (0.35, 1.1, 1.85):
        tag(box(f"dR_strap{z}", (xs, D + 0.0, z), (OPEN - 0.05, 0.02, 0.12), iron), 5)
        for i in range(7):
            tag(cyl(f"dR_stud{z}_{i}", (xs - 0.95 + i * 0.317, D - 0.012, z), 0.03, 0.025, iron, rot=(math.pi / 2, 0, 0), verts=8), 5)
    tag(box("dR_diag", (xs, D + 0.005, 0.72), (2.2, 0.02, 0.1), iron, rot=(0, math.atan2(0.75, 2.0), 0)), 5)
    tag(box("dR_diag2", (xs, D + 0.005, 1.48), (2.2, 0.02, 0.1), iron, rot=(0, math.atan2(0.75, 2.0), 0)), 5)
    tag(cyl("dR_ring", (xs + 0.6, D - 0.01, 1.05), 0.12, 0.02, iron, rot=(math.pi / 2, 0, 0), verts=16), 5)
    # connected fixed door: the glowing membrane
    tag(box("dF_film", (2.2, D, OPEN / 2), (OPEN, 0.01, OPEN), flat("film", "#FFF6E2", emit="#FFF3DA", strength=9.0)), 3)
    # name plates (stone cartouches with incised ink letters)
    font = bpy.data.fonts.load(FONT_PLATE)
    for off, label in ((-2.2, "H-1"), (2.2, "H-2")):
        z = OPEN + 0.78
        tag(box(f"plate_{label}", (off, D - 0.025, z), (0.78, 0.04, 0.34), plate_m), 3)
        tag(text(f"plate_t_{label}", label, (off, D - 0.05, z - 0.01), 0.24, ink_m, rot=(math.pi / 2, 0, 0), font=font), 2)
    # EXIT: a glowing tablet above the right door with incised letters and an arrow
    tag(box("exit_tab", (2.2, D - 0.025, 3.55), (1.1, 0.04, 0.4), flat("exit_glow", "#FFF8EA", emit="#FFF6E0", strength=2.5)), 3)
    tag(text("exit_t", "EXIT", (2.2, D - 0.05, 3.53), 0.3, ink_m, rot=(math.pi / 2, 0, 0), font=font), 2)
    # light sensor on the floor: bronze ring + red eye
    tag(cyl("sensor", (SENSOR[0], SENSOR[1], 0.01), 0.3, 0.02, iron), 5)
    tag(cyl("sensor_eye", (SENSOR[0], SENSOR[1], 0.022), 0.14, 0.006, flat("eye", "#FF6040", emit="#FFD0B0", strength=4)), 4)
    tag(cyl("sensor_ring", (SENSOR[0], SENSOR[1], 0.021), 0.22, 0.004, red_m), 1)


def lights():
    # sun: from the west window centre down onto the sensor
    d = Vector((SENSOR[0], SENSOR[1], 0.0)) - Vector(WIN)
    elev = math.degrees(math.atan2(-d.z, math.hypot(d.x, d.y)))
    azim = math.degrees(math.atan2(-d.x, d.y))
    s = cc.sun(elev, azim, 80.0, "#FFF4E0")
    s.data.angle = math.radians(0.3)
    # the far end: bright daylight beyond the last arch
    for loc, rot, p, size in ((((0, HALL_Y1 + 4, 14), (math.pi / 2, 0, 0), 20000, (12, 20))),
                              (((-HALL_X - 3, 32.2, 25.5), (0, -math.pi / 2, 0), 4000, (2.4, 5))),
                              (((-HALL_X - 3, 56.2, 24.5), (0, -math.pi / 2, 0), 4000, (2.4, 5))),
                              (((HALL_X + 3, 20.0, 22.5), (0, math.pi / 2, 0), 2500, (2, 5)))):
        l = bpy.data.lights.new("fill", "AREA")
        l.energy, l.shape, l.size, l.size_y = p, "RECTANGLE", size[0], size[1]
        l.color = hexc("#FFF2DC")[:3]
        ob = cc.link(bpy.data.objects.new("fill", l))
        ob.location, ob.rotation_euler = loc, Euler(rot)
    # soft general fill so the masonry keeps mid-tones (Piranesi's plates are never pitch black)
    l = bpy.data.lights.new("amb", "AREA")
    l.energy, l.shape, l.size, l.size_y = 600, "RECTANGLE", 24, 60
    ob = cc.link(bpy.data.objects.new("amb", l))
    ob.location, ob.rotation_euler = (0, 26, 41), Euler((0, 0, 0))
    # small fill inside the pit (from the camera side) so the door wall reads
    l = bpy.data.lights.new("pit", "AREA")
    l.energy, l.shape, l.size, l.size_y = 260, "RECTANGLE", 6, 2
    ob = cc.link(bpy.data.objects.new("pit", l))
    ob.location, ob.rotation_euler = (0, 1.0, 3.6), Euler((math.radians(70), 0, 0))
    # haze in the whole hall (the shaft)
    m = bpy.data.materials.new("haze")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.remove(nt.nodes["Principled BSDF"])
    v = nt.nodes.new("ShaderNodeVolumePrincipled")
    v.inputs["Density"].default_value = 0.005
    v.inputs["Color"].default_value = hexc("#FFFFFF")
    nt.links.new(v.outputs["Volume"], nt.nodes["Material Output"].inputs["Volume"])
    hz = box("haze", (0, (HALL_Y0 + HALL_Y1) / 2, 22), (2 * HALL_X - 0.2, HALL_Y1 - HALL_Y0 - 0.2, 44), m)
    hz.pass_index = 9
    return hz


def data_material(kind):
    m = bpy.data.materials.new("data_" + kind)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.remove(nt.nodes["Principled BSDF"])
    em = nt.nodes.new("ShaderNodeEmission")
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    out = nt.nodes["Material Output"]
    if kind == "pos":
        sub = nt.nodes.new("ShaderNodeVectorMath")
        sub.operation = "MULTIPLY_ADD"
        sub.inputs[1].default_value = (0.5 / POS_R,) * 3
        sub.inputs[2].default_value = tuple(0.5 - c * 0.5 / POS_R for c in POS_C)
        nt.links.new(geo.outputs["Position"], sub.inputs[0])
        nt.links.new(sub.outputs[0], em.inputs["Color"])
    elif kind == "nrm":
        sub = nt.nodes.new("ShaderNodeVectorMath")
        sub.operation = "MULTIPLY_ADD"
        sub.inputs[1].default_value = (0.5, 0.5, 0.5)
        sub.inputs[2].default_value = (0.5, 0.5, 0.5)
        nt.links.new(geo.outputs["Normal"], sub.inputs[0])
        nt.links.new(sub.outputs[0], em.inputs["Color"])
    else:  # id: R = class / 10, G = per-object random
        info = nt.nodes.new("ShaderNodeObjectInfo")
        div = nt.nodes.new("ShaderNodeMath")
        div.operation = "DIVIDE"
        div.inputs[1].default_value = 10.0
        nt.links.new(info.outputs["Object Index"], div.inputs[0])
        comb = nt.nodes.new("ShaderNodeCombineXYZ")
        nt.links.new(div.outputs[0], comb.inputs[0])
        nt.links.new(info.outputs["Random"], comb.inputs[1])
        nt.links.new(comb.outputs[0], em.inputs["Color"])
    nt.links.new(em.outputs[0], out.inputs["Surface"])
    return m


def cameras():
    if SHOT == 1:
        cc.camera((1.4, 0.6, 1.65), (-0.6, 10.0, 5.0), lens=14)
    else:
        cc.camera((0.2, 4.6, 1.65), (0.0, 10.0, 2.05), lens=19)


def main():
    sc = cc.reset()
    sc.world.use_nodes = True
    sc.world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.0, 0.0, 0.0, 1)
    build()
    hz = lights()
    cameras()
    os.makedirs(PASSDIR, exist_ok=True)
    pre = os.path.join(PASSDIR, f"A{SHOT}_")
    sc.view_settings.view_transform = "Standard"
    sc.view_settings.look = "None"
    sc.view_settings.exposure = 0.5
    sc.render.image_settings.color_depth = "16"
    sc.cycles.volume_step_rate = 4.0
    sc.render.filepath = pre + "beauty.png"
    bpy.ops.render.render(write_still=True)
    # the shaft alone: sun-only light, with and without haze (difference = sunlight scattered in the air)
    others = [o for o in bpy.data.objects if o.type == "LIGHT" and o.data.type != "SUN"]
    for o in others:
        o.hide_render = True
    for o in bpy.data.objects:
        for slot in o.material_slots:
            if slot.material and slot.material.name in ("film", "exit_glow", "plate", "eye"):
                o.hide_render = True
    sc.cycles.samples = 24
    hz.active_material.node_tree.nodes["Principled Volume"].inputs["Density"].default_value = 0.03
    sc.render.filepath = pre + "sunhaze.png"
    bpy.ops.render.render(write_still=True)
    hz.hide_render = True
    sc.render.filepath = pre + "nohaze.png"
    bpy.ops.render.render(write_still=True)
    for o in bpy.data.objects:
        o.hide_render = o is hz
    # data passes: 1 sample, no pixel filter, at 2x resolution, haze and lights irrelevant
    hz.hide_render = True
    sc.view_settings.view_transform = "Raw"
    sc.view_settings.exposure = 0.0
    sc.render.dither_intensity = 0.0
    sc.cycles.samples = 1
    sc.cycles.use_denoising = False
    sc.cycles.filter_width = 0.01
    sc.cycles.max_bounces = 0
    sc.render.resolution_percentage = 200
    for kind in ("pos", "nrm", "id"):
        bpy.context.view_layer.material_override = data_material(kind)
        sc.render.filepath = pre + kind + ".png"
        bpy.ops.render.render(write_still=True)
    dump(pre)


def dump(pre):
    """PNG passes -> float .npy (top row first) so the post script (system python) reads them losslessly."""
    import json
    import numpy as np
    for kind in ("beauty", "sunhaze", "nohaze", "pos", "nrm", "id"):
        img = bpy.data.images.load(pre + kind + ".png")
        img.colorspace_settings.name = "Non-Color"
        w, h = img.size
        a = np.empty(w * h * 4, dtype=np.float32)
        img.pixels.foreach_get(a)
        np.save(pre + kind + ".npy", a.reshape(h, w, 4)[::-1, :, :3].astype(np.float32))
    cam = bpy.context.scene.camera
    sund = (Vector((SENSOR[0], SENSOR[1], 0.0)) - Vector(WIN)).normalized()
    json.dump({"loc": list(cam.location), "lens": cam.data.lens, "sensor": cam.data.sensor_width,
               "rot": [list(r) for r in cam.matrix_world.to_3x3()], "sun": list(sund),
               "pos_c": list(POS_C), "pos_r": POS_R}, open(pre + "cam.json", "w"))


main()
