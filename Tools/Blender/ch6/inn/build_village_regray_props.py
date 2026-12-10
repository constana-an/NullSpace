"""C6 雪宿四件小陈设正式件（村落细节重做灰盒 → 正式件，用户 2026-12-07 批准）。从工作树根目录运行：
  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 \
      -P Tools/Blender/ch6/inn/build_village_regray_props.py [-- <QA FBX dir>]

摆位表：Documentation/ArtBible/briefs/C6_Village_Regraybox_Placement.md（灰盒）+ 本轮批准意见：
  1. GUESTC 西北柜面蜜柑茶盘（不加矮桌）
  2. SIDE 倒扣木桶上的晒筛，挪到缘侧东段（灯笼架东端 x 0.48 与 E3 东侧雪灌木 x 3.10 之间）
  3. BYARD 柴墩 + 斧头 + 手套：斧柄压到最低（斧刃咬在墩沿，柄尾落在缘侧地板上），两只手套叠着搭在墩沿
  4. STOREK 铁锅木盖上的擂钵（灰盒位置）

两条入关路线，按房间已有的做法：
- 编译房间（GUESTC、STOREK 是室内，陈设进 SnowInnDressing.json 和房间一起烘光）：
    props/Guest_MikanTeaTray.blend（托盘、染付碟、急须、两只汤吞）、props/Storek_SuribachiOnLid.blend
  只用 ipal 键、不发光（ipal 里没有不发光的橙色；给 ipal 加键会改所有编译房间的输入指纹，全章 29 间房过期）。
- ArtParts（Assets/_Project/Art/Models/Parts/SnowInnVillageDetails/，颜色在同目录 Materials.json）：
    SM_C6V_GuestcMikans  GUESTC：四颗蜜柑 + 剥开的皮 + 剥好的果肉（橙色只能走这里，和上面的托盘共用同一原点和 yaw）
    SM_C6V_SideDryingSieve  SIDE：院子（footprints = 雪院模式），编译器不读院子的 props，E3 院子陈设也走 ArtParts
    SM_C6V_ByardStumpAxe    BYARD：同上
所有件：原点 = 支撑面上的底面中心，Blender Z 向上；Blender +X = Unity 房间 +X、+Y = Unity +Z（yaw 0）。
每个零件都是闭合实体，零件之间互相咬合（灰盒 QA 报的浮空梳纹 / 编圈 / 果蒂现在都是主体表面上的分色面或几何起伏）。
QA 用 FBX（含编译件和蜜柑托盘组合件）写到 <QA dir>（缺省 Logs/c6-village-regray-finals，不入库）。
"""
import json
import math
import random
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

ROOT = Path.cwd()
INN = ROOT / "Tools/Blender/ch6/inn"
sys.path.insert(0, str(INN))
import ipal  # noqa: E402

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
QA = Path(ARGS[0]) if ARGS else ROOT / "Logs/c6-village-regray-finals"
QA.mkdir(parents=True, exist_ok=True)
PACK = ROOT / "Assets/_Project/Art/Models/Parts/SnowInnVillageDetails"
PACK.mkdir(parents=True, exist_ok=True)
TAU = math.tau

# ArtParts colours (sRGB). ipal keys keep the chapter colour; the rest are this round's fruit / bamboo / glove colours
# (from the approved graybox). "map" = tiling wood grain from the E3 yard pack (world-metre UVs).
ART = {
    "mikan": "#E8781E", "mikan_d": "#D0661A", "mikan_in": "#F2A54A", "pith": "#F3D9A6", "leaf": "#3E6B2C",
    "bamboo_l": "#C9AC6E", "bamboo_m": "#B39558", "bamboo_d": "#8C7044", "daikon": "#EEE8D6", "kaki": "#A8622E", "kaki_calyx": "#4A3A26",
    "tub": "#8A6A4C", "tub_d": "#7A5C40", "bark": "#33241E", "bark_l": "#4A3628", "endgrain": "#C29A68",
    "sapwood": "#D2AD7C", "ring": "#94704A", "split": "#B89060", "iron": "#2B3140", "iron_edge": "#8C94A0",
    "handle": "#896747", "glove": "#DCCFB2", "glove_d": "#C9BC9F", "cuff": "#2F3566",
}
MAPPED = {"tub", "tub_d", "bark", "bark_l", "endgrain", "sapwood", "ring", "split", "handle", "bamboo_l", "bamboo_m",
          "bamboo_d"}


# ------------------------------------------------------------------------------------------------ raw geometry
class Part:
    """Raw mesh: verts (Vector), faces (index tuples), one colour key per face."""

    def __init__(self, verts=None, faces=None, keys=None):
        self.v = list(verts or [])
        self.f = list(faces or [])
        self.k = list(keys or [])

    def add(self, other):
        o = len(self.v)
        self.v += [p.copy() for p in other.v]
        self.f += [tuple(i + o for i in f) for f in other.f]
        self.k += other.k
        return self

    def xf(self, m):
        self.v = [m @ p for p in self.v]
        return self

    def move(self, d):
        return self.xf(Matrix.Translation(Vector(d)))

    def bvh(self):
        return BVHTree.FromPolygons(self.v, self.f, epsilon=0.0)

    def lo(self, i):
        return min(p[i] for p in self.v)

    def hi(self, i):
        return max(p[i] for p in self.v)


def stack(rings, band_key, cap0=None, cap1=None):
    """Closed solid from rings (lists of Vector, same count; a 1-point ring is a pole). band_key(j, i) -> key of the
    face between ring j and j+1 at segment i. Open end rings get an n-gon cap (cap0 / cap1 keys)."""
    p = Part()
    idx = []
    for r in rings:
        idx.append(list(range(len(p.v), len(p.v) + len(r))))
        p.v += [Vector(q) for q in r]
    n = max(len(r) for r in rings)
    for j in range(len(rings) - 1):
        a, b = idx[j], idx[j + 1]
        for i in range(n):
            i1 = (i + 1) % n
            if len(a) == 1:
                f = (a[0], b[i1], b[i])
            elif len(b) == 1:
                f = (a[i], a[i1], b[0])
            else:
                f = (a[i], a[i1], b[i1], b[i])
            p.f.append(f)
            p.k.append(band_key(j, i))
    if len(rings[0]) > 1:
        p.f.append(tuple(reversed(idx[0])))
        p.k.append(cap0)
    if len(rings[-1]) > 1:
        p.f.append(tuple(idx[-1]))
        p.k.append(cap1)
    return p


def revolve(prof, n, band_key, rmod=None, phase=0.0, cap0=None, cap1=None):
    """prof = [(r, z)] (r = 0 -> pole). rmod(j, i, theta) scales the radius of ring j at segment i."""
    rings = []
    for j, (r, z) in enumerate(prof):
        if r == 0:
            rings.append([(0, 0, z)])
            continue
        ring = []
        for i in range(n):
            t = TAU * i / n + phase
            rr = r * (rmod(j, i, t) if rmod else 1)
            ring.append((rr * math.cos(t), rr * math.sin(t), z))
        rings.append(ring)
    return stack(rings, band_key if callable(band_key) else (lambda j, i: band_key), cap0, cap1)


def tube(points, radii, n, key, end_key=None):
    """Closed round rod through `points` (Vector), radius per point; both ends closed with a pole a little beyond."""
    pts = [Vector(p) for p in points]
    d0 = (pts[1] - pts[0]).normalized()
    ref = Vector((0, 0, 1)) if abs(d0.z) < .9 else Vector((1, 0, 0))
    rings = [[pts[0] - d0 * radii[0] * .35]]
    for k, (c, r) in enumerate(zip(pts, radii)):
        d = (pts[min(k + 1, len(pts) - 1)] - pts[max(k - 1, 0)]).normalized()
        u = d.cross(ref).normalized()
        w = d.cross(u)
        rings.append([c + (u * math.cos(TAU * i / n) + w * math.sin(TAU * i / n)) * r for i in range(n)])
    dn = (pts[-1] - pts[-2]).normalized()
    rings.append([pts[-1] + dn * radii[-1] * .35])
    last = len(rings) - 2
    return stack(rings, lambda j, i: (end_key or key) if j in (0, last) else key)


def grid_slab(cells, du, dv, place, key_of, t):
    """Closed cloth panel over a mask of grid cells {(iu, iv)}: top surface place(u, v, w=t), bottom w=0; side walls
    on the mask boundary. One manifold sheet (fingers are cells of the same grid, not strips laid on the palm)."""
    p = Part()
    vid = {}

    def vert(iu, iv, top):
        key = (iu, iv, top)
        if key not in vid:
            vid[key] = len(p.v)
            p.v.append(Vector(place(iu * du, iv * dv, t if top else 0.0)))
        return vid[key]

    for (iu, iv) in cells:
        k = key_of(iu, iv)
        p.f.append((vert(iu, iv, 1), vert(iu + 1, iv, 1), vert(iu + 1, iv + 1, 1), vert(iu, iv + 1, 1)))
        p.k.append(k)
        p.f.append((vert(iu, iv + 1, 0), vert(iu + 1, iv + 1, 0), vert(iu + 1, iv, 0), vert(iu, iv, 0)))
        p.k.append(k)
        for (a, b, nb) in (((iu, iv), (iu + 1, iv), (iu, iv - 1)), ((iu + 1, iv), (iu + 1, iv + 1), (iu + 1, iv)),
                           ((iu + 1, iv + 1), (iu, iv + 1), (iu, iv + 1)), ((iu, iv + 1), (iu, iv), (iu - 1, iv))):
            if nb not in cells:
                p.f.append((vert(*a, 1), vert(*a, 0), vert(*b, 0), vert(*b, 1)))
                p.k.append(k)
    return p


def prism(poly, t, key, side_key=None):
    """Extrude a planar polygon (Vectors, CCW seen from its normal) by t along -normal."""
    pts = [Vector(q) for q in poly]
    nrm = (pts[1] - pts[0]).cross(pts[2] - pts[0]).normalized()
    rings = [pts, [q - nrm * t for q in pts]]
    return stack(rings, lambda j, i: side_key or key, key, key)


def touches(a, b):
    return bool(a.bvh().overlap(b.bvh()))


def slide_until(part, target, direction, step=.002, limit=400):
    """Move `part` along direction until it overlaps `target` (then 1.5 mm further, a real contact)."""
    d = Vector(direction).normalized()
    for _ in range(limit):
        if touches(part, target):
            part.move(d * .0015)
            return part
        part.move(d * step)
    raise AssertionError("slide_until: no contact")


def rot(axis, deg, about=(0, 0, 0)):
    c = Vector(about)
    return Matrix.Translation(c) @ Matrix.Rotation(math.radians(deg), 4, axis) @ Matrix.Translation(-c)


def interp(prof, r):
    """z of a (r, z) profile (r decreasing) at radius r."""
    for (r0, z0), (r1, z1) in zip(prof, prof[1:]):
        if min(r0, r1) <= r <= max(r0, r1) and r0 != r1:
            return z0 + (z1 - z0) * (r - r0) / (r1 - r0)
    return prof[-1][1]


# ------------------------------------------------------------------------------------------------ 1 GUESTC mikan tray
DISH = (-.105, .005)               # dish centre on the tray (local; yaw -90 puts -X to the south, toward the room)
TRAY_FLOOR = .012
DISH_SINK = .0015
DISH_FLOOR = .013                  # inner floor height above the dish foot
MIKAN_R, MIKAN_H = .037, .031      # ~7.4 cm mikan


def tray():
    """Lacquered tray 0.44 x 0.27: one solid with a recessed floor (rim 14 mm, 34 mm high)."""
    def rect(hx, hy, z, c=.012):
        return [(hx - c, -hy, z), (hx, -hy + c, z), (hx, hy - c, z), (hx - c, hy, z),
                (-hx + c, hy, z), (-hx, hy - c, z), (-hx, -hy + c, z), (-hx + c, -hy, z)]
    rings = [rect(.22, .135, 0), rect(.22, .135, .030), rect(.212, .127, .034, .009), rect(.198, .113, .034, .006),
             rect(.196, .111, TRAY_FLOOR, .005)]
    return stack(rings, lambda j, i: "wood", "wood", "wood")


def dish():
    """Shallow sometsuke dish: ivory with an indigo band on the rim, foot sunk 1.5 mm into the tray floor."""
    prof = [(0, 0), (.045, 0), (.048, .008), (.080, .024), (.088, .032), (.086, .035), (.078, .030), (.062, .022),
            (.050, DISH_FLOOR), (0, DISH_FLOOR)]
    band = {3: "indigo_l", 4: "indigo_l", 5: "indigo_l"}
    p = revolve(prof, 16, lambda j, i: band.get(j, "scroll"))
    return p.move((DISH[0], DISH[1], TRAY_FLOOR - DISH_SINK))


def kyusu():
    """Side-handled teapot, indigo glaze: body + lid seam + knob in one lathe, spout and handle rods sunk in it."""
    tx, ty = .125, .055
    prof = [(0, 0), (.034, 0), (.050, .012), (.057, .034), (.046, .056), (.033, .062), (.031, .064), (.028, .069),
            (.010, .072), (.009, .082), (.004, .085), (0, .085)]
    body = revolve(prof, 14, lambda j, i: "indigo" if j in (5, 7, 8, 9, 10) else "indigo_l")
    body.move((tx, ty, TRAY_FLOOR - .0015))
    z0 = TRAY_FLOOR + .03
    spout = tube([(tx - .040, ty, z0), (tx - .068, ty, z0 + .016), (tx - .090, ty, z0 + .036)], [.012, .009, .0065],
                 8, "indigo_l")
    handle = tube([(tx + .028, ty + .028, z0 + .004), (tx + .050, ty + .048, z0 + .012), (tx + .066, ty + .062, z0 + .018)],
                  [.010, .010, .0085], 8, "wood_m")      # side handle, 90 degrees from the spout
    return body.add(spout).add(handle)


def yunomi(x, y):
    """Teacup, tea still in it: outer wall, rim, inner wall down to the tea surface (olive green), one closed solid."""
    prof = [(0, 0), (.024, 0), (.029, .006), (.032, .040), (.034, .070), (.031, .071), (.029, .056), (0, .056)]
    keys = {2: "indigo_l"}
    p = revolve(prof, 14, lambda j, i: "bamboo" if j == 6 else keys.get(j, "scroll"))
    return p.move((x, y, TRAY_FLOOR - .0015))


def mikan(c, rng, top=False):
    """Oblate mikan; the calyx is a green patch of the fruit's own top (slightly sunk), not a separate disc."""
    n, rings = 12, 7
    prof = []
    for j in range(rings + 1):
        a = math.pi * j / rings
        prof.append((MIKAN_R * math.sin(a), MIKAN_H * (1 - math.cos(a))))
    prof[0] = (0, 0)
    prof[-1] = (0, 2 * MIKAN_H - .004)                # the dimple round the stem
    prof[-2] = (prof[-2][0] * .55, prof[-2][1] - .002)
    bumps = [1 + rng.uniform(-.025, .025) for _ in range(n)]
    p = revolve(prof, n, lambda j, i: "leaf" if j == rings - 1 else ("mikan_d" if j == 0 else "mikan"),
                rmod=lambda j, i, t: bumps[i], phase=rng.uniform(0, 1))
    p.xf(Matrix.Rotation(rng.uniform(-.1, .1), 4, "X") @ Matrix.Rotation(rng.uniform(-.1, .1), 4, "Y"))
    p.move(c)
    if top:   # one leaf, root buried in the stem dimple, folded along its midrib
        tip = Vector((.050, .012, .010))
        root = Vector((0, 0, -.004))
        ring = [root, Vector((.022, .013, .003)), tip, Vector((.026, -.008, .002))]
        mid = (root + tip) / 2 + Vector((0, 0, .004))
        leaf = Part(ring + [mid], [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4)], ["leaf"] * 4)
        under = [q - Vector((0, 0, .0015)) for q in leaf.v]
        o = len(leaf.v)
        leaf.v += under
        leaf.f += [tuple(o + i for i in reversed(f)) for f in leaf.f[:4]]
        leaf.k += ["leaf"] * 4
        for i in range(4):
            j = (i + 1) % 4
            leaf.f.append((i, o + i, o + j, j))
            leaf.k.append("leaf")
        leaf.move(c + Vector((0, 0, 2 * MIKAN_H - .002)))
        p.add(leaf)
    return p


def peel_and_fruit(rng):
    """Peel opened into five petals (pith up, orange underneath and on the cut edge), the peeled fruit on it."""
    cx, cy = -.002, -.058
    pts, R = [], .054
    for i in range(10):
        a = TAU * i / 10 + .3
        r = R * (1 if i % 2 == 0 else .62) * rng.uniform(.92, 1.05)
        pts.append((r, a))

    def place(r, a, w):
        lift = .010 * (r / R) ** 2.5             # petals curl up toward their tips; the centre rests on the tray
        return Vector((cx + r * math.cos(a), cy + r * math.sin(a), TRAY_FLOOR - .0015 + lift + w))
    p = Part()
    t = .003
    top = [place(0, 0, t)] + [place(r * .5, a, t) for r, a in pts] + [place(r, a, t) for r, a in pts]
    bot = [place(0, 0, 0)] + [place(r * .5, a, 0) for r, a in pts] + [place(r, a, 0) for r, a in pts]
    p.v = top + bot
    m = len(top)
    for i in range(10):
        j = (i + 1) % 10
        for f in ((0, 1 + i, 1 + j), (1 + i, 11 + i, 11 + j), (1 + i, 11 + j, 1 + j)):
            p.f.append(f)
            p.k.append("pith")
            p.f.append(tuple(m + q for q in reversed(f)))
            p.k.append("mikan")
        p.f.append((11 + i, m + 11 + i, m + 11 + j, 11 + j))
        p.k.append("mikan")
    # the bottom petal points sit on the tray floor (sunk 1.5 mm): lift raises the tips, the centre rests
    seg = 10
    prof = [(0, 0)] + [(.027 * math.sin(math.pi * j / 6), .023 * (1 - math.cos(math.pi * j / 6))) for j in range(1, 6)] + [(0, .046)]
    fruit = revolve(prof, seg, "mikan_in", rmod=lambda j, i, th: 1 - .07 * (i % 2))   # segment ridges
    fruit.move((cx + .003, cy - .004, TRAY_FLOOR - .0005))
    return p.add(fruit)


def mikans(rng):
    base = TRAY_FLOOR - DISH_SINK + DISH_FLOOR - .0005
    out = Part()
    d = (2 * MIKAN_R - .004) / math.sqrt(3)
    for k, a in enumerate((.4, .4 + TAU / 3, .4 + 2 * TAU / 3)):
        out.add(mikan(Vector((DISH[0] + d * math.cos(a), DISH[1] + d * math.sin(a), base)), rng))
    out.add(mikan(Vector((DISH[0] + .002, DISH[1] - .002, base + .046)), rng, top=True))
    return out.add(peel_and_fruit(rng))


def mikan_tray_compiled(rng):
    p = tray()
    p.add(dish()).add(kyusu())
    for x, y in ((.090, -.072), (.160, -.052)):
        p.add(yunomi(x, y))
    return p


# ------------------------------------------------------------------------------------------------ 2 SIDE drying sieve
TUB_H = .38


def tub():
    """Short wooden tub turned upside down as a stand: staves in two tones, two bamboo hoops (bands of the same
    lathe, a few mm proud)."""
    prof = [(0, 0), (.200, 0), (.203, .028), (.209, .032), (.209, .072), (.204, .076), (.206, .262), (.211, .266),
            (.211, .310), (.205, .314), (.194, TUB_H - .004), (.190, TUB_H), (0, TUB_H)]
    hoops = {2, 3, 4, 6, 7, 8}

    def key(j, i):
        if j in hoops:
            return "bamboo_d"
        return "tub_d" if i % 2 else "tub"
    return revolve(prof, 18, key)


def zaru_outer(R):
    """(r, z) of the zaru's underside, centre outward."""
    s = R / .33
    return [(r * s, z * s) for r, z in ((0, 0), (.100, .006), (.200, .016), (.290, .034))]


def zaru(R, rng, weave=True):
    """Wide shallow woven bamboo tray as one closed lathe: the inside is coloured as weave (concentric bands crossed
    by darker spokes) on the surface itself; bound rim; 6 mm thick."""
    s = R / .33
    inner = [(.318, .072), (.300, .052), (.265, .040), (.225, .030), (.185, .022), (.145, .015), (.105, .010),
             (.065, .007), (.030, .006)]
    prof = [(0, 0), (.100, .006), (.200, .016), (.290, .034), (.322, .052), (.335, .066), (.333, .074)] + inner + [(0, .006)]
    prof = [(r * s, z * s) for r, z in prof]
    first_inner = 7
    n = 36

    def key(j, i):
        if j < first_inner - 1:
            return "bamboo_m" if i % 3 == 0 else "bamboo_d"           # underside: darker, spokes showing
        if j < first_inner + 1:
            return "bamboo_d"                                          # bound rim
        if not weave:
            return "bamboo_l"
        ring = (j - first_inner) % 2 == 1                              # plaited rings, a shade darker
        spoke = i % 3 == 0                                             # radial spokes
        return "bamboo_m" if ring or spoke else "bamboo_l"
    return revolve(prof, n, key), [(r, z) for r, z in prof[first_inner:]]


def drying_sieve(rng):
    p = tub()
    # zaru bottom at r = 0.17 (over the tub's south rim) sunk 2 mm into the tub top
    z0 = TUB_H - .002 - interp(zaru_outer(.33)[::-1], .17)
    tray_part, inner = zaru(.33, rng)
    tray_part.move((0, 0, z0))
    load = Part()
    # contents laid on the inner surface (sunk 1 mm): daikon rounds on the north half, dried persimmons on the south
    k = 0
    for ring_r, cnt in ((.075, 4), (.150, 7), (.225, 9)):
        for i in range(cnt):
            a = math.pi * (i + .5) / cnt + .1 + rng.uniform(-.07, .07)
            x, y = ring_r * math.cos(a), ring_r * math.sin(a)
            z = z0 + interp(inner, ring_r) - .001
            r = rng.uniform(.030, .037)
            disc = revolve([(0, 0), (r, 0), (r, .007), (0, .007)], 10, "daikon")
            slope = math.atan2(interp(inner, ring_r + .01) - interp(inner, ring_r - .01), .02)
            disc.xf(Matrix.Rotation(-slope, 4, Vector((-math.sin(a), math.cos(a), 0))))
            disc.move((x, y, z))
            load.add(disc)
            k += 1
    for i, (ring_r, a) in enumerate(((.085, 4.0), (.160, 3.55), (.165, 4.40), (.160, 5.25), (.245, 3.60),
                                     (.250, 4.30), (.245, 5.00), (.100, 5.35))):
        x, y = ring_r * math.cos(a), ring_r * math.sin(a)
        z = z0 + interp(inner, ring_r) - .001
        slope = math.atan2(interp(inner, ring_r + .01) - interp(inner, ring_r - .01), .02)
        prof = [(0, 0), (.030, .002), (.044, .009), (.040, .015), (.024, .019), (.007, .021), (0, .019)]
        kaki = revolve(prof, 9, lambda j, i: "kaki_calyx" if j >= 5 else "kaki",
                       rmod=lambda j, i, t: 1 + .10 * math.cos(2 * t))   # flattened, a little oval
        kaki.xf(Matrix.Rotation(a, 4, "Z"))
        kaki.xf(Matrix.Rotation(-slope, 4, Vector((-math.sin(a), math.cos(a), 0))))   # lie on the curved floor
        kaki.move((x, y, z))
        load.add(kaki)
    tray_part.add(load)
    # tilted 9 degrees to face the yard (south, -Y): the south edge rests on the tub rim, a wooden chock props the
    # north side, so it reads as a sieve set out in the light, not a table top
    tray_part.xf(rot("X", 9, (0, -.17, TUB_H)))
    hit = tray_part.bvh().ray_cast(Vector((0, .14, TUB_H + .001)), Vector((0, 0, 1)))
    assert hit[0] is not None
    top = hit[0].z + .003
    chock = stack([[Vector((x, y, TUB_H - .003)) for x, y in ((-.04, .115), (.04, .115), (.04, .165), (-.04, .165))],
                   [Vector((x, y, top)) for x, y in ((-.04, .115), (.04, .115), (.04, .165), (-.04, .165))]],
                  lambda j, i: "tub_d", "tub_d", "tub_d")
    p.add(tray_part).add(chock)
    assert touches(tub(), tray_part) and touches(chock, tray_part)
    # a second, empty zaru on the west side, standing on its rim, leaning back on the tub, inside toward the WSW
    spare, _ = zaru(.27, rng)
    u = Vector((-math.cos(math.radians(25)), -math.sin(math.radians(25)), 0))
    axis = (u * math.cos(math.radians(22)) + Vector((0, 0, math.sin(math.radians(22))))).normalized()
    q = Vector((0, 0, 1)).rotation_difference(axis).to_matrix().to_4x4()
    spare.xf(q)
    spare.move((0, 0, -spare.lo(2) - .002))
    spare.move(u * .75)
    slide_until(spare, Part().add(tub()).add(tray_part), -u)
    p.add(spare)
    return p


# ------------------------------------------------------------------------------------------------ 3 BYARD stump
STUMP_H = .44
STUMP_R = .228
SEG = 24


def bark_mod(t, z):
    """Bark irregularity, fading out over the top 8 cm so the rim stays round (the gloves drape on it)."""
    f = min(1, max(0, (STUMP_H - .02 - z) / .08))
    return 1 + f * (.045 * math.sin(3 * t + 1) + .025 * math.sin(7 * t))


def stump_radius(t, z):
    if z <= .05:
        base = .27 - (.27 - .245) * z / .05
    elif z <= .12:
        base = .245 - (.245 - .232) * (z - .05) / .07
    else:
        base = .232 - .004 * (z - .12) / (STUMP_H - .12)
    return base * bark_mod(t, z) * math.cos(math.pi / SEG)    # faceted: drape on the flat between ring vertices


def stump():
    side = [(.27, 0), (.245, .05), (.232, .12), (.230, .26), (.228, STUMP_H - .02), (.226, STUMP_H)]
    top = [(.214, STUMP_H), (.205, STUMP_H), (.156, STUMP_H), (.150, STUMP_H), (.092, STUMP_H), (.087, STUMP_H),
           (.035, STUMP_H)]
    prof = [(0, 0)] + side + top + [(0, STUMP_H)]
    jtop = len(side)                                  # band index where the top cap starts

    def key(j, i):
        if j <= jtop - 1:
            return "bark_l" if (i % 5 == 0 and j < jtop - 1) else "bark"
        k = j - jtop
        return {0: "sapwood", 3: "ring", 5: "ring"}.get(k, "endgrain")

    def rm(j, i, t):
        r, z = prof[j]
        return bark_mod(t, z) if 1 <= j <= len(side) else 1
    return revolve(prof, SEG, key, rmod=rm)


def axe():
    """Axe bitten into the stump's east rim, handle running down to the veranda boards (as low as it can lie)."""
    eye = Vector((.200, 0, STUMP_H + .060))
    L = .70
    a = math.asin((eye.z - .018) / L)
    d = Vector((math.cos(a), 0, -math.sin(a)))           # handle direction, down and out
    e = Vector((-math.sin(a), 0, -math.cos(a)))          # blade direction, into the wood
    side = Vector((0, 1, 0))

    def head_pt(pe, pd, thick):
        return eye + e * pe + d * pd, thick
    # 16 cm head (poll to edge), the edge 2.5 cm into the end grain, bearded toward the handle
    outline = [(-.045, -.021), (-.045, .021), (.030, .022), (.080, .040), (.112, .052), (.116, -.036), (.082, -.027),
               (.030, -.020)]
    thick = lambda pe: .034 if pe < .03 else .034 - (.029 * (pe - .03) / .086)   # noqa: E731
    front = [eye + e * pe + d * pd + side * thick(pe) / 2 for pe, pd in outline]
    back = [eye + e * pe + d * pd - side * thick(pe) / 2 for pe, pd in outline]
    head = stack([front, back], lambda j, i: "iron_edge" if i == 4 else "iron", "iron", "iron")
    handle = tube([eye - d * .036, eye + d * .25, eye + d * .55, eye + d * L], [.017, .016, .015, .018], 8, "handle")
    return head.add(handle), d


GLOVE_DU, GLOVE_DV = .010, .0065
FINGERS = [(0, 7), (4, 9), (8, 8), (12, 6)]     # (first of 3 v cells, length in u cells beyond the palm)
FINGER_JOIN = 3                                  # the fingers lie together over the edge; only the last few cm part


def glove_cells():
    cells = set()
    for iu in range(-12, 0):                          # cuff (-12..-8) + palm (-8..0), 9.75 cm wide
        for iv in range(0, 15):
            cells.add((iu, iv))
    for iu in range(0, FINGER_JOIN):                  # fingers still side by side, no gaps (cloth lies flat)
        for iv in range(0, 15):
            cells.add((iu, iv))
    for a, length in FINGERS:                         # the finger ends, 2 cm wide, 6.5 mm apart
        for iu in range(FINGER_JOIN, length):
            for iv in range(a, a + 3):
                cells.add((iu, iv))
    for iu in range(-6, -2):                          # thumb, lying along the palm's side
        for iv in range(15, 18):
            cells.add((iu, iv))
    return cells


def draped_glove(phi0, w0, slope_u=0.0, shift_u=0.0):
    """A cotton work glove draped over the stump rim: palm on the top surface (u < 0), fingers bent over the rounded
    edge and lying down the bark (u > 0). w0 = height of its underside above the surface (negative = sunk)."""
    c = .012                                           # fold radius over the edge
    r_edge = .226

    def place(u, v, w):
        u = u + shift_u
        v = v - 7.5 * GLOVE_DV
        t = phi0 + v / r_edge
        er = Vector((math.cos(t), math.sin(t), 0))
        ww = w0 + w
        if u <= 0:
            r = r_edge - c + u
            return er * r + Vector((0, 0, STUMP_H + ww + slope_u * u))
        arc = c * math.pi / 2
        if u <= arc:
            al = u / c
            return er * (r_edge - c + (c + ww) * math.sin(al)) + Vector((0, 0, STUMP_H - c + (c + ww) * math.cos(al)))
        z = STUMP_H - c - (u - arc)
        return er * (stump_radius(t, z) + ww) + Vector((0, 0, z))

    def key(iu, iv):
        return "cuff" if iu < -8 else "glove"
    return grid_slab(glove_cells(), GLOVE_DU, GLOVE_DV, place, key, .007)


def billet(length, rng):
    """Quarter-split firewood: bark on the curved face, pale split faces and end grain."""
    r = .075
    sec = [(0, 0), (r, 0)] + [(r * math.cos(a), r * math.sin(a)) for a in (.5, 1.05)] + [(0, r)]
    ring0 = [Vector((x, y, 0)) for x, y in sec]
    ring1 = [Vector((x, y, length)) for x, y in sec]
    return stack([ring0, ring1], lambda j, i: "bark" if i in (1, 2, 3) else "split", "endgrain", "endgrain")


def stump_axe(rng):
    base = stump()
    p = Part().add(base)
    ax, d = axe()
    assert touches(ax, base)
    p.add(ax)
    # two gloves: one draped over the south rim, the second laid half over it (a pair set down together)
    g1 = draped_glove(-math.pi / 2 - .10, -.0015)
    g2 = draped_glove(-math.pi / 2 + .16, .0040, shift_u=-.012)
    assert touches(g1, base) and touches(g2, g1)
    p.add(g1).add(g2)
    # two billets leaning on the west side (toward the firewood rack)
    for ang, lean, length in ((math.radians(160), 14, .34), (math.radians(205), 19, .30)):
        b = billet(length, rng)
        b.xf(Matrix.Rotation(math.radians(lean), 4, "Y"))            # top leans toward +X, turned below to the stump
        out = Vector((math.cos(ang), math.sin(ang), 0))
        b.xf(Matrix.Rotation(ang - math.pi, 4, "Z"))
        b.move((0, 0, -b.lo(2) - .002))
        b.move(out * .60)
        slide_until(b, base, -out)
        p.add(b)
    return p


# ------------------------------------------------------------------------------------------------ 4 STOREK suribachi
def suribachi():
    """8-sun suribachi (rim dia 24 cm): dark glaze outside and over the lip, unglazed ochre inside with 40 radial
    comb grooves cut into the inner surface itself (alternate vertices pushed out 2.5 mm)."""
    outer = [(0, 0), (.056, 0), (.058, .012), (.064, .016), (.100, .050), (.116, .088), (.121, .114), (.120, .120)]
    inner = [(.110, .119), (.106, .110), (.097, .092), (.080, .070), (.058, .050), (.036, .036), (0, .032)]
    prof = outer + inner
    j_inner = len(outer)                     # ring index of the first inner ring below the glazed lip (.106, .110)
    n = 40

    def key(j, i):
        if j <= j_inner + 1:                 # outside, foot, lip and the glaze run just inside the lip
            return "ink"
        if j >= len(prof) - 2:               # the smooth well in the middle
            return "brass"
        return "work_oak" if i % 2 else "brass"   # groove walls: the darker side of each comb cut

    def rm(j, i, t):
        r, z = prof[j]
        if j_inner + 2 <= j <= len(prof) - 2 and i % 2:
            return 1 + .0025 / r             # every other vertex 2.5 mm into the wall = one comb groove
        return 1
    return revolve(prof, n, key, rmod=rm)


def surikogi():
    """Short thick sansho-wood pestle: foot on the bowl floor, shaft resting on the north rim (local -X)."""
    foot = Vector((.028, 0, .040))
    rim = Vector((-.121, 0, .120 + .023))
    d = (rim - foot).normalized()
    pts = [foot, foot + d * .07, foot + d * .16, foot + d * .235]
    return tube(pts, [.019, .022, .023, .024], 10, "hinoki", end_key="hinoki_d")   # ~4.7 cm thick: a pestle, not a spoon


def suribachi_on_lid(rng):
    bowl = suribachi()
    stick = surikogi()
    assert touches(bowl, stick)
    return bowl.add(stick)


# ------------------------------------------------------------------------------------------------ export
def build_object(part, name, palette):
    """One mesh object; palette=True -> ipal keys as material names (+ palette_key), else M_C6V_<key> slots."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in part.v], [], part.f)
    me.validate()
    keys = list(dict.fromkeys(part.k))
    for k in keys:
        if palette:
            assert k in ipal.HEX and ipal.emit(k) == 0, k
            m = bpy.data.materials.new(k)
            m["palette_key"] = k
            m.diffuse_color = (*ipal.linear(k), 1)
        else:
            assert k in ART or k in ipal.HEX, k
            m = bpy.data.materials.new("M_C6V_" + k)
            h = ART.get(k) or ipal.HEX[k]
            m.diffuse_color = (*[ipal.lin(int(h[i:i + 2], 16) / 255) for i in (1, 3, 5)], 1)
        me.materials.append(m)
    for poly, k in zip(me.polygons, part.k):
        poly.material_index = keys.index(k)
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.00002)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    bmesh.ops.triangulate(bm, faces=list(bm.faces), quad_method="BEAUTY", ngon_method="BEAUTY")
    bm.to_mesh(me)
    bm.free()
    for poly in me.polygons:
        poly.use_smooth = False
    uv = me.uv_layers.new(name="AssetUV")
    if palette:     # compiled props: the room compiler bakes its own atlas; a tidy per-face layout like the other props
        n = math.ceil(math.sqrt(len(me.polygons)))
        for i, f in enumerate(me.polygons):
            for j, li in enumerate(f.loop_indices):
                a, b = ((.13, .13), (.87, .13), (.13, .87))[j]
                uv.data[li].uv = ((i % n + a) / n, (i // n + b) / n)
    else:           # ArtParts: world-metre box projection so the tiling wood grain keeps one scale
        for f in me.polygons:
            ax = max(range(3), key=lambda i: abs(f.normal[i]))
            a, b = [i for i in range(3) if i != ax]
            for li in f.loop_indices:
                co = me.vertices[me.loops[li].vertex_index].co
                uv.data[li].uv = (co[a] * 2.0, co[b] * 2.0)
    me.update()
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    return ob


def fbx(path):
    bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, axis_forward="-Z", axis_up="Y",
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=True,
                             use_triangles=True, mesh_smooth_type="FACE", add_leaf_bones=False, path_mode="STRIP",
                             embed_textures=False, bake_anim=False)


def report(ob):
    me = ob.data
    lo = [round(min(v.co[k] for v in me.vertices), 4) for k in range(3)]
    hi = [round(max(v.co[k] for v in me.vertices), 4) for k in range(3)]
    return {"triangles": len(me.polygons), "min": lo, "max": hi, "slots": [m.name for m in me.materials]}


# name -> (builder, palette?, budget)
COMPILED = {"Guest_MikanTeaTray": (mikan_tray_compiled, 1800), "Storek_SuribachiOnLid": (suribachi_on_lid, 1500)}
ARTPARTS = {"SM_C6V_GuestcMikans": (mikans, 900), "SM_C6V_SideDryingSieve": (drying_sieve, 4500),
            "SM_C6V_ByardStumpAxe": (stump_axe, 3500)}


def materials_json():
    rec = {}
    for k in sorted(ART):
        r = {"baseColorSRGB": ART[k], "smoothness": .09, "metallic": 0, "emissionMultiplier": 0}
        if k in MAPPED:
            r["baseMap"] = "../SnowInnC6/Textures/T_PG_Cedar.png"
        if k in ("iron", "iron_edge"):
            r.update(smoothness=.22, metallic=.11)
        rec["M_C6V_" + k] = r
    for k in ("scroll", "indigo", "indigo_l"):      # ipal colours used by ArtParts pieces (none today; kept for reuse)
        rec["M_C6V_" + k] = {"baseColorSRGB": ipal.HEX[k], "smoothness": .09, "metallic": 0, "emissionMultiplier": 0}
    (PACK / "Materials.json").write_text(json.dumps({"materialRecipes": rec}, indent=2) + "\n")


if __name__ == "__main__":
    out = {}
    for name, (fn, budget) in COMPILED.items():
        ob = build_object(fn(random.Random(name)), name, True)
        out[name] = report(ob)
        assert 0 < out[name]["triangles"] <= budget, (name, out[name])
        bpy.ops.wm.save_as_mainfile(filepath=str(INN / f"props/{name}.blend"))
        fbx(QA / f"{name}.fbx")
    for name, (fn, budget) in ARTPARTS.items():
        ob = build_object(fn(random.Random(name)), name, False)
        out[name] = report(ob)
        assert 0 < out[name]["triangles"] <= budget, (name, out[name])
        fbx(PACK / f"{name}.fbx")
    # the mikan tray as the player sees it (compiled tray + ArtParts fruit), for the asset QA only
    both = mikan_tray_compiled(random.Random("Guest_MikanTeaTray")).add(mikans(random.Random("SM_C6V_GuestcMikans")))
    build_object(both, "GUESTC_MikanTeaTray_Assembled", False)
    fbx(QA / "GUESTC_MikanTeaTray_Assembled.fbx")
    materials_json()
    (QA / "BuildReport.json").write_text(json.dumps(out, indent=2) + "\n")
    for k, v in out.items():
        print("BUILT", k, v)
