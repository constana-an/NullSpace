from pathlib import Path
import numpy as np,sys,struct,math
p=Path(sys.argv[-1]); blob=p.read_bytes()
version,n=struct.unpack_from('<ii',blob)
assert version==202014
offset=44+512*512
dt=np.dtype([('pos','<f4',(3,)),('rgb','u1',(3,)),('kind','u1'),('uv','<f4',(2,))])
data=np.frombuffer(blob,dtype=dt,count=n,offset=offset)
q=data['pos'].reshape(-1,4,3); labels=data['kind'][::4]
mx=q.max(axis=1);mn=q.min(axis=1)
ix=np.flatnonzero((mn[:,0]<-75)&(mx[:,0]>-230)&(mx[:,1]>-35)&(mx[:,2]>-42)&(mn[:,2]<130))
positions=q[ix]
tri=np.concatenate((positions[:,[0,1,2],:],positions[:,[0,2,3],:]),axis=0)
ids=np.tile(ix,2)
V=tri[:,0]; E1=tri[:,1]-V; E2=tri[:,2]-V

def ray(eye,dir):
    p=np.cross(dir,E2); h=np.einsum('ij,ij->i',E1,p)
    valid=np.abs(h)>1e-6
    scaled=np.zeros_like(h);scaled[valid]=1/h[valid]
    s=eye-V;u=np.einsum('ij,ij->i',s,p)*scaled
    vvec=np.cross(s,E1);v=np.einsum('j,ij->i',dir,vvec)*scaled
    t=np.einsum('ij,ij->i',E2,vvec)*scaled
    take=np.flatnonzero(valid&(u>=-1e-5)&(v>=-1e-5)&(u+v<=1.00002)&(t>.1))
    best=take[np.argsort(t[take])[:7]]
    return [(round(float(t[i]),1),int(labels[ids[i]]),tuple(np.round(eye+dir*t[i],1))) for i in best]
for tag,(x,y,z,a,b) in [
  ('08-natural-side',(-79,9.165,-23.13,285,6)),
  ('09-beyond',(-79,9.165,-23.13,306,6)),
  ('14-back-high',(-81.21,12.165,-33.15,332,4)),
]:
 eye=np.array([x,y,z]);a,b=map(math.radians,[a,b]);N=math.tan(math.radians(75/2))
 f=np.array([math.sin(a)*math.cos(b),math.sin(b),math.cos(a)*math.cos(b)])
 u=np.array([-math.sin(a)*math.sin(b),math.cos(b),-math.cos(a)*math.sin(b)])
 h=np.array([math.cos(a),0,-math.sin(a)])
 for hbox in [690,820,900,970,1030,1110,1180,1250]:
    for vbox in [274,342,413]:
        direction=f+(hbox-640)/360*N*h + (360-vbox)/360*N*u
        print(tag,hbox,vbox,ray(eye,direction/np.linalg.norm(direction))[:4])
print('counts',n,version)
