"""夹层栏板、窗侧借光和等候座。"""
import math

from geometry import profile, unblocked
from interiors import chair, holes_for, lathe
from sets.m2foh_architecture import (
    CEILING, DARK_STONE, EDGE, GILT, PLASTER, STONE, WALNUT,
    chamfer_box, folios, pedestal_table, rug, tube, wall_box,
)


def build(buffers, room, config, origin, sources):
    shell = buffers["shell"]
    stone_border(shell)
    dado(shell,room)
    for sign in (-1,1):
        sunburst(shell,room,sign)
    rug(shell,(0,0,0),1.32,27.36,turns=True,repeats=12)
    for x in (-13.4,-11.36,-8.09,-5.19,-1.65,0,1.65,5.19,8.09,10.32,13.4):
        profile(shell,[(x,-1.496),(x,1.496)],[(-.118,4.21),(.118,4.21),(.118,4.126),
                (.092,4.107),(.067,4.103),(.067,4.052),(.045,4.036),(-.045,4.036),
                (-.067,4.052),(-.067,4.103),(-.092,4.107),(-.118,4.126)],CEILING)
        for off in (-.103,.103):
            shell.box((x+off,0,4.133),(.026,2.979,.031),GILT,bevel=.005)
    for x in (-3.3,3.3):
        for z,span,depth,mat in ((.529,3.10,.142,WALNUT),(.758,3.14,.183,DARK_STONE),
                                  (.781,3.16,.21,GILT)):
            height = .419 if z<.53 else .06 if z<.77 else .029
            wall_box(shell,room,"South",x,z,.052,span,depth,height,mat)
        for i in range(9):
            wall_box(shell,room,"South",x+(i-4)*.321,.532,.133,.055,.065,.398,EDGE,.009)
        # The sill projects into the room. Keep the entire glass and its sight line clear.
        wall_box(shell,room,"South",x,.846,.085,3.194,.236,.096,EDGE)
        for offset in (-1.24,-.64,0,.64,1.24):
            u = x+offset
            tube(shell,[(u,-1.397,.534),(u,-1.334,.609),(u,-1.312,.781)],.032,GILT,8)
        for side in (-1,1):
            u = x+side*1.56
            wall_box(shell,room,"South",u,2.10,.042,.114,.135,2.43,EDGE)
            wall_box(shell,room,"South",u,2.10,.111,.019,.024,2.38,GILT,.004)
        wall_box(shell,room,"South",x,3.38,.057,3.32,.172,.148,WALNUT)
        wall_box(shell,room,"South",x,3.447,.107,3.38,.153,.034,GILT,.005)
    # Project the ceiling rhythm onto the north wall, clear of the lamp arms.
    for x in (-8.09,-5.19,-1.65,1.65,5.19,8.09,10.32):
        wall_box(shell,room,"North",x,2.39,.017,.137,.084,3.06,WALNUT)
        wall_box(shell,room,"North",x,2.39,.061,.023,.014,2.98,GILT,.004)
        for z,span,h,mat in ((.927,.19,.106,EDGE),(3.87,.213,.114,EDGE),
                             (3.941,.24,.029,GILT),(4.013,.259,.119,WALNUT)):
            inset,depth = (.019,.094) if z<1 else (.054,.19)
            wall_box(shell,room,"North",x,z,inset,span,depth,h,mat,.006)
    for lamp in config["m2fohSconces"]:
        x,z = lamp["offset"],lamp["height"]
        wall = lamp["wall"]
        if wall == "North" and x == 10.41:
            continue
        wall_box(shell,room,wall,x,z,.014,.283,.059,.504,EDGE,.017)
        for dz in (-.219,.219):
            wall_box(shell,room,wall,x,z+dz,.049,.237,.02,.021,GILT,.004)
    for side in (-1,1):
        shell.box((0,side*.659,.006),(27.32,.019,.009),EDGE,grain_axis=0)
    # 观众把围巾搁在靠窗尽头的空椅上。另一端的页册已经合拢。
    for x,y in ((-4.54,1.10),(9.1,1.12)):
        pedestal_table(shell,x,y,.622,.219)
        folios(shell,x,y,.620,13,stack=3)
    chair(shell,(8.52,.94,0),180,"BoxSeatVelvet")
    shell.box((8.49,.94,.49),(.28,.19,.042),"M1bShawl",bevel=.018)
    shell.box((8.51,.853,.477),(.21,.056,.073),"M1bShawl",bevel=.018)
    chair(shell,(-5.06,.94,0),180,"BoxSeatVelvet")
    # 从本房窗口看到的前厅只做烘焙反弹体，由真实房间承接实机场景。
    env = buffers["environment"]
    env.box((0,-7.25,6.8),(21.0,10.2,.21),CEILING)
    env.box((0,-12.17,1.78),(21.0,.23,10.11),"M2FohDamask",uv_scale=1.2)
    env.box((0,-7.16,-3.3),(21.0,10.3,.22),DARK_STONE)
    for side in (-1,1):
        env.box((side*10.35,-7.29,1.78),(.25,10.04,10.11),"M2FohDamask",uv_scale=1.2)
        for y in (-10.84,-7.42,-4.12):
            env.box((side*10.19,y,.46),(.4,.54,7.18),STONE,bevel=.018)
        for z in (3.96,4.24,4.86):
            env.box((side*10.00,-7.19,z),(.23,10.0,.18),DARK_STONE,bevel=.02)
        for x in (-5.2,-1.85,1.85,5.2):
            env.box((x,-11.99,1.41),(.51,.36,10.02),STONE,bevel=.015)
        for i in range(14):
            z = -.09-i*.20
            y = -2.49-i*.319
            env.box((side*6.5,y,(z-3.2)/2),(3.0,.318,z+3.2),STONE,bevel=.003)
        for i in range(8):
            lathe(env,(side*5.02,-2.56-i*.55,-.12-i*.33),
                  [(0,.058),(.52,.043),(.95,.051)],GILT,12)


def stone_border(mesh):
    """Stone slips bed into the limestone subfloor. Stop short of the carpet braid."""
    for sign in (-1,1):
        for y,width,mat in ((.716,.075,DARK_STONE),(.771,.018,GILT),(1.378,.08,DARK_STONE)):
            mesh.box((0,sign*y,.0005),(27.98,width,.009),mat)
        for i in range(-14,14):
            x=i+.5
            chamfer_box(mesh,(x,sign*1.059,-.008),(.994,.548,.026),STONE,.006,uv_scale=1.21)
            if i%2==0:
                def diamond(v):
                    u,t,h=v
                    return (x+(u-t)*.707107,sign*1.059+(u+t)*.707107,h)
                mesh.box((0,0,.003),(.175,.175,.010),DARK_STONE,transform=diamond)
                mesh.box((0,0,.007),(.084,.084,.006),GILT,transform=diamond)


def dado(mesh,room):
    # Keep the panels out of the reveal as well as the portal itself.
    for wall in ("North","South"):
        holes=holes_for(room,wall,trim=True)
        for a,b,c,d in unblocked(-13.94,13.94,.19,.72,holes):
            if b-a<.46 or d-c<.5:
                continue
            count=max(1,round((b-a)/1.08))
            pitch=(b-a)/count
            for i in range(count):
                x=a+(i+.5)*pitch
                wall_box(mesh,room,wall,x,.461,.015,pitch-.067,.057,.51,EDGE,.012)
                wall_box(mesh,room,wall,x,.46,.043,pitch-.14,.025,.433,WALNUT,.009)
                wall_box(mesh,room,wall,x,.62,.055,pitch-.21,.012,.014,GILT,.003)
    for x in (-8.09,-5.19,-1.65,1.65,5.19,8.09,10.32):
        for du in (-.046,.046):
            wall_box(mesh,room,"North",x+du,2.37,.059,.023,.029,2.625,EDGE,.006)
        for z in (1.042,3.755):
            wall_box(mesh,room,"North",x,z,.069,.172,.054,.044,GILT,.009)


def sunburst(mesh,room,sign):
    """A carved, blind arch at either end. Local u runs right across the face."""
    wall="East" if sign>0 else "West"
    def at(u,z,depth):
        return (sign*(14.1-depth),-sign*u,z)
    def arc(r,z,depth,thick,mat):
        tube(mesh,[at(r*math.cos(a*math.pi/36),z+r*math.sin(a*math.pi/36),depth)
                   for a in range(37)],thick,mat,10)
    def boss(u,z,depth,r,mat):
        lathe(mesh,(0,0,0),[(0,r),(.012,r),(.021,r*.91)],mat,32 if r>.15 else 10,
              transform=lambda v:at(u+v[0],z+v[1],depth+v[2]))
    for u in (-1.074,1.074):
        wall_box(mesh,room,wall,u,1.707,.039,.195,.127,1.656,WALNUT,.017)
        for du in (-.056,.056):
            wall_box(mesh,room,wall,u+du,1.695,.105,.018,.022,1.352,GILT,.004)
        for z in (.99,2.414):
            wall_box(mesh,room,wall,u,z,.071,.273,.167,.094,EDGE,.012)
            wall_box(mesh,room,wall,u,z+.056,.098,.249,.119,.022,GILT,.004)
    for r,depth,thick,mat in ((1.081,.048,.094,WALNUT),(1.15,.108,.018,GILT),
                               (1.012,.107,.022,GILT),(.945,.047,.039,EDGE)):
        arc(r,2.477,depth,thick,mat)
    for z,h,w,depth,mat in ((.975,.139,2.07,.073,EDGE),(1.055,.026,1.98,.09,GILT),
                            (1.215,.283,1.952,.046,WALNUT),(1.39,.096,2.08,.091,EDGE)):
        wall_box(mesh,room,wall,0,z,depth,w,depth*2+.01,h,mat,.007)
    for i in range(-5,6):
        boss(.161*i,1.219,.087,.037 if i%2 else .024,GILT)
    z=2.373
    boss(0,z,.003,.893,EDGE)
    boss(0,z,.021,.848,"BoxSeatVelvet")
    # The gap at the bottom of each torus is bridged by the keystone.
    for r,depth,thick in ((.847,.05,.022),(.783,.045,.009),(.332,.054,.018)):
        tube(mesh,[at(r*math.sin(a*math.pi/32),z+r*math.cos(a*math.pi/32),depth)
                   for a in range(-31,32)],thick,GILT,8)
        wall_box(mesh,room,wall,0,z-r,depth,.209 if r>.4 else .092,.052,.05,GILT,.007)
    count=16 if sign<0 else 12
    for i in range(count):
        a=math.tau*i/count
        def ray(u,v,h):
            return at(u*math.cos(a)+v*math.sin(a),z+v*math.cos(a)-u*math.sin(a),h)
        length=.735 if i%2==0 else .59
        # A faceted leaf, with two faces catching the light at different angles.
        corners=[(0,.22),(.085,.461),(0,length),(-.085,.461)]
        verts=[ray(u,v,.036) for u,v in corners]+[ray(0,.461,.117)]
        mesh.part(verts,[(3,2,1,0),(0,1,4),(1,2,4),(2,3,4),(3,0,4)],GILT)
        if i%2:
            boss(.687*math.sin(a),z+.687*math.cos(a),.038,.041,GILT)
    for depth,r,mat in ((.039,.244,GILT),(.058,.203,EDGE),(.076,.148,GILT),(.094,.089,DARK_STONE)):
        boss(0,z,depth,r,mat)
