"""Cinematic v2 north gallery: turned balusters and plinths between the existing NorthBridge posts
(approved graybox: Documentation/GDD/c7/Review_V2_NorthBalustrade_Graybox.md).

  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 \
    -P Tools/Blender/ch7/SanctuaryV2Court/build_north_balustrade.py
Reads the post positions from Assets/_Project/Art/ParadoxSanctuary/V10_3/Lookdev/NorthBridge.fbx, writes
SanctuaryV2North.blend here and Assets/_Project/Resources/Sanctuary/CourtWall/SM_PS_V2North_Balustrade.fbx.
One object per gap (each group meets only the original posts), one material slot (M_PS_V2Court_Trim).
"""
import bpy, bmesh, json, math, pathlib
from mathutils import Vector

ROOT = pathlib.Path(__file__).resolve().parents[4]
HERE = pathlib.Path(__file__).resolve().parent
SRC = ROOT / "Assets/_Project/Art/ParadoxSanctuary/V10_3/Lookdev/NorthBridge.fbx"
OUT = ROOT / "Assets/_Project/Resources/Sanctuary/CourtWall/SM_PS_V2North_Balustrade.fbx"
SPACING = .25
SIDES = 6
# turned profile: (fraction of height, radius); runs 1 cm into the plinth and 1 cm into the hand rail
PROFILE = [(0.0, .034), (.14, .03), (.42, .046), (.70, .02), (.84, .034), (1.0, .034)]

def U2B(x, y, z): return Vector((-x, -z, y))

# --- read the posts --------------------------------------------------------------------------------------------
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(SRC))
posts = []
for o in bpy.data.objects:
    if o.type != 'MESH': continue
    bm = bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table(); mw = o.matrix_world; seen = set()
    for v in bm.verts:
        if v.index in seen: continue
        st = [v]; isl = []
        while st:
            u = st.pop()
            if u.index in seen: continue
            seen.add(u.index); isl.append(u); st.extend(e.other_vert(u) for e in u.link_edges)
        us = [(-(mw @ u.co).x, (mw @ u.co).z, -(mw @ u.co).y) for u in isl]
        mn = [min(p[i] for p in us) for i in range(3)]; mx = [max(p[i] for p in us) for i in range(3)]
        sz = [mx[i] - mn[i] for i in range(3)]
        if sz[1] > .3 and max(sz[0], sz[2]) < .6:
            posts.append(((mn[0] + mx[0]) / 2, mn[1], mx[1], (mn[2] + mx[2]) / 2, sz[0]))
    bm.free()
rows = {}
for p in posts: rows.setdefault(round(p[3], 1), []).append(p)

# --- build ---------------------------------------------------------------------------------------------------
bpy.ops.wm.read_factory_settings(use_empty=True)
mat = bpy.data.materials.new("M_PS_V2Court_Trim")
objs, count, tris = [], 0, 0
for zr, ps in sorted(rows.items()):
    ps.sort()
    for a, b in zip(ps, ps[1:]):
        g0, g1 = a[0] + a[4] / 2, b[0] - b[4] / 2
        if g1 - g0 > 2.5 or g1 - g0 < .3: continue
        z = (a[3] + b[3]) / 2; y0, y1 = a[1], a[2]
        bm = bmesh.new()
        # plinth: 8 cm high, 18 cm deep, chamfered top; ends run 1 cm into the posts
        def box(x0, x1, ya, yb, z0, z1, keep):
            vs = [bm.verts.new(U2B(x, y, zz)) for x in (x0, x1) for y in (ya, yb) for zz in (z0, z1)]
            faces = {'x0': (0,1,3,2), 'x1': (4,6,7,5), 'y0': (0,4,5,1), 'y1': (2,3,7,6), 'z0': (0,2,6,4), 'z1': (1,5,7,3)}
            for key in keep: bm.faces.new([vs[i] for i in faces[key]])
        # ends run into the posts and the bottom sits on the deck: those faces are never seen
        box(g0 - .01, g1 + .01, y0, y0 + .065, z - .09, z + .09, ('y1', 'z0', 'z1'))
        box(g0 - .01, g1 + .01, y0 + .064, y0 + .08, z - .075, z + .075, ('y1', 'z0', 'z1'))
        n = max(1, round((g1 - g0) / SPACING)); step = (g1 - g0) / n
        h0, h1 = y0 + .07, y1 + .01
        for k in range(n):
            cx = g0 + step * (k + .5)
            rings = []
            for f, r in PROFILE:
                y = h0 + (h1 - h0) * f
                rings.append([bm.verts.new(U2B(cx + r * math.cos(2 * math.pi * s / SIDES + math.pi / SIDES), y,
                                               z + r * math.sin(2 * math.pi * s / SIDES + math.pi / SIDES))) for s in range(SIDES)])
            for ra, rb in zip(rings, rings[1:]):
                for s in range(SIDES):
                    t = (s + 1) % SIDES
                    bm.faces.new((ra[s], ra[t], rb[t], rb[s]))
            count += 1
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        me = bpy.data.meshes.new(f"SM_PS_V2North_Balustrade_{len(objs) + 1:03d}")
        bm.to_mesh(me); bm.free(); me.materials.append(mat)
        uv = me.uv_layers.new(name="UVMap")
        for poly in me.polygons:
            nrm = poly.normal
            for li in poly.loop_indices:
                co = me.vertices[me.loops[li].vertex_index].co
                uv.data[li].uv = ((co.x + co.y) / 2, co.z / 2) if abs(nrm.z) < .7 else (co.x / 2, co.y / 2)
            poly.use_smooth = abs(poly.normal.z) < .7     # turned shafts shade round, flat caps stay hard
        ob = bpy.data.objects.new(me.name, me); bpy.context.scene.collection.objects.link(ob); objs.append(ob)
        tris += sum(len(p.vertices) - 2 for p in me.polygons)
for o in objs: o.select_set(True)
bpy.context.view_layer.objects.active = objs[0]
cs = [o.matrix_world @ v.co for o in objs for v in o.data.vertices]
info = {"objects": len(objs), "balusters": count, "tris": tris,
        "unity_min": [round(min(-c.x for c in cs), 3), round(min(c.z for c in cs), 3), round(min(-c.y for c in cs), 3)],
        "unity_max": [round(max(-c.x for c in cs), 3), round(max(c.z for c in cs), 3), round(max(-c.y for c in cs), 3)]}
bpy.ops.wm.save_as_mainfile(filepath=str(HERE / "SanctuaryV2North.blend"))
bpy.ops.export_scene.fbx(filepath=str(OUT), use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y',
                         apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True,
                         mesh_smooth_type='FACE', use_triangles=True, embed_textures=False, add_leaf_bones=False)
(HERE / "build_north_info.json").write_text(json.dumps(info, indent=1))
print("NORTH_BALUSTRADE", json.dumps(info))
