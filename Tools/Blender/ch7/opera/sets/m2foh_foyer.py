"""正厅的双梯、柱式、天花和迎客陈设。"""
import math

from geometry import WALLS, profile, unblocked, xyz
from interiors import lathe
from sets.m2foh_architecture import (
    CEILING, DARK_STONE, GILT, PLASTER, STONE, WALNUT, cabinet, chamfer_box, folios,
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
                (1.72,2.79,.09,2.98,STONE),
                (1.81,2.49,.032,2.57,"M2FohDamask"),
                (3.442,3.20,.147,.146,STONE),
                (3.532,3.15,.155,.036,GILT),
                (3.819,3.20,.136,.069,STONE)]:
            wall_box(mesh,room,"North",x,z,.035,w,dp,h,mat)
        for u in (x-1.263,x+1.263):
            wall_box(mesh,room,"North",u,1.81,.086,.027,.023,2.60,GILT,.004)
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


def chandelier(mesh, glow):
    # 主厅新增的吊灯在中轴，运行时旧吊灯的右后方位置单独留空。
    y = 1.59
    base = (0,y,0)
    lathe(mesh,base,[(5.25,.041),(5.33,.123),(5.47,.155),(5.54,.25),(5.59,.23),
                    (5.64,.174),(5.79,.139),(6.68,.085),(9.82,.064),(9.92,.15)],
          GILT,sides=24)
    for height,radius in ((5.88,1.23),(6.54,.67)):
        section = [(-.056,-.076),(0,-.091),(.059,-.076),(.077,-.046),
                   (.077,.046),(.055,.067),(-.055,.067),(-.077,.046),(-.077,-.046)]
        sides = 56
        verts = [((radius+r)*math.cos(i*math.tau/sides),y+(radius+r)*math.sin(i*math.tau/sides),height+z)
                 for r,z in section for i in range(sides)]
        faces = []
        for j in range(len(section)):
            for i in range(sides):
                k,next_j = (i+1)%sides,(j+1)%len(section)
                faces.append((j*sides+i,j*sides+k,next_j*sides+k,next_j*sides+i))
        mesh.part(verts,faces,GILT)
        for i in range(12):
            angle = i*math.tau/12
            c,s = math.cos(angle),math.sin(angle)
            def p(r,z):
                return (c*r,y+s*r,z)
            tube(mesh,[p(.17,height+.06),p(radius*.42,height-.11),
                       p(radius*.76,height-.09),p(radius,height+.008),
                       p(radius*1.11,height+.181)],.032,GILT,10)
            lathe(mesh,p(radius*1.11,height+.17),[(-.018,.041),(.034,.071),
                                                  (.079,.102),(.114,.076)],GILT,16)
            lathe(glow,p(radius*1.11,height+.268),[(0,.056),(.084,.084),
                                                   (.203,.073),(.259,.037),(.272,.011)],
                  "LandingLamp",sides=12)
            lathe(mesh,p(radius,height-.152),[(-.038,.031),(.007,.056),(.058,.051),
                                               (.109,.035)],"M2FohCutCrystal",sides=8)
    for i in range(12):
        a = (i+.51)*math.tau/12
        t = math.cos(a),math.sin(a)
        tube(mesh,[(.15*t[0],y+.15*t[1],7.32),(.35*t[0],y+.35*t[1],6.94),
                   (.63*t[0],y+.63*t[1],6.63),(.93*t[0],y+.93*t[1],6.26),
                   (1.23*t[0],y+1.23*t[1],5.92)],.024,GILT,10)
    lathe(mesh,base,[(5.094,.028),(5.182,.099),(5.298,.067),(5.345,.042)],
          "M2FohCutCrystal",sides=12)
    rosette(mesh,(0,y,9.91),.63,PLASTER)


def stair_finish(mesh, room, side):
    prefix = "StairW_" if side<0 else "StairE_"
    flights = [f for f in room["fixtures"] if f["id"].startswith(prefix)]
    parts = staircase(mesh,flights[:-1],1,carpet=2.48)
    p,s = xyz(flights[-1]["center"]),xyz(flights[-1]["size"])
    top = p.z+s.z/2
    mesh.box(p,(s.x+.025,s.y,s.z),STONE,bevel=.008)
    rug(mesh,(p.x,p.y-.045,top),2.48,1.15)
    for edge in (-1,1):
        x = p.x+edge*1.454
        handrail(mesh,parts,x,1,4.74)
        # 木护栏柱脚压进楼梯侧边石带。
        for step,size in parts:
            z = step.z+size.z/2
            chamfer_box(mesh,(x,step.y,z-.035),(.102,size.y-.003,.084),DARK_STONE,.008)
        mesh.box((x,4.39,top-.046),(.104,1.286,.082),DARK_STONE,bevel=.007)
    x = p.x-side*1.542
    profile(mesh,[(x,-.98),(x,4.98)],[(-.049,-.01),(.046,-.01),(.046,.142),
                                        (.025,.181),(-.049,.181)],DARK_STONE)
    for i,(y,z) in enumerate(((.63,.29),(1.59,.55),(2.55,.82),(3.57,1.10),(4.46,1.10))):
        w = .89 if i < 4 else .81
        h = 2*z-.24
        mesh.box((x-side*.014,y,.202+h/2),(.056,w,h),DARK_STONE,bevel=.009)
        mesh.box((x-side*.040,y,.204+h/2),(.023,w-.10,h-.077),STONE,bevel=.006)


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
    side_bays(shell,room)
    ceiling(shell)
    chandelier(shell,buffers["glow"])
    for side in (-1,1):
        stair_finish(shell,room,side)
    rug(shell,(0,-.05,0),2.42,9.69,repeats=3)
    for side in (-1,1):
        for x in (4.42,4.51):
            shell.box((side*x,0,.002),(.027,9.81,.008),DARK_STONE,bevel=.001)
    for block in room["fixtures"]:
        if block["id"] in {"TicketGate","ProgrammeRack"}:
            cabinet(shell,block,stone_top=block["id"]=="TicketGate")
    receiving_areas(shell)
    # 邻接夹层只参与反弹和 Blender 看样。
    env = buffers["environment"]
    env.box((0,8.63,5.62),(13.5,.22,4.6),"M2FohDamask",uv_scale=1.2)
    env.box((0,7.16,3.075),(15,2.91,.25),STONE,uv_scale=1.4)
    env.box((0,8.47,3.77),(13.5,.13,1.12),WALNUT)
    env.box((0,7.16,7.37),(15.5,3.12,.22),CEILING)
    for x in (-4.83,-2.0,2.0,4.83):
        env.box((x,8.44,5.1),(.14,.26,3.9),GILT,bevel=.01)
