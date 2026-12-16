"""Re-import preview geometry and compare its envelope to the original window pieces."""
import bpy,math,sys,json
from pathlib import Path
from collections import Counter
out=Path(sys.argv[-1])
source=Path.cwd()/'Assets/_Project/Art/ParadoxSanctuary/V10_3/Lookdev/NaveReturn.fbx'

def inspect(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(path),use_custom_normals=True)
    part=[o for o in bpy.context.scene.objects if o.type=='MESH']
    assert len(part)==1,(path,len(part))
    ob=part[0];m=ob.data;m.calc_loop_triangles()
    world=[ob.matrix_world@v.co for v in m.vertices]
    p=[(-a.x,a.z,-a.y) for a in world]
    return m,p

def which(v,bay,j):
    x,y,z=v
    anchor=-20.106-1.976*bay
    X=(-x-75.61)/17.76;Y=(y-14.62)/7.66
    phi=math.atan2(X,Y)
    return anchor-1.082<=z<=anchor+.139 and j*math.pi/32-.028<=phi<=(j+2)*math.pi/32+.028 and .953<=math.hypot(X,Y)<=1.055

ref,points=inspect(out/'R4Legacy23.fbx')
quant=lambda q:tuple(round(x*1000) for x in q)
sig={(i,j): {quant(q) for q in points if which(q,i,j)} for i in (2,3) for j in (9,23)}
expected={(i,j):sum(all(quant(points[v]) in q for v in t.vertices) for t in ref.loop_triangles) for (i,j),q in sig.items()}
m,p=inspect(source)
stats={}
for i in (2,3):
    for j in (9,23):
        role=Counter()
        tri=[t for t in m.loop_triangles if all(quant(p[v]) in sig[(i,j)] for v in t.vertices)]
        for t in tri:
            u=m.uv_layers.active.data[t.loops[0]].uv[0];role[int(u//4)]+=1
        stats[(i,j)]=len(tri)
        print('origin',i,j,len(tri),dict(role))
        assert len(tri)==expected[(i,j)] and 180<len(tri)<800 and set(role)<=set((1,7,8,10)),(i,j,len(tri),expected[(i,j)],role)

for name,bays in [('R4Quiet',[3]),('R4Splay',[3]),('R4Key',[3]),('R4Rhythm',[2,3]),('R4Arch',[3]),('R4ArchRhythm',[2,3])]:
    m,p=inspect(out/(name+'.fbx'))
    assert all(t.area>1e-10 for t in m.loop_triangles)
    assert sum(len(x) for x in (m.uv_layers,))>=1
    bounds=[(round(min(a[i] for a in p),4),round(max(a[i] for a in p),4)) for i in range(3)]
    tags=Counter()
    for tri in m.loop_triangles:
        tag=[(i,j) for i in bays for j in (9,23) if all(which(p[v],i,j) for v in tri.vertices)]
        assert len(tag)==1,(name,tri.index,[p[v] for v in tri.vertices])
        tags[tag[0]]+=1
    print('preview',name,'triangles',len(m.loop_triangles),'bounds',bounds, 'per pane',dict(tags))
    assert len(tags)==2*len(bays)
(out/'replacement-counts.json').write_text(json.dumps({'r4_original':{f'{i}-{j}':n for (i,j),n in stats.items()}},indent=2)+'\n')
print('[R4] imports and existing aperture masks passed')
