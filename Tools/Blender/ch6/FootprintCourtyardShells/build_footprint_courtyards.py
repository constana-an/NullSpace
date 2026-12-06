"""Inn threshold scenery props for NULL SPACE / Snow Inn."""
import bpy, bmesh, math, random, json, sys, os
from pathlib import Path
from mathutils import Vector, Matrix
from math import pi
base=Path(__file__).resolve().parent
out=(base/'../../../../Assets/_Project/Art/Models/Parts/SnowInnFootprintCourtyards').resolve()
bpy.ops.wm.read_factory_settings(use_empty=True)
rng=random.Random(602)
sc=bpy.context.scene
sc.name='00 / Snow Inn - Footprint Courtyards'
sc.unit_settings.system='METRIC'
colors={}
def mat(name,h,s):
    def lin(c): return c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4
    m=bpy.data.materials.new('M_FY_'+name)
    col=tuple(lin(int(h[i:i+2],16)/255) for i in (0,2,4))+(1,)
    m.diffuse_color=col
    p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    p.inputs['Base Color'].default_value=col;p.inputs['Roughness'].default_value=1-s
    colors[m.name]={'baseColorSRGB':'#'+h,'smoothness':s,'metallic':0,'emissionMultiplier':0,'baseMap':None}
    return m
snow=mat('Snow','D9DAEF',.18); frost=mat('SnowShade','AEB4D4',.17)
basalt=mat('Basalt','484D63',.25); stone=mat('BasaltFace','656A80',.27)
wood=mat('Cedar','6B4B38',.30); bark=mat('DarkCedar','3A2A24',.25)
indigo=mat('Indigo','2F3566',.34); rope=mat('Hemp','A28D6C',.26); oyster=mat('IvoryPaint','E6D8C3',.21)
cur=None
def place(o,n,m,b=0):
    o.name=n
    for c in list(o.users_collection): c.objects.unlink(o)
    cur.objects.link(o);o.data.materials.append(m)
    if b:
        v=o.modifiers.new('Edge_Break','BEVEL');v.width=b;v.segments=1
    return o
def mesh(n,verts,faces,m,b=0):
    data=bpy.data.meshes.new(n);data.from_pydata(verts,[],faces);data.update()
    bm=bmesh.new();bm.from_mesh(data);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(data);bm.free()
    o=bpy.data.objects.new(n,data);cur.objects.link(o);return place(o,n,m,b)
def box(n,p,d,m,b=.01,rz=0):
    bpy.ops.mesh.primitive_cube_add(size=1,location=p);o=bpy.context.object
    o.dimensions=d;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);o.rotation_euler[2]=rz
    return place(o,n,m,b)
def bars(n,a,b,w,d,m):
    a,b=Vector(a),Vector(b); v=b-a
    o=box(n,(a+b)/2,(w,d,v.length),m,min(w,d)*.12);o.rotation_euler=v.to_track_quat('Z','Y').to_euler()
    return o
def ringrock(n,p,rx,ry,high,m,count=8,snowcap=False):
    rnd=[rng.uniform(.88,1.09) for _ in range(count)]
    rings=[(.79,0),(1,.20),(.91,.75),(.55,1)]
    verts=[(p[0]+rx*k*rnd[i]*math.cos(2*pi*i/count),p[1]+ry*k*rnd[i]*math.sin(2*pi*i/count),p[2]+high*z+(high*.05*math.sin(i*1.9) if j else 0)) for j,(k,z) in enumerate(rings) for i in range(count)]
    faces=[tuple(range(count))]+[(r*count+i,r*count+(i+1)%count,(r+1)*count+(i+1)%count,(r+1)*count+i) for r in range(3) for i in range(count)]+[tuple(range(3*count,4*count))]
    o=mesh(n,verts,faces,m)
    if snowcap:
        o.data.materials.append(frost)
        for p in o.data.polygons:
            if 1<=p.index<=count: p.material_index=1
    return o
def prism(n,shape,yf,yb,m,b=0):
    k=len(shape);return mesh(n,[(x,y,z) for y in (yf,yb) for x,z in shape],
        [tuple(range(k)),tuple(reversed(range(k,2*k)))]+[((i+1)%k,i,i+k,(i+1)%k+k) for i in range(k)],m,0)
def cap(n,p,w,d,h):
    return ringrock(n,p,w/2,d/2,h,snow,10,True)
assets={}
def begin(key):
    global cur
    scn=bpy.data.scenes.new(key);bpy.context.window.scene=scn
    scn.unit_settings.system='METRIC'
    cur=bpy.data.collections.new(key+'_Parts');scn.collection.children.link(cur)
    assets[key]=(scn,cur)
pine=mat('Pine','354A4A',.18); needles=mat('PineShadow','28383F',.17)
iron=mat('Iron','39404E',.38); water=mat('BasinWater','506A7F',.58)
timber=mat('FreshCut','B08762',.25); growth=mat('CutRing','785742',.3)
rag=mat('Linen','CBC0AA',.08); russet=mat('WoodGrain','82604B',.23)
def band(n, profiles, matl, N=10, phase=0, secondary=None, second_ring=0, warp=0):
    # Profiles are radiusX, radiusY, z, xOffset, yOffset. Caps are solid.
    v=[]; phase0=[2*pi*i/N+phase for i in range(N)]
    for j,(rx,ry,z,cx,cy) in enumerate(profiles):
        for a in phase0:
            u=1+warp*math.cos(3*a)+.5*warp*math.sin(5*a); dz=0 if j==0 else .30*warp*math.sin(3*a)
            v.append((cx+u*rx*math.cos(a),cy+u*ry*math.sin(a),z+dz))
    f=[tuple(range(N))]
    for j in range(len(profiles)-1):
        f.extend((j*N+i,j*N+(i+1)%N,(j+1)*N+(i+1)%N,(j+1)*N+i) for i in range(N))
    f.append(tuple(range((len(profiles)-1)*N,len(profiles)*N)))
    ob=mesh(n,v,f,matl)
    if secondary:
        ob.data.materials.append(secondary)
        for i in range(1+second_ring*N,1+(second_ring+1)*N):
            ob.data.polygons[i].material_index=1
    return ob
def cylinder_between(n,a,b,r,ma,sides=9,r2=None):
    a,b=Vector(a),Vector(b);q=(b-a).to_track_quat('Z','Y')
    verts=[]
    for pos,rad in [(a,r),(b,r if r2 is None else r2)]:
        verts += [pos+q@Vector((rad*math.cos(2*pi*i/sides),rad*math.sin(2*pi*i/sides),0)) for i in range(sides)]
    return mesh(n,verts,[tuple(range(sides)),tuple(range(sides,2*sides))]+[(i,(i+1)%sides,(i+1)%sides+sides,i+sides) for i in range(sides)],ma)
def motif(n,xz,facing,ma): return prism(n,xz,facing-.006,facing,ma)
def roof(n,cx,y0,w,d,z,m):
    # Two halves leave a clean ridge silhouette with broad eaves.
    return mesh(n,[(cx+x,y,z+h) for y in (y0-d/2,y0+d/2) for x,h in ((-w/2,0),(0,w*.23),(w/2,0),(w/2,-.04),(-w/2,-.04))],
        [(0,1,2,3,4),(5,6,7,8,9)]+[(i,(i+1)%5,(i+1)%5+5,i+5) for i in range(5)],m)

# The walking surface, not the bottom of a decorative mesh, is z=0 for every module.
# Blender x = run, Blender -y = outward; positive z = up. 1.80 m bays.
plaster=mat('WarmPlaster','DED0BA',.18);paper=mat('ShojiPaper','EAD8BA',.21)
woodlight=mat('Hinoki','A8815E',.31);frozen=mat('ColdPaper','BAC0CC',.16)
tile=mat('RoofWood','4A4051',.29);shine=mat('SnowLit','E4E6F2',.19)
bronze=mat('MutedBrass','8E7452',.38)
def named(key):begin('SM_FY_'+key)
# Authored chapter-6 building surfaces for dry-to-wet transition, separate from puzzle meshes.
level_path=(base/'../../../../Assets/_Project/Data/Levels/Level_C6_SnowInn.json').resolve()
level=json.loads(level_path.read_text());rooms={r['roomId']:r for r in level['rooms']}
dry=mat('PaleLimePlaster','D8CABC',.20)
plL=mat('LimeSoft','D0BFAC',.24)
wetstones=[mat('WetStone_A','77788F',.39),mat('WetStone_B','848398',.30),mat('WetStone_C','636F83',.37),
           mat('WetStone_D','8E8D9D',.30),mat('WetStone_E','6C7786',.33)]
floorGrout=mat('WallGrout','50576A',.32)
pondglaze=[mat('WainscotClay_A','526974',.51),mat('WainscotClay_B','657580',.48),mat('WainscotClay_C','6A7C86',.55)]
cedar=mat('WarmCedar','8C684A',.30);char=mat('CarbonCedar','42332D',.24)
jointmat=mat('QuietLimeMortar','B2A798',.19);bronzelow=mat('MutedBrass','967955',.36)
dark=mat('WetStoneReveal','474A5B',.27)
measure={}
t_cut=.039
def fbox(n,p,l,m,bev=0):return box(n,p,l,m,bev)
def vec(o):return (o['x'],o['z'],o['y'])
def divide(length,want):
    n=max(1,round(length/want));return [-length/2+i*length/n for i in range(n+1)]
def rect_valid(b):
    l,r,z0,z1=b;return r-l>.00001 and z1-z0>.00001
def holes(r,side):
    out=[]
    for item in r.get('doors',[]):
        if item['wall']!=side:continue
        # Existing 2.2 red/navy frame masks this gap, but there is space outside gameplay clear aperture.
        h=item.get('height',2.2);w=item.get('width',2.2);e=item.get('elevation',0)
        c=item.get('offset',0);f=item.get('frameThickness',.15)
        out.append((c-w/2-f-.008,c+w/2+f+.008,e-.004,e+h+f+.008,'door',item['socketId']))
    for item in r.get('windows',[]):
        if item['wall']!=side:continue
        h=item['height'];w=item['width'];e=item.get('elevation',1)
        c=item.get('offset',0);f=item.get('frameThickness',.10)
        out.append((c-w/2-f-.008,c+w/2+f+.008,e-f-.008,e+h+f+.008,'window',item.get('id',side)))
    return out
def split(rect,forbidden):
    cells=[rect]
    for x0,x1,z0,z1,*rest in forbidden:
        nxt=[]
        for l,r,v,w in cells:
            a,b,c,d=max(x0,l),min(x1,r),max(z0,v),min(z1,w)
            if a>=b or c>=d:nxt.append((l,r,v,w));continue
            for q in ((l,a,v,w),(b,r,v,w),(a,b,v,c),(a,b,d,w)):
                if rect_valid(q):nxt.append(q)
        cells=nxt
    return cells
def wall_box(side,x,z,reach,width,depth,height,W,D):
    if side=='North':return ((x,D/2-reach,z),(width,depth,height))
    if side=='South':return ((x,-D/2+reach,z),(width,depth,height))
    if side=='East':return ((W/2-reach,x,z),(depth,width,height))
    return ((-W/2+reach,x,z),(depth,width,height))
def inserts(n,side,rects,ma,depth,W,D,reach=0,bev=0):
    for i,(a,b,c,d) in enumerate(rects):
        p,dims=wall_box(side,(a+b)/2,(c+d)/2,reach,b-a,depth,d-c,W,D)
        box(n+'_'+str(i),p,dims,ma,bev)
def stonefloor(W,D,face,wet):
    # One watertight grid has the exact original footprint and zero-height contact plane.
    xx=divide(W,.53 if wet else .61);yy=divide(D,.61)
    m,n=len(xx),len(yy);S=m*n
    v=[(x,y,z) for z in (-.09,0) for y in yy for x in xx];f=[];matids=[]
    for j in range(n-1):
        for i in range(m-1):
            k=j*m+i;quad=(k,k+1,k+1+m,k+m)
            f.extend([quad[::-1],tuple(q+S for q in quad)])
            shade=((i//2)+3*(j//2)+((i+j)//4 if (i+j)%5==0 else 0))%len(wetstones)
            matids.extend([0,shade])
    edge=list(range(m))+[j*m+m-1 for j in range(1,n)]+[(n-1)*m+i for i in range(m-2,-1,-1)]+[j*m for j in range(n-2,0,-1)]
    for q,u in zip(edge,edge[1:]+edge[:1]):f.append((q,u,u+S,q+S));matids.append(0)
    ob=mesh(face,v,f,wetstones[0])
    for m in wetstones[1:]:ob.data.materials.append(m)
    for fp,mi in zip(ob.data.polygons,matids):fp.material_index=mi
    return ob
def room_shell(key,wet):
    named(key)
    rid='Room_'+key;r=rooms[rid]
    W,D,H=vec(r['size']);O=r['position'];t=r.get('wallThickness',.25)
    floor=stonefloor(W,D,'WR_FloorDatum',wet)
    box('WR_Ceiling',(0,0,H+.064),(W,D,.128),dry,0)
    for xx in divide(W,1.75)[1:-1]:
        box('Ceiling_CedarJoist',(xx,0,H-.060),(.089,D,.128),char,.008)
        box('Ceiling_EndTrim',(xx,0,H-.118),(.047,D,.026),cedar,.002)
    for yy in divide(D,1.78)[1:-1]:
        box('Ceiling_Crosspiece',(0,yy,H-.036),(W,.064,.087),cedar,.005)
    meta={'roomId':rid,'floorMetres':[W,D],'heightMetres':H,'doorClearances':[]}
    for s in ('North','South','East','West'):
        cut=holes(r,s)
        trim_cut=cut+[((a+b)*.5-1.23,(a+b)*.5+1.23,c+2.16,c+3.19,'sign-clearance',k)
                      for a,b,c,d,kind,k in cut if kind=='door']
        L=W if s in ('North','South') else D
        inserts(s+'_OuterLime',s,split((-L/2,L/2,0,H),cut),dry,t,W,D,reach=-t/2)
        # Deep enough for the material edge and thin enough not to change perceived door width.
        lo,hi=1.19 if wet else .91,H-.18
        band=split((-L/2+.014,L/2-.014,.010,lo),cut)
        inserts(s+'_TileGroutBacking',s,band,floorGrout,.017,W,D,.009)
        xi=divide(L,.57 if wet else .61)
        zt=[.052,.295,.538,.781,1.024,1.188] if wet else [.049,.326,.604,.902]
        for i in range(len(xi)-1):
            for j in range(len(zt)-1):
                x0,x1=xi[i]+.007,xi[i+1]-.007
                z0,z1=zt[j]+.005,zt[j+1]-.005
                rects=split((x0,x1,z0,z1),cut)
                inserts(s+'_Tile_'+str(i)+'_'+str(j),s,rects,pondglaze[(i+2*j+(i%3==0))%3],.016,W,D,.020,bev=.002)
        for z,name,w,matl in [(.037,'StoneKick',.068,dark),(lo+.018,'CedarRail',.065,cedar),(2.43,'Nageshi',.080,char),(H-.16,'Cornice',.102,cedar)]:
            inserts(s+'_'+name,s,split((-L/2+.011,L/2-.011,z-w/2,z+w/2),trim_cut),matl,.031,W,D,.023,.002)
        for k,xx in enumerate(divide(L,1.8)):
            x=max(-L/2+.064,min(L/2-.064,xx))
            inserts(s+'_Stile_'+str(k),s,split((x-.034,x+.034,lo+.069,hi),trim_cut),cedar,.040,W,D,.023,.003)
        # Use the source floor height/axis and report exact apertures for engine review.
        meta['doorClearances']+= [dict(side=s,id=e[-1],wallCutMetres=e[:4]) for e in cut if e[-2]=='door']
    measure[key]=(meta,floor)

white=mat('YardSnow','DBDFEC',.28); shaded=mat('YardSnowTint','D6DBED',.25)
icewhite=mat('YardSnowEdge','E5E6F0',.23);calm=mat('IvoryLime','E0D1C4',.22)
drydark=mat('WeatheredClayBase','748096',.24);wallbead=mat('DarkRidge','454052',.31)
captile=mat('EavesCedar','71564A',.27)
def snowfloor(W,D):
    nx,ny=round(W/.95)+1,round(D/1.2)+1
    x=[-W/2+i*W/(nx-1) for i in range(nx)]
    y=[-D/2+j*D/(ny-1) for j in range(ny)]
    vv=[(a,b,z) for z in (-.14,0) for b in y for a in x];N=nx*ny
    f=[];si=[]
    for j in range(ny-1):
        for i in range(nx-1):
            k=j*nx+i; ids=(k,k+1,k+1+nx,k+nx)
            f.extend([ids[::-1],tuple(u+N for u in ids)])
            si.extend([0,int(((i+j*2)%13==2 or (i-j)%29==7))])
    e=list(range(nx))+[j*nx+nx-1 for j in range(1,ny)]+[(ny-1)*nx+i for i in range(nx-2,-1,-1)]+[j*nx for j in range(ny-2,0,-1)]
    for i,j in zip(e,e[1:]+e[:1]):f.append((i,j,j+N,i+N));si.append(0)
    o=mesh('FY_FlatFootprintField',vv,f,white);o.data.materials.append(shaded)
    for p,i in zip(o.data.polygons,si):p.material_index=i
    return o
def yard(key):
    named(key)
    rid='Room_'+key;r=rooms[rid]
    assert r.get('footprints') and not r.get('rotation')
    W,D,H=vec(r['size']);t=r.get('wallThickness',.25)
    floor=snowfloor(W,D)
    fp=[dict(id=f['id'],center=f['snow']['center'],size=f['snow']['size']) for f in r['footprints']]
    meta={'roomId':rid,'floorMetres':[W,D],'heightMetres':H,'footprintFields':fp,'doorClearances':[]}
    for s in ('North','South','East','West'):
        cut=holes(r,s);L=W if s in ('North','South') else D
        trim_cut=cut+[((a+b)*.5-1.23,(a+b)*.5+1.23,c+2.16,c+3.19,'sign-clearance',k)
                      for a,b,c,d,kind,k in cut if kind=='door']
        inserts(s+'_SolidLimeBoundary',s,split((-L/2,L/2,0,H),cut),calm,t,W,D,reach=-t/2)
        # The fitted north engawa owns this elevation, so no doubled posts, shingles, snow banks or lamps here.
        if s!='North':
            for z,n,w,ma,dep,reach in [(.163,'StoneSkirt',.285,drydark,.055,.012),
                (.90,'PlasterRail',.093,cedar,.050,.016),(2.445,'Nageshi',.115,char,.067,.022),
                (3.79,'Fascia',.169,wallbead,.095,.041),(3.933,'CapSnow',.113,white,.143,.034)]:
                inserts(s+'_'+n,s,split((-L/2+.013,L/2-.013,z-w/2,z+w/2),trim_cut),ma,dep,W,D,reach,.003)
            for i,x in enumerate(divide(L,1.8)):
                x=max(-L/2+.072,min(L/2-.072,x))
                inserts(s+'_CedarLath_'+str(i),s,split((x-.057,x+.057,.305,3.718),trim_cut),cedar,.078,W,D,.018,.004)
            for i,x in enumerate(divide(L,.50)[1:-1]):
                inserts(s+'_RafterEnd_'+str(i),s,split((x-.035,x+.035,3.66,3.747),cut),captile,.113,W,D,.05,.003)
            # Little icicles hang near the top of the backdrop. None can intersect ground or a socket.
            for i,x in enumerate(divide(L,1.10)[1:-1]):
                h=.095+.052*(.50+.5*math.sin(i*1.7))
                p,_=wall_box(s,x,3.9,0.093,.07,.08,.07,W,D)
                cylinder_between(s+'_SnowTip', (p[0],p[1],3.93),(p[0],p[1],3.93-h),.041,icewhite,7,.012)
        meta['doorClearances']+=[dict(side=s,id=e[-1],wallCutMetres=e[:4]) for e in cut if e[-2]=='door']
    # No snow relief or props inside the gameplay footprint volume. The roof remains collision-only by design.
    measure[key]=(meta,floor)
yard('SIDE')
yard('BYARD')
def stats(obs):
    coords=[];tris=0;bad=0;mats=set()
    for o in obs:
        d=o.evaluated_get(bpy.context.evaluated_depsgraph_get());me=d.to_mesh()
        me.calc_loop_triangles();tris+=len(me.loop_triangles)
        coords.extend(o.matrix_world@v.co for v in me.vertices)
        mats.update(m.name.split('.')[0] for m in me.materials if m)
        bm=bmesh.new();bm.from_mesh(me)
        bad+=sum(not e.is_manifold for e in bm.edges)+sum(f.calc_area()<1e-10 for f in bm.faces);bm.free();d.to_mesh_clear()
    return dict(triangles=tris,materials=sorted(mats),invalid=bad,boundsMetres=[[min(v[i] for v in coords) for i in range(3)],[max(v[i] for v in coords) for i in range(3)]])
result={}
for key,(_,floor) in measure.items():
    sn='SM_FY_'+key;ss,c=assets[sn];bpy.context.window.scene=ss
    # Raycast the final room slab/trim before packing, opening samples in each existing doorway.
    from mathutils.bvhtree import BVHTree
    vv=[];ff=[]
    deps=bpy.context.evaluated_depsgraph_get()
    for o in c.objects:
        d=o.evaluated_get(deps);mm=d.to_mesh();mm.calc_loop_triangles()
        j=len(vv);vv.extend(o.matrix_world@v.co for v in mm.vertices)
        ff.extend(tuple(j+i for i in p.vertices) for p in mm.loop_triangles);d.to_mesh_clear()
    tree=BVHTree.FromPolygons(vv,ff,all_triangles=True);n=0
    W,D,H=vec(rooms['Room_'+key]['size'])
    for ns in measure[key][0]['doorClearances']:
        lo,hi,bot,top=ns['wallCutMetres'];s=ns['side']
        for i in range(11):
            x=lo+.17+(hi-lo-.34)*i/10
            for j in range(9):
                z=bot+.053+(top-bot-.275)*j/8
                if s=='North':p=(x,D/2-.30,z);d=(0,1,0)
                elif s=='South':p=(x,-D/2+.30,z);d=(0,-1,0)
                elif s=='East':p=(W/2-.30,x,z);d=(1,0,0)
                else:p=(-W/2+.30,x,z);d=(-1,0,0)
                assert tree.ray_cast(Vector(p),Vector(d),.57)[0] is None,(key,ns,p)
                n+=1
    before=stats(list(c.objects));assert before['invalid']==0,(key,before)
    floorstats=stats([floor]);assert abs(floorstats['boundsMetres'][1][2])<1e-6
    for o in c.objects:o.modifiers.new('Game_Triangulation','TRIANGULATE')
    bpy.ops.object.select_all(action='SELECT');bpy.context.view_layer.objects.active=floor
    bpy.ops.object.convert(target='MESH');bpy.ops.object.join()
    o=bpy.context.object;o.name=sn
    bpy.context.scene.cursor.location=(0,0,0);bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
    model=out/(sn+'.fbx')
    assert bpy.ops.export_scene.fbx(filepath=str(model),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',
      apply_unit_scale=True,bake_space_transform=True,apply_scale_options='FBX_SCALE_UNITS',use_triangles=True,bake_anim=False)=={'FINISHED'}
    show=bpy.data.scenes.new('verify');bpy.context.window.scene=show
    assert bpy.ops.import_scene.fbx(filepath=str(model))=={'FINISHED'}
    after=stats(list(show.objects));assert after['invalid']==0,(key,after)
    assert after['materials']==before['materials'],(after,before)
    assert all(abs(x-y)<.002 for a,b in zip(before['boundsMetres'],after['boundsMetres']) for x,y in zip(a,b))
    for ob in list(show.objects):bpy.data.objects.remove(ob,do_unlink=True)
    bpy.context.window.scene=ss;bpy.data.scenes.remove(show)
    result[key]=dict(**measure[key][0],walkSurfaceBlenderBounds=floorstats['boundsMetres'],clearanceRays=n,renderMesh=after)
materials={m for s in result.values() for m in s['renderMesh']['materials']}
(out/'Materials.json').write_text(json.dumps({'source':'Snow Inn exact-size footprint courtyards','materialRecipes':{k:v for k,v in colors.items() if k in materials}},indent=2)+'\n')
(out/'QA.json').write_text(json.dumps(result,indent=2)+'\n')
bpy.context.window.scene=assets["SM_FY_SIDE"][0]
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(base/'SnowInn_FootprintCourtyards.blend'))
print('ROOMS READY',[(k,v['floorMetres'],v['clearanceRays'],v['renderMesh']['triangles']) for k,v in result.items()])
