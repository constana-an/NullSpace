"""Visual finish for the playable connections, props and working faces in Chapter 7."""

import math
from mathutils import Vector

import backstage_finish
import scenery_store


def fixed_pin(area, tube, part, at, axis, radius=.013):
    p, n = Vector(at), Vector(axis)
    tube(area, part, "PatinatedTrim", [p-n*.006,p+n*.005],radius,8)


def scenery_reverse(area, box, tube, extrude, width, depth, top):
    def brace_box(*args, **kwargs):
        return extrude(area,*args,**kwargs)

    # The existing painted canvas carries its own linen face. Seat the backing
    # hardware on that face and let the actual textile show between the battens.
    for z in (1.043,3.054,5.123,7.214):
        box(area,"ChapterScenicBattens","ScenicTimber",(0,depth+.121,z),
            (2*width+.141,.131,.109),bevel=.011)
    for x in (-5.94,-3.95,-1.97,0,1.98,3.96,5.93):
        box(area,"ChapterScenicStiles","ScenicTimber",(x,depth+.145,4.14),
            (.108,.129,6.31),bevel=.012)
        for z in (1.043,3.054,5.123,7.214):
            box(area,"ChapterScenicMendingPlates","BackstageSteel",(x,depth+.217,z),
                (.178,.036,.139),bevel=.012)
            for dx,dz in ((-.054,-.039),(.052,.040)):
                fixed_pin(area,tube,"ChapterScenicMendingBolts",(x+dx,depth+.237,z+dz),(0,1,0))
    for side in (-1,1):
        x=side*(width-.032)
        box(area,"ChapterScenicHemTape","ScenicLinen",(x,depth+.053,(top+.91)/2),
            (.112,.038,top-.93),bevel=.007)
        rail_x=side*(width+.079)
        for index in range(11):
            z=1.27+index*.541
            ring=[(x+.020*math.cos(i*math.tau/14),depth+.076,z+.020*math.sin(i*math.tau/14))
                  for i in range(15)]
            tube(area,"ChapterScenicRearEyelets","BackstageSteel",ring,.0048,8,frame=(0,1,0))
            z1=z+.112
            tube(area,"ChapterScenicRearLacing","RigRope",[
                (x,depth+.078,z),(x+side*.035,depth+.121,z-.016),
                (rail_x,depth+.215,z1-.027),(rail_x+side*.029,depth+.200,z1),
                (rail_x+side*.008,depth+.140,z1+.037)],.0075,8,frame=(0,1,0))
            fixed_pin(area,tube,"ChapterScenicLacePegs",(rail_x,depth+.218,z1),(0,1,0),.012)
    for x in (-5.33,-2.18,2.18,5.33):
        start=(x,depth+.339,3.71)
        end=(x,51.171,.969)
        scenery_store.brace(brace_box,"ChapterScenicRakers","BackstageOak",start,end,.112,.100)
        scenery_store.brace(brace_box,"ChapterScenicRakerStays","ScenicTimber",
            (x-.326,depth+.376,2.427),(x,51.112,1.063),.071,.068)
        box(area,"ChapterScenicHingePlates","BackstageSteel",(x,depth+.292,3.703),
            (.168,.067,.265),bevel=.013)
        for dx in (-.058,.057):
            fixed_pin(area,tube,"ChapterScenicHingeBolts",(x+dx,depth+.332,3.760),(0,1,0),.017)
        box(area,"ChapterScenicHingeClevis","ScenicIron",(x,depth+.369,3.723),
            (.157,.090,.114),bevel=.010)
        box(area,"ChapterScenicToeShoes","BackstageSteel",(x,51.135,.906),
            (.353,.295,.084),bevel=.014)
        for dx in (-.133,.132):
            for dy in (-.095,.098):
                fixed_pin(area,tube,"ChapterScenicFootBolts",(x+dx,51.135+dy,.948),(0,0,1),.017)
        box(area,"ChapterScenicChocks","ScenicTimber",(x,51.193,1.000),
            (.173,.144,.102),bevel=.010)


def stage_edges(area, box, tube, apron_depth):
    for i in range(13):
        x=(i-6)*7.7/6
        y=apron_depth(x)+.017
        box(area,"ChapterApronLampRearHoods","BackstageEnamel",(x,y+.073,.681),
            (.316,.060,.141),bevel=.013)
        for dx in (-.131,.131):
            fixed_pin(area,tube,"ChapterApronLampStuds",(x+dx,y+.103,.682),(0,1,0))
    for side in (-1,1):
        for dx in (-.578,.578):
            x=side*9.11+dx
            box(area,"ChapterWingFrameShoes","PatinatedTrim",(x,44.892,.984),
                (.104,.060,.181),bevel=.009)
            for z in (.919,1.03):
                fixed_pin(area,tube,"ChapterWingFrameScrews",(x,44.858,z),(0,-1,0),.010)
        x=side*9.11
        box(area,"ChapterWingFloorThreshold","BackstageOak",(x,45.141,.872),
            (1.048,.441,.024),bevel=.005)
        box(area,"ChapterWingThresholdWearEdge","BackstageSteel",(x,44.968,.888),
            (1.015,.043,.013),bevel=.003)
        for dx in (-.418,0,.418):
            fixed_pin(area,tube,"ChapterWingThresholdPins",(x+dx,44.968,.896),(0,0,1),.008)


def service_door(area, box, tube, extrude, mesh, join_rings, authored_uvs):
    backstage_finish.portal(area,box,tube,extrude,mesh,join_rings,authored_uvs,
        "ChapterRightServiceDoor",9.145,51.793,.994,.423,2.884,1.095,3.37,.34)
    backstage_finish.wall_guard(area,box,tube,"ChapterServiceSouth","y",51.89,1,
        [(-.285,5.505),(5.566,7.948),(10.319,12.10)])
    backstage_finish.wall_guard(area,box,tube,"ChapterServiceNorth","y",55.70,-1,
        [(-.28,4.481),(6.106,8.387),(9.951,12.099)])
    backstage_finish.wall_guard(area,box,tube,"ChapterServiceReturn","x",12.13,-1,[(51.958,55.642)])
    for lo,hi in ((5.58,7.89),(10.39,12.11)):
        mid=(lo+hi)/2
        box(area,"ChapterServiceDado","FlyMask",(mid,51.920,2.284),
            (hi-lo,.095,2.147),bevel=.020)
        for z in (1.782,3.312):
            box(area,"ChapterServiceDadoRails","BackstageOak",(mid,51.965,z),
                (hi-lo+.016,.090,.097),bevel=.012)
        for x in (lo+.067,mid,hi-.067):
            box(area,"ChapterServiceDadoStiles","BackstageOak",(x,51.974,1.470),
                (.061,.075,.554),bevel=.011)


def pit_stand(area, box, tube, x, y, height):
    box(area,"ChapterScoreStandClamp","BackstageSteel",(x,y-.012,height+.682),
        (.082,.073,.078),bevel=.008)
    pin=(x+.044,y-.021,height+.688)
    tube(area,"ChapterScoreStandWingNuts","PatinatedTrim",[
        (pin[0]-.006,pin[1],pin[2]),(pin[0]+.045,pin[1],pin[2])],.017,8)
    box(area,"ChapterScorePageLedge","GalleryWalnut",(x,y-.038,height+.847),
        (.431,.059,.049),bevel=.009)
    for offset in (-.182,.180):
        tube(area,"ChapterScorePageClips","PatinatedTrim",[
            (x+offset,y-.055,height+.847),(x+offset,y-.069,height+.871),
            (x+offset*.88,y-.064,height+.921)],.008,8)
    tube(area,"ChapterScoreLampLeads","BackstageEnamel",[
        (x-.064,y-.048,height+1.241),(x-.069,y-.023,height+1.219),
        (x-.068,y+.018,height+1.194),(x-.063,y+.031,height+1.154),
        (x-.054,y+.030,height+1.102),(x-.029,y+.030,height+1.046),
        (x+.018,y+.036,height+.910),(x+.019,y+.030,height+.742)],.0065,8,frame=(1,0,0))
    for dx,z in ((-.052,1.109),(.018,.971)):
        box(area,"ChapterScoreLampLeadClips","PatinatedTrim",(x+dx,y+.025,height+z),
            (.041,.025,.021),bevel=.004)


def pit_finish(area, box, tube, level, front, half_width, entry_edge):
    pts=[(.645*math.cos(i*math.tau/64),42.53+.645*math.sin(i*math.tau/64),level+.211)
         for i in range(65)]
    tube(area,"ChapterConductorCarpetBead","PatinatedTrim",pts,.011,9)
    for i in range(10):
        a=math.tau*i/10
        x=.708*math.cos(a)
        y=42.53+.708*math.sin(a)
        fixed_pin(area,tube,"ChapterPodiumApronPins",(x,y,level+.096),(math.cos(a),math.sin(a),0))
    half=half_width-.055
    count=math.ceil(2*half/.32)
    for index in range(4,count,6):
        x=-half+2*half*(index+.5)/count
        yy=front-.052
        box(area,"ChapterPitGuardFeet","PatinatedTrim",(x,yy,.036),(.156,.141,.060),bevel=.011)
        for dx in (-.049,.049):
            fixed_pin(area,tube,"ChapterPitGuardAnchors",(x+dx,yy-.039,.071),(0,0,1),.009)
    for y,z in ((37.52,-.125),(38.49,-.794),(39.55,-1.489),(40.95,-1.72)):
        x=entry_edge+.218
        box(area,"ChapterPitEntryLampPlate","PatinatedTrim",(x-.083,y,z+.789),
            (.106,.246,.237),bevel=.019)
        for dy in (-.076,.076):
            fixed_pin(area,tube,"ChapterPitEntryLampScrews",(x-.025,y+dy,z+.795),(1,0,0),.009)


def foyer_newel(area, tube, lathe, x, y):
    lathe(area,"ChapterFoyerNewelCap","LandingMarble",x,y,
        [(1.007,.133),(1.034,.145),(1.065,.139),(1.093,.114),(1.116,.077),(1.123,.035)],24)
    lathe(area,"ChapterFoyerNewelSockets","PatinatedTrim",x,y,
        [(.212,.155),(.229,.150),(.245,.133),(.255,.124)],20)
    for i in range(4):
        a=(i+.5)*math.tau/4
        n=(math.cos(a),math.sin(a),0)
        fixed_pin(area,tube,"ChapterFoyerNewelPins",(x+n[0]*.158,y+n[1]*.158,.224),n,.010)


def gallery_finish(area, box, tube):
    for y in (17.665,19.225):
        for face in (-1,1):
            x=10.248+face*.180
            box(area,"ChapterBoxJambFoot","PatinatedTrim",(x,y,3.329),
                (.045,.121,.233),bevel=.012)
            for z in (3.263,3.402):
                fixed_pin(area,tube,"ChapterBoxJambScrews",(x+face*.025,y,z),(face,0,0),.011)
    for x in (10.126,10.438):
        box(area,"ChapterBoxThresholdStrip","PatinatedTrim",(x,18.445,3.239),
            (.054,1.487,.018),bevel=.005)
        for y in (17.775,18.445,19.115):
            fixed_pin(area,tube,"ChapterBoxThresholdPins",(x,y,3.251),(0,0,1),.009)
    for x in (9.39,10.51):
        for z in (7.365,8.100):
            box(area,"ChapterUsherPlanClips","PatinatedTrim",(x,14.582,z),
                (.099,.058,.103),bevel=.010)
            fixed_pin(area,tube,"ChapterUsherPlanScrews",(x,14.615,z),(0,1,0),.014)
    for y in (18.896,19.652):
        for dy in (-.090,.090):
            box(area,"ChapterWardrobePullEscutcheons","PatinatedTrim",(7.708,y+dy,3.565),
                (.029,.076,.083),bevel=.011)


def cloakroom_finish(area, box, tube):
    for x in (-15.14,-14.29,-13.44,-12.59,-11.74):
        box(area,"ChapterCloakCounterKick","GalleryWalnut",(x,7.098,.138),
            (.821,.061,.172),bevel=.010)
        for dx in (-.334,.334):
            box(area,"ChapterCloakCounterBrackets","CarvedOak",(x+dx,7.060,.928),
                (.105,.143,.145),bevel=.022)
    for x in (-15.20,-14.29,-13.38,-12.47,-11.56):
        for dx in (-.391,.391):
            box(area,"ChapterCloakRailSockets","PatinatedTrim",(x+dx,9.974,1.968),
                (.063,.074,.096),bevel=.012)
            fixed_pin(area,tube,"ChapterCloakRailScrews",(x+dx,9.933,1.968),(0,-1,0),.011)


def washroom_finish(west, east, box, tube):
    for x in (-19.782,-17.885):
        for z in (.386,1.924):
            box(west,"ChapterWestCubicleHingeLeaves","PatinatedTrim",(x+.042,8.487,z),
                (.028,.100,.122),bevel=.010)
            tube(west,"ChapterWestCubicleKnuckles","Brass",[(x+.041,8.425,z-.069),
                (x+.041,8.425,z+.069)],.018,10)
        box(west,"ChapterWestCubicleDoorShoe","PatinatedTrim",(x-.039,8.915,.137),
            (.031,.842,.094),bevel=.011)
    for y in (1.213,2.806):
        for z in (.347,1.905):
            box(east,"ChapterEastCubicleHingeLeaves","PatinatedTrim",(20.047,y-.046,z),
                (.143,.028,.113),bevel=.008)
            tube(east,"ChapterEastCubicleKnuckles","Brass",[(20.010,y-.046,z-.066),
                (20.010,y-.046,z+.066)],.018,10)
        box(east,"ChapterEastCubicleDoorShoe","PatinatedTrim",(20.505,y-.041,.119),
            (.899,.031,.105),bevel=.011)


def buffet_finish(area, box, tube):
    for x in (17.16,19.35,21.52):
        box(area,"ChapterBuffetRailPlates","PatinatedTrim",(x,9.153,.244),
            (.134,.050,.176),bevel=.012)
        for z in (.185,.306):
            fixed_pin(area,tube,"ChapterBuffetRailScrews",(x,9.12,z),(0,-1,0))
    box(area,"ChapterBuffetTray","GalleryWalnut",(19.62,9.356,1.185),
        (.591,.329,.063),bevel=.017)
    for x in (19.355,19.885):
        tube(area,"ChapterBuffetTrayHandles","PatinatedTrim",[(x,9.239,1.214),
            (x,9.265,1.265),(x,9.445,1.265),(x,9.471,1.214)],.014,8)


def side_exit_finish(area, box, tube, lathe, court_near, court_level):
    for y in (2.73,4.324):
        for x,z in ((court_near+.087,0),(court_near-.616,-.247),(court_near-1.27,court_level)):
            lathe(area,"ChapterSideRailFlanges","BackstageSteel",x,y,
                [(z-.010,.091),(z+.034,.089),(z+.049,.064)],18)
            for dy in (-.061,.061):
                fixed_pin(area,tube,"ChapterSideRailBolts",(x,y+dy,z+.035),(0,0,1),.013)
    box(area,"ChapterSideExitThresholdStone","ExteriorStone",(-20.815,3.531,.017),
        (.470,1.736,.045),bevel=.009)
    for y in (2.718,4.344):
        box(area,"ChapterSideExitSillStops","PatinatedTrim",(-20.851,y,.060),
            (.207,.089,.062),bevel=.009)
