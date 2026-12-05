"""Inn threshold scenery props for NULL SPACE / Snow Inn."""
import bpy, bmesh, math, random, json, sys, os
from pathlib import Path
from mathutils import Vector, Matrix
from math import pi
base=Path(__file__).resolve().parent
out=(base/'../../../../Assets/_Project/Art/Models/Parts/SnowInnRotenburoKit').resolve()
bpy.ops.wm.read_factory_settings(use_empty=True)
rng=random.Random(602)
sc=bpy.context.scene
sc.name='00 / Snow Inn - Rotenburo Kit'
sc.unit_settings.system='METRIC'
colors={}
def mat(name,h,s):
    def lin(c): return c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4
    m=bpy.data.materials.new('M_RF_'+name)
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
def named(key):begin('SM_RF_'+key)
# Separate scenery pool; never replace C6_A / C6_B puzzle water with this visual set.
wet=mat('WetBasalt','465467',.36);rim=mat('BasaltRim','636C82',.29)
green=mat('SlateJade','425F64',.38); water=mat('MineralWater','457B8C',.79)
bamboo=mat('Bamboo','737A64',.25);bamboolite=mat('BambooNew','969477',.27)
soil=mat('PlanterSoil','333C44',.12); darkrock=mat('BlueBlackStone','343C54',.21)
stepgrey=mat('PathGrey','81869C',.28);snowice=mat('SnowGlaze','C5CDE8',.19)
blocks=mat('DrainInfill','56596E',.24);taupe=mat('WallLime','C4B8A8',.21)

N=24; ph=pi/24
def shape(a):return 1+.023*math.sin(3*a)+.014*math.cos(5*a)+.009*math.sin(8*a)
# Alternating stones read in silhouette without cutting gaps into the watertight wall.
def loftp(sect):
    vv=[]
    for rx,ry,z,jit in sect:
        for i in range(N):
            a=2*pi*i/N+ph;k=shape(a)
            vv.append((rx*k*math.cos(a),ry*k*math.sin(a),z+jit*math.sin(4*a)))
    return vv
def loftmesh(name,sect,mats,bandmap):
    v=loftp(sect);f=[tuple(range(N))]
    for j in range(len(sect)-1):
        f.extend([(j*N+i,j*N+(i+1)%N,(j+1)*N+(i+1)%N,(j+1)*N+i) for i in range(N)])
    f.append(tuple(range((len(sect)-1)*N,len(sect)*N)))
    o=mesh(name,v,f,mats[0])
    for m in mats[1:]:o.data.materials.append(m)
    for j,row in enumerate(bandmap):
        for i in range(N):
            k=row if isinstance(row,int) else row[i%len(row)]
            o.data.polygons[1+j*N+i].material_index=k
    return o
outer=[
    (1.46,1.085,-.76,0),(1.684,1.315,-.588,.016),(1.792,1.411,-.284,.017),
    (1.821,1.447,-.081,.028),(1.742,1.395,0,.020)]
inner=[(1.574,1.205,.018,.021),(1.489,1.104,-.055,0),(1.398,1.039,-.280,0),(1.333,.969,-.522,0),(1.193,.832,-.625,0)]
water_z=-.159
k=(water_z-inner[2][2])/(inner[1][2]-inner[2][2])
edge_x=inner[2][0]+k*(inner[1][0]-inner[2][0])
edge_y=inner[2][1]+k*(inner[1][1]-inner[2][1])
overlap=.012

named('BasaltSoakBasin')
loftmesh('Soak_ClosedBowl',outer+inner,[wet,rim,green,darkrock,stepgrey],
        [3,0,[0,0,3,1],[1,4,1,1,0],[4,1,4,0,1],1,[0,2,0,2,0],2,0])
# Frost rims only at the far side, away from the step.
for i,a in enumerate([.28,.67,1.10,1.52,1.95,2.38,2.79,3.05]):
    x=1.688*math.cos(a);y=1.314*math.sin(a)
    cap('Bath_RimFrost_'+str(i),(x,y,-.006),.36+.075*math.sin(i*1.63),.264,.048)
# Variations in the exterior shoulder remain outside the bathing volume.
for i,a in enumerate([-.3,-.64,-.98,-2.22,-2.61,-2.96]):
    ringrock('Bath_ExteriorStone_'+str(i),(1.77*math.cos(a),1.33*math.sin(a),-.55),.208,.184,.19,basalt,7)
named('MineralWaterInsert')
loftmesh('Water_ClosedFill',[(edge_x-.011,edge_y-.011,water_z-.033,0),
         (edge_x+overlap,edge_y+overlap,water_z-.009,0),(edge_x+overlap,edge_y+overlap,water_z,0)],[water],[0,0])
for ring_ma in (water,):
    p=next(n for n in ring_ma.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    p.inputs['Transmission Weight'].default_value=.12
    p.inputs['Metallic'].default_value=.23
    noise=ring_ma.node_tree.nodes.new('ShaderNodeTexNoise')
    noise.inputs['Scale'].default_value=10
    noise.inputs['Detail'].default_value=2
    bump=ring_ma.node_tree.nodes.new('ShaderNodeBump')
    bump.inputs['Strength'].default_value=.16;bump.inputs['Distance'].default_value=.065
    ring_ma.node_tree.links.new(noise.outputs['Fac'],bump.inputs['Height'])
    ring_ma.node_tree.links.new(bump.outputs['Normal'],p.inputs['Normal'])

named('SoakInwardSteps')
# Dock at y=0 with top at z=0. Inward is +Y; last tread is submerged in this display height.
profile=[(0,-.63),(.756,-.63),(.756,-.415),(.507,-.415),(.507,-.245),(.254,-.245),(.254,-.077),(0,-.077)]
v=[(x,y,z) for x in (-.432,.432) for y,z in profile]
faces=[tuple(range(8)),tuple(range(8,16))]+[(i,(i+1)%8,(i+1)%8+8,i+8) for i in range(8)]
mesh('SoakSteps_CutStone',v,faces,darkrock)
for i,z in enumerate([0,-.169,-.338]):
    y=.127+i*.252
    box('SoakSteps_StoneTread',(0,y,z-.046),(.90,.249,.092),stepgrey,.013)
    for x in (-.28,.28):
        box('SoakSteps_DrainGroove',(x,y-.055,z+.0006),(.031,.106,.0032),wet,.0003)

named('PavingBay_180')
box('Path_GranularBed',(0,0,-.109),(1.8,1.8,.085),darkrock,0)
def flat_slab(n,x,y,w,d,z,m,phase=0):
    c=min(w,d)*.12
    shape=[(-w/2+c,-d/2),(w/2-c,-d/2),(w/2,-d/2+c),(w/2,d/2-c),(w/2-c,d/2),(-w/2+c,d/2),(-w/2,d/2-c),(-w/2,-d/2+c)]
    v=[(x+a*math.cos(phase)-b*math.sin(phase),y+a*math.sin(phase)+b*math.cos(phase),z+h) for h in (-.082,0) for a,b in shape]
    return mesh(n,v,[tuple(range(8)),tuple(range(8,16))]+[(i,(i+1)%8,(i+1)%8+8,i+8) for i in range(8)],m)
for j in range(3):
    y=-.60+.60*j
    if j%2:xs=[(-.677,.435),(-.007,.876),(.675,.438)]
    else:xs=[(-.451,.884),(.451,.884)]
    for i,(x,w) in enumerate(xs):
        flat_slab('Path_FlatBasalt_'+str(j)+'_'+str(i),x,y,w,.586,0,[rim,stepgrey,basalt][(i+j)%3])
for j in range(4):
    x=-.63+j*.435
    box('Path_OuterMarker',(x,-.881,-.009),(.3,.022,.021),blocks,.003)

named('DrainCourse_180')
box('Drain_StoneBed',(0,0,-.134),(1.8,.476,.117),basalt,0)
for y in (-.195,.195):
    box('Drain_CutKerb',(0,y,-.051),(1.8,.097,.102),stepgrey,0)
box('Drain_ChannelInterior',(0,0,-.100),(1.8,.287,.029),darkrock,0)
for i in range(9):
    x=-.798+.2*i
    box('Drain_CedarSpacedSlat',(x,0,-.032),(.117,.328,.054),wood,.003)
for y in (-.123,.123):
    box('Drain_SlatSupport',(0,y,-.067),(1.8,.034,.074),bark,0)

# Low ground bank profiles use the same square joint at each 1.80 m alignment seam.
BANK=[(-.35,-.150),(-.35,.022),(-.284,.087),(-.12,.188),(.020,.333),(.20,.420),(.36,.466),(.48,.407),(.48,-.15)]
def bank_mesh(corner):
    vv=[];ff=[];lut={}
    def idx(x,y,z):
        k=(round(x,6),round(y,6),round(z,6))
        if k not in lut:lut[k]=len(vv);vv.append(k)
        return lut[k]
    sections=[]
    if not corner:
        sections=[[(x,y,z) for y,z in BANK] for x in (-.90,0,.90)]
    else:
        # Straight x=-.90 edge to diagonal miter and then rotate left to y=.90 edge.
        sections=[ [(-.90,y,z) for y,z in BANK],[(0,y,z) for y,z in BANK],
                   [(-y,y,z) for y,z in BANK],[(-y,.60,z) for y,z in BANK],[(-y,.90,z) for y,z in BANK] ]
        # On the west wing the middle cross-section must stay outside the entire miter.
        sections[1]=[(-.61,y,z) for y,z in BANK]
    rings=[[idx(*a) for a in seq] for seq in sections]
    K=len(BANK);ff.append(tuple(rings[0]))
    for A,B in zip(rings,rings[1:]):
        for i in range(K):
            j=(i+1)%K
            ff.append((A[i],A[j],B[j],B[i]))
    ff.append(tuple(reversed(rings[-1])))
    ob=mesh('Bank_ContinuousProfile',vv,ff,snow);ob.data.materials.append(snowice);ob.data.materials.append(basalt)
    for i in range(1,len(ff)-1):
        if (i-1)%K in (0,1):ob.data.polygons[i].material_index=2
        if (i-1)%K==2:ob.data.polygons[i].material_index=1
    return vv
named('SnowBankStraight_180')
bankS=bank_mesh(False)
for x in (-.49,.14,.56):
    ringrock('Exterior_BankBasalt',(x,-.164,-.10),.21,.21,.278,stone,7)
    cap('Bank_StoneSnowCap',(x,-.158,.144),.38,.34,.092)
named('SnowBankCorner_90')
bankC=bank_mesh(True)
for x,y in [(-.61,-.123),(-.18,-.224),(.20,.21),(.13,.58)]:
    ringrock('Corner_BankBasalt',(x,y,-.10),.195,.198,.268,stone,7)
    cap('Bank_CornerFrost',(x,y,.143),.32,.30,.074)

named('WindbreakLattice_180')
box('Wind_StoneSill',(0,0,.139),(1.8,.333,.278),basalt,.014)
box('Wind_LimeBase',(0,0,.486),(1.64,.161,.523),taupe,.013)
box('Wind_UpperRail',(0,0,1.747),(1.8,.135,.107),bark,.008)
box('Wind_LowerRail',(0,0,.755),(1.8,.149,.094),wood,.007)
for x in (-.826,.826):
    box('Wind_TimberFrame',(x,0,1.026),(.121,.142,1.562),bark,.010)
for i in range(19):
    x=-.743+i*.08255
    box('Wind_InsetLath',(x,0,1.242),(.044,.056,.926),bamboo if i%4 else bamboolite,.005,rz=.34 if i%2 else -.34)
for z in (1.115,1.431):
    box('Wind_SpanningLatticeTie',(0,-.037,z),(1.64,.054,.038),wood,.007)
box('Wind_IceCap',(0,0,1.826),(1.8,.247,.060),snow,.013)
for x in (-.597,.101,.546):cap('Windbreak_SnowCurl',(x,.018,1.837),.51,.242,.081)

named('WindbreakJunctionPier')
box('WindPier_BasaltBase',(0,0,.171),(.382,.382,.343),basalt,.021)
box('WindPier_DarkSill',(0,0,.414),(.302,.300,.212),stone,.020)
box('WindPier_TimberPost',(0,0,1.112),(.223,.229,1.42),bark,.011)
for z in (.582,1.603):
    box('WindPier_Bracket',(0,0,z),(.282,.281,.097),wood,.014)
box('WindPier_Fascia',(0,0,1.807),(.358,.356,.133),tile,.020)
cap('WindPier_WrappedSnow',(0,0,1.829),.449,.451,.127)
motif('WindPier_DecorativePlug',[(-.080,.745),(0,.817),(.080,.745),(0,.675)],-.122,woodlight)

named('WinterBambooPlanter')
loftmesh('Planter_StoneContainer',[(.263,.205,0,0),(.292,.224,.086,0),(.347,.275,.310,0),(.355,.285,.367,0),(.331,.259,.390,0),(.307,.229,.380,0),(.254,.188,.273,0)],
       [darkrock,rim],[0,0,1,1,1,0])
loftmesh('Planter_Soil',[(.315,.245,.323,0),(.318,.248,.345,0)],[soil],[0])
for i,(x,y,h,dx,dy) in enumerate([(-.156,.032,1.734,-.144,.029),(-.103,-.065,1.491,-.116,-.06),(.028,.064,1.923,.106,.041),(.112,-.031,1.613,.235,-.047),(.183,.054,1.304,.200,.171),(-.02,-.09,1.266,.085,-.162)]):
    start=(x,y,.334); end=(x+dx,y+dy,h)
    stem=bamboo if i%2 else bamboolite
    cylinder_between('Planter_BambooStem',start,end,.031,stem,8,.021)
    for f in (.230,.437,.630,.828):
        A=Vector(start).lerp(Vector(end),f)
        B=Vector(start).lerp(Vector(end),f+.017)
        cylinder_between('Planter_StemJoint',A,B,.032,bark,8,.030)
    for j,t in enumerate((.61,.76,.90)):
        a=Vector(start).lerp(Vector(end),t)
        side=1 if (i+j)%2 else -1
        b=a+Vector((side*.169,.04*(j-1),.027))
        cylinder_between('Planter_SideTwig',a,b,.008,bamboo,6,.004)
        for leaf in (1,2):
            root=a.lerp(b,leaf/2)
            tip=root+Vector((side*.128,.025*(-1 if leaf==1 else 1),.084 if leaf==1 else -.034))
            m=(root+tip)*.5
            p=(root, m+Vector((0,.017,.021)),tip,m-Vector((0,.017,.021)))
            v=[tuple(q) for q in p]+[tuple(q+Vector((0,.004,0))) for q in p]
            mesh('Planter_FacetedLeaf',v,[(0,1,2,3),(4,5,6,7),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)],needles if 'needles' in globals() else green)
cap('Planter_LeewardFrost',(-.201,.058,.341),.21,.298,.090)

def profiles(q,axis,val):
    return {((round(y,5) if axis=='x' else round(-x,5)),round(z,5)) for x,y,z in q if abs((x if axis=='x' else y)-val)<1e-6}
p0=profiles(bankS,'x',-.9)
assert p0==profiles(bankC,'x',-.9)==profiles(bankC,'y',.9),'Bank turn grid interface mismatch'
assert min(edge_x+overlap,edge_y+overlap)>1.0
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
def dimensions(asset):
    return report['SM_RF_'+asset]['source']['boundsMetres']
for asset in ('PavingBay_180','DrainCourse_180','WindbreakLattice_180'):
    bb=dimensions(asset)
    assert abs(bb[0][0]+.90)<.0002 and abs(bb[1][0]-.90)<.0002,(asset,bb)
assert abs(dimensions('PavingBay_180')[1][2])<.004
assert abs(dimensions('MineralWaterInsert')[1][2]-water_z)<.0002
# Sample the fitted shell and water meshes at their assembled plane against the analytic profile.
inner_outline=loftp([(edge_x,edge_y,water_z,0)])
water_outline=loftp([(edge_x+overlap,edge_y+overlap,water_z,0)])
seals=[math.hypot(a[0]-b[0],a[1]-b[1]) for a,b in zip(inner_outline,water_outline)]
assert min(seals)>.010 and max(seals)<.014
cur=bpy.data.collections.new('Courtyard_Assembly');sc.collection.children.link(cur)
layout=[]
def inst(asset,xyz,deg=0):
    key='SM_RF_'+asset; orig=next(iter(assets[key][1].objects))
    ob=orig.copy();cur.objects.link(ob);ob.name='Demo_'+asset
    ob.location=xyz;ob.rotation_euler[2]=math.radians(deg)
    layout.append({'asset':key,'blenderXYZMetres':xyz,'blenderZRotationDeg':deg})
inst('BasaltSoakBasin',(.33,.54,0))
inst('MineralWaterInsert',(.33,.54,0))
inst('SoakInwardSteps',(.33,-.64,0))
for x in (-1.47,.33,2.13):inst('PavingBay_180',(x,-2.014,-.09))
inst('DrainCourse_180',(.33,-.876,-.09))
for y in (.10,1.9):inst('PavingBay_180',(-2.75,y,-.088),90)
for x in (-1.47,.33,2.13):inst('WindbreakLattice_180',(x,2.73,-.345))
for x in (-2.37,-.57,1.23,3.03):inst('WindbreakJunctionPier',(x,2.73,-.345))
inst('WindbreakLattice_180',(3.03,1.83,-.345),-90)
inst('WindbreakJunctionPier',(3.03,.93,-.345))
inst('SnowBankStraight_180',(2.13,3.31,-.345))
inst('SnowBankCorner_90',(3.93,3.31,-.345))
inst('SnowBankStraight_180',(3.93,5.11,-.345),90)
inst('WinterBambooPlanter',(-1.82,1.83,-.254),-7)
inst('WinterBambooPlanter',(2.64,.49,-.346),123)
(base/'AssemblyAndFit_QA.json').write_text(json.dumps({'notes':'Blender XYZ metres; Z up; default facade outward -Y. Scenic pool, not a puzzle water controller.',
     'bayPitchMetres':1.8,'waterSurfaceZMetres':water_z,'waterEdgeVisualOverlapMetres':[min(seals),max(seals)],'bankTurnSeamProfileMatches':True,
     'bankSeamProfileVertices':len(p0),'assembly':layout},indent=2)+'\n')
def context(path,names):
    if not path.exists():return
    with bpy.data.libraries.load(str(path),link=False) as (src,dst):
        dst.objects=[n for n in names if n in src.objects]
    for ob in dst.objects:
        cur.objects.link(ob)
        loc,scale,deg=names[ob.name]
        ob.name='Context_'+ob.name;ob.location=loc;ob.scale=(scale,)*3;ob.rotation_euler[2]=math.radians(deg)
context(base.parent/'EngawaModularKit'/'SnowInn_EngawaKit.blend',{
    'SM_EN_Deck_180':((-4.55,.09,-.087),1,0),
    'SM_EN_EavesStraight_180':((-4.55,.09,-.087),1,90),
    'SM_EN_ShojiBay_180':((-5.46,.09,-.087),1,90),
    'SM_EN_PierPost':((-3.86,-.8,-.087),1,0)})
context(base.parent/'InnThresholdDressing'/'SnowInn_InnThresholdDressing.blend',{
    'SM_ITD_WindBentPine':((-3.1,3.51,-.346),.82,-20),
    'SM_ITD_SplitBasaltCluster':((3.69,-.43,-.346),.71,9)})
context(base.parent/'OnsenGuestroomDressing'/'SnowInn_OnsenGuestroom.blend',{
    'SM_OG_RinseStationSet':((-1.97,-1.84,-.085),.97,7)})
for name,locs in [
    ('Context_SM_EN_PierPost',[(-3.86,.98,-.087),(-5.38,-.8,-.087),(-5.38,.98,-.087)]),
    ('Context_SM_EN_Deck_180',[(-4.55,1.89,-.087)]),
    ('Context_SM_EN_EavesStraight_180',[(-4.55,1.89,-.087)]),
    ('Context_SM_EN_ShojiBay_180',[(-5.46,1.89,-.087)])]:
    ref=bpy.data.objects.get(name)
    if ref:
        for pos in locs:
            dup=ref.copy();cur.objects.link(dup);dup.location=pos
box('Showcase_SnowCourtyard',(0,.62,-.508),(11.8,10.94,.324),snow,.10)
for x,y,w,d in [(-4.31,-1.55,1.66,1.1),(2.95,-2.0,.79,1.1),(-1.76,2.18,1.75,.97),(3.8,-.17,1.10,1.78),(-3.55,2.1,1.18,1.29)]:
    cap('Courtyard_Drift',(x,y,-.399),w,d,.16)
box('Studio_Floor',(0,0,-.73),(200,200,.055),frost,0)
# An optional volumed preview suggests warm water; these objects are not exported to Unity.
mist=bpy.data.materials.new('Preview_Only_SoftSteam');mist.use_nodes=True
nt=mist.node_tree;nt.nodes.clear()
outnode=nt.nodes.new('ShaderNodeOutputMaterial')
vol=nt.nodes.new('ShaderNodeVolumePrincipled');vol.inputs['Color'].default_value=(.77,.86,1,1);vol.inputs['Anisotropy'].default_value=.23
tex=nt.nodes.new('ShaderNodeTexCoord');dst=nt.nodes.new('ShaderNodeVectorMath');dst.operation='DISTANCE';dst.inputs[1].default_value=(.5,.5,.5)
nt.links.new(tex.outputs['Generated'],dst.inputs[0])
grad=nt.nodes.new('ShaderNodeMapRange');grad.inputs['From Min'].default_value=.03;grad.inputs['From Max'].default_value=.5;grad.inputs['To Min'].default_value=1;grad.inputs['To Max'].default_value=0
nt.links.new(dst.outputs['Value'],grad.inputs['Value'])
noi=nt.nodes.new('ShaderNodeTexNoise');noi.inputs['Scale'].default_value=4.3;noi.inputs['Detail'].default_value=2;nt.links.new(tex.outputs['Generated'],noi.inputs['Vector'])
mul=nt.nodes.new('ShaderNodeMath');mul.operation='MULTIPLY';nt.links.new(grad.outputs['Result'],mul.inputs[0]);nt.links.new(noi.outputs['Fac'],mul.inputs[1])
amt=nt.nodes.new('ShaderNodeMath');amt.operation='MULTIPLY';amt.inputs[1].default_value=.76
nt.links.new(mul.outputs[0],amt.inputs[0]);nt.links.new(amt.outputs[0],vol.inputs['Density']);nt.links.new(vol.outputs['Volume'],outnode.inputs['Volume'])
for i,(pnt,d) in enumerate([((.71,.72,.22),(1.50,.90,.78)),((.07,.88,.30),(1.38,.95,.95)),((.50,.21,.105),(1.9,1.12,.60))]):
    box('Preview_Steam_'+str(i),pnt,d,mist,0,rz=.31*i)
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
cam.location=(7.2,-12.2,9.15);aim(cam,(-.5,.66,.53));camd.type='ORTHO';camd.ortho_scale=11.5;sc.camera=cam
sc.render.engine='CYCLES';sc.cycles.samples=24;sc.cycles.use_denoising=True
sc.render.resolution_x=1600;sc.render.resolution_y=1180;sc.render.resolution_percentage=100
sc.render.image_settings.file_format='PNG';sc.render.filepath='//Rotenburo_Assembly_Preview.png'
for panel in bpy.data.screens:
    for a in panel.areas:
        if a.type=='VIEW_3D':
            a.spaces.active.region_3d.view_perspective='CAMERA';a.spaces.active.shading.color_type='MATERIAL'
(out/'Materials.json').write_text(json.dumps({'source':'Snow Inn / Rotenburo Kit','materialRecipes':{m:c for m,c in colors.items() if any(m in e['source']['materialSlots'] for e in report.values())}},indent=2)+'\n')
(base/'MeshAndFBX_QA.json').write_text(json.dumps(report,indent=2)+'\n')
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(base/'SnowInn_RotenburoKit.blend'))
bpy.ops.render.render(write_still=True)
for item in list(cur.objects):
    if item.name.startswith("Preview_Steam"): bpy.data.objects.remove(item,do_unlink=True)

for o in cur.objects:
    if o.name.startswith("Demo_"):
        o.data=o.data.copy()
        mod=o.modifiers.new("QA_Wireframe","WIREFRAME");mod.thickness=.004;mod.use_even_offset=False
        o.data.materials.clear();o.data.materials.append(bark)
sc.render.engine='BLENDER_WORKBENCH';sc.display.shading.light='STUDIO';sc.display.shading.color_type='MATERIAL'
sc.display.shading.show_cavity=True
cam.location=(-7.2,-10.8,9.4);aim(cam,(-.14,.8,1.13))
sc.render.filepath='//Rotenburo_Assembly_Wire.png';bpy.ops.render.render(write_still=True)
print(json.dumps(report))
