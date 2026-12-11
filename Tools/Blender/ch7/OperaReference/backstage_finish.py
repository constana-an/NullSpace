"""Service passage carpentry and the left wing work lights, in metres."""

import math

from mathutils import Vector


FINISHES = {
    "BackstageOak": ("957B63", 0, .66, "StageOak", 0),
    "BackstageSteel": ("545961", .52, .63, "", 0),
    "BackstageEnamel": ("30373B", .19, .57, "Plaster", 0),
    "BackstageLens": ("E3CC93", 0, .46, "", .30),
}


def portal(area, box, tube, extrude, mesh, join_rings, authored_uvs, name, x, y,
           radius, rise, spring, opening_half_width, opening_top, wall_depth):
    # One timber sweep carries the rebate without a seam at the spring line.
    profile = [
        (.013, -.241), (.061, -.241), (.074, -.230), (.174, -.230),
        (.187, -.224), (.187, .208), (.166, .238), (.065, .238),
        (.052, .220), (.018, .220), (.002, .201), (.002, -.231),
    ]
    base = .853
    sections = [(1, 0, base)] + [
        (math.cos(math.pi*i/38), math.sin(math.pi*i/38), spring) for i in range(39)
    ] + [(-1, 0, base)]
    bm = mesh(area, name + "Liner", "BackstageOak")
    rings = [[bm.verts.new((x+(radius+a)*c, y+b, z+(rise+.70*a)*s))
              for a,b in profile] for c,s,z in sections]
    join_rings(bm, rings, cap=True)
    uv = bm.loops.layers.uv.verify()
    authored_uvs.add(bm)
    distance = 0
    uv_by_vert = {}
    profile_by_vert = {}
    for i, ring in enumerate(rings):
        if i:
            distance += (ring[0].co - rings[i-1][0].co).length
        for vertex,(offset,depth) in zip(ring,profile):
            profile_by_vert[vertex] = (offset,depth)
            uv_by_vert[vertex] = (.14+distance*.082, .245+offset*.22+depth*.092)
    for face in bm.faces:
        if len(face.verts) == len(profile):
            for loop in face.loops:
                a,b = profile_by_vert[loop.vert]
                loop[uv].uv = (.24+a, .242+b*.20)
        else:
            for loop in face.loops:
                loop[uv].uv = uv_by_vert[loop.vert]

    # The plaster/black wall has a rectangular opening behind the arched liner.
    # Close just the curved corner pockets with a recessed timber packing piece.
    padding = .161
    outer_curve = [(x+(radius+padding)*c, y-wall_depth/2+.016,
                    spring+(rise+.70*padding)*s) for c,s,_ in sections[1:-1]]
    edge = max(opening_half_width+.021, radius+padding+.025)
    at_y = outer_curve[0][1]
    extrude(area, name+"ArchPacking", "GalleryWalnut", [
        (x+edge, at_y, opening_top+.071),
        (x+edge, at_y, spring-.092),
        (outer_curve[0][0], at_y, spring-.092),
        *outer_curve,
        (outer_curve[-1][0], at_y, spring-.092),
        (x-edge, at_y, spring-.092),
        (x-edge, at_y, opening_top+.071),
    ], (0, wall_depth-.033, 0), True)

    box(area, name+"Sill", "BackstageOak", (x,y-.004,.859),
        (2*radius-.014,.533,.036), bevel=.006)
    for face in (-1,1):
        yy=y+face*.239
        for side in (-1,1):
            xx=x+side*(radius+.094)
            box(area, name+"JambShoes", "BackstageSteel",(xx,yy,.989),(.139,.042,.251),bevel=.009)
            for z in (.907,1.075):
                fastener(area,tube,name+"JambFixings","PatinatedTrim",(xx,yy+face*.024,z),(0,face,0))
        # The wood wears against a recessed iron edge where the dollies cross.
        yy=y+face*.186
        box(area,name+"SillWearEdge","BackstageSteel",(x,yy,.882),
            (2*radius-.052,.062,.015),bevel=.003)
        for dx in (-.77*radius,0,.77*radius):
            fastener(area,tube,name+"SillFixings","ScenicIron",(x+dx,yy,.892),(0,0,1),.010)


TRANSPORT_HALF_WIDTH = 1.62
TRANSPORT_HEAD = 4.13
WING_PORTAL_X = -9.145
STORE_PORTAL_X = -9.225
LOADING_DOOR_Y = 60.91


def transport_portal(area, box, tube, extrude, name, x, y, depth, finish="BackstageOak"):
    # The timber liner is outside the rectangular usable opening. Keep the
    # running surface level with both rooms so the small casters can cross it.
    half, head, floor = TRANSPORT_HALF_WIDTH, TRANSPORT_HEAD, .85
    inner = half-.054
    front = y-(depth+.054)/2
    corners = [
        (-half,floor),(-inner,floor),(-inner,head-.056),(inner,head-.056),
        (inner,floor),(half,floor),(half,head),(-half,head),
    ]
    extrude(area,name+"Liner",finish,[(x+xx,front,z) for xx,z in corners],
            (0,depth+.054,0),True)
    for side in (-1, 1):
        for face in (-1,1):
            trim_y = y + face * (depth*.5+.016)
            trim_x = x + side * (half+.063)
            box(area, name+"FaceTrim",finish,(trim_x,trim_y,(floor+head)/2),
                (.136,.072,head-floor),bevel=.008)
            box(area,name+"JambShoes","BackstageSteel",(trim_x,trim_y+face*.04,1.01),
                (.126,.036,.257),bevel=.008)
            for z in (.916,1.105):
                fastener(area,tube,name+"JambFixings","PatinatedTrim",
                         (trim_x,trim_y+face*.060,z),(0,face,0))
    box(area,name+"SillWearEdge","BackstageSteel",(x,y,.845),
        (2*half-.100,depth+.14,.02),bevel=.003)


def fastener(area, tube, part, finish, p, axis, radius=.012):
    point, normal = Vector(p), Vector(axis)
    tube(area, part, finish, [point-normal*.004,point+normal*.005], radius, 8)


def wall_guard(area, box, tube, name, axis, wall, face, runs):
    for lo,hi in runs:
        count = max(1, math.ceil((hi-lo)/1.23))
        length = (hi-lo)/count

        def position(along, depth, height):
            normal = wall+depth*face
            return (along,normal,height) if axis=="y" else (normal,along,height)

        def shape(length, depth, height):
            return (length,depth,height) if axis=="y" else (depth,length,height)

        normal = (0,face,0) if axis=="y" else (face,0,0)
        for sector in range(count):
            center = lo+(sector+.5)*length
            box(area,name+"SkirtingBoards","BackstageOak",position(center,.015,1.025),
                shape(length-.008,.057,.340),bevel=.007)
            box(area,name+"SkirtingCoves","GalleryWalnut",position(center,.032,1.176),
                shape(length-.006,.047,.046),bevel=.009)
            for end in (-1,1):
                anchor = center+end*(length/2-.067)
                fastener(area,tube,name+"SkirtingFixings","BackstageSteel",
                         position(anchor,.045,1.072),normal,.013)
        box(area,name+"KickStrips","BackstageSteel",position((lo+hi)/2,.041,.913),
            shape(hi-lo-.005,.032,.104),bevel=.007)
        for end in (lo+.029,hi-.029):
            box(area,name+"EndShoes","BackstageSteel",position(end,.048,1.029),
                shape(.047,.043,.315),bevel=.007)
            fastener(area,tube,name+"EndFixings","PatinatedTrim",position(end,.072,1.139),normal,.011)


def crossover(area, box, tube, extrude, light):
    transport_portal(area,box,tube,extrude,"BackstageLeftPortal",WING_PORTAL_X,51.72,.34)
    wall_guard(area,box,tube,"BackstageHallSouth","y",51.89,1,
               [(-12.10,-10.91),(-7.40,-.33)])
    wall_guard(area,box,tube,"BackstageHallNorth","y",55.70,-1,
               [(-12.10,-11.00),(-7.43,-.33)])
    wall_guard(area,box,tube,"BackstageHallReturn","x",-12.13,1,[(51.958,55.651)])
    # Keep the high dado at the side of the arch and seat the base of each stile
    # on the new running plinth.
    for lo,hi in ((-12.11,-10.91),(-7.39,-5.58)):
        mid=(lo+hi)/2
        box(area,"BackstagePortalPanel","FlyMask",(mid,51.92,2.284),
            (hi-lo,.095,2.147),bevel=.020)
        for z in (1.782,3.312):
            box(area,"BackstagePortalRail","BackstageOak",(mid,51.965,z),
                (hi-lo+.016,.090,.097),bevel=.012)
        for x in (lo+.067,mid,hi-.067):
            box(area,"BackstagePortalStiles","BackstageOak",(x,51.974,1.470),
                (.061,.075,.554),bevel=.011)
    light("LeftCrossoverWash",(-7.02,53.82,3.88),105,(.99,.84,.66),.82,5.75,
          target=(-9.91,54.58,1.25),unity=2.44,angle=105)
    light("LeftPortalWarmRake",(-10.21,53.04,3.45),82,(1,.85,.66),.58,3.85,
          target=(-9.79,51.88,1.56),unity=2.31,angle=86)
    light("LeftPortalNeutralReturn",(-8.78,50.48,3.18),64,(.79,.85,.95),.52,4.16,
          target=(-9.36,52.56,1.06),unity=1.52,angle=83)


def store_entrance(area, box, tube, extrude):
    transport_portal(area,box,tube,extrude,"BackstageStorePortal",STORE_PORTAL_X,55.80,.20)


def loading_bay(area, collision, box, tube, extrude, solid, plate, partition, light, lamp, staff_plaque):
    x, y = STORE_PORTAL_X, LOADING_DOOR_Y
    near, far = y+.125, 65.52
    wall_left, wall_right = -12.46, -6.05
    transport_portal(area,box,tube,extrude,"SceneryLoadingPortal",x,y,.25,"ScenicIron")
    plate(area,"LoadingApron","ExteriorStone",wall_left,wall_right,61.00,far,.85,.34)
    for edge in (wall_left,wall_right):
        partition(area,"LoadingReturns","ExteriorStone","x",edge,near,far,.85,4.27,depth=.29)
        box(area,"LoadingCoping","Lime",(edge,(near+far)/2,4.27),
            (.37,far-near,.16),bevel=.02)
    partition(area,"LoadingEndWall","ExteriorStone","y",far,wall_left,wall_right,.85,3.55,
              [(x-1.70,x+1.70,.85,3.55)],depth=.29)
    for bar in range(-8,9):
        xx=x+bar*.193
        tube(area,"LoadingYardGateBars","ScenicIron",[(xx,far,1.01),(xx,far,3.53)],.022,8)
    for z in (1.07,1.71,3.37):
        tube(area,"LoadingYardGateRails","ScenicIron",[(x-1.69,far,z),(x+1.69,far,z)],.037,8)
    box(collision,"11_LoadingYardGate","Black",(x,far,2.2),(3.40,.095,2.70))
    box(area,"LoadingLaneBeyond","ExteriorStone",(x,far+.97,.70),(5.05,1.95,.23))
    # A sliding leaf is parked to each side of the working opening.
    for side in (-1,1):
        leaf_x = x+side*(TRANSPORT_HALF_WIDTH+.73)
        solid(area,"LoadingDoorLeaves","WorkOak",(leaf_x,y+.23,2.49),(1.42,.102,3.20))
        for bottom in (1.06,2.49,3.88):
            box(area,"LoadingDoorStraps","ScenicIron",(leaf_x,y+.299,bottom),
                (1.34,.063,.105),bevel=.008)
        tube(area,"LoadingDoorPulls","ScenicIron",
             [(leaf_x-side*.57,y+.311,1.66),(leaf_x-side*.57,y+.382,1.66),
              (leaf_x-side*.57,y+.382,1.92),(leaf_x-side*.57,y+.311,1.92)],.021,10)
    box(area,"LoadingDoorTrack","ScenicIron",(x,y+.25,4.17),(6.24,.16,.097),bevel=.007)
    for sign in (-1,1):
        yy=y+(.311 if sign>0 else -.224)
        staff_plaque(area,"LoadingDoorSign"+str(sign),"SCENERY LOADING",
                     -6.81,yy,3.56,1.49,outward=-sign,font_size=.114)
    for edge in (-11.48,-6.84):
        lamp(area,"LoadingWorkLantern",(edge,y+.48,3.52),112,"LoadingWorkGlow",.13,5.4,.065)
    light("LoadingApronWorkWash",(x,64.28,4.49),135,(.79,.88,1.0),.90,7.6,
          target=(x,61.00,1.17),unity=3.12,angle=96)
    light("LoadingDoorWorkWash",(x,59.98,3.90),98,(1,.83,.63),.82,5.7,
          target=(x,61.53,1.20),unity=2.15,angle=103)


def wing(area, box, tube, mesh, join_rings, light):
    # An existing side light now has a wall plate, braced arm, pivot and power feed.
    wall_guard(area,box,tube,"BackstageWingReturn","y",51.55,-1,
               [(-12.10,-10.91),(-7.39,-7.13)])
    for y in (46.42,49.76):
        box(area,"BackstageLampPlate","BackstageSteel",(-12.102,y,4.386),
            (.066,.232,.564),bevel=.020)
        for offset in (-.074,.074):
            for z in (4.185,4.572):
                fastener(area,tube,"BackstageLampAnchors","PatinatedTrim",
                         (-12.064,y+offset,z),(1,0,0),.019)
        box(area,"BackstageLampArm","BackstageSteel",(-11.758,y,4.388),
            (.665,.105,.099),bevel=.012)
        tube(area,"BackstageLampBrace","BackstageSteel",
             [(-12.077,y,4.159),(-11.472,y,4.359)],.035,8)
        box(area,"BackstageLampArmKnuckle","BackstageSteel",(-11.456,y,4.341),
            (.092,.142,.165),bevel=.015)
        box(area,"BackstageLampJunction","BackstageEnamel",(-12.062,y+.218,4.559),
            (.112,.145,.209),bevel=.018)
        tube(area,"BackstageLampConduit","BackstageEnamel",
             [(-12.057,y+.21,5.12),(-12.057,y+.21,4.65)],.018,10)
        tube(area,"BackstageLampLead","BackstageEnamel",
             [(-12.014,y+.219,4.515),(-11.915,y+.213,4.421),(-11.724,y+.086,4.448),
              (-11.518,y+.065,4.428),(-11.437,y+.038,4.322)],.012,8)

        center = Vector((-11.397,y,4.230))
        target = Vector((-9.96,y-.45,1.60))
        aim = (target-center).normalized()
        across = Vector((0,1,0)).cross(aim).normalized()
        up = aim.cross(across).normalized()

        def point(depth, horizontal, vertical):
            return center+aim*depth+across*horizontal+up*vertical

        def turned(name, finish, profile):
            bm = mesh(area,name,finish)
            rings = [[bm.verts.new(point(depth, r*math.cos(i*math.tau/24),
                                       r*math.sin(i*math.tau/24))) for i in range(24)]
                     for depth,r in profile]
            join_rings(bm,rings,cap=True)

        turned("BackstageLampBody","BackstageEnamel",
               [(-.254,.067),(-.227,.103),(-.102,.128),(.056,.158),(.071,.151)])
        # An open annular lip lets the inset lens read as glass inside the housing.
        bm = mesh(area,"BackstageLampBezel","BackstageSteel")
        surround = [(.049,.141),(.051,.169),(.082,.170),(.099,.160),(.101,.144),(.090,.135)]
        rings = [[bm.verts.new(point(depth,r*math.cos(i*math.tau/24),
                                    r*math.sin(i*math.tau/24))) for i in range(24)]
                 for depth,r in surround]
        join_rings(bm,rings+[rings[0]])
        turned("BackstageLampLens","BackstageLens",[(.073,.133),(.085,.133),(.093,.116)])
        for k in (-1,1):
            a=Vector((0,1,0))*k
            tube(area,"BackstageLampYoke","BackstageSteel",
                 [Vector((-11.455,y,4.306))+a*.051,Vector((-11.447,y,4.243))+a*.158,
                  center+a*.139],.022,8)
            fastener(area,tube,"BackstageLampPivot","PatinatedTrim",center+a*.157,a,.033)
        for bar in (-.062,.062):
            h = math.sqrt(.152**2-bar**2)
            tube(area,"BackstageLampGuard","BackstageSteel",
                 [point(.096,-h,bar),point(.123,-h*.77,bar),
                  point(.130,h*.77,bar),point(.096,h,bar)],.010,8)
        light("LeftWingWorkBeam",point(.150,0,0),148,(.81,.86,.94),.68,6.25,
              target=target,unity=2.69,angle=95)
    tube(area,"BackstageLampFeed","BackstageEnamel",
         [(-12.055,46.482,5.12),(-12.055,50.026,5.12)],.019,10)
    for y in (46.95,48.12,49.31):
        box(area,"BackstageLampFeedClips","BackstageSteel",(-12.08,y,5.12),
            (.079,.039,.060),bevel=.006)
