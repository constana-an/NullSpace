"""第 13 号支线的小件：票柱、票盘架、13 号包厢挂柜与柜门、顶画镜框（衣帽间 13 号格 2026-12-20 起是北墙那排的一格，不再有专门的门）。

/Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 -P build_side13.py [-- preview_dir]

坐标：X 东、Y 北、Z 高，正面朝 -Y，原点在各件落点中心（Unity 侧按灰盒件的包围盒摆放，灰盒移位时整件跟着走）。
灰盒尺寸来自 gen_c7_opera.py：票柱 .20×.20×.90，票盘架 .40×.40×1.00，挂柜 .66×.38×.70（内口 ±.21、.10–.55），
柜门 .42×.45×.10。五件共用一套 2048 图集：颜色（含接触暗部与边缘磨损）、法线、金属/AO/光滑度。
"""
import math
import sys
from pathlib import Path

import bmesh
import bpy
import numpy as np
from mathutils import Vector

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))
from geometry import Mesh  # noqa: E402

ROOT = HERE.parents[4]
OUT = ROOT / "Assets/_Project/Art/Chapter7/OperaKit/side13"
WALNUT_MAPS = ROOT / "Assets/_Project/Art/Chapter7/OperaKit/M1b"
OUT.mkdir(parents=True, exist_ok=True)
ATLAS = 2048
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

WOOD, EDGE, GILT, IRON, VELVET = "Walnut", "Edge", "Gilt", "Enamel", "Velvet"


# ------------------------------------------------------------------ 几何

def board(m, x0, x1, y0, y1, z0, z1, mat=WOOD, bevel=.004, grain=2):
    size = (x1 - x0, y1 - y0, z1 - z0)
    m.box(((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), size, mat, bevel=min(bevel, .34 * min(size)), grain_axis=grain)


def sweep(m, half, profile, mat, z0=0.0, sides=(0, 1, 2, 3), half_y=None):
    """沿矩形四边扫一圈线脚；profile 为 (外伸, 高) 折线，转角 45° 斜接。sides：0 南 1 东 2 北 3 西。"""
    hy = half if half_y is None else half_y
    corner = [(-1, -1), (1, -1), (1, 1), (-1, 1)]
    for s in sides:
        a, b = corner[s], corner[(s + 1) % 4]
        verts = [(c[0] * (half + o), c[1] * (hy + o), z0 + z) for c in (a, b) for o, z in profile]
        n = len(profile)
        uv, faces = [], []
        run = [0.0]
        for (o, z), (p, q) in zip(profile, profile[1:]):
            run.append(run[-1] + math.hypot(p - o, q - z))
        length = 2 * (half if s % 2 == 0 else hy)
        for i in range(n - 1):
            faces.append((i, n + i, n + i + 1, i + 1))
            uv.append([(run[i], 0), (run[i], length), (run[i + 1], length), (run[i + 1], 0)])
        m.part(verts, faces, mat, uvs=uv)


def panel(m, centre, axis, sign, w, h, field=WOOD, inset=.010, line=True):
    """镶板：先一圈退进的边、再一块抬起的芯板，外加一道细金线。贴在 axis 朝 sign 的面上。"""
    def put(cu, cz, su, sz, d0, d1, mat, bevel, grain):
        u, v = centre[0] + cu, centre[2] + cz
        depth = centre[1] + sign * (d0 + d1) / 2
        c = (u, depth, v) if axis == 1 else (depth, u, v)
        size = (su, d1 - d0, sz) if axis == 1 else (d1 - d0, su, sz)
        m.box(c, size, mat, bevel=min(bevel, .34 * min(size)), grain_axis=grain)
    cross = 0 if axis == 1 else 1
    t = min(.018, w * .12)
    for k in (-1, 1):
        put(k * (w / 2 - t / 2), 0, t, h - .0004, -.004, inset, EDGE, .0035, 2)
        put(0, k * (h / 2 - t / 2), w - 2 * t - .0012, t, -.004, inset * .94, EDGE, .0035, cross)
    put(0, 0, w - 2 * t - .020, h - 2 * t - .020, -.004, inset * .72, field, .006, 2)
    if line:
        a, b, g = w / 2 - t - .0055, h / 2 - t - .0055, .0032
        for k in (-1, 1):
            put(k * a, 0, g, 2 * b + g, -.003, .0032, GILT, 0, 2)
            put(0, k * b, 2 * a - g - .0008, g, -.003, .0030, GILT, 0, cross)


def plaque(m, y, z, w, h, enamel=True):
    """号牌：铜框、深色搪瓷底（enamel=False：整块铜，中间略凹，刻字）。数字由 Unity 放（不导出文字）。"""
    board(m, -w / 2, w / 2, y - .010, y + .004, z - h / 2, z + h / 2, GILT, .004, 0)
    if enamel:
        board(m, -w * .44, w * .44, y - .0125, y - .004, z - h * .42, z + h * .42, IRON, .002, 0)
    for s in (-1, 1):
        for t in (-1, 1):
            m.lathe_y((s * w * .465, y - .0095, z + t * h * .455), .0034, .0022, GILT)


def lathe_y(self, p, r, depth, mat, n=10):
    """小钉帽，朝 -Y。"""
    x, y, z = p
    verts = [(x + r * math.cos(i * math.tau / n), y, z + r * math.sin(i * math.tau / n)) for i in range(n)]
    verts += [(x + .6 * r * math.cos(i * math.tau / n), y - depth, z + .6 * r * math.sin(i * math.tau / n)) for i in range(n)]
    faces = [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)] + [tuple(range(n, 2 * n))]
    self.part(verts, faces, mat, smooth=True)


Mesh.lathe_y = lathe_y


def box(self, center, size, material, bevel=0, grain_axis=2, **_):
    """同 geometry.Mesh.box，但倒角显式给圆弧剖面（算子默认 profile=0 会压出零面积面）。"""
    half = [v / 2 for v in size]
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=2)
    for v in bm.verts:
        v.co = [c + a * h for c, a, h in zip(center, v.co, half)]
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, offset_type="OFFSET", segments=2, profile=.5, affect="EDGES",
                        clamp_overlap=True)
    bm.verts.index_update()
    faces, uvs = [], []
    for f in bm.faces:
        f.normal_update()
        axis = max(range(3), key=lambda i: abs(f.normal[i]))
        across, along = ((1, 2), (0, 2), (0, 1))[axis]
        if across == grain_axis:
            across, along = along, across
        faces.append(tuple(v.index for v in f.verts))
        uvs.append([(v.co[across], v.co[along]) for v in f.verts])
    verts = [v.co.copy() for v in bm.verts]
    bm.free()
    self.part(verts, faces, material, uvs=uvs)


Mesh.box = box


def spin(m, p, rings, mat, n=20, axis="z"):
    """rings：(沿轴, 半径)。首尾封口。axis='y' 时轴向 -Y。"""
    def at(a, r, i):
        c, s = r * math.cos(i * math.tau / n), r * math.sin(i * math.tau / n)
        return (p[0] + c, p[1] + s, p[2] + a) if axis == "z" else (p[0] + c, p[1] - a, p[2] + s)
    verts = [at(a, r, i) for a, r in rings for i in range(n)]
    faces = [tuple(reversed(range(n)))]
    for k in range(len(rings) - 1):
        faces += [(k * n + i, k * n + (i + 1) % n, (k + 1) * n + (i + 1) % n, (k + 1) * n + i) for i in range(n)]
    faces.append(tuple(range(len(verts) - n, len(verts))))
    m.part(verts, faces, mat, uv_scale=.4, smooth=True)


def seat_post():
    """过道座边的票柱：方底座、镶板柱身、托住号牌的柱头、带铜沿的小票台（z=.90）。"""
    m = Mesh()
    board(m, -.113, .113, -.113, .113, 0, .062, EDGE, .005, 0)
    sweep(m, .080, [(.030, .060), (.030, .072), (.020, .078), (.013, .092), (.004, .100), (-.004, .101)], WOOD)
    sweep(m, .080, [(.010, .0925), (.0162, .0955), (.0075, .0985)], GILT)
    board(m, -.078, .078, -.078, .078, .055, .700, WOOD, .006)
    for axis in (0, 1):
        for s in (-1, 1):
            panel(m, (0, s * .078, .395), axis, s, .118, .520)
    sweep(m, .078, [(-.002, .672), (.006, .676), (.009, .686), (.018, .694), (.018, .702), (-.004, .703)], GILT)
    board(m, -.094, .094, -.094, .094, .698, .858, WOOD, .005, 0)
    for s in (-1, 1):
        panel(m, (0, s * .094, .778), 0, s, .140, .118, inset=.007)
    panel(m, (0, .094, .778), 1, 1, .140, .118, inset=.007)
    # 评审 2026-12-21：铜牌刻字不抢眼；复评：约旧牌的三分之二，过道 3–4 m 外读得出
    plaque(m, -.094, .770, .105, .082, enamel=False)
    sweep(m, .094, [(-.002, .846), (.004, .850), (.006, .860), (.016, .872), (.018, .884), (.018, .894), (.013, .8985), (-.030, .8985)], EDGE)
    board(m, -.085, .085, -.085, .085, .856, .8975, WOOD, .002, 0)
    sweep(m, .0955, [(.0, .896), (.0, .9095), (.002, .9125), (.006, .9125), (.008, .9095), (.008, .896)], GILT)
    return m


def ticket_stand():
    """池座门边的票盘架：小柜身四面镶板，盘口三面低铜栏，前口敞开（z=1.00）。"""
    m = Mesh()
    board(m, -.212, .212, -.212, .212, 0, .070, EDGE, .006, 0)
    sweep(m, .180, [(.028, .068), (.028, .084), (.018, .092), (.010, .108), (.003, .114), (-.004, .115)], WOOD)
    board(m, -.170, .170, -.170, .170, .060, .930, WOOD, .004)
    for sx in (-1, 1):
        for sy in (-1, 1):
            board(m, sx * .165 - .018, sx * .165 + .018, sy * .165 - .018, sy * .165 + .018, .112, .922, EDGE, .005)
    for axis in (0, 1):
        for s in (-1, 1):
            panel(m, (0, s * .170, .405), axis, s, .280, .530)
            if not (axis == 1 and s < 0):
                panel(m, (0, s * .170, .815), axis, s, .280, .180, inset=.008)
    board(m, -.146, .146, -.188, -.165, .735, .915, EDGE, .004, 0)
    plaque(m, -.188, .832, .154, .105, enamel=False)
    sweep(m, .180, [(-.004, .906), (.006, .910), (.009, .926), (.022, .944), (.026, .960), (.026, .982), (.020, .9975), (-.050, .9975)], WOOD)
    sweep(m, .180, [(.0245, .966), (.0285, .971), (.0245, .976)], GILT)
    board(m, -.150, .150, -.150, .150, .920, .9945, VELVET, .002, 0)
    # 铜栏：两侧和靠墙一侧
    r = .186
    for sx in (-1, 1):
        for y in (-.150, -.02, .186):
            spin(m, (sx * r, y, .995), [(0, .010), (.006, .010), (.010, .005), (.030, .0062), (.044, .0045), (.050, .0085), (.058, .0085), (.064, .003)], GILT, 12)
    spin(m, (0, r, .995), [(0, .010), (.006, .010), (.010, .005), (.030, .0062), (.044, .0045), (.046, .004)], GILT, 12)
    rail = .0048
    for sx in (-1, 1):
        m.box((sx * r, .0145, 1.0405), (2 * rail, .329, 2 * rail), GILT, bevel=.0015, grain_axis=1)
    m.box((0, r, 1.0405), (.372, 2 * rail, 2 * rail), GILT, bevel=.0015, grain_axis=0)
    return m


def box_case():
    """13 号包厢的壁柜：口内衬绒，两侧立梃夹住升降门；拱形顶板上一弯月牙，门升起时把它盖住。"""
    m = Mesh()
    back, front, inner, half = .196, -.188, .212, .330
    board(m, -half, half, front, back, .034, .098, WOOD, .004, 0)
    sweep(m, half, [(-.040, .0), (-.020, .004), (-.012, .016), (.0, .026), (.004, .036), (.004, .046), (-.004, .048)], EDGE,
          half_y=.188, sides=(0, 1, 3))
    board(m, -.30, .30, -.150, back, .002, .030, WOOD, .003, 0)
    for s in (-1, 1):
        x0, x1 = sorted((s * inner, s * half))
        board(m, x0, x1, front, back, .094, .556, WOOD, .003)
        # 立梃在柜脸前抬出，门沿它内侧的铜槽上下走
        a, b = sorted((s * .222, s * .328))
        board(m, a, b, -.282, front + .004, .004, .735, WOOD, .006)
        panel(m, ((a + b) / 2, -.282, .325), 1, -1, .078, .440, inset=.008)
        panel(m, ((a + b) / 2, -.282, .640), 1, -1, .078, .120, inset=.008, line=False)
        board(m, *sorted((s * .2125, s * .2235)), -.272, -.200, .090, .728, GILT, .0015)
        spin(m, ((a + b) / 2, -.235, .733), [(0, .036), (.008, .036), (.014, .022), (.022, .024), (.040, .030), (.056, .024), (.066, .010), (.074, .011), (.082, .004)], GILT, 20)
    board(m, -half, half, front, back, .552, .690, WOOD, .003, 0)
    board(m, -.336, .336, -.196, back, .687, .707, EDGE, .005, 0)
    # 拱形顶板
    n = 28
    pts = [(-.218, .684)] + [(-.218 * math.cos(math.pi * i / n), .752 + .150 * math.sin(math.pi * i / n)) for i in range(n + 1)] + [(.218, .684)]
    k = len(pts)
    verts = [(x, y, z) for y in (-.186, -.156) for x, z in pts]
    faces = [tuple(range(k)), tuple(reversed(range(k, 2 * k)))] + [(i, k + i, k + (i + 1) % k, (i + 1) % k) for i in range(k)]
    m.part(verts, faces, WOOD)
    rim, arc = [], pts[1:-1]
    for i, (x, z) in enumerate(arc):
        t = Vector((arc[min(i + 1, n)][0] - arc[max(i - 1, 0)][0], arc[min(i + 1, n)][1] - arc[max(i - 1, 0)][1])).normalized()
        nrm = (-t.y, t.x)
        rim.append([(x + nrm[0] * o, y, z + nrm[1] * o) for o, y in ((-.016, -.193), (-.006, -.198), (.006, -.194), (.008, -.184), (.008, -.152), (-.016, -.152))])
    w = len(rim[0])
    verts = [p for ring in rim for p in ring]
    faces = [(i * w + j, i * w + (j + 1) % w, (i + 1) * w + (j + 1) % w, (i + 1) * w + j) for i in range(n) for j in range(w)]
    faces += [tuple(reversed(range(w))), tuple(range(n * w, n * w + w))]
    m.part(verts, faces, EDGE)
    # 月牙：厚 5 mm 的镀金片
    r, cx, cz, q = .046, 0, .785, 26
    outer = [(cx + r * math.cos(a), cz + r * math.sin(a)) for a in [math.radians(58 + 244 * i / q) for i in range(q + 1)]]
    c = Vector((cx + .50 * r, (outer[0][1] + outer[-1][1]) / 2))
    a0 = math.atan2(outer[0][1] - c.y, outer[0][0] - c.x)
    a1 = math.atan2(outer[-1][1] - c.y, outer[-1][0] - c.x) % math.tau
    rr = math.hypot(outer[0][0] - c.x, outer[0][1] - c.y)
    inside = [(c.x + rr * math.cos(a0 + (a1 - a0) * i / q), c.y + rr * math.sin(a0 + (a1 - a0) * i / q)) for i in range(1, q)]
    loop = outer + inside[::-1]
    verts = [(x, y, z) for y in (-.1915, -.184) for x, z in loop]
    k = len(loop)
    cap = [(i, i + 1, k - i - 1, (k - i) % k) for i in range(1, q - 1)] + [(0, 1, k - 1), (q - 1, q, q + 1)]
    faces = cap + [tuple(k + v for v in reversed(f)) for f in cap] + [(i, k + i, k + (i + 1) % k, (i + 1) % k) for i in range(k)]
    m.part(verts, faces, GILT)
    # 内衬
    board(m, -inner - .002, inner + .002, .150, .190, .096, .556, VELVET, 0, 0)
    for s in (-1, 1):
        board(m, *sorted((s * .2055, s * (inner + .003))), -.180, .152, .0985, .5515, VELVET, .001)
    board(m, -.206, .206, -.180, .152, .5455, .5535, VELVET, .001, 0)
    return m


def leaf(knob_x, gilt_line):
    """升降小门，原点在门中心，运动盒 .42×.45×.10。"""
    m = Mesh()
    w, h = .416, .444
    board(m, -w / 2, w / 2, -.030, .042, -h / 2, h / 2, WOOD, .003)
    s = .052
    for k in (-1, 1):
        board(m, *sorted((k * w / 2, k * (w / 2 - s))), -.043, -.026, -h / 2, h / 2, EDGE, .004)
        board(m, -w / 2 + s + .0006, w / 2 - s - .0006, -.0418, -.026, *sorted((k * h / 2, k * (h / 2 - s))), EDGE, .004, 0)
    panel(m, (0, -.030, 0), 1, -1, w - 2 * s - .004, h - 2 * s - .004, inset=.009, line=gilt_line)
    spin(m, (knob_x, -.042, 0), [(0, .013), (.003, .013), (.005, .006), (.012, .006), (.018, .014), (.026, .015), (.031, .010), (.033, .004)], GILT, 18, "y")
    return m


def dome_frame():
    """顶画镜框：径向 1.78–1.87 m 的凹圆线脚加一圈珠饰；正面朝 -Y，原点在圆心。"""
    m = Mesh()
    prof = [(1.764, -.052), (1.768, -.066), (1.780, -.072), (1.790, -.066), (1.794, -.050), (1.806, -.046), (1.822, -.060),
            (1.842, -.086), (1.862, -.090), (1.876, -.078), (1.880, -.056), (1.872, -.030), (1.850, .024), (1.790, .024)]
    n, k = 144, len(prof)
    verts = [(r * math.cos(i * math.tau / n), y, r * math.sin(i * math.tau / n)) for i in range(n) for r, y in prof]
    run = [0.0]
    for (a, b), (c, d) in zip(prof, prof[1:]):
        run.append(run[-1] + math.hypot(c - a, d - b))
    faces, uv = [], []
    for i in range(n):
        j = (i + 1) % n
        u0, u1 = i * math.tau * 1.82 / n, (i + 1) * math.tau * 1.82 / n
        for q in range(k - 1):
            faces.append((i * k + q, i * k + q + 1, j * k + q + 1, j * k + q))
            uv.append([(u0, run[q]), (u0, run[q + 1]), (u1, run[q + 1]), (u1, run[q])])
    m.part(verts, faces, GILT, uvs=uv, smooth=True)
    for i in range(104):
        a = i * math.tau / 104
        spin(m, (1.8015 * math.cos(a), -.041, 1.8015 * math.sin(a)), [(0, .0130), (.006, .0150), (.0125, .0120), (.017, .0050)], GILT, 8, "y")
    return m


def dome_disc():
    m = Mesh()
    n, r = 144, 1.774
    verts = [(0, -.048, 0)] + [(r * math.cos(i * math.tau / n), -.048, r * math.sin(i * math.tau / n)) for i in range(n)]
    uv0 = [(.5 + x / 3.56, .5 + z / 3.56) for x, _, z in verts]
    faces = [(0, 1 + i, 1 + (i + 1) % n) for i in range(n)]
    m.part(verts, faces, "Fresco", uvs=[[uv0[i] for i in f] for f in faces])
    return m


# ------------------------------------------------------------------ 材质（烘焙源）

def lin(h):
    c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple(v / 12.92 if v < .04045 else ((v + .055) / 1.055) ** 2.4 for v in c) + (1,)


class Graph:
    def __init__(self, mat):
        self.t = mat.node_tree
        self.n, self.l = self.t.nodes, self.t.links

    def node(self, kind, **props):
        n = self.n.new(kind)
        for k, v in props.items():
            setattr(n, k, v)
        return n

    def math(self, op, a, b, clamp=False):
        n = self.node("ShaderNodeMath", operation=op, use_clamp=clamp)
        for s, v in zip(n.inputs, (a, b)):
            if isinstance(v, (int, float)):
                s.default_value = v
            else:
                self.l.new(v, s)
        return n.outputs[0]

    def mix(self, f, a, b, blend="MIX"):
        n = self.node("ShaderNodeMix", data_type="RGBA", blend_type=blend)
        for s, v in zip((n.inputs[0], n.inputs[6], n.inputs[7]), (f, a, b)):
            if isinstance(v, (int, float, tuple)):
                s.default_value = v
            else:
                self.l.new(v, s)
        return n.outputs[2]


def image(path, data=False):
    im = bpy.data.images.load(str(path), check_existing=True)
    if data:
        im.colorspace_settings.name = "Non-Color"
    return im


def bake_material(name):
    """每种面料给出 color / rough / metal 三个输出和一个带法线的 BSDF。"""
    m = bpy.data.materials.new("SRC_" + name)
    m.use_nodes = True
    g = Graph(m)
    bsdf = next(n for n in g.n if n.type == "BSDF_PRINCIPLED")
    uv = g.node("ShaderNodeUVMap", uv_map="Source").outputs[0]
    pos = g.node("ShaderNodeTexCoord").outputs["Object"]
    ao = g.node("ShaderNodeAmbientOcclusion", samples=24)
    ao.inputs["Distance"].default_value = .10
    occ = ao.outputs["AO"]
    bev = g.node("ShaderNodeBevel", samples=12)
    bev.inputs["Radius"].default_value = .006
    geo = g.node("ShaderNodeNewGeometry")
    dot = g.node("ShaderNodeVectorMath", operation="DOT_PRODUCT")
    g.l.new(bev.outputs[0], dot.inputs[0])
    g.l.new(geo.outputs["Normal"], dot.inputs[1])
    edge = g.math("MULTIPLY", g.math("SUBTRACT", 1.0, dot.outputs["Value"]), 5.0, True)
    cloud = g.node("ShaderNodeTexNoise")
    cloud.inputs["Scale"].default_value, cloud.inputs["Detail"].default_value = 9, 5
    g.l.new(pos, cloud.inputs["Vector"])
    soft = cloud.outputs[0]
    wear = g.math("MULTIPLY", edge, g.math("MULTIPLY", g.math("SUBTRACT", soft, .30), 2.2, True), True)
    normal = None
    if name in (WOOD, EDGE):
        tex = g.node("ShaderNodeTexImage", image=image(WALNUT_MAPS / "T_Opera_M1b_Walnut.png"))
        nrm = g.node("ShaderNodeTexImage", image=image(WALNUT_MAPS / "T_Opera_M1b_Walnut_N.png", True))
        msk = g.node("ShaderNodeTexImage", image=image(WALNUT_MAPS / "T_Opera_M1b_Walnut_Mask.png", True))
        for t in (tex, nrm, msk):
            g.l.new(uv, t.inputs[0])
        tint = (.76, .74, .71, 1) if name == WOOD else (.60, .57, .54, 1)
        color = g.mix(1.0, tex.outputs[0], tint, "MULTIPLY")
        color = g.mix(g.math("MULTIPLY", wear, .55), color, lin("A97A4E"))
        rough = g.math("SUBTRACT", 1.0, g.math("MULTIPLY", msk.outputs[1], .60))
        rough = g.math("ADD", rough, g.math("MULTIPLY", soft, .10))
        metal = 0.0
        nm = g.node("ShaderNodeNormalMap", uv_map="Source")
        nm.inputs["Strength"].default_value = .55
        g.l.new(nrm.outputs[0], nm.inputs["Color"])
        normal = nm.outputs[0]
    elif name == GILT:
        color = g.mix(g.math("MULTIPLY", g.math("SUBTRACT", soft, .28), 1.8, True), lin("8A6434"), lin("D3A765"))
        color = g.mix(g.math("MULTIPLY", wear, .8), color, lin("F0D09A"))
        rough = g.math("SUBTRACT", g.math("ADD", .30, g.math("MULTIPLY", soft, .34)), g.math("MULTIPLY", wear, .12))
        metal = .62
    elif name == IRON:
        color = g.mix(g.math("MULTIPLY", soft, .6), lin("1B222B"), lin("2B333D"))
        rough, metal = g.math("ADD", .28, g.math("MULTIPLY", soft, .25)), .10
    else:
        fine = g.node("ShaderNodeTexNoise")
        fine.inputs["Scale"].default_value, fine.inputs["Detail"].default_value = 420, 2
        g.l.new(pos, fine.inputs["Vector"])
        color = g.mix(fine.outputs[0], lin("34131A"), lin("5E2630"))
        rough, metal = g.math("ADD", .78, g.math("MULTIPLY", soft, .12)), 0.0
    grime = g.math("ADD", .48, g.math("MULTIPLY", occ, .52))
    color = g.mix(1.0, color, g_grey(g, grime), "MULTIPLY")
    if normal is not None:
        g.l.new(normal, bsdf.inputs["Normal"])
    emit = g.node("ShaderNodeEmission")
    out = next(n for n in g.n if n.type == "OUTPUT_MATERIAL")
    target = g.node("ShaderNodeTexImage")
    g.n.active = target
    return dict(mat=m, g=g, bsdf=bsdf, emit=emit, out=out, target=target, color=color, rough=rough, metal=metal, ao=occ)


def g_grey(g, v):
    n = g.node("ShaderNodeCombineColor")
    for s in n.inputs[:3]:
        g.l.new(v, s)
    return n.outputs[0]


def build_object(name, mesh, mats):
    me = bpy.data.meshes.new(name)
    me.from_pydata(mesh.verts, [], mesh.faces)
    slots = sorted(set(mesh.materials))
    for s in slots:
        me.materials.append(mats[s])
    layer = me.uv_layers.new(name="Source")
    for p, mat, smooth, uvs in zip(me.polygons, mesh.materials, mesh.smooth, mesh.uvs):
        p.material_index, p.use_smooth = slots.index(mat), smooth
        for li, uv in zip(p.loop_indices, uvs):
            layer.data[li].uv = uv
    bm = bmesh.new()
    bm.from_mesh(me)
    # 封闭件统一外向；开口线脚已按外向给出
    parts, seen = [], set()
    for f in bm.faces:
        if f in seen:
            continue
        stack, group = [f], []
        seen.add(f)
        while stack:
            q = stack.pop()
            group.append(q)
            for e in q.edges:
                for o in e.link_faces:
                    if o not in seen:
                        seen.add(o)
                        stack.append(o)
        parts.append(group)
    for group in parts:
        if all(len(e.link_faces) == 2 for f in group for e in f.edges):
            bmesh.ops.recalc_face_normals(bm, faces=group)
            o = group[0].verts[0].co.copy()
            volume = sum((f.verts[0].co - o).dot((f.verts[k].co - o).cross(f.verts[k + 1].co - o))
                         for f in group for k in range(1, len(f.verts) - 1))
            if volume < 0:
                bmesh.ops.reverse_faces(bm, faces=group)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4], ngon_method="EAR_CLIP")
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    return ob


def select(*obs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in obs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]


SETS = {"SeatPost": seat_post(), "TicketStand": ticket_stand(), "BoxCase": box_case(), "BoxCaseDoor": leaf(.150, True),
        "DomeFrame": dome_frame()}
sources = {n: bake_material(n) for n in (WOOD, EDGE, GILT, IRON, VELVET)}
mats = {n: s["mat"] for n, s in sources.items()}
objects = {n: build_object("SM_C7_Side13_" + n, m, mats) for n, m in SETS.items()}

# ---- 图集
for ob in objects.values():
    ob.data.uv_layers.new(name="UVMap")
    ob.data.uv_layers.active = ob.data.uv_layers["UVMap"]
select(*objects.values())
bpy.ops.object.mode_set(mode="EDIT")
bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.uv.smart_project(angle_limit=math.radians(50), island_margin=0, area_weight=.2, correct_aspect=True)
bpy.ops.uv.select_all(action="SELECT")
bpy.ops.uv.average_islands_scale()
bpy.ops.uv.pack_islands(rotate=True, margin_method="FRACTION", margin=3.0 / ATLAS, shape_method="AABB")
bpy.ops.object.mode_set(mode="OBJECT")

# ---- 烘焙：分件挪开，互不遮蔽
for i, ob in enumerate(objects.values()):
    ob.location.x = i * 6
scene.render.engine = "CYCLES"
try:
    prefs = bpy.context.preferences.addons["cycles"].preferences
    prefs.compute_device_type = "METAL"
    prefs.get_devices()
    for d in prefs.devices:
        d.use = True
    scene.cycles.device = "GPU"
except Exception as e:  # noqa: BLE001
    print("CPU bake:", e)
scene.world = bpy.data.worlds.new("w")
scene.render.bake.margin = 6


def bake(label, kind, samples, data=True):
    im = bpy.data.images.new(label, ATLAS, ATLAS, alpha=False, float_buffer=True, is_data=data)
    scene.cycles.samples = samples
    for s in sources.values():
        g = s["g"]
        s["target"].image = im
        g.n.active = s["target"]
        if kind == "NORMAL":
            g.l.new(s["bsdf"].outputs[0], s["out"].inputs[0])
            continue
        g.l.new(s["emit"].outputs[0], s["out"].inputs[0])
        v = s[kind]
        for link in list(s["emit"].inputs[0].links):
            g.l.remove(link)
        if isinstance(v, float):
            s["emit"].inputs[0].default_value = (v, v, v, 1)
        else:
            g.l.new(v, s["emit"].inputs[0])
    for i, ob in enumerate(objects.values()):
        select(ob)
        bpy.ops.object.bake(type="NORMAL" if kind == "NORMAL" else "EMIT", use_clear=i == 0, margin=6)
    a = np.empty(ATLAS * ATLAS * 4, dtype=np.float32)
    im.pixels.foreach_get(a)
    bpy.data.images.remove(im)
    return a.reshape(ATLAS, ATLAS, 4)


def save(name, a, srgb=False):
    if srgb:
        rgb = np.clip(a[:, :, :3], 0, 1)
        a = a.copy()
        a[:, :, :3] = np.where(rgb <= .0031308, rgb * 12.92, 1.055 * rgb ** (1 / 2.4) - .055)
    im = bpy.data.images.new(name, ATLAS, ATLAS, alpha=True, is_data=True)
    im.alpha_mode = "CHANNEL_PACKED"
    im.pixels.foreach_set(np.clip(a, 0, 1).astype(np.float32).ravel())
    im.filepath_raw, im.file_format = str(OUT / f"{name}.png"), "PNG"
    im.save()
    bpy.data.images.remove(im)


color = bake("c", "color", 48)
color[:, :, 3] = 1
save("T_Opera_Side13", color, True)
normal = bake("n", "NORMAL", 16)
normal[:, :, 3] = 1
save("T_Opera_Side13_N", normal)
rough, metal, occ = bake("r", "rough", 24), bake("m", "metal", 1), bake("a", "ao", 48)
save("T_Opera_Side13_Mask", np.dstack([metal[:, :, 0], occ[:, :, 0], np.zeros_like(occ[:, :, 0]), 1 - rough[:, :, 0]]))

# ---- 换成成品材质、导出
final = bpy.data.materials.new("M_C7R_Side13")
final.use_nodes = True
g = Graph(final)
s = next(n for n in g.n if n.type == "BSDF_PRINCIPLED")
tex = g.node("ShaderNodeTexImage", image=image(OUT / "T_Opera_Side13.png"))
msk = g.node("ShaderNodeTexImage", image=image(OUT / "T_Opera_Side13_Mask.png", True))
msk.image.alpha_mode = "CHANNEL_PACKED"
nrm = g.node("ShaderNodeTexImage", image=image(OUT / "T_Opera_Side13_N.png", True))
nm = g.node("ShaderNodeNormalMap", uv_map="UVMap")
g.l.new(nrm.outputs[0], nm.inputs["Color"])
g.l.new(nm.outputs[0], s.inputs["Normal"])
g.l.new(tex.outputs[0], s.inputs["Base Color"])
sep = g.node("ShaderNodeSeparateColor")
g.l.new(msk.outputs[0], sep.inputs[0])
g.l.new(sep.outputs[0], s.inputs["Metallic"])
g.l.new(g.math("SUBTRACT", 1.0, msk.outputs[1]), s.inputs["Roughness"])
fresco = bpy.data.materials.new("M_C7R_DomeFresco13")
fresco.use_nodes = True
g = Graph(fresco)
t = g.node("ShaderNodeTexImage", image=image(OUT / "T_Opera_DomeFresco13.png"))
s = next(n for n in g.n if n.type == "BSDF_PRINCIPLED")
g.l.new(t.outputs[0], s.inputs["Base Color"])
s.inputs["Roughness"].default_value = .72

report = {}
for name, ob in objects.items():
    ob.location = (0, 0, 0)
    ob.data.materials.clear()
    ob.data.materials.append(final)
    for p in ob.data.polygons:
        p.material_index = 0
    ob.data.uv_layers.remove(ob.data.uv_layers["Source"])
    select(ob)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
disc = build_object("SM_C7_Side13_DomeFresco", dome_disc(), {"Fresco": fresco})
disc.data.uv_layers[0].name = "UVMap"
objects["DomeFresco"] = disc
bpy.ops.file.make_paths_relative() if bpy.data.filepath else None
for name, ob in objects.items():
    select(ob)
    bpy.ops.export_scene.fbx(filepath=str(OUT / f"{ob.name}.fbx"), use_selection=True, object_types={"MESH"},
                             axis_forward="-Z", axis_up="Y", apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=True,
                             mesh_smooth_type="FACE", use_tspace=True, path_mode="RELATIVE", embed_textures=False, use_custom_props=False)
    report[name] = sum(len(p.vertices) - 2 for p in ob.data.polygons)
print("[side13] triangles", report)
bpy.ops.wm.save_as_mainfile(filepath=str(HERE / "side13.blend"), compress=True, relative_remap=True)
