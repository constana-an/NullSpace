"""Area checks on the saved M2 source, including the arch and three rock openings."""
from math import cos,sin
import bpy,sys,math,json
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
d=Path(sys.argv[-1])
bpy.ops.wm.open_mainfile(filepath=str(d/'Garden_V5_M2.blend'))
objects=list(bpy.data.collections['Garden'].objects)
def tree(objs):
    pts=[];fs=[]
    for o in objs:
        offset=len(pts)
        pts.extend([o.matrix_basis@v.co for v in o.data.vertices])
        fs.extend([tuple(offset+i for i in f.vertices) for f in o.data.polygons])
    return BVHTree.FromPolygons(pts,fs)
mesh=tree(objects)
rock=tree([bpy.data.objects['SM_C8_A04_ThreeBores']])
checks={}
for x in [-7.2,-6,-4.8]:
    ceiling=[]
    for i in range(35):
        hit=mesh.ray_cast((x,8.3+.1*i,.22),(0,0,1))[0]
        if hit:ceiling.append(hit.z)
    checks[str(x)]=min(ceiling)
    assert min(ceiling)>2.6
a=math.radians(36)
for i,(x,z) in enumerate([(-.12,.22),(.091,1.02),(-.156,1.747)]):
    origin=Vector((-24.2+cos(a)*x+sin(a),-16.92+sin(a)*x-cos(a),z))
    direction=Vector((-sin(a),cos(a),0))
    assert not rock.ray_cast(origin,direction,2)[0]
    assert rock.ray_cast(origin+direction,(0,0,1),.6)[0]
    checks['through_'+str(i)]=True
for g in ['Garden','Joined','Broken']:
    for o in bpy.data.collections[g].objects:
        assert o.matrix_basis.determinant()>0 and o.data.uv_layers and len(o.data.materials)==1
        for n in o.data.materials[0].node_tree.nodes:
            if n.type=='TEX_IMAGE':assert n.image.packed_file and n.image.size[0]>0
checks['packed']=True
print(checks)
(d/'review/Clearance.json').write_text(json.dumps(checks,indent=2))
