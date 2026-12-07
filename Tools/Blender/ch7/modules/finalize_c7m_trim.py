"""快速重贴单个已导出模块的 trim；完整重建也会生成同样结果。"""
import bpy,sys,json
from pathlib import Path
sys.dont_write_bytecode=True
d=Path(__file__).resolve().parent
sys.path.insert(0,str(d.parent/'OperaPuzzleKit'))
import c7_asset_pipeline as cp
fb=d/'FBX_RoundTrip.json'
qa=d/'MeshQA.json'
f=json.loads(fb.read_text());q=json.loads(qa.read_text())
bpy.context.preferences.filepaths.save_version=0
targets={}; old={}
for lod in (0,1):
    n='SM_C7_Balustrade_Spindle_LOD'+str(lod)
    c=bpy.data.collections[n]
    ob=next(o for o in c.objects if o.type=='MESH')
    roof=next(o for o in c.objects if o.type=='EMPTY' and o.parent is None)
    p=next((i for i,m in enumerate(ob.data.materials) if m.name=='M_C7M_Limestone'),None)
    if p is None:continue
    # 原 Cream trim 在第2行第1列；Oak 在第3行第1列。
    uv=ob.data.uv_layers[0]
    for face in ob.data.polygons:
        if face.material_index==p:
            for i in face.loop_indices:uv.data[i].uv.y+=.25
    ob.data.materials[p]=bpy.data.materials['M_C7M_Oak']
    q[n]['材质']=[m.name for m in ob.data.materials]
    old[n]=(c,c.hide_viewport,c.hide_render)
    c.hide_viewport=c.hide_render=False
    targets[n]=(roof,list(c.objects))
if not targets:print('Oak trim already applied')
else:
    bpy.context.view_layer.update()
    f.update(cp.export_pack(d,targets))
    for c,v,r in old.values():c.hide_viewport=v;c.hide_render=r
    cp.js(fb,f);cp.js(qa,q)
    bpy.data.orphans_purge(do_recursive=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(d/'C7_Modules.blend'))
