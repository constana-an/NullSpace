"""Author a full belfry at the original bell deck, aligned to the playable approach."""
from pathlib import Path
from mathutils import Vector
import math,sys
root=Path.cwd()
sys.path.insert(0,str(root/'Tools/Blender/ParadoxSanctuary'))
from north_gallery import loft,export,kit,bpy,TRIM,STONE,WORN,BASALT,SHADE,COPPER,BRASS,IRON

finish=kit.finish
def remap(v,r,role):
    start=len(kit.coords)
    finish(v,r,role)
    vals=kit.coords[start:]
    lo=min(u-4*role for u,w in vals);hi=max(u-4*role for u,w in vals)
    if lo<.03 or hi>3.97:
        for i,(u,w) in enumerate(vals,start):kit.coords[i]=(4*role+.06+3.88*(u-4*role-lo)/max(.02,hi-lo),w)
kit.finish=remap
def basis(x,y,z):return (-x,-z,y)
def sweep(rows,role,r=.026):
    loft([[basis(*v) for v in ring] for ring in rows],role,r)
def box(x,X,y,Y,z,Z,r=STONE,bev=.027):
    sweep([[(u,v,w) for u,v in ((x,y),(X,y),(X,Y),(x,Y))] for w in (z,Z)],r,bev)
def beam(a,b,w,d,role,bevel=.024):
    a,b=Vector(a),Vector(b)
    axis=(b-a).normalized();u=axis.orthogonal().normalized()*w/2;v=axis.cross(u).normalized()*d/2
    sweep([[(q+u*k+v*j)[:] for k,j in ((-1,-1),(1,-1),(1,1),(-1,1))] for q in (a,b)],role,bevel)
def compass(front,mid,qa,y,z):
    return (mid+qa,y,z) if front else (z,y,mid+qa)
def arched(front,mid,depth,base,spring,r,th,piers=True,role=STONE):
    dlo,dhi=depth
    def block(a,b,h,k,lo,hi,role,be=.023):
        sweep([[compass(front,mid,x,y,d) for x,y in ((a,h),(b,h),(b,k),(a,k))]
               for d in (lo,hi)],role,be)
    if piers:
        for sign in (-1,1):
            def jamb(a,b,h,H,lo,hi,stone,be=.022):
                x,X=sorted((a*sign,b*sign));block(x,X,h,H,lo,hi,stone,be)
            jamb(r-.095,r+th+.20,base,base+.26,dlo-.1,dhi+.095,TRIM)
            jamb(r-.033,r+th+.12,base+.25,base+.48,dlo-.075,dhi+.073,WORN)
            top=spring-.13; n=math.ceil((top-base-.48)/.58)
            for i in range(n):
                bottom=base+.48+(top-base-.48)*i/n
                high=base+.48+(top-base-.48)*(i+1)/n-.012
                jamb(r,r+th,bottom,high,dlo,dhi,STONE if i%3!=1 else WORN)
            jamb(r-.065,r+th+.084,top,spring+.016,dlo-.042,dhi+.045,TRIM)
    count=max(10,round(r*6))
    for i in range(count):
        a,b=(i*math.pi/count+.0085,(i+1)*math.pi/count-.0085)
        def wedge(ri,ro,da,db,m,bev):
            v=[(rr*math.cos(t),spring+rr*math.sin(t)) for rr,t in ((ri,a),(ro,a),(ro,b),(ri,b))]
            sweep([[compass(front,mid,u,y,d) for u,y in v] for d in (da,db)],m,bev)
        wedge(r,r+th,dlo,dhi,TRIM if i in (count//2,count//2-1) else role,.026)
        wedge(r-.045,r+.084,dlo-.055,dlo+.025,TRIM,.014)
def pillar(x,z,level):
    for a,b,w,d,mat in [(19.657,19.96,.44,.43,TRIM),(19.95,20.19,.389,.37,WORN),(20.17,20.47,.315,.32,BASALT)]:
        box(x-w,x+w,a,b,z-d,z+d,mat,.023)
    n=math.ceil((level-20.45)/.65)
    for i in range(n):
        a=20.46+(level-20.46)*i/n;b=20.46+(level-20.46)*(i+1)/n-.012
        u=.31-.035*i/n
        box(x-u,x+u,a,b,z-u,z+u,WORN if i%3 else STONE,.025)
    box(x-.36,x+.36,level-.028,level+.18,z-.36,z+.36,TRIM,.021)
def profile_x(z,y,ridge,axis=(-31.76,-29.62,-27.45)):
    a,b,c=axis
    f=(z-a)/(b-a) if z<=b else (c-z)/(c-b)
    return y+ridge*f
def roof(base,rise,copper=True):
    L,R,A,B,C=-6.55,3.81,-31.75,-29.62,-27.46
    # thick hipped roof, attached to the main frame at its four corners.
    for e,o in ((A,B),(B,C)):
        lane=(o-e)/11
        for i in range(11):
            z=e+i*lane;Z=e+(i+1)*lane-.008
            y=profile_x(z,base,rise);Y=profile_x(Z,base,rise)
            sweep([[(u,q,w) for q,w in ((y-.103,z),(y+.06,z),(Y+.06,Z),(Y-.103,Z))]
                   for u in (L+.01,R-.01)],COPPER if copper and i in (0,10) else SHADE,.02)
    # Actual end gables close the roof volume but leave arch openings clear.
    for x,X in ((L+.01,L+.23),(R-.23,R-.01)):
        sweep([[(u,y,z) for y,z in ((base-.09,A+.063),(base+rise-.052,B),(base-.09,C-.06))]
               for u in (x,X)],WORN,.026)
    for z in (A,C):
        beam((L-.095,base-.04,z),(R+.095,base-.04,z),.17,.14,TRIM,.019)
    beam((L-.07,base+rise+.075,B),(R+.07,base+rise+.075,B),.15,.15,COPPER,.019)
    for x in (L,R):
        for z in (A,C):beam((x,base-.012,z),(x,base+rise+.03,B),.137,.124,TRIM,.018)
def hall(high):
    s=.67 if high else 0
    west,east=-6.174,3.38
    # Tie both faces back into the real bell deck. No new bars cross the playable route.
    for z in (-31.33,-27.97):
        for x in (west,east):pillar(x,z,24.041+s)
        arched(True,-2.265,(z-.28,z+.26),19.823,24.012+s,2.41,.481)
        arched(True,1.904,(z-.26,z+.25),19.823,23.882+s,1.097,.285)
        # Tall frame behind the arched heads, with three rows of pronounced stone bearings.
        for i,y in enumerate((26.92+s,27.13+s,27.31+s)):
            box(west-.37,east+.34,y,y+.143,z-.36,z+.34,TRIM if i!=1 else WORN,.029)
    for x in (west,east):
        arched(False,-29.664,(x-.225,x+.27),19.817,24.491+s,1.321,.345)
        for i,y in enumerate((26.92+s,27.13+s,27.31+s)):
            box(x-.33,x+.34,y,y+.143,-31.68,-27.59,TRIM if i!=1 else WORN,.022)
    # Exactly one carillon shown by the opening; the upper slits reveal sky along the depth axis.
    for x in (-5.89,-.42,3.02):
        box(x-.208,x+.208,26.23+s,26.951+s,-31.50,-27.86,BASALT,.025)
    for x,z in ((west,-31.33),(west,-27.97),(east,-31.33),(east,-27.97)):
        box(x-.267,x+.267,24.196+s,26.91+s,z-.269,z+.269,WORN,.02)
    roof(27.489+s,1.49 if high else .95)
def radial(x,z,y,r,n=64):
    return [basis(x+r*math.cos(i*math.tau/n),y,z+r*math.sin(i*math.tau/n)) for i in range(n)]
def hollow_bell():
    x,z=-2.15,-29.628
    outside=[(22.137,1.704),(22.166,1.761),(22.239,1.749),(22.305,1.654),
             (22.444,1.497),(22.643,1.358),(22.915,1.196),(23.187,1.092),
             (23.506,1.013),(23.844,.946),(24.149,.831),(24.419,.656),
             (24.577,.481),(24.649,.328),(24.815,.326),(24.846,.277)]
    inside=[(24.805,.218),(24.596,.23),(24.408,.409),(24.193,.570),(23.928,.722),
            (23.661,.793),(23.247,.882),(22.944,.983),(22.669,1.136),(22.438,1.282),
            (22.278,1.462),(22.188,1.566),(22.138,1.591)]
    profile=outside+inside
    N=64
    rings=[[kit.mesh.verts.new(v) for v in radial(x,z,y,r,N)] for y,r in profile]
    for a,b in zip(rings,rings[1:]+rings[:1]):
        for i in range(N):kit.mesh.faces.new([a[i-1],a[i],b[i],b[i-1]])
    kit.finish([v for ln in rings for v in ln],0,BRASS)
    for y,R,t in [(22.375,1.59,.057),(23.217,1.085,.044),(24.325,.711,.042)]:
        loft([radial(x,z,y+dh,R+dr,56) for dh,dr in ((-t/2,-.03),(-t/3,.015),(t/3,.014),(t/2,-.03))],COPPER)
    # Cast clapper and a single visible dark void under the sound bow.
    loft([radial(x,z,h,r,28) for h,r in ((21.90,.075),(21.949,.18),(22.057,.231),(22.196,.198),
          (22.309,.122),(23.705,.084),(24.55,.055))],IRON)
    beam((x-.81,24.91,z),(x+.81,24.91,z),.308,.338,IRON,.028)
    for h,r,T in [(24.642,.269,24.95),(24.95,.208,25.51)]:
        loft([radial(x,z,q,r,28) for q in (h,T)],IRON)
def support():
    # The large bell has a visible yoke into the wall, not a decorative floating form.
    box(-6.34,3.58,25.51,25.946,-29.925,-29.33,SHADE,.028)
    for x in (-5.91,-2.15,3.19):
        box(x-.276,x+.276,25.455,25.985,-30.106,-29.175,IRON,.028)
    for sign in (-1,1):
        x=-2.15+sign*.68
        beam((x,24.56,-29.628),(x,25.62,-29.628),.117,.117,IRON,.019)
    for x in (-5.66,3.0):
        for z in (-31.35,-28.02):
            beam((x,24.69,z),(x,25.575,-29.628),.232,.220,SHADE,.02)
for name,fn in [('BelfryArcade',lambda:hall(False)),('BelfryHigh',lambda:hall(True)),('BellVoice',hollow_bell),('BellCrossBeam',support)]:
    kit.rng.seed(23017)
    fn();export(name)
print('[R6] Original-deck spatial alternatives exported, no colliders or lights')
