"""Close-view fittings and printed material shared by the opera house rooms."""

import math

import numpy as np
from mathutils import Vector


FINISHES = {
    "RoomStone": ("F5E9D7", 0, .43, "RoomStone", 0),
    "RoomBarMarble": ("FFF4EC", 0, .49, "RoomBarMarble", 0),
    "RoomAgedBrass": ("B89467", 1, .66, "", 0),
    "RoomPorcelain": ("F3EBDD", 0, .32, "RoomPorcelain", 0),
    "RoomNickel": ("CBCCC7", 1, .34, "", 0),
    "RoomPrint": ("FFFFFF", 0, .76, "RoomPrint", 0),
    "RoomEnamelCream": ("E9CDA6", 0, .45, "", 0),
    "RoomShade": ("E8C697", 0, .68, "", .91),
}
NORMAL_STRENGTH = {"RoomStone": .28, "RoomBarMarble": .24, "RoomPorcelain": .15}

# Compact 5x7 lettering for the in-world stationery. Headings and body copy share one atlas.
FONT = {
    "A": (14,17,17,31,17,17,17), "B": (30,17,17,30,17,17,30),
    "C": (14,17,16,16,16,17,14), "D": (30,17,17,17,17,17,30),
    "E": (31,16,16,30,16,16,31), "F": (31,16,16,30,16,16,16),
    "G": (14,17,16,23,17,17,15), "H": (17,17,17,31,17,17,17),
    "I": (31,4,4,4,4,4,31), "J": (7,2,2,2,18,18,12),
    "K": (17,18,20,24,20,18,17), "L": (16,16,16,16,16,16,31),
    "M": (17,27,21,21,17,17,17), "N": (17,25,21,19,17,17,17),
    "O": (14,17,17,17,17,17,14), "P": (30,17,17,30,16,16,16),
    "Q": (14,17,17,17,21,18,13), "R": (30,17,17,30,20,18,17),
    "S": (15,16,16,14,1,1,30), "T": (31,4,4,4,4,4,4),
    "U": (17,17,17,17,17,17,14), "V": (17,17,17,17,17,10,4),
    "W": (17,17,17,21,21,21,10), "X": (17,17,10,4,10,17,17),
    "Y": (17,17,10,4,4,4,4), "Z": (31,1,2,4,8,16,31),
    "0": (14,17,19,21,25,17,14), "1": (4,12,4,4,4,4,14),
    "2": (14,17,1,2,4,8,31), "3": (30,1,1,14,1,1,30),
    "4": (2,6,10,18,31,2,2), "5": (31,16,16,30,1,1,30),
    "6": (6,8,16,30,17,17,14), "7": (31,1,2,4,8,8,8),
    "8": (14,17,17,14,17,17,14), "9": (14,17,17,15,1,2,12),
    "-": (0,0,0,31,0,0,0), ".": (0,0,0,0,0,6,6),
    "/": (1,1,2,4,8,16,16), " ": (0,)*7,
}
PRINTS = (
    ("BOX OFFICE", "DRESS CIRCLE", "ROW C  SEAT 12"),
    ("COLLECTION", "UPPER CIRCLE", "ROW E  SEAT 08"),
    ("COAT REGISTER", "DATE  BAY  NO.", "03    B    41"),
    ("CLAIM CHECK", "CLOAKROOM", "03"),
    ("HOUSE PROGRAMME", "OVERTURE", "ACT I  /  ACT II"),
    ("ACT I", "SCENE 2", "RIGHT WING  PLACES"),
    ("ACT II", "SCENE 1", "COMPANY  STAND BY"),
    ("UPPER CIRCLE", "USHER REGISTER", "DOORS OPEN"),
    ("FACE POWDER", "DRESSING ROOM", "NO. 02"),
    ("CITRUS CORDIAL", "HOUSE CELLAR", "BOTTLE 03"),
    ("SCENIC STOCK", "RETURN TO RACK", "FLAT 02"),
    ("CLOAKROOM", "RECEIVED", "NO. 41"),
    ("ACT I", "INTERVAL", "STAND BY"),
    ("COMPANY", "PLACES", "LEFT WING"),
    ("EVENING SERVICE", "INTERVAL BUFFET", "TABLE 02"),
    ("SCENE 2", "MOON DROP", "LOWER AFTER CUE"),
)


def print_atlas(write):
    tile = 256
    rng = np.random.default_rng(44)
    board = np.empty((tile*4, tile*4, 3))
    yy, xx = np.mgrid[:tile, :tile]
    inks = ((.20,.115,.105),(.091,.154,.14),(.171,.13,.101))
    for index, lines in enumerate(PRINTS):
        row, col = divmod(index, 4)
        stock = np.array((.845,.791,.680))
        if index in (1, 5, 12):
            stock = np.array((.775,.814,.730))
        tone = rng.normal(0,.008,(tile,tile)) + .005*np.sin(xx*.31+yy*.16)
        paper = np.clip(stock[None,None,:]+tone[:,:,None],0,1)
        ink = inks[index%len(inks)]
        for offset in (13, 19):
            edge = (xx==offset)|(xx==tile-1-offset)|(yy==offset)|(yy==tile-1-offset)
            inset = (xx>=offset)&(xx<tile-offset)&(yy>=offset)&(yy<tile-offset)
            paper[edge&inset] = ink
        paper[152:154,30:226] = ink
        paper[65:67,30:226] = ink
        for k, (line, y) in enumerate(zip(lines, (183, 115, 82))):
            scale = 3 if k==0 and len(line)<=12 else 2
            left = (tile-(len(line)*6-1)*scale)//2
            for i, letter in enumerate(line):
                for dy,bits in enumerate(FONT[letter]):
                    for dx in range(5):
                        if bits & (1 << (4-dx)):
                            u = left+(i*6+dx)*scale
                            v = y+(6-dy)*scale
                            paper[v:v+scale,u:u+scale] = ink
        if index in (2, 7):
            for x in range(37,215,59):
                paper[27:59,x:x+2] = ink
            for y in (36,49,59):
                paper[y:y+1,33:222] = ink
        else:
            paper[40:44,75:181] = ink
        board[row*tile:(row+1)*tile,col*tile:(col+1)*tile] = paper
    write("RoomPrint", board)


def maps(write):
    print_atlas(write)
    size = 1024
    y,x = np.mgrid[:size,:size]/size
    tau = math.tau
    rng = np.random.default_rng(306)
    grain = rng.normal(0,.012,(size,size))
    cloud = (.53*np.sin(tau*(2*x+3*y)+.85*np.sin(2*tau*y))
             +.33*np.cos(tau*(4*x-3*y))+.14*np.sin(tau*(7*x+12*y)))
    pores = np.maximum(0,np.sin(tau*(119*x+71*y))*np.cos(tau*(89*x-53*y))-.78)
    fault=x*.79+y*1.42+.036*np.sin(tau*(3*x-2*y))+.025*cloud
    line=np.exp(-np.abs(np.sin(tau*fault))/.10)
    small=np.exp(-np.abs(np.sin(tau*(fault*1.92-.12*cloud+.173)))/.065)
    for key, stock, variation, smoothness, mineral in (
        ("RoomStone", (.812,.791,.755),.063,.51,.017*line-.013*small),
        ("RoomBarMarble", (.349,.194,.156),.046,.50,.123*line+.022*small),
        ("RoomPorcelain", (.908,.898,.871),.013,.66,np.zeros_like(cloud)),
    ):
        albedo=np.array(stock)+(cloud*variation+grain-pores*variation+mineral)[:,:,None]
        write(key,np.clip(albedo,0,1))
        relief=.048*cloud+(.16 if key=="RoomStone" else .060)*pores+grain
        du=(np.roll(relief,-1,1)-np.roll(relief,1,1))*.5
        dv=(np.roll(relief,-1,0)-np.roll(relief,1,0))*.5
        n=np.dstack((-du,-dv,np.ones_like(x)))
        write(key+"_N",n/np.linalg.norm(n,axis=2,keepdims=True)*.5+.5)
        write(key+"_Mask",np.dstack((np.zeros_like(x),np.ones_like(x),
              np.zeros_like(x),smoothness+.067*cloud-.044*pores)))


def print_piece(area, mesh, authored, part, center, width, height, tile, right, up,
                depth=.003, finish="RoomPrint", corner=.15):
    """Closed, chamfered sheet with separate front and edge UVs."""
    bm=mesh(area,part,finish)
    authored.add(bm)
    uvs=bm.loops.layers.uv.verify()
    p=Vector(center)
    u=Vector(right).normalized()
    v=Vector(up).normalized()
    n=u.cross(v)
    t=1-corner
    corners=((-1,-t),(-t,-1),(t,-1),(1,-t),(1,t),(t,1),(-t,1),(-1,t))
    rings=[[bm.verts.new(p+u*(x*width/2)+v*(y*height/2)-n*z)
            for x,y in corners] for z in (0,depth)]
    row,col,divisor=(0,0,1) if tile is None else (*divmod(tile,4),4)

    def face(verts, coords):
        f=bm.faces.new(verts)
        for loop in f.loops:
            x,y=coords[loop.vert]
            loop[uvs].uv=((col+x)/divisor,(row+y)/divisor)
    for ring in rings:
        face(ring,{vert:(.5+.485*x,.5+.485*y) for vert,(x,y) in zip(ring,corners)})
    for i in range(len(corners)):
        j=(i+1)%len(corners)
        verts=(rings[0][i],rings[0][j],rings[1][j],rings[1][i])
        face(verts,dict(zip(verts,((.039,.03),(.14,.03),(.14,.04),(.039,.04)))))


def basin(area, lathe, tube, x, y, z, size, spout_x):
    # Seat, swept lip and the inside of the glazed vessel form a single profile.
    section=((0,.54),(.014,.61),(.043,.82),(.079,.972),(.106,1),
             (.122,.988),(.131,.953),(.130,.891),(.121,.851),
             (.101,.81),(.077,.66),(.060,.45),(.056,.21),(.056,.08))
    lathe(area,"StudioRoomBasin","RoomPorcelain",x,y,
          [(z+h*size/.24,r*size) for h,r in section],36,smooth=True)
    drain=z+.056*size/.24
    lathe(area,"StudioRoomDrain","RoomNickel",x,y,
          [(drain-.004,.041),(drain+.003,.042),(drain+.008,.038),
           (drain+.008,.030),(drain+.005,.027)],24,smooth=True)
    lathe(area,"StudioRoomDrainInset","ScenicIron",x,y,
          [(drain+.002,.034),(drain+.006,.031)],20,smooth=True)
    for j in range(3):
        dy=(j-1)*.014
        tube(area,"StudioRoomDrainSlots","RoomNickel",[(x-.026,y+dy,drain+.006),
             (x+.026,y+dy,drain+.006)],.0035,6)
    lathe(area,"StudioRoomTapFoot","RoomNickel",spout_x,y,
          [(z,.044),(z+.008,.055),(z+.016,.055),(z+.026,.038),(z+.065,.029)],20,smooth=True)
    tube(area,"StudioRoomTap","RoomNickel",[(spout_x,y,z+.036),(spout_x,y,z+.174),
         (spout_x+.014,y,z+.216),(spout_x+.055,y,z+.236),(spout_x+.112,y,z+.229),
         (spout_x+.162,y,z+.210),(spout_x+.199,y,z+.175)],.0185,14)
    tube(area,"StudioRoomTapAerator","PatinatedTrim",[(spout_x+.184,y,z+.191),
         (spout_x+.205,y,z+.168)],.020,12)
    for dy in (-.116,.116):
        lathe(area,"StudioRoomValve","RoomNickel",spout_x+.027,y+dy,
              [(z,.035),(z+.015,.042),(z+.027,.034),(z+.062,.020),(z+.075,.022)],16,smooth=True)
        tube(area,"StudioRoomValveHandles","RoomNickel",[(spout_x+.027,y+dy-.047,z+.067),
             (spout_x+.027,y+dy+.047,z+.067)],.010,10)
        lathe(area,"StudioRoomValveButtons","RoomEnamelCream",spout_x+.027,y+dy,
              [(z+.073,.017),(z+.081,.015)],14,smooth=True)


def mirror(area, mesh, authored, tube, x, y, z, width, height):
    print_piece(area,mesh,authored,"StudioRoomWashroomMirror",(x,y,z),width,height,
                None,(0,1,0),(0,0,1),.010,"VanityMirrorPane",.05)
    low,high=y-width/2,y+width/2
    bottom,top=z-height/2,z+height/2
    q=width*.025
    r=height*.025
    pane=[(x,low+q,bottom),(x,high-q,bottom),(x,high,bottom+r),(x,high,top-r),
          (x,high-q,top),(x,low+q,top),(x,low,top-r),(x,low,bottom+r)]
    tube(area,"StudioRoomMirrorSeal","PatinatedTrim",
         [(x+.001,a,b) for _,a,b in pane+pane[:1]],.0065,8,frame=(1,0,0))


def cistern(area, box, tube, lathe, center, plate, end):
    x,y,z=center
    lathe(area,"StudioRoomCisternDownpipe","RoomNickel",x,y,
          [(z-.282,.025),(z-.263,.027),(z+.003,.027)],14,smooth=True)
    # The water feed has a separately cast elbow and a coupling at the tank.
    bottom=(x,y,z-.278)
    elbow=(x+(end[0]-x)*.24,y+(end[1]-y)*.24,z-.345)
    frame=(0,1,0) if abs(end[0]-x)>abs(end[1]-y) else (1,0,0)
    tube(area,"StudioRoomCisternElbow","RoomNickel",[bottom,elbow,end],
         .025,12,frame=frame)
    node=(x,y,z-.132)
    lathe(area,"StudioRoomCisternUnion","RoomNickel",node[0],y,
          [(node[2]-.025,.037),(node[2]+.029,.037)],10)
    tx,ty=plate
    box(area,"StudioRoomFlushEscutcheon","RoomNickel",(tx,ty,z+.222),
        (.078,.084,.083),bevel=.012)
    tube(area,"StudioRoomFlushLever","RoomNickel",[(tx,ty,z+.222),
         (tx-.075,ty,z+.226),(tx-.101,ty,z+.214)],.015,10)


def coat_counter(area, mesh, authored, lathe, tube):
    for i,(dx,dy) in enumerate(((-.143,-.036),(.010,.048),(.152,-.029))):
        x,y=-13.06+dx,7.35+dy
        lathe(area,"StudioRoomClaimTag","PatinatedTrim",x,y,
              [(1.120,.041),(1.125,.050),(1.143,.050),(1.150,.044)],8)
        print_piece(area,mesh,authored,"StudioRoomClaimLabel",(x,y,1.151),.066,.062,3,
                    (1,0,0),(0,1,0),.002)
        tube(area,"StudioRoomClaimCord","CloakBrown",[(x-.012,y+.035,1.148),
            (x-.020,y+.064,1.137),(x+.018,y+.083,1.124),(x+.045,y+.071,1.121)],.0042,8)
    for side in (-1,1):
        print_piece(area,mesh,authored,"StudioRoomCoatLedger",(-13.77+side*.108,7.432,1.146),
                    .183,.280,2 if side<0 else 11,(1,.080,0),(-.080,1,0))


def wicket(area, box, tube, mesh, authored, x):
    # The split lower railing leaves space above the transfer tray.
    for side in (-1,1):
        box(area,"StudioRoomWicketRailShoe","PatinatedTrim",(x+side*.970,1.399,1.362),
            (.085,.104,.081),bevel=.012)
        tube(area,"StudioRoomWicketLowerBar","PatinatedTrim",[(x+side*.215,1.400,1.356),
             (x+side*.374,1.398,1.359),(x+side*.975,1.397,1.363)],.020,10)
        for z in (1.159,2.068):
            for j in (2,3,4):
                tube(area,"StudioRoomWicketFerrules","PatinatedTrim",[(x+side*j*.159,1.396,z-.014),
                      (x+side*j*.159,1.396,z+.014)],.028,10)
        ga=x+side*.235
        for sheet in range(7):
            yaw=side*(.198+sheet*.006)
            right=(-math.cos(yaw),-math.sin(yaw),0)
            up=(math.sin(yaw),-math.cos(yaw),0)
            p=(ga+side*(sheet%3)*.0017,1.489+.0018*(sheet%2),1.136+sheet*.0023)
            print_piece(area,mesh,authored,"StudioRoomBoxOfficeTicket",p,.106,.172,
                        0 if x<13 else 1,right,up,.0018)
    for dy in (-.095,.095):
        box(area,"StudioRoomWicketTrayRim","RoomAgedBrass",(x,1.635+dy,1.177),
            (.293,.017,.026),bevel=.006)
    for dx in (-.143,.143):
        box(area,"StudioRoomWicketTraySide","RoomAgedBrass",(x+dx,1.635,1.176),
            (.018,.174,.024),bevel=.006)
    print_piece(area,mesh,authored,"StudioRoomBoxOfficeTicket",(x+.014,1.630,1.176),
                .112,.153,1 if x<13 else 0,(-.990,.138,0),(-.138,-.990,0))


def bottle_label(area, mesh, authored, x, y, z, height):
    bm=mesh(area,"StudioRoomBuffetBottleLabel","RoomPrint")
    authored.add(bm)
    uv=bm.loops.layers.uv.verify()
    samples=6
    rows=[]
    mapping={}
    for layer in (0,1):
        ends=[]
        for v,offset in enumerate((.126,.198)):
            radius=.069-.007*(offset-.063)/(height*.70-.063)
            radius+=.00145-layer*.00105
            ring=[]
            for i in range(samples+1):
                u=i/samples
                angle=(u-.5)*1.12
                vert=bm.verts.new((x+radius*math.sin(angle),y-radius*math.cos(angle),z+offset))
                ring.append(vert)
                mapping[vert]=((1.012+.976*u)/4,(2.012+.976*v)/4)
            ends.append(ring)
        rows.append(ends)
    front, back=rows

    def face(verts, edge=False):
        f=bm.faces.new(verts)
        edge_uv=((.257,.506),(.274,.506),(.274,.509),(.257,.509))
        for i,loop in enumerate(f.loops):
            loop[uv].uv=edge_uv[i] if edge else mapping[loop.vert]
    for i in range(samples):
        for low,high in (front,back):
            face((low[i],low[i+1],high[i+1],high[i]))
        for j in (0,1):
            face((front[j][i],front[j][i+1],back[j][i+1],back[j][i]),True)
    for i in (0,samples):
        face((front[0][i],front[1][i],back[1][i],back[0][i]),True)


def buffet(area, lathe, tube, box, mesh, authored):
    for i in range(3):
        x=19.437+i*.167
        lathe(area,"StudioRoomBuffetSaucer","RoomPorcelain",x,9.342,
              [(1.214,.046),(1.220,.071),(1.231,.072),(1.238,.064),
               (1.230,.041),(1.228,.017)],25,smooth=True)
        lathe(area,"StudioRoomBuffetCup","RoomPorcelain",x,9.341,
              [(1.229,.031),(1.237,.035),(1.255,.039),(1.283,.047),
               (1.304,.053),(1.310,.051),(1.308,.045),(1.292,.043),
               (1.268,.034),(1.250,.025),(1.248,.015)],24,smooth=True)
        tube(area,"StudioRoomBuffetCupHandle","RoomPorcelain",[(x+.044,9.343,1.287),
             (x+.066,9.344,1.286),(x+.071,9.344,1.274),(x+.059,9.344,1.258),
             (x+.039,9.344,1.251)],.007,9)
    for x,y in ((16.814,6.394),(20.965,7.124)):
        print_piece(area,mesh,authored,"StudioRoomBuffetMenu",(x+.108,y,1.082),
                    .116,.163,14,(1,0,0),(0,1,0),.004)
    for x in (17.16,19.35,21.52):
        for z in (1.32,1.87):
            box(area,"StudioRoomBackbarShelfChannel","PatinatedTrim",(x,10.256,z),
                (1.526,.022,.033),bevel=.007)


def gallery(area, box, tube, mesh, authored):
    print_piece(area,mesh,authored,"StudioRoomUsherRegister",(10.594,14.851,7.375),
                .252,.302,7,(.995,.087,0),(-.087,.995,0))
    for y in (18.542,20.019):
        # Plate mounted to the wood stile at the end of the hanger bar.
        box(area,"StudioRoomWardrobeRailBracket","PatinatedTrim",(7.506,y,4.934),
            (.149,.085,.086),bevel=.012)
        tube(area,"StudioRoomWardrobeRailFasteners","RoomNickel",[(7.581,y,4.928),
             (7.597,y,4.928)],.011,8)
    print_piece(area,mesh,authored,"StudioRoomAnteroomProgramme",(8.90,19.897,3.736),
                .219,.279,4,(.973,.232,0),(-.232,.973,0),.006)


def backstage(area, mesh, authored):
    print_piece(area,mesh,authored,"StudioRoomVanityPowderLabel",(4.339,60.346,1.709),
                .116,.101,8,(1,0,0),(0,1,0))
    for x,y in ((3.885,60.249),(5.443,60.405),(6.659,60.398)):
        print_piece(area,mesh,authored,"StudioRoomVanityFlaconLabel",(x,y-.059,1.785),
                    .059,.047,8,(1,0,0),(0,0,1),.003)
    for x,z,tag in ((9.065,2.590,5),(9.805,2.590,15),(9.058,2.147,6),(9.806,2.140,13)):
        print_piece(area,mesh,authored,"StudioRoomCueNotices",(x,60.658,z),
                    .502,.284,tag,(1,0,0),(0,0,1),.006)


def store_fixture(area,lathe,tube,mesh,authored):
    print_piece(area,mesh,authored,"StudioRoomStoreStockCard",(-11.949,58.89,1.53),
                .207,.273,10,(0,1,0),(.121,0,1),.006)
    for x,y in ((-9.68,58.81),(-5.58,57.413)):
        lathe(area,"StudioRoomStoreCageRim","BackstageSteel",x,y,
              [(3.844,.136),(3.855,.141),(3.875,.134)],22,smooth=True)
        for i in range(6):
            a=math.tau*i/6
            dx,dy=math.cos(a),math.sin(a)
            tube(area,"StudioRoomStoreCageRibs","BackstageSteel",[(x+dx*.131,y+dy*.131,3.860),
                 (x+dx*.136,y+dy*.136,3.945),(x+dx*.104,y+dy*.104,4.074)],.009,8)
