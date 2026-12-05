"""Update only the specific visual entries from the four first-priority sandboxes."""
from pathlib import Path
import argparse,json,re,copy
p=argparse.ArgumentParser();p.add_argument('--project',type=Path,required=True);p.add_argument('--apply',action='store_true');a=p.parse_args()
z=a.project;asset='Assets/_Project/Art/Models/Parts/ImpossibleTrailerKit'
f=z/'Assets/_Project/Data/Styles/ArtParts.json'
raw=f.read_text()
head=re.search(r'"parts"\s*:\s*\[',raw);assert head
decoder=json.JSONDecoder();i=head.end();pieces=[];seen=set()
replaced={
   'ArtPart_SH_Shed':'UtilityShed360',
   'ArtPart_IO_Shed':'UtilityShed360',
   'ArtPart_IO_Pillar':'ReciprocalHollowPillar',
   'ArtPart_IO_Gate':'ReciprocalYardWall'}
remove={'ArtPart_PenroseFascia_1','ArtPart_PenroseFascia_2','ArtPart_PenroseFascia_3','ArtPart_SidewaysGlassEdge_B'}
def model(n):return 'ImpossibleTrailerKit/SM_TR_'+n
def add(num,room,k,n,hide=None):
    r=dict(levelId=f'Sandbox_Impossible_{num:02}',roomId='Room_'+room,model=model(k),name=n,
           recipes=asset+'/Materials.json',position={'x':0,'y':0,'z':0},euler={'x':0,'y':0,'z':0})
    if hide:r['hide']=hide
    return r
new=[add(2,'S','PenroseFlights','ArtPart_TR_PenroseFlights',['Floor','Fixture_Ledge_*']),
     add(3,'B','SidewaysShaftLiner','ArtPart_TR_ShaftLiner',['Floor','Ceiling','Wall_East_*','Wall_North_*']),
     add(3,'B','SidewaysGlassFloorFrame','ArtPart_TR_GlassSeat')]
for n in ['UtilityShed360','ReciprocalHollowPillar','ReciprocalYardWall','PenroseFlights','SidewaysShaftLiner','SidewaysGlassFloorFrame']:
    assert (z/asset/('SM_TR_'+n+'.fbx')).is_file(),n
while True:
    while raw[i] in ' \r\n\t,':i+=1
    if raw[i]==']':break
    obj,end=decoder.raw_decode(raw,i);old=raw[i:end];i=end
    n=obj.get('name',''); k=next((q for q in replaced if n==q),None)
    if n=='ArtPart_TR_UtilityShed':
        k='ArtPart_SH_Shed' if obj['levelId'].endswith('_01') else 'ArtPart_IO_Shed'
    if n=='ArtPart_TR_Pillar':k='ArtPart_IO_Pillar'
    if n=='ArtPart_TR_YardWall':k='ArtPart_IO_Gate'
    if k:
        seen.add(k);obj['model']=model(replaced[k]);obj['recipes']=asset+'/Materials.json'
        obj['name']='ArtPart_TR_Pillar' if k.endswith('_Pillar') else 'ArtPart_TR_YardWall' if k.endswith('_Gate') else 'ArtPart_TR_UtilityShed'
        obj['hide']=[h for h in obj.get('hide',[]) if not h.startswith('DoorFrame_')]
        obj['note']='Trailer pass replacement of art only. Fixtures, navy door frames, films, triggers and puzzle logic remain.'
        pieces.append(json.dumps(obj,ensure_ascii=False))
    elif n not in remove and not any(n==e['name'] for e in new):pieces.append(old)
assert seen==set(replaced),seen
pieces+=list(map(lambda x:json.dumps(x,ensure_ascii=False),new))
patched=raw[:head.end()]+'\n    '+',\n    '.join(pieces)+'\n  '+raw[i:]
old=json.loads(raw);final=json.loads(patched)
assert old['swaps']==final['swaps']
if a.apply:f.write_text(patched)
print('4 existing visual entries replaced, 3 visual entries added, 4 superseded decals removed; no collision or data edits.')
