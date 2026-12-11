"""Face-moulded walnut rail, turned stone balusters and their stair sockets."""

import math

from mathutils import Vector
import numpy as np


FINISH = ("AA7960",.015,.53,"HandrailWalnut",0)
NORMAL_STRENGTH = .27
HANDRAIL = (
    (-.034,-.080),(-.057,-.070),(-.065,-.055),(-.062,-.041),(-.073,-.024),
    (-.083,-.015),(-.086,.009),(-.077,.032),(-.058,.050),(-.034,.062),
    (0,.068),(.034,.062),(.058,.050),(.077,.032),(.086,.009),(.083,-.015),
    (.073,-.024),(.062,-.041),(.065,-.055),(.057,-.070),(.034,-.080)
)
PLINTH = ((-.108,-.021),(-.116,.024),(-.110,.074),(-.094,.090),(-.083,.114),
          (-.073,.137),(.073,.137),(.083,.114),(.094,.090),(.110,.074),
          (.116,.024),(.108,-.021))


def maps(write):
    size=1024
    v,u=np.mgrid[:size,:size]/size
    x,y=math.tau*u,math.tau*v
    rng=np.random.default_rng(192)
    seed=rng.standard_normal((size,size))
    freq=np.fft.fftfreq(size)
    ky,kx=np.meshgrid(freq,freq,indexing="ij")
    spectral=np.fft.fft2(seed)
    long=np.fft.ifft2(spectral*np.exp(-(30*kx*kx+4600*ky*ky))).real
    long=np.tanh(long/long.std()*.68)
    broad=np.fft.ifft2(spectral*np.exp(-(490*kx*kx+6700*ky*ky))).real
    broad=np.tanh(broad/broad.std()*.61)
    run=x+.094*np.sin(y+1.7*x)+.038*np.sin(3*y-x*2)
    open_grain=.53*np.sin(25*run+1.2*broad)+.22*np.sin(61*run+2.7*broad)+.25*long
    thin=np.sin(130*run+.27*np.sin(9*y+2*x))
    tone=.682+.045*broad+.033*open_grain+.006*thin+.005*seed
    color=np.dstack((tone*1.012,tone*.895,tone*.808))
    write("HandrailWalnut",color)
    relief=.068*thin+.20*open_grain+.041*seed
    du=(np.roll(relief,-1,axis=1)-np.roll(relief,1,axis=1))*.5
    dv=(np.roll(relief,-1,axis=0)-np.roll(relief,1,axis=0))*.5
    vec=np.dstack((-du,-dv,np.ones_like(du)))
    vec=vec/np.linalg.norm(vec,axis=2,keepdims=True)
    write("HandrailWalnut_N",vec*.5+.5)
    smoothness=.468+.039*broad+.019*open_grain
    write("HandrailWalnut_Mask",np.dstack((np.full_like(u,.015),np.ones_like(u),
                                        np.zeros_like(u),smoothness)))


def interpolated(rim):
    points=[Vector(p) for p in rim]
    result=[]
    for i,(a,b) in enumerate(zip(points,points[1:])):
        m=(b-points[i-1])*.5 if i else b-a
        n=(points[i+2]-a)*.5 if i+2<len(points) else b-a
        for step in range(6):
            t=step/6
            t2,t3=t*t,t*t*t
            p=a*(2*t3-3*t2+1)+m*(t3-2*t2+t)+b*(-2*t3+3*t2)+n*(t3-t2)
            p.z=min(b.z,max(a.z,p.z))
            result.append(p)
    return [*result,points[-1]]


def moulding(area, mesh, join_rings, authored, name, finish, axis, profile, rise,
             smooth=False):
    bm=mesh(area,name,finish)
    authored.add(bm)
    uv=bm.loops.layers.uv.verify()
    rings=[]
    lookup={}
    distances=[0]
    for a,b in zip(axis,axis[1:]):
        distances.append(distances[-1]+(b-a).length)
    for i,p in enumerate(axis):
        distance=distances[i]
        d=axis[min(i+1,len(axis)-1)]-axis[max(i-1,0)]
        side=Vector((d.y,-d.x,0)).normalized()
        ring=[]
        end_weight=max(0,1-(distances[-1]-distance)/.145)**2 if smooth else 0
        for j,(width,z) in enumerate(profile):
            rounded_width=width*(1-.32*end_weight)
            rounded_z=z*(1-.40*end_weight)-.030*end_weight
            point=p+side*rounded_width+Vector((0,0,rise+rounded_z))
            v=bm.verts.new(point)
            lookup[v]=(i,j,width,z,distance)
            ring.append(v)
        rings.append(ring)
    previous=set(bm.faces)
    join_rings(bm,rings,True)
    # The walnut pattern is thin across the profile and continuous along its length.
    index_end=len(profile)-1
    for face in bm.faces:
        if face in previous:
            continue
        cap=len(face.verts)!=4
        face.smooth=smooth and not cap
        at_seam={lookup[vert][1] for vert in face.verts}=={0,index_end}
        for loop in face.loops:
            _,j,width,z,t=lookup[loop.vert]
            if cap:
                loop[uv].uv=(.43+width*1.8,.38+z*1.6)
            elif smooth:
                across=1 if j==0 and at_seam else j/len(profile)
                loop[uv].uv=(.151+across*.47,.083+t*.37)
            else:
                across=1 if j==0 and at_seam else j/len(profile)
                loop[uv].uv=(.12+across*.63,.18+t*.71)


def rail(area, box, lathe, mesh, join_rings, authored, rim):
    axis=interpolated(rim)
    moulding(area,mesh,join_rings,authored,"StudioStairHandrail","HandrailWalnut",
             axis,HANDRAIL,1.026,smooth=True)
    moulding(area,mesh,join_rings,authored,"StudioStairStoneCurb","LandingLimestone",axis,PLINTH,0)

    for a,b in zip(rim,rim[1:]):
        count=max(1,math.ceil((b-a).length/.32))
        for i in range(count):
            p=a.lerp(b,(i+.5)/count)
            if (p-rim[0]).length < .23 or (p-rim[-1]).length < .19:
                continue
            x,y,z=p
            sides=16 if min((p-rim[0]).length,(p-rim[-1]).length) < .7 else 12
            lathe(area,"StudioStairSockets","LandingLimestone",x,y,[
                (z+.109,.078),(z+.128,.083),(z+.149,.081),(z+.169,.067),(z+.197,.059)],
                sides,smooth=True)
            lathe(area,"StudioStairBalusters","Ivory",x,y,
                [(z+.174,.054),(z+.208,.056),(z+.238,.044),(z+.272,.042),
                 (z+.319,.052),(z+.383,.074),(z+.455,.073),(z+.511,.058),
                 (z+.577,.049),(z+.639,.049),(z+.715,.057),(z+.763,.066),
                 (z+.786,.062),(z+.813,.046),(z+.879,.044),(z+.911,.051),
                 (z+.942,.065),(z+.968,.061)],sides,smooth=True)
    x,y,z=rim[-1]
    lathe(area,"StudioStairLandingPost","LandingLimestone",x,y,
          [(z+.121,.082),(z+.152,.087),(z+.194,.070),(z+.256,.056),
           (z+.765,.056),(z+.820,.067),(z+.884,.080),(z+.923,.068),
           (z+.961,.064),(z+.983,.052)],24,smooth=True)
    lathe(area,"StudioStairEndPostCollars","PatinatedTrim",x,y,
          [(z+.914,.072),(z+.925,.077),(z+.952,.078),(z+.971,.068)],20,smooth=True)
    box(area,"StudioStairLandingPostShoes","PatinatedTrim",(x,y,z+.151),
        (.168,.158,.051),bevel=.010)
