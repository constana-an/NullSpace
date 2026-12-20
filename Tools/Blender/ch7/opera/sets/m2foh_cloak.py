"""衣帽柜、无字夹钩和挂好待取的羊毛大衣。"""
import math

from geometry import xyz
from interiors import lathe
from sets.m2foh_architecture import CEILING, DARK_STONE, EDGE, GILT, WALNUT, cabinet, folios, rug, tube, wall_box


def garment(mesh, y, top, cloth, slope, length):
    """肩背、下垂的衣褶和袖子围绕真实挂点布置。"""
    x = 2.195
    rings = [(0,.11,.05),(.104,.231,.061),(.27,.205,.084),
             (.55,.19,.083),(length-.036,.237,.090),(length,.226,.075)]
    sides = 28
    verts = []
    for depth,w,thickness in rings:
        for i in range(sides):
            a = i*math.tau/sides
            p = math.cos(a)
            folds = (.007*math.sin(7*a+2.2*depth)+.007*math.sin(12*a-.7*depth))*min(1,depth*3)
            verts.append((x+(thickness+folds)*p,y+w*math.sin(a)+slope*depth,
                          top-depth+.028*math.sin(a)*min(1,depth*1.4)))
    faces = [tuple(reversed(range(sides)))]
    for j in range(len(rings)-1):
        for i in range(sides):
            k = (i+1)%sides
            faces.append((j*sides+i,(j+1)*sides+i,(j+1)*sides+k,j*sides+k))
    faces.append(tuple(range(len(verts)-sides,len(verts))))
    mesh.part(verts,faces,cloth,uv_scale=.55,smooth=True)
    for sign in (-1,1):
        tube(mesh,[(x-.01,y+sign*.163,top-.115),
                   (x-.027,y+sign*.237,top-.265),
                   (x-.040,y+sign*.258+slope*.31,top-.45),
                   (x-.050,y+sign*.249+slope*.50,top-.67)],.066,cloth,14)
    # 两条驳领和纽扣在衣襟朝室内一侧，颜色压低。
    for sign in (-1,1):
        tube(mesh,[(x-.037,y+sign*.101,top-.036),
                   (x-.069,y+sign*.086,top-.174),
                   (x-.078,y+sign*.018,top-.321)],.016,cloth,8)
    for z in (.33,.47,.61):
        mesh.box((x-.079,y+.019+slope*z,top-z),(.017,.025,.025),DARK_STONE,bevel=.006)


def coat_rail(mesh, room):
    wall_box(mesh,room,"East",.81,2.123,.039,2.140,.102,.233,WALNUT)
    x = 2.358
    for y in (-.109,.51,1.131,1.751):
        tube(mesh,[(2.50,y,2.121),(x,y,2.08),(2.264,y,2.123),(2.22,y,2.218)],.032,GILT,12)
        wall_box(mesh,room,"East",y,2.138,.106,.079,.064,.134,EDGE,.012)
        # 挂钩下是无字的固定存衣牌，靠位置区分，避开 07 柜的玩法提示。
        mesh.box((2.462,y,1.982),(.033,.091,.077),GILT,bevel=.012)
    for y,cloth,slant,length in ((-.109,"CloakBlue",-.014,1.20),(.51,"CloakBrown",.036,1.33),
                                  (1.751,"M1bShawl",-.037,1.09)):
        tube(mesh,[(2.228,y,2.184),(2.182,y,2.175),(2.173,y,2.129),
                   (2.202,y-.022,2.071),(2.204,y,2.022)],.014,GILT,8)
        garment(mesh,y,2.026,cloth,slant,length)


def side_bay(mesh, blocks):
    """西墙的无号柜格（支线 N1）：与北墙柜列同一套台座、立梃和檐口，中间的门由 Unity 放（side13/PanelDoor）。

    全部尺寸由灰盒块推出：灰盒移位、重编房间，柜格就跟着走。门前后 10 cm 的行程和升起的 50 cm 留空。"""
    def span(name):
        center,size = xyz(blocks[name]["center"]),xyz(blocks[name]["size"])
        return center-size/2,center+size/2

    def put(x0,x1,y0,y1,z0,z1,mat,bevel=.005,grain=2):
        mesh.box(((x0+x1)/2,(y0+y1)/2,(z0+z1)/2),(x1-x0,y1-y0,z1-z0),mat,bevel=bevel,grain_axis=grain)

    (wall,south,_),(front,north,ledge) = span("Locker13_Ledge")
    (_,_,low),(face,_,sill) = span("Locker13_Below")
    (_,_,lintel),(_,_,top) = span("Locker13_Above")
    left,right = span("Locker13_S")[1].y,span("Locker13_N")[0].y
    # 台座：台面、柜身、上下压条、两块抬起的芯板
    put(wall,front,south,north,ledge-.072,ledge,WALNUT,.008,1)
    put(wall+.004,front-.016,south+.014,north-.014,.006,ledge-.066,WALNUT,.008)
    for z in (ledge-.15,.07):
        put(wall+.006,front+.004,south+.005,north-.005,z-.021,z+.021,EDGE,.006,1)
    middle = (south+north)/2
    for a,b in ((south,middle),(middle,north)):
        put(front-.030,front-.002,a+.032,b-.032,.135,ledge-.205,EDGE,.009)
        put(front-.014,front+.009,a+.062,b-.062,.175,ledge-.245,WALNUT,.005)
    # 暗格：四面板和背板；门框外侧两根立梃，正好夹住门的厚度
    put(wall+.001,wall+.018,left-.02,right+.02,sill-.02,lintel+.02,EDGE,.002)
    put(wall+.002,face-.001,south+.002,north-.002,low+.002,sill,WALNUT,.003,1)
    put(wall+.002,face-.002,south+.002,north-.002,lintel,top+.16,WALNUT,.003)
    rise = face+.118
    for a,b in ((south,left-.0025),(right+.0025,north)):
        put(wall+.003,rise,a,b,low+.003,top+.15,WALNUT,.005)
        put(rise-.012,rise+.009,a+.030,b-.030,low+.085,sill-.035,EDGE,.005)
        put(rise-.012,rise+.009,a+.030,b-.030,sill+.015,top-.085,EDGE,.005)
    # 门下的固定镶板与关着的门同一平面、同一种分格
    flush,a,b,c,d = face+.093,left+.004,right-.004,low+.005,sill-.0005
    put(face-.004,flush-.013,a,b,c,d,WALNUT,.003)
    for y0,y1 in ((a,a+.052),(b-.052,b)):
        put(face,flush,y0,y1,c,d,EDGE,.004)
    for z0,z1 in ((c,c+.052),(d-.052,d)):
        put(face,flush-.0012,a+.0526,b-.0526,z0,z1,EDGE,.004,1)
    put(face+.01,flush-.006,a+.075,b-.075,c+.075,d-.075,WALNUT,.006)
    # 檐口接北墙柜列的三道线（高度相同）；门升起时走到檐板背后
    lip = rise+.016
    put(lip,lip+.036,south-.014,north+.014,top-.012,top+.176,EDGE,.010,1)
    for y0,y1 in ((south-.0135,south+.02),(north-.02,north+.0135)):
        put(wall+.004,lip+.006,y0,y1,top-.0115,top+.174,EDGE,.006,0)
    put(wall+.005,lip+.047,south-.026,north+.026,top+.156,top+.236,GILT,.012,1)
    put(wall+.006,lip+.072,south-.046,north+.046,top+.2295,top+.3285,WALNUT,.014,1)


def build(buffers, room, config, origin, sources):
    shell = buffers["shell"]
    rug(shell,(.19,-1.533,0),1.71,1.64)
    for block in room["fixtures"]:
        if block["id"] == "CloakCounter":
            cabinet(shell,block,stone_top=True)
            continue
        if block["id"].startswith("Locker13_"):
            continue
        center,size = xyz(block["center"]),xyz(block["size"])
        shell.box(center,size,WALNUT,bevel=.004,grain_axis=2)
    side_bay(shell,{b["id"]:b for b in room["fixtures"] if b["id"].startswith("Locker13_")})
    for z,w,depth,h,mat in ((2.283,5.07,.49,.184,EDGE),(2.397,5.087,.51,.083,GILT),
                           (2.479,5.057,.56,.099,WALNUT)):
        shell.box((0,2.272,z),(w,depth,h),mat,bevel=.015,grain_axis=0)
    for x in (-1.99,-1.14,-.29,.56,1.41,2.24):
        wall_box(shell,room,"North",x,2.721,.053,.281,.132,.382,WALNUT)
        wall_box(shell,room,"North",x,2.721,.124,.197,.029,.25,EDGE)
    for x in (-1.90,-.64,.64,1.90):
        shell.box((x,0,3.601),(.133,4.96,.195),CEILING,bevel=.018)
    coat_rail(shell,room)
    # The moving number plate and its travel are clear of the counter and ledge rails.
    counter = next(b for b in room["fixtures"] if b["id"]=="CloakCounter")
    x,y,_ = xyz(counter["center"])
    w,d,_ = xyz(counter["size"])
    front = y-d/2
    for z,t,depth,mat in ((.121,.048,.062,EDGE),(.893,.019,.038,GILT),
                          (.912,.028,.052,WALNUT),(.958,.016,.019,GILT)):
        shell.box((x,front-.008,z),(w-(.079 if mat==WALNUT else .033),depth,t),mat,bevel=.003,grain_axis=0)
    for i in range(6):
        u = x+(i/5-.5)*(w-.061)
        shell.box((u,front-.016,.499),(.059,.046,.716),EDGE,bevel=.006,grain_axis=2)
        shell.box((u,front-.04,.518),(.017,.012,.662),GILT,bevel=.002)
    # The runtime dividers end at y=1.880. Project 12 mm past them.
    for i in range(-5,7):
        u = .42*i
        for z,h,mat in ((1.095,.362,EDGE),(1.905,.268,WALNUT),(2.116,.089,GILT)):
            if i in (0,1) and z > 1.3:
                continue
            shell.box((u,1.94,z),(.029,.144,h),mat,bevel=.004,grain_axis=2)
    for z,h,mat in ((.87,.044,EDGE),(.825,.027,GILT)):
        shell.box((0,1.597,z),(5.06,.04,h),mat,bevel=.004,grain_axis=0)
    for i in range(11):
        u = .42*(i-5)+.21
        shell.box((u,1.591,.433),(.389,.034,.647),EDGE,bevel=.007,grain_axis=2)
        shell.box((u,1.571,.432),(.351,.021,.594),WALNUT,bevel=.006,grain_axis=2)
    for y in (-.109,.51,1.131,1.751):
        for off in (-.055,.055):
            tube(shell,[(2.429,y,2.138+off),(2.403,y,2.138+off)],.012,GILT,8)
        tube(shell,[(2.463,y,2.052),(2.367,y,2.044),(2.284,y,2.10)],.016,EDGE,8)
    # 营业时使用的夹册、浅托盘和黄铜桌铃散在台面两端。
    folios(shell,-1.80,-.23,1.0,0,stack=5)
    shell.box((.53,-.287,1.019),(.392,.277,.041),WALNUT,bevel=.011)
    for x in (.351,.710):
        shell.box((x,-.287,1.05),(.036,.284,.034),EDGE,bevel=.007)
    for y in (-.409,-.166):
        shell.box((.53,y,1.045),(.326,.032,.029),EDGE,bevel=.007)
    lathe(shell,(-2.236,-.408,1.0),[(-.002,.082),(.015,.083),(.027,.071),
                                    (.071,.062),(.107,.034),(.113,.022)],GILT,24)
    lathe(shell,(-2.236,-.408,1.108),[(0,.020),(.04,.013),(.051,.017)],WALNUT,12)
