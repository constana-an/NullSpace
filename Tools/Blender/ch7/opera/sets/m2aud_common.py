"""池座和楼座共用的米制内装、座椅和线脚。"""
import math

from mathutils import Vector

from geometry import WALLS, profile, unblocked, xyz
from interiors import holes_for, point, wall_shell

STONE = "m2audLimestone"
WALNUT = "m2audWalnut"
GILT = "BoxFasciaGilt"
CLOTH = "m2audOxbloodVelvet"
PAPER = "m2audDamaskOlive"
ENAMEL = "BoxFasciaEnamel"
CEILING = "m2audCeiling"
RUNNER = "m2audRunner"


def build(buffers, room, config, origin, sources):
    shell = buffers["shell"]
    # 编译器的默认墙板与方盒家具由本线完整替换，灯和洞口外环境另有缓冲区。
    for data in (shell.verts, shell.faces, shell.uvs, shell.materials, shell.smooth, shell.groups):
        data.clear()
    w, length, h = xyz(room["size"])
    shell.box((0, 0, -.121), (w+.032, length+.026, .25), STONE, uv_scale=1.2)
    for wall in WALLS:
        wallpaper = PAPER if room["roomId"] == "Room_GALLERY" else STONE
        wall_shell(shell, room, wall, 0, wallpaper, paper_repeat=1.2, wood_repeat=1.0)
    for block in room["fixtures"]:
        if block["id"].startswith("Row") or block["id"] == "GalleryRow":
            seats(shell, block)


def seats(mesh, block):
    x, y, z = xyz(block["center"])
    width, depth, height = xyz(block["size"])
    floor, top = z-height/2, z+height/2
    count = round(width/.56)
    pitch = width/count
    rear = y-depth/2
    # 共用铸木座基藏在座垫下。座垫顶面和座基分别比碰撞顶面低 0 和 0.025 m。
    mesh.box((x,y,(floor+top-.025)/2-.005), (width,depth,top-floor-.015),
             WALNUT, bevel=.006, grain_axis=0)
    for side in (-1,1):
        mesh.box((x,y+side*(depth/2+.006),floor+.128),
                 (width-.061,.027,.054),"Black",bevel=.007)
    for i in range(count):
        u = x-width/2+(i+.5)*pitch
        seat_skin(mesh,(u,y+.017,top-.028),(pitch-.015,depth-.029,.056),
                  CLOTH, .025, .012)
        # 靠背前后都蒙绒，封在薄胡桃木外缘内。
        seat_skin(mesh,(u,top+.162,-rear-.054),(pitch-.046,.470,.082),
                  WALNUT,.048,.009,upright=True)


def seat_skin(mesh, center, size, material, corner, bevel, upright=False):
    w,h,d = (v/2 for v in size)
    verts,faces = [],[]
    for z,inset in ((-d,bevel),(-d+bevel,0),(d-bevel,0),(d,bevel)):
        a,b = w-inset,h-inset
        cut = corner-inset*.4
        verts.extend((center[0]+x*(1+.13*y if upright else 1),center[1]+y,center[2]+z)
                     for x,y in ((-a+cut,-b),(a-cut,-b),(a,-b+cut),(a,b-cut),
                                 (a-cut,b),(-a+cut,b),(-a,b-cut),(-a,-b+cut)))
    if upright:
        verts = [(x,-z,y) for x,y,z in verts]
    faces.append(tuple(reversed(range(8))))
    for j in range(3):
        faces.extend((j*8+i,j*8+(i+1)%8,(j+1)*8+(i+1)%8,(j+1)*8+i) for i in range(8))
    faces.append(tuple(range(24,32)))
    if upright:
        mesh.group = object()
        mesh.part(verts,faces[1:-1],WALNUT,uv_scale=1)
        mesh.part(verts,[faces[0],faces[-1]],CLOTH,uv_scale=.70)
        mesh.group = None
    else:
        mesh.part(verts,faces,material,uv_scale=.70)


def strip(mesh, wall, start, end, z, height, setback, depth, material):
    if end-start <= .018:
        return
    axis, sign = WALLS[wall]
    path = [point(axis, sign*setback, start, z)[:2], point(axis, sign*setback, end, z)[:2]]
    # 截面倒角形成实际高光，沿墙长度保持纹理方向一致。
    d, h = depth/2, height/2
    b = min(.019, d*.48, h*.55)
    section = [(-d+b,z-h),(d-b,z-h),(d,z-h+b),(d,z+h-b),
               (d-b,z+h),(-d+b,z+h),(-d,z+h-b),(-d,z-h+b)]
    profile(mesh,path,section,material,uv_scale=1)


def wall_band(mesh, room, wall, z, height, inset, depth, material, end_gap=.246):
    axis, _ = WALLS[wall]
    half = xyz(room["size"])/2
    span = half[1-axis]-end_gap
    holes = holes_for(room,wall,trim=True)
    for a,b,c,d in unblocked(-span,span,z-height/2,z+height/2,holes):
        if d-c >= height-.00001:
            # 各层收头错开，贴合处留出真实厚度。
            cut = .012 + depth*.11 + inset*.18
            front = inset+depth/2
            back = min(inset-depth/2,-.014-.13*inset-.02*depth)
            strip(mesh,wall,a+cut,b-cut,z,height,half[axis]-(front+back)/2,
                  front-back,material)


def wall_panel(mesh, wall, radius, left, right, bottom, top, material):
    axis, sign = WALLS[wall]
    outer, inner = sign*(radius+.038), sign*(radius-.014)
    verts = [point(axis, normal, u, z) for normal in (outer,inner)
             for u,z in ((left,bottom),(right,bottom),(right,top),(left,top))]
    faces = [(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]
    uv = [[(verts[i][1-axis]/1.2,verts[i][2]/1.2) if k < 2 else
           (verts[i][axis]/1.2,(verts[i][1-axis]+verts[i][2])/1.2) for i in face]
          for k,face in enumerate(faces)]
    mesh.part(verts,faces,material,uvs=uv)


def carpet(mesh, center, size, repeat, angle=0):
    transform = (lambda p: (center[0]-p[1],center[1]+p[0],p[2])) if angle else (
        lambda p: (center[0]+p[0],center[1]+p[1],p[2]))
    x,y = (v/2 for v in size)
    verts = [transform((u,v,z)) for z in (.002,.014)
             for u,v in ((-x,-y),(x,-y),(x,y),(-x,y))]
    faces = [(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]
    uvs = [[(0,0),(0,repeat),(1,repeat),(1,0)],[(0,0),(1,0),(1,repeat),(0,repeat)],
           [(0,0),(1,0),(1,.01),(0,.01)],[(1,0),(1,repeat),(.994,repeat),(.994,0)],
           [(0,0),(1,0),(1,.01),(0,.01)],[(0,0),(0,repeat),(.006,repeat),(.006,0)]]
    mesh.part(verts,faces,RUNNER,uvs=uvs)


def tube(mesh, points, radius, material, sides=8, guide=(0,0,1), closed=False):
    """有封口的圆截面扫掠。guide 固定扫掠平面的法向，避免细件翻转。"""
    path = [Vector(p) for p in points]
    size = len(path)
    verts, faces, uv = [], [], []
    up = Vector(guide)
    distance = 0.0
    for i, p in enumerate(path):
        prev = path[(i-1)%size] if closed or i else p
        nxt = path[(i+1)%size] if closed or i+1 < size else p
        tangent = (nxt-prev).normalized()
        x = up.cross(tangent).normalized()
        y = tangent.cross(x)
        verts.extend(p+radius*(x*math.cos(a*math.tau/sides)+y*math.sin(a*math.tau/sides))
                     for a in range(sides))
        if i+1 == size and not closed:
            break
        length = (nxt-p).length
        for a in range(sides):
            b = (a+1)%sides
            k = ((i+1)%size)*sides
            faces.append((i*sides+a,i*sides+b,k+b,k+a))
            u,u1 = a*math.tau*radius/sides,(a+1)*math.tau*radius/sides
            uv.append([(u,distance),(u1,distance),(u1,distance+length),(u,distance+length)])
        distance += length
    if not closed:
        for cap in (tuple(reversed(range(sides))),tuple(range((size-1)*sides,size*sides))):
            faces.append(cap)
            uv.append([(radius*math.cos(a*math.tau/sides),radius*math.sin(a*math.tau/sides))
                       for a in cap])
    mesh.part(verts,faces,material,smooth=True,uvs=uv)


def practical(shell, glow, wall, u, z, radius):
    from interiors import lathe

    axis, sign = WALLS[wall]
    place = lambda depth, along, height: point(axis,sign*(radius-depth),u+along,z+height)
    shell.box(place(.018,0,0),point(axis,.066,.216,.424),WALNUT,bevel=.025)
    shell.box(place(.101,0,-.122),point(axis,.177,.064,.084),GILT,bevel=.016)
    lathe(shell,place(.178,0,-.131),[(0,.027),(.062,.038),(.098,.070),(.120,.087),
                                      (.149,.081)],GILT,sides=16)
    lathe(glow,place(.178,0,.014),[(0,.074),(.069,.089),(.168,.095),(.206,.086)],
          "LandingLamp",sides=16)
    lathe(shell,place(.178,0,.214),[(0,.086),(.020,.095),(.038,.085),(.079,.032)],
          GILT,sides=16)
    for drift in (-.068,.068):
        tube(shell,[place(.169,drift,.013),place(.165,drift*1.30,.104),
                    place(.169,drift*1.21,.232)], .007,GILT,sides=6,
             guide=(1,0,0) if axis else (0,1,0))
