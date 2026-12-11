"""按相连的近似共面三角形切分 LightUV，再按像素间距排进单张图集。"""
import math
from collections import defaultdict

import numpy as np
from mathutils import Vector


def charts(mesh):
    faces = list(mesh.polygons)
    by_edge = defaultdict(list)
    for face in faces:
        for edge in face.edge_keys:
            by_edge[edge].append(face.index)
    neighbors = [[] for _ in faces]
    for joined in by_edge.values():
        if len(joined)==2:
            i,j = joined
            neighbors[i].append(j)
            neighbors[j].append(i)
    used = set()
    for seed in faces:
        if seed.index in used:
            continue
        normal = seed.normal.copy()
        tangent = normal.cross(Vector((1,0,0) if abs(normal.x)<.8 else (0,1,0))).normalized()
        vertical = normal.cross(tangent)
        stack, members = [seed.index], []
        used.add(seed.index)
        while stack:
            i = stack.pop()
            members.append(faces[i])
            for j in neighbors[i]:
                if j not in used and faces[j].normal.dot(normal)>.88:
                    used.add(j)
                    stack.append(j)
        loops = [loop for face in members for loop in face.loop_indices]
        coords = np.array([(mesh.vertices[mesh.loops[i].vertex_index].co.dot(tangent),
                            mesh.vertices[mesh.loops[i].vertex_index].co.dot(vertical))
                           for i in loops],dtype=np.float32)
        coords -= coords.min(axis=0)
        w,h = coords.max(axis=0)
        if h>w:
            coords = coords[:,[1,0]]
            w,h = h,w
        yield loops,coords,w,h


def place(rects, resolution, gutter, density):
    end_y = 0
    rows = defaultdict(list)
    available = 0
    result = []
    for _,_,w,h in rects:
        width = math.ceil(w*density) + 2*gutter + 1
        height = math.ceil(h*density) + 2*gutter + 1
        if width>resolution or height>resolution:
            return None
        candidates = available >> width
        if candidates:
            left = width+(candidates & -candidates).bit_length()-1
            x,y = resolution-left,rows[left].pop()
            if not rows[left]:
                available &= ~(1 << left)
        else:
            x,y = 0,end_y
            left = resolution
            end_y += height
            if end_y>resolution:
                return None
        result.append((x+gutter+.5,y+gutter+.5))
        if rest := left-width:
            rows[rest].append(y)
            available |= 1 << rest
    return result


def unwrap(mesh, resolution, margin, target, max_resolution):
    rects = sorted(charts(mesh),key=lambda item:(-item[3],-item[2]))
    gutter = margin + 1
    while True:
        floor,ceil = 0,target
        packed = place(rects,resolution,gutter,floor)
        if packed:
            for _ in range(18):
                attempt = (floor+ceil)/2
                layout = place(rects,resolution,gutter,attempt)
                if layout is None:
                    ceil = attempt
                else:
                    floor,packed = attempt,layout
        if floor>=target*.8 or resolution>=max_resolution:
            break
        resolution *= 2
    if not packed or floor<1:
        raise ValueError(f"{resolution} 图集无法容纳 {len(rects)} 个 UV 岛")
    result = np.zeros((len(mesh.loops),2),np.float32)
    for (loops, coords, _, _),origin in zip(rects,packed):
        result[loops] = (coords*floor+origin)/resolution
    layer = mesh.uv_layers.new(name="LightUV",do_init=False)
    layer.uv.foreach_set("vector",result.ravel())
    mesh.update()
    return resolution
