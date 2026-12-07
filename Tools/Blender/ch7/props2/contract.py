"""C7-02 的 UV2、顶点 AO、动作和净空复查。"""
from pathlib import Path
import bpy,json,math
from mathutils import Vector
from mathutils.bvhtree import BVHTree
p=Path(__file__).resolve().parent
s=bpy.context.scene
counts={}; bad=[];moves={};ranges={}; inspections={}
def sample(c,f,owner_only=None):
    s.frame_set(f); bpy.context.view_layer.update()
    root=next(x for x in c.objects if x.parent is None)
    verts=[];faces=[]
    for o in c.all_objects:
        if o.type!='MESH' or (owner_only and o.parent==root):continue
        a=root.matrix_world.inverted()@o.matrix_world
        n=len(verts);verts.extend(a@v.co for v in o.data.vertices)
        faces.extend(tuple(n+i for i in fp.vertices) for fp in o.data.polygons)
    return BVHTree.FromPolygons(verts,faces),verts
for c in bpy.data.collections:
    if not c.name.endswith('_VIS'):continue
    counts[c.name]=0; ranges[c.name]=[1.,0.]
    for o in c.objects:
        if o.type=='EMPTY':
            if o.animation_data and o.animation_data.action:
                poses=[]
                for f in (1,50):
                    s.frame_set(f); poses.append({'位置':list(o.location),'转角':list(o.rotation_euler),'缩放':list(o.scale)})
                moves[o.name]=poses
            continue
        if o.type!='MESH':continue
        m=o.data
        if len(m.uv_layers)!=2:bad.append((o.name,'UV 层数'));continue
        if not m.color_attributes.get('AO'):bad.append((o.name,'缺少 AO'))
        else:
            ao=[cc.color[0] for cc in m.color_attributes['AO'].data]
            ranges[c.name][0]=min([ranges[c.name][0],*ao])
            ranges[c.name][1]=max([ranges[c.name][1],*ao])
        uv=m.uv_layers[1]; boxes=[]
        for f in m.polygons:
            ps=[uv.data[k].uv for k in f.loop_indices]
            x1=min(v.x for v in ps);y1=min(v.y for v in ps);x2=max(v.x for v in ps);y2=max(v.y for v in ps)
            if min(x1,y1,x2,y2)<0 or max(x1,y1,x2,y2)>1 or x2-x1<1e-9 or y2-y1<1e-9:
                bad.append((o.name,f.index,'零面积或越界'))
            boxes.append((x1,x2,y1,y2,f.index))
        active=[]
        for x1,x2,y1,y2,face in sorted(boxes):
            active=[a for a in active if a[1]-x1>1e-7]
            for a1,a2,b1,b2,prev in active:
                if min(y2,b2)-max(y1,b1)>1e-7:bad.append((o.name,face,prev,'UV2 相交'))
            active.append((x1,x2,y1,y2,face))
        counts[c.name]+=len(boxes)
gate=bpy.data.collections['CourtGate']; trap=bpy.data.collections['StageTrap']
for key in ('CourtGate','StageTrap'):
    source=bpy.data.collections[key]
    tree0,v0=sample(source,1); tree50,v50=sample(source,50)
    if key=='CourtGate':
        rays=[(i*2.198/40-1.099,j*2.198/40+.001) for i in range(41) for j in range(41)]
        blocked=[(x,z) for x,z in rays if tree50.ray_cast(Vector((x,-1.8,z)),Vector((0,1,0)),3.6)[0]]
    else:
        rays=[(i*2.198/40-1.099,j*2.198/40-1.099) for i in range(41) for j in range(41)]
        blocked=[(x,y) for x,y in rays if tree50.ray_cast(Vector((x,y,.3)),Vector((0,0,-1)),.38)[0]]
    inspections[key]={'采样':len(rays),'阻挡数':len(blocked),'阻挡位置':blocked}
    if key=='StageTrap':
        frames={}
        for f in (1,6,12,18,24,30,36,42,48,50):
            s.frame_set(f);bpy.context.view_layer.update()
            root=next(x for x in source.objects if x.parent is None)
            q=next(x for x in source.all_objects if x.type=='EMPTY' and x.name=='Lift_Platform_Move')
            w=next(x for x in source.all_objects if x.type=='EMPTY' and x.name=='Hatch_Pivot')
            def independent(parent):
                verts=[];faces=[]
                for o in parent.children:
                    a=root.matrix_world.inverted()@o.matrix_world
                    n=len(verts);verts.extend(a@v.co for v in o.data.vertices)
                    faces.extend(tuple(n+i for i in fp.vertices) for fp in o.data.polygons)
                return BVHTree.FromPolygons(verts,faces)
            frames[f]=len(independent(q).overlap(independent(w)))
        inspections[key]['舱盖平台相交面数']=frames
(p/'ContractQA.json').write_text(json.dumps({'每件面片':counts,'异常':bad,'顶点AO范围':ranges,'净空':inspections,'动作':moves},ensure_ascii=False,indent=2))
print('CONTRACT',len(bad),{x:y['阻挡数'] for x,y in inspections.items()},flush=True)
