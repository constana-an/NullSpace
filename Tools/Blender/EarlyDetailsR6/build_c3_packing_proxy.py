"""NULL SPACE Early details R6, chapter 3 packing corner: GRAYBOX v2 proxy only (lead review 2026-12-07: dot's v1 read
as a pull handle / trolley rod from afar and a thermos up close, because two paper rolls stood upright).

v2 composition: everything lies flat, stacked and staggered against the north face of the cupboard (Crates_X) in the
corner by the east wall, like bedding and parcels packed for a move:
  - a folded cotton quilt (navy, 56 x 42 x 15 cm, three soft fold layers visible on the room side) on the floor;
  - on it a kraft-paper parcel (38 x 27 x 12 cm, cream string tied both ways), turned 10 deg;
  - on top a smaller cream-paper parcel (26 x 19 x 8 cm, navy string, a small knot), turned the other way.
Overall about 0.56 x 0.42 x 0.36 m: a low, layered, wider-than-tall pile; no upright rod, no handle, no round knob.
Chapter-3 palette only (navy #27406F, crate kraft #D99A4E, cream #F3E6C4), flat slots, smooth normals on the soft forms.

Frame: Blender x = room x, Blender y = room z; origin = room (2.43, 0, -1.66) on the floor; cupboard north face at
local y = -0.315, east wall inner face at local x = +0.57.
Run: Blender -b --factory-startup -P Tools/Blender/EarlyDetailsR6/build_c3_packing_proxy.py
"""
from pathlib import Path
import json, math
import bpy, bmesh
from mathutils import Matrix, Vector

OUT = Path(__file__).resolve().parent / 'Production'; OUT.mkdir(exist_ok=True)
NAME = 'SM_EarlyR6Proxy_C3_PackingCorner'
PAL = {'Navy': '27406F', 'Kraft': 'D99A4E', 'Cream': 'F3E6C4'}


def lin(c): return c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4


def mat(k):
    m = bpy.data.materials.get('M_EarlyR6P_' + k) or bpy.data.materials.new('M_EarlyR6P_' + k)
    h = PAL[k]; m.diffuse_color = tuple(lin(int(h[i:i + 2], 16) / 255) for i in (0, 2, 4)) + (1,)
    return m


def rbox(name, size, center, yaw, m, bevel, segs=3, smooth=True):
    bpy.ops.mesh.primitive_cube_add(size=1)
    o = bpy.context.active_object; o.name = name
    o.scale = size; bpy.ops.object.transform_apply(scale=True)
    if bevel > 0:
        b = o.modifiers.new('b', 'BEVEL'); b.width = bevel; b.segments = segs; b.limit_method = 'NONE'
        bpy.ops.object.modifier_apply(modifier='b')
    o.rotation_euler = (0, 0, math.radians(yaw)); o.location = center
    bpy.ops.object.transform_apply(location=True, rotation=True)
    o.data.materials.append(m)
    for p in o.data.polygons: p.use_smooth = smooth
    return o


def string_bands(prefix, size, center, yaw, m):
    """Two string bands (6 mm wide, 2 mm proud) around a parcel, crossing on top, plus a flat knot."""
    sx, sy, sz = size; t = .002; w = .006; out = []
    out.append(rbox(prefix + 'BandA', (sx + 2 * t, w, sz + 2 * t), center, yaw, m, 0, smooth=False))
    out.append(rbox(prefix + 'BandB', (w, sy + 2 * t, sz + 2 * t), center, yaw, m, 0, smooth=False))
    top = Vector(center) + Vector((0, 0, sz / 2 + t + .004))
    out.append(rbox(prefix + 'Knot', (.03, .02, .008), top, yaw + 35, m, .003, 2))
    return out


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    navy, kraft, cream = mat('Navy'), mat('Kraft'), mat('Cream')
    parts = []
    # folded quilt: three fold layers, slightly offset, soft edges (touching, no gaps)
    qc = Vector((.26, -.085, 0)); qs = (.56, .42)
    for i, (dx, dy, h) in enumerate(((0, 0, .052), (-.008, .006, .050), (.004, -.004, .048))):
        z = sum((.052, .050, .048)[:i])
        parts.append(rbox(f'Quilt{i}', (qs[0] - .01 * i, qs[1] - .008 * i, h), qc + Vector((dx, dy, z + h / 2)), -2 + i,
                          navy, .022, 4))
    zq = .150
    ps = (.38, .27, .12); pc = Vector((.25, -.075, zq + ps[2] / 2))
    parts.append(rbox('ParcelKraft', ps, pc, 10, kraft, .012, 2))
    parts += string_bands('Kraft', ps, pc, 10, cream)
    ss = (.26, .19, .08); sc = Vector((.23, -.09, zq + ps[2] + .002 + ss[2] / 2))
    parts.append(rbox('ParcelCream', ss, sc, -12, cream, .01, 2))
    parts += string_bands('Cream', ss, sc, -12, navy)
    bpy.ops.object.select_all(action='DESELECT')
    for o in parts: o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    o = bpy.context.active_object; o.name = o.data.name = NAME
    lo = [min(v.co[i] for v in o.data.vertices) for i in range(3)]
    hi = [max(v.co[i] for v in o.data.vertices) for i in range(3)]
    assert abs(lo[2]) < 1e-5 and lo[1] > -.315 and hi[0] < .57, (lo, hi)
    tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
    bpy.ops.export_scene.fbx(filepath=str(OUT / (NAME + '.fbx')), use_selection=True, axis_forward='-Z', axis_up='Y',
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True,
                             use_triangles=True, mesh_smooth_type='OFF', add_leaf_bones=False, path_mode='STRIP',
                             embed_textures=False, bake_anim=False)
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT / (NAME + '.blend')), compress=True)
    print('[r6 proxy]', NAME, 'tris', tris, 'bounds', [round(x, 3) for x in lo], [round(x, 3) for x in hi])


main()
