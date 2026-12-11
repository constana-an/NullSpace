"""楼座的栏口、深色格顶和引座员柜台。"""
import math
from geometry import WALLS, openings, xyz
from interiors import holes_for, rail
from sets.m2aud_common import (CEILING, ENAMEL, GILT, WALNUT, carpet,
                              practical, tube, wall_band, wall_panel)


def build(buffers, room, config, origin, sources):
    shell, glow = buffers["shell"], buffers["glow"]
    w, length, h = xyz(room["size"])
    shell.box((0,0,h+.108),(w+.034,length+.025,.24),CEILING,uv_scale=1.2)
    carpet(shell,(.05,.04),(.97,13.49),10,angle=90)
    for wall,(axis,_) in WALLS.items():
        for z,height,inset,depth,mat in ((.144,.130,.012,.055,WALNUT),
                                         (.783,.111,.014,.081,WALNUT),(.865,.023,.037,.080,GILT),
                                         (h-.315,.053,.046,.106,WALNUT),
                                         (h-.255,.028,.076,.132,GILT),
                                         (h-.145,.142,.067,.155,CEILING),
                                         (h-.046,.026,.102,.177,GILT)):
            wall_band(shell,room,wall,z,height,inset,depth,mat)
        if axis==1:
            muntins(shell,room,wall)
    for u in (-5.93,-3.95,-1.98,0,1.98,3.95,5.93):
        shell.box((u,0,h-.067),(.131,2.558,.170),WALNUT,bevel=.020,grain_axis=1)
        shell.box((u,0,h-.153),(.038,2.473,.025),GILT,bevel=.006)
    for y in (-1.324,1.324):
        shell.box((0,y,h-.079),(w-.464,.145,.252),WALNUT,bevel=.018,grain_axis=0)
        shell.box((0,y,h-.208),(w-.533,.037,.026),GILT,bevel=.006)
    for u in (-4.94,-2.965,-.99,.99,2.965,4.94):
        for y in (-.637,.637):
            shell.box((u,y,h-.028),(1.68,1.103,.065),CEILING,bevel=.020,uv_scale=1.2)

    east_panel(shell,w/2)
    rail(shell,room,"North",False,1.0)
    for lamp in config["practicals"]:
        wall = lamp["wall"]
        practical(shell,glow,wall,lamp["offset"],lamp["height"],
                  xyz(room["size"])[WALLS[wall][0]]/2)
    desk = next(f for f in room["fixtures"] if f["id"]=="UsherDesk")
    usher_details(shell,room,desk)


def muntins(mesh,room,wall):
    sign = WALLS[wall][1]
    radius = xyz(room["size"]).y/2
    holes = holes_for(room,wall,trim=True)
    for x in (-6.35,-5.45,-4.45,-3.50,-2.55,-1.60,-.65,.30,1.25,2.20,3.15,4.10,5.05,6.00,6.76):
        if not any(a-.05<x<b+.05 and c<3.3 and d>.94 for a,b,c,d in holes):
            mesh.box((x,sign*(radius-.012),2.139),(.027,.044,2.405),WALNUT,bevel=.006,grain_axis=2)
            mesh.box((x,sign*(radius-.049),2.141),(.009,.037,2.353),GILT,bevel=.002)
        if not any(a-.09<x<b+.09 and c<.738 and d>.214 for a,b,c,d in holes):
            wall_panel(mesh,wall,radius,x-.35,x+.35,.269,.686,WALNUT)
    if wall=="North":
        for x in (-5.57,-2.43):
            mesh.box((x,radius-.020,1.566),(.090,.089,2.453),WALNUT,bevel=.015,grain_axis=2)



def east_panel(mesh,radius):
    # 长过道在东端收住。小幅青釉扇纹和池座的包厢饰件同材。
    wall_panel(mesh,"East",radius,-.923,.923,1.051,2.761,ENAMEL)
    for u in (-.92,.92):
        mesh.box((radius-.011,u,1.901),(.078,.067,1.77),WALNUT,bevel=.010,grain_axis=2)
    for z in (1.051,2.762):
        mesh.box((radius-.014,0,z),(.090,1.77,.071),WALNUT,bevel=.012,grain_axis=1)
    for r,height,depth in ((.421,.367,.015),(.363,.305,.019)):
        path=[(radius-depth,r*math.cos(t),1.928+height*math.sin(t))
              for t in (i*math.tau/48 for i in range(48))]
        tube(mesh,path,.016,GILT,sides=8,guide=(1,0,0),closed=True)
    for i in range(7):
        a=math.radians(34+i*19)
        path=[(radius-.018,k*.35*math.cos(a),1.759+k*.47*math.sin(a))
              for k in (.2,.60,.85,1)]
        tube(mesh,path,.013,GILT,sides=6,guide=(1,0,0))

def desk_top(mesh,room,x,y):
    lintel_left,_,_,_,frame,_ = next(h for h in openings(room,"North") if h[-1]=="windows")
    front,back = y-.4265,y+.3945
    left,right = x-.501,x+.501
    notch_left,notch_right = lintel_left-frame-.016,lintel_left+.015
    notch_depth = xyz(room["size"]).y/2-.067
    # 台面的后沿按窗框深度留缺口，两侧仍有完整座位采样面。
    shape = [(left,front),(right,front),(right,back),(notch_right,back),
             (notch_right,notch_depth),(notch_left,notch_depth),(notch_left,back),(left,back)]
    bevel = [(1,1),(-1,1),(-1,-1),(1,-1),(1,-1),(-1,-1),(-1,-1),(1,-1)]
    verts = [(u+du*b,v+dv*b,z) for z,b in ((.902,.007),(.909,0),(.943,0),(.950,.007))
             for (u,v),(du,dv) in zip(shape,bevel)]
    faces = [tuple(reversed(range(8))),tuple(range(24,32))]
    for ring in range(3):
        start=ring*8
        faces.extend((start+i,start+(i+1)%8,start+8+(i+1)%8,start+8+i) for i in range(8))
    mesh.part(verts,faces,WALNUT,uvs=[[(verts[i][1],verts[i][0]+verts[i][2]) for i in f]
                                   for f in faces])


def usher_details(mesh,room,desk):
    x,y,_ = xyz(desk["center"])
    # 窗边只保留架空的薄台面。柜体退到窗前，台顶仍与接力棒插槽共高。
    desk_top(mesh,room,x,y)
    mesh.box((x-.012,y-.079,.445),(.952,.695,.898),WALNUT,bevel=.012,grain_axis=2)
    mesh.box((x-.292,y+.337,.431),(.367,.143,.855),WALNUT,bevel=.014,grain_axis=2)
    # 台面中央留给接力棒插槽，柜左沿留一叠空白票套。
    mesh.box((x,y-.431,.447),(.791,.036,.372),ENAMEL,bevel=.012)
    mesh.box((x,y-.452,.607),(.732,.036,.037),WALNUT,bevel=.008,grain_axis=0)
    mesh.box((x-.345,y+.045,.960),(.164,.204,.027),"TicketDeskLeather",bevel=.007)
    for i in range(3):
        mesh.box((x-.351+i*.007,y+.045+i*.004,.978+i*.007),(.131,.159,.013),
                 "ScorePaper",bevel=.002)
    mesh.box((x+.36,y+.054,.959),(.122,.251,.025),"m2audCanvas",bevel=.006)
    mesh.box((x+.01,y-.469,.526),(.159,.036,.032),GILT,bevel=.007)
    # 最西侧座椅留着折好的旧披肩，丝绒表面还有压痕。
    mesh.box((-5.17,-1.17,.460),(.250,.322,.024),"m2audShawl",bevel=.011,uv_scale=.42)
    mesh.box((-5.19,-1.11,.478),(.213,.138,.018),"m2audShawl",bevel=.007,uv_scale=.42)
