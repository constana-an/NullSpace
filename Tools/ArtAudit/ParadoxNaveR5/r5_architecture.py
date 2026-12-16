"""Room-scale R5 compositional geometry. No collider, signage, light or doorway switch."""
import sys,math
from pathlib import Path
root=Path.cwd()
sys.path.insert(0,str(root/'Tools/Blender/ParadoxSanctuary'))
from north_gallery import loft,export,kit,out,bpy,TRIM,STONE,WORN,BASALT,SHADE,COPPER
from mathutils import Vector
# The older kit's short blocks fit a four-unit material band. Keep longer
# legs and deep shadow wings within their original stone role too.
raw_finish=kit.finish
def large_finish(vertices,radius,role):
    start=len(kit.coords)
    raw_finish(vertices,radius,role)
    loops=kit.coords[start:]
    lo=min(p[0]-4*role for p in loops);hi=max(p[0]-4*role for p in loops)
    if lo<.03 or hi>3.95:
        for i,(u,v) in enumerate(loops,start):
            kit.coords[i]=(4*role+.07+3.86*(u-4*role-lo)/max(.01,hi-lo),v)
kit.finish=large_finish

def b3(p):
    x,y,z=p
    return (-x,-z,y)
def piece(rows,role,bevel=.022):
    loft([[b3(p) for p in ring] for ring in rows],role,bevel)
def cube(x0,x1,y0,y1,z0,z1,role,bevel=.028):
    piece([[(x,y,z) for x,y in ((x0,y0),(x1,y0),(x1,y1),(x0,y1))]
           for z in (z0,z1)],role,bevel)
def beam(a,b,side,depth,role):
    A,B=Vector(a),Vector(b)
    u=(B-A).normalized()
    v=u.orthogonal().normalized()*side/2
    w=u.cross(v).normalized()*depth/2
    piece([[(p+v*t+w*z) for t,z in ((-1,-1),(1,-1),(1,1),(-1,1))] for p in (A,B)],role,.018)

def wing():
    def bank(x,X,y,Y,z,Z,role,b):
        cut=lambda v:-14.9+(v+14.9)*.84
        cube(x-.88,X-.88,y,Y,cut(z),cut(Z),role,b)
    # A real masonry return on the canal bank. The existing walk remains clear.
    # The last bay steps back rather than ending as a thin screen in front of the camera.
    for idx,(za,zb,west,top) in enumerate(((-15.61,-14.91,-79.68,13.16),
        (-16.77,-15.63,-80.33,13.93),(-17.93,-16.79,-80.13,12.9),
        (-19.15,-17.95,-79.88,10.84),(-19.58,-19.18,-79.21,9.47))):
        east=-77.62-.10*idx
        for i in range(int((top-7.51)/.67)+1):
            y=7.46+i*.67
            Y=min(y+.647,top)
            if Y-y<.081:continue
            if i%2:
                d=(za+zb)/2-.15
                for a,b in ((za,d-.012),(d+.012,zb)):
                    bank(west,east,y,Y,a,b,STONE if i%4==1 else WORN,.028)
            else:bank(west,east,y,Y,za,zb,BASALT if i<=1 else WORN,.029)
        bank(west-.11,east+.036,top-.04,top+.23,za-.042,zb+.037,TRIM,.028)
    # Deep spring block where the retained bank starts climbing. No isolated feathered decal.
    bank(-79.92,-77.56,7.46,8.24,-19.53,-14.96,BASALT,.04)
    bank(-80.06,-77.49,8.18,8.31,-19.36,-15.04,TRIM,.027)

def rotated_stair():
    # Old up goes toward world +Z. Old horizontal treads now stand on end, high over the live route.
    ox,oy,oz=-90.25,16.94,-27.93
    def q(u,h,t):return (ox+u,oy-t,oz+h)
    def chunk(u,U,h,H,t,T,role,b=.026):
        piece([[q(x,y,z) for x,y in ((u,h),(U,h),(U,H),(u,H))] for z in (t,T)],role,b)
    # The fracture exposes a coherent old flight and stair string, not an aligned grid of vents.
    for i in range(11):
        z=i*.516
        h=(i+1)*.268
        chunk(-2.97,1.50,h-.69,h-.085,z-.025,z+.517,STONE if i%3==0 else BASALT)
        chunk(-1.10,1.61,h-.100,h,z+.015,z+.512,WORN,.026)
        chunk(.93,1.62,h-.092,h,z+.035,z+.492,TRIM,.018)
        if i in (0,2,5,8,10):
            a=q(1.54,h+.072,z+.15); b=q(1.54,h+1.12,z+.15)
            beam(a,b,.20,.17,TRIM)
            chunk(1.36,1.71,h+.03,h+.15,z+.016,z+.284,WORN,.022)
    beam(q(1.53,1.391,.13),q(1.53,4.218,5.32),.198,.142,TRIM)
    beam(q(1.57,1.187,.13),q(1.57,4.012,5.32),.107,.103,SHADE)
    beam(q(-1.4,-.32,.02),q(-1.4,2.52,5.68),.66,.49,BASALT)
    # The cut return lands against the old masonry behind at both ends.
    chunk(-3.84,1.53,2.72,2.95,5.65,6.32,TRIM,.028)
    chunk(-4.47,-.35,-.39,.31,-.40,.34,BASALT,.036)
def overturned_door():
    # A whole older passage turned through 90 degrees within the warped shell.
    # The cap wants to rise to former +Y, but in the live scene it points across the city.
    xo,yo,zo=-91.17,14.55,-31.33
    def q(u,h,t):return (xo-t,yo-u,zo+h)
    def block(u,U,h,H,t,T,role,b=.032):
        piece([[q(x,y,z) for x,y in ((u,h),(U,h),(U,H),(u,H))] for z in (t,T)],role,b)
    def ring(a,b,ri,ro,t,T,role,bev=.026):
        pts=[(r*math.cos(k),2.18+r*math.sin(k)) for r,k in ((ri,a),(ro,a),(ro,b),(ri,b))]
        piece([[q(x,y,z) for x,y in pts] for z in (t,T)],role,bev)
    for side in (-1,1):
        ends = lambda a,b: tuple(sorted((a*side,b*side)))
        for l in range(4):
            lo,hi=ends(1.27,1.96 if l in (0,3) else 1.82)
            block(lo,hi,.14+l*.512,.631+l*.512,.0,1.61 if side==1 else 1.34,STONE if l in (1,2) else WORN,.032)
        for h,H,a,b,role in ((-.033,.15,1.18,2.02,BASALT),(1.9,2.027,1.215,1.893,TRIM),(2.066,2.194,1.213,1.95,WORN)):
            lo,hi=ends(a,b)
            block(lo,hi,h,H,-.06,1.68,role,.024)
    for i in range(11):
        a,b=(i*math.pi/11+.025,(i+1)*math.pi/11-.025)
        ring(a,b,1.27,1.80,-.028,1.35,WORN if i==5 else STONE)
        ring(a,b,1.222,1.331,-.086,1.34,TRIM,.014)
    # Exterior outer wall tears away in uneven courses; neither floating gateway nor smooth disk.
    for j,(u,U,h,H,t,T) in enumerate(((-2.31,-1.85,-.13,.62,.31,2.52),(-2.73,-1.82,.63,1.16,.46,2.24),
                                      (-2.18,-1.80,1.18,1.92,.31,2.59),(-1.91,-1.43,2.08,2.58,.69,2.21),
                                      (1.85,2.38,.02,.53,.41,2.92),(1.83,2.26,.55,1.12,.46,2.81),
                                      (1.84,2.53,1.14,1.68,.57,2.60),(1.57,2.22,1.67,2.13,.42,2.75))):
        block(u,U,h,H,t,T,WORN if j%3 else BASALT,.033)
    # The small landing and three whole treads continue into the former street.
    # Seeing a stair-to-door pair lets players recognise which direction gravity used to point.
    block(-1.42,1.53,-.22,-.045,-1.11,1.71,TRIM,.027)
    for i in range(3):
        h=-.26-i*.229
        t=-1.14-.43*i
        block(-1.47,1.62,h-.38,h-.01,t-.428,t+.029,BASALT,.026)
        block(-1.49,1.64,h-.07,h,t-.446,t+.0,TRIM,.020)
    # Dark old threshold is visible through the rotated gate; leave opening actually see-through.
    for i,(u,z) in enumerate(((-.87,.145),(-.38,.135),(.47,.13),(1.04,.13))):
        block(u,u+.34,-.195,-.156,-.75,1.77,WORN,.015)

for name,fn in [('CanalWing',wing),('OverturnedStair',rotated_stair),('OverturnedDoor',overturned_door)]:
    kit.rng.seed(23016)
    fn();export(name)
print('[R5] authored room-scale bank, rotated stair, and turned gate memory; render-only trials')
