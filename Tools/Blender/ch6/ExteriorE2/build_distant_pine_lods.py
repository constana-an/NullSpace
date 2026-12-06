"""仅为第 6 章既有远松实例生成轻量副本；不改变原 FBX、材质名或摆位。"""
from pathlib import Path
import json,math
import bpy
from mathutils.bvhtree import BVHTree
P=Path(__file__).resolve().parent
source=P.parents[3]/'Assets/_Project/Art/Models/Parts/SnowInnNatureProduction'
out=P/'FBX';report={}
def ntri(obs):
 return sum(len(o.data.loop_triangles) for o in obs if not o.data.calc_loop_triangles())
def bounds(obs):
 coords=[o.matrix_world@v.co for o in obs for v in o.data.vertices]
 return [round(fn(v[i] for v in coords),5) for i in range(3) for fn in (min,max)]
def separate_snow_overlap(o):
 # 在远松下层枝片上消除简化后叠合的同向面，位移仅 3 毫米。
 m=o.data
 normal_transform=o.matrix_world.inverted().to_3x3()
 for pass_no in range(4):
  m.calc_loop_triangles()
  v=[o.matrix_world@x.co for x in m.vertices]
  ts=[tuple(x.vertices) for x in m.loop_triangles]; sets=list(map(set,ts))
  ns=[(v[b]-v[a]).cross(v[c]-v[a]).normalized() for a,b,c in ts]
  tree=BVHTree.FromPolygons(v,ts,all_triangles=True)
  found=set()
  for i,(ia,ib,ic) in enumerate(ts):
   a,b,c=v[ia],v[ib],v[ic]; n=ns[i]; cen=(a+b+c)/3
   if n.length<.5:continue
   for p in (cen,cen.lerp(a,.6),cen.lerp(b,.6),cen.lerp(c,.6)):
    for _,_,j,_ in tree.find_nearest_range(p,.0011):
     if j is None or j==i or sets[i]&sets[j] or n.dot(ns[j])<.999:continue
     x,y,z=(v[k] for k in ts[j]); nn=ns[j]; q=p-nn*nn.dot(p-x)
     if min((y-x).cross(q-x).dot(nn),(z-y).cross(q-y).dot(nn),(x-z).cross(q-z).dot(nn))>=-1e-9:
      found.add(tuple(sorted((i,j))))
  if not found:return
  for i,j in sorted(found):
   for k in ts[j]:m.vertices[k].co+=normal_transform@(ns[j]*.003)
  m.update()
for variant in ('Windward','Courtyard'):
 bpy.ops.wm.read_factory_settings(use_empty=True)
 bpy.context.scene.unit_settings.system='METRIC'
 bpy.ops.import_scene.fbx(filepath=str(source/('SM_SIN_Dense_Pine_'+variant+'.fbx')))
 objects=[o for o in bpy.context.scene.objects if o.type=='MESH'];assert objects
 n0=ntri(objects);b0=bounds(objects)
 materials={m.name for o in objects for m in o.data.materials}
 for o in objects:
  bpy.context.view_layer.objects.active=o
  mod=o.modifiers.new('E2_Distant_Optimize','DECIMATE')
  mod.decimate_type='COLLAPSE'; mod.ratio=.41; mod.use_collapse_triangulate=True
  bpy.ops.object.modifier_apply(modifier=mod.name)
  separate_snow_overlap(o)
 n1=ntri(objects);b1=bounds(objects)
 assert 1000<n1<=2300 and max(abs(a-b) for a,b in zip(b0,b1))<.14,(variant,n0,n1,b0,b1)
 assert materials=={m.name for o in objects for m in o.data.materials}
 name='SM_E2_DistantPine_'+variant
 bpy.ops.object.select_all(action='DESELECT')
 for o in bpy.context.scene.objects:o.select_set(True)
 bpy.context.view_layer.objects.active=objects[0]
 bpy.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')),use_selection=True,object_types={'MESH','EMPTY'},use_triangles=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',mesh_smooth_type='FACE',bake_anim=False,add_leaf_bones=False,path_mode='STRIP')
 report[name]=dict(before=n0,after=n1,bounds_before=b0,bounds_after=b1,materials=sorted(materials))
(P/'PineLodReport.json').write_text(json.dumps(report,indent=2)+'\n')
