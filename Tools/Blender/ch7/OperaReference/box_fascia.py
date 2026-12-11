"""Continuous profiles and tiled finishes for the private-box fronts."""

import math

import numpy as np
from mathutils import Vector


FINISHES = {
    "BoxFasciaOak": ("FFFFFF", 0, .57, "BoxFasciaOak", 0),
    "BoxFasciaStone": ("FFFFFF", 0, .63, "BoxFasciaStone", 0),
    "BoxFasciaGilt": ("FFFFFF", .72, .57, "BoxFasciaGilt", 0),
    "BoxFasciaEnamel": ("FFFFFF", 0, .63, "BoxFasciaEnamel", 0),
}

NORMAL_STRENGTH = {
    "BoxFasciaOak": .24,
    "BoxFasciaStone": .24,
    "BoxFasciaGilt": .29,
    "BoxFasciaEnamel": .16,
}

# Outside face rises from the shadowed plaster bed to the red handrail.
# The material belongs to the face leading from each station to the next one.
OUTER = (
    (-.227,-.425,"BoxFasciaStone"),(-.246,-.421,"BoxFasciaStone"),
    (-.265,-.406,"BoxFasciaStone"),(-.302,-.345,"BoxFasciaStone"),
    (-.316,-.321,"BoxFasciaStone"),(-.314,-.302,"BoxFasciaOak"),
    (-.307,-.290,"BoxFasciaOak"),(-.315,-.277,"BoxFasciaGilt"),
    (-.345,-.266,"BoxFasciaGilt"),(-.355,-.254,"BoxFasciaGilt"),
    (-.355,-.239,"BoxFasciaGilt"),(-.345,-.227,"BoxFasciaGilt"),
    (-.323,-.215,"BoxFasciaOak"),(-.318,-.196,"BoxFasciaStone"),
    (-.326,-.181,"BoxFasciaStone"),(-.339,-.151,"BoxFasciaStone"),
    (-.346,-.098,"BoxFasciaStone"),(-.344,-.047,"BoxFasciaStone"),
    (-.328,.009,"BoxFasciaStone"),(-.286,.076,"BoxFasciaOak"),
    (-.264,.113,"BoxFasciaOak"),(-.266,.123,"BoxFasciaGilt"),
    (-.273,.134,"BoxFasciaGilt"),(-.274,.148,"BoxFasciaGilt"),
    (-.266,.163,"BoxFasciaGilt"),(-.252,.173,"BoxFasciaOak"),
    (-.245,.191,"BoxFasciaOak"),(-.249,.216,"BoxFasciaGilt"),
    (-.264,.226,"BoxFasciaGilt"),(-.265,.243,"BoxFasciaGilt"),
    (-.260,.256,"BoxFasciaGilt"),(-.241,.268,"BoxFasciaOak"),
    (-.232,.286,"BoxFasciaOak"),(-.229,.314,"BoxFasciaOak"),
    (-.239,.404,"BoxFasciaOak"),(-.246,.500,"BoxFasciaOak"),
    (-.242,.597,"BoxFasciaOak"),(-.231,.677,"BoxFasciaOak"),
    (-.233,.712,"BoxFasciaOak"),(-.243,.727,"BoxFasciaGilt"),
    (-.265,.735,"BoxFasciaGilt"),(-.272,.748,"BoxFasciaGilt"),
    (-.270,.765,"BoxFasciaGilt"),(-.256,.779,"BoxFasciaGilt"),
    (-.238,.787,"BoxFasciaOak"),(-.232,.806,"BoxFasciaOak"),
    (-.248,.822,"BoxFasciaGilt"),(-.264,.835,"BoxFasciaGilt"),
    (-.268,.850,"BoxFasciaGilt"),(-.261,.863,"BoxFasciaGilt"),
    (-.246,.876,"Crimson"),(-.253,.898,"Crimson"),
    (-.258,.931,"Crimson"),(-.250,.955,"Crimson"),
    (-.229,.974,"Crimson"),(-.206,.979,"Crimson"),
    (.081,.979,"Crimson"),(.112,.966,"BoxFasciaOak"),
    (.119,.936,"BoxFasciaOak"),(.119,-.404,"BoxFasciaStone"),
    (.105,-.425,"BoxFasciaStone"),
)

# The raised padded cap and the visitor side of the central parapet.
INNER = (
    (.088,.012,"BoxFasciaStone"),(.171,.012,"BoxFasciaStone"),
    (.188,.022,"BoxFasciaStone"),(.206,.062,"BoxFasciaStone"),
    (.212,.102,"BoxFasciaOak"),(.215,.114,"BoxFasciaGilt"),
    (.231,.127,"BoxFasciaGilt"),(.229,.143,"BoxFasciaGilt"),
    (.212,.156,"BoxFasciaOak"),(.205,.187,"BoxFasciaStone"),
    (.198,.715,"BoxFasciaStone"),(.184,.840,"BoxFasciaOak"),
    (.190,.856,"BoxFasciaOak"),(.211,.873,"BoxFasciaGilt"),
    (.219,.884,"BoxFasciaGilt"),(.213,.900,"BoxFasciaGilt"),
    (.202,.913,"Crimson"),(.223,.922,"Crimson"),
    (.245,.941,"Crimson"),(.251,.964,"Crimson"),
    (.242,.985,"Crimson"),(.221,1.005,"Crimson"),
    (.191,1.013,"Crimson"),(-.042,1.013,"Crimson"),
    (-.064,.996,"Crimson"),(-.064,.966,"Crimson"),
    (-.057,.931,"BoxFasciaOak"),(.056,.923,"BoxFasciaOak"),
    (.087,.855,"BoxFasciaStone"),
)


class FasciaPath:
    """Hermite interpolation through the measured visual edge, with shared joint tangents."""

    def __init__(self, points, central_start=0, central_count=None):
        self.points = [Vector(point).to_2d() for point in points]
        self.tangents = [self._tangent(i) for i in range(len(self.points))]
        self.central_start = central_start
        self.central_span = (central_count if central_count is not None else len(points))-1

    def _tangent(self,index):
        if index == 0:
            return self.points[1]-self.points[0]
        if index == len(self.points)-1:
            return self.points[-1]-self.points[-2]
        incoming = self.points[index]-self.points[index-1]
        outgoing = self.points[index+1]-self.points[index]
        tangent = incoming.normalized()+outgoing.normalized()
        if tangent.length < 1e-6:
            return Vector((0,0))
        return tangent.normalized()*min(incoming.length,outgoing.length)

    def central(self,progress):
        return self.central_start + self.central_span*progress

    def frame(self,station):
        station = float(station)
        last = len(self.points)-1
        index = min(max(int(station),0),last-1)
        if station < 0 or station > last:
            i = 0 if station<0 else last
            position = self.points[i]+self.tangents[i]*(station-i)
            direction = self.tangents[i].normalized()
        else:
            t = station-index
            a,b = self.points[index:index+2]
            m,n = self.tangents[index:index+2]
            t2,t3 = t*t,t*t*t
            position = (2*t3-3*t2+1)*a+(t3-2*t2+t)*m+(-2*t3+3*t2)*b+(t3-t2)*n
            direction = ((6*t2-6*t)*(a-b)+(3*t2-4*t+1)*m+(3*t2-2*t)*n).normalized()
        return position,direction

    def bulge(self,station,bays):
        if not self.central_start <= station <= self.central_start+self.central_span:
            return 0
        progress = (station-self.central_start)/self.central_span
        return .043*math.sin(math.pi*progress*bays)**2

    def point(self,station,lateral,height):
        centre,direction = self.frame(station)
        p = centre+Vector((direction.y,-direction.x))*lateral
        return Vector((p.x,p.y,height))


def sweep(bm,path,profile,z,start,end,materials,bays=0):
    """One manifold shell, with material transitions on common vertices and an arclength UV."""
    layer = bm.loops.layers.uv.verify()
    start_tan = path.tangents[max(0,int(start))].length
    end_tan = path.tangents[min(len(path.tangents)-1,int(end))].length
    trim = .023
    stations = [start-trim/start_tan,start-.008/start_tan]
    stations.extend(np.linspace(start,end,math.ceil((end-start)*3)+1))
    stations.extend((end+.008/end_tan,end+trim/end_tan))
    rings = []
    distance = 0.0
    cross = [0.]
    for a,b in zip(profile,profile[1:]):
        cross.append(cross[-1]+math.dist(a[:2],b[:2]))
    profile_span = cross[-1]+math.dist(profile[-1][:2],profile[0][:2])
    previous = None
    for i,t in enumerate(stations):
        centre,_ = path.frame(t)
        if previous is not None:
            distance += (centre-previous).length
        previous = centre
        shrink = (.952 if i in (0,len(stations)-1) else .987
                  if i in (1,len(stations)-2) else 1.)
        height_shift = path.bulge(t,bays) if bays else 0
        ring = []
        for lateral,height,_ in profile:
            # The panel may swell slightly; the crown and skirt stay on their existing levels.
            swell = height_shift*max(0,1-abs(height-.46)/.52)**1.4
            point = path.point(t,lateral*shrink,z+.34+(height-.34)*shrink+swell)
            ring.append(bm.verts.new(point))
        rings.append((ring,distance))

    for (a,left),(b,right) in zip(rings,rings[1:]):
        for i,(_,_,finish) in enumerate(profile):
            j = (i+1)%len(profile)
            face = bm.faces.new((a[i],a[j],b[j],b[i]))
            face.material_index = materials.index(finish)
            face.smooth = True
            next_cross = profile_span if j==0 else cross[j]
            for loop,(u,v) in zip(face.loops,((left,cross[i]),(left,next_cross),
                                             (right,next_cross),(right,cross[i]))):
                loop[layer].uv = (u*1.18,v*1.37)
    for row,station in ((rings[0][0][::-1],stations[0]),(rings[-1][0],stations[-1])):
        end_face = bm.faces.new(row)
        end_face.material_index = materials.index("BoxFasciaOak")
        centre,direction = path.frame(station)
        axis = Vector((direction.y,-direction.x))
        for loop in end_face.loops:
            loop[layer].uv = ((loop.vert.co.to_2d()-centre).dot(axis)*1.4,loop.vert.co.z*.72)


def maps(write):
    size = 1024
    v,u = np.mgrid[:size,:size]/size
    x,y = u*math.tau,v*math.tau
    rng = np.random.default_rng(423)
    freqs = np.fft.fftfreq(size)
    radial = freqs[:,None]**2+freqs[None,:]**2
    texture = np.fft.rfft2(rng.standard_normal((size,size)))

    def noise(scale):
        field = np.fft.irfft2(texture*np.exp(-radial[:,:size//2+1]*scale**2),
                             s=(size,size),axes=(0,1))
        return np.tanh(field/field.std()*.61)

    aged,cloud,grain = (noise(width) for width in (117,29,3.6))
    fibers = np.sin(63*y+1.1*cloud+.34*np.sin(x*2)+.61*np.sin(3*x-y))
    fibers += .34*np.sin(147*y+1.64*cloud+.71*np.sin(2*x-y))

    def export(name,color,height,rough,metal=0,occlusion=1):
        dx = (np.roll(height,-1,1)-np.roll(height,1,1))*.5
        dy = (np.roll(height,-1,0)-np.roll(height,1,0))*.5
        solid = np.ones_like(dx)
        vector = np.dstack((-dx,-dy,solid))
        normal = .5+.5*vector/np.linalg.norm(vector,axis=2,keepdims=True)
        write(name,color)
        write(name+"_N",normal)
        write(name+"_Mask",np.dstack((solid*metal,solid*occlusion,solid*0,1-rough)))

    dye = .048*aged+.031*cloud+.018*fibers+.010*grain
    oak = np.array([.513,.324,.203])+dye[...,None]*np.array([1,.83,.65])
    export("BoxFasciaOak",oak,.15*fibers+.08*grain,.56+.079*aged+.026*fibers)

    stone = np.array([.730,.648,.527])+(.026*aged+.011*cloud+.010*grain)[...,None]
    export("BoxFasciaStone",stone,.12*cloud+.28*grain,.62+.061*aged+.020*grain)

    wear = np.clip(.43+.29*aged+.32*cloud,0,1)
    fine = np.sin(94*y+.65*np.sin(x*3))*.16
    gold = np.array([.849,.661,.411])+(-.129*wear+.017*grain+.009*fine)[...,None]
    export("BoxFasciaGilt",gold,.20*grain+fine,.448+.206*wear+.031*grain,
           .92-.22*wear,1-.14*wear)

    enamel = np.array([.257,.355,.371])+(.033*aged+.024*cloud+.014*grain)[...,None]
    export("BoxFasciaEnamel",enamel,.10*cloud+.15*grain,.64+.054*cloud)
