"""Art for Sandbox_Impossible_06, assembled on the existing #1 ShedHall source."""
import json
import math
from pathlib import Path
import shutil
import sys

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree
import numpy as np

REPO=next((p for p in Path(__file__).resolve().parents if (p/"Assets/_Project/Data/Levels").is_dir()),
          Path("/Users/shijiean/Dev/NullSpace"))
BASE=REPO/"Tools/Blender/ch1_redo/ShedHall"
LEVEL=REPO/"Assets/_Project/Data/Levels/Sandbox_Impossible_06.json"
QA=next(p for p in sorted((Path.home()/".codex/plugins/cache/blender-agent-skills/blender-agent-skills").glob("*/skills/blender-asset-qa/scripts"),reverse=True) if (p/"qa_check.py").is_file())
ARGS=sys.argv[sys.argv.index("--")+1:]
OUT=Path(ARGS[0]).resolve()
OUT.mkdir(parents=True,exist_ok=True)
layout=json.loads(LEVEL.read_text())
yard,hall=layout["rooms"]

bpy.ops.wm.open_mainfile(filepath=str(BASE/"ShedHall.blend"))
SCENE=bpy.context.scene
def xyz(record):
    """Convert Unity room JSON to east, north, up in Blender (same as ch5/ch6)."""
    return record["x"], record["z"], record["y"]


def coll(name):
    result = bpy.data.collections.new(name)
    SCENE.collection.children.link(result)
    return result


def box_mesh(group, name, parts, bevel=0):
    """Build a mesh from closed boxes with metric, face-aligned tiling UVs."""
    verts, faces, keys = [], [], []
    origin = anchors[group]
    for center, size, key in parts:
        assert min(size) > 0, (name, center, size)
        n = len(verts)
        x, y, z = center
        u, v, w = (value / 2 for value in size)
        verts.extend(((x-u, y-v, z-w), (x+u, y-v, z-w), (x+u, y+v, z-w), (x-u, y+v, z-w),
                      (x-u, y-v, z+w), (x+u, y-v, z+w), (x+u, y+v, z+w), (x-u, y+v, z+w)))
        faces.extend(tuple(n + i for i in face) for face in
                     ((0,3,2,1), (4,5,6,7), (0,1,5,4), (1,2,6,5), (2,3,7,6), (3,0,4,7)))
        keys.extend([key] * 6)
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    collections[group].objects.link(obj)
    obj.location = origin
    mesh_groups[group].append(obj)
    slots = list(dict.fromkeys(keys))
    for key in slots:
        mesh.materials.append(materials[key])
    uv = mesh.uv_layers.new(name="UV0_Tile")
    for poly, key in zip(mesh.polygons, keys):
        poly.material_index = slots.index(key)
        if abs(poly.normal.z) > .5:
            u_axis, v_axis = 0, 1
        elif abs(poly.normal.x) > .5:
            u_axis, v_axis = 1, 2
        else:
            u_axis, v_axis = 0, 2
        for index in poly.loop_indices:
            point = verts[mesh.loops[index].vertex_index]
            repeats = 3 if key.startswith("HallSlat") else 1
            uv.data[index].uv = (point[u_axis]/1.8 * repeats, point[v_axis]/1.8)
    if bevel:
        edge = obj.modifiers.new("Edge highlights", "BEVEL")
        edge.width, edge.segments = bevel, (2 if bevel >= .007 else 1)
        edge.affect = "EDGES"
        edge.harden_normals = True
        weights = obj.modifiers.new("Face-weighted normals", "WEIGHTED_NORMAL")
        weights.keep_sharp = True
    return obj


def fixture_parts(room, prefix, key):
    return [(xyz(item["center"]), xyz(item["size"]), key)
            for item in room["fixtures"] if item["id"].startswith(prefix)]


def box(group, name, center, size, key, bevel=0):
    return box_mesh(group, name, [(center, size, key)], bevel)




groups={}
for c in SCENE.collection.children:
    for prefix,key in (("01","Courtyard"),("02","Shed"),("03","Hall"),("04","ShedFrames"),("05","HallFrames"),("06","Preview")):
        if c.name.startswith(prefix+" |"):
            groups[key]=c
for key,label in [("SouthPortal","07 | #18 hall / Raised south socket"),
                  ("Pillar","08 | #18 hall / Hollow pillar"),
                  ("Dais","09 | #18 hall / Entry dais"),
                  ("Gate","10 | #18 yard / Gate and low divider"),
                  ("Pedestal","11 | #18 yard / Exit pedestal")]:
    groups[key]=coll(label)
collections=groups
anchors={k:Vector(xyz((hall if k in ("Hall","HallFrames","SouthPortal","Pillar","Dais") else yard)["position"])) for k in groups}
mesh_groups={k:[o for o in c.objects if o.type=="MESH"] for k,c in groups.items()}
palette=json.loads((BASE/"UnityHandoff.json").read_text())["materialRecipes"]
materials={m.name.removeprefix("M_SH_"):m for m in bpy.data.materials if m.name.startswith("M_SH_")}
(OUT/"Textures").mkdir(exist_ok=True)
for f in (BASE/"Textures").glob("*.png"):
    shutil.copyfile(f,OUT/"Textures"/f.name)
bpy.context.view_layer.update()

def remove(group,name):
    ob=bpy.data.objects[name]
    mesh_groups[group].remove(ob)
    bpy.data.objects.remove(ob,do_unlink=True)


for ob in list(mesh_groups["Hall"]):
    if ob.name.startswith(("Socket_HALL_01","H_GoalCorner")):
        remove("Hall",ob.name)
for ob in list(mesh_groups["HallFrames"]):
    if ob.name.startswith("Socket_HALL_01"):
        remove("HallFrames",ob.name)
# Start the new views from the previous light rig. Remove old review cameras only.
preview=groups["Preview"]
for ob in list(preview.objects):
    if ob.type=="CAMERA":
        bpy.data.objects.remove(ob,do_unlink=True)

fixtures={f["id"]:f for r in layout["rooms"] for f in r["fixtures"]}
standing={d["id"]:Vector(xyz(d["center"])) for r in layout["rooms"] for d in r["standingDoors"]}
south=next(d for d in hall["doors"] if d["socketId"]=="Socket_HALL_01")
sill=Vector((south["offset"],-(hall["size"]["z"]+hall["wallThickness"])/2,south["elevation"]))
opening=south.get("width",2.2)
half=opening/2
trim=south.get("frameThickness",.15)
top=sill.z+opening+trim

def fixture(name):
    f=fixtures[name]
    return Vector(xyz(f["center"])),Vector(xyz(f["size"]))


def fitted(group,name,key):
    c,s=fixture(name)
    return box(group,name+"_Render",c,s,key,.009)


def jambs(group,label,p,axis,depth,head_height=2.35):
    """Local axes put the navy stock outside the 2.20 m clear aperture."""
    x,y,z=p
    parts=[]
    for side in (-1,1):
        u=side*(half+trim/2)
        c=(x,y+u,z+head_height/2) if axis=="X" else (x+u,y,z+head_height/2)
        d=(depth,trim-.001,head_height) if axis=="X" else (trim-.001,depth,head_height)
        parts.append((c,d,"Navy"))
    d=(depth-.008,opening-.003,trim-.001) if axis=="X" else (opening-.003,depth-.008,trim-.001)
    parts.append(((x,y,z+opening+trim/2),d,"Navy"))
    box_mesh(group,label+"_NavyLiner",parts,.006)


f=sill
w=hall["size"]["x"]/2+hall["wallThickness"]
parts=[]
for a,b in ((-w,f.x-half-trim),(f.x+half+trim,w)):
    parts.append((((a+b)/2,f.y,5),(b-a-.003,.25,10),"HallStone"))
parts.append(((f.x,f.y,(10+top)/2),(2*(half+trim)-.003,.243,10-top),"HallStone"))
parts.append(((f.x,f.y,f.z/2),(2*(half+trim)-.003,.243,f.z),"HallStoneDark"))
box_mesh("SouthPortal","H18_South_StoneCore",parts,.005)
side_lining=[]
for side in (-1,1):
    for k in range(4):
        start=1.39+k*2.65
        for zz,hh in ((1.46,2.36),(4.10,2.85),(7.65,4.16)):
            side_lining.append(((f.x+side*(start+1.30),-16.007,zz),(2.60,.032,hh),"HallAshlar"))
box_mesh("SouthPortal","H18_South_Ashlar",side_lining,.010)
box("SouthPortal","H18_South_BronzeRebate",(f.x,-15.994,top+.063),(2.498,.045,.078),"Bronze",.007)
jambs("SouthPortal","H18_South",f,"Y",.349)
box("SouthPortal","H18_South_SillPlate",(f.x,-16.014,.632),(2.198,.379,.044),"HallStone",.005)

# The top is the authored 0.50 m walking surface. Keep the drop uninterrupted across each open edge.
c,d=fixture("Dais_S")
z=c.z+d.z/2
box("Dais","H18_Dais_Stone",(c.x,c.y,z/2-.0065),(d.x-.043,d.y-.043,z-.013),"HallStoneDark",.011)
parts=[]
for i in range(5):
    for j in range(2):
        parts.append(((c.x+(i-2)*d.x/5,c.y+(j-.5)*d.y/2,z-.041),(d.x/5-.008,d.y/2-.008,.082),
                      "HallTerrazzoLight" if (i+j)%4 else "HallAshlar"))
box_mesh("Dais","H18_Dais_Top",parts,.006)
box("Dais","H18_Dais_Nose",(c.x,c.y+d.y/2-.021,.389),(d.x-.016,.023,.025),"Bronze",.003)

p=standing["PILLAR"]
for name in ("Pillar_N","Pillar_S","Pillar_E","Pillar_Top"):
    fitted("Pillar",name,"HallStoneDark" if name=="Pillar_E" else "HallStone")
jambs("Pillar","H18_Pillar",p,"X",.198)
# Match the fluted columns from the far end. The opening sides read as ordinary masonry until approached.
flutes=[]
for side in (-1,1):
    for j in range(5):
        xx=6.23+j*.378
        flutes.append(((xx,p.y+side*1.555,5.39),(.173,.058,8.55),"HallAshlar"))
    ys=p.y+side*1.399
    flutes.append(((5.907,ys,5.17),(.057,.226,9.05),"HallAshlar"))
    flutes.append(((5.886,ys,.313),(.087,.240,.604),"HallStoneDark"))
for j in range(6):
    yy=p.y+(j-2.5)*.399
    flutes.append(((5.891,yy,6.638),(.056,.231,6.97),"HallAshlar"))
box_mesh("Pillar","H18_Pillar_PilasterFlutes",flutes,.010)
box("Pillar","H18_Pillar_FloorSkirt",(7.857,p.y,.23),(.489,3.11,.44),"HallStoneDark",.009)
box("Pillar","H18_Pillar_HighCrown",(6.99,p.y,9.822),(2.207,3.111,.251),"HallStoneDark",.014)
box("Pillar","H18_Pillar_HeaderEtch",(5.875,p.y,2.458),(.041,2.488,.079),"Bronze",.004)

g=standing["GATE"]
for name in ("Gate_Wall_N","Gate_Wall_S"):
    u,v=fixture(name)
    box("Gate",name+"_Render",u,(v.x,v.y-.029,v.z),"CourtCast",.009)
    pieces=[]
    for i in range(2):
        for j in range(2):
            yy=u.y+(i-.5)*v.y/2
            parts_c=(u.x+.107,yy,(j+.5)*v.z/2)
            pieces.append((parts_c,(.024,v.y/2-.025,v.z/2-.029),"ShedPanel" if i else "CourtCast"))
    box_mesh("Gate",name+"_EastFaces",pieces,.007)
    box("Gate",name+"_TopMetal",(u.x,u.y,v.z-.019),(.256,v.y-.023,.034),"Graphite",.005)
jambs("Gate","Y18_Gate",g,"X",.196)

u,v=fixture("Pedestal")
top_z=u.z+v.z/2
box("Pedestal","Y18_Pedestal_Core",(u.x,u.y,u.z-.047),(v.x-.015,v.y-.015,v.z-.086),"CourtCast",.021)
box("Pedestal","Y18_Pedestal_Upper",(u.x,u.y,top_z-.066),(v.x,v.y,.132),"Graphite",.012)
box("Pedestal","Y18_Pedestal_Riser",(u.x-v.x/2+.016,u.y,.643),(.053,v.y-.065,1.268),"ShedCast",.012)
rim=[]
for side in (-1,1):
    for sign in (-1,1):
        x=u.x+side*.655
        y=u.y+sign*.971
        rim.append(((x-side*.095,y,top_z+.001),(.160,.024,.003),"ExitInlay"))
        rim.append(((x,y-sign*.096,top_z+.0016),(.026,.165,.003),"ExitInlay"))
box_mesh("Pedestal","Y18_Pedestal_InsetCorners",rim,.001)


def world_at(group,local):
    return anchors[group]+Vector(local)


def camera(key,group,start,aim,lens):
    data=bpy.data.cameras.new(key)
    cam=bpy.data.objects.new(key,data)
    preview.objects.link(cam)
    cam.location=world_at(group,start)
    cam.rotation_euler=(world_at(group,aim)-cam.location).to_track_quat("-Z","Y").to_euler()
    data.lens=lens
    data.clip_end=90
    return cam


shots=[
    ("01_Shed",camera("01 / Shed, the first impossible doorway","Shed",(-.25,-5.14,1.65),(0,-1.12,1.92),22),"yard","shed"),
    ("02_Approach",camera("02 / Hall, approach the hollow column","Hall",(-2.07,-9.05,1.65),(5.99,-5.36,2.39),29),"hall","pillar"),
    ("03_Pillar",camera("03 / Pillar, courtyard through the membrane","Hall",(3.85,-6.29,1.65),(6,-5.94,1.50),25),"hall","pillar"),
    ("04_Return",camera("04 / Past the end of wall, recognize the shed","Courtyard",(7.09,-4.03,1.65),(1.13,-.28,1.66),23),"yard","shed"),
    ("05_Gate",camera("05 / Courtyard gate, hall seen the other way","Courtyard",(7.48,6.16,1.65),(5.29,5.94,1.50),24),"yard","gate"),
    ("06_Exit",camera("06 / Crate step and yard exit","Courtyard",(6.21,4.32,1.65),(8.19,6.05,1.07),25),"yard",None),
]
all_y=[k for k in groups if k in ("Courtyard","Shed","ShedFrames","Gate","Pedestal")]
all_h=[k for k in groups if k in ("Hall","HallFrames","SouthPortal","Pillar","Dais")]
yard_sun=bpy.data.objects["Y / morning sun"]
yard_sun.rotation_euler=Vector((.54,.79,-.53)).to_track_quat("-Z","Y").to_euler()
yard_sun.data.angle=math.radians(1.8)

# These are preview stand-ins. Keep the crate, goal, and membranes in Unity's owning systems.
def preview_mesh(group,name,c,s,key,bevel=0):
    ob=box(group,name,c,s,key,bevel)
    groups[group].objects.unlink(ob)
    mesh_groups[group].remove(ob)
    preview.objects.link(ob)
    return ob


def crate(key,group,c):
    x,y,z=c
    obs=[preview_mesh(group,key,(x,y,z),(.992,.992,.992),"Navy",.035)]
    bands=[]
    for i in (-1,1):
        bands.append(((x+i*.487,y,z),(.031,.917,.917),"Graphite"))
        bands.append(((x,y+i*.490,z),(.915,.022,.92),"Graphite"))
        bands.append(((x+i*.297,y,z+.496),(.035,.782,.006),"Bronze"))
    extra=box_mesh(group,key+"_Trim",bands,.005)
    groups[group].objects.unlink(extra)
    mesh_groups[group].remove(extra)
    preview.objects.link(extra)
    return obs+[extra]


pos=xyz(layout["objects"][0]["position"])
box_in_hall=crate("Preview / Hall crate","Hall",pos)
box_after_gate=crate("Preview / Yard crate","Courtyard",(u.x-v.x/2-.50,u.y,.50))
exit_plate=preview_mesh("Pedestal","Preview / Exit pad",(u.x,u.y,top_z+.010),(1.31,1.89,.021),"CourtPavingDark",.021)
font=bpy.data.curves.new("Preview / Exit letters","FONT")
font.body="EXIT"
font.align_x="CENTER"
font.align_y="CENTER"
font.size=.324
font.extrude=.002
text=bpy.data.objects.new("Preview / Exit letters",font)
preview.objects.link(text)
text.location=world_at("Pedestal",(u.x,u.y,top_z+.026))
text.rotation_euler.z=math.pi/2
font.materials.append(materials["ExitInlay"])
rear_plug=preview_mesh("Gate","Preview / Sealed Gate back",(g.x-.021,g.y,1.10),(.024,2.197,2.199),"CourtCast",.006)
pillar_plug=preview_mesh("Pillar","Preview / Sealed Pillar back",(p.x+.023,p.y,1.10),(.024,2.197,2.199),"HallStoneDark",.006)
shed_s=standing["SHED_S"]
shed_n=standing["SHED_N"]
shed_plug=preview_mesh("Shed","Preview / Sealed Shed south",(shed_s.x,shed_s.y+.023,1.10),(2.197,.023,2.199),"ShedCast",.006)
shed_plug_n=preview_mesh("Shed","Preview / Sealed Shed north",(shed_n.x,shed_n.y-.023,1.10),(2.197,.023,2.199),"ShedCast",.006)


def build_bvh(keys):
    graph=bpy.context.evaluated_depsgraph_get()
    verts,faces,names=[],[],[]
    for k in keys:
        for ob in mesh_groups[k]:
            ev=ob.evaluated_get(graph)
            mesh=ev.to_mesh()
            start=len(verts)
            verts.extend(ev.matrix_world @ v.co for v in mesh.vertices)
            for f in mesh.polygons:
                faces.append(tuple(start+j for j in f.vertices))
                names.append(ob.name)
            ev.to_mesh_clear()
    return BVHTree.FromPolygons(verts,faces),names


bpy.context.view_layer.update()
court,court_names=build_bvh(all_y)
inner,_=build_bvh(all_h)

def aperture(label,tree,world,direction,throat):
    n=Vector(direction)
    t=n.cross(Vector((0,0,1)))
    for cross in np.linspace(-1.093,1.093,21):
        for height in np.linspace(.009,2.191,21):
            start=world+n*(-throat/2)+t*cross+Vector((0,0,height))
            hit=tree.ray_cast(start,n,throat)[0]
            assert hit is None,(label,cross,height,tuple(hit) if hit else "")
    return {
        "openingM":[2.2,2.2],"raysClear":441,
        "sillUnityWorld":[round(world.x,4),round(world.z,4),round(world.y,4)],
    }


north=Vector((hall["doors"][1]["offset"],-sill.y,0))
probes = {
    "SHED_S":aperture("SHED_S",court,world_at("Shed",shed_s),(0,1,0),.76),
    "SHED_N":aperture("SHED_N",court,world_at("Shed",shed_n),(0,1,0),.76),
    "Socket_HALL_01":aperture("Hall south",inner,world_at("Hall",sill),(0,1,0),.89),
    "Socket_HALL_02":aperture("Hall north",inner,world_at("Hall",north),(0,1,0),.89),
    "PILLAR":aperture("Pillar",inner,world_at("Pillar",p),(1,0,0),.55),
    "GATE":aperture("Gate",court,world_at("Gate",g),(1,0,0),.55),
}


def corridor(tree,socket_world,sign,beyond):
    count=0
    for u in np.linspace(-1.083,1.083,13):
        for v in np.linspace(.026,2.182,11):
            start=socket_world+Vector((sign*.103,u,v))
            hit=tree.ray_cast(start,Vector((sign,0,0)),beyond-.103)[0]
            assert hit is None,(tuple(socket_world),sign,u,v,hit)
            count+=1
    return count


approach={}
for name,tree,point in (("pillar",inner,world_at("Hall",p)),("yardGate",court,world_at("Gate",g))):
    approach[name]={str(side):corridor(tree,point,side,1.598) for side in (-1,1)}
# Test the tread and pedestal tops in metres, with the authored one-metre box and two rise heights.
dais_c,dais_s=fixture("Dais_S")
for tree,origin,center,size,top in ((inner,anchors["Hall"],dais_c,dais_s,.5),(court,anchors["Courtyard"],u,v,1.5)):
    for dx in (-.28,0,.28):
        for dy in (-.26,0,.26):
            start=origin+Vector((center.x+size.x*dx,center.y+size.y*dy,top+.2))
            hit=tree.ray_cast(start,Vector((0,0,-1)),.30)[0]
            assert hit is not None and abs(hit.z-(origin.z+top)) < .025,(center,hit)
lookback=shots[3][1].location
hits=0
for y in (-1.5,-.65,.14,.73,1.50):
    for z in (.45,1.1,1.72,2.75):
        target=Vector((1.793,y,z))
        delta=target-lookback
        hit,_,index,_=court.ray_cast(lookback,delta.normalized(),delta.length+.09)
        hits+=index is not None and court_names[index].startswith("S_")
assert hits>=12,hits
proof={"portals":probes,"sideClearanceRays":approach,"sideClearanceM":1.5,
       "daisTopM":.5,"pedestalTopM":1.5,"boxM":layout["objects"][0]["size"],
       "shedLookbackRays":hits,"shedLookbackTargets":20}
(OUT/"ClearanceQA.json").write_text(json.dumps(proof,indent=2)+"\n")
print("Openings:",len(probes),"with 441 rays each; shed lookback",hits,"/20",flush=True)
SCENE.view_settings.view_transform="AgX"
SCENE.view_settings.exposure=.45
SCENE.render.resolution_x,SCENE.render.resolution_y=1320,825
SCENE.camera=shots[2][1]
SCENE.render.filepath="//Previews/03_Pillar.png"
for m in bpy.data.images:
    if m.name.startswith("T_SH_"):
        m.filepath="//Textures/"+m.name
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/"EachInsideTheOther.blend"),relative_remap=False)
if "--qa" in ARGS or "--export" in ARGS:
    sys.path.insert(0,str(QA))
    import qa_check
    batches={"Room_Y":[o for k in all_y for o in mesh_groups[k]], "Room_HALL":[o for k in all_h for o in mesh_groups[k]]}
    audits={}
    for label,models in batches.items():
        audits[label]=qa_check.run(objects=[o.name for o in models],profile="game",tol=.033)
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
    for name in all_y + all_h:
        anchor=anchors[name]
        room="Room_Y" if name in all_y else "Room_HALL"
        models=mesh_groups[name]
        bpy.ops.object.select_all(action="DESELECT")
        for ob in models:
            ob.location-=anchor
            ob.select_set(True)
        bpy.context.view_layer.update()
        expected={o.name:signature(o) for o in models}
        out=target/f"SM_IO_{name}.fbx"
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
                     "roomAnchorWorld":[anchor.x,anchor.z,anchor.y],"meshCount":len(models),"triangles":triangles,"materialSlots":slots}
        roundtrip[name]={"objects":len(new),"triangles":triangles,"maxBoundsDeltaM":error}
    for data,name in ((roundtrip,"FBXRoundtrip.json"),({
        "levelId":layout["levelId"],"layoutSource":str(LEVEL.relative_to(REPO)),
        "parts":parts,"connections":layout["connections"],"clearances":proof,
        "materialRecipes":{k:v for k,v in palette.items() if any(k in p["materialSlots"] for p in parts.values())},
    },"UnityHandoff.json")):
        (OUT/name).write_text(json.dumps(data,indent=2)+"\n")


if "--render" in ARGS:
    out=OUT/"Previews"
    out.mkdir(exist_ok=True)
    prefs=bpy.context.preferences.addons["cycles"].preferences
    prefs.compute_device_type="METAL"
    prefs.get_devices()
    for device in prefs.devices:
        device.use=device.type=="METAL"
    SCENE.cycles.device="GPU" if any(device.use for device in prefs.devices) else "CPU"
    SCENE.cycles.use_adaptive_sampling=True
    SCENE.cycles.adaptive_threshold=.040
    SCENE.render.use_persistent_data=True
    print("Cycles device",SCENE.cycles.device,flush=True)
    if "--quick" in ARGS:
        SCENE.render.resolution_percentage=54
        SCENE.cycles.samples=10
    else:
        SCENE.cycles.samples=22

    def show(zone,skip=(),box_yard=False):
        for k in all_h+all_y:
            groups[k].hide_render=k not in (all_y if zone=="yard" else all_h)
            for obj in mesh_groups[k]:
                obj.hide_render=any(obj.name.startswith(tag) for tag in skip)
        for ob in preview.objects:
            if ob.type=="LIGHT":
                ob.hide_render=not ob.name.startswith("Y /" if zone=="yard" else "H /")
        for ob in (exit_plate,text,rear_plug,shed_plug,shed_plug_n):
            ob.hide_render=zone!="yard" or any(ob.name.startswith(t) for t in skip)
        pillar_plug.hide_render=zone!="hall" or any(pillar_plug.name.startswith(t) for t in skip)
        for ob in box_in_hall+box_after_gate:
            ob.hide_render=not (ob in (box_after_gate if box_yard else box_in_hall) and zone==("yard" if box_yard else "hall"))

    def render(path):
        SCENE.render.filepath=str(path)
        assert bpy.ops.render.render(write_still=True)=={"FINISHED"}

    def membrane(name,origin,axis,image_path):
        # Pass and outer scene share the camera's orientation; use a linear render through that opening.
        m=bpy.data.materials.new(name)
        m.use_nodes=True
        n,l=m.node_tree.nodes,m.node_tree.links
        n.clear()
        tc=n.new("ShaderNodeTexCoord")
        im=n.new("ShaderNodeTexImage")
        im.image=bpy.data.images.load(str(image_path),check_existing=False)
        im.extension="EXTEND"
        em=n.new("ShaderNodeEmission")
        output=n.new("ShaderNodeOutputMaterial")
        l.new(tc.outputs["Window"],im.inputs["Vector"])
        l.new(im.outputs["Color"],em.inputs[0])
        l.new(em.outputs[0],output.inputs["Surface"])
        across=Vector((0,1,0) if axis=="X" else (1,0,0))
        a=origin-across*1.1
        b=origin+across*1.1
        up=Vector((0,0,2.2))
        mesh=bpy.data.meshes.new(name)
        mesh.from_pydata([a,b,b+up,a+up],[],[(0,1,2,3)])
        mesh.materials.append(m)
        ob=bpy.data.objects.new(name,mesh)
        preview.objects.link(ob)
        ob.visible_shadow=False
        ob.visible_diffuse=False
        return ob,im.image

    p_h=world_at("Hall",p)
    p_y=world_at("Gate",g)
    links={
        "shed":(world_at("Shed",shed_s),world_at("Hall",sill),"hall","Y",("H18_South",)),
        "pillar":(p_h,p_y,"yard","X",("Y18_Gate","Gate_Wall","Preview / Sealed Gate")),
        "gate":(p_y,p_h,"hall","X",("Pillar_","H18_Pillar","Preview / Sealed Pillar")),
    }
    hero=None
    requested=ARGS[ARGS.index("--shot")+1] if "--shot" in ARGS else None
    for name,c,room,link in shots:
        if requested and requested!=name:
            continue
        SCENE.camera=c
        temporary=None
        if link:
            source,dest,other,axis,skip=links[link]
            cp=c.location.copy()
            c.location+=dest-source
            show(other,skip)
            SCENE.render.image_settings.file_format="OPEN_EXR"
            SCENE.render.image_settings.color_depth="32"
            image=out/f".Portal_{name}.exr"
            render(image)
            c.location=cp
            SCENE.render.image_settings.file_format="PNG"
            SCENE.render.image_settings.color_depth="8"
            temporary,raw=membrane("Preview through-view / "+name,source,axis,image)
        show(room,box_yard=name=="06_Exit")
        render(out/(name+".png"))
        if temporary:
            if name=="03_Pillar" and "--quick" not in ARGS:
                raw.pack()
                raw.filepath="//Previews/03_Pillar_ThroughView.exr"
                hero=temporary
                hero.hide_render=True
            else:
                bpy.data.objects.remove(temporary,do_unlink=True)
                bpy.data.images.remove(raw)
            image.unlink()
    if hero:
        show("hall")
        for k in all_y+all_h:
            groups[k].hide_render=False
        hero.hide_render=False
        SCENE.camera=shots[2][1]
        SCENE.render.filepath="//Previews/03_Pillar.png"
        bpy.context.preferences.filepaths.save_version=0
        bpy.ops.wm.save_as_mainfile(filepath=str(OUT/"EachInsideTheOther.blend"),relative_remap=False)

if "--review" in ARGS:
    sys.path.insert(0,str(QA))
    import review_shots
    for key,mode in (("Pillar","wire"),("Gate","material"),("SouthPortal","random")):
        review_shots.run(objects=[obj.name for obj in mesh_groups[key]],out=str(OUT/f"QA_{key}.png"),
                         mode=mode,views=["front","three_quarter"],res=460)
