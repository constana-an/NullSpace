"""Cinematic v2 court arcade terraces: edge mouldings and soffit beams on corbels
(approved graybox: Documentation/GDD/c7/Review_V2_CourtArcade_Graybox.md).

  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 \
    -P Tools/Blender/ch7/SanctuaryV2Court/build_court_arcade.py
Writes SanctuaryV2CourtArcade.blend here and
Assets/_Project/Resources/Sanctuary/CourtWall/SM_PS_V2Court_ArcadeTerraces.fbx (one mesh, one material slot).
Authored in Unity world metres; U2B maps them into Blender as ParadoxV103.fbx imports.
"""
import bpy, bmesh, json, pathlib
from mathutils import Vector

ROOT = pathlib.Path(__file__).resolve().parents[4]
HERE = pathlib.Path(__file__).resolve().parent
OUT = ROOT / "Assets/_Project/Resources/Sanctuary/CourtWall/SM_PS_V2Court_ArcadeTerraces.fbx"
EMBED = .05
# measured on ParadoxV103 (see review): terrace edge faces, soffits, arcade court faces, twin-pier centre lines
SIDES = {
    "W": dict(edge=-13.4, s=+1, z=(-13.0, 4.0), soffit=.66, arcade=-16.45, back=-18.9,
              beams=(-12.4, -8.2, -3.95, .92, 3.55)),
    "E": dict(edge=9.02, s=-1, z=(-13.0, 9.6), soffit=.64, arcade=14.35, back=17.75,
              beams=(-12.4, -8.2, -3.95, .92, 5.2, 9.0)),
}

def U2B(x, y, z): return Vector((-x, -z, y))
bm = bmesh.new()

def quad_strip(rings, close_ends=True):
    n = len(rings[0])
    for a, b in zip(rings, rings[1:]):
        for i in range(n - 1):            # open at the back (buried EMBED inside the slab edge)
            bm.faces.new((a[i], a[i + 1], b[i + 1], b[i]))
    if close_ends:
        bm.faces.new(list(reversed(rings[0]))); bm.faces.new(rings[-1])

def edge_prism(xf, s, z0, z1, profile):
    """Profile (y, d): d outward from face x=xf along s. Runs along Unity z."""
    pts = [(profile[0][0], -EMBED)] + profile + [(profile[-1][0], -EMBED)]
    rings = [[bm.verts.new(U2B(xf + s * d, y, z)) for y, d in pts] for z in (z0, z1)]
    quad_strip(rings)

def block(x0, x1, y0, y1, z0, z1, top=True, bottom=True):
    v = [bm.verts.new(U2B(x, y, z)) for x in (x0, x1) for y in (y0, y1) for z in (z0, z1)]
    # v index = xi*4 + yi*2 + zi
    f = lambda *ix: bm.faces.new([v[i] for i in ix])
    f(0, 1, 3, 2); f(4, 6, 7, 5)          # x faces
    f(0, 4, 5, 1) if bottom else None     # y0
    f(2, 3, 7, 6) if top else None        # y1
    f(0, 2, 6, 4); f(1, 5, 7, 3)          # z faces

def chamfered_beam(x0, x1, zc, ytop, w=.4, d=.3, c=.025):
    """Beam spanning x0..x1, top buried EMBED into the soffit, lower arrises chamfered."""
    y0, y1 = ytop - d, ytop + EMBED
    sec = [(-w / 2, y1), (-w / 2, y0 + c), (-w / 2 + c, y0), (w / 2 - c, y0), (w / 2, y0 + c), (w / 2, y1)]
    rings = [[bm.verts.new(U2B(x, y, zc + dz)) for dz, y in sec] for x in (x0, x1)]
    quad_strip(rings)

def corbel(xface, s, zc, ytop, w=.4):
    """Two-step stone bracket under a beam, against a vertical face at x=xface, projecting along s."""
    block(*sorted((xface - s * EMBED, xface + s * .46)), ytop - .44, ytop - .3 + .002, zc - w / 2 - .02, zc + w / 2 + .02, top=False)
    block(*sorted((xface - s * EMBED, xface + s * .26)), ytop - .62, ytop - .44 + .002, zc - w / 2 + .02, zc + w / 2 - .02, top=False)

info = {}
for key, c in SIDES.items():
    xf, s, (z0, z1) = c["edge"], c["s"], c["z"]
    # bead (8-sided half round) near the soffit line and a stepped cornice under the deck surface (1.47)
    yb, r = .70, .075
    import math
    bead = [(yb - r * math.cos(a), .02 + r * math.sin(a)) for a in [i * math.pi / 6 for i in range(7)]]
    edge_prism(xf, s, z0, z1, bead)
    edge_prism(xf, s, z0, z1, [(1.27, 0), (1.27, .05), (1.30, .06), (1.30, .12), (1.34, .14), (1.36, .2), (1.455, .2), (1.455, 0)])
    # dressed fascia between bead and cornice (15 mm proud of the slab edge; overlaps both mouldings)
    edge_prism(xf, s, z0 + .01, z1 - .01, [(.74, 0), (.74, .015), (1.285, .015), (1.285, 0)])
    for zc in c["beams"]:
        chamfered_beam(min(xf + s * .05, c["back"]), max(xf + s * .05, c["back"]), zc, c["soffit"])
        corbel(c["arcade"], s, zc, c["soffit"])
    info[key] = {"beams": list(c["beams"])}

bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
bpy.ops.wm.read_factory_settings(use_empty=True)
me = bpy.data.meshes.new("SM_PS_V2Court_ArcadeTerraces"); bm.to_mesh(me); bm.free()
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
bpy.context.view_layer.objects.active = ob; ob.select_set(True)
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.mesh.remove_doubles(threshold=1e-5); bpy.ops.object.mode_set(mode='OBJECT')
info["tris"] = sum(len(p.vertices) - 2 for p in me.polygons)
cs = [Vector((-v.co.x, v.co.z, -v.co.y)) for v in me.vertices]
info["unity_min"] = [round(min(c[i] for c in cs), 3) for i in range(3)]
info["unity_max"] = [round(max(c[i] for c in cs), 3) for i in range(3)]
bpy.ops.wm.save_as_mainfile(filepath=str(HERE / "SanctuaryV2CourtArcade.blend"))
bpy.ops.export_scene.fbx(filepath=str(OUT), use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y',
                         apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True,
                         mesh_smooth_type='FACE', use_triangles=True, embed_textures=False, add_leaf_bones=False)
(HERE / "build_arcade_info.json").write_text(json.dumps(info, indent=1))
print("COURT_ARCADE", json.dumps(info))
