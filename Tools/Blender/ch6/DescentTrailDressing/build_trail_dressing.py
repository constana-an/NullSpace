"""Original standalone scenery props for NULL SPACE / Snow Inn."""
import bpy, bmesh, math, random, json, sys, os
from pathlib import Path
from mathutils import Vector
from math import pi
base=Path(__file__).resolve().parent
out=(base/'../../../../Assets/_Project/Art/Models/Parts/SnowInnTrailDressing').resolve()
bpy.ops.wm.read_factory_settings(use_empty=True)
rng=random.Random(602)
sc=bpy.context.scene
sc.name='00 / Snow Inn - Trail Dressing'
sc.unit_settings.system='METRIC'
colors={}
def mat(name,h,s):
    def lin(c): return c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4
    m=bpy.data.materials.new('M_TD_'+name)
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
begin('SM_TD_DescentCairn')
ringrock('Cairn_Foot',(0,0,0),.405,.31,.19,basalt)
ringrock('Cairn_Lower',(-.025,.011,.155),.305,.245,.18,stone,9)
ringrock('Cairn_Middle',(.040,.007,.31),.247,.19,.173,basalt,7)
ringrock('Cairn_Upper',(-.012,.027,.458),.171,.143,.131,stone,7)
cap('Cairn_SnowCrown',(-.012,.027,.542),.345,.296,.112)
cap('Cairn_LeewardSnow',(.252,.03,.028),.47,.46,.103)
begin('SM_TD_CedarWaymarker')
ringrock('Waymarker_Footing',(0,0,0),.21,.175,.113,basalt)
box('Waymarker_Post',(0,0,.659),(.151,.153,1.21),bark,.016,rz=.03)
prism('Waymarker_CedarPlate',[(-.314,.926),(.252,.91),(.38,1.052),(.249,1.182),(-.309,1.169)],-.137,-.058,wood,.014)
prism('Waymarker_IndigoInset',[(-.270,.951),(.223,.938),(.324,1.051),(.224,1.153),(-.267,1.142)],-.151,-.134,indigo,.009)
prism('Waymarker_Arrow',[(-.158,1.026),(.154,1.026),(.154,.988),(.242,1.049),(.154,1.11),(.154,1.073),(-.158,1.073)],-.157,-.15,oyster,.001)
for x in (-.219,-.173):
    box('Waymarker_Peg',(x,-.151,.976),(.022,.019,.022),bark,.004)
cap('Waymarker_PostSnow',(0,0,1.248),.211,.22,.063)
cap('Waymarker_PlateSnow',(-.039,-.085,1.161),.589,.175,.057)
begin('SM_TD_SnowRopeFence')
for x in (-.89,.89):
    ringrock('Fence_StoneShoe',(x,0,0),.175,.157,.103,basalt)
    box('Fence_CedarPost',(x,0,.407),(.154,.151,.726),wood,.016,rz=x*.063)
    for dz in (0,.055):
        box('Fence_RopeCollar',(x,0,.636+dz),(.174,.174,.027),rope,.009,rz=x*.063)
    cap('Fence_Snowcap',(x,-.008,.750),.245,.254,.092)
for i in range(2):
    v=[]; f=[]
    N=18; K=8
    for j in range(N+1):
        x=-.905+1.81*j/N
        y=-.071+.014*(1-(x/.905)**2)
        z=.454+.215*i-(.107+.035*i)*(1-(x/.905)**2)
        for k in range(K):
            a=2*pi*k/K
            v.append((x,y+.016*math.cos(a),z+.016*math.sin(a)))
    f.append(tuple(range(K)))
    for j in range(N):
        f.extend([(j*K+k,j*K+(k+1)%K,(j+1)*K+(k+1)%K,(j+1)*K+k) for k in range(K)])
    f.append(tuple(range(N*K,(N+1)*K)))
    mesh('Fence_Rope_'+str(i+1),v,f,rope)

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
    entry=stats([o]);assert entry['invalidOrOpenEdgesAndFaces']==0,(key,entry)
    assert abs(entry['boundsMetres'][0][2])<.002 and entry['triangles']<4000
    path=out/(key+'.fbx')
    ok=bpy.ops.export_scene.fbx(filepath=str(path),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',use_triangles=True,bake_anim=False)
    assert ok=={'FINISHED'} and path.stat().st_size>1000
    check=bpy.data.scenes.new('ROUNDTRIP');bpy.context.window.scene=check
    assert bpy.ops.import_scene.fbx(filepath=str(path))=={'FINISHED'}
    re=stats(check.objects);assert re['triangles']==entry['triangles'] and {n.split('.')[0] for n in re['materialSlots']}==set(entry['materialSlots']),(entry,re)
    assert all(abs(a-b)<.002 for x,y in zip(entry['boundsMetres'],re['boundsMetres']) for a,b in zip(x,y)),(entry,re)
    report[key]={'source':entry,'roundTrip':re,'fileBytes':path.stat().st_size}
    for obj in list(check.objects):bpy.data.objects.remove(obj,do_unlink=True)
    bpy.context.window.scene=ss;bpy.data.scenes.remove(check)
bpy.context.window.scene=sc
cur=bpy.data.collections.new('Preview_Only');sc.collection.children.link(cur)
for (key,(_,c)),loc in zip(assets.items(),[(-1.61,0,.035),(-.24,.12,.035),(1.40,-.09,.035)]):
    for o in c.objects:
        n=o.copy();cur.objects.link(n);n.location=loc
cap('Display_SnowField',(0,0,-.22),6.25,3.17,.265)
for n,x,y,w,h in [('Snow_Drift_L',-2,.32,2.05,.15),('Snow_Drift_R',2.16,.45,1.43,.12)]:
    cap(n,(x,y,-.06),w,1.2,h)
for i in range(6):
    x=-1.76+.70*i;y=-.58+.12*math.sin(i)
    ringrock('Preview_Step_'+str(i+1),(x,y,.007),.25,.16,.055,stone,7)
box('Display_Floor',(0,0,-.267),(200,200,.08),frost,0)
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
cam.location=(2.1,-7.5,3.43);aim(cam,(.16,0,.61));camd.type='ORTHO';camd.ortho_scale=5.86;sc.camera=cam
sc.render.engine='CYCLES';sc.cycles.samples=24;sc.cycles.use_denoising=True
sc.render.resolution_x=1380;sc.render.resolution_y=840;sc.render.resolution_percentage=100
sc.render.image_settings.file_format='PNG';sc.render.filepath='//Trail_Dressing_Preview.png'
for panel in bpy.data.screens:
    for a in panel.areas:
        if a.type=='VIEW_3D':
            a.spaces.active.region_3d.view_perspective='CAMERA';a.spaces.active.shading.color_type='MATERIAL'
(out/'Materials.json').write_text(json.dumps({'source':'Snow Inn / Descent Trail Dressing','materialRecipes':{m:c for m,c in colors.items() if any(m in e['source']['materialSlots'] for e in report.values())}},indent=2)+'\n')
(base/'MeshAndFBX_QA.json').write_text(json.dumps(report,indent=2)+'\n')
bpy.ops.wm.save_as_mainfile(filepath=str(base/'SnowInn_DescentTrailDressing.blend'))
bpy.ops.render.render(write_still=True)
for o in cur.objects:
    if o.name.startswith("SM_TD_"):
        o.data=o.data.copy()
        mod=o.modifiers.new("QA_Wireframe","WIREFRAME");mod.thickness=.004;mod.use_even_offset=False
        o.data.materials.clear();o.data.materials.append(bark)
sc.render.engine='BLENDER_WORKBENCH';sc.display.shading.light='STUDIO';sc.display.shading.color_type='MATERIAL'
sc.display.shading.show_cavity=True
cam.location=(-2.3,-7.6,4.2);aim(cam,(.05,0,.59))
sc.render.filepath='//Trail_Dressing_Wire.png';bpy.ops.render.render(write_still=True)
print(json.dumps(report))
