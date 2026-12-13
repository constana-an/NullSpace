"""M5 • the study and the summit. All dimensions in metres, Blender north +Y."""
import shutil
import bpy,bmesh,sys,json,math,random,hashlib,csv
from math import cos,sin,pi
from mathutils import Vector
from pathlib import Path
from collections import defaultdict
root,d=map(Path,sys.argv[-2:]);out=d/'art'
out.mkdir(exist_ok=True,parents=True)
base=root/'Tools/Blender/ch8/garden/M4'
art=root/'Assets/_Project/Art/GardenM4'
for texture in (art.parent/'GardenM2').glob('*.png'):shutil.copy(texture,out)
bpy.ops.wm.open_mainfile(filepath=str(base/'Garden_V5_M4.blend'))
s=bpy.context.scene;s.name='Garden M5'
bpy.context.preferences.filepaths.save_version=0
data=json.loads((art/'GardenM4.json').read_text())
rng=random.Random(103)
for c in bpy.data.collections:c.hide_viewport=False
bpy.context.view_layer.update()
mats={t:bpy.data.materials['M2_'+t] for t in ('stone','masonry','timber','tile','wall','bronze','leaf','moss','paver','pool')}
mats['jade']=bpy.data.materials['jade']
tones={e['name']:e['tone'] for e in data['geometry']}
labels={r[0]:r[3] for r in csv.reader(open(root/'Documentation/GDD/c8/C8_Assets.csv')) if r[1]=='M5'}

# M4 uses separate scene collections. Work in a new view without mutating the saved M4 file.
for child in s.view_layers[0].layer_collection.children:child.exclude=False
for c in bpy.data.collections:c.hide_render=False
bpy.context.view_layer.update()
for key in ('paper','amber','luna','karst','blue','haze'):mats[key]=bpy.data.materials['M4_'+key]
for key,col in dict(cloud=(.86,.908,.876),inkstone=(.122,.283,.268),silk=(.8,.64,.38),lacquer=(.52,.122,.068),lakelet=(.062,.42,.49)).items():
    mat=mats[key]=bpy.data.materials.new('M5_'+key);mat.diffuse_color=(*col,1);mat.use_nodes=True
    mat.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=(*col,1)
labels['I01']='FarTower';labels['H02']='Octagon'
groups=['Garden','Study','Summit','Far','Peak','Mist']
for g in groups:
    if g not in bpy.data.collections:s.collection.children.link(bpy.data.collections.new(g))
def remove(obj):bpy.data.objects.remove(obj,do_unlink=True)
def hit(g,name,x,y,z,w,l,h):
    data['boxes'].append(dict(group=g,name=name,center=[x,z,y],size=[w,h,l]))

for g in ('Garden','Far','Summit'):
    for o in list(bpy.data.collections[g].objects):
        if g!='Garden' or any(k in o.name for k in ('_H03_','_H04_')):remove(o)
data['boxes']=[b for b in data['boxes'] if b['group'] not in ['Far','Summit'] and not b['name'].startswith('H03')]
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

# Study in the southwest corner of the summit window. Coordinates are Blender XYZ.
state='Study'
X=23.4
def vase(a,t,x,y,z,r,h):
    for dr,dt,rr,ht in [(1,0,.76,.11),(.76,.101,1.24,.304),(1.24,.389,1.08,.259),(1.08,.634,.51,.186),(.51,.812,.48,.12),(.48,.921,.68,.079)]:
        post(a,t,x,y,z+dt*h,ht*h,r*dr,r*rr,12)
def lamp(a,x,y,z,k=1):
    post(a,'bronze',x,y,z-.019*k,.089*k,.193*k,.151*k,8)
    post(a,'timber',x,y,z+.053*k,.184*k,.092*k,.064*k,8)
    post(a,'bronze',x,y,z+.199*k,.081*k,.163*k,.212*k,8)
    post(a,'paper',x,y,z+.263*k,.506*k,.196*k,.186*k,8)
    for j in range(8):
        u=j*pi/4
        rod(a,'bronze',(x+.195*k*cos(u),y+.195*k*sin(u),z+.266*k),(x+.187*k*cos(u),y+.187*k*sin(u),z+.78*k),.013*k,6)
    post(a,'timber',x,y,z+.757*k,.089*k,.218*k,.084*k,8)
    post(a,'bronze',x,y,z+.835*k,.081*k,.047*k,.016*k)
def pine(a,x,y,z,k,sign,seed):
    rr=random.Random(seed)
    def point(u,v,h):return Vector((x+k*u*sign,y+v*k,z+h*k))
    arm=[point(*p) for p in [(0,0,-.19),(.22,.05,.73),(.05,.096,1.24),(.68,.17,1.91),(.74,.055,2.36),(1.22,.11,2.85)]]
    for i in range(5):
        rod(a,'timber',arm[i],arm[i+1],k*(.151-.019*i),9,k*(.139-.019*i))
    for j in range(10):
        i=1+j//2
        u=(1.19-.093*i)*(-1)**j
        v=rr.uniform(-.67,.74)
        p=arm[i].lerp(arm[i-1],.12*(j%2));q=p+Vector((u*.61*sign,v*.74,.41))*k
        b=p+Vector((u*sign,v,.31))*k
        rod(a,'timber',p,q,.061*k,7,.044*k)
        rod(a,'timber',q,b,.046*k,7,.022*k)
        for h in range(4):
            t=h*1.83
            w=b+Vector((.33*cos(t),.29*sin(t),.108+.14*(h%2)+.023*h+.0062*j))*k
            rod(a,'timber',b.lerp(q,.044*h),w,.027*k,6,.012*k)
            mound(a,'moss' if h!=1 else 'leaf',w.x,w.y,w.z-.056*k,(.43+.21*rr.random())*k,.443*k,.237*k,j*12+h+seed,True)

# Side table, writing set and folded folios.
box('H03','timber',21.31,20.55,8.718,1.196,2.244,.124)
box('H03','bronze',21.31,20.55,8.696,1.201,2.253,.022)
hit(state,'H03 writing desk',21.31,20.857,8.39,1.196,1.598,.78)
for x in (20.834,21.787):
    box('H03','timber',x,20.55,8.584,.078,2.082,.167)
    box('H03','timber',x,20.55,8.193,.053,2.05,.064)
    for y in (19.548,21.552):
        post('H03','timber',x,y,7.979,.734,.068,.057,8)
        post('H03','bronze',x,y,7.996,.097,.079,.066,8)
        for h in (-1,1):box('H03','bronze',x,y+(.164 if y<20 else -.164)+.047*h,8.582,.085,.027,.088)
for y in (19.548,21.552):
    box('H03','timber',21.31,y,8.575,1.012,.119,.162)
lamp('H03',21.103,21.371,8.78,.97)
box('H03','silk',21.55,19.97,8.789,.535,.717,.019,-.088)
for j in range(2):
    y=19.62+.704*j
    rod('H03','timber',(21.219+.062*j,y+.029,8.813),(21.807+.062*j,y-.029,8.813),.028,10)
for i in range(7):
    for j in range(4):
        if (i+j)%6!=2:
            box('H03','tile',21.39+.067*j+.005*i,19.782+i*.059-.006*j,8.799,.028,.029,.003,.15*i)
post('H03','lacquer',21.691,20.21,8.795,.009,.041,None,8)
vase('H03','blue',20.947,20.006,8.777,.089,.24)
for j in range(4):
    end=Vector((20.936+.055*cos(2*j),20.013+.093*sin(j*3),9.231+.043*j))
    rod('H03','timber',(20.946,20,8.853),end,.011,7)
    rod('H03','tile',end,end+Vector((.004,.01,.079)),.019,7,.004)
# Shorten the writing bay to preserve the original transverse route at northing 19.6.
def resize_table(aid):
    for (g,code,t),(vs,fs) in batch.items():
        if code==aid:
            vs[:]=[(x,20.857+(y-20.55)*.712,h) for x,y,h in vs]
resize_table('H03')
resize_table('H02')
# Cabinet facing west with unevenly spaced dividers and bound volumes.
box('H03','timber',26.045,19.46,9.441,.129,4.203,2.934)
hit(state,'H03 bookcase',25.88,19.46,9.421,.558,4.194,2.842)
for j in range(6):
    h=8.123+j*.533
    box('H03','timber',25.847,19.46,h,.533,4.26,.084)
    box('H03','bronze',25.575,19.46,h-.01,.027,4.19,.022)
    if j==5:continue
    for col in range(4):
        y=17.44+1.01*col
        if (col+j)%4==0:
            vase('H03','lakelet' if j%2 else 'wall',25.803,y+.51,h+.039,.139,.409)
        else:
            for b in range(6):
                ht=rng.uniform(.259,.414)
                u=y+.098+.096*b
                box('H03',('tile','lacquer','blue','silk','moss')[rng.randrange(5)],25.809,u,h+.035+ht/2,.302,.088,ht)
                box('H03','wall',25.655,u,h+ht-.069,.013,.036,.117)
for j in range(5):
    box('H03','timber',25.855,17.44+1.01*j,9.435,.453,.059,2.91)
# Recessed ceiling and north wall fretwork, clear of the octagon.
for j in range(8):
    box('H03','timber',23.4,17.34+j*.619,11.356,5.84,.099,.147)
for side in (-1,1):
    for dx in [.81,1.832,2.466]:
        box('H03','timber',X+side*dx,19.58,11.319,.105,4.821,.118)
    for k in range(4):
        x=X+side*(1.969+.162*k)
        box('H03','bronze',x,21.858,9.646,.029,.069,2.994)
    for k in range(8):
        h=8.267+.371*k
        box('H03','timber',X+side*2.21,21.828,h,.666,.088,.046)
    for i in range(3):
        x=X+side*(1.105+.246*i);h=10.788-.24*i
        box('H02','bronze',x,21.798,h,.294,.072,.045)
        box('H02','bronze',x+side*.124,21.801,h-.129,.043,.073,.26)
    box('H02','timber',X+side*2.691,21.818,9.72,.152,.163,3.523)
box('H02','timber',X,21.82,11.169,5.634,.178,.172)
box('H02','bronze',X,21.725,11.114,5.426,.037,.044)
# Palm-size three landmarks in a shallow glazed tray.
u=21.38;v=20.783
box('H04','blue',u,v,8.819,.85,.582,.083)
box('H04','lakelet',u,v,8.868,.802,.536,.026)
for sign in (-1,1):
    box('H04','bronze',u+sign*.406,v,8.872,.032,.574,.068)
    box('H04','bronze',u,v+sign*.276,8.871,.798,.035,.065)
for i in range(7):
    mound('H04','stone',u-.314+.089*i,v+.182,8.852-.0042*i,.073,.088,.089+.093*sin(i*1.49)**2,i+29)
for j,(x,y,l,h) in enumerate([(-.212,-.116,.242,.071),(-.041,.083,.501,.154),(.23,.022,.199,.125)]):
    for dx in [-1,1]:
        post('H04','timber',u+x+dx*l*.365,v+y,8.865,h+.018,.011,None,7)
    box('H04','tile',u+x,v+y,8.88+h,l,.092,.022)
    box('H04','tile',u+x,v+y,8.896+h,l-.034,.037,.018)
    if j==0:
        for sign in (-1,1):box('H04','wall',u+x+sign*.087,v+y,8.916,.081,.021,.079)
for j in range(7):
    post('H04','stone',u+.267-.059*j,v-.145+.069*sin(j*.56),8.837+.0023*j,.058,.031,None,8)
for i in range(4):
    post('H04','lacquer',u-.242+.121*i,v+.069,8.864,.174,.008,None,7)
box('H04','lacquer',u-.036,v+.063,8.973,.481,.024,.018)
for j in range(3):
    x=u+.233+.036*j;y=v-.074-.041*j
    post('H04','timber',x,y,8.862,.119+.02*j,.012)
    mound('H04','moss',x,y,8.938+j*.022,.051,.046,.075,619+j,True)
resize_table('H04')
# Repeating timber screen on the back of the white partition.
for i in range(3):
    x=21.86+1.54*i
    box('H03','timber',x,17.242,9.675,1.456,.124,2.567)
    box('H03','silk',x,17.304,9.675,1.362,.033,2.422)
    for j in range(9):
        box('H03','timber',x+.157*(j-4),17.338,9.665,.028,.045,2.467)
    for j in range(5):
        box('H03','timber',x,17.349,8.628+j*.518,1.392,.054,.048)
    for j in [-1,1]:
        box('H03','timber',x,17.352,9.671+j*.386,1.393,.057,.033)
# Leaning pine on a shallow water plinth beside the window.
box('H05','masonry',26.521,23.799,7.653,2.194,2.472,.612)
box('H05','stone',26.521,23.799,7.966,2.254,2.51,.115)
box('H05','lakelet',26.521,23.799,8.021,2.07,2.32,.046)
for j in range(5):
    mound('H05','stone',26.696+.51*cos(j*1.8),23.72+.49*sin(j*1.8),7.864-j*.024,.421,.44,.43+.38*cos(j)**2,j+38)
pine('H05',26.892,23.923,8.232,.991,-1,51)
hit(state,'H05 plinth',26.521,23.799,7.716,2.25,2.51,.611)
hit(state,'H05 pine',26.877,23.858,9.32,.73,.81,2.631)


# Common silhouette. The image of each far vertex at lock is the image of
# the corresponding near vertex, by uniform expansion around the design eye.
TY=69.5
tierHeights=[0,3.89,7.01,9.92,12.63,15.16,17.51]
def tower(far):
    global state
    state='Far' if far else 'Peak';a='I01' if far else 'I03'
    def p(j,r,h):
        theta=(j+.5)*pi/4
        return Vector((X+r*sin(theta),TY-r*cos(theta),8+h))
    def tier(t,r0,r1,z,h):
        vs=[p(j,r,z+dz) for r,dz in [(r0,0),(r1,h)] for j in range(8)]
        piece(a,t,vs,[tuple(reversed(range(8))),tuple(range(8,16))]+[(i,(i+1)%8,(i+1)%8+8,i+8) for i in range(8)])
    tier('masonry',4.268,4.187,-.71,.918)
    tier('stone',4.231,4.219,.137,.226)
    for level,z in enumerate(tierHeights):
        H=(tierHeights+[19.74])[level+1]-z
        r=3.412-.271*level
        eave=r+1.215-.052*level
        tier('wall',r,r-.067,z+.059,H*.786)
        tier('lacquer',r+.147,r+.136,z+.108,.31)
        tier('timber',r+.231,r+.274,z+H*.654,.287)
        tier('bronze',r+.297,r+.304,z+H*.71,.063)
        vs=[];fs=[]
        for t in (0,.22,.55,1):
            radius=eave*(1-t)+(r-.31)*t
            for j in range(8):
                A=p(j,radius,z+H*(.756+.283*t**1.54))
                B=p(j+1,radius,A.z-8)
                vs.extend([A+Vector((0,0,.318*(1-t)**3)),A.lerp(B,.5)])
        for i in range(3):
            for j in range(16):
                k=i*16+j;m=i*16+(j+1)%16;fs.append((k,m,m+16,k+16))
        fs.extend([tuple(reversed(range(16))),tuple(range(48,64))])
        piece(a,'tile',vs,fs)
        for j in range(8):
            q=p(j,r,z+.21)
            post(a,'lacquer',q.x,q.y,q.z,H*.76,.154 if not level else .097,.085,8)
            rod(a,'tile',vs[2*j].lerp(vs[2*j+16],.417),p(j,eave+.332,vs[2*j].z-7.66),.112,7,.039)
            mid=(p(j,r,z+.2)+p(j-1,r,z+.2))*.5
            rot=j*pi/4
            def panel(t,width,depth,y0,height,shift=0,offset=0):
                box(a,t,mid.x+sin(rot)*offset+cos(rot)*shift,mid.y-cos(rot)*offset+sin(rot)*shift,8+z+y0+height/2,width,depth,height,rot)
            panel('timber',r*.482,.16,.422,H*.495)
            panel('amber' if level%3==1 else 'silk',r*.388,.071,.55,H*.396,0,.091)
            if far:continue
            for i in range(3):
                rod(a,'tile',vs[2*j+16*i],vs[2*j+16*(i+1)],.084,8)
            for side in [-1,1]:
                for i in range(5):
                    f=(i+.5)/5
                    v0=vs[2*j+1].lerp(vs[(2*j+1+side)%16],f)
                    v1=vs[2*j+33].lerp(vs[32+(2*j+1+side)%16],f)
                    rod(a,'tile',v0,v1,.066,6,.038)
            for i in range(-3,4):
                panel('timber',.042,.092,.512,H*.417,r*.064*i,.137)
            for i in (0,.26,.77,1):panel('timber',r*.44,.085,.521+H*.396*i,.063,0,.176)
            for k in range(3):
                panel('lacquer',.31+.241*k,.247+k*.085,H*.601+.086*k,.097,0,.292+k*.046)
            if not level:
                for side in [-1,1]:
                    panel('bronze',.055,.067,.436,1.936,side*.753,.123)
                    panel('timber',.392,.116,.556,1.706,side*.947,.079)
                    panel('bronze',.071,.163,1.298,.245,side*.157,.166)
                    for j1 in range(4):
                        panel('lacquer',.031,.066,.631,1.574,side*(.833+j1*.079),.158)
                panel('lacquer',1.474,.089,.422,.401,0,.183)
                panel('timber',1.362,.102,2.462,.379,0,.499)
                panel('bronze',1.167,.071,2.522,.24,0,.564)
                for b in [-1,1]:
                    panel('timber',.876,.164,2.307,.087,b*.804,.232)
    tier('tile',1.902,.154,19.661,1.406)
    post(a,'bronze',X,TY,28.87,3.13,.136,.021)
    for j in range(7):
        post(a,'bronze',X,TY,29.03+.272*j,.131,.522-.046*j,.389-.041*j,12)
    if far:
        pivot=Vector((X,20.85,9.65))
        for (g,aid,t),(vs,fs) in batch.items():
            if g==state:vs[:]=[pivot+2.65*(Vector(v)-pivot) for v in vs]
    else:
        for j in range(8):
            v=p(j,3.654,0)
            post(a,'stone',v.x,v.y,7.984,.712,.249,.193)
            post(a,'lacquer',v.x,v.y,8.633,2.501,.146,.114)
            post(a,'bronze',v.x,v.y,8.667,.1,.158)
            lamp(a,v.x,v.y,9.61,.683)
tower(True);tower(False)
for i in range(14):
    y=(i-6.5)*.553
    r=min(3.949,(5.16-abs(y)))
    hit('Peak','I03 tower foot',X,TY+y,10.71,r*2,.553,5.48)
# Continuous dry threshold; deck, pause terrace, ridge walk and pagoda apron.
state='Summit'
for seg,(lo,hi,w) in enumerate([(22.4,27.2,2.6),(27.2,35.2,11.2),(35.2,61.6,3.6),(61.6,77.6,17.2)]):
    y=(lo+hi)/2
    hit('Summit','I02 apron '+str(seg),X,y,7.65,w,hi-lo,.7)
    box('I02','masonry',X,y,7.559,w-.055,hi-lo-.036,.852)
    rows=round((hi-lo)/.802);cols=round(w/1.269)
    sw=w/cols;sh=(hi-lo)/rows
    for i in range(rows):
        for j in range(cols):
            x=X+(j-(cols-1)/2)*sw
            box('I02','paver' if (i+j*2)%7 else 'stone',x,lo+(i+.5)*sh,7.919,sw-.011,sh-.011,.162)
    for sign in [-1,1]:
        x=X+sign*(w*.5-.087)
        box('I02','stone',x,y,7.954,.189,hi-lo-.018,.109)
        if seg==0:continue
        n=round((hi-lo)/2.59)
        a=lo+.239;b=hi-.239
        for i in range(n+1):
            yy=a+i*(b-a)/n
            post('I02','masonry',x,yy,7.922,.939,.129,.101,8)
            post('I02','stone',x,yy,8.805,.158,.153,.115,8)
            post('I02','bronze',x,yy,8.95,.193,.098,.023,8)
            if i<n:
                for h in (8.25,8.689):box('I02','stone',x,yy+(b-a)/(2*n),h,.103,(b-a)/n+.013,.106)
        hit('Summit','I02 side rail',x,y,8.456,.195,hi-lo-.242,.912)
for y in [22.448,23.985,25.591,27.141]:
    box('I02','bronze',X,y,8.003,2.258,.042,.012)
for y,span in [(27.2,2.61),(35.2,3.63),(61.6,3.63),(77.6,.01)]:
    w=11.2 if y<60 else 17.2
    for side in (-1,1):
        x=X+side*(w+span)*.25
        box('I02','stone',x,y,8.12,(w-span)*.5-.042,.175,.258)
        hit(state,'I02 end curb',x,y,8.118,(w-span)*.5-.026,.17,.249)
for side in [-1,1]:
    for u,v in [(4.162,29.227),(4.149,33.276),(3.126,63.8),(5.73,70.373)]:
        x=X+side*u
        post('I02','masonry',x,v,7.96,.138,.486,.332,8)
        post('I02','stone',x,v,8.065,.764,.216,.128,8)
        post('I02','stone',x,v,8.747,.127,.391,None,8)
        lamp('I02',x,v,8.865,1.203)
        post('I02','tile',x,v,9.763,.379,.466,.043,8)
        hit(state,'I02 stone lamp',x,v,8.95,.665,.663,1.92)
    for u,y,q in [(4.71,31.5,1.17),(7.02,65.08,1.82),(6.419,74.25,1.281)]:
        pine('I02',X+side*u,y,8.011,q,-side,int(y*10))
        for j in range(4):mound('I02','stone',X+side*(u+.526*cos(j*2)),y+.382*sin(j*2),7.734-.014*j,.58,.46,.539+.213*sin(j),51+j)
        hit(state,'I02 pine rock',X+side*u,y,8.947,1.191,1.24,1.92)
# Clustered foundations disappear into the clouds below the rest terrace.
for i in range(9):
    a=2*pi*i/9
    mound('I02','inkstone',X+3.28*cos(a),31.13+1.91*sin(a),-11.04-i*.049,2.36,2.04,18.49+i*.049,76+i)
for q in range(4):
    y=37.44+6.984*q
    mound('I02','inkstone',X+.42*cos(q),y,-12.3-q*.063,1.884,2.18,19.78+q*.063,297+q)
# The horizon stays alive in both states. No collider crosses the sea.
state='Mist'
box('I04','cloud',X,115,-4,472,212,.684)
for j in range(3):
    for k in range(31):
        x=X+(k-15)*(4.3+3.28*j)+rng.uniform(-1.95,1.95)
        y=32+54*j+rng.uniform(-8,23)
        if abs(x-X)<(10+8*j):continue
        r=rng.uniform(3.61,8.6)+j*1.85
        top=rng.uniform(7.3,27.6)+j*8
        if abs(x-X)<18:top*=.533
        base=-21-j*2.36-.064*k
        mound('I04','inkstone',x,y,base,r,r*1.17,top-base,383+32*j+k)
        for h in range(3):
            mound('I04','inkstone',x+.67*r*cos(2*h),y-.43*r,base-.031-.014*h,r*.42,.511*r,top*.711-base-h*2,783+127*j+k*4+h)
for i in range(19):
    u=i*pi*2/19
    mound('I04','inkstone',X+5.91*cos(u),TY+5.229*sin(u),-18-i*.07,3.08,3.33,25.36+i*.07+sin(i)*.41,i+511)
mound('I04','inkstone',X,TY,-17.25,8.18,8.12,25.22,420)

for (g,a,t),(vs,fs) in batch.items():
    name='SM_C8_M5_'+a+'_'+labels[a]+'_'+t
    me=bpy.data.meshes.new(name);me.from_pydata(vs,[],fs);me.update()
    bm=bmesh.new();bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bmesh.ops.triangulate(bm,faces=list(bm.faces))
    bm.to_mesh(me);bm.free();me.update()
    o=bpy.data.objects.new(name,me);bpy.data.collections[g].objects.link(o)
    finish(o,t)
def route(name,points,scene=1):
    data['paths'].append(dict(id=name,scene=scene,points=[dict(x=x,y=z,z=y) for x,y,z in points]))


route('tower_approach',[(X,19.6,8),(X,26,8),(X,35.4,8),(X,64.8,8)],3)
route('tower_return',[(X,64.8,8),(X,38,8),(X,22.21,8),(X,18.5,8)],3)
route('pagoda_circuit',[(X,64.7,8),(X+4.61,64.7,8),(X+4.61,74.6,8),(X-4.61,74.6,8),(X-4.61,64.7,8),(X,64.7,8)],3)
for dx in (-.62,.62):route('sill_lane_'+str(dx),[(X+dx,19.6,8),(X+dx,21.5,8),(X+dx,27.7,8),(X+dx,18.5,8)],3)
frames=json.loads((art/'Views.json').read_text())
newshots=[
('study',(X,9.65,19.6),0,0,1),('writing',(22.522,9.65,19.201),-38,-20,1),
('mini',(22.303,9.65,20.934),-87,-42,1),('shelf',(24.193,9.65,19.13),73,-3,1),
('lock',(X,9.65,21.5),0,2,3),('crossing',(X,9.65,22.403),0,1,3),
('terrace',(X,9.65,29.3),0,8,3),('base',(X,9.65,63.06),0,15,3),
('behind',(X,9.65,34.18),180,-4,3),('inside',(X,9.65,24.85),180,-3,3),
('summit_fog',(X+.96,9.65,62.09),-4,23,3),('approach',(X,9.65,52.69),0,24,3),
('crown',(X-4.63,9.65,66.38),53,46,3),('seam',(X,9.65,21.61),0,-54,3),
('left_match',(X-.62,9.65,20.85),0,0,1),('right_match',(X+.62,9.65,20.85),0,0,1),
('left_near',(X-.62,9.65,20.85),0,0,3),('right_near',(X+.62,9.65,20.85),0,0,3),
('pine',(X+.2,9.65,21.28),38,3,3)]
for n,(x,z,y),yaw,pitch,scene in newshots:
    frames['shots'].append(dict(name=n,scene=scene,eye=dict(x=x,y=z,z=y),yaw=yaw,pitch=pitch))
    ca=bpy.data.cameras.new(n);cam=bpy.data.objects.new(n,ca);s.collection.objects.link(cam)
    ca.sensor_fit='VERTICAL';ca.angle_y=math.radians(75);cam.location=(x,y,z)
    cam.rotation_euler=(math.radians(90+pitch),0,-math.radians(yaw));ca.display_size=.15
s.camera=bpy.data.objects['study']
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
(out/'GardenM5.json').write_text(json.dumps(data,separators=(',',':')))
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

for sc in list(bpy.data.scenes):
    if sc!=s:bpy.data.scenes.remove(sc)
for o in s.objects:
    if o.type=='LIGHT':o.hide_render=True
    elif o.type=='MESH':o.hide_render=False
light_scene(s,'Study light','study',(.782,.85,.859),2.41)
s.name='01 Study'
lampdata=bpy.data.lights.new('Study lamp','POINT')
lampdata.energy=41;lampdata.color=(1,.58,.23);lampdata.shadow_soft_size=.26
light_obj=bpy.data.objects.new('Study lamp',lampdata)
bpy.data.collections['Study'].objects.link(light_obj);light_obj.location=(21.37,21.22,9.35)

day=['Garden','Study','Mist','Banks','Turns','Shore','Bamboo','Slider','Ring','Joined','Window']
for name,active,cam in [('02 Summit',day+['Summit','Peak'],'approach'),('03 Night',['Glow','Moon','Night'],'landing'),('04 Valley',['Stone'],'karst')]:
    sc=bpy.data.scenes.new(name)
    for g in active:sc.collection.children.link(bpy.data.collections[g])
    sc.collection.objects.link(bpy.data.objects[cam])
    night=cam=='landing'
    light_scene(sc,name,cam,(.038,.068,.156) if night else (.74,.84,.84),.56 if night else 2.05)
for child in s.view_layers[0].layer_collection.children:
    child.exclude=child.name not in day+['Far']
for a in bpy.context.screen.areas:
    if a.type=='VIEW_3D':
        a.spaces.active.region_3d.view_perspective='CAMERA'
        a.spaces.active.shading.color_type='TEXTURE'
bpy.ops.wm.save_as_mainfile(filepath=str(d/'Garden_V5_M5.blend'),compress=True)
for g in groups:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(out/(g+'.fbx')))
    obs=[o for o in bpy.data.objects if o.type=='MESH']
    for o in obs:
        e=next(m for m in inventory if m['name']==o.name and m['group']==g)
        assert e['faces']==sum(len(p.vertices)-2 for p in o.data.polygons)
        assert len(o.data.uv_layers)>0
    assert len(obs)==sum(m['group']==g for m in inventory)
print('M5_CHECK_OK')
