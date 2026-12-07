"""出库前整理重叠饰条端面、脱落简模细节和折叠的 UV1 小面。"""
import bpy,bmesh,itertools,math
from collections import defaultdict
from mathutils import Vector
from mathutils.bvhtree import BVHTree

def buried_caps(ob, rounds=5):
    """将隐藏在装配饰条接缝中的近共面端面收进零件，保留可见轮廓和真实缝隙。"""
    me=ob.data
    moves=0
    for iteration in range(rounds):
        me.update();me.calc_loop_triangles()
        vs=[p.co.copy() for p in me.vertices]
        ts=[tuple(t.vertices) for t in me.loop_triangles]
        which=[t.polygon_index for t in me.loop_triangles]
        nu=[(vs[b]-vs[a]).cross(vs[c]-vs[a]).normalized() for a,b,c in ts]
        tree=BVHTree.FromPolygons(vs,ts,all_triangles=True)
        hits=set()
        vertsets=[set(t) for t in ts]
        for i,(a,b,c) in enumerate(ts):
            n=nu[i]
            if n.length<.5:continue
            center=(vs[a]+vs[b]+vs[c])/3
            for q in (center,center.lerp(vs[a],.6),center.lerp(vs[b],.6),center.lerp(vs[c],.6)):
                for _,_,j,dist in tree.find_nearest_range(q,.001018):
                    if j is None or i==j or which[i]==which[j] or vu(vertsets,i,j) or n.dot(nu[j])<.999:continue
                    a1,b1,c1=ts[j]; p=q-nu[j]*nu[j].dot(q-vs[a1])
                    s=(vs[b1]-vs[a1]).cross(p-vs[a1]).dot(nu[j])
                    t=(vs[c1]-vs[b1]).cross(p-vs[b1]).dot(nu[j])
                    u=(vs[a1]-vs[c1]).cross(p-vs[c1]).dot(nu[j])
                    if min(s,t,u)>-1.e-9:hits.add(max(which[i],which[j]))
        if not hits:break
        dirs=defaultdict(list)
        for j in hits:
            f=me.polygons[j]
            for v in f.vertices:
                if not any(f.normal.dot(n)>.97 for n in dirs[v]):dirs[v].append(f.normal.copy())
        for i,nd in dirs.items():
            vec=sum(nd,Vector((0,0,0)))
            if vec.length>=.5:me.vertices[i].co-=vec.normalized()*.00175
        moves+=len(hits)
    return moves
def vu(sets,i,j):return bool(sets[i]&sets[j])

def attached_details(meshes,lod):
    """维持装配后的小五金接触；L1 移除已离开主体的微型装饰碎片。"""
    allv=[];alltris=[];owner=[];groups={}
    for ob in meshes:
        me=ob.data;me.update();me.calc_loop_triangles()
        offs=len(allv)
        allv.extend([ob.matrix_world@v.co for v in me.vertices])
        adj=defaultdict(list)
        for edge in me.edges:
            a,b=edge.vertices;adj[a].append(b);adj[b].append(a)
        visited=set();belongs={}
        for v in me.vertices:
            i=v.index
            if i in visited:continue
            hit={i};todo=[i];visited.add(i)
            while todo:
                j=todo.pop()
                for k in adj[j]:
                    if k not in visited:hit.add(k);todo.append(k);visited.add(k)
            key=len(groups);ii=sorted(hit);groups[key]=(ob,ii,offs)
            for j in ii:belongs[j]=key
        for t in me.loop_triangles:
            alltris.append(tuple(offs+j for j in t.vertices));owner.append(belongs[t.vertices[0]])
    if not alltris or len(groups)<2:return (0,0)
    master=BVHTree.FromPolygons(allv,alltris,all_triangles=True)
    by_group=defaultdict(list)
    for i,t in enumerate(alltris):by_group[owner[i]].append(t)
    biggest=max(groups,key=lambda q:len(groups[q][1]))
    shifts=0;drop=defaultdict(set)
    for g,(ob,ii,off) in groups.items():
        if g==biggest or g not in by_group:continue
        if len(ii)> (30 if lod else 28):continue
        pts=[allv[off+i] for i in ii]
        diag=Vector([max(v[j] for v in pts)-min(v[j] for v in pts) for j in range(3)]).length
        if diag>(.27 if lod else .20):continue
        connected=any(owner[k]!=g for pt in pts for _,_,k,_ in master.find_nearest_range(pt,.00185) if k is not None)
        if connected:continue
        small=BVHTree.FromPolygons(allv,by_group[g],all_triangles=True)
        if any(owner[k]!=g for _,k in small.overlap(master)):continue
        best=None
        for pt in pts:
            for near,n,k,dist in master.find_nearest_range(pt,.038 if lod else .028):
                if k is None or owner[k]==g:continue
                # Attach only to genuine structure, not another tiny ornament fragment.
                if len(groups[owner[k]][1])<len(ii)*.75:continue
                if best is None or dist<best[0]:best=(dist,near-pt)
        if best:
            dist,off_world=best
            if dist<=.0019:continue
            step=ob.matrix_world.to_3x3().inverted()@(off_world*max(0,(dist-.00115)/dist))
            for idx in ii:ob.data.vertices[idx].co+=step
            shifts+=1
        elif lod and len(ii)<=20 and len(ii)<len(ob.data.vertices):
            drop[ob].update(ii)
    for ob,ii in drop.items():
        bm=bmesh.new();bm.from_mesh(ob.data);bm.verts.ensure_lookup_table()
        bmesh.ops.delete(bm,geom=[bm.verts[i] for i in sorted(ii)],context='VERTS')
        bm.to_mesh(ob.data);bm.free()
    return shifts,sum(len(x) for x in drop.values())

def nondegenerate_uv(obs):
    """在同一 atlas 材质格内修正微面 UV1；不影响 UV2 的独立光照岛。"""
    for o in obs:
        if o.type!='MESH':continue
        me=o.data; uv=me.uv_layers[0]
        for f in me.polygons:
            a=[uv.data[i].uv.copy() for i in f.loop_indices]
            area=abs(sum(x.x*y.y-y.x*x.y for x,y in zip(a,a[1:]+a[:1])))*.5
            if area>3.e-10:continue
            mid=sum(a,Vector((0,0)))/len(a)
            points=[me.vertices[i].co for i in f.vertices]
            side=max((q-p for p,q in zip(points,points[1:]+points[:1])),key=lambda a:a.length)
            if side.length<1.e-7:continue
            side.normalize();up=f.normal.cross(side).normalized()
            if up.length<.5:continue
            proj=[Vector((v.dot(side),v.dot(up))) for v in points]; center=sum(proj,Vector((0,0)))/len(proj)
            extent=max((v-center).length for v in proj)
            if extent<1.e-7:continue
            for li,v in zip(f.loop_indices,proj):uv.data[li].uv=mid+(v-center)*(.007/extent)

def prepare_geometry(obs,lod):
    meshes=[o for o in obs if o.type=='MESH']
    if not meshes:return
    for i in range(2):
        for o in meshes:buried_caps(o,rounds=3)
        attached_details(meshes,lod)

def freeze_triangles(me):
    """使用 FBX 导出器相同的三角剖分，在光照展开前固定非平面设备表面。"""
    if all(len(p.vertices)==3 for p in me.polygons):return
    bm=bmesh.new();bm.from_mesh(me);bmesh.ops.triangulate(bm,faces=bm.faces[:]);bm.to_mesh(me);bm.free()
    me.update()

def edit_component(me,center,expected,fn=None,drop=False):
    """按已识别的零件中心与拓扑大小修饰一处结构，不改其他零件。"""
    bm=bmesh.new();bm.from_mesh(me)
    seen=set();choice=None
    for v in bm.verts:
        if v in seen:continue
        seen.add(v);group=[v];todo=[v]
        while todo:
            for e in todo.pop().link_edges:
                for u in e.verts:
                    if u not in seen:seen.add(u);todo.append(u);group.append(u)
        if abs(len(group)-expected)>2:continue
        mid=Vector([(min(u.co[i] for u in group)+max(u.co[i] for u in group))/2 for i in range(3)])
        score=(mid-Vector(center)).length
        if score<=.023 and (choice is None or score<choice[0]):choice=(score,group,mid)
    if choice:
        _,g,mid=choice
        if drop:bmesh.ops.delete(bm,geom=g,context='VERTS')
        else:
            for v in g:v.co=fn(v.co,mid)
        bm.to_mesh(me);me.update()
    bm.free()
    return bool(choice)

GATE_REPAIR={
    'SM_C7_Balustrade_Newel_LOD1',
    'SM_C7_BoxFascia_Straight_LOD0','SM_C7_BoxFascia_Straight_LOD1',
    'SM_C7_BoxFascia_Tight_LOD0','SM_C7_BoxFascia_Tight_LOD1',
    'SM_C7_HangingCoat_Overcoat_LOD1','SM_C7_MusicStandLamp_LOD0',
    'SM_C7_SalonSofa_LOD1','SM_C7_Sconce_Single_LOD0','SM_C7_Sconce_Triple_LOD0',
}
def targeted_details(name,obs):
    if name not in GATE_REPAIR:return
    st=next((o.data for o in obs if o.type=='MESH' and 'Structure' in o.name),None)
    if not st:return
    if name.startswith('SM_C7_Balustrade_Newel'):
        for z,n,mul in ((.042,15,1.38),(.112,8,1.55),(.863,8,1.80)):
            edit_component(st,(0,0,z),n,lambda v,m,k=mul:Vector((v.x,v.y,m.z+(v.z-m.z)*k)))
    elif name.startswith('SM_C7_BoxFascia_'):
        tight='_Tight' in name
        low=name.endswith('LOD0')
        edit_component(st,(0,-.346 if tight else -.242,.054),102 if low else (26 if tight else 23),lambda v,m:v+Vector((0,.015,0)))
        if name=='SM_C7_BoxFascia_Straight_LOD0':
            join_straight_bead(st)
            buried_caps(next(o for o in obs if o.type=='MESH' and o.data==st),rounds=9)
    elif 'Overcoat' in name:
        for x in (-.068,.068):edit_component(st,(x,-.072,-.257),6,drop=True)
    elif 'MusicStandLamp' in name:
        edit_component(st,(0,0,-.020),32,lambda v,m:v+Vector((0,0,.006)))
        emitted=next((o for o in obs if o.type=='MESH' and '_Bulb_' in o.name),None)
        if emitted:emitted.location.z-=.006
    elif 'SalonSofa' in name:
        ob=next(o for o in obs if o.type=='MESH' and o.data==st)
        buried_caps(ob,rounds=12)
    elif 'Sconce_' in name:
        freeze_triangles(st)


def join_straight_bead(me):
    return edit_component(me,(0,-.227,.055),102,lambda v,m:v+Vector((0,0,-.009)))
