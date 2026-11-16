"""Fine-modelling primitives for the school compiler (chapter 4, School_v1, P1d): bevelled boxes, round bars, bent
tubes, lathed profiles, slabs with a cut-out. Everything is generated into a sgeom.Buf in a local frame (Xf), so a
part can be placed, turned or flipped without touching its code.

Lighting of fine parts: their faces are far smaller than a light-map texel, so the objects built from these
primitives are lit PER VERTEX (surface mode VERTEX, the compiler bakes Cycles light to the face corners). Two rules
follow, and the primitives keep them:
  * large flat faces are cut into cells (`cell`, metres) so a sun patch edge can cross them (a desk top);
  * parts touch, they never interpenetrate (a corner buried in another part bakes black and would shade the whole
    face); long bars get a ring close to each end so contact shadow stays at the end.
Round surfaces are smooth-shaded (Buf smooth faces); bevels of one segment stay flat chamfers.
"""
import math

from mathutils import Vector

import sgeom as G
import spalette as P

V = Vector


class Xf:
    """A local frame: origin + three axes (not necessarily right-handed: a flip mirrors a part)."""

    def __init__(self, o=(0, 0, 0), x=(1, 0, 0), y=(0, 1, 0), z=(0, 0, 1)):
        self.o, self.x, self.y, self.z = V(o), V(x), V(y), V(z)

    def P(self, p):
        return self.o + self.x * p[0] + self.y * p[1] + self.z * p[2]

    def D(self, d):
        return self.x * d[0] + self.y * d[1] + self.z * d[2]

    def at(self, p, x=(1, 0, 0), y=(0, 1, 0), z=(0, 0, 1)):
        """A child frame at local point p with local axes x, y, z."""
        return Xf(self.P(p), self.D(x), self.D(y), self.D(z))


def wall_xf(w):
    """Frame of a wall: x = along (u), y = INTO the room, z = up; origin = the wall's u = 0 at the floor."""
    return Xf(w.o, w.U, V(w.OUT) * -1, (0, 0, 1))


def _axis(lo, hi, r, seg, cell):
    """Lattice coordinates along one axis of a rounded box: (coordinate, bevel offset)."""
    r = max(0.0, min(r, (hi - lo) / 2 - 1e-5))
    a, b = lo + r, hi - r
    pts = []
    if r > 0:
        for k in range(seg, 0, -1):
            t = r * math.tan(math.radians(45.0 * k / seg))
            pts.append((a - t, -t))
    n = max(1, int(math.ceil((b - a) / cell - 1e-6))) if cell else 1
    for i in range(n + 1):
        pts.append((a + (b - a) * i / n, 0.0))
    if r > 0:
        for k in range(1, seg + 1):
            t = r * math.tan(math.radians(45.0 * k / seg))
            pts.append((b + t, t))
    return pts, r


def rbox(buf, xf, lo, hi, key, r=0.004, seg=1, cell=(None, None, None), skip=(), keys=None, mode=P.BAKED):
    """A box lo..hi (local) with every edge bevelled by radius r in `seg` segments per face side (seg 1 = a chamfer
    of two faces, seg 2 = round). `cell` = max cell size per local axis on the flat faces (None = one cell).
    skip / keys name faces "+x" "-x" "+y" "-y" "+z" "-z"."""
    ax = []
    rr = min(r, *( (hi[i] - lo[i]) / 2 - 1e-5 for i in range(3)))
    rr = max(0.0, rr)
    for i in range(3):
        pts, _ = _axis(lo[i], hi[i], rr, seg, cell[i])
        ax.append(pts)

    def vert(c, o):
        ov = V(o)
        if rr <= 0 or ov.length < 1e-9:
            return xf.P(c)
        inner = V(c) - ov
        return xf.P(inner + ov.normalized() * rr)
    smooth = seg >= 2
    for name, fixed, sign in (("+x", 0, 1), ("-x", 0, -1), ("+y", 1, 1), ("-y", 1, -1), ("+z", 2, 1), ("-z", 2, -1)):
        if name in skip:
            continue
        i, j = [k for k in range(3) if k != fixed]
        fc = hi[fixed] if sign > 0 else lo[fixed]
        fo = rr * sign
        n_local = [0, 0, 0]
        n_local[fixed] = sign
        nw = xf.D(n_local)
        uvax = G._axes(nw)
        k_ = (keys or {}).get(name, key)
        A, B = ax[i], ax[j]
        for a in range(len(A) - 1):
            for b in range(len(B) - 1):
                quad = []
                bev = False
                for (da, db) in ((0, 0), (1, 0), (1, 1), (0, 1)):
                    c = [0, 0, 0]
                    o = [0, 0, 0]
                    c[fixed], o[fixed] = fc, fo
                    c[i], o[i] = A[a + da]
                    c[j], o[j] = B[b + db]
                    if o[i] or o[j]:
                        bev = True
                    quad.append(vert(c, o))
                buf.poly(quad, k_, nw, mode, uvax, smooth=smooth and bev)


def plate(buf, xf, o, U, Vv, key, cell=None, mode=P.BAKED, normal=None):
    """A flat rectangle o + U + Vv (local), cut into cells of at most `cell` metres."""
    o, U, Vv = V(o), V(U), V(Vv)
    nu = max(1, int(math.ceil(U.length / cell - 1e-6))) if cell else 1
    nv = max(1, int(math.ceil(Vv.length / cell - 1e-6))) if cell else 1
    nl = V(normal) if normal is not None else U.cross(Vv)
    nw = xf.D(nl)
    uvax = G._axes(nw)
    for i in range(nu):
        for j in range(nv):
            pts = [xf.P(o + U * (a / nu) + Vv * (b / nv)) for (a, b) in ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))]
            buf.poly(pts, key, nw, mode, uvax)


def _ring_ts(length, ring):
    """Parameters 0..1 along a bar: both ends, a ring 3 cm from each end (contact shadow stays there), and one
    every `ring` metres in between."""
    if length < 0.12 or ring >= 1.0:
        return [0.0, 1.0]
    ts = [0.0]
    e = min(0.03, length * 0.2)
    ts.append(e / length)
    n = max(1, int(math.ceil((length - 2 * e) / ring)))
    for i in range(1, n):
        ts.append((e + (length - 2 * e) * i / n) / length)
    ts.append(1.0 - e / length)
    ts.append(1.0)
    return ts


def cyl(buf, xf, p0, p1, r, key, r1=None, seg=10, caps=(True, True), ring=0.25, mode=P.BAKED):
    """A round bar from p0 to p1 (local), radius r (to r1 at p1), smooth-shaded."""
    p0, p1 = V(p0), V(p1)
    r1 = r if r1 is None else r1
    axis = p1 - p0
    length = axis.length
    if length < 1e-6:
        return
    a = axis / length
    t1 = a.orthogonal().normalized()
    t2 = a.cross(t1)
    dirs = [t1 * math.cos(2 * math.pi * i / seg) + t2 * math.sin(2 * math.pi * i / seg) for i in range(seg)]
    ts = _ring_ts(length, ring)
    rings = []
    for t in ts:
        c = p0 + axis * t
        rad = r + (r1 - r) * t
        rings.append([xf.P(c + d * rad) for d in dirs])
    for k in range(len(rings) - 1):
        for i in range(seg):
            j = (i + 1) % seg
            n = xf.D(dirs[i] + dirs[j])
            buf.poly([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], key, n, mode, smooth=True)
    if caps[0]:
        buf.poly(rings[0], key, xf.D(-a), mode)
    if caps[1]:
        buf.poly(rings[-1], key, xf.D(a), mode)


def _fillet(pts, bend, n=4):
    """Round the interior corners of a polyline with radius `bend` (n segments per corner)."""
    pts = [V(p) for p in pts]
    if bend <= 0 or len(pts) < 3:
        return pts
    out = [pts[0]]
    for i in range(1, len(pts) - 1):
        a, b, c = pts[i - 1], pts[i], pts[i + 1]
        d0, d1 = (a - b), (c - b)
        l0, l1 = d0.length, d1.length
        d0, d1 = d0 / l0, d1 / l1
        ang = d0.angle(d1)
        if ang > math.pi - 1e-3:
            out.append(b)
            continue
        cut = min(bend / math.tan(ang / 2), l0 * 0.45, l1 * 0.45)
        s, e = b + d0 * cut, b + d1 * cut
        for k in range(n + 1):
            t = k / n
            out.append((1 - t) ** 2 * s + 2 * (1 - t) * t * b + t * t * e)   # quadratic blend: close to an arc
    out.append(pts[-1])
    return out


def tube(buf, xf, pts, r, key, seg=8, bend=0.0, caps=(True, True), mode=P.BAKED):
    """A round tube along a polyline (local), corners rounded with radius `bend`; smooth-shaded."""
    pts = _fillet(pts, bend)
    n = len(pts)
    tang = []
    for i in range(n):
        d = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)])
        tang.append(d.normalized())
    t1 = tang[0].orthogonal().normalized()
    rings = []
    for i in range(n):
        t1 = (t1 - tang[i] * t1.dot(tang[i])).normalized()     # parallel transport
        t2 = tang[i].cross(t1)
        rings.append(([xf.P(pts[i] + (t1 * math.cos(2 * math.pi * k / seg) + t2 * math.sin(2 * math.pi * k / seg)) * r)
                       for k in range(seg)],
                      [t1 * math.cos(2 * math.pi * (k + 0.5) / seg) + t2 * math.sin(2 * math.pi * (k + 0.5) / seg) for k in range(seg)]))
    for i in range(n - 1):
        for k in range(seg):
            j = (k + 1) % seg
            buf.poly([rings[i][0][k], rings[i][0][j], rings[i + 1][0][j], rings[i + 1][0][k]], key, xf.D(rings[i][1][k]),
                     mode, smooth=True)
    if caps[0]:
        buf.poly(rings[0][0], key, xf.D(-tang[0]), mode)
    if caps[1]:
        buf.poly(rings[-1][0], key, xf.D(tang[-1]), mode)


def lathe(buf, xf, base, axis, profile, key, seg=16, keys=None, mode=P.BAKED):
    """Revolve `profile` [(radius, height along axis), ...] round `axis` (local) at `base`. A radius of 0 closes the
    surface. keys[i] overrides the key of the band between profile points i and i + 1. Smooth-shaded (the
    compiler splits the smoothing at sharp profile corners)."""
    base, a = V(base), V(axis).normalized()
    t1 = a.orthogonal().normalized()
    t2 = a.cross(t1)
    dirs = [t1 * math.cos(2 * math.pi * i / seg) + t2 * math.sin(2 * math.pi * i / seg) for i in range(seg)]
    for k in range(len(profile) - 1):
        (r0, h0), (r1, h1) = profile[k], profile[k + 1]
        kk = (keys or {}).get(k, key)
        flat = abs(h1 - h0) < 1e-6          # a flat annulus / disc: not smoothed
        for i in range(seg):
            j = (i + 1) % seg
            pts = []
            for (rad, h, d) in ((r0, h0, dirs[i]), (r0, h0, dirs[j]), (r1, h1, dirs[j]), (r1, h1, dirs[i])):
                pts.append(xf.P(base + a * h + d * rad))
            # outward normal of the band: radial, tilted by the profile slope
            radial = dirs[i] + dirs[j]
            slope = V((h1 - h0, -(r1 - r0)))    # (radial part, axial part) of the normal
            n = radial.normalized() * slope.x + a * slope.y
            if n.length < 1e-9:
                n = a
            buf.poly(pts, kk, xf.D(n), mode, smooth=not flat)


def slab_with_hole(buf, xf, lo, hi, hole, key, ch=0.004, cell=0.15, mode=P.BAKED, under=False):
    """A slab (local box lo..hi) whose top face has a rectangular cut-out hole = (x0, x1, y0, y1): the top is a grid
    round the hole, the rim has a chamfer `ch`, the sides are plain. The hole's walls are left to the caller."""
    x0, y0, z0 = lo
    x1, y1, z1 = hi
    top = xf.D((0, 0, 1))
    uvax = G._axes(top)
    xs = {x0 + ch, x1 - ch, hole[0], hole[1]}
    ys = {y0 + ch, y1 - ch, hole[2], hole[3]}
    n = max(1, int(math.ceil((x1 - x0) / cell)))
    xs.update(x0 + ch + (x1 - x0 - 2 * ch) * i / n for i in range(1, n))
    n = max(1, int(math.ceil((y1 - y0) / cell)))
    ys.update(y0 + ch + (y1 - y0 - 2 * ch) * i / n for i in range(1, n))
    xs, ys = G._dedup(xs), G._dedup(ys)
    for i in range(len(xs) - 1):
        for j in range(len(ys) - 1):
            cx, cy = (xs[i] + xs[i + 1]) / 2, (ys[j] + ys[j + 1]) / 2
            if hole[0] < cx < hole[1] and hole[2] < cy < hole[3]:
                continue
            buf.poly([xf.P((xs[i], ys[j], z1)), xf.P((xs[i + 1], ys[j], z1)), xf.P((xs[i + 1], ys[j + 1], z1)),
                      xf.P((xs[i], ys[j + 1], z1))], key, top, mode, uvax)
    # chamfer + sides, per edge (the strips share the top grid's vertices along the rim)
    zc = z1 - ch
    for (ax_, fixed_in, fixed_out, coords, nl) in (
            ("x", y0 + ch, y0, xs, (0, -1, 0)), ("x", y1 - ch, y1, xs, (0, 1, 0)),
            ("y", x0 + ch, x0, ys, (-1, 0, 0)), ("y", x1 - ch, x1, ys, (1, 0, 0))):
        cs = [c for c in coords]
        for i in range(len(cs) - 1):
            a, b = cs[i], cs[i + 1]
            ea = a if i > 0 else a - ch          # the outer rim runs to the slab's corner
            eb = b if i < len(cs) - 2 else b + ch
            if ax_ == "x":
                pin = (xf.P((a, fixed_in, z1)), xf.P((b, fixed_in, z1)))
                pout = (xf.P((ea, fixed_out, zc)), xf.P((eb, fixed_out, zc)))
                pbot = (xf.P((ea, fixed_out, z0)), xf.P((eb, fixed_out, z0)))
            else:
                pin = (xf.P((fixed_in, a, z1)), xf.P((fixed_in, b, z1)))
                pout = (xf.P((fixed_out, ea, zc)), xf.P((fixed_out, eb, zc)))
                pbot = (xf.P((fixed_out, ea, z0)), xf.P((fixed_out, eb, z0)))
            nw = xf.D(nl)
            buf.poly([pin[0], pin[1], pout[1], pout[0]], key, xf.D(V(nl) + V((0, 0, 1))), mode, uvax)
            buf.poly([pout[0], pout[1], pbot[1], pbot[0]], key, nw, mode)
    if under:
        buf.poly([xf.P((x0, y0, z0)), xf.P((x1, y0, z0)), xf.P((x1, y1, z0)), xf.P((x0, y1, z0))], key, xf.D((0, 0, -1)), mode)


def basin(buf, xf, hole, z_top, depth, key, mode=P.BAKED, cell=0.12):
    """The inside of a rectangular recess: four walls and a floor, facing inward."""
    x0, x1, y0, y1 = hole
    zb = z_top - depth
    plate(buf, xf, (x0, y0, zb), (x1 - x0, 0, 0), (0, y1 - y0, 0), key, cell, mode, normal=(0, 0, 1))
    plate(buf, xf, (x0, y0, zb), (x1 - x0, 0, 0), (0, 0, depth), key, cell, mode, normal=(0, 1, 0))
    plate(buf, xf, (x0, y1, zb), (x1 - x0, 0, 0), (0, 0, depth), key, cell, mode, normal=(0, -1, 0))
    plate(buf, xf, (x0, y0, zb), (0, y1 - y0, 0), (0, 0, depth), key, cell, mode, normal=(1, 0, 0))
    plate(buf, xf, (x1, y0, zb), (0, y1 - y0, 0), (0, 0, depth), key, cell, mode, normal=(-1, 0, 0))


def blob(buf, xf, c, radius, key_of, seed=0, squash=0.8, detail=1, mode=P.BAKED):
    """A lumpy ball (tree crown, shrub): an icosphere pushed in and out by a hash of the direction.
    key_of(normal_local) -> key per face (the exterior tints faces by their own sun term)."""
    t = (1 + 5 ** 0.5) / 2
    vs = [V(p).normalized() for p in ((-1, t, 0), (1, t, 0), (-1, -t, 0), (1, -t, 0), (0, -1, t), (0, 1, t), (0, -1, -t),
                                      (0, 1, -t), (t, 0, -1), (t, 0, 1), (-t, 0, -1), (-t, 0, 1))]
    fs = [(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6),
          (7, 1, 8), (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)]
    tris = [tuple(vs[i] for i in f) for f in fs]
    for _ in range(detail):
        nxt = []
        for (a, b, c_) in tris:
            ab, bc, ca = (a + b).normalized(), (b + c_).normalized(), (c_ + a).normalized()
            nxt += [(a, ab, ca), (b, bc, ab), (c_, ca, bc), (ab, bc, ca)]
        tris = nxt

    def push(d):
        h = math.sin(d.x * 5.1 + seed) * math.sin(d.y * 4.3 + seed * 1.7) * math.sin(d.z * 6.2 + seed * 0.6)
        k = 1.0 + 0.22 * h
        return V((d.x * k, d.y * k, d.z * k * squash)) * radius
    c = V(c)
    for (a, b, c_) in tris:
        pa, pb, pc = push(a), push(b), push(c_)
        n = (pb - pa).cross(pc - pa)
        if n.dot(pa + pb + pc) < 0:
            n = -n
        buf.poly([xf.P(c + pa), xf.P(c + pb), xf.P(c + pc)], key_of(n.normalized()), xf.D(n), mode)
