"""Inspect the actual FBX reimport including the data driving the paint shader."""
import bpy,sys,json
from pathlib import Path
root,d=map(Path,sys.argv[-2:])
art=d/'art'
if not art.exists():art=root/'Assets/_Project/Art/GardenM7'
meshes=json.loads((d/'Inventory.json').read_text())['meshes']
results=[]
for g in sorted(set(e['group'] for e in meshes)):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(art/(g+'.fbx')))
    for row in [e for e in meshes if e['group']==g]:
        o=bpy.data.objects[row['name']];m=o.data
        assert len(m.loop_triangles)==row['triangles'] and min(o.scale)>0
        assert len(m.color_attributes) and len(m.uv_layers)==1 and len(m.materials)==1
        colors=m.color_attributes[0].data
        distinct=len({tuple(round(k,2) for k in v.color) for v in colors})
        assert distinct>2
        results.append(dict(name=o.name,triangles=len(m.loop_triangles),distinctColors=distinct,attribute=m.color_attributes[0].name))
(d/'review/colors.json').write_text(json.dumps(results,indent=2))
