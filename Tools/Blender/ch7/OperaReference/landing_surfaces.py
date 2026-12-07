"""Tileable landing finishes. Normals and cavity masks are baked from the same relief."""

import math

import numpy as np


FINISHES = {
    "LandingMarble": ("FFFFFF", 0, .36, "LandingMarble", 0),
    "LandingBreccia": ("FFFFFF", 0, .46, "LandingBreccia", 0),
    "LandingSculpture": ("FFFFFF", 0, .57, "LandingSculpture", 0),
    "LandingGilt": ("FFFFFF", .9, .41, "LandingGilt", 0),
    "LandingPlaster": ("FFFFFF", 0, .65, "LandingPlaster", 0),
    "LandingLimestone": ("FFFFFF", 0, .57, "LandingLimestone", 0),
    "LandingRelief": ("FFFFFF", .9, .44, "LandingRelief", 0),
}

NORMAL_STRENGTH = {
    "LandingMarble": .37,
    "LandingBreccia": .27,
    "LandingSculpture": .82,
    "LandingGilt": .48,
    "LandingPlaster": .29,
    "LandingLimestone": .33,
    "LandingRelief": .66,
}


def maps(write):
    size = 1024
    v, u = np.mgrid[:size, :size] / size
    x, y = u * math.tau, v * math.tau
    f = np.fft.fftfreq(size)
    radius2 = f[:, None]**2 + f[None, :]**2
    noise = np.fft.rfft2(np.random.default_rng(91).normal(size=(size, size)))
    radius2 = radius2[:, :size//2+1]

    def grain(wavelength):
        filtered = np.fft.irfft2(noise * np.exp(-radius2 * wavelength**2), s=(size, size), axes=(0, 1))
        return np.tanh(filtered / filtered.std() * .57)

    cloud, cells, grit, dust = [grain(v) for v in (137, 36, 6, 1.6)]

    def color(rgb, mottling):
        return np.array(rgb) + mottling[..., None]

    def finish(name, albedo, height, rough, metal=0, cavity=1):
        dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * .5
        dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * .5
        vectors = np.dstack((-dx, -dy, np.ones_like(dx)))
        normals = vectors / np.linalg.norm(vectors, axis=2, keepdims=True) * .5 + .5
        solid = np.ones_like(height)
        write(name, albedo)
        write(name + "_N", normals)
        write(name + "_Mask", np.dstack((solid * metal, solid * cavity, solid * 0, 1 - rough)))

    # Broad brecciated beds, interrupted calcite veins and finer branching seams.
    drift = x * 2 + y + .91 * np.sin(y + .74 * np.sin(2*x)) + 1.15 * cloud
    fracture = np.sin(drift) + .44*np.sin(x - 2*y + 1.9*cloud) + .11*cells
    breccia = np.tanh((fracture + .23) * 1.6) * .5 + .5
    ochre = np.exp(-np.abs(fracture - .12) * 8.2) * (.60 + .29 * cells)
    calcite = np.exp(-np.abs(fracture - .12 - .079 * cells) * 46) * (.65 + .38*cloud)
    hairline = np.exp(-np.abs(np.sin(drift*2 - y + .39*cells) + .28*cloud) * 55)
    hairline *= .22 + .29*breccia + .16*cells
    adobe = np.array([.484, .264, .204])
    auburn = np.array([.257, .110, .088])
    stone = auburn + breccia[..., None] * (adobe-auburn)
    stone += ochre[..., None] * np.array([.155, .103, .074])
    stone += (calcite + .43*hairline)[..., None] * np.array([.30, .27, .221])
    stone += (.037*cells + .014*grit)[..., None]
    finish("LandingMarble", stone, .028*calcite+.14*grit+.06*dust,
           .345+.095*breccia+.031*cells-.055*calcite)

    # Mineral fragments meet at broken seams. The grain affects the polish, not vein relief.
    xx = 7*u + .48*cloud + .16*np.sin(y*3+1.3*np.sin(x))
    yy = 8*v + .31*cloud + .28*np.sin(x*2-y)
    ix,iy = np.floor(xx).astype(int),np.floor(yy).astype(int)
    seeds = np.random.default_rng(207).uniform(.19,.81,(8,7,3))
    nearest = np.full_like(xx,100)
    second = nearest.copy()
    pigment = np.zeros_like(xx)
    for dy in (-1,0,1):
        for dx in (-1,0,1):
            seed = seeds[(iy+dy)%8,(ix+dx)%7]
            distance = np.hypot(ix+dx+seed[...,0]-xx,iy+dy+seed[...,1]-yy)
            closer = distance < nearest
            second = np.where(closer,nearest,np.minimum(second,distance))
            pigment = np.where(closer,seed[...,2],pigment)
            nearest = np.minimum(nearest,distance)
    boundary = second-nearest
    fault = np.sin(x*2+y*3+.95*cloud+.42*np.sin(x-y))
    red = (pigment-.19)/.62
    fragment = np.array([.289,.134,.099]) + red[...,None]*np.array([.208,.135,.096])
    mortar = np.exp(-boundary*12.5)*(.39+.26*cloud)
    calcite = np.exp(-boundary*30)*np.clip(.59+.62*cells+.44*cloud,0,1)
    whiskers = np.exp(-np.abs(fault-.11*cells)*38)*(.19+.29*red)
    breccia_stone = fragment + (.045*cloud+.023*cells+.010*grit)[...,None]
    breccia_stone += (mortar+calcite*.76+whiskers*.27)[...,None]*np.array([.205,.169,.131])
    finish("LandingBreccia",breccia_stone,.048*grit+.036*dust+.017*cells,
           .408+.092*red+.035*cells-.025*mortar)

    # Leaf laid over a fine ground. Joins catch light through roughness, not dark lines.
    sheet = u * 8
    course = v * 7
    seam = np.exp(-np.abs(course-np.rint(course)) * 70)
    sheet += np.floor(course)*.5
    seam += np.exp(-np.abs(sheet-np.rint(sheet)) * 78) * .6
    age = np.clip(.33+.38*cloud+.26*cells, 0, 1)
    gold = color([.84, .63, .351], -.108*age+.017*grit)
    finish("LandingGilt", gold, .26*grit+.11*dust-.22*seam,
           .30+.27*age+.063*seam, .94-.10*age, 1-.16*age)

    pitting = np.maximum(-grit-.41, 0)**1.6
    plaster = color([.74, .69, .598], .019*cloud+.010*cells+.007*dust-.021*pitting)
    finish("LandingPlaster", plaster, .49*grit-.60*pitting+.145*dust,
           .70+.062*cloud+.043*grit, cavity=1-.12*pitting)
    limestone = color([.755, .725, .648], .031*cloud+.016*cells+.012*grit-.065*pitting)
    finish("LandingLimestone", limestone, .57*grit-.88*pitting+.19*dust,
           .59+.084*cloud+.065*pitting, cavity=1-.19*pitting)

    # Chased leaf strip for the portal. The ribbon edges and leaf cups are baked.
    a = (u * 4 + .5) % 1 - .5
    b = v - .5
    stem = np.exp(-np.square((b - .095*np.sin(x*4))*22)) * .55
    petal = np.zeros_like(a)
    for side in (-1, 1):
        for offset, span in ((-.18, .125), (.15, .16)):
            sq = np.square((a - offset - side*b*.79)/span) + np.square((b-side*.144)/.116)
            petal = np.maximum(petal, np.maximum(1-sq, 0)**1.4)
    rim = .42 * np.exp(-np.square((np.abs(b)-.399)*64))
    relief = np.maximum(stem, petal) + rim
    finish("LandingRelief", color([.72, .513, .271], .158*relief+.021*cells),
           8*relief+.23*grit, .59-.27*relief+.049*cells,
           .78+.19*relief, .71+.26*relief)
