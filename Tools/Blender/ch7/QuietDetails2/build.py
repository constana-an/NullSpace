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
def small_cloth(name,center,w,d,h,k,yaw=0):
    x,y,z=center
    shape=[(-.47,-.47),(.39,-.50),(.50,-.37),(.49,.43),(.35,.49),(-.40,.48),(-.51,.34),(-.50,-.31)]
    vs=[]
    for s,e in ((.88,0),(1,.28),(1,.69),(.89,1)):
        for a,b in shape:
            xx=a*w*s;yy=b*d*s
            vs.append((x+xx*cos(yaw)-yy*sin(yaw),y+xx*sin(yaw)+yy*cos(yaw),z+e*h))
    fs=[]
    for j in range(3):
        for i in range(8):
            u=j*8+i;v=j*8+(i+1)%8
            fs.append((u,v,v+8,u+8))
    fs.extend((tuple(reversed(range(8))),tuple(range(24,32))))
    return geom(name,vs,fs,[k]*len(fs))

def umbrella():
    # Solid wrapped fabric: eight recognizable spiral gored panels, actual ribs along the wrap,
    # then a stitched strap made as another section of the same closed surface.
    profile=[(-.218,.012),(-.205,.021),(-.178,.034),(-.142,.043),(-.090,.047),
             (-.045,.044),(-.029,.045),(-.013,.043),(.025,.039),(.064,.034),
             (.107,.026),(.159,.018),(.200,.012),(.221,.006)]
    N=24;vs=[];fs=[];ks=[]
    z=.047
    for j,(x,r) in enumerate(profile):
        for i in range(N):
            a=i*tau/N+.79*(x+.218)/.44
            m=.79 if i%3==0 else 1.0 if i%3==1 else .93
            d= r if j in (5,6,7) else m*r
            vs.append((x,.88*d*cos(a),z+d*sin(a)))
    for j in range(len(profile)-1):
        for i in range(N):
            a=j*N+i;b=j*N+(i+1)%N
            fs.append((a,b,b+N,a+N))
            ks.append('WineVelvet' if j in (5,6) else 'Iron' if i%3==2 else 'PatinaTeal')
    fs += [tuple(reversed(range(N))),tuple(range(len(vs)-N,len(vs)))];ks+=['Iron','Iron']
    geom('Rolled canopy with integrated retaining strap',vs,fs,ks)
    turn('Brass ferrule',(.217,0,z),[(.010,-.007),(.011,.004),(.008,.015),(.006,.032)],'Gilt',16,
         axis='x',bands={0:'ShadowBrass',2:'Iron'})
    turn('Collar at the handle',(-.212,0,z),[(.015,-.022),(.017,-.014),(.018,-.008),(.016,.008)],'Gilt',16,
         axis='x',bands={1:'ShadowBrass'})
    pts=[(-.230,0,z),(-.269,0,z),(-.297,.004,z),(-.315,.016,z),(-.319,.032,z),
         (-.313,.047,z),(-.298,.056,z),(-.281,.055,z),(-.272,.046,z),(-.267,.033,z)]
    tube('Steam bent walnut crook',pts,[.010,.011,.011,.012,.012,.012,.0115,.011,.010,.009],'Walnut',10,
         bands={8:'ShadowBrass'})
    # Fastener pressed into the band, not a separate interactive switch.
    turn('Quiet dress snap',(-.024,-.002,.090),[(.011,-.003),(.012,.002),(.010,.005)],'ShadowBrass',14)
    # Two low walnut rests give the cloth and the handle real surface contact.
    for x,w,d in ((-.128,.057,.095),(.106,.057,.062)):
        box('Cloakroom rest foot',(x,0,.008),(w,d,.016),'Walnut',.004)
    box('Tip-side lift',(.106,0,.020),(.049,.057,.011),'WineVelvet',.002)

def coin():
    turn('Cast oval counter dish',(0,0,0),
         [(.103,0),(.138,.005),(.155,.014),(.166,.027),(.165,.033),(.156,.037),
          (.143,.033),(.125,.022),(.090,.016),(.011,.015)],'ShadowBrass',32,.67,
         bands={1:'Iron',3:'Gilt',4:'Gilt',5:'Gilt',7:'Walnut',8:'Walnut'})
    for x,y,r,z,clr in ((-.052,.024,.021,.018,'ShadowBrass'),(-.017,.016,.018,.018,'Gilt'),
                          (.027,.007,.020,.017,'ShadowBrass'),(.064,-.010,.016,.020,'Gilt'),
                          (-.061,-.028,.018,.018,'Gilt'),(-.015,-.025,.018,.019,'ShadowBrass')):
        turn('Unmarked turned coin', (x,y,z),
             [(r*.92,-.008),(r,-.0015),(r,.003),(r*.91,.005),(r*.81,.004),(r*.66,.0038),(r*.19,.0047)],
             clr,18,bands={1:'Gilt',3:'ShadowBrass',4:clr,5:clr})
    for x in (-.12,.12):
        pts=[(x,-.042,.024),(x*1.24,-.050,.026),(x*1.45,-.038,.029),(x*1.53,-.019,.031),
             (x*1.56,0,.031),(x*1.53,.019,.031),(x*1.45,.038,.029),(x*1.24,.050,.026),(x,.042,.024)]
        tube('Cast loop ear',pts,.006,'Gilt',8)

def rosin():
    small_cloth('Folded wool string cloth',(0,0,0),.281,.183,.017,'PatinaTeal',.055)
    small_cloth('Fold-over cloth edge',(-.038,.022,.015),.180,.110,.013,'Silk',-.13)
    # Maple carrier and amber rosin cake, with inset edges and a worn chamfer.
    box('Rosin wooden shoe',(-.051,.016,.039),(.094,.059,.024),'Walnut',.006,.12)
    box('Rosin block',(-.049,.017,.060),(.080,.047,.029),'Ochre',.007,.12)
    for j in range(5):
        x=-.080+j*.014
        tube('Used bow track',[(x,-.002,.073),(x+.009,.009,.075),(x+.011,.025,.074)],
             .00155,'ShadowBrass',5)
    # Rolled spare string without any glyphs or puzzle symbols.
    X,Y=.075,-.014
    ps=[]
    for i in range(42):
        a=i*tau/19
        r=.029+i*.000245
        ps.append((X+r*cos(a),Y+r*sin(a),.0170+i*.000064))
    tube('Two turns of spare string',ps,.00145,'Gilt',6)
    box('String paper wrap',(.074,-.047,.021),(.032,.017,.012),'Ivory',.002,-.16)
    box('Violin mute foot bridge',(.058,.048,.029),(.059,.020,.034),'Iron',.004,.16)
    for x in (.039,.058,.077):
        box('Mute broad ridge',(x,.047+(x-.057)*.16,.044),(.012,.016,.014),'Walnut',.001,.16)
    for x in (-.115,-.088,-.061,-.034,-.007,.02,.047,.074,.101):
        tube('Visible cloth overlock',[(x,-.081+x*.056,.013),(x+.003,-.078+x*.056,.017),(x+.007,-.076+x*.056,.013)],
             .00128,'Ivory',5)

def sugar():
    x=-.024
    # Continuous turned hollow shell down into the interior and back to the center.
    turn('Glazed flared sugar bowl',(x,.012,0),
         [(.048,0),(.060,.009),(.061,.017),(.057,.025),(.067,.041),(.076,.061),
          (.078,.072),(.076,.080),(.069,.081),(.068,.074),(.068,.064),(.061,.048),
          (.052,.031),(.031,.024),(.008,.022)],'Ivory',32,
         bands={0:'Gilt',2:'Porcelain',4:'Porcelain',5:'Porcelain',7:'Gilt',10:'Porcelain'})
    for q in (-1,1):
        pts=[(x+q*a,y,.012+z) for a,y,z in ((.067,.014,.047),(.085,.014,.056),
              (.100,.010,.052),(.102,.010,.039),(.092,.012,.025),(.062,.014,.023))]
        tube('Gilt wire handles',pts,.006,'Gilt',8,bands={1:'ShadowBrass'})
    for i,(dx,dy,z,a) in enumerate(((-.023,.001,.037,.10),(.006,-.015,.039,-.26),
                    (.023,.009,.039,.16),(-.009,.023,.040,.38),(.007,.003,.060,.47),
                    (-.025,.021,.061,-.29),(.008,-.026,.059,-.25))):
        o=box('Faceted ivory sugar cube',(x+dx,.012+dy,z),(.025,.025,.023),'Ivory',.003,a)
        o.rotation_euler.x=.08 if i%3==0 else -.05
        o.rotation_euler.y=-.17 if i%4==1 else .06
    lid=turn('Rested open lid',(.095,.060,.010),
         [(.064,-.006),(.071,-.001),(.072,.004),(.068,.010),(.048,.025),(.019,.034),
          (.015,.049),(.017,.057),(.013,.063)],'Ivory',28,bands={1:'Gilt',2:'Gilt',5:'Porcelain',6:'Gilt',7:'Gilt'})
    bpy.context.view_layer.update()
    pivot=Vector((.095,.060,.016))
    R=Matrix.Rotation(.75,4,'X')
    for v in lid.data.vertices:v.co=pivot+R.to_3x3()@(v.co-pivot)
    # Move the bottom edge back to the tabletop rather than suspending it from the bowl.
    z0=min(v.co.z for v in lid.data.vertices)
    for v in lid.data.vertices:v.co.z-=z0
    # One dished teaspoon profile with a neck that visibly seats on the handle.
    s=turn('Shallow spoon bowl',(.118,-.078,.006),
           [(.014,0),(.021,.004),(.024,.009),(.022,.012),(.020,.011),(.016,.007),(.006,.005)],
           'ShadowBrass',18,.64,bands={1:'Gilt',2:'Gilt',3:'Gilt'})
    tube('Raised spoon stem',[(.103,-.076,.010),(.078,-.083,.010),(.038,-.097,.008),
          (.012,-.106,.007),(-.010,-.113,.008),(-.021,-.117,.009)],
         [.0045,.004,.0032,.0042,.0056,.0052],'Gilt',8)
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
PROPS={'CloakroomUmbrella':umbrella,'BoxOfficeChangeDish':coin,'PitRosinAndStrings':rosin,'BuffetSugarBowl':sugar}
def render(o,name):
    sc=bpy.context.scene;sc.render.engine='CYCLES';sc.cycles.samples=9;sc.cycles.use_denoising=True;sc.cycles.max_bounces=5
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
    if name=='BuffetSugarBowl':d.ortho_scale*=1.13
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
            bpy.ops.wm.open_mainfile(filepath=str(P/f'C7QD2_{name}.blend'));render(bpy.context.scene.objects[0],name)
    else:
        stats=json.loads((P/'Budget.json').read_text()) if only and (P/'Budget.json').is_file() else {}
        for name,fn in props.items():
            bpy.ops.wm.read_factory_settings(use_empty=True);bpy.context.preferences.filepaths.save_version=0
            maps();fn();o=finish(name)
            assert len(bpy.context.scene.objects)==1 and len(o.data.polygons)<3000
            stats[name]={'tris':len(o.data.polygons),'m':[round(x,4) for x in o.dimensions],'materials':[m.name for m in o.data.materials]}
            bpy.ops.wm.save_as_mainfile(filepath=str(P/f'C7QD2_{name}.blend'),compress=True)
            bpy.ops.export_scene.fbx(filepath=str(EX/f'{o.name}.fbx'),use_selection=True,axis_forward='-Z',axis_up='Y',
                                     apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,
                                     use_triangles=True,mesh_smooth_type='FACE',add_leaf_bones=False,
                                     path_mode='COPY',embed_textures=True,colors_type='SRGB',bake_anim=False)
        (P/'Budget.json').write_text(json.dumps(stats,indent=2)+'\n')

