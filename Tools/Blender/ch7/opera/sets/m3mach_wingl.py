"""左侧台的检修工位和绞盘周边固定木作。"""
import math

from geometry import xyz
from sets.m3mach_architecture import (
    BRASS, CLOTH, HEMP, IRON, OAK, STEEL, beam, coil, crate, locker_rack,
    rod, tube, wall_box,
)


def winch_bay(mesh, preview, room):
    # Existing Winch fixtures carry the runtime slot and cover. Only work around their perimeter.
    for block in room["fixtures"]:
        preview.box(xyz(block["center"]),xyz(block["size"])*.999,OAK,bevel=.008)
    for side in (-1,1):
        x = side*.806
        mesh.box((x,-4.929,1.124),(.188,.162,2.252),OAK,bevel=.019,grain_axis=2)
        mesh.box((x,-4.858,.16),(.231,.164,.235),IRON,bevel=.012)
        for z in (.137,.222,1.532,1.924):
            inset = -4.792 if z < .25 else -4.85
            rod(mesh,(x,inset-.012,z),(x,inset+.009,z),.015,STEEL,8)
    wall_box(mesh,room,"South",0,2.237,.066,(.157,1.84,.169),OAK,.019)
    wall_box(mesh,room,"South",0,2.329,.032,(.090,1.968,.041),IRON)
    # Stationary cable sheath lies above the full cover travel.
    tube(mesh,[(-.58,-4.863,2.325),(-.58,-4.897,2.584),(-.51,-4.931,2.703),
               (.34,-4.959,2.963),(1.18,-4.969,3.247),(1.19,-4.964,3.58),
               (1.19,-4.972,4.662)],.024,IRON,12)
    for z in (3.375,4.191):
        wall_box(mesh,room,"South",1.216,z,.034,(.090,.091,.080),STEEL)


def canvas_and_rig(mesh, room):
    locker_rack(mesh,2.652,-2.62,2.07,1.88,.628,(.178,.79,1.42,2.02))
    crate(mesh,2.628,-3.048,.207,.58,.49,.40)
    crate(mesh,2.696,-2.383,.207,.46,.41,.29)
    for y,r in ((-3.25,.115),(-2.94,.082),(-2.67,.096),(-2.41,.078)):
        start, end = (2.393,y,.821+r),(2.873,y+.036,.821+r)
        rod(mesh,start,end,r,CLOTH,16,r*.87)
        rod(mesh,(2.382,y,.821+r),(2.405,y+.001,.821+r),r*.48,HEMP,16)
    mesh.box((2.70,-1.995,.872),(.34,.35,.104),CLOTH,bevel=.033)
    coil(mesh,2.611,-2.93,1.46,.18,3)
    mesh.box((2.697,-2.293,1.498),(.32,.34,.09),CLOTH,bevel=.030)
    for y in (-2.36,-2.23):
        mesh.box((2.694,y,1.535),(.316,.035,.033),IRON,bevel=.006)
    # West-wall reserve rig. The operating SceneryLines object remains on the south half.
    for h in (.198,.727,1.165):
        wall_box(mesh,room,"West",2.3,h,.344,(.698,1.744,.083),OAK,.014)
    for y in (1.535,3.062):
        wall_box(mesh,room,"West",y,.60,.472,(.067,.071,1.22),OAK)
        beam(mesh,(-2.98,y,.48),(-2.563,y,.716),.049,.064)
    crate(mesh,-2.59,2.45,.248,.82,.46,.396)
    coil(mesh,-2.54,2.50,1.216,.168,3)
    wall_box(mesh,room,"West",2.18,1.885,.026,(.062,1.447,.144),OAK,.012)
    for y,low in ((1.61,1.21),(2.16,1.36),(2.66,1.29)):
        tube(mesh,[(-2.98,y,1.875),(-2.83,y,1.875),(-2.79,y,1.91)],.017,IRON)
        for twist in (-.021,.021):
            tube(mesh,[(-2.842+twist,y+.025,1.879),(-2.813+twist,y+.079,1.751),
                       (-2.797+twist,y+.078,low+.09),(-2.784+twist,y,low),
                       (-2.777+twist,y-.100,low+.09),(-2.812+twist,y-.093,1.771),
                       (-2.843+twist,y+.003,1.889)],.011,HEMP)



def build(buffers, room, config, origin, sources):
    mesh = buffers["shell"]
    winch_bay(mesh,buffers["environment"],room)
    canvas_and_rig(mesh,room)
    head_blocks(mesh)


def head_blocks(mesh):
    # SceneryLines local X runs north. Keep the working weights and stop marks in Unity.
    mesh.box((-2.971,-3.961,1.572),(.094,1.003,2.364),OAK,bevel=.018,grain_axis=2)
    for z in (.458,2.797):
        mesh.box((-2.911,-3.949,z),(.182,1.087,.104),IRON,bevel=.014)
        for y in (-4.416,-3.485):
            rod(mesh,(-2.832,y,z),(-2.798,y,z),.026,BRASS,10)
    for y in (-4.22,-3.70):
        mesh.box((-2.919,y,1.515),(.044,.402,2.088),IRON,bevel=.010)
        for dy in (-.138,.138):
            mesh.box((-2.844,y+dy,1.465),(.042,.036,1.736),STEEL,bevel=.006)
            for z in (.635,2.268):
                mesh.box((-2.873,y+dy,z),(.141,.073,.097),IRON,bevel=.009)
                rod(mesh,(-2.812,y+dy,z),(-2.784,y+dy,z),.019,BRASS,8)
        # A second cheek traps the hemp in the sheave. The free run returns to the cleat.
        cy,z=y+.094,2.506
        mesh.box((-2.885,cy,z),(.126,.155,.227),IRON,bevel=.012)
        rod(mesh,(-2.851,cy,z),(-2.805,cy,z),.081,IRON,24)
        for x in (-2.853,-2.806):
            rod(mesh,(x-.009,cy,z),(x+.009,cy,z),.105,BRASS,28)
        rod(mesh,(-2.915,cy,z),(-2.749,cy,z),.035,STEEL,16)
        mesh.box((-2.774,cy,2.642),(.037,.088,.374),IRON,bevel=.014)
        rod(mesh,(-2.767,cy,z),(-2.734,cy,z),.026,BRASS,8)
        path=[(-2.83,cy-.094*math.cos(a),z+.094*math.sin(a))
              for a in (j*math.pi/20 for j in range(21))]
        tube(mesh,[(-2.83,y,2.24),*path,(-2.83,cy+.094,2.314),
                   (-2.88,cy+.094,2.17),(-2.876,cy+.094,.48)],.013,HEMP,10)
        for h in (.558,2.219):
            rod(mesh,(-2.95,y,h),(-2.799,y,h),.036,IRON,12)
            rod(mesh,(-2.811,y,h),(-2.786,y,h),.024,BRASS,10)
