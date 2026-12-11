"""Readable seat numbers for the existing stalls and dress-circle layouts."""

import math

import numpy as np
from mathutils import Vector

FINISH = "OpenSeatNumbers"
MATERIAL = ("F5E4C9", 0, .61, "OpenSeatNumbers", 0)

# Engraved monoline glyphs drawn in a 12 by 22 unit field.
GLYPHS = {
    "A": (((0,0),(5.8,22),(12,0)),((2.4,8),(9.8,8))),
    "B": (((0,0),(0,22),(7,22),(11,19),(11,15),(7,11),(0,11)),
          ((7,11),(12,8),(12,4),(8,0),(0,0))),
    "C": (((12,19),(9,22),(3,22),(0,18),(0,4),(3,0),(9,0),(12,3)),),
    "D": (((0,0),(0,22),(6,22),(11,18),(12,12),(11,5),(6,0),(0,0)),),
    "E": (((12,22),(0,22),(0,0),(12,0)),((0,11),(9,11))),
    "F": (((0,0),(0,22),(12,22)),((0,11),(9,11))),
    "G": (((12,19),(9,22),(3,22),(0,18),(0,4),(3,0),(9,0),(12,4),(12,10),(7,10)),),
    "H": (((0,0),(0,22)),((12,0),(12,22)),((0,11),(12,11))),
    "I": (((1,22),(11,22)),((6,22),(6,0)),((1,0),(11,0))),
    "J": (((1,22),(11,22),(11,3),(8,0),(4,0),(1,3),(1,6)),),
    "K": (((0,0),(0,22)),((12,22),(0,10),(12,0))),
    "L": (((0,22),(0,0),(12,0)),),
    "M": (((0,0),(0,22),(6,10),(12,22),(12,0)),),
    "0": (((3,0),(0,4),(0,18),(3,22),(9,22),(12,18),(12,4),(9,0),(3,0)),),
    "1": (((2,16),(7,22),(7,0)),((2,0),(12,0))),
    "2": (((0,18),(3,22),(9,22),(12,18),(12,14),(0,3),(0,0),(12,0)),),
    "3": (((0,19),(3,22),(9,22),(12,19),(12,15),(8,11),(5,11)),
          ((8,11),(12,8),(12,3),(9,0),(3,0),(0,3))),
    "4": (((9,0),(9,22),(0,7),(12,7)),),
    "5": (((12,22),(1,22),(0,12),(8,12),(12,8),(12,4),(8,0),(3,0),(0,3)),),
    "6": (((12,19),(9,22),(4,22),(0,17),(0,4),(3,0),(9,0),(12,4),(12,8),
           (9,12),(3,12),(0,9)),),
    "7": (((0,22),(12,22),(4,0)),),
    "8": (((3,11),(0,15),(0,19),(3,22),(9,22),(12,19),(12,15),(9,11),
           (3,11),(0,8),(0,3),(3,0),(9,0),(12,3),(12,8),(9,11)),),
    "9": (((12,13),(9,10),(3,10),(0,14),(0,18),(3,22),(9,22),(12,18),
           (12,5),(8,0),(3,0),(0,3)),),
}


def labels():
    stalls = [f"{chr(65+row)}{i+1:02}" for row in range(13) for i in range(16)]
    circle = [f"{chr(65+row)}{i+1:02}" for row in range(4) for i in range(12)]
    return stalls+circle


def maps(write):
    width,height = 128,64
    atlas = np.empty((height*16,width*16,3))
    rng = np.random.default_rng(191)
    y,x = np.mgrid[:height,:width]
    edge = np.minimum.reduce([x,width-1-x,y,height-1-y])
    for i,number in enumerate(labels()):
        r,c = divmod(i,16)
        brushed = .005*np.cos(y*.91)+rng.normal(0,.008,(height,width))
        tone = .033*np.sin(math.tau*x/width+.29*i)-.071*np.exp(-edge/6)
        tile = np.array((.750,.575,.328))+(tone+brushed)[...,None]
        relief = .068*np.exp(-((edge-7)/1.2)**2)-.052*np.exp(-((edge-5)/1.1)**2)
        tile += relief[...,None]
        ink = np.full((height,width),np.inf)
        for letter,glyph in enumerate(number):
            px = x-34-letter*22
            py = y-19
            for stroke in GLYPHS[glyph]:
                for (ax,ay),(bx,by) in zip(stroke,stroke[1:]):
                    dx,dy = bx-ax,by-ay
                    t = np.clip(((px-ax)*dx+(py-ay)*dy)/(dx*dx+dy*dy),0,1)
                    d = np.hypot(px-ax-t*dx,py-ay-t*dy)
                    ink = np.minimum(ink,d)
        amount = np.clip(2.12-ink,0,1)[...,None]
        tile += amount*(np.array((.178,.092,.043))-tile)
        atlas[r*height:(r+1)*height,c*width:(c+1)*width] = tile
    write(FINISH,atlas)


def number_index(stalls, row, side, seat):
    count = 8 if stalls else 6
    offset = 0 if stalls else 208
    row_number = 12-row if stalls else 3-row
    column = count-1-seat if side<0 else count+seat
    return offset+row_number*count*2+column


def plaque(area, mesh, authored, center, yaw, stalls, row, side, seat):
    """Place the enamel face on the existing module's brass backplate."""
    bm=mesh(area,"StudioOpenSeatNumbers",FINISH)
    uv=bm.loops.layers.uv.verify()
    authored.add(bm)
    angle=yaw+math.pi
    back=Vector((-math.sin(angle),math.cos(angle),0))
    across=Vector((-math.cos(angle),-math.sin(angle),0))
    vertical=Vector((0,0,1))
    place=Vector(center)+back*.3633+vertical*.908
    outline=((-1,-.73),(-.87,-1),(.87,-1),(1,-.73),
             (1,.73),(.87,1),(-.87,1),(-1,.73))
    rings=[[bm.verts.new(place+across*(x*.057)+vertical*(z*.022)-back*depth)
            for x,z in outline] for depth in (0,.0025)]
    v,c=divmod(number_index(stalls,row,side,seat),16)
    def face(verts,coords):
        poly=bm.faces.new(verts)
        for loop in poly.loops:
            u,z=coords[loop.vert]
            loop[uv].uv=((c+u)/16,(v+z)/16)
    for ring in rings:
        face(ring,{vert:(.5+.478*x,.5+.469*z) for vert,(x,z) in zip(ring,outline)})
    for i in range(len(outline)):
        j=(i+1)%len(outline)
        verts=(rings[0][i],rings[0][j],rings[1][j],rings[1][i])
        face(verts,dict(zip(verts,((.04,.04),(.18,.04),(.18,.055),(.04,.055)))))
