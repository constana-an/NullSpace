"""顶画中央的 13 间包厢：建模后正交渲染成带透明通道的底稿，再由 paint_dome.py 融进原画。

Blender -b --factory-startup --python-exit-code 1 -P render_dome_boxes.py -- <A|B|C> <out.png> [pixels]（成品用 B、1800）
A 环形眼窗；B 马蹄形剧院俯视图；C 夜空星座。画面单位圆半径 1 = 画芯半径，+Y = 贴图上方。
"""
import json
import math
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Matrix, Vector

layout, out = sys.argv[sys.argv.index("--") + 1:][:2]
extra = sys.argv[sys.argv.index("--") + 3:]
pixels = int(extra[0]) if extra else 820
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene


def lin(hexa):
    c = [int(hexa[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple(v / 12.92 if v < .04045 else ((v + .055) / 1.055) ** 2.4 for v in c) + (1,)


def material(name, color, metal=0.0, rough=.6, glow=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    s = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    s.inputs["Base Color"].default_value = lin(color)
    s.inputs["Metallic"].default_value = metal
    s.inputs["Roughness"].default_value = rough
    if glow:
        s.inputs["Emission Color"].default_value = lin(color)
        s.inputs["Emission Strength"].default_value = glow
    return m


M = {
    "gilt": material("gilt", "C98A35", .55, .42), "dull": material("dull", "7E5324", .4, .55),
    "ivory": material("ivory", "B49A72", 0, .7), "green": material("green", "1F3A34", 0, .6),
    "wine": material("wine", "5C1D1E", 0, .8), "dark": material("dark", "0B0D16", 0, .9),
    "warm": material("warm", "E39A3C", 0, .8, .62), "floor": material("floor", "2B1A14", 0, .8),
    "night": material("night", "0B1A42", 0, .9), "moon": material("moon", "E6CB8C", 0, .8, .72),
    "stage": material("stage", "5A3A1F", 0, .7),
}
I = Matrix.Identity(4)


def mesh(name, verts, faces, mat, at=I, smooth=False):
    me = bpy.data.meshes.new(name)
    me.from_pydata([at @ Vector(v) for v in verts], [], faces)
    me.materials.append(M[mat])
    for p in me.polygons:
        p.use_smooth = smooth
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    return ob


def box(x0, x1, y0, y1, z0, z1, mat, at=I, bevel=.004):
    v = [(x, y, z) for z in (z0, z1) for x, y in ((x0, y0), (x1, y0), (x1, y1), (x0, y1))]
    ob = mesh("box", v, [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], mat, at)
    if bevel:
        mod = ob.modifiers.new("b", "BEVEL")
        mod.width, mod.segments = bevel, 2
    return ob


def tube(points, r, mat, at=I, closed=False, sides=8):
    cu = bpy.data.curves.new("tube", "CURVE")
    cu.dimensions, cu.bevel_depth, cu.bevel_resolution = "3D", r, 3
    sp = cu.splines.new("POLY")
    sp.points.add(len(points) - 1)
    for p, q in zip(sp.points, points):
        p.co = (*(at @ Vector(q)), 1)
    sp.use_cyclic_u = closed
    cu.materials.append(M[mat])
    ob = bpy.data.objects.new("tube", cu)
    scene.collection.objects.link(ob)


def ball(p, r, mat, at=I, flat=.6):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=16, v_segments=10, radius=r)
    me = bpy.data.meshes.new("ball")
    bm.to_mesh(me)
    bm.free()
    for q in me.polygons:
        q.use_smooth = True
    me.materials.append(M[mat])
    ob = bpy.data.objects.new("ball", me)
    ob.matrix_world = Matrix.Translation(at @ Vector(p)) @ Matrix.Diagonal((1, 1, flat, 1))
    scene.collection.objects.link(ob)


def disc(x, y, r, z, mat, at=I, n=64):
    mesh("disc", [(x + r * math.cos(i * math.tau / n), y + r * math.sin(i * math.tau / n), z) for i in range(n)],
         [tuple(range(n))], mat, at)


def number(value, p, size, mat):
    cu = bpy.data.curves.new("n", "FONT")
    cu.body, cu.size, cu.align_x, cu.align_y = str(value), size, "CENTER", "CENTER"
    cu.extrude, cu.offset = .004, .0022
    cu.materials.append(M[mat])
    ob = bpy.data.objects.new("n", cu)
    ob.location = p
    scene.collection.objects.link(ob)


def arch(w, h, n=14):
    """拱形外轮廓，自左下沿拱顶到右下。"""
    r = w / 2
    return [(-r, 0)] + [(-r * math.cos(math.pi * i / n), h - r + r * math.sin(math.pi * i / n)) for i in range(n + 1)] + [(r, 0)]


def loge(x, y, turn, scale, index):
    """一间包厢的正面：栏板朝本地 -Y，拱顶朝 +Y。第 13 间亮灯、幕布拉开，其余半掩。"""
    lit = index == 13
    at = Matrix.Translation((x, y, 0)) @ Matrix.Rotation(turn, 4, "Z") @ Matrix.Scale(scale, 4)
    w, h = .20, .30
    outline = arch(w, h)
    mesh("back", [(a, b, .004) for a, b in outline], [tuple(reversed(range(len(outline))))], "warm" if lit else "dark", at)
    tube([(a, b, .022) for a, b in outline], .0115, "gilt", at)
    tube([(a, b, .012) for a, b in arch(w + .036, h + .018)], .0065, "dull", at)
    # 幕布：竖褶的两幅，亮灯那间收成束
    for s in (-1, 1):
        inner = .034 if lit else (.010 if index % 3 else .026)
        n = 22
        top, bottom = [], []
        for i in range(n + 1):
            u = s * (w / 2 - .006 - (w / 2 - .006 - inner) * i / n)
            z = .014 + .006 * math.sin(i * 1.9)
            lim = h - w / 2 + math.sqrt(max(0, (w / 2 - .005) ** 2 - u * u))
            top.append((u, lim, z))
            gather = .060 if lit else .022
            bottom.append((u + s * gather * i / n, .055, z))
        f = [(i, i + 1, n + 2 + i, n + 1 + i) for i in range(n)]
        if s > 0:
            f = [tuple(reversed(q)) for q in f]
        mesh("drape", top + bottom, f, "wine", at, True)
    for i in range(5):   # 帘头
        u = -.072 + .036 * i
        tube([(u - .018, h - .066, .027), (u, h - .084, .031), (u + .018, h - .066, .027)], .0062, "wine", at)
    # 栏板：上下线脚、绿釉面、小柱
    box(-.122, .122, -.022, .060, .006, .046, "green", at, .010)
    box(-.130, .130, .058, .072, .006, .056, "gilt", at)
    box(-.130, .130, -.034, -.020, .006, .054, "gilt", at)
    for i in range(9):
        u = -.104 + .026 * i
        if abs(u) > .045:
            box(u - .0035, u + .0035, -.016, .054, .040, .052, "gilt", at, .0015)
    ball((0, h + .026, .022), .016, "gilt", at)
    # 13 的徽章放大（复评 2026-12-21：检修道近看发糊）：圆牌和数字都是别间的 1.7 倍，压在栏板上方
    badge = 1.7 if lit else 1.0
    centre = at @ Vector((0, .019 + (.030 if lit else 0), 0))
    disc(centre.x, centre.y, .040 * scale * badge, .052, "warm" if lit else "gilt")
    disc(centre.x, centre.y, .034 * scale * badge, .0535, "dark")
    number(index, (centre.x, centre.y, .0545), (.050 if index < 10 else .044) * scale * badge, "moon" if lit else "ivory")


def horseshoe_labels():
    """Room_LOGE01–12 沿马蹄的顺序：西侧（x<0）从台口到后排，再接东侧从后排到台口。
    断言 12 个编号各出现一次、每侧 6 间，防止两侧重复或方向画反（2026-12-20：东侧曾画反、更早一版两侧都是 1–6）。"""
    level = json.loads((Path(__file__).resolve().parents[5] / "Assets/_Project/Data/Levels/Level_C7_Opera.json").read_text())
    boxes = {int(r["roomId"][-2:]): r["position"] for r in level["rooms"]
             if r["roomId"].startswith("Room_LOGE") and r["roomId"][-2:] != "13"}
    west = sorted((n for n, p in boxes.items() if p["x"] < 0), key=lambda n: -boxes[n]["z"])
    east = sorted((n for n, p in boxes.items() if p["x"] > 0), key=lambda n: boxes[n]["z"])
    labels = west + east
    assert len(west) == len(east) == 6 and sorted(labels) == list(range(1, 13)), labels
    return labels


def ring(r, width, mat, z=.01, a0=0, a1=math.tau, n=160):
    closed = abs(a1 - a0 - math.tau) < 1e-6
    tube([(r * math.cos(a0 + (a1 - a0) * i / n), r * math.sin(a0 + (a1 - a0) * i / n), z) for i in range(n + (not closed))],
         width, mat, closed=closed)


def crescent(x, y, r, z=.02, mat="moon"):
    n = 28
    outer = [(x + r * math.cos(a), y + r * math.sin(a), z) for a in [math.radians(60 + 240 * i / n) for i in range(n + 1)]]
    p, q = Vector(outer[0][:2]), Vector(outer[-1][:2])
    c = Vector((x + .52 * r, y))
    c.y = (p.y + q.y) / 2
    rr = (p - c).length
    a0, a1 = math.atan2(p.y - c.y, p.x - c.x), math.atan2(q.y - c.y, q.x - c.x) % math.tau
    inner = [(c.x + rr * math.cos(a0 + (a1 - a0) * i / n), c.y + rr * math.sin(a0 + (a1 - a0) * i / n), z) for i in range(n + 1)]
    mesh("moon", outer + inner, [(i, i + 1, n + 2 + i, n + 1 + i) for i in range(n)], mat)


def star(x, y, r, points=6):
    n = points * 2
    v = [(x + (r if i % 2 == 0 else r * .3) * math.sin(i * math.tau / n), y + (r if i % 2 == 0 else r * .3) * math.cos(i * math.tau / n), .012) for i in range(n)]
    mesh("star", v + [(x, y, .022)], [(i, n, (i + 1) % n) for i in range(n)], "gilt")


if layout == "A":
    ring(.965, .012, "gilt")
    for i in range(13):
        a = -math.pi / 2 + (i + 1) * math.tau / 13   # 13 号落在正下方
        loge(.60 * math.cos(a), .60 * math.sin(a), a - math.pi / 2, 1.14, i + 1)
    ring(.52, .011, "dull")
    ring(.49, .006, "gilt")
    crescent(0, 0, .17)
    for i in range(13):
        a = math.tau * i / 13
        star(.36 * math.cos(a), .36 * math.sin(a), .036, 4)
elif layout == "B":
    ring(.972, .010, "gilt")
    # 池座：三段弧形座排，中间留走道
    disc(0, 0, .50, .002, "floor")
    ring(.515, .010, "gilt", a0=math.radians(143), a1=math.radians(397))
    for j, r in enumerate((.20, .275, .35, .425)):
        count = 9 + 4 * j
        for i in range(count):
            a = math.radians(-90 + (i / (count - 1) - .5) * 200)
            if abs(math.cos(a) * r) < .030:
                continue
            at = Matrix.Translation((r * math.cos(a), r * math.sin(a) - .02, 0)) @ Matrix.Rotation(a + math.pi / 2, 4, "Z")
            box(-.023, .023, -.018, .014, .004, .022, "wine", at, .007)
            box(-.025, .025, -.026, -.016, .004, .032, "dull", at, .004)
    # 编号照关卡里的包厢摆：i=0 在西侧靠台口，顺着马蹄走到 i=11 东侧靠台口（贴图上方 = 台口 = 关卡 +Z）
    labels = horseshoe_labels()
    for i in range(12):
        a = math.radians(-90 + (i - 5.5) * 23.2)
        loge(.575 * math.cos(a), .575 * math.sin(a), a - math.pi / 2, 1.0, labels[i])
    # 台口、夜景幕和月牙
    box(-.215, .215, .16, .24, .004, .030, "stage", bevel=.006)
    mesh("sky", [(-.2, .24, .006), (.2, .24, .006), (.2, .70, .006), (-.2, .70, .006)], [(0, 1, 2, 3)], "night")
    crescent(.0, .50, .085, .016)
    for x, y, r in ((-.11, .60, .018), (.10, .62, .014), (-.10, .40, .013), (.12, .42, .018), (.02, .65, .011)):
        star(x, y, r, 4)
    for s in (-1, 1):
        box(s * .225 - .022, s * .225 + .022, .17, .68, .004, .05, "gilt", bevel=.01)
        n = 18
        v = [(s * (.20 - .085 * i / n * (1 - .0 * k)), y, .02 + .012 * math.sin(i * 1.7)) for k, y in ((0, .70), (1, .25)) for i in range(n + 1)]
        f = [(i, i + 1, n + 2 + i, n + 1 + i) for i in range(n)]
        mesh("leg", v, f if s < 0 else [tuple(reversed(q)) for q in f], "wine", smooth=True)
    tube([(-.25 * math.cos(math.pi * i / 24), .68 + .075 * math.sin(math.pi * i / 24), .03) for i in range(25)], .017, "gilt")
    for i in range(6):
        u = -.15 + .06 * i
        tube([(u - .03, .69, .04), (u, .655, .045), (u + .03, .69, .04)], .011, "wine")
    # 第 13 间：不在马蹄圈上，独自挂在台口东侧的高处
    loge(.400, .605, math.radians(-14), .84, 13)
    tube([(.315, .60, .02), (.262, .55, .02)], .006, "gilt")
else:
    points = [(-.78, .10), (-.60, .42), (-.30, .62), (-.36, .20), (-.62, -.28), (-.34, -.52), (-.12, -.16), (.06, .34),
              (.28, .66), (.36, .10), (.16, -.56), (.46, -.36), (.74, .30)]
    order = [0, 1, 2, 7, 8, 9, 6, 3, 4, 5, 10, 11]
    ring(.965, .010, "gilt")
    for a, b in zip(order, order[1:]):
        tube([(*points[a], .006), (*points[b], .006)], .0045, "dull")
    for k, i in enumerate(order):
        loge(points[i][0], points[i][1] - .12, 0, .82, k + 1)
    loge(points[12][0], points[12][1] - .13, 0, .92, 13)
    for i in range(60):
        a, r = i * 2.39996, .93 * math.sqrt((i + .5) / 60)
        x, y = r * math.cos(a), r * math.sin(a)
        if all((x - p) ** 2 + (y - q) ** 2 > .03 for p, q in points):
            star(x, y, .011 + .012 * ((i * 7) % 5) / 5, 4)

if layout != "B":
    disc(0, 0, .985, -.004, "night", n=160)
else:
    disc(0, 0, .985, -.004, "night", n=160)
    for i in range(46):
        a, r = i * 2.39996, .95 * math.sqrt((i + .5) / 46)
        x, y = r * math.cos(a), r * math.sin(a)
        if r > .9 or (abs(x) > .30 and y > .55 and not .28 < x < .56):
            star(x, y, .012 + .004 * (i % 3), 4)

light = bpy.data.objects.new("key", bpy.data.lights.new("key", "SUN"))
light.data.energy, light.data.angle, light.data.color = 3.0, .12, (1, .80, .55)
light.rotation_euler = (math.radians(38), math.radians(-34), 0)
scene.collection.objects.link(light)
world = bpy.data.worlds.new("w")
world.use_nodes = True
bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
bg.inputs[0].default_value, bg.inputs[1].default_value = (.62, .58, .62, 1), .55
scene.world = world
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
cam.data.type, cam.data.ortho_scale = "ORTHO", 2.0
cam.location = (0, 0, 4)
scene.collection.objects.link(cam)
scene.camera = cam
r = scene.render
r.engine, r.film_transparent = "CYCLES", True
r.resolution_x = r.resolution_y = pixels
r.resolution_percentage = 100
r.image_settings.file_format, r.image_settings.color_mode = "PNG", "RGBA"
scene.view_settings.view_transform = "Standard"
scene.cycles.samples, scene.cycles.use_denoising = 96, True
r.filepath = str(Path(out).resolve())
bpy.ops.render.render(write_still=True)
