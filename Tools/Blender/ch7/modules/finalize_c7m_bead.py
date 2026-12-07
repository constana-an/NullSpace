"""对已有模型精确修补 FBX UV2；完整构建同样先固定曲面三角化。"""
import bpy,sys,json
from pathlib import Path
sys.dont_write_bytecode=True
d=Path(__file__).resolve().parent;sys.path.insert(0,str(d));sys.path.insert(0,str(d.parent/'OperaPuzzleKit'))
import c7_asset_pipeline as cp
from c7m_mesh_cleanup import freeze_triangles,nondegenerate_uv,join_straight_bead
fb=d/'FBX_RoundTrip.json'
f=json.loads(fb.read_text())
qa=json.loads((d/'UV2_AO_QA.json').read_text())
targets={};states=[]
bpy.context.preferences.filepaths.save_version=0
for n,checks in qa.items():
    if n!='SM_C7_BoxFascia_Straight_LOD0':continue
    c=bpy.data.collections[n]
    for o in c.objects:
        if o.type!='MESH':continue
        if not join_straight_bead(o.data):raise ValueError('直栏板下缘未找到')
        freeze_triangles(o.data);cp.lightmap(o.data)
    obs=list(c.objects)
    nondegenerate_uv(obs)
    root=next(o for o in obs if o.type=='EMPTY' and not o.parent)
    states.append((c,c.hide_viewport,c.hide_render))
    c.hide_viewport=c.hide_render=False
    targets[n]=(root,obs)
if targets:
    bpy.context.view_layer.update()
    f.update(cp.export_pack(d,targets));cp.js(fb,f)
    for c,v,r in states:c.hide_viewport=v;c.hide_render=r
    bpy.data.orphans_purge(do_recursive=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(d/'C7_Modules.blend'))
else:print('全部 UV2 / AO 已通过')
