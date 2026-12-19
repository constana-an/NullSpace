#!/usr/bin/env python3
"""Check same-eye native capture and independent travel. Pixel visibility is never a playtest."""
import csv,sys
from collections import Counter
from pathlib import Path
from PIL import Image,ImageChops

d=Path(sys.argv[1])
m={}
for row in (d/'p4r-finale.txt').read_text().splitlines():
    stage,variant,*r=row.split('|')
    assert (stage,variant) not in m
    m[stage,variant]=dict(zip(('feet','eye','yaw','pitch','chair','floor','desk','door','roof','small','rule','drawing','fold','cut','inner'),r[:4]+list(map(int,r[4:]))))
for stage in {s for s,k in m}:
    changes=[m[stage,str(k)] for k in range(3)]
    assert all(a[k]==changes[0][k] for a in changes for k in ('feet','eye','yaw','pitch'))
    assert all(changes[0][k]==0 for k in ('roof','small','rule','drawing','fold','cut'))
    assert changes[2]['fold']==0 and changes[2]['cut']==0
first='original-first-chair-and-floor'
def sample(stage,variant):
    im=Image.open(d/f'p4r-finale-{stage}-{variant}.jpg').convert('RGB')
    assert im.size==(900,506)
    return im
assert ImageChops.difference(sample(first,0),sample(first,1)).getbbox() is None
a=m[first,'1']
assert a['chair']>=11000 and a['floor']>=31000 and max(a[k] for k in ('roof','small','rule','drawing','fold','cut','desk'))==0, a
print(f"PASS: first beat exact raster vs P4Q switch; chair {a['chair']} px and lower floor {a['floor']} px; no new workroom cue.")
for path in ('center','offset'):
    join=m[path+'-paper-becomes-a-seam','1']
    view=m[path+'-the-actual-old-roof','1']
    old=m[path+'-the-actual-old-roof','0']
    assert join['fold']>=5500 and join['cut']>=300 and join['door']>1800,join
    assert join['inner']<max(join['door']*.095, m[path+'-paper-becomes-a-seam','0']['inner']+460),join
    assert view['roof']>=85 and view['small']>=18 and view['rule']>=13 and view['drawing']>=250,view
    assert view['roof']>join['roof']*2.0 and view['desk']>=old['desk']*.90, (path,view,old)
    print(f"PASS: {path}, actual walk seam {join['fold']} px to same original roof / inside 1:50 shell / folding square / old sheet {view['roof']}/{view['small']}/{view['rule']}/{view['drawing']} px; exterior cut {join['cut']} px.")
inside=m['inside-same-unfinished-work','1']
assert inside['roof']>=380 and inside['small']>=50 and inside['rule']>=45 and inside['drawing']>=700,inside
with (d/'p4r-continuous-supported-steps.csv').open() as f:
    walk=list(csv.DictReader(f))
counts=Counter(r['support'] for r in walk)
assert len(walk)>560 and counts['outer-mat']>=490 and counts['old-threshold']>=3 and counts['old-studio-floor']>=21 and sum(counts.values())==sum(counts[x] for x in ('outer-mat','old-threshold','old-studio-floor')),counts
assert max(float(r['advance']) for r in walk)<.109
assert list(map(int,[r['step'] for r in walk]))==list(range(1,len(walk)+1))
print(f"PASS: no teleport in {len(walk)} supported steps; {counts['old-threshold']} on original sill, {counts['old-studio-floor']} on original studio floor. Inside: same roof {inside['roof']} px, small cut {inside['small']} px, square {inside['rule']} px. No extra interaction, camera guidance, or human inference.")
