import bpy
from collections import defaultdict,Counter
from mathutils import Vector
for k in ('StallSeat','StallSeat_Double'):
 for lod in (0,1):
  me=next(o.data for o in bpy.data.collections[f'SM_C7_{k}_LOD{lod}'].objects if o.type=='MESH')
  ee=defaultdict(list);todo=set(range(len(me.vertices)))
  for a,b in (e.vertices for e in me.edges):ee[a].append(b);ee[b].append(a)
  print(k,lod)
  while todo:
   queue=[todo.pop()];ids=set(queue)
   for i in queue:
    for j in ee[i]:
     if j in todo:todo.remove(j);queue.append(j);ids.add(j)
   polys=[p for p in me.polygons if p.vertices[0] in ids]
   xyz=[me.vertices[i].co for i in ids]
   box=[tuple(round(fn(v[j] for v in xyz),3) for j in range(3)) for fn in (min,max)]
   if max(v.z for v in xyz)>.72:print(len(ids),len(polys),box,Counter(p.material_index for p in polys),[(p.index,tuple(p.vertices)) for p in polys if p.normal.y>.8 and p.material_index==2][:30])
