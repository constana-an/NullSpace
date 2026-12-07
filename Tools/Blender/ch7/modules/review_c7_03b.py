"""同一机位拍摄上一轮交付与 C7-03b。剧院库只建立链接。"""
import json
import math
import os
import sys
from pathlib import Path

import bpy
from mathutils import Matrix, Vector

D = Path(__file__).resolve().parent
sys.path.insert(0,str(D))
from c7_03b_common import pipeline
from rework_c7_03b import COLORS, placements

REF = D.parent/'OperaReference/C7_OperaReference.blend'
P = D.parent/'props2'
SELECT = set(os.getenv('C7_03B_VIEWS','').split(','))-set([''])
LAYOUT = json.loads((D/'placements.json').read_text())
COLORMATS = {}
COLORS_NICHE = ('NicheHeroSculpture','NicheSculptedHeads','NicheNeck','NicheSculptedDrapery',
                'NicheSleeves','NicheHands')


def look(o,t):
    o.rotation_euler = (Vector(t)-o.location).to_track_quat('-Z','Y').to_euler()


def make(sc,name,data=None):
    o = bpy.data.objects.new(name,data)
    sc.collection.objects.link(o)
    return o


def setup(name,stage=False):
    s = bpy.data.scenes.new(name)
    bpy.context.window.scene = s
    s.frame_set(1)
    s.render.engine = 'CYCLES'
    if os.getenv('C7_03B_METAL'):
        cycles = bpy.context.preferences.addons['cycles'].preferences
        cycles.compute_device_type = 'METAL'
        cycles.refresh_devices()
        for dev in cycles.devices:
            dev.use = dev.type=='METAL'
        s.cycles.device = 'GPU'
    s.cycles.samples = int(os.getenv('C7_03B_SAMPLES','10' if stage else '14'))
    s.cycles.use_denoising = True
    s.cycles.max_bounces = 5
    s.render.threads_mode = 'FIXED'
    s.render.threads = int(os.getenv('C7_03B_THREADS','4'))
    s.render.use_persistent_data = False
    s.render.image_settings.file_format = 'JPEG'
    s.render.image_settings.quality = 94
    world = bpy.data.worlds.new('蓝灰环境')
    world.use_nodes = True
    bg = next(n for n in world.node_tree.nodes if n.type=='BACKGROUND')
    bg.inputs[0].default_value = (.115,.128,.15,1)
    bg.inputs[1].default_value = .36
    s.world = world
    s.camera = make(s,'审图机位',bpy.data.cameras.new('审图机位'))
    s.camera.data.clip_start = .015
    return s


def attach_reference(scene, omitted=()):
    wanted = ('01_GrandFoyer','02_FoyerMezzanine','03_Stalls','04_PrivateBoxes','05_Vault','06_Stage',
              '07_SalonsAndService','08_PublicAmenities','09_StreetBeyondGate','10_EastPublicAnnex',
              '11_SceneryStore','12_GalleryAmenities','13_CirculationFinish','90_Preview')
    sectors = (('01','02','90') if scene.name=='c7m_statue' else
               ('03','04','05','06','13','90') if scene.name in ('c7m_stalls','c7p_hand_mask_held') else
               ('08','90'))
    with bpy.data.libraries.load(str(REF),link=True) as (src,dst):
        dst.collections = [name for name in wanted if name in src.collections and name[:2] in sectors]
        dst.worlds = [name for name in src.worlds if name=='Opera house late evening']
    for col in dst.collections:
        linked = bpy.data.collections.new(col.name+'｜审图')
        scene.collection.children.link(linked)
        for o in col.all_objects:
            if not any('_'+tag+'_' in o.name for tag in omitted):
                linked.objects.link(o)
    if dst.worlds:
        scene.world = dst.worlds[0]


def light(scene,name,pos,target,power,size,color=(1,.90,.78),shape='DISK'):
    data = bpy.data.lights.new(name,'AREA')
    data.energy = power
    data.shape = shape
    data.size = size
    data.color = color
    o = make(scene,name,data)
    o.location = pos
    look(o,target)


def local_tint(material,color):
    key = material,color
    if key not in COLORMATS:
        m = material.copy()
        m.name = 'Fabric｜'+color
        tree = m.node_tree
        shader = next(n for n in tree.nodes if n.type=='BSDF_PRINCIPLED')
        tex = shader.inputs['Base Color'].links[0].from_socket
        mix = tree.nodes.new('ShaderNodeMixRGB')
        mix.blend_type = 'MULTIPLY'
        mix.inputs[0].default_value = 1
        mix.inputs[2].default_value = pipeline.rgba(COLORS[color])
        tree.links.new(tex,mix.inputs[1])
        tree.links.new(mix.outputs[0],shader.inputs['Base Color'])
        COLORMATS[key] = m
    return COLORMATS[key]


def drop(s,col,at,angles=(0,0,0),*,color=None,frame=1):
    source_scene = next(sc for sc in bpy.data.scenes if sc.name=='Scene')
    window = bpy.context.window
    if frame != source_scene.frame_current:
        window.scene = source_scene
        source_scene.frame_set(frame)
        bpy.context.view_layer.update()
    root = next((o for o in col.objects if o.type=='EMPTY' and o.parent is None),None)
    if root is None:
        root = bpy.data.objects['ROOT_'+col.name.removesuffix('_VIS')]
    o = bpy.data.objects.new(col.name,None)
    s.collection.objects.link(o)
    o.location = at
    o.rotation_euler = angles
    for item in col.objects:
        if item.type!='MESH':
            continue
        t = item.matrix_local.copy()
        p = item.parent
        while p and p!=root:
            t = p.matrix_local@t
            p = p.parent
        g = make(s,item.name,item.data)
        g.parent = o
        g.matrix_basis = t
        if color:
            for slot in g.material_slots:
                if slot.material and slot.material.name=='Fabric':
                    m = local_tint(slot.material,color)
                    slot.link = 'OBJECT'
                    slot.material = m
    window.scene = s
    return o


def camera(scene,position,target,lens):
    scene.camera.location = position
    scene.camera.data.lens = lens
    look(scene.camera,target)


def render(scene,name,directory,state,sz=(960,560)):
    bpy.context.window.scene = scene
    scene.render.resolution_x,scene.render.resolution_y = sz
    scene.render.resolution_percentage = 100
    scene.render.filepath = str(directory/'review'/f'{name}_{state}_03b.jpg')
    print('出图',name,state,flush=True)
    bpy.ops.render.render(write_still=True)


def wanted(name):
    return not SELECT or name in SELECT


def stage_lamps(s,target,scale=1):
    p = Vector(target)
    for name,vec,w,size,c in (('主光',(-1.75,-1.65,1.85),140,.93,(1,.91,.79)),
                               ('补光',(1.9,-1.4,.91),70,1.22,(.72,.82,1)),
                               ('轮廓光',(.42,1.35,1.27),105,.66,(1,.80,.60))):
        light(s,name,p+Vector(vec)*scale,p,w*scale*scale,size*scale,c)


def floor(s,z):
    mat = bpy.data.materials.get('审图底板')
    if mat is None:
        mat = bpy.data.materials.new('审图底板')
        mat.diffuse_color = (.047,.052,.061,1)
        mat.use_nodes = True
        p = next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
        p.inputs['Base Color'].default_value = mat.diffuse_color
        p.inputs['Roughness'].default_value = .78
    mesh = bpy.data.meshes.new('背景地板')
    mesh.from_pydata([(-200,-200,z),(200,-200,z),(200,200,z),(-200,200,z)],[],[(0,1,2,3)])
    mesh.materials.append(mat)
    make(s,'背景地板',mesh)


def modules(state):
    c = lambda name:bpy.data.collections['SM_C7_'+name+'_LOD0']
    after = state=='after'
    placed = (placements(write=False) if after else LAYOUT)['放置']
    for n,keys in (('c7m_statue',('NicheStatue',)),('c7m_stalls',('StallSeat',)),
                   ('c7m_cloak',tuple(k for k in placed if k.startswith('HangingCoat_')))):
        if not wanted(n):
            continue
        sc = setup(n)
        omit = set(k for key in keys for row in placed[key] for k in row['原部件'])
        if n=='c7m_statue':
            omit.update(COLORS_NICHE)
            sc.view_settings.exposure = -.35
        attach_reference(sc,omit)
        for key in keys:
            rows = sorted(placed[key],key=lambda a:a['位置'][0])
            for i,entry in enumerate(rows):
                k,color,tilt = key,None,0
                if after and key.startswith('HangingCoat_'):
                    k = entry['模块']
                    color = entry['颜色']
                    tilt = entry['绕Y弧度']
                at = entry['位置'] if after else entry.get('原挂点',entry['位置'])
                drop(sc,c(k),at,(0,tilt,entry['绕Z弧度']),color=color)
        cam = LAYOUT['审图机位'][n]
        camera(sc,*cam)
        if n=='c7m_cloak':
            light(sc,'衣帽间柔光',(-13.2,8.07,2.22),(-13.4,9.97,1.45),78,1.58,(1,.877,.719))
        render(sc,n,D,state)

    for n in ('c7m_statue_raking','c7m_statue_head','c7m_stalls_close','c7m_stalls_folded','c7m_coat_variants'):
        if not wanted(n):
            continue
        sc = setup(n,True)
        if n.startswith('c7m_statue'):
            drop(sc,c('NicheStatue'),(0,0,0))
            if n.endswith('raking'):
                floor(sc,.0055)
            sc.view_settings.exposure = -.62
            light(sc,'左侧斜光',(-.79,-.39,1.62),(0,-.06,1.15),17,.27,(1,.91,.78))
            light(sc,'正面补光',(.28,-1.08,1.27),(0,0,1.14),3,.70,(.78,.85,1))
            light(sc,'右后轮廓',(.43,.32,1.64),(0,0,1.14),10,.38,(.77,.84,1))
            if n.endswith('raking'):
                target = Vector((0,-.06,1.18))
                p = target+Vector((-.25,-math.sqrt(.8**2-.42**2-.25**2),.42))
                camera(sc,p,target,34)
            else:
                camera(sc,(-.57,-.59,1.33),(-.052,-.071,1.286),79)
            render(sc,n,D,state,(720,690))
        elif n.startswith('c7m_stalls'):
            frame = 50 if n.endswith('folded') else 1
            drop(sc,c('StallSeat_Double'),(0,0,0),frame=frame)
            if frame==50:
                drop(sc,c('StallSeat'),(-1.21,.21,0),frame=frame)
            floor(sc,0)
            stage_lamps(sc,(0,0,.5))
            sc.view_settings.exposure = -.37
            if frame==50:
                camera(sc,(-.98,-2.45,1.6),(-.27,0,.56),34)
            else:
                camera(sc,(-.62,-1.99,1.60),(0,0,.53),39)
            render(sc,n,D,state)
        else:
            all_keys = ('Overcoat','Cloak','Dress')
            for i,key in enumerate(all_keys):
                for j,v in enumerate('AB'):
                    color = (('深蓝','驼色'),('墨绿','炭灰'),('深蓝','酒红'))[i][j]
                    name = 'HangingCoat_'+key+('_'+v if after else '')
                    drop(sc,c(name),((i*2+j-2.5)*.56,0,1.44),(0,math.radians((-1)**j*2) if after else 0,0),
                         color=color if after else None)
            floor(sc,.034)
            stage_lamps(sc,(0,0,.80),1.24)
            camera(sc,(.15,-3.52,1.58),(0,0,.88),36)
            render(sc,n,D,state,(1160,590))


def props(state):
    after = state=='after'
    c = lambda key:bpy.data.collections[key+'_VIS']
    for name in ('c7p2_bell','c7p2_bell_close','c7p2_bell_frame50','c7p2_tray',
                 'c7p_hand_mask_held','c7p_hand_mask_inspect','c7p_hand_tag_inspect','c7p_hand_gel_inspect'):
        if not wanted(name):
            continue
        sc = setup(name,stage=name not in ('c7p2_bell','c7p2_tray'))
        if name in ('c7p2_bell','c7p2_tray'):
            omit = ['CloakroomServiceBell','CloakroomBellButton']
            if after:
                omit += ['CloakroomCheckTray','CloakroomCheckTrayRim']
            attach_reference(sc,omit)
            drop(sc,c('ServiceBell'),(-12.65,7.313,1.079),frame=50 if name.endswith('frame50') else 1)
            if after:
                drop(sc,c('CloakroomCheckTray'),(-13.06,7.35,1.076))
            light(sc,'台面柔光',(-12.68,6.91,1.88),(-12.83,7.31,1.12),44,.52,(1,.88,.70))
            if name=='c7p2_tray':
                camera(sc,(-13.49,6.56,1.60),(-13.06,7.35,1.130),44)
            else:
                camera(sc,(-12.80,6.39,1.60),(-12.65,7.313,1.10),35)
        elif name in ('c7p2_bell_close','c7p2_bell_frame50'):
            drop(sc,c('ServiceBell'),(0,0,0),frame=50 if name.endswith('frame50') else 1)
            floor(sc,0)
            stage_lamps(sc,(0,0,.05),.23)
            camera(sc,(.27,-.31,.195),(0,0,.048),49)
        else:
            key = 'Item_Mask' if 'mask' in name else 'Item_Tag_Patina' if 'tag' in name else 'Item_Gel_Patina'
            if name.endswith('_held'):
                attach_reference(sc)
                camera(sc,(6.81,20.83,4.81),(-2.55,34,4.27),25)
                basis = sc.camera.rotation_euler.to_matrix()
                pos = sc.camera.location + basis@Vector((.127,-.083,-.43))
                mat = basis@Matrix.Rotation(-.17,3,'Z')@Matrix(((1,0,0),(0,0,1),(0,-1,0)))
                drop(sc,c(key),pos,mat.to_euler())
                stage_lamps(sc,pos,.23)
            else:
                drop(sc,c(key),(0,0,0))
                if key=='Item_Mask':
                    target = (.022,0,.041)
                    camera(sc,(.004,-.35,.073),target,42)
                elif key=='Item_Tag_Patina':
                    target = (0,0,.053)
                    camera(sc,(.021,-.35,.074),target,73)
                else:
                    target = (0,0,.141)
                    camera(sc,(.135,-.43,.235),target,36)
                stage_lamps(sc,target,.28)
        render(sc,name,P,state,(850,610))


if __name__=='__main__':
    pack,state = sys.argv[sys.argv.index('--')+1:]
    (modules if pack=='modules' else props)(state)
