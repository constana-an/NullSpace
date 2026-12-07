"""逐件调用项目 QA（独立预算），附 UV2 利用率及纹素密度实测。"""
from pathlib import Path
import runpy,sys,json,math,statistics
import bpy
root=Path.cwd(); rows=json.loads((root/'Tools/Blender/EarlyChapterDetails/r1_placements.json').read_text())
cli=list(sys.argv)
entry=cli[cli.index('--')+1:] if '--' in cli else []
from_exports='--from-exports' in entry
if from_exports: entry.remove('--from-exports')
def uv_overlap(m,u):
 # 裁剪三角形相交面积；边/顶点相接不是叠岛。64格空间索引减少候选对。
 from collections import defaultdict
 cells=defaultdict(list);tri=[];checked=set();count=0;used=0.0
 def cr(u,v):return u[0]*v[1]-u[1]*v[0]
 def sub(u,v):return (u[0]-v[0],u[1]-v[1])
 def area(p):
  return abs(sum(cr(a,b) for a,b in zip(p,p[1:]+p[:1])))*.5
 def clip(poly, a, b):
  if not poly:return []
  e=sub(b,a); result=[]
  p=poly[-1]; pd=cr(e,sub(p,a))
  for q in poly:
   qd=cr(e,sub(q,a))
   if (pd>0)!=(qd>0):
    t=pd/(pd-qd);result.append((p[0]+t*(q[0]-p[0]),p[1]+t*(q[1]-p[1])))
   if qd>0: result.append(q)
   p,pd=q,qd
  return result
 for face in m.polygons:
  p=[tuple(u.data[i].uv) for i in face.loop_indices]
  if cr(sub(p[1],p[0]),sub(p[2],p[0]))<0:p.reverse()
  i=len(tri);tri.append(p)
  box=[(math.floor(min(v[j] for v in p)*64),math.floor(max(v[j] for v in p)*64)) for j in (0,1)]
  near=set()
  for x in range(box[0][0],box[0][1]+1):
   for y in range(box[1][0],box[1][1]+1):
    near.update(cells[x,y]);cells[x,y].append(i)
  for j in near:
   r=tri[j]
   for a,b in zip(p,p[1:]+p[:1]):r=clip(r,a,b)
   ov=area(r)
   if ov>1e-10:count+=1;used+=ov
 return count,round(used,8)

group={}
for asset,*args in rows:
 if entry and asset not in entry: continue
 pre,suffix=asset.split('_',1); base=root/'Tools/Blender'/('EarlyChapterDetails'+pre[5:])
 source=base/(asset+'.blend')
 f=Path('Assets/_Project/Art/Models/Parts/EarlyDetailsR1')/('SM_'+asset+'.fbx')
 if from_exports: f=(base/'export'/f.name).relative_to(root)
 temp=root/'Logs'/('early-r1-'+asset+'.json')
 sys.argv=['nullspace_asset_qa.py','--','--fbx',str(f),'--blend',str(source.relative_to(root)),'--max-tris',str(args[-2]),'--eps','0.0005','--out',str(temp)]
 if suffix.startswith(('C4_','C5_')):sys.argv.append('--expect-lightmap-uv')
 try: runpy.run_path(str(root/'Tools/Blender/qa/nullspace_asset_qa.py'))
 except SystemExit: pass
 result=json.loads(temp.read_text());result['asset']=asset;result['max_tris']=args[-2]
 o=next(o for o in bpy.context.scene.objects if o.type=='MESH');m=o.data
 if len(m.uv_layers)>1:
  u=m.uv_layers[1];area=0;ds=[]
  for p in m.polygons:
   a,b,c=[u.data[i].uv.copy() for i in p.loop_indices]; s=abs((b-a).cross(c-a))*.5
   area+=s
   if p.area>1e-10: ds.append((math.sqrt(s/p.area),p.area))
  ds.sort();total=sum(w for _,w in ds)
  def quant(t):
   c=0
   for x,w in ds:
    c+=w
    if c>=total*t:return x
  result['uv2']={'area':round(area,4),'density_area_weighted_p95_p5':round(quant(.95)/max(1e-9,quant(.05)),3),'pack_margin_px_at_1024':5}
  count,ov=uv_overlap(m,u)
  result['uv2'].update(overlapping_triangle_pairs=count,overlap_area=ov)
  if count or result['uv2']['density_area_weighted_p95_p5']>3:
   result['pass']=False
   result['results'][-1]['errors'].append('UV2 overlap or density ratio > 3')
 bpy.ops.wm.open_mainfile(filepath=str(source))
 ext=[im for im in bpy.data.images if im.source=='FILE' and im.name!='Render Result']
 result['external_maps']=[{'file':Path(im.filepath).name,'size':list(im.size),'color_space':im.colorspace_settings.name} for im in ext]
 if suffix.startswith(('C4_','C5_')) and (not ext or any(not Path(bpy.path.abspath(im.filepath)).is_file() or any(n<=0 or n&(n-1) for n in im.size) for im in ext)):
  result['pass']=False
  result['results'][0]['errors'].append('Missing or non-POT authored external maps')
 group.setdefault(base,[]).append(result)
for base,rs in group.items():
 (base/'AssetQA.json').write_text(json.dumps({'pass':all(r['pass'] for r in rs),'assets':rs},ensure_ascii=False,indent=2)+'\n')

sys.exit(0 if group and all(r["pass"] for rs in group.values() for r in rs) else 1)
