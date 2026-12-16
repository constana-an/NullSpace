"""布景周转库的景片架、包角运输箱与绳具。"""
from geometry import xyz
from sets.m4back_service import (
    BRASS, CLOTH, HEMP, IRON, OAK, STEEL,
    beam, coil, crate, duct, girder, rod, scenery_flat, tube, wall_box,
)


def flat_rack(mesh, fixture):
    center,size = (xyz(fixture[k]) for k in ("center","size"))
    x,y,_ = center
    for z in (.099,2.534):
        mesh.box((x,y,z), (size.x,size.y,.132), OAK, bevel=.012, grain_axis=1)
    for xx in (x-.247,x+.241):
        for yy in (-1.53,1.529):
            mesh.box((xx,yy,1.313),(.109,.109,2.514),OAK,bevel=.010,grain_axis=2)
            mesh.box((xx+.022,yy*.987,.171),(.135,.136,.126),IRON,bevel=.009)
            rod(mesh,(xx+.043,yy,2.498),(xx+.078,yy,2.498),.023,STEEL,8)
    for yy in (-1.459,1.425):
        beam(mesh,(x-.227,yy,.327),(x+.278,yy,.801),.064,.063,IRON)
        beam(mesh,(x-.219,yy,1.96),(x+.275,yy,1.452),.042,.051,IRON)
    mesh.box((x+.221,0,.573),(.079,3.14,.111),OAK,bevel=.012,grain_axis=1)
    for yy in (-1.4,1.13):
        mesh.box((x-.202,yy,1.302),(.154,.085,2.363),IRON,bevel=.006)
    # Two lower painted flats slide out of the rack. The rear face shows cross-bracing.
    scenery_flat(mesh,x+.089,-.617,.156,1.26,2.13,-.12,painted=True)
    exposed_stretcher(mesh, x)
    scenery_flat(mesh,x+.196,1.733,.017,.998,2.205,-.203,painted=True)
    for yy in (1.288,2.148):
        mesh.box((x+.191,yy,.021),(.183,.122,.045),OAK,bevel=.008)
    for yy in (-1.17,-.26):
        tube(mesh,[(x+.224,yy,1.768),(x+.280,yy,1.691),(x+.313,yy,1.331),
                   (x+.291,yy,.883),(x+.217,yy,.567)],.013,HEMP,8)


def rope_station(mesh, room):
    wall_box(mesh,room,"East",1.355,1.78,.045,.125,1.572,.193,OAK,.015)
    for y,low,col in ((.79,1.11,HEMP),(1.18,.99,HEMP),(1.61,1.215,CLOTH),(1.957,.894,HEMP)):
        tube(mesh,[(4.724,y,1.777),(4.505,y,1.777),(4.449,y,1.838)],.029,IRON,10)
        for i,shift in enumerate((-.044,-.019,.011,.039)):
            x=4.558-i*.011
            tube(mesh,[(x,y+shift,1.801),(x-.035,y+shift-.063,1.656),
                       (x-.051,y+shift-.091,low+.117),(x-.044,y+shift-.035,low),
                       (x-.034,y+shift+.069,low+.081),(x-.016,y+shift+.092,1.583),
                       (x+.01,y+shift+.023,1.815)],.012,col,7)
    crate(mesh,3.842,1.542,0,1.117,1.043,.422)
    crate(mesh,4.105,1.614,.424,.615,.793,.353)
    for y,r in ((1.035,.151),(1.796,.139)):
        a,b=(3.409,y,.433+r),(3.836,y+.034,.433+r)
        rod(mesh,a,b,r,CLOTH,18)
        rod(mesh,(a[0]-.017,a[1],a[2]),(a[0]+.018,a[1],a[2]),r*.64,HEMP,14)


def build(buffers, room, config, origin, sources):
    mesh = buffers["shell"]
    w,d,h = xyz(room["size"])
    for y in (-1.76,.168,1.563):
        girder(mesh,0,y,h-.143,w+.044,.298,True)
    for wall in ("East","West"):
        duct(mesh,room,wall,-2.31,2.29,3.103,.071,.034)
    for x in (-2.77,2.92):
        wall_box(mesh,room,"North",x,1.68,.041,.127,.224,3.30,IRON,.014)
    flat_rack(mesh,room["fixtures"][0])
    center,size=(xyz(room["fixtures"][1][k]) for k in ("center","size"))
    crate(mesh,center.x,center.y,0,*size)
    case_furniture(mesh, center, size)
    rope_station(mesh,room)
    crate(mesh,-3.96,-1.966,0,1.04,.641,.528)
    coil(mesh,-4.053,-1.966,.533,.220,.86)
    # A split length of canvas, tied around its batten, ready to be checked at the rack.
    for x,y,r in ((-2.98,-1.847,.155),(-2.59,-1.969,.119)):
        rod(mesh,(x,y-.406,r),(x+.135,y+.379,r),r,CLOTH,20)
        rod(mesh,(x-.005,y-.43,r),(x+.008,y-.395,r),r*.42,OAK,16)
        rod(mesh,(x+.035,y-.208,r),(x+.049,y-.144,r),r+.009,HEMP,20)


def exposed_stretcher(mesh, x):
    # A reversed flat partly withdrawn from the rack, with the canvas tacked
    # to its back. Keep the front flush with the rack's collision envelope.
    y = .616
    mesh.box((x+.106,y,1.303),(.036,1.22,2.286),CLOTH,bevel=.005)
    for side in (-1,1):
        yy=y+side*.576
        mesh.box((x+.169,yy,1.305),(.105,.077,2.29),OAK,bevel=.007,grain_axis=2)
        for k in range(9):
            z=.265+k*.258
            rod(mesh,(x+.208,yy,z),(x+.231,yy,z),.012,BRASS,8)
        for z in (.218,2.382):
            mesh.box((x+.239,yy-side*.056,z),(.026,.169,.055),IRON,bevel=.005)
            for s in (-1,1):
                rod(mesh,(x+.238,yy-side*.049+s*.056,z),(x+.269,yy-side*.049+s*.056,z),.011,STEEL,8)
    for z in (.212,1.246,2.388):
        mesh.box((x+.168,y,z),(.088,1.088,.081),OAK,bevel=.006,grain_axis=1)
    for sign,low,high in ((1,.249,1.222),(-1,1.277,2.355)):
        beam(mesh,(x+.178,y-sign*.539,low),(x+.178,y+sign*.537,high),
             .062,.071,OAK,bevel=.006,grain_axis=2)
    tube(mesh,[(x+.215,y-.136,1.25),(x+.285,y-.105,1.172),
               (x+.289,y+.102,1.176),(x+.215,y+.133,1.25)],.016,HEMP,10)
    for v in (-.131,.131):
        mesh.box((x+.234,y+v,1.245),(.041,.046,.062),IRON,bevel=.007)


def case_furniture(mesh, center, size):
    front = center.x-size.x*.5
    y = center.y
    # Twin draw latches bridge the opening seam. The shallow corner caps
    # sit below the lid so the authored standing surface stays unchanged.
    for side in (-1,1):
        for z in (.075,.729):
            mesh.box((front-.013,y+side*.687,z),(.044,.207,.106),IRON,bevel=.010)
            for v in (.634,.756):
                rod(mesh,(front-.019,y+side*v,z),(front-.041,y+side*v,z),.015,STEEL,8)
        v=y+side*.425
        mesh.box((front-.003,v,.672),(.054,.103,.201),IRON,bevel=.013)
        mesh.box((front-.034,v,.666),(.035,.065,.102),BRASS,bevel=.007)
        for z in (.64,.714):
            rod(mesh,(front-.052,v-.065,z),(front-.052,v+.065,z),.016,STEEL,10)
        rod(mesh,(front-.023,v,.595),(front-.042,v,.595),.012,BRASS,8)
        mesh.box((front+.002,v,.299),(.044,.055,.537),IRON,bevel=.006)
        for z in (.102,.459):
            rod(mesh,(front-.016,v,z),(front-.032,v,z),.011,STEEL,8)
        # Ferrules and pegs at the rope rail behind the case.
        for v in ((.79,1.18) if side<0 else (1.61,1.957)):
            rod(mesh,(4.687,v,1.777),(4.622,v,1.777),.057,BRASS,10)
            rod(mesh,(4.452,v,1.814),(4.437,v,1.864),.038,OAK,10)
    for z in (.062,.723):
        mesh.box((front,y,z),(.042,1.429,.035),IRON,bevel=.005)
