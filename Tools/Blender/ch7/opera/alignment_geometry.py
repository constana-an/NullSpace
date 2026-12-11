"""在 Blender 中提取冻结参考地图的实际截线和关卡表面差值。"""
import argparse
import json
import math
import re
import sys
from pathlib import Path

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0,str(Path(__file__).resolve().parent))

from check_walkable import collision_boxes
from geometry import xyz
from ohash import SOURCE, read

REFERENCE_WALK = {
    "FOYER": r"01_(FoyerFloor|GrandStair\d*Nosing|GrandStair-?1|FoyerFloorInlay)",
    "MEZZ": r"02_(MezzPlatforms|Mezz.*Floor|Mezz.*Deck)",
    "WCORR": r"08_(WestLobbyFloor|West.*Floor)",
    "CLOAK": r"08_(WestLobbyFloor|Cloakroom.*Counter|Cloakroom.*Rack)",
    "STALLS": r"03_(StallFloor|StudioStallSeatTerraces|CentralRunner|SeatSeats|SeatBacks|ApronApproach|StudioStairBase|StudioStairFrontGuard)",
    "LCORR1": r"(04_DressCircle|13_Passage.*Floor)",
    "GALLERY": r"04_(UpperCircle|StudioBoxSampleUpperPlatform|UpperLandings|CircleSeatTreads|CircleSeatRows)",
    "USHER": r"04_(GalleryStair-?1|UpperLandings)",
    "PIT": r"03_(PitFloor|PitEntryLanding|OrchestraEntryStairs|ConductorPodium)",
    "STAGE": r"06_(BowedStageDeck|MoonBackdrop|ScenicStoneBalustradeCoping)",
    "FLY": r"06_(LeftFlyGalleryDeck|LeftFlyGalleryTreadStrips)",
    "WINGL": r"06_(BowedStageDeck|WingAccess-1)",
    "WINGR": r"06_(BowedStageDeck|WingAccess1|StageCabinet)",
    "XCORR": r"07_(ServiceFloor|ServiceCrates)",
    "STORE": r"11_(SceneryStoreFloor|SceneryRackBase|SceneryPackingCrates|SceneryRackFootprint)",
    "GREEN": r"07_(GreenSalonFloor|Settee.*|SalonTable)",
}

# 系列内逐个 room 的盒顶在同一世界坐标取样。参考对象移位的数据另见报告。
SUPPORT_SEARCH = {
    "StairW":r"01_GrandStair-1_",
    "StairE":r"01_GrandStair1_",
    "StairU":r"04_GalleryStair-1_",
    "Row":r"03_(SeatSeats|SeatBacks|SeatFrames)_",
    "ApronFront":r"(06_BowedStageDeck|03_ApronApproach)_",
    "ApronRail":r"(06_ApronGuard|03_PitFrontRail)_",
    "CloakCounter":r"08_CloakroomCounter",
    "Lockers_":r"08_CloakroomRack",
    "PitStair_":r"03_OrchestraEntryStairs_",
    "PitLanding":r"03_PitEntryLanding_",
    "Podium":r"03_ConductorPodium_",
    "GalleryRow":r"04_(BoxSeats|SeatSeats|StudioBoxSampleUpperChairSeat)",
    "Settee":r"07_Settee",
    "FlatRack":r"11_SceneryRack",
    "Crates":r"11_SceneryPackingCrates",
    "Curtain_L03":r"04_StudioBoxSampleLowerPortieres",
}
DOWN = Vector((0,0,-1))
SECTIONS = (("longitudinal",0,.22),("transverse",1,24.225))


def triangulate(obj):
    mesh = obj.data
    mesh.calc_loop_triangles()
    verts = [obj.matrix_world@v.co for v in mesh.vertices]
    return verts,[tuple(t.vertices) for t in mesh.loop_triangles]


def collect(objects):
    verts,faces = [],[]
    for obj in objects:
        v,f = triangulate(obj)
        faces.extend(tuple(len(verts)+i for i in t) for t in f)
        verts.extend(v)
    return BVHTree.FromPolygons(verts,faces,all_triangles=True) if faces else None


def reference_stats(room, sources):
    key = room["roomId"].removeprefix("Room_")
    candidates = REFERENCE_WALK.get(key)
    if key.startswith("LOGE") and key != "LOGE13":
        candidates = r"04_DressCircle_"
    world = xyz(room["position"])
    result = {}
    for name,center,size,moving in collision_boxes(room):
        selector = candidates if name=="Floor" else next(
            (rexp for prefix,rexp in SUPPORT_SEARCH.items() if name.startswith(prefix)),None)
        if not selector or moving:
            result[name] = dict(state="runtime" if moving else "noReference",
                                top=round(world.z+center.z+size.z/2,4))
            continue
        prefer = [o for o in sources if o.name.startswith("SM_") and re.match(selector,o.name[3:])]
        matches = prefer or [o for o in sources if o.name.startswith("COL_99_") and re.match(selector,o.name[7:])]
        bvh = collect(matches)
        step = max(.25,min(size.x,size.y)/6)
        count = miss = 0
        values = []
        for i in range(max(1,math.ceil(size.x/step))):
            for j in range(max(1,math.ceil(size.y/step))):
                target = world+center+Vector((
                    ((i+.5)/math.ceil(size.x/step)-.5)*size.x,
                    ((j+.5)/math.ceil(size.y/step)-.5)*size.y,size.z/2))
                count += 1
                p,_,_,_ = bvh.ray_cast(target+Vector((0,0,3)),DOWN,7) if bvh else (None,)*4
                if p is None:
                    miss += 1
                else:
                    values.append(p.z-target.z)
        result[name] = dict(state="measured",samples=count,misses=miss,
                            over=sum(abs(v)>.030001 for v in values),top=round(world.z+center.z+size.z/2,4),
                            min=round(min(values),3) if values else None, max=round(max(values),3) if values else None)
    return result


def project(objects):
    plan = []
    slices = {name:[] for name,_,_ in SECTIONS}
    for obj in objects:
        verts,faces = triangulate(obj)
        for tri in faces:
            vv = [verts[i] for i in tri]
            n = (vv[1]-vv[0]).cross(vv[2]-vv[0])
            if abs(n.z)>1e-6:
                plan.append([[round(v.x,3),round(v.y,3)] for v in vv])
            for name,axis,where in SECTIONS:
                points = []
                for a,b in zip(vv,vv[1:]+vv[:1]):
                    if (a[axis] <= where < b[axis]) or (b[axis] <= where < a[axis]):
                        p = a.lerp(b,(where-a[axis])/(b[axis]-a[axis]))
                        points.append([round(p[1-axis],3),round(p.z,3)])
                if len(points)==2:
                    slices[name].append(points)
    return dict(plan=plan,sections=slices)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("level",type=Path)
    parser.add_argument("out",type=Path)
    args = parser.parse_args(sys.argv[sys.argv.index("--")+1:])
    bpy.ops.wm.open_mainfile(filepath=str(SOURCE),load_ui=False)
    objects = [o for o in bpy.context.scene.objects if o.type=="MESH"]
    collisions = [o for o in objects if any(c.name=="99_Collision" for c in o.users_collection)]
    rooms = read(args.level)["rooms"]
    data = dict(rooms={r["roomId"]:reference_stats(r,objects) for r in rooms},
                overlay=project(collisions))
    args.out.write_text(json.dumps(data,ensure_ascii=False,separators=(",",":"))+"\n")


if __name__ == "__main__":
    main()
