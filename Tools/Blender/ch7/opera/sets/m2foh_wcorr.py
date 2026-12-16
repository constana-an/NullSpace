"""西廊的迎客端、衣帽间转角和暂收的门厅器具。"""
import math
from geometry import unblocked
from interiors import holes_for, lathe
from sets.m2foh_architecture import DARK_STONE, STONE, chamfer_box
from sets.m2foh_architecture import CEILING, EDGE, GILT, WALNUT, folios, pedestal_table, rug, trim_band, tube, wall_box


def build(buffers, room, config, origin, sources):
    shell = buffers["shell"]
    rug(shell,(0,0,0),1.46,9.32,turns=True,repeats=5)
    for x in (-4.26,-3.06,-1.73,-.4,.93,2.26,3.65,4.59):
        shell.box((x,0,3.713),(.101,3.505,.228),CEILING,bevel=.021)
        shell.box((x,0,3.598),(.055,3.22,.032),GILT,bevel=.007)
    for wall in ("North","South"):
        trim_band(shell,room,wall,3.514,.042,.081,EDGE,.033)
    # Frame the turn to the cloakroom in the same profile as the door out of the foyer.
    u = next(d["offset"] for d in room["doors"] if d["label"]=="105")
    stonework(shell,u)
    joinery(shell,room,config)
    for side in (-1,1):
        x = u+side*1.37
        for z,w,h,dp,mat in ((.126,.267,.268,.206,EDGE),(.276,.249,.032,.214,GILT),
                             (1.302,.193,2.028,.127,WALNUT),(2.35,.244,.12,.181,EDGE)):
            wall_box(shell,room,"North",x,z,.023,w,dp*.55,h,mat,.007)
        wall_box(shell,room,"North",x,1.31,.059,.027,.019,1.973,GILT,.004)
        shell.box((u+side*.96,1.195,.005),(.024,.979,.01),GILT)
        shell.box((0,side*.738,.004),(9.32,.021,.01),EDGE)
    for z,h,w,mat in ((2.45,.126,3.02,WALNUT),(2.526,.028,3.12,GILT),(2.594,.117,3.20,EDGE)):
        wall_box(shell,room,"North",u,z,.058,w,.21,h,mat,.006)
    rug(shell,(u,1.224,0),1.86,.96)
    for lamp in config["m2fohSconces"]:
        wall = lamp["wall"]
        u,z = lamp["offset"],lamp["height"]
        for off in (-.61,.61):
            wall_box(shell,room,wall,u+off,2.16,.033,.041,.044,2.474,WALNUT,.005)
        for height in (.923,3.409):
            wall_box(shell,room,wall,u,height,.036,1.256,.071,.049,EDGE,.006)
        wall_box(shell,room,wall,u,z-.024,.019,.286,.072,.51,WALNUT,.014)
        for side in (-1,1):
            wall_box(shell,room,wall,u+side*.107,z-.023,.054,.022,.023,.437,GILT,.004)
    # 衣帽员翻过一摞节目单，托盘旁放折好的伞套。
    x,y = .57,1.475
    pedestal_table(shell,x,y,.653,.247)
    folios(shell,x-.052,y,.653,14,stack=4)
    shell.box((x+.124,y-.029,.679),(.081,.196,.047),"M1bShawl",bevel=.021)
    for v in (y-.092,y+.025):
        shell.box((x+.126,v,.701),(.081,.019,.022),"TicketDeskLeather",bevel=.006)
    # 靠西端的回收篮和铜提手与地毯的暗端相接。
    x,y = -3.73,-1.34
    lathe(shell,(x,y,0),[(-.006,.146),(.041,.163),(.081,.169),(.335,.207),(.371,.215)],
          WALNUT,sides=20)
    lathe(shell,(x,y,.351),[(0,.22),(.022,.226),(.045,.215)],GILT,sides=20)
    for sign in (-1,1):
        tube(shell,[(x+sign*.197,y-.08,.322),(x+sign*.234,y-.066,.402),
                    (x+sign*.234,y+.066,.402),(x+sign*.197,y+.08,.322)],.013,GILT,8)


def stonework(mesh,turn):
    # Return the inlaid borders around the narrow carpet at the cloakroom.
    for side in (-1,1):
        spans = [(-4.68,4.68)] if side < 0 else [(-4.68,turn-.98),(turn+.98,4.68)]
        for left,right in spans:
            w = right-left
            for y,width,mat in ((.792,.074,DARK_STONE),(.844,.013,GILT),(1.644,.101,DARK_STONE)):
                mesh.box(((left+right)/2,side*y,.0003),(w,width,.009),mat)
            count = round(w/.928)
            pitch = w/count
            for i in range(count):
                x = left+(i+.5)*pitch
                chamfer_box(mesh,(x,side*1.221,-.009),(pitch-.012,.725,.029),STONE,.007,1.21)
                # A brass pin in each alternating breccia lozenge.
                if i%2 == 0:
                    def rotated(v):
                        a,b,z = v
                        return (x+.707107*(a-b),side*1.221+.707107*(a+b),z)
                    for size,z,mat in ((.179,.002,DARK_STONE),(.115,.005,GILT),(.075,.0075,DARK_STONE)):
                        mesh.box((0,0,z),(size,size,.011),mat,transform=rotated)


def joinery(mesh,room,config):
    for wall in ("South","North"):
        for a,b,c,d in unblocked(-4.69,4.69,.185,.729,holes_for(room,wall,trim=True)):
            if b-a < .41 or d-c < .53:
                continue
            count = round((b-a)/.96) or 1
            step = (b-a)/count
            for i in range(count):
                x = a+(i+.5)*step
                wall_box(mesh,room,wall,x,.457,.009,step-.054,.048,.512,EDGE,.012)
                wall_box(mesh,room,wall,x,.458,.03,step-.138,.022,.428,WALNUT,.011)
                for z in (.298,.618):
                    wall_box(mesh,room,wall,x,z,.042,step-.235,.012,.013,GILT,.003)
    for lamp in config["m2fohSconces"]:
        wall,x = lamp["wall"],lamp["offset"]
        sign = 1 if wall=="North" else -1
        for side in (-1,1):
            u = x+.61*side
            wall_box(mesh,room,wall,u,2.158,.042,.095,.075,2.392,EDGE,.009)
            wall_box(mesh,room,wall,u,2.148,.081,.016,.014,2.151,GILT,.003)
            for z in (1.02,3.282):
                wall_box(mesh,room,wall,u,z,.053,.157,.105,.112,WALNUT,.009)
                wall_box(mesh,room,wall,u,z+.026,.098,.164,.029,.022,GILT,.004)
            tube(mesh,[(x+side*r,sign*1.739,h) for r,h in
                       ((.497,1.134),(.497,2.79),(.46,2.966),(.35,3.085),(.18,3.16),(0,3.196))],
                 .012,GILT,8)
        wall_box(mesh,room,wall,x,1.135,.037,1.013,.023,.026,GILT,.004)
    # The relief is opposite the turn, in the wide bay between the last two lamps.
    lyre(mesh,room,-1.657)



def curve(points):
    """Sample each span of a Catmull-Rom spline, preserving both attachment points."""
    pts = [points[0],*points,points[-1]]
    for i in range(len(points)-1):
        for t in (0,.2,.4,.6,.8):
            yield tuple(b+.5*t*((c-a)+t*((2*a-5*b+4*c-d)+t*(3*b-3*c+d-a)))
                        for a,b,c,d in zip(*pts[i:i+4]))
    yield points[-1]


def lyre(mesh,room,x):
    z = 2.054
    def front(u,h,depth):
        return (x+u,-1.775+depth,z+h)
    def oval(w,h,inset,mat):
        lathe(mesh,(0,0,0),[(0,1),(.019,1),(.028,.975)],mat,48,
              transform=lambda v:front(-w*v[0],h*v[1],inset+v[2]))
    oval(.78,.931,-.012,EDGE)
    oval(.725,.867,.013,GILT)
    oval(.691,.832,.038,"WestLacquer")
    for a,b in ((.658,.795),(.626,.758)):
        tube(mesh,[front(a*math.sin(i*math.pi/32),b*math.cos(i*math.pi/32),.067)
                   for i in range(-31,32)],.009,GILT,7)
    for sign in (-1,1):
        path = [(.001,-.395),(.178,-.367),(.289,-.263),(.345,-.101),
                (.312,.103),(.289,.278),(.329,.398),(.411,.47),(.473,.439),(.449,.363)]
        tube(mesh,[front(sign*u,h,.086) for u,h in curve(path)],.033,GILT,12)
        tube(mesh,[front(sign*u,h,.079) for u,h in
                   curve([(.157,-.307),(.214,-.233),(.254,-.11),(.227,.175),(.26,.315)])],.013,GILT,8)
        for u,h,r in ((.449,.363,.039),(.157,-.307,.021)):
            lathe(mesh,(0,0,0),[(0,r),(.017,r),(.031,.72*r)],GILT,16,
                  transform=lambda v:front(sign*u-v[0],h+v[1],.092+v[2]))
    for i in range(-3,4):
        tube(mesh,[front(i*.048,h,.078) for h in (-.28,.297)],.007,GILT,6)
    for h,w,t,mat in ((.298,.641,.045,GILT),(-.275,.512,.074,GILT),
                      (-.417,.231,.13,WALNUT),(-.496,.433,.048,GILT),
                      (-.54,.506,.048,EDGE),(-.781,.202,.072,GILT)):
        wall_box(mesh,room,"South",x,z+h,.082,w,.052,t,mat,.008)
