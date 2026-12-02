"""Chapter 1+2 redo — shared CONCEPT layout (Cycles, concept stage only, not the Unity compile pipeline).

Every direction renders the SAME representative space so the user compares styles, not layouts:

  Room A  (spawn, like 01)   interior x -4..4, y -5..5, z 0..4 (8 x 4 x 10), walls 0.25 m, North = +Y.
          North wall: D1 = Navy fixed door, CONNECTED (glowing membrane, through-view of the cube behind it)
                      D2 = Signal Red reconfigurable door, SEALED (solid grey membrane)
          East wall : big window into the twin room B (01's "the exit is right there behind the glass").
  Room B  (twin, x 4.5..12.5) with the glowing EXIT pad.
  Cube R  (8 m rotatable cube, axis = the line of sight through D1) interior x -5.2..2.8, y 5.5..13.5, z 0..8:
          safety band painted round the axis on floor / E / ceiling / W, axis hubs on the S and N faces,
          a red reconfigurable corner door on its north face (like 02's corner door).

All openings are 2.2 m squares (v1.1 Q3).  Coordinates: x east, y north, z up, metres.

Each style module provides callables (materials + extra dressing); `build(style)` assembles and renders.
Headless:  Blender -b --factory-startup -P Tools/Blender/ch1_redo/<style>.py -- <out.png> [--preview] [--samples N]
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Euler, Vector

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
import concept_common as cc  # noqa: E402
from concept_common import box, cyl, hexc, text  # noqa: E402,F401

T = 0.25
OPEN = 2.2
NAVY = "#20243A"
RED = "#C8322B"          # lacquered Signal Red (render value; palette SignalRed #E34E5B reads too pink under AgX)
PEACH = "#E9A08E"
IVORY = "#F5F0E7"

# Room A
AX0, AX1, AY0, AY1, AH = -4.0, 4.0, -5.0, 5.0, 4.0
D1 = (-2.3, -0.1)        # Navy fixed door (connected) on A north wall, x range
D2 = (1.3, 3.5)          # Red door (sealed) on A north wall
WIN = (-3.6, 1.6, 0.8, 3.0)   # east window: y0, y1, z0, z1
# Room B
BX0, BX1 = 4.5, 12.5
# Cube R (interior)
RX0, RX1, RY0, RY1, RS = -5.2, 2.8, 5.5, 13.5, 8.0
RCY, RCZ = (RY0 + RY1) / 2, RS / 2
RDOOR_N = (0.35, 2.55, 0.0)   # red corner door on the cube's north face: x0, x1, threshold z
BAND = 2.0               # safety band width

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else "/tmp/ch1r.png"
PREVIEW = "--preview" in argv
SAMPLES = int(argv[argv.index("--samples") + 1]) if "--samples" in argv else (32 if PREVIEW else 160)


# ------------------------------------------------------------------------------------------------ scene

def reset():
    cc.PREVIEW = PREVIEW
    sc = cc.reset()
    sc.render.resolution_x, sc.render.resolution_y = (640, 360) if PREVIEW else (1280, 720)
    sc.cycles.samples = SAMPLES
    if os.environ.get("CH1R_CPU"):
        sc.cycles.device = "CPU"
    sc.cycles.max_bounces = 8
    sc.cycles.diffuse_bounces = 5
    sc.cycles.glossy_bounces = 4
    sc.cycles.transmission_bounces = 8
    sc.cycles.transparent_max_bounces = 16
    sc.cycles.sample_clamp_indirect = 3.0
    sc.cycles.volume_step_rate = 2.0
    try:
        sc.cycles.denoiser = "OPENIMAGEDENOISE"
    except Exception:
        pass
    return sc


def camera(loc=(-2.3, -0.9, 1.65), target=(-0.3, 9.0, 2.05), lens=16.5):
    return _camera(loc, target, lens)


def _camera(loc, target, lens):
    cd = bpy.data.cameras.new("Cam")
    cd.lens = lens
    cd.clip_start = 0.05
    cd.clip_end = 500
    ob = cc.link(bpy.data.objects.new("Cam", cd))
    ob.location = Vector(loc)
    d = Vector(target) - Vector(loc)
    ob.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.camera = ob
    return ob


# ------------------------------------------------------------------------------------------------ world-space mapping

def ws_uv(nt):
    """(u, v, w) in world metres for any axis-aligned face: walls facing X -> (y, z), facing Y -> (x, z), floors -> (x, y).
    w = the coordinate along the normal (lets a shader vary per wall).  Returns a CombineXYZ output socket."""
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    p = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(geo.outputs["Position"], p.inputs[0])
    n = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(geo.outputs["Normal"], n.inputs[0])

    def gt(sock):
        a = nt.nodes.new("ShaderNodeMath"); a.operation = "ABSOLUTE"
        nt.links.new(sock, a.inputs[0])
        g = nt.nodes.new("ShaderNodeMath"); g.operation = "GREATER_THAN"; g.inputs[1].default_value = 0.5
        nt.links.new(a.outputs[0], g.inputs[0])
        return g.outputs[0]

    fx, fz = gt(n.outputs[0]), gt(n.outputs[2])

    def mix(f, a, b):  # f ? b : a
        m = nt.nodes.new("ShaderNodeMix"); m.data_type = "FLOAT"
        nt.links.new(f, m.inputs["Factor"])
        nt.links.new(a, m.inputs[2]); nt.links.new(b, m.inputs[3])
        return m.outputs[0]

    # u: x (Y-facing walls and floors) or y (X-facing walls)
    u = mix(fx, p.outputs[0], p.outputs[1])
    # v: z for walls, y for floors
    v = mix(fz, p.outputs[2], p.outputs[1])
    w0 = mix(fx, p.outputs[1], p.outputs[0])
    w = mix(fz, w0, p.outputs[2])
    c = nt.nodes.new("ShaderNodeCombineXYZ")
    nt.links.new(u, c.inputs[0]); nt.links.new(v, c.inputs[1]); nt.links.new(w, c.inputs[2])
    return c.outputs[0]


def node(nt, kind, **inputs):
    n = nt.nodes.new(kind)
    for k, v in inputs.items():
        if k.startswith("_"):
            setattr(n, k[1:], v)
        else:
            n.inputs[k].default_value = v
    return n


def math_(nt, op, a, b=None, clamp=False):
    m = nt.nodes.new("ShaderNodeMath"); m.operation = op; m.use_clamp = clamp
    for i, x in enumerate((a, b)):
        if x is None:
            continue
        if isinstance(x, (int, float)):
            m.inputs[i].default_value = x
        else:
            nt.links.new(x, m.inputs[i])
    return m.outputs[0]


def mixrgb(nt, f, a, b, blend="MIX"):
    m = nt.nodes.new("ShaderNodeMix"); m.data_type = "RGBA"; m.blend_type = blend
    if isinstance(f, (int, float)):
        m.inputs["Factor"].default_value = f
    else:
        nt.links.new(f, m.inputs["Factor"])
    for sock, x in ((m.inputs[6], a), (m.inputs[7], b)):
        if isinstance(x, (tuple, list)):
            sock.default_value = x
        elif isinstance(x, str):
            sock.default_value = hexc(x)
        else:
            nt.links.new(x, sock)
    return m.outputs[2]


# ------------------------------------------------------------------------------------------------ geometry

def slab_with_holes(name, plane, coord, u_range, v_range, holes, material, outward=1, thickness=T):
    cc.wall_with_holes(name, plane, coord, u_range, v_range, holes, material, outward=outward, thickness=thickness)


def door_frame(prefix, plane, coord, u0, u1, z0, inward, mat, depth=0.42, face=0.15, proud=0.03):
    """Rectangular frame lining a 2.2 m opening. plane 'y' (wall at y=coord) or 'x'. inward = +1/-1 room side."""
    h = OPEN
    parts = []
    # jambs + head, as boxes covering the reveal (depth) and a face border `face` wide, standing proud
    if plane == "y":
        cy = coord
        for nm, cx, sx in (("JL", u0 - face / 2, face), ("JR", u1 + face / 2, face)):
            parts.append(box(f"{prefix}_{nm}", (cx, cy, z0 + (h + face) / 2), (sx, depth + 2 * proud, h + face), mat, bevel=0.006))
        parts.append(box(f"{prefix}_HD", ((u0 + u1) / 2, cy, z0 + h + face / 2), (u1 - u0, depth + 2 * proud, face), mat, bevel=0.006))
    else:
        cx = coord
        for nm, cy, sy in (("JL", u0 - face / 2, face), ("JR", u1 + face / 2, face)):
            parts.append(box(f"{prefix}_{nm}", (cx, cy, z0 + (h + face) / 2), (depth + 2 * proud, sy, h + face), mat, bevel=0.006))
        parts.append(box(f"{prefix}_HD", (cx, (u0 + u1) / 2, z0 + h + face / 2), (depth + 2 * proud, u1 - u0, face), mat, bevel=0.006))
    return parts


def membrane_lit(name="MAT_Membrane_Lit", tint="#FFE2C4", strength=0.3, opacity=0.06):
    """Connected membrane: mostly see-through warm gauze (the through-view shows the partner room)."""
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree
    nt.nodes.remove(nt.nodes["Principled BSDF"])
    tr = node(nt, "ShaderNodeBsdfTransparent", Color=hexc("#FFF6EC"))
    em = node(nt, "ShaderNodeEmission", Color=hexc(tint), Strength=strength)
    # brighter rim: fresnel-ish edge via layer weight
    lw = node(nt, "ShaderNodeLayerWeight", Blend=0.35)
    f = math_(nt, "MULTIPLY", lw.outputs["Facing"], 0.35)
    fac = math_(nt, "ADD", f, opacity, clamp=True)
    mx = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(fac, mx.inputs[0])
    nt.links.new(tr.outputs[0], mx.inputs[1])
    nt.links.new(em.outputs[0], mx.inputs[2])
    nt.links.new(mx.outputs[0], nt.nodes["Material Output"].inputs["Surface"])
    return m


def ring(name, center, r_out, r_in, depth, mat, axis="x", verts=96):
    bm = bmesh.new()
    bmesh.ops.create_circle(bm, cap_ends=False, radius=r_out, segments=verts)
    outer = list(bm.verts)
    bmesh.ops.create_circle(bm, cap_ends=False, radius=r_in, segments=verts)
    inner = [v for v in bm.verts if v not in outer]
    bm.verts.ensure_lookup_table()
    for i in range(verts):
        a, b = outer[i], outer[(i + 1) % verts]
        c, d = inner[(i + 1) % verts], inner[i]
        bm.faces.new((a, b, c, d))
    ext = bmesh.ops.extrude_face_region(bm, geom=bm.faces[:])
    vs = [e for e in ext["geom"] if isinstance(e, bmesh.types.BMVert)]
    bmesh.ops.translate(bm, vec=(0, 0, depth), verts=vs)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = cc.link(bpy.data.objects.new(name, me))
    ob.data.materials.append(mat)
    ob.location = Vector(center)
    ob.rotation_euler = {"x": Euler((0, math.radians(90), 0)), "y": Euler((math.radians(-90), 0, 0))}.get(axis, Euler((0, 0, 0)))
    return ob


# ------------------------------------------------------------------------------------------------ layout

def build_shells(S):
    """S: dict of materials / callables from the style module. Builds A, B and R shells with all openings."""
    wall, floor_, ceil = S["wall"], S["floor"], S["ceiling"]
    rwall, rfloor, rceil = S.get("r_wall", wall), S.get("r_floor", wall), S.get("r_ceiling", wall)
    # ---- Room A
    box("A_floor", (0, 0, -T / 2), (AX1 - AX0 + 2 * T, AY1 - AY0 + 2 * T, T), floor_)
    sky = S.get("skylight_A")          # list of (x0, x1, y0, y1) holes in the ceiling
    cc.wall_with_holes("A_ceil", "z", AH, (AX0 - T, AX1 + T), (AY0 - T, AY1 + T), [(a, b, c, d) for a, b, c, d in (sky or [])], ceil, outward=1)
    cc.wall_with_holes("A_N", "y", AY1, (AX0 - T, AX1 + T), (0, AH), [(D1[0], D1[1], 0, OPEN), (D2[0], D2[1], 0, OPEN)], wall, outward=1)
    cc.wall_with_holes("A_S", "y", AY0, (AX0 - T, AX1 + T), (0, AH), [], wall, outward=-1)
    cc.wall_with_holes("A_W", "x", AX0, (AY0, AY1), (0, AH), [], wall, outward=-1)
    cc.wall_with_holes("A_E", "x", AX1, (AY0, AY1), (0, AH), [(WIN[0], WIN[1], WIN[2], WIN[3])], wall, outward=1)
    # ---- Room B (twin, seen through the window)
    box("B_floor", ((BX0 + BX1) / 2, 0, -T / 2), (BX1 - BX0 + 2 * T, AY1 - AY0 + 2 * T, T), floor_)
    skyB = S.get("skylight_B")
    cc.wall_with_holes("B_ceil", "z", AH, (BX0 - T, BX1 + T), (AY0 - T, AY1 + T), skyB or [], ceil, outward=1)
    cc.wall_with_holes("B_W", "x", BX0, (AY0, AY1), (0, AH), [(WIN[0], WIN[1], WIN[2], WIN[3])], wall, outward=-1)
    cc.wall_with_holes("B_E", "x", BX1, (AY0, AY1), (0, AH), [], wall, outward=1)
    cc.wall_with_holes("B_N", "y", AY1, (BX0 - T, BX1 + T), (0, AH), [(7.4, 9.6, 0, OPEN)], wall, outward=1)
    cc.wall_with_holes("B_S", "y", AY0, (BX0 - T, BX1 + T), (0, AH), [(7.4, 9.6, 0, OPEN)], wall, outward=-1)
    # the gap between A and B (0.5 m void) is closed top/bottom so it reads as a thin cavity
    box("AB_gap_floor", ((AX1 + BX0) / 2, (WIN[0] + WIN[1]) / 2, WIN[2] - 0.05), (BX0 - AX1 + 2 * T, WIN[1] - WIN[0] + 0.4, 0.1), S.get("gap", wall))
    box("AB_gap_top", ((AX1 + BX0) / 2, (WIN[0] + WIN[1]) / 2, WIN[3] + 0.05), (BX0 - AX1 + 2 * T, WIN[1] - WIN[0] + 0.4, 0.1), S.get("gap", wall))
    # ---- Cube R
    box("R_floor", ((RX0 + RX1) / 2, RCY, -T / 2), (RS + 2 * T, RS + 2 * T, T), rfloor)
    box("R_ceil", ((RX0 + RX1) / 2, RCY, RS + T / 2), (RS + 2 * T, RS + 2 * T, T), rceil)
    cc.wall_with_holes("R_S", "y", RY0, (RX0 - T, RX1 + T), (0, RS), [(D1[0], D1[1], 0, OPEN)], rwall, outward=-1)
    cc.wall_with_holes("R_N", "y", RY1, (RX0 - T, RX1 + T), (0, RS), [(RDOOR_N[0], RDOOR_N[1], RDOOR_N[2], RDOOR_N[2] + OPEN)], rwall, outward=1)
    cc.wall_with_holes("R_W", "x", RX0, (RY0, RY1), (0, RS), [], rwall, outward=-1)
    cc.wall_with_holes("R_E", "x", RX1, (RY0, RY1), (0, RS), [], rwall, outward=1)
    # the slab between A's north wall and R's south wall: fill so the D1 reveal is a solid 0.5 m tunnel
    reveal = S.get("reveal", wall)
    box("D1_reveal_floor", ((D1[0] + D1[1]) / 2, AY1 + T, -0.02), (D1[1] - D1[0], 2 * T + 0.02, 0.04), reveal)


def build_doors(S):
    """D1 navy connected, D2 red sealed, R north red (sealed, high), B doors navy."""
    navy, red = S["frame_navy"], S["frame_red"]
    face = S.get("frame_face", 0.15)
    depth = S.get("frame_depth", 2 * T + 0.04)
    door_frame("DF_A_D1", "y", AY1 + T / 2 + 0.125, D1[0], D1[1], 0, -1, navy, depth=depth + 0.25, face=face)
    door_frame("DF_A_D2", "y", AY1 + T / 2, D2[0], D2[1], 0, -1, red, depth=depth, face=face)
    door_frame("DF_R_N", "y", RY1 + T / 2, RDOOR_N[0], RDOOR_N[1], RDOOR_N[2], -1, red, depth=depth, face=face)
    door_frame("DF_B_N", "y", AY1 + T / 2, 7.4, 9.6, 0, -1, navy, depth=depth, face=face)
    door_frame("DF_B_S", "y", AY0 - T / 2, 7.4, 9.6, 0, 1, navy, depth=depth, face=face)
    # membranes
    lit = S.get("membrane_lit") or membrane_lit()
    sealed = S["membrane_sealed"]
    box("Membrane_A_D1", ((D1[0] + D1[1]) / 2, AY1 + T + 0.0, OPEN / 2), (D1[1] - D1[0], 0.01, OPEN), lit)
    box("Membrane_A_D2", ((D2[0] + D2[1]) / 2, AY1 + 0.05, OPEN / 2), (D2[1] - D2[0], 0.04, OPEN), sealed)
    box("Membrane_R_N", ((RDOOR_N[0] + RDOOR_N[1]) / 2, RY1 + T / 2, RDOOR_N[2] + OPEN / 2), (RDOOR_N[1] - RDOOR_N[0], 0.04, OPEN), sealed)
    box("Membrane_B_N", (8.5, AY1 + T / 2, OPEN / 2), (2.2, 0.04, OPEN), sealed)
    box("Membrane_B_S", (8.5, AY0 - T / 2, OPEN / 2), (2.2, 0.04, OPEN), lit)


def build_band(S):
    """Safety band round the cube's axis (axis along Y, through D1): floor, ceiling, E and W faces; it avoids
    door openings.  S['band'] is the band material (must read as a band from 10 m)."""
    band = S["band"]
    t = S.get("band_t", 0.004)
    w = BAND
    cx = (RX0 + RX1) / 2
    box("Band_F", (cx, RCY, t / 2), (w, RS, t), band)
    box("Band_C", (cx, RCY, RS - t / 2), (w, RS, t), band)
    for nm, x, sgn in (("W", RX0, 1), ("E", RX1, -1)):
        box(f"Band_{nm}", (x + sgn * t / 2, RCY, RCZ), (t, RS, w), band)
    hub = S["hub"]
    for nm, y, sgn in (("S", RY0, 1), ("N", RY1, -1)):
        S.get("hub_builder", default_hub)(nm, y, sgn, hub, S)


def default_hub(nm, y, sgn, mat, S):
    cx = (RX0 + RX1) / 2
    ring(f"Hub_{nm}", (cx, y, RCZ), 0.9, 0.62, 0.05 * sgn, mat, axis="y")
    cyl(f"HubCore_{nm}", (cx, y + sgn * 0.04, RCZ), 0.22, 0.08, mat, rot=(math.radians(90), 0, 0))


def exit_pad(S):
    """EXIT pad in room B (seen through the window)."""
    em = S.get("exit_mat")
    if em is None:
        em = cc.flat("MAT_Exit", PEACH, emit=PEACH, strength=4.0)
    box("ExitPad", (8.5, 3.3, 0.02), (2.0, 2.0, 0.04), em, bevel=0.01)


def sun(direction, strength, color, angle=0.8):
    l = bpy.data.lights.new("Sun", "SUN")
    l.energy = strength
    l.color = hexc(color)[:3]
    l.angle = math.radians(angle)
    ob = cc.link(bpy.data.objects.new("Sun", l))
    ob.rotation_euler = Vector(direction).normalized().to_track_quat("-Z", "Y").to_euler()
    return ob


def area(name, loc, direction, energy, size, color="#FFF1E0", size_y=None, shape="RECTANGLE"):
    l = bpy.data.lights.new(name, "AREA")
    l.energy = energy
    l.color = hexc(color)[:3]
    l.shape = shape
    l.size = size
    if size_y is not None:
        l.size_y = size_y
    ob = cc.link(bpy.data.objects.new(name, l))
    ob.location = Vector(loc)
    ob.rotation_euler = Vector(direction).normalized().to_track_quat("-Z", "Y").to_euler()
    return ob


def point(name, loc, energy, color="#FFE4C0", radius=0.1):
    l = bpy.data.lights.new(name, "POINT")
    l.energy = energy
    l.color = hexc(color)[:3]
    l.shadow_soft_size = radius
    ob = cc.link(bpy.data.objects.new(name, l))
    ob.location = Vector(loc)
    return ob


def sky_world(strength=1.0, elev=40, rot=200, color=None):
    w = bpy.context.scene.world
    w.use_nodes = True
    nt = w.node_tree
    bg = nt.nodes["Background"]
    if color:
        bg.inputs["Color"].default_value = hexc(color)
    else:
        s = nt.nodes.new("ShaderNodeTexSky")
        try:
            s.sky_type = "MULTIPLE_SCATTERING"
        except Exception:
            pass
        try:
            s.sun_elevation = math.radians(elev)
            s.sun_rotation = math.radians(rot)
            s.sun_disc = False
        except Exception:
            pass
        nt.links.new(s.outputs["Color"], bg.inputs["Color"])
    bg.inputs["Strength"].default_value = strength


def haze_box(name, center, size, density, color="#FFF4E4", aniso=0.4):
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree
    nt.nodes.remove(nt.nodes["Principled BSDF"])
    v = nt.nodes.new("ShaderNodeVolumePrincipled")
    v.inputs["Density"].default_value = density
    v.inputs["Color"].default_value = hexc(color)
    v.inputs["Anisotropy"].default_value = aniso
    nt.links.new(v.outputs["Volume"], nt.nodes["Material Output"].inputs["Volume"])
    ob = box(name, center, size, m)
    ob.visible_shadow = False
    return ob


def render(sc, exposure=0.0, look="AgX - Medium High Contrast"):
    sc.view_settings.look = look
    sc.view_settings.exposure = exposure
    if os.environ.get("CAM"):
        x, y, z, tx, ty, tz, lens = map(float, os.environ["CAM"].split(","))
        _camera((x, y, z), (tx, ty, tz), lens)
    if os.environ.get("EXPOSURE"):
        sc.view_settings.exposure = float(os.environ["EXPOSURE"])
    os.makedirs(os.path.dirname(os.path.abspath(OUT)), exist_ok=True)
    sc.render.filepath = OUT
    bpy.ops.render.render(write_still=True)
