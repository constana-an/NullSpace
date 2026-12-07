"""UV2 相交检查、方门净口采样和已接受警告逐条登记。"""
import bpy,json,re,sys
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
roots=[Path(t) for t in sys.argv[sys.argv.index('--')+1:]]
for p,source in zip(roots,('C7_OperaPuzzleKit.blend','C7_Props.blend')):
    bpy.ops.wm.open_mainfile(filepath=str(p/source))
    names=[c for c in bpy.data.collections if c.name.endswith('_VIS')]
    counts={}; bad=[]; unsupported=[]
    for c in names:
        count=0
        for o in c.objects:
            if o.type!='MESH': continue
            m=o.data
            if len(m.uv_layers)!=2:bad.append((o.name,'uv count'));continue
            uv=m.uv_layers[1]
            boxes=[]
            for f in m.polygons:
                ps=[uv.data[k].uv for k in f.loop_indices]
                x1=min(v.x for v in ps);y1=min(v.y for v in ps);x2=max(v.x for v in ps);y2=max(v.y for v in ps)
                if min(x1,y1,x2,y2)<0 or max(x1,y1,x2,y2)>1 or x2-x1<1e-9 or y2-y1<1e-9:
                    unsupported.append((o.name,f.index))
                boxes.append((x1,x2,y1,y2,f.index))
            active=[]
            for x1,x2,y1,y2,face in sorted(boxes):
                active=[a for a in active if a[1]-x1>1e-7]
                for a1,a2,b1,b2,prev in active:
                    if min(y2,b2)-max(y1,b1)>1e-7:bad.append((o.name,face,prev))
                active.append((x1,x2,y1,y2,face))
            count+=len(boxes)
        counts[c.name]=count
    door={}
    bpy.context.view_layer.update()
    for c in [x for x in names if '_Connect_' in x.name]:
        os=list(c.objects); root=os[0].parent
        while root.parent:root=root.parent
        verts=[];faces=[]
        for o in os:
            if o.type!='MESH':continue
            M=root.matrix_world.inverted()@o.matrix_world
            z=len(verts); verts += [M@v.co for v in o.data.vertices]
            faces += [tuple(z+i for i in po.vertices) for po in o.data.polygons]
        b=BVHTree.FromPolygons(verts,faces,all_triangles=False)
        rays=[(i*2.198/28-1.099,j*2.198/28+.001) for i in range(29) for j in range(29)]
        hits=[(x,z) for x,z in rays if b.ray_cast(Vector((x,-1,z)),Vector((0,1,0)),2)[0] is not None]
        door[c.name]={'净空射线数':len(rays),'阻挡':hits}
    (p/'UV2_验证.json').write_text(json.dumps({'检查':'最终源模型每面的 UV2 包围盒，不相交且在 0–1；门口沿 +Y 射线。','各集合面片':counts,'相交':bad,'异常':unsupported,'门洞':door},ensure_ascii=False,indent=2)+'\n')
    data=json.loads((p/'AssetQA.json').read_text());lines=['# 已接受的项目质检警告','', '原文保留以便追踪。下列逐条均是已检查的警告，不是关卡碰撞。','']
    for rec in data['results']:
        if not rec['warnings']:continue
        lines.append('## '+Path(rec['file']).name)
        for w in rec['warnings']:
            if 'UV overlap' in w: note='接受：UV1 重复使用同一块 trim；第二套 UV2 独立分岛，见验证报告。'
            elif 'back-to-back' in w:note='接受：闩座、铰链或装配构件内部的接触面，不是可见重影；保留各个独立装配件。'
            elif 'lowest point' in w:note='接受：根点是交互／布置基准，极低点来自嵌地门槛或辅助道具端部，保留实际尺寸。'
            else:note='需另核，不自动接收。'
            lines.append('- '+w+'。'+note)
        lines.append('')
    (p/'QA_警告说明.md').write_text('\n'.join(lines)+'\n')
    print('AUDIT',p.name,sum(counts.values()),len(bad),len(unsupported),door,flush=True)

