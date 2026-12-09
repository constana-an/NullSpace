"""Ch4 Room_LT rework, step 1 (blockout, Blender_Asset_Pipeline §4): proxy boxes for real raked seating on the cube's
north wall (west half, under the rear door), a blackboard and a lectern at the front (east wall).

The tiers follow the painted section (TEX_Dress_LtTiers_N: 1024 px = 7.7 m, u 0 = room-local x -3.85): back platform
at the rear-door sill (4.1 m), five treads 0.78 m deep, 0.58 m risers, the lowest at 1.16 m, front face at x 0.77.
Band 1.2 m deep off the north wall (z 2.65..3.85). Room-local, Blender x / y / z = Unity x / z / y.

    /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 \
        -P Tools/Blender/school/lt_rework/build_lt_blockout.py -- Assets/_Project/Art/Models/Parts/C4LTRework
"""
from pathlib import Path
import json
import sys

import bpy

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = Path(ARGS[0]).resolve()
for o in list(bpy.data.objects):
    bpy.data.objects.remove(o, do_unlink=True)

COL = {"Tier": "#B4AEA2", "Nosing": "#6F6A61", "Desk": "#B98A5A", "Steel": "#4B5058", "Seat": "#8E3A32",
       "Panel": "#A07A55", "Board": "#2F4236", "BoardFrame": "#6B5844", "Chalk": "#D9D5C8", "Lectern": "#8C6646"}
mats = {}


def lin(h):
    s = [int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    return tuple(v / 12.92 if v <= .04045 else ((v + .055) / 1.055) ** 2.4 for v in s)


for k, h in COL.items():
    m = bpy.data.materials.new("M_LTP_" + k)
    m.diffuse_color = (*lin(h), 1)
    mats[k] = m


def box(objs, name, lo, hi, key):
    (x0, y0, z0), (x1, y1, z1) = lo, hi
    bpy.ops.mesh.primitive_cube_add(size=1, location=((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2))
    o = bpy.context.active_object
    o.name = name
    o.scale = (x1 - x0, y1 - y0, z1 - z0)
    bpy.ops.object.transform_apply(scale=True)
    o.data.materials.append(mats[key])
    objs.append(o)
    return o


ZW, ZC = 3.85, 2.65          # north wall face, cut face of the band
seat = []
# back platform + treads: (x0, x1, top)
treads = [(-3.85, -3.10, 4.09), (-3.10, -2.31, 3.50), (-2.31, -1.53, 2.92), (-1.53, -0.77, 2.33),
          (-0.77, 0.02, 1.74), (0.02, 0.77, 1.16)]
for i, (x0, x1, top) in enumerate(treads):
    box(seat, f"SM_LTP_Proxy_Tier_{i}", (x0, ZC, 0), (x1, ZW, top), "Tier")
    box(seat, f"SM_LTP_Proxy_Nosing_{i}", (x1 - .05, ZC, top - .05), (x1 + .015, ZW, top + .012), "Nosing")
    if i == 0:
        continue
    # connected desk (front of the tread, facing east) + bench at the back, steel frame
    box(seat, f"SM_LTP_Proxy_DeskTop_{i}", (x1 - .52, ZC + .08, top + .72), (x1 - .08, ZW - .06, top + .75), "Desk")
    box(seat, f"SM_LTP_Proxy_DeskFront_{i}", (x1 - .10, ZC + .08, top + .42), (x1 - .08, ZW - .06, top + .72), "Desk")
    box(seat, f"SM_LTP_Proxy_Seat_{i}", (x0 + .10, ZC + .14, top + .42), (x0 + .44, ZW - .12, top + .46), "Seat")
    box(seat, f"SM_LTP_Proxy_SeatBack_{i}", (x0 + .06, ZC + .14, top + .46), (x0 + .10, ZW - .12, top + .86), "Seat")
    for z in (ZC + .16, ZW - .14):
        box(seat, f"SM_LTP_Proxy_Leg_{i}_{z:.1f}", (x1 - .30, z - .02, top), (x1 - .26, z + .02, top + .72), "Steel")
        box(seat, f"SM_LTP_Proxy_Strut_{i}_{z:.1f}", (x0 + .26, z - .02, top), (x1 - .26, z + .02, top + .04), "Steel")
# stepped aisle-end panel on the cut face (finishes the section, reads in every pose)
for i, (x0, x1, top) in enumerate(treads):
    box(seat, f"SM_LTP_Proxy_EndPanel_{i}", (x0, ZC - .045, 0), (x1, ZC, top + .1), "Panel")
front = []
# long blackboard on the east wall (below the axis disc, clear of Hole_LTE at z 3.1 / y 4.5) + chalk tray
box(front, "SM_LTP_Proxy_Board", (3.80, -3.2, .92), (3.845, 1.5, 2.12), "Board")
box(front, "SM_LTP_Proxy_BoardFrame", (3.79, -3.26, .86), (3.845, 1.56, .92), "BoardFrame")
box(front, "SM_LTP_Proxy_BoardTray", (3.70, -3.2, .86), (3.80, 1.5, .89), "Chalk")
box(front, "SM_LTP_Proxy_Lectern", (2.75, -1.45, 0), (3.30, -.25, 1.05), "Lectern")

OUT.mkdir(parents=True, exist_ok=True)
recipes = {}
for k, h in COL.items():
    recipes["M_LTP_" + k] = {"baseColorSRGB": h, "smoothness": .25 if k in ("Steel", "Board") else .12, "metallic": 0,
                             "emissionMultiplier": 0, "baseMap": None}
(OUT / "Materials.json").write_text(json.dumps({"source": "Tools/Blender/school/lt_rework/build_lt_blockout.py",
                                                "materialRecipes": recipes}, indent=1))
for name, objs in (("SM_LTP_Proxy_Seating", seat), ("SM_LTP_Proxy_Front", front)):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(OUT / f"{name}.fbx"), use_selection=True, object_types={"MESH"},
                             use_triangles=True, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                             bake_space_transform=True, mesh_smooth_type="FACE", bake_anim=False, add_leaf_bones=False)
    print(f"[LTP] {name}: {len(objs)} boxes")
