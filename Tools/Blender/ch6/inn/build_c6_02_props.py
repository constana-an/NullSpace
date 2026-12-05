"""C6-02 陈设：从当前美术工作树根目录执行 Blender -b --factory-startup -P 本文件。"""
import bpy, json, math, sys
from pathlib import Path
from mathutils import Vector, Matrix
root=Path.cwd()
inn=root/"Tools/Blender/ch6/inn"
sys.path.insert(0,str(inn))
import ipal
level="Level_C6_SnowInn"
props=inn/"props"; qa=props/"qa"
cands=inn/"overnight_candidates"
qa.mkdir(parents=True,exist_ok=True)
(root/"Logs/c6-02").mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.unit_settings.system="METRIC"
bpy.context.preferences.filepaths.save_version=0
allowed="wood wood_m wood_l coffer hinoki hinoki_d ink indigo indigo_l navy iron brass bamboo tatami heri stone stone_l ash ash_l black scroll".split()
materials={}
def material(key):
    if key not in materials or materials[key].name not in bpy.data.materials:
        m=bpy.data.materials.new(key)
        m["palette_key"]=key
        m.diffuse_color=(*ipal.linear(key),1)
        materials[key]=m
    return materials[key]
def clear():
    for o in list(bpy.data.objects): bpy.data.objects.remove(o,do_unlink=True)
    for m in list(bpy.data.meshes):
        if not m.users: bpy.data.meshes.remove(m)
def part(parts, center, dims, key, bevel=.014):
    bpy.ops.mesh.primitive_cube_add(size=1, location=center)
    o=bpy.context.object
    o.dimensions=dims
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    if bevel:
        mod=o.modifiers.new("Edge chamfer","BEVEL")
        mod.width=min(bevel,min(dims)*0.29);mod.segments=1
        bpy.ops.object.modifier_apply(modifier=mod.name)
    o.data.materials.append(material(key))
    parts.append(o)
def atlas(mesh):
    # 这个 UV 只给独立 FBX 自检使用；正式房间会为烘焙重新打包。
    uv=mesh.uv_layers.active or mesh.uv_layers.new(name="AssetUV")
    n=math.ceil(math.sqrt(len(mesh.polygons)))
    for i,f in enumerate(mesh.polygons):
        for j,k in enumerate(f.loop_indices):
            a,b=((.13,.13),(.87,.13),(.13,.87))[j]
            uv.data[k].uv=((i%n+a)/n,(i//n+b)/n)
def wainscot():
    # 连续的低木板带；每条接缝只刻在正面，不叠隐藏木板或框。
    n=10
    start=-.89; end=.89; step=(end-start)/n
    xs=[(start,0,0)]
    for i in range(1,n):
        x=start+i*step
        xs.extend([(x-.008,0,i-1),(x-.002,.009,i),(x+.002,.009,i),(x+.008,0,i)])
    xs.append((end,0,n-1))
    tiers=[(0,-.016),(.025,-.020),(.623,-.018),(.641,-.032),(.675,-.033),(.691,-.017)]
    w=len(xs); h=len(tiers)
    v=[(x,y+g,z) for z,y in tiers for x,g,c in xs]
    v.extend((x,.041,z) for z,y in tiers for x,g,c in xs)
    off=w*h
    faces=[]; colors=[]
    def add(f,k):faces.append(f); colors.append(k)
    tones=("wood_l","wood_l","hinoki_d","wood_m","wood_l")
    for j in range(h-1):
        for i in range(w-1):
            a=j*w+i;b=a+1;c=b+w;d=a+w
            key="wood" if j in (0,2,3,4) else ("wood_m" if xs[i][1] and xs[i+1][1] else tones[xs[i][2]%len(tones)])
            add((a,b,c,d),key);add((off+d,off+c,off+b,off+a),"wood_m")
        a=j*w;b=a+w;add((off+a,a,b,off+b),"wood_m")
        a=j*w+w-1;b=a+w;add((a,off+a,off+b,b),"wood_m")
    for i in range(w-1):
        add((i+1,i,off+i,off+i+1),"wood")
        a=(h-1)*w+i;add((a,a+1,off+a+1,off+a),"wood")
    m=bpy.data.meshes.new("ContinuousWainscot");m.from_pydata(v,[],faces);m.update()
    slots=list(dict.fromkeys(colors))
    for k in slots:m.materials.append(material(k))
    for f,k in zip(m.polygons,colors):f.material_index=slots.index(k)
    obj=bpy.data.objects.new("ContinuousWainscot",m);bpy.context.collection.objects.link(obj)
    return obj
def topology(obj):
    import bmesh
    bm=bmesh.new();bm.from_mesh(obj.data)
    bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=0.00001)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bmesh.ops.triangulate(bm,faces=list(bm.faces),quad_method="BEAUTY",ngon_method="BEAUTY")
    bm.to_mesh(obj.data);bm.free()
    atlas(obj.data)
    return obj
def model(name):
    if name=="Guest_NorthWainscot":return topology(wainscot())
    p=[]
    P=lambda c,d,k,b=.014:part(p,c,d,k,b)
    if name=="Hall_AccountDesk":
        P((0,0,.831),(1.86,.65,.058),"wood_l")
        P((0,.05,.731),(1.68,.455,.160),"wood_m")
        for x in [-.77,.77]:
            for y in [-.210,.210]:
                P((x,y,.335),(.11,.10,.67),"wood")
        P((0,-.165,.39),(1.51,.023,.47),"wood_l")
        for x in [-.50,-.25,0,.25,.50]:
            P((x,-.179,.39),(.024,.008,.438),"wood_m",.003)
        for x in [-.49,0,.49]:
            P((x,-.176,.721),(.084,.016,.023),"iron",.004)
    elif name in ("Bathg_ChangingBench","Up_LowGameTable","Svc_PrepShelf"):
        if name=="Bathg_ChangingBench": w,d,h=1.72,.44,.432; key="hinoki"
        elif name=="Up_LowGameTable": w,d,h=.86,.58,.402; key="wood_l"
        else: w,d,h=1.21,.53,.742; key="hinoki_d"
        P((0,0,h-.026),(w,d,.052),key)
        for x in [-w/2+.108,w/2-.108]:
            for y in [-d/2+.080,d/2-.080]:
                P((x,y,(h-.044)/2),(.068,.066,h-.044),"wood_m")
        for x in [-w/2+.108,w/2-.108]:
            P((x,0,h-.106),(.074,d-.185,.09),"wood")
        for y in [-d/2+.080,d/2-.080]:
            P((0,y,h-.106),(w-.245,.07,.09),"wood_m")
    elif name=="Bathg_OpenShoeRack":
        w,d,h=1.47,.4,1.286
        for x in [-.713,.713]:
            P((x,0,(h-.042)/2),(.044,d,h-.042),"wood_m")
        P((0,0,h-.026),(w,d,.052),"wood_l")
        for zz in [.108,.38,.65,.92,1.17]:
            P((0,-.021,zz),(1.412,.368,.044),"hinoki_d")
        P((0,.182,.644),(1.415,.034,1.165),"wood_l")
        for x in [-.232,.232]:
            for zz in [.244,.515,.785,1.047]:
                P((x,-.022,zz),(.031,.317,.279),"wood_m")
    elif name=="Bathg_PegRail":
        P((0,.019,.055),(1.42,.037,.11),"wood_m",.009)
        for x in [-.57,.57]:
            P((x,.058,.055),(.055,.059,.075),"wood_m",.007)
        for x in [-.575,-.288,0,.288,.575]:
            P((x,-.034,.057),(.029,.082,.035),"wood_l",.008)
            P((x,-.072,.079),(.030,.021,.068),"wood_l",.008)
    else: raise ValueError(name)
    owner=p[0]
    bpy.ops.object.select_all(action="DESELECT")
    owner.select_set(True);bpy.context.view_layer.objects.active=owner
    for piece in p[1:]:
        mod=owner.modifiers.new("Joinery union","BOOLEAN")
        mod.operation="UNION";mod.solver="EXACT";mod.object=piece
        owner.data.materials.append(piece.data.materials[0]) if piece.data.materials[0].name not in owner.data.materials else None
        bpy.ops.object.modifier_apply(modifier=mod.name)
        bpy.data.objects.remove(piece,do_unlink=True)
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    return topology(owner)
def copy_asset(src):
    with bpy.data.libraries.load(str(src)) as (a,b):
        b.objects=a.objects
    objs=[x for x in b.objects if x and x.type=="MESH"]
    assert len(objs)==1 and not objs[0].modifiers, (src,objs)
    ob=objs[0]
    bpy.context.collection.objects.link(ob)
    bpy.context.view_layer.update()
    ob.data.transform(ob.matrix_world)
    ob.matrix_world=Matrix.Identity(4)
    z=min(v.co.z for v in ob.data.vertices)
    for v in ob.data.vertices: v.co.z-=z
    for i,slot in enumerate(ob.data.materials):
        rgb=tuple(slot.diffuse_color[:3])
        key=min(allowed,key=lambda k:sum((math.sqrt(max(0,x))-math.sqrt(max(0,y)))**2 for x,y in zip(rgb,ipal.linear(k))))
        print("PAL",src.stem,slot.name,key)
        ob.data.materials[i]=material(key)
    return ob
rooms={
"Room_HALL":("reception",[
("Genkan_SugiShoeBench","batch01",-4.62,0,2.57,-90),
("Genkan_GetaPairOnMat","batch04",-4.42,0,3.44,-90),
("Hall_AccountDesk",None,-1.70,0,3.36,0),
("Reception_ClosedThreadLedger","batch13",-1.99,.860,3.25,-12),
("Reception_CoveredInkstoneAndBrush","batch13",-1.42,.860,3.35,0),
("Service_NarrowCedarTeaConsole","batch05",2.75,0,3.55,0),
("Shelf_KyusuTeaTray","batch01",2.75,.700,3.53,0)]),
"Room_LANE":("ice_gallery",[
("Service_HungStrawMino","batch12",-1.75,.925,2.941,0),
("Service_KosukiWoodSnowPaddle","batch18",-2.48,0,2.84,0),
("Service_TiedCedarKindling","batch04",1.03,0,-2.62,180)]),
"Room_UP":("upper_gallery",[
("Up_LowGameTable",None,3.20,0,2.48,0),
("Lounge_StoredGobanAndBowls","batch08",3.20,.402,2.47,0),
("Lounge_ColdCeramicHibachi","batch17",4.23,0,2.48,0),
("Guest_IndigoFutonFolded","batch06",-3.50,0,2.48,0),
("Service_BoundMushiroRoll","batch20",-3.36,0,-2.46,175)]),
"Room_BATHG":("bath_entry",[
("Bathg_OpenShoeRack",None,-3.34,0,3.56,0),
("Bathg_ChangingBench",None,-.98,0,3.40,0),
("Bathg_PegRail",None,-.98,1.54,3.911,0)]),
"Room_SVC":("service_gallery",[
("Svc_PrepShelf",None,-1.67,0,-3.47,-90),
("Service_DaikonOnPrepSlab","batch14",-1.67,.742,-3.48,-90),
("Service_PicklingCaskClosed","batch09",-1.68,0,-2.42,0),
("Service_OpenBambooWinnowingMi","batch21",1.66,0,-1.20,90),
("Service_BoundMushiroRoll","batch20",1.68,0,-.18,90),
("Service_GrassFanBroom","batch07",-1.86,0,5.21,-90)]),
"Room_GUESTC":("guest_corridor",[("Guest_NorthWainscot",None,1.0,.082,3.958,0),("Guest_NorthWainscot",None,2.965,.082,3.958,0)])
}
statpath=root/"Logs/c6-02/asset_stats.json"
only_custom="--" in sys.argv and "custom" in sys.argv[sys.argv.index("--")+1:]
stat=json.loads(statpath.read_text()) if only_custom else {}
for name,src,*_ in dict((row[0],row) for _,rows in rooms.values() for row in rows).values():
    if only_custom and src: continue
    clear()
    if src: o=copy_asset(cands/src/(name+".blend"))
    else: o=model(name)
    o.name=name;o.data.name=name
    assert len(bpy.context.scene.objects)==1, name
    for f in o.data.polygons:f.use_smooth=False
    bpy.context.view_layer.update()
    points=[tuple(v.co) for v in o.data.vertices]
    count=sum(len(p.vertices)-2 for p in o.data.polygons)
    assert 0<count<=3000,(name,count)
    print("PROP",name,count,flush=True)
    stat[name]={"source":src or "原创","triangles":count,
        "min":[min(v[i] for v in points) for i in range(3)],
        "max":[max(v[i] for v in points) for i in range(3)]}
    path=props/(name+".blend")
    bpy.data.libraries.write(str(path),{o},fake_user=True,compress=True)
    bpy.ops.object.select_all(action="DESELECT");o.select_set(True)
    bpy.context.view_layer.objects.active=o
    bpy.ops.export_scene.fbx(filepath=str(qa/(name+".fbx")),use_selection=True,axis_forward="-Z",axis_up="Y",bake_anim=False)
    materials.clear()
    for m in list(bpy.data.materials):
        if m.users==0:bpy.data.materials.remove(m)
def vec(x,y,z):return dict(x=x,y=y,z=z)
def bounds(name,x,y,z,ang):
    q=stat[name]
    t=math.radians(ang)
    pts=[(x+a*math.cos(t)+b*math.sin(t),y+c,z-a*math.sin(t)+b*math.cos(t)) for a in [q["min"][0],q["max"][0]] for b in [q["min"][1],q["max"][1]] for c in [q["min"][2],q["max"][2]]]
    low=[min(p[i] for p in pts) for i in range(3)]
    high=[max(p[i] for p in pts) for i in range(3)]
    return low,high
def collide(lo,hi,rect):
    return lo[0]<rect[1] and hi[0]>rect[0] and lo[2]<rect[3] and hi[2]>rect[2]
limits={
"Room_HALL": [(-5,5,-3.6,-.40),(-5,-3.5,-1.5,1.5)],
"Room_LANE": [(-7,7,-1.9,1.9)],
"Room_UP": [(-1.5,1.5,-3,3),(-5,5,-1.5,1.5)],
"Room_BATHG": [(-5,5,-3.6,1.6),(3.5,5,.5,3.5)],
"Room_SVC": [(-1.4,1.4,-7,7),(-2,-1.4,1.5,4.5),(1.4,2,1.5,4.5)],
"Room_GUESTC": [(-2.8,-.4,1.7,4)]
}
sizes={"Room_HALL":(5,4),"Room_LANE":(7,3),"Room_UP":(5,3),"Room_BATHG":(5,4),"Room_SVC":(2,7),"Room_GUESTC":(4,4)}
dfile=root/"Assets/_Project/Data/Styles/SnowInnDressing.json"
d=json.loads(dfile.read_text())
target=d["levels"][level]
blocks={}
for room,(kind,rows) in rooms.items():
    entries=[]
    exclude=limits[room]
    blocks[room]=[]
    for name,src,x,y,z,yaw in rows:
        low,high=bounds(name,x,y,z,yaw)
        w,de=sizes[room]
        assert low[0]>=-w and high[0]<=w and low[2]>=-de and high[2]<=de,(room,name,low,high)
        assert not any(collide(low,high,a) for a in exclude),(room,name,low,high)
        pos=vec(x,y,z)
        entry_id=(name+("West" if x<2 else "East")) if name=="Guest_NorthWainscot" else name
        entries.append(dict(id=entry_id,position=pos,yaw=yaw,source="props/"+name+".blend"))
        if high[1]>.3 and (high[0]-low[0])*(high[2]-low[2])>.16 and y<.1:
            blocks[room].append(dict(id="Dressing_"+name,type="Block",center=vec(*(round((a+b)/2,3) for a,b in zip(low,high))),size=vec(*(round(b-a,3) for a,b in zip(low,high)))))
    if room=="Room_GUESTC":
        target[room]["props"]=[e for e in target[room]["props"] if not e["id"].startswith("Guest_NorthWainscot")]+entries
    else:
        target[room]={"kind":kind,"props":entries}
dfile.write_text(json.dumps(d,indent=2)+"\n")
proposal={"levelId":level,"status":"proposal_only_not_installed","coordinates":"Unity room-local, floor top centre, x East, z North, metres","rooms":blocks}
(inn/"briefs/c6_02_collision.json").write_text(json.dumps(proposal,indent=2)+"\n")
(root/"Logs/c6-02/asset_stats.json").write_text(json.dumps(stat,indent=2)+"\n")
print("BUILT",len(stat),"props")
