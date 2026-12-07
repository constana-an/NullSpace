"""NULL SPACE 前几章细节件返修生成器。"""
from pathlib import Path
from math import sin,cos,pi,tau,sqrt
import sys,bpy
from mathutils import Vector
P=Path(__file__).resolve().parent
sys.path.insert(0,str(P.parent/"EarlyChapterDetails"))
from r1_pipeline import configure, mat, run
configure(P,"Early2")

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
def book(name,x,y,z,w,d,h,a,cover,page):
    # 一本实心装订：同一顶点带构成封皮、缩入书口与布脊，内部没有叠放面。
    profile=[(w-.004,d-.004,0),(w,d,.003),(w,d,.008),(w-.014,d-.015,.011),
             (w-.014,d-.015,h-.007),(w,d,h-.005),(w,d,h-.001),(w-.004,d-.004,h)]
    V=[]
    for width,depth,off in profile:
        lx=-w*.5+(w-width)*.12; rx=lx+width
        for i,j in ((lx,-depth*.5),(rx,-depth*.5),(rx,depth*.5),(lx,depth*.5)):
            V.append((x+i*cos(a)-j*sin(a),y+i*sin(a)+j*cos(a),z+off))
    F=[];K=[]
    for row in range(len(profile)-1):
        for i in range(4):
            h1=row*4+i; h2=row*4+(i+1)%4
            F.append((h1,h2,h2+4,h1+4))
            K.append(page if row==3 and i!=3 else cover)
    F += [(3,2,1,0),tuple(range(len(V)-4,len(V)))]; K += [cover,cover]
    geom(name,V,F,K)
def books():
    book('Linen bench booklet',-.025,.013,0,.253,.169,.037,.115,'ArtNavy','ArtIvory')
    book('Soft bench notebook',.026,-.012,.032,.205,.144,.032,-.19,'ArtSalmon','ArtIvory')
    tube('Bookmark ribbon',[(.080,-.069,.056),(.081,-.091,.050),(.084,-.110,.041),(.094,-.132,.023),(.090,-.145,.016)],
         [.004,.005,.005,.004,.0035],'ArtPeach',6)
def fruit():
    turn('Wide ceramic dish',(0,0,0),
         [(.078,0),(.096,.006),(.102,.017),(.123,.031),(.157,.041),(.163,.052),(.161,.061),
          (.155,.066),(.149,.057),(.137,.048),(.109,.041),(.027,.034),(.008,.034)],
         'ComicCream',32,bands={0:'ComicNavy',4:'ComicNavy',5:'ComicNavy',6:'ComicInk'})
    for x,y,z,r in ((-.047,-.023,.081,.046),(.044,-.022,.080,.046),(-.003,.019,.142,.047)):
        profile=[(r*cos(i*pi/10),r*sin(i*pi/10)*.98) for i in range(-4,5)]
        turn('Round ochre fruit',(x,y,z),profile,'ComicOchre',20)
        turn('Orange calyx',(x,y,z+.046),[(.0038,-.004),(.006,.0015),(.003,.004)],'ComicLeafShade',9)
    tube('Simple citrus leaf',[(-.004,.021,.188),(.004,.027,.194),(.016,.043,.195),(.024,.052,.194)],
         [.0018,.0046,.0055,.0009],'ComicLeaf',6)

def satchel():
    vs=[];fs=[];ks=[]
    contour=[(-.151,-.043),(-.132,-.066),(-.024,-.076),(.100,-.068),(.147,-.046),
          (.149,.038),(.125,.059),(.035,.067),(-.098,.067),(-.148,.044)]
    N=len(contour);rows=[(.85,0),(.96,.011),(1.,.036),(.98,.165),(.89,.207),(.74,.223)]
    for s,z in rows:
        for a,b in contour: vs.append((a*s,b*s+z*.038,z+(.004*sin(a*15) if z>.18 else 0)))
    for j in range(len(rows)-1):
        for i in range(N):
            a=j*N+i;b=j*N+(i+1)%N
            fs.append((a,b,b+N,a+N));ks.append('SchoolRubber' if j==0 else 'SchoolSage')
    fs += [tuple(reversed(range(N))),tuple(range(len(vs)-N,len(vs)))];ks+=['SchoolRubber','SchoolSage']
    geom('Sagging cloth satchel',vs,fs,ks)
    V=[]
    fold_profile=[(.034,.213),(-.027,.226),(-.061,.210),(-.082,.177),(-.084,.141)]
    for dep in (0,.008):
        for x in (-.133,-.081,0,.081,.133):
            for i,(y,z) in enumerate(fold_profile):
                u=fold_profile[max(0,i-1)]; v=fold_profile[min(4,i+1)]
                dy,dz=v[0]-u[0],v[1]-u[1]
                L=sqrt(dy*dy+dz*dz)
                f=(abs(x)/.133)**2
                V.append((x*(1-.09*(z<.15)),y-dep*dz/L+.008*f,z+dep*dy/L-.012*f))
    top=[(j*5+i,j*5+i+1,(j+1)*5+i+1,(j+1)*5+i) for j in range(4) for i in range(4)]
    edge=list(range(5))+[9,14,19,24,23,22,21,20,15,10,5]
    faces=top+[tuple(v+25 for v in reversed(f)) for f in top]+[(a,b,b+25,a+25) for a,b in zip(edge,edge[1:]+edge[:1])]
    geom('Folded solid canvas flap',V,faces,['SchoolSage']*len(faces))
    for x in (-.075,.075):
        tube('Leather keeper strap',[(x,-.045,.205),(x,-.075,.182),(x,-.085,.140),(x,-.082,.103),(x,-.067,.080)],
             [.008,.009,.009,.008,.007],'SchoolDesk',7)
        frame=[]
        for yy in (-.100,-.089):
            for w,h in ((.015,.015),(.009,.009)):
                for sx,sz in ((-1,-1),(1,-1),(1,1),(-1,1)):
                    frame.append((x+sx*w,yy,.130+sz*h))
        faces=[]
        for i in range(4):
            j=(i+1)%4
            faces.extend(((i,j,j+4,i+4),(i+8,i+12,j+12,j+8),(i,i+8,j+8,j),(i+4,j+4,j+12,i+12)))
        geom('Closed steel keeper loop',frame,faces,['SchoolAlu']*len(faces))
    tube('Canvas carry loop',[(-.075,.011,.216),(-.067,.012,.242),(-.041,.011,.260),(0,.007,.265),
           (.041,.008,.259),(.067,.008,.241),(.075,.008,.217)], [.007,.008,.009,.010,.009,.008,.007],'SchoolSage',8)
    for x in (-.106,.098):
        for i in range(5):
            z=.031+i*.024
            tube('Visible hem stitch',[(x,-.064,z),(x+.001,-.068,z+.005),(x+.003,-.065,z+.009)],.0017,'SchoolDesk',5)
    pts=[Vector(p) for p in [(-.139,.020,.164),(-.174,.000,.134),(-.191,-.065,.066),(-.177,-.113,.010),(-.112,-.137,.008),(-.019,-.147,.009),(.076,-.143,.012),(.158,-.120,.032),(.188,-.080,.085),(.174,-.005,.140),(.139,.025,.172)]]
    v=[];f=[]
    for i,p in enumerate(pts):
        t=(pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]).normalized()
        w=t.cross(Vector((0,1,0))).normalized()*.015
        d=t.cross(w).normalized()*.0018
        v.extend([tuple(p-w-d),tuple(p+w-d),tuple(p+w+d),tuple(p-w+d)])
    for i in range(len(pts)-1):
        for j in range(4):
            a=4*i+j;b=4*i+(j+1)%4;f.append((a,b,b+4,a+4))
    f.extend([(3,2,1,0),tuple(range(len(v)-4,len(v)))])
    geom('Flat olive shoulder webbing',v,f,['SchoolSage']*len(f))

def folio():
    first=set(bpy.context.scene.objects)
    box('Honed archive rest',(0,0,.014),(.358,.217,.028),'StoneDark',.005)
    book('Unlettered handbound archive folio',-.038,.030,.026,.238,.143,.044,.045,'ArchiveCover','ArchivePaper')
    rows=[]
    for y,z in [(-.098,.033),(-.073,.032),(-.045,.034),(-.020,.042),(.008,.058),(.046,.073),(.093,.076)]:
        rows.append((y,z))
    vs=[(x,y,z+d) for d in (0,.0024) for y,z in rows for x in (-.046,.142)]
    N=len(rows)*2
    fs=[(i,i+1,i+3,i+2) for i in range(0,N-2,2)]
    ring=list(range(0,N,2))+list(range(N-1,0,-2))
    faces=fs+[tuple(i+N for i in reversed(f)) for f in fs]+[(a,b,b+N,a+N) for a,b in zip(ring,ring[1:]+ring[:1])]
    geom('Open plan with printed geometric arcs',vs,faces,['ArchiveDrawing']*len(faces))
    turn('Rolled paper lower curl',(.049,-.091,.048),
        [(.013,-.100),(.018,-.096),(.017,.094),(.014,.098),(.010,.096),(.008,.089)],
        'ArchivePaper',28,axis='x')

    for o in set(bpy.context.scene.objects)-first: o.location.z+=.804
    prof=[(.499,.391,0),(.514,.405,.014),(.514,.405,.09),(.479,.38,.107),
          (.357,.292,.121),(.349,.282,.718),(.377,.301,.739),(.491,.351,.744),
          (.506,.366,.758),(.506,.366,.793),(.482,.344,.808)]
    V=[(sx*w*.5,sy*d*.5,z) for w,d,z in prof for sx,sy in [(-1,-1),(1,-1),(1,1),(-1,1)]]
    F=[];K=[]
    for k in range(len(prof)-1):
        for i in range(4):
            a=k*4+i;b=k*4+(i+1)%4;F.append((a,b,b+4,a+4))
            K.append('StoneDark' if k<3 else 'StoneMid' if k<7 else 'StoneLight')
    F += [(3,2,1,0),tuple(range(len(V)-4,len(V)))];K+=['StoneDark','StoneLight']
    geom('Single bevelled gallery pedestal',V,F,K)


PROPS={'C1_BenchBooklets':books,'C3_ComicFruitDish':fruit,'C4_CanvasSatchel':satchel,'C5_ArchiveFolio':folio}
WALL=set()

if __name__=="__main__": run(PROPS,WALL)
