import bpy, math, sys
from collections import Counter
from mathutils import Vector
from mathutils.bvhtree import BVHTree
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=sys.argv[-1], use_custom_normals=True)
v=lambda a:Vector((-a.x,a.z,-a.y))
for ob in bpy.context.scene.objects:
    if ob.name.startswith('PS_Axis_'):
        print('axis',ob.name,tuple(round(f,4) for f in ob.matrix_world.translation))
trees=[]
for ob in bpy.context.scene.objects:
    n=ob.name.lower()
    if ob.type!='MESH' or not n.startswith('sm_ps_') or 'collision' in n or not ob.data.polygons: continue
    u=[v(ob.matrix_world@x.co) for x in ob.data.vertices]
    if min(p.x for p in u)>-72 or max(p.x for p in u)<-118 or min(p.z for p in u)>-16 or max(p.z for p in u)<-40:continue
    if n in ('sm_ps_sideways_nave_vault_stone_rings','sm_ps_nave_mortar_backing'):
        print('candidate',ob.name,'mesh',len(u),*[tuple(round(i,3) for i in xyz) for xyz in zip(*((min(p[d] for p in u),max(p[d] for p in u)) for d in range(3)))])
    trees.append((ob.name, BVHTree.FromPolygons(u,[p.vertices[:] for p in ob.data.polygons])))
    if n=='sm_ps_nave_mortar_backing':
        bvtx=u; brows=[p.vertices[:] for p in ob.data.polygons]

    if 'Sideways_Nave_Vault_Stone_Rings' in ob.name:
        vtx=u; rows=[p.vertices[:] for p in ob.data.polygons]; tmesh=trees[-1][1]
        parent=list(range(len(u)))
        def find(a):
            if parent[a]!=a: parent[a]=find(parent[a])
            return parent[a]
        for a in rows:
            k=find(a[0])
            for b in a: parent[find(b)]=k
        groups={}
        for k in range(len(u)):groups.setdefault(find(k),[]).append(k)

def ray(origin, dst, extra):
    delta=dst-origin
    d=delta.normalized()
    hits=[]
    for name,t in trees:
        p,_,i,dist=t.ray_cast(origin,d,delta.length+extra)
        if i is not None:
            hits.append((dist,name,i,p))
    return sorted(hits,key=lambda a:a[0])
def at(a,z,q=0):
    return Vector((-75.61-(17.76+q)*math.sin(a),14.62+(7.66+q)*math.cos(a),z))

def sat(x):return max(0,min(1,x))
def smooth(x):
    x=sat(x)
    return x*x*(3-2*x)
def position(p,span,shoulder):
    x,y,z=p
    X=(-x-75.61)/17.76
    Y=(y-14.62)/7.66
    angle=math.atan2(X,Y)
    radius=math.hypot(X,Y)
    w=smooth((radius-1.005)/.058)
    if abs(z+27.0219)<.009 and 2.15<angle<2.55:
        z-=span*w
    if -26.987<z<-26.028 and 2.247<angle<2.305:
        angle-=shoulder*w
        x=-75.61-17.76*radius*math.sin(angle)
        y=14.62+7.66*radius*math.cos(angle)
    return Vector((x,y,z))
def bposition(p,span,shoulder):
    if not span:return p
    x,y,z=p
    X=(-x-75.6)/18.29;Y=(y-14.62)/8.11
    a=math.atan2(X,Y);q=math.hypot(X,Y)
    lo=23*math.pi/32; hi=25*math.pi/32
    atA=abs(z+26.016)<.007;atB=abs(z+27.004)<.007
    if atB and lo-.007<=a<=hi+.007: z-=span
    if (atA or atB) and abs(a-lo)<.007:
        a-=shoulder
        x=-75.6-18.29*q*math.sin(a)
        y=14.62+8.11*q*math.cos(a)
    return Vector((x,y,z))
canyon=[(n,t) for n,t in trees if 'Canyon' in n or 'Landscape' in n]
if not canyon:
    assets=__import__('pathlib').Path(sys.argv[-1]).parents[1]
    bpy.ops.import_scene.fbx(filepath=str(assets/'ParadoxV103.fbx'), use_custom_normals=True)
    for ob in bpy.context.scene.objects:
        if ob.type!='MESH' or not ob.name.lower().startswith('sm_ps_layered_canyon_cliffs'):continue
        u=[Vector((-(ob.matrix_world@x.co).x,(ob.matrix_world@x.co).z,-(ob.matrix_world@x.co).y)) for x in ob.data.vertices]
        trees.append((ob.name, BVHTree.FromPolygons(u,[p.vertices[:] for p in ob.data.polygons])))
        canyon.append((ob.name,trees[-1][1]))
print('CANYON trees', [n for n,t in canyon])
variants=[('R2',0,0,0,0),('jamb',.43,0,0,0),('splay',.51,.055,0,0),('sync-s',.37,.045,.30,.03),('sync-m',.51,.055,.44,.049),('sync-l',.58,.055,.55,.049)]

source=list(trees)
probes={}
eyes=[
    ('enter',Vector((-75.75,9.165,-22.88))),
    ('first-step',Vector((-81.21,9.165,-23.24))),
    ('offset-stair',Vector((-80.70,9.165,-23.59))),
    ('mid',Vector((-81.21,9.165,-26.10))),
]
for name,span,shoulder,bspan,bshoulder in variants:
    q=[position(p,span,shoulder) for p in vtx]
    moved=[(p-c).length for p,c in zip(vtx,q)]
    poly=BVHTree.FromPolygons(q,rows)
    dots=[bposition(p,bspan,bshoulder) for p in bvtx]
    bm=BVHTree.FromPolygons(dots,brows)
    trees=[(n,poly if n=='SM_PS_Sideways_Nave_Vault_Stone_Rings' else bm if n=='SM_PS_Nave_Mortar_Backing' else t) for n,t in source]
    print('VERSION',name,'moved',len([i for i in moved if i>.0001]),'max',round(max(moved),4),'backing vertices',sum((p-q).length>.0001 for p,q in zip(bvtx,dots)))
    for tag,eye in eyes:
        passby=[]
        for j in (9,23):
            a=j*math.pi/32
            z=-20.106-1.976*3
            outcome=Counter()
            visible=[]
            for ui in range(11):
                for vi in range(9):
                    pt=at(a+math.pi/16*(.06+.88*(ui+.5)/11),z-.947*(.06+.88*(vi+.5)/9))
                    hits=ray(eye,pt,1)
                    outcome['NONE' if not hits else hits[0][1].replace('SM_PS_Sideways_Nave_Vault_Stone_Rings','VAULT').replace('SM_PS_Nave_Mortar_Backing','BACKING')]+=1
                    if not hits:
                        far=ray(eye,pt,55)
                        if far:
                            visible.append(far[0][1].replace('SM_PS_',''))
                        else: visible.append('sky-or-distance')
            center=ray(eye,at(a+math.pi/32,z-.4735),1)
            passby.append((outcome['NONE'],dict(outcome),dict(Counter(visible)),(center[0][1],round(center[0][0],2)) if center else None))
        probes[(name,tag)]=passby
        print('coverage',name,tag,passby)


# These are the fixed starting baselines for the original FBXs and this graybox.
# They are an opening/occlusion check, not an on-screen visibility score.
def cliff(key,tag):
    return sum(n for label,n in probes[(key,tag)][1][2].items() if label.startswith('Layered_Canyon_Cliffs'))
assert cliff('R2','first-step')==18, 'baseline eye and original model no longer match'
assert cliff('splay','first-step')==35, 'stone-only study'
assert cliff('sync-m','first-step')==75, 'medium splay sightline'
assert cliff('sync-l','first-step')==83, 'large splay sightline'
assert all(probes[(key,'first-step')][0][0]==88 for key, *_ in variants), 'upper aperture gate'
print('[R3 Rays] baseline=18/99 medium=75/99 large=83/99, upper unchanged')
