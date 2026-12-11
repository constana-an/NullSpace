"""Final close-view joinery and lighting for the existing opera house rooms."""

from room_finish import print_piece


def coat_check(area, box, tube, lathe, staff_plaque, light):
    # Join the existing coat bays to a shallow, individually numbered upper case.
    front=9.766
    for i in range(5):
        x=-15.20+i*.91
        box(area,"StudioFinalCoatCase","GalleryWalnut",(x,10.035,2.545),
            (.905,.554,.579),bevel=.012)
        box(area,"StudioFinalCoatDoor","WorkOak",(x,front,2.549),
            (.812,.047,.455),bevel=.012)
        box(area,"StudioFinalCoatField","GalleryWalnut",(x,front-.024,2.549),
            (.629,.019,.319),bevel=.007)
        points=[(x+u,front-.035,2.549+v)
                for u,v in ((-.329,-.171),(.329,-.171),(.329,.171),(-.329,.171),(-.329,-.171))]
        tube(area,"StudioFinalCoatDoorBead","CarvedOak",points,.007,8,frame=(0,1,0))
        for z in (2.405,2.681):
            box(area,"StudioFinalCoatHingeLeaf","RoomAgedBrass",(x-.397,front-.028,z),
                (.044,.017,.063),bevel=.004)
            lathe(area,"StudioFinalCoatHingePin","PatinatedTrim",x-.419,front-.033,
                  [(z-.031,.010),(z+.032,.010)],10)
        staff_plaque(area,f"StudioFinalCoatNumber{i+1:02}",f"{i+1:02}",x,9.776,2.578,.247)
        plate=(x+.250,front-.036,2.465)
        box(area,"StudioFinalCoatKeyPlate","RoomAgedBrass",plate,(.071,.017,.046),bevel=.004)
        tube(area,"StudioFinalCoatPull","RoomAgedBrass",[(x+.222,front-.042,2.466),
             (x+.226,front-.072,2.445),(x+.274,front-.072,2.445),(x+.278,front-.042,2.466)],
             .008,9,frame=(0,0,1))
        # Cast socket collars meet the existing brass hanging rails.
        for side in (-1,1):
            z=1.970
            a=x+side*.421
            tube(area,"StudioFinalCoatRailSocket","RoomAgedBrass",
                 [(a-side*.017,9.974,z),(a+side*.023,9.974,z)],.037,12,frame=(0,0,1))
    for z,y,width in ((2.299,9.745,.133),(2.854,9.745,.156),(2.918,9.760,.118)):
        box(area,"StudioFinalCoatCaseTrim","CarvedOak",(-13.38,y,z),(4.61,width,.061),bevel=.014)
    # A threaded bracket picks up the number-tray and the counter front without changing the worktop.
    for x in (-14.99,-13.45,-11.89):
        tube(area,"StudioFinalCoatCounterFoot","RoomAgedBrass",
             [(x,7.103,.127),(x,7.023,.126),(x,6.983,.077)],.014,9,frame=(0,0,1))
        box(area,"StudioFinalCoatCounterMount","PatinatedTrim",(x,7.082,.139),
            (.056,.036,.077),bevel=.006)
    light("FinalCoatRackWash",(-13.66,7.73,3.42),73,(1,.83,.65),.75,4.7,
          target=(-13.34,9.75,2.38),unity=1.30,angle=79)


def ticket_drop(area, box, tube, mesh, authored):
    # The return box is fixed to the window ledge and leaves the hand-over opening clear.
    x,y=11.39,1.61
    box(area,"StudioFinalTicketPlinth","RoomAgedBrass",(x,y,1.151),
        (.365,.296,.036),bevel=.010)
    box(area,"StudioFinalTicketBack","GalleryWalnut",(x,y-.120,1.266),
        (.320,.043,.201),bevel=.010)
    for side in (-1,1):
        box(area,"StudioFinalTicketSide","GalleryWalnut",(x+side*.146,y,1.257),
            (.041,.252,.184),bevel=.010)
    for z in (1.207,1.303):
        box(area,"StudioFinalTicketWindowRail","GalleryWalnut",(x,y+.121,z),
            (.319,.041,.026),bevel=.008)
    for side in (-1,1):
        box(area,"StudioFinalTicketBezel","RoomAgedBrass",(x+side*.138,y+.142,1.255),
            (.018,.016,.071),bevel=.004)
    box(area,"StudioFinalTicketGlass","FinalTicketGlass",(x,y+.132,1.255),
        (.277,.010,.078),bevel=.002)
    box(area,"StudioFinalTicketPlate","RoomAgedBrass",(x,y+.144,1.207),
        (.155,.009,.023),bevel=.003)
    print_piece(area,mesh,authored,"StudioFinalTicketPlaque",(x,y+.149,1.207),
                .123,.019,1,(-1,0,0),(0,0,1),.0014)
    # Two ticket stubs caught below the top slot remain visible through the pane.
    for dx,depth,z in ((-.037,.118,1.250),(.033,.112,1.259)):
        print_piece(area,mesh,authored,"StudioFinalTicketBehindGlass",(x+dx,y+depth,z),
                    .143,.051,0,(-1,0,0),(0,0,1),.0020)
    # Two rolled edges leave a real slot with a dark interior visible below.
    for offset in (-.052,.061):
        box(area,"StudioFinalTicketSlotLip","RoomAgedBrass",(x,y+offset,1.358),
            (.330,.088,.039),bevel=.010)
    for side in (-1,1):
        box(area,"StudioFinalTicketSlotEnds","PatinatedTrim",(x+side*.145,y+.004,1.359),
            (.045,.048,.033),bevel=.008)
    for side in (-1,1):
        for dy in (-.054,.060):
            px=x+side*.131
            tube(area,"StudioFinalTicketFasteners","PatinatedTrim",[(px,y+dy,1.374),
                 (px,y+dy,1.381)],.009,10)
    # Pale paper visible in the recess shows where a ticket feeds in.
    print_piece(area,mesh,authored,"StudioFinalTicketStub",(x+.032,y-.006,1.351),
                .137,.020,0,(1,0,0),(0,1,0),.0020)


def conductor(area, box, tube, lathe, light, level):
    z=level
    # Reuse the podium footprint. Two dark steel cheeks carry the hardwood accessory shelf.
    tube(area,"StudioFinalBatonShelfCarrier","BackstageSteel",
         [(-.158,42.427,z+.944),(.158,42.427,z+.944)],.017,12)
    for side in (-1,1):
        x=side*.145
        tube(area,"StudioFinalBatonShelfStay","BackstageSteel",
             [(x,42.445,z+.944),(x,42.261,z+1.000),(x,42.227,z+1.107)],
             .013,10,frame=(1,0,0))
        box(area,"StudioFinalBatonSaddle","RoomAgedBrass",(x,42.238,z+1.146),
            (.042,.070,.022),bevel=.007)
        tube(area,"StudioFinalBatonFelt","PitFelt",
             [(x-.016,42.227,z+1.156),(x+.016,42.227,z+1.156)],.010,9)
    box(area,"StudioFinalBatonShelf","GalleryWalnut",(0,42.246,z+1.116),
        (.411,.141,.046),bevel=.010)
    tube(area,"StudioFinalConductorBaton","Lime",
         [(-.192,42.228,z+1.166),(.147,42.228,z+1.166)],.0055,10)
    tube(area,"StudioFinalConductorBatonGrip","CloakBrown",
         [(-.199,42.228,z+1.166),(-.127,42.228,z+1.166)],.012,12)
    for x in (-.378,.378):
        box(area,"StudioFinalPodiumHandles","BackstageSteel",(x,41.961,z+.107),
            (.161,.052,.075),bevel=.018)
        tube(area,"StudioFinalPodiumHandleGrip","RoomAgedBrass",
             [(x-.046,41.928,z+.092),(x-.042,41.898,z+.098),
              (x+.042,41.898,z+.098),(x+.046,41.928,z+.092)],.008,8,frame=(0,0,1))
    lathe(area,"StudioFinalPodiumHeelBand","GalleryWalnut",0,42.53,
          [(z+.071,.707),(z+.089,.712),(z+.103,.709)],48,smooth=True)
    light("FinalPitDeskBounce",(-.94,41.55,z+2.14),42,(1,.83,.63),.48,3.55,
          target=(0,42.29,z+1.17),unity=.74,angle=73)


def case_fittings(area, box, tube, point, yaw):
    for x in (-.310,.231):
        box(area,"StudioFinalCaseHinge","RoomAgedBrass",point(x,.122,.160),
            (.103,.021,.072),yaw,.005)
        tube(area,"StudioFinalCaseHingePin","PatinatedTrim",
             [point(x-.049,.137,.173),point(x+.050,.137,.173)],.007,10)
    for x,y in ((-.365,-.087),(-.280,.190),(.265,-.099),(.354,.079)):
        box(area,"StudioFinalCaseFeet","SceneryRubber",point(x,y,.010),
            (.047,.046,.026),yaw,.007)


def washroom(area, box, tube, lathe, east):
    if east:
        for door_y in (1.213,2.806):
            front=door_y-.039
            for z in (.47,1.76):
                box(area,"StudioFinalEastStallHinge","RoomNickel",(20.074,front,z),
                    (.117,.020,.084),bevel=.005)
                lathe(area,"StudioFinalEastStallKnuckle","RoomNickel",20.023,front-.012,
                      [(z-.048,.012),(z+.050,.012)],12)
            box(area,"StudioFinalEastStallLatch","RoomNickel",(20.903,front-.014,1.268),
                (.088,.014,.057),bevel=.006)
        vanity_x,z=17.304,.895
        centers=(.835,1.86)
        wall_x,rear_z=16.607,.953
    else:
        for x in (-19.782,-17.885):
            for z in (.45,1.76):
                box(area,"StudioFinalWestStallHinge","RoomNickel",(x+.040,8.454,z),
                    (.021,.128,.081),bevel=.006)
                lathe(area,"StudioFinalWestStallKnuckle","RoomNickel",x+.046,8.438,
                      [(z-.060,.016),(z+.061,.016)],12)
            box(area,"StudioFinalWestStallLatch","RoomNickel",(x+.037,9.207,1.055),
                (.020,.090,.091),bevel=.007)
        vanity_x,z=-19.674,.846
        centers=(5.99,7.14)
        wall_x,rear_z=-20.400,.900
    for cy in centers:
        # Chair rail terminates against the mirror frame and the vanity gets a joint cover.
        tube(area,"StudioFinalVanityFrontBead","RoomAgedBrass",
             [(vanity_x,cy-.43,z),(vanity_x,cy+.43,z)],.009,10,frame=(0,0,1))
        for dy in (-.31,.31):
            box(area,"StudioFinalVanityWallShoe","RoomNickel",(wall_x,cy+dy,rear_z),
                (.045,.081,.063),bevel=.007)


def gallery(area, box, tube):
    # Recessed strike plates and wardrobe's visible hanging rail fixings.
    for y in (18.641,19.923):
        box(area,"StudioFinalWardrobeRailBracket","RoomAgedBrass",(7.332,y,4.906),
            (.131,.073,.132),bevel=.014)
        tube(area,"StudioFinalWardrobeSocket","PatinatedTrim",[(7.365,y-.045,4.873),
             (7.365,y+.045,4.873)],.020,10,frame=(0,0,1))
    for z in (3.97,4.79):
        box(area,"StudioFinalAnteroomStrike","RoomAgedBrass",(10.248,17.700,z),
            (.082,.027,.138),bevel=.006)
    # Frame rings meet the existing seat-map moulding.
    for x in (9.392,10.506):
        for z in (7.310,8.146):
            tube(area,"StudioFinalPlanFixing","RoomAgedBrass",[(x,14.548,z),(x,14.568,z)],
                 .016,12,frame=(1,0,0))
    for x in (10.393,10.973):
        box(area,"StudioFinalUsherDeskApronJoin","GalleryWalnut",(x,15.037,7.112),
            (.076,.082,.148),bevel=.013)


def courtyard(area, box, tube, lathe):
    for y in (2.792,4.336):
        side=1 if y<3.5 else -1
        for z in (-.16,1.285):
            box(area,"StudioFinalGateHingePlate","ScenicIron",(-28.230,y-side*.051,z),
                (.044,.159,.149),bevel=.010)
            lathe(area,"StudioFinalGateHingeKnuckle","BackstageSteel",-28.263,y,
                  [(z-.085,.025),(z+.082,.026)],12,smooth=True)
            tube(area,"StudioFinalGateAnchor","BackstageSteel",[(-28.279,y-side*.085,z),
                 (-28.207,y-side*.067,z),(-28.242,y+side*.049,z)],.015,9)
    box(area,"StudioFinalGateLatch","BackstageSteel",(-28.260,3.603,.698),
        (.094,.240,.114),bevel=.017)
    tube(area,"StudioFinalGateLatchGrip","PatinatedTrim",
         [(-28.209,3.606,.713),(-28.164,3.609,.711),(-28.167,3.724,.701)],.012,10)
    for y in (2.73,4.324):
        for x,z in ((-23.975,0),(-24.678,-.247),(-25.332,-.48)):
            lathe(area,"StudioFinalCourtRailingCollar","ScenicIron",x,y,
                  [(z-.012,.065),(z+.033,.068),(z+.062,.053)],12,smooth=True)
    # A continuous frame seats the iron grate in the stone paving.
    for i in range(9):
        y=4.598+i*.033
        box(area,"StudioFinalCourtDrain","ScenicIron",(-24.183,y,-.465),
            (.213,.015,.014),bevel=.003)
    for y in (4.576,4.881):
        box(area,"StudioFinalCourtDrainFrame","BackstageSteel",(-24.183,y,-.465),
            (.240,.026,.017),bevel=.004)
    for x in (-24.290,-24.076):
        box(area,"StudioFinalCourtDrainFrame","BackstageSteel",(x,4.7285,-.465),
            (.024,.278,.017),bevel=.003)


def light_profile(lights, lamps):
    # The changes are local and leave the established warm house and cool moon cues intact.
    for fixture in lights:
        name=fixture["name"]
        # Values here multiply the authored realtime intensities.
        scales={"ChandelierCrystal":.80,"ChandelierBowlReflection":.85,
                "CoatCheckWarmWash":.94,"WestExteriorNightFill":.88,
                "CourtyardGateWash":.91,"EastWashroomTilesFill":.91,
                "ConductorLight":.87,"ChapterConductorStandWash":.92}
        if name in scales:
            fixture["intensity"]*=scales[name]
            lamps[name].energy*=scales[name]
