import sys,csv
from pathlib import Path
from PIL import Image
import numpy as np
root=Path(sys.argv[1])
def frame(name):return np.asarray(Image.open(root/(name+'.jpg')),dtype='int16')
def metrics(seq):
 for name,x,y,right,bottom in [('Cape',243,165,550,512),('Cup',135,637,296,751),('Sea',771,273,1170,714)]:
  a=seq[:,y:bottom,x:right]
  d=np.abs(a-a[0]);print(name,'maximum channel delta',d.max(),'maximum mean absolute difference',round(d.mean(axis=(1,2,3)).max(),3))
  if name=='Sea':assert d.mean(axis=(1,2,3)).max()>20
  else:assert d.max()<=3
metrics(np.stack([frame('Rotation-%02d'%i) for i in range(21)]))
print('21 angles OK')
if len(sys.argv)>2:
 rows=list(csv.DictReader(open(sys.argv[2])))
 turn=[r for r in rows if 0<float(r['angle'])<90]
 assert turn and any(r['key']=='E' for r in rows) and float(rows[-1]['x'])>-190.2
 assert all(r['blocked']=='True' and r['deck']=='False' for r in turn)
 assert all(r['falls']=='0' for r in rows)
 print('Input OK',len(rows),'frames, turn',turn[0]['frame'],'to',turn[-1]['frame'],'and no falls')
