"""blender -b --factory-startup --python-exit-code 1 -P Tools/Blender/ch8/garden/P6/passage.py
Build in player metres. Only the drawn skin changes. The game owns all support planes.
"""
import bpy, bmesh, json, math, random
from mathutils import Vector, Matrix
from pathlib import Path
from collections import defaultdict

root = Path(__file__).resolve().parents[5]
out = root/'Assets/_Project/Art/GardenP6'
out.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1
rng = random.Random(604)
parts = defaultdict(list)
lamps = []
solids = []
wood, red, dark, trim = 'timber', 'lacquer', 'tile', 'bronze'
ash, block, pale = 'stone', 'masonry', 'Limewash'

def box(t,x,y,z,w,h,d,angle=0):
    assert min(w,h,d) > .003
    # Rotate the abutment and the ramp trim in elevation.
    m=Matrix.Translation((x,z,y)) @ Matrix.Rotation(-angle,4,'Y') @ Matrix.Diagonal((w,d,h,1))
    parts[zone,t].append(m)
    # Only continuous fabric contributes to the 80 cm bounce volume. Skip
    # moving panels, trim and sloped pieces whose bounds would seal open air.
    if (zone!='SlidingLeaf' and not angle and min(w,h,d)>.09 and max(w,h,d)>.8
            and t in (wood,ash,block,dark,pale,red)):
        def xyz(a,b,c):
            return dict(x=round(a,4),y=round(b,4),z=round(c,4))
        solids.append(dict(center=xyz(x,y,z),size=xyz(w,h,d),tone=t))

def floor(x0,x1,z0,z1,y,n,m):
    # Individually dressed flags over a continuous dark mortar bed.
    w,d=(x1-x0)/n,(z1-z0)/m
    box(dark,(x0+x1)/2,y-.163,(z0+z1)/2,x1-x0-.01,.268,z1-z0-.01)
    for i in range(n):
        for j in range(m):
            box(ash,x0+(i+.5)*w,y-.03,z0+(j+.5)*d,w-.008,.06,d-.008)

def run(x,z,along_z):
    def member(t,u,y,offset,w,h,d):
        if along_z: box(t,x+offset,y,z+u,d,h,w)
        else: box(t,x+u,y,z+offset,w,h,d)
    return member

def wall(M,a,b,y,sign,windows,corner_reveal=None):
    # Openings are filled with through-lattices. Solid wall and skirt finish
    # behind the posts, not through the opening. Faces follow collision planes.
    length=b-a
    c=(a+b)/2
    for h,dy,thick,tone in ((.1,.19,.142,ash),(.58,.068,.129,ash),(.635,.04,.128,dark)):
        M(tone,c,y+h,sign*.015,length,dy,thick)
    for k in range(2):
        count=math.ceil(length/.54)
        for i in range(count):
            pitch=length/count
            M(block,c-length/2+pitch*(i+.5),y+.283+k*.176,sign*.007,pitch-.008,.17,.085)
    M(dark,c,y+.372,-sign*.049,length,.37,.059)
    # Use a full-depth head and sill so the reveal reads when walking past it.
    for p,q in ((.65,.98),(2.28,3.68)):
        if not corner_reveal:
            M(pale,c,y+(p+q)/2,-sign*.083,length,q-p,.159)
        else:
            # Cut the same final bay from sill to exposed eave, rather than
            # drawing another window at the normal shopfront sill height.
            l,r=corner_reveal
            for start,end in ((a,l),(r,b)):
                M(pale,(end+start)/2,y+(p+q)/2,-sign*.083,end-start,q-p,.159)
            if p>1:
                crest=2.85
                M(pale,(l+r)/2,y+(crest+q)/2,-sign*.083,r-l,q-crest,.159)
    last=a
    if corner_reveal:
        l,r=corner_reveal
        assert a<l<r<windows[0][0]-windows[0][1]/2
        M(pale,(l+a)/2,y+1.63,-sign*.083,l-a,1.30,.159)
        last=r
    for u,width in windows:
        l,r=u-width/2,u+width/2
        if l>last: M(pale,(l+last)/2,y+1.63,-sign*.083,l-last,1.3,.159)
        last=r
        for side in (-1,1):
            M(wood,u+side*(width/2-.044),y+1.63,sign*.006,.088,1.302,.144)
            M(wood,u,y+1.63+side*.61,sign*.009,width-.172,.087,.146)
            M(ash,u,y+1.63+side*.69,sign*.017,width+.15,.078,.223)
            M(red,u+side*(width/2-.111),y+1.63,-sign*.012,.036,1.133,.076)
        # Paired rails and a broken-key pattern framing a clear band of scenery.
        count=round((width-.24)/.32)
        pitch=(width-.24)/count
        for i in range(1,count):
            M(wood,l+.12+pitch*i,y+1.63,-sign*.028,.034,1.14,.051)
        for s in (-1,1):
            M(wood,u,y+1.63+s*.333,-sign*.021,width-.239,.043,.064)
            for i in range(count):
                v=l+.12+(i+.5)*pitch
                M(wood,v,y+1.63+s*.454,-sign*.021,.033,.205,.051)
                M(wood,v+pitch*.25,y+1.63+s*.46,-sign*.021,pitch*.5,.03,.041)
    if b>last: M(pale,(last+b)/2,y+1.63,-sign*.083,b-last,1.30,.159)
    # The reverse elevation is seen from the landing and through the study door.
    M(block,c,y+.322,-sign*.121,length-.012,.644,.118)
    M(ash,c,y+.665,-sign*.139,length-.018,.096,.149)
    M(wood,c,y+2.493,-sign*.149,length-.041,.157,.135)
    M(wood,c,y+2.51,sign*.032,length-.019,.182,.17)
    M(trim,c,y+2.402,sign*.048,length,.028,.13)
    M(red,c,y+2.689,sign*.015,length-.033,.146,.18)

def post(M,u,y,s):
    M(wood,u,y+1.432,s*.023,.174,2.51,.184)
    M(ash,u,y+.138,s*.014,.225,.254,.212)
    M(dark,u,y+.28,s*.015,.236,.047,.231)
    M(trim,u,y+.32,s*.024,.2,.035,.195)
    for i in range(3):
        M(red if i==1 else wood,u,y+2.252+i*.086,s*(.047+.032*i),.24+.126*i,.082,.209+.051*i)

def lamp(M,u,y,s,x,z,through_shade=False):
    # On the study corner the same supported fixture now sits in a
    # ventilated open bay. Reveal its silk side under the fixed hood;
    # the original light source and the other four shades remain fixed.
    h=y+1.864
    if through_shade:
        u-=.134
        M(dark,u,h+.272,s*.024,.37,.162,.098)
    else:
        M(dark,u,h,s*.042,.37,.684,.098)
    M('paper',u,h,s*.153,.268,.413,.179)
    for side in (-1,1):
        M(wood,u+side*.136,h,s*.155,.025,.438,.209)
        M(trim,u,h+side*.17,s*.247,.283,.017,.018)
        M(wood,u,h+side*.239,s*.152,.353,.06,.285)
        M(trim,u,h+side*.283,s*.143,.269,.028,.233)
        M(wood,u+side*.068,h,s*.246,.012,.407,.014)
    lamps.append(dict(x=x,y=h,z=z))

zone='PineHall'
floor(106.5,113,-1.5,1.5,10.8,9,6)
south=run(0,-1.5,False)
north=run(0,1.5,False)
wall(south,106.31,113,10.8,1,[(108.17,1.68),(111.16,1.73)])
wall(north,106.31,109.8,10.8,-1,[(108.17,1.62)])
wall(north,112.2,113,10.8,-1,[])
for x in (106.87,109.63,112.62):
    post(south,x,10.8,1)
    post(north,x,10.8,-1)
    box(wood,x,13.49,0,.182,.221,3.06)
    for s in (-1,1):
        box(red,x,13.304,s*1.264,.208,.14,.455)
        box(trim,x,13.216,s*1.276,.215,.031,.39)
lamp(south,109.63,10.8,1,109.63,-1.11)
lamp(north,112.62,10.8,-1,112.62,1.11)
for i in range(16):
    box(wood,106.65+i*.408,13.62,0,.076,.124,2.96)
box(wood,111,13.453,1.568,2.51,.256,.24)
for x in (109.81,112.19): box(red,x,12.084,1.565,.139,2.578,.191)

# Framed head and stone shoes on the exposed return elevation.
for x in (109.739,112.267):
    box(wood,x,12.208,1.709,.157,2.838,.174)
    box(ash,x,10.938,1.711,.211,.266,.212)
    box(trim,x,11.103,1.724,.183,.047,.198)
    box(red,x,13.32,1.736,.298,.143,.251)
    box(wood,x,13.442,1.758,.425,.117,.32)
box(red,111,13.55,1.734,2.966,.153,.217)
box(trim,111,13.456,1.741,2.278,.034,.229)
box(wood,111,13.77,1.678,2.52,.287,.156)
for x in (106.94,108.16,109.37,112.73):
    box(wood,x,11.693,1.713,.094,1.761,.106)

zone='CloudLanding'
floor(109.8,112.2,1.5,6.8,10.8,4,7)
box(ash,111,10.777,1.824,2.256,.092,.157)
floor(106,112.2,6.8,9.2,10.8,8,4)
# Mark the exposed sides without presenting a false guardrail or adding walkable area.
def edge(M,a,b,s):
    mid=(a+b)/2
    L=b-a
    for i in range(math.ceil(L/.84)):
        pitch=L/math.ceil(L/.84)
        M(ash,a+(i+.5)*pitch,10.76,s*.09,pitch-.006,.174,.174)
    M(dark,mid,10.793,s*.211,L,.046,.065)
    M(trim,mid,10.811,s*.209,L-.014,.019,.016)
    M(block,mid,10.568,s*.063,L,.163,.115)
    M(ash,mid,10.455,s*.044,L,.078,.118)
    M(wood,mid,10.314,s*.16,L,.212,.18)
    for i in range(math.floor(L/1.22)):
        u=a+(i+.5)*L/math.floor(L/1.22)
        for j in range(3):
            M(ash,u,10.138-.119*j,s*(.177+.08*j),.266-.032*j,.12,.31-.039*j)
    # Shallow drainage course at the drop. No posts on the player's path.
    M(ash,mid,10.834,s*.046,L-.036,.074,.083)
edge(run(112.2,0,True),1.74,9.2,-1)
edge(run(109.8,0,True),1.74,6.8,1)
edge(run(0,9.2,False),106,112.02,-1)
edge(run(0,6.8,False),106,109.8,1)
for x,z in ((111,3.34),(111,7.95),(107.23,8)):
    box(block,x,6.61,z,1.055,5.89,1.05)
    for j in range(4):
        r=1.21+j*.24
        box(ash if j%2 else block,x,9.618+j*.169,z,r,.175,r)
    box(wood,x,10.358,z,2.065,.276,2.034)
    for side in (-1,1):
        box(wood,x+side*.548,9.613,z,.19,1.435,.198,-side*.635)
# Parallel runners follow the slope without steps.
a=math.atan2(2.8,6)
for s in (-1,1):
    for dz,width,t in ((1.094,.19,ash),(.951,.087,dark),(.949,.017,trim)):
        box(t,103,9.38 if t!=trim else 9.409,8+s*dz,6.612,.066 if t!=trim else .024,width,a)
    box(wood,103,9.048,8+s*.89,6.68,.287,.318,a)
for i in range(11):
    x=100.27+i*.545
    box(wood,x,8+(x-100)*2.8/6-.21,8,.15,.199,2.359,a)

# Fascia at the ends of the long gallery. The bracket seats hook into
# the tie beams, leaving the turn to the desk completely open.
for end,s in ((100,1),(27.2,-1)):
    box(red,end+s*.024,11.216,8,.11,.252,2.84)
    box(trim,end+s*.046,11.086,8,.106,.031,2.885)
    box(wood,end+s*.042,11.041,8,.166,.065,2.912)
    for i in range(-6,7):
        box(wood,end-s*.632,11.067,8+i*.206,1.262,.126,.082)
    for k in (-1,1):
        z=8+k*.936
        box(wood,end-s*.954,10.967,z,2.013,.154,.142)
        box(trim,end-s*.964,10.879,z,2.03,.031,.153)
        box(red,end-s*1.127,10.735,z,.177,.264,.285)
        box(wood,end-s*1.132,10.848,z,.348,.147,.422)
        box(wood,end-s*1.117,10.59,z,.158,.082,.203)
    box(wood,end-s*1.128,10.75,8,.14,.17,2.736)
zone='StudyWalk'
floor(27.2,29.6,9.2,16.7,8,4,10)
floor(26.6,29.6,16.7,22.4,8,5,8)
east=run(29.6,0,True)
west=run(26.76,0,True)
wall(east,9.1,22.4,8,-1,[(11.83,1.94),(15.38,1.96),(18.91,1.98)],
     corner_reveal=(9.186,10.76))
wall(west,8.88,18.3,8,1,[])
wall(west,20.76,22.4,8,1,[])
# The book presses occupy the existing 44 cm setback only, outside the lane.
for i in range(3):
    z=10.51+2.412*i
    box(wood,26.967,9.224,z,.396,2.46,2.392)
    box(dark,27.171,8.105,z,.041,.20,2.4)
    for shift in (-1.122,0,1.122):
        box(wood,27.192,9.656,z+shift,.084,1.383,.073)
    box(dark,27.103,8.016,z,.224,.069,2.41)
    for side in (-1,1):
        c=z+side*.568
        box(red,27.181,8.548,c,.034,.607,1.061)
        box(wood,27.197,8.541,c,.027,.501,.962)
        box(trim,27.214,8.64,z+side*.125,.022,.16,.056)
        box('silk',27.173,9.664,c,.049,1.327,1.067)
        for k in range(-3,4):
            box(wood,27.195,9.67,c+k*.141,.04,1.337,.025)
        for yy in (9.09,9.27,10.067,10.25):
            box(wood,27.201,yy,c,.042,.032,1.078)
    for y in (8.225,8.934,10.375):
        box(wood,27.075,y,z,.312,.079,2.398)
    box(trim,27.218,8.895,z,.029,.021,2.354)
# Ceiling frame on the existing tie beam spacing. Keep the entire shutter clear.
for i in range(4):
    z=10.1+i*3.52
    post(east,z,8,-1)
    if i!=3: post(west,z,8,1)
    box(wood,28.172,10.875,z,2.841,.244,.18)
    for s in (-1,1):
        box(red,28.18+s*1.116,10.666,z,.598,.172,.188)
        box(trim,28.18+s*1.116,10.565,z,.468,.029,.207)
        box(wood,28.18+s*.998,10.526,z,.626,.095,.108,s*.59)
    if i in (0,2,3): lamp(east,z,8,-1,29.202,z,through_shade=(i==0))
for x in (27.41,28.87):
    box(red,x,11.097,15.762,.144,.195,13.171)
    box(trim,x,10.998,15.762,.17,.026,13.18)
for j in range(37):
    box(wood,28.18,11.24,9.296+j*.354,2.909,.126,.077)
box(dark,28.166,11.355,15.755,2.934,.102,13.32)
for z in (18.24,20.82):
    post(west,z,8,1)
box(red,26.747,10.693,19.53,.21,.211,2.68)
# Recessed architrave around the index. Nothing crosses its sweep or shutter.
for x in (27.458,29.338):
    box(wood,x,9.391,21.874,.115,2.755,.308)
    box(ash,x,8.147,21.868,.162,.277,.392)
    box(trim,x,10.607,21.847,.15,.041,.365)
box(wood,28.4,10.77,21.878,2.08,.143,.392)
# Panel the return next to the dial.
box(red,26.803,9.366,21.554,.103,2.46,1.358)
for i in range(7):
    box(wood,26.866,9.357,20.938+i*.184,.027,2.362,.084)
zone='SlidingLeaf'
for side in (-1,1):
    # Parent this batch under Shortcut so the lattice disappears with the leaf.
    x=26.68+side*.11
    for z in (18.37,20.69): box(wood,x,9.271,z,.045,2.51,.079)
    box(wood,x,8.057,19.53,.04,.099,2.419)
    for y in (8.14,8.786,10.328,10.479):
        box(wood,x,y,19.53,.036,.064,2.45)
    for i in range(7):
        z=19.53+(i-3)*.32
        box(wood,x,8.46,z,.039,.574,.301)
        box(trim,x+side*.021,8.715,z,.012,.014,.226)
        for dy in (-.558,.56):
            box(wood,x,9.56+dy,z,.031,.031,.326)
        box(wood,x,9.553,z,.028,1.513,.025)

# Closed bevelled solids, grouped by room and material. Project wood along its
# longest local edge. UV0 is tiled, UV1 is reserved for the importer.
records=[]
for (group,tone),members in parts.items():
    name=f'SM_C8_P6_{group}_{tone}'
    bm=bmesh.new()
    for matrix in members:
        verts=bmesh.ops.create_cube(bm,size=1,matrix=matrix)['verts']
        width=min(matrix.to_scale())
        edges=list({e for v in verts for e in v.link_edges})
        bmesh.ops.bevel(bm,geom=edges+verts,offset=min(.012,.14*width),segments=1,affect='EDGES')
    bm.normal_update()
    uv=bm.loops.layers.uv.new('Metres')
    uv1=bm.loops.layers.uv.new('Detail')
    for f in bm.faces:
        n=f.normal
        tangent=max(f.edges,key=lambda e:e.calc_length())
        u=(tangent.verts[1].co-tangent.verts[0].co).normalized()
        if tone in (pale,'paver',block,ash,dark):
            u=Vector((1,0,0)) if abs(n.x)<.8 else Vector((0,1,0))
            u=(u-n*u.dot(n)).normalized()
        v=n.cross(u).normalized()
        offset=Vector((rng.random(),rng.random())) if tone!=pale else Vector((0,0))
        for l in f.loops:
            co=l.vert.co
            st=Vector((co.dot(u),co.dot(v)))*(.48 if tone!=wood else .68)+offset
            l[uv].uv=st
            l[uv1].uv=st
    assert all(e.is_manifold for e in bm.edges)
    assert all(f.calc_area()>1e-9 for f in bm.faces)
    bmesh.ops.triangulate(bm,faces=list(bm.faces))
    mesh=bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    assert not mesh.validate()
    obj=bpy.data.objects.new(name,mesh)
    scene.collection.objects.link(obj)
    mesh.materials.append(bpy.data.materials.get(tone) or bpy.data.materials.new(tone))
    mesh.update()
    bpy.context.view_layer.update()
    lo,hi=[Vector([op(p[i] for p in obj.bound_box) for i in range(3)]) for op in (min,max)]
    mid=(lo+hi)*.5
    records.append(dict(name=name,group=group,tone=tone,center=[mid.x,mid.z,mid.y],
                        size=list(hi-lo),tris=len(mesh.polygons),uv=len(mesh.uv_layers)))
for group in sorted(set(r['group'] for r in records)):
    for obj in scene.objects:
        obj.select_set(obj.name.startswith('SM_C8_P6_'+group+'_'))
    assert 'FINISHED' in bpy.ops.export_scene.fbx(filepath=str(out/(group+'.fbx')),object_types={'MESH'},
        use_selection=True,axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_UNITS',
        bake_space_transform=True,mesh_smooth_type='FACE',use_tspace=True,bake_anim=False)
(out/'P6.json').write_text(json.dumps(dict(geometry=records,lights=lamps,solids=solids),indent=2)+'\n')
print('P6',len(records),'meshes',sum(r['tris'] for r in records),'triangles')
