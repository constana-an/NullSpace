"""Cinematic v2 north tower, west facade below the R7 open gallery: plinth, water table, pilasters,
corbel table with two-step brackets under the balcony ledge, north string course and window sill
(approved graybox: Documentation/GDD/c7/Review_V2_TowerFacade_Graybox.md, user 2026-12-21).

  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 \
    -P Tools/Blender/ch7/SanctuaryV2Court/build_tower_facade.py
Writes SanctuaryV2Tower.blend here and
Assets/_Project/Resources/Sanctuary/CourtWall/SM_PS_V2Tower_Facade.fbx (one mesh, one material slot).
Authored in Unity world metres; U2B maps them into Blender as ParadoxV103.fbx imports.

Approval notes applied: (1) the water table stops against the pilasters, which project further (0.28 m vs 0.18 m);
(2) plain two-step corbelled square brackets; (3) one plinth step; (4) every horizontal member fills whole courses
of the existing tower ashlar (joints measured on ParadoxV103_Lookdev.fbx SM_PS_Tower_Shaft_Masonry_And_Stone_Cornice:
5.64 / 6.29 / 6.98 / ... / 10.45 / 11.06 / 11.68 / 12.29 / 12.88 / 13.49 / ... / 15.89 / 16.48).
"""
import bpy, bmesh, json, pathlib
from mathutils import Vector

ROOT = pathlib.Path(__file__).resolve().parents[4]
HERE = pathlib.Path(__file__).resolve().parent
OUT = ROOT / "Assets/_Project/Resources/Sanctuary/CourtWall/SM_PS_V2Tower_Facade.fbx"

FACE = -13.17        # dressed ashlar face of the west wall (projections are measured from here, towards -x)
BACK = -12.96        # members are buried back to the masonry shell (x -12.95 .. -13.0); hidden, not exported
C = .02              # arris chamfer that catches the low sun
# course joints (y)
J = dict(foot=5.64, plinth=6.29, base=6.98, band0=10.45, band1=11.06, cap=11.68, brk=12.29, ledge=12.88,
         nstr0=12.88, nstr1=13.49, sill0=15.89, sill1=16.48)
SOUTH = (-46.88, -36.44)          # between the SW quoin and the door surround
NORTH = (-30.94, -27.90)          # between the door surround and the NW quoin
LEDGE = (-46.57, -36.48)          # R7 StairFacadeTerrace balcony ledge, y 12.87-13.25, front x -14.03
PILASTERS_S = (-43.37, -39.93)
PILASTER_N = -29.42
BRACKETS = (-46.17, -44.77, -43.37, -41.65, -39.93, -38.21, -36.81)
WINDOW_N = (-33.40, -28.12)       # sill under the north high window (opening y 16.52)
SILL_BRACKETS = (-30.40, -28.60)

def U2B(x, y, z): return Vector((-x, -z, y))
bm = bmesh.new()

def X(d): return FACE - d          # outward distance d -> world x

def ring_faces(rings, caps=True):
    n = len(rings[0])
    for a, b in zip(rings, rings[1:]):
        for i in range(n - 1):
            bm.faces.new((a[i], a[i + 1], b[i + 1], b[i]))
    if caps:
        bm.faces.new(list(reversed(rings[0]))); bm.faces.new(rings[-1])

def band(z0, z1, profile, caps=True):
    """Horizontal member along z. profile = [(y, d)...] bottom->top, d outward; buried back to BACK."""
    pts = [(profile[0][0], None)] + profile + [(profile[-1][0], None)]
    rings = [[bm.verts.new(U2B(BACK if d is None else X(d), y, z)) for y, d in pts] for z in (z0, z1)]
    ring_faces(rings, caps)

def upright(zc, w, d, y0, y1, top=True, bottom=False):
    """Vertical block (pilaster shaft, base, cap, bracket step): width w along z, projection d, chamfered front arrises."""
    sec = [(None, -w / 2), (d - C, -w / 2), (d, -w / 2 + C), (d, w / 2 - C), (d - C, w / 2), (None, w / 2)]
    rings = [[bm.verts.new(U2B(BACK if dd is None else X(dd), y, zc + dz)) for dd, dz in sec] for y in (y0, y1)]
    n = len(sec)
    for i in range(n - 1):
        a, b = rings[0], rings[1]
        bm.faces.new((a[i], b[i], b[i + 1], a[i + 1]))
    if bottom: bm.faces.new(rings[0])
    if top: bm.faces.new(list(reversed(rings[1])))

def chamfered_step(y0, y1, d):
    """Profile of a square course block with a chamfered upper and lower front arris."""
    return [(y0, d - C), (y0 + C, d), (y1 - C, d), (y1, d - C)]

info = {"pieces": []}
def note(name, **kw): info["pieces"].append(dict(name=name, **kw))

# (3) one plinth step, a whole course, weathered top
for key, (z0, z1) in (("S", SOUTH), ("N", NORTH)):
    band(z0, z1, [(J["foot"], .30), (J["plinth"] - .06, .30), (J["plinth"], .24)])
    note("Plinth_" + key, y=(J["foot"], J["plinth"]), d=.30)

# (1)+(4) water table fills the 10.45-11.06 course, weathered top; it stops against each pilaster
def water_table(z0, z1, key):
    band(z0, z1, [(J["band0"], .14), (J["band0"] + .04, .18), (J["band1"] - .12, .18), (J["band1"] - .005, .06)])   # 5 mm under the pilaster caps
    note("WaterTable_" + key, z=(round(z0, 3), round(z1, 3)), d=.18)

def pilaster(zc, key, cap=("band1", "cap")):
    """Base course, shaft (the water table stops against it) and a cap course; the cap carries a bracket (south)
    or the string course (north)."""
    c0, c1 = J[cap[0]], J[cap[1]]
    upright(zc, .84, .34, J["plinth"] - .01, J["base"], top=True)
    upright(zc, .70, .28, J["base"] - .01, c0 + .01, top=False)
    upright(zc, .82, .33, c0, c1 + (.01 if cap[1] == "nstr0" else 0), top=True, bottom=True)
    note("Pilaster_" + key, z=zc, d=.28)

edges = [SOUTH[0]] + [v for zc in PILASTERS_S for v in (zc - .34, zc + .34)] + [SOUTH[1]]   # 1 cm into each shaft
for i in range(0, len(edges), 2): water_table(edges[i], edges[i + 1], f"S{i // 2}")
for i, zc in enumerate(PILASTERS_S): pilaster(zc, f"S{i + 1}")
water_table(NORTH[0], PILASTER_N - .34, "N0"); water_table(PILASTER_N + .34, NORTH[1], "N1")
pilaster(PILASTER_N, "N1", cap=("brk", "nstr0"))   # runs up to carry the string course

# corbel table carrying the balcony ledge: one course (12.29-12.88), top 1 cm into the ledge, front 6 cm behind it
band(LEDGE[0], LEDGE[1], [(J["brk"], .60), (J["brk"] + .02, .62), (J["brk"] + .20, .62), (J["brk"] + .22, .64),
                          (J["brk"] + .22, .80), (J["ledge"] + .01, .80)])
note("CorbelTable_S", z=LEDGE, y=(J["brk"], J["ledge"]), d=.80)

# (2) plain two-step corbelled square brackets in the 11.68-12.29 course, the pilaster lines carry two of them
for i, zc in enumerate(BRACKETS):
    on_pilaster = zc in PILASTERS_S
    upright(zc, .30, .42, J["cap"] - .005 if on_pilaster else J["cap"], J["cap"] + .31, top=False,
            bottom=not on_pilaster)
    upright(zc, .38, .60, J["cap"] + .30, J["brk"] + .01, top=False, bottom=True)
    note(f"Bracket_S{i + 1}", z=zc)

# north string course, the 12.88-13.49 course (level with the balcony ledge on the south half)
band(NORTH[0], NORTH[1], [(J["nstr0"], .12), (J["nstr0"] + .05, .16), (J["nstr1"] - .08, .16), (J["nstr1"], .07)])
note("StringCourse_N", y=(J["nstr0"], J["nstr1"]), d=.16)

# window sill on the 16.48 joint (opening floor 16.52 stays 4 cm proud), two brackets in the course below
band(WINDOW_N[0], WINDOW_N[1], chamfered_step(J["sill1"] - .28, J["sill1"], .26))
note("WindowSill_N", y=(J["sill1"] - .28, J["sill1"]), d=.26)
for i, zc in enumerate(SILL_BRACKETS):
    upright(zc, .24, .14, J["sill0"], J["sill0"] + .17, top=False, bottom=True)
    upright(zc, .30, .22, J["sill0"] + .16, J["sill1"] - .27, top=False, bottom=True)
    note(f"SillBracket_N{i + 1}", z=zc)

bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
bpy.ops.wm.read_factory_settings(use_empty=True)
me = bpy.data.meshes.new("SM_PS_V2Tower_Facade"); bm.to_mesh(me); bm.free()
ob = bpy.data.objects.new(me.name, me); bpy.context.scene.collection.objects.link(ob)
me.materials.append(bpy.data.materials.new("M_PS_V2Court_Trim"))
uv = me.uv_layers.new(name="UVMap")
for poly in me.polygons:
    n = poly.normal
    for li in poly.loop_indices:
        co = me.vertices[me.loops[li].vertex_index].co
        a = (co.y, co.z) if abs(n.x) >= max(abs(n.y), abs(n.z)) else ((co.x, co.z) if abs(n.y) >= abs(n.z) else (co.x, co.y))
        uv.data[li].uv = (a[0] / 2, a[1] / 2)
    poly.use_smooth = False
info["tris"] = sum(len(p.vertices) - 2 for p in me.polygons)
cs = [Vector((-v.co.x, v.co.z, -v.co.y)) for v in me.vertices]
info["unity_min"] = [round(min(c[i] for c in cs), 3) for i in range(3)]
info["unity_max"] = [round(max(c[i] for c in cs), 3) for i in range(3)]
bpy.context.view_layer.objects.active = ob; ob.select_set(True)
bpy.ops.wm.save_as_mainfile(filepath=str(HERE / "SanctuaryV2Tower.blend"))
bpy.ops.export_scene.fbx(filepath=str(OUT), use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y',
                         apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True,
                         mesh_smooth_type='FACE', use_triangles=True, embed_textures=False, add_leaf_bones=False)
(HERE / "build_tower_info.json").write_text(json.dumps(info, indent=1))
print("TOWER_FACADE", info["tris"], info["unity_min"], info["unity_max"])
