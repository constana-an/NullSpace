"""雪宿二遍陈设；从工作树根目录 Blender -b --factory-startup --python-exit-code 1 -P 本文件。"""
import bpy
import bmesh
import json
import math
import sys
from pathlib import Path

ROOT = Path.cwd()
INN = ROOT / "Tools/Blender/ch6/inn"
sys.path.insert(0, str(INN))
import ipal

PROPS = INN / "props"
QA = PROPS / "qa/c6_03"
LOGS = ROOT / "Logs/c6-03"
QA.mkdir(parents=True, exist_ok=True)
LOGS.mkdir(parents=True, exist_ok=True)
bpy.context.scene.unit_settings.system = "METRIC"
bpy.context.preferences.filepaths.save_version = 0

def box(x, y, z, w, d, h, color, bevel=.006):
    bpy.ops.mesh.primitive_cube_add(size=1, location=(x, y, z))
    o = bpy.context.object
    o.dimensions = w,d,h
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if bevel:
        m = o.modifiers.new("倒棱", "BEVEL")
        m.width = min(bevel, min(w,d,h)*.2); m.segments = 1
        bpy.ops.object.modifier_apply(modifier=m.name)
    assign(o,color)
    return o

def assign(o,key):
    m = bpy.data.materials.get(key) or bpy.data.materials.new(key)
    m["palette_key"] = key
    m.diffuse_color = (*ipal.linear(key),1)
    o.data.materials.append(m)

def cylinder(x,y,z,r,h,color,segments=12):
    bpy.ops.mesh.primitive_cylinder_add(vertices=segments,radius=r,depth=h,location=(x,y,z))
    assign(bpy.context.object,color)
    return bpy.context.object

def shelf(w=1.3,d=.29,h=1.16,kind=0):
    # No door-sized absolute silhouette, cabinet fronts, covers or regular shoji grids.
    for x in (-w/2+.025,w/2-.025):
        box(x,0,h/2,.05,d,h,"wood")
    for z in (.028,h*.39,h*.69,h-.028):
        box(0,-.004,z,w-.098,d-.016,.052,"wood_l")
    for z in (.115,h*.47,h*.78):
        box(0,d/2-.02,z,w-.10,.03,.12,"wood_m")
    box(-w*.13,0,h*.535,.045,d*.90,h*.29,"wood")
    if kind==0:
        for i in range(7):
            tall=.15 + .014*(i%4)
            box(-w*.33+i*.061,.0,h*.69+.026+tall/2,.055,.142,tall,("indigo","ink","scroll","wood_m")[i%4])
        for x in (w*.22,w*.35): cylinder(x,-.018,h*.39+.026+.064,.064,.128,"ash")
        for x in (-w*.32,-w*.13):
            box(x,-.009,.106,.181,.187,.102,"wood_l")
            box(x,-.027,.169,.195,.20,.028,"wood_m")
    elif kind==1:
        for x in (-w*.29,-w*.12,w*.23):
            cylinder(x,0,h*.39+.110,.077,.167,"ash")
            cylinder(x,0,h*.39+.202,.083,.037,"wood_l")
        for j in range(3):
            box(-w*.26,.0,h*.69+.046+j*.039,.36,.202,.044,("indigo","tatami","indigo")[j])
    else:
        for x in (-w*.34,-w*.03,w*.22):
            box(x,-.011,h*.69+.065,.24,.20,.076,"indigo")
            box(x,-.014,h*.69+.111,.225,.19,.014,"tatami")

def scroll(w=.64,h=1.33,design=0):
    # 一张闭合薄面，图案直接用面色；相邻图形共边而不是叠层。
    n,m=16,23
    verts=[((i/n-.5)*w,y,.035+(h-.07)*j/m)
           for y in (-.023,.018) for j in range(m+1) for i in range(n+1)]
    q=(n+1)*(m+1); faces=[]; keys=[]
    ridges=((6,6,7,8,10,12,10,9,8,8,10,11,9,8,7,6),
            (6,6,7,10,13,11,10,8,8,9,11,12,10,8,7,6))
    profile=ridges[design%2]
    def face(points,k):
        faces.append(points);keys.append(k)
    for j in range(m):
        for i in range(n):
            a=j*(n+1)+i;b=a+1;c=b+n+1;d=a+n+1
            k="indigo"
            if 1<=i<n-1 and 3<=j<m-3:
                if j<=profile[i]-3:k="stone"
                elif j<=profile[i]:k="ink"
                elif (i-11)**2+(j-16)**2<=2:k="brass"
                else:k="scroll"
            face((a,b,c,d),k);face((q+d,q+c,q+b,q+a),"indigo")
    border=[*range(n+1),*((n+1)*j+n for j in range(1,m+1)),
            *((n+1)*m+i for i in range(n-1,-1,-1)),*((n+1)*j for j in range(m-1,0,-1))]
    for a,b in zip(border,border[1:]+border[:1]):face((a,q+a,q+b,b),"indigo")
    mesh=bpy.data.meshes.new("挂轴织面");mesh.from_pydata(verts,[],faces);mesh.update()
    ob=bpy.data.objects.new("挂轴织面",mesh);bpy.context.collection.objects.link(ob)
    palette=list(dict.fromkeys(keys))
    for key in palette:assign(ob,key)
    for f,k in zip(mesh.polygons,keys):f.material_index=palette.index(k)
    for z in (.034,h-.034):
        box(0,.007,z,w+.075,.073,.068,"wood_l")

def rail(w=1.16,tools=False):
    box(0,.02,.58,w,.093,.14,"wood_l")
    for x in (-.37*w,0,.35*w):
        box(x,-.048,.565,.075,.063,.085,"iron")
        box(x,-.082,.538,.054,.038,.084,"wood")
    if tools:
        for i,(x,a) in enumerate(((-.31*w,.11),(.07*w,-.13),(.33*w,.1))):
            o=box(x,-.119,.269,.034,.045,.505,"wood_l")
            o.rotation_euler.y=a
            if i!=1: box(x-.025,-.119,.025,.105,.056,.05,"wood_m")
            else: box(x+.019,-.119,.097,.17,.050,.08,"tatami")
    else:
        for i,x in enumerate((-.24*w,.12*w)):
            box(x,-.084,.253,w*.28,.045,.504,("indigo","tatami")[i])
            box(x,-.108,.108,w*.267,.018,.083,"indigo_l" if i==0 else "wood_l")

def abacus():
    # Rails and beads suggest the counter's job, with no lettering/number labels.
    verts=[(sx*x,sy*y,z) for z in (0,.058) for x,y in ((.225,.101),(.197,.076))
           for sx,sy in ((-1,-1),(1,-1),(1,1),(-1,1))]
    faces=[]
    for i in range(4):
        j=(i+1)%4
        faces += [(i,j,8+j,8+i),(4+j,4+i,12+i,12+j),
                  (j,i,4+i,4+j),(8+i,8+j,12+j,12+i)]
    m=bpy.data.meshes.new("算盘木框");m.from_pydata(verts,[],faces);m.update()
    o=bpy.data.objects.new("算盘木框",m);bpy.context.collection.objects.link(o);assign(o,"wood_m")
    box(0,.020,.027,.407,.021,.051,"wood_l")
    for i in range(10):
        x=(i-4.5)*.036
        box(x,0,.031,.008,.166,.009,"iron",.001)
        for y in ((-.064,-.031,.061) if i%3 else (-.059,-.015,.066)):
            ob=cylinder(x,y,.031,.012,.015,"tatami" if i%3 else "wood_l",8)
            ob.rotation_euler.y=math.pi/2

def ledge():
    box(0,0,.057,1.37,.29,.072,"wood_l")
    for x in (-.48,.48):
        box(x,.062,.019,.055,.127,.038,"wood")
    cylinder(-.34,-.01,.169,.087,.158,"indigo")
    cylinder(-.34,-.01,.255,.051,.037,"ash")
    cylinder(.39,-.035,.131,.081,.082,"stone_l")
    cylinder(.39,-.035,.176,.085,.022,"wood_l")
    for i in range(3):
        ob=box(.033,.018,.101+i*.015,.21,.12,.020,("tatami","indigo","scroll")[i])
        ob.rotation_euler.z=.10*(i-1)

def wainscot():
    # One continuous strip fitted to the segment; seams are inset colour breaks.
    box(0,.016,.323,4.16,.052,.646,"wood_m",.004)
    for i in range(21):
        box((i-10)*.196,-.014,.332,.188,.025,.602,("work_oak","work_oak_alt")[i%2],.002)
    box(0,-.012,.658,4.17,.082,.044,"wood_l")

MODELS = {
    "Pass2_ReceptionStock":lambda:shelf(1.58,.285,1.32,0),
    "Pass2_ServiceStock":lambda:shelf(1.11,.265,1.22,1),
    "Pass2_LinenStock":lambda:shelf(1.23,.28,1.04,2),
    "Pass2_WinterHanging":lambda:scroll(.65,1.25,0),
    "Pass2_RidgeHanging":lambda:scroll(.78,1.40,2),
    "Pass2_NarrowHanging":lambda:scroll(.29,1.00,1),
    "Pass2_ToolRail":lambda:rail(1.15,True),
    "Pass2_ClothRail":lambda:rail(1.06,False),
    "Pass2_CounterAbacus":abacus,
    "Pass2_GuestLedge":ledge,
    "Pass2_GuestWainscot":wainscot,
}

def export(name, recipe):
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    recipe()
    for o in list(bpy.context.scene.objects):
        o.select_set(True)
        bpy.context.view_layer.objects.active=o
    bpy.ops.object.join()
    o=bpy.context.object; o.name=name
    bpy.context.scene.cursor.location=(0,0,0)
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    bm=bmesh.new();bm.from_mesh(o.data)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bmesh.ops.triangulate(bm,faces=list(bm.faces),quad_method="BEAUTY",ngon_method="BEAUTY")
    bm.to_mesh(o.data);bm.free()
    uv=o.data.uv_layers.active or o.data.uv_layers.new(name="AssetUV")
    n=math.ceil(math.sqrt(len(o.data.polygons)))
    for i,f in enumerate(o.data.polygons):
        for j,k in enumerate(f.loop_indices):
            a,b=((.13,.13),(.87,.13),(.13,.87))[j]
            uv.data[k].uv=((i%n+a)/n,(i//n+b)/n)
    bpy.ops.wm.save_as_mainfile(filepath=str(PROPS/f"{name}.blend"),compress=True)
    bpy.ops.export_scene.fbx(filepath=str(QA/f"{name}.fbx"),use_selection=True,add_leaf_bones=False)
    xyz=[tuple(v.co) for v in o.data.vertices]
    return {"triangles":len(o.data.polygons),"min":[min(v[i] for v in xyz) for i in range(3)],
            "max":[max(v[i] for v in xyz) for i in range(3)]}

# Unity room-local (East, height, North); positive yaw maps front toward room centre on east walls.
PLACEMENTS = {
    "Room_HALL": [
        ("ReceptionStock",-.75,.97,3.83,0),("CounterAbacus",-1.02,.86,3.24,-8),
        ("RidgeHanging",.64,.93,3.91,0),("WinterHanging",1.5,.87,-3.89,180),
        ("WinterHanging",-4.88,.93,2.51,-90),("ClothRail",4.83,1.20,2.48,90),
    ],
    "Room_LANE": [
        ("ToolRail",-3.43,1.28,2.83,0),("ClothRail",.24,1.29,-2.82,180),
        ("ServiceStock",1.65,.87,-2.82,180),("WinterHanging",-6.86,.96,2.23,-90),
    ],
    "Room_UP": [
        ("LinenStock",3.18,1.07,2.83,0),("WinterHanging",-3.37,.82,-2.88,180),
        ("WinterHanging",-4.88,.89,2.13,-90),("ClothRail",4.83,1.31,-2.20,90),
    ],
    "Room_BATHG": [
        ("LinenStock",-1.02,1.16,3.82,0),("WinterHanging",-4.87,.87,2.68,-90),
        ("ClothRail",4.28,1.27,-3.86,180),("NarrowHanging",4.87,.99,-3.79,90),
    ],
    "Room_SVC": [
        ("ServiceStock",-1.82,.91,-3.46,-90),("ToolRail",1.82,1.38,-.96,90),
        ("ClothRail",1.83,1.28,5.27,90),
    ],
    "Room_GUESTC": [
        ("GuestWainscot",1.90,.03,3.946,0),("RidgeHanging",1.24,.87,3.89,0),
        ("GuestLedge",2.91,.60,3.81,0),
    ],
}

def vec(values):
    return dict(zip("xyz", values))

def bounds(shape,x,y,z,yaw):
    ang=math.radians(yaw); pts=[]
    for a in (shape["min"][0],shape["max"][0]):
        for b in (shape["min"][1],shape["max"][1]):
            for c in (shape["min"][2],shape["max"][2]):
                pts.append((x+a*math.cos(ang)+b*math.sin(ang),y+c,z-a*math.sin(ang)+b*math.cos(ang)))
    return [[round(f(p[i] for p in pts),5) for i in range(3)] for f in (min,max)]

def update(stats):
    dressing=ROOT/"Assets/_Project/Data/Styles/SnowInnDressing.json"
    proposal=INN/"briefs/c6_02_collision.json"
    # Read both prior lists from this branch's original commit, making regeneration idempotent.
    import subprocess
    def original(p):
        return json.loads(subprocess.check_output(["git","show",f"b223f58c:{p.relative_to(ROOT)}"]))
    data=json.loads(dressing.read_text())
    rooms=data["levels"]["Level_C6_SnowInn"]
    cols=original(proposal)
    cols["status"]="proposal_only_updates_not_installed"
    cols["notes"]="既有 C6-02 盒逐个保留；以下新增盒待 lead 合并；本分支不改当前关卡碰撞。"
    level=json.loads((ROOT/"Assets/_Project/Data/Levels/Level_C6_SnowInn.json").read_text())
    dims={r["roomId"]:(r["size"]["x"]/2,r["size"]["z"]/2) for r in level["rooms"]}
    all_bounds={}
    for room,rows in PLACEMENTS.items():
        keep=[p for p in rooms[room]["props"] if not p["id"].startswith("Pass2_") and
              not (room=="Room_GUESTC" and p["id"].startswith("Guest_NorthWainscot"))]
        bb=[]
        for name,x,y,z,yaw in rows:
            name="Pass2_"+name
            lo,hi=bounds(stats[name],x,y,z,yaw)
            w,d=dims[room]
            assert -w-.001<=lo[0]<=hi[0]<=w+.001 and -d-.001<=lo[2]<=hi[2]<=d+.001,(room,name,lo,hi)
            key=f"{name}_{len(bb)+1:02}"
            keep.append(dict(id=key,source=f"props/{name}.blend",position=vec((x,y,z)),yaw=yaw))
            dx,dy,dz=[b-a for a,b in zip(lo,hi)]
            bb.append(dict(id=key,triangles=stats[name]["triangles"],min=lo,max=hi))
            # Wall-attached works ≤ .18 m projection never take walk space. Add proxies for deeper reachable shelves.
            if dx*dz>.16 and min(dx,dz)>.18 and lo[1]<1.4:
                cols["rooms"][room].append(dict(id="Dressing_"+key,type="Block",
                    center=vec(round((a+b)/2,3) for a,b in zip(lo,hi)),size=vec(round(n,3) for n in (dx,dy,dz))))
        if room == "Room_BATHG":
            # 挂衣钩移到新架右边，避免和开格架叠合。旧碰撞提案没有这一挂件。
            next(p for p in keep if p["id"]=="Bathg_PegRail")["position"]["x"] = .48
        rooms[room]["props"]=keep
        all_bounds[room]=bb
    for p,result in ((dressing,data),(proposal,cols),(LOGS/"asset_stats.json",stats),(LOGS/"placement_bounds.json",all_bounds)):
        p.write_text(json.dumps(result,ensure_ascii=False,indent=2)+"\n")

if __name__=="__main__":
    stats={name:export(name,recipe) for name,recipe in MODELS.items()}
    assert all(0<v["triangles"]<=3000 for v in stats.values()),stats
    update(stats)
    print("C6-03 陈设统计",json.dumps(stats,ensure_ascii=False))
