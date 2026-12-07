"""C7-01 道具生成：Blender 5.2，米制。-Y 是 Blender 正面，项目 FBX 导入后 +Z 向前。"""
import sys, os
from pathlib import Path
base=Path(__file__).resolve().parent
kit=base.parent/'OperaPuzzleKit'
legacy=kit/'build_opera_puzzle_kit.py'
sys.argv=sys.argv[:sys.argv.index('--')] if '--' in sys.argv else sys.argv
sys.argv+=['--',str(base.parent/'OperaReference/C7_OperaReference.blend'),str(base)]
exec(compile(legacy.read_text().split('# 01:')[0],str(legacy),'exec'),globals())
sys.path.insert(0,str(kit))
import c7_asset_pipeline as cp
cp.TILES[6]=('ScorePaper','D6C39B'); cp.TILES[13]=('TableLayout','4E2A20')
# 贴图制作：谱线与桌面轮廓都是纹理，不嵌文字、不另占材质槽。
orig_save=bpy.types.Image
A=cp.atlas(base); alb=A[0]
import numpy as np
arr=np.empty(alb.size[0]*alb.size[1]*4,dtype=np.float32); alb.pixels.foreach_get(arr)
N=alb.size[0]; T=N//4; arr=arr.reshape(N,N,4); Y,X=np.mgrid[:T,:T]/T
def tilepat(ix,factor):
    xi,yi=ix%4*T,ix//4*T; arr[yi:yi+T,xi:xi+T,:3]*=factor[:,:,None]
staves=np.zeros_like(X,dtype=bool)
for base_y in (.22,.415,.61,.78):
    for line in range(5): staves|=(abs(Y-(base_y+.017*line))<.003)&(X>.13)&(X<.88)
tilepat(6,np.where(staves,.46,1))
def edgex(x,y,w,h,d=.009):
    return ((abs(abs(X-x)-w/2)<d)&(abs(Y-y)<=h/2))|((abs(abs(Y-y)-h/2)<d)&(abs(X-x)<=w/2))
circle=(abs(((X-.23)/.115)**2+((Y-.51)/.245)**2-1)<.10)&(Y>.24)
line=edgex(.67,.54,.42,.09)|edgex(.48,.54,.025,.24)|edgex(.44,.54,.09,.075)
tilepat(13,np.where(circle|line|edgex(.5,.5,.84,.77,.006),1.72,1))
alb.unpack(method='REMOVE'); alb.pixels.foreach_set(arr.reshape(-1));alb.save();alb.pack()
wood=cp.mat('M_C7Puzzle_Walnut','Walnut',A)
gold=cp.mat('M_C7Puzzle_Brass','Brass',A,.68)
iron=cp.mat('M_C7Puzzle_Iron','Iron',A,.61)
paper=cp.mat('M_C7Puzzle_Paper','Cream',A)
iv=cp.mat('M_C7Puzzle_Ivory','Ivory',A)
gel=cp.mat('Gel','Glass',A,0,.44)
emit=cp.mat('M_C7Puzzle_Peach_Emit','Peach',A,0,1,.45)
glass=cp.mat('M_C7Puzzle_Glass','Glass',A,0,.22)
MATS=(wood,gold,iron,paper,iv,gel,emit,glass)
overrides=[]; specs={}; limits={}; meta={}; carry={}; col_suggestions={}
def new(key,pos,cap,desc):
    c,v,k,r=register(key,key,pos);r['用途']=desc;r['导出正向']='Unity +Z'
    specs['SM_C7_'+key]=(r,list())
    limits['SM_C7_'+key]=cap;meta[key]={'用途':desc}
    col_suggestions[key]=[]
    return v,r
def B(v,r,n,x,y,z,dx,dy,dz,m=wood,b=.005):
    return box(n,v,r,(x,y,z),(dx,dy,dz),m,b)
def CY(v,r,n,x,y,z,R,d,m=gold,axis='Y',N=12,bv=False):
    o=cyl(n,v,r,(x,y,z),R,d,m,axis,N)
    if not bv:o.modifiers.clear()
    return o
def rod(v,r,n,a,b,w,d,m=iron,bv=.002):
    ob=bar(n,v,r,a,b,w,d,m)
    if not bv:ob.modifiers.clear()
    return ob
def poly(v,r,n,points,d,m,y=0,b=0):
    return extr(n,v,r,points,d,m,y,b)
def hook(v,r,n,cx,cy,cz,rx,rz,th,m=gold,N=16,arc=1):
    vtx=[];f=[]
    for i in range(N+1):
        a=i*math.tau*arc/N
        for j in range(6):
            t=j*math.tau/6;vtx.append((cx+(rx+th*math.cos(t))*math.cos(a),cy+th*math.sin(t),cz+(rz+th*math.cos(t))*math.sin(a)))
    if arc==1:
        vtx=vtx[:-6]; rows=N
    else: rows=N+1;f += [tuple(range(5,-1,-1)),tuple(range(6*N,6*N+6))]
    for i in range(N):
        for j in range(6):
            f.append((6*i+j,6*i+(j+1)%6,6*((i+1)%rows)+(j+1)%6,6*((i+1)%rows)+j))
    return mesh(n,vtx,f,m,v,r)
def rivet(v,r,x,y,z,radius=.012):
    return CY(v,r,'BrassFastener',x,y,z,radius,.012,gold,'Y',8)
def move(v,r,n,at):
    q=empty(n,v,r,at,.095); q['用途']='活动件原点'; return q
def proposal(key,n,center,dims,follow=None):
    col_suggestions[key].append(dict(部件=n,中心=list(center),尺寸=list(dims),随动=follow))
def blank(o,w,h,k):
    o['text_area_m']=[w,h];o['text_key']=k;return o
def sym(v,r,x,y,z,sz=.04,m=gold):
    return mark('NotchedCrescent',v,r,x,y,z,sz,m=m)
def blank_anchor(v,r,key,xy,w,h):
    x,y,z=xy; a=empty('ANCHOR_RuntimeCopy',v,r,xy,.02);blank(a,w,h,key);return a
def paper_shape(v,r,n,w,h,dep,y=0,wave=.012,m=paper,nx=8):
    verts=[(-w/2+w*i/nx,y+wave*(i/nx-.5)**2+offset,z)
           for offset in (-dep/2,dep/2) for z in (0,h) for i in range(nx+1)]
    span=nx+1; f=[]
    for i in range(nx):
        f += [(i,i+1,span+i+1,span+i), (2*span+i,3*span+i,3*span+i+1,2*span+i+1),
              (i,2*span+i,2*span+i+1,i+1),(span+i,span+i+1,3*span+i+1,3*span+i)]
    f += [(0,span,3*span,2*span),(nx,2*span+nx,3*span+nx,span+nx)]
    return mesh(n,verts,f,m,v,r)
def item(name,i,kind,cap,dim,translation,rotation,peek_extent,copy=None):
    n='Item_'+name; v,r=new(n,(-5+i*1.43,-4,0),cap,'手持，可放入插槽')
    r['底面中心轴心']=True;r['示意尺寸_m']=dim
    viewpos=[0.,-peek_extent*.50,.35]
    carry[kind]={'fbx':'SM_C7_'+n+'.fbx','handOffset':translation,'handEuler':rotation,'inspectOffset':viewpos,'inspectScale':1.,'codePosition':None,'codeFontSize':None}
    if copy:
        k,h,w,x,y,z=copy; b=blank_anchor(v,r,k,(x,y,z),w,h)
        carry[kind].update(codePosition=[x,z,-y],codeFontSize=round(h*.73,4),text_area_m=[w,h])
    return v,r
# 可拿八件。标签使用尺寸元数据；所有可变编号由运行时绘制。
v,r=item('Tag',0,'tag',600,[.06,.004,.09],[.17,-.12,.39],[2,-10,-14],.105,('c7.item.tag.code',.024,.039,0,-.005,.046))
outline=[(-.026,0),(.026,0),(.03,.006),(.03,.073),(.021,.09),(-.021,.09),(-.03,.073),(-.03,.006)]
blank(poly(v,r,'Tag_BrassBody',outline,.004,gold,0,.001),.039,.024,'c7.item.tag.code')
B(v,r,'Tag_Inset',0,-.0027,.044,.045,.0018,.043,iv,0)
hook(v,r,'Tag_TiedCord',0,.0005,.090,.016,.015,.0014,iron,N=14)
CY(v,r,'Tag_Eyelet',0,-.0017,.083,.005,.006,gold,'Y',12)
v,r=item('Programme',1,'programme',400,[.148,.008,.210],[.19,-.17,.45],[3,-13,-13],.21,('c7.item.programme.title',.049,.105,0,-.009,.125))
for y,m,h in [(0,paper,.207),(.004,iv,.201),(.009,paper,.206)]:
    paper_shape(v,r,'Programme_Folio',.146,h,.002,y,.015,m,7)
B(v,r,'Programme_Fold',-.071,.005,.104,.006,.013,.203,wood,.0011)
for x in (-.062,.062): B(v,r,'Programme_CoverRule',x,.0019,.108,.0014,.0015,.186,gold,0)
B(v,r,'Programme_EmptyCartouche',0,-.0007,.126,.106,.0018,.054,iv,0)
v,r=item('Score',2,'score',300,[.208,.009,.279],[.19,-.2,.48],[2,-14,-15],.279,('c7.item.score.page',.019,.031,.079,-.007,.258))
o=paper_shape(v,r,'Score_CurledSheet',.208,.279,.0018,0,.036,paper,12);overrides.append((o,6,0,2))
v,r=item('Mask',3,'prop:mask',1500,[.18,.04,.104],[.18,-.115,.43],[1,-12,-12],.104)
def maskeye(sig):
    n=22; vv=[]; ff=[]
    H=.057; C=.041*sig
    for y in (-.008,.013):
        for outside in (False,True):
            for i in range(n):
                a=math.tau*i/n; xx=(.040 if outside else .029)*math.cos(a); zz=(.039 if outside else .012)*math.sin(a)
                vv.append((C+xx,y+.11*(abs(C+xx)-.049)**2,H+zz+sig*xx*.24))
    for i in range(n):
        j=(i+1)%n
        ff += [(i,j,n+j,n+i),(2*n+i,3*n+i,3*n+j,2*n+j),(i,2*n+i,2*n+j,j),(n+i,n+j,3*n+j,3*n+i)]
    mesh('Mask_CurvedShell',vv,ff,iv,v,r)
    hook(v,r,'Mask_GiltEyeRim',C,-.011,H,.0295,.014,.0018,gold,20)
for sig in (-1,1):maskeye(sig)
poly(v,r,'Mask_NoseBridge',[(-.019,.059),(0,.007),(.019,.059),(.013,.078),(-.013,.078)],.021,paper,-.013,.002)
for sig in (-1,1):
    CY(v,r,'Mask_RibbonPin',sig*.078,-.011,.06,.006,.009,gold,'Y',8)
    hook(v,r,'Mask_Ties',sig*.076,.011,.057,.011,.01,.0015,iron,12)
v,r=item('Sword',4,'prop:sword',1200,[.222,.047,.90],[.26,-.31,.58],[4,-18,-31],.36)
CY(v,r,'Sword_RoundedPommel',0,0,.019,.024,.038,gold,'Z',12)
CY(v,r,'Sword_WalnutGrip',0,0,.091,.016,.116,wood,'Z',12)
for z in (.046,.062,.078,.094,.110,.126):
    CY(v,r,'Sword_GripRib',0,0,z,.017,.005,iron,'Z',10)
poly(v,r,'Sword_WornCrosspiece',[(-.109,.166),(-.081,.143),(.081,.143),(.109,.166),(.096,.185),(.023,.173),(-.023,.173),(-.096,.185)],.033,gold,0,.003)
poly(v,r,'Sword_BluntPaintedWood',[(-.029,.159),(.029,.159),(.027,.845),(.019,.885),(0,.901),(-.019,.885),(-.027,.845)],.021,iron,0,.003)
poly(v,r,'Sword_SilverPaintFacet',[(-.011,.177),(.013,.177),(.011,.843),(0,.881),(-.009,.843)],.003,iv,-.0115,0)
v,r=item('Ticket',5,'ticket',200,[.07,.0012,.15],[.17,-.14,.38],[1,-14,-12],.15,('c7.item.ticket.seat',.026,.055,0,-.002,.098))
poly(v,r,'Ticket_Stock',[(-.035,0),(.035,0),(.035,.028),(.029,.035),(.035,.041),(.035,.147),(.032,.15),(-.032,.15),(-.035,.147),(-.035,.041),(-.029,.035),(-.035,.028)],.0012,paper)
for i in range(9): B(v,r,'Ticket_PerforationDash',-.027+i*.00675,-.0007,.035,.0031,.0003,.001,wood,0)
for z in (.068,.122): B(v,r,'Ticket_BlankAreaRule',0,-.00076,z,.052,.0004,.0013,gold,0)
v,r=item('Gel',6,'gel',400,[.25,.012,.25],[.21,-.19,.49],[1,-16,-14],.25)
for x in (-.116,.116): B(v,r,'Gel_FrameSide',x,0,.125,.018,.011,.25,iron,.001)
for z in (.009,.241): B(v,r,'Gel_FrameRail',0,0,z,.216,.011,.018,iron,.001)
B(v,r,'Gel_RuntimePane',0,0,.125,.222,.0024,.222,gel,0)
for x in (-.111,.111):
    for z in (.010,.240): CY(v,r,'Gel_Rivet',x,-.0058,z,.003,.0015,gold,'Y',8)
v,r=item('Baton',7,'baton',300,[.025,.025,.400],[.21,-.177,.425],[1,-15,-30],.24)
CY(v,r,'Baton_CorkHandle',0,0,.038,.0125,.076,wood,'Z',14)
CY(v,r,'Baton_BrassFerrule',0,0,.071,.0102,.015,gold,'Z',14)
def lathe2(v,r,n,rings,m,N=12):
    xyz=[(rr*math.cos(i*math.tau/N),rr*math.sin(i*math.tau/N),z) for z,rr in rings for i in range(N)]
    f=[tuple(range(N-1,-1,-1)),tuple(range((len(rings)-1)*N,len(rings)*N))]
    for j in range(len(rings)-1):
        f += [(j*N+i,j*N+(i+1)%N,(j+1)*N+(i+1)%N,(j+1)*N+i) for i in range(N)]
    return mesh(n,xyz,f,m,v,r)
lathe2(v,r,'Baton_WhiteTaper',[(.071,.0068),(.104,.0061),(.344,.003),(.400,.0011)],iv,N=12)

# 四件插槽外观：实际插槽位置由关卡数据决定。
v,r=new('LockerWall',(-5.9,0,0),4000,'衣帽间，五格一组，横向拼接')
for x in (-1.10,1.10): B(v,r,'Locker_Side',x,.105,.50,.065,.32,1,wood)
B(v,r,'Locker_Back',0,.239,.505,2.18,.055,.986,wood)
for z in (.048,.969):B(v,r,'Locker_Cap',0,.1,z,2.20,.322,.061,wood)
for i in range(4): B(v,r,'Locker_Divider',-.672+i*.448,.106,.529,.039,.276,.887,iron,.003)
for i in range(5):
    x=-.896+.448*i; h=move(v,r,f'Locker_Door_{i+1}_Pivot',(x-.19,-.065,.12))
    d=B(v,h,f'Locker_Door_{i+1}_Move',.187,-.008,.387,.369,.042,.777,wood)
    B(v,h,'Locker_DoorInset',.186,-.035,.39,.29,.015,.655,iron,.004)
    B(v,h,'Locker_BlankPlate',.185,-.049,.604,.16,.013,.078,gold,.004)
    blank_anchor(v,h,'c7.locker.code',( .185,-.057,.605),.117,.047)
    for z in (.19,.61): CY(v,h,'Locker_Hinge',.004,-.014,z,.015,.092,gold,'Z',10)
    hook(v,h,'Locker_TagHook',.291,-.064,.403,.016,.020,.004,gold,12, .76)
    CY(v,h,'Locker_HookBoss',.291,-.055,.425,.013,.022,gold,'Y',10)
    B(v,h,'Locker_LiveSlot_Emit',.187,-.045,.165,.095,.013,.010,emit,.001)
    for frame,z in [(1,0),(25,0),(50,-1.58),(76,-1.58),(96,0)]:
        h.rotation_euler.z=z;h.keyframe_insert(data_path='rotation_euler',index=2,frame=frame)
    empty(f'ANCHOR_Locker_Tag_{i+1}',v,r,(x+.10,-.116,.525),.07)
proposal('LockerWall','柜壳提案',(0,.09,.50),(2.23,.34,1.0))
v,r=new('TicketGate',(-2.85,0,0),4000,'检票柱带透明票槽，可接中空小栏')
for x in (-.48,.48):
    B(v,r,'TicketGate_PlatformFoot',x,.028,.039,.26,.34,.078,iron)
    CY(v,r,'TicketGate_BrassPost',x,.04,.50,.047,.88,gold,'Z',14)
    CY(v,r,'TicketGate_PostCap',x,.04,.95,.066,.047,gold,'Z',14)
rod(v,r,'TicketGate_Handrail',(-.48,.04,.887),(.48,.04,.887),.058,.047,gold)
for z in (.26,.43):rod(v,r,'TicketGate_SafetyRail',(-.465,.053,z),(.465,.053,z),.024,.026,iron)
B(v,r,'TicketGate_SlotFoot',-.265,-.05,.728,.321,.28,.10,iron)
B(v,r,'TicketGate_DropBoxRear',-.265,.075,.882,.256,.034,.26,wood)
for x in (-.391,-.139): B(v,r,'TicketGate_DropBoxSide',x,-.033,.888,.027,.218,.261,iron)
B(v,r,'TicketGate_Window',-.265,-.139,.889,.225,.012,.192,glass,.002)
for y in (-.118,.027): B(v,r,'TicketGate_OpeningLip',-.265,y,1.035,.266,.117,.045,gold,.008)
for x in (-.366,-.164):B(v,r,'TicketGate_OpeningStop',x,-.045,1.036,.064,.052,.042,gold,.005)
B(v,r,'TicketGate_Accepted_Emit',-.265,-.152,.774,.09,.013,.018,emit,.001)
empty('ANCHOR_TicketVisibleInWindow',v,r,(-.265,-.112,.809),.08)
proposal('TicketGate','检票台柱体',(-.27,0,.74),(.31,.30,.62))
v,r=new('ConductorDesk',(0,0,0),4000,'替换乐池指挥台；有谱架和指挥棒托槽')
for x in (-.39,.39):
    B(v,r,'ConductorDesk_Foot',x,0,.051,.20,.59,.102,wood)
    B(v,r,'ConductorDesk_Trestle',x,.095,.48,.102,.122,.876,wood)
B(v,r,'ConductorDesk_LowerStretcher',0,.095,.307,.77,.085,.12,iron)
B(v,r,'ConductorDesk_ReadingShelf',0,.015,1.005,1.04,.607,.075,wood)
t=move(v,r,'ConductorDesk_ScoreSupport_Pivot',(0,-.105,1.048))
t.rotation_euler.x=.53
B(v,t,'ConductorDesk_ScorePanel_Move',0,.223,.018,.98,.443,.056,wood)
B(v,t,'ConductorDesk_BrassClampingLedge',0,.014,.048,.948,.035,.071,gold)
for x in (-.266,.266):
    B(v,r,'ConductorDesk_BatonCradle',x,-.239,1.061,.046,.097,.038,iron)
for z in (1.052,):B(v,r,'ConductorDesk_BatonDock_Emit',0,-.222,z,.51,.014,.009,emit,.002)
empty('ANCHOR_BatonTray',v,r,(0,-.246,1.082),.08)
empty('ANCHOR_ScoreRest',v,t,(0,.146,.055),.08)
proposal('ConductorDesk','可推移范围待定',(0,0,.53),(1.04,.60,1.06))
v,r=new('PropTable',(2.9,0,0),4000,'后台道具桌，贴图轮廓指明道具回位')
for i,x in enumerate((-.68,.68)):
    for y in (-.267,.267):
        B(v,r,'PropTable_TaperFoot',x,y,.447,.103,.106,.88,wood)
        B(v,r,'PropTable_IronCap',x,y,.065,.111,.114,.093,iron,.003)
for y in (-.281,.281):B(v,r,'PropTable_LongApron',0,y,.767,1.36,.070,.172,wood)
for x in (-.687,.687): B(v,r,'PropTable_EndApron',x,0,.766,.063,.485,.170,wood)
o=B(v,r,'PropTable_OutlineMapped',0,0,.903,1.55,.675,.080,wood,.012);overrides.append((o,13,0,1))
for x in (-.42,.42):
    for y in (-.287,.287):CY(v,r,'PropTable_CornerStud',x,y,.944,.014,.009,gold,'Z',10)
empty('ANCHOR_PropMask',v,r,(-.42,.045,.95),.08);empty('ANCHOR_PropSword',v,r,(.23,0,.95),.08)
proposal('PropTable','桌面',(0,0,.904),(1.55,.675,.08))
# 四件原地机关。配色与 FlyControl 共享木、黑铁、铜，符号不依赖红色。
v,r=new('StageManagerDesk',(-5.3,3.7,0),6000,'右侧台监督台：四根拨杆、四枚灯、对讲话筒')
for x in (-.51,.51):
    B(v,r,'StageDesk_IronFoot',x,.01,.059,.215,.608,.118,iron)
    B(v,r,'StageDesk_WalnutSide',x,.10,.561,.103,.46,.991,wood)
    rod(v,r,'StageDesk_Gusset',(x,-.18,.19),(x,.015,.86),.050,.081,iron)
B(v,r,'StageDesk_LowerShelf',0,.07,.28,1.075,.39,.081,wood)
B(v,r,'StageDesk_WalnutCase',0,.04,1.026,1.22,.615,.205,wood,.017)
B(v,r,'StageDesk_BurnishedControlField',0,.04,1.141,1.145,.532,.055,iron,.010)
for i,x in enumerate((-.39,-.13,.13,.39),1):
    B(v,r,'StageDesk_SwitchGate',x,-.087,1.18,.137,.177,.025,gold,.006)
    B(v,r,'StageDesk_Recess',x,-.088,1.192,.041,.149,.013,iron,.004)
    p=move(v,r,f'StageDesk_Lever_{i}_Pivot',(x,-.081,1.194))
    rod(v,p,f'StageDesk_Lever_{i}_Move',(0,0,0),(0,.019,.213),.031,.037,iron)
    CY(v,p,f'StageDesk_Lever_{i}_Grip_Move',0,.025,.213,.034,.061,wood,'X',10)
    for frame,val in ((1,-.30),(25,-.30),(48,.61),(72,.61),(96,-.30)):
        p.rotation_euler.x=val;p.keyframe_insert(data_path='rotation_euler',index=0,frame=frame)
    CY(v,r,'StageDesk_CueBezel',x,.143,1.178,.042,.033,gold,'Z',12)
    CY(v,r,f'StageDesk_Cue_{i}',x,.143,1.20,.030,.018,emit,'Z',12)
    B(v,r,'StageDesk_EmptyLegend',x,-.234,1.171,.143,.056,.009,gold,.003)
    blank_anchor(v,r,f'c7.stage.lever.{i}',(x,-.232,1.184),.103,.033)
# 月牙面朝演员方向，话筒由一根连续鹅颈接回底座。
sym(v,r,0,-.27,1.023,.049,gold)
CY(v,r,'StageDesk_TalkbackBase',.509,.138,1.193,.071,.053,iron,'Z',14)
profile=[(.509,.139,1.22),(.509,.153,1.33),(.489,.128,1.447),(.447,.071,1.489)]
for a,b in zip(profile,profile[1:]):rod(v,r,'StageDesk_TalkbackStem',a,b,.024,.028,iron)
CY(v,r,'StageDesk_TalkbackHead',.444,.055,1.49,.037,.073,iron,'Y',14)
CY(v,r,'StageDesk_TalkbackRim',.444,.022,1.49,.038,.019,gold,'Y',14)
proposal('StageManagerDesk','监督台底座',(0,0,.58),(1.22,.61,1.16))
v,r=new('PinRail',(-2.40,3.7,0),6000,'侧台拉绳栏；五根独立调绳轴')
for x in (-.557,.557):
    B(v,r,'PinRail_FloorShoe',x,.043,.062,.201,.43,.124,iron)
    B(v,r,'PinRail_WalnutUpright',x,.078,1.19,.107,.143,2.31,wood)
    rod(v,r,'PinRail_KneeBrace',(x,-.086,.15),(x,.019,.83),.058,.073,iron)
for z,d in ((.25,.122),(1.08,.13),(2.30,.145)):
    B(v,r,'PinRail_Rack',0,.075,z,1.162,.158,d,wood,.01)
for i,x in enumerate((-.43,-.215,0,.215,.43),1):
    CY(v,r,'PinRail_BelayingPinSleeve',x,-.017,1.10,.029,.074,gold,'Z',10)
    CY(v,r,'PinRail_BelayingPin',x,-.017,1.16,.020,.220,wood,'Z',10)
    CY(v,r,'PinRail_UpperGuide',x,-.005,2.251,.043,.05,iron,'Y',12)
    p=move(v,r,f'PinRail_Line_{i}_Pivot',(x,-.032,1.29))
    B(v,p,f'PinRail_Line_{i}_Move',0,0,.44,.017,.021,1.04,paper,.002)
    hook(v,p,'PinRail_RopeBight_Move',0,-.014,-.04,.042,.058,.008,paper,14,.74)
    B(v,p,'PinRail_RopeEnd_Move',.0,-.015,-.093,.028,.025,.081,gold,.003)
    for frame,z in [(1,1.29),(25,1.29),(48,.79),(72,.79),(96,1.29)]:
        p.location.z=z;p.keyframe_insert(data_path='location',index=2,frame=frame)
    B(v,r,'PinRail_WidthGuide',x,-.052,.988,.072,.024,.088,iron,.003)
    if i==3:sym(v,r,x,-.064,.983,.021,gold).modifiers.clear()
    else:B(v,r,'PinRail_HoldMark',x,-.065,.981,.031,.012,.008,gold,.001)
proposal('PinRail','栏杆底座',(0,.057,.64),(1.23,.46,1.29))
v,r=new('FollowSpot',(1.14,3.7,0),6000,'上层楼座追光灯，两轴灯头和可见色片槽')
for i in range(3):
    a=math.tau*i/3+math.pi/6; x,y=.53*math.cos(a),.53*math.sin(a)
    rod(v,r,'FollowSpot_TripodLeg',(x,y,.076),(x*.22,y*.22,.79),.070,.080,iron)
    CY(v,r,'FollowSpot_TripodShoe',x,y,.057,.074,.114,iron,'Z',12)
CY(v,r,'FollowSpot_CenterColumn',0,0,.79,.063,1.25,iron,'Z',16)
for z in (.559,1.05,1.359):CY(v,r,'FollowSpot_ColumnCollar',0,0,z,.078,.063,gold,'Z',14)
p=move(v,r,'FollowSpot_Yaw_Pivot',(0,0,1.41))
B(v,p,'FollowSpot_ForkBridge',0,0,.032,.515,.171,.078,iron)
for x in (-.23,.23):
    B(v,p,'FollowSpot_ForkUpright',x,0,.219,.061,.112,.425,iron)
    CY(v,p,'FollowSpot_TiltKnob',x*1.12,0,.409,.075,.079,gold,'X',16)
h=move(v,p,'FollowSpot_Head',(0,0,.409))
for y,rr,d,ma in [(.022,.192,.467,iron),(-.213,.183,.046,gold),(.235,.167,.114,wood),(-.277,.159,.114,iron),(-.341,.184,.05,gold),(-.365,.151,.02,glass),(-.372,.094,.013,emit)]:
    CY(v,h,'FollowSpot_Head_Move',0,y,0,rr,d,ma,'Y',24,y in (-.213,-.341))
for x in (-.134,.134): B(v,h,'FollowSpot_GelSlideGuide_Move',x,-.320,0,.031,.043,.268,iron,.004)
B(v,h,'FollowSpot_GelSlideStop_Move',0,-.321,-.133,.273,.043,.023,gold,.004)
empty('ANCHOR_FollowSpot_Gel',v,h,(0,-.328,-.125),.075)
for frame,yaw,tilt in ((1,0,-.05),(40,.31,.22),(76,-.24,-.23),(96,0,-.05)):
    p.rotation_euler.z=yaw;h.rotation_euler.x=tilt
    p.keyframe_insert(data_path='rotation_euler',index=2,frame=frame);h.keyframe_insert(data_path='rotation_euler',index=0,frame=frame)
proposal('FollowSpot','脚架范围',(0,0,.10),(1.07,1.07,.20))
v,r=new('SceneryWagon',(4.84,3.7,0),6000,'可推景片车，方底、直立储架，面板可换贴图')
for x in (-.468,.468):
    for y in (-.455,.455):
        p=move(v,r,'SceneryWagon_Wheel_Pivot',(x,y,.103))
        CY(v,p,'SceneryWagon_Wheel_Move',0,0,0,.103,.077,iron,'X',16)
        CY(v,p,'SceneryWagon_WheelHub_Move',math.copysign(.041,x),0,0,.039,.024,gold,'X',14)
        B(v,r,'SceneryWagon_CasterFork',x,y,.207,.107,.158,.095,iron,.008)
B(v,r,'SceneryWagon_FlatDeck',0,0,.261,1.19,1.18,.084,wood,.014)
for x in (-.58,.58):
    B(v,r,'SceneryWagon_RubRail',x,0,.287,.085,1.195,.103,iron,.008)
    B(v,r,'SceneryWagon_Stake',x*.85,.402,.815,.084,.128,1.123,wood,.008)
    rod(v,r,'SceneryWagon_HingeBrace',(x*.85,.349,.865),(x*.85,-.284,.318),.066,.073,iron)
B(v,r,'SceneryWagon_TopHandle',0,.405,1.383,1.077,.089,.075,wood,.011)
B(v,r,'SceneryWagon_ReplaceableFlat',0,.358,.849,.937,.076,1.083,paper,.004)
for z in (.44,1.25):B(v,r,'SceneryWagon_FlatRail',0,.296,z,1.003,.072,.066,wood,.006)
for x in (-.49,.49):
    for z in (.43,1.25):rivet(v,r,x,.289,z)
proposal('SceneryWagon','推动方底',(0,0,.24),(1.20,1.20,.47))

# 写入建议值与独立模型包，先验证预算，再作相机审图。
carry['prop:sword']['inspectScale']=.30
carry['prop:sword']['inspectOffset'][1]=-.135
carry['baton']['inspectScale']=.67
carry['baton']['inspectOffset'][1]=-.134
s.frame_set(1)
s.timeline_markers.clear()
for n,f in [('闭门及待机',1),('动作开始',25),('动作到位',50),('保持',76),('复位',96)]: s.timeline_markers.new(n,frame=f)
for key,(c,v,k,r) in R.items():
    if key.startswith('Item_') or key=='LockerWall':
        for o in v.objects:
            for md in o.modifiers:
                if md.type=='BEVEL':md.segments=1
    cp.prepared(list(v.objects))
    specs['SM_C7_'+key]=(r,list(v.objects))
    meta[key]['活动轴心']=[o.name for o in v.objects if o.type=='EMPTY' and ('Pivot' in o.name or 'FollowSpot_Head' in o.name)]
# New staves / paint silhouettes use a specific trim tile, no extra exported material.
for ob,tile,a,b in overrides:
    me=ob.data; uv=me.uv_layers[0]
    vs=[v.co for v in me.vertices]; x0=min(p[a] for p in vs);x1=max(p[a] for p in vs);y0=min(p[b] for p in vs);y1=max(p[b] for p in vs)
    candidates=[f for f in me.polygons if (f.normal.y<-.6 if b==2 else f.normal.z>.6)]
    for f in candidates:
        for vi,li in zip(f.vertices,f.loop_indices):
            p=vs[vi];u=(p[a]-x0)/(x1-x0);w=(p[b]-y0)/(y1-y0)
            uv.data[li].uv=((tile%4+.04+u*.92)/4,(tile//4+.04+w*.92)/4)
for k,(r,obs) in specs.items():
    a=cp.info(obs); dim=[round(i-j,4) for j,i in zip(*a['bounds_m'])]
    meta[k[6:]].update(尺寸米=dim,面数=a['triangles'],预算=limits[k],材质=a['materials'],轴心='根点底面中央；Blender -Y 为正面')
cp.js(base/'Budget.json',meta)
cp.js(base/'CarryLooks_proposal.json',{'说明':'依据契约 §5 的建议结构；handOffset / inspectOffset 为 Unity 镜头局部坐标米，Y 向上，Z 向前；handEuler 为度，kind:code 可覆盖 kind。','looks':carry})
cp.js(base/'collision_proposal.json',{'说明':'均为关卡作者参考，不进入 FBX。可拿小件无实体碰撞提案，只接收插槽交互。Blender ROOT 局部，米。','资产':col_suggestions})
cp.materials_doc(base,MATS)
bpy.context.preferences.filepaths.save_version=0
for m in list(bpy.data.materials):
    if m.users==0:bpy.data.materials.remove(m)
bpy.ops.file.pack_all()
for sc in bpy.data.screens:
    for aa in sc.areas:
        if aa.type=='VIEW_3D':
            aa.spaces.active.shading.color_type='MATERIAL'; aa.spaces.active.region_3d.view_location=(.2,0,1.2)
            aa.spaces.active.region_3d.view_distance=20
            aa.spaces.active.region_3d.view_rotation=Vector((5,-18,10)).to_track_quat('Z','Y')
bpy.ops.wm.save_as_mainfile(filepath=str(base/'C7_Props.blend'),compress=True)
reports=cp.export_pack(base,specs)
print('PROPS预算',[(k,d['面数'],d['预算']) for k,d in meta.items()],flush=True)
print('PROPS回读',[(k,d['通过']) for k,d in reports.items()],flush=True)
if os.environ.get('C7_NO_REVIEW'): raise SystemExit(0)
# 从源剧院链接建筑和原预览灯；不改源文件。所有新增摆放是这个审图场景的 Collection Instance。
import shutil
rv=base/'review';rv.mkdir(exist_ok=True)
rs=bpy.data.scenes.new('C7_试摆');bpy.context.window.scene=rs
wanted=['01_GrandFoyer','02_FoyerMezzanine','03_Stalls','04_PrivateBoxes','05_Vault','06_Stage','07_SalonsAndService','08_PublicAmenities','09_StreetBeyondGate','10_EastPublicAnnex','11_SceneryStore','12_GalleryAmenities','13_CirculationFinish','90_Preview']
with bpy.data.libraries.load(str(src),link=True) as (srcd,dst):dst.collections=[n for n in wanted if n in srcd.collections]
for cl in dst.collections:
    if cl:rs.collection.children.link(cl)
with bpy.data.libraries.load(str(kit/'C7_OperaPuzzleKit.blend'),link=True) as (srcd,kdst):kdst.collections=[n for n in srcd.collections if n=='C7_03_FlyControl_VIS']
layout=bpy.data.collections.new('C7_新道具试摆');rs.collection.children.link(layout)
studio=bpy.data.collections.new('C7_机位及补光');rs.collection.children.link(studio)
cam=link(bpy.data.objects.new('C7_PlayerEye',bpy.data.cameras.new('C7_PlayerEye')),studio);rs.camera=cam
def aim(o,at):o.rotation_euler=(Vector(at)-o.location).to_track_quat('-Z','Y').to_euler()
def lightarea(n,power,color,size):
    d=bpy.data.lights.new(n,'AREA');d.energy=power;d.color=color;d.shape='DISK';d.size=size
    return link(bpy.data.objects.new(n,d),studio)
fill=lightarea('C7_柔光',61,(1,.78,.58),1.2)
rim=lightarea('C7_冷边',31,(.52,.68,1),.75)
rs.world=bpy.data.worlds.new('C7_夜色');rs.world.use_nodes=True
rs.world.node_tree.nodes.get('Background').inputs[0].default_value=(.105,.137,.20,1)
rs.world.node_tree.nodes.get('Background').inputs[1].default_value=.30
rs.render.engine='CYCLES';rs.cycles.samples=6;rs.cycles.use_denoising=True;rs.render.use_persistent_data=True
rs.cycles.max_bounces=5;rs.cycles.diffuse_bounces=2;rs.cycles.glossy_bounces=2
rs.render.resolution_x=840;rs.render.resolution_y=494;rs.render.resolution_percentage=100
rs.render.image_settings.file_format='PNG';rs.render.threads_mode='FIXED';rs.render.threads=7
rs.view_settings.view_transform='AgX'
def inst(key,pos,angles=(0,0,0),scale=1):
    c,v,k,r=R[key]
    ob=link(bpy.data.objects.new('Review_'+key,None),layout);ob.instance_type='COLLECTION';ob.instance_collection=c
    ob.rotation_euler=angles;ob.scale=(scale,)*3
    ob.location=Vector(pos)-ob.rotation_euler.to_matrix()@(r.location*scale)
    return ob
def instkit(pos,rz):
    if not kdst.collections:return None
    cl=kdst.collections[0]
    rt=next(iter(cl.objects)).parent
    while rt.parent:rt=rt.parent
    ob=link(bpy.data.objects.new('Review_FlyControl',None),layout);ob.instance_type='COLLECTION';ob.instance_collection=cl
    ob.rotation_euler.z=rz;ob.location=Vector(pos)-ob.rotation_euler.to_matrix()@rt.location
    return ob
subset=set(filter(None,os.environ.get('C7_REVIEW_SET','').split(',')))
review_meta={}
def pose(p,at,lens,power=58):
    cam.location=p;aim(cam,at);cam.data.lens=lens
    b=(Vector(at)-cam.location).normalized()
    fill.location=cam.location+Vector((-.55,.17,.47));aim(fill,at);fill.data.energy=power
    rim.location=Vector(at)+Vector((.65,.31,1.15));aim(rim,at);rim.data.energy=power*.62
def render(n):
    rs.render.filepath=str(rv/(n+'.png'));bpy.ops.render.render(write_still=True)
def clear_inst():
    for o in list(layout.objects):bpy.data.objects.remove(o,do_unlink=True)
def pit_review_override():
    # 只在对照图的 after 临时隐藏指挥台原谱架；源模型及其链接保持不变。
    src_cl=next(c for c in dst.collections if c.name=='03_Stalls')
    after=bpy.data.collections.new('C7_Pit_仅审图替换')
    tags=('PitMusicStandPosts','PitStandFeet','PitMusicDesk','PitDeskLight','PitSheetMusic','PitScoreMarkings')
    for o in src_cl.objects:
        if o.type=='MESH' and any(t in o.name for t in tags):
            cpobj=o.copy(); cpobj.data=o.data.copy(); after.objects.link(cpobj)
            bm=bmesh.new(); bm.from_mesh(cpobj.data)
            dead=[v for v in bm.verts if abs(v.co.x)<.285 and abs(v.co.y-42.41)<.259]
            bmesh.ops.delete(bm,geom=dead,context='VERTS');bm.to_mesh(cpobj.data);bm.free()
        else: after.objects.link(o)
    rs.collection.children.unlink(src_cl);rs.collection.children.link(after)
    return src_cl,after
def pair(n,p,at,lens,opts,power=58,k=None):
    if subset and n not in subset:return
    clear_inst();pose(p,at,lens,power);render(n+'_before')
    for key,pos,rz in opts:inst(key,pos,rz if isinstance(rz,tuple) else (0,0,rz))
    if k:instkit(*k)
    override=pit_review_override() if n=='c7p_pit' else None
    render(n+'_after')
    if override:
        src_cl,after=override
        rs.collection.children.unlink(after);rs.collection.children.link(src_cl)
    review_meta[n]={'眼位':p,'瞄向':at,'道具':[x[0] for x in opts]+(['FlyControl'] if k else [])}
# 同一房间地板相对眼高 1.60 m；不挪原环境零件。
pair('c7p_cloak',(-13.37,5.56,1.60),(-13.42,8.31,1.29),22,
 [('LockerWall',(-13.55,9.51,1.17),0),('Item_Tag',(-13.18,7.15,1.087),.08)],45)
pair('c7p_wing',(9.04,54.55,2.45),(10.49,50.53,1.91),20,
 [('StageManagerDesk',(11.24,52.58,.852),math.pi),('PinRail',(11.18,50.42,.867),math.pi)],92,k=((11.53,48.76,.867),math.pi))
pair('c7p_fly',(9.38,50.73,2.45),(11.04,47.74,3.74),24,
 [('PinRail',(10.88,48.33,.867),math.pi)],76,k=((10.97,46.95,.867),math.pi))
pair('c7p_circle',(11.77,42.25,7.84),(9.69,42.02,7.28),17,
 [('FollowSpot',(9.69,42.0,6.24),1.45),('Item_Gel',(9.99,42.30,6.24),0)],51)
pair('c7p_store',(-9.23,55.87,2.45),(-6.51,58.64,1.71),20,
 [('SceneryWagon',(-6.55,58.60,.85),.28)],60)
pair('c7p_pit',(-4.07,42.15,-.52),(0.0,42.41,-.80),23,
 [('ConductorDesk',(0,42.44,-1.90),-math.pi/2),('Item_Baton',(-.238,42.632,-.808),(math.pi/2,0,0))],62)
clear_inst()
if subset and 'hands' not in subset:
    cp.js(rv/('Cameras_Revision_'+sorted(subset)[0]+'.json'),review_meta)
    print('C7_REVIEW_SUBSET_DONE',flush=True)
    raise SystemExit(0)
# 手持和检查在同一观众层背景、同一相机。重复基线完全相同，从一次真实渲染复制。
pose((6.81,20.83,4.81),(-2.55,34.0,4.27),25,0)
fill.location=cam.location+Vector((-.09,.09,.17));aim(fill,cam.location+(cam.rotation_euler.to_matrix()@Vector((0,0,-.35))));fill.data.energy=3.8;fill.data.size=.35
rim.location=cam.location+Vector((.3,-.06,.16));aim(rim,cam.location+(cam.rotation_euler.to_matrix()@Vector((0,0,-.35))));rim.data.energy=2.3;rim.data.size=.24
cam.data.clip_start=.027
if not subset or not (rv/'c7p_hands_before_reference.png').exists(): render('c7p_hands_before_reference')
basis=cam.rotation_euler.to_matrix()
posemap=Matrix(((1,0,0),(0,0,1),(0,-1,0)))
for key,(kind,entry) in zip([k for k in R if k.startswith('Item_')],carry.items()):
    short=key.split('_',1)[1].lower()
    hand_filter=os.environ.get('C7_HAND_ITEMS','')
    if hand_filter and short not in hand_filter.split(','):continue
    for ispeek in (False,True):
        clear_inst(); mode='inspect' if ispeek else 'held'
        n='c7p_hand_'+short+'_'+mode
        # Viewer reads blank area head-on; longer props occupy a deliberate diagonal.
        dx,dy,ds=entry['inspectOffset' if ispeek else 'handOffset']
        sc=entry['inspectScale'] if ispeek else (.54 if key=='Item_Sword' else 1.)
        at=cam.location+basis@Vector((dx,dy,-ds))
        zroll=(-.30 if key in ('Item_Sword','Item_Baton') else 0) if ispeek else (-.38 if key in ('Item_Sword','Item_Baton') else -.17)
        pitch=.01 if ispeek else .12
        orient=basis@Matrix.Rotation(zroll,3,'Z')@posemap@Matrix.Rotation(pitch,3,'X')
        inst(key,at,orient.to_euler(),sc)
        shutil.copyfile(rv/'c7p_hands_before_reference.png',rv/(n+'_before.png'))
        render(n+'_after'+('_revision' if hand_filter else ''))
        review_meta[n]={'眼位':list(cam.location),'距离米':ds,'道具':key,'预览缩放':sc}
cp.js(rv/('Cameras_Revision_hands.json' if subset else 'Cameras.json'),review_meta)
clear_inst()
print('C7_PROPS_COMPLETE',flush=True)

