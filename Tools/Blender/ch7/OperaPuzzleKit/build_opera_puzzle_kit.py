"""Build an independent C7 puzzle prop kit. Blender 5.2, metres, local front -Y."""
import bpy, bmesh, math, sys, json, os
from pathlib import Path
from mathutils import Vector, Matrix, Quaternion
from mathutils.bvhtree import BVHTree
from collections import defaultdict
src,out=map(Path,sys.argv[sys.argv.index('--')+1:])
out.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
s=bpy.context.scene
s.unit_settings.system='METRIC'; s.unit_settings.scale_length=1
s.frame_start=1; s.frame_end=96; s.render.fps=24; s.tool_settings.use_keyframe_insert_auto=False
for f,n in [(1,"01 • MOON DOWN"),(25,"02 • LIFT CUE"),(58,"03 • ARCH REVEALED"),(96,"04 • INSPECT")]:
    s.timeline_markers.new(n,frame=f)
def coll(n,parent=None):
    c=bpy.data.collections.new(n); (parent or s.collection).children.link(c); return c
def link(o,c):
    c.objects.link(o); return o
def empty(n,c,p=None,at=(0,0,0),size=.22):
    o=link(bpy.data.objects.new(n,None),c); o.parent=p; o.location=at
    o.empty_display_type='PLAIN_AXES'; o.empty_display_size=size; return o
def group(n,position):
    c=coll(n); c.asset_mark()
    vis=coll(n+'_VIS',c); col=coll(n+'_COL',c)
    root=empty('ROOT_'+n,c,at=position,size=.45)
    root['front_axis']='-Y'; root['units']='metres'
    return c,vis,col,root
def rgb(h):
    a=[int(h[i:i+2],16)/255 for i in (0,2,4)]
    return tuple((x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4) for x in a)+(1,)
def mat(n,h,rough=.5,met=0,emit=0,grain=None):
    m=bpy.data.materials.new('M_C7Puzzle_'+n); m.use_nodes=True; m.diffuse_color=rgb(h)
    ns=m.node_tree.nodes; l=m.node_tree.links; p=next(x for x in ns if x.type=='BSDF_PRINCIPLED')
    p.inputs['Base Color'].default_value=rgb(h); p.inputs['Roughness'].default_value=rough; p.inputs['Metallic'].default_value=met
    if emit:
        p.inputs['Emission Color'].default_value=rgb(h); p.inputs['Emission Strength'].default_value=emit
    if grain:
        coord=ns.new('ShaderNodeTexCoord'); mul=ns.new('ShaderNodeVectorMath'); mul.operation='MULTIPLY'
        mul.inputs[1].default_value=grain; l.new(coord.outputs['Object'],mul.inputs[0])
        noise=ns.new('ShaderNodeTexNoise'); noise.inputs['Scale'].default_value=2.5; noise.inputs['Detail'].default_value=2.2
        l.new(mul.outputs['Vector'],noise.inputs['Vector']); ramp=ns.new('ShaderNodeValToRGB')
        base=rgb(h)
        ramp.color_ramp.elements[0].position=.17; ramp.color_ramp.elements[0].color=tuple(x*.59 for x in base[:3])+(1,)
        ramp.color_ramp.elements[1].position=.85; ramp.color_ramp.elements[1].color=tuple(min(1,x*1.21) for x in base[:3])+(1,)
        l.new(noise.outputs['Fac'],ramp.inputs[0]); l.new(ramp.outputs['Color'],p.inputs['Base Color'])
    return m
oak=mat('SceneryOak','724626',grain=(9,8,1.4)); walnut=mat('Walnut','492527',.35,grain=(10,8,1.2))
brass=mat('OldBrass','B58349',.30,.72); gold=mat('EdgeGold','D4A773',.36,.59)
iron=mat('BlackenedIron','303942',.37,.66); steel=mat('WornSteel','778995',.32,.68)
canvas=mat('PaintedCanvas','827562',.83,grain=(7,7,7)); ink=mat('SceneInk','263C46',.69)
red=mat('SiennaEnamel','8C3036',.33,.21); lightred=mat('RedInlay','C75C52',.35,.2,.12)
ivory=mat('Lettering','ECD9AB',.59,0,.13); navy=mat('CrewBlue','283748',.57)
warm=mat('Lantern','FFC078',.31,0,2.5); cool=mat('SpentLamp','42607A',.33,0,.16)
rope=mat('Hemp','9A7750',.88); dark=mat('Mask','151D25',.79)
floor=mat('ReviewFloor','243243',.68); seq=defaultdict(int)
def mesh(n,v,f,m,c,p=None,at=(0,0,0),bevel=0,closed=True):
    seq[n]+=1; n=n if seq[n]==1 else f'{n}_{seq[n]:02d}'
    me=bpy.data.meshes.new(n); me.from_pydata(v,[],f); me.update()
    if closed:
        bm=bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces)); bm.to_mesh(me); bm.free()
    uv=me.uv_layers.new(name='UVMap')
    for poly in me.polygons:
        axis=max(range(3), key=lambda i:abs(poly.normal[i])); a,b=[i for i in range(3) if i!=axis]
        for li,vi in zip(poly.loop_indices,poly.vertices):
            vv=me.vertices[vi].co; uv.data[li].uv=(vv[a],vv[b])
    o=link(bpy.data.objects.new(n,me),c); o.parent=p; o.location=at
    if m: me.materials.append(m)
    if bevel:
        b=o.modifiers.new('Soft edges','BEVEL'); extents=[max(vv[i] for vv in v)-min(vv[i] for vv in v) for i in range(3)]
        b.width=min(bevel,.22*min(q for q in extents if q>1e-5)); b.segments=2; b.limit_method='ANGLE'
        b.harden_normals=True
        w=o.modifiers.new('Weighted normals','WEIGHTED_NORMAL'); w.keep_sharp=True
    return o
def box(n,c,p,at,dim,m=None,b=.012):
    x,y,z=[q*.5 for q in dim]
    o=mesh(n,[(-x,-y,-z),(x,-y,-z),(x,y,-z),(-x,y,-z),(-x,-y,z),(x,-y,z),(x,y,z),(-x,y,z)],
           [(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],m,c,p,at,b)
    if m is None: o.hide_render=True; o.display_type='WIRE'; o.hide_set(True)
    return o
def cyl(n,c,p,at,rad,dep,m,axis='Y',N=12):
    def v(x,y,z): return (x,z,y) if axis=='Y' else ((z,x,y) if axis=='X' else (x,y,z))
    vs=[v(rad*math.cos(2*math.pi*i/N),rad*math.sin(2*math.pi*i/N),z) for z in (-dep/2,dep/2) for i in range(N)]
    fs=[tuple(range(N-1,-1,-1)),tuple(range(N,2*N))]+[(i,(i+1)%N,(i+1)%N+N,i+N) for i in range(N)]
    return mesh(n,vs,fs,m,c,p,at,min(.008,rad*.13))
def bar(n,c,p,a,b,width,depth,m):
    a,b=Vector(a),Vector(b); o=box(n,c,p,(a+b)/2,(width,depth,(b-a).length),m,min(width,depth)*.13)
    o.rotation_mode='QUATERNION'; o.rotation_quaternion=(b-a).to_track_quat('Z','Y'); return o
def bolt(n,c,p,at,m=brass,rad=.016,axis='Y'):
    return cyl(n,c,p,at,rad,.018,m,axis,6)
def extr(n,c,p,path,depth,m,y=0,b=.008):
    nn=len(path); v=[(x,Y,z) for Y in (y-depth/2,y+depth/2) for x,z in path]
    f=[tuple(range(nn-1,-1,-1)),tuple(range(nn,2*nn))]+[(i,(i+1)%nn,(i+1)%nn+nn,i+nn) for i in range(nn)]
    return mesh(n,v,f,m,c,p,bevel=b)
def arch(n,c,p,ri,ro,spring,zstart,dep,m,y=0,N=24,b=.006):
    inner=[(-ri,zstart)]+[(ri*math.cos(math.pi-i*math.pi/N),spring+ri*math.sin(math.pi-i*math.pi/N)) for i in range(N+1)]+[(ri,zstart)]
    outer=[(-ro,zstart)]+[(ro*math.cos(math.pi-i*math.pi/N),spring+ro*math.sin(math.pi-i*math.pi/N)) for i in range(N+1)]+[(ro,zstart)]
    k=len(inner); v=[(x,yy,z) for yy in (y-dep*.5,y+dep*.5) for path in (inner,outer) for x,z in path]
    f=[]
    for i in range(k-1):
        j=i+1
        f += [(i,j,k+j,k+i),(2*k+i,3*k+i,3*k+j,2*k+j),(i,2*k+i,2*k+j,j),(k+i,k+j,3*k+j,3*k+i)]
    f += [(0,k,3*k,2*k),(k-1,3*k-1,4*k-1,2*k-1)]
    return mesh(n,v,f,m,c,p,bevel=b)
def mark(n,c,p,x,y,z,r,back=False,m=gold):
    # Notched crescent: narrow arc, distinctive missing upper tip.
    N=22; sig=-1 if back else 1
    def arc(R,t):return (x+sig*R*math.cos(t),z+R*math.sin(t))
    aa=math.radians(89); bb=math.radians(292)
    path=[arc(r,aa+(bb-aa)*i/N) for i in range(N+1)]
    path += [arc(r*(.46+.33*(abs(2*i/N-1))),bb-(bb-aa)*i/N) for i in range(N+1)]
    return extr(n,c,p,path,.012,m,y,.002)
def letters(n,c,p,body,at,size,m=ivory):
    cr=bpy.data.curves.new(n,'FONT'); cr.body=body; cr.align_x='CENTER'; cr.size=size; cr.extrude=.001
    ob=link(bpy.data.objects.new(n,cr),c); ob.parent=p; ob.location=at; ob.rotation_euler=(math.pi/2,0,0)
    cr.materials.append(m)
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active=ob
    bpy.ops.object.convert(target='MESH')
    ob=bpy.context.view_layer.objects.active; me=ob.data; me.update()
    uv=me.uv_layers.active or me.uv_layers.new(name='UVMap')
    for poly in me.polygons:
        drop=max(range(3),key=lambda i:abs(poly.normal[i]))
        a,b=[i for i in range(3) if i!=drop]
        for li,vi in zip(poly.loop_indices,poly.vertices):
            vv=me.vertices[vi].co; uv.data[li].uv=(vv[a],vv[b])
    return ob
bpy.context.preferences.filepaths.save_version=0
R={}
def register(key,n,pos):
    R[key]=group(n,pos); return R[key]
def prop(o,kv):
    for k,v in kv.items(): o[k]=v
def import_objects(c,p,names,offset):
    with bpy.data.libraries.load(str(src),link=False) as (data,target):
        assert all(n in data.objects for n in names), set(names)-set(data.objects)
        target.objects=names
    for o in target.objects:
        link(o,c); o.parent=p; o.location=Vector(offset); o['source']='C7_OperaReference.blend'
    return target.objects
# 01: same aperture line, first as solid backstage clue, then as a true stage opening.
def flat(key,solid,pos):
    c,v,k,r=register(key,'C7_01_'+('FalseFlat' if solid else 'OpenFlat'),pos)
    prop(r,{'outer_width_m':2.44,'outer_height_m':2.77,'role':'clue only' if solid else 'passable painted flat; connection anchor is a separate object'})
    if solid:
        import_objects(v,r,['SM_11_ScenerySparePaintedFlat_Plaster','SM_11_ScenerySpareFlatEdging_CarvedOak','SM_11_ScenerySpareFlatPaintedArch_StairStone'],(8.618,-60.38,-.878))
        box('COL_FalseFlat_Fill',k,r,(0,.18,1.374),(2.44,.38,2.748),None,0)
        for sign in (-1,1):
            x=.87*sign
            bar('FalseFlat_WoodStile',v,r,(x,.145,.13),(x,.451,2.61),.10,.09,oak)
            bar('FalseFlat_FoldingRaker',v,r,(x,.35,1.93),(x,.97,.085),.089,.11,oak)
            box('FalseFlat_Foot',v,r,(x,.67,.055),(.18,.77,.11),oak)
            bolt('FalseFlat_Hinge',v,r,(x,.409,1.92))
        for z in (.32,1.34,2.35): box('FalseFlat_ReverseBatten',v,r,(0,.13+(z*.121),z),(2.29,.09,.083),oak)
        ybadge=.24
    else:
        for x in (-1.095,1.095):
            box('OpenFlat_SideCanvas',v,r,(x,.039,1.373),(.25,.11,2.694),canvas)
            box('OpenFlat_Edge',v,r,(x+math.copysign(.107,x),-.03,1.385),(.034,.065,2.73),oak)
            box('OpenFlat_Shoe',v,r,(x,.14,.072),(.237,.63,.134),oak)
            bar('OpenFlat_FoldingRaker',v,r,(x,.13,1.82),(x,.56,.08),.071,.09,oak)
            bolt('OpenFlat_RakerPivot',v,r,(x,.187,1.82))
        # Fill shoulder wedges above the curved opening without capping the doorway.
        ri=.655; spring=1.70; ro=.847
        arch('OpenFlat_CanvasArch',v,r,ri,ro,spring,0,.122,canvas,0)
        arch('OpenFlat_FauxPaintDark',v,r,.657,.812,spring,.17,.020,ink,-.071,b=.002)
        arch('OpenFlat_FauxPaintLight',v,r,.684,.713,spring,.22,.016,ivory,-.088,b=.002)
        arch('OpenFlat_FauxPaintLine',v,r,.775,.799,spring,.22,.016,gold,-.088,b=.002)
        for sig in (-1,1):
            path=[(sig*ro*math.cos(i*math.pi/48),spring+ro*math.sin(i*math.pi/48)+.007) for i in range(25)]
            path += [(0,2.72),(sig*.976,2.72),(sig*.976,.035),(sig*.837,.035)]
            extr('OpenFlat_ShoulderCanvas',v,r,path,.11,canvas,.007)
        box('OpenFlat_Top',v,r,(0,.018,2.729),(2.424,.153,.082),oak)
        box('COL_OpenFlat_L',k,r,(-.936,.02,1.31),(.56,.24,2.62),None,0)
        box('COL_OpenFlat_R',k,r,(.936,.02,1.31),(.56,.24,2.62),None,0)
        for x,w,bottom in [(-.540,.232,2.071),(0,.85,2.205),(.540,.232,2.071)]:
            box('COL_OpenFlat_Arch',k,r,(x,.02,(bottom+2.77)/2),(w,.17,2.77-bottom),None,0)
        prop(r,{'clear_width_m':1.31,'center_clear_height_m':2.205})
        ybadge=-.110
    atz=2.573
    if solid:
        ybadge=-.055+atz*.121
        box('FalseFlat_BadgeSpacer',v,r,(0,ybadge+.034,atz),(.19,.048,.145),oak,.004)
    box('Flat_CuePlate',v,r,(0,ybadge,atz),(.27,.025,.21),navy,.013)
    mark('Flat_CrescentCue',v,r,0,ybadge-.021,atz,.083,m=ivory)
    return r
false=flat('false',True,(-8.30,-2.35,0))
opened=flat('open',False,(-3.75,-2.35,0))

# 02: lift only the face and its frame; floor-rakers on the edges do not travel.
c,v,k,r=register('moon','C7_02_MoonDrop',(0,4.65,0))
prop(r,{'lift_m':2.92,'stage_floor_in_reference_m':.867,'reference_blender_center_x':0.0,'reference_blender_depth_y':49.94})
lift=empty('PIVOT_MoonTravel',c,r,size=.42); lift['lift_axis']='Z'; lift['sync_note']='Moving collision must follow this pivot.'
original_moon=['SM_06_MoonBackdrop_Sky','SM_06_MoonDropReverse_FlyMask','SM_06_ScenicFrame_Wood',
 'SM_06_ScenicBackBattens_WorkOak','SM_06_ScenicBackStiles_WorkOak','SM_06_ScenicBackBoltPlates_ScenicIron','SM_06_ScenicBackBolts_Brass']
mo=import_objects(v,lift,original_moon,(0,-49.94,-.867))
for sign in (-1,1):
    px=5.87*sign
    for x in (px,px+.28*sign):
        box('MoonFixed_Guide',v,r,(x,.40,4.70),(.064,.13,9.40),iron)
    for z in (.27,4.16,8.64):
        box('MoonFixed_GuideTie',v,r,(px+.14*sign,.426,z),(.32,.095,.11),iron)
    bar('MoonFixed_OuterRaker',v,r,(px,.46,2.71),(px,1.31,.13),.15,.16,oak)
    box('MoonFixed_RakerShoe',v,r,(px,1.19,.092),(.31,.56,.184),oak)
    box('COL_MoonFixed_RakerShoe',k,r,(px,1.19,.105),(.31,.56,.21),None,0)
    box('MoonMoving_GuideShoe',v,lift,(px,.29,.45),(.26,.20,.29),iron)
    box('MoonMoving_GuideShoe',v,lift,(px,.29,6.16),(.26,.20,.29),iron)
    for z in (.438,6.15): bolt('MoonMoving_ShoeBolt',v,lift,(px,.396,z),steel,.025)
    box('MoonMoving_Hanger',v,lift,(px,.084,6.67),(.19,.13,.29),iron)
box('COL_MoonMoving_ScenicDrop',k,lift,(0,0,3.29),(12.20,.19,6.60),None,0)
for f,z in ((1,0),(26,0),(58,2.92),(96,2.92)):
    lift.location.z=z; lift.keyframe_insert(data_path='location',index=2,frame=f)

# 03: two-detent fly console. Painted labels, slot, handle and moving carriage are independent.
c,v,k,r=register('fly','C7_03_FlyControl',(4.5,-2.5,0))
prop(r,{'operator_height_m':1.18,'detents':'HOLD / REVEAL','active_detent':'REVEAL / notched crescent','preview_sync':'frame 26 to 58'})
for x in (-.34,.34):
    box('FlyConsole_Foot',v,r,(x,0,.065),(.22,.65,.13),iron)
    box('FlyConsole_Leg',v,r,(x,.095,.58),(.115,.16,1.11),oak)
    bar('FlyConsole_Gusset',v,r,(x,-.046,.25),(x,.045,.84),.082,.085,iron)
    for y in (-.22,.23): bolt('FlyConsole_FloorBolt',v,r,(x,y,.137),steel,.022,'Z')
box('FlyConsole_LowerTie',v,r,(0,.1,.27),(.77,.13,.096),oak)
box('FlyConsole_Case',v,r,(0,.03,1.11),(.88,.39,.41),walnut)
box('FlyConsole_TopCap',v,r,(0,.03,1.339),(.93,.43,.061),oak)
box('FlyConsole_DialPlate',v,r,(0,-.185,1.14),(.79,.028,.277),iron,.021)
box('FlyConsole_Nameplate',v,r,(0,-.193,1.292),(.68,.027,.081),brass)
letters('FlyConsole_Title',v,r,'FLY / 01',(0,-.213,1.272),.051,navy)
for x,lab in ((-.271,'HOLD'),(.266,'REVEAL')):
    box('FlyConsole_Label',v,r,(x,-.208,1.09),(.236,.025,.132),navy)
    letters('FlyConsole_'+lab,v,r,lab,(x,-.227,1.051),.043)
    if x>0: mark('FlyConsole_MatchingMoon',v,r,x,-.229,1.123,.041,m=ivory)
    else: box('FlyConsole_HoldBar',v,r,(x,-.230,1.125),(.077,.012,.012),ivory,.003)
for x in (-.369,.369):
    for z in (1.025,1.24): bolt('FlyConsole_DialScrew',v,r,(x,-.206,z),gold,.013)
cyl('FlyConsole_PivotBoss',v,r,(0,-.234,1.114),.077,.07,brass)
lever=empty('PIVOT_FlyLever',c,r,(0,-.273,1.114))
lever.rotation_mode='XYZ'; lever['axis']='Y'
bar('FlyConsole_LeverArm',v,lever,(0,0,0),(0,-.093,.34),.048,.061,steel)
cyl('FlyConsole_EnamelGrip',v,lever,(0,-.12,.337),.064,.13,red,'Y',16)
cyl('FlyConsole_GripCap',v,lever,(0,-.19,.337),.046,.02,brass,'Y',16)
for frame,deg in ((1,-51),(24,-51),(34,51),(96,51)):
    lever.rotation_euler.y=math.radians(deg); lever.keyframe_insert(data_path='rotation_euler',index=1,frame=frame)
box('COL_FlyConsole_Body',k,r,(0,.07,.66),(.93,.49,1.36),None,0)
empty('ANCHOR_FlyConsole_Interact',c,r,(0,-.31,1.27)).empty_display_type='SPHERE'
# Separate carriage and rig mount, placeable alongside the console.
rig=empty('MOUNT_FlyRig',c,r,(1.30,.57,0),size=.31)
for x in (-.25,.25):
    box('FlyRig_Rail',v,rig,(x,.04,2.20),(.082,.105,4.28),iron)
    box('FlyRig_BrightTrack',v,rig,(x,-.018,2.2),(.025,.035,4.35),steel,.003)
    box('FlyRig_Shoe',v,rig,(x,.06,.063),(.21,.31,.126),iron)
for z in (.19,1.68,4.27):
    box('FlyRig_Tie',v,rig,(0,.076,z),(.55,.108,.085),iron)
    for x in (-.23,.23): bolt('FlyRig_TieRivet',v,rig,(x,.011,z),steel)
for x in (-.24,.24):
    box('FlyRig_SheaveFork',v,rig,(x,.018,4.381),(.052,.19,.206),iron)
cyl('FlyRig_Sheave_Rim',v,rig,(0,-.04,4.40),.153,.073,brass,'X',20)
cyl('FlyRig_Sheave_RopeRace',v,rig,(0,-.04,4.40),.139,.083,iron,'X',20)
cyl('FlyRig_Sheave_Axle',v,rig,(0,-.04,4.40),.046,.47,steel,'X',12)
car=empty('PIVOT_FlyCounterweight',c,rig,(0,-.045,3.36))
for d in (-.215,.215): box('FlyWeight_SideShoe',v,car,(d,0,.019),(.066,.24,.545),iron)
for z in (-.273,.277): box('FlyWeight_CageTie',v,car,(0,0,z),(.43,.245,.058),iron)
for i in range(5):
    z=-.187+(.09*i); box('FlyWeight_Plate',v,car,(0,0,z),(.343,.217,.075),steel)
    box('FlyWeight_FrontNotch',v,car,(0,-.113,z),(.080,.016,.026),navy,.004)
box('FlyWeight_SerialPlate',v,car,(0,-.129,.262),(.15,.020,.050),brass)
cyl('FlyWeight_RopeCollar',v,car,(0,-.043,.332),.036,.11,brass,'Z')
top=empty('PIVOT_FlyRopeHang',c,rig,(0,-.137,4.40))
rope_a=box('FlyRig_LoadRope',v,top,(0,0,-.335),(.025,.025,.67),rope,.004)
rope_b=box('FlyRig_ReturnRope',v,rig,(0,.099,2.26),(.025,.025,4.28),rope,.004)
for f,z in ((1,3.36),(26,3.36),(58,.44),(96,.44)):
    car.location.z=z; car.keyframe_insert(data_path='location',index=2,frame=f)
    a=4.40-(z+.37); rope_a.scale.z=a/.67; rope_a.location.z=-a*.5
    rope_a.keyframe_insert(data_path='scale',index=2,frame=f); rope_a.keyframe_insert(data_path='location',index=2,frame=f)
box('COL_FlyRig_Base',k,rig,(0,.07,.30),(.63,.38,.60),None,0)
# 04: paired true sockets. Each has independent marker empties, editable trim and no solid door leaf.
def doorway(key,pos,sub,target=False):
    c,v,k,r=register(key,'C7_04_Connect_'+sub,pos)
    prop(r,{'socket_label':sub,'socket_type':'Reconfigurable (integration hint only)','pair': 'C7_STAGE' if target else 'C7_HIGH','clear_width_m':1.43,'center_clear_height_m':2.24})
    ri=.716; spring=1.77
    arch('Connect_WalnutCasing',v,r,ri,1.031,spring,.065,.322,walnut)
    for yy in (-.169,.169):
        arch('Connect_TiredBrassProfile',v,r,.721,.752,spring,.166,.033,brass,yy,b=.006)
        arch('Connect_RedRecognition',v,r,.768,.838,spring,.246,.037,red,yy,b=.007)
        arch('Connect_RedLightLip',v,r,.770,.786,spring,.28,.013,lightred,yy+math.copysign(.024,yy),b=.003)
        arch('Connect_OuterBead',v,r,.970,1.006,spring,.259,.052,gold,yy,b=.007)
        for x in (-.876,.876):
            box('Connect_Impost',v,r,(x,yy,1.754),(.22,.109,.128),oak)
            for z in (.48,1.05,1.51): bolt('Connect_DomedStud',v,r,(x,yy+math.copysign(.030,yy),z),brass,.019)
        box('Connect_CrestPlate',v,r,(0,yy,2.697),(.33,.088,.247),walnut)
        mark('Connect_CrescentBadge',v,r,0,yy+math.copysign(.055,yy),2.69,.094,yy>0,ivory)
    for x in (-.874,.874):
        box('Connect_CasingFoot',v,r,(x,0,.068),(.327,.427,.136),walnut)
        box('COL_Connect_Jamb',k,r,(x,0,1.21),(.314,.33,2.42),None,0)
        for z in (.245,1.23):
            box('Connect_JambFastener',v,r,(x,0,z),(.124,.353,.12),iron)
    for x,w,bottom in [(-.58,.27,2.123),(0,.89,2.25),(.58,.27,2.123)]:
        box('COL_Connect_Arch',k,r,(x,0,(bottom+2.79)/2),(w,.33,2.79-bottom),None,0)
    box('Connect_Threshold',v,r,(0,0,.019),(1.46,.414,.038),iron)
    for y in (-.12,.12): box('Connect_InlaidThresholdLip',v,r,(0,y,.041),(1.398,.024,.012),brass,.004)
    for x in (-.65,.65):
        for y in (-.16,.16): bolt('Connect_ThresholdScrew',v,r,(x,y,.044),steel,.012,'Z')
    for nm,at in [('ANCHOR_'+sub+'_ConnectPlane',(0,0,1.04)),('ANCHOR_'+sub+'_Floor',(0,0,0)),('ANCHOR_'+sub+'_Approach',(0,-.92,0)),('ANCHOR_'+sub+'_Landing',(0,.86,0))]:
        e=empty(nm,c,r,at); e['forward_local']='-Y'
    return r
stage=doorway('stage',(7.67,-2.5,0),'Stage')
high=doorway('high',(10.8,-2.5,0),'High',True)

# Non-exporting tabletop review layer.
review=coll('ZZ_Review__not_a_game_asset')
deck=box('Review_Floor',review,None,(0,4,-.09),(200,200,.14),floor,0)
def aim(o,at): o.rotation_euler=(Vector(at)-o.location).to_track_quat('-Z','Y').to_euler()
def area(n,pos,at,energy,h,size):
    d=bpy.data.lights.new(n,'AREA'); d.energy=energy; d.color=rgb(h)[:3]; d.shape='DISK'; d.size=size
    o=link(bpy.data.objects.new(n,d),review); o.location=pos; aim(o,at)
area('Warm key',(-6,-7,9),(0,0,1),2700,'FFE2C9',10)
area('Cool fill',(6,-1,8),(0,1,1),3100,'D3E6FF',9)
area('Amber rim',(3,9,10),(0,0,2),3300,'FFD4AA',9)
area('Rear study',(-6,7,6),(-1,3,2),1700,'CADCFF',6)
cam=link(bpy.data.objects.new('Review Camera',bpy.data.cameras.new('Review Camera')),review)
s.camera=cam; cam.data.type='ORTHO'
s.world=bpy.data.worlds.new('Neutral midnight studio'); s.world.use_nodes=True
s.world.node_tree.nodes.get('Background').inputs[0].default_value=(.19,.24,.32,1)
s.world.node_tree.nodes.get('Background').inputs[1].default_value=.26
s.view_settings.view_transform='AgX'
s.render.engine='CYCLES'; s.cycles.samples=12; s.cycles.use_denoising=True
s.render.resolution_percentage=100; s.render.image_settings.file_format='PNG'
s.render.film_transparent=False
def camera(pos,at,ortho,w,h):
    cam.location=pos; aim(cam,at); cam.data.ortho_scale=ortho
    s.render.resolution_x=w; s.render.resolution_y=h
camera((9,-24,13),(1.1,1.5,2.5),25,1500,850)
# Save clean editable project, with playback start at closed state.
s.frame_set(1)
for o in review.objects:
    if o.type in ('LIGHT','MESH'): o.hide_set(True)
for screen in bpy.data.screens:
    for a in screen.areas:
        if a.type=='VIEW_3D':
            sp=a.spaces.active
            sp.shading.type='SOLID'; sp.shading.color_type='MATERIAL'
            sp.overlay.show_floor=False
            sp.region_3d.view_location=(.2,1.4,2.25); sp.region_3d.view_distance=24
            sp.region_3d.view_rotation=cam.rotation_euler.to_quaternion()
for obj in bpy.context.selected_objects: obj.select_set(False)
lift.select_set(True); bpy.context.view_layer.objects.active=lift
# Pack authorized existing stage imagery reused from the original scene.
bpy.ops.file.pack_all()
blend=out/'C7_OperaPuzzleKit.blend'
bpy.ops.wm.save_as_mainfile(filepath=str(blend),compress=True)
# Geometry + motion tests independent of review meshes.
def bbox(obs):
    bpy.context.view_layer.update()
    pts=[o.matrix_world@Vector(corner) for o in obs for corner in o.bound_box]
    return [[round(fn(p[i] for p in pts),4) for i in range(3)] for fn in (min,max)]
def hits(obs,x,z,y,dist):
    result=[]
    for o in obs:
        me=o.data
        verts=[o.matrix_world@u.co for u in me.vertices]
        bvh=BVHTree.FromPolygons(verts,[tuple(f.vertices) for f in me.polygons])
        if bvh.ray_cast(Vector((x,y,z)),Vector((0,1,0)),dist)[0] is not None: result.append(o.name)
    return result
report={'blender':bpy.app.version_string,'groups':{},'tests':{},'notes':['Existing video-based moon and the original painted scenic flat were reused; not redistributed separately.','UVs on new wood/metal meshes are box projected; intentional overlaps across hard faces.','Thin engraved labels and source veneer are decorative only.','Collision meshes are game handoff proxies, no Unity gameplay integration tested.']}
for key,(c,v,k,r) in R.items():
    vv=[o for o in v.objects if o.type=='MESH']; cc=list(k.objects)
    scene_eval=bpy.context.evaluated_depsgraph_get()
    report['groups'][key]={'meshes':len(vv),'colliders':len(cc),'world_bbox_m':bbox(vv)}
    tris=0; bad=[]
    for o in vv:
        eo=o.evaluated_get(scene_eval); me=eo.to_mesh(); me.calc_loop_triangles()
        tris+=len(me.loop_triangles)
        if not len(me.polygons) or not o.data.materials: bad.append(o.name)
        eo.to_mesh_clear()
    report['groups'][key]['evaluated_triangles']=tris
    assert not bad,bad
def setframe(f):
    s.frame_set(f); bpy.context.view_layer.update()
def grid(key,expected):
    c,v,k,r=R[key]; zvals=(.16,.60,1.12,1.60,1.99)
    tests=[bool(hits(k.objects,r.location.x+x,z,r.location.y-1,2.6)) for x in (-.28,0,.28) for z in zvals]
    assert all(t==expected for t in tests),(key,tests)
    report['tests'][key+'_body_path_samples']=len(tests)
setframe(1)
for name,e in [('false',True),('open',False),('stage',False),('high',False),('moon',True)]:grid(name,e)
moon_col=bpy.data.objects['COL_MoonMoving_ScenicDrop']
lo=bbox([moon_col]); z_car=car.location.z; lever_lo=lever.rotation_euler.y
setframe(58)
hi=bbox([moon_col]); grid('moon',False)
assert abs(hi[0][2]-lo[0][2]-2.92)<.001
assert abs(z_car-car.location.z-2.92)<.001
assert lever_lo<0<lever.rotation_euler.y
assert hi[0][2]>2.88
report['tests'].update(moon_collider_lift_m=2.92,counterweight_descent_m=2.92,lifted_center_clearance_m=hi[0][2],lever_two_detents=True)
report['packed_images']=[i.name for i in bpy.data.images if i.packed_file]
assert any('Backdrop' in n for n in report['packed_images']), report['packed_images']
(out/'QA.json').write_text(json.dumps(report,indent=2)+'\n')
print('QA_OK',json.dumps(report['tests']))
for o in review.objects: o.hide_set(False)
def shot(name,frame,pos,at,lens,w=1200,h=800):
    subset=os.environ.get('C7_RENDER_SUBSET')
    if subset and name.split('_')[0] not in subset.split(','): return
    setframe(frame); camera(pos,at,lens,w,h)
    s.render.filepath=str(out/(name+'.png')); bpy.ops.render.render(write_still=True)
def isolate(keys):
    for key,(_,v,_,_) in R.items():
        for o in v.objects: o.hide_render=key not in keys
isolate(('false','open'))
shot('01_False_and_True',1,(-6.2,-12,4.35),(-6.0,-2.18,1.34),8.25,1360,780)
isolate(('stage','high'))
shot('02_Stage_Connection_Frames',1,(7.65,-11,4.2),(9.21,-2.25,1.42),6.7,1200,760)
isolate(('fly',))
shot('03_Side_Stage_Control',58,(2.92,-9.60,3.50),(5.26,-2.31,2.22),5.75,1080,1000)
# Stage-state layout only for review. The working file stays an asset library.
isolate(('moon','open','stage'))
opened.location=(0,5.04,0); stage.location=(0,5.56,0)
shot('04_Moon_Down',1,(.4,-10,4.4),(0,4.63,3.0),14.6,1440,860)
shot('05_Moon_Raised',58,(.4,-10,4.4),(0,4.63,3.0),14.6,1440,860)
shot('06_Moon_Back',58,(10,16,7.3),(1.3,4.86,3.74),15.6,1440,860)
isolate(('false','open'))
opened.location=(-3.75,-2.35,0)
shot('07_Flat_Reverse',1,(-9.1,5.4,4.5),(-6,-2.1,1.3),8.5,1260,720)
s.render.engine='BLENDER_WORKBENCH'
s.display.shading.light='STUDIO'; s.display.shading.color_type='SINGLE'
s.display.shading.single_color=(.27,.38,.49); s.display.shading.show_shadows=False
s.display.shading.show_cavity=True; s.display.shading.cavity_type='BOTH'
# Wire overlays are represented by mesh edges added as render-only curves.
wiremat=bpy.data.materials.new('ReviewEdge'); wiremat.diffuse_color=(.025,.035,.05,1)
for key in ('open','false'):
    for o in R[key][1].objects:
        if o.type!='MESH': continue
        cr=bpy.data.curves.new('Wire_'+o.name,'CURVE'); cr.dimensions='3D'; cr.bevel_depth=.002
        cr.materials.append(wiremat)
        for e in o.data.edges:
            sp=cr.splines.new('POLY');sp.points.add(1)
            for point,vid in zip(sp.points,e.vertices): point.co=(*(o.matrix_world@o.data.vertices[vid].co),1.0)
        link(bpy.data.objects.new('Wire_'+o.name,cr),review)
s.display.shading.color_type='MATERIAL'
shot('08_Flat_Wire',1,(-6.3,-10,3.1),(-6.0,-2.1,1.35),7.85,1080,640)
print('C7_ASSET_KIT_DONE',blend)

