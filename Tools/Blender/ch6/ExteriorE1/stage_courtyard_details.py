"""将 C6-E1 在 Unity 中接入的第二阶段陈设，局部坐标保护玩法净空。"""
from pathlib import Path
import json,shutil

ROOT=Path(__file__).resolve().parents[4]
# 这个脚本只从工作区根目录运行，防止误改别的工作区。
src=Path("Tools/Blender/ch6/ExteriorE1")
dst=Path("Assets/_Project/Art/Models/Parts/SnowInnExteriorE1")
existing=dst.parent/"SnowInnC6"
p=Path("Assets/_Project/Data/Styles/ArtParts.json")
s=p.read_text()
assert 'SnowInnExteriorE1/SM_E1_Gate_SnowRidge' in s and 'SnowInnExteriorE1/SM_E1_Court_WallNorth' not in s
t=json.loads((src/"DetailPalette.json").read_text())
mat=dst/"Materials.json"
document=json.loads(mat.read_text()); rec=document["materialRecipes"]
for key,hex_ in t.items():
 rec["M_E1_"+key]=dict(baseColorSRGB="#"+hex_,smoothness=.18,metallic=0,
  emissionMultiplier=1.1 if key=="Warm" else 0,baseMap="Textures/T_E1_SnowGrain.png")
# Keep the three shared timber/hardware slots used by the original POND wall FBX.
pond_shared_slots={"M_SnowInn_Bronze","M_SnowInn_Cedar","M_SnowInn_DarkWood"}
for key,r in json.loads((existing/"Materials.json").read_text())["materialRecipes"].items():
 if not key.startswith("M_PG_") and key not in pond_shared_slots: continue
 r=dict(r)
 if r.get("baseMap"): r["baseMap"]="../SnowInnC6/"+r["baseMap"]
 rec[key]=r
for key,col in {"M_PG_Plaster":"#E3D8C8","M_PG_CedarDark":"#5E5355","M_PG_BasaltBlue":"#727C90","M_PG_Snow":"#DDE4F3"}.items():
 if key in rec:rec[key]["baseColorSRGB"]=col
for name,(c,e) in {'M_E1_Ivory': ('#B6B1B2', 0.56), 'M_E1_Plaster': ('#A6A3AD', 0.56), 'M_PG_Plaster': ('#B5ADB0', 0.56), 'M_E1_Leaf': ('#8CBEA4', 0), 'M_E1_PineTip': ('#90ADA6', 0)}.items():
 rec[name]["baseColorSRGB"]=c;rec[name]["emissionMultiplier"]=e
mat.write_text(json.dumps(document,indent=2)+"\n")
staged=[]
def asset(room,model,name=None,pose=(0,0,0),yaw=0,hide=(),managed=True,shadow=True,scale=None):
 if managed:
  if not (dst/(model+".fbx")).exists():
   shutil.copyfile(src/"FBX"/(model+".fbx"),dst/(model+".fbx"))
  model="SnowInnExteriorE1/"+model
 entry=dict(levelId="Level_C6_SnowInn",roomId="Room_"+room,model=model,
  name="ArtPart_E1_"+(name or model.split("/")[-1]),position=dict(zip("xyz",pose)),euler=dict(x=0,y=yaw,z=0),castShadows=shadow)
 if managed:entry["recipes"]=str(mat)
 if model.endswith("SM_YD_YardInn"):
  entry["recipes"]=str(existing/"Materials.json")
  entry["drop"]=["YARD_INN_Pines*"]
  entry["colors"]=[dict(slot="M_YD_Paper",hex="#DC9F65",unlit=True),dict(slot="M_YD_Amber",hex="#F3C680",unlit=True)]
 if hide:entry["hide"]=list(hide)
 if scale:entry["scale"]=dict(zip("xyz",scale))
 staged.append(entry)
# COURT：墙在边界外，站门在 (4,-5)、冰主路 z=-5、南冰支路 x=-8，雪墙不可穿。
for side in ("North","South","East","West"):
 asset("COURT","SM_E1_Court_Wall"+side)
asset("COURT","SM_E1_Court_SnowField",hide=("Floor",))
asset("COURT","SM_E1_Court_DriftWall",hide=("Fixture_SnowWall_COURT",))
for i in range(5):
 asset("COURT","SM_E1_Court_SnowHeaps_Drift"+str(i),shadow=False)
 asset("COURT","SM_E1_Court_StoneShoulder_Flag"+str(i),shadow=False)
asset("COURT","SM_E1_YukiIshi","CourtLantern_N",(-7.1,0,7.6),19)
asset("COURT","SM_E1_YukiIshi","CourtLantern_NE",(5.8,0,5.75),-9)
asset("COURT","SM_E1_YukiIshi","CourtLantern_SE",(7.9,0,-8.8),10)
asset("COURT","SnowInnC6/SM_YD_YardInn","CourtInn",(3.35,.1,1.9),managed=False,shadow=False)
asset("COURT","SnowInnNatureProduction/SM_SIN_Dense_Pine_Backline","CourtPineEast",(10.9,-.15,6.5),13,managed=False,scale=(.54,.77,.54))
asset("COURT","SnowInnNatureProduction/SM_SIN_Pine_Backline","CourtPineWest",(-10.9,-.11,8.35),-31,managed=False,scale=(.49,.68,.49))
# YARD：继承原路缘/冰/孤门所有配置。只替换围墙 mesh，不重画地面；加雪堆和单一边角石灯。
old=None
lines=s.splitlines()
for i,line in enumerate(lines):
 if '"model": "SnowInnC6/SM_YD_YardWalls"' in line and '"roomId": "Room_YARD"' in line:
  old=json.loads(line.strip().rstrip(","))
  del lines[i];break
assert old is not None
s="\n".join(lines)+"\n"
for side in ("North","South","East","West"):
 asset("YARD","SM_E1_Yard_Wall"+side,hide=old["hide"] if side=="North" else ())
for i in range(5): asset("YARD","SM_E1_Yard_SnowHeaps_Drift"+str(i),shadow=False)
asset("YARD","SM_E1_Yard_SweptTrack",shadow=False)
asset("YARD","SM_E1_YukiIshi","YardLantern_SE",(8.1,0,-7.8),14)
# POND：保留唯一原围墙 geometry（门洞、西低窗边缘、原檐），只换墙材质。
lines=s.splitlines()
found=False
for i,line in enumerate(lines):
 if '"model": "SnowInnC6/SM_PG_PondWalls"' in line and '"roomId": "Room_POND"' in line:
  e=json.loads(line.strip().rstrip(","));e["recipes"]=str(mat);lines[i]="    "+json.dumps(e)+",";found=True;break
assert found
s="\n".join(lines)+"\n"
# 两丛青竹都落在旧花坛的 footprint 中，避开栏、门洞/水、阀与进水口，不新增碰撞。
asset("POND","SM_E1_Pond_PlatedEaves",shadow=False)
asset("POND","SM_E1_Pond_BambooCrown","PondBambooNorth",(-5.82,1.12,6.52),9)
asset("POND","SM_E1_Pond_BambooCrown","PondBambooSouth",(6.02,1.12,-6.48),167)
asset("GATE","SnowInnNatureProduction/SM_SIN_Massif_Double","GateDistantWest",(-114,-14,-30),-89,managed=False,shadow=False,scale=(.82,.9,.75))
asset("COURT","SnowInnNatureProduction/SM_SIN_Massif_Ridge","CourtDistantNorth",(2,-15,155),0,managed=False,shadow=False,scale=(.72,1.08,.75))
asset("LEDGE","SM_E1_Ledge_CrestShoulder",shadow=False)
asset("LEDGE","SnowInnNatureProduction/SM_SIN_Massif_Ridge","LedgeDistantWest",(-100,-13,-40),-90,managed=False,shadow=False,scale=(.78,1.0,.75))
boundary='\n  ],\n  "swaps":'
base,tail=s.split(boundary)
out=base.rstrip()+",\n"+",\n".join("    "+json.dumps(e,ensure_ascii=False) for e in staged)+boundary+tail
json.loads(out)
p.write_text(out)
print(f"接入 {len(staged)} 个外景 ArtParts。")
