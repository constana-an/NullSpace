"""后台房间共用砌体、工作灯和五金。坐标用 Blender 的房间局部轴。"""
import math

from mathutils import Vector

from geometry import WALLS, profile, unblocked, xyz
from interiors import holes_for, lathe, point, wall_shell

BRICK = "MachLimeBrick"
DADO = "MachOilBrick"
ROOF = "MachSootBrick"
DECK = "MachDeck"
OAK = "m4backWorkshopOak"
IRON = "MachEnamel"
STEEL = "MachSteel"
BRASS = "MachBrass"
HEMP = "MachHemp"
CLOTH = "MachCloth"
OCHRE = "MachOchre"
BLUE = "MachBlue"
STONE = "m4backUnderStone"


def wall_point(room, wall, u, z, inset):
    axis, sign = WALLS[wall]
    return point(axis, sign * (xyz(room["size"])[axis] / 2 - inset), u, z)


def wall_box(mesh, room, wall, u, z, inset, depth, width, height, material, bevel=.008):
    axis, _ = WALLS[wall]
    center = Vector(wall_point(room, wall, u, z, inset))
    mesh.box((0,0,0), point(axis, depth, width, height), material, bevel=bevel,
             transform=lambda v: center + v)


def beam(mesh, a, b, width, depth, material=IRON, bevel=.008, grain_axis=None):
    start, end = Vector(a), Vector(b)
    direction = end - start
    rotation = direction.to_track_quat("Z", "Y")
    mesh.box((0, 0, 0), (width, depth, direction.length), material, bevel=bevel,
             grain_axis=grain_axis, transform=lambda v: (start + end) / 2 + rotation @ v)


def rod(mesh, a, b, radius, material=IRON, sides=12):
    start, end = Vector(a), Vector(b)
    direction = end - start
    rotation = direction.to_track_quat("Z", "Y")
    lip = min(radius * .16, direction.length * .24)
    rings = [(0, radius-lip), (lip, radius), (direction.length-lip, radius),
             (direction.length, radius-lip)]
    lathe(mesh, (0, 0, 0), rings, material, sides, lambda v: start + rotation @ Vector(v))


def tube(mesh, path, radius, material=IRON, sides=8):
    path = [Vector(p) for p in path]
    verts, faces = [], [tuple(reversed(range(sides)))]
    for i, p in enumerate(path):
        tangent = path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]
        rotate = tangent.to_track_quat("Z", "Y")
        for j in range(sides):
            angle = math.tau * j / sides
            verts.append(p + rotate @ Vector((radius * math.cos(angle), radius * math.sin(angle), 0)))
        if i:
            a, b = (i - 1) * sides, i * sides
            faces.extend((a+j, a+(j+1)%sides, b+(j+1)%sides, b+j) for j in range(sides))
    faces.append(tuple(range(len(verts) - sides, len(verts))))
    mesh.part(verts, faces, material, uv_scale=.45)


def coil(mesh, x, y, z, radius, phase=0):
    points = []
    for i in range(81):
        turn = i / 24
        a = math.tau * turn + phase
        r = radius - .030 * turn
        points.append((x + r * math.cos(a), y + r * .87 * math.sin(a), z + .002 * turn))
    tube(mesh, points, .011, HEMP, 6)


def lamp(mesh, glow, room, wall, u, z, reach):
    def at(inset, along=0, dz=0):
        return wall_point(room, wall, u + along, z + dz, inset)

    wall_box(mesh, room, wall, u, z, .022, .065, .212, .253, IRON, .014)
    for hh in (-.079, .082):
        rod(mesh, at(.039, dz=hh), at(.062, dz=hh), .015, STEEL, 8)
    tube(mesh, [at(.034, dz=.105), at(.042, dz=.206), at(.028, dz=.282), at(-.004, dz=.325)],
         .013, IRON)
    tube(mesh, [at(.040), at(reach-.145), at(reach-.057, dz=-.035), at(reach, dz=-.121)],
         .025, IRON, 10)
    center = at(reach, dz=-.224)
    lathe(mesh, center, [(.019,.120),(.034,.136),(.077,.112),(.134,.070),(.157,.040)], IRON, 20)
    lathe(glow, center, [(-.030,.078),(-.013,.111),(.015,.116),(.031,.097)], "MachLamp", 20)
    for i in range(8):
        angle = math.tau * (i+.5) / 8
        c,s = math.cos(angle),math.sin(angle)
        tube(mesh, [(center[0]+c*r,center[1]+s*r,center[2]+h)
                    for r,h in ((.114,.051),(.141,.018),(.130,-.048),(.072,-.088),(.017,-.098))],
             .0065, STEEL, 6)
    lathe(mesh, center, [(-.108,.018),(-.099,.031),(-.089,.027)], IRON, 12)


def duct(mesh, room, wall, a, b, z, inset, radius, material=IRON):
    def at(u, dz=0, dd=0):
        return wall_point(room, wall, u, z+dz, inset+dd)

    rod(mesh, at(a), at(b), radius, material)
    mounts = max(1, math.ceil((b-a) / 3.15))
    for i in range(mounts):
        u = a + (b-a)*(i+.58)/mounts
        rod(mesh, at(u-.027), at(u+.027), radius+.017, IRON)
        wall_box(mesh, room, wall, u, z, inset/2, inset+.012, .082, .116, IRON)
        for dz in (-.037,.043):
            rod(mesh, at(u,dz,dd=.002), at(u,dz,dd=.022), .012, STEEL, 8)


def girder(mesh, x, y, z, width, depth, run_x):
    """Swept I section with chamfered exposed flange edges."""
    radius, web, lip, chamfer = .116,.062,.048,.008
    low,high = z-depth/2,z+depth/2
    outline = [(-radius,low+chamfer),(-radius+chamfer,low),(radius-chamfer,low),
               (radius,low+chamfer),(radius,low+lip-chamfer),(radius-chamfer,low+lip),
               (web,low+lip),(web,high-lip),(radius-chamfer,high-lip),
               (radius,high-lip+chamfer),(radius,high-chamfer),(radius-chamfer,high),
               (-radius+chamfer,high),(-radius,high-chamfer),(-radius,high-lip+chamfer),
               (-radius+chamfer,high-lip),(-web,high-lip),(-web,low+lip),
               (-radius+chamfer,low+lip),(-radius,low+lip-chamfer)]
    path = [(x-width/2,y),(x+width/2,y)] if run_x else [(x,y-width/2),(x,y+width/2)]
    profile(mesh,path,outline,IRON)


def crate(mesh, x, y, z, w, d, h):
    """A bevelled load case. The lid ends at the authored collision top."""
    mesh.box((x,y,z+(h-.056)/2), (w-.030,d-.028,h-.056), OAK, bevel=.012, grain_axis=0)
    mesh.box((x,y,z+h-.032), (w,d,.064), OAK, bevel=.013, grain_axis=0)
    for xx in (-1,1):
        for yy in (-1,1):
            cx,cy=x+xx*(w/2-.038),y+yy*(d/2-.035)
            mesh.box((cx,cy,z+(h+.088)/2),(.097,.094,h-.234),IRON,bevel=.007)
    for yy in (-1,1):
        mesh.box((x,y+yy*(d/2-.008),z+h-.079),(w-.193,.038,.027),IRON,bevel=.005)
    for xx in (-1,1):
        p = x+xx*(w/2-.002)
        mesh.box((p,y,z+h*.52),(.041,.171,.091),IRON,bevel=.009)
        tube(mesh, [(p,y-.063,z+h*.56),(p+xx*.048,y-.056,z+h*.43),
                    (p+xx*.049,y+.049,z+h*.43),(p,y+.062,z+h*.56)], .009, STEEL, 8)


def scenery_flat(mesh, x, y, z, width, height, angle, painted=False):
    """Painted cloth on a timber stretcher, at a slight lean into its rack."""
    c,s = math.cos(angle),math.sin(angle)

    def place(p):
        a,b,h = p
        return Vector((x+c*a+s*h,y+b,z+c*h-s*a))

    mat = "m4backAqueductStudy" if painted else CLOTH
    start = len(mesh.faces)
    mesh.box((0,0,height/2),(.032,width,height),mat,transform=place,grain_axis=2)
    if painted:
        # Box face with +X normal. Its UV follows the stretchers, not projected world axes.
        face = start+3
        for i,j in enumerate(mesh.faces[face]):
            v = mesh.verts[j]
            u = (v.y-y)/width+.5
            local_z = (v.x-x)*s+(v.z-z)*c
            mesh.uvs[face][i] = (u,local_z/height)
    for yy in (-width/2+.025,width/2-.025):
        mesh.box((-.020,yy,height/2),(.055,.055,height+.005),OAK,bevel=.007,
                 transform=place,grain_axis=2)
    for hh in (.042,height*.47,height-.033):
        mesh.box((-.029,0,hh),(.048,width-.072,.047),OAK,bevel=.007,
                 transform=place,grain_axis=1)
    beam(mesh, place((-.052,-width/2+.041,.065)), place((-.052,width/2-.041,height-.073)),
         .034,.043,OAK,bevel=.005,grain_axis=2)
    if painted:
        for yy in (-width/2+.026,width/2-.026):
            mesh.box((.014,yy,height/2),(.022,.038,height-.04),OAK,bevel=.004,
                     transform=place,grain_axis=2)


def build(buffers, room, config, origin, sources):
    mesh, glow = buffers["shell"], buffers["glow"]
    mesh.__init__()
    glow.__init__()
    w,d,h = xyz(room["size"])
    floor = config["backFloor"]
    mesh.box((0,0,-.126),(w+.004,d+.004,.25),floor,uv_scale=1.2)
    if floor == DECK:
        long_x = w > 14
        for i in (0,1):
            mesh.uvs[i] = [(v,u*1.2/2.8) if long_x else (u,v*1.2/2.8) for u,v in mesh.uvs[i]]
    if not config.get("backHatch"):
        mesh.box((0,0,h+.118),(w+.008,d+.008,.24),ROOF,uv_scale=1.2)
    swap = {"GalleryWalnut":IRON, "BoxInteriorWalnut":DADO,
            "BoxFasciaGilt":IRON, "BoxInteriorPlaster":BRICK}
    for wall,(axis,_) in WALLS.items():
        first = len(mesh.materials)
        wall_shell(mesh,room,wall,0,BRICK,paper_repeat=1.2,wood_repeat=1.2)
        mesh.materials[first:] = [swap.get(m,m) for m in mesh.materials[first:]]
        span = (d if axis == 0 else w)/2
        keepouts = holes_for(room,wall,trim=True)
        for a,b,_,_ in unblocked(-span+.10,span-.10,.087,.151,keepouts):
            if b-a > .13:
                path = [wall_point(room,wall,u,.119,.012)[:2] for u in (a,b)]
                profile(mesh,path,[(-.026,.093),(-.020,.087),(.020,.087),(.026,.093),
                                   (.026,.145),(.020,.151),(-.020,.151),(-.026,.145)],IRON)
    for args in config["backLamps"]:
        lamp(mesh,glow,room,*args)
