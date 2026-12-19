from pathlib import Path
import sys
p=Path(sys.argv[1])
def rows(n):
 q={}
 for line in (p/n).read_text().splitlines():
  k,i,*v=line.split('|');assert (k,i) not in q
  q[k,i]=v
 return q
a=rows('p4q-opening.txt');c=rows('p4q-q06.txt')
assert len(a)==15 and len(c)==8
for k in sorted({t for t,i in a}):
 x,y,z=(a[k,i] for i in '012')
 assert x[:5]==y[:5]==z[:5]
 assert x[8:11]==y[8:11]==z[8:11],(k,'ruler/latch/lamp always original',x,y,z)
 assert y[6]=='0' and int(y[11])>=int(float(x[11])*.82),[k,x,y]
 if k=='at-the-real-first-door':
  assert int(y[9])>=17500 and int(y[5])==0
 elif k=='approach':
  assert int(y[5])>=2480 and int(y[7])>=925 and int(z[6])>=270
 else:
  assert int(y[5])>=260 and int(y[5])+int(y[7])>=2.8*float(x[7]) and int(z[6])>=24
  if k=='real-return-after-Q01':assert y[4]=='2'
 print(f'PASS: {k} original actual foot/eye; open section {y[5]} px, original little model {y[7]} px, rejected temporary lid {z[6]} px; original ruler/latch/lamp {y[8:11]}.')
centers=[]
def parts(x):return tuple(map(int,x.split('/')))
for k in sorted({t for t,i in c}):
 x,y=(c[k,i] for i in '01')
 assert x[:9]==y[:9] and x[9]=='0/0',(k,'unchanged eyes/feet/optics/mechanics',x,y)
 if k.startswith('near'):assert y[5:7]==['False','True'] and int(y[7])>5100 and parts(y[10])[0]>=6500
 else:
  assert y[5:7]==['True','False'] and int(y[8])>16500
  if k.startswith('far-center'):
   u,v=parts(y[9]);assert v>=1400 and u>=1200 and u/v>.85,(k,y[9])
   centers.append(y[:2])
 if k=='far-center-look-level':assert int(y[7])>=8500 and parts(y[9])[0]>=1500
 print(f'PASS: {k} at {y[0]}, initial original whole lamp face {y[7]} px and bridge geometry {y[8]} px; new paper reacts to only old lamp {y[9]}.')
assert centers[0]==centers[1]
assert abs(float(centers[0][0].split(',')[0].lstrip('('))-109)<.045
assert 'one original enter after 0.180s' in (p/'p4e-entry-register.txt').read_text()
assert 'same folding-square mesh and materials, 50:1' in (p/'p3h-scale-native.txt').read_text()
assert '1.172 m; no support' in (p/'p4d-actual-shadow-states.txt').read_text()
print('PASS: P4Q real first-person worktable and centerline shared light causal evidence; automated scene results only.')
