"""Trace the areas that read as solid black from the real bridge camera in the candidate."""
import bpy,sys,math
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from pathlib import Path
base=Path(sys.argv[-2]);gen=Path(sys.argv[-1])
bpy.ops.wm.read_factory_settings(use_empty=True)
paths=[base/'Lookdev'/f for f in (
 'ParadoxV103_Lookdev.fbx','WalkDetails.fbx','TowerCrown.fbx','TowerFlight.fbx','TowerSunset.fbx','TowerUndercroft.fbx','TowerInlay.fbx')]
paths+=[gen/'StairFacadeTerrace.fbx']
def point(p):return (-p.x,p.z,-p.y)
alltrees=[]
for p in paths:
 old={o for o in bpy.context.scene.objects}
 bpy.ops.import_scene.fbx(filepath=str(p));bpy.context.view_layer.update()
 for o in [o for o in bpy.context.scene.objects if o not in old]:
    if o.type!='MESH' or not o.data.vertices:continue
    if 'Layered_Canyon' in o.name or 'OldFloor' in o.name:continue
    q=[point(o.matrix_world@v.co) for v in o.data.vertices]
    lo=[min(a[i] for a in q) for i in range(3)];hi=[max(a[i] for a in q) for i in range(3)]
    if lo[0]>22 or hi[0]<-20 or lo[1]>25 or hi[1]<9 or lo[2]>-33 or hi[2]<-53:continue
    alltrees.append((p.stem,o.name,BVHTree.FromPolygons(q,[d.vertices[:] for d in o.data.polygons])))
def fits(q,lo,hi):return all(a-.002<=b<=c+.002 for a,b,c in zip(lo,q,hi))
def skips(path,o,hit,stage):
    boxes=[]
    if 'Tower_Shaft' in o:
      boxes.append(((-13.345,12.91,-46.68),(-11.95,19.749,-36.49)))
      if stage>=2:boxes.append(((-13.351,19.313,-44.759),(-11.43,20.34,-38.812)))
    if 'Tower_Landings' in o and stage>=2:boxes.append(((-13.405,19.375,-44.755),(-7.20,20.30,-38.82)))
    if path=='TowerSunset':boxes.append(((-13.35,16.458,-46.68),(-11.28,19.90,-36.49)))
    if any(fits(hit,a,b) for a,b in boxes):return True
    return False
def trace(P,Q,stage):
 hits=[]
 for path,o,t in alltrees:
    a=Vector(P);span=80
    for i in range(4):
      pt,nn,kk,L=t.ray_cast(a,Q,span)
      if pt is None:break
      if not skips(path,o,pt,stage):
       hits.append(((pt-Vector(P)).length,path,o,tuple(round(x,3) for x in pt)))
       break
      a=pt+Q*.004;span=80-(a-Vector(P)).length
 return [(round(d,2),p,o,pt) for d,p,o,pt in sorted(hits)[:6]]
for u,v in [(510,117),(535,127),(550,138),(579,150),(590,120),(510,205),(515,218),(505,226),(520,189),(550,154),(575,116),(552,108)]:
 a,b=math.radians(90),math.radians(7)
 h=Vector((math.sin(a)*math.cos(b),math.sin(b),math.cos(a)*math.cos(b)))
 up=Vector((-math.sin(a)*math.sin(b),math.cos(b),-math.cos(a)*math.sin(b)))
 right=Vector((math.cos(a),0,-math.sin(a)))
 t=math.tan(math.radians(75/2))
 direction=(h+right*(u-400)/225*t+up*(225-v)/225*t).normalized()
 print('PIXEL',u,v,trace((-27.2,12.17,-34.03),direction,2))
