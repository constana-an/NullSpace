"""V5 garden prototype. Run inside the Blender application with -b --factory-startup."""
import bpy, math, json, random, sys
from mathutils import Vector
from math import sin,cos,pi,radians,atan2,hypot
from pathlib import Path
P=Path(__file__).resolve().parent
bpy.ops.wm.read_factory_settings(use_empty=True)
S=bpy.context.scene
S.name='01 Garden | Broken'
S.unit_settings.system='METRIC'
S.render.engine='CYCLES'
S.cycles.samples=5
S.cycles.use_denoising=True
S.cycles.max_bounces=3
S.cycles.diffuse_bounces=2
S.render.resolution_percentage=100
S.render.resolution_x=1600
S.render.resolution_y=900
S.view_settings.view_transform='AgX'
S.view_settings.look='AgX - Medium High Contrast'
S.world=bpy.data.worlds.new('Porcelain')
S.world.use_nodes=True
bg=S.world.node_tree.nodes.get('Background')
bg.inputs[0].default_value=(.84,.91,1,1)
bg.inputs[1].default_value=.91
random.seed(23)
M={}
for n,c in [('wall','f6f2df'),('jade','7b9988'),('clay','c9c3af'),('timber','815444'),('tile','3c5058'),('water','69a4a4'),('bronze','c9924b'),('signal','d35431')]:
    m=bpy.data.materials.new(n);m.use_nodes=True
    rgb=tuple((int(c[j:j+2],16)/255)**2.2 for j in (0,2,4))+(1.,)
    m.diffuse_color=rgb
    node=m.node_tree.nodes.get('Principled BSDF')
    node.inputs['Base Color'].default_value=rgb
    node.inputs['Roughness'].default_value=.16 if n=='water' else .69
    M[n]=m
K={}
def group(n):
    global G
    if n not in K:
        K[n]=bpy.data.collections.new(n)
        S.collection.children.link(K[n])
    G=K[n]
group('00 Cameras & sun')
def obj(n,data,pos):
    o=bpy.data.objects.new(n,data);G.objects.link(o);o.location=pos
    return o
sun=bpy.data.lights.new('Morning','SUN');sun.energy=3.0;sun.angle=.19;sun.color=(1,.88,.69)
obj('Morning',sun,(0,0,25)).rotation_euler=(.5,-.67,-.15)
def mesh(n,v,f,m,p=(0,0,0)):
    d=bpy.data.meshes.new(n);d.from_pydata(v,[],f);d.update();d.materials.append(M[m])
    o=obj(n,d,p);o['zone']=G.name;return o
def solid(n,pts,z1,z2,m,p=(0,0,0)):
    l=len(pts)
    a=sum(x*y2-y*x2 for (x,y),(x2,y2) in zip(pts,pts[1:]+pts[:1]))
    if a<0:pts=pts[::-1]
    return mesh(n,[(x,y,z) for z in (z1,z2) for x,y in pts],[tuple(reversed(range(l))),tuple(range(l,2*l))]+[(i,(i+1)%l,(i+1)%l+l,i+l) for i in range(l)],m,p)
def box(n,x,y,z,w,d,h,m='wall',ang=0):
    a,b=w/2,d/2
    o=solid(n,[(-a,-b),(a,-b),(a,b),(-a,b)],-h/2,h/2,m,(x,y,z));o.rotation_euler.z=ang;return o
def span(n,a,b,z,w,h,m):
    x,y=a;u,v=b;return box(n,(x+u)/2,(y+v)/2,z,hypot(u-x,v-y),w,h,m,atan2(v-y,u-x))
def tube(n,a,b,r,m,k=8,t=None):
    a,b=Vector(a),Vector(b);q=b-a
    v=[(cos(i*2*pi/k)*rad,sin(i*2*pi/k)*rad,z) for z,rad in [(-q.length/2,r),(q.length/2,r if t is None else t)] for i in range(k)]
    o=mesh(n,v,[tuple(reversed(range(k))),tuple(range(k,2*k))]+[(j,(j+1)%k,(j+1)%k+k,j+k) for j in range(k)],m,(a+b)/2)
    o.rotation_euler=q.to_track_quat('Z','Y').to_euler();return o
def rock(n,x,y,z,w,d,h,m='clay',k=8):
    v=[]
    for i,(r,dz) in enumerate([(.72,0),(1,.33),(.69,.81),(.4,1)]):
        for j in range(k):
            a=2*pi*j/k+.18*i;b=r*random.uniform(.83,1.11)
            v.append((w*b*cos(a),d*b*sin(a),dz*h))
    return mesh(n,v,[tuple(reversed(range(k))),tuple(range(3*k,4*k))]+[(i*k+j,i*k+(j+1)%k,(i+1)*k+(j+1)%k,(i+1)*k+j) for i in range(3) for j in range(k)],m,(x,y,z))
def tree(x,y,z=0,h=4):
    tube('Trunk',(x,y,z),(x+.2,y,z+h*.84),.14,'timber',7,.07)
    for i in range(4):
        a=i*2.4;u,v=x+.22*h*cos(a),y+.2*h*sin(a);zz=z+h*(.52+.12*i)
        tube('Bough',(x+.1,y,zz-.8),(u,v,zz+.15),.075,'timber',6,.04)
        rock('Crown',u,v,zz,.32*h,.3*h,.26*h,'jade')
def wall(a,b,h=3,z=0):
    span('A02 Lime wall',a,b,z+h/2,.28,h,'wall')
    span('Foot',a,b,z+.14,.32,.28,'clay')
    span('Coping',a,b,z+h,.5,.15,'tile')
    span('Ridge',a,b,z+h+.1,.24,.13,'tile')
def panel(name,x,y,z,w,h,d,m='wall'):
    return box(name,x,y,z,w,d,h,m)
def portal(n,x,y,z,r,sides=40,wallmat='wall',rim='bronze',ext=2.55,depth=.28):
    # z is axis height. A real aperture, with jambs cut to the inner arc.
    def strip(name,ri,ro,d,m):
        v=[];f=[]
        for i in range(sides):
            a=pi/2+(2*i+1)*pi/sides
            for s in (-1,1):
                for j in (ri,ro):
                    b=j/max(abs(cos(a)),abs(sin(a))) if j==ext else j/cos(pi/sides)
                    v.append((b*cos(a),s*d/2,b*sin(a)))
        for i in range(sides):
            a=i*4;b=(a+4)%len(v)
            for u,t in [(0,1),(1,3),(3,2),(2,0)]:f.append((a+u,a+t,b+t,b+u))
        return mesh(name,v,f,m,(x,y,z))
    # hit all four square corners exactly for frame
    if sides%8==0 and sides!=8:sides+=4
    frame=strip(n+' surround',r+.13,ext,depth,wallmat)
    ring=strip(n+' ring',r,r+.13,depth+.08,rim)
    return ring
def roof(x,y,z,w,d,rise=1.2,rot=0):
    # Four courses of swept hip roof. Ridge follows local X.
    v=[];f=[];k=8;W=w/2;D=d/2;ridge=max(.12,W-.83*D)
    for l in range(4):
        t=[0,.08,.56,1][l];a=W*(1-t)+ridge*t;b=D*(1-t)+.055*t
        for dx,dy in [(-a,-b),(0,-b),(a,-b),(a,0),(a,b),(0,b),(-a,b),(-a,0)]:
            lift=.24*(1-t)**3 if dx and dy else 0
            v.append((dx,dy,rise*t**1.55+lift))
    f.append(tuple(reversed(range(k))))
    for j in range(3):
        for i in range(k):
            a=j*k+i;b=j*k+(i+1)%k;f.append((a,b,b+k,a+k))
    f.append(tuple(range(24,32)))
    o=mesh('C02 Swept roof',v,f,'tile',(x,y,z));o.rotation_euler.z=rot
    box('C02 Ridge',x,y,z+rise+.06,ridge*2+.24,.18,.16,'tile',rot)
    box('C02 Eave',x,y,z-.05,w-.6,d-.6,.14,'timber',rot)
def rail(a,b,z):
    x,y=a;u,v=b
    span('C05 Handrail',a,b,z+1,.115,.1,'timber')
    span('C05 Sill',a,b,z+.29,.09,.1,'timber')
    k=max(1,round(hypot(u-x,v-y)/1.6))
    for j in range(k+1):
        t=j/k;box('C05 post',x+t*(u-x),y+t*(v-y),z+.5,.11,.11,1,'timber')
def stairs(n,x,y,z,dx,dy,runs=2):
    dist=0
    def slab(t,b,h):
        box(n,x+t*dx,y+t*dy,z+h/2,b if dx else 2.8,2.8 if dx else b,h,'clay')
    for j in range(runs):
        for i in range(12):slab(dist+.16,.32,2*j+(i+1)/6);dist+=.32
        if j+1<runs:slab(dist+.8,1.6,2*j+2);dist+=1.6
    return dist
def hall(x,y,z,L,rot=0,railing=True):
    def point(a,b):return (x+a*cos(rot)-b*sin(rot),y+a*sin(rot)+b*cos(rot))
    box('C01 Deck',x,y,z-.17,L,3.2,.34,'clay',rot)
    count=round(L/3.2)
    for side in (-1.42,1.42):
        for j in range(count+1):
            u,v=point((L-.32)*(j/count-.5),side)
            box('C01 Foot',u,v,z+.14,.33,.33,.28,'clay')
            tube('C01 post',(u,v,z+.28),(u,v,z+3),.12,'timber',10)
        u,v=point(0,side);box('C01 Beam',u,v,z+2.81,L,.18,.28,'timber',rot)
        if railing:rail(point(-L/2+.16,side),point(L/2-.16,side),z)
    if L>38:
        for a,b in [(-19.4,-10.2),(-6.6,2.6),(6.2,19.6)]:
            roof((a+b)/2,y,z+3,b-a,4.15,.91,rot)
    else:roof(x,y,z+3,L+.42,4.15,1.02,rot)
def arch(x,y,z):
    # 4.80 m span, crown +3.40 m at L1. Extruded curved soffit.
    for s in (-1,1):
        box('C03 Pier',x+s*2.8,y,z-2.49,.8,3.05,4.30,'clay')
    r=2.4
    for i in range(16):
        a,b=pi*i/16,pi*(i+1)/16
        pts=[(r*cos(t),-.6-(r-r*sin(t))*.45) for t in (a,b)]+[(r*cos(b),-.34),(r*cos(a),-.34)]
        ob=solid('C03 Voussoir',pts,-1.5,1.5,'clay' if i!=9 else 'bronze',(x,y,z))
        ob.rotation_euler.x=pi/2
def pavilion(x,y,z,r=3):
    pts=[(r*cos(i*pi/3),r*sin(i*pi/3)) for i in range(6)]
    solid('D06 Landing',pts,-.32,0,'clay',(x,y,z))
    for a,b in pts:
        tube('D06 Post',(x+a*.89,y+b*.89,z-.88),(x+a*.89,y+b*.89,z+3.2),.12,'timber')
    for i in range(6):
        a,b=pts[i];u,v=pts[(i+1)%6]
        span('D06 beam',(x+a*.89,y+b*.89),(x+u*.89,y+v*.89),z+3,.17,.24,'timber')
    for j,(rad,top,h) in enumerate([(r*1.17,r*.79,.39),(r*.79,.21,1.37)]):
        zz=z+3.14+j*.39
        tube('D06 Roof',(x,y,zz),(x,y,zz+h),rad,'tile',6,top)
    tube('D06 finial',(x,y,z+4.86),(x,y,z+5.42),.16,'bronze',8,.045)
def tower(x,y,z,s):
    for j in range(7):
        r=(3.7-j*.32)*s;zz=z+j*3.15*s
        for h,rad,th,mat,rt in [(0,r,2.5*s,'wall',r),(.25*s,r*1.02,.45*s,'timber',r*1.02),(2.45*s,r*1.37,.8*s,'tile',r*.71 if j<6 else .14)]:
            tube('I01 tier %d'%j,(x,y,zz+h),(x,y,zz+h+th),rad,mat,8,rt)
    tube('Finial',(x,y,z+22*s),(x,y,z+24*s),.21*s,'bronze',8,.04)
def leaf(name,x,y,z,L,w):
    pts=[]
    for j in range(21):
        t=j/20;pts.append((L*(t-.5),(.6 if j==7 else 1)*w*sin(pi*t)**.6))
    for j in range(19,0,-1):
        t=j/20;pts.append((L*(t-.5),-w*sin(pi*t)**.64))
    if L>1:
        pts=[(x,max(.98,y) if i<=20 else min(-.98,y)) for i,(x,y) in enumerate(pts)]
        pts.insert(21,(L/2,-.98));pts.append((-L/2,-.98))
    solid(name,pts,-.028*L,0,'jade',(x,y,z))
    box('Midrib',x,y,z+.004,L,.014*L,.008,'bronze')

group('01 ENTRY | rain court')
# East-west yard strips and an open southern gateway
for x,y,w,d in [(-20.5,0,23,48),(26.5,0,11,48),(6,-20,30,8),(6,15.5,30,17)]:
    box('A03 Path',x,y,-.53,w,d,1.06,'clay')
for a,b in [((-32,-24),(-32,24)),((-32,24),(32,24)),((32,24),(32,-24)),((32,-24),(-32,-24)),((-32,-16),(-22.6,-16)),((-19.4,-16),(-9,-16)),((-9,-16),(-9,-10))]:wall(a,b)
for x in (-22.5,-19.5):
    box('A01 Gatepost',x,-16,1.6,.34,.6,3.2,'timber')
    box('A01 Door leaf',x,-15.35,1.3,.11,1.24,2.6,'timber')
box('A01 Beam',-21,-16,2.94,3.2,.5,.4,'timber');roof(-21,-16,3.2,5,2.8,.97)
tree(-28,-13,0,4.1)
# Carved limestone with three actual pierced openings
srock=rock('A04 Scholar',-24.2,-16.92,0,.92,.6,2.1,'wall',14)
for i,(off,z,r) in enumerate([(-.15,.31,.265),(.07,1,.365),(-.05,1.66,.18)]):
    cut=tube('cut',(-24.2+off,-18,z),(-24.2+off,-14.8,z),r,'wall',10)
    cut.scale.y=1.21
    mod=srock.modifiers.new('Aperture','BOOLEAN');mod.operation='DIFFERENCE';mod.solver='EXACT';mod.object=cut
    bpy.context.view_layer.objects.active=srock
    bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.data.objects.remove(cut,do_unlink=True)
leaf('A05 leaf',-24.15,-17.32,.75,.42,.10)
for x,y in [(-25.8,-16.8),(-26.6,-17.1),(-27,-16.8)]:
    for j in range(5):
        a=j*1.27
        tube('A06 Leaf',(x,y,0),(x+.71*cos(a),y+.71*sin(a),1.43+.31*sin(j)),.15,'jade',5,.022)
group('02 BAMBOO | sliding lattice')
for a,b in [((-32,-9),(-26,-9)),((-23,-9),(-14,-9)),((-11,-9),(-9,-9)),((-17,-9),(-17,-5)),((-17,-2),(-17,5)),((-28,5),(-23,5)),((-19,5),(-17,5)),((-28,-6),(-28,5)),((-9,-5),(-9,4)),((-17,-4),(-14,-4))]:wall(a,b)
for x in [-26.3,-17.9]:
    wall((x-.68,-4),(x+.68,-4))
# Screen at -21, -4. Decorative, no socket through it.
box('B01 Track',-20.3,-4,.037,4.8,.09,.074,'bronze')
box('B01 upright',-23.16,-4,1.31,.18,.25,2.62,'timber')
box('B01 upright',-18.09,-4,1.31,.18,.25,2.62,'timber')
box('B01 overrail',-20.62,-4,2.62,5.24,.21,.17,'timber')
portal('B02 Slide',-21,-4,1.25,.89,8,'timber','bronze',1.2,.12)
box('B02 Grip',-19.91,-4.17,1.12,.065,.1,.42,'signal')
for x,y in [(-26.6,-7.4),(-18.4,-7.8),(-25.9,2.7),(-15,-2.5),(-10.05,.18)]:
    for i in range(6):
        u=x+random.uniform(-.7,.7);v=y+random.uniform(-.55,.55);h=random.uniform(2.45,4.8)
        tube('B04 Bamboo',(u,v,0),(u,v,h),.046,'jade',6)
        rock('B04 leaves',u,v,h-.8,.54,.46,1.48,'jade',6)
for i in range(4):
    x=-18.0+1.12*i
    box('B03 lattice',x,-9.17,1.65,.9,.08,1.4,'timber')
    for j in range(4):
        box('B03 stile',x-.3+j*.2,-9.22,1.65,.055,.046,1.27,'clay')
for x,y,h in [(-28,10,6.8),(-27,17,5),(-10.32,-12,4.3),(-30,-1,3.8),(-13,7,4.2)]:
    tree(x,y,0,h)
wall((-30,14),(-25,14));wall((-25,14),(-25,21))
wall((-31,8),(-26,8))
wall((-10,-20),(-4,-20));wall((3.8,-20),(19.2,-20))
wall((19.2,-20),(19.2,-16))
for x in (-6,7,15):tree(x,-21.7,0,3.9)
group('03 GALLERY | crossing')
# Stair A south to +4. West spine, transverse arcade, north stair to +8.
stairs('C04 West',-21,-.88,0,0,1)
box('C04 West landing',-21,13.2,3.8,3.2,9.6,.4,'clay')
box('C04 West turn',-21,19.6,3.8,3.2,3.2,.4,'clay')
stairs('C04 North',-19.4,19.6,4,1,0)
hall(.1,10,4,39,0,False)
for x in [-15.6,-6,3.6,13.2]:arch(x,10,4)
for v in (8.58,11.42):
    for a,b in [(-19,-8.1),(-3.9,19.3)]:rail((a,v),(b,v),4)
for y in [12,17,20]:
    for x in [-22.2,-19.8]:box('Pier',x,y,1.8,.48,.48,3.6,'wall')
hall(5.04,19.6,8,30.32,0,False)
rail((-9.8,21.02),(19.98,21.02),8)
rail((-6.8,18.18),(2.8,18.18),8);rail((6,18.18),(20,18.18),8)
# upper loop folds south and crosses lower passage at two points
for x in (-8.4,4.4):
    hall(x,12.4,8,11.2,pi/2)
    box('C06 Belvedere',x,5.2,7.83,3.2,3.2,.34,'clay')
    roof(x,5.2,11.28,4.45,4.55,1.62)
    for d in (-1.36,1.36):
        for e in (-1.36,1.36):
            tube('C06 post',(x+d,5.2+e,8),(x+d,5.2+e,11.3),.135,'timber')
            if not (x>0 and d>0 and e<0):
                box('C06 foundation',x+d,5.2+e,3.45,.39,.39,8.42,'clay')
            else: box('C06 tie beam',x,5.2+e,7.45,3.2,.4,.42,'timber')
    for d in (-1.3,1.3):
        box('Upper pier',x+d,14.7,3.83,.41,.5,7.66,'wall')
hall(-2,5.2,8,9.6)
for d in [-1,1]:
    rail((-8.4-1.4,3.84),(-6.8,3.84),8) if d<0 else rail((2.8,3.84),(5.8,3.84),8)
    rail((-21+d*1.4,11.75),(-21+d*1.4,17.9),4)

for x in [-9.25,-3.1,3.2,9.5,15.85,19.75]:
    for y in [18.28,20.92]:box('Pillar',x,y,3.83,.63,.63,7.66,'wall')
for x,y in [(-21,10),(21.2,10)]:
    if x<0:roof(x,y,7.25,4.55,5,1.7)
    if x>0:continue
    for dx in [-1.4,1.4]:
        for dy in [-1.4,1.4]:tube('C06 post',(x+dx,y+dy,4),(x+dx,y+dy,7.25),.16,'timber')
# last ramp climbs west-to-east? southern approach to gate on the east
stairs('C04 East',21.2,-.88,0,0,1)
box('East landing',21.2,11.8,3.8,3.2,6.8,.4,'clay')
box('East wing',24.6,14,3.8,3.6,2.4,.4,'clay')
box('East turn',27.8,14,3.8,2.8,2.4,.4,'clay')
stairs('C04 Return',27.8,3.52,0,0,1)
for x in (20,22.4,27,28.5):
    box('Leg',x,14,1.8,.32,.48,3.6,'wall')
tree(-13,15,0,5.5);tree(8,15,0,4.4);tree(29,-7,0,6)
group('04 LAKE | mirror')
box('D05 Water',6,-4.5,-.54,30,23,.18,'water')
def deck(x,y,w,d,z=0):
    box('D07 Planks',x,y,z-.14,w,d,.28,'clay')
    for a in [-1,1]:
        for b in [-1,1]:box('D07 Foot',x+a*(w/2-.22),y+b*(d/2-.22),z-.57,.19,.19,.65,'timber')
deck(-3.35,-14.1,3.9,3.8)
box('C03 ochre datum',-6,4.8,.009,1.84,.24,.018,'bronze')
deck(-6,5.2,3,3.6);deck(-6.75,2,4.5,2.8)
deck(.5,-1,3.8,2.8);deck(3.7,-1,2.6,2.5);deck(6.4,-1,2.8,2.5)
deck(6.4,.29,2.8,.08)
pavilion(6.4,3,0,3.08)
deck(10.03,3,2.34,2.6,-.018);deck(12.6,1,2.8,6.6);deck(16.1,-1,4.2,2.6)
deck(19.6,-1,2.8,2.6)
for a,b in [((3,-2.17),(7.65,-2.17)),((10,4.19),(13.9,4.19)),((13.9,-2.18),(18,-2.18))]:rail(a,b,0)
for k in range(102):
    x,y=random.choice([(random.uniform(-9,21),random.choice([6.94,-15.97])),(random.choice([-8.93,20.94]),random.uniform(-16,7))])
    if min(abs(x+6),abs(x),abs(x-20))<1.9 or (x<-8 and abs(y-2)<2):continue
    rock('D04 Shore',x,y,-.8,random.uniform(.25,1.06),.65,random.uniform(.7,1.5))
for x,y in [(-7,-4),(14,-10),(10,-13),(1,5)]:
    for j in range(10):
        u=x+random.uniform(-1.4,1.4);v=y+random.uniform(-1.5,1.5)
        tube('D08 Lotus',(u,v,-.45),(u,v,-.42+j*.002),random.uniform(.12,.43),'jade',9)
portal('D09 Half gate',11,6.8,-.45,1.68,44,'wall','tile',2.35)
box('D09 Ridge',11,6.8,1.93,4.88,.52,.17,'tile')
group('05 BRIDGE | near')
box('D01 Near',0,-13.5,-.18,2.8,5.0,.36,'clay')
def bridge_rail(x,y,d,z):
    for s in [-1,1]:
        u=x+s*1.32
        rail((u,y),(u,y+d),z)
        box('D01 End',u,y,z+.51,.22,.2,1.02,'clay')
        box('D01 Inlay',u,y,z+.86,.23,.21,.11,'signal')
bridge_rail(0,-11,-4.9,0)
box('Survey brass',-1.77,-14.6,.006,.47,.21,.012,'bronze')
group('06A BRIDGE | offset')
box('D02 Far',.8,-3.7,.215,2.8,1.8,.37,'clay')
bridge_rail(.8,-4.6,1.8,.4)
for i in range(2):box('D02 heel',.8,-2.7+i*.2,.12-i*.05,2.8,.2,.24-.1*i,'clay')
# Two complementary marks project as one disc at the sight station.
def mark(cx,cy,cz,r,left):
    for j in range(14):
        a=pi*(.5+j/14)+(0 if left else pi)
        b=a+pi/14
        tube('Sight arc',(cx+r*cos(a),cy,cz+r*sin(a)),(cx+r*cos(b),cy,cz+r*sin(b)),r*.16,'signal',8)
mark(-1.32,-11,1.704,.108,True)
mark(-.52,-4.6,1.8,.3,False)
tube('Near pin',(-1.32,-11,1),(-1.32,-11,1.596),.032,'bronze')
tube('Far pin',(-.52,-4.6,1.41),(-.52,-4.6,1.5),.035,'bronze')
group('06B BRIDGE | joined')
box('D03 Join',0,-6.7,-.18,2.8,8.6,.36,'clay')
bridge_rail(0,-4.6,2.1,0)
for s in [-1,1]:rail((1.32*s,-10.9),(1.32*s,-4.72),0)
group('07 GATE | 3.6 m bore')
portal('F02 Moon',21.2,12,5.1,1.8,60,'wall','bronze',2.46)
box('F01 Ridge',21.2,12,7.56,5.1,.52,.18,'tile')
box('F03 stationary lever',23.11,11.74,5.1,.1,.12,.41,'signal')
for upper in (0,1):
    z=4 if upper else 0
    if upper:box('Gate return',21.2,15.1,4.51,3.2,.14,1.02,'timber')
wall((24.5,-4),(32,-4));wall((24.5,-4),(24.5,6))
tree(25.8,-13,0,5.4);tree(29,18,0,6.7)
for i in range(12):
    a=i*2.4;rock('Stone islet',17+1.32*cos(a),-10+1.44*sin(a),-.65,1.3,1.46,1.3+.23*sin(a))
tree(17,-10,.3,5.1)
group('08 STUDY | octagon')
box('H01 Study',23.4,19.6,7.8,6.4,5.6,.4,'clay')
for x in [20.5,26.3]:
    for y in [17.1,22.1]:box('H01 post',x,y,9.82,.24,.24,3.64,'timber')
    box('H01 support',x,19.6,3.8,.7,4.2,7.6,'wall')
box('H01 South',23.4,17.1,9.7,5.8,.19,3.4,'wall')
for x in [20.7,26.1]:
    box('H01 reveal',x,22,9.72,.28,.21,3.56,'timber')
portal('H02 Study',23.4,22,9.1,1.8,8,'timber','bronze',2.6,.23)
box('Study east gable',26.25,19.6,9.82,.19,4.8,3.64,'wall')
box('Study undercroft',23.4,21.98,6.75,5.6,.5,2.34,'wall')
for dx in (-2.19,2.19):
    box('Window lining',23.4+dx,22.15,10.72,1.35,.051,1.99,'timber')
    box('Study panel',23.4+dx,17,9.73,1,.14,1.82,'timber')
box('Study lintel',23.4,17,10.8,5.7,.13,.14,'timber')
for dx in range(-5,6):box('Study lattice',23.4+dx*.3,16.98,9.75,.07,.08,1.98,'timber')
roof(23.4,19.6,11.78,7.6,6.9,1.81)
box('H03 desk',21.31,20.99,8.72,1.09,1.62,.12,'timber')
for dx in [-.46,.46]:
    for dy in [-.68,.68]:box('H03 leg',21.31+dx,20.99+dy,8.34,.08,.08,.68,'timber')
rock('H04 Mini rock',21.43,21.04,8.78,.25,.22,.36,'jade')
group('09 VISTA | unlinked')
rock('I04 Peak',23.4,163,-29,22,21,35,'jade',13);tower(23.4,163,6,1)
for i in range(21):
    x=-120+i*14;y=random.uniform(182,220)
    rock('Distant karst',x,y,-50,random.uniform(15,39),28,random.uniform(43,56),'jade')
box('Mist sea',23.4,166,-10,480,284,.8,'wall')
group('10 PEAK | threshold study')
box('I02 Stone threshold',23.4,25.2,7.85,2.6,5.6,.3,'clay')
box('I02 Terrace',23.4,33,7.6,15,10,.8,'clay')
box('I02 Upper walk',23.4,41,7.8,3.4,6,.4,'clay')
box('I02 Summit',23.4,49,7.6,13,10,.8,'clay')
tower(23.4,49,8,.48)
box('Cloud plane',23.4,150,-3,440,280,.42,'wall')
for x in (10,38):rock('Outcrop',x,55,-12,8,9,21,'jade')
group('11 STONE | 12m leaf')
for x in [-1,1]:
    rock('G04 Landing',x*13,0,-16,13.4,10,15.67,'clay')
    box('G04 Ridge',x*11,0,-.35,10,5,.7,'clay')
    for j in range(7):rock('G01 Karst',x*random.uniform(11,20),random.uniform(6,19),-21,5,6,random.uniform(22,39),'jade')
leaf('G03 Span',0,0,0,12,2.4)
box('G02 Waterfall',5,11,-5,1.7,.35,24,'water')
rock('Ridge afar',26,-2,-21,9,12,32,'jade')
rock('Ridge afar',38,6,-21,15,22,40,'jade')
box('Sea of mist',0,0,-11,270,280,.35,'wall')
group('12 NIGHT | dry landing')
box('E02 Landing',0,-1,-.22,6.4,10,.44,'clay')
portal('E02 Landing gate',0,0,1.1,1.8,60)
for i in range(3):
    h=i*3.6
    box('E01 Gallery',0,7,h+1.45,8-1.2*i,6-i,2.9,'timber')
    roof(0,7,h+2.9,9-1.2*i,7-i,.75)
    for x in (-1.72,0,1.72):box('E03 Light',x,3.96+i*.5,h+1.35,1,.1,1.6,'bronze')
group('13 OUTER | independent')
box('J01 Court',0,0,-.22,116,116,.44,'clay')
for a,b in [((-48,-48),(-48,48)),((-48,48),(48,48)),((48,48),(48,-48)),((48,-48),(1.6,-48)),((-1.6,-48),(-48,-48))]:wall(a,b)
roof(0,-48,3.1,5,3,.94);tree(-6,-45,0,5)

anchors=dict(ENTRY=(-21,-16,0),BAMBOO=(-21,-4,0),GALLERY=(-6,10,0),LAKE=(0,-7,0),GATE=(21.2,12,4),STUDY=(23.4,19.6,8))
group('00 Cameras & sun')
def camera(n,loc,aim,scale=0):
    ca=bpy.data.cameras.new(n);o=obj(n,ca,loc)
    o.rotation_euler=(Vector(aim)-Vector(loc)).to_track_quat('-Z','Y').to_euler()
    ca.clip_start=.04;ca.clip_end=550;ca.display_size=.45
    if scale:ca.type='ORTHO';ca.ortho_scale=scale
    else:ca.sensor_fit='VERTICAL';ca.angle_y=radians(75)
    return o
for row in json.loads((P/'cameras.json').read_text())['shots']:
    anchor=anchors[row['room'][5:]];e=row['eye']
    p=Vector(anchor)+Vector((e['x'],e['z'],e['y']))
    a,b=map(radians,(row['yaw'],row['pitch']))
    camera(row['name'],p,p+Vector((sin(a)*cos(b),cos(a)*cos(b),sin(b))))
ax=camera('Axon',(-43,-104,90),(0,0,2.4),85)
camera('Top',(0,0,110),(0,0,0),92)
camera('C8_return',(-5.47,9.04,5.65),(-6,4.8,.1))
camera('C8_overlook',(-8.4,5.2,9.65),(-6,9,1))
camera('Bridge_sight',(-1.77,-14.6,1.65),(-1.32,-11,1.704))
camera('Court',(-11,-21,8),(-1,-1,1));camera('Junction',(-14,-9,8),(-3,10,3))
S.camera=ax
def variant(name,groups,cam):
    sc=S.copy();sc.name=name;sc.use_fake_user=True
    for c in list(sc.collection.children):
        if c.name[:2] not in groups and c.name[:3] not in groups:sc.collection.children.unlink(c)
    sc.camera=bpy.data.objects[cam];return sc
base=['00','01','02','03','04','05','07','08']
variant('02 Garden | Joined',base+['06B','09'],'C8_gap')
variant('03 Study | Crossed',base+['06B','10'],'C8_frame')
camera('Valley',(-8.75,-1.37,1.65),(2,2.4,-.27))
variant('04 Stone | Leaf',['00','11'],'Valley')
camera('Night',(0,-4.2,1.65),(0,5,1.6))
night=variant('05 Night | Landing',['00','12'],'Night')
night.world=S.world.copy()
night.world.node_tree.nodes.get('Background').inputs[0].default_value=(.06,.14,.28,1)
lamp=M['bronze'].copy()
lamp.node_tree.nodes.get('Principled BSDF').inputs['Emission Color'].default_value=(1,.52,.18,1)
lamp.node_tree.nodes.get('Principled BSDF').inputs['Emission Strength'].default_value=3
for o in night.objects:
    if o.name.startswith('E03'):o.data.materials[0]=lamp
camera('Stone_Axon',(-14,-42,23),(0,3,0),42)
camera('Outer',(-72,-125,102),(0,0,0),245)
variant('06 Outer | Scale',['00','13'],'Outer')
for c in list(S.collection.children):
    if c.name[:2] not in base+['09'] and c.name[:3]!='06A':S.collection.children.unlink(c)
for sc in bpy.data.scenes:
    sc['phase']='M0 • Geometry study only'
    sc['unit']='metre'
    sc['authoring_axes']='X east / Y north / Z up'
for screen in bpy.data.screens:
    for a in screen.areas:
        if a.type=='VIEW_3D':
            sp=a.spaces.active;sp.region_3d.view_perspective='CAMERA';sp.overlay.show_overlays=False
            sp.shading.color_type='MATERIAL';sp.shading.show_cavity=True;sp.shading.cavity_type='BOTH'
            sp.clip_end=600
S['room_origins']=json.dumps(anchors)
bpy.context.preferences.filepaths.save_version=0
bpy.context.view_layer.update()
bpy.ops.wm.save_as_mainfile(filepath=str(P/'Garden_V5_M0.blend'),compress=True)
print('SAVED',len(S.objects),len(bpy.data.scenes))
