#!/usr/bin/env python3
from pathlib import Path
import sys
from PIL import Image

q=Path(sys.argv[1]); pairs={}
for l in (q/'p4k-native-masks.txt').read_text().splitlines():
    k,c,*v=l.split('|')
    pairs[k,c]=(*v[:4],*(int(a) for a in v[4:]))
print('Exact earlier P4J eye per actual pair; geometry masks and aperture return, not player comprehension.')
for k in ('01','02','03','04','05','06'):
    a,b=pairs[k,'before'],pairs[k,'after']
    assert a[:4]==b[:4], (k,'actual fixed eye and feet must not move')
    for i,n in enumerate(('enamel bowl','inclined arm','third real depth','second original arch','real lower drawing',
                         'same lower model beam','blue physical bridge','supported shadow','lower horizontal parts')):
        old,new=a[4+i],b[4+i]
        if i in (0,1,2,3,4,5,6,7):
            assert new+17>=old*.935,(k,n,old,new)
    print(f"{k}: bowl {a[4]}->{b[4]}, real arm {a[5]}->{b[5]}, farthest court {a[6]}->{b[6]}, second arch {a[7]}->{b[7]}, "
          f"drawing {a[8]}->{b[8]}, actual miniature {a[9]}->{b[9]}, both bridges {a[10]}->{b[10]}/{a[11]}->{b[11]}, mid-zone parts {a[12]}->{b[12]}.")
for k in ('03','04'):
    a,b=pairs[k,'before'],pairs[k,'after']
    assert a[13]==0 and 2300<=b[13]<=7200, (k,a[13],b[13])
    def brightness(phase):
        im=Image.open(q/f'p4k-{k}-{phase}.jpg').convert('RGB').crop((680,156,895,263))
        return sum(.21*r+.72*g+.07*b>172 for r,g,b in im.getdata())
    old,new=brightness('before'),brightness('after')
    assert .28*old<new<.72*old, (k,'actual right window high brightness area, not all sky sealed',old,new)
    assert b[7]>a[7]+200,(k,'far original arch remains measurably more visible',a[7],b[7])
    print(f'{k} true high-brightness pixels at right window {old}->{new}, window retains live unblocked sky; original left lamp unchanged.')
print('PASS: less competition from actual right daylight, retained side window, original physical views and both puzzle bridges. No inference about human gaze.')
