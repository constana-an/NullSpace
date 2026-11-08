"""Hero room materials: paper (fibre grain + soft unevenness + slight translucency), orange card, charcoal card,
flat grey slab, vellum membrane, emission strips, distance haze for the exterior, sky."""
import bpy

from common import hexc

_cache = {}


def _nodes(name):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    return m, nt, nt.nodes["Principled BSDF"], nt.nodes["Material Output"]


def _grain(nt, bsdf, strength=0.05, coarse=0.03):
    """Paper fibre: fine isotropic grain + stretched fibres + large soft cockle, as bump."""
    tc = nt.nodes.new("ShaderNodeTexCoord")
    fine = nt.nodes.new("ShaderNodeTexNoise")
    fine.inputs["Scale"].default_value = 110.0
    fine.inputs["Detail"].default_value = 4.0
    mp = nt.nodes.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (30.0, 3.0, 30.0)
    fib = nt.nodes.new("ShaderNodeTexNoise")
    fib.inputs["Scale"].default_value = 3.0
    fib.inputs["Detail"].default_value = 6.0
    cockle = nt.nodes.new("ShaderNodeTexNoise")
    cockle.inputs["Scale"].default_value = 1.6
    cockle.inputs["Detail"].default_value = 2.0
    for t in (fine, cockle):
        nt.links.new(tc.outputs["Object"], t.inputs["Vector"])
    nt.links.new(tc.outputs["Object"], mp.inputs["Vector"])
    nt.links.new(mp.outputs["Vector"], fib.inputs["Vector"])
    b1 = nt.nodes.new("ShaderNodeBump")
    b1.inputs["Strength"].default_value = strength
    b1.inputs["Distance"].default_value = 0.002
    nt.links.new(fine.outputs["Fac"], b1.inputs["Height"])
    b2 = nt.nodes.new("ShaderNodeBump")
    b2.inputs["Strength"].default_value = strength * 0.8
    b2.inputs["Distance"].default_value = 0.002
    nt.links.new(fib.outputs["Fac"], b2.inputs["Height"])
    nt.links.new(b1.outputs["Normal"], b2.inputs["Normal"])
    b3 = nt.nodes.new("ShaderNodeBump")
    b3.inputs["Strength"].default_value = coarse
    b3.inputs["Distance"].default_value = 0.02
    nt.links.new(cockle.outputs["Fac"], b3.inputs["Height"])
    nt.links.new(b2.outputs["Normal"], b3.inputs["Normal"])
    nt.links.new(b3.outputs["Normal"], bsdf.inputs["Normal"])
    return cockle


def paper(name, color, rough=0.88, sss=0.0, grain=0.11, tint_var=0.04):
    if name in _cache:
        return _cache[name]
    m, nt, b, _ = _nodes(name)
    m["albedo"] = color          # the room compiler writes this into vertex colours
    b.inputs["Roughness"].default_value = rough
    b.inputs["Specular IOR Level"].default_value = 0.35
    b.inputs["Sheen Weight"].default_value = 0.15
    if sss:
        b.inputs["Subsurface Weight"].default_value = sss
        b.inputs["Subsurface Radius"].default_value = (0.02, 0.02, 0.025)
    cockle = _grain(nt, b, grain)
    # albedo unevenness (+-tint_var) driven by the cockle noise
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    c = hexc(color)
    ramp.color_ramp.elements[0].color = tuple(x * (1 - tint_var) for x in c[:3]) + (1.0,)
    ramp.color_ramp.elements[1].color = tuple(min(1.0, x * (1 + tint_var)) for x in c[:3]) + (1.0,)
    ramp.color_ramp.elements[0].position = 0.3
    ramp.color_ramp.elements[1].position = 0.7
    nt.links.new(cockle.outputs["Fac"], ramp.inputs["Fac"])
    fib = [n for n in nt.nodes if n.bl_idname == "ShaderNodeTexNoise"][1]
    mul = nt.nodes.new("ShaderNodeMix")
    mul.data_type = "RGBA"
    mul.blend_type = "MULTIPLY"
    mul.inputs["Factor"].default_value = 0.18
    fr = nt.nodes.new("ShaderNodeMapRange")
    fr.inputs["To Min"].default_value = 0.85
    fr.inputs["To Max"].default_value = 1.05
    nt.links.new(fib.outputs["Fac"], fr.inputs["Value"])
    nt.links.new(ramp.outputs["Color"], mul.inputs["A"])
    nt.links.new(fr.outputs["Result"], mul.inputs["B"])
    nt.links.new(mul.outputs["Result"], b.inputs["Base Color"])
    _cache[name] = m
    return m


def emit(name, color, strength):
    if name in _cache:
        return _cache[name]
    m, nt, b, out = _nodes(name)
    nt.nodes.remove(b)
    e = nt.nodes.new("ShaderNodeEmission")
    e.inputs["Color"].default_value = hexc(color)
    e.inputs["Strength"].default_value = strength
    nt.links.new(e.outputs["Emission"], out.inputs["Surface"])
    _cache[name] = m
    return m


def vellum(name, tint="#DDEBFF", see=0.62, glow=0.35):
    """Vellum: partly see-through (tinted), milky translucent, faint self glow."""
    if name in _cache:
        return _cache[name]
    m, nt, b, out = _nodes(name)
    b.inputs["Base Color"].default_value = hexc("#EEF4FF")
    b.inputs["Roughness"].default_value = 0.55
    _grain(nt, b, 0.03, 0.01)
    tr = nt.nodes.new("ShaderNodeBsdfTransparent")
    tr.inputs["Color"].default_value = hexc(tint)
    tl = nt.nodes.new("ShaderNodeBsdfTranslucent")
    tl.inputs["Color"].default_value = hexc("#E4EEFF")
    mix1 = nt.nodes.new("ShaderNodeMixShader")
    mix1.inputs["Fac"].default_value = 0.5
    nt.links.new(b.outputs["BSDF"], mix1.inputs[1])
    nt.links.new(tl.outputs["BSDF"], mix1.inputs[2])
    mix2 = nt.nodes.new("ShaderNodeMixShader")
    mix2.inputs["Fac"].default_value = see
    nt.links.new(mix1.outputs["Shader"], mix2.inputs[1])
    nt.links.new(tr.outputs["BSDF"], mix2.inputs[2])
    e = nt.nodes.new("ShaderNodeEmission")
    e.inputs["Color"].default_value = hexc("#D8E8FF")
    e.inputs["Strength"].default_value = glow
    add = nt.nodes.new("ShaderNodeAddShader")
    nt.links.new(mix2.outputs["Shader"], add.inputs[0])
    nt.links.new(e.outputs["Emission"], add.inputs[1])
    nt.links.new(add.outputs["Shader"], out.inputs["Surface"])
    m.blend_method = "BLEND" if hasattr(m, "blend_method") else None
    _cache[name] = m
    return m


def hazed(name, color, haze="#C2D7F2", d0=15.0, k=260.0, haze_strength=1.0, rough=0.9):
    """Exterior paper that dissolves into the sky with distance (camera-distance fog, engine-portable)."""
    if name in _cache:
        return _cache[name]
    m, nt, b, out = _nodes(name)
    b.inputs["Base Color"].default_value = hexc(color)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Sheen Weight"].default_value = 0.1
    _grain(nt, b, 0.03, 0.02)
    cam = nt.nodes.new("ShaderNodeCameraData")
    s = nt.nodes.new("ShaderNodeMath"); s.operation = "SUBTRACT"; s.inputs[1].default_value = d0
    mx = nt.nodes.new("ShaderNodeMath"); mx.operation = "MAXIMUM"; mx.inputs[1].default_value = 0.0
    dv = nt.nodes.new("ShaderNodeMath"); dv.operation = "MULTIPLY"; dv.inputs[1].default_value = -1.0 / k
    ex = nt.nodes.new("ShaderNodeMath"); ex.operation = "EXPONENT"
    inv = nt.nodes.new("ShaderNodeMath"); inv.operation = "SUBTRACT"; inv.inputs[0].default_value = 1.0
    nt.links.new(cam.outputs["View Distance"], s.inputs[0])
    nt.links.new(s.outputs[0], mx.inputs[0])
    nt.links.new(mx.outputs[0], dv.inputs[0])
    nt.links.new(dv.outputs[0], ex.inputs[0])
    nt.links.new(ex.outputs[0], inv.inputs[1])
    e = nt.nodes.new("ShaderNodeEmission")
    e.inputs["Color"].default_value = hexc(haze)
    e.inputs["Strength"].default_value = haze_strength
    mix = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(inv.outputs[0], mix.inputs["Fac"])
    nt.links.new(b.outputs["BSDF"], mix.inputs[1])
    nt.links.new(e.outputs["Emission"], mix.inputs[2])
    nt.links.new(mix.outputs["Shader"], out.inputs["Surface"])
    _cache[name] = m
    return m


def sky(world, zenith="#6C9BE0", horizon="#B6D0F3", ground="#AFC6E6", strength=1.0, camera_strength=1.0):
    world.use_nodes = True
    nt = world.node_tree
    bg = nt.nodes["Background"]
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(tc.outputs["Generated"], sep.inputs["Vector"])
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    el = ramp.color_ramp.elements
    el[0].position, el[0].color = 0.38, hexc(ground)
    el[1].position, el[1].color = 1.0, hexc(zenith)
    mid = el.new(0.52)
    mid.color = hexc(horizon)
    mapr = nt.nodes.new("ShaderNodeMapRange")
    mapr.inputs["From Min"].default_value = -1.0
    mapr.inputs["From Max"].default_value = 1.0
    nt.links.new(sep.outputs["Z"], mapr.inputs["Value"])
    nt.links.new(mapr.outputs["Result"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], bg.inputs["Color"])
    lp = nt.nodes.new("ShaderNodeLightPath")
    mr = nt.nodes.new("ShaderNodeMapRange")       # camera rays see the sky at camera_strength (bright window/skylight)
    mr.inputs["To Min"].default_value = strength
    mr.inputs["To Max"].default_value = camera_strength
    nt.links.new(lp.outputs["Is Camera Ray"], mr.inputs["Value"])
    nt.links.new(mr.outputs["Result"], bg.inputs["Strength"])


def palette():
    """The named materials every module uses."""
    return {
        "wall": [paper("P_wall_a", "#EFE8DE"), paper("P_wall_b", "#E0DDD9"), paper("P_wall_c", "#C9CED6")],
        "floor": [paper("P_floor_a", "#F0EAE2"), paper("P_floor_b", "#D3D8E0"), paper("P_floor_c", "#BCC5D2")],
        "vault": [paper("P_vault_a", "#F2EBE1", sss=0.04), paper("P_vault_b", "#D9DBE0", sss=0.04)],
        "edge": paper("P_edge", "#FBFAF7"),
        "edge_hi": paper("P_edge_hi", "#FFF6EC", rough=0.6),
        "orange": [paper("P_orange", "#E8620F", rough=0.8), paper("P_orange_l", "#F07A1C", rough=0.8),
                   paper("P_orange_d", "#C4500E", rough=0.8)],
        "charcoal": [paper("P_char", "#3A3B3F", rough=0.85, tint_var=0.05), paper("P_char_l", "#4A4B50", rough=0.85)],
        "slab": paper("P_slab", "#8A8D92", rough=0.9, tint_var=0.02),
        "boxp": [paper("P_box", "#93A3BB"), paper("P_box_d", "#7E8FA9")],
        "glow": emit("E_glow", "#D6E8FF", 14.0),
        "exit": emit("E_exit", "#7FA8E6", 2.2),
        "vellum": vellum("V_connected", tint="#C9DDFA", see=0.78, glow=0.12),
        "vellum_clear": vellum("V_clear", tint="#E2EEFF", see=0.93, glow=0.05),
        "plug": paper("P_plug", "#8C9096", rough=0.9),
        "plug_lit": emit("E_plug_lit", "#E3ECFA", 0.9),
        "vellum_off": vellum("V_offline", tint="#9EA3AB", see=0.18, glow=0.02),
    }
