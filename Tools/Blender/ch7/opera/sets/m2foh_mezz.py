"""夹层栏板、窗侧借光和等候座。"""
from geometry import profile
from interiors import chair, lathe
from sets.m2foh_architecture import (
    CEILING, DARK_STONE, EDGE, GILT, PLASTER, STONE, WALNUT,
    folios, pedestal_table, rug, wall_box,
)


def build(buffers, room, config, origin, sources):
    shell = buffers["shell"]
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
