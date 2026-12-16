"""乐池固定楼梯、升降井外壳、护栏和排练用谱架。"""

import math

from geometry import xyz
from interiors import lathe
from sets.m3stage_common import (CAST, CEILING, ENAMEL, GILT, IRON, LINEN, MASONRY, METAL,
                                  OAK, PAPER, STONE, VELVET, WALNUT, pose, rod, tube, wall)

# PitLift 从 x=1.500 开始占满房间纵深。井壁绕过它的行程直到上止点以上。
WELL_EDGE = 1.394
WELL_FACE = 1.883


def build(buffers, room, config, origin, sources):
    mesh = buffers["shell"]
    mesh.box(((-7.012+WELL_EDGE)/2,0,-.106),(WELL_EDGE+7.012,3.784,.212),
             OAK,grain_axis=1)
    mesh.box((4.250,0,-.174),(5.762,3.781,.126),CAST,bevel=.009)
    mesh.box((0,0,5.601),(14.037,3.794,.205),CEILING)
    wall(mesh,room,"West",6.987,7.216,STONE,span_add=.125)
    wall(mesh,room,"East",7.143,7.238,MASONRY,span_add=.150)
    for side in ("South","North"):
        wall(mesh,room,side,WELL_FACE,1.992,STONE,span_add=.16)
    orchestra_walls(mesh)
    walkable_fixtures(mesh,room)
    rail(mesh)
    newels(mesh)
    lift_well(mesh, room)
    sound_screen(mesh)
    orchestra(mesh)
    runners(mesh)


def orchestra_walls(mesh):
    # 矮墙木护面与青釉、上部留石墙。北面低墙沿楼梯能看到完整层次。
    for side in (-1,1):
        y=side*1.857
        panels = ((-5.92,1.75),(-3.98,1.92),(-2.03,1.84),(-.16,1.63),(.99,.59))
        for x,w in panels:
            mesh.box((x,y,.941),(w,.108,1.694),WALNUT,bevel=.028,grain_axis=2)
            for u in (x-w*.5+.096,x+w*.5-.096):
                mesh.box((u,y-side*.086,.978),(.024,.039,1.295),WALNUT,bevel=.006,grain_axis=2)
            mesh.box((x,y-side*.079,.201),(w-.034,.065,.114),WALNUT,bevel=.015)
            mesh.box((x,y-side*.053,1.761),(w-.009,.093,.068),WALNUT,bevel=.014)
            mesh.box((x,y-side*.066,.971),(w-.153,.052,1.363),CAST,bevel=.024,grain_axis=2)
            for z in (.290,1.642):
                mesh.box((x,y-side*.064,z),(w-.099,.054,.052),ENAMEL,bevel=.011)
        beam_pieces = ((-2.79,8.35),) if side>0 else ((-4.057,5.662),(1.322,.115))
        for x,w in beam_pieces:
            mesh.box((x,y-side*.04,2.410),(w,.108,.156),STONE,bevel=.019,uv_scale=1.2)
            mesh.box((x,y-side*.108,2.398),(w-.041,.034,.036),GILT,bevel=.007)
        for x in (-5.52,-3.57,-1.58):
            mesh.box((x,y+side*.013,3.945),(.29,.203,2.93),MASONRY,bevel=.025,uv_scale=1.2)
            if side<0 and x>-2:
                continue
            mesh.box((x,y-side*.105,3.265),(.194,.178,.243),IRON,bevel=.018)
            mesh.box((x,y-side*.208,3.265),(.222,.069,.163),"m3stageFrostedGlass",bevel=.010)
    for y in (-1.44,1.48):
        mesh.box((-6.915,y,1.56),(.207,.26,3.119),MASONRY,bevel=.022,uv_scale=1.2)
    for y in (-1.38,1.40):
        mesh.box((-6.945,y,.569),(.132,.873,1.15),CAST,bevel=.017,grain_axis=2)
    for z in (4.41,5.29):
        mesh.box((-6.992,0,z),(.20,3.52,.095),MASONRY,bevel=.012,uv_scale=1.2)
    for x in (-6.78,-4.08,-1.40,1.49,4.27,6.98):
        if x==4.27:
            mesh.box((x,-.115,5.452),(.168,3.536,.189),IRON,bevel=.015)
            mesh.box((x,-.134,5.356),(.238,3.493,.055),METAL,bevel=.008)
        else:
            mesh.box((x,0,5.405),(.168,3.785,.239),IRON,bevel=.015)
            mesh.box((x,0,5.292),(.238,3.763,.061),METAL,bevel=.008)


def walkable_fixtures(mesh, room):
    for block in room["fixtures"]:
        x,y,z=xyz(block["center"])
        w,d,h=xyz(block["size"])
        top=z+h/2
        if block["id"]=="Podium":
            mesh.box((x,y,.466),(w-.062,d-.052,.944),CAST,bevel=.019,grain_axis=2)
            mesh.box((x,y,.962),(w,d,.05),WALNUT,bevel=.007,grain_axis=0)
            mesh.box((x,y-.497,.134),(w-.052,.048,.118),WALNUT,bevel=.008)
            # 插槽底和台面之间保留 13 mm。其余平台顶面按关卡盒顶。
            for dx in (-.374,.372):
                mesh.box((x+dx,y-.499,.534),(.073,.046,.691),ENAMEL,bevel=.011)
            mesh.box((x,y-.492,.782),(.642,.038,.041),GILT,bevel=.008)
            continue
        # 平台东收口停在升降井线以西；踏步鼻口凸出在立面一侧。
        right=min(x+w/2,WELL_EDGE-.002)
        left=x-w/2
        body_width=right-left-.015
        mesh.box(((left+right)/2,y-.049,(top-.065)/2-.004),(body_width,d-.119,top-.056),
                 CAST,bevel=.004,grain_axis=2)
        mesh.box(((left+right)/2,y,top-.026),(right-left-.001,d+.008,.053),WALNUT,
                 bevel=.006,grain_axis=1)
        if block["id"]=="PitLanding":
            mesh.box((x,-.794,top-.135),(2.767,.137,.135),ENAMEL,bevel=.010)
            mesh.box((x,-.710,top-.093),(2.741,.037,.039),GILT,bevel=.006)
        else:
            mesh.box((left+.078,y-.002,top+.002),(.038,d-.045,.009),METAL,bevel=.002,
                     grain_axis=1)


def rail(mesh):
    # 楼梯临乐池一侧设扶手，指挥台一侧为固定井栏，升降台入口留整宽。
    y=-.735
    for i in range(11):
        if i==10:
            x,base=1.178,2.149
        else:
            x,base=-4.25+i*.30,.195*(i+1)
        z=base+.828
        if i!=8 and i!=9:
            lathe(mesh,(x,y,base-.024),[(0,.049),(.043,.044),(.068,.025),(.465,.019),(.508,.031),(.551,.021),
                                       (.826,.018),(.868,.027)],IRON,10)
        if i%2==1 and i<8:
            path=[(x+.046*math.cos(a),y,z-.413+.074*math.sin(a))
                  for a in (j*math.tau/16 for j in range(16))]
            tube(mesh,path,.011,GILT,6,guide=(0,1,0),closed=True)
    path=[(-4.366,y,.978),(-4.25,y,1.058),(-1.531,y,2.823),(-1.287,y,3.008),(1.22,y,3.009)]
    tube(mesh,path,.037,GILT,10,guide=(0,1,0))
    tube(mesh,[(x-.015,v,z-.043) for x,v,z in path],.026,WALNUT,8,guide=(0,1,0))
    for y in (.86,1.17,1.48,1.71):
        lathe(mesh,(1.297,y,-.009),[(0,.041),(.034,.046),(.064,.019),(.851,.024),(.905,.031)],IRON,10)
    rod(mesh,(1.295,.833,.895),(1.295,1.748,.895),.033,GILT,10)
    rod(mesh,(1.294,.831,.679),(1.294,1.747,.679),.018,IRON)


def lift_well(mesh, room):
    for side in (-1,1):
        y=side*1.890
        mesh.box((4.292,y,.897),(5.732,.048,1.803),MASONRY,bevel=.006,uv_scale=1.2)
        mesh.box((4.286,side*1.872,1.811),(5.686,.041,.058),ENAMEL,bevel=.006)
        mesh.box((4.300,side*1.884,2.945),(5.737,.064,.072),IRON,bevel=.006)
        for x in (1.64,2.83,5.67,6.87):
            mesh.box((x,side*1.878,1.695),(.100,.046,3.363),IRON,bevel=.006)
            for z in (.26,1.63,2.81):
                rod(mesh,(x,side*1.852,z),(x,side*1.874,z),.044,METAL,8)
    for y in (-1.28,1.31):
        mesh.box((7.142,y,1.554),(.059,.146,3.127),IRON,bevel=.006)
        mesh.box((7.119,y,1.581),(.025,.041,3.133),METAL,bevel=.004)
    # Keep the girders above a standing rider at the upper stop, including
    # the sideways walk across the lift to door 108.
    lift=next(p for p in room["platforms"] if p["id"]=="PitLift")
    high=lift["center"]["y"]+lift["size"]["y"]+max(lift["stops"])
    beam_z=high+2.13
    for x in (2.83,5.67):
        mesh.box((x,0,beam_z),(.134,3.734,.174),IRON,bevel=.014)
        for y in (-1.77,1.78):
            rod(mesh,(x,y,beam_z+.035),(x,y,5.51),.048,METAL)
            mesh.box((x,y,beam_z+.114),(.31,.191,.065),METAL,bevel=.010)
    rod(mesh,(1.62,-1.693,beam_z+.017),(7.15,-1.693,beam_z+.017),.031,IRON)
    for a,b in ((1.62,2.866),(5.635,7.15)):
        rod(mesh,(a,1.693,beam_z+.017),(b,1.693,beam_z+.017),.031,IRON)


def orchestra(mesh):
    for x,y,angle,open_score in ((-5.94,.89,-.24,False),(-4.66,.91,.12,True),
                                 (-3.43,1.03,.29,False),(-2.18,.90,.44,True),
                                 (-.96,.86,.55,False)):
        place=pose(x,y,0,angle)
        for a in (.23,2.32,4.42):
            tip=(.255*math.cos(a),.255*math.sin(a),.033)
            rod(mesh,place((0,0,.124)),place(tip),.026,IRON)
            lathe(mesh,place((tip[0],tip[1],0)),
                  [(-.005,.042),(.009,.046),(.014,.044),(.019,.032),(.026,.027)],IRON,12)
            lathe(mesh,place((tip[0],tip[1],0)),[(.016,.043),(.022,.042),(.028,.031)],GILT,12)
            rod(mesh,place((0,0,.247)),place((tip[0]*.68,tip[1]*.68,.064)),.011,METAL)
        for z,r in ((.122,.053),(.236,.038),(.606,.043),(.971,.028)):
            lathe(mesh,(x,y,z),[(0,r),(.009,r+.005),(.023,r),(.028,r-.004)],GILT,12)
        rod(mesh,place((.018,0,.59)),place((.069,0,.59)),.013,METAL)
        rod(mesh,place((.066,0,.564)),place((.066,0,.616)),.011,GILT)
        lathe(mesh,(x,y,0),[(.101,.056),(.158,.037),(.449,.028),(.552,.026),(.572,.040),
                             (.639,.038),(.674,.021),(.996,.021),(1.025,.031)],IRON,12)
        top=pose(x,y,1.095,angle,1.07)
        mesh.box((0,0,0),(.497,.358,.034),WALNUT,bevel=.014,transform=top,grain_axis=0)
        mesh.box((0,-.176,.031),(.503,.040,.076),IRON,bevel=.008,transform=top)
        mesh.box((0,.013,-.032),(.245,.163,.048),METAL,bevel=.008,transform=top)
        mesh.box((0,-.151,.055),(.48,.016,.023),GILT,bevel=.004,transform=top)
        for u in (-.221,.221):
            rod(mesh,top((u,.143,.012)),top((u,.143,.024)),.011,GILT,10)
        if open_score:
            for sign in (-1,1):
                leaf = [(sign*.008,-.165,.019),(sign*.222,-.162,.032),
                        (sign*.217,.135,.038),(sign*.008,.146,.023)]
                mesh.part([top(p) for p in leaf],[(0,1,2,3)],PAPER,uvs=[[(0,0),(1,0),(1,1),(0,1)]])
    for x,y,angle in ((-5.27,.193,-.19),(-4.07,.209,.02),(-2.89,.27,.22),(-1.63,.24,.34)):
        place=pose(x,y,0,angle)
        for a in (-1,1):
            for b in (-1,1):
                rod(mesh,place((a*.185,b*.176,.008)),place((a*.151,b*.143,.461)),.021,IRON)
            rod(mesh,place((a*.161,.127,.426)),place((a*.155,.177,.832)),.023,IRON)
        mesh.box((0,0,.460),(.388,.386,.110),WALNUT,bevel=.016,transform=place,grain_axis=0)
        mesh.box((0,-.006,.529),(.361,.353,.061),VELVET,bevel=.018,transform=place)
        mesh.box((0,.165,.768),(.375,.077,.169),WALNUT,bevel=.023,transform=place,grain_axis=0)
    # 乐手把折布和空白散页留在最西边的矮凳上。
    x,y=-6.31,-.75
    mesh.box((x,y,.387),(.57,.48,.084),WALNUT,bevel=.013,grain_axis=0)
    for dx in (-.23,.23):
        for dy in (-.16,.16):
            mesh.box((x+dx*.85,y+dy,.194),(.092,.091,.393),CAST,bevel=.008,grain_axis=2)
    for i in range(3):
        mesh.box((x+.072+i*.012,y-.027+i*.015,.442+i*.015),(.308,.298,.031),LINEN,
                 bevel=.009)
    for i in range(2):
        mesh.box((x-.176+i*.008,y+.066-i*.009,.437+i*.012),(.126,.249,.014),PAPER,bevel=.003)


def newels(mesh):
    # Return the brass into the post. Leave the landing clear at the lift end.
    for x,y,z in ((-4.25,-.735,1.058),(1.178,-.735,3.009),
                  (1.297,.86,.895),(1.297,1.71,.895)):
        lathe(mesh,(x,y,z),[(-.256,.022),(-.209,.043),(-.171,.045),(-.141,.059),
                            (-.093,.052),(-.075,.041),(-.049,.053),(.043,.051)],WALNUT,16)
        lathe(mesh,(x,y,z),[(.024,.055),(.042,.063),(.060,.061),(.072,.039),
                            (.101,.049),(.124,.043),(.144,.025),(.150,.008)],GILT,16)
        for dz in (-.174,-.078):
            lathe(mesh,(x,y,z+dz),[(0,.051),(.011,.056),(.018,.049)],GILT,16)
    tube(mesh,[(-4.335,-.735,1.0),(-4.39,-.735,.956),(-4.397,-.735,.908),
               (-4.372,-.735,.868),(-4.33,-.735,.854),(-4.27,-.735,.858)],
         .032,GILT,12,guide=(0,1,0))


def runners(mesh):
    # Bronze wear strips and the channel shoulders stay outside the moving deck.
    for side in (-1,1):
        for x in (1.64,2.83,5.67,6.87):
            for dx in (-.068,.068):
                mesh.box((x+dx,side*1.839,1.677),(.047,.093,3.339),IRON,bevel=.008)
            mesh.box((x,side*1.837,1.673),(.029,.049,3.327),METAL,bevel=.005)
            for z in (.312,1.376,2.689):
                mesh.box((x,side*1.803,z),(.228,.047,.108),IRON,bevel=.009)
                for dx in (-.078,.078):
                    rod(mesh,(x+dx,side*1.791,z),(x+dx,side*1.769,z),.024,GILT,8)
        for x,w in ((2.23,.95),(4.25,2.585),(6.27,.954)):
            for z in (.197,1.683):
                mesh.box((x,side*1.855,z),(w,.052,.064),IRON,bevel=.009)
                mesh.box((x,side*1.826,z+.008),(w-.041,.027,.015),METAL,bevel=.003)
    for y in (-1.302,-.441,.415,1.287):
        mesh.box((1.416,y,-.065),(.131,.851,.132),IRON,bevel=.009)
        mesh.box((1.444,y,.001),(.031,.814,.013),GILT,bevel=.003)
    mesh.box((1.39,-1.308,2.027),(.136,1.123,.217),IRON,bevel=.012)
    for z in (1.986,2.106):
        mesh.box((1.455,-1.294,z),(.033,1.088,.024),GILT,bevel=.005)


def sound_screen(mesh):
    """A fluted sound screen behind the lift. Keep the relief east of x=7.03."""
    # The lower panels meet the top stop. Both landings see part of the fan.
    mesh.box((7.128,0,2.605),(.054,2.334,4.992),CAST,bevel=.012,grain_axis=2)
    for side in (-1,1):
        y=side*1.116
        mesh.box((7.095,y,2.602),(.073,.111,5.029),WALNUT,bevel=.009,grain_axis=2)
        mesh.box((7.058,y,2.608),(.018,.022,4.853),GILT,bevel=.005)
    for z in (.219,2.871,5.015):
        mesh.box((7.084,0,z),(.072,2.134,.119),WALNUT,bevel=.013,grain_axis=1)
        mesh.box((7.047,0,z),(.017,2.121,.021),GILT,bevel=.004)
    for y in (-.697,0,.697):
        mesh.box((7.099,y,1.54),(.033,.657,2.465),ENAMEL,bevel=.012)
        for k in range(-2,3):
            length=2.177-.183*abs(k)
            mesh.box((7.076,y+k*.117,1.538),(.039,.068,length),WALNUT,bevel=.011,grain_axis=2)
        for z in (.487,2.599):
            rod(mesh,(7.086,y,z),(7.048,y,z),.044,GILT,12)

    # A stepped brass centre and scalloped tracery repeat the proscenium motif.
    zc=3.96
    def point(a,r,x):
        return (x,r*math.cos(a),zc+r*math.sin(a))
    rod(mesh,(7.116,0,zc),(7.085,0,zc),.99,ENAMEL,64)
    for radius,gauge in ((.973,.023),(.878,.010),(.344,.016)):
        tube(mesh,[point(i*math.tau/64,radius,7.075) for i in range(64)],
             gauge,GILT,8,guide=(1,0,0),closed=True)
    for k in range(16):
        a=k*math.tau/16
        rod(mesh,point(a,.325,7.067),point(a,.956,7.067),.014,GILT)
        tube(mesh,[point(a+t*math.pi/16,.53+.266*math.sin(t*math.pi/2),7.069)
                   for t in (0,.25,.5,.75,1,1.25,1.5,1.75,2)],.011,GILT,guide=(1,0,0))
    for r,x,mat in ((.278,7.061,WALNUT),(.192,7.049,GILT),(.132,7.038,ENAMEL)):
        rod(mesh,(x+.027,0,zc),(x,0,zc),r,mat,32)
