"""Cinematic v2 north tower interior: machinery-room front on the first landing (stone jambs, lintel, threshold,
bronze louvre panel) and the north inner wall (socle, two window architraves, cornice under the upper floor)
(approved graybox: Documentation/GDD/c7/Review_V2_TowerInterior_Graybox.md, user 2026-12-21).

  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 \
    -P Tools/Blender/ch7/SanctuaryV2Court/build_tower_interior.py
Writes SanctuaryV2TowerInterior.blend here and
Assets/_Project/Resources/Sanctuary/CourtWall/SM_PS_V2Tower_Interior.fbx (one mesh, two material slots:
M_PS_V2Court_Trim = stone, M_PS_V2Nave_Bronze = bronze). Authored in Unity world metres; U2B as the other rounds.

Approval notes applied: (1) the louvre panel and the stone frame cover the whole dark machinery face, so the louvres
are the only dark part left (no material swap on the scene mesh); (2) no pilasters on the north wall, only socle,
window architraves and cornice. Every horizontal member fills whole courses of the north wall ashlar (joints measured
by ray sweeps on SM_PS_Tower_Shaft_Masonry_And_Stone_Cornice: 10.50 / 11.12 / 11.75 / 12.37 / 12.99 / recessed band
13.19-13.37 / 13.61 / 14.23 / 14.81 / 15.37, upper floor soffit 15.71).
"""
import bpy, bmesh, json, pathlib
from mathutils import Vector

ROOT = pathlib.Path(__file__).resolve().parents[4]
HERE = pathlib.Path(__file__).resolve().parent
OUT = ROOT / "Assets/_Project/Resources/Sanctuary/CourtWall/SM_PS_V2Tower_Interior.fbx"

C = .015            # arris chamfer
BACK = -.06         # members are buried 6 cm behind the dressed face (joints are 5 cm deep); back faces not built
STONE, BRONZE = 0, 1

def U2B(p): return Vector((-p[0], -p[2], p[1]))
bm = bmesh.new()

class Wall:
    """Local frame: u along the wall, y up, d outward from the dressed face (world = face + u*U + y + d*D)."""
    def __init__(self, face, U, D): self.face, self.U, self.D = face, U, D
    def at(self, u, y, d):
        p = [self.face[i] + u * self.U[i] + d * self.D[i] for i in range(3)]; p[1] = y
        return bm.verts.new(U2B(p))

    def band(self, u0, u1, profile, mat=STONE, caps=True):
        """Horizontal member from u0 to u1. profile = [(y, d)...] bottom->top; closed back to BACK at both ends."""
        pts = [(profile[0][0], BACK)] + profile + [(profile[-1][0], BACK)]
        rings = [[self.at(u, y, d) for y, d in pts] for u in (u0, u1)]
        a, b = rings
        for i in range(len(pts) - 1):
            f = bm.faces.new((a[i], a[i + 1], b[i + 1], b[i])); f.material_index = mat
        if caps:
            for r in (a, list(reversed(b))):
                f = bm.faces.new(r); f.material_index = mat

    def upright(self, u0, u1, d, y0, y1, mat=STONE, top=True, bottom=False):
        """Vertical block from u0 to u1 projecting d, chamfered front arrises."""
        sec = [(u0, BACK), (u0, d - C), (u0 + C, d), (u1 - C, d), (u1, d - C), (u1, BACK)]
        a = [self.at(u, y0, dd) for u, dd in sec]; b = [self.at(u, y1, dd) for u, dd in sec]
        for i in range(len(sec) - 1):
            f = bm.faces.new((a[i], b[i], b[i + 1], a[i + 1])); f.material_index = mat
        if bottom: f = bm.faces.new(a); f.material_index = mat
        if top: f = bm.faces.new(list(reversed(b))); f.material_index = mat

info = {"pieces": []}
def note(name, **kw): info["pieces"].append(dict(name=name, **kw))

# ---- machinery-room front: face x -6.89, u = world z, outward -x; landing floor 13.525 --------------------------
M = Wall((-6.89, 0, 0), (0, 0, 1), (-1, 0, 0))
MZ = (-47.12, -44.17)            # face between the south pier chamfer and the north return
JW = .40
FLOOR = 13.525
# jambs (from 7 cm under the landing floor up into the lintel)
for key, (u0, u1) in (("S", (MZ[0], MZ[0] + JW)), ("N", (MZ[1] - JW, MZ[1]))):
    M.upright(u0, u1, .14, FLOOR - .07, 15.31, top=False, bottom=True)
    note("MachJamb_" + key, z=(u0, u1), d=.14)
# lintel: one course up to 1 cm into the R-inlay that already crowns the face (15.66), chamfered soffit
M.band(MZ[0] - .01, MZ[1] + .01, [(15.30, .14), (15.30 + C, .16), (15.67, .16)])
note("MachLintel", y=(15.30, 15.67), d=.16)
# threshold stone between the jambs, weathered top
M.band(MZ[0] + JW - .01, MZ[1] - JW + .01, [(FLOOR - .06, .10), (13.73, .10), (13.76, .07)])
note("MachThreshold", y=(FLOOR, 13.76), d=.10)
# bronze louvre panel filling the opening (1 cm into jambs, threshold and lintel) and seven blades
PZ = (MZ[0] + JW - .015, MZ[1] - JW + .015)   # 5 mm off the threshold ends so no caps share a plane
M.band(PZ[0], PZ[1], [(13.74, .05), (15.31, .05)], mat=BRONZE)
note("MachPanel", z=PZ, y=(13.74, 15.31), d=.05)
for i in range(7):
    y0 = 13.86 + i * .2
    M.band(PZ[0] + .12, PZ[1] - .12, [(y0, .04), (y0 + .015, .12), (y0 + .045, .12), (y0 + .14, .04)], mat=BRONZE)
note("MachLouvres", count=7, pitch=.2, d=.12)

# ---- north inner wall: face z -28.0, u = world x, outward -z; ground floor 10.525 --------------------------------
N = Wall((0, 0, -28.0), (1, 0, 0), (0, 0, -1))
J = dict(floor=10.525, socle=11.125, w2head=14.225, w1head=14.805, cornice=15.365, soffit=15.71)
W1, W2 = (-8.31, -6.28), (4.10, 6.51)
AW = .22                      # architrave width
ENDS = (-11.10, 7.90)         # clear of the corner shafts at x -11.5 and 8.0
# socle: the floor course, weathered top, 1 cm into the architraves
for i, (u0, u1) in enumerate(((ENDS[0], W1[0] - AW + .01), (W1[1] + AW - .01, W2[0] - AW + .01), (W2[1] + AW - .01, ENDS[1]))):
    N.band(u0, u1, [(J["floor"] - .04, .12), (J["socle"] - .05, .12), (J["socle"], .06)])
    note(f"Socle_{i + 1}", x=(round(u0, 3), round(u1, 3)), y=(J["floor"], J["socle"]), d=.12)
# window architraves: jambs from the floor, a head that fills the course above the opening
for key, (a, b), head in (("W1", W1, "w1head"), ("W2", W2, "w2head")):
    top = J["cornice"] if key == "W1" else J["w1head"]
    N.upright(a - AW, a, .12, J["floor"] - .05, J[head] + .01, top=False, bottom=True)
    N.upright(b, b + AW, .12, J["floor"] - .05, J[head] + .01, top=False, bottom=True)
    N.band(a - AW - .04, b + AW + .04, [(J[head], .12), (J[head] + C, .14), (top - .04, .14), (top + .01, .16)],
           caps=True)
    note("Architrave_" + key, x=(a - AW, b + AW), head=(J[head], top), d=.14)
# cornice under the upper floor: the top course plus 1 cm into the soffit, cavetto-like stepped profile
N.band(ENDS[0], ENDS[1], [(J["cornice"], .10), (J["cornice"] + .05, .14), (J["cornice"] + .17, .14),
                          (J["cornice"] + .19, .21), (J["soffit"] + .01, .21)])
note("Cornice", y=(J["cornice"], J["soffit"]), d=.21)

bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
bpy.ops.wm.read_factory_settings(use_empty=True)
me = bpy.data.meshes.new("SM_PS_V2Tower_Interior"); bm.to_mesh(me); bm.free()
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
info["tris"] = sum(len(p.vertices) - 2 for p in me.polygons)
cs = [Vector((-v.co.x, v.co.z, -v.co.y)) for v in me.vertices]
info["unity_min"] = [round(min(c[i] for c in cs), 3) for i in range(3)]
info["unity_max"] = [round(max(c[i] for c in cs), 3) for i in range(3)]
bpy.context.view_layer.objects.active = ob; ob.select_set(True)
bpy.ops.wm.save_as_mainfile(filepath=str(HERE / "SanctuaryV2TowerInterior.blend"))
bpy.ops.export_scene.fbx(filepath=str(OUT), use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y',
                         apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True,
                         mesh_smooth_type='FACE', use_triangles=True, embed_textures=False, add_leaf_bones=False)
(HERE / "build_tower_interior_info.json").write_text(json.dumps(info, indent=1))
print("TOWER_INTERIOR", info["tris"], info["unity_min"], info["unity_max"])
