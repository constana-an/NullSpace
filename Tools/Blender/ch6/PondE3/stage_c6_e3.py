"""只在 C6-E3 替换 POND 外观，插入同一块院子条目。"""
from pathlib import Path
import json,re,shutil,uuid
root=Path(__file__).resolve().parents[4]
src=Path(__file__).resolve().parent
target=root/'Assets/_Project/Art/Models/Parts/SnowInnPondE3'
target.mkdir(parents=True,exist_ok=True)
td=target/'Textures';td.mkdir(exist_ok=True)
template=root/'Assets/_Project/Art/Models/Parts/SnowInnExteriorE2'
def template_meta(template_file,dest):
    if dest.exists():return
    data=template_file.read_text()
    data=re.sub(r'^guid: [0-9a-f]+', 'guid: '+uuid.uuid5(uuid.NAMESPACE_URL,'nullspace:c6-e3:'+str(dest.relative_to(root))).hex,data,flags=re.M)
    dest.write_text(data)
template_meta(Path(str(template)+'.meta'),Path(str(target)+'.meta'))
template_meta(Path(str(root/'Assets/_Project/Art/Models/Parts/SnowInnC6/Textures')+'.meta'),Path(str(td)+'.meta'))
for f in src.glob('FBX/*.fbx'):
    dest=target/f.name
    shutil.copyfile(f,dest)
    template_meta(next(template.glob('*.fbx.meta')),Path(str(dest)+'.meta'))
for f in src.glob('Textures/*.png'):
    dest=td/f.name
    shutil.copyfile(f,dest)
    template_meta(next((root/'Assets/_Project/Art/Models/Parts/SnowInnC6/Textures').glob('*.png.meta')),Path(str(dest)+'.meta'))
shutil.copyfile(src/'Materials.json',target/'Materials.json')
template_meta(template/'Materials.json.meta',target/'Materials.json.meta')
p=root/'Assets/_Project/Data/Styles/ArtParts.json'
lines=p.read_text().splitlines(keepends=True)
yard=json.loads((src.parent/'ExteriorE3Yards/ArtParts.fragment.json').read_text())
if isinstance(yard,dict):yard=yard['parts']
replacements={
    'ArtPart_SM_PG_PondBasin':('Basin','保留池口、舱口与甲板顶；上层台体改木柱格栅，补石沿。'),
    'ArtPart_SM_PG_PondWalls':('Walls','灰泥 1024 px/m；退让原木牌；门洞、西低窗保持。'),
    'ArtPart_SM_PG_PondGallery':('Gallery','北回廊、开口雪边、格栅挡板与分层行灯。'),
    'ArtPart_FloatB':('FloatB','浮台仍挂原平台，亮桧木顶面及角箍。'),
}
block=[]
for i,l in enumerate(list(lines)):
    if not l.lstrip().startswith('{"levelId"'):continue
    try: q=json.loads(l.strip().rstrip(','))
    except ValueError: continue
    if q.get('note','').startswith('[C6-E3]'):
        lines[i]='';continue
    if q.get('levelId')!='Level_C6_SnowInn' or q.get('roomId')!='Room_POND' or q.get('name') not in replacements:continue
    k,note=replacements[q['name']]
    q.update(model='SnowInnPondE3/SM_E3_Pond'+k,note='[C6-E3] '+note,recipes=str((target/'Materials.json').relative_to(root)))
    lines[i]='';block.append(q)
# For repeat runs use existing E3 room replacements, or recover unchanged field sets
# from the saved source fragment produced on the first run.
cache=src/'PondPlacements.json'
if len(block)==4:
    block.append(dict(levelId='Level_C6_SnowInn',roomId='Room_POND',model='SnowInnPondE3/SM_E3_PondControls',
          name='ArtPart_E3_PondControls',note='[C6-E3] 保留原活动轮与进水杆，仅增加靠墙木铜背板。',
          position=dict(x=0,y=0,z=0),euler=dict(x=0,y=0,z=0),recipes=str((target/'Materials.json').relative_to(root))))
    cache.write_text(json.dumps(block,indent=2,ensure_ascii=False)+'\n')
else:
    block=json.loads(cache.read_text())
current=''.join(lines)
j=json.loads(re.sub(r',(?=\s*\])','',current))
index=next(i for i in range(len(lines)-1,-1,-1) if lines[i].lstrip().startswith('{"levelId"'))
if not lines[index].rstrip().endswith(','):lines[index]=lines[index].rstrip()+',\n'
items=block+yard
assert all(q['note'].startswith('[C6-E3]') for q in items)
lines[index+1:index+1]=['    '+json.dumps(x,ensure_ascii=False)+(',' if i<len(items)-1 else '')+'\n' for i,x in enumerate(items)]
s=''.join(lines);a=json.loads(s)
assert [q for q in a['parts'] if not q.get('note','').startswith('[C6-E3]')]==j['parts']
assert len({x['name'] for x in items})==len(items)
p.write_text(s)
print('E3 连续布局块：',len(items))
