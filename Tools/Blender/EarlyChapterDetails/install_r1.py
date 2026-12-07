"""将 Early-R1 构建结果同步到 Unity 美术包。只在本任务 worktree 运行。"""
from pathlib import Path
import json, re, shutil, uuid, sys, math
D=Path('Tools/Blender')
MROOT=Path('Assets/_Project/Art/Models/Parts')
OUT=MROOT/'EarlyDetailsR1'; TX=OUT/'Textures'
PARTS=Path('Assets/_Project/Data/Styles/ArtParts.json')
TEMPLATE=MROOT/'C1_F1_NewBeats'
P=json.loads(Path('Tools/Blender/EarlyChapterDetails/r1_placements.json').read_text())
def save(p,data): p.write_text(json.dumps(data,ensure_ascii=False,indent=2)+'\n')
def vec(x): return dict(zip(('x','y','z'),x))
def meta(dest,tmpl,srgb=True):
 f=Path(str(dest)+'.meta')
 if f.exists(): return
 t=tmpl.read_text()
 guid=uuid.uuid5(uuid.NAMESPACE_URL,'NULLSPACE early-r1 '+dest.as_posix()).hex
 t=re.sub(r'(?m)^guid: .*','guid: '+guid,t)
 if not srgb: t=t.replace('sRGBTexture: 1','sRGBTexture: 0')
 f.write_text(t)
def folder_meta(dest):
 f=Path(str(dest)+'.meta')
 if not f.exists(): f.write_text('fileFormatVersion: 2\nguid: '+uuid.uuid5(uuid.NAMESPACE_URL,dest.as_posix()).hex+'\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n')
def main():
 TX.mkdir(parents=True,exist_ok=True)
 for f in (OUT,TX): folder_meta(f)
 recipes={}; stats={}; entries=[]
 for suffix in ('','2','3'):
  base=D/('EarlyChapterDetails'+suffix)
  v=json.loads((base/'Materials.json').read_text())['materialRecipes'];recipes.update(v)
  stats.update({'Early'+suffix+'_'+k:t for k,t in json.loads((base/'Budget.json').read_text()).items()})
  for f in sorted((base/'R1Textures').glob('*.png')):
   dst=TX/f.name;shutil.copyfile(f,dst)
   meta(dst,TEMPLATE/'Textures/T_C1F1_Mineral.png.meta',srgb=not f.stem.endswith('_Roughness'))
  for id,title,level,room,pos,yaw,_,__,budget,desc in P:
   if id.split('_')[0]!='Early'+suffix: continue
   sm='SM_'+id
   dst=OUT/(sm+'.fbx'); shutil.copyfile(base/'export'/dst.name,dst);meta(dst,TEMPLATE/'SM_C1F1_AccessPlaque.fbx.meta')
   key=id.split('_')[1]
   row=dict(levelId=level,roomId=room,model='EarlyDetailsR1/'+sm,name='ArtPart_'+sm,position=vec(pos),euler=vec((0,yaw,0)),note=desc)
   if key=='C3':
    row['colors']=[dict(slot=k,hex=v[k]['baseColorSRGB']) for k in stats[id]['materials']]
   else:
    row['recipes']=str(OUT/'Materials.json')
    if key in ('C1','C2'): row['artDetail']=True
    if id.endswith('BenchBooklets'):
     row['colors']=[dict(slot='M_Early2R1_ArtSalmon',hex='#F0B5A4',shade=.85)]
   entries.append(row)
 save(OUT/'Materials.json',{'materialRecipes':recipes});meta(OUT/'Materials.json',TEMPLATE/'Materials.json.meta')
 old=PARTS.read_text()
 # 保留已有条目的字节；重复运行只替换本包的小段。
 tag='    {"levelId"'
 pat=r'(?m)^    \{"levelId": [^\n]*"model": "EarlyDetailsR1/[^\n]*,\n'
 old=re.sub(pat,'',old)
 head='  "parts": [\n'
 assert old.count(head)==1
 PARTS.write_text(old.replace(head,head+''.join('    '+json.dumps(x,ensure_ascii=False)+',\n' for x in entries)))
if __name__=='__main__':main()
