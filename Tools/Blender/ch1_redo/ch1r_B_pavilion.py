"""Direction B — 「展亭」 PAVILION: a modernist free-plan pavilion (Mies-like) — travertine, book-matched green
marble, chrome cruciform columns, a floating plaster ceiling with a glazed shadow gap and a milk-glass light panel.

Language: walls are free-standing stone PLANES, not a box: they stop short of the ceiling behind a glazed
shadow gap, so every room reads as "a frame you stand in" — fitting an abstract teaching space where doors are
frames between places.  Polished travertine floor (warm, reflective = "down"); green marble only on one plane per
room (an orientation cue that survives a ROTATE); Signal Red lacquer only on reconfigurable frames; Navy enamel
with a chrome reveal on fixed frames.  The rotatable cube is travertine with a black-marble band inlaid with
travertine chevrons.

Headless: Blender -b --factory-startup -P Tools/Blender/ch1_redo/ch1r_B_pavilion.py -- <out.png> [--preview] [--samples N]
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ch1r_common as C  # noqa: E402
from ch1r_common import box, cc, hexc, math_, mixrgb, node, ws_uv  # noqa: E402
import bpy  # noqa: E402


def travertine(name, base="#D8CAAE", slab=(1.1, 0.55), offset=0.0, polish=0.18, vein_dir="u"):
    """Vein-cut travertine: horizontal bands + elongated pits, per-slab tone, flush joints."""
    m, nt, b = cc.principled(name)
    uv = ws_uv(nt)
    sep = node(nt, "ShaderNodeSeparateXYZ"); nt.links.new(uv, sep.inputs[0])
    vec = node(nt, "ShaderNodeCombineXYZ")
    nt.links.new(sep.outputs[0], vec.inputs[0]); nt.links.new(sep.outputs[1], vec.inputs[1])
    br = node(nt, "ShaderNodeTexBrick", _offset=offset, _offset_frequency=1)
    br.inputs["Scale"].default_value = 1.0
    br.inputs["Mortar Size"].default_value = 0.0018
    br.inputs["Brick Width"].default_value = slab[0]
    br.inputs["Row Height"].default_value = slab[1]
    c0 = hexc(base)
    br.inputs["Color1"].default_value = tuple(x * 0.93 for x in c0[:3]) + (1,)
    br.inputs["Color2"].default_value = tuple(min(1, x * 1.05) for x in c0[:3]) + (1,)
    br.inputs["Mortar"].default_value = tuple(x * 0.7 for x in c0[:3]) + (1,)
    nt.links.new(vec.outputs[0], br.inputs["Vector"])
    # vein-cut streaks: strongly stretched multi-octave noise, thresholded into thin irregular layers
    mp = node(nt, "ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (0.12, 3.2, 1.0) if vein_dir == "u" else (3.2, 0.12, 1.0)
    nt.links.new(uv, mp.inputs["Vector"])
    st = node(nt, "ShaderNodeTexNoise", Scale=1.0, Detail=9.0, Roughness=0.68, Distortion=0.25)
    nt.links.new(mp.outputs[0], st.inputs["Vector"])
    ramp = node(nt, "ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.40
    ramp.color_ramp.elements[0].color = (0.86, 0.80, 0.70, 1)
    ramp.color_ramp.elements[1].position = 0.62
    ramp.color_ramp.elements[1].color = (1.04, 1.02, 0.98, 1)
    nt.links.new(st.outputs["Fac"], ramp.inputs[0])
    col = mixrgb(nt, 1.0, br.outputs["Color"], ramp.outputs["Color"], blend="MULTIPLY")
    # pits: elongated voronoi holes
    mp2 = node(nt, "ShaderNodeMapping")
    mp2.inputs["Scale"].default_value = (14.0, 60.0, 1.0) if vein_dir == "u" else (60.0, 14.0, 1.0)
    nt.links.new(uv, mp2.inputs["Vector"])
    vo = node(nt, "ShaderNodeTexVoronoi", Scale=1.0)
    nt.links.new(mp2.outputs[0], vo.inputs["Vector"])
    pit = math_(nt, "LESS_THAN", vo.outputs["Distance"], 0.07)
    col = mixrgb(nt, math_(nt, "MULTIPLY", pit, 0.55), col, "#8A7A60")
    nz = node(nt, "ShaderNodeTexNoise", Scale=0.8, Detail=3)
    nt.links.new(uv, nz.inputs["Vector"])
    col = mixrgb(nt, 0.12, col, nz.outputs["Fac"], blend="OVERLAY")
    nt.links.new(col, b.inputs["Base Color"])
    nt.links.new(math_(nt, "ADD", polish, math_(nt, "MULTIPLY", pit, 0.5)), b.inputs["Roughness"])
    bm = node(nt, "ShaderNodeBump", Strength=0.3, Distance=0.002)
    nt.links.new(math_(nt, "SUBTRACT", 1.0, math_(nt, "MAXIMUM", br.outputs["Fac"], pit)), bm.inputs["Height"])
    nt.links.new(bm.outputs["Normal"], b.inputs["Normal"])
    return m


def green_marble(name, base="#2E5142", vein="#CFD9CB"):
    """Book-matched green marble: the vein pattern mirrors about each slab joint (|u| folding)."""
    m, nt, b = cc.principled(name)
    uv = ws_uv(nt)
    sep = node(nt, "ShaderNodeSeparateXYZ"); nt.links.new(uv, sep.inputs[0])
    # book-match: fold u about every 1.3 m joint, v about every 2.0 m
    fu = math_(nt, "PINGPONG", sep.outputs[0], 1.3)
    fv = math_(nt, "PINGPONG", sep.outputs[1], 2.05)
    vec = node(nt, "ShaderNodeCombineXYZ")
    nt.links.new(fu, vec.inputs[0]); nt.links.new(fv, vec.inputs[1])
    n1 = node(nt, "ShaderNodeTexNoise", Scale=0.9, Detail=12.0, Roughness=0.62, Distortion=0.6)
    nt.links.new(vec.outputs[0], n1.inputs["Vector"])
    wv = node(nt, "ShaderNodeTexWave", Scale=0.45, Distortion=7.0, Detail=6.0)
    wv.wave_type = "BANDS"; wv.bands_direction = "DIAGONAL"
    nt.links.new(vec.outputs[0], wv.inputs["Vector"])
    v1 = math_(nt, "ABSOLUTE", math_(nt, "SUBTRACT", wv.outputs["Fac"], 0.5))
    veins = math_(nt, "SUBTRACT", 1.0, math_(nt, "DIVIDE", v1, 0.018), clamp=True)
    # secondary hair veins from the noise
    v2 = math_(nt, "SUBTRACT", 1.0, math_(nt, "DIVIDE", math_(nt, "ABSOLUTE", math_(nt, "SUBTRACT", n1.outputs["Fac"], 0.5)), 0.012), clamp=True)
    col = mixrgb(nt, 0.7, base, n1.outputs["Fac"], blend="OVERLAY")
    col = mixrgb(nt, math_(nt, "MULTIPLY", v2, 0.35), col, "#8FA394")
    col = mixrgb(nt, math_(nt, "MULTIPLY", veins, 0.55), col, vein)
    nt.links.new(col, b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = 0.08
    b.inputs["Coat Weight"].default_value = 0.4
    b.inputs["Coat Roughness"].default_value = 0.05
    return m


def band_mat(name):
    """Black-marble safety band with travertine chevrons pointing along the axis."""
    m, nt, b = cc.principled(name)
    uv = ws_uv(nt)
    sep = node(nt, "ShaderNodeSeparateXYZ"); nt.links.new(uv, sep.inputs[0])
    s = math_(nt, "ADD", sep.outputs[0], math_(nt, "ABSOLUTE", math_(nt, "SUBTRACT", sep.outputs[1], C.RCZ)))
    s2 = math_(nt, "ADD", sep.outputs[1], math_(nt, "ABSOLUTE", math_(nt, "SUBTRACT", sep.outputs[0], (C.RX0 + C.RX1) / 2)))
    geo = node(nt, "ShaderNodeNewGeometry")
    nz = node(nt, "ShaderNodeSeparateXYZ"); nt.links.new(geo.outputs["Normal"], nz.inputs[0])
    isfloor = math_(nt, "GREATER_THAN", math_(nt, "ABSOLUTE", nz.outputs[2]), 0.5)
    mx = node(nt, "ShaderNodeMix"); mx.data_type = "FLOAT"
    nt.links.new(isfloor, mx.inputs["Factor"]); nt.links.new(s, mx.inputs[2]); nt.links.new(s2, mx.inputs[3])
    fr = math_(nt, "FRACT", math_(nt, "DIVIDE", mx.outputs[0], 0.7))
    stripe = math_(nt, "LESS_THAN", fr, 0.33)
    n = node(nt, "ShaderNodeTexWave", Scale=1.2, Distortion=12, Detail=6)
    nt.links.new(uv, n.inputs["Vector"])
    veins = math_(nt, "GREATER_THAN", n.outputs["Fac"], 0.985)
    black = mixrgb(nt, math_(nt, "MULTIPLY", veins, 0.6), "#141416", "#CFCBC2")
    col = mixrgb(nt, stripe, black, "#E2D6BE")
    nt.links.new(col, b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = 0.12
    b.inputs["Coat Weight"].default_value = 0.3
    return m


def cruciform(name, x, y, h, chrome):
    """Chrome-clad cruciform column (4 L-angles), 0.28 m across."""
    a, t = 0.14, 0.03
    for i, (cx, cy, sx, sy) in enumerate(((0, 0, 2 * a, t * 2), (0, 0, t * 2, 2 * a))):
        box(f"{name}_{i}", (x + cx, y + cy, h / 2), (sx, sy, h), chrome, bevel=0.008)
    for i, (dx, dy) in enumerate(((1, 1), (1, -1), (-1, 1), (-1, -1))):
        box(f"{name}_f{i}", (x + dx * 0.045, y + dy * 0.045, h / 2), (0.05, 0.05, h), chrome, bevel=0.01)


def build():
    sc = C.reset()
    trav_floor = travertine("MAT_Travertine_Floor", slab=(1.1, 1.1), offset=0.0, polish=0.16)
    trav_wall = travertine("MAT_Travertine_Wall", slab=(1.1, 0.55), offset=0.5, polish=0.3)
    trav_cube = travertine("MAT_Travertine_Cube", base="#DCD0B8", slab=(1.0, 1.0), polish=0.2)
    marble = green_marble("MAT_Marble_Green")
    plaster = cc.flat("MAT_Plaster", "#F1EDE6", rough=0.85)
    chrome = cc.flat("MAT_Chrome", "#E8E8EA", rough=0.06, metal=1.0)
    navy = cc.flat("MAT_Enamel_Navy", C.NAVY, rough=0.18, coat=0.9)
    red = cc.flat("MAT_Red_Lacquer", C.RED, rough=0.16, coat=1.0)
    sealed = travertine("MAT_Sealed_Slab", base="#9C9486", slab=(2.2, 2.2), polish=0.35)
    milk = cc.flat("MAT_MilkGlass", "#FFFFFF", rough=0.5, emit="#FFF6EA", strength=1.2)
    glass = cc.window_glass("MAT_Glass_Tint", tint="#D2DCD6")

    # walls stop 0.3 m short of the ceiling (the shadow gap is glazed; light pours through it)
    GAP = 0.32
    S = dict(wall=trav_wall, floor=trav_floor, ceiling=plaster, r_wall=trav_cube, r_floor=trav_cube, r_ceiling=trav_cube,
             frame_navy=navy, frame_red=red, membrane_sealed=sealed, band=band_mat("MAT_Band_Marble"), hub=red,
             reveal=chrome, frame_face=0.09,
             skylight_A=[(C.AX0, C.AX1, C.AY1 - GAP, C.AY1), (C.AX0, C.AX0 + GAP, C.AY0, C.AY1)],
             skylight_B=[(C.BX0, C.BX1, C.AY1 - GAP, C.AY1)])

    def hub(nm, y, sgn, mat, S_):
        cx = (C.RX0 + C.RX1) / 2
        C.ring(f"Hub_{nm}", (cx, y, C.RCZ), 0.95, 0.74, 0.035 * sgn, red, axis="y")
        C.ring(f"HubC_{nm}", (cx, y, C.RCZ), 0.74, 0.70, 0.045 * sgn, chrome, axis="y")
        C.cyl(f"HubCore_{nm}", (cx, y + sgn * 0.04, C.RCZ), 0.26, 0.08, chrome, rot=(math.radians(90), 0, 0), verts=64)
    S["hub_builder"] = hub
    C.build_shells(S)
    C.build_doors(S)
    C.build_band(S)
    C.exit_pad(S)
    # west wall: green marble plane in front of the travertine (book-matched, the room's orientation cue)
    box("A_W_marble", (C.AX0 + 0.015, 0, (C.AH - GAP) / 2), (0.03, C.AY1 - C.AY0 - 0.6, C.AH - GAP), marble)
    # chrome reveal at the floor of every wall (the planes float)
    for nm, c, s_ in (("N", (0, C.AY1 - 0.01, 0.03), (C.AX1 - C.AX0, 0.02, 0.06)), ("W", (C.AX0 + 0.04, 0, 0.03), (0.02, C.AY1 - C.AY0, 0.06)),
                      ("E", (C.AX1 - 0.01, 0, 0.03), (0.02, C.AY1 - C.AY0, 0.06))):
        box(f"Reveal_{nm}", c, s_, chrome)
    # glazing in the shadow gaps (the ceiling floats on glass)
    box("Gap_glass_N", (0, C.AY1 - GAP / 2, C.AH + 0.1), (C.AX1 - C.AX0, GAP, 0.01), glass)
    # milk-glass light panel set in the plaster ceiling
    box("Ceiling_light", (0, -0.5, C.AH - 0.005), (3.2, 5.4, 0.01), milk)
    for i, x in enumerate((-1.6, 1.6)):
        box(f"Ceiling_light_trim{i}", (x, -0.5, C.AH - 0.008), (0.03, 5.45, 0.016), chrome)
    # chrome cruciform column, free standing
    cruciform("Column", 3.2, 1.4, C.AH, chrome)
    # level numeral: chrome letters on the travertine
    font = bpy.data.fonts.load("/System/Library/Fonts/Supplemental/Futura.ttc") if os.path.exists("/System/Library/Fonts/Supplemental/Futura.ttc") else None
    cc.text("Numeral", "01", (0.6, C.AY1 - 0.01, 3.05), 0.9, navy, (math.radians(90), 0, 0), extrude=0.008, font=font)
    # window into B: chrome mullions
    y0, y1, z0, z1 = C.WIN
    box("Win_glass", (C.AX1 + C.T / 2, (y0 + y1) / 2, (z0 + z1) / 2), (0.012, y1 - y0, z1 - z0), glass)
    # light: low west sun raking through the west shadow gap across the north plane; overcast sky
    C.sky_world(1.2, elev=22, rot=250)
    C.sun((0.55, 0.62, -0.58), 9.0, "#FFE0B8", angle=1.2)
    C.area("CubeFill", ((C.RX0 + C.RX1) / 2, C.RCY, C.RS - 0.2), (0, 0, -1), 520, 6.0, size_y=6.0, color="#FFF4E6")
    C.point("B_exit_glow", (8.5, 3.3, 0.6), 60, "#FFC9A8", radius=0.6)
    C.haze_box("Haze_A", (0, 0, C.AH / 2), (7.9, 9.9, 3.95), 0.002, "#FFF1DE", 0.55)
    C.camera()
    C.render(sc, exposure=0.0)


build()
