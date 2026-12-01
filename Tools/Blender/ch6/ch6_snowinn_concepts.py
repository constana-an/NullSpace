"""Chapter 6 CONCEPT renders (draft): SNOW INN / 雪宿 (Cycles; concept stage only, not the Unity pipeline).

Mood reference: a low-poly snowy hot-spring inn at dusk (rose sky, navy mountains, violet snow, amber shoji glow).
We borrow the *mood* (palette relationships, warm-inside / cold-outside, chunky snow caps) and build our own
buildings and layout on NULL SPACE rules: 2.2 m square doors, Signal Red only on reconfigurable frames.

Shot 1  exterior at dusk: inn courtyard, open-air bath with steam, lanterns, falling snow, a lone red-lacquer
        reconfigurable door frame standing in the snow (connected: glowing membrane).
Shot 2  guest room interior: tatami floor, coffered ceiling, shoji, half-open window onto the snowy garden,
        red reconfigurable door (connected) and navy fixed door (sealed), irori hearth.
Shot 3  rotatable tatami cube mid-puzzle: rotated 90 deg about X, so the tatami floor is now the north wall and the
        floor hatch (red frame) has become a wall door.

Headless:  Blender -b --factory-startup -P Tools/Blender/ch6/ch6_snowinn_concepts.py -- <1|2|3> <out.png> [--preview]
Coordinates: x east, y north, z up, metres.
"""
import math
import os
import random
import sys

import bmesh

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
import concept_common as cc  # noqa: E402
from concept_common import box, flat, hexc  # noqa: E402
import bpy  # noqa: E402
from mathutils import Euler, Matrix, Vector  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
SHOT, OUT = (int(argv[0]), argv[1]) if len(argv) >= 2 and argv[0].isdigit() else (0, "")
cc.PREVIEW = "--preview" in argv
OPEN = 2.2
rng = random.Random(6)

# ---- palette (NULL SPACE five colours + chapter accents; see Documentation/ArtBible/Chapter6_SnowInn_Direction.md)
NAVY = "#1F2A3C"
NAVY_VIOLET = "#2C2546"
PEACH = "#F2B48C"
SALMON = "#E8857A"
IVORY = "#F2EBDD"
RED = "#C8322B"
SNOW = "#CFCFEA"        # Ivory pushed toward lilac: snow reads violet in shade, ivory in lamplight
WOOD = "#3A2A24"        # dark lacquer-less timber (Navy-brown)
WOOD_L = "#6B4B38"
PLASTER = "#E4DDD0"
TATAMI = "#B4AE86"
INDIGO = "#2F3566"      # cushions / noren: the chapter's "second dark"
AMBER = "#FFC27A"       # shoji / lantern emission (Peach -> warm)
WATER = "#24405A"


# ------------------------------------------------------------------------------------------------ materials

def _uv(nt, plane):
    """Object coords -> (u, v, 0) on the requested plane so 2-D textures sit on walls / floors."""
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    com = nt.nodes.new("ShaderNodeCombineXYZ")
    nt.links.new(tc.outputs["Object"], sep.inputs[0])
    a, b = {"xy": ("X", "Y"), "xz": ("X", "Z"), "yz": ("Y", "Z")}[plane]
    nt.links.new(sep.outputs[a], com.inputs["X"])
    nt.links.new(sep.outputs[b], com.inputs["Y"])
    return com.outputs[0]


def grid(name, plane, cell_w, cell_h, fill, line, line_w, emit=0.0, offset=0.0, rough=0.8):
    """Lattice / tatami / coffer material: Brick texture as a grid (fill cells, `line` mortar)."""
    m, nt, b = cc.principled(name)
    br = nt.nodes.new("ShaderNodeTexBrick")
    br.offset = offset
    br.offset_frequency = 2
    br.squash_frequency = 1
    br.inputs["Color1"].default_value = hexc(fill)
    br.inputs["Color2"].default_value = hexc(fill)
    br.inputs["Mortar"].default_value = hexc(line)
    br.inputs["Scale"].default_value = 1.0
    br.inputs["Mortar Size"].default_value = line_w
    br.inputs["Mortar Smooth"].default_value = 0.0
    br.inputs["Brick Width"].default_value = cell_w
    br.inputs["Row Height"].default_value = cell_h
    nt.links.new(_uv(nt, plane), br.inputs["Vector"])
    nt.links.new(br.outputs["Color"], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = rough
    if emit:
        nt.links.new(br.outputs["Color"], b.inputs["Emission Color"])
        b.inputs["Emission Strength"].default_value = emit
    return m


def volume(name, density, color="#FFFFFF"):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.remove(nt.nodes["Principled BSDF"])
    v = nt.nodes.new("ShaderNodeVolumePrincipled")
    v.inputs["Density"].default_value = density
    v.inputs["Color"].default_value = hexc(color)
    v.inputs["Absorption Color"].default_value = (1, 1, 1, 1)    # scatter only: steam reads white, not smoke
    v.inputs["Emission Color"].default_value = hexc("#FFD9C8")
    v.inputs["Emission Strength"].default_value = 0.08 if density > 0.1 else 0.0
    nt.links.new(v.outputs["Volume"], nt.nodes["Material Output"].inputs["Volume"])
    return m


def dusk_world(strength=1.0, night=False):
    """Rose horizon -> mauve -> deep violet zenith (the reference's signature sky), navy below the horizon."""
    w = bpy.context.scene.world
    w.use_nodes = True
    nt = w.node_tree
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    mr = nt.nodes.new("ShaderNodeMapRange")
    mr.inputs["From Min"].default_value = -1
    mr.inputs["From Max"].default_value = 1
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    el = ramp.color_ramp.elements
    stops = [(0.0, NAVY), (0.495, NAVY_VIOLET), (0.502, SALMON if not night else "#8C5A7A"),
             (0.56, "#C9627A" if not night else "#5A3F6E"), (0.68, "#6E4478" if not night else "#33285A"),
             (1.0, "#231D44" if not night else "#141228")]
    el[0].position, el[0].color = stops[0][0], hexc(stops[0][1])
    el[1].position, el[1].color = stops[-1][0], hexc(stops[-1][1])
    for p, c in stops[1:-1]:
        e = el.new(p)
        e.color = hexc(c)
    nt.links.new(tc.outputs["Generated"], sep.inputs[0])
    nt.links.new(sep.outputs["Z"], mr.inputs["Value"])
    nt.links.new(mr.outputs["Result"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], nt.nodes["Background"].inputs["Color"])
    nt.nodes["Background"].inputs["Strength"].default_value = strength


# ------------------------------------------------------------------------------------------------ geometry

def mesh_obj(name, verts, faces, material, smooth=False):
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    me.update()
    for p in me.polygons:
        p.use_smooth = smooth
    ob = cc.link(bpy.data.objects.new(name, me))
    ob.data.materials.append(material)
    return ob


def cone(name, base, radius, height, material, segs=7, top_r=0.0, rot=0.0):
    """Flat-shaded low-poly cone / frustum standing on `base`."""
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=segs, radius1=radius, radius2=top_r, depth=height)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = cc.link(bpy.data.objects.new(name, me))
    ob.data.materials.append(material)
    ob.location = Vector(base) + Vector((0, 0, height / 2))
    ob.rotation_euler = Euler((0, 0, rot))
    return ob


def blob(name, center, scale, material, subdiv=1):
    """Chunky snow mound / rock: flat-shaded icosphere squashed."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=1.0)
    for v in bm.verts:
        v.co *= 1.0 + rng.uniform(-0.12, 0.12)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = cc.link(bpy.data.objects.new(name, me))
    ob.data.materials.append(material)
    ob.location = Vector(center)
    ob.scale = Vector(scale)
    ob.rotation_euler = Euler((0, 0, rng.uniform(0, 6.28)))
    return ob


def hip_roof(name, center, w, d, h, mat_snow, mat_eave, overhang=1.2):
    """Hip roof whose top surface is snow; a dark eave band underneath (the reference's thick snow lids)."""
    cx, cy, cz = center
    W2, D2 = w / 2 + overhang, d / 2 + overhang
    r = max(W2 - D2, 0.0)
    v = [(cx - W2, cy - D2, cz), (cx + W2, cy - D2, cz), (cx + W2, cy + D2, cz), (cx - W2, cy + D2, cz),
         (cx - r, cy, cz + h), (cx + r, cy, cz + h)]
    f = [(0, 1, 5, 4), (2, 3, 4, 5), (1, 2, 5), (3, 0, 4), (3, 2, 1, 0)]
    mesh_obj(name, v, f, mat_snow)
    box(name + "_eave", (cx, cy, cz - 0.18), (2 * W2 - 0.1, 2 * D2 - 0.1, 0.36), mat_eave)
    rr = 0.32                                            # rounded snow lip drooping over every eave (key silhouette)
    for k, (c, L, rot) in enumerate((((cx, cy - D2, cz + 0.05), 2 * W2, (0, math.pi / 2, 0)),
                                      ((cx, cy + D2, cz + 0.05), 2 * W2, (0, math.pi / 2, 0)),
                                      ((cx - W2, cy, cz + 0.05), 2 * D2, (math.pi / 2, 0, 0)),
                                      ((cx + W2, cy, cz + 0.05), 2 * D2, (math.pi / 2, 0, 0)))):
        cc.cyl(f"{name}_lip{k}", c, rr, L, mat_snow, rot=rot, verts=8)


def pine(name, base, h, mat_needle, mat_snow):
    x, y, z = base
    box(name + "_trunk", (x, y, z + h * 0.08), (h * 0.06, h * 0.06, h * 0.16), M["wood"])
    for i, (r, t) in enumerate(((0.36, 0.12), (0.28, 0.38), (0.19, 0.62))):
        zb = z + h * t
        cone(f"{name}_{i}", (x, y, zb), h * r, h * 0.36, mat_needle, segs=6, rot=i * 0.5)
        cone(f"{name}_{i}s", (x, y, zb + h * 0.17), h * r * 0.55, h * 0.2, mat_snow, segs=6, rot=i * 0.5)


def lantern(name, base, h=1.6, light=True, strength=60):
    x, y, z = base
    box(name + "_post", (x, y, z + h / 2), (0.12, 0.12, h), M["wood"])
    box(name + "_lamp", (x, y, z + h + 0.18), (0.32, 0.32, 0.36), M["lamp"])
    box(name + "_cap", (x, y, z + h + 0.42), (0.46, 0.46, 0.1), M["snow"])
    if light:
        l = bpy.data.lights.new(name + "_L", "POINT")
        l.energy = strength
        l.color = hexc(AMBER)[:3]
        l.shadow_soft_size = 0.15
        ob = cc.link(bpy.data.objects.new(name + "_L", l))
        ob.location = (x, y, z + h + 0.18)


def point_light(name, loc, energy, color=AMBER, size=0.2):
    l = bpy.data.lights.new(name, "POINT")
    l.energy = energy
    l.color = hexc(color)[:3]
    l.shadow_soft_size = size
    ob = cc.link(bpy.data.objects.new(name, l))
    ob.location = loc
    return ob


def door(name, center, facing, membrane, frame_mat, depth=0.18, band=0.22):
    """2.2 m square opening drawn on a wall: frame ring + membrane. facing: 'x' (wall normal x) or 'y' or 'z'."""
    cx, cy, cz = center
    s = OPEN
    if facing == "y":
        box(name + "_m", (cx, cy, cz), (s, 0.04, s), membrane)
        for dx, dz, sx, sz in ((0, s / 2 + band / 2, s + 2 * band, band), (0, -s / 2 - band / 2, s + 2 * band, band),
                               (s / 2 + band / 2, 0, band, s), (-s / 2 - band / 2, 0, band, s)):
            box(f"{name}_f{dx}{dz}", (cx + dx, cy, cz + dz), (sx, depth, sz), frame_mat)
    elif facing == "x":
        box(name + "_m", (cx, cy, cz), (0.04, s, s), membrane)
        for dy, dz, sy, sz in ((0, s / 2 + band / 2, s + 2 * band, band), (0, -s / 2 - band / 2, s + 2 * band, band),
                               (s / 2 + band / 2, 0, band, s), (-s / 2 - band / 2, 0, band, s)):
            box(f"{name}_f{dy}{dz}", (cx, cy + dy, cz + dz), (depth, sy, sz), frame_mat)
    else:
        box(name + "_m", (cx, cy, cz), (s, s, 0.04), membrane)
        for dx, dy, sx, sy in ((0, s / 2 + band / 2, s + 2 * band, band), (0, -s / 2 - band / 2, s + 2 * band, band),
                               (s / 2 + band / 2, 0, band, s), (-s / 2 - band / 2, 0, band, s)):
            box(f"{name}_f{dx}{dy}", (cx + dx, cy + dy, cz), (sx, sy, depth), frame_mat)


def snowfall(n, region_min, region_max, r=0.035):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=1, radius=r)
    me = bpy.data.meshes.new("flake")
    bm.to_mesh(me)
    bm.free()
    me.materials.append(M["flake"])
    for i in range(n):
        ob = cc.link(bpy.data.objects.new(f"flake{i}", me))
        ob.location = Vector([rng.uniform(a, b) for a, b in zip(region_min, region_max)])
        ob.visible_shadow = False


M = {}


def materials():
    M["snow"] = flat("snow", SNOW, rough=0.9)
    M["wood"] = flat("wood", WOOD, rough=0.75)
    M["wood_l"] = flat("wood_l", WOOD_L, rough=0.7)
    M["navy"] = flat("navy", NAVY, rough=0.6)
    M["red"] = flat("red_lacquer", RED, rough=0.25, coat=0.6)
    M["red_flat"] = flat("red_flat", RED, rough=0.6)
    M["mountain"] = flat("mountain", "#3A4378", rough=0.95)
    M["needle"] = flat("needle", "#1C2738", rough=0.9)
    M["plaster"] = flat("plaster", PLASTER, rough=0.9)
    M["stone"] = flat("stone", "#5A5870", rough=0.9)
    M["indigo"] = flat("indigo", INDIGO, rough=0.85)
    M["lamp"] = flat("lamp", AMBER, emit=AMBER, strength=2.5)
    M["flake"] = flat("flake", IVORY, emit=IVORY, strength=1.2)
    M["water"] = flat("water", WATER, rough=0.05, emit="#3F6E88", strength=0.25)
    M["membrane_on"] = flat("membrane_on", "#FFE2C4", emit="#FFD7B0", strength=5.0)
    M["membrane_off"] = flat("membrane_off", "#8E93A6", rough=0.7)
    M["ember"] = flat("ember", "#FF7A3A", emit="#FF6A2A", strength=12.0)
    M["ash"] = flat("ash", "#6E6A70", rough=1.0)


# ------------------------------------------------------------------------------------------------ shot 1

def inn_block(name, center, w, d, floors, mat_shoji, face="-y", storey=3.4):
    cx, cy, cz = center
    h = floors * storey
    box(name, (cx, cy, cz + h / 2), (w, d, h), M["wood"])
    sign = -1 if face == "-y" else 1
    for f in range(floors):
        zc = cz + f * storey + storey * 0.52
        bays = int(w // 3.2)
        for b in range(bays):
            x = cx - w / 2 + (b + 0.5) * w / bays
            if (b * 7 + f * 3) % 11 == 4:      # a few dark rooms: rhythm, not a uniform LED wall
                continue
            box(f"{name}_s{f}_{b}", (x, cy + sign * (d / 2 + 0.03), zc), (w / bays - 0.7, 0.05, storey * 0.62), mat_shoji)
        box(f"{name}_rail{f}", (cx, cy + sign * (d / 2 + 0.25), cz + f * storey + 0.35), (w, 0.5, 0.12), M["wood_l"])
        for b in range(bays + 1):
            x = cx - w / 2 + b * w / bays
            box(f"{name}_post{f}_{b}", (x, cy + sign * (d / 2 + 0.12), cz + f * storey + storey / 2), (0.28, 0.24, storey), M["wood"])
        if f == 1:                                           # upper balcony rail
            box(f"{name}_bal", (cx, cy + sign * (d / 2 + 0.55), cz + storey + 1.0), (w, 0.08, 0.08), M["wood_l"])
    if floors == 2:                                          # entrance: indigo noren + warm spill
        box(f"{name}_entry", (cx, cy + sign * (d / 2 + 0.02), cz + 1.3), (3.0, 0.06, 2.6), M["lamp"])
        for k in range(3):
            box(f"{name}_noren{k}", (cx - 1.0 + k, cy + sign * (d / 2 + 0.15), cz + 2.15), (0.94, 0.03, 0.9), M["indigo"])
        point_light(f"{name}_entryL", (cx, cy + sign * (d / 2 + 1.2), cz + 1.6), 160, AMBER, 0.8)
    hip_roof(name + "_roof", (cx, cy, cz + h), w, d, storey * 0.9, M["snow"], M["wood"])


def shot_exterior():
    dusk_world(1.1)
    cc.sun(9, 172, 1.6, "#C9B8F2")         # low moon-ish backlight from the north: long violet shadows toward us
    shoji = grid("shoji", "xz", 0.42, 0.36, AMBER, "#5A3A28", 0.035, emit=1.6)

    box("ground", (0, 30, -0.5), (400, 300, 1.0), M["snow"])
    # main inn + wings
    inn_block("inn", (0, 26, 0), 46, 12, 2, shoji)
    inn_block("wingW", (-34, 16, 0), 18, 10, 1, shoji)
    inn_block("wingE", (30, 22, 0), 14, 9, 1, shoji)
    # tea house (right foreground), shoji facing west
    box("tea", (20, 4, 1.6), (9, 7, 3.2), M["wood"])
    box("tea_shoji", (15.47, 4, 1.6), (0.05, 6.2, 2.2), grid("shoji_x", "yz", 0.42, 0.36, AMBER, "#5A3A28", 0.035, emit=1.8))
    hip_roof("tea_roof", (20, 4, 3.2), 9, 7, 2.4, M["snow"], M["wood"], overhang=0.9)

    # open-air bath: ring of snowy rocks around steaming water, stone path across
    for i in range(46):
        a = i / 46 * math.tau
        x, y = 9.5 * math.cos(a), 8 + 5.2 * math.sin(a)
        s = rng.uniform(0.7, 1.2)
        blob(f"rock{i}", (x, y, 0.15), (s, s * 0.8, s * 0.45), M["stone"])
        blob(f"rocks{i}", (x, y, 0.45), (s * 0.85, s * 0.7, s * 0.28), M["snow"])
    water = bpy.data.meshes.new("pool")
    bm = bmesh.new()
    bmesh.ops.create_circle(bm, cap_ends=True, segments=48, radius=1.0)
    bm.to_mesh(water)
    bm.free()
    pool = cc.link(bpy.data.objects.new("pool", water))
    pool.data.materials.append(M["water"])
    pool.location, pool.scale = (0, 8, 0.05), (9.2, 5.0, 1)
    box("path", (0, 6, 0.12), (1.4, 22, 0.24), M["navy"])
    steam = volume("steam", 0.25, "#F4ECF4")
    for i in range(14):
        a = rng.uniform(0, math.tau)
        rr = rng.uniform(0, 0.75)
        r = rng.uniform(1.0, 2.0)
        blob(f"steam{i}", (7.5 * rr * math.cos(a), 8 + 4 * rr * math.sin(a), rng.uniform(0.6, 2.8)),
             (r * 1.4, r, r * 0.7), steam, subdiv=2)
    for i, (x, y) in enumerate(((-12.5, 11), (12.5, 12), (-11, 3.5), (11.5, 3))):
        pine(f"courtPine{i}", (x, y, 0), rng.uniform(3.2, 4.5), M["needle"], M["snow"])

    # snowy garden: mounds, bare trees, pines, mountains
    for i in range(30):
        x, y = rng.uniform(-40, 40), rng.uniform(-14, 18)
        if abs(x) < 11 and 1 < y < 15:
            continue
        r = rng.uniform(0.6, 1.6)
        blob(f"mound{i}", (x, y, 0), (r, r, r * 0.5), M["snow"])
    for i in range(26):
        x = rng.uniform(-70, 70)
        y = rng.uniform(40, 70)
        pine(f"pine{i}", (x, y, 0), rng.uniform(7, 14), M["needle"], M["snow"])
    for i in range(6):
        pine(f"pineF{i}", (rng.choice((-1, 1)) * rng.uniform(30, 44), rng.uniform(-4, 30), 0), rng.uniform(5, 9),
             M["needle"], M["snow"])
    for i in range(14):
        x = -260 + i * 40 + rng.uniform(-10, 10)
        h = rng.uniform(22, 48)
        r = h * rng.uniform(1.3, 1.9)
        y = rng.uniform(250, 300)
        cone(f"mtn{i}", (x, y, -2), r, h, M["mountain"], segs=6, rot=rng.uniform(0, 1))
        cone(f"mtn{i}s", (x, y, -2 + h * 0.62), r * 0.38, h * 0.38, M["snow"], segs=6, rot=rng.uniform(0, 1))

    # promenade: lanterns + benches in the foreground
    box("walk", (0, -11, 0.05), (120, 3.0, 0.1), M["stone"])
    for i, x in enumerate(range(-24, 25, 12)):
        lantern(f"lan{i}", (x, -12.8, 0))
        box(f"bench{i}", (x + 5, -12.6, 0.42), (2.4, 0.6, 0.12), M["wood_l"])
    for i, (x, y) in enumerate(((-12, 18.5), (12, 18.5), (-7, 2), (7, 2))):
        lantern(f"glan{i}", (x, y, 0), h=1.1, strength=40)

    # NULL SPACE: the anomaly. A lone red-lacquer reconfigurable frame in the snow, connected (glowing)
    door("rdoor", (-7.5, -5.5, OPEN / 2 + 0.02), "y", M["membrane_on"], M["red"])
    point_light("rdoorL", (-7.5, -6.6, 1.2), 90, "#FFD7B0", 1.0)
    blob("rdoor_drift", (-7.5, -5.3, 0), (2.2, 0.9, 0.35), M["snow"])
    door("ndoor", (15.43, 9.5, OPEN / 2 + 0.02), "x", M["membrane_off"], M["navy"])

    snowfall(1400, (-30, -16, 0.2), (30, 30, 16))
    cc.camera((3, -27, 8.5), (0, 16, 4.2), lens=26)


# ------------------------------------------------------------------------------------------------ shot 2

def tatami_floor(name, center, w, d, z):
    """Individual 0.9 x 1.8 mats in 1.8 m blocks whose orientation alternates (reads as tatami, not brickwork);
    dark heri (cloth border) only along each mat's long sides; a wood sill frames whatever does not fit."""
    mat = M.setdefault("tatami", flat("tatami", TATAMI, rough=0.85))
    heri = M.setdefault("heri", flat("heri", "#232A22", rough=0.8))
    cx, cy = center
    box(name + "_base", (cx, cy, z - 0.06), (w, d, 0.1), M["wood_l"])
    nx, ny = int(w // 1.8), int(d // 1.8)
    x0, y0 = cx - nx * 0.9, cy - ny * 0.9
    for i in range(nx):
        for j in range(ny):
            bx, by = x0 + i * 1.8, y0 + j * 1.8
            along_x = (i + j) % 2 == 0
            for k in range(2):
                if along_x:
                    c, sz = (bx + 0.9, by + 0.45 + k * 0.9), (1.78, 0.88)
                else:
                    c, sz = (bx + 0.45 + k * 0.9, by + 0.9), (0.88, 1.78)
                n = f"{name}_{i}_{j}_{k}"
                box(n, (c[0], c[1], z - 0.02), (sz[0], sz[1], 0.04), mat)
                for sgn in (-1, 1):
                    if along_x:
                        box(n + f"h{sgn}", (c[0], c[1] + sgn * 0.42, z - 0.015), (1.78, 0.05, 0.045), heri)
                    else:
                        box(n + f"h{sgn}", (c[0] + sgn * 0.42, c[1], z - 0.015), (0.05, 1.78, 0.045), heri)


def coffer_ceiling(name, center, w, d, z):
    m = grid("coffer", "xy", 0.9, 0.9, "#D8B48C", WOOD, 0.09, emit=0.15, rough=0.6)
    box(name, (center[0], center[1], z + 0.05), (w, d, 0.1), m)
    for i in range(int(w // 1.8) + 1):           # heavier main beams every 1.8 m
        box(f"{name}_b{i}", (center[0] - w / 2 + i * w / int(w // 1.8), center[1], z - 0.06), (0.16, d, 0.12), M["wood"])


def room_walls(prefix, w, d, h, wall_mat, cy=0.0):
    """Plaster walls with a dark nageshi beam at 2.4 m and posts every ~1.8 m (inside faces)."""
    for name, cen, size in ((f"{prefix}N", (0, cy + d / 2 + 0.12, h / 2), (w + 0.5, 0.24, h)),
                            (f"{prefix}S", (0, cy - d / 2 - 0.12, h / 2), (w + 0.5, 0.24, h)),
                            (f"{prefix}E", (w / 2 + 0.12, cy, h / 2), (0.24, d, h)),
                            (f"{prefix}W", (-w / 2 - 0.12, cy, h / 2), (0.24, d, h))):
        box(name, cen, size, wall_mat)
    for side in (-1, 1):
        box(f"{prefix}nageshiNS{side}", (0, cy + side * (d / 2 - 0.04), 2.45), (w, 0.1, 0.16), M["wood"])
        box(f"{prefix}nageshiEW{side}", (side * (w / 2 - 0.04), cy, 2.45), (0.1, d, 0.16), M["wood"])
        box(f"{prefix}skirtNS{side}", (0, cy + side * (d / 2 - 0.03), 0.06), (w, 0.08, 0.12), M["wood"])
        box(f"{prefix}skirtEW{side}", (side * (w / 2 - 0.03), cy, 0.06), (0.08, d, 0.12), M["wood"])
    n = int(w // 1.8)
    for i in range(n + 1):
        x = -w / 2 + i * w / n
        for side in (-1, 1):
            box(f"{prefix}postNS{i}{side}", (x, cy + side * (d / 2 - 0.05), h / 2), (0.14, 0.12, h), M["wood"])
    n = int(d // 1.8)
    for i in range(n + 1):
        y = cy - d / 2 + i * d / n
        for side in (-1, 1):
            box(f"{prefix}postEW{i}{side}", (side * (w / 2 - 0.05), y, h / 2), (0.12, 0.14, h), M["wood"])


def irori(prefix, center, z=0.0):
    x, y = center
    box(prefix + "frame", (x, y, z + 0.06), (1.5, 1.5, 0.12), M["wood"])
    box(prefix + "ash", (x, y, z + 0.08), (1.2, 1.2, 0.1), M["ash"])
    for i in range(5):
        box(f"{prefix}coal{i}", (x + rng.uniform(-0.2, 0.2), y + rng.uniform(-0.2, 0.2), z + 0.16),
            (0.12, 0.08, 0.06), M["ember"], rot=(0, 0, rng.uniform(0, 3)))
    box(prefix + "hook", (x, y, z + 1.9), (0.04, 0.04, 2.6), M["wood"])
    cc.cyl(prefix + "kettle", (x, y, z + 0.62), 0.2, 0.28, M["navy"], verts=12)
    point_light(prefix + "emberL", (x, y, z + 0.35), 45, "#FF8A4A", 0.3)
    for i, (dx, dy) in enumerate(((1.25, 0), (-1.25, 0), (0, 1.25), (0, -1.25))):
        box(f"{prefix}zabuton{i}", (x + dx, y + dy, z + 0.06), (0.7, 0.7, 0.1), M["indigo"], bevel=0.03)


def shot_guest_room():
    dusk_world(0.9, night=True)
    w, d, h = 10.0, 8.0, 4.0
    tatami_floor("floor", (0, 0), w, d, 0)
    coffer_ceiling("ceil", (0, 0), w, d, h)
    # north wall: a 6 m opening on the garden, shoji half slid open; other walls plaster
    wall = M["plaster"]
    cc.wall_with_holes("N", "y", d / 2, (-w / 2, w / 2), (0, h), [(-3.0, 3.0, 0.5, 2.4)], wall, outward=1)
    box("N_sill", (0, d / 2 + 0.1, 0.45), (6.2, 0.4, 0.1), M["wood"])
    paper = grid("shoji_in", "xz", 0.36, 0.42, "#F4E6CF", "#4A3426", 0.05, emit=0.2, rough=0.95)
    box("shojiL", (-2.2, d / 2 - 0.05, 1.45), (1.6, 0.05, 1.9), paper)
    box("shojiL2", (-0.7, d / 2 - 0.12, 1.45), (1.5, 0.05, 1.9), paper)
    for name, cen, size in (("S", (0, -d / 2 - 0.12, h / 2), (w + 0.5, 0.24, h)),
                            ("E", (w / 2 + 0.12, 0, h / 2), (0.24, d, h)),
                            ("W", (-w / 2 - 0.12, 0, h / 2), (0.24, d, h))):
        box(name, cen, size, wall)
    # timber skeleton
    for side in (-1, 1):
        box(f"nageshiEW{side}", (side * (w / 2 - 0.04), 0, 2.45), (0.1, d, 0.16), M["wood"])
        box(f"skirtEW{side}", (side * (w / 2 - 0.03), 0, 0.06), (0.08, d, 0.12), M["wood"])
    box("nageshiN", (0, d / 2 - 0.04, 2.45), (w, 0.1, 0.16), M["wood"])
    for i in range(6):
        x = -w / 2 + i * 2
        box(f"postN{i}", (x, d / 2 - 0.05, h / 2), (0.14, 0.12, h), M["wood"])
    for i in range(5):
        y = -d / 2 + i * 2
        for side in (-1, 1):
            box(f"postEW{i}{side}", (side * (w / 2 - 0.05), y, h / 2), (0.12, 0.14, h), M["wood"])
    # tokonoma alcove on the west wall: low dais + hanging scroll in Navy, single ikebana branch
    box("toko", (-w / 2 + 0.45, -2.2, 0.1), (0.9, 2.0, 0.2), M["wood_l"])
    box("scroll", (-w / 2 + 0.03, -2.2, 1.7), (0.02, 0.6, 1.5), M["navy"])
    # NULL SPACE doors: red reconfigurable (connected, glowing) on the east wall; navy fixed (sealed) on the west wall
    door("rdoor", (w / 2 - 0.02, 1.4, OPEN / 2), "x", M["membrane_on"], M["red"])
    point_light("rdoorL", (w / 2 - 1.0, 1.4, 1.2), 70, "#FFD7B0", 0.8)
    door("ndoor", (-w / 2 + 0.02, 1.6, OPEN / 2), "x", M["membrane_off"], M["navy"])
    irori("ir", (0.6, -0.4))
    # hanging square andon lamp
    box("andon", (0.6, -0.4, 3.0), (0.7, 0.7, 0.55), grid("andon", "xz", 0.18, 0.18, AMBER, WOOD, 0.04, emit=2.2))
    point_light("andonL", (0.6, -0.4, 2.85), 110, AMBER, 0.4)
    moon = bpy.data.lights.new("moonWin", "AREA")
    moon.energy, moon.size = 700, 3.0
    moon.color = hexc("#9FA2E6")[:3]
    mo = cc.link(bpy.data.objects.new("moonWin", moon))
    mo.location = (1.2, d / 2 + 1.8, 1.9)
    mo.rotation_euler = (Vector((-0.5, -0.5, 0)) - Vector(mo.location)).to_track_quat("-Z", "Y").to_euler()
    # outside: snowy garden under the night sky, one lantern, pines, falling snow, the moon behind
    box("garden", (0, 30, -0.3), (120, 50, 0.6), M["snow"])
    box("veranda", (0, d / 2 + 0.9, 0.2), (w + 0.5, 1.6, 0.1), M["wood_l"])
    for i in range(10):
        r = rng.uniform(0.6, 1.4)
        blob(f"gm{i}", (rng.uniform(-12, 12), rng.uniform(8, 22), 0), (r, r, r * 0.5), M["snow"])
    for i in range(9):
        pine(f"gp{i}", (rng.uniform(-18, 18), rng.uniform(14, 30), 0), rng.uniform(5, 9), M["needle"], M["snow"])
    lantern("glan", (2.4, 9.5, 0), h=1.1, strength=50)
    cc.sun(14, 190, 1.1, "#B7B4EE")
    snowfall(700, (-10, d / 2 + 0.5, 0.2), (10, 20, 8), r=0.03)
    cc.camera((-3.6, -3.6, 1.55), (2.2, 3.6, 1.35), lens=17)


# ------------------------------------------------------------------------------------------------ shot 3

def shot_rotated_cube(angle=90.0):
    """Rotatable 8 m tatami cube, turned `angle` deg about X (+90: old floor -> north wall, old south wall -> floor)."""
    dusk_world(0.25, night=True)
    s = 8.0
    first = len(bpy.data.objects)
    tatami_floor("floor", (0, 0), s, s, 0)
    coffer_ceiling("ceil", (0, 0), s, s, s)
    room_walls("w", s, s, s, M["plaster"])
    # lower shoji band on east/west walls (sealed, dimly lit from inside)
    paper = grid("shoji_c", "yz", 0.36, 0.42, "#F4E6CF", "#4A3426", 0.05, emit=0.25, rough=0.95)
    for side in (-1, 1):
        box(f"shojiBand{side}", (side * (s / 2 - 0.08), -1.0, 1.2), (0.04, 3.6, 2.2), paper)
    irori("ir", (1.6, 1.2))
    box("andon", (1.6, 1.2, 6.6), (0.7, 0.7, 0.55), grid("andon", "xz", 0.18, 0.18, AMBER, WOOD, 0.04, emit=2.2))
    box("andonCord", (1.6, 1.2, 7.4), (0.03, 0.03, 1.2), M["wood"])
    point_light("andonL", (1.6, 1.2, 6.45), 420, AMBER, 0.4)
    # floor hatch (red, connected) near the south wall -> becomes a wall door after the turn
    door("hatch", (-1.4, -2.7, 0.03), "z", M["membrane_on"], M["red"])
    door("hatchTop", (-1.2, 1.8, s - 0.03), "z", M["membrane_off"], M["red"])   # sealed ceiling hatch
    point_light("hatchL", (-1.4, -2.7, 0.9), 60, "#FFD7B0", 0.8)
    # axis disc + safety band on the X walls (existing rotation language)
    for side in (-1, 1):
        for nm, r, t, mt in (("ring", 0.62, 0.03, M["navy"]), ("disc", 0.42, 0.05, M["red_flat"])):
            ob = cc.cyl(f"axis{nm}{side}", (side * (s / 2 - 0.1 - t / 2), 0, s / 2), r, t, mt, rot=(0, math.pi / 2, 0), verts=32)
            for poly in ob.data.polygons:
                poly.use_smooth = False
    room = list(bpy.data.objects)[first:]
    bpy.context.view_layer.update()      # matrix_world is stale for objects created this frame
    pivot = Vector((0, 0, s / 2))
    R = Matrix.Translation(pivot) @ Matrix.Rotation(math.radians(angle), 4, "X") @ Matrix.Translation(-pivot)
    for ob in room:
        if ob.parent is None:
            ob.matrix_world = R @ ob.matrix_world
    # new floor is the old south wall: player-height camera standing on it, looking north at the tatami wall
    fill = bpy.data.lights.new("fill", "AREA")
    fill.energy, fill.size = 260, 4.0
    fill.color = hexc("#9C9AD8")[:3]
    fo = cc.link(bpy.data.objects.new("fill", fill))
    fo.location = (0.5, -2.5, 6.5)
    fo.rotation_euler = (Vector((0, 3.5, 2)) - Vector(fo.location)).to_track_quat("-Z", "Y").to_euler()
    cc.camera((-0.6, -3.5, 1.7), (0.3, 4.0, 3.0), lens=17)


# ------------------------------------------------------------------------------------------------ zones (long board)

def ring_z(name, center, mat, band=0.22, depth=0.2):
    """Red / navy frame around a 2.2 m square hatch hole (no membrane)."""
    cx, cy, cz = center
    s = OPEN
    for dx, dy, sx, sy in ((0, s / 2 + band / 2, s + 2 * band, band), (0, -s / 2 - band / 2, s + 2 * band, band),
                           (s / 2 + band / 2, 0, band, s), (-s / 2 - band / 2, 0, band, s)):
        box(f"{name}_{dx}{dy}", (cx + dx, cy + dy, cz), (sx, sy, depth), mat)


def backdrop(y0=200):
    for i in range(14):
        x = -260 + i * 40 + rng.uniform(-10, 10)
        h = rng.uniform(22, 48)
        r = h * rng.uniform(1.3, 1.9)
        y = y0 + rng.uniform(0, 50)
        cone(f"bmtn{i}", (x, y, -2), r, h, M["mountain"], segs=6, rot=rng.uniform(0, 1))
        cone(f"bmtn{i}s", (x, y, -2 + h * 0.62), r * 0.38, h * 0.38, M["snow"], segs=6, rot=rng.uniform(0, 1))


def shot_street():
    """Hot-spring street at dusk leading to the inn gate; the red door waits inside the gate."""
    dusk_world(1.0)
    cc.sun(10, 176, 1.2, "#C9B8F2")
    box("ground", (0, 40, -0.5), (300, 300, 1.0), M["snow"])
    box("path", (0, 30, 0.02), (4.2, 70, 0.04), M["stone"])
    shoji = grid("shoji_st", "yz", 0.36, 0.42, AMBER, "#5A3A28", 0.04, emit=1.7)
    for side in (-1, 1):
        y = 2.0
        k = 0
        while y < 50:
            w = rng.uniform(5.5, 7.5)
            floors = 2 if rng.random() < 0.6 else 1
            hgt = 3.2 * floors
            cx, cy = side * 6.4, y + w / 2
            face = cx - side * 3.5
            n = f"shop{side}_{k}"
            box(n, (cx, cy, hgt / 2), (7.0, w - 0.4, hgt), M["wood"])
            if rng.random() < 0.85:
                box(n + "_sh", (face - side * 0.03, cy, 1.2), (0.05, w - 1.6, 2.1), shoji)
            box(n + "_noren", (face - side * 0.1, cy, 2.35), (0.03, w - 2.2, 0.55), M["indigo"])
            if floors == 2:
                box(n + "_sh2", (face - side * 0.03, cy, 4.6), (0.05, w - 2.4, 1.3), shoji)
                box(n + "_eave1", (face - side * 0.5, cy, 3.25), (1.0, w - 0.2, 0.12), M["snow"])
            hip_roof(n + "_roof", (cx, cy, hgt), 7.0, w - 0.4, 2.0, M["snow"], M["wood"], overhang=0.7)
            box(n + "_lamp", (face - side * 0.6, cy - w / 2 + 0.8, 2.6), (0.34, 0.34, 0.5), M["lamp"])
            point_light(n + "_L", (face - side * 0.9, cy - w / 2 + 0.8, 2.5), 35, AMBER, 0.2)
            for j in range(3):
                r = rng.uniform(0.5, 1.0)
                blob(f"{n}_bank{j}", (side * 2.6, cy + rng.uniform(-2, 2), 0), (r, r * 1.6, r * 0.45), M["snow"])
            y += w
            k += 1
    for i, y in enumerate(range(6, 52, 14)):
        for side in (-1, 1):
            box(f"pole{i}{side}", (side * 2.5, y, 4.0), (0.2, 0.2, 8.0), M["wood"])
            box(f"arm{i}{side}", (side * 2.5, y, 7.4), (1.2, 0.1, 0.1), M["wood"])
        box(f"wireA{i}", (2.5, y + 7, 7.4), (0.02, 14, 0.02), M["wood"])
        box(f"wireB{i}", (-2.5, y + 7, 7.4), (0.02, 14, 0.02), M["wood"])
    # inn gate with roof; the red door stands inside it
    for x in (-2.8, 2.8):
        box(f"gate{x}", (x, 56, 2.0), (0.4, 0.4, 4.0), M["wood"])
    box("gateBeam", (0, 56, 3.9), (6.6, 0.5, 0.35), M["wood"])
    hip_roof("gateRoof", (0, 56, 4.1), 6.6, 1.6, 1.0, M["snow"], M["wood"], overhang=0.6)
    door("rdoor", (0, 56.2, OPEN / 2 + 0.03), "y", M["membrane_on"], M["red"])
    point_light("rdoorL", (0, 54.8, 1.2), 90, "#FFD7B0", 1.0)
    inn_block("inn", (0, 76, 0), 40, 12, 2, grid("shoji", "xz", 0.42, 0.36, AMBER, "#5A3A28", 0.035, emit=1.6))
    for i in range(20):
        pine(f"spine{i}", (rng.uniform(-60, 60), rng.uniform(90, 120), 0), rng.uniform(7, 13), M["needle"], M["snow"])
    backdrop(230)
    steam = volume("steam", 0.2, "#F4ECF4")
    for i, y in enumerate((14, 31)):
        blob(f"drain{i}", (rng.choice((-1.4, 1.4)), y, 0.9), (0.9, 1.1, 1.0), steam, subdiv=2)
    snowfall(1300, (-6, 0, 0.3), (6, 45, 10))
    cc.camera((0.7, -3.0, 1.6), (0, 45, 3.0), lens=24)


def plank_floor(name, center, w, d, z):
    m = grid("planks", "xy", 3.6, 0.24, "#7A573F", "#3A2A24", 0.012, offset=0.5, rough=0.5)
    box(name, (center[0], center[1], z - 0.05), (w, d, 0.1), m)


def shot_lobby():
    """Two-storey lobby: gallery on three sides, stair, big irori, reception; red door up on the gallery."""
    dusk_world(0.6, night=True)
    W, D, H, G = 16.0, 12.0, 8.0, 4.0
    plank_floor("floor", (0, 0), W, D, 0)
    coffer_ceiling("ceil", (0, 0), W, D, H)
    for name, cen, size in (("N", (0, D / 2 + 0.12, H / 2), (W + 0.5, 0.24, H)),
                            ("S", (0, -D / 2 - 0.12, H / 2), (W + 0.5, 0.24, H)),
                            ("E", (W / 2 + 0.12, 0, H / 2), (0.24, D, H)),
                            ("Wl", (-W / 2 - 0.12, 0, H / 2), (0.24, D, H))):
        box(name, cen, size, M["plaster"])
    for z in (2.45, G + 2.45, H - 0.3):
        box(f"nagN{z}", (0, D / 2 - 0.04, z), (W, 0.1, 0.16), M["wood"])
        box(f"nagE{z}", (W / 2 - 0.04, 0, z), (0.1, D, 0.16), M["wood"])
        box(f"nagW{z}", (-W / 2 + 0.04, 0, z), (0.1, D, 0.16), M["wood"])
    for i in range(9):
        x = -W / 2 + i * 2
        box(f"postN{i}", (x, D / 2 - 0.06, H / 2), (0.18, 0.14, H), M["wood"])
    for i in range(7):
        y = -D / 2 + i * 2
        for sd in (-1, 1):
            box(f"postEW{i}{sd}", (sd * (W / 2 - 0.06), y, H / 2), (0.14, 0.18, H), M["wood"])
    # moonlit shoji wall on the west, ground floor
    moon = grid("shoji_moon", "yz", 0.36, 0.42, "#CBCDF2", "#2A2838", 0.05, emit=0.9)
    box("westShoji", (-W / 2 + 0.03, -1.0, 1.3), (0.04, 8.0, 2.3), moon)
    # gallery: north + east + west, depth 2.4, with rail and balusters
    gd = 2.4
    for name, cen, size in (("galN", (0, D / 2 - gd / 2, G), (W, gd, 0.3)),
                            ("galE", (W / 2 - gd / 2, -0.6, G), (gd, D - gd - 1.2 + 0.0, 0.3)),
                            ("galW", (-W / 2 + gd / 2, -0.6, G), (gd, D - gd - 1.2, 0.3))):
        box(name, cen, size, M["wood"])
    box("railN", (0, D / 2 - gd, G + 1.0), (W - 2 * gd, 0.1, 0.1), M["wood_l"])
    for sd in (-1, 1):
        box(f"railEW{sd}", (sd * (W / 2 - gd), -0.6, G + 1.0), (0.1, D - gd - 1.2, 0.1), M["wood_l"])
    for i in range(int((W - 2 * gd) / 0.6) + 1):
        box(f"balN{i}", (-W / 2 + gd + i * 0.6, D / 2 - gd, G + 0.55), (0.06, 0.06, 0.9), M["wood_l"])
    for i in range(int((D - gd - 1.2) / 0.6) + 1):
        for sd in (-1, 1):
            box(f"balEW{i}{sd}", (sd * (W / 2 - gd), -D / 2 + 1.2 + i * 0.6, G + 0.55), (0.06, 0.06, 0.9), M["wood_l"])
    for i in range(6):                              # gallery support posts
        x = -W / 2 + gd + i * (W - 2 * gd) / 5
        box(f"gpost{i}", (x, D / 2 - gd, G / 2), (0.22, 0.22, G), M["wood"])
    # stair up the east side (south -> north)
    for i in range(16):
        box(f"step{i}", (W / 2 - gd - 0.9, -D / 2 + 0.8 + i * 0.3, (i + 1) * 0.25 / 2), (1.4, 0.3, (i + 1) * 0.25), M["wood_l"])
    # big sunken irori with tatami surround
    tatami_floor("tat", (0, 0.4), 5.4, 5.4, 0.02)
    irori("ir", (0, 0.4))
    # reception counter + navy fixed door on ground floor north; red door on the gallery (needs a way up)
    box("counter", (3.2, D / 2 - gd - 1.2, 0.55), (3.6, 0.7, 1.1), M["wood"])
    box("counterTop", (3.2, D / 2 - gd - 1.2, 1.12), (3.8, 0.8, 0.06), M["wood_l"])
    door("ndoor", (-3.2, D / 2 - 0.02, OPEN / 2), "y", M["membrane_off"], M["navy"])
    door("rdoor", (1.0, D / 2 - 0.02, G + 0.15 + OPEN / 2), "y", M["membrane_on"], M["red"])
    point_light("rdoorL", (1.0, D / 2 - 1.2, G + 1.3), 60, "#FFD7B0", 0.8)
    for i, (x, y) in enumerate(((-4, -1.5), (4, -1.5), (0, 3.4))):
        box(f"andon{i}", (x, y, 5.6), (0.8, 0.8, 0.7), grid(f"andon{i}", "xz", 0.18, 0.18, AMBER, WOOD, 0.04, emit=2.2))
        box(f"andonC{i}", (x, y, 6.9), (0.03, 0.03, 2.0), M["wood"])
        point_light(f"andonL{i}", (x, y, 5.4), 140, AMBER, 0.4)
    mo = bpy.data.lights.new("moonWest", "AREA")
    mo.energy, mo.size = 500, 6.0
    mo.color = hexc("#9FA2E6")[:3]
    o = cc.link(bpy.data.objects.new("moonWest", mo))
    o.location = (-W / 2 + 0.3, -1, 1.4)
    o.rotation_euler = (Vector((2, -1, 0.5)) - Vector(o.location)).to_track_quat("-Z", "Y").to_euler()
    cc.camera((1.6, -5.7, 1.6), (-1.6, 4.0, 3.2), lens=15)


def shot_corridor():
    """Engawa corridor along the snow garden: shoji rooms on the left, open posts and snow on the right."""
    dusk_world(0.9, night=True)
    cc.sun(14, 96, 1.3, "#B7B4EE")
    L = 40.0
    box("ground", (20, 20, -0.3), (120, 120, 0.6), M["snow"])
    m = grid("engawa", "xy", 0.18, 3.6, "#7A573F", "#3A2A24", 0.012, offset=0.5, rough=0.45)
    box("deck", (0, L / 2, 0.4), (2.6, L, 0.1), m)
    box("deckBase", (0, L / 2, 0.17), (2.4, L, 0.35), M["wood"])
    shoji = grid("shoji_cor", "yz", 0.36, 0.42, AMBER, "#5A3A28", 0.05, emit=1.3)
    box("shojiWall", (-1.3, L / 2, 1.55), (0.05, L, 2.2), shoji)
    box("wallUp", (-1.42, L / 2, 3.1), (0.2, L, 1.0), M["plaster"])
    box("nageshi", (-1.25, L / 2, 2.7), (0.1, L, 0.16), M["wood"])
    roof_y = L / 2
    box("roof", (0.5, roof_y, 3.6), (4.2, L + 1, 0.2), M["wood"])
    box("roofSnow", (0.5, roof_y, 3.82), (4.2, L + 1, 0.3), M["snow"])
    cc.cyl("roofLip", (2.6, roof_y, 3.72), 0.3, L + 1, M["snow"], rot=(math.pi / 2, 0, 0), verts=8)
    box("beam", (1.3, roof_y, 3.35), (0.18, L, 0.25), M["wood"])
    for i in range(int(L / 1.8) + 1):
        y = i * 1.8
        box(f"postL{i}", (-1.3, y, 1.9), (0.14, 0.14, 3.0), M["wood"])
        box(f"postR{i}", (1.3, y, 1.9), (0.16, 0.16, 2.9), M["wood"])
        if i % 3 == 1:
            box(f"hlamp{i}", (0.0, y, 2.95), (0.3, 0.3, 0.42), M["lamp"])
            point_light(f"hlampL{i}", (0.0, y, 2.8), 30, AMBER, 0.2)
    # snow garden: mounds, pines, stone lanterns, a frozen pond edge
    for i in range(40):
        r = rng.uniform(0.5, 1.6)
        blob(f"gmound{i}", (rng.uniform(2.5, 18), rng.uniform(-2, L), 0), (r, r, r * 0.5), M["snow"])
    for i in range(14):
        pine(f"cpine{i}", (rng.uniform(5, 22), rng.uniform(0, L + 10), 0), rng.uniform(3, 7), M["needle"], M["snow"])
    for i, y in enumerate((6, 17, 29)):
        lantern(f"tl{i}", (3.4, y, 0), h=1.0, strength=30)
    for i in range(30):
        r = rng.uniform(0.25, 0.5)
        blob(f"stepstone{i}", (1.9 + rng.uniform(0, 0.3), i * 1.35, 0.05), (r, r * 0.8, 0.12), M["stone"])
    # far end: a wall with the red door, glowing
    box("endWall", (0, L + 0.15, 1.9), (2.8, 0.3, 3.4), M["plaster"])
    door("rdoor", (0, L - 0.02, 0.45 + OPEN / 2), "y", M["membrane_on"], M["red"])
    point_light("rdoorL", (0, L - 1.2, 1.6), 60, "#FFD7B0", 0.8)
    snowfall(900, (2, -2, 0.2), (16, L, 8))
    backdrop(150)
    cc.camera((-0.3, -1.6, 2.05), (0.5, L, 1.5), lens=22)


def shot_shaft():
    """The bath's floor hatch connected to its own ceiling hatch: a stacked, endless steam shaft. Looking up."""
    dusk_world(0.15, night=True)
    s, levels = 6.0, 7
    paper = grid("shoji_sh", "xz", 0.36, 0.42, "#F4E6CF", "#4A3426", 0.05, emit=0.45, rough=0.95)
    paper_x = grid("shoji_shx", "yz", 0.36, 0.42, "#F4E6CF", "#4A3426", 0.05, emit=0.45, rough=0.95)
    tatami_floor("floor", (0, 0), s, s, 0)
    ring_z("hatch0", (0, 0, 0.03), M["red"])
    box("hatch0m", (0, 0, 0.03), (OPEN, OPEN, 0.04), M["membrane_on"])
    for k in range(levels):
        z0 = k * s
        for name, cen, size in ((f"N{k}", (0, s / 2 + 0.12, z0 + s / 2), (s + 0.5, 0.24, s)),
                                (f"S{k}", (0, -s / 2 - 0.12, z0 + s / 2), (s + 0.5, 0.24, s)),
                                (f"E{k}", (s / 2 + 0.12, 0, z0 + s / 2), (0.24, s, s)),
                                (f"W{k}", (-s / 2 - 0.12, 0, z0 + s / 2), (0.24, s, s))):
            box(name, cen, size, M["plaster"])
        box(f"shN{k}", (0, s / 2 - 0.03, z0 + 1.3), (s - 0.4, 0.04, 2.2), paper)
        box(f"shW{k}", (-s / 2 + 0.03, 0, z0 + 1.3), (0.04, s - 0.4, 2.2), paper_x)
        for sd in (-1, 1):
            box(f"nagNS{k}{sd}", (0, sd * (s / 2 - 0.04), z0 + 2.45), (s, 0.1, 0.16), M["wood"])
            box(f"nagEW{k}{sd}", (sd * (s / 2 - 0.04), 0, z0 + 2.45), (0.1, s, 0.16), M["wood"])
            for sd2 in (-1, 1):
                box(f"corner{k}{sd}{sd2}", (sd * (s / 2 - 0.08), sd2 * (s / 2 - 0.08), z0 + s / 2), (0.16, 0.16, s), M["wood"])
        # ceiling slab with the hatch hole (it is also the next level's floor)
        cc.wall_with_holes(f"slab{k}", "z", z0 + s - 0.3, (-s / 2, s / 2), (-s / 2, s / 2),
                           [(-OPEN / 2, OPEN / 2, -OPEN / 2, OPEN / 2)], M["wood"], outward=1, thickness=0.3)
        ring_z(f"hatch{k + 1}", (0, 0, z0 + s - 0.15), M["red"], depth=0.3)
        point_light(f"lvlL{k}", (2.2, -2.2, z0 + 2.2), 70, AMBER, 0.3)
        point_light(f"holeL{k}", (0.0, 0.6, z0 + s - 1.4), 22, AMBER, 0.2)
    steam = volume("steam_sh", 0.05, "#F4ECF4")
    cc.cyl("steamCol", (0, 0, levels * s / 2), 1.0, levels * s, steam, verts=16)
    snowfall(700, (-2.6, -2.6, 0.3), (2.6, 2.6, levels * s))
    cc.camera((0.35, -0.45, 1.2), (0.05, 0.1, 40), lens=18)


def main():
    sc = cc.reset()
    sc.view_settings.look = "AgX - Medium High Contrast"
    sc.cycles.samples = 24 if cc.PREVIEW else 128
    sc.cycles.volume_step_rate = 4.0
    sc.cycles.max_bounces = 6
    materials()
    {1: shot_exterior, 2: shot_guest_room, 3: shot_rotated_cube,
     4: shot_exterior, 5: shot_exterior, 6: shot_exterior, 7: shot_guest_room,
     8: lambda: shot_rotated_cube(45.0), 9: lambda: shot_rotated_cube(0.0),
     10: shot_street, 11: shot_lobby, 12: shot_corridor, 13: shot_shaft}[SHOT]()
    # extra angles for the 3 x 3 board (same scenes, new cameras)
    cams = {4: ((-6.6, -13.5, 1.6), (-7.6, 12, 2.6), 24),      # the lone red door at eye level, inn behind
            5: ((4.2, -0.6, 1.5), (-3.5, 10.5, 1.2), 20),        # open-air bath through the steam
            6: ((-34, -52, 46), (0, 10, 0), 32),               # aerial: the whole compound as a map
            7: ((2.8, -2.2, 1.3), (-1.6, 4.6, 1.5), 18),       # guest room: looking out at the snowy garden
            8: ((0.6, -1.4, 2.6), (-0.8, 1.6, 0.4), 15),       # cube mid-turn (45 deg)
            9: ((1.8, -2.6, 1.6), (-0.8, 1.4, 7.6), 15)}       # unrotated cube: looking up at the coffers + hatch
    if SHOT in cams:
        loc, at, lens = cams[SHOT]
        cc.camera(loc, at, lens=lens)
    exp = os.environ.get("EXPOSURE")
    if exp:
        sc.view_settings.exposure = float(exp)
    sc.render.filepath = OUT
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__" and SHOT:
    main()
