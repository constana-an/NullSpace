"""Equipment for the chapter seven scenery transit store. Dimensions are in metres."""

from mathutils import Vector

RACKS = (-6.66, -5.54, -4.46)
CRATES = ((-6.12, 56.85), (-3.74, 57.12))
DOLLY = (-11.46, 56.73)

FINISHES = {
    "SceneryPine": ("B2A184", 0, .65, "StageOak", 0),
    "SceneryRubber": ("434448", 0, .83, "", 0),
    "SceneryCanvas": ("B7AE93", 0, .87, "ScenicLinen", 0),
}


def brace(extrude, name, finish, start, end, width, depth):
    a, b = Vector(start), Vector(end)
    direction = (b-a).normalized()
    across = Vector((1.,0.,0.))
    if abs(direction.dot(across)) > .91:
        across = Vector((0.,1.,0.))
    across = (across-direction*direction.dot(across)).normalized()*(width*.5)
    normal = direction.cross(across).normalized()*(depth*.5)
    section = [a-across-normal, a+across-normal, a+across+normal, a-across+normal]
    extrude(name, finish, section, b-a)


def bolt(tube, name, finish, point, axis, radius=.018):
    p = Vector(point)
    normal = Vector(axis)
    tube(name, finish, [p-normal*.004,p+normal*.008],radius,8)


def racks(box, tube, extrude):
    for i, x in enumerate(RACKS):
        box("SceneryRackBase", "SceneryPine", (x,60.14,1.015), (.858,1.143,.330),bevel=.016)
        box("RackKickPlate", "ScenicIron", (x,59.562,.977), (.772,.036,.102),bevel=.011)
        for side in (-1,1):
            xx = x+side*.382
            for y in (59.669,60.606):
                box("RackUprights","ScenicIron",(xx,y,2.142),(.072,.081,2.253),bevel=.009)
                box("RackFootPlates","ScenicIron",(xx,y,1.175),(.125,.184,.028),bevel=.005)
                for off in (-.063,.063):
                    bolt(tube,"RackFootBolts","PatinatedTrim",(xx,y+off,1.191),(0,0,1))
            brace(extrude,"RackDiagonalStays","SceneryPine",
                  (xx,59.691,1.241),(xx,60.588,2.524),.081,.061)
            for y,z in ((59.701,1.265),(60.575,2.502)):
                box("RackGussets","ScenicIron",(xx,y,z),(.121,.142,.164),bevel=.008)
                for dz in (-.046,.046):
                    bolt(tube,"RackStayBoltHeads","PatinatedTrim",(xx,y-.073,z+dz),(0,-1,0))
        for y,z in ((59.665,3.174),(60.604,3.174),(60.590,1.565)):
            box("RackCrossMembers","ScenicIron",(x,y,z),(.844,.082,.070),bevel=.010)
        # A padded low pocket takes the weight, and a removable keeper sits in front.
        for j, side in enumerate((-1,1)):
            xx = x+side*.173
            top = 3.385-.233*((i+j)%3)
            bottom = 1.179
            def flat(x_pos, z, rear=0):
                return x_pos,59.985+.226*(z-bottom)+rear,z
            verts = [flat(xx-.144,bottom),flat(xx+.144,bottom),
                     flat(xx+.144,top),flat(xx-.144,top)]
            panel = ("SceneryCanvas","CloakBlue","FlyMask")[(i+j)%3]
            extrude("StoredScenicPanels",panel,verts,(0,.041,0))
            for off in (-.137,.137):
                brace(extrude,"StoredFlatStiles","SceneryPine",
                      flat(xx+off,bottom-.006,.033),flat(xx+off,top-.013,.033),.042,.049)
            for z in (bottom+.043,bottom+(top-bottom)*.50,top-.037):
                box("StoredFlatBattens","SceneryPine",flat(xx,z,.044),(.286,.040,.058),bevel=.006)
            brace(extrude,"StoredFlatDiagonal","WorkOak",flat(xx-.112,bottom+.085,.058),
                  flat(xx+.111,top-.077,.058),.035,.028)
            for y in (59.948,60.091):
                box("RackToeStops","ScenicIron",(xx,y,1.204),(.314,.065,.056),bevel=.009)
            box("RackToeLiner","SceneryRubber",(xx,60.018,1.181),(.297,.092,.021),bevel=.004)
            box("RackKeeperPads","SceneryRubber",(xx,60.283,2.515),(.183,.033,.096),bevel=.007)

        z=2.515
        for side in (-1,1):
            xx=x+side*.381
            box("RackKeeperSockets","ScenicIron",(xx,60.226,z),(.105,.132,.113),bevel=.009)
            box("RackKeeperArms","ScenicIron",(xx,60.419,z),(.071,.408,.075),bevel=.008)
        box("RackRemovableKeeper","SceneryPine",(x,60.240,z),(.751,.082,.082),bevel=.010)
        for xx in (x-.375,x+.375):
            for dz in (-.043,.043):
                hardware=(xx,60.154,z+dz)
                bolt(tube,"RackPinCollars","PatinatedTrim",hardware,(0,-1,0),.018)
        tube("RackLockPin","PatinatedTrim",[(x+.375,60.186,z-.047),(x+.375,60.186,z+.087)],.012,10)
        tube("RackPinPull","PatinatedTrim",[(x+.375,60.186,z+.078),(x+.369,60.146,z+.094),
             (x+.341,60.137,z+.097),(x+.322,60.150,z+.078)],.010,8)


def crates(box, tube, lettering):
    for i,(x,y) in enumerate(CRATES):
        box("SceneryPackingCrates","WorkOak",(x,y,1.253),(1.175,.785,.691),bevel=.016)
        for side in (-1,1):
            box("CrateSkids","SceneryPine",(x+side*.445,y,.890),(.148,.841,.079),bevel=.012)
            for row in range(4):
                z=.999+.166*row
                box("CratePlanking","SceneryPine",(x,y+side*.409,z),(1.237,.047,.161),bevel=.004)
                box("CrateEndBoards","SceneryPine",(x+side*.595,y,z),(.047,.770,.161),bevel=.004)
        for j in range(6):
            yy=y+(j-2.5)*.1412
            box("CrateLidBoards","SceneryPine",(x,yy,1.596),(1.235,.137,.049),bevel=.006)
        for side in (-1,1):
            xx=x+side*.485
            for direction in (-1,1):
                yy=y+direction*.426
                box("CrateFaceBattens","WorkOak",(xx,yy,1.247),(.102,.038,.692),bevel=.008)
                for z in (1.002,1.472,1.548):
                    bolt(tube,"CrateBattenNails","ScenicIron",(xx,yy+direction*.018,z),(0,direction,0),.012)
            for yy in (y-.256,y+.256):
                bolt(tube,"CrateLidRivets","PatinatedTrim",(xx,yy,1.619),(0,0,1),.012)
        for dx in (-.336,.336):
            xx=x+dx
            box("CrateLatchPlates","ScenicIron",(xx,y-.436,1.532),(.076,.026,.114),bevel=.008)
            box("CrateLatchKeepers","PatinatedTrim",(xx,y-.436,1.603),(.071,.033,.037),bevel=.005)
            tube("CrateLatchBails","PatinatedTrim",[(xx-.019,y-.452,1.508),(xx-.019,y-.468,1.578),
                 (xx+.019,y-.468,1.578),(xx+.019,y-.452,1.508)],.007,7)
        for dx in (-.081,.081):
            box("CrateHandlePlates","ScenicIron",(x+dx,y-.435,1.397),(.054,.039,.084),bevel=.007)
            bolt(tube,"CrateHandleRivets","PatinatedTrim",(x+dx,y-.460,1.422),(0,-1,0),.009)
        tube("CrateDropHandles","ScenicIron",[(x-.081,y-.454,1.392),(x-.081,y-.493,1.346),
             (x-.050,y-.509,1.322),(x+.050,y-.509,1.322),(x+.081,y-.493,1.346),(x+.081,y-.454,1.392)],.013,9)
        label_x=x+.278
        box("CrateStockTag","ScorePaper",(label_x,y-.435,1.199),(.272,.012,.112),bevel=.003)
        lettering("CrateStockLettering",("FLATS  01","FLATS  02")[i],label_x,y-.443,1.199,.032)


def dolly(box, tube):
    x,y = DOLLY
    for j in range(7):
        box("SceneryDollyPlatform","SceneryPine",(x+(j-3)*.175,y,1.044),(.167,.913,.104),bevel=.009)
    for yy in (y-.238,y+.237):
        box("DollyTransoms","ScenicIron",(x,yy,.974),(1.166,.116,.068),bevel=.007)
    for side in (-1,1):
        xx=x+side*.550
        box("DollyRubRails","ScenicIron",(xx,y,1.029),(.092,.927,.119),bevel=.010)
        for dy in (-.335,.337):
            yy=y+dy
            wheel_x=x+side*.428
            tube("SceneryDollyWheels","SceneryRubber",
                 [(wheel_x-.040,yy,.918),(wheel_x+.040,yy,.918)],.068,24)
            tube("DollyWheelDiscs","ScenicIron",
                 [(wheel_x-.043,yy,.918),(wheel_x+.043,yy,.918)],.049,18)
            for hand in (-1,1):
                box("DollyCasterForks","ScenicIron",(wheel_x+hand*.059,yy+.011,.994),
                    (.025,.119,.147),bevel=.008)
                bolt(tube,"DollyAxleEnds","PatinatedTrim",(wheel_x+hand*.078,yy,.918),(hand,0,0),.021)
            if dy>0:
                box("DollyBrakePedals","PatinatedTrim",(wheel_x,yy+.066,.968),
                    (.101,.112,.020),bevel=.006)
        tube("SceneryDollyHandle","ScenicIron",[(x+side*.514,y+.404,1.043),
             (x+side*.514,y+.493,1.495),(x+side*.510,y+.446,1.702),
             (x+side*.469,y+.414,1.735)],.029,12)
        box("DollyHandlePlates","ScenicIron",(x+side*.514,y+.398,1.098),(.127,.121,.048),bevel=.009)
        for dx in (-.037,.038):
            bolt(tube,"DollyHandleBolts","PatinatedTrim",(x+side*.514+dx,y+.402,1.124),(0,0,1),.013)
    tube("SceneryDollyHandle","ScenicIron",[(x-.469,y+.414,1.735),(x+.469,y+.414,1.735)],.029,12)
    tube("DollyHandleGrip","SceneryRubber",[(x-.272,y+.414,1.735),(x+.272,y+.414,1.735)],.035,14)
