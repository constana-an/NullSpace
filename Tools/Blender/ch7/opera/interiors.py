"""按关卡洞口和碰撞重排参考地图的包厢内装。"""
import math

from mathutils import Vector

from geometry import WALLS, openings, profile, unblocked, xyz

WALNUT = "BoxInteriorWalnut"
EDGE = "GalleryWalnut"
GILT = "BoxFasciaGilt"
PLASTER = "BoxInteriorPlaster"
CLOTH = "BoxSeatVelvet"
PAPER = "Damask"
STONE = "LandingLimestone"


def point(axis, normal, u, z):
    return (normal, u, z) if axis == 0 else (u, normal, z)


def holes_for(room, wall, trim=False):
    holes = []
    for a, b, c, d, frame, kind in openings(room, wall):
        pad = max(.10, frame) + (.10 if trim else 0)
        holes.append((a-pad, b+pad, c-pad if kind == "windows" else c, d+pad))
    return holes


def wall_offset(u, span, bend, holes):
    if not bend:
        return 0
    distances = [max(a-u, u-b, 0) for a, b, _, _ in holes]
    fade = min(1, min(distances, default=1) / .45)
    return bend * (1 - (u/span)**2) * fade


def wall_shell(mesh, room, wall, bend, paper):
    axis, sign = WALLS[wall]
    half = xyz(room["size"]) / 2
    span, height = half[1-axis], 2 * half.z
    thickness = room.get("wallThickness", .25)
    holes = holes_for(room, wall)
    # 每面墙各自闭合，角部由另一方向墙的端头遮住深度。
    span += .003 if axis == 0 else 0
    us = {-span, span}
    zs = {0, .142, .78, .842, height - .34, height - .265, height}
    for a, b, c, d in holes:
        us.update((max(-span, a), min(span, b)))
        zs.update((max(0, c), min(height, d)))
    if bend:
        us.update(-span + 2 * span * i / 40 for i in range(1, 40))
    us = sorted(x for x in us if -span <= x <= span)
    zs = sorted(z for z in zs if 0 <= z <= height)
    cells = {(i, j) for i in range(len(us)-1) for j in range(len(zs)-1)
             if not any(a < (us[i]+us[i+1])/2 < b and c < (zs[j]+zs[j+1])/2 < d
                        for a, b, c, d in holes)}

    def place(i, j, depth):
        u, z = us[i], zs[j]
        inner = half[axis] - wall_offset(u, span, bend, holes)
        return point(axis, sign * (inner + depth), u, z)

    def quad(verts, finish, scale):
        if (axis == 0) == (sign == 1):
            verts.reverse()
        mesh.part(verts, [(0, 1, 2, 3)], finish, scale)

    mesh.group = object()
    for i, j in sorted(cells):
        z = (zs[j] + zs[j+1]) / 2
        finish = (EDGE if z < .142 or .78 < z < .842 else
                  WALNUT if z < .78 else paper if z < height - .34 else
                  GILT if z < height - .265 else PLASTER)
        ij = [(i,j), (i+1,j), (i+1,j+1), (i,j+1)]
        inner = [place(u, v, 0) for u, v in ij]
        outer = [place(u, v, thickness) for u, v in ij]
        quad(inner.copy(), finish, 1.20 if finish == paper else .85)
        quad(outer[::-1], PLASTER, 1)
        for k, neighbor in enumerate(((i,j-1),(i+1,j),(i,j+1),(i-1,j))):
            if neighbor not in cells:
                nxt = (k + 1) % 4
                quad([inner[nxt], inner[k], outer[k], outer[nxt]], WALNUT, .7)
    mesh.group = None


def wall_details(mesh, room, wall, bend, lamps, paper):
    axis, sign = WALLS[wall]
    half = xyz(room["size"]) / 2
    span, height = half[1-axis], 2 * half.z
    holes = holes_for(room, wall, trim=True)
    wall_holes = holes_for(room, wall)

    def at(u, z, inset):
        setback = wall_offset(u, span, bend, wall_holes)
        return point(axis, sign * (half[axis] - inset - setback), u, z)

    def molding(u0, u1, z, h, finish, inset, depth):
        segments = max(1, math.ceil((u1-u0)/.24)) if bend else 1
        line = [at(u0+(u1-u0)*i/segments, z, inset)[:2] for i in range(segments+1)]
        if (axis == 0) == (sign == 1):
            line.reverse()
        section = [(-depth*.48,z-h*.36),(-depth*.22,z-h/2),(depth*.22,z-h/2),
                   (depth*.48,z-h*.36),(depth*.48,z+h*.36),(depth*.22,z+h/2),
                   (-depth*.22,z+h/2),(-depth*.48,z+h*.36)]
        profile(mesh, line, section, finish, .65)

    for z, h, finish, inset, depth in (
            (.083,.12,EDGE,.011,.034), (.156,.027,GILT,.014,.036),
            (.775,.060,WALNUT,.020,.055), (.824,.027,GILT,.021,.052),
            (height-.324,.047,EDGE,.035,.083),
            (height-.262,.039,GILT,.049,.106),
            (height-.186,.115,PLASTER,.045,.102),
            (height-.098,.035,GILT,.067,.148),
            (height-.053,.047,PLASTER,.083,.181)):
        for a, b, c, d in unblocked(-span+.095,span-.095,z-h/2,z+h/2,holes):
            if b-a > .06 and d-c >= h-.0001:
                molding(a,b,z,h,finish,inset,depth)
    for a,b,c,d in unblocked(-span+.13,span-.13,.23,.701,holes):
        if d-c < .40 or b-a < .40:
            continue
        count = max(1, round((b-a)/.72))
        for i in range(count):
            l, r = a+(b-a)*i/count+.046, a+(b-a)*(i+1)/count-.046
            for u in (l,r):
                size = point(axis,.022,.023,.44)
                mesh.box(at(u,.465,.010),size,EDGE,bevel=.004,uv_scale=.6)
            for z in (.233,.697):
                molding(l-.014,r+.014,z,.021,EDGE,.010,.025)
    # 壁布用细金线分幅，开口和门牌区域保持空白。
    for a,b,c,d in unblocked(-span+.165,span-.165,.92,height-.46,holes):
        if b-a < .49 or d-c < .32:
            continue
        count = max(1, round((b-a)/1.32))
        for i in range(count+1):
            u = a + .045 + (b-a-.09) * i/count
            mesh.box(at(u,(c+d)/2,.006),point(axis,.014,.012,d-c-.06),
                     GILT,bevel=.002,uv_scale=.55)
        if d-c > .70:
            for z in (c+.031,d-.031):
                molding(a+.045,b-.045,z,.014,GILT,.011,.018)

    for lamp in lamps:
        if lamp["wall"] == wall:
            yield at(lamp["offset"], lamp["height"], 0)


def slab(mesh, room, style):
    w, length, height = xyz(room["size"])
    floor = "Parquet" if style == "box" else STONE
    mesh.box((0,0,-.126),(w+.003,length+.003,.25),floor,uv_scale=1.5)
    mesh.box((0,0,height+.12),(w+.007,length+.007,.24),PLASTER,uv_scale=1.25)
    # 铺毯嵌边有专用 UV，保留团花和纵向织边。
    width, depth = (w-.74,length-.84) if style == "corridor" else (w-.54,length-.54)
    x, y = width/2, depth/2
    verts = [(-x,-y,.0006),(x,-y,.0006),(x,y,.0006),(-x,y,.0006)]
    repeats = max(1, round(depth/max(width,.1)*.62))
    mesh.part(verts,[(0,1,2,3)],"RunnerVelvet",uvs=[[(0,0),(1,0),(1,repeats),(0,repeats)]])
    if style == "corridor":
        for y in [i*.9 for i in range(-int(length/1.8),int(length/1.8)+1)]:
            mesh.box((0,y,height-.072),(w-.29,.085,.145),PLASTER,bevel=.025)
            mesh.box((0,y,height-.145),(w-.410,.041,.021),GILT,bevel=.007)
    for side in (-1,1):
        mesh.box((side*(w/2-.159),0,height-.135),(.046,length-.316,.047),GILT,bevel=.008)
        mesh.box((0,side*(length/2-.161),height-.135),(w-.365,.043,.047),GILT,bevel=.007)


def rail(mesh, room, wall):
    axis, sign = WALLS[wall]
    half = xyz(room["size"]) / 2
    for a,b,c,_,frame,kind in openings(room,wall):
        if kind != "windows" or c < .55:
            continue
        setback = max(frame,.10)
        u0, u1 = a-setback, b+setback
        top = c-setback-.111
        n = sign * (half[axis]-.015)
        line = [point(axis,n,u0,0)[:2],point(axis,n,u1,0)[:2]]
        if (axis == 0) == (sign == 1):
            line.reverse()
        profile(mesh,line,[(-.04,top-.085),(-.05,top-.033),(-.036,top),
                            (.044,top),(.055,top-.03),(.05,top-.085)],WALNUT,.8)
        profile(mesh,line,[(-.033,top-.096),(-.044,top-.089),
                           (.055,top-.089),(.05,top-.103)],GILT,.75)
        count = max(2, round((u1-u0)/.40))
        for i in range(count):
            u = u0 + (u1-u0)*(i+.5)/count
            mesh.box(point(axis,sign*(half[axis]-.020),u,top-.175),
                     point(axis,.053,.075,.177),GILT,bevel=.013)


def fixture(mesh, block):
    center, size = xyz(block["center"]), xyz(block["size"])
    top = center.z + size.z/2
    # 带盖木柜的顶面和支架分开，盖板上方留出运行时插槽空间。
    mesh.box((center.x,center.y,top-.04),(size.x,size.y,.08),WALNUT,bevel=.006,uv_scale=.55)
    body = Vector((size.x-.034,size.y-.039,size.z-.069))
    mesh.box((center.x,center.y,center.z-.038),body,WALNUT,bevel=.009,uv_scale=.62)
    for z in (top-.165, .112):
        mesh.box((center.x,center.y-size.y/2+.014,z),
                 (size.x-.064,.032,.036),EDGE,bevel=.007)
    for side in (-1,1):
        mesh.box((center.x+side*(size.x/2-.059),center.y-size.y/2+.015,top/2),
                 (.034,.035,top-.34),EDGE,bevel=.005)


def lathe(mesh, center, rings, mat, sides=24):
    cx,cy,cz = center
    verts = [(cx+r*math.cos(i*math.tau/sides),cy+r*math.sin(i*math.tau/sides),cz+z)
             for z,r in rings for i in range(sides)]
    faces = [tuple(reversed(range(sides)))]
    for k in range(len(rings)-1):
        faces.extend((k*sides+i,k*sides+(i+1)%sides,(k+1)*sides+(i+1)%sides,(k+1)*sides+i)
                     for i in range(sides))
    faces.append(tuple(range(len(verts)-sides,len(verts))))
    mesh.part(verts,faces,mat,uv_scale=.4,smooth=True)


def sconce(shell, glow, wall, anchor):
    axis, sign = WALLS[wall]
    n, u, z = anchor[axis], anchor[1-axis], anchor[2]
    at = lambda inset, along, height: point(axis,n-sign*inset,u+along,z+height)
    shell.box(at(.016,0,0),point(axis,.046,.19,.35),GILT,bevel=.020,uv_scale=.4)
    shell.box(at(.076,0,-.109),point(axis,.150,.063,.066),GILT,bevel=.020)
    shell.box(at(.144,0,-.052),point(axis,.048,.056,.153),GILT,bevel=.015)
    lathe(shell,at(.15,0,.012),[(0,.049),(.019,.080),(.043,.087),(.054,.076)],GILT)
    lathe(glow,at(.15,0,.063),[(0,.065),(.045,.082),(.141,.110),(.161,.109)],"LandingLamp")
    lathe(shell,at(.15,0,.227),[(0,.110),(.013,.113),(.023,.102)],GILT)


def chair(mesh, base, yaw, cloth):
    """按参考包厢椅的绒面、弧背和胡桃木接合重排。椅子靠墙成组。"""
    a = math.radians(yaw)
    x,y,z = base
    def place(p):
        return Vector((x+math.cos(a)*p.x-math.sin(a)*p.y,
                       y+math.sin(a)*p.x+math.cos(a)*p.y,z+p.z))

    frame = []
    for side in (-1,1):
        for depth in (-1,1):
            frame.append(( (side*.192,depth*.174,.215),(.055,.057,.428),.012 ))
        frame.append(( (side*.218,-.086,.549),(.050,.052,.280),.008 ))
        frame.append(( (side*.225,-.026,.690),(.073,.344,.055),.015 ))
    frame.insert(0,((0,0,.408),(.473,.431,.087),.022))
    frame.append(((0,-.208,.668),(.446,.061,.527),.027))
    for center,size,bevel in frame:
        mesh.box(center,size,WALNUT,bevel=bevel,transform=place)
    mesh.box((0,.014,.461),(.429,.408,.081),cloth,bevel=.034,transform=place,uv_scale=.7)
    mesh.box((0,-.169,.701),(.376,.043,.421),cloth,bevel=.018,transform=place,uv_scale=.7)
    mesh.box((0,-.238,.691),(.358,.038,.388),cloth,bevel=.017,transform=place,uv_scale=.7)


def side_table(mesh, x, y, angle):
    c = (x,y,.0006)
    lathe(mesh,c,[(0,.113),(.024,.127),(.041,.102),(.057,.058),(.12,.043),
                  (.23,.027),(.351,.030),(.436,.062),(.465,.148),(.50,.161)],WALNUT)
    # 两件叠放的空白节目册与搁在其上的折扇。
    for k, m in enumerate((CLOTH, "Ivory")):
        mesh.box((x-.028+k*.024,y-.021+k*.022,.507+k*.015),(.19,.131,.016),m,bevel=.003)
    pivot = (x+.015,y+.021)
    rim = [(pivot[0]+.111*math.cos(math.radians(angle+i*8)),
            pivot[1]+.111*math.sin(math.radians(angle+i*8))) for i in range(13)]
    outline = [pivot,*rim]
    verts = [(u,v,.525) for u,v in outline]
    verts.extend((u,v,.530 if i==0 else .542+.004*(i%2))
                 for i,(u,v) in enumerate(outline))
    count = len(outline)
    mesh.group = object()
    mesh.part(verts,[tuple(reversed(range(count)))]+[
        (i,(i+1)%count,(i+1)%count+count,i+count) for i in range(count)],
        WALNUT,uv_scale=.27)
    for i in range(1,count-1):
        mesh.part(verts,[(count,count+i,count+i+1)],
                  "Damask" if i%2 else "BoxSeatWelt",uv_scale=.15)
    mesh.group = None


def finish(shell, glow, room, config):
    style = config["finish"]
    bend = config.get("corridorBend", 0)
    paper = config.get("wallpaper", PAPER)
    lamps = config.get("sconces", [])
    slab(shell, room, style)
    lamp_places = []
    for wall in WALLS:
        wall_bend = bend if wall in ("East","West") else 0
        wall_shell(shell,room,wall,wall_bend,paper)
        placements = [lamp for lamp in lamps if lamp["wall"] == wall]
        for anchor in wall_details(shell,room,wall,wall_bend,placements,paper):
            if config.get("sourceSconces"):
                lamp_places.append((wall,anchor))
            else:
                sconce(shell,glow,wall,anchor)
        if style == "box":
            rail(shell,room,wall)
    replacements = set(config.get("fixtureFinishes", []))
    for block in room.get("fixtures", []):
        if block["id"] in replacements:
            fixture(shell,block)
    for placement in config.get("chairs", []):
        chair(shell,[*placement[:2],.0006],placement[3],CLOTH)
    for table in config.get("tables", []):
        side_table(shell,*table)
    return lamp_places
