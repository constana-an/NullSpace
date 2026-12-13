"""M9. Kiln-fired eaves and rain garden. Blender XYZ in metres, north +Y."""
from pathlib import Path
import bpy,bmesh,json,random,math,sys,hashlib,shutil
from mathutils import Vector as V
from math import sin,cos,pi
from collections import defaultdict
root,d=map(Path,sys.argv[-2:])
out=d/'art';out.mkdir(exist_ok=True,parents=True);(d/'review').mkdir(exist_ok=True)
src=root/'Tools/Blender/ch8/garden/M8'
base=root/'Assets/_Project/Art/GardenM8'
bpy.ops.wm.open_mainfile(filepath=str(src/'Garden_V5_M8.blend'))
bpy.context.preferences.filepaths.save_version=0
s=bpy.context.scene
data=json.loads((base/'GardenM8.json').read_text())
shutil.copyfile(base/'Views.json',out/'Views.json')
rng=random.Random(90312);u=rng.uniform;pick=rng.choice
Z=V((0,0,1))
def az(t):return V((cos(t),sin(t),0))
trees=defaultdict(lambda:[[],[],[]])
# All paint values are linear. One interpolated vertex attribute per mesh.
limestone=(.332,.343,.31);gray=(.175,.217,.195);bark=(.119,.052,.023)
pine=(.064,.184,.094);mint=(.235,.406,.159);lime=(.414,.544,.137);tea=(.115,.26,.078)
gold=(.76,.44,.118);wood=(.224,.082,.04);ink=(.037,.052,.057);rose=(.874,.278,.342)
cream=(.991,.89,.661);paper=(1,.615,.188)
def tone(c,k):return tuple(min(1,k*x) for x in c)
def add(c,vs,fs,gradient=None):
    points,faces,colors=trees[group,asset]
    n=len(points);points.extend(vs)
    faces.extend(tuple(n+j for j in face) for face in fs)
    colors.extend([tone(c,k) for k in gradient] if gradient else [c]*len(vs))
def stem(c,p,q,r,t=None,N=6):
    p,q=V(p),V(q)
    rot=(q-p).to_track_quat('Z','Y')
    # Stagger the ferrules of nested stems to avoid coincident end caps.
    offset=V(q-p).normalized()*min(.0024,r*.25)
    p-=offset;q+=offset*1.4
    vs=[v+rot@(az(i*2*pi/N)*a) for v,a in [(p,r),(q,t or r)] for i in range(N)]
    fs=[tuple(reversed(range(N))),tuple(range(N,N*2))]+[(i,(i+1)%N,(i+1)%N+N,i+N) for i in range(N)]
    add(c,vs,fs,[.79]*N+[1.04]*N)
def blade(c,p,q,r,curve=.2):
    p,q=V(p),V(q)
    mid=p.lerp(q,.46)+Z*(r*curve)
    side=(q-p).cross(Z)
    if side.length<.001:side=V((1,0,0))
    side.normalize()
    top=side.cross(q-p).normalized()*r*.21
    add(c,[p,q,mid+side*r,mid+top,mid-side*r,mid-top],
        [(i,j,k) if i else (i,k,j) for i in (0,1) for j,k in ((2,3),(3,4),(4,5),(5,2))],
        [.55,1.33,.8,1.26,1,.57])
for tex in (base.parent/'GardenM2').glob('*.png'):shutil.copyfile(tex,out/tex.name)
# Sloping sections with a dark undercut, rolled crown and a worn leading lip.
X=V((1,0,0));Y=V((0,1,0))
clay=(.041,.066,.081);pearl=(.212,.251,.238);patina=(.075,.184,.146)
counts=defaultdict(int)
def roll(p,q,r,c,axis=X):
    counts["tiles"]+=1
    arc=[(-.94,-.36),(-1,.14),(-.66,.76),(0,1),(.66,.76),(1,.14),(.94,-.36),(0,-.56)]
    v=[a+w*(axis*x+Z*z) for a,w in [(p,r),(q,r*.916)] for x,z in arc]
    faces=[tuple(range(8)),tuple(reversed(range(8,16)))]+[(i,(i+1)%8,(i+1)%8+8,i+8) for i in range(8)]
    add(c,v,faces,[.58,1.04,1.33,1.48,1.23,.83,.48,.32,.36,.71,.91,.99,.76,.6,.31,.29])
def crest(x,y,z,w,step=.255):
    n=round(w/step);step=w/n
    a=V((x-w/2,y,z))
    for i in range(n):
        p=a+X*i*step
        roll(p,p+X*(step+.024),u(.096,.106),tone(clay,u(.68,1.37)),Y)
def drop(p,r,sg):
    # Inset celadon boss and a five-lobed flower picked out in pale clay.
    v=sg*Y
    stem(clay,p-v*.04,p+v*.012,r*.95,r,12)
    stem(pearl,p+v*.009,p+v*.025,r*.88,r*.84,12)
    stem(ink,p+v*.018,p+v*.035,r*.74,r*.71,12)
    for i in range(5):
        a=i*2*pi/5+.32;vec=cos(a)*X+sin(a)*Z
        h=p+v*.031
        stem(patina if i%2 else pearl,h+.14*r*vec,h+.52*r*vec,.009,.016,5)
    stem(gold,p+v*.029,p+v*.053,r*.16,r*.121,8)
    counts['bosses']+=1
def hip(x,y,z,w,d,h,outside=False):
    # Sample the same linear segments as the original swept roof.
    a=w/2;b=d/2;top=.968 if outside else max(.12,a-.83*b)
    levels=(0,.23,.48,.76,1) if outside else (0,.08,.56,1)
    def point(t,u,sign):
        j=next(k for k in range(len(levels)-1) if levels[k+1]>=t)
        def key(f):
            return V((x+u*(a+(top-a)*f),y+sign*(b+((.075 if outside else .055)-b)*f),
              z+h*f**(1.52 if outside else 1.55)+abs(u)*(.27 if outside else .24)*(1-f)**3))
        return key(levels[j]).lerp(key(levels[j+1]),(t-levels[j])/(levels[j+1]-levels[j]))
    for sign in [-1,1]:
        n=int(w/(.235 if outside else .25))
        for i in range(n):
            u0=(-a+(.12 if outside else .14)+i*(.235 if outside else .25))/a
            hue=tone(clay,u(.62,1.32))
            for j in range(6):
                p=point(j/6,u0,sign)+Z*.024
                q=point(min(1,(j+1.24)/6),u0,sign)+Z*.018
                roll(p,q,.071-.005*j,tone(hue,u(.84,1.18)))
            p=point(0,u0,sign)+Y*sign*(.103 if outside else .114)-Z*.026
            drop(p,.091,sign)
            if i<n-1:
                mid=p+X*.122
                # Pointed drip edge, fixed to the underside of the tile by the broad flange.
                vs=[mid+V((dx,sign*dy,dz)) for dy in (-.178,-.014) for dx,dz in [(-.095,.009),(.095,.024),(.086,-.046),(.004,-.137),(-.087,-.057)]]
                add(hue,vs,[(0,1,2,3,4),(9,8,7,6,5)]+[(k,(k+1)%5,(k+1)%5+5,k+5) for k in range(5)],[.59]*5+[1.44,1.39,.91,.54,.89])
                stem(pearl,mid-Y*sign*.039-Z*.058,mid-Y*sign*.006-Z*.058,.019,.012,6)
    crest(x,y,z+h+.125,2*top+.29)
def coping(x0,x1,y,z=3.075,turn=False):
    axis=Y if turn else X
    v=X if turn else Y
    base=axis*x0+v*y+Z*z
    length=x1-x0;n=round(length/.218)
    stem(ink,base+Z*.104,base+axis*length+Z*.104,.076,.077,8)
    for i in range(n):
        p=base+axis*((i+.5)*length/n)
        for sign in [-1,1]:
            c=tone(clay,u(.72,1.32))
            a=p+sign*.32*v+Z*.012
            roll(a,p+v*(.017*sign)+Z*.125,.081,c,axis)
            stem(pearl,a+sign*v*.009,a-sign*v*.022,.037,.039,8)
            stem(ink,a+sign*v*.018,a+sign*v*.003,.024,.028,7)
group="Kiln";asset="A01"
hip(-21,-16,3.2,5,2.8,.97)
asset="A02"
for a,b,y in [(-32,-22.7,-16),(-19.25,-9,-16),(-32,-26,-9),(-23,-14,-9),(-11,-9,-9),(-28,-23,5),(-19,-17,5)]:
    coping(a,b,y)
for a,b,x in [(-15.8,-10,-9),(-8.8,-5,-17),(-2,4.8,-17),(-6,4.8,-28)]:coping(a,b,x,turn=True)
asset="C02"
for x,y,z,w in [(-14.8,10,8.04,5.97),(-2,10,8.04,5.97),(12.9,10,8.04,10.13),(5.04,19.6,12.15,27.46),(-2,5.2,12.15,6.74)]:
    crest(x,y,z,w,.32)
group="Foregate";asset="J02"
hip(0,-48,3.24,5.36,3.12,1.082,True)
coping(-7,7,-40,3.143)
asset="J01"
for lo,hi in [(-14.8,-2.57),(2.57,14.8)]:coping(lo,hi,-48,3.107)

# Folded, arched leaves. Shared roots and curved midribs keep leaf tips fine at eye level.
leafcolors=[(.029,.117,.064),(.038,.17,.079),(.102,.221,.052),(.124,.265,.083),(.203,.328,.081)]
def ribbon(p,yaw,length,r,h,bend,c):
    v=az(yaw);side=az(yaw+pi/2)
    tip=p+v*length+Z*h
    pts=[p];f=[];t=[.36]
    for j in range(3):
        a=.21+j*.292
        m=p.lerp(tip,a)+Z*(bend*4*a*(1-a))
        w=r*(.72,1,.62)[j]
        tilt=side+Z*(.26*sin(3*yaw+3*a))
        pts.extend([m-w*tilt,m+Z*.42*w,m+w*tilt,m-Z*.24*w])
        k=1+j*4;light=.61+.24*j
        t.extend([.83*light,1.43*light,light,.6*light])
        for i in range(4):
            a=k+i;b=k+(i+1)%4
            f.append((a,b,0) if not j else (a,b,b-4,a-4))
    pts.append(tip);t.append(1.52)
    f.extend((9+i,13,9+(i+1)%4) for i in range(4))
    add(c,pts,f,t);counts['leaves']+=1
def flower(p,s):
    counts['flowers']+=1
    for k in range(6):
        yaw=k*2.399
        q=p+az(yaw)*(.092 if k<3 else .059)*s+Z*(.032 if k<3 else .099)*s
        blade(pick([(.409,.364,.658),(.695,.627,.864),(.738,.773,.848)]),p,q,.034*s,.73)
    stem(gold,p-Z*.012,p+Z*.049*s,.024*s,.013*s,6)
def clump(x,y,z,k,flowers=0):
    p=V((x,y,z))
    stem(pine,p-Z*.081,p+Z*.111*k,.074*k,.046*k,7)
    for j in range(13):
        yaw=j*2.4+u(-.17,.17)
        f=(1-j/16)
        a=p+az(yaw)*u(.01,.051)*k
        ribbon(a,yaw,k*f*u(.49,.72),u(.019,.043)*k,(.62-.51*f)*k,k*u(.105,.236),pick(leafcolors))
    for j in range(flowers):
        a=p+az(j*2.41)*k*u(.062,.212)+Z*k*u(.541,.828)
        stem(tea,p,a,.012*k,.006*k,5)
        flower(a,k*u(.91,1.2))
def fern(x,y,z,k):
    p=V((x,y,z))
    stem(pine,p-Z*.052,p+Z*.068,.051*k,.028*k,6)
    for j in range(6):
        a=j*2.4+.63;v=az(a);side=az(a+1.57)
        h=u(.09,.38)*k;L=u(.44,.82)*k
        def pt(t):return p+v*L*t+Z*(h*t+1.14*k*t*(1-t))
        c=pick(leafcolors)
        for i in range(5):
            stem(tea,pt(i/5),pt((i+1)/5),(.014-.0018*i)*k,(.012-.0019*i)*k,5)
        def stalk(t):
            j=min(int(t*5),4)
            return pt(j/5).lerp(pt((j+1)/5),5*t-j)
        for i in range(9):
            t=.21+.086*i
            m=stalk(t)
            for b in [-1,1]:
                width=k*(.144-.103*t**2)
                blade(tone(c,.73+t*.62),m,m+(side*b+.71*v+Z*(.42-t*.39))*width,width*.214,.83)
        blade(mint,stalk(.91),pt(1)+v*.046,.021)
        counts['fronds']+=1
def garland(x,y,z,k):
    a=V((x,y,z));phase=u(0,6.28)
    for i in range(10):
        b=a+V((.05*cos(.8*i+phase),.006*sin(i),-.091))*k
        stem(tea,a,b,.009,.006,4)
        for sign in (-1,1):
            mid=a.lerp(b,.52+.27*sign)
            d=mid+V((sign*u(.078,.14),-.056,u(-.092,.033)))*k
            blade(pick(leafcolors),mid,d,.054*k,.37)
        a=b
group="Fronds";asset="A04"
for x,y,k,n in [(-24.92,-17.77,1.16,3),(-23.35,-17.42,.96,2),(-25.71,-17.42,1.23,0),(-26.33,-17.36,.72,2),(-23.01,-16.73,.68,0),(-18.52,-17.27,1.09,3),(-17.72,-17.08,.97,0),(-17.08,-16.58,.81,1)]:
    clump(x,y,-.018,k,n)
for x,y,k in [(-24.29,-17.85,.96),(-25.52,-17.72,1.21),(-23.79,-17.61,.71),(-18.1,-17.36,1.04),(-16.88,-16.54,.96)]:fern(x,y,.008,k)
asset="B04"
for x,y,k in [(-26.21,-13.05,1.06),(-26.84,-9.62,.96),(-23.43,-9.45,.64),(-17.03,-9.41,.72),(-14.52,-9.5,.87),(-15.5,-3.22,.97),(-17.41,-5.29,.78),(-13.24,-7.33,.88),(-26.65,2.4,1.21)]:
    clump(x,y,-.031,k,pick([0,0,2,3]));fern(x-.31,y-.19,.008,k*.83)
for x0,y0,h in [(-27.85,-16.316,3.084),(-15.32,-16.326,3.077),(-22.41,-9.33,3.061),(-14.51,-9.335,3.064)]:
    for n in range(6):garland(x0+n*.113,y0,h,u(.27,1.12))
asset="D08"
for x,y,k in [(-7.95,-4.91,1.23),(-8.32,-5.45,1.47),(2.28,-10.59,1.38),(10.97,-11.29,1.37),(11.82,-10.96,1.66),(14.53,5.46,1.44),(-6.88,-11.27,1.44)]:
    clump(x,y,-.474,k,3)
    clump(x+.342,y-.188,-.48,k*.86,1)
group="Foregate";asset="J02"
for x,y,k in [(-5.52,-49.11,1.33),(-4.23,-48.56,1.21),(-3.53,-48.49,.89),(3.59,-48.62,1.13),(4.24,-48.45,.68),(-3.11,-40.63,.78),(4.88,-40.53,1.07)]:
    clump(x,y,-.024,k,2);fern(x-.32,y-.1,.004,k*.83)

def nugget(c,p,w,l,h,N=6,rough=.16):
    p=V(p);a=u(0,6.28)
    vs=[p-Z*h,p+Z*h];g=[.41,1.22]
    for row,k in enumerate([-.45,.48]):
        for i in range(N):
            t=a+2*pi*(i+row*.24)/N
            j=u(.91-rough,.92+rough)
            vs.append(p+V((w*cos(t)*j,l*sin(t)*j,h*(k+u(-rough,rough)))))
            g.append(u(.51,.77) if row==0 else u(.86,1.16))
    fs=[]
    for i in range(N):
        j=2+i;k=2+(i+1)%N
        fs.extend([(0,k,j),(1,j+N,k+N),(j,k,j+N),(k,k+N,j+N)])
    add(c,vs,fs,g)

# Small flush planting pockets, split irregularly so the paved path stays clear.
def bed(x,y,w,d):
    global asset
    soil=(.064,.055,.034)
    moss=[(.089,.153,.043),(.067,.098,.044),(.176,.233,.071)]
    base=V((x,y,-.028))
    nugget(soil,base,w,d,.084,21,.093)
    n=max(14,round((w+d)*12))
    for i in range(n):
        a=2*pi*i/n
        pt=base+V((cos(a)*w*.83,sin(a)*d*.84,.054))
        r=u(.074,.158)
        nugget(tone(gray,u(.51,1.37)),pt,r,r*u(.54,1.22),r*u(.47,.91),6,.27)
        nugget(pick(moss),base.lerp(pt,.733)+Z*.029,r*1.46,r,r*u(.46,.82),7,.22)
    counts['beds']+=1
rng.seed(913)
group="Fronds";asset="A04"
bed(-24.75,-17.25,2.34,1.037)
bed(-17.83,-16.891,1.281,.759)
asset="B04"
for x,y,w,depth in [(-26.25,-13.04,.78,.619),(-26.91,-9.649,.73,.515),(-23.45,-9.48,.734,.443),(-17.13,-9.44,.684,.453),(-14.59,-9.433,.727,.449),(-15.68,-3.32,.71,.561),(-17.54,-5.43,.703,.52),(-13.43,-7.44,.732,.526),(-26.81,2.29,.884,.62)]:bed(x,y,w,depth)
group='Foregate';asset='J02'
bed(-5.46,-48.921,1.414,.817)
bed(-3.892,-48.584,.937,.472)
bed(3.798,-48.553,1.11,.537)
bed(-3.221,-40.608,.813,.48)
bed(4.752,-40.514,.849,.418)
def separate(m):
    # Relieve nearly coincident surfaces at stem joints and clustered leaves.
    from mathutils.bvhtree import BVHTree
    for sweep in range(7):
        m.update()
        pts=[v.co.copy() for v in m.vertices]
        polys=[tuple(p.vertices) for p in m.polygons]
        bvh=BVHTree.FromPolygons(pts,polys,all_triangles=True,epsilon=.00068)
        touched=set()
        for i,j in bvh.overlap(bvh):
            if i>=j or set(polys[i]) & set(polys[j]):continue
            a,b=m.polygons[i],m.polygons[j]
            if a.normal.dot(b.normal)<.9989:continue
            if set(polys[i]+polys[j]) & touched:continue
            dist=(b.center-a.center).dot(a.normal)
            if abs(dist)>.0019:continue
            # Recess the inner face slightly, retaining the outer silhouette.
            ids=polys[i] if dist>=0 else polys[j]
            normal=a.normal.copy()
            for k in ids:m.vertices[k].co-=normal*.0026
            touched.update(ids)
        if not touched:break
    m.update()

    # Resolve shallow grazing contacts not detected by the intersection test.
    # Modify the smaller face locally, below the 3 mm attachment fillet.
    for sweep in range(6):
        pts=[v.co.copy() for v in m.vertices]
        polys=[tuple(p.vertices) for p in m.polygons]
        normals=[p.normal.copy() for p in m.polygons]
        bvh=BVHTree.FromPolygons(pts,polys,all_triangles=True)
        moved=set()
        for i,tri in enumerate(polys):
            if moved.intersection(tri):continue
            a,b,c=(pts[k] for k in tri);center=(a+b+c)/3
            for x in [center,center.lerp(a,.6),center.lerp(b,.6),center.lerp(c,.6)]:
                for q,normal,j,dist in bvh.find_nearest_range(x,.00105):
                    if j==i or normals[i].dot(normals[j])<.99895 or set(tri).intersection(polys[j]):continue
                    if moved.intersection(polys[j]):continue
                    delta=(x-q).dot(normals[i])
                    sign=1 if delta>=0 else -1
                    # Change the pitch at the contact rather than sliding an entire bloom.
                    for n,k in enumerate(tri):
                        m.vertices[k].co+=normals[i]*(sign*[.00175,.00223,.00143][n])
                    moved.update(tri);break
                if moved.intersection(tri):break
        if not moved:break
        m.update()

def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
unhide={c.name:c.exclude for c in s.view_layers[0].layer_collection.children}
for c in s.view_layers[0].layer_collection.children:c.exclude=False
mat=bpy.data.materials.new('M9 Garden wash');mat.use_nodes=True
nodes=mat.node_tree.nodes
attr=nodes.new('ShaderNodeVertexColor');attr.layer_name='Wash'
mat.node_tree.links.new(attr.outputs[0],nodes.get('Principled BSDF').inputs['Base Color'])
inv=[];sets=defaultdict(list)
for (group,id),(verts,faces,tints) in trees.items():
    if group not in bpy.data.collections:
        col=bpy.data.collections.new(group);s.collection.children.link(col)
        if group!='Foregate':bpy.data.scenes['02 Summit'].collection.children.link(col)
    name=f'SM_C8_M9_{id}_{group}';m=bpy.data.meshes.new(name)
    m.from_pydata(verts,[],faces);m.update()
    bm=bmesh.new();bm.from_mesh(m)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bmesh.ops.triangulate(bm,faces=list(bm.faces))
    bm.to_mesh(m);bm.free();m.update()
    separate(m)
    assert len(tints)==len(m.vertices)
    colors=m.color_attributes.new(name='Wash',type='FLOAT_COLOR',domain='POINT')
    colors.data.foreach_set('color',[v for t in tints for v in (*t,1.)])
    m.materials.append(mat)
    uv=m.uv_layers.new(name='Brush')
    for face in m.polygons:
        axis=max(range(3),key=lambda k:abs(face.normal[k]))
        for idx in face.loop_indices:
            pt=m.vertices[m.loops[idx].vertex_index].co
            uv.data[idx].uv=(pt[(axis+1)%3],pt[(axis+2)%3])
    obj=bpy.data.objects.new(name,m);bpy.data.collections[group].objects.link(obj)
    sets[group].append(obj)

    mn=[(min(v.co[k] for v in m.vertices)+max(v.co[k] for v in m.vertices))/2 for k in range(3)]
    e=dict(name=name,group=group,tone='paint',atlas='',center=[mn[0],mn[2],mn[1]])
    data['geometry'].append(e)

    inv.append(dict(**e,asset=id,triangles=len(m.loop_triangles)))
bpy.context.view_layer.update()
for group,objs in sets.items():
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:o.select_set(True)
    bpy.context.view_layer.objects.active=objs[0]
    assert len(bpy.context.selected_objects)==len(objs)
    print(group,sum(len(o.data.polygons) for o in objs),flush=True)
    assert 'FINISHED' in bpy.ops.export_scene.fbx(filepath=str(out/(group+'.fbx')),object_types={'MESH'},use_selection=True,axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,mesh_smooth_type='FACE',use_tspace=True,use_custom_props=False,bake_anim=False,path_mode='STRIP',colors_type='SRGB')
for c in s.view_layers[0].layer_collection.children:c.exclude=unhide.get(c.name,c.name in ('Foregate',))
bpy.ops.object.select_all(action='DESELECT')
bpy.ops.wm.save_as_mainfile(filepath=str(d/'Garden_V5_M9.blend'),compress=True)
(out/'GardenM9.json').write_text(json.dumps(data,separators=(',',':')))
(d/'Inventory.json').write_text(json.dumps(dict(base=sha(src/'Garden_V5_M8.blend'),meshes=inv,counts=dict(counts)),indent=2))
deps=[out/(g+'.fbx') for g in sets]+[out/'GardenM9.json',out/'Views.json']
(out/'Hashes.json').write_text(json.dumps(dict(files=[dict(name=p.name,hash=sha(p)) for p in deps]),indent=2))
