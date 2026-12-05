"""Inn threshold scenery props for NULL SPACE / Snow Inn."""
import bpy, bmesh, math, random, json, sys, os
from pathlib import Path
from mathutils import Vector, Matrix
from math import pi
base=Path(__file__).resolve().parent
out=(base/'../../../../Assets/_Project/Art/Models/Parts/SnowInnEngawaFitted').resolve()
bpy.ops.wm.read_factory_settings(use_empty=True)
rng=random.Random(602)
sc=bpy.context.scene
sc.name='00 / Snow Inn - Engawa Fit'
sc.unit_settings.system='METRIC'
colors={}
def mat(name,h,s):
    def lin(c): return c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4
    m=bpy.data.materials.new('M_EF_'+name)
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
def named(key):begin('SM_EF_'+key)
"""Generate exact Chapter 6 visual replacements from the level fixtures, or a custom straight run."""
import argparse
parser=argparse.ArgumentParser()
parser.add_argument('--level-json',type=Path,default=base/'../../../../Assets/_Project/Data/Levels/Level_C6_SnowInn.json')
parser.add_argument('--out',type=Path,default=out)
parser.add_argument('--length',type=float);parser.add_argument('--depth',type=float)
parser.add_argument('--floor-height',type=float);parser.add_argument('--thickness',type=float)
parser.add_argument('--name',default='Custom')
arg=parser.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
out=arg.out.resolve();out.mkdir(parents=True,exist_ok=True)
if any(v is not None for v in (arg.length,arg.depth,arg.floor_height,arg.thickness)):
    assert all(v is not None for v in (arg.length,arg.depth,arg.floor_height,arg.thickness))
    assert arg.length>=.6 and arg.depth>=.7 and arg.thickness>=.025
    assert arg.name.isalnum()
    specs=[dict(name=arg.name,length=arg.length,depth=arg.depth,height=arg.floor_height,thick=arg.thickness,center=(0,0),room='Custom',fixture='Custom')]
    level=None
else:
    level=json.loads(arg.level_json.read_text())
    rr={r['roomId']:r for r in level['rooms']}
    specs=[]
    for name,room,ident in [('SIDE','Room_SIDE','Veranda_SIDE'),('BYARD','Room_BYARD','Veranda_BYARD'),('POND','Room_POND','Gallery')]:
        r=rr[room];f=next(f for f in r['fixtures'] if f['id']==ident)
        assert f['type']=='Block'
        p=f['center'];s=f['size']
        specs.append(dict(name=name,room=room,fixture=ident,length=s['x'],depth=s['z'],height=p['y']+s['y']/2,thick=s['y'],center=(p['x'],p['z'])))
    # Existing POND north canopy extends beyond the 5 m Gallery block. Replace only its art;
    # append a separate roof-only continuation to retain cover and existing andons west of the fitted run.
    p=specs[2]; start=-rr['Room_POND']['size']['x']/2+.68; stop=p['center'][0]-p['length']/2
    specs.append(dict(name='POND_WestEaves',room=p['room'],fixture='ExistingCanopyVisual',
                      length=stop-start,depth=p['depth'],height=p['height'],thick=0,center=((start+stop)/2,p['center'][1])))

deepCedar=mat('CounterBatten','4B372E',.20);sandCedar=mat('AmberCedar','9C7658',.24)
snowblue=mat('SnowBlueShade','C7CDE5',.21);snowtop=mat('SnowSoft','E2E3F0',.12)
rust=mat('BasaltMasonry','646B81',.24);foundation=mat('GalleryStone','737B8A',.28)
ceilingWood=mat('RafterCutEnd','A58163',.33)

REFERENCE=base/'SnowInn_EngawaKit.blend'
ref_names={'SM_EN_PierPost','SM_EN_ShojiBay_180','SM_EN_PlasterBay_180'}
with bpy.data.libraries.load(str(REFERENCE),link=False) as (lib,loaded):
    assert ref_names.issubset(lib.objects);loaded.objects=sorted(ref_names)
ref={o.name:o for o in loaded.objects}
refPalette={
    'M_EN_Cedar':wood,'M_EN_DarkCedar':bark,'M_EN_Hinoki':woodlight,'M_EN_WarmPlaster':plaster,
    'M_EN_ShojiPaper':paper,'M_EN_WoodGrain':russet,'M_EN_Basalt':basalt,'M_EN_BasaltFace':stone,
    'M_EN_Sand':sandCedar,'M_EN_IvoryPaint':paper}
for ob in ref.values():
    materials=list(ob.data.materials)
    for i,m in enumerate(materials):
        if m is None: continue
        if m.name in refPalette: ob.data.materials[i]=refPalette[m.name]
        elif m.node_tree:
            o_name=m.name.replace('M_EN_','')
            if 'M_EF_'+o_name not in colors:
                pr=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
                col=pr.inputs['Base Color'].default_value
                def srgb(c):return c*12.92 if c<=.0031308 else 1.055*(c**(1/2.4))-.055
                h=''.join(f'{round(min(1,max(0,srgb(c)))*255):02X}' for c in col[:3])
                refPalette[m.name]=mat(o_name,h,1-pr.inputs['Roughness'].default_value)
            ob.data.materials[i]=bpy.data.materials['M_EF_'+o_name]
def copy_ref(kind,n,p,scale):
    o=ref['SM_EN_'+kind].copy();o.data=o.data.copy();o.name=n;cur.objects.link(o)
    o.location=p;o.scale=scale
    return o
def slab(spec):
    L,D,H=spec['length'],spec['depth'],spec['thick'];p=spec['pitch']
    # Linked plank faces make a single watertight deck: joints are material lines, with zero gap or z-fighting.
    x=[-L/2+i*p for i in range(spec['bays']+1)];nr=max(3,round(D/.18))
    y=[-D/2+j*D/nr for j in range(nr+1)]
    nx=len(x);n=nx*len(y)
    vv=[(a,b,z) for z in (-min(H,.18),0) for b in y for a in x]
    ff=[]; palette=[]
    for j in range(nr):
        for i in range(nx-1):
            q=j*nx+i;face=(q,q+1,q+1+nx,q+nx)
            ff.extend((face[::-1],tuple(z+n for z in face)))
            palette.extend((0,(j*2+(i//2 if j%3==0 else 0))%5))
    edge=list(range(nx))+[j*nx+nx-1 for j in range(1,len(y))]+[nr*nx+i for i in range(nx-2,-1,-1)]+[j*nx for j in range(nr-1,0,-1)]
    for q,u in zip(edge,edge[1:]+edge[:1]):
        ff.append((q,u,u+n,q+n));palette.append(5)
    o=mesh('ENG_WalkSurface',vv,ff,wood)
    for c in (woodlight,russet,sandCedar,woodlight,deepCedar):o.data.materials.append(c)
    for f,i in zip(o.data.polygons,palette):f.material_index=i
    o['finished_floor_offset_metres']=0.0
    if H>.18:
        # Same face and bottom as the existing box collider (zero added support collision).
        foundationH=H-.18
        box('ENG_GalleryFoundation',(0,0,-.18-foundationH/2),(L,D,foundationH),foundation,0)
        for k in range(4):
            z=-.31-k*.54
            if z>-H:
                # Flush relief grooves all live on the vertical face; no raised boards above the walk plane.
                box('Gallery_StoneJoint_'+str(k),(0,-D/2-.001,z),(L,.006,.017),rust,0)
    return o

def face_solid(n,grid,thickness,ma):
    NX=len(grid[0]);NY=len(grid);v=[i for row in grid for i in row]
    N=len(v);v += [(x,y,z-thickness) for x,y,z in v]
    f=[]
    for j in range(NY-1):
        for i in range(NX-1):
            k=j*NX+i; q=(k,k+1,k+1+NX,k+NX)
            f.extend((q,tuple(i+N for i in q[::-1])))
    edge=list(range(NX))+[j*NX+NX-1 for j in range(1,NY)]+[(NY-1)*NX+i for i in range(NX-2,-1,-1)]+[j*NX for j in range(NY-2,0,-1)]
    f.extend((i,j,j+N,i+N) for i,j in zip(edge,edge[1:]+edge[:1]))
    return mesh(n,v,f,ma)
def canopy(spec):
    L,D=spec['length'],spec['depth'];pool=spec['name'].startswith('POND')
    ya=-D/2+(.135 if pool else -.145); yb=D/2-.10
    low=2.684 if pool else 2.671; high=3.073 if pool else 3.325
    def zh(y):return low+(high-low)*(y-ya)/(yb-ya)
    # Separate roof boards, thick vertical fascia, regularly patterned exposed end grain.
    face_solid('Roof_HinokiDeck',[[(-L/2,y,zh(y)),(L/2,y,zh(y))] for y in (ya,yb)],.154,tile)
    box('Roof_CedarFascia',(0,ya+.029,low-.095),(L,.145,.203),bark,.012)
    box('Roof_FasciaEdge',(0,ya-.052,low-.065),(L,.045,.076),russet,.005)
    space=L/max(2,round(L/.33))
    count=max(2,round(L/.33))
    for i in range(count):
        x=-L/2+(i+.5)*space
        y_mid=(ya+yb)/2
        bars('Roof_ExposedRafter_'+str(i),(x,ya-.066,zh(ya)-.217),(x,yb-.012,zh(yb)-.211),.090,.124,wood if i%3 else ceilingWood)
        box('Roof_RafterEnd_'+str(i),(x,ya-.068,zh(ya)-.217),(.089,.054,.110),ceilingWood,.008)
    # The lips have rhythmic drips and different profile depths. Seam ends stay exactly matched.
    xx=[-L/2+i*L/(count*4) for i in range(count*4+1)]
    def wav(i):
        if i in (0,len(xx)-1):return 0
        s=i/(len(xx)-1)*L
        return .50+.29*math.cos(s*(2*math.pi/.54)+.1)+.20*math.cos(s*(2*math.pi/.82)+.2)
    ys=[ya,ya+.095,ya+.25,ya+.64,(ya+yb)/2+.25,yb]
    ys=sorted(set(ys))
    snow_grid=[]
    for j,y in enumerate(ys):
        row=[]
        for i,x in enumerate(xx):
            wave=wav(i)
            if j==0: row.append((x,y-.10-.064*wave,zh(y)+.068-.028*wave))
            elif j==1:row.append((x,y,zh(y)+.116+.035*wave))
            elif j==2:row.append((x,y,zh(y)+.128+.017*wave))
            elif j==len(ys)-1:row.append((x,y,zh(y)+.092))
            else:row.append((x,y,zh(y)+.108+.010*wave))
        snow_grid.append(row)
    snow_shell=face_solid('Roof_SnowMantle',snow_grid,.104,snowtop)
    snow_shell.data.materials.append(snowblue)
    for f in snow_shell.data.polygons:
        if f.normal.z<.25:f.material_index=1
    for i in range(max(2,round(L/.63))):
        x=-L/2+(i+.50)*L/max(2,round(L/.63))
        r=.115+.024*math.sin(i*1.91)
        depth=.099+.025*math.sin(i*1.02)
        z=low-.079-.022*math.sin(i*.62)
        ringrock('Roof_OverhangingSnowTongue_'+str(i),(x,ya-.112,z),r,depth,.139+.016*math.cos(i),snowtop,8,False)
    # A raised rear cap plus sloping diagonal end rakes makes the roof shape legible from the upper gallery.
    box('Roof_BackRidgeWood',(0,yb-.036,high+.059),(L,.126,.112),bark,.016)
    box('Roof_BackRidgeSnow',(0,yb-.036,high+.124),(L,.148,.074),snowtop,.022)
    west_end=spec['name']!='POND'
    east_end=spec['name']!='POND_WestEaves'
    for side,enabled in [(-1,west_end),(1,east_end)]:
        if not enabled:continue
        x=side*(L/2-.052)
        bars('Roof_SlopingEndRake',(x,ya-.036,low+.056),(x-side*.26,yb-.046,high+.130),.105,.109,tile)
        bars('Roof_SlopingRakeSnow',(x,ya-.016,low+.120),(x-side*.26,yb-.036,high+.186),.136,.087,snowtop)

def make(spec):
    name='SM_EF_'+spec['name'];named(spec['name'])
    L,D=spec['length'],spec['depth']
    spec['bays']=max(1,round(L/1.8));spec['pitch']=L/spec['bays']
    if spec['thick']>0:
        floor=slab(spec)
        if not spec['name'].startswith('POND'):
            # Posts and side walls intentionally stay behind the front walking edge.
            for i in range(spec['bays']+1):
                x=max(-L/2+.137,min(L/2-.137,-L/2+i*spec['pitch']))
                for y in (-D/2+.124,D/2-.133):
                    copy_ref('PierPost','ENG_CedarPost',(x,y,0),(1,1,1.012))
            for i in range(spec['bays']):
                x=-L/2+(i+.5)*spec['pitch']
                copy_ref('PlasterBay_180' if i%3 in (0,2) else 'ShojiBay_180','ENG_ReferenceBay',(x,D/2-.135,0),(spec['pitch']/1.8,1,1))
        else:
            # Preserve the existing north socket, float arrival and inlet screen clearance.
            # Keep columns on the far right, outside the float path x=3.20..5.80 and door opening x=4.40..6.60.
            for xx,yy in ((L/2-.145,-D/2+.302),(L/2-.145,D/2-.235)):
                copy_ref('PierPost','ENG_PondOuterPier',(xx,yy,0),(1,1,1.015))
    canopy(spec)

def stats(obs):
    coords=[];tri=0;bad=0;mm=set()
    for o in obs:
        if o.type!='MESH':continue
        x=o.evaluated_get(bpy.context.evaluated_depsgraph_get());me=x.to_mesh();me.calc_loop_triangles()
        tri+=len(me.loop_triangles);coords.extend(o.matrix_world@v.co for v in me.vertices)
        for m in me.materials:
            if m:mm.add(m.name.split('.')[0])
        bm=bmesh.new();bm.from_mesh(me)
        bad+=sum(not e.is_manifold for e in bm.edges)+sum(f.calc_area()<1e-10 for f in bm.faces)
        bm.free();x.to_mesh_clear()
    return dict(tris=tri,bounds=[[min(v[i] for v in coords) for i in range(3)],[max(v[i] for v in coords) for i in range(3)]],slots=sorted(mm),invalid=bad)
def finalize(part):
    group=assets['SM_EF_'+part['name']]
    ss,c=group;bpy.context.window.scene=ss
    all_mesh=[o for o in c.objects if o.type=='MESH']
    surface=next((o for o in all_mesh if o.name=='ENG_WalkSurface'),None)
    # Preserve a named walk mesh for Unity fit tests, separate from roof/structure.
    for o in all_mesh:
        o.modifiers.new('Engine_Triangulation','TRIANGULATE')
    for group,nam in [([o for o in all_mesh if o!=surface],'ENG_Structure'),([surface] if surface else [],'ENG_WalkSurface')]:
        if not group:continue
        bpy.ops.object.select_all(action='DESELECT')
        for o in group:o.select_set(True)
        bpy.context.view_layer.objects.active=group[0]
        bpy.ops.object.convert(target='MESH');bpy.ops.object.join()
        o=bpy.context.object;o.name=nam;o.data.name=part['name']+'_'+nam
        bpy.context.scene.cursor.location=(0,0,0)
        bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
        bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
    bpy.ops.object.select_all(action='SELECT')
    entry=stats(list(c.objects));assert entry['invalid']==0,(part['name'],entry)
    if surface:
        o=bpy.data.objects.get('ENG_WalkSurface')
        # Blender suffixes names when making multiple scene objects; locate by preserved data name.
        o=next(o for o in c.objects if '_ENG_WalkSurface' in o.data.name)
        walk=stats([o]);l,d=part['length'],part['depth'];want=[[-l/2,-d/2],[l/2,d/2]]
        assert all(abs(walk['bounds'][i][j]-want[i][j])<.00005 for i in range(2) for j in range(2)),(part,walk)
        assert abs(walk['bounds'][1][2])<.00001
        part['walkBoundsBlenderLocal']=walk['bounds']
    # Rename objects at export to keep the Unity test's exact AABB marker common to all three files.
    others=[o for o in bpy.data.objects if o.name=='ENG_WalkSurface' and o.name not in c.objects]
    for a in others:a.name=a.data.name
    for o in c.objects:
        if '_ENG_WalkSurface' in o.data.name:o.name='ENG_WalkSurface'
    fn='SM_EF_'+part['name']+'.fbx';path=out/fn
    bpy.ops.export_scene.fbx(filepath=str(path),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',
        apply_unit_scale=True,bake_space_transform=True,apply_scale_options='FBX_SCALE_UNITS',use_triangles=True,bake_anim=False)
    verify=bpy.data.scenes.new('FBXVerify');bpy.context.window.scene=verify
    assert bpy.ops.import_scene.fbx(filepath=str(path))=={'FINISHED'}
    exported=stats(verify.objects)
    assert exported['invalid']==0 and exported['tris']==entry['tris'] and exported['slots']==entry['slots'],(entry,exported)
    assert all(abs(a-b)<.0005 for u,w in zip(entry['bounds'],exported['bounds']) for a,b in zip(u,w))
    for ob in list(verify.objects):bpy.data.objects.remove(ob,do_unlink=True)
    bpy.context.window.scene=ss;bpy.data.scenes.remove(verify)
    part.update(file=fn,qa=entry,roundTrip=exported)
for spec in specs:
    # Ensure future walk-surface identification is exact even when more targets are added.
    for o in bpy.data.objects:
        if o.name=='ENG_WalkSurface':o.name=o.data.name
    make(spec)
    finalize(spec)
(out/'FittedMeasurements.json').write_text(json.dumps({
    'source':str(arg.level_json.name) if level else 'custom',
    'pivot':'Local Blender z=0 is physical finished floor; Unity imports to its local y=0',
    'targets':specs},indent=2)+'\n')
used={s for item in specs for s in item['qa']['slots']}
(out/'Materials.json').write_text(json.dumps({'source':'Snow Inn / exact fixture fit','materialRecipes':{n:d for n,d in colors.items() if n in used}},indent=2)+'\n')
bpy.context.window.scene=assets['SM_EF_'+specs[0]['name']][0]
bpy.context.preferences.filepaths.save_version=0
if level:bpy.ops.wm.save_as_mainfile(filepath=str(base/'SnowInn_Engawa_Fitted.blend'))
print(json.dumps([dict(s,qa=None,roundTrip=None) for s in specs]))
