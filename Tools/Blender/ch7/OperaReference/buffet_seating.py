"""Fixed banquette, wall trim and practical lighting for the interval buffet."""

import math

import numpy as np
from mathutils import Vector

from box_interior import rounded_rectangle


FINISHES = {
    "BuffetSeatVelvet": ("EED9D9", 0, .76, "BuffetSeatVelvet", 0),
    "BuffetSeatWelt": ("813F48", 0, .64, "", 0),
    "BuffetWallOpal": ("F2D6A5", 0, .48, "", .50),
}
NORMAL_STRENGTH = {"BuffetSeatVelvet": .22}
WALNUT = "TicketCabinetWalnut"


def maps(write):
    size = 1024
    v,u = np.mgrid[:size,:size]/size
    rng = np.random.default_rng(198)
    frequency = np.fft.fftfreq(size)
    across,along = frequency[None,:],frequency[:,None]
    texture = np.fft.fft2(rng.standard_normal((size,size)))

    def pile(width, length):
        field = np.fft.ifft2(texture*np.exp(-(across*width)**2-(along*length)**2)).real
        return np.tanh(field/field.std()*.63)

    nap = .70*pile(28,54)+.30*pile(10,17)
    twill = np.sin(math.tau*(109*u+113*v))*np.sin(math.tau*(106*u-112*v))
    fibres = rng.normal(0,.007,(size,size))
    color = np.array((.523,.142,.182)) + (.016*nap+.0043*twill+fibres)[...,None]
    relief = .030*twill+.022*nap+.065*fibres
    du = (np.roll(relief,-1,1)-np.roll(relief,1,1))*.5
    dv = (np.roll(relief,-1,0)-np.roll(relief,1,0))*.5
    normal = np.dstack((-du,-dv,np.ones_like(u)))
    write("BuffetSeatVelvet",color)
    write("BuffetSeatVelvet_N",normal/np.linalg.norm(normal,axis=2,keepdims=True)*.5+.5)
    write("BuffetSeatVelvet_Mask",np.dstack((np.zeros_like(u),np.ones_like(u),
          np.zeros_like(u),.267+.049*nap-.018*twill)))


SEAT_PROFILE = (
    (.444,.408,.280,.073),(.453,.442,.315,.083),(.472,.459,.337,.096),
    (.504,.465,.350,.100),(.538,.463,.349,.106),(.563,.452,.337,.106),
    (.583,.424,.306,.106),(.594,.389,.267,.107),(.598,.335,.227,.104),
    (.599,.261,.175,.085),(.599,.177,.108,.061),(.598,.087,.050,.030),
)
BACK_PROFILE = (
    (.008,.407,.266,.058),(.022,.446,.304,.078),(.043,.459,.310,.084),
    (.062,.461,.308,.092),(.082,.451,.294,.088),(.094,.430,.263,.087),
    (.105,.383,.229,.085),(.110,.311,.182,.075),(.112,.225,.135,.056),
    (.113,.141,.071,.042),(.113,.072,.029,.019),
)


def upholstery(area, tube, mesh, join_rings, authored, part, profile, seam_rows, warp, variation):
    bm = mesh(area,part,"BuffetSeatVelvet")
    before = set(bm.faces)
    uv = bm.loops.layers.uv.verify()
    authored.add(bm)
    rings = []
    chart = {}
    for row,(height,width,depth,corner) in enumerate(profile):
        ring = []
        for u,v in rounded_rectangle(width,depth,corner):
            vert = bm.verts.new(warp(u,v,height))
            chart[vert] = (row,u,v)
            ring.append(vert)
        rings.append(ring)
    join_rings(bm,rings,True)

    # Spread the UVs down the visible sides of each pad without cutting the face of the pile.
    skirt = [0]*len(profile)
    for row in range(seam_rows[0],-1,-1):
        current,next_ring = profile[row],profile[row+1]
        skirt[row] = skirt[row+1]+max(0,math.dist(current[:3],next_ring[:3])-(current[1]-next_ring[1]))
    for face in bm.faces:
        if face in before:
            continue
        cap = len(face.verts)==len(rings[0])
        face.smooth = not cap or chart[face.verts[0]][0]>0
        for loop in face.loops:
            row,u,v = chart[loop.vert]
            du = u/profile[row][1]*skirt[row] if not cap else 0
            dv = v/profile[row][2]*skirt[row] if not cap else 0
            loop[uv].uv = ((u+du+.58)*1.62+variation*.31,(v+dv+.48)*1.62+variation*.17)

    for row in seam_rows:
        height,width,depth,corner = profile[row]
        points = [warp(u,v,height) for u,v in
                  rounded_rectangle(width+.0018,depth+.0018,corner+.0018)]
        radius = .0057 if part.endswith("Seat") else .0048
        tube(area,part+"Welt","BuffetSeatWelt",points+points[:1],radius,10)


def timber(area, box, mesh, authored, part, center, size, bevel, upright=False):
    bm = mesh(area,part,WALNUT)
    previous = set(bm.faces)
    box(area,part,WALNUT,center,size,bevel=bevel)
    uv = bm.loops.layers.uv.verify()
    authored.add(bm)
    for face in bm.faces:
        if face in previous:
            continue
        face.normal_update()
        major = max(range(3),key=lambda axis: abs(face.normal[axis]))
        for loop in face.loops:
            x,y,z = loop.vert.co
            if major==1:
                coords = (x*1.98,z*1.17)
            elif major==2:
                coords = (x*1.98,y*.74)
            elif upright:
                coords = (y*1.69,z*.70)
            else:
                coords = (z*1.98,y*.74)
            loop[uv].uv = coords


def base(area, box, tube, mesh, authored, middle, stations):
    def board(part, center, size, bevel, upright=False):
        timber(area,box,mesh,authored,"StudioBuffetBench"+part,center,size,bevel,upright)

    # The new joinery stays within the previous seat overhang and collision envelope.
    board("Carcass",(22.077,middle,.251),(.627,2.815,.378),.017)
    board("Crown",(22.038,middle,.437),(.665,2.831,.052),.014)
    board("Plinth",(22.071,middle,.061),(.646,2.833,.115),.010)
    board("ToeLip",(22.061,middle,.107),(.658,2.827,.034),.007)
    for y in stations:
        board("FrontPanels",(21.745,y,.252),(.030,.847,.217),.012)
        board("PanelInsets",(21.729,y,.252),(.012,.774,.164),.004)
        tube(area,"StudioBuffetBenchPanelBeads",WALNUT,
             [(21.729,y-.393,.329),(21.722,y-.393,.181),(21.722,y+.393,.181),
              (21.729,y+.393,.329)],.0052,8,frame=(1,0,0))
    for offset in (-1.391,-.466,.466,1.391):
        board("FrontStiles",(21.748,middle+offset,.248),(.033,.045,.291),.006,
              upright=True)
    for side in (-1,1):
        y = middle+side*1.399
        board("EndPanels",(22.036,y,.239),(.610,.040,.328),.009,upright=True)
        board("EndPanelInsets",(22.036,y+side*.023,.250),(.500,.017,.225),.005,
              upright=True)


def wall_trim(area, box, tube, mesh, authored, middle):
    def board(part, center, size, bevel, upright=False):
        timber(area,box,mesh,authored,"StudioBuffetWall"+part,center,size,bevel,upright)

    # Continuous skirting passes behind the bench, with short visible returns at both ends.
    start,end = 5.411,8.763
    center = (start+end)/2
    span = end-start
    floor_start,floor_end = 5.306,9.135
    floor_center = (floor_start+floor_end)/2
    floor_span = floor_end-floor_start
    board("Skirting",(22.318,floor_center,.081),(.044,floor_span,.154),.009)
    board("SkirtingBead",(22.306,floor_center,.158),(.039,floor_span-.027,.027),.005)
    board("DadoBacking",(22.328,center,.670),(.029,span-.035,.989),.006)
    for side in (-1,1):
        y = start+.026 if side<0 else end-.026
        board("DadoEnds",(22.307,y,.677),(.048,.066,1.024),.007,upright=True)
        at_floor = floor_start+.018 if side<0 else floor_end-.018
        board("SkirtingReturns",(22.302,at_floor,.083),(.053,.043,.151),.008,upright=True)
    board("DadoCap",(22.306,center,1.186),(.061,span,.065),.008)
    tube(area,"StudioBuffetWallCapBead",WALNUT,
         [(22.270,start+.036,1.193),(22.270,end-.036,1.193)],.0074,10,frame=(1,0,0))
    for y in (middle-.925,middle+.925):
        board("DadoStiles",(22.304,y,.668),(.038,.041,.983),.006,upright=True)


def wall_lamps(area, box, tube, lathe, light):
    for y in (5.980,8.168):
        box(area,"StudioBuffetWallLampPlate","RoomAgedBrass",(22.308,y,1.857),
            (.053,.125,.226),bevel=.021)
        tube(area,"StudioBuffetWallLampBracket","RoomAgedBrass",
             [(22.287,y,1.814),(22.216,y,1.794),(22.167,y,1.810),
              (22.137,y,1.858),(22.137,y,1.894)],.013,12,frame=(0,1,0))
        lathe(area,"StudioBuffetWallLampCollar","RoomAgedBrass",22.137,y,
              [(1.869,.024),(1.881,.044),(1.893,.049),(1.906,.042)],20,smooth=True)
        lathe(area,"StudioBuffetWallLampGlass","BuffetWallOpal",22.137,y,
              [(1.899,.045),(1.913,.053),(1.968,.059),(2.023,.055),
               (2.052,.041),(2.060,.035)],24,smooth=True)
        lathe(area,"StudioBuffetWallLampRim","RoomAgedBrass",22.137,y,
              [(2.056,.037),(2.060,.039),(2.065,.037)],20,smooth=True)
        light("BuffetBenchSeatRake",(22.027,y,1.956),25,(1,.895,.768),.21,2.04,
              unity=.30)
    light("BuffetBenchWallWash",(20.694,7.153,1.980),46,(1,.919,.811),.69,2.88,
          target=(21.897,7.02,.367),unity=1.17,angle=88)


def build(area, box, tube, lathe, light, mesh, join_rings, authored):
    middle = 7.030
    stations = (middle-.950,middle,middle+.950)
    base(area,box,tube,mesh,authored,middle,stations)
    wall_trim(area,box,tube,mesh,authored,middle)
    for index,y in enumerate(stations):
        compression = (-.071,.045,-.016)[index]

        def seat(u,v,height):
            crown = max(0,(height-.496)/.103)
            pressed = math.exp(-((u-compression)/.195)**2-((v-.052)/.182)**2)
            crease = .0028*math.sin(22*u+4*v)*math.exp(-((v+.253)/.085)**2)
            return (22.032+v,y+u,height-.024*crown*pressed+crease*crown)

        def back(u,v,height):
            crown = max(0,(height-.068)/.045)
            pressed = math.exp(-((u-compression*.60)/.224)**2-((v+.056)/.212)**2)
            rake = v*.091
            return (22.291+rake-height+.012*crown*pressed,y+u,.865+v)

        upholstery(area,tube,mesh,join_rings,authored,"StudioBuffetUpholsterySeat",
                   SEAT_PROFILE,(2,4),seat,index)
        upholstery(area,tube,mesh,join_rings,authored,"StudioBuffetUpholsteryBack",
                   BACK_PROFILE,(3,),back,index)
    wall_lamps(area,box,tube,lathe,light)
