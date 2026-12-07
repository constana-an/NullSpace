"""NULL SPACE 前几章细节件返修生成器。"""
from pathlib import Path
from math import sin,cos,pi,tau,sqrt
import sys,bpy
from mathutils import Vector
P=Path(__file__).resolve().parent
sys.path.insert(0,str(P.parent/"EarlyChapterDetails"))
from r1_pipeline import configure, mat, run
configure(P,"Early")

def box(name,xyz,size,k,b=.003,rz=0):
    bpy.ops.mesh.primitive_cube_add(size=1,location=xyz); o=bpy.context.object; o.name=name
    o.scale=size; bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    if b:
        m=o.modifiers.new('Rollover','BEVEL');m.width=min(b,min(size)*.21);m.segments=1
        bpy.ops.object.modifier_apply(modifier=m.name)
    o.rotation_euler.z=rz; o.data.materials.append(mat(k));return o
def geom(name,vs,fs,ks):
    md=bpy.data.meshes.new(name); md.from_pydata(vs,[],fs);md.update()
    o=bpy.data.objects.new(name,md);bpy.context.collection.objects.link(o)
    keys=list(dict.fromkeys(ks))
    for k in keys:md.materials.append(mat(k))
    for f,k in zip(md.polygons,ks):f.material_index=keys.index(k)
    return o
def turn(name,xyz,profile,k,N=24,ratio=1,axis='z',bands=None):
    def T(x,y,z): return (x,y,z) if axis=='z' else (x,-z,y) if axis=='y' else (z,y,-x)
    vs=[tuple(a+b for a,b in zip(T(r*cos(i*tau/N),ratio*r*sin(i*tau/N),h),xyz)) for r,h in profile for i in range(N)]
    fs=[];ks=[]
    for i in range(len(profile)-1):
        for j in range(N):
            a=i*N+j; b=i*N+(j+1)%N
            fs.append((a,b,b+N,a+N));ks.append((bands or {}).get(i,k))
    fs+=[tuple(reversed(range(N))),tuple(range(len(vs)-N,len(vs)))];ks += [k,k]
    return geom(name,vs,fs,ks)
def tube(name,points,rs,k,N=6,bands=None,braid=False):
    ps=list(map(Vector,points));vs=[];fs=[];ks=[];v=None
    for i,p in enumerate(ps):
        t=(ps[min(i+1,len(ps)-1)]-ps[max(0,i-1)]).normalized()
        v=(v-t*v.dot(t)).normalized() if v is not None else t.cross(Vector((0,0,1) if abs(t.z)<.91 else (0,1,0))).normalized(); w=t.cross(v)
        r=rs if isinstance(rs,(int,float)) else rs[i]
        vs.extend(p+r*(v*cos(j*tau/N)+w*sin(j*tau/N)) for j in range(N))
    for i in range(len(ps)-1):
        for j in range(N):
            fs.append((i*N+j,i*N+(j+1)%N,(i+1)*N+(j+1)%N,(i+1)*N+j))
            ks.append((bands or {}).get(i,k))
    fs+=[tuple(reversed(range(N))),tuple(range(len(vs)-N,len(vs)))]
    return geom(name,vs,fs,ks+[k,k])
def vent():
    box('Pressed solid grille backing',(0,-.008,.112),(.449,.017,.224),'ArtNavy',.004)
    for x in (-.210,.210):
        box('Stamped fixing edge',(x,-.022,.112),(.029,.016,.218),'ArtIvory',.004)
    for z in (.016,.207):
        box('Horizontal return',(0,-.021,z),(.402,.021,.025),'ArtIvory',.003)
    box('Central fold',(0,-.020,.112),(.017,.018,.174),'ArtSalmon',.002)
    for x in (-.10,.10):
        for i in range(5):
            o=box('Rolled louvre',(x,-.022,.054+i*.028),(.170,.017,.012),'ArtIvory',.002)
            o.rotation_euler.x=-.40
    for x in (-.210,.210):
        for z in (.041,.181):
            turn('Fixing stud',(x,-.027,z),[(.0045,-.003),(.006,.003),(.004,.005)],'ArtNavy',8,axis='y')

def repair():
    # Fixed storage board, non-interactive, docks a folded cable, not an active socket.
    box('Wall-mounted maintenance board',(0,-.011,.155),(.394,.022,.310),'ArtIvory',.004)
    for x in (-.179,.179):
        box('Inset vertical mounting bar',(x,-.028,.155),(.021,.017,.260),'ArtMid',.003)
    for z in (.087,.220):
        box('Anchored cable bridge',(-.030,-.038,z),(.150,.038,.034),'ArtSalmon',.004)
    # Lay the wound service lead around two stops like a soft oval, with a short tucked end.
    pts=[]
    for i in range(81):
        t=i/80;a=t*tau*3.6
        pts.append((-.031+(.098-.010*t)*cos(a),-.066-.037*t,.157+(.076-.004*t)*sin(a)))
    tube('Folded navy service cable',pts,.0070,'ArtNavy',7)
    # A diagonal elastic keeper spans the coil without relying on signal color.
    tube('Peach retaining web',[(.036,-.052,.231),(.028,-.091,.202),(.008,-.110,.163),
         (-.016,-.103,.124),(-.041,-.051,.087)],.009,'ArtPeach',8)
    box('Shallow fixed wall brace',(.138,-.024,.153),(.024,.012,.153),'ArtMid',.002)
    for z in (.098,.208):
        turn('Two wall brace fasteners',(.138,-.029,z),[(.006,-.003),(.007,.001),(.005,.004)],
             'ArtNavy',10,axis='y')

def cactus():
    # A warm ochre pot with navy band, softly rounded polygonal lobes but strictly flat game colors.
    pot=turn('Comic terracotta pot',(0,0,0),
         [(.105,0),(.115,.010),(.128,.024),(.150,.112),(.155,.126),(.156,.143),(.148,.150),
          (.136,.150),(.132,.139),(.127,.124),(.107,.111),(.050,.109),(.008,.108)],
         'ComicOchre',26,bands={0:'ComicInk',3:'ComicNavy',4:'ComicNavy',5:'ComicInk',8:'ComicInk',9:'ComicInk',10:'ComicInk',11:'ComicInk'})
    pot.data.polygons[-1].material_index=list(pot.data.materials).index(mat('ComicInk'))
    # Belly ellipse along a centerline: lens-shaped paddles face -Y.
    les=[((-.003,.006,.098),(-.020,.0,.358),.087,.034,'ComicLeaf'),
         ((-.026,.000,.253),(-.136,-.001,.422),.071,.030,'ComicLeafShade'),
         ((.019,.003,.262),(.141,.014,.398),.067,.029,'ComicLeaf'),
         ((-.116,-.002,.356),(-.120,-.012,.476),.050,.024,'ComicLeaf')]
    for idx,(o,t,w,d,k) in enumerate(les):
        a=Vector(o); b=Vector(t); v=(b-a).normalized()
        side=Vector((v.z,0,-v.x)).normalized();back=v.cross(side).normalized()
        shape=[(.08,.30),(.20,.74),(.40,1.),(.64,.97),(.84,.71),(.96,.39),(1.0,.13)]
        N=18;vs=[];fs=[];ks=[]
        for z,r in shape:
            for i in range(N):
                theta=i*tau/N;pos=a.lerp(b,z)+r*(w*cos(theta)*side+d*sin(theta)*back)
                vs.append(tuple(pos))
        for j in range(len(shape)-1):
            for i in range(N):
                u=j*N+i;l=j*N+(i+1)%N
                fs.append((u,l,l+N,u+N))
                ks.append('ComicLeafShade' if (i%N in (0,1,2,3) and k=='ComicLeaf') else k)
        fs += [tuple(reversed(range(N))),tuple(range(len(vs)-N,len(vs)))];ks += [k,k]
        geom('Clear-line prickly pear pad',vs,fs,ks)
        for tz,offset in ((.32,-.26),(.49,.24),(.65,-.34),(.76,.21)):
            p=a.lerp(b,tz)+side*w*offset
            # Cream areoles are small flat shapes pressed into the pad rather than real sharp needles.
            p.y-=d*(.95 if tz<.72 else .80)
            turn('Cream areole',tuple(p),[(.0057,-.001),(.0065,.0030),(.004,.0045)],
                 'ComicCream',9,axis='y')
def flask():
    # Teacher's tall institutional thermos and a matching enamel cup: no labels or interaction cue.
    x=-.059
    turn('Rolled painted steel thermos',(x,.020,0),
         [(.041,0),(.059,.006),(.062,.015),(.056,.025),(.055,.040),(.057,.204),(.052,.252),
          (.046,.269),(.036,.276),(.035,.291),(.038,.302),(.039,.321),(.036,.327),(.031,.330)],
         'SchoolSteel',30,bands={0:'SchoolRubber',1:'SchoolRubber',2:'SchoolAlu',5:'SchoolEnamel',
                  7:'SchoolAlu',8:'SchoolRubber',9:'SchoolAlu',10:'SchoolEnamel',11:'SchoolEnamel',12:'SchoolEnamel'})
    tube('Green handle spine',[(x-.046,.019,.251),(x-.076,.021,.243),(x-.087,.022,.222),
         (x-.086,.023,.134),(x-.073,.021,.114),(x-.050,.021,.110)],.009,'SchoolSteel',9,bands={0:'SchoolAlu',4:'SchoolAlu'})
    turn('Matching service cup',(.071,-.027,0),
         [(.034,0),(.043,.004),(.046,.012),(.051,.070),(.051,.079),(.047,.082),(.043,.078),
          (.041,.064),(.037,.025),(.033,.014),(.005,.013)],'SchoolEnamel',26,
         bands={2:'SchoolSteel',3:'SchoolSteel',4:'SchoolRubber',5:'SchoolRubber',8:'SchoolSteel'})
    tube('Small enamel loop',[(.118,-.027,.066),(.135,-.027,.066),(.145,-.026,.055),
        (.143,-.026,.037),(.124,-.027,.030),(.113,-.027,.031)],.0064,'SchoolEnamel',8,bands={2:'SchoolSteel'})

def stone():
    box('Dark stone specimen plinth',(0,0,.024),(.379,.279,.048),'StoneDark',.008)
    contour=[]
    for i in range(7):
        x=-.159+i*.046
        contour += [(x,-.083),(x+.007,-.088),(x+.014,-.074),(x+.024,-.068),(x+.034,-.072),(x+.041,-.084)]
    contour += [(.164,-.084),(.167,.092),(-.159,.092)]
    V=[(x,y,z) for z in (.043,.196) for x,y in contour]
    count=len(contour)
    F=[(i,(i+1)%count,(i+1)%count+count,i+count) for i in range(count)]
    F += [tuple(reversed(range(count))),tuple(range(count,count*2))]
    geom('Seven incised flutes in one limestone block',V,F,['StoneLight']*len(F))
    box('Honed bevel-cap cut from same block',(.004,.005,.205),(.350,.199,.024),'StoneLight',.006)

PROPS={'C1_ServiceVent':vent,'C2_ConveyorCableRack':repair,'C3_ComicPricklyPear':cactus,'C4_TeacherFlask':flask,'C5_FlutedStoneSample':stone}
WALL={'C1_ServiceVent','C2_ConveyorCableRack'}

if __name__=="__main__": run(PROPS,WALL)
