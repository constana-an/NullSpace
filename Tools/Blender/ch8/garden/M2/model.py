"""M2 art pass. Preserve original Unity colliders and player inputs, new art only."""
import bpy,bmesh,sys,json,math,random,hashlib
from math import cos,sin,pi
from mathutils import Vector
from pathlib import Path
from collections import defaultdict
root,d=map(Path,sys.argv[-2:]);out=d/'art'
m1=root/'Assets/_Project/Art/GardenM1'
base=root/'Tools/Blender/ch8/garden/M1'
bpy.ops.wm.open_mainfile(filepath=str(base/'Garden_V5_M1.blend'))
s=bpy.context.scene;s.name='Borrowed Scenery M2'
bpy.context.preferences.filepaths.save_version=0
rng=random.Random(421)
for c in bpy.data.collections:c.hide_viewport=False
bpy.context.view_layer.update()
data=json.loads((m1/'GardenM1.json').read_text())
sha=hashlib.sha256(json.dumps(data['boxes'],sort_keys=True).encode()).hexdigest()
assert sha==json.loads((base/'review/heights.json').read_text())['sha256']
def material(t):
    m=bpy.data.materials.new('M2_'+t);m.use_nodes=True
    tree=m.node_tree;bs=tree.nodes.get('Principled BSDF')
    def image(f,linear,y):
        n=tree.nodes.new('ShaderNodeTexImage');n.location=(-810,y)
        im=bpy.data.images.load(str(out/f),check_existing=True);n.image=im
        if linear:im.colorspace_settings.name='Non-Color'
        im.pack();return n
    col=image(t+'_BC.png',False,350);tree.links.new(col.outputs[0],bs.inputs['Base Color'])
    n=image(t+'_N.png',True,20)
    nm=tree.nodes.new('ShaderNodeNormalMap');nm.location=(-350,20)
    tree.links.new(n.outputs[0],nm.inputs['Color']);tree.links.new(nm.outputs[0],bs.inputs['Normal'])
    ms=image(t+'_MS.png',True,-325)
    inv=tree.nodes.new('ShaderNodeMath');inv.operation='SUBTRACT';inv.inputs[0].default_value=1;inv.location=(-350,-250)
    tree.links.new(ms.outputs[1],inv.inputs[1]);tree.links.new(inv.outputs[0],bs.inputs['Roughness'])
    if t=='bronze':
        sep=tree.nodes.new('ShaderNodeSeparateColor');sep.location=(-500,-490)
        tree.links.new(ms.outputs[0],sep.inputs[0]);tree.links.new(sep.outputs[0],bs.inputs['Metallic'])
    return m
mats={t:material(t) for t in ['stone','paver','masonry','wall','bronze','tile','timber','leaf','moss','pool']}
groups=['Garden','Broken','Joined']
labels={'A01':'GateBay','A02':'CourtWall','A03':'Paving','A04':'Limestone','A05':'NotchedLeaf','C01':'TimberBay','C02':'TileRoof','C03':'StoneArch','D01':'Near','D02':'Far','D03':'Join','D04':'Shore'}
tones={}
def finish(o,t,bev=0):
    me=o.data
    if bev:
        bm=bmesh.new();bm.from_mesh(me)
        edges=[e for e in bm.edges if e.is_manifold and e.calc_face_angle()>.65]
        bmesh.ops.bevel(bm,geom=edges,offset=bev,segments=1,affect='EDGES',clamp_overlap=True)
        bmesh.ops.triangulate(bm,faces=list(bm.faces))
        bm.to_mesh(me);bm.free();me.update()
    if t in mats:
        me.materials.clear();me.materials.append(mats[t])
    uv=me.uv_layers.active or me.uv_layers.new(name='Surface')
    scale={'wall':3.2,'masonry':3.6,'paver':3.2,'timber':2.8,'leaf':.59,'pool':5}.get(t,2.2)
    vertical=set()
    if t=='timber':
        # Orient grain along the long axis of each independent member.
        links=defaultdict(list)
        for e in me.edges:
            i,j=e.vertices;links[i].append(j);links[j].append(i)
        seen=set()
        for seed in range(len(me.vertices)):
            if seed in seen:continue
            part={seed};queue=[seed]
            while queue:
                i=queue.pop()
                for j in links[i]:
                    if j not in part:queue.append(j);part.add(j)
            seen.update(part)
            size=[max(me.vertices[i].co[k] for i in part)-min(me.vertices[i].co[k] for i in part) for k in range(3)]
            if size[2]>max(size[:2]):vertical.update(part)
    for p in me.polygons:
        a=max(range(3),key=lambda k:abs(p.normal[k]))
        u,v=((1,2),(0,2),(0,1))[a]
        if a!=2 and p.vertices[0] in vertical:u,v=v,u
        for j in p.loop_indices:
            pt=me.vertices[me.loops[j].vertex_index].co
            uv.data[j].uv=(pt[u]/scale,pt[v]/scale)
    tones[o.name]=t
for g in groups:
    for o in list(bpy.data.collections[g].objects):
        aid,t=o.name.split('.')[0].split('_')[-2:]
        if (aid in ('A04','A05','A06') or (aid,t) in [('A02','bronze'),('A01','tile')]):
            bpy.data.objects.remove(o,do_unlink=True);continue
        if aid in labels:
            o.name=o.name.replace('Proxy_', 'M2_').replace(aid+'_',aid+'_'+labels[aid]+'_')
        if t=='clay':
            t='masonry' if aid in ('C03','A02','B04') else 'paver' if aid in ('A03','C01','D01','D02','D03','D07','C06','H01') else 'stone'
        if t=='wall' and aid=='A03':t='stone'
        if t=='jade':t='moss'
        if t=='water':t='pool'
        if aid=='C04' and t=='timber':t='tile'
        if aid=='C03' and t=='clay':t='masonry'
        bevel=.009 if aid in ('A01','A03','D01','D02','D03','C01') and t in ('stone','paver','timber') else 0
        if aid=='C03' and t=='masonry':bevel=.012
        finish(o,t,0 if aid=="A03" else bevel)
with bpy.data.libraries.load(str(d/'A04_Sculpt.blend')) as (src,dst):
    dst.objects=['SM_C8_A04_ThreeBores']
rock=dst.objects[0];bpy.data.collections['Garden'].objects.link(rock);tones[rock.name]='scholar'
# Dimensions and positions below use Blender XYZ, in metres.
batch=defaultdict(lambda:([],[]));state='Garden'
def piece(a,t,v,f):
    vs,fs=batch[state,a,t];idx=len(vs)
    vs.extend(v);fs.extend([tuple(idx+i for i in face) for face in f])
def box(a,t,x,y,z,w,l,h,rot=0):
    pts=[(x+i*w*cos(rot)/2-j*l*sin(rot)/2,y+i*w*sin(rot)/2+j*l*cos(rot)/2,z+k*h/2) for k in (-1,1) for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]]
    piece(a,t,pts,[(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)])
def rod(a,t,p,q,r,k=10,end=None):
    v=Vector(q)-Vector(p)
    mat=v.to_track_quat('Z','Y')
    pts=[Vector(c)+mat@Vector((rad*cos(j*2*pi/k),rad*sin(j*2*pi/k),0)) for c,rad in ((p,r),(q,end if end!=None else r)) for j in range(k)]
    piece(a,t,pts,[tuple(reversed(range(k))),tuple(range(k,2*k))]+[(j,(j+1)%k,(j+1)%k+k,j+k) for j in range(k)])
def post(a,t,x,y,z,h,r,r2=None,k=12):
    rod(a,t,(x,y,z),(x,y,z+h),r,k,r2)
def leaf(a,t,origin,travel,wide,rise,sag,notch=False):
    n=18;pts=[];fs=[];line=[]
    for i in range(n+1):
        u=i/n;c=Vector(origin)+travel*u+Vector((0,0,rise*u+sag*math.sin(u*pi)))
        line.append(c)
        for sign in (-1,1):
            amp=.019+sin(pi*u)**.72
            if notch and i==6 and sign==1:amp*=.3
            pts.append(c+wide*amp*sign-Vector((0,0,.22*wide.length*amp)))
        pts.append(c)
    for i in range(n):
        j=i*3
        fs.extend([(j,j+3,j+5,j+2),(j+2,j+5,j+4,j+1)])
    k=len(pts);pts.extend([p-Vector((0,0,.006)) for p in pts])
    fs.extend([tuple(j+k for j in f[::-1]) for f in fs[:]])
    ids=list(range(0,k,3))+[k-1]+list(range(k-2,-1,-3))+[2]
    for i,j in zip(ids,ids[1:]+ids[:1]):fs.append((j,i,i+k,j+k))
    piece(a,t,pts,fs)
    if notch:
        for i in range(n):rod(a,'bronze',line[i],line[i+1],.0048,6,.004)
        for i in range(3,16,2):
            for side in (-1,1):rod(a,'leaf',line[i],pts[(i+2)*3+(side==1)]+Vector((0,0,.0035)),.0023,5,.0007)
# Leaf lies across the middle aperture. Its slender stem enters the limestone.
leaf('A05','leaf',(-24.33,-17.26,.675),Vector((.43,.212,.012)),Vector((-.044,.092,.017)),.045,.061,True)
rod('A05','leaf',(-24.47,-17.18,.595),(-24.33,-17.26,.675),.016,8,.009)
# Twin water courses follow the front surface of the eroded stone.
from mathutils.bvhtree import BVHTree
surface=BVHTree.FromPolygons([v.co for v in rock.data.vertices],[list(p.vertices) for p in rock.data.polygons])
for k in range(2):
    previous=None
    for j in range(13):
        z=.697-.012*j
        x=-24.06+k*.06+.011*sin(.6*j+k)+k*.003*j
        point=surface.ray_cast((x,-18.4,z),(0,1,0))[0]
        if point is not None and point.y<-16.95:
            if previous!=None:rod('A04','tile',previous,point,.0068,6,.0052)
            previous=point
for x,y in [(-8.34,13.59),(-3.38,14.81),(-25.91,-17.67),(-26.68,-17.85),(-27.4,-17.64),(-17.45,-14.17),(-10.68,-10.64),(-13,14.85),(-2,13.85)]:
    for j in range(11):
        t=j*2.4;u=Vector((cos(t),sin(t),0));a=Vector((x+.061*cos(t),y+.061*sin(t),-.006))
        length=rng.uniform(.55,1.24);h=rng.uniform(.58,1.42)
        b=a+u*.18+Vector((0,0,h*.64))
        rod('A06','moss',a,b,.032,6,.019)
        leaf('A06','moss',b,u*length,Vector((-u.y,u.x,0))*.145,h*.45,.36)
# Slatted gate, recessed panels, hinge straps, fired round drip tiles.
for hand in (-1,1):
    x=-21+hand*1.5
    for z in (.23,.75,1.95,2.43):
        box('A01','bronze',x,-15.39,z,.147,1.13,.052)
        for j in range(6):
            y=-15.91+.2*j
            rod('A01','bronze',(x-hand*.067,y,z),(x-hand*.09,y,z),.022,8,.014)
    for z in (.12,2.67):
        box('A01','stone' if z<1 else 'timber',x,-16,z,.54,.79,.21)
    for z in (.49,1.47,2.24):
        for y in (-15.89,-14.91):box('A01','timber',x,-15.4+(y+15.4),z,.152,.073,.395 if z!=1.47 else 1.11)
    for j in range(5):
        box('A01','timber',x,-15.74+j*.181,1.4,.13,.045,1.3)
    for j in range(3):
        box('A01','timber',x,-16,2.8+.145*j,.65+j*.28,.83+j*.26,.14)
for i in range(15):
    x=-23.17+i*.31
    rod('A01','tile',(x,-17.397,3.218),(x,-16.93,3.23),.094,12)
    rod('A01','tile',(x,-17.429,3.218),(x,-17.38,3.218),.102,12)
    rod('A01','bronze',(x,-17.443,3.218),(x,-17.417,3.218),.033,10)
for i in (-1,1):
    box('A01','bronze',-21,-16.265,2.945+i*.133,2.52,.046,.021)
# Wall skirting and coping courses. Stone borders to wet paving.
for x0,x1 in [(-31.9,-22.82),(-19.18,-9.21)]:
    for z,w,h,t in [(.313,.349,.079,'stone'),(.39,.299,.08,'masonry'),(2.84,.395,.086,'tile'),(2.913,.45,.073,'stone')]:
        box('A02',t,(x0+x1)/2,-16,z,x1-x0,w,h)
    for j in range(int((x1-x0)/.21)):
        x=x0+.1+j*.21
        rod('A02','tile',(x,-16.294,3.063),(x,-15.718,3.063),.069,8)
for hand in (-1,1):
    for j in range(13):
        box('A03','tile',-21+hand*1.226,-22.46+j*.80,.004,.079,.792,.019)
        box('A03','stone',-21+hand*1.331,-22.46+j*.80,.006,.125,.794,.023)
    for z in (-19.51,-18.68,-17.83,-16.98,-16.12):
        box('A03','bronze',-21+hand*1.225,z,.014,.096,.072,.013)
# Bracketed bays and purlins. The structural post grid is shared with M1.
for row in data['boxes']:
    if row['name']!='C01 post':continue
    x,z,y=row['center'];z-=1.64
    if abs(x+9.82)<.03 and abs(y-17.84)<.035:continue
    z-=.002
    rot=pi/2 if abs(y-10)>1.6 and abs(y-19.6)>1.6 and abs(y-5.2)>1.6 else 0
    for dz,h,r,r2,t in [(.245,.076,.207,.165,'stone'),(.317,.076,.166,.164,'tile'),(.388,.025,.14,.14,'bronze'),(2.35,.033,.135,.135,'bronze'),(2.449,.11,.154,.2,'timber')]:
        post('C01',t,x,y,z+dz,h,r,r2)
    if rot:z-=.019
    for dz,w,l,h in [(2.59,.448,.411,.129),(2.71,.827,.231,.144),(2.842,.305,.875,.15),(2.962,1.23,.327,.128)]:
        box('C01','timber',x,y,z+dz,w,l,h,rot)
    for sign in (-1,1):
        rod('C01','timber',(x+sign*.068*cos(rot),y+sign*.068*sin(rot),z+2.23),(x+sign*.612*cos(rot),y+sign*.612*sin(rot),z+2.748),.078,8)
# Swept hip silhouettes, projecting eave tiles and the roof crest.
def roof(x,y,z,w,l,rise,rot=0):
    def pt(u,v,h):return (x+u*cos(rot)-v*sin(rot),y+u*sin(rot)+v*cos(rot),z+h)
    a=w/2;b=l/2;ridge=max(.12,a-.83*b)
    for side in [-1,1]:
        for j in range(int(w/.25)):
            u=-a+.14+.25*j
            q=min(1,abs(u)/a)
            h=.24*q
            rod('C02','tile',pt(.997*u,side*(b+.055),h-.012),pt(.89*u,side*(b*.48),h*.15+rise*.38),.055,7,.041)
            rod('C02','tile',pt(u,side*(b-.13),h-.026),pt(u,side*(b+.11),h-.026),.081,9,.084)
            rod('C02','timber',pt(u*.89,side*(b-.52),-.085),pt(u*.89,side*(b-.014),-.107),.051,6)
        rod('C02','tile',pt(side*ridge,0,rise+.11),pt(side*(ridge+.31),0,rise+.36),.119,8,.046)
        for t in (-1,1):
            rod('C02','tile',pt(side*a,t*b,.21),pt(side*(a+.19),t*(b+.147),.48),.093,9,.036)
roof(-21,-16,3.2,5,2.8,.97)
for a,b in [(-19.4,-10.2),(-6.6,2.6),(6.2,19.6)]:roof((a+b)/2,10,7,b-a,4.15,.91)
for x in (-8.4,4.4):
    roof(x,5.2,11.28,4.45,4.55,1.62);roof(x,12.4,11,11.62,4.15,1.02,pi/2)
roof(-2,5.2,11,10.02,4.15,1.02)
roof(5.04,19.6,11,30.74,4.15,1.02)
roof(-21,10,7.25,4.55,5,1.7)
# Radial, individually jointed stone arch rings and reveal bands.
for cx in (-15.6,-6,3.6,13.2):
    for side in (-1,1):
        y=10+side*1.54
        for j in range(17):
            a=pi*j/17+.004;b=pi*(j+1)/17-.004
            coords=[(cx+r*cos(t),3.4-1.08+v*sin(t)) for r,v,t in [(2.395,1.068,a),(2.615,1.304,a),(2.615,1.304,b),(2.395,1.068,b)]]
            ll=.109 if j!=8 else .154
            pts=[(x,y+dy,z) for dy in [-ll/2,ll/2] for x,z in coords]
            piece('C03','stone' if j!=8 else 'bronze',pts,[(0,1,2,3),(7,6,5,4),(1,0,4,5),(2,1,5,6),(3,2,6,7),(0,3,7,4)])
        box('C03','tile',cx,y,3.739,6.135,.228,.096)
        box('C03','stone',cx,y,3.846,6.191,.25,.115)
        for sign in (-1,1):
            x=cx+sign*2.81
            for z,w,h in [(.19,.91,.35),(.419,.86,.096),(2.13,.86,.112),(2.26,.91,.15)]:
                box('C03','stone',x,y,z,w,.226,h)
    if cx==-6:
        for x in (-6.53,-6.0,-5.47):box('C03','bronze',x,8.754,4.009,.4,.138,.021)
# Stone aprons and restrained bronze edge shoes at each state of the perspective bridge.
for state,aid,cx,y1,y2,z in [('Garden','D01',0,-15.84,-11,0),('Broken','D02',.8,-4.6,-2.86,.4),('Joined','D03',0,-10.988,-2.51,0)]:
    for k in (-1,1):
        x=cx+k*1.33
        box(aid,'tile',x,(y1+y2)/2,z-.21,.19,y2-y1-.039,.156)
        box(aid,'bronze',x-k*.199,(y1+y2)/2,z+.002,.042,y2-y1,.014)
        steps=math.ceil((y2-y1)/.45)
        for j in range(steps):
            y=y1+(j+.5)*(y2-y1)/steps
            box(aid,'stone',x,y,z+.056,.157,(y2-y1)/steps-.012,.133)
        if state!='Joined':
            yy=y2 if state=='Garden' else y1
            post(aid,'bronze',cx+k*1.32,yy,z+1.006,.076,.13,.086,8)
            post(aid,'stone',cx+k*1.32,yy,z+1.075,.081,.082,.024,8)
    for side in [-1,1]:
        yy=y2-.03 if side==1 else y1+.04
        box(aid,'masonry',cx,yy,z-.237,2.846,.146,.197)
state='Garden'
# Irregular waterline curb, vertical stones in the shaded corners.
for j in range(28):
    x=-8.57+j*1.045
    if -5.85<x<2.15:continue
    post('D04','moss',x,-15.96,-1.03-j*.008,rng.uniform(.745,1.073),.664,rng.uniform(.34,.62),7)
for x in (-9.12,21.11):
    for j in range(19):
        y=-15+j*1.11
        if -2.8<y<3.85:continue
        post('D04','stone',x,y,-1.17-j*.008,rng.uniform(.965,1.326),.78,rng.uniform(.42,.66),7)
# Southern borrowed mountains. Two staggered ranges beyond the perimeter.
def mound(a,t,x,y,z,w,l,h,seed,flat=False):
    rr=random.Random(seed)
    n=13;vs=[];fs=[]
    dx=rr.uniform(-.36,.36);dy=rr.uniform(-.21,.21)
    profile=[(.74,0),(1,.23),(.88,.62),(.58,.86),(.29,.98),(.08,1)] if not flat else [(.32,0),(.92,.3),(1,.55),(.77,.82),(.33,.98)]
    for i,(r,b) in enumerate(profile):
        for j in range(n):
            theta=2*pi*j/n+.116*i
            rad=rr.uniform(.89,1.11)*r
            vs.append((x+w*(dx*b+rad*cos(theta)),y+l*(dy*b+rad*sin(theta)),z+h*b))
            if i:
                k=(i-1)*n+j;u=(i-1)*n+(j+1)%n
                fs.extend([(k,u,u+n),(u+n,k+n,k)])
    idx=len(vs)-n
    fs.extend([tuple(reversed(range(n))),tuple(range(idx,idx+n))])
    piece(a,t,vs,fs)
for i in range(26):
    layer=i//13
    x=(i%13)*15-108+layer*6
    y=-51-39*layer+rng.uniform(-6,6)
    z=-25-i*.192
    summit=8+(8 if layer else 0)+rng.uniform(2,15)
    mound('I04','jade',x,y,z,rng.uniform(10,22),rng.uniform(8,14),summit-z,568+i)
# Cloud-pruned shore pine. The branches and leaf masses sit outside the walkable court.
for i,(x,y,h) in enumerate([(-15,-23.3,6.8),(-20,-24.85,5.2),(9,-24.86,7.2),(17,-25.01,5.5),(-27,-25.1,6.1)]):
    basepoint=Vector((x,y,-.4))
    a=basepoint+Vector((.52,.09,h*.58))
    b=a+Vector((-.93,.16,h*.26))
    c=b+Vector((.19,-.2,h*.19))
    for start,end,r0,r1 in [(basepoint,a,.28,.174),(a,b,.176,.123),(b,c,.13,.064)]:
        rod('D04','timber',start,end,r0,9,r1)
    for j in range(6):
        t=2.4*j+i
        start=a.lerp(b,min(1,j*.24)) if j<5 else c
        u=start+Vector((math.cos(t)*(2.8-.37*j),math.sin(t)*(1.6-.246*j),.34))
        rod('D04','timber',start,u,.087,7,.035)
        mound('D04','moss',u.x,u.y,u.z-.17,1.82-.108*j,1.45-.11*j,.88,120+10*i+j,True)
# Skylit bamboo through the opening to the left of the west stair.
for i in range(8):
    x=-23.5+.72*sin(i*3.52);y=.08+i*.47
    h=rng.uniform(2.97,4.14)
    rod('B04','moss',(x,y,-.055),(x+.13,y,h),.044,7,.027)
    for j in range(3):
        v=Vector((x+.13*(h*.48+.54*j+.055)/(h+.055),y,h*.48+.54*j));t=i*2.4+j
        leaf('B04','moss',v,Vector((cos(t)*.76,sin(t)*.75,0)),Vector((-.057*sin(t),.058*cos(t),0)),.22,.18)


# Compile by family and material. Keep gameplay state meshes distinct.
for (g,a,t),(vs,fs) in batch.items():
    name='SM_C8_'+a+'_'+labels.get(a,dict(I04='SouthRange',B04='Bamboo').get(a,'Plantain'))+'_Detail_'+t
    me=bpy.data.meshes.new(name);me.from_pydata(vs,[],fs);me.update()
    bm=bmesh.new();bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bmesh.ops.triangulate(bm,faces=list(bm.faces))
    bm.to_mesh(me);bm.free();me.update()
    o=bpy.data.objects.new(name,me);bpy.data.collections[g].objects.link(o)
    if t=='jade':me.materials.append(bpy.data.materials['jade'])
    finish(o,t,.006 if (a,t) in [('C03','stone'),('A01','timber'),('A03','tile'),('D03','stone'),('D01','stone'),('D02','stone')] else 0)
# Manifest uses the same coordinate transform as M1.
meta=[r for r in data['geometry'] if r['group'] not in groups]
inventory=[]
for g in groups:
    bpy.ops.object.select_all(action='DESELECT')
    objs=list(bpy.data.collections[g].objects)
    for o in objs:
        o.select_set(True)
        lo,hi=[Vector([fn(v.co[k] for v in o.data.vertices) for k in range(3)]) for fn in (min,max)]
        x,y,z=(lo+hi)/2
        meta.append(dict(group=g,name=o.name,tone=tones[o.name],center=[x,z,y]))
        inventory.append(dict(group=g,name=o.name,faces=sum(len(p.vertices)-2 for p in o.data.polygons),tone=tones[o.name]))
    bpy.context.view_layer.objects.active=objs[0]
    print(g,len(objs),sum(e['faces'] for e in inventory if e['group']==g),flush=True)
    assert 'FINISHED' in bpy.ops.export_scene.fbx(filepath=str(out/(g+'.fbx')),object_types={'MESH'},use_selection=True,axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,mesh_smooth_type='FACE',use_tspace=True,use_custom_props=False,bake_anim=False,path_mode='STRIP')
    if g=='Joined':bpy.data.collections[g].hide_viewport=True
data['geometry']=meta
(out/'GardenM2.json').write_text(json.dumps(data,separators=(',',':')))
(d/'Inventory.json').write_text(json.dumps(dict(collision=sha,meshes=inventory),indent=2))
frames=json.loads((m1/'Views.json').read_text())
for n,(x,y,z),yaw,pitch in [('promenade',(-7.66,9.65,4.54),107,-10),('porch',(-21,1.65,-20.8),-16,-2),('screen',(-19.95,1.65,-6.34),-25,0),('inlet',(-4.94,1.65,-14.93),24,1),('court',(-22.43,1.65,-18.87),-31,-9),('arch',(-5.45,1.65,5.98),-6,12),('loft',(4.72,9.65,4.47),212,-20),('loftLow',(4.72,9.6,4.47),212,-20)]:
    frames['shots'].append(dict(name=n,scene=1,eye=dict(x=x,y=y,z=z),yaw=yaw,pitch=pitch))
    ca=bpy.data.cameras.new(n);cam=bpy.data.objects.new(n,ca);s.collection.objects.link(cam)
    ca.sensor_fit='VERTICAL';ca.angle_y=math.radians(75)
    cam.location=(x,z,y);cam.rotation_euler=(math.radians(90+pitch),0,-math.radians(yaw));ca.display_size=.15
s.camera=bpy.data.objects['court']
(out/'Views.json').write_text(json.dumps(frames,indent=2))
sun=bpy.data.lights.new('Sun after rain','SUN');sun.energy=2.5;sun.angle=.13
ob=bpy.data.objects.new('Sun after rain',sun);s.collection.objects.link(ob);ob.rotation_euler=(.75,-.49,-.38)
s.world=bpy.data.worlds.new('Morning');s.world.color=(.44,.55,.61)
s.render.resolution_x=1600;s.render.resolution_y=900
for g in ['Night','Summit','Stone','Outer','Joined']:bpy.data.collections[g].hide_viewport=True
for a in bpy.context.screen.areas:
    if a.type=='VIEW_3D':
        a.spaces.active.region_3d.view_perspective='CAMERA'
        a.spaces.active.shading.color_type='TEXTURE'
bpy.ops.wm.save_as_mainfile(filepath=str(d/'Garden_V5_M2.blend'),compress=True)
for g in groups:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(out/(g+'.fbx')))
    obs=[o for o in bpy.data.objects if o.type=='MESH']
    for o in obs:
        e=next(m for m in inventory if m['name']==o.name and m['group']==g)
        assert e['faces']==sum(len(p.vertices)-2 for p in o.data.polygons)
        assert len(o.data.uv_layers)>0
    assert len(obs)==sum(m['group']==g for m in inventory)
print('M2_CHECK_OK')
