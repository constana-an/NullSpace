"""Green salon wallpaper and the shared upholstered settee, in metres."""

from math import cos, copysign, exp, hypot, pi, sin, sqrt, tau

import numpy as np
from mathutils import Vector


FINISHES = {
    "SalonWallpaper": ("FFFFFF", 0, .82, "SalonWallpaper", 0),
    "SalonSide": ("FFFFFF", 0, .74, "SalonBluePanel", 0),
    "SalonVelvet": ("FFFFFF", 0, .79, "SalonVelvet", 0),
    "SalonSeat": ("FFFFFF", 0, .74, "SalonSeat", 0),
    "SalonWelt": ("6D2640", 0, .76, "", 0),
    "SalonPictureDiffuser": ("FFE5BD", 0, .53, "", .64),
}
NORMAL_STRENGTH = {"SalonVelvet": .22, "SalonSeat": .31}
UPHOLSTERY = {"SalonVelvet", "SalonSeat", "SalonWelt"}


def dressing_wallpaper(raw):
    """Reflect the source across each edge to make a continuous two-by-two repeat."""
    across = np.concatenate((raw, raw[:, ::-1]), axis=1)
    return np.concatenate((across, across[::-1]), axis=0)


def maps(raw, bitmap):
    """Keep the source flower drawing and grade the ground separately from the ornament."""
    tone = raw @ np.array([.213, .715, .072])
    low, high = np.percentile(tone, (6, 93))
    motif = np.clip((tone-low)/max(high-low, .001), 0., 1.)
    motif = motif*motif*(3.-2.*motif)

    def tint(field, dark, pale):
        return np.array(dark)+field[...,None]*(np.array(pale)-np.array(dark))

    def mirror_tile(field):
        across = np.concatenate((field, field[:, -2:0:-1]), axis=1)
        return np.concatenate((across, across[-2:0:-1]), axis=0)

    foliage = tint(mirror_tile(motif), (.175,.265,.188), (.656,.645,.456))
    blue = tint(motif, (.186,.242,.325), (.592,.585,.540))
    bitmap("SalonWallpaper", foliage)
    bitmap("SalonBluePanel", blue)

    size = 1024
    y, x = np.mgrid[:size, :size]*(tau/size)
    rng = np.random.default_rng(3183)
    lint = rng.normal(0., .0045, (size, size))
    warp = np.sin(270*x+.27*np.sin(17*y))
    weft = np.cos(246*y+.26*np.cos(11*x))
    cloth = warp*.38+weft*.31+warp*weft*.18
    nap = .011*np.sin(29*x+22*y)+.008*np.cos(53*x-19*y)+lint
    damask = mirror_tile(motif)
    indices = np.floor(np.arange(size)*damask.shape[0]/size).astype(int)
    damask = damask[np.ix_(indices,indices)]
    velvet = tint(.13+.21*(nap+.03)*9., (.405,.059,.128),(.671,.159,.253))
    brocade = tint(damask, (.370,.071,.130),(.747,.337,.392))
    for name, color, pattern, roughness in (
        ("SalonVelvet",velvet,np.zeros_like(damask),.80),
        ("SalonSeat",brocade,damask,.75),
    ):
        bitmap(name, np.clip(color+(nap+cloth*.012)[...,None],0,1))
        height = cloth*.34+pattern*.19
        du = (np.roll(height,-1,1)-np.roll(height,1,1))*.5
        dv = (np.roll(height,-1,0)-np.roll(height,1,0))*.5
        one = np.ones_like(height)
        normal = np.dstack((-du,-dv,one))
        bitmap(name+"_N", .5+.5*normal/np.linalg.norm(normal,axis=2,keepdims=True))
        bitmap(name+"_Mask",np.dstack((one*0, one, one*0, 1-roughness-.036*cloth-.034*pattern)))


def _loft(emit, part, finish, rows, smooth=True, closed_path=False):
    """Build a closed shell from ordered sections with real, shared edges."""
    width = len(rows[0])
    count = len(rows)
    next_rows = range(count if closed_path else count-1)
    faces = [
        (j*width+i, j*width+(i+1)%width, ((j+1)%count)*width+(i+1)%width,
         ((j+1)%count)*width+i)
        for j in next_rows for i in range(width)
    ]
    if not closed_path:
        faces.extend((tuple(reversed(range(width))), tuple(range((count-1)*width,count*width))))
    emit(part, finish, [p for row in rows for p in row], faces, smooth)


def _piping(emit, part, finish, points, radius, sides=6, close=True):
    points = list(map(Vector,points))
    rows = []
    for i,p in enumerate(points):
        prev = (i-1)%len(points) if close else max(0,i-1)
        following = (i+1)%len(points) if close else min(len(points)-1,i+1)
        tangent = (points[following]-points[prev]).normalized()
        across = tangent.cross(Vector((0,0,1)))
        if across.length < .08:
            across = tangent.cross(Vector((0,1,0)))
        across.normalize()
        normal = tangent.cross(across)
        rows.append([tuple(p+radius*(across*cos(tau*k/sides)+normal*sin(tau*k/sides)))
                     for k in range(sides)])
    _loft(emit,part,finish,rows,closed_path=close)


def settee(emit):
    """One continuous sprung seat, a low oval back and two upholstered bolster arms."""
    around = [tau*i/36 for i in range(36)]
    pins = [(-.82+.205*i,.765-.026*abs(i-4)/4) for i in range(9)]

    def lean(x):
        return .040*(x/1.07)**2

    def dimple(x,z):
        return .010*max(exp(-((x-a)/.070)**2-((z-b)/.046)**2) for a,b in pins)

    def back(theta,r,y):
        x = 1.067*r*cos(theta)
        z = .765+.237*r*sin(theta)
        depth = .283+lean(x)+y+(dimple(x,z) if y < 0 else 0.)
        return (x,depth,z)

    back_profile = [(.065,-.123),(.24,-.123),(.43,-.121),(.61,-.115),(.76,-.101),
                    (.875,-.075),(.953,-.044),(.992,-.009),(1,.021),(.973,.052),
                    (.884,.080),(.69,.100),(.39,.113),(.07,.118)]
    _loft(emit,"Back","SalonVelvet",[[back(t,r,y) for t in around] for r,y in back_profile])
    _piping(emit,"BackWelt","SalonWelt",[back(t,.992,-.009) for t in around],.008)
    for x,z in pins:
        rho = hypot(x/1.067,(z-.765)/.237)
        depth = np.interp(rho,[r for r,_ in back_profile[:9]],[y for _,y in back_profile[:9]])
        y = .283+lean(x)+depth+dimple(x,z)
        rows = [[(x+radius*cos(t),y+d,z+radius*sin(t)) for t in around[::4]]
                for d,radius in ((-.010,.005),(-.008,.010),(-.004,.0125),(.004,.010))]
        _loft(emit,"Buttons","Brass",rows)

    def outline(t,r,width,depth,center):
        x = width*copysign(abs(cos(t))**.61,cos(t))*r
        y = center+depth*copysign(abs(sin(t))**.66,sin(t))*r + .049*(x/width)**4
        return x,y

    def seat(t,r,z,crown=0.):
        x,y = outline(t,r,1.032,.406,-.079)
        sag = (.041*(.64*exp(-((x+.43)/.40)**2-((y+.115)/.253)**2)
                    +.92*exp(-((x-.44)/.40)**2-((y+.129)/.243)**2))
               +.006*sin(15*x+24*y)*exp(-((abs(x)-.70)/.28)**2))
        return x,y,z+(crown-sag)*min(1.,(1-r)*2.45)

    seat_profile = [(.075,.472,0),(.52,.464,0),(.83,.464,0),(.938,.470,0),(.984,.484,0),
                    (1,.508,0),(.99,.547,.010),(.953,.572,.022),(.876,.586,.030),
                    (.748,.589,.029),(.588,.586,.028),(.435,.585,.027),(.26,.583,.026),(.08,.583,.026)]
    _loft(emit,"Cushion","SalonSeat",[[seat(t,r,z,c) for t in around] for r,z,c in seat_profile])
    _piping(emit,"SeatLowerWelt","SalonWelt",[seat(t,.998,.507) for t in around],.008)
    _piping(emit,"SeatUpperWelt","SalonWelt",[seat(t,.967,.566,.018) for t in around],.007)

    tiers = [(.910,.239),(.971,.252),(1,.280),(1,.442),(.978,.470),(.935,.483)]
    _loft(emit,"Base","Wood",
          [[(*outline(t,r,1.072,.435,-.075),z) for t in around] for r,z in tiers],smooth=False)
    for x in (-.861,.861):
        for y in (-.338,.268):
            leg = [(0,.051),(.024,.060),(.054,.061),(.083,.047),(.114,.043),(.149,.053),
                   (.181,.060),(.223,.058),(.259,.069)]
            rows = [[(x+r*cos(t),y+r*sin(t),z) for t in around[::4]] for z,r in leg]
            _loft(emit,"Feet","Wood",rows)

    for side in (-1,1):
        def arm(t,y,r):
            x = side*(.967+.028*(1-(y+.06)**2))
            z = .660+.108*(y+.34)/.64
            return x+r*cos(t),y,z+r*sin(t)
        bulge = [(-.429,.030),(-.416,.057),(-.389,.084),(-.348,.106),(-.290,.116),
                 (-.173,.112),(-.058,.108),(.058,.104),(.177,.100),(.262,.090),(.300,.066),(.312,.040)]
        _loft(emit,"Arms","SalonSeat",[[arm(t,y,r) for t in around[::2]] for y,r in bulge])
        for y,r in ((-.367,.097),(.243,.094)):
            _piping(emit,"ArmWelt","SalonWelt",[arm(t,y,r) for t in around[::2]],.007)
        joint = [(-.449,.030),(-.440,.047),(-.428,.056),(-.414,.051),(-.400,.069)]
        _loft(emit,"ArmInlay","Brass",[[arm(t,y,r) for t in around[::3]] for y,r in joint])
        support = [(-.343,.480),(-.352,.507),(-.351,.554),(-.337,.585)]
        _loft(emit,"ArmShoes","Wood",
              [[(side*.992+.068*cos(t),y+.055*sin(t),z) for t in around[::4]] for y,z in support])
