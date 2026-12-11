"""Stalls row elevations and the stairways linking the foyer, seats and front apron."""

from itertools import pairwise
from math import hypot

ROW_COUNT = 13
FIRST_ROW_Y = 19.0
ROW_SPACING = 1.53
ROW_RISE = .12
ROW_CURVE = .018
REAR_HEIGHT = .87
FRONT_HEIGHT = REAR_HEIGHT-(ROW_COUNT-1)*ROW_RISE
INNER_EDGE = 1.34
OUTER_EDGE = 7.73
CROSS_STAIR_START = 5.68
CROSS_LANDING = (38.88,39.98)

# Six regular entrance steps leave a level threshold and a landing behind the rear row.
REAR_STEPS = tuple((15.04+i*.34,REAR_HEIGHT*(i+1)/6) for i in range(6))
SIDE_RETURN = ((35.14,-.22),(35.57,-.11),(36.00,0.0))


def row_height(row):
    return REAR_HEIGHT-row*ROW_RISE


def row_y(row,x):
    return FIRST_ROW_Y+row*ROW_SPACING+ROW_CURVE*x*x


def row_at(x,y):
    return round((y-row_y(0,x))/ROW_SPACING)


def core_steps(x):
    bank_offset=min(OUTER_EDGE,max(INNER_EDGE,abs(x)))
    return REAR_STEPS+tuple((row_y(i-.5,bank_offset),row_height(i)) for i in range(1,ROW_COUNT))


SIDE_STEPS = core_steps(OUTER_EDGE)[:len(REAR_STEPS)+10]+SIDE_RETURN


def height_at(steps,y):
    for edge,height in reversed(steps):
        if y>=edge:
            return height
    return 0.0


def tread_runs(steps,start,end):
    marks=[start,*(y for y,_ in steps if start<y<end),end]
    return [(a,b,height_at(steps,a)) for a,b in pairwise(marks)]


def outline(steps,start,end):
    """Top contour including the vertical risers and small timber nosing bevels."""
    bevel=.006
    result=[(start,height_at(steps,start))]
    for y,z in steps:
        if not start<y<end:
            continue
        previous=result[-1][1]
        if z>previous:
            result.extend(((y,previous),(y,z-bevel),(y+bevel,z)))
        else:
            result.extend(((y-bevel,previous),(y,previous-bevel),(y,z)))
    result.append((end,result[-1][1]))
    return result


def closed_sweep(bm, contours, place, base, riser_slot):
    rings=[]
    rise_edges=set()
    for i,(across,line) in enumerate(contours):
        if i==0:
            rise_edges={j for j,(a,b) in enumerate(pairwise(line)) if abs(b[1]-a[1])>.000001}
        section=[*line,(line[-1][0],base),(line[0][0],base)]
        rings.append([bm.verts.new(place(across,along,z)) for along,z in section])
    count=len(rings[0])
    for a,b in pairwise(rings):
        for i in range(count):
            j=(i+1)%count
            face=bm.faces.new((a[i],a[j],b[j],b[i]))
            if i in rise_edges:
                face.material_index=riser_slot
    bm.faces.new(rings[0][::-1]).material_index=riser_slot
    bm.faces.new(rings[-1]).material_index=riser_slot


def side_aisle(bm,left,right,start,end,riser_slot=0):
    line=outline(SIDE_STEPS,start,end)
    closed_sweep(bm,[(left,line),(right,line)],lambda x,y,z:(x,y,z),-.77,riser_slot)


def terraces(bm,start,end,riser_slot=0):
    positive=[INNER_EDGE+(OUTER_EDGE-INNER_EDGE)*i/24 for i in range(25)]
    positions=[*(-x for x in reversed(positive)),*positive]
    contours=[(x,outline(core_steps(x),start,end)) for x in positions]
    closed_sweep(bm,contours,lambda x,y,z:(x,y,z),-.77,riser_slot)

    # The right-hand flight returns to the stage-wing approach. On the left the
    # orchestra stair's retaining wall closes this end of the cross-aisle.
    n=5
    landing_height=-.012
    run=(OUTER_EDGE-CROSS_STAIR_START)/n
    rise=(landing_height-FRONT_HEIGHT)/n
    events=tuple((CROSS_STAIR_START+i*run,FRONT_HEIGHT+rise*(i+1)) for i in range(n))
    # The last tread seats just below the landing. Hide its end cap inside the
    # side deck so the two junction faces never render in the same plane.
    line=outline(events,CROSS_STAIR_START,OUTER_EDGE+.026)
    contours=[(y,line) for y in CROSS_LANDING]
    closed_sweep(bm,contours,lambda y,x,z:(x,y,z),FRONT_HEIGHT-.075,riser_slot)


def fabric_strip(bm,join_rings,authored,line,lo,hi,top):
    def normal(a,b):
        dy,dz=b[0]-a[0],b[1]-a[1]
        length=hypot(dy,dz)
        return -dz/length,dy/length

    normals=[normal(a,b) for a,b in pairwise(line)]
    distances=[0.0]
    for a,b in pairwise(line):
        distances.append(distances[-1]+hypot(b[0]-a[0],b[1]-a[1]))
    rings=[]
    coordinates={}
    for i,(y,z) in enumerate(line):
        before=normals[max(0,i-1)]
        after=normals[min(i,len(normals)-1)]
        factor=1+before[0]*after[0]+before[1]*after[1]
        ey=(before[0]+after[0])/factor
        ez=(before[1]+after[1])/factor
        ring=[]
        for x,offset in ((lo,-.004),(hi,-.004),(hi,top),(lo,top)):
            vert=bm.verts.new((x,y+ey*offset,z+ez*offset))
            ring.append(vert)
            coordinates[vert]=((x-lo)/(hi-lo),distances[i],offset)
        rings.append(ring)
    old_faces=set(bm.faces)
    join_rings(bm,rings,True)
    uv=bm.loops.layers.uv.verify()
    authored.add(bm)
    for face in bm.faces:
        if face in old_faces:
            continue
        values=[coordinates[loop.vert] for loop in face.loops]
        u_span=max(v[0] for v in values)-min(v[0] for v in values)
        v_span=max(v[1] for v in values)-min(v[1] for v in values)
        for loop,(u,v,t) in zip(face.loops,values):
            loop[uv].uv=((v/3.1,t/3.1) if u_span<.001 else
                         (u,t/3.1) if v_span<.00001 else (u,v/3.1))


def runner(mesh,join_rings,authored,area):
    line=outline(core_steps(0),14.84,39.96)
    fabric_strip(mesh(area,"CentralRunner","RunnerVelvet"),join_rings,authored,line,-1.09,1.09,.009)
    trim=mesh(area,"RunnerBoundEdge","Red")
    for lo,hi in ((-1.113,-1.088),(1.088,1.113)):
        fabric_strip(trim,join_rings,authored,line,lo,hi,.012)


def placed_seat(placement):
    x,y,_=placement["位置"]
    row=row_at(x,y)
    if not 0<=row<ROW_COUNT:
        raise ValueError(f"Seat outside the stalls rows at {(x,y)}")
    return [x,y,row_height(row)]
