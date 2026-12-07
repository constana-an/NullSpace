"""C7-01 正式版：读旧生成器的建模段，修正接口后写成品并导出。"""
import pathlib, os, sys
base=pathlib.Path(__file__).resolve().parent
legacy=base/'build_opera_puzzle_kit.py'
sys.argv=sys.argv[:sys.argv.index('--')] if '--' in sys.argv else sys.argv
sys.argv += ['--',str(base.parent/'OperaReference/C7_OperaReference.blend'),str(base)]
exec(compile(legacy.read_text().split('# Non-exporting tabletop review layer.')[0],str(legacy),'exec'),globals())
import sys, os
sys.path.insert(0,str(base))
import c7_asset_pipeline as cp
images=cp.atlas(base); cache={}
def family(name):
    for key,tile in [('walnut','Walnut'),('apron','Walnut'),('oak','Oak'),('wood','Oak'),('brass','Brass'),('gold','Brass'),('iron','Iron'),('ink','CrewBlue'),('steel','Steel'),('canvas','Canvas'),('plaster','Canvas'),('stone','Cream'),('ivory','Cream'),('letter','Ivory'),('enamel','Red'),('inlay','Red'),('blue','CrewBlue'),('hemp','Cork'),('mask','Dark')]:
        if key in name.lower(): return tile
    return 'Iron'
def newmat(m):
    if m.name=='M_C7R_Sky':
        m.name='M_C7Puzzle_MoonBackdrop'
        m['说明']='原授权月夜布景，保留原贴图及 UV。'
        return m
    if m in cache: return cache[m]
    tile=family(m.name); n=m.name.replace('M_C7R_','Legacy_').replace('M_C7Puzzle_','')
    m.name=m.name+'_legacy'
    cache[m]=cp.mat('M_C7Puzzle_'+n,tile,images,metal=.62 if tile in ('Brass','Iron','Steel') else 0)
    return cache[m]
for o in list(R['fly'][1].objects):
    if o.name.startswith(('FlyConsole_Title','FlyConsole_HOLD','FlyConsole_REVEAL')):
        bpy.data.objects.remove(o,do_unlink=True)
    elif o.name.startswith(('FlyConsole_Nameplate','FlyConsole_Label')):
        ishead=o.name.startswith('FlyConsole_Nameplate')
        o['text_area_m']=[.52,.043] if ishead else [.175,.042]
        o['text_key']='c7.fly.station' if ishead else ('c7.fly.hold' if o.location.x<0 else 'c7.fly.reveal')
        o.name='FlyConsole_BlankPlate_'+('Station' if ishead else ('Hold' if o.location.x<0 else 'Reveal'))
for obj in list(R['fly'][0].all_objects)+list(R['moon'][0].all_objects):
    if obj.name.startswith('PIVOT_'):
        obj.name=obj.name[6:]+'_Pivot'
    elif obj.parent and '_Pivot' in obj.parent.name and obj.type=='MESH':
        obj.name=obj.name+'_Move'
# 2.2 m square aperture; closest metal surfaces start at 1.10 m.
# The plinth starts at z=0, ends outside x=±1.1; there is no protruding threshold.
option=os.environ.get('C7_DOOR_OPTION','B').upper()
assert option in ('A','B')
def clean(c):
    for o in list(c.objects): bpy.data.objects.remove(o,do_unlink=True)
def square_frame(v,k,r,opt,mats,proposal=True):
    w,br,ir,rd=mats
    for sig in (-1,1):
        x=1.262*sig
        box('Connect_SquareJamb',v,r,(x,0,1.10),(.324,.34,2.20),w,.016)
        box('Connect_OutsideFoot',v,r,(1.282*sig,0,.075),(.352,.407,.146),w,.015)
        for y in (-.182,.182):
            box('Connect_RecognitionStripe',v,r,(1.201*sig,y,1.12),(.087,.03,1.91),rd,.008)
            box('Connect_JambBead',v,r,(1.124*sig,y,1.12),(.041,.032,1.924),br,.005)
            for z in (.31,1.87):bolt('Connect_JambPin',v,r,(1.344*sig,math.copysign(.177,y),z),br,.018)
        if proposal: box('COL_SquareJamb',k,r,(x,0,1.10),(.324,.34,2.2),None,0)
    box('Connect_FlushSill',v,r,(0,0,-.020),(2.244,.359,.04),ir,.004)
    if opt=='A':
        path=[(-1.10,2.2),(1.10,2.2)]+[(1.1*math.cos(i*math.pi/28),2.2+1.1*math.sin(i*math.pi/28)) for i in range(1,28)]
        extr('Connect_SemicircleFill',v,r,path,.226,w,0,.005)
        arch('Connect_ArchCasing',v,r,1.10,1.423,2.2,2.191,.341,w,0,N=28)
        for y in (-.176,.176):
            arch('Connect_ArchBrass',v,r,1.129,1.172,2.2,2.198,.039,br,y,N=28)
            arch('Connect_ArchRed',v,r,1.207,1.29,2.2,2.198,.041,rd,y,N=28)
        crest=2.53
    else:
        box('Connect_SquareLintel',v,r,(0,0,2.313),(2.848,.341,.225),w,.012)
        for y in (-.182,.182):
            box('Connect_LintelBead',v,r,(0,y,2.227),(2.275,.036,.045),br,.006)
            box('Connect_LintelRed',v,r,(0,y,2.318),(2.41,.041,.077),rd,.007)
        # Decorative flattened curve above the load-bearing lintel.
        def shaped(rad,a):return (rad*math.cos(a),2.423+rad*.37*math.sin(a))
        panel=[shaped(1.12,i*math.pi/34) for i in range(35)]+[(-1.12,2.38),(1.12,2.38)]
        extr('Connect_PedimentInfill',v,r,panel,.269,w,0,.004)
        for rr,rr2,y,ma in ((1.096,1.416,0,w),(1.135,1.18,-.18,br),(1.135,1.18,.18,br)):
            path=[shaped(rr2,i*math.pi/34) for i in range(35)]+[shaped(rr,i*math.pi/34) for i in range(34,-1,-1)]
            extr('Connect_Pediment',v,r,path,.30 if y==0 else .032,ma,y,.009 if y==0 else .003)
        crest=2.64
    if proposal: box('COL_SquareHeader',k,r,(0,0,2.32),(2.2,.341,.24),None,0)
    for y in (-.204,.204):
        box('Connect_Crest',v,r,(0,math.copysign(.178,y),crest),(.30,.116,.195),w,.009)
        mark('Connect_Crescent',v,r,0,math.copysign(.239,y),crest,.083,y>0,br)
for key in ('stage','high'):
    cc,v,k,r=R[key];clean(v);clean(k)
    square_frame(v,k,r,option,(walnut,brass,iron,red))
    r['clear_width_m']=2.20; r['clear_height_m']=2.20; r['door_option']=option
    for a in cc.objects:
        if 'ConnectPlane' in a.name: a.location.z=0
for kk in ('open','false','fly'):
    for ob in R[kk][1].objects:
        if ob.name.startswith(('Flat_CrescentCue','FlyConsole_HoldBar','FlyConsole_MatchingMoon','SM_11_ScenerySpareFlatPaintedArch')):
            ob.location.y+=.014
for kk,(cc,v,k,r) in R.items():
    k.name='PROPOSAL_COL_'+cc.name
    for o in v.objects:
        if o.type!='MESH':continue
        for i,m in enumerate(list(o.data.materials)):
            if m: o.data.materials[i]=newmat(brass if o.name.startswith('FlyConsole_EnamelGrip') else m)
    cp.prepared(list(v.objects))
s.frame_set(1); bpy.context.view_layer.update()
def record(o,r):
    ot=r.matrix_world.inverted()@o.matrix_world
    return {'部件':o.name,'中心':[round(v,4) for v in ot.translation],'尺寸':[round(max(p[i] for p in o.bound_box)-min(p[i] for p in o.bound_box),4) for i in range(3)],'随动':o.parent.name if o.parent!=r else None}
cp.js(base/'collision_proposal.json',{'说明':'仅供关卡 JSON 和生成器参考，不进 FBX。坐标为 Blender ROOT 局部，米，-Y 向前。','资产':{cc.name:[record(o,r) for o in k.objects] for cc,v,k,r in R.values()}})
specs={'SM_'+cc.name:(r,list(v.objects)+[o for o in cc.objects if o.type=='EMPTY']) for cc,v,k,r in R.values()}
materials={m for cc,v,k,r in R.values() for o in v.objects if o.type=='MESH' for m in o.data.materials if m}
cp.materials_doc(base,materials)
# Clean unused legacy materials and packed images to keep two trim maps plus the original moon.
for m in list(bpy.data.materials):
    if m.users==0: bpy.data.materials.remove(m)
for im in list(bpy.data.images):
    if im.users==0: bpy.data.images.remove(im)
bpy.ops.file.pack_all()
for screen in bpy.data.screens:
    for a in screen.areas:
        if a.type=='VIEW_3D':
            a.spaces.active.shading.color_type='MATERIAL'
            a.spaces.active.region_3d.view_distance=24
            a.spaces.active.region_3d.view_location=(.4,1.4,2.6)
            a.spaces.active.region_3d.view_rotation=Vector((6,-19,9)).to_track_quat('Z','Y')
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(base/'C7_OperaPuzzleKit.blend'),compress=True)
reports=cp.export_pack(base,specs)
print('KIT_EXPORT',[(k,v['通过']) for k,v in reports.items()],flush=True)
# Two geometry-only proofs with one 2.2 m witness behind the frame.
review=base/'Review_C7_01';review.mkdir(exist_ok=True)
rs=bpy.data.scenes.new('C7_门框方案');bpy.context.window.scene=rs
s=rs
rc=coll('灰模'); grmat=mat('GrayProof','8D9DA6',.5)
rim=mat('SquareWitness','79A797',.6)
ground=box('ProofFloor',rc,None,(0,0,-.075),(12,10,.1),grmat,0)
cam=link(bpy.data.objects.new('ProofCamera',bpy.data.cameras.new('ProofCamera')),rc)
cam.location=(4.7,-10.5,3.52);cam.rotation_euler=(Vector((0,0,1.6))-cam.location).to_track_quat('-Z','Y').to_euler()
cam.data.type='ORTHO';cam.data.ortho_scale=4.65;rs.camera=cam
rs.render.engine='BLENDER_WORKBENCH'; rs.display.shading.light='STUDIO';rs.display.shading.color_type='MATERIAL'
rs.display.shading.show_cavity=True; rs.display.shading.cavity_type='BOTH'
rs.render.resolution_x=945;rs.render.resolution_y=830;rs.render.resolution_percentage=100
for opt in ('A','B'):
    vc=coll('Proof_'+opt); p=empty('ProofRoot_'+opt,vc)
    square_frame(vc,None,p,opt,(grmat,grmat,grmat,grmat),False)
    for x in (-1.091,1.091): box('GaugeEdge',vc,p,(x,.195,1.10),(.016,.015,2.2),rim,0)
    for z in (.009,2.191): box('GaugeEdge',vc,p,(0,.195,z),(2.2,.015,.018),rim,0)
    rs.render.filepath=str(review/(opt+'_2p2m.png'));bpy.ops.render.render(write_still=True)
    clean(vc)
print('KIT_COMPLETE',flush=True)

