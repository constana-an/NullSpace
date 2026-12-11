"""Compact upholstered opera chairs aimed at the playing area."""

import math

from mathutils import Vector

from box_interior import rounded_rectangle

STAGE_TARGET = Vector((0,44.25,0))


def seats(area, box, tube, lathe, mesh, join_rings, authored, center, tangent, outward, z, positions):
    stageward=tangent if tangent.y>0 else -tangent
    for slot,depth,lift in positions:
        location=center+stageward*slot+outward*depth
        facing=(STAGE_TARGET-Vector((location.x,location.y,0))).normalized()
        prefix = "StudioBoxSightlineChair" if lift else "StudioBoxUpper"
        yaw = chair(area,box,tube,lathe,mesh,join_rings,authored,location,facing,z,prefix,lift=lift)
        yield location,facing,yaw,lift


def chair(area, box, tube, lathe, mesh, join_rings, authored, chair, facing, z,
          prefix="StudioBoxUpper", back_welt=True, lift=0):
    right=Vector((facing.y,-facing.x,0))
    yaw=math.atan2(right.y,right.x)

    def p(u,v,h):
        return chair+right*(u*.89)+facing*(v*.93)+Vector((0,0,z+h+lift))

    def timber(part, u, v, h, sizes, bevel):
        width,depth,height=sizes
        box(area,part,"BoxInteriorWalnut",p(u,v,h),(width*.89,depth*.93,height),yaw,bevel)

    def sewn_shell(part, profile, back=False):
        bm=mesh(area,part,"BoxSeatVelvet")
        uv=bm.loops.layers.uv.verify()
        authored.add(bm)
        old_faces=set(bm.faces)
        local={}
        rings=[]
        for at,w,h,rad in profile:
            ring=[]
            for u,v in rounded_rectangle(w,h,rad,5):
                if back:
                    longitudinal=at-.228*v
                    point=p(u,longitudinal,.700+v)
                else:
                    depression=.012*math.exp(-((u/.14)**2)-((v/.128)**2))
                    point=p(u,v,at-depression*max(0,(at-.425)/.074))
                vert=bm.verts.new(point)
                local[vert]=(u,v,at)
                ring.append(vert)
            rings.append(ring)
        join_rings(bm,rings,True)
        for face in bm.faces:
            if face in old_faces:
                continue
            face.smooth=True
            for loop in face.loops:
                u,v,at=local[loop.vert]
                loop[uv].uv=(.51+u*1.71,.49+v*1.71+at*.075)

    timber(prefix+"SeatJoinery",0,0,.377,(.455,.442,.079),.016)
    sewn_shell(prefix+"SeatPad",(
        (.399,.208,.203,.051),(.424,.218,.213,.057),(.454,.221,.215,.066),
        (.488,.207,.203,.070),(.509,.168,.159,.063),
    ))
    sewn_shell(prefix+"BackPad",(
        (-.247,.195,.214,.067),(-.226,.209,.228,.071),
        (-.195,.211,.232,.074),(-.153,.196,.213,.075),(-.138,.177,.183,.068),
    ),True)
    # The fitted frame follows the taller back. The front face remains soft.
    outline=rounded_rectangle(.213,.233,.073,8)
    tube(area,prefix+"BackWood","BoxInteriorWalnut",
         [p(u,-.229-.228*h,.700+h) for u,h in (*outline,outline[0])],
         .016,8,frame=facing)
    if back_welt:
        seam=rounded_rectangle(.196,.209,.073,8)
        tube(area,prefix+"BackWelt","BoxSeatWelt",
             [p(u,-.146-.228*h,.700+h) for u,h in (*seam,seam[0])],
             .005,7,frame=facing)
    line=rounded_rectangle(.219,.213,.063,8)
    tube(area,prefix+"SeatWelt","BoxSeatWelt",
         [p(u,v,.442) for u,v in (*line,line[0])],.0055,7)
    for side in (-1,1):
        for v in (-.168,.172):
            x=p(side*.176,v,0)
            lathe(area,prefix+"Legs","BoxInteriorWalnut",x.x,x.y,
                  [(z+.007,.024),(z+.046,.029),(z+.131+lift*.40,.023),
                   (z+.254+lift*.79,.029),(z+.332+lift,.036),(z+.366+lift,.036)],12,smooth=True)
            lathe(area,prefix+"Shoe","RoomAgedBrass",x.x,x.y,
                  [(z+.004,.023),(z+.019,.029),(z+.033,.027),(z+.050,.024)],
                  12,smooth=True)
        for v,h in ((-.174,.715),(.150,.579)):
            tube(area,prefix+"ArmStays","BoxInteriorWalnut",
                 [p(side*.196,v,.358),p(side*.218,v-.014,.469),
                  p(side*.232,v-.020,h)],.025,10,frame=right)
        tube(area,prefix+"Armrest","BoxInteriorWalnut",
             [p(side*.230,-.188,.702),p(side*.238,-.086,.642),
              p(side*.237,.046,.617),p(side*.231,.162,.601)],.032,10,frame=right)
    if lift:
        # The raised seat retains the ordinary seat-to-footrest distance.
        timber(prefix+"Footrest",0,.187,.019,(.405,.175,.057),.009)
        for v in (.218,.247):
            tube(area,prefix+"FootrestTrim","PatinatedTrim",
                 [p(-.182,v,.046),p(.182,v,.046)],.0055,8,frame=facing)
        for side in (-1,1):
            timber(prefix+"Stretcher",side*.176,0,-.068,(.051,.315,.037),.007)
    return yaw
