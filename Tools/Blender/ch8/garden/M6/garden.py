"""Build M6 from the immutable M5 scene. Keep UV0 and world-space pivots."""
from pathlib import Path
from collections import defaultdict
import bpy,bmesh,sys,math,json,shutil,hashlib,re
root,d=map(Path,sys.argv[-2:])
source=root/'Tools/Blender/ch8/garden/M5'
art=root/'Assets/_Project/Art/GardenM5'
out=d/'art';out.mkdir(exist_ok=True,parents=True)
(d/'review').mkdir(exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(source/'Garden_V5_M5.blend'))
bpy.context.preferences.filepaths.save_version=0
scene=bpy.context.scene
data=json.loads((art/'GardenM5.json').read_text())
for tex in (art.parent/"GardenM2").glob("*.png"):shutil.copyfile(tex,out/tex.name)
shutil.copyfile(art/'Views.json',out/'Views.json')
inventory=[]
packs=defaultdict(list)
pages=defaultdict(list)
def triangles(m):return sum(len(p.vertices)-2 for p in m.polygons)
def clean(m):
    # Only exact coincident opposing faces inside the same material and visibility group.
    bm=bmesh.new();bm.from_mesh(m)
    seen={};drop=set()
    def keys(v):return tuple(round(t,5) for t in v.co)
    def visit(faces):
        k=tuple(sorted({keys(v) for face in faces for v in face.verts}))
        if k in seen and seen[k][0].normal.dot(faces[0].normal)<-.99999:
            drop.update(seen.pop(k));drop.update(faces)
        else:seen[k]=faces
    for f in bm.faces:
        visit([f])
    seen.clear()
    for edge in bm.edges:
        if not edge.is_manifold:continue
        a,b=edge.link_faces
        if a not in drop and b not in drop and len(a.verts)==len(b.verts)==3 and a.normal.dot(b.normal)>.999999:
            visit([a,b])
    if drop:bmesh.ops.delete(bm,geom=list(drop),context='FACES')
    n=len(bm.verts)
    # Do not weld contacting shells at a single edge or point.
    if drop:
        bmesh.ops.remove_doubles(bm,verts=[v for v in bm.verts if v.is_boundary],dist=1e-6)
        if any(len(e.link_faces)>2 for e in bm.edges):
            bm.free();return 0,0
        bm.to_mesh(m);m.update()
    v=n-len(bm.verts);bm.free()
    return len(drop),v
for e in data['geometry']:
    g=e['group'];o=bpy.data.objects[e['name']];m=o.data
    assert o.name in bpy.data.collections[g].objects and len(m.uv_layers)==1 and min(o.scale)>0
    before=triangles(m)
    removed,weld=clean(m)
    ids=re.findall(r'_(?!M[1-6]_)([A-J]\d\d)(?:_|$)',o.name)
    page={'Garden':'Court','Bamboo':'Lakeside','Banks':'Lakeside','Shore':'Lakeside','Turns':'Lakeside',
        'Window':'Study','Study':'Study','Outer':'Outer','Night':'Night','Stone':'Valley','Summit':'Peak','Peak':'Peak'}.get(g)
    if e['tone'] not in {'stone','wall','timber','masonry','paver','tile','lacquer','bronze','scholar','jadeleaf','rib'} or len(m.polygons)>6000:
        page=None
    if page=='Court' and ids[0][0]=='C':page='Gallery'
    if page=='Court' and ids[0][0] in 'DF':page='Bridge'
    if page:pages[page].append(o)
    e['atlas']=page or ''
    inventory.append(dict(**e,ids=ids,original=before,triangles=triangles(m),removed=removed,weld=weld,
        matrix=[list(row) for row in o.matrix_world],slots=len(m.materials)))
    packs[g].append(o)
    m.uv_layers.new(name='Lightmap',do_init=False)

# Each polygon gets a disjoint rectangle. Clamp oversize vista shells and reserve small
# islands a real footprint. Sort by height so shelf packing has a verifiable 4px gutter.
def pack(objects,res):
    faces=[]
    for o in objects:
        m=o.data;uv=m.uv_layers[1].data
        for p in m.polygons:
            pts=[m.vertices[i].co.copy() for i in p.vertices]
            edges=[v-pts[i-1] for i,v in enumerate(pts)]
            u=max(edges,key=lambda v:v.length_squared).normalized()
            v=p.normal.cross(u).normalized()
            coords=[((p1-pts[0]).dot(u),(p1-pts[0]).dot(v)) for p1 in pts]
            x,y=zip(*coords);a=min(x);b=min(y)
            w=max(x)-a;h=max(y)-b
            assert min(w,h)>0,(o.name,p.index)
            faces.append((w,h,uv,p.loop_start,[((i-a)/w,(j-b)/h) for i,j in coords]))
    def plan(rate):
        size=[(max(3,min(256,math.ceil(h*rate))),max(3,min(320,math.ceil(w*rate))),k) for k,(w,h,*_) in enumerate(faces)]
        x=y=2;row=0;rect=[]
        for h,w,i in sorted(size,reverse=True):
            if x+w>res-2:x=2;y+=row+4;row=0
            if y+h>res-2:return None
            rect.append((i,x,y,w,h))
            x+=w+4;row=max(row,h)
        return rect
    for rate in [32,28,24,20,16,12,10,8,6,4,2,1,.25]:
        rect=plan(rate)
        if rect is not None:break
    assert rect is not None,(len(faces),objects[0].name)
    for i,x,y,w,h in rect:
        _,_,uv,start,coords=faces[i]
        for j,(a,b) in enumerate(coords):uv[start+j].uv=((x+w*a)/res,(y+h*b)/res)
    return dict(edge=res,nominal=rate,charts=len(faces),gutter=4,objects=len(objects),pixels=sum(w*h for _,_,_,w,h in rect))
atlas={}
for page,obs in pages.items():
    atlas[page]=pack(obs,2048)
    print(page,atlas[page],flush=True)
for e in inventory:
    if not e['atlas']:pack([bpy.data.objects[e['name']]],2048)
for o in [o for obs in packs.values() for o in obs]:
    o.data.uv_layers.active_index=0;o.data.uv_layers[0].active_render=True
for c in scene.view_layers[0].layer_collection.children:c.exclude=False
for c in bpy.data.collections:c.hide_viewport=False
bpy.context.view_layer.update()
for g,obs in packs.items():
    bpy.ops.object.select_all(action='DESELECT')
    for o in obs:o.select_set(True)
    bpy.context.view_layer.objects.active=obs[0]
    assert len(bpy.context.selected_objects)==len(obs),g
    assert 'FINISHED' in bpy.ops.export_scene.fbx(filepath=str(out/(g+'.fbx')),object_types={'MESH'},use_selection=True,axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,mesh_smooth_type='FACE',use_tspace=True,use_custom_props=False,bake_anim=False,path_mode='STRIP')
bpy.ops.object.select_all(action='DESELECT')
for child in scene.view_layers[0].layer_collection.children:child.exclude=child.name in {'Night','Glow','Moon','Outer','Stone','Joined','Peak','Summit'}
bpy.ops.wm.save_as_mainfile(filepath=str(d/'Garden_V5_M6.blend'),compress=True)
(out/'GardenM6.json').write_text(json.dumps(data,separators=(',',':')))
(d/'Inventory.json').write_text(json.dumps(dict(atlas=atlas,meshes=inventory),indent=2))
print('M6 exported',len(inventory),sum(e['removed'] for e in inventory),sum(e['weld'] for e in inventory))
