"""Chapter 4 (School) playground goal: the graduation-photo stand, FINALS (brief: Documentation/ArtBible/briefs/
C4_PhotoStand.md; graybox approved by the user 2026-12-08, banner text 一路顺风，前程似锦).

  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 \
      --python Tools/Blender/school/photo_stand/build_photo_stand.py -- <repo root>

Writes Assets/_Project/Art/Models/Parts/SchoolPhotoStand/{SM_SCH_PhotoStand<Piece>.fbx, Textures/T_SCH_PhotoStand<Piece>.png,
Materials.json} and Tools/Blender/school/photo_stand/{PhotoStand.blend, BuildReport.json}.

One FBX per piece, origin = bottom centre of its footprint, one material slot per piece (M_SCHPhoto_<Piece>) whose
base map carries the albedo (procedural detail baked from the Blender materials) times baked ambient occlusion
(Cycles, with a temporary ground plane for the contact darkening). Collision is not here: gen_c4_school.py's
Yard_Photo_* blocks (tiers, poles, pots, tripod) match these footprints.

Coordinates in the helpers are Unity-style (x east, y up, z north); Blender gets (x, z, y). The banner lettering is
geometry from the local Noto Sans SC Bold instance (LocalFonts/, see font_instances.py), like the tower motto: a
Chinese school's banner reads in Chinese in both languages (diegetic text, as the compiled slogans).
"""
import json, math, os, sys
from pathlib import Path
import bpy, bmesh
import numpy as np
from mathutils import Vector

ROOT = Path(sys.argv[sys.argv.index('--') + 1]).resolve()
PACK = ROOT / 'Assets/_Project/Art/Models/Parts/SchoolPhotoStand'
TEX = PACK / 'Textures'
SRC = ROOT / 'Tools/Blender/school/photo_stand'
FONT = ROOT / 'LocalFonts/NotoSansSC/instances/NotoSansSC-Bold.ttf'
TEX.mkdir(parents=True, exist_ok=True)
BANNER_TEXT = '一路顺风，前程似锦'

# piece -> (texture size, smoothness, triangle budget)
PIECES = {'Risers': (2048, 0.32, 9000), 'Banner': (2048, 0.08, 16000), 'Tripod': (1024, 0.35, 5000), 'Pot': (1024, 0.12, 3000)}


def srgb2lin(x):
    return x / 12.92 if x <= .04045 else ((x + .055) / 1.055) ** 2.4


def rgb(h):
    return tuple(srgb2lin(int(h[i:i + 2], 16) / 255) for i in (1, 3, 5))


# ------------------------------------------------------------------ materials (procedural, baked to one map per piece)
def material(name, base, alt=None, pattern=None, scale=40.0, mix=0.35):
    """base / alt hex; pattern: None, 'brush' (stretched noise), 'rib' (wave bands), 'weave', 'grain'."""
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    bsdf.inputs['Roughness'].default_value = 0.7
    if pattern is None:
        bsdf.inputs['Base Color'].default_value = (*rgb(base), 1)
        return m
    tc = nt.nodes.new('ShaderNodeTexCoord')
    mp = nt.nodes.new('ShaderNodeMapping')
    nt.links.new(tc.outputs['Object'], mp.inputs['Vector'])
    if pattern == 'brush':
        mp.inputs['Scale'].default_value = (scale * 0.05, scale, scale)
        tex = nt.nodes.new('ShaderNodeTexNoise')
        tex.inputs['Scale'].default_value = 1.0
        tex.inputs['Detail'].default_value = 6.0
        fac = tex.outputs['Fac']
    elif pattern == 'rib':
        mp.inputs['Scale'].default_value = (1, 1, 1)
        tex = nt.nodes.new('ShaderNodeTexWave')
        tex.wave_type = 'BANDS'
        tex.bands_direction = 'Y'
        tex.inputs['Scale'].default_value = scale
        tex.inputs['Distortion'].default_value = 0.0
        ramp = nt.nodes.new('ShaderNodeValToRGB')
        ramp.color_ramp.elements[0].position = 0.45
        ramp.color_ramp.elements[1].position = 0.6
        nt.links.new(tex.outputs['Fac'], ramp.inputs['Fac'])
        fac = ramp.outputs['Color']
    elif pattern == 'weave':
        mp.inputs['Scale'].default_value = (scale, scale, scale)
        tex = nt.nodes.new('ShaderNodeTexChecker')
        tex.inputs['Scale'].default_value = 1.0
        fac = tex.outputs['Fac']
    else:  # grain
        mp.inputs['Scale'].default_value = (scale, scale, scale)
        tex = nt.nodes.new('ShaderNodeTexNoise')
        tex.inputs['Scale'].default_value = 1.0
        tex.inputs['Detail'].default_value = 3.0
        fac = tex.outputs['Fac']
    nt.links.new(mp.outputs['Vector'], tex.inputs['Vector'])
    mx = nt.nodes.new('ShaderNodeMix')
    mx.data_type = 'RGBA'
    ca, cb = [i for i in mx.inputs if i.type == 'RGBA'][:2]
    ca.default_value = (*rgb(base), 1)
    cb.default_value = (*rgb(alt or base), 1)
    fac_scale = nt.nodes.new('ShaderNodeMath')
    fac_scale.operation = 'MULTIPLY'
    fac_scale.inputs[1].default_value = mix
    nt.links.new(fac if fac.type == 'VALUE' else fac, fac_scale.inputs[0])
    nt.links.new(fac_scale.outputs[0], mx.inputs[0])
    nt.links.new([o for o in mx.outputs if o.type == 'RGBA'][0], bsdf.inputs['Base Color'])
    return m


M = {}


def mats():
    M['deck'] = material('deck', '#C2C6CB', '#9EA4AB', 'rib', 90.0, 0.55)
    M['alu'] = material('alu', '#BCC1C7', '#DADDE1', 'brush', 30.0, 0.6)
    M['tube'] = material('tube', '#AEB3BA', '#C9CDD2', 'brush', 30.0, 0.5)
    M['rubber'] = material('rubber', '#202329')
    M['skirt'] = material('skirt', '#3A4864', '#4A5A78', 'weave', 140.0, 0.25)
    M['foot'] = material('foot', '#2A2C30')
    M['pole'] = material('pole', '#ECE8DE', '#D9D3C5', 'grain', 25.0, 0.4)
    M['base'] = material('base', '#3B3F46', '#50555D', 'grain', 18.0, 0.4)
    M['cloth'] = material('cloth', '#B8322A', '#A22A24', 'weave', 260.0, 0.35)
    M['bleed'] = material('bleed', '#8C2621')
    M['gold'] = material('gold', '#F4CF57', '#E7B93C', 'grain', 30.0, 0.3)
    M['grommet'] = material('grommet', '#C8CCD0')
    M['rope'] = material('rope', '#EDE6D2', '#CFC6AE', 'grain', 120.0, 0.5)
    M['black'] = material('black', '#1C1E22', '#2A2D32', 'grain', 40.0, 0.3)
    M['clamp'] = material('clamp', '#9AA0A6')
    M['body'] = material('body', '#17181B', '#24262A', 'grain', 90.0, 0.4)
    M['glass'] = material('glass', '#2E4A66')
    M['ring'] = material('ring', '#B9BEC4')
    M['bag'] = material('bag', '#2B3346', '#36405A', 'weave', 160.0, 0.3)
    M['strap'] = material('strap', '#16181D')
    M['pot'] = material('pot', '#B5653E', '#9E5433', 'grain', 22.0, 0.45)
    M['potrim'] = material('potrim', '#C67650')
    M['soil'] = material('soil', '#46322A', '#2F221C', 'grain', 40.0, 0.6)
    M['leaf'] = material('leaf', '#4F7F32', '#6B9A3E', 'grain', 9.0, 0.6)
    M['bloom'] = material('bloom', '#F2C230', '#F7D85E', 'grain', 30.0, 0.5)
    M['heart'] = material('heart', '#D98A1F')


# ------------------------------------------------------------------ geometry helpers (Unity-style coordinates)
class Piece:
    def __init__(self, name):
        self.bm = bmesh.new()
        self.keys = []
        self.name = name

    def _key(self, faces, key):
        for f in faces:
            f.material_index = self.index(key)

    def index(self, key):
        if key not in self.keys:
            self.keys.append(key)
        return self.keys.index(key)

    def box(self, lo, hi, key, bevel=0.0):
        """Axis box from Unity (x, y, z) corners; optional bevel (m)."""
        tmp = bmesh.new()
        r = bmesh.ops.create_cube(tmp, size=1.0)
        for v in r['verts']:
            x = lo[0] + (v.co.x + .5) * (hi[0] - lo[0])
            z_n = lo[2] + (v.co.y + .5) * (hi[2] - lo[2])
            y = lo[1] + (v.co.z + .5) * (hi[1] - lo[1])
            v.co = Vector((x, z_n, y))
        if bevel > 0:
            bmesh.ops.bevel(tmp, geom=list(tmp.edges), offset=bevel, segments=1, affect='EDGES', profile=0.5)
        for f in tmp.faces:
            f.material_index = self.index(key)
        self._merge(tmp)

    def _merge(self, tmp):
        me = bpy.data.meshes.new('tmp')
        tmp.to_mesh(me)
        tmp.free()
        self.bm.from_mesh(me)
        bpy.data.meshes.remove(me)

    def cyl(self, a, b, r0, r1, key, n=12, cap=True):
        """Tapered cylinder from Unity point a to b."""
        A = Vector((a[0], a[2], a[1]))
        B = Vector((b[0], b[2], b[1]))
        axis = (B - A)
        length = axis.length
        tmp = bmesh.new()
        bmesh.ops.create_cone(tmp, cap_ends=cap, cap_tris=False, segments=n, radius1=r0, radius2=r1, depth=length)
        rot = Vector((0, 0, 1)).rotation_difference(axis.normalized()).to_matrix().to_4x4()
        for v in tmp.verts:
            v.co = rot @ (v.co + Vector((0, 0, length / 2))) + A
        for f in tmp.faces:
            f.material_index = self.index(key)
        self._merge(tmp)

    def blob(self, c, r, key, squash=0.8, sub=1, seed=0):
        """A lumpy ball (foliage, flower head) at Unity point c."""
        tmp = bmesh.new()
        bmesh.ops.create_icosphere(tmp, subdivisions=sub, radius=r)
        rng = np.random.default_rng(seed)
        for v in tmp.verts:
            v.co *= 1.0 + rng.uniform(-0.12, 0.12)
            v.co.z *= squash
            v.co += Vector((c[0], c[2], c[1]))
        for f in tmp.faces:
            f.material_index = self.index(key)
        self._merge(tmp)

    def build(self):
        me = bpy.data.meshes.new(self.name)
        self.bm.normal_update()
        self.bm.to_mesh(me)
        self.bm.free()
        o = bpy.data.objects.new(self.name, me)
        bpy.context.collection.objects.link(o)
        for k in self.keys:
            o.data.materials.append(M[k])
        for p in o.data.polygons:
            p.use_smooth = False
        return o


# ------------------------------------------------------------------ pieces
W, D, RISE = 7.2, 0.6, 0.3          # = gen_c4_school PHOTO_W, tier depth, PHOTO_RISE
FRONT = -0.9                         # front edge (south), back at +0.9


def risers():
    p = Piece('SM_SCH_PhotoStandRisers')
    modules = 3
    mw = W / modules
    for i in range(3):
        z0, top = FRONT + i * D, RISE * (i + 1)
        for m in range(modules):
            x0 = -W / 2 + m * mw
            g = 0.003                                                     # joint between modules
            p.box((x0 + g, top - 0.028, z0 + 0.01), (x0 + mw - g, top, z0 + D), 'deck', bevel=0.004)      # deck plate
            p.box((x0 + g + 0.006, top - 0.05, z0 - 0.006), (x0 + mw - g - 0.006, top + 0.004, z0 + 0.035), 'rubber', bevel=0.006)  # nosing
            p.box((x0 + g, top - RISE + 0.02, z0 + 0.0), (x0 + mw - g, top - 0.04, z0 + 0.02), 'skirt')   # skirt (front)
            p.box((x0 + g + 0.003, top - RISE + 0.003, z0 - 0.004), (x0 + mw - g - 0.003, top - RISE + 0.03, z0 + 0.03), 'rubber')  # toe kick
            # dark liner under the deck, so the joints between modules read as shadow, not as the turf below
            p.box((x0 + 0.002, top - 0.06, z0 + 0.04), (x0 + mw - 0.002, top - 0.031, z0 + D - 0.008), 'foot')
            # under-deck frame: two rails under the deck
            for zz in (z0 + 0.08, z0 + D - 0.06):
                p.box((x0 + 0.03, top - 0.075, zz - 0.02), (x0 + mw - 0.03, top - 0.034, zz + 0.02), 'tube', bevel=0.004)
    # back frame (north face): posts at module joints and ends, rails, diagonal braces
    zb = -FRONT
    xs = [-W / 2 + k * mw for k in range(modules + 1)]
    for x in xs:
        p.box((x - 0.025, 0.006, zb - 0.052), (x + 0.025, 3 * RISE - 0.045, zb - 0.003), 'tube', bevel=0.005)
        p.box((x - 0.06, 0.0, zb - 0.09), (x + 0.06, 0.02, zb + 0.01), 'foot', bevel=0.004)
    for y in (0.12, 0.5, 3 * RISE - 0.06):
        p.box((-W / 2, y - 0.02, zb - 0.045), (W / 2, y + 0.02, zb - 0.005), 'tube', bevel=0.004)
    for k in range(modules):
        x0, x1 = xs[k] + 0.03, xs[k + 1] - 0.03
        for (xa, xb) in ((x0, (x0 + x1) / 2), ((x0 + x1) / 2, x1)):
            up = (xa - x0) < 0.01
            p.cyl((xa, 0.14 if up else 0.48, zb - 0.025), (xb, 0.48 if up else 0.14, zb - 0.025), 0.013, 0.013, 'tube', n=8)
    # side frames (east / west ends) following the stepped profile
    for sx in (-1, 1):
        x = sx * (W / 2 - 0.02)
        for i in range(3):
            z0, top = FRONT + i * D, RISE * (i + 1)
            p.box((x - 0.02, 0.006, z0 + 0.012), (x + 0.02, top - 0.05, z0 + 0.05), 'tube', bevel=0.004)      # post
            p.box((x - 0.017, top - 0.075, z0 + 0.03), (x + 0.017, top - 0.034, zb - 0.012), 'tube', bevel=0.004)  # rail
            p.box((x - 0.045, 0.0, z0 + 0.0), (x + 0.045, 0.02, z0 + 0.07), 'foot')
            p.box((x - 0.006, top - RISE + 0.02, z0 + 0.04), (x + 0.006, top - 0.06, zb - 0.03), 'alu')      # side plate
    return p.build()


def banner():
    p = Piece('SM_SCH_PhotoStandBanner')
    half, y0, y1 = 3.4, 2.7, 3.5                                      # = gen_c4_school PHOTO_POLE_X; cloth band
    for sx in (-1, 1):
        x = sx * half
        p.cyl((x, 0.09, 0.0), (x, 3.62, 0.0), 0.032, 0.028, 'pole', n=14)
        p.cyl((x, 3.6, 0.0), (x, 3.68, 0.0), 0.036, 0.02, 'pole', n=14)                # cap
        p.cyl((x, 0.0, 0.0), (x, 0.07, 0.0), 0.26, 0.24, 'base', n=20)                  # weighted base
        p.cyl((x, 0.06, 0.0), (x, 0.12, 0.0), 0.1, 0.06, 'base', n=16)
        for yy in (y0 + 0.06, y1 - 0.06):                                               # ties pole -> grommet
            p.cyl((x, yy, 0.0), (x - sx * 0.12, yy, 0.0), 0.007, 0.007, 'rope', n=6)
            p.cyl((x - 0.04, yy - 0.012, 0.0), (x + 0.04, yy - 0.012, 0.0), 0.034, 0.034, 'rope', n=8, cap=True)  # wraps
    # the cloth: a gently waving sheet (thickness 6 mm), slight sag of the bottom edge
    nx, ny = 64, 8
    cl, cr = -half + 0.12, half - 0.12
    grid = bmesh.new()
    vf, vb = [], []
    for j in range(ny + 1):
        rf, rb = [], []
        for i in range(nx + 1):
            u = i / nx
            x = cl + (cr - cl) * u
            v = j / ny
            sag = 0.035 * math.sin(math.pi * u) * (1 - v)
            y = y0 + (y1 - y0) * v - sag
            z = 0.025 * math.sin(u * math.pi * 7.0 + 0.6) * math.sin(math.pi * u) + 0.01 * math.sin(v * math.pi * 2 + u * 9)
            rf.append(grid.verts.new((x, z - 0.003, y)))
            rb.append(grid.verts.new((x, z + 0.003, y)))
        vf.append(rf)
        vb.append(rb)
    ci = p.index('cloth')
    for j in range(ny):
        for i in range(nx):
            f = grid.faces.new((vf[j][i], vf[j][i + 1], vf[j + 1][i + 1], vf[j + 1][i]))     # front: -z (south)
            f.material_index = ci
            f = grid.faces.new((vb[j][i], vb[j + 1][i], vb[j + 1][i + 1], vb[j][i + 1]))     # back: +z (north)
            f.material_index = ci
    for j in range(ny):                                                                      # side hems
        for row_f, row_b, i in ((vf, vb, 0), (vf, vb, nx)):
            f = grid.faces.new((row_f[j][i], row_f[j + 1][i], row_b[j + 1][i], row_b[j][i]))
            f.material_index = ci
    for i in range(nx):
        for j in (0, ny):
            f = grid.faces.new((vf[j][i], vb[j][i], vb[j][i + 1], vf[j][i + 1]))
            f.material_index = ci
    bmesh.ops.recalc_face_normals(grid, faces=grid.faces)
    p._merge(grid)
    # grommets at the four corners
    for sx in (-1, 1):
        for yy in (y0 + 0.06, y1 - 0.06):
            x = sx * (half - 0.16)
            p.cyl((x, yy, -0.022), (x, yy, 0.022), 0.018, 0.018, 'grommet', n=10)
    return p.build()


CLOTH_L, CLOTH_R, CLOTH_Y0, CLOTH_Y1 = -3.28, 3.28, 2.7, 3.5     # cloth rectangle (Unity x, y), = banner()


def text_mask():
    """一路顺风，前程似锦 rasterised (PIL, non-zero fill: the variable-font instance keeps overlapping stroke contours,
    which as mesh would z-fight) into a mask covering the cloth rectangle; the line fits 5.4 m x 0.58 m, centred."""
    if not FONT.exists():
        raise SystemExit(f'missing {FONT}: run python3 Tools/Blender/school/font_instances.py (LocalFonts/)')
    import subprocess, tempfile
    out = Path(tempfile.mkdtemp()) / 'banner_text.png'
    w, h = 4096, int(4096 * (CLOTH_Y1 - CLOTH_Y0) / (CLOTH_R - CLOTH_L))
    code = f"""
from PIL import Image, ImageDraw, ImageFont
W, H, ppm = {w}, {h}, {w / (CLOTH_R - CLOTH_L)}
f = ImageFont.truetype({str(FONT)!r}, 400)
x0, y0, x1, y1 = f.getbbox({BANNER_TEXT!r})
k = min(5.4 * ppm / (x1 - x0), 0.58 * ppm / (y1 - y0))
f = ImageFont.truetype({str(FONT)!r}, int(400 * k))
x0, y0, x1, y1 = f.getbbox({BANNER_TEXT!r})
im = Image.new('L', (W, H), 0)
cy = H - (3.1 - {CLOTH_Y0}) * ppm
ImageDraw.Draw(im).text((W / 2 - (x0 + x1) / 2, cy - (y0 + y1) / 2), {BANNER_TEXT!r}, fill=255, font=f)
im.save({str(out)!r})
"""
    subprocess.run(['python3', '-c', code], check=True)
    return out


def print_text(mat):
    """Front (south faces): gold print; back (north faces): the dark bleed-through (reads mirrored from behind)."""
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    cloth = bsdf.inputs['Base Color'].links[0].from_socket
    img = bpy.data.images.load(str(text_mask()))
    img.colorspace_settings.name = 'Non-Color'
    tc = nt.nodes.new('ShaderNodeTexCoord')
    sep = nt.nodes.new('ShaderNodeSeparateXYZ')
    nt.links.new(tc.outputs['Object'], sep.inputs[0])
    nrm = nt.nodes.new('ShaderNodeSeparateXYZ')
    nt.links.new(tc.outputs['Normal'], nrm.inputs[0])

    def math(op, a, b):
        n = nt.nodes.new('ShaderNodeMath')
        n.operation = op
        for k, v in enumerate((a, b)):
            if isinstance(v, (int, float)):
                n.inputs[k].default_value = v
            else:
                nt.links.new(v, n.inputs[k])
        return n.outputs[0]
    u = math('MULTIPLY', math('SUBTRACT', sep.outputs['X'], CLOTH_L), 1 / (CLOTH_R - CLOTH_L))
    v = math('MULTIPLY', math('SUBTRACT', sep.outputs['Z'], CLOTH_Y0), 1 / (CLOTH_Y1 - CLOTH_Y0))
    masks = []
    for uu in (u, u):                    # same ink positions: seen from the north the bleed-through reads mirrored
        cmb = nt.nodes.new('ShaderNodeCombineXYZ')
        nt.links.new(uu, cmb.inputs[0])
        nt.links.new(v, cmb.inputs[1])
        tx = nt.nodes.new('ShaderNodeTexImage')
        tx.image = img
        tx.extension = 'CLIP'
        tx.interpolation = 'Cubic'
        nt.links.new(cmb.outputs[0], tx.inputs[0])
        masks.append(tx.outputs['Color'])
    front = math('MULTIPLY', masks[0], math('LESS_THAN', nrm.outputs['Y'], -0.5))
    back = math('MULTIPLY', masks[1], math('GREATER_THAN', nrm.outputs['Y'], 0.5))
    col = cloth
    for fac, key in ((front, 'gold'), (back, 'bleed')):
        mx = nt.nodes.new('ShaderNodeMix')
        mx.data_type = 'RGBA'
        nt.links.new(fac, mx.inputs[0])
        a, b = [i for i in mx.inputs if i.type == 'RGBA'][:2]
        nt.links.new(col, a)
        b.default_value = (*rgb('#F4CF57' if key == 'gold' else '#7E211D'), 1)
        col = [o for o in mx.outputs if o.type == 'RGBA'][0]
    nt.links.new(col, bsdf.inputs['Base Color'])


def tripod():
    p = Piece('SM_SCH_PhotoStandTripod')
    head = 1.22
    for a in (90, 210, 330):                                   # legs: the front leg points north (+z, toward the stand)
        fx, fz = 0.46 * math.cos(math.radians(a)), 0.46 * math.sin(math.radians(a))
        top = (0.05 * fx / 0.46, head, 0.05 * fz / 0.46)
        mid = (fx * 0.55 + top[0] * 0.45, head * 0.45, fz * 0.55 + top[2] * 0.45)
        p.cyl(top, mid, 0.017, 0.015, 'black', n=8)
        p.cyl(mid, (fx, 0.02, fz), 0.012, 0.01, 'black', n=8)
        p.cyl((mid[0], mid[1] - 0.03, mid[2]), (mid[0], mid[1] + 0.03, mid[2]), 0.02, 0.02, 'clamp', n=8)   # leg lock
        p.cyl((fx, 0.0, fz), (fx, 0.03, fz), 0.018, 0.014, 'rubber', n=8)                                    # foot
    p.cyl((0, head - 0.06, 0), (0, head + 0.04, 0), 0.05, 0.045, 'clamp', n=14)                              # crown
    p.cyl((0, 0.55, 0), (0, head - 0.03, 0), 0.014, 0.014, 'black', n=8)                                            # centre column
    p.cyl((0, head + 0.03, 0), (0, head + 0.1, 0), 0.03, 0.025, 'black', n=12)                               # pan head
    p.cyl((0.02, head + 0.07, 0), (0.2, head + 0.03, -0.09), 0.008, 0.008, 'black', n=6)                     # pan handle
    cy = head + 0.17
    p.box((-0.075, cy - 0.06, -0.04), (0.075, cy + 0.045, 0.04), 'body', bevel=0.008)                       # body
    p.box((-0.079, cy - 0.064, -0.047), (-0.04, cy + 0.03, 0.033), 'body', bevel=0.01)                        # grip
    p.box((-0.022, cy + 0.035, -0.03), (0.022, cy + 0.075, 0.025), 'body', bevel=0.006)                      # prism hump
    p.box((-0.012, cy + 0.07, -0.012), (0.012, cy + 0.085, 0.012), 'clamp')                                 # hot shoe
    p.cyl((0.0, cy - 0.005, 0.03), (0.0, cy - 0.005, 0.126), 0.036, 0.036, 'body', n=16)                      # lens barrel
    p.cyl((0.0, cy - 0.005, 0.07), (0.0, cy - 0.005, 0.085), 0.038, 0.038, 'ring', n=16)                     # focus ring
    p.cyl((0.0, cy - 0.005, 0.118), (0.0, cy - 0.005, 0.175), 0.037, 0.048, 'black', n=16, cap=False)                     # hood
    p.cyl((0.0, cy - 0.005, 0.12), (0.0, cy - 0.005, 0.129), 0.031, 0.031, 'glass', n=16)                   # glass
    p.box((-0.05, cy - 0.01, -0.044), (0.05, cy + 0.03, -0.037), 'glass')                                     # rear screen
    # the photographer's bag on the turf beside the tripod, flap open
    bx, bz = 0.62, 0.22
    p.box((bx - 0.17, 0.0, bz - 0.1), (bx + 0.17, 0.2, bz + 0.1), 'bag', bevel=0.02)
    p.box((bx - 0.173, 0.194, bz - 0.123), (bx + 0.173, 0.214, bz + 0.02), 'bag', bevel=0.006)                    # flap
    p.cyl((bx - 0.16, 0.2, bz), (bx - 0.05, 0.02, bz - 0.25), 0.012, 0.012, 'strap', n=6)                    # strap
    p.cyl((bx - 0.05, 0.02, bz - 0.25), (bx + 0.2, 0.02, bz - 0.3), 0.012, 0.012, 'strap', n=6)
    return p.build()


def pot():
    p = Piece('SM_SCH_PhotoStandPot')
    p.cyl((0, 0.01, 0), (0, 0.36, 0), 0.2, 0.27, 'pot', n=20)
    p.cyl((0, 0.35, 0), (0, 0.42, 0), 0.29, 0.29, 'potrim', n=20, cap=False)
    p.cyl((0, 0.0, 0), (0, 0.02, 0), 0.22, 0.22, 'potrim', n=20)
    p.cyl((0, 0.345, 0), (0, 0.4, 0), 0.285, 0.285, 'soil', n=20)
    rng = np.random.default_rng(7)
    for k in range(9):                                   # foliage mound
        a = 2 * math.pi * k / 9 + rng.uniform(-0.2, 0.2)
        r = 0.16 if k % 2 else 0.08
        p.blob((r * math.cos(a), 0.55 + rng.uniform(-0.04, 0.08), r * math.sin(a)), 0.16, 'leaf', squash=0.75, sub=1, seed=k)
    for k in range(11):                                  # chrysanthemum heads
        a = 2 * math.pi * k / 11 + rng.uniform(-0.15, 0.15)
        r = rng.uniform(0.0, 0.24)
        c = (r * math.cos(a), 0.7 + rng.uniform(0.0, 0.1) - r * 0.2, r * math.sin(a))
        p.blob(c, 0.065, 'bloom', squash=0.55, sub=2, seed=100 + k)
        p.blob((c[0], c[1] + 0.03, c[2]), 0.022, 'heart', squash=0.6, sub=1, seed=200 + k)
    return p.build()


# ------------------------------------------------------------------ bake: albedo x AO into one map per piece
def bake(o, size, key):
    scn = bpy.context.scene
    scn.render.engine = 'CYCLES'
    scn.cycles.device = 'CPU'
    scn.cycles.samples = 64
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.004, area_weight=0.0, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode='OBJECT')
    ground = None
    bpy.ops.mesh.primitive_plane_add(size=40, location=(0, 0, -0.001))
    ground = bpy.context.active_object
    imgs = {}
    for kind in ('DIFFUSE', 'AO'):
        img = bpy.data.images.new(f'{key}_{kind}', size, size, alpha=False, float_buffer=True)
        imgs[kind] = img
        for m in o.data.materials:
            nt = m.node_tree
            for n in [n for n in nt.nodes if n.name == '_bake']:
                nt.nodes.remove(n)
            n = nt.nodes.new('ShaderNodeTexImage')
            n.name = '_bake'
            n.image = img
            nt.nodes.active = n
        bpy.ops.object.select_all(action='DESELECT')
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        if kind == 'DIFFUSE':
            bpy.ops.object.bake(type='DIFFUSE', pass_filter={'COLOR'}, margin=8)
        else:
            bpy.ops.object.bake(type='AO', margin=8)
    bpy.data.objects.remove(ground, do_unlink=True)
    a = np.array(imgs['DIFFUSE'].pixels[:]).reshape(size, size, 4)
    ao = np.array(imgs['AO'].pixels[:]).reshape(size, size, 4)[..., :1]
    out = a.copy()
    out[..., :3] = a[..., :3] * (0.42 + 0.58 * ao)
    # linear -> sRGB for an 8-bit PNG (Unity imports it as sRGB)
    lin = np.clip(out[..., :3], 0, 1)
    out[..., :3] = np.where(lin <= 0.0031308, lin * 12.92, 1.055 * np.power(lin, 1 / 2.4) - 0.055)
    out[..., 3] = 1.0
    final = bpy.data.images.new(f'T_SCH_PhotoStand{key}', size, size, alpha=False)
    final.pixels[:] = out.ravel()
    final.filepath_raw = str(TEX / f'T_SCH_PhotoStand{key}.png')
    final.file_format = 'PNG'
    final.save()
    # one slot, the baked map
    slot = bpy.data.materials.new(f'M_SCHPhoto_{key}')
    slot.use_nodes = True
    nt = slot.node_tree
    tex = nt.nodes.new('ShaderNodeTexImage')
    tex.image = final
    nt.links.new(tex.outputs['Color'], next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED').inputs['Base Color'])
    o.data.materials.clear()
    o.data.materials.append(slot)
    for p in o.data.polygons:
        p.material_index = 0
    return float(ao.mean())


# ------------------------------------------------------------------ main
for o in list(bpy.data.objects):
    bpy.data.objects.remove(o, do_unlink=True)
mats()
report, recipes = {}, {}
built = {'Risers': risers(), 'Banner': None, 'Tripod': tripod(), 'Pot': pot()}
print_text(M['cloth'])
built['Banner'] = banner()
if os.environ.get('PHOTO_DIAG'):
    # geometry-only QA pass (no bake): print where the plugin's checks fail, then stop
    import glob as _g
    sys.path.insert(0, sorted(_g.glob(os.path.expanduser(
        '~/.claude/plugins/cache/blender-agent-skills/blender-agent-skills/*/skills/blender-asset-qa/scripts')))[-1])
    import qa_check, types
    _src = open(qa_check.__file__).read().replace('    zf = _describe(zf_pairs)', "    print('   ZF', [(tuple(round(x, 3) for x in sum((verts[k] for k in tris[i]), Vector()) / 3), tuple(round(x, 3) for x in sum((verts[k] for k in tris[j]), Vector()) / 3)) for i, j in zf_pairs])\n    zf = _describe(zf_pairs)")
    qa_check = types.ModuleType('qa_check_diag')
    qa_check.__file__ = 'qa_check_diag'
    exec(compile(_src, 'qa_check_diag', 'exec'), qa_check.__dict__)
    from mathutils.bvhtree import BVHTree
    for key, o in built.items():
        r = qa_check.run(objects=[o.name], profile='game')
        print('[diag]', key, 'errors', r.get('errors'))
        me = o.data
        vs = [v.co.copy() for v in me.vertices]
        me.calc_loop_triangles()
        tris = [tuple(t.vertices) for t in me.loop_triangles]
        pn = [me.polygons[t.polygon_index].normal.copy() for t in me.loop_triangles]
        bvh = BVHTree.FromPolygons(vs, tris, epsilon=0.0)
        seen = set()
        for ti, t in enumerate(tris):
            a_, b_, c_ = (vs[i] for i in t)
            n = pn[ti]
            cen = (a_ + b_ + c_) / 3
            for _, _, tj, _ in [h for q in (cen, cen.lerp(a_, .6), cen.lerp(b_, .6), cen.lerp(c_, .6))
                                for h in bvh.find_nearest_range(q, 0.001)]:
                if tj is None or tj == ti or set(t) & set(tris[tj]):
                    continue
                a2, b2, c2 = (vs[i] for i in tris[tj])
                n2 = pn[tj]
                if n.dot(n2) > 0.999:
                    key2 = (round(cen.x, 2), round(cen.z, 2), round(cen.y, 2))
                    if key2 not in seen and len(seen) < 25:
                        seen.add(key2)
                        print('   zf unity(x,y,z)=', key2, 'normal', tuple(round(x, 2) for x in (n.x, n.z, n.y)))
    sys.exit(0)
for key, o in built.items():
    size, smooth, budget = PIECES[key]
    o.name = o.data.name = f'SM_SCH_PhotoStand{key}'
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
    if tris > budget:
        raise SystemExit(f'{key}: {tris} triangles > budget {budget}')
    # hide the other pieces from the bake (each piece bakes on its own, on the ground plane)
    for other in built.values():
        other.hide_render = other is not o
    ao = bake(o, size, key)
    lo = [min(v.co[i] for v in o.data.vertices) for i in range(3)]
    hi = [max(v.co[i] for v in o.data.vertices) for i in range(3)]
    report[key] = dict(tris=tris, budget=budget, texture=size, ao_mean=round(ao, 3),
                       min_m=[round(x, 3) for x in lo], max_m=[round(x, 3) for x in hi])
    recipes[f'M_SCHPhoto_{key}'] = dict(baseColorSRGB='#FFFFFF', smoothness=smooth, metallic=0, emissionMultiplier=0,
                                        baseMap=f'Textures/T_SCH_PhotoStand{key}.png')
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(PACK / f'SM_SCH_PhotoStand{key}.fbx'), use_selection=True, axis_forward='-Z',
                             axis_up='Y', apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
                             bake_space_transform=True, use_triangles=True, mesh_smooth_type='FACE', add_leaf_bones=False,
                             path_mode='STRIP', embed_textures=False, bake_anim=False)
    print('[photo_stand]', key, report[key])
for o in built.values():
    o.hide_render = False
bpy.ops.wm.save_as_mainfile(filepath=str(SRC / 'PhotoStand.blend'), compress=True)
(PACK / 'Materials.json').write_text(json.dumps({'materialRecipes': recipes}, indent=2) + '\n')
(SRC / 'BuildReport.json').write_text(json.dumps(report, indent=2) + '\n')
