"""Audit the C4 FBX lightmap chart gutters, UV overlap, and metric density."""
import bpy,sys,math,json
from pathlib import Path
from mathutils import Vector
out=Path(__file__).resolve().parent
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(out/'Production'/'SM_EarlyR4_C4_MeasuringSet.fbx'))
o=next(o for o in bpy.context.scene.objects if o.type=='MESH')
m=o.data
assert len(m.uv_layers)==2
uv=m.uv_layers[1].data
m.calc_loop_triangles()
def cross(a,b):return a[0]*b[1]-a[1]*b[0]
def sub(a,b):return (a[0]-b[0],a[1]-b[1])
def area(p):
 return .5*sum(cross(a,b) for a,b in zip(p,p[1:]+p[:1]))
polys=[]
for t in m.loop_triangles:
 p=[tuple(uv[i].uv) for i in t.loops]
 if area(p)<0:p.reverse()
 assert min(min(q) for q in p)>0 and max(max(q) for q in p)<1 and area(p)>1e-10
 polys.append((p,t.area))
def clip(p,q):
 for a,b in zip(q,q[1:]+q[:1]):
  xy=[]
  if not p:break
  for c,d in zip(p,p[1:]+p[:1]):
   sc=cross(sub(b,a),sub(c,a)); sd=cross(sub(b,a),sub(d,a))
   if sc>=0:xy.append(c)
   if (sc<0)!=(sd<0):
    r=sc/(sc-sd);xy.append(tuple(c[i]+(d[i]-c[i])*r for i in range(2)))
  p=xy
 return abs(area(p))
overlap=0.
for i,(p,_) in enumerate(polys):
 for q,_ in polys[i+1:]: overlap+=clip(p,q)
weights=sorted((math.sqrt(area(p)/a),a) for p,a in polys)
def percentile(p):
 target=sum(a for _,a in weights)*p
 accum=0.
 for d,a in weights:
  accum+=a
  if accum>=target:return d
rat=percentile(.95)/percentile(.05)
# All seven deliberately separate strips and planar islands are separable in V.
bands=[(.042,.265),(.303,.525),(.553,.565),(.594,.606),(.645,.701),(.728,.784),(.815,.828)]
ext=[]
for a,b in bands:
 q=[y for p,_ in polys if all(a-.00001<=y<=b+.00001 for _,y in p) for _,y in p]
 assert q
 ext.append((min(q),max(q)))
assert all(any(all(a-.00001<=y<=b+.00001 for _,y in p) for a,b in bands) for p,_ in polys)
gutter=min(ext[i+1][0]-ext[i][1] for i in range(len(ext)-1))*512
assert overlap<1e-8 and rat<3 and gutter>=4, (overlap,rat,gutter)
report=dict(charts=len(bands),atlas_px=512,minimum_gutter_px=round(gutter,4),p95_over_p05=round(rat,4),overlap_uv_area=round(overlap,10))
(out/'LightmapQA.json').write_text(json.dumps(report,indent=2)+'\n')
print(report)
