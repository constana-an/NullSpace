#!/usr/bin/env python3
"""A real shell may be only a few pixels at 12mm; the carriage is not the shell."""
from pathlib import Path
import sys
from ast import literal_eval
from itertools import permutations
from PIL import Image,ImageChops
q=Path(sys.argv[1])
def table(name,fields):
    p=q/name
    return {s[0]:dict(zip(fields.split(),s[1:])) for s in (r.split('|') for r in p.read_text().splitlines())}
def img(name,z):
    return Image.open(q/f'p4t-{name}-{z}.jpg').convert('RGB')
d=table('p4t-cargo.txt','body eye scale old shell cut carriage room shelf moving shutter view')
for k,s,slot,lock in (
    ('source-before-original-feed',.6,0,True),('received-original-full-before-mount',.6,1,True),
    ('same-shell-full-and-seated',.6,2,False),('true-12mm-under-old-guide',.012,0,True)):
    a=d[k]
    assert abs(float(a['scale'])-s)<1e-5 and int(a['shelf'])==slot and (a['shutter']=='True')==lock,(k,a)
    if s==.6:
        assert int(a['shell'])>0 and int(a['cut'])>=24,(k,a)
    else:
        v=literal_eval(a['view'])
        assert .15<v[0]<.85 and .10<v[1]<.90 and v[2]>0 and int(a['carriage'])>=180,(k,a)
        print("PASS: at 12 mm the real centered carrier is visible; do not infer a human resolved the miniature.")
    print(f'PASS: {k}; one actual {s:.3f} m shell, raster {a["shell"]} px; original state/door {a["shelf"]}/{a["shutter"]}.')
a=d['moving-same-shell-while-shrinking']
assert .03<float(a['scale'])<.59 and int(a['carriage'])>120 and int(a['shell'])>900 and a['moving']=='True',a
for k in ('interior-on-actual-floor','interior-from-offset'):
    a=d[k]
    assert min(int(a['room']),int(a['shelf'])*300)>=600 and literal_eval(a['body'])[0]>151.45 and a['shutter']=='False',(k,a)
    print(f'PASS: {k}, visible real-scale same registration {a["room"]} px; real corridor feet remain in R09.')
v=table('p4t-exhibit-states.txt','installed live owned hand paired exit shutter')
assert all(r['installed']==r['live'] for r in v.values())
for p,order in enumerate(permutations((0,1,2))):
    mask=0
    for i in order:
        mask|=1<<i
        a=v[f'order-{p}-seat-{i}']
        assert int(a['installed'])==mask and a['paired']=='False' and a['shutter']=='True',(p,i,a)
for k in ('none-installed-at-original-entry','wrong-template-returned-before-any-install'):
    assert v[k]['installed']=='0' and v[k]['live']=='0' and v[k]['hand']=='0' and v[k]['shutter']=='True'
assert v['same-three-during-ordinary-approach']['paired']=='False' and v['explicit-CONNECT-only']['paired']=='True' and v['explicit-CONNECT-only']['exit']=='False'
assert v['after-physical-original-threshold']['exit']=='True'
print('PASS: six original installation orders; absent/wrong piece never appears; only real Connect then normal traversal advances the chapter.')
s=table('p4t-exhibit-sources.txt','body eye anchor visible')
assert [int(s[str(i)]['anchor']) for i in range(3)]==[11,4,6]
assert min(int(s[str(i)]['visible']) for i in range(3))>80
u=table('p4t-exhibit-eyes.txt','body eye yaw pitch stair bridge frame joint installed paired shutter')
a,b=(u[k] for k in ('ordinary-centre-before-CONNECT','offset-before-CONNECT'))
assert abs(literal_eval(a['body'])[2]-literal_eval(b['body'])[2])>=.24
for k,w in u.items():
    assert w['installed']=='7' and w['paired']=='False' and w['shutter']=='True'
    assert min(int(w[m]) for m in ('stair','bridge','frame'))>130 and int(w['joint'])>=3500, (k,w)
    assert ImageChops.difference(img('exhibit-'+k,0),img('exhibit-'+k,1)).getbbox()
    print(f'PASS: {k} same physical far landing, three original source cuts {w["stair"]}/{w["bridge"]}/{w["frame"]} px together on one rebate before the old gate opens.')
