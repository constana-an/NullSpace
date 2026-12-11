"""检查重导入 FBX 的第二 UV、线性 EXR 和清单贴图。"""
import argparse
import itertools
import json
import math
import sys
from collections import defaultdict
from pathlib import Path

import bpy
import numpy as np

sys.path.insert(0,str(Path(__file__).resolve().parent))

from check_walkable import import_room
from ohash import ROOT, read


def bounds(points):
    return [(min(v),max(v)) for v in zip(*points)]


def separated(a, b):
    """凸三角形分离轴测试，共边和共点允许相接。"""
    for tri in (a,b):
        for p,q in zip(tri,tri[1:]+tri[:1]):
            dx,dy = q[0]-p[0], q[1]-p[1]
            scale = math.hypot(dx,dy)
            if scale <= 1e-12:
                continue
            na = [dx*y-dy*x for x,y in a]
            nb = [dx*y-dy*x for x,y in b]
            if max(na) <= min(nb)+scale*5e-8 or max(nb) <= min(na)+scale*5e-8:
                return True
    return False


def overlap_count(triangles):
    grid = defaultdict(list)
    size = 64
    boxes = [bounds(t) for t in triangles]
    count = 0
    for i,((x0,x1),(y0,y1)) in enumerate(boxes):
        xs = range(math.floor(x0*size),math.floor(x1*size)+1)
        ys = range(math.floor(y0*size),math.floor(y1*size)+1)
        for cell in itertools.product(xs,ys):
            for j in grid[cell]:
                (a,b),(c,d) = boxes[j]
                if x0<b-5e-8 and x1>a+5e-8 and y0<d-5e-8 and y1>c+5e-8:
                    common = math.floor(max(x0,a)*size),math.floor(max(y0,c)*size)
                    if cell == common:
                        count += not separated(triangles[i],triangles[j])
            grid[cell].append(i)
    return count


def check(folder):
    obj = import_room(folder/"Room.fbx")
    mesh = obj.data
    mesh.calc_loop_triangles()
    uv = mesh.uv_layers[1]
    tris = [[tuple(uv.uv[i].vector) for i in t.loops] for t in mesh.loop_triangles]
    degenerate = 0
    for (x0,y0),(x1,y1),(x2,y2) in tris:
        degenerate += abs((x1-x0)*(y2-y0)-(x2-x0)*(y1-y0)) <= 1e-12
    outside = sum(any(n < -1e-7 or n > 1+1e-7 for v in t for n in v) for t in tris)
    overlaps = overlap_count(tris)
    img = bpy.data.images.load(str(folder/"Light.exr"))
    colorspace = img.colorspace_settings.name
    px = np.empty(len(img.pixels),dtype=np.float32)
    img.pixels.foreach_get(px)
    rgb = px.reshape(-1,4)[:,:3]
    valid = bool(np.isfinite(rgb).all() and rgb.max()>0)
    manifest = read(folder/"manifest.json")
    missing = []
    base_maps, data_maps = set(),set()
    for material in manifest["materials"]:
        for kind in ("baseMap","normalMap","maskMap"):
            if path := material[kind]:
                (base_maps if kind=="baseMap" else data_maps).add(path)
                if not (ROOT/"Assets"/path).is_file():
                    missing.append(path)
    conflict = sorted(base_maps & data_maps)
    return dict(room=folder.name, channel=uv.name, triangles=len(tris), overlaps=overlaps,
                zeroArea=degenerate, outside=outside, atlas=list(img.size), exrColorspace=colorspace,
                exrFinite=valid, minRGB=float(rgb.min()), maxRGB=float(rgb.max()),
                baseMapCount=len(base_maps),dataMapCount=len(data_maps),missingMaps=missing,
                textureSpaceConflicts=conflict,
                pass_=not (overlaps or degenerate or outside or not valid or missing or conflict))


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("folders",nargs="+",type=Path)
    p.add_argument("--out",type=Path)
    a = p.parse_args(sys.argv[sys.argv.index("--")+1:])
    results = [check(folder.resolve()) for folder in a.folders]
    report = json.dumps(results,indent=2,ensure_ascii=False)
    print(report)
    if a.out:
        a.out.write_text(report+"\n")
    return all(r["pass_"] for r in results)


if __name__ == "__main__":
    if not main():
        sys.exit(1)
