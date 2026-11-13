"""Auxiliary render passes for the stylised chapter-3 concept renders (c3_style_C_dither.py, c3_style_D_scroll.py).

Instead of compositor / multilayer EXR plumbing, each pass is a cheap emission-only re-render with every material
swapped for a pass material, saved as a 16-bit PNG (Standard view transform -> sRGB encoded; the post script
undoes the sRGB curve). Passes:
  normal  camera-space normal * 0.5 + 0.5
  depth   view-Z depth / DEPTH_SCALE (background = 0 = infinitely far)
  id      per-object random colour (object edges, joints between flagstones, letters vs plate)
  cls     semantic class colour from the object's "cls" custom property (see CLS)
  albedo  each material's own base colour (whatever feeds the Principled BSDF Base Color), unlit
Objects with ob["beauty_only"] = True (haze volumes, glass) are hidden in passes.
"""
import bpy

DEPTH_SCALE = 100.0
CLS = {
    "accent": (1, 0, 0),       # the single accent colour (reconfigurable frame, sensor, seal)
    "solid_light": (0, 1, 0),  # undithered light fill (plates, sign boards)
    "solid_dark": (0, 0, 1),   # undithered dark fill (letters)
    "glow": (1, 1, 0),         # the connected door's membrane
    "faint": (0, 1, 1),        # D: faint lines only (floor brick joints)
    "timber": (1, 0, 1),       # D: heavy brush lines
    "silk": (1, 1, 1),         # D: bare silk / paper colour (seal characters cut into the red)
}


def tag(ob, cls=None, beauty_only=False):
    if cls:
        ob["cls"] = cls
    if beauty_only:
        ob["beauty_only"] = True
    return ob


def _emit_mat(name, build):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        if n.type != "OUTPUT_MATERIAL":
            nt.nodes.remove(n)
    out = nt.nodes["Material Output"]
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Strength"].default_value = 1.0
    build(nt, em)
    nt.links.new(em.outputs[0], out.inputs["Surface"])
    return m


def _normal_mat():
    def b(nt, em):
        geo = nt.nodes.new("ShaderNodeNewGeometry")
        vt = nt.nodes.new("ShaderNodeVectorTransform")
        vt.vector_type = "NORMAL"
        vt.convert_from = "WORLD"
        vt.convert_to = "CAMERA"
        nt.links.new(geo.outputs["Normal"], vt.inputs[0])
        mad = nt.nodes.new("ShaderNodeVectorMath")
        mad.operation = "MULTIPLY_ADD"
        mad.inputs[1].default_value = (0.5, 0.5, 0.5)
        mad.inputs[2].default_value = (0.5, 0.5, 0.5)
        nt.links.new(vt.outputs[0], mad.inputs[0])
        nt.links.new(mad.outputs[0], em.inputs["Color"])
    return _emit_mat("pass_normal", b)


def _depth_mat():
    def b(nt, em):
        cam = nt.nodes.new("ShaderNodeCameraData")
        div = nt.nodes.new("ShaderNodeMath")
        div.operation = "DIVIDE"
        div.inputs[1].default_value = DEPTH_SCALE
        nt.links.new(cam.outputs["View Z Depth"], div.inputs[0])
        nt.links.new(div.outputs[0], em.inputs["Color"])
    return _emit_mat("pass_depth", b)


def _id_mat():
    def b(nt, em):
        oi = nt.nodes.new("ShaderNodeObjectInfo")
        comb = nt.nodes.new("ShaderNodeCombineColor")
        for i, k in enumerate((1.0, 7.31, 13.7)):
            mul = nt.nodes.new("ShaderNodeMath")
            mul.operation = "MULTIPLY"
            mul.inputs[1].default_value = k
            fr = nt.nodes.new("ShaderNodeMath")
            fr.operation = "FRACT"
            nt.links.new(oi.outputs["Random"], mul.inputs[0])
            nt.links.new(mul.outputs[0], fr.inputs[0])
            nt.links.new(fr.outputs[0], comb.inputs[i])
        nt.links.new(comb.outputs[0], em.inputs["Color"])
    return _emit_mat("pass_id", b)


def _const_mat(name, rgb):
    def b(nt, em):
        em.inputs["Color"].default_value = (*rgb, 1)
    return _emit_mat(name, b)


def _albedo_of(m, cache):
    if m is None:
        return _const_mat("alb_none", (0.5, 0.5, 0.5))
    if m.name in cache:
        return cache[m.name]
    a = m.copy()
    a.name = m.name + "_alb"
    nt = a.node_tree
    out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
    bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
    em = nt.nodes.new("ShaderNodeEmission")
    if bsdf is None:
        em.inputs["Color"].default_value = (0.5, 0.5, 0.5, 1)
    else:
        bc = bsdf.inputs["Base Color"]
        if bc.is_linked:
            nt.links.new(bc.links[0].from_socket, em.inputs["Color"])
        else:
            em.inputs["Color"].default_value = bc.default_value
        # emissive things (membranes, glowing eyes) show their emission colour
        if bsdf.inputs["Emission Strength"].default_value > 0:
            em.inputs["Color"].default_value = bsdf.inputs["Emission Color"].default_value
            for l in list(em.inputs["Color"].links):
                nt.links.remove(l)
    nt.links.new(em.outputs[0], out.inputs["Surface"])
    if out.inputs["Volume"].is_linked:
        nt.links.remove(out.inputs["Volume"].links[0])
    cache[m.name] = a
    return a


def render_png(path, res, samples, denoise, view="AgX", look="None", exposure=0.0):
    sc = bpy.context.scene
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.resolution_percentage = 100
    sc.cycles.samples = samples
    sc.cycles.use_denoising = denoise
    sc.view_settings.view_transform = view
    sc.view_settings.look = look
    sc.view_settings.exposure = exposure
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGB"
    sc.render.image_settings.color_depth = "16"
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


def render_passes(prefix, res, kinds=("normal", "depth", "id", "cls", "albedo")):
    sc = bpy.context.scene
    saved = {}
    obs = [ob for ob in sc.objects if ob.type in {"MESH", "CURVE", "FONT", "SURFACE", "META"}]
    for ob in obs:
        saved[ob.name] = [s.material for s in ob.material_slots]
    hidden = [ob for ob in sc.objects if ob.get("beauty_only")]
    for ob in hidden:
        ob.hide_render = True
    world_strength = None
    bg = sc.world.node_tree.nodes.get("Background") if sc.world and sc.world.use_nodes else None
    if bg:
        world_strength = bg.inputs["Strength"].default_value
        bg.inputs["Strength"].default_value = 0.0
    old = (sc.cycles.max_bounces, sc.cycles.filter_width, sc.cycles.use_adaptive_sampling, sc.cycles.device)
    sc.cycles.device = "CPU"  # 1-sample emission renders: cheap on CPU, and immune to a crowded shared GPU
    sc.cycles.max_bounces = 0
    sc.cycles.filter_width = 0.01
    sc.cycles.use_adaptive_sampling = False
    try:
        shared = {"normal": _normal_mat(), "depth": _depth_mat(), "id": _id_mat()}
        cls_mats = {k: _const_mat("cls_" + k, v) for k, v in CLS.items()}
        cls_none = _const_mat("cls_none", (0, 0, 0))
        alb_cache = {}
        for kind in kinds:
            for ob in obs:
                for i, s in enumerate(ob.material_slots):
                    if kind in shared:
                        s.material = shared[kind]
                    elif kind == "cls":
                        s.material = cls_mats.get(ob.get("cls"), cls_none)
                    else:
                        s.material = _albedo_of(saved[ob.name][i], alb_cache)
            render_png(f"{prefix}_{kind}.png", res, 1, False, view="Standard")
    finally:
        for ob in obs:
            for i, s in enumerate(ob.material_slots):
                s.material = saved[ob.name][i]
        for ob in hidden:
            ob.hide_render = False
        if bg is not None:
            bg.inputs["Strength"].default_value = world_strength
        sc.cycles.max_bounces, sc.cycles.filter_width, sc.cycles.use_adaptive_sampling, sc.cycles.device = old


def render_beam(path, res, samples, only_light="Sun", surface=(0, 0, 0)):
    """Only the light scattered by the haze volumes: every surface black, world off, lights unchanged.
    Gives a clean mask of the sun shaft (URP: a ray-marched light-shaft buffer or a hand-placed beam mesh)."""
    sc = bpy.context.scene
    if surface == (0, 0, 0):
        black = _const_mat("beam_black", (0, 0, 0))
    else:  # plain diffuse: where the sun lands on surfaces, plus the haze
        black = bpy.data.materials.new("beam_diffuse")
        black.use_nodes = True
        b = black.node_tree.nodes["Principled BSDF"]
        b.inputs["Base Color"].default_value = (*surface, 1)
        b.inputs["Roughness"].default_value = 1.0
    saved = {}
    for ob in sc.objects:
        if ob.get("beauty_only") or ob.type not in {"MESH", "CURVE", "FONT"}:
            continue
        saved[ob.name] = [s.material for s in ob.material_slots]
        for s in ob.material_slots:
            s.material = black
    bg = sc.world.node_tree.nodes.get("Background")
    ws = bg.inputs["Strength"].default_value
    bg.inputs["Strength"].default_value = 0.0
    others = [ob for ob in sc.objects if ob.type == "LIGHT" and ob.name != only_light and not ob.hide_render]
    for ob in others:
        ob.hide_render = True
    try:
        render_png(path, res, samples, True, view="Standard")
    finally:
        for ob in others:
            ob.hide_render = False
        for name, mats in saved.items():
            for s, m in zip(bpy.data.objects[name].material_slots, mats):
                s.material = m
        bg.inputs["Strength"].default_value = ws
