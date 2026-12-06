"""Inn threshold scenery props for NULL SPACE / Snow Inn."""
import bpy, bmesh, math, random, json, sys, os
from pathlib import Path
from mathutils import Vector, Matrix
from math import pi
base=Path(__file__).resolve().parent
out=(base/'../../../../Assets/_Project/Art/Models/Parts/ImpossibleTrailerKit').resolve()
bpy.ops.wm.read_factory_settings(use_empty=True)
rng=random.Random(602)
sc=bpy.context.scene
sc.name='00 / Snow Inn - Impossible Spaces Trailer Kit'
sc.unit_settings.system='METRIC'
colors={}
def mat(name,h,s):
    def lin(c): return c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4
    m=bpy.data.materials.new('M_TR_'+name)
    col=tuple(lin(int(h[i:i+2],16)/255) for i in (0,2,4))+(1,)
    m.diffuse_color=col
    p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    p.inputs['Base Color'].default_value=col;p.inputs['Roughness'].default_value=1-s
    colors[m.name]={'baseColorSRGB':'#'+h,'smoothness':s,'metallic':0,'emissionMultiplier':0,'baseMap':None}
    return m
snow=mat('Snow','D9DAEF',.18); frost=mat('SnowShade','AEB4D4',.17)
basalt=mat('Basalt','484D63',.25); stone=mat('BasaltFace','656A80',.27)
wood=mat('Cedar','6B4B38',.30); bark=mat('DarkCedar','3A2A24',.25)
indigo=mat('Indigo','2F3566',.34); rope=mat('Hemp','A28D6C',.26); oyster=mat('IvoryPaint','E6D8C3',.21)
cur=None
def place(o,n,m,b=0):
    o.name=n
    for c in list(o.users_collection): c.objects.unlink(o)
    cur.objects.link(o);o.data.materials.append(m)
    if b:
        v=o.modifiers.new('Edge_Break','BEVEL');v.width=b;v.segments=1
    return o
def mesh(n,verts,faces,m,b=0):
    data=bpy.data.meshes.new(n);data.from_pydata(verts,[],faces);data.update()
    bm=bmesh.new();bm.from_mesh(data);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(data);bm.free()
    o=bpy.data.objects.new(n,data);cur.objects.link(o);return place(o,n,m,b)
def box(n,p,d,m,b=.01,rz=0):
    bpy.ops.mesh.primitive_cube_add(size=1,location=p);o=bpy.context.object
    o.dimensions=d;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);o.rotation_euler[2]=rz
    return place(o,n,m,b)
def bars(n,a,b,w,d,m):
    a,b=Vector(a),Vector(b); v=b-a
    o=box(n,(a+b)/2,(w,d,v.length),m,min(w,d)*.12);o.rotation_euler=v.to_track_quat('Z','Y').to_euler()
    return o
def ringrock(n,p,rx,ry,high,m,count=8,snowcap=False):
    rnd=[rng.uniform(.88,1.09) for _ in range(count)]
    rings=[(.79,0),(1,.20),(.91,.75),(.55,1)]
    verts=[(p[0]+rx*k*rnd[i]*math.cos(2*pi*i/count),p[1]+ry*k*rnd[i]*math.sin(2*pi*i/count),p[2]+high*z+(high*.05*math.sin(i*1.9) if j else 0)) for j,(k,z) in enumerate(rings) for i in range(count)]
    faces=[tuple(range(count))]+[(r*count+i,r*count+(i+1)%count,(r+1)*count+(i+1)%count,(r+1)*count+i) for r in range(3) for i in range(count)]+[tuple(range(3*count,4*count))]
    o=mesh(n,verts,faces,m)
    if snowcap:
        o.data.materials.append(frost)
        for p in o.data.polygons:
            if 1<=p.index<=count: p.material_index=1
    return o
def prism(n,shape,yf,yb,m,b=0):
    k=len(shape);return mesh(n,[(x,y,z) for y in (yf,yb) for x,z in shape],
        [tuple(range(k)),tuple(reversed(range(k,2*k)))]+[((i+1)%k,i,i+k,(i+1)%k+k) for i in range(k)],m,0)
def cap(n,p,w,d,h):
    return ringrock(n,p,w/2,d/2,h,snow,10,True)
assets={}
def begin(key):
    global cur
    scn=bpy.data.scenes.new(key);bpy.context.window.scene=scn
    scn.unit_settings.system='METRIC'
    cur=bpy.data.collections.new(key+'_Parts');scn.collection.children.link(cur)
    assets[key]=(scn,cur)
pine=mat('Pine','354A4A',.18); needles=mat('PineShadow','28383F',.17)
iron=mat('Iron','39404E',.38); water=mat('BasinWater','506A7F',.58)
timber=mat('FreshCut','B08762',.25); growth=mat('CutRing','785742',.3)
rag=mat('Linen','CBC0AA',.08); russet=mat('WoodGrain','82604B',.23)
def band(n, profiles, matl, N=10, phase=0, secondary=None, second_ring=0, warp=0):
    # Profiles are radiusX, radiusY, z, xOffset, yOffset. Caps are solid.
    v=[]; phase0=[2*pi*i/N+phase for i in range(N)]
    for j,(rx,ry,z,cx,cy) in enumerate(profiles):
        for a in phase0:
            u=1+warp*math.cos(3*a)+.5*warp*math.sin(5*a); dz=0 if j==0 else .30*warp*math.sin(3*a)
            v.append((cx+u*rx*math.cos(a),cy+u*ry*math.sin(a),z+dz))
    f=[tuple(range(N))]
    for j in range(len(profiles)-1):
        f.extend((j*N+i,j*N+(i+1)%N,(j+1)*N+(i+1)%N,(j+1)*N+i) for i in range(N))
    f.append(tuple(range((len(profiles)-1)*N,len(profiles)*N)))
    ob=mesh(n,v,f,matl)
    if secondary:
        ob.data.materials.append(secondary)
        for i in range(1+second_ring*N,1+(second_ring+1)*N):
            ob.data.polygons[i].material_index=1
    return ob
def cylinder_between(n,a,b,r,ma,sides=9,r2=None):
    a,b=Vector(a),Vector(b);q=(b-a).to_track_quat('Z','Y')
    verts=[]
    for pos,rad in [(a,r),(b,r if r2 is None else r2)]:
        verts += [pos+q@Vector((rad*math.cos(2*pi*i/sides),rad*math.sin(2*pi*i/sides),0)) for i in range(sides)]
    return mesh(n,verts,[tuple(range(sides)),tuple(range(sides,2*sides))]+[(i,(i+1)%sides,(i+1)%sides+sides,i+sides) for i in range(sides)],ma)
def motif(n,xz,facing,ma): return prism(n,xz,facing-.006,facing,ma)
def roof(n,cx,y0,w,d,z,m):
    # Two halves leave a clean ridge silhouette with broad eaves.
    return mesh(n,[(cx+x,y,z+h) for y in (y0-d/2,y0+d/2) for x,h in ((-w/2,0),(0,w*.23),(w/2,0),(w/2,-.04),(-w/2,-.04))],
        [(0,1,2,3,4),(5,6,7,8,9)]+[(i,(i+1)%5,(i+1)%5+5,i+5) for i in range(5)],m)

# The walking surface, not the bottom of a decorative mesh, is z=0 for every module.
# Blender x = run, Blender -y = outward; positive z = up. 1.80 m bays.
plaster=mat('WarmPlaster','DED0BA',.18);paper=mat('ShojiPaper','EAD8BA',.21)
woodlight=mat('Hinoki','A8815E',.31);frozen=mat('ColdPaper','BAC0CC',.16)
tile=mat('RoofWood','4A4051',.29);shine=mat('SnowLit','E4E6F2',.19)
bronze=mat('MutedBrass','8E7452',.38)
def named(key):begin('SM_TR_'+key)
# Chapter 1 / Art_v2. Source coordinates are always room local; gameplay geometry is not written.
from mathutils import Matrix
levels=(base/'../../../../Assets/_Project/Data/Levels').resolve()
def room(num,r):
    l=json.loads((levels/f'Sandbox_Impossible_{num:02}.json').read_text())
    return next(x for x in l['rooms'] if x['roomId']==r)
def pt(v):return (v['x'],v['z'],v['y'])
def fixture(r,k):return next(v for v in r['fixtures'] if v['id']==k)
def specs(r,prefix):return [v for v in r['fixtures'] if v['id'].startswith(prefix)]
def fbox(n,f,m,b=.009):return box(n,pt(f['center']),pt(f['size']),m,b)
steel=mat('OutdoorZinc','687F87',.42);zinc2=mat('OvercastZinc','526970',.40);zinc3=mat('NewZinc','82959A',.45)
steelblue=mat('SteelBlue','344D5A',.43); darkmetal=mat('DarkPaint','223744',.43)
rubber=mat('Gasket','232C38',.21); concrete=mat('ColdPrecast','A5B3B5',.23);concrete2=mat('PrecastSide','85999D',.28)
warm=mat('WarmMineral','BCA280',.23); warmAlt=mat('WarmMineralEdge','A58D72',.29)
tread=mat('TerrazzoWarm','B6A289',.30); bronze=mat('MutedBrass','A68357',.44); 
softwhite=mat('WarmEnamel','EFE2C7',.33);deep=mat('DarkTreadCore','515760',.33)
glassC=mat('GlassEdge','6292A2',.5);glassDark=mat('ShaftSeal','2D4557',.35)
icy=mat('ShaftMineral','A0B7C1',.28);icy2=mat('ShaftWhite','BEC9CB',.32)
blueLight=mat('ColdDiffuser','C4D7DE',.48)
Y=room(1,'Room_Y');Y6=room(6,'Room_Y');H=room(6,'Room_HALL');S=room(2,'Room_S');B=room(3,'Room_B')
report={}
def bolt(n,x,y,z,ma,normal='y'):
    p=(x,y,z)
    d={'y':(0,.013,0),'x':(.013,0,0),'z':(0,0,.014)}[normal]
    cylinder_between(n,tuple(a-b/2 for a,b in zip(p,d)),tuple(a+b/2 for a,b in zip(p,d)),.013,ma,6)
def room_record(key,num,r):report[key]={'sandbox':f'Sandbox_Impossible_{num:02}','room':r,'measurements':{}}
# A narrow utility building, not another monolithic pavilion.
named('UtilityShed360');room_record('UtilityShed360',1,'Room_Y')
shed=specs(Y,'Shed_')
assert [v['size'] for v in shed]==[v['size'] for v in specs(Y6,'Shed_')]
for f in shed:
    if f['id']!='Shed_Roof':
        x,y,z=pt(f['center']);w,d,h=pt(f['size'])
        # Recess substrate under detached folded skin; the outer reference silhouette remains 3.60 m.
        if f['id'] in ('Shed_E','Shed_W'):w-=.036
        else:d-=.036
        box('Shell_'+f['id'],(x,y,z),(w,d,h),concrete2,0)
for x in (-1.793,1.793):
    for i in range(13):
        y=-1.56+i*.263
        if y>1.60:break
        for j in range(2):
            z=.67+j*1.387
            box('Folded_Zinc_Panel',(x,y,z),(.013,.252,1.353),[steel,zinc2,steel,zinc3,steel][(i+j*2)%5],.003)
        if i%3==0:
            for z in (.29,1.43,2.72):bolt('Fold_Fastener',x,y,z,darkmetal,'x')
    for y in (-1.66,1.66):
        box('Corner_Reinforcement',(x-.018*(1 if x>0 else -1),y,1.47),(.045,.092,2.94),steelblue,.008)
    for z in (.116,2.855):
        box('Siding_Stiffener',(x,0,z),(.013,3.393,.060),steelblue,.003)
for side in (-1,1):
    y=side*1.793
    for x in (-1.515,1.515):
        for j,z in enumerate((.41,1.195,1.985,2.755)):
            box('Shed_DoorSide_Siding',(x,y,z),(.521,.014,.756),steel if j%2 else zinc2,.004)
        cylinder_between('External_UtilityConduit',(x-.067,y-side*.017,.34),(x-.067,y-side*.017,1.080),.021,steelblue,8)
        box('Utility_Service_Box',(x-.069,y-side*.013,1.075),(.154,.028,.168),darkmetal,.011)
        for zz in (1.02,1.07,1.12):box('ServiceBox_Notch',(x-.070,y+side*.003,zz),(.058,.005,.010),zinc3,.001)
    for i in range(9):
        x=-1.205+i*.30
        box('Shed_DoorHeaderPanel',(x,y,2.651),(.290,.014,.565),[zinc2,steel,zinc3][i%3],.002)
    box('Shed_VentExtruded_Sill',(0,y-side*.016,2.861),(.837,.023,.241),steelblue,.009)
    for i in range(4):
        box('Vent_Louver',(0,y+side*.002,2.789+i*.044),(.651,.009,.012),rubber,.002)
    # Fascia rolls down the two weather-facing sides; no overhang outside the 3.6m fixture.
    box('Roof_Fascia_Short',(0,side*1.765,3.112),(3.6,.070,.176),darkmetal,.008)
for x in (-1.76,1.76):box('Roof_Fascia_Long',(x,0,3.112),(.076,3.482,.176),steelblue,.008)
box('Roof_Structure',(0,0,3.061),(3.476,3.48,.122),steelblue,0)
# Roof folded standing seam is below the 3.20 m bounding datum.
for i in range(9):
    x=-1.545+i*.384
    box('Roof_Zinc_Seam',(x,0,3.152),(.375,3.444,.070),zinc2 if i%3 else steel,.003)
    box('Roof_StandingSeam',(x-.187,0,3.182),(.027,3.44,.036),steelblue,.003)
report['UtilityShed360']['measurements'].update(outerWidthDepth=[3.6,3.6],nominalHeight=3.2,doorwayClear=2.5)

named('ReciprocalHollowPillar');room_record('ReciprocalHollowPillar',6,'Room_HALL')
for f in specs(H,'Pillar_'):fbox('PillarStructural_'+f['id'],f,warm,0)
for x in (6.141,7.861):
    for jj in range(2):
        for i in range(7):
            zc=-7.37+i*.448
            if zc>-4.65:continue
            if x<6.2 and not (zc<-7.14 or zc>-4.81):continue
            box('Pillar_ShadowReveal',(x,zc,1.05+jj*4.2),(.039,.021,1.69),warmAlt,0)
for y in (-7.543,-4.457):
    for i in range(12):
        x=5.956+i*.192
        if x>8.075:break
        for zz,hh in ((.431,.65),(4.835,7.822),(9.61,.456)):
            box('Pillar_IntegralFlute',(x,y,zz),(.117,.018,hh),warmAlt if i%3==0 else warm,0)
    for z in (.188,.840,8.958,9.80):
        box('Pillar_QuoinBand',(7,y,z),(2.174,.022,.106),bronze if z==.840 else warmAlt,0)
for y in (-7.43,-4.57):box('Pillar_NorthSouthBoot',(7.0,y,.114),(2.18,.214,.227),warmAlt,0)
box('Pillar_RecessedMetalLintel',(5.899,-6.0,2.472),(.012,2.40,.162),steelblue,0)
for y in (-7.221,-4.779):
    box('Pillar_TrimWithinBlock',(5.904,y,1.137),(.010,.029,2.160),bronze,0)
box('Pillar_NavyRecessBack',(7.595,-6.0,3.18),(.011,2.487,5.73),deep,0)
report['ReciprocalHollowPillar']['measurements']['fixtureEnvelopes']=[(p['id'],p['center'],p['size']) for p in specs(H,'Pillar_')]

named('ReciprocalYardWall');room_record('ReciprocalYardWall',6,'Room_Y')
for f in specs(Y6,'Gate_Wall_'):
    n=f['id'];x,y,z=pt(f['center']);w,d,h=pt(f['size'])
    fbox('Yard_ConcreteBlock_'+n,f,concrete,0)
    ntiles=round(d/.56)
    for j in range(ntiles):
        yy=y-d/2+(j+.5)*d/ntiles
        for xx in (x-w/2+.003,x+w/2-.003):
            box('BoardForm::'+n,(xx,yy,h/2),(.010,d/ntiles-.017,h-.064),concrete2 if j%4==0 else concrete,0)
        for z1 in (.46,1.72):bolt('FormTie',x+w/2,yy,z1,steelblue,'x')
    box('YardWall_FoldedCap',(x,y,h-.034),(w+.010,d,.068),darkmetal,0)
    box('YardWall_BaseShadow',(x,y,.057),(w+.005,d,.114),concrete2,0)
report['ReciprocalYardWall']['measurements']['gateJamb_gapMetres']=2.5
g=next(v for v in Y6['standingDoors'] if v['id']=='GATE');assert g['center']['z']==6

named('PenroseFlights');room_record('PenroseFlights',2,'Room_S')
flightfixtures=sorted(specs(S,'Ledge_'),key=lambda f:f['center']['x'])
flights=[]
for fn,f in enumerate(flightfixtures+[{ 'id':'OriginalFloor','center':{'x':9,'z':0,'y':-.09},'size':{'x':6,'z':4,'y':.18}}]):
    x,y,z=pt(f['center']);w,d,h=pt(f['size']);floor=z+h/2;front=x+w/2
    assert (w,d)==(6,4)
    flights.append({'span':[x-w/2,front],'finishedFloor':floor})
    box('Penrose_Core_'+f['id'],(x,y,z-.043),(w,d,h-.086),[concrete2,warmAlt,concrete,warmAlt][fn],0)
    # The walking datum stays flush; board segmentation never creates a stair that would change the puzzle.
    slab_h=.116
    for i in range(8):
        p=x-w/2+(i+.5)*w/8
        box('Penrose_TreadBand',(p,y,floor-slab_h/2),(w/8,d,slab_h),[tread,warm,icy,concrete][(i%2+fn)%4],0)
    if fn<3:
        riser=1.5
        box('Leap_RiserMineral',(front-.009,0,floor-riser/2),(.021,3.98,riser),deep,0)
        for z0 in (floor-.038,floor-riser+.062):
            box('Riser_BurnishedEdge',(front+.006,0,z0),(.014,3.99,.048),bronze if z0>floor-.1 else steelblue,0)
        for yy in (-1.28,0,1.28):
            for k in range(2):
                q=yy+k*.105-.052
                box('Downstep_LightTongue',(front+.012,q,floor-.127),(.015,.063,.053),softwhite,0)
    # Individual rails end behind each drop; no continuous rail through intermediate air and no false handholds.
    # Outer mount is wall side of usable 4m deck; leave all generated door approaches in the centre.
    xa=x-w/2+(.79 if fn==0 else .22);xb=x+w/2-(.41 if fn<3 else .68)
    for yy in (-1.913,1.913):
        # 4F north-facing exit is at x=-9. Split that rail completely.
        spans=[(xa,-10.41),(-7.59,xb)] if fn==0 and yy>0 else [(xa,xb)]
        for a,b in spans:
            if b-a<.17:continue
            cylinder_between('Penrose_Handrail',(a,yy,floor+1.012),(b,yy,floor+1.012),.032,bronze,10)
            for xx in (a+.058,(a+b)/2,b-.058):
                box('Rail_WallShoe',(xx,yy+math.copysign(.045,yy),floor+.809),(.102,.039,.120),darkmetal,0)
                bars('Rail_Bracket',(xx,yy+math.copysign(.038,yy),floor+.792),(xx,yy,floor+1.012),.035,.038,steelblue)
report['PenroseFlights']['measurements']['flights']=flights

named('SidewaysShaftLiner');room_record('SidewaysShaftLiner',3,'Room_B')
W,D,Hh=pt(B['size']);tf=B.get('wallThickness',.25)
# The West (+X up for player) surface owns the original WindowGlass collider and generated transparent material.
# Only East, North and the horizontal-world floor/ceiling (which read as side walls inside B) are taken over.
box('Shaft_DeepOppositeWall',(W/2+tf/2,0,Hh/2),(tf,D,Hh),icy,0)
box('Shaft_EndWall',(0,D/2+tf/2,Hh/2),(W,tf,Hh),concrete2,0)
box('Shaft_WorldFloor',(0,0,-tf/2),(W,D,tf),icy2,0)
box('Shaft_WorldCeiling',(0,0,Hh+tf/2),(W,D,tf),icy2,0)
for j in range(8):
    yy=-6.125+j*1.75
    # Aligned to the player's gravity orientation: slender edge ribs land beside glass, not across it.
    for zz in (.026,Hh-.026):
        box('Shaft_FlankingRib',(0,yy,zz),(3.908,.100,.048),glassDark,0)
        box('Shaft_RibCore',(0,yy,zz),(3.86,.053,.056),icy,0)
        for x in (-1.55,1.55):
            box('Shaft_ColdEndDiffuser',(x,yy,zz+(.024 if zz<Hh/2 else -.024)),(.23,.048,.011),blueLight,0)
    for zc in (.361,Hh-.361):
        box('Shaft_LongitudinalTrace',(W/2-.008,yy,zc),(.029,1.70,.028),steelblue,0)
    for zc in (.13,Hh-.13):
        btn=box('Shaft_GasketPanel',(W/2-.012,yy,zc),(.035,1.614,.130),icy2,0)
for zz in (.075,Hh-.075):box('Shaft_EndSeal',(0,D/2-.008,zz),(3.96,.025,.095),glassDark,0)
report['SidewaysShaftLiner']['measurements'].update(width=W,depth=D,worldHeight=Hh,localGravity=B['gravity'])
named('SidewaysGlassFloorFrame');room_record('SidewaysGlassFloorFrame',3,'Room_B')
win=B['windows'][0];assert win['wall']=='West' and win['frameThickness']==0
bx=-W/2;cy=win['offset'];hZ=win['height'];dY=win['width'];cz=win['elevation']+hZ/2
for yy in (cy-dY/2-.047,cy+dY/2+.047):
    box('Glass_Side_Seat',(bx-.018,yy,cz),(.035,.089,hZ+.170),glassDark,0)
    box('Glass_SeatHighlight',(bx-.0004,yy,cz),(.0012,.028,hZ+.12),glassC,.0003)
for zz in (cz-hZ/2-.045,cz+hZ/2+.045):
    box('Glass_End_Seat',(bx-.018,cy,zz),(.035,dY,.085),glassDark,0)
    for j in range(9):
        y=cy-dY/2+(j+.5)*dY/9
        box('Glass_Graduation',(bx+.0007,y,zz),(.0014,.049,.020),bronze,.0003)
report['SidewaysGlassFloorFrame']['measurements'].update(glazingWindowMetres=[dY,hZ],finishedGlassPlaneX=bx,walkSurface='Keep original generated WindowGlass and collider; trim never crosses clear opening.')

def mesh_stats(obs):
    v=[];bad=0;tri=0;materials=set()
    for o in obs:
        if o.type!='MESH':continue
        e=o.evaluated_get(bpy.context.evaluated_depsgraph_get());m=e.to_mesh();m.calc_loop_triangles();tri+=len(m.loop_triangles)
        v.extend(o.matrix_world@p.co for p in m.vertices);materials.update(n.name.split('.')[0] for n in m.materials if n)
        bm=bmesh.new();bm.from_mesh(m)
        bad+=sum(not t.is_manifold for t in bm.edges)+sum(f.calc_area()<1e-11 for f in bm.faces)
        bm.free();e.to_mesh_clear()
    return dict(tris=tri,bounds=[[min(p[i] for p in v) for i in range(3)],[max(p[i] for p in v) for i in range(3)]],bad=bad,materials=sorted(materials))
for key,entry in report.items():
    full='SM_TR_'+key;ss,c=assets[full];bpy.context.window.scene=ss
    # BVH checks use exact room-local coordinates before export, independent of Unity scene hierarchy.
    from mathutils.bvhtree import BVHTree
    verts=[];faces=[]
    for o in c.objects:
        e=o.evaluated_get(bpy.context.evaluated_depsgraph_get());m=e.to_mesh();m.calc_loop_triangles();j=len(verts)
        verts.extend(o.matrix_world@p.co for p in m.vertices);faces.extend(tuple(j+i for i in f.vertices) for f in m.loop_triangles);e.to_mesh_clear()
    tree=BVHTree.FromPolygons(verts,faces,all_triangles=True)
    rays=[]
    if key=='UtilityShed360':
        rays=[((x,y,z),(0,direction,0),.52) for x in (-1.07,-.7,0,.7,1.07) for z in (.18,.82,1.64,2.16) for y,direction in [(-2,-1),(2,1)]]
        rays=[(p,(0,-d[1],0),l) for p,d,l in rays]
    elif key=='ReciprocalHollowPillar':
        rays=[((5.45,y,z),(1,0,0),.84) for y in (-7.06,-6.6,-6,-5.4,-4.94) for z in (.16,.80,1.73,2.16)]
    elif key=='ReciprocalYardWall':
        rays=[((5.12,y,z),(1,0,0),.88) for y in (4.92,5.5,6,6.5,7.08) for z in (.16,.85,1.64,2.16)]
    elif key=='SidewaysGlassFloorFrame':
        rays=[((-2.30,y,z),(1,0,0),.56) for y in (-3.49,-2.7,-2,-1.3,-.51) for z in (.81,1.2,2.1,3.19)]
    for origin,d,l in rays:
        assert tree.ray_cast(Vector(origin),Vector(d),l)[0] is None,(key,origin)
    a=mesh_stats(list(c.objects));assert a['bad']==0,(key,a)
    if key=='UtilityShed360':
        bb=a['bounds'];assert max(abs(bb[0][0]+1.8),abs(bb[1][0]-1.8),abs(bb[0][1]+1.8),abs(bb[1][1]-1.8))<.015,bb
    for o in c.objects:o.modifiers.new('TriangulateForFBX','TRIANGULATE')
    bpy.ops.object.select_all(action='SELECT');bpy.context.view_layer.objects.active=next(iter(c.objects))
    bpy.ops.object.convert(target='MESH');bpy.ops.object.join()
    final=bpy.context.object;final.name=full
    bpy.context.scene.cursor.location=(0,0,0);bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
    p=out/(full+'.fbx')
    assert bpy.ops.export_scene.fbx(filepath=str(p),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',
       apply_unit_scale=True,bake_space_transform=True,apply_scale_options='FBX_SCALE_UNITS',use_triangles=True,bake_anim=False)=={'FINISHED'}
    re=bpy.data.scenes.new('FBX_RoundTrip');bpy.context.window.scene=re
    assert bpy.ops.import_scene.fbx(filepath=str(p))=={'FINISHED'}
    b=mesh_stats(list(re.objects));assert b['bad']==0 and b['tris']==a['tris'] and b['materials']==a['materials'],(a,b)
    assert all(abs(i-j)<.0025 for q,r in zip(a['bounds'],b['bounds']) for i,j in zip(q,r))
    for o in list(re.objects):bpy.data.objects.remove(o,do_unlink=True)
    bpy.context.window.scene=ss;bpy.data.scenes.remove(re)
    entry.update(rays=len(rays),mesh=b,file=p.name)
used={n for a in report.values() for n in a['mesh']['materials']}
(out/'Materials.json').write_text(json.dumps({'source':'NULL SPACE first-priority impossible-space production trim','materialRecipes':{k:v for k,v in colors.items() if k in used}},indent=2)+'\n')
(out/'QA.json').write_text(json.dumps(report,indent=2)+'\n')
bpy.context.window.scene=assets['SM_TR_UtilityShed360'][0]
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(base/'Impossible_Trailer_Kit.blend'))
print('TRAILER KIT READY',[(k,v['mesh']['tris'],v['rays']) for k,v in report.items()])
