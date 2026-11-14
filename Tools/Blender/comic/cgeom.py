"""Geometry buffers for the comic room compiler: polygons with a palette key (flat colour + outline id), a surface
mode (baked / unlit / world-lit) and a smooth flag; planar grids with rectangular holes (walls, floor, ceiling with
their openings, no T-junctions inside a plane); boxes, cylinders, cones and low-poly spheres for props.

Coordinates: Blender x = Unity x, Blender y = Unity z (North), Blender z = Unity y (up). Room-local, origin = floor
centre.
"""
import math

import bmesh
import bpy
from mathutils import Matrix, Vector

import cpalette as P

V = Vector


class Buf:
    """Collects polygons for one output object."""

    def __init__(self, name):
        self.name = name
        self.verts, self.faces, self.keys, self.modes, self.smooth = [], [], [], [], []
        self._index = {}

    def _v(self, p):
        key = (round(p[0], 5), round(p[1], 5), round(p[2], 5))
        i = self._index.get(key)
        if i is None:
            i = len(self.verts)
            self.verts.append(V(p))
            self._index[key] = i
        return i

    def poly(self, pts, key, normal=None, mode=P.BAKED, smooth=False):
        pts = [V(p) for p in pts]
        n = V((0, 0, 0))
        for k in range(1, len(pts) - 1):
            n += (pts[k] - pts[0]).cross(pts[k + 1] - pts[0])
        if n.length < 1e-12:
            return
        if normal is not None and n.dot(V(normal)) < 0:
            pts.reverse()
        idx = [self._v(p) for p in pts]
        if len(set(idx)) < 3:
            return
        self.faces.append(idx)
        self.keys.append(key)
        self.modes.append(mode)
        self.smooth.append(smooth)

    def quad(self, o, a, b, key, normal=None, mode=P.BAKED):
        o, a, b = V(o), V(a), V(b)
        self.poly([o, o + a, o + a + b, o + b], key, normal if normal is not None else a.cross(b), mode)

    def empty(self):
        return not self.faces

    def build(self):
        me = bpy.data.meshes.new(self.name)
        me.from_pydata([tuple(v) for v in self.verts], [], self.faces)
        me.update()
        col = me.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
        ids = me.uv_layers.new(name="Light")   # filled by the unwrap later; index 0
        idl = me.uv_layers.new(name="Id")      # x = outline id / 32, y = surface mode
        for fi, p in enumerate(me.polygons):
            c = P.rgb(self.keys[fi])
            depth = P.SHADE_DEPTH.get(self.keys[fi], 1.0)
            oid = P.ID[self.keys[fi]] / 32.0
            p.use_smooth = self.smooth[fi]
            for li in p.loop_indices:
                col.data[li].color_srgb = (*c, depth)   # alpha = shade depth (cpalette.SHADE_DEPTH)
                idl.data[li].uv = (oid, float(self.modes[fi]))
                ids.data[li].uv = (0.0, 0.0)
        me.uv_layers.active = ids
        ids.active_render = True
        ob = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


# ------------------------------------------------------------------------------------------------ planar grids

def grid(buf, origin, U, Vv, ulen, vlen, holes, color, normal, ucuts=(), vcuts=(), mode=P.BAKED, keep=None):
    """A planar rectangle origin + U*u + Vv*v (u in [0, ulen], v in [0, vlen]) cut on every hole edge and extra cut
    line, minus the holes (u0, u1, v0, v1). color(u, v) -> palette key at a cell centre. keep(u, v) -> False drops
    a cell (optional)."""
    origin, U, Vv = V(origin), V(U), V(Vv)
    us = {0.0, ulen}
    vs = {0.0, vlen}
    for (u0, u1, v0, v1) in holes:
        us.update(x for x in (u0, u1) if 0 < x < ulen)
        vs.update(x for x in (v0, v1) if 0 < x < vlen)
    us.update(x for x in ucuts if 0 < x < ulen)
    vs.update(x for x in vcuts if 0 < x < vlen)
    us, vs = sorted(_dedup(us)), sorted(_dedup(vs))
    for i in range(len(us) - 1):
        for j in range(len(vs) - 1):
            cu, cv = (us[i] + us[i + 1]) / 2, (vs[j] + vs[j + 1]) / 2
            if any(u0 < cu < u1 and v0 < cv < v1 for (u0, u1, v0, v1) in holes):
                continue
            if keep is not None and not keep(cu, cv):
                continue
            pts = [origin + U * us[i] + Vv * vs[j], origin + U * us[i + 1] + Vv * vs[j],
                   origin + U * us[i + 1] + Vv * vs[j + 1], origin + U * us[i] + Vv * vs[j + 1]]
            # a cell edge may carry vertices of neighbouring cells only on the grid lines, which every cell shares
            buf.poly(pts, color(cu, cv), normal, mode)


def _dedup(xs, eps=1e-4):
    out = []
    for x in sorted(xs):
        if not out or x - out[-1] > eps:
            out.append(x)
    return out


def reveal(buf, origin, U, Vv, OUT, rect, depth, key, mode=P.BAKED, skip=()):
    """The four faces lining a rectangular hole (u0, u1, v0, v1) through a slab from the plane (d = 0) to d = depth
    along OUT, facing into the opening. skip: any of 'bottom', 'top', 'left', 'right'."""
    origin, U, Vv, OUT = V(origin), V(U), V(Vv), V(OUT)
    u0, u1, v0, v1 = rect
    P0 = lambda u, v: origin + U * u + Vv * v
    d = OUT * depth
    if "bottom" not in skip:
        buf.quad(P0(u0, v0), U * (u1 - u0), d, key, Vv, mode)
    if "top" not in skip:
        buf.quad(P0(u0, v1), U * (u1 - u0), d, key, -Vv, mode)
    if "left" not in skip:
        buf.quad(P0(u0, v0), Vv * (v1 - v0), d, key, U, mode)
    if "right" not in skip:
        buf.quad(P0(u1, v0), Vv * (v1 - v0), d, key, -U, mode)


# ------------------------------------------------------------------------------------------------ solids

def box(buf, center, size, key, rot=None, mode=P.BAKED, skip=(), keys=None):
    """Axis box (optionally rotated by a 3x3 matrix). skip: face names among +x -x +y -y +z -z.
    keys: per-face key overrides {face: key}."""
    c, h = V(center), V(size) / 2
    R = rot if rot is not None else Matrix.Identity(3)
    faces = {
        "+x": ((1, 0, 0), (0, 1, 0), (0, 0, 1)), "-x": ((-1, 0, 0), (0, 1, 0), (0, 0, 1)),
        "+y": ((0, 1, 0), (1, 0, 0), (0, 0, 1)), "-y": ((0, -1, 0), (1, 0, 0), (0, 0, 1)),
        "+z": ((0, 0, 1), (1, 0, 0), (0, 1, 0)), "-z": ((0, 0, -1), (1, 0, 0), (0, 1, 0)),
    }
    for name, (n, a, b) in faces.items():
        if name in skip:
            continue
        n, a, b = V(n), V(a), V(b)
        fc = V((n.x * h.x, n.y * h.y, n.z * h.z))
        ea = V((a.x * h.x, a.y * h.y, a.z * h.z))
        eb = V((b.x * h.x, b.y * h.y, b.z * h.z))
        pts = [c + R @ (fc - ea - eb), c + R @ (fc + ea - eb), c + R @ (fc + ea + eb), c + R @ (fc - ea + eb)]
        buf.poly(pts, (keys or {}).get(name, key), R @ n, mode)


def cylinder(buf, base, axis, radius, length, key, segments=24, caps=(True, True), mode=P.BAKED, smooth=True,
             cap_key=None):
    base, axis = V(base), V(axis).normalized()
    t1 = axis.orthogonal().normalized()
    t2 = axis.cross(t1)
    ring = [t1 * math.cos(2 * math.pi * i / segments) + t2 * math.sin(2 * math.pi * i / segments) for i in range(segments)]
    top = base + axis * length
    for i in range(segments):
        a, b = ring[i] * radius, ring[(i + 1) % segments] * radius
        buf.poly([base + a, base + b, top + b, top + a], key, (a + b), mode, smooth)
    if caps[0]:
        buf.poly([base + r * radius for r in ring], cap_key or key, -axis, mode)
    if caps[1]:
        buf.poly([top + r * radius for r in ring], cap_key or key, axis, mode)


def cone(buf, apex, axis, r_apex, r_base, length, key, segments=28, inner_key=None, mode=P.BAKED):
    """Open lamp shade: outer surface (key), inner surface (inner_key) and a cap at the apex end."""
    apex, axis = V(apex), V(axis).normalized()
    t1 = axis.orthogonal().normalized()
    t2 = axis.cross(t1)
    ring = [t1 * math.cos(2 * math.pi * i / segments) + t2 * math.sin(2 * math.pi * i / segments) for i in range(segments)]
    end = apex + axis * length
    for i in range(segments):
        a, b = ring[i], ring[(i + 1) % segments]
        quad = [apex + a * r_apex, apex + b * r_apex, end + b * r_base, end + a * r_base]
        out = (a + b).normalized() * length - axis * (r_base - r_apex)
        buf.poly(quad, key, out, mode, smooth=True)
        if inner_key:   # 4 mm inside the outer surface: separate vertices, so the smooth normals stay one-sided
            k = 0.004
            inner = [apex + a * (r_apex - k), apex + b * (r_apex - k), end + b * (r_base - k), end + a * (r_base - k)]
            buf.poly(list(reversed(inner)), inner_key, -out, mode, smooth=True)
    buf.poly([apex + r * r_apex for r in ring], key, -axis, mode)


def blob(buf, center, radius, key, squash=1.0, subdiv=2, seed=0, mode=P.BAKED):
    """Low-poly sphere (smooth-shaded icosphere), for foliage."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=radius)
    c = V(center)
    for v in bm.verts:
        v.co = c + V((v.co.x, v.co.y, v.co.z * squash))
    for f in bm.faces:
        pts = [v.co.copy() for v in f.verts]
        n = f.normal.copy()
        n = V((n.x, n.y, n.z / max(squash, 1e-3))).normalized()
        buf.poly(pts, key, (sum(pts, V()) / len(pts)) - c, mode, smooth=True)
    bm.free()


def disc(buf, center, normal, radius, key, segments=32, mode=P.BAKED):
    c, n = V(center), V(normal).normalized()
    t1 = n.orthogonal().normalized()
    t2 = n.cross(t1)
    pts = [c + (t1 * math.cos(2 * math.pi * i / segments) + t2 * math.sin(2 * math.pi * i / segments)) * radius
           for i in range(segments)]
    buf.poly(pts, key, n, mode)


def ring(buf, center, normal, r0, r1, key, segments=32, mode=P.BAKED):
    c, n = V(center), V(normal).normalized()
    t1 = n.orthogonal().normalized()
    t2 = n.cross(t1)
    for i in range(segments):
        a0, a1 = 2 * math.pi * i / segments, 2 * math.pi * (i + 1) / segments
        d0 = t1 * math.cos(a0) + t2 * math.sin(a0)
        d1 = t1 * math.cos(a1) + t2 * math.sin(a1)
        buf.poly([c + d0 * r0, c + d1 * r0, c + d1 * r1, c + d0 * r1], key, n, mode)
