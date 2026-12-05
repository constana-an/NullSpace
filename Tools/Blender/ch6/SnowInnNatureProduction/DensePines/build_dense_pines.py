"""Snow Inn nature bank and mesh functions. Blender metres, Z-up, bottom-center pivots."""
from pathlib import Path
import math
import random
import json
import sys

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[1] / "inn"))
import bpy
import bmesh
import igeom as G
import ipal as P
from mathutils import Vector

V = Vector
TAU = math.tau


def shell(buf, rings, paint):
    """A closed loft. paint(level, slice) maps triangles to palette keys."""
    n = len(rings[0])
    for level, (a, b) in enumerate(zip(rings, rings[1:])):
        for i in range(n):
            j = (i+1) % n
            k = paint(level, i)
            buf.poly((a[i], a[j], b[j]), k)
            buf.poly((a[i], b[j], b[i]), k)
    for ring, z, level in [(rings[0], -1, -1), (rings[-1], 1, len(rings)-1)]:
        center = sum(map(V, ring), V((0,0,0)))/n
        for i in range(n):
            j = (i+1) % n
            buf.poly((center, ring[i], ring[j]), paint(level,i), (0,0,z))


def branch(buf, a, b, r1, r2, n=6):
    a, b = V(a), V(b)
    direction = (b-a).normalized()
    u = direction.cross(V((1,0,0)))
    if u.length < .01:
        u = direction.cross(V((0,1,0)))
    u.normalize()
    v = direction.cross(u).normalized()
    rings = [[p + (u*math.cos(TAU*i/n) + v*math.sin(TAU*i/n))*r for i in range(n)]
             for p,r in ((a,r1),(b,r2))]
    shell(buf,rings,lambda *args:"bark")


def tuft(buf, start, tip, width, high, rng, n=8):
    """Splayed branch fan with snow draped over the crown and separated at tips."""
    a, b = V(start), V(tip)
    delta = b-a
    direction = V((delta.x,delta.y,0)).normalized()
    side = V((-direction.y,direction.x,0))
    angles = [TAU*i/n for i in range(n)]
    edges = [rng.uniform(.78,1.16) for _ in angles]
    tilt = [(rng.uniform(-.12,.12), rng.uniform(-.12,.12)) for t in angles]
    crown = (a+b)*.5
    length = delta.xy.length*.54
    rings=[]
    for scale,zoff in ((.55,-.23), (1,-.06), (.91,.16), (.57,.53), (.21,.76)):
        rings.append([crown + direction*(math.cos(t)*length*scale*e)
                      + side*(math.sin(t)*width*scale*e)
                      + V((0,0,delta.z*.5*math.cos(t)*scale+high*(zoff+.10*math.sin(3*t)+dz+ds*zoff)))
                      for t,e,(dz,ds) in zip(angles,edges,tilt)])
    shell(buf,rings,lambda j,i: ("snow" if j>=4 or (j==3 and i%4!=0)
                                else "snow_shade" if j==3 else "needle"))


def pine(buf, base, height, rng, variant=0, clearance=None, coarse=False, trunk_w=.24):
    x,y,z=base
    h=height
    tilt=(-.055 if variant%2 else .068)*h
    def stem(t):
        return V((x+tilt*t*t,y+.033*h*t*t,z+t*h))
    levels=(0,.31,.58,.79,1)
    # One tapered trunk, no internal overlapping end caps.
    rings=[]
    for j,t in enumerate(levels):
        r=max(.014,trunk_w*(1-.91*t)*(1.12 if j==0 else 1))
        rings.append([stem(t)+V((r*math.cos(TAU*i/7),r*math.sin(TAU*i/7),0)) for i in range(7)])
    shell(buf,rings,lambda *args:"bark")
    lo = .24 if clearance is None else max(.29,(clearance+.18)/h)
    tiers=8 if coarse else 10
    phase=rng.uniform(0,TAU)
    for layer in range(tiers):
        t=lo+(.975-lo)*layer/(tiers-1)
        nd=4 if coarse else (6 if layer<5 else 5)
        for i in range(nd):
            a=phase + layer*1.12 + TAU*i/nd+rng.uniform(-.14,.14)
            length=h*(.38*(1-t)**.85+.020)*rng.uniform(.86,1.15)
            b=stem(t)+V((length*math.cos(a),length*math.sin(a),h*(.006+.015*t+(.0032*math.sin(i*2.74+layer*.53) if variant!=2 else 0.0))))
            # Vertically stagger neighboring fans; flat undersides must not coincide.
            stagger=h*(.0058*math.sin(2.25*i+.37*layer)) if variant==0 else 0.0
            b += V((0,0,stagger))
            origin=stem(t)-V((0,0,.03*h-stagger))
            if not coarse:
                branch(buf,origin,origin.lerp(b,.79),.028*(1-t)+.011,.009,5)
            tuft(buf,origin.lerp(b,-.13),b,length*.80,h*(.130-.041*t),rng,6)


def rock(buf, base, size, rng, variant=0, snow=True):
    """Single welded rock; the cap uses the same facets as the rock, not a floating lid."""
    x,y,z=base
    w,d,h=size
    n=9
    phase=rng.uniform(0,TAU)
    angles=[phase + (i+rng.uniform(-.17,.17))*TAU/n for i in range(n)]
    taper=[rng.uniform(.84,1) for _ in angles]
    drop=[rng.uniform(-.06,.08) for _ in angles]
    rings=[]
    for j,(scale,t,dx,dy) in enumerate(((.84,0,0,0),(.99,.18,0,0),(.92,.60,.013,-.022),
                                       (.79,.77,.04,-.044),(.49,.98,.095,-.067),(.18,1,.089,-.071))):
        rings.append([(x+w*.5*(scale*r*math.cos(a)+dx), y+d*.5*(scale*r*math.sin(a)+dy),
                       z+h*(t+(drop[i] if j not in (0,5) else 0)))
                      for i,(a,r) in enumerate(zip(angles,taper))])
    shell(buf,rings,lambda j,i: "snow" if snow and (j>=4 or (j==3 and (i+variant)%4!=0))
          else "snow_shade" if snow and j==3 else "stone_d" if (j+i+variant)%4==0 else "stone")


def massif(buf, base, radius, height, rng, variant=0):
    """An irregular massif, with 4 tapering ridge bands and established snow gullies."""
    x,y,z=base
    n=20
    phase=rng.uniform(0,TAU)
    flatten=rng.uniform(.69,.83)
    angles=[phase+TAU*i/n for i in range(n)]
    ribs=[1+.15*math.cos(3*a+variant)+.11*math.sin(5*a) for a in angles]
    summits=[(.31,-.16,1),(-.24,.14,.84),(-.50,-.12,.68+variant*.21)]
    rings=[]
    rngs=[rng.uniform(-.045,.045) for _ in angles]
    gullies=[i for i in range(n) if ribs[i]<.93]
    for j,f in enumerate((0,.22,.41,.59,.73,.86)):
        ar=(1-f)**.87
        ring=[]
        for i,a in enumerate(angles):
            ridge= max(s[2]-.32*math.hypot(math.cos(a)-s[0],math.sin(a)-s[1]) for s in summits)
            ring.append((x+radius*(math.cos(a)*ar*ribs[i]+.23*f),
                         y+radius*(flatten*math.sin(a)*ar*ribs[i]-.10*f),
                         z+height*(f*(ridge+.22)+rngs[i]*math.sin(math.pi*f)+.12*variant*math.sin(a*2+.2)*math.sin(math.pi*f))))
        rings.append(ring)
    rings.append([(x+radius*(.25+.035*math.cos(a)),y+radius*(-.115+.025*math.sin(a)),
                   z+height*(.97+.03*math.cos(a))) for a in angles])
    shell(buf,rings,lambda j,i: "snow" if j>=5 or (j>=3 and i in gullies)
          else "snow_shade" if j>=2 and i in gullies else "mountain")


def write_bank():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc=bpy.context.scene
    sc.name="Snow Inn Nature / source assets"
    sc.unit_settings.system="METRIC"
    out=Path(sys.argv[sys.argv.index("--")+1]).resolve() if "--" in sys.argv else HERE
    out.mkdir(parents=True,exist_ok=True)
    mats={}
    assets=[]
    def asset(name, f, *args, **kw):
        buf=G.Buf(name)
        f(buf,(0,0,0),*args,**kw)
        ob=buf.build()
        for key in dict.fromkeys(buf.keys):
            if key not in mats:
                m=bpy.data.materials.new("M_SIN_"+key)
                c=tuple(P.lin(s) for s in P.srgb(key))+(1,)
                if key=="needle": c=tuple(P.lin(s) for s in (0.23,0.33,0.35))+(1,)
                m.diffuse_color=c
                bsdf=next(n for n in m.node_tree.nodes if n.type=="BSDF_PRINCIPLED")
                bsdf.inputs["Base Color"].default_value=c
                bsdf.inputs["Roughness"].default_value=.87
                mats[key]=m
            ob.data.materials.append(mats[key])
        ids={m.name[6:]:i for i,m in enumerate(ob.data.materials)}
        for poly,key in zip(ob.data.polygons,buf.keys):
            poly.material_index=ids[key]
        # No image dependency. UV0 is still usable for Unity packing or future textures.
        uv=ob.data.uv_layers["Light"]
        uv.name="BaseUV"
        ob.data.uv_layers.remove(ob.data.uv_layers["Detail"])
        bpy.ops.object.select_all(action="DESELECT")
        ob.select_set(True)
        bpy.context.view_layer.objects.active=ob
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.smart_project(island_margin=.015)
        bpy.ops.object.mode_set(mode="OBJECT")
        bm=bmesh.new()
        bm.from_mesh(ob.data)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        assert all(e.is_manifold for e in bm.edges), name
        assert all(f.calc_area()>1e-7 for f in bm.faces), name
        bm.to_mesh(ob.data)
        bm.free()
        assets.append(ob)
    for name,f,params,seed,variant,kw in [
        ("Pine_Courtyard",pine,(5.6,),181,0,{"clearance":2.4}),
        ("Pine_Windward",pine,(6.6,),892,1,{}),
        ("Pine_Backline",pine,(8.3,),626,2,{"coarse":True}),
        ("Rock_Layered",rock,((2.5,1.54,.91),),477,1,{}),
        ("Rock_Bath_Rim",rock,((1.46,.83,.61),),185,2,{}),
        ("Rock_Talus",rock,((.72,.67,.43),),707,3,{}),
        ("Massif_Ridge",massif,(44,39),82,0,{}),
        ("Massif_Double",massif,(55,47),374,1,{})]:
        if name.startswith("Pine_"):
            asset("SM_SIN_Dense_"+name,f,*params,random.Random(seed),variant,**kw)
    bpy.context.view_layer.update()
    qa={}
    for ob in assets:
        coords=[v.co for v in ob.data.vertices]
        lo=[min(v[i] for v in coords) for i in range(3)]
        hi=[max(v[i] for v in coords) for i in range(3)]
        assert abs(lo[2]) < 1e-5 and tuple(ob.scale)==(1.,1.,1.)
        ob.data.calc_loop_triangles()
        expected=len(ob.data.loop_triangles)
        qa[ob.name]={"bounds_m":[lo,hi],"triangles":expected,"material_slots":len(ob.data.materials)}
        bpy.ops.object.select_all(action="DESELECT")
        ob.select_set(True)
        bpy.context.view_layer.objects.active=ob
        f=out/(ob.name+".fbx")
        bpy.ops.export_scene.fbx(filepath=str(f),use_selection=True,axis_forward="-Z",axis_up="Y",
                                  add_leaf_bones=False,use_triangles=True,object_types={"MESH"},
                                  apply_unit_scale=True,apply_scale_options="FBX_SCALE_UNITS",bake_space_transform=True,bake_anim=False)
        prior=set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=str(f))
        new=set(bpy.data.objects)-prior
        assert len(new)==1
        rt=new.pop()
        bpy.context.view_layer.update()
        assert len(rt.data.materials)==qa[ob.name]["material_slots"]
        rt.data.calc_loop_triangles()
        assert len(rt.data.loop_triangles)==expected
        assert all(abs(a-b)<.01 for a,b in zip(sorted(ob.dimensions),sorted(rt.dimensions))), (ob.name,tuple(rt.dimensions))
        bpy.data.objects.remove(rt,do_unlink=True)
    for ob in assets:
        ob.asset_mark()
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(out/"SnowInn_Nature.blend"))
    (out/"NatureQA.json").write_text(json.dumps(qa,indent=2))
    print("NATURE BANK VERIFIED", {k:x["triangles"] for k,x in qa.items()}, flush=True)


if __name__=="__main__":
    write_bank()
