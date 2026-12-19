#!/usr/bin/env python3
from pathlib import Path
import sys
q=Path(sys.argv[1]); d={}
for line in (q/'p4m-opening-masks.txt').read_text().splitlines():
 stage,phase,*v=line.split('|');d[stage,phase]=(v[:4],tuple(map(int,v[4:])))
for name in ('entry-default','entry-original','approach'):
 a,old=d[name,'before']; b,now=d[name,'after']
 assert a==b,(name,'unchanged naturally supported first person')
 assert now[1:4]==old[1:4],(name,'unchanged actual lamp, rule and old first latch appearance',old,now)
 assert 0<old[0] and now[0]>=old[0]*.54 and now[5]>=old[5]*.98,(name,'the original actual table must still be visibly there',old,now)
 assert now[4]>=650 and now[0]+now[4]>=old[0]*1.22,(name,'actual work on the same visible table, no replaced tabletop',old,now)
 print(f'{name} same actual first-person feet/eye {a}; original desk timber {old[0]}->{now[0]}, physical page {now[4]}, real feet {old[5]}->{now[5]}, original lamp {now[1]}, original ruler {now[2]}, real old latch {now[3]}.')
assert d['entry-default','after'][0]==d['entry-original','after'][0]
assert 'one original enter after 0.180s' in (q/'p4e-entry-register.txt').read_text()
print('PASS: original default spawn matches original forward sight. The bench has a large real visible working patch from natural available viewing and real floor sequence; actual single original E and visible same 50:1 scale tool retained. No result here measures a human fixation.')
