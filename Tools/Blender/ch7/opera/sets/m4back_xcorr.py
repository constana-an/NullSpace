"""横廊的送景通道、消防站和线路分段。"""
import math
from geometry import xyz
from interiors import lathe
from sets.m4back_service import (
    BLUE, BRASS, CLOTH, DADO, HEMP, IRON, OAK, OCHRE, STEEL,
    beam, coil, crate, duct, girder, rod, tube, wall_box,
)


def fire_point(mesh, room, x):
    """Wall-mounted standpipe, hose reel and bucket kept out of the traffic lane."""
    wall = "North"
    wall_box(mesh,room,wall,x,1.18,.026,.068,.93,.89,OCHRE,.018)
    y = 1.425
    reel_face(mesh, x)
    rod(mesh,(x,y,1.24),(x,1.019,1.24),.239,IRON,32)
    rod(mesh,(x,1.036,1.24),(x,.999,1.24),.209,HEMP,32)
    rod(mesh,(x,1.012,1.24),(x,.937,1.24),.056,BRASS,16)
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
    rod(mesh,(pipe_x,1.035,1.045),(pipe_x,.977,1.045),.043,IRON,12)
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
    for x in (-13.55,-9.12,-4.39,2.60,10.70,14.06):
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
    workshop_fittings(mesh, room)
    transit_bay(mesh)
    crate(mesh,-16.76,1.12,0,1.10,.423,.49)
    crate(mesh,13.29,1.108,0,1.03,.51,.445)
    coil(mesh,13.16,1.103,.448,.187,3.12)
    # Blank abrasion strips where scenery cases and the edges of flats hit the wall.
    for center,y in ((-16.5,1.40),(5.18,1.398),(10.08,1.390),(13.15,1.391)):
        mesh.box((center,y,.645),(1.01,.083,.104),OAK,bevel=.009,grain_axis=0)


def reel_face(mesh, x):
    def rim(cx, z, y, r, width, mat, sides):
        points = [(cx + r*math.cos(i*math.tau/sides), y, z + r*math.sin(i*math.tau/sides))
                  for i in range(sides+1)]
        tube(mesh, points, width, mat, 8)

    # Rolled hose between the hub and the outer flange. The painted spider
    # stands proud of the packed coil, with a separate bearing and fasteners.
    rim(x,1.24,.993,.226,.019,OCHRE,36)
    for r in (.084,.116,.148,.18):
        rim(x,1.24,.997,r,.012,HEMP,32)
    rim(x,1.24,.958,.064,.013,BRASS,24)
    for i in range(6):
        a = math.pi*i/3
        c,s = math.cos(a),math.sin(a)
        beam(mesh,(x+c*.044,.959,1.24+s*.044),(x+c*.23,.976,1.24+s*.23),
             .027,.029,OCHRE,bevel=.005)
        rod(mesh,(x+c*.225,.978,1.24+s*.225),(x+c*.225,.948,1.24+s*.225),.011,BRASS,8)
    rod(mesh,(x,.952,1.24),(x,.925,1.24),.029,IRON,8)
    for dx in (-.411,.411):
        mesh.box((x+dx,1.354,1.18),(.032,.037,.835),IRON,bevel=.006)
        for z in (.816,1.552):
            rod(mesh,(x+dx,1.36,z),(x+dx,1.32,z),.017,BRASS,8)
    rim(x-.76,1.044,.979,.121,.015,OCHRE,24)
    for i in range(3):
        a = i*math.tau/3
        rod(mesh,(x-.76,.984,1.044),(x-.76+.12*math.cos(a),.979,1.044+.12*math.sin(a)),.012,IRON,8)


def workshop_fittings(mesh, room):
    # Stagger the returns of the two brick piers flanking the store. Each
    # course wraps the arris so a grazing view sees the joints in relief.
    for x in (-9.12,-4.39):
        for i in range(16):
            z = .439+i*.157
            depth = .145 if i%2 else .131
            mat = DADO if i<3 else 'MachLimeBrick'
            split = -.061 if i%2 else .061
            for a,b in ((-.203,split-.003),(split+.003,.203)):
                mesh.box((x+(a+b)*.5,1.339,z),(b-a,depth,.152),mat,bevel=.004,uv_scale=1.2)
        for z in (.323,2.865):
            mesh.box((x,1.346,z),(.452,.194,.079),IRON,bevel=.01)
            mesh.box((x,1.25,z),(.378,.012,.019),BRASS,bevel=.003)
    # Saddles span both conduits. Keep the bolt heads visible below the beams.
    for x in (-11.94,-9.84,-8.15,-6.37,-4.96,-3.75,4.91,6.65,8.54,10.02):
        mesh.box((x,-1.391,2.96),(.074,.077,.493),IRON,bevel=.009)
        for z,y,r in ((3.085,-1.323,.056),(2.823,-1.357,.039)):
            rod(mesh,(x-.025,y,z),(x+.025,y,z),r,STEEL,12)
        for z in (2.766,3.166):
            rod(mesh,(x,-1.378,z),(x,-1.332,z),.017,BRASS,8)
    # Rack for the wooden belaying pins. Leave the working edge of the shelf bare.
    mesh.box((-.598,1.384,1.47),(1.23,.092,.149),OAK,bevel=.015,grain_axis=0)
    for i in range(5):
        x = -1.048+.225*i
        mesh.box((x,1.285,1.474),(.113,.186,.045),IRON,bevel=.008)
        if i != 3:
            lathe(mesh,(x,1.229,1.476),[(-.221,.014),(-.19,.023),(.021,.022),
                  (.03,.038),(.066,.041),(.122,.023),(.183,.031),(.202,.017)],OAK,10)
            rod(mesh,(x,1.229,1.508),(x,1.229,1.531),.041,BRASS,12)
    tube(mesh,[(-.616,1.238,1.529),(-.697,1.211,1.393),(-.728,1.188,1.178),
               (-.67,1.165,1.13),(-.573,1.178,1.157),(-.561,1.176,1.368),(-.624,1.221,1.548)],.014,HEMP)
    for x in (6.71,8.26):
        mesh.box((x,.916,.689),(.108,.082,.139),IRON,bevel=.012)
        for dz in (-.046,.046):
            mesh.box((x,.867,.689+dz),(.122,.027,.021),BRASS,bevel=.004)
    for z in (.578,1.757):
        mesh.box((7.475,1.161+.057*(z-.374),z),(1.98,.064,.071),OAK,bevel=.007,grain_axis=0)
    beam(mesh,(6.542,1.169,.625),(7.42,1.226,1.723),.052,.052,OAK,grain_axis=2)
    beam(mesh,(8.431,1.168,.625),(7.48,1.23,1.723),.052,.052,OAK,grain_axis=2)
