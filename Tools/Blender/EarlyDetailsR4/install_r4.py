"""Install the two approved static presentation assets; stone tray stays out of the release."""
from pathlib import Path
import json,re,subprocess,uuid,shutil
R=Path.cwd()
assert subprocess.check_output(['git','branch','--show-current'],text=True).strip()=='art/early-details-r4-graybox'
D=Path(__file__).resolve().parent
P=Path('Assets/_Project/Art/Models/Parts/EarlyDetailsR4')
Q=P.parent/'EarlyDetailsR1'
A=Path('Assets/_Project/Data/Styles/ArtParts.json')
manifest=A.read_text()
prior=subprocess.check_output(['git','show','77d8c0f2:'+A.as_posix()],text=True)
baseline=re.sub(r'(?m)^    \{[^\n]*"model": "(?:EarlyR4Proxy|EarlyDetailsR4)/[^\n]*,\n','',manifest)
assert baseline==prior,'Unrelated ArtParts changes: stop rather than overwriting'
def metacopy(p,q):
 g=uuid.uuid5(uuid.NAMESPACE_URL,'NULL SPACE EarlyDetailsR4/'+p.as_posix()).hex
 q=q.read_text()
 p.write_text(re.sub(r'(?m)^guid: .*','guid: '+g,q))
P.mkdir(exist_ok=True)
(P/'Textures').mkdir(exist_ok=True)
metacopy(Path(str(P)+'.meta'),Path(str(Q)+'.meta'))
metacopy(P/'Textures.meta',Q/'Textures.meta')
recipe={"materialRecipes":{
 "M_EarlyR4_Cream":{"baseColorSRGB":"#FBF5E4","smoothness":.04},
 "M_EarlyR4_Navy":{"baseColorSRGB":"#27406F","smoothness":.04},
 "M_EarlyR4_Ink":{"baseColorSRGB":"#1D1B20","smoothness":.04},
 "M_EarlyR4_SchoolWood":{"baseColorSRGB":"#FFFFFF","smoothness":.23,"metallic":0,"baseMap":"Textures/T_EarlyR4_MeasuringWood_Color.png"}}}
(P/'Materials.json').write_text(json.dumps(recipe,indent=2)+'\n')
metacopy(P/'Materials.json.meta',Q/'Materials.json.meta')
rows=[]
for name,level,room,xyz,yaw,real in [
 ('C3_ClothRabbit','Level_C3_T3_TwoTickets','Room_H',(-3.69,.402,.85),-74,False),
 ('C4_MeasuringSet','Level_C4_School','Room_501',(-1.38,.752,.13),14,True)]:
 model='SM_EarlyR4_'+name
 fn=model+'.fbx'
 shutil.copy2(D/'Production'/fn,P/fn)
 metacopy(P/(fn+'.meta'),Q/'SM_Early3_C4_BroomAndPan.fbx.meta')
 row={"levelId":level,"roomId":room,"model":"EarlyDetailsR4/"+model,"name":"ArtPart_"+model,
  "position":dict(zip(('x','y','z'),xyz)),"euler":{"x":0,"y":yaw,"z":0}}
 if real:
  row["recipes"]=(P/'Materials.json').as_posix()
  row["note"]="两把尺均贴实桌板。保留真实抓孔，木纹、低对比磨损和无字刻度；无玩法提示。"
 else:
  row["colors"]=[{"slot":"M_EarlyR4_"+s,"hex":c} for s,c in [('Cream','#FBF5E4'),('Navy','#27406F'),('Ink','#1D1B20')]]
  row["note"]="贴西墙长凳；不对称布耳、奶白和藏蓝，漫画平涂。"
 rows.append(row)
key='T_EarlyR4_MeasuringWood_Color.png'
shutil.copy2(D/'Production'/'Textures'/key,P/'Textures'/key)
metacopy(P/'Textures'/(key+'.meta'),Q/'Textures'/'T_EarlyR1_SchoolRubber_Color.png.meta')
head='  "parts": [\n'
assert prior.count(head)==1
new=prior.replace(head,head+''.join('    '+json.dumps(row,ensure_ascii=False)+',\n' for row in rows))
json.loads(new);A.write_text(new)
print('Exactly two production visuals; no proxy entry or other manifest changes')
