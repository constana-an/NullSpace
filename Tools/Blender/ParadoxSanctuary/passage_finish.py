"""Blender -b --factory-startup -P passage_finish.py -- LOOKDEV_FOLDER [check].
Additional render surfaces in the original west, north, elevation survey frame.
"""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).resolve().parent))
from north_gallery import (box, rod, loft, export, kit, bpy, out, turned, sin, RISER,
                           TRIM, STONE, WORN, BASALT, IRON, BRASS, COPPER, SHADE, GLASS)
from tower_crown import courses


def step(a,b,front,sign,run,top,count,entry=False):
    # Recess the joints under the lip. The tread itself stays at its original height.
    def block(l,r,s,t,y,Y,bevel,role):
        u,v=sorted((front+sign*s,front+sign*t))
        box(l,r,u,v,top+y,top+Y,bevel,role)
    if entry:
        for l,r in courses(a,b,count,.008):
            block(l,r,-.015,.019,-.165,-.064,.004,STONE)
            block(l-.001,r+.001,-.031,.022,-.07,0,.006,TRIM)
    else:
        # Break joints through the whole going. The cap clears the original flat
        # by 4 mm. The outer arris still meets the surveyed height at the lip.
        course=round((top+4.5)*23/4)
        cuts=[a]+[a+(b-a)*j/count+.083*sin(course*1.71+j) for j in range(1,count)]+[b]
        for j,(l,r) in enumerate(zip(cuts,cuts[1:])):
            block(l+.004,r-.004,-.015,.019,-.171,-.068,.004,RISER)
            block(l+.003,r-.003,-.032,run-.017,-.075,.004,.004,
                  STONE if (course+j*2)%5==0 else WORN)
            # A narrow drip below the nose, in shade on the way up.
            block(l+.006,r-.006,-.019,-.011,-.084,-.073,.002,BASALT)
    for x in (a+.07,b-.07):
        if entry:
            block(x-.052,x+.052,-.019,run-.019,-.043,.004,.003,BASALT)
            block(x-.012,x+.012,-.023,run-.024,-.004,.007,.002,BRASS)
        else:
            block(x-.052,x+.052,-.035,run-.021,-.017,.008,.003,SHADE)
            block(x-.011,x+.011,-.038,run-.026,-.003,.011,.002,BRASS)
            block(x-.010,x+.010,-.0365,-.029,-.073,.006,.0015,BRASS)
            for d in (-.032,.032):
                turned(x+d,front+sign*.027,[(top+.006,.009),(top+.011,.008)],COPPER,8)


def switchback():
    # 23 risers on each flight. The first two runs measure 6.4 m, the third 6.9 m.
    for k,(a,b,z,sign,length,rail,start,spacing) in enumerate([
        (52.72,54.78,-9.35,1,6.4,54.76,-9.26,1.242),
        (55.03,57.12,-2.96,-1,6.4,55.09,-3.03,1.24),
        (57.41,59.5,-9.36,1,6.9,57.5,-9.25,1.34)]):
        base=-4.5+k*4
        run=length/23
        for i in range(23):
            h=base+4*(i+1)/23
            step(a,b,z+sign*(.006+i*run),sign,run,h,2+i%2)
        # Cast shoes are centred under the six existing balusters, including the
        # first and last posts where the ironwork previously ended in mid-air.
        for i in range(6):
            p=start+sign*i*spacing
            j=int((p-z)*sign/run)
            foot=base+4*(j+1)/23
            turned(rail,p,[(foot-.012,.067),(foot+.024,.067),(foot+.051,.041),
                           (foot+.115,.036)],IRON,10)
            turned(rail,p,[(foot+.047,.043),(foot+.068,.043)],BRASS,10)
            y=base+.868+i*.76
            turned(rail,p,[(y-.114,.034),(y-.077,.05),(y-.045,.042),
                           (y+.018,.038)],COPPER,10)
        # Sloped stringers and cross ribs belong to the underside of the flight.
        def section(x,t,width,h,H):
            v=z+sign*t*length
            y=base+t*4
            return [(x-width,v,y+h),(x+width,v,y+h),(x+width,v,y+H),(x-width,v,y+H)]
        for j in range(6):
            t,T=j/6,(j+1)/6
            for x in (a+.137,b-.137):
                loft([section(x,s,.084,-.508,-.32) for s in (t+.0008,T-.0008)],BASALT,.006)
                loft([section(x,s,.031,-.519,-.498) for s in (t+.001,T-.001)],COPPER,.003)
            loft([section((a+b)*.5,s,(b-a)/2-.208,-.47,-.372) for s in (t+.021,t+.041)],STONE,.006)
        for x in (a+.28,b-.28):
            p=z+sign*(length+.176)
            box(x-.124,x+.124,p-.108,p+.108,base+3.972,base+4.004,.005,BASALT)
            box(x-.043,x+.043,p-.043,p+.043,base+3.996,base+4.008,.003,COPPER)


def entry():
    for i in range(9):
        step(-6.8,.45,-14.994+i/3,1,1/3,(i+1)/6,6+i%2,True)


def ceiling():
    # Dry limestone coffers and cross keys beneath the walkway above the first flight.
    for i,(a,b) in enumerate(courses(33,40.73,7,.014)):
        for l,r in courses(7.69,10.86,3,.018):
            box(l,r,a,b,15.748,15.826,.008,STONE)
            box(l+.061,r-.061,a+.077,b-.077,15.732,15.759,.006,BASALT)
            box(l+.102,r-.102,a+.119,b-.119,15.716,15.742,.006,TRIM)
        box(7.677,10.88,a-.02,a+.047,15.688,15.783,.006,SHADE)
        box(7.66,7.74,a+.024,b+.018,15.664,15.815,.007,COPPER)
        if i%2==0:
            box(9.18,9.37,a-.033,a+.058,15.651,15.708,.007,BRASS)


    # At the door the line of sight continues *across* the return walkway.
    # Stop at the joint of the existing TowerFlight coffers, not the roof line.
    from tower_crown import coffers
    coffers(-.732,10.951,29.12,32.97,15.8,11,4)
    for l,r in courses(-.732,10.951,11):
        box(l,r,32.895,32.989,15.668,15.75,.006,SHADE)
        box(l+.028,r-.028,32.916,32.979,15.656,15.682,.004,COPPER)
    for a,b in courses(33.02,39.43,6):
        for x in (-3.839,-2.52,-1.21):
            def rib(v):
                h=13.5+3*(39.47-v)/6.49
                return [(x+u,v,h+k) for u,k in [(-.049,-.493),(.049,-.493),(.049,-.294),(-.049,-.294)]]
            loft([rib(a),rib(b)],BASALT,.006)


def lanterns():
    # Caps and uprights stay in place. Seat the glass just inside the four rails.
    for x,z,h in [(x,-9.72,-2.65) for x in (20.85,24.56,27.72)]+[
            (67.68,32.19,12.18),(67.68,35.2,12.18),(52.9,-.83,.28),
            (57.18,-10.95,4.31),(52.91,-5.27,-.37),(56.43,-10.91,5.45),(59.42,-5.70,8.81)]:
        box(x-.144,x+.144,z-.14,z+.14,h-.167,h+.172,.005,GLASS)
        for d in (h-.127,h+.121):
            box(x-.151,x+.151,z-.146,z+.146,d,d+.011,.002,COPPER)
        for d in (-1,1):
            u=x+d*.145
            box(u-.006,u+.006,z-.008,z+.008,h-.151,h+.161,.002,BRASS)
            v=z+d*.14
            box(x-.007,x+.007,v-.006,v+.006,h-.152,h+.162,.002,BRASS)
        if x<30:
            box(x-.151,x+.151,z-.238,z-.2,h-.335,h+.084,.007,SHADE)
            box(x-.083,x+.083,z-.227,z+.046,h-.277,h-.201,.006,COPPER)
            rod((x,z-.211,h-.31),(x,z+.019,h-.235),.028,BRASS,10)


if __name__=='__main__':
    for name,build in [('ServiceFlights',switchback),('StreetArrival',entry),
                       ('TowerUndercroft',ceiling),('PassageLanterns',lanterns)]:
        if sys.argv[-1]=='check':
            bpy.ops.import_scene.fbx(filepath=str(out/(name+'.fbx')))
            kit.audit(bpy.context.selected_objects[0],())
        else:
            build()
            export(name)
