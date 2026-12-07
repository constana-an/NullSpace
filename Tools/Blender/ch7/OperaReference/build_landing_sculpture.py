"""Build the stone figure master, a UV-mapped game mesh and its Cycles bakes."""

import math
import sys
from pathlib import Path

import bmesh
import bpy
import numpy as np
from mathutils import Vector, noise


OUT = Path(sys.argv[sys.argv.index("--") + 1]).resolve()
TEXTURES = OUT / "Textures"
TEXTURES.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
scene.unit_settings.system = "METRIC"
scene.render.engine = "CYCLES"
scene.cycles.samples = 24
scene.render.threads_mode = "FIXED"
scene.render.threads = 6
scene.view_settings.view_transform = "AgX"


def collection(name):
    result = bpy.data.collections.new(name)
    scene.collection.children.link(result)
    return result


source = collection("Sculpture Form")
high_group = collection("Sculpture High")
game_group = collection("Sculpture Game")
studio = collection("Sculpture Review")


def mesh(name, group, bm):
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    data = bpy.data.meshes.new(name)
    bm.to_mesh(data)
    data.validate()
    data.update()
    obj = bpy.data.objects.new(name, data)
    group.objects.link(obj)
    return obj


def rings_mesh(rings):
    bm = bmesh.new()
    rows = [[bm.verts.new(co) for co in row] for row in rings]
    for a,b in zip(rows,rows[1:]):
        for i in range(len(a)):
            j = (i+1) % len(a)
            bm.faces.new((a[i],a[j],b[j],b[i])).smooth = True
    bm.faces.new(rows[0][::-1])
    bm.faces.new(rows[-1])
    return bm


def loft(name, rings):
    bm = rings_mesh(rings)
    obj = mesh(name, source, bm)
    bm.free()
    return obj


def fractions(count):
    return (i / (count-1) for i in range(count))


def catmull(p0,p1,p2,p3,t):
    return p1+.5*t*((p2-p0)+t*((2*p0-5*p1+4*p2-p3)+t*(3*p1-3*p2+p3-p0)))


def profile_at(profile, z):
    j = min(max(np.searchsorted(profile[:,0],z,side="right")-1,0),len(profile)-2)
    p0 = profile[max(j-1,0)]
    p1,p2 = profile[j:j+2]
    p3 = profile[min(j+2,len(profile)-1)]
    return catmull(p0[1:],p1[1:],p2[1:],p3[1:],(z-p1[0])/(p2[0]-p1[0]))


def bell(x,z,cx,cz,width,height):
    return math.exp(-((x-cx)/width)**2-((z-cz)/height)**2)


def head():
    # Cross-sections establish the forehead, cheekbones, jaw and the turn toward the landing.
    sections = np.array([
        (1.113,.021,-.009,.037,.039,.042), (1.144,.023,-.010,.039,.044,.048),
        (1.167,.023,-.007,.041,.057,.055), (1.185,.024,-.004,.049,.064,.063),
        (1.213,.026,.001,.058,.069,.069), (1.240,.026,.007,.066,.065,.074),
        (1.265,.025,.010,.069,.067,.080), (1.291,.024,.011,.069,.069,.082),
        (1.318,.022,.016,.065,.064,.079), (1.345,.020,.021,.055,.052,.067),
        (1.365,.014,.025,.039,.039,.054), (1.376,.011,.028,.018,.020,.026),
        (1.381,.009,.028,.005,.009,.010),
    ])
    rings = []
    yaw = -.21
    for t in fractions(143):
        z = 1.113+(1.381-1.113)*t
        cx,cy,width,front,back = profile_at(sections,z)
        row = []
        for i in range(160):
            a = i*math.tau/160-math.pi
            cosine = math.cos(a)
            x = math.sin(a)*width
            f = max(0,cosine)**2
            y = -cosine*(front if cosine>0 else back)
            # Bridge and alae, cut at the nostrils instead of a round peg.
            tip_x = -.002+.025*(z-1.23)
            relief = .023*bell(x,z,tip_x,1.228,.0115,.013)
            relief += .014*bell(x,z,tip_x,1.246,.009,.029)
            relief += .0045*bell(x,z,tip_x,1.218,.020,.009)
            relief += .0058*bell(x,z,0,1.184,.036,.009)
            relief -= .0032*bell(x,z,0,1.192,.023,.004)
            lip_height = 1.202 + .0025*math.exp(-((abs(x)-.008)/.004)**2)
            relief += .0046*bell(x,z,0,lip_height,.024,.004)
            relief += .0048*bell(x,z,0,1.197,.022,.0035)
            relief -= .0041*bell(x,z,0,1.200,.022,.00115)
            for side in (-1,1):
                sx = x*side
                relief += .0072*bell(sx,z,.013,1.221,.008,.006)
                relief -= .0049*bell(sx,z,.011,1.218,.0038,.0025)
                eye = (sx-.027)/.018
                eye_track = 1.247+.002*eye
                pupil = math.sqrt(max(0,1-eye**2))
                eye_window = math.exp(-abs(eye)**5)
                relief -= .010*bell(sx,z,.028,1.249,.020,.013)
                relief += .0075*bell(sx,z,.028,1.246,.014,.006)
                relief += .0046*eye_window*math.exp(-((z-eye_track-.0047*pupil)/.0018)**2)
                relief += .0029*eye_window*math.exp(-((z-eye_track+.0033*pupil)/.00185)**2)
                relief -= .0022*eye_window*math.exp(-((z-eye_track-.008*pupil)/.002)**2)
                relief += .0068*bell(sx,z,.027,1.265,.023,.0075)
                relief += .0090*bell(sx,z,.048,1.232,.023,.014)
                relief -= .0032*bell(sx,z,.041,1.210,.012,.014)
                relief -= .002*bell(sx,z,.024,1.201,.005,.003)
            y -= relief*f
            x2 = x*math.cos(yaw)-y*math.sin(yaw)
            y2 = x*math.sin(yaw)+y*math.cos(yaw)
            row.append((cx+x2,cy+y2,z+.032*x))
        rings.append(row)
    loft("Head and jaw",rings)


def sectioned_sweep(name, sections, rings=8, sides=24, guide=(0,-1,0), crease=None):
    controls = [np.array((*p, width, depth),float) for p,width,depth in sections]
    samples = []
    for i in range(len(controls)-1):
        prev = controls[max(i-1,0)]
        curr,nxt = controls[i:i+2]
        following = controls[min(i+2,len(controls)-1)]
        samples += [catmull(prev,curr,nxt,following,j/rings) for j in range(rings)]
    samples.append(controls[-1])
    rows = []
    for i,p in enumerate(samples):
        t = i/(len(samples)-1)
        center = Vector(p[:3])
        direction = Vector(samples[min(i+1,len(samples)-1)][:3])-Vector(samples[max(0,i-1)][:3])
        side = direction.normalized().cross(Vector(guide)).normalized()
        if side.length < .1:
            side = direction.normalized().cross(Vector((1,0,0))).normalized()
        other = direction.normalized().cross(side).normalized()
        row = []
        for j in range(sides):
            a = j*math.tau/sides
            scale = 1 if crease is None else 1+crease(t,a)
            row.append(center+(side*(p[3]*math.cos(a))+other*(p[4]*math.sin(a)))*scale)
        rows.append(row)
    return loft(name,rows)


def hair():
    rings = []
    for s in fractions(76):
        row = []
        for i in range(132):
            a = (i/132-.5)*math.tau
            c = math.cos(a)
            # Broad sweep breaks to the left of the temple, with thinner cuts within each lock.
            edge = 1.255+.059*max(0,c)+.010*math.cos(2*a-.68)*max(0,c)
            edge += .0027*math.sin(13*a+.4)+.0021*math.cos(7*a-.2)
            z = edge+(1.386-edge)*s
            flow = a+.38*s+.17*math.sin(a*2+3*s)
            lock = (.0032*math.cos(10*flow)+.0018*math.cos(21*flow+1.3*s)
                    +.0008*math.cos(36*flow+3*s))
            envelope = math.sin((.10+.89*s)*math.pi)**.7
            width = (.070+.005*max(0,c))*math.sqrt(max(.001,1-s**3))+(lock+.004)*envelope
            y = .013-(width+.010*math.sin(s*math.pi))*c
            row.append((.019+width*math.sin(a)-.013*s,y+.026*s,z))
        rings.append(row)
    loft("Swept locks",rings)
    for side in (-1,1):
        x = .024+side*.059
        sectioned_sweep("Ear helix",[
            ((x,.007,1.221),.007,.006),
            ((x+side*.009,.009,1.240),.009,.008),
            ((x+side*.006,.009,1.257),.008,.008),
            ((x,.010,1.261),.004,.006)],guide=(0,-1,0),sides=20)


def robe():
    profile = np.array([
        (.006,-.032,.002,.171,.107,.126,.012),(.024,-.037,-.005,.187,.119,.132,.021),
        (.072,-.042,.002,.183,.112,.126,.023),(.159,-.039,.013,.160,.100,.108,.026),
        (.347,-.030,.014,.149,.094,.101,.022),(.522,-.014,.010,.146,.081,.097,.017),
        (.648,.009,.002,.123,.082,.097,.020),(.732,.017,.000,.116,.089,.097,.014),
        (.813,.027,.005,.126,.088,.091,.018),(.942,.029,.008,.150,.087,.086,.013),
        (1.012,.024,.007,.166,.078,.077,.011),(1.061,.018,.004,.155,.063,.064,.008),
        (1.089,.018,.001,.105,.047,.053,.007),(1.113,.020,.002,.053,.046,.045,.004),
        (1.153,.022,-.003,.035,.033,.037,.001),(1.176,.022,-.003,.030,.031,.037,.001),
    ])
    rows = []
    for j in fractions(156):
        z = .006+1.170*j
        cx,cy,width,front,back,depth = profile_at(profile,z)
        row = []
        for i in range(144):
            a = i*math.tau/144-math.pi
            cos_a = math.cos(a)
            # Long folds split below the hip; a diagonal pull crosses the upper drape.
            flow = a+.32*math.sin(j*math.pi)+.16*j
            folds = depth*(.48*math.cos(6*flow+.40)+.30*math.sin(9*flow)+.20*math.cos(13*flow-.2))
            folds += .0045*math.cos(14*flow + 4*j)*math.exp(-((z-.21)/.17)**2)
            tie = .747 + .22*math.sin(a) - .042*math.sin(2*a)
            folds += max(0,cos_a)*.012*math.cos((z-tie)*81)*math.exp(-((z-tie)/.13)**2)
            x = cx+(width+folds)*math.sin(a)
            y = cy-(front+folds if cos_a>0 else back+folds)*cos_a
            hem = .008*(.5+.5*math.sin(5*a))*math.exp(-z*32)
            row.append((x,y,z+hem+.021*x*min(1,z)))
        rows.append(row)
    loft("Continuous robe and neck",rows)
    # The raised cloth edge sweeps from the shoulder into the belt and under the arm.
    sectioned_sweep("Sash edge",[
        ((-.107,-.044,1.046),.024,.015),
        ((-.069,-.080,.997),.026,.014),
        ((-.014,-.094,.923),.025,.013),
        ((.048,-.092,.843),.026,.013),
        ((.102,-.065,.756),.024,.013),
        ((.122,-.047,.698),.018,.012),
    ],sides=22,crease=lambda t,a: .06*math.sin(9*t+3*a)+.055*math.sin(8*a+9*t))


def arms():
    for name,points in (
        ("Left sleeve",[
            ((-.094,-.002,1.032),.050,.052),((-.147,-.011,1.026),.055,.058),
            ((-.183,-.026,.970),.050,.051),((-.200,-.044,.916),.043,.043),
            ((-.206,-.059,.875),.040,.038)]),
        ("Right sleeve",[
            ((.130,.001,1.033),.044,.047),((.173,-.006,1.019),.054,.057),
            ((.195,-.010,.970),.047,.049),((.207,-.022,.918),.040,.045),
            ((.212,-.038,.871),.036,.040)]),
    ):
        sectioned_sweep(name,points,crease=lambda t,a: .08*math.cos(5*a+4*t)+.045*math.sin(8*a-8*t))
    for name,points in (
        ("Left forearm and palm",[
            ((-.202,-.051,.903),.031,.031),((-.208,-.071,.855),.032,.030),
            ((-.191,-.101,.819),.027,.026),((-.154,-.133,.781),.024,.025),
            ((-.108,-.154,.762),.021,.019),((-.070,-.166,.768),.021,.017),
            ((-.044,-.163,.778),.025,.017),((-.026,-.159,.782),.018,.013)]),
        ("Right forearm and palm",[
            ((.211,-.034,.905),.031,.032),((.217,-.061,.853),.032,.028),
            ((.201,-.101,.829),.027,.024),((.169,-.134,.826),.022,.020),
            ((.138,-.151,.846),.019,.017),((.115,-.166,.864),.024,.017),
            ((.100,-.162,.860),.019,.013)]),
    ):
        sectioned_sweep(name,points)
    for hand_x,hand_z,direction in ((-.048,.775,1),(.116,.861,-1)):
        for i,extra in enumerate((.000,.009,.006,-.002)):
            x = hand_x + direction*(i-1.5)*.011
            z = hand_z+direction*(x-hand_x)*.31
            sectioned_sweep("Bent finger",[
                ((x,-.155,z+.005),.0068,.0065),
                ((x+direction*.002,-.172,z+.007),.0062,.0059),
                ((x+direction*.004,-.181,z-extra-.001),.0058,.0056),
                ((x+direction*.005,-.178,z-extra-.012),.0052,.0048),
                ((x+direction*.004,-.167,z-extra-.016),.0035,.0040),
            ],rings=5,sides=16,guide=(1,0,0))
        x = hand_x-direction*.027
        sectioned_sweep("Thumb",[
            ((x,-.156,hand_z+.012),.009,.010),
            ((x+direction*.008,-.178,hand_z+.018),.008,.008),
            ((x+direction*.025,-.181,hand_z+.022),.006,.006),
            ((x+direction*.029,-.174,hand_z+.021),.0045,.005),
        ],rings=6,sides=18)
    sectioned_sweep("Carved scroll",[
        ((-.106,-.153,.742),.021,.020),((-.094,-.155,.746),.024,.024),
        ((-.081,-.154,.754),.021,.021),((.004,-.154,.798),.019,.019),
        ((.101,-.150,.848),.022,.021),((.145,-.141,.871),.025,.024),
        ((.153,-.139,.875),.023,.023),
    ],sides=36)


def select(active, *others):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in (active,*others):
        obj.select_set(True)
    bpy.context.view_layer.objects.active = active


def apply(obj, modifier):
    select(obj)
    result = bpy.ops.object.modifier_apply(modifier=modifier.name)
    if result != {"FINISHED"}:
        raise RuntimeError(f"Could not apply {modifier.name}: {result}")


def combine():
    head()
    hair()
    robe()
    arms()
    bm = bmesh.new()
    for o in source.objects:
        bm.from_mesh(o.data)
    high = mesh("C7_LandingSculpture_High",high_group,bm)
    bm.free()
    select(high)
    high.data.remesh_voxel_size = .00185
    if bpy.ops.object.voxel_remesh() != {"FINISHED"}:
        raise RuntimeError("Voxel remesh failed")
    smooth = high.modifiers.new("Soften stone transitions","SMOOTH")
    smooth.factor = .78
    smooth.iterations = 3
    apply(high,smooth)
    bm = bmesh.new()
    bm.from_mesh(high.data)
    # Remove isolated chips from the remesh before exporting or projecting.
    visited = set()
    components = []
    for vertex in bm.verts:
        if vertex in visited:
            continue
        stack = [vertex]
        island = []
        visited.add(vertex)
        while stack:
            v = stack.pop()
            island.append(v)
            for e in v.link_edges:
                neighbour = e.other_vert(v)
                if neighbour not in visited:
                    visited.add(neighbour)
                    stack.append(neighbour)
        components.append(island)
    components.sort(key=len,reverse=True)
    print("STONE_COMPONENTS", [len(c) for c in components[:20]],flush=True)
    bmesh.ops.delete(bm,geom=[v for c in components[1:] for v in c],context="VERTS")
    for v in bm.verts:
        p = v.co
        worn = .00023*noise.noise_vector(p*184)[0]+.00011*noise.noise_vector(p*481)[1]
        v.co += v.normal*worn
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    for face in bm.faces:
        face.smooth = True
    bm.to_mesh(high.data)
    bm.free()
    high.data.update()
    return high


def game_mesh(high):
    low = high.copy()
    low.data = high.data.copy()
    low.name = "C7_LandingSculpture_Game"
    low.data.name = low.name
    game_group.objects.link(low)
    high.data.calc_loop_triangles()
    decimate = low.modifiers.new("Gameplay silhouette","DECIMATE")
    decimate.ratio = min(1,18000/len(high.data.loop_triangles))
    decimate.use_collapse_triangulate = True
    apply(low,decimate)
    select(low)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.dissolve_degenerate(threshold=.000025)
    bpy.ops.mesh.quads_convert_to_tris(quad_method="FIXED",ngon_method="CLIP")
    bpy.ops.uv.smart_project(angle_limit=math.radians(76),island_margin=.009,
                             area_weight=.2,correct_aspect=True,scale_to_bounds=True)
    bpy.ops.object.mode_set(mode="OBJECT")
    low.data.uv_layers.active.name = "UVMap"
    low.data.calc_loop_triangles()
    print("STONE_MESH",len(high.data.loop_triangles),len(low.data.loop_triangles),
          "dimensions", list(low.dimensions),flush=True)
    return low


def stone_material(mat):
    mat.diffuse_color = (.53,.49,.41,1)
    tree = mat.node_tree
    surface = next(n for n in tree.nodes if n.type=="BSDF_PRINCIPLED")
    surface.inputs["Roughness"].default_value = .62
    position = tree.nodes.new("ShaderNodeTexCoord").outputs["Object"]
    variation = tree.nodes.new("ShaderNodeTexNoise")
    variation.inputs["Scale"].default_value = 19
    variation.inputs["Detail"].default_value = 3
    tree.links.new(position,variation.inputs["Vector"])
    tone = tree.nodes.new("ShaderNodeValToRGB")
    tone.color_ramp.elements[0].position = .19
    tone.color_ramp.elements[0].color = (.54,.506,.434,1)
    tone.color_ramp.elements[1].position = .83
    tone.color_ramp.elements[1].color = (.66,.625,.544,1)
    tree.links.new(variation.outputs["Fac"],tone.inputs["Fac"])
    tree.links.new(tone.outputs["Color"],surface.inputs["Base Color"])
    output = next(n for n in tree.nodes if n.type=="OUTPUT_MATERIAL")
    return mat,output,surface,tone


def image(name,color_space="Non-Color"):
    img = bpy.data.images.new("T_Opera_LandingSculpture"+name,1536,1536,alpha=True)
    img.colorspace_settings.name = color_space
    img.alpha_mode = "CHANNEL_PACKED"
    img.filepath_raw = str(TEXTURES/(img.name+".png"))
    img.file_format = "PNG"
    return img


def bake(low, high, material, img, kind):
    tree = material.node_tree
    node = tree.nodes.new("ShaderNodeTexImage")
    node.image = img
    tree.nodes.active = node
    select(low, *((high,) if high else ()))
    print("STONE_BAKE_START",kind,img.name,flush=True)
    result = bpy.ops.object.bake(type=kind,use_selected_to_active=high is not None,
        margin=13,cage_extrusion=.011,max_ray_distance=.027,normal_space="TANGENT",
        margin_type="EXTEND")
    if result != {"FINISHED"}:
        raise RuntimeError(f"{kind} bake: {result}")
    tree.nodes.remove(node)
    img.update()


def save_image(img):
    img.save()
    if Path(img.filepath_raw).stat().st_size < 2000:
        raise RuntimeError(f"Empty texture: {img.filepath_raw}")
    img.pack()


def limit_projected_normals(pixels):
    # Deep, thin folds can project to a facing-away surface. Taper those samples
    # toward the game mesh normal and let the geometric crease carry the shadow.
    z = pixels[:,2]*2-1
    blend = np.clip((z-.42)/.42,0,1)
    blend = blend**2*(3-2*blend)
    tangent = (pixels[:,:2]*2-1)*blend[:,None]
    magnitude = np.linalg.norm(tangent,axis=1)
    tangent *= np.minimum(1,.44/np.maximum(magnitude,.0001))[:,None]
    pixels[:,:2] = .5+.5*tangent
    pixels[:,2] = .5+.5*np.sqrt(1-np.sum(tangent*tangent,axis=1))


def baked_material(high,low):
    high_mat = bpy.data.materials.new("Limestone sculpt master")
    stone_material(high_mat)
    high.data.materials.append(high_mat)
    low_mat = bpy.data.materials.new("M_C7R_LandingSculpture")
    low.data.materials.append(low_mat)
    normal = image("_N")
    bake(low,high,low_mat,normal,"NORMAL")

    # Project the sculpture relief. Bake colour and occlusion directly into the game
    # atlas so ray misses at the deep folds cannot produce black colour texels.
    _,output,bsdf,tone = stone_material(low_mat)
    tree = low_mat.node_tree
    ao_node = tree.nodes.new("ShaderNodeAmbientOcclusion")
    ao_node.only_local = True
    ao_node.inputs["Distance"].default_value = .035
    emit = tree.nodes.new("ShaderNodeEmission")
    tree.links.new(emit.outputs[0],output.inputs["Surface"])
    high_group.hide_render = True
    ao = image("_AO")
    tree.links.new(ao_node.outputs["Color"],emit.inputs["Color"])
    bake(low,None,low_mat,ao,"EMIT")
    base = image("","sRGB")
    tree.links.new(tone.outputs["Color"],emit.inputs["Color"])
    bake(low,None,low_mat,base,"EMIT")
    save_image(base)
    tree.links.new(bsdf.outputs[0],output.inputs["Surface"])
    tree.nodes.remove(emit)
    tree.nodes.remove(ao_node)

    def texture_pixels(texture):
        pixels = np.empty(len(texture.pixels),dtype=np.float32)
        texture.pixels.foreach_get(pixels)
        return pixels.reshape(-1,4)

    coverage = texture_pixels(base)[:,0]>.02
    assert coverage.mean() > .25, "Sculpture UV atlas contains too few baked pixels"
    normals = texture_pixels(normal)
    missing = coverage & (normals[:,:3].max(axis=1)<.1)
    normals[missing,:3] = (.5,.5,1)
    limit_projected_normals(normals)
    normal.pixels.foreach_set(normals.ravel())
    save_image(normal)
    occlusion = texture_pixels(ao)[:,0]
    print("STONE_BAKE_COVERAGE",round(float(coverage.mean()),3),
          "normal fallback",int(missing.sum()),"ao",round(float(occlusion[coverage].mean()),3),flush=True)
    mask = image("_Mask")
    packed = np.zeros_like(normals)
    packed[:,1] = np.where(coverage,.79+.21*occlusion,1)
    packed[:,3] = np.where(coverage,.34+.13*occlusion,.47)
    mask.pixels.foreach_set(packed.ravel())
    save_image(mask)
    bpy.data.images.remove(ao)

    low_tree = low_mat.node_tree
    low_surface = next(n for n in low_tree.nodes if n.type=="BSDF_PRINCIPLED")
    low_surface.inputs["Roughness"].default_value = .57
    for img, location in ((base,(-580,250)),(normal,(-580,-15)),(mask,(-580,-320))):
        tex = low_tree.nodes.new("ShaderNodeTexImage")
        tex.image = img
        tex.location = location
        if img==base:
            low_tree.links.new(tex.outputs["Color"],low_surface.inputs["Base Color"])
        elif img==normal:
            bump = low_tree.nodes.new("ShaderNodeNormalMap")
            bump.inputs["Strength"].default_value = .82
            low_tree.links.new(tex.outputs["Color"],bump.inputs["Color"])
            low_tree.links.new(bump.outputs["Normal"],low_surface.inputs["Normal"])
        else:
            rough = low_tree.nodes.new("ShaderNodeMath")
            rough.operation = "SUBTRACT"
            rough.inputs[0].default_value = 1
            low_tree.links.new(tex.outputs["Alpha"],rough.inputs[1])
            low_tree.links.new(rough.outputs[0],low_surface.inputs["Roughness"])


def aim(obj,target):
    obj.rotation_euler = (Vector(target)-obj.location).to_track_quat("-Z","Y").to_euler()


def review_setup():
    camera_data = bpy.data.cameras.new("Sculpture review")
    camera_data.sensor_fit = "VERTICAL"
    camera_data.sensor_height = 28
    camera_data.lens = 55
    camera = bpy.data.objects.new(camera_data.name,camera_data)
    studio.objects.link(camera)
    camera.location = (.62,-2.82,1.52)
    aim(camera,(.02,-.015,.71))
    scene.camera = camera
    for name,position,power,size in (
        ("Raking key",(-1.70,-2.15,2.40),420,.88),
        ("Soft fill",(1.95,-.63,1.83),110,1.35),
        ("Stone rim",(-.84,.98,2.05),140,.70),
    ):
        data = bpy.data.lights.new(name,"AREA")
        data.energy = power
        data.shape = "DISK"
        data.size = size
        lamp = bpy.data.objects.new(name,data)
        studio.objects.link(lamp)
        lamp.location = position
        aim(lamp,(.0,0,.8))
    world = bpy.data.worlds.new("Neutral studio")
    scene.world = world
    background = next(n for n in world.node_tree.nodes if n.type=="BACKGROUND")
    background.inputs["Color"].default_value = (.18,.18,.18,1)
    background.inputs["Strength"].default_value = .36
    scene.render.resolution_x = 1050
    scene.render.resolution_y = 850
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"


def finish_source(low):
    source.hide_render = True
    source.hide_viewport = True
    high_group.hide_render = True
    high_group.hide_viewport = True
    bpy.context.view_layer.update()
    select(low)
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/"C7_LandingSculpture.blend"),compress=True)


high = combine()
source.hide_render = True
source.hide_viewport = True
bpy.context.view_layer.update()
low = game_mesh(high)
baked_material(high,low)
review_setup()
finish_source(low)
