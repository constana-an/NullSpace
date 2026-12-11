"""窗外池座的轮廓。所有坐标均沿用歌剧院的世界原点。"""
import math

from geometry import WALLS
from interiors import GILT, WALNUT


def build(buffers, room, config, origin, sources):
    vista = buffers["vista"]
    _, toward = WALLS[room["windows"][0]["wall"]]
    far = toward*7.72

    def box(center, size, material, bevel=0):
        local = tuple(v-o for v,o in zip(center,origin))
        vista.box(local,size,material,bevel=bevel)

    def arch(y, spring):
        steps = 14
        verts = []
        for i in range(steps+1):
            angle = math.pi*i/steps
            for depth,radius in ((.048,.91),(.048,.77),(.27,.77),(.27,.91)):
                verts.append((far+toward*depth-origin.x,
                              y+radius*math.cos(angle)-origin.y,
                              spring+radius*math.sin(angle)-origin.z))
        faces = [(0,1,2,3),(steps*4+3,steps*4+2,steps*4+1,steps*4)]
        for i in range(steps):
            for side in range(4):
                a,b = i*4+side,i*4+(side+1)%4
                faces.append((a,b,b+4,a+4))
        vista.part(verts,faces,"M2LogeVistaStone",uv_scale=.93)

    box((0,28,-.16),(15.46,25.8,.32),"M2LogeVistaFloor")
    box((far+toward*.86,28.12,5.02),(.28,25.98,10.38),"M2LogeVistaWall")
    # 只供烘焙的池座反弹面。
    buffers["obscured"].box((0,28-origin.y,-origin.z-.16),(14.6,24.4,.22),"Parquet",uv_scale=1.5)
    box((0,27.92,.008),(1.30,25.42,.027),"M2LogeVistaRunner")
    for n in range(14):
        y = 17.2+n*1.53
        for side in (-1,1):
            for seat in range(5):
                x = side*(1.22+seat*.80)
                box((x,y,.238),(.59,.53,.492),WALNUT,.025)
                box((x,y+.053,.489),(.51,.45,.106),"M2LogeVistaVelvet",.033)
                box((x,y-.205,.651),(.507,.143,.472),"M2LogeVistaVelvet",.045)
        if n < 12:
            box((far-toward*.018, y,1.42),(.16,.14,2.65),GILT,.028)

    # 对面楼座分成一跨一跨的墙面，横移时能看出前后层次。
    for y in (18.4,21.78,25.16,28.54,31.92,35.30,38.68):
        for z in (3.22,6.95):
            box((far+toward*.25,y,z),(.49,3.26,.96),"M2LogeVistaStone",.041)
            box((far-toward*.012,y,z+.389),(.19,3.27,.111),GILT,.022)
            for side in (-1,1):
                box((far+toward*.16,y+side*.84,z+.97),(.23,.16,1.18),
                    "M2LogeVistaStone",.021)
            arch(y,z+1.55)
            box((far+toward*.63,y,z+1.17),(.10,1.59,1.53),WALNUT)
    box((far+toward*.32,28.54,9.73),(.55,24.3,1.72),"M2LogeVistaStone")
    box((0,41.24,2.35),(15.44,.29,4.72),"M2LogeVistaWall")
    box((0,41.05,4.51),(15.48,.13,.19),GILT,.025)
    box((0,15.55,1.26),(15.45,.36,2.52),"M2LogeVistaWall")
    box((0,15.76,2.39),(15.37,.14,.11),GILT)
