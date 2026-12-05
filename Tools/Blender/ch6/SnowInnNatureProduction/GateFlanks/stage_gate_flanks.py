"""Append these exact two C6 ArtParts records, preserving the surrounding source."""
import json,sys
from pathlib import Path
src,dst=map(Path,sys.argv[1:3]);s=src.read_text()
anchor='\n  ],\n  "swaps":'
assert s.count(anchor)==1
entries=[]
for side,x in [('West',-16.30),('East',16.30)]:
    entries.append(dict(levelId='Level_C6_SnowInn',roomId='Room_GATE',name='ArtPart_GateFlank_'+side,
      model='SnowInnGateFlanks/SM_SGF_GateFlank_'+side, position={'x':x,'y':0.,'z':15.4},
      euler={'x':0,'y':(-3 if side=='West' else 7),'z':0},castShadows=False,
      note='Art-only slate backdrop hides unrelated distant room silhouettes at the Gate. No room/door hide; no collider.',
      colors=[dict(slot='M_SGF_'+slot,hex='#'+h,unlit=True) for slot,h in 
       [('slate','493447'),('slate_light','62465A'),('snow_umbra','73566D'),('snow','8B657D')]]))
old=json.loads(s)
assert not any(e['name'] in [x['name'] for x in entries] for e in old['parts'] if 'name' in e)
repl=',\n'+',\n'.join('    '+json.dumps(e,ensure_ascii=False,separators=(', ',': ')) for e in entries)+anchor
t=s.replace(anchor,repl)
assert json.loads(t)['parts']==old['parts']+entries
dst.write_text(t)
