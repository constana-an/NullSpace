"""Ch4 Room_LT rework, final (review 2026-12-08; user: real seating with collision, a rail on the top row).

Three raked rows against the cube's north wall (the collision is Tools/LevelSolver/c4_school/zone_c.py SEAT_ROWS / RAIL /
LECTERN: keep the two in step), a long blackboard on the east (front) wall, a lectern. Room-local, Blender x / y / z =
Unity x / z / y (origin = upright floor centre). Ch4 prop rule: colour map + constant smoothness per material.

    /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 \
        -P Tools/Blender/school/lt_rework/build_lt_final.py -- Assets/_Project/Art/Models/Parts/C4LTRework
"""
from pathlib import Path
import json
import math
import random
import sys

import bpy
import numpy as np

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = Path(ARGS[0]).resolve()
HERE = Path(__file__).resolve().parent
for o in list(bpy.data.objects):
    bpy.data.objects.remove(o, do_unlink=True)
rng = np.random.default_rng(1208)
random.seed(1208)

# ------------------------------------------------------------------ layout (= zone_c.py)
SEAT_Z = (2.15, 3.85)
ROWS = [("A", -0.48, 0.37, 0.45), ("B", -1.33, -0.48, 0.90), ("C", -2.18, -1.33, 1.35)]
DESK = 0.78
RAIL_X = (-2.21, -2.15)
RAIL_H = 1.0
LECTERN = ((2.75, 3.30), (-1.45, -0.25), 1.05)
BOARD_Z = (-2.2, 2.4)
WALL_E = 3.85

# ------------------------------------------------------------------ textures (tileable, 512 px)
(OUT / "Textures").mkdir(parents=True, exist_ok=True)
N = 512


def save(name, rgb):
    img = bpy.data.images.new(name, N, N, alpha=False)
    a = np.concatenate([np.clip(rgb, 0, 1), np.ones((N, N, 1))], axis=2)
    img.pixels = a[::-1].astype(np.float32).ravel()   # Blender rows go bottom-up
    img.filepath_raw = str(OUT / "Textures" / f"{name}.png")
    img.file_format = "PNG"
    img.save()
    return img


def smooth_noise(scale, octaves=4):
    out = np.zeros((N, N))
    amp, tot = 1.0, 0.0
    for o in range(octaves):
        k = scale * (2 ** o)
        g = rng.random((k, k))
        g = np.kron(g, np.ones((N // k, N // k)))
        # wrap-around box blur keeps it tileable
        for ax in (0, 1):
            g = (g + np.roll(g, N // k // 2, ax) + np.roll(g, -N // k // 2, ax)) / 3
        out += amp * g
        tot += amp
        amp *= 0.5
    return out / tot


def lin(h):
    s = np.array([int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)])
    return np.where(s <= .04045, s / 12.92, ((s + .055) / 1.055) ** 2.4)


def srgb(c):
    return np.where(c <= .0031308, 12.92 * c, 1.055 * np.power(np.clip(c, 0, None), 1 / 2.4) - .055)


# wood: grain along U, a few planks, varnish
y = np.linspace(0, 1, N, endpoint=False)[:, None]
grain = 0.5 + 0.5 * np.sin((y * 38 + 0.6 * smooth_noise(4)) * 2 * math.pi)
wood = np.clip(0.80 + 0.12 * grain + 0.10 * (smooth_noise(8) - .5), 0, 1)
wood = wood * (1 - 0.18 * ((np.arange(N)[:, None] % 128) < 2))       # plank joints
save("T_LTF_Wood", srgb(wood[..., None] * lin("#FFFFFF")))
# terrazzo: speckles on a pale ground
ground = 0.9 + 0.06 * (smooth_noise(8) - .5)
spk = rng.random((N, N))
terr = np.repeat(ground[..., None], 3, 2)
for thr, col in ((0.985, "#5C5A55"), (0.975, "#8E8A80"), (0.992, "#B07B55")):
    m = spk > thr
    terr[m] = np.array([0.55, 0.53, 0.5]) * (lin(col) / lin(col).max())
save("T_LTF_Terrazzo", srgb(terr))
# painted / concrete: soft mottling
paint = 0.9 + 0.08 * (smooth_noise(4) - .5) + 0.03 * (rng.random((N, N)) - .5)
save("T_LTF_Painted", srgb(np.repeat(paint[..., None], 3, 2)))
# blackboard: smeared chalk ghosts
board = 0.85 + 0.12 * smooth_noise(4) + 0.25 * np.clip(smooth_noise(16) - 0.62, 0, 1)
save("T_LTF_Board", srgb(np.repeat(board[..., None], 3, 2)))

TEX = {"Wood": "T_LTF_Wood", "Terrazzo": "T_LTF_Terrazzo", "Painted": "T_LTF_Painted", "Board": "T_LTF_Board"}
# material: (colour sRGB, smoothness, texture)
MATS = {
    "DeskWood": ("#C38C55", .42, "Wood"), "BenchWood": ("#9A6538", .34, "Wood"), "PanelWood": ("#7E5232", .3, "Wood"),
    "Tread": ("#C9C2B4", .3, "Terrazzo"), "Riser": ("#A9A396", .12, "Painted"), "Nosing": ("#5D6266", .5, "Painted"),
    "Frame": ("#4A5A55", .38, "Painted"), "Board": ("#2F4A3B", .18, "Board"), "BoardFrame": ("#7A5A3A", .3, "Wood"),
    "Chalk": ("#E6E2D6", .1, "Painted"), "Handrail": ("#A8723F", .45, "Wood"),
}
mats = {}
for k, (h, sm, t) in MATS.items():
    m = bpy.data.materials.new("M_LTF_" + k)
    m.diffuse_color = (*lin(h), 1)
    mats[k] = m


# ------------------------------------------------------------------ geometry helpers
def box(objs, name, lo, hi, key, bevel=0.006):
    """Unity-space corners (x, y, z) -> Blender (x, z, y)."""
    (x0, y0, z0), (x1, y1, z1) = lo, hi
    bpy.ops.mesh.primitive_cube_add(size=1, location=((x0 + x1) / 2, (z0 + z1) / 2, (y0 + y1) / 2))
    o = bpy.context.active_object
    o.name = name
    o.scale = (x1 - x0, z1 - z0, y1 - y0)
    bpy.ops.object.transform_apply(scale=True)
    o.data.materials.append(mats[key])
    if bevel:
        m = o.modifiers.new("Bevel", "BEVEL")
        m.width, m.segments = min(bevel, 0.4 * min(x1 - x0, y1 - y0, z1 - z0)), 1
        m.harden_normals = True
        o.modifiers.new("WN", "WEIGHTED_NORMAL").keep_sharp = True
    objs.append(o)
    return o


def uv_project(o, scale=1.0):
    """World-metre box projection (U along the longest axis of the face's plane for wood grain)."""
    me = o.data
    uv = me.uv_layers.new(name="UV0")
    for p in me.polygons:
        n = p.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        a, b = ((1, 2), (0, 2), (0, 1))[ax]
        co = [me.vertices[me.loops[li].vertex_index].co for li in p.loop_indices]
        span_a = max(c[a] for c in co) - min(c[a] for c in co)
        span_b = max(c[b] for c in co) - min(c[b] for c in co)
        if span_b > span_a:
            a, b = b, a
        for li in p.loop_indices:
            c = me.vertices[me.loops[li].vertex_index].co
            uv.data[li].uv = (c[a] * scale + o.location[a] * scale, c[b] * scale + o.location[b] * scale)


seat, front = [], []
Z0, Z1 = SEAT_Z
for row, x0, x1, top in ROWS:
    # tread: painted riser block with a terrazzo top and a steel nosing on the front edge
    box(seat, f"LT_Tier_{row}", (x0, 0, Z0), (x1, top - 0.02, Z1), "Riser", 0.004)
    box(seat, f"LT_TreadTop_{row}", (x0, top - 0.02, Z0), (x1, top, Z1), "Tread", 0.003)
    box(seat, f"LT_Nosing_{row}", (x1 - 0.045, top - 0.035, Z0), (x1 + 0.006, top + 0.006, Z1), "Nosing", 0.003)
    # connected desk at the front of the tread (the seated pupil faces east, the blackboard)
    dz0, dz1 = Z0 + 0.10, Z1 - 0.10
    box(seat, f"LT_DeskTop_{row}", (x1 - 0.52, top + 0.74, dz0), (x1 - 0.06, top + 0.775, dz1), "DeskWood", 0.008)
    box(seat, f"LT_DeskFront_{row}", (x1 - 0.10, top + 0.30, dz0), (x1 - 0.075, top + 0.74, dz1), "DeskWood", 0.005)
    box(seat, f"LT_DeskShelf_{row}", (x1 - 0.47, top + 0.60, dz0 + 0.03), (x1 - 0.10, top + 0.615, dz1 - 0.03), "BenchWood", 0.003)
    for i, z in enumerate((dz0 + 0.04, (dz0 + dz1) / 2, dz1 - 0.04)):
        # steel side frame: front post, back post, foot and top rail
        box(seat, f"LT_DeskPostF_{row}{i}", (x1 - 0.14, top, z - 0.018), (x1 - 0.105, top + 0.74, z + 0.018), "Frame", 0.004)
        box(seat, f"LT_DeskPostB_{row}{i}", (x1 - 0.48, top + 0.30, z - 0.015), (x1 - 0.45, top + 0.74, z + 0.015), "Frame", 0.004)
        box(seat, f"LT_DeskArm_{row}{i}", (x1 - 0.48, top + 0.585, z - 0.015), (x1 - 0.105, top + 0.60, z + 0.015), "Frame", 0.003)
        box(seat, f"LT_DeskFoot_{row}{i}", (x1 - 0.20, top, z - 0.03), (x1 - 0.05, top + 0.02, z + 0.03), "Frame", 0.003)
        # bench support at the back of the tread
        box(seat, f"LT_SeatPost_{row}{i}", (x0 + 0.24, top, z - 0.018), (x0 + 0.275, top + 0.42, z + 0.018), "Frame", 0.004)
        box(seat, f"LT_SeatArm_{row}{i}", (x0 + 0.08, top + 0.40, z - 0.015), (x0 + 0.46, top + 0.42, z + 0.015), "Frame", 0.003)
        box(seat, f"LT_BackPost_{row}{i}", (x0 + 0.06, top + 0.40, z - 0.015), (x0 + 0.09, top + 0.86, z + 0.015), "Frame", 0.003)
    for s in range(3):   # slatted seat
        sx = x0 + 0.10 + s * 0.12
        box(seat, f"LT_SeatSlat_{row}{s}", (sx, top + 0.42, Z0 + 0.12), (sx + 0.105, top + 0.45, Z1 - 0.12), "BenchWood", 0.006)
    for s in range(2):   # backrest boards
        by = top + 0.56 + s * 0.16
        box(seat, f"LT_BackBoard_{row}{s}", (x0 + 0.075, by, Z0 + 0.12), (x0 + 0.10, by + 0.12, Z1 - 0.12), "BenchWood", 0.006)
    # stepped end panel on the open side (z = Z0): it closes the tread, the desk and bench frames stay visible above it
    box(seat, f"LT_EndPanel_{row}", (x0, 0, Z0 - 0.045), (x1, top + 0.06, Z0), "PanelWood", 0.006)
    box(seat, f"LT_EndCap_{row}", (x0 - 0.01, top + 0.06, Z0 - 0.055), (x1 + 0.01, top + 0.085, Z0 + 0.01), "Handrail", 0.006)
# rail on the top row's back edge: steel posts, a mid rail, a wooden handrail
rx0, rx1 = RAIL_X
rtop = ROWS[-1][3] + RAIL_H
posts = np.linspace(Z0 + 0.05, Z1 - 0.05, 4)
for i, z in enumerate(posts):
    box(seat, f"LT_RailPost_{i}", (rx0 + 0.01, ROWS[-1][3], z - 0.02), (rx1 - 0.01, rtop - 0.04, z + 0.02), "Frame", 0.004)
box(seat, "LT_RailMid", (rx0 + 0.015, ROWS[-1][3] + 0.48, Z0 + 0.03), (rx1 - 0.015, ROWS[-1][3] + 0.51, Z1 - 0.03), "Frame", 0.003)
box(seat, "LT_RailKick", (rx0 + 0.01, ROWS[-1][3], Z0 + 0.03), (rx1 - 0.01, ROWS[-1][3] + 0.10, Z1 - 0.03), "Frame", 0.003)
box(seat, "LT_Handrail", (rx0 - 0.012, rtop - 0.045, Z0), (rx1 + 0.012, rtop, Z1), "Handrail", 0.012)
# the top row's back face (seen from behind the rail) is a painted riser
box(seat, "LT_BackRiser", (ROWS[-1][1] - 0.01, 0, Z0), (ROWS[-1][1], ROWS[-1][3] - 0.02, Z1), "Riser", 0.0)

# front: blackboard + frame + chalk tray on the east wall, a lectern
bz0, bz1 = BOARD_Z
box(front, "LT_Board", (WALL_E - 0.03, 0.92, bz0), (WALL_E - 0.005, 2.12, bz1), "Board", 0.0)
box(front, "LT_BoardFrameT", (WALL_E - 0.045, 2.12, bz0 - 0.06), (WALL_E - 0.005, 2.18, bz1 + 0.06), "BoardFrame", 0.006)
box(front, "LT_BoardFrameB", (WALL_E - 0.045, 0.86, bz0 - 0.06), (WALL_E - 0.005, 0.92, bz1 + 0.06), "BoardFrame", 0.006)
for side, z in (("S", bz0 - 0.03), ("N", bz1 + 0.03)):
    box(front, f"LT_BoardFrame{side}", (WALL_E - 0.045, 0.92, z - 0.03), (WALL_E - 0.005, 2.12, z + 0.03), "BoardFrame", 0.006)
box(front, "LT_ChalkTray", (WALL_E - 0.12, 0.86, bz0), (WALL_E - 0.045, 0.885, bz1), "BoardFrame", 0.004)
for i in range(5):
    cz = bz0 + 0.4 + i * 0.37 + random.uniform(-0.05, 0.05)
    box(front, f"LT_Chalk_{i}", (WALL_E - 0.1, 0.885, cz), (WALL_E - 0.09, 0.895, cz + 0.07), "Chalk", 0.0)
box(front, "LT_Eraser", (WALL_E - 0.11, 0.885, bz0 + 2.6), (WALL_E - 0.06, 0.92, bz0 + 2.75), "PanelWood", 0.004)
(lx0, lx1), (lz0, lz1), lh = LECTERN
box(front, "LT_LecternBody", (lx0 + 0.03, 0, lz0 + 0.03), (lx1 - 0.03, lh - 0.04, lz1 - 0.03), "PanelWood", 0.008)
box(front, "LT_LecternTop", (lx0, lh - 0.04, lz0), (lx1, lh, lz1), "DeskWood", 0.01)
box(front, "LT_LecternFrontPanel", (lx0 + 0.015, 0.12, lz0 + 0.1), (lx0 + 0.03, lh - 0.12, lz1 - 0.1), "DeskWood", 0.006)
box(front, "LT_LecternPlinth", (lx0 + 0.02, 0, lz0 + 0.02), (lx1 - 0.02, 0.08, lz1 - 0.02), "Frame", 0.004)

# ------------------------------------------------------------------ export
recipes = {}
for k, (h, sm, t) in MATS.items():
    recipes["M_LTF_" + k] = {"baseColorSRGB": h, "smoothness": sm, "metallic": 0, "emissionMultiplier": 0,
                             "baseMap": f"Textures/{TEX[t]}.png"}
mj = OUT / "Materials.json"
data = json.loads(mj.read_text()) if mj.exists() else {"materialRecipes": {}}
data["materialRecipes"] = {k: v for k, v in data.get("materialRecipes", {}).items() if not k.startswith("M_LTP_")}
data["materialRecipes"].update(recipes)
data["source"] = "Tools/Blender/school/lt_rework/build_lt_final.py"
mj.write_text(json.dumps(data, indent=1))

tris = {}
for name, objs in (("SM_LTF_Seating", seat), ("SM_LTF_Front", front)):
    for o in objs:
        uv_project(o, 1.0)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(filepath=str(OUT / f"{name}.fbx"), use_selection=True, object_types={"MESH"},
                             use_triangles=True, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                             bake_space_transform=True, mesh_smooth_type="FACE", use_mesh_modifiers=True,
                             bake_anim=False, add_leaf_bones=False, path_mode="STRIP")
    dg = bpy.context.evaluated_depsgraph_get()
    t = 0
    for o in objs:
        me = o.evaluated_get(dg).to_mesh()
        me.calc_loop_triangles()
        t += len(me.loop_triangles)
        o.evaluated_get(dg).to_mesh_clear()
    tris[name] = t
    print(f"[LTF] {name}: {len(objs)} parts, {t} tris")
bpy.ops.wm.save_as_mainfile(filepath=str(HERE / "LT_Final.blend"))
