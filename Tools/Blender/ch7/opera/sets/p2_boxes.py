"""包厢内窗套、绒帘与工作台。开口和玻璃仍由 Unity 装配。"""
import math

from geometry import WALLS, xyz
from interiors import CLOTH, EDGE, GILT, WALNUT, horizontal_lathe, lathe

BRASS = "RoomAgedBrass"


def return_curtain(mesh, x, u, bottom, top, sign, side, width):
    # Closed, gathered velvet with a woven gold band following the folds.
    verts, faces, mats, uv = [], [], [], []
    heights = (0,.031,.32,.355,.379,.412,.7,1)
    count = 16
    for h in heights:
        pinch = math.exp(-((h-.365)/.14)**2)
        for i in range(count+1):
            t = i/count
            wave = math.cos(t*math.tau*3+h*.43)
            inset = .086+.024*wave+.015*math.sin(math.pi*h)
            offset = width*(t*(1-.4*pinch)+.24*pinch)
            verts.append((x-sign*inset,u+side*offset,bottom+(top-bottom)*h+.012*wave*(1-h)))
    n = count+1
    m = len(verts)
    verts.extend((a+sign*.055,b,c) for a,b,c in verts[:m])
    for j in range(len(heights)-1):
        for i in range(count):
            a = j*n+i
            face = (a,a+1,a+1+n,a+n)
            if sign*side>0:
                face = face[::-1]
            faces.extend([face,tuple(m+k for k in face[::-1])])
            mats.extend([GILT if j in (0,3) else CLOTH,CLOTH])
    rim = list(range(n))+list(range(n+n-1,m,n))+list(range(m-2,m-n-1,-1))+list(range(m-2*n,0,-n))
    if sign*side>0:
        rim.reverse()
    for a,b in zip(rim,rim[1:]+rim[:1]):
        faces.append((b,a,m+a,m+b))
        mats.append(CLOTH)
    for face in faces:
        uv.append([((verts[k][1]+(.05 if k>=m else 0))/.5,(verts[k][2]+(.02 if k>=m else 0))/.65)
                   for k in face])
    mesh.append(verts,faces,uv,mats,[True]*len(faces))


def casing(mesh, room, window):
    axis,sign = WALLS[window["wall"]]
    half = xyz(room["size"])/2
    u,r = window["offset"],window["width"]/2
    base = window["elevation"]
    crown = base+window["height"]
    work = room["roomId"]=="Room_LOGE13"
    def block(along,z,inset,w,h,d,mat,bevel=.004):
        a = sign*(half[axis]-inset)
        mesh.box((a,along,z) if not axis else (along,a,z),
                 (d,w,h) if not axis else (w,d,h),mat,bevel=bevel,
                 grain_axis=(1-axis if w>h else 2) if mat==WALNUT else None)
    span = min(r+.203,half[1-axis]-abs(u)-.012)
    # Keep the two short partition sills out of the passage between boxes.
    block(u,base-.149,.049,2*span,.079,.095 if axis else .178,WALNUT,.012)
    block(u,base-.166,.095 if axis else .136,2*span-.029,.013,.015,GILT,.002)
    block(u,crown+.169,.039,2*span,.115,.113,EDGE,.007)
    block(u,crown+.235,.073,2*span,.029,.122,GILT)
    block(u,crown+.277,.037,2*span,.063,.156,WALNUT,.007)
    for side in (-1,1):
        room_left = half[1-axis]-r-u*side
        width = min(.115,room_left-.119)
        if width<.02:
            continue
        j = u+side*(r+.107+width/2)
        block(j,(base+crown)/2,.026,width,crown-base+.212,.101,WALNUT,.006)
        block(j,(base+crown)/2,.076,min(.014,width*.38),crown-base+.17,.018,GILT,.002)
        if width>.08:
            for z in (base-.055,crown+.055):
                block(j,z,.071,width+.021,.094,.078,EDGE,.006)
                block(j,z,.112,.068,.061,.014,GILT,.004)
        if not work and axis==0 and room_left>.32:
            return_curtain(mesh,sign*half.x,u+side*(r+.166),base-.048,crown+.131,
                           sign,side,min(.214,room_left-.203))
    if axis==0:
        # A fan-shaped keystone above the working opening.
        for k in range(-3,4):
            block(u+.039*k,crown+.157,.109,.024,.055+.013*(3-abs(k)),.034,GILT,.004)


def optics(mesh,x,y):
    # Eyepieces point into the room, along -X. The optical axis matches spectator_set.
    for u in (-.057,.047):
        origin = (x-.027,y+u,.7506)
        horizontal_lathe(mesh,origin,180,[(.051,.028),(.057,.031),(.062,.031),(.065,.026)],BRASS)
        horizontal_lathe(mesh,origin,180,[(.064,.021),(.067,.019)],"M1bLens")
        horizontal_lathe(mesh,origin,180,[(-.050,.028),(-.043,.030),(-.040,.029)],BRASS)
    lathe(mesh,(x-.027,y-.005,.758),[(0,.012),(.013,.016),(.024,.016),(.027,.012)],BRASS,16)
    for h,r in ((.055,.061),(.527,.062),(.625,.191)):
        lathe(mesh,(x,y,h),[(0,r-.004),(.004,r),(.012,r),(.015,r-.004)],GILT,24)


def drawers(mesh,block):
    x,y,z = xyz(block["center"])
    w,d,h = xyz(block["size"])
    front = y-d/2
    columns = 2 if block["id"]=="RACK13" else 1
    for col in range(columns):
        u = x+(col-(columns-1)/2)*(w-.18)/columns
        for j in range(3):
            height = (h-.33)/3
            mid = .142+(j+.5)*height
            width = (w-.18)/columns-.014
            mesh.box((u,front+.002,mid),(width,.041,height-.013),WALNUT,bevel=.009,grain_axis=0)
            mesh.box((u,front-.020,mid),(.173,.014,.066),EDGE,bevel=.005)
            mesh.box((u,front-.035,mid),(.119,.034,.018),BRASS,bevel=.004)
            for s in (-1,1):
                mesh.box((u+s*.055,front-.015,mid),(.022,.048,.035),BRASS,bevel=.004)
    mesh.box((x,front-.001,h-.064),(w-.061,.019,.018),GILT,bevel=.003)


def build(buffers, room, config, origin, sources):
    shell = buffers["shell"]
    for window in room["windows"]:
        casing(shell,room,window)
    if "spectatorTable" in config:
        optics(shell,*config["spectatorTable"])
    for block in room.get("fixtures",[]):
        if block["id"] in ("LEDGE13","RACK13"):
            drawers(shell,block)
