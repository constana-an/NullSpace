"""前厅线通用的墙壳、米制贴图和木石线脚。各房配置将此模块列在第一位。"""
import math

import bmesh
from mathutils import Vector

from geometry import FACES, WALLS, profile, unblocked, xyz
from interiors import holes_for, lathe, point, sconce, wall_details, wall_shell

STONE = "M2FohLimestone"
DARK_STONE = "M2FohBreccia"
GILT = "BoxFasciaGilt"
WALNUT = "BoxInteriorWalnut"
EDGE = "GalleryWalnut"
PLASTER = "BoxInteriorPlaster"
CEILING = "M1bCeiling"


def wall_point(room, wall, u, z, inset=0):
    axis, sign = WALLS[wall]
    return point(axis, sign * (xyz(room["size"])[axis]/2 - inset), u, z)


def wall_box(mesh, room, wall, u, z, inset, width, depth, height, material, bevel=.01):
    axis, _ = WALLS[wall]
    chamfer_box(mesh,wall_point(room,wall,u,z,inset),point(axis,depth,width,height),
                material,bevel,grain_axis=2 if material in (WALNUT,EDGE) else None)


def chamfer_box(mesh, center, size, material, bevel, uv_scale=1, grain_axis=None):
    """建筑线脚用单段倒角，给 LightUV 留出足够的图集面积。"""
    x,y,z = center
    a,b,c = (v/2 for v in size)
    bm = bmesh.new()
    corners = [bm.verts.new((x+i*a,y+j*b,z+k*c))
               for k in (-1,1) for i,j in ((-1,-1),(1,-1),(1,1),(-1,1))]
    for face in FACES:
        bm.faces.new([corners[i] for i in face])
    bmesh.ops.bevel(bm,geom=list(bm.edges),offset=bevel,segments=1,affect="EDGES",clamp_overlap=True)
    bm.normal_update()
    bm.verts.index_update()
    verts = [v.co.copy() for v in bm.verts]
    faces = [tuple(v.index for v in f.verts) for f in bm.faces]
    uvs = []
    for face in bm.faces:
        drop = max(range(3),key=lambda i: abs(face.normal[i]))
        axes = ((1,2),(0,2),(0,1))[drop]
        if grain_axis is not None and axes[0] == grain_axis:
            axes = axes[::-1]
        uvs.append([tuple(v.co[i]/uv_scale for i in axes) for v in face.verts])
    bm.free()
    mesh.part(verts,faces,material,uvs=uvs)


def molding(mesh, room, wall, start, end, z, height, depth, material, inset=0):
    if end-start < .035:
        return
    path = [wall_point(room, wall, u, z, inset)[:2] for u in (start,end)]
    small = min(height,depth)*.21
    section = [(-depth/2,z-height/2+small),(-depth/2+small,z-height/2),
               (depth/2-small,z-height/2),(depth/2,z-height/2+small),
               (depth/2,z+height/2-small),(depth/2-small,z+height/2),
               (-depth/2+small,z+height/2),(-depth/2,z+height/2-small)]
    profile(mesh,path,section,material)


def trim_band(mesh, room, wall, z, height, depth, material, inset=0, start=None, end=None):
    axis,_ = WALLS[wall]
    span = xyz(room["size"])[1-axis]/2
    a = -span+.11 if start is None else start
    b = span-.11 if end is None else end
    for lo,hi,c,d in unblocked(a,b,z-height/2,z+height/2,holes_for(room,wall,trim=True)):
        if d-c >= height-.0001:
            molding(mesh,room,wall,lo,hi,z,height,depth,material,inset)


def rug(mesh, center, width, length, turns=False, repeats=1):
    x,y,z = center
    a,b = width/2,length/2
    if turns:
        a,b = b,a
    # 毯面压进地坪，独立的上表面保留织边 UV。
    verts = [(x+i*a,y+j*b,z+k) for k in (-.005,.006)
             for i,j in ((-1,-1),(1,-1),(1,1),(-1,1))]
    mesh.part(verts,[(0,3,2,1),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],
              "RunnerVelvet")
    mesh.group = group = object()
    mesh.groups[-5:] = [group]*5
    uv = [(0,0),(0,repeats),(1,repeats),(1,0)] if turns else [(0,0),(1,0),(1,repeats),(0,repeats)]
    mesh.part(verts[4:],[(0,1,2,3)],"RunnerVelvet",uvs=[uv])
    mesh.group = None


def tube(mesh, points, radius, material, sides=10):
    """沿 3D 折线扫掠圆截面，封口并以长度和弧长展开 UV。"""
    points = [Vector(p) for p in points]
    verts, faces, uvs = [], [], []
    length = 0
    x = None
    for j, p in enumerate(points):
        direction = (points[min(j+1,len(points)-1)]-points[max(j-1,0)]).normalized()
        if x is None:
            reference = Vector((0,0,1)) if abs(direction.z)<.92 else Vector((0,1,0))
            x = direction.cross(reference).normalized()
        else:
            x = (x-direction*x.dot(direction)).normalized()
        y = direction.cross(x)
        prev = length
        if j:
            length += (p-points[j-1]).length
        for i in range(sides):
            angle = math.tau*i/sides
            verts.append(p + radius*(x*math.cos(angle)+y*math.sin(angle)))
            if j:
                k = (i+1)%sides
                a,b = (j-1)*sides,j*sides
                faces.append((a+i,a+k,b+k,b+i))
                s,t = i*math.tau*radius/sides,(i+1)*math.tau*radius/sides
                uvs.append([(s,prev),(t,prev),(t,length),(s,length)])
    faces.extend((tuple(reversed(range(sides))),tuple(range(len(verts)-sides,len(verts)))))
    # Caps use the same disk coordinates independently of the tube orientation.
    cap = [(radius*math.cos(math.tau*i/sides),radius*math.sin(math.tau*i/sides)) for i in range(sides)]
    uvs.extend((cap[::-1],cap))
    mesh.part(verts,faces,material,smooth=True,uvs=uvs)


def rosette(mesh, center, radius, material, face="ceiling"):
    x,y,z = center

    def transform(p):
        u,v,w = p
        if face == "wall":
            return Vector((x+u,y-w,z+v))
        return Vector((x+u,y+v,z-w))

    lathe(mesh,(0,0,0),[(-.006,radius),(.008,radius),(.027,radius*.94),
                       (.052,radius*.83),(.058,radius*.60)],material,sides=32,transform=transform)
    for i in range(8):
        a = i*math.tau/8
        px,py = math.cos(a)*radius*.52,math.sin(a)*radius*.52
        lathe(mesh,(px,py,.04),[(0,radius*.12),(.029,radius*.10),(.058,radius*.045)],
              GILT,sides=8,transform=transform)


def cabinet(mesh, block, trim=GILT, stone_top=False):
    p,s = xyz(block["center"]),xyz(block["size"])
    x,y,z = p
    w,d,h = s
    top = z+h/2
    # 台面覆盖碰撞顶面，框饰退出插槽下方。
    mesh.box((x,y,top-.036),(w,d,.072),DARK_STONE if stone_top else WALNUT,
             bevel=.008,grain_axis=0)
    mesh.box((x,y,z-.0315),(w-.029,d-.033,h-.047),WALNUT,bevel=.009,grain_axis=2)
    for z in (top-.15,top-h+.07):
        mesh.box((x,y,z),(w-.010,d+.009,.042),EDGE,bevel=.006,grain_axis=0)
    n = max(1,round(w/.68))
    for i in range(n):
        u = x + ((i+.5)/n-.5)*w
        mesh.box((u,y-d/2+.012,top-h*.54),(w/n-.063,.042,h*.59),EDGE,bevel=.010)
        mesh.box((u,y-d/2-.011,top-h*.54),(w/n-.125,.018,h*.46),WALNUT,bevel=.005,grain_axis=2)
        mesh.box((u,y-d/2-.018,top-h*.75),(w/n-.146,.017,.017),trim,bevel=.003)


def folios(mesh, x, y, top, angle=0, stack=4):
    theta = math.radians(angle)
    s,c = math.sin(theta),math.cos(theta)

    def place(p):
        return Vector((x+p.x*c-p.y*s,y+p.x*s+p.y*c,top+p.z))
    for i in range(stack):
        offset = .003*i
        mesh.box((offset,-offset,.004+i*.009),(.193,.28,.011),"M1bProgramPaper",
                 bevel=.0015,transform=place)
    mesh.box((.019,.026,.008+stack*.009),(.167,.241,.013),"TicketDeskLeather",
             bevel=.003,transform=place)


def pedestal_table(mesh,x,y,height,radius):
    lathe(mesh,(x,y,0),[(-.005,.114),(.055,.129),(.091,.104),(.152,.058),
                       (.243,.045),(height-.128,.042),(height-.049,.091)],
          WALNUT,sides=20)
    lathe(mesh,(x,y,height),[(-.056,radius-.029),(-.042,radius),(-.015,radius),(.0,radius-.014)],
          WALNUT,sides=24)


def lantern(mesh, glow, room, wall, u, z, inset):
    sconce(mesh,glow,wall,wall_point(room,wall,u,z,inset))
    # 灯罩顶部的铜盖与底座通过两条细弓相连。
    for side in (-1,1):
        tube(mesh,[wall_point(room,wall,u+side*offset,z+height,inset+depth)
                   for offset,height,depth in ((.057,.045,.151),(.104,.077,.15),
                                               (.113,.181,.15),(.098,.235,.152))],
             .008,GILT,8)


def build(buffers, room, config, origin, sources):
    shell,glow = buffers["shell"],buffers["glow"]
    # 公共 finish 先生成默认内装。这里用本线地坪和墙体替换默认样板。
    shell.__init__()
    glow.__init__()
    w,d,h = xyz(room["size"])
    room_id = room["roomId"]
    shell.box((0,0,-.126),(w+.003,d+.003,.25),config["m2fohFloor"],uv_scale=config.get("m2fohFloorRepeat",1.35))
    shell.box((0,0,h+.118),(w+.006,d+.006,.24),CEILING,uv_scale=1.2)
    for wall in WALLS:
        first = len(shell.materials)
        paper = config["wallpaper"]
        wall_shell(shell,room,wall,0,paper,paper_repeat=1.2,wood_repeat=1)
        material_swaps = config.get("m2fohWallSwaps",{}).get(wall,{})
        shell.materials[first:] = [material_swaps.get(m,m) for m in shell.materials[first:]]
        if room_id in {"Room_MEZZ","Room_WCORR","Room_CLOAK"}:
            wall_details(shell,room,wall,0,[],1.0)
            trim_band(shell,room,wall,.806,.07,.091,WALNUT,.041)
            trim_band(shell,room,wall,.868,.023,.117,GILT,.043)
        for lamp in config["m2fohSconces"]:
            if lamp["wall"] == wall:
                inset = lamp.get("inset",0)
                lantern(shell,glow,room,wall,lamp["offset"],lamp["height"],inset)


def staircase(mesh, blocks, direction, carpet=None):
    """梯身按关卡步长封成一个网格，踏面石条和地毯不改变梯段高度。"""
    steps = [(xyz(f["center"]),xyz(f["size"])) for f in blocks]
    x = steps[0][0].x
    half = steps[0][1].x/2-.015
    front_recess = .019
    start = steps[0][0].y-direction*(steps[0][1].y/2-front_recess)
    outline = [(start,-.013)]
    for p,s in steps:
        top = p.z+s.z/2-.032
        outline.extend(((p.y-direction*(s.y/2-front_recess),top),
                        (p.y+direction*(s.y/2+front_recess),top)))
    end = outline[-1][0]
    outline.append((end,-.013))
    count = len(outline)
    vertices = [(x+side*half,y,z) for side in (-1,1) for y,z in outline]
    faces = [tuple(range(count)),tuple(range(count,2*count))]
    faces.extend((i,(i+1)%count,(i+1)%count+count,i+count) for i in range(count))
    mesh.part(vertices,faces,STONE,uv_scale=1.17)
    for p,s in steps:
        top = p.z+s.z/2
        chamfer_box(mesh,(x,p.y,top-.029),(s.x-.009,s.y-.016,.058),
                    STONE,.006,uv_scale=1.17)
        chamfer_box(mesh,(x,p.y-direction*(s.y/2-.005),top-.085),(s.x-.049,.048,.025),
                    DARK_STONE,.004,uv_scale=.85)
        if carpet:
            rug(mesh,(x,p.y,top),carpet,s.y-.028)
    return steps


def handrail(mesh, steps, x, direction, landing_end, wall_mounted=False):
    start,finish = steps[0],steps[-1]
    a,b = start[0],finish[0]
    za,zb = start[1].z/2+a.z,finish[1].z/2+b.z
    nose,bottom = a.y-direction*.13,za
    end = b.y+direction*.14
    if wall_mounted:
        for p,s in steps[1::4]:
            z = p.z+s.z/2+.88
            tube(mesh,[(x-.19,p.y,z-.12),(x-.078,p.y,z-.12),(x,p.y,z)],.022,GILT,8)
        tube(mesh,[(x-.18,nose,bottom+.86),(x,nose,bottom+.86),
                   (x,end,zb+.91),(x,landing_end,zb+1.01)],.042,WALNUT,12)
        return
    rail_z = .91
    tube(mesh,[(x,nose,bottom+rail_z),(x,a.y,bottom+rail_z),(x,b.y,zb+rail_z),
               (x,end,zb+rail_z+.07),(x,landing_end,zb+rail_z+.18)],.056,WALNUT,12)
    for p,s in steps:
        z = p.z+s.z/2
        lathe(mesh,(x,p.y,z),[(-.045,.055),(.05,.056),(.102,.037),(.29,.029),
                              (.39,.043),(.52,.039),(.71,.029),(.86,.042),(.933,.047)],
              GILT,sides=12)
    for y,z in ((nose,bottom),(landing_end,zb+.18)):
        lathe(mesh,(x,y,z),[(-.057,.089),(.093,.089),(.138,.066),(.74,.057),
                            (.86,.079),(.943,.082),(1.018,.022)],WALNUT,sides=16)
