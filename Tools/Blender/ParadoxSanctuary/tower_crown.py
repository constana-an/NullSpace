"""Blender -b --factory-startup -P tower_crown.py -- LOOKDEV_FOLDER [check].
Regenerate the shared surveyed bed and the three upper tower meshes.
Survey coordinates are west, north, height, in metres.
"""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from north_gallery import (box, loft, rod, turned, bead, survey, export, pi, cos, sin,
                           WALK, TRIM, RISER, IRON, BRASS, STONE, SHADE,
                           WORN, BASALT, COPPER, out, bpy, kit)


def courses(a,b,n,gap=.009):
    for i in range(n):
        yield a+(b-a)*i/n+gap*.5,a+(b-a)*(i+1)/n-gap*.5


def paving(plan,key):
    for x,X,z,Z,y,Y in plan[key]:
        box(x,X,z,Z,y,Y,.011,WALK if key=='roof' else STONE)


def stair(plan):
    # Return flight faces south. The two runs have the same rise but different goings.
    for i,(x,X,z,Z,y,Y) in enumerate(sorted(plan['return_stair'],key=lambda p:p[-1])):
        joints=[x,x+.285]+([-3.17,-2.32,-1.61] if i%2 else [-3.008,-1.972])+[X-.285,X]
        for k,(a,b) in enumerate(zip(joints,joints[1:])):
            end=k in (0,len(joints)-2)
            box(a+.003,b-.003,z,Z,Y-.101,Y,.010 if end else .008,TRIM if end else WALK)
            box(a+.004,b-.004,z+.003,Z-.022,y,Y-.106,.004,BASALT if end else RISER)
        for c in (x+.205,X-.205):
            box(c-.012,c+.012,z+.008,Z-.008,Y-.003,Y+.003,.001,BRASS)
            box(c-.012,c+.012,Z-.005,Z+.003,Y-.094,Y-.006,.001,BRASS)
    # Continuous raking beams below the end blocks. One splice for every three treads.
    def stringer(x,X,lo,hi,role):
        for a,b in courses(32.98,39.47,6,{STONE:.009,BASALT:.013,COPPER:.017}[role]):
            loft([[(u,z,13.5+3*(39.47-z)/6.49+h) for u,h in
                   ((x,lo),(X,lo),(X,hi),(x,hi))] for z in (a,b)],role,.006)
    for x in (-4.134,-.846):
        stringer(x-.06,x+.06,-.37,-.055,STONE)
        stringer(x-.084,x+.084,-.431,-.352,BASALT)
        stringer(x-.066,x+.066,-.354,-.308,COPPER)


def rails(plan,middle):
    # Follow each original post; keep the low return lantern and its existing mitred saddle.
    blocks=[p for p in plan['guards'] if (p[4]<15)==middle]
    posts=[p for p in blocks if p[5]-p[4]>.3]
    for x,X,z,Z,y,Y in posts:
        box(x,X,z,Z,y,Y,.011,STONE)
        for d,l,h,role in [(.048,y+.009,y+.136,BASALT),(.035,y+.13,y+.182,TRIM),
                           (.014,y+.177,y+.21,COPPER),(.019,Y-.115,Y-.07,BRASS),
                           (.043,Y-.074,Y-.012,TRIM)]:
            box(x-d,X+d,z-d,Z+d,l,h,.006,role)
    for x,X,z,Z,y,Y in blocks:
        if Y-y>.3:
            continue
        across=X-x>Z-z
        centres=sorted((a+b)*.5 if across else (c+d)*.5 for a,b,c,d,_,_ in posts
                       if x<(a+b)*.5<X and z<(c+d)*.5<Z)
        joints=[x if across else z]+centres[1:-1]+[X if across else Z]
        for a,b in zip(joints,joints[1:]):
            u,v,w,q=(a+.005,b-.005,z,Z) if across else (x,X,a+.005,b-.005)
            box(u,v,w,q,y,Y,.014,TRIM)
            box(u-.004,v+.004,w-.004,q+.004,y+.027,y+.053,.003,COPPER)
    if not middle:
        # Square corner key and bronze plinth under the lamp.
        box(7.693,7.89,32.85,33.25,17.154,17.31,.009,TRIM)
        turned(7.81,32.94,[(17.24,.189),(17.276,.217),(17.303,.214)],COPPER,12)


def fascia(a,b,at,h,count,side=1,swap=False):
    # Exposed stone face below a gallery. Recessed joint, fillet and tapered corbel shoes.
    def piece(l,r,d,D,y,Y,bevel,role):
        z,Z=sorted((at+side*d,at+side*D))
        if swap:
            box(z,Z,l,r,h+y,h+Y,bevel,role)
        else:
            box(l,r,z,Z,h+y,h+Y,bevel,role)
    for l,r in courses(a,b,count):
        piece(l,r,-.055,.059,-.574,-.127,.012,STONE)
        piece(l+.002,r-.002,-.042,.092,-.181,-.082,.011,TRIM)
        piece(l+.005,r-.005,-.027,.075,-.235,-.193,.005,COPPER)
        piece(l+.003,r-.003,-.059,.116,-.668,-.559,.013,BASALT)
        c=(l+r)/2
        piece(c-.142,c+.142,-.196,.104,-.761,-.665,.008,TRIM)
        piece(c-.111,c+.111,-.208,.051,-.849,-.755,.009,STONE)
        piece(c-.088,c+.088,-.222,.01,-.897,-.844,.006,COPPER)


def coffers(a,b,z,Z,ceiling,n,m):
    # Recesses between short bevelled ribs. The narrow inner step frames reflected sky.
    for l,r in courses(a,b,n):
        for c,d in courses(z,Z,m):
            box(l,r,c,d,ceiling-.067,ceiling+.031,.009,STONE)
            box(l+.057,r-.057,c+.057,d-.057,ceiling-.087,ceiling-.062,.005,BASALT)
            box(l+.091,r-.091,c+.091,d-.091,ceiling-.097,ceiling-.082,.003,WORN)


def mid_gallery(plan):
    paving(plan,'middle')
    stair(plan)
    rails(plan,True)
    fascia(1.14,6.91,41.08,13.5,5,-1)
    # Trim the dark underside of the top walk above the landings and the clock cabinet.
    coffers(7.687,10.882,40.75,46.962,15.8,3,6)
    coffers(-4.237,7.65,44.375,46.965,15.8,10,2)
    fascia(-4.23,7.62,44.37,16.5,10,-1)
    # Cabinet plinth, brass corner beads, drawer frames and graduated face around the pointer.
    for x in (.633,1.531,2.429):
        box(x-.032,x+.032,46.198,46.269,13.655,14.405,.007,COPPER)
    for x in (1.047,2.007):
        for h in (13.782,14.314):
            box(x-.373,x+.373,46.19,46.265,h,h+.028,.004,BRASS)
        for u in (x-.361,x+.361):
            box(u-.014,u+.014,46.188,46.252,13.798,14.327,.003,BRASS)
    for r,z,Z,role in [(.349,46.204,46.54,COPPER),(.318,46.184,46.211,BRASS),
                       (.291,46.164,46.19,SHADE)]:
        rod((1.39,z,14.95),(1.39,Z,14.95),r,role,36)
    for i in range(30):
        a=i*pi/15
        def tick(r):
            return (1.39+cos(a)*r,46.161,14.95+sin(a)*r)
        rod(tick(.211 if i%5==0 else .241),tick(.28),.009,BRASS,6)
    rod((1.39,46.156,14.95),(1.265,46.156,15.112),.015,BRASS)
    rod((1.39,46.119,14.95),(1.39,46.177,14.95),.045,BRASS,12)


def rose(x,z,h,r):
    # Eight-point wind rose. Set the face just above the joints, flush with the threshold inlay.
    for dh,R,role in [(.006,r,BASALT),(.012,.957*r,BRASS),(.018,.924*r,SHADE)]:
        turned(x,z,[(h+dh-.024,R),(h+dh,R)],role,64)
    for i in range(32):
        a=i*pi/16
        def point(radius,y,theta=a):
            return (x+r*radius*cos(theta),z+r*radius*sin(theta),h+y)
        rod(point(.805,.019),point(.912,.019),.009,BRASS,6)
        if i%4==0:
            for sign,role in [(-1,COPPER),(1,TRIM)]:
                loft([[point(.095,y,a+sign*.005),point(.281,y,a+sign*pi/8*.986),point(.78 if i%8==0 else .586,y,a+sign*.002)]
                      for y in (.014,.026)],role)
    turned(x,z,[(h+.01,.113*r),(h+.029,.104*r)],BRASS,20)


def bellhouse():
    # Underside and bearing line of the bell deck, between the stair and the south view.
    coffers(-3.77,5.87,27.861,31.622,19.533,8,3)
    for a,b in courses(-3.837,5.991,8):
        for z,Z,h,H,role in [(31.51,31.762,19.447,19.589,TRIM),
                           (31.57,31.685,19.581,19.783,STONE),
                           (31.58,31.727,19.773,19.823,COPPER),
                           (31.539,31.797,19.813,19.951,TRIM)]:
            box(a,b,z,Z,h,H,.009,role)
        for i in range(4):
            c=a+(i+.5)*(b-a)/4
            box(c-.074,c+.074,31.67,31.729,19.649,19.778,.006,WORN)
    for x in (-3.51,-.74,2.82,5.61):
        for d,z,h,H,role in [(.39,31.792,19.35,19.462,STONE),
                             (.348,31.742,19.287,19.356,COPPER),
                             (.299,31.675,19.184,19.293,TRIM),
                             (.223,31.568,19.093,19.193,BASALT)]:
            box(x-d,x+d,31.08,z,h,H,.011,role)
    for x in (-3.846,-1.192,-.287,2.367,3.272,5.928):
        for z in (28.17,31.28):
            for h,H,w,d,role in [(20.201,20.296,.216,.286,TRIM),(20.288,20.346,.195,.277,COPPER),
                                 (21.696,21.779,.188,.275,BRASS),(21.772,21.904,.23,.299,TRIM)]:
                box(x-w,x+w,z-d,z+d,h,H,.01,role)
    for x in (-2.5,1.04,4.62):
        # Thin sound bow and clapper collar around the existing cast bell.
        bead(x,29.73,22.063,.389,.049)
        bead(x,29.73,21.982,.094,.057,COPPER)
        bead(x,29.73,22.672,.193,.036,COPPER)
    for a,b in courses(-4.032,6.158,9):
        box(a,b,31.39,31.66,23.401,23.487,.008,STONE)
        box(a,b,31.479,31.687,23.48,23.526,.006,COPPER)


def window(west):
    # A local horizontal coordinate runs along each sill; depth increases towards the view.
    def frame(a,b,d,D,y,Y,r,role):
        if west:
            box(d,D,a,b,y,Y,r,role)
        else:
            box(a,b,-D,-d,y,Y,r,role)
    lo,hi,depth,lip=(29.18,32.82,12.61,19.35) if west else (5.45,10.52,-27.33,19.42)
    inside=depth-1.51
    for side in (lo,hi):
        for a,b,c,d,role in [(16.488,16.636,.213,.062,BASALT),(16.627,16.749,.189,.029,TRIM),
                            (16.74,16.783,.161,.018,COPPER),(19.016,19.104,.136,.023,COPPER),
                            (19.096,19.245,.189,.063,TRIM),(19.234,19.389,.235,.12,STONE)]:
            frame(side-c,side+c,inside-d,depth+.122,a,b,.009,role)
        for a,b in courses(16.774,19.027,5):
            frame(side-.108,side+.108,inside+.014,depth+.056,a,b,.01,STONE)
        frame(side-.063,side+.063,inside-.014,inside+.037,16.779,19.044,.005,BASALT)
        frame(side-.018,side+.018,inside-.029,inside-.011,16.772,19.02,.003,BRASS)
        # Twin curved brackets clasp the beam at either end without reducing the sightline.
        sign=1 if side==lo else -1
        for d in (inside+.226,depth-.156):
            def arc(a,r):
                return (side+sign*(.58-r*cos(a)),18.754+r*sin(a))
            for a,b in courses(0,pi/2,6,.003):
                section=[arc(a,.442),arc(a,.559),arc(b,.559),arc(b,.442)]
                loft([[(q,u,y) if west else (u,-q,y) for u,y in section]
                      for q in (d-.079,d+.079)],TRIM,.005)
    for a,b in courses(lo-.283,hi+.283,5 if west else 7):
        frame(a,b,inside-.135,depth+.153,lip-.065,19.59,.012,TRIM)
        frame(a+.002,b-.002,inside-.067,depth+.029,lip-.139,lip-.056,.008,BASALT)
        frame(a+.005,b-.005,inside-.089,inside+.049,lip-.112,lip-.081,.004,BRASS)
        frame(a+.037,b-.037,inside+.149,depth-.161,lip-.16,lip-.131,.006,WORN)
        frame(a+.003,b-.003,inside-.192,inside+.051,19.551,19.675,.009,WORN)
    for a,b in courses(lo+.09,hi-.09,4 if west else 6):
        frame(a,b,depth-.168,depth+.141,16.595,16.741,.01,TRIM)
        frame(a+.003,b-.003,depth-.181,depth-.145,16.643,16.682,.004,COPPER)
        frame(a,b,depth-.083,depth+.082,17.412,17.465,.008,COPPER)
    for i in range(12 if west else 17):
        u=29.4624+i*.27938 if west else 5.7317+i*.281667
        for h,w in ((16.736,.042),(17.291,.035)):
            frame(u-w,u+w,depth-w,depth+w,h,h+.058,.005,BRASS)


def roof(plan):
    paving(plan,'roof')
    rails(plan,False)
    fascia(-.73,3.51,32.99,16.5,4)
    fascia(3.51,7.68,32.99,16.5,4)
    fascia(33.02,44.37,7.68,16.5,10,-1,True)
    # Join the viewing lips at the corner, keeping the view to the high arcade clear.
    window(True)
    window(False)
    # Return plinths at the ends of the sills, enclosing the original rough stop stones.
    for x,z in ((5.48,28.76),(10.55,27.92),(12.27,29.39)):
        box(x-.176,x+.176,z-.176,z+.176,16.49,16.716,.019,BASALT)
        box(x-.188,x+.188,z-.188,z+.188,16.707,16.763,.008,TRIM)
        box(x-.146,x+.146,z-.146,z+.146,16.751,16.785,.006,COPPER)
    rose(9.317,31.041,16.5,1.065)
    # Frame the narrow end of the original hatch. Its face and lamp stay on the south side.
    for a,b,h,H,role in [(3.608,5.62,16.483,16.671,BASALT),(3.574,5.646,16.662,16.764,TRIM),
                         (3.647,5.576,16.749,16.82,COPPER),(3.623,5.593,19.215,19.303,BRASS),
                         (3.57,5.659,19.289,19.521,STONE)]:
        box(a,b,31.319,31.614,h,H,.009,role)
    for x in (3.68,5.54):
        box(x-.053,x+.053,31.342,31.606,16.807,19.224,.007,STONE)
        box(x-.021,x+.021,31.591,31.619,16.793,19.226,.004,BRASS)
    for r,d,role in [(.772,31.589,COPPER),(.704,31.597,SHADE),(.491,31.605,BASALT),(.167,31.618,BRASS)]:
        rod((4.61,31.551-r*.014,18.02),(4.61,d,18.02),r,role,40)
    for i in range(12):
        a=i*pi/6
        rod((4.61+.502*cos(a),31.599,18.02+.502*sin(a)),
            (4.61+.696*cos(a),31.599,18.02+.696*sin(a)),.014,BRASS)
    bellhouse()


def sunset_wall():
    # Six shallow blind arches on the 13.9 m west wall. Original ashlar
    # plane at 12.08, the face of the old cornice at 11.72.
    pitch=2.25
    for i in range(7):
        z=33.25+i*pitch
        for h,H,w,d,role in [
                (16.49,16.706,.198,11.693,BASALT),(16.7,16.795,.187,11.659,TRIM),
                (16.788,16.858,.155,11.721,STONE),(16.853,16.88,.144,11.734,COPPER),
                (16.874,18.093,.124,11.781,STONE),(18.086,18.134,.143,11.749,BRASS),
                (18.129,18.217,.165,11.716,TRIM),(18.211,18.266,.196,11.672,BASALT)]:
            box(d,12.102+(h-16.49)*.009,z-w,z+w,h,H,.007,role)
        # The old wall continues below the open slot alongside the
        # walkway. Taper each corbel into it and close the spandrel joint.
        loft([[(u,z+v,y) for u,v in ((d,-w),(12.098,-w),(12.098,w),(d,w))]
              for d,w,y in [(12.018,.101,16.108),(11.763,.149,16.41),
                            (11.748,.16,16.504)]],STONE,.006)
        box(11.958,12.089,z-.099,z+.099,18.238,19.326,.007,BASALT)
        for side in (-1,1):
            rod((11.783,z+side*.096,16.873),(11.783,z+side*.096,18.09),.024,TRIM,10)
        if 0<i<6:
            for r,d,role in [(.122,11.927,TRIM),(.085,11.914,COPPER),(.045,11.902,BRASS)]:
                rod((d,z,18.986),(d+.035,z,18.986),r,role,16)
        if i==6:
            continue
        c=z+pitch/2
        # Sunken spandrels, a splayed sill and a shadow reveal inside the voussoirs.
        for a,b in courses(16.787,19.323,5,.009):
            box(12.015,12.084,z+.092,z+pitch-.092,a,b,.006,BASALT)
        for a,b in courses(z+.15,z+pitch-.15,3,.008):
            box(11.843,12.042,a,b,16.775,16.934,.008,STONE)
            box(11.79,12.032,a,b,16.925,17.009,.009,TRIM)
        for side in (-1,1):
            u=c+side*.903
            box(11.893,12.033,u-.029,u+.029,16.992,18.262,.004,COPPER)
        for k,(a,b) in enumerate(courses(0,pi,17,.007)):
            for r,R,d,role in [(.933,1.104,11.777,STONE if k%4 else TRIM),
                               (.874,.931,11.894,COPPER)]:
                if k==8 and role==COPPER:
                    continue
                key=k==8
                if key:
                    d,r,R=11.692,.874,1.16
                loft([[(x,c+u*cos(t),18.255+.923*u*sin(t))
                       for u,t in ((r,a),(R,a),(R,b),(r,b))]
                      for x in (d,12.032 if key else 12.026)],role,.005)
        # Each pair of bays carries one bronze solar dial, echoing the compass at the door.
        if i%2==0:
            for r,d,role in [(.447,11.974,STONE),(.394,11.953,COPPER),(.365,11.939,SHADE),
                             (.182,11.917,BRASS),(.147,11.903,COPPER)]:
                rod((d,c,18.064),(d+.054,c,18.064),r,role,48)
            for h,R,r,role in [(11.876,.126,.147,BRASS),(11.854,.071,.126,BRASS),
                               (11.849,.024,.071,BRASS)]:
                rod((h,c,18.064),(h+(.006 if r==.071 else .027),c,18.064),R,role,32,r)
            for j in range(16):
                a=j*pi/8
                tip=.34 if j%2==0 else .282
                loft([[(x,c+r*cos(t),18.064+r*sin(t))
                       for r,t in ((.203,a-.118),(tip,a),(.203,a+.118))]
                      for x in (11.927,11.946)],BRASS)


def sunset():
    sunset_wall()
    # Continue the inside line of the return rail to the last stone before the sunset.
    for a,b in courses(33.127,46.918,15):
        for x in (8.137,10.702):
            box(x-.109,x+.109,a,b,16.491,16.509,.004,BASALT)
            box(x-.016,x+.016,a+.005,b-.005,16.505,16.516,.001,BRASS)
    for a,b in courses(33.05,46.95,12):
        box(11.955,12.138,a,b,16.487,16.71,.011,BASALT)
        box(11.924,12.106,a,b,16.697,16.768,.007,TRIM)
        box(11.894,12.149,a,b,19.308,19.406,.009,TRIM)
        box(11.846,12.108,a,b,19.402,19.46,.006,COPPER)
        box(11.72,12.118,a,b,19.45,19.592,.011,STONE)
    # Panel the soffit above the walk, stopping short of the crown of the exit.
    coffers(10.915,11.749,33.052,46.55,19.54,1,12)
    for a,b in courses(-4.205,7.935,11):
        box(a,b,46.99,47.209,16.491,16.661,.011,BASALT)
        box(a,b,46.92,47.181,16.652,16.743,.008,TRIM)
        box(a,b,46.491,47.229,19.411,19.568,.012,STONE)
        box(a+.003,b-.003,46.485,46.618,19.465,19.517,.005,COPPER)
        box(a,b,46.91,47.204,19.31,19.422,.01,TRIM)
    for a,b in courses(-3.983,7.576,11):
        box(a,b,44.292,44.49,16.557,16.626,.007,TRIM)
        box(a,b,44.297,44.471,17.299,17.369,.007,COPPER)
        u=(a+b)*.5
        box(u-.057,u+.057,44.33,44.458,16.62,17.31,.006,IRON)
        for y in (16.613,17.232):
            box(u-.084,u+.084,44.308,44.462,y,y+.077,.006,BRASS)
    # Elliptical archivolt with a bronze inner bead. Leave the original centre beacon exposed.
    for i,(a,b) in enumerate(courses(0,pi,31,.005)):
        for r,R,d,role in [(1.0,1.115,46.94,TRIM),(.968,.999,46.92,BRASS)]:
            if i in (14,15,16):
                continue
            loft([[(9.6+1.403*t*cos(k),z,18.292+1.214*t*sin(k))
                   for t,k in ((r,a),(R,a),(R,b),(r,b))] for z in (d,47.134)],role,.003)
    for x in (8.157,11.026):
        for h,H,w,role in [(16.494,16.693,.226,BASALT),(16.681,16.778,.196,TRIM),
                           (16.77,16.817,.152,BRASS),(16.81,17.161,.129,STONE),
                           (17.147,17.24,.156,COPPER),(18.369,18.434,.151,BRASS),
                           (18.426,18.52,.199,TRIM)]:
            box(x-w,x+w,46.808,47.179,h,H,.009,role)
        for dx in (-.081,.081):
            rod((x+dx,46.894,17.207),(x+dx,46.894,18.4),.019,BRASS)
        for y in (17.341,18.259):
            box(x-.105,x+.105,46.849,46.952,y,y+.024,.003,COPPER)
    for a,b in courses(8.524,10.628,7):
        for z in (46.673,47.207):
            box(a,b,z-.098,z+.098,16.486,16.508,.005,WORN)
            box(a+.006,b-.006,z-.021,z+.021,16.505,16.5163,.002,BRASS)
    rose(9.6,45.826,16.5,.694)


if __name__=='__main__':
    levels=[13.5+i/6 for i in range(1,19)]
    if sys.argv[-1]=='check':
        for name in ('TowerFlight','TowerCrown','TowerSunset'):
            bpy.ops.import_scene.fbx(filepath=str(out/(name+'.fbx')))
            kit.audit(bpy.context.selected_objects[0],levels if name=='TowerFlight' else ())
    else:
        plan=survey()
        mid_gallery(plan)
        export('TowerFlight',levels)
        roof(plan)
        export('TowerCrown')
        sunset()
        export('TowerSunset')
