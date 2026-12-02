"""Direction A — 「光匣」 LIGHT BOX: board-formed fair-faced concrete (清水混凝土) + pale oak + slot daylight.

Language: Tadao-Ando-like fair-faced concrete. 1.8 x 0.9 m form panels with flush V-joints and six tie-holes each
(a built-in measuring grid: after a ROTATE the tie-hole rows tell you which face used to be the floor);
pale oak floors (the only warm surface = "this is down"); a 0.5 m slot skylight that washes one wall with sun.
Doors are blackened-steel liners (Navy fixed) or red-lacquered steel liners (reconfigurable).
The rotatable cube is all concrete with a dark basalt safety band inlaid with brass chevrons.

Headless: Blender -b --factory-startup -P Tools/Blender/ch1_redo/ch1r_A_concrete.py -- <out.png> [--preview] [--samples N]
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ch1r_common as C  # noqa: E402
from ch1r_common import box, cc, hexc, math_, mixrgb, node, ws_uv  # noqa: E402
import bpy  # noqa: E402


def concrete(name, base="#A7A6A1", panel=(1.8, 0.9), holes=True, warm=0.0):
    m, nt, b = cc.principled(name)
    uv = ws_uv(nt)
    sep = node(nt, "ShaderNodeSeparateXYZ")
    nt.links.new(uv, sep.inputs[0])
    u, v = sep.outputs[0], sep.outputs[1]
    pw, ph = panel
    # per-panel tone + joints (brick texture with no offset = stacked form panels)
    br = node(nt, "ShaderNodeTexBrick", _offset=0.0, _squash=1.0)
    br.inputs["Scale"].default_value = 1.0
    br.inputs["Mortar Size"].default_value = 0.004
    br.inputs["Mortar Smooth"].default_value = 0.3
    br.inputs["Bias"].default_value = 0.0
    br.inputs["Brick Width"].default_value = pw
    br.inputs["Row Height"].default_value = ph
    c0 = hexc(base)
    br.inputs["Color1"].default_value = tuple(x * 0.96 for x in c0[:3]) + (1,)
    br.inputs["Color2"].default_value = tuple(x * 1.04 for x in c0[:3]) + (1,)
    br.inputs["Mortar"].default_value = tuple(x * 0.62 for x in c0[:3]) + (1,)
    vec = node(nt, "ShaderNodeCombineXYZ")
    nt.links.new(u, vec.inputs[0]); nt.links.new(v, vec.inputs[1])
    nt.links.new(vec.outputs[0], br.inputs["Vector"])
    col = br.outputs["Color"]
    # cloudy cement mottling (two scales) + faint horizontal form-board grain + pores
    n1 = node(nt, "ShaderNodeTexNoise", Scale=0.55, Detail=4.0, Roughness=0.55)
    nt.links.new(uv, n1.inputs["Vector"])
    col = mixrgb(nt, 0.22, col, n1.outputs["Fac"], blend="OVERLAY")
    n2 = node(nt, "ShaderNodeTexNoise", Scale=6.0, Detail=6.0, Roughness=0.6)
    nt.links.new(uv, n2.inputs["Vector"])
    col = mixrgb(nt, 0.10, col, n2.outputs["Fac"], blend="OVERLAY")
    grain_vec = node(nt, "ShaderNodeMapping")
    grain_vec.inputs["Scale"].default_value = (0.4, 9.0, 1.0)
    nt.links.new(uv, grain_vec.inputs["Vector"])
    g = node(nt, "ShaderNodeTexNoise", Scale=2.0, Detail=3.0)
    nt.links.new(grain_vec.outputs[0], g.inputs["Vector"])
    col = mixrgb(nt, 0.06, col, g.outputs["Fac"], blend="OVERLAY")
    pores = node(nt, "ShaderNodeTexVoronoi", Scale=90.0)
    nt.links.new(uv, pores.inputs["Vector"])
    pmask = math_(nt, "LESS_THAN", pores.outputs["Distance"], 0.06)
    col = mixrgb(nt, math_(nt, "MULTIPLY", pmask, 0.35), col, tuple(x * 0.55 for x in c0[:3]) + (1,))
    if warm:
        col = mixrgb(nt, warm, col, "#B8A890", blend="MULTIPLY")
    bump_h = br.outputs["Fac"]   # 1 at mortar
    if holes:
        # tie holes: 3 x 2 per panel at (0.3, 0.9, 1.5) x (0.225, 0.675)
        lu = math_(nt, "FLOORED_MODULO", u, pw)
        lv = math_(nt, "FLOORED_MODULO", v, ph)
        hx = math_(nt, "ADD", math_(nt, "MULTIPLY", math_(nt, "ROUND", math_(nt, "DIVIDE", math_(nt, "SUBTRACT", lu, 0.3), 0.6)), 0.6), 0.3)
        hx = math_(nt, "MINIMUM", math_(nt, "MAXIMUM", hx, 0.3), 1.5)
        hy = math_(nt, "ADD", math_(nt, "MULTIPLY", math_(nt, "GREATER_THAN", lv, 0.45), 0.45), 0.225)
        dx = math_(nt, "SUBTRACT", lu, hx)
        dy = math_(nt, "SUBTRACT", lv, hy)
        d = math_(nt, "SQRT", math_(nt, "ADD", math_(nt, "MULTIPLY", dx, dx), math_(nt, "MULTIPLY", dy, dy)))
        cone = math_(nt, "SUBTRACT", 1.0, math_(nt, "DIVIDE", math_(nt, "SUBTRACT", d, 0.012), 0.014), clamp=True)
        core = math_(nt, "LESS_THAN", d, 0.011)
        col = mixrgb(nt, math_(nt, "MULTIPLY", cone, 0.35), col, tuple(x * 0.7 for x in c0[:3]) + (1,))
        col = mixrgb(nt, core, col, "#3A3936")
        bump_h = math_(nt, "ADD", bump_h, cone)
    nt.links.new(col, b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = 0.72
    rr = math_(nt, "ADD", 0.62, math_(nt, "MULTIPLY", n2.outputs["Fac"], 0.22))
    nt.links.new(rr, b.inputs["Roughness"])
    bm = node(nt, "ShaderNodeBump", Strength=0.35, Distance=0.004)
    inv = math_(nt, "SUBTRACT", 1.0, bump_h)
    nt.links.new(inv, bm.inputs["Height"])
    nt.links.new(bm.outputs["Normal"], b.inputs["Normal"])
    return m


def oak(name, base="#C9A57A"):
    m, nt, b = cc.principled(name)
    uv = ws_uv(nt)
    sep = node(nt, "ShaderNodeSeparateXYZ")
    nt.links.new(uv, sep.inputs[0])
    # planks run north-south (along y): brick X = y, brick Y = x
    vec = node(nt, "ShaderNodeCombineXYZ")
    nt.links.new(sep.outputs[1], vec.inputs[0]); nt.links.new(sep.outputs[0], vec.inputs[1])
    br = node(nt, "ShaderNodeTexBrick", _offset=0.37, _offset_frequency=1)
    br.inputs["Scale"].default_value = 1.0
    br.inputs["Mortar Size"].default_value = 0.0025
    br.inputs["Brick Width"].default_value = 2.1
    br.inputs["Row Height"].default_value = 0.19
    br.inputs["Bias"].default_value = 0.0
    c0 = hexc(base)
    br.inputs["Color1"].default_value = tuple(x * 0.86 for x in c0[:3]) + (1,)
    br.inputs["Color2"].default_value = tuple(min(1, x * 1.10) for x in c0[:3]) + (1,)
    br.inputs["Mortar"].default_value = tuple(x * 0.45 for x in c0[:3]) + (1,)
    nt.links.new(vec.outputs[0], br.inputs["Vector"])
    # grain: stretched wave + noise
    mp = node(nt, "ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (0.25, 7.0, 1.0)
    nt.links.new(vec.outputs[0], mp.inputs["Vector"])
    wv = node(nt, "ShaderNodeTexWave", Scale=3.0, Distortion=6.0, Detail=3.0)
    wv.wave_type = "BANDS"; wv.bands_direction = "Y"
    nt.links.new(mp.outputs[0], wv.inputs["Vector"])
    col = mixrgb(nt, 0.16, br.outputs["Color"], wv.outputs["Fac"], blend="OVERLAY")
    nz = node(nt, "ShaderNodeTexNoise", Scale=1.2, Detail=3)
    nt.links.new(vec.outputs[0], nz.inputs["Vector"])
    col = mixrgb(nt, 0.12, col, nz.outputs["Fac"], blend="OVERLAY")
    nt.links.new(col, b.inputs["Base Color"])
    rr = math_(nt, "ADD", 0.34, math_(nt, "MULTIPLY", wv.outputs["Fac"], 0.14))
    nt.links.new(rr, b.inputs["Roughness"])
    b.inputs["Coat Weight"].default_value = 0.25
    b.inputs["Coat Roughness"].default_value = 0.25
    bm = node(nt, "ShaderNodeBump", Strength=0.25, Distance=0.002)
    nt.links.new(math_(nt, "SUBTRACT", 1.0, br.outputs["Fac"]), bm.inputs["Height"])
    nt.links.new(bm.outputs["Normal"], b.inputs["Normal"])
    return m


def band_mat(name):
    """Dark honed basalt strip with brass chevrons (the safety band, readable from 10 m)."""
    m, nt, b = cc.principled(name)
    uv = ws_uv(nt)
    sep = node(nt, "ShaderNodeSeparateXYZ")
    nt.links.new(uv, sep.inputs[0])
    # chevron along u: stripe = frac((u + |v - centre|) / pitch)
    # band runs along Y: walls (u = y, v = z) -> u + |v - RCZ|; floor / ceiling (u = x, v = y) -> v + |u - cx|
    s = math_(nt, "ADD", sep.outputs[0], math_(nt, "ABSOLUTE", math_(nt, "SUBTRACT", sep.outputs[1], C.RCZ)))
    s2 = math_(nt, "ADD", sep.outputs[1], math_(nt, "ABSOLUTE", math_(nt, "SUBTRACT", sep.outputs[0], (C.RX0 + C.RX1) / 2)))
    # floors/ceilings use v = y (centre RCY); walls v = z (centre RCZ): pick by normal z
    geo = node(nt, "ShaderNodeNewGeometry")
    nz = node(nt, "ShaderNodeSeparateXYZ")
    nt.links.new(geo.outputs["Normal"], nz.inputs[0])
    isfloor = math_(nt, "GREATER_THAN", math_(nt, "ABSOLUTE", nz.outputs[2]), 0.5)
    mx = node(nt, "ShaderNodeMix"); mx.data_type = "FLOAT"
    nt.links.new(isfloor, mx.inputs["Factor"]); nt.links.new(s, mx.inputs[2]); nt.links.new(s2, mx.inputs[3])
    fr = math_(nt, "FRACT", math_(nt, "DIVIDE", mx.outputs[0], 0.6))
    stripe = math_(nt, "LESS_THAN", fr, 0.22)
    basalt = node(nt, "ShaderNodeTexNoise", Scale=8.0, Detail=6)
    nt.links.new(uv, basalt.inputs["Vector"])
    base = mixrgb(nt, 0.25, "#2A2B2E", basalt.outputs["Fac"], blend="OVERLAY")
    col = mixrgb(nt, stripe, base, "#C9A266")
    nt.links.new(col, b.inputs["Base Color"])
    met = math_(nt, "MULTIPLY", stripe, 1.0)
    nt.links.new(met, b.inputs["Metallic"])
    rr = math_(nt, "ADD", 0.38, math_(nt, "MULTIPLY", stripe, -0.12))
    nt.links.new(rr, b.inputs["Roughness"])
    return m


def build():
    sc = C.reset()
    wall = concrete("MAT_Concrete")
    wallR = concrete("MAT_Concrete_R", base="#A9A7A0")
    floor_ = oak("MAT_Oak", base="#B88A5C")
    steel_navy = cc.flat("MAT_Steel_Navy", "#1E2236", rough=0.38, metal=0.55)
    red = cc.flat("MAT_Red_Lacquer", C.RED, rough=0.22, coat=0.8)
    sealed = concrete("MAT_Sealed_Plate", base="#8E8F92", panel=(2.2, 2.2), holes=False)
    glass = cc.window_glass("MAT_Glass", tint="#E8EEEC")
    brass = cc.flat("MAT_Brass", "#C9A266", rough=0.3, metal=1.0)
    S = dict(wall=wall, floor=floor_, ceiling=wall, r_wall=wallR, r_floor=wallR, r_ceiling=wallR,
             frame_navy=steel_navy, frame_red=red, membrane_sealed=sealed, band=band_mat("MAT_Band_Basalt"),
             hub=red, reveal=steel_navy, frame_face=0.06,
             skylight_A=[(C.AX0, C.AX1, C.AY1 - 0.55, C.AY1)], skylight_B=[(C.BX0, C.BX1, C.AY1 - 0.55, C.AY1)])

    def hub(nm, y, sgn, mat, S_):
        cx = (C.RX0 + C.RX1) / 2
        C.ring(f"Hub_{nm}", (cx, y, C.RCZ), 0.95, 0.70, 0.04 * sgn, red, axis="y")
        C.cyl(f"HubCore_{nm}", (cx, y + sgn * 0.05, C.RCZ), 0.30, 0.10, steel_navy, rot=(math.radians(90), 0, 0), verts=64)
        C.cyl(f"HubPin_{nm}", (cx, y + sgn * 0.12, C.RCZ), 0.08, 0.06, brass, rot=(math.radians(90), 0, 0))
    S["hub_builder"] = hub
    C.build_shells(S)
    C.build_doors(S)
    C.build_band(S)
    C.exit_pad(S)
    # window: thin steel liner + glass
    y0, y1, z0, z1 = C.WIN
    box("Win_glass", (C.AX1 + C.T / 2, (y0 + y1) / 2, (z0 + z1) / 2), (0.012, y1 - y0, z1 - z0), glass)
    for i, (cy, sy, cz, sz) in enumerate(((y0, 0.04, (z0 + z1) / 2, z1 - z0), (y1, 0.04, (z0 + z1) / 2, z1 - z0),
                                           ((y0 + y1) / 2, y1 - y0, z0, 0.04), ((y0 + y1) / 2, y1 - y0, z1, 0.04))):
        box(f"Win_liner_{i}", (C.AX1 + C.T / 2, cy, cz), (C.T + 0.02, sy, sz), steel_navy)
    # level numeral: cast brass "01" set into the concrete between the doors
    font = bpy.data.fonts.load("/System/Library/Fonts/Supplemental/Futura.ttc") if os.path.exists("/System/Library/Fonts/Supplemental/Futura.ttc") else None
    cc.text("Numeral", "01", (0.6, C.AY1 - 0.004, 3.05), 0.62, brass, (math.radians(90), 0, 0), extrude=0.006, font=font)
    # slot sill: a thin steel drip edge where the slot meets the ceiling
    box("Slot_edge", (0, C.AY1 - 0.56, C.AH - 0.01), (C.AX1 - C.AX0, 0.03, 0.02), steel_navy)
    # spawn marker: small brass inlay disc in the oak
    C.cyl("Spawn", (-1.6, -3.0, 0.002), 0.35, 0.004, brass, verts=64)
    # lights: sun grazing the north wall through the slot; low sky; cube-fixed cove lights
    C.sky_world(1.6, elev=55, rot=200)
    C.sun((0.38, 0.16, -1.0), 11.0, "#FFE3BE", angle=0.7)
    # cube: two linear coves along the axis faces' top edges (fixed to the shell)
    for nm, x in (("W", C.RX0 + 0.05), ("E", C.RX1 - 0.05)):
        C.area(f"Cove_{nm}", (x, C.RCY, C.RS - 0.6), (1 if nm == "W" else -1, 0, -0.6), 420, 0.15, size_y=7.5, color="#EEF2FF")
    C.area("CubeFill", ((C.RX0 + C.RX1) / 2, C.RCY, C.RS - 0.2), (0, 0, -1), 160, 6.0, size_y=6.0, color="#F4F6FF")
    # room B fill (the exit room glows warmer)
    C.point("B_exit_glow", (8.5, 3.3, 0.6), 60, "#FFC9A8", radius=0.6)
    C.haze_box("Haze_A", (0, 0, C.AH / 2), (7.9, 9.9, 3.95), 0.0035, "#FFF1DE", 0.55)
    C.camera()
    C.render(sc, exposure=0.6)


if __name__ == "__main__":
    build()
