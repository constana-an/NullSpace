"""舞台台口内侧、固定幕条、工作桥和台板。"""

import math

from geometry import WALLS, profile, unblocked, xyz
from mathutils import Vector
from interiors import holes_for, lathe
from sets.m3stage_common import (CAST, CEILING, ENAMEL, GILT, IRON, LINEN, MASONRY, METAL,
                                  OAK, STONE, VELVET, WALNUT, band, pose, rod, tube, wall)

# 顶棚为两片月景的侧撑和框边保留上方净空。
FLY_HEADROOM = ((-5.918,-2.082,4.222,4.783),
                (2.082,5.918,4.222,4.783))


def build(buffers, room, config, origin, sources):
    shell = buffers["shell"]
    deck(shell)
    for side, (axis, sign) in WALLS.items():
        edge = xyz(room["size"])[axis]/2
        pocket = ((-2.46,2.46,-.016,4.15),) if side=="North" else ()
        inner=edge+.014 if axis==1 else edge-.014
        wall_mat = "m3stageBacking" if side=="North" else MASONRY
        wall(shell,room,side,inner,edge+.225,wall_mat,extra_holes=pocket,
             span_add=.055 if axis==0 else 0)
        if pocket:
            # 画门舞美保留在关卡面；凹进去的背衬仍按原门洞裁切。
            backing = dict(room,size=dict(room["size"], x=4.938, y=4.141))
            wall(shell,backing,side,edge+.133,edge+.214,"m3stageBacking")
    proscenium(shell,room)
    entrance_reveal(shell)
    plinths(shell)
    fly_structure(shell)
    masking(shell)
    for side in ("West","East"):
        side_wall(shell,room,side)
    working_corner(shell,-1)
    working_corner(shell,1)
    stand = next(f for f in room["fixtures"] if f["id"]=="MoonStand")
    center,size = xyz(stand["center"]),xyz(stand["size"])
    # 帽板收在插槽底板下面，保持盒顶标高。
    shell.box((center.x,center.y,.465),(size.x-.039,size.y-.022,.935),WALNUT,bevel=.018,grain_axis=2)
    shell.box((center.x,center.y, .960),(size.x,size.y,.054),WALNUT,bevel=.010,grain_axis=0)
    shell.box((center.x,center.y+.297,.125),(.685,.045,.107),CAST,bevel=.012)
    shell.box((center.x,center.y+.297,.805),(.642,.041,.026),GILT,bevel=.005)


def deck(mesh):
    # 三件升降幕景最低位由齐平的橡木台板支撑。
    scenery_foot = ((-1.825,1.763,4.910,4.950),)
    for a,b,c,d in unblocked(-12.018,12.026,-5.042,5.153,scenery_foot):
        mesh.box(((a+b)/2,(c+d)/2,-.091),(b-a,d-c,.182),OAK,grain_axis=1)
    for a,b,c,d in unblocked(-12.07,12.058,-5.056,5.077,FLY_HEADROOM):
        mesh.box(((a+b)/2,(c+d)/2,11.102),(b-a,d-c,.204),CEILING)
    for a,b,c,d in FLY_HEADROOM:
        mesh.box(((a+b)/2,(c+d)/2,11.186),(b-a+.043,d-c+.023,.107),CEILING,bevel=.006)


def proscenium(mesh, room):
    # 延续池座 x=±5.88 的拱脚与青釉竖带。收边跨过南墙右侧的既有门洞时走门楣以上。
    for side in (-1,1):
        x = side*5.88
        for y,z,w,d,h,material in [
            (-4.82,2.72,.66,.40,5.45,STONE),(-4.60,2.96,.39,.122,4.02,ENAMEL),
            (-4.69,.356,.94,.58,.735,WALNUT),(-4.65,.748,.934,.61,.142,STONE),
            (-4.57,.820,.74,.28,.062,GILT),(-4.811,5.296,.99,.47,.325,STONE),
            (-4.65,5.472,1.06,.60,.067,GILT),(-4.86,5.111,.82,.369,.081,WALNUT),
        ]:
            mesh.box((x+(.22 if side>0 and z<.90 else 0),y,z),(w,d,h),material,
                     bevel=min(.034,h*.24),uv_scale=1.2)
        for dx in (-.135,.135):
            mesh.box((x+dx,-4.533,2.973),(.016,.029,3.908),GILT,bevel=.006)
    # 由压边石、木线和窄金线构成闭合压券。截面沿拱形坡度转向。
    for r0,r1,t0,t1,y0,y1,spring,mat in (
        (5.54,6.251,1.87,2.47,-4.995,-4.613,5.383,STONE),
        (5.61,6.045,1.98,2.34,-4.636,-4.535,5.406,WALNUT),
        (5.65,5.70,2.03,2.065,-4.570,-4.498,5.424,GILT),
        (5.99,6.07,2.338,2.412,-4.646,-4.548,5.395,GILT),
    ):
        vertices,faces = [],[]
        count=52
        for j in range(count+1):
            a=math.pi*j/count
            vertices.extend((r*math.cos(a),y,spring+t*math.sin(a)) for r,t,y in
                            ((r0,t0,y0),(r1,t1,y0),(r1,t1,y1),(r0,t0,y1)))
        for j in range(count):
            i=j*4
            faces.extend((i+s,i+(s+1)%4,i+4+(s+1)%4,i+4+s) for s in range(4))
        mesh.part(vertices,[*faces,(3,2,1,0),tuple(range(count*4,count*4+4))],
                  mat,uv_scale=1.2,smooth=False)

    # 固定防火挡板沿半拱内侧分片，徽记留在墙面中央，穿过暗色铁板的画面能看到暖色反光。
    door_cuts=holes_for(room,"South",trim=True)
    for side in (-1,1):
        for index in range(5):
            x=side*(1.244+index*.876)
            top=5.28+1.8*math.sqrt(1-((x+side*.419)/5.55)**2)
            for a,b,c,d in unblocked(x-.414,x+.414,.115,top,door_cuts):
                if b-a<.12 or d-c<.18:
                    continue
                mesh.box(((a+b)/2,-4.999,(c+d)/2),(b-a,.072,d-c),IRON,bevel=.012)
                mesh.box(((a+b)/2,-4.957,(c+d)/2),(b-a-.053,.034,d-c-.081),
                         "m3stageBacking",bevel=.010,uv_scale=1.2)
                for z in (c+.083,d-.082):
                    bar=GILT if d-c>2 else METAL
                    mesh.box(((a+b)/2,-4.926,z),(b-a-.11,.056,.021),bar,bevel=.004)
                for u in (a+.071,b-.069):
                    for z in (c+.117,d-.12):
                        rod(mesh,(u,-4.966,z),(u,-4.933,z),.013,METAL)
    # 外侧墙墩支撑台口，尺寸与观众厅正面呼应。
    for side in (-1,1):
        for x in (7.48,9.72,11.34):
            mesh.box((side*x,-4.944,3.39),(.21,.218,6.78),IRON,bevel=.021)
        for x,w in ((8.57,2.02),(10.53,1.47)):
            mesh.box((side*x,-4.977,3.29),(w,.064,5.92),MASONRY,bevel=.017,uv_scale=1.2)
            mesh.box((side*x,-4.953,1.245),(w-.056,.082,2.05),CAST,bevel=.020,grain_axis=2)
            mesh.box((side*x,-4.923,2.30),(w-.085,.089,.071),WALNUT,bevel=.009,grain_axis=0)


def entrance_reveal(mesh):
    # One real splayed return on either side of the original hole. Close to
    # the player they frame a narrow look toward the cool set, then open
    # with the existing passage. No false door or free-hanging canopy.
    # The complete cut stays in the last 0.16 m of the wall. The compiled
    # prop voxelizer must see no new obstruction on the open stage floor.
    stations = [(-4.992,1.123),(-4.955,1.128),(-4.902,1.169),(-4.854,1.228)]
    for side in (-1,1):
        verts=[]
        for z,inner in stations:
            centre=4.25+side*inner
            verts.extend(((centre,z,.021),(centre+side*.194,z,.021),
                          (centre+side*.194,z,2.388),(centre,z,2.388)))
        faces=[]
        for i in range(len(stations)-1):
            for k in range(4):
                a=i*4+k
                b=i*4+(k+1)%4
                faces.append((a,a+4,b+4,b))
        faces.extend(((0,1,2,3),(15,14,13,12)))
        if side < 0:
            faces=[tuple(reversed(f)) for f in faces]
        mesh.part(verts,faces,"m3stage108Reveal",uv_scale=1.2,smooth=False)
    # The lintel stays below the plaque's ray, above the required doorway.
    # It returns to the same splayed edges rather than hovering in front of it.
    mesh.box((4.25,-4.922,2.447),(2.65,.132,.118),"m3stage108Reveal",bevel=.019)


def curtain(mesh, start, end, depth, low, high, amplitude, folds, mat):
    count = max(36,folds*10)
    vertices, faces = [], []
    for i in range(count+1):
        t=i/count
        x=start+(end-start)*t
        wave=amplitude*(math.sin(t*math.tau*folds)+.23*math.sin(t*math.tau*folds*2+.6))
        scallop=.033*math.sin(math.pi*t)**2
        b=low+scallop
        d=depth+wave
        vertices.extend(((x,d,b),(x,d*.94+depth*.06,high),
                         (x,d*.94+depth*.06+.036,high+.004),(x,d+.036,b+.003)))
    for i in range(count):
        j=4*i
        faces.extend((j+k,j+(k+1)%4,j+4+(k+1)%4,j+4+k) for k in range(4))
    mesh.part(vertices,[*faces,(3,2,1,0),tuple(range(count*4,count*4+4))],
              mat,uv_scale=1.2,smooth=True)


def tied_wing(mesh):
    # Rehang the real east leg on its own diagonal batten. The heavy toe
    # swings under the tie, toward the center, and the top folds draw back
    # towards the rig. The view changes as you walk round it, not as a shader
    # reacts to the player. Leave the bright crescent above the sloping edge.
    columns, rows = 107, 42
    n = columns*rows

    def pos(u,v):
        oscillation = .083*math.sin(math.tau*(u*1.71+.14*v)) + .062*math.sin(math.tau*(u*3.15-.15*v))
        angle = math.tau*(7.45*u+oscillation)+.58*v*math.sin(u*7.2)
        groove = .83*math.cos(angle)+.17*math.cos(2*angle+.63)
        y = 5.96*(1-v) + v**3*(.178+.084*(1-u)**2+.021*groove)
        take = .5+.5*math.tanh((y-2.09)/.52)
        pinch = math.exp(-((y-3.06)/.68)**2)
        # Same clearing silhouette at eye height, but no abrupt hinge in
        # the fall and no row of identical, hard machine pleats.
        x = 2.29+2.44*take + (3.33+.27*v-.38*pinch)*u
        x += .095*math.sin(math.pi*u)*math.sin(math.pi*v)
        z = -.72-.815*u+.115*v*v + (.064+.054*(1-pinch))*groove
        y += .038*math.sin(math.pi*v)*math.sin(angle+.4)*(1-.75*pinch)
        return x,z,y

    grid=[(i/(columns-1),j/(rows-1)) for j in range(rows) for i in range(columns)]
    verts=[pos(u,v) for u,v in grid]
    # Measure real cloth thickness perpendicular to the curved folds. A
    # constant world-depth offset let a close pair touch at the knot.
    for u,v in grid:
        tu=Vector(pos(min(1,u+.0008),v))-Vector(pos(max(0,u-.0008),v))
        tv=Vector(pos(u,min(1,v+.0008)))-Vector(pos(u,max(0,v-.0008)))
        normal=tu.cross(tv).normalized()
        if normal.y<0:
            normal=-normal
        verts.append(tuple(Vector(pos(u,v))+.021*normal))
    faces=[]
    for j in range(rows-1):
        for i in range(columns-1):
            a=i+j*columns
            f=(a,a+columns,a+columns+1,a+1)
            faces.extend((f,tuple(n+i for i in reversed(f))))
    def close(a,b):
        faces.append((b,a,a+n,b+n))
    for i in range(columns-1):
        close(i+1,i)
        close(i+columns*(rows-1),i+columns*(rows-1)+1)
    for j in range(rows-1):
        close(j*columns,(j+1)*columns)
        close((j+2)*columns-1,(j+1)*columns-1)
    mesh.part(verts,faces,"m3stageWingVelvet",uv_scale=1.6,smooth=True)

    # The actual cloth runs below this diagonal steel batten. Both ends are
    # hung, and the gathering cord goes back to the old east stage structure.
    def track(u,y=6.065):
        return 4.62+3.62*u,-.72-.815*u+.105,y
    rod(mesh,track(0),track(1),.072,IRON,10)
    for u in (.075,.48,.924):
        x,z,y=track(u)
        rod(mesh,(x,z,y+.031),(x,z+.079,10.51),.018,METAL)
    for j in range(17):
        u=(j+.5)/17
        x,z,y=pos(u,0)
        a,b,c=track((x-4.62)/3.62)
        rod(mesh,(x,z+.015,y-.018),(a,b,c-.008),.013,METAL,8)
    def wrap(t):
        a=t*math.tau
        x,z,y=pos(.69,.465)
        return x+.542*math.cos(a),z-.145*math.cos(a)+.18*math.sin(a),y+.035*math.cos(a)
    tube(mesh,[wrap(i/36) for i in range(36)],.023,"m3stageRope",8,closed=True)
    x,z,y=wrap(0)
    rod(mesh,(x,z+.029,y),(8.36,-1.51,3.21),.016,"m3stageRope",8)


def prompt_return(mesh):
    # The second leg used to divide the player's view at 110 in half.
    # Keep the line above the set, but take up the hanging linen into the wing.
    # Neither the 108 drape nor the left masking changes.
    cols,rows=92,37
    count=cols*rows

    def pos(u,v):
        pinch=math.exp(-((v-.455)/.119)**2)
        draw=.51+.49*math.tanh((v-.353)/.105)
        phase=math.tau*(u*(6.47-.79*v)+.104*math.sin(math.tau*(u*2.7+v*.32)))
        phase+=.79*v*math.sin(u*8.7+.32)
        fold=.75*math.cos(phase)+.15*math.cos(2*phase+.42)+.10*math.cos(phase*.47)
        x=6.60+2.30*draw-.135*v**5+u*(1.72-1.05*draw-.18*pinch+.159*v**4)
        x+=.061*math.sin(math.pi*u)*math.sin(math.pi*v)
        depth=.64+.28*u+.36*draw+.051*v**2
        depth+=(.033+.054*(1-v))*(1-.62*pinch)*fold
        depth+=.079*v*math.sin(math.tau*(.91*u+.27*v))
        y=5.833*(1-v)+v**4*(.118+.13*(1-u)**2+.023*fold)
        y+=.036*math.sin(math.pi*v)*math.sin(phase+.6)*(1-.72*pinch)
        return x,depth,y

    grid=[(i/(cols-1),j/(rows-1)) for j in range(rows) for i in range(cols)]
    verts=[pos(u,v) for u,v in grid]
    for u,v in grid:
        tu=Vector(pos(min(1,u+.001),v))-Vector(pos(max(0,u-.001),v))
        tv=Vector(pos(u,min(1,v+.001)))-Vector(pos(u,max(0,v-.001)))
        normal=tu.cross(tv).normalized()
        if normal.y<0:
            normal=-normal
        verts.append(tuple(Vector(pos(u,v))+.012*normal))
    faces=[]
    for j in range(rows-1):
        for i in range(cols-1):
            a=i+j*cols
            f=(a,a+cols,a+cols+1,a+1)
            faces.extend((f,tuple(count+i for i in reversed(f))))
    def close(a,b):
        faces.append((b,a,a+count,b+count))
    for i in range(cols-1):
        close(i+1,i)
        close(i+cols*(rows-1),i+cols*(rows-1)+1)
    for j in range(rows-1):
        close(j*cols,(j+1)*cols)
        close((j+2)*cols-1,(j+1)*cols-1)
    mesh.part(verts,faces,"m3stageReturnLinen",uv_scale=1.4,smooth=True)

    # Original lift area stays clear. The leg above is visibly carried by a
    # slanted header with three hangers and a cord that takes load outboard.
    def batten(u):
        return (6.55+1.91*u,.686+.288*u,5.937)
    rod(mesh,batten(0),batten(1),.062,IRON,10)
    for u in (.09,.51,.89):
        x,z,y=batten(u)
        rod(mesh,(x,z,y+.052),(x,z+.08,10.49),.019,METAL)
    for j in range(13):
        u=(j+.5)/13
        a=pos(u,0)
        bx,bz,by=batten((a[0]-6.55)/1.91)
        rod(mesh,(a[0],a[1]+.012,a[2]-.013),(bx,bz,by-.022),.011,METAL,8)
    def wrap(a):
        t=a*math.tau
        x,z,y=pos(.51,.49)
        return x+.322*math.cos(t),z+.026*math.cos(t)+.109*math.sin(t),y+.023*math.cos(t)
    tube(mesh,[wrap(i/30) for i in range(30)],.019,"m3stageRope",8,closed=True)
    x,z,y=wrap(0)
    eye=(11.938,1.57,3.101)
    rod(mesh,(x,z+.016,y),eye,.015,"m3stageRope",8)
    mesh.box((11.986,1.57,3.101),(.022,.111,.113),IRON,bevel=.008)
    rod(mesh,eye,(11.992,1.57,3.101),.018,METAL,8)


def masking(mesh):
    # 靠天幕两翼的黑面布和两个深酒红侧幕条固定在独立横梁上。
    for side in (-1,1):
        for i,(y,x,w,h) in enumerate([(-1.70,6.50,1.82,5.50),(.64,7.44,1.67,5.83)]):
            a=side*x-w/2
            b=side*x+w/2
            mat=VELVET if i==0 else LINEN
            if side==1:
                if i==0:
                    tied_wing(mesh)
                else:
                    prompt_return(mesh)
                continue
            curtain(mesh,a,b,y,.077+i*.02,h,.168-i*.054,7,mat)
            mesh.box(((a+b)/2,y+.026,h+.047),(w+.29,.168,.173),IRON,bevel=.017)
            for u in (a+.16,b-.155):
                rod(mesh,(u,y+.02,h+.076),(u,y+.08,10.54),.020,METAL)
            if i==0:
                for k in range(7):
                    u=a+(b-a)*(k+.5)/7
                    rod(mesh,(u,y-.048,h-.039),(u,y-.039,h+.063),.024,GILT)
        # 天幕固定在后墙两端。中段留给 Unity 画门、月景片和月牙感应器。
        a,b=sorted((side*6.13,side*10.34))
        curtain(mesh,a,b,4.846,.103,5.36,.094,16,"m3stageCyclorama")
        mesh.box(((a+b)/2,4.902,5.416),(b-a+.22,.182,.171),IRON,bevel=.017)
        for x in (a+.18,b-.165):
            rod(mesh,(x,4.92,5.43),(x,5.003,5.69),.038,IRON)
    # The back cloth is one wide canopy, not a gray strip hung over the
    # painted door. Sweep inward above the cue; leave its full aiming area open.
    def back_hem(t):
        return 7.75 + .29*math.cos(math.pi*t) - .77*abs(t)**3.2
    fly_border(mesh,10.42,4.895,9.74,back_hem,
               "m3stageCyclorama",.064,45,.018)
    mesh.box((0,4.988,9.771),(21.052,.168,.149),IRON,bevel=.014)

    # Near layer: one rounded cloth border and a load-bearing cross-batten.
    # At every X the back face is before z=2.62, clear of the curtain's sweep.
    def teaser_hem(t):
        return 6.16 - .81*abs(t)**2.7 + .048*math.sin(4.7*t) - .061*t
    fly_border(mesh,8.48,2.305,7.43,teaser_hem,
               "m3stageFlyVelour",.080,35,.197)
    mesh.box((0,2.446,7.47),(17.11,.267,.098),IRON,bevel=.021)
    for x in (-7.47,-4.33,-1.94,2.27,5.12,7.62):
        rod(mesh,(x,2.473,7.47),(x,2.512,10.54),.017,METAL,8)
        ring_bolt(mesh,x,2.437,7.49)


def fly_border(mesh, span, depth, high, hem, material, amplitude, folds, sweep):
    # The hem is heavier than the heading, so the pleats widen as they fall.
    # Front/back and the rolled bottom are continuous; no card edge from below.
    vertices, fronts, backs, rim = [], [], [], []
    columns, rows = folds*9+1, 9
    face_size = columns*rows
    for r in range(rows):
        u = r/(rows-1)
        for i in range(columns):
            t = 2*i/(columns-1)-1
            phase = math.pi*folds*(t+1)+.65*math.sin(t*13.4+u*1.2)+.24*math.sin(t*29.7-.5*u)
            fold = (.79+.20*math.cos(t*8.9+u*.65))*(math.cos(phase)+.17*math.cos(phase*2+.4))
            y = (1-u)*(hem(t)+.018*fold+.011*math.sin(t*53.5))+u*high
            z = depth-sweep*(1-t*t)-amplitude*fold*(1-.34*u)-.042*math.sin(math.pi*u)
            vertices.append((t*span,z,y))
    vertices += [(x,z+.047,y) for x,z,y in vertices]
    for r in range(rows-1):
        for i in range(columns-1):
            k=r*columns+i
            f=(k,k+1,k+columns+1,k+columns)
            fronts.append(f)
            backs.append(tuple(j+face_size for j in reversed(f)))
    for i in range(columns-1):
        rim.append((i,i+face_size,i+1+face_size,i+1))
        j=(rows-1)*columns+i
        rim.append((j,j+1,j+1+face_size,j+face_size))
    for r in range(rows-1):
        i=r*columns
        rim.append((i,i+columns,i+columns+face_size,i+face_size))
        j=i+columns-1
        rim.append((j,j+face_size,j+columns+face_size,j+columns))
    mesh.part(vertices,fronts+backs+rim,material,uv_scale=1.5,smooth=True)


def ring_bolt(mesh, x, y, z, material=METAL):
    rod(mesh,(x,y-.019,z),(x,y+.020,z),.029,material,8)


def fly_structure(mesh):
    # 横桥架过主追光的视线，两侧检修梁保持在观察窗窗台以下。
    bridge_start=len(mesh.verts)
    for y in (-3.77,-2.87):
        for z,w,h in ((6.45,.102,.096),(6.94,.094,.082)):
            mesh.box((0,y,z),(23.99,w,h),IRON,bevel=.010)
        for i in range(23):
            x=i-11.5
            z0,z1=(6.45,6.93) if i%2 else (6.93,6.45)
            rod(mesh,(x,y,z0),(x+1,y,z1),.031,IRON,6)
            if i%3==0:
                ring_bolt(mesh,x,y-.055,6.941)
                ring_bolt(mesh,x,y-.059,6.446)
    mesh.box((0,-3.321,6.995),(24.035,.916,.073),CAST,bevel=.009,grain_axis=0)
    for y in (-3.782,-2.851):
        mesh.box((0,y,7.162),(23.98,.044,.057),IRON,bevel=.007)
        mesh.box((0,y,7.805),(23.98,.073,.047),METAL,bevel=.007)
        for i in range(24):
            x=i-11.51
            mesh.box((x,y,7.41),(.041,.058,.789),IRON,bevel=.006)
    for vertex in mesh.verts[bridge_start:]:
        vertex.z+=1.03
    for sign in (-1,1):
        for y in (-3.76,-2.86):
            rod(mesh,(sign*10.94,y,7.47),(sign*12.027,y,6.99),.043,IRON)
        x=sign*11.31
        mesh.box((x,.630,6.875),(1.377,8.663,.154),IRON,bevel=.016)
        for i in range(27):
            y=-3.59+i*.315
            mesh.box((x,y,6.938),(1.317,.066,.067),CAST,bevel=.008,grain_axis=0)
        x=sign*10.633
        for z,r in ((7.194,.023),(7.576,.034)):
            rod(mesh,(x,-3.70,z),(x,4.964,z),r,METAL)
        for y in (-3.7,-2.54,-1.39,-.26,.88,2.06,3.26,4.41,4.96):
            mesh.box((x,y+.013,7.248),(.059,.055,.728),IRON,bevel=.008)
        for y in (-2.62,-.92,1.42,3.36,4.74):
            rod(mesh,(sign*10.67,y,6.86),(sign*12.02,y,5.99),.041,IRON)
            mesh.box((sign*11.943,y,6.26),(.125,.252,.60),IRON,bevel=.016)
    # 吊杆网的横向梁避开后部两条升降开槽，短行程大幕上方也无固定吊线。
    for i,y in enumerate((-4.66,-3.62,-2.53,-1.47,-.34,.72,1.77,3.30,4.066)):
        section = [(-.102,10.405),(.102,10.405),(.102,10.461),(.053,10.461),
                   (.053,10.718),(.093,10.718),(.093,10.778),(-.093,10.778),
                   (-.093,10.718),(-.053,10.718),(-.053,10.461),(-.102,10.461)]
        profile(mesh,[(-12.012,y),(12.012,y)],section,IRON)
        for x in (-9.95,-7.43,-.73,6.94,9.36):
            mesh.box((x,y,10.873),(.131,.145,.28),IRON,bevel=.013)
            if i%2==1:
                lathe(mesh,(x,y,10.25),[(0,.085),(.035,.111),(.057,.082),(.117,.082),(.139,.107),(.180,.076)],
                      METAL,12)
    for x in (-9.94,-7.44,-.74,6.95,9.35):
        mesh.box((x,-.141,10.404),(.089,8.95,.120),METAL,bevel=.010)
    for side in (-1,1):
        for x in (side*7.43,side*9.95):
            for y in (-2.53,1.77):
                rod(mesh,(x,y,10.383),(x,y,8.80),.012,"m3stageRope")
                lathe(mesh,(x,y,8.755),[(0,.021),(.044,.047),(.081,.028)],METAL,10)


def side_wall(mesh, room, side):
    sign = WALLS[side][1]
    for z,h,d,mat in ((.175,.246,11.986,CAST),(1.06,.11,11.94,WALNUT),
                      (1.132,.031,11.928,ENAMEL),(5.226,.146,11.943,IRON),
                      (9.879,.121,11.937,IRON)):
        band(mesh,room,side,0,z,9.65,h,d,mat)
    for y in (-4.57,-1.38,1.38,4.55):
        for z,h,d in ((3.08,5.94,.172),(8.31,2.87,.147)):
            u=math.copysign(max(1.61,abs(y)),y) if z>7 else y
            mesh.box((sign*11.973,u,z),(d,.348,h),MASONRY,bevel=.027,uv_scale=1.2)
        mesh.box((sign*11.952,y,5.14),(.19,.53,.181),STONE,bevel=.021,uv_scale=1.2)
    for y in ((-3.23,-.46,3.32) if sign<0 else (-4.56,-.52,3.30)):
        if sign>0 and y < -4:
            continue
        mesh.box((sign*11.945,y,3.40),(.151,.227,.306),IRON,bevel=.019)
        mesh.box((sign*11.834,y,3.425),(.125,.285,.177),METAL,bevel=.021)
        mesh.box((sign*11.760,y,3.428),(.047,.22,.108),"m3stageFrostedGlass",bevel=.009)


def working_corner(mesh, sign):
    if sign<0:
        # 台左木工留下绑扎滚筒、布卷和收拢的木楔。
        x,y=-9.18,-3.81
        mesh.box((x,y,.881),(2.35,.82,.106),WALNUT,bevel=.018,grain_axis=0)
        for dx in (-1.025,1.005):
            for dy in (-.335,.327):
                mesh.box((x+dx,y+dy,.424),(.118,.122,.872),CAST,bevel=.012,grain_axis=2)
        mesh.box((x,y+.016,.719),(2.27,.608,.242),CAST,bevel=.013,grain_axis=0)
        for i in range(3):
            u=x+(i-1)*.55
            mesh.box((u,y+.333,.727),(.507,.083,.170),WALNUT,bevel=.012,grain_axis=0)
            rod(mesh,(u-.081,y+.386,.736),(u+.081,y+.387,.736),.019,METAL)
        for j in range(3):
            mesh.box((x+.56+j*.13,y-.16+j*.03,.967+j*.019),(.47,.095,.072),
                     OAK,bevel=.009,grain_axis=0)
        for j in range(3):
            lathe(mesh,(0,0,0),[(0,.104),(.013,.112),(.49,.104),(.509,.087)],LINEN,20,
                  transform=pose(x-.68,y-.225+j*.116,1.04+j*.009,-1.36+j*.051,math.pi/2))
        lathe(mesh,(x+.152,y+.109,.929),[(0,.073),(.024,.097),(.065,.054),(.132,.054),(.157,.095),(.176,.090)],
              OAK,20)
        for i in range(4):
            lathe(mesh,(x+.152,y+.109,.981+i*.017),[(0,.069),(.008,.078),(.0175,.068)],"m3stageRope",20)
    else:
        # 台右的低木箱、叠布和绳盘放在门侧。提示卷轴和插槽由相邻房间生成。
        for i,(x,y,h) in enumerate(((10.24,1.27,.51),(11.07,1.48,.68))):
            mesh.box((x,y,(h-.071)/2-.004),(.73,.63,h-.071),CAST,bevel=.019,grain_axis=0)
            mesh.box((x,y,h-.043),(.762,.661,.089),WALNUT,bevel=.013,grain_axis=0)
            for dx in (-.235,.23):
                mesh.box((x+dx,y,h+.005),(.056,.603,.026),IRON,bevel=.005)
            for dy in (-.33,.323):
                mesh.box((x,y+dy,h*.651),(.176,.027,.081),IRON,bevel=.009)
            if i==0:
                for j in range(3):
                    mesh.box((x-.043+j*.018,y-.063+j*.022,h+.044+j*.038),
                             (.47-j*.047,.335-j*.029,.050),LINEN,bevel=.014)
        x,y=10.864,1.482
        for i in range(6):
            path=[(x+(.083+i*.028)*math.cos(a),y+(.086+i*.027)*math.sin(a),.705+(.017 if i%2 else .012))
                  for a in (j*math.tau/32 for j in range(32))]
            tube(mesh,path,.015,"m3stageRope",6,closed=True)


def plinths(mesh):
    # The right pilaster is offset to clear the work door.
    for side in (-1,1):
        x=side*5.88+(.22 if side>0 else 0)
        for h,w,d,t,mat in ((.078,1.012,.672,.163,CAST),(.165,.985,.632,.042,METAL),
                            (.209,.956,.606,.061,WALNUT),(.651,.971,.625,.058,WALNUT),
                            (.684,.981,.636,.023,GILT)):
            mesh.box((x,-4.67,h),(w,d,t),mat,bevel=min(.012,t*.21))
        mesh.box((x,-4.396,.429),(.724,.061,.356),CAST,bevel=.014)
        mesh.box((x,-4.367,.432),(.637,.048,.285),ENAMEL,bevel=.012)
        for u in (-.394,.394):
            mesh.box((x+u,-4.391,.432),(.071,.064,.417),WALNUT,bevel=.012,grain_axis=2)
            for z in (.29,.569):
                rod(mesh,(x+u,-4.368,z),(x+u,-4.346,z),.019,GILT,10)
        path=[(x+.245*math.cos(a),-4.338,.433+.098*math.sin(a))
              for a in (i*math.tau/36 for i in range(36))]
        tube(mesh,path,.009,GILT,8,guide=(0,1,0),closed=True)
        for j in range(-2,3):
            h=.121-.032*abs(j)
            mesh.box((x+j*.044,-4.336,.435),(.019,.025,h),GILT,bevel=.005)
        for z in (1.087,4.76):
            for dx in (-.14,.14):
                rod(mesh,(side*5.88+dx,-4.532,z),(side*5.88+dx,-4.493,z),.033,GILT,12)
