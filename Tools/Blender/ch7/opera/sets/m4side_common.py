"""幕间支线的砖墙、橡木和灯具。局部坐标为 X 东、Y 北、Z 高。"""
import math

from mathutils import Vector

from geometry import WALLS, openings, unblocked, xyz
from interiors import holes_for, lathe, point

BRICK = "SideBrick"
DADO = "SideOilBrick"
ROOF = "SideCeiling"
DECK = "SideDeck"
OAK = "SideOak"
IRON = "SideEnamel"
STEEL = "SideSteel"
BRASS = "SideBrass"
PAPER = "SideDamask"
WALNUT = "SideWalnut"
LENS = "SideLens"


def at_wall(room, wall, u, z, inset=0):
    axis, sign = WALLS[wall]
    return point(axis, sign * (xyz(room["size"])[axis] / 2 - inset), u, z)


def wall_box(mesh, room, wall, u, z, inset, depth, width, height, material, bevel=.008):
    mesh.box(at_wall(room, wall, u, z, inset), point(WALLS[wall][0], depth, width, height),
             material, bevel=bevel, grain_axis=2 if height > width else 1-WALLS[wall][0])


def wall_skin(mesh, room, wall, recess=None, foyer=False):
    axis, sign = WALLS[wall]
    w, d, h = xyz(room["size"])
    span = (d if axis == 0 else w) / 2
    holes = holes_for(room, wall)
    us = {-span, span}
    zs = {0, .14, .81, .86, h}
    for a, b, c, e in holes + ([recess[:4]] if recess else []):
        us.update((max(-span, a), min(span, b)))
        zs.update((max(0, c), min(h, e)))
    us, zs = sorted(us), sorted(zs)
    cells = {}
    for i, (a, b) in enumerate(zip(us, us[1:])):
        for j, (c, e) in enumerate(zip(zs, zs[1:])):
            u, z = (a+b)/2, (c+e)/2
            if any(l < u < r and lo < z < hi for l, r, lo, hi in holes):
                continue
            cells[i, j] = (recess[4] if recess and recess[0] < u < recess[1]
                           and recess[2] < z < recess[3] else 0)

    def surface(ij, depth):
        return [at_wall(room, wall, us[i], zs[j], -depth) for i, j in ij]

    def face(corners, material):
        if (axis == 0) == (sign == 1):
            corners.reverse()
        scale = 1 if material == WALNUT else 1.2
        coords = [(p[1-axis]/scale, p[2]/scale) for p in corners]
        a, b, c = map(Vector, corners[:3])
        if abs((b-a).cross(c-a)[axis]) < 1e-8:
            coords = [((p[axis] + p[1-axis])/scale, (p[axis] + p[2])/scale)
                      for p in corners]
        mesh.part(corners, [(0, 1, 2, 3)], material, uvs=[coords])

    # 用门洞和托架凹位的切线分割墙面。一面墙上的纹理沿用固定坐标。
    mesh.group = object()
    for (i, j), depth in cells.items():
        z = (zs[j]+zs[j+1])/2
        material = (WALNUT if z < .86 else PAPER) if foyer else (DADO if z < .86 else BRICK)
        ring = [(i,j), (i+1,j), (i+1,j+1), (i,j+1)]
        inner = surface(ring, depth)
        outer = surface(ring, .246 + axis * .002)
        face(inner.copy(), material)
        face(outer[::-1], BRICK)
        for k, neighbor in enumerate(((i,j-1), (i+1,j), (i,j+1), (i-1,j))):
            other = cells.get(neighbor)
            if other is not None and other <= depth:
                continue
            n = (k+1) % 4
            edge = [outer[k], outer[n]] if other is None else surface([ring[k], ring[n]], other)
            face([inner[n], inner[k], *edge], WALNUT if foyer else BRICK)
    mesh.group = None


def rod(mesh, start, end, radius, material, sides=12, end_radius=None):
    start, end = Vector(start), Vector(end)
    delta = end - start
    aim = delta.to_track_quat("Z", "Y")
    lathe(mesh, (0,0,0), [(0,radius), (delta.length,end_radius or radius)], material, sides,
          lambda v: start + aim @ Vector(v))


def tube(mesh, centers, radius, material, sides=10):
    path = [Vector(p) for p in centers]
    radii = [radius]*len(path) if isinstance(radius, (int,float)) else radius
    vertices = []
    faces = [tuple(reversed(range(sides)))]
    direction = (path[1]-path[0]).normalized()
    basis = direction.to_track_quat("Z","Y")
    for i, p in enumerate(path):
        tangent = (path[min(i+1,len(path)-1)] - path[max(0,i-1)]).normalized()
        basis = direction.rotation_difference(tangent) @ basis
        direction = tangent
        vertices.extend(p + basis @ Vector((radii[i]*math.cos(a), radii[i]*math.sin(a), 0))
                        for a in (math.tau*j/sides for j in range(sides)))
        if i:
            faces.extend(((i-1)*sides+j, (i-1)*sides+(j+1)%sides,
                          i*sides+(j+1)%sides, i*sides+j) for j in range(sides))
    faces.append(tuple(range(len(vertices)-sides,len(vertices))))
    mesh.part(vertices, faces, material, smooth=True)


def work_light(shell, glow, room, wall, u, z):
    def p(inset, along, height):
        return at_wall(room, wall, u + along, z + height, inset)

    wall_box(shell,room,wall,u,z,.025,.063,.185,.22,IRON,.012)
    for j in (-.075,.075):
        rod(shell,p(.054,0,j),p(.071,0,j),.013,STEEL,8)
    tube(shell,[p(.043,0,-.025),p(.20,0,-.025),p(.285,0,-.07),p(.31,0,-.161)],.021,IRON)
    tube(shell,[p(.029,0,.095),p(.029,0,.27),p(.022,0,.34),p(-.012,0,.39)],.010,IRON)
    center = p(.31,0,-.242)
    lathe(shell,center,[(0,.106),(.017,.109),(.05,.093),(.092,.052),(.102,.036)],IRON)
    lathe(glow,center,[(-.018,.080),(-.008,.097),(.013,.097)],LENS)
    for i in range(6):
        a = math.tau * i / 6
        tube(shell,[(center[0]+r*math.cos(a),center[1]+r*math.sin(a),center[2]+k)
                    for k,r in ((.014,.104),(-.018,.109),(-.061,.077),(-.074,.023))],.005,STEEL,6)
    lathe(shell,center,[(-.081,.026),(-.072,.030),(-.069,.023)],IRON,16)


def build(buffers, room, config, origin, sources):
    shell, glow = buffers["shell"], buffers["glow"]
    shell.__init__()
    glow.__init__()
    if room.get("rotation"):
        return
    w,d,h = xyz(room["size"])
    shell.box((0,0,-.125),(w+.002,d+.002,.248),DECK)
    for i in (0,1):
        shell.uvs[i] = [(u,v/2.8) for u,v in shell.uvs[i]]
    shell.box((0,0,h+.117),(w+.005,d+.005,.238),ROOF)
    for wall, (axis, sign) in WALLS.items():
        foyer = config.get("foyerWall") == wall
        wall_skin(shell,room,wall,config.get("recesses",{}).get(wall),foyer)
        span = (d if axis == 0 else w)*.5
        holes = holes_for(room,wall,trim=True)
        for z, height, depth, mat in ((.085,.125,.025,WALNUT if foyer else OAK),
                                       (.83,.054,.035,WALNUT if foyer else IRON),
                                       (h-.135,.062,.043,ROOF)):
            corner = .061 if axis == 1 else .018
            for a,b,c,e in unblocked(-span+corner,span-corner,z-height/2,z+height/2,holes):
                if b-a > .09 and e-c >= height-.0001:
                    wall_box(shell,room,wall,(a+b)/2,z,depth*.32,depth,b-a,height,mat)
    for lamp in config["worklights"]:
        work_light(shell,glow,room,*lamp)

    exterior = buffers["environment"]
    for wall, (axis, sign) in WALLS.items():
        for left,right,low,high,_,_ in openings(room,wall):
            # 门外的反弹面只给 Blender 烘焙与看样，装配时由相邻房间接住视线。
            mid = (left+right)/2
            depth = 2.7
            foyer = config.get("foyerWall") == wall
            wall_box(exterior,room,wall,mid,low-.063,-(depth/2+.13),depth,right-left+.72,.12,
                     "LandingLimestone" if foyer else DECK,0)
            wall_box(exterior,room,wall,mid,(high+low)/2+.13,-(depth+.13),.16,right-left+.76,
                     high-low+.88,PAPER if foyer else BRICK,0)
            for u in (left-.31,right+.31):
                wall_box(exterior,room,wall,u,(high+low)/2+.14,-(depth/2+.19),depth,
                         .16,high-low+.85,WALNUT if foyer else DADO,0)
