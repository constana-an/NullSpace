"""后台共用结构与固定工作灯。房间局部单位是米，Z 向上。"""
import math

from mathutils import Vector

from geometry import WALLS, unblocked, xyz
from interiors import holes_for, lathe, point, wall_shell

BRICK = "MachLimeBrick"
DADO = "MachOilBrick"
ROOF = "MachSootBrick"
OAK = "MachOak"
DECK = "MachDeck"
IRON = "MachEnamel"
STEEL = "MachSteel"
BRASS = "MachBrass"
HEMP = "MachHemp"
CLOTH = "MachCloth"
FELT = "MachFelt"
PAPER = "MachPaper"
OCHRE = "MachOchre"
BLUE = "MachBlue"


def wall_point(room, wall, along, height, inset=0):
    axis, sign = WALLS[wall]
    return point(axis, sign*(xyz(room["size"])[axis]/2-inset), along, height)


def wall_box(mesh, room, wall, along, height, inset, size, material, bevel=.008):
    axis, _ = WALLS[wall]
    mesh.box(wall_point(room, wall, along, height, inset), point(axis, *size),
             material, bevel=bevel)


def rod(mesh, start, end, radius, material, sides=10, end_radius=None):
    start, end = Vector(start), Vector(end)
    tangent = end-start
    rotation = tangent.to_track_quat("Z", "Y")
    lathe(mesh, (0, 0, 0), [(0, radius), (tangent.length, end_radius or radius)],
          material, sides, lambda p: start + rotation @ Vector(p))


def tube(mesh, points, radius, material, sides=8):
    points = [Vector(p) for p in points]
    verts, faces = [], [tuple(reversed(range(sides)))]
    for i, p in enumerate(points):
        tangent = points[min(i+1,len(points)-1)] - points[max(i-1,0)]
        rotation = tangent.to_track_quat("Z", "Y")
        for j in range(sides):
            angle = math.tau*j/sides
            verts.append(p + rotation @ Vector((radius*math.cos(angle),radius*math.sin(angle),0)))
        if i:
            faces.extend((i*sides+j,(i-1)*sides+j,(i-1)*sides+(j+1)%sides,i*sides+(j+1)%sides)
                         for j in range(sides))
    faces.append(tuple(range(len(verts)-sides,len(verts))))
    mesh.part(verts, faces, material, uv_scale=.4, smooth=True)


def beam(mesh, a, b, width, depth, material=IRON):
    a, b = Vector(a), Vector(b)
    vec = b-a
    rotation = vec.to_track_quat("Z", "Y")
    mesh.box((0,0,0),(width,depth,vec.length),material,bevel=.008,
             transform=lambda p: (a+b)*.5+rotation@p)


def rivet(mesh, room, wall, along, height, inset, radius=.015, material=STEEL):
    rod(mesh, wall_point(room,wall,along,height,inset-.007),
        wall_point(room,wall,along,height,inset+.007),radius,material,8,radius*.79)


def work_light(shell, glow, room, spec):
    wall, along, z, reach = spec
    wall_box(shell,room,wall,along,z,.024,(.062,.206,.245),IRON,.016)
    for delta in (-.079,.079):
        rivet(shell,room,wall,along,z+delta,.056)
    lead = [wall_point(room,wall,along,z+.105,.032),
            wall_point(room,wall,along,z+.213,.032),
            wall_point(room,wall,along,z+.273,.052),
            wall_point(room,wall,along,z+.312,.016)]
    tube(shell,lead,.012,IRON)
    tube(shell,[wall_point(room,wall,along,z-.019,.041),
                wall_point(room,wall,along,z-.019,reach-.13),
                wall_point(room,wall,along,z-.050,reach-.059),
                wall_point(room,wall,along,z-.127,reach)],.026,IRON,12)
    center = wall_point(room,wall,along,z-.226,reach)
    # Socket sits in a pressed enamel shade. The wired guard is open below it.
    lathe(shell,center,[(.012,.126),(.029,.133),(.075,.113),(.134,.07),(.156,.047)],IRON,24)
    lathe(glow,center,[(-.016,.095),(-.007,.118),(.015,.118),(.032,.095)],"MachLamp",24)
    for i in range(8):
        angle = math.tau*(i+.5)/8
        c,s = math.cos(angle),math.sin(angle)
        tube(shell,[(center[0]+c*r,center[1]+s*r,center[2]+h)
                    for r,h in ((.122,.043),(.134,.011),(.131,-.04),(.09,-.082),(.023,-.089))],
             .006,STEEL,6)
    rod(shell,(center[0],center[1],center[2]-.094),(center[0],center[1],center[2]-.081),
        .028,IRON,12)


def chips(mesh, room, wall, along, height, material, length=.4):
    """Scraped patches of blocking tape, with no glyphs, fixture lights or sign plate."""
    a,b,c = along, height, length
    axis, sign = WALLS[wall]
    for polygon in (
        [(a,b),(a+c*.88,b+.005),(a+c,b+.024),(a+c*.96,b+.047),(a+.014,b+.045)],
        [(a-.025,b-.14),(a+.016,b-.131),(a+.009,b-.008),(a-.032,b-.005)],
        [(a+c*.34,b+.101),(a+c*.57,b+.103),(a+c*.53,b+.123),(a+c*.34,b+.12)],
    ):
        front = [wall_point(room,wall,u,z,.0035) for u,z in polygon]
        back = [wall_point(room,wall,u,z,-.002) for u,z in polygon]
        if (axis == 0) == (sign == 1):
            front.reverse()
            back.reverse()
        n = len(polygon)
        faces = [tuple(range(n)), tuple(reversed(range(n,2*n)))]
        faces.extend((i,i+n,(i+1)%n+n,(i+1)%n) for i in range(n))
        mesh.part(front+back,faces,material)


def floor(mesh, w, d, material):
    # Closed slab. For oak, five narrow boards fill U while V spans a plank length.
    mesh.box((0,0,-.1255),(w+.004,d+.004,.25),material,uv_scale=1.2)
    if material == DECK:
        for i in range(len(mesh.uvs)):
            if i in (0,1):
                mesh.uvs[i] = [(u*1.2,v*1.2/2.8) for u,v in mesh.uvs[i]]


def ceiling(mesh, room):
    w,d,h = xyz(room["size"])
    fixture = next(iter(room.get("followSpots",[])),None)
    if fixture:
        spot = xyz(fixture["position"])
        spans = [
            (-w/2,spot.x-.13,-d/2,d/2),
            (spot.x+.13,w/2,-d/2,d/2),
            (spot.x-.13,spot.x+.13,-d/2,spot.y-.13),
            (spot.x-.13,spot.x+.13,spot.y+.13,d/2),
        ]
        for i,(a,b,c,e) in enumerate(spans):
            # Offset the hidden facing planes at the butt joints.
            mesh.box(((a+b)/2,(c+e)/2,h+.12-i*.0032),(b-a+.011,e-c+.011,.24),ROOF,uv_scale=1.2)
        mesh.box((spot.x,spot.y,h+.207),(.365,.356,.075),ROOF,bevel=.009)
    else:
        mesh.box((0,0,h+.118),(w+.006,d+.006,.24),ROOF,uv_scale=1.2)


def build(buffers, room, config, origin, sources):
    shell,glow = buffers["shell"],buffers["glow"]
    # The compiler installs the sample finish first. Substitute this room's work surfaces.
    shell.__init__()
    glow.__init__()
    w,d,h = xyz(room["size"])
    floor(shell,w,d,config.get("machFloor",DECK))
    ceiling(shell,room)
    swaps = {"GalleryWalnut":IRON,"BoxInteriorWalnut":DADO,
             "BoxFasciaGilt":IRON,"BoxInteriorPlaster":BRICK}
    pilasters = config.get("machPilasters", [])
    for wall in WALLS:
        upright_offsets = [u for side,u in pilasters if side == wall]
        first = len(shell.materials)
        wall_shell(shell,room,wall,0,BRICK,paper_repeat=1.2,wood_repeat=1.2)
        shell.materials[first:] = [swaps.get(m,m) for m in shell.materials[first:]]
        axis, _ = WALLS[wall]
        span = (d if axis == 0 else w)*.5
        holes = holes_for(room,wall,trim=True)
        trim_holes = (holes + [(u-.111,u+.111,0,h) for u in upright_offsets]
                      + config.get("machTrimKeepouts", {}).get(wall, []))
        for a,b,_,_ in unblocked(-span+.13,span-.13,.075,.135,trim_holes):
            if b-a>.11:
                wall_box(shell,room,wall,(a+b)/2,.105,.013,(.043,b-a,.060),IRON)
        for a,b,_,_ in unblocked(-span+.12,span-.12,h-.25,h-.185,trim_holes):
            if b-a>.13:
                wall_box(shell,room,wall,(a+b)/2,h-.218,.029,(.067,b-a,.065),IRON)
        # The continuous high conduit stays above the gameplay framing.
        for a,b,_,_ in unblocked(-span+.08,span-.08,h-.38,h-.31,holes):
            if b-a>.35:
                rod(shell,wall_point(room,wall,a,h-.342,.019),
                    wall_point(room,wall,b,h-.342,.019),.025,IRON,10)
                for u in (a+.105,(a+b)*.5,b-.105):
                    if all(abs(u-v) > .16 for v in upright_offsets):
                        wall_box(shell,room,wall,u,h-.34,.018,(.054,.047,.077),IRON,.007)
    for wall, along in pilasters:
        wall_box(shell,room,wall,along,h*.51,.045,(.13,.144,h*.98),DADO,.012)
        for z in (.18,h-.31):
            wall_box(shell,room,wall,along,z,.094,(.215,.205,.18),IRON,.007)
        for z in (.148,.218,h-.345,h-.277):
            rivet(shell,room,wall,along,z,.202,.013)
    for along in config.get("machBeams", []):
        shell.box((0,along,h-.107),(w-.163,.124,.235),ROOF,bevel=.014)
        shell.box((0,along,h-.228),(w-.220,.179,.035),IRON,bevel=.006)
    for spec in config["machLamps"]:
        work_light(shell,glow,room,spec)
    for wall, along, z, material, length in config["machMarks"]:
        chips(shell,room,wall,along,z,material,length)


def coil(mesh, x, y, z, size, loops, start=0):
    path = []
    for i in range(loops*28+1):
        t = i/28
        a = start+t*math.tau
        radius = size-.009*t
        path.append((x+radius*math.cos(a),y+radius*.82*math.sin(a),z+.005*t))
    path.extend(((x+size*.37,y+size*.28,z+.010),(x+size*.49,y+size*.19,z+.009),
                 (x+size*.64,y+size*.44,z+.002)))
    tube(mesh,path,.009,HEMP,8)


def locker_rack(mesh, x, y, z, width, depth, heights, side=1):
    """Open timber shelving with iron feet and bolted diagonal ties."""
    front = x-side*depth/2
    back = x+side*depth/2
    for xx in (front+.028*side,back-.028*side):
        for yy in (y-width/2+.045,y+width/2-.045):
            mesh.box((xx,yy,z/2),(.066,.067,z+.004),OAK,bevel=.009,grain_axis=2)
            mesh.box((xx,yy,.047),(.093,.094,.118),IRON,bevel=.007)
            for h in heights:
                rod(mesh,(xx-side*.03,yy,h+.02),
                    (xx-side*.042,yy,h+.02),.012,STEEL,8)
    for h in heights:
        mesh.box((x,y,h),(depth-.016,width-.036,.064),OAK,bevel=.010,grain_axis=1)
        mesh.box((front+.005*side,y,h-.024),(.043,width-.093,.072),IRON,bevel=.006)
    for y2 in (y-width/2+.046,y+width/2-.046):
        beam(mesh,(back-.033*side,y2,.15),(back-.034*side,2*y-y2,z-.108),.042,.045)


def crate(mesh, x, y, z, width, depth, height):
    mesh.box((x,y,z+height*.5),(depth,width,height),OAK,bevel=.013,grain_axis=1)
    for h in (.032,height-.039):
        mesh.box((x,y,z+h),(depth+.026,width+.037,.042),IRON,bevel=.007)
    for xx in (x-depth*.492,x+depth*.492):
        mesh.box((xx,y,z+height*.54),(.027,.147,.078),IRON,bevel=.012)
        tube(mesh,[(xx,y-.049,z+height*.56),(xx,y-.039,z+height*.45),
                   (xx,y+.039,z+height*.45),(xx,y+.049,z+height*.56)],.010,STEEL)
