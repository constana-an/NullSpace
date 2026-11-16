"""Geometry buffers for the school compiler (chapter 4, School_v1).

A Buf collects polygons with a palette key (texture id + tint, spalette.py) and a surface mode; build() makes one
Blender object with:
  colour attribute "Col"  (byte, sRGB)   = tint                       -> FBX vertex colour -> Unity COLOR
  colour attribute "Alb"  (float, linear) = bounce albedo for the bake (removed before export)
  UV "Tex"   (UV0) = metric texture coordinates (metres / the texture's metres per repeat)
  UV "Light" (UV1) = light-map atlas (filled by the compiler's unwrap)
  UV "Id"    (UV2) = (texture id, surface mode)
  UV "VL"    (UV3) = (blue of the vertex light, 0): faces in mode VERTEX carry their baked light per corner, red and
                     green in UV "Light" (they have no atlas island), blue here (filled by the compiler's vertex bake)
Faces may be smooth-shaded (cylinders, lathes, tubes): the bake then sees a round surface.
Coordinates: Blender x = Unity x, Blender y = Unity z (North), Blender z = Unity y (up). Room-local.
Planar grids with rectangular holes keep every cell edge on shared grid lines (no T-junctions inside a plane).
"""
import math

import bpy
from mathutils import Matrix, Vector

import spalette as P

V = Vector


def _axes(n):
    """Texture axes for a face normal: horizontal faces map (x, y); walls map (along, z) so textures stay upright."""
    n = V(n)
    ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
    if az >= ax and az >= ay:
        return V((1, 0, 0)), V((0, 1, 0))
    if ax >= ay:
        return V((0, 1, 0)), V((0, 0, 1))
    return V((1, 0, 0)), V((0, 0, 1))


class Buf:
    def __init__(self, name, world_offset=(0.0, 0.0, 0.0)):
        self.name = name
        self.verts, self.faces, self.keys, self.modes, self.uvax, self.smooth = [], [], [], [], [], []
        self._index = {}
        # texture coordinates are taken in level space, so neighbouring rooms' terrazzo lines up
        self.offset = V(world_offset)

    def _v(self, p):
        key = (round(p[0], 5), round(p[1], 5), round(p[2], 5))
        i = self._index.get(key)
        if i is None:
            i = len(self.verts)
            self.verts.append(V(p))
            self._index[key] = i
        return i

    def poly(self, pts, key, normal=None, mode=P.BAKED, uvax=None, smooth=False):
        pts = [V(p) for p in pts]
        n = V((0, 0, 0))
        for k in range(1, len(pts) - 1):
            n += (pts[k] - pts[0]).cross(pts[k + 1] - pts[0])
        if n.length < 1e-12:
            return
        if normal is not None and n.dot(V(normal)) < 0:
            pts.reverse()
            n = -n
        idx = [self._v(p) for p in pts]
        if len(set(idx)) < 3:
            return
        self.faces.append(idx)
        self.keys.append(key)
        self.modes.append(mode)
        self.uvax.append(uvax or _axes(n))
        self.smooth.append(smooth)

    def quad(self, o, a, b, key, normal=None, mode=P.BAKED, uvax=None):
        o, a, b = V(o), V(a), V(b)
        self.poly([o, o + a, o + a + b, o + b], key, normal if normal is not None else a.cross(b), mode, uvax)

    def empty(self):
        return not self.faces

    def area(self):
        a = 0.0
        for f in self.faces:
            p = [self.verts[i] for i in f]
            for k in range(1, len(p) - 1):
                a += (p[k] - p[0]).cross(p[k + 1] - p[0]).length / 2
        return a

    def build(self):
        me = bpy.data.meshes.new(self.name)
        me.from_pydata([tuple(v) for v in self.verts], [], self.faces)
        me.update()
        col = me.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
        alb = me.color_attributes.new("Alb", "FLOAT_COLOR", "CORNER")
        tex = me.uv_layers.new(name="Tex")
        light = me.uv_layers.new(name="Light")
        ids = me.uv_layers.new(name="Id")
        me.uv_layers.new(name="VL")
        me.polygons.foreach_set("use_smooth", self.smooth)
        for fi, p in enumerate(me.polygons):
            key = self.keys[fi]
            c = P.tint(key)
            a = P.albedo_linear(key)
            t = P.tex(key)
            s = 1.0 / P.metres_for(key)
            A, B = self.uvax[fi]
            for li in p.loop_indices:
                w = V(self.verts[me.loops[li].vertex_index]) + self.offset
                col.data[li].color_srgb = (*c, 1.0)
                alb.data[li].color = (*a, 1.0)
                tex.data[li].uv = (w.dot(A) * s, w.dot(B) * s)
                ids.data[li].uv = (float(t), float(self.modes[fi]))
                light.data[li].uv = (0.0, 0.0)
        me.color_attributes.active_color = col
        me.uv_layers.active = light
        ob = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


def _dedup(xs, eps=1e-4):
    out = []
    for x in sorted(xs):
        if not out or x - out[-1] > eps:
            out.append(x)
    return out


def grid(buf, origin, U, Vv, ulen, vlen, holes, color, normal, ucuts=(), vcuts=(), mode=P.BAKED):
    """Planar rectangle origin + U*u + Vv*v minus holes (u0, u1, v0, v1); color(u, v) -> key at a cell centre."""
    origin, U, Vv = V(origin), V(U), V(Vv)
    us, vs = {0.0, ulen}, {0.0, vlen}
    for (u0, u1, v0, v1) in holes:
        us.update(x for x in (u0, u1) if 0 < x < ulen)
        vs.update(x for x in (v0, v1) if 0 < x < vlen)
    us.update(x for x in ucuts if 0 < x < ulen)
    vs.update(x for x in vcuts if 0 < x < vlen)
    us, vs = _dedup(us), _dedup(vs)
    ax = (U.normalized(), Vv.normalized()) if abs(V(normal).normalized().z) < 0.5 else None
    for i in range(len(us) - 1):
        for j in range(len(vs) - 1):
            cu, cv = (us[i] + us[i + 1]) / 2, (vs[j] + vs[j + 1]) / 2
            if any(u0 < cu < u1 and v0 < cv < v1 for (u0, u1, v0, v1) in holes):
                continue
            key = color(cu, cv)
            if key is None:
                continue
            pts = [origin + U * us[i] + Vv * vs[j], origin + U * us[i + 1] + Vv * vs[j],
                   origin + U * us[i + 1] + Vv * vs[j + 1], origin + U * us[i] + Vv * vs[j + 1]]
            buf.poly(pts, key, normal, mode, ax)


def reveal(buf, origin, U, Vv, OUT, rect, depth, key, mode=P.BAKED, skip=(), keys=None):
    """The faces lining a rectangular hole through a slab from d = 0 to d = depth along OUT, facing into the hole."""
    origin, U, Vv, OUT = V(origin), V(U), V(Vv), V(OUT)
    u0, u1, v0, v1 = rect
    P0 = lambda u, v: origin + U * u + Vv * v
    d = OUT * depth
    k = keys or {}
    if "bottom" not in skip:
        buf.quad(P0(u0, v0), U * (u1 - u0), d, k.get("bottom", key), Vv, mode)
    if "top" not in skip:
        buf.quad(P0(u0, v1), U * (u1 - u0), d, k.get("top", key), -Vv, mode)
    if "left" not in skip:
        buf.quad(P0(u0, v0), Vv * (v1 - v0), d, k.get("left", key), U, mode)
    if "right" not in skip:
        buf.quad(P0(u1, v0), Vv * (v1 - v0), d, k.get("right", key), -U, mode)


def box(buf, center, size, key, rot=None, mode=P.BAKED, skip=(), keys=None):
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


def cylinder(buf, base, axis, radius, length, key, segments=16, caps=(True, True), mode=P.BAKED):
    base, axis = V(base), V(axis).normalized()
    t1 = axis.orthogonal().normalized()
    t2 = axis.cross(t1)
    ring = [t1 * math.cos(2 * math.pi * i / segments) + t2 * math.sin(2 * math.pi * i / segments) for i in range(segments)]
    top = base + axis * length
    for i in range(segments):
        a, b = ring[i] * radius, ring[(i + 1) % segments] * radius
        buf.poly([base + a, base + b, top + b, top + a], key, (a + b), mode)
    if caps[0]:
        buf.poly([base + r * radius for r in ring], key, -axis, mode)
    if caps[1]:
        buf.poly([top + r * radius for r in ring], key, axis, mode)


def disc(buf, center, normal, radius, key, segments=32, mode=P.BAKED):
    c, n = V(center), V(normal).normalized()
    t1 = n.orthogonal().normalized()
    t2 = n.cross(t1)
    pts = [c + (t1 * math.cos(2 * math.pi * i / segments) + t2 * math.sin(2 * math.pi * i / segments)) * radius
           for i in range(segments)]
    buf.poly(pts, key, n, mode)


def wall_rot(w):
    """Rotation whose x = wall U, y = wall OUT, z = up."""
    return Matrix((V(w.U), V(w.OUT), V((0, 0, 1)))).transposed()
