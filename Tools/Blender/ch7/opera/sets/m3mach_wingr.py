"""右侧台的提示工位、分隔柜和靠墙道具架。"""
from geometry import xyz
from sets.m3mach_architecture import (
    BRASS, CLOTH, FELT, IRON, OAK, PAPER, STEEL, coil, crate, locker_rack, rod, tube,
)


def cue_furniture(mesh, room):
    fixtures = {f["id"]: f for f in room["fixtures"]}
    desk = fixtures["PromptDesk"]
    c, s = xyz(desk["center"]), xyz(desk["size"])
    # The inner edge is 0.11 m from PromptRoll. The top clears the plates mounted at 0.888 m.
    left = 2.400
    width = c.x+s.x/2-left
    x = left+width/2
    mesh.box((x,c.y,.844),(width,s.y,.078),OAK,bevel=.012,grain_axis=1)
    mesh.box((2.752,c.y,.729),(.489,s.y-.027,.161),OAK,bevel=.011,grain_axis=1)
    mesh.box((2.744,c.y,.132),(.508,s.y-.027,.105),OAK,bevel=.008,grain_axis=1)
    for y in (-3.098,-1.725,-.385,.915,2.501):
        mesh.box((2.729,y,.405),(.421,.10,.816),OAK,bevel=.014,grain_axis=2)
        mesh.box((2.709,y,.061),(.529,.133,.139),IRON,bevel=.009)
    for y in (-2.42,-1.05,.26,1.72):
        frame_width = 1.165 if y>1 else 1.11
        mesh.box((2.852,y,.378),(.273,frame_width,.485),OAK,bevel=.013,grain_axis=1)
        for z in (.312,.523):
            mesh.box((2.641,y,z),(.158,frame_width-.031,.174),OAK,bevel=.008,grain_axis=1)
            tube(mesh,[(2.56,y-.061,z+.004),(2.54,y-.047,z-.008),
                       (2.54,y+.047,z-.008),(2.56,y+.061,z+.004)],.010,BRASS)
    shelf = fixtures["CueShelf"]
    c, s = xyz(shelf["center"]), xyz(shelf["size"])
    mesh.box((x,c.y,1.335),(width,s.y,.046),OAK,bevel=.008,grain_axis=1)
    mesh.box((2.964,c.y,1.125),(.078,1.676,.418),OAK,bevel=.012,grain_axis=1)
    for key in ("CueDivider_0","CueDivider_1","CueDivider_2","CueDivider_3"):
        c, s = xyz(fixtures[key]["center"]), xyz(fixtures[key]["size"])
        # Room layout spacing leaves only 10 mm between the padded side faces of slots.
        mesh.box((x,c.y,1.099),(width,.008,.435),IRON,bevel=.0016)
    mesh.box((2.949,c.y+.8,1.384),(.105,1.71,.063),OAK,bevel=.010,grain_axis=1)


def worktable_traces(mesh):
    # Between the cue slots and the clips, a felt tray collects folds and a paperweight.
    mesh.box((2.675,-.447,.889),(.413,.478,.018),FELT,bevel=.007)
    for i in range(4):
        mesh.box((2.65+i*.009,-.490+i*.009,.903+i*.003),
                 (.235-i*.012,.281-i*.006,.005),PAPER,bevel=.001)
    rod(mesh,(2.696,-.576,.916),(2.696,-.576,.957),.039,BRASS,12,.034)
    rod(mesh,(2.593,-.347,.909),(2.735,-.326,.928),.009,OAK,9,.006)
    mesh.box((2.83,-.262,.930),(.096,.101,.063),IRON,bevel=.012)


def build(buffers, room, config, origin, sources):
    mesh = buffers["shell"]
    cue_furniture(mesh,room)
    worktable_traces(mesh)
    locker_rack(mesh,2.646,3.814,2.172,1.320,.637,(.206,.842,1.405,2.105))
    crate(mesh,2.655,3.82,.234,.85,.44,.277)
    mesh.box((2.668,3.76,.931),(.447,.867,.123),CLOTH,bevel=.038)
    for y in (3.52,4.01):
        mesh.box((2.663,y,.990),(.439,.045,.026),IRON,bevel=.007)
    coil(mesh,2.664,3.545,1.444,.15,3)
    crate(mesh,2.642,4.045,1.431,.45,.392,.239)
