"""NULL SPACE 前几章细节件返修生成器。"""
from pathlib import Path
from math import sin,cos,pi,tau,sqrt
import sys,bpy
from mathutils import Vector
P=Path(__file__).resolve().parent
sys.path.insert(0,str(P.parent/"EarlyChapterDetails"))
from r1_pipeline import configure, mat, run
configure(P,"Early3")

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
def scupper():
    # A deep, open outlet at the roof parapet, not a floor trigger or an operable fixture.
    box('Flat parapet backplate',(0,-.009,.11),(.327,.018,.215),'ArtIvory',.003)
    box('Outlet back shadow',(0,-.022,.088),(.163,.015,.094),'ArtNavy',.0015)
    def rim(x,y,z):
        return [(x[0],y,z[0]),(x[1],y,z[0]),(x[1],y,z[1]),(x[0],y,z[1])]
    v=rim((-.113,.113),-.018,(.029,.151))+rim((-.101,.101),-.120,(.012,.125))+rim((-.080,.080),-.123,(.029,.109))+rim((-.071,.071),-.022,(.051,.132))
    f=[];k=[]
    for a,b,t in ((0,4,'ArtIvory'),(4,8,'ArtSalmon'),(8,12,'ArtMid'),(12,0,'ArtNavy')):
        for i in range(4):
            j=(i+1)%4;f.append((a+i,a+j,b+j,b+i));k.append(t)
    geom('Closed wall outlet with a true open mouth',v,f,k)
    for x in (-.125,.125):
        turn('Flush fixings',(x,-.017,.173),[(.006,-.004),(.007,0),(.005,.004)],'ArtNavy',10,axis='y')
    box('Shallow drip apron',(0,-.071,.009),(.235,.113,.022),'ArtSalmon',.0025)

def bird():
    # One clean silhouette made from cross sections; plume shapes and the two face marks give it direction.
    rows=[(-.081,.083,.013,.013),(-.066,.086,.042,.036),(-.032,.087,.061,.052),(.020,.092,.065,.051),
          (.056,.096,.048,.041),(.092,.107,.027,.025),(.121,.115,.008,.008)]
    n=20;v=[];fs=[];ks=[]
    for y,z,w,h in rows:
        for i in range(n):
            a=i*tau/n;v.append((w*cos(a),y,z+h*sin(a)))
    for j in range(len(rows)-1):
        for i in range(n):
            a=j*n+i;b=j*n+(i+1)%n
            fs.append((a,b,b+n,a+n));ks.append('ComicTeal' if sin(i*tau/n)>.02 else 'ComicCream')
    fs += [tuple(reversed(range(n))),tuple(range(len(v)-n,len(v)))];ks+=['ComicTeal','ComicTeal']
    geom('Clear-line ceramic bird body',v,fs,ks)
    turn('Ceramic head',(.0,-.049,.10),[(.028,.009),(.038,.035),(.036,.068),(.024,.087),(.006,.094)],
         'ComicTeal',22,bands={0:'ComicNavy'})
    tube('Small ochre beak',[(0,-.071,.161),(0,-.094,.161),(0,-.117,.150)],[.019,.014,.004],'ComicOchre',6)
    for s in (-1,1):
        x=.031*s
        turn('Ink eye',(x,-.068,.160),[(.007,-.004),(.008,0),(.006,.005)],'ComicInk',9,axis='x')
    # Both feet are molded to a quiet base. Tail is a separate but interlocking ceramic fin.
    turn('Unglazed foot plinth',(0,.006,0),[(.064,0),(.076,.004),(.080,.014),(.072,.020)],'ComicNavy',20,.85)
    for x in (-.023,.023):
        tube('Stubbed porcelain foot',[(x,-.013,.014),(x,-.013,.029),(x,-.006,.044)],.013,'ComicTeal',7)
    tube('Ceramic tail crest',[(0,.070,.117),(0,.107,.124),(0,.130,.150)], [.025,.026,.012],'ComicNavy',8)

def broom():
    # 木柄轴线从束口至柄顶保持笔直。工具的 +Y 侧双柄相抵同一墙面。
    head=[(.16,0,.009),(.177,0,.017),(.164,0,.047),(.124,0,.104),(.078,0,.176),(.040,0,.241),(.021,0,.261)]
    V=[];F=[];K=[]; N=28
    for w,_,z in head:
        for i in range(N):
            a=i*tau/N; V.append((-.175+w*cos(a),-.128+.031*sin(a)*(1-.45*z/.261),z+(.004*cos(7*a) if z<.03 else 0)))
    for j in range(len(head)-1):
        for i in range(N):
            a=j*N+i;b=j*N+(i+1)%N;F.append((a,b,b+N,a+N));K.append('SchoolBinding' if j==5 else 'SchoolFibre')
    F += [tuple(reversed(range(N))),tuple(range(len(V)-N,len(V)))];K+=['SchoolFibre','SchoolBinding']
    geom('Broad flat sorghum broom head',V,F,K)
    tube('Straight hardwood shaft',[(-.175,-.129,.233),(-.175,.140,1.211)],.013,'SchoolDesk',14)
    # Real spun pan basin made from one closed shell, rear upright socket fixed to the bottom.
    xy=[(.025,-.255),(.315,-.255),(.322,-.232),(.292,-.031),(.273,-.014),(.074,-.014),(.054,-.031),(.019,-.232)]
    ring=lambda p,inset: [(.17+(x-.17)*(1-inset),-.13+(y+.13)*(1-inset),p if y<-.23 else p+.046) for x,y in xy]
    top=ring(.010,0); low=[(x,y,.004) for x,y in xy]
    lip=ring(.010,.055); floor=[(.17+(x-.17)*.89,-.13+(y+.13)*.89,.010) for x,y in xy]
    vs=low+top+lip+floor;n=len(xy);fs=[]
    for row in range(3):
        for i in range(n):
            a=n*row+i;b=n*row+(i+1)%n;fs.append((a,b,b+n,a+n))
    fs += [tuple(reversed(range(n))),tuple(range(3*n,4*n))]
    geom('Open folded enamel dustpan scoop',vs,fs,['SchoolSteel']*len(fs))
    turn('Folded dustpan staff socket',(.173,-.037,.012),[(.020,0),(.022,.005),(.014,.087)],'SchoolAlu',14)
    tube('Straight dustpan shaft',[(.173,-.039,.080),(.173,.140,.897)],.0115,'SchoolAlu',13)
    tube('Moulded straight dustpan grip',[(.173,.110,.760),(.173,.142,.902)],.016,'SchoolRubber',14)

def urn():
    box('Squared dressed limestone plinth',(0,0,.077),(.524,.472,.157),'StoneMid',.016)
    # Torne into a single warm stone, recessed mouth, no handles, no contrasting bands.
    turn('Turned stone limestone vessel',(0,0,0),
       [(.115,.151),(.144,.158),(.153,.176),(.153,.195),(.161,.217),(.208,.291),(.234,.367),
        (.224,.454),(.187,.532),(.132,.591),(.114,.614),(.126,.632),(.126,.650),(.113,.666),
        (.096,.667),(.089,.657),(.087,.614),(.092,.580),(.116,.540),(.133,.497),(.106,.454),(.042,.437),(.006,.436)],
       'StoneLight',56)

PROPS={'C1_ParapetScupper':scupper,'C3_CeramicBird':bird,'C4_BroomAndPan':broom,'C5_LimestoneAmphora':urn}
WALL={'C1_ParapetScupper'}

if __name__=="__main__": run(PROPS,WALL)
