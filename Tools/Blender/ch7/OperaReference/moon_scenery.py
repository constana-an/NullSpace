"""Painted moon drop, its practical mounting and the foreground scenery columns."""

import math

import numpy as np
from mathutils import Vector


FINISHES = {
    "ScenicPaint": ("FFFFFF", 0, .86, "ScenicCanvas", .88),
    "ScenicLinen": ("FFFFFF", 0, .81, "ScenicLinen", 0),
    "ScenicTimber": ("FFFFFF", 0, .69, "ScenicTimber", 0),
    "ScenicPlaster": ("FFFFFF", 0, .64, "ScenicPlaster", 0),
}
NORMAL_STRENGTH = {
    "ScenicPaint": .16, "ScenicLinen": .29, "ScenicTimber": .27, "ScenicPlaster": .24,
}
EMISSION_TEXTURES = {"ScenicPaint": "ScenicCanvas_Emission"}


def graded_paint(raw, write):
    """Grade the authorized painting in place, keeping the outlines and lake reflection."""
    height,width = raw.shape[:2]
    v,u = np.mgrid[:height,:width]/np.array([height,width])[:,None,None]

    def ramp(a,b,t):
        x = np.clip((t-a)/(b-a),0,1)
        return x*x*(3-2*x)

    # The clipped right-hand column still leaves a pale sliver in the painted mountains.
    right_cap = ramp(.955,.985,u)*ramp(.365,.395,v)*(1-ramp(.407,.435,v))
    source_x = np.clip(np.rint((.945-.63*(u-.955))*width).astype(int),0,width-1)
    raw = raw*(1-right_cap[...,None])+raw[np.arange(height)[:,None],source_x]*right_cap[...,None]

    disc_distance = np.hypot((u-.470)/.076,(v-.716)/.064)
    disc = 1-ramp(.87,1.15,disc_distance)
    halo = np.exp(-2.04*(((u-.470)/.183)**2+((v-.716)/.166)**2))
    distance = ramp(.205,.322,v)*(1-ramp(.46,.61,v))
    near = (1-ramp(.09,.25,v))*ramp(.028,.08,v)
    water = (1-ramp(.022,.091,v))*np.exp(-((u-.50)/.31)**2)
    brightness = raw@np.array([.213,.715,.072])
    mist = distance*ramp(.075,.188,brightness)*(1-ramp(.235,.35,brightness))
    color = raw*(1+.19*mist-.086*near+.12*water)[...,None]
    color += (.015*mist+.011*water)[...,None]*np.array([.46,.68,1.])
    color = color*(1-.058*disc[...,None])+disc[...,None]*brightness[...,None]*.058
    emission_weight = .70+.15*halo+.10*disc+.145*mist+.09*water
    write("ScenicCanvas",color)
    write("ScenicCanvas_Emission",color*emission_weight[...,None])


def maps(write):
    def noise_field(size,seed):
        rng = np.random.default_rng(seed)
        values = rng.standard_normal((size,size))
        frequencies = np.fft.fftfreq(size)
        radius = frequencies[:,None]**2+frequencies[None,:]**2
        fft = np.fft.rfft2(values)

        def noise(band):
            value = np.fft.irfft2(fft*np.exp(-radius[:,:size//2+1]*band**2),
                                 s=(size,size),axes=(0,1))
            return np.tanh(value/value.std()*.58)
        return (noise(75),noise(12),noise(2.8))

    def export(name,color,height,roughness,metallic=0,occlusion=1):
        du = (np.roll(height,-1,1)-np.roll(height,1,1))*.5
        dv = (np.roll(height,-1,0)-np.roll(height,1,0))*.5
        ones = np.ones_like(height)
        normal = np.dstack((-du,-dv,ones))
        normal = .5+.5*normal/np.linalg.norm(normal,axis=2,keepdims=True)
        if color is not None:
            write(name,color)
        write(name+"_N",normal)
        write(name+"_Mask",np.dstack((ones*metallic,ones*occlusion,ones*0,1-roughness)))

    v,u = np.mgrid[:1024,:2048]/np.array([1024,2048])[:,None,None]
    x,y = math.tau*u,math.tau*v
    warp = np.sin(727*x+.23*np.sin(13*y))
    weft = np.sin(347*y+.17*np.cos(7*x))
    fiber = .26*warp+.19*weft+.11*warp*weft
    export("ScenicPaint",None,fiber,.856+.030*weft+.012*warp)

    v,u = np.mgrid[:1024,:1024]/1024
    x,y = math.tau*u,math.tau*v
    broad,cloud,grain = noise_field(1024,63)
    warp = np.sin(133*x+.32*cloud+.20*np.sin(5*y))
    weft = np.cos(125*y+.25*cloud+.24*np.cos(3*x))
    linen = np.array([.295,.269,.226])+(.045*broad+.014*grain+.010*warp+.008*weft)[...,None]
    export("ScenicLinen",linen,.28*warp+.23*weft+.10*grain,.812+.049*cloud+.022*weft)

    running = np.sin(139*y+.89*cloud+.34*np.sin(x*3))+.36*np.cos(271*y-x+cloud)
    traces = .045*broad+.029*cloud+.019*running+.012*grain
    pine = np.array([.207,.202,.191])+traces[...,None]*np.array([.94,1.,.94])
    export("ScenicTimber",pine,.27*running+.094*grain,.69+.057*broad+.020*running)

    scrub = np.sin(98*y+.73*np.sin(3*x)+1.2*cloud)
    plaster = np.array([.735,.708,.648])+(.037*broad+.018*cloud+.014*grain+.005*scrub)[...,None]
    export("ScenicPlaster",plaster,.15*grain+.11*cloud+.065*scrub,.661+.056*broad+.025*grain)


def canvas(make, authored, material_slots, width, depth, top):
    bm = make("MoonBackdrop","ScenicPaint")
    authored.add(bm)
    material_slots[bm] = ["ScenicPaint","ScenicLinen"]
    uv = bm.loops.layers.uv.verify()
    columns,rows = 96,35
    grids = []

    def face(vertices, coordinates, finish):
        f = bm.faces.new(vertices)
        f.smooth = True
        f.material_index = finish
        by_vertex = dict(zip(vertices,coordinates))
        for loop in f.loops:
            loop[uv].uv = by_vertex[loop.vert]

    for back in (False,True):
        grid = []
        for j in range(rows+1):
            v = j/rows
            row = []
            for i in range(columns+1):
                u = i/columns
                envelope = math.sin(math.pi*u)**.82*math.sin(math.pi*v)**.73
                fold = (.011*math.cos(u*math.tau*6.2+.7*v)+.006*math.sin(u*math.tau*12.8-2*v))*envelope
                sag = .023*envelope
                y = depth+fold+sag+(.026 if back else 0)
                row.append(bm.verts.new((width*(2*u-1),y,.89+(top-.89)*v)))
            grid.append(row)
        grids.append(grid)
        repeat_u,repeat_v = (8.5,4.5) if back else (1,1)
        for j in range(rows):
            for i in range(columns):
                indices = ((i,j),(i+1,j),(i+1,j+1),(i,j+1))
                face([grid[z][x] for x,z in indices],
                     [(repeat_u*x/columns,repeat_v*z/rows) for x,z in indices],int(back))
    front,rear = grids
    for j in (0,rows):
        for i in range(columns):
            a,b = 8.5*i/columns,8.5*(i+1)/columns
            face((front[j][i],front[j][i+1],rear[j][i+1],rear[j][i]),
                 ((a,0),(b,0),(b,.04),(a,.04)),1)
    for i in (0,columns):
        for j in range(rows):
            a,b = 4.5*j/rows,4.5*(j+1)/rows
            face((front[j][i],front[j+1][i],rear[j+1][i],rear[j][i]),
                 ((0,a),(0,b),(.04,b),(.04,a)),1)


def frame(box, tube, width, depth, top):
    height=top-.89
    for side in (-1,1):
        x=side*width
        box("ScenicFrame","ScenicTimber",(x+side*.112,depth+.075,.89+height/2),
            (.222,.277,height+.036),bevel=.014)
        box("ScenicRetainingBeads","ScenicTimber",(x+side*.018,depth+.018,.89+height/2),
            (.066,.074,height-.044),bevel=.008)
        box("ScenicEdgeTape","ScenicLinen",(x-side*.026,depth-.010,.89+height/2),
            (.063,.024,height-.049),bevel=.004)
        for row in range(9):
            z=1.12+row*.703
            eye=x-side*.018
            pts=[(eye+.018*math.cos(i*math.tau/14),depth-.025,z+.018*math.sin(i*math.tau/14))
                 for i in range(15)]
            tube("ScenicEyelets","ScenicIron",pts,.0038,8,frame=(0,1,0))
            tube("ScenicTies","ScenicLinen",[(eye,depth-.023,z),(x+side*.031,depth-.037,z-.027),
                 (x+side*.081,depth-.010,z-.046),(x+side*.080,depth+.054,z-.052)],.0061,8,frame=(0,1,0))
    box("ScenicFrame","ScenicTimber",(0,depth+.067,top+.077),
        (2*width+.448,.282,.24),bevel=.018)
    box("ScenicTopClampingStrip","ScenicTimber",(0,depth+.039,top-.022),
        (2*width+.027,.092,.083),bevel=.009)
    box("ScenicBottomBatten","ScenicTimber",(0,depth+.067,.93),
        (2*width+.105,.104,.095),bevel=.012)
    box("ScenicBottomHem","ScenicLinen",(0,depth+.007,.957),
        (2*width-.078,.049,.103),bevel=.010)
    for y,z in ((depth+.113,1.238),(depth+.102,top-.44)):
        box("ScenicBackRails","ScenicTimber",(0,y,z),(2*width+.130,.069,.096),bevel=.008)


def column(make, box, lathe, smooth_rings, x, y, height, radius):
    top=.85+height
    for z,w,d in ((.881,2.98,.058),(.931,2.89,.043),(.996,2.62,.089),
                  (1.066,2.78,.058),(1.115,2.48,.047)):
        box("ScenicPedestals","ScenicPlaster",(x,y,z),(w*radius,w*radius,d),bevel=min(.009,d*.18))
    lathe("ScenicColumnCollars","ScenicPlaster",x,y,
          [(1.129,1.13*radius),(1.152,1.17*radius),(1.187,1.12*radius),
           (1.215,1.01*radius),(1.245,.983*radius)],48,smooth=True)
    bm = make("SceneryPillars","ScenicPlaster")
    rings=[]
    for i in range(17):
        t=i/16
        z=1.237+(top-.225-1.237)*t
        taper=.973-.198*t+.044*math.sin(math.pi*t)
        fade=min(1,t*9,(1-t)*9)
        ring=[]
        for j in range(144):
            a=j*math.tau/144
            cut=(.5-.5*math.cos(18*a))**1.18
            r=radius*(taper-.070*fade*cut)
            ring.append(bm.verts.new((x+r*math.cos(a),y+r*math.sin(a),z)))
        rings.append(ring)
    smooth_rings(bm,rings)
    lathe("ScenicColumnCollars","ScenicPlaster",x,y,
          [(top-.238,.784*radius),(top-.225,.893*radius),(top-.211,.949*radius),
           (top-.184,.889*radius),(top-.166,.989*radius),(top-.142,1.10*radius)],
          48,smooth=True)
    for delta,w,d in ((-.126,2.40,.046),(-.089,2.69,.038),(-.041,2.86,.059)):
        box("SceneryCapitals","ScenicPlaster",(x,y,top+delta),(w*radius,w*radius,d),bevel=.010)
