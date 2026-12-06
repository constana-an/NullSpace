"""C6-B2 第二幕支线「屋根裏」5 间（LOFT / EAVES / ATTIC / UPPER / NOOK）+ 无门之间的客房 GUESTD / GUESTE / 暗室 HIDE 的陈设。
从工作树根目录运行：
  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 -P Tools/Blender/ch6/inn/build_b2_props.py

产出 props/B2_*.blend（每件一个网格对象，原点在底面中心，Z 向上，-Y 为正面；墙挂件的背面在 y=0），
QA 用 FBX 放 props/qa/b2/（不入库），并重写 SnowInnDressing.json 里本任务 8 间房的段落（其他房间原样保留）、
碰撞提案 briefs/c6_b2_collision.json。所有颜色只用 ipal 键；不发光、不写字、没有障子 / 门 / 柜门样式，
没有 0.7–1.3 m 的方箱，地面上没有方托盘 / 垫框，没有灯、雪堆。

坡顶 B2_RoofSlope_*：屋根裏几间房的编译壳是平的格天井，这里用贴墙的斜板（下面带椽子、桁）做出低矮的坡顶；
斜板的位置避开门、舱口、雪斗的滑轮梁、拉绳、窗、编译器的磨砂高窗，也避开玩家能站上去的高台（站在台上头不碰板）。
"""
import bmesh
import bpy
import json
import math
import random
import sys
from pathlib import Path

ROOT = Path.cwd()
INN = ROOT / "Tools/Blender/ch6/inn"
sys.path.insert(0, str(INN))
import ipal  # noqa: E402

PROPS = INN / "props"
QA = PROPS / "qa/b2"
LOGS = ROOT / "Logs/c6-b2"
QA.mkdir(parents=True, exist_ok=True)
LOGS.mkdir(parents=True, exist_ok=True)
bpy.context.preferences.filepaths.save_version = 0
TAU = math.tau
SHEETS = {"B2_EavesBoards"}          # open floor sheets: quads authored facing +Z, no growth, no normal recalc


# ------------------------------------------------------------------------------------------------ primitives

def assign(o, key):
    m = bpy.data.materials.get(key) or bpy.data.materials.new(key)
    m["palette_key"] = key
    m.diffuse_color = (*ipal.linear(key), 1)
    o.data.materials.append(m)
    return o


def box(x, y, z, w, d, h, key, bevel=.006, rz=0.0, ry=0.0, rx=0.0):
    """Centre (x, y, z); size w (x) d (y) h (z); chamfered edges catch light."""
    bpy.ops.mesh.primitive_cube_add(size=1, location=(x, y, z))
    o = bpy.context.object
    o.dimensions = w, d, h
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if bevel:
        m = o.modifiers.new("chamfer", "BEVEL")
        m.width = min(bevel, min(w, d, h) * .2)
        m.segments = 1
        bpy.ops.object.modifier_apply(modifier=m.name)
    o.rotation_euler = (rx, ry, rz)
    return assign(o, key)


def cyl(x, y, z, r, h, key, segs=12, axis="Z", cap=None, r2=None):
    if r2 is None:
        bpy.ops.mesh.primitive_cylinder_add(vertices=segs, radius=r, depth=h, location=(x, y, z))
    else:
        bpy.ops.mesh.primitive_cone_add(vertices=segs, radius1=r, radius2=r2, depth=h, location=(x, y, z))
    o = bpy.context.object
    assign(o, key)
    if cap:
        assign(o, cap)
        for f in o.data.polygons:
            if abs(f.normal.z) > .9:
                f.material_index = 1
    if axis == "X":
        o.rotation_euler.y = math.pi / 2
    elif axis == "Y":
        o.rotation_euler.x = math.pi / 2
    return o


def lathe(x, y, z, profile, key, segs=12, cap_top=None, cap_bottom=True):
    me = bpy.data.meshes.new("lathe")
    verts, faces = [], []
    n = len(profile)
    for (r, h) in profile:
        for i in range(segs):
            a = TAU * i / segs
            verts.append((x + r * math.cos(a), y + r * math.sin(a), z + h))
    for j in range(n - 1):
        for i in range(segs):
            a, b = j * segs + i, j * segs + (i + 1) % segs
            faces.append((a, b, b + segs, a + segs))
    faces.append(tuple(range((n - 1) * segs, n * segs)))
    if cap_bottom:
        faces.append(tuple(reversed(range(segs))))
    me.from_pydata(verts, [], faces)
    me.update()
    o = bpy.data.objects.new("lathe", me)
    bpy.context.collection.objects.link(o)
    assign(o, key)
    if cap_top:
        assign(o, cap_top)
        o.data.polygons[len(faces) - (2 if cap_bottom else 1)].material_index = 1
    return o


def prism(points_yz, x0, x1, key):
    """A closed prism: polygon in the (y, z) plane extruded from x0 to x1 (gable caps, wedges)."""
    me = bpy.data.meshes.new("prism")
    n = len(points_yz)
    verts = [(x0, y, z) for (y, z) in points_yz] + [(x1, y, z) for (y, z) in points_yz]
    faces = [tuple(reversed(range(n))), tuple(range(n, 2 * n))]
    for i in range(n):
        j = (i + 1) % n
        faces.append((i, j, j + n, i + n))
    me.from_pydata(verts, [], faces)
    me.update()
    o = bpy.data.objects.new("prism", me)
    bpy.context.collection.objects.link(o)
    return assign(o, key)


def obox(c, axes, size, key):
    """Oriented box: centre c, three orthonormal axes (u, v, n), sizes along them; no bevel."""
    me = bpy.data.meshes.new("obox")
    verts = []
    for sx in (-1, 1):
        for sy in (-1, 1):
            for sz in (-1, 1):
                verts.append(tuple(c[k] + sx * axes[0][k] * size[0] / 2 + sy * axes[1][k] * size[1] / 2
                                   + sz * axes[2][k] * size[2] / 2 for k in range(3)))
    faces = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
    me.from_pydata(verts, [], faces)
    me.update()
    o = bpy.data.objects.new("obox", me)
    bpy.context.collection.objects.link(o)
    return assign(o, key)


def barrel(x, y, z, r, h, key="wood_l", hoop="bamboo", lid="wood_m", segs=12, bulge=.08):
    prof = [(r * .92, 0), (r, h * .3), (r * (1 + bulge * .5), h * .5), (r, h * .7), (r * .94, h)]
    lathe(x, y, z, prof, key, segs, cap_top=lid)
    for t in ((.16, .78) if h < .4 else (.14, .5, .84)):
        rr = r * (1 + bulge * .5 * (1 - abs(t - .5) * 2)) + .008
        cyl(x, y, z + h * t, rr, .035, hoop, segs)


def bundle(x, y, z, w, d, h, key, knot="scroll"):
    """Furoshiki-wrapped bundle: a soft rounded block with the knot on top (never square-edged)."""
    box(x, y, z + h / 2, w, d, h, key, bevel=min(w, d, h) * .3)
    box(x, y, z + h + .02, w * .3, d * .45, .05, key, bevel=.012)
    box(x - w * .12, y, z + h + .035, w * .14, d * .25, .04, knot if knot else key, bevel=.008, rz=.5)


def finish(name):
    objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.convert(target="MESH")
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if name not in SHEETS:
        # Parts that only touch or share a plane: grow every part by its own small margin (1.1-5.5 mm) so coplanar faces
        # never coincide and resting parts overlap instead of floating. Parts standing on z = 0 keep their bottom there.
        for i, o in enumerate(objs):
            vs = o.data.vertices
            lo = [min(v.co[k] for v in vs) for k in range(3)]
            hi = [max(v.co[k] for v in vs) for k in range(3)]
            dl = .0011 * (1 + i % 5)
            for v in vs:
                for k in range(3):
                    size = max(hi[k] - lo[k], 1e-4)
                    anchor = lo[k] if (k == 2 and abs(lo[k]) < .0015) else (lo[k] + hi[k]) / 2
                    grow = (2 * dl if anchor != lo[k] else dl) / size
                    v.co[k] = anchor + (v.co[k] - anchor) * (1 + grow)
    bpy.ops.object.join()
    o = bpy.context.object
    o.name = name
    o.data.name = name
    bpy.context.scene.cursor.location = (0, 0, 0)
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    face_keys = [o.data.materials[f.material_index]["palette_key"] for f in o.data.polygons]
    keys = list(dict.fromkeys(face_keys))
    o.data.materials.clear()
    for k in keys:
        o.data.materials.append(bpy.data.materials[k])
    for f, k in zip(o.data.polygons, face_keys):
        f.material_index = keys.index(k)
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.0002)
    if name not in SHEETS:
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        wall_piece = name == "B2_ShelfFace" or max(v.co.y for v in bm.verts) < .008  # backs grow up to 5.5 mm; shelf barrels sink into the Block
        floor_piece = not name.startswith("B2_RoofSlope")
        hidden = [f for f in bm.faces
                  if (wall_piece and f.normal.y > .999 and all(abs(v.co.y) < .008 for v in f.verts))
                  or (floor_piece and f.normal.z < -.999 and all(abs(v.co.z) < .002 for v in f.verts))]
        bmesh.ops.delete(bm, geom=hidden, context="FACES")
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


# ------------------------------------------------------------------------------------------------ models

def roof_slope(length, depth, drop, caps=(False, False)):
    """Low pitched roof board against a wall (屋根裏の勾配天井): runs along X (length), back at y = 0, rises toward -Y.
    Origin = the board's TOP surface at the wall; the top surface reaches z = drop at y = -depth (place it at
    y = H - drop - 0.01 so it stops just under the ceiling). Underside: board seams, rafters every 0.9 m, a wall plate
    (keta) at the foot; caps = gable boards closing the triangle at the -X / +X end when the run stops mid-wall."""
    L, t = length, .035
    th = math.atan2(drop, depth)
    span = math.hypot(depth, drop)
    u = (1.0, 0.0, 0.0)
    v = (0.0, -math.cos(th), math.sin(th))          # down-slope ... up-slope (wall -> ceiling)
    n = (0.0, math.sin(th), math.cos(th))           # top-surface normal (toward the hidden corner)
    mid = (0.0, -depth / 2, drop / 2)
    c = tuple(mid[k] - n[k] * t / 2 for k in range(3))
    obox(c, (u, v, n), (L, span, t), "coffer")
    # board seams (thin dark slats under the board, running up the slope)
    k = max(2, round(L / .26))
    for i in range(1, k):
        x = -L / 2 + i * L / k
        cc = tuple(mid[j] - n[j] * (t + .003) + u[j] * (x + .019) for j in range(3))
        obox(cc, (u, v, n), (.014, span - .04, .006), "wood_m")
    # rafters (taruki) every ~0.9 m
    r = max(2, round(L / .9))
    for i in range(r + 1):
        x = -L / 2 + .06 + i * (L - .12) / r
        cc = tuple(mid[j] - n[j] * (t + .041) + u[j] * x for j in range(3))
        obox(cc, (u, v, n), (.075, span - .03, .1), "wood")
    # wall plate under the foot, and a purlin halfway up
    box(0, -.081, -t - .09, L - .012, .16, .16, "wood", .008)
    pm = (0.0, -depth * .55, drop * .55)
    cc = tuple(pm[j] - n[j] * (t + .16) for j in range(3))
    obox(cc, (u, v, n), (L - .006, .12, .14), "wood_m")
    for s, on in zip((-1, 1), caps):
        if on:
            x = s * L / 2
            prism([(0.0, -t - .17), (-depth - .02, drop + .002), (0.0, drop + .002)],
                  x - .015, x + .015, "wood_m")


def attic_shelf(rng):
    """Tall shallow open shelf of stored household things (高而浅格架; no back panel, no doors): 1.4 x 0.42, top 1.8."""
    w, d, h = 1.4, .42, 1.8
    for x in (-w / 2 + .03, w / 2 - .03):
        for y in (-d / 2 + .03, d / 2 - .03):
            box(x, y, h / 2, .055, .055, h, "wood", .007)
    tiers = (.08, .5, .92, 1.34, 1.76)
    for z in tiers:
        box(0, 0, z, w - .02, d - .02, .03, "wood_l", .006)
        box(0, -d / 2 + .02, z - .03, w - .08, .025, .05, "wood_m", .004)
    for z in (.3, 1.13):                                    # side rails (open sides)
        for x in (-w / 2 + .03, w / 2 - .03):
            box(x, 0, z, .03, d - .06, .03, "wood_m", .004)
    box(0, d / 2 - .02, .71, w - .06, .025, .03, "wood_m", .004)     # back stretchers only
    box(0, d / 2 - .02, 1.55, w - .06, .025, .03, "wood_m", .004)
    # tier 1: two lidded wicker hampers (small, < 0.5 m) and a pickling crock
    for x, ww in ((-.42, .44), (.1, .38)):
        box(x, .02, .095 + .14, ww, .32, .28, "wood_l", .01)
        box(x, .02, .095 + .29, ww + .02, .34, .04, "wood", .008)
        box(x, -.145, .095 + .14, ww * .7, .012, .02, "wood", .002)
    lathe(.5, 0, .095, [(.1, 0), (.14, .1), (.14, .22), (.1, .3), (.07, .3)], "stone_d", 10, cap_top="wood_m")
    # tier 2: rolled scrolls and stacked lacquer boxes
    for i in range(5):
        cyl(-.45 + i * .07, .0, .52 + .045, .04, .34, "scroll" if i % 2 else "wood_l", 8, axis="Y")
    for j in range(3):
        box(.25, .02, .515 + .05 + j * .09, .3 - j * .03, .26 - j * .02, .085, ("navy", "black", "navy")[j], .008)
    bundle(.52, .0, .515, .2, .24, .16, "indigo_l")
    # tier 3: furoshiki bundles and folded cloth
    bundle(-.4, .02, .935, .4, .3, .22, "indigo")
    bundle(.05, .02, .935, .32, .28, .18, "scroll", knot="indigo")
    for j, k in enumerate(("indigo_l", "scroll", "indigo", "wood_l")):
        box(.45, .0, .95 + j * .04, .32, .26, .038, k, .006)
    # tier 4: baskets and a rolled mat
    for x, r in ((-.45, .13), (-.15, .11)):
        lathe(x, 0, 1.355, [(r * .8, 0), (r, .14), (r * 1.05, .18)], "bamboo", 10, cap_top="bamboo", cap_bottom=True)
    cyl(.3, 0, 1.355 + .09, .085, .62, "tatami", 10, axis="X")
    for x in (.08, .52):
        cyl(x, 0, 1.355 + .09, .09, .03, "bark", 10, axis="X")
    # top: a long bundle of rolled bedding
    cyl(-.1, .0, 1.775 + .11, .1, 1.0, "indigo", 10, axis="X")
    for x in (-.45, .25):
        cyl(x, 0, 1.775 + .11, .108, .03, "wood_l", 10, axis="X")


def ikou(rng, robe="indigo", child=False):
    """衣桁 garment rack with a padded robe thrown over it: two footed uprights, top rail with turned-up ends.
    1.5 x 0.42 x 1.75 (child: 1.1 wide, 1.25 high)."""
    w, h = (1.1, 1.25) if child else (1.5, 1.75)
    for x in (-w / 2 + .05, w / 2 - .05):
        box(x, 0, .035, .08, .42, .07, "wood", .01)                  # sled feet
        box(x, 0, h / 2, .055, .055, h - .02, "wood", .007)
    box(0, 0, h - .03, w + .16, .07, .06, "wood", .01)               # kasagi
    for s in (-1, 1):
        box(s * (w / 2 + .1), 0, h + .0, .08, .076, .05, "wood", .008, ry=s * .35)
    box(0, 0, h * .62, w - .09, .045, .04, "wood_m", .006)
    box(0, 0, .22, w - .09, .04, .035, "wood_m", .006)
    # the robe: back panel hanging off the rail, sleeves out to the sides, a pale collar, a sash over the lower rail
    rw = w * .62
    box(0, -.05, h - .03 - (h * .62) / 2, rw, .05, h * .62, robe, .012, rx=.06)
    box(0, .05, h - .03 - (h * .4) / 2, rw * .9, .04, h * .4, robe, .012, rx=-.08)
    for s in (-1, 1):
        box(s * (rw / 2 + w * .14), -.035, h - .03 - h * .16, w * .28, .045, h * .3, robe, .012, ry=s * .05)
    box(0, -.072, h - .05, rw * .5, .03, .06, "scroll", .006)
    box(0, -.06, h - .03 - h * .5, rw + .02, .05, .1, "wood_l" if robe != "wood_l" else "indigo", .006, rx=.06)


def tsuzura(rng):
    """Two woven travel trunks (つづら), the upper one smaller, a furoshiki bundle on top: 0.6 x 0.42, top 0.78.
    Under 0.7 m on every side: not the chapter's pushable box."""
    box(0, 0, .17, .6, .42, .34, "wood_l", .015)
    box(0, 0, .335, .62, .44, .05, "wood", .012)
    for x in (-.2, .2):
        box(x, 0, .17, .035, .43, .345, "wood", .004)
    box(.03, .0, .34 + .13, .5, .36, .26, "wood_l", .015, rz=.06)
    box(.03, .0, .34 + .255, .52, .38, .045, "wood", .012, rz=.06)
    box(.03, -.0, .34 + .13, .51, .04, .262, "wood", .004, rz=.06)
    bundle(-.05, .0, .62, .3, .24, .13, "indigo", knot="scroll")


def bedding_bundle(rng):
    """Rolled futons tied with straw rope lying against the wall: two below, one on top; 1.0 x 0.5, top 0.62."""
    def spun(o, a):                     # turn a cylinder about its own (X) axis
        o.rotation_mode = "ZYX"
        o.rotation_euler.z = a

    def roll(x, y, z, r, L, key, segs, spin):
        spun(cyl(x, y, z, r, L, key, segs, axis="X"), spin)
        for s in (-1, 1):
            spun(cyl(x + s * (L / 2 + .004), y, z, r * .55, .02, "scroll" if key != "scroll" else "indigo_l", segs - 2,
                     axis="X"), spin)
        for t in (-.3 + spin * .1, .31 - spin * .08):
            spun(cyl(x + t * L, y, z, r + .008, .03, "wood_l", segs, axis="X"), spin + .1)
    roll(0, -.125, .19, .18, .95, "indigo", 12, 0.0)
    roll(.03, .125, .191, .176, .92, "scroll", 11, .2)
    roll(-.02, 0, .19 + .3, .16, .88, "indigo_l", 10, .4)


def umbrella_stand(rng):
    """Cedar tub stand of closed indigo janome umbrellas and a straw hat on top of one: dia 0.4, top 1.2."""
    barrel(0, 0, 0, .18, .42, "wood_l", "bamboo", "wood_m", segs=12)
    for i, (dx, dy, key) in enumerate(((-.065, .03, "indigo"), (.065, -.025, "indigo_l"), (0, .075, "indigo"))):
        L = 1.0 - i * .05
        cyl(dx, dy, .3 + (L - .2) / 2, .055 - i * .004, L - .2, key, 8, r2=.03)
        cyl(dx, dy, .3 + L - .2 + .09, .012, .2, "wood_l", 6)
    o = cyl(.065, -.025, 1.12, .2, .1, "tatami", 12, r2=.02)                # sugegasa hung on one handle
    o.rotation_euler = (.1, .06, 0)


def toko_corner(rng):
    """Guest-room tokonoma for a room without a level Toko block: a low dais against the wall (0.12 high, with a
    tatami inset), the tokobashira post at its open end, a hanging scroll (abstract ink mountain, no writing) and a vase
    with a pine sprig. Back at y = 0: 1.6 x 0.62; post 2.35."""
    w, d = 1.6, .62
    box(0, -d / 2, .06, w, d, .12, "wood_l", .008)
    box(0, -d / 2, .122, w - .1, d - .1, .01, "tatami", .002)
    box(0, -d + .013, .062, w + .004, .034, .124, "wood", .004)        # toko-gamachi front edge
    box(-w / 2 - .06, -d + .06, 1.175, .12, .12, 2.35, "bark", .01)    # post
    box(.07, -d + .06, 2.32, w + .26, .1, .1, "wood", .008)            # otoshigake: from the post to the side wall
    # scroll: paper, mounting, rollers, and an abstract ink mountain (no characters)
    box(.1, -.012, 1.33, .64, .012, 1.72, "wood_l", .002)
    box(.1, -.02, 1.31, .52, .012, 1.34, "scroll", .002)
    for z in (.47, 2.19):
        cyl(.1, -.025, z, .02, .7, "wood", 8, axis="X")
    for (x0, x1, z0, z1), yf in zip(((-.1, .16, 1.0, 1.32), (.06, .3, 1.0, 1.24), (-.16, -.02, 1.0, 1.14)),
                                    (-.032, -.040, -.048)):
        # each ink mountain a thin prism set into the paper, its face at its own depth (overlapping peaks never z-fight)
        me = bpy.data.meshes.new("ink")
        pts = [(x0, yf, z0), (x1, yf, z0), ((x0 + x1) / 2, yf, z1)]
        me.from_pydata(pts + [(x, -.022, z) for x, _, z in pts], [],
                       [(0, 1, 2), (5, 4, 3), (0, 3, 4, 1), (1, 4, 5, 2), (2, 5, 3, 0)])
        o = bpy.data.objects.new("ink", me)
        bpy.context.collection.objects.link(o)
        assign(o, "ink")
    # vase + pine sprig on the dais
    lathe(.55, -.3, .125, [(.05, 0), (.08, .08), (.07, .2), (.035, .28), (.045, .31)], "navy", 10)
    box(.55, -.3, .125 + .5, .018, .018, .4, "bark", .003)
    box(.62, -.3, .125 + .62, .16, .016, .016, "bark", .003)
    for (dx, dz, r) in ((0, .7, .1), (.14, .66, .08), (-.05, .55, .07)):
        cyl(.55 + dx, -.3, .125 + dz, r, r * .7, "needle", 6, r2=0)
    # incense box on the dais (small, lacquer)
    box(-.35, -.32, .125 + .04, .18, .12, .08, "black", .008)


def hanging_shelf(rng):
    """吊棚: a short wall shelf on two brackets with bowls, a small lacquer box and folded cloth.
    Back at y = 0, bottom of the brackets at z = 0, 1.0 wide, 0.28 deep, top about 0.52."""
    w, d = 1.0, .28
    box(0, -d / 2, .2, w, d, .03, "wood_l", .006)
    box(0, -.012, .2, w + .04, .024, .1, "wood", .004)
    for x in (-.38, .38):
        box(x, -.017, .1, .04, .03, .2, "wood", .004)
        prism([(-.021, .02), (-.021, .19), (-d + .03, .19)], x - .012, x + .012, "wood")
    for i, x in enumerate((-.34, -.2)):
        lathe(x, -.14, .215, [(.04, 0), (.07, .03), (.075, .06)], "stone_l" if i else "ash", 10, cap_bottom=True)
    lathe(-.27, -.14, .28, [(.035, 0), (.065, .03), (.07, .055)], "stone_l", 10)
    box(.06, -.14, .215 + .05, .22, .16, .1, "black", .008)
    box(.06, -.14, .215 + .1, .232, .172, .02, "navy", .006)
    for j, k in enumerate(("indigo", "scroll", "indigo_l")):
        box(.33 + j * .006, -.14, .228 + j * .028, .22 - j * .01, .18 - j * .008, .03, k, .006)


def blank_plaque(rng):
    """扁額 framed blank board, hung leaning a little forward on two cords (no writing). Back at y = 0, bottom z = 0,
    1.5 x 0.46."""
    w, h, tilt = 1.5, .46, .1
    def lean(x, y, z):                                  # rotate about the top edge (y = 0, z = h)
        dz = z - h
        return (x, y * math.cos(tilt) - dz * math.sin(tilt), h + y * math.sin(tilt) + dz * math.cos(tilt))
    c = lean(0, -.045, h / 2)
    ax = ((1, 0, 0), (0, math.cos(tilt), math.sin(tilt)), (0, -math.sin(tilt), math.cos(tilt)))
    obox(c, ax, (w, .04, h), "wood")
    obox(lean(0, -.068, h / 2), ax, (w - .12, .012, h - .12), "wood_l")
    for x in (-.5, .5):
        box(x, -.02, h + .1, .012, .012, .2, "bark", .001)
        box(x, -.01, h + .2, .03, .02, .03, "brass", .003)


def low_desk(rng):
    """文机: a low writing desk with turned-down ends; 0.9 x 0.38, top 0.32."""
    w, d, h = .9, .38, .32
    box(0, 0, h - .015, w, d, .03, "wood_l", .006)
    for s in (-1, 1):
        box(s * (w / 2 - .03), 0, (h - .03) / 2, .03, d - .04, h - .03, "wood", .005)
        box(s * (w / 2 - .03), 0, .02, .05, d + .04, .04, "wood", .006)
        box(s * (w / 2 + .005), 0, h - .015, .02, d + .008, .052, "wood", .004)


def snow_tools(rng):
    """Roof-snow tools on a wall rack (雪下ろし道具): a long rake, two wooden shovels, a straw hat and a rope coil.
    Back at y = 0, bottom z = 0, 1.4 wide, top 1.85."""
    w = 1.4
    for x in (-w / 2 + .04, w / 2 - .04):
        box(x, -.03, .92, .06, .06, 1.84, "wood", .007)
    box(0, -.05, 1.62, w, .05, .08, "wood_l", .006)
    box(0, -.05, .55, w, .04, .06, "wood_m", .006)
    for x in (-.45, -.1, .25, .5):
        cyl(x, -.1, 1.64, .016, .12, "wood_m", 6, axis="Y")
    # long-handled roof rake: handle leaning, blade at the bottom
    box(-.45, -.15, .95, .035, .035, 1.8, "wood_l", .005, ry=.04)
    box(-.48, -.17, .1, .5, .03, .18, "wood_m", .006)
    # two wooden snow shovels (kosuki) leaning, blades down
    for i, x in enumerate((-.1, .2)):
        box(x, -.16 - i * .03, .85, .04, .03, 1.1, "wood_l", .004, ry=-.05 + i * .1)
        box(x, -.17 - i * .03, .23, .3, .025, .42, "hinoki_d" if i else "hinoki", .008, rx=-.08)
        box(x, -.16 - i * .03, 1.37, .14, .04, .03, "wood_l", .004)
    # straw hat on a peg, a coil of rope below it
    o = cyl(.5, -.16, 1.45, .22, .1, "tatami", 12, r2=.02)
    o.rotation_euler.x = math.pi / 2 - .25
    for k, r in enumerate((.15, .12, .09)):
        bpy.ops.mesh.primitive_torus_add(major_segments=12, minor_segments=4, major_radius=r, minor_radius=.022,
                                         location=(.48, -.09 - k * .01, .95))
        o = bpy.context.object
        o.rotation_euler.x = math.pi / 2
        assign(o, "wood_l")
    # straw boots on the floor under the rack
    for x in (.38, .58):
        box(x, -.14, .13, .14, .26, .26, "tatami", .03)
        box(x, -.14, .27, .12, .2, .04, "wood_l", .01)


def eaves_boards(rng):
    """Matte timber floor sheet for Room_EAVES (6 x 6): the compiler falls back to tatami round a floor hatch; this
    sheet (3.4 mm above it) gives the two-tone working boards of the other rooms, with a hole for the hatch and
    collector (centre (0, -1), +-1.27). Local +Y = room north."""
    W = D = 6.0
    hole = (-1.27, 1.27, -1.0 - 1.27, -1.0 + 1.27)
    me = bpy.data.meshes.new("boards")
    verts, faces, keys = [], [], []

    def quad(x0, x1, y0, y1, z, key):
        i = len(verts)
        verts.extend([(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)])
        faces.append((i, i + 1, i + 2, i + 3))
        keys.append(key)

    def cut(x0, x1, y0, y1):
        if y1 <= hole[2] or y0 >= hole[3] or x1 <= hole[0] or x0 >= hole[1]:
            return [(x0, x1)]
        out = []
        if x0 < hole[0]:
            out.append((x0, hole[0]))
        if x1 > hole[1]:
            out.append((hole[1], x1))
        return out

    def strips(y0, y1):
        cuts = sorted({y0, y1} | {c for c in (hole[2], hole[3]) if y0 < c < y1})
        return list(zip(cuts, cuts[1:]))

    n = round(D / .245)
    bw = D / n
    span = 4.0
    for j in range(n):
        y0, y1 = -D / 2 + j * bw, -D / 2 + (j + 1) * bw
        joints = [a - W / 2 for i in range(3) if .14 < (a := (i + (j % 3) * .31) * span) < W - .14]
        edges = [-W / 2] + joints + [W / 2]
        for s, (a, b) in enumerate(zip(edges, edges[1:])):
            tone = ("work_oak", "work_oak_alt")[(j * 7 + s * 3 + j // 4) % 2]
            for (ya, yb) in strips(y0, y1 - .004):
                for (p, q) in cut(a + (.002 if a > -W / 2 else 0), b - (.002 if b < W / 2 else 0), ya, yb):
                    quad(p, q, ya, yb, .0034, tone)
    for (ya, yb) in strips(-D / 2, D / 2):
        for (p, q) in cut(-W / 2, W / 2, ya, yb):
            quad(p, q, ya, yb, .002, "work_seam")
    me.from_pydata(verts, [], faces)
    me.update()
    o = bpy.data.objects.new("boards", me)
    bpy.context.collection.objects.link(o)
    pal = list(dict.fromkeys(keys))
    for k in pal:
        assign(o, k)
    for f, k in zip(o.data.polygons, keys):
        f.material_index = pal.index(k)


def deck_face(length, height, posts):
    """Board cladding on the front of a level Block (a raised storage deck / high shelf, solid collision): horizontal
    boards with thin seams, a top rail and a skirting board, posts every ~2.5 m on a long run. Nearly flush (at most
    1.5 cm proud) so a snow lift running up beside the Block never cuts into it; short faces get no posts (a framed
    2 m panel read as a cabinet door). Back at y = 0 (the Block face), bottom z = 0, runs along X."""
    L, h = length, height
    if posts:
        n = max(1, round(L / 2.5))
        for i in range(n + 1):
            x = -L / 2 + .09 + i * (L - .18) / n
            box(x, -.007, (h - .04) / 2 + .02, .12, .013, h - .04, "wood", 0)
    box(0, -.0085, h - .05, L, .015, .1, "wood_l", .003)
    box(0, -.0065, .061, L - .004, .01, .118, "wood", .003)
    box(0, -.002, h / 2, L - .01, .004, h - .2, "wood_m", 0)
    k = max(2, round((h - .22) / .2))
    for j in range(1, k):
        z = .12 + j * (h - .22) / k
        box(0, -.0065, z, L - .02, .005, .012, "wood", 0)


DECKS = {"B2_DeckFace_Loft": (10.0, 1.99, True), "B2_DeckFace_UpperS": (1.98, 1.99, False),
         "B2_DeckFace_UpperW": (4.98, 1.99, False)}


# Slope runs: (length, depth, drop, caps(-X end, +X end)); placed with their back on a wall, y = H - drop - 0.01.
SLOPES = {
    "B2_RoofSlope_LoftE": (9.9, 1.2, 1.0, (True, False)),     # east wall z -6..3.9 (yaw 90: local -X = north end)
    "B2_RoofSlope_LoftW": (8.0, 1.2, 1.0, (False, True)),     # west wall z -6..2.0 (yaw -90: local +X = north end)
    "B2_RoofSlope_AtticS": (6.4, 1.2, 1.0, (False, True)),    # south wall x -1.4..5 (yaw 180: local +X = west end)
    "B2_RoofSlope_UpperW": (8.0, 1.0, .9, (False, False)),    # west wall, wall to wall
    "B2_RoofSlope_UpperS": (3.6, 1.0, .9, (False, True)),     # south wall x 0.4..4 (yaw 180: +X end = west)
    "B2_RoofSlope_Eaves": (6.0, 1.2, 1.0, (False, False)),    # east and west walls, wall to wall
    "B2_RoofSlope_Nook": (6.0, 1.0, .8, (False, False)),      # north and south walls, wall to wall
}

MODELS = {
    "B2_AtticShelf": attic_shelf,
    "B2_Ikou": ikou,
    "B2_IkouChild": lambda rng: ikou(rng, robe="indigo_l", child=True),
    "B2_Tsuzura": tsuzura,
    "B2_BeddingBundle": bedding_bundle,
    "B2_UmbrellaStand": umbrella_stand,
    "B2_TokoCorner": toko_corner,
    "B2_HangingShelf": hanging_shelf,
    "B2_BlankPlaque": blank_plaque,
    "B2_LowDesk": low_desk,
    "B2_SnowTools": snow_tools,
    "B2_EavesBoards": eaves_boards,
    **{name: (lambda a: (lambda rng: roof_slope(*a)))(args) for name, args in SLOPES.items()},
    **{name: (lambda a: (lambda rng: deck_face(*a)))(args) for name, args in DECKS.items()},
}
REUSED = ("Guest_IndigoFutonFolded", "Guest_SouthwestLuggage", "Guest_CabinetZabuton", "Guest_NorthWainscot",
          "Guest_WestNorthHanging", "Guest_WestSouthHanging", "Guest_SoutheastHanging", "Pass2_NarrowHanging",
          "Pass2_WinterHanging", "Up_LowGameTable", "Shelf_KyusuTeaTray", "Lounge_StoredGobanAndBowls",
          "Reception_ClosedThreadLedger", "Reception_CoveredInkstoneAndBrush", "Service_HungStrawMino",
          "Service_KosukiWoodSnowPaddle", "Service_GrassFanBroom", "B1_RopeHooks", "B1_SnowGearRail",
          "B1_MatRollStand", "B1_BootsBench")
# Walk-space pieces that get a collision proposal (wall-hung pieces and the roof slopes do not).
NOKEEP = {"B2_ShelfFace", *DECKS}   # drawn on the face of a level Block (its collision is the Block)
SOLID = {"B2_AtticShelf", "B2_Ikou", "B2_IkouChild", "B2_Tsuzura", "B2_BeddingBundle", "B2_UmbrellaStand",
         "B2_LowDesk", "B2_SnowTools", "Guest_IndigoFutonFolded", "Guest_SouthwestLuggage",
         "Up_LowGameTable", "B1_MatRollStand", "B1_BootsBench", "B2_TokoCorner"}


def export(name, recipe):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    recipe(random.Random(sum(map(ord, name))))
    o = finish(name)
    bpy.ops.wm.save_as_mainfile(filepath=str(PROPS / f"{name}.blend"), compress=True)
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(QA / f"{name}.fbx"), use_selection=True, add_leaf_bones=False)
    xyz = [tuple(v.co) for v in o.data.vertices]
    return {"triangles": len(o.data.polygons), "min": [min(v[i] for v in xyz) for i in range(3)],
            "max": [max(v[i] for v in xyz) for i in range(3)]}


def reused(name):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    with bpy.data.libraries.load(str(PROPS / f"{name}.blend"), link=False) as (lib, dst):
        dst.objects = list(lib.objects)
    o = dst.objects[0]
    xyz = [tuple(o.matrix_world @ v.co) for v in o.data.vertices]
    return {"triangles": sum(len(f.vertices) - 2 for f in o.data.polygons), "reused": True,
            "min": [min(v[i] for v in xyz) for i in range(3)], "max": [max(v[i] for v in xyz) for i in range(3)]}


# ------------------------------------------------------------------------------------------------ placement

# Unity room-local (x East, y up, z North); yaw 0 faces South (back on the north wall), 90 West (east wall),
# -90 East (west wall), 180 North (south wall). Wall pieces: back on the wall plane.
def slope_y(H, name):
    return round(H - SLOPES[name][2] - .01, 4)


PLACEMENTS = {
    # 屋根裏の下：东西两侧坡顶；阁楼台前一组旧物（衣桁、叠被、つづら、伞架），东墙、南墙格架，台上北墙挂蓑衣和雪具
    "Room_LOFT": [
        ("B2_RoofSlope_LoftE", 5.0, slope_y(5, "B2_RoofSlope_LoftE"), -1.05, 90),
        ("B2_RoofSlope_LoftW", -5.0, slope_y(5, "B2_RoofSlope_LoftW"), -2.0, -90),
        ("B2_DeckFace_Loft", 0, 0, 4.0, 0),          # deck front (the lift slides up beside it at x -3.75..-1.25)
        ("B2_Ikou", 3.55, 0, 3.78, 0),
        ("Guest_IndigoFutonFolded", 1.95, 0, 3.66, 0),
        ("B2_Tsuzura", .75, 0, 3.76, 0),
        ("B2_UmbrellaStand", 4.6, 0, 2.55, 0),
        ("B2_BeddingBundle", 1.6, 0, 2.75, 15),
        ("B2_AtticShelf", 4.785, 0, .55, 90),
        ("B2_AtticShelf", 2.4, 0, -5.785, 180),
        ("B2_BeddingBundle", 4.2, 0, -5.68, 180),
        ("B1_MatRollStand", -4.62, 0, -5.62, 0),
        ("B1_RopeHooks", -5.0, 1.3, -3.6, -90),
        ("Service_HungStrawMino", -3.9, 2.55, 6.0, 0),
        ("B1_SnowGearRail", .4, 2.75, 6.0, 0),
    ],
    # 屋檐：雪具房。北墙雪具架 + 换鞋凳 + 木雪铲；东墙蓑衣、扫帚；南墙高处雪具挂杆；西墙挂绳；东西坡顶；地面木板盖住榻榻米
    "Room_EAVES": [
        ("B2_EavesBoards", 0, 0, 0, 0),
        ("B2_RoofSlope_Eaves", 3.0, slope_y(4, "B2_RoofSlope_Eaves"), 0, 90),
        ("B2_RoofSlope_Eaves", -3.0, slope_y(4, "B2_RoofSlope_Eaves"), 0, -90),
        ("B2_SnowTools", 1.5, 0, 3.0, 0),
        ("B1_BootsBench", -1.05, 0, 2.79, 0),
        ("B1_RopeHooks", -1.05, 1.15, 3.0, 0),
        ("Service_KosukiWoodSnowPaddle", -2.55, 0, 2.9, 0),
        ("Service_HungStrawMino", 3.0, 1.0, -1.6, 90),
        ("Service_GrassFanBroom", 2.95, 0, .9, 90),
        ("B1_SnowGearRail", 1.9, 1.35, -3.0, 180),
        ("B1_RopeHooks", -3.0, 1.2, -2.25, -90),
    ],
    # 物置（下层）：南墙坡顶；东南一组（格架、衣桁、叠被、つづら、伞架）；两座层架正面挂满存货；西层架顶上被褥和つづら；
    # 北墙层架上方挂蓑衣 / 冬衣；西墙挂绳
    "Room_ATTIC": [
        ("B2_RoofSlope_AtticS", 1.8, slope_y(5, "B2_RoofSlope_AtticS"), -5.0, 180),
        ("B2_AtticShelf", 3.4, 0, -4.785, 180),
        ("B2_Ikou", 4.785, 0, -1.6, 90),
        ("Guest_IndigoFutonFolded", 4.45, 0, .3, 90),
        ("B2_Tsuzura", 4.55, 0, -3.65, 90),
        ("B2_UmbrellaStand", 2.75, 0, .55, 0),
        ("B2_ShelfFace", -3.15, 0, 1.0, 0),
        ("B2_ShelfFace", 3.15, 0, 1.0, 0),
        ("B2_BeddingBundle", -4.3, 2.6, 4.6, 0),
        ("B2_Tsuzura", -3.15, 2.6, 4.7, 0),
        ("Service_HungStrawMino", -4.3, 2.85, 5.0, 0),
        ("Pass2_WinterHanging", 3.5, 2.95, 5.0, 0),
        ("B1_RopeHooks", -5.0, 1.2, .15, -90),
    ],
    # 上层天井：西、南坡顶；东南一组（格架、叠被、つづら）；西北衣桁 + 被褥 + 伞架；高架北端叠被；东墙挂饰；西南席卷
    "Room_UPPER": [
        ("B2_RoofSlope_UpperW", -4.0, slope_y(4.5, "B2_RoofSlope_UpperW"), 0, -90),
        ("B2_RoofSlope_UpperS", 2.2, slope_y(4.5, "B2_RoofSlope_UpperS"), -4.0, 180),
        ("B2_AtticShelf", 2.35, 0, -3.785, 180),
        ("Guest_IndigoFutonFolded", 3.62, 0, -2.3, 90),
        ("B2_Tsuzura", .85, 0, -3.62, 180),
        ("B2_Ikou", -2.85, 0, 3.785, 0),
        ("B2_BeddingBundle", -3.62, 0, 2.6, -90),
        ("B2_UmbrellaStand", -1.84, 0, 3.62, 0),
        ("Guest_IndigoFutonFolded", 3.35, 2.0, 3.5, 0),
        ("B2_DeckFace_UpperS", 3.0, 0, -1.0, 0),     # high shelf south face
        ("B2_DeckFace_UpperW", 2.0, 0, 1.5, 90),     # high shelf west face (platform B slides up beside it)
        ("Pass2_NarrowHanging", 4.0, 1.45, -1.55, 90),
        ("B1_MatRollStand", -3.65, 0, -3.65, 0),
    ],
    # 小间：南北坡顶；北墙格架 + 被褥 + 伞架；东南孩子的衣桁 + 矮几（收好的棋盘）；东墙雪具挂杆；西墙挂饰
    "Room_NOOK": [
        ("B2_RoofSlope_Nook", 0, slope_y(4, "B2_RoofSlope_Nook"), 3.0, 0),
        ("B2_RoofSlope_Nook", 0, slope_y(4, "B2_RoofSlope_Nook"), -3.0, 180),
        ("B2_AtticShelf", -1.55, 0, 2.785, 0),
        ("B2_BeddingBundle", .55, 0, 2.68, 0),
        ("B2_UmbrellaStand", 2.05, 0, 2.7, 0),
        ("B2_IkouChild", 1.0, 0, -2.79, 180),
        ("Up_LowGameTable", .85, 0, -2.0, 0),
        ("Lounge_StoredGobanAndBowls", .85, .402, -2.0, 0),
        ("B1_SnowGearRail", 3.0, 1.3, 2.35, 90),
        ("Pass2_NarrowHanging", -3.0, 1.2, 2.25, -90),
    ],
    # 客房 D：东北床之间（台 + 床柱 + 挂轴 + 花瓶），东墙挂花；西北衣桁；西南叠被、行李、矮几茶具、坐垫；
    # 东南吊棚 + 腰板；西南腰板
    "Room_GUESTD": [
        ("B2_TokoCorner", 2.95, 0, 4.0, 0),
        ("Pass2_NarrowHanging", 4.0, 1.25, 3.05, 90),
        ("B2_Ikou", -3.785, 0, 2.85, -90),
        ("Guest_IndigoFutonFolded", -3.42, 0, -3.6, 180),
        ("Guest_SouthwestLuggage", -2.2, 0, -3.56, 180),
        ("Up_LowGameTable", -3.4, 0, -2.15, -90),
        ("Shelf_KyusuTeaTray", -3.4, .402, -2.15, -90),
        ("Guest_CabinetZabuton", -2.8, 0, -2.15, -90),
        ("B2_HangingShelf", 2.85, 1.45, -4.0, 180),
        ("Guest_NorthWainscot", 2.85, .03, -3.946, 180),
        ("Guest_NorthWainscot", -3.946, .03, -2.75, -90),
    ],
    # 客房 E：机关最满的一间。西南一组（衣桁、行李、叠被 + 坐垫）+ 腰板；北墙、东墙障子上方挂空白扁额；西墙挂饰
    "Room_GUESTE": [
        ("B2_Ikou", -3.0, 0, -3.785, 180),
        ("Guest_SouthwestLuggage", -1.2, 0, -3.6, 180),
        ("Guest_IndigoFutonFolded", -3.65, 0, -2.4, -90),
        ("Guest_CabinetZabuton", -3.62, .53, -2.42, -90),
        ("Guest_NorthWainscot", -1.25, .03, -3.946, 180),
        ("B2_BlankPlaque", 0, 2.9, 4.0, 0),
        ("B2_BlankPlaque", 4.0, 2.9, 2.0, 90),
        ("Guest_WestNorthHanging", -4.0, 1.3, 2.9, -90),
    ],
    # 暗室：西南角有人藏过的痕迹（文机 + 账册 + 砚、叠被、坐垫、つづら），墙上高处挂件；冰道和托盘四周全空
    "Room_HIDE": [
        ("B2_LowDesk", -2.78, 0, -1.6, -90),
        ("Reception_ClosedThreadLedger", -2.78, .32, -1.75, -80),
        ("Reception_CoveredInkstoneAndBrush", -2.8, .32, -1.35, -90),
        ("Guest_IndigoFutonFolded", -2.3, 0, -2.62, 180),
        ("Guest_CabinetZabuton", -2.05, 0, -1.55, -90),
        ("B2_Tsuzura", -.85, 0, -2.72, 180),
        ("Pass2_WinterHanging", -1.5, 1.35, 3.0, 0),
        ("Guest_SoutheastHanging", 3.0, 1.4, -1.6, 90),
        ("B2_HangingShelf", -1.5, 1.55, -3.0, 180),
        ("Guest_WestSouthHanging", -3.0, 1.3, -1.6, -90),
    ],
}
ROOM_OPTIONS = {
    "Room_LOFT": {"kind": "ice_gallery"},
    "Room_EAVES": {"kind": "ice_gallery"},
    "Room_ATTIC": {"kind": "bath_entry"},
    "Room_UPPER": {"kind": "bath_entry", "windowShoji": False},
    "Room_NOOK": {"kind": "service_gallery", "windowShoji": False},
    "Room_GUESTD": {"kind": "guest_corridor"},
    "Room_GUESTE": {"kind": "guest_corridor"},
    "Room_HIDE": {"kind": "guest_corridor"},
}

# Keep-out rectangles (x0, x1, z0, z1), room-local metres, from the level JSON (doors: 1.5 m inside x door width
# + 0.4 m each side; hatches / buckets / platforms / ice / tray + 1 m; lamp sockets 1.2 m; shoji 1.5 m in front;
# checkpoint spawns 1.5 m; egg + 0.3 m; walking routes). Checked for floor props (y < 0.05, below 1.6 m).
KEEP = {
    "Room_LOFT": [(-5, -3.5, -1.5, 1.5), (-5, -2, -1.5, 1.5), (-4.75, -.25, .5, 5), (-4.25, -.75, -4.25, -.75),
                  (-5, -3.9, 1.75, 3.75), (3.5, 5, -4.5, -1.5), (-3.5, 3.5, -3.5, .5), (-5, 5, 4, 6)],
    "Room_EAVES": [(-3, -1.5, -1.5, 1.5), (-2.47, 2.47, -3.47, 1.47), (-3, 0, -1.5, 1.5)],
    "Room_ATTIC": [(-4.5, -1.5, -5, -3.5), (-4.5, -1.5, -5, -2), (-4.75, -1.25, -4.25, -.75), (-2.9, -1.9, -1, 0),
                   (-2.3, 2.3, -2.5, 2.0), (-5, 5, 1, 5)],
    "Room_UPPER": [(-4, -2.5, -1.5, 1.5), (-3.25, .25, -3.75, -.25), (-2.5, -1.5, 1, 2), (-1.5, 3, -.75, 3.75),
                   (2, 4, -1, 4), (-4, 0, -1.5, 2)],
    "Room_NOOK": [(1.5, 3, -1.5, 1.5), (-3, 3, -1.2, 1.2), (-2.4, -.6, -2.4, -.6)],
    "Room_GUESTD": [(-4, -2.5, -1.5, 1.5), (-1.5, 1.5, -4, -2.5), (1.7, 4, -3.6, -1.2), (-2.8, -.4, 1.7, 4),
                    (2.5, 4, -1.7, 1.7), (-1.7, 1.7, 2.5, 4), (-2.5, 2.5, -2.5, 2.5)],
    "Room_GUESTE": [(-4, -2.5, -1.5, 1.5), (0, 3, -4, -2.5), (2.5, 4, -3.5, -.5), (-2.2, 4, -3.05, -1.0),
                    (-3.7, -1.3, 2.2, 4), (2.2, 4, -1.2, 1.2), (-3.5, 3.5, 2.0, 4), (2.5, 4, .3, 3.7),
                    (-2.5, 2.5, -1, 2)],
    "Room_HIDE": [(-3, 1.9, -.1, 3), (-.1, 3, -3, 1.9), (-.4, 3, -.4, 3), (-3, -1.5, 0, 3), (0, 3, -3, -1.5)],
}
# Raised standing surfaces a player can reach (Block tops) and the props allowed on them (collision proposed too).
RAISED_OK = {("Room_ATTIC", "B2_BeddingBundle"), ("Room_ATTIC", "B2_Tsuzura"), ("Room_UPPER", "Guest_IndigoFutonFolded")}


def shelf_face(rng):
    """Front of a level storage-shelf Block (ATTIC ShelfW / ShelfE, 3.7 x 2.6, solid collision): posts, shelf boards
    and dark shelf backs drawn on the face, goods standing at most 0.16 m proud (bales, rolled mats, baskets, bundles).
    Back at y = 0 (the Block face), bottom z = 0; 3.6 wide, 2.58 high. Every layer has its own planes (no z-fighting)."""
    w, h = 3.6, 2.58
    box(0, -.006, h / 2, w, .012, h, "black", 0)
    for x in (-w / 2 + .05, -w / 6, w / 6, w / 2 - .05):
        box(x, -.043, h / 2 + .002, .08, .082, h - .004, "wood", .007)
    for z in (.06, .7, 1.34, 1.98, 2.55):
        box(0, -.055, z, w - .04, .102, .04, "wood_l", .006)
    # tier 1: rice bales ends and a barrel
    for x in (-1.45, -1.05):
        cyl(x, -.066, .08 + .175, .18, .12, "tatami", 12, axis="Y", cap="wood_l")
    barrel(-.15, -.12, .075, .16, .5, "wood_l", "bamboo", "wood_m", segs=10)
    for x in (.45, .85, 1.25):
        cyl(x, -.057, .075 + .13, .13, .1, "tatami", 10, axis="Y", cap="bark")
    # tier 2: bundles, stacked bowls, rolled mats
    bundle(-1.3, -.066, .715, .5, .12, .3, "indigo")
    bundle(-.8, -.066, .715, .34, .12, .24, "scroll", knot="indigo")
    for j in range(4):
        lathe(-.05, -.08, .715 + j * .044, [(.08, 0), (.12, .03), (.13, .05)], "stone_l", 10 - j % 2, cap_bottom=True)
    for x in (.55, .78, 1.0, 1.22):
        cyl(x, -.057, .715 + .08, .08, .1, "tatami", 10, axis="Y", cap="wood_l")
    for x in (.55, .78, 1.0):
        cyl(x + .11, -.062, .715 + .22, .07, .11, "bamboo", 9, axis="Y", cap="wood_l")
    # tier 3: baskets and lacquer boxes
    for x, r in ((-1.35, .14), (-1.0, .12)):
        lathe(x, -.08, 1.355, [(r * .8, 0), (r, .16), (r * 1.05, .2)], "bamboo", 10, cap_top="bamboo")
    for j in range(3):
        box(-.1 + j * .008, -.061, 1.355 + .048 + j * .09, .44 - j * .05, .1 - j * .006, .1, ("navy", "black", "navy")[j], .008)
    bundle(.65, -.066, 1.355, .5, .12, .26, "indigo_l")
    bundle(1.25, -.066, 1.355, .36, .12, .2, "indigo")
    # tier 4: folded futons edges and rolled scrolls
    for j, k in enumerate(("indigo", "scroll", "indigo_l", "scroll")):
        box(-1.1 + j * .01, -.071 - j * .002, 1.995 + .05 + j * .09, .9 - j * .02, .12, .1, k, .02)
    for i in range(6):
        cyl(.2 + i * .1, -.061, 1.995 + .055, .045, .1 + (i % 2) * .01, "scroll" if i % 2 else "wood_l", 8, axis="Y")
    barrel(1.2, -.1, 1.995, .13, .3, "hinoki", "iron", "hinoki_d", segs=10)


MODELS["B2_ShelfFace"] = shelf_face


def vec(values):
    return {k: round(v, 4) for k, v in zip("xyz", values)}


def bounds(shape, x, y, z, yaw):
    ang = math.radians(yaw)
    pts = []
    for a in (shape["min"][0], shape["max"][0]):
        for b in (shape["min"][1], shape["max"][1]):
            for c in (shape["min"][2], shape["max"][2]):
                pts.append((x + a * math.cos(ang) + b * math.sin(ang), y + c, z - a * math.sin(ang) + b * math.cos(ang)))
    return [[round(f(p[i] for p in pts), 4) for i in range(3)] for f in (min, max)]


def update(stats):
    level = json.loads((ROOT / "Assets/_Project/Data/Levels/Level_C6_SnowInn.json").read_text())
    dims = {r["roomId"]: (r["size"]["x"] / 2, r["size"]["y"], r["size"]["z"] / 2) for r in level["rooms"]}
    path = ROOT / "Assets/_Project/Data/Styles/SnowInnDressing.json"
    data = json.loads(path.read_text())
    rooms = data["levels"]["Level_C6_SnowInn"]
    cols = {"levelId": "Level_C6_SnowInn", "status": "proposal_only_not_installed",
            "coordinates": "Unity room-local, floor top centre, x East, z North, metres",
            "notes": "C6-B2 陈设的碰撞提案（Dressing_B2_*），按实际包围盒；覆盖玩家走得到的落地件，以及物置西层架顶 / "
                     "上层高架顶上的件（center.y 已含台面高度）。挂墙件、坡顶斜板、层架正面的浅浮存货（最多凸出 0.16 m）不给盒。"
                     "lead 合并时加进 gen_c6_snowinn.py 的 DRESSING_BLOCKS。",
            "rooms": {}}
    report = {}
    for room, rows in PLACEMENTS.items():
        assert room not in rooms or rooms[room].get("source") == "C6-B2", f"{room} already has another author's dressing"
        w, H, d = dims[room]
        props, bb, boxes, tris = [], [], [], 0
        for i, (name, x, y, z, yaw) in enumerate(rows):
            # a piece given exactly on a wall plane whose back pokes out behind its origin (some reused hangings):
            # move it in by that much so the back sits on the plaster
            back = stats[name]["max"][1]
            if back > .003 and yaw in (0, 180, 90, -90):
                ox, oz = {0: (0, 1), 180: (0, -1), 90: (1, 0), -90: (-1, 0)}[yaw]
                if abs(x * ox + z * oz - (w if ox else d)) < 1e-6:
                    x, z = round(x - ox * (back + .002), 4), round(z - oz * (back + .002), 4)
            lo, hi = bounds(stats[name], x, y, z, yaw)
            assert -w - .04 <= lo[0] and hi[0] <= w + .04 and -d - .04 <= lo[2] and hi[2] <= d + .04, (room, name, lo, hi)
            assert hi[1] <= H - .002, (room, name, "above the ceiling", hi)
            if lo[1] < 1.6 and name not in SHEETS and name not in NOKEEP and y < .05:
                for (a, b, c, e) in KEEP[room]:
                    assert not (lo[0] < b and hi[0] > a and lo[2] < e and hi[2] > c), (room, name, lo, hi, (a, b, c, e))
            if y >= .05 and y < 2.7 and lo[1] < y + .3 and name in SOLID:
                assert (room, name) in RAISED_OK, (room, name, "raised walk-space piece not declared")
            key = f"{name}_{i + 1:02}"
            props.append(dict(id=key, source=f"props/{name}.blend", position=vec((x, y, z)), yaw=yaw))
            tris += stats[name]["triangles"]
            bb.append(dict(id=key, triangles=stats[name]["triangles"], min=lo, max=hi))
            dx, dy, dz = [b - a for a, b in zip(lo, hi)]
            if name in SOLID and (y < .05 or (room, name) in RAISED_OK):
                short = key.replace("B2_", "").replace("Guest_", "").replace("B1_", "").replace("Up_", "")
                boxes.append(dict(id="Dressing_B2_" + room[5:] + "_" + short, type="Block",
                                  center=vec(round((a + b) / 2, 3) for a, b in zip(lo, hi)),
                                  size=vec(round(n, 3) for n in (dx, dy, dz))))
        assert tris <= 25000, (room, tris)
        rooms[room] = {**ROOM_OPTIONS[room], "source": "C6-B2", "props": props}
        if boxes:
            cols["rooms"][room] = boxes
        report[room] = {"triangles": tris, "props": bb}
    path.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n")
    (INN / "briefs/c6_b2_collision.json").write_text(json.dumps(cols, ensure_ascii=False, indent=2) + "\n")
    (LOGS / "placement.json").write_text(json.dumps({"stats": stats, "rooms": report}, ensure_ascii=False, indent=2) + "\n")
    print("B2 每房陈设三角面", json.dumps({r: v["triangles"] for r, v in report.items()}, ensure_ascii=False))


if __name__ == "__main__":
    only = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    stats = {}
    for name, recipe in MODELS.items():
        if only and name not in only:
            continue
        stats[name] = export(name, recipe)
    for name in REUSED:
        stats[name] = reused(name)
    assert all(0 < v["triangles"] <= 3000 for v in stats.values()), {k: v["triangles"] for k, v in stats.items()}
    if not only:
        update(stats)
    print("B2 陈设统计", json.dumps({k: v["triangles"] for k, v in stats.items()}, ensure_ascii=False))
