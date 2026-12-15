"""Summarise actual route samples. The soundtrack is a preview mix of the shipped sound sources."""
import wave, csv, sys, math
from pathlib import Path
import numpy as np
path=Path(sys.argv[1]); base=Path(sys.argv[2])
fps=20;hz=24000
with (path/'Cameras.csv').open() as f:rows=list(csv.DictReader(f))
assert rows and all((path/(r['image']+'.jpg')).exists() for r in rows)
assert all(r['image']==f'run{i:04d}' for i,r in enumerate(rows))
def read(name):
 with wave.open(str(base/'Sound'/(name+'.wav')),'rb') as f:
  assert f.getframerate()==hz and f.getnchannels()==1
  return np.frombuffer(f.readframes(f.getnframes()),dtype='<i2')/32768
segments={}
for n,r in enumerate(rows):segments.setdefault(r['section'],[]).append(n)
assert all(id in segments for id in ('Ladder','Lift','Port','Bay','Canal','Loop','Tower','Link','Pools','Laundry'))
assert any(abs(float(r['roll']))>12 for r in rows if r['section']=='Bay')
assert any(r['ropes']=='True' for r in rows if r['section']=='Canal')
size=len(rows)*hz//fps
out=np.zeros(size)
with (base/'QA'/'Tour.csv').open('w',encoding='utf-8-sig') as outcsv:
 w=csv.writer(outcsv);w.writerow(['区段','开始秒','结束秒','源起点帧','源终点帧','样本数'])
 for section,seq in segments.items():
  w.writerow([section,round(seq[0]/fps,2),round((seq[-1]+1)/fps,2),rows[seq[0]]['tick'],rows[seq[-1]]['tick'],len(seq)])
  print(section,seq[0],seq[-1])
  a=seq[0]*hz//fps;b=(seq[-1]+1)*hz//fps
  bed={'Canal':'Linen','Port':'Vault','Bay':'Quay','Lift':'Breeze','Laundry':'Linen','Pools':'Quay','Ladder':'Quay','Link':'Quay'}.get(section,'Breeze')
  i=max(0,a-hz//4);j=min(b+hz//4,size)
  t=np.arange(i,j)
  env=np.clip(np.minimum((t-a)/hz*2+.5,(b-t)/hz*2+.5),0,1)
  out[i:j]+=.43*env*np.resize(read(bed),j-i)
  if section in ('Port','Laundry','Lift','Canal'):
   sample=read('Drop' if section in ('Port','Laundry') else 'Latch')
   i=min(size-1,a+int((b-a)*(.62 if section=='Canal' else .21)))
   j=min(i+len(sample),size);out[i:j]+=.48*sample[:j-i]
out+=.096*np.resize(read('Quay'),len(out))
out*=np.clip(np.minimum(np.arange(size),np.arange(size)[::-1])/hz*4,0,1)
with wave.open(str(path/'preview.wav'),'wb') as f:
 f.setparams((1,2,hz,len(out),'NONE','NONE'))
 f.writeframes((30000*out.clip(-1,1)).astype('<i2').tobytes())
print('frames',len(rows),'seconds',len(rows)/fps)
