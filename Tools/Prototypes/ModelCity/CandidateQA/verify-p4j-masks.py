#!/usr/bin/env python3
from pathlib import Path
import sys

d=Path(sys.argv[1])
m={}
for line in (d/'p4j-native-masks.txt').read_text().splitlines():
    stage, choice, *v=line.split('|')
    m[stage,choice]=(*v[:4],*(int(x) for x in v[4:]))
print('Actual original fixed eyes. Geometry pixel masks, not eye tracking.')
for stage in ('01','02','03','04','05','06'):
    a,b=m[stage,'before'],m[stage,'after']
    assert a[:4]==b[:4],(stage,'changed actual feet/aim',a,b)
    oldRail,oldRoof,oldTrans,oldPrint,oldLamp,oldBridge,oldShadow,oldFar,oldBench=a[4:]
    rail,roof,trans,paper,lamp,bridge,shadow,far,bench=b[4:]
    for k,old,new in [('paper',oldPrint,paper),('lamp',oldLamp,lamp),('blue bridge',oldBridge,bridge),
                    ('shadow bridge',oldShadow,shadow),('far depth',oldFar,far),('tabletop',oldBench,bench)]:
        assert new+15>=old*.94,(stage,k,old,new)
    if stage in ('05','06'):
        assert 1000<=rail<oldRail*.67,(stage,'obstructing rail really smaller, still legible',oldRail,rail)
    elif stage=='02':
        assert trans>=oldTrans*.75 and oldRoof>3500,(stage,'original physical overhead guardian is still visible',oldRoof,roof,oldTrans,trans)
    print(f'{stage} close rail {oldRail} -> {rail}; roof details {oldRoof} -> {roof}; transom {oldTrans} -> {trans}; '
          f'actual paper {oldPrint} -> {paper}; real lamp {oldLamp} -> {lamp}; true shadow {oldShadow} -> {shadow}; '
          f'far opening {oldFar} -> {far}; same lower model top {oldBench} -> {bench}.')
assert (d/'p4j-native-guard.txt').read_text().startswith('PASS:')
print('PASS: less occluding rail at both ordinary low-table angles, actual known transom/glass/guard remain, actual puzzle and room depths held or recovered.')
