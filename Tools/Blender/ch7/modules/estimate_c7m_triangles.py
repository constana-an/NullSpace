import json
from pathlib import Path
from collections import defaultdict
d=Path("Tools/Blender/ch7/modules")
p=json.loads((d/"placements.json").read_text())
q=json.loads((d/"MeshQA.json").read_text())
out={}
for scope,zones in {"观众厅三集合":{"03","04","05"},"审图全部替换区域":set(f"{i:02}" for i in range(1,14))}.items():
  old=sum(v for k,v in p["源对象与三角面数"].items() if k[3:5] in zones)
  oldfull=sum(v["全部三角面"] for k,v in p["观众厅原场景"].items() if k in zones) if scope=="观众厅三集合" else None
  counts=defaultdict(int)
  rows=[]
  for k,r in p["放置"].items():
    count=sum(x["区域"] in zones and x.get("审图",True) for x in r)
    if not count:continue
    vals=[q[f"SM_C7_{k}_LOD{l}"]["三角面"] for l in range(2)]
    for l,v in enumerate(vals):counts[f"LOD{l}"]+=count*v
    rows.append(dict(模块=k,实例数=count,每例LOD0=vals[0],每例LOD1=vals[1],总LOD0=count*vals[0],总LOD1=count*vals[1]))
  out[scope]={"范围":sorted(zones),"原替换件三角面":old,"新替换件全LOD0三角面":counts["LOD0"],"新替换件全LOD1三角面":counts["LOD1"],"原整体三角面":oldfull,"替换后整体全LOD0三角面":None if oldfull is None else oldfull-old+counts["LOD0"],"替换后整体全LOD1三角面":None if oldfull is None else oldfull-old+counts["LOD1"],"数量明细":rows}
out["口径"]="取 Blender 可见网格三角面；观众厅=池座、包厢、穹顶三集合；不含碰撞、灯体光源与舞台；不代表 Unity 运行开销。全 LOD0 和全 LOD1 是上/下界；按当前实际试摆实例，未应用双连排变体。"
(d/"Auditorium_Triangles.json").write_text(json.dumps(out,ensure_ascii=False,indent=2)+"\n")
