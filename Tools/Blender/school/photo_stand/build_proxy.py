"""Chapter 4 (School) playground goal: graduation-photo stand, GRAYBOX proxies (lead brief 2026-12-08,
Documentation/ArtBible/briefs/C4_PhotoStand.md). Composition / silhouette / colour only; finals replace these.

  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 \
      --python Tools/Blender/school/photo_stand/build_proxy.py -- <out dir>

One FBX per piece, origin = bottom centre of its footprint (the ArtParts row places it in Room_YARD).
Unity axes in the comments: +X east, +Z north (Blender +Y), up = Blender +Z.
  Risers  three aluminium tiers 7.2 m wide, 0.6 m deep, 0.3 m rise (walkable, step <= 0.3 m); the back (top tier) north.
  Banner  two white poles and a red cloth band behind the top tier (blank: text at run time, UiText).
  Tripod  photographer's camera on a tripod, lens to the north (toward the stand).
  Pot     a flower pot for each end of the stand.
"""
import json, math, sys
from pathlib import Path
import bpy, bmesh

out = Path(sys.argv[sys.argv.index('--') + 1]).resolve()
out.mkdir(parents=True, exist_ok=True)

HEX = {
    'tread': '#C9CCD0', 'riser': '#97A0AA', 'edge': '#3B4550',
    'cloth': '#B8322A', 'band': '#E8C25A', 'pole': '#E7E2D6',
    'tripod': '#2A2D33', 'body': '#1E2024', 'lens': '#3B4048',
    'pot': '#B5653E', 'leaf': '#5E8A3A', 'bloom': '#D9A23A',
}


def srgb2lin(x):
    return x / 12.92 if x <= .04045 else ((x + .055) / 1.055) ** 2.4


def mat(k):
    tag = 'M_SCHPhoto_' + k
    m = bpy.data.materials.get(tag)
    if m is None:
        h = HEX[k]
        rgb = tuple(srgb2lin(int(h[i:i + 2], 16) / 255) for i in (1, 3, 5))
        m = bpy.data.materials.new(tag)
        m.diffuse_color = (*rgb, 1)
        m.use_nodes = True
        p = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
        p.inputs['Base Color'].default_value = (*rgb, 1)
        p.inputs['Roughness'].default_value = .8
    return m


def box(parts, lo, hi, key):
    """Axis box from Unity-style (x, y, z) corners: y up, z north."""
    parts.append((lo, hi, key))


def build(name, parts):
    bm = bmesh.new()
    keys = []
    for lo, hi, key in parts:
        # Unity (x, y, z) -> Blender (x, z_north = y_b, up = z_b)
        x0, y0, z0 = lo
        x1, y1, z1 = hi
        r = bmesh.ops.create_cube(bm, size=1.0)
        for v in r['verts']:
            v.co.x = x0 + (v.co.x + .5) * (x1 - x0)
            v.co.y = z0 + (v.co.y + .5) * (z1 - z0)
            v.co.z = y0 + (v.co.z + .5) * (y1 - y0)
        keys += [key] * 6
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    for k in dict.fromkeys(keys):
        o.data.materials.append(mat(k))
    for p, k in zip(o.data.polygons, keys):
        p.material_index = o.data.materials.find(mat(k).name)
    return o


def risers():
    p = []
    w, d, rise = 7.2, 0.6, 0.3
    for i in range(3):
        z0 = -0.9 + i * d                       # front (south) at z = -0.9, back at +0.9
        top = rise * (i + 1)
        box(p, (-w / 2, 0, z0), (w / 2, top - 0.03, -0.9 + 3 * d), 'riser')     # the tier body to the back
        box(p, (-w / 2, top - 0.03, z0), (w / 2, top, z0 + d), 'tread')          # tread
        box(p, (-w / 2, top - 0.05, z0 - 0.005), (w / 2, top, z0 + 0.03), 'edge')  # nosing
    for s in (-1, 1):                                                            # end frames
        box(p, (s * w / 2 - (0.04 if s > 0 else 0), 0, -0.9), (s * w / 2 + (0.0 if s > 0 else 0.04), 0.9, 0.9), 'edge')
    return p


def banner():
    p = []
    half = 3.4
    for s in (-1, 1):
        box(p, (s * half - 0.04, 0, -0.04), (s * half + 0.04, 3.6, 0.04), 'pole')
    box(p, (-half, 2.7, -0.015), (half, 3.5, 0.015), 'cloth')
    box(p, (-half * 0.62, 2.86, -0.02), (half * 0.62, 3.34, 0.02), 'band')     # the blank text field (both faces)
    box(p, (-half, 3.48, -0.03), (half, 3.53, 0.03), 'pole')                    # top rail
    return p


def tripod():
    p = []
    h = 1.45
    for a in (90, 210, 330):                       # three legs as slim boxes splayed in plan (graybox)
        x, z = 0.35 * math.cos(math.radians(a)), 0.35 * math.sin(math.radians(a))
        box(p, (x - 0.02, 0, z - 0.02), (x + 0.02, 0.06, z + 0.02), 'tripod')   # feet
        box(p, (x * 0.5 - 0.015, 0.05, z * 0.5 - 0.015), (x * 0.5 + 0.015, h - 0.15, z * 0.5 + 0.015), 'tripod')
    box(p, (-0.03, 0.3, -0.03), (0.03, h - 0.1, 0.03), 'tripod')                # centre column
    box(p, (-0.07, h - 0.12, -0.07), (0.07, h - 0.08, 0.07), 'tripod')          # head
    box(p, (-0.12, h - 0.08, -0.1), (0.12, h + 0.12, 0.08), 'body')             # camera body
    box(p, (-0.05, h - 0.03, 0.08), (0.05, h + 0.07, 0.24), 'lens')             # lens to +z (north)
    box(p, (-0.04, h + 0.12, -0.05), (0.04, h + 0.16, 0.02), 'body')            # flash shoe
    return p


def pot():
    p = []
    box(p, (-0.28, 0, -0.28), (0.28, 0.45, 0.28), 'pot')
    box(p, (-0.34, 0.45, -0.34), (0.34, 0.95, 0.34), 'leaf')
    for x, z in ((-0.15, -0.12), (0.14, 0.1), (0.02, -0.2), (-0.1, 0.18)):
        box(p, (x - 0.07, 0.9, z - 0.07), (x + 0.07, 1.02, z + 0.07), 'bloom')
    return p


report = {}
for key, parts in (('Risers', risers()), ('Banner', banner()), ('Tripod', tripod()), ('Pot', pot())):
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    tag = 'SM_SCH_Proxy_PhotoStand' + key
    o = build(tag, parts)
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    report[key] = dict(tris=len(o.data.polygons) * 2, slots=[m.name for m in o.data.materials])
    bpy.ops.export_scene.fbx(filepath=str(out / (tag + '.fbx')), use_selection=True, axis_forward='-Z', axis_up='Y',
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True,
                             use_triangles=True, mesh_smooth_type='FACE', add_leaf_bones=False, path_mode='STRIP',
                             embed_textures=False, bake_anim=False)
    print('[photo_stand]', key, report[key])
(out / 'ProxyReport.json').write_text(json.dumps(report, indent=2) + '\n')
