"""C6 雪乡小道具正式件（村落细节 R1 玄关包袱、R4 无门之间纸鹤）。从工作树根目录运行：
  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 \
      -P Tools/Blender/ch6/inn/build_village_finals_props.py [-- <out dir for QA FBX>]

产出 props/Genkan_FuroshikiBundle.blend、props/Nomon_PaperCranes.blend（每件一个网格对象，原点在底面中心，Z 向上，
-Y 为正面），QA 用 FBX 写到 <out dir>（缺省 Logs/c6-village-finals，不入库）。摆位写在 SnowInnDressing.json
（Room_HALL / Room_NOMON），随房间编译烘光，不走 ArtParts。只用 ipal 键，不发光、不写字、不加碰撞。

审阅意见（灰盒 → 正式件）：
- 包袱：灰盒顶上的结竖起来像提手，整体像蓝色茶壶。现在包体压扁成软垫形（高 13 cm），结压平成扁疙瘩，
  两只布耳顺着包面平躺、斜向两边，四个布角的折痕从结向四边散开，读成「布包起来的东西」。旁边一条折好的手巾。
- 纸鹤：一只站着的鹤（颈、尾、头折、翼上的中折）、一只停在菱形的半成品（一片翼瓣竖起）、一张压出折痕的备纸。
  灰靛 + 暖白纸，折面靠平直着色和烘光分面；不用 "paper" 键（它自发光）。
"""
import math
import random
import sys
from pathlib import Path

import bpy
from mathutils import Vector

ROOT = Path.cwd()
INN = ROOT / "Tools/Blender/ch6/inn"
sys.path.insert(0, str(INN))
import bmesh  # noqa: E402
import ipal  # noqa: E402

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
QA = Path(ARGS[0]) if ARGS else ROOT / "Logs/c6-village-finals"
QA.mkdir(parents=True, exist_ok=True)


def finish(name):
    """Join, merge duplicate palette materials, triangulate, asset UV. Unlike build_b1_props.finish there is no
    per-part growth: that adds 1-5 mm per side, which would make 1.5 mm paper a centimetre thick. Layers here are
    separated by explicit gaps instead (checked for coplanar overlaps by the asset QA)."""
    objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.convert(target="MESH")
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.ops.object.join()
    o = bpy.context.object
    o.name = o.data.name = name
    face_keys = [o.data.materials[f.material_index]["palette_key"] for f in o.data.polygons]
    keys = list(dict.fromkeys(face_keys))
    o.data.materials.clear()
    for k in keys:
        o.data.materials.append(bpy.data.materials[k])
    for f, k in zip(o.data.polygons, face_keys):
        f.material_index = keys.index(k)
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.00005)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    bmesh.ops.triangulate(bm, faces=list(bm.faces), quad_method="BEAUTY", ngon_method="BEAUTY")
    bm.to_mesh(o.data)
    bm.free()
    uv = o.data.uv_layers.active or o.data.uv_layers.new(name="AssetUV")
    n = math.ceil(math.sqrt(len(o.data.polygons)))
    for i, f in enumerate(o.data.polygons):
        for j, k in enumerate(f.loop_indices):
            a, b = ((.13, .13), (.87, .13), (.13, .87))[j]
            uv.data[k].uv = ((i % n + a) / n, (i // n + b) / n)
    return o


# ------------------------------------------------------------------------------------------------ primitives

def assign(o, key):
    assert key in ipal.HEX and ipal.emit(key) == 0, key
    m = bpy.data.materials.get(key) or bpy.data.materials.new(key)
    m["palette_key"] = key
    m.diffuse_color = (*ipal.linear(key), 1)
    o.data.materials.append(m)
    return o


def mesh(verts, faces, key, name="part"):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in verts], [], faces)
    me.validate()
    me.update()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    return assign(o, key)


def slab(top, key, t=.0015, normal=None):
    """Thin closed solid from a planar-ish polygon `top` (list of points, any winding): the opposite face is offset by
    t along -normal (default: the polygon's own normal, flipped to point up / outward). One sheet of paper or cloth."""
    pts = [Vector(p) for p in top]
    if normal is None:
        n = Vector((0, 0, 0))
        for i in range(len(pts)):
            a, b = pts[i], pts[(i + 1) % len(pts)]
            n += Vector(((a.y - b.y) * (a.z + b.z), (a.z - b.z) * (a.x + b.x), (a.x - b.x) * (a.y + b.y)))
        n.normalize()
    else:
        n = Vector(normal).normalized()
    k = len(pts)
    verts = pts + [p - n * t for p in pts]
    faces = [tuple(range(k)), tuple(range(2 * k - 1, k - 1, -1))]
    for i in range(k):
        j = (i + 1) % k
        faces.append((i, j, k + j, k + i))
    return mesh(verts, faces, key)


def folded(ring, tris, key, t=.0012, normal=None):
    """One closed sheet folded along interior diagonals: ring = boundary points in order, tris = top triangles (indices
    into ring; their shared edges are the fold lines). The underside is the ring offset by t along -normal (default:
    the mean of the facet normals), so a fold keeps one manifold sheet instead of two slabs touching at the crease."""
    pts = [Vector(p) for p in ring]
    if normal is None:
        n = Vector((0, 0, 0))
        for a, b, c in tris:
            n += (pts[b] - pts[a]).cross(pts[c] - pts[a]).normalized()
    else:
        n = Vector(normal)
    n.normalize()
    k = len(pts)
    faces = [tuple(f) for f in tris] + [(k + c, k + b, k + a) for a, b, c in tris]
    faces += [(i, (i + 1) % k, k + (i + 1) % k, k + i) for i in range(k)]
    return mesh(pts + [p - n * t for p in pts], faces, key)


def fan_slab(rim, height, key, t=.004, lift=.0, sub=3):
    """Cloth panel draped over a height field: rim = [(x, y)] polygon, every vertex lifted to height(x, y) + lift.
    Each rim edge is split into `sub` pieces and there is an inner ring half-way to the centroid, so the panel follows
    the dome closely: straight chords across a convex dome would dip under the body, and a face half buried in the
    body bakes almost black (first engine pass showed dark specks along the cloth edges). Bottom face t lower."""
    pts = []
    for i, a in enumerate(rim):
        b = rim[(i + 1) % len(rim)]
        pts += [(a[0] + (b[0] - a[0]) * f / sub, a[1] + (b[1] - a[1]) * f / sub) for f in range(sub)]
    cx = sum(p[0] for p in rim) / len(rim)
    cy = sum(p[1] for p in rim) / len(rim)
    lifted = lambda x, y: Vector((x, y, height(x, y) + lift))  # noqa: E731
    k = len(pts)
    top = [lifted(cx, cy)] + [lifted((cx + x) / 2, (cy + y) / 2) for x, y in pts] + [lifted(x, y) for x, y in pts]
    down = Vector((0, 0, t))
    verts = top + [v - down for v in top]
    n = len(top)
    faces = []
    for i in range(k):
        j = (i + 1) % k
        mi, mj, oi, oj = 1 + i, 1 + j, 1 + k + i, 1 + k + j
        for f in ((0, mi, mj), (mi, oi, oj), (mi, oj, mj)):
            faces.append(f)
            faces.append(tuple(n + v for v in reversed(f)))
        faces.append((oi, n + oi, n + oj, oj))
    return mesh(verts, faces, key)


# ------------------------------------------------------------------------------------------------ furoshiki bundle

A, B = .168, .134          # half extents of the bundle (x long, y deep): 34 x 27 cm
PROFILE = [(0.0, .84), (.018, .965), (.05, 1.0), (.082, .955), (.106, .80), (.122, .52), (.130, .0)]
TOP = PROFILE[-1][0]


def superr(x, y):
    return (abs(x / A) ** 4 + abs(y / B) ** 4) ** .25


def dome(x, y):
    """Height of the bundle's (unjittered) top surface at (x, y), on the descending part of the profile."""
    r = superr(x, y)
    top = PROFILE[2:]
    if r >= top[0][1]:
        return top[0][0]
    for (z0, s0), (z1, s1) in zip(top, top[1:]):
        if s1 <= r <= s0:
            return z0 + (z1 - z0) * (s0 - r) / (s0 - s1)
    return TOP


def bundle_body(rng, ox):
    segs = 20
    verts, faces = [], []
    for li, (z, s) in enumerate(PROFILE[:-1]):
        for i in range(segs):
            a = math.tau * (i + .5 * (li % 2)) / segs
            c, sn = math.cos(a), math.sin(a)
            k = (abs(c) ** 4 + abs(sn) ** 4) ** -.25           # superellipse radius along this ray (unit square-ish)
            j = 1 if 0 < li < 3 else 0             # soft sides; the top stays true so the cloth layers sit on it
            x = A * s * k * c + j * rng.uniform(-.004, .004)
            y = B * s * k * sn + j * rng.uniform(-.004, .004)
            verts.append((ox + x, y, z + (rng.uniform(-.003, .003) if 0 < li < 3 else 0)))
    n = len(PROFILE) - 1
    # rings are staggered by half a step: zig-zag triangles give soft cloth facets instead of a lathe's straight bands
    for li in range(n - 1):
        for i in range(segs):
            a, b = li * segs + i, li * segs + (i + 1) % segs
            c = (li + 1) * segs + i
            d = (li + 1) * segs + (i + 1) % segs
            if li % 2 == 0:
                faces += [(a, b, c), (b, d, c)]
            else:
                faces += [(a, b, d), (a, d, c)]
    verts.append((ox, 0, TOP))
    cap = len(verts) - 1
    last = (n - 1) * segs
    for i in range(segs):
        faces.append((last + i, last + (i + 1) % segs, cap))
    faces.append(tuple(reversed(range(segs))))
    return mesh(verts, faces, "indigo")


def furoshiki(rng):
    ox = -.06                                     # the bundle; the folded tenugui lies at +x
    h = lambda x, y: dome(x - ox, y)              # noqa: E731
    bundle_body(rng, ox)
    # Two tied corners: their cloth runs from the knot down to the short ends (x), widening to the full depth.
    for s in (-1, 1):
        rim = [(ox + s * .03, -.034), (ox + s * .03, .034), (ox + s * .128, .108), (ox + s * .150, .02),
               (ox + s * .148, -.05), (ox + s * .124, -.106)]
        fan_slab(rim if s > 0 else rim[::-1], h, "indigo_l", t=.005, lift=.0105)
    # The two folded-over corners: triangular flaps from the long sides, tips tucked under the knot.
    for s in (-1, 1):
        rim = [(ox - .10, s * .118), (ox + .095, s * .121), (ox + .012, s * .02)]
        fan_slab(rim, h, "indigo", t=.003, lift=.0045)
    # The knot: a flattened lump lying on the top, with the twist of a square knot across it.
    z0 = h(ox, 0)
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=1, location=(ox, 0, z0 + .014))
    o = bpy.context.object
    o.scale = (.058, .046, .022)
    o.rotation_euler.z = .35
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    for v in o.data.vertices:
        v.co += Vector((rng.uniform(-.003, .003), rng.uniform(-.003, .003), rng.uniform(-.002, .002)))
    assign(o, "indigo")
    wrap = [(ox - .016, -.040), (ox + .006, -.044), (ox + .020, .038), (ox - .002, .043)]
    fan_slab(wrap, lambda x, y: z0 + .025 + .015 * (1 - min(1, abs(y) / .05)), "indigo_l", t=.008, lift=0)
    # Two ears: leaf-shaped flaps lying flat across the top, pointing diagonally outward, a centre crease each.
    for ang, length, width in ((.62, .085, .044), (math.pi + .78, .078, .040)):
        u = Vector((math.cos(ang), math.sin(ang), 0))
        w = Vector((-u.y, u.x, 0))
        base = Vector((ox, 0, 0)) + u * .045
        tip = base + u * length + w * .012
        left = base + u * (length * .42) + w * (width / 2)
        right = base + u * (length * .48) - w * (width / 2)
        root_l, root_r = base + w * .016, base - w * .016
        hz = lambda p, extra=0.: Vector((p.x, p.y, h(p.x, p.y) + .009 + extra))  # noqa: E731
        ridge_root, ridge_tip = hz(base, .007), hz(tip, .010)
        # one closed sheet; the top is two flat facets meeting at the ridge, so the crease reads as a fold line
        ring = [hz(root_l, .002), hz(left, .001), ridge_tip, hz(right, .001), hz(root_r, .002), ridge_root]
        folded(ring, [(5, 0, 1), (5, 1, 2), (5, 2, 3), (5, 3, 4)], "indigo_l", t=.004, normal=(0, 0, 1))
    # Folded tenugui beside it: three layers, warm white with two indigo bands near each end.
    tx, ty, rz = .200, .01, -.22                  # one end tucked under the bundle
    c, s = math.cos(rz), math.sin(rz)

    def flat(x0, x1, y0, y1, z, key, t=.004):
        pts = [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]
        top = [(tx + x * c - y * s, ty + x * s + y * c, z) for x, y in pts]
        return slab(top, key, t=t, normal=(0, 0, 1))

    L, W = .135, .052
    flat(-L, L, -W, W, .0052, "scroll")              # bottom 1.2 mm up: not coplanar with the bundle base
    flat(-L + .004, L - .010, -W + .003, W - .004, .0100, "scroll", t=.0035)
    for x in (-L + .030, L - .042):
        flat(x, x + .018, -W + .002, W - .003, .0118, "indigo", t=.0010)


# ------------------------------------------------------------------------------------------------ paper cranes

def crane(ox, oy, yaw, key="clerestory", under="clerestory"):
    """One finished orizuru, ~14 cm long, 9 cm high, 12 cm wingspan (folded from a ~19 cm square)."""
    c, s = math.cos(yaw), math.sin(yaw)
    P = lambda x, y, z: Vector((ox + x * c - y * s, oy + x * s + y * c, z))  # noqa: E731
    # body: a closed diamond (two layers of paper over the bird base), crisp facets
    F, Bk, D, U = P(.036, 0, .030), P(-.036, 0, .030), P(0, 0, .002), P(0, 0, .047)
    Lb, Rb = P(0, .017, .028), P(0, -.017, .028)
    mesh([F, Bk, D, U, Lb, Rb],
         [(0, 4, 3), (0, 3, 5), (1, 3, 4), (1, 5, 3), (0, 2, 4), (0, 5, 2), (1, 4, 2), (1, 2, 5)], under)
    # neck and tail: narrow doubled points rising at ~60 degrees; the head folded forward-down at the neck tip
    for sgn, tipx, tipz in ((1, .072, .088), (-1, -.080, .082)):
        mx, mz = sgn * .024, .022                       # base mid on the body; a narrow point, not a sliver
        dx, dz = tipx - mx, tipz - mz
        k = .011 / math.hypot(dx, dz)
        base_lo, base_hi = P(mx + dz * k, 0, mz - dx * k), P(mx - dz * k, 0, mz + dx * k)
        tip = P(tipx, 0, tipz)
        slab([base_lo, base_hi, tip], key, t=.0035, normal=P(0, 1, 0) - P(0, 0, 0))
    hb, hh = P(.064, .0028, .078), P(.072, .0028, .088)          # the head is a separate layer beside the neck
    slab([hb, hh, P(.091, .0028, .076)], key, t=.002, normal=P(0, 1, 0) - P(0, 0, 0))
    # wings: each a triangle with a valley fold along its middle (two flat facets), raised and spread
    for side in (1, -1):
        rf, rb = P(.030, side * .004, .036), P(-.031, side * .004, .037)
        tip = P(-.008, side * .070, .054)
        mid = P(.000, side * .006, .033)
        folded([rf, tip, rb, mid], [(0, 1, 3), (3, 1, 2)], key, t=.0012)


def diamond(ox, oy, yaw, z0, key="clerestory"):
    """A bird base half-way: a flat kite (two layers, centre crease) with one petal flap standing up mid-fold."""
    c, s = math.cos(yaw), math.sin(yaw)
    P = lambda x, y, z: Vector((ox + x * c - y * s, oy + x * s + y * c, z0 + z))  # noqa: E731
    top, bot = (.072, 0), (-.064, 0)
    folded([P(*top, .0030), P(.004, .046, .0012), P(*bot, .0030), P(.004, -.046, .0012)], [(0, 1, 2), (0, 2, 3)],
           key, t=.0012, normal=(0, 0, 1))
    # second layer, slightly smaller, resting on the first (0.5-0.7 mm air): the centre crease reads as a ridge
    folded([P(.062, 0, .0047), P(.010, .038, .0031), P(-.050, 0, .0047), P(.010, -.038, .0031)], [(0, 1, 2), (0, 2, 3)],
           key, t=.0012, normal=(0, 0, 1))
    # the petal flap: hinged along the line from the kite's right wing to its centre, lifted ~55 degrees
    hinge_a, hinge_b = P(.010, -.036, .0040), P(.060, -.004, .0050)
    up = .036
    lifted = P(.022, .004, .0050 + up)
    slab([hinge_a, hinge_b, lifted], key, t=.0012)


def creased_sheet(ox, oy, yaw, key="scroll"):
    """A ~19 cm square sheet, unfolded again: diagonal + mid-line creases (mountain / valley), one corner curling."""
    c, s = math.cos(yaw), math.sin(yaw)
    half = .094
    P = lambda x, y, z: (ox + x * c - y * s, oy + x * s + y * c, z)  # noqa: E731
    centre = P(0, 0, .0045)
    corners = [P(half, half, .0050), P(-half, half, .0030), P(-half, -half, .0042), P(half * .93, -half * .93, .0140)]
    mids = [P(0, half, .0020), P(-half, 0, .0022), P(0, -half, .0020), P(half, 0, .0024)]
    # top ring: corner, mid, corner, mid ... counter-clockwise (corner 0 = +x+y)
    ring = [corners[0], mids[0], corners[1], mids[1], corners[2], mids[2], corners[3], mids[3]]
    t = .0016
    verts = [centre] + ring
    verts += [(v[0], v[1], max(v[2] - t, 0.0)) for v in verts]
    n = len(ring)
    faces = []
    for i in range(n):
        j = (i + 1) % n
        faces.append((0, 1 + i, 1 + j))
        faces.append((n + 1, n + 2 + j, n + 2 + i))
        faces.append((1 + i, n + 2 + i, n + 2 + j, 1 + j))
    return mesh(verts, faces, key)


def paper_cranes(rng):
    creased_sheet(-.035, .018, .30)
    diamond(-.050, .030, -.35, .0045)            # resting on the sheet, clear of it by a millimetre
    # warm crane, three-quarter to the room: neck, tail and both wings read from the door and the bench front
    crane(.150, -.035, .35, key="scroll", under="scroll")


# ------------------------------------------------------------------------------------------------ export

MODELS = {"Genkan_FuroshikiBundle": furoshiki, "Nomon_PaperCranes": paper_cranes}
BUDGET = {"Genkan_FuroshikiBundle": 1300, "Nomon_PaperCranes": 420}


def export(name):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    MODELS[name](random.Random(name))
    ob = finish(name)
    tris = len(ob.data.polygons)
    assert len(bpy.data.objects) == 1 and all(ipal.emit(m["palette_key"]) == 0 for m in ob.data.materials)
    assert 0 < tris <= BUDGET[name], (name, tris)
    bpy.ops.wm.save_as_mainfile(filepath=str(INN / f"props/{name}.blend"))
    bpy.ops.export_scene.fbx(filepath=str(QA / f"{name}.fbx"), use_selection=True, apply_unit_scale=True,
                             mesh_smooth_type="FACE", add_leaf_bones=False)
    lo = [round(min(v.co[k] for v in ob.data.vertices), 4) for k in range(3)]
    hi = [round(max(v.co[k] for v in ob.data.vertices), 4) for k in range(3)]
    print(f"BUILT {name}: {tris} tris, bounds {lo} .. {hi}, keys {[m['palette_key'] for m in ob.data.materials]}")


if __name__ == "__main__":
    for name in MODELS:
        export(name)
