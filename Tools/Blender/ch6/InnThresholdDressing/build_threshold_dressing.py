"""Inn threshold scenery props for NULL SPACE / Snow Inn."""
import bpy, bmesh, math, random, json, sys, os
from pathlib import Path
from mathutils import Vector, Matrix
from math import pi
base=Path(__file__).resolve().parent
out=(base/'../../../../Assets/_Project/Art/Models/Parts/SnowInnThresholdDressing').resolve()
bpy.ops.wm.read_factory_settings(use_empty=True)
rng=random.Random(602)
sc=bpy.context.scene
sc.name='00 / Snow Inn - Threshold Dressing'
sc.unit_settings.system='METRIC'
colors={}
def mat(name,h,s):
    def lin(c): return c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4
    m=bpy.data.materials.new('M_ITD_'+name)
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

begin('SM_ITD_TrailMapBoard')
for x in (-.49,.49):
    ringrock('Board_StoneFoot',(x,.04,0),.148,.127,.105,basalt)
    box('Board_Upright',(x,.045,.78),(.110,.125,1.46),bark,.012)
box('Board_Back',(0,.03,1.076),(1.02,.12,.716),wood,.024)
box('Board_Indigo',(0,-.040,1.074),(.895,.022,.606),indigo,.01)
for x in (-.461,.461):box('Board_Stile',(x,-.064,1.074),(.069,.043,.675),russet,.007)
for z in (.765,1.392):box('Board_Rail',(0,-.061,z),(.974,.058,.058),wood,.007)
motif('Board_Ridge',[(-.37,1.03),(-.218,1.216),(-.16,1.153),(-.019,1.283),(.113,1.134),(.192,1.194),(.371,1.025),(.312,1.025),(.19,1.139),(.106,1.075),(-.019,1.219),(-.155,1.096),(-.216,1.163),(-.309,1.03)],-.055,oyster)
for i,(x,z) in enumerate([(-.27,.925),(-.17,.87),(-.065,.91),(.032,.968),(.14,.935),(.244,.884)]):
    box('Board_TrailInlay',(x,-.058,z),(.055,.009,.018),oyster,0,rz=0)
roof('Board_CedarCanopy',0,.045,1.28,.499,1.443,bark)
roof('Board_SnowMantle',0,.038,1.35,.525,1.485,snow)
for x in (-.37,.36):
    cap('Board_EaveSnow',(x,-.175,1.467),.35,.18,.069)

begin('SM_ITD_WindBentPine')
cylinder_between('Pine_Base',(0,0,0),(.065,.021,.84),.100,bark,9,.077)
cylinder_between('Pine_Spine',(.065,.021,.82),(.43,.035,2.21),.078,bark,9,.035)
for i,(p,q) in enumerate([((.07,0,.75),(-.48,-.15,1.12)),((.13,.01,.99),(.62,.13,1.33)),((.22,0,1.38),(-.126,.21,1.68)),((.32,.02,1.70),(.61,-.19,1.93))]):
    cylinder_between('Pine_Branch_'+str(i),p,q,.051,bark,7,.026)
for i,(x,y,z,w,h) in enumerate([(-.25,-.11,.86,.67,.69),(.34,.10,1.078,.62,.64),(.004,.19,1.392,.51,.58),(.38,-.125,1.625,.51,.62),(.452,.003,1.91,.374,.584)]):
    band('Pine_Needles_'+str(i),[(w,.68*w,z,x,y),(.94*w,.64*w,z+.105*h,x,y),(.55*w,.41*w,z+.60*h,x+.058,y),(.065,.052,z+h,x+.167,y)],pine,10,i*.15,needles,0,.095)
    band('Pine_SnowShelf_'+str(i),[(.77*w,.54*w,z+.299*h,x+.030,y),(.78*w,.54*w,z+.400*h,x+.033,y),(.44*w,.34*w,z+.75*h,x+.073,y),(.069,.056,z+h+.039,x+.166,y)],snow,10,i*.15,frost,0,.075)
cap('Pine_Drift',(0,.016,.005),.81,.65,.15)

begin('SM_ITD_SplitBasaltCluster')
for i,(x,y,rx,ry,h) in enumerate([(-.31,-.06,.37,.277,.57),(.27,.049,.46,.294,.885),(.59,.182,.18,.165,.26)]):
    band('Rock_Column_'+str(i),[(rx*.85,ry*.87,0,x,y),(rx,ry,.20*h,x-.018,y),(rx*.91,ry*.96,.78*h,x+.054,y+.049),(rx*.60,ry*.61,h,x+.075,y+.075)],basalt,7,i*.45,stone,1,.14)
    band('Rock_Lid_'+str(i),[(rx*.74,ry*.78,h*.835,x+.072,y+.067),(rx*.78,ry*.79,h*.88,x+.068,y+.069),(rx*.60,ry*.62,h+.055,x+.083,y+.074),(rx*.29,ry*.29,h+.104,x+.12,y+.059)],snow,7,i*.45,frost,0,.07)
for i,(x,y,r) in enumerate([(-.47,-.295,.175),(.04,-.382,.16),(.49,-.215,.205)]):
    ringrock('Rock_Talus_'+str(i),(x,y,0),r,r*.83,.14,stone,7)
    cap('Rock_TalusSnow_'+str(i),(x+.016,y,.111),r*1.8,r*1.48,.071)

begin('SM_ITD_GenkanBench')
for x in (-.50,.50):
    for y in (-.145,.145):
        box('Bench_SplayedLeg',(x,y,.223),(.104,.092,.446),bark,.013,rz=x*.09)
    box('Bench_Stretcher',(x,0,.154),(.087,.319,.086),wood,.006)
for y in (-.14,.14):box('Bench_Apron',(0,y,.371),(1.159,.065,.132),wood,.009)
for i in range(4):
    box('Bench_Slat_'+str(i),(0,-.179+i*.114,.449),(1.32,.106,.072),wood if i%2 else russet,.012)
for x in (-.54,.54):
    for y in (-.187,.159):box('Bench_Peg',(x,y,.486),(.037,.036,.010),bark,.002)
# A thick folded fabric stack, with indigo bands visible on the visitor side.
box('Bench_FoldedCloth',(.377,.035,.514),(.313,.274,.059),indigo,.023,rz=-.09)
box('Bench_TowelTop',(.373,.034,.557),(.276,.232,.042),rag,.014,rz=-.09)
box('Bench_TowelFold',(.383,-.076,.541),(.257,.034,.034),rag,.009,rz=-.09)
for y in (-.029,.010):box('Bench_TowelStripe',(.369,y,.578),(.226,.015,.004),indigo,.001,rz=-.09)

begin('SM_ITD_CedarFirewoodRack')
for x in (-.529,.529):
    box('Rack_Skid',(x,0,.054),(.151,.59,.108),bark,.014)
    for y in (-.212,.212):
        box('Rack_Post',(x,y,.537),(.086,.082,.929),wood,.009)
    box('Rack_EndKnee',(x,0,.283),(.072,.495,.063),wood,.009)
for y in (-.177,.175):
    box('Rack_BottomBeam',(0,y,.131),(1.1,.085,.067),wood,.01)
    box('Rack_RoofBeam',(0,y,.934),(1.13,.083,.085),bark,.008)
for i,z in enumerate([.226,.366,.508,.624]):
    for j in range(5 if i<2 else (4 if i==2 else 3)):
        x=(j-(2 if i<2 else (1.5 if i==2 else 1)))*.179+rng.uniform(-.014,.014)
        f=-.259+rng.uniform(-.027,.026); yend=.224+rng.uniform(-.036,.032)
        r=rng.uniform(.068,.084); front=(x,f,z+rng.uniform(-.013,.013))
        cylinder_between('Firewood_Bark',front,(x+.009,yend,front[2]+.012),r,bark,6,r*.93)
        cylinder_between('Firewood_Endgrain',(x,f-.003,front[2]),(x,f+.006,front[2]),r*.86,timber,6,r*.86)
        if (i+j)%2==0:
            cylinder_between('Firewood_Heart',(x-.009,f-.006,front[2]+.008),(x-.009,f+.001,front[2]+.008),r*.30,growth,6)
roof('Rack_Roof',0,.014,1.37,.713,.95,bark)
for y in (-.223,-.075,.073,.221):
    roof('Rack_ShingleBand',0,y,1.38,.153,.957,wood)
roof('Rack_SnowLoad',0,.092,1.39,.470,1.003,snow)
cap('Rack_OverhangSnow',(.524,-.121,1.005),.27,.25,.08)

begin('SM_ITD_TsukubaiBasin')
ringrock('Basin_BottomFoot',(0,0,0),.41,.38,.193,basalt,11)
# Profile runs under the stone, up the rim, then down the interior wall to a sealed interior floor.
band('Basin_CarvedVessel',[(.335,.305,.125,0,0),(.436,.398,.226,0,0),(.477,.431,.477,0,0),(.449,.407,.608,0,0),(.350,.316,.622,0,0),(.302,.267,.449,0,0),(.216,.192,.368,0,0)],stone,14,.1,basalt,4,.042)
band('Basin_ShallowWater',[(.336,.301,.517,0,0),(.342,.306,.534,0,0)],water,14,.1,None,0,.023)
for i,a in enumerate([-.13,.42,1.07,1.75]):
    cap('Basin_NorthSnow_'+str(i),(.405*math.cos(a),.365*math.sin(a),.591),.193,.159,.068)
# Resting bamboo ladle with dark ring grips; it does not animate or act as a pickup.
a=(-.374,-.12,.641); b=(.405,.11,.650)
cylinder_between('Ladle_BambooHandle',a,b,.023,rope,9,.020)
cylinder_between('Ladle_BindingOne',(-.324,-.105,.641),(-.296,-.097,.642),.027,bark,9)
cylinder_between('Ladle_BindingTwo',(-.263,-.087,.642),(-.238,-.077,.642),.026,bark,9)
band('Ladle_Scoop',[(.069,.067,.571,.341,.094),(.092,.081,.600,.341,.094),(.098,.084,.681,.341,.094),(.081,.069,.681,.341,.094),(.064,.052,.613,.341,.094)],rope,11,.0,bark,3,0.0)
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
placements=[(.22,1.42,.038),(-2.58,1.51,.04),(2.48,1.40,.045),(-2.44,-1.07,.039),(.02,-1.18,.038),(2.60,-1.02,.040)]
for (key,(_,c)),loc in zip(assets.items(),placements):
    for ob in c.objects:
        item=ob.copy();cur.objects.link(item);item.location=loc
box('Snow_Display',(0,0,-.137),(7.48,4.78,.337),snow,.092)
box('Deep_Indigo_Platform',(0,0,-.304),(7.40,4.69,.168),indigo,.061)
box('Studio_Floor',(0,0,-.414),(200,200,.05),frost,0)
for i in range(11):
    x=-3.04+i*.597; y=.23+.05*math.sin(i*1.5)
    ringrock('Passage_Step_'+str(i),(x,y,.031),.214,.112,.021,stone,7)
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
cam.location=(1.61,-11.6,10.55);aim(cam,(.02,.13,.60));camd.type='ORTHO';camd.ortho_scale=8.47;sc.camera=cam
sc.render.engine='CYCLES';sc.cycles.samples=24;sc.cycles.use_denoising=True
sc.render.resolution_x=1500;sc.render.resolution_y=1250;sc.render.resolution_percentage=100
sc.render.image_settings.file_format='PNG';sc.render.filepath='//Inn_Threshold_Preview.png'
for panel in bpy.data.screens:
    for a in panel.areas:
        if a.type=='VIEW_3D':
            a.spaces.active.region_3d.view_perspective='CAMERA';a.spaces.active.shading.color_type='MATERIAL'
(out/'Materials.json').write_text(json.dumps({'source':'Snow Inn / Inn Threshold Dressing','materialRecipes':{m:c for m,c in colors.items() if any(m in e['source']['materialSlots'] for e in report.values())}},indent=2)+'\n')
(base/'MeshAndFBX_QA.json').write_text(json.dumps(report,indent=2)+'\n')
bpy.ops.wm.save_as_mainfile(filepath=str(base/'SnowInn_InnThresholdDressing.blend'))
bpy.ops.render.render(write_still=True)
for o in cur.objects:
    if o.name.startswith("SM_ITD_"):
        o.data=o.data.copy()
        mod=o.modifiers.new("QA_Wireframe","WIREFRAME");mod.thickness=.004;mod.use_even_offset=False
        o.data.materials.clear();o.data.materials.append(bark)
sc.render.engine='BLENDER_WORKBENCH';sc.display.shading.light='STUDIO';sc.display.shading.color_type='MATERIAL'
sc.display.shading.show_cavity=True
cam.location=(-2.1,-10.6,9.5);aim(cam,(.05,0,.59))
sc.render.filepath='//Inn_Threshold_Wire.png';bpy.ops.render.render(write_still=True)
print(json.dumps(report))
