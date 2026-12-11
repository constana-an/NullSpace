"""C6-B1 第三幕支线（汤之仓库 / 石灯之铃）陈设。从工作树根目录运行：
  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 -P Tools/Blender/ch6/inn/build_b1_props.py

产出 props/B1_*.blend（每件一个网格对象，原点在底面中心，Z 向上，-Y 为正面；墙挂件的背面在 y=0），
QA 用 FBX 放 props/qa/b1/（不入库），并重写 SnowInnDressing.json 里本任务 6 间房的段落（其他房间原样保留）、
碰撞提案 briefs/c6_b1_collision.json。所有颜色只用 ipal 键；不发光、不写字。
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
QA = PROPS / "qa/b1"
LOGS = ROOT / "Logs/c6-b1"
QA.mkdir(parents=True, exist_ok=True)
LOGS.mkdir(parents=True, exist_ok=True)
bpy.context.preferences.filepaths.save_version = 0
TAU = math.tau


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
    """Cylinder (or frustum with r2) centred at (x, y, z); cap faces get `cap` key when given."""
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
    """Solid of revolution: profile = [(radius, height)] bottom to top; closed with flat caps."""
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
    top = list(range((n - 1) * segs, n * segs))
    faces.append(tuple(top))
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


def torus(x, y, z, R, r, key, major=14, minor=4, rx=0.0, rz=0.0, sx=1.0):
    bpy.ops.mesh.primitive_torus_add(major_segments=major, minor_segments=minor, major_radius=R, minor_radius=r,
                                     location=(x, y, z))
    o = bpy.context.object
    o.scale.x = sx
    o.rotation_euler = (rx, 0, rz)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    o.rotation_euler = (rx, 0, rz)
    return assign(o, key)


def barrel(x, y, z, r, h, key="wood_l", hoop="bamboo", lid="wood_m", segs=12, bulge=.08):
    """Coopered tub / barrel standing on (x, y, z): bulged staves, two or three hoops, inset lid."""
    prof = [(r * .92, 0), (r, h * .3), (r * (1 + bulge * .5), h * .5), (r, h * .7), (r * .94, h)]
    lathe(x, y, z, prof, key, segs, cap_top=lid)
    for t in ((.16, .78) if h < .4 else (.14, .5, .84)):
        rr = r * (1 + bulge * .5 * (1 - abs(t - .5) * 2)) + .008
        cyl(x, y, z + h * t, rr, .035, hoop, segs)


def finish(name):
    objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.convert(target="MESH")
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if name != "B1_StoreBoards":
        # Parts that only touch or share a plane: grow every part by its own small margin (1.1-5.5 mm, different for
        # neighbours) so coplanar faces never coincide (no z-fighting) and resting parts overlap instead of floating.
        # Parts standing on the floor keep their bottom at z = 0.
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
    # merge duplicate materials (same palette key added by several parts); keep each face's key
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
    if name != "B1_StoreBoards":          # open sheet: its quads are authored facing +Z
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


# ------------------------------------------------------------------------------------------------ models

def tall_woodpile(rng):
    """Split firewood stacked in an open frame against a wall: 1.6 m wide, 0.42 deep, 1.78 high (the tall piece)."""
    w, d, h = 1.6, .42, 1.78
    for x in (-w / 2 + .04, w / 2 - .04):
        box(x, 0, h / 2, .07, .3, h, "wood", .008)
        box(x, -.17, .5, .055, .05, .95, "wood_m", .006)            # front stake
    for y in (-.14, .14):
        box(0, y, .045, w - .06, .08, .07, "wood_m", .008)                # sleepers
    box(0, 0, h - .02, w + .12, d + .1, .04, "wood_m", .008)         # cap board
    box(0, .1, h - .055, w, .05, .05, "wood", .006)
    rows, z = 0, .055
    while z < h - .14:
        x = -w / 2 + .1 + (rows % 2) * .06
        while x < w / 2 - .1:
            r = rng.uniform(.075, .088)
            if x + r > w / 2 - .08:
                break
            depth = d - .03
            count = getattr(tall_woodpile, "n", 0) + 1
            tall_woodpile.n = count
            yoff = ((count % 7) - 3) * .009
            o = cyl(x, yoff, z + r, r, depth, "bark", segs=6, axis="Y", cap="wood_l")
            o.rotation_euler.y = rng.uniform(0, 1)
            x += 2 * r * .87 + rng.uniform(0, .006)
        z += .13
        rows += 1
    # a hand axe hook and a few loose split pieces on top
    for i in range(3):
        o = box(-.45 + i * .17, -.02, h + .028, .07, .36, .06, "wood_l", .01)
        o.rotation_euler.z = rng.uniform(-.25, .25)


def tub_rack(rng):
    """Open three-tier rack of coopered tubs and barrels (no back, no doors): 1.5 x 0.46, top 1.74."""
    w, d, h = 1.5, .46, 1.74
    for x in (-w / 2 + .03, w / 2 - .03):
        for y in (-d / 2 + .03, d / 2 - .03):
            box(x, y, h / 2, .055, .055, h, "wood", .007)
        o = box(x, 0, .95, .03, .5, .03, "wood_m", .004)
        o.rotation_euler.x = math.atan2(1.0, .38)
    for z in (.1, .8, 1.42):
        box(0, 0, z, w - .02, d - .02, .035, "wood_l", .006)
        box(0, -d / 2 + .02, z - .04, w - .08, .03, .06, "wood_m", .004)
    box(0, d / 2 - .03, 1.72, w - .03, .05, .05, "wood_m", .006)
    # bottom: two stout barrels with straw lids
    for x in (-.37, .37):
        barrel(x, 0, .118, .2, .52, "wood_l", "bamboo", "wood_m")
        cyl(x, 0, .118 + .52 + .022, .17, .05, "tatami", 10)
    # middle: three tubs, one tipped on its side
    barrel(-.5, .02, .818, .15, .27, "hinoki", "iron", "hinoki_d")
    barrel(-.15, .03, .818, .13, .22, "wood_l", "bamboo", "wood_m")
    barrel(-.15, .03, 1.04, .12, .2, "hinoki", "iron", "hinoki_d")
    o = barrel(.35, .02, .818, .14, .26, "hinoki_d", "iron", "hinoki")
    # top: ladles, folded cloth, shallow basins
    for i in range(3):
        cyl(-.48 + i * .02, 0, 1.4575 + i * .038, .2 - i * .015, .04, "hinoki", 12 - i)
    for j, k in enumerate(("indigo", "scroll", "indigo_l")):
        box(.05, .0, 1.455 + j * .036, .32, .26, .038, k, .006)
    for i, x in enumerate((.42, .55)):
        cyl(x, -.05, 1.5, .055, .08, "hinoki", 8)
        o = box(x, .06, 1.52, .02, .26, .02, "wood_l", .003)
        o.rotation_euler.x = .5


def sake_barrels(rng):
    """Two straw-wrapped komodaru on a low two-beam stand, a ladle across the lids: 1.36 x 0.66, top 0.82."""
    for y in (-.18, .18):
        box(0, y, .05, 1.36, .09, .1, "wood", .01)
    for x, k in ((-.34, "tatami"), (.34, "tatami")):
        prof = [(.28, 0), (.31, .12), (.32, .36), (.31, .58), (.28, .7)]
        lathe(x, 0, .1, prof, k, 14, cap_top="hinoki")
        for t in (.08, .35, .62):
            cyl(x, 0, .1 + t, .325 if t != .08 else .3, .04, "wood_l", 14)
        for a in range(6):                                           # rope verticals
            ang = a * TAU / 6 + .3
            box(x + .315 * math.cos(ang), .315 * math.sin(ang), .45, .025, .025, .64, "wood_l", .004,
                rz=ang)
        cyl(x, 0, .81, .2, .03, "wood_m", 12)
    box(0, -.05, .84, .9, .03, .025, "wood_l", .004)
    cyl(-.44, -.05, .86, .06, .08, "hinoki", 8)


def tawara_stack(rng):
    """Rice-straw bales (tawara) along the wall: two below end to end, one on top; 1.48 x 0.42, top 0.73."""
    def bale(x, z, L=.72, r=.19):
        cyl(x, 0, z, r, L, "tatami", 12, axis="X")
        for s in (-1, 1):
            cyl(x + s * (L / 2 + .012), 0, z, r * .94, .03, "wood_l", 12, axis="X")
        for t in (-.24, 0, .24):
            cyl(x + t * L, 0, z, r + .008, .03, "bark", 12, axis="X")
    bale(-.4, .2)
    bale(.4, .2)
    bale(.02, .2 + .19 + .15, .7, .18)


def steam_duct(rng):
    """Cedar steam duct along a wall high up, iron bands and brackets, both ends turning into the wall.
    Back at y = 0, run along X, 2.4 m; bottom at z = 0."""
    L, s = 2.4, .22
    box(0, -.2, s / 2, L, s, s, "wood_m", .012)
    for e in (-1, 1):
        box(e * (L / 2 - s / 2), -.1, s / 2, s - .02, .2, s - .02, "wood_m", .012)
        box(e * (L / 2 - s / 2), -.005, s / 2, s + .08, .02, s + .08, "iron", .004)   # wall flange
    k = 6
    for i in range(k + 1):
        x = -L / 2 + .25 + i * (L - .5) / k
        box(x, -.2, s / 2, .045, s + .02, s + .02, "iron", .004)
    for x in (-.6, .6):
        box(x, -.13, -.03, .05, .26, .04, "iron", .004)
        o = box(x, -.07, -.12, .04, .04, .2, "iron", .003)
        o.rotation_euler.x = -.6
    # frost along the cold side (top), a little drip catch below: just a slim pale ledge
    box(0, -.2, s + .008, L - .3, s - .05, .016, "snow_shade", .004)


def iron_cauldron(rng):
    """Cold iron kama on a stone stand (dark, closed fire mouth, no embers): dia 0.96, top 0.92."""
    prof = [(.46, 0), (.48, .06), (.47, .42), (.44, .46)]
    lathe(0, 0, 0, prof, "stone_d", 10, cap_top="stone")
    for a in range(10):                                              # dressed stone courses
        ang = a * TAU / 10
        box(.47 * math.cos(ang), .47 * math.sin(ang), .24, .05, .3, .02, "stone", .004, rz=ang)
    box(0, -.44, .16, .3, .1, .22, "black", .01)                     # fire mouth (cold)
    box(0, -.46, .29, .38, .08, .05, "stone", .01)
    kama = [(.16, .38), (.34, .46), (.41, .58), (.42, .66), (.5, .68), (.5, .71), (.4, .72), (.38, .8)]
    lathe(0, 0, 0, kama, "iron", 16, cap_top="black", cap_bottom=True)
    for i, x in enumerate((-.12, .12)):
        box(x, 0, .82, .22, .8, .03, "wood_l", .006)
    box(0, 0, .85, .06, .5, .04, "wood_m", .006)


def rope_hooks(rng):
    """Wall batten with pegs: rope coils, a straw basket and a pair of waraji. Back at y = 0, bottom of the hanging
    things at z = 0, batten at z 0.62; width 1.2."""
    box(0, -.02, .64, 1.2, .04, .12, "wood_l", .006)
    box(0, -.01, .64, 1.24, .02, .16, "wood", .004)
    pegs = (-.42, -.12, .2, .45)
    for x in pegs:
        o = cyl(x, -.08, .66, .016, .12, "wood_m", 6, axis="Y")
    torus(-.42, -.08, .45, .17, .03, "wood_l", 14, 4, rx=math.pi / 2)
    torus(-.42, -.1, .42, .13, .025, "tatami", 12, 4, rx=math.pi / 2)
    cyl(-.12, -.12, .38, .14, .3, "bamboo", 10, r2=.1)                # basket
    cyl(-.12, -.12, .54, .145, .03, "wood_l", 10)
    for i, x in enumerate((.17, .25)):
        o = box(x, -.1, .38, .08, .02, .25, "tatami", .008)
        o.rotation_euler.y = .08 * (i * 2 - 1)
        box(x, -.112, .3, .06, .01, .03, "bark", .002)
        box(x, -.112, .44, .06, .01, .03, "bark", .002)
    box(.21, -.085, .58, .1, .01, .14, "bark", .002)
    o = box(.47, -.09, .32, .05, .03, .62, "wood_l", .006)          # hanging rake handle
    o.rotation_euler.y = .05
    box(.47, -.1, .03, .3, .04, .05, "wood_m", .006)
    for i in range(5):
        box(.36 + i * .055, -.1, -.03, .012, .02, .08, "wood_m", .002)


def ladle_board(rng):
    """Wall board for the bath's tools: three hishaku ladles, a hanging pail, folded hand towels.
    Back at y = 0, bottom at z = 0, width 1.0, top 0.8."""
    box(0, -.02, .7, 1.0, .04, .1, "wood_l", .006)
    box(0, -.015, .4, .06, .03, .7, "wood", .004)
    for i, x in enumerate((-.38, -.26, -.14)):
        o = box(x, -.07, .44, .02, .02, .52, "hinoki_d", .003)
        cyl(x, -.08, .16, .055, .08, "hinoki", 10)
        cyl(x, -.04, .73, .012, .06, "wood_m", 6, axis="Y")
    cyl(.22, -.07, .73, .012, .1, "wood_m", 6, axis="Y")
    barrel(.22, -.15, .2, .11, .2, "hinoki", "iron", "hinoki_d", segs=10)
    box(.22, -.15, .5, .01, .01, .2, "wood_m", .001)
    for j in range(3):
        box(.42, -.06, .3 + j * .035, .14, .09, .03, ("scroll", "indigo", "scroll")[j], .005)
    box(.42, -.035, .29, .18, .07, .02, "wood_l", .004)


def mat_roll_stand(rng):
    """Rolled straw mats and bamboo poles standing in a round tub in a corner: footprint 0.5, top 1.72."""
    barrel(0, 0, 0, .23, .36, "wood_l", "bamboo", "wood_m", 12)
    rolls = ((-.08, -.05, .085, 1.55, "tatami", .06), (.08, -.03, .075, 1.62, "tatami", -.05),
             (0, .09, .08, 1.48, "bamboo", .04), (-.04, .04, .03, 1.72, "bamboo", -.02))
    for (x, y, r, h, k, lean) in rolls:
        o = cyl(x, y, .2 + h / 2, r, h, k, 10, cap="wood_l")
        o.rotation_euler = (lean, -lean * .8, 0)
        if r > .05:
            for t in (.3, .8):
                b = cyl(x, y, .2 + h * t, r + .006, .025, "bark", 10)
                b.rotation_euler = (lean, -lean * .8, 0)
                b.location = (x + lean * h * (t - .5) * -.8 * 0, y, .2 + h * t)


def shelf_crocks(rng):
    """Low plank bench with pickling crocks, wooden lids and stone weights; 1.3 x 0.36, bench 0.36, top ~0.74."""
    w, d = 1.3, .36
    box(0, 0, .345, w, d, .035, "wood_l", .006)
    for x in (-w / 2 + .08, 0, w / 2 - .08):
        box(x, 0, .165, .05, d - .04, .33, "wood", .006)
    box(0, 0, .08, w - .1, .04, .04, "wood_m", .004)
    jars = ((-.47, .14, .3, "stone_l"), (-.17, .12, .26, "navy"), (.12, .15, .32, "ash"), (.43, .11, .22, "navy"))
    for (x, r, h, k) in jars:
        prof = [(r * .7, 0), (r, h * .35), (r * .98, h * .7), (r * .78, h * .9), (r * .8, h)]
        lathe(x, 0, .363, prof, k, 12, cap_top="wood_m")
        cyl(x, 0, .363 + h + .012, r * .82, .022, "hinoki", 10)
        cyl(x, 0, .363 + h + .05, r * .45, .055, "stone", 7, r2=r * .35)
    barrel(.43, -.02, 0, .12, .2, "hinoki", "bamboo", "hinoki_d", 10)


def snow_gear_rail(rng):
    """Wall rail with kanjiki snowshoes, a sedge hat and straw snow boots hung by their cords.
    Back at y = 0, bottom of the hanging things at z = 0, rail at z 0.7; width 1.3."""
    box(0, -.025, .72, 1.3, .05, .1, "wood_l", .006)
    for x in (-.5, -.18, .14, .45):
        cyl(x, -.09, .74, .015, .13, "wood_m", 6, axis="Y")
    for i, x in enumerate((-.56, -.44)):
        torus(x, -.08 - i * .03, .42, .19, .016, "bamboo", 14, 4, rx=math.pi / 2, sx=.62)
        box(x, -.08 - i * .03, .42, .2, .01, .015, "bark", .002)
        box(x, -.08 - i * .03, .36, .015, .01, .22, "bark", .002)
    box(-.5, -.08, .66, .01, .01, .12, "bark", .001)
    cyl(-.18, -.1, .5, .3, .1, "tatami", 14, r2=.03, axis="Y")      # sugegasa (seen as a wide cone)
    cyl(-.18, -.155, .5, .3, .008, "wood_l", 14, axis="Y")
    for i, x in enumerate((.1, .19)):
        o = cyl(x, -.09, .22, .065, .34, "tatami", 8, r2=.055)
        box(x, -.12, .07, .1, .14, .07, "tatami", .015)
        cyl(x, -.09, .36, .068, .04, "bark", 8)
        box(x, -.05, .53, .012, .02, .32, "wood_l", .002)
    o = box(.45, -.11, .33, .04, .04, .7, "wood_l", .006)           # snow probe pole
    box(.45, -.11, .7, .2, .05, .05, "wood_m", .006)


def boots_bench(rng):
    """Low step bench for changing boots, a folded cloth on it, a pair of straw snow boots underneath.
    1.3 x 0.34, seat 0.4."""
    w, d = 1.3, .34
    box(0, 0, .385, w, d, .04, "wood_l", .008)
    for x in (-w / 2 + .1, w / 2 - .1):
        for y in (-.11, .11):
            box(x, y, .18, .05, .05, .36, "wood", .006)
        box(x, 0, .1, .05, .22, .04, "wood_m", .004)
    box(0, 0, .1, w - .2, .04, .04, "wood_m", .004)
    for j, k in enumerate(("indigo", "scroll")):
        box(-.3, 0, .425 + j * .035, .34, .24, .03, k, .005)
    for i, x in enumerate((.18, .32)):
        cyl(x, -.02, .17, .07, .32, "tatami", 8, r2=.06)
        box(x, -.07, .04, .1, .16, .08, "tatami", .015)
        cyl(x, -.02, .32, .072, .035, "bark", 8)


def kamidana(rng):
    """High household shrine shelf: board on two brackets, a closed miniature shrine (no door), two sakaki vases,
    a straw rope along the front edge. Back at y = 0, bracket bottom at z = 0, shelf top at z 0.24; width 1.0."""
    box(0, -.17, .225, 1.3, .34, .03, "wood_l", .006)
    box(0, -.335, .19, 1.3, .02, .06, "wood_m", .004)
    for x in (-.5, .5):
        box(x, -.12, .11, .04, .22, .2, "wood", .005)
    box(0, -.02, .1, 1.3, .03, .08, "wood_m", .004)
    # shrine body + gable roof (two slabs) + ridge
    box(0, -.17, .37, .3, .16, .26, "hinoki", .006)
    box(0, -.17, .26, .38, .22, .04, "hinoki_d", .006)
    for s in (-1, 1):
        box(s * .095, -.17, .53, .22, .26, .025, "wood", .004, ry=s * .55)
    box(0, -.17, .585, .06, .28, .03, "wood_m", .004)
    for s in (-1, 1):
        box(0, -.17 + s * .085, .41, .26, .006, .2, "hinoki_d", .002)
    for x in (-.4, .4):
        cyl(x, -.2, .29, .035, .1, "scroll", 8)
        cyl(x, -.2, .4, .05, .14, "needle", 6, r2=.012)
        cyl(x * .62, -.22, .255, .045, .03, "scroll", 8)
    cyl(0, -.36, .2, .022, 1.26, "tatami", 6, axis="X")
    for x in (-.45, -.22, .22, .45):
        cyl(x, -.35, .15, .012, .09, "tatami", 5, r2=.004)
        box(x + .04, -.35, .15, .03, .004, .07, "scroll", .001)


def store_boards(rng):
    """Room_STORE: the store floor in long matte timber (the compiler draws tatami round a floor hatch). Top faces only,
    4 mm above the floor; seams = a darker sheet 2 mm below. Holes for the tray (outer 1.8 m at (-2.5, 2.5)) and the
    hatch (2.5 m at (1.5, 1.5)) - Blender (x, y) = Unity (x, z)."""
    W = D = 8.0
    holes = [(-3.41, -1.59, 1.59, 3.41), (.24, 2.76, .24, 2.76)]
    me = bpy.data.meshes.new("boards")
    verts, faces, keys = [], [], []

    def quad(x0, x1, y0, y1, z, k):
        n = len(verts)
        verts.extend(((x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)))
        faces.append((n, n + 1, n + 2, n + 3))
        keys.append(k)

    def cut(x0, x1, y0, y1):
        """[x0,x1] minus the holes that cover this whole strip in y."""
        spans = [(x0, x1)]
        for (a, b, c, e) in holes:
            if y1 > c and y0 < e:
                spans = [s for (p, q) in spans for s in ((p, min(q, a)), (max(p, b), q)) if s[1] - s[0] > .01]
        return spans

    def strips(y0, y1):
        ys = sorted({y0, y1} | {v for (a, b, c, e) in holes for v in (c, e) if y0 < v < y1})
        return list(zip(ys, ys[1:]))

    n = round(D / .245)
    bw = D / n
    span = 4.0
    for j in range(n):
        y0, y1 = -D / 2 + j * bw, -D / 2 + (j + 1) * bw
        joints = [a - W / 2 for i in range(4) if .14 < (a := (i + (j % 3) * .31) * span) < W - .14]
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


MODELS = {
    "B1_TallWoodpile": tall_woodpile,
    "B1_TubRack": tub_rack,
    "B1_SakeBarrels": sake_barrels,
    "B1_TawaraStack": tawara_stack,
    "B1_SteamDuct": steam_duct,
    "B1_IronCauldron": iron_cauldron,
    "B1_RopeHooks": rope_hooks,
    "B1_LadleBoard": ladle_board,
    "B1_MatRollStand": mat_roll_stand,
    "B1_ShelfCrocks": shelf_crocks,
    "B1_SnowGearRail": snow_gear_rail,
    "B1_BootsBench": boots_bench,
    "B1_Kamidana": kamidana,
    "B1_StoreBoards": store_boards,
}
# Walk-space pieces that get a collision proposal (wall-hung, high or unreachable pieces do not).
SOLID = {"B1_TallWoodpile", "B1_TubRack", "B1_SakeBarrels", "B1_TawaraStack", "B1_IronCauldron", "B1_MatRollStand",
         "B1_ShelfCrocks", "B1_BootsBench", "Up_LowGameTable", "Guest_IndigoFutonFolded"}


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
    """Bounds of a reused (read-only) C6-02 prop."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    with bpy.data.libraries.load(str(PROPS / f"{name}.blend"), link=False) as (lib, dst):
        dst.objects = list(lib.objects)
    o = dst.objects[0]
    xyz = [tuple(o.matrix_world @ v.co) for v in o.data.vertices]
    return {"triangles": sum(len(f.vertices) - 2 for f in o.data.polygons), "reused": True,
            "min": [min(v[i] for v in xyz) for i in range(3)], "max": [max(v[i] for v in xyz) for i in range(3)]}


# ------------------------------------------------------------------------------------------------ placement

# Unity room-local (x East, y up, z North); yaw 0 faces South (north wall), 90 West (east wall), -90 East, 180 North.
PLACEMENTS = {
    "Room_STOREF": [   # 仓库前室：集汽口旁的蒸汽管、柴墙、换鞋处
        ("B1_TallWoodpile", 2.73, 0, .45, 90),
        ("B1_RopeHooks", 3.0, 1.18, -1.55, 90),
        ("B1_BootsBench", 2.18, 0, -2.79, 180),
        ("B1_MatRollStand", 2.62, 0, 2.62, 0),
        ("B1_ShelfCrocks", 1.2, 0, 2.79, 0),
        ("B1_SteamDuct", -1.75, 2.62, -3.0, 180),
        ("B1_LadleBoard", -3.0, 1.2, 2.25, -90),
    ],
    "Room_STORE": [    # 仓库：东南角的桶架 + 酒桶 + 窗下米俵；北墙高处蒸汽管；西南角席卷
        ("B1_StoreBoards", 0, 0, 0, 0),
        ("B1_TubRack", 3.15, 0, -3.74, 180),
        ("B1_SakeBarrels", 3.62, 0, -2.25, 90),
        ("B1_TawaraStack", 1.2, 0, -3.77, 180),
        ("B1_MatRollStand", -3.68, 0, -3.68, 0),
        ("B1_SteamDuct", -2.4, 2.78, 4.0, 0),
        ("B1_RopeHooks", 3.2, 1.2, 4.0, 0),       # review v2 §2-2: STORE_01 moved onto the north wall (x 0.1..2.3)
        ("B1_LadleBoard", -4.0, 1.15, 2.4, -90),
    ],
    "Room_STOREIN": [  # 内间：隧道顶上码着米俵和酒桶；南墙高处蒸汽管；西墙挂绳；北墙两门之间舀子板
        ("B1_TawaraStack", .1, 1.55, -3.2, 180),
        ("B1_SakeBarrels", 2.2, 1.55, -2.55, 0),
        ("B1_SteamDuct", 1.1, 2.75, -4.0, 180),
        ("B1_RopeHooks", -4.0, 1.18, -.25, -90),
        ("B1_LadleBoard", 0, 1.2, 4.0, 0),
        ("B1_ShelfCrocks", -3.82, 0, -.25, -90),
    ],
    "Room_STOREK": [   # 蛋室：东北角冷铁锅、北墙桶架、南墙舀子板
        ("B1_IronCauldron", 2.2, 0, 2.2, 0),
        ("B1_TubRack", -.3, 0, 2.74, 0),
        ("B1_LadleBoard", -.55, 1.15, -3.0, 180),
        ("B1_SteamDuct", .3, 2.8, 3.0, 0),
        ("B1_ShelfCrocks", -.62, 0, -2.79, 180),
    ],
    "Room_BVEST": [    # 前室：东墙雪具，西墙换鞋凳 + 蓑衣
        ("B1_SnowGearRail", 2.0, 1.2, 0, 90),
        ("B1_BootsBench", -1.8, 0, 0, -90),
        ("Service_HungStrawMino", -1.93, 1.1, 0.1, -90),
    ],
    "Room_BHUT": [     # 小屋：南墙神棚 + 茶角，西墙柴墙，东墙雪具 + 换鞋凳，西南叠被，西北席卷
        ("B1_Kamidana", 0, 1.78, -3.0, 180),
        ("Up_LowGameTable", 1.85, 0, -2.35, 0),
        ("Shelf_KyusuTeaTray", 1.85, .402, -2.35, 0),
        ("B1_TallWoodpile", -2.73, 0, -.5, -90),
        ("B1_SnowGearRail", 3.0, 1.2, .35, 90),
        ("B1_BootsBench", 2.79, 0, .35, 90),
        ("Guest_IndigoFutonFolded", -2.2, 0, -2.35, 0),
        ("B1_MatRollStand", -2.62, 0, 2.62, 0),
        ("B1_MatRollStand", 2.62, 0, 2.62, 0),
        ("B1_ShelfCrocks", 0, 0, -2.79, 180),
        ("B1_RopeHooks", -3.0, 1.18, 1.35, -90),
    ],
}

# Keep-out rectangles (x0, x1, z0, z1) in room-local metres, from the level JSON: 1.5 m inside every door x
# (door width + 0.4 m each side), tray / ice / hatch + 1.0 m, egg + 0.3 m, checkpoint spawn + 1.5 m. Only floor
# props below 1.6 m are checked (wall-hung pieces above the doors / high ducts are allowed over the zones).
KEEP = {
    "Room_STOREF": [(-3, -1.5, -1.5, 1.5), (-3.1, -.1, 1.5, 3), (-1.5, 1.5, -3, -1.5), (-1.5, 1.5, -3, 0),
                    (-3, -2.3, -2.3, -1.0)],                                   # + SteamIntake art part
    "Room_STORE": [(-.3, 2.7, 2.5, 4), (-4, -2.5, -3, 0), (-3.1, -.1, -4, -2.5), (-4.4, -.6, .6, 4.4),
                   (-.75, 3.75, -.75, 3.75)],
    "Room_STOREIN": [(-4, -2.5, .5, 3.5), (2.5, 4, -4, -1), (.5, 3.5, 2.5, 4), (-3.5, -.5, 2.5, 4),
                     (-.75, 3.75, -.75, 3.75), (-4, -1.0, -4, -1.0)],
    "Room_STOREK": [(1.5, 3, -1.5, 1.5), (-3, -1.5, -3, 0), (-2.4, 1.4, -1.9, 1.9), (.7, 2.5, -2.9, -1.1),
                    (0, 3, -.6, .6)],
    "Room_BVEST": [(-1.5, 1.5, -2, 2)],
    "Room_BHUT": [(-1.5, 1.5, 1.5, 3), (-1.3, 1.3, -1.3, 1.3)],
}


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
    dims = {r["roomId"]: (r["size"]["x"] / 2, r["size"]["z"] / 2) for r in level["rooms"]}
    path = ROOT / "Assets/_Project/Data/Styles/SnowInnDressing.json"
    data = json.loads(path.read_text())
    rooms = data["levels"]["Level_C6_SnowInn"]
    kinds = {"Room_STOREF": "service_gallery", "Room_STORE": "ice_gallery", "Room_STOREIN": "ice_gallery",
             "Room_STOREK": "ice_gallery", "Room_BVEST": "ice_gallery", "Room_BHUT": "bath_entry"}
    cols = {"levelId": "Level_C6_SnowInn", "status": "proposal_only_not_installed",
            "coordinates": "Unity room-local, floor top centre, x East, z North, metres",
            "notes": "C6-B1 陈设的碰撞提案（Dressing_B1_*），按实际包围盒；只覆盖玩家走得到的落地件。lead 合并时加进 gen_c6_snowinn.py 的 DRESSING_BLOCKS。",
            "rooms": {}}
    report = {}
    for room, rows in PLACEMENTS.items():
        assert room not in rooms or rooms[room].get("source") == "C6-B1", f"{room} already has another author's dressing"
        w, d = dims[room]
        props, bb, boxes, tris = [], [], [], 0
        for i, (name, x, y, z, yaw) in enumerate(rows):
            lo, hi = bounds(stats[name], x, y, z, yaw)
            assert -w - .04 <= lo[0] and hi[0] <= w + .04 and -d - .04 <= lo[2] and hi[2] <= d + .04, (room, name, lo, hi)
            if lo[1] < 1.6 and name != "B1_StoreBoards" and y < .05:
                for (a, b, c, e) in KEEP[room]:
                    assert not (lo[0] < b and hi[0] > a and lo[2] < e and hi[2] > c), (room, name, lo, hi, (a, b, c, e))
            key = f"{name}_{i + 1:02}"
            props.append(dict(id=key, source=f"props/{name}.blend", position=vec((x, y, z)), yaw=yaw))
            tris += stats[name]["triangles"]
            bb.append(dict(id=key, triangles=stats[name]["triangles"], min=lo, max=hi))
            dx, dy, dz = [b - a for a, b in zip(lo, hi)]
            if name in SOLID and y < .05:
                boxes.append(dict(id="Dressing_B1_" + room[5:] + "_" + key.replace("B1_", ""), type="Block",
                                  center=vec(round((a + b) / 2, 3) for a, b in zip(lo, hi)),
                                  size=vec(round(n, 3) for n in (dx, dy, dz))))
        assert tris <= 25000, (room, tris)
        # keep props other scripts added to this room (e.g. STOREK's SuribachiOnLid from
        # build_village_regray_props.py); only the rows of this table (same source) are rewritten here
        own = {f"props/{name}.blend" for name, *_ in rows}
        props += [item for item in rooms.get(room, {}).get("props", []) if item.get("source") not in own]
        rooms[room] = {"kind": kinds[room], "source": "C6-B1", "props": props}
        if room.startswith("Room_STORE"):
            rooms[room]["windowShoji"] = False      # lead C6-B1 review: the shoji panel by the window read as a paper door
        if boxes:
            cols["rooms"][room] = boxes
        report[room] = {"triangles": tris, "props": bb}
    # Room_BYARD (courtyard mode, no props): its two footprint lanterns are ArtParts bodies; the shell keeps only their
    # light and snow mounds (lead C6-B1 review).
    rooms["Room_BYARD"] = {"source": "C6-B1", "lanternGeometry": False}
    path.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n")
    (INN / "briefs/c6_b1_collision.json").write_text(json.dumps(cols, ensure_ascii=False, indent=2) + "\n")
    (LOGS / "placement.json").write_text(json.dumps({"stats": stats, "rooms": report}, ensure_ascii=False, indent=2) + "\n")


if __name__ == "__main__":
    only = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    stats = {}
    for name, recipe in MODELS.items():
        if only and name not in only:
            continue
        stats[name] = export(name, recipe)
    for name in ("Up_LowGameTable", "Shelf_KyusuTeaTray", "Guest_IndigoFutonFolded", "Service_HungStrawMino"):
        stats[name] = reused(name)
    assert all(0 < v["triangles"] <= 3000 for v in stats.values()), stats
    if not only:
        update(stats)
    print("B1 陈设统计", json.dumps({k: v["triangles"] for k, v in stats.items()}, ensure_ascii=False))
