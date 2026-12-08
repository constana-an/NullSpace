"""C6-04 雪宿陈设：在 worktree 根目录用 Blender 后台执行。本脚本只写本批模型、配置段和碰撞提案。"""
import json
import math
from pathlib import Path

import bpy
from mathutils import Matrix, Vector

ROOT = Path.cwd()
INN = ROOT / "Tools/Blender/ch6/inn"
import sys
sys.path.insert(0, str(INN))
from build_b1_props import box, cyl, lathe, torus, finish
import ipal

QA = INN / "props/qa/c6_04"
LOGS = ROOT / "Logs/c6-04"
QA.mkdir(parents=True, exist_ok=True)
LOGS.mkdir(parents=True, exist_ok=True)


def rack():
    # 开放收纳架，没有柜门；竖柱、层板、端头小销用三种木色。
    for x in (-.985, .985):
        for y in (-.185,.165):
            box(x,y,.955,.082,.105,1.91,"wood",.011)
    for i,z in enumerate((.18,.69,1.18,1.69)):
        box(0,.010+i*.006,z,2.13-i*.022,.47-i*.009,.088,"wood_l",.013)
    for x in (-.984,.984):
        for z in (.68,1.17,1.68):
            cyl(x,-.238,z,.024,.030,"iron",10,axis="Y")


def rolled(x,y,z,r,length,key):
    cyl(x,y,z,r,length,key,12,axis="X",cap="ash_l")
    for xx in (x-length*.29,x+length*.27):
        cyl(xx,y,z,r+.008,.034,"ink",12,axis="X")
    for xx in (x-length/2-.004,x+length/2+.004):
        for weight in (.33,.66):
            torus(xx,y,z,r*weight,.006,key,major=12,minor=4,rx=math.pi/2,rz=math.pi/2)


def tool_rail():
    box(0,.015,1.88,1.22,.095,.11,"wood_m",.012)
    for x in (-.40,.03,.40):
        cyl(x,-.067,1.882,.036,.09,"wood_l",10,axis="Y")
    box(-.39,-.09,1.27,.047,.045,1.23,"wood_l",.007,ry=.075)
    box(-.437,-.093,.72,.23,.075,.31,"bamboo",.022,ry=.08)
    for x in (-.51,-.46,-.41,-.36):
        box(x,-.136,.727,.018,.013,.24,"wood_l",.004,ry=.08)
    cyl(.01,-.10,1.48,.011,.65,"wood_l",8)
    for i in range(7):
        box(.01+(i-3)*.032,-.102,1.11,.031,.075,.27,"bamboo" if i%2 else "wood_l",.01,ry=(i-3)*.10)
    torus(.40,-.09,1.64,.16,.026,"wood_l",16,5,rx=math.pi/2)
    torus(.40,-.085,1.61,.115,.019,"bamboo",16,5,rx=math.pi/2)


def rack_stock():
    rolled(-.49,-.015,.304,.085,.72,"bamboo")
    rolled(.54,-.01,.303,.082,.60,"indigo")
    rolled(.20,-.012,.819,.081,.96,"work_oak")
    rolled(.19,.047,.974,.075,.75,"work_oak")
    for x in (-.57,.55):
        lathe(x,.02,1.226,[(.126,0),(.15,.07),(.154,.187),(.121,.244),(.106,.249)],"bamboo",12,cap_top="wood")
        cyl(x,.02,1.486,.119,.026,"wood_l",12)


def futon():
    for i,(w,d,h,key) in enumerate(((1.02,.45,.109,"indigo"),(.94,.415,.102,"indigo_l"),(.88,.373,.086,"scroll"))):
        box((i-1)*.034,.012-i*.016,.058+i*.094,w,d,h,key,.037,rz=(i-1)*.018)
        box(.04,-d/2+.002,.058+i*.094,w*.76,.020,.014,"wood_l" if i==2 else "navy",.004)


def hamper():
    for x,y,s in ((-.22,.025,1),(.22,-.01,.78)):
        lathe(x,y,0,[(.186*s,0),(.215*s,.055),(.23*s,.22),(.219*s,.39),(.207*s,.425)],"bamboo",16,cap_top="wood_m")
        for z in (.093,.15,.23,.335,.413):
            cyl(x,y,z*s,(.217+.01*math.sin(z*7))*s,.014*s,"wood_l",16)
        cyl(x,y,.438*s,.214*s,.028*s,"work_oak",16)
        box(x,y,.473*s,.14*s,.04,.03,"wood",.005)


def quiet_rail():
    # 单根实木托条 + 不规则枯枝壁饰；没有四方框、格子、图形文字。
    box(0,.012,1.43,1.52,.105,.061,"wood",.01)
    for x in (-.58,.58):
        box(x,-.05,1.383,.066,.13,.061,"wood_m",.009)
    box(-.06,-.12,1.73,.043,.042,.62,"bark",.008,ry=-.42)
    for x,z,s,a in ((.065,1.77,.42,.64),(-.19,1.88,.34,-.72),(-.17,1.98,.24,.35)):
        box(x,-.12,z,.036,.032,s,"wood_l",.008,ry=a)


def relief():
    # 弧形木雕，背面贴墙。单件高 0.64 m，最高点由摆位控制。
    for i,(x,z,a,s) in enumerate(((-.44,.2,.5,.30),(-.29,.32,.87,.37),(-.05,.43,1.1,.41),(.22,.38,1.5,.38),(.44,.28,1.85,.27))):
        box(x,-.035,z,.105,.095,s,"wood_l" if i in (1,3) else "wood_m",.02,ry=a)


def quiet_bench():
    for x in (-.54,.52):
        box(x,0,.14,.12,.44,.28,"wood_m",.017)
    box(0,0,.326,1.44,.47,.106,"wood_l",.02)
    box(0,.115,.16,1.01,.072,.056,"wood",.008)


def ceramic():
    lathe(0,0,0,[(.09,0),(.13,.025),(.17,.103),(.155,.19),(.094,.25),(.068,.30),(.074,.317)],"stone_l",14,cap_top="ink")
    for x,z,a,l in ((.03,.40,.24,.26),(-.05,.43,-.42,.29),(-.088,.50,-.71,.15)):
        box(x,0,z,.016,.015,l,"wood_l",.003,ry=a)


def wall_crest():
    # 单条对称浅雕，翻转时是同一种读法；总厚不到 11 cm。
    box(0,-.03,0,2.40,.075,.11,"wood_m",.012)
    for x in (-.83,-.52,0,.52,.83):
        cyl(x,-.073,0,.090 if x else .145,.043,"iron" if x else "wood_l",12,axis="Y")
        cyl(x,-.098,0,.04,.018,"wood_l",10,axis="Y")


def garden():
    for i,(x,y,w,d,h) in enumerate(((-.36,0,.80,.61,.44),(.24,.060,.52,.48,.315),(.63,.01,.51,.43,.375))):
        box(x,y,h*.42,w,d,h*.84,"stone" if i%2 else "bath_stone",.11,rz=(i-1)*.135)
        box(x-.055,y-.034,h*.86,w*.91,d*.86,.126,"snow_shade",.058,rz=(i-1)*.18)
    for i,(x,y,h) in enumerate(((-.40,.10,1.66),(.23,.13,1.14),(.42,.05,1.43))):
        box(x,y,.30+(h-.30)/2,.034,.040,h-.30,"bamboo",.006,ry=(i-1)*.15)
        for j in range(4):
            for sign in (-1,1):
                box(x+(.55+(h-.60)*j/3-(.30+(h-.30)/2))*math.tan((i-1)*.15)+sign*.09,y-.015,.55+(h-.60)*j/3,.075,.038,.34,
                    "needle" if (i+j)%2 else "bamboo",.012,ry=sign*(1.03-j*.12),rz=sign*.31)


def rail():
    for x in (-.91,0,.91):
        box(x,0,.47,.138,.22,.94,"wood_m",.013)
        box(x,0,.965,.193,.27,.07,"wood_l",.013)
    for z in (.29,.70):
        box(0,0,z,2.0,.099,.092,"wood_l",.012)
    for x in (-.69,-.46,-.23,.23,.46,.69):
        box(x,-.021,.47,.056,.071,.403,"bamboo",.006)


MODELS = dict(ShedRack=rack, ShedStock=rack_stock, ToolRail=tool_rail, Hamper=hamper,
              Futon=futon, QuietRail=quiet_rail, Relief=relief, QuietBench=quiet_bench, Ceramic=ceramic,
              FlipCrest=wall_crest, PondGarden=garden, PondRail=rail)


def v(x,y,z):
    return dict(x=round(x,4), y=round(y,4), z=round(z,4))


def p(name, x,y,z,yaw=0, *, label=None, collider=False):
    return dict(id=label or name,position=v(x,y,z),yaw=yaw,source=f"props/C604_{name}.blend"), collider


ROOMS = {
    "SHED": ("service_gallery",[
        p("ShedRack",.12,0,-2.68,180,collider=True),p("ShedStock",.12,0,-2.68,180),
        p("Hamper",-1.78,0,-2.37,180,collider=True),p("ToolRail",-.90,0,-2.951,180,label="SouthTools"),
        p("ToolRail",2.958,0,-1.28,90,label="EastTools"),p("ToolRail",-2.958,0,-.45,270,label="WestTools"),
        p("Relief",-2.18,1.62,2.947,label="EntranceCarving"),
    ]),
    "NOMON": ("service_gallery",[
        p("QuietRail",2.946,0,.55,90,label="EastQuietRail"),p("QuietBench",2.615,0,-.62,90,collider=True),
        p("Ceramic",2.58,.382,-.90,90),p("Relief",2.93,1.66,-1.52,90,label="EastCarving"),
        p("Relief",-.58,1.63,2.948,label="NorthCarving"),p("QuietRail",.39,0,-2.94,180,label="SouthQuietRail"),
        p("Relief",-2.931,1.71,2.12,270,label="WestCarving"),
    ]),
    "CLOSET": ("ice_gallery",[
        p("ShedRack",1.10,0,2.67),p("Futon",1.16,.23,2.65,label="LowerFuton"),
        p("Futon",1.31,.74,2.66,label="UpperFuton"),p("Hamper",2.34,0,1.60,90),
        p("QuietRail",2.943,0,-.97,90,label="EastQuietRail"),
        p("Relief",-2.934,1.65,.26,270,label="WestWoodTrim"),
        p("Relief",-1.48,1.63,-2.94,180,label="SouthWoodTrim"),
    ]),
    "SIDE": ("",[]),
    # POND / FLIP 的候选不会在编译器预检前放进正式配置。
    "POND": ("bath",[
        p("PondGarden",-5.35,.90,6.37,collider=True,label="NorthGarden"),
        p("PondRail",-5.35,.90,6.88,label="NorthRail"),
        p("PondGarden",6.0,.90,-6.42,180,collider=True,label="SouthGarden"),
        p("PondRail",6.12,.90,-6.88,180,label="SouthRail"),
        p("Relief",-7.94,2.71,3.66,270,label="WestCarving"),
        p("Relief",7.94,2.45,-2.5,90,label="EastCarving"),
    ]),
    "FLIP": ("",[
        p("FlipCrest",-.2,5.55,3.929,0,label="NorthCrest"),
        p("FlipCrest",-.7,4.80,-3.931,180,label="SouthCrest"),
        p("FlipCrest",3.93,5.70,1.83,90,label="EastCrest"),
        p("FlipCrest",-3.93,5.70,-1.78,270,label="WestCrest"),
    ]),
}


def export(name):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    MODELS[name]()
    ob = finish(f"C604_{name}")
    assert len(bpy.data.objects) == 1 and all(ipal.emit(m["palette_key"]) == 0 for m in ob.data.materials)
    assert 0 < len(ob.data.polygons) <= 3000
    bpy.ops.wm.save_as_mainfile(filepath=str(INN / f"props/C604_{name}.blend"))
    bpy.ops.export_scene.fbx(filepath=str(QA / f"C604_{name}.fbx"), use_selection=True,
                             apply_unit_scale=True, mesh_smooth_type="FACE", add_leaf_bones=False)
    return {"triangles":len(ob.data.polygons),"coords":[tuple(c) for c in ob.bound_box]}


def update(rooms):
    path = ROOT / "Assets/_Project/Data/Styles/SnowInnDressing.json"
    previous = path.read_text()
    rooms_obj = json.loads(previous)["levels"]["Level_C6_SnowInn"]
    for room, (kind, props) in ROOMS.items():
        current = rooms_obj.get("Room_"+room, {})
        assert not current or current.get("source") == "C6-04", (room,current)
    stats = {}
    chosen = sorted({item["source"].split("C604_")[1][:-6] for room in rooms for item,_ in ROOMS[room][1]})
    for name in chosen:
        stats[name] = export(name)
    report = {}
    changes = {}
    collision = {}
    for room in rooms:
        kind, props = ROOMS[room]
        opts = dict(source="C6-04", windowShoji=False)
        if kind:
            opts["kind"] = kind
        if room == "SIDE":
            opts["lanternGeometry"] = False
        if props:
            opts["props"] = [item for item,_ in props]
        # keep props other scripts added to this room (e.g. NOMON's QuietBenchPaperCranes from
        # build_village_finals_props.py); only C6-04's own props/C604_* rows are rewritten here
        kept = [item for item in rooms_obj.get("Room_"+room, {}).get("props", [])
                if not item.get("source", "").startswith("props/C604_")]
        if kept:
            opts["props"] = opts.get("props", []) + kept
        changes["Room_"+room] = opts
        total = 0
        rows = []
        for item,wants_box in props:
            name = item["source"].split("C604_")[1][:-6]
            total += stats[name]["triangles"]
            rot = Matrix.Rotation(-math.radians(item["yaw"]),3,"Z")
            b = [rot @ Vector(c) for c in stats[name]["coords"]]
            q = item["position"]
            cx,cy,cz = (q["x"],q["y"],q["z"])
            mins = [min(c[k] for c in b) for k in (0,2,1)]
            maxs = [max(c[k] for c in b) for k in (0,2,1)]
            size = [a-b for a,b in zip(maxs,mins)]
            coords = [c+(a+b)/2 for c,a,b in zip((cx,cy,cz),maxs,mins)]
            rows.append(dict(id=item["id"],min=v(cx+mins[0],cy+mins[1],cz+mins[2]),max=v(cx+maxs[0],cy+maxs[1],cz+maxs[2]),triangles=stats[name]["triangles"]))
            if wants_box and size[0]>.4 and size[1]>.3 and size[2]>.4:
                collision.setdefault("Room_"+room,[]).append(dict(id=f"Dressing_C604_{room}_{item['id']}",type="Block",
                                                                  center=v(*coords),size=v(*size)))
        assert total<=25000
        report[room] = dict(triangles=total, props=rows)
    for room in ("SHED","NOMON","CLOSET"):
        for row in report.get(room,{}).get("props",[]):
            lo,hi = row["min"],row["max"]
            # 挂件背板允许嵌入灰泥 4 cm，让轮廓不露背面；其余仍以 6 m 房间净尺寸为基准。
            assert lo["x"]>=-3.04 and hi["x"]<=3.04 and lo["z"]>=-3.04 and hi["z"]<=3.04,row
            def overlaps(ax,bx,az,bz):
                return lo["x"]<bx and hi["x"]>ax and lo["z"]<bz and hi["z"]>az
            if room=="SHED":
                assert not overlaps(-1.5,1.5,1.5,3),row
                assert not overlaps(-.65,.65,-2.15,-.85),row
            elif room=="NOMON":
                assert not overlaps(-3,-1.5,-1.5,1.5),row
                assert not overlaps(.65,2.35,-.70,.70) or lo["y"]>1.5,row
            elif room=="CLOSET":
                assert not overlaps(-1.15,1.15,-3,1.9) or lo["y"]>1.5,row
    text = json.dumps(changes,ensure_ascii=False,indent=2)
    # 只插本批房间段；旧段逐字不变。再次执行时先从基线可读段边界替换自己的段。
    obj = json.loads(previous)
    if any(k in rooms_obj for k in changes):
        rooms_obj.update(changes)
        result = json.dumps(obj,ensure_ascii=False,indent=2)+"\n"
    else:
        lines = text.splitlines()[1:-1]
        result = previous.replace('    "Level_C6_SnowInn": {\n', '    "Level_C6_SnowInn": {\n'+"\n".join("    "+line for line in lines)+",\n",1)
    added = json.loads(result)["levels"]["Level_C6_SnowInn"]
    assert all(added[k]==value for k,value in json.loads(previous)["levels"]["Level_C6_SnowInn"].items() if k not in changes)
    assert changes == {k:added[k] for k in changes}
    path.write_text(result)
    (INN/"briefs/c6_04_collision.json").write_text(json.dumps(dict(levelId="Level_C6_SnowInn",status="proposal_only_not_installed",
        coordinates="Unity 房间局部坐标，地板顶面中心，x 东，z 北，单位米",notes="只提议玩家能走到的实体陈设；押入当前无玩家可通行的门，没有提议盒。合入前由 lead 复核。",rooms=collision),ensure_ascii=False,indent=2)+"\n")
    (LOGS/"placement.json").write_text(json.dumps(report,ensure_ascii=False,indent=2)+"\n")


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else []
    if args and args[0]=="--sample-only":
        for name in args[1:]:
            export(name)
    else:
        update(args or ["SHED","NOMON","CLOSET","SIDE"])
