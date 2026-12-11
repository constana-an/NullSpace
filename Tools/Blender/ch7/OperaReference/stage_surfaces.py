"""Tileable PBR finishes for the proscenium and the stage drapery."""

import math

import numpy as np


FINISHES = {
    "StageVelvet": ("FFFFFF", 0, .79, "StageVelvet", 0),
    "StageValance": ("FFFFFF", 0, .77, "StageValance", 0),
    "StageGilding": ("FFFFFF", .87, .43, "StageGilding", 0),
    "ScenicPaint": ("FFFFFF", 0, .83, "ScenicCanvas", .80),
}

NORMAL_STRENGTH = {
    "StageVelvet": .37,
    "StageValance": .35,
    "StageGilding": .43,
}


def maps(write):
    size = 1024
    v,u = np.mgrid[:size,:size] / size
    tau = math.tau
    x,y = tau*u,tau*v
    rng = np.random.default_rng(148)
    freq = np.fft.fftfreq(size)
    radius = freq[None,:]**2+freq[:,None]**2
    field = np.fft.rfft2(rng.normal(size=(size,size)))

    def noise(band):
        raw = np.fft.irfft2(field*np.exp(-radius[:,:size//2+1]*band**2),
                            s=(size,size),axes=(0,1))
        return np.tanh(raw/raw.std()*.53)

    broad,mottle,grain,lint = (noise(band) for band in (102,36,7,1.8))

    def export(name,color,height,rough,metal=0,occlusion=1):
        dx = (np.roll(height,-1,1)-np.roll(height,1,1))*.5
        dy = (np.roll(height,-1,0)-np.roll(height,1,0))*.5
        solid = np.ones_like(dx)
        vector = np.dstack((-dx,-dy,solid))
        normal = .5+.5*vector/np.linalg.norm(vector,axis=2,keepdims=True)
        write(name,color)
        write(name+"_N",normal)
        write(name+"_Mask",np.dstack((solid*metal,solid*occlusion,solid*0,1-rough)))

    # Direction of the pile follows the cloth UV. It is almost invisible at room scale.
    warp = np.sin(134*x+.28*np.sin(y*9)+.36*grain)
    weft = np.cos(145*y+.37*np.sin(x*6))
    nap = .34*warp+.14*weft+.24*grain+.10*lint
    red = np.array([.453,.101,.149])
    colour = red+(.022*broad+.013*mottle+.008*nap)[...,None]*np.array([1.,.61,.74])
    export("StageVelvet",colour,nap,.77+.049*mottle+.021*warp+.01*weft)

    brocade = np.cos(3*x+.57*np.sin(2*y))*np.cos(3*y-.62*np.sin(x))
    brocade += .49*np.cos(6*x-4*y+.54*np.sin(3*y))
    floral = np.exp(-((brocade-.57)*4.6)**2)
    colour = np.array([.408,.123,.167])+(.038*floral+.016*broad+.007*nap)[...,None]
    export("StageValance",colour,.48*floral+.88*nap,.792-.060*floral+.028*mottle)

    # Separate the leaf joins and shallow scratches from the broad ageing of the gold.
    leaf_x,leaf_y = u*6,v*7
    leaf_x += .5*np.floor(leaf_y)
    seams = np.exp(-abs(leaf_x-np.rint(leaf_x))*85)+.77*np.exp(-abs(leaf_y-np.rint(leaf_y))*94)
    abrasion = np.clip(.40+.34*broad+.25*mottle,0,1)
    gilding = np.array([.855,.688,.450])+(-.125*abrasion+.023*grain)[...,None]
    export("StageGilding",gilding,.21*grain+.09*lint-.16*seams,
           .323+.238*abrasion+.036*seams,.95-.17*abrasion,1-.13*abrasion)


def clean_canvas(raw):
    """Feather out the captured side pillars and baluster tips at the crop boundary."""
    canvas = raw.copy()
    height,width = canvas.shape[:2]
    v,u = np.mgrid[:height,:width] / np.array([height,width])[:,None,None]

    def ramp(a,b,t):
        value = np.clip((t-a)/(b-a),0,1)
        return value*value*(3-2*value)

    def patch(sample_x,weight):
        column = np.clip(np.rint(sample_x*width).astype(int),0,width-1)
        source = raw[np.arange(height)[:,None],column]
        canvas[:] = canvas*(1-weight[...,None])+source*weight[...,None]

    lower = 1-ramp(.365,.421,v)
    patch(.087+.54*(.060-u),lower*(1-ramp(.043,.075,u)))
    patch(.923-.61*(u-.938),lower*ramp(.925,.964,u))
    for centre in (.244,.630):
        edge = np.abs(u-centre)
        weight = (1-ramp(.013,.028,edge))*(1-ramp(.055,.080,v))
        source = centre+.060+(u-centre)*.69
        patch(source,weight)
    return canvas


REVEAL_KEYS = (
    dict(name="Stage reveal crest",p=(0,39.59,7.03),power=302,color=(1,.84,.67),
         radius=1.48,reach=7.6,target=(0,42.38,7.72),unity=12.212,angle=106),
    *(dict(name=f"Stage reveal curtain {side:+d}",p=(side*5.87,40.73,5.43),
           power=237,color=(1,.79,.66),radius=1.19,reach=6.8,
           target=(side*6.54,43.19,3.93),unity=9.48 if side>0 else 10.7,angle=87)
      for side in (-1,1)),
)
