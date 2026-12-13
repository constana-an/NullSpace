"""M3 • permanent geometry built from M2. All dimensions in metres, Blender north +Y."""
import shutil
import bpy,bmesh,sys,json,math,random,hashlib,csv
from math import cos,sin,pi
from mathutils import Vector
from pathlib import Path
from collections import defaultdict
root,d=map(Path,sys.argv[-2:]);out=d/'art'
out.mkdir(exist_ok=True,parents=True)
base=root/'Tools/Blender/ch8/garden/M2'
art=root/'Assets/_Project/Art/GardenM2'
for texture in art.glob('*.png'):shutil.copy(texture,out)
bpy.ops.wm.open_mainfile(filepath=str(base/'Garden_V5_M2.blend'))
s=bpy.context.scene;s.name='Garden M3'
bpy.context.preferences.filepaths.save_version=0
data=json.loads((art/'GardenM2.json').read_text())
rng=random.Random(103)
for c in bpy.data.collections:c.hide_viewport=False
bpy.context.view_layer.update()
mats={t:bpy.data.materials['M2_'+t] for t in ('stone','masonry','timber','tile','wall','bronze','leaf','moss','paver','pool')}
mats['jade']=bpy.data.materials['jade']
tones={e['name']:e['tone'] for e in data['geometry']}
labels={r[0]:r[3] for r in csv.reader(open(root/'Documentation/GDD/c8/C8_Assets.csv')) if r[1]=='M3'}
groups=['Garden','Bamboo','Turns','Banks','Outer']
for g in groups:
    if g not in bpy.data.collections:s.collection.children.link(bpy.data.collections.new(g))
def remove(obj):bpy.data.objects.remove(obj,do_unlink=True)
def hit(g,name,x,y,z,w,l,h):
    data['boxes'].append(dict(group=g,name=name,center=[x,z,y],size=[w,h,l]))
for o in list(bpy.data.collections['Outer'].objects):remove(o)
for o in list(bpy.data.collections['Garden'].objects):
    if o.name.startswith(('SM_C8_Proxy_B03','SM_C8_Proxy_D06','SM_C8_Proxy_D08','SM_C8_Proxy_B04_jade')):remove(o)
    elif o.name=='SM_C8_A06_Plantain_Detail_moss':
        bm=bmesh.new();bm.from_mesh(o.data)
        bmesh.ops.delete(bm,geom=[v for v in bm.verts if -15<v.co.x<-6.2 and 11<v.co.y<16.6],context='VERTS')
        bm.to_mesh(o.data);bm.free();o.data.update()
    elif o.name.startswith('SM_C8_Proxy_B04_timber'):
        # Keep existing beam and tree trunks, retire only the simplified bamboo.
        bm=bmesh.new();bm.from_mesh(o.data)
        verts=[v for v in bm.verts if any((v.co.x-x)**2+(v.co.y-y)**2<1.18 for x,y in [(-26.6,-7.4),(-18.4,-7.8),(-25.9,2.7),(-15,-2.5),(-10.05,.18)])]
        bmesh.ops.delete(bm,geom=verts,context='VERTS');bm.to_mesh(o.data);bm.free();o.data.update()
    elif o.name=='SM_C8_Proxy_B04_wall' or o.name=='SM_C8_M2_A02_CourtWall_wall':
        bm=bmesh.new();bm.from_mesh(o.data)
        verts=[v for v in bm.verts if abs(v.co.y+9)<.16 and min(abs(v.co.x+23),abs(v.co.x+14))<.05]
        if len(verts)==8:
            bmesh.ops.delete(bm,geom=verts,context='VERTS');bm.to_mesh(o.data);o.data.update()
            print('Opened courtyard wall',o.name)
        bm.free()
data['boxes']=[b for b in data['boxes'] if not (b['name'].startswith('D06') or (b['name']=='Trunk' and b['group']=='Outer'))]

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
# Bamboo cloister. Three radial returns meet a real opening in the plaster.
state='Bamboo'
def fret(cx,kind):
    n=64
    def pos(j,k):
        angle=2*pi*j/n;u=cos(angle);v=sin(angle)
        if kind==0:
            rho=.705/(.82+max(0,-v)*.96)
        elif kind==1:rho=.625+.108*cos(4*angle)
        else:rho=.777/(abs(u)+abs(v))
        return (cx+u*(rho+k),1.585+v*(rho+k))
    def return_ring(inner,outer,depth,t):
        vs=[];fs=[]
        for j in range(n):
            a=2*pi*j/n;u=cos(a);v=sin(a)
            p=pos(j,inner)
            R=min(1.49/max(abs(u),.001),1.285/max(abs(v),.001))
            q=pos(j,outer) if outer else (cx+u*R,1.585+v*R)
            if not outer and j in (7,25,39,57):q=(cx+math.copysign(1.49,u),1.585+math.copysign(1.285,v))
            for y in [-9-depth,-9+depth]:
                for x,z in [p,q]:vs.append((x,y,z))
        for j in range(n):
            m=4*j;k=4*((j+1)%n)
            for a,b in [(0,1),(1,3),(3,2),(2,0)]:fs.append((m+a,m+b,k+b,k+a))
        piece('B03',t,vs,fs)
    return_ring(0,.048,.202,'bronze')
    return_ring(.048,.134,.176,'timber')
    return_ring(.134,None,.142,'wall')
    for j in range(0,n,8):
        x,z=pos(j,.082)
        rod('B03','bronze',(x,-9.194,z),(x,-9.16,z),.026,8)
    if kind==0:
        for i in range(5):
            x,z=pos(9+i*3,0)
            rod('B03','timber',(cx,-9,1.165),(x,-9,z),.018,6)
    elif kind==2:
        for i in [-1,1]:
            for j in [-1,1]:
                rod('B03','timber',(cx+i*.396,-9,1.585),(cx,-9,1.585+j*.396),.021,5)
                if j>0:rod('B03','timber',(cx+i*.39,-9.008,1.585),(cx+i*.791,-9,1.585),.018,6)
                if i>0:rod('B03','timber',(cx,-9.008,1.585+j*.39),(cx,-9,1.585+j*.79),.017,6)
for i,x in enumerate([-21.5,-18.5,-15.5]):
    fret(x,i)
    box('B03','tile',x,-9,2.9,3,.395,.123)
    box('B03','stone',x,-9,.294,3,.337,.092)
    box('B03','timber',x-1.49,-9,1.588,.075,.322,2.64)
box('B03','timber',-14.01,-9,1.588,.075,.322,2.64)
def bamboo(a,x,y,h):
    lean=rng.uniform(-.21,.21);tilt=rng.uniform(-.15,.15);rad=rng.uniform(.028,.054)
    def at(k):return Vector((x+lean*k,y+tilt*k,h*k-.032-.01*rad*100))
    rod(a,'moss',at(0),at(1),rad,7,rad*.61)
    for i in range(1,10):
        rod(a,'leaf',at(i/10),at(i/10+.004),rad*(1.27-i*.034),7)
    for i in range(5):
        q=.32+.15*i;p=at(q);theta=i*2.4+x*2+y
        v=Vector((cos(theta),sin(theta),0));w=Vector((-v.y,v.x,0))
        end=p+v*rng.uniform(.47,.93)+Vector((0,0,.37))
        rod(a,'moss',p,end,.014,5,.005)
        for side in [-1,1]:
            for j in range(4):
                u=p.lerp(end,.36+j*.204)
                blade(a,'moss' if j!=2 else 'leaf',u,u+.23*v+side*w*rng.uniform(.11,.24)+Vector((0,0,rng.uniform(-.22,.083))),.037)
for x,y,n in [(-26.5,-7.26,11),(-22.6,-7.44,6),(-25.73,2.74,7),(-15.21,-3.21,8),(-10.55,.1,7),(-27.01,-2.24,6),(-19.9,-7.69,4)]:
    for j in range(n):
        bamboo('B04',x+rng.uniform(-.65,.65),y+rng.uniform(-.54,.54),rng.uniform(2.4,4.93))
    for i in range(9):
        p=Vector((x+rng.uniform(-.95,.95),y+rng.uniform(-.45,.45),-.012))
        for j in range(6):
            blade('B04','moss',p,p+Vector((.17*cos(j),.17*sin(j),rng.uniform(.19,.44))),.032)
# Physical miniature landscape, seen through the middle quatrefoil.
for i in range(5):
    mound('B05','stone',-18.5+(i-2)*.351,-5.37+.19*cos(i),-.19-i*.035,.564,.52,1.29+.27*sin(i),83+i)
post('B05','masonry',-18.5,-5.3,1.26,.122,.606,None,6)
for j in range(6):
    post('B05','timber',-18.5+.434*cos(j*pi/3),-5.3+.434*sin(j*pi/3),1.36,.727,.032)
tent('B05',-18.5,-5.3,2.03,.77,.436,6)
hit('Bamboo','B05 mountain stand',-18.5,-5.38,.706,2.16,1.02,1.413)

# Straight rail modules, stepped end shoes and copper corner keys.
state='Turns'
for b in data['boxes']:
    if b['name']!='C05 Handrail' or b['center'][1]<4:continue
    x,h,y=b['center'];w,_,l=b['size'];length=max(w,l);h-=.555
    angle=0 if w>l else pi/2
    def pt(u,z):return x+u*cos(angle),y+u*sin(angle),h+z
    num=round(length/1.55)
    for j in range(num):
        u=length*((j+.5)/num-.5)
        span=length/num
        for du in (-.267,.267):
            box('C05','timber',*pt(u+span*du,.637),.045,.047,.661,angle)
        for z in (.414,.821):
            box('C05','timber',*pt(u,z),span*.553,.059,.042,angle)
        for i in (-1,1):
            for k in (-1,1):
                rod('C05','timber',pt(u+.228*i,.619),pt(u,.619+k*.213),.022,5)
        rod('C05','bronze',pt(u,.822),pt(u,.97),.038,7)
        rod('C05','bronze',pt(u,.327),pt(u,.414),.035,7)
    for sign in [-1,1]:
        p=pt((length/2-.041)*sign,1.035)
        box('C05','tile',*pt((length/2-.041)*sign,.996),.117,.13,.102,angle)
        box('C05','bronze',*p,.145,.138,.059,angle)
# Two recognisable high pavilions, square hips with a raised gable, paired eave lamps.
for x,az in [(-8.4,0),(4.4,pi/2)]:
    hip('C06',x,5.2,12.21,3.49,3.49,.964,1.022,az)
    for dx in [-1,1]:
        for dy in [-1,1]:
            u,v=x+dx*1.36,5.2+dy*1.36
            post('C06','stone',u,v,7.964,.287,.219,.164)
            post('C06','bronze',u,v,8.245,.045,.166)
            box('C06','timber',u,v,10.894,.483,.479,.22)
            for j in [-1,1]:
                rod('C06','timber',(u,v,10.38),(u+j*.484,v,11.26),.067,7)
            if dy<0:lantern('C06',u,3.39,11.21,1.1 if x>0 else .79)
# Low route returns through arch 2.4 m clear and turns into a quiet garden.
for y in [11.69,14.49]:
    box('C07','masonry',-11.1,y,1.213,7.248,.168,2.436)
    hit('Turns','C07 wall',-11.1,y,1.213,7.248,.168,2.436)
    for j in range(5):
        x=-14.62+j*1.744
        box('C07','timber',x,y,1.239,.147,.254,2.576)
        post('C07','stone',x,y,.005,.276,.169,.136)
box('C07','tile',-10.8,13.06,2.62,10.14,2.969,.338)
hit('Turns','C07 soffit',-10.8,13.06,2.62,10.14,2.969,.338)
box('C07','tile',-10.882,13.075,-.027,10.35,2.27,.048)
for i in range(17):
    x=-15.69+.601*i
    box('C07','timber',x,13.066,2.427,.114,2.862,.132)
    box('C07','stone',x,13.075,.003,.583,2.403,.023)
for j,x in enumerate([-13.88,-11.12,-8.47]):
    for y in (11.75,14.43):
        box('C07','timber',x,y,1.746,.382,.164,.718)
        box('C07','bronze',x,y,1.74,.301,.199,.573)
        for dz in [-.172,.175]:
            box('C07','timber',x,y,1.74+dz,.328,.234,.031)
# Lake pavilion and zig-zag pier. Split the eastern post to clear the bridge run.
state='Banks'
cx=6.4;cy=3
post('D06','masonry',cx,cy,-.393,.375,3.248,None,6)
post('D06','stone',cx,cy,-.032,.034,3.231,None,6)
# Row boxes approximate the hexagonal platform. Outer tips are off the travel line.
for j in range(16):
    y=(j+.5-8)*.35
    hit('Banks','D06 platform',cx,cy+y,-.16,2*(3.231-abs(y)/math.sqrt(3)),.35,.32)
def lakept(j,r,z):return (cx+r*cos(j*pi/3),cy+r*sin(j*pi/3),z)
for i in range(6):
    beam('D06','timber',lakept(i,2.812,3.08),lakept(i+1,2.812,3.08),.226,.246)
    beam('D06','bronze',lakept(i,2.865,2.936),lakept(i+1,2.865,2.936),.093,.066)
    beam('D06','tile',lakept(i,3.249,-.111),lakept(i+1,3.249,-.111),.074,.083)
    if i in (1,2,3):
        a=lakept(i,2.59,.475);b=lakept(i+1,2.59,.475)
        beam('D06','timber',a,b,.411,.114)
        for q in (.211,.784):
            x,y,z=Vector(a).lerp(Vector(b),q)
            post('D06','stone',x,y,.001,.436,.134,.094,8)
        for k in range(6):
            x,y,z=Vector(a).lerp(Vector(b),(k+.5)/6)
            hit('Banks','D06 bench',x,y,.266,.433,.417,.532)
for j in [1,2,3,4,5,-.511,.511]:
    x,y,z=lakept(j,2.81,0)
    post('D06','timber',x,y,-.861,4.234,.133,.108)
    post('D06','stone',x,y,-.178,.443,.212,.171)
    post('D06','bronze',x,y,.25,.089,.163)
    for k in range(3):
        box('D06','timber',x,y,2.776+.178*k,.391+.23*k,.39+.13*k,.184,j*pi/3)
    hit('Banks','D06 column',x,y,1.541,.34,.34,3.082)
tent('D06',cx,cy,3.184,3.866,2.024,6)
for i in (0,2,4):
    lantern('D06',*lakept(i+.5,2.448,3.098),1.12)
for b in list(data['boxes']):
    if b['name']!='D07 Planks':continue
    x,z,y=b['center'];w,h,l=b['size']
    if min(l,w)<.14:continue
    vertical=l>w;n=math.ceil(max(l,w)/.295)
    for i in range(n):
        t=(i+.5)/n-.5
        u,v=(x,y+l*t) if vertical else (x+w*t,y)
        dx,dy=(w-.022,l/n-.009) if vertical else (w/n-.009,l-.021)
        box('D07','timber',u,v,z+h/2+.001,dx,dy,.028)
        for sign in (-1,1):
            xx,yy=(u+sign*(w/2-.15),v) if vertical else (u,v+sign*(l/2-.161))
            post('D07','bronze',xx,yy,z+h/2+.012,.011,.019,None,6)
    for a in (-1,1):
        for r in (-1,1):
            u,v=x+(w/2-.24)*a,y+(l/2-.24)*r
            post('D07','timber',u,v,-1.046,.94,.139,.117)
            post('D07','tile',u,v,-.355,.074,.153)
# Three depth bands of lotus. Closed leaf cups have a radial slit, rolled rim and stem.
for k,(x,y) in enumerate([(-5.73,-8.16),(-7.46,-2.93),(1.66,4.92),(13.6,-8.74),(8.79,-12.54),(17.97,-6.08)]):
    for j in range(11):
        u=x+rng.uniform(-1.37,1.37);v=y+rng.uniform(-1.26,1.26);h=-.423+j*.019
        r=rng.uniform(.116,.326)
        post('D08','moss',u,v,-.786-.007*j,.79+h+.007*j,.013)
        top=[(u,v,h)];a=rng.uniform(0,6)
        for i in range(15):
            t=a+i*6.11/14
            top.append((u+r*cos(t),v+r*sin(t),h+r*(.09+.085*cos(t*3))))
        verts=top+[(xx,yy,z-.009) for xx,yy,z in top]
        fs=[(0,i,i+1) for i in range(1,15)]+[(16,i+17,i+16) for i in range(1,15)]
        fs.extend([(i,(i+1)%16,(i+1)%16+16,i+16) for i in range(16)])
        piece('D08','moss' if j%3 else 'leaf',verts,fs)
        if j in (4,10):
            post('D08','moss',u,v,h-.023,.292,.014)
            for m in range(7):
                t=m*2*pi/7
                blade('D08','wall',(u,v,h+.246),(u+.13*cos(t),v+.13*sin(t),h+.358),.061)
            post('D08','bronze',u,v,h+.24,.084,.032,.048)
for i,(x,y,h) in enumerate([(-8.94,-11.43,5.15),(19.34,-13.48,5.88),(16.77,7.55,4.96)]):
    a=Vector((x,y,-.86));b=a+Vector((.21,.03,h*.72));c=b+Vector((-.68,.348,h*.446))
    rod('D08','timber',a,b,.255,10,.171);rod('D08','timber',b,c,.175,9,.076)
    hit('Banks','D08 willow',x+.11,y,1.43,.395,.43,2.86)
    for j in range(10):
        t=j*2.4+i;start=b.lerp(c,j*.11)
        end=start+Vector((cos(t)*1.84,sin(t)*1.87,.947))
        rod('D08','timber',start,end,.089,6,.036)
        for k in range(6):
            q=end.lerp(start,.125*k)
            u=q+Vector((.46*cos(t+k),.42*sin(t+k),.11))
            rod('D08','moss',q,u,.022,5)
            v=u+Vector((.196,.27,-rng.uniform(1.36,2.76)))
            rod('D08','moss',u,v,.016,5,.006)
            for f in range(9):
                p=u.lerp(v,f*.118)
                blade('D08','moss' if f%4 else 'leaf',p,p+Vector((.128*(-1)**f,.098,-.216)),.037)

state='Outer'
# Detached exterior. Nothing from the interior is rendered in this state.
box('J01','paver',0,0,-.23,116,116,.46)
for i in range(4):
    ang=i*pi/2
    def q(x,y,z):return x*cos(ang)-y*sin(ang),x*sin(ang)+y*cos(ang),z
    for start,end in ([(-47.91,-1.613),(1.613,47.91)] if i==0 else [(-47.91,47.91)]):
        n=round((end-start)/3.2)
        for j in range(n):
            x=start+(j+.5)*(end-start)/n
            w=(end-start)/n
            box('J01','wall',*q(x,-48,1.505),w-.002,.28,3.034,ang)
            box('J01','masonry',*q(x,-48,.14),w-.012,.369,.259,ang)
            box('J01','tile',*q(x,-48,3.02),w-.006,.49,.151,ang)
            box('J01','tile',*q(x,-48,3.135),w-.014,.246,.134,ang)
            if j%4==1:
                box('J01','wall',*q(x,-48,1.56),.45,.421,2.74,ang)
                box('J01','tile',*q(x,-48,2.9),.57,.548,.118,ang)
    for x in range(-44,45,8):
        box('J01','stone',*q(x,-51.47,.013),7.978,.174,.045,ang)
    box('J01','masonry',*q(0,-55,.37),109.72,.55,.771,ang)
    box('J01','tile',*q(0,-55,.799),109.68,.62,.103,ang)
    hit('Outer','J01 parapet',*q(0,-55,.426),109.72 if i%2==0 else .55,.55 if i%2==0 else 109.72,.854)
    box('J01','wall',*q(0,-57.46,1.63),114,.41,3.28,ang)
    hit('Outer','J01 boundary',*q(0,-57.46,1.63),114 if i%2==0 else .41,.41 if i%2==0 else 114,3.28)
    for j in range(9):
        u,v,_=q(j*14-57,-76-rng.uniform(0,16),0)
        mound('J01','jade',u,v,-12-(9*i+j)*.138,17,17,rng.uniform(24,37),726+9*i+j)
    x,y,_=q(47.99,-47.99,0)
    box('J01','wall',x,y,1.463,.5,.5,2.982)
    box('J01','tile',x,y,3.049,.709,.706,.293)
# Outer copy of the interior timber gate, with the same hinge positions.
for o in list(bpy.data.collections['Garden'].objects):
    if '_A01_' not in o.name:continue
    duplicate=o.copy();duplicate.data=o.data.copy()
    duplicate.data.transform(__import__('mathutils').Matrix.Translation((21,-32,0)))
    duplicate.name=o.name.replace('_A01_','_J02_')
    bpy.data.collections['Outer'].objects.link(duplicate)
    tones[duplicate.name]=tones[o.name]
hip('J02',0,-48,3.24,5.36,3.12,1.082,.968)
for side in [-1,1]:
    hit('Outer','J02 gatepost',side*1.5,-48,1.59,.416,.67,3.18)
    hit('Outer','J02 leaf',side*1.5,-47.35,1.3,.16,1.25,2.6)
    lantern('J02',side*1.932,-48.22,3.25,1.29)
# A crooked pine on the left singles out the entrance. The other walls are quiet.
for i,(x,y,h) in enumerate([(-5.6,-48.88,5.38),(-52.77,23,4.5),(52.92,37,5.14),(18,52.8,4.19)]):
    a=Vector((x,y,0));b=a+Vector((.31,.14,.52*h));c=b+Vector((-.82,.27,.49*h))
    rod('J02','timber',a,b,.246,10,.16);rod('J02','timber',b,c,.183,9,.09)
    hit('Outer','J02 pine',x+.09,y,1.6,.47,.51,3.2)
    for j in range(7):
        p=b.lerp(c,j/6);t=j*2.41+i
        u=p+Vector(((2.44-.31*j)*cos(t),1.32*sin(t),.41))
        rod('J02','timber',p,u,.093,7,.038)
        mound('J02','moss',u.x,u.y,u.z-.135,1.37,1.11,.788,885+i*7+j,True)
# Screen behind the gate hides the empty inner shell until the player crosses.
box('J02','wall',0,-40,1.5,14,.38,3)
box('J02','tile',0,-40,3.05,14.15,.55,.18)
for g in groups:
    for o in list(bpy.data.collections[g].objects):
        if not len(o.data.polygons):remove(o)
        elif any(len(p.vertices)>4 for p in o.data.polygons):
            bm=bmesh.new();bm.from_mesh(o.data)
            bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>4])
            bm.to_mesh(o.data);bm.free();o.data.update()
for (g,a,t),(vs,fs) in batch.items():
    name='SM_C8_M3_'+a+'_'+labels[a]+'_'+t
    me=bpy.data.meshes.new(name);me.from_pydata(vs,[],fs);me.update()
    bm=bmesh.new();bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bmesh.ops.triangulate(bm,faces=list(bm.faces))
    bm.to_mesh(me);bm.free();me.update()
    o=bpy.data.objects.new(name,me);bpy.data.collections[g].objects.link(o)
    finish(o,t)
def route(name,points,scene=1):
    data['paths'].append(dict(id=name,scene=scene,points=[dict(x=x,y=z,z=y) for x,y,z in points]))
route('west_return',[(-6,8,0),(-6,13.06,0),(-15.6,13.06,0),(-15.6,2,0),(-12.2,2,0)])
route('bamboo_windows',[(-21,-11.66,0),(-18.5,-11.66,0),(-15.5,-11.66,0)])
route('boardwalk_return',[(21.2,-1,0),(12.6,-1,0),(12.6,3,0),(6.4,3,0),(6.4,-1,0),(0,-1,0),(0,-17,0)],2)
route('outer_reverse',[(-50,-50,0),(50,-50,0),(50,50,0),(-50,50,0),(-50,-50,0)],6)
frames=json.loads((art/'Views.json').read_text())
newshots=[
('arrival',(0,1.65,-54),0,3,6),('outside',(-29,1.65,-50.6),83,1,6),('corner',(50,1.65,50),-132,2,6),
('fret',(-18.5,1.65,-12.57),0,0,1),('borrow',(-18.5,1.65,-10.28),0,0,1),
('grove',(-24.47,1.65,-6.84),44,3,1),('turn',(-8.4,9.65,9.51),169,6,1),
('passage',(-6.3,1.65,13.05),-90,1,1),('pavilion',(4.05,1.65,-1.28),30,8,2),
('teahouse',(0,1.65,-4.15),42,4,2),('bench',(6.4,1.65,3.1),-147,0,2),('walkway',(12.7,1.65,-1.18),-43,3,2),
('willow',(-4.2,1.65,-13.64),-46,1,1),('straight',(-1.46,5.65,10),90,0,1),
('outer_back',(0,1.65,50),180,2,6),('east',(50,1.65,0),183,1,6),('west',(-50,1.65,0),1,1,6)]
for n,(x,z,y),yaw,pitch,scene in newshots:
    frames['shots'].append(dict(name=n,scene=scene,eye=dict(x=x,y=z,z=y),yaw=yaw,pitch=pitch))
    ca=bpy.data.cameras.new(n);cam=bpy.data.objects.new(n,ca);s.collection.objects.link(cam)
    ca.sensor_fit='VERTICAL';ca.angle_y=math.radians(75);cam.location=(x,y,z)
    cam.rotation_euler=(math.radians(90+pitch),0,-math.radians(yaw));ca.display_size=.15
s.camera=bpy.data.objects['fret']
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
(out/'GardenM3.json').write_text(json.dumps(data,separators=(',',':')))
(d/'Inventory.json').write_text(json.dumps(dict(collision=hashlib.sha256(json.dumps(data["boxes"],sort_keys=True).encode()).hexdigest(),meshes=inventory),indent=2))

for g in ['Night','Summit','Stone','Outer','Joined']:bpy.data.collections[g].hide_viewport=True
for a in bpy.context.screen.areas:
    if a.type=='VIEW_3D':
        a.spaces.active.region_3d.view_perspective='CAMERA'
        a.spaces.active.shading.color_type='TEXTURE'
bpy.ops.wm.save_as_mainfile(filepath=str(d/'Garden_V5_M3.blend'),compress=True)
for g in groups:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(out/(g+'.fbx')))
    obs=[o for o in bpy.data.objects if o.type=='MESH']
    for o in obs:
        e=next(m for m in inventory if m['name']==o.name and m['group']==g)
        assert e['faces']==sum(len(p.vertices)-2 for p in o.data.polygons)
        assert len(o.data.uv_layers)>0
    assert len(obs)==sum(m['group']==g for m in inventory)
print('M3_CHECK_OK')
