"""Geometry buffers for the Boullee room compiler (chapter 5, Boullee_v1).

A Buf collects polygons with a palette key (bpal.py), a surface mode, per-corner texture coordinates and, for light-
mapped faces, a light-map chart: every chart is a set of faces with its own flat 2D coordinates in metres (a lathe
strip unrolled, a wall projected on its plane), so the atlas is laid out by a rectangle packer (pack_charts) instead of
an automatic unwrap: strips pack edge to edge, nothing is wasted inside rings, and texel density is exact.

build() makes one Blender object with:
  colour attribute "Col" (byte, sRGB) = tint                         -> FBX vertex colour -> Unity COLOR
  colour attribute "Alb" (float, linear) = bounce albedo for the bake (removed before export)
  UV "Tex"   (UV0) = texture coordinates in texture repeats
  UV "Light" (UV1) = light-map atlas (mode BAKED) | red, green of the per-corner light (mode VERTEX)
  UV "Id"    (UV2) = (texture id, surface mode)
  UV "VL"    (UV3) = (blue of the per-corner light, surface finish bpal.finish: 0 matte, 1 polished, 2 honed)
Coordinates: Blender x = Unity x (east), Blender y = Unity z (north), Blender z = Unity y (up). Room-local metres,
origin = floor top centre.
"""
import math

import bpy
from mathutils import Vector

import bpal as P

V = Vector


class Buf:
    def __init__(self, name):
        self.name = name
        self.verts, self.faces, self.keys, self.modes, self.uv0, self.smooth = [], [], [], [], [], []
        self.chart_of, self.luv = [], []      # per face: chart id (or None), per-corner chart coordinates (metres)
        self.charts = {}                      # chart id -> [face indices]
        self.vlx = {}                         # face index -> UV "VL".x (A8 C5M: 1 + reveal seconds of an emissive star)
        self._index = {}

    def _v(self, p, share):
        if not share:
            self.verts.append(V(p))
            return len(self.verts) - 1
        key = (round(p[0], 5), round(p[1], 5), round(p[2], 5))
        i = self._index.get(key)
        if i is None:
            i = len(self.verts)
            self.verts.append(V(p))
            self._index[key] = i
        return i

    def poly(self, pts, key, uv0, normal=None, mode=P.BAKED, chart=None, luv=None, smooth=False):
        """pts: corners; uv0: per-corner texture coordinates (repeats); normal: the side the face looks at;
        chart + luv: light-map chart id and per-corner chart coordinates in metres (mode BAKED only)."""
        pts = [V(p) for p in pts]
        uv0 = list(uv0)
        luv = list(luv) if luv is not None else None
        # A14 (asset-qa): a mitred quad whose two corners meet (cornice corners) left a zero-length edge; drop corners
        # that coincide with the previous one (the face becomes the triangle it really is)
        keep = [k for k in range(len(pts)) if (pts[k] - pts[k - 1]).length > 1e-6]
        if len(keep) < len(pts):
            pts, uv0 = [pts[k] for k in keep], [uv0[k] for k in keep]
            luv = [luv[k] for k in keep] if luv is not None else None
            if len(pts) < 3:
                return
        n = V((0, 0, 0))
        for k in range(1, len(pts) - 1):
            n += (pts[k] - pts[0]).cross(pts[k + 1] - pts[0])
        if n.length < 1e-10:
            return
        if normal is not None and n.dot(V(normal)) < 0:
            pts.reverse()
            uv0.reverse()
            if luv is not None:
                luv.reverse()
        idx = [self._v(p, smooth) for p in pts]
        if len(set(idx)) < 3:
            return
        if mode == P.BAKED and chart is None:
            raise ValueError(f"{self.name}: light-mapped face without a chart ({key})")
        fi = len(self.faces)
        self.faces.append(idx)
        self.keys.append(key)
        self.modes.append(mode)
        self.uv0.append(uv0)
        self.smooth.append(smooth)
        self.chart_of.append(chart if mode == P.BAKED else None)
        self.luv.append(luv if mode == P.BAKED else None)
        if mode == P.BAKED:
            self.charts.setdefault(chart, []).append(fi)

    def empty(self):
        return not self.faces

    def area(self, mode=None):
        a = 0.0
        for fi, f in enumerate(self.faces):
            if mode is not None and self.modes[fi] != mode:
                continue
            p = [self.verts[i] for i in f]
            for k in range(1, len(p) - 1):
                a += (p[k] - p[0]).cross(p[k + 1] - p[0]).length / 2
        return a

    # -------------------------------------------------------------------------------- atlas

    def chart_rects(self):
        """chart id -> (umin, vmin, width, height) in metres."""
        out = {}
        for cid, fis in self.charts.items():
            us = [uv[0] for fi in fis for uv in self.luv[fi]]
            vs = [uv[1] for fi in fis for uv in self.luv[fi]]
            out[cid] = (min(us), min(vs), max(us) - min(us), max(vs) - min(vs))
        return out

    def build(self, placement=None, res=1):
        """placement: chart id -> (x0, y0 texels, density texels/m, rect); res: atlas size."""
        me = bpy.data.meshes.new(self.name)
        me.from_pydata([tuple(v) for v in self.verts], [], self.faces)
        me.update()
        col = me.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
        alb = me.color_attributes.new("Alb", "FLOAT_COLOR", "CORNER")
        tex = me.uv_layers.new(name="Tex")
        light = me.uv_layers.new(name="Light")
        ids = me.uv_layers.new(name="Id")
        vl = me.uv_layers.new(name="VL")
        me.polygons.foreach_set("use_smooth", self.smooth)
        if len(me.polygons) != len(self.faces):
            raise RuntimeError(f"{self.name}: {len(self.faces)} faces became {len(me.polygons)} polygons")
        for fi, p in enumerate(me.polygons):
            key = self.keys[fi]
            c = P.tint(key)
            a = P.albedo_linear(key)
            t = P.tex(key)
            cid = self.chart_of[fi]
            place = placement.get(cid) if (placement is not None and cid is not None) else None
            fin = float(P.finish(key))
            for k, li in enumerate(p.loop_indices):
                vl.data[li].uv = (self.vlx.get(fi, 0.0), fin)
                col.data[li].color_srgb = (*c, 1.0)
                alb.data[li].color = (*a, 1.0)
                tex.data[li].uv = self.uv0[fi][k]
                ids.data[li].uv = (float(t), float(self.modes[fi]))
                if place is not None:
                    x0, y0, dens, (um, vm, _, _) = place
                    lu, lv = self.luv[fi][k]
                    light.data[li].uv = ((x0 + (lu - um) * dens) / res, (y0 + (lv - vm) * dens) / res)
                else:
                    light.data[li].uv = (0.0, 0.0)
        me.color_attributes.active_color = col
        me.uv_layers.active = light
        ob = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


def pack_charts(rects, density, gutter=3, max_res=4096, min_fill=0.8):
    """Shelf-pack chart rectangles (metres) into the smallest power-of-two square atlas whose density reaches
    min_fill x the target; returns (res, density, placement {chart: (x0, y0, density, rect)})."""
    items = sorted(rects.items(), key=lambda kv: (-kv[1][3], -kv[1][2], str(kv[0])))

    def fits(res, dens):
        x = y = row_h = 0
        place = {}
        for cid, r in items:
            w = math.ceil(r[2] * dens) + 1
            h = math.ceil(r[3] * dens) + 1
            if w + 2 * gutter > res:
                return None
            if x + w + 2 * gutter > res:
                x, y, row_h = 0, y + row_h, 0
            if y + h + 2 * gutter > res:
                return None
            place[cid] = (x + gutter + 0.5, y + gutter + 0.5, dens, r)
            x += w + 2 * gutter
            row_h = max(row_h, h + 2 * gutter)
        return place

    res = 256
    while True:
        lo, hi, best = 0.5, density, None
        if fits(res, hi) is not None:
            return res, hi, fits(res, hi)
        for _ in range(18):
            mid = (lo + hi) / 2
            if fits(res, mid) is not None:
                lo, best = mid, mid
            else:
                hi = mid
        if (best is not None and best >= min_fill * density) or res >= max_res:
            if best is None:
                raise RuntimeError("charts do not fit the largest atlas")
            return res, best, fits(res, best)
        res *= 2


# ------------------------------------------------------------------------------------------------ shapes

def tex_uv_metric(key, u_m, v_m):
    """Texture repeats for a point u_m, v_m metres along a face (metric keys)."""
    t = P.tile(key)
    return (u_m / t[0], v_m / t[1])


def lathe(buf, segs, n_full, theta_ranges, name, chart_len=12.0, mode=P.BAKED, smooth=False):
    """Surface of revolution around the z axis.
    segs: [(r0, z0, r1, z1, key, facing, v_rows)] — a profile segment, its key, facing = +1 when the face looks toward
    the axis / up from a tread (the room side), v_rows = texture row offset (Ashlar keys) so joints land on edges.
    n_full: segments for the full circle; theta_ranges: [(t0, t1)] radians, multiples of 2 pi / n_full.
    Each segment becomes strips; light-mapped strips are cut into charts of at most chart_len metres."""
    dt = 2 * math.pi / n_full
    for si, (r0, z0, r1, z1, key, facing, vrow) in enumerate(segs):
        rr = (r0 + r1) / 2
        L = math.hypot(r1 - r0, z1 - z0)
        if L < 1e-6:
            continue
        # face normal in (r, z): perpendicular to the profile; facing chooses the room side
        nr, nz = (z1 - z0) / L, -(r1 - r0) / L
        if facing * (-nr if abs(nr) > 1e-6 else nz) < 0:   # inward (toward the axis) or up for flat treads
            nr, nz = -nr, -nz
        t = P.tile(key)
        if t is not None:
            n_rep = max(1, round(2 * math.pi * max(rr, 0.3) / t[0]))     # whole repeats round the circle: no seam
        for (ta, tb) in theta_ranges:
            k0, k1 = round(ta / dt), round(tb / dt)
            per_chart = max(1, int(chart_len / max(rr * dt, 1e-3)))
            for k in range(k0, k1):
                a, b = k * dt, (k + 1) * dt
                p = lambda r, z, th: V((r * math.cos(th), r * math.sin(th), z))
                pts = [p(r0, z0, a), p(r0, z0, b), p(r1, z1, b), p(r1, z1, a)]
                nrm = V((nr * math.cos((a + b) / 2), nr * math.sin((a + b) / 2), nz))
                if t is not None:
                    ua, ub = a / (2 * math.pi) * n_rep, b / (2 * math.pi) * n_rep
                    if isinstance(P.KEYS[key][2], tuple):
                        rows = P.ASHLAR_BLOCKS
                        va, vb = vrow / rows, (vrow + L / P.KEYS[key][2][1]) / rows
                    else:
                        va, vb = 0.0, L / t[1]
                    uv = [(ua, va), (ub, va), (ub, vb), (ua, vb)]
                else:
                    uv = [(0, 0)] * 4
                chart = None
                luv = None
                if mode == P.BAKED:
                    chart = (name, si, ta, (k - k0) // per_chart)
                    luv = [(a * rr, 0.0), (b * rr, 0.0), (b * rr, L), (a * rr, L)]
                buf.poly(pts, key, uv, nrm, mode, chart, luv, smooth)


def planar(buf, pts, key, normal, U, Vax, chart, mode=P.BAKED, uv_fn=None):
    """A flat polygon; its chart coordinates are its projection on (U, Vax); texture: metric (along U, V) or uv_fn(p)."""
    U, Vax = V(U).normalized(), V(Vax).normalized()
    pts = [V(p) for p in pts]
    if uv_fn is not None:
        uv = [uv_fn(p) for p in pts]
    elif P.tile(key) is not None:
        uv = [tex_uv_metric(key, p.dot(U), p.dot(Vax)) for p in pts]
    else:
        uv = [(0, 0)] * len(pts)
    luv = [(p.dot(U), p.dot(Vax)) for p in pts] if mode == P.BAKED else None
    buf.poly(pts, key, uv, normal, mode, chart if mode == P.BAKED else None, luv)


def grid_rect(buf, origin, U, Vax, ulen, vlen, holes, key, normal, chart, mode=P.BAKED, uv_fn=None):
    """Rectangle origin + U u + V v minus rectangular holes (u0, u1, v0, v1), as cells on shared grid lines."""
    origin, U, Vax = V(origin), V(U).normalized(), V(Vax).normalized()
    us, vs = {0.0, ulen}, {0.0, vlen}
    for (u0, u1, v0, v1) in holes:
        us.update(x for x in (u0, u1) if 0 < x < ulen)
        vs.update(x for x in (v0, v1) if 0 < x < vlen)
    us, vs = sorted(us), sorted(vs)
    for i in range(len(us) - 1):
        for j in range(len(vs) - 1):
            cu, cv = (us[i] + us[i + 1]) / 2, (vs[j] + vs[j + 1]) / 2
            if any(u0 < cu < u1 and v0 < cv < v1 for (u0, u1, v0, v1) in holes):
                continue
            pts = [origin + U * us[i] + Vax * vs[j], origin + U * us[i + 1] + Vax * vs[j],
                   origin + U * us[i + 1] + Vax * vs[j + 1], origin + U * us[i] + Vax * vs[j + 1]]
            planar(buf, pts, key, normal, U, Vax, chart, mode, uv_fn)


def box(buf, center, size, key, mode=P.VERTEX, skip=()):
    c, h = V(center), V(size) / 2
    faces = {
        "+x": ((1, 0, 0), (0, 1, 0), (0, 0, 1)), "-x": ((-1, 0, 0), (0, 1, 0), (0, 0, 1)),
        "+y": ((0, 1, 0), (1, 0, 0), (0, 0, 1)), "-y": ((0, -1, 0), (1, 0, 0), (0, 0, 1)),
        "+z": ((0, 0, 1), (1, 0, 0), (0, 1, 0)), "-z": ((0, 0, -1), (1, 0, 0), (0, 1, 0)),
    }
    for nm, (n, a, b) in faces.items():
        if nm in skip:
            continue
        n, a, b = V(n), V(a), V(b)
        fc = V((n.x * h.x, n.y * h.y, n.z * h.z))
        ea = V((a.x * h.x, a.y * h.y, a.z * h.z))
        eb = V((b.x * h.x, b.y * h.y, b.z * h.z))
        pts = [c + fc - ea - eb, c + fc + ea - eb, c + fc + ea + eb, c + fc - ea + eb]
        t = P.tile(key)
        uv = [tex_uv_metric(key, q.dot(a), q.dot(b)) for q in pts] if t else [(0, 0)] * 4
        buf.poly(pts, key, uv, n, mode)
