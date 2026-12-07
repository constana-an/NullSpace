"""雪宿池厅 E3：沿用原池口及门窗边界，重新做材质、木构和视线。"""
from pathlib import Path
import sys
BASE=Path(__file__).resolve().parent
OLD=BASE.parent/'PondToMountainGate/build_pond_gate.py'
sys.argv=sys.argv[:sys.argv.index('--')]+['--',str(BASE)] if '--' in sys.argv else [*sys.argv,'--',str(BASE)]
old=OLD.read_text()
head=old[:old.index('\nbasin()\n')]
# Source function only: feature layout goes to this pack; never write the old source.
head=head.replace('0.','0.') # keep the original cut coordinates
head=head.replace('            scales=(1.0,1.0)','            scales=(2.0,2.0) if key=="Plaster" else (1.0,1.0)')
head=head.replace('        boxes(group,"POND_"+label+"_Stone",[core,rim],.008)', '''        if label=="Gallery":
            # Keep the full gameplay silhouette physically; replace the rendered solid front with an
            # under-deck post/brace system and visible lattice. No object exists outside its old bounds.
            boxes(group,"POND_GalleryMasonryFoot",[
                ((xx,yy,.21),(w-.040,depth-.035,.42),"BasaltBlue"),
                ((xx,yy,top-.14),(w-.055,depth-.048,.16),"CedarDark"),
                ((xx,yy,top-.255),(w-.039,depth-.040,.102),"CedarHoney"),
            ],.008)
            members=[]
            for x in [3.14,3.92,4.70,5.48,6.26,7.04,7.82]:
                for side in (-1,1):
                    members.append(((x,yy+side*(depth/2-.113),1.29),(.146,.166,1.855),"CedarHoney"))
                    members.append(((x,yy+side*(depth/2-.109),.457),(.182,.193,.086),"Bronze"))
            for j in range(1,24):
                x=3.15+j*.196
                members.append(((x,yy-depth/2+.133,1.17),(.056,.070,1.13),"Cedar"))
            for z in (.602,1.725):
                members.append(((5.51,yy-depth/2+.142,z),(4.73,.079,.091),"CedarDark"))
            for z in (.607,1.735):
                members.append(((3.16,5.748,z),(.087,2.224,.101),"CedarDark"))
            for y in (4.64,5.18,5.72,6.26,6.83):
                members.append(((3.16,y,1.18),(.072,.064,1.16),"Cedar"))
            boxes(group,"POND_GalleryOpenPostAndLattice",members,.004)
        else:
            boxes(group,"POND_"+label+"_Stone",[core,rim],.008)''')
exec(compile(head,str(OLD),'exec'),globals())
BASE=Path(__file__).resolve().parent
def fine_lime():
    # 512 px per 0.5 m; repeated frequencies are continuous across tile borders.
    n=512;rng=np.random.default_rng(601317)
    ky=np.fft.fftfreq(n)*n; rad=np.hypot(ky[:,None],ky[None,:])
    white=np.fft.fft2(rng.normal(size=(n,n)))
    def band(l,h):
        a=np.fft.ifft2(white*((rad>=l)&(rad<h))).real
        return np.clip(a/a.std(),-3,3)
    pix=np.clip(.838+.017*band(2,11)+.029*band(11,65)+.026*band(65,240)-.047*(band(65,240)<-1.50),0,1)
    out=np.ones((n,n,4),dtype='float32');out[:,:,:3]=pix[:,:,None]
    p=BASE/'Textures/T_E3_Lime_512.png'
    im=bpy.data.images.new(p.name,n,n,alpha=False); im.pixels.foreach_set(out.ravel())
    im.filepath_raw=str(p);im.file_format='PNG';im.save();im.pack()
    for node in materials['Plaster'].node_tree.nodes:
        if node.type=='TEX_IMAGE':node.image=im
    recipes[materials['Plaster'].name].update(baseMap='Textures/'+p.name,baseColorSRGB='#C6C0B1',emissionMultiplier=.30)
    return p
fine_lime()
recipes[materials['Lamp'].name]['emissionMultiplier']=.95
recipes[materials['CedarHoney'].name]['emissionMultiplier']=.10
# Use site-matched color trims on independent elevations.
pbr('GraniteWarm','88939A',.58,textures['VolcanicStone'],em=.08)
pbr('DeckPale','B58E66',.55,textures['Cedar'],em=.18)
pbr('CopperDark','8C642D',.44,metal=.6)
# Bring the inherited flush trim into contact with its substrate, still clear of the hatch.
b0=old[old.index('def basin():'):old.index('\nbasin()\n')]
b0=b0.replace("(.085,2.38,.0038)","(.085,2.38,.038)").replace("hy,.0033","hy,-.015").replace("(2.194,.085,.0042)","(2.194,.085,.039)").replace("1.145,.0046","1.145,-.0145")
fresh=head[head.index('def basin():'):]
for a,b in [
    ("(.085,2.38,.0038)","(.085,2.38,.038)"),("hy,.0033","hy,-.015"),
    ("(2.194,.085,.0042)","(2.194,.085,.039)"),("1.145,.0046","1.145,-.0145")
]: fresh=fresh.replace(a,b)
exec(compile(fresh,str(OLD),'exec'),globals())
basin()
scope=old[old.index('# Permanent wall openings'):old.index('\ndef mountain_ledge')]
scope=scope.replace('("Socket_POND_E","East",2.5,.8)','("Socket_POND_E","East",2.5,.9)')
scope=scope.replace('depth=normal*.248','depth=normal*.196').replace('t-b-.025,.119','t-b-.025,.079')
scope=scope.replace("if t-b > .12:","if t-b > .12:")
scope=scope.replace('posts.append((*wall_box(side,u,z,.078,.070,t-b-.022,.139),"CedarDark"))','''tags={"North": (3.03,7.03), "South": (-7.53,), "East": (.97,)}
                            if not any(abs(u-v)<.35 for v in tags.get(side,())):
                                posts.append((*wall_box(side,u,z,.078,.061,t-b-.022,.125),"CedarDark"))''')
scope=scope.replace('(-4.19,-2.62,-1.238,2.238,3.71,5.15,6.84)','(-4.43,-2.62,-1.238,2.238,3.71,5.15,6.84)')
scope=scope.replace('screen=[(b,(1.498,.178,2.2),"CedarDark")]', '''screen=[((x,5.4,3.6),(.108,.156,2.20),"CedarDark") for x in (6.555,7.947)]
    screen += [((7.25,5.4,h),(1.492,.151,.110),"CedarHoney") for h in (2.556,4.644)]
    screen += [((7.25,5.397,3.10),(1.386,.088,.115),"CedarDark")]''')
scope=scope.replace('(.130,.025,2.114)','(.055,.064,2.094)').replace('3.624),(.055','3.601),(.055').replace('5.313,3.601','5.394,3.601')
exec(compile(scope,str(OLD),'exec'),globals())
# Cap stones sit just outside each dynamic pool rectangle. The rim has no colliders.
for pool,(xl,xr,sl,nl) in [('A',(-8,-3,-3,4)),('B',(3,8,.5,4.5))]:
    trim=[]
    bounds=[(xl,xr,sl-.082,'x'),(xl,xr,nl+.079,'x'),(sl,nl,(xr+.075 if pool=='A' else xl-.075),'y')]
    for lo,hi,off,axis in bounds:
        n=round((hi-lo)/.57); span=(hi-lo)/n
        for i in range(n):
            s=lo+(i+.5)*span
            if (pool,axis)==('A','y'):continue # existing A coping stays due to reflector path
            # For A north/south, existing dark continuous caps must not be overlapped.
            if pool=='A': continue
            pos=(s,off,.892) if axis=='x' else (off,s,.892)
            dim=(span-.010,.144,.030) if axis=='x' else (.144,span-.010,.030)
            trim.append((pos,dim,'GraniteWarm' if i not in (1,5) else 'StoneEdge'))
    if trim: boxes('PondBasin','E3_Pool_'+pool+'_StoneLip',trim,.004)
# A satin stone waterline under the former A coping helps read the volume without moving the hatch.
for side in (-1,1):
    z=-3 if side<0 else 4
    lines=[]
    for i in range(10):
        x=-7.75+i*.5
        lines.append(((x,z+side*.010,.56),(.485,.016,.44),'GraniteWarm' if i%4 else 'StoneEdge'))
    boxes('PondBasin',f'E3_A_Waterline_{side}',lines,.005)

# Upper door gets a warmer inlaid threshold, while the lower front fascia is clearly darker.
strips=[]
for i in range(10):
    x=3.14+i*.527
    if x>7.91:break
    strips.append(((x,4.626,2.497),(.251,.109,.013),"DeckPale"))
boxes('PondBasin','E3_UpperDeckVisibleEdge',strips,.002)
# Hang slim lamps beyond player head clearance; no new posts in the doorway approach.
hang=[]
for x,y,z in ((-5.18,-6.22,4.02),(2.84,-6.40,3.82),(7.77,.08,4.38),(-7.84,5.25,4.37),(5.42,6.27,4.83)):
    hang += [((x,y,z+.332),(.050,.050,.258),'Bronze'),((x,y,z+.197),(.359,.365,.073),'CedarDark'),
             ((x,y,z+.040),(.242,.243,.243),'Lamp'),((x,y,z-.100),(.318,.322,.044),'CedarDark')]
    for s0 in (-1,1):
        for s1 in (-1,1):
            hang.append(((x+s0*.122,y+s1*.123,z+.040),(.031,.031,.266),'CedarHoney'))
boxes('PondGallery','E3_GalleryAndon',hang,.005)
# New beam strips meet their own brackets at four corners, outside the west low-window rays.
rails=[]
for x,y,m in [(-7.91,6.12,'CedarDark'),(-7.91,-2.33,'CedarDark'),(7.91,-5.20,'CedarDark')]:
    rails += [((x,y,3.82),(.13,.186,3.27),m),((x,y,2.214),(.158,.210,.119),'GraniteWarm'),
              ((x,y,5.397),(.184,.224,.148),'CedarHoney')]
boxes('PondGallery','E3_RimPostSilhouette',rails,.009)
# Floating raft preview uses the authored stop and deck footprint; no protruding geometry.
fl=pond["platforms"][0];col,_,room=groups["FloatB"]
groups["FloatB"]=(col,pond_origin+xyz(fl["center"]),room)
fx,fy,fh=xyz(fl["size"])
box('FloatB','E3_FloatStoneShadowHull',(0,0,fh/2-.033),(fx-.016,fy-.018,fh-.066),"CedarDark",.028)
boxes('FloatB','E3_FloatPaleSlats',
    [(((i-5.5)*fx/12,0,fh-.033),(fx/12-.013,fy-.022,.066),"DeckPale" if i not in (0,11) else "CedarHoney") for i in range(12)],.005)
faces=[]
for x in (-fx/2+.035,fx/2-.035):
    for y in (-fy/2+.03,fy/2-.03):
        faces.append(((x,y,.655),(.052,.055,.098),'CopperDark'))
boxes('FloatB','E3_FloatCornerClamps',faces,.004)

# Add only wall-side mounting details to existing mechanisms. No gameplay part is replaced.
mech='Controls';groups[mech]=(collection("08 / 操作件木座和金属扣"),pond_origin,"Room_POND")
boxes(mech,'E3_ValveWallBackPlate',[
  ((0,-6.981,1.86),(.98,.077,.98),'CedarHoney'),
  ((0,-6.940,1.86),(.69,.022,.69),'CedarDark'),
  ((-.414,-6.941,1.860),(.035,.025,.846),'CopperDark'),
  ((.414,-6.941,1.860),(.035,.025,.846),'CopperDark'),
  ((0,-6.94,2.243),(.802,.023,.029),'CopperDark'),
  ((0,-6.94,1.481),(.802,.023,.029),'CopperDark'),
],.005)
boxes(mech,'E3_InletWallMount',[
  ((7.44,6.924,3.78),(.795,.091,.605),'CedarDark'),
  ((7.201,6.868,3.78),(.056,.028,.490),'CopperDark'),
  ((7.676,6.868,3.78),(.056,.028,.490),'CopperDark'),
],.007)
# Reproject only the inherited bevel faces that collapsed in projected UV on export.
for n in ('POND_Deck_C_Stone','POND_WetStoneCoping'):
    o=bpy.data.objects.get(n)
    if not o:continue
    dep=bpy.context.evaluated_depsgraph_get(); rev=bpy.data.meshes.new_from_object(o.evaluated_get(dep),preserve_all_data_layers=True,depsgraph=dep)
    o.modifiers.clear();o.data=rev;uv=rev.uv_layers.active
    for poly in rev.polygons:
        ax=max(range(3),key=lambda i:abs(poly.normal[i]))
        a,b=((1,2),(0,2),(0,1))[ax]
        for li,vi in zip(poly.loop_indices,poly.vertices):
            co=rev.vertices[vi].co;uv.data[li].uv=(co[a],co[b])
# Independent art source (no collision object).
for unused in ('Ledge','MountainGate'):
    bpy.data.collections.remove(groups.pop(unused)[0])
basepart=BASE/'FBX';basepart.mkdir(exist_ok=True)
tag={'PondBasin':'Basin','PondWalls':'Walls','PondGallery':'Gallery','FloatB':'FloatB','Controls':'Controls'}
used={m.name for c,_,_ in groups.values() for o in c.objects for m in o.data.materials if m}
build={}
def sig(obs):
    dep=bpy.context.evaluated_depsgraph_get(); pp=[]; tris=0; slots=set()
    for o in obs:
        eo=o.evaluated_get(dep); me=eo.to_mesh(); me.calc_loop_triangles(); tris+=len(me.loop_triangles);
        pp.extend(eo.matrix_world@v.co for v in me.vertices);slots.update(m.name.split('.')[0] for m in me.materials if m)
        eo.to_mesh_clear()
    return (tris,np.array([[fn(q[i] for q in pp) for i in range(3)] for fn in (min,max)]),sorted(slots))
for key,(col,org,_) in groups.items():
    obs=list(col.objects); bpy.ops.object.select_all(action='DESELECT')
    for o in obs:o.location-=org; o.select_set(True)
    bpy.context.view_layer.update()
    n,a,m=sig(obs); name='SM_E3_Pond'+tag[key]; path=basepart/(name+'.fbx')
    bpy.ops.export_scene.fbx(filepath=str(path),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',
        apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,mesh_smooth_type='FACE',
        use_triangles=True,use_mesh_modifiers=True,add_leaf_bones=False,bake_anim=False,path_mode='STRIP')
    prev=set(bpy.data.objects);bpy.ops.import_scene.fbx(filepath=str(path))
    new=[o for o in bpy.data.objects if o not in prev and o.type=='MESH'];bpy.context.view_layer.update()
    n2,a2,m2=sig(new);err=float(abs(a-a2).max())
    assert n==n2 and len(new)==len(obs) and m==m2 and err<.00015,(name,n,n2,m,m2,err)
    for o in new:bpy.data.objects.remove(o,do_unlink=True)
    for o in obs:o.location+=org
    build[name]={'三角数':n,'模型部件数':len(obs),'尺寸误差米':err,'包围盒室内坐标':a.tolist()}
def dump(p,x):p.write_text(json.dumps(x,ensure_ascii=False,indent=2)+'\n',encoding='utf8')
# Base maps for source imports use the existing staged textures rather than an ambiguous relative path.
original_rec=json.loads((ROOT/'Assets/_Project/Art/Models/Parts/SnowInnC6/Materials.json').read_text())['materialRecipes']
for key in ['M_PG_Plaster','M_PG_CedarHoney','M_PG_Lamp','M_PG_GraniteWarm','M_PG_DeckPale','M_PG_CopperDark']:
    original_rec[key]=recipes[key]
for key in used:
    if key not in original_rec and key in recipes: original_rec[key]=recipes[key]
for key in used:
    if key not in original_rec: continue
    tex=original_rec[key].get('baseMap')
    if tex and not tex.startswith('Assets/') and not tex.endswith('T_E3_Lime_512.png') and not tex.endswith('T_PG_Cedar.png') and not tex.endswith('T_PG_VolcanicStone.png') and not tex.endswith('T_PG_Plaster.png'):
        original_rec[key]['baseMap']='../SnowInnC6/'+tex if not tex.startswith('../') else tex
dump(BASE/'Materials.json',{'materialRecipes':{k:original_rec[k] for k in sorted(used) if k in original_rec}})
dump(BASE/'BuildReport.json',{'米制':True,'灰泥密度px每米':1024,'资产':build,'源池洞位置未变':True})
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'C6_E3_Pond.blend'),compress=True)
print('POND_E3_READY',build,flush=True)
