"""在 C6-E3 自有工作区准备院子 FBX、配方、机位及合并片段，不编辑 ArtParts.json。"""
import json,re,shutil,uuid,math
from pathlib import Path
P=Path(__file__).resolve().parent; root=P.parents[3]
assert root.name=='NullSpace-art-c6-bath',root
p=root/'Assets/_Project/Art/Models/Parts/SnowInnExteriorE3Yards'
data=json.loads((P/'BuildReport.json').read_text())
p.mkdir(exist_ok=True)
template=root/'Assets/_Project/Art/Models/Parts/SnowInnExteriorE2/SM_E2_Court_SnowWall.fbx.meta'
assert template.is_file()
def meta(p,body):
 if not p.exists():
  p.write_text('fileFormatVersion: 2\nguid: '+uuid.uuid5(uuid.NAMESPACE_URL,'NullSpace/C6-E3/Yards/'+p.stem).hex+'\n'+body+'\n')
meta(Path(str(p)+'.meta'),'folderAsset: yes\nDefaultImporter:\n  externalObjects: {}')
meta(p/'Materials.json.meta','TextScriptImporter:\n  externalObjects: {}')
shutil.copyfile(P/'Materials.json',p/'Materials.json')
for f in (P/'FBX').glob('*.fbx'):
 shutil.copyfile(f,p/f.name)
 M=p/(f.name+'.meta')
 if not M.exists():
  body='\n'.join(l.rstrip() for l in template.read_text().splitlines())+'\n'
  M.write_text(re.sub(r'(?m)^guid: .+$','guid: '+uuid.uuid5(uuid.NAMESPACE_URL,'NullSpace/C6-E3/Yards/FBX/'+f.stem).hex,body,count=1))
def write(n,v): (P/n).write_text(json.dumps(v,ensure_ascii=False,indent=2)+'\n')
entries=[]; mapping={
 'SideLanternGallery':('SIDE','北缘缘侧，暖色方纸灯挂在干木长梁；不是机制石灯'),
 'SideEastBank':('SIDE','北侧缘侧的雪覆灌木、小石组'),
 'BfrontWinterTools':('BFRONT','北墙挂具，最低处离地 1.44 m，不遮地面脚印'),
 'ByardFirewood':('BYARD','北侧缘侧加盖柴架与木桶，不碰两处压板托盘'),
 'ByardSnowRack':('BYARD','北侧缘侧东端的低竹篱和盖雪石草'),
 'YardWestShrubBank':('YARD','西墙雪灌木与石组，避开主冰渠、门洞和 #73'),
 'YardNorthPebbles':('YARD','西北墙脚低石草，与北门偏东分开'),
 'CourtEastShrubBank':('COURT','东墙北段低雪草，不碰中间雪墙、孤门与冰支路'),
 'CourtNorthPebbles':('COURT','北墙东段贴边石草，保留正中北门视线及石灯') }
for n,(room,note) in mapping.items():
 full='SM_E3_'+n; f=data[full]; a,b=f['boundsUnity']
 if room in ('SIDE','BYARD'): assert a[2]>4.20 and b[2]<6.01,(n,a,b)
 if room=='BFRONT': assert a[1]>1.43 and a[2]>5.40 and b[2]<6.01,(n,a,b)
 if room=='YARD': assert (abs(a[0]+9.9)<1.5 and b[2]<-.9) or (a[2]>8 and b[0]<0),(n,a,b)
 if room=='COURT': assert a[2]>3.4 and a[0]>4.3,(n,a,b)
 entries.append(dict(levelId='Level_C6_SnowInn',roomId='Room_'+room,name='ArtPart_E3_'+n,
    model='SnowInnExteriorE3Yards/'+full,position={'x':0,'y':0,'z':0},euler={'x':0,'y':0,'z':0},
    castShadows=True,recipes=str(p.relative_to(root)/'Materials.json'),note='[C6-E3] '+note))
write('ArtParts.fragment.json',entries)
# Act duplicates are generated here for direct inclusion in the root camera file.
cameras={
'SideGallery':('SIDE',(-3.2,1.60,2.2),23,-2),
'SideVeranda':('SIDE',(4.3,1.60,2.20),339,-1),
'BfrontArrival':('BFRONT',(5.05,1.60,-3.4),327,-1),
'BfrontWall':('BFRONT',(-4.73,1.60,1.23),43,-2),
'ByardFirewood':('BYARD',(-4.35,1.60,1.47),48,-2),
'ByardRelay':('BYARD',(5.32,1.60,-.32),346,-2),
'YardWestBank':('YARD',(-4.0,1.60,-4.1),269,-1),
'YardNorthEdge':('YARD',(-3.62,1.60,5.56),322,-1),
'CourtEastEdge':('COURT',(5.11,1.60,2.16),50,-2),
'CourtNorthEdge':('COURT',(5.53,1.60,5.64),14,-2) }
shots=[]
for n,(r,xyz,yaw,pitch) in cameras.items():
 for act in ('dusk','night','dawn'):
  shots.append(dict(name=f'e3_{n}_{act}',room='Room_'+r,local=True,eye=dict(zip('xyz',xyz)),
     yaw=yaw,pitch=pitch,act=act,ref='Documentation/ArtBible/img/c3_comic/ch5_B_1.jpg' if act!='night' else 'Documentation/ArtBible/img/c3_comic/ch5_B_2.jpg'))
write('Cameras.fragment.json',shots)
# No placement- or scene-collision changes; only optionally prevent contact with stand-alone furniture.
write('Collision.fragment.json',[
 {'roomId':'Room_SIDE','id':'E3_SideLanternGalleryStand','reason':'只在批准后考虑可触及的缘侧灯架，不涉及石灯、脚印、压板或入口。','center':{'x':-2.16,'y':1.29,'z':5.52},'size':{'x':4.92,'y':2.38,'z':.31}},
 {'roomId':'Room_BYARD','id':'E3_ByardFirewoodRack','reason':'只在批准后考虑可触及的缘侧柴架；离脚印末端带与托盘。','center':{'x':-.53,'y':1.24,'z':5.30},'size':{'x':4.63,'y':2.28,'z':.81}}
])
print('Yards staging: ',len(entries),'placements,',len(shots),'shots')
