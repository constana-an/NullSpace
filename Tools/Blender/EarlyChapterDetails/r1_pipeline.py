"""返修共用 UV、贴图、着色与导出；不依赖其它章节的打包脚本。"""
from math import sin,cos,pi,tau,sqrt
from pathlib import Path
import json, random, sys
import bpy, bmesh, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

# 平涂槽沿用原陶鸟颜色；其余章按章使用独立工艺材质。
PAL={
'ArtNavy':('20243A',0,.79),'ArtIvory':('F5F0E7',0,.82),'ArtSalmon':('F0B5A4',0,.82),
'ArtPeach':('E9A08E',0,.82),'ArtMid':('20243A',0,.82),
'ComicInk':('1D1B20',0,.96),'ComicTeal':('3E9E9A',0,.95),'ComicNavy':('27406F',0,.95),
'ComicOchre':('E3A94B',0,.96),'ComicCream':('F3E6C4',0,.95),'ComicLeaf':('6FAE4E',0,.96),
'ComicLeafShade':('588B49',0,.96),'ComicOchreShade':('D99A4E',0,.96),
'SchoolSteel':('648B72',0,.44),'SchoolEnamel':('E2DFCF',0,.35),'SchoolAlu':('C4C7C7',1,.43),
'SchoolRubber':('3B4032',0,.82),'SchoolDesk':('AC8355',0,.62),'SchoolSage':('576047',0,.83),
'SchoolFibre':('AB925F',0,.83),'SchoolBinding':('6C5942',0,.83),
'StoneLight':('CEC4AE',0,.64),'StoneMid':('A89D87',0,.74),'StoneDark':('4D4A41',0,.47),
'StoneAsh':('C9BEA8',0,.67),'BoulleeBrass':('F4E4AD',1,.36),
'ArchivePaper':('D8C6A1',0,.71),'ArchiveDrawing':('DED0A9',0,.72),'ArchiveCover':('69604B',0,.72),
}
P=None; PREFIX=None; TX=None; MATERIALS={}
def configure(path,prefix):
    global P,PREFIX,TX
    P=path;PREFIX=prefix;TX=P/'R1Textures';TX.mkdir(exist_ok=True)
def rgb(key):
    return tuple(int(PAL[key][0][i:i+2],16)/255 for i in (0,2,4))
def lin(c):
    return c/12.92 if c<.04045 else ((c+.055)/1.055)**2.4
def save_map(path,array):
    h,w=array.shape[:2]
    im=bpy.data.images.new(path.stem,w,h,alpha=True,float_buffer=False,is_data=True)
    im.pixels.foreach_set(np.ascontiguousarray(array,dtype=np.float32).ravel())
    im.filepath_raw=str(path);im.file_format='PNG';im.save();bpy.data.images.remove(im)
def maps(key):
    out=TX/f'T_{PREFIX}R1_{key}_Color.png'
    rough=TX/f'T_{PREFIX}R1_{key}_Roughness.png'
    if out.exists() and rough.exists(): return out,rough
    S=512; yy,xx=np.mgrid[:S,:S]/float(S)
    rng=np.random.default_rng(sum(ord(c)*i for i,c in enumerate(key,1)))
    def noise(n):
        a=rng.random((n,n)); t=xx*n; u=yy*n
        i=t.astype(int)%n; j=u.astype(int)%n
        p=t%1; q=u%1; p=p*p*(3-2*p);q=q*q*(3-2*q)
        return (a[j,i]*(1-p)+a[j,(i+1)%n]*p)*(1-q)+(a[(j+1)%n,i]*(1-p)+a[(j+1)%n,(i+1)%n]*p)*q
    broad=noise(6)-.5; fine=noise(35)-.5; tiny=rng.random((S,S))-.5
    base=np.broadcast_to(rgb(key),(S,S,3)).copy()
    r=PAL[key][2]+.22*broad+.10*fine
    if key.startswith('Stone'):
        pits=np.clip((.18-noise(155))*3,0,.33)
        freckles=(noise(74)>.82)*.045
        base*= (1+.17*broad+.095*fine-.21*pits+freckles+.033*tiny)[...,None]
        r+=.25*pits+.09*fine
    elif key in ('SchoolSage','SchoolBinding','ArchiveCover'):
        u=xx*112; v=yy*112
        warp=np.sin(tau*u)*(.55+.45*np.cos(pi*np.floor(v)))
        weft=np.sin(tau*v)*(.55+.45*np.cos(pi*np.floor(u)+pi))
        weave=(warp+weft)*.5
        base*=(1+.13*weave+.14*broad+.09*fine+.04*tiny)[...,None];r+=.13*weave
    elif key=='SchoolFibre':
        straw=(np.sin(tau*(xx*57+.19*noise(7)))*.52+np.sin(tau*(xx*101+.19*fine))*.25)
        base*=(1+.23*straw+.25*broad+.08*tiny)[...,None]
        r+=.14*straw+.10*fine
    elif key=='SchoolDesk':
        grain=np.sin(tau*(yy*33+noise(5)*1.1+fine*.15))
        grain2=np.sin(tau*(yy*77+noise(5)*2.8))
        base*= (1+.10*grain+.055*grain2+.20*broad+.05*tiny)[...,None];r+=.095*grain
    elif key in ('SchoolSteel','SchoolEnamel'):
        chip=(noise(24)>.77)&(noise(69)>.66)
        halo=(noise(24)>.73)&(noise(69)>.60)
        base*= (1+.12*broad+.045*fine)[...,None]
        base[halo]=.70*base[halo]+.30*np.array((.32,.31,.29))
        base[chip]=np.array((.37,.36,.32))*(1+.28*fine[chip][:,None])
        r[chip]=.69
    elif key in ('SchoolAlu','BoulleeBrass'):
        brush=(np.sin(tau*(yy*190+.33*noise(13)))*.055+.08*fine)
        base*=(1+brush+.10*broad)[...,None];r+=brush*1.6
        for _ in range(34):
            x,y=rng.random(2); length=rng.uniform(.015,.27)
            st=(np.abs(yy-y)<rng.uniform(.0012,.0028))&(np.abs(xx-x)<length)
            base[st]*=.86;r[st]+=.15
    elif key.startswith('Archive'):
        base*=(1+.22*broad+.07*fine+.047*tiny)[...,None]
        if key=='ArchiveDrawing':
            # 无字图纸：同心穹顶弧线、两翼平面、基准线和剖切细线。
            dist=np.sqrt((xx-.50)**2+(yy-.45)**2)
            ink=(((abs(dist-.22)<.0018)|(abs(dist-.243)<.0018)|(abs(dist-.095)<.0014))&(yy>=.45))
            ink|=((abs(yy-.45)<.0028)&(abs(xx-.50)<.26))
            for a in (-.22,-.16,-.095,.095,.16,.22):
                ink|=(abs(xx-.5-a)<.0018)&(yy>.23)&(yy<.45)
            for a in (.23,.30,.37):
                ink|=(abs(yy-a)<.0014)&(abs(xx-.50)<.22)
            base[ink]=base[ink]*.35+np.array((.24,.25,.225))*.65
    else:
        base*=(1+.08*broad+.04*fine)[...,None]
    white=np.ones((S,S,1));save_map(out,np.concatenate((np.clip(base,0,1),white),axis=2))
    save_map(rough,np.concatenate((np.repeat(np.clip(r,.12,.96)[...,None],3,axis=2),white),axis=2))
    return out,rough
def mat(key):
    name='M_'+PREFIX+'R1_'+key
    m=bpy.data.materials.get(name)
    if m: return m
    m=bpy.data.materials.new(name);m['finish']=key
    m.diffuse_color=tuple(map(lin,rgb(key)))+(1,)
    m.use_nodes=True;n=m.node_tree.nodes;l=m.node_tree.links
    sh=next(a for a in n if a.type=='BSDF_PRINCIPLED')
    sh.inputs['Base Color'].default_value=m.diffuse_color
    sh.inputs['Metallic'].default_value=PAL[key][1]
    sh.inputs['Roughness'].default_value=PAL[key][2]
    rec={'baseColorSRGB':'#'+PAL[key][0],'smoothness':round(1-PAL[key][2],3),'metallic':PAL[key][1]}
    if key.startswith(('School','Stone','Boullee','Archive')):
        a,b=maps(key)
        for path,socket,cs in [(a,'Base Color','sRGB'),(b,'Roughness','Non-Color')]:
            im=bpy.data.images.load(str(path),check_existing=True);im.colorspace_settings.name=cs
            node=n.new('ShaderNodeTexImage');node.image=im;l.new(node.outputs['Color'],sh.inputs[socket])
        rec['baseColorSRGB']='#FFFFFF';rec['baseMap']='Textures/'+a.name
        m['roughness_source']=b.name
    MATERIALS[name]=rec
    return m
def shape_box(base,name,xyz,size,key,b=.003,rz=0):
    return base(name,xyz,size,key,b,rz)
def finish(name, wall=False):
    meshes=list(bpy.context.scene.objects)
    for o in meshes:
        if name.startswith('C3_') or name.startswith(('C4_','C5_')):
            roundpart=any(word in o.name.lower() for word in ['ceramic','pear pad','terracotta','ochre fruit','limestone vessel','turned stone','enamel loop','service cup','thermos','carry','webbing'])
            if roundpart:
                bm=bmesh.new();bm.from_mesh(o.data);bm.normal_update()
                for f in bm.faces: f.smooth=True
                for e in bm.edges:
                    if e.is_manifold and e.calc_face_angle()>0.79: e.smooth=False
                bm.to_mesh(o.data);bm.free()
    bpy.ops.object.select_all(action='SELECT');bpy.context.view_layer.objects.active=meshes[0]
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    bpy.ops.object.join();o=bpy.context.object;o.name=o.data.name='SM_'+PREFIX+'_'+name
    me=o.data
    for layer in list(me.uv_layers): me.uv_layers.remove(layer)
    bm=bmesh.new();bm.from_mesh(me);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    minz=min(v.co.z for v in bm.verts); maxz=max(v.co.z for v in bm.verts)
    midx=(min(v.co.x for v in bm.verts)+max(v.co.x for v in bm.verts))*.5
    cy=max(v.co.y for v in bm.verts) if wall else (min(v.co.y for v in bm.verts)+max(v.co.y for v in bm.verts))*.5
    if name=='C4_BroomAndPan': cy=min(v.co.y for v in bm.verts)+.14
    for v in bm.verts: v.co-=Vector((midx,cy,(minz+maxz)*.5 if wall else minz))
    bm.to_mesh(me);bm.free();me.update()
    u0=me.uv_layers.new(name='UV0')
    for f in me.polygons:
        key=me.materials[f.material_index]['finish']
        normal=f.normal
        axis=max(range(3),key=lambda i:abs(normal[i]))
        u,v=[j for j in range(3) if j!=axis]
        scale=4 if key.startswith('Stone') else 6
        if key=='ArchiveDrawing' and abs(normal.z)>.45: u,v=0,1;scale=4.05
        for i in f.loop_indices:
            co=me.vertices[me.loops[i].vertex_index].co
            u0.data[i].uv=(co[u]*scale+.5,co[v]*scale+.5)
    if name.startswith(('C1_','C2_','C3_')):
        bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.uv.smart_project(angle_limit=1.15,island_margin=0.0,correct_aspect=False,scale_to_bounds=False)
        bpy.ops.uv.pack_islands(shape_method='AABB',rotate=False,margin_method='FRACTION',margin=.003)
        bpy.ops.object.mode_set(mode='OBJECT')
    if name.startswith(('C4_','C5_')):
        u2=me.uv_layers.new(name='UV2_Lightmap');me.uv_layers.active=u2
        bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.uv.smart_project(angle_limit=1.15,island_margin=0.0,correct_aspect=False,scale_to_bounds=False)
        bpy.ops.uv.average_islands_scale()
        bpy.ops.uv.pack_islands(shape_method='AABB',rotate=False,margin_method='FRACTION',margin=5/1024)
        bpy.ops.object.mode_set(mode='OBJECT')
    me.uv_layers.active_index=0;me.uv_layers[0].active_render=True
    bm=bmesh.new();bm.from_mesh(me)
    bmesh.ops.triangulate(bm,faces=list(bm.faces),quad_method='BEAUTY',ngon_method='BEAUTY')
    bm.to_mesh(me);bm.free();me.update()
    # 32 半球射线的角点 AO，记录为原始几何上的独立数据，不污染反照率。
    if name.startswith(('C4_','C5_')):
        ao=me.color_attributes.new(name='BakedAO',type='BYTE_COLOR',domain='CORNER');me.color_attributes.active_color=ao
        verts=[v.co.copy() for v in me.vertices]
        tree=BVHTree.FromPolygons(verts,[tuple(f.vertices) for f in me.polygons],all_triangles=True)
        rng=random.Random(1230)
        for f in me.polygons:
            n=f.normal.normalized();tu=n.cross(Vector((0,0,1) if abs(n.z)<.9 else (0,1,0))).normalized();tv=n.cross(tu)
            for li in f.loop_indices:
                pos=verts[me.loops[li].vertex_index].lerp(f.center,.07)+n*.0008
                occ=0.0
                for _ in range(32):
                    a=rng.random()*tau;b=rng.random()
                    ray=n*sqrt(1-b)+sqrt(b)*(cos(a)*tu+sin(a)*tv)
                    hit=tree.ray_cast(pos,ray,.09)[3]; occ+=0 if hit is None else 1-hit/.09
                val=1-.76*occ/32;ao.data[li].color=(val,val,val,1)
    o.asset_mark();o['用途']='静止美术细节，不含碰撞、玩法或文字'
    bpy.context.scene.unit_settings.system='METRIC'
    return o
def run(props, walls):
    ex=P/'export';ex.mkdir(exist_ok=True)
    only=sys.argv[sys.argv.index('--only')+1].split(',') if '--only' in sys.argv else []
    stats=json.loads((P/'Budget.json').read_text()) if only else {}
    if only:
        MATERIALS.update(json.loads((P/'Materials.json').read_text())['materialRecipes'])
    for name,fn in props.items():
        if only and name not in only: continue
        bpy.ops.wm.read_factory_settings(use_empty=True);bpy.context.preferences.filepaths.save_version=0
        fn();o=finish(name,name in walls)
        stats[name]={'tris':len(o.data.polygons),'m':[round(d,4) for d in o.dimensions],'materials':[m.name for m in o.data.materials]}
        # FBX 只带网格/槽，用配方链接独立贴图。源文件保持相对路径。
        for im in bpy.data.images:
            if im.source=='FILE': im.filepath='//R1Textures/'+Path(im.filepath).name
        bpy.ops.wm.save_as_mainfile(filepath=str(P/f'{PREFIX}_{name}.blend'),compress=True,relative_remap=False)
        # Blend 保存后移除 FBX 不支持/不消费的贴图节点，避免 FBX 路径回指到 DCC 单独目录。
        for m in o.data.materials:
            for n in list(m.node_tree.nodes):
                if n.type=='TEX_IMAGE': m.node_tree.nodes.remove(n)
        bpy.ops.export_scene.fbx(filepath=str(ex/f'{o.name}.fbx'),use_selection=True,axis_forward='-Z',axis_up='Y',
            apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,
            use_triangles=True,mesh_smooth_type='FACE',add_leaf_bones=False,path_mode='STRIP',embed_textures=False,
            colors_type='SRGB',bake_anim=False)
    (P/'Budget.json').write_text(json.dumps(stats,indent=2)+'\n')
    (P/'Materials.json').write_text(json.dumps({'materialRecipes':MATERIALS},indent=2)+'\n')
