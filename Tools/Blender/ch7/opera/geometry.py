"""房间局部 Blender 坐标为 X 东、Y 北、Z 高，只有 JSON 接口交换 Y/Z。"""
import math
from itertools import chain

import bmesh
import bpy
from mathutils import Vector

FACES = ((0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4),
         (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7))
WALLS = {"South": (1, -1), "North": (1, 1), "West": (0, -1), "East": (0, 1)}


def xyz(value):
    return Vector((value["x"], value["z"], value["y"]))


def openings(room, wall):
    for key in ("doors", "windows"):
        for opening in room.get(key, []):
            if opening["wall"] == wall:
                offset = opening.get("offset", 0)
                width = opening.get("width", 2.2)
                bottom = opening.get("elevation", 0)
                yield (offset - width / 2, offset + width / 2,
                       bottom, bottom + opening.get("height", 2.2),
                       opening.get("frameThickness", .15 if key == "doors" else .10), key)


def unblocked(u0, u1, z0, z1, holes):
    """在矩形墙上分割出洞口之外的矩形，连续的竖条共用同一组切线。"""
    xs = sorted({u0, u1, *(min(u1, max(u0, x)) for h in holes for x in h[:2])})
    for a, b in zip(xs, xs[1:]):
        intervals = [(z0, z1)]
        for l, r, bottom, top in holes:
            if l < (a + b) / 2 < r:
                intervals = [(c, d) for c0, d0 in intervals
                             for c, d in ((c0, min(d0, bottom)), (max(c0, top), d0)) if d > c]
        yield from ((a, b, c, d) for c, d in intervals)


def project(point, normal, uv_scale):
    axis = max(range(3), key=lambda i: abs(normal[i]))
    return tuple(point[i] / uv_scale for i in ((0, 1), (0, 2), (1, 2))[2 - axis])


def clip(polygon, axis, value, sign):
    result = []
    for previous, current in zip(polygon[-1:] + polygon[:-1], polygon):
        a = (previous[0][axis] - value) * sign
        b = (current[0][axis] - value) * sign
        if (a > 0) != (b > 0):
            t = a / (a - b)
            result.append((previous[0].lerp(current[0], t), previous[1].lerp(current[1], t)))
        if b <= 0:
            result.append(current)
    return result


def source_islands(mesh):
    roots = list(range(len(mesh.vertices)))

    def root(i):
        while roots[i] != i:
            roots[i] = roots[roots[i]]
            i = roots[i]
        return i

    for edge in mesh.edges:
        a,b = edge.vertices
        roots[root(a)] = root(b)
    return [root(i) for i in range(len(roots))]


class Mesh:
    def __init__(self):
        self.verts = []
        self.faces = []
        self.uvs = []
        self.materials = []
        self.smooth = []
        self.groups = []
        self.group = None

    def append(self, verts, faces, uvs, materials, smooth):
        offset = len(self.verts)
        self.verts.extend(verts)
        self.faces.extend(tuple(i + offset for i in f) for f in faces)
        self.uvs.extend(uvs)
        self.materials.extend(materials)
        self.smooth.extend(smooth)
        self.groups.extend([self.group] * len(faces))

    def part(self, verts, faces, material, uv_scale=1, smooth=False, uvs=None):
        verts = [Vector(p) for p in verts]
        if uvs is None:
            uvs = []
            for face in faces:
                a, b, c = [verts[i] for i in face[:3]]
                n = (b - a).cross(c - a)
                uvs.append([project(verts[i], n, uv_scale) for i in face])
        self.append(verts, faces, uvs, [material] * len(faces), [smooth] * len(faces))

    def box(self, center, size, material, bevel=0, transform=None, uv_scale=1.0, grain_axis=None):
        x, y, z = center
        a, b, c = (v / 2 for v in size)
        verts = [Vector((x + i * a, y + j * b, z + k * c))
                 for k in (-1, 1) for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        faces = FACES
        if bevel > 0:
            bm = bmesh.new()
            vv = [bm.verts.new(v) for v in verts]
            for face in FACES:
                bm.faces.new(vv[i] for i in face)
            bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=2, affect="EDGES")
            bm.verts.index_update()
            verts = [v.co.copy() for v in bm.verts]
            faces = [tuple(v.index for v in f.verts) for f in bm.faces]
            bm.free()
        uvs = None
        if grain_axis is not None:
            uvs = []
            for face in faces:
                a, b, c = [verts[i] for i in face[:3]]
                normal = (b-a).cross(c-a)
                across, along = ((0, 1), (0, 2), (1, 2))[2 - max(range(3), key=lambda i: abs(normal[i]))]
                if across == grain_axis:
                    across, along = along, across
                uvs.append([(verts[i][across]/uv_scale, verts[i][along]/uv_scale) for i in face])
        if transform:
            verts = [transform(v) for v in verts]
        self.part(verts, faces, material, uv_scale, uvs=uvs)

    def reference(self, obj, offset, bounds=None, transform=None, holes=(), substitute=None,
                  omit_planes=(), preserve_islands=False):
        """复制求值网格。裁边时插值 UV；完全在裁切盒里的部件保留连接关系。"""
        self.group = object()
        depsgraph = bpy.context.evaluated_depsgraph_get()
        evaluated = obj.evaluated_get(depsgraph)
        mesh = evaluated.to_mesh()
        try:
            mesh.calc_loop_triangles()
            def point(v):
                p = obj.matrix_world @ v.co + offset
                return transform(p) if transform else p

            coords = [point(v) for v in mesh.vertices]
            uv = mesh.uv_layers.active
            uv = uv.uv if uv else None
            names = [substitute or m.name for m in mesh.materials]
            islands = source_islands(mesh) if preserve_islands else None
            groups = {}
            for tri in mesh.loop_triangles:
                verts = [coords[i] for i in tri.vertices]
                if any(all(abs(v[axis]-plane)<.006 for v in verts) for axis,plane in omit_planes):
                    continue
                polygon = [(p, uv[l].vector.copy() if uv else Vector(project(p, tri.normal, 1)))
                           for p, l in zip(verts, tri.loops)]
                if bounds:
                    for axis, (low, high) in enumerate(zip(*bounds)):
                        polygon = clip(clip(polygon, axis, low, -1), axis, high, 1)
                        if len(polygon) < 3:
                            break
                pieces = [polygon]
                for low, high in holes:
                    keep = []
                    for piece in pieces:
                        for axis in range(3):
                            keep.extend((clip(piece, axis, low[axis], 1), clip(piece, axis, high[axis], -1)))
                            piece = clip(clip(piece, axis, low[axis], -1), axis, high[axis], 1)
                            if len(piece) < 3:
                                break
                    pieces = [piece for piece in keep if len(piece) >= 3]
                for piece in pieces:
                    if len(piece) < 3:
                        continue
                    if islands is not None:
                        self.group = groups.setdefault(islands[tri.vertices[0]],object())
                    material = names[tri.material_index]
                    self.part([p for p, _ in piece], [tuple(range(len(piece)))], material,
                              smooth=mesh.polygons[tri.polygon_index].use_smooth, uvs=[[uv for _, uv in piece]])
        finally:
            evaluated.to_mesh_clear()
            self.group = None

    def build(self, name, materials, weld=True):
        slots = sorted(set(self.materials))
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(self.verts, [], self.faces)
        for slot in slots:
            mesh.materials.append(materials(slot))
        by_name = {name: i for i, name in enumerate(slots)}
        uv = mesh.uv_layers.new(name="UV0")
        mesh.polygons.foreach_set("material_index",[by_name[slot] for slot in self.materials])
        mesh.polygons.foreach_set("use_smooth",self.smooth)
        uv.uv.foreach_set("vector",list(chain.from_iterable(chain.from_iterable(self.uvs))))
        if weld:
            bm = bmesh.new()
            bm.from_mesh(mesh)
            grouped = {}
            for face, group in zip(bm.faces,self.groups):
                if group is not None:
                    grouped.setdefault(group,set()).update(face.verts)
            for group in grouped.values():
                bmesh.ops.remove_doubles(bm,verts=list(group),dist=.000003)
            bmesh.ops.dissolve_degenerate(bm, edges=list(bm.edges), dist=.000002)
            bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_edges],context="VERTS")
            bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
            bmesh.ops.triangulate(bm, faces=list(bm.faces))
            for edge in list(bm.edges):
                if not edge.link_faces:
                    bm.edges.remove(edge)
            for vertex in list(bm.verts):
                if not vertex.link_faces:
                    bm.verts.remove(vertex)
            layer = bm.loops.layers.uv.active
            for face in bm.faces:
                a,b,c = (loop[layer].uv for loop in face.loops)
                u,v = b-a,c-a
                if abs(u.cross(v)) < 2e-9:
                    for loop in face.loops:
                        loop[layer].uv = project(loop.vert.co,face.normal,.55)
            bm.to_mesh(mesh)
            bm.free()
        mesh.update()
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        return obj


def profile(mesh, path, section, material, uv_scale=1):
    """沿平面折线扫掠封口截面，UV 顺着线脚长度连续展开。"""
    verts, faces, uvs = [], [], []
    count = len(section)
    distance = [0]
    arc = [0]
    for a, b in zip(section, section[1:] + section[:1]):
        arc.append(arc[-1] + math.dist(a,b))
    for i, point in enumerate(path):
        if i:
            distance.append(distance[-1] + math.dist(path[i-1], point))
        ahead = Vector(path[min(i+1, len(path)-1)]) - Vector(path[max(i-1, 0)])
        n = Vector((ahead.y, -ahead.x)).normalized()
        verts.extend((point[0] + n.x * y, point[1] + n.y * y, z) for y, z in section)
        if i:
            for j in range(count):
                a = (i - 1) * count
                b = i * count
                k = (j + 1) % count
                faces.append((a+j, a+k, b+k, b+j))
                uvs.append([(distance[i-1]/uv_scale, arc[j]/uv_scale),
                            (distance[i-1]/uv_scale, arc[j+1]/uv_scale),
                            (distance[i]/uv_scale, arc[j+1]/uv_scale),
                            (distance[i]/uv_scale, arc[j]/uv_scale)])
    faces.extend((tuple(reversed(range(count))), tuple(range(len(verts)-count, len(verts)))))
    uvs.extend([list(section), list(section)])
    mesh.part(verts, faces, material, uvs=uvs)
