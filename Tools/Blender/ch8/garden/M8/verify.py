"""Inspect the actual FBX reimport including the data driving the paint shader."""
import bpy,sys,json
from pathlib import Path
root,d=map(Path,sys.argv[-2:])
art=d/'art'
if not art.exists():art=root/'Assets/_Project/Art/GardenM8'
meshes=json.loads((d/'Inventory.json').read_text())['meshes']
results=[]
for g in sorted(set(e['group'] for e in meshes)):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(art/(g+'.fbx')))
    for row in [e for e in meshes if e['group']==g]:
        o=bpy.data.objects[row['name']];m=o.data
        assert len(m.loop_triangles)==row['triangles'] and min(o.scale)>0
        assert len(m.uv_layers)>=(1 if row['tone']=='paint' else 2) and len(m.materials)==1
        result=dict(name=o.name,triangles=len(m.loop_triangles),uvs=len(m.uv_layers))
        if row['tone']=='paint':
            colors=m.color_attributes[0].data
            distinct=len({tuple(round(k,2) for k in v.color) for v in colors})
            assert distinct>2
            result.update(distinctColors=distinct,attribute=m.color_attributes[0].name)
        results.append(result)
(d/'review/colors.json').write_text(json.dumps(results,indent=2))
# Inherited lightmaps are safe only while topology, positions, and UV1 remain unchanged.
import hashlib,array
def baked(path):
    bpy.ops.wm.open_mainfile(filepath=str(path))
    hashes={}
    for e in json.loads((art/'GardenM8.json').read_text())['geometry']:
        if not e['atlas']:continue
        obj=bpy.data.objects[e['name']]
        m=obj.data
        sig=hashlib.sha256(str(obj.matrix_world).encode())
        for collection,key,width,kind in [(m.vertices,'co',3,'f'),(m.loops,'vertex_index',1,'i'),(m.uv_layers[1].data,'uv',2,'f')]:
            values=array.array(kind,[0])*(len(collection)*width)
            collection.foreach_get(key,values)
            sig.update(values.tobytes())
        hashes[obj.name]=sig.hexdigest()
    return hashes
baseline=baked(root/'Tools/Blender/ch8/garden/M7/Garden_V5_M7.blend')
assert len(baseline)==153 and baseline==baked(d/'Garden_V5_M8.blend')
(d/'review/bakedMatch.json').write_text(json.dumps(baseline,indent=2))
