"""Survey actual collision FBX before any preview is considered along the walk."""
import bpy,sys
from mathutils import Vector
from mathutils.bvhtree import BVHTree
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=sys.argv[-1])
trees=[]
for ob in bpy.context.scene.objects:
 if ob.type!='MESH':continue
 q=[ob.matrix_world@v.co for v in ob.data.vertices]
 p=[Vector((-x.x,x.z,-x.y)) for x in q]
 if not p or max(x.x for x in p)<-82 or min(x.x for x in p)>-72 or min(x.z for x in p)>-14 or max(x.z for x in p)<-20:continue
 trees.append((ob.name,BVHTree.FromPolygons(p,[p.vertices[:] for p in ob.data.polygons])))
def hit(p,v,span):
 a=[]
 for n,t in trees:
    pt,nrm,k,d=t.ray_cast(Vector(p),Vector(v),span)
    if pt is not None:a.append((float(d),tuple(round(float(r),3) for r in pt),n))
 return sorted(a)
for z in (-15,-15.7,-16.6,-17.4,-18.25,-18.95,-19.50):
 first=hit((-75.75,8.25,z),(-1,0,0),5)
 xs={}
 for x in [-76,-77,-77.49,-77.75,-78,-78.3,-78.7,-79,-79.5]:
    ascan=hit((x,8.02,z),(0,-1,0),.8)
    if ascan:xs[x]=ascan[0][1][1]
 print(z,'first wall/rail',first[:2],'top walk plane',xs)
