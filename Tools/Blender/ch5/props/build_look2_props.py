"""C5M look pass 2 (c5-look2, 2026-11-29): the tomb stone's marks (Box_D, D3 -> D2: Playtest look2 item 6).

The movable stone is a gameplay box (its collider and renderer stay as they are); this builds only the marks that sit
on its faces, as one prop the style parents to the box (no collider):
  * two chisel grooves running in the push direction (+x, D3's east passage): across the top and down both x faces;
    they line up with the scrape marks D3's compiled shell draws on the passage's threshold (BoulleeRooms.json
    Room_D3 look2 floorMarks at z = 0.2 / 0.8 = the box's centre z 0.5 -/+ GROOVE_Z)
  * one off-centre bronze stud near a top corner, a boss on a washer, so the stone that blocks D2's light slit reads as
    the same stone that stood in D3
Prop space: origin = the box's bottom centre, Blender x = Unity x, Blender y = Unity z, z up; SIZE = Box_D's 1.4 m.
Vertex layout and shader as build_props.py (SHD_Boullee_Prop: STONE 4 / METAL 5, ambient occlusion in UV1).

  Blender -b --factory-startup -P Tools/Blender/ch5/props/build_look2_props.py -- [--out Assets/_Project/Art/Models/Ch5/Look2]
"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_props as BP  # noqa: E402
import bpy  # noqa: E402
from mathutils import Vector as V  # noqa: E402

SIZE = 1.4
GROOVE_Z = 0.3          # grooves at Unity z = -/+ 0.3 from the box centre
GROOVE_W, GROOVE_D = 0.055, 0.012
STUD = (0.42, -0.36)    # Unity (x, z) on the top face: off centre, near the +x / -z corner (the push face's left)
LIFT = 0.0015           # overlay faces sit this far off the box's own faces

BP.P.KEYS.update({
    "l2_groove": (BP.P.TEX["Smooth"], "#5E5A53", 0.6),       # the cut: the stone's own colour in shadow
    "l2_groove_lip": (BP.P.TEX["Smooth"], "#CBC6BC", 0.6),   # the chisel's bright arris along each side
})


def groove_strip(buf, a, b, n, side, w, d):
    """A groove along a -> b on a face with outward normal n: a dark floor (lowered by d, drawn LIFT proud of the face so
    it overlays the box) and two narrow bright lips on its edges (the arrises catch the light)."""
    a, b, n, side = V(a), V(b), V(n), V(side)
    off = n * LIFT
    s = side * (w / 2)
    lip = side * 0.008
    buf.poly([a - s + off, b - s + off, b + s + off, a + s + off], "l2_groove", [(0, 0), ((b - a).length / 0.6, 0),
             ((b - a).length / 0.6, w / 0.6), (0, w / 0.6)], tuple(n), BP.STONE)
    for sg in (-1, 1):
        e0 = a + s * sg
        buf.poly([e0 + off * 1.3, b + s * sg + off * 1.3, b + s * sg + lip * sg + off * 1.3, e0 + lip * sg + off * 1.3],
                 "l2_groove_lip", [(0, 0), (1, 0), (1, 0.02), (0, 0.02)], tuple(n), BP.STONE)


def build_marks():
    h = SIZE / 2
    marks = BP.TBuf("TombMarks")
    for gz in (-GROOVE_Z, GROOVE_Z):
        y = gz                                    # Unity z -> Blender y
        # top face, x from -h to +h
        groove_strip(marks, (-h, y, SIZE), (h, y, SIZE), (0, 0, 1), (0, 1, 0), GROOVE_W, GROOVE_D)
        # down both x faces to 0.25 m over the floor (where a drag rope would sit)
        for sx in (-1, 1):
            groove_strip(marks, (sx * h, y, SIZE), (sx * h, y, 0.25), (sx, 0, 0), (0, 1, 0), GROOVE_W, GROOVE_D)
    stud = BP.TBuf("TombStud")
    sx, sz = STUD
    BP.at(stud, BP.tr(sx, sz, SIZE))
    BP.cyl(stud, 0.11, 0.0, 0.012, "p_bronze_dark", n=32, mode=BP.METAL)          # washer
    BP.lathe(stud, [(0.065, 0.012, 0.062, 0.03, "p_bronze", -1, 0),                # boss: a low dome
                    (0.062, 0.03, 0.045, 0.05, "p_bronze", -1, 0),
                    (0.045, 0.05, 0.0, 0.058, "p_bronze", -1, 0)], n=32, mode=BP.METAL)
    return [BP.make(marks), BP.make(stud)]


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out = os.path.abspath(argv[argv.index("--out") + 1]) if "--out" in argv else os.path.join(BP.ROOT, "Assets/_Project/Art/Models/Ch5/Look2")
    os.makedirs(out, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    BP.clear_scene()
    objs = build_marks()
    # occluders: the stone itself and the floor (the grooves' lips and the stud's foot darken where they meet)
    me = bpy.data.meshes.new("Stone")
    h = SIZE / 2
    vs = [(x, y, z) for z in (0, SIZE) for y in (-h, h) for x in (-h, h)]
    fs = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
    me.from_pydata(vs, [], fs)
    stone = bpy.data.objects.new("Stone", me)
    bpy.context.scene.collection.objects.link(stone)
    ground = BP.ground(z=0.0)
    BP.bake_ao(objs, [stone, ground], 256, 0.4)
    bpy.data.objects.remove(stone)
    bpy.data.objects.remove(ground)
    for ob in objs:
        ob.data.materials.append(bpy.data.materials.get("MAT_Boullee_Prop") or bpy.data.materials.new("MAT_Boullee_Prop"))
    BP.export("SM_Ch5_TombMarks_140", objs, out)
    tris = {ob.name: BP.triangles(ob) for ob in objs}
    with open(os.path.join(out, "look2_props_manifest.json"), "w") as f:
        json.dump({"source": "Tools/Blender/ch5/props/build_look2_props.py", "props": [
            {"name": "SM_Ch5_TombMarks_140", "size": SIZE, "grooveZ": GROOVE_Z, "stud": {"x": STUD[0], "z": STUD[1]},
             "triangles": tris}]}, f, indent=1)
    print("EXPORTED SM_Ch5_TombMarks_140", json.dumps(tris))


if __name__ == "__main__":
    main()
