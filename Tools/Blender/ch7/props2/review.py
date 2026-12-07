"""只读链接剧院原文件。对照图以及按动作帧核验空间。"""
import bpy, bmesh, math, os, json, sys, shutil
from pathlib import Path
from mathutils import Vector, Matrix
base=Path(__file__).resolve().parent
source=base.parent/'OperaReference/C7_OperaReference.blend'
dst=base/'review'/os.getenv('C7_VARIANT','');dst.mkdir(exist_ok=True,parents=True)
s=bpy.context.scene
rs=bpy.data.scenes.new('C7 第二批剧院试摆')
bpy.context.window.scene=rs
wanted=['01_GrandFoyer','02_FoyerMezzanine','03_Stalls','04_PrivateBoxes','05_Vault','06_Stage','07_SalonsAndService','08_PublicAmenities','09_StreetBeyondGate','10_EastPublicAnnex','11_SceneryStore','12_GalleryAmenities','13_CirculationFinish','90_Preview']
with bpy.data.libraries.load(str(source),link=True) as (a,b):b.collections=[n for n in wanted if n in a.collections]
refs=[c for c in b.collections if c]
with bpy.data.libraries.load(str(base.parent/'props/C7_Props.blend'),link=True) as (ka,kb):
    kb.collections=['ConductorDesk'] if 'ConductorDesk' in ka.collections else []
layout=bpy.data.collections.new('道具试摆');rs.collection.children.link(layout)
studio=bpy.data.collections.new('机位及补光');rs.collection.children.link(studio)
def make(n,data,where):
    o=bpy.data.objects.new(n,data);where.objects.link(o);return o
cam=make('玩家眼位',bpy.data.cameras.new('玩家眼位'),studio);rs.camera=cam
def area(n,color,size):
    d=bpy.data.lights.new(n,'AREA');d.color=color;d.shape='DISK';d.size=size;return make(n,d,studio)
fill=area('柔光',(1,.82,.64),1.6);rim=area('冷边',(.56,.72,1),.85)
rs.world=bpy.data.worlds.new('夜间');rs.world.use_nodes=True
rs.world.node_tree.nodes.get('Background').inputs[0].default_value=(.11,.14,.18,1)
rs.world.node_tree.nodes.get('Background').inputs[1].default_value=.30
rs.render.engine=os.getenv('C7_ENGINE','CYCLES')
if rs.render.engine=='BLENDER_WORKBENCH':
    w=rs.display.shading
    w.light='STUDIO';w.color_type='MATERIAL';w.show_shadows=True;w.show_cavity=True;w.cavity_type='BOTH';w.show_specular_highlight=True
    w.background_type='WORLD';rs.display.render_aa='FXAA'
rs.cycles.samples=int(os.environ.get('C7_SAMPLES','4'));rs.cycles.use_denoising=True;rs.render.use_persistent_data=True
rs.cycles.max_bounces=4;rs.render.resolution_x=int(os.getenv('C7_WIDTH','728'));rs.render.resolution_y=round(rs.render.resolution_x*.588);rs.render.resolution_percentage=100
rs.render.image_settings.file_format='PNG';rs.render.threads_mode='FIXED';rs.render.threads=int(os.getenv('C7_THREADS','4'))
rs.view_settings.view_transform='AgX';rs.frame_end=50
def aim(o,at):o.rotation_euler=(Vector(at)-o.location).to_track_quat('-Z','Y').to_euler()
def pose(p,at,lens,power):
    cam.location=p;aim(cam,at);cam.data.lens=lens
    fill.location=cam.location+Vector((-.47,.17,.36));aim(fill,at);fill.data.energy=power
    rim.location=Vector(at)+Vector((.65,.31,1.15));aim(rim,at);rim.data.energy=power*.62
def inst(key,pos,rz=0,sz=1):
    col=bpy.data.collections[key];root=next(x for x in col.objects if x.type=='EMPTY' and x.parent is None)
    o=make('Trial_'+key,None,layout);o.instance_type='COLLECTION';o.instance_collection=col
    o.rotation_euler.z=rz;o.scale=(sz,)*3;o.location=Vector(pos)-o.rotation_euler.to_matrix()@(root.location*sz)
    return o
def reset():
    for o in list(layout.objects):bpy.data.objects.remove(o,do_unlink=True)
def cut_mesh(o,col,cut):
    cp=o.copy();cp.data=o.data.copy();col.objects.link(cp)
    bm=bmesh.new();bm.from_mesh(cp.data)
    dead=[f for f in bm.faces if cut(o.matrix_world@f.calc_center_median())]
    bmesh.ops.delete(bm,geom=dead,context='FACES');bm.to_mesh(cp.data);bm.free()
def opening_cut(o,col,position,dims):
    cp=o.copy(); cp.data=o.data.copy();col.objects.link(cp)
    prev=set(bpy.data.objects)
    bpy.ops.mesh.primitive_cube_add(size=1,location=position)
    cube=next(x for x in bpy.data.objects if x not in prev);cube.scale=dims;cube.hide_render=True
    mo=cp.modifiers.new('审图临时舱口','BOOLEAN');mo.operation='DIFFERENCE';mo.object=cube
    dg=bpy.context.evaluated_depsgraph_get()
    cp.data=bpy.data.meshes.new_from_object(cp.evaluated_get(dg),depsgraph=dg)
    cp.modifiers.remove(mo);bpy.data.objects.remove(cube,do_unlink=True)
bbox={}; radius_floor=0
def configure(tags=(),special=None):
    target=cam.location+cam.rotation_euler.to_matrix()@Vector((0,0,-4))
    radius=max(radius_floor,float(os.getenv('C7_SET_RADIUS','20')))
    lights=sorted((o for c in refs for o in c.objects if o.type=='LIGHT'),key=lambda o:(o.location-target).length)
    lit=set(lights[:50])
    def inshot(o):
        if o.type=='LIGHT':return o in lit
        if o.type!='MESH':return False
        if o not in bbox:
            pp=[o.matrix_world@Vector(x) for x in o.bound_box]
            bbox[o]=[(min(q[i] for q in pp),max(q[i] for q in pp)) for i in range(3)]
        d=sum(max(a-k,0,k-b)**2 for k,(a,b) in zip(target,bbox[o]))
        return d<=radius*radius
    for c in list(rs.collection.children):
        if c not in (layout,studio):
            rs.collection.children.unlink(c)
            if c.library is None:
                for o in list(c.objects):
                    if o.library is None:bpy.data.objects.remove(o,do_unlink=True)
                bpy.data.collections.remove(c)
    for c in refs:
        affected=[o for o in c.objects if any(t in o.name for t in tags)]
        controlled=[o for o in c.objects if special in {'trap','prompt'} and '_BowedStageDeck_' in o.name or special=='prompt' and any(k in o.name for k in ['ApronGuard','ApronStanchionShoe','ApronFootlight']) or special=='pit' and any(k in o.name for k in ['PitMusicStandPosts','PitStandFeet','PitMusicDesk','PitDeskLight','PitSheetMusic','PitScoreMarkings']) or special=='coat' and any(k in o.name for k in ['CloakroomRackDividers','CloakroomShelf','CloakroomCoatRails','CloakroomCoatHooks','CloakroomHookBases','CoatHangers','CloakroomCoats']) or special=='gate' and any(k in o.name for k in ['CourtyardFarWall','CourtyardWallCap'])]
        if not any(inshot(o) for o in c.objects):continue
        edit=bpy.data.collections.new('只读审图替身_'+c.name);rs.collection.children.link(edit)
        for o in c.objects:
            if o in affected or not inshot(o):continue
            if o in controlled and o.type=='MESH':
                if special=='prompt':
                    if '_BowedStageDeck_' in o.name:opening_cut(o,edit,(0,42.57,.34),(1.31,.95,1.44))
                    else:opening_cut(o,edit,(0,42.54,1.03),(1.28,.60,1.20))
                elif special=='pit': cut_mesh(o,edit,lambda p:abs(p.x)<.285 and abs(p.y-42.41)<.259)
                elif special=='trap': opening_cut(o,edit,(0,45.38,.3),(2.20,2.20,1.7))
                elif special=='gate': opening_cut(o,edit,(-28.38,3.582,.602),(1.10,2.20,2.206))
                else: cut_mesh(o,edit,lambda p:-13.837<p.x<-12.923)
            else:edit.objects.link(o)
prior=base.parent/'props/review'; todo=set(filter(None,os.getenv('C7_ONLY','').split(','))); log=json.loads((dst/'Cameras.json').read_text()) if (dst/'Cameras.json').exists() else {}
def pair(n,p,at,lens,assets=(),tags=(),extra=(),power=95,special=None,older=None):
    if todo and n not in todo:return
    global radius_floor
    radius_floor=27 if n in {'c7p2_curtain','c7p2_chandelier'} else 0
    reset();pose(p,at,lens,power);configure();rs.frame_set(1)
    def draw(suffix):
        rs.render.filepath=str(dst/(n+'_'+suffix+'.png'))
        print('开始审图',n,suffix,flush=True);bpy.ops.render.render(write_still=True)
    if older is None:
        if os.getenv('C7_FORCE_BEFORE') or not (dst/(n+'_before.png')).exists():draw('before')
    else:
        if not callable(older):shutil.copyfile(prior/(older+'.png'),dst/(n+'_before.png'))
    configure(tags,special)
    for opts in assets:inst(*opts)
    if callable(older):older()
    draw('after')
    for frame,label,p1,a1,l1 in extra:
        rs.frame_set(frame);pose(p1,a1,l1,power);draw(label)
    log[n]={'眼位':p,'看向':at,'摆放':assets,'原件仅在审图隐藏':tags,'动作机位':extra}
    (dst/'Cameras.json').write_text(json.dumps(log,ensure_ascii=False,indent=2))
pair('c7p2_foyer',(0,6.42,1.60),(0,12.6,6.65),34,(('FoyerClock',(0,12.72,7.32)),),('_ClockHanger_','_Clock_','_ClockGold_','_ClockDial_','_ClockMarkers_','_ClockHands_','_ClockPivot_'),((50,'frame50',(0,7.14,1.60),(0,12.66,7.22),50),),180)
pair('c7p2_bell',(-12.80,6.39,1.60),(-12.65,7.313,1.10),35,(('ServiceBell',(-12.65,7.313,1.079)),),('_CloakroomServiceBell_','_CloakroomBellButton_'),extra=((50,'frame50',(-12.48,6.72,1.60),(-12.65,7.313,1.13),55),))
pair('c7p2_chandelier',(0,24.12,1.6),(0,28.50,8.12),27,(('Chandelier',(0,28.50,8.45)),),('_ChandelierStem_','_ChandelierBowlBoss_','_ChandelierFinial_','_ChandelierMounts_','_ChandelierBasket','_ChandelierCrown','_ChandelierCandle','_ChandelierTeardrops_'),((50,'lowered_frame50',(0,24.12,1.6),(0,28.50,2.50),32),),160)
pair('c7p2_cabinet',(3.30,44.15,2.467),(4.72,46.64,1.59),38,(('LightCabinet',(4.72,46.83,.867)),),('_StageCabinet',),((50,'frame50',(3.62,44.62,2.467),(4.72,46.65,1.60),43),),120)
pair('c7p2_vanity',(4.65,58.35,2.45),(5.02,60.60,2.27),28,tuple(('VanityMirror',(x,60.643,1.713)) for x in (3.70,5.02,6.34)),('_VanityMirrorFrame_','_VanityMirrors_','_VanityMirrorBeads_','_VanityBulbHolders_','_VanityBulbs_'))
gt=(('CourtGate',(-28.30,3.582,-.501),math.pi/2),)
gate=('CourtyardGateCrest','CourtyardGatePostFinials','CourtyardGatePiers','CourtyardGatePierCaps','CourtyardGateBars','CourtyardGateRails')
pair('c7p2_gate_inside',(-25.50,3.73,1.099),(-28.30,3.58,.665),28,gt,gate,((50,'frame50',(-25.50,3.73,1.099),(-28.30,3.58,.665),28),),special='gate')
pair('c7p2_gate_outside',(-31.35,3.50,1.099),(-28.30,3.58,.68),28,gt,gate,special='gate')
ctags=('_MainCurtain_','_CurtainTwistedTie_','_CurtainTieKnot_','_CurtainTassel','_CurtainGoldHem_','_CurtainHemButtons_')
pair('c7p2_curtain',(0,28.9,1.6),(0,42.4,4.00),30,(('MainCurtain',(0,42.88,.867)),),ctags,((50,'open_frame50',(0,28.9,1.6),(0,42.4,4),30),),165)
pair('c7p2_trap',(0,43.15,2.467),(0,45.38,.1),25,(('StageTrap',(0,45.38,.867)),),extra=((50,'above_frame50',(0,43.15,2.467),(0,45.38,-.1),25),(50,'below_frame50',(0,45.10,-.53),(.11,45.67,1.34),17)),special='trap')
pair('c7p2_prompt',(0,42.32,1.22),(0,43.49,1.41),24,(('PromptBox',(0,42.57,.867)),),power=60,special='prompt')
pair('c7p2_backstage',(9.51,56.47,2.45),(9.80,59.55,1.67),25,(('WindMachine',(8.95,59.35,.85)),('ThunderSheet',(10.60,59.70,.85))),extra=((50,'frame50',(9.51,56.47,2.45),(9.80,59.55,1.67),25),))
pair('c7p2_pit',(-1.30,41.79,-.53),(-.12,42.23,-.79),29,(('ConductorDesk',(0,42.44,-1.90),-math.pi/2),('Metronome',(-.15,42.22,-.857),-1.25)),extra=((50,'frame50',(-.84,41.82,-.53),(-.15,42.22,-.74),43),),special='pit')
pair('c7p_cloak',(-13.37,5.56,1.60),(-13.42,8.31,1.29),22,(('LockerWall_RackBay',(-13.38,10.087,0)),('Item_Tag_Patina',(-13.18,7.15,1.087),.08)),('CoatBay03',),power=45,special='coat',older='c7p_cloak_after')
pair('c7p_wing',(9.04,54.55,2.45),(10.49,50.53,1.91),20,(('StageManagerDesk_Patina',(11.24,52.58,.852),math.pi),),extra=((50,'frame50',(10.04,53.51,2.45),(11.24,52.58,1.92),36),),power=92,older='c7p_wing_after')
pair('c7p_store',(-9.23,55.87,2.45),(-6.51,58.64,1.71),20,(('SceneryWagon_Patina',(-6.55,58.60,.85),.28+math.pi),),power=60,older='c7p_store_after')
for nam,key,ds,off,peek in [('mask','Item_Mask',.43,(.18,-.115),.35),('tag','Item_Tag_Patina',.39,(.17,-.12),.35),('ticket','Item_Ticket_Patina',.38,(.17,-.14),.35),('programme','Item_Programme_Patina',.45,(.19,-.17),.35),('score','Item_Score_Patina',.48,(.19,-.2),.43),('gel','Item_Gel_Patina',.49,(.21,-.19),.43)]:
    for ispeek in ((True,False) if nam=='mask' else (True,)):
        mode='inspect' if ispeek else 'held'; n='c7p_hand_'+nam+'_'+mode
        if todo and n not in todo:continue
        radius_floor=26
        reset();rs.frame_set(1)
        pose((6.81,20.83,4.81),(-2.55,34.0,4.27),25,0);configure()
        fill.data.energy=4.1; fill.location=cam.location+Vector((-.09,.09,.17));aim(fill,cam.location+cam.rotation_euler.to_matrix()@Vector((0,0,-.35)));fill.data.size=.32
        rim.data.energy=2.23;rim.location=cam.location+Vector((.30,-.06,.16));aim(rim,cam.location+cam.rotation_euler.to_matrix()@Vector((0,0,-.3)));rim.data.size=.27
        cam.data.clip_start=.028
        basis=cam.rotation_euler.to_matrix()
        d=peek if ispeek else ds
        xx,yy=(0,-.058 if nam=='mask' else -.139 if nam in {'score','gel'} else -.12) if ispeek else off
        pos=cam.location+basis@Vector((xx,yy,-d))
        mat=basis@Matrix.Rotation(0 if ispeek else -.17,3,'Z')@Matrix(((1,0,0),(0,0,1),(0,-1,0)))
        o=inst(key,pos);o.rotation_euler=mat.to_euler()
        root=next(o for o in o.instance_collection.objects if o.type=='EMPTY' and o.parent is None)
        o.location=pos-mat@root.location
        shutil.copyfile(prior/(n+'_after.png'),dst/(n+'_before.png'))
        print('开始审图',n,'after',flush=True);rs.render.filepath=str(dst/(n+'_after.png'));bpy.ops.render.render(write_still=True)
        log[n]={'眼位':list(cam.location),'距离米':d,'道具':key}
        (dst/'Cameras.json').write_text(json.dumps(log,ensure_ascii=False,indent=2))
print('C7P2_REVIEW_DONE',flush=True)
