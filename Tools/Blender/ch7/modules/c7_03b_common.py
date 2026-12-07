"""C7-03b 网格、贴图、顶点 AO 和限定范围的 FBX 导出。"""
import json
import math
import sys
from collections import defaultdict
from pathlib import Path

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = Path(__file__).resolve().parent
sys.dont_write_bytecode = True
sys.path.insert(0, str(HERE.parent / 'OperaPuzzleKit'))
import c7_asset_pipeline as pipeline
from c7m_mesh_cleanup import nondegenerate_uv


class Geometry:
    def __init__(self):
        self.vertices = []
        self.faces = []
        self.indices = []
        self.smooth = []

    def add(self, verts, faces, slot=0, smooth=True):
        offset = len(self.vertices)
        self.vertices.extend(verts)
        for i, face in enumerate(faces):
            self.faces.append(tuple(offset + j for j in face))
            self.indices.append(slot if isinstance(slot, int) else slot[i])
            self.smooth.append(smooth if isinstance(smooth, bool) else smooth[i])

    def rows(self, rows, slot=0, *, caps=True, loop=False, sharp_bands=()):
        n = len(rows[0])
        count = len(rows)
        faces = [(j*n+i, j*n+(i+1)%n, ((j+1)%count)*n+(i+1)%n, ((j+1)%count)*n+i)
                 for j in range(count if loop else count-1) for i in range(n)]
        flags = [j not in sharp_bands for j in range(count if loop else count-1) for _ in range(n)]
        if caps and not loop:
            faces.extend([tuple(reversed(range(n))), tuple(range((count-1)*n, count*n))])
            flags.extend([False, False])
        self.add([v for row in rows for v in row], faces, slot, flags)

    def tube(self, pts, radius, slot=0, *, sides=6, loop=False, across=(0,1,0)):
        pts = list(map(Vector, pts))
        rows = []
        for i, p in enumerate(pts):
            a = pts[(i-1)%len(pts)] if loop else pts[max(0,i-1)]
            b = pts[(i+1)%len(pts)] if loop else pts[min(len(pts)-1,i+1)]
            t = (b-a).normalized()
            u = t.cross(Vector(across)).normalized()
            if u.length < .5:
                u = t.cross(Vector((0,0,1))).normalized()
            v = t.cross(u)
            r = radius if isinstance(radius, (float, int)) else radius[i]
            rows.append([p + r*(math.cos(j*math.tau/sides)*u + math.sin(j*math.tau/sides)*v)
                         for j in range(sides)])
        self.rows(rows, slot, loop=loop)

    def mesh(self, name, materials, *, ensure_normals=True):
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.vertices, [], self.faces)
        for m in materials:
            me.materials.append(m)
        for p, index, smooth in zip(me.polygons, self.indices, self.smooth):
            p.material_index = index
            p.use_smooth = smooth
        if ensure_normals:
            bm = bmesh.new()
            bm.from_mesh(me)
            bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
            bm.to_mesh(me)
            bm.free()
        me.update()
        return me


def geometry_of(o, transform=None):
    matrix = transform or o.matrix_local
    g = Geometry()
    g.add([matrix @ v.co for v in o.data.vertices],
          [p.vertices[:] for p in o.data.polygons],
          [p.material_index for p in o.data.polygons],
          [p.use_smooth for p in o.data.polygons])
    return g


def triangulate(me):
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.triangulate(bm, faces=list(bm.faces), quad_method='BEAUTY', ngon_method='BEAUTY')
    bm.to_mesh(me)
    bm.free()
    me.update()


def atlas_uv(o, specialized=None):
    """原图集材质沿用局部投影，指定材质可覆盖 UV1。"""
    me = o.data
    uv = me.uv_layers.new(name='UVMap')
    tiles = {'Walnut':0, 'Brass':1, 'Iron':2, 'Oak':8, 'Cream':4, 'CrewBlue':5,
             'Red':6, 'Marble':10, 'Black':14, 'Cork':11, 'Boxwood':3, 'Gilt':7, 'Ivory':15,
             'Enamel':14, 'Glass':10}
    for p in me.polygons:
        m = me.materials[p.material_index]
        axis = max(range(3), key=lambda i:abs(p.normal[i]))
        a,b = [i for i in range(3) if i != axis]
        tile = tiles.get(m.get('tile'), 0)
        for li in p.loop_indices:
            v = me.vertices[me.loops[li].vertex_index].co
            custom = specialized(o,p,m,v) if specialized else None
            uv.data[li].uv = custom if custom is not None else (
                (tile%4+.095+(.5+math.atan(v[a]*3)/math.pi)*.81)/4,
                (tile//4+.095+(.5+math.atan(v[b]*3)/math.pi)*.81)/4)
    uv.active_render = True
    pipeline.lightmap(me)
    nondegenerate_uv([o])


def bake_ao(objects, radius, bias=.00045):
    bpy.context.view_layer.update()
    meshes = [o for o in objects if o.type == 'MESH']
    verts, faces, points = [], [], {}
    for o in meshes:
        transformed = [o.matrix_world@v.co for v in o.data.vertices]
        offset = len(verts)
        verts.extend(transformed)
        faces.extend(tuple(offset+i for i in f.vertices) for f in o.data.polygons)
        points[o] = transformed
    tree = BVHTree.FromPolygons(verts, faces, all_triangles=False)
    for o in meshes:
        colors = o.data.color_attributes
        if 'AO' in colors:
            colors.remove(colors['AO'])
        ao = colors.new(name='AO', type='BYTE_COLOR', domain='POINT')
        normal_matrix = o.matrix_world.to_3x3().inverted().transposed()
        for v,p in zip(o.data.vertices, points[o]):
            n = (normal_matrix@v.normal).normalized()
            axis = Vector((0,0,1) if abs(n.z)<.85 else (0,1,0))
            u = n.cross(axis).normalized()
            w = n.cross(u)
            hits = 0
            for i in range(8):
                a = i*math.tau/8
                d = (n*.79 + (u*math.cos(a)+w*math.sin(a))*.61).normalized()
                hit,_,_,dist = tree.ray_cast(p+n*bias, d, radius)
                if hit is not None:
                    hits += 1-dist/radius
            val = 1-.63*hits/8
            ao.data[v.index].color = (val,val,val,1)
        colors.active_color = ao


def image_file(directory, name, rgb, data=False):
    height,width,_ = rgb.shape
    rgba = np.ones((height,width,4),dtype=np.float32)
    rgba[:,:,:3] = np.clip(rgb,0,1)
    if not data:
        a = rgba[:,:,:3]
        rgba[:,:,:3] = np.where(a<=.0031308,12.92*a,1.055*a**(1/2.4)-.055)
    old = bpy.data.images.get(name)
    if old:
        bpy.data.images.remove(old)
    im = bpy.data.images.new(name,width,height)
    im.colorspace_settings.name = 'Non-Color' if data else 'sRGB'
    im.pixels.foreach_set(rgba.reshape(-1))
    im.filepath_raw = str(directory / 'Textures' / (name+'.png'))
    im.file_format = 'PNG'
    im.save()
    im.pack()
    return im


def bind_images(mat, color, rough, *, metallic=0, sheen=0, bump=0):
    mat.use_nodes = True
    tree = mat.node_tree
    for n in list(tree.nodes):
        if n.type not in {'BSDF_PRINCIPLED','OUTPUT_MATERIAL'}:
            tree.nodes.remove(n)
    bsdf = next(n for n in tree.nodes if n.type=='BSDF_PRINCIPLED')
    tex = tree.nodes.new('ShaderNodeTexImage')
    tex.image = color
    tex.location = (-420,180)
    tree.links.new(tex.outputs['Color'],bsdf.inputs['Base Color'])
    surface = tree.nodes.new('ShaderNodeTexImage')
    surface.image = rough
    surface.location = (-420,-105)
    tree.links.new(surface.outputs['Color'],bsdf.inputs['Roughness'])
    bsdf.inputs['Metallic'].default_value = metallic
    bsdf.inputs['Sheen Weight'].default_value = sheen
    bsdf.inputs['Sheen Roughness'].default_value = .55
    if bump:
        detail = tree.nodes.new('ShaderNodeBump')
        detail.inputs['Strength'].default_value = .24
        detail.inputs['Distance'].default_value = bump
        tree.links.new(surface.outputs['Color'],detail.inputs['Height'])
        tree.links.new(detail.outputs['Normal'],bsdf.inputs['Normal'])
    return tex


def export_targets(directory, targets, *, stage=False, aliases=()):
    dest = directory/'.03b' if stage else directory
    dest.mkdir(exist_ok=True)
    # 从快照制作时，共享图集的 // 路径可能仍以快照目录为根。
    for im in bpy.data.images:
        name = Path(im.filepath).name
        canonical = directory/'Textures'/name
        if name and canonical.is_file():
            im.filepath = str(canonical)
    path = directory/'FBX_RoundTrip.json'
    prior = json.loads(path.read_text())
    groups = defaultdict(dict)
    for name,(root,objects) in targets.items():
        materials = {m for o in objects if o.type=='MESH' for m in o.data.materials}
        active = tuple((old,new) for old,new in aliases if new in materials)
        if any(old in materials for old,new in active):
            raise ValueError(f'{name} 同时引用原材质和专用材质')
        groups[active][name] = (root,objects)
    updates = {}
    try:
        for active,subset in groups.items():
            for old,new in active:
                old.name += '_原包'
                new.name = new['FBX材质名']
            try:
                updates.update(pipeline.export_pack(dest,subset))
            finally:
                for old,new in active:
                    new.name = new['源材质名']
                    old.name = new['FBX材质名']
    finally:
        if not stage:
            prior.update(updates)
            pipeline.js(path,prior)
        else:
            pipeline.js(dest/'FBX_RoundTrip.json',updates)
    if not all(r['通过'] for r in updates.values()):
        raise RuntimeError('FBX 回读失败')
    return updates


def write_materials(directory, mats, *, per_asset=None):
    path = directory/'Materials.json'
    doc = json.loads(path.read_text())
    for m in mats:
        textures = [n.image.name for n in m.node_tree.nodes if n.type=='TEX_IMAGE' and n.image]
        doc['材质'][m.name] = {'贴图':textures,'颜色':m.get('说明','')}
    if per_asset:
        doc['单件材质覆盖'] = per_asset
    pipeline.js(path,doc)
