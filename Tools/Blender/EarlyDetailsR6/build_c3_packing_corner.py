"""NULL SPACE Early details R6, chapter 3 packing corner: FINAL (user approved graybox v2 on 2026-12-07, with two notes:
accepted as a near-field piece (small from 5 m, do not enlarge); the lower parcel is cream/ivory too, not kraft, because
kraft sat too close to the ochre floor).

Composition (same as graybox v2, build_c3_packing_proxy.py), everything lying flat against the north face of the
cupboard (Crates_X) in the corner by the east wall of Level_C3_T2_SelfFold / Room_X, bedding and parcels packed for a move:
  - a folded cotton quilt (navy, 56 x 42 x 15 cm): three soft folded layers, the rounded fold edges toward the room;
  - on it the larger parcel (38 x 27 x 12 cm), ivory paper #FBF5E4 tied in a cross with teal string #3E9E9A, end flaps
    folded under the string, a small square knot where the strings cross; turned 10 deg;
  - on top the small parcel (26 x 19 x 8 cm), cream paper #F3E6C4 with navy string and a flat bow knot, turned -12 deg.
The two parcels differ by paper tone (ivory vs cream), string colour (teal vs navy), size and knot.

Chapter 3 = ligne-claire comic: flat fills from the chapter-3 palette, no textures, no UV2, render-only (no colliders).
Quilt: welded, all smooth normals (soft). Parcels: 3 mm chamfer, every edge over 35 deg hard (crisp paper folds).
String = raised bands 3 mm proud of the paper, the second band of a cross 1.5 mm prouder still, end flaps 1.5 mm proud
(every parallel pair >= 1.5 mm apart: no z-fighting at the QA's 1 mm eps).

Frame: Blender x = room x, Blender y = room z (export as the proxy did); origin = room (2.43, 0, -1.66) on the floor;
cupboard north face at local y = -0.315, east wall inner face at local x = +0.57.
Run: /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup -P Tools/Blender/EarlyDetailsR6/build_c3_packing_corner.py
"""
from pathlib import Path
import json, math
import bpy, bmesh
from mathutils import Matrix, Vector

OUT = Path(__file__).resolve().parent / 'Production'; OUT.mkdir(exist_ok=True)
NAME = 'SM_EarlyR6_C3_PackingCorner'
TAG = 'M_EarlyR6_'
PALETTE = {'Navy': '27406F', 'Ivory': 'FBF5E4', 'Cream': 'F3E6C4', 'Teal': '3E9E9A'}
BUDGET = 1300


def lin(c): return c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4


def mat(k):
    m = bpy.data.materials.get(TAG + k)
    if m: return m
    m = bpy.data.materials.new(TAG + k)
    h = PALETTE[k]; m.diffuse_color = tuple(lin(int(h[i:i + 2], 16) / 255) for i in (0, 2, 4)) + (1,)
    n = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    n.inputs['Base Color'].default_value = m.diffuse_color; n.inputs['Roughness'].default_value = .85
    return m


def new_obj(name, verts, faces, key):
    me = bpy.data.meshes.new(name); me.from_pydata(verts, [], faces); me.update()
    me.materials.append(mat(key))
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    return o


def place(o, center, yaw):
    o.data.transform(Matrix.Translation(Vector(center)) @ Matrix.Rotation(math.radians(yaw), 4, 'Z'))


def shade(o, sharp_deg=None):
    """Weld, recalc outward, smooth every face; with sharp_deg, edges sharper than it stay hard."""
    bm = bmesh.new(); bm.from_mesh(o.data)
    bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    for e in bm.edges:
        e.smooth = sharp_deg is None or not (len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(sharp_deg))
    for f in bm.faces: f.smooth = True
    bm.to_mesh(o.data); bm.free()


# ------------------------------------------------------------------------------------------------ quilt
def rrect(a, b, r, n_corner):
    """Rounded-rectangle plan, half sizes a x b, corner radius r, n_corner points per corner (CCW)."""
    pts = []
    for cx, cy, a0 in ((a - r, b - r, 0), (-a + r, b - r, 90), (-a + r, -b + r, 180), (a - r, -b + r, 270)):
        for i in range(n_corner):
            t = math.radians(a0 + 90 * i / (n_corner - 1))
            pts.append((cx + r * math.cos(t), cy + r * math.sin(t)))
    return pts


def pillow(name, a, b, h, sag=0.0, front_bulge=0.0):
    """One folded quilt layer: rounded plan, edges rounded with radius ~ h/2 like a fold of padded cloth (widest at
    mid-height), a slightly domed top. front_bulge pushes the +y (room) side out a little: the fold edge is fuller."""
    plan = rrect(a, b, .032, 4)
    R = h / 2
    prof = [(-90, 0), (-55, 0), (-20, 0), (20, 0), (55, 0), (90, 0)]  # (deg, unused)
    v, f = [], []
    rings = []
    for deg, _ in prof:
        t = math.radians(deg)
        inset = R * (1 - math.cos(t)) * .72
        z = R + R * math.sin(t)
        ring = []
        for x, y in plan:
            fx = x * (1 - inset / a); fy = y * (1 - inset / b)
            if y > 0: fy += front_bulge * math.cos(t) * (y / b) ** 4
            ring.append(len(v)); v.append((fx, fy, z))
        rings.append(ring)
    n = len(plan)
    for r0, r1 in zip(rings, rings[1:]):
        for i in range(n):
            j = (i + 1) % n; f.append((r0[i], r0[j], r1[j], r1[i]))
    top = len(v); v.append((0, 0, h + sag)); bot = len(v); v.append((0, 0, 0))
    for i in range(n):
        j = (i + 1) % n
        f.append((rings[-1][i], rings[-1][j], top)); f.append((rings[0][j], rings[0][i], bot))
    return new_obj(name, v, f, 'Navy')


def quilt():
    objs = []
    # three layers, each a little smaller and shifted, stacked with 3 mm overlap (no coplanar contact faces)
    layers = ((.280, .210, .056, 0, 0, -2), (.272, .204, .048, -.011, .009, 0.5), (.268, .200, .052, .006, -.003, 2.5))
    z = 0
    for i, (a, b, h, dx, dy, yaw) in enumerate(layers):
        o = pillow(f'Quilt{i}', a, b, h, sag=.004, front_bulge=.008)
        place(o, (.26 + dx, -.085 + dy, z), yaw - 0)
        objs.append(o); z += h - .003
    return objs, z


# ------------------------------------------------------------------------------------------------ parcels
def box(name, size, key, ch=.003):
    """Paper parcel: box with a 3 mm chamfer on every edge (crisp after hard-edge shading)."""
    bpy.ops.mesh.primitive_cube_add(size=1); o = bpy.context.active_object; o.name = name
    o.scale = size; bpy.ops.object.transform_apply(scale=True)
    b = o.modifiers.new('b', 'BEVEL'); b.width = ch; b.segments = 1; b.limit_method = 'NONE'
    bpy.ops.object.modifier_apply(modifier='b')
    o.data.transform(Matrix.Translation((0, 0, size[2] / 2)))
    o.data.materials.append(mat(key))
    return o


def band(name, length, width, height, t, key, axis):
    """String loop around a parcel: a closed rectangular strip (outside faces + edges), t proud of the paper, as a box
    whose long faces sit t outside the parcel. axis 'x' = runs along x."""
    sx, sy = (length + 2 * t, width) if axis == 'x' else (width, length + 2 * t)
    bpy.ops.mesh.primitive_cube_add(size=1); o = bpy.context.active_object; o.name = name
    o.scale = (sx, sy, height + 2 * t); bpy.ops.object.transform_apply(scale=True)
    o.data.transform(Matrix.Translation((0, 0, height / 2)))
    o.data.materials.append(mat(key))
    return o


def end_flaps(name, size, key):
    """Wrapped-parcel end folds: on each short (x) end a thin triangular flap folded up over the end face, 1.5 mm proud."""
    sx, sy, sz = size; v, f = [], []
    for s in (-1, 1):
        x0 = s * (sx / 2 + .0015); x1 = s * (sx / 2)
        tri = [(-sy / 2 + .004, .0015), (sy / 2 - .004, .0015), (0, sz * .62)]
        a = [len(v) + i for i in range(3)]; v += [(x0, y, z) for y, z in tri]
        b = [len(v) + i for i in range(3)]; v += [(x1 - s * .0005, y, z) for y, z in tri]
        if s > 0: f += [tuple(a), tuple(b[::-1])]
        else: f += [tuple(a[::-1]), tuple(b)]
        for i in range(3):
            j = (i + 1) % 3
            f.append((a[i], b[i], b[j], a[j]) if s > 0 else (a[j], b[j], b[i], a[i]))
    return new_obj(name, v, f, key)


def flat_knot(name, key, bow):
    """Knot on top where the strings cross: a squashed rounded nub; with bow, two flat loops and two short tails."""
    objs = []
    bpy.ops.mesh.primitive_uv_sphere_add(segments=8, ring_count=4, radius=1)
    o = bpy.context.active_object; o.name = name + 'Nub'
    o.data.transform(Matrix.Diagonal((.011, .008, .0045, 1)))
    o.data.materials.append(mat(key)); objs.append(o)
    if bow:
        for s in (-1, 1):
            # flat loop: a thin ring lying on the paper, 4 cm long
            bpy.ops.mesh.primitive_torus_add(major_segments=10, minor_segments=3, major_radius=.016, minor_radius=.0028)
            l = bpy.context.active_object; l.name = f'{name}Loop{s}'
            l.data.transform(Matrix.Translation((s * .022, s * .004, -.003)) @ Matrix.Rotation(math.radians(8 * s), 4, 'Z')
                             @ Matrix.Diagonal((1.25, .62, .55, 1)))
            l.data.materials.append(mat(key)); objs.append(l)
            # tail: a short flat strip trailing from the knot
            bpy.ops.mesh.primitive_cube_add(size=1); tl = bpy.context.active_object; tl.name = f'{name}Tail{s}'
            tl.data.transform(Matrix.Translation((s * .009, -.018 if s > 0 else -.020, -.0035))
                              @ Matrix.Rotation(math.radians(-18 * s), 4, 'Z') @ Matrix.Diagonal((.0065, .03, .0024, 1)))
            tl.data.materials.append(mat(key)); objs.append(tl)
    return objs


def parcel(prefix, size, paper, string, center_xy, z0, yaw, bow, knot=True):
    sx, sy, sz = size
    t1, t2, w = .003, .0045, .007
    objs = [box(prefix + 'Paper', size, paper),
            band(prefix + 'BandA', sx, w, sz, t1, string, 'x'),
            band(prefix + 'BandB', sy, w, sz, t2, string, 'y'),
            end_flaps(prefix + 'Flaps', size, paper)]
    if knot:
        for o in flat_knot(prefix + 'Knot', string, bow):
            o.data.transform(Matrix.Translation((0, 0, sz + t2 + .0018))); objs.append(o)
    for o in objs: place(o, (center_xy[0], center_xy[1], z0), yaw)
    return objs


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    q, zq = quilt()
    for o in q: shade(o)
    zq -= .004                                              # lower parcel sinks 4 mm into the soft quilt top
    big = parcel('Big', (.38, .27, .12), 'Ivory', 'Teal', (.25, -.075), zq, 10, bow=False, knot=False)  # strings cross under the small parcel
    small = parcel('Small', (.26, .19, .08), 'Cream', 'Navy', (.23, -.09), zq + .12 + .004, -12, bow=True)
    for o in big + small: shade(o, 35)
    objs = q + big + small
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    o = bpy.context.active_object; o.name = o.data.name = NAME
    me = o.data
    # fixed slot order
    want = [TAG + k for k in ('Navy', 'Ivory', 'Cream', 'Teal')]
    remap = {i: want.index(m.name) for i, m in enumerate(me.materials)}
    idx = [remap[p.material_index] for p in me.polygons]
    me.materials.clear()
    for k in want: me.materials.append(bpy.data.materials[k])
    for p, i in zip(me.polygons, idx): p.material_index = i
    while me.uv_layers: me.uv_layers.remove(me.uv_layers[0])
    me.uv_layers.new(name='UV0')
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=.01); bpy.ops.object.mode_set(mode='OBJECT')
    me.update(); me.calc_loop_triangles(); tris = len(me.loop_triangles)
    lo = [min(v.co[i] for v in me.vertices) for i in range(3)]
    hi = [max(v.co[i] for v in me.vertices) for i in range(3)]
    assert abs(lo[2]) < 1e-5 and lo[1] > -.315 and hi[0] < .57 and tris <= BUDGET, (lo, hi, tris)
    bpy.context.scene.unit_settings.system = 'METRIC'
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT / (NAME + '.blend')), compress=True)
    bpy.ops.export_scene.fbx(filepath=str(OUT / (NAME + '.fbx')), use_selection=True, axis_forward='-Z', axis_up='Y',
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True,
                             use_triangles=True, mesh_smooth_type='FACE', add_leaf_bones=False, path_mode='STRIP',
                             embed_textures=False, bake_anim=False, object_types={'MESH'})
    rep = {'name': NAME, 'tris': tris, 'budget': BUDGET, 'size_m': [round(hi[i] - lo[i], 4) for i in range(3)],
           'min_m': [round(x, 4) for x in lo], 'max_m': [round(x, 4) for x in hi], 'slots': want}
    (OUT / 'BuildReport_C3_PackingCorner.json').write_text(json.dumps(rep, indent=2) + '\n')
    print('[r6 c3]', json.dumps(rep))


main()
