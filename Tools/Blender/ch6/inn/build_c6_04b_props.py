"""C6-04b：生成本轮新增陈设、房间选项和仅供审批的碰撞盒。"""
from pathlib import Path
import hashlib
import json
import math
import re
import sys

import bpy
from mathutils import Matrix, Vector

INN = Path(__file__).resolve().parent
ROOT = INN.parents[3]
sys.path.insert(0, str(INN))
from build_b1_props import box, cyl, finish, lathe, torus
from build_c6_04_props import garden, rail, wall_crest, relief
import ipal


def reed_bales():
    for i,(x,y,z,r,w,a) in enumerate(((-.36,0,.205,.205,.67,.06),(.40,-.09,.184,.184,.68,-.10),
                                     (-.25,.04,.563,.163,.58,-.12),(.28,.01,.510,.14,.60,.06))):
        cyl(x,y,z,r,w,"bamboo" if i%2 else "work_oak",14,axis="X",cap="ash_l")
        for sx in (-.24,.24):
            cyl(x+sx,y,z,r+.008,.030,"wood_m",14,axis="X")
        for n in (0,1):
            torus(x+w/2+.003,y,z,r*(.38+n*.27),.006,"wood_l",14,4,rx=math.pi/2,rz=math.pi/2)


def tall_coat():
    box(0,-.025,2.00,1.66,.072,.115,"wood",.010)
    for x in (-.64,.03,.60):
        cyl(x,-.071,1.995,.04,.075,"wood_l",10,axis="Y")
    # 三片封闭编草梯形，拼出整片衣身；叶片向外搭而不是互盖同一平面。
    for j,(w0,w1,base,top,front) in enumerate(((.42,.58,1.58,1.98,-.13),
                                               (.54,.70,1.32,1.63,-.176),
                                               (.65,.81,1.08,1.38,-.224))):
        x=-.34
        verts=[(x+q*w/2,y,z) for w,z in ((w0,top),(w1,base))
               for q,y in ((-1,front+.09),(-1,front),(1,front),(1,front+.09))]
        mesh=bpy.data.meshes.new("编草衣身")
        mesh.from_pydata(verts,[],[(0,1,2,3),(4,7,6,5),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)])
        ob=bpy.data.objects.new("Straw coat panel",mesh)
        bpy.context.collection.objects.link(ob)
        from build_b1_props import assign
        assign(ob,"bamboo" if j%2==0 else "work_oak")
        for i in range(5+j):
            xx=x+(i-(4+j)/2)*w1/(5+j)
            box(xx,front-.013-(i%2)*.004,base+.12,.044,.032,.27,"wood_l" if i%4==1 else "bamboo",
                .005,ry=(xx-x)*.25,rx=-.10-i*.02)
    # 斗笠以钩连接支架，不加正交格子。
    box(.54,-.069,1.876,.085,.10,.24,"wood_m",.011,rx=.06)
    cyl(.54,-.123,1.77,.296,.105,"work_oak",16,axis="Y",r2=.162)
    cyl(.54,-.173,1.77,.102,.033,"wood_m",12,axis="Y")


def narrow_bins():
    for i,(x,y,z,w,d,h,k) in enumerate(((-.15,.03,.22,1.20,.63,.44,"wood_m"),
                                      (-.22,.041,.579,.91,.52,.28,"wood"),
                                      (.26,.066,.845,.73,.43,.25,"wood_l"))):
        box(x,y,z,w,d,h,k,.026,rz=(i-1)*.04)
        box(x,y,z+h/2-.009,w+.025,d+.029,.059,"work_oak",.015)
        for j in (-1,1):
            box(x+j*w*.33,y-d/2-.01,z,.039,.037,h*.82,"wood_l",.006)
        box(x,y-d/2-.01,z+.04,.16,.026,.037,"iron",.006)


def tall_snow_gear():
    box(0,-.042,2.12,1.44,.083,.1,"wood",.011)
    for x in (-.49,-.17,.68):
        box(x,-.079,2.03,.09,.12,.22,"wood_m",.008)
    for j,(x,h,a) in enumerate(((-.48,1.56,-.105),(-.16,1.42,.085))):
        box(x,-.117,.26+h/2,.112,.055,h,"wood_l" if j else "bamboo",.016,ry=a)
        box(x-.065,-.134,.387,.16,.102,.119,"iron",.013,ry=a)
        box(x+.07,-.097,1.98,.074,.101,.30,"wood_m",.011,rx=.045)
    for i in range(3):
        torus(.46+i*.038,-.125-i*.025,1.60+i*.045,.223-i*.015,.022,"work_oak" if i==0 else "bamboo",
              16,4,rx=math.pi/2)
    box(.48,-.147,1.833,.125,.076,.06,"wood",.010)


def sacks():
    for i,(x,y,z,k,r,h) in enumerate(((-.30,.02,0,"bamboo",.27,.53),(.34,.065,0,"work_oak",.24,.42),
                        (-.13,.096,.407,"work_oak",.22,.48))):
        lathe(x,y,z,[(.78*r,0),(r,.12*h),(1.04*r,.51*h),(.78*r,.85*h),(.32*r,.93*h),
                      (.34*r,h)],k,14,cap_top=k).rotation_euler.z=.21+i*.23
        cyl(x,y,z+h*.912,.37*r,.022,"wood_m",10).rotation_euler.x=.06+i*.04
        box(x+.044,y-.009,z+h*.96,.138,.044,.039,"wood_l",.007,rz=.28+i*.23,rx=.11)


MODELS = dict(ReedBales=reed_bales, CoatRack=tall_coat, NarrowBins=narrow_bins, SnowGear=tall_snow_gear,
              Sacks=sacks, FlipCrest=wall_crest, PondGarden=garden, PondRail=rail)


def v(x,y,z):
    return dict(x=round(x,4), y=round(y,4), z=round(z,4))


def p(model, key, x,y,z,yaw=0):
    return dict(id=key, source=f"props/C604_{model}.blend", position=v(x,y,z), yaw=yaw)


def export(model):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    MODELS[model]()
    ob = finish(f"C604_{model}")
    assert len(bpy.data.objects)==1 and all(ipal.emit(m["palette_key"])==0 for m in ob.data.materials)
    assert 0 < len(ob.data.polygons) <= 3000
    bpy.ops.wm.save_as_mainfile(filepath=str(INN / f"props/C604_{model}.blend"))
    bpy.ops.export_scene.fbx(filepath=str(QA / f"C604_{model}.fbx"), use_selection=True,
                            apply_unit_scale=True, mesh_smooth_type="FACE", add_leaf_bones=False)
    return len(ob.data.polygons), [Vector(c) for c in ob.bound_box]


def update_rooms(text, updates):
    # 按括号匹配，只替换本轮已有段；不重排、不重写其他任一段。
    decoder = json.JSONDecoder()
    for key,val in updates.items():
        match = re.search(r'^      "'+key+r'": ', text, re.M)
        repl = json.dumps(val, ensure_ascii=False, indent=2).replace("\n","\n      ")
        if match:
            i=match.end()
            _, n=decoder.raw_decode(text[i:])
            text=text[:i]+repl+text[i+n:]
        else:
            pattern='    "Level_C6_SnowInn": {\n'
            assert text.count(pattern)==1
            text=text.replace(pattern,pattern+'      "'+key+'": '+repl+',\n',1)
    return text


if __name__ == "__main__":
    QA=INN/"props/qa/c6_04b"
    QA.mkdir(parents=True, exist_ok=True)
    LOGS=ROOT/"Logs/c6-04b"
    LOGS.mkdir(parents=True, exist_ok=True)
    repair = "--repair-shed" in sys.argv or "--repair-coat" in sys.argv
    names = ("CoatRack",) if "--repair-coat" in sys.argv else ("CoatRack","SnowGear","Sacks") if repair else MODELS
    stats={model:export(model) for model in names}
    digest=hashlib.sha256((INN/"compile_inn_room_options.py").read_bytes().replace(b"\r\n",b"\n")).hexdigest()
    path=ROOT/"Assets/_Project/Data/Styles/SnowInnDressing.json"
    before=path.read_text()
    old=json.loads(before)["levels"]["Level_C6_SnowInn"]
    shed_ids = {"WestRainGear", "EastSnowGear", "EastLongBins", "WestGrainSacks", "SouthReedBales"}
    original_shed = [item for item in old["Room_SHED"]["props"] if item["id"] not in shed_ids]
    for item in original_shed:
        if item["id"] in {"ShedRack", "ShedStock"}:
            item["position"]["z"] = -2.77
    updates = {
        "Room_SHED": dict(old["Room_SHED"],props=original_shed+[
            p("CoatRack","WestRainGear",-2.947,0,1.38,270),
            p("SnowGear","EastSnowGear",2.952,0,.89,90),
            p("NarrowBins","EastLongBins",2.43,0,-1.48,90),
            p("Sacks","WestGrainSacks",-2.41,0,-.22,270),
            p("ReedBales","SouthReedBales",1.89,0,-2.44,180),
        ]),
        "Room_SIDE": dict(old["Room_SIDE"],courtyardWindows="darkGlazing",compilerOptionsDigest=digest),
        "Room_FLIP": dict(source="C6-04b",windowShoji=False,axisWallPanels=False,lampPanels=False,
            compilerOptionsDigest=digest,props=[
                p("FlipCrest","NorthEastCrest",2.37,5.40,3.973),p("FlipCrest","NorthWestCrest",-2.37,5.40,3.973),
                p("FlipCrest","SouthWestCrest",-2.10,4.80,-3.969,180),
                p("FlipCrest","EastCrest",3.971,5.80,1.54,90),
                p("FlipCrest","WestCrest",-3.971,5.80,-1.54,270),
            ]),
        "Room_POND": dict(source="C6-04b",windowShoji=False,openSky=True,
            ownedSurfaces="artPartsBasinWallsGallery",compilerOptionsDigest=digest,props=[
                p("PondGarden","NorthGarden",-5.82,.90,6.31),
                p("PondRail","NorthRail",-5.82,.90,6.81),
                p("PondGarden","SouthGarden",6.02,.90,-6.32,180),
                p("PondRail","SouthRail",6.12,.90,-6.80,180),
            ]),
    }
    proposal=INN/"briefs/c6_04_collision.json"
    collision=json.loads(proposal.read_text())
    for r,key in (("Room_SHED","EastLongBins"),("Room_SHED","WestGrainSacks"),("Room_SHED","SouthReedBales"),
                  ("Room_POND","NorthGarden"),("Room_POND","SouthGarden"),("Room_POND","NorthRail"),("Room_POND","SouthRail")):
        collision["rooms"][r]=[f for f in collision["rooms"].get(r,[]) if f["id"]!=f"Dressing_C604_{r[5:]}_{key}"]
    for f in collision["rooms"]["Room_SHED"]:
        if f["id"]=="Dressing_C604_SHED_ShedRack":
            f["center"]["z"] = -2.7671
    initial = json.loads((LOGS/"placement.json").read_text()) if repair else {}
    prior = {r["id"]: r for rows in initial.values() for r in rows}
    audit={}
    for room,opts in updates.items():
        for item in opts.get("props",[]):
            name=item["source"].split("C604_")[1][:-6]
            if name in stats:
                n,bb=stats[name]
                mat=Matrix.Rotation(-math.radians(item["yaw"]),3,"Z")
                points=[mat@c for c in bb]
                pos=[item["position"][k] for k in "xyz"]
                lo=[pos[i]+min(t[k] for t in points) for i,k in enumerate((0,2,1))]
                hi=[pos[i]+max(t[k] for t in points) for i,k in enumerate((0,2,1))]
                row=dict(id=item["id"],triangles=n,min=v(*lo),max=v(*hi))
            elif item["id"] in prior:
                row=prior[item["id"]]
                lo,hi=([row[edge][k] for k in "xyz"] for edge in ("min","max"))
            else:
                continue
            audit.setdefault(room,[]).append(row)
            if room=="Room_FLIP":
                # 轴为 X；北墙当地板时保留 x=0 的贯穿冰带，其他落点也远离模型。
                inward=[4-max(abs(lo[k]),abs(hi[k]))+(hi[k]-lo[k]) for k in (0,2)
                        if max(abs(lo[k]),abs(hi[k]))>=3.90]
                assert inward and min(inward)<.30, row
                assert (lo[0]>.60 or hi[0]<-.60),row
            if room=="Room_SHED":
                x=max(lo[0],min(0,hi[0])); z=max(lo[2],min(-1.5,hi[2]))
                assert x*x+(z+1.5)**2>=1, row
                assert hi[0]<=-1.5 or lo[0]>=1.5 or hi[2]<=1.5,row
            if item["id"] in {"EastLongBins","WestGrainSacks","SouthReedBales","NorthGarden","SouthGarden","NorthRail","SouthRail"}:
                collision["rooms"][room].append(dict(id=f"Dressing_C604_{room[5:]}_{item['id']}",type="Block",
                    center=v(*[(a+b)/2 for a,b in zip(lo,hi)]),size=v(*[b-a for a,b in zip(lo,hi)])))
    result=update_rooms(before,updates)
    new=json.loads(result)["levels"]["Level_C6_SnowInn"]
    assert all(new[k]==value for k,value in old.items() if k not in updates)
    assert all(new[k]==value for k,value in updates.items())
    path.write_text(result)
    proposal.write_text(json.dumps(collision,ensure_ascii=False,indent=2)+"\n")
    (LOGS/"placement.json").write_text(json.dumps(audit,ensure_ascii=False,indent=2)+"\n")
