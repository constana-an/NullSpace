"""NULL SPACE Early details R6, chapter 4 final: the teacher's marking on the Room_304 lectern (SchoolLectern_304_E01).

  SM_EarlyR6_C4_MarkingDesk   a staggered pile of five 1990s saddle-stitched exercise books (练习本, 26 x 18.5 cm,
                              3.5-4.5 mm), five muted cover colours, the top one with its cover corner turned up; one more
                              book open in front of the teacher (ruled pages, blue-black handwriting, red ticks and a
                              circled grade) with a red-blue pencil (红蓝铅笔, both ends sharpened) lying on it.  <= 1150 tris

Story (lead review 2026-12-07): the teacher was half-way through marking; the pupil whose satchel is on the stool of the
middle desk (EarlyDetailsR1 rework) brought his book up. The pile is the unmarked books, the open one is being marked.

Chapter 4 rules (Blender_Asset_Pipeline.md §7.2): one colour map (fibre, print, ink, wear, AO painted in) + ONE constant
smoothness per slot (Materials.json); no roughness map in Assets, no UV2, power-of-two PNG, FBX embed_textures=False,
render-only (no colliders).

Frame: Blender metres, Z up; Blender x = Unity x, Blender y = Unity z (axis_forward -Z, up Y). Placed with yaw 0, so this
frame is the room frame: +x = toward the class (east), the teacher stands at -x. Origin = a point on the lectern's drawn
top (room (-3.2, 1.055, -0.25)); lowest point z = 0. Books read with their head toward +x, spine on the teacher's left
(+y).

Run: /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup -P Tools/Blender/EarlyDetailsR6/build_r6_marking.py
Writes Production/SM_EarlyR6_C4_MarkingDesk.{blend,fbx}, Production/Textures/T_EarlyR6_MarkingDesk_Color.png,
Production/BuildReport.json.
"""
from pathlib import Path
import json, math
import bpy, bmesh
import numpy as np
from mathutils import Vector

HERE = Path(__file__).resolve().parent
OUT = HERE / 'Production'; OUT.mkdir(exist_ok=True)
TEX = OUT / 'Textures'; TEX.mkdir(exist_ok=True)
NAME = 'SM_EarlyR6_C4_MarkingDesk'
TEX_NAME = 'T_EarlyR6_MarkingDesk_Color'
BUDGET = 1150
A = 1024                                     # atlas size (px)

BL, BW = 0.26, 0.185                         # closed exercise book: length (head-tail, x) and width (spine-fore edge, y)
# pile, bottom -> top: (dx, dy, yaw deg, thickness, cover)
PILE_AT, PILE_YAW = Vector((0.115, -0.195, 0)), -7.0
PILE = [(0.000, 0.000, -4, .0045, 0), (.014, -.010, 5, .0036, 3), (-.012, .011, -9, .0041, 2),
        (.020, .006, 2, .0035, 4), (.004, -.014, -6, .0040, 1)]
COVERS = ['B9A07A', '8FA2B4', 'A3B79C', 'C99D93', 'DCD3B8', '9FB0A8']   # kraft, blue-grey, pale green, dusty pink, off-white, sage (open book)
OPEN_AT, OPEN_YAW = Vector((-0.135, 0.13, 0)), 6.0
COVER_T = .0006
HALF_T = .0016                               # page block of each open half
DOG = .042                                   # dog-ear leg (top book)
DOG_ANGLE = 38.0


def lin(c):
    return c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4


def srgb(h):
    return np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)])


def mat(key, rough):
    m = bpy.data.materials.get('M_EarlyR6_' + key) or bpy.data.materials.new('M_EarlyR6_' + key)
    m.use_nodes = True
    n = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    n.inputs['Roughness'].default_value = rough
    return m


class Builder:
    def __init__(self, name):
        self.name = name; self.v = []; self.f = []; self.uv = []; self.mi = []; self.mats = []; self.sm = []

    def slot(self, m):
        if m not in self.mats: self.mats.append(m)
        return self.mats.index(m)

    def add_v(self, pts):
        s = len(self.v); self.v.extend(tuple(p) for p in pts); return list(range(s, len(self.v)))

    def face(self, ids, m, uvs, smooth=False):
        self.f.append(tuple(ids)); self.mi.append(self.slot(m)); self.uv.append(tuple(uvs)); self.sm.append(smooth)

    def build(self):
        me = bpy.data.meshes.new(self.name); me.from_pydata(self.v, [], self.f); me.update()
        for m in self.mats: me.materials.append(m)
        uvl = me.uv_layers.new(name='UV0')
        for p, uvs, mi, sm in zip(me.polygons, self.uv, self.mi, self.sm):
            p.material_index = mi; p.use_smooth = sm
            for li, val in zip(p.loop_indices, uvs): uvl.data[li].uv = val
        o = bpy.data.objects.new(self.name, me); bpy.context.collection.objects.link(o)
        return o


# ------------------------------------------------------------------------------------------------ atlas regions
# Regions in image pixels (x0, y0, x1, y1), y down from the top; uv() converts to Blender UV (v up).
def cover_tile(k):          # 6 covers: 3 x 2 tiles of 340 x 256 (book length along image x, width along image y)
    c, r = k % 3, k // 3
    return (c * 341 + 2, r * 256 + 2, c * 341 + 339, r * 256 + 254)


PAGE_L = (2, 516, 272, 894)        # open book, left page (teacher's left = +y half): image x across, image y along (head at top)
PAGE_R = (276, 516, 546, 894)
PAGE_TOP = (2, 898, 272, 1022)     # first page of the top closed book (under its turned corner)
STRIP_Y0, STRIP_H = 516, 34        # page-edge strips, one per book (6), cols 560..1022
STRIP_X = (560, 1022)
PENCIL = (560, 728, 1022, 776)     # pencil: image x along (0 = red end .. 1 = blue end), image y around (6 faces)
CREAM_PATCH = (560, 790, 700, 860) # plain paper (inside of the turned cover, open-book cover lip inside)


def uvq(region, a, b, d=.03):
    """Small non-degenerate UV quad around (a, b) for thin edge faces that only need the region's colour."""
    return [uv(region, a, b), uv(region, a + d, b), uv(region, a + d, b + d), uv(region, a, b + d)]


def uv(region, a, b):
    """a, b in 0..1 across the region (a along image x, b along image y from the top)."""
    x0, y0, x1, y1 = region
    return ((x0 + (x1 - x0) * a) / A, 1 - (y0 + (y1 - y0) * b) / A)


def strip(k):
    y0 = STRIP_Y0 + k * (STRIP_H + 2)
    return (STRIP_X[0], y0, STRIP_X[1], y0 + STRIP_H)


# ------------------------------------------------------------------------------------------------ geometry
def xf(origin, yaw):
    c, s = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
    return lambda p: Vector((origin.x + p[0] * c - p[1] * s, origin.y + p[0] * s + p[1] * c, origin.z + p[2]))


def book_box(B, m, T, z0, t, k, top_cover=True):
    """Closed book as one box without its bottom (it rests on the table / the book below). Sides use the book's
    page-edge strip (cover lines painted top and bottom); the spine side uses the cover colour; top = cover tile."""
    L, W = BL / 2, BW / 2
    c = [(-L, -W), (L, -W), (L, W), (-L, W)]
    lo = B.add_v([T((x, y, z0)) for x, y in c]); hi = B.add_v([T((x, y, z0 + t)) for x, y in c])
    if top_cover:   # cover tile: a = along length (head = +x at a = 1), b = across (spine +y at b = 0)
        B.face(hi, m, [uv(cover_tile(k), (x + L) / BL, (W - y) / BW) for x, y in c])
    st = strip(k)
    perim = [0, BL, BL + BW, 2 * BL + BW, 2 * (BL + BW)]
    for i in range(4):
        j = (i + 1) % 4
        if i == 2:  # +y side = spine: cover colour (a thin column of the cover tile at the spine edge)
            uvs = [uv(cover_tile(k), .3, .005), uv(cover_tile(k), .7, .005), uv(cover_tile(k), .7, .02), uv(cover_tile(k), .3, .02)]
        else:
            a0, a1 = perim[i] / perim[4], perim[i + 1] / perim[4]
            uvs = [uv(st, a0, 1), uv(st, a1, 1), uv(st, a1, 0), uv(st, a0, 0)]
        B.face((lo[i], lo[j], hi[j], hi[i]), m, uvs)
    return z0 + t


def slab_poly(B, m, T, pts, z0, z1, top_uv, bottom_uv=None, sides_uv=None):
    """Thin flat sheet over a convex polygon (pts CCW seen from above). top_uv(p) per point."""
    lo = B.add_v([T((x, y, z0)) for x, y in pts]); hi = B.add_v([T((x, y, z1)) for x, y in pts])
    B.face(hi, m, [top_uv(p) for p in pts])
    if bottom_uv: B.face(tuple(reversed(lo)), m, [bottom_uv(p) for p in reversed(pts)])
    n = len(pts)
    for i in range(n):
        j = (i + 1) % n
        B.face((lo[i], lo[j], hi[j], hi[i]), m, sides_uv(i) if sides_uv else [top_uv(pts[i])] * 2 + [top_uv(pts[j]), top_uv(pts[i])])
    return lo, hi


def top_book(B, m, T, z0, t, k):
    """Top of the pile: page block box (its top = the first page, ruled) + the cover as a separate 0.6 mm sheet whose
    fore-edge head corner is turned up about the 45 deg fold line."""
    zb = book_box(B, m, T, z0, t - COVER_T, k, top_cover=False)
    L, W = BL / 2, BW / 2
    # the first page (only seen under the turned corner): page tile, lines across
    pts_page = [(L - DOG * 1.05, -W), (L, -W), (L, -W + DOG * 1.05)]
    hi = B.add_v([T((x, y, zb)) for x, y in pts_page])
    B.face(hi, m, [uv(PAGE_TOP, (W - y) / BW, 1 - (x + L) / BL * .3) for x, y in pts_page])
    # cover: pentagon + flap
    pent = [(-L, -W), (L - DOG, -W), (L, -W + DOG), (L, W), (-L, W)]
    cuv = lambda p: uv(cover_tile(k), (p[0] + L) / BL, (W - p[1]) / BW)
    slab_poly(B, m, T, pent, zb, zb + COVER_T, cuv,
              sides_uv=lambda i: uvq(cover_tile(k), .5, .01, .01))
    # flap: rotate the corner triangle about the fold line (p1 -> p2) by DOG_ANGLE
    p1, p2, corner = Vector((L - DOG, -W, 0)), Vector((L, -W + DOG, 0)), Vector((L, -W, 0))
    axis = (p2 - p1).normalized()
    mid = (p1 + p2) / 2; d = corner - mid; dist = d.length; dn = d.normalized()
    th = math.radians(DOG_ANGLE)
    lifted = mid + dn * dist * math.cos(th) + Vector((0, 0, dist * math.sin(th)))
    tri = [p1, lifted, p2]            # CCW seen from above
    base = zb + COVER_T * .5
    nrm = Vector((-dn.x * math.sin(th), -dn.y * math.sin(th), math.cos(th))).normalized()   # sheet normal, rotated with the flap
    top = B.add_v([T(tuple(Vector((p.x, p.y, base + p.z)) + nrm * COVER_T * .5)) for p in tri])
    bot = B.add_v([T(tuple(Vector((p.x, p.y, base + p.z)) - nrm * COVER_T * .5)) for p in tri])
    B.face(top, m, [cuv((p1.x, p1.y)), cuv((corner.x, corner.y)), cuv((p2.x, p2.y))])
    B.face(tuple(reversed(bot)), m, [uv(CREAM_PATCH, .5, .8), uv(CREAM_PATCH, .8, .2), uv(CREAM_PATCH, .2, .2)])
    for i in range(3):
        j = (i + 1) % 3
        B.face((bot[i], bot[j], top[j], top[i]), m, uvq(CREAM_PATCH, .4, .4, .1))
    return zb + COVER_T


def page_height(s):
    """Top of one open half above its cover, s = 0 at the spine .. 1 at the fore edge (metres)."""
    rise = .0058 * math.sin(math.pi / 2 * min(s / .28, 1.0)) ** .8
    fall = .0030 * max(0.0, (s - .28) / .72) ** 1.2
    return HALF_T * .4 + rise - fall + .0008 * s ** 6


def open_book(B, m, T, k):
    """Open book: cover sheet under both halves (2 mm lip), each half a curved page block (gutter dip at the spine,
    pages rising then flattening), closed ends following the curve."""
    L, W = BL / 2, BW
    lip = .002
    pts = [(-L - lip, -W - lip), (L + lip, -W - lip), (L + lip, W + lip), (-L - lip, W + lip)]
    slab_poly(B, m, T, pts, 0, COVER_T, lambda p: uv(cover_tile(k), (p[0] + L) / BL, .5 + .5 * p[1] / (W + lip)),
              sides_uv=lambda i: uvq(cover_tile(k), .5, .5))
    z0 = COVER_T
    N = 12
    for side in (1, -1):              # +1 = teacher's left page (+y), -1 = right page
        region = PAGE_L if side > 0 else PAGE_R
        ss = [i / N for i in range(N + 1)]
        ss = [s ** 1.25 for s in ss]  # denser at the gutter
        hz = [z0 + page_height(s) for s in ss]
        def P(s_i, x, top=True): return T((x, side * ss[s_i] * W, hz[s_i] if top else z0))
        tops = [[B.add_v([P(i, x)])[0] for x in (-L, 0, L)] for i in range(N + 1)]
        # page tile: image x across (0 = spine for the right page ... mirror so the gutter is the inner edge)
        def puv(i, x):
            a = ss[i] if side < 0 else 1 - ss[i]
            return uv(region, a, 1 - (x + L) / BL)
        for i in range(N):
            for c, (x0, x1) in enumerate(((-L, 0), (0, L))):
                q = (tops[i][c], tops[i][c + 1], tops[i + 1][c + 1], tops[i + 1][c])
                uvs = [puv(i, x0), puv(i, x1), puv(i + 1, x1), puv(i + 1, x0)]
                if side < 0: q, uvs = tuple(reversed(q)), list(reversed(uvs))
                B.face(q, m, uvs, smooth=True)
        # fore edge (page edges, from the cover up to the last row)
        st = strip(5)
        b0 = B.add_v([P(N, -L, False)])[0]; b1 = B.add_v([P(N, L, False)])[0]
        q = (b0, b1, tops[N][2], tops[N][0]); uvs = [uv(st, 0, 1), uv(st, .6, 1), uv(st, .6, 0), uv(st, 0, 0)]
        if side > 0: q, uvs = tuple(reversed(q)), list(reversed(uvs))
        B.face(q, m, uvs)
        # head / tail ends: polygon under the curve (fan from the bottom at the spine and fore edge)
        for x, flip in ((L, False), (-L, True)):
            ci = 2 if x > 0 else 0
            bs = B.add_v([P(0, x, False)])[0]; bf = B.add_v([P(N, x, False)])[0]
            ring = [bs] + [tops[i][ci] for i in range(N + 1)] + [bf]
            # strip as quads between the bottom line and the top curve
            botline = [B.add_v([P(i, x, False)])[0] for i in range(1, N)]
            bottom = [bs] + botline + [bf]
            for i in range(N):
                q = (bottom[i], bottom[i + 1], tops[i + 1][ci], tops[i][ci])
                a0, a1 = i / N, (i + 1) / N
                uvs = [uv(st, .6 + .4 * a0, 1), uv(st, .6 + .4 * a1, 1), uv(st, .6 + .4 * a1, 0), uv(st, .6 + .4 * a0, 0)]
                want_out = (x > 0)
                flip_ = (side > 0) != want_out
                if flip_: q, uvs = tuple(reversed(q)), list(reversed(uvs))
                B.face(q, m, uvs)
    return z0


def pencil(B, m, T_open):
    """Red-blue pencil (17.5 cm, hexagonal 7.4 mm, both ends sharpened) lying across the teacher's right page, resting
    on the highest point of the page curve under it (a flat face down)."""
    r = .0037; apo = r * math.cos(math.pi / 6); Lp = .175; cone = .017
    a = Vector((-.075, -.035, 0)); b = Vector((.065, -.135, 0))
    d = (b - a).normalized(); a2 = (a + b) / 2 - d * Lp / 2
    zmax = 0.0
    for i in range(41):
        p = a2 + d * Lp * i / 40
        s = -p.y / BW
        if 0 <= s <= 1 and abs(p.x) <= BL / 2: zmax = max(zmax, COVER_T + page_height(s))
    zc = zmax + apo
    side = Vector((-d.y, d.x, 0))
    ring = []
    for k in range(6):
        ang = math.pi / 6 + k * math.pi / 3 + math.pi / 2    # a flat face straight down
        ring.append(side * (r * math.cos(ang)) + Vector((0, 0, r * math.sin(ang))))
    stations = [(cone, .03), (Lp / 2, .5), (Lp - cone, .97)]
    rings = []
    for t, au in stations:
        c = a2 + d * t
        rings.append(B.add_v([T_open((c.x + o.x, c.y + o.y, zc + o.z)) for o in ring]))
    def ruv(au, k): return uv(PENCIL, au, k / 6)
    for j in range(2):
        for k in range(6):
            kk = (k + 1) % 6
            a0, a1 = stations[j][1], stations[j + 1][1]
            B.face((rings[j][k], rings[j][kk], rings[j + 1][kk], rings[j + 1][k]), m,
                   [ruv(a0, k), ruv(a0, k + 1), ruv(a1, k + 1), ruv(a1, k)])
    for end, ri, au0, au1 in ((0.0, 0, .03, 0.0), (Lp, 2, .97, 1.0)):
        c = a2 + d * end
        tip = B.add_v([T_open((c.x, c.y, zc))])[0]
        for k in range(6):
            kk = (k + 1) % 6
            q = (rings[ri][kk], rings[ri][k], tip) if ri == 0 else (rings[ri][k], rings[ri][kk], tip)
            uvs = [ruv(au0, kk), ruv(au0, k), ruv(au1, k + .5)] if ri == 0 else [ruv(au0, k), ruv(au0, kk), ruv(au1, k + .5)]
            B.face(q, m, uvs)
    return zc + r


def build_mesh():
    paper = mat('Paper', .85); pen = mat('Pencil', .55)
    B = Builder(NAME)
    z = 0.0
    for i, (dx, dy, yaw, t, k) in enumerate(PILE):
        T = xf(PILE_AT + Vector((dx, dy, 0)), PILE_YAW + yaw)
        z = (book_box if i < len(PILE) - 1 else top_book)(B, paper, T, z, t, k)
    To = xf(OPEN_AT, OPEN_YAW)
    open_book(B, paper, To, 5)
    pencil(B, pen, To)
    o = B.build()
    return o, paper, pen


# ------------------------------------------------------------------------------------------------ colour map
def noise2(shape, scale, seed):
    g = np.random.default_rng(seed).random((max(2, shape[0] // scale + 2), max(2, shape[1] // scale + 2)))
    yy = np.linspace(0, shape[0] / scale, shape[0], endpoint=False); xx = np.linspace(0, shape[1] / scale, shape[1], endpoint=False)
    y0 = np.floor(yy).astype(int); x0 = np.floor(xx).astype(int); fy = (yy - y0)[:, None]; fx = (xx - x0)[None, :]
    fy = fy * fy * (3 - 2 * fy); fx = fx * fx * (3 - 2 * fx)
    a = g[y0][:, x0]; b = g[y0][:, x0 + 1]; c = g[y0 + 1][:, x0]; d = g[y0 + 1][:, x0 + 1]
    return a * (1 - fx) * (1 - fy) + b * fx * (1 - fy) + c * (1 - fx) * fy + d * fx * fy


def seg_d(X, Y, p, q):
    px, py = p; qx, qy = q; dx, dy = qx - px, qy - py
    t = np.clip(((X - px) * dx + (Y - py) * dy) / max(dx * dx + dy * dy, 1e-9), 0, 1)
    return np.hypot(X - (px + t * dx), Y - (py + t * dy))


def ink(img, X, Y, pts, w, col, alpha=1.0):
    d = np.full(X.shape, 1e9)
    for p, q in zip(pts, pts[1:]): d = np.minimum(d, seg_d(X, Y, p, q))
    a = np.clip((w - d) / max(w * .5, .6), 0, 1)[..., None] * alpha
    img[:] = img * (1 - a) + col * a


def scribble(rng, x0, x1, y, h):
    """Handwriting-like polyline (illegible): small loops and strokes along a baseline."""
    pts = []; x = x0
    while x < x1:
        n = rng.integers(2, 5)
        for _ in range(n):
            pts.append((x, y - rng.uniform(.2, 1.0) * h)); x += rng.uniform(.25, .6) * h
            pts.append((x, y + rng.uniform(-.1, .15) * h)); x += rng.uniform(.2, .5) * h
            if x >= x1: break
        pts.append(None); x += rng.uniform(.6, 1.4) * h
    out = []; cur = []
    for p in pts:
        if p is None:
            if len(cur) > 1: out.append(cur)
            cur = []
        else: cur.append(p)
    if len(cur) > 1: out.append(cur)
    return out


def fibre(h, w, seed, amt=.035):
    return 1 + amt * (noise2((h, w), 3, seed) - .5) + amt * .8 * (noise2((h, w), 14, seed + 1) - .5) \
        + amt * .6 * (np.random.default_rng(seed + 2).random((h, w)) - .5)


def paint_cover(img, k, seed):
    x0, y0, x1, y1 = cover_tile(k); h, w = y1 - y0, x1 - x0
    Y, X = np.mgrid[0:h, 0:w].astype(np.float64)
    base = srgb(COVERS[k]); dark = base * .62
    t = np.zeros((h, w, 3)) + base
    t *= fibre(h, w, seed)[..., None]
    # printed frame (x = along the length, head at x = w; y = 0 spine side)
    m = 14
    frame = (np.abs(X - m) < 1.3) | (np.abs(X - (w - m)) < 1.3) | (np.abs(Y - m) < 1.3) | (np.abs(Y - (h - m)) < 1.3)
    frame &= (X > m - 2) & (X < w - m + 2) & (Y > m - 2) & (Y < h - m + 2)
    t[frame] = t[frame] * .35 + dark * .65
    # title band at the head end (printed block of characters: illegible solid glyph blocks)
    rng = np.random.default_rng(seed)
    gx = w - 62
    for i in range(3):
        cy = h * .5 + (i - 1) * 30
        blk = (np.abs(X - gx) < 11) & (np.abs(Y - cy) < 11)
        hol = (noise2((h, w), 4, seed + 10 + i) > .55)
        t[blk & hol] = dark * .9
    # label box (white, three lines; a name written on the first line in pencil)
    lx0, lx1, ly0, ly1 = w * .22, w * .52, h * .28, h * .72
    box = (X > lx0) & (X < lx1) & (Y > ly0) & (Y < ly1)
    t[box] = srgb('ECE6D6') * fibre(h, w, seed + 5, .02)[box][:, None]
    edge = box & ((X < lx0 + 1.5) | (X > lx1 - 1.5) | (Y < ly0 + 1.5) | (Y > ly1 - 1.5))
    t[edge] = dark
    for j in range(3):
        lxj = lx0 + (lx1 - lx0) * (j + .5) / 3 + 6
        ln = box & (np.abs(X - lxj) < .9) & (Y > ly0 + 22)
        t[ln] = dark * 1.1
    for line in scribble(rng, ly0 + 26, ly0 + (ly1 - ly0) * .72, 0, 7):   # written across the first line
        ink(t, X, Y, [(lx0 + (lx1 - lx0) * .5 / 3 + 4 - py, px) for px, py in line], 1.1, srgb('4A4A52'), .85)
    # wear: rubbed edges and corners (lighter fibres), a grubby thumb area at the fore-edge middle, spine fold AO
    edged = np.minimum(np.minimum(X, w - 1 - X), np.minimum(Y, h - 1 - Y))
    n = noise2((h, w), 5, seed + 20)
    rub = np.clip(1 - edged / (5 + 6 * n), 0, 1) ** 1.5
    corner = np.minimum(np.hypot(np.minimum(X, w - X), np.minimum(Y, h - Y)) / 40, 1)
    rub = np.maximum(rub, (1 - corner) * .6 * (n > .35))
    t = t * (1 - rub[..., None] * .45) + srgb('EDE5D0') * (rub[..., None] * .45)
    thumb = np.exp(-(((X - w * .55) / (w * .18)) ** 2 + ((Y - (h - 8)) / 26) ** 2))
    t *= (1 - .10 * thumb * noise2((h, w), 6, seed + 30))[..., None]
    t *= (1 - .12 * np.exp(-Y / 6))[..., None]                       # spine fold shadow
    img[y0:y1, x0:x1] = t
    # one-pixel-wide guard around the tile already in base colour (x0-2.. are cleared to the cover colour)
    img[y0 - 2:y1 + 2, x0 - 2:x0] = base; img[y0 - 2:y1 + 2, x1:x1 + 2] = base


def paint_page(img, region, seed, right):
    x0, y0, x1, y1 = region; h, w = y1 - y0, x1 - x0
    Y, X = np.mgrid[0:h, 0:w].astype(np.float64)
    t = np.zeros((h, w, 3)) + srgb('E9E1CB')
    t *= fibre(h, w, seed, .03)[..., None]
    rng = np.random.default_rng(seed)
    gutter_x = 0 if right else w - 1          # right page: spine at image x = 0
    # ruled lines across (constant image y), 8 mm apart; a top margin; faint blue
    pitch = h / (BL / .008)
    for j in range(3, int(h / pitch)):
        y = j * pitch + 6
        ln = np.abs(Y - y) < .7
        t[ln] = t[ln] * .7 + srgb('8BA2B8') * .3
    # handwriting, blue-black, on most lines
    inkc = srgb('2B3550')
    for j in range(4, int(h / pitch) - 1):
        if rng.random() < .12: continue
        y = j * pitch + 6 - 1
        xa = (22 if right else 10) + rng.uniform(0, 8)
        xb = w - (10 if right else 22) - rng.uniform(0, 60 if rng.random() < .3 else 10)
        for line in scribble(rng, xa, xb, y, pitch * .55):
            ink(t, X, Y, line, .75, inkc, .9)
    # red marking: ticks at the line ends, one cross, a circled grade and a date line at the top of the right page
    red = srgb('A7413A')
    if right:
        for j in range(5, int(h / pitch) - 2, 2):
            y = j * pitch + 4; xt = w - 24 + rng.uniform(-4, 4)
            ink(t, X, Y, [(xt - 5, y - 4), (xt - 1, y + 1), (xt + 8, y - 11)], 1.2, red)
        y = 9 * pitch + 4; xt = w - 26
        ink(t, X, Y, [(xt - 5, y - 9), (xt + 5, y + 1)], 1.2, red); ink(t, X, Y, [(xt + 5, y - 9), (xt - 5, y + 1)], 1.2, red)
        cx, cy = w * .72, 2.0 * pitch
        ang = np.linspace(0, 2 * np.pi * 1.08, 40)
        ink(t, X, Y, [(cx + 17 * math.cos(a), cy + 11 * math.sin(a)) for a in ang], 1.2, red)
        for line in scribble(rng, cx - 8, cx + 8, cy + 5, 9): ink(t, X, Y, line, 1.1, red)
    # AO / curl shading painted in: gutter shadow and a soft fore-edge darkening; a fingertip smudge
    dg = np.abs(X - gutter_x)
    t *= (1 - .38 * np.exp(-dg / 10) - .10 * np.exp(-dg / 40))[..., None]
    df = np.abs(X - (w - 1 - gutter_x))
    t *= (1 - .06 * np.exp(-df / 6))[..., None]
    img[y0:y1, x0:x1] = t


def paint_strip(img, k, seed):
    x0, y0, x1, y1 = strip(k); h, w = y1 - y0, x1 - x0
    Y, X = np.mgrid[0:h, 0:w].astype(np.float64)
    pages = srgb('DDD3B9') * fibre(h, w, seed, .03)[..., None]
    lines = .06 * np.sin(Y / h * np.pi * 16 + 2 * noise2((h, w), 30, seed)) * (noise2((h, w), 2, seed + 1) > .3)
    t = pages * (1 + lines[..., None])
    t *= (1 - .18 * (1 - np.abs(Y / (h - 1) * 2 - 1)) ** 2)[..., None] * 1.0   # pages darker in the middle of the block (AO)
    cov = srgb(COVERS[k])
    edge = (Y < 3.5) | (Y > h - 4.5)
    t[edge] = cov * .82
    t *= (1 - .08 * noise2((h, w), 8, seed + 3))[..., None]
    img[y0:y1, x0:x1] = t


def paint_pencil(img):
    x0, y0, x1, y1 = PENCIL; h, w = y1 - y0, x1 - x0
    Y, X = np.mgrid[0:h, 0:w].astype(np.float64)
    u = X / (w - 1); face = np.floor(Y / h * 6)
    red, blue = srgb('9E3E37'), srgb('2F4D7C')
    t = np.where((u < .5)[..., None], red, blue) * (1 + .07 * ((face % 2) - .5))[..., None]
    t[np.abs(u - .5) < .004] = srgb('C9B07A')                     # thin gold joint band
    wood = srgb('D6B27E') * (1 + .08 * (noise2((h, w), 4, 7) - .5))[..., None]
    sc = .06 + .01 * np.sin(Y / h * 12 * np.pi)
    cone = (u < .03 + sc * 0 - .0) | (u > .97)
    t[(u < .03) | (u > .97)] = wood[(u < .03) | (u > .97)]
    t[u < .012] = red * .8; t[u > .988] = blue * .8                # leads
    wear = noise2((h, w), 10, 9) > .8
    m = wear & (u > .03) & (u < .97)
    t[m] = t[m] * .88 + srgb('D6B27E') * .12
    img[y0:y1, x0:x1] = t


def paint():
    img = np.zeros((A, A, 3)) + srgb('DDD3B9')
    for k in range(6): paint_cover(img, k, 100 + k)
    paint_page(img, PAGE_L, 300, right=False)
    paint_page(img, PAGE_R, 301, right=True)
    paint_page(img, PAGE_TOP, 302, right=False)
    for k in range(6): paint_strip(img, k, 400 + k)
    paint_pencil(img)
    x0, y0, x1, y1 = CREAM_PATCH
    img[y0:y1, x0:x1] = srgb('E6DECA')
    im = bpy.data.images.new(TEX_NAME, width=A, height=A, alpha=True)
    a = np.ones((A, A, 4), np.float32); a[:, :, :3] = np.clip(np.flipud(img), 0, 1)
    im.pixels.foreach_set(a.ravel()); im.file_format = 'PNG'; im.filepath_raw = str(TEX / (TEX_NAME + '.png')); im.save()
    return im


def hook(m, im):
    nt = m.node_tree; n = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = im
    im.filepath = '//Textures/' + TEX_NAME + '.png'
    nt.links.new(t.outputs['Color'], n.inputs['Base Color'])


def finish(o):
    me = o.data
    bm = bmesh.new(); bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-7)
    bm.to_mesh(me); bm.free(); me.update(); me.calc_loop_triangles()
    tris = len(me.loop_triangles)
    assert tris <= BUDGET, tris
    zs = [v.co.z for v in me.vertices]
    assert abs(min(zs)) < 1e-6, min(zs)
    assert min(p.area for p in me.polygons) > 1e-11
    # every face whose normal points down must be under something (only the turned corner's underside is allowed)
    return tris


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    o, paper, pen = build_mesh()
    tris = finish(o)
    im = paint(); hook(paper, im); hook(pen, im)
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.context.scene.unit_settings.system = 'METRIC'
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT / (NAME + '.blend')), compress=True)
    bpy.ops.export_scene.fbx(filepath=str(OUT / (NAME + '.fbx')), use_selection=True, axis_forward='-Z', axis_up='Y',
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True,
                             use_triangles=True, mesh_smooth_type='OFF', add_leaf_bones=False, path_mode='STRIP',
                             embed_textures=False, bake_anim=False)
    rep = {NAME: {'dimensions_m': [round(x, 4) for x in o.dimensions], 'tris': tris, 'budget': BUDGET,
                  'slots': [m.name for m in o.data.materials], 'uv': [u.name for u in o.data.uv_layers],
                  'bounds_min': [round(min(v.co[i] for v in o.data.vertices), 4) for i in range(3)],
                  'bounds_max': [round(max(v.co[i] for v in o.data.vertices), 4) for i in range(3)]}}
    (OUT / 'BuildReport.json').write_text(json.dumps(rep, indent=2) + '\n')
    print('[r6]', rep)


main()
