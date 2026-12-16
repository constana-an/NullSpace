"""Blender -b --factory-startup -P upper_waterway.py -- LOOKDEV_FOLDER [waterway] [check].
Render-only work at surveyed west, north, height coordinates (metres).
"""
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
from north_gallery import (box, rod, loft, export, kit, out, bpy, sin, cos, pi,
                           TRIM, STONE, WORN, BASALT, IRON, BRASS, COPPER, SHADE)
from tower_crown import courses


def bearing():
    # The deck ends at -3.90. Only the projecting end of the last bay lacks a bed.
    x, z = 16.825, -5.225
    for y,Y,w,d,role in [(1.038,1.136,.447,.334,BASALT), (1.126,1.198,.482,.372,TRIM),
                         (1.19,1.391,.422,.331,STONE), (1.383,1.435,.46,.357,BASALT),
                         (1.427,1.489,.495,.381,TRIM)]:
        box(x-w,x+w,z-d,z+d,y,Y,.009,role)
    # A shallow return carries the edge of the terrace back to its first complete slab.
    for a,b in courses(-4.919,-3.875,2):
        box(16.478,17.172,a,b,1.044,1.367,.013,STONE)
        box(16.417,17.233,a,b,1.355,1.452,.007,TRIM)
    for i in range(5):
        a=-5.446+.83*i
        box(17.244,17.293,a,a+.805,.883,.986,.006,BASALT)
        box(17.269,17.308,a+.038,a+.768,.923,.95,.004,COPPER)


def balustrade(start,end,count,z,top,floor=7.5):
    # The cap is carried on the original uprights. Leave the view beneath the second rail open.
    pitch=(end-start)/(count-1)
    for i in range(count):
        x=start+i*pitch
        for y,Y,w,role in [(floor-.014,floor+.082,.168,BASALT),(floor+.071,floor+.12,.149,TRIM),
                           (floor+.113,floor+.142,.132,COPPER),(top-.244,top-.188,.139,STONE),
                           (top-.196,top-.141,.158,TRIM)]:
            box(x-w,x+w,z-w-.011,z+w+.011,y,Y,.006,role)
        # Flush brass saddles at alternate joints, with two sunk rivets.
        if i%2==0 or i==count-1:
            box(x-.059,x+.059,z-.173,z+.173,top-.087,top+.022,.005,COPPER)
            for q in (-.116,.116):
                rod((x,z+q,top+.012),(x,z+q,top+.029),.019,BRASS,8)
        if i==count-1:
            continue
        box(x-.027,x+pitch+.016,z-.059,z+.059,top-.007,top+.029,.008,SHADE)
        box(x-.023,x+pitch+.012,z-.023,z+.023,top+.024,top+.039,.003,BRASS)
        rod((x+.099,z,floor+.331),(x+pitch-.099,z,floor+.331),.028,SHADE,10)
        for c in (x+.1,x+pitch-.1):
            rod((c-.047,z,floor+.331),(c+.047,z,floor+.331),.052,COPPER,8)


def threshold():
    # The substrate already carries two 153 mm sills. Return the coping at the
    # water instead of adding a third course in the path of the player.
    for z in (10.17,13.41):
        for a,b in courses(73.61,78.081,5):
            profile=[(-.229,7.491),(-.223,7.516),(-.141,7.649),(.141,7.649),
                     (.223,7.516),(.229,7.491)]
            loft([[(x,z+d,h) for d,h in profile] for x in (a,b)],BASALT,.004)
            for side in (-1,1):
                q=z+side*.119
                box(a+.003,b-.003,q-.014,q+.014,7.642,7.659,.003,COPPER)
        for x in (73.408,78.106):
            box(x-.203,x+.203,z-.197,z+.197,7.449,7.716,.015,TRIM)
            box(x-.176,x+.176,z-.171,z+.171,7.706,7.747,.007,SHADE)
            rod((x,z,7.731),(x,z,7.773),.095,COPPER,12,.082)
            rod((x,z,7.766),(x,z,7.79),.044,BRASS,8)
    # Split the grille into three removable combs with a clamp over each joint.
    for j in range(4):
        q=10.414+j*.917
        box(73.208,73.59,q-.072,q+.072,7.27,7.666,.01,BASALT)
        box(73.195,73.604,q-.061,q+.061,7.657,7.704,.006,COPPER)
        for x in (73.255,73.546):
            rod((x,q,7.698),(x,q,7.723),.026,BRASS)
        if j==3:
            break
        for x in (73.261,73.497):
            box(x-.039,x+.039,q+.059,q+.858,7.549,7.657,.005,SHADE)
            box(x-.017,x+.017,q+.069,q+.848,7.652,7.67,.003,BRASS)
        for k in range(7):
            c=q+.137+.107*k
            box(73.236,73.535,c-.022,c+.022,7.272,7.592,.004,IRON)
            box(73.216,73.248,c-.027,c+.027,7.439,7.607,.005,SHADE)


def canal_gate():
    # Existing lantern and arch centres, both measured from the deck.
    for x in (74.18,77.50):
        for y,Y,w,d,role in [(7.681,7.785,.339,.407,BASALT),(7.772,7.854,.295,.378,TRIM),
                             (7.839,7.88,.246,.345,COPPER),(9.17,9.239,.231,.346,TRIM),
                             (9.228,9.368,.267,.39,BASALT),(9.297,9.33,.28,.407,COPPER),
                             (9.512,9.563,.349,.41,TRIM)]:
            box(x-w,x+w,18.07-d,18.07+d,y,Y,.008,role)
        for j in range(3):
            y=7.87+j*.436
            box(x-.156,x+.156,17.682,17.789,y,y+.423,.009,WORN)
            for dx in (-.127,.127):
                box(x+dx-.016,x+dx+.016,17.668,17.695,y+.021,y+.402,.004,TRIM)
        rod((x,17.741,8.52),(x,17.649,8.52),.094,SHADE,8)
        rod((x,17.666,8.52),(x,17.632,8.52),.053,BRASS,8,.038)
    # Radiating voussoirs stay inside the original spring line. Close the
    # spandrels with stone behind the outer band, leaving the bore open.
    def circle(a,r,z):
        return 75.84+r*cos(a),z,9.547+r*sin(a)
    for i in range(21):
        a,b=i*pi/21+.003,(i+1)*pi/21-.003
        key=i==10
        for r,R,d,D,role in [(1.426,1.524,17.637,18.499,BASALT),
                              (1.455,1.492,17.62,17.68,COPPER),
                              (1.517,1.912,17.545 if key else 17.668,17.786,TRIM if key or i%3 else STONE),
                              (1.897,1.97,17.605,17.837,WORN)]:
            inset={COPPER:.002,BASALT:0,WORN:.001}.get(role,.003)
            l,h=a+inset,b-inset
            loft([[circle(u,t,z) for u,t in [(l,r),(h,r),(h,R),(l,R)]]
                  for z in (d,D)],role,.004)
        if i%3==1:
            x,z,h=circle((a+b)*.5,1.716,17.695)
            rod((x,z,h),(x,17.524 if key else 17.641,h),.069 if key else .039,BRASS,8)
    for a,b in courses(73.93,77.75,12):
        def fill(x):
            return 9.54+(1.86**2-min(1.85,abs(x-75.84))**2)**.5
        loft([[(x,z,y) for x,y in [(a,fill(a)),(b,fill(b)),(b,11.677),(a,11.677)]]
              for z in (17.729,18.416)],STONE,.007)
    for a,b in courses(73.834,77.846,5):
        box(a,b,17.627,18.513,11.538,11.688,.009,BASALT)
        box(a+.006,b-.006,17.606,18.534,11.572,11.605,.004,COPPER)
        box(a-.001,b+.001,17.562,18.578,11.812,11.932,.012,TRIM)
    for x in (73.53,78.14):
        for i in range(4):
            z=14.91+i*4.13/3
            for h,w,d,role in [(7.562,.18,.137,BASALT),(7.654,.154,.056,COPPER),(8.146,.168,.132,TRIM)]:
                box(x-w,x+w,z-w,z+w,h-d*.5,h+d*.5,.005,role)
            if i<3:
                rod((x,z+.095,7.877),(x,z+1.274,7.877),.033,SHADE)
                box(x-.063,x+.063,z-.024,z+1.363,8.334,8.38,.005,COPPER)
    # Dress the cut jamb of the original floor beyond the arch.
    for j in range(9):
        y=7.501+j*.519
        box(74.847,75.554,18.961,19.07,y,y+.505,.012,WORN if j%2 else STONE)
    for y,role in [(7.71,TRIM),(8.214,COPPER),(10.032,TRIM),(11.827,BASALT)]:
        box(74.782,75.62,18.911,19.598,y,y+.103,.01,role)


def overlook():
    # View over the theatre. Keep both side rails below the skyline.
    for x,stations in [(53.21,(2.61,3.63,4.665,5.611)),(54.51,(2.61,5.611)),
                       (55.768,(2.61,2.992,5.611))]:
        for z in stations:
            for h,H,w,role in [(7.49,7.58,.151,BASALT),(7.569,7.635,.137,TRIM),
                               (7.628,7.663,.119,COPPER),(8.097,8.15,.116,SHADE),
                               (8.139,8.204,.134,TRIM),(8.185,8.253,.147,STONE)]:
                box(x-w,x+w,z-w,z+w,h,H,.006,role)
            box(x-.065,x+.065,z-.132,z+.132,8.239,8.356,.007,COPPER)
            for q in (-.081,.081):
                rod((x,z+q,8.35),(x,z+q,8.37),.018,BRASS)
    for z in (2.61,5.611):
        for a,b in courses(53.23,55.762,2):
            box(a,b,z-.051,z+.051,8.326,8.349,.003,SHADE)
            for x in (a+.155,b-.155):
                for h in (7.85,8.042):
                    rod((x-.034,z,h),(x+.034,z,h),.044,COPPER,10)
    for a,b in courses(2.617,5.604,3):
        box(53.166,53.254,a,b,8.332,8.353,.003,SHADE)
        box(53.127,53.293,a+.113,b-.113,7.469,7.565,.008,STONE)


def canal():
    overlook()
    balustrade(59.52,77.76,14,6.27,8.335)
    balustrade(50.2317,73.1195,17,14.59,8.295)
    for start,end,count,z in ((59.52,77.76,14,6.27),(50.2317,73.1195,17,14.59)):
        for i in range(count-1):
            a=start+i*(end-start)/(count-1)
            b=start+(i+1)*(end-start)/(count-1)
            box(a+.008,b-.008,z-.208,z+.208,7.461,7.559,.009,STONE)
            box(a+.176,b-.176,z-.121,z+.121,7.552,7.588,.007,BASALT)
            for x in (a+.17,b-.17):
                rod((x,z,7.775),(x,z,7.889),.049,COPPER,8,.034)
    # Half bond on the dry upper stones and a continuous submerged rebate.
    for i in range(12):
        x=51.532+i*1.896
        end=73.29 if i==11 else x+1.884
        for z,side in ((10.17,1),(13.41,-1)):
            q=z+side*.127
            box(x+.013,end,q-.031,q+.031,7.332,7.586,.008,SHADE)
            box(x+.011,end-.002,q-.051,q+.051,7.571,7.627,.006,BASALT)
            for j,(a,b) in enumerate(courses(x+.007,end,1 if i==11 else 2,.012)):
                box(a,b,z-.16,z+.16,7.64,7.694,.008,STONE if (i+j)%3 else TRIM)
            c=z-side*.146
            box(x+.008,end,c-.021,c+.021,7.597,7.656,.004,BASALT)
            box(x+.016,end-.009,c-.024,c+.024,7.611,7.629,.002,COPPER)
            box(x+.01,end,c-.037,c+.037,7.459,7.544,.008,WORN)
            if i%3==1:
                box(x+.861,x+1.024,z-.17,z+.17,7.556,7.703,.006,COPPER)
                for t in (-.095,.095):
                    rod((x+.943,z+t,7.699),(x+.943,z+t,7.714),.021,BRASS,8)
    threshold()
    canal_gate()


def landing():
    # The lamp bay rests on two tapered corbels above the haunch of the vault.
    for x in (83.793,85.564):
        box(x-.257,x+.257,31.176,31.907,7.029,8.124,.017,BASALT)
        for i in range(4):
            h=8.08+i*.34
            box(x-.206,x+.206,31.113-.126*i,31.954,h,h+.331,.012,STONE)
        profile=[(31.683,8.16),(31.128,8.16),(30.89,8.831),(30.394,9.239),
                 (30.306,9.578),(31.683,9.578)]
        loft([[(a,z,h) for z,h in profile] for a in (x-.142,x+.142)],WORN,.012)
        box(x-.283,x+.283,30.344,32.118,9.443,9.628,.013,TRIM)
        box(x-.302,x+.302,30.31,32.135,9.61,9.698,.008,SHADE)
        box(x-.324,x+.324,30.287,32.144,9.689,9.893,.013,STONE)
        rod((x,30.313,9.788),(x,30.267,9.788),.055,COPPER,10)
    for side in (-1,0,1):
        def wrap(a,b,d,D,y,Y,role,r=.007):
            if side==0:
                box(83.3+a,83.3+b,30.46-D,30.46-d,y,Y,r,role)
            else:
                x=83.3 if side<0 else 85.99
                box(x-D if side<0 else x+d,x-d if side<0 else x+D,
                    30.46+a,30.46+b,y,Y,r,role)
        for a,b in courses(.012 if side else -.081,2.691 if side else 2.771,4):
            wrap(a,b,-.058,.072,9.794+.007*abs(side),10.44-.007*abs(side),BASALT)
            wrap(a+.008,b-.008,.049,.102,9.942,10.281,WORN)
            wrap(a+.014,b-.014,.067,.139,10.281,10.326,COPPER,.004)
            wrap(a+.008,b-.008,-.039,.131,10.318,10.467,TRIM)
            wrap(a+.016,b-.016,.048,.122,9.824,9.931,STONE)
    # The foremost stone post projects past the lamp bay. Carry it back
    # to the first full post on a bronze cantilever above the stair cheek.
    box(82.294,83.734,30.331,30.689,10.416,10.491,.008,BASALT)
    box(82.327,83.417,30.357,30.663,10.386,10.432,.005,COPPER)
    for z in (30.387,30.633):
        profile=[(82.371,10.411),(83.305,10.411),(83.305,10.045),
                 (83.211,10.068),(83.036,10.202),(82.846,10.289),(82.395,10.354)]
        loft([[(x,q,h) for x,h in profile] for q in (z-.021,z+.021)],SHADE,.004)
        rod((82.494,z,10.369),(83.283,z,10.067),.025,COPPER)
    for i in range(4):
        x=82.47+1.11*i
        for a,b,w,role in [(10.464,10.551,.159,TRIM),(10.544,10.587,.142,COPPER),
                           (11.036,11.094,.137,SHADE),(11.089,11.161,.158,TRIM)]:
            box(x-w,x+w,30.51-w,30.51+w,a,b,.005,role)
        if i<3:
            rod((x+.094,30.51,10.786),(x+1.013,30.51,10.786),.032,SHADE,10)
            box(x-.048,x+1.048,30.455,30.565,11.262,11.305,.004,COPPER)

    for i in range(5):
        z=31.866+i*1.026
        box(85.765,86.094,z-.146,z+.146,10.479,10.578,.008,TRIM)
        box(85.784,86.075,z-.127,z+.127,10.569,10.621,.005,COPPER)
        box(85.761,86.099,z-.155,z+.155,11.107,11.217,.009,TRIM)
        if i<4:
            rod((85.93,z+.095,10.849),(85.93,z+.936,10.849),.027,SHADE)


def spout():
    # The spout is level but its socket meets a tilted wall. A deep tapered
    # surround beds the flange into the masonry on both sides of the rib.
    def socket(a,r):
        return 25.19+r*sin(a),13.22+r*cos(a)
    for i in range(16):
        a,b=i*pi/8+.007,(i+1)*pi/8-.007
        for r,R,d,D,role in [(.61,.925,92.179,93.45,WORN if i%4 else TRIM),
                             (.842,.907,92.132,92.256,BASALT)]:
            inset=.004 if role==BASALT else 0
            loft([[(x+.285*(h-13.22),z,h) for z,h in
                   [socket(a+inset,r),socket(b-inset,r),socket(b-inset,R),socket(a+inset,R)]]
                  for x in (d,D)],role,.006)
    for x,r,R,w,role in [(92.064,.629,.724,.661,SHADE),(91.995,.633,.674,.101,COPPER),
                         (91.918,.52,.598,.107,BASALT),(91.848,.405,.466,.121,SHADE),
                         (91.817,.369,.382,.061,BRASS),(89.793,.328,.357,.092,COPPER),
                         (89.213,.378,.373,.076,SHADE),(89.005,.367,.398,.064,COPPER),
                         (86.69,.343,.301,.099,SHADE)]:
        rod((x,25.19,13.22),(x+w,25.19,13.22),r,role,32,R)
    for i in range(12):
        z,h=socket(2*pi*i/12,.567)
        rod((91.946,z,h),(92.033,z,h),.045,BRASS,6)
    for z in (24.99,25.39):
        rod((89.119,z,12.929),(91.935,z,11.755),.067,SHADE,10)
        rod((89.171,z,12.944),(89.393,z,12.851),.076,COPPER,10)
        for x,h in ((89.117,12.946),(91.783,11.808)):
            rod((x,z-.121,h),(x,z+.121,h),.126,IRON,12)
            rod((x,z-.142,h),(x,z+.142,h),.072,BRASS,8)


def old_aisle():
    # The aisle runs along survey north. The joints and wear turn with it,
    # perpendicular to the visitor's new floor. Retain the original compass.
    # Terminate the low border at the opening to the north gallery.
    for h,end,n in ((11.941,31.811,11),(17.919,35.677,14)):
        for a,b in courses(19.663,end,n):
            box(69.579,69.642,a,b,h-.129,h+.129,.006,BASALT)
            for q in (h-.101,h+.101):
                box(69.633,69.653,a+.014,b-.014,q-.018,q+.018,.003,COPPER)
            box(69.635,69.657,a+.038,b-.038,h-.059,h+.059,.004,TRIM)
    for a,b in [(19.588,24.952),(30.761,33.025)]:
        for h,H in ((13.156,13.792),(13.807,14.837),(14.862,15.703),(15.717,16.553)):
            for z,Z in courses(a,b,5 if a<21 else 2,.022):
                box(69.576,69.624,z,Z,h,H,.007,WORN)
    for i in range(32):
        a,b=i*pi/16+.002,(i+1)*pi/16-.002
        for r,R,x,X,role in [(2.465,2.737,69.562,69.699,TRIM if i%4==0 else STONE),
                             (2.631,2.701,69.684,69.715,SHADE)]:
            inset=.001 if role==SHADE else 0
            loft([[(u,27.86+t*sin(q),14.93+t*cos(q)) for q,t in
                   [(a+inset,r),(b-inset,r),(b-inset,R),(a+inset,R)]]
                  for u in (x,X)],role,.004)
        if i%4==0:
            m=(a+b)*.5
            z,h=27.86+2.559*sin(m),14.93+2.559*cos(m)
            rod((69.681,z,h),(69.721,z,h),.053,BRASS,8)
    for a,b in courses(20.015,31.835,10):
        box(69.571,69.712,a,b,9.199,9.298,.008,TRIM)
        box(69.582,69.723,a+.006,b-.006,9.558,9.617,.007,COPPER)


def flight():
    pitch=5.18/18
    for i in range(18):
        z=27.976+i*pitch
        y=7.5+(i+1)/6
        # A half-stone stagger and a recessed bed under each rounded lip.
        joints=[79.299]+[79.299+.985*(j+(.5 if i%2 else 1)) for j in range(4 if i%2 else 3)]+[83.23]
        for a,b in zip(joints,joints[1:]):
            box(a+.005,b-.005,z-.019,z+.028,y-.165,y-.056,.005,BASALT)
            box(a+.006,b-.006,z-.031,z+.018,y-.093,y-.053,.004,STONE)
            box(a+.004,b-.004,z-.04,z+pitch-.046,y-.064,y+.005,.009,WORN)
        for x in (79.263,83.266):
            box(x-.04,x+.04,z-.042,z+pitch-.047,y-.152,y+.007,.006,TRIM)
            box(x-.013,x+.013,z-.045,z+.228,y-.009,y+.011,.003,BRASS)
        for x in (79.217,83.312):
            box(x-.026,x+.026,z-.009,z+.27,y-.315,y-.093,.006,BASALT)
    for j,z in enumerate((28.10,29.245,30.393,31.555,32.69)):
        y=7.667+j*2/3
        for h,r,role in [(.128,.083,SHADE),(.211,.064,COPPER),(.858,.069,COPPER),(.954,.077,SHADE)]:
            rod((79.415,z,y+h-.035),(79.415,z,y+h+.035),r,role,10)
        rod((79.415,z,y+.909),(79.415,z,y+1.035),.049,IRON,10)
        if j<4:
            rod((79.415,z+.032,y+.26),(79.415,z+1.11,y+.887),.021,COPPER,10)
    for a,b in courses(0,1,5,.002):
        for x in (79.192,83.34):
            def cheek(t,d):
                return 28.013+5.154*t,7.45+3*t+d
            loft([[(u,*cheek(t,d)) for t,d in [(a,-.186),(b,-.186),(b,.035),(a,.035)]]
                  for u in (x-.056,x+.056)],STONE,.009)
            rod((x,*cheek(a,.047)),(x,*cheek(b,.047)),.023,COPPER)


def clerestory():
    # Slot openings skip two stones of the original 32-part shell. The
    # secondary, finer ribs are on a different pitch and pass in front.
    def panel(a,b,z,Z,r,R,role):
        def pt(t,d,q):
            return 75.61+(17.76+d)*sin(t),q,14.62+(7.66+d)*cos(t)
        loft([[pt(t,d,q) for t,d in [(a,r),(b,r),(b,R),(a,R)]]
              for q in (z,Z)],role,.004)
    for i in range(8):
        z=20.106+1.976*i
        for j in (9,23):
            a,b=j*pi/32,(j+2)*pi/32
            for t in (a,b):
                panel(t-.009,t+.009,z-.123,z+1.07,-.164,.195,TRIM)
                panel(t-.003,t+.003,z-.095,z+1.042,-.191,-.151,COPPER)
            for q in (z,z+.947):
                for k in range(2):
                    start=a+k*pi/32
                    panel(start+.003,start+pi/32-.003,q-.065,q+.065,-.115,.245,WORN)
                    panel(start+.004,start+pi/32-.004,q-.021,q+.021,-.139,-.109,SHADE)



def nave():
    clerestory()
    # The old vault is a half ellipse, 36 stones from crown to invert. Trace the exposed
    # cut with a rolled bronze bead and a second, recessed limestone course.
    def point(a,r,z):
        return (75.61+(17.5+r)*sin(a),z,14.62+(7.305+r)*cos(a))
    for i in range(30):
        a=i*pi/36+.0007
        b=(i+1)*pi/36-.0007
        for r,R,d,D,role in [(-.068,.148,19.342,19.47,TRIM if i%4==0 else STONE),
                              (-.074,-.018,19.321,19.381,COPPER),(.18,.346,19.376,19.452,BASALT)]:
            # Set the metal back from each mortar joint, including the two end faces.
            inset=.0018 if role==COPPER else 0
            l,h=a+inset,b-inset
            loft([[point(u,t,z) for u,t in [(l,r),(h,r),(h,R),(l,R)]]
                  for z in (d,D)],role,.005)
        if i%3==1:
            x,z,h=point((a+b)*.5,.071,19.345)
            rod((x,z,h),(x,19.306,h),.052,BRASS,8)
    # Continue the stone ribs across the lateral light slots. Their inner bead is
    # picked out by the skylight, with brass keys at the springing and quarter points.
    for j,center in enumerate((19.62,24.03,28.44,32.85)):
        for i in range(30 if j<2 else 27):
            a,b=i*pi/36+.0011,(i+1)*pi/36-.0011
            key=i in (4,12,17,23,28)
            width=.163 if key else .125
            for r,R,w,role,offset in [(-.097,.092,width,TRIM if key else WORN,0),
                                        (-.133,-.088,.049,BRASS if key else SHADE,.0017)]:
                loft([[point(u,t,z) for u,t in ((a+offset,r),(b-offset,r),(b-offset,R),(a+offset,R))]
                      for z in (center-w,center+w)],role,.004)
    # A framed fascia ties the stair landing to the gallery. All the joints
    # fall behind a stone upright or the open end of a run.
    balustrade(69.18,78.84,8,33.18,11.395,10.5)
    for a,b in courses(68.94,79.11,8):
        box(a,b,33.119,33.231,9.877,10.398,.007,BASALT)
        box(a+.012,b-.012,33.094,33.193,10.287,10.454,.008,STONE)
        box(a+.023,b-.023,33.088,33.148,10.242,10.271,.004,COPPER)
        box(a+.016,b-.016,33.099,33.178,9.823,9.936,.006,TRIM)
        x=(a+b)*.5
        box(x-.069,x+.069,33.078,33.158,9.893,10.174,.007,SHADE)
        rod((x,33.089,10.103),(x,33.049,10.103),.04,BRASS,8)

    flight()
    landing()
    spout()
    old_aisle()
    # Ring and indexing studs sit just behind the flared discharge nozzle.
    for x,r in [(86.62,.285),(87.154,.276),(88.935,.289)]:
        rod((x-.038,25.19,13.22),(x+.038,25.19,13.22),r,SHADE,32)
        rod((x-.014,25.19,13.22),(x+.014,25.19,13.22),r+.009,BRASS,32)
    for i in range(10):
        a=2*pi*i/10
        z,h=25.19+.297*sin(a),13.22+.297*cos(a)
        rod((86.247,z,h),(86.206,z,h),.018,BRASS,8)


def soffits():
    # Roof viewing bays. Keep the existing bracket sockets clear.
    for west in (True,False):
        def frame(a,b,d,D,y,Y,role):
            if west:
                box(d,D,a,b,y,Y,.003,role)
            else:
                box(a,b,-D,-d,y,Y,.003,role)
        a,b,depth,h,n=(29.18,32.82,12.61,19.35,5) if west else (5.45,10.52,-27.33,19.42,7)
        for x,X in courses(a-.283,b+.283,n):
            if x<a or X>b:
                continue
            u,v=depth-1.338,depth-.183
            for l,r in ((x+.064,x+.103),(X-.103,X-.064)):
                frame(l,r,u,v,h-.205,h-.147,SHADE)
            for q in (u+.034,v-.034):
                frame(x+.097,X-.098,q-.018,q+.018,h-.201,h-.153,COPPER)
            frame(x+.124,X-.124,u+.079,v-.079,h-.184,h-.155,STONE)
            m=(x+X)/2
            frame(m-.055,m+.055,u+.511,u+.632,h-.204,h-.177,BRASS)
    for a,b in courses(-4.237,7.65,10):
        for q in (44.547,46.789):
            box(a+.128,b-.128,q-.026,q+.026,15.679,15.721,.005,COPPER)
        x=(a+b)/2
        box(x-.049,x+.049,44.563,46.786,15.685,15.728,.005,BASALT)
        box(x-.082,x+.082,45.579,45.761,15.654,15.703,.005,BRASS)


def verify_clearance(name,obj):
    # Survey coordinates after the exported mesh has been read back.
    points=[obj.matrix_world@v.co for v in obj.data.vertices]
    if name=='UpperCanal':
        for x,z,y in points:
            if 74<x<77.2 and 9.91<z<13.68:
                assert y<=7.66, ('Coping on the crossing',x,z,y)
            if 6.6<z<9.91:
                assert y<=7.5001, ('Aqueduct walk',x,z,y)
    elif name=='NaveReturn':
        # Test triangle extents so a single wide stone cannot span the portal
        # even if all three vertices sit outside it.
        for face in obj.data.polygons:
            vertices=[points[i] for i in face.vertices]
            if min(v.x for v in vertices)>69.82:
                continue
            # The original gallery rail enters the south jamb at north
            # 33.345 m. Above the handrail check the full opening.
            jamb=33.39 if max(v.z for v in vertices)<11.45 else 32.51
            assert (max(v.y for v in vertices)<jamb or min(v.y for v in vertices)>35.23 or
                    max(v.z for v in vertices)<10.5 or min(v.z for v in vertices)>12.65), (
                        'Aisle trim across north door',face.index)
        for i in range(18):
            z=27.976+i*5.18/18
            h=7.5+(i+1)/6
            assert any(80<x<82.6 and z+.18<q<z+.26 and abs(y-h)<.006
                       for x,q,y in points), ('Missing tread',i+1)


if __name__=='__main__':
    parts=[('CourtBearing',bearing),('UpperCanal',canal),('NaveReturn',nave),('TowerInlay',soffits)]
    if 'waterway' in sys.argv[sys.argv.index('--')+2:]:
        parts=parts[1:3]
    for name,build in parts:
        if sys.argv[-1]=='check':
            bpy.ops.import_scene.fbx(filepath=str(out/(name+'.fbx')))
            obj=bpy.context.selected_objects[0]
            kit.audit(obj,())
            verify_clearance(name,obj)
        else:
            if name=='UpperCanal':
                # Keep both UV sequences reproducible on a partial rebuild.
                kit.rng.seed(701)
            build()
            export(name)
