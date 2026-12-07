"""C6-E2 外景远雪遮挡环（E1 拓扑依据）：保留房间原始几何与碰撞，只放到房间边界之外。"""
import bpy
import math
import random
import json
import sys
from collections import Counter
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from pathlib import Path

P=Path(__file__).resolve().parent
P.mkdir(parents=True,exist_ok=True)
OUT=P/"FBX"
OUT.mkdir(exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
sc=bpy.context.scene
sc.unit_settings.system="METRIC"
sc.unit_settings.scale_length=1
swatches=["B9C9DC","B9C9DC","D5E1EC","D5E1EC","D5E1EC","A5B8CC","A5B8CC","B9C9DC"]
mats=[]
for i,hexv in enumerate(swatches):
    m=bpy.data.materials.new("M_E2_Ridge_"+str(i))
    vals=[int(hexv[j:j+2],16)/255 for j in (0,2,4)]
    rgb=[x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4 for x in vals]
    m.diffuse_color=(*rgb,1)
    m.use_nodes=True
    bs=m.node_tree.nodes.get("Principled BSDF")
    bs.inputs["Base Color"].default_value=(*rgb,1)
    bs.inputs["Roughness"].default_value=.92
    vc=m.node_tree.nodes.new("ShaderNodeVertexColor")
    vc.layer_name="SurfaceTints"
    m.node_tree.links.new(vc.outputs["Color"],bs.inputs["Base Color"])
    mats.append(m)

spec={
 # 半边界 x/z，起坡留白，主要山脊距；DESCENT 的 y 原点在最底层。
 "GATE":(6,6,2.4,15.5,5.15,.2),
 "YARD":(10,10,1.1,19.2,4.9,.8),
 "LEDGE":(3,4,1.2,10.5,4.7,-.4),
 "COURT":(10,10,1.35,18.8,5.45,.5),
 "DESCENT":(3,10,1.8,19.5,7.35,-1.35),
}

def mk(room, data, seed):
    hx,hz,gap,dist,ht,base=data
    n=128
    rng=random.Random(seed)
    # Latitude sampled on five concentric slopes. Distances are staggered so paths around the shell
    # resolve as adjoining banks, not as a wall made from vertical strips.
    angles=[(2*math.pi*i/n) for i in range(n)]
    fs=[]; vs=[]; cols=[]
    for i,a in enumerate(angles):
        dx,dz=math.sin(a),math.cos(a)
        edge=min(hx/abs(dx) if abs(dx)>.0001 else 1e10,
                 hz/abs(dz) if abs(dz)>.0001 else 1e10)
        inner=edge+max(.5,gap-.30)
        peak=dist+1.1*math.sin(3*a+seed)+1.9*math.sin(2*a-.5)+.7*math.sin(11*a)
        peak=max(peak,inner+3.25)
        wav=.85*math.sin(3*a+.5*seed)+.65*math.sin(7*a-1.3)+.35*math.sin(17*a)+rng.uniform(-.15,.15)
        sky=ht+wav
        if room=="GATE":
            # Gate forward vista is already framed by tall flanks; preserve the portal silhouette.
            sky-=1.55*max(0,dz)**8
            # 保留已验收的 GATE 南偏东主脊；E3b 只在完工后裁掉脊背，不重算峰顶。
            bump=math.exp(-((math.degrees(a)-168)/22)**2)
            peak-=2.9*bump
            sky+=.55*bump
        if room=="LEDGE":
            sky+=1.26*max(0,dz)**15
            sky+=1.36*math.exp(-((math.degrees(a)-33)/18)**2)
        if room=="YARD":
            # The inn eaves behind the north wall must remain above the ridge.
            sky-=1.6*max(0,dz)**12
        if room=="DESCENT":
            sky-=3.4*max(0,dz)**8
            # 上层入口回望比四向中心高两米；补南偏东屋檐漏点。
            sky+=1.50*math.exp(-((math.degrees(a)-164)/27)**2)
        for r,h,tw in ((inner,base-.65,0),
                       (inner+(peak-inner)*.34,base+min(1.03,(sky-base)*.17)+.13*math.sin(9*a),.022),
                       (inner+(peak-inner)*.67,base+(sky-base)*.49+.21*math.sin(7*a+seed),-.014),
                       (peak,sky,0),
                       (peak+5.6+1.1*math.cos(4*a),sky*.51+.41*math.sin(9*a),.027),
                       (peak+10.6,base-2,0)):
            b=a+tw
            vs.append((math.sin(b)*r,math.cos(b)*r,h))

    for i,a in enumerate(angles):
        j=(i+1)%n
        # LEDGE 的东向 POND 低窗和门是一条必须保留的真实光路。
        if room=="LEDGE" and 50<=math.degrees(a)+180/n<=130:
            continue
        for k in range(5):
            h1=i*6+k; h2=j*6+k
            if (i+k)%2:
                fs.extend([(h1,h2,h1+1),(h2,h2+1,h1+1)])
            else:
                fs.extend([(h1,h2,h2+1),(h1,h2+1,h1+1)])
            pal=((2,3,4),(2,4,3),(0,3,1,1),(2,4,1,1),(0,6,7))[k]
            c=rng.choice(pal);cols.extend([c,rng.choice(pal) if rng.random()<.54 else c])
    if room=="LEDGE":
        # 西墙不只是屏幕上的缺口：在世界位置上裁掉侵入 POND 的三角，
        # 让 LEDGE 雪坡离真实低窗外墙至少 0.3 米。
        limit=4.65
        newv=[];newf=[];newcols=[];index={}
        def put(p):
            key=tuple(round(v,6) for v in p)
            if key not in index:
                index[key]=len(newv);newv.append(p)
            return index[key]
        for face,k in zip(fs,cols):
            points=[vs[i] for i in face]; kept=[]
            prev=points[-1]
            for curr in points:
                if (prev[0]<=limit)!=(curr[0]<=limit):
                    u=(limit-prev[0])/(curr[0]-prev[0])
                    kept.append((limit,prev[1]+u*(curr[1]-prev[1]),prev[2]+u*(curr[2]-prev[2])))
                if curr[0]<=limit:
                    kept.append(curr)
                prev=curr
            if len(kept)>=3:
                ids=[put(q) for q in kept]
                for i in range(1,len(ids)-1):
                    tri=(ids[0],ids[i],ids[i+1])
                    if len(set(tri))==3:
                        newf.append(tri);newcols.append(k)
        vs,fs,cols=newv,newf,newcols
    name="SM_E2_"+room.title()+"_SnowRidge"
    me=bpy.data.meshes.new(name)
    me.from_pydata(vs,[],fs)
    me.update()
    obj=bpy.data.objects.new(name,me)
    sc.collection.objects.link(obj)
    # Remove vertices in intentionally missing sectors and orient the top faces up.
    import bmesh
    bm=bmesh.new();bm.from_mesh(me)
    bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS')
    bm.to_mesh(me);bm.free()
    me.update()
    for m in mats: me.materials.append(m)
    uv=me.uv_layers.new(name="UVMap")
    vc=me.color_attributes.new(name="SurfaceTints",type="BYTE_COLOR",domain="CORNER")
    assert len(me.polygons)==len(cols)
    for i,p in enumerate(me.polygons):
        p.material_index=cols[i]
        p.use_smooth=True
        for l in p.loop_indices:
            v=me.vertices[me.loops[l].vertex_index].co
            uv.data[l].uv=(v.x*.066,v.y*.066)
            vc.data[l].color=(*mats[cols[i]].diffuse_color[:3],1)
    # Clockwise azimuth / radial topology yields positive z normals on the inner visible slope.
    assert all(p.normal.z>0 for p in me.polygons)
    return obj

# Gate-local Blender X/Y match the Unity room-local X/Z at the ArtParts identity placement.
# BYARD occupies x=2..18, y=-26..-14 in that space. Clip its corridor through the
# back slope with a 0.5 m lateral / north buffer, not through the approved crest.
BAYARD_EXPOSED_BACKSIDE = range(51, 67)  # 143.4–188.4° sectors; only behind the crest.
BAYARD_CUT = ((0, 1.5, 1), (0, 18.5, -1), (1, -13.5, -1), (1, -26.5, 1))


def clip_poly(poly, axis, edge, sense):
    if not poly:
        return []
    clipped = []
    a = poly[-1]
    for b in poly:
        u, v = (a[0][axis] - edge) * sense, (b[0][axis] - edge) * sense
        if (u >= 0) != (v >= 0):
            t = u / (u - v)
            p = a[0].lerp(b[0], t)
            p[axis] = edge
            clipped.append((p, a[1].lerp(b[1], t)))
        if v >= 0:
            clipped.append(b)
        a = b
    return clipped


def clip_gate_back_slope(obj):
    original = obj.data
    before_coords = [v.co.copy() for v in original.vertices]
    before_faces = [tuple(p.vertices) for p in original.polygons]
    before = BVHTree.FromPolygons(before_coords, before_faces, all_triangles=True)
    coords, faces, colors, normals, shared, created = [], [], [], [], {}, []
    original_keys = {tuple(round(v, 5) for v in co) for co in before_coords}

    def id_of(pt):
        key = tuple(round(v, 5) for v in pt)
        if key in shared:
            return shared[key]
        # Blender's float32 interpolation may reach the same edge from either
        # direction with a difference of a few millionths of a metre.
        for i in created:
            if (coords[i] - pt).length_squared < 1e-10:
                shared[key] = i
                return i
        shared[key] = len(coords)
        if key not in original_keys:
            created.append(len(coords))
        coords.append(pt)
        return shared[key]

    def add(poly, material_index):
        for i in range(1, len(poly)-1):
            tri = [poly[0], poly[i], poly[i+1]]
            if (tri[1][0]-tri[0][0]).cross(tri[2][0]-tri[0][0]).length_squared < 1e-14:
                continue
            ids = tuple(id_of(pt) for pt, _ in tri)
            if len(set(ids)) != 3:
                continue
            faces.append(ids)
            colors.append(material_index)
            normals.extend(n.normalized() for _, n in tri)

    skirt_faces = {
        p.index for p in original.polygons
        if p.index // 10 in BAYARD_EXPOSED_BACKSIDE and p.index % 10 >= 6
    }
    skirt_edges = count_edges([before_faces[i] for i in sorted(skirt_faces)])
    skirt_lines = [(before_coords[a], before_coords[b])
                   for (a,b), n in skirt_edges.items() if n == 1]
    for p in original.polygons:
        if p.index in skirt_faces:
            continue
        poly = [(original.vertices[original.loops[l].vertex_index].co.copy(),
                 original.corner_normals[l].vector.copy()) for l in p.loop_indices]
        region = poly
        for bound in BAYARD_CUT:
            region = clip_poly(region, *bound)
        if not region:
            add(poly, p.material_index)
            continue
        region = poly
        for axis, edge, sense in BAYARD_CUT:
            add(clip_poly(region, axis, edge, -sense), p.material_index)
            region = clip_poly(region, axis, edge, sense)
            if not region:
                break

    # Split surviving neighbouring faces along the cut's new edge points.
    # This avoids T-junctions without moving the original surface or its silhouette.
    edge_count = count_edges(faces)
    split_candidates = set(i for edge, n in edge_count.items() if n == 1 for i in edge)
    final_faces, final_colors, final_normals = [], [], []

    def stitch(ids, ns, color):
        for i in range(3):
            a, b, c = ids[i], ids[(i+1)%3], ids[(i+2)%3]
            pa, pb = coords[a], coords[b]
            v = pb-pa
            for j in sorted(split_candidates):
                if j in ids:
                    continue
                q = coords[j]-pa
                t = q.dot(v)/v.length_squared
                if 1e-5 < t < 1-1e-5 and (q - t*v).length_squared < 4e-11:
                    nm = ns[i].lerp(ns[(i+1)%3], t).normalized()
                    stitch((a, j, c), (ns[i], nm, ns[(i+2)%3]), color)
                    stitch((j, b, c), (nm, ns[(i+1)%3], ns[(i+2)%3]), color)
                    return
        final_faces.append(ids)
        final_colors.append(color)
        final_normals.extend(ns)

    for i, ids in enumerate(faces):
        stitch(ids, normals[3*i:3*i+3], colors[i])
    faces, colors, normals = final_faces, final_colors, final_normals
    topology = validate_boundary(coords, faces, before_coords, before_faces, skirt_lines)

    me = bpy.data.meshes.new("GateRidge_E3b")
    me.from_pydata(coords, [], faces)
    me.update()
    for m in mats:
        me.materials.append(m)
    uv = me.uv_layers.new(name="UVMap")
    vc = me.color_attributes.new(name="SurfaceTints", type="BYTE_COLOR", domain="CORNER")
    for p, material_index in zip(me.polygons, colors):
        p.material_index = material_index
        p.use_smooth = True
        for l in p.loop_indices:
            v = me.vertices[me.loops[l].vertex_index].co
            uv.data[l].uv = (v.x*.066, v.y*.066)
            vc.data[l].color = (*mats[p.material_index].diffuse_color[:3],1)
    # Keep the exact original shading on surviving, uncut triangles.
    me.normals_split_custom_set(normals)
    obj.data = me
    bpy.data.meshes.remove(original)
    assert all(p.normal.z > 0 for p in me.polygons)
    assert not any(
        len(poly) > 2 and abs(sum(
            poly[i-1][0].x*poly[i][0].y - poly[i][0].x*poly[i-1][0].y
            for i in range(len(poly))
        )) > 1e-7
        for p in me.polygons
        for poly in [clip_to_byard_core([(me.vertices[i].co, Vector()) for i in p.vertices])]
    ), "Gate ridge still projects into BYARD"
    after = BVHTree.FromPolygons(coords, faces, all_triangles=True)
    gate_camera_proof(before, after, len(before_faces), len(faces), topology)


def count_edges(faces):
    return Counter(tuple(sorted((f[i-1],f[i]))) for f in faces for i in range(3))


def validate_boundary(coords, faces, before_coords, before_faces, skirt_lines):
    old = count_edges(before_faces)
    old_lines = [(before_coords[a], before_coords[b]) for (a,b), n in old.items() if n == 1]
    original, new, skirt = 0, 0, 0

    def on_line(pt, a, b):
        ab = b-a
        t = (pt-a).dot(ab)/ab.length_squared
        return -1e-5 <= t <= 1+1e-5 and (pt-a-t*ab).length_squared < 1e-10

    for (a,b), n in count_edges(faces).items():
        assert n <= 2, "Ridge has a nonmanifold edge"
        if n == 2:
            continue
        pa, pb = coords[a], coords[b]
        if any(on_line(pa,c,d) and on_line(pb,c,d) for c,d in old_lines):
            original += 1
            continue
        if any(on_line(pa,c,d) and on_line(pb,c,d) for c,d in skirt_lines):
            skirt += 1
            continue
        assert any(abs(pa[axis]-edge)<1e-5 and abs(pb[axis]-edge)<1e-5
                   for axis, edge, _ in BAYARD_CUT), f"Unexpected opening: {pa}, {pb}"
        assert all((pa[axis]-edge)*sense >= -1e-5 and (pb[axis]-edge)*sense >= -1e-5
                   for axis, edge, sense in BAYARD_CUT), f"Opening extends outside cut: {pa}, {pb}"
        new += 1
    return {"originalProfileBoundaryEdges": original, "behindByardCutEdges":new, "aboveByardEaveEdges":skirt,
            "unexpectedBoundaryEdges":0, "nonManifoldJunctionEdges":0}


def clip_to_byard_core(poly):
    for bound in ((0, 1.51, 1), (0, 18.49, -1), (1, -13.51, -1), (1, -26.49, 1)):
        poly = clip_poly(poly, *bound)
    return poly


def gate_camera_proof(before, after, before_n, after_n, topology):
    # Conservative geometry-only check with an 80° vertical FOV. No foreground props
    # are counted as occluders, so a changed first intersection would still be flagged.
    shot_data = json.loads((P.parents[2]/"ArtShots/c6_e2.json").read_text())
    accepted = ("ext_gate_1", "e1_gate_n", "e1_gate_e", "e1_gate_s", "e1_gate_w")
    result = {"trianglesBefore": before_n, "trianglesAfter": after_n,
              "cutBlenderXY": [1.5, 18.5, -26.5, -13.5], "topology":topology, "cameras": {}}
    width, height = 640, 360
    dy = math.tan(math.radians(40))
    dx = (width/height)*dy
    for s in shot_data["shots"]:
        if s["name"] not in accepted:
            continue
        yaw, pitch = map(math.radians, (s["yaw"], s["pitch"]))
        origin = Vector((s["eye"]["x"], s["eye"]["z"], s["eye"]["y"]))
        forward = Vector((math.sin(yaw)*math.cos(pitch), math.cos(yaw)*math.cos(pitch), math.sin(pitch)))
        right = Vector((math.cos(yaw), -math.sin(yaw), 0))
        up = right.cross(forward)
        changed = 0
        for y in range(height):
            v = (2*(y+.5)/height-1)*dy
            for x in range(width):
                u = (2*(x+.5)/width-1)*dx
                direction = (forward+right*u+up*v).normalized()
                a = before.ray_cast(origin, direction)[3]
                b = after.ray_cast(origin, direction)[3]
                changed += (a is None) != (b is None) or (a is not None and abs(a-b) > .0001)
        result["cameras"][s["name"]] = {"testedRays":width*height,"alteredFirstHits":changed}
    (P/"GateBackSlope_E3b.json").write_text(json.dumps(result,indent=2)+"\n")
    print("E3b camera ray QA:", result, flush=True)
    assert len(result["cameras"]) == len(accepted)
    assert all(not a["alteredFirstHits"] for a in result["cameras"].values())

objects=[]
for i,(room,data) in enumerate(spec.items()):
    if room not in {"GATE","LEDGE"}: continue
    ob=mk(room,data,113+i*11)
    objects.append(ob)
    if room == "GATE":
        clip_gate_back_slope(ob)
    elif "--gate-only" in sys.argv:
        continue  # E3b leaves the existing LEDGE FBX byte-for-byte unchanged.
    bpy.ops.object.select_all(action="DESELECT");ob.select_set(True)
    bpy.context.view_layer.objects.active=ob
    bpy.ops.export_scene.fbx(filepath=str(OUT/(ob.name+".fbx")),use_selection=True,object_types={"MESH"},use_triangles=True,
        apply_scale_options="FBX_SCALE_UNITS",axis_forward="-Z",axis_up="Y",bake_space_transform=True,
        mesh_smooth_type="FACE",use_mesh_modifiers=True,bake_anim=False,add_leaf_bones=False,path_mode="STRIP")
    print(ob.name,len(ob.data.polygons),flush=True)
for i,o in enumerate(objects):
    o.location.x=i*65
bpy.ops.wm.save_as_mainfile(filepath=str(P/"C6E2_SnowRidges.blend"))
