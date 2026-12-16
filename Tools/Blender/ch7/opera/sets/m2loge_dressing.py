"""包厢陈设。席位和布置坐标分别由各房配置指定。"""
import math

from geometry import WALLS, xyz
from interiors import GILT, WALNUT, horizontal_lathe, lathe

BRASS = "RoomAgedBrass"
PAPER = "M2LogePaper"
LEATHER = "M2LogeLeather"
FABRIC = "M2LogeSilk"
WOOL = "M2LogeWool"
LENS = "M2LogeLens"
PORCELAIN = "M2LogePorcelain"
CEILING = "M2LogeCeiling"


def placement(origin, degrees):
    x, y, z = origin
    angle = math.radians(degrees)
    c, s = math.cos(angle), math.sin(angle)

    def transform(p):
        return (x + c*p[0] - s*p[1], y + s*p[0] + c*p[1], z + p[2])
    return transform


def pedestal(mesh, xy, radius, height):
    x, y = xy
    rings = [(0, .75), (.019, .79), (.038, .68), (.061, .45),
             (.106, .29), (height*.49, .19), (height-.169, .25),
             (height-.104, .42), (height-.062, .84),
             (height-.041, 1), (height-.019, 1), (height, .96)]
    lathe(mesh, (x, y, .0006), [(z, r*radius) for z, r in rings], WALNUT, sides=32)
    lathe(mesh, (x, y, height-.027), [(0, radius*.997), (.009, radius*1.003),
                                     (.012, radius*.991)], GILT, sides=32)
    return (x, y, height+.0006)


def leaf(mesh, base, size, yaw, cover=None, opened=False):
    place = placement(base, yaw)
    w, length = size
    if cover:
        mesh.box((0, 0, .004), (w+.014, length+.012, .012), cover, bevel=.004, transform=place)
    if opened:
        for side in (-1,1):
            # 书脊两侧的纸沿外缘抬起，仍保留合拢的断口。
            mesh.box((side*w*.24, 0, .014), (w*.461, length, .017),
                     PAPER, bevel=.004, transform=lambda p: place((p[0], p[1], p[2]+abs(p[0])*.09)))
    else:
        mesh.box((0,0,.012), (w,length,.014), PAPER, bevel=.003, transform=place)


def pleated_fan(mesh, base, radius, yaw):
    place = placement(base, yaw)
    spread = 104
    angles = [math.radians(-spread/2+i*spread/16) for i in range(17)]
    rim = [(math.cos(a)*radius, math.sin(a)*radius) for a in angles]
    inner = [(x*.25, y*.25) for x,y in rim]
    outline = rim + inner[::-1]
    count = len(outline)
    vertices = [place((x,y,.019+x*.095+.009*(i % 2)-depth))
                for depth in (0,.004) for i,(x,y) in enumerate(outline)]
    faces = [(i,i+1,count-2-i,count-1-i) for i in range(16)]
    faces += [tuple(count+k for k in face[::-1]) for face in faces]
    faces += [(i,count+i,count+(i+1)%count,(i+1)%count) for i in range(count)]
    mesh.part(vertices, faces, FABRIC, uv_scale=.23)
    for a in angles[::2]:
        start, tip = radius*.24, radius*.87
        transform = lambda p: place((p[0]*math.cos(a)-p[1]*math.sin(a),
                                      p[0]*math.sin(a)+p[1]*math.cos(a), p[2]+p[0]*.09))
        mesh.box(((start+tip)/2,0,.013),(tip-start,.010,.012),
                 WALNUT,bevel=.002,transform=transform)
    x,y,z = place((0,0,0))
    lathe(mesh,(x,y,z),[(0,.022),(.017,.022),(.023,.017)],BRASS,sides=12)


def folded_fan(mesh, base, yaw, length=.24):
    place = placement(base,yaw)
    outline = [(-.025,-.011),(.015,-.017),(length*.84,-.025),(length*.92,-.013),
               (length*.92,.018),(length*.84,.030),(.015,.020),(-.025,.011)]
    count = len(outline)
    verts = [place((x,y,z)) for z in (.0008,.023) for x,y in outline]
    faces = [tuple(reversed(range(count))),tuple(range(count,count*2))]
    faces += [(i,(i+1)%count,(i+1)%count+count,i+count) for i in range(count)]
    mesh.part(verts,faces,FABRIC,uv_scale=.19)
    x,y,z = place((.003,0,.019))
    lathe(mesh,(x,y,z),[(0,.013),(.010,.013),(.014,.011)],BRASS,sides=12)


def cloth(mesh, base, width, drop, degrees, material):
    """有厚度的席背搭布。经线从椅背顶沿褶皱往下走。"""
    place = placement(base, degrees)
    cols, rows = 28, 18
    verts = []
    for skin in (-1,1):
        for j in range(rows+1):
            v = j/rows
            for i in range(cols+1):
                u = i/cols
                x = width*(u-.5)*(1-.17*v) + .031*math.sin(v*2.8)
                y = -.055*math.sin(math.pi*v) + .022*math.sin(u*math.tau*4+v) + skin*.005
                z = .021*math.sin(u*math.tau+v*4)-drop*v
                verts.append(place((x,y,z)))
    layer = (cols+1)*(rows+1)
    stride = cols+1
    top = [(j*stride+i,j*stride+i+1,(j+1)*stride+i+1,(j+1)*stride+i)
           for j in range(rows) for i in range(cols)]
    edge = list(range(stride)) + [j*stride+cols for j in range(1,rows+1)]
    edge += [rows*stride+i for i in range(cols-1,-1,-1)]
    edge += [j*stride for j in range(rows-1,0,-1)]
    faces = top + [tuple(i+layer for i in f[::-1]) for f in top]
    faces += [(b,a,a+layer,b+layer) for a,b in zip(edge,edge[1:]+edge[:1])]
    uv = [[((i%layer%stride)/cols,(i%layer//stride)/rows) for i in f] for f in faces]
    mesh.part(verts,faces,material,smooth=True,uvs=uv)


def chair_drape(mesh, chair, width, drop, material):
    """围住椅背顶沿，再沿软包背面垂下。横截面跟随 interiors.chair 的木框和前后软包。"""
    x,y,z,yaw = chair
    place = placement((x,y,z),yaw)
    # Front hem, rolled lip, crest and back lip. The pads extend to
    # -0.1475 / -0.257 m and the crest rises to 0.9315 m.
    path = [(-.126,.756),(-.132,.838),(-.138,.893),(-.146,.917),(-.158,.935),
            (-.177,.945),(-.205,.948),(-.234,.945),(-.252,.936),(-.266,.913)]
    path.extend((-.278-.014*math.sin(math.pi*j/16),.891-(drop-.057)*j/16) for j in range(17))
    rows,cols = len(path)-1,32
    verts = []
    for skin in (-1,1):
        for j,(depth,height) in enumerate(path):
            a,b = path[max(j-1,0)],path[min(j+1,rows)]
            dy,dz = b[0]-a[0],b[1]-a[1]
            length = math.hypot(dy,dz)
            fall = max(0,(j-10)/(rows-10))
            for i in range(cols+1):
                u = i/cols
                phase = u*math.tau*3.5+.69*fall+.25*math.cos(u*math.tau)
                ripple = (.004+.009*fall)*math.sin(phase)+skin*.004
                tail = fall**2*.019*math.cos(2*math.pi*u+.92)
                lateral = width*(u-.5)*(1-.11*fall)+.018*fall-.008
                verts.append(place((lateral,depth+ripple*dz/length,height-ripple*dy/length+tail)))
    stride = cols+1
    layer = stride*(rows+1)
    top = [(k,k+1,k+1+stride,k+stride) for j in range(rows) for k in range(j*stride,j*stride+cols)]
    edge = list(range(stride)) + [j*stride+cols for j in range(1,rows+1)]
    edge += [rows*stride+i for i in range(cols-1,-1,-1)]
    edge += [j*stride for j in range(rows-1,0,-1)]
    faces = top+[tuple(k+layer for k in face[::-1]) for face in top]
    faces += [(b,a,a+layer,b+layer) for a,b in zip(edge,edge[1:]+edge[:1])]
    uv = [[((i%stride)/cols,(i%layer//stride)/rows) for i in f] for f in faces]
    # A narrow woven border on the silk, cloth all the way down on the wool coat.
    mats = [GILT if material==FABRIC and j in (0,rows-2) else material for j in range(rows) for _ in range(cols)]
    mesh.append(verts,faces,uv,mats*2+[material]*len(edge),[True]*len(faces))


def gloves(mesh, base, yaw):
    place = placement(base,yaw)
    silhouette = [(-.117,-.037),(-.053,-.036),(-.024,-.064),(-.004,-.066),
                  (.014,-.056),(.013,-.047),(-.002,-.031),
                  (.067,-.032),(.075,-.024),(.069,-.020),(.027,-.017),
                  (.079,-.012),(.088,-.005),(.080,.002),(.027,.005),
                  (.071,.009),(.079,.016),(.070,.023),(.028,.026),
                  (.055,.028),(.062,.035),(.054,.043),(-.051,.040),(-.117,.034)]
    count = len(silhouette)
    faces = [tuple(reversed(range(count))),tuple(range(count,2*count))]
    faces += [(i,(i+1)%count,(i+1)%count+count,i+count) for i in range(count)]
    for side, mat in ((-1,WOOL),(1,FABRIC)):
        glove = placement(place((0,side*.073,0)),yaw+side*8)
        verts = [glove((x,y*side,z)) for z in (.0011,.025+side*.003) for x,y in silhouette]
        mesh.part(verts,faces,mat,uv_scale=.27)


def binoculars(mesh, base, yaw):
    place = placement(base,yaw)
    for y in (-.045,.045):
        horizontal_lathe(mesh,(0,y,.042),0,[(-.079,.025),(-.063,.023),(.030,.031),(.070,.040)],
                         LEATHER,place)
        horizontal_lathe(mesh,(0,y,.042),0,[(.059,.039),(.077,.040),(.083,.037)],BRASS,place)
        horizontal_lathe(mesh,(0,y,.042),0,[(.080,.030),(.087,.030)],LENS,place)
        horizontal_lathe(mesh,(0,y,.042),0,[(-.084,.029),(-.062,.029),(-.058,.025)],BRASS,place)
    mesh.box((-.026,0,.046),(.040,.075,.026),BRASS,bevel=.008,transform=place)
    x,y,z = place((-.026,0,.052))
    lathe(mesh,(x,y,z),[(0,.017),(.018,.016),(.025,.014)],BRASS,sides=16)


def goblet(mesh, base, height=.145):
    lathe(mesh,base,[(0,.038),(.006,.040),(.017,.022),(.027,.010),(.066,.009),
                     (.077,.023),(.100,.035),(height-.006,.045),(height,.045),
                     (height,.041),(height-.018,.039),(.097,.030),(.081,.014)],
          LENS,sides=36)


def compact(mesh, base):
    lathe(mesh,base,[(0,.054),(.008,.059),(.022,.060),(.027,.056)],BRASS,sides=28)
    lathe(mesh,base,[(.026,.047),(.029,.047),(.033,.039)],PORCELAIN,sides=28)


def hat(mesh, base):
    lathe(mesh,base,[(0,.134),(.009,.130),(.019,.093),(.043,.087),(.091,.082),
                     (.118,.070),(.122,.056)],WOOL,sides=36)
    lathe(mesh,base,[(.022,.092),(.041,.091),(.045,.087)],FABRIC,sides=36)


def case(mesh, base, yaw, half_width, half_length):
    place = placement(base,yaw)
    w, d = half_width, half_length
    mesh.box((0,0,.017),(w*2,d*2,.039),LEATHER,bevel=.014,transform=place)
    mesh.box((0,.008,.043),(w*1.70,d*1.48,.016),FABRIC,bevel=.006,transform=place)
    mesh.box((0,-d+.004,.088),(w*1.92,.030,.119),LEATHER,
             bevel=.012,transform=lambda p: place((p[0],p[1]-(p[2]-.041)*.37,p[2])))
    mesh.box((0,d,.021),(.040,.021,.028),BRASS,bevel=.006,transform=place)
    for side in (-1,1):
        mesh.box((side*w*.66,-d+.004,.037),(.034,.054,.055),
                 BRASS,bevel=.006,transform=place)


def pencil(mesh, base, yaw, length=.19):
    horizontal_lathe(mesh,base,yaw,[(0,.006),(.010,.008),(length-.027,.008),
                                    (length-.006,.003),(length,.0015)],WALNUT)


def coat_stand(mesh, x, y, yaw):
    """外套搭在矮衣架上，衣领翻开，左右两袖自然垂下。"""
    place = placement((x,y,.0006),yaw)
    mesh.box((0,0,.078),(.50,.268,.158),WALNUT,bevel=.021,transform=place)
    mesh.box((0,.101,.614),(.057,.057,1.18),WALNUT,bevel=.010,transform=place)
    mesh.box((0,.028,1.16),(.51,.142,.078),WALNUT,bevel=.022,transform=place)
    cloth(mesh,place((0,.028,1.194)),.43,.78,yaw,WOOL)
    for side in (-1,1):
        cloth(mesh,place((side*.196,.036,1.171)),.142,.69,yaw+side*13,WOOL)
    mesh.box((0,.031,1.213),(.32,.062,.030),LEATHER,bevel=.010,transform=place)


def curtain(mesh, block):
    center, size = xyz(block["center"]), xyz(block["size"])
    bottom, top = center.z-size.z/2, center.z+size.z/2
    fabric_top = top-.044
    # 下方帘褶退到窗洞检测区内侧。吊轨顶面沿用 Curtain_L03 的盒顶。
    layers = (0,.052,.28,.96,1)
    segments = 80
    verts = []
    for front in (True,False):
        for v in layers:
            for i in range(segments+1):
                u = i/segments
                x = 1.51+.045*math.cos(u*math.tau*13+v*.35)+(0 if front else .041)
                z = bottom+(fabric_top-bottom)*v + .025*math.sin(u*math.tau*13)*(1-v)
                verts.append((x, (u-.5)*(size.y-.024), z))
    stride = segments+1
    layer = len(layers)*stride
    quads = [(j*stride+i,j*stride+i+1,(j+1)*stride+i+1,(j+1)*stride+i)
             for j in range(len(layers)-1) for i in range(segments)]
    rim = list(range(stride))+[j*stride+segments for j in range(1,len(layers))]
    rim += [layer-1-i for i in range(1,stride)] + [j*stride for j in range(len(layers)-2,0,-1)]
    faces = quads + [tuple(i+layer for i in f[::-1]) for f in quads]
    faces += [(b,a,a+layer,b+layer) for a,b in zip(rim,rim[1:]+rim[:1])]
    mesh.part(verts, faces, "BoxSeatVelvet", uv_scale=.66, smooth=True)
    mesh.box((center.x,center.y,top-.031),(size.x,size.y,.062),WALNUT,bevel=.004,grain_axis=1)
    # 帘脚压边跟着每一道帘褶，埋进布面。
    for i in range(segments):
        a,b = (verts[k] for k in range(i,i+2))
        mesh.part([(x+d,y,z+h) for d,h in ((-.002,.041),(-.002,.062)) for x,y,z in (a,b)],
                  [(0,1,3,2)],GILT,uv_scale=.5)


def exterior_finish(mesh, room):
    window = room["windows"][0]
    axis, sign = WALLS[window["wall"]]
    half = xyz(room["size"])/2
    plane = sign*(half[axis]+room.get("wallThickness",.25))
    for i, face in enumerate(mesh.faces):
        if mesh.materials[i] == "BoxInteriorPlaster" and all(abs(mesh.verts[k][axis]-plane)<1e-5 for k in face):
            mesh.materials[i] = "LandingLimestone"


def fit_trim(mesh, room):
    """踢脚线留出地面采样区，两条顶线在阴角留拼缝。"""
    half = xyz(room["size"])/2
    for v in mesh.verts:
        if .019 < v.z < .147:
            for axis in (0,1):
                depth = half[axis]-abs(v[axis])
                if 0 < depth < .041:
                    v[axis] = math.copysign(half[axis]-.55*depth,v[axis])
        if 2*half.z-.078 < v.z < 2*half.z-.027 and abs(abs(v.x)-(half.x-.095)) < .00001:
            if .040 < half.y-abs(v.y) < .127:
                v.x = math.copysign(half.x-.129,v.x)


def build(buffers, room, config, origin, sources):
    mesh = buffers["shell"]
    exterior_finish(mesh, room)
    fit_trim(mesh, room)
    style = config["logeDressing"]
    x,y,height,radius,yaw = config["logeTable"]
    base = pedestal(mesh,(x,y),radius,height)
    place = placement(base,yaw)

    if style == "dance":
        leaf(mesh,place((.01,-.045,0)),(.28,.20),yaw-9,LEATHER,opened=True)
        folded_fan(mesh,place((-.066,.112,0)),yaw+17)
        compact(mesh,place((.14,.091,0)))
    elif style == "season":
        curtain(mesh,next(f for f in room["fixtures"] if f["id"] == "Curtain_L03"))
        # Set the render-only hide list after finish(), which would otherwise add a second proxy.
        config["fixtureFinishes"] = ["Curtain_L03"]
        case(mesh,place((.018,.052,0)),yaw,.140,.114)
        binoculars(mesh,place((.018,.052,.050)),yaw+10)
        leaf(mesh,place((-.072,-.152,0)),(.22,.138),yaw-14,LEATHER)
        coat_stand(mesh,-.86,-1.18,12)
    elif style == "gloves":
        gloves(mesh,place((-.038,.015,0)),yaw-14)
        compact(mesh,place((.096,-.114,0)))
    elif style == "shawl":
        chair_drape(mesh,config["chairs"][0],.345,.49,FABRIC)
        case(mesh,place((.027,.039,0)),yaw-14,.128,.073)
        leaf(mesh,place((-.030,-.096,0)),(.157,.127),yaw+24,LEATHER)
    elif style == "score":
        for i,z in enumerate((0,.014,.025)):
            leaf(mesh,place((-.009+i*.006,-.015+i*.012,z)),
                 (.23,.25),yaw+6*i,LEATHER if i==0 else None,opened=i==2)
        pencil(mesh,place((-.109,.075,.055)),yaw-14,.185)
    elif style == "toast":
        for i in (-1,1):
            p = place((i*.122,i*.060,0))
            lathe(mesh,p,[(0,.072),(.007,.077),(.013,.079),(.019,.066),(.020,.039)],PORCELAIN)
            goblet(mesh,(p[0],p[1],p[2]+.017),height=.15 if i==1 else .133)
        leaf(mesh,place((-.014,.119,0)),(.118,.119),yaw+14,FABRIC)
    elif style == "traveller":
        hat(mesh,place((-.092,.062,0)))
        gloves(mesh,place((.082,-.107,0)),yaw+125)
        x0,y0,_ = place((.36,-.34,0))
        lathe(mesh,(x0,y0,.0006),[(0,.17),(.015,.184),(.26,.184),(.291,.174)],LEATHER,sides=32)
        lathe(mesh,(x0,y0,.276),[(0,.179),(.025,.185),(.046,.177)],BRASS,sides=32)
    elif style == "tailor":
        chair_drape(mesh,config["chairs"][0],.386,.67,WOOL)
        leaf(mesh,place((.005,-.069,0)),(.19,.19),yaw,FABRIC)
        lathe(mesh,place((.024,.094,0)),[(0,.036),(.013,.036),(.020,.026),(.058,.026),
                                          (.062,.037),(.074,.037)],FABRIC,sides=18)
        pencil(mesh,place((-.113,-.115,.020)),yaw+61,.136)
    elif style == "fan":
        pleated_fan(mesh,place((-.11,-.027,0)),.22,yaw)
        mesh.box((0,0,.048),(.213,.096,.098),LEATHER,bevel=.024,
                 transform=placement(place((.002,.147,0)),yaw-12))
        mesh.box((0,0,.091),(.096,.029,.022),BRASS,bevel=.008,
                 transform=placement(place((.002,.147,0)),yaw-12))
    elif style == "artist":
        leaf(mesh,place((-.018,.013,0)),(.31,.243),yaw-7,LEATHER,opened=True)
        for pos, angle in (((-.135,.087,.028),0),((-.122,-.098,.025),-9)):
            pencil(mesh,place(pos),yaw+angle,.219)
        compact(mesh,place((.125,.124,0)))
    elif style == "rain":
        hat(mesh,place((-.094,.077,0)))
        leaf(mesh,place((.050,-.111,0)),(.19,.141),yaw-20,LEATHER)
        u,v,angle = config["logeUmbrella"]
        place_umbrella = placement((u,v,.0006),angle)

        def lean(p):
            x,y,z = p
            return place_umbrella((x+.22*z,y,.004+z*.975))

        lathe(mesh,(0,0,0),[(0,.022),(.041,.028),(.09,.050),(.247,.059),(.54,.041),
                            (.628,.015),(.733,.015),(.764,.026)],WOOL,sides=24,transform=lean)
        lathe(mesh,place_umbrella((0,0,0)),[(0,.025),(.021,.025),(.037,.022)],BRASS,sides=16)
    else:
        raise ValueError(f"未知包厢陈设 {style}")

    # Dark ceiling rose with a single thin gilt rim. No emitting mesh.
    h = xyz(room["size"]).z
    lathe(mesh,(0,0,h-.057),[(0,.205),(.013,.295),(.028,.367),(.058,.394)],CEILING,sides=48)
    lathe(mesh,(0,0,h-.035),[(0,.319),(.007,.342),(.014,.350)],GILT,sides=48)
