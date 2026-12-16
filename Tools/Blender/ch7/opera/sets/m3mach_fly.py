"""吊杆操作廊的固定绳架、滑轮和配重。"""
import math

from geometry import xyz
from interiors import lathe
from sets.m3mach_architecture import (
    BRASS, CLOTH, HEMP, IRON, OAK, STEEL, coil, rod, tube, wall_box,
)


def deck_crate(mesh, room):
    f, = room["fixtures"]
    c, s = xyz(f["center"]), xyz(f["size"])
    top = c.z+s.z/2
    mesh.box((c.x,c.y,top-.048),(s.x,s.y,.070),OAK,bevel=.009,grain_axis=0)
    mesh.box((c.x,c.y+.048,.354),(s.x-.038,s.y-.079,.714),OAK,bevel=.012,grain_axis=1)
    for x in (-.955,-.014,.945):
        mesh.box((x,2.414,.336),(.079,.037,.648),IRON,bevel=.009)
        for z in (.108,.577):
            rod(mesh,(x,2.394,z),(x,2.388,z),.011,STEEL,8)
    for z in (.124,.679):
        mesh.box((0,2.431,z),(1.978,.046,.056),IRON,bevel=.008)
    # One long face, with two crescent-shaped recessed carrying pulls under the lid.
    for x in (-.55,.55):
        mesh.box((x,2.413,.505),(.171,.026,.096),IRON,bevel=.012)
        tube(mesh,[(x-.058,2.396,.520),(x-.057,2.375,.484),
                   (x+.057,2.375,.484),(x+.058,2.397,.518)],.010,STEEL,10)


def loft_rig(mesh, room):
    wall_box(mesh,room,"North",0,2.575,.047,(.12,2.91,.188),OAK,.019)
    wall_box(mesh,room,"North",0,1.389,.037,(.10,2.87,.122),OAK,.013)
    for i,x in enumerate((-1.19,-.79,-.39,.01,.41,.81,1.21)):
        y = 2.82
        z = 2.589
        radius = .096 if i%3 else .108
        # Each pulley hangs on a turned axle between two steel cheeks.
        for side in (-1,1):
            mesh.box((x+side*.047,2.889,z),(.026,.216,.219),IRON,bevel=.009)
        rod(mesh,(x-.070,y,z),(x+.071,y,z),.026,STEEL,12)
        rod(mesh,(x-.028,y,z),(x+.029,y,z),radius-.017,IRON,16)
        for side in (-1,1):
            rod(mesh,(x+side*.021,y,z),(x+side*.039,y,z),radius,BRASS,20)
        drop = 1.53 + .09*(i*5 % 7)
        # Captive counterweights in guide channels. The slack tail crosses the back rail.
        path = [(x,y+.088,1.414),(x,y+.099,2.44)]
        path += [(x,y+.101*math.cos(math.pi*j/16),z+.101*math.sin(math.pi*j/16))
                 for j in range(17)]
        path += [(x,y-.101,drop+.105),(x,y-.092,drop+.066)]
        tube(mesh,path,.012,HEMP)
        for side in (-1,1):
            # The rails set off the woven rope from the cast weight stack.
            mesh.box((x+side*.070,2.755,1.985),(.021,.063,1.22),IRON,bevel=.003)
            for height in (1.425,2.480):
                mesh.box((x+side*.070,2.866,height),(.032,.225,.047),IRON,bevel=.003)
        mesh.box((x,2.727,drop),(.124,.106,.144),IRON,bevel=.010)
        for k in (-1,0,1):
            mesh.box((x,2.671,drop+k*.034),(.115,.021,.013),STEEL,bevel=.003)
        mesh.box((x,2.715,drop+.078),(.048,.049,.028),BRASS,bevel=.004)


def window_apron(mesh, room):
    # The sole fixed safety rail sits wholly below the clear runtime window.
    wall_box(mesh,room,"East",0,1.09,.058,(.14,2.67,.088),OAK,.018)
    for y in (-1.07,0,1.07):
        wall_box(mesh,room,"East",y,.923,.043,(.115,.064,.31),IRON)
    for y in (-1.29,1.29):
        wall_box(mesh,room,"East",y,.58,.032,(.107,.09,.84),IRON)


def build(buffers, room, config, origin, sources):
    mesh = buffers["shell"]
    deck_crate(mesh,room)
    loft_rig(mesh,room)
    window_apron(mesh,room)
    # A stagehand pulled the new length off the reel and left the folded rag on the bench.
    mesh.box((-1.52,1.875,.434),(.45,.46,.058),OAK,bevel=.010)
    for along in (1.708,2.042):
        mesh.box((-1.6,along,.22),(.23,.041,.444),IRON,bevel=.006)
    coil(mesh,-1.48,1.85,.468,.159,3)
    mesh.box((-1.51,2.015,.482),(.19,.121,.046),CLOTH,bevel=.019)
    lathe(mesh,(-1.54,1.84,.461),[(0,.041),(.019,.044),(.064,.033),(.075,.049)],IRON,12)
    guide_shoes(mesh)


def guide_shoes(mesh):
    for i,x in enumerate((-1.19,-.79,-.39,.01,.41,.81,1.21)):
        drop=1.53+.09*(i*5 % 7)
        for side in (-1,1):
            u=x+side*.095
            mesh.box((u,2.719,1.952),(.044,.027,1.18),STEEL,bevel=.005)
            for z in (1.43,2.469):
                mesh.box((u,2.723,z),(.051,.101,.093),IRON,bevel=.007)
                rod(mesh,(u,2.68,z),(u,2.652,z),.016,BRASS,8)
            mesh.box((x+side*.058,2.675,drop),(.021,.064,.113),BRASS,bevel=.004)
            rod(mesh,(x+side*.056,2.82,2.589),(x+side*.086,2.82,2.589),.036,BRASS,12)
        for z in (drop-.060,drop+.060):
            mesh.box((x,2.66,z),(.156,.036,.015),STEEL,bevel=.003)
        mesh.box((x,2.87,1.384),(.177,.149,.081),IRON,bevel=.009)
    # Rounded timber apron and drain lip, kept below the window's usable area.
    mesh.box((1.619,0,1.053),(.087,2.731,.104),OAK,bevel=.018,grain_axis=1)
    mesh.box((1.577,0,1.071),(.022,2.652,.022),BRASS,bevel=.004)
    for y in (-1.07,0,1.07):
        mesh.box((1.656,y,.937),(.106,.121,.229),IRON,bevel=.011)
        for z in (.878,.976):
            rod(mesh,(1.613,y,z),(1.581,y,z),.022,BRASS,10)
