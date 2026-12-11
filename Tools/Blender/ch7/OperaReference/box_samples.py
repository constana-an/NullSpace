"""Interior finishes and seating layouts for the Chapter 7 private boxes."""

import math

from mathutils import Vector

import upper_box_seats

STAIR_BAYS = (1, 20)
GALLERY_STAIR_CENTER = 11.725
GALLERY_STAIR_WIDTH = 1.16

# Local chair offsets run towards the stage and back from the parapet.
# The third coordinate raises just the chair. In the middle pair, the rear
# chair needs a higher eye point to see over the apron guard at the low eye height.
UPPER_LAYOUTS = (
    (.15, ((-.738,.360,0),(-.096,.340,0))),
    (.18, ((-.380,.480,.235),(.150,.343,0))),
    (.15, ((-.505,.373,0),(.177,.367,0))),
)


def upper_layout(front):
    if front.y < 26:
        return UPPER_LAYOUTS[0]
    if front.y < 29:
        return UPPER_LAYOUTS[1]
    return UPPER_LAYOUTS[2]


def upper_platform(area, collision, box, front, outward, z, yaw, width, rise):
    # Leave the threshold at gallery level and step up inside the box.
    depth_start, depth_end = .071, 1.190
    run = depth_end - depth_start
    span = width - .268
    at = front + outward * ((depth_start + depth_end) / 2)
    top = z + rise
    box(area,"StudioBoxSampleUpperPlatform","BoxInteriorWalnut",
        (at.x,at.y,(top+z)/2),(span,run,rise+.002),yaw,.008)
    box(collision,"04_StudioBoxSampleUpperPlatform","Black",
        (at.x,at.y,(top+z)/2),(span,run,rise),yaw)

    carpet = at - outward*.018
    box(area,"StudioBoxSampleUpperCarpet","RunnerVelvet",
        (carpet.x,carpet.y,top+.003),(span-.096,run-.112,.012),yaw,.004)
    nosing = front + outward*(depth_end-.020)
    box(area,"StudioBoxSampleUpperNosing","PatinatedTrim",
        (nosing.x,nosing.y,top+.003),(span-.042,.020,.013),yaw,.004)


def lower_shell(area, box, tube, mesh, join_rings, authored, front, rear, door, d, outward, z, yaw,
                width, stair_entry=False):
    def p(u,v,h):
        return front + d*u + outward*v + Vector((0,0,z+h))

    side = width/2-.143
    start = .175
    end = (rear-front).dot(outward) - .021
    run = end-start
    center = (start+end)/2
    # Finish the inside faces of this box. Shared dividers still frame adjacent bays.
    for sign in (-1,1):
        x = sign*side
        box(area,"StudioBoxSampleLowerLining","Damask",p(x,center,1.556),
            (.046,run,2.054),yaw,.008)
        box(area,"StudioBoxSampleLowerDado","BoxInteriorWalnut",p(x,center,.280),
            (.074,run,.553),yaw,.011)
        for v in (start+.140,center,end-.136):
            box(area,"StudioBoxSampleLowerDadoFrame","GalleryWalnut",p(x-sign*.040,v,.287),
                (.026,.206,.338),yaw,.009)
            box(area,"StudioBoxSampleLowerDadoInset","BoxInteriorWalnut",p(x-sign*.055,v,.287),
                (.022,.163,.282),yaw,.008)
        for h,finish,radius in ((.092,"GalleryWalnut",.019),(.557,"PatinatedTrim",.012),
                                (2.502,"GalleryWalnut",.021)):
            tube(area,"StudioBoxSampleLowerLiningBeads",finish,
                 [p(x-sign*.038,start+.010,h),p(x-sign*.038,end-.004,h)],radius,10,frame=d)
        box(area,"StudioBoxSampleLowerReturn","BoxInteriorWalnut",p(x,.187,1.285),
            (.092,.100,2.57),yaw,.013)

    box(area,"StudioBoxSampleLowerCeiling","BoxInteriorPlaster",p(0,center-.006,2.593),
        (2*side+.051,run+.080,.099),yaw,.013)
    for sign in (-1,1):
        box(area,"StudioBoxSampleLowerCornice","GalleryWalnut",p(sign*(side-.052),center-.003,2.536),
            (.123,run+.073,.072),yaw,.014)
    box(area,"StudioBoxSampleLowerCeilingBeam","GalleryWalnut",p(0,.183,2.547),
        (2*side+.013,.092,.086),yaw,.014)

    # Leave the offset stair-side openings free of fabric.
    if stair_entry:
        return

    curtain(area,mesh,tube,join_rings,authored,door,d,outward,z,-1)
    curtain(area,mesh,tube,join_rings,authored,door,d,outward,z,1)
    rail_left = door - d*.649 - outward*.100 + Vector((0,0,z+2.414))
    rail_right = rail_left + d*1.298
    tube(area,"StudioBoxSampleLowerCurtainRod","PatinatedTrim",[rail_left,rail_right],
         .018,12,frame=outward)
    for sign,finial in ((-1,rail_left),(1,rail_right)):
        tube(area,"StudioBoxSampleLowerCurtainFinials","RoomAgedBrass",
             [finial-d*sign*.012,finial+d*sign*.026],.027,12,frame=outward)


def curtain(area, mesh, tube, join_rings, authored, rear, d, outward, z, sign):
    """A closed loft of the gathered portière with sewn edge and brass tie."""
    bm = mesh(area,"StudioBoxSampleLowerPortieres","BoxSeatVelvet")
    old_faces = set(bm.faces)
    uv = bm.loops.layers.uv.verify()
    authored.add(bm)
    chart = {}
    rings = []

    def cloth(t,u,back):
        gather = math.exp(-((t-.46)/.145)**2)
        width = .244 - .096*gather + .022*t
        side = .632 - width*.75 + .059*gather + (u+.5)*width
        folds = (.025-.014*gather)*math.cos((u+.5)*math.tau*4+.6*t)
        depth = -.131 + folds - .038*math.sin(math.pi*t) - .017*back
        return rear + d*(sign*side) + outward*depth + Vector((0,0,z+.073+2.330*t))

    for i in range(33):
        t=i/32
        ring=[]
        for back in (0,1):
            for j in (range(25) if back==0 else reversed(range(25))):
                u=j/24-.5
                vert=bm.verts.new(cloth(t,u,back))
                chart[vert]=(u+.5+back,t)
                ring.append(vert)
        rings.append(ring)
    join_rings(bm,rings,True)
    for face in bm.faces:
        if face in old_faces:
            continue
        face.smooth=len(face.verts)==4
        cap=len(face.verts)>4
        for loop in face.loops:
            u,t=chart[loop.vert]
            loop[uv].uv=(u*.51,(u>=1)*.035 if cap else t*3.8)

    seam = [cloth(i/32,-.5,0)-outward*.0045 for i in range(33)]
    tube(area,"StudioBoxSampleLowerPortiereWelt","BoxSeatWelt",seam,.006,9,frame=outward)
    tie = [cloth(.457 + .024*math.sin(math.pi*i/16), i/16-.5, 1)-outward*.009
           for i in range(17)]
    tube(area,"StudioBoxSampleLowerPortiereTie","RoomAgedBrass",tie,.0085,10,frame=outward)
    knot = tie[2]
    tube(area,"StudioBoxSampleLowerPortiereTieTail","RoomAgedBrass",
         [knot,knot+d*(sign*.023)-Vector((0,0,.064)),
          knot+d*(sign*.016)-Vector((0,0,.149))],.009,9,frame=outward)


def lower_seats(area, box, tube, lathe, mesh, join_rings, authored, front, tangent, outward, z):
    stageward = tangent if tangent.y > 0 else -tangent
    for slot, depth in ((-.649,.475),(.649,.531)):
        center = front+stageward*slot+outward*depth
        stage = (upper_box_seats.STAGE_TARGET-center).normalized()
        facing = (stage*.79-outward*.21).normalized()
        yaw = upper_box_seats.chair(area,box,tube,lathe,mesh,join_rings,authored,
                                   center,facing,z,"StudioBoxSampleLowerChair",back_welt=False)
        yield center, facing, yaw
