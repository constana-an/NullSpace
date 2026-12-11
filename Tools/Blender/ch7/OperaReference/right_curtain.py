"""Static drape, tiebacks and woven finishes for the paired stage curtains."""

import math

import bmesh
from mathutils import Matrix, Vector
import numpy as np


FINISHES = {
    "RightCurtainVelvet": ("FFFFFF", 0, .84, "RightCurtainVelvet", 0),
    "RightCurtainBraid": ("FFFFFF", .18, .66, "RightCurtainBraid", 0),
}
NORMAL_STRENGTH = {"RightCurtainVelvet": .27, "RightCurtainBraid": .34}

WAIST = .236
VELVET = "RightCurtainVelvet"
BRAID = "RightCurtainBraid"


def ease(t):
    return t*t*(3-2*t)


def cloth(u, v, left=False):
    """Return the audience face. The fixed waist carries the tension of both halves."""
    above = max(0., (v-WAIST)/(1-WAIST))
    below = max(0., (WAIST-v)/WAIST)
    upper = .66*above**1.18+.34*ease(above)
    skirt = .66*ease(below)+.34*below**1.46

    width = .548+1.627*upper+.510*skirt
    centre = 6.78-1.073*upper-.092*skirt
    tension = math.exp(-((v-WAIST)/.082)**2)
    phase = (math.tau*(6.1*u+.106*math.sin(math.tau*u+.42)
                       +.066*math.sin(math.tau*(2*u-.39*v)))
             +.91*upper*(u-.40)-.59*skirt*math.sin(5*u+.22))
    if left:
        # Match the opening and waist while letting the left fold peaks settle in different places.
        width += -.046*upper+.014*skirt
        phase += (.30*above+.24*below)*math.sin(2.2*math.pi*u+.71)
    wave = math.cos(phase)+.228*math.cos(2*phase-.53)+.062*math.sin(3*phase)
    amplitude = (.060+.105*upper+.066*skirt)*(.87+.20*math.sin(10*u+.67))
    tuck = (math.exp(-((u-.16-.17*(v-WAIST))/.047)**2)
            -.72*math.exp(-((u-.28+.14*(v-WAIST))/.061)**2))
    x = centre+(u-.5)*width+.037*upper*math.sin(phase*.39)+.010*tension*math.sin(phase)
    y = 43.48-.680*upper-.140*skirt+amplitude*wave-.040*tension*tuck
    z = .861+6.669*v+(1-v)**13*(.018+.012*math.cos(phase-.31)+.010*u)
    return Vector((x,y,z))


def fabric(make, authored, sample, side):
    bm = make("MainCurtain"+side, VELVET)
    authored.add(bm)
    layer = bm.loops.layers.uv.verify()
    columns, rows = 132, 78
    across = [0.,.0028,.0054,*[j/columns for j in range(1,columns)],.9946,.9972,1.]
    height = [0.,.0018,.0042,.008,*[i/rows for i in range(1,rows+1)]]
    grids = []

    def panel(corners, smooth=True):
        face = bm.faces.new([vertex for vertex,_ in corners])
        face.smooth = smooth
        uv_by_vertex = dict(corners)
        for loop in face.loops:
            loop[layer].uv = uv_by_vertex[loop.vert]

    for lining in (False,True):
        grid = []
        for v in height:
            row = []
            for u in across:
                p = sample(u,v)
                # Roll the sewn edge in the shell so there is one cloth surface at the join.
                edge = min(u,1-u)
                binding = max(math.exp(-(edge/.0065)**2),math.exp(-(v/.0048)**2))
                roll = .009*binding*(.74+.26*math.cos(1.6*binding))
                p.y += .030+.006*math.sin(math.pi*v)+roll if lining else -roll
                row.append((bm.verts.new(p),(u*5.4,v*14.2)))
            grid.append(row)
        grids.append(grid)
        for i in range(len(height)-1):
            for j in range(len(across)-1):
                panel((grid[i][j],grid[i+1][j],grid[i+1][j+1],grid[i][j+1]))
    front,back = grids
    for i in (0,len(height)-1):
        for j in range(len(across)-1):
            a,b = across[j]*5.4,across[j+1]*5.4
            panel(((front[i][j][0],(a,0)),(front[i][j+1][0],(b,0)),
                   (back[i][j+1][0],(b,.075)),(back[i][j][0],(a,.075))))
    for j in (0,len(across)-1):
        for i in range(len(height)-1):
            a,b = height[i]*14.2,height[i+1]*14.2
            panel(((front[i][j][0],(0,a)),(back[i][j][0],(.075,a)),
                   (back[i+1][j][0],(.075,b)),(front[i+1][j][0],(0,b))))


def cord(bm, points, radius, sides=10, closed=False, aspect=1., guide=(0,0,1)):
    """Sweep a round or flattened braid with UVs along the yarn."""
    layer = bm.loops.layers.uv.verify()
    guide = Vector(guide)
    rings = []
    arc = [0.]
    for i,p in enumerate(points):
        before = points[i-1] if closed or i else p
        after = points[(i+1)%len(points)] if closed or i<len(points)-1 else p
        tangent = (after-before).normalized()
        axis = guide.cross(tangent)
        if axis.length < .05:
            axis = tangent.orthogonal()
        axis.normalize()
        other = tangent.cross(axis)
        rings.append([bm.verts.new(p+radius*(axis*math.cos(j*math.tau/sides)
                           +aspect*other*math.sin(j*math.tau/sides))) for j in range(sides)])
        if i:
            arc.append(arc[-1]+(p-before).length)
    if closed:
        rings.append(rings[0])
        arc.append(arc[-1]+(points[-1]-points[0]).length)
    for i,(a,b) in enumerate(zip(rings,rings[1:])):
        u,v = arc[i]*12,arc[i+1]*12
        for j in range(sides):
            k = (j+1)%sides
            corners = (a[j],a[k],b[k],b[j])
            face = bm.faces.new(corners)
            face.smooth = True
            coords = dict(zip(corners,((u,j/sides),(u,(j+1)/sides),
                                        (v,(j+1)/sides),(v,j/sides))))
            for loop in face.loops:
                loop[layer].uv = coords[loop.vert]
    if not closed:
        for ring in (rings[0],rings[-1]):
            centre = bm.verts.new(sum((v.co for v in ring),Vector())/sides)
            for j in range(sides):
                face = bm.faces.new((centre,ring[j],ring[(j+1)%sides]))
                for loop in face.loops:
                    index = list(face.verts).index(loop.vert)
                    t = (j+index-1)*math.tau/sides
                    loop[layer].uv = (.5,.5) if index==0 else (.5+.3*math.cos(t),.5+.3*math.sin(t))


def textile_path(make, authored, name, finish):
    bm = make(name,finish)
    authored.add(bm)
    return bm


def sewn_edges(make, authored, sample, side):
    braid = textile_path(make,authored,side+"CurtainHemBraid",BRAID)
    for row in (.038,.062):
        edge = []
        for i in range(161):
            u = i/160
            swag = math.sin(math.pi*((6.1*u+.23+.07*math.sin(math.tau*u))%1))**1.35
            end = ease(min(1.,min(u,1-u)*32))
            p = sample(u,row-.0125*swag)
            p.y += .010-.018*end
            edge.append(p)
        cord(braid,edge,.011,aspect=.66)
    # Short bindings at the crests join the couching to the velvet.
    for u in (.12,.286,.454,.622,.79,.946):
        stitch = [sample(u-.006*(1-t),.027+.042*t)+Vector((0,-.004,0))
                  for t in (0,.25,.50,.75,1)]
        cord(braid,stitch,.0038,sides=7,guide=(0,1,0))


def twist(bm, points, radius, closed=False, guide=(0,0,1)):
    guide = Vector(guide)
    cord(bm,points,radius*.82,closed=closed,guide=guide)
    pitch = 0.
    phases = []
    for i,p in enumerate(points):
        if i:
            pitch += (p-points[i-1]).length
        phases.append(pitch)
    length = pitch+(points[-1]-points[0]).length if closed else pitch
    turns = max(1,round(length/.081))
    for strand in range(3):
        path = []
        for i,p in enumerate(points):
            prev = points[i-1] if closed or i else p
            next_point = points[(i+1)%len(points)] if closed or i<len(points)-1 else p
            tangent = (next_point-prev).normalized()
            a = tangent.cross(guide)
            a.normalize()
            b = tangent.cross(a)
            phase = math.tau*(turns*phases[i]/length+strand/3)
            path.append(p+radius*.66*(a*math.cos(phase)+b*math.sin(phase)))
        cord(bm,path,radius*.34,sides=7,closed=closed,guide=guide)


def loft(bm, center, profile, sides):
    """Turn the collar or skirt around the tassel's gravity axis."""
    layer = bm.loops.layers.uv.verify()
    rings = []
    for z,r,flute in profile:
        ring = []
        for j in range(sides):
            t = j/sides
            angle = math.tau*t
            rib = r+flute*math.cos(9*angle+z*9)
            p = center+Vector((rib*math.cos(angle),rib*math.sin(angle),z))
            ring.append(bm.verts.new(p))
        rings.append(ring)
    for i,(a,b) in enumerate(zip(rings,rings[1:])):
        for j in range(sides):
            k = (j+1)%sides
            face = bm.faces.new((a[j],a[k],b[k],b[j]))
            face.smooth = True
            for loop,(u,v) in zip(face.loops,((j/sides,i*.32),((j+1)/sides,i*.32),
                                             ((j+1)/sides,(i+1)*.32),(j/sides,(i+1)*.32))):
                loop[layer].uv = (u,v)
    for row,profile_row in ((rings[0],profile[0]),(rings[-1],profile[-1])):
        centre = bm.verts.new(center+Vector((0,0,profile_row[0])))
        for j in range(sides):
            face = bm.faces.new((centre,row[j],row[(j+1)%sides]))
            for loop in face.loops:
                p = loop.vert.co-center
                loop[layer].uv = (.5+p.x*5,.5+p.y*5)


def tieback(make, authored, side):
    wrap = textile_path(make,authored,side+"CurtainTieRope",BRAID)
    center = Vector((6.78,43.495,.861+6.669*WAIST))
    for offset in (-.032,.023):
        path = []
        for i in range(192):
            a = math.tau*i/192
            path.append(center+Vector((.306*math.sin(a),-.146*math.cos(a),
                                       offset+.031*math.sin(a-.22)+.008*math.cos(2*a))))
        twist(wrap,path,.022,closed=True)
    knot = center+Vector((-.064,-.148,-.026))
    for wing in (-1,1):
        eye = [knot+Vector((wing*(.016+.063*(1-math.cos(a))),
                             -.015-.030*(1-math.cos(a))+.012*math.sin(a),
                             .038*math.sin(a)+.013*(1-math.cos(a))))
               for a in (math.tau*i/84 for i in range(84))]
        twist(wrap,eye,.023,closed=True,guide=(0,1,0))
    drops = textile_path(make,authored,side+"CurtainTasselRopes",BRAID)
    collars = textile_path(make,authored,side+"CurtainTasselCollars",BRAID)
    skirts = textile_path(make,authored,side+"CurtainTasselSkirts",BRAID)
    fringe = textile_path(make,authored,side+"CurtainTasselFringe",BRAID)
    lengths = ((-1,.466),(1,.389)) if side=="Left" else ((-1,.510),(1,.367))
    for side,drop in lengths:
        end = knot+Vector((side*.092,-.042,-drop))
        yokes = [knot.lerp(end,t)+Vector((side*.045*math.sin(math.pi*t),
                                         -.038*math.sin(math.pi*t),0))
                 for t in (i/84 for i in range(85))]
        twist(drops,yokes,.017,guide=(1,0,0))
        loft(collars,end,((-.055,.034,0),(-.045,.046,.002),(-.031,.050,.002),
                          (-.012,.043,.003),(.007,.033,.002),(.017,.026,.001),
                          (.035,.016,0)),28)
        loft(skirts,end,((-.217,.047,.004),(-.206,.057,.003),(-.147,.052,.004),
                         (-.085,.041,.003),(-.043,.035,.002),(-.030,.036,.001)),36)
        for j in range(34):
            a = math.tau*j/34
            run = []
            length = .227+.015*math.sin(7*a+side*.71)+.007*math.cos(13*a)
            for i in range(8):
                t = i/7
                r = .036+.027*t-.002*math.sin(math.pi*t)
                angle = a+.12*t+.036*math.sin(5*a)*t*t
                run.append(end+Vector((r*math.cos(angle)+side*.010*t*t,
                                       r*math.sin(angle),-.045-(length-.045)*t)))
            cord(fringe,run,.0035,sides=6,guide=(1,0,0))


def build(make, authored, sign):
    side = "Left" if sign < 0 else "Right"
    parts = []

    def make_part(name,finish):
        mesh = make(name,finish)
        parts.append(mesh)
        return mesh

    def sample(u,v):
        return cloth(u,v,left=sign<0)

    fabric(make_part,authored,sample,side)
    sewn_edges(make_part,authored,sample,side)
    tieback(make_part,authored,side)
    if sign < 0:
        mirror = Matrix.Diagonal((-1.,1.,1.,1.))
        for mesh in parts:
            bmesh.ops.transform(mesh,matrix=mirror,verts=list(mesh.verts))


def maps(write):
    size = 1024
    v,u = np.mgrid[:size,:size]/size
    x,y = math.tau*u,math.tau*v
    noise = np.random.default_rng(273).standard_normal((size,size))
    f = np.fft.fftfreq(size)
    rad = f[:,None]**2+f[None,:]**2
    field = np.fft.rfft2(noise)

    def band(width):
        values = np.fft.irfft2(field*np.exp(-rad[:,:size//2+1]*width**2),s=(size,size),axes=(0,1))
        return np.tanh(values/values.std()*.57)

    dye, pile, fiber = (band(width) for width in (97,13,2.4))

    def export(name,color,height,roughness,metal):
        du = (np.roll(height,-1,1)-np.roll(height,1,1))*.5
        dv = (np.roll(height,-1,0)-np.roll(height,1,0))*.5
        ones = np.ones_like(height)
        vectors = np.dstack((-du,-dv,ones))
        normal = .5+.5*vectors/np.linalg.norm(vectors,axis=2,keepdims=True)
        write(name,color)
        write(name+"_N",normal)
        write(name+"_Mask",np.dstack((ones*metal,ones,ones*0,1-roughness)))

    warp = np.sin(116*x+.35*pile+.19*np.sin(4*y))
    weft = np.cos(126*y+.32*np.sin(3*x)+.22*fiber)
    nap = .29*warp+.11*weft+.20*fiber+.08*pile
    color = np.array([.504,.100,.151])+(.024*dye+.011*pile+.008*nap)[...,None]*np.array([1.,.48,.66])
    export(VELVET,color,nap,.824+.033*pile+.020*warp,0)

    rib = np.cos(98*x+31*y+.21*pile)
    twill = np.cos(17*x-21*y+.13*dye)
    relief = .22*rib+.095*twill+.12*fiber
    color = np.array([.785,.589,.342])+(.052*twill+.047*pile+.029*rib)[...,None]*np.array([1.,.89,.71])
    export(BRAID,color,relief,.615+.064*pile+.053*twill,.17+.05*twill)
