"""Full stair lightwell and upper loggia, indexed to the existing west wall."""
from pathlib import Path
from mathutils import Vector
import math,sys
sys.path.insert(0,str(Path.cwd()/'Tools/Blender/ParadoxSanctuary'))
from north_gallery import loft,export,kit,TRIM,STONE,WORN,BASALT,SHADE,COPPER,BRASS,IRON

raw=kit.finish
def fit(v,r,role):
    step=len(kit.coords);raw(v,r,role);uv=kit.coords[step:]
    lo=min(u-role*4 for u,w in uv);hi=max(u-role*4 for u,w in uv)
    if lo<.035 or hi>3.96:
        for i,(u,w) in enumerate(uv,step):kit.coords[i]=(role*4+.074+3.84*(u-role*4-lo)/max(hi-lo,.01),w)
kit.finish=fit
def datum(x,y,z):return (-x,-z,y)
def solid(rings,role=STONE,b=.03):
    loft([[datum(*v) for v in ring] for ring in rings],role,b)
def cube(x,X,y,Y,z,Z,role=STONE,b=.025):
    if min(X-x,Y-y,Z-z)<=2*b:b=max(.001,min(X-x,Y-y,Z-z)*.19)
    solid([[(a,c,d) for c,d in ((y,z),(Y,z),(Y,Z),(y,Z))] for a in (x,X)],role,b)
def line(a,b,th,depth,role,bevel=.012):
    A,B=Vector(a),Vector(b);n=(B-A).normalized()
    l=n.orthogonal().normalized()*th/2;q=n.cross(l).normalized()*depth/2
    solid([[(p+l*u+q*v)[:] for u,v in ((-1,-1),(1,-1),(1,1),(-1,1))] for p in (A,B)],role,bevel)
X0,X1=-13.004,-11.541
Z0,Z1=-46.68,-36.49
Y0,Y1=12.91,19.799

def coursed(x,X,a,b,c,d,anchor=0):
    if b-a<.025 or d-c<.015:return
    y=a;i=0
    while y<b-.018:
        hp=min(b,y+.46+(i%3)*.086)
        z=c;j=0
        while z<d-.028:
            size=1.24+.29*((i+3*j+anchor)%3)
            if j==0 and i%2:size*=.62
            end=min(d,z+size)
            stone=STONE if (i*2+j+anchor)%7 in (3,4,5) else WORN
            cube(x,X,y,hp-.006,z,end-.008,stone,.026)
            z=end;j+=1
        y=hp+.007;i+=1

def surround(y,Y,lo,hi,spring,ry,depth=(X0,X1),style=0):
    # Fill all the wall EXCEPT the arched aperture. Top follow the arch profile rather than solid polygons.
    lower,upper=lo,hi;mid=(lo+hi)/2;r=(hi-lo)/2
    a,b=depth
    bottom=y;top=Y
    def wedge(u,v,points,role,bv=.018):
        solid([[(x,h,z) for z,h in points] for x in (u,v)],role,bv)
    # Pair of deep radial stone bands. The actual void goes through the world, not a black decal.
    n=17 if r>2 else 11
    sig=.24 if style==0 else .286
    for i in range(n):
        A=(i+.012)*math.pi/n;B=(i+1-.012)*math.pi/n
        ring=[(mid+math.cos(t)*r0,spring+math.sin(t)*ry0) for t,r0,ry0 in ((A,r,ry),(A,r+sig,ry+.21),(B,r+sig,ry+.21),(B,r,ry))]
        wedge(a-.10,b+.024,ring,TRIM if i in (0,n//2,n-1) else STONE,.021)
        collar=[(mid+math.cos(t)*r0,spring+math.sin(t)*ry0) for t,r0,ry0 in ((A,r-.039,ry-.035),(A,r+.068,ry+.063),(B,r+.068,ry+.063),(B,r-.039,ry-.035))]
        wedge(a-.157,a-.062,collar,WORN,.009)
        # The spandrel is structural stone and has the same segment boundary as the visible keys.
        z,h=ring[1];Z,H=ring[2]
        if min(top-h,top-H)>.035:
            wedge(a+.018,b,[(z,h+.006),(Z,H+.006),(Z,top),(z,top)],WORN,.009)
    for z,Z in ((lo-sig,lo),(hi,hi+sig)):
        heap=y
        while heap<spring-.021:
            s=min(heap+.47,spring);cube(a-.077,b+.021,heap,s-.008,z,Z,STONE,.019);heap=s
        cube(a-.13,b+.056,spring-.134,spring+.048,z-.03,Z+.03,TRIM,.015)
    for z in (lo,hi):
        sg=1 if z>mid else -1
        p=min(z,z+sg*(sig+.14));q=max(z,z+sg*(sig+.14))
        cube(a-.098,b+.048,y,y+.213,p,q,BASALT,.02)
    cube(a-.27,b+.05,y-.168,y+.034,lo-.24,hi+.24,TRIM,.021)
    cube(a-.249,b+.075,y-.218,y-.153,lo-.28,hi+.28,WORN,.014)

def inset_railing(sill,lo,hi,high):
    # Frankly a window, not a doorway. Rails sit behind the thick sill and outside the old footing.
    x=-11.587
    H=high;n=max(5,round((hi-lo)/.38))
    for y,w,m in ((sill+.104,.071,IRON),(H,.096,IRON),(H+.045,.045,COPPER)):
        line((x,y,lo-.09),(x,y,hi+.09),w,.119,m,.011)
    for i in range(n+1):
        z=lo+(hi-lo)*i/n
        w=.108 if i in (0,n) else (.083 if i in (1,n-1) else .039)
        line((x,sill+.024,z),(x,H,z),w,w,IRON,.008)
    for z in (lo,hi):
        cube(x-.122,x+.103,sill,sill+.134,z-.139,z+.139,BASALT,.013)

def buttress(z):
    # Sloped stone boot, taking the weight of the upper loggia back into the west corner.
    Y=(12.867,13.29,14.55,16.435,16.638,17.38,19.52)
    def section(y,d,w):
        return [(-13.14-d,y,z-w),(-13.14-d,y,z+w),(-11.842,y,z+w),(-11.842,y,z-w)]
    for i,(a,b) in enumerate(zip(Y,Y[1:])):
        d1=(.89,.89,.79,.515,.31,.248,.142)[i]
        d2=(.89,.89,.79,.515,.31,.248,.142)[i+1]
        w=.23 if i>3 else .265
        base=section(a,w=w+.05 if i==0 else w,d=d1)
        top=section(b-.008,w=w,d=d2)
        solid([base,top],TRIM if i in (0,3) else STONE,.035 if i!=3 else .028)
    cube(-13.46,-11.782,19.485,19.66,z-.29,z+.29,TRIM,.028)

def lower():
    # The near lightwell aims back to the actual flight, not another playable branch.
    y,b,h=13.445,16.32,15.27
    lo,hi=-41.25,-36.97
    course_end=13.445
    coursed(X0,X1,Y0,course_end,Z0,Z1,1)
    surround(y,b,lo,hi,h,.751)
    for j,k in ((Z0,lo-.237),(hi+.24,Z1)):
        coursed(X0,X1,y,b,j,k,2)
    inset_railing(y,lo+.07,hi-.07,y+.745)
    # An exterior corner pier bends into the original wall, plainly not a detached backdrop.
    buttress(-46.26)
    buttress(-36.79)

def upper(late):
    # From below, this appears as one connected recessed upper hall. One specimen retains
    # a stone dividing pier as an option for the balance to the belfry.
    a,b=16.978,19.696
    z,Z=-45.68,-37.30
    basez=(-44.75,-39.17) if not late else (z,Z)
    l,L=basez
    front=-12.64 if not late else -12.77
    # Bay wall, low foreground edge and clearly legible deep return side.
    coursed(X0,X1,16.466,a,Z0,Z1,4)
    for p,q in [(Z0,z),(Z,Z1)]:
        coursed(X0,X1,a,b,p,q,5)
    w=.26
    if not late:
        surround(a,b,l,L,18.318,1.115,(front,X1),1)
        for p,q in ((z,l-.283),(L+.278,Z)):coursed(front,X1,a,b,p,q,6)
        inset_railing(a,l+.06,L-.06,17.79)
    else:
        # Two different sizes and head levels give a readable dark-to-light cut instead of a row of copies.
        l1,L1,z2,Z2=-45.37,-42.47,-41.69,-37.588
        surround(a,b,l1,L1,18.387,1.014,(front,X1),0)
        surround(a,b,z2,Z2,18.309,1.194,(front,X1),1)
        for p,q in ((z,l1-.24),(L1+.235,z2-.285),(Z2+.284,Z)):coursed(front,X1,a,b,p,q,9)
        for p,q in ((l1,L1),(z2,Z2)):inset_railing(a,p+.06,q-.06,17.79)
    for side in (z,Z):
        s=1 if side==z else -1
        A,B=sorted((side-.05*s,side+.17*s))
        # Depth is visible at a shoulder approach, with no thin card edge.
        cube(-13.18,-11.52,a-.17,b-.055,A,B,STONE,.025)
        cube(-13.12,-12.965,a-.142,b-.040,A-.035,B+.035,TRIM,.012)
    for i,(y,Y) in enumerate([(16.30,16.466),(19.66,19.812)]):
        cube(-13.28,-11.512,y,Y,Z0-.02,Z1+.029,WORN,.031)
        cube(-13.31,-13.21,y+.034,Y-.034,Z0-.02,Z1+.029,TRIM,.016)

def exposed_terrace():
    # Rooms stack behind the old face. In this trial the top storey really opens to sky.
    # Large stepped stone ends receive the original roof and face the bridge rather than sitting in its lane.
    y=16.978
    coursed(X0,X1,16.466,y,Z0,Z1,7)
    bands=((Z0,-45.37,19.696),(-45.37,-44.75,19.68),
        (-44.75,-44.15,18.94),(-44.15,-43.62,18.13),
        (-39.89,-39.32,18.14),(-39.32,-38.83,18.995),
        (-38.83,-38.18,19.693),(-38.18,Z1,19.696))
    for i,(p,q,top) in enumerate(bands):
        # Low returns are genuinely deep so their contact shadows read in oblique motion.
        out=-12.87 if i in (2,3,4,5) else -13.002
        coursed(out,X1,y,top,p,q,i+8)
        cube(out-.134,X1+.014,top-.082,top+.092,p-.017,q+.016,TRIM,.025)
    for z,sign,top in ((-44.75,1,19.612),(-38.83,-1,19.616)):
        def cross_row(x,y,d):
            return [(x,y,z-d),(x,y,z+d),(-11.567,y,z+d),(-11.567,y,z-d)]
        # Two buttress caps read as architectural support instead of a thin cut-out screen.
        for a,b,A,B,width in ((16.94,17.28,-13.307,-13.244,.31),
                               (17.28,18.53,-13.244,-13.052,.146),
                               (18.53,top,-13.052,-12.991,.127)):
            solid([cross_row(A,a,width),cross_row(B,b-.015,width)],STONE,.023)
    lo,hi=-43.63,-39.878
    cube(-13.27,-11.490,16.749,17.006,lo-.138,hi+.138,TRIM,.029)
    cube(-13.309,-13.174,16.723,16.788,lo-.183,hi+.183,WORN,.015)
    # See the real remaining sky from outside and real old bridge from inside, each through the same bay.
    inset_railing(y,lo+.02,hi-.02,17.827)
    cube(-13.28,-11.513,16.30,16.465,Z0-.021,Z1+.028,WORN,.033)

for name,variant in [('StairFacadeBay',False),('StairFacadeLoggia',True),('StairFacadeTerrace',None)]:
    kit.rng.seed(27100)
    lower()
    if variant is None:exposed_terrace()
    else:upper(variant)
    export(name)
print('[R7] three physically deep 10m assemblies for the existing staircase and outer gallery. No lights or colliders.')
