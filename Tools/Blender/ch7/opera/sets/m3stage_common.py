"""歌剧院舞台和乐池共用的墙壳、木作及金属截面。"""

import math

from mathutils import Vector

from geometry import WALLS, unblocked, xyz
from interiors import holes_for, point

OAK = "m3stageDeckOak"
WALNUT = "m3stageWalnut"
STONE = "m3stageLimestone"
MASONRY = "m3stageMasonry"
IRON = "m3stagePaintedIron"
METAL = "m3stageSteel"
GILT = "BoxFasciaGilt"
ENAMEL = "BoxFasciaEnamel"
VELVET = "m3stageOxbloodVelvet"
LINEN = "m3stageMaskingLinen"
CEILING = "m3stageCeiling"
PAPER = "m3stagePaper"
CAST = "m3stageDarkWood"


def build(buffers, room, config, origin, sources):
    # 公共编译器的包厢地毯、墙脚和盒柜不适用于舞台和乐池。
    mesh = buffers["shell"]
    for data in (mesh.verts, mesh.faces, mesh.uvs, mesh.materials, mesh.smooth, mesh.groups):
        data.clear()


def wall(mesh, room, side, inner, outer, material, extra_holes=(), span_add=0):
    axis, sign = WALLS[side]
    size = xyz(room["size"])
    span = size[1-axis]/2 + span_add
    holes = [(a,b,-.013 if c==0 else c,d) for a,b,c,d in holes_for(room,side)]
    holes.extend(extra_holes)
    # 网格切到每个洞口的四条边，墙面贴图始终用米制坐标。
    us = sorted({-span, span, *(u for h in holes for u in h[:2] if -span < u < span)})
    zs = sorted({-.012, size.z+.022, *(z for h in holes for z in h[2:] if 0 <= z < size.z)})
    cells = {(i,j) for i,(u,v) in enumerate(zip(us,us[1:]))
             for j,(b,t) in enumerate(zip(zs,zs[1:]))
             if not any(a <= (u+v)/2 <= c and d <= (b+t)/2 <= e for a,c,d,e in holes)}
    mesh.group = object()

    def quad(vertices, finish, flip=False):
        if flip:
            vertices.reverse()
        mesh.part(vertices,[(0,1,2,3)],finish,uv_scale=1.2)

    for i,j in sorted(cells):
        corners = ((us[i],zs[j]), (us[i+1],zs[j]), (us[i+1],zs[j+1]), (us[i],zs[j+1]))
        front = [point(axis,sign*inner,u,z) for u,z in corners]
        back = [point(axis,sign*outer,u,z) for u,z in corners]
        flip = (axis == 0) == (sign == 1)
        quad(front.copy(),material,flip)
        quad(back.copy(),material,not flip)
        for k, neighbor in enumerate(((i,j-1),(i+1,j),(i,j+1),(i-1,j))):
            if neighbor not in cells:
                n = (k+1)%4
                quad([front[n],front[k],back[k],back[n]],material,flip)
    mesh.group = None


def band(mesh, room, side, offset, z, width, height, depth, material, bevel=.008):
    axis, sign = WALLS[side]
    span = xyz(room["size"])[1-axis]/2
    cuts = holes_for(room,side,trim=True)
    for a,b,c,d in unblocked(max(-span,offset-width/2), min(span,offset+width/2),
                              z-height/2,z+height/2,cuts):
        if b-a < .065 or d-c < height-.0001:
            continue
        mesh.box(point(axis,sign*depth,(a+b)/2,z),point(axis,2*abs(xyz(room["size"])[axis]/2-depth)+.026,b-a,height),
                 material,bevel=min(bevel,(b-a)/6,height/5),
                 uv_scale=1.2 if material in {STONE,MASONRY,LINEN} else 1,
                 grain_axis=1-axis if material in {OAK,WALNUT,CAST} else None)


def tube(mesh, path, radius, material, sides=8, guide=(0,0,1), closed=False):
    path = [Vector(p) for p in path]
    vertices, faces = [], []
    count = len(path)
    for i, p in enumerate(path):
        after = path[(i+1)%count] if closed else path[min(i+1,count-1)]
        before = path[i-1] if closed else path[max(0,i-1)]
        tangent = (after-before).normalized()
        normal = tangent.cross(Vector(guide)).normalized()
        across = tangent.cross(normal)
        vertices.extend(p+radius*(math.cos(a)*normal+math.sin(a)*across)
                        for a in (s*math.tau/sides for s in range(sides)))
    for i in range(count if closed else count-1):
        j = (i+1)%count
        faces.extend((i*sides+k,i*sides+(k+1)%sides,j*sides+(k+1)%sides,j*sides+k)
                     for k in range(sides))
    if not closed:
        faces.extend([tuple(reversed(range(sides))),tuple(range(len(vertices)-sides,len(vertices)))])
    mesh.part(vertices,faces,material,uv_scale=.55,smooth=True)


def rod(mesh, a, b, radius, material, sides=8):
    axis = (Vector(b)-Vector(a)).normalized()
    guide = (0,1,0) if abs(axis.z)>.85 else (0,0,1)
    tube(mesh,(a,b),radius,material,sides,guide)


def pose(x, y, z, yaw, tilt=0):
    c,s = math.cos(yaw),math.sin(yaw)
    a,b = math.cos(tilt),math.sin(tilt)

    def apply(v):
        u, d, h = v
        q = a*d-b*h
        return (x+c*u-s*q,y+s*u+c*q,z+b*d+a*h)
    return apply
