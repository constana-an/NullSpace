"""吊杆楼梯底部。关卡地面为平面，楼梯只露出头顶以下的结构。"""
import math

from sets.m3mach_architecture import (
    BRASS, BRICK, CLOTH, DADO, HEMP, IRON, OAK, ROOF, STEEL,
    beam, rivet, rod, tube, wall_box,
)


def stair_soffit(mesh):
    start, run, rise = -2.94, 4.51, 1.09
    z_base = 2.43
    # Sloped plate girders support the visible underside of the treads.
    for x in (-2.639,-1.584):
        beam(mesh,(x,start-.04,z_base),(x,start+run+.08,z_base+rise),.117,.237)
        for side in (-1,1):
            beam(mesh,(x,start-.04,z_base+side*.114),
                 (x,start+run+.08,z_base+rise+side*.114),.185,.051,STEEL)
        for step in range(13):
            y = start+(step+.33)*run/13
            z = z_base+rise*(step+.33)/13
            for dz in (-.056,.051):
                rod(mesh,(x+.041,y,z+dz),(x+.083,y,z+dz),.018,STEEL,8)
    step_run = run/13
    for step in range(13):
        y = start+(step+.45)*step_run
        z = z_base+(step+.45)*rise/13+.083
        mesh.box((-2.113,y,z),(1.052,step_run-.024,.097),ROOF,bevel=.008)
        mesh.box((-2.113,y+step_run*.36,z-.053),(1.043,.031,.035),STEEL,bevel=.005)
    mesh.box((-2.123,2.247,3.69),(1.208,1.54,.228),IRON,bevel=.011)
    mesh.box((-2.115,2.695,3.55),(1.16,.134,.061),STEEL,bevel=.007)
    for y in (-1.81,.16,2.13):
        roof = z_base+rise*(y-start)/run
        beam(mesh,(-2.755,y,roof-.505),(-1.565,y,min(roof-.032,3.61)),.094,.107)
    tube(mesh,[(-1.53,-2.98,2.45),(-1.53,-2.48,2.58),(-1.53,1.82,3.62),
               (-1.56,2.41,3.68),(-1.56,3.032,3.68)],.027,IRON,12)


def build(buffers, room, config, origin, sources):
    mesh = buffers["shell"]
    stair_soffit(mesh)
    # The stairs were being serviced. A spare nosing and the folded wipe still sit on the shelf.
    mesh.box((-2.459,-.278,.765),(.573,1.21,.075),OAK,bevel=.014,grain_axis=1)
    for y in (-.804,.237):
        beam(mesh,(-2.748,y,.395),(-2.219,y,.721),.062,.055)
    for y in (-.625,-.415):
        mesh.box((-2.552,y,.829),(.246,.143,.065),IRON,bevel=.013)
        mesh.box((-2.542,y,.865),(.221,.126,.028),STEEL,bevel=.007)
    mesh.box((-2.406,-.11,.825),(.32,.23,.065),CLOTH,bevel=.022)
    mesh.box((-2.391,-.093,.863),(.206,.143,.027),CLOTH,bevel=.006)
    rod(mesh,(-2.515,-.142,.88),(-2.246,.075,.867),.016,OAK,9,.013)
    rod(mesh,(-2.515,-.142,.88),(-2.568,-.185,.884),.026,BRASS,12)
    stringer_plates(mesh)
    tension_block(mesh)
    rope_rack(mesh, room)
    paving(mesh)
    brickwork(mesh, room)


def stringer_plates(mesh):
    # Bearing plates under the treads, a paired bolt row and a return on the landing.
    for i in (1,4,7,10,12):
        y=-2.94+(i+.45)*4.51/13
        z=2.43+(i+.45)*1.09/13
        mesh.box((-2.097,y,z-.041),(1.116,.119,.123),IRON,bevel=.012)
        for x in (-2.639,-1.584):
            mesh.box((x,y,z-.014),(.155,.183,.297),IRON,bevel=.012)
            for dy in (-.047,.047):
                rod(mesh,(x+.072,y+dy,z-.016),(x+.104,y+dy,z-.016),.023,BRASS,8)
                rod(mesh,(x,y+dy,z-.155),(x,y+dy,z-.178),.024,STEEL,8)
        beam(mesh,(-1.493,y-.105,z-.141),(-1.493,y+.106,z+.104),.036,.034,STEEL)
    mesh.box((-1.518,2.258,3.649),(.075,1.451,.197),IRON,bevel=.014)
    for y in (1.723,2.841):
        for z in (3.602,3.696):
            rod(mesh,(-1.491,y,z),(-1.455,y,z),.022,BRASS,8)


def tension_block(mesh):
    """吊索下导轮。绳索从上方落下，绕过槽底后回到楼板内。"""
    x, z, r = -1.929, 1.731, .417
    # A stiffened cast-iron mounting bed carries the axle load back into
    # the masonry. Return it behind both runners down to the shoes.
    mesh.box((x,2.945,1.353),(1.036,.164,2.681),IRON,bevel=.016,uv_scale=1.2)
    mesh.box((x,2.866,1.754),(1.054,.062,1.097),OAK,bevel=.014,uv_scale=1.2)
    for sign in (-1,1):
        mesh.box((x+sign*.549,2.867,1.34),(.052,.076,2.638),IRON,bevel=.009)
        for h in (.162,.821,1.352,2.143,2.58):
            rod(mesh,(x+sign*.549,2.842,h),(x+sign*.549,2.815,h),.016,BRASS,8)

    for sign in (-1,1):
        u = x+sign*.465
        mesh.box((u,2.957,1.69),(.118,.121,3.368),IRON,bevel=.013)
        for h in (.177,1.167,2.326,3.255):
            mesh.box((u,2.903,h),(.194,.087,.142),STEEL,bevel=.009)
            rod(mesh,(u,2.87,h),(u,2.833,h),.033,IRON,6)
        mesh.box((u,2.877,.079),(.241,.225,.153),IRON,bevel=.013)
    for h in (.595,1.202,2.328):
        mesh.box((x,2.918,h),(.958,.085,.116),OAK,bevel=.009,grain_axis=0)
    # Turned iron flanges, with an uninterrupted rope bed between them.
    def ring(radius, width, y, depth, mat):
        n = 48
        profile = [(radius-width,y),(radius-.006,y),(radius,y-.006),
                   (radius,y-depth+.006),(radius-.006,y-depth),(radius-width,y-depth)]
        verts = [(x+a*math.cos(i*math.tau/n),b,z+a*math.sin(i*math.tau/n))
                 for a,b in profile for i in range(n)]
        faces = []
        for j in range(len(profile)):
            a,b = j*n,(j+1)%len(profile)*n
            for i in range(n):
                k = (i+1)%n
                faces.append((a+i,a+k,b+k,b+i))
        mesh.part(verts,faces,mat)
    ring(r-.014,.036,2.844,.089,IRON)
    ring(r+.021,.069,2.859,.027,STEEL)
    ring(r+.018,.074,2.773,.031,IRON)
    ring(r+.003,.014,2.744,.012,BRASS)
    for i in range(8):
        a = math.tau*i/8
        def point(rad, y):
            return (x+rad*math.cos(a),y,z+rad*math.sin(a))
        beam(mesh,point(.063,2.795),point(.372,2.795),.057,.068,IRON)
        rod(mesh,point(.392,2.747),point(.392,2.728),.016,STEEL,8)
    for a,b,size,mat in ((3.018,2.742,.096,IRON),(2.832,2.72,.131,STEEL),
                         (2.73,2.695,.084,BRASS),(2.709,2.668,.051,IRON)):
        rod(mesh,(x,a,z),(x,b,z),size,mat,24 if mat!=IRON else 8)
    rope = [(x-r,2.803,3.614)]
    rope += [(x-r*math.cos(a*math.pi/32),2.803,z-r*math.sin(a*math.pi/32)) for a in range(33)]
    rope.append((x+r,2.803,3.614))
    tube(mesh,rope,.023,HEMP,12)
    for sign in (-1,1):
        u = x+sign*r
        for h in (2.661,3.459):
            mesh.box((u,2.821,h),(.138,.173,.076),IRON,bevel=.011)
            rod(mesh,(u,2.803,h-.048),(u,2.803,h+.048),.045,BRASS,16)
    # Retaining nuts and a shallow bearing lip catch the light at eye level.
    for i in range(6):
        a = math.tau*i/6
        u,h = x+.107*math.cos(a),z+.107*math.sin(a)
        rod(mesh,(u,2.732,h),(u,2.703,h),.012,BRASS,6)
    # Cast weight stack with a pair of visible guide shoes.
    for i in range(5):
        h=.355+i*.111
        mesh.box((x,2.853,h),(.727,.188,.102),IRON,bevel=.013)
        for sign in (-1,1):
            mesh.box((x+sign*.373,2.869,h),(.096,.135,.086),STEEL,bevel=.009)
    for sign in (-1,1):
        u=x+sign*.238
        mesh.box((u,2.777,.748),(.058,.079,.886),OAK,bevel=.007)
        for h in (.364,.766,1.142):
            rod(mesh,(u,2.754,h),(u,2.719,h),.017,BRASS,8)


def rope_rack(mesh, room):
    # Timber backing for the pin rail and hooks, with a rebated edge.
    for j in range(11):
        mesh.box((-2.716,(j-5)*.251,1.135),(.12,.245,1.094),OAK,
                 bevel=.009,grain_axis=2)
    for y in (-1.373,1.373):
        wall_box(mesh,room,"West",y,1.148,.092,(.112,.118,1.029),OAK,.011)
        for h in (.802,1.452):
            rivet(mesh,room,"West",y,h,.147,.011,BRASS)
    for h in (.624,1.672):
        wall_box(mesh,room,"West",0,h,.089,(.045,2.824,.062),IRON,.008)
    wall_box(mesh,room,"West",.012,1.525,.093,(.054,2.625,.201),IRON,.009)
    for y in (-1.065,-.68,-.25,.21,.67,1.13):
        wall_box(mesh,room,"West",y,1.53,.121,(.041,.103,.17),STEEL)
        rod(mesh,(-2.67,y,1.52),(-2.516,y,1.56),.024,BRASS,12)
        rod(mesh,(-2.53,y,1.555),(-2.499,y,1.564),.036,OAK,12)
        for z in (1.469,1.586):
            rivet(mesh,room,"West",y,z,.143,.012)
    for y,drop,n in ((-1.065,.78,4),(-.68,.47,4),(.67,.84,6),(1.13,.68,4)):
        for i in range(n):
            hank(mesh, -2.633+i*.022, y, drop+.013*math.cos(i*2.5))
        # Short leather bands hug the front and rear strands of the hank.
        for h in (1.382,1.419):
            half = .011*n
            x = -2.644+half
            span = .094 if drop>.6 else .112
            mesh.box((x,y,h),(half*2+.013,span*2,.028),IRON,bevel=.008)
            rod(mesh,(x+half,y,h),(x+half+.012,y,h),.009,BRASS,8)


def hank(mesh, x, y, drop):
    # Each loop is a separate closed sweep. Align an edge with the axle
    # so that the lightmap projection breaks at the top and bottom bends.
    count, sides = 40, 6
    verts,faces = [],[]
    for i in range(count):
        a = math.tau*i/count
        sn, cs = math.sin(a), math.cos(a)
        dy = .102*(cs-.53*math.cos(2*a))
        dz = -.5*drop*sn
        length = math.hypot(dy,dz)
        for j in range(sides):
            b = math.tau*j/sides
            v = .010*math.sin(b)/length
            verts.append((x+.010*math.cos(b),
                          y+.102*sn*(1-.53*cs)-v*dz,
                          1.582-drop*(1-cs)*.5+v*dy))
            start, end = i*sides, ((i+1)%count)*sides
            k = (j+1)%sides
            faces.append((start+j,start+k,end+k,end+j))
    mesh.part(verts,faces,HEMP,smooth=True)


def paving(mesh):
    # Staggered flags, shallow perimeter channel and two iron grilles.
    for i in range(10):
        y = -2.7+.6*i
        edges = [-2.75,-2.378]+[-2.378+j*.984+.492*(i%2) for j in range(1-i%2,6)
                               if -2.36 < -2.378+j*.984+.492*(i%2) < 2.56]+[2.75]
        for j,(a,b) in enumerate(zip(edges,edges[1:])):
            if j==0 and i in (3,4,5,6):
                mesh.box(((a+b)/2,y,.001),(b-a-.008,.571,.007),ROOF)
                for x in (a+.037,b-.037):
                    mesh.box((x,y,.006),(.054,.592,.024),IRON)
                for k in range(10):
                    mesh.box(((a+b)/2,y-.27+k*.06,.009),(.252,.029,.012),STEEL,bevel=.003)
            else:
                h=.008+.0007*((j*7+i*3)%4)
                mesh.box(((a+b)/2,y,h-.027),(b-a-.007,.593,.054),
                         "MachFlagstone",bevel=.0045,uv_scale=1.32)


def brickwork(mesh, room):
    # Bonded corner returns break the silhouette at both ends of the stringer.
    for wall, sign in (("South",-1),("North",1)):
        for i in range(16):
            z=.124+i*.218
            length=.292 if i%2 else .173
            mat=DADO if i<4 else BRICK
            wall_box(mesh,room,wall,-2.75+length/2,z,.023,
                     (.067,length,.209),mat,.008)
            wall_box(mesh,room,"West",sign*(2.944-length/2),z,.022,
                     (.069,length-.009,.211),mat,.009)
    # Service pipes from the return wall to the old overhead conduit.
    for i in range(3):
        x = -1.335+i*.216
        mat = BRASS if i==1 else STEEL
        rod(mesh,(x,-2.966,.004),(x,-2.966,3.675),.032,mat,14)
        for z in (.196,1.096,2.724,3.52):
            rod(mesh,(x,-2.966,z-.052),(x,-2.966,z+.052),.039,IRON,12)
            rod(mesh,(x,-2.966,z+.011),(x,-2.966,z+.029),.041,mat,14)
    for z in (.196,1.096,2.724,3.52):
        wall_box(mesh,room,"South",-1.119,z,.004,(.046,.819,.131),IRON,.009)
        for x in (-1.468,-.77):
            rivet(mesh,room,"South",x,z,.029,.021)
