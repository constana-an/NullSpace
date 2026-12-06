"""只接入 C6-E2 新美术配置：不修改玩法数据、物理几何和主工作树。"""
from pathlib import Path
import json,shutil,uuid,re,sys
src=Path('Tools/Blender/ch6/ExteriorE2')
dst=Path('Assets/_Project/Art/Models/Parts/SnowInnExteriorE2')
art=Path('Assets/_Project/Data/Styles/ArtParts.json')
qa=json.loads((src/'AssetQA_c6_e2.json').read_text());assert qa['pass']
report=json.loads((src/'BuildReport.json').read_text())
assert not dst.exists() or (dst/'Materials.json').exists()
dst.mkdir(exist_ok=True)
palette={'Snow':'E4EBF2','SnowSide':'D3DFE9','BlueShadow':'BCCFDE','Slate':'8795A2','SlateCool':'788A9A','BambooStem':'89A47D','Needle':'527D73','Leaf':'83B29A','LeafDark':'6E9F87','Bark':'756559','SnowCap':'EFF4F6','CrownLift':'8794A8','LeafFill':'4B7463'}
palette={'M_E2_'+k:v for k,v in palette.items()}
palette.update({'M_E2_Ridge_'+str(i):x for i,x in enumerate(['B9C9DC','B9C9DC','D5E1EC','D5E1EC','D5E1EC','A5B8CC','A5B8CC','B9C9DC'])})
rec={k:dict(baseColorSRGB='#'+v,smoothness=.11,metallic=0,emissionMultiplier=.51 if k in {'M_E2_CrownLift','M_E2_LeafFill'} else 0,baseMap='../SnowInnExteriorE1/Textures/T_E1_SnowGrain.png') for k,v in palette.items()}
(dst/'Materials.json').write_text(json.dumps({'materialRecipes':rec},indent=2)+'\n')
def meta(p,body):
 f=Path(str(p)+'.meta')
 if not f.exists():f.write_text('fileFormatVersion: 2\nguid: '+uuid.uuid4().hex+'\n'+body+'\n')
meta(dst,'folderAsset: yes\nDefaultImporter:\n  externalObjects: {}')
for asset in (src/'FBX').glob('*.fbx'):
 shutil.copyfile(asset,dst/asset.name)
 old=dst.parent/'SnowInnExteriorE1'/'SM_E1_Court_DriftWall.fbx.meta'
 template="\n".join(line.rstrip() for line in old.read_text().splitlines()).rstrip()+"\n"
 f=dst/(asset.name+'.meta')
 if not f.exists():f.write_text(re.sub(r'(?m)^guid: .+$','guid: '+uuid.uuid4().hex,template,count=1))
meta(dst/'Materials.json','TextScriptImporter:\n  externalObjects: {}')
if '--refresh-models-only' in sys.argv:
 assert 'ArtPart_E2_' in art.read_text()
 print('仅更新已接入模型及配方。')
 raise SystemExit(0)
text=art.read_text()
old=json.loads(text)
rooms={'GATE','YARD','LEDGE','COURT','DESCENT','POND'}
def entry(room,name,xyz=(0,0,0),yaw=0,shadow=True,hide=()):
 assert room in rooms
 return dict(levelId='Level_C6_SnowInn',roomId='Room_'+room,name='ArtPart_E2_'+name,model='SnowInnExteriorE2/SM_E2_'+name,
     position=dict(zip('xyz',xyz)),euler=dict(x=0,y=yaw,z=0),castShadows=shadow,recipes=str(dst/'Materials.json'),**({'hide':list(hide)} if hide else {}))
remove={
 'ArtPart_SM_E1_Gate_SnowRidge','ArtPart_SM_E1_Ledge_SnowRidge','ArtPart_E1_SM_E1_Ledge_CrestShoulder',
 'ArtPart_E1_SM_E1_Court_DriftWall','ArtPart_E1_SM_E1_Yard_SweptTrack','ArtPart_E1_PondBambooNorth','ArtPart_E1_PondBambooSouth'}
assert all(k in text for k in remove)
prefix,tail=text.split('\n  ],\n  "swaps":',1)
filtered=[line for line in prefix.splitlines() if not any('"' + name + '"' in line for name in remove)]
base='\n'.join(filtered).rstrip().rstrip(',')
parts=[
 entry('COURT','Court_SnowWall',hide=('Fixture_SnowWall_COURT',)),
 entry('COURT','Court_StoneKerb',hide=('Fixture_Kerb_COURT_N',)),


 entry('GATE','Gate_SnowRidge',shadow=False),entry('GATE','Gate_MidPines'),
 entry('LEDGE','Ledge_SnowRidge',shadow=False),entry('LEDGE','Ledge_MidPines'),
 entry('POND','Pond_BambooNorth',(-5.82,1.12,6.36),9),
 entry('POND','Pond_BambooSouth',(6.02,1.12,-6.38),167),
 entry('POND','Pond_SnowPine',(6.83,1.08,-6.36),9)]
for room,prefix,shadow in [('COURT','Court_WallFoot',True),('YARD','Yard_WallFoot',True),('GATE','Gate_ForeShoulder',False),('LEDGE','Ledge_ForeShoulder',False)]:
 for file in sorted((dst).glob('SM_E2_'+prefix+'*.fbx')):
  parts.append(entry(room,file.stem.removeprefix('SM_E2_'),shadow=shadow))
for a in parts:assert (dst/(a['model'].split('/')[-1]+'.fbx')).is_file(),a
out=base+',\n'+',\n'.join('    '+json.dumps(e,ensure_ascii=False) for e in parts)+'\n  ],\n  "swaps":'+tail
new=json.loads(out)
assert old['swaps']==new['swaps']
assert [e for e in old['parts'] if e['name'] not in remove]==[e for e in new['parts'] if not e['name'].startswith('ArtPart_E2_')]
art.write_text(out)
print('ArtParts 接入',len(parts),'件，所有非 E2 条目及 swaps 不变。')
