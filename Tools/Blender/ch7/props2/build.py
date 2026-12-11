"""第二批道具，米制，正面 -Y。"""
import os,sys
from pathlib import Path
base=Path(__file__).resolve().parent
p=base.parent/'props/build_c7_props.py'
src=p.read_text().split('# 可拿八件')[0].replace('base=Path(__file__).resolve().parent','base=Path(__file__).resolve().parent').replace("cp.TILES[13]=('TableLayout','4E2A20')","cp.TILES[13]=('TableLayout','4E2A20'); cp.TILES[9]=('Velvet','671F2C'); cp.TILES[14]=('Enamel','34584F')")
exec(compile(src,str(p),'exec'))
s.frame_end=50
vel=cp.mat('M_C7P2_Velvet','Velvet',A); green=cp.mat('M_C7P2_Enamel','Enamel',A,.22); cloth=cp.mat('M_C7P2_Canvas','Canvas',A)
scenic=cp.mat('M_C7P2_ScenicGlass','Glass',A,0,.49)
scenic_shader=next(n for n in scenic.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
for node in list(scenic.node_tree.nodes):
    if node.type == 'TEX_IMAGE':
        scenic.node_tree.nodes.remove(node)
scenic['说明']='浅灰绿压花玻璃，保留厚度与半透明'
scenic_shader.inputs['Base Color'].default_value=cp.rgba('A4AE93')
scenic_shader.inputs['Roughness'].default_value=.28
scenic.diffuse_color=(*cp.rgba('A4AE93')[:3],.49)
sys.path.insert(0,str(base))
import stage_cabinet
cabinet_emission,cabinet_normal=stage_cabinet.textures(base)
cabinet_live=stage_cabinet.material('M_C7P2_CabinetHotLens',cabinet_emission)
glass_normal=scenic.node_tree.nodes.new('ShaderNodeTexImage')
glass_normal.image=cabinet_normal
glass_bump=scenic.node_tree.nodes.new('ShaderNodeNormalMap')
glass_bump.inputs['Strength'].default_value=.26
scenic.node_tree.links.new(glass_normal.outputs['Color'],glass_bump.inputs['Color'])
scenic.node_tree.links.new(glass_bump.outputs['Normal'],scenic_shader.inputs['Normal'])
diffuser=cp.mat('M_C7P2_CabinetDiffuser','Peach',A,0,1,.41)
mirror=cp.mat('Mirror','Glass',A,.95); haute=cp.mat('M_C7P2_Crown_Emit','Peach',A,0,1,2.4); basse=cp.mat('M_C7P2_Basket_Emit','Peach',A,0,1,3.2)
def K(q,prop,value):
    q.keyframe_insert(prop,frame=1);setattr(q,prop,value);q.keyframe_insert(prop,frame=50)
def path(v,r,n,pts,w,m,d=None):
    vv=[];ff=[]; P=[Vector(a) for a in pts]; D=d or w
    for i,pt in enumerate(P):
        t=(P[min(i+1,len(P)-1)]-P[max(0,i-1)]).normalized()
        u=t.cross(Vector((0,1,0)) if abs(t.y)<.9 else Vector((0,0,1))).normalized(); v0=t.cross(u).normalized()
        vv.extend(pt+u*w*.5*a+v0*D*.5*b for a,b in ((-1,-1),(1,-1),(1,1),(-1,1)))
    ff=[(0,1,2,3),tuple(range(len(vv)-4,len(vv)))]
    for i in range(len(P)-1):
        for j in range(4):a=4*i+j;b=4*i+(j+1)%4;ff.append((a,b,b+4,a+4))
    return mesh(n,vv,ff,m,v,r)
def scroll(v,r,n,x,y,z,rx,rz,m=gold,d=.012,N=11):
    pts=[]
    for i in range(N+1):
        t=i/N;a=t*math.tau*1.18;f=1-.84*t
        pts.append((x+rx*f*math.cos(a),y,z+rz*f*math.sin(a)))
    path(v,r,n,pts,d,m)
def leaflet(v,r,x,y,z,sc,m=gold):
    poly(v,r,'Leaf',[(x-sc,z),(x-.25*sc,z+.36*sc),(x+sc,z+.12*sc),(x+.22*sc,z-.23*sc)],.008,m,y)
def add(key,cap,desc):
    i=len(specs);return new(key,(i%5*5,i//5*5,0),cap,desc)
def ring(v,r,n,rad,z,m,N=36,t=.035):
    q=hook(v,r,n,0,z,0,rad,rad,t,m,N)
    q.location=(0,z,0);q.rotation_euler.x=math.pi/2;q.location=(0,0,0)
    # Hook's second coordinate is rotated into Z; use world height.
    return q

v,r=add('FoyerClock',4000,'前厅中心钟；三乐章定位符')
for rad,y,w,m in [(.79,.077,.20,wood),(.755,-.035,.06,iron),(.734,-.083,.059,gold),(.676,-.118,.029,green),(.632,-.14,.043,iv)]:
    CY(v,r,'SteppedClockCase',0,y,0,rad,w,m,'Y',48)
for rad,t,m in [(.605,.006,gold),(.544,.004,wood),(.455,.005,gold)]:
    hook(v,r,'BeadedDialRules',0,-.160,0,rad,rad,t,m,38)
for i in range(60):
    a=i*math.tau/60
    rod(v,r,'MinuteDivision',(.581*math.sin(a),-.164,.581*math.cos(a)),((.55 if i%5==0 else .568)*math.sin(a),-.164,(.55 if i%5==0 else .568)*math.cos(a)),.009 if i%5==0 else .004,.008,iron,0)
for i in range(12):
    a=i*math.tau/12
    leaflet(v,r,.501*math.sin(a),-.16375,.501*math.cos(a),.012,wood)
sym(v,r,0,-.160,.365,.047)
B(v,r,'InterludeMark',.32,-.160,-.183,.067,.008,.014,iron,0)
for dx in (-.016,.016):B(v,r,'SecondActMark',-.32+dx,-.160,-.183,.012,.008,.044,iron,0)
for typ,L,y,angle in [('Hour',.345,-.169,2.09),('Minute',.485,-.191,4.18)]:
    q=move(v,r,'Clock_'+typ+'_Pivot',(0,y,0))
    poly(v,q,'PiercedHand',[(-.015,-.105),(.015,-.105),(.016,L-.09),(.044,L-.062),(0,L),(-.044,L-.062),(-.016,L-.09)],.009,iron); K(q,'rotation_euler',(0,angle,0))
CY(v,r,'HandSpindle',0,-.180,0,.022,.056,gold,'Y',12)
CY(v,r,'HandBoss',0,-.209,0,.039,.022,gold,'Y',16)

v,r=add('ServiceBell',600,'柜台铃，按钮下压四毫米')
lathe=None
def profile(v,r,n,rings,m,N=16):
    vs=[(radius*math.cos(i*math.tau/N),radius*math.sin(i*math.tau/N),z) for z,radius in rings for i in range(N)]
    fs=[tuple(range(N)),tuple(range((len(rings)-1)*N,len(rings)*N))]
    for j in range(len(rings)-1):
        for i in range(N): k=(i+1)%N;fs.append((j*N+i,j*N+k,(j+1)*N+k,(j+1)*N+i))
    return mesh(n,vs,fs,m,v,r)
profile(v,r,'FeltedPlinth',[(.002,.084),(.009,.089),(.015,.086)],wood,20)
profile(v,r,'SpunBrass',[(.015,.080),(.024,.081),(.031,.072),(.048,.059),(.066,.048),(.079,.026),(.080,.013)],gold,24)
q=move(v,r,'Button_Move',(0,0,.082))
CY(v,q,'Button',0,0,.007,.012,.014,iron,'Z',12)
CY(v,q,'ButtonCap',0,0,.017,.017,.008,gold,'Z',12);K(q,'location',(0,0,.078))

v,r=add('Chandelier',14000,'两层烛泡；灯体检修下降六米')
q=move(v,r,'Chandelier_Move',(0,0,0))
Cable=CY(v,r,'StretchCable',0,0,1.26,.025,2.52,iron,'Z',8)
K(Cable,'location',(0,0,-1.74));K(Cable,'scale',(1,1,(6+2.52)/2.52))
profile(v,q,'TurnedSpindle',[(-1.12,.035),(-1.02,.13),(-.95,.19),(-.86,.15),(-.65,.075),(-.09,.067),(0,.13)],gold,16)
for rad,z in [(1.32,-.37),(.98,.21),(.76,-.83),(.285,-1.03),(.22,.41)]:ring(v,q,'FiligreeGallery',rad,z,gold,t=.028)
for i in range(24):
    a=i*math.tau/24
    def P(rr,z):return (rr*math.cos(a),rr*math.sin(a),z)
    path(v,q,'BasketRib',[P(.285,-1.03),P(.76,-.83),P(1.13,-.61),P(1.32,-.37)],.024,gold)
    path(v,q,'CrownRib',[P(1.32,-.37),P(1.10,-.03),P(.98,.21),P(.22,.41)],.019,gold)
    for rr,z,depth in [(1.31,-.48,.22),(1.11,-.64,.17),(.75,-.86,.16),(.98,.13,.15)]:
        x,y,z=P(rr,z); t=CY(v,q,'FacetedCrystal',x,y,z,.05,depth,glass,'Z',5)
    for rr,z,lm in [(1.40,-.19,basse),(1.015,.35,haute)]:
        if rr<1.1 and i%2:continue
        path(v,q,'S_CandleBranch',[P(rr*.88,z-.22),P(rr,z-.14),P(rr,z-.07)],.023,gold)
        x,y,_=P(rr,z)
        CY(v,q,'CandleSaucer',x,y,z-.045,.065,.024,gold,'Z',10)
        CY(v,q,'WaxShell',x,y,z,.034,.095,iv,'Z',8)
        CY(v,q,'Flame',x,y,z+.073,.023,.071,lm,'Z',8)
K(q,'location',(0,0,-6))

v,r=add('LightCabinet',6000,'舞台灯柜，双折页')
# The walnut shell retains its original footprint and the same hinge pivots.
for name,x,y,z,w,d,h,bevel in [
    ('Top',0,0,1.324,1.174,.610,.068,.009),
    ('CrownBead',0,-.002,1.286,1.142,.592,.021,.006),
    ('TopShoulder',0,0,1.269,1.103,.570,.020,.005),
    ('Bottom',0,0,.196,1.174,.610,.081,.008),
    ('PlinthBead',0,-.003,.247,1.143,.594,.025,.006),
    ('Chassis',0,.264,.762,1.106,.067,1.052,.008),
]:
    B(v,r,name,x,y,z,w,d,h,wood,bevel)
for sig in (-1,1):
    B(v,r,'Side',sig*.551,0,.765,.071,.577,1.039,wood,.009)
    B(v,r,'SideInset',sig*.586,.015,.777,.012,.457,.848,wood,.004)
    for yd in (-.240,.241):
        B(v,r,'CabinetSideTongue',sig*.592,yd,.777,.012,.020,.918,wood,.004)
    B(v,r,'CastFoot',sig*.44,0,.073,.144,.447,.146,iron,.019)
    B(v,r,'FootPad',sig*.44,0,.010,.151,.455,.019,iron,.005)

    q=move(v,r,'Door_'+('L' if sig<0 else 'R')+'_Pivot',(sig*.544,-.305,.244))
    for dx in (.025,.52):
        B(v,q,'GlazingStile',-sig*dx,0,.511,.046,.049,1.021,wood,.006)
    for z in (.032,.975):
        B(v,q,'GlazingRail',-sig*.273,-.001,z,.454,.050,.064,wood,.007)
    # Both panes sit inside the rebate with continuous stops facing the operator.
    pane=B(v,q,'ScenicPane',-sig*.272,.011,.504,.462,.007,.886,scenic,.001)
    pane['c7_cabinet_front_uv']=True
    for dx in (.047,.499):
        B(v,q,'VerticalGlazingBead',-sig*dx,-.002,.504,.013,.019,.886,wood,.003)
    for z in (.067,.941):
        B(v,q,'HorizontalGlazingBead',-sig*.273,-.002,z,.440,.019,.014,wood,.003)
    for z in (.169,.860):
        B(v,q,'HingeLeaf',-sig*.021,-.028,z,.044,.008,.088,gold,.003)
        CY(v,q,'HingePin',sig*.004,-.026,z,.010,.102,gold,'Z',14)
        for screw_z in (z-.029,z+.029):
            CY(v,q,'HingeFastener',-sig*.021,-.034,screw_z,.006,.005,iron,'Y',10)
    B(v,q,'PullEscutcheon',-sig*.485,-.032,.530,.043,.013,.113,gold,.004)
    CY(v,q,'DoorPull',-sig*.485,-.049,.547,.017,.036,gold,'Y',14)
    CY(v,q,'Keyway',-sig*.485,-.041,.507,.008,.005,iron,'Y',10)
    K(q,'rotation_euler',(0,0,-sig*1.49))

B(v,r,'LampCradle',0,.100,.326,.943,.313,.079,iron,.011)
stage_cabinet.lamps(mesh,CY,B,v,r,gold,iron,diffuser,cabinet_live)
B(v,r,'VentInlay',0,.047,1.359,.974,.356,.007,iron,.004)
for i in range(11):
    B(v,r,'Vent',-.431+i*.086,.047,1.364,.019,.303,.005,wood,.001)

v,r=add('VanityMirror',2500,'单面化妆镜，灯泡独立')
B(v,r,'Backing',0,.035,.555,1.03,.083,1.11,wood)
B(v,r,'Mirror',0,-.014,.55,.78,.014,.89,mirror,.005)
for sig in (-1,1):
    B(v,r,'CarvedStile',sig*.46,-.033,.55,.12,.067,1.1,wood)
    B(v,r,'BeadedStile',sig*.393,-.049,.55,.015,.018,.92,gold)
for z in (.087,1.012):B(v,r,'BeadedRail',0,-.05,z,.793,.019,.018,gold)
for i,(x,z) in enumerate([(x,z) for x in (-.466,.466) for z in (.19,.37,.55,.73,.91)]+[(-.25,1.048),(0,1.048),(.25,1.048)]):
    CY(v,r,'Socket',x,-.078,z,.035,.039,gold,'Y',10)
    CY(v,r,f'Vanity_Bulb_{i+1:02}',x,-.111,z,.027,.060,haute,'Y',12)
poly(v,r,'CarvedCrestBacking',[(-.415,1.066),(.415,1.066),(.39,1.122),(.29,1.156),(.12,1.153),(0,1.194),(-.12,1.153),(-.29,1.156),(-.39,1.122)],.095,wood,-.024,0)
for sig in (-1,1):scroll(v,r,'CrestVolute',sig*.248,-.07,1.122,-sig*.152,.042,d=.009)
CY(v,r,'CrestMedallion',0,-.065,1.129,.038,.041,gold,'Y',16)

v,r=add('CourtGate',5000,'侧院双门，净空 2.2×2.2 m')
for sig in (-1,1):
    B(v,r,'StoneJamb',sig*1.219,0,1.16,.238,.34,2.32,iv)
    B(v,r,'JambCap',sig*1.219,0,2.30,.28,.39,.18,iv)
    q=move(v,r,'Leaf_'+('L' if sig<0 else 'R')+'_Pivot',(sig*1.22,0,0))
    for dx in (.025,1.058):B(v,q,'GateStile',-sig*dx,0,1.091,.044,.055,2.142,iron)
    for z in (.087,.32,1.58,2.16):B(v,q,'GateRail',-sig*.546,0,z,1.09,.064,.044,iron)
    for i in range(7):
        dx=-sig*(.122+i*.141); B(v,q,'RolledBar',dx,0,1.118,.026,.03,2.023,iron,0)
        leaflet(v,q,dx,-.017,1.515,.02,gold)
    for i in range(3):
        for k in (-1,1):scroll(v,q,'ForgedVolute',-sig*(.21+i*.332),0,1.85,k*.155,-k*.17,iron,.021)
    for z in (.18,1.92):CY(v,q,'Bearing',sig*.004,-.015,z,.032,.143,gold,'Z',10)
    CY(v,q,'LatchBoss',-sig*1.03,-.035,1.08,.056,.045,gold,'Y',12)
    for part in q.children:
        if not part.name.startswith('Bearing'): part.location.x-=sig*.12
    K(q,'rotation_euler',(0,0,-sig*math.radians(97)))
B(v,r,'ClearLintel',0,0,2.31,2.20,.32,.22,iv)

v,r=add('MainCurtain',80000,'开合两套网格；拉幕中缝左右独立')
def drape(v,r,n,sig,state):
    nx,nz=58,14;vs=[]
    for j in range(nz+1):
        t=j/nz
        for i in range(nx+1):
            u=i/nx
            w=6.65 if state=='Closed' else 1.35+1.12*abs(t-.4)**.75
            x=sig*(u*w if state=='Closed' else 6.65-u*w)
            y=.10*math.cos(u*math.tau*(12 if state=='Closed' else 7)+.35*math.cos(t*math.pi))
            z=t*6.98+(.017 if state=='Closed' else .105)*math.sin(17*u)*math.cos(t*math.pi/2)
            vs.append((x,y,z))
    faces=[(j*(nx+1)+i,j*(nx+1)+i+1,(j+1)*(nx+1)+i+1,(j+1)*(nx+1)+i) for j in range(nz) for i in range(nx)]
    ob=mesh(n,vs,faces,vel,v,r,closed=False)
    ob['状态']=state
    return ob
for sig in (-1,1):
    side='Left' if sig<0 else 'Right'
    closed=move(v,r,'Closed_'+side+'_Move',(0,0,0))
    ob=drape(v,closed,'Curtain_Closed_'+side,sig,'Closed');K(ob,'hide_render',True)
    K(closed,'location',(sig*5.54,0,0))
    opened=move(v,r,'Open_'+side+'_State',(0,0,0))
    ob=drape(v,opened,'Curtain_Open_'+side,sig,'Open')
    for z in (2.86,2.90,2.94): rod(v,opened,'GatheringCord',(sig*5.25,-.112,z),(sig*6.66,-.111,z),.024,.025,gold,0)
    for i in range(8): CY(v,opened,'Tassel',sig*(5.25+i*.06),-.134,2.78,.019,.143,gold,'Z',8)
    for ob in opened.children: ob.hide_render=True;K(ob,'hide_render',False)
rod(v,r,'CurtainTrack',(-6.66,0,7.09),(6.66,0,7.09),.086,.12,iron,0)

v,r=add('StageTrap',5000,'台板齐平；盖板下翻，升降台下降 2.5 m')
for sig in (-1,1):
    B(v,r,'FlushJambX',sig*1.15,0,-.072,.1,2.40,.144,iron,0)
    B(v,r,'FlushJambY',0,sig*1.15,-.072,2.2,.10,.144,iron,0)
    B(v,r,'ShaftPanel',sig*1.153,0,-1.66,.104,2.4,3.04,cloth)
    B(v,r,'ShaftPanelBack',0,sig*1.153,-1.66,2.2,.104,3.04,wood)
    for sy in (-.79,.79):
        B(v,r,'LiftChannel',sig*1.099,sy,-1.47,.066,.16,2.74,iron)
        B(v,r,'LiftGuide',sig*1.053,sy,-1.468,.125,.049,2.716,gold)
q=move(v,r,'Hatch_Pivot',(0,1.224,-.06))
for i in range(12):B(v,q,'HatchPlank',0,-(i+.5)*.181,0,2.170,.179,.119,wood,.002)
for x in (-.9,.9):B(v,q,'HatchStiffener',x,-1.086,-.079,.12,2.13,.072,iron)
for part in q.children: part.location.y-=.135
for x in (-.813,.813): CY(v,q,'Hinge',x,0,0,.045,.52,gold,'X',12)
K(q,'rotation_euler',(math.radians(95),0,0));q.rotation_euler=(0,0,0);q.keyframe_insert('rotation_euler',frame=24)
q=move(v,r,'Lift_Platform_Move',(0,0,-.26))
B(v,q,'LiftBed',0,0,-.045,2.025,2.052,.088,iron)
for i in range(10):B(v,q,'PlatformPlank',0,(i-4.5)*.201,.013,2.01,.199,.031,wood,.001)
K(q,'location',(0,0,-2.76));q.keyframe_insert('location',frame=24)

v,r=add('PromptBox',2500,'台口台词提示舱；窥缝无玻璃')
pathpoly=[(-.69,0),(-.69,.20),(-.59,.54),(-.36,.78),(.36,.78),(.59,.54),(.69,.20),(.69,0),(.61,0),(.61,.20),(.51,.50),(.32,.69),(-.32,.69),(-.51,.50),(-.61,.20),(-.61,0)]
poly(v,r,'Hood',pathpoly,.81,wood,0,.007)
B(v,r,'Slit_Lower_Lip',0,.408,.394,1.19,.056,.048,gold)
B(v,r,'Slit_Upper_Lip',0,.408,.475,1.106,.056,.025,gold)
B(v,r,'Slit_Baffle',0,.407,.222,1.21,.048,.349,iron)
for sig in (-1,1): B(v,r,'BelowDeckSide',sig*.652,-.07,-.70,.075,1.09,1.40,wood)
B(v,r,'PromptSeat',0,-.318,-.76,.49,.27,.059,wood)
B(v,r,'PromptShelf',0,.31,-.33,1.26,.22,.053,wood)
B(v,r,'PromptCushion',0,-.31,-.71,.47,.24,.047,vel)
B(v,r,'LampShelf',.44,.327,-.24,.11,.11,.127,basse,.008)

v,r=add('WindMachine',3000,'后台蒙布滚筒及摇柄')
for sig in (-1,1):
    B(v,r,'TrestleFoot',sig*.53,0,.08,.14,1.1,.16,wood)
    for y in (-.41,.41):rod(v,r,'TrestleBrace',(sig*.53,y,.141),(sig*.53,0,.8),.11,.10,wood,.008)
    CY(v,r,'PillowBlock',sig*.53,0,.80,.109,.12,gold,'X',14)
q=move(v,r,'Drum_Crank_Pivot',(0,0,.80))
CY(v,q,'TensionedCanvas',0,0,0,.431,.92,cloth,'X',32)
for x in (-.466,-.425,.425,.466):
    CY(v,q,'BarrelHoop',x,0,0,.446,.035,wood,'X',24)
for i in range(10):
    t=i*math.tau/10;y=.429*math.sin(t);z=.429*math.cos(t)
    rod(v,q,'CanvasLath',(-.45,y,z),(.45,y,z),.022,.022,wood,0)
rod(v,q,'CrankArm',(.60,0,0),(.60,-.235,.13),.034,.034,iron)
CY(v,q,'TurnedCrankHandle',.704,-.235,.13,.033,.19,wood,'X',14)
K(q,'rotation_euler',(math.tau*.75,0,0))

v,r=add('ThunderSheet',1500,'后台悬挂铁板')
for sig in (-1,1):
    B(v,r,'SheetTrestle',sig*.69,0,.09,.12,.94,.18,wood)
    B(v,r,'SheetPost',sig*.69,0,1.025,.104,.115,2.026,wood)
B(v,r,'SheetCrossbeam',0,0,2.027,1.47,.13,.143,wood)
q=move(v,r,'Thunder_Sheet_Pivot',(0,0,1.949))
for x in (-.41,.41):hook(v,q,'HangingEye',x,0,-.07,.045,.083,.007,gold,10)
verts=[];faces=[]
for j in range(11):
    for i in range(13):
        u=i/12;t=j/10;x=(u-.5)*1.1;z=-.14-t*1.11
        verts.append((x,.022*math.sin(18*u+4*t)*(.37+.63*t),z+.012*math.sin(29*u)*t))
for j in range(10):
    for i in range(12):a=j*13+i;faces.append((a,a+1,a+14,a+13))
ob=mesh('OilCannedIron',verts,faces,iron,v,q,closed=False);mod=ob.modifiers.new('真实板厚','SOLIDIFY');mod.thickness=.0028
K(q,'rotation_euler',(.28,0,.12))

v,r=add('Metronome',800,'乐池节拍器')
outline=[(-.071,0),(.071,0),(.031,.233),(.024,.252),(-.024,.252),(-.031,.233)]
poly(v,r,'PyramidCase',outline,.104,wood,.012,.006)
poly(v,r,'GiltCaseReveal',[(-.058,.019),(.058,.019),(.02,.231),(-.02,.231)],.003,gold,-.045,.001)
poly(v,r,'DialWell',[(-.047,.028),(.047,.028),(.014,.219),(-.014,.219)],.003,iron,-.048)
for j in range(11):
    z=.061+j*.013
    B(v,r,'TempoMark',0,-.050,z,.052-j*.002,.002,.001,iv,0)
q=move(v,r,'Pendulum_Pivot',(0,-.057,.052))
rod(v,q,'RhythmRod',(0,0,-.012),(0,0,.182),.006,.006,gold,0)
B(v,q,'SlideWeight',0,-.006,.095,.027,.015,.026,steel,.002)
CY(v,r,'Winder',.070,.007,.049,.012,.045,gold,'X',12)
CY(v,r,'LowerBearing',0,-.063,.051,.014,.009,gold,'Y',12)
K(q,'rotation_euler',(0,.39,0))

v,r=add('LockerWall_RackBay',4000,'替换衣帽间第三格的独立柜格')
B(v,r,'BayBackPanel',0,.284,1.227,.839,.047,2.386,green)
for sig in (-1,1):
    B(v,r,'BayPilaster',sig*.425,0,1.208,.068,.647,2.416,wood)
for z in (.091,2.21,2.397):B(v,r,'BayMouldedShelf',0,0,z,.866,.652,.075,wood)
for i in range(4):
    z=.389+i*.502
    B(v,r,'InteriorShelf',0,.027,z-.22,.824,.566,.047,wood)
    B(v,r,'RaisedLockerDoor',0,-.284,z,.792,.057,.475,wood)
    for dx in (-.336,.336): B(v,r,'DoorBead',dx,-.318,z,.012,.011,.391,gold,0)
    for dz in (-.19,.19): B(v,r,'DoorBead',0,-.318,z+dz,.660,.011,.012,gold,0)
    for dz in (-.138,.138):CY(v,r,'DoorHinge',-.378,-.321,z+dz,.010,.106,gold,'Z',10)
    blank(B(v,r,'UnmarkedNumberPlate',.014,-.318,z+.108,.184,.016,.088,gold),.12,.045,'c7.locker.rackbay.'+str(i+1))
    blank_anchor(v,r,'c7.locker.rackbay.'+str(i+1),(.014,-.329,z+.108),.12,.045)
    CY(v,r,'LatchTurn',.273,-.334,z-.029,.034,.049,gold,'Y',12)
    for sig in (-1,1):leaflet(v,r,sig*.205,-.312,z+.107,.047)
B(v,r,'TransomBacking',0,-.283,2.301,.843,.058,.132,wood,0)
blank(B(v,r,'BlankTransom',0,-.310,2.297,.322,.028,.091,gold),.23,.046,'c7.locker.rackbay.header')

v,r=item('Mask',3,'prop:mask',1500,[.18,.047,.104],[.18,-.115,.43],[1,-12,-12],.104)
def mask_ring(sg,rad,sides=26,eyeborder=False):
    for i in range(sides):
        a=i*math.tau/sides; sn=math.sin(a);cs=math.cos(a)
        x=sg*(.042+((.032 if rad else .046)*cs))
        z=.053+(.013*sn*abs(sn)**.43 if rad else (.035 if sn>0 else .024)*sn)+sg*(x-sg*.042)*.28
        yy=-.021*(1-min(abs(x)/.091,1)**1.5)-.003*math.sin(a+.7)
        yield (x,yy,z)
for sg in (-1,1):
    n=26; outer=list(mask_ring(sg,False,n)); inner=list(mask_ring(sg,True,n))
    verts=outer+inner+[(x,y+.0022,z) for x,y,z in outer+inner]; faces=[]
    for i in range(n):
        j=(i+1)%n;faces.extend([(i,j,j+n,i+n),(i+2*n,i+3*n,j+3*n,j+2*n),(i,i+2*n,j+2*n,j),(i+n,j+n,j+3*n,i+3*n)])
    between=lambda A,B,t: [tuple(x+(y-x)*t for x,y in zip(a,b)) for a,b in zip(A,B)]
    vtx=outer+between(outer,inner,.10)+between(outer,inner,.88)+inner+[(x,y+.0022,z) for x,y,z in outer+inner]
    ff=[]; mm=[]
    for i in range(n):
        j=(i+1)%n
        for row in range(3):
            ff.append((row*n+i,row*n+j,(row+1)*n+j,(row+1)*n+i));mm.append(1 if row!=1 else 0)
        ff.extend([(4*n+i,5*n+i,5*n+j,4*n+j),(i,4*n+i,4*n+j,j),(3*n+i,3*n+j,5*n+j,5*n+i)]);mm.extend((0,1,1))
    mask=mesh('Colombina_ContouredCheek',vtx,ff,iv,v,r)
    mask.data.materials.append(gold)
    for f,m in zip(mask.data.polygons,mm):f.material_index=m
    pts=[]
    for i in range(12):
        t=i/11;a=t*math.tau*.87;f=1-.8*t;x=sg*(.055+.019*f*math.cos(a));z=.075+.009*f*math.sin(a);y=-.021*(1-(abs(x)/.091)**1.5)-.0047
        pts.append((x,y,z))
    scar=mesh('GiltVolute',[ (x,y,z+d) for x,y,z in pts for d in (-.0008,.0008)],[(2*i,2*i+2,2*i+3,2*i+1) for i in range(len(pts)-1)],gold,v,r,closed=False)
    ray=BVHTree.FromPolygons([Vector(x) for x in vtx],ff)
    for vv in scar.data.vertices:
        hit,_,_,d=ray.ray_cast(Vector((vv.co.x,-.09,vv.co.z)),Vector((0,1,0)),.19)
        if hit is not None:vv.co.y=hit.y-.00155
poly(v,r,'SoftBridge',[(-.018,.034),(0,.032),(.018,.034),(.017,.078),(0,.088),(-.017,.078)],.004,iv,-.020,0)
for i in range(2):
    ribbon=[]
    for j in range(12):
        t=j/11
        for dx in (-.0026,.0026): ribbon.append((.084+(.043+i*.020)*t+dx+.004*math.sin(15*t)+i*.005,.011+(.021+i*.007)*math.sin(2.6*t)+i*.003,.066-(.086+i*.014)*t+.006*math.sin(18*t+i)))
    mesh('SilkTie',ribbon,[(2*j,2*j+1,2*j+3,2*j+2) for j in range(11)],green,v,r,closed=False)

# 只复制上一轮需要精修的构造段，独立打包，不覆盖已验收源文件。
orig=p.read_text()
def reuse(begin,end,substitutions=()):
    part=orig.split(begin,1)[1].split(end,1)[0]
    part=begin+part
    for a,b in substitutions:part=part.replace(a,b)
    exec(compile(part,str(p),'exec'),globals())
reuse("v,r=item('Tag'", "v,r=item('Mask'",[("item('Tag'","item('Tag_Patina'"),("item('Programme'","item('Programme_Patina'"),("item('Score'","item('Score_Patina'"),("B(v,r,'Tag_Inset',0,-.0027,.044,.045,.0018,.043,iv,0)","B(v,r,'Tag_Inset',0,-.0027,.044,.045,.0018,.043,gold,0)"),("B(v,r,'Programme_EmptyCartouche',0,-.0007,.126,.106,.0018,.054,iv,0)","overrides.append((list(v.objects)[1],4,0,2))")])
reuse("v,r=item('Ticket'", "v,r=item('Gel'",[("item('Ticket'","item('Ticket_Patina'")])
# 调整纸纹；纹理内容不含文字，框中保留底纹区。
arr=np.empty(N*N*4,dtype=np.float32);alb.pixels.foreach_get(arr);arr=arr.reshape(N,N,4)
rng=np.random.default_rng(702)
fib=.066*rng.random(X.shape)*np.sin(X*175+Y*153)+.021*np.sin(Y*524+X*9)
edge=np.minimum.reduce([X,1-X,Y,1-Y])
patina=1-.17*np.exp(-edge*27)+fib-.13*np.exp(-abs(Y-(.487+.014*np.sin(9*X)))*112)
frame=edgex(.5,.5,.86,.86,.003)|edgex(.5,.5,.817,.817,.006)|edgex(.5,.62,.55,.22,.004)
orn=abs(((X-.5)/.13)**2+((Y-.30)/.083)**2-1)<.08
cres=((X-.507)**2+(Y-.30)**2<.042**2)&((X-.526)**2+(Y-.311)**2>.039**2)
perforation=(abs(Y-.208)<.008)&(np.mod(X*18,1)<.43)
tagc=R['Item_Tag_Patina'][1];
for ob in tagc.objects:
    if 'TiedCord' in ob.name: ob.location.z+=.011;ob.location.y+=.0019
    elif 'Eyelet' in ob.name:ob.location.y-=.0034
tilepat(4,patina*np.where(frame|orn|cres|perforation,.66,1));tilepat(6,patina*np.where(frame,.7,1))
scratch=(abs(Y-(.39+X*.53))<.003)&(X>.36)&(X<.89)
scratch|=(abs(Y-(.72-X*.198))<.004)&(X>.16)&(X<.49)
tilepat(10,(1+.07*np.sin(X*12+Y*15))*np.where(scratch,1.27,1))
alb.unpack(method='REMOVE');alb.pixels.foreach_set(arr.reshape(-1));alb.save();alb.pack()
for o in list(R['Item_Ticket_Patina'][1].objects):
    if o.type=='MESH' and ('PerforationDash' in o.name or 'BlankAreaRule' in o.name):bpy.data.objects.remove(o,do_unlink=True);continue
    if o.type=='MESH' and 'Stock' in o.name: overrides.append((o,4,0,2))
    if 'Blank' in o.name or 'TextField' in o.name:
        if o.type=='MESH': o.data.materials[0]=paper

reuse("v,r=item('Gel'", "v,r=item('Baton'",[("item('Gel'","item('Gel_Patina'")])
for x in (-.098,.098):B(v,r,'Gel_PressStrip',x,-.007,.125,.007,.004,.213,gold,0)
for x in (-.036,.036): rod(v,r,'Gel_HandleRiser',(x,0,.245),(x,0,.274),.008,.008,iron,0)
rod(v,r,'Gel_LiftHandle',(-.036,0,.274),(.036,0,.274),.012,.012,iron,0)
overrides.extend((o,10,0,2) for o in v.objects if 'RuntimePane' in o.name)
reuse("v,r=new('StageManagerDesk'", "v,r=new('PinRail'",[(".444,.022,1.49",".444,.017,1.49"),(".444,.055,1.49,.037",".444,.055,1.49,.031"),("'StageManagerDesk'","'StageManagerDesk_Patina'"),("Cue_{i}","Bulb_{i}"),("213,.034,.061,wood","213,.034,.061,gold")])
for x in (-.39,-.13,.13,.39):
    path(v,r,'ClothBoundWiring',[(x,.292,1.129),(x,.352,.98),(x,.370,.78+(x+.5)*.102),(.32,.374,.78+(x+.5)*.102)],.015,iron)
B(v,r,'TerminalJunctionBox',.33,.31,.84,.31,.128,.141,iron)
B(v,r,'BlankNameplate',-.31,-.269,1.044,.269,.013,.056,gold)
blank_anchor(v,r,'c7.stage.desk.label',(-.31,-.280,1.044),.202,.031)
B(v,r,'PromptBook',-.27,.264,1.21,.28,.164,.027,paper)
B(v,r,'BookSpine',-.414,.265,1.213,.018,.168,.041,green)
B(v,r,'SpringClip',-.27,.316,1.226,.103,.022,.010,gold,0)

v,r=add('SceneryWagon_Patina',6000,'景片车，承托槽、收紧带和脚轮刹车')
for side in (-1,1):
    x=side*.48
    for y in (-.44,.44):
        q=move(v,r,'Wheel_Pivot',(x,y,.143))
        CY(v,q,'CastWheel',0,0,0,.143,.079,iron,'X',24)
        CY(v,q,'WheelRim',side*.037,0,0,.111,.019,iron,'X',22)
        CY(v,q,'BronzeHub',side*.054,0,0,.042,.045,gold,'X',16)
        CY(v,q,'AxleNut',side*.083,0,0,.023,.022,iron,'X',8)
        for dx in (-.063,.063):
            B(v,r,'CastFork',x+dx,y+.023,.235,.032,.147,.139,iron,.008)
        CY(v,r,'CasterSwivel',x,y+.034,.291,.076,.025,iron,'Z',16)
        if y<0:
            rod(v,r,'WheelBrake',(x+side*.038,y-.034,.246),(x+side*.064,y-.083,.259),.032,.020,gold,.004)
            B(v,r,'BrakeTread',x+side*.064,y-.101,.263,.068,.068,.020,iron,.004)
    B(v,r,'ShockRail',x,.010,.327,.118,1.18,.105,iron,.009)
    for y in (-.545,.55):
        B(v,r,'RubRailBumpers',x,y,.348,.153,.090,.112,iron,.018)
    for y in (-.407,.409):
        CY(v,r,'DeckBoltHead',x,y,.404,.018,.011,gold,'Z',8)

for i in range(9):
    B(v,r,'DingedDeckPlank',(i-4)*.123,0,.356+.0005*(i%3),.119,1.125,.083,wood,.009)
for y in (-.29,.29):
    B(v,r,'DeckTransom',0,y,.291,1.09,.093,.056,iron,.005)

# Both lower stiles rest on the rubber-lined heel channel. The rear fixed frame takes compression.
B(v,r,'HeelChannel',0,.338,.416,1.064,.163,.053,iron,.010)
B(v,r,'HeelChannelLiner',0,.333,.450,1.010,.100,.022,green,.006)
for y in (.258,.414):
    B(v,r,'HeelChannelLips',0,y,.456,1.067,.026,.071,iron,.007)
B(v,r,'CanvasReverse',0,.332,.948,1.002,.024,1.011,cloth,.004)
for side in (-1,1):
    x=side*.501
    B(v,r,'FlatWoodStile',x,.340,.952,.059,.070,1.028,wood,.007)
    B(v,r,'StandSocket',side*.522,.388,.433,.112,.137,.095,iron,.010)
    B(v,r,'Upright',side*.522,.390,.949,.071,.096,1.179,wood,.008)
    rod(v,r,'TriangulatedStake',(side*.517,-.377,.414),(side*.522,.366,1.281),.064,.058,iron,.005)
    for yy,z in ((-.374,.429),(.367,1.268)):
        CY(v,r,'StakePivotFastener',side*.554,yy,z,.021,.017,gold,'X',12)
    for z in (.582,1.347):
        CY(v,r,'FlatFrameFastener',x,.384,z,.016,.021,iron,'Y',10)
for z in (.457,.933,1.449):
    B(v,r,'RearFrameRail',0,.366,z,1.029,.067,.066,wood,.006)
rod(v,r,'CanvasReverseBrace',(-.478,.400,.485),(.478,.400,1.418),.063,.054,wood,.005)

# The raised push bar leaves the loaded flat in the channel while the dolly is steered.
for side in (-1,1):
    x=side*.462
    path(v,r,'WagonPushHandle',[(x,-.469,.395),(x,-.497,.778),(x,-.490,1.076),
         (side*.418,-.482,1.138)],.044,iron)
path(v,r,'WagonPushGrip',[(-.418,-.482,1.138),(.418,-.482,1.138)],.053,iron)
path(v,r,'WagonWrappedGrip',[(-.245,-.482,1.138),(.245,-.482,1.138)],.061,cloth)

# One taut strap passes around the flat and behind the stand, with a keeper on the service side.
B(v,r,'FrontWebbing',0,.297,1.127,1.059,.014,.049,cloth,.003)
B(v,r,'RearWebbing',0,.449,1.127,1.060,.014,.049,cloth,.003)
for x in (-.534,.534):
    B(v,r,'WebbingTurn',x,.373,1.127,.019,.161,.049,cloth,.004)
B(v,r,'StrapTail',.227,.467,1.127,.217,.014,.043,cloth,.003)
for x in (.107,.227):
    B(v,r,'StrapBuckleBars',x,.463,1.127,.015,.031,.072,gold,.004)
for z in (1.094,1.159):
    B(v,r,'StrapBuckleRims',.167,.463,z,.106,.031,.013,gold,.004)
B(v,r,'StrapBuckleTongue',.170,.483,1.127,.095,.015,.011,gold,.003)
blank(B(v,r,'BlankStockPlate',.312,.407,1.386,.174,.014,.071,gold),.127,.043,'c7.scenery.stock')

s.frame_set(1)
s.timeline_markers.clear()
s.timeline_markers.new('待机',frame=1);s.timeline_markers.new('动作到位',frame=50)
for key,(c,v,k,r) in R.items():
    for o in v.objects:
        for md in o.modifiers:
            if md.type=='BEVEL':
                md.segments=1
                if key in {'ServiceBell','Metronome','WindMachine','CourtGate','VanityMirror','StageTrap'} and md.width<.004:o.modifiers.remove(md);break
    cp.prepared(list(v.objects))
    for o in list(v.objects):
        if o.type=='MESH' and o.name.startswith('OilCannedIron'):
            me=o.data
            for f in me.polygons:
                ax=max(range(3),key=lambda k:abs(f.normal[k])); a,b=[k for k in range(3) if k!=ax]
                for vi,li in zip(f.vertices,f.loop_indices):
                    pp=me.vertices[vi].co
                    me.uv_layers[0].data[li].uv=(.625+math.atan(pp[a]*2)*.062,.125+math.atan(pp[b]*2)*.062)
    for o in v.objects:
        if o.type=='MESH' and o.get('c7_cabinet_front_uv'):
            stage_cabinet.set_front_uv(o)
    specs['SM_C7_'+key]=(r,list(v.objects))
    meta[key]['活动节点']=[o.name for o in v.objects if o.type=='EMPTY' and (o.name.endswith('_Pivot') or o.name.endswith('_Move'))]
for ob,tile,a,b in overrides:
    me=ob.data;uv=me.uv_layers[0];vs=[v.co for v in me.vertices]
    x0=min(p[a] for p in vs);x1=max(p[a] for p in vs);y0=min(p[b] for p in vs);y1=max(p[b] for p in vs)
    for f in me.polygons:
        if abs(f.normal.y)<.6:continue
        for vi,li in zip(f.vertices,f.loop_indices):
            pp=vs[vi];u=(pp[a]-x0)/max(x1-x0,1.e-8);w=(pp[b]-y0)/max(y1-y0,1.e-8)
            uv.data[li].uv=((tile%4+.045+u*.91)/4,(tile//4+.045+w*.91)/4)
# 几何接触遮蔽，存到线性顶点色。AO 是本地件的静置状态，不烘进原剧院。
from mathutils.bvhtree import BVHTree
for key,(r,objects) in specs.items():
    obs=[x for x in objects if x.type=='MESH']; bpy.context.view_layer.update()
    vs=[]; fs=[]
    for o in obs:
        start=len(vs); vs.extend(o.matrix_world@vv.co for vv in o.data.vertices)
        fs.extend(tuple(start+i for i in f.vertices) for f in o.data.polygons)
    tree=BVHTree.FromPolygons(vs,fs)
    extent=cp.bbox(obs); ds=max(.006,min(.24,max(q-p for p,q in zip(*extent))*.12))
    for o in obs:
        me=o.data; cattr=me.color_attributes.new(name='AO',type='BYTE_COLOR',domain='CORNER')
        mat3=o.matrix_world.to_3x3()
        for f in me.polygons:
            n=(mat3@f.normal).normalized()
            U=n.cross(Vector((0,0,1)) if abs(n.z)<.87 else Vector((0,1,0))).normalized(); V=n.cross(U)
            rays=[(n*.68+(U*math.cos(a)+V*math.sin(a))*.73).normalized() for a in (0,1.57,3.14,4.71)]
            mid=o.matrix_world@f.center
            def ao(point):
                value=0
                for ray in rays:
                    hit,normal,index,d=tree.ray_cast(point+n*.0011,ray,ds)
                    if hit is not None:value+=.13*(1-d/ds)
                return value
            center=ao(mid)
            for vi,li in zip(f.vertices,f.loop_indices):
                point=o.matrix_world@me.vertices[vi].co; depth=ao(mid*.08+point*.92)
                k=1-.25*center-.75*depth;cattr.data[li].color=(k,k,k,1)
for m in set(m for r,obs in specs.values() for o in obs if o.type=='MESH' for m in o.data.materials if m):
    nt=m.node_tree; b=next(n for n in nt.nodes if n.type=='BSDF_PRINCIPLED')
    socket=b.inputs['Base Color']
    if not socket.is_linked: continue
    source=socket.links[0].from_socket
    att=nt.nodes.new('ShaderNodeVertexColor');att.layer_name='AO'
    mix=nt.nodes.new('ShaderNodeMixRGB');mix.blend_type='MULTIPLY';mix.inputs[0].default_value=1
    nt.links.new(source,mix.inputs[1]);nt.links.new(att.outputs['Color'],mix.inputs[2]);nt.links.new(mix.outputs[0],socket)

sys.path.insert(0, str(base))
from stage_manager_desk import refine as refine_stage_manager_desk
desk_root, _ = specs["SM_C7_StageManagerDesk_Patina"]
desk_collection = bpy.data.collections["StageManagerDesk_Patina_VIS"]
opera_library = base.parent/"OperaReference/C7_OperaReference.blend"
refine_stage_manager_desk(desk_collection,desk_root,opera_library)
specs["SM_C7_StageManagerDesk_Patina"] = (desk_root,list(desk_collection.objects))

from central_curtain import refine as refine_central_curtain
curtain_root, _ = specs["SM_C7_MainCurtain"]
curtain_collection = bpy.data.collections["MainCurtain_VIS"]
refine_central_curtain(curtain_collection, base.parent/"OperaReference/C7_OperaReference.blend")
specs["SM_C7_MainCurtain"] = (curtain_root, list(curtain_collection.objects))

for key,(r,obs) in specs.items():
    qa=cp.info(obs); dim=[round(i-j,4) for j,i in zip(*qa['bounds_m'])]
    meta[key[6:]].update(尺寸米=dim,面数=qa['triangles'],预算=limits[key],材质=qa['materials'],通过=qa['triangles']<=limits[key])
for key,n,p0,d,follow in [
 ('LockerWall_RackBay','衣帽间架',(0,0,1.2),(.91,.65,2.4),None),
 ('LightCabinet','灯柜底壳',(0,0,.75),(1.18,.61,1.37),None),
 ('CourtGate','左扇',(.67,0,1.1),(1.1,.07,2.2),'Leaf_L_Pivot'),('CourtGate','右扇',(-.67,0,1.1),(1.1,.07,2.2),'Leaf_R_Pivot'),
 ('StageTrap','上缘舱盖',(0,-1.225,0),(2.17,2.17,.12),'Hatch_Pivot'),('StageTrap','升降台',(0,0,.0),(2.025,2.052,.11),'Lift_Platform_Move'),
 ('WindMachine','底架',(0,0,.38),(1.18,1.1,.76),None),('ThunderSheet','架子',(0,0,1.02),(1.47,.94,2.04),None),
 ('SceneryWagon_Patina','车底',(0,0,.27),(1.2,1.18,.48),None)]:
    proposal(key,n,p0,d,follow)
cp.js(base/'Budget.json',meta);cp.js(base/'collision_proposal.json',{'说明':'米，随动项按活动件局部，否则按 ROOT 局部。仅提案。','资产':col_suggestions})
cp.js(base/'CarryLooks_proposal.json',carry)
cp.materials_doc(base,set(m for r,obs in specs.values() for o in obs if o.type=='MESH' for m in o.data.materials if m))
bpy.context.preferences.filepaths.save_version=0
bpy.ops.file.pack_all()
f=base/'C7_Props2.blend'
bpy.ops.wm.save_as_mainfile(filepath=str(f),compress=True)
reports=cp.export_pack(base,specs)
print('BUDGET',[(k,d['面数'],d['预算']) for k,d in meta.items()],flush=True)
print('FBX',[(k,d['通过']) for k,d in reports.items()],flush=True)
