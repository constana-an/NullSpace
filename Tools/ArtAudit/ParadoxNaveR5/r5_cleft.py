"""Shape only the near opaque rock render mesh. Leave every building and gameplay asset unchanged."""
from pathlib import Path
import numpy as np,sys,struct
f=Path(sys.argv[-2]);out=Path(sys.argv[-1]);base=f.read_bytes()
version,n=struct.unpack_from('<ii',base); assert version==202014
offset=44+512*512
dtype=np.dtype([('p','<f4',(3,)),('c','u1',(3,)),('kind','u1'),('uv','<f4',(2,))])
src=np.frombuffer(base,dtype=dtype,count=n,offset=offset)
x,y,z=src['p'].T;k=src['kind'];c=src['c']
def s(u):
    t=np.clip(u,0,1)
    return t*t*(3-2*t)
# This is the near escarpment between the player and the existing upright town.
# Protection is by region, shader role, and exact byte equality outside positions.
rock=(k==14)
plant=(k==15)|(k==5)
trunk=(k==8)&(c[:,0]>c[:,1])&(c[:,1]>c[:,2])&(c[:,0]<100)&(y>11)
gate=rock|plant|trunk
for key,xc,zc,sx,sz,depth in [
    ('CleftA',-95.3,-8.4,13.8,15.8,8.1),
    ('CleftB',-96.7,-7.5,17.8,20.0,11.7),
]:
    r=np.sqrt(((x-xc)/sx)**2+((z-zc)/sz)**2)
    fade=s((1.04-r)/.57)
    crest=s((y+2.1)/11.2)
    dy=(depth*fade*crest*gate).astype('f4')
    blob=bytearray(base)
    a=np.frombuffer(blob,dtype=dtype,count=n,offset=offset)
    a['p'][:,1]-=dy
    active=dy>.00005
    assert 850<active.sum()<42000 and dy.max()<=depth+1e-5
    assert np.array_equal(a['p'][:,[0,2]],src['p'][:,[0,2]])
    assert all(np.array_equal(a[f],src[f]) for f in ('kind','c','uv'))
    assert np.all(a['p'][k==0]==src['p'][k==0])
    kbits={int(t):int((k[active]==t).sum()) for t in np.unique(k[active])}
    print(key,'moved',int(active.sum()),'kind counts',kbits,'vertical max',round(float(dy.max()),3),
      'original xy bounds',[(float(v[active].min()),float(v[active].max())) for v in (x,z)],'byte count',len(blob))
    (out/(key+'.bytes')).write_bytes(blob)
