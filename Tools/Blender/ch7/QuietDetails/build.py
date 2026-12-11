"""C7 Close-up still life library. Run with Blender from its own folder."""
from pathlib import Path
from math import sin,cos,pi,tau,sqrt,ceil
import sys,json,random,bpy,bmesh
from mathutils import Matrix,Vector
from mathutils.bvhtree import BVHTree
P=Path(__file__).resolve().parent
PRE=P/'review'/'final'; EX=P/'export'; TX=P/'Textures'
for d in (PRE,EX,TX): d.mkdir(parents=True,exist_ok=True)
# Colour tints sampled as a design match to the project's walnut / gilt / damask / scenic iron family.
PAL={
'Walnut':('59382F',.0,.60),'Gilt':('B18B50',.62,.36),'ShadowBrass':('7A593F',.48,.50),
'Iron':('363742',.54,.55),'WineVelvet':('683041',.0,.83),'PatinaTeal':('3B5150',.16,.45),
'Ivory':('DCCAAB',.0,.62),'Lens':('344859',.62,.20),'Porcelain':('A8BDB0',.12,.28),
'Silk':('576B60',.0,.63),'PigmentBlue':('52647D',.0,.65),'Ochre':('AB7956',.0,.64),
}
GROUP={'Walnut':'Dielectric','WineVelvet':'Dielectric','Ivory':'Dielectric','Silk':'Dielectric',
       'PigmentBlue':'Dielectric','Ochre':'Dielectric','Gilt':'GiltLens','Lens':'GiltLens',
       'ShadowBrass':'PatinaBrass','Iron':'IronFinish','PatinaTeal':'PatinaEnamel','Porcelain':'GlazedPorcelain'}
def rgb(k): return tuple(int(PAL[k][0][i:i+2],16)/255 for i in (0,2,4))
def lin(v): return v/12.92 if v<.04045 else ((v+.055)/1.055)**2.4
def maps():
    import numpy as n
    rng=n.random.default_rng(7203); size=192
    Y,X=n.mgrid[:size,:size]/size
    C=n.zeros((size*3,size*4,4),dtype=n.float32); R=C.copy()
    for i,(k,(_,met,rough)) in enumerate(PAL.items()):
        y,x=divmod(i,4)
        a=rng.normal(0,.33,(size,size))
        g=sin(0) + n.sin(57*X+3.5*n.sin(Y*8+X*3))*.22
        p=n.sin(X*20+Y*2)*n.sin(Y*18-X*5)
        if k=='Walnut': g=.65*n.sin(X*84+4*n.sin(Y*6)+1.5*n.sin(X*16+Y))+p*.14
        elif k in ('WineVelvet','Silk'): g=.17*(n.sin(X*420)*n.sin(Y*420))+.35*p
        elif k in ('Gilt','ShadowBrass','Iron'): g=.39*p+.19*n.sin(X*235+Y*24)*n.sin(Y*14)**10
        else: g=p*.32+g*.32
        strength=.19 if k=='Walnut' else .12 if k!='Lens' else .048
        val=1+(g+.28*a)*strength
        tile=(slice(y*size,(y+1)*size),slice(x*size,(x+1)*size))
        cols=n.array(rgb(k))*val[:,:,None]
        C[tile][:,:,:3]=n.clip(cols,0,1); C[tile][:,:,3]=1
        vr=n.clip(rough+.065*g+.016*a,.04,.96)
        R[tile][:,:,:3]=vr[:,:,None]; R[tile][:,:,3]=1
    for name,arr,nc in [('T_C7QD_Dressing_BaseColor',C,False),('T_C7QD_Dressing_Roughness',R,True)]:
        dst=TX/f'{name}.png'
        if dst.exists(): continue
        im=bpy.data.images.new(name,768,576,alpha=True,float_buffer=False,is_data=True)
        # Write the array as raw sRGB values for albedo, raw linear values for roughness.
        im.colorspace_settings.name='Non-Color'; im.pixels.foreach_set(arr.ravel()); im.filepath_raw=str(dst); im.file_format='PNG'; im.save()
        bpy.data.images.remove(im)
def mat(k):
    name='M_C7QD_'+k
    m=bpy.data.materials.get(name)
    if m:return m
    m=bpy.data.materials.new(name); m['finish']=k
    m.diffuse_color=tuple(map(lin,rgb(k)))+(1,)
    m.use_nodes=True; nodes=m.node_tree.nodes; link=m.node_tree.links.new
    shader=next(n for n in nodes if n.type=='BSDF_PRINCIPLED')
    shader.inputs['Metallic'].default_value=PAL[k][1]; shader.inputs['Roughness'].default_value=PAL[k][2]
    coords=nodes.new('ShaderNodeUVMap'); coords.uv_map='UV1_Trim'
    txs={}
    for ext,nc in [('BaseColor',False),('Roughness',True)]:
        p=TX/f'T_C7QD_Dressing_{ext}.png'
        im=bpy.data.images.load(str(p),check_existing=True); im.colorspace_settings.name='Non-Color' if nc else 'sRGB'
        if not im.packed_file: im.pack()
        n=nodes.new('ShaderNodeTexImage'); n.image=im; n.location=(-520,50 if not nc else -235); link(coords.outputs['UV'],n.inputs['Vector'])
        txs[ext]=n
    link(txs['Roughness'].outputs['Color'],shader.inputs['Roughness'])
    # Keep a direct FBX-exportable texture connection; BakedAO is shipped as a separate color stream.
    link(txs['BaseColor'].outputs['Color'],shader.inputs['Base Color'])
    return m
def box(name,xyz,size,k,b=.003,rz=0):
    bpy.ops.mesh.primitive_cube_add(size=1,location=xyz); o=bpy.context.object; o.name=name
    o.scale=size; bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    if b:
        m=o.modifiers.new('Rollover','BEVEL');m.width=min(b,min(size)*.21);m.segments=1
        bpy.ops.object.modifier_apply(modifier=m.name)
    o.rotation_euler.z=rz; o.data.materials.append(mat(k));return o
def geom(name,vs,fs,ks):
    md=bpy.data.meshes.new(name); md.from_pydata(vs,[],fs);md.update()
    o=bpy.data.objects.new(name,md);bpy.context.collection.objects.link(o)
    keys=list(dict.fromkeys(ks))
    for k in keys:md.materials.append(mat(k))
    for f,k in zip(md.polygons,ks):f.material_index=keys.index(k)
    return o
def turn(name,xyz,profile,k,N=24,ratio=1,axis='z',bands=None):
    def T(x,y,z): return (x,y,z) if axis=='z' else (x,-z,y) if axis=='y' else (z,y,-x)
    vs=[tuple(a+b for a,b in zip(T(r*cos(i*tau/N),ratio*r*sin(i*tau/N),h),xyz)) for r,h in profile for i in range(N)]
    fs=[];ks=[]
    for i in range(len(profile)-1):
        for j in range(N):
            a=i*N+j; b=i*N+(j+1)%N
            fs.append((a,b,b+N,a+N));ks.append((bands or {}).get(i,k))
    fs+=[tuple(reversed(range(N))),tuple(range(len(vs)-N,len(vs)))];ks += [k,k]
    return geom(name,vs,fs,ks)
def tube(name,points,rs,k,N=6,bands=None,braid=False):
    ps=list(map(Vector,points));vs=[];fs=[];ks=[]
    for i,p in enumerate(ps):
        t=(ps[min(i+1,len(ps)-1)]-ps[max(0,i-1)]).normalized()
        v=t.cross(Vector((0,0,1) if abs(t.z)<.91 else (0,1,0))).normalized(); w=t.cross(v)
        r=rs if isinstance(rs,(int,float)) else rs[i]
        vs.extend(p+r*(v*cos(j*tau/N)+w*sin(j*tau/N)) for j in range(N))
    for i in range(len(ps)-1):
        for j in range(N):
            fs.append((i*N+j,i*N+(j+1)%N,(i+1)*N+(j+1)%N,(i+1)*N+j))
            ks.append(('ShadowBrass' if (j-i)%4==0 else k) if braid else (bands or {}).get(i,k))
    fs+=[tuple(reversed(range(N))),tuple(range(len(vs)-N,len(vs)))]
    return geom(name,vs,fs,ks+[k,k])
def rosette(name,pos,r,k):
    x,y,z=pos
    turn(name,pos,[(r*.83,0),(r,.0018),(r*.81,.005)],k,10)
    turn('Pin',(x,y,z+.004),[(r*.30,0),(r*.31,.0033)],'ShadowBrass',8)
def plinth(w,d,k):
    box('Bevelled presentation rest',(0,0,.010),(w,d,.020),'Walnut',.005)
    box('Inset pad',(0,0,.021),(w-.017,d-.017,.015),k,.003)
def glasses():
    plinth(.238,.155,'WineVelvet')
    for x in (-.043,.043):
        # One closed lathe profile across each barrel and its concave lens seats: no concentric z-fighting.
        o=turn('Lathed binocular barrel',(x,0,.064),
             [(.004,-.065),(.013,-.0655),(.017,-.0628),(.019,-.063),(.023,-.060),(.022,-.055),(.024,-.049),(.023,-.038),(.030,-.020),
              (.036,.027),(.038,.040),(.037,.048),(.032,.055),(.027,.054),(.026,.046),(.023,.043),(.005,.044)],
             'PatinaTeal',24,bands={0:'Lens',1:'Lens',2:'Lens',3:'Gilt',4:'Iron',5:'ShadowBrass',6:'Iron',9:'ShadowBrass',10:'Gilt',11:'Gilt',12:'ShadowBrass',13:'Lens',14:'Lens',15:'Lens'})
        # Reorient complete barrel to face player (-Y).
        for v in o.data.vertices:
            y,z=v.co.y,v.co.z-.064;v.co.y=-z;v.co.z=.064+y
    box('Bridge',(0,-.006,.061),(.058,.044,.019),'ShadowBrass',.004)
    turn('Thumb ring',(0,.027,.087),[(.013,-.019),(.013,-.001),(.016,.002),(.016,.009),(.013,.013)],
         'Gilt',16,bands={0:'Iron',2:'ShadowBrass'})
    for i in range(12):
        a=i*tau/12
        box('Focus wheel knurl',(.016*cos(a),.027+.016*sin(a),.092),(.004,.0028,.0065),'Gilt',.00045,a)
def fan():
    center=(0,-.107)
    def p(a,r,h):
        x=center[0]+r*sin(a);y=center[1]+r*cos(a)
        return (x,y,.014+h+y*.18+.020)
    n=28; angles=[-.99+1.98*i/n for i in range(n+1)]
    ring=[.074,.131,.151,.184]; vs=[]; fs=[]; ks=[]
    def z(i,j):
        a=angles[i];r=ring[j]
        return p(a,r,(.003 if i%2 else -.0004)*j)
    for th in (0,.003):
        vs += [(q[0],q[1],q[2]-th) for j in range(4) for i in range(n+1) for q in [z(i,j)]]
    sl=len(vs)//2;s=n+1
    for j in range(3):
        for i in range(n):
            a=j*s+i
            fs.extend(((a,a+1,a+1+s,a+s),(a+sl,a+sl+s,a+1+s+sl,a+1+sl)))
            ks.extend((('Silk' if j==0 else 'Ivory' if j==1 else 'PatinaTeal'),'PatinaTeal'))
    border=list(range(s))+[j*s+n for j in range(1,4)]+list(range(3*s+n-1,3*s-1,-1))+[2*s,s]
    for u,v in zip(border,border[1:]+border[:1]):fs.append((u,v,v+sl,u+sl));ks.append('ShadowBrass')
    geom('Properly closed pleated silk leaf',vs,fs,ks)
    for i in range(15):
        a=angles[i*2]; end=.153 if i not in (0,14) else .184
        h=-.0062 if i not in (0,14) else -.004
        tube('Walnut fan rib',[p(a,r,h) for r in (.032,.055,.082,end)],
             [.00155,.00265,.003,.0032],'Walnut' if i not in (0,14) else 'Gilt',7)
    turn('Unified rib heel',(0,-.104,.013),[(.008,-.008),(.013,-.005),(.014,.002),(.011,.007)],'Walnut',14)
    for a in (-.93,.0,.93):
        pts=[p(a,.006,-.004),p(a,.023,-.005),p(a,.041,-.0062)]
        if a==0: pts=[(x+.0018,y,z+.0019) for x,y,z in pts]
        tube('Root fan guard',pts,.0023,'Walnut',5)
    for a in (-.83,-.55,-.28,0,.28,.55,.83):
        coords=[p(a+.018*sin(i*2),.165+i*.003,.0038) for i in range(4)]
        tube('Stitched gilded foliage',coords,.0018,'Gilt',5)
    turn('Chased pivot',(0,-.107,.013),[(.011,0),(.013,.005),(.010,.012)],'Gilt',14)
    pts=[(0,-.107,.014),(.009,-.122,.017),(.016,-.130,.013),(.023,-.135,.009),(.021,-.146,.007)]
    tube('Tassel cord',pts,.0021,'Gilt',6)
    turn('Tassel head',(.021,-.147,0),[(.009,0),(.011,.004),(.006,.013),(.004,.018)],'WineVelvet',12,ratio=1.42)
    for a in range(5):
        x=.021+(a-2)*.0039
        tube('Tassel fringe',[(x,-.150,.008),(x*1.05,-.164,.0031),(x*1.10,-.174,.0028+a*.00032)],.00125,'WineVelvet',5)
    bpy.context.view_layer.update()
    leveled=Matrix.Rotation(-.125,4,'X')
    for ob in bpy.context.scene.objects: ob.matrix_world=leveled@ob.matrix_world
def perfume():
    turn('Octagonal porcelain perfume bottle',(-.056,.025,0),
         [(.049,0),(.060,.006),(.065,.028),(.061,.078),(.051,.114),(.026,.135),(.021,.156)],
         'Porcelain',12,bands={0:'ShadowBrass',1:'PatinaTeal',4:'Ivory'})
    turn('Plated brass nozzle collar',(-.056,.025,0),
         [(.022,.145),(.026,.151),(.026,.162),(.020,.166),(.016,.180),(.013,.187)],'Gilt',18,
         bands={0:'ShadowBrass',2:'ShadowBrass'})
    tube('Atomizer spray head',[(-.057,.024,.183),(-.058,-.010,.183),(-.064,-.030,.184)],
         [.010,.008,.0075],'Gilt',10)
    turn('Dry spray aperture',(-.064,-.031,.184),[(.005,-.001),(.006,.003),(.004,.0045)],'Iron',12,axis='y')
    for a in range(0,12,2):
        ang=a*tau/12
        def f(r,z):return (-.056+r*cos(ang),.025+r*sin(ang),z)
        tube('Hand-painted brass flutes',[f(.064,.036),f(.063,.057),f(.061,.077),f(.055,.098),f(.047,.115)],.0025,'Gilt',5)
    pts=[(-.04,.029,.18),(-.001,.033,.172),(.045,.035,.146),(.085,.043,.111),
        (.116,.022,.078),(.120,-.027,.061),(.105,-.058,.051),(.077,-.067,.043)]
    dense=[]
    for p,q in zip(pts[:-1],pts[1:]):
        for j in range(3):
            dense.append(tuple(a+(b-a)*j/3 for a,b in zip(p,q)))
    dense.append(pts[-1])
    tube('Braided rubber hose',dense,.0064,'WineVelvet',8,braid=True)
    turn('Velvet squeeze bulb',(.047,-.073,.034),[(.018,-.057),(.027,-.041),(.035,-.018),
         (.036,.006),(.031,.024),(.022,.037),(.014,.043)],'WineVelvet',18,ratio=.93,axis='x',
         bands={1:'PatinaTeal',4:'ShadowBrass'})
def paint():
    w=.350; d=.244
    box('Workshop carrier',(0,0,.010),(w,d,.020),'Walnut',.004)
    box('Enamel dry palette',(0,0,.024),(w-.023,d-.023,.014),'Ivory',.005)
    for x in (-.171,.171):
        box('Chipped raised long edge',(x,0,.030),(.021,d-.012,.026),'Iron',.003)
    for y in (-.121,.121):
        box('Chipped raised short edge',(0,y,.030),(w-.005,.018,.026),'Iron',.004)
    for x,y,k in ((-.094,.033,'PigmentBlue'),(.012,.038,'Ochre'),(.116,.021,'PatinaTeal')):
        turn('Enamel pigment cup',(x,y,0),
             [(.033,.028),(.041,.032),(.044,.056),(.047,.061),(.047,.066),(.043,.068),
              (.039,.065),(.035,.049),(.027,.041),(.008,.041)],
             'Ivory',18,bands={0:'Iron',3:'ShadowBrass',7:k,8:k})
        turn('Pigment crust',(x-.005,y-.004,0),[(.015,.039),(.028,.044),(.025,.048),(.007,.052)],
             k,13,ratio=.82)
    for i,(a,k) in enumerate(((-.082,'PigmentBlue'),(-.047,'Ochre'))):
        x0=-.118+i*.041
        P=lambda x,y,z:(x+x0,y+a+(x*.08 if i else -x*.055),z)
        seg=[(-.028,.039,.0055),(.011,.038,.0076),(.069,.038,.0085),(.123,.038,.009),
             (.140,.038,.010),(.147,.038,.011),(.162,.040,.0094),(.177,.042,.0117),
             (.185,.043,.0108),(.193,.039,.012),(.217,.033,.0066)]
        tube('Sash brush, crimp and dyed bristles',[P(x,0,z) for x,z,r in seg], [r for x,z,r in seg],
             'Walnut',8,bands={4:'ShadowBrass',5:'Gilt',6:'ShadowBrass',7:'ShadowBrass',8:k,9:k})
def finish(name):
    bs=list(bpy.context.scene.objects)
    bpy.ops.object.select_all(action='SELECT')
    bpy.context.view_layer.objects.active=bs[0]
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    bpy.ops.object.join();o=bpy.context.object;o.name=o.data.name='SM_C7QD_'+name
    o.data.uv_layers.clear() if hasattr(o.data.uv_layers,'clear') else None
    for layer in list(o.data.uv_layers):o.data.uv_layers.remove(layer)
    bm=bmesh.new();bm.from_mesh(o.data)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bmesh.ops.triangulate(bm,faces=list(bm.faces),quad_method='BEAUTY',ngon_method='BEAUTY')
    floor=min(v.co.z for v in bm.verts)
    mid=[(min(v.co[i] for v in bm.verts)+max(v.co[i] for v in bm.verts))/2 for i in range(2)]
    for v in bm.verts: v.co-=Vector((*mid,floor))
    bm.to_mesh(o.data);bm.free()
    me=o.data;uv=me.uv_layers.new(name='UV1_Trim');uv2=me.uv_layers.new(name='UV2_Lightmap')
    n=ceil(sqrt(len(me.polygons)))
    for f in me.polygons:
        f.use_smooth=False
        k=me.materials[f.material_index]['finish'];y,x=divmod(list(PAL).index(k),4)
        normal=f.normal
        axis=max(range(3),key=lambda i:abs(normal[i]))
        u,v=[a for a in range(3) if a!=axis]
        for j,li in enumerate(f.loop_indices):
            co=me.vertices[me.loops[li].vertex_index].co
            U=.50+co[u]*1.5;V=.50+co[v]*1.8
            uv.data[li].uv=((x+min(.96,max(.04,U)))/4,(y+min(.96,max(.04,V)))/3)
            U2,V2=[(.14,.14),(.86,.14),(.14,.86)][j]
            uv2.data[li].uv=((f.index%n+U2)/n,(f.index//n+V2)/n)
    me.uv_layers.active=uv; uv.active_render=True
    # Coalesce finishes with identical metallic constants; trim UVs encode hue and local roughness.
    old=list(me.materials)
    keys=[GROUP[m['finish']] for m in old]
    ps=[keys[f.material_index] for f in me.polygons]
    unq=list(dict.fromkeys(keys))
    me.materials.clear()
    for key in unq:
        group='M_C7QD_'+key
        m=bpy.data.materials.get(group)
        if m is None:
            m=old[keys.index(key)].copy();m.name=group;m['finish_group']=key
        me.materials.append(m)
    for f,k in zip(me.polygons,ps): f.material_index=unq.index(k)
    color=me.color_attributes.new(name='BakedAO',type='BYTE_COLOR',domain='CORNER')
    me.color_attributes.active_color=color
    verts=[v.co.copy() for v in me.vertices]
    tree=BVHTree.FromPolygons(verts,[tuple(f.vertices) for f in me.polygons],all_triangles=True)
    rng=random.Random(172)
    for f in me.polygons:
        norm=f.normal.normalized()
        tangent=norm.cross(Vector((0,0,1) if abs(norm.z)<.89 else (0,1,0))).normalized()
        bitan=norm.cross(tangent)
        for li in f.loop_indices:
            v=verts[me.loops[li].vertex_index].lerp(f.center,.10)+norm*.0013
            occ=0.
            for _ in range(12):
                a=rng.random()*tau;b=rng.random()
                vec=norm*sqrt(1-b)+sqrt(b)*(cos(a)*tangent+sin(a)*bitan)
                _,_,_,dist=tree.ray_cast(v,vec,.058)
                occ+=0 if dist is None else (1-dist/.058)
            val=1-.54*occ/12;color.data[li].color=(val,val,val,1.)
    o.asset_mark();o.asset_data.description='Static Chapter 7 dressing; no text, emission, collider, or interactable state.'
    o['purpose']='Static background dressing only'
    bpy.context.scene.unit_settings.system='METRIC'
    for area in bpy.context.screen.areas:
        if area.type=='VIEW_3D':
            sp=area.spaces.active;sp.shading.color_type='MATERIAL'
            sp.region_3d.view_location=(0,0,.065)
            sp.region_3d.view_distance=.50
            sp.region_3d.view_rotation=Vector((.53,-1,.82)).to_track_quat('Z','Y')
    bpy.context.view_layer.update()
    return o
PROPS={'BoxOperaGlasses':glasses,'SalonFoldedFan':fan,'VanityAtomizer':perfume,'ScenicPaintTray':paint}
def render(o,name):
    sc=bpy.context.scene;sc.render.engine='CYCLES';sc.cycles.samples=8;sc.cycles.use_denoising=True;sc.cycles.max_bounces=5
    sc.render.resolution_x=660;sc.render.resolution_y=485;sc.render.resolution_percentage=100
    sc.world=bpy.data.worlds.new('Ambient');sc.world.use_nodes=True
    bg=next(n for n in sc.world.node_tree.nodes if n.type=='BACKGROUND')
    bg.inputs[0].default_value=(.23,.27,.40,1);bg.inputs[1].default_value=.24
    # Enable authored AO in the inspection views; FBX material itself stays a simple image chain.
    for m in o.data.materials:
        ns=m.node_tree.nodes; links=m.node_tree.links
        bs=next(n for n in ns if n.type=='BSDF_PRINCIPLED')
        tx=bs.inputs['Base Color'].links[0].from_socket
        ao=ns.new('ShaderNodeVertexColor');ao.layer_name='BakedAO'
        mul=ns.new('ShaderNodeMixRGB');mul.blend_type='MULTIPLY';mul.inputs[0].default_value=.74
        links.new(tx,mul.inputs[1]);links.new(ao.outputs['Color'],mul.inputs[2]);links.new(mul.outputs['Color'],bs.inputs['Base Color'])
    floor=box('Review background only',(0,0,-.025),(5,5,.049),'Walnut',0)
    m=bpy.data.materials.new('Blue grey background');m.diffuse_color=(.070,.084,.116,1)
    floor.data.materials[0]=m
    m.use_nodes=True
    b=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    b.inputs['Base Color'].default_value=(.032,.039,.056,1)
    b.inputs['Roughness'].default_value=.82
    for label,xyz,w,col,size in [
        ('Practical',(-.34,-.38,.59),12,(1.,.78,.57),.32),
        ('House bounce',(.39,-.17,.41),6,(.63,.73,1.),.52),
        ('Rim',(.15,.35,.46),11,(1.,.86,.67),.28)]:
        d=bpy.data.lights.new(label,'AREA');d.energy=w;d.color=col;d.shape='DISK';d.size=size
        l=bpy.data.objects.new(label,d);sc.collection.objects.link(l);l.location=xyz
        l.rotation_euler=(-l.location).to_track_quat('-Z','Y').to_euler()
    d=bpy.data.cameras.new('Camera');c=bpy.data.objects.new('Camera',d);sc.collection.objects.link(c);sc.camera=c
    d.type='ORTHO'; d.ortho_scale=max(o.dimensions)*1.42
    if name=='VanityAtomizer':d.ortho_scale*=1.16
    miny=min(v.co.y for v in o.data.vertices);maxy=max(v.co.y for v in o.data.vertices)
    minx=min(v.co.x for v in o.data.vertices);maxx=max(v.co.x for v in o.data.vertices)
    target=Vector(((minx+maxx)/2,(miny+maxy)/2,o.dimensions.z*.44))
    for label,xyz in [('hero',(.44,-.84,.66)),('detail',(-.35,.32,1.1))]:
        c.location=xyz;c.rotation_euler=(target-c.location).to_track_quat('-Z','Y').to_euler()
        sc.render.filepath=str(PRE/f'{name}_{label}.png');bpy.ops.render.render(write_still=True)
if __name__=='__main__':
    only=sys.argv[sys.argv.index('--only')+1] if '--only' in sys.argv else None
    props={k:v for k,v in PROPS.items() if only in (None,k)}
    if '--render' in sys.argv:
        for name in props:
            bpy.ops.wm.open_mainfile(filepath=str(P/f'C7QD_{name}.blend'));render(bpy.context.scene.objects[0],name)
    else:
        stats=json.loads((P/'Budget.json').read_text()) if only and (P/'Budget.json').is_file() else {}
        for name,fn in props.items():
            bpy.ops.wm.read_factory_settings(use_empty=True);bpy.context.preferences.filepaths.save_version=0
            maps();fn();o=finish(name)
            assert len(bpy.context.scene.objects)==1 and len(o.data.polygons)<3000
            stats[name]={'tris':len(o.data.polygons),'m':[round(x,4) for x in o.dimensions],'materials':[m.name for m in o.data.materials]}
            bpy.ops.wm.save_as_mainfile(filepath=str(P/f'C7QD_{name}.blend'),compress=True)
            bpy.ops.export_scene.fbx(filepath=str(EX/f'{o.name}.fbx'),use_selection=True,axis_forward='-Z',axis_up='Y',
                                     apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,
                                     use_triangles=True,mesh_smooth_type='FACE',add_leaf_bones=False,
                                     path_mode='COPY',embed_textures=True,colors_type='SRGB',bake_anim=False)
        (P/'Budget.json').write_text(json.dumps(stats,indent=2)+'\n')

