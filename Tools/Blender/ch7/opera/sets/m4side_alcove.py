"""一个人补戏服的壁龛。矮柜是谱页插槽原有碰撞盒的外观。"""
import math

from interiors import lathe
from sets.m4side_common import BRASS, IRON, OAK, STEEL, rod, tube


def build(buffers, room, config, origin, sources):
    shell = buffers["shell"]
    for x in (.81,1.195):
        for y in (-.54,.54):
            shell.box((x,y,.461),(.072,.082,.929),OAK,bevel=.009,grain_axis=2)
    shell.box((1.01,0,.492),(.407,1.08,.071),OAK,bevel=.009,grain_axis=1)
    shell.box((1.073,0,.74),(.347,1.11,.41),OAK,bevel=.012,grain_axis=2)
    shell.box((1.04,0,.948),(.585,1.217,.078),OAK,bevel=.013,grain_axis=1)
    for y in (-.286,.286):
        shell.box((.891,y,.719),(.036,.537,.365),OAK,bevel=.009,grain_axis=2)
        shell.box((.863,y,.721),(.025,.431,.256),OAK,bevel=.008,grain_axis=2)
        rod(shell,(.85,y,.757),(.822,y,.757),.024,BRASS,14)
    shell.box((1.005,0,.257),(.405,1.084,.047),OAK,bevel=.007,grain_axis=1)
    # 裁线布压在窄搁板上，谱页台面留给运行时插槽。
    shell.box((.981,-.974,.791),(.549,.627,.058),OAK,bevel=.010,grain_axis=1)
    for y in (-1.191,-.746):
        rod(shell,(1.235,y,.546),(.804,y,.766),.018,IRON,10)
        shell.box((1.238,y,.613),(.034,.092,.172),IRON,bevel=.006)
    for x,y,z,w,d in ((.855,-.898,.828,.218,.234),(.861,-.873,.846,.226,.212),(.853,-.896,.864,.201,.224)):
        shell.box((x,y,z),(w,d,.023),"SideBlueCloth",bevel=.009,
                  transform=lambda p:(p.x,p.y+.08*(p.x-x),p.z))
    for y,h in ((-1.206,.109),(-1.074,.078)):
        x,z=1.03,.818
        lathe(shell,(x,y,z),[(0,.039),(.012,.043),(h-.012,.043),(h,.038)],OAK,20)
        lathe(shell,(x,y,z),[(.011,.032),(.020,.048),(h-.019,.048),(h-.011,.032)],
              "SideGoldCloth" if y<-1.1 else "SideBlueCloth",20)
        lathe(shell,(x,y,z),[(h-.004,.016),(h+.006,.016)],IRON,12)
        for t in (.028,h-.026):
            lathe(shell,(x,y,z),[(t-.002,.052),(t+.002,.052)],OAK,20)
    # A hanging cut edge follows the fold over the lip. Keep the page seat clear.
    verts,faces = [],[]
    for i in range(13):
        y = -.89+(i-6)*.018
        x = .697+.006*math.cos(i*1.52)
        depth = .59+.012*math.cos(i*.83)-.032*(i/12)
        if i in (0,12):
            tube(shell,[(.791,y,.859),(x+.018,y,.858),(x-.001,y,.828),
                        (x-.001,y,depth)],.004,"SideGoldCloth",6)
        verts.extend([(.788,y,.862),(x+.018,y,.855),(x,y,.836),(x-.003,y,.795),
                      (x-.006,y,depth+.018),(x-.011,y,depth)])
        if i:
            for k in range(5):
                j = (i-1)*6+k
                faces.append((j,j+1,j+7,j+6))
    shell.part(verts,faces,"SideBlueCloth",smooth=True,uv_scale=.3)
    for y in (-.54,.54):
        shell.box((.811,y,.401),(.102,.107,.083),OAK,bevel=.011)
        shell.box((.812,y,.419),(.129,.134,.012),BRASS,bevel=.003)
        shell.box((.811,y,.063),(.106,.118,.127),IRON,bevel=.008)
    shell.box((.753,0,.923),(.033,1.194,.025),BRASS,bevel=.004)
    shell.box((.787,0,.884),(.061,1.129,.051),OAK,bevel=.009)
    # 一把裁布剪。用一对椭圆指环和相交的剪刃表现展开的姿势。
    for side in (-1,1):
        x,y,z=.773,-1.172+side*.034,.825+side*.004
        tube(shell,[(x+.036*math.cos(i*math.tau/24),y+.023*math.sin(i*math.tau/24),z)
                    for i in range(24)],.007,IRON,8)
        rod(shell,(x+.029,y,z),(.857,-1.172,z),.008,STEEL)
        shell.box((.914+side*.006,-1.172-side*.017,z),(.136,.021,.013),STEEL,bevel=.004,
                  transform=lambda p:(p.x,p.y-side*.27*(p.x-.914),p.z))
    rod(shell,(.857,-1.172,.817),(.857,-1.172,.845),.013,BRASS,10)

    # 墙上挂着留待下次补的衣领，挂钉与裁剪台保持分开。
    shell.box((1.229,-.873,1.63),(.058,.706,.122),OAK,bevel=.008,grain_axis=1)
    for y in (-1.077,-.874,-.665):
        tube(shell,[(1.24,y,1.603),(1.182,y,1.613),(1.146,y,1.625),
                    (1.149,y,1.666)],.012,BRASS)
    tube(shell,[(1.181,-1.077,1.62),(1.143,-1.082,1.489),(1.112,-1.083,1.361),
                (1.123,-1.009,1.242),(1.135,-.893,1.207),(1.149,-.817,1.135)],
         (.022,.046,.076,.071,.057,.027),"SidePlumVelvet",18)
