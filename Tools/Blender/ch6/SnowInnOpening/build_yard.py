"""Build the Snow Inn opening at the Act 1 gate and snow courtyard coordinates."""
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
DAWN = ROOT/"Tools/LevelSolver/c6_snowinn/act1_dusk.py"
POND = ROOT/"Tools/Blender/ch6/PondToMountainGate"
PARTS = ROOT/"Tools/Blender/parts"
QA = next(p for p in sorted((Path.home()/".codex/plugins/cache/blender-agent-skills/blender-agent-skills").glob("*/skills/blender-asset-qa/scripts"),reverse=True) if (p/"qa_check.py").is_file())
SCENE = bpy.context.scene
SCENE.unit_settings.system = "METRIC"
SCENE.unit_settings.scale_length = 1
for old in list(bpy.data.objects):
    bpy.data.objects.remove(old, do_unlink=True)


def room_record(name):
    """Evaluate only literal layout data and the source's coordinates and fixture constructors."""
    values={"YARD_ZC":2.0,"V":lambda x,y,z:{"x":x,"y":y,"z":z},
            "block":lambda name,center,size:{"id":name,"center":center,"size":size},
            "ice":lambda name,center,size:{"id":name,"center":center,"size":size}}
    tree=ast.parse(DAWN.read_text())
    node=next(n.value for n in tree.body if isinstance(n,ast.Assign) and any(isinstance(t,ast.Name) and t.id==name for t in n.targets))
    return eval(compile(ast.Expression(node),str(DAWN),"eval"),{"__builtins__":{}},values)


def v3(u):
    return Vector(tuple(u[k] for k in ("x","z","y")) if isinstance(u,dict) else (u[0],u[2],u[1]))


def unity(v):
    return [round(float(v[0]),5),round(float(v[2]),5),round(float(v[1]),5)]


gate_room,yard_room=room_record("GATE"),room_record("YARD")
gate,yard=(v3(r["position"]) for r in (gate_room,yard_room))
assert tuple(v3(gate_room["size"]))==(12,12,6) and tuple(v3(yard_room["size"]))==(20,20,6)
standing=yard_room["standingDoors"][0]
assert standing["facing"]=="East"
standing_sill=v3(standing["center"])
gate_sill=v3(gate_room["size"]).y/2+.125

def collection(name):
    c=bpy.data.collections.new(name)
    SCENE.collection.children.link(c)
    return c


groups={}
for key,label,anchor,room in [
    ("GateApproach","01 / Outside mountain gate, stone approach",gate,"Room_GATE"),
    ("GateFront","02 / Opening mountain gate",gate,"Room_GATE"),
    ("YardGround","03 / Courtyard ground and ice curbs",yard,"Room_YARD"),
    ("YardWalls","04 / Courtyard walls and timber eaves",yard,"Room_YARD"),
    ("YardDoor","05 / Two-sided standing door",yard,"Room_YARD"),
    ("YardInn","06 / Snow Inn silhouette and paper windows",yard,"Room_YARD"),
    ("GateVista","07 / Dusk ridge beyond the mountain entrance",gate,"Room_GATE"),
    ("YardVista","08 / Dusk ridge above the courtyard",yard,"Room_YARD"),
]:
    groups[key]=(collection(label),anchor,room)
review=collection("09 / Blender preview only")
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
    n="M_YD_"+key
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


def append_models(name,group,local,prefix,turn=0):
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
        o.matrix_world=Matrix.Translation(anchor+Vector(local)) @ Matrix.Rotation(turn,4,"Z") @ o.matrix_world
        for i,m in enumerate(old_mat):
            clean=bpy.data.materials.get(m.name.split(".")[0],m)
            o.data.materials[i]=clean
            add_existing_material(clean)
        added.append(o)
    return added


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




# Keep the silhouette of the closing gate, but use the fixed-door indigo on the front.
front=append_models("MountainGate","GateFront",(0,gate_sill,0),"GATE_Shared")
for o in front:
    o.data.materials[0] = materials["Indigo"] if "Lacquered" in o.name else o.data.materials[0]
    if o.name.endswith("Lacquered_Head"):
        o.location.y-=.0045
        for v in o.data.vertices:
            v.co.x*=.993
append_models("MountainGateRearPlaque","GateFront",(0,gate_sill-.292,2.455),"GATE_FrontPlaque")
for side in (-1,1):
    rockset("GateApproach",f"GATE_Cliff_{side}",[
        (side*2.70,6.08,-.13,1.22,.87,2.01),
        (side*4.71,6.38,-.54,1.86,1.24,2.74),
        (side*6.98,6.68,-.37,2.06,1.31,3.32),
        (side*5.77,5.9,-.06,.93,.65,1.47),
        (side*5.23,-.26,-.15,1.0,1.41,.87),
        (side*4.5,-3.73,-.12,1.03,1.11,.69),
    ])
for index,y in enumerate((-4.7,-.12,3.72)):
    lantern("GateApproach",(-1 if y>0 else 1)*2.69,y,-.012,f"GATE_PathToro_{index:02d}",.85)
box("GateApproach","GATE_SnowBase",(0,0,-.22),(12.49,12.49,.40),"Snow",.035)
slabs=[]
for i in range(13):
    y=-5.85+i*.928
    for j in range(4):
        x=(j-1.5)*.552+((i%2)-.5)*.071
        slabs.append(((x,y,-.05),(.543,.919,.102),"TrailStone" if rng.random()>.29 else "FaceStone"))
boxes("GateApproach","GATE_ApproachFlags",slabs,.008)
pines("GateVista","GATE_ScatteredSlopePines",[(-7.0,1.4,-.5,5.54),(7.7,2.21,-.35,4.7),
        (5.54,8.48,-.54,5.43),(-6.44,9.88,-.61,5.2),(9.4,9.95,-1.03,6.9)])


# Authored ice remains a Unity surface. The snow slab has an exact 1.2 m seam for it.
ice_spec=yard_room["iceFloors"][0]
ice_z=ice_spec["center"][1]
ice_half=ice_spec["size"][1]/2
b=geo.Buf("YARD_SnowSlabs")
for a,c in ((-10.25,ice_z-ice_half),(ice_z+ice_half,10.25)):
    geo.box(b,(0,(a+c)/2,-.17),(20.5,c-a,.34),"Snow")
build("YardGround",b)
box("YardGround","YARD_IceBase",(0,ice_z,-.18),(20.49,ice_half*2-.006,.325),"TrailStone")
for f in yard_room["fixtures"]:
    x,y,z=v3(f["center"])
    w,d,h=v3(f["size"])
    run=[((x,y,z-.018),(w-.012,d-.006,h-.036),"RoughBasalt")]
    for i in range(11):
        xx=x+(i-5)*w/11
        run.append(((xx,y,h-.070),(w/11-.009,d-.003,.132),"FaceStone" if i%4 else "TrailStone"))
        if i%3!=1:
            run.append(((xx+.015,y,h-.013),(w/11-.02,d-.035,.029),"Snow"))
    boxes("YardGround",f["id"]+"_StoneDress",run,.008)


# Perimeter meshes substitute for the visual wall planes; the original door apertures stay open.
def wall_pose(side,along,height,length,deep,tall,inner=0):
    sign=-1 if side in ("South","West") else 1
    normal=sign*(10.125-inner)
    if side in ("South","North"):
        return (along,normal,height),(length,deep,tall)
    return (normal,along,height),(deep,length,tall)


for side in ("South","North","East","West"):
    length=10.245 if side in ("South","North") else 9.996
    size=3.18
    openings=[(d["offset"]-1.25,d["offset"]+1.25) for d in yard_room["doors"] if d["wall"]==side]
    cuts=sorted({-length,length,*[v for pair in openings for v in pair]})
    structures,plinth,logs,panels=[],[],[],[]
    for a,b in zip(cuts,cuts[1:]):
        x=(a+b)/2
        span=b-a
        cut=any(l<x<r for l,r in openings)
        lo=2.35 if cut else 0
        structures.append((*wall_pose(side,x,(size+lo)/2,span-.005,.239,size-lo-.004),"Plaster"))
        if not cut:
            plinth.append((*wall_pose(side,x,.317,span-.019,.078,.634,.142),"RoughBasalt"))
        n=max(1,round(span/1.32))
        for i in range(n):
            xx=a+(i+.5)*span/n
            z=(size+max(lo,.659))/2
            panels.append((*wall_pose(side,xx,z,span/n-.028,.037,size-max(lo,.659)-.039,.130),"Plaster"))
        if not cut:
            for i in range(1,n):
                xx=a+i*span/n
                logs.append((*wall_pose(side,xx,1.793,.11,.078,2.247,.146),"DarkCedar"))
    boxes("YardWalls","YARD_"+side+"_Core",structures,.003)
    boxes("YardWalls","YARD_"+side+"_Plinth",plinth,.009)
    boxes("YardWalls","YARD_"+side+"_Plaster",panels,.007)
    if logs:
        boxes("YardWalls","YARD_"+side+"_Timbers",logs,.007)
    cap=[(*wall_pose(side,0,3.185,length*2-.014,.518,.18),"DarkCedar"),
         (*wall_pose(side,.002,3.322,length*2-.031,.472,.163),"Snow")]
    for i in range(26):
        xx=-length+.20+(2*length-.40)*i/25
        cap.append((*wall_pose(side,xx,3.043,.103,.532,.159,.156),"Rafter"))
    boxes("YardWalls","YARD_"+side+"_SnowEave",cap,.008)


# The standing frame has a distinct roof from the mountain gate. Openings and two landing boxes stay bare.
def standing_door():
    bx=geo.Buf("YARD_TF_WoodAndIndigo")
    def b(center,size,key):
        across,depth,z=center
        wx,wy,wz=size
        geo.box(bx,(depth,standing_sill.y+across,z),(wy,wx,wz),key)
    for s in (-1,1):
        b((s*1.175,0,.104),(.142,.197,.206),"FaceStone")
        b((s*1.177,0,1.278),(.145,.196,2.142),"Cedar")
        b((s*1.127,0,1.16),(.054,.16,2.304),"Indigo")
    b((0,0,2.278),(2.186,.181,.156),"Indigo")
    b((0,0,2.468),(3.06,.388,.214),"DarkCedar")
    b((0,0,2.605),(3.23,.661,.138),"Rafter")
    for i in range(9):
        b(((i-4)*.327,0,2.69),(.094,.89,.116),"DarkCedar")
    build("YardDoor",bx,.006)
    buf=geo.Buf("YARD_TF_HipSnow")
    box_y=standing_sill.y
    geo.box(buf,(0,box_y,2.803),(.992,3.402,.152),"Roof")
    # The helper's ridge runs along X; rotate the finished mesh to run along the yard's N/S direction.
    top=geo.Buf("Roof profile")
    gable_mesh(top,(0,0,2.873),(3.398,.985),.449,"Roof")
    gable_mesh(top,(0,0,2.952),(3.435,1.023),.516,"LidSnow")
    for face,mat in zip(top.faces,top.keys):
        buf.poly([(-top.verts[i].y,box_y+top.verts[i].x,top.verts[i].z) for i in face],mat)
    build("YardDoor",buf,.012)


standing_door()

# Lights sit outside portal keep-outs and bracket the first sightline, leaving the ice markings to Unity.
lamps=[(-4.72,-1.5), (4.10,-1.91),(-5.54,6.76),(6.38,6.87)]
for i,(x,y) in enumerate(lamps):
    lantern("YardGround",x,y,-.012,f"YARD_Toro_{i}",1.04 if i<2 else .92)

# Reuse the chapter's roof vocabulary for a two-storey backdrop beyond the north wall.
def inn():
    for i,(w,d,z,h) in enumerate(((19.6,6.45,.08,3.28),(17.34,5.7,3.67,2.07))):
        x,y=-2.4,14.48+i*.4
        face=y-d/2
        box("YardInn",f"YARD_INN_{i}_Shell",(x,y,z+h*.5),(w,d,h),"Plaster",.018)
        env=[]
        n=9
        for j in range(n):
            xx=x+(j+.5-n/2)*w/n
            env += [((xx,face-.087,z+h*.56),(w/n*.75,.129,h*.56),"Amber" if j%5!=3 else "Paper"),
                    ((xx-w/n*.43,face-.121,z+h*.50),(.109,.154,h-.044),"DarkCedar")]
            for k in range(3):
                env.append(((xx+(k-1)*w/n*.192,face-.175,z+h*.56),(.048,.052,h*.57),"DarkCedar"))
            for k in (-1,1):
                env.append(((xx,face-.183,z+h*(.56+k*.12)),(w/n*.75+.012,.054,.058),"DarkCedar"))
        boxes("YardInn",f"YARD_INN_{i}_Shoji",env,.003)
        hip("YardInn",f"YARD_INN_{i}_Roof",(x,y,z+h-.027),(w+1.36,d+1.22),.54 if i==0 else 1.49,edge=.17,snow=.19)
    box("YardInn","YARD_INN_Foundation",(-2.4,14.21,-.36),(21.2,8.00,.98),"Snow",.018)
    pines("YardInn","YARD_INN_Pines",[(-12.3,10.99,-.01,5.43),(9.98,11.20,-.002,5.9),(10.72,14.8,-.01,6.7)])


inn()
# Ground and silhouettes beyond each level footprint.
for group,key in (("GateVista","GATE"),("YardVista","YARD")):
    base=geo.Buf(key+"_Skirt")
    edge=6.255 if key=="GATE" else 10.255
    for sign in (-1,1):
        geo.box(base,(sign*(edge+6),0,-.328),(11.994,2*edge+20,.62),"Snow")
    for sign in (-1,1):
        geo.box(base,(0,sign*(edge+4.98),-.326),(2*edge+.031,9.95,.58),"Snow")
    build(group,base)
    for j,(dist,base_z,k) in enumerate(((26,-9,"PeakNear"),(59,-15,"PeakMid"),(102,-21,"PeakFar"))):
        peaks=[(-72,20,29),(-50,24,29),(-28,22,25),(-6,16,28),(17,30,27),(43,23,28),(60,34,27),(86,28,37)]
        if j==0:
            peaks=[(x,h*.56,len_) for x,h,len_ in peaks]
        mountain(group,f"{key}_Ridge_{j}",-100-j*18,107+j*22,dist,14+j*12,base_z,peaks,k)


def preview_box(group,name,c,s,key,bevel=0):
    ob=box(group,name,c,s,key,bevel)
    groups[group][0].objects.unlink(ob)
    review.objects.link(ob)
    return ob


material("IcePreview","486476",.21)
material("BluePortalPreview","82B8D6",.27,em=.52)
material("WarmPortalPreview","F7C778",.41,em=1.74)

preview_only=[]
ice=preview_box("YardGround","Preview_Ice_Surface",(0,ice_z,-.025),(20.25,1.198,.050),"IcePreview")
preview_only.append(ice)
for sign,look in ((1,"WarmPortalPreview"),(-1,"BluePortalPreview")):
    film=preview_box("YardDoor","Preview_TF_"+look,(sign*.013,ice_z,1.101),(.010,2.198,2.197),look)
    preview_only.append(film)
    for i in range(4):
        ob=preview_box("YardDoor",f"Preview_TF_{look}_U{i}",(sign*.021,ice_z+(i-1.5)*.44,1.101),(.006,.028,2.182),
                       "DarkCedar" if sign>0 else "IcePreview")
        preview_only.append(ob)
    for i in range(3):
        ob=preview_box("YardDoor",f"Preview_TF_{look}_V{i}",(sign*.023,ice_z,.55*(i+1)),(.009,2.19,.027),
                       "DarkCedar" if sign>0 else "IcePreview")
        preview_only.append(ob)


def camera(name,origin,eye,target,lens):
    d=bpy.data.cameras.new(name)
    o=bpy.data.objects.new(name,d)
    review.objects.link(o)
    o.location=origin+Vector(eye)
    o.rotation_euler=(origin+Vector(target)-o.location).to_track_quat("-Z","Y").to_euler()
    d.lens=lens
    d.clip_end=235
    return o


shots=[
    ("01_MountainGate",camera("01 / Mountain gate, approach at eye level",gate,(-.92,-4.31,1.65),(.16,5.78,2.17),31)),
    ("02_SnowCourt",camera("02 / Snow court, standing-door reveal",yard,(2.60,-8.55,1.65),(.18,2.66,2.00),30)),
    ("03_WarmFace",camera("03 / The hall-facing side",yard,(4.27,-.46,1.65),(0,2.08,1.72),32)),
    ("04_ColdFace",camera("04 / The ice gallery-facing side",yard,(-4.02,-.32,1.65),(0,2.11,1.70),32)),
]


def light(name,origin,pos,target,power,color,size=None):
    d=bpy.data.lights.new(name,"SUN" if size is None else "AREA")
    o=bpy.data.objects.new(name,d)
    review.objects.link(o)
    o.location=origin+Vector(pos)
    o.rotation_euler=(origin+Vector(target)-o.location).to_track_quat("-Z","Y").to_euler()
    d.energy,d.color=power,rgb(color)
    if size is None:
        d.angle=math.radians(3.4)
    else:
        d.shape,d.size="DISK",size
    return o


light("Dusk / Last light",yard,(-9,18,12),(1,0,4.0),1.45,"FFD1B5")
light("Dusk / Snow bounce",yard,(1,-5,9),(0,2,0),950,"C6D3FF",12)
light("Dusk / Mountain path bounce",gate,(-3,-8,6),(0,5,0),460,"BDC9F2",9.7)
light("Dusk / Mountain crest light",gate,(-1.95,3.3,3.25),(0,6,2.1),73,"FFC082",3.6)
for x,y in lamps:
    light("Dusk / Stone lantern",yard,(x,y,.78),(x,y-.3,-.2),39,"FFBD7B",.46)
light("Dusk / Warm door spill",yard,(.31,ice_z,1.12),(2.1,ice_z,.05),115,"FFD29C",1.95)
light("Dusk / Cool door spill",yard,(-.3,ice_z,1.12),(-2.1,ice_z,.0),75,"9FCFFF",1.95)

portal_sets={}
for tag,sign in (("Warm",-1),("Cold",1)):
    where=Vector((sign*78,24,0))
    initial=set(review.objects)
    def stand(name,c,size,key):
        here=where+Vector((c[0]*sign,c[1],c[2]))
        return preview_box("YardDoor",tag+"_"+name,here,size,key,.008)
    floor="Cedar" if sign<0 else "FaceStone"
    stand("Floor",(8.3,0,-.118),(20,7.6,.236),floor)
    stand("Roof",(8.25,0,4.16),(20,7.6,.26),"DarkCedar")
    for side in (-1,1):
        stand("Wall",(8.25,side*3.81,2.08),(20,.41,4.16),"Plaster" if sign<0 else "Indigo")
        for j in range(8):
            x=1.40+j*1.83
            stand("Pillar",(x,side*2.91,1.98),(.24,.34,3.98),"DarkCedar" if sign<0 else "Rafter")
            stand("SidePanel",(x+.15,side*3.56,1.62),(1.38,.091,2.48),"Amber" if sign<0 else "BluePortalPreview")
    for j in range(8):
        stand("CrossBeam",(1.4+j*1.83,0,3.88),(.27,6.8,.33),"Rafter")
    stand("RearWall",(16.4,0,1.96),(.245,7.45,3.96),"DarkCedar")
    if sign>0:
        stand("Ice",(8.0,0,.013),(15.6,1.63,.025),"IcePreview")
    for j in range(3):
        where_light=where+Vector(((2+4*j)*sign,0,3.55))
        p=light(tag+" door / set light",Vector((0,0,0)),where_light,where_light-Vector((0,0,1)),
                105 if sign<0 else 130,"FFD090" if sign<0 else "B9DDFF",2.35)
    portal_sets[tag]=(where,set(review.objects)-initial)
    for o in portal_sets[tag][1]:
        o.hide_render=True

world=bpy.data.worlds.new("Snow Inn / Rose dusk and indigo sky")
SCENE.world=world
world.use_nodes=True
n=world.node_tree.nodes
l=world.node_tree.links
bg=next(o for o in n if o.type=="BACKGROUND")
tex=n.new("ShaderNodeTexCoord")
sep=n.new("ShaderNodeSeparateXYZ")
neg=n.new("ShaderNodeMath")
neg.operation="MULTIPLY"
neg.inputs[1].default_value=-1
r=n.new("ShaderNodeValToRGB")
r.color_ramp.elements[0].position=0
r.color_ramp.elements[0].color=(*rgb("F0A995"),1)
for z,color in ((.115,"E7A4AE"),(.24,"B98AAE"),(.415,"8D7AA8"),(.75,"65769D")):
    r.color_ramp.elements.new(z).color=(*rgb(color),1)
r.color_ramp.elements[-1].color=(*rgb("53678C"),1)
l.new(tex.outputs["Normal"],sep.inputs[0])
l.new(sep.outputs["Z"],neg.inputs[0])
l.new(neg.outputs[0],r.inputs[0])
l.new(r.outputs[0],bg.inputs["Color"])
bg.inputs["Strength"].default_value=.72

geo.setup_cycles(34,bounces=4)
SCENE.cycles.glossy_bounces=3
SCENE.cycles.use_denoising=True
SCENE.cycles.use_adaptive_sampling=True
SCENE.cycles.adaptive_threshold=.037
SCENE.render.resolution_x,SCENE.render.resolution_y=1360,850
SCENE.render.image_settings.file_format="PNG"
SCENE.view_settings.view_transform="AgX"
SCENE.view_settings.look="AgX - Medium High Contrast"
SCENE.view_settings.exposure=.58
SCENE.camera=shots[1][1]
SCENE.render.filepath="//Previews/02_SnowCourt.png"
for screen in bpy.data.screens:
    for a in screen.areas:
        if a.type=="VIEW_3D":
            a.spaces.active.region_3d.view_perspective="CAMERA"
            a.spaces.active.overlay.show_overlays=False
            a.spaces.active.shading.color_type="MATERIAL"
bpy.context.view_layer.update()


def bvh(obs):
    dg=bpy.context.evaluated_depsgraph_get()
    verts,faces=[],[]
    for o in obs:
        evaluated=o.evaluated_get(dg)
        m=evaluated.to_mesh()
        i=len(verts)
        verts.extend(evaluated.matrix_world @ v.co for v in m.vertices)
        faces.extend(tuple(i+j for j in p.vertices) for p in m.polygons)
        evaluated.to_mesh_clear()
    return BVHTree.FromPolygons(verts,faces)


def portal_probe(tree,point,forward,tangent,extent):
    checks=0
    for across in np.linspace(-1.092,1.092,13):
        for z in np.linspace(.026,2.187,13):
            p=point+tangent*across+Vector((0,0,z))-extent*forward
            hit=tree.ray_cast(p,forward,extent*2)[0]
            assert hit is None,(unity(point),round(across,4),round(z,4),unity(hit) if hit else None)
            checks+=1
    return checks


g=bvh([o for k in ("GateApproach","GateFront") for o in groups[k][0].objects])
y=bvh([o for k in ("YardWalls","YardGround","YardDoor") for o in groups[k][0].objects])
reports={"Socket_GATE_01":portal_probe(g,gate+Vector((0,gate_sill,0)),Vector((0,1,0)),Vector((1,0,0)),.55)}
for d in yard_room["doors"]:
    offset=d["offset"]
    side=d["wall"]
    axis=Vector((0,1,0) if side in ("North","South") else (1,0,0))
    tangent=Vector((1,0,0) if axis.y else (0,1,0))
    sign=1 if side in ("North","East") else -1
    p=yard + 10.125*sign*axis+offset*tangent
    reports[d["socketId"]]=portal_probe(y,p,axis,tangent,.55)
reports["TF_YARD (both sides)"]=portal_probe(y,yard+standing_sill,Vector((1,0,0)),Vector((0,1,0)),1.60)
approaches=0
for sign in (-1,1):
    direction=Vector((sign,0,0))
    for across in np.linspace(-1.242,1.242,13):
        for vertical in np.linspace(.026,2.342,13):
            origin=yard+standing_sill+Vector((sign*.101,across,vertical))
            hit=y.ray_cast(origin,direction,1.498)[0]
            assert hit is None,("standing door approach",sign,unity(hit))
            approaches+=1
(OUT/"ClearanceQA.json").write_text(json.dumps({"clearRays":reports,"nominalOpeningM":[2.2,2.2],"standingDoorsSideCheckedM":1.5, "standingApproachClearRays":approaches,
                                         "iceBandWidthM":ice_spec["size"][1]},indent=2)+"\n")
print("Original door openings: ",reports,flush=True)
for key,(col,_,_) in groups.items():
    col.hide_render=key.startswith("Gate")
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/"SnowInnOpening.blend"),relative_remap=False)
if "--qa" in ARGS or "--export" in ARGS:
    sys.path.insert(0,str(QA))
    import qa_check
    batches={key:list(groups[key][0].objects) for key in ("GateFront","GateApproach","YardGround","YardDoor","YardInn")}
    for o in groups["YardWalls"][0].objects:
        side=o.name.split("_")[1]
        batches.setdefault(side,[]).append(o)
    for k in ("GateVista","YardVista"):
        for o in groups[k][0].objects:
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
        out=target/f"SM_YD_{name}.fbx"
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
    for data,path in ((roundtrip,"FBXRoundtrip.json"),({
        "reference":str(DAWN.relative_to(ROOT)),
        "parts":parts,
        "materialRecipes":{k:v for k,v in recipes.items() if any(k in p["materialSlots"] for p in parts.values())},
        "Room_GATE_NorthM":unity(Vector((0,gate_sill,0))),
        "Room_YARD_StandingDoorM":unity(standing_sill),
        "standingDoorFacing":"East",
        "standingFront":"Socket_YARD_TFF",
        "standingBack":"Socket_YARD_TFB",
    },"UnityHandoff.json")):
        (OUT/path).write_text(json.dumps(data,indent=2)+"\n")

if "--render" in ARGS:
    out=OUT/"Previews"
    out.mkdir(exist_ok=True)
    if "--quick" in ARGS:
        SCENE.render.resolution_percentage=55
        SCENE.cycles.samples=12
    def area_visible(at_gate):
        for key,(col,_,_) in groups.items():
            col.hide_render=key.startswith("Gate")!=at_gate

    def composite_plane(name,location,aligned_x,frame):
        mat=bpy.data.materials.new(name)
        mat.use_nodes=True
        n,l=mat.node_tree.nodes,mat.node_tree.links
        n.clear()
        uv=n.new("ShaderNodeTexCoord")
        tex=n.new("ShaderNodeTexImage")
        tex.image=bpy.data.images.load(str(frame),check_existing=False)
        tex.extension="EXTEND"
        em=n.new("ShaderNodeEmission")
        out=n.new("ShaderNodeOutputMaterial")
        l.new(uv.outputs["Window"],tex.inputs["Vector"])
        l.new(tex.outputs["Color"],em.inputs[0])
        l.new(em.outputs[0],out.inputs[0])
        tangent=Vector((1,0,0) if aligned_x else (0,1,0))
        p=Vector(location)-tangent*1.1
        m=bpy.data.meshes.new(name)
        m.from_pydata([p,p+tangent*2.2,p+tangent*2.2+Vector((0,0,2.2)),p+Vector((0,0,2.2))],[],[(0,1,2,3)])
        ob=bpy.data.objects.new(name,m)
        review.objects.link(ob)
        m.materials.append(mat)
        ob.visible_shadow=False
        ob.visible_diffuse=False
        return ob,tex.image

    for image,c in shots:
        at_gate=image.startswith("01")
        warm=image.startswith("03")
        cold=image.startswith("04")
        use_set=warm or cold
        area_visible(at_gate)
        for ob in preview_only:
            ob.hide_render=at_gate or (use_set and ob!=ice)
        SCENE.camera=c
        composed=None
        if at_gate or use_set:
            old=c.location.copy()
            wall=[]
            if at_gate:
                origin=gate+Vector((0,gate_sill,0))
                c.location+=yard+Vector((0,-10.125,0))-origin
                area_visible(False)
                for ob in preview_only:
                    ob.hide_render=False
                wall=[o for o in groups["YardWalls"][0].objects if "South" in o.name]
                for ob in wall:
                    ob.hide_render=True
            else:
                origin=yard+standing_sill
                other,scene=portal_sets["Warm" if warm else "Cold"]
                c.location+=other-origin
                for col,_,_ in groups.values():
                    col.hide_render=True
                for ob in scene:
                    ob.hide_render=False
                for ob in preview_only:
                    ob.hide_render=True
            plate=out/(".Portal_"+image+".exr")
            SCENE.render.image_settings.file_format="OPEN_EXR"
            SCENE.render.image_settings.color_depth="32"
            SCENE.render.filepath=str(plate)
            assert bpy.ops.render.render(write_still=True)=={"FINISHED"}
            SCENE.render.image_settings.file_format="PNG"
            SCENE.render.image_settings.color_depth="8"
            c.location=old
            if use_set:
                for ob in scene:
                    ob.hide_render=True
            for ob in wall:
                ob.hide_render=False
            area_visible(at_gate)
            if use_set:
                ice.hide_render=False
            else:
                for ob in preview_only:
                    ob.hide_render=True
            composed=composite_plane("Preview through-view / "+image,origin,at_gate,plate)
        SCENE.render.filepath=str(out/(image+".png"))
        assert bpy.ops.render.render(write_still=True)=={"FINISHED"}
        if composed:
            ob,img=composed
            bpy.data.objects.remove(ob,do_unlink=True)
            bpy.data.images.remove(img)
            plate.unlink()
    for col,_,_ in groups.values():
        col.hide_render=False
    for ob in preview_only:
        ob.hide_render=False

if "--review" in ARGS:
    sys.path.insert(0,str(QA))
    import review_shots
    for key,mode in (("GateFront","material"),("YardDoor","wire"),("YardGround","random")):
        names=[o.name for o in groups[key][0].objects]
        review_shots.run(objects=names,out=str(OUT/f"QA_{key}.png"),views=["front","three_quarter"],res=460,mode=mode)
