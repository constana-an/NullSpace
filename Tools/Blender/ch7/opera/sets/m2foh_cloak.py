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


# 衣钩（试玩评审 2026-12-21）：整排往南挪 0.86 m，站在柜台前看北墙那排 13 格不被大衣挡住，东口通路宽度不变。
HOOKS = (-.969,-.349,.271,.891)


def coat_rail(mesh, room):
    wall_box(mesh,room,"East",-.05,2.123,.039,2.140,.102,.233,WALNUT)
    x = 2.358
    for y in HOOKS:
        tube(mesh,[(2.50,y,2.121),(x,y,2.08),(2.264,y,2.123),(2.22,y,2.218)],.032,GILT,12)
        wall_box(mesh,room,"East",y,2.138,.106,.079,.064,.134,EDGE,.012)
        # 挂钩下是无字的固定存衣牌，靠位置区分，避开 07 柜的玩法提示。
        mesh.box((2.462,y,1.982),(.033,.091,.077),GILT,bevel=.012)
    # 三件挂在南边三个钩上，最北的钩留空。
    for y,cloth,slant,length in ((HOOKS[0],"CloakBlue",-.014,1.20),(HOOKS[1],"CloakBrown",.036,1.33),
                                  (HOOKS[2],"M1bShawl",-.037,1.09)):
        tube(mesh,[(2.228,y,2.184),(2.182,y,2.175),(2.173,y,2.129),
                   (2.202,y-.022,2.071),(2.204,y,2.022)],.014,GILT,8)
        garment(mesh,y,2.026,cloth,slant,length)


def build(buffers, room, config, origin, sources):
    shell = buffers["shell"]
    rug(shell,(.19,-1.533,0),1.71,1.64)
    for block in room["fixtures"]:
        if block["id"] == "CloakCounter":
            cabinet(shell,block,stone_top=True)
            continue
        center,size = xyz(block["center"]),xyz(block["size"])
        shell.box(center,size,WALNUT,bevel=.004,grain_axis=2)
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
    # 柜格从关卡读：北墙一排 13 格（支线 N1 的 13 号是最后一格，用户 2026-12-20），07 与 13 号有会上滑的门。
    holders = sorted(xyz(s["position"]).x for s in room["itemSlots"] if s["id"].startswith("Locker_"))
    assert len(holders) == 13, holders
    cell = holders[1]-holders[0]
    sliding = [xyz(p["center"]).x for p in room["platforms"] if p["id"].startswith("Locker")]
    # The runtime dividers end at y=1.880. Project 12 mm past them. Between cells only (the row's ends meet the walls);
    # above the ledge rail they stop beside a sliding door.
    for k in range(1,len(holders)):
        u = holders[k]-cell/2
        for z,h,mat in ((1.095,.362,EDGE),(1.905,.268,WALNUT),(2.116,.089,GILT)):
            if z > 1.3 and any(abs(abs(u-x)-cell/2) < 1e-3 for x in sliding):
                continue
            shell.box((u,1.94,z),(.029,.144,h),mat,bevel=.004,grain_axis=2)
    for z,h,mat in ((.87,.044,EDGE),(.825,.027,GILT)):
        shell.box((0,1.597,z),(5.06,.04,h),mat,bevel=.004,grain_axis=0)
    for u in holders[1:]:
        shell.box((u,1.591,.433),(cell-.031,.034,.647),EDGE,bevel=.007,grain_axis=2)
        shell.box((u,1.571,.432),(cell-.069,.021,.594),WALNUT,bevel=.006,grain_axis=2)
    for y in HOOKS:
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
