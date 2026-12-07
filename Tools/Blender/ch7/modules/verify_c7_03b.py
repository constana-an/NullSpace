"""使用 Blender 原生 FBX 导入复查 UV2、AO、面数和既有接口。"""
import argparse
import hashlib
import json
import math
import sys
from collections import defaultdict
from pathlib import Path

import bpy

D = Path(__file__).resolve().parent


def checksum(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def uv_area(pts):
    a,b,c = pts
    return abs((b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0]))*.5


def overlaps(a,b):
    for tri in (a,b):
        for p,q in zip(tri,tri[1:]+tri[:1]):
            x,y=q[1]-p[1],p[0]-q[0]
            pa=[u*x+v*y for u,v in a]; pb=[u*x+v*y for u,v in b]
            if min(max(pa),max(pb))-max(min(pa),min(pb))<=2e-9*math.hypot(x,y):
                return False
    return True


def check_mesh(o):
    mesh = o.data
    mesh.calc_loop_triangles()
    uv2 = mesh.uv_layers.get('UV2_Lightmap')
    ao = mesh.color_attributes.get('AO')
    points = [tuple(el.uv) for el in uv2.data] if uv2 else []
    bins = defaultdict(list)
    tris = []
    oob = deg = intersections = 0
    for t in mesh.loop_triangles if uv2 else ():
        tri = tuple(points[i] for i in t.loops)
        if uv_area(tri)<5e-14:
            deg += 1
            continue
        if any(x<-1e-7 or x>1+1e-7 for uv in tri for x in uv):
            oob += 1
        x0,x1 = [int(f(v[0] for v in tri)*63) for f in (min,max)]
        y0,y1 = [int(f(v[1] for v in tri)*63) for f in (min,max)]
        cells = [(x,y) for x in range(x0,x1+1) for y in range(y0,y1+1)]
        candidates = {i for cell in cells for i in bins[cell]}
        intersections += sum(overlaps(tri,tris[i]) for i in candidates)
        for cell in cells:
            bins[cell].append(len(tris))
        tris.append(tri)
    values = [v.color[0] for v in ao.data] if ao else []
    return {'网格':o.name,'三角面':len(mesh.loop_triangles),'UV2存在':bool(uv2),'UV2重复占面':intersections,
            'UV2越界三角面':oob,'UV2退化三角面':deg,'AO顶点色存在':bool(ao and values),
            'AO范围':[round(min(values),4),round(max(values),4)] if values else [],
            '通过':bool(uv2 and values) and not any((oob,deg,intersections))}


def nodes(scene):
    controls = [o for o in scene.objects if o.type=='EMPTY']
    root = next(o for o in controls if o.parent is None)
    def text_area(o):
        value = o.get('text_area_m',[])
        return value if isinstance(value,str) else [round(a,5) for a in value]
    data = {o.name:{'父节点':o.parent.name if o.parent else None,
                    '局部矩阵':[[round(a,5) for a in row] for row in o.matrix_local],
                    'text_area_m':text_area(o)}
            for o in controls}
    all_mats = {m.name for o in scene.objects if o.type=='MESH' for m in o.data.materials if m}
    return root.name,data,sorted(all_mats)


def imported(path):
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.object.delete(use_global=False)
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    bpy.ops.import_scene.fbx(filepath=str(path),use_image_search=False,use_custom_props=True)
    return bpy.context.scene


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('pack',choices=('modules','props2'))
    parser.add_argument('--stage',action='store_true')
    parser.add_argument('--baseline',action='store_true')
    opt = parser.parse_args(sys.argv[sys.argv.index('--')+1:])
    directory = D.parent/opt.pack
    work = directory/'.03b'
    export = directory/'export'
    names = ('ServiceBell','Item_Mask','Item_Tag_Patina','Item_Gel_Patina','CloakroomCheckTray')
    if opt.pack=='modules':
        keys = ('StallSeat','StallSeat_Double','NicheStatue') + tuple(
            'HangingCoat_'+k+suffix for k in ('Overcoat','Cloak','Dress') for suffix in ('','_A','_B'))
        names = tuple(f'{key}_LOD{lod}' for key in keys for lod in (0,1))
    selected = sorted('SM_C7_'+name for name in names)
    unlisted = {p.name:checksum(p) for p in export.glob('*.fbx') if p.stem not in selected}
    baseline = work/'接口基线.json'
    if opt.baseline:
        work.mkdir(exist_ok=True)
        data = {key:nodes(imported(export/(key+'.fbx'))) for key in selected if (export/(key+'.fbx')).exists()}
        baseline.write_text(json.dumps({'模型接口':data,'非本轮FBX哈希':unlisted},ensure_ascii=False,indent=2))
        return
    initial = (json.loads(baseline.read_text()) if baseline.exists() else
               json.loads((directory/'Interfaces_03b.json').read_text())['基线'])
    old_hashes = initial['非本轮FBX哈希']
    differences = {key:{'基线':old_hashes.get(key),'当前':unlisted.get(key)}
                   for key in sorted(set(unlisted)|set(old_hashes)) if old_hashes.get(key)!=unlisted.get(key)}
    if differences:
        print('共享工作区清单外 FBX 差异',list(differences),flush=True)
    read_path = work/'export' if opt.stage else export
    details = {}
    interfaces = {}
    for key in selected:
        sc = imported(read_path/(key+'.fbx'))
        results = [check_mesh(o) for o in sc.objects if o.type=='MESH']
        details[key] = results
        cur = nodes(sc)
        old = initial['模型接口'].get(key)
        if old is not None:
            old_root,old_nodes,old_mats = old
            current_mats = sorted(set(cur[2])-({'Fabric'} if 'HangingCoat' in key else set()))
            good = old_root==cur[0] and old_nodes==cur[1] and current_mats==old_mats
        else:
            good = True
        interfaces[key] = {'通过':good,'根节点':cur[0],'节点':cur[1],'材质槽':cur[2],'新增':old is None}
    target = work if opt.stage else directory
    qa = target/'UV2_AO_QA.json'
    keep = json.loads(qa.read_text()) if qa.exists() else {}
    keep.update(details)
    qa.write_text(json.dumps(keep,ensure_ascii=False,indent=2)+'\n')
    (target/'Interfaces_03b.json').write_text(json.dumps(
        {'非本轮FBX逐文件哈希复核通过':len(set(unlisted)-set(differences)),
         '非本轮FBX哈希差异':differences,'模型':interfaces,'基线':initial},ensure_ascii=False,indent=2)+'\n')
    failed = [(k,m) for k,rows in details.items() for m in rows if not m['通过']]
    failed += [(k,m) for k,m in interfaces.items() if not m['通过']]
    print('C7-03b',len(details),'FBX，未通过',len(failed),flush=True)
    for row in failed:
        print(row,flush=True)
    if failed:
        raise RuntimeError('发布检查未通过')


if __name__=='__main__':
    main()
