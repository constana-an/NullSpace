from collections import defaultdict
from pathlib import Path
import json,sys
import bpy
from mathutils import Vector
D=Path.cwd();sys.path.insert(0,str(D));sys.dont_write_bytecode=True
from verify_c7_03b import imported,nodes
from rework_c7_03d import NAMES
runs=json.loads((D/'placements.json').read_text())['栏杆整段']
out={}
for p in sorted((D/'.03d/export').glob('*.fbx')):
    base,lod=p.stem.rsplit('_LOD',1)
    area=runs[base]['区']
    ref=nodes(imported(D/'export'/p.name))[:2]
    scene=imported(p)
    new=nodes(scene)[:2]
    assert ref==new,(p,ref,new)
    ob=next(o for o in scene.objects if o.type=='MESH')
    me=ob.data
    cap_mat='M_C7R_'+NAMES[area][0]
    fs={f.index for f in me.polygons if me.materials[f.material_index].name==cap_mat}
    adjacent=defaultdict(set)
    for i in fs:
        for v in me.polygons[i].vertices:adjacent[v].add(i)
    pieces=[]
    while fs:
        seen={fs.pop()}
        todo=list(seen)
        while todo:
            more={f for v in me.polygons[todo.pop()].vertices for f in adjacent[v]}-seen
            todo.extend(more);seen.update(more)
        fs-=seen
        pieces.append(seen)
    def xy_span(group):
        pts=[(ob.matrix_world@me.vertices[i].co).xy for j in group for i in me.polygons[j].vertices]
        return max(max(p[k] for p in pts)-min(p[k] for p in pts) for k in (0,1))
    cap=max(pieces,key=xy_span)
    pts={i for j in cap for i in me.polygons[j].vertices}
    line=[Vector(v)+Vector((0,0,{'01':1.026,'02':1.010,'08':1.000}[area])) for v in runs[base]['路径米']]
    distances=[min(((ob.matrix_world @ me.vertices[i].co)-v).length for i in pts) for v in line]
    assert max(distances)<.17,(p,max(distances))
    counts=defaultdict(int)
    for i in cap:
        for k in me.polygons[i].edge_keys:counts[k]+=1
    assert all(n==2 for n in counts.values()),(p,{k:n for k,n in counts.items() if n!=2})
    out[p.stem]={'根矩阵与03c一致':True,'扶手网格连续闭合':True,'全路径截面数':len(line),
                 '最大截面中心到表面距离米':round(max(distances),6),'扶手三角数':len(cap)}
(D/'.03d/Connectivity_03d.json').write_text(json.dumps(out,ensure_ascii=False,indent=2)+'\n')
print('闭合扶手与根点均通过',len(out),flush=True)
