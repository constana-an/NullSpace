"""V20, a study for the Opera sanctuary. World coordinates in metres, +Y up.
Emit prelit indexed strips for a single opaque pass. No navigation or collider data.
"""
import argparse
import math
import random
import struct
from pathlib import Path
from math import cos, sin, pi, tau, sqrt
import numpy as np
from scipy.ndimage import map_coordinates

terraces=False
ridge=False
escarpment=False
district=False
rng=random.Random(81502)
U,choice=rng.uniform,rng.choice
data=bytearray()
vertex=struct.Struct('<fffBBBBff')

def shade(c,f):
    return tuple(max(0,min(255,round(x*f))) for x in c)

def quad(a,b,c,d,color,kind=0,scale=1):
    # world aligned texture coordinates across contiguous stone courses
    if district and max(a[1],b[1],c[1],d[1]) < -11:return
    for (x,y,z),rgb in zip((a,b,c,d),color if isinstance(color,list) else [color]*4):
        data.extend(vertex.pack(x,y,z,*rgb,kind,(x+.72*z)*scale,(y+.13*z-.11*x)*scale))

def box(x,y,z,w,h,d,color,kind=0,axis=0):
    """Vertical prism, y at foot."""
    u,v=cos(axis),sin(axis)
    a,b,c,e=[(x+u*i-v*j,y,z+v*i+u*j) for i,j in ((-w/2,-d/2),(w/2,-d/2),(w/2,d/2),(-w/2,d/2))]
    ring=[a,b,c,e]
    top=[(i,y+h,j) for i,_,j in ring]
    quad(*top,shade(color,1.32),kind)
    for i,f in enumerate((.83,.99,1.06,.70)):
        j=(i+1)%4
        col=shade(color,f)
        dark=shade(col,.69 if h>2 else .94)
        quad(ring[i],ring[j],top[j],top[i],[dark,dark,col,col],kind)
    if h<1.6:quad(*ring,shade(color,.45),kind)

def roundwork(x,y,z,r,profile,c,kind=0,n=12):
    prev=None
    for dy,radius in profile:
        cur=[(x+r*radius*cos(t*tau/n),y+dy,z+r*radius*sin(t*tau/n)) for t in range(n)]
        if prev:
            for j in range(n):
                side=.94+.24*sin((j-.5)*tau/n+.78)
                quad(prev[j-1],prev[j],cur[j],cur[j-1],shade(c,side),kind)
        prev=cur

def ring_noise(n,seed,bands):
    t=np.arange(n)*tau/n
    return sum(np.cos(t*j+seed*j*j)*v for j,v in bands)

def peaks():
    # Overlapping ridges. Each foothill has a broken rock face below the crest.
    for k,(r,base,amp) in enumerate(((202,42,27),(162,28,26),(126,13,17))):
        n=528
        t=np.arange(n)*tau/n
        ridges=ring_noise(n,3.6+k,[(2,.45),(5,.42),(9,.35),(14,.30),(26,.16),(53,.08),(92,.055),(172,.027)])
        heights=base+amp*(ridges-.55*np.maximum(0,np.cos(t-.9)))
        if terraces:
            # A second scale of erosion rounds the sawtooth skyline.
            heights=heights*.87+ring_noise(n,2.9+k,[(19,2.3),(39,1.54),(89,1.04),(151,.62)])
        radius=r+ring_noise(n,.627+k,[(4,7),(14,3),(53,1.8)])
        # Leave a notch behind the summit arch, keeping its disc framed from the threshold.
        x_axis=-37+radius*np.cos(t)
        z_axis=radius*np.sin(t)
        gap=np.exp(-((x_axis+9.6-.045*(z_axis+42))/23)**2)*(z_axis<-50)
        heights=(1-gap)*heights+gap*9
        prev=None
        for idx,(delta,inset) in enumerate(((0,0),(-6,2),(-18,8),(-32,13),(-65,20),(-115,20))):
            cur=[]
            for i in range(n):
                w=radius[i]-inset+U(-.8,.8)
                if terraces:
                    w+=2.7*sin(13*t[i]+idx*.59)+1.3*cos(t[i]*37-idx*.37)
                cur.append((-37+w*cos(t[i]),max(-68,heights[i]+delta+U(-.65,.7)),w*sin(t[i])))
            if prev:
                for i in range(n):
                    q=min(1.38,max(.62,.9+.095*(heights[i]-heights[i-1])+U(-.075,.075)))
                    color=shade(((97,100,127),(61,75,99),(42,58,79))[k],q)
                    sun=max(0,sin(t[i]-.24))
                    cool=(color[0]+int(33*sun),color[1]+int(13*sun),color[2]+int(6*sun))
                    light=cool if idx==1 else color
                    if heights[i]>54 and idx==1:light=shade((164,150,159),q)
                    dark=shade(color,.84)
                    quad(prev[i-1],prev[i],cur[i],cur[i-1],[light,light,dark,dark],11 if terraces else 6)
            prev=cur

def outcrop(x,z,u,v,stone,cap):
    """Split long faces along warped bedding planes. Each shared edge has one profile."""
    a,b,c,d=u
    def point(i,j):
        t=i/3
        s=j/3
        px,py,pz=[(a[k]*(1-t)+b[k]*t)*(1-s)+(d[k]*(1-t)+c[k]*t)*s for k in range(3)]
        # Edges use only their world position. Corners stay on the source ring.
        warp=sin(px*1.7+pz*.62+py*.21)*.5+.31*cos(pz*2.4+py*.48)+.19*sin(px*5.3+py*.8)
        r=max(.1,math.hypot(px-x,pz-z))
        dx,dz=(px-x)/r,(pz-z)/r
        ridge=sin(py*1.37+.42*px-.14*pz+.61*warp)
        amount=(.34*warp+.16*ridge)*min(1,r*.21)
        if (cap and not j) or (i in (0,3) and j in (0,3)):amount=0
        return (px+dx*amount,py+amount*.29,pz+dz*amount),warp,ridge,dx,dz
    grid=[[point(i,j) for i in range(4)] for j in range(4)]
    for j in range(3):
        for i in range(3):
            pts=[grid[j][i],grid[j][i+1],grid[j+1][i+1],grid[j+1][i]]
            colors=[]
            for p,w,r,nx,nz in pts:
                light=.94+.19*nx+.11*nz+.17*w+.095*r
                base=[.82*ch+.18*vc for ch,vc in zip(stone,v)]
                colors.append(shade(base,light))
            quad(*(p[0] for p in pts),colors,14)

def spray(x,y,z,w,h,d,color,seed,kind=15):
    # Cluster of needles or small leaves, dark under the crown and open at the tip.
    phase=seed.random()*tau
    pts=[(x+w*cos(phase+j*tau/5),y+h*seed.uniform(-.23,.27),z+d*sin(phase+j*tau/5)) for j in range(5)]
    top=(x+seed.uniform(-.44,.44)*w,y+h,z+seed.uniform(-.36,.36)*d)
    foot=(x,y-.78*h,z)
    for j in range(5):
        f=.89+.15*cos(phase+j*tau/5)+seed.uniform(-.09,.09)
        tone=shade(color,f)
        quad(top,pts[j-1],foot,pts[j],[shade(tone,1.34),tone,shade(tone,.53),tone],kind)

def crown(x,y,z,h,c,seed):
    box(x,y-1.45,z,h*.045,1.45+h*.56,h*.045,(67,54,45),8)
    lean=seed.uniform(-.072,.072)
    color=tuple(a*.46+b*.54 for a,b in zip(c,seed.choice([(56,82,58),(48,79,73),(72,92,60)])))
    for i in range(18):
        t=(i+.7)/18
        az=i*2.39996+seed.uniform(-.34,.34)
        size=(.059+.054*sin(pi*t)**.6)*(1-.43*t)
        radius=h*size*seed.uniform(.33,.91)
        hue=shade(color,(.80+.35*t)*seed.uniform(.82,1.14))
        spray(x+lean*t*h+radius*cos(az),y+h*(.025+.89*t),z+radius*sin(az),
              h*size*1.06,h*size*seed.uniform(1.62,2.46),h*size*.98,hue,seed)
    spray(x+lean*h,y+h*.90,z,h*.045,h*.14,h*.049,shade(color,1.22),seed)

def garden():
    # Caper bushes rooted in joints on the two retaining walls.
    seed=random.Random(57932)
    for x,y,z,width,drop in [(-16.12,-2.19,16.22,1.04,1.45),(-13.1,-2.18,16.2,.61,1.19),
                             (-9.3,-2.19,16.23,.87,.73),(-7.32,-2.19,16.2,.56,.57),
                             (-16.12,1.64,17.32,.66,.69),(-8.34,1.64,17.32,.61,.46)]:
        hue=seed.choice([(70,91,55),(58,83,52),(80,93,51)])
        for i in range(8):
            off=seed.uniform(-width,width)
            length=drop*(1-.75*abs(off/width))*seed.uniform(.7,1.18)
            phase=seed.random()*tau
            for j in range(5):
                t=j/4
                r=(.20-.115*t)*seed.uniform(.85,1.3)
                spray(x+off+.083*sin(t*4+phase),y+.085-length*t,z-.24-.11*sin(pi*t),
                      r,.23-.116*t,r*.89,shade(hue,seed.uniform(.76,1.21)),seed)
    # Wrought iron behind the parapet, with a wide clear opening beneath each arch.
    for i in range(4):
        center=-16.81+1.21+2.42*i
        box(center,-1.77,17.65,2.21,.068,.08,(129,102,65),8)
        for j in range(-3,4):
            box(center+j*.27,-2.39,17.65,.032,.64,.04,(47,59,61),8)



def scarp(x,z,rx,rz,y,rocks,stone,steps):
    """Continuous rim and dipping shale beds. All strips share the same sampled loops."""
    # Work in polar coordinates so even the cut-back corners stay star shaped.
    # A periodic cubic B-spline rounds the survey without flattening the spurs.
    n=len(rocks)
    def spline(i,t,k):
        a,b,c,d=(rocks[j%n][k] for j in range(i-1,i+3))
        return ((1-t)**3*a+(4-6*t*t+3*t**3)*b+(1+3*t+3*t*t-3*t**3)*c+t**3*d)/6
    def section(j):
        i,s=divmod(j,steps)
        a=tau*j/(steps*n)
        t=s/steps
        f=math.hypot(spline(i,t,0),spline(i,t,1))
        phase=x*.26+z*.11
        fiss=sin(7*a+phase)+.37*sin(17*a-.8)+.21*cos(31*a+phase)
        cleft=max(0,cos(12*a+1.2*fiss+phase))**4
        fracture=.25*sin(24*a+phase)+.15*sin(39*a+fiss)+.075*cos(55*a+.8)
        relief=.74*sin(4*a-phase)+.59*fiss+1.15*spline(i,t,2)+fracture-.41*cleft
        return a,.46+.54*f+.043*fiss-.036*cleft,relief,cleft,fracture
    def sample(section,depth,radius,light):
        a,f,relief,cut,chip=section
        # Erosion follows the strata. Keep deep courses sparser than the skyline.
        ledge=sin(1.83*depth+.94*relief+.41*cos(4*a))
        rib=cos(16*a-.21*depth+relief*.51)
        r=radius*f+(.21*ledge+.18*rib+chip-.23*cut)/rx
        h=y-depth+relief*(.7+.3*math.exp(-depth*.35))-.09*depth*sin(a+.5)
        px=x+rx*r*cos(a)-depth*.034
        pz=z+rz*r*sin(a)-depth*.021
        # Keep the east shoulder behind the nave (westmost shell at -93.6).
        # A smooth asymptote retains relief instead of slicing a vertical plane.
        if (x,z)==(-100,-37) and px>-99:
            px=-99+4.6*math.tanh((px+99)/4.6)
        p=(px,h,pz)
        key=1+.12*cos(a)+.13*sin(a)-.17*cut+.078*rib+.056*ledge+.16*chip
        return p,shade(stone,key*light)
    # Rounded weathered lip above darker recessed bedding. The top shares every
    # vertex with the first skirt ring, also when seen from the tower.
    profile=[(0,.762,1.13),(.14,.819,1.09),(.46,.872,1.04),(.88,.906,.98),
             (1.04,.913,.93),(1.26,.906,.85),(1.67,.925,.89),(2.38,.952,.98),
             (2.61,.957,.89),(2.8,.948,.79),(3.23,.951,.85),(4.4,.983,1.02),
             (5.2,1,.98),(5.48,.99,.84),(6.3,.995,.94),(8.2,1.01,.92),
             (10.6,1.035,.94),(11,1.02,.81),(12.2,1.028,.8),(15,1.045,.89),
             (19,1.071,.81),(29,1.13,.74),(52,1.38,.72),(88,1.5,.67)]
    if steps<5:profile=profile[::2]+[profile[-1]]
    sections=[section(j) for j in range(steps*n)]
    prev=None
    for row in profile:
        cur=[sample(s,*row) for s in sections]
        if prev is None:
            # One real quad per pair of edge segments. No collapsed triangles.
            for i in range(0,len(cur),2):
                pts=[((x,y+.53,z),shade(stone,1.11)),cur[i-2],cur[i-1],cur[i]]
                quad(*(p for p,c in pts),[c for p,c in pts],14)
        else:
            for i in range(len(cur)):
                pts=[prev[i-1],prev[i],cur[i],cur[i-1]]
                quad(*(p for p,c in pts),[c for p,c in pts],14)
        prev=cur
        if y-row[0] < (-15 if district else -48):break



def mesa(x,z,rx,rz,y,detail=16,stone=(59,69,79)):
    # Interlocking fault faces and strata, with projecting crowns and recessed joints.
    angles=[(i+U(-.18,.18))*tau/detail for i in range(detail)]
    rocks=[(cos(a)*U(.85,1.16),sin(a)*U(.88,1.16),U(-1,.4),U(.72,1.12)) for a in angles]
    # Consume the same tint draws as the original study to keep all neighbouring
    # buildings, trees and distant landmarks byte-for-byte stable.
    samples=None
    if escarpment:
        samples={(-108,-8):8,(-100,-37):6,(-80,-54):4,(14,-56):4,(-62,-55):3,
                 (-43,-55):3,(-96,-69):4,(-39,-76):4,(-28,-64):4,(-48,-64):4,
                 (13,-73):4,(-102,14):4,(-86,26):4}.get((x,z))
        # Silhouettes above the sunset walk and behind the aqueduct are further
        # out. Only their highest ridges need a continuous crest.
        if not samples and z < -46 and y > 6:samples=4
    if district and samples is None and -115<x<39 and -75<z<55 and y>-12:
        samples=4
    if samples:scarp(x,z,rx,rz,y,rocks,stone,samples)
    prev=None
    for dy,rr in ((0,.89),(-1.25,.98),(-4,1),(-4.4,.965),(-10,.99),(-16,1.08),(-16.65,1.02),(-30,1.13),(-52,1.4),(-88,1.5)):
        if samples:
            if dy:
                for _ in rocks:U(.92,1.10)
            if y+dy < -48:break
            continue
        cur=[(x+rx*dx*rr+dy*.026,y+dy+noise,z+rz*dz*rr+dy*.018) for dx,dz,noise,_ in rocks]
        if terraces:
            cur=[(a+rx*.091*sin(2.7*i+dy*.25),b+.61*cos(1.31*i+.14*dy),
                  c+rz*.082*sin(2.29*i-dy*.14)) for i,(a,b,c) in enumerate(cur)]
            if -90<x<-45 and z>19:
                cur=[(a,b,max(27.2,c) if -76<a<-55 else c) for a,b,c in cur]
        for i,(dx,dz,_,f) in enumerate(rocks):
            if prev:
                col=shade(stone,f*(.88+.26*dx+.1*dz)*U(.92,1.10))
                if dy in (-4.4,-16.65):col=shade(col,.64)
                if ridge and -119<x<-80 and -32<z<41:
                    outcrop(x,z,(prev[i-1],prev[i],cur[i],cur[i-1]),col,stone,dy==-1.25)
                else:
                    quad(prev[i-1],prev[i],cur[i],cur[i-1],col,14 if ridge else 10 if terraces else 1)
            else:quad((x,y,z),cur[i-1],cur[i],(x,y,z),shade(stone,1.15),14 if ridge else 10 if terraces else 1)
        prev=cur
        if y+dy < -48:break

def glazed_panel(x,y,z,side,lit,w=.78,h=1.36):
    # Plane in a deep frame. Parametric UVs let the shader antialias the sash.
    u,v=side
    c=(201,136,75) if lit else (45,60,70)
    for a,b in ((0,0),(1,0),(1,1),(0,1)):
        s=(a-.5)*w
        data.extend(vertex.pack(x+v*s,y+h*b,z-u*s,*c,12 if lit else 13,a,b))

def palazzo(x,y,z,w,d,h,c):
    # Narrow lots above the street have exposed gables as well as front facades.
    rand=random.Random(f'lot{x:.1f}/{z:.1f}')
    trim=shade(c,1.39)
    eaves=y+h
    base=max(-4.5,y-1.2)
    box(x,base-19,z,w+.16,19,d+.16,(70,77,79))
    for level,thick,width,col in [(base,.44,.42,trim),(eaves-.5,.22,.28,trim),
                                  (eaves-.26,.17,.43,(84,71,63)),(eaves-.05,.19,.64,trim)]:
        box(x,level,z,w+width,thick,d+width,col,8)
    for nx,nz in ((0,-1),(-1,0),(1,0),(0,1)):
        span,depth=(w,d) if nz else (d,w)
        def at(t,off):
            return x+nx*(depth*.5+off)+nz*t,z+nz*(depth*.5+off)-nx*t
        def panel(t,level,off,length,high,dep,col,kind=8):
            px,pz=at(t,off)
            box(px,level,pz,length if nz else dep,high,dep if nz else length,col,kind)
        floors=int((h-.35)//2.8)
        for j in range(floors):
            level=eaves-2.45-j*2.8
            panel(0,level-.51,.07,span+.2,.10,.26,trim)
            for i in (-1,0,1):
                t=i*span*.303
                lit=rand.random()<.22
                panel(t,level-.06,.045,1.05,1.51,.15,(48,46,46))
                px,pz=at(t,.133)
                glazed_panel(px,level,pz,(nx,nz),lit)
                panel(t,level-.18,.127,1.26,.14,.40,trim)
                panel(t,level+1.41,.123,1.21,.16,.32,trim)
                if nz==-1 or nx==-1:
                    for side in (-1,1):
                        panel(t+side*.53,level,.15,.21,1.37,.13,(51,70,68))
        if nx==-1 or nz==-1:
            panel(-span*.47,base,.1,.10,eaves-base,.14,(60,75,74))
    box(x+w*.21,eaves+.47,z,.52,1.88,.51,shade(c,.89),8)
    box(x+w*.21,eaves+2.28,z,.78,.21,.74,trim,8)

def foliage(x,y,z,h,c,noise):
    # Tapered whorls of branches break the straight silhouette even from above.
    near=abs(x+50)<53 and 8<z<42
    sides=8 if near else 5
    layers=10 if near else 5
    trunk=(62,58,47)
    if near:
        box(x,y-2.25,z,h*.051,2.25+h*.5,h*.051,trunk,8)
        if x<-40:y-=.51
    lean=noise.uniform(-.054,.054)*h
    prev=None
    for j in range(layers+1):
        t=j/layers
        radius=h*(.025+.115*sin(pi*(.08+.92*t))**.68)*(1-.42*t)
        if j==0:radius*=.32
        if j==layers:radius=.012*h
        cur=[]
        for i in range(sides):
            a=tau*(i+noise.uniform(-.22,.22))/sides
            r=radius*noise.uniform(.8,1.19)
            cur.append((x+lean*t+cos(a)*r,y+h*(.042+.96*t+noise.uniform(-.041,.041)),z+sin(a)*r))
        if prev:
            for i in range(sides):
                f=.81+.34*t+.16*cos(i*tau/sides+.5)
                hue=shade(c,f*noise.uniform(.81,1.15))
                quad(prev[i-1],prev[i],cur[i],cur[i-1],hue,9)
                if near and 1<j<layers:
                    a,b=prev[i-1],prev[i]
                    tip=(x+((a[0]+b[0])*.5-x)*1.38,a[1]+h*noise.uniform(.026,.123),z+((a[2]+b[2])*.5-z)*1.38)
                    quad(a,b,tip,tip,shade(hue,1.12),9)
        prev=cur

def quayside():
    # Complete the retaining wall before it meets the exposed end of the rock.
    # Buttresses are solid here; beyond this point the masonry steps into the bluff.
    for j,x in enumerate((-16.91,-12.77,-8.62,-4.48)):
        box(x,-28,16.39,.68,25.26,1.16,(101,96,88))
        for h in (-9.2,-6.21,-3.37):
            box(x,h,16.38,.95,.22,1.49,(142,128,109),8)
        box(x,-3.16,16.37,.8,.92,1.29,(93,89,80))
        box(x,-2.27,16.34,.94,.20,1.42,(159,145,124),8)
    box(-16.76,-28,19.96,1.06,25.35,6.74,(76,79,80))
    box(-16.74,-2.83,19.94,1.26,.24,6.72,(140,127,108))
    # A small loggia occupies the in-between space above the water gates.
    x0=-16.81
    for j in range(5):
        x=x0+j*2.42
        box(x,-2.65,17.68,.32,2.98,.43,(143,127,103),8)
        box(x,-.14,17.68,.55,.37,.59,(178,151,111),8)
        box(x,-2.6,17.68,.50,.5,.60,(105,93,81),8)
    for j in range(4):
        x=x0+1.21+j*2.42
        for i in range(10):
            a,b=i*pi/10,(i+1)*pi/10
            def pt(theta,r,z):
                return x+r*cos(theta),-.12+r*sin(theta),z
            quad(pt(a,1.06,17.46),pt(b,1.06,17.46),pt(b,1.21,17.46),pt(a,1.21,17.46),(162,140,110),8)
            quad(pt(a,1.06,17.46),pt(b,1.06,17.46),pt(b,1.06,17.91),pt(a,1.06,17.91),(66,62,56),8)
            quad(pt(a,1.21,17.47),pt(b,1.21,17.47),(x+1.21*cos(b),1.15,17.47),(x+1.21*cos(a),1.15,17.47),(119,100,82))
    box(-11.97,1.1,18.7,10.37,.31,3.05,(121,111,91),8)
    box(-11.97,1.38,18.7,10.54,.19,3.21,(72,88,92),4)
    box(-11.97,1.52,18.56,10.32,.13,2.91,(78,98,100),4)
    for j in range(5):
        x=x0+j*2.42
        box(x,1.65,17.41,.43,.22,.41,(133,124,113),8)
        box(x,1.86,17.41,.23,.42,.26,(106,106,105),8)
    for x in (-15.6,-10.76):
        box(x,.47,17.78,.039,.76,.039,(42,52,61),8)
        box(x,.23,17.78,.205,.33,.20,(195,146,87),2)
        box(x,.55,17.78,.31,.088,.31,(48,58,67),8)
        box(x,.17,17.78,.27,.07,.27,(48,58,67),8)
    # A few asymmetric ledges; no floating arches on the face of the canyon.
    rand=random.Random(732)
    for i in range(34):
        x=rand.uniform(-23.7,-17.5)
        y=rand.uniform(-15.6,-4.75)
        z=rand.uniform(22.5,26.2)
        w=rand.uniform(1.1,3.6)
        r=rand.uniform(.67,1.3)
        a=(x-w,y-1.3,z+.7)
        b=(x+w*.38,y-1.72,z-.2)
        c=(x+w*.55,y+.1,z+r)
        d=(x-.87*w,y,z+.39*r)
        color=shade((58,66,74),rand.uniform(.75,1.29))
        quad(a,b,c,d,color,10)
        quad(d,c,(x+w*.62,y+.65,z+4),(x-w,y+.33,z+3),shade(color,1.44),10)
        quad(b,c,(x+w*.62,y+.65,z+4),(x+w*.42,y-2,z+4),shade(color,.74),10)


def panel_quad(pts,tone,kind):
    for p,uv in zip(pts,((0,0),(1,0),(1,1),(0,1))):
        data.extend(vertex.pack(*p,*tone,kind,*uv))


def waterside(x,y,z,w,d,h,c,roof,peak):
    """Deep sills, shutters and upper galleries on the inhabited bluffs."""
    rand=random.Random(f'quay{x:.4f}:{z:.4f}')
    e=y+h
    trim=shade(c,1.37)
    iron=(45,58,64)
    # The staggered lots share retaining walls. Model only outward faces.
    box(x,e-.45,z,w+.19,.13,d+.19,trim,8)
    box(x,e-.30,z,w+.28,.14,d+.28,shade(c,.49),8)
    box(x,peak-.04,z,w*.665,.15,.18,shade(roof,1.31),8)
    if rand.random()<.5:
        u=x-w*.23
        box(u,e+.04,z,.53,peak-e+.75,.48,shade(c,.87))
        box(u,peak+.72,z,.68,.17,.63,trim,8)
    for nx,nz in ((1,0),(-1,0),(0,-1),(0,1)):
        # Conserve the faces seen from the tower as well as the opposite canal.
        if nx and (x+38)*nx>18 or nz and (z+10)*nz>17:continue
        span,depth=(w,d) if nz else (d,w)
        def pt(u,v,r):
            return (x+nx*(depth/2+r)+nz*u,v,z+nz*(depth/2+r)-nx*u)
        def slab(u,v,r,width,height,dep,tone):
            X,Y,Z=pt(u,v,r)
            box(X,Y,Z,width if nz else dep,height,dep if nz else width,tone,8)
        bays=max(2,round(span/1.91))
        floors=max(1,int((h+.15)/2.56))
        shutter=rand.choice([(47,72,68),(59,76,88),(93,62,50)])
        for j in range(floors):
            b=e-2.22-j*2.6
            if j==1:
                slab(0,b-.36,.06,span+.1,.145,.25,trim)
            for i in range(bays):
                u=span*((i+.5)/bays-.5)
                a=min(.56,.355*span/bays)
                lit=rand.random()<.22
                tone=rand.choice([(233,165,86),(237,187,119),(195,131,68)]) if lit else (41,57,69)
                panel_quad([pt(u+t*a,b+v,.034) for t,v in [(-1,-.12),(1,-.12),(1,1.54),(-1,1.54)]],tone,17 if lit else 16)
                slab(u,b-.16,.102,2*a+.13,.13,.34,trim)
                if rand.random()<.41:
                    for k in (-1,1):
                        t=u+k*(a+.115)
                        panel_quad([pt(t+s,b+v,.079) for s,v in [(-.11,0),(.11,0),(.11,1.36),(-.11,1.36)]],shutter,18)
            if j==1 and rand.random()<.54:
                length=span*.79
                slab(0,b-.21,.36,length,.17,.88,trim)
                slab(0,b+.57,.75,length,.09,.09,(142,110,71))
                for i in range(9):
                    slab(length*(i/8-.5),b-.08,.75,.063,.68,.067,iron)
        # A dark gutter is visible against the quoins from below.
        slab(span*.472,e-floors*2.6,.085,.095,floors*2.6-.18,.13,(61,74,74))


def belfry(x,y,z,r,h,bell,c):
    a=y+h
    bronze=(159,121,67)
    trim=shade(c,1.3)
    for v,rad,ht,tone in [(-1.5,1.99,.13,trim),(-.42,1.85,.21,shade(c,.47)),(-.25,2.02,.16,trim),
                          (1.43*r,1.99,.16,bronze),(1.64*r+.14,2.05,.15,trim)]:
        box(x,a+v,z,r*rad,ht,r*rad,tone,8)
    for nx,nz in ((1,0),(-1,0),(0,1),(0,-1)):
        def pt(t,v,off):
            return (x+(nx*off+nz*t)*r,a+v*r,z+(nz*off-nx*t)*r)
        for side in (-1,1):
            # Paired round-headed lights with separate stone archivolts.
            t=.348*side
            panel_quad([pt(t+s,v,.777) for s,v in [(-.25,.21),(.25,.21),(.25,1.34),(-.25,1.34)]],
                       (245,180,97),19)
            for k in range(8):
                pts=[pt(t+rad*cos(j*pi/8),1.058+rad*sin(j*pi/8),.813)
                     for j,rad in ((k,.208),(k+1,.208),(k+1,.288),(k,.288))]
                quad(*pts,shade(trim,1 if k%2 else .86),8)
            panel_quad([pt(t+s,v,.867) for s,v in [(-.118,-1.67),(.118,-1.67),(.118,-.79),(-.118,-.79)]],
                       (40,51,59),16)
        X,Y,Z=pt(0,.17,.80)
        box(X,Y,Z,r*.122,r*1.02,r*.122,trim,8)
        X,Y,Z=pt(0,1.12,.812)
        box(X,Y,Z,r*.208,r*.104,r*.208,bronze,8)
    cap=a+1.64*r
    roundwork(x,cap,z,r,[(.28,1.107),(.41,1.11)],bronze,8,16)
    fin=cap+(3.33*r if bell else r+2.21)
    roundwork(x,fin,z,r,[(-.21,.023),(.01,.065),(.16,.051),(.88,.003)],bronze,8,8)



def plunge_pool():
    # Waterline below the lowest walking floor. The three impact centres follow
    # the actual ribbons at y=-10.4, including their lateral drift and spread.
    level=-10.4
    rand=random.Random(9064)
    shore=(63,80,83)
    def rock(x,z,h,w):
        phase=rand.uniform(0,tau)
        prev=None
        for y,rad,exposure in [(level-.65,1.20,.56),(level+.14,1.06,.72),
                               (level+h*.76,.88,.95),(level+h,.62,1.23)]:
            ring=[]
            for i in range(8):
                t=phase+i*pi/4
                r=rad*w*(1+.16*sin(3*t+phase))
                ring.append((x+r*cos(t)+.15*(y-level),y+.11*h*sin(t),z+r*.68*sin(t)))
            if prev:
                for i in range(8):
                    quad(prev[i-1],prev[i],ring[i],ring[i-1],shade(shore,exposure*(.84+.21*cos(i*pi/4+phase))),14)
            prev=ring
        for i in range(0,8,2):
            quad((x,level+h+.08,z),ring[i-2],ring[i-1],ring[i],shade(shore,1.25),14)
    # Shingle spits curve out from the buttresses. Keep the centre channel open.
    for x,z,r in [(-80,14,4),(-78,19,2.8),(-75,17,1.4),(-71,12,1.2),(-56,20,2.4),
                  (-60,12,2.5),(-63,14,1.1),(-74,1,2),(-85,6,4),(-54,-49,3.7),
                  (-44,-53,2.7),(-36,-51,1.5),(-29,-43,3),(-68,-51,2.7),(-21,-52,4.2)]:
        rock(x,z,r*.89,r)
        for j in range(6):
            a=rand.uniform(0,tau)
            k=rand.uniform(.64,1.74)*r
            size=r*rand.uniform(.16,.48)
            rock(x+k*cos(a),z+.84*k*sin(a),.29+size*.41,size)
        if r>1.8:
            for j in range(27):
                t=j*2.39996
                k=rand.uniform(.12,.46)*r
                spray(x+k*cos(t),level+r*.92,z+.67*k*sin(t),.43,rand.uniform(.24,.84),.46,
                      rand.choice([(59,86,57),(87,107,68),(45,74,60)]),rand)
    # Place broken fans of standing waves into the water, not floating decals.
    for x in (-70.9,-64.88,-58.86):
        for j in range(4):
            phase=rand.uniform(0,tau)
            rows=[]
            for i in range(33):
                t=tau*i/32
                r=(.69+j*.57)*(1+.19*sin(5*t+phase)+.13*sin(9*t))
                edge=[]
                for q,dy in [(.67,-.05),(.95,(.28-j*.065)*(.54+.73*cos(7*t+phase))), (1.13,-.06)]:
                    edge.append((x+q*r*cos(t),level+dy,23.85-j*.53+q*r*.68*sin(t)))
                rows.append(edge)
            for a,b in zip(rows,rows[1:]):
                if rand.random()<.26+j*.091:continue
                for k in (0,1):
                    quad(a[k],b[k],b[k+1],a[k+1],shade((171,210,207),rand.uniform(.82,1.14)),21)
    # Short irregular tufts at the foot of the falls, above the foam.
    for x in (-70.9,-64.88,-58.86):
        for j in range(76):
            t=rand.uniform(-pi,pi)
            r=rand.uniform(.26,1.84)
            spray(x+r*cos(t),level+.12,23.82+r*.54*sin(t),.28,rand.uniform(.08,.61),
                  .21,(174,202,205),rand,21)
    # Buttressed service wall under the former bedrock wedge, with run-off ports.
    for i in range(8):
        x=-56.4+i*4
        # Keep the rear edges inside the cistern wall (z=13.84..14.25).
        # The exposed face, cap overhang and drain positions stay fixed.
        box(x,level-.6,15.15,4.03,7,2.1,(81,89,88))
        box(x,level+6.25,15.1775,4.09,.35,2.355,(142,135,116),8)
        box(x-1.92,level-.2,16.19,.69,6.47,1.24,(95,96,93))
        box(x-1.92,level+5.65,16.19,.84,.32,1.43,(151,136,110),8)
        box(x,level+.53,16.23,1.69,2.7,.24,(27,42,46),8)
        box(x,level+3.19,16.29,2.2,.31,.59,(133,125,106),8)
        for j in range(-3,4):
            box(x+.228*j,level+.51,16.42,.067,2.71,.09,shore,8)
    quad((-193,level,-165),(148,level,-165),(148,level,174),(-193,level,174),(50,98,105),20)


def bridge_trim(pt,span,bays,y,r,levels):
    # Dressed keystones cast a narrow shadow over the second course.
    for j in range(bays):
        u=(j+.5)*span
        for side in (-1,1):
            for h,d,w in [(1.23,2.02,.41),(1.63,2.1,.095)]:
                quad(pt(u-span*.5,y+h,d*side),pt(u+span*.5,y+h,d*side),
                     pt(u+span*.5,y+h+w,d*side),pt(u-span*.5,y+h+w,d*side),
                     (79,86,84) if h<1.5 else (177,157,129),8)
            # Dark coping under the cap and regular parapet supports.
            for k in range(5):
                m=u+span*(k/5-.5)
                a,b,c=pt(m,y+1.12,side*2.01)
                box(a,b,c,.44,.68,.47,(148,137,115),8)
        for side in (-1,1):
            for level in range(levels):
                foot=y-level*(r+6)-1.71-r
                for k in range(17):
                    t0=(k+.024)*pi/17
                    t1=(k+.976)*pi/17
                    def p(t,w,d):
                        return pt(u+(r+w)*cos(t),foot+(r+w)*sin(t),side*d)
                    size=1.09 if k==8 else .78
                    tone=(201,171,118) if k==8 else (160,146,126)
                    quad(p(t0,-.03,2.13),p(t1,-.03,2.13),p(t1,size,2.13),p(t0,size,2.13),
                         shade(tone,.92+.09*cos(k*3.51)),8)
                    quad(p(t0,-.03,2.13),p(t1,-.03,2.13),p(t1,0,1.94),p(t0,0,1.94),(66,63,64),8)
                    quad(p(t0,size,2.13),p(t1,size,2.13),p(t1,size,1.94),p(t0,size,1.94),(186,164,132),8)
            for h,d,high,c in [(-.48,2.24,.21,(63,65,66)),(.75,2.04,.15,(186,165,130)),(.97,2.04,.09,(67,73,75))]:
                quad(pt(u-span*.5,y+h,d*side),pt(u+span*.5,y+h,d*side),
                     pt(u+span*.5,y+h+high,d*side),pt(u-span*.5,y+h+high,d*side),c,8)



def house(x,y,z,w,d,h,rich=False):
    c=choice([(126,112,100),(100,105,114),(112,103,101),(156,133,109),(108,89,84),(130,124,122)])
    roof=choice([(50,63,81),(78,69,71),(63,71,84),(86,68,67)])
    box(x,y-4,z,w,h+4,d,c)
    a=y+h
    box(x,a-.18,z,w+.38,.22,d+.36,shade(c,.69))
    peak=a+min(w,d)*U(.24,.47)
    w2,d2=w*.54,d*.54
    p=[(x-w2,a,z-d2),(x+w2,a,z-d2),(x+w2,a,z+d2),(x-w2,a,z+d2)]
    ridge=[(x-w*.31,peak,z),(x+w*.31,peak,z)]
    quad(p[0],p[1],ridge[1],ridge[0],roof,22 if district else 4)
    quad(p[2],p[3],ridge[0],ridge[1],shade(roof,1.37),22 if district else 4)
    for i in (0,1):quad(p[i],p[3-i],ridge[i],ridge[i],shade(c,.87),0)
    if rich or U(0,1)<.28:box(x+w*.28,peak-.8,z,.48,1.46,.48,shade(c,.83))
    close=terraces and -25<x<0 and 31<z<37
    hill=terraces and -125<x<-56 and 8<z<49 and w>3.18
    if district and not close:waterside(x,y,z,w,d,h,c,roof,peak)
    elif hill:hill_windows(x,y,z,w,d,h,c)
    if close:palazzo(x,y,z,w,d,h,c)
    for side in (-1,1):
        for i in range(max(2,int(w/1.85))):
            for j in range(min(4,math.floor(h/2.6))):
                if U(0,1)<.31:continue
                u=x+(i+.5)*w/max(2,int(w/1.85))-w/2
                t=a-1.95-j*2.62
                b=z+side*(d*.5+.047)
                light=U(0,1)<.22
                col=choice([(241,179,106),(228,158,83),(206,130,70)]) if light else (34,47,60)
                if close or hill or district:continue
                quad((u-.3,t,b),(u+.3,t,b),(u+.3,t+1.1,b),(u-.3,t+1.1,b),col,2 if light else 6)

def spire(x,y,z,r,h,bell=True):
    c=choice([(152,140,120),(119,128,133),(151,134,116)])
    teal=(53,90,106)
    box(x,y-4,z,r*1.72,h+4,r*1.72,c)
    a=y+h
    for v in (a-r*1.45,a):box(x,v,z,r*1.91,.36,r*1.91,shade(c,1.11))
    box(x,a+.32,z,1.48*r,1.27*r,1.48*r,(35,50,69))
    for i in (-1,1):
        for j in (-1,1):box(x+i*r*.728,a,z+j*r*.728,r*.23,1.7*r,r*.23,c)
        b=z+i*r*.755
        for side in [-.31,.31]:
            u=x+side*r
            quad((u-.12*r,a+.51*r,b),(u+.12*r,a+.51*r,b),(u+.12*r,a+1.31*r,b),(u-.12*r,a+1.31*r,b),(218,159,85),2)
    if district:belfry(x,y,z,r,h,bell,c)
    a+=1.64*r
    box(x,a-.24,z,r*1.96,.38,r*1.96,c)
    if bell:
        roundwork(x,a,z,r,[(0,1),(.33,1.08),(2.65*r,.105),(3.33*r,.01)],teal,4,8)
    else:
        roundwork(x,a,z,r,[(0,1.07),(.44,1.1),(.48+.45*r,1),(.48+.78*r,.78),(.48+r,.38),(.52+r,.15)],teal,4,16)
        roundwork(x,a+r,z,r,[(.5,.16),(.85,.18),(1.35,.11),(2.21,.015)],c,0,8)

def cypress(x,y,z,h):
    c=choice([(35,62,61),(32,50,49),(41,67,64)])
    noise=random.Random(f'{x:.3f}/{z:.3f}')
    if terraces:
        if ridge and -123<x<1 and -14<z<51:
            crown(x,y,z,h,c,noise)
        else:
            foliage(x,y,z,h,shade(c,.84),noise)
        return
    prev=None
    for dy,r in ((-.11,.02),(.14,.074),(.41,.103),(.71,.075),(.94,.035),(1,.005)):
        cur=[]
        for i in range(7):
            a=i*tau/7
            v=h*r*noise.uniform(.72,1.27)
            cur.append((x+cos(a)*v,y+(dy+noise.uniform(-.04,.04))*h,z+sin(a)*v))
        if prev:
            for i in range(7):
                quad(prev[i-1],prev[i],cur[i],cur[i-1],shade(c,noise.uniform(.78,1.13)+dy*.2),5)
        prev=cur

def town(x,z,r,y,s=1):
    mesa(x,z,r,r*.86,y,21)
    for i in range(10):
        a=i*tau/10+.38
        dx=x+r*.74*cos(a)
        dz=z+r*.63*sin(a)
        h=y-U(.4,6)
        w=r*U(.28,.42)
        house(dx,h,dz,w,w*.88,U(4,9)*s)
        if i%2==0:cypress(dx+r*.20,h,dz,U(3,7))
    for i in range(5):
        a=i*tau/5+.12
        house(x+cos(a)*r*.37,y+1.8,z+sin(a)*r*.33,r*.37,r*.35,U(6,10)*s,True)
    spire(x,y,z,min(3.8,r*.184),U(11,17)*s,r<15 and x!=-64 and z!=74)

def aqueduct(x,z,x2,z2,y,bays,levels=2):
    length=math.hypot(x2-x,z2-z)
    theta=math.atan2(z2-z,x2-x)
    vx,vz=cos(theta),sin(theta)
    span=length/bays
    r=span*.383
    c=(125,124,124)
    def pt(u,v,w):return (x+vx*u-vz*w,v,z+vz*u+vx*w)
    def beam(u,v,w,width,height,depth,shade_):
        a,b,d=pt(u,v,w)
        box(a,b,d,width,height,depth,shade_,axis=theta)
    for off,height,d,col in ((-.45,.52,4.45,(87,88,91)),(.09,.26,4.7,(162,148,131)),(.36,.71,4.04,c),(1.06,.17,4.23,(170,154,138))):
        beam(length*.5,y+off,0,length+.6,height,d,col)
    for j in range(bays+1):
        u=span*j
        color=shade(c,U(.83,.99))
        beam(u,-52,0,span-2*r,y+51.65,3.82,color)
        beam(u,-52,0,span*.11,y+47.9,4.48,shade(color,.85))
        beam(u,y+1.2,0,1.15,.41,4.2,(100,97,96))
        if j%2==1:
            beam(u,y+1.48,-1.58,.32,.98,.32,(43,49,59))
            beam(u,y+2.43,-1.58,.44,.69,.44,(247,178,98))
            a,b,d=pt(u,y+2.45,-1.58)
            roundwork(a,b,d,.29,[(0,.96),(.59,.95)],(245,173,92),2,6)
            beam(u,y+3.07,-1.58,.59,.18,.59,(54,60,71))
        for level in range(levels):
            top=y-level*(r+6)-.43
            foot=top-r-1.28
            beam(u,foot-.48,0,span-2*r+.76,.49,4.77,(160,143,124))
            if level:beam(u,top+.24,0,span,.77,4.21,(103,108,116))
            if j==bays:continue
            center=u+span*.5
            for k in range(16):
                def arc(t,rad,side):
                    return pt(center+rad*cos(t),foot+rad*sin(t),side)
                t0=k*pi/16
                t1=(k+1)*pi/16
                band=(1.14 if k in (7,8) else .81)
                for side in (-1,1):
                    face=side*1.96
                    a=arc(t0,r,face)
                    b=arc(t1,r,face)
                    d=arc(t0,r+band,face)
                    e=arc(t1,r+band,face)
                    quad(a,b,e,d,shade((146,136,124),U(.85,1.1)))
                    quad(d,e,pt(center+(r+band)*cos(t1),top,face),pt(center+(r+band)*cos(t0),top,face),shade(c,1 if side>0 else .81))
                quad(arc(t0,r,-1.96),arc(t1,r,-1.96),arc(t1,r,1.96),arc(t0,r,1.96),shade((58,66,82),1+.24*cos(t0)))
    if district:bridge_trim(pt,span,bays,y,r,levels)
    for j in (0,bays):
        a,b,d=pt(j*span,y,0)
        mesa(a,d,11,10,y-1.25)
        spire(a,y-1,d,2.7,6.5,False)

def fall(x,z,height,width):
    if terraces:
        for k in range(30):U(0,1)  # preserve the subsequent placement seed
        return
    for k in range(10):
        l=x-width*.5+k*width/10
        w=width/10*U(.94,1.3)
        a=U(.25,1.2)
        col=shade((129,182,185),U(.79,1.1))
        last=None
        for dy,offset in [(0,0),(-1,.35),(-4,.9),(-11,1.7),(-25,2.7),(-60,3.8)]:
            b=height+dy
            q=z-a-offset
            cur=((l,b,q),(l+w,b,q))
            if last:quad(*last,cur[1],cur[0],col,3)
            last=cur

def limestone_arcade(x,z,base,count,step):
    # Deep recesses and buttresses tie the red brick service street into the gorge.
    for k in range(count):
        a=x-k*step
        r=step*.372
        wall=(88,84,85)
        box(a,base-17,z+1.61,step,17,2.82,wall)
        box(a,base-.37,z+1.5,step+.01,.26,3.21,(92,92,91))
        box(a,base-.12,z+1.5,step+.01,.15,3.47,(147,134,111))
        box(a,base+.04,z+.12,step+.01,.43,.38,(105,104,101))
        box(a,base+.47,z+.12,step+.01,.15,.48,(135,124,107))
        b=base-r-1.1
        # Reveal, cut stone surround and archivolt.
        box(a,b-12,z+.17,2*r,12,.17,(21,34,45))
        for j in (-1,1):
            box(a+j*(r+.15),b-12,z,.31,12,.64,(78,78,81))
            box(a+j*(r+.15),b-.32,z,.53,.32,.82,(115,108,98))
        for i in range(13):
            def pt(i,t,depth):
                return a+t*cos(i*pi/13),b+t*sin(i*pi/13),z+depth
            quad((a,b,z+.16),pt(i,r,.16),pt(i+1,r,.16),(a,b,z+.16),(23,36,45))
            t=r+(.43 if i==6 else .28)
            quad(pt(i,r,-.28),pt(i+1,r,-.28),pt(i+1,t,-.28),pt(i,t,-.28),shade((124,114,103),U(.78,1.13)))
            quad(pt(i,r,.15),pt(i+1,r,.15),pt(i+1,r,-.28),pt(i,r,-.28),(48,49,54))
        for j in range(-3,4):
            box(a+j*.29,b-5,z+.015,.045,5.57,.065,(42,52,56))
        if k%2==0:
            u=a+step*.5
            box(u,base-.31,z,.53,1.15,.67,(78,80,85))
            box(u,base+.84,z,.66,.14,.79,(130,121,108))
            box(u,base+.97,z,.28,.43,.28,(249,188,117),2)
            box(u,base+1.40,z,.41,.1,.41,(55,51,50))
            roundwork(u,base+1.48,z,.234,[(0,1),(.18,.24),(.27,0)],(50,54,58),0,6)

def lodge(x,y,z,w,d,h):
    # Side windows are visible from below the steps, as well as the canal walk.
    wall=choice([(105,75,67),(94,77,76),(98,85,77)])
    trim=(146,128,110)
    box(x,y-1,z,w,h+1,d,wall)
    for v,offset,thick in [(0,.28,.45),(.52,.13,.13),(3,.15,.16),(h-.54,.14,.18),(h-.23,.36,.26)]:
        box(x,y+v,z,w+offset,thick,d+offset,shade(trim,.87))
    box(x,y+h,z,w+.51,.15,d+.51,(48,51,61))
    peak=y+h+1.18
    w2,d2=w*.54,d*.54
    p=[(x-w2,y+h+.1,z-d2),(x+w2,y+h+.1,z-d2),(x+w2,y+h+.1,z+d2),(x-w2,y+h+.1,z+d2)]
    for side in range(4):
        a,b=(x-w*.28,peak,z),(x+w*.28,peak,z)
        quad(p[side],p[(side+1)%4],b if side<2 else a,a if side in (0,3) else b,shade((53,62,74),[.97,1.18,1.3,.74][side]),4)
    box(x,peak,z,w*.62,.12,.18,(66,73,82))
    u=x+.21*w
    box(u,peak-.52,z-.44,.54,1.39,.5,(101,78,72))
    box(u,peak+.87,z-.44,.71,.15,.61,trim)
    for side in range(4):
        def panel(t,j,off,a,b,e,c,kind=0):
            u,v=[(t,-d/2-off),(-w/2-off,t),(t,d/2+off),(w/2+off,t)][side]
            box(x+u,y+j,z+v,a if side%2==0 else e,b,e if side%2==0 else a,c,kind)
        for i in (-1,0,1):
            t=i*1.67
            for j in (1.13,3.52):
                panel(t,j,.035,1.00,1.58,.11,(46,49,55))
                lit=U(0,1)<.34
                panel(t,j+.13,.12,.74,1.27,.09,(198,130,65) if lit else (26,43,55),2 if lit else 0)
                panel(t,j+.08,.19,.063,1.38,.055,(48,49,51))
                panel(t,j+.86,.19,.81,.058,.05,(48,49,51))
                panel(t,j-.05,.15,1.25,.14,.36,trim)
                panel(t,j+1.56,.10,1.16,.17,.21,shade(trim,.77))
    for sign in (-1,1):
        box(x+sign*(w*.5-.11),y+.45,z-d*.5-.12,.13,h-.61,.13,(50,61,60))

def service_street():
    for i in range(3):
        x=-5.8-5.84*i
        z=24.7+2.6*i
        y=-1.4-.84*i
        mesa(x,z,6.36,6.2,y-.78,14)
        box(x,y-20,z,6.2,20,7.4,(75,73,76))
        box(x,y-.36,z,6.5,.38,7.74,(113,109,100))
        if i<2:lodge(x,y,z,5.32,5.31,6.13)
        else:
            for j in range(4):cypress(x+U(-1.8,1.8),y,z+U(-2,2),U(4.3,7))
        cypress(x+1.51,y,z-3.16,U(3.2,5.4))
        cypress(x+.12,y,z-3.21,U(2.4,3.5))
    limestone_arcade(-6.55,16.42,-2.8,3,4.15)
    if terraces:quayside()
    else:limestone_arcade(-18.95,24.16,-5.76,1,4.15)
    box(-11.22,-8.2,20.4,12.43,5.21,5.62,(57,68,73))
    box(-14.72,-5.0,23.2,5.83,1.77,4.26,(62,66,73))
    for i in range(5):
        x=-6-i*4.1
        house(x,-2.5,34+U(-2,2),5.4,5.8,U(7,11))
        mesa(x,34,5,5,-3,10)
    spire(-13,0,36.5,2.16,12,False)


def spillway():
    # The western falls share a stone intake. Keep the flowing face in front
    # of the whole cliff, including the toe, when seen from either end of the canal.
    stone=(108,113,114)
    cap=(162,146,120)
    iron=(62,78,79)
    box(-65.46,-41,30.71,18.2,45.13,8.26,stone)
    box(-65.46,3.49,30.68,18.7,.55,8.86,cap)
    box(-65.46,4.03,30.71,18.66,.20,8.90,iron)
    box(-65.46,4.19,30.71,18.66,.17,8.90,cap)
    for x in (-74.51,-68.49,-62.47,-56.45):
        box(x,-42,26.44,1.25,47.13,1.62,stone)
        for h in (4.87,3.31,-2.71,-10.92):
            box(x,h,26.41,1.57,.36,1.95,cap)
        box(x,5.20,26.5,1.08,.18,1.17,iron)
        box(x,5.37,26.5,.65,.78,.68,iron,8)
        for j in (-1,1):
            box(x+j*.25,5.39,26.12,.085,.77,.11,iron,8)
        box(x,5.43,26.13,.41,.64,.16,(202,143,81),2)
        box(x,6.13,26.49,.97,.18,1.02,iron,8)
    rand=random.Random(290)
    for x in (-71.5,-65.48,-59.46):
        box(x,4.31,28.36,3.26,.80,4.28,(51,72,76))
        box(x,5.11,28.36,3.54,.23,4.37,cap)
        for j in (-1,1):
            box(x+j*1.44,4.16,26.28,.28,.95,.68,cap)
            box(x+j*1.42,3.98,26.09,.42,.24,1.13,iron)
        for j in range(-5,6):box(x+j*.22,4.41,26.15,.06,.71,.11,iron,8)
        box(x,4.29,26.04,2.63,.17,1.11,(157,188,186),3)
        # Connected ribbons, with irregular thin highlights and narrower threads.
        for i in range(17):
            width=.15 if i<16 else 2.4
            u=x-1.20+i*.15 if i<16 else x-1.2
            shift=rand.uniform(.09,.23) if i<16 else 0
            tone=rand.uniform(.84,1.12) if i<16 else .74
            prev=None
            for y,z in [(4.47,25.89),(4.39,25.42),(4.02,25.07),(3.15,24.78),
                        (-.35,24.45),(-4,24.31),(-12,23.91),(-23,22.37),(-41,20.81)]:
                s=shift*min(1,(4.48-y)*.92)
                a=u+max(0,3-y)*.015
                b=a+width*(1+min(.45,max(0,4-y)*.052))
                cur=((a,y,z-s),(b,y,z-s))
                if prev:
                    col=shade((119,166,173),tone*(1.29 if y>3 else 1))
                    quad(*prev,cur[1],cur[0],col,23 if district else 3)
                prev=cur
    # Side parapets extend up to the older intake.
    for x in (-74.48,-56.51):
        box(x,4.36,30.7,.46,.63,8.2,stone)
        box(x,4.98,30.7,.71,.18,8.39,cap)

def hill_windows(x,y,z,w,d,h,c):
    trim=shade(c,1.29)
    box(x,y+h-.44,z,w+.36,.14,d+.34,trim,8)
    box(x,y+h-2.85,z,w+.17,.14,d+.22,trim,8)
    for nx,nz in ((-1,0),(0,-1),(1,0)):
        for j in range(min(3,int(h/2.53))):
            for side in (-1,1):
                t=side*w*.222
                a=x+nz*t+nx*(w/2+.056)
                b=z+nx*t+nz*(d/2+.056)
                level=y+h-j*2.53-2.21
                lit=(round(2*x+3*z)+j+side+nx)%8==0
                glazed_panel(a,level,b,(nx,nz),lit,.71,1.22)
                box(a,level-.13,b,.27 if nx else .96,.12,.96 if nx else .27,trim,8)


def limits():
    peaks()
    quad((-190,-40,-160),(144,-40,-160),(144,-40,169),(-190,-40,169),(77,125,137),7)
    for k in range(29):
        t=k*tau/29
        r=U(102,125)
        x=-36+r*cos(t)
        z=r*.83*sin(t)
        height=U(2,31) if z<0 else U(-6,14)
        if z<-50 and -36<x<9:height=min(height,8)
        mesa(x,z,U(13,26),U(12,22),height,16)
    # Several inhabited spurs, with uninterrupted wedges of open sky and ravine.
    for args in [(-75,75,17,16,1.32),(-29,86,13,5,.8),(9,74,12,13,1.05),
                 (-110,16,13,6,.9),(47,24,15,3,1.15),(62,-10,12,14,.91),
                 (-39,-76,13,10,1.02),(-96,-69,17,15,.96),(13,-73,12,7,.84)]:
        town(*args)
    aqueduct(-112,34,21,66,11.4,10)
    aqueduct(-125,-60,-35,-69,12.5,7,1)
    aqueduct(44,-49,42,56,7.4,8,1)
    for x,z,r,y in [(-98,36,13,5),(-81,41,9,-1),(-59,45,8,-9),(-33,53,9,-12),(-8,60,12,-8),
                    (-80,-54,9,10),(-48,-64,12,-1),(-28,-64,11,-5),(30,-31,14,6),(40,10,12,-3)]:
        mesa(x,z,r,r,y)
    # Belvedere, water intake and falls on the near side of the great supply bridge.
    town(-73,39,11.2,6,.96)
    mesa(-67,36,11.8,8.9,4.1,26)
    box(-66,1.4,35,17,3.1,9,(116,120,119))
    box(-66,4.4,35,17.6,.42,9.5,(161,149,120))
    for u in (-73,-70,-67,-64,-61,-58):
        box(u,-13,31,1.03,17.32,2.13,(95,92,90))
        box(u,4.8,30.66,1.16,.41,1.21,(117,112,110))
    for x,z,h,w in [(-71.56,30.1,4.6,1.72),(-65.4,30.1,4.6,1.76),(-59.46,30.1,4.6,1.74)]:
        box(x,h-.4,z+1,w+.82,.53,3.5,(81,93,98))
        fall(x,z-.53,h,w)
    for x,z,r,y in [(-100,-37,11,14),(-108,-8,18,17),(-102,14,11,4),(-86,26,12,3),
                    (-62,30,9,-10),(-37,38,10,-21),(-24,43,10,-9),(24,14,8,5),(29,-16,6,-4),
                    (14,-56,10,3),(-62,-55,11,-1),(-43,-55,8,-6)]:
        mesa(x,z,r,r*.76,y,20)
        for j in range(5):
            cypress(x+U(-.64,.64)*r,y-.25,z+U(-.5,.5)*r,U(2.3,6.5))
    if terraces:spillway()
    if district:plunge_pool()
    service_street()
    if ridge:garden()
    for x,z,r,y in [(-22,9,5,-7.7),(-32,10,7,-6.85),(-44,10,9,-7),(-52,9,7,-9),(-8,13,5,-9)]:
        mesa(x,z,r,r*.83,y,17)
    for x in (-28,-36,-44,-52):
        box(x,-36,11.6,7.99,29.6,2.9,(65,77,87))
        box(x,-6.6,11.6,8.03,.4,3.38,(102,109,108))
        box(x-3.4,-36,12,1.3,29.4,4.1,(77,88,93))
    # Bridge above the service district, continuing behind the lantern dome.
    for x in (-38,-23,0,15):
        mesa(x,-49,8,5,U(-9,-4),14)

def noise():
    g=np.random.default_rng(39512)
    y,x=np.mgrid[0:512,0:512]/512
    grid=sum(map_coordinates(g.standard_normal((n,n)),[y*n,x*n],order=3,mode='grid-wrap')*(n/6)**-.66 for n in [6,12,24,48,96,192,384])
    return np.clip(128+34*(grid-grid.mean())/grid.std(),0,255).astype('uint8').tobytes()

def shore_field(points,kind):
    """Distance from water to the actual intersections of the two triangles of each quad."""
    from scipy.ndimage import distance_transform_edt
    size=768
    field=np.ones((size,size),dtype=bool)
    pts=points[(kind!=20)&(kind!=21)&(kind!=23)]
    pts=pts[(pts[:,:,1].min(axis=1)<-10.4)&(pts[:,:,1].max(axis=1)>-10.4)]
    for tri in ((0,1,2),(0,2,3)):
        for a,b,c in pts[:,tri,:]:
            cuts=[]
            for p,q in ((a,b),(b,c),(c,a)):
                if (p[1]<-10.4)==(q[1]<-10.4):continue
                hit=p+(q-p)*((-10.4-p[1])/(q[1]-p[1]))
                cuts.append((hit[[0,2]]+[124,92])*(size/160))
            if len(cuts)!=2:continue
            u,v=cuts
            n=int(max(abs(u-v)))+2
            path=np.linspace(u,v,n).astype(int)
            path=path[((path>=0)&(path<size)).all(axis=1)]
            field[path[:,1],path[:,0]]=False
    return np.clip(distance_transform_edt(field)*(160/size)*64,0,255).astype('u1').tobytes()



def write_district(f):
    """Pack whole quads into contiguous cells so Unity can cull them before vertex shading."""
    vertex_format=np.dtype([('p','<f4',3),('rgb','u1',3),('kind','u1'),('uv','<f4',2)])
    records=np.frombuffer(data,dtype=vertex_format).reshape(-1,4)
    p=records['p']
    x,y,z=p.mean(axis=1).T
    east=np.clip(np.floor((x+139)/39),0,4).astype(int)
    north=np.clip(np.floor((z+106)/39),0,4).astype(int)
    cells=1+east+5*north
    cells[records['kind'][:,0]==20]=0  # water spans the gorge
    order=np.argsort(cells,kind='stable')
    f.write(records[order].tobytes())
    sizes=np.bincount(cells)
    sizes=sizes[sizes!=0]*4
    f.write(struct.pack('<i',len(sizes)))
    f.write(sizes.astype('<i4').tobytes())
    f.write(shore_field(p,records['kind'][:,0]))


if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('output',type=Path)
    parser.add_argument('--terraces',type=float,metavar='RETURN_LIGHT',
                        help='second study with stair light intensity in [0,60]')
    parser.add_argument('--ridge',action='store_true',help='third study, with --terraces')
    parser.add_argument('--escarpment',action='store_true',help='refine sanctuary cliff silhouettes, with --ridge')
    parser.add_argument('--district',action='store_true',help='inhabited gorge and tailwater, with --escarpment')
    args=parser.parse_args()
    district=args.district
    if district and not args.escarpment:parser.error('--district needs --escarpment')
    escarpment=args.escarpment
    if escarpment and not args.ridge:parser.error('--escarpment needs --ridge')
    ridge=args.ridge
    if ridge and args.terraces is None:parser.error('--ridge needs --terraces')
    terraces=args.terraces is not None
    if terraces and not 0<=args.terraces<=60:parser.error('return light must be in [0,60]')
    limits()
    assert len(data)%96==0
    with args.output.open('xb') as f:
        f.write(struct.pack('<ii8f',202014 if district else 202013 if terraces else 202012,len(data)//24,-.045,.083,-.995,.91,.00755,.90,.854,1 if ridge else .81))
        if terraces:f.write(struct.pack('<f',args.terraces))
        f.write(noise())
        if district:write_district(f)
        else:f.write(data)
    print('triangles',len(data)//48,'bytes',args.output.stat().st_size)
