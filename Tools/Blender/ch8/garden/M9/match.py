"""Validate the actual shared silhouettes, ray paths through the study and tower budgets."""
import bpy,sys,math,json
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from pathlib import Path
d=Path(sys.argv[-1])
bpy.ops.wm.open_mainfile(filepath=str(d/'Garden_V5_M9.blend'))
def mesh(g):
    vertices=[];faces=[]
    for obj in bpy.data.collections[g].objects:
        if obj.type!='MESH':continue
        j=len(vertices)
        vertices.extend(obj.matrix_world@v.co for v in obj.data.vertices)
        faces.extend(tuple(j+k for k in p.vertices) for p in obj.data.polygons)
    return vertices,faces
near,nf=mesh('Peak');far,ff=mesh('Far')
eye=Vector((23.4,20.85,9.65))
tip=max(near,key=lambda p:p.z)
tipF=max(far,key=lambda p:p.z)
trees={}
for g in ['Garden','Window','Study','Eaves','Fronds','Kiln','Carved','Rain','Blossom','Brook','Mist']:
    vs,fs=mesh(g);trees[g]=BVHTree.FromPolygons(vs,fs)
records=[]
for depth in [19.6,20.85,21.5]:
    for lateral in [-.62,0,.62]:
        camera=Vector((23.4+lateral,depth,9.65))
        ray=tip-camera
        hit=[name for name,tree in trees.items() if tree.ray_cast(camera,ray.normalized(),ray.length-.03)[0] is not None]
        fp=(tipF-eye)/2.65+eye
        def uv(p):
            v=p-camera
            return Vector((800,450))+Vector((v.x,v.z))*450/(math.tan(math.radians(37.5))*v.y)
        error=(uv(tip)-uv(fp)).length
        records.append(dict(lateral=lateral,north=depth,blockers=hit,offset_px=round(error,5)))
# Compare all seven eave tips by normalized positions, independent of polygon ordering.
eaves=[]
for h in [0,3.89,7.01,9.92,12.63,15.16,17.51]:
    i=len(eaves)
    radius=3.412-.271*i+1.215-.052*i
    step=[3.89,7.01,9.92,12.63,15.16,17.51,19.74][i]-h
    corner=Vector((23.4+radius*math.sin(math.pi/8),69.5-radius*math.cos(math.pi/8),8+h+step*.756+.318))
    diff=min((v-corner).length for v in near)
    distant=min((v-(eye+(corner-eye)*2.65)).length for v in far)
    eaves.append(dict(level=i+1,near_mm=round(diff*1000,4),far_mm=round(distant*1000,4)))
report=dict(views=records,eaves=eaves,near_triangles=len(nf),far_triangles=len(ff),height_m=round(tip.z-8,4))
(d/'review/match.json').write_text(json.dumps(report,indent=2))
print('match',report,flush=True)
assert abs(report['height_m']-24)<.001
assert not any(r['blockers'] for r in records)
assert max(r['offset_px'] for r in records)<.01 and max(max(r['near_mm'],r['far_mm']) for r in eaves)<.1
assert len(ff)<=8000 and len(nf)<=150000
