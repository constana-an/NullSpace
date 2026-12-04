"""Model the dawn ending on the Act 3 room/socket coordinates, with room-local Unity exports."""
from pathlib import Path
import ast
import json
import math
import random
import shutil
import sys

import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
import numpy as np

ROOT = next((p for p in Path(__file__).resolve().parents if (p/"Assets/_Project/Data/Levels").is_dir()),
            Path("/Users/shijiean/Dev/NullSpace"))
sys.path.insert(0, str(ROOT/"Tools/Blender/ch6/inn"))
import igeom as geo
import ipal

ARGS = sys.argv[sys.argv.index("--")+1:]
OUT = Path(ARGS[0]).resolve()
OUT.mkdir(parents=True, exist_ok=True)
DAWN = ROOT/"Tools/LevelSolver/c6_snowinn/act3_dawn.py"
POND = ROOT/"Tools/Blender/ch6/PondToMountainGate"
PARTS = ROOT/"Tools/Blender/parts"
QA = Path.home()/".codex/plugins/cache/blender-agent-skills/blender-agent-skills/1.4.0/skills/blender-asset-qa/scripts"
SCENE = bpy.context.scene
SCENE.unit_settings.system = "METRIC"
SCENE.unit_settings.scale_length = 1
for old in list(bpy.data.objects):
    bpy.data.objects.remove(old, do_unlink=True)


def room_data(name):
    """Read the existing solver room literals without importing or mutating the solver."""
    for node in ast.parse(DAWN.read_text()).body:
        if isinstance(node,ast.Assign) and any(isinstance(t,ast.Name) and t.id==name for t in node.targets):
            fields = {ast.literal_eval(key): val for key,val in zip(node.value.keys,node.value.values)}
            return ([ast.literal_eval(v) for v in fields["position"].args],
                    [ast.literal_eval(v) for v in fields["size"].args],
                    ast.literal_eval(fields["doors"]))
    raise ValueError(name)


def v3(u):
    return Vector((u[0],u[2],u[1]))


def unity(v):
    return [round(float(v[0]),5),round(float(v[2]),5),round(float(v[1]),5)]


LP,LS,ldoors=room_data("LEDGE3")
DP,DS,ddoors=room_data("DESCENT")
assert (LS,DS)==([6,4,8],[6,6,20])
assert [(d["wall"],d["offset"]) for d in ldoors+ddoors] == [("East",0),("South",0),("North",0)]
ledge,descent=v3(LP),v3(DP)
ledge_sill=-LS[2]/2-.125
descent_sill=DS[2]/2+.125


def collection(name):
    c=bpy.data.collections.new(name)
    SCENE.collection.children.link(c)
    return c


groups={}
for key,label,anchor,room in [
    ("LedgeExit","01 / LEDGE bridge and fixed gate",ledge,"Room_LEDGE"),
    ("LedgeVista","02 / LEDGE cliffs and dawn valley",ledge,"Room_LEDGE"),
    ("DescentEntry","03 / DESCENT starting gate and landing",descent,"Room_DESCENT"),
    ("DescentTrail","04 / DESCENT stone flights and bend",descent,"Room_DESCENT"),
    ("DescentBanks","05 / DESCENT snow, rocks and pines",descent,"Room_DESCENT"),
    ("InnVista","06 / DESCENT lookback lodge and bathhouse",descent,"Room_DESCENT"),
    ("DescentVista","07 / DESCENT mountain skyline",descent,"Room_DESCENT"),
]:
    groups[key]=(collection(label),anchor,room)
borrowed=collection("08 / Context from PondToMountainGate, shared in Unity")
review=collection("09 / Blender cameras, lighting and steam preview")
rng=random.Random(1642)
materials,recipes={},{}
maps={}
(OUT/"Textures").mkdir(exist_ok=True)
for name in ("VolcanicStone","Cedar","Plaster"):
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
    n="M_SD_"+key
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


for key,h,r,t in [
    ("Snow","E6E9F3",.82,"Plaster"),("BlueSnow","B0BCCD",.87,"Plaster"),("LidSnow","EAEAF4",.85,"Plaster"),
    ("TrailStone","777F8B",.63,"VolcanicStone"),("RoughBasalt","424756",.78,"VolcanicStone"),
    ("FaceStone","656B7B",.73,"VolcanicStone"),("Indigo","343A54",.54,None),
    ("Cedar","8A6040",.65,"Cedar"),("DarkCedar","4C352D",.72,"Cedar"),("Rafter","A67F58",.61,"Cedar"),
    ("Plaster","C8B9A7",.8,"Plaster"),("Paper","DBB483",.71,"Plaster"),("Roof","353844",.68,"VolcanicStone"),
    ("Pine","3C5359",.84,None),("FrostPine","74818C",.84,None),("Trunk","563E35",.79,"Cedar"),
    ("PeakNear","52647F",.8,None),("PeakMid","7689A6",.86,None),("PeakFar","A4B0CB",.9,None),
    ("PeakFace","8195AF",.86,None),("PeakSnow","C0CAD9",.87,None),
]:
    material(key,h,r,t)
material("Amber","F8CD87",.56,"Plaster",em=1.22)
material("Lamp","FFD49A",.52,em=2.15)
material("Bronze","AB8B5E",.4,metal=1)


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


def append_models(name,group,local,prefix):
    source=next(PARTS.rglob("SM_SnowInn_"+name+".blend"))
    with bpy.data.libraries.load(str(source)) as (src,dst):
        dst.objects=src.objects
    col,anchor,_=groups[group]
    added=[]
    for o in dst.objects:
        if not o or o.type!="MESH":
            continue
        old_mat=list(o.data.materials)
        col.objects.link(o)
        o.name=prefix+"_"+o.name
        o.matrix_world=Matrix.Translation(anchor+Vector(local)) @ o.matrix_world
        for i,m in enumerate(old_mat):
            clean=bpy.data.materials.get(m.name.split(".")[0],m)
            o.data.materials[i]=clean
            add_existing_material(clean)
        added.append(o)
    return added


# Append the already verified platform and red gate only as context; Unity uses the previous package.
with bpy.data.libraries.load(str(POND/"PondToMountainGate.blend")) as (src,dst):
    dst.collections=[n for n in src.collections if n.startswith(("04 /","05 /"))]
for old in dst.collections:
    for o in list(old.objects):
        old.objects.unlink(o)
        borrowed.objects.link(o)


def fixed_gate(group,sill,name):
    stock=[]
    for side in (-1,1):
        stock += [((side*1.314,sill,.145),(.378,.546,.29),"RoughBasalt"),
                  ((side*1.29,sill,1.29),(.34,.34,2.35),"DarkCedar"),
                  ((side*1.154,sill,1.101),(.108,.229,2.196),"Indigo"),
                  ((side*1.362,sill-.161,1.98),(.168,.083,.157),"Bronze")]
    stock += [((0,sill,2.279),(2.54,.234,.158),"Indigo"),
              ((0,sill,2.498),(3.32,.42,.248),"DarkCedar"),
              ((0,sill,2.682),(3.57,.64,.144),"Rafter")]
    boxes(group,name+"_FixedPortal",stock,.012)
    hip(group,name+"_SnowRoof",(0,sill,2.734),(3.72,1.08),.57,edge=.15,snow=.085)
    ribs=[(((i-4)*.359,sill,2.738),(.088,.91,.105),"Cedar") for i in range(9)]
    boxes(group,name+"_CarvedRafterEnds",ribs,.008)


def gable_mesh(buf,c,size,h,key):
    x,y,z=c
    w,d=size[0]/2,size[1]/2
    r=max(0,w-d*.87)
    v=[(x-w,y-d,z),(x+w,y-d,z),(x+w,y+d,z),(x-w,y+d,z),(x-r,y,z+h),(x+r,y,z+h)]
    buf.poly(v[:4],key,(0,0,-1))
    for face,n in (((0,1,5,4),(0,-1,1)),((2,3,4,5),(0,1,1)),((1,2,5),(1,0,1)),((3,0,4),(-1,0,1))):
        buf.poly([v[i] for i in face],key,n)


def hip(group,name,center,dims,h,edge=.26,snow=.16):
    x,y,z=center
    w,d=dims
    b=geo.Buf(name)
    geo.box(b,(x,y,z+edge*.48),(w+.028,d+.025,edge),"Roof")
    gable_mesh(b,(x,y,z+edge-.013),(w,d),h,"Roof")
    # Closed snow mantle overlaps the dark roof from above, creating a visible snow cut at its edge.
    gable_mesh(b,(x,y,z+edge+snow*.29),(w+.038,d+.034),h+snow,"LidSnow")
    geo.box(b,(x,y,z+edge+.007),(w+.024,d+.021,.047),"LidSnow")
    return build(group,b,.012 if w<5 else .017)


def lantern(group,x,y,z,name,zscale=1.0):
    def p(alt,h):
        return z+alt*zscale,h*zscale
    entries=[]
    for a,h,w,k in ((.07,.14,.39,"RoughBasalt"),(.36,.47,.13,"FaceStone"),
                     (.643,.101,.32,"TrailStone"),(.76,.20,.192,"Lamp"),
                     (.887,.12,.43,"RoughBasalt"),(.977,.091,.367,"LidSnow")):
        zz,ht=p(a,h)
        entries.append(((x,y,zz),(w,w,ht),k))
    for sx in (-1,1):
        for sy in (-1,1):
            zz,ht=p(.774,.19)
            entries.append(((x+sx*.112,y+sy*.112,zz),(.034,.033,ht),"DarkCedar"))
    boxes(group,name,entries,.012)
    return (x,y,z+.79*zscale)


# Existing south portal. The raised stone is a trim plate at the original sill level.
fixed_gate("LedgeExit",ledge_sill,"LEDGE_South")
fixed_gate("DescentEntry",descent_sill,"DESCENT_North")
ledge_lamp=lantern("LedgeExit",-1.37,-2.92,-.01,"LEDGE_Toro",.87)
entry_lamp=lantern("DescentEntry",1.66,8.49,.017,"DESCENT_UpperToro",.83)
lower_lamp=lantern("DescentBanks",-1.61,-5.79,-3.14,"DESCENT_BendToro",.73)
box("LedgeExit","LEDGE_RewardPlinth",(-2.01,-1.91,.165),(1.19,.61,.34),"FaceStone",.028)
box("LedgeExit","LEDGE_RewardTop",(-2.01,-1.91,.349),(1.226,.647,.058),"TrailStone",.013)

path=[]
def paved(group,name,x0,x1,y0,y1,z):
    bed_h=.44
    box(group,name+"_Bed",((x0+x1)/2,(y0+y1)/2,z-.236),(x1-x0-.028,y1-y0-.028,bed_h),"RoughBasalt",.012)
    data=[]
    nx=max(2,round((x1-x0)/.57))
    ny=max(2,round((y1-y0)/.64))
    dx,dy=(x1-x0)/nx,(y1-y0)/ny
    for i in range(nx):
        for j in range(ny):
            data.append(((x0+(i+.5)*dx,y0+(j+.5)*dy,z-.048),(dx-.009,dy-.009,.096),
                         "TrailStone" if rng.random()>.24 else "FaceStone"))
    boxes(group,name+"_Pavers",data,.007)
    path.append(("landing",x0,x1,y0,y1,z))


paved("DescentEntry","DESCENT_Arrival",-1.40,1.40,7.80,10.225,0)
for i,(y,z) in enumerate(((7.8,0),(3.12,-1.08),(-1.56,-2.16))):
    tag="DESCENT_"+str(i+1)
    append_models("DescentFlight_240","DescentTrail",(0,y,z),tag+"_Flight")
    for t in range(6):
        path.append(("tread",-1.19,1.19,y-(t+1)*.38,y-t*.38,z-t*.18))
    if i<2:
        append_models("DescentLanding_240","DescentTrail",(0,y-3.48,z-.9),tag+"_Landing")
        path.append(("landing",-1.20,1.20,y-4.68,y-2.28,z-.9))
paved("DescentTrail","DESCENT_LowerWalk",-1.20,1.20,-6.42,-3.84,-3.06)
paved("DescentTrail","DESCENT_Turn",-1.20,2.83,-8.82,-6.42,-3.06)
beds=[]
for _,x0,x1,y0,y1,z in path:
    beds.append((((x0+x1)/2,(y0+y1)/2,z-.725),(x1-x0+.121,y1-y0-.041,1.40),"RoughBasalt"))
boxes("DescentTrail","DESCENT_RetainingSubgrade",beds,.008)


def terrain(buf,rows,bottom,key):
    """Closed terrain with a rectangular grid in plan and arbitrary surface heights."""
    nr,nc=len(rows),len(rows[0])
    def fill(zero=False):
        for j in range(nr-1):
            for i in range(nc-1):
                a,b,c,d=rows[j][i],rows[j][i+1],rows[j+1][i+1],rows[j+1][i]
                if zero:
                    a,b,c,d=[(p[0],p[1],bottom) for p in (a,b,c,d)]
                norm=(0,0,-1 if zero else 1)
                for pts in ((a,b,c),(a,c,d)):
                    average=sum(p[2] for p in pts)/3
                    buf.poly(pts,key(average,j,i) if not zero and callable(key) else "RoughBasalt",norm)
    fill()
    fill(True)
    edges=[(rows[0],(0,-1,0)),(rows[-1],(0,1,0)),
           ([r[0] for r in rows],(-1,0,0)),([r[-1] for r in rows],(1,0,0))]
    for edge,normal in edges:
        for a,b in zip(edge,edge[1:]):
            buf.poly([a,b,(b[0],b[1],bottom),(a[0],a[1],bottom)],"RoughBasalt",normal)


def rockset(group,name,items):
    buf=geo.Buf(name)
    for x,y,z,sx,sy,sz in items:
        geo.blob(buf,(x,y,z+sz*.21),(sx,sy,sz),"RoughBasalt",rng,subdiv=2,flat_bottom=False)
        geo.blob(buf,(x-.10*sx,y+.05*sy,z+.93*sz),(.91*sx,.87*sy,.27*sz),
                 "Snow",rng,subdiv=2,flat_bottom=False)
    return build(group,buf)


def pines(group,name,items):
    buf=geo.Buf(name)
    for x,y,z,h in items:
        w=.052*h
        geo.box(buf,(x,y,z+h*.22),(w,w,h*.49),"Trunk")
        for i in range(4):
            size=(.255-i*.048)*h
            base=z+(i*.172+.20)*h
            rot=rng.random()*math.tau
            geo.cone(buf,(x,y,base),size,.29*h,"Pine",segs=7,rot=rot,bottom=True)
            geo.cone(buf,(x,y,base+.104*h),size*.68,.195*h,"FrostPine",segs=7,rot=rot+.016,bottom=True)
    return build(group,buf)


track_shelf=[(-20.8,-5.48),(-15.3,-3.96),(-11.3,-3.37),(-9.09,-3.17),(-8.82,-3.12),(-6.43,-3.10),
             (-6.39,-3.10),(-4.32,-3.09),(-3.84,-3.11),(-1.56,-2.012),(.84,-2.025),(3.12,-.95),
             (5.52,-.95),(7.77,-.089),(7.815,-.06),(10.38,-.054)]
for side in (-1,1):
    chunks=[]
    strict_x=1.215
    for y,z in track_shelf:
        x = 1.415 if y>=7.8 else strict_x
        if side==1 and y<-6.40:
            x=2.845
        pts=[(side*x,y,z), (side*(x+.25),y,z+.033),
             (side*2.98,y,z+.12*rng.random()+(.24 if y>4 else .19)),
             (side*4.15,y,z+(.63 if side==1 else -.13)), (side*6.4,y,z-1.56),
             (side*10.8,y,z-3.34), (side*15.5,y,z-5.46)]
        chunks.append(sorted(pts))
    b=geo.Buf("DESCENT_"+("East" if side>0 else "West")+"_WalkSnowBank")
    terrain(b,chunks,-12.4,lambda z,j,i: "BlueSnow" if (i+j*3)%11==0 else "Snow")
    build("DescentBanks",b)

# A low ledge on the valley side and sparse stakes leave both directions readable.
for i,(y,z) in enumerate(((6.32,-.53),(3.9,-.94),(1.56,-1.86),(-1.68,-2.26),(-4.42,-3.10),(-7.91,-3.16))):
    # Bases stay outside the 2.4 m tread clearance.
    box("DescentBanks",f"DESCENT_PathingStone_{i:02}",(-1.485,y,z+.164),(.31,.60,.45),"FaceStone",.036)
    box("DescentBanks",f"DESCENT_PathingStoneSnow_{i:02}",(-1.48,y,z+.397),(.324,.601,.075),"Snow",.024)
rockset("DescentBanks","DESCENT_BendCliff",[
    (3.65,-9.84,-3.28,1.18,.83,1.70),(4.46,-8.88,-3.46,.91,.75,1.20),
    (-2.52,-9.32,-3.3,.95,1.04,1.18),(-3.81,-7.70,-3.29,1.02,.96,1.24),
    (2.86,-4.82,-3.41,1.11,1.14,1.35),(2.84,.37,-2.10,.74,1.41,1.16),
    (-3.81,1.89,-1.85,1.42,1.71,1.13),(2.46,6.65,-.34,.91,.83,1.19),
])
pines("DescentBanks","DESCENT_RidgePines",[
    (-4.20,7.8,-.27,4.7),(7.52,8.30,-2.20,5.47),(-5.53,2.30,-2.8,5.15),
    (5.45,-3.45,-3.62,5.8),(6.65,-8.44,-4.7,5.9),(-5.73,-7.96,-4.68,4.64),
    (-8.41,-4.7,-5.46,3.96),(10.10,-8.54,-6.8,4.0),(8.86,8.2,-2.8,5.6),
])

# Land under the north-looking inn proxy keeps the background in the same landscape as the staircase.
b=geo.Buf("DESCENT_InnRidge")
rows=[]
for y,height in ((10.245,-.08),(11.4,.02),(13.0,.51),(15.2,1.18),(19.35,1.33),(24.6,1.07),(29.0,.35),(37.0,-3.8)):
    rows.append([(x,y,height+.14*math.sin(x*.33+y*.14)-.026*max(abs(x)-13,0)) for x in range(-28,29,2)])
terrain(b,rows,-9.1,lambda z,j,i:"Snow" if i%7 else "BlueSnow")
build("InnVista",b)


def building(name,center,width,depth,stories,roof_height):
    """Snow Inn's plaster bays, dark timber, amber shoji and stepped hip roofs."""
    x,y,z=center
    front=y-depth/2
    for i,h in enumerate(stories):
        inset=i*.83
        w,d=width-2*inset,depth-1.02*i
        face=front+i*.44
        box("InnVista",name+f"_Storey{i}_Plaster",(x,face+d/2,z+h*.5),(w,d,h),"Plaster",.022)
        box("InnVista",name+f"_Storey{i}_Base",(x,face-.028,z+.201),(w+.092,.126,.402),
            "RoughBasalt" if i==0 else "DarkCedar",.013)
        beams=[]
        window_lamps=[]
        bays=max(3,round(w/2.13))
        pitch=w/bays
        for j in range(bays+1):
            xx=x-w/2+pitch*j
            beams.append(((xx,face-.091,z+h/2),(.155,.22,h-.02),"DarkCedar"))
        for j in range(bays):
            xx=x-w/2+pitch*(j+.5)
            wz=z+.59*h
            ww,wh=pitch*.75,h*.56
            kind="Amber" if j%5!=4 else "Paper"
            window_lamps.append(((xx,face-.078,wz),(ww,.127,wh),kind))
            for c in np.linspace(-.487,.487,5):
                beams.append(((xx+c*ww,face-.157,wz),(.040,.042,wh+.045),"DarkCedar"))
            for r in (-.51,-.17,.17,.51):
                beams.append(((xx,face-.164,wz+wh*r),(ww+.055,.044,.042),"DarkCedar"))
        for q in (.49,h-.175):
            beams.append(((x,face-.105,z+q),(w+.032,.217,.125),"DarkCedar"))
        # Readable return wall from the three-quarter lookback.
        for sign in (-1,1):
            for j in range(4):
                yy=face+(j+.5)*d/4
                xx=x+sign*(w/2+.028)
                beams.append(((xx,yy,z+h/2),(.137,.16,h-.05),"Cedar"))
                if j in (0,2):
                    window_lamps.append(((xx+sign*.055,yy+.46,z+h*.56),(.069,.69,h*.52),"Paper"))
        boxes("InnVista",name+f"_Storey{i}_Timbers",beams,.006)
        boxes("InnVista",name+f"_Storey{i}_Shoji",window_lamps,.008)
        y_mid=face+d/2
        if i<len(stories)-1:
            hip("InnVista",name+f"_SnowEave{i}",(x,y_mid,z+h-.074),(w+1.55,d+1.37),.74,edge=.255,snow=.18)
        else:
            hip("InnVista",name+"_MainHipRoof",(x,y_mid,z+h-.082),(w+1.88,d+1.64),roof_height,edge=.30,snow=.29)
        z+=h+.51
    return z


building("SNOW_INN",(-5.55,19.85,1.19),18.2,8.15,(3.15,2.35),2.30)
building("BATH_ANNEX",(6.45,17.90,.97),6.7,5.52,(2.63,),1.40)
building("INN_WEST_WING",(-15.17,22.94,.96),6.9,5.48,(2.39,),1.55)
box("InnVista","SNOW_INN_Noren",(-5.46,15.673,3.07),(1.76,.089,.33),"Indigo",.014)
pines("InnVista","INN_RidgeWindbreak",[
    (-19.7,18.5,.40,5.0),(-18.9,26.22,.31,6.4),(12.75,21.30,.59,6.9),(16.45,25.6,.50,7.3),
    (9.96,26.30,.61,5.6),(-11.3,27.8,.39,5.24),
])

# Keep the major silhouettes across the valley genuinely three-dimensional.
def mountain(group,name,x0,x1,y,depth,base,peaks,key):
    xs=np.linspace(x0,x1,73)
    crest=[]
    for x in xs:
        r=max((height*max(0,1-abs(x-u)/w)**.86 for u,height,w in peaks))
        r+=math.sin(x*.29)*1.13+math.sin(x*.106+4)*1.5
        crest.append(r)
    rows=[]
    for j,(dy,scale) in enumerate(((-.49,.085),(-.38,.24),(-.21,.59),(0,1),(.16,.79),(.32,.42),(.49,.12))):
        rows.append([(float(x),y+dy*depth+math.sin(float(x)*.079)*min(1.8,depth*.068),
                      base+scale*r+(math.sin(x*.5+j*1.22)*1.3 if j in (1,2,3,4,5) else 0))
                     for x,r in zip(xs,crest)])
    b=geo.Buf(name)
    cutoff=base+max(p[1] for p in peaks)*.72
    terrain(b,rows,base-14,lambda z,j,i: "PeakSnow" if z>cutoff else "PeakFace" if (i+2*j)%9<2 and j<2 else key)
    return build(group,b)


for side in (-1,1):
    # Several overlapping ranges behind the southward first view, and beyond the inn to the north.
    for i,(dist,base,key) in enumerate(((39,-13,"PeakNear"),(78,-24,"PeakMid"),(136,-31,"PeakFar"))):
        x0,x1=-104-16*i,107+24*i
        peaks=[(x, h+(i*5), w+i*2) for x,h,w in
               [(-105,28,48),(-75,38,33),(-40,26,34),(-11,34,27),(20,26,38),(45,32,26),
                (70,49,31),(96,37,27),(121,40,38)]]
        if side==1:
            peaks=[(x+7,h*.90,w) for x,h,w in peaks]
        if dist==39:
            peaks=[(x,h*(.37 if side<0 and -29<=x<=62 else .58 if side<0 else 1.07),w) for x,h,w in peaks]
        center=side*dist+(0 if side<0 else 24)
        mountain("DescentVista",f"DESCENT_Skyline_{side}_{i}",x0,x1,center,18+i*13,base,peaks,key)

mountain("DescentVista","DESCENT_Skyline_NorthShoulder",4,90,65,28,-14,
         [(18,46,23),(37,51,27),(62,56,23),(82,46,24)],"PeakMid")
# The playable bank opens onto a descending shoulder beyond the art-only fade marker.
b=geo.Buf("DESCENT_Skyline_TurnShoulder")
rows=[]
for y,z in ((-36,-12.8),(-24,-10.4),(-17,-6.3),(-13,-3.71),(-8.89,-3.32)):
    rows.append([(x,y,z-.32*abs(x-1.2)+.15*math.sin(x*.6+y*.4)) for x in np.linspace(-18,23,18)])
terrain(b,rows,-20,lambda z,j,i:"BlueSnow" if (i+j)%7==0 else "Snow")
build("DescentVista",b)

def basin_floor(group,name):
    b=geo.Buf(name)
    rows=[]
    for y,z in ((-201,-29),(-132,-27),(-78,-22),(-39,-19),(-18,-14),(-10,-10.3)):
        rows.append([(float(x),y,z+.055*abs(x)+1.12*math.sin(x*.095)+.72*math.sin((y+x)*.054))
                     for x in np.linspace(-186,186,36)])
    terrain(b,rows,-38,lambda z,j,i:"PeakMid" if j>2 else "PeakFar")
    return build(group,b)


basin_floor("DescentVista","DESCENT_Skyline_ValleyFloor")
ledge_valley=basin_floor("LedgeVista","LEDGE_VistaRidge_ValleyFloor")
ledge_valley.rotation_euler.z=-math.pi/2

# The first shot uses the genuine mountain-gate platform from the previous assembly.
b=geo.Buf("LEDGE_OverlookSnow")
rows=[]
for y in (-9.0,-6.3,-4.45,-2.15,.13,2.10,4.36,6.45,9.2):
    rows.append([(x,y,-.29-(abs(x+3.22))*.36+.08*math.sin(y*.7+x)) for x in (-21,-14,-9.1,-5.55,-3.24)])
terrain(b,rows,-10,lambda z,j,i:"BlueSnow" if j%3==1 else "Snow")
build("LedgeVista",b)
rockset("LedgeVista","LEDGE_OverlookRocks",[
    (-4.38,-4.39,-.88,.93,1.00,1.34),(-5.18,2.58,-1.2,.91,1.26,1.43),(-7.15,-5.82,-1.80,1.45,1.95,1.36),
    (-11.08,2.09,-3.05,1.29,1.80,2.14),(-3.79,6.5,-.7,1.10,1.25,1.43)])
pines("LedgeVista","LEDGE_PineShoulders",[
    (-5.06,-5.58,-1.11,4.18),(-8.75,-6.35,-2.41,4.8),(-7.89,6.95,-2.18,5.12),
    (-16.94,1.7,-5.2,4.67),(-12.61,6.32,-3.64,4.6),
])
# Westward mountain layers are built along Y and rotated to face out of the ledge.
for i,(dist,base,key) in enumerate(((31,-11,"PeakNear"),(67,-19,"PeakMid"),(113,-31,"PeakFar"))):
    peaks=[(-82,36,27),(-54,36,35),(-30,21,28),(0,26,25),(25,33,28),(55,27,33),(85,40,34)]
    if i==0:
        peaks=[(x,h*.46,w) for x,h,w in peaks]
    ridge=mountain("LedgeVista",f"LEDGE_VistaRidge_{i}",-100-i*8,100+i*8,dist,17+i*13,base,peaks,key)
    ridge.rotation_euler.z=math.pi/2


def camera(name,origin,eye,target,lens):
    data=bpy.data.cameras.new(name)
    ob=bpy.data.objects.new(name,data)
    review.objects.link(ob)
    ob.location=origin+Vector(eye)
    ob.rotation_euler=(origin+Vector(target)-ob.location).to_track_quat("-Z","Y").to_euler()
    data.lens=lens
    data.clip_end=390
    return ob


cams=[
    ("01_GateArrival",camera("01 / Ledge: first view after the red gate",ledge,(2.28,.09,1.65),(-9.35,-2.49,.54),23)),
    ("02_DescentArrival",camera("02 / Descent: first view at the fixed gate",descent,(.12,9.47,1.65),(.04,-18,-3.26),26)),
    ("03_Lookback",camera("03 / Snow Inn from the foot of the stairs",descent,(.94,-4.87,-1.41),(-3.61,18.8,3.77),27)),
    ("04_Bend",camera("04 / Last bend at eye height",descent,(-.37,-6.14,-1.41),(2.46,-7.55,-2.95),23)),
    ("05_Layout",camera("05 / Layout check, the hill and north ridge",descent,(29,-29,24),(-2.1,8.8,1.70),32)),
]
assert cams[0][1].location.z-ledge.z > 1.64
assert abs(cams[2][1].location.z-descent.z+1.41)<.001


def light(name,origin,pos,target,power,color,size=None):
    data=bpy.data.lights.new(name,"SUN" if size is None else "AREA")
    obj=bpy.data.objects.new(name,data)
    review.objects.link(obj)
    obj.location=origin+Vector(pos)
    obj.rotation_euler=(origin+Vector(target)-obj.location).to_track_quat("-Z","Y").to_euler()
    data.energy,data.color=power,rgb(color)
    if size is None:
        data.angle=math.radians(1.8)
    else:
        data.shape="DISK"
        data.size=size
    return obj


light("Dawn / Low winter sun",descent,(29,-21,12),(0,0,-2),2.20,"FFD3A0")
light("Dawn / Snow bounce at arrival",ledge,(1,-2,5),(-.9,-1,0),185,"E8EEFF",7.2)
light("Dawn / Cool trail bounce",descent,(0,-4,7),(0,0,-2),380,"CADFFF",11)
light("Dawn / Inn facade soft fill",descent,(-3.7,11.5,8),(-4,17,3),445,"FFD8BE",7.0)
for origin,lamps in ((ledge,[ledge_lamp]),(descent,[entry_lamp,lower_lamp])):
    for p in lamps:
        light("Dawn / Stone lantern",origin,p,(p[0],p[1],p[2]-1),35,"FFC582",.42)

# Preview steam stays separate from all FBX. The Unity anchors are at the warm vent and eaves.
steam_anchors=[(4.91,16.14,4.73),(6.10,16.47,4.95),(7.58,16.75,4.84)]
weather=bpy.data.materials.new("Preview / Bath steam")
weather.use_nodes=True
n=weather.node_tree.nodes
l=weather.node_tree.links
n.clear()
out=n.new("ShaderNodeOutputMaterial")
t=n.new("ShaderNodeTexCoord")
dist=n.new("ShaderNodeVectorMath")
dist.operation="DISTANCE"
dist.inputs[1].default_value=(.5,.5,.5)
l.new(t.outputs["Generated"],dist.inputs[0])
radial=n.new("ShaderNodeMapRange")
radial.clamp=True
radial.inputs["From Min"].default_value=.0
radial.inputs["From Max"].default_value=.495
radial.inputs["To Min"].default_value=1
radial.inputs["To Max"].default_value=0
l.new(dist.outputs["Value"],radial.inputs["Value"])
noise=n.new("ShaderNodeTexNoise")
noise.inputs["Scale"].default_value=5.7
noise.inputs["Detail"].default_value=4.1
l.new(t.outputs["Generated"],noise.inputs["Vector"])
density=n.new("ShaderNodeMath")
density.operation="MULTIPLY"
l.new(radial.outputs["Result"],density.inputs[0])
l.new(noise.outputs["Fac"],density.inputs[1])
rate=n.new("ShaderNodeMath")
rate.operation="MULTIPLY"
rate.inputs[1].default_value=1.16
l.new(density.outputs[0],rate.inputs[0])
vol=n.new("ShaderNodeVolumePrincipled")
vol.inputs["Color"].default_value=(*rgb("DCE7F0"),1)
vol.inputs["Anisotropy"].default_value=.14
l.new(rate.outputs[0],vol.inputs["Density"])
glow=n.new("ShaderNodeMath")
glow.operation="MULTIPLY"
glow.inputs[1].default_value=.31
l.new(rate.outputs[0],glow.inputs[0])
l.new(glow.outputs[0],vol.inputs["Emission Strength"])
vol.inputs["Emission Color"].default_value=(*rgb("D8E4F1"),1)
l.new(vol.outputs[0],out.inputs["Volume"])
for i,(x,y,z) in enumerate(steam_anchors):
    for j in range(2):
        box_obj=box("InnVista",f"Preview_Steam_{i}_{j}",
                    (x-.53*j,y+.15*j,z+.98+j*1.20),(1.55+j*.79,1.13+j*.44,2.32+j*.84),"Snow")
        groups["InnVista"][0].objects.unlink(box_obj)
        review.objects.link(box_obj)
        box_obj.data.materials.clear()
        box_obj.data.materials.append(weather)

world=bpy.data.worlds.new("Dawn / Apricot horizon under blue")
SCENE.world=world
world.use_nodes=True
n=world.node_tree.nodes
l=world.node_tree.links
bg=next(q for q in n if q.type=="BACKGROUND")
tc=n.new("ShaderNodeTexCoord")
sep=n.new("ShaderNodeSeparateXYZ")
neg=n.new("ShaderNodeMath")
neg.operation="MULTIPLY"
neg.inputs[1].default_value=-1
r=n.new("ShaderNodeValToRGB")
r.color_ramp.elements[0].position=0
r.color_ramp.elements[0].color=(*rgb("FFD7AE"),1)
for z,c in ((.065,"F3CABC"),(.165,"E0C7CA"),(.34,"ADBBD4"),(.63,"7C9ABD")):
    r.color_ramp.elements.new(z).color=(*rgb(c),1)
r.color_ramp.elements[-1].color=(*rgb("648AB5"),1)
l.new(tc.outputs["Normal"],sep.inputs[0])
l.new(sep.outputs["Z"],neg.inputs[0])
l.new(neg.outputs[0],r.inputs[0])
l.new(r.outputs[0],bg.inputs["Color"])
bg.inputs["Strength"].default_value=.66

geo.setup_cycles(36,bounces=4)
SCENE.cycles.glossy_bounces=3
SCENE.cycles.volume_bounces=1
SCENE.cycles.use_denoising=True
SCENE.cycles.use_adaptive_sampling=True
SCENE.cycles.adaptive_threshold=.035
SCENE.render.resolution_x,SCENE.render.resolution_y=1440,900
SCENE.render.image_settings.file_format="PNG"
SCENE.view_settings.view_transform="AgX"
SCENE.view_settings.look="AgX - Medium High Contrast"
SCENE.view_settings.exposure=.40
SCENE.camera=cams[2][1]
SCENE.render.filepath="//Previews/03_Lookback.png"
fade=bpy.data.objects.new("Suggested fade trigger / DESCENT",None)
review.objects.link(fade)
fade.location=descent+v3((2.52,-3.06,-7.62))
fade.empty_display_type="CIRCLE"
fade.empty_display_size=.58
for s in bpy.data.screens:
    for a in s.areas:
        if a.type=="VIEW_3D":
            a.spaces.active.region_3d.view_perspective="CAMERA"
            a.spaces.active.overlay.show_overlays=False
            a.spaces.active.shading.color_type="MATERIAL"

# Remove duplicated packed bitmap datablocks brought by the referenced platform.
for image in list(bpy.data.images):
    base=image.name.rsplit(".png",1)[0]+".png" if ".png" in image.name else None
    if base and base!=image.name and (match:=bpy.data.images.get(base)):
        image.user_remap(match)
        bpy.data.images.remove(image)
bpy.context.view_layer.update()


def bvh(obs):
    graph=bpy.context.evaluated_depsgraph_get()
    coords,faces,names=[],[],[]
    for o in obs:
        ev=o.evaluated_get(graph)
        me=ev.to_mesh()
        start=len(coords)
        coords.extend(ev.matrix_world @ v.co for v in me.vertices)
        for f in me.polygons:
            faces.append(tuple(start+i for i in f.vertices))
            names.append(o.name)
        ev.to_mesh_clear()
    return BVHTree.FromPolygons(coords,faces),names


def measure():
    route,_=bvh([o for key in ("DescentEntry","DescentTrail","DescentBanks") for o in groups[key][0].objects])
    count=0
    for kind,x0,x1,y0,y1,z in path:
        for x in ((x0+x1)*.5,x0+.29,x1-.29):
            for t in (.23,.56,.77):
                y=y0+(y1-y0)*t
                origin=descent+Vector((x,y,z+.7))
                p=route.ray_cast(origin,Vector((0,0,-1)),.85)[0]
                assert p is not None and abs(p.z-(descent.z+z))<.021,(kind,x,y,z,p)
                count+=1
    assert all(x0>=-DS[0]/2 and x1<=DS[0]/2 and y0>=-DS[2]/2 for _,x0,x1,y0,_,_ in path)
    assert abs(path[0][5])<1e-7 and abs(path[-1][5]+3.06)<1e-7
    for group,origin,sill in (("LedgeExit",ledge,ledge_sill),("DescentEntry",descent,descent_sill)):
        tree,_=bvh(groups[group][0].objects)
        for x in np.linspace(-1.09,1.09,11):
            for z in np.linspace(.015,2.185,11):
                start=origin+Vector((x,sill-.60,z))
                assert tree.ray_cast(start,Vector((0,1,0)),1.20)[0] is None,(group,x,z)
    all_art=[o for key,group in groups.items() if group[1]==descent for o in group[0].objects]
    art,names=bvh(all_art)
    def cast(cam,t):
        ray=descent+Vector(t)-cam.location
        loc,n,idx,d=art.ray_cast(cam.location,ray.normalized(),ray.length+2)
        return names[idx] if idx is not None else None
    eye=cams[2][1]
    sight=[cast(eye,(x,15.78,z)) for x in (-12,-9,-6,-3,0,2) for z in (2.35,3.12,3.6,5.4,7.6)]
    visible=sum(name is not None and (name.startswith("SNOW_INN") or name.startswith("INN_WEST")) for name in sight)
    assert visible>=6,(visible,sight)
    return {"validTreadSurfaceRays":count,"clearRaysPerFixedPortal":121,"stairRiserM":.18,"stairTreadM":.38,
            "entranceDeckAndStairWidthM":[2.8,2.4],"pathHorizontalLengthM":round(10.125+7.62+2.62,3),
            "elevationDropM":3.06,"lookbackSightRaysOnInn":visible,
            "lookbackSightTargets":len(sight),"lookbackEyeWorldUnity":unity(eye.location),"pathTopHeightsAreLocal":True}


metrics=measure()
print("Route:",metrics,flush=True)
(OUT/"RouteQA.json").write_text(json.dumps(metrics,indent=2)+"\n")
for key in ("LedgeExit","LedgeVista"):
    groups[key][0].hide_render=True
borrowed.hide_render=True
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/"MountainGateDescent.blend"),relative_remap=False)

if "--qa" in ARGS or "--export" in ARGS:
    sys.path.insert(0,str(QA))
    import qa_check
    batches={
        "LedgeExit":[*groups["LedgeExit"][0].objects,*borrowed.objects],
        "LedgeOverlook":[o for o in groups["LedgeVista"][0].objects if "Ridge" not in o.name],
        "DescentRoute":[o for key in ("DescentEntry","DescentTrail","DescentBanks") for o in groups[key][0].objects],
        "InnVista":list(groups["InnVista"][0].objects),
    }
    for key in ("DescentVista","LedgeVista"):
        for o in groups[key][0].objects:
            if "Skyline" in o.name or "VistaRidge" in o.name:
                batches[o.name]=[o]
    audits={}
    for label,models in batches.items():
        audits[label]=qa_check.run(objects=[o.name for o in models],profile="game",tol=.043)
        print(label,len(audits[label]["errors"]),"QA errors",flush=True)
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
    for name,(col,anchor,room) in groups.items():
        models=list(col.objects)
        bpy.ops.object.select_all(action="DESELECT")
        for ob in models:
            ob.location-=anchor
            ob.select_set(True)
        bpy.context.view_layer.update()
        expected={o.name:signature(o) for o in models}
        out=target/f"SM_SD_{name}.fbx"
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
        parts[name]={"file":str(out.relative_to(OUT)),"room":room,"roomLocalPosition":[0,0,0],
                     "roomAnchorWorld":unity(anchor),"meshCount":len(models),"triangles":triangles,"materialSlots":slots}
        roundtrip[name]={"objects":len(new),"triangles":triangles,"maxBoundsDeltaM":error}
    for guide,path_out in ((roundtrip,"FBXRoundtrip.json"),({
        "reference":str(DAWN.relative_to(ROOT)),"useTogetherWith":"Tools/Blender/ch6/PondToMountainGate",
        "parts":parts,"materialRecipes":{k:v for k,v in recipes.items() if any(k in p["materialSlots"] for p in parts.values())},
        "connection":["Socket_LEDGE_02","Socket_DESCENT_01"],
        "authoredDoorAnchorsRoomLocal":{"Socket_LEDGE_02":[0,0,ledge_sill],"Socket_DESCENT_01":[0,0,descent_sill]},
        "suggestedSteamEmittersRoomLocal":[unity(p) for p in steam_anchors],
        "suggestedFadeSampleRoomLocal":[2.52,-3.06,-7.62],
        "draftSolverGoalRoomLocal":[0,0,0],
    },"UnityHandoff.json"),({
        "room":"Room_DESCENT","axes":"Unity local X,Y,Z",
        "visualSurfacePlanProposal":True,
        "sampleRoomLocal":[2.52,-3.06,-7.62],
        "stepAndLandingTops":[{"kind":kind,"xRange":[x0,x1],"topY":z,"zRange":[y0,y1]} for kind,x0,x1,y0,y1,z in path],
    },"CollisionGuide.json")):
        (OUT/path_out).write_text(json.dumps(guide,indent=2)+"\n")

if "--render" in ARGS:
    folder=OUT/"Previews"
    folder.mkdir(exist_ok=True)
    if "--quick" in ARGS:
        SCENE.render.resolution_percentage=54
        SCENE.cycles.samples=13
    for image,c in cams:
        ledge_camera=image=="01_GateArrival"
        for k,(col,anchor,_) in groups.items():
            col.hide_render=(anchor==ledge)!=ledge_camera
        if image=="05_Layout":
            groups["DescentVista"][0].hide_render=True
        borrowed.hide_render=not ledge_camera
        for ob in review.objects:
            if ob.type=="MESH":
                ob.hide_render=ledge_camera
        SCENE.camera=c
        SCENE.render.filepath=str(folder/(image+".png"))
        assert bpy.ops.render.render(write_still=True)=={"FINISHED"}
    for col,_,_ in groups.values():
        col.hide_render=False
    borrowed.hide_render=False

if "--review" in ARGS:
    sys.path.insert(0,str(QA))
    import review_shots
    for title,group_keys,mode in (("Ledge",("LedgeExit",),"random"),
                                  ("Trail",("DescentEntry","DescentTrail"),"wire"),
                                  ("Inn",("InnVista",),"material")):
        review_shots.run(objects=[o.name for g in group_keys for o in groups[g][0].objects],
                         out=str(OUT/f"QA_{title}.png"),views=["front","three_quarter"],res=460,mode=mode)
