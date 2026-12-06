"""Inn threshold scenery props for NULL SPACE / Snow Inn."""
import bpy, bmesh, math, random, json, sys, os
from pathlib import Path
from mathutils import Vector, Matrix
from math import pi
base=Path(__file__).resolve().parent
out=(base/'../../../../Assets/_Project/Art/Models/Parts/SnowInnOnsenGuestroom').resolve()
bpy.ops.wm.read_factory_settings(use_empty=True)
rng=random.Random(602)
sc=bpy.context.scene
sc.name='00 / Snow Inn - Onsen and Guestroom'
sc.unit_settings.system='METRIC'
colors={}
def mat(name,h,s):
    def lin(c): return c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4
    m=bpy.data.materials.new('M_OG_'+name)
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

glaze=mat('Celadon','547C79',.55);deep=mat('CeramicIndigo','394562',.47);clay=mat('Stoneware','AA8B73',.38)
kashmir=mat('IvoryLinen','DDD0B5',.17);flax=mat('WovenReed','A3966C',.22); straw=mat('Tatami','B1A474',.19)
inkbrush=mat('ScreenInk','565B70',.12);muted=mat('QuiltLining','576187',.15);bronze=mat('MutedBrass','8E7452',.38)
stonewarm=mat('BasinStone','686A7F',.28); tea=mat('Tea','6E502E',.36); faded=mat('LinenSeam','ACA389',.13)

# Box shapes with explicitly rounded low-poly corners for upholstery and baskets.
def soft(n,p,d,m,b):
    return box(n,p,d,m,b)
def roundv(n,x,y,z,scale,profile,m,N=16,sy=1):
    return band(n,[(r*scale,r*scale*sy,z+h*scale,x,y) for r,h in profile],m,N)
def cup(n,x,y,z,s=1,m=glaze,liquid=False):
    roundv(n,x,y,z,s,[(.052,0),(.058,.016),(.078,.092),(.072,.101),(.061,.101),(.048,.028)],m)
    if liquid:roundv(n+'_Tea',x,y,z+.059*s,s,[(.052,0),(.057,.011)],tea)
def rosette(n,x,y,z,size,m):
    shapes=[(x,z+size),(x+size*.70,z),(x,z-size),(x-size*.70,z)]
    return motif(n,shapes,y,m)
def crease(n,x0,x1,ys,z,m):
    for j,y in enumerate(ys):
        box(n+'_'+str(j),((x0+x1)/2,y,z),(x1-x0,.010,.005),m,0)
def hexfast(n,x,y,z,ma):
    cylinder_between(n,(x,y+.006,z),(x,y-.006,z),.020,ma,6)
def gable_mark(n,x,y,z,w,h,ma):
    motif(n,[(x-w,z),(x-.52*w,z+h*.56),(x-.19*w,z+h*.39),(x+.29*w,z+h),(x+w,z),(x+.80*w,z),(x+.27*w,z+.78*h),(x-.20*w,z+.21*h),(x-.49*w,z+.38*h),(x-.80*w,z)],y,ma)

begin('SM_OG_HinokiPrivacyScreen')
for x in (-.61,.61):
    box('Screen_Foot',(x,.015,.060),(.204,.422,.12),bark,.016)
    box('Screen_Post',(x,.010,.805),(.109,.111,1.49),wood,.011)
for z in (.257,.625,1.291,1.506):
    box('Screen_Rail',(0,.015,z),(1.242,.074,.091),wood,.009)
for i in range(16):
    x=-.546+i*.073
    box('Screen_CedarSlat_'+str(i),(x,.016,.883),(.048,.034,1.247),russet if i%4==0 else flax,.005,rz=.245)
for x in (-.61,.61):
    box('Screen_Cap',(x,.009,1.561),(.137,.138,.07),bark,.011)
    for z in (.624,1.293):
        hexfast('Screen_BronzePeg',x,-.051,z,bronze)

begin('SM_OG_PoolsideLinenStand')
for x in (-.415,.415):
    for y in (-.175,.175):
        box('Stand_Leg',(x,y,.53),(.067,.070,1.06),bark,.009)
    box('Stand_SideBrace',(x,0,.21),(.062,.386,.071),wood,.008)
for z in (.222,.543,.899):
    for i in range(5):
        y=-.177+i*.088
        box('Stand_ShelfSlat',(0,y,z),(.832,.084,.036),wood if i%2 else russet,.005)
for x,y,z,w,d,h,ma in [
    (-.173,.01,.271,.315,.272,.062,kashmir),(-.156,.035,.329,.300,.258,.059,muted),(-.168,.039,.383,.277,.230,.052,kashmir),
    (.187,.036,.595,.329,.237,.062,muted),(.173,.038,.65,.287,.225,.048,kashmir),
    (-.196,.021,.950,.295,.258,.064,kashmir),(-.218,.032,1.006,.273,.224,.053,muted)]:
    soft('Stand_FoldedTowel',(x,y,z),(w,d,h),ma,.015)
for i in range(3):
    y=-.069+i*.090
    cylinder_between('Stand_RolledTowel',(.07,y,.951),(.325,y,.951),.040,kashmir,10)
    cylinder_between('Stand_RollSeam',(.319,y,.951),(.328,y,.951),.027,faded,10)
    cylinder_between('Stand_RollCore',(.326,y,.951),(.330,y,.951),.012,kashmir,10)

begin('SM_OG_RinseStationSet')
# Low hinoki washing stool and two nested, open ceramic bowls.
for x in (-.185,.185):
    box('Rinse_StoolTrestle',(x,.098,.102),(.085,.335,.204),wood,.012)
for i in range(4):
    y=-.060+i*.107
    box('Rinse_SeatSlat',(0,y,.227),(.500,.101,.061),flax,.009)
for x in (-.167,.167):
    box('Rinse_StoolPeg',(x,-.056,.259),(.041,.041,.008),bark,.003)
def rinsebowl(x,y,z,s,m):
    roundv('Rinse_OpenBowl',x,y,z,s,[(.095,0),(.131,.033),(.218,.126),(.224,.154),(.213,.167),(.199,.151),(.154,.075),(.088,.039)],m)
rinsebowl(.444,-.032,0,1,glaze)
rinsebowl(.444,-.032,.048,.815,deep)
box('Rinse_WoodThroat',(.00,.15,.019),(.303,.061,.038),russet,.005)
# Small handled scrub brush sitting on the stool, no gameplay affordance.
box('Rinse_BrushHandle',(.012,.043,.289),(.184,.083,.060),wood,.014,rz=.13)
for i in range(6):
    box('Rinse_BrushBristles',(-.228+i*.028,.015,.271),(.024,.068,.028),flax,.004)

begin('SM_OG_BathAmenityTray')
box('Amenity_Base',(0,0,.051),(.982,.373,.102),bark,.018)
box('Amenity_Inset',(0,0,.104),(.916,.326,.026),wood,.008)
for y in (-.167,.167):
    box('Amenity_RaisedEdge',(0,y,.132),(.938,.036,.043),russet,.007)
for x in (-.462,.462):
    box('Amenity_EndEdge',(x,0,.143),(.045,.345,.066),russet,.008)
for i,(x,y,s,m) in enumerate([(-.253,-.010,.95,deep),(0,.004,1.31,glaze),(.255,.022,1.12,clay)]):
    roundv('Amenity_CeramicBody',x,y,.115,s,[(.072,0),(.087,.028),(.099,.089),(.096,.169),(.068,.217),(.068,.237)],m)
    roundv('Amenity_Collar',x,y,.115,s,[(.068,.195),(.074,.202),(.074,.217),(.068,.222)],kashmir)
    roundv('Amenity_WoodLid',x,y,.115,s,[(.072,.237),(.077,.244),(.072,.266),(.043,.275)],wood)
    roundv('Amenity_LidKnob',x,y,.115,s,[(.021,.268),(.028,.280),(.026,.297)],wood)

begin('SM_OG_TatamiFuton')
# Size references the 0.9 m tatami module; loose bedding, not a sleep interaction.
soft('Futon_Mattress',(0,0,.090),(.972,1.982,.18),kashmir,.061)
soft('Futon_QuiltLining',(0,-.231,.184),(1.008,1.525,.061),muted,.020)
soft('Futon_Quilt',(0,-.243,.221),(.989,1.475,.085),indigo,.033)
soft('Futon_Foldback',(0,.433,.246),(.982,.160,.102),muted,.038)
soft('Futon_Pillow',(0,.760,.228),(.583,.301,.109),kashmir,.048)
for x in (-.347,-.171,0,.171,.347):
    box('Futon_QuiltStitch',(x,-.263,.264),(.006,1.258,.004),muted,.001)
for y in (-.77,-.54,-.31,-.08,.15):
    box('Futon_CrossStitch',(0,y,.264),(.850,.006,.003),muted,.0008)
for x in (-.239,.239):
    box('Futon_PillowSeam',(x,.760,.281),(.008,.227,.003),faded,.0007)

begin('SM_OG_ChabudaiTeaSet')
for x in (-.359,.359):
    for y in (-.199,.199):
        box('TeaTable_LowLeg',(x,y,.140),(.104,.102,.28),bark,.012)
box('TeaTable_Underside',(0,0,.265),(.874,.560,.089),bark,.021)
box('TeaTable_LacquerTop',(0,0,.327),(1.065,.652,.105),wood,.031)
box('TeaTable_RecessedTray',(-.018,.015,.394),(.635,.422,.036),bark,.011)
for y in (-.181,.211):box('TeaTable_TrayRail',(-.018,y,.423),(.635,.026,.035),russet,.006)
for x in (-.324,.289):box('TeaTable_TrayEnd', (x,.014,.423),(.026,.398,.035),russet,.006)
hx,hy,hz=-.109,.063,.412
roundv('TeaTable_Teapot',hx,hy,hz,1,[(.073,0),(.103,.031),(.126,.093),(.106,.143),(.073,.166)],glaze)
roundv('TeaTable_TeapotLid',hx,hy,hz,1,[(.068,.16),(.077,.168),(.064,.187),(.025,.198)],glaze)
roundv('TeaTable_TeapotLidKnob',hx,hy,hz,1,[(.023,.194),(.024,.212),(.015,.223)],glaze)
cylinder_between('Teapot_SpoutBase',(hx-.088,hy-.027,hz+.068),(hx-.178,hy-.067,hz+.100),.036,glaze,12,.026)
cylinder_between('Teapot_SpoutTip',(hx-.170,hy-.064,hz+.099),(hx-.221,hy-.078,hz+.153),.028,glaze,12,.018)
for i in range(8):
    a=i*pi/8;b=(i+1)*pi/8
    p=(hx+.115+.077*math.sin(a),hy,hz+.047+(1-math.cos(a))*.047)
    q=(hx+.115+.077*math.sin(b),hy,hz+.047+(1-math.cos(b))*.047)
    cylinder_between('Teapot_HandleSegment',p,q,.015,glaze,8)
# Cups use their own ceramic colors and may be read separately against the tray.
cup("Yunomi_Indigo",.151,-.097,.412,.91,deep,True)
cup("Yunomi_Celadon",.197,.085,.412,1.0,glaze,True)

begin('SM_OG_TansuLatticeCabinet')
for x in (-.551,.551):
    for y in (-.184,.184):
        box('Tansu_Foot',(x,y,.080),(.151,.125,.16),bark,.012)
box('Tansu_CabinetCarcass',(0,.028,.617),(1.294,.481,.951),wood,.024)
box('Tansu_TopLedge',(0,0,1.098),(1.371,.556,.094),russet,.017)
box('Tansu_Recess',(0,-.222,.619),(1.174,.041,.848),bark,.007)
for side in (-1,1):
    x=side*.294
    box('Tansu_DoorPanel',(x,-.248,.661),(.553,.044,.721),indigo,.008)
    for u in (-.258,.258):box('Tansu_DoorFrame',(x+u,-.272,.661),(.041,.028,.721),wood,.006)
    for h in (.315,1.007):box('Tansu_DoorRail',(x,-.275,h),(.559,.031,.048),russet,.006)
    for i in range(8):
        u=-.214+i*.0611
        box('Tansu_VerticalLattice',(x+u,-.275,.689),(.018,.021,.557),wood,.003)
    for z in (.518,.705,.891):box('Tansu_CrossLattice',(x,-.281,z),(.475,.020,.017),wood,.002)
    box('Tansu_IronPull',(x-side*.209,-.304,.391),(.055,.040,.093),iron,.009)
box('Tansu_LowerRail',(0,-.267,.254),(1.212,.088,.075),bark,.011)
for side in (-1,1):box('Tansu_SideStile',(side*.622,-.240,.646),(.081,.079,.918),bark,.009)

begin('SM_OG_TokonomaPanel')
# Free-standing shallow display module: decorative painted mountain, ceramic vase, winter twig.
box('Tokonoma_StoneSill',(0,0,.076),(1.298,.461,.152),bark,.021)
box('Tokonoma_CedarStage',(0,-.002,.162),(1.276,.450,.049),wood,.011)
box('Tokonoma_IvoryBack',(0,.179,.907),(1.182,.091,1.464),faded,.022)
for x in (-.618,.618):
    box('Tokonoma_Post',(x,.155,.95),(.079,.119,1.598),wood,.010)
box('Tokonoma_TopBeam',(0,.141,1.767),(1.294,.161,.108),bark,.015)
x=-.239
box('Tokonoma_MountingSilk',(x,.110,1.069),(.459,.019,1.112),indigo,.008)
box('Tokonoma_PaintedPaper',(x,.096,1.107),(.367,.015,.808),kashmir,.006)
gable_mark('Tokonoma_MountainLine',x,.088,1.021,.153,.216,inkbrush)
rosette('Tokonoma_Moon',x+.088,.087,1.332,.042,bronze)
for z in (.510,1.636):cylinder_between('Tokonoma_ScrollRod',(x-.255,.105,z),(x+.255,.105,z),.022,wood,10)
roundv('Tokonoma_CeladonVase',.349,-.045,.187,1.43,[(.074,0),(.113,.043),(.125,.111),(.101,.206),(.052,.255),(.062,.291),(.052,.301),(.040,.279),(.032,.236)],glaze)
for i,(a,b) in enumerate([
    ((.349,-.043,.552),(.273,-.04,.869)),((.273,-.04,.869),(.224,-.035,1.050)),((.289,-.039,.813),(.394,-.036,.983)),
    ((.297,-.04,.773),(.435,-.070,.861)),((.269,-.038,.891),(.164,-.021,.936)),((.393,-.036,.978),(.433,-.029,1.054))]):
    cylinder_between('Tokonoma_WinterTwig',a,b,max(.007,.016-.0016*i),wood,7,max(.003,.011-.0013*i))
def stats(obs):
    coords=[]; tris=0;mats=set(); bad=0
    for o in obs:
        if o.type!='MESH':continue
        v=o.evaluated_get(bpy.context.evaluated_depsgraph_get()); me=v.to_mesh()
        me.calc_loop_triangles();tris+=len(me.loop_triangles)
        coords += [o.matrix_world @ t.co for t in me.vertices]
        mats.update(m.name for m in me.materials if m)
        bm=bmesh.new();bm.from_mesh(me)
        bad+=sum(not e.is_manifold for e in bm.edges)+sum(f.calc_area()<1e-10 for f in bm.faces)
        bm.free();v.to_mesh_clear()
    lo=[min(v[i] for v in coords) for i in range(3)]
    hi=[max(v[i] for v in coords) for i in range(3)]
    return {'triangles':tris,'boundsMetres':[lo,hi],'materialSlots':sorted(mats),'invalidOrOpenEdgesAndFaces':bad}
report={}
for key,(ss,c) in assets.items():
    bpy.context.window.scene=ss
    bpy.ops.object.select_all(action='DESELECT')
    for o in c.objects:
        bpy.context.view_layer.objects.active=o;o.select_set(True)
        o.modifiers.new('Game_Triangulation','TRIANGULATE')
    # One draw submission per used material, and a clear floor-origin pivot.
    bpy.ops.object.convert(target='MESH')
    bpy.ops.object.join()
    o=bpy.context.object;o.name=key;o.data.name=key+'_Mesh'
    bpy.context.scene.cursor.location=(0,0,0);bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
    floor_z=stats([o])['boundsMetres'][0][2]
    o.data.transform(Matrix.Translation((0,0,-floor_z)));o.data.update();bpy.context.view_layer.update()
    entry=stats([o]);assert entry['invalidOrOpenEdgesAndFaces']==0,(key,entry)
    assert abs(entry['boundsMetres'][0][2])<.002 and entry['triangles']<4000,(key,entry)
    path=out/(key+'.fbx')
    ok=bpy.ops.export_scene.fbx(filepath=str(path),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',use_triangles=True,bake_anim=False)
    assert ok=={'FINISHED'} and path.stat().st_size>1000
    check=bpy.data.scenes.new('ROUNDTRIP');bpy.context.window.scene=check
    assert bpy.ops.import_scene.fbx(filepath=str(path))=={'FINISHED'}
    re=stats(check.objects);assert re['triangles']==entry['triangles'] and {n.split('.')[0] for n in re['materialSlots']}==set(entry['materialSlots']),(entry,re)
    assert all(abs(a-b)<.002 for x,y in zip(entry['boundsMetres'],re['boundsMetres']) for a,b in zip(x,y)),(entry,re)
    assert re['invalidOrOpenEdgesAndFaces']==0,(key,re)
    report[key]={'source':entry,'roundTrip':re,'fileBytes':path.stat().st_size}
    for obj in list(check.objects):bpy.data.objects.remove(obj,do_unlink=True)
    bpy.context.window.scene=ss;bpy.data.scenes.remove(check)
bpy.context.window.scene=sc
cur=bpy.data.collections.new('Preview_Only');sc.collection.children.link(cur)
placements=[(-3.21,1.36,.04),(-1.11,1.34,.04),(1.14,1.35,.04),(3.30,1.35,.04),
    (-3.21,-1.24,.04),(-1.10,-1.34,.04),(1.17,-1.25,.04),(3.32,-1.20,.04)]
for (key,(_,c)),loc in zip(assets.items(),placements):
    for ob in c.objects:
        item=ob.copy();cur.objects.link(item);item.location=loc
box('Bathside_Stone_Platform',(0,1.48,-.092),(9.11,2.42,.259),stonewarm,.061)
box('Guestroom_Warmwood_Platform',(0,-1.45,-.092),(9.11,2.88,.259),russet,.061)
for i in range(9):
    x=-4.02+i*1.004
    box('Showcase_Tatami_'+str(i),(x,-1.45,.014),(0.989,2.69,.052),straw,.017)
box('Studio_Floor',(0,0,-.255),(200,200,.065),frost,0)
def aim(o,p):o.rotation_euler=(Vector(p)-o.location).to_track_quat('-Z','Y').to_euler()
def light(name,p,e,c,size):
    d=bpy.data.lights.new(name,'AREA');d.energy=e;d.color=c;d.shape='DISK';d.size=size
    o=bpy.data.objects.new(name,d);sc.collection.objects.link(o);o.location=p;aim(o,(0,0,0))
light('Rose_Dawn',(-3,-4,5.5),780,(1,.72,.59),5)
light('Indigo_Sky',(2,1,6),1080,(.63,.72,1),5)
light('Lavender_Rim',(-1,3,3),700,(.88,.75,1),3)
world=bpy.data.worlds.new('Cold ambient');sc.world=world;world.use_nodes=True
world.node_tree.nodes.get('Background').inputs[0].default_value=(.43,.50,.75,1)
world.node_tree.nodes.get('Background').inputs[1].default_value=.31
camd=bpy.data.cameras.new('Trail_Camera');cam=bpy.data.objects.new('Trail_Camera',camd);sc.collection.objects.link(cam)
cam.location=(1.20,-12.7,11.8);aim(cam,(0,.03,.55));camd.type='ORTHO';camd.ortho_scale=10.45;sc.camera=cam
sc.render.engine='CYCLES';sc.cycles.samples=24;sc.cycles.use_denoising=True
sc.render.resolution_x=1700;sc.render.resolution_y=1200;sc.render.resolution_percentage=100
sc.render.image_settings.file_format='PNG';sc.render.filepath='//Onsen_Guestroom_Preview.png'
for panel in bpy.data.screens:
    for a in panel.areas:
        if a.type=='VIEW_3D':
            a.spaces.active.region_3d.view_perspective='CAMERA';a.spaces.active.shading.color_type='MATERIAL'
(out/'Materials.json').write_text(json.dumps({'source':'Snow Inn / Onsen and Guestroom','materialRecipes':{m:c for m,c in colors.items() if any(m in e['source']['materialSlots'] for e in report.values())}},indent=2)+'\n')
(base/'MeshAndFBX_QA.json').write_text(json.dumps(report,indent=2)+'\n')
bpy.ops.wm.save_as_mainfile(filepath=str(base/'SnowInn_OnsenGuestroom.blend'))
bpy.ops.render.render(write_still=True)
for o in cur.objects:
    if o.name.startswith("SM_OG_"):
        o.data=o.data.copy()
        mod=o.modifiers.new("QA_Wireframe","WIREFRAME");mod.thickness=.004;mod.use_even_offset=False
        o.data.materials.clear();o.data.materials.append(bark)
sc.render.engine='BLENDER_WORKBENCH';sc.display.shading.light='STUDIO';sc.display.shading.color_type='MATERIAL'
sc.display.shading.show_cavity=True
cam.location=(-2.3,-11.5,11.5);aim(cam,(.05,0,.59))
sc.render.filepath='//Onsen_Guestroom_Wire.png';bpy.ops.render.render(write_still=True)
print(json.dumps(report))
