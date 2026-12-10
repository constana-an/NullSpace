"""C6-E1 外景远山遮挡环：保留房间原始几何与碰撞，只放到房间边界之外。"""
import bpy
import math
import random
from pathlib import Path

P=Path(__file__).resolve().parent
P.mkdir(parents=True,exist_ok=True)
OUT=P/"FBX"
OUT.mkdir(exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.unit_settings.system="METRIC"
sc.unit_settings.scale_length=1
swatches=["888EA9","A8ABC3","C5CADC","A0AFC6","C2C9E0","626984","75799A","A4A9C3"]
mats=[]
for i,hexv in enumerate(swatches):
    m=bpy.data.materials.new("M_E1_Ridge_"+str(i))
    vals=[int(hexv[j:j+2],16)/255 for j in (0,2,4)]
    rgb=[x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4 for x in vals]
    m.diffuse_color=(*rgb,1)
    m.use_nodes=True
    bs=m.node_tree.nodes.get("Principled BSDF")
    bs.inputs["Base Color"].default_value=(*rgb,1)
    bs.inputs["Roughness"].default_value=.92
    vc=m.node_tree.nodes.new("ShaderNodeVertexColor")
    vc.layer_name="SurfaceTints"
    m.node_tree.links.new(vc.outputs["Color"],bs.inputs["Base Color"])
    mats.append(m)

spec={
 # 半边界 x/z，起坡留白，主要山脊距；DESCENT 的 y 原点在最底层。
 "GATE":(6,6,2.4,15.5,5.15,.2),
 "YARD":(10,10,1.1,19.2,4.9,.8),
 "LEDGE":(3,4,1.2,10.5,4.7,-.4),
 "COURT":(10,10,1.35,18.8,5.45,.5),
 "DESCENT":(3,10,1.8,19.5,7.35,-1.35),
}

def mk(room, data, seed):
    hx,hz,gap,dist,ht,base=data
    n=96
    rng=random.Random(seed)
    # Latitude sampled on five concentric slopes. Distances are staggered so paths around the shell
    # resolve as adjoining banks, not as a wall made from vertical strips.
    angles=[(2*math.pi*i/n) for i in range(n)]
    fs=[]; vs=[]; cols=[]
    for i,a in enumerate(angles):
        dx,dz=math.sin(a),math.cos(a)
        edge=min(hx/abs(dx) if abs(dx)>.0001 else 1e10,
                 hz/abs(dz) if abs(dz)>.0001 else 1e10)
        inner=edge+max(.48,gap-.72)
        peak=dist+1.1*math.sin(3*a+seed)+1.9*math.sin(2*a-.5)+.7*math.sin(11*a)
        peak=max(peak,inner+3.25)
        wav=.85*math.sin(3*a+.5*seed)+.65*math.sin(7*a-1.3)+.35*math.sin(17*a)+rng.uniform(-.15,.15)
        sky=ht+wav
        if room=="GATE":
            # Gate forward vista is already framed by tall flanks; preserve the portal silhouette.
            sky-=1.55*max(0,dz)**8
            # 南偏东有离 GATE 较近的后院屋檐；在檐前抬雪脊而不是遮整个场景。
            bump=math.exp(-((math.degrees(a)-168)/22)**2)
            peak-=2.9*bump
            sky+=.55*bump
        if room=="LEDGE":
            sky+=1.26*max(0,dz)**15
            sky+=1.36*math.exp(-((math.degrees(a)-33)/18)**2)
        if room=="YARD":
            # The inn eaves behind the north wall must remain above the ridge.
            sky-=1.6*max(0,dz)**12
        if room=="DESCENT":
            sky-=3.4*max(0,dz)**8
            # 上层入口回望比四向中心高两米；补南偏东屋檐漏点。
            sky+=1.50*math.exp(-((math.degrees(a)-164)/27)**2)
            # A shallow southeastern saddle frames the right turn while hiding the nearby room hulls.
            saddle=math.exp(-((math.degrees(a)-138)/12)**2)
            sky-=1.5*saddle
            peak-=1.25*saddle
            # Leave a shoulder on the entry sightline to screen the neighboring room.
            shoulder=math.exp(-((math.degrees(a)-164)/33)**2)
            sky+=2.3*shoulder
            peak-=2.4*shoulder
        for r,h,tw in ((inner,base-.65,0),
                       (inner+(peak-inner)*.34,base+(sky-base)*.23+.24*math.sin(9*a),.022),
                       (inner+(peak-inner)*.67,base+(sky-base)*.62+.31*math.sin(7*a+seed),-.014),
                       (peak,sky,0),
                       (peak+5.6+1.1*math.cos(4*a),sky*.51+.41*math.sin(9*a),.027),
                       (peak+10.6,base-2,0)):
            b=a+tw
            vs.append((math.sin(b)*r,math.cos(b)*r,h))

    for i,a in enumerate(angles):
        j=(i+1)%n
        # LEDGE 的东向 POND 低窗和门是一条必须保留的真实光路。
        if room=="LEDGE" and 50<=math.degrees(a)+180/n<=130:
            continue
        for k in range(5):
            h1=i*6+k; h2=j*6+k
            if (i+k)%2:
                fs.extend([(h1,h2,h1+1),(h2,h2+1,h1+1)])
            else:
                fs.extend([(h1,h2,h2+1),(h1,h2+1,h1+1)])
            pal=((2,3,4),(2,4,3),(0,3,1,1),(2,4,1,1),(0,6,7))[k]
            c=rng.choice(pal);cols.extend([c,rng.choice(pal) if rng.random()<.54 else c])
    if room=="LEDGE":
        # 西墙不只是屏幕上的缺口：在世界位置上裁掉侵入 POND 的三角，
        # 让 LEDGE 雪坡离真实低窗外墙至少 0.3 米。
        limit=4.65
        newv=[];newf=[];newcols=[];index={}
        def put(p):
            key=tuple(round(v,6) for v in p)
            if key not in index:
                index[key]=len(newv);newv.append(p)
            return index[key]
        for face,k in zip(fs,cols):
            points=[vs[i] for i in face]; kept=[]
            prev=points[-1]
            for curr in points:
                if (prev[0]<=limit)!=(curr[0]<=limit):
                    u=(limit-prev[0])/(curr[0]-prev[0])
                    kept.append((limit,prev[1]+u*(curr[1]-prev[1]),prev[2]+u*(curr[2]-prev[2])))
                if curr[0]<=limit:
                    kept.append(curr)
                prev=curr
            if len(kept)>=3:
                ids=[put(q) for q in kept]
                for i in range(1,len(ids)-1):
                    tri=(ids[0],ids[i],ids[i+1])
                    if len(set(tri))==3:
                        newf.append(tri);newcols.append(k)
        vs,fs,cols=newv,newf,newcols
    name="SM_E1_"+room.title()+"_SnowRidge"
    me=bpy.data.meshes.new(name)
    me.from_pydata(vs,[],fs)
    me.update()
    obj=bpy.data.objects.new(name,me)
    sc.collection.objects.link(obj)
    # Remove vertices in intentionally missing sectors and orient the top faces up.
    import bmesh
    bm=bmesh.new();bm.from_mesh(me)
    bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS')
    bm.to_mesh(me);bm.free()
    me.update()
    for m in mats: me.materials.append(m)
    uv=me.uv_layers.new(name="UVMap")
    vc=me.color_attributes.new(name="SurfaceTints",type="BYTE_COLOR",domain="CORNER")
    assert len(me.polygons)==len(cols)
    for i,p in enumerate(me.polygons):
        p.material_index=cols[i]
        for l in p.loop_indices:
            v=me.vertices[me.loops[l].vertex_index].co
            uv.data[l].uv=(v.x*.066,v.y*.066)
            vc.data[l].color=(*mats[cols[i]].diffuse_color[:3],1)
    # Clockwise azimuth / radial topology yields positive z normals on the inner visible slope.
    assert all(p.normal.z>0 for p in me.polygons)
    return obj

objects=[]
for i,(room,data) in enumerate(spec.items()):
    ob=mk(room,data,113+i*11)
    objects.append(ob)
    bpy.ops.object.select_all(action="DESELECT");ob.select_set(True)
    bpy.context.view_layer.objects.active=ob
    bpy.ops.export_scene.fbx(filepath=str(OUT/(ob.name+".fbx")),use_selection=True,object_types={"MESH"},use_triangles=True,
        apply_scale_options="FBX_SCALE_UNITS",axis_forward="-Z",axis_up="Y",bake_space_transform=True,
        mesh_smooth_type="FACE",use_mesh_modifiers=True,bake_anim=False,add_leaf_bones=False,path_mode="STRIP")
    print(ob.name,len(ob.data.polygons),flush=True)
for i,o in enumerate(objects):
    o.location.x=i*65
bpy.ops.wm.save_as_mainfile(filepath=str(P/"C6E1_SnowRidges.blend"))
