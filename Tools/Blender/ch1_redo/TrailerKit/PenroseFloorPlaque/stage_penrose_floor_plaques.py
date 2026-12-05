"""Replace only the named Penrose mesh data and sign positioning; keep gameplay and other JSON byte-stable."""
import sys,json,re
from pathlib import Path
d=Path(sys.argv[1]); p=d/'Parts.before.json'; l=d/'Level.before.json'
parts_src=p.read_text(); old_parts=json.loads(parts_src)
level_src=l.read_text(); old_level=json.loads(level_src)
tag='"signs": ['
end='  "interactables"'
a=level_src.index(tag)+len(tag)
b=level_src.index(end,a)
refs=[]
colors=[dict(slot="M_PFP_"+n,hex=h,unlit=True) for n,h in
 [('Frame','#212B3A'),('Enamel','#D7C6AD'),('Bronze','#9A7754'),('Fastener','#85898D')]]
for s in old_level['signs']:
    n=s["text"]
    side=-1 if int(n[0])%2==0 else 1
    euler=dict(x=0,y=0 if side==1 else 180,z=0)
    pos=dict(x=s["position"]["x"],y=round(s["position"]["y"]-.97,3),z=round(side*1.856,3))
    base=dict(levelId="Sandbox_Impossible_02",roomId="Room_S",model="ImpossibleTrailerKit/SM_TR_PenroseFloorPlaque",
              name="ArtPart_PenroseFloor_"+n,position=pos,euler=euler,castShadows=False,colors=colors,
              note="Wall-mounted plaque; matching sign text remains in level data. No new collision.")
    s0={**s,'position':{**pos,'z':round(side*1.807,3)},'yawDegrees':euler['y'],'letterHeight':.28}
    refs.append(s0)
    regex=r'    \{\n      "levelId": "Sandbox_Impossible_02", "roomId": "Room_S", "model": "SM_Art_PenroseFloor_'+n+r'",[^\n]*\n.*?\n    \}'
    parts_src,num=re.subn(regex,'    '+json.dumps(base,ensure_ascii=False),parts_src,count=1,flags=re.S)
    assert num==1,n
new_level=level_src[:a]+'\n'+',\n'.join('    '+json.dumps(x) for x in refs)+'\n  ],\n'+level_src[b:]
assert list(json.loads(new_level).keys())==list(old_level.keys())
assert all(v==json.loads(new_level)[k] for k,v in old_level.items() if k!='signs')
assert [s['text'] for s in json.loads(new_level)['signs']]==[s['text'] for s in old_level['signs']]
after=json.loads(parts_src)
assert len(after['parts'])==len(old_parts['parts'])
assert [e for e in after['parts'] if e.get("name","")[:21]!="ArtPart_PenroseFloor_"]==[e for e in old_parts['parts'] if e.get("name","")[:21]!="ArtPart_PenroseFloor_"]
(d/'Parts.after.json').write_text(parts_src)
(d/'Level.after.json').write_text(new_level)
