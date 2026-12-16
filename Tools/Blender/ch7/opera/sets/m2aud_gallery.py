"""楼座的栏口、深色格顶和引座员柜台。"""
import math
from geometry import WALLS, openings, xyz
from interiors import holes_for, lathe, rail
from sets.m2aud_common import (CEILING, CLOTH, ENAMEL, GILT, WALNUT, carpet, seat_skin, STONE,
                              practical, tube, wall_band, wall_panel)


def build(buffers, room, config, origin, sources):
    shell, glow = buffers["shell"], buffers["glow"]
    w, length, h = xyz(room["size"])
    shell.box((0,0,h+.108),(w+.034,length+.025,.24),CEILING,uv_scale=1.2)
    carpet(shell,(.05,.04),(.97,13.49),10,angle=90)
    for wall,(axis,_) in WALLS.items():
        for z,height,inset,depth,mat in ((.144,.130,.012,.055,WALNUT),
                                         (.783,.111,.014,.081,WALNUT),(.865,.023,.037,.080,GILT),
                                         (h-.315,.053,.046,.106,WALNUT),
                                         (h-.255,.028,.076,.132,GILT),
                                         (h-.145,.142,.067,.155,CEILING),
                                         (h-.046,.026,.102,.177,GILT)):
            wall_band(shell,room,wall,z,height,inset,depth,mat)
        if axis==1:
            muntins(shell,room,wall)
    for u in (-5.93,-3.95,-1.98,0,1.98,3.95,5.93):
        shell.box((u,0,h-.067),(.131,2.558,.170),WALNUT,bevel=.020,grain_axis=1)
        shell.box((u,0,h-.153),(.038,2.473,.025),GILT,bevel=.006)
    for y in (-1.324,1.324):
        shell.box((0,y,h-.079),(w-.464,.145,.252),WALNUT,bevel=.018,grain_axis=0)
        shell.box((0,y,h-.208),(w-.533,.037,.026),GILT,bevel=.006)
    for u in (-4.94,-2.965,-.99,.99,2.965,4.94):
        for y in (-.637,.637):
            shell.box((u,y,h-.028),(1.68,1.103,.065),CEILING,bevel=.020,uv_scale=1.2)

    east_panel(shell,w/2)
    paving(shell)
    capitals(shell)
    rail(shell,room,"North",False,1.0)
    for lamp in config["practicals"]:
        wall = lamp["wall"]
        practical(shell,glow,wall,lamp["offset"],lamp["height"],
                  xyz(room["size"])[WALLS[wall][0]]/2)
    desk = next(f for f in room["fixtures"] if f["id"]=="UsherDesk")
    usher_details(shell,room,desk)
    row = next(f for f in room["fixtures"] if f["id"]=="GalleryRow")
    x,y,_ = xyz(row["center"])
    w,d,h = xyz(row["size"])
    count = round(w/.56)
    pitch = w/count
    for i in range(count):
        u = x-w/2+(i+.5)*pitch
        cushion(shell,u,y-d/2,pitch)
        # Raised seat welt, an arched back seam and separated apron panels.
        tube(shell,[(u+a,y+d/2+.002,h-.029) for a in (-pitch*.437,pitch*.437)],.008,WALNUT,
             guide=(0,1,0))
        tube(shell,[(u+a,y-d/2+.095,b) for a,b in
                    ((-.208,.494),(-.225,.774),(-.185,.804),(0,.819),
                     (.185,.804),(.225,.774),(.208,.494))],.009,GILT,guide=(0,1,0))
        shell.box((u,y+d/2+.004,.279),(pitch-.042,.033,.19),WALNUT,bevel=.014,grain_axis=2)
        if i%2==0:
            shell.box((u-pitch*.5,y+d/2+.016,.247),(.034,.044,.362),ENAMEL,bevel=.006)
    # Keep the sill below the beam and the actuator. Shoulders outside the reveal.
    for z,depth,t,mat in ((.361,.225,.107,WALNUT),(.422,.243,.028,GILT),(.463,.257,.054,ENAMEL)):
        shell.box((-3.876,1.423,z),(1.97+depth,depth,t),mat,bevel=.006,grain_axis=0)
    for u in (-5.416,-2.584):
        shell.box((u,1.469,1.614),(.098,.127,2.361),ENAMEL,bevel=.009)
        shell.box((u,1.398,1.66),(.036,.028,2.18),GILT,bevel=.004)
    for z,t,mat in ((2.836,.132,WALNUT),(2.921,.042,GILT)):
        shell.box((-4,1.427,z),(3.16-t,.218-t*.4,t),mat,bevel=.007,grain_axis=0)


def muntins(mesh,room,wall):
    sign = WALLS[wall][1]
    radius = xyz(room["size"]).y/2
    holes = holes_for(room,wall,trim=True)
    for x in (-6.35,-5.45,-4.45,-3.50,-2.55,-1.60,-.65,.30,1.25,2.20,3.15,4.10,5.05,6.00,6.76):
        if not any(a-.05<x<b+.05 and c<3.3 and d>.94 for a,b,c,d in holes):
            mesh.box((x,sign*(radius-.012),2.139),(.027,.044,2.405),WALNUT,bevel=.006,grain_axis=2)
            mesh.box((x,sign*(radius-.049),2.141),(.009,.037,2.353),GILT,bevel=.002)
        if not any(a-.09<x<b+.09 and c<.738 and d>.214 for a,b,c,d in holes):
            wall_panel(mesh,wall,radius,x-.35,x+.35,.269,.686,WALNUT)
    if wall=="North":
        for x in (-5.57,-2.43):
            mesh.box((x,radius-.020,1.566),(.090,.089,2.453),WALNUT,bevel=.015,grain_axis=2)



def cushion(mesh,u,rear,pitch):
    # Inset velvet inside the brass welt. Leave the walking face of the apron untouched.
    seat_skin(mesh,(u,.645,-rear-.105),(pitch-.167,.282,.041),CLOTH,.047,.01,upright=True)
    for side in (-1,1):
        lathe(mesh,(0,0,0),[(0,.016),(.013,.019),(.019,.012)],GILT,10,
              transform=lambda v:(u+side*.087-v[0],rear+.121+v[2],.652+v[1]))


def paving(mesh):
    # Two widths of stone between the carpet and the seats / window.
    for sign,edge in ((1,1.394),(-1,.857)):
        inner = .04+sign*.493
        for step,width,mat in ((.046,.087,ENAMEL),(.104,.016,GILT)):
            mesh.box((.05,inner+sign*step,.0005),(13.49,width,.019),mat)
        lo = inner+sign*.124
        hi = sign*edge
        for i in range(15):
            x = .05+(i-7)*.899
            mesh.box((x,(lo+hi)/2,-.003),(.885,abs(hi-lo),.028),STONE,
                     bevel=.005,uv_scale=1.2)
            if sign > 0:
                def rotated(v):
                    a,b,z = v
                    return (x+.707107*(a-b),1.015+.707107*(a+b),z)
                for size,z,mat in ((.138,.009,ENAMEL),(.065,.0115,GILT)):
                    mesh.box((0,0,z),(size,size,.009),mat,transform=rotated)


def capitals(mesh):
    # Bracket the transverse beams. Keep the sightline through the north window clear.
    for x in (-5.93,-3.95,-1.98,0,1.98,3.95,5.93):
        for sign in (-1,1):
            if sign > 0 and x == -3.95:
                continue  # Overhead clearance at the follow spot.
            for z,w,d,h,mat in ((3.215,.127,.134,.272,WALNUT),(3.112,.169,.161,.042,GILT),
                                (3.379,.205,.204,.101,ENAMEL),(3.446,.244,.245,.039,GILT)):
                mesh.box((x,sign*(1.486+.031*(z-3.11)-d/2),z),(w,d,h),mat,bevel=.007)
            tube(mesh,[(x,sign*y,z) for y,z in
                       ((1.39,3.14),(1.318,3.18),(1.276,3.285),(1.219,3.387),
                        (1.132,3.465),(.994,3.53),(.912,3.648))],.037,WALNUT,8,guide=(1,0,0))
            for dx in (-.032,.032):
                tube(mesh,[(x+dx,sign*y,z) for y,z in
                           ((1.374,3.148),(1.297,3.20),(1.25,3.32),(1.144,3.452),
                            (.98,3.52),(.912,3.638))],.009,GILT,6,guide=(1,0,0))
    for x in (-5.416,-2.584):
        for z in (.538,2.698):
            mesh.box((x,1.423,z),(.155,.142,.116),WALNUT,bevel=.014)
            mesh.box((x,1.404,z+.012),(.189,.121,.023),GILT,bevel=.005)



def curve(points):
    """Sample each span of a Catmull-Rom spline, preserving both attachment points."""
    pts = [points[0],*points,points[-1]]
    for i in range(len(points)-1):
        for t in (0,.2,.4,.6,.8):
            yield tuple(b+.5*t*((c-a)+t*((2*a-5*b+4*c-d)+t*(3*b-3*c+d-a)))
                        for a,b,c,d in zip(*pts[i:i+4]))
    yield points[-1]


def east_panel(mesh,radius):
    """Silk fan on blue lacquer. The flutes are folded in depth at every rib."""
    def front(u,z,d):
        return (radius-d,-u,z)
    def boss(u,z,d,r,mat):
        lathe(mesh,(0,0,0),[(0,r),(.014,r),(.023,r*.84)],mat,24 if r>.07 else 12,
              transform=lambda v:front(u+v[0],z+v[1],d+v[2]))
    def cord(points,r,mat=GILT):
        tube(mesh,points,r,mat,8,guide=(1,0,0))
    for w,h,d,mat in ((2.458,2.118,.032,WALNUT),(2.269,1.969,.049,GILT),
                      (2.214,1.913,.061,"GalleryInk")):
        mesh.box(front(0,2.099,d-.020),(.040,w,h),mat,bevel=.008)
    for side in (-1,1):
        mesh.box(front(side*1.17,2.1,.043),(.107,.086,2.168),ENAMEL,bevel=.014)
        for z in (1.217,2.973):
            boss(side*1.026,z,.057,.042,GILT)
    for z in (1.025,3.179):
        mesh.box(front(0,z,.048),(.126,2.526,.09),WALNUT,bevel=.013)
        mesh.box(front(0,z,.114),(.018,2.401,.024),GILT,bevel=.004)
    pivot = 1.55
    def ray(angle,length,d):
        return front(length*math.sin(angle),pivot+length*math.cos(angle),d)
    n = 13
    step = math.radians(128/n)
    # One continuous folded skin. The decorative stripe shares its edge
    # vertices with the silk, including the ridges between adjacent folds.
    radii = (.354,.424,.94,1.024,1.155)
    bands = ("GallerySilk","GalleryJade","GallerySilk","GalleryJade")
    verts,faces,materials = [],[],[]
    for i in range(2*n+1):
        a = (i-n)*step/2
        for d in (.056,.089):
            verts.extend(ray(a,r*(1+.046*(i%2)),d+.021*(i%2)) for r in radii)
    def face(indices,mat="GalleryJade"):
        faces.append(indices)
        materials.append(mat)
    stride = 2*len(radii)
    for i in range(2*n):
        back = i*stride
        fore = back+len(radii)
        for j,mat in enumerate(bands):
            a,b = back+j,fore+j
            face((a,a+1,a+stride+1,a+stride))
            face((b,b+stride,b+stride+1,b+1),mat)
            if i == 0:
                face((a,b,b+1,a+1))
            if i == 2*n-1:
                face(tuple(v+stride for v in (a,a+1,b+1,b)))
        face((back,back+stride,fore+stride,fore))
        face(tuple(v+len(radii)-1 for v in (back,fore,fore+stride,back+stride)))
    mesh.part(verts,faces,"GalleryJade")
    mesh.materials[-len(faces):] = materials
    for i in range(n):
        angle = (i-n/2)*step
        cord([ray(angle,1.155,.091),ray(angle+.5*step,1.207,.112),
              ray(angle+step,1.155,.091)],.012)
        _,y,z = ray(angle+.5*step,.83,.105)
        boss(-y,z,.099,.032,GILT)
    for i in range(n+1):
        a = (i-n/2)*step
        cord([ray(a,.098,.084),ray(a,.362,.108),ray(a,1.159,.094)],.013 if 0<i<n else .025)
    boss(0,pivot,.094,.146,GILT)
    boss(0,pivot,.115,.102,ENAMEL)
    boss(0,pivot,.135,.052,GILT)
    for sign in (-1,1):
        path = [(.119,1.526),(.362,1.36),(.597,1.336),(.805,1.394),(.92,1.527),
                (.911,1.63),(.817,1.655),(.78,1.595),(.823,1.549)]
        cord([front(sign*x,z,.081) for x,z in curve(path)],.015)
        boss(sign*.823,1.549,.069,.03,GILT)
        cord([front(sign*x,z,.077) for x,z in
              curve([(.283,1.417),(.499,1.467),(.634,1.53),(.689,1.624)])],.01)


def desk_top(mesh,room,x,y):
    lintel_left,_,_,_,frame,_ = next(h for h in openings(room,"North") if h[-1]=="windows")
    front,back = y-.4265,y+.3945
    left,right = x-.501,x+.501
    notch_left,notch_right = lintel_left-frame-.016,lintel_left+.015
    notch_depth = xyz(room["size"]).y/2-.067
    # 台面的后沿按窗框深度留缺口，两侧仍有完整座位采样面。
    shape = [(left,front),(right,front),(right,back),(notch_right,back),
             (notch_right,notch_depth),(notch_left,notch_depth),(notch_left,back),(left,back)]
    bevel = [(1,1),(-1,1),(-1,-1),(1,-1),(1,-1),(-1,-1),(-1,-1),(1,-1)]
    verts = [(u+du*b,v+dv*b,z) for z,b in ((.902,.007),(.909,0),(.943,0),(.950,.007))
             for (u,v),(du,dv) in zip(shape,bevel)]
    faces = [tuple(reversed(range(8))),tuple(range(24,32))]
    for ring in range(3):
        start=ring*8
        faces.extend((start+i,start+(i+1)%8,start+8+(i+1)%8,start+8+i) for i in range(8))
    mesh.part(verts,faces,WALNUT,uvs=[[(verts[i][1],verts[i][0]+verts[i][2]) for i in f]
                                   for f in faces])


def usher_details(mesh,room,desk):
    x,y,_ = xyz(desk["center"])
    # 窗边只保留架空的薄台面。柜体退到窗前，台顶仍与接力棒插槽共高。
    desk_top(mesh,room,x,y)
    mesh.box((x-.012,y-.079,.445),(.952,.695,.898),WALNUT,bevel=.012,grain_axis=2)
    mesh.box((x-.292,y+.337,.431),(.367,.143,.855),WALNUT,bevel=.014,grain_axis=2)
    # 台面中央留给接力棒插槽，柜左沿留一叠空白票套。
    mesh.box((x,y-.431,.447),(.791,.036,.372),ENAMEL,bevel=.012)
    mesh.box((x,y-.452,.607),(.732,.036,.037),WALNUT,bevel=.008,grain_axis=0)
    mesh.box((x-.345,y+.045,.960),(.164,.204,.027),"TicketDeskLeather",bevel=.007)
    for i in range(3):
        mesh.box((x-.351+i*.007,y+.045+i*.004,.978+i*.007),(.131,.159,.013),
                 "ScorePaper",bevel=.002)
    mesh.box((x+.36,y+.054,.959),(.122,.251,.025),"m2audCanvas",bevel=.006)
    mesh.box((x+.01,y-.469,.526),(.159,.036,.032),GILT,bevel=.007)
    # 最西侧座椅留着折好的旧披肩，丝绒表面还有压痕。
    mesh.box((-5.17,-1.17,.460),(.250,.322,.024),"m2audShawl",bevel=.011,uv_scale=.42)
    mesh.box((-5.19,-1.11,.478),(.213,.138,.018),"m2audShawl",bevel=.007,uv_scale=.42)
