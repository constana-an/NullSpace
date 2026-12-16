"""引座梯的石踏面、连续扶手和交班长凳。"""

import math

from mathutils import Vector

from geometry import xyz
from sets.m2foh_architecture import (
    chamfer_box, CEILING, DARK_STONE, EDGE, GILT, STONE, WALNUT,
    folios, handrail, rug, staircase, trim_band, tube, wall_box,
)


def build(buffers, room, config, origin, sources):
    shell = buffers["shell"]
    steps = staircase(shell,room["fixtures"][:-1],-1)
    p,s = xyz(room["fixtures"][-1]["center"]),xyz(room["fixtures"][-1]["size"])
    shell.box(p,s,STONE,bevel=.008,uv_scale=1.17)
    rug(shell,(.122,p.y,4.706),2.121,4.212,turns=True,repeats=2)
    rug(shell,(.42,4.74,0),1.45,3.76,turns=True,repeats=2)
    rail_steps = [(p+Vector((0,-.016,0)),s) for p,s in steps]
    handrail(shell,rail_steps,.069,-1,-3.17)
    handrail(shell,steps,-2.256,-1,-4.33,wall_mounted=True)
    # Anchor every wall arm with a backplate, reveal the top and bottom landings.
    for i,(step,size) in enumerate(steps):
        z = step.z+size.z/2
        if i%4==1:
            wall_box(shell,room,"West",step.y,z+.764,.022,.164,.068,.221,EDGE,.009)
            for dz in (-.077,.077):
                tube(shell,[(-2.41,step.y,z+.764+dz),(-2.38,step.y,z+.764+dz)],.015,GILT,8)
            tube(shell,[(-2.399,step.y,z+.688),(-2.318,step.y,z+.728),
                        (-2.296,step.y,z+.81)],.017,GILT,8)
        if i in (0,len(steps)-1):
            shell.box((step.x,step.y+.091,z+.001),(2.114,.023,.009),GILT,bevel=.002)
            shell.box((step.x,step.y+.055,z+.001),(2.118,.037,.011),EDGE,bevel=.003)
        for side in (-1,1):
            shell.box((step.x+side*1.099,step.y,z+.001),(.052,.278,.011),EDGE,bevel=.004)
    for lamp in config["m2fohSconces"]:
        u,z,wall = lamp["offset"],lamp["height"],lamp["wall"]
        wall_box(shell,room,wall,u,z,.01,.268,.061,.486,EDGE,.013)
        for sign in (-1,1):
            wall_box(shell,room,wall,u+sign*.114,z,.039,.018,.019,.419,GILT,.003)
    for step,size in steps:
        height = step.z+size.z/2
        shell.box((.046,step.y,height-.049),(.114,size.y-.006,.088),DARK_STONE,bevel=.008)
    for wall in ("North","South","West","East"):
        for z,h,dp,mat in ((.133,.22,.079,EDGE),(.79,.091,.113,WALNUT),
                           (7.45,.145,.282,CEILING),(7.33,.047,.188,GILT)):
            trim_band(shell,room,wall,z,h,dp,mat,.038)
    for y in (-5.18,-3.19,-1.19,.81,2.81,4.81):
        # 高位木肋拉出上楼纵深。
        shell.box((0,y,7.427),(4.813,.173,.34),CEILING,bevel=.02)
        shell.box((0,y,7.251),(4.51,.095,.05),EDGE,bevel=.009)
    # The last rise belongs to the landing collider, not to StairU_23.
    lip = Vector((steps[0][0].x,p.y+s.y/2-.15,p.z))
    stair_carpet(shell, steps+[(lip,Vector((2.5,.30,s.z)))])
    landing_screen(shell)
    shell.box((.069,-3.17,4.571),(.147,.14,.187),EDGE,bevel=.014)
    shell.box((.069,-3.17,4.625),(.193,.192,.026),GILT,bevel=.005)
    stair_panelling(shell, steps)
    landing(shell, room)
    # 交班长凳、节目册和带背带的无灯工具包，设在引座梯脚旁。
    x,y = 1.75,1.86
    shell.box((x,y,.459),(.59,1.01,.087),WALNUT,bevel=.015,grain_axis=1)
    for u in (x-.22,x+.22):
        for v in (y-.407,y+.407):
            shell.box((u,v,.215),(.07,.07,.432),WALNUT,bevel=.01)
    folios(shell,x+.03,y+.266,.502,-16,stack=3)
    shell.box((x-.06,y-.202,.628),(.32,.296,.258),"TicketDeskLeather",bevel=.042)
    shell.box((x-.074,y-.26,.725),(.29,.235,.071),"CloakBrown",bevel=.021)
    tube(shell,[(x-.14,y-.24,.734),(x-.125,y-.24,.794),(x+.015,y-.24,.794),
                (x+.05,y-.24,.733)],.016,WALNUT,8)


def stair_carpet(mesh, steps):
    """连续的织纹绕过踏步鼻口，两边露出石踏面。"""
    x = steps[0][0].x
    path = []
    bottom = 0
    for p, s in steps:
        y, z = p.y+s.y/2, p.z+s.z/2
        path.extend([(y+.026,bottom+.009),(y+.026,z-.014),
                     (y+.021,z+.001),(y+.008,z+.009)])
        # Brass stair rods nest at the foot of each riser.
        tube(mesh,[(x+sign*.806,y+.035,bottom+.016) for sign in (-1,1)],.010,GILT,10)
        for sign in (-1,1):
            u = x+sign*.763
            chamfer_box(mesh,(u,y+.025,bottom+.009),(.065,.071,.027),EDGE,.005)
            tube(mesh,[(u+sign*a,y+.035,bottom+.017) for a in (-.011,.013)],.016,GILT,12)
        bottom = z
    path += [(y-.258,bottom+.009),(y-.27,bottom-.009)]
    # Solid backing follows the profile, leaving a clean bound edge.
    count = len(path)
    outline = path + [(y-.011,z-.021) for y,z in reversed(path)]
    n = len(outline)
    vertices = [(x+side*.731,y,z) for side in (-1,1) for y,z in outline]
    faces,uvs = [],[]
    length = 0
    for i,(y,z) in enumerate(outline):
        j = (i+1)%n
        end = length+math.dist((y,z),outline[j])/1.54
        faces.append((i,j,j+n,i+n))
        uvs.append([(0,length),(0,end),(1,end),(1,length)])
        length = end
    for offset in (0,n):
        for i in range(count-1):
            face = (i,i+1,n-2-i,n-1-i)
            faces.append(tuple(offset+j for j in face))
            uvs.append([outline[j] for j in face])
    mesh.part(vertices,faces,"RunnerVelvet",uvs=uvs)


def stair_panelling(mesh, steps):
    # The lower edge runs below the step line. Panels on the open side
    # conceal the full stair mass when seen from the usher's bench.
    first, last = steps[0],steps[-1]
    y0 = first[0].y+first[1].y/2
    top = last[0].z+last[1].z/2
    y1 = last[0].y-last[1].y/2
    pitch = top/(y0-y1)

    def band(x, start, end, offset, depth, height, mat):
        mesh.box((x,(start+end)/2,offset),(depth,start-end,height),mat,
                 bevel=min(.006,depth*.21,height*.22),grain_axis=1,
                 transform=lambda p: Vector((p.x,p.y,p.z+(y0-p.y)*pitch)))

    for x,offset,depth,height,mat in (
        (-2.427,.359,.074,.954,WALNUT),(-2.377,.154,.059,.152,EDGE),
        (-2.361,.229,.044,.019,GILT),(-2.381,.663,.055,.069,EDGE),
        (-2.359,.713,.058,.022,GILT),(-2.374,.764,.068,.065,WALNUT),
        (.054,-.149,.094,.146,EDGE),(.101,-.118,.036,.026,GILT)):
        band(x,y0-.059+offset*.124,y1-depth*.64+offset*.119,offset,depth,height,mat)
    for i in range(8):
        a = y0-i*(y0-y1)/8
        b = y0-(i+1)*(y0-y1)/8
        band(-2.376,a-.06,b+.06,.424,.027,.326,EDGE)
        for off in (.304,.547):
            band(-2.356,a-.094,b+.094,off,.016,.017,WALNUT)
        for y in (a-.11,b+.11):
            mesh.box((-2.353,y,(y0-y)*pitch+.424),(.031,.026,.211),WALNUT,bevel=.004)
        mesh.box((-2.367,a-.008,(y0-a)*pitch+.457),(.062,.076,.371),WALNUT,bevel=.008)
        if i==0:
            continue
        # Framed panels have a common plinth and a sloping head.
        h = (y0-a)*pitch-.175
        mesh.box((.042,(a+b)/2,h*.5),(.046,a-b-.015,h+.009),EDGE,grain_axis=2)
        mesh.box((.066,b+.011,h*.5),(.067,.062,h+.058),WALNUT,bevel=.007)
        if h>.48:
            chamfer_box(mesh,(.069,(a+b)/2,h*.5),(.024,a-b-.161,h-.24),WALNUT,.009,grain_axis=2)
            for z in (.123,h-.123):
                mesh.box((.084,(a+b)/2,z),(.018,a-b-.146,.021),GILT,bevel=.004)
    band(.044,y0-.891,y1+.015,-.393,.037,.475,WALNUT)
    mesh.box((.084,-.36,.096),(.079,6.19,.187),EDGE,bevel=.011,grain_axis=1)


def landing(mesh, room):
    # Carry the sloping rail onto the gallery, stopping at the door casing.
    for wall, u, length in (("West",-4.631,2.451),("South",0,4.568)):
        for z,h,d,inset,mat in ((5.072,.878,.082,.031,WALNUT),
                                (4.79,.164,.108,.065,EDGE),
                                (5.387,.041,.039,.089,GILT),
                                (5.452,.097,.12,.071,EDGE),
                                (5.523,.028,.111,.075,GILT)):
            wall_box(mesh,room,wall,u,z,inset,length-h*.17,d,h,mat,.006)
        n = 3 if wall=="West" else 5
        for i in range(n):
            center = u+length*((i+.5)/n-.5)
            wall_box(mesh,room,wall,center,5.124,.079,length/n-.076,.045,.437,EDGE)
            wall_box(mesh,room,wall,center,5.124,.102,length/n-.161,.024,.362,WALNUT)
    # A shallow arched niche with a wire-strung lyre opposite the flight.
    cx,cz = .755,6.324
    def plaque(r,depth,mat):
        arc = [(cx+r*math.cos(i*math.pi/32),cz+r*math.sin(i*math.pi/32)) for i in range(33)]
        profile = [(cx-r,5.53-depth*.25),(cx+r,5.53-depth*.25)] + arc
        n = len(profile)
        verts = [(x,y,z) for y in (-6.002-depth*.12,-6+depth) for x,z in profile]
        faces = [tuple(range(n)),tuple(range(n,2*n))]
        faces += [(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
        mesh.part(verts,faces,mat,uv_scale=1.2)
    plaque(.821,.057,EDGE)
    plaque(.716,.077,"DressingWallpaper")
    for r,depth,size,mat in ((.781,.072,.041,WALNUT),(.729,.086,.014,GILT),
                             (.661,.078,.008,GILT)):
        path = [(cx+r,5.507)]+[(cx+r*math.cos(i*math.pi/32),cz+r*math.sin(i*math.pi/32))
                               for i in range(33)]+[(cx-r,5.507)]
        tube(mesh,[(x,-6+depth,z) for x,z in path],size,mat,10)
    arm = [(0,5.861),(.154,5.884),(.258,5.939),(.327,6.043),
           (.332,6.201),(.301,6.347),(.332,6.464),(.446,6.545)]
    curve = [(-x,z) for x,z in arm[:0:-1]]+arm
    for y,r,scale,mat in ((-5.913,.059,1.,EDGE),(-5.867,.033,1.036,GILT)):
        tube(mesh,[(cx+x*scale,y,z) for x,z in curve],r,mat,12)
    for side in (-1,1):
        tube(mesh,[(cx+side*.46,-5.94,6.537),(cx+side*.46,-5.833,6.537)],.051,GILT,14)
    for width,z,h in ((.741,6.431,.043),(.437,5.849,.058),(.526,5.786,.043)):
        chamfer_box(mesh,(cx,-5.887,z),(width,.091,h),GILT,.009)
    for i in range(-3,4):
        x = cx+i*.061
        tube(mesh,[(x,-5.878,5.85),(x,-5.878,6.485)],.009,GILT,8)
        tube(mesh,[(x,-5.893,6.466),(x,-5.844,6.466)],.018,GILT,8)


def landing_screen(mesh):
    """楼梯侧面延续到平台下方的木格栅与半圆扇饰。"""
    center = 1.247
    def panel(x, y, z, w, d, h, mat, grain=2):
        chamfer_box(mesh,(x,y,z),(w,d,h),mat,min(.009,d*.23,h*.2),grain_axis=grain)

    panel(center,-3.385,2.324,2.29,.064,4.66,EDGE)
    for z,h,w,d,mat in ((.113,.226,2.306,.096,DARK_STONE),(.988,.114,2.25,.091,WALNUT),
                       (1.062,.018,2.31,.087,GILT),(2.951,.125,2.286,.094,WALNUT),
                       (3.038,.021,2.219,.083,GILT),(4.34,.224,2.305,.085,WALNUT),
                       (4.481,.035,2.264,.103,GILT),(4.569,.118,2.323,.098,EDGE)):
        panel(center,-3.346,z,w,d,h,mat,0)
    for side in (-1,1):
        panel(center+side*1.039,-3.335,2.246,.152,.085,4.105,WALNUT)
        panel(center+side*1.041,-3.293,2.14,.028,.016,3.711,GILT)
    for i in (-1,0,1):
        x = center+i*.626
        panel(x,-3.349,.569,.548,.038,.588,WALNUT)
        panel(x,-3.328,.578,.459,.021,.481,EDGE)
        for off in (-.266,.266):
            panel(x+off,-3.327,1.985,.054,.055,1.775,WALNUT)
        for j in range(13):
            z = 1.181+j*.132
            panel(x,-3.34,z,.468,.045,.091,WALNUT,0)
            panel(x,-3.313,z-.032,.451,.017,.028,EDGE,0)
    for radius,depth,thick,mat in ((.91,-3.346,.048,WALNUT),(.84,-3.334,.014,GILT),
                                  (.269,-3.339,.037,WALNUT),(.216,-3.342,.021,GILT)):
        tube(mesh,[(center+radius*math.cos(j*math.pi/32),depth,3.081+radius*math.sin(j*math.pi/32))
                   for j in range(33)],thick,mat,10)
    for i in range(1,12):
        a = i*math.pi/12
        tube(mesh,[(center+r*math.cos(a),-3.34,3.081+r*math.sin(a)) for r in (.244,.88)],.016,GILT,8)
