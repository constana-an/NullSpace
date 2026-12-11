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

def hat():
    # Brass milliner block, supporting a dark silk stage top hat with asymmetrical rolled brim.
    turn('Turned wooden display block',(0,0,0),
         [(.099,0),(.115,.006),(.115,.017),(.103,.024),(.069,.027),(.055,.042),
          (.057,.068),(.072,.078),(.068,.089)],'Walnut',24,.83,bands={0:'ShadowBrass',5:'Gilt'})
    # Folded brim -> crown band -> domed top, as one uninterrupted shell.
    rows=[(.130,.076),(.153,.080),(.164,.091),(.160,.102),(.145,.110),
          (.116,.111),(.104,.117),(.103,.131),(.105,.155),(.104,.164),
          (.101,.226),(.107,.269),(.105,.279),(.097,.288),(.075,.292),(.012,.295)]
    N=36;vs=[];fs=[];ks=[]
    for r,z in rows:
        brim=max(0,min(1,(r-.106)/.052))
        for i in range(N):
            a=i*tau/N
            # Higher sides but lower front and back, with a slight sitter's tilt.
            Z=z+brim*(.014*cos(2*a)+.003*sin(a))+.008*cos(a)*(z/.295)**2
            vs.append((r*cos(a)+.009*(z/.30)**2,r*.82*sin(a),Z))
    bands={1:'Iron',2:'PatinaTeal',3:'Iron',4:'Iron',6:'ShadowBrass',7:'WineVelvet',8:'WineVelvet',9:'Iron'}
    for j in range(len(rows)-1):
        for i in range(N):
            a=j*N+i;b=j*N+(i+1)%N
            fs.append((a,b,b+N,a+N));ks.append(bands.get(j,'Iron'))
    fs += [tuple(reversed(range(N))),tuple(range(len(vs)-N,len(vs)))];ks+=['Iron','Iron']
    geom('Wrapped felt top hat with curled brim',vs,fs,ks)
    # Small buckle with visibly open center, metal corners and no logo.
    pts=[(-.024,-.083,.133),(-.028,-.087,.153),(-.024,-.086,.163),
         (.022,-.086,.164),(.027,-.088,.156),(.025,-.087,.135),(.019,-.086,.130),(-.024,-.083,.133)]
    tube('Open gilt ribbon buckle',pts,.0043,'Gilt',7)
    box('Buckle tongue',(0,-.088,.147),(.040,.006,.005),'ShadowBrass',.001)
    box('Folded ribbon wing',(.055,-.074,.146),(.051,.013,.025),'WineVelvet',.003,.40)

def seam():
    turn('Low carved patching block',(0,0,0),
         [(.130,0),(.150,.006),(.151,.015),(.146,.024),(.132,.028),(.014,.028)],
         'Walnut',24,.78,bands={1:'ShadowBrass',3:'Ochre'})
    small_cloth('Folded patch canvas',(-.033,.015,.025),.179,.141,.019,'Ivory',.18)
    small_cloth('Upper patched edge',(-.043,.024,.040),.151,.104,.016,'Silk',.07)
    # Old stitches in an intentional off-center seam, each a closed form.
    for i in range(8):
        x=-.110+i*.018;y=-.006+i*.0037
        tube('Reinforced cross seam',[(x-.003,y-.008,.054),(x,y,.059),(x+.005,y+.006,.054)],
             .0017,'Ivory',5)
    for i in range(7):
        x=-.101+i*.020;y=-.023+x*.20
        box('Folded canvas corner lip',(x,y,.046),(.013,.019,.010),'Ivory',.002,.16)
    # Upholsterer's wooden seam roller: small, blunt, distinct from any lever or scene control.
    y=-.060
    tube('Tapered walnut roller handle',[(x,y+dy,z) for x,dy,z in ((-.125,0,.035),(-.093,0,.037),
          (-.041,0,.036),(.008,.003,.037),(.039,.005,.038),(.072,.011,.044),(.083,.017,.047))],
         [.007,.010,.012,.010,.008,.006,.005],'Walnut',8,bands={4:'Gilt',5:'Iron'})
    # roller barrel on a transverse pin, with molded rounded ends.
    turn('Polished brass seam wheel',(.090,-.047,.048),
         [(.014,-.017),(.020,-.014),(.022,-.009),(.022,.009),(.019,.014),(.013,.018)],
         'Gilt',18,axis='y',bands={0:'ShadowBrass',3:'ShadowBrass'})

def coil():
    # Stored jute, a broad reel with staggered winding and no attached load or socket.
    turn('Main reel drum',(0,0,0),
         [(.097,0),(.125,.007),(.128,.015),(.122,.024),(.077,.034),(.078,.099),
          (.121,.109),(.127,.118),(.123,.127),(.110,.132),(.044,.135),(.025,.131),(.012,.128)],
         'Walnut',28,bands={1:'Iron',2:'ShadowBrass',6:'Iron',7:'ShadowBrass',10:'Gilt'})
    N=88
    ps=[]
    for i in range(N+1):
        t=i/N;a=t*tau*5.45
        r=.0845+.001*sin(a*.86)
        ps.append((r*cos(a),r*sin(a),.036+.063*t))
    tube('Separate continuous hemp layers',ps,.0044,'Ochre',7,braid=False)
    # Outer loose tail lies on the table; no inline hooks or control iconography.
    # It overlaps the lowest winding before leaving tangentially.
    pts=[(.085,-.001,.036),(.102,-.025,.029),(.133,-.048,.018),(.156,-.061,.010),
         (.179,-.063,.007),(.203,-.057,.006),(.222,-.043,.006),(.235,-.020,.006)]
    tube('Unloaded loose end',pts,.0049,'Ochre',8,bands={6:'Ivory'})
    for i in range(6):
        a=(i+.5)*tau/6
        x=.087*cos(a);y=.087*sin(a)
        turn('Reel flange rivet',(x,y,0),[(.006,.130),(.007,.134),(.0052,.139)],'ShadowBrass',9)
    turn('Recessed hub lip',(0,0,0),
         [(.031,.122),(.037,.136),(.037,.145),(.031,.149),(.023,.149),(.021,.139),(.010,.135)],
         'Iron',20,bands={1:'Gilt',2:'ShadowBrass',3:'Iron'})
def bootpair():
    # Combined outsole, vamp and folded calf opening built as one ringed solid per boot.
    rings=[
    # (x radii, y half-length, y center, z)
       (.066,.138,-.027,0),(.072,.144,-.027,.006),(.073,.144,-.026,.014),(.071,.140,-.027,.023),
       (.067,.133,-.023,.035),(.061,.113,-.005,.054),(.057,.095,.013,.067),
       (.054,.074,.040,.082),(.055,.064,.051,.115),(.055,.067,.047,.162),
       (.058,.071,.046,.204),(.059,.073,.043,.217),(.053,.065,.043,.224),
       (.046,.057,.043,.220),(.044,.054,.044,.202),(.041,.048,.045,.165),(.025,.029,.054,.148)]
    N=24
    for sx,sy,yaw,fold in ((-.085,.014,.15,1),(.092,-.009,-.20,-1)):
        vs=[];fs=[];ks=[]
        def p(x,y,z):return (sx+x*cos(yaw)-y*sin(yaw),sy+x*sin(yaw)+y*cos(yaw),z)
        for j,(rx,ry,cy,z) in enumerate(rings):
            for i in range(N):
                a=i*tau/N
                x=rx*cos(a);y=cy+ry*sin(a)
                if j<7 and sin(a)<0: x*=1+.09*(-sin(a))
                zz=z+(fold*.006*sin(a)+.004*cos(2*a) if j>=9 else 0)
                vs.append(p(x,y,zz))
        for j in range(len(rings)-1):
            for i in range(N):
                a=j*N+i;b=j*N+(i+1)%N
                fs.append((a,b,b+N,a+N))
                k='Iron' if j in (0,1,14,15) else 'ShadowBrass' if j==2 else 'PatinaTeal' if j>=12 else 'Walnut' if j in (3,4,10,11) else 'Iron'
                if j==5 and sin(i*tau/N)<-.46: k='Walnut'
                ks.append(k)
        fs+=[tuple(reversed(range(N))),tuple(range(len(vs)-N,len(vs)))];ks+=['Iron','Iron']
        geom('Closed leather boot with real opening',vs,fs,ks)
        # Front tongue and cross lace track connect to the vamp.
        q=[(0,-.080,.052),(0,-.057,.077),(0,-.027,.111),(0,-.025,.146),(0,-.024,.187)]
        tube('Folded tongue',[p(*v) for v in q],[.010,.014,.015,.016,.016],'Walnut',7)
        for i in range(4):
            z=.093+i*.027
            y=-.043 if i==0 else -.031
            a=-.017 if i%2==0 else .017
            tube('Cross-lace segment',[p(a,y+.003,z),p(0,y-.006,z+.004),p(-a,y+.004,z+.014)],
                 .0028,'Ochre',6)
        box('Rear pull tab',p(0,.111,.203),(.024,.019,.043),'Walnut',.004,yaw)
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
    me=o.data;me.update();uv=me.uv_layers.new(name='UV1_Trim');uv2=me.uv_layers.new(name='UV2_Lightmap')
    n=ceil(sqrt(len(me.polygons)))
    bmin=[min(v.co[i] for v in me.vertices) for i in range(3)]
    bmax=[max(v.co[i] for v in me.vertices) for i in range(3)]
    for f in me.polygons:
        f.use_smooth=False
        k=me.materials[f.material_index]['finish'];y,x=divmod(list(PAL).index(k),4)
        normal=f.normal
        axis=max(range(3),key=lambda i:abs(normal[i]))
        u,v=[a for a in range(3) if a!=axis]
        for j,li in enumerate(f.loop_indices):
            co=me.vertices[me.loops[li].vertex_index].co
            U=.10+.80*(co[u]-bmin[u])/max(.08,bmax[u]-bmin[u]);V=.10+.80*(co[v]-bmin[v])/max(.08,bmax[v]-bmin[v])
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
PROPS={'CostumeTopHat':hat,'CanvasSeamKit':seam,'SpareHempReel':coil,'DressingStageBoots':bootpair}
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
    if name=='CostumeTopHat':d.ortho_scale*=1.18
    if name=='DressingStageBoots':d.ortho_scale*=1.20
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
            bpy.ops.wm.open_mainfile(filepath=str(P/f'C7QD3_{name}.blend'));render(bpy.context.scene.objects[0],name)
    else:
        stats=json.loads((P/'Budget.json').read_text()) if only and (P/'Budget.json').is_file() else {}
        for name,fn in props.items():
            bpy.ops.wm.read_factory_settings(use_empty=True);bpy.context.preferences.filepaths.save_version=0
            maps();fn();o=finish(name)
            assert len(bpy.context.scene.objects)==1 and len(o.data.polygons)<4200
            stats[name]={'tris':len(o.data.polygons),'m':[round(x,4) for x in o.dimensions],'materials':[m.name for m in o.data.materials]}
            bpy.ops.wm.save_as_mainfile(filepath=str(P/f'C7QD3_{name}.blend'),compress=True)
            bpy.ops.export_scene.fbx(filepath=str(EX/f'{o.name}.fbx'),use_selection=True,axis_forward='-Z',axis_up='Y',
                                     apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,
                                     use_triangles=True,mesh_smooth_type='FACE',add_leaf_bones=False,
                                     path_mode='COPY',embed_textures=True,colors_type='SRGB',bake_anim=False)
        (P/'Budget.json').write_text(json.dumps(stats,indent=2)+'\n')

