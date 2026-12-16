"""Blender -b --factory-startup -P cistern_detail.py -- LOOKDEV_FOLDER [check].
Additive masonry and fittings at the measured V10.3 datums, metres west/north/up.
The original animated rill, pool, inlet and baked stonework remain in place.
"""
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
from north_gallery import box, rod, loft, turned, export, kit, bpy, out, sin, cos, pi
from tower_crown import courses

STONE, HONE, DARK, IRON, GOLD, WARM, LENS, PATINA, BLUE, SLATE, COPPER = range(11)
FLOOR, WATER = -4.5, -5.09


def ring(p,axis,r,R,width,role,n=32):
    # Closed annulus with a small rolled edge. Retains a true opening on outlets and wheels.
    i,j=(axis+1)%3,(axis+2)%3
    w=width/2
    b=min(.008,.24*width,.24*(R-r))
    profile=[(-w,r),(-w,R-b),(-w+b,R),(w-b,R),(w,R-b),(w,r)]
    def vertex(a,t,q):
        v=list(p)
        v[axis]+=t
        v[i]+=q*cos(a)
        v[j]+=q*sin(a)
        return kit.mesh.verts.new(v)
    loops=[[vertex(k*2*pi/n,t,q) for t,q in profile] for k in range(n)]
    for k,row in enumerate(loops):
        last=loops[k-1]
        for u in range(len(row)):
            kit.mesh.faces.new([last[u-1],last[u],row[u],row[u-1]])
    kit.finish([v for row in loops for v in row],0,role)


def bolts(p,axis,r,start,end,size,n=8,phase=0):
    def tip(a,t):
        q=list(p)
        q[axis]+=t
        q[(axis+1)%3]+=r*cos(a)
        q[(axis+2)%3]+=r*sin(a)
        return q
    for k in range(n):
        a=(k+phase)*2*pi/n
        rod(tip(a,start),tip(a,end),size,GOLD,6,size*.88)


def voussoirs(x,X,z,h,r,R,role,n=19,rz=1):
    for a,b in courses(0,pi,n,.014 if role in (GOLD,COPPER) else .006):
        loft([[(u,z+q*cos(t),h+q*rz*sin(t)) for q,t in ((r,a),(R,a),(R,b),(r,b))]
              for u in (x,X)],role,.003)


def hatch(x,z):
    # A bedded manway with an enamelled double rim, radial stiffeners and two recessed pulls.
    h=FLOOR
    turned(x,z,[(h-.034,.879),(h+.004,.879),(h+.01,.854)],SLATE,48)
    ring((x,z,h+.011),2,.719,.815,.023,COPPER,48)
    ring((x,z,h+.016),2,.69,.722,.019,GOLD,48)
    turned(x,z,[(h-.019,.678),(h+.016,.664)],PATINA,48)
    ring((x,z,h+.018),2,.493,.52,.016,IRON,40)
    ring((x,z,h+.022),2,.196,.221,.021,COPPER,32)
    bolts((x,z,h),2,.762,.018,.034,.024,16,.5)
    for i in range(12):
        a=i*pi/6
        rod((x+.218*cos(a),z+.218*sin(a),h+.017),
            (x+.49*cos(a),z+.49*sin(a),h+.017),.017,COPPER,6)
    turned(x,z,[(h+.011,.132),(h+.029,.132),(h+.032,.115)],IRON,8)
    bolts((x,z,h),2,.082,.028,.038,.014,4)
    for sign in (-1,1):
        q=z+sign*.593
        box(x-.14,x+.14,q-.039,q+.039,h+.013,h+.022,.003,IRON)
        rod((x-.11,q,h+.023),(x+.11,q,h+.023),.012,GOLD)


def inspection_feed():
    x,z,h=21.9,1.38,-3.687
    # Keep the existing bent feed visible between the gland and the socket.
    for y,r,R,w,role in [(-4.469,.202,.336,.062,IRON),(-4.42,.174,.252,.046,COPPER),
                           (-4.354,.169,.211,.092,BLUE),(-4.289,.169,.199,.038,GOLD),
                           (-4.103,.171,.209,.056,COPPER),(-4.058,.169,.194,.019,GOLD)]:
        ring((x,z,y),2,r,R,w,role)
    bolts((x,z,-4.447),2,.288,.004,.038,.025)
    for u,r,R,w,role in [(22.29,.165,.203,.042,GOLD),(22.377,.164,.223,.07,PATINA),
                         (22.449,.17,.321,.079,IRON),(22.494,.185,.299,.027,COPPER),
                         (22.553,.195,.318,.049,PATINA),(22.609,.262,.384,.053,COPPER)]:
        ring((u,z,h),0,r,R,w,role)
    bolts((22.45,z,h),0,.266,.126,-.069,.028,10)
    # Gasket and cast seats on the rounded back of the overflow arch.
    voussoirs(22.558,22.653,1.39,-4.032,.793,.902,PATINA,15,1.19)
    voussoirs(22.542,22.595,1.39,-4.032,.808,.831,GOLD,15,1.19)
    for q in (.522,2.258):
        box(22.477,22.819,q-.141,q+.141,-4.511,-4.288,.016,SLATE)
        box(22.499,22.704,q-.097,q+.097,-4.305,-4.012,.01,PATINA)
        box(22.475,22.706,q-.109,q+.109,-4.177,-4.132,.005,GOLD)
        rod((22.464,q,-4.067),(22.549,q,-4.067),.043,COPPER)
    for i in range(7):
        a=(i+1)*pi/8
        q,y=1.39+.863*cos(a),-4.032+1.19*.863*sin(a)
        rod((22.535,q,y),(22.585,q,y),.028,GOLD,6)
    # Two saddle brackets brace the socket against the side piers.
    for sign in (-1,1):
        a=(22.351,z+sign*.208,h-.164)
        b=(22.566,z+sign*.853,-4.256)
        rod(a,b,.046,IRON,10)
        rod((22.39,z+sign*.377,-3.954),(22.572,z+sign*.377,-4.494),.034,COPPER)
    for c in (.983,1.777):
        turned(22.572,c,[(-4.509,.102),(-4.464,.112),(-4.434,.076)],COPPER,8)


def overflow():
    # The channel stays open above both steps of the ribbon of water.
    voussoirs(23.693,23.783,1.39,-4.022,.83,.895,COPPER,17,1.21)
    voussoirs(23.707,23.762,1.39,-4.022,1.031,1.107,DARK,17,1.21)
    for q in (.455,2.325):
        for l,h,w,role in [(-4.51,-4.333,.194,SLATE),(-4.348,-4.265,.173,HONE),
                           (-4.277,-4.068,.143,STONE),(-4.082,-3.991,.184,COPPER)]:
            box(23.58,23.864,q-w,q+w,l,h,.009,role)
    box(23.199,23.251,.93,1.855,-3.749,-3.68,.006,IRON)
    box(23.239,23.273,.962,1.817,-3.731,-3.708,.004,GOLD)
    for i in range(7):
        q=1.001+i*.132
        rod((23.203,q,-4.377),(23.203,q,-3.718),.024,PATINA,8)
        turned(23.203,q,[(-4.405,.038),(-4.328,.038),(-4.31,.025)],COPPER,8)
    for sign in (-1,1):
        q=1.38+sign*.357
        for a,b,y in [(23.292,23.961,-4.294),(23.97,24.111,-4.355),(24.119,24.846,-4.438)]:
            box(a,b,q-.079,q+.079,-4.513,y,.009,SLATE)
            box(a+.009,b-.009,q-.031,q+.031,y-.008,y+.011,.004,COPPER)
        q=1.354+sign*.234
        box(24.82,26.31,q-.037,q+.037,-4.512,-4.467,.007,COPPER)
        for x in (24.903,25.57,26.238):
            turned(x,q,[(-4.477,.021),(-4.457,.019)],GOLD,6)
    # Valve collar, mounting shoe, thin rim and hand grip.
    x,z=25.93,2.35
    # Existing valve stem tapers from 103 to 93 mm. Seat every ring directly
    # on its gland instead of sizing them from the 220 mm mounting foot.
    turned(x,z,[(-4.402,.172),(-4.314,.156),(-4.286,.134),(-4.189,.13),
                (-4.146,.11),(-3.97,.108),(-3.944,.147),(-3.799,.149),
                (-3.768,.116),(-3.566,.115),(-3.517,.166),(-3.401,.155)],IRON,24)
    for y,r,R,w,role in [(-4.462,.193,.318,.114,SLATE),(-4.385,.144,.245,.057,GOLD),
                         (-4.212,.114,.151,.045,COPPER),(-3.881,.129,.184,.082,PATINA),
                         (-3.825,.136,.172,.022,GOLD),(-3.423,.131,.187,.051,PATINA)]:
        ring((x,z,y),2,r,R,w,role)
    bolts((x,z,-4.463),2,.284,.046,.078,.024)
    rod((x,2.112,-3.49),(x,2.349,-3.49),.084,PATINA,16)
    ring((x,2.123,-3.49),1,.193,.234,.043,COPPER,32)
    ring((x,2.104,-3.49),1,.213,.222,.022,GOLD,32)
    rod((x,2.077,-3.49),(x,2.16,-3.49),.057,GOLD,8)
    rod((x+.203,2.125,-3.49),(x+.203,1.982,-3.49),.025,IRON)
    rod((x+.203,1.972,-3.49),(x+.203,2.012,-3.49),.036,GOLD)


def post(x,z):
    for a,b,w,role in [(-4.514,-4.435,.173,SLATE),(-4.447,-4.38,.149,HONE),
                       (-4.392,-4.325,.126,PATINA),(-4.122,-4.085,.119,COPPER),
                       (-3.849,-3.792,.131,COPPER),(-3.801,-3.689,.15,IRON)]:
        box(x-w,x+w,z-w,z+w,a,b,.007,role)
    turned(x,z,[(-3.704,.152),(-3.678,.158),(-3.659,.158),(-3.622,.112)],COPPER,4)
    turned(x,z,[(-3.633,.09),(-3.61,.09),(-3.597,.073)],PATINA,8)


def portal():
    z,h=-3.43,-2.86
    # The old square reveal left sky between the two arches. Return the curved
    # soffit into the lintel as a continuous stone backing for both archivolts.
    loops=[]
    for i in range(25):
        a=i*pi/24
        outer=1.058/max(abs(cos(a)),sin(a))
        loops.append([(u,z+r*cos(a),h+r*sin(a)) for u,r in
                      ((28.751,.798),(29.438,.798),(29.438,outer),
                       (29.047,outer),(29.047,.916),(28.751,.916))])
    loft(loops,DARK)
    # Keep the spandrel behind the facade. Only radial stones project beyond the wall.
    voussoirs(28.69,29.08,z,h+.009,1.052,1.155,STONE,21)
    for a,b,r,R,role in [(28.642,28.768,.767,.813,GOLD),(28.66,28.81,.875,1.02,STONE),
                         (28.623,28.76,1.012,1.073,SLATE),(28.61,28.659,1.025,1.049,COPPER),
                         (29.394,29.512,.795,.902,COPPER)]:
        voussoirs(a,b,z,h,r,R,role,17)
    loft([[(x,z+s*w,y) for s,w,y in ((-1,.075,-2.051),(1,.075,-2.051),
          (1,.135,-1.689),(-1,.135,-1.689))] for x in (28.565,28.775)],HONE,.012)
    rod((28.551,z,-1.875),(28.608,z,-1.875),.082,PATINA,8)
    rod((28.534,z,-1.875),(28.556,z,-1.875),.049,GOLD,8)
    for sign in (-1,1):
        q=z+sign*.936
        for a,b,w,x,role in [(-4.51,-4.344,.185,28.54,SLATE),(-4.358,-4.274,.171,28.568,HONE),
                           (-4.286,-4.212,.156,28.595,COPPER),(-4.227,-3.277,.137,28.652,STONE),
                           (-3.291,-3.215,.155,28.597,PATINA),(-2.803,-2.742,.185,28.57,HONE),
                           (-2.763,-2.715,.163,28.598,GOLD)]:
            box(x,28.822 if role==GOLD else 28.83,q-w,q+w,a,b,.008,role)
        for t in (-.094,.094):
            rod((28.657,q+t,-4.254),(28.657,q+t,-3.27),.016,COPPER)
        q=z+sign*.99
        box(28.577,28.637,q-.063,q+.063,-3.124,-2.849,.005,LENS)
        for t in (-.073,.073):
            rod((28.57,q+t,-3.154),(28.57,q+t,-2.829),.014,IRON)
        for y in (-3.16,-3.074,-2.918,-2.816):
            w=.025 if abs(y+2.99)>.14 else .008
            box(28.547,28.69,q-.093,q+.093,y-w,y+w,.004,COPPER)
        q=z+sign*.91
        box(29.395,29.509,q-.119,q+.119,-4.492,-2.836,.012,SLATE)
        for y in (-4.358,-2.899):
            box(29.384,29.54,q-.147,q+.147,y-.042,y+.042,.006,COPPER)


def floor_band(x,X,z,n):
    for a,b in courses(x,X,n,.012):
        box(a,b,z-.123,z+.123,FLOOR-.024,FLOOR+.009,.005,SLATE)
        box(a+.016,b-.016,z-.059,z+.059,FLOOR+.004,FLOOR+.014,.002,BLUE)
        for q in (z-.079,z+.079):
            box(a+.008,b-.008,q-.009,q+.009,FLOOR+.002,FLOOR+.016,.002,COPPER)
        for u in (a+.055,b-.055):
            turned(u,z,[(FLOOR+.01,.021),(FLOOR+.019,.019)],GOLD,6)


def service_light(x,z):
    # The lamp spigot penetrates the existing post cap by 24 mm.
    turned(x,z,[(-3.621,.068),(-3.485,.051),(-3.439,.119),(-3.408,.136)],IRON)
    turned(x,z,[(-3.42,.143),(-3.389,.148),(-3.364,.116)],COPPER)
    turned(x,z,[(-3.377,.104),(-3.123,.107)],WARM,8)
    for i in range(6):
        t=pi*i/3
        u,q=x+.111*cos(t),z+.111*sin(t)
        rod((u,q,-3.38),(u,q,-3.11),.012,IRON)
    for h in (-3.331,-3.172):
        ring((x,z,h),2,.101,.115,.011,COPPER,16)
    turned(x,z,[(-3.136,.112),(-3.11,.156),(-3.076,.156),(-2.997,.061),
                (-2.953,.051),(-2.942,.042)],PATINA)
    ring((x,z,-3.096),2,.132,.163,.02,GOLD,16)


def foundation(x,X,z,Z,y,Y):
    # One closed core rather than stacks of coincident internal faces. Set the
    # UV extent independently so even the 23 m footing stays in its slate band.
    count=len(kit.points)
    box(0,1,0,1,0,1,0,SLATE)
    kit.points[count:]=[(x+a*(X-x),z+b*(Z-z),y+c*(Y-y)) for a,b,c in kit.points[count:]]


def pier_return():
    # Seen in profile from the old court and in reverse through the inspection rails.
    foundation(23.671,24.78,6.214,14.182,-13.36,-5.903)
    foundation(19.072,24.43,11.542,17.196,-10.78,-10.332)
    # Masonry behind the back pier closes the view below the deck.
    foundation(23.69,24.74,13.842,16.517,-10.56,-1.992)
    for j,(a,b) in enumerate(courses(-9.64,1.978,18,.018)):
        for u,v in courses(6.779,13.647,4+j%2,.018):
            box(23.536+(j%3)*.008,23.836,u,v,a,b,.017,DARK if j%4 else STONE)
    for h in (-6.013,-1.733,1.834):
        for a,b in courses(6.068,14.299,4,.012):
            box(23.399,23.754,a,b,h-.105,h+.105,.017,STONE)
    for z in (7.132,10.185,13.284):
        for j,(a,b) in enumerate(courses(-10.384,1.906,13,.019)):
            box(23.267,23.707,z-.229,z+.229,a,b,.014,DARK if j%3 else STONE)
        for h in (-6.23,-1.963,1.604):
            box(23.173,23.681,z-.306,z+.306,h-.126,h+.126,.016,HONE)
    for z in (8.656,11.731):
        voussoirs(23.335,23.661,z,-3.82,1.018,1.268,STONE,15,1.26)
        for sign in (-1,1):
            q=z+sign*1.146
            box(23.323,23.609,q-.129,q+.129,-5.925,-3.796,.018,STONE)
        for j in range(-4,5):
            q=z+.213*j
            rod((23.458,q,-5.957),(23.458,q,-3.803+1.26*(1.059-(q-z)**2)**.5),.042,IRON)
        for h in (-5.556,-3.835):
            box(23.399,23.507,z-1.072,z+1.072,h-.059,h+.059,.009,PATINA)


def tailrace():
    # The lower court ends at 19 m. The near bay must stop short of its paving.
    # Recess the court bay beyond the back pier to keep the side view open.
    for left,right,offset in ((19.063,24.225,4.67),(24.225,32.42,0.)):
        foundation(left,right,offset+11.54,offset+12.53,-13.46,-1.91)
        x=(left+right)/2
        for a,b in courses(left,right,5,.019):
            box(a,b,offset+10.817,offset+12.606,-2.105,-1.868,.021,DARK)
            box(a+.012,b-.012,offset+10.671,offset+12.678,-1.886,-1.686,.024,STONE)
        for a,b in ((left+.006,x-2.057),(x+2.057,right-.006)):
            for i,(y,Y) in enumerate(courses(-10.512,-2.06,14,.018)):
                box(a,b,offset+10.946+(i%2)*.034,offset+11.737,y,Y,.017,DARK if i%3 else STONE)
        # A deep return around the arched discharge, with bars set behind the lip.
        for a,b in courses(0,pi,19,.009):
            loft([[(x+r*cos(t),z,-4.62+r*sin(t)) for r,t in
                  ((1.725,a),(2.196,a),(2.196,b),(1.725,b))]
                  for z in (offset+10.768,offset+11.629)],STONE,.014)
        for i in range(-5,6):
            u=x+.291*i
            rod((u,offset+11.329,-7.164),(u,offset+11.329,-4.603),.047,IRON)
            rod((u,offset+11.329,-4.625),(u,offset+11.329,-4.59+(1.74**2-(u-x)**2)**.5),.044,IRON)
        for y in (-4.621,-6.575):
            box(x-1.811,x+1.811,offset+11.198,offset+11.399,y-.071,y+.071,.014,PATINA)
        for sign in (-1,1):
            u=x+sign*1.954
            for a,b in courses(-7.14,-4.588,4,.018):
                box(u-.236,u+.236,offset+10.742,offset+11.578,a,b,.011,STONE)
            box(u-.33,u+.33,offset+10.638,offset+11.582,-4.714,-4.532,.016,HONE)
        for a,b in courses(x-2.46,x+2.46,3,.014):
            box(a,b,offset+10.489,offset+11.664,-7.421,-7.083,.025,SLATE)
    for x in (24.225,31.675):
        foundation(x-.52,x+.52,5.975,6.951,-12.26,-3.813)
        for a,b in courses(-12.22,-5.817,4,.019):
            box(x-.652,x+.652,5.756,7.044,a,b,.019,SLATE)
        for a,b in courses(-6.69,-3.753,5,.017):
            box(x-.57,x+.57,5.858,6.077,a,b,.013,DARK)
        for h in (-6.674,-5.88,-3.857):
            box(x-.71,x+.71,5.675,7.153,h-.093,h+.093,.018,STONE)
    # Deep apron between bridge piers. Break up the bottom and the exposed flank.
    # Close the daylight path under the existing court slabs. The visible
    # face sits below the parapet and never projects onto the walking surface.
    foundation(19.012,19.173,2.712,16.949,-10.72,-4.626)
    foundation(19.028,24.125,6.141,6.722,-10.456,-4.562)
    for a,b in courses(19.079,24.186,4,.014):
        box(a,b,5.934,6.796,-4.789,-4.51,.017,DARK)
    for i,(y,Y) in enumerate(courses(-10.391,-4.76,10,.019)):
        for a,b in courses(19.099,24.162,3+i%2,.015):
            box(a,b,6.018,6.318,y,Y,.013,DARK if i%3 else STONE)
    foundation(19.04,32.54,2.704,11.69,-10.68,-10.25)
    foundation(32.226,32.662,2.708,11.6,-10.63,-3.444)
    for a,b in courses(2.715,11.57,4,.009):
        for y,Y in courses(-10.62,-3.336,6,.012):
            box(31.84,32.516,a,b,y,Y,.012,DARK)


def glaze():
    # Read the measured top of each original paving island. No replacement of the
    # lightmapped receivers. The thin film stops inside each joint and uses no depth write.
    import bmesh
    path=Path(__file__).resolve().parent/'V10_3/Paradox_Sanctuary_V10_3.blend'
    with bpy.data.libraries.load(str(path),link=False) as (_,assets):
        assets.objects=['SM_PS_V9_Platform_Floor_And_Bearings','SM_PS_Cistern_Gallery_And_Central_Bay']
    stones=[]
    for obj in assets.objects:
        bpy.context.collection.objects.link(obj)
        bpy.context.view_layer.update()
        bm=bmesh.new()
        bm.from_mesh(obj.data)
        bm.transform(obj.matrix_world)
        for face in bm.faces:
            if len(face.verts)!=4 or any(abs(v.co.z-FLOOR)>.0001 for v in face.verts):
                continue
            x,X,z,Z=[op(v.co[j] for v in face.verts) for j in (0,1) for op in (min,max)]
            if not (.4<X-x<2.65 and .65<Z-z<1.27):
                continue
            if (x>19 and X<29 and z>-5.16) or (x>29 and X<52.6 and Z<=-6.38 and z>-14.0):
                stones.append((x,X,z,Z))
        bm.free()
        bpy.context.collection.objects.unlink(obj)
    assert len(stones)>106, len(stones)
    for x,X,z,Z in sorted(stones):
        box(x+.016,X-.016,z+.014,Z-.014,FLOOR-.014,FLOOR+.0028,0,STONE)



def inspection():
    hatch(23.822,-1.157)
    inspection_feed()
    overflow()
    for z in (-4.507,-2.292):
        floor_band(19.241,28.577,z,8)
    for i in range(7):
        post(19.08+i*9.70/6,2.61)
        post(19.1+i*9.68/6,-5.04)
    for z in (-4.53,-2.39,-1.14,.11,1.36):
        post(28.78,z)
    for y in (-4.421,-3.808):
        box(22.339,25.326,-5.167,-5.001,y-.044,y+.044,.007,IRON)
        box(22.356,25.309,-5.019,-4.992,y-.013,y+.013,.003,GOLD)
        for i in range(13):
            u=22.389+i*.239
            rod((u,-5.023,y),(u,-4.976,y),.025,COPPER,6)
    portal()
    service_light(23.93,2.61)
    service_light(22.32667,-5.04)
    tailrace()
    pier_return()


def coping(x,X,z,Z,axis,n,sign):
    # Stagger the vertical joints behind the overhanging nosing.
    a,b=(x,X) if axis==0 else (z,Z)
    c,d=(z,Z) if axis==0 else (x,X)
    edge=d if sign>0 else c
    def block(u,v,s,t,h,H,role,r):
        l,k=sorted((edge+sign*s,edge+sign*t))
        box(*((u,v,l,k) if axis==0 else (l,k,u,v)),h,H,r,role)
    for i,(u,v) in enumerate(courses(a,b,n)):
        block(u,v,c-d-.021,.079,-4.461,-4.331,HONE if i%4==0 else STONE,.012)
        block(u+.007,v-.007,-.056,-.012,-4.343,-4.325,COPPER,.003)
        block(u,v,-.034,.054,-4.51,-4.45,SLATE,.006)
        if i%3==1:
            for j in range(-2,3):
                t=.5*(u+v)+j*.047
                block(t-.007,t+.007,-.195 if j==0 else -.133,-.068,-4.352,-4.322,GOLD,.003)
    for u,v in courses(a,b,n+1):
        block(u,v,-.018,.023,-5.172,-4.506,DARK,.007)
        block(u+.008,v-.008,.014,.034,-5.034,-4.968,PATINA,.004)


def pier(x,z):
    for y,Y,w,role in [(-5.264,-4.978,.507,SLATE),(-4.995,-4.867,.482,STONE),
                       (-4.875,-4.813,.445,PATINA),(-4.828,-4.592,.405,DARK),
                       (-4.602,-4.554,.382,COPPER),(-4.565,-4.465,.36,HONE),
                       (-1.089,-1.039,.354,COPPER),(-1.057,-.917,.381,SLATE),
                       (-.844,-.756,.432,HONE),(-.77,-.717,.419,GOLD),(-.728,-.545,.463,STONE),
                       (-.56,-.48,.501,SLATE)]:
        box(x-w,x+w,z-w,z+w,y,Y,.009,role)
    turned(x,z,[(-.937,.36),(-.898,.383),(-.836,.429),(-.815,.429)],STONE,4)
    # Bundled corner fillets, interrupted at the column drums.
    for a,b in courses(-4.498,-1.063,4,.016):
        for i in (-1,1):
            for j in (-1,1):
                rod((x+i*.316,z+j*.323,a),(x+i*.316,z+j*.323,b),.042,SLATE)
        box(x-.35,x+.35,z-.352,z+.352,b-.015,b+.029,.006,DARK)
        # A honed drum between the four fillets. Keep the old core inside
        # the return, and a recessed bronze joint above the waterline.
        box(x-.347,x+.347,z-.348,z+.348,a+.017,b-.02,.009,STONE if a<-3.5 else DARK)
        if a<-4:
            box(x-.353,x+.353,z-.355,z+.355,b-.013,b+.006,.003,COPPER)


def rim():
    # Overlap both the wall and the subfloor. A continuous backing keeps the
    # head joints dark even at grazing angles from the opposite bank.
    foundation(29.475,52.522,.869,1.162,-4.786,-4.388)
    for i,(a,b) in enumerate(courses(29.5,52.512,18,.012)):
        box(a,b,.777,1.082,-4.582,-4.231,.012,DARK if i%4 else STONE)
        box(a+.003,b-.003,.751,1.051,-4.245,-4.183,.009,SLATE)
    coping(33.093,48.257,-6.702,-6.421,0,16,1)
    coping(33.093,48.257,-.319,-.056,0,16,-1)
    for a,b,s in ((32.87,33.13,1),(48.24,48.48,-1)):
        coping(a,b,-6.33,-.41,1,7,s)
    for x in (35.1,39.5,43.9,48.0):
        for z in (-3.86,-.93):
            pier(x,z)
    for z in (-4.698,-3.63):
        box(33.102,33.404,z-.051,z+.051,-5.156,-4.585,.011,IRON)
        for y in (-4.647,-4.878):
            rod((33.384,z,y),(33.437,z,y),.031,GOLD,6)
    box(33.101,33.426,-4.761,-3.567,-4.742,-4.622,.008,COPPER)
    for i in range(9):
        z=-4.6+i*.109
        rod((33.332,z,-5.122),(33.332,z,-4.704),.02,PATINA)


def vault(x):
    # Shallow segmental barrel. Two narrow beads flank the dark central fillet.
    def curve(u,t,d):
        return (u,-10.335+t,-.511-.075*t*t-.00091*t**4+d)
    for i,(a,b) in enumerate(courses(-3.613,3.613,19,.012)):
        for w,h,H,role in [(.225,-.094,.134,STONE if i%4 else HONE),
                           (.127,-.144,-.089,SLATE),(.031,-.156,-.141,COPPER)]:
            loft([[curve(u,t,d) for t,d in ((a,h),(b,h),(b,H),(a,H))]
                  for u in (x-w,x+w)],role,.003)
    for side in (-1,1):
        u=x+side*.147
        for a,b in courses(-3.563,3.563,16,.001):
            rod(curve(u,a,-.105),curve(u,b,-.105),.021,GOLD)
    box(x-.283,x+.283,-10.595,-10.075,-.735,-.424,.023,HONE)
    turned(x,-10.335,[(-.811,.174),(-.763,.212),(-.72,.212)],PATINA,8)
    turned(x,-10.335,[(-.844,.076),(-.804,.124)],GOLD,8)


def pilaster(x,z):
    for a,b,w,d,role in [(-4.508,-4.379,.454,.284,SLATE),(-4.394,-4.293,.439,.268,HONE),
                         (-4.31,-4.234,.418,.253,PATINA),(-4.25,-4.19,.396,.239,GOLD),
                         (-4.206,-4.083,.362,.211,STONE),(-2.138,-2.078,.348,.207,COPPER),
                         (-2.091,-1.982,.379,.217,SLATE),(-1.863,-1.762,.434,.263,HONE),
                         (-1.771,-1.721,.457,.271,GOLD),(-1.734,-1.574,.486,.302,DARK),
                         (-1.586,-1.483,.504,.315,STONE)]:
        box(x-w,x+w,z-d,z+d,a,b,.011,role)
    loft([[(x+i*w,z+j*d,y) for i,j in ((1,1),(-1,1),(-1,-1),(1,-1))]
          for w,d,y in ((.357,.214,-2.013),(.378,.223,-1.942),(.428,.255,-1.846))],STONE,.004)
    for i in (-1,1):
        for j in (-1,1):
            u,q=x+i*.297,z+j*.167
            rod((u,q,-4.101),(u,q,-2.093),.048,DARK,10)
            for y in (-4.087,-2.196):
                turned(u,q,[(y-.021,.061),(y+.031,.06),(y+.056,.047)],COPPER,10)
    if z>-10:
        # Dress the shaft inside the corner rods. The shader follows the old water
        # mark at -3.82. Stop short of the gauge face at .219.
        for i,(a,b) in enumerate(courses(-4.091,-2.087,4,.01)):
            box(x-.323,x+.323,z-.201,z+.201,a,b,.008,STONE if i>0 else DARK)
        for side in (-1,1):
            u=x+side*.231
            box(u-.016,u+.016,z-.212,z+.212,-4.094,-2.095,.004,SLATE)
            for v in (z-.21,z+.21):
                rod((u,v,-4.09),(u,v,-2.093),.007,COPPER,6)
    if z>-10 and x in (31.76,39.94,48.12):
        # Graduations face the gallery; the longer brass line matches the old flood mark.
        box(x-.087,x+.087,z-.219,z-.16,-4.11,-3.015,.008,PATINA)
        for y in (-4.093,-3.025):
            box(x-.102,x+.102,z-.236,z-.186,y-.018,y+.018,.004,COPPER)
        for i in range(14):
            y=-4.06+i*.08
            w=.153 if i==3 else .1 if i%3==0 else .052
            box(x-.077,x-.077+w,z-.228,z-.211,y-.009,y+.009,.002,GOLD)
        for y in (-4.083,-3.031):
            rod((x+.049,z-.239,y),(x+.049,z-.211,y),.016,COPPER,6)


def lamp(x,z,h):
    for y,w,H,role in [(-.239,.191,.062,IRON),(-.193,.198,.029,GOLD),
                      (.187,.209,.036,COPPER),(.224,.225,.048,IRON),(.258,.208,.026,GOLD)]:
        box(x-w,x+w,z-w,z+w,h+y-H/2,h+y+H/2,.005,role)
    box(x-.142,x+.142,z-.137,z+.147,h-.178,h+.18,.006,WARM)
    for i in (-1,1):
        for j in (-1,1):
            u,q=x+i*.155,z+j*.151
            rod((u,q,h-.186),(u,q,h+.179),.019,IRON)
        for y in (h-.109,h+.109):
            rod((x+i*.146,z-.155,y),(x+i*.146,z+.155,y),.009,COPPER)
    for y in (h-.109,h+.109):
        rod((x-.152,z+.151,y),(x+.152,z+.151,y),.009,COPPER)
    turned(x,z,[(h-.377,.042),(h-.339,.089),(h-.256,.174)],COPPER,8)


def arcade():
    for x in (31.76,35.85,39.94,44.03,48.12,52.18):
        vault(x)
        for z in (-6.73,-13.94):
            pilaster(x,z)
    lamp(31.6,-13.52,-2.19)
    for x in (35.6,39.7,43.8,47.9):
        lamp(x,-13.62,-2.22)
    lamp(49.7,-13.52,-2.09)
    floor_band(29.856,52.034,-7.28,20)


def sluice():
    x,z,h=47.672,-5.635,-2.65
    for u in (47.32,48.03):
        for a,b,w,d,role in [(-5.193,-4.887,.148,.184,SLATE),(-4.937,-4.796,.124,.152,COPPER),
                             (-4.81,-4.122,.087,.129,PATINA),(-4.137,-3.971,.121,.151,GOLD),
                             (-4.004,-1.573,.078,.125,PATINA),(-1.596,-1.478,.124,.159,COPPER)]:
            box(u-w,u+w,-5.48-d,-5.48+d,a,b,.009,role)
        for y in (-4.7,-4.5,-4.3,-4.05,-3.851,-3.64,-3.429,-3.218,-2.08,-1.869,-1.54):
            rod((u,-5.582,y),(u,-5.655,y),.03,GOLD,6)
    for y in (-4.042,-2.644,-1.62):
        box(47.195,48.144,-5.62,-5.358,y-.079,y+.079,.008,IRON)
        box(47.217,48.117,-5.636,-5.606,y-.035,y+.035,.005,COPPER)
    rod((x,-5.48,-4.089),(x,-5.48,-1.356),.059,IRON,12)
    for y in (-3.979,-3.173,-1.527):
        turned(x,-5.48,[(y-.063,.111),(y+.018,.111),(y+.069,.083)],IRON,8)
        ring((x,-5.48,y+.026),2,.073,.121,.032,COPPER,16)
    for sign in (-1,1):
        # Cast braces transfer the load from the gear housing to both uprights.
        rod((x+sign*.326,-5.485,-3.44),(x+sign*.067,-5.485,-3.132),.038,IRON)
        rod((x+sign*.326,-5.479,-1.93),(x+sign*.093,-5.479,-1.643),.033,COPPER)
    for i in range(14):
        y=-3.958+.06*i
        turned(x,-5.48,[(y,.057),(y+.022,.078),(y+.038,.057)],COPPER,12)
    ring((x,z-.061,h),1,.364,.445,.069,COPPER,48)
    ring((x,z-.093,h),1,.403,.422,.023,GOLD,48)
    bolts((x,z,h),1,.384,-.084,-.117,.016,12)
    rod((x,z-.232,h),(x,z+.111,h),.117,PATINA,16)
    ring((x,z-.206,h),1,.098,.154,.049,COPPER)
    rod((x,z-.22,h),(x,z-.264,h),.084,GOLD,8)
    rod((x,z-.258,h),(x,z-.315,h),.069,IRON,8)
    rod((x,z-.308,h),(x,z-.333,h),.045,GOLD,6)
    for i in range(6):
        a=i*pi/3
        rod((x+.101*cos(a),z-.062,h+.101*sin(a)),
            (x+.391*cos(a),z-.062,h+.391*sin(a)),.036,PATINA,8,.024)
    rod((x-.41,z-.06,h),(x-.41,z-.273,h),.029,GOLD)
    rod((x-.41,z-.138,h),(x-.41,z-.266,h),.046,IRON)


def intake():
    # Blued cast pipe under the original raised bosses. Match the 214 mm OD.
    for a,b in courses(33.797,50.072,6,.001):
        rod((a,.77,-1.54),(b,.77,-1.54),.115,BLUE,24)
    rod((45,-1.372,-1.55),(45,.765,-1.55),.126,BLUE,24)
    for x in (36.515,39.225,41.935,44.645,47.355):
        box(x-.204,x+.204,.907,1.053,-1.83,-1.253,.011,IRON)
        box(x-.093,x+.093,.706,.973,-1.777,-1.297,.008,PATINA)
        for u in (x-.115,x+.115):
            ring((u,.77,-1.54),0,.098,.193,.059,COPPER)
        bolts((x,.77,-1.54),0,.156,-.169,.169,.018)
    for z in (.541,-.328,-1.188):
        ring((45,z,-1.55),1,.107,.168,.097,PATINA)
        ring((45,z-.059,-1.55),1,.106,.176,.039,GOLD)
    for u in (44.84,45.16):
        rod((u,.964,-1.831),(u,-.341,-1.592),.032,COPPER)
        box(u-.066,u+.066,.908,1.042,-1.933,-1.74,.009,IRON)
    # Leave clearance for the 84 mm stream through the bell mouth.
    for y,r,R,w,role in [(-1.796,.11,.178,.08,IRON),(-1.854,.071,.217,.072,COPPER),
                         (-1.917,.066,.159,.07,PATINA),(-1.976,.068,.131,.078,GOLD),
                         (-2.047,.07,.151,.077,IRON),(-2.096,.074,.172,.039,COPPER)]:
        ring((45,-1.55,y),2,r,R,w,role)
    bolts((45,-1.55,-1.854),2,.185,.046,-.062,.017,10)
    sluice()


if __name__=='__main__':
    for name,make in [('InspectionWorks',inspection),('CisternRim',rim),
                      ('CisternArcade',arcade),('CisternIntake',intake),('CisternGlaze',glaze)]:
        if sys.argv[-1]=='check':
            bpy.ops.import_scene.fbx(filepath=str(out/(name+'.fbx')))
            kit.audit(bpy.context.selected_objects[0],())
        else:
            make()
            export(name)
