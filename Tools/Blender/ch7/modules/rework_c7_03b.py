"""仅替换 C7-03b 点名的模块。入口为上一轮 C7_Modules.blend。"""
import json
import math
import sys
from collections import deque
from pathlib import Path
from random import Random

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

D = Path(__file__).resolve().parent
sys.path.insert(0,str(D))
from c7_03b_common import (Geometry, atlas_uv, bake_ao, bind_images, export_targets,
                          geometry_of, image_file, pipeline, triangulate, write_materials)

PREFIX = 'SM_C7_'
TYPES = ('Overcoat', 'Cloak', 'Dress')
SCENE = bpy.context.scene
TARGETS = {}
MODS = {}
MATERIALS = bpy.data.materials
STAGE = '--stage' in sys.argv
VELOUR = MATERIALS.get('M_C7M_OxbloodVelvet')


def assets(key, lod):
    name = f'{PREFIX}{key}_LOD{lod}'
    c = bpy.data.collections[name]
    root = next(o for o in c.objects if o.type=='EMPTY' and o.parent is None)
    c.hide_viewport = c.hide_render = False
    TARGETS[name] = (root,list(c.objects))
    MODS[name] = c
    return c,root


def velvet():
    name = 'M_C7M_OxbloodVelvet_03b_Seats'
    material = MATERIALS.get(name) or VELOUR.copy()
    material.name = name
    material['FBX材质名'] = VELOUR.name
    material['源材质名'] = name
    original = D.parents[3]/'Assets/_Project/Art/Chapter7/OperaReference/Textures/T_Opera_Velvet.png'
    source = bpy.data.images.load(str(original),check_existing=True)
    w,h = source.size
    fiber = np.empty(w*h*4,dtype=np.float32)
    source.pixels.foreach_get(fiber)
    fiber = fiber.reshape(h,w,4)[:,:,:3].mean(axis=2)
    y,x = np.mgrid[:512,:512]/511
    grain = fiber[(y*5*h).astype(int)%h,(x*4*w).astype(int)%w]
    v = (y*2)%1
    edge = np.minimum.reduce([x,1-x,v,1-v])
    seam = 1-.45*np.exp(-edge*26)-.11*np.exp(-((edge-.050)/.017)**2)
    base = np.where((y<.5)[:,:,None],pipeline.rgba('791124')[:3],pipeline.rgba('9E1E38')[:3])
    color = base*(grain*.55+.29)[:,:,None]*seam[:,:,None]
    rough = np.repeat((.74 + (grain-grain.mean())*.32 + (1-seam)*.09)[:,:,None],3,2)
    albedo = image_file(D,'T_C7M_StallVelvet',color)
    sheen = image_file(D,'T_C7M_StallVelvet_Roughness',rough,True)
    bind_images(material,albedo,sheen,sheen=.25,bump=.00024)
    material.diffuse_color = pipeline.rgba('8B1830')
    material['说明'] = '池座原场景 Red / Crimson 色值和 T_Opera_Velvet 纤维，接缝压暗。'
    return material


def clear_seat_back(collection,root,upholstery):
    """收进椅背软包的下缘，避免第 50 帧穿出翻座木底板。"""
    o = next(o for o in collection.objects if o.type=='MESH' and o.parent==root)
    me = o.data
    back = {j for p in me.polygons if me.materials[p.material_index]==upholstery for j in p.vertices}
    for j in back:
        v = me.vertices[j].co
        if v.z<.72:
            limit = .19-.064*ramp((v.z-.563)/.157)
            v.y = max(v.y,limit)
    me.update()
    triangulate(me)
    pipeline.lightmap(me)
    bake_ao(collection.objects,.135)


def seats():
    upholstery = velvet()
    for kind in ('StallSeat','StallSeat_Double'):
        for lod in (0,1):
            c,root = assets(kind,lod)
            for o in c.objects:
                if o.type!='MESH':
                    continue
                me = o.data
                uv = me.uv_layers[0]
                for i,m in enumerate(me.materials):
                    if m==VELOUR:
                        me.materials[i] = upholstery
                seat = o.parent!=root
                for p in me.polygons:
                    if me.materials[p.material_index]!=upholstery:
                        continue
                    p.use_smooth = True
                    for li in p.loop_indices:
                        v = me.vertices[me.loops[li].vertex_index].co
                        x = v.x
                        if not seat and kind.endswith('_Double'):
                            x -= math.copysign(.405,x)
                        u = max(.012,min(.988,.5+x/.53))
                        coord = (v.y+.216)/.495 if seat else (v.z-.778)/.56
                        t = max(.015,min(.985,.5+coord))
                        uv.data[li].uv = (u,t*.49 + (0 if seat else .505))
                from c7m_mesh_cleanup import nondegenerate_uv
                nondegenerate_uv([o])
            clear_seat_back(c,root,upholstery)
    return upholstery


def decimated(ob, target, group=None, factor=1):
    mesh = ob.data
    mesh.calc_loop_triangles()
    modifier = ob.modifiers.new('保留轮廓减面','DECIMATE')
    modifier.ratio = min(1,target/len(mesh.loop_triangles))
    modifier.use_collapse_triangulate = True
    if group:
        modifier.vertex_group = group
        modifier.vertex_group_factor = factor
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    result = bpy.data.meshes.new_from_object(ob.evaluated_get(dg),depsgraph=dg)
    ob.modifiers.remove(modifier)
    return result


def statue_scan():
    original = set(bpy.data.objects)
    path = D.parents[1]/'third_party/terpsichore_lyran/Terpsichore_Lyran.glb'
    bpy.ops.import_scene.gltf(filepath=str(path))
    objects = set(bpy.data.objects)-original
    raw = Geometry()
    for o in sorted(objects,key=lambda o:o.name):
        if o.type=='MESH':
            raw.add([o.matrix_world@v.co for v in o.data.vertices],[p.vertices[:] for p in o.data.polygons])
    for o in objects:
        bpy.data.objects.remove(o,do_unlink=True)
    m = raw.mesh('卡诺瓦原扫描',[],ensure_normals=False)
    bm = bmesh.new()
    bm.from_mesh(m)
    bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.000085)
    bmesh.ops.dissolve_degenerate(bm,edges=list(bm.edges),dist=.000009)
    remaining = set(bm.verts)
    while remaining:
        first = remaining.pop()
        component = [first]
        todo = deque([first])
        while todo:
            v = todo.popleft()
            for e in v.link_edges:
                neighbor = e.other_vert(v)
                if neighbor in remaining:
                    remaining.remove(neighbor)
                    component.append(neighbor)
                    todo.append(neighbor)
        if len(component)<48:
            bmesh.ops.delete(bm,geom=component,context='VERTS')
    rims = [e for e in bm.edges if e.is_boundary]
    print('扫描清理后边界',len(rims),flush=True)
    bmesh.ops.holes_fill(bm,edges=rims,sides=0)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bm.to_mesh(m)
    bm.free()
    m.update()
    return m


def ramp(a):
    x = max(0,min(1,a))
    return x*x*(3-2*x)


def gauss(x,y):
    return math.exp(-x*x-y*y)


def restore_face(mesh):
    """沿扫描正脸的表面法线补回模糊的眼睑和唇线。"""
    eye = Vector((-.55,-.59,1.33))
    gaze = (Vector((-.02,-.08,1.28))-eye).normalized()
    right = gaze.cross(Vector((0,0,1))).normalized()
    up = right.cross(gaze)
    face = [(v,v.normal.copy()) for v in mesh.vertices if v.co.z>=1.17 and v.co.x<=.11]
    for v,normal in face:
        direction = (eye-v.co).normalized()
        weight = ramp((normal.dot(direction)-.16)/.54)
        if weight==0:
            continue
        delta = v.co-eye
        scale = 500*109/(36*delta.dot(gaze))
        px = 250+delta.dot(right)*scale
        py = 250-delta.dot(up)*scale
        sculpt = 0
        for cx,cy in ((270,207),(363,207)):
            t = (px-cx)/25
            ark = math.exp(-t*t*1.6)
            upper = cy-7.2*ark
            lower = cy+5.0*ark
            sculpt += .0026*gauss(t,(py-upper)/4.2)
            sculpt -= .00235*gauss(t,(py-upper+6.6)/5.4)
            sculpt += .00165*gauss(t,(py-lower)/4.7)
            sculpt -= .0011*gauss(t,(py-cy)/5.9)
            sculpt += .00195*gauss(t*.82,(py-(cy-27+4*t*t))/8.3)
        t = (px-321)/25
        line = 324 + 2.4*t*t + 1.7*math.cos(t*5)
        sculpt -= .0024*gauss(t,(py-line)/3.2)
        sculpt += .00215*gauss(t*1.07,(py-line+5.4)/4.8)
        sculpt += .0024*gauss(t*1.12,(py-line-6.5)/5.2)
        v.co += direction*(sculpt*weight)
    mesh.update()


def statue():
    source = statue_scan()
    source_obj = bpy.data.objects.new('临时高模',source)
    SCENE.collection.objects.link(source_obj)
    scan_vectors = [v.co.copy() for v in source.vertices]
    tree = BVHTree.FromPolygons(scan_vectors,[p.vertices[:] for p in source.polygons])
    spin = Matrix.Rotation(.56,3,'Z')
    coords = [spin@v for v in scan_vectors]
    lo,hi = [Vector([f(v[i] for v in coords) for i in range(3)]) for f in (min,max)]
    center = (lo+hi)*.5

    def transform(v):
        p = spin@Vector(v)
        height = (p.z-lo.z)*.78+.0085
        depth = (p.y-hi.y)*.49+.109
        base_weight = max(0,min(1,(.105-height)/.075))
        depth = depth*(1-.34*base_weight)+.025*base_weight
        return ((p.x-center.x)*.75,depth,height)

    def frame_point(px,py):
        # 在扫描正投影中找到琴柱横梁与琴座，弦端收进石框。
        x = .0222+(px-210)*.004899
        z = 1.66725+(210-py)*.004899
        hits = []
        for start,direction in ((-2,1),(2,-1)):
            p,*_ = tree.ray_cast(Vector((x,start,z)),Vector((0,direction,0)),4)
            if p is not None:
                hits.append(p.y)
        if not hits:
            raise RuntimeError(f'琴弦端点未落在扫描琴框 {px} {py}')
        return (x,sum(hits)/len(hits),z)

    strings = [(frame_point(244+i*3.55,106+i*.15),frame_point(249+i*3.15,188))
               for i in range(7)]
    for v in source.vertices:
        v.co = transform(v.co)
    source.update()
    restore_face(source)
    for name,strength in (('眼鼻发束和手指',.75),('远景轮廓',.39)):
        weights = source_obj.vertex_groups.new(name=name)
        for v in source.vertices:
            x,y,z = v.co
            head = ramp((z-1.104)/.111)*(1-ramp((x-.070)/.066))
            hand = max(gauss((x-.213)/.066,(z-1.18)/.098),
                       gauss((x+.225)/.055,(z-.675)/.092))
            weights.add([v.index],1-strength*max(head,.73*hand),'REPLACE')
    low = decimated(source_obj,7780,'眼鼻发束和手指',2.8)
    lowest = decimated(source_obj,2220,'远景轮廓',1.4)
    bpy.data.objects.remove(source_obj,do_unlink=True)
    for lod,me in enumerate((low,lowest)):
        c,root = assets('NicheStatue',lod)
        ob = next(o for o in c.objects if o.type=='MESH')
        root['说明'] = '卡诺瓦《Terpsichore Lyran》开放扫描，保留石雕琴框，补七根均匀细弦。'
        g = Geometry()
        verts = [v.co.copy() for v in me.vertices]
        slots = [int(sum(verts[j][2] for j in p.vertices)/len(p.vertices)<.067) for p in me.polygons]
        g.add(verts,[p.vertices[:] for p in me.polygons],slots,True)
        for a,b in strings:
            g.tube([transform(a),transform(b)],.00088,2,sides=5)
        mats = list(ob.data.materials)
        ob.data = g.mesh(ob.name+'_Mesh',mats)
        triangulate(ob.data)
        for e in ob.data.edges:
            e.use_edge_sharp = False
        atlas_uv(ob)
        bake_ao(c.objects,.105,bias=.0006)
        print('缪斯',lod,len(ob.data.polygons),pipeline.bbox([ob]),flush=True)


def fabric():
    if (m := MATERIALS.get('Fabric')) is None:
        m = MATERIALS.new('Fabric')
    y,x = np.mgrid[:256,:256]/255
    grain = .04*np.sin(x*131*math.tau)*np.cos(y*115*math.tau)
    grain += .035*np.sin(x*45+y*78) + .019*np.sin(x*223-y*351)
    color = np.repeat((.63+grain)[:,:,None],3,2)
    rough = np.repeat((.79+grain*.82)[:,:,None],3,2)
    a = image_file(D,'T_C7M_CoatFabric',color)
    r = image_file(D,'T_C7M_CoatFabric_Roughness',rough,True)
    bind_images(m,a,r,sheen=.30,bump=.00031)
    m.diffuse_color = pipeline.rgba('535A67')
    m['说明'] = '中性织纹。运行时逐实例对 Fabric 的 Base Color 贴图乘以 placements.json 的色值。'
    nt = m.node_tree
    shader = next(n for n in nt.nodes if n.type=='BSDF_PRINCIPLED')
    # 保留直接贴图链接供 FBX 取用，Blender 审图逐实例加乘色节点。
    shader.inputs['Base Color'].default_value = m.diffuse_color
    return m


def garment(kind, variant, mats, lod):
    g = Geometry()
    # 槽序沿用旧件。里衬和收边保留原衣料槽，主衣面使用 Fabric。
    solid = len(mats)-1
    lining = 2
    brass = next(i for i,m in enumerate(mats) if 'Brass' in m.name)
    oak = next(i for i,m in enumerate(mats) if m.name=='M_C7M_Oak')
    trim = next(i for i,m in enumerate(mats) if i not in (solid,lining,brass,oak))
    alt = int(variant=='B')
    coat = kind=='Overcoat'
    cape = kind=='Cloak'
    dress = kind=='Dress'
    hem = {'Overcoat':-1.005,'Cloak':-1.11,'Dress':-1.115}[kind]+alt*({'Overcoat':-.112,'Cloak':.145,'Dress':.104}[kind])
    widest = .157 if coat else .216 if cape else .206
    samples = 26 if not lod else 12
    levels = ((hem,widest-.022,.077),(.88*hem,widest,.093),(.72*hem,widest-.012,.091),
              (.54*hem,.174 if cape else .115,.086),(-.425,.152 if cape else .101 if dress else .117,.081),
              (-.326,.165 if cape else .123,.098),(-.238,.178 if cape else .147,.103),
              (-.177,.170 if cape else .159,.075),(-.139,.127,.054),(-.102,.043+alt*.021,.040))
    if lod:
        levels = tuple(levels[i] for i in (0,2,4,6,8,9))
    rows = []
    for z,rx,ry in levels:
        fallen = max(0,min(1,(-z-.14)/(-hem-.14)))
        row = []
        for i in range(samples):
            a = i*math.tau/samples
            flow = a + (.33 if alt else -.19)*fallen + .12*math.sin(fallen*5+a*3)
            radial = (.009+.026*fallen)*(.78*math.cos((6+alt)*flow)+.32*math.cos(3*flow+.48))
            sway = (.012 if alt else -.008)*fallen
            edge = (.013*math.cos(5*a+.7)+.010*math.sin(3*a))*fallen**5
            row.append((sway+(rx+radial)*math.cos(a),.038*fallen+(ry+radial)*math.sin(a),z+edge))
        rows.append(row)
    # 同一层网格翻起下摆和领口，隐藏的收口与外层共用边界。
    inset = lambda row,dz: [(x*.91,y*.90,z+dz) for x,y,z in row]
    count = len(rows)
    faces = [lining]*samples + [solid]*((count-1)*samples) + [lining]*(samples+2)
    g.rows([inset(rows[0],.018)]+rows+[inset(rows[-1],-.021)],faces)
    surface = BVHTree.FromPolygons([Vector(v) for v in g.vertices], g.faces)

    def cloth_front(x,y,z, offset=0):
        point,*_ = surface.ray_cast(Vector((x,-.40,z)),Vector((0,1,0)),.55)
        return (x,point.y+offset if point is not None else y,z)

    def pinned_curve(points,offset=-.0024):
        step = 2 if not lod or (cape and alt) else 1
        points = list(map(Vector,points))
        samples = [a.lerp(b,i/step) for a,b in zip(points,points[1:]) for i in range(step)]
        return [cloth_front(*p,offset) for p in samples+[points[-1]]]

    # 实木衣架和包铜挂钩。肩线与挂钩轴心沿用前版。
    g.tube([(-.150,.002,-.154),(0,.002,-.078),(.150,.002,-.154)],.011,oak,sides=5 if not lod else 4)
    g.tube([(0,.002,-.083),(0,-.003,-.027),(0,-.021,-.005),
            (0,-.027,.015),(0,-.018,.036),(0,.003,.043),(0,.024,.032),
            (0,.029,.011),(0,.023,-.004)],.0045,brass,sides=6 if not lod else 4,across=(1,0,0))

    if not cape:
        for side in (-1,1):
            wrist = (-.725 if coat else -.548)+(side*.022 if alt else side*-.012)
            center_z = (-.16,-.215,-.318,(wrist-.30)*.50,wrist+.068,wrist)
            widths = (.036,.050,.047,.039,.035,.033)
            sleeve = []
            for j,(z,r) in enumerate(zip(center_z,widths)):
                if lod and j in (1,4):
                    continue
                x = side*(.132+.071*math.sin(j/(len(center_z)-1)*math.pi*.55))
                y = -.013+.012*math.sin(j*.82+side)
                n = 10 if not lod else 6
                sleeve.append([(x+(r+.004*math.cos(3*a+j*.67))*math.cos(a),
                                y+(r+.007+.006*math.sin(4*a+j*.67))*math.sin(a),
                                z+.014*math.cos(a+side))
                               for a in (i*math.tau/n for i in range(n))])
            g.rows(sleeve,solid)
            if not lod:
                cuff = [(x,y,z+.016) for x,y,z in sleeve[-1]]
                g.tube(cuff,.0031,lining,sides=4,loop=True)

    if coat:
        for side in (-1,1):
            end = -.474 if alt else -.343
            lap = [(side*x,y,z) for x,y,z in
                   ((.047,-.039,-.112),(.104,-.074,-.153),(.123 if alt else .114,-.075,-.206),
                    (.079,-.106,-.255),(.091 if alt else .061,-.100,-.292),(.018,-.107,end),
                    (.027,-.110,-.266),(.041,-.091,-.187))]
            lap = [cloth_front(x,y,z,-.009 if .045<abs(x)<.097 else -.004) for x,y,z in lap]
            back = [(x,y+.007,z) for x,y,z in lap]
            g.rows((lap,back),[trim]*len(lap)+[solid,trim])
        for z in (-.432,-.514,-.605):
            g.tube([cloth_front(.019,-.08,z,.004),cloth_front(.019,-.096,z,-.007)],.008 if alt else .0064,brass,sides=6)
    elif cape:
        for side in (-1,1):
            bound = [(side*x,y,z) for x,y,z in
                     ((.036,-.037,-.106),(.060,-.067,-.167),(.078,-.090,-.265),
                      (.095,-.094,-.404),(.115,-.068,-.619),(.134,-.033,hem+.034))]
            g.tube(pinned_curve(bound,-.0034 if lod and alt else -.0024),.0048,trim,sides=5 if not lod else 4)
        g.tube([cloth_front(x,y,z,-.001) for x,y,z in [(-.048,-.069,-.163),(-.024,-.080,-.177),
                (0,-.085,-.180),(.027,-.079,-.174),(.050,-.067,-.161)]],.007,brass,sides=5)
    else:
        waist = -.422 if alt else -.453
        belt = []
        count = 24 if not lod else 13
        for j in range(count):
            a = j*math.tau/count
            direction = Vector((math.cos(a),math.sin(a),0))
            height = waist+.008*math.cos(a)
            point,*_ = surface.ray_cast(.32*direction+Vector((0,.01,height)),-direction,.52)
            if point is None:
                raise RuntimeError('礼服腰带未贴到衣面')
            belt.append(point+.003*direction)
        g.tube(belt,.008,trim,sides=5 if not lod else 4,loop=True)
        mid = -.278 if alt else -.224
        g.tube(pinned_curve([(-.075,-.060,-.149),(-.046,-.086,(mid-.149)*.5),
               (0,-.103,mid),(.047,-.086,(mid-.149)*.5),(.076,-.060,-.149)]),.0045,brass,sides=5)
    return g


def coats():
    f = fabric()
    for kind in TYPES:
        for lod in (0,1):
            key = 'HangingCoat_'+kind
            c,r = assets(key,lod)
            ob = next(o for o in c.objects if o.type=='MESH')
            mats = [m for m in ob.data.materials if m!=f]+[f]
            for v in ('A','B'):
                g = garment(kind,v,mats,lod)
                name = f'{PREFIX}{key}_{v}_LOD{lod}'
                col = bpy.data.collections.get(name) or bpy.data.collections.new(name)
                if not col.users:
                    SCENE.collection.children.link(col)
                col.asset_mark()
                col.hide_viewport = col.hide_render = False
                root = bpy.data.objects.get('ROOT_'+name)
                if root is None:
                    root = r.copy()
                    root.name = 'ROOT_'+name
                    col.objects.link(root)
                root.location = r.location+Vector((0,3.6 if v=='A' else 7.2,0))
                col.instance_offset = root.location
                geo_name = f'Geo_{key}_{v}_Structure' + ('_L1' if lod else '')
                mesh = g.mesh(geo_name+'_Mesh',mats)
                o = bpy.data.objects.get(geo_name)
                if o is None:
                    o = bpy.data.objects.new(geo_name,mesh)
                    col.objects.link(o)
                else:
                    o.data = mesh
                o.parent = root
                triangulate(mesh)
                def tex(o,p,m,v):
                    if m==f: return ((v.x*2+v.y*1.6+.5)%1,(.98+v.z*.7)%1)
                    return None
                atlas_uv(o,tex)
                bake_ao([o],.067)
                TARGETS[name] = (root,[root,o])
                MODS[name] = col
                if v=='A':
                    ob.data = mesh
            TARGETS[c.name] = (r,[r,ob])
    return f


COLORS = {'深蓝':'273A58','墨绿':'26483C','驼色':'9E744B','炭灰':'39383D','酒红':'682E3D'}


def placements(*,write=True):
    path = D/'placements.json'
    data = json.loads(path.read_text())
    rows = [(k,r) for k,items in data['放置'].items() if k.startswith('HangingCoat_') for r in items]
    ranked = sorted(rows,key=lambda item:item[1]['位置'][0])
    palette = ('深蓝','炭灰','驼色','墨绿','深蓝','酒红','炭灰','驼色','墨绿','深蓝')
    variants = ('A','B','A','B','A','B','A','B','B','A')
    rng = Random(7032)
    for i,((key,entry),color,variant) in enumerate(zip(ranked,palette,variants)):
        chosen = f'{key}_{variant}'
        tilt = round(rng.uniform(-3,3),3)
        previous = entry.get('原挂点',entry['位置'])
        x,y,z = previous
        entry.update(原挂点=previous,位置=[round(x+(-.044 if i%2==0 else .044),6),y,z],
                     变体=variant,模块=chosen,材质槽='Fabric',颜色=color,
                     sRGB='#'+COLORS[color],绕Y角度=tilt,绕Y弧度=round(math.radians(tilt),7))
    data['挂衣材质'] = {'槽':'Fabric','颜色空间':'sRGB','混合':'将颜色乘到基础色贴图',
                       '歪斜轴':'本地 Y；以横杆挂钩 ROOT 为轴'}
    if write:
        pipeline.js(path,data)
    return data


def main():
    SCENE.frame_set(1)
    bpy.context.preferences.filepaths.save_version = 0
    seat_material = seats()
    statue()
    cloth = coats()
    reports = export_targets(D,TARGETS,stage=STAGE,aliases=[(VELOUR,seat_material)])
    for n,c in MODS.items():
        c.hide_viewport = c.hide_render = n.endswith('_LOD1')
    if not STAGE:
        path = D/'MeshQA.json'
        budgets = json.loads(path.read_text())
        for name,report in reports.items():
            info = report['源']
            cap = 8000 if 'NicheStatue' in name else 1200 if 'StallSeat' in name else 1500
            assert info['triangles']<=cap,(name,info['triangles'],cap)
            budgets[name] = {'三角面':info['triangles'],'LOD0预算':cap,'通过预算':True,
                             '局部包围盒米':info['bounds_m'],'材质':info['materials'],'UV套数':info['min_uv_sets']}
        pipeline.js(path,budgets)
        placements()
        records = {f'{PREFIX}{k}_LOD{lod}':{VELOUR.name:['T_C7M_StallVelvet','T_C7M_StallVelvet_Roughness']}
                   for k in ('StallSeat','StallSeat_Double') for lod in (0,1)}
        write_materials(D,[cloth],per_asset=records)
    bpy.ops.outliner.orphans_purge(do_local_ids=True,do_linked_ids=False,do_recursive=True)
    path = D/('.03b/After.blend' if STAGE else 'C7_Modules.blend')
    bpy.ops.wm.save_as_mainfile(filepath=str(path),relative_remap=True)


if __name__=='__main__':
    main()
