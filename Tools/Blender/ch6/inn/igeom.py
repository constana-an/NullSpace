"""Geometry + bake helpers for the SnowInn_v1 compilers (rooms and exterior).

Coordinates: Blender x = Unity x (East), Blender y = Unity z (North), Blender z = Unity y (up). Room-local for rooms
(origin = floor top centre), level space for the exterior.

A Buf collects flat-shaded polygons with a palette key (ipal). build() makes one object with
  "Col"   corner colour: sRGB albedo + alpha = emission / EMIT_MAX
  "Light" UV: per-face planar projection in metres x a density weight, signed-axis offsets so faces facing different
          ways never merge into one island; pack() packs every object's islands into one atlas.
bake() renders DIFFUSE (direct + indirect, no colour) into a float image = the light a white surface receives.
"""
import math
import random

import bmesh
import bpy
from mathutils import Matrix, Vector

import ipal as P

V = Vector


class Buf:
    def __init__(self, name, weight=1.0):
        self.name = name
        self.weight = weight
        self.verts, self.faces, self.keys, self.weights = [], [], [], []
        self._index = {}

    def _v(self, p):
        k = (round(p[0], 4), round(p[1], 4), round(p[2], 4))
        i = self._index.get(k)
        if i is None:
            i = len(self.verts)
            self.verts.append(V(p))
            self._index[k] = i
        return i

    def poly(self, pts, key, normal=None, weight=None):
        pts = [V(p) for p in pts]
        n = V((0, 0, 0))
        for k in range(1, len(pts) - 1):
            n += (pts[k] - pts[0]).cross(pts[k + 1] - pts[0])
        if n.length < 1e-10:
            return
        if normal is not None and n.dot(V(normal)) < 0:
            pts.reverse()
        idx = [self._v(p) for p in pts]
        if len(set(idx)) < len(idx):
            return
        self.faces.append(idx)
        self.keys.append(key)
        self.weights.append(self.weight if weight is None else weight)

    def quad(self, o, a, b, key, normal=None):
        o, a, b = V(o), V(a), V(b)
        self.poly([o, o + a, o + a + b, o + b], key, normal if normal is not None else a.cross(b))

    def empty(self):
        return not self.faces

    def build(self):
        me = bpy.data.meshes.new(self.name)
        me.from_pydata([tuple(v) for v in self.verts], [], self.faces)
        me.update()
        col = me.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
        uv = me.uv_layers.new(name="Light")
        det = me.uv_layers.new(name="Detail")   # UV1.x = detail class (ipal.DETAIL)
        for fi, p in enumerate(me.polygons):
            key = self.keys[fi]
            c = P.srgb(key)
            a = min(1.0, P.emit(key) / P.EMIT_MAX)
            p.use_smooth = False
            n = p.normal
            ax = max(range(3), key=lambda i: abs(n[i]))
            sgn = 0 if n[ax] >= 0 else 1
            u_ax, v_ax = [(1, 2), (0, 2), (0, 1)][ax]
            off = (ax * 2 + sgn) * 4000.0      # never shared between differently facing faces
            w = self.weights[fi]
            for li in p.loop_indices:
                col.data[li].color_srgb = (*c, a)
                co = me.vertices[me.loops[li].vertex_index].co
                uv.data[li].uv = (co[u_ax] * w + off, co[v_ax] * w)
                det.data[li].uv = (float(P.detail(key)), 0.0)
        me.uv_layers.active = uv
        uv.active_render = True
        ob = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


# ------------------------------------------------------------------------------------------------ primitives

def grid(buf, origin, U, Vv, ulen, vlen, holes, key, normal, ucuts=(), vcuts=()):
    """Planar rectangle origin + U*u + Vv*v minus rectangular holes (u0, u1, v0, v1); key may be a callable(u, v)."""
    origin, U, Vv = V(origin), V(U), V(Vv)
    us, vs = {0.0, ulen}, {0.0, vlen}
    for (u0, u1, v0, v1) in holes:
        us.update(x for x in (u0, u1) if 0 < x < ulen)
        vs.update(x for x in (v0, v1) if 0 < x < vlen)
    us.update(x for x in ucuts if 0 < x < ulen)
    vs.update(x for x in vcuts if 0 < x < vlen)
    us, vs = _dedup(us), _dedup(vs)
    for i in range(len(us) - 1):
        for j in range(len(vs) - 1):
            cu, cv = (us[i] + us[i + 1]) / 2, (vs[j] + vs[j + 1]) / 2
            if any(u0 < cu < u1 and v0 < cv < v1 for (u0, u1, v0, v1) in holes):
                continue
            k = key(cu, cv) if callable(key) else key
            if k is None:
                continue
            buf.poly([origin + U * us[i] + Vv * vs[j], origin + U * us[i + 1] + Vv * vs[j],
                      origin + U * us[i + 1] + Vv * vs[j + 1], origin + U * us[i] + Vv * vs[j + 1]], k, normal)


def _dedup(xs, eps=1e-4):
    out = []
    for x in sorted(xs):
        if not out or x - out[-1] > eps:
            out.append(x)
    return out


def reveal(buf, origin, U, Vv, OUT, rect, depth, key, skip=()):
    """Faces lining a rectangular hole (u0, u1, v0, v1) from the plane to depth along OUT, facing into the hole."""
    origin, U, Vv, OUT = V(origin), V(U), V(Vv), V(OUT)
    u0, u1, v0, v1 = rect
    P0 = lambda u, v: origin + U * u + Vv * v
    d = OUT * depth
    if "bottom" not in skip:
        buf.quad(P0(u0, v0), U * (u1 - u0), d, key, Vv)
    if "top" not in skip:
        buf.quad(P0(u0, v1), U * (u1 - u0), d, key, -Vv)
    if "left" not in skip:
        buf.quad(P0(u0, v0), Vv * (v1 - v0), d, key, U)
    if "right" not in skip:
        buf.quad(P0(u1, v0), Vv * (v1 - v0), d, key, -U)


FACES = {"+x": (0, 1), "-x": (0, -1), "+y": (1, 1), "-y": (1, -1), "+z": (2, 1), "-z": (2, -1)}


def box(buf, center, size, key, rot=None, skip=(), keys=None):
    """Box (optionally rotated by a 3x3 Matrix about its centre). skip: '+x' '-x' '+y' '-y' '+z' '-z'."""
    c, s = V(center), V(size) / 2
    R = rot if rot is not None else Matrix.Identity(3)
    for name, (ax, sg) in FACES.items():
        if name in skip:
            continue
        n = V((0, 0, 0)); n[ax] = sg
        a = V((0, 0, 0)); b = V((0, 0, 0))
        a[(ax + 1) % 3] = 1
        b[(ax + 2) % 3] = 1
        pts = []
        for (i, j) in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            p = n.copy()
            p[(ax + 1) % 3] = i
            p[(ax + 2) % 3] = j
            pts.append(c + R @ V((p[0] * s[0], p[1] * s[1], p[2] * s[2])))
        buf.poly(pts, (keys or {}).get(name, key), R @ n)


def prism(buf, base_pts, z0, z1, key, top_key=None, bottom=False):
    """Vertical prism over a convex polygon (counter-clockwise from above)."""
    n = len(base_pts)
    lo = [V((p[0], p[1], z0)) for p in base_pts]
    hi = [V((p[0], p[1], z1)) for p in base_pts]
    buf.poly(hi, top_key or key, (0, 0, 1))
    if bottom:
        buf.poly(list(reversed(lo)), key, (0, 0, -1))
    for i in range(n):
        j = (i + 1) % n
        buf.poly([lo[i], lo[j], hi[j], hi[i]], key, (lo[j] - lo[i]).cross(V((0, 0, 1))))


def bm_into(buf, bm, M, key):
    """Append a bmesh's faces transformed by 4x4 M (flat, one key)."""
    for f in bm.faces:
        pts = [M @ v.co for v in f.verts]
        buf.poly(pts, key, (M.to_3x3() @ f.normal))


def cone(buf, base, radius, height, key, segs=7, top_r=0.0, rot=0.0, bottom=False):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=segs, radius1=radius, radius2=max(top_r, 0.0), depth=height)
    if not bottom:
        for f in [f for f in bm.faces if f.normal.z < -0.99]:
            bm.faces.remove(f)
    M = Matrix.Translation(V(base) + V((0, 0, height / 2))) @ Matrix.Rotation(rot, 4, "Z")
    bm_into(buf, bm, M, key)
    bm.free()


def cyl(buf, center, radius, depth, key, axis="Z", segs=12, rot=0.0):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=segs, radius1=radius, radius2=radius, depth=depth)
    A = {"Z": Matrix.Identity(4), "X": Matrix.Rotation(math.pi / 2, 4, "Y"), "Y": Matrix.Rotation(math.pi / 2, 4, "X")}[axis]
    M = Matrix.Translation(V(center)) @ A @ Matrix.Rotation(rot, 4, "Z")
    bm_into(buf, bm, M, key)
    bm.free()


def blob(buf, center, scale, key, rng, subdiv=1, rot=None, flat_bottom=True):
    """Chunky snow mound / rock: a flat-shaded jittered icosphere squashed; the part under z=center.z is dropped."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=1.0)
    for v in bm.verts:
        v.co *= 1.0 + rng.uniform(-0.12, 0.12)
    if flat_bottom:
        for v in bm.verts:
            if v.co.z < 0:
                v.co.z = 0.0
        for f in [f for f in bm.faces if f.normal.z < -0.9]:
            bm.faces.remove(f)
    M = (Matrix.Translation(V(center)) @ Matrix.Rotation(rot if rot is not None else rng.uniform(0, 6.28), 4, "Z")
         @ Matrix.Diagonal(V((*scale, 1.0))))
    bm_into(buf, bm, M, key)
    bm.free()


def lip(buf, a, b, r, key, segs=6, out=None):
    """Rounded snow lip (half cylinder, the drooping eave edge) along a -> b; out = horizontal outward direction."""
    a, b = V(a), V(b)
    d = (b - a)
    L = d.length
    d.normalize()
    o = V(out).normalized() if out is not None else V((0, 0, 1)).cross(d).normalized()
    up = V((0, 0, 1))
    prev = None
    ring = []
    for i in range(segs + 1):
        t = math.pi * 1.25 * i / segs - math.pi * 0.25        # from slightly below-inside, over the top, to under-outside
        ring.append(o * (r * math.cos(t)) + up * (r * math.sin(t)))
    for i in range(segs):
        p0, p1 = ring[i], ring[i + 1]
        buf.poly([a + p0, b + p0, b + p1, a + p1], key, (p0 + p1))
    # end caps
    buf.poly([a + p for p in ring], key, -d)
    buf.poly([b + p for p in reversed(ring)], key, d)
    _ = prev


# ------------------------------------------------------------------------------------------------ uv / bake / export

def pack(objs, density, max_res=4096, min_res=256, fill=0.55):
    """Pack every object's "Light" islands into one atlas; returns (res, texels per metre at weight 1)."""
    area = 0.0
    for o in objs:
        me = o.data
        uv = me.uv_layers["Light"].data
        for p in me.polygons:
            pts = [uv[li].uv for li in p.loop_indices]
            for j in range(1, len(pts) - 1):
                area += abs((pts[j] - pts[0]).cross(pts[j + 1] - pts[0])) / 2
    res = min_res
    while res < max_res and res * res * fill < area * density ** 2:
        res *= 2
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
        o.data.uv_layers.active = o.data.uv_layers["Light"]
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, scale=True, margin_method="FRACTION", margin=4.0 / res)
    bpy.ops.object.mode_set(mode="OBJECT")
    uv_area = 0.0
    for o in objs:
        uv = o.data.uv_layers["Light"].data
        for p in o.data.polygons:
            pts = [uv[li].uv for li in p.loop_indices]
            for j in range(1, len(pts) - 1):
                uv_area += abs((pts[j] - pts[0]).cross(pts[j + 1] - pts[0])) / 2
    got = res * math.sqrt(uv_area / area) if area > 0 else 0.0
    return res, got


def setup_cycles(samples, bounces=4):
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    try:
        prefs = bpy.context.preferences.addons["cycles"].preferences
        prefs.compute_device_type = "METAL"
        prefs.get_devices()
        for d in prefs.devices:
            d.use = d.type == "METAL"
        sc.cycles.device = "GPU"
    except Exception:
        sc.cycles.device = "CPU"
    sc.cycles.samples = samples
    sc.cycles.use_denoising = False
    sc.cycles.use_adaptive_sampling = False
    sc.cycles.max_bounces = bounces + 2
    sc.cycles.diffuse_bounces = bounces
    sc.cycles.glossy_bounces = 0
    sc.cycles.transmission_bounces = 2
    sc.cycles.transparent_max_bounces = 4
    sc.cycles.sample_clamp_indirect = 8.0
    return sc


def hexlin(h):
    h = h.lstrip("#")
    return tuple(P.lin(int(h[i:i + 2], 16) / 255.0) for i in (0, 2, 4))


def dusk_world(strength=1.0):
    """Rose horizon -> mauve -> violet zenith (ArtBible §2), Navy below the horizon (same ramp as SHD_SnowInn_Sky)."""
    w = bpy.data.worlds.new("Dusk")
    w.use_nodes = True
    nt = w.node_tree
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    mr = nt.nodes.new("ShaderNodeMapRange")
    mr.inputs["From Min"].default_value = -1
    mr.inputs["From Max"].default_value = 1
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    el = ramp.color_ramp.elements
    stops = SKY_STOPS
    el[0].position, el[0].color = stops[0][0], (*hexlin(stops[0][1]), 1)
    el[1].position, el[1].color = stops[-1][0], (*hexlin(stops[-1][1]), 1)
    for p, c in stops[1:-1]:
        e = el.new(p)
        e.color = (*hexlin(c), 1)
    nt.links.new(tc.outputs["Generated"], sep.inputs[0])
    nt.links.new(sep.outputs["Z"], mr.inputs["Value"])
    nt.links.new(mr.outputs["Result"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], nt.nodes["Background"].inputs["Color"])
    nt.nodes["Background"].inputs["Strength"].default_value = strength
    bpy.context.scene.world = w
    return w


# (ramp position over direction z in [-1, 1] -> [0, 1], colour); = SHD_SnowInn_Sky
SKY_STOPS = [(0.0, "#1F2A3C"), (0.495, "#2C2546"), (0.502, "#EE9080"), (0.62, "#DE7E92"), (0.78, "#A8649A"),
             (1.0, "#563C7C")]   # = SHD_SnowInn_Sky (the rose spreads up into mauve; round 2, user 2026-11-30)

MOON_DIR = None   # set by callers: direction light travels (Blender coords)


def sun(direction, strength, colour, angle_deg=2.0):
    l = bpy.data.lights.new("Moon", "SUN")
    l.energy = strength
    l.color = hexlin(colour)
    l.angle = math.radians(angle_deg)
    ob = bpy.data.objects.new("Moon", l)
    bpy.context.scene.collection.objects.link(ob)
    ob.rotation_euler = V(direction).to_track_quat("-Z", "Y").to_euler()
    return ob


def point(name, loc, energy, colour="#FFC27A", radius=0.15):
    l = bpy.data.lights.new(name, "POINT")
    l.energy = energy
    l.color = hexlin(colour)
    l.shadow_soft_size = radius
    ob = bpy.data.objects.new(name, l)
    bpy.context.scene.collection.objects.link(ob)
    ob.location = V(loc)
    return ob


def area(name, loc, target, energy, size, colour):
    l = bpy.data.lights.new(name, "AREA")
    l.energy = energy
    l.size = size
    l.color = hexlin(colour)
    ob = bpy.data.objects.new(name, l)
    bpy.context.scene.collection.objects.link(ob)
    ob.location = V(loc)
    ob.rotation_euler = (V(target) - V(loc)).to_track_quat("-Z", "Y").to_euler()
    return ob


def bake_material(image=None):
    """Albedo + emission from the "Col" attribute (emission = rgb x alpha x EMIT_MAX); the bake target image node."""
    m = bpy.data.materials.new("InnBake")
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    at = nt.nodes.new("ShaderNodeAttribute")
    at.attribute_name = "Col"
    at.attribute_type = "GEOMETRY"
    nt.links.new(at.outputs["Color"], b.inputs["Base Color"])
    nt.links.new(at.outputs["Color"], b.inputs["Emission Color"])
    mul = nt.nodes.new("ShaderNodeMath")
    mul.operation = "MULTIPLY"
    mul.inputs[1].default_value = P.EMIT_MAX
    nt.links.new(at.outputs["Alpha"], mul.inputs[0])
    nt.links.new(mul.outputs[0], b.inputs["Emission Strength"])
    b.inputs["Roughness"].default_value = 0.9
    b.inputs["Specular IOR Level"].default_value = 0.0
    if image is not None:
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = image
        nt.nodes.active = tex
    return m


def glass_material():
    """Window panes in the bake: transparent to every ray (Unity draws the glass)."""
    m = bpy.data.materials.new("InnGlass")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.remove(nt.nodes["Principled BSDF"])
    tr = nt.nodes.new("ShaderNodeBsdfTransparent")
    nt.links.new(tr.outputs[0], nt.nodes["Material Output"].inputs["Surface"])
    return m


def bake(targets, occluders, res, samples, bounces=4):
    """Bake DIFFUSE (direct + indirect, no colour) of every target into one res x res float image."""
    sc = setup_cycles(samples, bounces)
    img = bpy.data.images.new("Light", res, res, alpha=False, float_buffer=True)
    mat = bake_material(img)
    occ = bake_material(None)
    for o in targets:
        o.data.materials.clear()
        o.data.materials.append(mat)
    for o in occluders:
        if not o.data.materials:
            o.data.materials.append(occ)
    bpy.ops.object.select_all(action="DESELECT")
    for o in targets:
        o.select_set(True)
    bpy.context.view_layer.objects.active = targets[0]
    bk = sc.render.bake
    bk.use_pass_direct = True
    bk.use_pass_indirect = True
    bk.use_pass_color = False
    bk.margin = 6
    bk.margin_type = "EXTEND"
    bk.target = "IMAGE_TEXTURES"
    bpy.ops.object.bake(type="DIFFUSE")
    return img


def _exr_settings(sc):
    s = sc.render.image_settings
    s.file_format = "OPEN_EXR"
    s.color_depth = "16"
    s.exr_codec = "ZIP"
    s.color_mode = "RGB"


def save_exr(img, path, denoise=True):
    """Write the baked atlas as half-float EXR; denoise = OIDN (compositor Denoise node, HDR) over the whole atlas
    first (the 6 px bake margin keeps islands from bleeding into each other)."""
    import os
    import tempfile
    sc = bpy.context.scene
    _exr_settings(sc)
    if not denoise:
        img.save_render(path, scene=sc)
        return
    raw = os.path.join(tempfile.mkdtemp(prefix="inn_bake_"), "raw.exr")
    img.save_render(raw, scene=sc)
    src = bpy.data.images.load(raw)
    ng = bpy.data.node_groups.new("InnDenoise", "CompositorNodeTree")
    sc.compositing_node_group = ng
    ng.interface.new_socket("Image", in_out="OUTPUT", socket_type="NodeSocketColor")
    n_in = ng.nodes.new("CompositorNodeImage")
    n_in.image = src
    dn = ng.nodes.new("CompositorNodeDenoise")
    out = ng.nodes.new("NodeGroupOutput")
    ng.links.new(n_in.outputs["Image"], dn.inputs["Image"])
    ng.links.new(dn.outputs["Image"], out.inputs[0])
    for o in sc.objects:
        o.hide_render = True
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.render.resolution_x, sc.render.resolution_y = src.size[0], src.size[1]
    sc.render.resolution_percentage = 100
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    if path.endswith(".exr") is False:
        raise ValueError(path)


def axis_markers():
    """Two asymmetric markers (Unity expects them at (1, 0.5, 0) and (0, 0.5, 1)): the FBX axis fix-up."""
    objs = []
    for name, c in (("Axis_X", V((1.0, 0.0, 0.5))), ("Axis_Z", V((0.0, 1.0, 0.5)))):
        b = Buf(name)
        box(b, c, (0.02, 0.02, 0.02), "black")
        objs.append(b.build())
    return objs


def export_fbx(path, objs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True,
                             apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                             mesh_smooth_type="FACE", bake_space_transform=True, use_tspace=False,
                             colors_type="SRGB", path_mode="STRIP", use_custom_props=False)


def join(objs, name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        bpy.ops.object.join()
    ob = bpy.context.active_object
    ob.name = ob.data.name = name
    ob.data.materials.clear()
    return ob


def rng(seed):
    return random.Random(seed)
