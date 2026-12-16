"""台下低顶、井道固定导轨与检修工位。顶部门洞和谱页留给运行时。"""
import math

from geometry import xyz
from interiors import lathe
from sets.m4back_service import (
    BLUE, BRASS, CLOTH, HEMP, IRON, OAK, ROOF, STEEL, STONE,
    beam, coil, duct, girder, rod, tube, wall_box,
)


def hatch_ceiling(mesh, room):
    w,d,h = xyz(room["size"])
    hatch = next(door for door in room["doors"] if door["wall"] == "Ceiling")
    cx,cy = hatch.get("offset",0),hatch.get("offsetZ",0)
    ax = hatch.get("width",2.2)/2 + .15
    ay = hatch.get("height",2.2)/2 + .15
    xs,ys = [-w/2-.004,cx-ax,cx+ax,w/2+.004],[-d/2-.004,cy-ay,cy+ay,d/2+.004]
    verts = [(x,y,h+rise) for rise in (0,.238) for y in ys for x in xs]
    cells = {(x,y) for x in range(3) for y in range(3)} - {(1,1)}
    faces = []
    for x,y in sorted(cells):
        a = x+y*4
        corners = (a,a+1,a+5,a+4)
        faces.extend((corners[::-1],tuple(v+16 for v in corners)))
        for k,(dx,dy) in enumerate(((0,-1),(1,0),(0,1),(-1,0))):
            if (x+dx,y+dy) not in cells:
                p,q = corners[k],corners[(k+1)%4]
                faces.append((p,q,q+16,p+16))
    mesh.part(verts,faces,ROOF,uv_scale=1.2)
    for side in (-1,1):
        girder(mesh,0,cy+side*(ay+.252),h-.276,4.062,.512,True)
        girder(mesh,cx+side*(ax+.475),0,h-.241,2.738,.422,False)
        mesh.box((cx,cy+side*(ay+.173),h-.075),(2.59,.101,.151),IRON,bevel=.010)
        mesh.box((cx+side*(ax+.180),cy,h-.079),(.104,2.482,.159),IRON,bevel=.010)
        for x in (-.936,-.401,.437,.969):
            rod(mesh,(x,cy+side*(ay+.17),h-.164),(x,cy+side*(ay+.17),h-.145),.027,STEEL,8)


def post(mesh, x, y, h, guide=False):
    mesh.box((x,y,.146),(.418,.389,.092),STONE,bevel=.008)
    mesh.box((x,y,.209),(.371,.379,.051),IRON,bevel=.009)
    cross = [(-.132,-.158),(-.124,-.166),(-.077,-.166),(-.069,-.158),(-.069,-.065),
             (.069,-.065),(.069,-.158),(.077,-.166),(.124,-.166),(.132,-.158),
             (.132,.158),(.124,.166),(.077,.166),(.069,.158),(.069,.065),
             (-.069,.065),(-.069,.158),(-.077,.166),(-.124,.166),(-.132,.158)]
    n = len(cross)
    vertices = [(x+a,y+b,z) for z in (.214,h-.145) for a,b in cross]
    faces = [tuple(reversed(range(n))),tuple(range(n,2*n))]
    for i in range(n):
        j = (i+1)%n
        faces.append((i,j,j+n,i+n))
    mesh.part(vertices,faces,IRON)
    for xx in (-.118,.118):
        for yy in (-.133,.133):
            rod(mesh,(x+xx,y+yy,.229),(x+xx,y+yy,.264),.027,STEEL,8)
    mesh.box((x,y,h-.160),(.402,.401,.087),IRON,bevel=.008)
    if guide:
        s = -1 if y>0 else 1
        rail_y = y+s*.198
        mesh.box((x,rail_y,h/2+.001),(.066,.077,h-.299),STEEL,bevel=.007)
        for z in (.49,1.642,2.786):
            mesh.box((x,y+s*.173,z),(.222,.124,.169),IRON,bevel=.008)
            for dx in (-.074,.074):
                rod(mesh,(x+dx,y+s*.228,z),(x+dx,y+s*.246,z),.020,STEEL,8)


def transmission(mesh):
    """A parked reduction gear and cable drum to one side of the shaft."""
    for x in (6.34,8.28):
        mesh.box((x,-4.049,.115),(.32,1.153,.232),STONE,bevel=.018)
    mesh.box((7.32,-4.057,.275),(2.237,1.166,.115),IRON,bevel=.014)
    for x in (6.28,8.26):
        mesh.box((x,-4.051,.642),(.232,.507,.696),IRON,bevel=.025)
        rod(mesh,(x-.142,-4.05,.997),(x+.161,-4.05,.997),.185,IRON,16)
    rod(mesh,(6.03,-4.05,1.001),(8.56,-4.05,1.001),.077,STEEL,16)
    rod(mesh,(6.438,-4.05,1.001),(7.202,-4.05,1.001),.254,IRON,24)
    for x in (6.437,7.203):
        rod(mesh,(x-.046,-4.05,1.001),(x+.045,-4.05,1.001),.324,IRON,28)
    for i in range(14):
        x=6.503+i*.049
        rod(mesh,(x-.012,-4.05,1.001),(x+.016,-4.05,1.001),.276,HEMP,24)
    for x,r in ((7.463,.328),(7.777,.230)):
        rod(mesh,(x-.044,-4.05,1.001),(x+.055,-4.05,1.001),r,IRON,24)
        for k in range(12):
            theta=k*math.tau/12
            y,z=-4.05+r*.87*math.cos(theta),1.001+r*.87*math.sin(theta)
            rod(mesh,(x+.049,y,z),(x+.069,y,z),.025,STEEL,8)
    tube(mesh,[(6.645,-4.011,1.275),(6.649,-4.196,1.668),(7.089,-4.655,2.132),
               (7.253,-4.842,2.65),(7.266,-4.835,3.555)],.027,IRON)
    tube(mesh,[(6.669,-4.054,1.274),(6.677,-4.235,1.661),(7.134,-4.698,2.125),
               (7.321,-4.892,2.643),(7.33,-4.894,3.557)],.025,IRON)


def shelf(mesh, room):
    center,size = (xyz(room["fixtures"][0][k]) for k in ("center","size"))
    x,y,_ = center
    w,d,_ = size
    # The runtime plate reaches 12 mm below its mount point. Seat it just clear of the cap.
    mesh.box((x,y,.946),(w,d,.083),OAK,bevel=.010,grain_axis=0)
    mesh.box((x,y+.037,.464),(w-.037,d-.079,.928),OAK,bevel=.014,grain_axis=2)
    for side in (-1,1):
        px=x+side*(w/2-.089)
        mesh.box((px,y-d/2+.025,.463),(.091,.071,.904),IRON,bevel=.009)
    for z in (.15,.727):
        mesh.box((x,y-d/2+.011,z),(w-.074,.058,.082),IRON,bevel=.008)
    for x_offset in (-.575,.575):
        rod(mesh,(x+x_offset,y-d/2-.012,.728),(x+x_offset,y-d/2-.025,.728),.022,BRASS,10)


def build(buffers, room, config, origin, sources):
    mesh = buffers["shell"]
    w,d,h = xyz(room["size"])
    hatch_ceiling(mesh,room)
    shaft_lining(mesh, h)
    intake(mesh)
    guide_strips(mesh)
    for x in (-6.03,-1.866,1.866,5.91):
        girder(mesh,x,0,h-.169,d+.011,.319,False)
        for y in (-2.09,2.09):
            post(mesh,x,y,h,abs(x)<2)
            base_shoe(mesh, x, y)
    for y in (-4,-2.07,2.082,3.96):
        for a,b in ((-9.989,-2.006),(2.022,9.984)):
            mesh.box(((a+b)/2,y,h-.065),(b-a,.197,.178),OAK,bevel=.010,grain_axis=0)
    for wall in ("North","South"):
        duct(mesh,room,wall,-9.8,9.8,3.238,.112,.062)
        duct(mesh,room,wall,-9.39,9.58,2.968,.064,.026,BLUE)
    transmission(mesh)
    drum_hardware(mesh)
    shelf(mesh,room)
    folio_case(mesh, room)
    # Oiling tools have been left on the low service ledge, away from the score.
    mesh.box((-6.92,4.704,.759),(1.63,.576,.087),OAK,bevel=.015,grain_axis=0)
    for x in (-7.603,-6.238):
        beam(mesh,(x,4.946,.392),(x,4.452,.742),.072,.072)
        wall_box(mesh,room,"North",x,.52,.033,.089,.116,.293,IRON)
    coil(mesh,-7.289,4.676,.807,.213,2.2)
    lathe(mesh,(-6.746,4.68,.798),[(.0,.118),(.034,.139),(.074,.126),(.149,.058),(.175,.050)],BLUE,20)
    tube(mesh,[(-6.745,4.681,.96),(-6.717,4.661,1.082),(-6.651,4.604,1.175),(-6.58,4.538,1.199)],.014,BRASS)
    mesh.box((-6.339,4.625,.844),(.249,.227,.092),CLOTH,bevel=.041)


def shaft_lining(mesh, h):
    # Keep all four lips outside the clear opening plus 10 cm. The long
    # members carry the cheeks, the short rails key into the corner plates.
    for side in (-1,1):
        y=side*1.502
        mesh.box((0,y,h-.537),(3.892,.193,.055),IRON,bevel=.010)
        mesh.box((0,y,h-.564),(2.695,.045,.025),BRASS,bevel=.005)
        mesh.box((side*1.724,0,h-.461),(.165,2.696,.055),IRON,bevel=.009)
        mesh.box((side*1.724,0,h-.489),(.043,2.443,.021),STEEL,bevel=.003)
        for x in (-1.723,1.723):
            mesh.box((x,y,h-.576),(.37,.267,.049),STEEL,bevel=.012)
            for dx in (-.122,.122):
                for dy in (-.069,.069):
                    rod(mesh,(x+dx,y+dy,h-.587),(x+dx,y+dy,h-.624),.025,IRON,8)
        for x in (-1.18,-.826,-.47,.47,.826,1.18):
            mesh.box((x,side*1.467,h-.276),(.034,.131,.389),STEEL,bevel=.005)
            rod(mesh,(x,y,h-.558),(x,y,h-.594),.021,IRON,8)
        for u in (-1.08,-.614,0,.614,1.08):
            rod(mesh,(side*1.723,u,h-.473),(side*1.723,u,h-.511),.024,BRASS,8)


def base_shoe(mesh, x, y):
    mesh.box((x,y,.054),(.451,.422,.114),STONE,bevel=.011)
    mesh.box((x,y,.116),(.443,.412,.024),IRON,bevel=.004)
    for side in (-1,1):
        # Seat the gusset inside the web. The guides and flanges remain
        # the widest members above the plinth, clear of passing feet.
        beam(mesh,(x,y+side*.143,.225),(x,y+side*.069,.457),
             .086,.037,IRON,bevel=.005)
        for z in (.542,.656):
            rod(mesh,(x,y+side*.052,z),(x,y+side*.089,z),.025,STEEL,8)
        for dy in (-.112,.112):
            rod(mesh,(x+side*.146,y+dy,.226),(x+side*.146,y+dy,.248),.027,STEEL,10)
            rod(mesh,(x+side*.146,y+dy,.243),(x+side*.146,y+dy,.274),.018,BRASS,6)
        for z in (2.311,):
            mesh.box((x+side*.133,y,z),(.034,.318,.059),STEEL,bevel=.008)
            for dy in (-.107,.107):
                rod(mesh,(x+side*.142,y+dy,z),(x+side*.164,y+dy,z),.015,IRON,8)


def folio_case(mesh, room):
    f = room["fixtures"][0]
    x,y,_ = xyz(f["center"])
    front = y-f["size"]["z"]*.5
    # A narrow filing chest with brass pulls. Keep its top clear for Shelf_U.
    for i,z in enumerate((.307,.563)):
        mesh.box((x,front+.006,z),(1.256,.061,.229),OAK,bevel=.011,grain_axis=0)
        mesh.box((x,front-.021,z),(.265,.029,.091),IRON,bevel=.009)
        mesh.box((x,front-.039,z),(.172,.018,.051),BRASS,bevel=.005)
        for side in (-1,1):
            a=x+side*.41
            for u in (-.092,.092):
                rod(mesh,(a+u,front-.019,z),(a+u,front-.051,z),.032,IRON,12)
            tube(mesh,[(a-.093,front-.038,z),(a-.083,front-.084,z-.038),
                       (a+.083,front-.084,z-.038),(a+.093,front-.038,z)],.014,BRASS,10)
    mesh.box((x,front,.899),(1.559,.058,.055),IRON,bevel=.007)
    mesh.box((x,front-.029,.906),(1.444,.017,.013),BRASS,bevel=.003)
    for side in (-1,1):
        for z in (.152,.727,.85):
            rod(mesh,(x+side*.711,front,z),(x+side*.711,front-.035,z),.022,STEEL,8)


def drum_hardware(mesh):
    # The lays sit between rolled brass lips. Add the bearing caps, split
    # housings and a brass oil cup at each end of the overhead line.
    for x in (6.437,7.203):
        rod(mesh,(x-.017,-4.05,1.001),(x+.019,-4.05,1.001),.333,BRASS,32)
    for x in (6.28,8.26):
        mesh.box((x,-4.051,.389),(.319,.662,.114),BLUE,bevel=.017)
        mesh.box((x,-4.051,.861),(.288,.571,.064),BRASS,bevel=.008)
        mesh.box((x,-4.051,.955),(.273,.539,.136),BLUE,bevel=.024)
        for side in (-1,1):
            xx=x+side*.091
            for y in (-4.285,-3.815):
                rod(mesh,(xx,y,.992),(xx,y,1.048),.033,STEEL,6)
            rod(mesh,(xx,-3.799,.393),(xx,-3.701,.393),.023,BRASS,8)
        lathe(mesh,(x,-4.063,1.167),[(0,.035),(.056,.035),(.067,.057),(.099,.057),(.109,.046)],BRASS,12)
    for x,side in ((6.03,-1),(8.56,1)):
        rod(mesh,(x-side*.107,-4.05,1.001),(x+side*.024,-4.05,1.001),.102,BRASS,16)
        rod(mesh,(x+side*.021,-4.05,1.001),(x+side*.059,-4.05,1.001),.065,IRON,8)
    for i in range(24):
        a=i*math.tau/24
        rod(mesh,(7.433,-4.05+.33*math.cos(a),1.001+.33*math.sin(a)),
                 (7.49,-4.05+.33*math.cos(a),1.001+.33*math.sin(a)),.025,BRASS,8)
    for x in (6.69,7.92):
        mesh.box((x,-4.05,.34),(.087,1.086,.044),STEEL,bevel=.006)
        for y in (-4.483,-3.623):
            rod(mesh,(x,y,.348),(x,y,.391),.034,IRON,6)
    mesh.box((7.318,-3.472,.278),(2.122,.034,.059),BLUE,bevel=.008)
    for x in (6.334,6.75,7.305,7.826,8.289):
        rod(mesh,(x,-3.477,.277),(x,-3.439,.277),.019,BRASS,8)


def intake(mesh):
    """East-wall ventilator. All fittings stay within the 160 mm masonry lining."""
    zc=1.694
    rod(mesh,(10.014,0,zc),(9.969,0,zc),1.194,IRON,64)
    for k in range(-7,8):
        z=k*.131
        span=math.sqrt(1.064**2-z*z)
        mesh.box((9.956,0,zc+z),(.044,2*span,.047),STEEL,bevel=.007,grain_axis=1)

    def ring(radius, gauge, x, material):
        verts,faces=[],[]
        for i in range(64):
            angle=math.tau*i/64
            for j in range(8):
                a=math.tau*j/8
                r=radius+gauge*math.cos(a)
                verts.append((x+gauge*math.sin(a),r*math.cos(angle),zc+r*math.sin(angle)))
                p,q=i*8,((i+1)%64)*8
                n=(j+1)%8
                faces.append((p+j,q+j,q+n,p+n))
        mesh.part(verts,faces,material,uv_scale=.48)
    ring(1.071,.054,9.946,IRON)
    ring(1.135,.013,9.966,BRASS)
    ring(.572,.019,9.911,STEEL)
    for i in range(12):
        a=math.tau*i/12
        u,v=math.cos(a),math.sin(a)
        rod(mesh,(9.917,.16*u,zc+.16*v),(9.917,1.068*u,zc+1.068*v),.021,IRON,8)
        rod(mesh,(9.91,1.072*u,zc+1.072*v),(9.876,1.072*u,zc+1.072*v),.035,BRASS,6)
    rod(mesh,(9.939,0,zc),(9.879,0,zc),.202,IRON,24)
    rod(mesh,(9.89,0,zc),(9.866,0,zc),.145,BRASS,24)
    rod(mesh,(9.873,0,zc),(9.856,0,zc),.084,STEEL,8)
    for s in (-1,1):
        for y,r,mat in ((s*1.492,.054,STEEL),(s*1.714,.034,BRASS)):
            rod(mesh,(9.921,y,.044),(9.921,y,3.732),r,mat)
            for z in (.46,1.14,2.238,2.921):
                mesh.box((9.976,y,z),(.09,.117,.109),IRON,bevel=.009)
                rod(mesh,(9.921,y,z-.032),(9.921,y,z+.032),r+.014,IRON)


def guide_strips(mesh):
    # Paired inlaid rails directly beneath the opening, with fishplates
    # at the guide posts. Tops sit 8 to 18 mm above the existing slab.
    for side in (-1,1):
        y=side*1.497
        for a,b in ((-8.417,-6.039),(-6.024,-1.878),(-1.861,1.854),
                    (1.869,5.903),(5.918,8.417)):
            x=(a+b)*.5
            mesh.box((x,y,.001),(b-a,.134,.014),IRON,bevel=.003)
            mesh.box((x,y,.009),(b-a-.027,.041,.009),STEEL,bevel=.002)
        for x in (-6.03,-1.866,1.866,5.91):
            mesh.box((x,y,.004),(.379,.226,.023),IRON,bevel=.005)
            for dx in (-.139,.139):
                for dy in (-.069,.069):
                    rod(mesh,(x+dx,y+dy,.013),(x+dx,y+dy,.018),.024,BRASS,8)
