"""横廊的送景通道、消防站和线路分段。"""
from geometry import xyz
from interiors import lathe
from sets.m4back_service import (
    BLUE, BRASS, CLOTH, DADO, HEMP, IRON, OAK, OCHRE, STEEL,
    beam, coil, crate, duct, girder, rod, tube, wall_box,
)


def fire_point(mesh, room, x):
    """Wall-mounted standpipe, hose reel and bucket kept out of the traffic lane."""
    wall = "North"
    wall_box(mesh,room,wall,x,1.18,.026,.068,.93,.89,BLUE,.018)
    y = 1.425
    rod(mesh,(x,1.365,1.24),(x,.995,1.24),.195,IRON,28)
    rod(mesh,(x,y,1.24),(x,1.019,1.24),.239,IRON,32)
    rod(mesh,(x,1.036,1.24),(x,.999,1.24),.209,HEMP,32)
    rod(mesh,(x,1.012,1.24),(x,.981,1.24),.057,BRASS,16)
    tube(mesh,[(x+.18,1.032,1.233),(x+.260,1.052,1.14),(x+.288,1.08,1.017),
               (x+.278,1.14,.88),(x+.329,1.17,.82)],.031,HEMP,12)
    rod(mesh,(x+.317,1.18,.81),(x+.351,1.175,.751),.041,BRASS,12)
    pipe_x=x-.76
    tube(mesh,[(pipe_x,1.316,.003),(pipe_x,1.316,1.49),(pipe_x,1.321,2.66),
               (pipe_x,1.341,2.83),(pipe_x+.14,1.341,2.985)],.049,IRON,12)
    for z in (.22,1.057,1.79,2.59):
        rod(mesh,(pipe_x,1.316,z-.047),(pipe_x,1.316,z+.047),.069,IRON,12)
        wall_box(mesh,room,wall,pipe_x,z,.069,.19,.162,.065,IRON)
    rod(mesh,(pipe_x,1.344,1.044),(pipe_x,.996,1.044),.049,BRASS)
    rod(mesh,(pipe_x,1.035,1.045),(pipe_x,.999,1.045),.10,IRON,12)
    bx,by=x+.72,1.121
    lathe(mesh,(bx,by,0),[(.004,.109),(.029,.129),(.250,.150),(.270,.152)],OCHRE,20)
    lathe(mesh,(bx,by,0),[(.258,.163),(.280,.170),(.289,.151)],IRON,20)
    tube(mesh,[(bx-.155,by,.264),(bx-.133,by-.023,.365),(bx-.063,by-.034,.422),
               (bx+.061,by-.032,.415),(bx+.136,by-.017,.356),(bx+.153,by,.264)],.010,IRON)


def transit_bay(mesh):
    """Two flats strapped into a parked dolly, with the third one in a wall rack."""
    for x in (6.47,8.49):
        for y in (.84,1.264):
            rod(mesh,(x-.034,y,.116),(x+.042,y,.116),.114,IRON,16)
            rod(mesh,(x+.038,y,.116),(x+.063,y,.116),.041,STEEL,12)
            mesh.box((x,y,.246),(.107,.121,.15),IRON,bevel=.009)
    mesh.box((7.48,1.05,.322),(2.22,.683,.115),OAK,bevel=.018,grain_axis=0)
    for x in (6.41,8.55):
        mesh.box((x,1.043,.395),(.117,.639,.093),IRON,bevel=.010)
    for dy, z, thickness in ((0,.374,.055),(.108,.376,.039)):
        mesh.box((7.477,1.20+dy,z+.845),(2.03,thickness,1.69),CLOTH,bevel=.009,
                 grain_axis=0,transform=lambda p: p.__class__((p.x,p.y+(p.z-z)*.057,p.z)))
        for x in (6.49,7.44,8.47):
            beam(mesh,(x,1.163+dy,z),(x,1.262+dy,z+1.69),.069,.045,OAK,grain_axis=2)
    for x in (6.71,8.26):
        tube(mesh,[(x,1.278,2.072),(x,1.195,2.086),(x,1.137,1.946),(x,.992,1.068),
                   (x,.845,.425),(x,.855,.342)],.017,HEMP)
    crate(mesh,9.42,1.054,0,.85,.553,.48)
    coil(mesh,9.42,1.046,.484,.22,phase=1.6)


def repair_ledge(mesh, room):
    for x in (-1.20,-.04):
        beam(mesh,(x,1.436,.78),(x,1.011,.929),.048,.054)
        wall_box(mesh,room,"North",x,.82,.018,.050,.089,.221,IRON)
    mesh.box((-.63,1.179,.955),(1.59,.497,.075),OAK,bevel=.014,grain_axis=0)
    coil(mesh,-.96,1.166,1.003,.218,.55)
    mesh.box((-.33,1.132,1.036),(.404,.279,.091),CLOTH,bevel=.043)
    rod(mesh,(.034,1.18,1.012),(.135,1.36,1.039),.022,OAK)
    rod(mesh,(.124,1.348,1.038),(.183,1.445,1.057),.033,IRON)


def build(buffers, room, config, origin, sources):
    mesh = buffers["shell"]
    w,d,h = xyz(room["size"])
    for x in (-13.55,-9.12,-5.45,2.60,10.70,14.06):
        girder(mesh,x,0,h-.133,d-.016,.26,False)
        for wall in ("North","South"):
            wall_box(mesh,room,wall,x,h*.52,.037,.139,.215,h*.97,DADO if wall=="South" else IRON,.013)
            wall_box(mesh,room,wall,x,.207,.085,.176,.264,.236,IRON)
            wall_box(mesh,room,wall,x,h-.295,.067,.179,.281,.214,IRON)
    duct(mesh,room,"North",-17.97,17.98,2.978,.071,.029)
    duct(mesh,room,"South",-12.83,12.64,3.085,.102,.047)
    duct(mesh,room,"South",-12.42,-3.24,2.823,.057,.026,BLUE)
    duct(mesh,room,"South",3.55,11.64,2.827,.068,.026,BLUE)
    for x,r in ((-2.46,.047),(4.53,.042),(11.61,.042)):
        y=-1.284
        tube(mesh,[(x,y,3.087),(x,y,2.16),(x+.06,y,2.048),
                   (x+.223,y,2.019),(x+.223,y,1.378)],r,IRON,10)
        wall_box(mesh,room,"South",x+.223,1.381,.101,.223,.229,.261,IRON,.021)
    fire_point(mesh,room,-10.79)
    repair_ledge(mesh,room)
    transit_bay(mesh)
    crate(mesh,-16.76,1.12,0,1.10,.423,.49)
    crate(mesh,13.29,1.108,0,1.03,.51,.445)
    coil(mesh,13.16,1.103,.448,.187,3.12)
    # Blank abrasion strips where scenery cases and the edges of flats hit the wall.
    for center,y in ((-16.5,1.40),(5.18,1.398),(10.08,1.390),(13.15,1.391)):
        mesh.box((center,y,.645),(1.01,.083,.104),OAK,bevel=.009,grain_axis=0)
