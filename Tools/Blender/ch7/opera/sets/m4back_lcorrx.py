"""西弧廊回声。沿用样板线脚的曲率，在尽端换成封墙。"""
from compile_opera_room import sconces
from geometry import profile, xyz
from interiors import finish

WALNUT = "BoxInteriorWalnut"
EDGE = "GalleryWalnut"
GILT = "BoxFasciaGilt"


def bench(mesh, room):
    fixture = room["fixtures"][0]
    center,size = (xyz(fixture[k]) for k in ("center","size"))
    x,y,_ = center
    w,d,h = size
    mesh.box((x,y,h-.045),(w,d,.090),WALNUT,bevel=.012,grain_axis=1)
    mesh.box((x-.013,y,.172),(w-.060,d-.052,.348),WALNUT,bevel=.013,grain_axis=1)
    mesh.box((x+.017,y,.060),(w-.021,d-.012,.083),EDGE,bevel=.009,grain_axis=1)
    mesh.box((x+w/2-.010,y,.320),(.040,d-.074,.068),EDGE,bevel=.009,grain_axis=1)
    mesh.box((x+w/2+.011,y,.331),(.017,d-.096,.013),GILT,bevel=.003)
    for offset in (-1.07,0,1.07):
        mesh.box((x-.102,y+offset,.582),(.114,.068,.277),EDGE,bevel=.010,grain_axis=2)
    mesh.box((x-.076,y,.717),(.132,d-.090,.120),WALNUT,bevel=.012,grain_axis=1)
    mesh.box((x-.070,y,.789),(.156,d-.060,.052),EDGE,bevel=.008,grain_axis=1)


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
    bench(mesh,room)
    coat_hook(mesh)
