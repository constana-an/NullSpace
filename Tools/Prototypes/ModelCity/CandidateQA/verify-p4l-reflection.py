from pathlib import Path
import sys,re

q=Path(sys.argv[1]);s=(q/'p4l-reflection.txt').read_text()
print(s,end='')
rows={l.split('|')[0]:l for l in s.splitlines() if l}
assert set(rows)=={'early','mid','late'}
proof={}
for k,l in rows.items():
    n=tuple(map(int,re.search(r'actual reflected lamp (\d+)/(\d+)\|old actual table beam (\d+)/(\d+)',l).groups()))
    assert 'upper aperture True' in l and 'original lower ray True/True' in l,l
    assert abs(float(l.split('|')[3])-1.0)<.06 and int(re.search(r'upper renders (\d+)',l).group(1))>=2,l
    assert n[1]>=1100 and n[3]>=2400,('visible actual mirror stock on native optic',n,l)
    proof[k]=n
assert proof['early'][0]<35,'it should arrive as the player walks, not be a projection always facing them'
for k,v in [('mid',140),('late',380)]:
    n=proof[k]
    assert n[0]>=v and n[2]>=65,('actual reflected lamp, and the still working original lower beam',k,n)
assert proof['late'][0]>proof['mid'][0]*1.35
print('PASS: while walking facing the same ordinary direction (1 degree yaw), the exact Q06 lamp becomes visibly reflected at two reachable eyes while the original lower real blue beam remains available. The earliest geometric hit is not yet a visible lamp. No inference about what a person notices.')
