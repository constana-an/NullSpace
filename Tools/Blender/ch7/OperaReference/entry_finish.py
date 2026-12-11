"""Vestibule joinery and the finish below the rear dress-circle deck, in metres."""

import math


COFFER_FINISH = {
    "StallsCofferField": ("8D7156", 0, .70, "Plaster", 0),
    "StallsCofferTrim": ("8D6849", 0, .82, "Wood", .028),
}


def street_vestibule(area, box, solid, tube, extrude, vertical_arch, light):
    spring = 2.48
    # Continue the original stone opening through the wall to a recessed door.
    vertical_arch(area,"StreetVestibuleReveal","StairStone",(0,-.579),(1,0),
                  2.080,.993,.006,spring,.139,1.308,40)
    inner = [(2.080*math.cos(t*math.pi/40),.235,
              spring+.993*math.sin(t*math.pi/40)) for t in range(40,-1,-1)]
    corners = [(-2.24,.235,spring),*inner,(2.24,.235,spring),
               (2.24,.235,3.59),(-2.24,.235,3.59)]
    extrude(area,"StreetVestibuleSpandrel","Plaster",corners,(0,.028,0),True)

    door_y = -1.367
    # Collision sits behind the glass rather than across the original arch.
    solid(area,"StreetVestibuleDoorBase","GalleryWalnut",(0,door_y,.093),(4.18,.106,.171))
    glass = [(-2.067,door_y-.03,.178),*[(2.067*math.cos(i*math.pi/40),door_y-.03,
               spring+.973*math.sin(i*math.pi/40)) for i in range(40,-1,-1)],(2.067,door_y-.03,.178)]
    extrude(area,"StreetVestibuleGlazing","StreetDarkGlass",glass,(0,.035,0),True)
    solid(area,"StreetVestibuleClosedDoors","GalleryWalnut",(0,door_y-.085,1.274),(4.21,.122,2.369))
    # Below the fanlight, two door leaves sit between two narrower sidelights.
    # Keep the solid collision behind the single glazed plane. The front is built
    # from separate rails, stiles and raised panels so it reads in interior light.
    for x in (-2.038,-1.187,-.035,.035,1.187,2.038):
        box(area,"StreetVestibuleStiles","GalleryWalnut",(x,door_y+.017,1.315),
            (.087,.109,2.349),bevel=.012)
    for x in (-1.621,-.609,.609,1.621):
        width = .785 if abs(x)>1.2 else 1.098
        box(area,"StreetVestibuleRaisedPanels","GalleryWalnut",(x,door_y+.021,.560),
            (width,.114,.752),bevel=.027)
        box(area,"StreetVestibulePanelBevels","BackstageOak",(x,door_y+.087,.560),
            (width-.142,.043,.625),bevel=.023)
        tube(area,"StreetVestibulePanelBeads","PatinatedTrim",[
            (x-width*.38,door_y+.117,.303),(x+width*.38,door_y+.117,.303),
            (x+width*.38,door_y+.117,.817),(x-width*.38,door_y+.117,.817),
            (x-width*.38,door_y+.117,.303),
        ],.009,6)
        box(area,"StreetVestibuleMidRails","GalleryWalnut",(x,door_y+.028,1.017),
            (width,.102,.093),bevel=.013)
        for offset in (-.245,0,.245):
            tube(area,"StreetVestibuleMullions","PatinatedTrim",
                [(x+offset,door_y+.054,1.071),(x+offset,door_y+.054,2.423)],.019,8)
    for x in (-.154,.154):
        box(area,"StreetVestibuleLockPlates","PatinatedTrim",(x,door_y+.096,1.133),
            (.079,.026,.229),bevel=.009)
        tube(area,"StreetVestibulePulls","Brass",
            [(x,door_y+.111,1.063),(x,door_y+.163,1.094),
             (x,door_y+.163,1.174),(x,door_y+.111,1.208)],.020,10)
    box(area,"StreetVestibuleTransom","GalleryWalnut",(0,door_y+.017,spring),
        (4.195,.123,.130),bevel=.015)
    vertical_arch(area,"StreetVestibuleFanlightFrame","GalleryWalnut",(0,door_y+.008),(1,0),
                  2.033,.947,spring,spring,.086,.117,38,False)
    for i in range(1,8):
        a=i*math.pi/8
        tube(area,"StreetVestibuleFanlightMullions","PatinatedTrim",
            [(0,door_y+.052,spring+.064),
             (2.036*math.cos(a),door_y+.052,spring+.939*math.sin(a))],.016,8)
    box(area,"StreetVestibuleSill","StairStone",(0,-.362,.014),(4.16,.815,.033),bevel=.009)
    for x in (-1.42,1.42):
        light("StreetVestibuleStoneLeft" if x<0 else "StreetVestibuleStoneRight",
              (x,.47,2.83),84,(1,.80,.60),.64,4.8,
              target=(x*.94,-.77,1.67),unity=1.9,angle=83)
    light("StreetVestibuleGlazing",(.22,-.607,2.183),59,(.65,.79,1),.52,3.6,
          target=(0,-1.39,2.45),unity=.54,angle=108)


def stalls_coffers(area, lip, box, tube, extrude, light):
    # The finish sits below the fixed deck and above the bottom of the
    # existing ribs. Its rounded boundary is sampled from the existing lip.
    rear = sorted((float(p[0]),float(p[1])) for p in lip if abs(p[0])<8.15)

    def edge(x):
        for (a,ya),(b,yb) in zip(rear,rear[1:]):
            if a<=x<=b:
                return ya+(yb-ya)*(x-a)/(b-a)
        raise ValueError(f"Missing soffit edge at {x}")

    for side in (-1,1):
        a,b=sorted((side*6.5,side*7.65))
        wing = ((a,14.325,2.859),(b,14.325,2.859),
                (b,edge(b)-.095,2.859),(a,edge(a)-.095,2.859))
        extrude(area,"StallsCofferLining","StallsCofferField",wing,(0,0,.032))
    for i in range(10):
        left = -6.5+i*1.3
        right = left+1.3
        x = (left+right)/2
        stop_left,stop_right = edge(left)-.095,edge(right)-.095
        panel = ((left,14.325,2.859),(right,14.325,2.859),
                 (right,stop_right,2.859),(left,stop_left,2.859))
        extrude(area,"StallsCofferLining","StallsCofferField",panel,(0,0,.032))
        # Shallow, dark trim around each field picks up the lamp light without
        # lowering the clear headroom below the existing beams.
        for near,far_left,far_right in ((14.49,16.43,16.43),(16.43,18.02,18.02),
                                        (18.02,stop_left,stop_right)):
            lo,hi,y0 = left+.117,right-.117,near+.134
            if min(far_left,far_right)-y0<.42:
                continue
            corners = [(lo,y0,2.839),(hi,y0,2.839),
                       (hi,far_right-.125,2.839),(lo,far_left-.125,2.839)]
            tube(area,"StallsCofferRecessBorders","StallsCofferTrim",
                 corners+[corners[0]],.022,8)
        box(area,"StallsCofferCrossBeads","StallsCofferTrim",(x,18.02,2.803),
            (1.223,.084,.125),bevel=.011)

    for side in (-1,1):
        for k,y in enumerate((15.38,17.58)):
            light(f"StallsCofferWash{'Left' if side<0 else 'Right'}{k+1}",
                  (side*3.12,y,2.27),79,(1,.82,.66),.82,4.35,
                  target=(side*1.29,y+.53,2.854),unity=1.28,angle=98)
    for name,x,y,target_y in (("Front",.92,15.84,17.60),("Inner",-.81,17.08,18.64)):
        light("StallsCofferWash"+name,(x,y,2.30),63,(1,.83,.65),.77,3.8,
              target=(0,target_y,2.788),unity=1.08,angle=88)
