"""Chapter 5, E-zone courtyard: step-1 blockout proxy (Blender_Asset_Pipeline.md §4 step 1).

Brief: Documentation/ArtBible/briefs/C5_E_Courtyard.md. One FBX, every piece a plain box (no UV, no bake): the
composition only. Coordinates are written in Unity world space (metres, y up) and shifted into Room_E1's frame (its
origin = floor-top centre = world (28, 0, 0)), so ArtParts places the model at position (0, 0, 0), euler 0.

  Blender -b --factory-startup --python-exit-code 1 -P Tools/Blender/ch5/court/build_court_proxy.py

Output: Assets/_Project/Art/Models/Parts/C5Court/SM_C5Court_Proxy_Blockout.fbx
"""
import math
from pathlib import Path

import bmesh
import bpy

ROOT = Path(__file__).resolve().parents[4]
OUT = ROOT / "Assets/_Project/Art/Models/Parts/C5Court"
NAME = "SM_C5Court_Proxy_Blockout"
E1_ORIGIN = (28.0, 0.0, 0.0)          # Room_E1 position (Level_C5_Monument.json)

# --- the plan (Unity world, metres) ------------------------------------------------------------------------------
GROUND_TOP = -0.25                    # flush with the underside of E1's floor slab; pavilion plinths (-0.7..0.45) stand in it
X0, X1, Z0, Z1 = 16.3, 93.5, -36.0, 36.0   # outer edge of the enclosure (west wall sits in the 2 m gap H1 | E1)
WALL_T = 1.5
WALL_TOP = 12.0                       # hides N1-N3 (west), S4 / S1 court (south), N5 (north) from E1's windows
CORNICE_H, CORNICE_OUT = 0.6, 0.45
PLINTH_H, PLINTH_OUT = 0.85, 0.15

COLOURS = {                           # chapter-5 stone family (Chapter5_Boullee_Direction.md), blockout greys
    "M_C5Court_Ground": (0.50, 0.47, 0.42),
    "M_C5Court_Wall": (0.80, 0.76, 0.69),
    "M_C5Court_Plinth": (0.33, 0.30, 0.27),
    "M_C5Court_Coping": (0.70, 0.66, 0.59),
    "M_C5Court_Path": (0.86, 0.82, 0.75),
    "M_C5Court_Pavilion": (0.78, 0.74, 0.67),
}


def u2b(x, y, z):
    """Unity world -> Blender, in Room_E1's frame. With the export below (forward -Z, up Y, baked space transform) and
    the project's importer (axis conversion baked), Blender (x, y, z) lands at Unity (x, z, y): verified in-engine
    2026-12-05 (the first try assumed (-x, z, -y) and the court came out mirrored west of E1)."""
    x, y, z = x - E1_ORIGIN[0], y - E1_ORIGIN[1], z - E1_ORIGIN[2]
    return (x, z, y)


MATS = {}


def mat(name):
    if name not in MATS:
        m = bpy.data.materials.new(name)
        r, g, b = COLOURS[name]
        m.diffuse_color = (r, g, b, 1.0)
        m.use_nodes = True
        bsdf = m.node_tree.nodes.get("Principled BSDF")
        bsdf.inputs["Base Color"].default_value = (r, g, b, 1.0)
        bsdf.inputs["Roughness"].default_value = 0.85
        MATS[name] = m
    return MATS[name]


def box(name, lo, hi, material):
    """Axis-aligned box from Unity-world min / max corners."""
    corners = [u2b(x, y, z) for x in (lo[0], hi[0]) for y in (lo[1], hi[1]) for z in (lo[2], hi[2])]
    xs, ys, zs = zip(*corners)
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co.x = min(xs) if v.co.x < 0 else max(xs)
        v.co.y = min(ys) if v.co.y < 0 else max(ys)
        v.co.z = min(zs) if v.co.z < 0 else max(zs)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(mat(material))
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    return ob


def wall_run(name, axis, fixed_lo, fixed_hi, a0, a1, inner_sign):
    """One enclosure wall: body, inner plinth band, inner cornice. axis 'x' = runs along x (north / south walls)."""
    def rect(lo_a, hi_a, lo_f, hi_f, y0, y1, part, m):
        if axis == "x":
            return box(f"{name}_{part}", (lo_a, y0, lo_f), (hi_a, y1, hi_f), m)
        return box(f"{name}_{part}", (lo_f, y0, lo_a), (hi_f, y1, hi_a), m)

    rect(a0, a1, fixed_lo, fixed_hi, GROUND_TOP, WALL_TOP - CORNICE_H, "Body", "M_C5Court_Wall")
    inner = fixed_lo if inner_sign > 0 else fixed_hi       # face that looks into the court
    if inner_sign > 0:
        rect(a0, a1, inner - PLINTH_OUT, inner, GROUND_TOP, GROUND_TOP + PLINTH_H, "Plinth", "M_C5Court_Plinth")
        rect(a0, a1, inner - CORNICE_OUT, fixed_hi, WALL_TOP - CORNICE_H, WALL_TOP, "Cornice", "M_C5Court_Coping")
    else:
        rect(a0, a1, inner, inner + PLINTH_OUT, GROUND_TOP, GROUND_TOP + PLINTH_H, "Plinth", "M_C5Court_Plinth")
        rect(a0, a1, fixed_lo, inner + CORNICE_OUT, WALL_TOP - CORNICE_H, WALL_TOP, "Cornice", "M_C5Court_Coping")


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    # ground
    box("Proxy_Ground", (X0, GROUND_TOP - 0.5, Z0), (X1, GROUND_TOP, Z1), "M_C5Court_Ground")
    # enclosure (inner faces: north z = Z1 - T, south z = Z0 + T, west x = X0 + T, east x = X1 - T)
    wall_run("Proxy_WallNorth", "x", Z1 - WALL_T, Z1, X0, X1, +1)
    wall_run("Proxy_WallSouth", "x", Z0, Z0 + WALL_T, X0, X1, -1)
    wall_run("Proxy_WallWest", "z", X0, X0 + WALL_T, Z0 + WALL_T, Z1 - WALL_T, -1)
    wall_run("Proxy_WallEast", "z", X1 - WALL_T, X1, Z0 + WALL_T, Z1 - WALL_T, +1)

    # walks between the ground-level doors (pale stone, 5 cm proud), doors from the level JSON
    p = GROUND_TOP + 0.05
    box("Proxy_Path_E1E2", (38.4, GROUND_TOP, -1.6), (51.6, p, 1.6), "M_C5Court_Path")           # E1_E -> E2_W
    box("Proxy_Path_E2E4", (54.4, GROUND_TOP, -19.6), (57.6, p, -4.4), "M_C5Court_Path")          # E2_S -> E4_N
    box("Proxy_Path_E4E5", (60.4, GROUND_TOP, -27.1), (74.6, p, -22.4), "M_C5Court_Path")         # E4_E -> E5_W
    box("Proxy_Step_E5", (73.6, GROUND_TOP, -25.4), (74.7, 0.30, -22.6), "M_C5Court_Path")       # E5_W sill 0.3

    # raised causeway E2_N -> E3_S (both sills at 1.9 m): deck + piers every 3.7 m
    box("Proxy_Causeway_Deck", (54.6, 1.4, 4.6), (57.4, 1.9, 19.4), "M_C5Court_Path")
    for i in range(5):
        z = 5.2 + i * 3.4
        box(f"Proxy_Causeway_Pier{i}", (55.0, GROUND_TOP, z), (57.0, 1.4, z + 0.8), "M_C5Court_Plinth")

    # E5 has no compiled outside yet: a proxy shell round it (interior x 75..85, z -29..-19, 6 m), door hole on West
    lo_x, hi_x, lo_z, hi_z, top = 74.2, 85.8, -29.8, -18.2, 6.9
    t = 0.5
    box("Proxy_E5_East", (hi_x - t, GROUND_TOP, lo_z), (hi_x, top, hi_z), "M_C5Court_Pavilion")
    box("Proxy_E5_North", (lo_x, GROUND_TOP, hi_z - t), (hi_x, top, hi_z), "M_C5Court_Pavilion")
    box("Proxy_E5_South", (lo_x, GROUND_TOP, lo_z), (hi_x, top, lo_z + t), "M_C5Court_Pavilion")
    box("Proxy_E5_WestA", (lo_x, GROUND_TOP, lo_z + t), (lo_x + t, top, -25.2), "M_C5Court_Pavilion")
    box("Proxy_E5_WestB", (lo_x, GROUND_TOP, -22.8), (lo_x + t, top, hi_z - t), "M_C5Court_Pavilion")
    box("Proxy_E5_WestLintel", (lo_x, 2.6, -25.2), (lo_x + t, top, -22.8), "M_C5Court_Pavilion")
    box("Proxy_E5_Roof", (lo_x - 0.3, top, lo_z - 0.3), (hi_x + 0.3, top + 0.5, hi_z + 0.3), "M_C5Court_Coping")

    OUT.mkdir(parents=True, exist_ok=True)
    obs = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in obs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
    path = OUT / f"{NAME}.fbx"
    assert bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, object_types={"MESH"}, axis_forward="-Z",
                                    axis_up="Y", apply_unit_scale=True, bake_space_transform=True,
                                    apply_scale_options="FBX_SCALE_UNITS", use_triangles=True, bake_anim=False) == {"FINISHED"}
    tris = sum(len(o.data.polygons) * 2 for o in obs)
    print(f"[c5court] wrote {path} objects={len(obs)} tris~{tris}")


build()
