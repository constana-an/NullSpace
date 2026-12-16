"""Blender --background --factory-startup -P north_gallery.py -- LOOKDEV_FOLDER [check].
Coordinates are distances west, north and up in the original sanctuary survey.
The lamp is local to its editor anchor. All other parts use the scene datum.
"""
import json
import math
from pathlib import Path
import sys
import bpy
import bmesh
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import court_steps as kit

WALK, TRIM, RISER, IRON, BRASS, STONE, GLASS, SHADE, WORN, BASALT, COPPER = range(11)
out = Path(sys.argv[sys.argv.index('--')+1]).resolve()
pi, sin, cos = math.pi, math.sin, math.cos


def box(x,X,z,Z,y,Y,r,role):
    kit.block(x,X,-Z,-z,y,Y,r,role)


def loft(rings,role,bevel=0):
    # Closed sweep with matched loops. Winding is fixed per piece by the stone kit.
    n=len(rings[0])
    vs=[[kit.mesh.verts.new(p) for p in ring] for ring in rings]
    for a,b in zip(vs,vs[1:]):
        for i in range(n):
            kit.mesh.faces.new([a[i-1],a[i],b[i],b[i-1]])
    kit.mesh.faces.new(vs[0])
    kit.mesh.faces.new(vs[-1])
    kit.finish([v for row in vs for v in row],bevel,role)


def turned(x,z,profile,role,n=16):
    # Profile pairs give height and radius. Four-sided profiles use half-width.
    def loop(y,r):
        size=r*math.sqrt(2) if n==4 else r
        return [(x+size*cos((2*i+1)*pi/n),z+size*sin((2*i+1)*pi/n),y) for i in range(n)]
    loft([loop(y,r) for y,r in profile],role)


def rod(a,b,r,role,n=8,top=None):
    axis=(Vector(b)-Vector(a)).normalized()
    u=axis.orthogonal().normalized()
    v=axis.cross(u)
    loft([[Vector(p)+(u*cos(i*2*pi/n)+v*sin(i*2*pi/n))*radius for i in range(n)]
          for p,radius in ((a,r),(b,top or r))],role)


def bead(x,z,h,r,t,role=BRASS):
    turned(x,z,[(h-t*.5,r*.89),(h-t*.31,r),(h+t*.31,r),(h+t*.5,r*.89)],role,20)


def lantern(z,h):
    # Recess the glowing core behind the corner mullions. Separate bronze seams pick up skylight.
    def cap(profile,role):
        turned(0,z,[(h+y,r) for y,r in profile],role,4)
    cap([(-.025,.084),(.026,.171),(.043,.2),(.092,.2),(.118,.174)],IRON)
    cap([(.043,.201),(.051,.209),(.067,.209),(.074,.201)],BRASS)
    cap([(.101,.17),(.125,.191),(.148,.191)],COPPER)
    box(-.161,.161,z-.161,z+.161,h+.145,h+.61,.009,GLASS)
    for a in (-1,1):
        for b in (-1,1):
            x=a*.166
            q=z+b*.166
            box(x-.019,x+.019,q-.019,q+.019,h+.136,h+.627,.004,IRON)
            rod((x*1.085,q+b*.014,h+.141),(x*1.085,q+b*.014,h+.62),.007,BRASS)
        # Slim muntins stay off the brightest centre of each panel.
        for side in (-.097,.097):
            rod((a*.167,z+side,h+.144),(a*.167,z+side,h+.61),.005,BRASS)
            rod((side,z+a*.167,h+.144),(side,z+a*.167,h+.61),.005,BRASS)
    for y in (.212,.547):
        for sign in (-1,1):
            rod((-.169,z+sign*.165,h+y),(.169,z+sign*.165,h+y),.0055,COPPER)
            rod((sign*.165,z-.169,h+y),(sign*.165,z+.169,h+y),.0055,COPPER)
    cap([(.601,.188),(.62,.203),(.646,.205)],IRON)
    cap([(.632,.209),(.644,.233),(.661,.233),(.669,.224)],BRASS)
    cap([(.659,.225),(.686,.225),(.701,.172),(.762,.084),(.792,.063)],SHADE)
    for a in (-1,1):
        for b in (-1,1):
            rod((a*.178,z+b*.178,h+.696),(a*.057,z+b*.057,h+.791),.0065,COPPER)
    bead(0,z,h+.792,.082,.026)
    turned(0,z,[(h+.80,.032),(h+.816,.049),(h+.853,.046),(h+.915,.007)],BRASS,8)


def lamp():
    box(-.209,.209,-.209,.209,-.012,.061,.012,BASALT)
    box(-.199,.199,-.199,.199,.054,.092,.009,BRASS)
    box(-.184,.184,-.184,.184,.088,.149,.012,IRON)
    for a in (-1,1):
        for b in (-1,1):
            turned(a*.142,b*.142,[(.146,.023),(.163,.023),(.172,.016)],BRASS,6)
    turned(0,0,[(.141,.162),(.202,.161),(.24,.142),(.31,.131),(.378,.096),
                (.474,.084),(2.34,.065),(2.455,.081),(2.6,.096),(2.74,.102)],IRON,16)
    for h,r,t in [(.199,.164,.032),(.286,.143,.027),(.39,.104,.049),(.482,.095,.025),
                  (2.34,.079,.032),(2.44,.092,.034),(2.608,.112,.038),(2.705,.138,.059)]:
        bead(0,0,h,r,t)
    for i in range(8):
        a=2*pi*i/8
        rod((.081*cos(a),.081*sin(a),.482),(.063*cos(a),.063*sin(a),2.337),.005,COPPER,6)
    box(-.082,.082,-.636,.636,2.731,2.851,.014,IRON)
    box(-.087,.087,-.627,.627,2.82,2.844,.005,BRASS)
    for sign,stem in ((1,.09),(-1,.46)):
        z=sign*.54
        # Curved cast bracket between collar and lantern socket.
        for i in range(11):
            def brace(t):
                return (0,sign*(.064+.459*(1-cos(t*pi/2))),2.365+.38*sin(t*pi/2))
            rod(brace(i/11),brace((i+1)/11),.028,COPPER)
        rod((-.095,z,2.785),(.095,z,2.785),.038,BRASS)
        h=2.84+stem
        turned(0,z,[(2.68,.027),(2.731,.069),(2.838,.07),(2.862,.082),
                    (2.878,.055),(h-.031,.056),(h,.093)],IRON)
        bead(0,z,2.869,.084,.025)
        bead(0,z,h-.015,.087,.027)
        lantern(z,h)
    for sign in (-1,1):
        rod((sign*.078,0,2.77),(sign*.123,0,2.77),.108,BRASS,16)
        rod((sign*.122,0,2.77),(sign*.133,0,2.77),.081,IRON,16)
        rod((sign*.131,0,2.77),(sign*.147,0,2.77),.048,BRASS,8)


def survey():
    names=['SM_PS_North_High_Arcade','SM_PS_Tower_Landings_And_Stairs']
    source=Path(__file__).parent/'V10_3'/'Paradox_Sanctuary_V10_3.blend'
    with bpy.data.libraries.load(str(source),link=False) as (_,data):
        data.objects=names.copy()
    groups={k:[] for k in ('deck','posts','caps','edge','hall','flight','return_stair','middle','roof','guards')}
    for obj in data.objects:
        bpy.context.collection.objects.link(obj)
        bpy.context.view_layer.update()
        bm=bmesh.new()
        bm.from_mesh(obj.data)
        bm.transform(obj.matrix_world)
        todo=set(bm.verts)
        while todo:
            island=[todo.pop()]
            for v in island:
                for e in v.link_edges:
                    other=e.other_vert(v)
                    if other in todo:
                        todo.remove(other)
                        island.append(other)
            if len(island)!=8:
                continue
            (x,X),(z,Z),(y,Y)=[(round(min(v.co[i] for v in island),5),
                                round(max(v.co[i] for v in island),5)) for i in range(3)]
            if obj.name==names[0]:
                k={10.353:'deck',10.478:'posts',11.195:'caps',10.285:'edge'}.get(y)
            elif x==7.1 and X==10.87 and 33.5<z<41.08:
                k='flight'
            elif y==10.353 and z>=31.7 and Z<35.65:
                k='hall'
            elif x==-4.2 and X==-.78 and 32.98<z<39.47:
                k='return_stair'
            elif y==13.353 and Y==13.5:
                k='middle'
            elif y==16.353 and Y==16.5:
                k='roof'
            elif y in (13.478,14.135,16.478,17.165) and 32.7<z<44.2:
                k='guards'
            else:
                k=None
            if k:
                groups[k].append((x,X,z,Z,y,Y))
        bm.free()
        bpy.data.objects.remove(obj,do_unlink=True)
    for v in groups.values():
        v.sort()
    counts={k:len(v) for k,v in groups.items()}
    print('North survey',counts)
    assert counts==dict(deck=136,posts=79,caps=4,edge=16,hall=10,flight=18,
                        return_stair=18,middle=38,roof=97,guards=24)
    def slot(x,X,z,Z,y,Y):
        return dict(lo=[-X,y,-Z],hi=[-x,Y,-z])
    beds={name:[slot(*v) for k in kinds for v in groups[k]]
          for name,kinds in [('bridge',['deck','posts','caps','edge']),('tower',['hall','flight','return_stair','middle','roof','guards'])]}
    (out/'North.arcadebed').write_text(json.dumps(beds,separators=(',',':')).replace('},{','},\n{')+'\n')
    return groups


def bridge(g):
    for x,X,z,Z,y,Y in g['deck']:
        box(x,X,z,Z,y,Y,.012,WALK)
    for x,X,z,Z,y,Y in g['edge']:
        # Coping over each arch. Keep the route inlay on the inner side clear.
        for i in range(5):
            a=x+i*(X-x)/5
            b=a+(X-x)/5-.009
            box(a,b,z,Z,y,10.516,.009,BASALT)
            edge=z+.068 if z<33 else Z-.068
            box(a+.014,b-.014,edge-.012,edge+.012,10.513,10.519,.0015,COPPER)
    for x,X,z,Z,y,Y in g['posts']:
        box(x,X,z,Z,y,Y,.012,STONE)
        box(x-.039,X+.039,z-.031,Z+.031,y+.008,10.606,.011,BASALT)
        box(x-.023,X+.023,z-.021,Z+.021,10.598,10.645,.007,TRIM)
        box(x-.024,X+.024,z-.020,Z+.020,11.101,11.148,.006,COPPER)
        box(x-.044,X+.044,z-.032,Z+.032,11.143,11.201,.008,TRIM)
    for x,X,z,Z,y,Y in g['caps']:
        centres=sorted((a+b)/2 for a,b,c,d,_,_ in g['posts'] if x<a<X and z<c<Z)
        seams=[x]+centres[1:-1]+[X]
        for a,b in zip(seams,seams[1:]):
            box(a+.004,b-.004,z,Z,y,Y,.015,TRIM)
            # Narrow return under the worn hand-rest catches the light from the court.
            lip=Z if z<33 else z
            box(a+.007,b-.007,lip-.012,lip+.012,11.222,11.247,.003,COPPER)


def crest():
    # Segmental fanlight in relief above the straight lintel, facing the bridge.
    def fan(a,b,r,R,dx,X,role,bevel):
        loft([[(x,33.69+rad*cos(t),14.027+.58*rad*sin(t))
              for rad,t in [(r,a),(R,a),(R,b),(r,b)]] for x in (dx,X)],role,bevel)
    for i in range(21):
        a,b=i*pi/21,(i+1)*pi/21
        fan(a+.001,b-.001,.225,1.88,12.98,13.139,BASALT,.0018)
        fan(a+.002,b-.002,1.862,2.152,12.968,13.33 if i!=10 else 13.409,TRIM,.008)
        fan(a+.003,b-.003,1.776,1.823,13.123,13.186,BRASS,.004)
        if i%2==0:
            mid=(a+b)/2
            fan(mid-.016,mid+.016,.451,1.743,13.124,13.17,COPPER,.0025)
    for x,X,r,role in [(12.974,13.213,.464,BRASS),(13.205,13.235,.394,IRON),
                       (13.232,13.266,.336,COPPER),(13.258,13.29,.291,BASALT),
                       (13.276,13.368,.132,BRASS)]:
        rod((x,33.69,14.042),(X,33.69,14.042),r,role,36)
    for i in range(12):
        t=i*pi/6
        z,y=33.69+.239*cos(t),14.042+.239*sin(t)
        rod((13.282,z,y),(13.308,z,y),.016,BRASS,8)


def portal():
    # Align the new reveals with the existing interior jambs. Leave the opening full width.
    for side in (-1,1):
        z=33.69+side*2.084
        for w,x,y,Y,role in [(.423,13.515,10.477,10.679,BASALT),(.409,13.554,10.674,10.791,TRIM),
                           (.381,13.492,10.783,10.861,STONE),(.359,13.454,10.856,10.897,BRASS),
                           (.354,13.438,12.803,12.893,COPPER),(.379,13.493,12.889,13.003,TRIM),
                           (.428,13.552,12.998,13.091,BASALT),(.46,13.588,13.083,13.195,TRIM)]:
            box(12.945,x,z-w,z+w,y,Y,.008 if role in (BRASS,COPPER) else .014,role)
        for i in range(4):
            y=10.892+i*.48
            box(12.969,13.363,z-.318,z+.318,y,y+.471,.010,STONE)
            for dz in (-.269,.269):
                box(13.352,13.413,z+dz-.047,z+dz+.047,y+.001,y+.468,.008,TRIM)
        box(13.356,13.382,z-.162,z+.162,10.885,12.82,.008,BASALT)
        for d in (-.105,0,.105):
            rod((13.381,z+d,10.9),(13.381,z+d,12.817),.018 if d else .027,BRASS,12)
        for h in (11.08,12.629):
            rod((13.382,z,h),(13.421,z,h),.069,COPPER,8)
        q=33.69+side*1.807
        for i in range(5):
            h=10.495+i*.532
            box(12.185,13.256,q-.093,q+.093,h,h+.525,.011,WORN)
        box(12.314,12.37,q-.104,q+.104,10.508,13.178,.006,BRASS)
    for w,X,h,H,role in [(2.602,13.585,13.182,13.289,TRIM),(2.551,13.508,13.282,13.341,COPPER),
                         (2.473,13.41,13.335,13.665,STONE),(2.596,13.502,13.661,13.736,BASALT),
                         (2.663,13.531,13.726,13.783,BRASS),(2.728,13.622,13.776,13.926,TRIM),
                         (2.61,13.45,13.916,14.033,STONE)]:
        # Two halves keyed together behind the centre boss.
        for a,b in ((33.69-w,33.686),(33.694,33.69+w)):
            box(12.961,X,a,b,h,H,.012,role)
    for i in range(-9,10):
        z=33.69+i*.249
        box(13.4,13.478,z-.062,z+.062,13.492,13.668,.007,TRIM)
    for i in range(7):
        a=31.978+i*.49
        box(12.098,13.43,a,a+.48,13.148,13.223,.01,BASALT)
        box(12.173,13.34,a+.046,a+.434,13.135,13.153,.003,STONE)
    for x in (12.292,13.172):
        for i in range(4):
            z=32.012+i*.843
            box(x-.092,x+.092,z,z+.834,10.494,10.505,.003,BASALT)
            box(x-.013,x+.013,z+.01,z+.824,10.503,10.51,.0015,BRASS)
    crest()


def first_flight(g):
    for x,X,z,Z,y,Y in g['hall']:
        box(x,X,z,Z,y,Y,.012,WORN)
    for i,(x,X,z,Z,y,Y) in enumerate(g['flight']):
        cuts=[x,7.394]+([8.05,8.968,9.726] if i%2 else [8.453,9.463])+[10.576,X]
        for k,(a,b) in enumerate(zip(cuts,cuts[1:])):
            end=k==0 or k==len(cuts)-2
            box(a+.003,b-.003,z,Z,Y-.101,Y,.010 if end else .008,TRIM if end else WALK)
            box(a+.004,b-.004,z+.022,Z-.003,y,Y-.106,.004,BASALT if end else RISER)
        for c in (7.305,10.665):
            box(c-.012,c+.012,z+.008,Z-.008,Y-.003,Y+.003,.001,BRASS)
            box(c-.012,c+.012,z-.003,z+.005,Y-.094,Y-.006,.001,BRASS)
        # The strip along the side of the stair closes the dark gap under the projecting treads.
        box(10.802,10.858,z+.029,Z-.004,10.441+i/6,Y-.108,.005,BASALT)


def export(name,heights=()):
    data=bpy.data.meshes.new(name)
    data.from_pydata(kit.points,[],kit.polygons)
    layer=data.uv_layers.new(name='UVMap')
    assert len(data.loops)==len(kit.coords)
    for loop,p in zip(layer.data,kit.coords):
        loop.uv=p
    data.update()
    obj=bpy.data.objects.new(name,data)
    bpy.context.collection.objects.link(obj)
    data.materials.append(bpy.data.materials.new('Arcade finishes'))
    kit.audit(obj,heights)
    bpy.context.scene.unit_settings.system='METRIC'
    assert bpy.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')),axis_forward='-Z',axis_up='Y',
        apply_scale_options='FBX_SCALE_ALL',bake_space_transform=True,object_types={'MESH'},
        bake_anim=False,add_leaf_bones=False,use_triangles=True,path_mode='STRIP')=={'FINISHED'}
    bpy.data.objects.remove(obj,do_unlink=True)
    kit.points.clear()
    kit.polygons.clear()
    kit.coords.clear()


levels=[10.5+(i+1)/6 for i in range(18)]
if __name__ != '__main__':
    pass
elif sys.argv[-1]=='check':
    for name in ('NorthLamp','NorthBridge','NorthDoor'):
        bpy.ops.import_scene.fbx(filepath=str(out/(name+'.fbx')))
        kit.audit(bpy.context.selected_objects[0],levels if name=='NorthDoor' else ())
else:
    plan=survey()
    lamp()
    export('NorthLamp')
    bridge(plan)
    export('NorthBridge')
    portal()
    first_flight(plan)
    export('NorthDoor',levels)
