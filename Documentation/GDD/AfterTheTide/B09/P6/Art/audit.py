"""Compare the fixed cameras and check the sound stems and mirror quality passes."""
from pathlib import Path
import sys,csv,math,wave,re,hashlib
import numpy as np
from PIL import Image
base=Path(sys.argv[1])
rows=list(csv.DictReader((base/'Views/Cameras.csv').open()))
assert len(rows)==34
def frame(name):
 im=Image.open(base/'Views'/(name+'.jpg'))
 assert im.size==(1440,810)
 return np.asarray(im,dtype=np.float32)
for row in rows:
 image=frame(row['image'])
 assert image.std()>6, row
 assert not ((image[:,:,0]>240)&(image[:,:,1]<26)&(image[:,:,2]>228)).mean()>.001
print("PASS 34 stills at 1440 x 810")
survey=list(csv.DictReader(Path(sys.argv[2]).open(encoding='utf-8-sig')))
for row in rows:
 k=row['image']
 if k.startswith('V'):
  ref=next(o for o in survey if o['机位']==k)
  xyz=list(map(float,ref['相机坐标与视场角'].split(' / ')[:3]))
  d=max(abs(float(row[c])-a) for a,c in zip(xyz,'xyz'))
  assert d<.003 and row['fov']=='75'
  print(k,'max axis delta in metres',round(d,4))
assert [r['detail'] for r in rows if r['image'].startswith('12-')]==['0','1','2']
assert [r['ropes'] for r in rows[:3]]==['False','False','True']
images=[frame('12-Reflection'+str(i))[418:618,164:1260] for i in [0,1,2]]
for j in (0,1):
 print('Mirror band',j,'vs 2: mean abs delta',round(float(abs(images[j]-images[2]).mean()),4))
 assert 0<abs(images[j]-images[2]).mean()<40
for clip in sorted((base/'Sound').glob('*.wav')):
 with wave.open(str(clip),'rb') as f:
  assert f.getnchannels()==1 and f.getframerate()==24000
  x=np.frombuffer(f.readframes(f.getnframes()),dtype='<i2')
  assert 4000<max(abs(x))<32760
  print(clip.stem,len(x)/24000,'s','peak',round(max(abs(x))/32768,2))
assert len(list((base/'Sound').glob('*.wav')))==8
print("PASS eight sound stems")
