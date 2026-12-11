"""Static left-wing counterweight sets at the four existing scenery positions."""

import math

import bmesh

from mathutils import Vector


BAYS = (45.51, 47.25, 48.98, 50.68)
WALL = -12.124
TRACK = -11.966
ARBOR_LINE = -11.914
HAND_LINE = -11.503
WORK_Y = -.113
LIFT_Y = .131
SHEAVE_X = (ARBOR_LINE + HAND_LINE) / 2
SHEAVE_R = (HAND_LINE - ARBOR_LINE) / 2
HEAD_Z = 10.624
FLOOR_Z = 1.123
LIFT_X = -11.687
LIFT_Z = 10.935
LIFT_R = LIFT_X - ARBOR_LINE

FINISHES = {
    "RigSteel": ("667078", .47, .59, "", 0),
    "RigCastIron": ("4D4E4A", .34, .76, "Plaster", 0),
    "RigRope": ("A28A64", 0, .86, "", 0),
    "RigLiftLine": ("575455", .47, .68, "", 0),
    "RigOxide": ("794538", .10, .63, "", 0),
}


def pin(area, tube, name, finish, point, axis, radius, depth, segments=8):
    p, n = Vector(point), Vector(axis)
    tube(area, name, finish, [p - n*depth/2, p + n*depth/2], radius, segments)


def guide(area, box, tube, y):
    for side in (-1, 1):
        yy = y + side*.275
        box(area,"LeftFlyGuideChannels","RigCastIron",(WALL+.022,yy,6.075),
            (.055,.117,8.879),bevel=.009)
        box(area,"LeftFlyGuideWebs","RigSteel",(TRACK-.037,yy,6.032),
            (.084,.043,9.264),bevel=.006)
        box(area,"LeftFlyGuideHeads","RigSteel",(TRACK+.023,yy,6.031),
            (.038,.100,9.226),bevel=.007)
        for z in (1.456,2.67,4.58,6.61,8.84,10.42):
            box(area,"LeftFlyGuideBrackets","BackstageEnamel",(-12.049,yy,z),
                (.108,.128,.106),bevel=.009)
            for dy in (-.037,.037):
                pin(area,tube,"LeftFlyGuideScrews","PatinatedTrim",(-11.986,yy+dy,z),
                    (1,0,0),.016,.027)
        for z in (1.496,10.626):
            box(area,"LeftFlyTravelStops","RigCastIron",(TRACK+.024,yy,z),(.101,.129,.085),bevel=.013)
            pin(area,tube,"LeftFlyStopScrews","PatinatedTrim",(TRACK+.077,yy,z),(1,0,0),.023,.025)


def arbor(area, box, tube, extrude, row, y):
    base = 3.491 + .49*(row % 3)
    cap = base+.687
    box(area,"LeftFlyArborFeet","RigSteel",(TRACK+.004,y,base+.018),(.204,.459,.086),bevel=.013)
    box(area,"LeftFlyArborCrown","RigSteel",(TRACK+.004,y,cap),(.204,.464,.078),bevel=.012)
    for dz, name in ((.019,"Lower"),(.652,"Upper")):
        for side in (-1,1):
            yy = y+side*.254
            box(area,"LeftFlyArbor"+name+"Slides","RigCastIron",(TRACK+.054,yy,base+dz),
                (.076,.112,.076),bevel=.008)
            for dy in (-.047,.047):
                box(area,"LeftFlyGuideShoes","RigSteel",(TRACK+.022,yy+dy,base+dz),
                    (.067,.032,.064),bevel=.008)
    for side in (-1,1):
        yy = y+side*.176
        pin(area,tube,"LeftFlyArborTieRods","RigSteel",(TRACK+.008,yy,base+.342),
            (0,0,1),.018,.738,12)
        for z in (base+.043,cap+.055):
            pin(area,tube,"LeftFlyArborNuts","PatinatedTrim",(TRACK+.008,yy,z),
                (0,0,1),.029,.034,6)

    # Casting slots open toward the aisle, so the blocks can slide onto both rods.
    a,b = TRACK-.075,TRACK+.103
    for i in range(5):
        z=base+.058+.093*i
        outline=[
            (a,-.220),(a+.011,-.233),(b-.014,-.233),(b,-.219),
            (b,-.202),(TRACK-.024,-.202),(TRACK-.031,-.195),
            (TRACK-.031,-.157),(TRACK-.024,-.150),(b,-.150),
            (b,.150),(TRACK-.024,.150),(TRACK-.031,.157),
            (TRACK-.031,.195),(TRACK-.024,.202),(b,.202),(b,.219),
            (b-.014,.233),(a+.011,.233),(a,.220),
        ]
        extrude(area,"LeftFlySlottedWeights","RigCastIron",[(x,y+dy,z) for x,dy in outline],
                (0,0,.087),True)
        box(area,"LeftFlyWeightGripLips","RigSteel",(b+.007,y,z+.050),(.033,.190,.023),bevel=.009)

    # Keeper bridges the top casting. Collars on the tie rods keep it seated.
    keeper = base+.538
    box(area,"LeftFlyHoldDownPlate","RigSteel",(TRACK+.004,y,keeper),
        (.194,.457,.047),bevel=.009)
    for dy in (-.176,.176):
        yy=y+dy
        pin(area,tube,"LeftFlyKeeperCollars","RigCastIron",(TRACK+.008,yy,keeper+.051),
            (0,0,1),.044,.068,12)
        pin(area,tube,"LeftFlyKeeperPins","PatinatedTrim",(TRACK+.023,yy,keeper+.053),
            (1,0,0),.015,.128)
        p=TRACK+.082
        tube(area,"LeftFlyKeeperPinRings","PatinatedTrim",[
            (p,yy+.024*math.cos(i*math.tau/12),keeper+.073+.024*math.sin(i*math.tau/12))
            for i in range(13)],.006,6,frame=(1,0,0))
    for dy,z in ((WORK_Y,cap+.100),(LIFT_Y,cap+.100),(WORK_Y,base-.063)):
        pin(area,tube,"LeftFlyArborRopeEyes","PatinatedTrim",(ARBOR_LINE,y+dy,z),
            (0,0,1),.036,.118,12)
    return base,cap


def sheave(area, box, tube, mesh, join_rings, label, x, y, z, radius, floor=False):
    # Revolve a closed profile with a low running surface between the two rims.
    profile=[(-.035,.039),(-.035,radius+.015),(-.026,radius+.026),(-.016,radius+.020),
             (-.009,radius-.014),(.009,radius-.014),(.016,radius+.020),
             (.026,radius+.026),(.035,radius+.015),(.035,.039)]
    bm=mesh(area,label+"GroovedWheels","RigCastIron")
    rings=[[bm.verts.new((x+r*math.cos(i*math.tau/40),y+d,z+r*math.sin(i*math.tau/40)))
            for i in range(40)] for d,r in profile]
    join_rings(bm,rings+[rings[0]])
    pin(area,tube,label+"Axles","RigSteel",(x,y,z),(0,1,0),.037,.226,16)
    for side in (-1,1):
        yy=y+side*.078
        pin(area,tube,label+"BearingCaps","PatinatedTrim",(x,y+side*.096,z),(0,1,0),.055,.035,14)
        pin(area,tube,label+"AxleNuts","RigSteel",(x,y+side*.123,z),(0,1,0),.027,.032,6)
        if floor:
            box(area,label+"PillowBlocks","BackstageEnamel",(x,yy,(z+.872)/2),
                (.142,.054,z-.872+.086),bevel=.011)
        else:
            start,end=WALL+.036,x+.057
            box(area,label+"MountingForks","RigSteel",((start+end)/2,yy,z),
                (end-start,.045,.113),bevel=.010)
    if floor:
        box(area,label+"BasePlates","BackstageEnamel",(x,y,.865),
            (.460,.298,.026),bevel=.006)
        for dx in (-.177,.177):
            for dy in (-.109,.109):
                pin(area,tube,label+"FloorAnchors","PatinatedTrim",(x+dx,y+dy,.882),(0,0,1),.020,.023)
    else:
        box(area,label+"Backplates","BackstageEnamel",(WALL+.021,y,z),
            (.052,.219,.257),bevel=.013)
        for dy in (-.073,.073):
            for dz in (-.087,.087):
                pin(area,tube,label+"WallAnchors","PatinatedTrim",(WALL+.053,y+dy,z+dz),
                    (1,0,0),.020,.022)


def rope_arc(cx,y,cz,r,start,finish,steps):
    return [(cx+r*math.cos(t),y,cz+r*math.sin(t))
            for t in (math.pi*(start+(finish-start)*i/steps) for i in range(steps+1))]


def reeve(area, tube, y, base, cap):
    working=y+WORK_Y
    top=rope_arc(SHEAVE_X,working,HEAD_Z,SHEAVE_R,1,0,20)
    bottom=rope_arc(SHEAVE_X,working,FLOOR_Z,SHEAVE_R,0,-1,20)
    tube(area,"LeftFlyOperatingLine","RigRope",
         [(ARBOR_LINE,working,cap+.130),*top,*bottom,(ARBOR_LINE,working,base-.097)],
         .016,10,frame=(0,1,0))
    lifting=y+LIFT_Y
    loft=rope_arc(LIFT_X,lifting,LIFT_Z,LIFT_R,1,.5,14)
    tube(area,"LeftFlyLiftLine","RigLiftLine",
         [(ARBOR_LINE,lifting,cap+.132),*loft,(-8.98,lifting,LIFT_Z+LIFT_R)],
         .012,10,frame=(0,1,0))
    # A fixed pickup plate receives the dressed line beyond the rolling head.
    tube(area,"LeftFlyLoftEye","RigSteel",[
        (-8.985,lifting+.030*math.cos(i*math.tau/12),LIFT_Z+LIFT_R+.030*math.sin(i*math.tau/12))
        for i in range(13)],.010,8,frame=(1,0,0))
    tube(area,"LeftFlyLoftEyeHang","RigSteel",
         [(-8.985,lifting,LIFT_Z+LIFT_R+.018),(-8.985,lifting,11.60)],.017,8)


def rope_lock(area, box, tube, y):
    yy=y+WORK_Y
    box(area,"LeftFlyLockRail","GalleryWalnut",(-11.825,yy,1.557),
        (.590,.649,.131),bevel=.019)
    box(area,"LeftFlyLockRailFoot","RigSteel",(-12.092,yy,1.490),(.082,.232,.263),bevel=.012)
    for dy in (-.089,.089):
        pin(area,tube,"LeftFlyLockRailAnchors","PatinatedTrim",(-12.044,yy+dy,1.489),
            (1,0,0),.020,.027)
    box(area,"LeftFlyRopeLockSeats","RigSteel",(-11.590,yy,1.625),
        (.116,.199,.065),bevel=.012)
    for dy in (-.072,.072):
        box(area,"LeftFlyRopeLockForks","RigSteel",(-11.493,yy+dy,1.626),
            (.107,.052,.061),bevel=.010)
    box(area,"LeftFlyRopeLockFixedJaws","RigCastIron",(-11.552,yy,1.738),
        (.077,.117,.185),bevel=.012)
    box(area,"LeftFlyRopeLockMovableJaws","RigCastIron",(-11.460,yy,1.741),
        (.051,.112,.165),bevel=.013)
    for x in (-11.532,-11.478):
        box(area,"LeftFlyRopeLockPads","BackstageEnamel",(x,yy,1.739),
            (.022,.079,.129),bevel=.009)
    pin(area,tube,"LeftFlyRopeLockPivot","PatinatedTrim",(-11.556,yy,1.681),(0,1,0),.037,.159,12)
    tube(area,"LeftFlyRopeLockLevers","RigSteel",[
        (-11.556,yy-.066,1.681),(-11.414,yy-.069,1.694),
        (-11.386,yy-.069,1.780),(-11.394,yy-.069,1.838)],.020,10)
    tube(area,"LeftFlyRopeLockGrips","RigOxide",[
        (-11.386,yy-.069,1.773),(-11.393,yy-.069,1.848)],.034,12)
    for dy in (-.075,.075):
        pin(area,tube,"LeftFlyRopeLockScrews","PatinatedTrim",(-11.486,yy+dy,1.660),
            (0,0,1),.017,.023)


def deck_spans():
    cursor=44.5275
    for y in BAYS:
        mid=y+WORK_Y
        yield cursor,mid-.058
        cursor=mid+.058
    yield cursor,50.9285


def gallery_deck(area, box, tube):
    # The operating line passes through four narrow slots in the planks.
    # The existing gallery footprint and collider layout are carried through.
    for lo,hi in ((-11.8495,HAND_LINE-.051),(HAND_LINE+.051,-10.5465)):
        box(area,"LeftFlyGalleryDeck","ScenicIron",((lo+hi)/2,47.728,7.771),
            (hi-lo,6.401,.194),bevel=.015)
    for lo,hi in deck_spans():
        box(area,"LeftFlyGalleryDeckInfill","ScenicIron",(HAND_LINE,(lo+hi)/2,7.771),
            (.099,hi-lo,.190),bevel=.008)
    for y in BAYS:
        for x in (HAND_LINE-.062,HAND_LINE+.062):
            box(area,"LeftFlyGallerySlotEdges","RigSteel",(x,y+WORK_Y,7.878),
                (.026,.156,.032),bevel=.006)
    for offset in (-.508,-.251,0,.249,.506):
        x=-11.198+offset
        spans=deck_spans() if abs(x-HAND_LINE)<.076 else ((44.56,50.911),)
        for lo,hi in spans:
            if hi-lo > .06:
                tube(area,"LeftFlyGalleryTreadStrips","CarvedOak",[(x,lo+.009,7.884),(x,hi-.009,7.884)],.018,8)


def build(area, box, tube, extrude, mesh, join_rings, light):
    for row,y in enumerate(BAYS):
        guide(area,box,tube,y)
        base,cap=arbor(area,box,tube,extrude,row,y)
        sheave(area,box,tube,mesh,join_rings,"LeftFlyHead",SHEAVE_X,y+WORK_Y,HEAD_Z,SHEAVE_R)
        sheave(area,box,tube,mesh,join_rings,"LeftFlyLift",LIFT_X,y+LIFT_Y,LIFT_Z,LIFT_R)
        sheave(area,box,tube,mesh,join_rings,"LeftFlyReturn",SHEAVE_X,y+WORK_Y,FLOOR_Z,SHEAVE_R,floor=True)
        reeve(area,tube,y,base,cap)
        rope_lock(area,box,tube,y)
    gallery_deck(area,box,tube)
    for y in (46.40,49.98):
        light("LeftFlyHeadRake",(-10.21,y-1.21,10.36),105,(.81,.87,.98),.68,5.10,
              target=(-11.73,y+.26,10.70),unity=2.5,angle=98)
    light("LeftFlyLockRake",(-10.48,49.14,2.78),78,(.93,.87,.77),.62,4.25,
          target=(-11.48,50.25,1.62),unity=1.92,angle=89)


def build_right(area, box, tube, extrude, mesh, join_rings, light):
    mirrored_meshes = set()

    def mirror_parts(operation):
        def add(part_area, name, finish, *args, **kwargs):
            right_name = name.replace("LeftFly", "RightFly", 1)
            result = operation(part_area, right_name, finish, *args, **kwargs)
            mirrored_meshes.add(mesh(part_area, right_name, finish))
            return result
        return add

    def right_position(point):
        return (-point[0], point[1], point[2])

    def right_light(name, position, power, color, radius, reach, *, target, unity, angle):
        head = "Head" in name
        light(name.replace("LeftFly", "RightFly", 1), right_position(position),
              power, (.90,.91,.95) if head else (.96,.89,.79), radius, reach,
              target=right_position(target), unity=unity*(.94 if head else .87), angle=angle)

    build(area,mirror_parts(box),mirror_parts(tube),mirror_parts(extrude),
          mirror_parts(mesh),join_rings,right_light)
    for bm in mirrored_meshes:
        for vertex in bm.verts:
            vertex.co.x = -vertex.co.x
        bmesh.ops.reverse_faces(bm, faces=list(bm.faces))
