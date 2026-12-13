import bpy
from mathutils.bvhtree import BVHTree
from pathlib import Path
bpy.ops.import_scene.fbx(filepath=str(Path('.03c/export/SM_C7_HangingCoat_Overcoat_A_LOD1.fbx').resolve()))
me=next(o.data for o in bpy.context.selected_objects if o.type=='MESH')
v=[x.co.copy() for x in me.vertices];t=[tuple(p.vertices) for p in me.polygons]
n=[p.normal.copy() for p in me.polygons];tree=BVHTree.FromPolygons(v,t,all_triangles=True)
done=set()
for i,tri in enumerate(t):
 a,b,c=[v[j] for j in tri]; cen=(a+b+c)/3
 for p in (cen,cen.lerp(a,.6),cen.lerp(b,.6),cen.lerp(c,.6)):
  for q,_,j,_ in tree.find_nearest_range(p,.001):
   if not set(tri).intersection(t[j]) and n[i].dot(n[j])>=.999 and (q-p).cross(n[j]).length<.0000002:
    key=tuple(sorted((i,j)))
    if key not in done:
     done.add(key)
     print(key,[(me.polygons[k].material_index,[tuple(round(f,4) for f in v[w]) for w in t[k]]) for k in key])
