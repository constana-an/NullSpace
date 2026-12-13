"""M7. New decorative meshes only. Blender XYZ in metres, north +Y."""
from pathlib import Path
import bpy,bmesh,json,random,math,sys,hashlib,shutil
from mathutils import Vector as V
from math import sin,cos,pi
from collections import defaultdict
root,d=map(Path,sys.argv[-2:])
out=d/'art';out.mkdir(exist_ok=True,parents=True);(d/'review').mkdir(exist_ok=True)
src=root/'Tools/Blender/ch8/garden/M6'
base=root/'Assets/_Project/Art/GardenM6'
bpy.ops.wm.open_mainfile(filepath=str(src/'Garden_V5_M6.blend'))
bpy.context.preferences.filepaths.save_version=0
s=bpy.context.scene
data=json.loads((base/'GardenM6.json').read_text())
shutil.copyfile(base/'Views.json',out/'Views.json')
rng=random.Random(72021);u=rng.uniform;pick=rng.choice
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
def tuft(p,a=1,count=20):
    p=V(p)
    nugget(tea,p,.119*a,.121*a,.096*a,5)
    for i in range(count):
        t=u(0,6.28);v=az(t);k=u(.7,1.23)*a
        blade(pick([lime,mint,pine,tea]),p+v*.011*k,p+v*u(.14,.41)*k+Z*u(.13,.48)*k,.035*k,u(.7,1.6))
def edge(x,y,h,r=1):
    p=V((x,y,h))
    for k in range(6):
        q=p+az(k*2.4)*u(.24,.62)*r
        j=u(.16,.39)*r
        nugget(pick([limestone,gray,gray]),q-Z*j*.12,j,.84*j,j*u(.6,1.6),6,.22)
        if k%2:tuft(q+Z*j*.31,r*.76,11)
        else:nugget(tea,q+Z*j*.48,j*.88,j*.91,j*.45)
def plum(x,y,z,f=1,night=False):
    p=V((x,y,z));a=p+V((-.36,.11,1.49))*f;b=a+V((.53,.08,1.07))*f
    stem(bark,p,a,.19*f,.134*f,9);stem(bark,a,b,.138*f,.104*f,8)
    for i in range(9):
        t=i*2.4
        q=a.lerp(b,i/9)
        v=az(t);j=q+v*u(.58,1.15)*f+Z*u(.3,1.17)*f
        stem(bark,q,j,.076*f,.047*f)
        for k in range(4):
            l=j+(az(t+u(-1.35,1.35))*u(.29,1.04)+Z*u(.26,.97))*f
            stem(bark,j,l,.034*f,.011*f,5)
            hue=pick([(.97,.583,.599),(.951,.67,.63),(.804,.318,.372),(.968,.491,.451)])
            for n in range(6):
                c=l+az(n*2.4)*u(.03,.203)*f+Z*u(-.107,.102)*f
                size=u(.16,.271)*f
                nugget(tone(hue,u(.72,1.13)),c,size,size*.94,size*.8,5,.23)
                if n%2==0:
                    for m in range(4):
                        tip=c+az(m*2.41)*size*.696+Z*u(.012,.074)*f
                        if group=="Crags" and (tip-V((-8.458,1.931,3.567))).length<.03:tip=c.lerp(tip,1.21)
                        nugget(pick([cream,rose,(1,.7,.72)]),tip,.066*f,.058*f,.061*f,4)
            for n in range(5):
                c=l.lerp(j,u(.08,.54));blade(tea,c,c+az(t+2*n)*.24*f+Z*.12*f,.054*f)
def willow(x,y,z,f=1):
    p=V((x,y,z));a=p+V((-.171,.19,1.89))*f;b=a+V((.531,.04,1.46))*f
    stem(bark,p,a,.219*f,.155*f,10);stem(bark,a,b,.162*f,.098*f,9)
    for i in range(14):
        t=i*2.4;v=az(t);side=az(t+pi/2)
        start=a.lerp(b,i/14);k=u(.84,1.22)*f
        high=start+(v*.84+Z*u(.83,1.38))*k
        tip=high+(v*u(.43,1.11)+Z*u(-.4,.05))*k
        stem(bark,start,high,.069*f,.042*f);stem(bark,high,tip,.043*f,.012*f)
        for j in range(7):
            root=high.lerp(tip,j/6)
            height=min(root.z-z-.22,u(1.44,3.52)*f)
            tilt=side*u(-.55,.55)*f
            def strand(r):return root+tilt*r+v*(.28*sin(2.72*r)+.23*r)*f-Z*height*r
            for m in range(3):
                stem(tea,strand(m/3),strand((m+1)/3),.013*f,.008*f,4)
            baseColor=pick([tea,mint,lime,(.311,.446,.099)])
            for m in range(12):
                r=(m+.32)/12
                segment=int(3*r);q=strand(segment/3).lerp(strand((segment+1)/3),3*r-segment)
                blade(tone(baseColor,u(.75,1.18)),q,q+(side*((-1)**m)*u(.062,.188)+v*.056-Z*u(.186,.387))*f,.039*f,.38)
def lantern(p,k=1):
    p=V(p)
    def cylinder(height,depth,r,t,c):stem(c,p+Z*height*k,p+Z*(height+depth)*k,r*k,t*k,10)
    cylinder(-.26,.28,.009,.009,gold)
    cylinder(-.319,.077,.188,.101,ink)
    cylinder(-.363,.054,.149,.172,gold)
    cylinder(-.731,.381,.144,.144,paper)
    cylinder(-.793,.061,.118,.17,gold)
    cylinder(-.821,.038,.082,.093,ink)
    for i in range(8):
        q=p+az(i*.7854)*.146*k
        stem(wood,q-Z*.745*k,q-Z*.326*k,.009*k,None,4)
    for n in range(5):
        stem((.595,.049,.015),p-Z*(.797+n*.002)*k+az(n*1.257)*.023*k,p-Z*u(1.035,1.115)*k+az(n*1.257)*.04*k,.012*k,.008*k,4)
def lakebed(x,y,f=1):
    for j in range(15):
        v=az(j*2.4)
        p=V((x,y,-.454))+v*u(.14,1.17)*f
        r=u(.102,.373)*f;h=u(.026,.124)
        q=p+Z*h
        stem(tea,p-Z*.114,q,.013,None,5)
        vs=[q,q-Z*.017]+[q+az(i*pi/6)*r+Z*(.061+.036*sin(i*1.57+j)) for i in range(12)]
        add(pick([pine,tea,mint,lime]),vs,[(k,i+2,(i+1)%12+2) if k==0 else (k,(i+1)%12+2,i+2) for k in [0,1] for i in range(12)],[.61,.57]+[u(.82,1.23) for i in range(12)])
        if j%4==0:
            c=q+Z*u(.138,.33)
            stem(tea,q,c,.014,.011,5)
            for i in range(12):
                v=az(i*2.4)
                blade(rose if i<6 else (1,.712,.673),c+v*.008+Z*i*.0022,c+v*(.167 if i<6 else .088)+Z*(.078 if i<6 else .143),.065,-.32)
            nugget(gold,c+Z*.042,.057,.058,.074)

# Near-field planting, kept off the three-hole silhouette and brass rail.
group='Rain';asset='A04'
for x,y,k in [(-25.21,-17.18,.84),(-24.78,-17.46,.51),(-23.83,-17.4,.46),
 (-23.35,-16.88,.81),(-22.91,-16.56,.52),(-26.14,-17.39,1.22),(-26.65,-17.25,.89),(-18.81,-16.73,.68)]:
    edge(x,y,.01,k)
nugget(gray,(-24.63,-17.58,-.062),2.03,.784,.088,14,.09)
for i in range(45):
    p=V((u(-25.96,-23.15),u(-17.87,-17.3),-.001))
    nugget(pick([limestone,gray,bark]),p,.061,.044,.031,5)
asset='A01'
for sign in (-1,1):
    lantern((-21+sign*1.52,-16.838,3.13),1.07)
    stem(wood,(-21+sign*1.43,-16.371,2.267),(-21+sign*1.43,-16.371,2.91),.103,.128,6)
    stem(wood,(-21+sign*1.38,-16.36,2.8),(-21+sign*1.04,-16.36,2.8),.081,.086)
    for n in range(3):
        a=V((-21+sign*(1.26-.094*n),-16.361,2.35+.166*n))
        stem(wood,a+V((sign*.23,0,-.04)),a-Z*.086+V((-sign*.407,0,.439)),.049,.045,6)
stem(wood,(-22.36,-16.271,2.809),(-19.64,-16.271,2.809),.042,.042,6)
for i in range(13):
    stem(gold,(-22.17+i*.194,-16.271,2.827),(-22.08+i*.194,-16.292,2.945),.017,None,5)
asset='B04'
for x,y in [(-26.27,-7.6),(-15.2,-3.19),(-26.13,2.49),(-27.15,-16.84),(-18.11,-16.71),(-13.32,-7.31),(-26.32,-13.04)]:
    for j in range(5):
        p=V((x+u(-.38,.38),y+u(-.37,.37),-.032));height=u(2.8,5.48)
        q=p+az(u(0,6.2))*.46+Z*height
        stem(tea,p,q,.033,.019,7)
        for i in range(6):
            v=az(2.4*i+j);a=p.lerp(q,.35+.126*i)
            b=a+v*u(.41,.81)+Z*.27
            stem(tea,a,b,.016,.006,4)
            for k in range(8):
                h=a.lerp(b,.22+.107*k)
                blade(pick([tea,mint,lime]),h,h+az(k*2.4)*.217+v*.29+Z*u(-.26,.16),.048)
    for i in range(6):tuft((x+u(-.45,.45),y+u(-.36,.36),-.033),.84)
group='Blossom';asset='D08'
for x,y,f in [(2.84,-12.48,1.19),(-12.97,-4.03,1.16),(15.73,4.74,1.21),(-25.87,-13.1,.9)]:
    plum(x,y,-.073,f)
    edge(x,y,.026,f)
group='Brook';asset='D08'
for x,y,f in [(10.38,-12.42,1.16),(-8.43,-11.42,1.14),(16.28,7.32,1.13)]:
    willow(x,y,-.03,f)
for x,y in [(3.42,-6.15),(10.5,-7.21),(2.01,-8.75),(11.96,-4.44),(-5.43,-6.15),(-4.9,-9.06),(15.53,-8.72),(15.41,2.8)]:
    lakebed(x,y,1.26)
for x,y,k in [(2.26,-10.92,1.33),(10.32,-11.04,1.43),(11.75,-11.38,1.42),(12.93,-11.75,1.08),
             (-7.53,-10.81,1.1),(16.3,-11.5,1.34),(-6.62,-11.4,.9),(14.83,5.48,1.27)]:
    edge(x,y,-.176,k)
    for i in range(8):
        v=az(i*2.41)
        p=V((x,y,-.54))+v*u(.11,.83)
        h=u(.51,1.53)*k
        nugget(pick([gray,limestone,gray]),p,.39*k,.46*k,h,7,.24)
        tuft(p+Z*h*.74,.74*k,11)
group='Eaves';asset='D09'
stem(ink,(3.762,-11.9,2.221),(9.038,-11.9,2.221),.067,None,8)
for x in [3.87,8.93]:
    stem(ink,(x,-11.92,2.101),(x+(.347 if x>6 else -.347),-11.92,2.34),.111,.046,7)
for x in [4.2,8.6]:
    lantern((x,-11.51,2.09),.83)
asset='C01'
for x in [-18.7,-15.71,-12.25,-6.1,-2.64,1.46,7.06,10.3,14.61,18.26]:
    lantern((x,8.34,6.972),.94)
for x in [-7.72,-4.81,-1.82,1.08,3.88]:
    lantern((x,3.66,10.952),1.08)
asset='D06'
for i in range(6):
    a=V((6.4,3,2.969))+az(i*pi/3)*2.806
    b=V((6.4,3,2.969))+az((i+1)*pi/3)*2.806
    for k in range(12):
        p=a.lerp(b,(k+.067)/12)
        q=a.lerp(b,(k+.902)/12)
        stem(wood,p,q-Z*.258,.031,None,5)
        stem(wood,p-Z*.258,q,.031,None,5)
    stem(wood,a-Z*.255,b-Z*.255,.048,None,6)
    stem(gold,a-Z*.205,b-Z*.205,.013,None,6)
asset='H02'
for side in (-1,1):
    for i in range(5):
        x=23.4+side*(.921+i*.187);z=10.951-i*.185
        a=V((x,21.69,z))
        stem(wood,a,a+V((side*.218,0,0)),.035,None,4)
        stem(wood,a,a+Z*.185,.032,None,4)
        stem(gold,a+Z*.088,a+Z*.088+V((side*.081,0,0)),.016,None,4)
    lantern((23.4+side*2.371,21.5,11.218),.91)
    edge(26.29,23.14+side*.347,8.094,.62)
group='Crags';asset='G04'
for x in [-8.71,9.53]:
    for y in [-2.81,2.75]:
        edge(x,y,-.038,1.19)
        for i in range(12):
            p=V((x+u(-1.06,1.06),y+u(-.36,.36),-.826))
            nugget(gray,p,.438,.51,u(.96,1.79),6,.24)
for x,y,h in [(-8.65,2.86,.12),(9.41,-2.85,.09),(2.06,10.68,2.52),(-2.6,11.43,1.1),(12.6,6.4,.26)]:
    nugget(gray,(x,y,h-6.21),1.56,1.41,6.71,8)
    plum(x,y,h,.926)
group='PineGarden';asset='I02'
for side in (-1,1):
    for x,y in [(4.71,31.5),(7.02,65.08),(6.419,74.25)]:
        edge(23.4+side*x,y,8.077,1.16)
    for i in range(6):
        x=23.4+side*u(2.83,4.3);y=36.63+i*4.55
        nugget(gray,(x,y,3.023),1.92,2.84,u(4.75,6.21),9)
        nugget(tea,(x,y,7.61),1.044,1.32,.73,8)
group='Lanterns';asset='E03'
for side in (-1,1):
    plum(5.66*side,-2.422,-.08,.971)
    for y in (-5.12,-3.12,-1.12,.88,2.88,4.88):lantern((side*2.844,y,3.018),.797)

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
mat=bpy.data.materials.new('M7 Garden wash');mat.use_nodes=True
nodes=mat.node_tree.nodes
attr=nodes.new('ShaderNodeVertexColor');attr.layer_name='Wash'
mat.node_tree.links.new(attr.outputs[0],nodes.get('Principled BSDF').inputs['Base Color'])
inv=[];sets=defaultdict(list)
for (group,id),(verts,faces,tints) in trees.items():
    if group not in bpy.data.collections:
        col=bpy.data.collections.new(group);s.collection.children.link(col)
        target={'Crags':'04 Valley','Lanterns':'03 Night'}.get(group,'02 Summit')
        bpy.data.scenes[target].collection.children.link(col)
    name=f'SM_C8_M7_{id}_{group}';m=bpy.data.meshes.new(name)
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
    data['geometry'].append(e);inv.append(dict(**e,triangles=len(m.polygons),asset=id))
bpy.context.view_layer.update()
for group,objs in sets.items():
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:o.select_set(True)
    bpy.context.view_layer.objects.active=objs[0]
    assert len(bpy.context.selected_objects)==len(objs)
    print(group,sum(len(o.data.polygons) for o in objs),flush=True)
    assert 'FINISHED' in bpy.ops.export_scene.fbx(filepath=str(out/(group+'.fbx')),object_types={'MESH'},use_selection=True,axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,mesh_smooth_type='FACE',use_tspace=True,use_custom_props=False,bake_anim=False,path_mode='STRIP',colors_type='SRGB')
for c in s.view_layers[0].layer_collection.children:c.exclude=unhide.get(c.name,c.name in ('Crags','PineGarden','Lanterns'))
bpy.ops.object.select_all(action='DESELECT')
bpy.ops.wm.save_as_mainfile(filepath=str(d/'Garden_V5_M7.blend'),compress=True)
(out/'GardenM7.json').write_text(json.dumps(data,separators=(',',':')))
(d/'Inventory.json').write_text(json.dumps(dict(base=sha(src/'Garden_V5_M6.blend'),meshes=inv),indent=2))
deps=[out/(g+'.fbx') for g in sets]+[out/'GardenM7.json',out/'Views.json']
(out/'Hashes.json').write_text(json.dumps(dict(files=[dict(name=p.name,hash=sha(p)) for p in deps]),indent=2))
