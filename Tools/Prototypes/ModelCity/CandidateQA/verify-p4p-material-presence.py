from pathlib import Path
import sys
q=Path(sys.argv[1])
def maprows(name):
 d={}
 for line in (q/name).read_text().splitlines():
  t,v,*items=line.split('|')
  assert (t,v) not in d
  d[t,v]=items
 return d
a=maprows('p4p-studio.txt');b=maprows('p4p-q06.txt')
assert len(a)==10 and len(b)==12
for t in ('entry-default','entry-original','approach','at-the-real-first-door','real-return-after-Q01'):
 x,y=(a[t,k] for k in '01')
 assert x[:5]==y[:5] and x[7]==y[7] and x[9]==y[9] and x[12]==y[12],(t,x,y)
 assert int(x[5])==0 and int(y[6])==0 and abs(int(x[8])-int(y[8]))<=135 and abs(int(x[10])-int(y[10]))<=30
 if t=='at-the-real-first-door':
  assert int(y[5])==0 and int(y[11])>=10000 and int(y[7])>=17000
  print(f'PASS: at the same original door and eye the real inner ply is visible {y[11]}px; brass action exactly {y[7]}px.')
 else:
  assert int(y[5])>=int(1.5*int(x[6]))
  if t=='approach':assert int(y[5])>=1050 and int(y[9])>=1750
  else:assert int(y[5])>=96
  if t=='real-return-after-Q01':assert y[4]=='2'
  print(f'PASS: {t} at actual original foot, eye and progress {y[4]} | old capped roof {x[6]} px, unfinished structure {y[5]} px, real folding square unchanged {y[9]} px.')
for t in sorted({t for t,i in b}):
 x,y=(b[t,k] for k in '01')
 assert x[:9]==y[:9] and x[12]==y[12],(t,x,y)
 assert int(y[9])>=7200,(t,'actual tracing fold in frame',y)
 if t.startswith('near'):
  assert y[5:7]==['False','True'],(t,'cannot stand on lower print before the original pins')
 else:assert y[5:7]==['True','False'] and int(y[12])>16000
 if t in ('near-bank-lamp-and-paper-ordinary-look','far-bank-same-side-step-looking-across-light'):
  assert int(y[7])>420 and int(y[8])>5100 and int(y[13].split('/')[0])>750,(t,y[7],y[8],y[13])
  assert int(x[13].split('/')[0])==0
 elif t=='far-bank-legal-side-step-to-the-fold':
  assert int(y[13].split('/')[0])>1000
 print(f'PASS: {t} | same physical original opal pixels {y[8]}, same original bridge mask {y[12]}; real folded paper {y[9]}px; turning off only original spotlight changes its paper pixels {y[13]}.')
p=q/'p4p-q06-lamp-ray.txt';assert p.read_text().count('|40.000|')==6
assert 'one original enter after 0.180s' in (q/'p4e-entry-register.txt').read_text()
assert 'same folding-square mesh and materials, 50:1' in (q/'p3h-scale-native.txt').read_text()
assert '1.172 m; no support' in (q/'p4d-actual-shadow-states.txt').read_text()
assert 'same-body ramp seam' in (q/'p3l-pair-native.txt').read_text()
print('PASS: P4P unforced playable opening / first recovery / actual Q06 on both sides. Only the physical old lamp makes the measured contribution; not tested with a human.')
