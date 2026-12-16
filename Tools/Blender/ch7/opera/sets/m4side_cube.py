"""八米旋转景片仓。四个轮流着地的舱面共用一套拼板和工作灯。"""
import math

from mathutils import Matrix, Vector

from geometry import openings
from sets.m4side_common import BRICK, IRON, LENS, STEEL, rod

PIVOT = Vector((0,0,4))
HALF = 4
# 运行时安全带从距标称墙面 2 mm 处开始，编译面必须在里面。
SKIN = 0.00155


def shell_face(mesh, pose, axial=False, door=None, upside_down=False):
    """拼板只分材质，五金与墙平齐。洞口沿用关卡，内外面在边缘斜接。"""
    low = -HALF + SKIN
    high = HALF - SKIN
    us = {low, high}
    vs = {low, high}
    cut = None
    if door:
        left,right,bottom,top,pad,_ = door
        cut = (left-pad,right+pad,bottom-4-(pad if bottom else 0),top-4+pad)
        if upside_down:
            cut = (cut[0],cut[1],-cut[3],-cut[2])
        us.update(cut[:2])
        vs.update(max(low,min(high,z)) for z in cut[2:])
    if not axial:
        us.update((-3.64,-3.57,-2.18,-2.13,-.91,-.86,.86,.91,2.13,2.18,3.57,3.64))
        vs.update((-3.65,-3.57,3.57,3.65))
    us, vs = sorted(us), sorted(vs)
    cells = set()
    for i,(a,b) in enumerate(zip(us,us[1:])):
        for j,(c,d) in enumerate(zip(vs,vs[1:])):
            u,v = (a+b)/2, (c+d)/2
            if cut is None or not (cut[0]<u<cut[1] and cut[2]<v<cut[3]):
                cells.add((i,j))

    def vertices(indices, outer=False):
        def edge(value):
            return math.copysign(HALF,value) if outer and abs(value) == high else value
        depth = HALF if outer else high
        return [PIVOT + pose @ Vector((edge(us[i]),edge(vs[j]),-depth)) for i,j in indices]

    def face(verts, material, coords=None):
        mesh.part(verts,[(0,1,2,3)],material,uvs=[coords] if coords else None)

    mesh.group = object()
    for i,j in sorted(cells):
        u,v = (us[i]+us[i+1])/2, (vs[j]+vs[j+1])/2
        mat = BRICK if axial else ("SideRecessSteel" if (
            3.57 < abs(v) < 3.65 or any(a<abs(u)<b for a,b in ((.86,.91),(2.13,2.18),(3.57,3.64))))
            else "SideCubeEdge" if abs(v)>3.65 or abs(u)>3.64
            else "SideCubeBoardAlt" if .91<abs(u)<2.13 else "SideCubeBoard")
        ij=[(i,j),(i+1,j),(i+1,j+1),(i,j+1)]
        inner,outer=vertices(ij),vertices(ij,True)
        uv = [(us[a]/1.2,vs[b]/1.2) if axial else (us[a],vs[b]/2.8) for a,b in ij]
        face(inner,mat,uv)
        face(outer[::-1],IRON)
        for k,neighbor in enumerate(((i,j-1),(i+1,j),(i,j+1),(i-1,j))):
            if neighbor not in cells:
                n=(k+1)%4
                face([inner[n],inner[k],outer[k],outer[n]],IRON)
    mesh.group=None


def end_fittings(shell, glow, side, pose):
    def p(x,y,z):
        return PIVOT + pose @ Vector((side*x,y,z))

    def part(x,y,z,depth,width,height,material,bevel=.012):
        shell.box((0,0,0),(depth,width,height),material,bevel=bevel,
                  transform=lambda v:p(x+v[0],y+v[1],z+v[2]),grain_axis=1)

    # 扁灯压在端墙角上。每组灯框、格栅和电缆口转 90° 原样重复。
    part(3.947,2.66,-2.66,.100,.718,.294,IRON,.027)
    part(3.897,2.66,-2.66,.037,.64,.229,STEEL,.013)
    glow.box((0,0,0),(.035,.548,.141),LENS,bevel=.016,
             transform=lambda v:p(3.875+v.x,2.66+v.y,-2.66+v.z))
    for dv in (-.277,-.162,0,.162,.277):
        part(3.855,2.66+dv,-2.66,.068,.028,.183,IRON,.008)
    for dv in (-.299,.299):
        for dz in (-.094,.094):
            rod(shell,p(3.883,2.66+dv,-2.66+dz),p(3.871,2.66+dv,-2.66+dz),.017,STEEL,8)
    rod(shell,p(3.971,2.991,-2.66),p(3.971,3.73,-2.66),.018,IRON)
    part(3.9475,3.732,-2.66,.099,.173,.161,IRON,.016)

    # 装卸工把用过的窄景片绑回木条座，留一段布边供抽取。
    part(3.9465,3.21,-1.64,.101,.81,1.57,"SideCubeEdge")
    for i,(dy,dz,mat) in enumerate(((-.157,.018,"SidePanelOchre"),(.025,-.043,"SideCanvas"),
                                   (.205,.028,"SidePanelSlate"))):
        part(3.884,3.205+dy,-1.64+dz,.065,.169,1.18+i*.108,mat,.012)
    for dz in (-.44,.44):
        part(3.839,3.21,-1.64+dz,.048,.82,.11,IRON,.009)
        for dy in (-.36,.36):
            rod(shell,p(3.829,3.21+dy,-1.64+dz),p(3.806,3.21+dy,-1.64+dz),.018,STEEL,10)


def build(buffers, room, config, origin, sources):
    shell,glow = buffers["shell"],buffers["glow"]
    # Blender 的 Y 为北。绕 X 转，地面、南墙、顶板、北墙的 UV 一并转动。
    radial = ("Floor","South","Ceiling","North")
    for i,wall in enumerate(radial):
        pose = Matrix.Rotation(-i*math.pi/2,3,"X")
        shell_face(shell,pose,door=next(openings(room,wall),None),upside_down=wall=="South")
    for side in (-1,1):
        shell_face(shell,Matrix.Rotation(-side*math.pi/2,3,"Y"),axial=True)
        axis_collar(shell, side)
        for turn in ((0, 2) if side > 0 else (1, 3)):
            print_rails(shell, side, turn)
        for i in range(4):
            end_fittings(shell,glow,side,Matrix.Rotation(i*math.pi/2,3,"X"))


def axis_collar(mesh, side):
    # The red rotation disc occupies the full 600 mm radius. Frame its rim
    # without painting over the signal, and index the four quarter stops.
    def p(x, r, angle):
        return PIVOT + Vector((side*x, r*math.cos(angle), r*math.sin(angle)))

    def turning(section, material):
        count = 64
        verts = [p(x,r,i*math.tau/count) for i in range(count) for x,r in section]
        n = len(section)
        faces = []
        for i in range(count):
            for j in range(n):
                a,b = i*n,(i+1)%count*n
                k = (j+1)%n
                f = (a+j,a+k,b+k,b+j)
                faces.append(f if side>0 else tuple(reversed(f)))
        mesh.part(verts,faces,material)

    turning([(3.9991,.604),(3.987,.805),(3.961,.805),(3.948,.79),
             (3.948,.628),(3.967,.604)],IRON)
    turning([(3.962,.621),(3.96,.669),(3.925,.669),(3.921,.658),
             (3.921,.628),(3.929,.621)],"SidePanelOchre")
    turning([(3.957,.768),(3.956,.786),(3.935,.786),(3.935,.768)],STEEL)
    for i in range(16):
        a=i*math.tau/16
        if i%4:
            rod(mesh,p(3.955,.718,a),p(3.933,.718,a),.022,STEEL,8)
        else:
            rot=Matrix.Rotation(a,3,"X")
            for depth,r,dimensions,mat in ((3.94,.824,(.089,.221,.19),IRON),
                                           (3.89,.795,(.019,.134,.062),"SidePanelOchre")):
                mesh.box((0,0,0),dimensions,mat,bevel=.006,
                         transform=lambda v: p(depth,r,a)+rot@v)


def print_rails(mesh, side, turn):
    # One clamp pair per existing printed playbill. The turn is undone in
    # the local end plane, matching the four runtime mounts in OperaBackstage.
    rot = Matrix.Rotation(turn*math.pi/2,3,"X")

    def p(x,y,z):
        return PIVOT + rot @ Vector((side*x,y,z-2.38))

    for height in (-.803,.803):
        mesh.box((0,0,0),(.071,1.373,.078),IRON,bevel=.011,grain_axis=1,
                 transform=lambda v:p(3.96,0,height)+rot@v)
        mesh.box((0,0,0),(.018,1.203,.016),"SidePanelOchre",bevel=.004,
                 transform=lambda v:p(3.924,0,height)+rot@v)
        for y in (-.63,.63):
            rod(mesh,p(3.937,y,height),p(3.904,y,height),.027,STEEL,10)
            rod(mesh,p(3.912,y,height),p(3.899,y,height),.014,IRON,6)
