"""Hero room (H1) shared helpers: scene reset, a face buffer that builds meshes with per-face materials and
per-face (optionally tilted) shading normals, colour helpers. Blender 5.2, headless.

Coordinates: Blender x = Unity x, Blender y = Unity z (North), Blender z = Unity y (up).
Room H interior: x, y in [-4, 4], z in [0, 4] (collision ceiling at 4; the visible vault rises above it).
"""
import math
import random

import bmesh
import bpy
from mathutils import Matrix, Vector

V = Vector
Z = V((0.0, 0.0, 1.0))


def hexc(h, a=1.0):
    h = h.lstrip("#")
    srgb = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    lin = [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in srgb]
    return (*lin, a)


def reset(preview):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    prefs.compute_device_type = "METAL"
    prefs.get_devices()
    for d in prefs.devices:
        d.use = d.type == "METAL"
    sc.cycles.device = "GPU"
    sc.cycles.use_adaptive_sampling = True
    sc.cycles.adaptive_threshold = 0.03 if preview else 0.012
    sc.cycles.samples = 48 if preview else 512
    sc.cycles.use_denoising = True
    sc.cycles.max_bounces = 10
    sc.cycles.diffuse_bounces = 3
    sc.cycles.glossy_bounces = 3
    sc.cycles.transmission_bounces = 8
    sc.cycles.transparent_max_bounces = 16
    sc.cycles.sample_clamp_indirect = 8.0
    sc.render.resolution_x, sc.render.resolution_y = (854, 480) if preview else (1920, 1080)
    sc.render.resolution_percentage = 100
    sc.view_settings.view_transform = "AgX"
    sc.view_settings.look = "AgX - Medium High Contrast"
    sc.world = bpy.data.worlds.new("World")
    return sc


def link(ob):
    bpy.context.scene.collection.objects.link(ob)
    return ob


class MeshBuf:
    """Collects polygons; build() makes one object. Each face may face a hint point/direction and carry a tilt
    (degrees) for its shading normal, the trick the engine can reproduce on a geometrically flat surface."""

    def __init__(self, name):
        self.name = name
        self.verts, self.faces, self.mats, self.normals = [], [], [], []
        self._index = {}

    def _v(self, p):
        key = (round(p[0], 4), round(p[1], 4), round(p[2], 4))
        i = self._index.get(key)
        if i is None:
            i = len(self.verts)
            self.verts.append(V(p))
            self._index[key] = i
        return i

    def poly(self, pts, mat=0, toward=None, away=None, normal_dir=None, tilt=0.0, seed=None, shade=None):
        pts = [V(p) for p in pts]
        n = (pts[1] - pts[0]).cross(pts[2] - pts[0])
        for k in range(2, len(pts) - 1):  # robust normal for slivers
            if n.length > 1e-9:
                break
            n = (pts[k] - pts[0]).cross(pts[k + 1] - pts[0])
        if n.length < 1e-10:
            return
        n.normalize()
        c = sum(pts, V()) / len(pts)
        want = None
        if toward is not None:
            want = V(toward) - c
        elif away is not None:
            want = c - V(away)
        elif normal_dir is not None:
            want = V(normal_dir)
        if want is not None and n.dot(want) < 0:
            pts.reverse()
            n = -n
        idx = [self._v(p) for p in pts]
        if len(set(idx)) < 3:
            return
        sn = n
        if shade is not None:
            sn = V(shade).normalized()
        elif tilt:
            rnd = random.Random(seed if seed is not None else len(self.faces) * 7919 + 13)
            a = rnd.uniform(0, 2 * math.pi)
            t1 = n.orthogonal().normalized()
            t2 = n.cross(t1)
            axis = (t1 * math.cos(a) + t2 * math.sin(a)).normalized()
            sn = (Matrix.Rotation(math.radians(tilt * rnd.uniform(0.55, 1.0)), 3, axis) @ n).normalized()
        self.faces.append(idx)
        self.mats.append(mat)
        self.normals.append(sn)

    def tri(self, a, b, c, mat=0, **kw):
        self.poly([a, b, c], mat, **kw)

    def build(self, materials, solidify=0.0):
        me = bpy.data.meshes.new(self.name)
        me.from_pydata([tuple(v) for v in self.verts], [], self.faces)
        me.update()
        for m in materials:
            me.materials.append(m)
        loop_normals = [None] * len(me.loops)
        for fi, p in enumerate(me.polygons):
            p.material_index = self.mats[fi]
            p.use_smooth = True
            for li in p.loop_indices:
                loop_normals[li] = self.normals[fi]
        me.normals_split_custom_set([tuple(n) for n in loop_normals])
        ob = link(bpy.data.objects.new(self.name, me))
        if solidify:
            mod = ob.modifiers.new("paper", "SOLIDIFY")
            mod.thickness = solidify
            mod.offset = -1.0
            mod.use_even_offset = True
        return ob


def box(name, center, size, material, rot=None):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    m = Matrix.Translation(V(center)) @ (rot.to_matrix().to_4x4() if rot else Matrix()) @ Matrix.Diagonal(
        (size[0], size[1], size[2], 1.0))
    bmesh.ops.transform(bm, matrix=m, verts=bm.verts)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(material)
    return link(bpy.data.objects.new(name, me))


def text(name, body, loc, rot_euler, size, material, align="CENTER"):
    cu = bpy.data.curves.new(name, "FONT")
    cu.body = body
    cu.size = size
    cu.align_x = align
    cu.align_y = "CENTER"
    cu.extrude = 0.002
    ob = link(bpy.data.objects.new(name, cu))
    ob.location = loc
    ob.rotation_euler = rot_euler
    cu.materials.append(material)
    return ob


def point_in_poly(p, poly):
    x, y = p
    inside = False
    n = len(poly)
    for i in range(n):
        x1, y1 = poly[i]
        x2, y2 = poly[(i + 1) % n]
        if (y1 > y) != (y2 > y):
            xi = x1 + (y - y1) * (x2 - x1) / (y2 - y1)
            if x < xi:
                inside = not inside
    return inside
