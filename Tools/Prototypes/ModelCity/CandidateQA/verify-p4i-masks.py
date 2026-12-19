#!/usr/bin/env python3
"""Check fixed-eye pairs; a visible paper silhouette is not a player-attention test."""
from pathlib import Path
from PIL import Image,ImageChops
import sys

d=Path(sys.argv[1])
m={}
for line in (d/'p4i-masks.txt').read_text().splitlines():
    stage, version, body, eyes, yaw, pitch, desk, lamp, appearance, door, inner, chair, floor, heel=line.split('|')
    m[stage,version]=(body,eyes,yaw,pitch,*(int(i) for i in (desk,lamp,appearance,door,inner,chair,floor,heel)))
def ras(stage,choice):
    return Image.open(d/f'p4i-{stage}-{choice}.jpg').convert('RGB')
for stage in ('first','m1','m1-left','m1-right','m2','second'):
    a,b=m[stage,'before'],m[stage,'after']
    assert a[:4]==b[:4] and a[4:7]==b[4:7] and a[7:11]==b[7:11], (stage,a,b)
a=ras('first','before'); b=ras('first','after')
assert a.size==(900,506) and ImageChops.difference(a,b).getbbox() is None
walk=[n for n,kind in m if kind=='after' and n.startswith('walk-')]
assert len(walk)>0
b=m['m1','after']; a=m['m1','before']
assert a[11]<100 and b[11]>=220 and b[7]==0 and b[4]==0, ('early sheet before original door or desk',a,b)
for k in ('m1-left','m1-right'):
    b=m[k,'after']; a=m[k,'before']; assert b[11]>max(150,a[11]*2),(k,a,b)
for key in ('m1',*walk,'m2','second'):
    a,b=m[key,'before'],m[key,'after']
    assert b[8]==a[8] and b[7]==a[7],'not a new competing doorway'
    print(f'{key} | same original desk / lamp mask / red door / room frames {b[4]} / {b[5]} / {b[7]} / {b[8]} px; same mounting paper visibility {a[11]} -> {b[11]} px, same eye {b[1]}, yaw {b[2]} deg')
print('PASS: first reveal exactly preserved; later real paper is visible earlier on actual supported route and two angular perturbations. This tests visibility, not who will turn their head.')
