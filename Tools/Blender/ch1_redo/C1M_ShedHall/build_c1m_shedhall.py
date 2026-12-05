"""Level_C1M_02_ShedHall (chapter 1, level 2): the two pieces the walk-only #1 + #18 level adds to the #18 pack.

  SM_C1M_GateWallEast  the yard's walled garden is closed on its south side (Gate_Wall_E, z = 2): same build-up as
                       the #18 gate walls (cast core, two-tone east panels, graphite cap).
  SM_C1M_GateBackDoor  the gate's back face (Socket_Y_06, sealed for good) seen from the yard: a closed two-leaf door
                       set in the low wall, so the yard side reads as "a door in the garden wall", not a grey film.

Everything else comes from Tools/Blender/ch1_redo/EachInsideTheOther (SM_IO_*), placed by Data/Styles/ArtParts.json.
Room-local FBX (Room_Y origin), Unity XYZ read from the level JSON; Blender axes = (east, north, up).
Materials reuse the #18 slot names, so Art/Models/Parts/EachInsideTheOther/Materials.json textures them.

  Blender -b --factory-startup --python-exit-code 1 -P build_c1m_shedhall.py -- <Assets/_Project/Art/Models/Parts/C1M_ShedHall>
"""
import json
import sys
from pathlib import Path

import bpy

REPO = next(p for p in Path(__file__).resolve().parents if (p / "Assets/_Project/Data/Levels").is_dir())
import os
LEVEL = Path(os.environ.get("C1M_LEVEL_JSON", REPO / "Assets/_Project/Data/Levels/Level_C1M_02_ShedHall.json"))
OUT = Path(sys.argv[sys.argv.index("--") + 1]).resolve()
OUT.mkdir(parents=True, exist_ok=True)
RECIPES = json.loads((REPO / "Assets/_Project/Art/Models/Parts/EachInsideTheOther/Materials.json").read_text())["materialRecipes"]

layout = json.loads(LEVEL.read_text())
yard = next(r for r in layout["rooms"] if r["roomId"] == "Room_Y")
fixtures = {f["id"]: f for f in yard["fixtures"]}
gate = next(d for d in yard["standingDoors"] if d["id"] == "GATE")

bpy.ops.wm.read_factory_settings(use_empty=True)


def xyz(r):
    return (r["x"], r["z"], r["y"])


def material(key):
    name = "M_SH_" + key
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    hexcol = RECIPES[name]["baseColorSRGB"].lstrip("#")
    srgb = [int(hexcol[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    lin = [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in srgb]
    bsdf = m.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (*lin, 1)
    bsdf.inputs["Roughness"].default_value = 1 - RECIPES[name]["smoothness"]
    return m


def box_mesh(name, parts, bevel=0.0):
    """Closed boxes with metric face-aligned tiling UVs (1.8 m repeat, as the #18 pack)."""
    verts, faces, keys = [], [], []
    for (x, y, z), size, key in parts:
        u, v, w = (s / 2 for s in size)
        n = len(verts)
        verts.extend(((x-u, y-v, z-w), (x+u, y-v, z-w), (x+u, y+v, z-w), (x-u, y+v, z-w),
                      (x-u, y-v, z+w), (x+u, y-v, z+w), (x+u, y+v, z+w), (x-u, y+v, z+w)))
        faces.extend(tuple(n + i for i in f) for f in
                     ((0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)))
        keys.extend([key] * 6)
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    slots = list(dict.fromkeys(keys))
    for k in slots:
        mesh.materials.append(material(k))
    uv = mesh.uv_layers.new(name="UV0_Tile")
    for poly, key in zip(mesh.polygons, keys):
        poly.material_index = slots.index(key)
        a, b = (0, 1) if abs(poly.normal.z) > .5 else ((1, 2) if abs(poly.normal.x) > .5 else (0, 2))
        for li in poly.loop_indices:
            p = verts[mesh.loops[li].vertex_index]
            uv.data[li].uv = (p[a] / 1.8, p[b] / 1.8)
    if bevel:
        m = obj.modifiers.new("Edge highlights", "BEVEL")
        m.width, m.segments, m.affect, m.harden_normals = bevel, 2, "EDGES", True
        obj.modifiers.new("Face-weighted normals", "WEIGHTED_NORMAL").keep_sharp = True
    obj.data.uv_layers.new(name="UV1_Lightmap")
    return obj


def export(objs, name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    out = OUT / f"{name}.fbx"
    bpy.ops.export_scene.fbx(filepath=str(out), use_selection=True, object_types={"MESH"}, use_triangles=True,
                             apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                             bake_space_transform=True, mesh_smooth_type="FACE", use_mesh_modifiers=True,
                             bake_anim=False, add_leaf_bones=False, path_mode="STRIP")
    print("EXPORTED", out)


# ---- the south wall of the walled garden: same layering as Gate_Wall_N / _S, panels on the inside (north) face ----
f = fixtures["Gate_Wall_E"]
c, s = xyz(f["center"]), xyz(f["size"])      # Blender: x east, y north, z up
core = box_mesh("Gate_Wall_E_Render", [(c, (s[0] - .029, s[1], s[2]), "CourtCast")], .009)
panels = []
n = 3
for i in range(n):
    for j in range(2):
        px = c[0] - s[0] / 2 + (i + .5) * s[0] / n
        for face, key in ((1, "ShedPanel" if (i + j) % 2 else "CourtCast"), (-1, "CourtCast")):
            panels.append(((px, c[1] + face * (s[1] / 2 + .012), (j + .5) * s[2] / 2),
                           (s[0] / n - .025, .024, s[2] / 2 - .029), key))
faces = box_mesh("Gate_Wall_E_Faces", panels, .007)
cap = box_mesh("Gate_Wall_E_TopMetal", [((c[0], c[1], s[2] - .019), (s[0] - .023, .256, .034), "Graphite")], .005)
# a pilaster where it meets the yard wall and where it meets the gate wall: the corner reads as built, not clipped
# (bottom 4 mm off the ground so its underside is not coplanar with the core's)
piers = box_mesh("Gate_Wall_E_Piers", [((c[0] - s[0] / 2 + .14, c[1], s[2] / 2 + .022), (.30, .32, s[2] + .036), "Graphite"),
                                       ((c[0] + s[0] / 2 - .14, c[1], s[2] / 2 + .022), (.30, .32, s[2] + .036), "Graphite")], .010)
export([core, faces, cap, piers], "SM_C1M_GateWallEast")

# ---- the gate's back face (yard side, west): a closed door in the wall ----
g = xyz(gate["center"])                       # threshold centre, opening 2.2 x 2.2, plane x = g.x
OPEN = 2.2
x_leaf = g[0] - .07                           # 2 cm sealed film sits at x - 0.02 .. x; the leaves stand clear of it
parts, panels_ = [], []
for side in (-1, 1):                           # two leaves, a 6 mm meeting gap
    y0 = g[1] + side * (OPEN / 4 + .003)
    parts.append(((x_leaf, y0, OPEN / 2), (.05, OPEN / 2 - .012, OPEN - .01), "Graphite"))
    for j, (zc, h) in enumerate(((.55, .78), (1.55, 1.02))):   # raised panels on the yard face, 4 mm let into the leaf
        panels_.append(((x_leaf - .031, y0, zc), (.020, OPEN / 2 - .22, h), "ShedPanel"))
leaves = box_mesh("Y18_GateBack_Leaves", parts, .006)
panels_mesh = box_mesh("Y18_GateBack_Panels", panels_, .003)
hardware = box_mesh("Y18_GateBack_Hardware", [
    ((x_leaf - .038, g[1] - .09, 1.05), (.03, .035, .32), "Bronze"),     # pull handles either side of the meeting stile
    ((x_leaf - .038, g[1] + .09, 1.05), (.03, .035, .32), "Bronze"),
    ((x_leaf - .037, g[1], 2.05), (.024, .5, .05), "Bronze"),              # head bolt plate
    ((x_leaf - .03, g[1] - OPEN / 2 + .08, .45), (.02, .06, .22), "Graphite"),   # hinges
    ((x_leaf - .03, g[1] - OPEN / 2 + .08, 1.75), (.02, .06, .22), "Graphite"),
    ((x_leaf - .03, g[1] + OPEN / 2 - .08, .45), (.02, .06, .22), "Graphite"),
    ((x_leaf - .03, g[1] + OPEN / 2 - .08, 1.75), (.02, .06, .22), "Graphite"),
    ((x_leaf - .02, g[1], .012), (.10, OPEN - .02, .024), "Graphite"),   # threshold strip
], .003)
export([leaves, panels_mesh, hardware], "SM_C1M_GateBackDoor")
