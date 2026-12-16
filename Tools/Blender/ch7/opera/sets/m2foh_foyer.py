"""正厅的双梯、柱式、天花和迎客陈设。"""
import math

from geometry import WALLS, profile, unblocked, xyz
from interiors import lathe
from sets.m2foh_architecture import (
    CEILING, DARK_STONE, EDGE, GILT, PLASTER, STONE, WALNUT, cabinet, chamfer_box, folios,
    handrail, molding, pedestal_table, rosette, rug, staircase, trim_band, tube, wall_box,
)
from interiors import holes_for


def pier(mesh, room, wall, u, tall=7.23, scale=1, bottom=0):
    for z,w,depth,h,material in (
            (bottom+.195,.56,.42,.41,DARK_STONE),(bottom+.424,.57,.45,.075,STONE),
            ((tall+bottom+.45)/2,.41,.29,tall-bottom-.45,STONE),
            (tall-.175,.48,.376,.075,STONE),(tall-.09,.52,.43,.105,GILT),
            (tall+.022,.57,.46,.15,STONE)):
        wall_box(mesh,room,wall,u,z,.046,w*scale,depth,h,material,bevel=.014)
    for i in (-1,0,1):
        wall_box(mesh,room,wall,u+i*.071*scale,(tall+bottom+.67)/2,.193,.019*scale,.018,tall-bottom-.94,
                 PLASTER,bevel=.004)


def north_wall(mesh, room):
    for x in (-9.05,-1.536,1.536,9.05):
        pier(mesh,room,"North",x)
    for x in (-5.025,5.025):
        pier(mesh,room,"North",x,scale=.32,bottom=3.34)
    # 低位壁布藏在石质腰墙后，高位墙面接两扇夹层窗的冷光。
    for side in (-1,1):
        x = side*3.28
        for z,w,dp,h,mat in [
                (.131,3.18,.112,.262,DARK_STONE),
                (1.72,2.79,.052,2.98,STONE),
                (3.442,3.20,.147,.146,STONE),
                (3.532,3.15,.155,.036,GILT),
                (3.819,3.20,.136,.069,STONE)]:
            wall_box(mesh,room,"North",x,z,-.005 if z==1.72 else .035,w,dp,h,mat)
        for u in (x-1.263,x+1.263):
            wall_box(mesh,room,"North",u,1.81,.021,.027,.023,2.60,GILT,.004)
    for z,w,height,depth,mat in (
            (2.685,2.77,.154,.187,STONE),(2.797,2.83,.07,.197,GILT),
            (3.006,2.69,.333,.13,DARK_STONE),(3.218,2.84,.109,.19,STONE)):
        wall_box(mesh,room,"North",0,z,.051,w,depth,height,mat)
    # 山花位于门楣以上。窗侧和门牌留出独立净空。
    for sign in (-1,1):
        tube(mesh,[(0,4.915,3.827),(sign*.71,4.915,3.557),(sign*1.40,4.915,3.247)],
             .044,STONE,12)
    wall_box(mesh,room,"North",0,3.48,.034,1.26,.118,.55,STONE,.028)
    rosette(mesh,(0,4.929,3.52),.212,GILT,face="wall")
    for wall in ("South","West","East"):
        positions = (-8.5,-4.7,4.7,8.5) if wall == "South" else (-4.29,.28,4.38)
        for u in positions:
            pier(mesh,room,wall,u)
    w,d,_ = xyz(room["size"])
    for z,hh,dp,mat,ins in (
            (7.35,.156,.43,STONE,.10),(7.504,.095,.48,GILT,.12),
            (7.745,.378,.34,DARK_STONE,.07),(7.986,.087,.38,STONE,.08),
            (8.092,.128,.53,STONE,.15),(8.29,.079,.55,GILT,.21),
            (8.41,.171,.51,PLASTER,.19)):
        rect_molding(mesh,w/2-ins,d/2-ins,z,hh,dp,mat)
    for wall in ("North","South","West","East"):
        trim_band(mesh,room,wall,.41,.058,.129,STONE,.035)


def rect_molding(mesh,x,y,z,height,depth,material):
    """环绕顶棚的斜接线脚，拐角共用顶点。"""
    h,d = height/2,depth/2
    c = min(h,d)*.34
    section = [(-d,-h+c),(-d+c,-h),(d-c,-h),(d,-h+c),
               (d,h-c),(d-c,h),(-d+c,h),(-d,h-c)]
    verts = [(i*(x+r),j*(y+r),z+rise) for r,rise in section
             for i,j in ((-1,-1),(1,-1),(1,1),(-1,1))]
    faces = []
    for j in range(len(section)):
        for i in range(4):
            k,nxt = (i+1)%4,(j+1)%len(section)
            faces.append((j*4+i,j*4+k,nxt*4+k,nxt*4+i))
    mesh.part(verts,faces,material)


def side_bays(mesh,room):
    for wall,piers in (("South",(-8.5,-4.7,4.7,8.5)),
                       ("West",(-4.29,.28,4.38)),("East",(-4.29,.28,4.38))):
        axis,_ = WALLS[wall]
        span = xyz(room["size"])[1-axis]/2
        holes = holes_for(room,wall,trim=True)
        holes.extend((p-.36,p+.36,0,7.23) for p in piers)
        for a,b,c,d in unblocked(-span+.17,span-.17,2.96,6.71,holes):
            if b-a < .71:
                continue
            n = max(1,round((b-a)/2.48))
            for i in range(n):
                lo,hi = a+(b-a)*i/n+.104,a+(b-a)*(i+1)/n-.104
                for z in (3.005,6.665):
                    molding(mesh,room,wall,lo,hi,z,.061,.089,DARK_STONE,.033)
                    molding(mesh,room,wall,lo+.032,hi-.032,z+(.036 if z<4 else -.036),.015,.101,GILT,.042)
                for p in (lo,hi):
                    wall_box(mesh,room,wall,p,4.835,.036,.044,.062,3.60,DARK_STONE,.006)
                    wall_box(mesh,room,wall,p+(.038 if p==lo else -.038),4.835,.01,.015,.031,3.59,GILT,.002)
        for z,h,dp,material,inset in ((.814,.103,.153,WALNUT,.055),
                                      (.886,.033,.097,GILT,.032),
                                      (.944,.079,.142,DARK_STONE,.041)):
            trim_band(mesh,room,wall,z,h,dp,material,inset)


def ceiling(mesh):
    # 每层线脚与上一层重叠，深色顶板保留阴影。
    x,y = 8.68,4.33
    for depth,z,hh,material in ((.48,9.78,.25,CEILING),(.278,9.64,.093,PLASTER),
                                (.161,9.587,.048,GILT)):
        rect_molding(mesh,x,y,z,hh,depth,material)
        x -= .111
        y -= .106
    for x in (-5.58,0,5.58):
        mesh.box((x,0,9.83),(.224,8.5,.16),CEILING,bevel=.023)
    for x in (-2.79,2.79):
        for y in (-2.8,2.8):
            mesh.box((x,y,9.85),(5.40,.14,.157),CEILING,bevel=.02)
    for x in (-5.6,5.6):
        rosette(mesh,(x,0,9.825),.35,PLASTER)


def flight_runner(mesh, steps):
    """One cut of cloth from the floor to the landing. End on a full repeat."""
    x = steps[0][0].x
    path = []
    for i,(p,s) in enumerate(steps):
        top = p.z+s.z/2
        nose = p.y-s.y/2
        bottom = steps[i-1][0].z+steps[i-1][1].z/2 if i else 0
        # The stone nosing projects 19 mm beyond the riser.
        path += [(nose-.024,bottom+(.017 if i else .002)),(nose-.024,top-.028),
                 (nose-.020,top-.010),(nose-.009,top+.003),(nose+.009,top+.009),
                 (nose+s.y-.037,top+.009)]
        if i:
            tube(mesh,[(x-1.25,nose-.045,bottom+.016),(x+1.25,nose-.045,bottom+.016)],
                 .009,GILT,8)
            for side in (-1,1):
                tube(mesh,[(x+side*1.247,nose-.045,bottom+.016),
                           (x+side*1.291,nose-.045,bottom+.016)],.013,DARK_STONE,8)
        for side in (-1,1):
            if i == len(steps)-1:
                continue
            baluster = x+side*1.454
            lathe(mesh,(baluster,p.y,top),[(.006,.061),(.022,.068),(.036,.064),
                                             (.041,.058)],GILT,8)
            if i==0:
                lathe(mesh,(baluster,p.y-.13,top),[(.108,.083),(.127,.085),(.147,.072),
                                                    (.165,.070)],GILT,20)
                lathe(mesh,(baluster,p.y-.13,top),[(.754,.066),(.79,.082),(.80,.073)],GILT,20)
    path[-1] = (4.82,path[-1][1])
    repeat = sum(math.dist(a,b) for a,b in zip(path,path[1:]))/4
    length = 0
    verts,faces,uvs = [],[],[]
    for i,(y,z) in enumerate(path):
        verts.extend([(x-1.24,y,z),(x+1.24,y,z)])
        if i:
            last = length
            length += math.dist(path[i-1],path[i])/repeat
            k = 2*i
            faces.append((k-2,k-1,k+1,k))
            uvs.append([(0,last),(1,last),(1,length),(0,length)])
    mesh.part(verts,faces,"RunnerVelvet",uvs=uvs)
    for side in (-1,1):
        tube(mesh,[(x+side*1.238,y,z) for y,z in path],.006,"TicketDeskLeather",8)
    # Thin inlaid border in front of the first step. The central landing stays flush.
    for y,w in ((-1.225,.052),(-1.299,.018)):
        chamfer_box(mesh,(x,y,.001),(3.02,w,.008),DARK_STONE,.002)
    for side in (-1,1):
        for i in range(4):
            u = x+side*(1.36-i*.173)
            chamfer_box(mesh,(u,-1.106,.001),(.122,.115,.009),DARK_STONE,.003)
            chamfer_box(mesh,(u,-1.106,.006),(.077,.069,.005),GILT,.002)


def validator(mesh, block):
    """Walnut case with a lyre matching the street sign. The original ticket seat remains clear."""
    x,y,z = xyz(block["center"])
    a,b,h = xyz(block["size"])
    front = y-b/2
    def piece(dx,dy,z,w,d,t,mat,grain=0):
        chamfer_box(mesh,(x+dx,y+dy,z),(w,d,t),mat,min(.007,min(w,d,t)*.2),grain_axis=grain)

    piece(0,0,.46,.806,.508,.827,WALNUT,2)
    for top,w,d,thick,mat in ((.063,.898,.598,.111,DARK_STONE),(.128,.882,.577,.027,GILT),
                             (.161,.851,.557,.047,EDGE),(.78,.846,.55,.06,EDGE),
                             (.82,.873,.581,.022,GILT),(.856,.879,.569,.055,WALNUT),
                             (h-.035,a,b,.07,DARK_STONE)):
        piece(0,0,top,w,d,thick,mat)
    for side in (-1,1):
        piece(0,side*.256,.467,.548,.025,.454,"TicketDeskLeather")
        for s in (-1,1):
            piece(s*.287,side*.265,.467,.024,.023,.496,GILT,2)
            piece(0,side*.265,.467+s*.236,.551,.024,.018,GILT)
            piece(s*.372,side*.248,.47,.078,.077,.598,EDGE,2)
            piece(s*.372,side*.284,.47,.022,.017,.516,GILT,2)
        piece(side*.401,0,.45,.026,.409,.46,EDGE,1)
        piece(side*.414,0,.45,.014,.363,.408,WALNUT,2)
        # Outline the player-owned brass plate. No model crosses the ticket seat.
        piece(side*.266,0,h,.031,.452,.024,GILT,1)
        piece(0,side*.216,h,.505,.026,.023,GILT)
        for end in (-1,1):
            lathe(mesh,(x+side*.37,y+end*.208,h),[(-.004,.026),(.005,.023),(.009,.015)],GILT,12)
        tube(mesh,[(x+side*u,front+.021,v) for u,v in
                   ((0,.342),(.082,.356),(.12,.393),(.127,.466),(.098,.546),(.116,.593),(.15,.609))],
             .015,GILT,10)
    for i in range(-2,3):
        tube(mesh,[(x+i*.032,front+.021,.357),(x+i*.032,front+.021,.55)],.005,GILT,8)
    for height,width in ((.55,.24),(.335,.179)):
        piece(0,-.279,height,width,.028,.025,GILT)
    piece(0,-.276,.845,.425,.032,.012,"Black")


def stair_finish(mesh, room, side):
    prefix = "StairW_" if side<0 else "StairE_"
    flights = [f for f in room["fixtures"] if f["id"].startswith(prefix)]
    parts = staircase(mesh,flights[:-1],1)
    p,s = xyz(flights[-1]["center"]),xyz(flights[-1]["size"])
    flight_runner(mesh,parts+[(p,s)])
    top = p.z+s.z/2
    mesh.box(p,(s.x+.025,s.y,s.z),STONE,bevel=.008)
    for edge in (-1,1):
        x = p.x+edge*1.454
        handrail(mesh,parts,x,1,4.74)
        # 木护栏柱脚压进楼梯侧边石带。
        for step,size in parts:
            z = step.z+size.z/2
            chamfer_box(mesh,(x,step.y,z-.035),(.102,size.y-.003,.084),DARK_STONE,.008)
        mesh.box((x,4.39,top-.046),(.104,1.286,.082),DARK_STONE,bevel=.007)
    # Cut each rebated panel to the pitch of the rail. End with a level return.
    x = p.x-side*1.52
    mesh.box((x,1.97,.076),(.112,5.94,.166),DARK_STONE,bevel=.009)
    def height(y):
        return min(3.055, .625*(y+1.05)-.091)
    joints = (-.52,.22,1.18,2.14,3.10,3.984,4.84)
    for start,end in zip(joints,joints[1:]):
        for inset,front,mat in ((.008,.035,DARK_STONE),(.055,.046,STONE)):
            a,b = start+inset,end-inset
            outline = [(a,.137+inset),(b,.137+inset),(b,height(b)-inset),(a,height(a)-inset)]
            mesh.part([(x-side*d,y,z) for d in (-.044+inset,front) for y,z in outline],
                      [(0,1,2,3),(7,6,5,4),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)],mat)
    for rise,r,mat in ((.004,.036,DARK_STONE),(-.038,.009,GILT)):
        tube(mesh,[(x-side*.037,y,height(y)+rise) for y in (-.52,3.984,4.84+rise)],r,mat,10)


def portals(mesh,room):
    for wall in ("South","North"):
        for side in (-1,1):
            u = side*1.372
            for z,w,depth,h,mat in ((.143,.297,.32,.302,DARK_STONE),(.315,.29,.33,.042,GILT),
                    (1.39,.221,.266,2.115,WALNUT),(2.47,.28,.304,.093,DARK_STONE),
                    (2.546,.301,.339,.052,GILT)):
                wall_box(mesh,room,wall,u,z,.073,w,depth,h,mat,.009)
            for off in (-.073,.073):
                wall_box(mesh,room,wall,u+off,1.395,.206,.017,.021,2.07,GILT,.004)
        for z,w,h,d,mat in ((2.613,3.13,.082,.35,WALNUT),(2.671,3.16,.027,.36,GILT)):
            wall_box(mesh,room,wall,0,z,.094,w,d,h,mat,.005)
        if wall=="South":
            wall_box(mesh,room,wall,0,2.755,.085,3.18,.39,.127,STONE)


def receiving_areas(mesh):
    # 票务案上的槽留给游戏物件。来客把手套留在西侧等候桌。
    pedestal_table(mesh,-8.28,-3.78,height=.677,radius=.27)
    folios(mesh,-8.30,-3.685,.674,-5,stack=3)
    for x,y,angle,side in ((-8.233,-3.92,-10,1),(-8.323,-3.932,11,-1)):
        shape = [(-.027,.061),(.029,.060),(.034,.020),(.050,-.005),(.046,-.020),
                 (.031,-.010),(.031,-.049),(.021,-.071),(.011,-.066),(.007,-.083),
                 (-.004,-.081),(-.012,-.091),(-.022,-.087),(-.025,-.073),
                 (-.031,-.076),(-.036,-.059),(-.035,-.012)]
        a = math.radians(angle)
        n = len(shape)
        verts = [(x+u*side*math.cos(a)*s-v*math.sin(a)*s,
                  y+u*side*math.sin(a)*s+v*math.cos(a)*s,z)
                 for z,s in ((.673,.90),(.681,1),(.695,.90)) for u,v in shape]
        faces = [tuple(range(n)),tuple(range(2*n,3*n))]
        faces.extend((j*n+i,j*n+(i+1)%n,(j+1)*n+(i+1)%n,(j+1)*n+i)
                     for j in range(2) for i in range(n))
        mesh.part(verts,faces,"CloakBlue")
    # 东侧候客伞架。伞尖落在接水盘，手柄挂在架沿。
    x,y = 9.52,-.71
    lathe(mesh,(x,y,0),[(-.005,.192),(.026,.200),(.08,.173),(.093,.154)],DARK_STONE,24)
    lathe(mesh,(x,y,.76),[(-.052,.159),(-.018,.184),(.028,.186),(.063,.172)],WALNUT,24)
    for i in range(6):
        a = i*math.tau/6
        px,py = x+.151*math.cos(a),y+.151*math.sin(a)
        tube(mesh,[(px,py,.056),(px,py,.75)],.017,GILT,8)
    for xf,yf,dy in ((x-.051,y-.057,.047),(x+.072,y+.027,-.059)):
        lathe(mesh,(xf,yf,.065),[(0,.014),(.119,.021),(.50,.064),(.64,.04),(.69,.021)],
              "CloakBrown" if xf<x else "CloakBlue",12)
        tube(mesh,[(xf,yf,.736),(xf,yf,.911),(xf,yf+dy*.55,.955),
                   (xf,yf+dy,.931),(xf,yf+dy,.886)],.014,WALNUT,10)


def build(buffers, room, config, origin, sources):
    shell = buffers["shell"]
    north_wall(shell,room)
    auditorium_clock(shell,room)
    lantern_bays(shell,room)
    marble_inlay(shell)
    side_bays(shell,room)
    return_fan(shell,room)
    portals(shell,room)
    ceiling(shell)
    for side in (-1,1):
        stair_finish(shell,room,side)
    rug(shell,(0,-.05,0),2.42,9.69,repeats=3)
    for side in (-1,1):
        for x in (4.42,4.51):
            shell.box((side*x,0,.002),(.027,9.81,.008),DARK_STONE,bevel=.001)
    for block in room["fixtures"]:
        if block["id"]=="TicketGate":
            validator(shell,block)
        elif block["id"]=="ProgrammeRack":
            cabinet(shell,block)
    receiving_areas(shell)
    # 邻接夹层只参与反弹和 Blender 看样。
    env = buffers["environment"]
    env.box((0,8.63,5.62),(13.5,.22,4.6),"M2FohDamask",uv_scale=1.2)
    env.box((0,7.16,3.075),(15,2.91,.25),STONE,uv_scale=1.4)
    env.box((0,8.47,3.77),(13.5,.13,1.12),WALNUT)
    env.box((0,7.16,7.37),(15.5,3.12,.22),CEILING)
    for x in (-4.83,-2.0,2.0,4.83):
        env.box((x,8.44,5.1),(.14,.26,3.9),GILT,bevel=.01)


def marble_inlay(mesh):
    """Paired brass fillets bedded in the dark border of the ticket runner."""
    for sign in (-1,1):
        for x,w,z,mat in ((1.333,.209,.001,DARK_STONE),(1.247,.014,.004,GILT),
                          (1.417,.014,.004,GILT),(1.488,.028,.001,DARK_STONE)):
            mesh.box((sign*x,-.05,z),(w,9.635 if mat == GILT else 9.678,.009),mat)
        for i in range(-7,8):
            def rotate(v):
                x,y,z = v
                return (sign*1.333+.707107*(x-y),i*.638-.05+.707107*(x+y),z)
            for w,z,mat in ((.091,.0047,GILT),(.049,.0076,"FoyerViridian")):
                mesh.box((0,0,z),(w,w,.009),mat,transform=rotate)


def leaf(mesh,at,base,tip,width,depth,mat):
    """Faceted leaf with one raised vein and tapered ends, in the wall's local plane."""
    u,v = base
    x,y = tip
    length = math.hypot(x-u,y-v)
    p,q = width*(v-y)/length,width*(x-u)/length
    cx,cy = .55*u+.45*x,.55*v+.45*y
    verts = [at(a,b,depth) for a,b in ((u,v),(cx-p,cy-q),(x,y),(cx+p,cy+q))]
    verts.extend([at(cx,cy,depth+width*.67),at(cx,cy,depth-.024)])
    mesh.part(verts,[(i,(i+1)%4,4) for i in range(4)]+
                    [((i+1)%4,i,5) for i in range(4)],mat)


def auditorium_clock(mesh,room):
    # The gilded hands are fixed at ten past ten. No painted numbers or gameplay glyphs.
    z = 5.286
    def at(x,h,d):
        return (x,5.05-d,z+h)
    def medallion(r,d,h,mat,n=72,x=0,y=0):
        lathe(mesh,(0,0,0),[(0,r),(h*.69,r),(h,r*.962)],mat,n,
              transform=lambda v:at(x+v[0],y+v[1],d+v[2]))
    def ring(r,d,t,mat):
        # A closed sweep avoids a bright butt seam at the twelve o'clock index.
        from sets.m2aud_common import tube as closed_tube
        closed_tube(mesh,[at(r*math.cos(i*math.tau/96),r*math.sin(i*math.tau/96),d)
                          for i in range(96)],t,mat,10,guide=(0,1,0),closed=True)
    def radial(a,r,d):
        return at(r*math.sin(a),r*math.cos(a),d)
    for side in (-1,1):
        wall_box(mesh,room,"North",side*1.223,z,.061,.057,.104,3.288,DARK_STONE,.01)
        wall_box(mesh,room,"North",side*1.223,z,.116,.019,.027,3.134,GILT,.004)
    for radius,depth,height,mat in ((1.125,-.016,.119,DARK_STONE),(1.016,.092,.106,GILT),
                                    (.967,.169,.081,WALNUT),(.887,.212,.062,"FoyerViridian")):
        medallion(radius,depth,height,mat)
    for r,d,t,mat in ((1.086,.096,.041,GILT),(.952,.239,.028,GILT),(.863,.274,.019,GILT),
                      (.598,.274,.009,GILT),(.211,.277,.013,GILT)):
        ring(r,d,t,mat)
    for i in range(60):
        a = i*math.tau/60
        x,y = math.sin(a),math.cos(a)
        if i%5 == 0:
            leaf(mesh,at,(.617*x,.617*y),(.837*x,.837*y),.053,.28,GILT)
            medallion(.035,.231,.04,GILT,12,.925*x,.925*y)
        else:
            tube(mesh,[radial(a,.774,.279),radial(a,.825,.279)],.009,GILT,6)
        if i%5 == 2:
            medallion(.03,.097,.032,GILT,12,1.045*x,1.045*y)
    for i in range(16):
        a = i*math.tau/16
        x,y = math.sin(a),math.cos(a)
        leaf(mesh,at,(.23*x,.23*y),(.48*x,.48*y),.037,.275,"FoyerBronze")
    for a,r,d in ((-math.radians(55),.531,.34),(math.pi/3,.727,.39)):
        tube(mesh,[radial(a,-.142,d),radial(a,r,d)],.024,GILT,10)
        leaf(mesh,at,(.136*math.sin(a),.136*math.cos(a)),(r*math.sin(a),r*math.cos(a)),.055,d,GILT)
    medallion(.116,.257,.158,GILT,32)
    medallion(.064,.398,.055,"FoyerViridian",24)
    for up in (-1,1):
        for i in range(-4,5):
            a = i*.179
            outer = (1.465 if i%2==0 else 1.288)-.069*abs(i)
            leaf(mesh,at,(.93*math.sin(a),up*.93*math.cos(a)),
                 (outer*math.sin(a),up*outer*math.cos(a)),.079,.056,GILT)


def lantern_bays(mesh,room):
    """Recessed ginkgo panels and small window crowns flank the ticket clock."""
    for sign in (-1,1):
        x = sign*3.27
        def at(u,z,d):
            return (x+u,5.05-d,z)
        # Inset everything beneath the lamp within the existing wall reveal.
        for w,h,depth,thick,mat in ((2.365,2.437,.021,.032,WALNUT),(2.292,2.352,.036,.016,GILT),
                                    (2.238,2.294,.041,.022,"FoyerViridian")):
            wall_box(mesh,room,"North",x,1.819,depth,w,thick,h,mat,.009)
        for side in (-1,1):
            for dx,height in ((.991,2.76),(.947,2.702)):
                tube(mesh,[at(side*dx,h,.059) for h in (.804,height)],.011,GILT,7)
            path = [(side*.99,.807),(side*.762,.807),(side*.608,.933),(side*.077,.933)]
            tube(mesh,[at(u,z,.062) for u,z in path],.014,GILT,8)
            # Brass stems run up from the same foot, just below the wall light.
            for k in range(5):
                outer = .107+.166*k
                tip = 2.433-.041*k-.024*k*k
                foot = .018+.034*k
                path = [(side*(foot+(outer-foot)*t**1.63),1.012+(tip-1.012)*t) for t in (i/10 for i in range(8))]
                end = (side*(outer+.034*k),tip+.064)
                # The stem terminates inside its leaf, behind the raised vein.
                join = tuple(.64*a+.36*b for a,b in zip(path[-1],end))
                tube(mesh,[at(u,h,.060) for u,h in path+[join]],.013,GILT,7)
                leaf(mesh,at,path[-1],end,.037,.061,GILT)
            for z in (4.005,6.606):
                wall_box(mesh,room,"North",x+side*1.257,z,.138,.218,.214,.136,GILT,.015)
        for z,w,mat in ((.944,.341,GILT),(1.014,.354,"FoyerBronze")):
            wall_box(mesh,room,"North",x,z,.056,w,.027,.057,mat,.008)
        for z,h,w,d,mat in ((3.972,.103,3.04,.239,DARK_STONE),(4.048,.036,3.087,.268,GILT),
                            (6.566,.096,3.006,.183,WALNUT),(6.657,.067,3.123,.224,STONE)):
            wall_box(mesh,room,"North",x,z,.054,w,d,h,mat,.009)
        for foot,depth,r,mat in ((6.651,.132,.051,DARK_STONE),(6.665,.182,.018,GILT)):
            tube(mesh,[at(1.41*math.cos(i*math.pi/32),foot+.425*math.sin(i*math.pi/32),depth)
                       for i in range(33)],r,mat,10)
        for i in range(-4,5):
            leaf(mesh,at,(i*.034,6.628),(i*.211,7.054-.017*i*i),.052,.093,GILT)


def return_fan(mesh,room):
    # A fanlight above 101 echoes the clock across the hall, clear of the door plate.
    def at(x,h,d):
        return (x,-5.05+d,4.214+h)
    wall_box(mesh,room,"South",0,4.209,.049,2.587,.23,.134,WALNUT,.019)
    wall_box(mesh,room,"South",0,4.142,.113,2.653,.149,.036,GILT,.006)
    for radius,depth,width,mat in ((1.195,.06,.104,WALNUT),(1.187,.163,.028,GILT),
                                   (1.057,.072,.016,GILT),(.407,.083,.032,GILT)):
        tube(mesh,[at(radius*math.cos(t),radius*math.sin(t)+(.022 if mat == GILT else 0),depth)
                   for t in (j*math.pi/48 for j in range(49))],width,mat,10)
    for i in range(15):
        a=(i+.5)*math.pi/15
        c,h=math.cos(a),math.sin(a)
        reach=1.118 if i%2 else .953
        leaf(mesh,at,(.377*c,.377*h),(reach*c,reach*h),.066,.077,GILT)
    for r,d,h,mat in ((.316,-.021,.163,WALNUT),(.233,.126,.051,GILT),(.185,.16,.045,"FoyerViridian")):
        lathe(mesh,(0,0,0),[(0,r),(h*.76,r),(h,r*.94)],mat,48,
              transform=lambda v:at(v[0],-v[1],d+v[2]))
