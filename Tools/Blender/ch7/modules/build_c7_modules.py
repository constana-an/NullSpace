"""C7-03 歌剧院标准模块：1 m 单位，-Y 正面。"""
import os,sys,math,bpy,bmesh
from pathlib import Path
from mathutils import Vector,Matrix
from collections import defaultdict
from math import sin,cos,pi,tau
sys.dont_write_bytecode=True
out=Path(__file__).resolve().parent
src=out.parent/'OperaReference/C7_OperaReference.blend'
lib=out.parent/'OperaPuzzleKit'
salon_source=out.parent/'OperaReference'
sys.path[:0]=[str(lib),str(out),str(salon_source)]
import green_salon
import c7_asset_pipeline as cp
from c7m_mesh_cleanup import prepare_geometry,nondegenerate_uv,freeze_triangles,targeted_details
legacy=lib/'build_opera_puzzle_kit.py'
argv=sys.argv[:];sys.argv=['blender','--',str(src),str(out)]
exec(compile(legacy.read_text().split('# 01:')[0],str(legacy),'exec'))
sys.argv=argv
s.timeline_markers.clear()
for f,n in ((1,'初始'),(50,'翻起')):s.timeline_markers.new(n,frame=f)
s.frame_end=50
s.render.threads_mode='FIXED';s.render.threads=3
cp.TILES[2]=('Iron','343138')
cp.TILES[3]=('Boxwood','30593A')
cp.TILES[5]=('CrewBlue','293C62')
cp.TILES[7]=('Gilt','C99B55')
cp.TILES[9]=('BoxwoodBright','537945')
cp.TILES[10]=('Marble','DDD4C2')
cp.TILES[11]=('Cork','79503F')
cp.TILES[13]=('Teal','244F40')
cp.TILES[14]=('Black','22232A')
imgs=cp.atlas(out)
import numpy as np
for tile,tilekind in enumerate([a[0] for a in cp.TILES]):
    if tilekind not in ('Marble','Cream','Teal','Red','Boxwood','BoxwoodBright'):continue
    if tilekind=='Marble': strength=.23
    elif tilekind=='Cream':strength=.065
    else:strength=.066
    A=np.zeros(768*768*4,dtype=np.float32);imgs[0].pixels.foreach_get(A)
    A=A.reshape(768,768,4);u=(tile%4)*192; v=(tile//4)*192
    yy,xx=np.mgrid[:192,:192]/191
    if tilekind in ('Marble','Cream'):
        phase=3.6*(xx*.58+yy)+.30*np.sin(xx*9-yy*5)+.098*np.sin(yy*24+xx*9)+.038*np.sin(xx*62+yy*17)
        veins=np.exp(-abs(np.sin(pi*phase))*44)+.26*np.exp(-abs(np.sin(pi*(phase+.065)))*21)
        grain=.033*np.sin(xx*96+yy*41)-strength*veins
    else:
        grain=strength*(.45*np.cos(tau*(xx*41+yy*43))+.32*np.sin(tau*(xx*67-yy*23))+.32*np.sin(tau*xx*2.6)*np.sin(tau*yy*2.3))
    A[v:v+192,u:u+192,:3]*=1+grain[:,:,None]
    imgs[0].pixels.foreach_set(A.reshape(-1))
for im in imgs:
    old=Path(im.filepath_raw); newer=old.with_name(old.name.replace('C7Puzzle','C7Modules'))
    im.name=im.name.replace('C7Puzzle','C7Modules'); im.filepath_raw=str(newer); im.save()
    # Replace the original packed image with the final atlas without writing outside this folder.
    im.unpack(method='REMOVE');im.filepath_raw=str(newer);im.pack()
    if old.exists() and old!=newer:old.unlink()
materials=[]
def sm(n,t,m=0,e=0):
    q=cp.mat('M_C7M_'+n,t,imgs,m,emit=e);materials.append(q);return q
walnut=sm('Walnut','Walnut');oak=sm('Oak','Oak');brass=sm('PatinatedBrass','Brass',.63);gold=sm('Gilt','Gilt',.47)
iron=sm('CastIron','Iron',.54);red=sm('OxbloodVelvet','Red');green=sm('ForestVelvet','Teal');deepgreen=sm('Boxwood','Boxwood')
ivory=sm('IvoryPlaster','Ivory'); stone=sm('Limestone','Cream'); cream=sm('Silk','Cream');marble=sm('CarvedMarble','Marble')
blue=sm('MidnightEnamel','CrewBlue');black=sm('Black','Black'); emit=sm('AmberGlass_Emit','Peach',0,1.25)
brown=sm('Wool','Cork');leaf=sm('LeafTips','BoxwoodBright')
legacy_box=box
def box(n,c,p,at,dim,m,b=0):
    return legacy_box(n,c,p,at,dim,m,b)
def cyl(n,c,p,at,rad,dep,m,axis='Y',N=12):
    def v(x,y,z): return (x,z,y) if axis=='Y' else ((z,x,y) if axis=='X' else (x,y,z))
    vs=[v(rad*cos(tau*i/N),rad*sin(tau*i/N),z) for z in (-dep/2,dep/2) for i in range(N)]
    return mesh(n,vs,[(tuple(range(N-1,-1,-1))),(tuple(range(N,2*N)))]+[(i,(i+1)%N,(i+1)%N+N,i+N) for i in range(N)],m,c,p,at)
def bar(n,c,p,a,b,width,depth,m):
    a,b=Vector(a),Vector(b);o=box(n,c,p,(a+b)/2,(width,depth,(b-a).length),m)
    o.rotation_mode='QUATERNION';o.rotation_quaternion=(b-a).to_track_quat('Z','Y');return o
def rings(n,c,p,rows,m,at=(0,0,0),caps=True,smooth=True):
    L=len(rows[0]);J=len(rows)
    fs=[(j*L+i,j*L+(i+1)%L,(j+1)*L+(i+1)%L,(j+1)*L+i) for j in range(J-1) for i in range(L)]
    if caps:fs.extend([tuple(reversed(range(L))),tuple(range((J-1)*L,J*L))])
    ob=mesh(n,[v for row in rows for v in row],fs,m,c,p,at,closed=caps)
    for f in ob.data.polygons:f.use_smooth=smooth and len(f.vertices)==4
    return ob
def lathe(n,c,p,profile,m,at=(0,0,0),N=16):
    return rings(n,c,p,[[(r*cos(tau*i/N),r*sin(tau*i/N),z) for i in range(N)] for z,r in profile],m,at)
def pipe(n,c,p,points,rad,m,N=8):
    pts=[Vector(x) for x in points]; rows=[];axis=Vector((0,0,1))
    if abs((pts[-1]-pts[0]).normalized().dot(axis))>.94:axis=Vector((0,1,0))
    for j,q in enumerate(pts):
        t=(pts[min(j+1,len(pts)-1)]-pts[max(j-1,0)]).normalized();u=t.cross(axis)
        if u.length<.001:u=t.cross(Vector((1,0,0)))
        u.normalize();w=t.cross(u)
        rr=rad[j] if isinstance(rad,(tuple,list)) else rad
        rows.append([q+rr*(u*cos(tau*i/N)+w*sin(tau*i/N)) for i in range(N)])
    return rings(n,c,p,rows,m)
def ell(n,c,p,at,dimensions,m,N=12,K=8):
    x,y,z=[j/2 for j in dimensions]
    v=[(0,0,-z)]+[(x*cos(tau*i/N)*cos(t),y*sin(tau*i/N)*cos(t),z*sin(t)) for j in range(1,K) for t in [-pi/2+j*pi/K] for i in range(N)]+[(0,0,z)]
    faces=[(0,1+(i+1)%N,1+i) for i in range(N)]
    for j in range(K-2):
        a=1+j*N;faces.extend([(a+i,a+(i+1)%N,a+N+(i+1)%N,a+N+i) for i in range(N)])
    a=len(v)-N-1;faces.extend([(a+i,a+(i+1)%N,len(v)-1) for i in range(N)])
    o=mesh(n,v,faces,m,c,p,at)
    for f in o.data.polygons:f.use_smooth=True
    return o
def padded(n,c,p,at,dim,m,axis='Z',sh=.86):
    # Octagonal corners and two small shoulder rings keep a fabric silhouette.
    ox,oy,h=dim[0]/2,dim[1]/2,dim[2]/2
    ring=[(-sh,-1),(sh,-1),(1,-sh),(1,sh),(sh,1),(-sh,1),(-1,sh),(-1,-sh)]
    def v(x,y,z):
        if axis=='Y':return (x,z,y)
        if axis=='X':return (z,x,y)
        return (x,y,z)
    obs=rings(n,c,p,[[v(ox*x*d,oy*y*d,zz*h) for x,y in ring] for zz,d in [(-1,.81),(-.73,1),(.71,1),(1,.83)]],m,at)
    for f in obs.data.polygons:f.use_smooth=False
    return obs

spec={};limits={};meta={};collision={}
def asset(k,budget):
    n='SM_C7_'+k+'_LOD0';c=coll(n);c.asset_mark();r=empty('ROOT_'+n,c,size=.22)
    r['正面轴']='-Y';r['front_axis']='-Y';r['units']='metres'
    limits[k]=budget;spec[n]=(r,c);return c,r
def key50(o,angle):
    for f,v in ((1,0),(50,angle)):
        o.rotation_euler.x=v;o.keyframe_insert(data_path='rotation_euler',frame=f)
    o.rotation_euler.x=0
def sideplate(c,r,x):
    o=extr('CastIronSwanSide',c,r,[(-.212,.04),(.236,.04),(.222,.098),(.095,.113),(.066,.40),(.189,.486),(.152,.535),(-.105,.53),(-.211,.458),(-.119,.387),(-.073,.146),(-.14,.105),(-.22,.082)],.049,iron,0,b=0)
    # extr along Y; rotate around Z then move the Y offset into the X coordinate.
    o.rotation_euler.z=pi/2;o.location.x=x
    for y in (-.166,.167):
        box('FloorAnchor',c,r,(x,y,.021),(.124,.123,.042),iron)
        cyl('FloorBolt',c,r,(x,y,.045),.012,.012,brass,'Z',6)
    pipe('FormedArmShank',c,r,[(x,-.13,.483),(x,-.072,.489),(x,.032,.53),(x,.173,.565),(x,.227,.574)],.025,iron,6)
    padded('Arm_WornWalnut',c,r,(x,.01,.598),(.07,.51,.07),walnut)
def single(k,double=False):
    c,r=asset(k,1200)
    xs=(-.405,.405) if double else (0,)
    centers=(-.801,0,.801) if double else (-.290,.290)
    for x in centers:sideplate(c,r,x)
    for i,x in enumerate(xs):
        back=padded('Back_CurvedWalnut',c,r,(x,.282,.772),(.546,.608,.089),walnut,'Y',.72)
        back.rotation_euler.x=-.11
        u=padded('Back_OxbloodVelvet',c,r,(x,.213,.778),(.514,.553,.107),red,'Y',.73);u.rotation_euler.x=-.11
        if not double:
            pipec=[(x-.214,.170,.565),(x-.241,.172,.611),(x-.255,.208,.956),(x-.190,.216,1.037),(x+.190,.216,1.037),(x+.255,.208,.956),(x+.241,.172,.611),(x+.214,.170,.565),(x-.214,.170,.565)]
            pipe('BackPiping',c,r,pipec,.006,brown,5)
        if double:box('Blank_Seat_Number_Plate',c,r,(x,.349,.906),(.124,.023,.054),brass)
        else:padded('Blank_Seat_Number_Plate',c,r,(x,.349,.906),(.124,.054,.023),brass,'Y')
        pivot=empty(f'Seat_{i+1}_Pivot',c,r,(x,.200,.408))
        padded('Seat_Underside',c,pivot,(0,-.214,0),(.512,.462,.054),walnut)
        padded('Seat_OxbloodVelvet',c,pivot,(0,-.216,.062),(.529,.489,.12),red)
        if not double:cyl('HingePin',c,r,(x,.202,.419),.028,.575,iron,'X',10)
        key50(pivot,-pi*.43)
    collision[k]={'type':'box','center_m':[0,0,.455],'size_m':[1.71 if double else .66,.64,.91],'note':'翻起状态仍保留椅背；座面不单设动态阻挡，整排简化碰撞由关卡团队决定。'}
single('StallSeat')
single('StallSeat_Double',True)

def sconce(k,triple=False,ceiling=False):
    c,r=asset(k,1200 if ceiling else (1500 if triple else 800))
    if ceiling:
        lathe('CeilingRose',c,r,[(-.079,.051),(-.060,.085),(-.025,.12),(0,.12)],brass,N=14)
        pipe('HangingSpindle',c,r,[(0,0,-.081),(0,0,-.24)],.016,iron,8)
        lathe('LanternCrown',c,r,[(-.284,.101),(-.271,.086),(-.238,.036),(-.222,.026)],brass,N=10)
        lathe('LanternFoot',c,r,[(-.489,.021),(-.468,.042),(-.444,.083),(-.428,.09)],brass,N=10)
        ob=lathe('Glass_Bulb_1',c,r,[(-.443,.073),(-.35,.086),(-.275,.083)],emit,N=10)
        for i in range(5):
            t=i*tau/5
            pipe('ProtectiveRib',c,r,[(.09*cos(t),.09*sin(t),-.449),(.099*cos(t),.099*sin(t),-.346),(.092*cos(t),.092*sin(t),-.269)],.006,iron,5)
        return
    padded('Flush_Backplate',c,r,(0,-.020,-.065),(.227 if triple else .150,.354 if triple else .28,.04),iron,'Y',.67)
    padded('Backplate_RaisedMedallion',c,r,(0,-.046,-.061),(.19 if triple else .117,.284 if triple else .22,.026),brass,'Y',.67)
    for i,(x,front,h) in enumerate(((-.196,-.196,.012),(0,-.257,.098),(.196,-.196,.012)) if triple else ((0,-.169,.015),)):
        pipe('Forged_Scrolled_Arm',c,r,[(0,-.054,-.145),(x*.36,-.085,-.177),(x*.82,front+.045,-.139),(x,front,-.067),(x,front,h-.039)],.013,brass,6)
        lathe('DripDish',c,r,[(h-.06,.025),(h-.05,.022),(h-.042,.046),(h-.025,.051),(h-.016,.032)],brass,(x,front,0),8)
        lathe('CandleSleeve',c,r,[(h-.018,.024),(h+.062,.020),(h+.079,.020)],ivory,(x,front,0),8)
        lathe(f'Shade_Bulb_{i+1}',c,r,[(h+.074,.010),(h+.083,.030),(h+.119,.036),(h+.163,.022),(h+.187,.003)],emit,(x,front,0),8)
    for z in (-.166,.052):cyl('EscutcheonSpunScrew',c,r,(0,-.059,z),.012,.018,brass,'Y',6)
sconce('Sconce_Single');sconce('Sconce_Triple',triple=True);sconce('CeilingLantern',ceiling=True)

def rails(k):
    c,r=asset('Balustrade_'+k,600)
    if k=='Spindle':
        lathe('Turned_Spindle',c,r,[(0,.065),(.052,.064),(.071,.045),(.105,.041),(.128,.057),(.252,.075),(.363,.064),(.426,.040),(.473,.036),(.628,.035),(.686,.052),(.751,.049),(.784,.068),(.856,.068)],oak,N=12)
        for z in (.072,.750):lathe('Turned_Gilt_Fillet',c,r,[(z,.049),(z+.014,.052),(z+.022,.049)],gold,N=12)
    elif k=='Newel':
        for z,w,h in ((.042,.30,.083),(.112,.248,.060),(.464,.197,.646),(.803,.261,.077),(.863,.235,.042)):
            padded('Newel_Moulding',c,r,(0,0,z),(w,w,h),stone if z<.855 else walnut,sh=.79)
        lathe('Newel_Finial',c,r,[(.882,.073),(.909,.089),(.941,.086),(.982,.052),(1.019,.021),(1.031,.004)],brass,N=12)
    else:
        if k=='Corner':
            points=[(-.214,0,.934),(-.138,.009,.934),(-.064,.059,.934),(-.016,.133,.934),(0,.214,.934)]
        elif k=='Slope':
            points=[(-.5,0,.934),(.5,0,.934+.459)]
        else:points=[(-.5,0,.934),(.5,0,.934)]
        for name,offset,w,mat in [('OakHandrail',0,.068,walnut),('EdgeBead',-.041,.060,gold),('FoundationShoe',-.887,.078,stone)]:
            pr=[(-1,-.48),(-1,.16),(-.72,.49),(.72,.49),(1,.16),(1,-.48),(.54,-.62),(-.54,-.62)]
            rows=[]
            for j,q in enumerate(points):
                a=points[max(j-1,0)];b=points[min(j+1,len(points)-1)]
                d=Vector((b[0]-a[0],b[1]-a[1])).normalized();t=(-d.y,d.x)
                rows.append([(q[0]+w*x*t[0],q[1]+w*x*t[1],q[2]+offset+.085*z) for x,z in pr])
            rings(name,c,r,rows,mat,smooth=False)
for k in ('Spindle','Newel','Handrail','Slope','Corner'):rails(k)

def fascia(k,radius):
    c,r=asset('BoxFascia_'+k,3000);r['chord_m']=2.4;r['radius_m']=radius or 0
    def bend(x,d,z,follow=True):
        if not radius:return (x,d,z+(.084*cos(pi*x/2.4)**2 if follow else 0))
        q=math.sqrt(max(.1,radius*radius-x*x)); yc=math.sqrt(radius*radius-1.2**2)-q
        return (x+x/radius*d,yc+q/radius*d,z+(.084*cos(pi*x/2.4)**2 if follow else 0))
    tracks=[
        ('SoffitStairStone',-.425,-.23,.186,.226,stone),('BelowGilt',-.233,-.152,.199,.254,gold),
        ('LowerRaisedOak',-.155,-.017,.185,.237,walnut),('LowerInsetGold',-.012,.038,.214,.270,gold),
        ('DeepOakApron',.034,.687,.087,.211,walnut),('OvoloUnderCap',.678,.742,.167,.267,stone),
        ('WavingGoldBand',.737,.804,.172,.283,gold),('UpperShadow',.805,.868,.136,.262,walnut),
        ('Handrail',.861,.977,.205,.293,walnut)]
    for name,z0,z1,d0,d1,m in tracks:
        mid=(z0+z1)/2; h=(z1-z0)/2
        pr=[(d0,z0),(d1-.019,z0),(d1,mid-h*.61),(d1,mid+h*.62),(d1-.021,z1),(d0,z1)]
        rows=[[bend(x,-d,z) for d,z in pr] for x in [-1.2+i*.15 for i in range(17)]]
        rings(name,c,r,rows,m,smooth=False)
    def oval(w,h,d):
        return [bend(w*cos(i*tau/22),-d,.425+h*sin(i*tau/22)) for i in range(22)]
    rings('EnamelOval',c,r,[oval(.390,.195,.23),oval(.377,.183,.265),oval(.322,.145,.282)],blue,smooth=False)
    points=oval(.379,.184,.274);pipe('CastGiltCartouche',c,r,points+points[:1],.019,gold,6)
    points=oval(.321,.146,.285);pipe('OvalBead',c,r,points+points[:1],.008,brass,5)
    for sign in (-1,1):
        pp=[]
        for i in range(17):
            t=i/16; a=t*tau*1.08; b=.137*(1-.87*t)
            pp.append(bend(sign*(.677+b*cos(a)),-.234,.419+b*sin(a)))
        pipe('AcanthusWhorl',c,r,pp,[.028-.017*i/16 for i in range(17)],brass,6)
        for leafnum in range(6):
            t=leafnum/5; x=sign*(.414+.606*t); z=.429+.065*sin(t*pi); sx=.095-.044*t
            for j in (-1,1):
                h=j*(.072-.033*t)
                verts=[bend(x,-.223,z),bend(x+sign*sx*.43,-.234,z+h*.70),bend(x+sign*sx,-.225,z+h),bend(x+sign*sx*.71,-.236,z+h*.28),bend(x+sign*sx*.55,-.264,z+h*.50)]
                mesh('RaisedAcanthusLeaf',verts,[(0,1,4),(1,2,4),(2,3,4),(3,0,4),(0,3,2,1)],gold,c,r)
    collision['BoxFascia_'+k]={'type':'keep_existing','note':'使用原连续碰撞；模型纵向有饰面，不作通行判定。'}
for k,rad in [('Straight',None),('Tight',3.4),('Mid',8.1),('Broad',12.5)]:fascia(k,rad)
def casing():
    c,r=asset('ArchCasing',1500)
    r['opening_w_m']=2.2;r['spring_height_m']=2.2;r['arch_rise_m']=.55
    def small(k,inn,outside,dep,y,m,N=20):
        inner=[(-inn,0)]+[(inn*cos(pi-i*pi/N),2.2+.55*sin(i*pi/N)) for i in range(N+1)]+[(inn,0)]
        outer=[(-outside,0)]+[(outside*cos(pi-i*pi/N),2.2+(.55+outside-inn)*sin(i*pi/N)) for i in range(N+1)]+[(outside,0)]
        nu=len(inner); vv=[(x,Y,z) for Y in [y-dep/2,y+dep/2] for path in [inner,outer] for x,z in path];ff=[]
        for i in range(nu-1):
            j=i+1;ff.extend([(i,j,nu+j,nu+i),(2*nu+i,3*nu+i,3*nu+j,2*nu+j),(i,2*nu+i,2*nu+j,j),(nu+i,nu+j,3*nu+j,3*nu+i)])
        ff.extend([(0,nu,3*nu,2*nu),(nu-1,3*nu-1,4*nu-1,2*nu-1)])
        mesh(k,vv,ff,m,c,r)
    small('Arch_LimestoneCore',1.100,1.258,.104,0,stone)
    small('Arch_InnerOvolo',1.117,1.149,.048,-.058,ivory,17)
    small('Arch_OuterBrassBead',1.216,1.234,.027,-.058,brass,17)
    for x in (-1.186,1.186):
        for z,w,h in ((.064,.221,.128),(2.200,.219,.055)):
            padded('ImpostPlinth',c,r,(x,-.025,z),(w,.163,h),stone)
    mesh('Keystone',[(-.061,-.061,2.740),(.061,-.061,2.740),(.105,-.061,2.913),(-.105,-.061,2.913),(-.078,-.138,2.745),(.078,-.138,2.745),(.095,-.120,2.899),(-.095,-.120,2.899)],[(0,1,2,3),(4,7,6,5),(0,4,5,1),(2,6,7,3),(0,3,7,4),(1,5,6,2)],ivory,c,r)
    collision['ArchCasing']={'type':'none','note':'纯装饰，不侵入标称 2.2m 宽/高方形通行区。适配原拱门时不改关卡既有碰撞。'}
casing()
def sign():
    c,r=asset('SignPlate',300)
    r['text_area_m']=(1.06,.135);r['text_plane_offset_m']=.053
    padded('Walnut_Plaque',c,r,(0,0,0),(1.45,.264,.073),walnut,'Y',.88)
    padded('Gilt_Mouldings',c,r,(0,-.037,0),(1.37,.213,.032),brass,'Y',.88)
    padded('Blank_Enamel_DarkBlue',c,r,(0,-.055,0),(1.246,.166,.018),blue,'Y',.91)
    for x in (-.569,.569):cyl('Flush_Plaque_Rivet',c,r,(x,-.067,0),.012,.009,brass,'Y',7)
    e=empty('TextPlane_Anchor',c,r,(0,-.068,0),.08);e['text_area_m']=(1.06,.135)
sign()
def musician():
    c,r=asset('MusicianChair',800)
    padded('ScrolledApron',c,r,(0,.012,.422),(.476,.452,.087),walnut)
    padded('PerformanceSeat',c,r,(0,-.007,.493),(.443,.420,.097),red)
    for x in (-1,1):
        pipe('RearCurvedPost',c,r,[(x*.202,.205,.013),(x*.18,.158,.335),(x*.186,.184,.581),(x*.204,.211,.895)],(.023,.031,.025,.024),walnut,8)
        pipe('TurnedFrontPost',c,r,[(x*.215,-.211,.010),(x*.214,-.211,.086),(x*.197,-.181,.199),(x*.193,-.174,.385)],(.016,.021,.025,.027),walnut,8)
        pipe('SideStretcher',c,r,[(x*.204,-.191,.189),(x*.194,.196,.216)],.014,oak,7)
    pipe('BackCrown',c,r,[(-.208,.211,.876),(-.14,.210,.920),(0,.210,.932),(.14,.21,.920),(.208,.211,.876)],.032,walnut,8)
    padded('BackInsetWood',c,r,(0,.203,.776),(.368,.214,.058),walnut,'Y')
    padded('BlackCherryBackPad',c,r,(0,.168,.779),(.337,.177,.065),red,'Y')
    collision['MusicianChair']={'type':'box','center_m':[0,0,.437],'size_m':[.49,.48,.87]}
    c,r=asset('MusicStandLamp',600)
    for z in (-.020,.020):padded('Spring_Clamp_Jaw',c,r,(0,0,z),(.051,.073,.018),iron)
    cyl('Clamp_Rivet',c,r,(0,.024,.006),.014,.061,brass,'X',8)
    pipe('SwanNeck',c,r,[(0,.025,.013),(0,.035,.080),(-.018,.018,.137),(-.043,-.015,.143),(-.063,-.054,.125)],.0072,brass,7)
    padded('12cm_Banked_Hood',c,r,(-.080,-.053,.121),(.12,.052,.038),iron)
    box('UnderShade_Bulb_1',c,r,(-.080,-.056,.107),(.089,.037,.009),emit)
musician()

if '--standards' not in argv:
    import c7m_heroes
    c7m_heroes.build(globals().copy())
print("BUILT PARTS",len(spec),flush=True)
s.frame_set(1);bpy.context.view_layer.update()

def conglomerate(c,root,k):
    # Consolidate static parts without destroying pivots, metadata or independent bulbs.
    groups=defaultdict(list)
    for ob in list(c.objects):
        if ob.type!='MESH':continue
        emitter=any(m and m.name.endswith('_Emit') for m in ob.data.materials)
        groups[(ob.parent or root,ob.name if emitter else None)].append(ob)
    deps=bpy.context.evaluated_depsgraph_get()
    remove=[]; defs=[]
    for (parent,ename),obs in groups.items():
        if ename: continue
        target=parent.matrix_world.inverted()
        vs=[];faces=[];slots=[];mi=[];smooth=[]
        for ob in obs:
            dat=ob.evaluated_get(deps).data if ob.modifiers else ob.data
            xfm=target@ob.matrix_world; off=len(vs)
            vs.extend([xfm@v.co for v in dat.vertices])
            for f in dat.polygons:
                faces.append(tuple(off+i for i in f.vertices))
                matx=dat.materials[f.material_index] if len(dat.materials) else stone
                if matx not in slots:slots.append(matx)
                mi.append(slots.index(matx));smooth.append(f.use_smooth)

        n='Geo_'+k+('_'+parent.name if parent!=root else '_Structure')
        defs.append((n,vs,faces,parent,slots,mi,smooth));remove.extend(obs)
    for n,vs,faces,parent,slots,mi,smooth in defs:
        merged=mesh(n,vs,faces,None,c,parent,closed=False)
        for m in slots:merged.data.materials.append(m)
        for f,x,y in zip(merged.data.polygons,mi,smooth):f.material_index=x;f.use_smooth=y
    for o in remove:bpy.data.objects.remove(o,do_unlink=True)

def clone_lod(k,rr,cc):
    n='SM_C7_'+k+'_LOD1';c=coll(n);c.asset_mark()
    obs=list(cc.objects);remap={}
    for ob in obs:
        loc=ob.matrix_local.copy()
        oo=ob.copy();oo.name=ob.name.replace('_LOD0','_LOD1') if ob==rr else ob.name+'_L1'
        if ob.data:oo.data=ob.data.copy()
        c.objects.link(oo);remap[ob]=oo
    for old,new in remap.items():
        new.parent=remap.get(old.parent);new.matrix_local=old.matrix_local.copy()
    for ob in c.objects:
        if ob.type!='MESH':continue
        ntris=sum(len(f.vertices)-2 for f in ob.data.polygons)
        if ntris<22:continue
        d=ob.modifiers.new('LOD1_30pct','DECIMATE');d.ratio=.29;d.use_collapse_triangulate=True
    spec[n]=(remap[rr],c)
    return c

from mathutils.bvhtree import BVHTree
def ao(c):
    """Per-vertex local short-range ray AO; no other staged variant can occlude it."""
    vv=[];ff=[];obs=[]
    for ob in c.objects:
        if ob.type!='MESH':continue
        transformed=[ob.matrix_world@v.co for v in ob.data.vertices]; off=len(vv); vv+=transformed
        ff.extend([tuple(off+i for i in p.vertices) for p in ob.data.polygons])
        obs.append((ob,transformed))
    tree=BVHTree.FromPolygons(vv,ff,all_triangles=False)
    for ob,pts in obs:
        me=ob.data
        color=me.color_attributes.new(name='AO',type='BYTE_COLOR',domain='POINT')
        tx=ob.matrix_world.to_3x3().inverted().transposed()
        for i,q in enumerate(pts):
            n=(tx@me.vertices[i].normal).normalized()
            if n.length<.01: val=1
            else:
                v=n.cross(Vector((0,0,1) if abs(n.z)<.87 else (0,1,0))).normalized();w=n.cross(v)
                hit=0
                for d in (n,(n+v*.96).normalized(),(n-v*.96).normalized(),(n+w*.96).normalized(),(n-w*.96).normalized()):
                    loc,_,_,dist=tree.ray_cast(q+n*.0028,d,.25)
                    if loc is not None:hit+=max(0,1-dist/.25)
                val=1-.52*hit/5
            color.data[i].color=(val,val,val,1)
        me.color_attributes.active_color=color

for name,(r,c) in list(spec.items()):
    k=name.removeprefix('SM_C7_').removesuffix('_LOD0')
    print('MERGE',k,flush=True)
    conglomerate(c,r,k);bpy.context.view_layer.update();clone_lod(k,r,c);bpy.context.view_layer.update()

def normalize_lod1(obs):
    # FBX import validates identical index loops and drops degenerate collapsed faces.
    # Apply the same clean topology before UV generation so source/FBX remain identical.
    deps=bpy.context.evaluated_depsgraph_get()
    baked=[]
    for o in obs:
        if o.type!='MESH':continue
        if not o.modifiers:continue
        me=bpy.data.meshes.new_from_object(o.evaluated_get(deps),preserve_all_data_layers=True,depsgraph=deps)
        bm=bmesh.new();bm.from_mesh(me)
        bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=1e-6)
        bmesh.ops.dissolve_degenerate(bm,edges=list(bm.edges),dist=1e-6)
        small=[f for f in bm.faces if f.calc_area()<1e-11]
        if small:bmesh.ops.delete(bm,geom=small,context='FACES_ONLY')
        wires=[e for e in bm.edges if not e.link_faces]
        if wires:bmesh.ops.delete(bm,geom=wires,context='EDGES')
        loose=[v for v in bm.verts if not v.link_faces]
        if loose:bmesh.ops.delete(bm,geom=loose,context='VERTS')
        bm.to_mesh(me);bm.free()
        me.validate(clean_customdata=False);me.update()
        baked.append((o,me))
    for o,me in baked:o.modifiers.clear();o.data=me

def k_class(n):
    return any(x in n for x in ('BoxFascia_','HangingCoat_','SalonSofa','_Urn_'))

quality={}
for name,(r,c) in spec.items():
    print('QA',name,flush=True)
    bpy.context.view_layer.update();obs=list(c.objects)
    if name.endswith('LOD1'):normalize_lod1(obs);bpy.context.view_layer.update()
    prepare_geometry(obs,name.endswith('LOD1'))
    targeted_details(name,obs)
    if name.endswith('LOD0') and k_class(name):
        for ob in obs:
            if ob.type=='MESH':freeze_triangles(ob.data)
    cp.prepared(obs[:]);nondegenerate_uv(obs);bpy.context.view_layer.update();ao(c)
    a=cp.info(obs);k=name.removeprefix('SM_C7_').rsplit('_LOD',1)[0]
    quality[name]={'三角面':a['triangles'],'LOD0预算':limits[k],'通过预算':a['triangles']<=limits[k],'局部包围盒米':a['bounds_m'],'材质':a['materials'],'UV套数':a['min_uv_sets']}
    print('TRIS',name,a['triangles'],limits[k],flush=True)
cp.js(out/'MeshQA.json',quality)
collision.update({
    'SalonSofa':{'type':'box','center_m':[0,0,.60],'size_m':[2.21,1.02,1.20]},
    'Urn':{'type':'box','center_m':[0,0,.36],'size_m':[.86,.78,.72],'note':'不含枝叶或装饰双耳'},
    'NicheStatue':{'type':'none','note':'保留壁龛原有墙体和台基碰撞'},
    'HangingCoat_Overcoat':{'type':'none'},'HangingCoat_Cloak':{'type':'none'},'HangingCoat_Dress':{'type':'none'}
})
cp.js(out/'collision_proposal.json',collision)
cp.materials_doc(out,materials)
s.frame_set(1)
if '--no-export' not in argv:
    cp.export_pack(out,{n:(r,list(c.objects)) for n,(r,c) in spec.items()})
# Show one copy of each LOD0 on the edit stage; LOD1 at the same local origin is hidden in viewport.
for i,(n,(r,c)) in enumerate([(n,x) for n,x in spec.items() if n.endswith('LOD0')]):
    r.location=((i%6)*3.7,(i//6)*3.7,0);c.instance_offset=r.location
    r1,c1=spec[n[:-1]+'1'];r1.location=r.location;c1.instance_offset=r.location
    c1.hide_viewport=True;c1.hide_render=True
for scr in bpy.data.screens:
    for area in scr.areas:
        if area.type=='VIEW_3D':
            area.spaces.active.region_3d.view_location=(8,4,0)
            area.spaces.active.region_3d.view_distance=26
            area.spaces.active.shading.color_type='MATERIAL'
bpy.data.orphans_purge(do_recursive=True)
bpy.ops.file.pack_all()
bpy.ops.wm.save_as_mainfile(filepath=str(out/('C7_Modules_Test.blend' if '--standards' in argv else 'C7_Modules.blend')))
