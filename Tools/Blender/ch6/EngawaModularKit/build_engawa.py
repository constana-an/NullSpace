"""Inn threshold scenery props for NULL SPACE / Snow Inn."""
import bpy, bmesh, math, random, json, sys, os
from pathlib import Path
from mathutils import Vector, Matrix
from math import pi
base=Path(__file__).resolve().parent
out=(base/'../../../../Assets/_Project/Art/Models/Parts/SnowInnEngawaKit').resolve()
bpy.ops.wm.read_factory_settings(use_empty=True)
rng=random.Random(602)
sc=bpy.context.scene
sc.name='00 / Snow Inn - Engawa Kit'
sc.unit_settings.system='METRIC'
colors={}
def mat(name,h,s):
    def lin(c): return c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4
    m=bpy.data.materials.new('M_EN_'+name)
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
def named(key):begin('SM_EN_'+key)
named('Deck_180')
box('Deck_Underfloor',(0,0,-.123),(1.8,1.8,.154),bark,0)
for i in range(10):
    y=-.81+.18*i
    box('Deck_Plank_'+str(i),(0,y,-.037),(1.8,.175,.074),woodlight if i in (1,4,8) else wood,.005)
for y in (-.861,.861):
    box('Deck_Edge_Fascia',(0,y,-.137),(1.8,.077,.108),russet,0)
for x0 in (-.59,.59):
    for i in range(5):
        box('Deck_WoodNail',(x0,-.72+.36*i,-.002),(.021,.015,.004),bark,0)

named('PierPost')
box('Post_BasaltFoot',(0,0,.074),(.280,.258,.148),basalt,.025)
box('Post_DarkShoe',(0,0,.144),(.230,.213,.092),stone,.017)
box('Post_CedarColumn',(0,0,1.384),(.178,.174,2.474),bark,.012)
box('Post_Capital',(0,0,2.575),(.247,.233,.13),wood,.013)
for z in (.216,2.427):
    box('Post_Collar',(0,0,z),(.202,.198,.095),russet,.009)
for x0 in (-.067,.065):
    box('Post_FrontGrain',(x0,-.086,1.308),(.007,.006,1.76),wood,0)

def wall_top():
    box('Bay_UpperPlaster',(0,.035,2.491),(1.618,.153,.169),plaster,.004)
    box('Bay_LongBeam240',(0,0,2.401),(1.8,.207,.112),bark,.009)
    box('Bay_LintelCrown',(0,.015,2.559),(1.8,.192,.080),wood,.007)
    box('Bay_Sill',(0,.019,.083),(1.80,.163,.164),bark,.008)
named('ShojiBay_180')
wall_top()
for side in (-1,1):
    x0=.405*side
    box('Shoji_PaperLeaf',(x0,.018,1.261),(.796,.069,2.182),paper,.006)
    for u in (-.371,.371):
        box('Shoji_LeafStile',(x0+u,-.026,1.273),(.066,.056,2.216),wood,.007)
    for j in range(1,5):
        z=.164+.42*j
        box('Shoji_Horizontal',(x0,-.029,z),(.798,.050,.025),wood,.003)
    box('Shoji_CenterMuntin',(x0,-.030,1.32),(.026,.053,2.067),wood,.004)
    for z in (.175,2.341):
        box('Shoji_LeafRail',(x0,-.026,z),(.800,.058,.070),russet,.006)
    box('Shoji_KickPlate',(x0,-.019,.244),(.743,.052,.103),woodlight,.006)
    box('Shoji_Pull',(x0-.32*side,-.066,.905),(.067,.033,.113),bark,.008)
named('PlasterBay_180')
wall_top()
box('Plaster_UpperBay',(0,.028,1.607),(1.634,.154,1.438),plaster,.006)
box('Plaster_WainscotBacking',(0,.015,.522),(1.634,.141,.820),bark,.004)
for j in range(11):
    x0=-.738+.148*j
    box('Plaster_WainscotBoard',(x0,-.065,.534),(.144,.032,.782),wood if j%5 else russet,.004)
box('Plaster_WainscotCap',(0,-.034,.949),(1.64,.149,.079),wood,.006)
for x0 in (-.775,.774):
    box('Plaster_OuterTrim',(x0,-.056,1.210),(.075,.063,2.234),russet,.008)

named('Rail_180')
for z in (.249,.671,.839):
    box('Rail_SpanningBeam',(0,0,z),(1.8,.113,.087),wood if z<.8 else bark,.008)
for i in range(8):
    x0=-.699+.1997*i
    box('Rail_Baluster',(x0,0,.466),(.062,.068,.428),woodlight if i%3==0 else wood,.005)
for x0 in (-.804,.804):
    box('Rail_EndKnee',(x0,0,.470),(.108,.094,.685),bark,.006)
for x0 in (-.43,.43):
    cylinder_between('Rail_Peg',(x0,-.054,.839),(x0,-.069,.839),.022,bronze,7)

# Paired straight and corner roof octants share the exact same profile.
# Building the hip as a watertight strip surface keeps west and north interfaces identical to a straight bay.
cuts=[-1.12,-1.03,-.90,-.62,-.31,0,.34,.64,.9]
def roof_h(t):return 2.75+(t+1.12)*.302
def snow_h(t):return roof_h(t)+.073+.038*math.sin(pi*(t+1.12)/2.02)+(.017 if t in (-1.03,-.90) else 0)
def roof_data(corner,top,bot):
    verts=[];lookup={};faces=[]
    def v(x,y,h):
        key=tuple(round(q,7) for q in (x,y,h))
        if key not in lookup:lookup[key]=len(verts);verts.append(key)
        return lookup[key]
    def face(coords,zfn):
        ids=list(dict.fromkeys(v(x,y,zfn(t)) for x,y,t in coords))
        if len(ids)>=3:faces.append(tuple(ids))
    quads=[]
    for a,b in zip(cuts,cuts[1:]):
        if corner:
            quads.append([(-.9,a,a),(-a,a,a),(-b,b,b),(-.9,b,b)])
            quads.append([(-a,a,a),(-a,.9,a),(-b,.9,b),(-b,b,b)])
        else:
            quads.append([(-.9,a,a),(.9,a,a),(.9,b,b),(-.9,b,b)])
    for shape in quads:face(shape,top)
    top_count=len(faces)
    for shape in quads:face(shape[::-1],bot)
    edge={}
    for f in faces[:top_count]:
        for va,vb in zip(f,f[1:]+f[:1]):
            pair=tuple(sorted((va,vb)));edge[pair]=edge.get(pair,0)+1
    def under(i):
        x,y,z=verts[i];t=min(y,-x) if corner else y
        return v(x,y,bot(t))
    for (va,vb),occ in edge.items():
        if occ==1:faces.append((va,vb,under(vb),under(va)))
    return verts,faces
roof_source={}
def make_roof(corner,key):
    seq=[('DarkRoof',roof_h,lambda t:roof_h(t)-.156,tile),('SnowMantle',snow_h,lambda t:roof_h(t)-.008,shine)]
    roof_source[key]=[]
    for label,top,bot,ma in seq:
        v,f=roof_data(corner,top,bot);roof_source[key].append(v)
        roof_shell=mesh(label,v,f,ma)
    # Front edge reads as cedar fascia below a rounded snowy lip.
    if corner:
        # Side fascia shares a miter at the outside corner (no stacked fascia faces).
        poly=[(-.9,-1.075),(1.073,-1.075),(1.073,.9),(.993,.9),(.993,-.995),(-.9,-.995)]
        v=[(x,y,z) for z in (2.584,2.674) for x,y in poly]
        k=len(poly);f=[tuple(range(k)),tuple(range(k,2*k))]+[(i,(i+1)%k,(i+1)%k+k,i+k) for i in range(k)]
        mesh('Mitered_CedarFascia',v,f,bark)
    else:
        box('CedarFascia',(0,-1.035,2.629),(1.8,.080,.090),bark,0)
    # Second pass: articulate the 90-degree hip seam instead of leaving one flat white mass.
    # Caps stop just inside the segment ends so the checked straight-to-turn profile stays intact.
    if corner:
        ridge_ts=[-1.070,-.79,-.45,-.10,.26,.56,.84]
        for i,(a,b) in enumerate(zip(ridge_ts,ridge_ts[1:])):
            bars('Hip_DiagonalRidge_Cedar_'+str(i),(-a,a,snow_h(a)+.019),(-b,b,snow_h(b)+.019),.140,.084,tile)
            bars('Hip_DiagonalRidge_Snow_'+str(i),(-a,a,snow_h(a)+.073),(-b,b,snow_h(b)+.073),.161,.077,shine)
    for x0 in (-.62,-.24,.17,.58):
        ringrock('Eave_SnowTongue',(x0,-1.133,2.700+.019*math.sin(x0*9)),.102,.085,.148,shine,8)
    if corner:
        for y0 in (-.74,-.34,.071,.52):
            ringrock('Eave_ReturnSnowTongue',(1.126,y0,2.706+.016*math.sin(y0*10)),.091,.101,.145,shine,8)
    for x0 in (-.585,0,.585):
        box('Exposed_RafterTail',(x0,-.865,2.605),(.089,.423,.094),wood,.009)
    if corner:
        for y0 in (-.52,.08,.595):
            box('Corner_RafterTail',(.864,y0,2.605),(.423,.089,.094),wood,.009)
named('EavesStraight_180')
make_roof(False,'straight')
named('EavesHip90_180')
make_roof(True,'corner')

named('PortalTrim_Clear220')
# Centered decorative trim over two bays; exact unobstructed 2.20 m clear opening.
for x0 in (-1.193,1.193):
    box('Portal_Plinth',(x0,0,.093),(.185,.320,.186),basalt,0)
    box('Portal_Upright',(x0,0,1.215),(.186,.224,2.08),bark,.010)
    box('Portal_InnerFacing',(x0,-.122,1.174),(.171,.038,2.015),woodlight,.008)
box('Portal_Clear220Lintel',(0,0,2.335),(2.587,.302,.270),bark,.010)
box('Portal_ExtendedHead',(0,0,2.495),(3.60,.232,.102),wood,.007)
box('Portal_IndigoInset',(0,-.158,2.391),(.799,.036,.134),indigo,.009)
motif('Portal_MountainCrest',[(-.202,2.351),(-.085,2.413),(-.026,2.372),(.077,2.441),(.219,2.351),(.160,2.351),(.078,2.413),(-.025,2.348),(-.085,2.386),(-.149,2.351)],-.181,paper)
for x0 in (-1.432,1.432):
    box('Portal_UpperBracket',(x0,-.003,2.398),(.249,.182,.119),bark,.012)

named('StairApproach_180')
# Up in +Y: treads -0.32, -0.16, 0.00; dock edge at y=0.
profile=[(-.9,-.48),(0,-.48),(0,-.030),(-.3,-.030),(-.3,-.190),(-.6,-.190),(-.6,-.350),(-.9,-.350)]
v=[(x,y,z) for x in (-.9,.9) for y,z in profile]
k=len(profile);f=[tuple(range(k)),tuple(range(k,2*k))]+[(i,(i+1)%k,(i+1)%k+k,i+k) for i in range(k)]
mesh('Stair_CutBasaltCore',v,f,basalt)
for i in range(3):
    y=-.75+.30*i;zt=-.32+i*.16
    box('Stair_TooledTread',(0,y,zt-.028),(1.763,.295,.056),stone,.008)
    for x0 in (-.605,.604):
        box('Stair_RakedGroove',(x0,y-.099,zt-.001),(.471,.016,.004),basalt,0)

def match_seam():
    def yz(v):return {(round(y,6),round(z,6)) for x,y,z in v if abs(x+.9)<1e-6}
    def transformed(v):return {(round(-x,6),round(z,6)) for x,y,z in v if abs(y-.9)<1e-6}
    checks={}
    for i,name in enumerate(['roofBody','snowMantle']):
        ref=yz(roof_source['straight'][i]);west=yz(roof_source['corner'][i]);north=transformed(roof_source['corner'][i])
        assert ref==west==north,(name,len(ref),len(west),len(north),ref^west,ref^north)
        checks[name]={'straightWestAndTurnNorthMatch':True,'profileVerticesEachSeam':len(ref)}
    return checks
joint_report=match_seam()
def stats(obs):
    coords=[]; tris=0;mats=set(); bad=0
    for o in obs:
        if o.type!='MESH':continue
        v=o.evaluated_get(bpy.context.evaluated_depsgraph_get()); me=v.to_mesh()
        me.calc_loop_triangles();tris+=len(me.loop_triangles)
        coords += [o.matrix_world @ t.co for t in me.vertices]
        mats.update(m.name for m in me.materials if m)
        bm=bmesh.new();bm.from_mesh(me)
        bad+=sum(not e.is_manifold for e in bm.edges)+sum(f.calc_area()<1e-10 for f in bm.faces)
        bm.free();v.to_mesh_clear()
    lo=[min(v[i] for v in coords) for i in range(3)]
    hi=[max(v[i] for v in coords) for i in range(3)]
    return {'triangles':tris,'boundsMetres':[lo,hi],'materialSlots':sorted(mats),'invalidOrOpenEdgesAndFaces':bad}
report={}
for key,(ss,c) in assets.items():
    bpy.context.window.scene=ss
    bpy.ops.object.select_all(action='DESELECT')
    for o in c.objects:
        bpy.context.view_layer.objects.active=o;o.select_set(True)
        o.modifiers.new('Game_Triangulation','TRIANGULATE')
    # One draw submission per used material, and a clear floor-origin pivot.
    bpy.ops.object.convert(target='MESH')
    bpy.ops.object.join()
    o=bpy.context.object;o.name=key;o.data.name=key+'_Mesh'
    bpy.context.scene.cursor.location=(0,0,0);bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
    entry=stats([o]);assert entry['invalidOrOpenEdgesAndFaces']==0,(key,entry)
    assert entry["triangles"]<4000,(key,entry)
    path=out/(key+'.fbx')
    ok=bpy.ops.export_scene.fbx(filepath=str(path),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',use_triangles=True,bake_anim=False)
    assert ok=={'FINISHED'} and path.stat().st_size>1000
    check=bpy.data.scenes.new('ROUNDTRIP');bpy.context.window.scene=check
    assert bpy.ops.import_scene.fbx(filepath=str(path))=={'FINISHED'}
    re=stats(check.objects);assert re['triangles']==entry['triangles'] and {n.split('.')[0] for n in re['materialSlots']}==set(entry['materialSlots']),(entry,re)
    assert all(abs(a-b)<.002 for x,y in zip(entry['boundsMetres'],re['boundsMetres']) for a,b in zip(x,y)),(entry,re)
    assert re['invalidOrOpenEdgesAndFaces']==0,(key,re)
    report[key]={'source':entry,'roundTrip':re,'fileBytes':path.stat().st_size}
    for obj in list(check.objects):bpy.data.objects.remove(obj,do_unlink=True)
    bpy.context.window.scene=ss;bpy.data.scenes.remove(check)
bpy.context.window.scene=sc
def bbox(asset):
    return report['SM_EN_'+asset]['source']['boundsMetres']
def good(a,b): return abs(a-b)<.0002
assert good(bbox('Deck_180')[0][0],-.9) and good(bbox('Deck_180')[1][0],.9)
assert good(bbox('Deck_180')[0][1],-.9) and good(bbox('Deck_180')[1][1],.9)
assert good(bbox('StairApproach_180')[1][1],0)
# Exclude the dark tread texture strips when evaluating the structural walk plane.
assert abs(bbox('Deck_180')[1][2])<.003 and abs(bbox('StairApproach_180')[1][2])<.003
portal=bpy.data.objects['SM_EN_PortalTrim_Clear220']
# Area test across the actual assembled trim: sample X within the specified clear window,
# rows at 20 mm above floor to 2.18 m. Cast each ray through the thickness.
from mathutils.bvhtree import BVHTree
bpy.context.window.scene=assets['SM_EN_PortalTrim_Clear220'][0]
ev=portal.evaluated_get(bpy.context.evaluated_depsgraph_get())
me=ev.to_mesh()
tree=BVHTree.FromPolygons([v.co for v in me.vertices],[tuple(p.vertices) for p in me.polygons],all_triangles=True)
rays=0
for i in range(21):
    for j in range(17):
        _,_,_,dist=tree.ray_cast(Vector((-1.095+i*.1095,-.6,.02+j*.135)),Vector((0,1,0)),1.2)
        assert dist is None,('blocked portal',i,j)
        rays+=1
ev.to_mesh_clear()
bpy.context.window.scene=sc
cur=bpy.data.collections.new('Assembled_L_Demo');sc.collection.children.link(cur)
layout=[]
def inst(asset,xyz,deg=0):
    key='SM_EN_'+asset; orig=next(iter(assets[key][1].objects))
    ob=orig.copy();cur.objects.link(ob);ob.name='Demo_'+asset
    ob.location=xyz;ob.rotation_euler[2]=math.radians(deg)
    layout.append({'asset':key,'blenderXYZMetres':xyz,'blenderZRotationDeg':deg})
for x,y,kind,rot in [(-3.6,0,'Straight',0),(-1.8,0,'Straight',0),(0,0,'Straight',0),(1.8,0,'Hip',0),(1.8,1.8,'Straight',90),(1.8,3.6,'Straight',90)]:
    inst('Deck_180',(x,y,0),rot)
    inst('EavesHip90_180' if kind=='Hip' else 'EavesStraight_180',(x,y,0),rot)
for x in (-4.5,-2.7,2.7):
    inst('PierPost',(x,-.716,0))
for x,y in [(2.52,.9),(2.52,2.7),(2.52,4.50),(.9,2.7),(.9,4.50),(-4.5,.9),(-2.7,.9),(-.9,.9),(.9,.9)]:
    inst('PierPost',(x,y,0))
for x,kind in [(-3.6,'PlasterBay_180'),(-1.8,'ShojiBay_180'),(0,'ShojiBay_180')]:
    inst(kind,(x,.90,0))
for y,kind in [(1.8,'PlasterBay_180'),(3.6,'ShojiBay_180')]:
    inst(kind,(.9,y,0),90)
for x in (-3.6,):
    inst('Rail_180',(x,-.718,0))
inst('Rail_180',(2.521,1.8,0),90)
inst('Rail_180',(2.521,3.6,0),90)
inst('PortalTrim_Clear220',(0.0,-.900,0))
inst('StairApproach_180',(0.0,-.900,0))
# Align deck layer with actual occupied cells; elevation is 0.48 m above the snowy courtyard.
assert len({tuple(o['blenderXYZMetres']) for o in layout if o['asset']=='SM_EN_Deck_180'})==6
(base/'AssemblyAndSnap_QA.json').write_text(json.dumps({
    'coordinates':'Blender XYZ metres, Z up, facing -Y; positive rotation about +Z',
    'bayPitchMetres':1.8,'clearPortalMetres':[2.2,2.2],'sampledClearanceRays':rays,
    'roofSeams':joint_report,'stairRisersMetres':[.16,.16,.16],'assembly':layout
},indent=2)+'\n')
# References to earlier batches are embedded for scale in this demo only.
extra=[
    (base.parent/'InnThresholdDressing'/'SnowInn_InnThresholdDressing.blend','SM_ITD_WindBentPine',(-4.50,2.77,-.481),.89),
    (base.parent/'DescentTrailDressing'/'SnowInn_DescentTrailDressing.blend','SM_TD_DescentCairn',(2.75,-2.02,-.481),.85),
    (base.parent/'InnThresholdDressing'/'SnowInn_InnThresholdDressing.blend','SM_ITD_SplitBasaltCluster',(3.35,3.46,-.481),.73)]
for path,on,pos,s in extra:
    if not path.exists():continue
    with bpy.data.libraries.load(str(path),link=False) as (libraries, loaded):
        loaded.objects=[on] if on in libraries.objects else []
    for asset in loaded.objects:
        cur.objects.link(asset);asset.name='Context_'+on;asset.location=pos;asset.scale=(s,s,s)
box('Preview_Snow_Bench',(0,1.05,-.617),(12.3,11.4,.270),snow,.101)
for i in range(6):
    x=-.095+.10*math.sin(i);y=-1.95-i*.46
    ringrock('Preview_ApproachStone',(x,y,-.486),.33,.177,.057,stone,7)
for x,y,wx,wy in [(-3.7,-2.65,2.09,1.30),(3.8,-.71,1.10,2.5),(-3,3,2.0,1.7)]:
    cap('Context_Drift',(x,y,-.532),wx,wy,.14)
box('Studio_Floor',(0,0,-.778),(200,200,.05),frost,0)
def aim(o,p):o.rotation_euler=(Vector(p)-o.location).to_track_quat('-Z','Y').to_euler()
def light(name,p,e,c,size):
    d=bpy.data.lights.new(name,'AREA');d.energy=e;d.color=c;d.shape='DISK';d.size=size
    o=bpy.data.objects.new(name,d);sc.collection.objects.link(o);o.location=p;aim(o,(0,0,0))
light('Rose_Dawn',(-3,-4,5.5),780,(1,.72,.59),5)
light('Indigo_Sky',(2,1,6),1080,(.63,.72,1),5)
light('Lavender_Rim',(-1,3,3),700,(.88,.75,1),3)
world=bpy.data.worlds.new('Cold ambient');sc.world=world;world.use_nodes=True
world.node_tree.nodes.get('Background').inputs[0].default_value=(.43,.50,.75,1)
world.node_tree.nodes.get('Background').inputs[1].default_value=.31
camd=bpy.data.cameras.new('Trail_Camera');cam=bpy.data.objects.new('Trail_Camera',camd);sc.collection.objects.link(cam)
cam.location=(9.9,-15.2,10.4);aim(cam,(-.1,.58,1.0));camd.type='ORTHO';camd.ortho_scale=13.60;sc.camera=cam
sc.render.engine='CYCLES';sc.cycles.samples=24;sc.cycles.use_denoising=True
sc.render.resolution_x=1600;sc.render.resolution_y=1240;sc.render.resolution_percentage=100
sc.render.image_settings.file_format='PNG';sc.render.filepath='//Engawa_Assembly_Preview.png'
for panel in bpy.data.screens:
    for a in panel.areas:
        if a.type=='VIEW_3D':
            a.spaces.active.region_3d.view_perspective='CAMERA';a.spaces.active.shading.color_type='MATERIAL'
(out/'Materials.json').write_text(json.dumps({'source':'Snow Inn / Engawa Kit','materialRecipes':{m:c for m,c in colors.items() if any(m in e['source']['materialSlots'] for e in report.values())}},indent=2)+'\n')
(base/'MeshAndFBX_QA.json').write_text(json.dumps(report,indent=2)+'\n')
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(base/'SnowInn_EngawaKit.blend'))
bpy.ops.render.render(write_still=True)
for o in cur.objects:
    if o.name.startswith("Demo_"):
        o.data=o.data.copy()
        mod=o.modifiers.new("QA_Wireframe","WIREFRAME");mod.thickness=.004;mod.use_even_offset=False
        o.data.materials.clear();o.data.materials.append(bark)
sc.render.engine='BLENDER_WORKBENCH';sc.display.shading.light='STUDIO';sc.display.shading.color_type='MATERIAL'
sc.display.shading.show_cavity=True
cam.location=(-8.3,-12.6,9.8);aim(cam,(-.14,.8,1.13))
sc.render.filepath='//Engawa_Assembly_Wire.png';bpy.ops.render.render(write_still=True)
print(json.dumps(report))
