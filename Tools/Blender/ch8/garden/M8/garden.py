"""M8. Selective sculpt and carved joinery. Blender XYZ in metres, north +Y."""
from pathlib import Path
import bpy,bmesh,json,random,math,sys,hashlib,shutil
from mathutils import Vector as V
from math import sin,cos,pi
from collections import defaultdict
root,d=map(Path,sys.argv[-2:])
out=d/'art';out.mkdir(exist_ok=True,parents=True);(d/'review').mkdir(exist_ok=True)
src=root/'Tools/Blender/ch8/garden/M7'
base=root/'Assets/_Project/Art/GardenM7'
bpy.ops.wm.open_mainfile(filepath=str(src/'Garden_V5_M7.blend'))
bpy.context.preferences.filepaths.save_version=0
s=bpy.context.scene
data=json.loads((base/'GardenM7.json').read_text())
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
# Sculpt only unbaked meshes. Hide no old silhouettes behind new models.
from mathutils import noise
noise.seed_set(83)
for tex in (base.parent/'GardenM2').glob('*.png'):shutil.copyfile(tex,out/tex.name)
def islands(bm):
    done=set()
    for v in bm.verts:
        if v in done:continue
        stack=[v];done.add(v);vs=[]
        while stack:
            a=stack.pop();vs.append(a)
            for edge in a.link_edges:
                b=edge.other_vert(a)
                if b not in done:done.add(b);stack.append(b)
        yield vs
def uv0(m):
    uv=m.uv_layers[0]
    for face in m.polygons:
        axis=max(range(3),key=lambda k:abs(face.normal[k]))
        for idx in face.loop_indices:
            pt=m.vertices[m.loops[idx].vertex_index].co
            uv.data[idx].uv=(pt[(axis+1)%3],pt[(axis+2)%3])
def bounds(vs):
    lo,hi=[V([fn(v.co[k] for v in vs) for k in range(3)]) for fn in (min,max)]
    return (lo+hi)/2,hi-lo

changes=[]
def sculpt(e):
    name=e["name"];group=e["group"];tone=e["tone"]
    summittree=group in ('Study','Summit') and ('_H05_' in name or '_I02_' in name) and tone in ('leaf','moss')
    valleytree=group=='Stone' and tone=='moss' and '_G03_' not in name
    distant=('_SouthRange_' in name or (group=='Stone' and tone in ('karst','jade')) or
             (group in ('Mist','Summit') and tone=='inkstone'))
    stone=group in ('Brook','Crags','Rain','PineGarden','Blossom','Lanterns') and tone=='paint'
    if group=="Crags" and stone:
        m=bpy.data.objects[name].data
        for f in m.polygons:f.use_smooth=True
        changes.append(dict(name=name,group=group,old=len(m.loop_triangles),new=len(m.loop_triangles),shells=0))
        return
    if not (summittree or valleytree or distant or stone):return
    assert not e['atlas']
    o=bpy.data.objects[name];m=o.data
    bm=bmesh.new();bm.from_mesh(m)
    old=len(m.loop_triangles)
    selected=set()
    for vs in islands(bm):
        if len(vs)<8:continue
        center,span=bounds(vs)
        if stone:
            # Preserve thin willow leaves, lantern tenons and branch tubes.
            if len(vs) not in (10,12,14,16,18,20,30) or min(span)<.07:continue
            if max(len(v.link_edges) for v in vs)<5:continue
            if max(span)>.41 and min(span)>.19: selected.update(edge for v in vs for edge in v.link_edges)
        elif summittree or distant or valleytree and len(vs)>=28 and span.z<1.15:
            selected.update(edge for v in vs for edge in v.link_edges)
    if selected:
        bmesh.ops.subdivide_edges(bm,edges=list(selected),cuts=1,use_grid_fill=True,smooth=0)
        bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>3])
    cnt=0
    for vs in islands(bm):
        if len(vs)<8:continue
        center,span=bounds(vs);small=min(span)
        if stone and (small<.07 or len(vs)>350 or max(len(v.link_edges) for v in vs)<5):continue
        if valleytree and len(vs)<25:continue
        if not stone and not distant and span.z>max(span.x,span.y)*1.4:continue
        if stone and len(vs)<=20 and len(vs) not in (10,12,14,16,18,20):continue
        for v in vs:
            for f in v.link_faces:f.smooth=True
        cnt+=1
        if stone and len(vs)<=20:continue
        # Soften triangulated corners with two local relaxation steps. Keep the cliff foot.
        for step in range(2):
            target=[sum((ed.other_vert(v).co for ed in v.link_edges),V())/len(v.link_edges) for v in vs]
            for v,q in zip(vs,target):
                v.co=v.co.lerp(q,.29 if distant else .27)
        for v in vs:
            p=v.co;delta=p-center
            if distant:
                size=min(span.x,span.y)
                w=V((p.x*.32,p.y*.32,p.z*.085))
                ridge=noise.fractal(w,1,2,3)
                along=noise.noise(w+V((4,9,.62)))
                foot=min(1,max(0,(p.z+10)/12))
                delta.x+=foot*min(1.5,size*.156)*(ridge+.42*along)
                delta.y+=foot*min(1.36,size*.167)*noise.fractal(w+V((3,0,2)),1,2,3)
                delta.z+=foot*min(1.0,size*.107)*along
            else:
                w=V((p.x*5,p.y*5,p.z*7))
                tufts=noise.fractal(w,1,2,3)
                if stone:delta*=1+.088*tufts
                else:
                    delta.x*=1+.26*tufts
                    delta.y*=1+.24*tufts
                    delta.z=delta.z*1.29+.25*span.z*tufts
            v.co=center+delta
    bm.normal_update()
    bm.to_mesh(m);bm.free();m.update()
    if stone or distant or valleytree:separate(m)
    uv0(m)
    if summittree or valleytree:e["tone"]="needle"
    changes.append(dict(name=name,group=group,old=old,new=len(m.loop_triangles),shells=cnt))
    print(name,old,'->',len(m.loop_triangles),cnt,flush=True)

# Brass wire, layered redwood frames and the alternating angular returns of a fret.
group="Carved";asset="A01"
def line(c,x,y,z,x2,z2,r=.018):
    stem(c,(x,y,z),(x2,y,z2),r,None,6)
def frame(x,y,z,w,h,r,col):
    for sign in (-1,1):
        line(col,x-w,y,z+sign*h,x+w,z+sign*h,r)
        line(col,x+sign*w,y,z-h,x+sign*w,z+h,r)
def seal(x,y,z,r):
    stem(wood,(x,y+.11,z),(x,y,z),r*1.16,r*1.13,16)
    stem(gold,(x,y+.009,z),(x,y-.021,z),r,r,16)
    stem(ink,(x,y-.018,z),(x,y-.026,z),r*.879,r*.87,16)
    for i in range(8):
        t=i*pi/4;v=V((cos(t),0,sin(t)))
        a=V((x,y-.029,z))
        blade(gold,a+v*r*.08,a+v*r*.808,.125*r,.0)
    stem(gold,(x,y-.019,z),(x,y-.059,z),.153*r,.14*r,8)
def corner(x,y,z,sign,k):
    def pt(a,b):return V((x+a*sign*k,y,z-b*k))
    for r,c,h in [(.042,wood,0),(.016,gold,.082)]:
        a=pt(.025,.715-h)
        for uv in [(.21,.715-h),(.21,.515-h),(.44,.515-h),(.44,.285-h),(.685,.285-h),(.685,.01)]:
            b=pt(*uv);stem(c,a,b,r*k,None,6);a=b
    stem(wood,pt(0,.799),pt(.76,.012),.035*k,None,6)
def lintel(x,y,z,width,n):
    frame(x,y,z,width,.138,.038,wood)
    for i in range(n):
        x0=x-width+(i+.5)*2*width/n
        for side in (-1,1):
            line(gold,x0,y-.026,z+.113,x0+side*width/n*.87,z,.014)
            line(gold,x0+side*width/n*.87,y-.026,z,x0,z-.118,.014)
lintel(-21,-16.448,2.982,1.76,13)
seal(-21,-16.499,2.982,.205)
for sign in [-1,1]:
    x=-21+sign*1.487
    corner(x,-16.424,2.818,-sign,.821)
    frame(x,-16.322,1.373,.123,.92,.019,wood)
    frame(x,-16.34,1.373,.075,.82,.01,gold)
    seal(x,-16.362,1.594,.107)
asset="H02"
for sign in [-1,1]:
    x=23.4+sign*1.814
    for j in range(7):
        h=8.395+j*.379
        frame(x+sign*.328,21.751,h,.297,.179,.022,wood)
        for i in (-1,1):
            line(wood,x+.221*i,21.742,h,x,h+.148,.018)
            line(wood,x+.221*i,21.742,h,x,h-.148,.018)
        if j%2==1:seal(x,21.704,h,.066)
    # Wrap the two exposed H01 panel ends in a brass shoe and hang a jade drop.
    u0=23.4+sign*1.612
    def band(h,t,r,R,col):
        stem(col,(u0,22.125,h),(u0,22.125,h-t),r,R,12)
    line(wood,u0,22.117,9.744,u0+sign*.746,9.744,.055)
    line(gold,u0,22.068,9.752,u0+sign*.746,9.752,.012)
    line(ink,u0-sign*.078,22.112,9.757,u0-sign*.078,10.683,.041)
    band(9.806,.057,.119,.128,ink)
    band(9.751,.041,.132,.135,gold)
    band(9.712,.109,.129,.061,wood)
    band(9.608,.023,.07,.067,gold)
    band(9.586,.14,.015,.012,ink)
    band(9.452,.033,.028,.043,gold)
    band(9.421,.079,.036,.077,(.064,.308,.237))
    band(9.343,.107,.077,.021,(.091,.385,.318))
    band(9.238,.021,.028,.03,gold)
    band(9.22,.18,.021,.048,(.484,.056,.021))
    for j in range(9):
        v=az(2*pi*j/9)
        stem(gold if j%3==1 else wood,V((u0,22.125,9.215))+v*.019,V((u0,22.125,9.015+.012*cos(j*4)))+v*.053,.005,.004,5)
lintel(23.4,21.681,11.154,1.965,18)
asset="D09"
for i in range(15):
    x=6.4+(i-7)*.336
    stem(ink,(x,-11.92,2.106),(x,-11.493,2.037),.108,.103,9)
    stem(gold,(x,-11.505,2.037),(x,-11.47,2.037),.038,.042,8)
stem(wood,(3.98,-11.612,1.955),(8.84,-11.612,1.955),.052,None,6)
asset="C01"
for x,w,n in [(-14.8,4.47,26),(-2,4.44,26),(12.9,6.53,38)]:
    lintel(x,8.141,6.694,w,n)
for x in [-8.4,4.4]:
    lintel(x,3.411,10.722,1.78,12)
for x in [-7.93,3.83]:
    corner(x,3.501,10.642,1 if x<0 else -1,.844)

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
mat=bpy.data.materials.new('M8 Garden wash');mat.use_nodes=True
nodes=mat.node_tree.nodes
attr=nodes.new('ShaderNodeVertexColor');attr.layer_name='Wash'
mat.node_tree.links.new(attr.outputs[0],nodes.get('Principled BSDF').inputs['Base Color'])
inv=[];sets=defaultdict(list)
for (group,id),(verts,faces,tints) in trees.items():
    if group not in bpy.data.collections:
        col=bpy.data.collections.new(group);s.collection.children.link(col)
        target={'Crags':'04 Valley','Lanterns':'03 Night'}.get(group,'02 Summit')
        bpy.data.scenes[target].collection.children.link(col)
    name=f'SM_C8_M8_{id}_{group}';m=bpy.data.meshes.new(name)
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

for e in data['geometry']:sculpt(e)
# Treat the two tones of one pine crown as a single contact surface.
for g in ['Study','Summit']:
    parts=[bpy.data.objects[e['name']].data for e in data['geometry'] if e['group']==g and e['tone']=='needle']
    vs=[];fs=[]
    for m in parts:
        start=len(vs);vs.extend(v.co.copy() for v in m.vertices)
        fs.extend(tuple(start+i for i in f.vertices) for f in m.polygons)
    shell=bpy.data.meshes.new("crown")
    shell.from_pydata(vs,[],fs);shell.update()
    separate(shell)
    i=0
    for m in parts:
        for v in m.vertices:
            v.co=shell.vertices[i].co;i+=1
        m.update();uv0(m)
    bpy.data.meshes.remove(shell)
sets.clear()
changed={r['group'] for r in changes}|{'Carved'}
for e in data['geometry']:
    if e['group'] not in changed: continue
    o=bpy.data.objects[e['name']]
    center,_=bounds(o.data.vertices)
    e['center']=[center.x,center.z,center.y]
    sets[e['group']].append(o)
    inv.append(dict(**e,triangles=len(o.data.loop_triangles)))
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
bpy.ops.wm.save_as_mainfile(filepath=str(d/'Garden_V5_M8.blend'),compress=True)
(out/'GardenM8.json').write_text(json.dumps(data,separators=(',',':')))
(d/'Inventory.json').write_text(json.dumps(dict(base=sha(src/'Garden_V5_M7.blend'),meshes=inv,changes=changes),indent=2))
deps=[out/(g+'.fbx') for g in sets]+[out/'GardenM8.json',out/'Views.json']
(out/'Hashes.json').write_text(json.dumps(dict(files=[dict(name=p.name,hash=sha(p)) for p in deps]),indent=2))
