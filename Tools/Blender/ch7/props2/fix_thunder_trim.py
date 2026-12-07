"""材质审图发现雷板引用到木纹 tile；校正 UV1，UV2 和形体保持不变。"""
import sys,json,bpy
from pathlib import Path
p=Path(__file__).resolve().parent
sys.path.insert(0,str(p.parent/'OperaPuzzleKit'))
import c7_asset_pipeline as cp
o=next(x for x in bpy.data.collections['ThunderSheet_VIS'].objects if x.name.startswith('OilCannedIron'))
uv=o.data.uv_layers[0]
if max(x.uv.x for x in uv.data)<.29:
    for x in uv.data: x.uv.x+=.505; x.uv.y-=.495
s=bpy.context.scene; s.frame_set(1)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=bpy.data.filepath,compress=True)
f=p/'FBX_RoundTrip.json'
all_records=json.loads(f.read_text())
r=next(x for x in bpy.data.collections['ThunderSheet'].objects if x.type=='EMPTY' and x.parent is None)
all_records.update(cp.export_pack(p,{'SM_C7_ThunderSheet':(r,list(bpy.data.collections['ThunderSheet_VIS'].objects))}))
cp.js(f,all_records)
assert all(r['通过'] for r in all_records.values()), 'FBX 回读异常'
