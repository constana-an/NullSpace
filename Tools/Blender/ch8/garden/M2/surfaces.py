"""Tileable technical material maps for Blender and URP. Run through Blender."""
import bpy, numpy as np, sys, struct, zlib
from pathlib import Path
out=Path(sys.argv[sys.argv.index('--')+2])/'art'
N=1024
y,x=np.mgrid[:N,:N].astype('f')/N
def png(path,data):
    a=(np.clip(data,0,1)*255+.5).astype(np.uint8)[::-1]
    def chunk(k,b):
        return struct.pack('>I',len(b))+k+b+struct.pack('>I',zlib.crc32(k+b))
    b=struct.pack('>IIBBBBB',N,N,8,6 if a.shape[2]==4 else 2,0,0,0)
    path.write_bytes(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',b)+chunk(b'IDAT',zlib.compress(b''.join(b'\0'+r.tobytes() for r in a),5))+chunk(b'IEND',b''))
def clip(x):return np.clip(x,0.,1.)
def mix(a,b,t):return a+(b-a)*t
def noise(w,h=None):
    h=h or w
    t=rng.uniform(-1,1,(h,w)).astype('f')
    i,j=(x*w).astype(int),(y*h).astype(int)
    u,v=x*w-i,y*h-j
    u=u*u*(3-2*u);v=v*v*(3-2*v)
    return mix(mix(t[j,i],t[j,(i+1)%w],u),mix(t[(j+1)%h,i],t[(j+1)%h,(i+1)%w],u),v)
def color(hex):return np.array(list(bytes.fromhex(hex)),dtype='f')/255
def ramps(c1,c2,t):return mix(color(c1),color(c2),clip(t)[:,:,None])
for index,name in enumerate(['stone','wall','timber','tile','bronze','paver','masonry','moss','leaf','pool']):
    rng=np.random.default_rng(826+index)
    n=sum(noise(4*2**j)*(.62**j) for j in range(8))*.54
    m=noise(18)*.58+noise(45)*.25+noise(133)*.17
    grain=rng.normal(0,.24,(N,N)).astype('f')
    wet=clip((n+.19*m+.04)*7)
    h=.23*n+.11*m+.03*grain
    sm=.41+.3*wet
    metal=0*x
    a=ramps('596661','a7aaa1',.48+.43*n+.22*m-.22*wet)
    if name in ('paver','masonry'):
        rows,cols=(8,4) if name=='paver' else (11,5)
        t=y*rows+.014*m
        iy=np.floor(t)
        s=x*cols+.5*(iy%2)+.007*m
        tint=rng.uniform(-.095,.095,(rows,cols))[iy.astype(int)%rows,np.floor(s).astype(int)%cols]
        d=np.minimum((.5-abs(s%1-.5))*N/cols,(.5-abs(t%1-.5))*N/rows)
        edge=clip((d-.85)/2.9)
        h+=.64*edge
        a=ramps('505a56','adb1a6',.57+.31*n+.13*m+tint-.26*wet)
        a*=.61+.42*edge[:,:,None]
        sm=(.32+wet*.47)*(.6+.4*edge)
    if name=='wall':
        stain=noise(83,6)*.05+noise(31,3)*.09
        a=ramps('aaa899','f7f3df',.76+.22*n+.13*m+stain)
        h*=.36;sm=.18+.04*m
    if name=='timber':
        t=2*np.pi*(y*73+n*.68+noise(6,62)*.45)
        lines=np.sin(t)*.17+np.sin(2*t)*.09+noise(3,222)*.29+noise(6,92)*.28
        a=ramps('2e1e19','9e5840',.48+.19*n+lines*.68)
        h=.09*lines+.02*n+.012*grain;sm=.39+.09*n+.1*lines
    if name=='tile':
        a=ramps('1d2b32','525e60',.35+.23*m+.33*n)
        sm=.47+.25*wet;h*=.53
    if name=='bronze':
        patina=clip((-n-.42*m-.14)*6)
        a=ramps('aa6c30','ecc579',.47+.32*m+.23*n)
        a=mix(a,ramps('31534a','639783',.4+m*.46),patina[:,:,None])
        sm=.67-.3*patina+.07*m;metal=.88-.75*patina;h=.018*grain+.083*patina
    if name=='moss':
        a=ramps('243d31','9aab66',.36+.37*n+.35*m);sm=.23+.15*wet
    if name=='leaf':
        a=ramps('4c7736','dbe678',.53+.24*n+.19*noise(9,110));sm=.48+.07*m;h*=.48
    if name=='pool':
        h=.32*noise(13,56)+.115*noise(18,137)+.35*n
        a=ramps('285458','548482',.4+.18*n+.1*m);sm=.82+.035*n
    a+=grain[:,:,None]*.026
    v=np.stack([np.roll(h,1,axis=i)-np.roll(h,-1,axis=i) for i in [1,0]]+[np.ones_like(x)*.77],axis=2)
    png(out/(name+'_BC.png'),a)
    png(out/(name+'_N.png'),v/np.linalg.norm(v,axis=2,keepdims=True)*.5+.5)
    png(out/(name+'_MS.png'),np.stack([metal,0*x,0*x,sm],axis=2))
    print('C8_MAPS',name,flush=True)
