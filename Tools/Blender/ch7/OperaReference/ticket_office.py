"""Furniture and work lighting behind the two east-annex ticket windows."""

import math

import numpy as np

from room_finish import FONT, print_piece


FINISHES = {
    "TicketCabinetWalnut": ("ECD9BC", 0, .55, "TicketCabinetWalnut", 0),
    "TicketCabinetBacking": ("B9A38C", 0, .67, "TicketCabinetWalnut", 0),
    "TicketDeskLeather": ("5A4735", 0, .69, "TicketBookcloth", 0),
    "TicketClaret": ("995458", 0, .63, "TicketBookcloth", 0),
    "TicketMoss": ("747E65", 0, .65, "TicketBookcloth", 0),
    "TicketUmber": ("97744F", 0, .64, "TicketBookcloth", 0),
    "TicketPageBlock": ("F1DFC0", 0, .75, "TicketPageBlock", 0),
    "TicketOfficePrint": ("FFFFFF", 0, .74, "TicketOfficePrint", 0),
    "TicketLampEnamel": ("43604E", .17, .34, "", 0),
    "TicketLampIvory": ("F3DDAC", 0, .57, "", .49),
}

NORMAL_STRENGTH = {"TicketCabinetWalnut": .22}

STOCK_LABELS = (
    ("STALLS", "VOL. III"), ("CIRCLE", "VOL. II"),
    ("BALCONY", "VOL. I"), ("COLLECT", "NO. 07"),
    ("DAY BOOK", "NO. 03"), ("RETURNS", "NO. 04"),
    ("HOUSE", "VOL. V"), ("SALES", "NO. 12"),
    ("TICKET STOCK", "STALLS"), ("COLLECTION", "PREPAID"),
    ("DAY SALES", "WINDOW I"), ("RETURNS", "WINDOW II"),
)
LEDGER_FINISHES = ("TicketClaret", "TicketUmber", "TicketMoss", "TicketUmber")


def lettering(sheet, caption, u, v, scale, ink):
    for i, glyph in enumerate(caption):
        for row, bits in enumerate(FONT[glyph]):
            for column in range(5):
                if bits & (1 << (4-column)):
                    x = u+(i*6+column)*scale
                    y = v+(6-row)*scale
                    sheet[y:y+scale, x:x+scale] = ink


def maps(write):
    size = 512
    y, x = np.mgrid[:size,:size]
    rng = np.random.default_rng(713)
    weave = .033*np.sin(math.tau*x/8)*np.sin(math.tau*y/8)
    dye = .018*np.cos(math.tau*(x-2*y)/size)+rng.normal(0,.009,(size,size))
    write("TicketBookcloth", .78+weave+dye)
    grain = rng.normal(0,.013,(size,size))
    leaf = .075*np.sin(math.tau*(y+.19*np.sin(math.tau*x/size))/9)**10
    write("TicketPageBlock", .86-leaf-grain)

    frequency = np.fft.fftfreq(size)
    source = np.fft.fft2(rng.standard_normal((size,size)))
    across,along = frequency[None,:],frequency[:,None]

    def band(width, length):
        field = np.fft.ifft2(source*np.exp(-(width*across)**2-(length*along)**2)).real
        return np.tanh(field/field.std()*.63)

    figure = band(27,83)
    grain = band(2.7,51)
    pores = band(1.15,7.1)
    flow = x/size+.018*figure+.004*np.sin(math.tau*y/size)
    fibres = .035*figure+.016*grain+.008*np.cos(61*math.tau*flow)
    walnut = np.array((.492,.326,.227)) + fibres[...,None]
    write("TicketCabinetWalnut",walnut)
    relief = .056*grain+.025*pores
    du = (np.roll(relief,-1,1)-np.roll(relief,1,1))*.5
    dv = (np.roll(relief,-1,0)-np.roll(relief,1,0))*.5
    normal = np.dstack((-du,-dv,np.ones_like(x)))
    write("TicketCabinetWalnut_N",normal/np.linalg.norm(normal,axis=2,keepdims=True)*.5+.5)
    write("TicketCabinetWalnut_Mask",np.dstack((np.zeros_like(x),np.ones_like(x),
          np.zeros_like(x),.465+.044*figure+.024*pores)))

    tile = 256
    atlas = np.empty((4*tile,4*tile,3))
    r, c = np.mgrid[:tile,:tile]
    brown = (.19,.104,.081)
    green = (.17,.228,.154)
    for index in range(16):
        row, column = divmod(index,4)
        stock = (.80,.714,.572) if index < 12 else (.89,.835,.698)
        if index % 4 == 2:
            stock = (.743,.77,.663)
        fibres = rng.normal(0,.010,(tile,tile))+.006*np.sin(c*.51+r*.21)
        page = np.array(stock)[None,None,:]+fibres[...,None]
        ink = brown if index % 3 else green
        if index < 12:
            for offset in (11,16):
                border = ((c == offset)|(c == tile-1-offset)|(r == offset)|(r == tile-1-offset))
                page[border&(c>=offset)&(c<tile-offset)&(r>=offset)&(r<tile-offset)] = ink
            for text, line in zip(STOCK_LABELS[index],(149,85)):
                scale = 3 if len(text) < 11 else 2
                lettering(page,text,(tile-len(text)*6*scale)//2,line,scale,ink)
        else:
            for v in range(43,177,17):
                page[v:v+1,22:234] = (.48,.395,.27)
            for u in (22,83,145,232):
                page[39:177,u:u+1] = (.51,.403,.322)
            lettering(page,("DAY SALES","RESERVATIONS","COLLECTION","RETURNS")[index-12],24,212,3,ink)
            lettering(page,"NO.  ROW   SEAT",25,184,2,ink)
            for j in range(6):
                v = 154-j*17
                lettering(page,f"{31+j+index}",32,v,1,ink)
                lettering(page,f"{2+j//2}",91,v,1,ink)
                lettering(page,f"{8+j if index%2 else 23-j}",157,v,1,ink)
                page[v:v+1,185:214-j] = (.35,.29,.23)
        atlas[row*tile:(row+1)*tile,column*tile:(column+1)*tile] = page
    write("TicketOfficePrint",atlas)


def plaque(area, mesh, authored, part, x, y, z, width, height, tile):
    print_piece(area,mesh,authored,part,(x,y,z),width,height,tile,
                (-1,0,0),(0,0,1),depth=.0017,finish="TicketOfficePrint",corner=.16)


def upright_book(area, box, lathe, mesh, join_rings, authored, x, shelf, width, height, front, finish, number):
    depth = .150 if height < .213 else .179
    y = front-depth/2
    z = shelf+height/2+.0008
    box(area,"StudioTicketLedgerPages","TicketPageBlock",(x,y-.004,z),
        (width-.013,depth-.012,height-.016),bevel=.003)
    # Boards sit just proud of the leaves and end at the rounded binding.
    for side in (-1,1):
        box(area,"StudioTicketLedgerBoards",finish,(x+side*(width/2-.003),y-.006,z),
            (.0065,depth-.009,height),bevel=.00125)
    r = width*.5
    y_spine = front-.018
    lower,upper = z-height/2,z+height/2
    lathe(area,"StudioTicketLedgerSpines",finish,x,y_spine,[
          (lower+.003,r*.91),(lower+.007,r),
          (upper-.007,r),(upper-.003,r*.91)],16,smooth=True)
    for fraction in (.115,.835):
        h = z+(fraction-.5)*height
        box(area,"StudioTicketLedgerBands","RoomAgedBrass",(x,y_spine+r-.004,h),
            (width*.45,.010,.006),bevel=.0012)
    if number is None:
        return
    bm = mesh(area,"StudioTicketLedgerLabels","TicketOfficePrint")
    previous = set(bm.faces)
    authored.add(bm)
    uv = bm.loops.layers.uv.verify()
    row,col = divmod(number,4)
    labels = {}
    rings = []
    h = z+.157*height
    for k in range(7):
        u = k/6
        angle = (.5-u)*1.26
        ring = []
        for j,(v,radius) in enumerate(((0,r-.0012),(0,r+.0008),(1,r+.0008),(1,r-.0012))):
            vert = bm.verts.new((x+radius*math.sin(angle),
                                 y_spine+radius*math.cos(angle),h+(v-.5)*height*.218))
            labels[vert] = (u,v,j)
            ring.append(vert)
        rings.append(ring)
    join_rings(bm,rings,True)
    for face in bm.faces:
        if face in previous:
            continue
        values = [labels[vert] for vert in face.verts]
        edge = len({value[0] for value in values})==1 or len({value[1] for value in values})==1
        for loop in face.loops:
            u,v,j = labels[loop.vert]
            if edge:
                if len({value[0] for value in values})==1:
                    u = .027+.027*(j in (1,2))
                else:
                    v = .027+.027*(j in (1,2))
            loop[uv].uv = ((col+.031+.938*u)/4,(row+.031+.938*v)/4)
        face.smooth = not edge


def horizontal_books(area, box, mesh, authored, x, y, surface, number, count):
    for i in range(count):
        finish = LEDGER_FINISHES[(number+i)%len(LEDGER_FINISHES)]
        yaw = (.041,-.028,.068)[i%3]
        width = .239-.012*i
        height = .036
        z = surface+.009+height*(i+.5)
        box(area,"StudioTicketLedgerPackets",finish,(x+.011*i,y,z),
            (width,.174,height),yaw,bevel=.005)
        box(area,"StudioTicketLedgerPacketEdges","TicketPageBlock",(x+.011*i,y+.018,z),
            (width-.020,.154,.024),yaw,bevel=.0026)
        if i==count-1:
            print_piece(area,mesh,authored,"StudioTicketPacketLabels",(x+.012*i,y,z+.021),
                        .125,.081,number,(-1,0,0),(0,-1,0),depth=.0017,
                        finish="TicketOfficePrint")


def ledger_cabinet(area, box, tube, lathe, mesh, join_rings, authored, rng):
    x_center = 13.02
    # Fit the original shelving depth. The work aisle edge stays at y=0.288.
    for x in (10.895,x_center,15.145):
        box(area,"StudioTicketCabinetStiles","TicketCabinetWalnut",(x,.154,1.358),
            (.068,.255,1.929),bevel=.012)
        box(area,"StudioTicketCabinetStileBeads","TicketCabinetWalnut",(x,.284,1.358),
            (.043,.010,1.885),bevel=.0028)
    for height, thickness in ((.448,.124),(2.310,.107),(2.373,.045)):
        box(area,"StudioTicketCabinetEnds","TicketCabinetWalnut",(x_center,.156,height),
            (4.308,.266,thickness),bevel=.014)
    cabinets = (11.9575,14.0825)
    for bay, center in enumerate(cabinets):
        box(area,"StudioTicketCabinetBack","TicketCabinetBacking",(center,.051,1.397),
            (2.066,.035,1.792),bevel=.004)
        for shelf_index, level in enumerate((.601,1.030,1.440,1.870)):
            box(area,"StudioTicketShelfBoards","TicketCabinetWalnut",(center,.175,level),
                (2.077,.218,.047),bevel=.0075)
            box(area,"StudioTicketShelfNosing","TicketCabinetWalnut",(center,.278,level+.002),
                (2.055,.022,.032),bevel=.0058)
            for x in (center-.969,center+.969):
                plate = [(x,.089,level-.082),(x,.118,level-.052),(x,.222,level-.027)]
                tube(area,"StudioTicketShelfBrackets","RoomAgedBrass",plate,.009,9,frame=(1,0,0))
            surface = level+.0235
            if shelf_index == 0:
                for index, offset in enumerate((-.691,0,.691)):
                    x = center+offset
                    box(area,"StudioTicketArchiveDrawers","TicketCabinetWalnut",(x,.156,.784),
                        (.675,.244,.296),bevel=.013)
                    box(area,"StudioTicketArchiveDrawerInsets","TicketCabinetWalnut",(x,.264,.784),
                        (.601,.024,.217),bevel=.010)
                    box(area,"StudioTicketArchiveEscutcheons","RoomAgedBrass",(x,.280,.808),
                        (.124,.008,.048),bevel=.0027)
                    plaque(area,mesh,authored,"StudioTicketArchiveLabels",x,.285,.808,
                           .106,.031,8+(bay*2+index)%4)
                    tube(area,"StudioTicketArchiveBails","RoomAgedBrass",[
                        (x-.055,.270,.753),(x-.046,.282,.739),(x,.286,.732),
                        (x+.046,.282,.739),(x+.055,.270,.753)],.0065,10,frame=(0,1,0))
                continue
            for group, start in enumerate((-.865,-.230,.433)):
                cursor = center+start
                if shelf_index==1 and group==1:
                    x = center+.015
                    for row in range(2):
                        z = surface+.061+row*.119
                        box(area,"StudioTicketStockDrawers","TicketCabinetWalnut",(x,.168,z),
                            (.504,.225,.114),bevel=.0065)
                        box(area,"StudioTicketStockBezels","RoomAgedBrass",(x,.281,z+.004),
                            (.119,.009,.039),bevel=.003)
                        plaque(area,mesh,authored,"StudioTicketStockLabels",x,.2864,z+.004,
                               .104,.028,8+2*bay+row)
                        tube(area,"StudioTicketStockPulls","RoomAgedBrass",[
                            (x-.048,.277,z-.033),(x-.036,.283,z-.040),
                            (x+.036,.283,z-.040),(x+.048,.277,z-.033)],.0048,10,frame=(0,1,0))
                    continue
                if (shelf_index+group+bay)%4==0:
                    horizontal_books(area,box,mesh,authored,cursor+.149,.160,surface,
                                     (bay+shelf_index+group)%8,3)
                    continue
                for i in range(5 + (group+bay)%2):
                    width = float(rng.uniform(.047,.086))
                    height = float(rng.uniform(.179,.304))
                    front = min(.263,.251+float(rng.uniform(-.018,.016))-max(0,width*.5-.018))
                    finish = LEDGER_FINISHES[(2*bay+shelf_index+group+i)%len(LEDGER_FINISHES)]
                    upright_book(area,box,lathe,mesh,join_rings,authored,cursor+width/2,surface,width,
                                 height,front,finish,(bay*3+i)%8 if i not in (1,4) else None)
                    cursor += width+float(rng.uniform(.006,.015))


def open_ledger(area, box, tube, mesh, join_rings, authored, x, y, top, index):
    box(area,"StudioTicketOpenBinder","TicketClaret" if index%2==0 else "TicketMoss",
        (x,y,top+.009),(.369,.216,.018),bevel=.008)
    bm = mesh(area,"StudioTicketOpenLeaves","TicketOfficePrint")
    prev = set(bm.faces)
    uv = bm.loops.layers.uv.verify()
    authored.add(bm)
    chart = {}
    for side in (-1,1):
        rings = []
        row, col = divmod(12+2*index+(side>0),4)
        for i in range(11):
            t = i/10
            dx = side*(.006+.167*t)
            lift = .012*math.exp(-((t-.16)/.205)**2)+.008*t**4
            z = top+.030+lift
            coords = ((y-.101,z-.010,1),(y+.100,z-.010,0),
                      (y+.100,z,0),(y-.101,z,1))
            loop = []
            for j,(depth,height,v) in enumerate(coords):
                vert = bm.verts.new((x+dx,depth,height))
                chart[vert] = (row,col,t if side<0 else 1-t,v,j)
                loop.append(vert)
            rings.append(loop)
        join_rings(bm,rings,True)
    for face in bm.faces:
        if face in prev:
            continue
        top_face = all(chart[vert][4]>1 for vert in face.verts)
        for loop in face.loops:
            row,col,u,v,j = chart[loop.vert]
            if not top_face:
                if len({chart[vert][2] for vert in face.verts})<2:
                    u = v*.22
                    v = .966+j*.006
                elif len({chart[vert][3] for vert in face.verts})<2:
                    v = .966+j*.006
                else:
                    v = .966+v*.023
            loop[uv].uv = ((col+.03+.94*u)/4,(row+.03+.94*v)/4)
        face.smooth = top_face
    tube(area,"StudioTicketLedgerGutter","TicketUmber",
         [(x,y-.099,top+.031),(x,y+.099,top+.031)],.0043,9,frame=(1,0,0))


def cashier_lamp(area, box, tube, lathe, light, mesh, join_rings, x, y, target):
    lathe(area,"StudioTicketLampFoot","RoomAgedBrass",x,y,
          [(1.139,.047),(1.146,.058),(1.159,.057),(1.169,.039),(1.180,.030)],20,smooth=True)
    tube(area,"StudioTicketLampStem","RoomAgedBrass",
         [(x,y,1.176),(x,y,1.437),(x,y-.024,1.530),
          (x-.034,y-.046,1.572),(x-.057,y-.046,1.580)],.012,12,frame=(0,1,0))
    shade = mesh(area,"StudioTicketLampShade","TicketLampEnamel")
    profile = ((-.056,1.553),(-.067,1.564),(-.069,1.586),(-.058,1.609),
               (-.035,1.626),(-.010,1.633),(.018,1.630),(.045,1.617),
               (.061,1.599),(.066,1.576),(.057,1.553))
    rings = []
    for dx, scale in ((-.137,.75),(-.127,.91),(-.105,1.0),(.105,1.0),(.127,.91),(.137,.75)):
        rings.append([shade.verts.new((x-.116+dx,y-.050+depth*scale,
                   1.553+(h-1.553)*scale)) for depth,h in profile])
    join_rings(shade,rings,True)
    for ring in rings:
        for vert in ring:
            for face in vert.link_faces:
                face.smooth = len(face.verts)==4
    box(area,"StudioTicketLampInnerLip","RoomAgedBrass",(x-.116,y-.049,1.550),
        (.254,.125,.019),bevel=.008)
    box(area,"StudioTicketLampLiner","TicketLampIvory",(x-.116,y-.053,1.539),
        (.224,.095,.015),bevel=.006)
    light("TicketDeskWorkLight",(x-.116,y-.044,1.526),22,(1,.900,.764),.20,1.15,
          target=target,unity=.67,angle=76)


def build(area, box, tube, lathe, light, mesh, join_rings, authored):
    ledger_cabinet(area,box,tube,lathe,mesh,join_rings,authored,np.random.default_rng(1562))
    for index, x in enumerate((11.95,14.25)):
        # Rear hardware and writing surface fit within the original counter overhang.
        box(area,"StudioTicketWorktops","TicketCabinetWalnut",(x-.12,1.011,1.139),
            (1.301,.328,.014),bevel=.005)
        box(area,"StudioTicketWritingPads","TicketDeskLeather",(x-.10,1.010,1.149),
            (.515,.256,.011),bevel=.005)
        open_ledger(area,box,tube,mesh,join_rings,authored,x-.12,.982,1.155,index)
        box(area,"StudioTicketClerkDrawers","TicketCabinetWalnut",(x-.09,.889,.950),
            (.862,.097,.118),bevel=.011)
        for shift in (-.214,.214):
            dx = x+shift-.09
            tube(area,"StudioTicketClerkDrawerPulls","RoomAgedBrass",
                 [(dx-.059,.854,.953),(dx-.045,.830,.946),(dx+.045,.830,.946),
                  (dx+.059,.854,.953)],.007,9)
        cashier_lamp(area,box,tube,lathe,light,mesh,join_rings,x+.455,.974,
                     (x+.01,.975,1.158))
        for j in range(4):
            p = (x-.475+j*.006,.943+j*.003,1.149+j*.0032)
            print_piece(area,mesh,authored,"StudioTicketDeskSlips",p,.167,.104,
                        (j+2*index)%8,(-1,.116,0),(-.116,-1,0),depth=.0019,
                        finish="TicketOfficePrint")
        tube(area,"StudioTicketDipPens","PatinatedTrim",
             [(x-.478,.974,1.165),(x-.319,1.022,1.165)],.0043,9)
        tube(area,"StudioTicketPenNib","RoomAgedBrass",
             [(x-.467,.977,1.165),(x-.493,.969,1.165)],.0034,8)
        light("TicketArchiveWash",(x-.22,.700,2.393),35,(1,.905,.789),.49,2.16,
              target=(x-.10,.184,1.287),unity=1.04,angle=83)
