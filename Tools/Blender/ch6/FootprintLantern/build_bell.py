"""Author the reusable Snow Inn footprint lantern and its pivot-local bell and rope."""
from pathlib import Path
import json
import math
import random
import shutil
import sys

import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
import numpy as np

ROOT=next((p for p in Path(__file__).resolve().parents if (p/"Assets/_Project/Data/Levels").is_dir()),
          Path("/Users/shijiean/Dev/NullSpace"))
sys.path.insert(0,str(ROOT/"Tools/Blender/ch6/inn"))
import igeom as geo
import ipal

ARGS=sys.argv[sys.argv.index("--")+1:]
OUT=Path(ARGS[0]).resolve()
OUT.mkdir(parents=True,exist_ok=True)
POND=ROOT/"Tools/Blender/ch6/PondToMountainGate"
PARTS=ROOT/"Tools/Blender/parts"
QA=next(p for p in sorted((Path.home()/".codex/plugins/cache/blender-agent-skills/blender-agent-skills").glob("*/skills/blender-asset-qa/scripts"),reverse=True) if (p/"qa_check.py").is_file())
SCENE=bpy.context.scene
SCENE.unit_settings.system="METRIC"
SCENE.unit_settings.scale_length=1
for ob in list(bpy.data.objects):
    bpy.data.objects.remove(ob,do_unlink=True)

def collection(name):
    c=bpy.data.collections.new(name)
    SCENE.collection.children.link(c)
    return c


PIVOT=Vector((0,.30,1.04))
groups={
    "Body":(collection("01 / Granite lantern and fixed bell hanger"),Vector(),None),
    "BellPull":(collection("02 / Moving bronze bell and pull cord"),PIVOT,None),
    "StartCircle":(collection("03 / Optional fixed stone start markers"),Vector(),None),
    "Preview":(collection("04 / Snow court preview only"),Vector(),None),
}
review=groups["Preview"][0]
rng=random.Random(1642)
materials,recipes={},{}
maps={}
(OUT/"Textures").mkdir(exist_ok=True)
for name in ("VolcanicStone","Plaster"):
    filename=f"T_PG_{name}.png"
    dst=OUT/"Textures"/filename
    shutil.copyfile(POND/"Textures"/filename,dst)
    im=bpy.data.images.load(str(dst))
    im.pack()
    im.filepath="//Textures/"+filename
    maps[name]=im


def rgb(h):
    s=[int(h[i:i+2],16)/255 for i in (0,2,4)]
    return tuple(v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in s)


def material(key,h,rough,tex=None,em=0,metal=0):
    n="M_FP_"+key
    m=bpy.data.materials.new(n)
    m.use_nodes=True
    ipal.HEX[key]="#"+h
    m.diffuse_color=(*rgb(h),1)
    sh=next(x for x in m.node_tree.nodes if x.type=="BSDF_PRINCIPLED")
    sh.inputs["Base Color"].default_value=m.diffuse_color
    sh.inputs["Roughness"].default_value=rough
    sh.inputs["Metallic"].default_value=metal
    if em:
        sh.inputs["Emission Color"].default_value=m.diffuse_color
        sh.inputs["Emission Strength"].default_value=em
    if tex:
        im=m.node_tree.nodes.new("ShaderNodeTexImage")
        im.image=maps[tex]
        tint=m.node_tree.nodes.new("ShaderNodeMixRGB")
        tint.blend_type="MULTIPLY"
        tint.inputs[0].default_value=1
        tint.inputs[2].default_value=m.diffuse_color
        m.node_tree.links.new(im.outputs["Color"],tint.inputs[1])
        m.node_tree.links.new(tint.outputs[0],sh.inputs["Base Color"])
    materials[key]=m
    recipes[n]={"baseColorSRGB":"#"+h,"smoothness":round(1-rough,3),"metallic":metal,"emissionMultiplier":em,
                "baseMap":f"Textures/{maps[tex].name}" if tex else None}


def build(group,buf,bevel=0):
    o=buf.build()
    for col in list(o.users_collection):
        col.objects.unlink(o)
    col,anchor,_=groups[group]
    col.objects.link(o)
    o.location=anchor
    index=list(dict.fromkeys(buf.keys))
    for key in index:
        o.data.materials.append(materials[key])
    o.data.uv_layers.remove(o.data.uv_layers["Detail"])
    uv=o.data.uv_layers["Light"]
    uv.name="UV0_Tile"
    for poly,key in zip(o.data.polygons,buf.keys):
        poly.material_index=index.index(key)
        axis=max(range(3),key=lambda i:abs(poly.normal[i]))
        a,b=((1,2),(0,2),(0,1))[axis]
        loops=poly.loop_indices
        if key in ("Cedar","DarkCedar","Rafter","Trunk"):
            au=[o.data.vertices[o.data.loops[i].vertex_index].co[a] for i in loops]
            bu=[o.data.vertices[o.data.loops[i].vertex_index].co[b] for i in loops]
            if max(au)-min(au)>max(bu)-min(bu):
                a,b=b,a
            us,vs=2.35,.78
        else:
            us,vs=.72,.72
        for i in loops:
            v=o.data.vertices[o.data.loops[i].vertex_index].co
            uv.data[i].uv=(v[a]*us,v[b]*vs)
    if bevel:
        m=o.modifiers.new("Soft edges","BEVEL")
        m.width,m.segments=bevel,1 if bevel<.02 else 2
        m.harden_normals=True
        o.modifiers.new("Weighted normals","WEIGHTED_NORMAL").keep_sharp=True
    return o


def boxes(group,name,items,bevel=0):
    b=geo.Buf(name)
    for center,size,key in items:
        geo.box(b,center,size,key)
    return build(group,b,bevel)


def box(group,name,c,s,k,bevel=0):
    return boxes(group,name,[(c,s,k)],bevel)


def add_existing_material(m):
    if m.name in recipes or m.node_tree is None:
        return
    shader=next((n for n in m.node_tree.nodes if n.type=="BSDF_PRINCIPLED"),None)
    if shader is None:
        return
    def srgb(c):
        c=min(max(c,0),1)
        return 12.92*c if c<=.0031308 else 1.055*c**(1/2.4)-.055
    h="".join(f"{round(255*srgb(c)):02X}" for c in shader.inputs["Base Color"].default_value[:3])
    recipes[m.name]={"baseColorSRGB":"#"+h,"smoothness":round(1-shader.inputs["Roughness"].default_value,3),
                     "metallic":shader.inputs["Metallic"].default_value,"emissionMultiplier":0,"baseMap":None}




for key,color,rough,tex in (
    ("Granite","555762",.80,"VolcanicStone"),("GraniteLight","7F8189",.82,"VolcanicStone"),
    ("GraniteDark","3B3D46",.81,"VolcanicStone"),("GraniteEdge","797883",.77,"VolcanicStone"),
    ("GraniteCut","676670",.81,"VolcanicStone"),("SnowDust","CDD1E1",.89,"Plaster"),
    ("Crest","B89459",.44,None),("BronzeMount","746051",.54,None),
    ("BronzePull","BC8C52",.50,None),("Linen","DAC5A4",.78,"Plaster"),
    ("LinenShadow","A28C71",.79,"Plaster"),("InkCloth","344A62",.71,"Plaster"),
    ("RingStone","8994A6",.8,"VolcanicStone"),("RingKey","B9BECA",.81,"VolcanicStone"),
    ("SnowFloor","DBE1E9",.88,"Plaster"),("PineWood","523D34",.76,None),
    ("PineEdge","865F49",.68,None),("YardPlaster","9792A6",.85,"Plaster"),
    ("Paper","C1A280",.76,"Plaster"),
):
    material(key,color,rough,tex,metal=int(key in ("Crest","BronzeMount","BronzePull")))
material("AmberPaper","FFCA83",.62,"Plaster",em=1.55)
material("LampKernel","FFB664",.57,em=2.6)


def ring_profile(buf,profile,sides=8,rotation=math.pi/8):
    """Closed shaped core with one material per edge of the radial profile."""
    points=[[(radius*math.cos(i*math.tau/sides+rotation),
              radius*math.sin(i*math.tau/sides+rotation),z) for i in range(sides)] for radius,z,key in profile]
    for j in range(len(profile)-1):
        low,high=points[j:j+2]
        for i in range(sides):
            k=(i+1)%sides
            buf.poly([low[i],low[k],high[k],high[i]],profile[j][2])
    for row,key,normal in ((points[0],profile[0][2],(0,0,-1)),(points[-1],profile[-1][2],(0,0,1))):
        if len(row)>4:
            # Triangle fan on the cap keeps the UV projection simple and evaluated/export meshes consistent.
            center=(0,0,row[0][2])
            for i in range(sides):
                buf.poly([center,row[i],row[(i+1)%sides]],key,normal)
        else:
            buf.poly(row,key,normal)


body=geo.Buf("Toro_OctagonalGranite")
ring_profile(body,[
    (.283,.004,"GraniteDark"),(.318,.034,"Granite"),(.318,.080,"GraniteEdge"),(.295,.102,"Granite"),
    (.226,.110,"GraniteDark"),(.220,.123,"GraniteCut"),(.220,.144,"Granite"),
    (.177,.152,"GraniteEdge"),(.144,.183,"Granite"),
    (.146,.249,"GraniteCut"),(.137,.272,"GraniteDark"),(.113,.296,"Granite"),
    (.111,.543,"Granite"),(.147,.588,"GraniteLight"),(.166,.635,"GraniteCut"),
    (.180,.648,"GraniteDark"),(.215,.671,"Granite"),(.249,.706,"GraniteEdge"),
    (.252,.737,"GraniteCut"),(.235,.756,"GraniteDark"),
])
build("Body",body)
roof=geo.Buf("Toro_SteppedGraniteRoof")
ring_profile(roof,[
    (.209,1.006,"GraniteDark"),(.239,1.028,"Granite"),(.337,1.058,"GraniteLight"),
    (.346,1.077,"GraniteDark"),(.335,1.100,"GraniteEdge"),(.274,1.133,"Granite"),
    (.188,1.193,"GraniteCut"),(.130,1.217,"GraniteEdge"),(.099,1.226,"GraniteLight"),
    (.077,1.25,"GraniteDark"),(.060,1.279,"Granite"),(.030,1.299,"GraniteEdge"),(.017,1.313,"GraniteLight"),
])
build("Body",roof)
dust=geo.Buf("Toro_SnowInRoofLedge")
ring_profile(dust,[
    (.263,1.117,"SnowDust"),(.290,1.137,"SnowDust"),(.252,1.165,"SnowDust"),
    (.222,1.185,"SnowDust"),(.174,1.204,"SnowDust"),(.121,1.224,"SnowDust"),
])
build("Body",dust)

legs=[]
for sx in (-1,1):
    for sy in (-1,1):
        legs.extend([((sx*.155,sy*.155,.878),(.081,.083,.264),"GraniteDark"),
                     ((sx*.156,sy*.155,.766),(.092,.093,.043),"GraniteEdge"),
                     ((sx*.156,sy*.155,1.002),(.095,.094,.044),"GraniteLight")])
boxes("Body","Toro_OpenFireboxStoneCorners",legs,.007)
boxes("Body","Toro_FireboxStoneHeader",[
    ((0,0,1.017),(.373,.373,.054),"GraniteCut"),
    ((0,0,.755),(.346,.347,.052),"GraniteCut"),
    ((0,0,.792),(.213,.208,.062),"GraniteDark"),
],.008)
boxes("Body","Toro_AmberGlassAndCore",[
    ((0,0,.864),(.202,.206,.144),"AmberPaper"),
    ((0,0,.948),(.178,.172,.043),"LampKernel"),
    ((0,0,.799),(.182,.188,.028),"BronzeMount"),
],.009)
boxes("Body","Toro_FrontBellHanger",[
    ((0,.241,1.070),(.077,.173,.058),"BronzeMount"),
    ((0,.295,1.048),(.036,.043,.028),"BronzePull"),
    ((-.034,.295,1.075),(.025,.041,.021),"Crest"),
    ((.034,.295,1.075),(.025,.041,.021),"Crest"),
],.006)

# Keep the already modeled bell lip, top eye and clapper, with its origin at the game's existing swing point.
source=next(PARTS.rglob("SM_SnowInn_FootprintBell_014.blend"))
with bpy.data.libraries.load(str(source)) as (src,dst):
    dst.objects=src.objects
for ob in dst.objects:
    if ob is None or ob.type!="MESH":
        continue
    groups["BellPull"][0].objects.link(ob)
    ob.location+=PIVOT
    ob.name="Toro_"+ob.name
    if ob.name=="Toro_HollowBronzeBell":
        bpy.ops.object.select_all(action="DESELECT")
        ob.select_set(True)
        bpy.context.view_layer.objects.active=ob
        bpy.ops.object.shade_smooth_by_angle(angle=math.radians(36))
        ob.select_set(False)
    for m in ob.data.materials:
        add_existing_material(m)


def tube(buf,points,radius,sides,key):
    """Tube with rounded-looking bends and closed ends."""
    circles=[]
    for i,p in enumerate(points):
        along=points[min(i+1,len(points)-1)]-points[max(i-1,0)]
        along.normalize()
        a=along.cross(Vector((0,1,0))).normalized()
        b=along.cross(a).normalized()
        circles.append([p+radius*(a*math.cos(j*math.tau/sides)+b*math.sin(j*math.tau/sides)) for j in range(sides)])
    for ring_a,ring_b in zip(circles,circles[1:]):
        for j in range(sides):
            k=(j+1)%sides
            center=(ring_a[j]+ring_a[k]+ring_b[j]+ring_b[k])/4
            approx_radial=center-(sum(ring_a,Vector())+sum(ring_b,Vector()))/(2*sides)
            buf.poly([ring_a[j],ring_a[k],ring_b[k],ring_b[j]],key,approx_radial)
    buf.poly(circles[0],key,points[0]-points[1])
    buf.poly(circles[-1],key,points[-1]-points[-2])


rope=geo.Buf("Toro_ClapperPullCord")
points=[Vector((.014,.000,-.174)),Vector((.012,.004,-.220)),Vector((.011,.008,-.288)),
        Vector((.003,.015,-.360)),Vector((-.009,.017,-.443)),Vector((-.014,.017,-.498))]
tube(rope,points,.0145,10,"Linen")
# Two oversize wraps show where the hand goes. Low detail in the middle keeps the silhouette clear.
for zz in (-.207,-.220,-.233):
    geo.cyl(rope,(.012,.003,zz),.0178,.0083,"LinenShadow",segs=12)
build("BellPull",rope)
handle=geo.Buf("Toro_IndigoPullLoop")
pts=[]
for i in range(49):
    t=i*math.tau/49
    pts.append(Vector((-.014+.037*math.sin(t),.016+.003*math.sin(t*2),-.552+.061*math.cos(t))))
# Close the loop by welding shared endpoints and omitting the artificial tube caps.
side_count=12
for i,p in enumerate(pts):
    q=pts[(i+1)%len(pts)]
    for j in range(side_count):
        def section(index):
            t=index*math.tau/len(pts)
            normal=Vector((math.sin(t),0,math.cos(t)))
            point=pts[index%len(pts)]
            return [point+.0102*(normal*math.cos(k*math.tau/side_count)+Vector((0,1,0))*math.sin(k*math.tau/side_count))
                    for k in range(side_count)]
        a,b=section(i),section((i+1)%len(pts))
        k=(j+1)%side_count
        radial=(a[j]+a[k]+b[j]+b[k])/4-(p+q)/2
        handle.poly([a[j],a[k],b[k],b[j]],"InkCloth" if j not in (0,1) else "LinenShadow",radial)
geo.cyl(handle,(-.014,.017,-.498),.023,.028,"BronzePull",segs=12)
build("BellPull",handle)

# Optional start marker sits on the existing 1.50 m radius. Runtime still owns the record/play state.
markers=geo.Buf("Toro_FootprintStartStoneMarkers")
for i in range(32):
    a=(i+.5)*math.tau/32
    mark=Vector((1.5*math.cos(a),1.5*math.sin(a),.001))
    rot=Matrix.Rotation(a,3,"Z")
    geo.box(markers,mark,(.054,.101 if i%8 else .142,.006),"RingStone" if i%8 else "RingKey",rot=rot)
build("StartCircle",markers,.0013)


# Simple Snow Inn courtyard backdrop for evaluating the silhouette from a door and at hand height.
box("Preview","Preview_Snow",(0,1,-.151),(14,15,.30),"SnowFloor",.02)
box("Preview","Preview_Wall",(0,-3.18,1.67),(14,.34,3.35),"YardPlaster",.019)
blocks=[((0,-2.985,.29),(13.98,.087,.58),"GraniteDark"),
        ((0,-2.96,2.87),(13.98,.12,.19),"PineWood"),
        ((0,-2.74,3.26),(14.38,1.15,.20),"PineWood"),
        ((0,-2.75,3.385),(14.37,1.11,.11),"SnowDust")]
for i in range(10):
    xx=(i-4.5)*1.51
    blocks.append(((xx,-2.962,1.73),(.131,.12,2.28),"PineWood"))
    blocks.append(((xx+.63,-2.948,1.67),(1.186,.099,1.13),"Paper" if i%3 else "AmberPaper"))
    for j in range(4):
        blocks.append(((xx+(j-1.5)*.218+.65,-2.888,1.67),(.035,.054,1.12),"PineWood"))
    for j in (-1,0,1):
        blocks.append(((xx+.63,-2.876,1.67+j*.294),(1.17,.055,.031),"PineWood"))
boxes("Preview","Preview_WallFinishes",blocks,.006)

# Footprint markings are a placement reference for the art preview. Implemented by the game in play.
track=geo.Buf("Preview_Footsteps")
for i in range(13):
    xx=.32+i*.315
    yy=1.4+i*.30
    off=-.11 if i%2 else .11
    tip=(xx+off,yy,.001)
    lower=(xx+off-.072,yy-.09,.001)
    geo.box(track,tip,(.102,.176,.004),"RingStone",rot=Matrix.Rotation(-.48,3,"Z"))
    geo.box(track,lower,(.075,.066,.004),"RingStone",rot=Matrix.Rotation(-.48,3,"Z"))
build("Preview",track,.005)


def camera(tag,position,target,lens):
    data=bpy.data.cameras.new(tag)
    ob=bpy.data.objects.new(tag,data)
    review.objects.link(ob)
    ob.location=position
    ob.rotation_euler=(Vector(target)-ob.location).to_track_quat("-Z","Y").to_euler()
    data.lens=lens
    data.clip_end=50
    return ob


shots=[
    ("01_Approach",camera("01 / Yard entrance 5 m",(-1.85,4.79,1.65),(.045,.25,.92),39)),
    ("02_Hero",camera("02 / Lantern and pull, player approach",(-.86,2.02,1.40),(0,.115,.65),39)),
    ("03_CloseUp",camera("03 / Bronze clapper, collar and rope",(.51,1.40,1.07),(-.006,.24,.752),52)),
]


def area(name,pos,target,energy,tint,size):
    data=bpy.data.lights.new(name,"AREA")
    ob=bpy.data.objects.new(name,data)
    review.objects.link(ob)
    ob.location=pos
    ob.rotation_euler=(Vector(target)-ob.location).to_track_quat("-Z","Y").to_euler()
    data.shape,data.size="DISK",size
    data.energy,data.color=energy,rgb(tint)
    return ob


area("Snow / Dusk key",(-2.45,1.31,3.8),(0,0,.70),165,"DBE1FF",2.6)
area("Snow / Warm stone edge",(1.62,.74,2.45),(0,.05,.88),122,"FFE0B9",1.74)
area("Snow / Bell rim",(-.61,-1.10,2.19),(.1,.23,.78),89,"D8CAFF",1.03)
area("Snow / Pull silhouette",(-.32,.90,1.24),(.02,.26,.76),13.6,"FFE0B0",.51)
area("Snow / Courtyard ambient",(0,1,6),(0,-.42,.0),655,"D0DDF5",8.0)
flame=bpy.data.lights.new("Lantern / Amber spill","POINT")
flame.energy=6.8
flame.color=rgb("FFC58A")
flame.shadow_soft_size=.12
lighting=bpy.data.objects.new("Lantern / Amber spill",flame)
review.objects.link(lighting)
lighting.location=(0,.236,.886)
world=bpy.data.worlds.new("SnowInn / Dusk preview")
SCENE.world=world
world.use_nodes=True
shader=next(n for n in world.node_tree.nodes if n.type=="BACKGROUND")
shader.inputs["Color"].default_value=(*rgb("ACC1E8"),1)
shader.inputs["Strength"].default_value=.49


def mesh_bvh(objects,extra=None):
    dg=bpy.context.evaluated_depsgraph_get()
    verts,polys=[],[]
    for ob in objects:
        view=ob.evaluated_get(dg)
        m=view.to_mesh()
        anchor=view.matrix_world if extra is None else extra@view.matrix_world
        offset=len(verts)
        verts.extend(anchor@v.co for v in m.vertices)
        polys.extend(tuple(offset+i for i in poly.vertices) for poly in m.polygons)
        view.to_mesh_clear()
    return BVHTree.FromPolygons(verts,polys)


bpy.context.view_layer.update()
body_objects=list(groups["Body"][0].objects)
moving=list(groups["BellPull"][0].objects)
# Runtime swings about its local Z axis (Blender local Y). The hinge housing is the expected contact.
fixed=mesh_bvh([o for o in body_objects if o.name!="Toro_FrontBellHanger"])
pose_reports={}
for angle in range(-20,21,2):
    around=Matrix.Translation(PIVOT)@Matrix.Rotation(math.radians(angle),4,"Y")@Matrix.Translation(-PIVOT)
    posed=mesh_bvh(moving,around)
    touching=fixed.overlap(posed)
    assert not touching,(angle,len(touching))
    pose_reports[str(angle)]=len(touching)
# Entry check measures the same prop at a five-metre eye-level camera.
from bpy_extras.object_utils import world_to_camera_view
SCENE.render.resolution_x,SCENE.render.resolution_y=1320,825
SCENE.render.resolution_percentage=100
cam=shots[0][1]
cord_points=[Vector((0,.320,.843)),Vector((0,.329,.591)),Vector((0,.319,.431))]
cord_projection=[world_to_camera_view(SCENE,cam,p) for p in cord_points]
assert all(0<uv.x<1 and 0<uv.y<1 for uv in cord_projection)
for p in cord_points:
    to=p-cam.location
    assert fixed.ray_cast(cam.location,to.normalized(),to.length-.015)[0] is None
available=[]
for ob in body_objects:
    available.extend(ob.matrix_world@Vector(v) for v in ob.bound_box)
low=np.min(np.asarray([tuple(v) for v in available]),axis=0)
high=np.max(np.asarray([tuple(v) for v in available]),axis=0)
assert high[2] <= 1.315 and low[2]>=-.001 and low[0]>=-.35 and high[0]<=.35
checks={"restPivotUnityInVisualYawSpace":[0,1.04,.30],
        "bakedPreviewFacingUnity":[0,0,1],"swingAxisUnity":[0,0,1],
        "physicalIntersectionsPerSwingDegrees":pose_reports,
        "ringRadiusM":1.5,
        "bodyBoundsBlender":[low.round(4).tolist(),high.round(4).tolist()],
        "entryCameraDistanceM":round((cam.location-PIVOT).length,2),
        "visibleRopeAndBellHeightPixelsAtEntryCamera":round(abs(cord_projection[0].y-cord_projection[-1].y)*825)}
(OUT/"SwingQA.json").write_text(json.dumps(checks,indent=2)+"\n")
print("Swing samples:",len(pose_reports),"entry:",checks["entryCameraDistanceM"],"m,",
      checks["visibleRopeAndBellHeightPixelsAtEntryCamera"],"px cue",flush=True)
SCENE.render.image_settings.file_format="PNG"
SCENE.view_settings.view_transform="AgX"
SCENE.view_settings.look="AgX - Medium High Contrast"
SCENE.view_settings.exposure=.3
SCENE.camera=shots[1][1]
SCENE.render.engine="CYCLES"
SCENE.render.filepath="//Previews/02_Hero.png"
for s in bpy.data.screens:
    for area_in in s.areas:
        if area_in.type=="VIEW_3D":
            area_in.spaces.active.region_3d.view_perspective="CAMERA"
            area_in.spaces.active.overlay.show_overlays=False
            area_in.spaces.active.shading.color_type="MATERIAL"
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/"FootprintLantern.blend"),relative_remap=False)
if "--qa" in ARGS or "--export" in ARGS:
    sys.path.insert(0,str(QA))
    import qa_check
    batches={"LanternAssembly":body_objects+moving,"StartCircle":list(groups["StartCircle"][0].objects)}
    audits={}
    for label,models in batches.items():
        audits[label]=qa_check.run(objects=[o.name for o in models],profile="game",tol=.011)
        row=audits[label]
        if label=="StartCircle":
            row["intentionalGroundMarkers"]=[e for e in row["errors"] if e.startswith("floating/detached part")]
            row["errors"]=[e for e in row["errors"] if not e.startswith("floating/detached part")]
            assert 30 <= len(row["intentionalGroundMarkers"]) <= 32
            row["pass"]=not row["errors"]
        print(label,len(row["errors"]),"QA errors",flush=True)
    (OUT/"MeshQA.json").write_text(json.dumps(audits,indent=2)+"\n")

if "--export" in ARGS:
    assert all(v["pass"] for v in audits.values())
    target=OUT/"FBX"
    target.mkdir(exist_ok=True)
    parts,roundtrip={},{}
    def signature(o):
        ob=o.evaluated_get(bpy.context.evaluated_depsgraph_get())
        me=ob.to_mesh()
        me.calc_loop_triangles()
        coords=np.array([ob.matrix_world @ v.co for v in me.vertices])
        out=(len(me.loop_triangles), coords.min(axis=0),coords.max(axis=0),
             {s.material.name.split(".")[0] for s in ob.material_slots})
        ob.to_mesh_clear()
        return out
    for name in ("Body","BellPull","StartCircle"):
        col,anchor,_=groups[name]
        models=list(col.objects)
        bpy.ops.object.select_all(action="DESELECT")
        for ob in models:
            ob.location-=anchor
            ob.select_set(True)
        bpy.context.view_layer.update()
        expected={o.name:signature(o) for o in models}
        out=target/f"SM_SnowInn_FootprintLantern_{name}.fbx"
        bpy.ops.export_scene.fbx(filepath=str(out),use_selection=True,object_types={"MESH"},use_triangles=True,
                                 apply_scale_options="FBX_SCALE_UNITS",axis_forward="-Z",axis_up="Y",
                                 bake_space_transform=True,mesh_smooth_type="FACE",use_mesh_modifiers=True,
                                 bake_anim=False,add_leaf_bones=False,path_mode="STRIP")
        assert out.is_file() and out.stat().st_size>0
        for ob in models:
            ob.location+=anchor
        before=set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=str(out))
        bpy.context.view_layer.update()
        new=[o for o in bpy.data.objects if o not in before and o.type=="MESH"]
        assert len(new)==len(expected),(name,len(new),len(expected))
        error,triangles=0.0,0
        for obj in new:
            count,lo,hi,mat=signature(obj)
            c,a,b,m=expected[obj.name.removesuffix(".001")]
            assert count==c and mat==m,(obj.name,count,c,mat,m)
            error=max(error,float(abs(lo-a).max()),float(abs(hi-b).max()))
            triangles+=count
        assert error<1e-4,(name,error)
        for ob in new:
            bpy.data.objects.remove(ob,do_unlink=True)
        slots=sorted({s.material.name for o in models for s in o.material_slots})
        parts[name]={"file":str(out.relative_to(OUT)),"parentLocalPosition":[0,0,0],
                     "previewPivotUnity":[anchor.x,anchor.z,anchor.y],"meshCount":len(models),"triangles":triangles,"materialSlots":slots}
        roundtrip[name]={"objects":len(new),"triangles":triangles,"maxBoundsDeltaM":error}
    for data,name in ((roundtrip,"FBXRoundtrip.json"),({
        "prototype":"Assets/_Project/Data/Levels/Sandbox_SnowInn_Footprints_01.json",
        "parts":parts,"swingQA":checks,
        "attach":{
            "Body":"Lantern_<id>/VisualFacing",
            "BellPull":"Lantern_<id>/VisualFacing/Lantern_<id>_BellPivot",
            "StartCircle":"Lantern_<id>/VisualFacing",
        },
        "materialRecipes":{k:v for k,v in recipes.items() if any(k in p["materialSlots"] for p in parts.values())},
    },"UnityHandoff.json")):
        (OUT/name).write_text(json.dumps(data,indent=2)+"\n")

if "--render" in ARGS:
    dest=OUT/"Previews"
    dest.mkdir(exist_ok=True)
    p=bpy.context.preferences.addons["cycles"].preferences
    p.compute_device_type="METAL"
    p.get_devices()
    for d in p.devices:
        d.use=d.type=="METAL"
    SCENE.cycles.device="GPU" if any(d.use for d in p.devices) else "CPU"
    SCENE.cycles.use_denoising=True
    SCENE.cycles.use_adaptive_sampling=True
    SCENE.cycles.adaptive_threshold=.034
    SCENE.cycles.samples=36
    SCENE.render.use_persistent_data=True
    if "--quick" in ARGS:
        SCENE.cycles.samples=12
        SCENE.render.resolution_percentage=55
    for filename,c in shots:
        SCENE.camera=c
        SCENE.render.filepath=str(dest/(filename+".png"))
        assert bpy.ops.render.render(write_still=True)=={"FINISHED"}

if "--review" in ARGS:
    sys.path.insert(0,str(QA))
    import review_shots
    for key,mode in (("Assembled","random"),("Swing","wire")):
        selected=body_objects+moving if key=="Assembled" else moving
        review_shots.run(objects=[o.name for o in selected],out=str(OUT/f"QA_{key}.png"),
                         mode=mode,views=["front","three_quarter"],res=440)
