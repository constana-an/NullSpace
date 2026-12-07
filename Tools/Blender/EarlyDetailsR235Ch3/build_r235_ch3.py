"""NULL SPACE Early R2/R3 chapter-3 finals: hard glasses case (Room_V sill) and six-panel cap (Room_X cupboard top).

Headless:  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup -P Tools/Blender/EarlyDetailsR235Ch3/build_r235_ch3.py
Writes Production/<name>.blend + .fbx + BuildReport.json next to this file.

Chapter 3 = ligne-claire comic (Documentation/ArtBible/Chapter3_Comic_Direction.md): flat fills from the chapter-3
palette only, no textures, no UV2, smooth normals on every round form (hard edges only where the real object has a
crisp edge: shell rims, brim edge). Colours are set in Unity through ArtParts "colors" slots.

Blender is metres, Z up; the "front" of each part is +Y (exported as Unity local +Z), the origin is the centre of the
footprint on the support (lowest point z = 0).
"""
from pathlib import Path
import json, math
import bpy, bmesh
from mathutils import Vector, Matrix

OUT = Path(__file__).resolve().parent / 'Production'
OUT.mkdir(exist_ok=True)
TAG = 'M_EarlyR235_'
PALETTE = {'Navy': '27406F', 'Cream': 'F3E6C4', 'Ink': '1D1B20', 'Ochre': 'E3A94B'}


def linear(c):
    return c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4


def mat(k):
    m = bpy.data.materials.get(TAG + k)
    if m:
        return m
    m = bpy.data.materials.new(TAG + k)
    c = PALETTE[k]
    m.diffuse_color = tuple(linear(int(c[i:i + 2], 16) / 255) for i in (0, 2, 4)) + (1,)
    n = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    n.inputs['Base Color'].default_value = m.diffuse_color
    n.inputs['Roughness'].default_value = .8
    return m


class Mesh:
    """Tiny builder: verts, faces with a material key; every face smooth. Surfaces that must keep a crisp edge
    simply do not share vertices (the FBX then carries split normals there)."""

    def __init__(self):
        self.v, self.f, self.k = [], [], []

    def ring(self, pts):
        s = len(self.v)
        self.v.extend(tuple(p) for p in pts)
        return list(range(s, len(self.v)))

    def point(self, p):
        self.v.append(tuple(p))
        return len(self.v) - 1

    def band(self, a, b, key, closed=True):
        n = len(a)
        for i in range(n if closed else n - 1):
            j = (i + 1) % n
            self.f.append((a[i], a[j], b[j], b[i]))
            self.k.append(key)

    def fan(self, c, ring, key, flip=False):
        n = len(ring)
        for i in range(n):
            j = (i + 1) % n
            self.f.append((c, ring[j], ring[i]) if flip else (c, ring[i], ring[j]))
            self.k.append(key)

    def grid(self, rows, key):
        for r0, r1 in zip(rows, rows[1:]):
            self.band(r0, r1, key, closed=False)

    def build(self, name, keys):
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.v, [], self.f)
        me.update()
        for k in keys:
            me.materials.append(mat(k))
        for p, k in zip(me.polygons, self.k):
            p.material_index = keys.index(k)
            p.use_smooth = True
        o = bpy.data.objects.new(name, me)
        bpy.context.collection.objects.link(o)
        return o


def outward_normals_fixed(o, sharp_deg=48):
    """Weld the builder's coincident seams (every shell is closed), recalc normals outward per shell, then mark
    edges sharper than `sharp_deg` as hard: rims and the brim edge stay crisp, round forms stay smooth."""
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=1e-5)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    for e in bm.edges:
        e.smooth = not (len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(sharp_deg))
    for f in bm.faces:
        f.smooth = True
    bm.to_mesh(o.data)
    bm.free()


# ---------------------------------------------------------------------------------------------------------------
# 1. Hard-shell glasses case: real ~16 x 6 x 4 cm clamshell, here 17 x 6.4 x 4.2 cm (slightly enlarged to read on
#    the 3 m wide sill). Navy shell, cream flock lining, lid ajar about 34 deg toward the room, folded round
#    glasses inside (ink) with one temple tip draped over the front rim.
# ---------------------------------------------------------------------------------------------------------------
CA, CB = .085, .032          # half length (x), half width (y)
N_CASE = 24


def stadium(off, n=N_CASE, a=CA, b=CB):
    """Rounded-rectangle plan (superellipse, exponent 3.2) shrunk by a constant distance `off`."""
    pts = []
    e = 2 / 3.2
    for i in range(n):
        t = i * math.tau / n
        c, s = math.cos(t), math.sin(t)
        x = a * math.copysign(abs(c) ** e, c)
        y = b * math.copysign(abs(s) ** e, s)
        # derivative for the outward normal
        dx = -a * e * abs(c) ** (e - 1) * s if abs(c) > 1e-6 else -a * math.copysign(1, s)
        dy = b * e * abs(s) ** (e - 1) * c if abs(s) > 1e-6 else b * math.copysign(1, c)
        nx, ny = dy, -dx
        L = math.hypot(nx, ny) or 1
        pts.append((x - off * nx / L, y - off * ny / L))
    return pts


def at(plan, z):
    return [(x, y, z) for x, y in plan]


def glasses_case():
    H_TRAY, H_LID = .022, .020
    m = Mesh()
    # tray: rounded bottom, straight wall, flat navy rim, cream inner wall and floor
    bottom = m.ring(at(stadium(.007), .0))
    r2 = m.ring(at(stadium(0), .008))
    r3 = m.ring(at(stadium(0), H_TRAY))
    rim_in = m.ring(at(stadium(.0028), H_TRAY))
    m.fan(m.point((0, 0, 0)), bottom, 'Navy', flip=True)
    m.band(bottom, r2, 'Navy'); m.band(r2, r3, 'Navy'); m.band(r3, rim_in, 'Navy')
    li0 = m.ring(at(stadium(.0028), H_TRAY))      # lining starts on its own vertices: crisp rim edge
    li2 = m.ring(at(stadium(.0070), .0045))
    m.band(li0, li2, 'Cream')
    m.fan(m.point((0, 0, .0045)), li2, 'Cream')
    tray = m.build('Tray', ['Navy', 'Cream', 'Ink'])

    # lid (closed shape first): domed navy shell, cream underside, then hinged open about the back edge
    m = Mesh()
    l0 = m.ring(at(stadium(0), H_TRAY))
    l1 = m.ring(at(stadium(0), H_TRAY + .008))
    l2 = m.ring(at(stadium(.0035), H_TRAY + .0145))
    l3 = m.ring(at(stadium(.0105), H_TRAY + .0188))
    l4 = m.ring(at(stadium(.020), H_TRAY + H_LID))
    m.band(l1, l0, 'Navy'); m.band(l2, l1, 'Navy'); m.band(l3, l2, 'Navy'); m.band(l4, l3, 'Navy')
    m.fan(m.point((0, 0, H_TRAY + H_LID + .0004)), l4, 'Navy', flip=True)
    u0 = m.ring(at(stadium(.0028), H_TRAY))
    m.band(l0, u0, 'Navy')                        # lid rim face
    c0 = m.ring(at(stadium(.0028), H_TRAY))
    c1 = m.ring(at(stadium(.0065), H_TRAY + .011))
    m.band(c1, c0, 'Cream')
    m.fan(m.point((0, 0, H_TRAY + .0155)), c1, 'Cream', flip=True)
    lid = m.build('Lid', ['Navy', 'Cream', 'Ink'])
    hinge = Vector((0, -CB, H_TRAY))
    R = Matrix.Translation(hinge) @ Matrix.Rotation(math.radians(34), 4, 'X') @ Matrix.Translation(-hinge)
    lid.data.transform(R)
    # small navy hinge barrel joining lid and tray along the back
    bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=.0032, depth=.05, location=(0, -CB + .0006, H_TRAY),
                                        rotation=(0, math.pi / 2, 0))
    barrel = bpy.context.object
    barrel.data.materials.append(mat('Navy'))
    for p in barrel.data.polygons:
        p.use_smooth = True

    # folded round glasses lying in the tray: two ink rims, a bridge, one temple over the front rim
    parts = []
    for sx in (-1, 1):
        bpy.ops.mesh.primitive_torus_add(major_segments=12, minor_segments=4, major_radius=.0205,
                                         minor_radius=.0017, location=(sx * .0285, .001, .0062),
                                         rotation=(math.radians(-4 * sx), math.radians(7 * sx), 0))
        parts.append(bpy.context.object)
    bpy.ops.mesh.primitive_cylinder_add(vertices=6, radius=.0015, depth=.020, location=(0, .006, .0082),
                                        rotation=(0, math.pi / 2, 0))
    parts.append(bpy.context.object)
    # temple: hinge at the right rim, over the front rim, earpiece tip curled down outside the shell
    path = [Vector(p) for p in [(.050, -.004, .0065), (.058, .016, .012), (.061, .030, .0236),
                                (.063, .0355, .0232), (.0645, .0385, .0150)]]
    m = Mesh()
    rings = []
    for i, p in enumerate(path):
        d = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
        side = d.cross(Vector((0, 0, 1)))
        if side.length < 1e-4:
            side = Vector((1, 0, 0))
        side.normalize()
        up = side.cross(d).normalized()
        rings.append(m.ring([p + (side * math.cos(t) + up * math.sin(t)) * .0016
                             for t in (k * math.tau / 6 for k in range(6))]))
    for a, b in zip(rings, rings[1:]):
        m.band(a, b, 'Ink')
    m.fan(m.point(path[0] - (path[1] - path[0]).normalized() * .001), rings[0], 'Ink', flip=True)
    m.fan(m.point(path[-1] + (path[-1] - path[-2]).normalized() * .0012), rings[-1], 'Ink')
    temple = m.build('Temple', ['Navy', 'Cream', 'Ink'])
    for o in parts:
        o.data.materials.append(mat('Ink'))
        for p in o.data.polygons:
            p.use_smooth = True
    return [tray, lid, barrel, temple] + parts


# ---------------------------------------------------------------------------------------------------------------
# 2. Six-panel baseball cap: real crown ~18-19 cm across, brim ~7 cm. Here crown 19 x 20.5 cm, 10 cm tall, brim
#    enlarged to 10 cm deep / 20 cm wide and curved, so the beak reads in profile against the wall from 5 m.
#    Ochre crown, navy brim and button. It rests as a real cap does on a flat top: back of the headband and the
#    brim tip both touch, so the crown leans back a little and the beak slopes down.
# ---------------------------------------------------------------------------------------------------------------
RX, RY, HC = .094, .1025, .104
N_CAP = 24


def crown_pt(phi, h):
    """phi = 0 at the front (+Y); h in [0, 1] up the crown. A structured front (steep, taller panels), a flatter top
    whose high point sits forward, lower back: the side profile of a real cap, not a dome."""
    front = .5 + .5 * math.cos(phi)
    p = 2.2 + 1.4 * front
    r = (1 - h ** p) ** (1 / p) if h < 1 else 0
    # faint seam valleys between the six panels (seams at phi = 30 + 60k deg) so the toon step breaks a little
    seam = 1 - .02 * max(0, math.cos(3 * (phi - math.radians(30)))) ** 8 * (1 - h)
    r *= seam
    return Vector((RX * r * math.sin(phi), RY * r * math.cos(phi) + .008 * h * h,
                   HC * h * (.88 + .12 * front)))


CAP_SCALE = 1.2   # comic exaggeration: at 5 m a true-size cap on a 1.6 m top is a 6 px bun (first engine pass)


def cap():
    m = Mesh()
    hs = [0, .22, .45, .63, .78, .89, .96]
    rings = [m.ring([crown_pt(i * math.tau / N_CAP, h) for i in range(N_CAP)]) for h in hs]
    for a, b in zip(rings, rings[1:]):
        m.band(a, b, 'Ochre')
    top = m.point(crown_pt(0, 1) + Vector((0, 0, 0)))
    m.fan(top, rings[-1], 'Ochre')
    # headband opening closed by a flat inner disc set 6 mm up (never seen from eye height on a 1.6 m top)
    band = m.ring([crown_pt(i * math.tau / N_CAP, 0) * .93 + Vector((0, 0, .006)) for i in range(N_CAP)])
    m.band(band, rings[0], 'Ochre')
    m.fan(m.point((0, 0, .006)), band, 'Ochre', flip=True)
    crown = m.build('Crown', ['Ochre', 'Navy'])

    # brim: top, bottom and edge strip on separate vertices (crisp edge), smooth inside each surface
    m = Mesh()
    U, V_ = 13, 5
    PHI = math.radians(80)
    AX, BY = .100, .2025          # outer arc: half width, reach from the crown centre (brim depth 10 cm)
    T = .0034                     # half thickness (real ~5 mm, a touch thicker for the ink line)

    def mid(u, v):
        phi = u * PHI
        inner = crown_pt(phi, 0) * .985
        arc = Vector((AX * math.sin(u * math.pi / 2), BY * math.cos(u * math.pi / 2) * .985 + .003, 0))
        # the brim narrows to a sliver where it meets the crown sides (no flaps hanging past the headband)
        outer = inner.lerp(arc, 1 - .88 * abs(u) ** 3)
        p = inner.lerp(outer, v)
        p.z = (-.040 * v ** 1.5 - .009 * (u ** 2) * v) * (1 - .8 * abs(u) ** 3) + .002   # beak slopes, sides curl
        return p

    def normal(u, v):
        e = 1e-3
        du = mid(min(u + e, 1), v) - mid(max(u - e, -1), v)
        dv = mid(u, min(v + e, 1)) - mid(u, max(v - e, 0))
        n = du.cross(dv)
        if n.z < 0:
            n = -n
        return n.normalized()

    grid = [[(mid(-1 + 2 * i / (U - 1), j / (V_ - 1)), normal(-1 + 2 * i / (U - 1), j / (V_ - 1)))
             for i in range(U)] for j in range(V_)]
    top_rows = [m.ring([p + n * T for p, n in row]) for row in grid]
    bot_rows = [m.ring([p - n * T for p, n in row]) for row in grid]
    m.grid(top_rows, 'Navy')
    m.grid([r[::-1] for r in bot_rows], 'Navy')
    # edge strip around the outer arc and the two side ends (the inner edge is buried in the crown)
    edge_t = m.ring([p + n * T for p, n in grid[-1]])
    edge_b = m.ring([p - n * T for p, n in grid[-1]])
    m.band(edge_b, edge_t, 'Navy', closed=False)
    for col in (0, U - 1):
        st = m.ring([grid[j][col][0] + grid[j][col][1] * T for j in range(V_)])
        sb = m.ring([grid[j][col][0] - grid[j][col][1] * T for j in range(V_)])
        if col == 0:
            m.band(st, sb, 'Navy', closed=False)
        else:
            m.band(sb, st, 'Navy', closed=False)
    # inner edge (buried in the crown) closed too, so the brim is one watertight plate
    m.band(m.ring([p + n * T for p, n in grid[0]]), m.ring([p - n * T for p, n in grid[0]]), 'Navy', closed=False)
    brim = m.build('Brim', ['Ochre', 'Navy'])

    bpy.ops.mesh.primitive_uv_sphere_add(segments=8, ring_count=4, radius=.0135,
                                         location=crown_pt(0, 1) + Vector((0, 0, -.003)))
    button = bpy.context.object
    button.scale = (1, 1, .55)
    button.data.materials.append(mat('Navy'))
    for p in button.data.polygons:
        p.use_smooth = True
    for o in (crown, brim):
        o.data.transform(Matrix.Scale(CAP_SCALE, 4))
    button.location *= CAP_SCALE
    button.scale = (CAP_SCALE, CAP_SCALE, .55 * CAP_SCALE)
    return [crown, brim, button]


def rest_on_floor(o, back_dir=Vector((0, -1, 0))):
    """Tilt about X until the lowest back point and the brim tip both touch z = 0 (how a cap really lies)."""
    me = o.data
    best = None
    for k in range(-400, 401):
        a = math.radians(k * .05)
        R = Matrix.Rotation(a, 3, 'X')
        zs = [(R @ v.co) for v in me.vertices]
        back = min(p.z for p in zs if p.y < 0)
        front = min(p.z for p in zs if p.y > .15)
        if best is None or abs(back - front) < best[0]:
            best = (abs(back - front), a)
    me.transform(Matrix.Rotation(best[1], 4, 'X'))
    return math.degrees(best[1])


def join(objs, name):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.ops.object.join()
    o = bpy.context.object
    o.name = o.data.name = name
    return o


def finish(o, name, budget, slots, rest=False):
    tilt = rest_on_floor(o) if rest else 0
    me = o.data
    lo = [min(v.co[i] for v in me.vertices) for i in range(3)]
    hi = [max(v.co[i] for v in me.vertices) for i in range(3)]
    if rest:
        # crown centre (not the bbox) over the origin, lowest point on z = 0
        piv = Vector((0, 0, lo[2]))
    else:
        piv = Vector((0, 0, lo[2]))
    for v in me.vertices:
        v.co -= piv
    # material order fixed to the slot list (drop unused slots)
    used = {p.material_index for p in me.polygons}
    names = [me.materials[i].name for i in sorted(used)]
    assert sorted(names) == sorted(TAG + s for s in slots), names
    me.update()
    me.calc_loop_triangles()
    tris = len(me.loop_triangles)
    assert tris <= budget, (name, tris)
    assert len(me.uv_layers) <= 1
    while me.uv_layers:
        me.uv_layers.remove(me.uv_layers[0])
    me.uv_layers.new(name='UV0')      # one planar-ish UV set so importers / QA are happy; no textures read it
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=.01)
    bpy.ops.object.mode_set(mode='OBJECT')
    # drop empty material slots
    for i in reversed(range(len(me.materials))):
        if i not in used:
            o.active_material_index = i
            bpy.ops.object.material_slot_remove()
    bpy.context.scene.unit_settings.system = 'METRIC'
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT / (name + '.blend')), compress=True)
    bpy.ops.export_scene.fbx(filepath=str(OUT / (name + '.fbx')), use_selection=True, axis_forward='-Z', axis_up='Y',
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True,
                             use_triangles=True, mesh_smooth_type='FACE', add_leaf_bones=False, path_mode='STRIP',
                             embed_textures=False, bake_anim=False, object_types={'MESH'})
    lo = [min(v.co[i] for v in me.vertices) for i in range(3)]
    hi = [max(v.co[i] for v in me.vertices) for i in range(3)]
    return {'tris': tris, 'size_m': [round(hi[i] - lo[i], 4) for i in range(3)],
            'min_m': [round(x, 4) for x in lo], 'max_m': [round(x, 4) for x in hi],
            'slots': [m.name for m in me.materials], 'rest_tilt_deg': round(tilt, 2)}


def rebuild(name, fn, budget, slots, rest=False):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    objs = fn()
    o = join(objs, name)
    outward_normals_fixed(o)
    return finish(o, name, budget, slots, rest)


report = {
    'SM_EarlyR235_C3_GlassesCase': rebuild('SM_EarlyR235_C3_GlassesCase', glasses_case, 900, ['Navy', 'Cream', 'Ink']),
    'SM_EarlyR235_C3_Cap': rebuild('SM_EarlyR235_C3_Cap', cap, 900, ['Ochre', 'Navy'], rest=True),
}
(OUT / 'BuildReport.json').write_text(json.dumps(report, indent=2) + '\n')
print(json.dumps(report, indent=2))
