"""六件近景模块；坐标为米，正面为 -Y。"""
import math as mh
from math import sin, cos, sqrt, pi, tau, exp
from random import Random

import bpy
import os
from pathlib import Path

import c7_asset_pipeline as cp
import green_salon

def hero_rings(n,c,r,levels,m,N=20,fold=lambda u,z:0):
    """椭圆截面，衣褶沿高度连续；截面数据为 z,x,y,半宽,半深。"""
    v=[]
    for z,x,y,rx,ry in levels:
        for i in range(N):
            t=i*tau/N; dr=fold(t,z)
            v.append((x+(rx+dr)*cos(t), y+(ry+dr)*sin(t), z))
    f=[tuple(range(N-1,-1,-1))]
    f += [(j*N+i,j*N+(i+1)%N,(j+1)*N+(i+1)%N,(j+1)*N+i) for j in range(len(levels)-1) for i in range(N)]
    f.append(tuple((len(levels)-1)*N+i for i in range(N)))
    return mesh(n,v,f,m,c,r)

def smooth(o):
    for p in o.data.polygons:
        p.use_smooth=True
    return o

def carved_leaf(n,c,r,base,tip,w,m,y):
    x,z=base; X,Z=tip; dx=X-x; dz=Z-z; L=sqrt(dx*dx+dz*dz)
    a=(-dz/L*w,dx/L*w)
    mX=x+.53*dx; mZ=z+.53*dz
    return mesh(n,[(x,y,z),(mX+a[0],y,mZ+a[1]),(X,y,Z),(mX-a[0],y,mZ-a[1]),(mX,y-.018,mZ),(mX,y+.004,mZ)],[(0,1,4),(1,2,4),(2,3,4),(3,0,4),(0,5,1),(1,5,2),(2,5,3),(3,5,0)],m,c,r)

def sofa():
    c,r=asset('SalonSofa',7600)
    default_textures=Path(__file__).resolve().parents[4]/'Assets/_Project/Art/Chapter7/OperaReference/Textures'
    textures=Path(os.environ.get('NULLSPACE_SALON_TEXTURES',default_textures))
    finishes={"Wood":walnut,"Brass":brass}
    for key in sorted(green_salon.UPHOLSTERY):
        color,metal,roughness,texture,emission=green_salon.FINISHES[key]
        material=bpy.data.materials.new("M_C7R_"+key)
        material.diffuse_color=cp.rgba(color)
        tree=material.node_tree
        shader=next(node for node in tree.nodes if node.type=='BSDF_PRINCIPLED')
        shader.inputs['Base Color'].default_value=cp.rgba(color)
        shader.inputs['Roughness'].default_value=roughness
        shader.inputs['Sheen Weight'].default_value=.28
        if texture:
            for suffix in ("","_N"):
                image_path=textures/("T_Opera_"+texture+suffix+".png")
                if not image_path.is_file():
                    continue
                image=bpy.data.images.load(str(image_path),check_existing=True)
                image.pack()
                node=tree.nodes.new('ShaderNodeTexImage')
                node.image=image
                if suffix:
                    image.colorspace_settings.name='Non-Color'
                    normal=tree.nodes.new('ShaderNodeNormalMap')
                    normal.inputs['Strength'].default_value=green_salon.NORMAL_STRENGTH[key]
                    tree.links.new(node.outputs['Color'],normal.inputs['Color'])
                    tree.links.new(normal.outputs['Normal'],shader.inputs['Normal'])
                else:
                    tree.links.new(node.outputs['Color'],shader.inputs['Base Color'])
        finishes[key]=material
        materials.append(material)

    def emit(part, finish, vertices, faces, softened):
        model=mesh("Settee"+part,vertices,faces,finishes[finish],c,r)
        if softened:
            for polygon in model.data.polygons:
                polygon.use_smooth=len(polygon.vertices)<5

    green_salon.settee(emit)
    r['说明']='绿休息室的低背沙发，单片坐垫与两端卷扶手。'

def coat(kind):
    c,r=asset('HangingCoat_'+kind,1500)
    picks={'Overcoat':(brown,.151,-1.08),'Cloak':(blue,.203,-1.10),'Dress':(deepgreen,.210,-1.12)}
    cloth, width, low=picks[kind]
    pipe('Hanger',c,r,[(-.149,0,-.145),(0,0,-.061),(.152,0,-.145)],.010,oak,N=6)
    pipe('HangerHook',c,r,[(0,0,-.076),(0,0,-.019),(.015,0,.012),(.033,0,.015),(.049,0,0),(.052,0,-.021)],.006,brass,N=6)
    def pleat(t,z):
        q=max(0,min(1,(-z-.21)/.89))
        return (.009+.024*q)*(.78*cos(7*t+.70*z)+.33*cos(11*t-1.1*z))
    # 套筒、领口、肩部、衣襟是独立服装层次。主身体无互相重叠的平纹面。
    body=[(low,.009,.008,width,.072),(-.91,.009,.004,width*.94,.078),(-.71,.004,.004,width*.85,.083),(-.57,0,0,width*.73,.079),(-.43,0,0,.104,.068),(-.30,0,0,.126,.077),(-.237,0,0,.146,.074),(-.17,0,.005,.174 if kind!='Dress' else .147,.063),(-.127,0,.009,.145,.052),(-.092,0,.010,.056,.031)]
    if kind=='Overcoat': body[4]=(-.43,0,0,.119,.078)
    if kind=='Cloak':
        body=[(z,x,y,max(w,.203-(-z-1.1)**2*.11) if z<-.27 else w,h) for z,x,y,w,h in body]
    smooth(hero_rings('PleatedCloth',c,r,body,cloth,24,pleat))
    if kind!='Cloak':
        for s in (-1,1):
            cuffz=-.679 if kind=='Overcoat' else -.327
            smooth(hero_rings('TailoredSleeve',c,r,[(cuffz,s*.177,-.026,.034,.038),(cuffz+.039,s*.180,-.021,.040,.042),((cuffz-.19)/2,s*.169,-.015,.045,.050),(-.181,s*.14,.002,.051,.059),(-.149,s*.132,.004,.038,.043)],cloth,10,lambda t,z:.004*cos(4*t+z)))
            pipe('SleeveCuff',c,r,[(s*.177+.036*cos(i*tau/10),-.027+.040*sin(i*tau/10),cuffz+.012) for i in range(11)],.006,walnut if kind=='Overcoat' else brass,N=5)
    if kind=='Overcoat':
        for s in (-1,1):
            lap=[(s*.043,-.034,-.098),(s*.107,-.069,-.153),(s*.075,-.095,-.295),(s*.03,-.092,-.417),(s*.029,-.099,-.247)]
            mesh('NotchedLapel',lap+[(x,y+.004,z) for x,y,z in lap],[(0,1,2,4),(2,3,4),(5,9,7,6),(7,9,8)]+[(i,(i+1)%5,(i+1)%5+5,i+5) for i in range(5)],walnut,c,r)
        for z in (-.41,-.50,-.59):
            cyl('CoatButtons',c,r,(.018,-.075,z),.010,.031,brass,axis='Y',N=6)
    if kind=='Cloak':
        for s in (-1,1):
            pipe('CapeFrontBinding',c,r,[(s*.035,-.028,-.105),(s*.043,-.059,-.177),(s*.072,-.072,-.241),(s*.081,-.077,-.351),(s*.109,-.088,-.56),(s*.13,-.083,-.833),(s*.155,-.061,-1.082)],.009,black,N=6)
        pipe('NeckClasp',c,r,[(-.059,-.064,-.168),(-.026,-.081,-.193),(.020,-.081,-.198),(.050,-.063,-.176)],.011,brass,N=6)
    if kind=='Dress':
        pipe('WaistSilkBelt',c,r,[(.103*cos(i*tau/16),.072*sin(i*tau/16),-.431) for i in range(17)],.012,gold,N=5)
        pipe('BodicePiping',c,r,[(-.089,-.047,-.165),(-.04,-.074,-.224),(0,-.083,-.255),(.04,-.074,-.224),(.089,-.047,-.165)],.008,gold,N=6)
    r['挂钩轴心']='放在原横杆正下方，+Z 为上；衣料全部在挂钩下。'

def urn():
    c,r=asset('Urn',3000)
    smooth(lathe('StoneUrnBowl',c,r,[(0,.273),(.032,.304),(.082,.308),(.124,.256),(.154,.190),(.231,.172),(.287,.211),(.356,.291),(.466,.366),(.563,.387),(.624,.366),(.648,.392),(.697,.392),(.722,.365),(.722,.316),(.667,.308),(.597,.299),(.524,.252)],stone,N=24))
    for j in range(14):
        t=j*tau/14
        smooth(pipe('FlutedBowlRelief',c,r,[(q*cos(t),q*sin(t),z) for z,q in ((.286,.213),(.357,.289),(.441,.346),(.521,.378),(.576,.378),(.608,.371))],.015,stone,N=5))
    for s in (-1,1):
        smooth(pipe('StoneScrollHandle',c,r,[(s*x,0,z) for x,z in ((.336,.634),(.415,.667),(.463,.624),(.467,.556),(.431,.494),(.367,.448))],.026,stone,N=8))
    smooth(cyl('Soil',c,r,(0,0,.668),.304,.033,brown,axis='Z',N=24))
    rng=Random(7321)
    for j in range(12):
        t=j*2.39996
        q=rng.uniform(.108,.244); z=.96+rng.uniform(-.068,.219)
        x=q*cos(t); y=q*sin(t)
        # 每根小枝穿入土里，并在网格中与所有叶柄连通，不使用悬空叶面。
        nodes=[(.047*cos(t),.047*sin(t),.641+j*.00032),(.52*x,.52*y,.790),(.71*x,.71*y,.790+.36*(z-.790)),(.87*x,.87*y,.790+.71*(z-.790)),(x,y,z)]
        vv=[(u+rad*cos(k*tau/4+t),v+rad*sin(k*tau/4+t),w) for i,(u,v,w) in enumerate(nodes) for rad in [.010-.0015*i] for k in range(4)]
        ff=[(3,2,1,0)]+[(i*4+k,i*4+(k+1)%4,(i+1)*4+(k+1)%4,(i+1)*4+k) for i in range(4) for k in range(4)]+[(16,17,18,19)]
        mist=[0]*len(ff)
        for k in range(6):
            row=2+k//2; a=t+((-1.1 if k%2 else 1.1) + rng.uniform(-.41,.41))
            stem=4*row+(0 if k%2 else 2)
            u,v,w=vv[stem]
            ll=rng.uniform(.055,.098); dd=ll*(.36+rng.uniform(-.045,.09))
            dx,dy=ll*cos(a),ll*sin(a)
            px,py=-dd*sin(a),dd*cos(a)
            zm=rng.uniform(-.023,.034); ii=len(vv)
            vv.extend([(u+.29*dx+.15*px,v+.29*dy+.15*py,w+zm*.24),(u+.61*dx+.54*px,v+.61*dy+.54*py,w+.42*zm),(u+dx,v+dy,w+zm),(u+.60*dx-.51*px,v+.60*dy-.51*py,w+.43*zm),(u+.54*dx,v+.54*dy,w+.012+zm*.55)])
            outline=(stem,ii,ii+1,ii+2,ii+3)
            ff.extend([(outline[l],outline[(l+1)%5],ii+4) for l in range(5)])
            mist.extend([1+(j+k)%3]*5)
        ob=mesh('LiveBoxwoodSprig',vv,ff,oak,c,r,closed=False)
        for m in (green,deepgreen,green):ob.data.materials.append(m)
        for poly,i in zip(ob.data.polygons,mist):poly.material_index=i
    # 一簇更深的连根叶团露在枝条之间，使黄杨从数米外仍容易辨认。
    for x,y,z in ((0,0,.850),(.071,.040,.965),(-.067,-.024,.904),(.052,-.055,.916),(-.031,.055,.895)):
        ell('DappledCoreFoliage',c,r,(x,y,z),(.186,.189,.414),deepgreen,N=8,K=4)
    r['说明']='浅石材花钵，有土腔、双耳、槽肋和可识别的绿色黄杨。'

def statue():
    c,r=asset('NicheStatue',8000)
    # 建筑浮雕式深度以适配外侧壁龛；正面靠姿势、衣襟和竖琴辨认缪斯。
    profile=[(.022,-.029,.005,.163,.059),(.071,-.031,.004,.161,.063),(.16,-.047,.008,.156,.070),(.29,-.049,.009,.157,.066),(.42,-.046,.014,.145,.061),(.55,-.033,.014,.129,.065),(.68,-.024,.018,.130,.070),(.76,-.012,.020,.129,.072),(.84,.003,.017,.104,.065),(.92,.023,.013,.108,.061),(1.001,.033,.014,.127,.066),(1.095,.036,.013,.136,.059),(1.156,.033,.012,.110,.044),(1.193,.035,.009,.051,.038)]
    smooth(hero_rings('MuseDrapedFigure',c,r,profile,ivory,32,lambda t,z:(.008+.011*max(0,1-z))*cos(8*t+z*5)+.008*cos(13*t-z*4)))
    smooth(lathe('Neck',c,r,[(1.156,.041),(1.201,.035),(1.239,.047)],ivory,(.035,.009,0),N=12))
    # 连续的人脸曲面：眼眶、上眼睑、鼻梁、嘴唇由同一网格的高度场雕成。
    head=[(1.216,.044,-.004,.032,.038),(1.23,.041,-.007,.042,.046),(1.253,.036,-.003,.052,.052),(1.28,.030,.001,.058,.056),(1.307,.027,.004,.060,.056),(1.332,.024,.006,.061,.055),(1.361,.021,.013,.055,.051),(1.382,.018,.015,.037,.035),(1.392,.017,.016,.010,.014)]
    J,N=30,48
    def bulge(a,z,az,zz,ws,wz):
        return exp(-((a-az)/ws)**2-((z-zz)/wz)**2)
    hvs=[]
    for j in range(J):
        z=head[0][0]+(head[-1][0]-head[0][0])*j/(J-1)
        q=next((i for i in range(len(head)-1) if z<=head[i+1][0]+1e-9),len(head)-2)
        lo,hi=head[q:q+2]; l=min(1,(z-lo[0])/(hi[0]-lo[0]))
        x,y,w,d=[A+(B-A)*l for A,B in zip(lo[1:],hi[1:])]
        for k in range(N):
            a=-pi+k*tau/N
            F=lambda az,zz,ws,wz:bulge(a,z,az,zz,ws,wz)
            raised=.022*F(0,1.296,.19,.018)+.011*F(0,1.310,.13,.029)
            raised+=.008*F(0,1.25,.30,.011)+.007*F(0,1.270,.28,.004)-.0035*F(0,1.267,.30,.0026)+.006*F(0,1.263,.28,.0034)
            for s in [-1,1]:
                raised+=.005*F(s*.32,1.317,.23,.005)-.006*F(s*.35,1.310,.23,.010)
                raised+=.005*F(s*.37,1.311,.17,.004)+.006*F(s*.56,1.285,.27,.015)
                raised+=.005*F(s*.17,1.292,.11,.007)-.004*F(s*.13,1.286,.07,.003)
                raised-=.003*F(s*.27,1.267,.09,.004)
            hairline=1.309+.033*max(0,cos(a))+.005*sin(3*a)
            locks=min(1,max(0,(z-hairline)/.009))*(.0055+.0021*sin(10*a+102*z)+.0019*sin(17*a-71*z))
            hvs.append((x+sin(a)*(w+locks),y-cos(a)*(d+locks)-raised,z))
    hf=[tuple(range(N-1,-1,-1))]+[(j*N+k,j*N+(k+1)%N,(j+1)*N+(k+1)%N,(j+1)*N+k) for j in range(J-1) for k in range(N)]+[tuple(range((J-1)*N,J*N))]
    smooth(mesh('ContinuousSculptedVisage',hvs,hf,ivory,c,r))
    for s in (-1,1):
        smooth(ell('Ear',c,r,(.027+s*.057,.006,1.303),(.025,.024,.043),ivory,N=8,K=5))
        for k in range(3):
            smooth(pipe('CarvedWavesOfHair',c,r,[(.014+s*(.016+k*.011),-.012+k*.01,1.381),(.025+s*(.032+k*.008),-.012+k*.018,1.352),(.026+s*(.04+k*.006),-.004+k*.021,1.327),(.021+s*(.024+k*.008),.035+k*.011,1.296)],.008,stone,N=7))
    ell('HairBun',c,r,(.015,.061,1.334),(.075,.070,.080),stone,N=10,K=6)
    # Left hand crosses the waist. Right arm bears the lyre and leaves a shadow break.
    for pt in (((-.082,.003,1.115),(-.139,-.032,1.05),(-.169,-.065,.947),(-.141,-.086,.874),(-.108,-.089,.850)),
               ((.118,.011,1.114),(.164,-.026,1.081),(.182,-.048,1.017),(.201,-.073,.967),(.215,-.085,.984))):
        smooth(pipe('BentArm',c,r,pt[:-1],.035,ivory,N=10))
        smooth(ell('MuseHand',c,r,pt[-1],(.067,.033,.073),ivory,N=10,K=6))
        for i in range(4):
            x,y,z=pt[-1]; pipe('SculptedFinger',c,r,[(x-.019+i*.012,y-.010,z-.021+i*.002),(x-.017+i*.012,y-.024,z+.006+i*.001),(x-.015+i*.012,y-.022,z+.021+i*.0023)],.0045,ivory,N=5)
    # Raised carved sash and hanging stole, spaced to avoid a grid look.
    for s in range(5):
        pipe('HimationFold',c,r,[(.099-.014*s,-.037,1.120+.004*s),(.046-.015*s,-.061,1.007),(-.043-.019*s,-.065,.928),(-.077-.013*s,-.051,.799),(-.087-.012*s,-.058,.639+.011*s)],.007,stone,N=6)
    for x in (-.108,.052):
        ell('ExposedSandal',c,r,(x,-.048,.037),(.081,.122,.057),ivory,N=10,K=5)
        pipe('SandalStrap',c,r,[(x-.039,-.077,.036),(x,-.080,.060),(x+.039,-.069,.032)],.008,stone,N=6)
    frame=[(.172,-.091,.800),(.220,-.099,.759),(.258,-.102,.803),(.282,-.099,.899),(.280,-.092,1.008),(.259,-.088,1.053),(.195,-.091,1.079),(.151,-.093,1.050),(.150,-.101,1.00),(.161,-.101,.867),(.172,-.091,.800)]
    pts=frame[:-1]; vv=[]; N=9
    for j,(x,y,z) in enumerate(pts):
        a=pts[(j-1)%len(pts)]; b=pts[(j+1)%len(pts)]
        dx=b[0]-a[0]; dz=b[2]-a[2]; ll=sqrt(dx*dx+dz*dz)
        for i in range(N):
            t=i*tau/N; rr=.019*cos(t)
            vv.append((x-dz/ll*rr,y+.019*sin(t),z+dx/ll*rr))
    fs=[(j*N+i,j*N+(i+1)%N,((j+1)%len(pts))*N+(i+1)%N,((j+1)%len(pts))*N+i) for j in range(len(pts)) for i in range(N)]
    smooth(mesh('MarbleLyreFrame',vv,fs,stone,c,r))
    pipe('LyreBridge',c,r,[(.152,-.103,.985),(.281,-.106,.976)],.009,stone,N=6)
    for i in range(5):
        u=.168+.023*i
        pipe('LyreStrings',c,r,[(u,-.105,.982+i*.0015),(u*.40+.220*.60,-.102,.772+abs(i-2)*.007)],.0035,brass,N=5)
    r['说明']='壁龛正面浅深度缪斯，雕刻衣纹、卷发、手持竖琴。延续原壁龛和底板。'

def build(api):
    globals().update({k:api[k] for k in ("asset", "mesh", "box", "cyl", "lathe", "pipe", "ell", "walnut", "oak", "brass", "gold", "iron", "red", "green", "deepgreen", "ivory", "stone", "blue", "black", "cream", "emit", "brown", "materials")})
    if 'marble' in api:
        globals()['ivory']=api['marble']
    sofa()
    for k in ('Overcoat','Cloak','Dress'):
        coat(k)
    urn()
    statue()
