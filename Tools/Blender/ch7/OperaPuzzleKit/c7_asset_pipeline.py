"""Shared C7 texture, packed lightmap and FBX tools (Blender 5.2)."""
import bpy, bmesh, numpy as np, math, re, json
from pathlib import Path
from mathutils import Vector
from bpy_extras.io_utils import axis_conversion
def js(path,data): Path(path).write_text(json.dumps(data,ensure_ascii=False,indent=2)+'\n',encoding='utf8')
TILES=[('Walnut','4E2A20'),('Brass','B88C4B'),('Iron','34383A'),('Canvas','9C896B'),('Cream','D6C39B'),('CrewBlue','33495A'),('Red','853335'),('Steel','89979A'),('Oak','875932'),('Dark','1C2326'),('Glass','C0DADE'),('Cork','A08052'),('Peach','FFDAA1'),('Teal','477276'),('Black','272824'),('Ivory','E9DDC0')]
def linear(v): return v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4
def rgba(h): return tuple(linear(int(h[i:i+2],16)/255) for i in (0,2,4))+(1,)
def atlas(out):
    td=Path(out)/'Textures'; td.mkdir(exist_ok=True); N=768; side=N//4
    yy,xx=np.mgrid[:side,:side]/side; rng=np.random.default_rng(7106)
    A=np.ones((N,N,4),dtype=np.float32); Q=A.copy()
    for i,(name,h) in enumerate(TILES):
        u=(i%4)*side; v=(i//4)*side; base=np.array(rgba(h)[:3])
        wave=np.sin(xx*92+1.8*np.sin(yy*10))*.04+np.sin(xx*274+yy*9)*.027
        g=rng.normal(0,.027,(side,side))+(wave*2 if name in ('Walnut','Oak','Cork') else wave*.44)
        edge=np.minimum.reduce([xx,1-xx,yy,1-yy]); trim=np.exp(-edge*20)*.11
        alb=np.clip(base[None,None,:]*(1+g[:,:,None]*2+trim[:,:,None]),0,1)
        A[v:v+side,u:u+side,:3]=alb
        rough={'Brass':.32,'Steel':.36,'Iron':.45,'Red':.43,'Glass':.15,'Peach':.32}.get(name,.62)
        Q[v:v+side,u:u+side,:3]=(rough+g*.7+trim*.1)[:,:,None]
    imgs=[]
    for n,arr,data in [('T_C7Puzzle_Trim',A,False),('T_C7Puzzle_Roughness',Q,True)]:
        im=bpy.data.images.new(n,N,N); im.colorspace_settings.name='Non-Color' if data else 'sRGB'
        if not data:
            rgb=arr[:,:,:3]; arr[:,:,:3]=np.where(rgb<=.0031308,rgb*12.92,1.055*(rgb**(1/2.4))-.055)
        im.pixels.foreach_set(arr.reshape(-1)); im.filepath_raw=str(td/(n+'.png')); im.file_format='PNG'; im.save(); im.pack()
        imgs.append(im)
    return tuple(imgs)
def mat(name,tile,images,metal=0,alpha=1,emit=0):
    m=bpy.data.materials.new(name); shade=dict(TILES)[tile]; m.diffuse_color=rgba(shade)[:3]+(alpha,)
    m.use_nodes=True; nt=m.node_tree; p=next(n for n in nt.nodes if n.type=='BSDF_PRINCIPLED')
    p.inputs['Base Color'].default_value=rgba(shade); p.inputs['Alpha'].default_value=alpha
    p.inputs['Metallic'].default_value=metal
    for i,(im,sock) in enumerate(zip(images,['Base Color','Roughness'])):
        t=nt.nodes.new('ShaderNodeTexImage');t.image=im;t.location=(-380,-265*i)
        nt.links.new(t.outputs['Color'],p.inputs[sock])
    if emit:
        p.inputs['Emission Strength'].default_value=emit; p.inputs['Emission Color'].default_value=rgba(shade)
    m['tile']=tile; m['说明']=f'{tile}：共享反照率与粗糙度图集'
    return m
def remap_uv1(me):
    uv=me.uv_layers[0] if len(me.uv_layers) else me.uv_layers.new(name='UVMap')
    names=[x[0] for x in TILES]
    for f in me.polygons:
        m=me.materials[f.material_index] if len(me.materials)>f.material_index else None
        key=m.get('tile') if m else None
        if not key:continue
        idx=names.index(key)
        uvs=[uv.data[li].uv.copy() for li in f.loop_indices]
        for li,vec in zip(f.loop_indices,uvs):
            # Continuous object-space input, kept within the trim tile via repeat-safe inset.
            x=.5+math.atan(vec.x*2)/math.pi; y=.5+math.atan(vec.y*2)/math.pi
            uv.data[li].uv=((idx%4+.095+x*.81)/4,(idx//4+.095+y*.81)/4)
    uv.active_render=True
def lightmap(me):
    while len(me.uv_layers)>1: me.uv_layers.remove(me.uv_layers[-1])
    map2=me.uv_layers.new(name='UV2_Lightmap')
    # Each final polygon occupies its own inset cell. Project in a local orthogonal basis;
    # one uniform factor preserves each island's aspect, even for long hardware strips.
    # Pack coarse by area into power-of-two cells to preserve texel density on big faces.
    polys=sorted(me.polygons,key=lambda p:(-p.area,p.index))
    free=[(0.,0.,1.)]
    area=sum(p.area for p in polys) or 1
    for j,f in enumerate(polys):
        want=math.sqrt(max(f.area/area*.34,1/(4**12)))
        size=2**math.floor(math.log2(want))
        size=min(.25,size)
        for _ in range(20):
            options=[(s,i,x,y) for i,(x,y,s) in enumerate(free) if s>=size]
            if options: break
            size/=2
        _,fi,x0,y0=min(options)
        x,y,side=free.pop(fi)
        while side>size:
            side/=2
            free.extend([(x+side,y,side),(x,y+side,side),(x+side,y+side,side)])
        pts=[me.vertices[i].co for i in f.vertices]
        u=max((b-a for a,b in zip(pts,pts[1:]+pts[:1])),key=lambda x:x.length)
        if u.length<1e-10: continue
        u.normalize(); v=f.normal.cross(u).normalized()
        pr=[(p.dot(u),p.dot(v)) for p in pts]
        lx=min(a for a,b in pr); ly=min(b for a,b in pr)
        w=max(a for a,b in pr)-lx; h=max(b for a,b in pr)-ly
        sc=(size*.83)/max(w,h,1e-10)
        for li,(a,b) in zip(f.loop_indices,pr):
            map2.data[li].uv=(x+(size-w*sc)/2+(a-lx)*sc,y+(size-h*sc)/2+(b-ly)*sc)
    me.uv_layers.active_index=0
def prepared(obs):
    deps=bpy.context.evaluated_depsgraph_get()
    for ob in obs:
        if ob.type!='MESH':continue
        if ob.modifiers:
            nd=bpy.data.meshes.new_from_object(ob.evaluated_get(deps),preserve_all_data_layers=True,depsgraph=deps)
            nd.name=ob.name+'_Mesh'; ob.modifiers.clear(); ob.data=nd
        else: ob.data=ob.data.copy(); ob.data.name=ob.name+'_Mesh'
        remap_uv1(ob.data); lightmap(ob.data)
def bbox(obs):
    bpy.context.view_layer.update()
    pts=[o.matrix_world@v.co for o in obs if o.type=='MESH' for v in o.data.vertices]
    return [[fn(p[i] for p in pts) for i in range(3)] for fn in (min,max)]
def strip(x):return re.sub(r'\.\d{3}$','',x)
def info(obs):
    mesh=[o for o in obs if o.type=='MESH']; b=bbox(mesh)
    return dict(bounds_m=b,triangles=sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in mesh),materials=sorted({strip(m.name) for o in mesh for m in o.data.materials if m}),meshes=[strip(o.name) for o in mesh],nodes=[strip(o.name) for o in obs],min_uv_sets=min(len(o.data.uv_layers) for o in mesh))
def export_pack(out, specs):
    # Blender 5.2 的 bake_space_transform 在多层 EMPTY 链上会重复转换部分祖先。
    # 仅本次导出按 G @ local @ G^-1 共轭；同一 G 已由官方导出器烘进顶点。
    from io_scene_fbx.fbx_utils import ObjectWrapper
    original=ObjectWrapper.fbx_object_matrix
    def hierarchy_axis(self,scene_data,rest=False,local_space=False,global_space=False):
        if self.use_bake_space_transform(scene_data) and self.bdata.type in {'MESH','EMPTY'}:
            if global_space or (not local_space and not self.has_valid_parent(scene_data.objects)):
                mat=self.matrix_rest_global if rest else self.matrix_global
            else:
                mat=self.matrix_rest_local if rest else self.matrix_local
            return scene_data.settings.global_matrix @ mat @ scene_data.settings.global_matrix_inv
        return original(self,scene_data,rest=rest,local_space=local_space,global_space=global_space)
    out=Path(out); dest=out/'export';dest.mkdir(exist_ok=True); reports={}
    scene=bpy.context.scene
    for na,(root,objects) in specs.items():
        old=root.location.copy(); root.location=(0,0,0)
        bpy.context.view_layer.update()
        allobs=[root]+[o for o in objects if o!=root and o.type in {'MESH','EMPTY'}]
        for o in allobs:
            if '.' in o.name: o.name=o.name.replace('.','_V')
        a=info(allobs); p=dest/(na+'.fbx')
        bpy.ops.object.select_all(action='DESELECT')
        for o in allobs: o.hide_set(False);o.select_set(True)
        bpy.context.view_layer.objects.active=root
        ObjectWrapper.fbx_object_matrix=hierarchy_axis
        ok=bpy.ops.export_scene.fbx(filepath=str(p),use_selection=True,object_types={'EMPTY','MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,bake_space_transform=True,apply_scale_options='FBX_SCALE_UNITS',use_triangles=True,bake_anim=False,path_mode='RELATIVE',use_custom_props=True)
        ObjectWrapper.fbx_object_matrix=original
        assert 'FINISHED' in ok
        root.location=old
        re_scene=bpy.data.scenes.new('C7_FBX_回读')
        bpy.context.window.scene=re_scene
        bpy.ops.import_scene.fbx(filepath=str(p),use_custom_props=True,use_image_search=False)
        obs=list(re_scene.objects); b=info(obs)
        delta=max(abs(x-y) for j,k in zip(a['bounds_m'],b['bounds_m']) for x,y in zip(j,k))
        roots=[o for o in obs if o.type=='EMPTY' and o.parent is None]
        G=axis_conversion(to_forward='-Z',to_up='Y').to_3x3()
        root_ok=any(o.location.length<1e-5 and ((o.matrix_world.to_3x3() @ G @ Vector((0,-1,0))).normalized().dot(Vector((0,-1,0)))>.999 or (o.matrix_world.to_3x3() @ Vector((0,-1,0))).normalized().dot(Vector((0,-1,0)))>.999) for o in roots)
        good=delta<.0025 and a['triangles']==b['triangles'] and a['materials']==b['materials'] and b['min_uv_sets']>=2 and sorted(a['nodes'])==sorted(b['nodes']) and root_ok
        reports[na]={'通过':good,'误差米':delta,'轴向及根点':root_ok,'输出':b,'源':a}
        for o in obs: bpy.data.objects.remove(o,do_unlink=True)
        bpy.context.window.scene=scene;bpy.data.scenes.remove(re_scene)
        js(out/'FBX_RoundTrip.json',reports)
        if not good: print('ROUNDTRIP_MISMATCH',na,a,b,root_ok,flush=True)
    return reports
def materials_doc(out,materials):
    records={}
    for m in materials:
        mm=[n.image.name for n in m.node_tree.nodes if n.type=='TEX_IMAGE' and n.image] if m.node_tree else []
        records[m.name]={'贴图':mm,'颜色':m.get('说明','原剧院授权布景贴图。')}
    js(Path(out)/'Materials.json',{'单位':'米','材质':records})
