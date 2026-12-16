"""绿休息室的软包、镜台与戏服。三只节目单托架沿用关卡盒。"""
import math

from geometry import xyz
from interiors import lathe
from sets.m4side_common import BRASS, IRON, LENS, OAK, STEEL, rod, tube, wall_box

VELVET = "SideOliveVelvet"
PIPING = "SideGoldCloth"
IVORY = "SidePorcelain"


def seat_pad(mesh, x, y, h):
    # Roll the edge under the welt and keep the crown at the authored seat height.
    verts, faces = [], []
    for dz, inset in ((-.137,.038),(-.122,.014),(-.094,.003),(-.063,0),
                      (-.037,.004),(-.019,.018),(-.007,.061),(0,.153)):
        a, b = .311-inset, .334-inset
        r = min(.048, b*.4)
        start = len(verts)
        for corner,(sx,sy) in enumerate(((1,1),(-1,1),(-1,-1),(1,-1))):
            for j in range(5):
                angle = (corner+j/4)*math.pi/2
                verts.append((x+sx*(a-r)+r*math.cos(angle),
                              y+sy*(b-r)+r*math.sin(angle), h+dz))
        n = len(verts)-start
        if not start:
            faces.append(tuple(reversed(range(n))))
        else:
            for i in range(n):
                u, v = start+i, start+(i+1)%n
                faces.append((u-n,v-n,v,u))
        if dz == -.063:
            # Both ends of the piping disappear into the backrest.
            welt = [(x+.309,y-.135,h+dz)]
            for px, py, pz in verts[start:start+n//2]:
                welt.append((x+(px-x)*.993,py,pz))
            welt.append((x-.309,y-.135,h+dz))
    faces.append(tuple(range(start,start+n)))
    mesh.part(verts,faces,VELVET,uv_scale=.48,smooth=True)
    tube(mesh,welt,.0035,PIPING,8)


def settee(mesh, fixture):
    x,y,z = xyz(fixture["center"])
    w,d,h = xyz(fixture["size"])
    for sign in (-1,1):
        for depth in (-1,1):
            mesh.box((x+sign*.80,y+depth*.255,.133),(.103,.105,.27),OAK,bevel=.017,grain_axis=2)
    mesh.box((x,y,.253),(w-.02,d-.01,.135),OAK,bevel=.034,grain_axis=0)
    mesh.box((x,y-.271,.575),(w-.052,.151,.689),OAK,bevel=.045)
    # A continuous upholstered skin, pinched at the buttons and rolled into the oak.
    mesh.box((x,y-.219,.628),(w-.17,.113,.557),VELVET,bevel=.029,uv_scale=.5)
    verts,faces,uvs = [],[],[]
    pitch = .20
    buttons = 8
    columns = buttons*8+4
    for j,v in enumerate((-.235,-.203,-.156,-.106,-.052,-.021,0,.021,.052,.106,.156,.213,.239,.255)):
        for i in range(columns+1):
            u = (i-columns/2)*pitch/8
            off = u%pitch-pitch/2
            tuft = math.exp(-((off/.050)**2 + (v/.064)**2))
            crease = math.exp(-((abs(off)-abs(v)*.64)/.019)**2)*math.exp(-(v/.13)**2)
            depth = -.078-.014*tuft-.004*crease-.014*(v/.25)**2
            depth -= .088*max(0,(abs(u)-.802)/.048)**2
            depth -= .088*max(0,(abs(v-.01)-.205)/.04)**2
            verts.append((x+u,y+depth,.659+v))
            if i and j:
                k = len(verts)-1
                face = (k-columns-2,k-1,k,k-columns-1)
                faces.append(face)
                uvs.append([((verts[q][0]-x)*2,verts[q][2]*2) for q in face])
    mesh.part(verts,faces,VELVET,smooth=True,uvs=uvs)
    for i in (-1,0,1):
        seat_pad(mesh,x+.626*i,y+.007,h)
    tube(mesh,[(x+u,y-.156,z) for u,z in ((-.85,.494),(-.85,.856),(-.826,.901),
               (-.793,.911),(.793,.911),(.826,.901),(.85,.856),(.85,.494))],.011,PIPING)
    for i in (-1,1):
        arm = x+i*(w/2-.058)
        mesh.box((arm,y+.018,.468),(.115,.573,.218),VELVET,bevel=.032,uv_scale=.5)
        mesh.box((arm,y+.026,.544),(.129,.604,.086),OAK,bevel=.019,grain_axis=1)
    for i in range(buttons):
        center = x+(i-(buttons-1)/2)*pitch
        # Rotate the capped button onto +Y without reversing its winding.
        lathe(mesh,(0,0,0),[(-.016,.013),(-.004,.019),(.002,.019),(.007,.016),(.010,.008)],
              BRASS,12,lambda v: (center+v[0],y-.081+v[2],.659-v[1]))


def oval(mesh, center, width, height, start, end, material):
    x,y,z = center
    lathe(mesh,(0,0,0),[(start,1),(end,1)],material,48,
          lambda v: (x+v[0]*width/2,y-v[2],z+v[1]*height/2))


def vanity(mesh, glow):
    x,y = -.89,2.15
    for xx in (x-.593,x+.593):
        for yy in (y-.196,y+.201):
            mesh.box((xx,yy,.399),(.075,.076,.80),OAK,bevel=.013,grain_axis=2)
            rod(mesh,(xx,yy,.019),(xx,yy,.098),.035,BRASS,12)
    mesh.box((x,y,.728),(1.25,.50,.184),OAK,bevel=.018,grain_axis=0)
    mesh.box((x,y,.847),(1.415,.613,.074),OAK,bevel=.018,grain_axis=0)
    for xx in (x-.397,x,x+.397):
        mesh.box((xx,y-.259,.737),(.358,.039,.128),OAK,bevel=.008,grain_axis=0)
        rod(mesh,(xx-.031,y-.278,.737),(xx+.031,y-.278,.737),.011,BRASS)
        for sign in (-1,1):
            rod(mesh,(xx+sign*.03,y-.27,.737),(xx+sign*.03,y-.299,.737),.012,BRASS)
    oval(mesh,(x,2.47,1.485),1.015,1.194,-.047,.047,OAK)
    oval(mesh,(x,2.424,1.485),.966,1.136,-.006,.014,BRASS)
    oval(mesh,(x,2.405,1.485),.91,1.079,-.007,.005,"SideMirror")
    mesh.box((x,2.429,.948),(.69,.143,.178),OAK,bevel=.027)
    for sign in (-1,1):
        xx=x+sign*.627
        oval(mesh,(xx,2.459,1.76),.165,.243,-.044,.038,IRON)
        oval(mesh,(xx,2.412,1.762),.127,.194,-.005,.022,BRASS)
        oval(glow,(xx,2.38,1.762),.099,.168,-.015,.012,LENS)
    # 镜台上放着粉盒和刷子，窄凳推进桌下。
    for xx in (x-.19,x+.19):
        for yy in (1.69,2.0):
            rod(mesh,(xx,yy,-.004),(xx,yy,.392),.026,OAK)
    mesh.box((x,1.845,.401),(.503,.399,.076),VELVET,bevel=.034,uv_scale=.45)
    # 镜台上的粉盒和刷子。
    lathe(mesh,(x-.461,y-.138,.879),[(0,.075),(.016,.078),(.035,.073)],BRASS,24)
    lathe(mesh,(x-.461,y-.138,.91),[(0,.068),(.011,.071),(.018,.063)],"SideOchre",24)
    mesh.box((x+.43,y-.138,.895),(.104,.211,.035),OAK,bevel=.012)
    mesh.box((x+.43,y-.185,.924),(.077,.091,.031),"SideCanvas",bevel=.012)
    lathe(mesh,(x+.49,y+.099,.877),[(0,.035),(.013,.047),(.068,.048),(.084,.039)],IVORY,20)


def costume(mesh, x, y, z, material, long):
    # 衣料周向起伏随下摆加深，表现垂坠和褶皱。
    profile = [(-long,.224,.108),(-long+.056,.219,.117),(-.47,.142,.089),
               (-.299,.155,.107),(-.132,.176,.11),(-.033,.228,.081),(.027,.080,.058)]
    sides=32
    verts=[]
    for i,(h,rx,ry) in enumerate(profile):
        for j in range(sides):
            a=j*math.tau/sides
            fold = 1 + .07*math.cos(5*a+.23*i)+.035*math.sin(9*a-.47*i)
            verts.append((x+rx*math.cos(a)*fold,y+ry*math.sin(a)*fold,z+h+.012*math.sin(3*a)))
    faces=[tuple(reversed(range(sides)))]
    for i in range(len(profile)-1):
        faces.extend((i*sides+j,i*sides+(j+1)%sides,(i+1)*sides+(j+1)%sides,(i+1)*sides+j)
                     for j in range(sides))
    faces.append(tuple(range(len(verts)-sides,len(verts))))
    mesh.part(verts,faces,material,uv_scale=.65,smooth=True)
    for sign in (-1,1):
        tube(mesh,[(x+sign*u,y+v,z+h) for u,v,h in ((.178,0,-.066),(.227,-.011,-.182),
                                                     (.255,-.019,-.341),(.248,-.028,-.55))],
             (.077,.082,.060,.047),material,16)
        rod(mesh,(x+sign*.248,y-.028,z-.533),(x+sign*.248,y-.028,z-.58),.049,PIPING,16)
    for i in range(5):
        button_z=z-.157-i*.079
        rod(mesh,(x+.016,y-.088,button_z),(x+.016,y-.124,button_z),.009,BRASS,10)
    tube(mesh,[(x-.048,y-.029,z+.005),(x,y-.051,z+.08),(x+.014,y,z+.143),
                (x+.003,y+.042,z+.144),(x,y+.067,z+.092)],.011,STEEL)


def tea(mesh):
    x,y = 1.61,-2.063
    for a,b in ((-.23,-.17),(.195,-.17),(-.193,.187),(.22,.169)):
        rod(mesh,(x+a,y+b,-.004),(x+a*.77,y+b*.76,.552),.029,OAK,12)
    lathe(mesh,(x,y,.548),[(0,.29),(.034,.323),(.061,.319)],OAK,36)
    z=.609
    lathe(mesh,(x,y,z),[(0,.237),(.008,.256),(.020,.260),(.026,.245)],BRASS,36)
    x-=.063
    z+=.024
    lathe(mesh,(x,y,z),[(0,.064),(.019,.081),(.049,.097),(.106,.096),
                         (.141,.070),(.158,.045)],IVORY,36)
    lathe(mesh,(x,y,z),[(.145,.045),(.152,.056),(.164,.038),(.178,.012),(.190,.017)],IVORY,32)
    tube(mesh,[(x-.065,y,z+.12),(x-.121,y,z+.137),(x-.151,y,z+.098),
               (x-.140,y,z+.049),(x-.08,y,z+.043)],.013,IVORY)
    tube(mesh,[(x+.079,y,z+.068),(x+.128,y,z+.087),(x+.168,y,z+.138),
               (x+.184,y,z+.146)],(.035,.028,.018,.013),IVORY)
    for u,v in ((.133,-.105),(-.08,.133)):
        cx,cy = x+u,y+v
        lathe(mesh,(cx,cy,z),[(0,.045),(.009,.058),(.017,.052)],IVORY,28)
        lathe(mesh,(cx,cy,z+.015),[(0,.026),(.014,.028),(.050,.045),(.064,.045),
                                  (.065,.039),(.050,.038),(.016,.019)],IVORY,28)
        lathe(mesh,(cx,cy,z+.038),[(0,.032),(.004,.037)],"SideTea",20)
        tube(mesh,[(cx+.026,cy,z+.028),(cx+.055,cy,z+.032),(cx+.062,cy,z+.053),
                   (cx+.046,cy,z+.067),(cx+.036,cy,z+.065)],.007,IVORY,8)


def holders(shell, room):
    # 运行时符号在 x=2.22，画板留在它们后方。
    wall_box(shell,room,"East",1.075,1.912,-.003,.032,1.235,1.73,OAK,.010)
    wall_box(shell,room,"East",1.075,1.912,.008,.027,1.122,1.604,"SideCanvas",.005)
    for y in (.491,1.658):
        wall_box(shell,room,"East",y,1.911,.029,.040,.021,1.625,BRASS,.004)
    for z in (1.082,2.744):
        wall_box(shell,room,"East",1.075,z,.027,.038,1.186,.023,BRASS,.004)
    for f in room["fixtures"]:
        if not f["id"].startswith("HolderLedge_"):
            continue
        x,y,z = xyz(f["center"])
        top=z+.017
        shell.box((x+.038,y,top-.031),(.428,.428,.062),OAK,bevel=.006,grain_axis=1)
        shell.box((x+.057,y,top-.057),(.37,.462,.043),IRON,bevel=.008)
        for side in (-1,1):
            rod(shell,(x-.132,y+side*.177,top-.044),(x-.149,y+side*.177,top-.044),.009,BRASS,10)


def build(buffers, room, config, origin, sources):
    shell,glow = buffers["shell"],buffers["glow"]
    settee(shell,next(f for f in room["fixtures"] if f["id"] == "Settee"))
    vanity(shell,glow)
    tea(shell)
    holders(shell,room)

    shell.box((1.222,2.48,2.377),(1.57,.065,.23),OAK,bevel=.016,grain_axis=0)
    rod(shell,(.55,2.16,2.37),(1.757,2.16,2.37),.022,IRON)
    for x in (.572,1.732):
        tube(shell,[(x,2.499,2.294),(x,2.327,2.294),(x,2.203,2.317),
                    (x,2.162,2.369)],.023,IRON)
        shell.box((x,2.429,2.364),(.113,.058,.201),IRON,bevel=.013)
        rod(shell,(x,2.405,2.415),(x,2.387,2.415),.014,BRASS,10)
        rod(shell,(x-.048,2.16,2.37),(x+.048,2.16,2.37),.034,BRASS)
        rod(shell,(x,2.447,2.274),(x,2.198,2.342),.016,BRASS)
    for x in (.816,1.417):
        tube(shell,[(x-.214,2.164,2.075),(x,2.166,2.198),(x+.214,2.164,2.075)],.019,OAK)
    # Return the glazed dado at each corner with a rolled metal edge.
    for x in (-2.218,2.218):
        for y in (-2.468,2.468):
            shell.box((x,y,.852),(.105,.098,.044),BRASS,bevel=.007)
            shell.box((x,y,1.971),(.072,.069,2.218),OAK,bevel=.013,grain_axis=2)
    # 两件戏服挂在同一根杆上。
    costume(shell,.816,2.162,2.21,"SidePlumVelvet",1.36)
    costume(shell,1.417,2.165,2.211,"SideBlueCloth",1.17)

    # 戏服下方的收纳箱。
    shell.box((1.66,2.206,.136),(.556,.463,.27),OAK,bevel=.023)
    shell.box((1.66,2.204,.277),(.572,.487,.073),OAK,bevel=.025,
              transform=lambda p:(p.x,p.y,p.z+.09*(p.y-2.204)))
    shell.box((1.66,1.963,.245),(.128,.023,.08),BRASS,bevel=.012)
    tube(shell,[(1.57,1.972,.197),(1.593,1.938,.194),(1.727,1.939,.195),
                (1.752,1.972,.197)],.013,IRON)
