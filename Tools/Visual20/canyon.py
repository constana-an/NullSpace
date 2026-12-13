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

rng=random.Random(81502)
U,choice=rng.uniform,rng.choice
data=bytearray()
vertex=struct.Struct('<fffBBBBff')

def shade(c,f):
    return tuple(max(0,min(255,round(x*f))) for x in c)

def quad(a,b,c,d,color,kind=0,scale=1):
    # world aligned texture coordinates across contiguous stone courses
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
                    quad(prev[i-1],prev[i],cur[i],cur[i-1],[light,light,dark,dark],6)
            prev=cur

def mesa(x,z,rx,rz,y,detail=16,stone=(59,69,79)):
    # Interlocking fault faces and strata, with projecting crowns and recessed joints.
    angles=[(i+U(-.18,.18))*tau/detail for i in range(detail)]
    rocks=[(cos(a)*U(.85,1.16),sin(a)*U(.88,1.16),U(-1,.4),U(.72,1.12)) for a in angles]
    prev=None
    for dy,rr in ((0,.89),(-1.25,.98),(-4,1),(-4.4,.965),(-10,.99),(-16,1.08),(-16.65,1.02),(-30,1.13),(-52,1.4),(-88,1.5)):
        cur=[(x+rx*dx*rr+dy*.026,y+dy+noise,z+rz*dz*rr+dy*.018) for dx,dz,noise,_ in rocks]
        for i,(dx,dz,_,f) in enumerate(rocks):
            if prev:
                col=shade(stone,f*(.88+.26*dx+.1*dz)*U(.92,1.10))
                if dy in (-4.4,-16.65):col=shade(col,.64)
                quad(prev[i-1],prev[i],cur[i],cur[i-1],col,1)
            else:quad((x,y,z),cur[i-1],cur[i],(x,y,z),shade(stone,1.15),1)
        prev=cur
        if y+dy < -48:break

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
    quad(p[0],p[1],ridge[1],ridge[0],roof,4)
    quad(p[2],p[3],ridge[0],ridge[1],shade(roof,1.37),4)
    for i in (0,1):quad(p[i],p[3-i],ridge[i],ridge[i],shade(c,.87),0)
    if rich or U(0,1)<.28:box(x+w*.28,peak-.8,z,.48,1.46,.48,shade(c,.83))
    for side in (-1,1):
        for i in range(max(2,int(w/1.85))):
            for j in range(min(4,math.floor(h/2.6))):
                if U(0,1)<.31:continue
                u=x+(i+.5)*w/max(2,int(w/1.85))-w/2
                t=a-1.95-j*2.62
                b=z+side*(d*.5+.047)
                light=U(0,1)<.22
                col=choice([(241,179,106),(228,158,83),(206,130,70)]) if light else (34,47,60)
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
    for j in (0,bays):
        a,b,d=pt(j*span,y,0)
        mesa(a,d,11,10,y-1.25)
        spire(a,y-1,d,2.7,6.5,False)

def fall(x,z,height,width):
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
    limestone_arcade(-18.95,24.16,-5.76,1,4.15)
    box(-11.22,-8.2,20.4,12.43,5.21,5.62,(57,68,73))
    box(-14.72,-5.0,23.2,5.83,1.77,4.26,(62,66,73))
    for i in range(5):
        x=-6-i*4.1
        house(x,-2.5,34+U(-2,2),5.4,5.8,U(7,11))
        mesa(x,34,5,5,-3,10)
    spire(-13,0,36.5,2.16,12,False)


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
    service_street()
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

if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('output',type=Path)
    args=parser.parse_args()
    limits()
    assert len(data)%96==0
    with args.output.open('xb') as f:
        f.write(struct.pack('<ii8f',202012,len(data)//24,-.045,.083,-.995,.91,.00755,.90,.854,.81))
        f.write(noise())
        f.write(data)
    print('triangles',len(data)//48,'bytes',args.output.stat().st_size)
