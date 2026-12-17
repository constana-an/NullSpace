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


ALIGN = 16   # BC6H 按 4×4 块压缩；宽高取 16 的倍数，Unity 导入时不缩放非 2 次幂尺寸。


def _round_up(value, step=ALIGN):
    return -(-int(value)//step)*step


def _sizes(rects, gutter, density):
    return [(math.ceil(w*density)+2*gutter+1, math.ceil(h*density)+2*gutter+1) for _,_,w,h in rects]


def place(sizes, width, limit):
    """天际线左下排布：每块取落点最低、其次最靠左的位置，可转 90°。返回 [(x, y, 转)] 与用到的高度。"""
    xs, ws, ys = [0], [width], [0]
    result = []
    top = 0
    for w,h in sizes:
        best = None
        for rw,rh,turned in ((w,h,False),(h,w,True)) if w!=h else ((w,h,False),):
            if rw>width:
                continue
            for i in range(len(xs)):
                x = xs[i]
                if x+rw>width:
                    break
                y, j, end = ys[i], i, x+ws[i]
                while end<x+rw:
                    j += 1
                    if ys[j]>y:
                        y = ys[j]
                    end += ws[j]
                score = (y+rh, x)
                if best is None or score<best[0]:
                    best = (score,i,x,y,rw,rh,turned)
        if best is None:
            return None, 0
        (_,_),i,x,y,rw,rh,turned = best
        if y+rh>limit:
            return None, 0
        result.append((x,y,turned))
        top = max(top,y+rh)
        # 新段覆盖 [x, x+rw)；裁掉被盖住的旧段。
        right = x+rw
        j = i
        while j<len(xs) and xs[j]+ws[j]<=right:
            j += 1
        tail = []
        if j<len(xs) and xs[j]<right:
            tail = [(right, xs[j]+ws[j]-right, ys[j])]
            j += 1
        xs[i:j], ws[i:j], ys[i:j] = ([x]+[t[0] for t in tail], [rw]+[t[1] for t in tail], [y+rh]+[t[2] for t in tail])
        # 合并等高相邻段，段数保持很小。
        k = max(i-1,0)
        while k<len(xs)-1 and k<=i+1:
            if ys[k]==ys[k+1]:
                ws[k] += ws[k+1]
                del xs[k+1], ws[k+1], ys[k+1]
            else:
                k += 1
    return result, top


def shelf(sizes, width, limit):
    """按剩余宽度最佳适配的架子排布（原排布，宽可任意）。小岛多、高度接近时比天际线更紧。"""
    end_y = 0
    rows = defaultdict(list)
    available = 0
    result = []
    for w,h in sizes:
        if w>width or h>limit:
            return None, 0
        candidates = available >> w
        if candidates:
            left = w+(candidates & -candidates).bit_length()-1
            x,y = width-left,rows[left].pop()
            if not rows[left]:
                available &= ~(1 << left)
        else:
            x,y = 0,end_y
            left = width
            end_y += h
            if end_y>limit:
                return None, 0
        result.append((x,y,False))
        if rest := left-w:
            rows[rest].append(y)
            available |= 1 << rest
    return result, end_y


def _smallest(sizes, limit):
    """天际线和架子两种排法，各试多种宽度（含 2 次幂正方形），取面积最小且宽高都不超过 limit 的一种。"""
    area = sum(w*h for w,h in sizes)
    widest = max(min(w,h) for w,h in sizes)
    side = math.sqrt(area)
    widths = {min(limit,max(_round_up(widest),_round_up(side*f)))
              for f in (.6,.7,.8,.9,1,1.1,1.25,1.45,1.75,2.1)}
    widths |= {2**k for k in range(8,14) if 2**k<=limit}
    best = None
    for packer in (place, shelf):
        for width in sorted(widths):
            packed, top = packer(sizes,width,limit)
            if packed is None:
                continue
            height = _round_up(top)
            if height<=limit and (best is None or width*height<best[0]):
                best = (width*height,width,height,packed)
    return best


def unwrap(mesh, margin, target, limit):
    """按目标像素密度排图集，图集取能放下的最小宽高（各不超过 limit，16 的倍数）。
    放不下时才二分降低密度。返回 (宽, 高, 实际密度)。"""
    rects = sorted(charts(mesh),key=lambda item:(-item[3],-item[2]))
    gutter = margin + 1
    density = target
    best = _smallest(_sizes(rects,gutter,density),limit)
    if best is None:
        floor,ceil = 0,target
        for _ in range(14):
            attempt = (floor+ceil)/2
            found = _smallest(_sizes(rects,gutter,attempt),limit)
            if found is None:
                ceil = attempt
            else:
                floor,best = attempt,found
        density = floor
    if best is None or density<1:
        raise ValueError(f"{limit} 图集无法容纳 {len(rects)} 个 UV 岛")
    _,width,height,packed = best
    result = np.zeros((len(mesh.loops),2),np.float32)
    for (loops, coords, w, h),(x,y,turned) in zip(rects,packed):
        local = coords*density
        if turned:
            local = np.stack([h*density-local[:,1],local[:,0]],axis=1)
        result[loops] = (local+(x+gutter+.5,y+gutter+.5))/(width,height)
    layer = mesh.uv_layers.new(name="LightUV",do_init=False)
    layer.uv.foreach_set("vector",result.ravel())
    mesh.update()
    print(f"ATLAS {len(rects)} islands {width}x{height} density {density:.2f} "
          f"fill {sum(a*b for a,b in _sizes(rects,gutter,density))/(width*height):.3f}",flush=True)
    return width,height,density
