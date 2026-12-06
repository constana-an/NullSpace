"""Two compact snow-banked slate flanks, hidden-room skyline replacement for the first Gate view.
Origin is on the courtyard side of the box, chosen scene placements are in the Unity review manifest."""
import sys, math, random, json
from pathlib import Path
import bpy,bmesh
from mathutils import Vector

dest=Path(sys.argv[sys.argv.index("--")+1]).resolve()
dest.mkdir(exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.unit_settings.system="METRIC"
def color(h):
    def srgb(c): return c/12.92 if c<.04045 else ((c+.055)/1.055)**2.4
    return tuple(srgb(int(h[i:i+2],16)/255) for i in (0,2,4))+(1,)
def mat(name,h):
    m=bpy.data.materials.new(name);m.diffuse_color=color(h)
    n=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    n.inputs['Base Color'].default_value=m.diffuse_color
    n.inputs['Roughness'].default_value=.9
    return m
materials=[mat('M_SGF_slate','4A384F'),mat('M_SGF_slate_light','63495F'),mat('M_SGF_snow_umbra','766078'),mat('M_SGF_snow','916C87')]
report={}
for side,crest in [('West',[.76,1.43,2.12,2.67,2.82,3.70,4.18,3.10,3.40,4.22,3.58,3.82,3.39,3.76,3.45,2.50,1.6,1.2,.60]),
                   ('East',[.54,1.6,2.22,2.79,3.33,3.05,3.59,3.91,3.45,3.90,4.05,3.60,3.43,3.62,3.24,2.90,1.9,1.1,.55])]:
    n=len(crest); sign=-1 if side=='West' else 1
    rng=random.Random(77 if side=='West' else 332)
    depth=(-3.2,-2.55,-1.35,-.23,.62,1.56,2.18,2.82,3.3)
    factors=(.12,.32,.68,1,.91,.63,.42,.22,.12)
    verts=[];faces=[];slots=[]
    def tri(a,b,c,m): faces.append((a,b,c)); slots.append(m)
    def cell(a,b,c,d,s,f):
        if f: tri(a,b,d,s);tri(b,c,d,s)
        else: tri(a,b,c,s);tri(a,c,d,s)
    for j,(z,f) in enumerate(zip(depth,factors)):
        for i,g in enumerate(crest):
            u=(-10.35+20.7*i/(n-1))+.13*math.sin(i*1.72+j*.81) if 0<i<n-1 else (-10.35 if i==0 else 10.35)
            alt=f*g-.17+(.12*math.sin(i*1.85+j*1.11) if 0<j<len(depth)-1 else 0)
            verts.append((sign*u,z+.16*math.sin(i*.95),alt))
    for j in range(len(depth)-1):
        for i in range(n-1):
            a=j*n+i;b=a+1;c=b+n;d=a+n
            height=(verts[a][2]+verts[b][2]+verts[c][2]+verts[d][2])*.25
            snow=height>1.46 and (j>=2 or (i+j*3)%7==0)
            slot=(3 if (i*7+j*3)%11>3 else 2) if snow else (0 if (i*5+j*3)%9>2 else 1)
            cell(a,b,c,d,slot,(i+j)%2)
    rim=list(range(n))+[j*n+n-1 for j in range(1,len(depth))]+list(range(len(depth)*n-2,(len(depth)-1)*n-1,-1))+[j*n for j in range(len(depth)-2,0,-1)]
    first=len(verts)
    verts.extend((verts[i][0],verts[i][1],-.95+.04*math.sin(i)) for i in rim)
    center=len(verts);verts.append((0,0,-.99))
    for k,a in enumerate(rim):
        h=(k+1)%len(rim)
        cell(a,rim[h],first+h,first+k,0,k%2)
        tri(first+h,center,first+k,0)
    name='SM_SGF_GateFlank_'+side
    mesh=bpy.data.meshes.new(name);mesh.from_pydata(verts,[],faces);mesh.update()
    o=bpy.data.objects.new(name,mesh);sc.collection.objects.link(o)
    for m in materials: mesh.materials.append(m)
    for p,s in zip(mesh.polygons,slots):p.material_index=s
    bm=bmesh.new();bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    assert all(e.is_manifold for e in bm.edges)
    assert min(f.calc_area() for f in bm.faces)>.001
    bm.to_mesh(mesh);bm.free()
    bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
    bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(island_margin=.023)
    bpy.ops.object.mode_set(mode='OBJECT')
    o.asset_mark();o["usage"]='Mid-distance authored visual. Never add collision or hide an actual room.'
    tr=len(mesh.polygons)
    p=dest/(name+'.fbx')
    bpy.ops.export_scene.fbx(filepath=str(p),use_selection=True,object_types={'MESH'},use_triangles=True,
      axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,bake_anim=False)
    old=set(bpy.data.objects);bpy.ops.import_scene.fbx(filepath=str(p));new=set(bpy.data.objects)-old
    assert len(new)==1
    rt=new.pop();rt.data.calc_loop_triangles()
    assert len(rt.data.loop_triangles)==tr
    assert all(abs(a-b)<.001 for a,b in zip(sorted(o.dimensions),sorted(rt.dimensions)))
    report[name]={'triangles':tr,'dimensions_WDH':list(o.dimensions),'usage':o["usage"]}
    bpy.data.objects.remove(rt,do_unlink=True)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(dest/'SnowInn_GateFlanks.blend'))
(dest/'RoundtripQA.json').write_text(json.dumps(report,indent=2))
