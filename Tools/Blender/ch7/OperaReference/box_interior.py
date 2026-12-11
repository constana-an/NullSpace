"""Private box upholstery, walnut joinery, wall protection and seat lighting."""

import math

import numpy as np
from mathutils import Vector


FINISHES = {
    "BoxSeatVelvet": ("F3DEDE", 0, .73, "BoxSeatVelvet", 0),
    "BoxSeatWelt": ("87323D", 0, .63, "", 0),
    "BoxInteriorWalnut": ("E9D3BB", 0, .52, "BoxInteriorWalnut", 0),
    "BoxInteriorOpal": ("F5D59D", 0, .52, "", .54),
    "BoxInteriorPlaster": ("E5CEAC", 0, .66, "Lime", 0),
}
NORMAL_STRENGTH = {"BoxSeatVelvet": .23, "BoxInteriorWalnut": .26}


def maps(write):
    size=1024
    v,u=np.mgrid[:size,:size]/size
    a,b=math.tau*u,math.tau*v
    rng=np.random.default_rng(483)
    grain=rng.normal(0,.008,(size,size))
    frequency=np.fft.fftfreq(size)
    across,along=frequency[None,:],frequency[:,None]
    noise=np.fft.fft2(rng.standard_normal((size,size)))

    def soft_noise(width, length):
        field=np.fft.ifft2(noise*np.exp(-(width*across)**2-(length*along)**2)).real
        return np.tanh(field/field.std()*.64)

    pile=.63*soft_noise(31,71)+.24*soft_noise(12,23)
    threads=np.cos(104*a)*np.cos(112*b)
    velvet=np.array((.593,.169,.213))+(pile*.028+threads*.004+grain)[...,None]
    fibres=.046*threads+.017*pile+.044*grain
    wood_flow=a+.062*np.sin(2*b)+.038*np.cos(3*b-a)+.051*soft_noise(55,156)
    long=.54*np.sin(26*wood_flow+.57*np.sin(2*a+3*b))+.31*np.sin(61*wood_flow+1.2*np.sin(b))+.15*np.cos(137*wood_flow)
    figure=.037*soft_noise(61,127)
    walnut=np.array((.492,.310,.220))+(figure+.024*long+grain*.76)[...,None]
    for key,base,height,smoothness in (
            ("BoxSeatVelvet",velvet,fibres,.247+.071*pile-.022*threads),
            ("BoxInteriorWalnut",walnut,.064*long+grain,.446+.072*long)):
        write(key,base)
        du=(np.roll(height,-1,1)-np.roll(height,1,1))*.5
        dv=(np.roll(height,-1,0)-np.roll(height,1,0))*.5
        normal=np.dstack((-du,-dv,np.ones_like(u)))
        write(key+"_N",normal/np.linalg.norm(normal,axis=2,keepdims=True)*.5+.5)
        write(key+"_Mask",np.dstack((np.zeros_like(u),np.ones_like(u),np.zeros_like(u),smoothness)))


def rounded_rectangle(width, depth, radius, segments=9):
    points=[]
    for i,(x,y) in enumerate(((width-radius,depth-radius),(-width+radius,depth-radius),
                              (-width+radius,-depth+radius),(width-radius,-depth+radius))):
        for j in range(segments):
            a=(i*.5+j*.5/(segments-1))*math.pi
            points.append((x+radius*math.cos(a),y+radius*math.sin(a)))
    return points


def casing(area, mesh, join_rings, authored, center, d, outward, z, door_width):
    half = door_width/2-.001
    profile=((0,-.079),(.028,-.079),(.028,-.101),(.061,-.101),
             (.072,-.110),(.105,-.110),(.108,-.080),(.108,.082),
             (.092,.109),(.064,.109),(.054,.092),(.021,.092),(.008,.075),(0,.071))
    levels=((1,False,.017),(1,True,2.373),(-1,True,2.373),(-1,False,.017))
    bm=mesh(area,"StudioBoxDoorCasing","BoxInteriorWalnut")
    old_faces=set(bm.faces)
    uv=bm.loops.layers.uv.verify()
    authored.add(bm)
    rings=[]
    chart={}
    height_marks=(0,2.356,2.356+door_width,4.712+door_width)
    for k,(side,corner,h) in enumerate(levels):
        ring=[]
        for j,(r,depth) in enumerate(profile):
            point=center+d*(side*(half+r))+outward*depth+Vector((0,0,z+h+(r if corner else 0)))
            vert=bm.verts.new(point)
            chart[vert]=(height_marks[k],r,depth,j)
            ring.append(vert)
        rings.append(ring)
    join_rings(bm,rings,True)
    for face in bm.faces:
        if face in old_faces: continue
        cap=len(face.verts)==len(profile)
        wrap={chart[v][3] for v in face.verts}=={0,len(profile)-1}
        for loop in face.loops:
            run,r,depth,j=chart[loop.vert]
            if cap:
                uv_coord=(.28+r,.21+depth*.86)
            else:
                t=1 if wrap and j==0 else j/len(profile)
                uv_coord=(t*.67,run*.48)
            loop[uv].uv=uv_coord


def parapet(area, mesh, tube, join_rings, path, z, bay, count):
    progress=(bay/count,(bay+1)/count)
    start,stop=(path.central(t) for t in progress)
    distance=(path.frame(stop)[0]-path.frame(start)[0]).length
    margin=.068/distance
    bm=mesh(area,"StudioBoxParapetLining","BoxInteriorPlaster")
    panel=(
        (.101,.035),(.134,.035),(.145,.050),(.147,.073),
        (.147,.852),(.141,.887),(.128,.902),(.100,.902),
    )
    runs=[]
    for i in range(25):
        t=margin+(1-2*margin)*i/24
        station=start+(stop-start)*t
        cap=.008 if i in (0,24) else 0
        swelling=path.bulge(station,count)
        run=[]
        for v,h in panel:
            lift=swelling*max(0,1-abs(h-.46)/.52)**1.4
            run.append(bm.verts.new(path.point(station,v-cap,z+h+lift)))
        runs.append(run)
    join_rings(bm,runs,True)
    for part,finish,h,v,r in (
            ("StudioBoxParapetFoot","BoxInteriorWalnut",.072,.149,.020),
            ("StudioBoxParapetBead","RoomAgedBrass",.883,.142,.008)):
        points=[]
        end_clearance=margin+.019/distance
        for i in range(25):
            t=end_clearance+(1-2*end_clearance)*i/24
            station=start+(stop-start)*t
            lift=path.bulge(station,count)*max(0,1-abs(h-.46)/.52)**1.4
            points.append(path.point(station,v,z+h+lift))
        tube(area,part,finish,points,r,10)


def interior(area, box, tube, lathe, light, mesh, join_rings, authored,
             rear, seat_center, d, outward, z, yaw, width, bay, door_shift=0, door_width=1.11):
    def p(u,v,h):
        return rear+d*u+outward*v+Vector((0,0,z+h))
    casing(area,mesh,join_rings,authored,rear+d*door_shift,d,outward,z,door_width)
    for side in (-1,1):
        for v in (-.082,.085):
            box(area,"StudioBoxJambPlinth","BoxInteriorWalnut",p(door_shift+side*(door_width/2+.069),v,.118),
                (.137,.075,.230),yaw,.010)
        length=(width-door_width)/2-side*door_shift
        x=side*(width/2-length/2)
        box(area,"StudioBoxRearSkirting","BoxInteriorWalnut",p(x,-.071,.077),
            (length-.019,.054,.142),yaw,.007)
        box(area,"StudioBoxRearDado","BoxInteriorWalnut",p(x,-.070,.286),
            (length-.024,.046,.277),yaw,.010)
        tube(area,"StudioBoxRearDadoBead","RoomAgedBrass",
             [p(x-length/2+.014,-.096,.424),p(x+length/2-.014,-.096,.424)],.009,9)
    box(area,"StudioBoxThreshold","BoxInteriorWalnut",p(door_shift,0,.007),
        (door_width-.020,.205,.023),yaw,.006)
    for v in (-.079,.079):
        box(area,"StudioBoxThresholdEdge","RoomAgedBrass",p(door_shift,v,.018),
            (door_width-.048,.019,.008),yaw,.003)

    for sign in (-1,1):
        x=door_shift+sign*(door_width/2+.067)
        tube(area,"StudioBoxDoorBead","RoomAgedBrass",
             [p(x,.110,.223),p(x,.110,2.416)],.005,10,frame=d)

    # Keep the small lamp close to the partition and aim it down into the bay.
    u=width*.36*(1 if bay%2 else -1)
    box(area,"StudioBoxLampPlate","RoomAgedBrass",p(u,-.082,1.674),
        (.133,.055,.188),yaw,.016)
    tube(area,"StudioBoxLampArm","RoomAgedBrass",[p(u,-.107,1.655),p(u,-.164,1.640),
         p(u,-.187,1.676),p(u,-.187,1.720)],.014,10,frame=d)
    a=p(u,-.187,0)
    lathe(area,"StudioBoxLampHolder","RoomAgedBrass",a.x,a.y,
          [(z+1.701,.023),(z+1.714,.042),(z+1.738,.047),(z+1.753,.034)],18,smooth=True)
    lathe(area,"StudioBoxLampShade","BoxInteriorOpal",a.x,a.y,
          [(z+1.723,.046),(z+1.746,.068),(z+1.797,.063),
           (z+1.838,.053),(z+1.850,.041)],20,smooth=True)
    light("BoxInteriorSeatWash",p(u,-.253,1.696),73,(1,.879,.743),.38,2.27,
          target=seat_center+Vector((0,0,z+.435)),unity=1.73,angle=91)
    light("BoxInteriorDoorBounce",p(door_shift,.372,1.98),31,(1,.823,.622),.17,1.39,unity=.65)


def divider(area, box, tube, center, d, outward, z, yaw, length):
    def p(u,v,h):
        return center+d*u+outward*v+Vector((0,0,z+h))
    for side in (-1,1):
        for height,depth,finish in ((.075,.083,"BoxInteriorWalnut"),
                                    (.170,.094,"GalleryWalnut"),
                                    (.445,.084,"RoomAgedBrass")):
            x=side*depth
            if height==.075:
                box(area,"StudioBoxDividerSkirting",finish,p(x,0,height),
                    (.048,length-.027,.131),yaw,.010)
            else:
                tube(area,"StudioBoxDividerRails",finish,
                     [p(x,-length/2+.032,height),p(x,length/2-.032,height)],
                     .011 if height>.3 else .014,9,frame=d)
    for side in (-1,1):
        box(area,"StudioBoxDividerCaps","BoxInteriorWalnut",p(0,side*(length/2+.004),.220),
            (.189,.036,.423),yaw,.008)
