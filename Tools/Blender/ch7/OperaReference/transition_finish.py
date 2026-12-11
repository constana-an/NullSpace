"""Door linings, floor joints and local reflected light for C7 circulation."""

import math

import numpy as np
from mathutils import Vector


FINISHES = {"SalonCeilingPlaster": ("F4E4CB", 0, .82, "SalonCeilingPlaster", 1.03)}
EMISSION_TEXTURES = {"SalonCeilingPlaster": "SalonCeilingBounce"}


def maps(write):
    size = 512
    v,u = np.mgrid[:size,:size] / (size-1)
    rng = np.random.default_rng(275)
    grain = rng.normal(0,.013,(size,size))
    mottle = (.010*np.sin(33*u+9*v) + .014*np.cos(7*u-13*v)
              +.008*np.sin(31*v-6*u)*np.cos(13*u))
    plaster = np.array((.855,.813,.753))+(grain+mottle)[...,None]
    write("SalonCeilingPlaster",plaster)
    # Room-local diffuse fill on the plaster underside, after the broad
    # reflection from the walls. The render still shades the plaster albedo.
    spread = np.exp(-((u-.39)/.37)**2-((v-.53)/.43)**2)
    rear_return = np.exp(-((u-.82)/.46)**2-((v-.51)/.50)**2)
    edge = 1-.085*(2*v-1)**2
    strength = (.231+.433*spread+.132*rear_return)*edge
    write("SalonCeilingBounce",strength[...,None]*np.array((1,.843,.598)))


def lining(area, mesh, join_rings, authored, name, finish, center, across, into,
           base, spring, radius, rise, depth):
    """A continuous rebate around an existing opening, with grain along the sweep."""
    p=Vector((*center,0))
    u,n=Vector((*across,0)),Vector((*into,0))
    profile=((0,0),(.032,0),(.032,.023),(.070,.023),(.101,.035),
             (.126,.035),(.128,depth-.017),(.106,depth),(.044,depth),
             (.033,depth-.019),(.015,depth-.019),(0,depth-.036))
    gap=math.pi/48
    trail=[(1,0,base)]
    trail.extend((math.cos(i*gap),math.sin(i*gap),spring) for i in range(49))
    trail.append((-1,0,base))
    bm=mesh(area,name,finish)
    authored.add(bm)
    old_faces=set(bm.faces)
    uv=bm.loops.layers.uv.verify()
    lookup={}
    uv_width={}
    rings=[]
    span=0
    last=None
    around=[0]
    for a,b in zip(profile,profile[1:]):
        around.append(around[-1]+math.dist(a,b))
    for c,s,z in trail:
        ring=[]
        for j,(r,d) in enumerate(profile):
            co=p+u*((radius+r)*c)+n*d+Vector((0,0,z+(rise+.77*r)*s))
            vert=bm.verts.new(co)
            if j==0:
                if last is not None:
                    span+=(co-last).length
                last=co
            lookup[vert]=(span,j)
            uv_width[vert]=(r,d)
            ring.append(vert)
        rings.append(ring)
    join_rings(bm,rings,True)

    edge=len(profile)-1
    closing=around[-1]+math.dist(profile[-1],profile[0])
    for face in bm.faces:
        if face in old_faces:
            continue
        seam={lookup[vert][1] for vert in face.verts}=={0,edge}
        cap=len(face.verts)==len(profile)
        for loop in face.loops:
            if cap:
                r,d=uv_width[loop.vert]
                loop[uv].uv=(.221+r*.54,.207+d*.84)
            else:
                length,j=lookup[loop.vert]
                across_profile=closing if seam and j==0 else around[j]
                loop[uv].uv=(.117+length*.45,.021+across_profile*.79)


def screw(area,tube,part,at,axis,finish="RoomAgedBrass",radius=.009):
    p,n=Vector(at),Vector(axis)
    tube(area,part,finish,[p-n*.003,p+n*.004],radius,8)


def salon(area, box, tube, extrude, mesh, join_rings, authored, light):
    lining(area,mesh,join_rings,authored,"StudioTransitionSalonLiner","GalleryWalnut",
           (10.441,9.32),(0,1),(1,0),.011,2.183,1.018,.611,.236)

    # Seat the paper on the room side of the reveal, behind timber and a
    # narrow bead. The apron starts at the back face of the old foyer wall.
    x=10.596
    center=9.32
    wings=((7.315,8.227),(10.413,11.638))
    for lo,hi in wings:
        mid=(lo+hi)/2
        box(area,"StudioTransitionSalonPaperReturn","SalonWallpaper",
            (x+.016,mid,1.086),(.034,hi-lo,2.164))
        box(area,"StudioTransitionSalonSkirting","GalleryWalnut",
            (10.640,mid,.112),(.054,hi-lo-.012,.201),bevel=.012)
        tube(area,"StudioTransitionSalonDadoReturn","PatinatedTrim",
            [(10.665,lo+.012,.873),(10.665,hi-.012,.873)],.012,8)
    curve=[(x,center+1.092*math.cos(i*math.pi/50),
            2.185+.665*math.sin(i*math.pi/50)) for i in range(51)]
    edge_low,edge_high=7.315,11.638
    bed=2.169
    extrude(area,"StudioTransitionSalonPaperArch","SalonWallpaper",[
        (x,edge_high,3.286),(x,edge_high,bed),(x,curve[0][1],bed),*curve,
        (x,curve[-1][1],bed),(x,edge_low,bed),(x,edge_low,3.286)
        ],(.035,0,0),True)

    for direction in (-1,1):
        y=center+direction*1.107
        box(area,"StudioTransitionSalonPlinth","GalleryWalnut",(10.636,y,.124),
            (.167,.141,.222),bevel=.015)
        box(area,"StudioTransitionSalonPlinthCollar","PatinatedTrim",(10.658,y,.216),
            (.153,.147,.028),bevel=.006)
        screw(area,tube,"StudioTransitionSalonPlinthFixings",(10.722,y,.137),(1,0,0))
    box(area,"StudioTransitionSalonSill","LandingLimestone",(10.467,9.32,.004),
        (.553,2.051,.028),bevel=.008)
    for x in (10.212,10.720):
        box(area,"StudioTransitionSalonSillEdge","RoomAgedBrass",(x,9.32,.015),
            (.020,2.013,.008),bevel=.003)
        for y in (8.466,9.32,10.174):
            screw(area,tube,"StudioTransitionSalonSillFixings",(x,y,.021),(0,0,1),radius=.0049)
    for y in (7.313,11.636):
        box(area,"StudioTransitionSalonCornerBead","GalleryWalnut",(15.093,y,1.738),
            (.067,.064,3.070),bevel=.010)
    light("TransitionSalonJamb", (11.35,8.57,2.81),44,(1,.88,.71),.53,2.80,
          target=(10.56,8.34,1.69),unity=.91,angle=92)
    light("TransitionSalonPaperLeft",(12.82,9.55,2.48),69,(.97,.93,.84),.84,4.13,
          target=(13.35,7.34,1.86),unity=1.25,angle=103)
    light("TransitionSalonPaperRight",(12.84,9.31,2.53),73,(1,.945,.84),.88,4.21,
          target=(13.42,11.60,1.85),unity=1.38,angle=102)


def public_portal(area, box, tube, mesh, join_rings, authored,
                  x, start, direction, rim, spring, rise, sill_y, span):
    lining(area,mesh,join_rings,authored,"StudioTransitionPublicLiner","GalleryWalnut",
           (x,start),(1,0),(0,direction),.016,spring,rim,rise,.167)
    sill_depth=.39 if direction==1 else .43
    box(area,"StudioTransitionPublicSill","RoomStone",(x,sill_y,.004),
        (span,sill_depth,.030),bevel=.008)
    for face in (-1,1):
        y=sill_y+face*(sill_depth/2-.024)
        box(area,"StudioTransitionPublicSillEdge","RoomAgedBrass",(x,y,.017),
            (span-.047,.023,.009),bevel=.003)
    for side in (-1,1):
        xx=x+side*(rim+.082)
        yy=start+direction*.157
        box(area,"StudioTransitionPublicFoot","GalleryWalnut",(xx,yy,.114),
            (.129,.122,.209),bevel=.012)
        box(area,"StudioTransitionPublicFootPlate","PatinatedTrim",(xx,yy+.064*direction,.101),
            (.092,.020,.130),bevel=.008)
        screw(area,tube,"StudioTransitionPublicFootFixing",(xx,yy+.074*direction,.130),
              (0,direction,0),radius=.008)


def west(area, box, tube, mesh, join_rings, authored, light):
    for x,radius,spring,rise in ((-13.18,1.176,2.430,.565),(-18.50,.849,2.320,.536)):
        public_portal(area,box,tube,mesh,join_rings,authored,
                      x,4.923,1,radius,spring,rise,4.975,2*radius+.010)
    light("TransitionWestCoat",(-13.02,4.31,3.08),41,(1,.90,.77),.51,2.95,
          target=(-13.31,5.25,1.13),unity=.85,angle=95)
    light("TransitionWestWash",(-18.14,4.32,3.07),33,(.97,.94,.86),.49,2.76,
          target=(-18.62,5.28,1.23),unity=.64,angle=89)


def east(area, box, tube, mesh, join_rings, authored, light):
    for x,start,side,radius,spring,rise,sill in (
        (12.65,2.942,-1,1.060,2.490,.516,3.079),
        (18.33,2.942,-1,.946,2.490,.516,3.080),
        (18.39,5.160,1,.921,2.490,.516,5.150),
    ):
        public_portal(area,box,tube,mesh,join_rings,authored,
                      x,start,side,radius,spring,rise,sill,2*radius+.018)
    light("TransitionEastTicket",(12.61,3.86,3.17),40,(1,.89,.73),.56,2.9,
          target=(12.78,3.04,1.31),unity=.83,angle=91)
    light("TransitionEastWash",(18.58,3.75,3.16),33,(.94,.94,.88),.54,2.94,
          target=(18.17,2.91,1.21),unity=.65,angle=90)
    light("TransitionEastBuffet",(18.17,4.58,3.15),41,(1,.89,.73),.52,3.15,
          target=(18.40,5.56,1.13),unity=.82,angle=92)


def service(area, box, tube, mesh, join_rings, authored, light):
    for x in (5.29,9.17):
        lining(area,mesh,join_rings,authored,"StudioTransitionServiceLiner","BackstageOak",
               (x,55.788),(1,0),(0,1),.856,2.566,.680,.468,.151)
        box(area,"StudioTransitionServiceSill","BackstageOak",(x,55.795,.854),
            (1.370,.380,.023),bevel=.005)
        box(area,"StudioTransitionServiceWearPlate","BackstageSteel",(x,55.872,.867),
            (1.283,.069,.010),bevel=.003)
        for offset in (-.485,0,.485):
            screw(area,tube,"StudioTransitionServiceSillFixings",(x+offset,55.873,.873),
                  (0,0,1),finish="RoomNickel",radius=.006)
        for dx in (-.776,.776):
            for z in (1.024,1.179):
                y=55.936
                box(area,"StudioTransitionServiceJambGuard","BackstageSteel",(x+dx,y,z),
                    (.151,.026,.131),bevel=.007)
                screw(area,tube,"StudioTransitionServiceJambPins",(x+dx,y+.015,z+.036),
                      (0,1,0),finish="RoomNickel",radius=.007)
    lining(area,mesh,join_rings,authored,"StudioTransitionHoldingLiner","BackstageOak",
           (7.548,58.77),(0,1),(1,0),.853,2.666,.758,.514,.118)
    box(area,"StudioTransitionHoldingSill","BackstageOak",(7.474,58.77,.854),
        (.362,1.520,.024),bevel=.005)
    for x in (7.326,7.623):
        box(area,"StudioTransitionHoldingWearEdge","BackstageSteel",(x,58.77,.868),
            (.045,1.466,.009),bevel=.003)
    light("TransitionDressingHall",(5.30,54.72,3.26),41,(1,.92,.80),.57,3.0,
          target=(5.32,55.96,1.42),unity=.83,angle=91)
    light("TransitionCallHall",(9.03,54.98,3.22),42,(1,.91,.79),.60,3.17,
          target=(9.18,55.91,1.43),unity=.91,angle=95)
    light("TransitionHoldingLink",(7.19,59.31,3.12),32,(.98,.92,.83),.52,2.72,
          target=(7.72,58.68,1.55),unity=.69,angle=91)
    light("TransitionStoreHall",(-9.68,54.65,3.33),46,(1,.86,.71),.65,3.18,
          target=(-9.17,56.04,1.36),unity=.88,angle=91)
    light("TransitionLeftWingJoin",(-9.20,52.72,3.18),34,(.94,.91,.86),.67,3.42,
          target=(-9.19,51.39,1.49),unity=.71,angle=93)


def store(area, box, tube):
    # Metal straps stop a moving scenic frame from damaging the timber stile.
    for x in (-10.488,-7.961):
        for z in (1.302,1.593):
            y=55.532
            box(area,"StudioTransitionStoreStrikePlate","BackstageSteel",(x,y,z),
                (.128,.034,.224),bevel=.009)
            for dz in (-.071,.071):
                screw(area,tube,"StudioTransitionStoreStrikeFixing",(x,y-.018,z+dz),
                      (0,-1,0),finish="RoomNickel",radius=.008)
