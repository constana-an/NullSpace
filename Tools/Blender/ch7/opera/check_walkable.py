"""重建关卡站立面，以 0.25 m 间距检查 FBX Shell 的高度。"""
import argparse
import json
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0,str(Path(__file__).resolve().parent))

from geometry import FACES, WALLS, openings, xyz
from ohash import ROOT, read

STEP = .25
TOLERANCE = .03
DOWN = Vector((0,0,-1))


def collision_boxes(room):
    size = xyz(room["size"])
    thickness = room.get("wallThickness",.25)
    yield "Floor", Vector((0,0,-thickness/2)), Vector((size.x,size.y,thickness)), False
    for f in room.get("fixtures",[]):
        if f.get("type","Block") == "Block":
            yield f["id"], xyz(f["center"]), xyz(f["size"]), False
    for p in room.get("platforms",[]):
        center = xyz(p["center"])
        offset = p["stops"][p.get("initialStop",0)]
        center[{"X":0,"Y":2,"Z":1}[p["axis"]]] += offset
        yield p["id"], center, xyz(p["size"]), True


def collision_bvh(boxes):
    verts, faces, owner = [],[],[]
    for name, center,size,_ in boxes:
        start = len(verts)
        for z in (-1,1):
            for x,y in ((-1,-1),(1,-1),(1,1),(-1,1)):
                verts.append(center + Vector((x*size.x,y*size.y,z*size.z))*.5)
        faces.extend(tuple(start+i for i in f) for f in FACES)
        owner.extend([name]*len(FACES))
    return BVHTree.FromPolygons(verts,faces),owner


def samples(center,size):
    for i in range(max(1,math.ceil(size.x/STEP))):
        x0 = -size.x/2+i*STEP
        x = center.x+x0+min(STEP,size.x/2-x0)/2
        for j in range(max(1,math.ceil(size.y/STEP))):
            y0 = -size.y/2+j*STEP
            y = center.y+y0+min(STEP,size.y/2-y0)/2
            yield x,y,center.z+size.z/2


def import_room(fbx):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(fbx))
    markers = {"Axis_X":Vector((1,0,.5)),"Axis_Z":Vector((0,1,.5))}
    for name, expected in markers.items():
        obj = bpy.data.objects[name]
        actual = sum((obj.matrix_world@v.co for v in obj.data.vertices),Vector())/len(obj.data.vertices)
        if (actual-expected).length > .002:
            raise ValueError(f"{name} 坐标错误：{tuple(actual)}")
    return bpy.data.objects["Shell"]


def check_openings(room,bvh):
    """从内墙前 0.10 m 横穿墙厚，检查净洞和周边 0.09 m 的留空。"""
    half = xyz(room["size"])/2
    thick = room.get("wallThickness",.25)
    results = {}
    for wall,(axis,sign) in WALLS.items():
        direction = Vector((0,0,0))
        direction[axis] = sign
        for i,(a,b,c,d,_,kind) in enumerate(openings(room,wall),1):
            bottom = c-.09 if kind=="windows" else c+.012
            start,end = a-.09,b+.09
            intervals = math.ceil((end-start)/STEP),math.ceil((d+.09-bottom)/STEP)
            count = 0
            blocked = []
            for u in range(intervals[0]+1):
                for v in range(intervals[1]+1):
                    origin = Vector((0,0,bottom+(d+.09-bottom)*v/intervals[1]))
                    origin[axis] = sign*(half[axis]-.10)
                    origin[1-axis] = start+(end-start)*u/intervals[0]
                    at,_,_,_ = bvh.ray_cast(origin,direction,thick+.13)
                    count += 1
                    if at is not None:
                        blocked.append([round(t,4) for t in (at.x,at.z,at.y)])
            results[f"{wall}_{i}"] = dict(kind=kind,samples=count,blocked=blocked)
    return results


def check(room,fbx):
    shell = import_room(fbx)
    verts = [shell.matrix_world@v.co for v in shell.data.vertices]
    bvh = BVHTree.FromPolygons(verts,[tuple(p.vertices) for p in shell.data.polygons])
    boxes = list(collision_boxes(room))
    collision,owner = collision_bvh(boxes)
    data = {}
    for name,center,size,moving in boxes:
        if moving:
            data[name] = {"runtimePlatform":True}
            continue
        count,miss,errors,max_delta = 0,0,0,0
        worst = None
        for x,y,z in samples(center,size):
            origin = Vector((x,y,z+TOLERANCE+.006))
            floor_hatch = any(d["wall"] == "Floor" and
                              abs(x-d.get("offset",0)) < d.get("width",2.2)/2 and
                              abs(y-d.get("offsetZ",0)) < d.get("height",2.2)/2
                              for d in room.get("doors",[]))
            if name == "Floor" and floor_hatch:
                continue
            # 高于目标顶面的碰撞挡住站位时，由上方的碰撞面自己验收。
            if any(c.z+s.z/2 > z+.002 and c.z-s.z/2 <= z+.002
                   and abs(x-c.x)<s.x/2 and abs(y-c.y)<s.y/2
                   for other,c,s,_ in boxes if other != name):
                continue
            expected,_,i,_ = collision.ray_cast(origin,DOWN,TOLERANCE+.007)
            if expected is None or owner[i] != name or abs(expected.z-z) > .001:
                continue
            count += 1
            actual,_,_,_ = bvh.ray_cast(origin,DOWN, max(2,size.z+.1))
            if actual is None:
                miss += 1
                continue
            delta = abs(actual.z - expected.z)
            if delta > max_delta:
                max_delta = delta
                worst = [round(t,4) for t in (x,z,y)]
            errors += delta > TOLERANCE+1e-6
        data[name] = dict(samples=count,misses=miss,overTolerance=errors,
                          maxDelta=round(max_delta,6),worstUnity=worst)
    apertures = check_openings(room,bvh)
    heights_ok = all(not (r.get("misses") or r.get("overTolerance")) for r in data.values())
    return dict(room=room["roomId"],pass_=heights_ok and all(not r["blocked"] for r in apertures.values()),
                surfaces=data,openings=apertures)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("level",type=Path)
    parser.add_argument("rooms",nargs="+")
    parser.add_argument("--compiled",type=Path,default=ROOT / "Assets/_Project/Art/CompiledOpera")
    parser.add_argument("--out",type=Path)
    args = parser.parse_args(sys.argv[sys.argv.index("--")+1:])
    level = read(args.level)
    rooms = {r["roomId"]:r for r in level["rooms"]}
    results = [check(rooms[name],(args.compiled/level["levelId"]/name/"Room.fbx").resolve())
               for name in args.rooms]
    report = json.dumps(dict(step=STEP,tolerance=TOLERANCE,rooms=results),ensure_ascii=False,indent=2)
    print(report)
    if args.out:
        args.out.write_text(report+"\n")
    return all(r["pass_"] for r in results)


if __name__ == "__main__":
    if not main():
        sys.exit(1)
