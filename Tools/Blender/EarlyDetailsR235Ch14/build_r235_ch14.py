"""NULL SPACE Early details R2/R3/R5, final props for chapters 1 and 4 (placements approved by the user 2026-12-07,
Documentation/ArtBible/briefs/Early_Details_R235_Placement.md).

  ch1 (Art_v2, flat NullSpacePalette colour per slot, no textures):
    SM_EarlyR235_C1_WorkGloves   one ivory pair, peach sewn palm patch, soft slightly curled fingers   <= 900 tris
    SM_EarlyR235_C1_WateringCan  ~7 L garden can, long spout + rose, top handle                         <= 1200 tris
  ch4 (School_v1, colour map with grain / wear / chips / AO painted in + one constant smoothness per slot):
    SM_EarlyR235_C4_Abacus       1990s 13-rod student abacus 32 x 14.5 x 2.5 cm, 2+5 beads            <= 1100 tris
    SM_EarlyR235_C4_PencilCup    enamel mug 8 cm dia x 10 cm used as a pencil cup, 3 pencils + brush   <= 700 tris

Blender: metres, Z up; Unity position = footprint centre (cup: its axis), bottom on z = 0.
Run: /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup -P build_r235_ch14.py
Writes Production/<name>.{blend,fbx}, Production/Textures/*.png, Production/BuildReport.json.
"""
from pathlib import Path
import json, math, random
import bpy, bmesh
import numpy as np
from mathutils import Vector, Matrix

HERE = Path(__file__).resolve().parent
OUT = HERE / 'Production'; OUT.mkdir(exist_ok=True)
TEX = OUT / 'Textures'; TEX.mkdir(exist_ok=True)
TAG = 'M_EarlyR235_'
# NullSpacePalette (ch1 slots). The colours Unity uses come from the ArtParts row; these are the authored ones.
PAL = {'Ivory': 'F5F0E7', 'Peach': 'E9A08E', 'Salmon': 'F0B5A4', 'Navy': '20243A', 'NavyViolet': '2C2546'}
CAN_BODY = 'Salmon'   # switched after the in-engine comparison, see HANDOFF


def lin(c):
    return c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4


def mat(key, rough=.7, hexcol=None):
    m = bpy.data.materials.get(TAG + key)
    if m: return m
    m = bpy.data.materials.new(TAG + key)
    c = hexcol or PAL.get(key, 'FFFFFF')
    m.diffuse_color = tuple(lin(int(c[i:i + 2], 16) / 255) for i in (0, 2, 4)) + (1,)
    m.use_nodes = True
    n = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    n.inputs['Base Color'].default_value = m.diffuse_color
    n.inputs['Roughness'].default_value = rough
    return m


class Builder:
    """Accumulates verts / faces / per-loop UVs / material index, then makes one object."""
    def __init__(self, name):
        self.name = name; self.v = []; self.f = []; self.uv = []; self.mi = []; self.mats = []; self.sharp = set()

    def slot(self, m):
        if m not in self.mats: self.mats.append(m)
        return self.mats.index(m)

    def add_v(self, pts):
        s = len(self.v); self.v.extend(tuple(p) for p in pts); return list(range(s, len(self.v)))

    def face(self, ids, m, uvs=None):
        self.f.append(tuple(ids)); self.mi.append(self.slot(m))
        self.uv.append(tuple(uvs) if uvs else tuple((0, 0) for _ in ids))

    def build(self, smooth=True, auto_smooth_deg=None):
        me = bpy.data.meshes.new(self.name); me.from_pydata(self.v, [], self.f); me.update()
        for m in self.mats: me.materials.append(m)
        uvl = me.uv_layers.new(name='UV0')
        for p, uvs, mi in zip(me.polygons, self.uv, self.mi):
            p.material_index = mi; p.use_smooth = smooth
            for li, val in zip(p.loop_indices, uvs): uvl.data[li].uv = val
        o = bpy.data.objects.new(self.name, me); bpy.context.collection.objects.link(o)
        return o


def lathe(B, prof, segs, m, center=(0, 0, 0), uv=None, phase=0.0, mats=None):
    """prof: [(r, z)] bottom-up. r == 0 points become fans. uv(i_seg, j_prof) -> (u, v) or None.
    mats: optional per-band material list (len(prof) - 1)."""
    cx, cy, cz = center
    rings = []
    for r, z in prof:
        if r == 0: rings.append(B.add_v([(cx, cy, cz + z)]))
        else:
            rings.append(B.add_v([(cx + r * math.cos(phase + 2 * math.pi * i / segs),
                                   cy + r * math.sin(phase + 2 * math.pi * i / segs), cz + z) for i in range(segs)]))
    for j in range(len(prof) - 1):
        a, b = rings[j], rings[j + 1]; mm = mats[j] if mats else m
        for i in range(segs):
            k = (i + 1) % segs
            def U(ii, jj): return uv(ii, jj) if uv else (0, 0)
            if len(a) == 1:
                B.face((a[0], b[i], b[k]), mm, (U(i + .5, j), U(i, j + 1), U(i + 1, j + 1)))
            elif len(b) == 1:
                B.face((a[i], a[k], b[0]), mm, (U(i, j), U(i + 1, j), U(i + .5, j + 1)))
            else:
                B.face((a[i], a[k], b[k], b[i]), mm, (U(i, j), U(i + 1, j), U(i + 1, j + 1), U(i, j + 1)))
    return rings


def frames(path):
    """Parallel-transport frames along a polyline."""
    P = [Vector(p) for p in path]; T = []
    for i in range(len(P)):
        a = P[max(i - 1, 0)]; b = P[min(i + 1, len(P) - 1)]; T.append((b - a).normalized())
    ref = Vector((0, 0, 1)) if abs(T[0].z) < .9 else Vector((1, 0, 0))
    N = [(ref - T[0] * ref.dot(T[0])).normalized()]
    for i in range(1, len(P)):
        n = N[-1] - T[i] * N[-1].dot(T[i]); N.append(n.normalized())
    return P, T, N


def tube(B, path, radii, segs, m, cap0=False, cap1=False, squash=1.0, uv=None, twist=0.0):
    """Tube along path. radii per point (float or (rx, ry)); squash flattens along the binormal."""
    P, T, N = frames(path); rings = []
    for i, p in enumerate(P):
        r = radii[i]; rx, ry = (r, r * squash) if not isinstance(r, tuple) else r
        bn = T[i].cross(N[i])
        pts = []
        for s in range(segs):
            a = twist + 2 * math.pi * s / segs
            pts.append(p + N[i] * (rx * math.cos(a)) + bn * (ry * math.sin(a)))
        rings.append(B.add_v(pts))
    for j in range(len(P) - 1):
        a, b = rings[j], rings[j + 1]
        for s in range(segs):
            k = (s + 1) % segs
            U = (lambda ii, jj: uv(ii, jj)) if uv else (lambda ii, jj: (0, 0))
            B.face((a[s], a[k], b[k], b[s]), m, (U(s, j), U(s + 1, j), U(s + 1, j + 1), U(s, j + 1)))
    def capuv(j, order):   # small disc in the texture around the ring's first sample (no zero-area UV faces)
        u0, v0 = uv(0, j) if uv else (0, 0)
        return tuple((u0 + .004 * math.cos(2 * math.pi * s / segs), v0 + .004 * math.sin(2 * math.pi * s / segs)) for s in order)
    if cap0: B.face(tuple(reversed(rings[0])), m, capuv(0, list(reversed(range(segs)))))
    if cap1: B.face(tuple(rings[-1]), m, capuv(len(P) - 1, list(range(segs))))
    return rings


def finish(o, budget, origin='footprint'):
    me = o.data
    bm = bmesh.new(); bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    # Closed parts: let bmesh orient them. The gloves are open underneath (bench side removed) and were oriented
    # before the cut; re-guessing an open shell can turn it inside out (first engine pass rendered them dark).
    if not o.get('oriented'): bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    bm.to_mesh(me); bm.free()
    if o.get('oriented'):   # open shell: its upper faces must face up
        up = sum(p.normal.z * p.area for p in me.polygons if p.center.z > .015)
        assert up > 0, (o.name, 'normals point inward')
    lo = [min(v.co[i] for v in me.vertices) for i in range(3)]
    hi = [max(v.co[i] for v in me.vertices) for i in range(3)]
    piv = Vector(((lo[0] + hi[0]) * .5, (lo[1] + hi[1]) * .5, lo[2])) if origin == 'footprint' else Vector(origin)
    for v in me.vertices: v.co -= piv
    me.update(); me.calc_loop_triangles()
    tris = len(me.loop_triangles)
    assert tris <= budget, (o.name, tris, budget)
    assert min(p.area for p in me.polygons) > 1e-11, o.name
    return tris


# ---------------------------------------------------------------------------------------------- ch1 work gloves
def blob(name, centre, dims, rot=(0, 0, 0), seg=12, ring=8):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg, ring_count=ring, radius=1, location=centre)
    o = bpy.context.object; o.name = name; o.scale = dims; o.rotation_euler = rot
    return o


def join(objs):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if len(objs) > 1: bpy.ops.object.join()
    return bpy.context.object


def apply_mod(o, kind, **kw):
    bpy.context.view_layer.objects.active = o
    m = o.modifiers.new(kind, kind)
    for k, v in kw.items(): setattr(m, k, v)
    bpy.ops.object.modifier_apply(modifier=m.name)


def glove_shell(palm_up, seed):
    """One empty work glove lying on a bench, local frame: fingers +Y, thumb -X, bottom z = 0.
    palm_up: the fingers keep a little of the hand's curl and lift; palm down: knuckles arch, tips touch the bench."""
    rnd = random.Random(seed); parts = []
    th = .0108  # half thickness of the flattened, empty glove
    parts.append(blob('Palm', (0, .002, th), (.051, .054, th), seg=18, ring=8))
    parts.append(blob('Palm heel', (.003, -.036, th * .96), (.048, .034, th * .94), seg=16, ring=8))
    # Knit cuff: one soft flattened sleeve, a touch wider at the mouth, with a rolled hem.
    parts.append(blob('Cuff', (.002, -.086, th * .90), (.047, .044, th * .90), seg=18, ring=8))
    parts.append(blob('Cuff hem', (.002, -.122, th * .98), (.045, .013, th * .98), seg=18, ring=6))
    # Fingers: fat, short, bunched (they touch at the base and only part toward the tips), unequal and curled,
    # so the pair reads as cotton work gloves, not a hand and not comb teeth. (x, length, splay deg, radius)
    fingers = [(-.0335, .056, -7, .0118), (-.0112, .064, -1.5, .0121), (.0112, .060, 3.5, .0118), (.0330, .048, 9, .0110)]
    for bx, L, splay, r in fingers:
        a = math.radians(splay + rnd.uniform(-1.5, 1.5))
        n = 6
        for k in range(n + 1):
            t = k / n; d = t * L
            x = bx + math.sin(a) * d; y = .040 + d * math.cos(a)
            if palm_up: z = th * .9 + .013 * t ** 1.7           # fingertips lift off the bench (curl up)
            else: z = th * .9 + .005 * math.sin(math.pi * t) * (1 - t * .5) - .0015 * t  # knuckle arch, tips down
            rr = r * (1 - .14 * t ** 3)
            parts.append(blob('Finger', (x, y, max(z, rr * .74)), (rr, .0135, rr * .74), seg=12, ring=6))
    # Thumb: from the palm side, angled out and curling in toward the index finger.
    for k in range(6):
        t = k / 5; ang = math.radians(50 - 28 * t)
        x = -.042 - math.sin(ang) * .052 * t; y = -.012 + math.cos(ang) * .052 * t
        z = th * .95 + (.008 * t ** 1.5 if palm_up else .002 * math.sin(math.pi * t))
        rr = .0128 * (1 - .12 * t ** 3)
        parts.append(blob('Thumb', (x, y, max(z, rr * .78)), (rr, .014, rr * .78), seg=12, ring=6))
    o = join(parts)
    o.data.remesh_voxel_size = .0024
    bpy.ops.object.voxel_remesh()
    apply_mod(o, 'SMOOTH', factor=.7, iterations=12)
    for v in o.data.vertices:   # flat underside where the cloth sits on the bench
        if v.co.z < .0012: v.co.z = 0.0
    return o


def decimate_to(o, tris):
    # Orient while closed, cut away the hidden bench-side faces, then spend the whole budget on what is seen
    # (decimating first left a zig-zag outline along the cut).
    bm = bmesh.new(); bm.from_mesh(o.data)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if all(v.co.z < 1e-5 for v in f.verts)], context='FACES')
    bm.to_mesh(o.data); bm.free()
    o.data.calc_loop_triangles(); cur = len(o.data.loop_triangles)
    apply_mod(o, 'DECIMATE', ratio=min(1, tris / cur))


def place(o, ang, dx, dy, dz=0.0):
    o.matrix_world = Matrix.Translation((dx, dy, dz)) @ Matrix.Rotation(math.radians(ang), 4, 'Z')
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)


def drape(top, under):
    """Lift `top` over `under` (both world-applied) with a dilated + blurred height field, so the upper glove
    lies over the lower one's fingers like cloth instead of cutting into them."""
    res = .002; xs = np.arange(-.25, .25, res); ys = np.arange(-.25, .25, res)
    H = np.zeros((len(ys), len(xs)))
    dg = bpy.context.evaluated_depsgraph_get()
    for j, y in enumerate(ys):
        for i, x in enumerate(xs):
            hit, co, *_ = under.ray_cast(Vector((x, y, .2)), Vector((0, 0, -1)))
            if hit: H[j, i] = co.z
    # dilate 6 mm, then blur ~9 mm
    from numpy.lib.stride_tricks import sliding_window_view as sw
    k = 3; P = np.pad(H, k, mode='edge'); H = sw(P, (2 * k + 1, 2 * k + 1)).max(axis=(2, 3))
    g = np.exp(-np.linspace(-2, 2, 9) ** 2); g /= g.sum()
    for ax in (0, 1): H = np.apply_along_axis(lambda r: np.convolve(np.pad(r, 4, mode='edge'), g, 'valid'), ax, H)
    for v in top.data.vertices:
        i = int(round((v.co.x + .25) / res)); j = int(round((v.co.y + .25) / res))
        if 0 <= i < len(xs) and 0 <= j < len(ys):
            lift = H[j, i]
            # the underside of the upper glove follows the lower one; the top surface rides on it
            v.co.z += lift * (1.0 if lift > 0 else 0) - (.0006 if lift > 0 else 0)


def palm_patch(glove, frame, m):
    """Sewn leather palm patch: 2 mm raised appliqué, ray-cast ring by ring onto the glove (R4 rabbit method).
    frame = (cx, cy, angle) of the glove in the pair layout."""
    cx, cy, ang = frame; ca, sa = math.cos(ang), math.sin(ang)
    N = 18; rings = (.55, 1.0); hw, hh = .038, .041; ccy = -.003

    def project(fx, fy):
        # rounded rectangle (superellipse) in glove space
        lx = fx * hw; ly = ccy + fy * hh
        x = cx + lx * ca - ly * sa; y = cy + lx * sa + ly * ca
        hit, co, *_ = glove.ray_cast(Vector((x, y, .2)), Vector((0, 0, -1))); assert hit, 'patch off the glove'
        return Vector((x, y, co.z))
    def sup(t):
        c, s = math.cos(t), math.sin(t)
        return math.copysign(abs(c) ** .45, c), math.copysign(abs(s) ** .45, s)
    v = [project(0, 0) + Vector((0, 0, .0023))]
    for r in rings:
        for i in range(N):
            fx, fy = sup(2 * math.pi * i / N); v.append(project(r * fx, r * fy) + Vector((0, 0, .0023)))
    rim0 = 1 + N
    for i in range(N): v.append(v[rim0 + i] - Vector((0, 0, .0042)))
    bc = len(v); v.append(v[0] - Vector((0, 0, .0042)))
    f = []
    for i in range(N):
        j = (i + 1) % N
        f += [(0, 1 + i, 1 + j), (1 + i, rim0 + i, rim0 + j, 1 + j), (rim0 + i, rim0 + N + i, rim0 + N + j, rim0 + j),
              (bc, rim0 + N + j, rim0 + N + i)]
    me = bpy.data.meshes.new('Palm patch'); me.from_pydata([tuple(p) for p in v], [], f); me.update()
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces)); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new('Palm patch', me); bpy.context.collection.objects.link(o)
    me.materials.append(m)
    for p in me.polygons: p.use_smooth = True
    return o


def gloves():
    ivory = mat('Ivory', .85); peach = mat('Peach', .8)
    lower = glove_shell(True, 3); decimate_to(lower, 394)
    upper = glove_shell(False, 7); decimate_to(upper, 394)
    for o in (lower, upper):
        o.data.materials.clear(); o.data.materials.append(ivory)
    # Lower glove (left hand, palm up) a little turned; upper (right, back up) laid partly over its little finger.
    LOW = (-.045, .004, math.radians(-10)); UP = (.060, -.022, math.radians(17))
    place(lower, math.degrees(LOW[2]), LOW[0], LOW[1])
    place(upper, math.degrees(UP[2]), UP[0], UP[1])
    drape(upper, lower)
    patch = palm_patch(lower, LOW, peach)
    # The flattened undersides sit on the bench and are never seen; where the two gloves overlap they would be
    # coplanar (QA z-fighting). Drop every face lying in z = 0.
    for g in (lower, upper):
        bm = bmesh.new(); bm.from_mesh(g.data)
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))   # while still closed; finish() must not re-guess
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if all(v.co.z < 1e-5 for v in f.verts)], context='FACES')
        bm.to_mesh(g.data); bm.free()
    o = join([lower, upper, patch])
    o['oriented'] = True
    for p in o.data.polygons: p.use_smooth = True
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=.004); bpy.ops.object.mode_set(mode='OBJECT')
    o.data.uv_layers[0].name = 'UV0'
    return o


# ---------------------------------------------------------------------------------------------- ch1 watering can
def watering_can():
    body = mat(CAN_BODY, .5); handle = mat('Ivory', .55); dark = mat('Navy', .6)
    B = Builder('Can'); S = 24
    # Galvanised-style can ~7 L: 0.19 m dia x 0.25 m. Rolled foot and shoulder beads catch the light (Art_v2 bevels).
    prof = [(0, .003), (.082, .0), (.091, .003), (.0955, .010), (.0935, .018), (.0935, .200), (.0965, .207),
            (.0955, .215), (.084, .226), (.062, .236), (.050, .239), (.0505, .251), (.0545, .255), (.0505, .259),
            (.0455, .256), (.0445, .245), (0, .245)]
    mats = [body] * (len(prof) - 1)
    mats[0] = dark                      # base disc (rarely seen) and the dark well inside the filler
    mats[-1] = dark; mats[-2] = dark
    lathe(B, prof, S, body, mats=mats)
    # Spout: from low on the front of the body, rising at ~44 deg, tapering; the rose sits on its end.
    sp = [(.075, 0, .040), (.110, 0, .060), (.160, 0, .102), (.215, 0, .152), (.262, 0, .196), (.300, 0, .232)]
    tube(B, sp, [.019, .0175, .0150, .0128, .0110, .0098], 10, body)
    # Brace strap between body shoulder and spout (sheet strip, real cans have one).
    tube(B, [(.090, 0, .175), (.140, 0, .158), (.178, 0, .126)], [(.003, .011)] * 3, 6, body, cap0=False, cap1=False)
    # Rose: flared cone, rolled rim, dark perforated face; faces up and forward along the spout.
    d = (Vector(sp[-1]) - Vector(sp[-2])).normalized()
    rose_prof = [(.0095, -.006), (.0125, .004), (.026, .024), (.0305, .030), (.0290, .0345), (.0, .0325)]
    rb = Builder('tmp')
    lathe(rb, rose_prof, 12, body, mats=[body, body, body, handle, dark])
    R = Vector((0, 0, 1)).rotation_difference(d).to_matrix()
    base = Vector(sp[-1])
    off = len(B.v)
    B.v.extend(tuple(base + R @ Vector(p)) for p in rb.v)
    for f, uvs, mi in zip(rb.f, rb.uv, rb.mi):
        B.face(tuple(i + off for i in f), rb.mats[mi], uvs)
    # Top handle: a pressed strap arching front to back over the filler; small dark rivet lugs at its feet.
    hp = []
    for k in range(13):
        t = k / 12; x = .071 - .150 * t
        z = .222 + .120 * math.sin(math.pi * t) ** .8 + (.004 if 0 < k < 12 else 0)
        hp.append((x, 0, z))
    tube(B, hp, [(.0055, .0125)] * len(hp), 6, handle, cap0=True, cap1=True)
    for x, z in [(.072, .222), (-.079, .222)]:
        lathe(B, [(.0, .0), (.012, .0), (.0135, .005), (.0, .006)], 8, dark, center=(x, 0, z - .004))
    o = B.build(smooth=True)
    # Hard edges where real sheet metal folds: the rose rim and the foot / shoulder beads keep crisp highlights.
    bpy.context.view_layer.objects.active = o
    me = o.data
    bm = bmesh.new(); bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    for e in bm.edges:
        if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(52): e.smooth = False
    bm.to_mesh(me); bm.free()
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=.004); bpy.ops.object.mode_set(mode='OBJECT')
    return o


# ---------------------------------------------------------------------------------------------- ch4 textures
def save_png(name, rgb):
    h, w, _ = rgb.shape
    im = bpy.data.images.new(name, width=w, height=h, alpha=True)
    a = np.ones((h, w, 4), np.float32); a[:, :, :3] = np.clip(rgb, 0, 1)
    im.pixels.foreach_set(a.ravel()); im.file_format = 'PNG'; im.filepath_raw = str(TEX / (name + '.png')); im.save()
    return im


def srgb(h):
    return np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)])


def noise2(shape, scale, seed):
    """Smooth value noise in [0,1], tileable."""
    g = np.random.default_rng(seed).random((max(2, shape[0] // scale + 1), max(2, shape[1] // scale + 1)))
    g[-1, :] = g[0, :]; g[:, -1] = g[:, 0]
    yy = np.linspace(0, g.shape[0] - 1, shape[0], endpoint=False); xx = np.linspace(0, g.shape[1] - 1, shape[1], endpoint=False)
    y0 = np.floor(yy).astype(int); x0 = np.floor(xx).astype(int); fy = (yy - y0)[:, None]; fx = (xx - x0)[None, :]
    fy = fy * fy * (3 - 2 * fy); fx = fx * fx * (3 - 2 * fx)
    y1 = np.minimum(y0 + 1, g.shape[0] - 1); x1 = np.minimum(x0 + 1, g.shape[1] - 1)
    a = g[y0][:, x0]; b = g[y0][:, x1]; c = g[y1][:, x0]; d = g[y1][:, x1]
    return a * (1 - fx) * (1 - fy) + b * fx * (1 - fy) + c * (1 - fx) * fy + d * fx * fy


def wood(h, w, base, seed, ring=90.0, fibre=1.0, dark=.5):
    """Wood grain running along u (x). Returns sRGB float image."""
    v, u = np.mgrid[0:h, 0:w].astype(np.float64); u /= w; v /= h
    n1 = noise2((h, w), 24, seed); n2 = noise2((h, w), 6, seed + 1)
    field = v * ring + 3.2 * n1 + .35 * np.sin(u * 9 + seed)
    rings = (.5 + .5 * np.sin(field * 2 * np.pi)) ** 3
    fib = (np.random.default_rng(seed + 2).random((h, 1)) * np.ones((1, w)))
    fib = np.convolve(fib[:, 0], np.ones(3) / 3, 'same')[:, None] * np.ones((1, w))
    streak = noise2((h, w), 3, seed + 3)[:, :1] * np.ones((1, w))          # long dark pore streaks along the grain
    tone = -.24 * rings * dark - .09 * fibre * (fib - .5) + .06 * (n2 - .5) + .06 * (n1 - .5) - .07 * (streak > .7)
    col = base[None, None, :] * (1 + tone[:, :, None] * np.array([1.0, 1.08, 1.2]))
    return col


# Abacus atlas (1024): regions in UV [u0,v0,u1,v1]
AB = {'top': (0, 0, .5, .25), 'side': (0, .25, .5, .5), 'inner': (.5, 0, 1, .25), 'beamtop': (.5, .25, 1, .32),
      'beamside': (.5, .32, 1, .40), 'rod': (.5, .40, 1, .46), 'bead': (0, .5, 1, 1)}


def abacus_texture():
    W = 1024; img = np.zeros((W, W, 3))
    frame = srgb('5A3423'); beadc = srgb('4A2A1D'); bamboo = srgb('C9A86A')

    def reg(k):
        u0, v0, u1, v1 = AB[k]; return slice(int(v0 * W), int(v1 * W)), slice(int(u0 * W), int(u1 * W))
    # Frame top: lacquered dark wood, rubbed lighter along the middle and at the outer edge where hands hold it.
    ys, xs = reg('top'); h, w = ys.stop - ys.start, xs.stop - xs.start
    t = wood(h, w, frame, 11, ring=14)
    vv = np.linspace(0, 1, h)[:, None]
    rub = .13 * np.exp(-((vv - .5) / .22) ** 2) * (.6 + .4 * noise2((h, w), 40, 5))
    edge = .16 * (np.exp(-vv / .05) + np.exp(-(1 - vv) / .05)) * (.4 + .6 * noise2((h, w), 9, 6))
    img[ys, xs] = t * (1 + (rub + edge)[:, :, None] * np.array([1.0, .9, .75]))
    # Outer side: grain, darker toward the desk (contact AO), lighter worn top arris.
    ys, xs = reg('side'); h, w = ys.stop - ys.start, xs.stop - xs.start
    t = wood(h, w, frame * .93, 12, ring=10)
    vv = np.linspace(0, 1, h)[:, None]       # v = height on the part (0 desk .. 1 top)
    ao = .72 + .28 * np.clip(vv / .35, 0, 1)
    arr = .20 * np.exp(-(1 - vv) / .06) * (.5 + .5 * noise2((h, w), 7, 8))
    img[ys, xs] = t * ao[:, :, None] * (1 + arr[:, :, None])
    # Inner walls: in the shadow of the beads and rods.
    ys, xs = reg('inner'); h, w = ys.stop - ys.start, xs.stop - xs.start
    t = wood(h, w, frame * .82, 13, ring=10)
    vv = np.linspace(0, 1, h)[:, None]
    img[ys, xs] = t * (.55 + .35 * np.clip(vv / .6, 0, 1))[:, :, None]
    # Beam top: u = x along the abacus (-0.16..0.16), small inlaid bone dots over rods 4, 7 and 10 (unit marks).
    ys, xs = reg('beamtop'); h, w = ys.stop - ys.start, xs.stop - xs.start
    t = wood(h, w, frame * 1.05, 14, ring=4)
    uu = np.linspace(-.16, .16, w)[None, :]; vv = np.linspace(-1, 1, h)[:, None]
    for k in (3, 6, 9):
        x = ROD_X[k]; d = np.hypot((uu - x) / .0016, vv / .55)
        dot = np.clip(1.6 - d, 0, 1)
        t = t * (1 - dot[:, :, None]) + srgb('D9CDB0')[None, None, :] * dot[:, :, None] * (.9 + .1 * noise2((h, w), 3, k))[:, :, None]
    img[ys, xs] = t
    ys, xs = reg('beamside'); h, w = ys.stop - ys.start, xs.stop - xs.start
    vv = np.linspace(0, 1, h)[:, None]
    img[ys, xs] = wood(h, w, frame * .9, 15, ring=6) * (.78 + .22 * vv)[:, :, None]
    # Rods: bamboo, pale with faint fibres, darker where the beads rub.
    ys, xs = reg('rod'); h, w = ys.stop - ys.start, xs.stop - xs.start
    img[ys, xs] = wood(h, w, bamboo, 16, ring=30, fibre=2, dark=.3) * .92
    # Beads: v = 0 at the rod hole .. 1 at the equator; u = around. Polished dark wood with growth arcs, a worn
    # lighter equator where fingers flick them, AO at the hole.
    ys, xs = reg('bead'); h, w = ys.stop - ys.start, xs.stop - xs.start
    v, u = np.mgrid[0:h, 0:w].astype(np.float64); v /= h; u /= w
    n = noise2((h, w), 16, 21)
    arcs = (.5 + .5 * np.sin((v * 7 + 2.5 * n + .8 * np.sin(u * 12 * np.pi)) * 2 * np.pi)) ** 2
    tone = 1 - .16 * arcs + .10 * (noise2((h, w), 5, 22) - .5)
    hole = .45 + .55 * np.clip(v / .32, 0, 1)
    rim = 1 + .28 * np.exp(-(1 - v) / .07) * (.5 + .5 * noise2((h, w), 8, 23))
    img[ys, xs] = beadc[None, None, :] * (tone * hole * rim)[:, :, None]
    return save_png('T_EarlyR235_Abacus_Color', np.flipud(img))


ROD_X = []


def region_uv(k, a, b):
    u0, v0, u1, v1 = AB[k]; return (u0 + (u1 - u0) * a, 1 - (v0 + (v1 - v0) * b))


def abacus():
    woodm = mat('AbacusWood', .62); beadm = mat('AbacusBeads', .45)
    B = Builder('Abacus')
    L, Wd, H = .320, .145, .025          # outer size
    rw = .0115                            # rail width
    beam_y = Wd / 2 - rw - .034           # beam centre (upper deck = +y side, 2 beads)
    bw = .0085
    ROD_X.clear(); pitch = (L - 2 * rw) / 13
    for k in range(13): ROD_X.append(-L / 2 + rw + pitch * (k + .5))
    # Frame: one mitred ring, open underneath. Cross-section (outside -> inside), chamfered top arrises.
    c = .0022
    sec = [(0, 0), (0, H - c), (c, H), (rw - c, H), (rw, H - c), (rw, 0)]   # (inset from outer edge, z)
    def ring_pt(i, d):
        # corners of the frame rectangle, inset by d
        hx, hy = L / 2 - d, Wd / 2 - d
        return [(-hx, -hy), (hx, -hy), (hx, hy), (-hx, hy)][i]
    loops = [[(*ring_pt(i, d), z) for i in range(4)] for d, z in sec]
    ids = [B.add_v(l) for l in loops]
    for j in range(len(sec) - 1):
        for i in range(4):
            k = (i + 1) % 4
            q = (ids[j][i], ids[j][k], ids[j + 1][k], ids[j + 1][i])
            P = [Vector(B.v[x]) for x in q]
            nrm = (P[1] - P[0]).cross(P[3] - P[0]).normalized()
            along = 0 if i % 2 == 0 else 1     # sides 0,2 run along x; 1,3 along y
            # top faces: v = position across the rail; walls: v = height (AO toward the desk)
            uvs = []
            for x, p in zip(q, P):
                a = (p[along] + .17) / .34
                if abs(nrm.z) > .7:
                    dist_in = (L / 2 - abs(p[0])) if along == 1 else (Wd / 2 - abs(p[1]))
                    uvs.append(region_uv('top', a, min(max(dist_in / rw, 0), 1)))
                else:
                    uvs.append(region_uv('inner' if j >= 3 else 'side', a, p[2] / H))
            B.face(q, woodm, uvs)
    # Beam: chamfered bar across the inside, ends buried in the long rails.
    bx = L / 2 - rw + .002
    bsec = [(-bw / 2, .003), (-bw / 2, H - .0045 - c), (-bw / 2 + c, H - .0045), (bw / 2 - c, H - .0045), (bw / 2, H - .0045 - c), (bw / 2, .003), ]
    bl = [B.add_v([(-bx, beam_y + y, z), (bx, beam_y + y, z)]) for y, z in bsec]
    for j in range(len(bsec) - 1):
        q = (bl[j][0], bl[j][1], bl[j + 1][1], bl[j + 1][0])
        top = 2 <= j <= 2
        uvs = []
        for x in q:
            p = B.v[x]; a = (p[0] + .16) / .32
            if j == 2: uvs.append(region_uv('beamtop', a, (p[1] - beam_y + bw / 2) / bw))
            else: uvs.append(region_uv('beamside', a, (p[2]) / H))
        B.face(q, woodm, uvs)
    B.face((bl[-1][0], bl[-1][1], bl[0][1], bl[0][0]), woodm, [region_uv('beamside', 0, 0), region_uv('beamside', 1, 0), region_uv('beamside', 1, .1), region_uv('beamside', 0, .1)])
    # Rods (bamboo, triangular) through the beam, ends buried in the rails.
    zc = H * .52; rr = .0016; y0, y1 = -Wd / 2 + rw - .002, Wd / 2 - rw + .002
    for k, x in enumerate(ROD_X):
        pts = []
        for s in range(3):
            a = math.pi / 2 + 2 * math.pi * s / 3
            pts.append((x + rr * math.cos(a), zc + rr * math.sin(a)))
        ra = B.add_v([(px, y0, pz) for px, pz in pts]); rb_ = B.add_v([(px, y1, pz) for px, pz in pts])
        for s in range(3):
            t = (s + 1) % 3
            B.face((ra[s], ra[t], rb_[t], rb_[s]), woodm,
                   [region_uv('rod', .05 + .3 * s / 3 + k * .05, 0), region_uv('rod', .05 + .3 * (s + 1) / 3 + k * .05, 0),
                    region_uv('rod', .05 + .3 * (s + 1) / 3 + k * .05, 1), region_uv('rod', .05 + .3 * s / 3 + k * .05, 1)])
    # Beads: five-sided bicones (smooth shaded round, hard equator), 22 mm dia x 12.8 mm, almost touching across rods like a real abacus.
    R, hb = .0110, .0064
    lower_lo, lower_hi = -Wd / 2 + rw, beam_y - bw / 2         # lower deck along y
    upper_lo, upper_hi = beam_y + bw / 2, Wd / 2 - rw
    # Mid-sum: the number on the beam is 1 9 9 7 (rods 6-9), plus a carry half pushed on rod 10.
    digits = {6: 1, 7: 9, 8: 9, 9: 7}
    rng = random.Random(1997); equator_edges = []
    for k, x in enumerate(ROD_X):
        dgt = digits.get(k, 0)
        up_counted = 1 if dgt >= 5 else 0
        lo_counted = dgt % 5
        ys = []
        # lower deck: counted beads pushed up against the beam, the rest down against the bottom rail
        for n in range(5):
            if n < 5 - lo_counted: ys.append(lower_lo + hb + 2 * hb * n + rng.uniform(0, .0004))
            else: ys.append(lower_hi - hb - 2 * hb * (4 - n) - rng.uniform(0, .0004))
        if k == 10: ys[4] -= .006   # one bead caught half way
        for n in range(2):
            if n < up_counted: ys.append(upper_lo + hb + 2 * hb * n + .0002)
            else: ys.append(upper_hi - hb - 2 * hb * (1 - n) - .0002)
        for y in ys:
            ph = rng.uniform(0, 2 * math.pi); uo = rng.uniform(0, .8)
            ring = B.add_v([(x + R * math.cos(ph + 2 * math.pi * s / 5), y, zc + R * math.sin(ph + 2 * math.pi * s / 5)) for s in range(5)])
            ta = B.add_v([(x, y - hb, zc)])[0]; tb = B.add_v([(x, y + hb, zc)])[0]
            for s in range(5):
                t = (s + 1) % 5
                u0 = uo + .04 * s; u1 = uo + .04 * (s + 1); um = (u0 + u1) / 2
                B.face((ta, ring[t], ring[s]), beadm, [region_uv('bead', um, 0), region_uv('bead', u1, 1), region_uv('bead', u0, 1)])
                B.face((tb, ring[s], ring[t]), beadm, [region_uv('bead', um, 0), region_uv('bead', u0, 1), region_uv('bead', u1, 1)])
                equator_edges.append((ring[s], ring[t]))
    o = B.build(smooth=True)
    me = o.data
    eq = {tuple(sorted(e)) for e in equator_edges}
    for e in me.edges:
        if tuple(sorted(e.vertices)) in eq: e.use_edge_sharp = True
    # frame and beam are flat-shaded planes with chamfers: mark everything > 40 deg sharp
    bm = bmesh.new(); bm.from_mesh(me)
    for e in bm.edges:
        if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(40) and \
                all(f.material_index == 0 for f in e.link_faces): e.smooth = False
    bm.to_mesh(me); bm.free()
    for e in me.edges:
        if tuple(sorted(e.vertices)) in eq: e.use_edge_sharp = True
    hook_texture(woodm, abacus_texture())
    hook_texture(beadm, bpy.data.images['T_EarlyR235_Abacus_Color'])
    return o


def hook_texture(m, im):
    nt = m.node_tree; n = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = im; t.location = (-300, 200)
    im.filepath = '//Textures/' + Path(im.filepath_raw).name
    nt.links.new(t.outputs['Color'], n.inputs['Base Color'])


# ---------------------------------------------------------------------------------------------- ch4 pencil cup
CUP = {'enamel': (0, 0, 1, .62), 'handle': (0, .62, .5, .70), 'pencil': (0, .70, 1, 1)}
CUP_PROF = [(0, .0005), (.0335, .0), (.0378, .0012), (.0392, .0048), (.0398, .0950), (.0407, .0982),
            (.0406, .1012), (.0384, .1022), (.0366, .1000), (.0364, .0930), (.0352, .0080), (.0300, .0060), (0, .0060)]


def cup_v():
    """Arc-length parameter of each CUP_PROF point (0..1)."""
    d = [0.0]
    for (r0, z0), (r1, z1) in zip(CUP_PROF, CUP_PROF[1:]): d.append(d[-1] + math.hypot(r1 - r0, z1 - z0))
    return [x / d[-1] for x in d]


PENCILS = []   # filled by pencil_cup: (kind, row)


def cup_texture():
    W = 1024; img = np.zeros((W, W, 3))
    green = srgb('93B79E'); white = srgb('EEEAE0'); blue = srgb('24457E'); iron = srgb('1E2228'); rust = srgb('6B4A33')
    vprof = cup_v()
    # Enamel: u around (wraps), v = profile arc length. Rim band blue; outside mint green; inside white; chips black.
    v0, v1 = int(0), int(.62 * W)
    h = v1 - v0; v, u = np.mgrid[0:h, 0:W].astype(np.float64); v /= h; u /= W
    def between(a, b): return (v >= vprof[a]) & (v < vprof[b])
    col = np.zeros((h, W, 3)) + green
    col[v >= vprof[9]] = white                                     # inner wall and bottom
    rim = (v >= vprof[4] + .004) & (v < vprof[9] - .002)
    col[rim] = blue                                                # rolled blue rim, inside lip too
    col[v < vprof[2]] = blue * .9                                  # blue foot edge
    col[v < vprof[1]] = srgb('3A3E44')                             # bottom: bare-ish grey ground coat
    mott = .035 * (noise2((h, W), 18, 31) - .5) + .02 * (noise2((h, W), 4, 32) - .5)
    col *= (1 + mott)[:, :, None]
    # AO: inside darker toward the bottom; outside darker by the foot.
    inside = v >= vprof[9]
    depth = np.clip((v - vprof[9]) / (vprof[11] - vprof[9]), 0, 1)
    col[inside] *= (1 - .45 * depth[inside])[:, None]
    foot = (v >= vprof[2]) & (v < vprof[4])
    col[foot] *= (.80 + .20 * np.clip((v[foot] - vprof[2]) / .06, 0, 1))[:, None]
    # Chips: crowded on the rim, two knocks on the wall, one at the foot. Wrap-around distance in u.
    rng = np.random.default_rng(1993)
    chips = [(rng.uniform(0, 1), rng.uniform(vprof[5] - .01, vprof[8] + .01), rng.uniform(.006, .016)) for _ in range(9)]
    chips += [(.31, vprof[4] - .12, .011), (.78, vprof[4] - .30, .008), (.55, vprof[3] + .015, .009)]
    for cu, cv, r in chips:
        du = np.minimum(np.abs(u - cu), 1 - np.abs(u - cu)) * 2.2   # u spans ~0.25 m, v ~0.21 m: keep chips round
        n = noise2((h, W), 5, int(cu * 1000)) - .5
        d = np.hypot(du, v - cv) / r + .9 * n
        core = d < .75; ground = (d >= .75) & (d < 1.0); halo = (d >= 1.0) & (d < 1.45)
        col[core] = iron * (1 + .2 * n[core, None]) + .25 * (rust - iron) * np.clip(-n[core, None] * 3, 0, 1)
        col[ground] = srgb('4A5664') * (1 + .1 * n[ground, None])
        col[halo] *= .93
    img[v0:v1] = col
    # Handle: u along the handle, v across: blue edges, mint face, one chipped edge.
    hy0, hy1 = int(.62 * W), int(.70 * W); hx1 = int(.5 * W)
    hh = hy1 - hy0; v, u = np.mgrid[0:hh, 0:hx1].astype(np.float64); v /= hh; u /= hx1
    ac = np.abs(np.sin(v * np.pi))  # around the strap
    hc = np.where((ac < .5)[:, :, None], blue[None, None, :], green[None, None, :]) * (1 + .03 * (noise2((hh, hx1), 6, 41) - .5))[:, :, None]
    d = np.hypot((u - .5) / .05, (v - .15) / .25)
    hc[d < 1] = iron
    img[hy0:hy1, 0:hx1] = hc
    img[hy0:hy1, hx1:] = white
    # Pencil strips: each row = one item, u around (6 faces), v along its length (0 bottom .. 1 tip).
    rows = [('pencil', srgb('2E5A3E'), srgb('C9A25A')),   # dark green "Zhonghua"-like pencil with gold stripe
            ('pencil', srgb('D7A63A'), srgb('2A2422')),   # yellow pencil, black ferrule-less end band
            ('pencil', srgb('A23A30'), srgb('202020')),   # red pencil, worn short
            ('brush', srgb('C7A66C'), srgb('221C18'))]    # bamboo calligraphy brush, inked bristles
    py0 = int(.70 * W); ph = (W - py0) // len(rows)
    for i, (kind, body, acc) in enumerate(rows):
        y0 = py0 + i * ph; v, u = np.mgrid[0:ph, 0:W].astype(np.float64); v /= ph; u /= W
        # v here runs along the item: image x = length, image y = around
        L = u; A = v
        n = noise2((ph, W), 6, 50 + i)
        if kind == 'pencil':
            c = np.zeros((ph, W, 3)) + body
            facet = 1 + .06 * np.sign(np.sin(A * 6 * np.pi))       # hexagon facet light/dark
            c *= facet[:, :, None]
            c[(L > .02) & (L < .045)] = acc                             # stripe near the blunt end
            scallop = .80 + .02 * np.sin(A * 12 * np.pi)
            woodc = srgb('D8B07A') * (1 + .06 * (n - .5))[:, :, None]
            cone = L > scallop
            c[cone] = woodc[cone]
            c[L > .95] = srgb('3B3B3E')
            # use: dents and paint wear
            wear = (noise2((ph, W), 12, 60 + i) > .78) & (L < scallop)
            c[wear] = c[wear] * .85 + srgb('D8B07A') * .15
            c[L < .01] = srgb('D8B07A') * .8                            # sawn blunt end
        else:
            c = np.zeros((ph, W, 3)) + body * (1 + .08 * (n - .5))[:, :, None]
            nodes = (np.abs(((L * 4.3) % 1) - .5) < .012)
            c[nodes] = body * .72
            c[(L > .74) & (L < .80)] = body * .6                         # bound ferrule
            c[L > .80] = acc * (1 + .15 * (noise2((ph, W), 3, 70) - .5))[L > .80][:, None]
            c[L > .97] = srgb('120F0E')
        img[y0:y0 + ph] = c
    return save_png('T_EarlyR235_PencilCup_Color', np.flipud(img))


def cuv(k, a, b):
    u0, v0, u1, v1 = CUP[k]; return (u0 + (u1 - u0) * a, 1 - (v0 + (v1 - v0) * b))


def seg_dist(p1, q1, p2, q2):
    """Closest distance between segments."""
    best = 1e9
    for i in range(41):
        a = p1 + (q1 - p1) * (i / 40)
        d = q2 - p2; t = max(0, min(1, (a - p2).dot(d) / d.dot(d))); best = min(best, (a - (p2 + d * t)).length)
    return best


def pencil_cup():
    enam = mat('Enamel', .38); pen = mat('Pencils', .6)
    B = Builder('Cup'); S = 18
    vprof = cup_v()
    lathe(B, CUP_PROF, S, enam, uv=lambda i, j: cuv('enamel', i / S, vprof[j]))
    # Handle: a flat C strap on the side (mug used as a pencil cup), facing +x.
    hp = []
    for k in range(9):
        t = k / 8; a = math.pi * t
        hp.append((.0392 + .021 * math.sin(a) ** .85, 0, .080 - .050 * t + .004 * math.sin(2 * a)))
    hp[0] = (.0375, 0, .080); hp[-1] = (.0375, 0, .030)
    tube(B, hp, [(.0021, .0065)] * len(hp), 6, enam, uv=lambda s, j: cuv('handle', j / 8, s / 6))
    # Pencils + brush, leaning on the inner rim at different azimuths; checked to clear each other and the cup.
    r_in = .0364; z_bot = .0062; z_rim = .1040   # resting on the rolled lip
    items = [  # (row, azimuth of the rim contact (deg), bottom offset (deg from opposite), length, radius, kind)
        (0, 356, -60, .172, .0037, 'pencil'),   # layout from a clearance search (>= 6 mm between items)
        (1, 80, -38, .158, .0037, 'pencil'),
        (2, 174, -59, .118, .0037, 'pencil'),
        (3, 270, -51, .205, .0042, 'brush')]
    segs_ = []
    for row, az, boff, Lp, rp, kind in items:
        a = math.radians(az); ab = a + math.pi + math.radians(boff)
        top = Vector(((r_in - rp + .001) * math.cos(a), (r_in - rp + .001) * math.sin(a), z_rim))
        bot = Vector(((.034 - rp - .006) * math.cos(ab), (.034 - rp - .006) * math.sin(ab), z_bot + rp * .9))
        d = (top - bot).normalized(); end = bot + d * Lp
        segs_.append((bot, end, rp, kind, row, d))
    for i in range(len(segs_)):
        for j in range(i + 1, len(segs_)):
            sep = seg_dist(segs_[i][0], segs_[i][1], segs_[j][0], segs_[j][1])
            assert sep > segs_[i][2] + segs_[j][2] + .0004, ('items intersect', i, j, sep)
    for bot, end, rp, kind, row, d in segs_:
        rv = lambda s, t: cuv('pencil', t, (row + s / 6) / 4)
        if kind == 'pencil':
            cone_start = bot + (end - bot) * .80
            r0 = tube(B, [bot, cone_start], [rp, rp], 6, pen, cap0=True,
                      uv=lambda s, j: cuv('pencil', [0, .80][j], (row + s / 6) / 4))
            tip = B.add_v([tuple(end)])[0]
            for s in range(6):
                t = (s + 1) % 6
                B.face((r0[-1][s], r0[-1][t], tip), pen,
                       [cuv('pencil', .80, (row + s / 6) / 4), cuv('pencil', .80, (row + (s + 1) / 6) / 4), cuv('pencil', .995, (row + (s + .5) / 6) / 4)])
        else:
            # bamboo handle, bound ferrule, inked bristle bulb drawn to a point (bristles up)
            path = [bot + (end - bot) * t for t in (0, .74, .80, .86, .93, 1.0)]
            radii = [rp, rp, rp * 1.08, rp * 1.25, rp * .9, .0003]
            tv = [0, .74, .80, .86, .93, .999]
            tube(B, path, radii, 6, pen, cap0=True, uv=lambda s, j: cuv('pencil', tv[j], (row + s / 6) / 4))
    o = B.build(smooth=True)
    me = o.data
    bm = bmesh.new(); bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-7)
    for e in bm.edges:   # pencil facets + cone edge hard; the cup stays smooth
        if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(55): e.smooth = False
    bm.to_mesh(me); bm.free()
    im = cup_texture(); hook_texture(enam, im); hook_texture(pen, im)
    return o


# ---------------------------------------------------------------------------------------------- driver
def rebuild(name, fn, budget, origin='footprint'):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    o = fn(); o.name = o.data.name = name
    for x in list(bpy.context.scene.objects):
        if x != o: bpy.data.objects.remove(x)
    tris = finish(o, budget, origin)
    if 'UV0' not in o.data.uv_layers: o.data.uv_layers[0].name = 'UV0'
    while len(o.data.uv_layers) > 1: o.data.uv_layers.remove(o.data.uv_layers[1])
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.context.scene.unit_settings.system = 'METRIC'
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT / (name + '.blend')), compress=True)
    bpy.ops.export_scene.fbx(filepath=str(OUT / (name + '.fbx')), use_selection=True, axis_forward='-Z', axis_up='Y',
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True,
                             use_triangles=True, mesh_smooth_type='OFF', add_leaf_bones=False, path_mode='STRIP',
                             embed_textures=False, bake_anim=False)
    return {'dimensions_m': [round(x, 4) for x in o.dimensions], 'tris': tris, 'budget': budget,
            'slots': [m.name for m in o.data.materials], 'uv': [u.name for u in o.data.uv_layers]}


if __name__ == '__main__':
    import sys
    only = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    jobs = [('SM_EarlyR235_C1_WorkGloves', gloves, 900, 'footprint'),
            ('SM_EarlyR235_C1_WateringCan', watering_can, 1200, 'footprint'),
            ('SM_EarlyR235_C4_Abacus', abacus, 1100, 'footprint'),
            ('SM_EarlyR235_C4_PencilCup', pencil_cup, 700, (0, 0, 0))]
    rp = OUT / 'BuildReport.json'
    report = json.loads(rp.read_text()) if rp.exists() else {}
    for name, fn, cap, org in jobs:
        if only and not any(k in name for k in only): continue
        report[name] = rebuild(name, fn, cap, org)
        print('[r235]', name, report[name])
    rp.write_text(json.dumps(report, indent=2) + '\n')
