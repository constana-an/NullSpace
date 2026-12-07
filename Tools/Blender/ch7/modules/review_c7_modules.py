"""从剧院源脚本提取定位，并在独立审图场景中生成同机位对照。"""
import ast,json,math,os,sys
from collections import Counter,defaultdict
from pathlib import Path
import bpy
from mathutils import Vector
D=Path(__file__).resolve().parent
REF=D.parent/'OperaReference'
SOURCE=REF/'build_reference_opera.py'
database=ast.parse(SOURCE.read_text())
for node in database.body:
    if isinstance(node,ast.FunctionDef) and node.name in {'sample_polyline','grand_stair_path','box_curve'}:
        exec(compile(ast.Module(body=[node],type_ignores=[]),str(SOURCE),'exec'))
P=defaultdict(list); SPEC=defaultdict(set)
def put(name, area, parts, pos, yaw=0, scale=(1,1,1), **extra):
    if isinstance(parts,str):parts=(parts,)
    P[name].append(dict(区域=area,原部件=list(parts),位置=[round(t,6) for t in pos],绕Z弧度=round(yaw,7),缩放=[round(t,6) for t in scale],**extra))
    SPEC[area].update(parts)
S=('SeatFrames','SeatSeats','SeatBacks','SeatBackWood','SeatArmrests','SeatArmSupports')
for side in (-1,1):
    for row in range(13):
        for k in range(8):
            x=side*(1.67+k*.81);y=19+row*1.53+.018*x*x
            put('StallSeat','03',(*S,'StallsSeatBackNumberPlates'),(x,y,.032),math.pi-side*(.10+.007*abs(x)),行=row+1,列=k+1,侧='东' if side>0 else '西')
    for row in range(4):
        for k in range(6):
            put('StallSeat','04',S,(side*(1.61+k*.714),15.21+row*1.18,3.206+(3-row)*.105),math.pi-side*.092,行=row+1,列=k+1,侧='东' if side>0 else '西')
for x in (-19.64,-16.34,-11.80):
    put('Sconce_Single','08',('WestLobbySconces','WestLobbySconcesGlow'),(x,1.335,2.38),math.pi)
for x in (-18.93,-15.55,-12.52):
    put('CeilingLantern','08',('WestLobbyCeilingPendants','WestLobbyCeilingPendantsGlow'),(x,3.20,3.92))
for side in (-1,1):
    put('Sconce_Single','02',('LandingSconceBack','LandingSconceBeads','LandingSconceArm','LandingSconceCup','LandingSconceMantle'),(side*5.68,13.75,4.58))
    for y in (5,12.32):
        x=side*((9.56 if y<6 else 9.88)-.53)
        put('Sconce_Triple','01',('FoyerSconce','FoyerSconceBranches','FoyerSconceGlow'),(x,y+.23,2.95))
    put('Sconce_Triple','01',('ClockOrderLamps','ClockOrderLampsBranches','ClockOrderLampsGlow'),(side*2.60,12.80,2.96))
    for i in (1,3,5,7,9,11):
        put('Sconce_Single','03',(),(side*11.887,15.10+i*2.25,1.97),-side*math.pi/2,说明='源脚本只有灯光，无旧灯具；建议补装')
for x,y,z,yaw,tag in [(6.91,19.38,5.04,-math.pi/2,'BoxAnteroomReturnSconce'),(10.30,17.112,5.178,math.pi/2,'BoxAnteroomEntrySconce')]:
    put('Sconce_Single','12',(tag+'Mount',tag+'Arm',tag,tag+'Glow'),(x,y,z),yaw)
for y in (2.20,4.91):
    put('Sconce_Single','08',('SideExitWallLanterns','SideExitWallLanternsGlow'),(-21.018,y,2.18),-math.pi/2)
for floor in (3.20,6.24):
    for side in (-1,1):
        for y in (19.83,25.93,31.59):
            put('Sconce_Single','13',('PassageSconceMounts','PassageSconceArms','PassageSconceCollars','PassageSconceGlass'),(side*12.107,y,floor+1.692),-side*math.pi/2)
for x,y,yaw,r,rise,spring,tag in [(-13.18,4.815,0,1.19,.57,2.43,'CloakroomDoor'),(-18.50,4.814,0,.863,.54,2.32,'WashroomDoor'),(-20.462,3.53,math.pi/2,.917,.62,2.25,'WestExitDoor')]:
    put('ArchCasing','08',(tag,tag+'Trim'),(x,y,0),yaw,净宽=2*r,起拱=spring,拱高=rise)
for x,y,z,yaw,w,tag in [(-13.18,4.65,3.27,0,1.45,'CloakroomDirection'),(-18.50,4.65,3.13,0,1.43,'WashroomDirection'),(-20.343,3.53,3.15,math.pi/2,1.40,'SideExitDirection')]:
    put('SignPlate','08',(tag+'Board',tag+'Trim',tag+'Lettering'),(x,y,z),yaw,(w/1.45,1,1),原牌宽=w)
for y,ys,off,chairs in [(40.55,40.867,.026,(-5.45,-4.27,-3.07,-1.85,.27,1.49,2.71,3.93,5.15,6.04)),(42.38,42.68,.027,(-5.73,-4.51,-3.28,-2.04,1.90,3.11,4.34,5.56))]:
    for x in chairs:
        put('MusicianChair','03',tuple('OrchestraChair'+n for n in ('Aprons','Seats','Legs','BackPosts','Stretchers','Crests','Backs')),(x,y,-2.13+.025),math.pi+math.copysign(.045 if y<41 else .077,x))
        put('MusicStandLamp','03',tuple('PitDeskLight'+n for n in ('Clips','Arms','Shades','Glass')),(x+.087,ys+.006,-2.13+off+1.114))
put('MusicStandLamp','03',tuple('PitDeskLight'+n for n in ('Clips','Arms','Shades','Glass')),(.087,42.416,-2.13+.224+1.114),说明='指挥台')
put('SalonSofa','07',tuple('Settee'+n for n in ('Base','Cushion','Back','Arms','ArmInlay','Feet','Buttons')),(14.33,9.42,0),-math.pi/2)
for i,x in enumerate((-15.20,-14.29,-13.38,-12.47,-11.56)):
    for j,sgn in enumerate((-1,1)):
        put('HangingCoat_'+('Overcoat','Cloak','Dress')[(2*i+j)%3],'08',('CloakroomCoats','CoatHangers'),(x+sgn*.194,9.974,1.956),行=i+1)
for x,y,z,scale,parts in [(-26.97,y,-.48,1,('CourtyardStoneUrns','CourtyardEvergreen')) for y in (1.464,6.804)]+[(-23.5,y,0,.72,('SideLandingUrns',)) for y in (1.95,5.10)]:
    put('Urn','08',parts,(x,y,z),0,(scale,)*3)
for side in (-1,1):
    for outer in (False,True):
        put('NicheStatue','02',('NicheHeroSculpture','NicheSculptedHeads','NicheNeck','NicheSculptedDrapery','NicheSleeves','NicheHands'),(side*(9.63 if outer else 3.82),13.616 if outer else 13.537,3.628))
def rail(area,tag,pts,height):
    pts=list(map(Vector,pts)); parts=tuple(tag+x for x in ('Cap','Base','Bead','Spindles','Sockets','Terminals'))
    for index,(a,b) in enumerate(zip(pts,pts[1:])):
        d=b-a; dh=d.xy.length
        tangent=d.xy.normalized()
        incoming=((a-pts[index-1]).xy.normalized()+tangent).normalized() if index else tangent
        leaving=(tangent+(pts[index+2]-b).xy.normalized()).normalized() if index+2<len(pts) else tangent
        yaw=math.atan2(d.y,d.x)
        for i in range(max(1,math.ceil(d.length/.32))):
            k=max(1,math.ceil(d.length/.32))
            put('Balustrade_Spindle',area,parts,a.lerp(b,(i+.5)/k)+Vector((0,0,.066)),yaw,(1,1,height/1.01))
        # 原弦长决定模块 X 缩放。短段直接相接；较长段分成约 1m。
        k=max(1,round(dh))
        for i in range(k):
            p=a.lerp(b,(i+.5)/k)
            put('Balustrade_Slope' if abs(d.z)>.001 else 'Balustrade_Handrail',area,parts,p,yaw,
                (dh/k,1,height/1.01),栏高=height,升高=d.z/k,起点=list(a.lerp(b,i/k)),终点=list(a.lerp(b,(i+1)/k)),起切向=list(incoming if i==0 else tangent),终切向=list(leaving if i==k-1 else tangent))
    for i in range(1,len(pts)-1):
        if (pts[i]-pts[i-1]).normalized().dot((pts[i+1]-pts[i]).normalized())<.985:
            put('Balustrade_Corner',area,parts,pts[i],0,(1,1,height/1.01),审图=False,说明='急弯可选连接块，默认按原曲线短段拼接')
for side in (-1,1):
    centers=[Vector((side*p.x,p.y,p.z)) for p in grand_stair_path()]
    normals=[]
    for i in range(len(centers)):
        d=centers[min(i+1,len(centers)-1)]-centers[max(0,i-1)]
        normals.append(Vector((d.y,-d.x,0)).normalized())
    tag='GrandStair'+str(side)
    for sign in (-1,1):
        path=[p+n*sign*1.195 for p,n in zip(centers,normals)]
        rail('01',tag+'Rail',path,1.026)
        put('Balustrade_Newel','01',(tag+'Newels',tag+'NewelCollars'),path[0]-Vector((.038*side,0,0)))
    for a,b in ((4.64,5.83),(8.78,10.16)):
        rail('02','MezzBalustrade',[(side*a,10.68,3.2),(side*b,10.68,3.2)],1.01)
    rail('02','MezzInner',[(side*4.64,10.795,3.2),(side*4.64,13.68,3.2)],1.01)
    for x in (side*4.76,side*9.98):
        put('Balustrade_Newel','02','StairNewel',(x,10.67,3.2),0,(.80,.85,.90))
for a,b in (((-24.02,1.49,0),(-24.02,2.745,0)),((-24.02,4.315,0),(-24.02,5.50,0)),((-24.02,1.485,0),(-20.79,1.485,0)),((-24.02,5.505,0),(-20.79,5.505,0))):
    rail('08','StreetSideBalustrade',[a,b],1)
for p in ((-24.02,1.485,0),(-24.02,5.505,0)):
    put('Balustrade_Corner','08',('StreetSideBalustradeCap','StreetSideBalustradeBase','StreetSideBalustradeBead','StreetSideBalustradeSpindles'),p)
def curves():
    lower=sample_polyline(box_curve(3.08,1.55),164)
    for p in lower:p.y-=2.85*math.exp(-(p.x/4.36)**4)
    return lower,sample_polyline(box_curve(5.88),164)
FASCIA_PARTS=('ContinuousBoxFascia','BoxCartoucheBeads','BoxCartouches','BoxCartoucheRims','BoxCartoucheBraid','BoxCartoucheScrolls','BoxCartoucheLeaves','BoxCartoucheCrests','BoxCartoucheDecor','BoxLeafRelief','BoxScrolls','BoxScrollRelief','BoxEnamelCartouches')
for tier,cur in enumerate(curves()):
    z=(3.20,6.24)[tier]
    def point(k):
        t=k*164/22;i=min(int(t),163)
        return cur[i].lerp(cur[i+1],t-i)
    for k in range(22):
        a,b,m=point(k),point(k+1),point(k+.5)
        d=b-a; mid=(a+b)*.5
        yaw=math.atan2(d.y,d.x)+math.pi
        front=Vector((math.sin(yaw),-math.cos(yaw),0))
        sag=(m-mid).dot(front)
        radius=d.length*d.length/(8*sag)+sag/2 if abs(sag)>1e-8 else math.inf
        ra=abs(radius)
        kind='Straight' if ra>=30 else min({'Tight':3.4,'Mid':8.1,'Broad':12.5},key=lambda k:abs(math.log(ra/{'Tight':3.4,'Mid':8.1,'Broad':12.5}[k])))
        put('BoxFascia_'+kind,'04',FASCIA_PARTS,(mid.x,mid.y,z),yaw,(d.length/2.4,1,1),层=tier+1,开间=k+1,弦长=d.length,弓高=sag,曲率半径=radius if math.isfinite(radius) else None,起点=[a.x,a.y,z],终点=[b.x,b.y,z])
        if k not in range(7,15):
            f=(b-a).normalized()
            p=a+f*.171+front*.042
            put('Sconce_Single','04',('BoxSconceBrackets','BoxSconce','BoxSconceGlow'),(p.x,p.y,z+1.54),yaw+math.pi,层=tier+1,开间=k+1)
CAMS={
'c7m_stalls':((.14,27.1,1.60),(4.5,35.0,.78),23),
'c7m_box':((8.16,31.2,4.80),(-8.64,32.6,3.76),28),
'c7m_foyer':((-5.70,3.76,1.60),(-7.15,11.25,3.55),22),
'c7m_statue':((8.76,11.48,4.80),(9.63,13.57,4.43),33),
'c7m_corridor':((-10.86,3.3,1.60),(-16,3.32,2.39),20),
'c7m_pit':((-4.07,42.15,-.53),(0,41.6,-1.18),24),
'c7m_salon':((10.91,9.38,1.60),(14.25,9.45,.88),34),
'c7m_cloak':((-13.37,7.78,1.60),(-13.42,9.96,1.46),25),
'c7m_court':((-25.24,3.18,1.12),(-26.97,1.464,.24),26)}
def save_json(path,data):
    path.write_text(json.dumps(data,ensure_ascii=False,indent=2,allow_nan=False)+'\n')
def original_part(o):
    # 原名 SM_区域_（分区）部件_材质；场景链接后对照原名而非对象名猜测。
    zone,part=o.name[3:5],o.name[6:].rsplit('_',1)[0]
    for pre in ('LandingEast_','LandingWest_'):
        if part.startswith(pre):part=part[len(pre):]
    return zone,part
def matched(o):
    if o.type!='MESH' or not o.name.startswith('SM_'):return False
    z,part=original_part(o)
    return part in SPEC[z] or (z=='04' and part.startswith(('BoxCartouche','BoxRelief','BoxBayScroll')))
def counts(objects):
    out={}
    for o in objects:
        if matched(o):
            o.data.calc_loop_triangles()
            out[o.name]=len(o.data.loop_triangles)
    return out
def main():
    args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
    library=Path(args[0]) if args and args[0]!='--placements' else None
    bpy.ops.wm.read_factory_settings(use_empty=True)
    before=bpy.context.scene;before.name='C7_03｜原场景'
    keys=('01_GrandFoyer','02_FoyerMezzanine','03_Stalls','04_PrivateBoxes','05_Vault','06_Stage','07_SalonsAndService','08_PublicAmenities','09_StreetBeyondGate','10_EastPublicAnnex','11_SceneryStore','12_GalleryAmenities','13_CirculationFinish','90_Preview')
    with bpy.data.libraries.load(str(REF/'C7_OperaReference.blend'),link=True) as (a,b):
        b.collections=[k for k in keys if k in a.collections]
        b.worlds=[k for k in a.worlds if k=='Opera house late evening']
    source=[c for c in b.collections if c]
    for c in source:before.collection.children.link(c)
    old=counts(before.objects)
    house={}
    for zone in ('03','04','05'):
        members=[ob for ob in before.objects if ob.type=='MESH' and ob.name.startswith('SM_'+zone+'_')]
        for ob in members:ob.data.calc_loop_triangles()
        house[zone]={'全部三角面':sum(len(o.data.loop_triangles) for o in members),'替换源件三角面':sum(old.get(o.name,0) for o in members)}
    save_json(D/'placements.json',dict(来源='build_reference_opera.py',坐标系='Blender 世界坐标，米，Z向上；旋转绕Z，弧度；模块面向本地−Y',数量={k:len(v) for k,v in P.items()},源对象与三角面数=old,观众厅原场景=house,审图机位=CAMS,放置=P))
    if library is None:return
    after=bpy.data.scenes.new('C7_03｜模块试摆')
    for c in source:
        group=bpy.data.collections.new(c.name+'｜审图副本')
        after.collection.children.link(group)
        for ob in c.all_objects:
            if not matched(ob):group.objects.link(ob)
    with bpy.data.libraries.load(str(library),link=True) as (a,m):
        want=['SM_C7_'+k+'_LOD0' for k in P]
        print('未找到的模块：',sorted(set(want)-set(a.collections)),flush=True)
        m.collections=[k for k in want if k in a.collections]
    assets={c.name[6:-5]:c for c in m.collections if c}
    new=bpy.data.collections.new('C7_03｜新模块实例')
    after.collection.children.link(new)
    review_curves=curves()
    def fit(k,c,entry):
        # 试摆专用局部变形，不另创交付变体，也不触碰源剧院/模型库。
        if k.startswith('BoxFascia_'):
            nominal={'Straight':None,'Tight':3.4,'Mid':8.1,'Broad':12.5}[k.split('_')[-1]]
            path=review_curves[entry['层']-1]
            ox,oy,_=entry['位置'];yaw=entry['绕Z弧度'];co=math.cos(yaw);si=math.sin(yaw)
            def sample(t):
                t=max(0,min(len(path)-1,t)); n=min(int(t),len(path)-2)
                return path[n].lerp(path[n+1],t-n)
            def warp(v):
                # 反解名义圆弧的弦向参数与截面深度，再贴回源折线。
                # 开间首尾两点使用同一切向与截面深度，避免相邻局部弦的楔形开缝。
                raw_x=v.x; d=v.y
                if nominal:
                    r=nominal;c0=math.sqrt(r*r-1.44)
                    for i in range(5):
                        q=math.sqrt(max(.01,r*r-min(1.2,abs(raw_x))**2))
                        d=(v.y-c0+q)*r/q
                        raw_x=v.x/(1+d/r)
                if abs(abs(raw_x)-1.2)<.012:raw_x=math.copysign(1.2,raw_x)
                t=(entry['开间']-1+.5-max(-1.20,min(1.20,raw_x))/2.40)*(len(path)-1)/22
                a=sample(t); f=(sample(t+.30)-sample(t-.30)).normalized()
                x=a.x+f.y*d-ox; y=a.y-f.x*d-oy
                return Vector((co*x+si*y,-si*x+co*y,v.z))
        elif k in ('Balustrade_Slope','Balustrade_Handrail'):
            wz=entry['缩放'][2];a=Vector(entry['起点']);b=Vector(entry['终点'])
            t0=Vector(entry['起切向']);t1=Vector(entry['终切向'])
            center=(a+b)/2;yaw=entry['绕Z弧度'];co=math.cos(yaw);si=math.sin(yaw)
            d=(b-a).xy.normalized()
            def warp(v):
                t=max(0,min(1,v.x+.5));p=a.lerp(b,t)
                if t<.007:t=0;p=a
                if t>.993:t=1;p=b
                tangent=t0.lerp(t1,t).normalized()
                offset=v.y/max(.70,tangent.dot(d))
                x=p.x-tangent.y*offset-center.x;y=p.y+tangent.x*offset-center.y
                z=(v.z-(v.x+.5)*(.459 if k.endswith('_Slope') else 0))*wz+p.z-center.z
                return Vector((co*x+si*y,-si*x+co*y,z))
        elif k=='ArchCasing':
            sx=entry['净宽']/2.2; z1=entry['起拱'];rh=entry['拱高']
            def warp(v):return Vector((v.x*sx,v.y-.055,v.z*z1/2.2 if v.z<=2.2 else z1+(v.z-2.2)*rh/.55))
        else:return c,None
        copy=bpy.data.collections.new(k+'_匹配_'+str(len(new.objects)))
        root=next((o for o in c.all_objects if o.parent is None and o.type=='EMPTY' and o.name.startswith('ROOT')),None)
        for item in c.all_objects:
            if item.type!='MESH':continue
            t=item.matrix_local.copy()
            p=item.parent
            while p and p!=root:t=p.matrix_local@t;p=p.parent
            if item==root:t.identity()
            me=item.data.copy()
            for v in me.vertices:v.co=warp(t@v.co)
            me.update()
            o=bpy.data.objects.new(item.name+'_审图匹配',me);copy.objects.link(o)
        return copy,(1,1,1)
    def inst(k,entry):
        c=assets.get(k)
        if not c:return
        c,fit_scale=fit(k,c,entry)
        ob=bpy.data.objects.new(k,None);new.objects.link(ob)
        ob.instance_type='COLLECTION';ob.instance_collection=c
        ob.location=entry['位置'];ob.rotation_euler.z=entry['绕Z弧度'];ob.scale=fit_scale or entry['缩放']
        roots=[o for o in c.all_objects if o.parent is None and o.type=='EMPTY' and o.name.startswith('ROOT')]
        if roots:
            delta=roots[0].location-c.instance_offset
            ob.location-=ob.rotation_euler.to_matrix() @ Vector(tuple(delta[i]*ob.scale[i] for i in range(3)))
        ob['源区域']=entry['区域']
    for k,rows in P.items():
        for entry in rows:
            if entry.get('审图',True):inst(k,entry)
    review=D/'review';review.mkdir(exist_ok=True)
    both=(before,after)
    subset=set(filter(None,os.getenv('C7M_VIEWS','').split(',')))
    for sc in both:
        sc.frame_start=1;sc.frame_end=50
        sc.world=b.worlds[0] if b.worlds else None
        sc.render.engine='CYCLES';sc.cycles.samples=int(os.getenv('C7M_SAMPLES','8'))
        sc.cycles.max_bounces=int(os.getenv('C7M_BOUNCES','5'));sc.cycles.use_denoising=True;sc.render.use_persistent_data=True
        sc.render.threads_mode='FIXED';sc.render.threads=int(os.getenv('C7M_THREADS','3'))
        sc.render.resolution_x=900;sc.render.resolution_y=525;sc.render.resolution_percentage=int(os.getenv('C7M_PERCENT','100'))
        sc.render.image_settings.file_format='JPEG';sc.render.image_settings.quality=93
        for name,(p,t,lens) in CAMS.items():
            cam=bpy.data.objects.new(name,bpy.data.cameras.new(name));sc.collection.objects.link(cam)
            cam.location=p;cam.rotation_euler=(Vector(t)-cam.location).to_track_quat('-Z','Y').to_euler()
            cam.data.lens=lens;cam.data.clip_end=120
            if name=='c7m_stalls':sc.camera=cam
    bpy.context.window.scene=after
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(D/'C7_Modules_Review.blend'))
    if os.getenv('C7M_SAVE_ONLY'):return
    if os.getenv('C7M_FOLD_ONLY'):
        bpy.context.window.scene=after
        after.camera=next(c for c in after.objects if c.type=='CAMERA' and c.name.split('.')[0]=='c7m_stalls')
        after.frame_set(50)
        after.render.filepath=str(review/'c7m_stalls_frame50.jpg')
        bpy.ops.render.render(write_still=True)
        return
    pass_filter=os.getenv('C7M_PASS','')
    for sc,suffix in zip(both,('before','after')):
        if pass_filter and pass_filter!=suffix:continue
        bpy.context.window.scene=sc
        for n in CAMS:
            if subset and n not in subset:continue
            sc.camera=next(c for c in sc.objects if c.type=='CAMERA' and c.name.split('.')[0]==n)
            target=review/(n+'_'+suffix+'.jpg')
            if os.getenv('C7M_RESUME') and target.is_file():continue
            sc.render.filepath=str(target)
            print('RENDER',n,suffix,flush=True)
            bpy.ops.render.render(write_still=True)
    if os.getenv('C7M_FOLD_TAIL') and pass_filter!='before':
        bpy.context.window.scene=after
        after.camera=next(c for c in after.objects if c.type=='CAMERA' and c.name.split('.')[0]=='c7m_stalls')
        after.frame_set(50)
        after.render.filepath=str(review/'c7m_stalls_frame50.jpg')
        print('RENDER c7m_stalls frame50',flush=True)
        bpy.ops.render.render(write_still=True)
if __name__=='__main__':main()
