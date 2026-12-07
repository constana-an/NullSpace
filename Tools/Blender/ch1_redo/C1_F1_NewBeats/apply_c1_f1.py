"""把 C1-F1 新件落到五关外观配置，不改关卡、碰撞或门膜；执行前先完成原版基线。"""
from pathlib import Path
import json
from copy import deepcopy
import shutil

ROOT = next(p for p in Path(__file__).resolve().parents if (p/'Assets/_Project/Data/Levels').is_dir())
SRC = Path(__file__).resolve().parent
DEST = ROOT/'Assets/_Project/Art/Models/Parts/C1_F1_NewBeats'
STYLE = ROOT/'Assets/_Project/Data/Styles'
assert (ROOT/'Logs/c1_f1_baseline_done').is_file(), 'Capture and fingerprint main first'
MA, Y, P, A, B = ('Level_06_Outside','Level_C1M_02_ShedHall','Level_C1M_09_Penrose','Level_C1M_A2_BoxOnly','Level_C1M_B1_Dump')
recipes = DEST.relative_to(ROOT).as_posix()+'/Materials.json'
art = STYLE/'ArtParts.json'
raw=art.read_text()
obj=json.loads(raw)
orig=obj['parts']
assert not any(x.get('model','').startswith('C1_F1_NewBeats/') for x in orig)

def v(xyz):
    return dict(zip(('x','y','z'),xyz))

def entry(l,r,p,xyz=(0,0,0),yaw=0,name=None,**kw):
    return dict(levelId=l,roomId='Room_'+r,model='C1_F1_NewBeats/SM_C1F1_'+p,name=name or 'ArtPart_C1F1_'+p,
                position=v(xyz),euler=v((0,yaw,0)),recipes=recipes,artDetail=True,**kw)

repl={}
extra=[]
def replace(l,name,new):
    rows=[i for i,e in enumerate(orig) if e['levelId']==l and e.get('name')==name]
    assert len(rows)==1,(l,name)
    repl[rows[0]]=new

replace(MA,'ArtPart_IO_Courtyard',entry(MA,'FY','RoofCourtGround',hide=['Floor','Fixture_Yard_Wall_*','Geometry/Facade']))
for l,r in [(MA,'FY'),(Y,'Y')]:
    replace(l,'ArtPart_C1M_YardCoping',entry(l,r,'GardenRailLong',(5,0,4.845),hide=['Fixture_Garden_Rail_W']))
    extra += [
        entry(l,r,'GardenRailShort',(7.395,0,0),90,hide=['Fixture_Garden_Rail_S']),
        entry(l,r,'GardenGate',parent='Socket_FY_05' if l==MA else 'Socket_Y_05'),
        entry(l,r,'ShedRoofCrown',colors=[{'slot':'M_C1F1_ClayRoof','hex':'#A65854','unlit':True},
                                        {'slot':'M_C1F1_ClayRib','hex':'#C98471','unlit':True}]),
    ]
extra += [
    entry(MA,'FY','RoofGardenBed',castShadows=False),
    entry(MA,'FY','RoofParapet'),
    entry(MA,'O','FinalFacadePortal',parent='Socket_O_02'),
    *[entry(MA,'O',n,castShadows=False,colors=[{'slot':'M_C1F1_Lamp','hex':'#FFECC9','unlit':True}])
      for n in ('FacadePathRise','FacadePathCrown')],
    entry(P,'S','PenroseExit',parent='Socket_S_03'),
    entry(P,'S','ExitLandingInlay',(-2.5,3,.7),castShadows=False),
    entry(B,'C','ChuteNorth',colors=[{'slot':'M_C1F1_Lamp','hex':'#FFE5B7','unlit':True}],
          lights=[{'position':v((x,2.85,2.61)),'euler':v((12,-153,0)),'hex':'#FFE2B5','intensity':7.0,'range':5.7,'angle':74.}
                  for x in (-4.8,-.75,3.8)]),
    entry(B,'C','ChuteSouth',colors=[{'slot':'M_C1F1_Lamp','hex':'#FFE5B7','unlit':True}]),
    entry(B,'U','PortholeJambs',castShadows=False),
    entry(B,'U','TrayCompass',castShadows=False),
    entry(A,'S','CurbShort',(-8.55,4.50,3.15),hide=['Fixture_Curb_4F']),
    entry(A,'P','CurbLong',(.45,0,0),90,hide=['Fixture_Curb_P']),
    entry(A,'P','PlateServiceWall',(0,0,-3.94),castShadows=False),
    entry(A,'M','MaintenanceWall',(0,0,-3.94),castShadows=False),
    entry(A,'X','ExitAlcove',(-3.94,0,0),90,castShadows=False),
]
stairs=deepcopy(next(x for x in orig if x['levelId']==P and x['name']=='ArtPart_C1M_PenroseFlights'))
stairs.update(levelId=A,scale=v((1,1,2)),drop=['Wall-mounted handrail*','Handrail bracket*','Tapered wall shoe*'],note='使用 1-09 台阶件，宽度为 8 m；只隐藏原网格。')
extra.append(stairs)
# 逐条替换，保持其他关卡条目的原始缩进、字节与顺序。
start=raw.index('[',raw.index('"parts"'))+1
decoder=json.JSONDecoder()
ends=[]
for i,row in enumerate(orig):
    while raw[start].isspace() or raw[start]==',': start+=1
    parsed,end=decoder.raw_decode(raw,start)
    assert parsed == row
    ends.append((start,end))
    start=end
end=ends[-1][1]
fmt=lambda x: json.dumps(x,ensure_ascii=False,separators=(', ',': '))
edits=[(end,end,',\n    '+',\n    '.join(fmt(x) for x in extra))]
edits += [(ends[i][0],ends[i][1],fmt(o)) for i,o in repl.items()]
for lo,hi,val in sorted(edits,reverse=True):
    raw=raw[:lo]+val+raw[hi:]
new=json.loads(raw)
tgt=(MA,Y,P,A,B)
assert new['swaps']==obj['swaps']
assert [x for x in new['parts'] if x['levelId'] not in tgt]==[x for x in orig if x['levelId'] not in tgt]

m=STYLE/'LevelMoods.json'
vtext=m.read_text()
old='"sunIntensity": 6.2, "warmMid": 0.30, "warmHigh": 0.14, "ambientUp": 0.18'
assert vtext.count(old)==1
vtext=vtext.replace(old,'"sunIntensity": 6.5, "warmMid": 0.30, "warmHigh": 0.14, "ambientUp": 0.30')
json.loads(vtext)

DEST.mkdir(exist_ok=True)
(DEST/'Textures').mkdir(exist_ok=True)
for f in [SRC/'Materials.json',*sorted((SRC/'FBX').glob('*.fbx'))]:
    shutil.copy2(f,DEST/f.name)
shutil.copy2(SRC/'Textures/T_C1F1_Mineral.png',DEST/'Textures/T_C1F1_Mineral.png')
art.write_text(raw)
m.write_text(vtext)
print('C1-F1:',len(repl),'replaced,',len(extra),'placed')
