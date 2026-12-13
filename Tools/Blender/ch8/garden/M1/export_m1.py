"""Build M1 visual kit and level-blocking data in the Blender application."""
import bpy, json, math, csv, sys, re, collections
from mathutils import Vector
from pathlib import Path
root=Path(sys.argv[sys.argv.index('--')+1]).resolve()
base=root/'Tools/Blender/ch8/garden'
out=Path(sys.argv[sys.argv.index('--')+2]).resolve()
out.mkdir(exist_ok=True,parents=True)
bpy.ops.wm.open_mainfile(filepath=str(base/'Garden_V5_M0.blend'))
bpy.context.preferences.filepaths.save_version=0
s=bpy.context.scene
for c in bpy.data.collections:c.hide_viewport=False
for o in bpy.data.objects:o.hide_viewport=False
bpy.context.view_layer.update()
kits=collections.defaultdict(list)
boxes=[]
def box(g,name,x,y,z,w,h,d):
    assert min(w,h,d)>0
    boxes.append(dict(group=g,name=name,center=[x,y,z],size=[w,h,d]))
def V(p):return [round(p.x,5),round(p.z,5),round(p.y,5)]
def partitions(obj,zone):
    n=obj.name
    if n.startswith('B02'):return 'Slider'
    if n.startswith('F02 Moon ring'):return 'Ring'
    if n.startswith('H02 Study ring'):return 'Window'
    return {'06A':'Broken','06B':'Joined','09':'Far','10':'Summit','11':'Stone','12':'Night','13':'Outer'}.get(zone,'Garden')
def add(g,aid,col,xyz,faces):
    kits[(g,aid,col)].append((xyz,faces))
def part(g,aid,col,x,y,z,w,h,d):
    xyz=[(x+a*w/2,z+b*d/2,y+c*h/2) for c in (-1,1) for a,b in ((-1,-1),(1,-1),(1,1),(-1,1))]
    add(g,aid,col,xyz,[(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)])
for collection in bpy.data.collections:
    zone=collection.name.split(' ')[0]
    for o in collection.objects:
        if o.type!='MESH':continue
        g=partitions(o,zone)
        n=o.name.split('.')[0]
        a=n.split(' ')[0]
        if not re.fullmatch('[A-J][0-9]{2}',a):
            a={'01':'A02','02':'B04','03':'C01','04':'D04','05':'D01','06A':'D02','06B':'D03','07':'F01','08':'H01','09':'I01','10':'I02','11':'G01','12':'E02','13':'J01'}[zone]
        if n=='B01 Track':a='B01'

        if n.startswith('F02 Moon surround') or n.startswith('F03'):a='F01'
        if n=='D01 End' or n=='D01 Inlay':a='D02' if g=='Broken' else 'D01'
        col=o.data.materials[0].name.split('.')[0]
        if a=='A04':
            o.data.remesh_voxel_size=.035
            bpy.context.view_layer.objects.active=o
            bpy.ops.object.voxel_remesh()
            mod=o.modifiers.new('Limestone','DECIMATE');mod.ratio=.065
            bpy.ops.object.modifier_apply(modifier=mod.name)
        if n=='A04 Scholar':col='tile'
        if n=='A03 Path':col='clay'
        if n in ('Cloud plane','Mist sea','Sea of mist'):col='jade'
        assert not o.parent
        vs=[o.matrix_basis@p.co for p in o.data.vertices]
        if g=='Far' and (n.startswith('I01') or n in ('Finial','I04 Peak')):
            for v in vs:
                v.y-=61
                if n!='I04 Peak':
                    v.x=23.4+(v.x-23.4)*1.05
                    v.y=102+(v.y-102)*1.05
                    v.z=6+(v.z-6)*1.05
        if g=='Summit' and (n.startswith('I01') or n=='Finial'):
            for v in vs:
                v.x=23.4+(v.x-23.4)*.8
                v.y=49+(v.y-49)*.8
                v.z=8+(v.z-8)*.8
        if n in ('A02 Lime wall','Foot') and abs(o.location.x+9)<.01 and abs(o.location.y+.5)<.01:
            # Keep coping intact. Leave the width of the dock clear to the lower path.
            for v in vs:
                if v.y>0:v.y=.6
            if n=='Foot':
                part('Garden','A02','clay',-9,.14,3.7,.32,.28,.6)
                box('Garden','Foot',-9,.14,3.7,.32,.28,.6)
            else:
                part('Garden','A02','wall',-9,1.5,3.7,.28,3,.6)
                box('Garden','Jamb',-9,1.5,3.7,.28,3,.6)
                part('Garden','A02','timber',-9,2.78,2,.34,.44,2.8)
                box('Garden','Beam',-9,2.78,2,.34,.44,2.8)
        if n in ('Distant karst' ,'G01 Karst','Ridge afar'):
            # Set uneven base depths below clouds.
            for v in vs:
                if v.z<-20:v.z-=.171*len(kits[(g,a,col)])
        o.data.calc_loop_triangles()
        add(g,a,col,vs,[tuple(f.vertices) for f in o.data.loop_triangles])
        lo=Vector([min(v[j] for v in vs) for j in range(3)])
        hi=Vector([max(v[j] for v in vs) for j in range(3)])
        x,y,z=V((lo+hi)/2);w,h,d=V(hi-lo)
        if g=='Far' or n.startswith(('D05','D08','A05','A06','B04','D09','B03','D04','Sight','G02','G01','B02','F02','H02','Midrib','Crown','Bough','Ridge afar','Mist','G03','G04 Landing','E02 Landing gate','Cloud','Stone islet','I04','Outcrop')):continue
        if n.startswith(('A04','E01','I01','Trunk','D06 Landing','D06 Post','C01 post','C06 post','C01 Foot')) or len(vs)==8:
            if n.startswith('C02') or n in ['B01 Track','H03 leg','Survey brass','C03 ochre datum']:continue
            if n.startswith('D06 Landing'):w=5.5;d=5.3
            if n=='C05 Handrail':y-=.445;h=.99
            if n.startswith('D07 Foot'):continue
            if min(w,h,d)>.015:box(g,n,x,y,z,w,h,d)
# Apertures use explicit side returns and lintels. Mesh and collision remain separate.
for g,x,y,z in [('Garden',21.2,4,12),('Garden',23.4,8,22),('Night',0,0,0)]:
    for sign in (-1,1):box(g,'Jamb',x+sign*1.79,y+1.1,z,1.38,2.2,.28)
    box(g,'Lintel',x,y+2.85,z,5,1.3,.25)
box('Slider','SlidePanel',-21,1.25,-4,2.4,2.45,.13)
box('Stone','Leaf',0,-.15,0,12,.3,1.92)
for x in (-15.6,-6,3.6,13.2):box('Garden','ArchCrown',x,3.54,10,4.8,.24,3)
# Fixed sights, moving index, and opaque parts of the two poses.
part('Ring','F02','signal',21.2,2.94+4,11.76,.16,.25,.18)
part('Garden','F01','bronze',23.155,5.1,11.81,.13,.12,.22)
part('Slider','B02','bronze',-19.91,1.12,-4.109,.06,.16,.134)
part('Garden','A01','timber',-21,3.155,-17.165,4.76,.155,.325)
part('Window','H02','bronze',25.26,9.1,21.74,.08,.52,.245)
for x in (-1.6,1.6):
    part('Garden','B01','bronze',-21+x,2.76,-4,.08,.23,.14)
# Readable timber joints, slate drip edges and paired brass thresholds for M1 navigation.
for x in [-22.5,-19.5]:
    for h in (.28,2.54):part('Garden','A01','bronze',x,h,-16,.39,.1,.65)
for x in (-21,-19.4):
    part('Garden','B01','bronze',x,.025,-4.7,.23,.05,.08)
for i in range(12):
    part('Garden','A03','wall',-21,.003,-22.5+i*.85,2.35,.006,.816)
for side in (-1,1):
    for i in range(24):
        z=-.88+(i%12+.5)*.32+(i//12)*5.44
        for g,x in [('Garden',-21),('Garden',21.2)]:
            part(g,'C04','timber',x+side*1.31,(i+1)/6+.04,z,.14,.08,.32)
for i in range(17):
    part('Garden','A01','tile',-23.24+.28*i,3.19,-17.32,.17,.14,.23)
for i in range(4):
    part('Summit','I02','bronze',23.4,8.005,22.8+i*1.23,2.58,.012,.045)
for degree,tone in [(34,'timber'),(114,'timber'),(126,'timber'),(213,'timber'),(222,'timber'),(231,'timber')]:
    a=math.radians(degree)
    part('Ring','F02',tone,21.2+1.866*math.sin(a),5.1+1.866*math.cos(a),11.81,.096,.096,.09)
# Silhouette study. Overlapping mountain ridges behind the tower and the garden.
import random
rng=random.Random(804)
def ridge(g,x,z,y,rx,rz,height,tone):
    verts=[];faces=[];k=9
    for layer,(width,h) in enumerate(((1,0),(.83,.55),(.48,.89),(.23,1))):
        for j in range(k):
            t=math.tau*j/k+.19*layer
            r=width*rng.uniform(.79,1.15)
            verts.append((x+rx*(r*math.cos(t)+h*.18),z+rz*r*math.sin(t),y+height*h))
    faces.extend([tuple(reversed(range(k))),tuple(range(3*k,4*k))])
    for i in range(3):
        for j in range(k):
            a=i*k+j;b=i*k+(j+1)%k
            faces.extend([(a,b,b+k),(a,b+k,a+k)])
    add(g,'I01' if g in ('Far','Summit') else 'D04',tone,verts,faces)
for group in ['Far','Summit']:
    for i in range(19):
        x=-97+i*13;z=rng.uniform(73,91)
        if abs(x-23)<17:continue
        y=-26-rng.random()*9
        ridge(group,x,z,y,rng.uniform(9,18),rng.uniform(8,18),rng.uniform(10,33)-y,'jade' if i%3 else 'tile')
    for i in range(13):
        x=rng.uniform(-37,57)
        if abs(x-23)<10:continue
        y=-19-rng.random()*7
        ridge(group,x,rng.uniform(41,61),y,rng.uniform(6,11),rng.uniform(5,12),rng.uniform(4,14)-y,'jade')
for j in range(16):
    z=29+1.3*j
    ridge('Summit',23.4+(-1 if j%2 else 1)*rng.uniform(4,6),z,-11-j*.1,4,6,rng.uniform(15.6,18.1)+j*.1,'jade')
for j in range(18):
    ridge('Garden',rng.choice([-8.8,20.9]),rng.uniform(-15,6),-1.9-rng.random(),rng.uniform(.6,1.15),1.6,rng.uniform(2.1,2.7),'jade')
for i in range(3):
    part('Slider','B02','bronze',-21+(i-1)*.6,2.46,-4,.095,.37,.12)
for z in (-11.03,-11.23):
    part('Garden','D01','bronze',0,.01,z,2.44,.025,.042)
for z in (-4.54,-4.34):
    part('Broken','D02','bronze',.8,.41,z,2.44,.025,.042)
# Rebate overlapping coplanar surfaces on individual pieces. Preserve collision datums.
from mathutils.bvhtree import BVHTree
from mathutils.geometry import normal
def fit(group):
    points=[];tris=[];owners=[];spans=[]
    for (g,a,c),segments in sorted(kits.items()):
        if g!=group:continue
        for vs,fs in segments:
            j=len(points);points.extend(Vector(p) for p in vs)
            for face in fs:
                for t in range(1,len(face)-1):
                    tris.append((j+face[0],j+face[t],j+face[t+1]))
                    owners.append(len(spans))
            spans.append((vs,j))
    for iteration in range(35):
        tree=BVHTree.FromPolygons(points,tris,all_triangles=True)
        ns=[normal(*(points[k] for k in f)) for f in tris]
        rebates={}
        for i,face in enumerate(tris):
            a,b,c=(points[j] for j in face)
            cen=(a+b+c)/3
            for point in (cen,cen.lerp(a,.6),cen.lerp(b,.6),cen.lerp(c,.6)):
                for q,n,j,d in tree.find_nearest_range(point,.00112):
                    if owners[i]==owners[j] or ns[i].dot(ns[j])<.999:continue
                    axis=max(range(3),key=lambda k:abs(ns[i][k]))
                    sign=1 if ns[i][axis]>0 else -1
                    rebates[(max(owners[i],owners[j]),axis,sign)]=1
        print(group, iteration, len(rebates))
        if not rebates:break
        for o,axis,sign in rebates:
            vs,j=spans[o];coords=[p[axis]*sign for p in points[j:j+len(vs)]]
            width=max(coords)-min(coords)
            if width<.004:continue
            for i,u in enumerate(coords):
                points[j+i][axis]+=.00165*sign*(u-min(coords))/width
    for vs,j in spans:vs[:]=points[j:j+len(vs)]
for group in sorted(set(k[0] for k in kits)):fit(group)
# Separate modular .blend, one FBX per state. Bake mesh coordinates, keep reference pivots in manifest.
s=bpy.data.scenes.new('Garden M1')
bpy.context.window.scene=s
for old in list(bpy.data.scenes):
    if old!=s:bpy.data.scenes.remove(old)
for c in list(bpy.data.collections):bpy.data.collections.remove(c)
for obj in list(bpy.data.objects):bpy.data.objects.remove(obj,do_unlink=True)
palette={'wall':'f1ebda','clay':'bfbaa8','jade':'729887','water':'559399','tile':'394f59','bronze':'d49748','signal':'db4625','timber':'805141'}
groups=collections.defaultdict(list);counts={};entries=[]
for (g,a,c),lst in sorted(kits.items()):
    vv=[];ff=[]
    for vs,fs in lst:
        j=len(vv);vv.extend(vs);ff.extend([tuple(x+j for x in f) for f in fs])
    n='SM_C8_Proxy_'+a+'_'+c
    mesh=bpy.data.meshes.new(n);mesh.from_pydata(vv,[],ff)
    if mesh.validate(verbose=True):print('Repaired',n)
    mesh.update()
    uv=mesh.uv_layers.new(name='Planar')
    for poly in mesh.polygons:
        axis=max(range(3),key=lambda i:abs(poly.normal[i]))
        for i in poly.loop_indices:
            pt=mesh.vertices[mesh.loops[i].vertex_index].co
            uv.data[i].uv=(pt[(axis+1)%3],pt[(axis+2)%3])
    obj=bpy.data.objects.new(n,mesh)
    if g not in bpy.data.collections:
        co=bpy.data.collections.new(g);s.collection.children.link(co)
    bpy.data.collections[g].objects.link(obj)
    if g in ('Ring','Slider'):
        pivot=Vector((21.2,12,5.1) if g=='Ring' else (-21,-4,1.25))
        for v in mesh.vertices:v.co-=pivot
        obj.location=pivot
        mesh.update()
    mat=bpy.data.materials[c]
    mesh.materials.append(mat)
    groups[g].append(obj)
    counts[g]=counts.get(g,0)+sum(len(p.vertices)-2 for p in mesh.polygons)
    entries.append(dict(group=g,name=obj.name,tone=c,center=V(obj.location+Vector([.5*(max(p.co[i] for p in mesh.vertices)+min(p.co[i] for p in mesh.vertices)) for i in range(3)]))))
for g,obs in groups.items():
    bpy.ops.object.select_all(action='DESELECT')
    for ob in obs:ob.select_set(True)
    bpy.context.view_layer.objects.active=obs[0]
    assert 'FINISHED' in bpy.ops.export_scene.fbx(filepath=str(out/(g+'.fbx')),object_types={'MESH'},use_selection=True,axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,mesh_smooth_type='FACE',use_tspace=False,use_custom_props=False,bake_anim=False)
    if g in ('Joined','Summit','Stone','Night','Outer'):bpy.data.collections[g].hide_viewport=True;bpy.data.collections[g].hide_render=True
for a in bpy.context.screen.areas:
    if a.type=='VIEW_3D':
        a.spaces.active.region_3d.view_distance=62
        a.spaces.active.region_3d.view_perspective='ORTHO'
        a.spaces.active.shading.color_type='MATERIAL'
        a.spaces.active.overlay.show_overlays=False
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(out.parent/'Garden_V5_M1.blend'),compress=True)
for label,pt in [('D03 Join',[0,-.18,-6.7]),('I02 Terrace',[23.4,7.6,33]),('E02 Landing',[0,-.22,-1]),('G04 Ridge',[-11,-.35,0])]:
    assert any(b['name']==label and math.dist(b['center'],pt)<.001 for b in boxes),label
route=json.loads((base/'review/Survey.json').read_text())
# M0 ends at the edge of the last riser. Step fully onto the landing.
route['paths']['moon']['points'].append([27.8,2.8,0])
data=dict(geometry=entries,boxes=boxes,paths=[dict(id=k,scene=r['scene'],points=[dict(x=x,y=z,z=y) for x,y,z in r['points']]) for k,r in route['paths'].items()])
(out/'GardenM1.json').write_text(json.dumps(data,ensure_ascii=False,separators=(',',':')))
ids={e['name'].split('_')[3] for e in entries}
missing=[r[0] for r in csv.reader(open(root/'Documentation/GDD/c8/C8_Assets.csv')) if r[1]=='M1' and r[0] not in ids]
assert not missing,missing
for g,expected in counts.items():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(out/(g+'.fbx')))
    obs=[o for o in bpy.context.scene.objects if o.type=='MESH']
    actual=sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in obs)
    assert actual==expected,(g,expected,actual)
    assert len(obs)==len(groups[g])
assert sum(counts.values())<100000
(out.parent/'FBXCheck.json').write_text(json.dumps(dict(triangles=counts,materials=palette,objects=len(entries),boxes=len(boxes),missing=missing),indent=2))
print('C8_EXPORT_OK',counts,len(entries),len(boxes))

