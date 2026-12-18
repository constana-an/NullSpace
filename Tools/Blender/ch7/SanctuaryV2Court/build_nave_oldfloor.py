"""Cinematic v2 nave: the upright old floor read as a floor (approved graybox:
Documentation/GDD/c7/Review_V2_NaveOldFloor_Graybox.md). Stone pews rotated 90 degrees out of the old floor,
bronze inlay frames, kerbs, a wall-foot drain with bronze grate, and mouldings on the four vault-rib footings.

  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 \
    -P Tools/Blender/ch7/SanctuaryV2Court/build_nave_oldfloor.py
Writes SanctuaryV2Nave.blend here and Assets/_Project/Resources/Sanctuary/CourtWall/SM_PS_V2Nave_OldFloor.fbx
(one mesh, two slots: M_PS_V2Court_Trim = stone, M_PS_V2Nave_Bronze = bronze). Unity world metres; U2B as before.
"""
import bpy, bmesh, json, math, pathlib
from mathutils import Vector

ROOT = pathlib.Path(__file__).resolve().parents[4]
HERE = pathlib.Path(__file__).resolve().parent
OUT = ROOT / "Assets/_Project/Resources/Sanctuary/CourtWall/SM_PS_V2Nave_OldFloor.fbx"
F, EMB = -69.6, .06            # old-floor face (faces -x); pieces are sunk EMB behind it
STONE, BRONZE = 0, 1

def U2B(x, y, z): return Vector((-x, -z, y))
bm = bmesh.new()

def quad(vs, mat):
    f = bm.faces.new(vs); f.material_index = mat; return f

def cuboid(x0, x1, y0, y1, z0, z1, mat, skip=()):
    """Axis box in Unity space; skip: faces to omit ('x0','x1','y0','y1','z0','z1') when buried or covered."""
    v = {(i, j, k): bm.verts.new(U2B((x0, x1)[i], (y0, y1)[j], (z0, z1)[k])) for i in (0, 1) for j in (0, 1) for k in (0, 1)}
    faces = {'x0': [(0,0,0),(0,0,1),(0,1,1),(0,1,0)], 'x1': [(1,0,0),(1,1,0),(1,1,1),(1,0,1)],
             'y0': [(0,0,0),(1,0,0),(1,0,1),(0,0,1)], 'y1': [(0,1,0),(0,1,1),(1,1,1),(1,1,0)],
             'z0': [(0,0,0),(0,1,0),(1,1,0),(1,0,0)], 'z1': [(0,0,1),(1,0,1),(1,1,1),(0,1,1)]}
    c = U2B((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
    for key, ids in faces.items():
        if key in skip: continue
        f = quad([v[i] for i in ids], mat)
        f.normal_update()
        if f.normal.dot(f.calc_center_median() - c) < 0: f.normal_flip()   # outward per box, no global recalc

def out(h): return F - h      # Unity x for a point h metres proud of the old floor

# --- stone pews, rotated: their "floor" is the old-floor plane, "up" is -x -------------------------------
def pew(y0, z0, z1):
    d = .55                                   # pew depth along y (rows are 1.1 m apart)
    for za, zb in ((z0, z0 + .07), (z1 - .07, z1)):   # bench ends with a stepped top (rounded silhouette)
        cuboid(out(.80), out(-EMB), y0, y0 + d, za, zb, STONE, skip=('x1',))
        cuboid(out(.88), out(.79), y0 + .06, y0 + d - .06, za + .005, zb - .005, STONE, skip=('x1',))   # each tier inset 5 mm
        cuboid(out(.93), out(.87), y0 + .16, y0 + d - .16, za + .01, zb - .01, STONE, skip=('x1',))
    zi0, zi1 = z0 + .06, z1 - .06          # seat, back and rail run 1 cm into the bench ends
    cuboid(out(.47), out(.42), y0 + .03, y0 + .47, zi0, zi1, STONE, skip=('z0', 'z1'))      # seat
    cuboid(out(.90), out(.46), y0 + .46, y0 + .52, zi0 + .005, zi1 - .005, STONE, skip=('z0', 'z1'))      # back (overlaps the seat)
    cuboid(out(.16), out(-EMB), y0 + .05, y0 + .13, zi0, zi1, STONE, skip=('z0', 'z1', 'x1'))  # kneeler rail
    m = (z0 + z1) / 2
    cuboid(out(.43), out(-EMB), y0 + .2, y0 + .3, m - .05, m + .05, STONE, skip=('x1',))   # centre leg (into the seat)
PEW_ROWS = (18.6, 19.7, 20.8)
for y0 in PEW_ROWS:
    pew(y0, -37.6, -30.4)
    pew(y0, -26.1, -20.4)

# --- bronze inlay frames around the two dark slabs, two-step section ------------------------------------
def frame(z0, z1, y0, y1, w=.1):
    # long bars full depth; the short side bars sit 5 mm lower and run 1 cm under the long ones (no coplanar corners)
    for k, (a0, a1, b0, b1) in enumerate(((y1, y1 + w, z0 - w, z1 + w), (y0 - w, y0, z0 - w, z1 + w),
                                          (y0 - .01, y1 + .01, z0 - w, z0), (y0 - .01, y1 + .01, z1, z1 + w))):
        s = 0 if k < 2 else .005
        cuboid(out(.12 - s), out(-EMB), a0, a1, b0, b1, BRONZE, skip=('x1',))
        cuboid(out(.18 - s), out(.11 - s), a0 + .02 + s, a1 - .02 - s, b0 + .02 + s, b1 - .02 - s, BRONZE, skip=('x1',))
frame(-33.25, -30.8, 13.3, 16.6)
frame(-25.55, -22.05, 13.3, 16.6)

# --- kerbs either side of the three cross bars: chamfered stone ------------------------------------------
for (y, z0, z1) in ((9.45, -31.6, -20.5), (11.9, -31.5, -19.6), (17.85, -35.7, -19.6)):
    for (a0, a1) in ((y - .32, y - .16), (y + .16, y + .32)):
        cuboid(out(.05), out(-EMB), a0, a1, z0, z1, STONE, skip=('x1',))
        cuboid(out(.075), out(.045), a0 + .025, a1 - .025, z0 + .01, z1 - .01, STONE, skip=('x1',))

# --- wall-foot drain: stone lip with a bronze grate of short bars -----------------------------------------
cuboid(out(.10), out(-EMB), 7.1, 7.16, -38.0, -20.0, STONE, skip=('x1',))
cuboid(out(.098), out(.085), 7.15, 7.32, -37.99, -20.01, STONE)   # closed, so the grate bars pass through a face
z = -37.9
while z < -20.05:
    cuboid(out(.095), out(-EMB + .02), 7.24, 7.28, z, z + .04, BRONZE, skip=('x1',))   # bars run into the lip
    z += .16

# --- vault-rib footings (the four pale blocks): base moulding and impost, hugging the original block -------
for zc in (-24.03, -28.44, -32.85, -37.26):
    x0, x1, hz = -76.02, -74.76, .34
    cuboid(x0 - .06, x1 + .06, 7.1, 7.24, zc - hz - .06, zc + hz + .06, STONE, skip=('y0',))   # plinth
    cuboid(x0 - .03, x1 + .03, 7.23, 7.32, zc - hz - .03, zc + hz + .03, STONE, skip=('y0',))   # torus step
    for cx in (x0 - .035, x1 + .035):                                                          # corner arrises tie base to impost
        for cz in (zc - hz - .035, zc + hz + .035):
            cuboid(cx - .02, cx + .02, 7.30, 8.02, cz - .02, cz + .02, STONE)
    cuboid(x0 - .04, x1 + .04, 8.0, 8.14, zc - hz - .04, zc + hz + .04, STONE)                   # impost

bpy.ops.wm.read_factory_settings(use_empty=True)
me = bpy.data.meshes.new("SM_PS_V2Nave_OldFloor"); bm.to_mesh(me); bm.free()
ob = bpy.data.objects.new(me.name, me); bpy.context.scene.collection.objects.link(ob)
me.materials.append(bpy.data.materials.new("M_PS_V2Court_Trim"))
me.materials.append(bpy.data.materials.new("M_PS_V2Nave_Bronze"))
uv = me.uv_layers.new(name="UVMap")
for poly in me.polygons:
    n = poly.normal
    for li in poly.loop_indices:
        co = me.vertices[me.loops[li].vertex_index].co
        a = (co.y, co.z) if abs(n.x) >= max(abs(n.y), abs(n.z)) else ((co.x, co.z) if abs(n.y) >= abs(n.z) else (co.x, co.y))
        uv.data[li].uv = (a[0] / 2, a[1] / 2)
    poly.use_smooth = False
bpy.context.view_layer.objects.active = ob; ob.select_set(True)
info = {"tris": sum(len(p.vertices) - 2 for p in me.polygons)}
cs = [Vector((-v.co.x, v.co.z, -v.co.y)) for v in me.vertices]
info["unity_min"] = [round(min(c[i] for c in cs), 3) for i in range(3)]
info["unity_max"] = [round(max(c[i] for c in cs), 3) for i in range(3)]
bpy.ops.wm.save_as_mainfile(filepath=str(HERE / "SanctuaryV2Nave.blend"))
bpy.ops.export_scene.fbx(filepath=str(OUT), use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y',
                         apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True,
                         mesh_smooth_type='FACE', use_triangles=True, embed_textures=False, add_leaf_bones=False)
(HERE / "build_nave_info.json").write_text(json.dumps(info, indent=1))
print("NAVE_OLDFLOOR", json.dumps(info))
