"""西弧廊回声。沿用样板线脚的曲率，在尽端换成封墙。"""
import math

from compile_opera_room import sconces
from geometry import profile, xyz
from interiors import finish, lathe
from sets.m2foh_architecture import tube
from sets.p0_loge import corridor_trim

WALNUT = "BoxInteriorWalnut"
EDGE = "GalleryWalnut"
GILT = "BoxFasciaGilt"


def bench(mesh, room):
    fixture = room["fixtures"][0]
    center,size = (xyz(fixture[k]) for k in ("center","size"))
    x,y,_ = center
    w,d,h = size
    velvet="BoxSeatVelvet"
    mesh.box((x,y,h-.102),(w-.022,d,.034),WALNUT,bevel=.008,grain_axis=1)
    for i in range(3):
        v=y+(i-1)*d/3
        mesh.box((x+.021,v,h-.045),(w-.06,d/3-.012,.090),velvet,bevel=.037)
        mesh.box((x-.104,v,.663),(.117,d/3-.031,.456),velvet,bevel=.044)
        tube(mesh,[(x+.291,v-.432,.405),(x+.291,v+.432,.405)],.007,GILT,8)
        for j in range(5):
            u=v+.155*(j-2)
            z=.647+.067*(-1)**j
            tube(mesh,[(x-.054,u,z),(x-.037,u,z)],.014,GILT,10)
        for z in (.51,.812):
            mesh.box((x-.046,v,z),(.014,.798,.014),GILT,bevel=.004)
    mesh.box((x-.013,y,.172),(w-.060,d-.052,.348),WALNUT,bevel=.013,grain_axis=1)
    mesh.box((x+.017,y,.060),(w-.021,d-.012,.083),EDGE,bevel=.009,grain_axis=1)
    mesh.box((x+w/2-.010,y,.320),(.040,d-.074,.068),EDGE,bevel=.009,grain_axis=1)
    mesh.box((x+w/2+.011,y,.331),(.017,d-.096,.013),GILT,bevel=.003)
    for offset in (-1.09,-.37,.37,1.09):
        mesh.box((x+w/2-.024,y+offset,.197),(.034,.677,.187),EDGE,bevel=.009,grain_axis=1)
        mesh.box((x+w/2-.005,y+offset,.196),(.019,.606,.142),WALNUT,bevel=.006,grain_axis=1)
    for offset in (-1.39,-.5,.5,1.39):
        mesh.box((x-.134,y+offset,.604),(.052,.054,.584),EDGE,bevel=.009,grain_axis=2)
    mesh.box((x-.094,y,.916),(.135,d-.045,.086),WALNUT,bevel=.017,grain_axis=1)
    mesh.box((x-.025,y,.923),(.016,d-.112,.016),GILT,bevel=.004,grain_axis=1)


def coat_hook(mesh):
    """An usher's folded shawl on the wall ledge and empty hooks above it."""
    mesh.box((-1.312,3.72,1.072),(.301,.891,.062),WALNUT,bevel=.011,grain_axis=1)
    for y in (3.362,4.07):
        mesh.box((-1.401,y,.969),(.119,.064,.179),EDGE,bevel=.014,grain_axis=2)
    mesh.box((-1.432,3.72,1.335),(.110,.865,.125),WALNUT,bevel=.011,grain_axis=1)
    for y in (3.408,3.72,4.032):
        mesh.box((-1.367,y,1.333),(.054,.063,.074),GILT,bevel=.011)
        profile(mesh,[(0,y-.013),(0,y+.014)],
                [(-1.361,1.299),(-1.319,1.290),(-1.288,1.304),(-1.281,1.346),
                 (-1.291,1.351),(-1.304,1.319),(-1.341,1.320),(-1.362,1.325)],GILT)
    mesh.box((-1.29,3.746,1.128),(.231,.433,.071),"BoxSeatVelvet",bevel=.030)
    mesh.box((-1.270,3.760,1.173),(.171,.329,.046),"BoxSeatVelvet",bevel=.015)
    for y in (3.593,3.63,3.672,3.715,3.766,3.812,3.851,3.889):
        mesh.box((-1.161,y,1.102),(.070,.009,.012),"BoxSeatVelvet",bevel=.004)


def build(buffers, room, config, origin, sources):
    mesh,glow = buffers["shell"],buffers["glow"]
    # Keep the approved corridor shell and reference lamps; the bench is fitted below.
    mesh.__init__()
    glow.__init__()
    placements = finish(mesh,glow,room,{**config,"fixtureFinishes":[]})
    sconces(sources,config,placements,mesh,glow)
    corridor_trim(mesh,room,config)
    for side in (-1,1):
        mesh.box((side*1.123,0,.004),(.026,11.22,.012),EDGE,bevel=.003,grain_axis=1)
        mesh.box((side*1.103,0,.006),(.012,11.19,.009),GILT,bevel=.002,grain_axis=1)
    # Blind wall: a recessed walnut panel instead of another doorway.
    for sign in (-1,1):
        mesh.box((sign*.995,5.936,1.993),(.072,.088,1.704),WALNUT,bevel=.008,grain_axis=2)
        mesh.box((sign*.947,5.896,1.997),(.018,.025,1.678),GILT,bevel=.004)
    moon_theatre(mesh)
    bench(mesh,room)
    coat_hook(mesh)


def moon_theatre(mesh):
    """A shallow model theatre built into the blind panel opposite the fire door."""
    velvet="BoxSeatVelvet"
    def board(u,z,d,w,h,t,mat,bev=.005):
        mesh.box((u,6-d,z),(w,t,h),mat,bevel=bev)
    def star(x,z,d,r):
        outline=[(math.sin(i*math.pi/4)*r*(.24 if i%2 else .69),
                  math.cos(i*math.pi/4)*r*(.24 if i%2 else 1)) for i in range(8)]
        verts=[(x+u,6-d,z+v) for u,v in outline]+[(x,6-d-.018,z),(x,6-d+.012,z)]
        faces=[]
        for i in range(8):
            j=(i+1)%8
            faces.extend([(j,i,8),(i,j,9)])
        mesh.part(verts,faces,"LandingGilt")

    # A crescent and stars in front of the dark, recessed backcloth.
    board(0,1.995,.023,1.911,1.689,.075,"MoonBackdrop",.014)
    crescent(mesh)
    for x,z,r in ((-.405,2.368,.073),(-.203,2.196,.041),(-.033,2.53,.036),
                  (.511,2.111,.048),(.012,1.911,.043),(-.36,1.998,.054)):
        star(x,z,.064,r)
    # Layers of scalloped scenery with a slim line of brass on the crests.
    for row in range(3):
        d=.069+row*.027
        top=[]
        for i in range(21):
            x=(i-10)*.076
            z=1.763-.151*row+.089*math.cos(6*x+row*2)+.033*math.sin(11*x+row)
            top.append((x,6-d,z))
        # Loft the ridge and its flat lower edge as a single plank.
        verts=[]
        for x,y,z in top:
            verts.extend([(x,y+.014,1.181+row*.009),(x,y-.014,1.181+row*.009),
                          (x,y-.014,z),(x,y+.014,z)])
        faces=[(0,1,2,3),(83,82,81,80)]
        for i in range(0,80,4):
            for j in range(4):
                k=(j+1)%4
                faces.append((i+j,i+4+j,i+4+k,i+k))
        mesh.part(verts,faces,("MoonRidge","MoonWater",EDGE)[row])
        tube(mesh,[(x,y-.014,z) for x,y,z in top],.012,GILT,8)
    # Turned curtain folds and a scalloped valance. Keep all parts within the frame.
    for sign in (-1,1):
        for i in range(5):
            x=.839-.074*i
            path=[(sign*(x+.018*math.sin(t*math.pi)+.036*i*math.sin(t*math.pi)**2),
                   5.878-.005*i,1.182+1.564*t) for t in [j/12 for j in range(13)]]
            tube(mesh,path,.059 if i<4 else .047,velvet,10)
            if i==4:
                tube(mesh,[(u-sign*.033,v-.028,z) for u,v,z in path],.012,GILT,8)
        board(sign*.768,1.897,.168,.284,.065,.063,GILT,.014)
        board(sign*.704,1.803,.19,.04,.144,.028,GILT,.008)
        lathe(mesh,(sign*.704,5.81,1.635),[(0,.041),(.024,.043),(.105,.021),
                       (.127,.027),(.148,.013)],GILT,12)
    for i in range(3):
        path=[]
        for j in range(33):
            u=(j-16)*.052
            z=2.758-.063*i-.13*abs(math.sin(u*math.pi/.832))
            path.append((u,5.854-.015*i,z))
        tube(mesh,path,.066,velvet,10)
        if i==2:
            tube(mesh,[(u,v-.033,z-.051) for u,v,z in path],.014,GILT,8)
    for z,w,d,h,mat in ((1.158,2.06,.211,.086,EDGE),(1.214,1.94,.195,.033,GILT),
                        (2.832,2.123,.227,.086,WALNUT),(2.89,2.185,.245,.03,GILT)):
        board(0,z,d/2+(.034 if mat==GILT else .021),w,h,d,mat,.009)


def crescent(mesh):
    """Two intersecting arcs share both tips. Loft a solid, open-centred moon."""
    radius,inner,offset=.269,.232,.129
    cut=(radius**2-inner**2+offset**2)/(2*offset)
    a=math.acos(cut/radius)
    b=math.acos((cut-offset)/inner)
    vertices,faces=[],[]
    steps=32
    def point(u,v):
        x=.152+u*math.cos(.55)-v*math.sin(.55)
        z=2.219+u*math.sin(.55)+v*math.cos(.55)
        vertices.extend([(x,5.946,z),(x,5.897,z)])
        return len(vertices)-2
    for i in range(steps+1):
        t=2*i/steps-1
        outer=point(-radius*math.cos(t*(math.pi-a)),-radius*math.sin(t*(math.pi-a)))
        inside=outer if i in (0,steps) else point(offset-inner*math.cos(t*(math.pi-b)),
                                                  -inner*math.sin(t*(math.pi-b)))
        if i:
            ring=list(dict.fromkeys((prev,outer,inside,prev_inner)))
            faces.extend([tuple(reversed(ring)),tuple(v+1 for v in ring),
                          (prev,outer,outer+1,prev+1),(inside,prev_inner,prev_inner+1,inside+1)])
        prev,prev_inner=outer,inside
    mesh.part(vertices,faces,"LandingGilt",uv_scale=.6)
