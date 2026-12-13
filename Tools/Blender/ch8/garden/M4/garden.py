"""M4 • hidden gardens built from M3. All dimensions in metres, Blender north +Y."""
import shutil
import bpy,bmesh,sys,json,math,random,hashlib,csv
from math import cos,sin,pi
from mathutils import Vector
from pathlib import Path
from collections import defaultdict
root,d=map(Path,sys.argv[-2:]);out=d/'art'
out.mkdir(exist_ok=True,parents=True)
base=root/'Tools/Blender/ch8/garden/M3'
art=root/'Assets/_Project/Art/GardenM3'
for texture in (art.parent/'GardenM2').glob('*.png'):shutil.copy(texture,out)
bpy.ops.wm.open_mainfile(filepath=str(base/'Garden_V5_M3.blend'))
s=bpy.context.scene;s.name='Garden M4'
bpy.context.preferences.filepaths.save_version=0
data=json.loads((art/'GardenM3.json').read_text())
rng=random.Random(103)
for c in bpy.data.collections:c.hide_viewport=False
bpy.context.view_layer.update()
mats={t:bpy.data.materials['M2_'+t] for t in ('stone','masonry','timber','tile','wall','bronze','leaf','moss','paver','pool')}
mats['jade']=bpy.data.materials['jade']
tones={e['name']:e['tone'] for e in data['geometry']}
labels={r[0]:r[3] for r in csv.reader(open(root/'Documentation/GDD/c8/C8_Assets.csv')) if r[1]=='M4'}
groups=['Garden','Night','Stone','Shore','Glow','Moon']
for g in groups:
    if g not in bpy.data.collections:s.collection.children.link(bpy.data.collections.new(g))
def remove(obj):bpy.data.objects.remove(obj,do_unlink=True)
def hit(g,name,x,y,z,w,l,h):
    data['boxes'].append(dict(group=g,name=name,center=[x,z,y],size=[w,h,l]))
for g in ['Night','Stone','Garden']:
    for o in list(bpy.data.collections[g].objects):
        if g!='Garden' or '_D09_' in o.name:remove(o)
        elif '_D05_' in o.name:tones[o.name]='mirror'
data['boxes']=[b for b in data['boxes'] if b['group'] not in ['Stone','Night']]
for name,col in dict(paper=(1,.55,.15),amber=(1,.22,.036),luna=(1,.93,.71),karst=(.12,.24,.25),cascade=(.45,.79,.83),haze=(.62,.79,.8),jadeleaf=(.38,.61,.08),rib=(.78,.71,.22),blue=(.05,.14,.23)).items():
    mat=mats[name]=bpy.data.materials.new('M4_'+name);mat.diffuse_color=(*col,1);mat.use_nodes=True
    p=mat.node_tree.nodes.get('Principled BSDF');p.inputs['Base Color'].default_value=(*col,1)
    if name in ('paper','amber','luna'):
        p.inputs['Emission Color'].default_value=(*col,1);p.inputs['Emission Strength'].default_value=2
def finish(o,t,bev=0):
    me=o.data
    if bev:
        bm=bmesh.new();bm.from_mesh(me)
        edges=[e for e in bm.edges if e.is_manifold and e.calc_face_angle()>.65]
        bmesh.ops.bevel(bm,geom=edges,offset=bev,segments=1,affect='EDGES',clamp_overlap=True)
        bmesh.ops.triangulate(bm,faces=list(bm.faces))
        bm.to_mesh(me);bm.free();me.update()
    if t in mats:
        me.materials.clear();me.materials.append(mats[t])
    uv=me.uv_layers.active or me.uv_layers.new(name='Surface')
    scale={'wall':3.2,'masonry':3.6,'paver':3.2,'timber':2.8,'leaf':.59,'pool':5}.get(t,2.2)
    vertical=set()
    if t=='timber':
        # Orient grain along the long axis of each independent member.
        links=defaultdict(list)
        for e in me.edges:
            i,j=e.vertices;links[i].append(j);links[j].append(i)
        seen=set()
        for seed in range(len(me.vertices)):
            if seed in seen:continue
            part={seed};queue=[seed]
            while queue:
                i=queue.pop()
                for j in links[i]:
                    if j not in part:queue.append(j);part.add(j)
            seen.update(part)
            size=[max(me.vertices[i].co[k] for i in part)-min(me.vertices[i].co[k] for i in part) for k in range(3)]
            if size[2]>max(size[:2]):vertical.update(part)
    for p in me.polygons:
        a=max(range(3),key=lambda k:abs(p.normal[k]))
        u,v=((1,2),(0,2),(0,1))[a]
        if a!=2 and p.vertices[0] in vertical:u,v=v,u
        for j in p.loop_indices:
            pt=me.vertices[me.loops[j].vertex_index].co
            uv.data[j].uv=(pt[u]/scale,pt[v]/scale)
    tones[o.name]=t
# Dimensions and positions below use Blender XYZ, in metres.
batch=defaultdict(lambda:([],[]));state='Garden'
def piece(a,t,v,f):
    vs,fs=batch[state,a,t];idx=len(vs)
    vs.extend(v);fs.extend([tuple(idx+i for i in face) for face in f])
def box(a,t,x,y,z,w,l,h,rot=0):
    pts=[(x+i*w*cos(rot)/2-j*l*sin(rot)/2,y+i*w*sin(rot)/2+j*l*cos(rot)/2,z+k*h/2) for k in (-1,1) for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]]
    piece(a,t,pts,[(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)])
def rod(a,t,p,q,r,k=10,end=None):
    v=Vector(q)-Vector(p)
    mat=v.to_track_quat('Z','Y')
    pts=[Vector(c)+mat@Vector((rad*cos(j*2*pi/k),rad*sin(j*2*pi/k),0)) for c,rad in ((p,r),(q,end if end!=None else r)) for j in range(k)]
    piece(a,t,pts,[tuple(reversed(range(k))),tuple(range(k,2*k))]+[(j,(j+1)%k,(j+1)%k+k,j+k) for j in range(k)])
def post(a,t,x,y,z,h,r,r2=None,k=12):
    rod(a,t,(x,y,z),(x,y,z+h),r,k,r2)
def mound(a,t,x,y,z,w,l,h,seed,flat=False):
    rr=random.Random(seed)
    n=13;vs=[];fs=[]
    dx=rr.uniform(-.36,.36);dy=rr.uniform(-.21,.21)
    profile=[(.74,0),(1,.23),(.88,.62),(.58,.86),(.29,.98),(.08,1)] if not flat else [(.32,0),(.92,.3),(1,.55),(.77,.82),(.33,.98)]
    for i,(r,b) in enumerate(profile):
        for j in range(n):
            theta=2*pi*j/n+.116*i
            rad=rr.uniform(.89,1.11)*r
            vs.append((x+w*(dx*b+rad*cos(theta)),y+l*(dy*b+rad*sin(theta)),z+h*b))
            if i:
                k=(i-1)*n+j;u=(i-1)*n+(j+1)%n
                fs.extend([(k,u,u+n),(u+n,k+n,k)])
    idx=len(vs)-n
    fs.extend([tuple(reversed(range(n))),tuple(range(idx,idx+n))])
    piece(a,t,vs,fs)
def beam(a,t,p,q,w,h):
    x,y,z=p;u,v,r=q
    box(a,t,(x+u)/2,(y+v)/2,(z+r)/2,math.hypot(u-x,v-y),w,h,math.atan2(v-y,u-x))
def blade(a,t,p,q,width):
    p,q=Vector(p),Vector(q);axis=q-p
    side=Vector((-axis.y,axis.x,0)).normalized()*width
    mid=p.lerp(q,.43)+Vector((0,0,width*.82))
    v=[p,mid+side,mid+Vector((0,0,.005)),mid-side,mid-Vector((0,0,.012)),q]
    piece(a,t,v,[(k,i,i%4+1) for i in range(1,5) for k in (0,5)])
def hip(a,x,y,z,w,l,r,peak,orient=0):
    # Eave line interpolates continuously from a level midspan up to the corner.
    def p(u,v,h):return (x+u*cos(orient)-v*sin(orient),y+u*sin(orient)+v*cos(orient),z+h)
    def level(f):
        a1=w*.5*(1-f)+peak*f;b1=l*.5*(1-f)+.075*f
        return [p(ix*a1,iy*b1,r*f**1.52+(.27 if ix*iy else 0)*(1-f)**3) for ix,iy in [(-1,-1),(0,-1),(1,-1),(1,0),(1,1),(0,1),(-1,1),(-1,0)]]
    verts=[p1 for f in (0,.23,.48,.76,1) for p1 in level(f)]
    fs=[(8*i+j,8*i+(j+1)%8,8*i+(j+1)%8+8,8*i+j+8) for i in range(4) for j in range(8)]
    fs.extend([tuple(reversed(range(8))),tuple(range(32,40))])
    piece(a,'tile',verts,fs)
    box(a,'timber',x,y,z-.03,w-.67,l-.66,.24,orient)
    box(a,'tile',x,y,z+r+.05,peak*2+.44,.22,.2,orient)
    for sign in [-1,1]:
        rod(a,'tile',p(sign*peak,0,r+.108),p(sign*(peak+.53),0,r+.48),.147,8,.046)
        for i in range(int(w/.235)):
            u=-w/2+.12+i*.235
            rod(a,'tile',p(u,sign*(l/2+.06),.27*abs(u)*2/w-.02),p(.84*u,sign*l*.327,.3*r),.083,8,.049)
        for j in [-1,1]:
            rod(a,'tile',p(j*w*.49,sign*l*.49,.22),p(j*(w*.5+.218),sign*(l*.5+.185),.52),.129,8,.042)
def tent(a,x,y,z,r,h,count):
    def p(i,r0,t):return x+r0*cos(2*pi*i/count),y+r0*sin(2*pi*i/count),z+t
    radii=[(r,0),(.83*r,.08*h),(.55*r,.24*h),(.24*r,.58*h),(.048*r,h)]
    pts=[]
    for R,H in radii:
        for j in range(count):
            b=Vector(p(j,R,H));c=Vector(p(j+1,R,H))
            pts.extend([b+Vector((0,0,.104*R*(R/r)**2)),b.lerp(c,.5)])
    n=count*2
    fs=[(n*i+j,n*i+(j+1)%n,n*(i+1)+(j+1)%n,n*(i+1)+j) for i in range(4) for j in range(n)]
    fs.extend([tuple(reversed(range(n))),tuple(range(4*n,5*n))])
    piece(a,'tile',pts,fs)
    for i in range(count):
        for k in range(4):
            rod(a,'tile',pts[i*2+n*k],pts[i*2+n*(k+1)],r*.022,7)
        rod(a,'tile',pts[2*i],p(i,r*1.09,.19*r),.029*r,7,.012*r)
        for j in range(13):
            u=(j+.5)/13
            def edge(k):
                base=pts[k*n+2*i+1];corner=pts[k*n+2*((i+int(u>.5))%count)]
                return base.lerp(corner,abs(2*u-1))
            rod(a,'tile',edge(0),edge(2),.014*r,6,.008*r)
    post(a,'bronze',x,y,z+h-.032,.18*r,.048*r,.01*r)
def lantern(a,x,y,z,scale=1):
    k=scale
    post(a,'bronze',x,y,z-.13*k,.2*k,.034*k)
    post(a,'timber',x,y,z-.186*k,.093*k,.177*k,.09*k,8)
    post(a,'bronze',x,y,z-.56*k,.39*k,.123*k,.149*k,8)
    post(a,'timber',x,y,z-.596*k,.052*k,.144*k,None,8)
    post(a,'bronze',x,y,z-.646*k,.071*k,.056*k)

def arch(a,t,x,y,z,r,R,depth,wall=False):
    vs=[];fs=[];n=96
    for j in range(n):
        u=cos(j*2*pi/n);v=sin(j*2*pi/n)
        for dy in [-depth/2,depth/2]:
            for b in [r,R/(max(abs(u),abs(v))) if wall else R]:
                vs.append((x+u*b,y+dy,z+v*b))
    for i in range(n):
        j=4*i;k=(j+4)%(n*4)
        for a0,b in [(0,1),(1,3),(3,2),(2,0)]:fs.append((j+a0,j+b,k+b,k+a0))
    piece(a,t,vs,fs)
# The full circular returns cross water at the common diameter.
state='Shore'
arch('D09','wall',6.4,-11.9,-.45,1.894,2.483,.379,True)
arch('D09','masonry',6.4,-11.9,-.45,1.738,1.921,.468)
arch('D09','bronze',6.4,-11.9,-.45,1.701,1.759,.491)
box('D09','tile',6.4,-11.9,2.032,5.34,.665,.169)
box('D09','tile',6.4,-11.9,2.173,5.17,.236,.135)
for i in range(31):
    x=3.88+i*.168
    rod('D09','tile',(x,-12.24,2.035),(x,-11.55,2.035),.072,8)
for sign in [-1,1]:
    x=6.4+sign*3.83
    box('D09','masonry',x,-12.47,-.596,2.776,2.37,1.137)
    box('D09','stone',x,-12.48,.024,2.834,2.434,.159)
    hit(state,'D09 ledge',x,-12.47,-.492,2.834,2.434,1.19)
    for j in range(4):post('D09','stone',x-1.13+j*.76,-11.51,.093,.54,.097,None,8)
    box('D09','stone',x,-11.51,.592,2.58,.118,.089)
    for j in range(6):
        mound('D09','stone',x+sign*rng.uniform(.86,1.89),-11.98+rng.uniform(-.85,.37),-1.03-.06*j,.57,.72,rng.uniform(1.22,2.05),105+j)
hit(state,'D09 wall',6.4,-11.9,1.1,5,.41,2.9)
# Fixed teeth above the control plinth and a readable lower stop on the sill.
state='Garden'
for i in range(48):
    theta=i*2*pi/48;u=sin(theta);v=cos(theta)
    x=21.2+2.12*u;h=5.1+2.12*v
    if h<4.03:continue
    rod('F03','bronze',(x,11.872,h),(x,11.69,h),.044 if i%3==0 else .024,8)
for k in range(4):
    theta=k*pi/2;u=sin(theta);v=cos(theta)
    if k==2:
        box('F03','bronze',21.2,11.57,4.008,.6,.33,.03)
        for j in [-1,0,1]:box('F03','tile',21.2+.112*j,11.57,4.023,.039,.214,.013)
        continue
    x=21.2+2.202*u;h=5.1+2.202*v
    rod('F03','tile',(x,11.91,h),(x,11.68,h),.239,8)
    rod('F03','bronze',(x,11.72,h),(x,11.648,h),.191,8)
    for j in range(k+1):
        box('F03','tile',x+.068*(j-k*.5),11.638,h,.027,.04,.162)
# Facing the real pavilion from the landing. Only its facade is seen in the pool.
state='Glow'
for i in range(3):
    h=i*3.59;w=8.7-i*1.19;l=5.72-i*.82;y=9.26;front=y-l/2
    box('E01','timber',0,y,h+1.55,w,l,3.12)
    box('E01','tile',0,y,h+.213,w+.59,l+.65,.35)
    box('E01','bronze',0,y,h+.43,w+.31,l+.37,.093)
    hip('E01',0,y,h+3.112,w+2.24,l+2.11,1.175,w*.266)
    box('E01','bronze',0,front-.226,h+2.682,w+.582,.124,.096)
    for j in range(-2,3):
        x=j*w/5
        # One amber pane left of centre, set among four straw-coloured lights.
        box('E03','amber' if j==-1 else 'paper',x,front-.046,h+1.538,w*.171,.112,1.796)
        for k in (-1,0,1):
            box('E03','timber',x+k*w*.044,front-.121,h+1.54,.044,.063,1.864)
        for z in [.865,1.856,2.136]:
            box('E03','timber',x,front-.151,h+z,w*.18,.082,.049)
        for sign in [-1,1]:
            box('E03','paper',sign*(w/2+.012),y+j*l*.18,h+1.57,.063,l*.129,1.74)
    for j in range(6):
        x=(j-2.5)*w/5
        post('E01','timber',x,front-.182,h+.017,3.137,.117,.089)
        for k in range(3):box('E01','timber',x,front-.268,h+2.725+.126*k,.31+.174*k,.378+.135*k,.148)
    for sign in [-1,1]:
        x=sign*(w/2+.46)
        post('E03','bronze',x,front-.587,h+2.164,1.01,.027)
        post('E03','amber',x,front-.587,h+2.239,.532,.185,.15,10)
        for z in [2.213,2.753]:post('E03','bronze',x,front-.587,h+z,.075,.202,.169,10)
state='Moon'
rod('E03','luna',(12.3,18.2,15.7),(12.3,18.49,15.7),2.18,72)
state='Night'
hit(state,'E01 threshold',0,9.26,1.66,8.9,6.18,3.46)
box('E02','blue',0,0,-.643,103,109,.38)
for x,y,w,l in [(0,-3.2,5.6,6.4),(0,2.1,5.62,4.2),(0,5.72,13,3.04)]:
    box('E02','masonry',x,y,-.59,w-.04,l-.046,1.102)
    box('E02','paver',x,y,-.096,w,l-.007,.192)
    hit(state,'E02 landing',x,y,-.28,w,l,.56)
for sign in [-1,1]:
    x=sign*2.474
    for j in range(5):
        y=-6.12+j*2.544
        post('E02','stone',x,y,-.123,.862,.114,None,8)
        post('E02','bronze',x,y,.694,.146,.154,.119,8)
        post('E03','paper',x,y,.81,.298,.096,None,8)
        post('E02','tile',x,y,1.105,.145,.174,.04,8)
        if j<4:box('E02','timber',x,y+1.272,.532,.091,2.554,.102)
    hit(state,'E02 rail',x,-1.034,.537,.21,10.38,1.074)
    x=sign*5.384
    hip('E02',x,1.318,3.21,8.676,3.34,1.026,2.82,pi/2)
    box('E02','timber',x,1.277,-.129,2.91,5.831,.253)
    hit(state,'E02 side deck',x,1.277,-.156,2.91,5.84,.312)
    for j in range(4):
        y=-1.29+j*1.945
        for k in [-1,1]:
            xx=x+k*1.184
            post('E02','timber',xx,y,-.784,4.16,.13,.101)
            hit(state,'E02 column',xx,y,1.58,.255,.255,3.16)
            post('E02','stone',xx,y,-.113,.436,.183,.147)
        post('E03','bronze',x,y,2.11,1.18,.028)
        post('E03','amber',x,y,2.133,.56,.19,.137)
        for z in [2.12,2.67]:post('E03','bronze',x,y,z,.072,.191)
    for i in range(14):
        mound('E02','karst',sign*rng.uniform(13,27),i*3-18,-3-i*.042,6,6,rng.uniform(7,19),i+16)
for i in range(13):
    mound('E02','karst',i*4-24,25+rng.uniform(-3,3),-3-i*.059,5.2,5.2,rng.uniform(8,15),i+46)


# A stone moon window frames the way back from the night garden.
arch('E02','wall',0,-6.33,1.19,1.973,2.538,.31,True)
arch('E02','bronze',0,-6.33,1.19,1.875,1.994,.389)
box('E02','tile',0,-6.33,3.752,5.51,.491,.191)
hit(state,'E02 return',0,-6.37,1.55,5.2,.32,3.25)
for i in range(13):
    mound('E02','karst',i*4.06-24,-19+2*cos(i),-3.63-i*.053,5.2,5.2,10+3.5*cos(i),i+197)
# Interlocking islands beside the gallery walk.
for sign in [-1,1]:
    for i in range(11):
        x=sign*(7.93+.48*cos(i));y=i*1.58-8.28
        mound('E02','stone',x,y,-1.47-.082*i-.017*sign,1.24,1.32,2.12+.66*sin(i)+.081*i,32+i)
state='Stone'
# Recut the three-bore silhouette at mountain scale, keeping the stone's left/right landmarks.
rock=bpy.data.objects['SM_C8_A04_ThreeBores'].data
# The original is set diagonally at the entry. Face the bores towards the bridge.
from mathutils import Matrix
local=[Matrix.Rotation(-pi/5,3,'Z')@(v.co-Vector((-24.2,-16.92,.023))) for v in rock.vertices]
# Splay each bore to the eye line on the bridge. Reduce the depth of the narrow crown.
pts=[]
for v in local:
    delta=v.y*max(4.9,10.4-3.27*v.z)
    pts.append((v.x*16,22+delta,1.65+(v.z*15-2.56)*(1+delta/22)))
piece('G01','karst',pts,[tuple(p.vertices) for p in rock.polygons])
mound('G01','karst',0,22,-16.51,14,7,15.84,39)
box('G02','haze',0,0,-13.92,188,189,.974)
def pine(x,y,z,s):
    p=Vector((x,y,z));q=p+Vector((.49*s,0,2.17*s))
    rod('G04','timber',p,q,.13*s,8,.069*s)
    for i in range(5):
        t=i*2.36
        a=p.lerp(q,.38+i*.148);b=a+Vector((cos(t),sin(t),.39))*s
        rod('G04','timber',a,b,.073*s,7,.038*s)
        mound('G04','moss',b.x,b.y,b.z-.091*s,.926*s,.728*s,.54*s,i+51,True)
for sign in [-1,1]:
    x=sign*11.07
    box('G04','stone',x,0,-.386,10.14,5.27,.68)
    box('G04','paver',x,0,-.109,10.127,5.18,.218)
    hit(state,'G04 ridge',x,0,-.35,10.14,5.18,.7)
    for dy in [-1,1]:
        for j in range(6):
            u=sign*(6.27+1.91*j)
            post('G04','stone',u,dy*2.348,-.121,.917,.134,.102,8)
            post('G04','bronze',u,dy*2.348,.773,.102,.13,.106,8)
            if j!=5:box('G04','timber',u+.955*sign,dy*2.348,.638,1.92,.091,.106)
        hit(state,'G04 lookout rail',x,dy*2.348,.43,9.74,.193,.86)
    for i in range(7):
        u=sign*(8.28+i*1.27)
        mound('G04','karst',u,.28*cos(i),-16-.13*i,2.26,3.3,15.79+.13*i,i+35)
    for j in range(19):
        a=2*pi*j/19
        u=sign*(16.5+13*rng.random());y=-34+j*3.83
        r=rng.uniform(3,7)
        top=rng.uniform(5,28)
        mound('G01','karst',u,y,-17-j*.09-(.035 if sign==1 else 0),r,r*.89,17+top,j+152)
        for b in range(3):
            mound('G01','moss',u-sign*r*.28,y+b-.89,top-2.7-.33*b,1.7,1.58,1.39,j+b)
    for i in range(15):
        u=sign*(3+3.2*i)
        mound('G01','jade',u,39+2*sin(i),-18-.12*i+.027*sign,7,7,23+rng.uniform(0,26),i+232)
        mound('G01','karst',u,-25-4*cos(i),-17-.22*i+.038*sign,6,5,23+rng.uniform(0,15),i+223)
    for i in range(14):
        mound('G02','haze',sign*rng.uniform(3,23),rng.uniform(-19,26),-15-.11*i+.021*sign,8,6,6+rng.random()*4,i+19,True)
    for i in range(5):
        x=sign*(8+i*1.81);y=(-1)**i*3.66
        mound('G04','stone',x,y,-5-.087*i,1.59,1.42,6.2,48+i)
        pine(x,y,.7,rng.uniform(.76,1.45))
# Layered vertical spurs, lower ledges and twisted pines at the gorge.
for sign in [-1,1]:
    for i in range(24):
        x=sign*(12.87+2.26*sin(i*1.46)+.46*sin(i));y=i*1.32-15.52
        if abs(y)<5.5:continue
        h=4+5*(1+cos(i*1.67))
        mound('G01','karst',x,y,-16.24-.058*i+.017*sign,1.69,1.69,16+h,i+493)
        mound('G04','moss',x-.49*sign,y-.23,h-.82-.058*i+.017*sign,1.53,1.05,1.045,55+i)
        if i%3==0:pine(x-.24*sign,y,h-.36-.058*i,.94)
    for i in range(8):
        x=sign*(17.66+1.41*cos(i));y=i*1.84-6.78
        mound('G01','karst',x,y,-15.35-.063*i+.019*sign,1.39,1.715,23+7.37*sin(i*1.92),200+i)
# Split cascade. Each strand widens and peels away from its source.
for i in range(2):
    x=7.22+2.09*i
    mound('G01','karst',x,14.4,-15-i*.28,2.673,2.54,28.68-i*.39,72+i)
    for j in range(13):
        u=x+.119*(j-6)
        last=Vector((u,13.65,12.38-.017*j))
        strand=[]
        def ring(v,w):
            for m in range(7):
                t=m*2*pi/7+.13*j
                strand.append(v+Vector((cos(t)*w,sin(t)*w,.007*sin(2*t))))
        ring(last,.103)
        for k in range(1,10):
            f=k/9
            p=Vector((u+(i-.5)*1.04*f+.085*sin(j+k),13.65-3.72*(f**.48)-.26*cos(.46*j),12.38-.017*j-24*f**1.61))
            ring(p,.11+.023*f)
            last=p
        faces=[tuple(range(6,-1,-1)),tuple(range(63,70))]
        for k in range(0,63,7):
            for m in range(7):
                u=k+m;v=k+(m+1)%7;faces.append((u,v,v+7,u+7))
        piece('G02','cascade' if j%3 else 'haze',strand,faces)
    for j in range(8):
        mound('G02','haze',x+1.62*cos(j),10+sin(j),-13-j*.145-.033*i,2.03,1.91,rng.uniform(5,8),97+j)
# Walkable 12 m leaf, broad central lamina and asymmetrical northern notch.
def leafpoint(i,f):
    t=i/48
    w=1.282+1.22*sin(pi*t)**.76
    if f>0:w-=.819*max(0,1-abs(i-12)/2.5)
    x=-6.16+12.32*t
    if i>=43:x-=(i-43)*.24*abs(f)
    return Vector((x,w*f,-.007+max(0,abs(f)-.74)**2*min(1,max(0,(w-1.33)*2))*(2.14+.69*sin(17*t))+.008*sin(6*t)))
# The two pointed end lobes continue onto the solid abutment.
def tip(i,f):
    v=leafpoint(i,f)
    if i>=43:v.x+=(i-43)*.24
    return v
vs=[];fs=[]
fractions=(-1,-.74,-.42,0,.42,.74,1)
for i in range(49):
    for f in fractions:
        p=tip(i,f);vs.extend([p,p-Vector((0,0,.113+.14*(1-abs(f))))])
for i in range(48):
    for j in range(6):
        n=i*14+2*j
        for k in (n,n+1):fs.append((k,k+14,k+16,k+2))
    for j in [0,12]:
        k=i*14+j;fs.append((k,k+1,k+15,k+14))
for i in [0,48]:
    for j in range(6):
        k=i*14+j*2;fs.append((k,k+1,k+3,k+2))
piece('G03','jadeleaf',vs,fs)
for i in range(48):
    rod('G03','rib',tip(i,0)-Vector((.038 if i==0 else 0,0,.058)),tip(i+1,0)-Vector((.042 if i==47 else 0,0,.058)),.079,8)
for i in range(1,42,4):
    for sign in [-1,1]:
        p=tip(i,0)+Vector((0,0,.009))
        for k in range(1,8):
            v=tip(i+k*.67,sign*(k/7)*.98)+Vector((0,0,.009))
            rod('G03','rib',p,v,.024-.0014*k,6)
            p=v
rod('G03','moss',(-7.47,0,-.193),(-5.3,0,-.102),.198,10,.114)
hit(state,'G03 walkable midrib',0,0,-.134,12.03,2.4,.268)

for (g,a,t),(vs,fs) in batch.items():
    name='SM_C8_M4_'+a+'_'+labels[a]+'_'+t
    me=bpy.data.meshes.new(name);me.from_pydata(vs,[],fs);me.update()
    bm=bmesh.new();bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bmesh.ops.triangulate(bm,faces=list(bm.faces))
    bm.to_mesh(me);bm.free();me.update()
    o=bpy.data.objects.new(name,me);bpy.data.collections[g].objects.link(o)
    finish(o,t)
def route(name,points,scene=1):
    data['paths'].append(dict(id=name,scene=scene,points=[dict(x=x,y=z,z=y) for x,y,z in points]))

route('leaf_back',[(12,0,0),(0,0,0),(-11.5,0,0)],4)
for sign in (-1,1):route('leaf_edge_'+str(sign),[(-9,.77*sign,0),(9,.77*sign,0)],4)
route('lantern_loop',[(0,-5.4,0),(0,5,0),(-5.36,5.38,0),(-5.36,-1,0),(-5.36,5.38,0),(5.36,5.38,0),(5.36,-1,0),(5.36,5.38,0),(0,5,0),(0,-5.4,0)],5)
frames=json.loads((art/'Views.json').read_text())
newshots=[
('glimpse',(6.4,1.65,-1.69),180,-26,2),('water_left',(7.24,1.65,-1.69),180,-24,2),('water_right',(5.56,1.65,-1.69),180,-24,2),
('landing',(0,1.65,-5.6),0,12,5),('paper',(0,1.65,3.18),0,11,5),('veranda',(-5.35,1.65,-.83),22,8,5),
('departure',(0,1.65,4.88),180,0,5),('index',(21.2,5.65,9.13),0,-4,1),
('inset',(-23.31,1.65,-18.25),-35,-27,1),('ridge',(-10.67,1.65,0),75,-6,4),
('notch',(-6.18,1.65,.33),68,-22,4),('karst',(0,1.65,0),0,23,4),
('falls',(4.6,1.65,0),21,3,4),('lookback',(10.22,1.65,.34),-75,-6,4)]
for n,(x,z,y),yaw,pitch,scene in newshots:
    frames['shots'].append(dict(name=n,scene=scene,eye=dict(x=x,y=z,z=y),yaw=yaw,pitch=pitch))
    ca=bpy.data.cameras.new(n);cam=bpy.data.objects.new(n,ca);s.collection.objects.link(cam)
    ca.sensor_fit='VERTICAL';ca.angle_y=math.radians(75);cam.location=(x,y,z)
    cam.rotation_euler=(math.radians(90+pitch),0,-math.radians(yaw));ca.display_size=.15
s.camera=bpy.data.objects['landing']
(out/'Views.json').write_text(json.dumps(frames,indent=2))

meta=[r for r in data['geometry'] if r['group'] not in groups]
inventory=[]
for g in groups:
    bpy.ops.object.select_all(action='DESELECT')
    objs=list(bpy.data.collections[g].objects)
    for o in objs:
        o.select_set(True)
        lo,hi=[Vector([fn(v.co[k] for v in o.data.vertices) for k in range(3)]) for fn in (min,max)]
        x,y,z=(lo+hi)/2
        meta.append(dict(group=g,name=o.name,tone=tones[o.name],center=[x,z,y]))
        inventory.append(dict(group=g,name=o.name,faces=sum(len(p.vertices)-2 for p in o.data.polygons),tone=tones[o.name]))
    bpy.context.view_layer.objects.active=objs[0]
    print(g,len(objs),sum(e['faces'] for e in inventory if e['group']==g),flush=True)
    assert 'FINISHED' in bpy.ops.export_scene.fbx(filepath=str(out/(g+'.fbx')),object_types={'MESH'},use_selection=True,axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,mesh_smooth_type='FACE',use_tspace=True,use_custom_props=False,bake_anim=False,path_mode='STRIP')
    if g=='Joined':bpy.data.collections[g].hide_viewport=True
data['geometry']=meta
(out/'GardenM4.json').write_text(json.dumps(data,separators=(',',':')))
(d/'Inventory.json').write_text(json.dumps(dict(collision=hashlib.sha256(json.dumps(data["boxes"],sort_keys=True).encode()).hexdigest(),meshes=inventory),indent=2))

# Each presentation scene links the editable assets and keeps the other worlds out of renders.
def light_scene(scene,name,camera,sky,sun_strength):
    scene.camera=bpy.data.objects[camera]
    scene.world=bpy.data.worlds.new(name)
    scene.world.color=sky;scene.world.use_nodes=True
    scene.world.node_tree.nodes.get('Background').inputs[0].default_value=(*sky,1)
    scene.render.engine='CYCLES';scene.cycles.samples=12;scene.cycles.use_denoising=True
    scene.render.resolution_x=1600;scene.render.resolution_y=900;scene.render.resolution_percentage=100
    light=bpy.data.lights.new(name,'SUN');light.energy=sun_strength;light.angle=.18
    sun=bpy.data.objects.new(name,light);scene.collection.objects.link(sun)
    sun.rotation_euler=(.65,-.62,-.1)
for o in s.objects:
    if o.type=='LIGHT':o.hide_render=True
light_scene(s,'Moonlight','landing',(.038,.068,.156),.56)
s.name='01 Night garden'
for name,active,cam in [('02 Stone valley',['Stone'],'karst'),('03 Day shore',['Garden','Banks','Turns','Shore','Bamboo','Far','Slider','Ring','Joined','Window'],'glimpse')]:
    sc=bpy.data.scenes.new(name)
    for g in active:sc.collection.children.link(bpy.data.collections[g])
    sc.collection.objects.link(bpy.data.objects[cam])
    light_scene(sc,name,cam,(.74,.84,.84),2.05)
for child in s.view_layers[0].layer_collection.children:
    if child.name not in ('Glow','Moon','Night'):child.exclude=True

for a in bpy.context.screen.areas:
    if a.type=='VIEW_3D':
        a.spaces.active.region_3d.view_perspective='CAMERA'
        a.spaces.active.shading.color_type='TEXTURE'
bpy.ops.wm.save_as_mainfile(filepath=str(d/'Garden_V5_M4.blend'),compress=True)
for g in groups:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(out/(g+'.fbx')))
    obs=[o for o in bpy.data.objects if o.type=='MESH']
    for o in obs:
        e=next(m for m in inventory if m['name']==o.name and m['group']==g)
        assert e['faces']==sum(len(p.vertices)-2 for p in o.data.polygons)
        assert len(o.data.uv_layers)>0
    assert len(obs)==sum(m['group']==g for m in inventory)
print('M4_CHECK_OK')
