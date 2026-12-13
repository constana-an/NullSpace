"""Verify UV1 chart boundaries on the FBX readback, not on a packing estimate."""
import bpy,json,sys,numpy as np
from pathlib import Path
root,d=map(Path,sys.argv[-2:])
src=json.loads((d/'Inventory.json').read_text())
art=d/'art'
if not art.exists():art=root/'Assets/_Project/Art/GardenM6'
plots={key:np.zeros((2048,2048),np.uint8) for key in src['atlas']}
rows=[]
for key in sorted(set(e['group'] for e in src['meshes'])):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(art/(key+'.fbx')))
    for e in (e for e in src['meshes'] if e['group']==key):
        o=bpy.data.objects[e['name']];m=o.data
        assert len(m.uv_layers)==2 and len(m.loop_triangles)==e['triangles'] and len(m.materials)==1
        assert min(o.scale)>0
        a=e['atlas']
        uv=m.uv_layers[1].data
        if not a:continue
        page=plots[a]
        for f in m.polygons:
            pts=[uv[i].uv*2048 for i in f.loop_indices]
            xs,ys=zip(*pts)
            x,y=round(min(xs)),round(min(ys));u,v=round(max(xs)),round(max(ys))
            assert 2<=x<u<=2046 and 2<=y<v<=2046 and f.area>0
            assert abs(sum(p.x*pts[k-1].y-p.y*pts[k-1].x for k,p in enumerate(pts)))>1e-7
            region=page[y-2:v+2,x-2:u+2]
            assert not region.any(),(o.name,f.index)
            region[:]=1
        rows.append(dict(name=e['name'],page=a,faces=len(m.polygons)))
print(len(rows),sum(e['faces'] for e in rows))
(d/'review/UV1.json').write_text(json.dumps(dict(paddedOverlap=0,margin=4,checked=rows),indent=2))
