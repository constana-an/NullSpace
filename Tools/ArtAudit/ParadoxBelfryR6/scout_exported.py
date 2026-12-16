import bpy,bmesh,sys,json
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from pathlib import Path
path=Path(sys.argv[sys.argv.index('--')+1])
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(path))
bpy.context.view_layer.update()
objects=[o for o in bpy.context.scene.objects if "Tower" in o.name or "North_High_Arcade" in o.name]
trees=[]
for ob in objects:
    if ob.type!='MESH' or not ob.data.vertices:continue
    v=[ob.matrix_world@q.co for q in ob.data.vertices]
    v=[Vector((-q.x,q.z,-q.y)) for q in v]
    ps=[p.vertices[:] for p in ob.data.polygons]
    tr=BVHTree.FromPolygons(v,ps)
    trees.append((ob.name,tr))
    print('SRC',ob.name,len(v),len(ps),[(round(min(q[i] for q in v),3),round(max(q[i] for q in v),3)) for i in range(3)], [m.name if m else '' for m in ob.data.materials])
    if 'Belfry' in ob.name:
        bm=bmesh.new();bm.from_mesh(ob.data);bm.verts.ensure_lookup_table();left=set(bm.verts);parts=[]
        while left:
            seed=left.pop();part=[seed]
            for q in part:
                for e in q.link_edges:
                    u=e.other_vert(q)
                    if u in left:left.remove(u);part.append(u)
            coords=[v[q.index] for q in part];parts.append((len(coords),[(round(min(q[i] for q in coords),3),round(max(q[i] for q in coords),3)) for i in range(3)]))
        for line in sorted(parts,reverse=True)[:70]:print('BELFRY_PART',line)
        bm.free()
def first(a,b):
    a,b=map(Vector,(a,b));d=b-a;span=d.length;d.normalize()
    result=[]
    for label,t in trees:
        q,n,i,l=t.ray_cast(a,d,span)
        if q:result.append((round(l,4),label,[round(c,2) for c in q]))
    return sorted(result)[:4]
for x,y,z in [(-69,12.15,-34.03),(-39,12.15,-34.03),(-26,12.15,-34.03),(-15,12.15,-34.03),(-9.6,15.15,-42),(2.32,17.9,-36.4),(2.32,18.15,-32.15),(-9.6,18.15,-32.15)]:
    a=(x,y,z)
    for b in [(-1.04,22.25,-29.73),(-1.04,24.75,-29.73),(-1.04,27.75,-29.73),(-4.62,22.25,-29.73)]:
       print('RAY',a,b,first(a,b))
