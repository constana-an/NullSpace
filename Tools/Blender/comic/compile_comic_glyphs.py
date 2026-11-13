"""Bold glyph set for chapter 3 comic plates (door nameplates, EXIT), from a system font (Arial Bold, macOS).

  Blender -b --factory-startup -P Tools/Blender/comic/compile_comic_glyphs.py -- [<out.json>]
        (default Assets/_Project/Art/CompiledComic/_Glyphs/ComicGlyphs.json)

Writes flat triangulated outlines, not the font: per character the advance and a triangle list in em units scaled so
the cap height of 'H' is 1 (x right, y up, baseline y = 0). Unity's ComicGlyphText (Scripts/Rendering) lays them out
as a mesh that follows the TextMesh it replaces (the link line of a nameplate changes at runtime).
'→' and '—' are drawn here (Arial Bold has no arrow).
"""
import json
import os
import sys

import bpy

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../.."))
FONT = "/System/Library/Fonts/Supplemental/Arial Bold.ttf"
CHARS = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-"


def glyph(font, ch):
    cu = bpy.data.curves.new("g", "FONT")
    cu.body = ch
    cu.font = font
    cu.size = 1.0
    cu.fill_mode = "FRONT"
    cu.resolution_u = 6
    ob = bpy.data.objects.new("g", cu)
    bpy.context.scene.collection.objects.link(ob)
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    me.calc_loop_triangles()
    verts = [(v.co.x, v.co.y) for v in me.vertices]
    tris = [i for t in me.loop_triangles for i in t.vertices]
    # spacing from the outline's bounds (caps and figures only): 0.07 cap heights each side
    x0 = min(x for x, _ in verts)
    x1 = max(x for x, _ in verts)
    verts = [(x - x0 + 0.07 * cap_ref(font), y) for x, y in verts]
    adv = (x1 - x0) + 0.14 * cap_ref(font)
    bpy.data.objects.remove(ob)
    return verts, tris, adv


_CAP = {}


def cap_ref(font):
    return _CAP.get("cap", 0.0)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out = os.path.abspath(argv[0]) if argv else os.path.join(ROOT, "Assets/_Project/Art/CompiledComic/_Glyphs/ComicGlyphs.json")
    os.makedirs(os.path.dirname(out), exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    font = bpy.data.fonts.load(FONT)
    hv, _, _ = glyph(font, "H")
    cap = max(y for _, y in hv)
    _CAP["cap"] = cap
    data = []
    for ch in CHARS:
        v, t, adv = glyph(font, ch)
        data.append(dict(c=ch, adv=round(adv / cap, 4), v=[round(c / cap, 4) for xy in v for c in xy], t=t))
    # drawn glyphs (cap-height units): em dash and a right arrow
    w = 1.1
    data.append(dict(c="—", adv=w + 0.12, v=[0.06, 0.36, w + 0.06, 0.36, w + 0.06, 0.58, 0.06, 0.58], t=[0, 1, 2, 0, 2, 3]))
    a = [(0.06, 0.38), (0.72, 0.38), (0.72, 0.12), (1.18, 0.5), (0.72, 0.88), (0.72, 0.62), (0.06, 0.62)]
    data.append(dict(c="→", adv=1.3, v=[c for xy in a for c in xy], t=[0, 1, 5, 0, 5, 6, 2, 3, 4]))
    space = next(d["adv"] for d in data if d["c"] == "I") * 0.9
    with open(out, "w") as f:
        json.dump(dict(font=os.path.basename(FONT), capHeight=1.0, space=round(space, 4), glyphs=data), f, separators=(",", ":"))
    print("GLYPHS", out, len(data))


main()
