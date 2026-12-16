"""池座的包厢立面、穹顶、固定吊灯和台口。"""
import math

from sets import m2aud_common
from geometry import WALLS, openings, unblocked, xyz
from interiors import holes_for, lathe, point
from sets.m2aud_common import (CEILING, CLOTH, ENAMEL, GILT, PAPER, STONE, WALNUT,
                              carpet, practical, strip, tube, wall_band, wall_panel)


def upholstery(mesh, x, y, top, half):
    # Follow the walnut shell from the front pad around to its inlaid rear panel.
    # A shared outline keeps the brass fillet flush around the curved crest.
    outline = [(-.84,0),(.84,0),(.93,.06),(1,.79),(.975,.89),(.87,.954),
               (.51,.99),(0,1),(-.51,.99),(-.87,.954),(-.975,.89),(-1,.79),(-.93,.06)]
    rings = [(.109,.065),(.096,.038),(.087,.023),(.082,.006),(.075,0),
             (.025,0),(.014,.010),(.014,.025),(.011,.029),(.014,.035),(.012,.041),(.005,.061)]
    verts = [(x+u*(half-inset),y+depth,top-.083+inset+v*(.477-2*inset))
             for depth,inset in rings for u,v in outline]
    n = len(outline)
    faces = [tuple(reversed(range(n)))]
    mats = [CLOTH]
    for j,mat in enumerate((CLOTH,CLOTH,WALNUT,WALNUT,WALNUT,WALNUT,WALNUT,GILT,GILT,WALNUT,CLOTH)):
        for i in range(n):
            a,b = j*n+i,j*n+(i+1)%n
            faces.append((a,b,b+n,a+n))
            mats.append(mat)
    faces.append(tuple(range(len(verts)-n,len(verts))))
    mats.append(CLOTH)
    uv = [[(verts[i][0]/.66,verts[i][2]/.66) for i in face] for face in faces]
    # Roll the wood grain around the return, where front projection has no area.
    for i in range(n):
        a,b = verts[i],verts[(i+1)%n]
        length = math.dist(a,b)
        uv[1+4*n+i] = [(0,0),(length,0),(length,.05),(0,.05)]
    mesh.append(verts,faces,uv,mats,[m==CLOTH for m in mats])


def seat_pad(mesh, x, y, top, half):
    # A shallow depression between the raised side rolls, all within 25 mm of the tread.
    profile = ((-.094,.014),(-.075,0),(-.029,0),(-.008,.016),(0,.046),(-.012,.124))
    verts,faces = [],[]
    for dz,inset in profile:
        a,b = half-inset,.293-inset
        c = .031
        verts.extend((x+u,y+v,top+dz) for u,v in
                     ((-a+c,-b),(a-c,-b),(a,-b+c),(a,b-c),(a-c,b),(-a+c,b),(-a,b-c),(-a,-b+c)))
    faces.append(tuple(reversed(range(8))))
    for j in range(len(profile)-1):
        for i in range(8):
            a,b = j*8+i,j*8+(i+1)%8
            faces.append((a,b,b+8,a+8))
    faces.append(tuple(range(len(verts)-8,len(verts))))
    mesh.part(verts,faces,CLOTH,uv_scale=.66,smooth=True)


def row_end(mesh,x,y,top,sign):
    def box(inset,z,w,d,h,mat,bevel=.004):
        mesh.box((x-sign*inset,y,top+z),(w,d,h),mat,bevel=bevel,grain_axis=1)
    box(.035,-.237,.044,.526,.407,WALNUT,.013)
    box(.028,-.050,.064,.557,.042,WALNUT,.009)
    box(.030,-.415,.059,.55,.067,WALNUT,.009)
    box(.012,-.231,.020,.419,.247,ENAMEL)
    box(.025,-.079,.037,.519,.012,GILT,.002)
    # Gold bead and three rising reeds echo the lyre on the doors.
    path=[(x-sign*.001,y+u,top+v) for u,v in
          ((-.17,-.332),(.17,-.332),(.189,-.313),(.189,-.149),
           (.17,-.130),(-.17,-.130),(-.189,-.149),(-.189,-.313))]
    tube(mesh,path,.006,GILT,6,guide=(1,0,0),closed=True)
    for k in (-1,0,1):
        tube(mesh,[(x-sign*.001,y+k*u,top+v) for u,v in
                   ((.018,-.293),(.039,-.244),(.058,-.174-.019*abs(k)))],.008,GILT,6,guide=(1,0,0))


def stalls_row(mesh, block):
    x,y,z = xyz(block["center"])
    width,depth,height = xyz(block["size"])
    count = round(width/.56)
    pitch = width/count
    left,top = x-width/2,z+height/2
    # Keep the full support plane beneath the seams. Set the visible plinth back.
    mesh.box((x,y,top-.086),(width-.067,depth-.036,.128),WALNUT,grain_axis=0)
    mesh.box((x,y,top-.278),(width-.159,depth-.205,.334),"Black")
    for sign in (-1,1):
        row_end(mesh,x+sign*width/2,y,top,sign)
    for i in range(count):
        u = left+(i+.5)*pitch
        mesh.box((u,y,top-.200),(pitch-.050,depth-.109,.211),WALNUT,grain_axis=0)
        mesh.box((u,y,top-.376),(pitch-.166,depth-.145,.145),WALNUT)
        seat_pad(mesh,u,y,top,pitch/2-.007)
        upholstery(mesh,u,y-depth/2,top,pitch/2-.019)
        if i:
            mesh.box((u-pitch/2,y+.034,top-.023),(.027,.49,.042),WALNUT,grain_axis=1)


def build(buffers, room, config, origin, sources):
    shell, glow = buffers["shell"], buffers["glow"]
    m2aud_common.build(buffers,dict(room,fixtures=[]),config,origin,sources)
    for block in room["fixtures"]:
        if block["id"].startswith("Row"):
            stalls_row(shell,block)
    carpet(shell,(0,0),(2.14,25.52),12)
    for wall in WALLS:
        wall_finish(shell,room,wall)
    for lamp in config["practicals"]:
        wall = lamp["wall"]
        practical(shell,glow,wall,lamp["offset"],lamp["height"],
                  xyz(room["size"])[WALLS[wall][0]]/2)
    dome(shell)
    house_chandelier(shell,glow)
    proscenium(shell,room)
    story(shell)
    box_bounce(buffers["environment"],room)



def box_bounce(mesh,room,occupied=()):
    # 窗外墙和家具只给烘焙反弹，正式包厢由各自房间装配。
    for wall,sign in (("West",-1),("East",1)):
        for a,b,c,d,_,kind in openings(room,wall):
            if kind != "windows" or c < 3.8 or (wall,round((a+b)/2,2)) in occupied:
                continue
            u = (a+b)/2
            width = b-a
            mesh.box((sign*9.89,u,5.183),(.115,width+1.23,3.9),PAPER,uv_scale=1.2)
            mesh.box((sign*9.81,u,3.624),(.065,width+1.162,.85),WALNUT,uv_scale=1)
            mesh.box((sign*9.788,u,4.081),(.068,width+1.172,.065),GILT)
            mesh.box((sign*8.71,u,3.155),(2.36,width+1.19,.091),WALNUT)
            mesh.box((sign*8.71,u,6.958),(2.36,width+1.19,.097),CEILING)
            for side in (-1,1):
                mesh.box((sign*8.71,u+side*(width/2+.53),5.07),(2.36,.098,3.838),
                         PAPER,uv_scale=1.2)
                mesh.box((sign*8.84,u+side*.42,3.71),(.47,.54,.220),CLOTH,bevel=.017)
                mesh.box((sign*9.055,u+side*.42,3.94),(.057,.469,.541),CLOTH,bevel=.019)

def wall_finish(mesh, room, wall):
    axis,sign = WALLS[wall]
    half = xyz(room["size"])/2
    span = half[1-axis]
    wall_depth = half[axis]

    def box(u,z,w,h,inset,depth,material,bevel=.014):
        mesh.box(point(axis,sign*(wall_depth-inset),u,z),point(axis,depth,w,h),
                 material,bevel=bevel,grain_axis=2 if material == WALNUT else None)
    for z,h,inset,depth,mat in [
        (.145,.118,.013,.055,WALNUT),(.790,.106,.016,.082,WALNUT),
        (.865,.022,.034,.072,GILT),(2.52,.079,.015,.065,WALNUT),
        (3.233,.181,.043,.143,WALNUT),(3.482,.301,.057,.167,ENAMEL),
        (3.66,.059,.094,.160,GILT),(3.773,.148,.066,.141,STONE),
        (6.39,.175,.082,.202,STONE),(6.510,.043,.135,.166,GILT),
        (6.602,.107,.054,.133,WALNUT),(6.747,.155,.042,.116,ENAMEL),
        (6.855,.034,.107,.125,GILT),(9.53,.208,.061,.145,STONE),
        (9.667,.047,.122,.156,GILT),(9.744,.083,.051,.125,WALNUT)
    ]:
        if axis == 0 or z<2.6 or wall=="South":
            wall_band(mesh,room,wall,z,h,inset,depth,mat)
    holes = holes_for(room,wall,trim=True)
    for start,end,bottom,top in unblocked(-span+.15,span-.15,.917,2.47,holes):
        count = max(1,round((end-start)/2.65))
        for i in range(count):
            u0,u1 = start+(end-start)*i/count+.07,start+(end-start)*(i+1)/count-.07
            if u1-u0 < .19 or top-bottom < .23:
                continue
            wall_panel(mesh,wall,wall_depth,u0,u1,bottom,top,PAPER)
            for u in (u0,u1):
                box(u,(top+bottom)/2,.051,top-bottom+.048,.016,.051,WALNUT,.008)
            for z in (bottom,top):
                strip(mesh,wall,u0+.018,u1-.018,z,.048,wall_depth-.012,.047,WALNUT)
    if axis == 1:
        # 两侧回线接进穹顶，南墙单独让开楼座窗。
        for u in (-6.94,6.94):
            box(u,5.64,.36,6.03,.109,.245,STONE,.043)
            box(u,8.72,.56,.29,.102,.28,WALNUT,.034)
            box(u,8.89,.57,.054,.135,.29,GILT,.012)
        if wall == "South":
            for u in (-6.15,-1.86,1.86,4.25,6.15):
                box(u,5.3,.31,4.4,.071,.165,WALNUT,.030)
                box(u,7.55,.53,.17,.093,.229,GILT,.029)
            for u in (-4.22,0,4.22):
                wall_panel(mesh,wall,wall_depth,u-1.30,u+1.30,4.1,6.065,ENAMEL)
            for u in (-4.0,4.0):
                cartouche(mesh,wall,wall_depth-.024,u,6.72,.46,.30)
        return

    apertures = [h for h in sorted(holes) if h[2] > 3.8]
    blockers = [(a,b,3.78,6.33) for a,b,c,d in holes if c<6.33 and d>3.78]
    intervals = [(a,b) for a,b,_,_ in unblocked(-span+.22,span-.22,3.79,6.32,blockers)]
    for left,right in intervals:
        bay = right-left
        if bay < .22:
            continue
        u = (left+right)/2
        box(u,5.063,min(.32,bay*.68),2.53,.071,.176,STONE,.029)
        for z,w,h,d,mat in ((3.929,.46,.20,.18,WALNUT),(4.083,.39,.09,.207,GILT),
                             (6.012,.36,.106,.185,WALNUT),(6.141,.52,.109,.237,STONE),
                             (6.218,.50,.038,.235,GILT)):
            box(u,z,min(w,bay*.96),h,d*.48,d,mat,.013)
        box(u,7.929,.312,2.25,.070,.172,WALNUT,.028)
        box(u,9.093,.47,.19,.094,.236,STONE,.033)
        box(u,9.215,.53,.060,.104,.251,GILT,.014)
        # 青釉浅浮雕钉在包厢层下沿，窗轴对齐，罩住线脚的竖向隔缝。
        if all(not (a-.12<u<b+.12 and c<3.59<d) for a,b,c,d in holes):
            cartouche(mesh,wall,wall_depth-.138,u,3.465,.21,.106)

    for a,b,c,d in apertures:
        u=(a+b)/2
        if b-a<2.8:
            # 门窗边框由 Unity 装配。这道拱的最低点仍高于玻璃上方留空。
            pts = [point(axis,sign*(wall_depth-.052),a+(b-a)*i/18,
                         d+.022+.206*math.sin(math.pi*i/18)) for i in range(19)]
            tube(mesh,pts,.068,STONE,sides=8,guide=(1,0,0))
            tube(mesh,[(x-sign*.059,y,z+.025) for x,y,z in pts],
                 .018,GILT,sides=6,guide=(1,0,0))
        cartouche(mesh,wall,wall_depth-.028,u,8.10,min(.58,(b-a)*.26),.405)


def cartouche(mesh, wall, radius, u, z, width, height):
    axis,sign = WALLS[wall]
    place = lambda d,x,y: point(axis,sign*(radius-d),u+x,z+y)
    shell_shape = [place(.007,width*math.cos(t),height*math.sin(t))
                   for t in (i*math.tau/32 for i in range(32))]
    back = [place(-.155,width*math.cos(t),height*math.sin(t))
            for t in (i*math.tau/32 for i in range(32))]
    size = len(back)
    mesh.part(back+shell_shape,
              [tuple(reversed(range(size))),tuple(range(size,size*2))]+
              [(i,(i+1)%size,(i+1)%size+size,i+size) for i in range(size)],
              ENAMEL,uv_scale=.9)
    guide = (1,0,0) if axis==0 else (0,1,0)
    tube(mesh,shell_shape,.023 if width>.3 else .014,GILT,guide=guide,closed=True)
    # 棕榈纹用一块封口浮雕，叶片在底部连成一体。
    right = [(.073,-.64),(.097,-.43),(.69,-.088),(.43,-.058),(.133,-.20),
             (.137,-.030),(.565,.315),(.354,.304),(.131,.136),
             (.107,.360),(.229,.535),(.136,.589)]
    outline = right+[(0,.727)]+[(-u,v) for u,v in reversed(right)]
    n = len(outline)
    verts = [place(depth,width*u,height*v) for depth in (.001,.023) for u,v in outline]
    mesh.part(verts,[tuple(reversed(range(n))),tuple(range(n,2*n))]+
              [(k,(k+1)%n,(k+1)%n+n,k+n) for k in range(n)],GILT,uv_scale=.50)


def roof_clearance(y,z):
    # 整段后场吊顶抬高，给运行时顶饰和头滑轮留位，穹顶线脚沿同一坡面收进楼座一侧。
    weight = max(0,min(1,(-y-.82)/4.72))
    return z+(11.54-z)*weight**2*(3-2*weight)


def dome_point(radius,theta):
    x,y = (radius*a*f(theta) for a,f in ((7.02,math.cos),(11.74,math.sin)))
    return x,y,roof_clearance(y,10.02+1.31*(1-radius**2))


def dome(mesh):
    count = 96
    angles = [i*math.tau/count for i in range(count)]
    rings = [.11,.20,.30,.41,.52,.64,.75,.84,.91,.965,1.0]
    verts = [dome_point(0,0)]
    verts += [dome_point(r,a) for r in rings for a in angles]
    perimeter = []
    for a in angles:
        c,s = math.cos(a),math.sin(a)
        wall = min(7.52/max(.0001,abs(c)),13.023/max(.0001,abs(s)))
        perimeter.append((wall*c,wall*s))
    for step in (.27,.56,.80,1.0):
        for a,(outer_x,outer_y) in zip(angles,perimeter):
            x=(1-step)*7.02*math.cos(a)+step*outer_x
            y=(1-step)*11.74*math.sin(a)+step*outer_y
            verts.append((x,y,roof_clearance(y,10.02+.80*step)))
    verts.extend((x,y,11.62) for x,y in perimeter)
    mesh.group = object()
    def panel(faces, material):
        uv = [[(.5+verts[i][0]/14.08,.5+verts[i][1]/23.51) for i in f] for f in faces]
        mesh.part(verts,faces,material,uvs=uv,smooth=True)
    panel([(0,1+(k+1)%count,1+k) for k in range(count)],"DomeFresco")
    for j in range(len(rings)+4):
        lower,upper = 1+j*count,1+(j+1)*count
        panel([(lower+k,lower+(k+1)%count,upper+(k+1)%count,upper+k)
               for k in range(count)],"DomeFresco" if j<len(rings)-1 else CEILING)
    cap=1+(len(rings)+4)*count
    panel([tuple(cap+i for i in range(count))],CEILING)
    mesh.group = None
    for r,offset,width,mat in ((.975,-.047,.090,WALNUT),(.965,-.108,.041,GILT),
                               (.899,-.030,.045,STONE),(.837,-.018,.021,GILT),
                               (.164,-.021,.050,GILT),(.105,-.028,.034,GILT)):
        path = [(x,y,z+offset) for x,y,z in (dome_point(r,a) for a in angles)]
        tube(mesh,path,width,mat,closed=True)
    # Radial joints finish the outside of the fresco where it meets the cornice.
    for k in range(32):
        angle = k*math.tau/32
        path = [dome_point(.912+.062*t/5,angle) for t in range(6)]
        tube(mesh,[(x,y,z-.040) for x,y,z in path],.016,GILT,6)
    for i in range(16):
        a = i*math.tau/16
        path = [dome_point(.845+.079*k/12,a+.023*math.sin(math.pi*k/6)) for k in range(13)]
        tube(mesh,[(x,y,z-.015) for x,y,z in path],.024,GILT,sides=6)



def house_chandelier(shell, glow):
    center = (0,.82,0)
    gold = "m2audChandelierBrass"
    # 固定吊灯沿中轴悬挂，后场另有运行时升降吊灯及平台。
    lathe(shell,center,[(7.53,.063),(7.61,.174),(7.78,.192),(7.88,.138),(8.06,.186),
                        (8.20,.277),(8.44,.191),(8.79,.112),(9.02,.162),(9.17,.097),
                        (9.67,.064),(11.236,.064),(11.29,.212),(11.37,.293)],gold,32)
    for r,z,w in ((.68,8.07,.029),(1.13,8.34,.046),(1.195,8.405,.032),
                  (.91,8.68,.021),(.70,8.90,.026)):
        tube(shell,[(r*math.cos(a),.82+r*math.sin(a),z)
                    for a in (k*math.tau/64 for k in range(64))],w,gold,closed=True)
    for i in range(20):
        a=i*math.tau/20
        c,s=math.cos(a),math.sin(a)
        def p(r,z):
            return r*c,.82+r*s,z
        shape=[(.126,7.76),(.38,7.84),(.68,8.073),(.92,8.215),(1.155,8.384),
               (1.139,8.516),(.907,8.679),(.704,8.901),(.322,9.020),(.123,9.044)]
        tube(shell,[p(r,z) for r,z in shape],.025,gold,sides=8,guide=(-s,c,0))
        for radius,z,drop in ((.675,8.062,.16),(1.187,8.401,.231),(.901,8.677,.155)):
            lathe(shell,p(radius,z-drop),[(0,.006),(.040,.030),(.087,.026),
                                          (drop-.027,.014),(drop+.006,.016)],
                  "m2audChandelierCut",sides=8)
        if i%2 == 0:
            arm=[p(1.177,8.392),p(1.365,8.385),p(1.475,8.433),p(1.489,8.555)]
            tube(shell,arm,.023,gold,sides=8,guide=(-s,c,0))
            lathe(shell,p(1.489,8.529),[(0,.028),(.039,.053),(.064,.073),(.080,.053)],gold,12)
            lathe(glow,p(1.489,8.605),[(0,.028),(.108,.026),(.147,.016),(.182,.004)],
                  "ChandelierFlame",12)


def proscenium(mesh,room):
    for block in room["fixtures"]:
        name = block["id"]
        if not name.startswith("Apron"):
            continue
        x,y,z = xyz(block["center"])
        w,d,h = xyz(block["size"])
        if name.startswith("ApronFront"):
            mesh.box((x,y,z-.001), (w,d,h+.010), WALNUT,bevel=.013,grain_axis=0)
            mesh.box((x,y-d/2+.006,.424),(w-.091,.041,.682),ENAMEL,bevel=.016)
            mesh.box((x,y-d/2-.008,.769),(w-.017,.073,.052),STONE,bevel=.009)
            continue
        mesh.box((x,y,h-.029), (w,d,.058), "m2audChandelierBrass",bevel=.010)
        mesh.box((x,y,h-.494),(w-.008,d-.008,.037),"ScenicIron",bevel=.007)
        length = max(w,d)
        count = max(3,round(length/.19))
        for i in range(count):
            offset = length*((i+.5)/count-.5)
            bx,by = (x+offset,y) if w>d else (x,y+offset)
            clear = 0 if w>d else .83
            tall = (i in (0,count-1))
            width = .047 if tall else .025
            mesh.box((bx,by,(h+clear)/2-.021),(width,width,h-clear-.042),
                     "ScenicIron",bevel=.006 if tall else 0)
            if i%3==1:
                pts = [(bx+.067*math.sin(a) if w>d else bx,
                        by+.067*math.sin(a) if d>w else by,1.60+.089*math.cos(a))
                       for a in (j*math.tau/16 for j in range(16))]
                tube(mesh,pts,.013,GILT,sides=6,guide=(0,1,0) if w>d else (1,0,0),closed=True)

    for side in (-1,1):
        sections = (
            (5.882,3.56,.66,5.62,12.83,STONE),
            (5.925,1.15,1.06,.67,12.74,WALNUT),
            (5.88,1.48,.82,.164,12.71,GILT),
            (5.884,3.96,.37,4.70,12.65,ENAMEL),
            (5.88,6.19,1.17,.353,12.73,STONE),
            (5.88,6.38,1.18,.073,12.68,GILT),
        )
        for k,(u,z,w,h,front,material) in enumerate(sections):
            depth = 13.032+k*.013-front
            mesh.box((side*u,front+depth/2,z),(w,depth,h),material,
                     bevel=min(.035,h*.21),uv_scale=1.2)
    for edge, height, zadd, y, radius, material in (
        (5.68,2.00,0,12.803,.142,STONE),
        (5.88,2.21,.018,12.820,.154,WALNUT),
        (6.10,2.38,.047,12.852,.140,STONE),
        (6.18,2.49,.068,12.758,.045,GILT),
        (5.62,2.032,.024,12.660,.036,GILT),
    ):
        path=[(edge*math.cos(a),y,6.25+zadd+height*math.sin(a))
              for a in (i*math.pi/56 for i in range(57))]
        tube(mesh,path,radius,material,sides=12,guide=(0,1,0))
    # 台口背墙承担门洞和感应器。帘面绕开门上方的运行时感应器。
    for side in (-1,1):
        drapery(mesh,side*1.64,side*5.60,lambda t:.873+.006*math.sin(4*math.pi*t),
                lambda t:6.34+.86*math.sin(math.pi*(.41+.53*t)),side*.4,False)
    drapery(mesh,-5.58,5.58,lambda t:3.69+.92*abs(2*t-1)**1.5+.54*math.sin(2*math.pi*t)**2,
            lambda t:6.29+2.142*math.sqrt(1-(.995*(2*t-1))**2),1.48,True)
    theatre_crown(mesh)
    house_tabs(mesh)


def drapery(mesh,start,end,bottom,top,phase,valance):
    # 把厚度封在墙内，帘褶、流苏和下边缘都不碰门框。
    count = 360 if valance else 46
    verts, folds = [],[]
    for back in (False,True):
        for i in range(count+1):
            t=i/count
            x=start+(end-start)*t
            wave=math.sin(x*16+phase+.27*math.sin(3*t))+ .24*math.sin(x*32+phase+.45*t)
            y=(13.092 if valance else 13.066) if back else (12.710 if valance else 12.857)+.066*wave
            # Gather the heading just behind the inner brass rail. The full
            # depth of the lower folds would intersect the stone arch above.
            heading = 12.579+.029*wave if valance and not back else y+.010*(not back)
            verts.extend(((x,y,bottom(t)),(x,heading,top(t))))
            if not back:
                folds.append((x,y-.008,bottom(t)+(.058 if valance else .117)))
    offset=(count+1)*2
    faces=[]
    for i in range(count):
        j=i*2
        faces.extend(((j,j+2,j+3,j+1),(j+1,j+3,j+3+offset,j+1+offset),
                      (j,j+offset,j+2+offset,j+2),(j+offset,j+1+offset,j+3+offset,j+2+offset)))
    faces += [(0,1,1+offset,offset),(offset-2,2*offset-2,2*offset-1,offset-1)]
    mesh.part(verts,faces,"m2audStageVelvet",smooth=True,
              uvs=[[(verts[i][0]/.83,verts[i][2]/.83) for i in face] for face in faces])
    tube(mesh,folds,.016 if valance else .021,GILT,sides=6,guide=(0,0,1))


def story(mesh):
    # 入口的场务用无字节目纸和旧布带标记已经整理过的座区。
    x,y=-5.82,-9.24
    mesh.box((x,y,.585),(.648,.445,.089),WALNUT,bevel=.015,grain_axis=0)
    for side in (-1,1):
        for j in (-1,1):
            mesh.box((x+side*.26,y+j*.154,.272),(.050,.054,.552),WALNUT,bevel=.009)
        mesh.box((x+side*.256,y,.344),(.034,.33,.049),WALNUT,bevel=.007)
    mesh.box((x-.078,y+.006,.642),(.386,.291,.035),"TicketDeskLeather",bevel=.008)
    for i in range(3):
        mesh.box((x-.128+i*.018,y+i*.010,.662+i*.008),(.244,.193,.012),"ScorePaper",bevel=.003)
    mesh.box((x+.172,y-.011,.648),(.123,.256,.041),"m2audShawl",bevel=.015)
    # 观众把折起的节目页和丝质手套搁在座位上。
    mesh.box((1.464,-2.582,.458),(.225,.231,.018),"ScorePaper",bevel=.006)
    for dx in (-.052,.036):
        mesh.box((1.464+dx,-2.61,.479),(.073,.206,.025),"m2audShawl",bevel=.010)
    # 台口系帘用的帆布工具卷，扎带压在石质台沿上。
    x,y=3.58,12.32
    mesh.box((x,y,.861),(.42,.254,.027),"m2audCanvas",bevel=.012)
    mesh.box((x+.148,y,.878),(.087,.233,.032),"m2audCanvas",bevel=.013)
    for dx in (-.132,.091):
        mesh.box((x+dx,y,.874),(.028,.263,.024),"TicketDeskLeather",bevel=.007)


BRASS = "HouseBrass"
VELVET = "m2audStageVelvet"


def swag(mesh,x0,x1,z0,z1,sag,folds,y):
    """Pleated velvet gathered onto two pins. The hem hangs lower than the heading."""
    steps,rows = 72,folds*8
    def drape(u,v):
        spread = math.sin(math.pi*u)
        # The steeper side swags pinch almost flat at the pins. Letting the
        # pleats run full-depth into the returns folds the lightmap over itself.
        amplitude = .026+.974*spread**2 if z0!=z1 else .19+.81*spread**2
        x = x0+(x1-x0)*u
        drop = sag*(math.cosh(1.25)-math.cosh((u-.5)*2.5))/(math.cosh(1.25)-1)
        phase = math.tau*(folds*v+.083*math.sin(4*math.pi*u)*v)
        fold = .077*math.cos(phase)+.018*math.sin(2*phase)
        height = z0+(z1-z0)*u-drop*(1-.74*v)+.315*v
        depth = y-.122*spread-.132*(1-v)*spread+fold*amplitude
        return x,depth,height
    verts = [drape(i/steps,j/rows) for i in range(steps+1) for j in range(rows+1)]
    front = len(verts)
    # Bury the back against the drop without a second exposed edge.
    verts.extend((x,y+.224,z) for x,_,z in verts[:front])
    faces = []
    stride = rows+1
    for i in range(steps):
        for j in range(rows):
            k = i*stride+j
            face = (k,k+stride,k+stride+1,k+1)
            faces.extend((face,tuple(front+a for a in reversed(face))))
        for j in (0,rows):
            k = i*stride+j
            edge = (k,k+front,k+front+stride,k+stride)
            faces.append(edge if not j else edge[::-1])
    for i in (0,steps):
        for j in range(rows):
            k = i*stride+j
            side = (k,k+1,k+front+1,k+front)
            faces.append(side if not i else side[::-1])
    # Keep the pile vertical across changes in the fold normal.
    mesh.part(verts,faces,VELVET,smooth=True,
              uvs=[[(verts[i][0]/.83,verts[i][2]/.83) for i in face] for face in faces])
    for v,r in ((0,.026),(.111,.012)):
        edge = [drape(i/steps,v) for i in range(3,steps-2)]
        tube(mesh,[(x,d-.012,h) for x,d,h in edge],r,BRASS,8,guide=(0,1,0))
    for i in range(1,steps,2):
        x,d,h = drape(i/steps,0)
        length = .121+.018*math.cos(i*math.pi/3)
        lathe(mesh,(x,d-.009,h),[(-length,.017),(-length+.018,.028),(-.041,.014),
                                  (-.027,.023),(.009,.016)],BRASS,7)


def house_tabs(mesh):
    # A single row of individually hung swags. The sensor above 107 remains visible.
    swag(mesh,-2.28,2.28,7.47,7.47,2.145,5,12.466)
    for side in (-1,1):
        swag(mesh,side*2.26,side*5.46,7.398,5.98,1.474,4,12.502)
        for x,z,length in ((side*2.265,7.567,1.043),(side*5.41,6.172,.863)):
            for offset in (-.074,.074):
                path = [(x+offset+.083*side*math.sin(t*math.pi),12.312-.075*t,z-.162-length*t)
                        for t in (i/15 for i in range(16))]
                tube(mesh,path,.021,BRASS,7,guide=(0,1,0))
            lathe(mesh,(x,12.242,z-length-.195),
                  [(-.304,.109),(-.27,.124),(-.081,.063),(-.057,.078),(-.026,.073),
                   (.005,.046),(.057,.097),(.13,.072),(.175,.026)],BRASS,16)
            lathe(mesh,(0,0,0),[(0,.14),(.316,.146),(.361,.129),(.402,.071)],BRASS,24,
                  transform=lambda v:(x+v[0],12.643-v[2],z+v[1]-.078))
        for band in (0,1):
            path = [(side*2.265,12.336,7.492),(side*2.39,12.341,7.219),
                    (side*2.48,12.287,6.872),(side*2.58,12.293,6.531)]
            tube(mesh,[(x+band*side*.046,y,z) for x,y,z in path],.018,BRASS,7,guide=(0,1,0))


def theatre_crown(mesh):
    """Stepped arch, radiating voussoirs and a gilt sun under the painted dome."""
    def centre(r,y,mat,depth):
        lathe(mesh,(0,0,0),[(0,r),(.66*depth,r),(depth,.933*r)],mat,64,
              transform=lambda v:(v[0],y-v[2],8.652+v[1]))
    def point_at(a,r,d):
        return (r*math.cos(a),d,8.652+r*math.sin(a))
    def arch(t,r,y):
        return ((5.889+r)*math.cos(t),y,6.28+(2.213+r)*math.sin(t))
    for side in (-1,1):
        # Begin the fillets above the player collision band.
        for dx in (-.122,.122):
            mesh.box((side*5.884+dx,12.642,4.072),(.032,.056,3.953),BRASS,bevel=.009)
        for i in range(7):
            mesh.box((side*5.89+.129*(i-3),12.648,5.94),(.063,.188,.237),BRASS,bevel=.013)
    for r,y,width,mat in ((.52,12.789,.086,WALNUT),(.604,12.735,.025,BRASS),
                          (.462,12.679,.021,BRASS),(-.313,12.552,.052,BRASS)):
        tube(mesh,[arch(i*math.pi/96,r,y) for i in range(97)],width,mat,10,guide=(0,1,0))
    for i in range(44):
        a,b = (i+.04)*math.pi/44,(i+.96)*math.pi/44
        verts = [arch(t,r,y) for y in (12.902,12.624-.024*(i%2))
                 for t,r in ((a,.193),(a,.469),(b,.469),(b,.193))]
        mesh.part(verts,[(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),
                         (2,3,7,6),(3,0,4,7)],ENAMEL if i%2 else WALNUT)
        t = (a+b)/2
        tube(mesh,[arch(t,r,12.611) for r in (.227,.444)],.022,BRASS,7,guide=(0,1,0))
    centre(.683,12.886,WALNUT,.411)
    centre(.594,12.492,BRASS,.092)
    centre(.553,12.421,ENAMEL,.089)
    for r,y,t in ((.671,12.467,.034),(.503,12.329,.017),(.187,12.282,.02)):
        tube(mesh,[point_at(i*math.tau/72,r,y) for i in range(72)],t,BRASS,10,
             guide=(0,1,0),closed=True)
    for i in range(32):
        a = i*math.tau/32
        s = .923 if i%2==0 else .771
        verts = [point_at(t,r,y) for t,r,y in
                 ((a,.12,12.324),(a-.073,.265,12.322),(a,.479*s,12.324),
                  (a+.073,.265,12.322),(a,.255,12.238),(a,.276,12.391))]
        mesh.part(verts,[(k,(k+1)%4,4) for k in range(4)]+
                        [((k+1)%4,k,5) for k in range(4)],BRASS)
    centre(.146,12.338,BRASS,.151)
