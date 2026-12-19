from pathlib import Path
from PIL import Image,ImageChops
import statistics,sys
q=Path(sys.argv[1])
def load(name):
 d={}
 for ln in (q/name).read_text().splitlines():
  tag,i,*v=ln.split('|');assert (tag,i) not in d
  d[(tag,i)]=v
 return d
o=load('p4o-opening.txt');s=load('p4o-shadow.txt')
assert len(o)==9 and len(s)==24
for tag in ('entry-default','entry-original','approach'):
 old,new,light=(o[tag,i] for i in '012')
 assert old[:-1]==new[:-1]==light[:-1],(tag,old,new,light)
 assert int(new[-1])==(0 if tag=='approach' else int(light[-1]))
 assert (int(new[-1])==0) if tag=='approach' else (int(new[-1])>23000)
 print(f'PASS: same actual opening eye and identical real bench, blue lamp, latch, repaired sash, paper and court geometry masks at {tag}; opal upper pixels {new[-1]}')
opening=[Image.open(q/f'p4o-opening-entry-original-{i}.jpg').convert('RGB') for i in range(3)]
d=ImageChops.difference(opening[0],opening[1]); changed=[j for j,r in enumerate(d.getdata()) if max(r)>=10 and 290<=j%900<=750 and 60<=j//900<=235]
assert len(changed)>23000
def summary(im):
 p=list(im.getdata());samples=[p[j] for j in changed]
 return (statistics.mean(.3*r+.6*g+.1*b for r,g,b in samples),statistics.mean(max(v)-min(v) for v in samples))
before,after,wide=map(summary,opening)
assert after[0]<before[0]-18 and after[1]<before[1]*.48 and wide[0]>after[0]+7,(before,after,wide)
print(f'PASS: at the genuine original eye, {len(changed)} changed pixels in the upper aperture zone averaged luma {before[0]:.2f}->{after[0]:.2f} / 255, channel range {before[1]:.2f}->{after[1]:.2f}; lighter trial averaged {wide[0]:.2f}. This is raster evidence, not gaze.')
assert (q/'p4o-opening-approach-0.jpg').read_bytes()==(q/'p4o-opening-approach-1.jpg').read_bytes()
def n(x):return int(x.split('/')[0])
def mean(x):return float(x.split('/')[1])
for tag in sorted({t for t,i in s}):
 old,new,light=(s[tag,i] for i in '012')
 assert old[:10]==new[:10]==light[:10] and old[-1]==new[-1]==light[-1],(tag,old,new)
 active,turn,lower,floor,cross=new[5:10]
 i=int(tag[:2])
 assert floor==active==str(i>=4) and turn==str(i==3) and lower==str(i<=4),[i,active,turn,lower,floor,cross]
 if i<=4:
  assert n(new[10])>=1500 and n(new[11])>=2000,(tag,new[10:12])
  assert n(new[10])*mean(new[10])<n(old[10])*mean(old[10])*.85 and n(new[11])*mean(new[11])<n(old[11])*mean(old[11])*.85,(tag,'new shadow lower optical density')
 else:assert new[10:12]==['0/0.000']*2
 if i>=4:
  assert n(new[12])>=int(.85*n(old[12])) and n(new[12])>n(light[12]),(tag,old[12],new[12],light[12])
  assert mean(new[12])>=mean(light[12])+2,(tag,new[12],light[12])
 else:assert new[12]=='0/0.000' and new[13]=='0'
 print(f'PASS: {tag} | same eye, mechanics and original collision | support {floor}, lower print {lower}, actual dark contributions {new[10]} + {new[11]}, walking surface {new[12]}')
assert 'one original enter after 0.180s' in (q/'p4e-entry-register.txt').read_text()
assert 'same folding-square mesh and materials, 50:1' in (q/'p3h-scale-native.txt').read_text()
assert '1.172 m; no support' in (q/'p4d-actual-shadow-states.txt').read_text()
assert 'same-body ramp seam' in (q/'p3l-pair-native.txt').read_text()
print('PASS: REAL P4O opening and Q06; actual first-person and support transitions only. No evidence about a new human player.')
