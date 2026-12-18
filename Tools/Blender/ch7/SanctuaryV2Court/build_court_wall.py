"""Cinematic v2 court street-wall mouldings (approved graybox: Documentation/GDD/c7/Review_V2_CourtWall_Graybox.md).

Run outside the sandbox:
  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 \
    -P Tools/Blender/ch7/SanctuaryV2Court/build_court_wall.py
Writes SanctuaryV2Court.blend next to this script and
Assets/_Project/Resources/Sanctuary/CourtWall/SM_PS_V2Court_StreetWall.fbx (one mesh, one material slot).
All sizes are authored in Unity world metres; U2B maps them into Blender the same way ParadoxV103.fbx imports.
"""
import bpy, bmesh, math, json, pathlib
from mathutils import Vector

ROOT = pathlib.Path(__file__).resolve().parents[4]
HERE = pathlib.Path(__file__).resolve().parent
OUT = ROOT / "Assets/_Project/Resources/Sanctuary/CourtWall/SM_PS_V2Court_StreetWall.fbx"
WALL = 11.38            # court face of the street wall (faces -z in Unity)
EMBED = .05             # every piece is sunk this far into the wall: no coplanar faces with the ashlar
WEST = (-8.65, 0.13)    # wall panel joints measured on SM_PS_Street_Brick_And_Dressed_Arch
EAST = (6.47, 14.74)
JOINTS = (0.02, 2.73, 5.42, 8.11)

def U2B(x, y, z): return Vector((-x, -z, y))

bm = bmesh.new()

def prism(x0, x1, profile, z_wall=WALL):
    """Extrude a (height y, depth d) profile along Unity x. profile: list of (y, d) going round the section,
    d measured outwards from the wall face (towards -z). The back is closed EMBED behind the wall."""
    ring0, ring1 = [], []
    pts = [(profile[0][0], -EMBED)] + profile + [(profile[-1][0], -EMBED)]
    for (y, d) in pts:
        ring0.append(bm.verts.new(U2B(x0, y, z_wall - d)))
        ring1.append(bm.verts.new(U2B(x1, y, z_wall - d)))
    n = len(pts)
    for i in range(n - 1):          # i = n-1 would be the back face, buried in the wall: left open
        j = i + 1
        bm.faces.new((ring0[i], ring0[j], ring1[j], ring1[i]))
    bm.faces.new(list(reversed(ring0)))
    bm.faces.new(ring1)

def box(x0, x1, y0, y1, depth, chamfer=.012, top=True):
    """Pilaster-like block with small vertical arrises chamfered."""
    c = chamfer
    sec = [(x0, -EMBED), (x0, depth - c), (x0 + c, depth), (x1 - c, depth), (x1, depth - c), (x1, -EMBED)]
    bot = [bm.verts.new(U2B(x, y0, WALL - d)) for x, d in sec]
    top_v = [bm.verts.new(U2B(x, y1, WALL - d)) for x, d in sec]
    n = len(sec)
    for i in range(n - 1):          # no back face: it is buried in the wall
        j = i + 1
        bm.faces.new((bot[i], top_v[i], top_v[j], bot[j]))
    bm.faces.new(bot)
    if top: bm.faces.new(list(reversed(top_v)))   # tops covered by a wider tier above are omitted (no coplanar pairs)

# Landing course: 0.5 m plinth sitting on the landing (y 1.5), weathered top slope, small arris chamfers.
def landing(x0, x1):
    prism(x0, x1, [(1.47, 0), (1.47, .145), (1.49, .16), (1.90, .16), (1.93, .145), (1.99, .06), (2.0, 0)])
# Foundation course over the slot west of the landing.
def foundation(x0, x1):
    prism(x0, x1, [(-.08, 0), (-.08, .24), (-.06, .26), (.36, .26), (.40, .23), (.47, .07), (.48, 0)])
# String course centred on the 5.42 joint: drip under the nose, sloped top.
def string_course(x0, x1):
    j = JOINTS[2]
    prism(x0, x1, [(j - .15, 0), (j - .15, .12), (j - .135, .15), (j - .135, .165),   # soffit with drip groove
                   (j - .12, .17), (j - .12, .21), (j + .09, .21), (j + .11, .19), (j + .15, .05), (j + .155, 0)])

# Course ends run 4–5 cm past the end pilasters so no end cap shares the pilaster's side plane.
for x0, x1 in (WEST, EAST):
    landing(x0 - .04, x1 + .04)
    string_course(x0 - .05, x1 + .05)
foundation(WEST[0] - .04, -1.0)

def pilasters(x0, x1, west):
    # outer pilaster flush with the wall end, inner one centred on the panel joint beside the portal
    outer, inner = (x0 + .3, x1) if west else (x1 - .3, x0)
    centres = sorted(outer + i * (inner - outer) / 3 for i in range(4))
    for cx in centres:
        y0 = .40 if (west and cx < -1) else 1.96
        box(cx - .3, cx + .3, y0, 7.40, .12, top=False)
        # capital: necking, echinus step and abacus, each a little deeper
        box(cx - .33, cx + .33, 7.40, 7.47, .15, top=False)
        box(cx - .36, cx + .36, 7.47, 7.58, .19, top=False)
        box(cx - .39, cx + .39, 7.58, 7.74, .24)
    return centres

pw = pilasters(*WEST, True)
pe = pilasters(*EAST, False)

# Scuppers in the middle bay of each field: a stone spout with an open channel, tipped slightly down.
def scupper(cx):
    w, d0, d1 = .16, -EMBED, .62
    y_top, y_bot = 7.50, 7.28
    outer = [(-w, y_bot), (-w, y_top), (-.06, y_top), (-.06, y_top - .07), (.06, y_top - .07), (.06, y_top), (w, y_top), (w, y_bot)]
    drop = .05
    back = [bm.verts.new(U2B(cx + x, y, WALL - d0)) for x, y in outer]
    front = [bm.verts.new(U2B(cx + x, y - drop, WALL - d1)) for x, y in outer]
    n = len(outer)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((back[i], back[j], front[j], front[i]))
    bm.faces.new(list(reversed(back))); bm.faces.new(front)

# Each spout sits against the echinus of the pilaster beside it (1 cm into it), so it reads as carried by the
# pilaster head rather than floating on the ashlar.
scuppers = [pw[1] + .36 + .16 - .01, pe[2] - .36 - .16 + .01]
for cx in scuppers: scupper(cx)

bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
bpy.ops.wm.read_factory_settings(use_empty=True)
me = bpy.data.meshes.new("SM_PS_V2Court_StreetWall")
bm.to_mesh(me); bm.free()
ob = bpy.data.objects.new("SM_PS_V2Court_StreetWall", me)
bpy.context.scene.collection.objects.link(ob)
mat = bpy.data.materials.new("M_PS_V2Court_Trim"); me.materials.append(mat)
# world-space box UVs, 1 UV unit = 2 m (the masonry shader adds triplanar CC0 grain on top)
uv = me.uv_layers.new(name="UVMap")
for poly in me.polygons:
    n = poly.normal
    for li in poly.loop_indices:
        co = me.vertices[me.loops[li].vertex_index].co
        a = (co.y, co.z) if abs(n.x) >= max(abs(n.y), abs(n.z)) else ((co.x, co.z) if abs(n.y) >= abs(n.z) else (co.x, co.y))
        uv.data[li].uv = (a[0] / 2, a[1] / 2)
for poly in me.polygons: poly.use_smooth = False
bpy.context.view_layer.objects.active = ob; ob.select_set(True)
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.mesh.remove_doubles(threshold=1e-5); bpy.ops.object.mode_set(mode='OBJECT')
tris = sum(len(p.vertices) - 2 for p in me.polygons)
bpy.ops.wm.save_as_mainfile(filepath=str(HERE / "SanctuaryV2Court.blend"))
OUT.parent.mkdir(parents=True, exist_ok=True)
bpy.ops.export_scene.fbx(filepath=str(OUT), use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y',
                         apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True,
                         mesh_smooth_type='FACE', use_triangles=True, embed_textures=False, add_leaf_bones=False)
cs = [Vector((-v.co.x, v.co.z, -v.co.y)) for v in me.vertices]
info = {"tris": tris, "pilasters_west": [round(c, 3) for c in pw], "pilasters_east": [round(c, 3) for c in pe],
        "scuppers": [round(c, 3) for c in scuppers],
        "unity_min": [round(min(c[i] for c in cs), 3) for i in range(3)], "unity_max": [round(max(c[i] for c in cs), 3) for i in range(3)]}
(HERE / "build_info.json").write_text(json.dumps(info, indent=1))
print("COURT_WALL", json.dumps(info))
