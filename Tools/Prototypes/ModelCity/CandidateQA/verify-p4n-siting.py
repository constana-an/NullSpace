from pathlib import Path
import sys
q=Path(sys.argv[1]); m={}
for line in (q/'p4n-native-masks.txt').read_text().splitlines():
 place,trial,*v=line.split('|')
 assert (place,trial) not in m
 m[(place,trial)]=(v[:4],list(map(int,v[4:])))
assert len(m)==12
for place in ('entry-default','entry-original','approach'):
 (home,a),(here,b),(other,c),(failed,d)=[m[(place,i)] for i in ('0','1','2','3')]
 assert home==here==other==failed,(place,'camera/feet changed')
 assert a[3:5]==b[3:5]==c[3:5]==d[3:5],(place,'original repaired pane and latch must stay visible',a,b,c,d)
 assert b[0]>=1.35*a[0] and b[1]>=.95*a[1] and b[2]>=1.3*a[2] and b[5]>=.86*a[5],(place,'worktop and original square gain distinct visible area while protecting practical cues',a,b,c)
 if place=='approach':assert b[2]>=1550 and b[5]>=13000 and b[0]>=20000
 else:assert b[0]+b[5]>=1.14*(a[0]+a[5]) and b[2]>c[2] and b[5]>c[5],(place,'counter-side rotation foreshortens foreground')
 print(f'{place}: same actual feet, yaw and pitch | bench {a[0]} -> {b[0]} pixels | lamp {a[1]} -> {b[1]} | same square {a[2]} -> {b[2]} | real sheet {a[5]} -> {b[5]} | actual repaired sash / latch exact {b[3:5]}')
assert m['entry-default','1'][0]==m['entry-original','1'][0]
e=(q/'p4e-entry-register.txt').read_text()
assert 'one original enter after 0.180s' in e and 'same folding-square mesh and materials, 50:1' in (q/'p3h-scale-native.txt').read_text()
print('PASS: actual default and approach with no camera/route substitution, original E once and physical 50x folding square. Scene pixel masks describe legibility, not observed human gaze.')
