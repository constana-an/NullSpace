"""Chalk on the classroom blackboards (chapter 4, School_v1; Issue #48): per-room text -> flat triangulated lines.

  Blender -b --factory-startup -P Tools/Blender/school/compile_school_boards.py -- [<levelId>]   (default Level_C4_School)

Reads  Tools/Blender/school/boards/<levelId>.json  (which room says what; see its "about").
Writes Assets/_Project/Art/CompiledSchool/<levelId>/_Boards/Boards.json:
  source  sha256 of the content file (LF), so Unity can tell a compiled set from an edited content file
  rooms   [{roomId, backTitle, front: [{t, cap, u, v, ink, w, v2: [x, y, ...], tri: [i, ...]}]}]
          glyph outlines in "character units": the height of 国 is 1, its bottom is y = 0 (the baseline the line is
          placed on), the line's left edge is x = 0; w = the line's width in the same units.
Same lettering as the room compiler (sfurniture.text_tris: Noto Sans SC instances, nonzero fill), but NOT one of the
room scripts: this output is outside the compiled rooms' hash, so editing the boards never makes a room stale.
Unity (Editor/SchoolBoards.cs) covers the compiled room's own chalk with a patch of the board surface and lays these
lines on it. A character the font lacks raises (sfurniture.text_tris).
"""
import hashlib
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "../../.."))
sys.path.insert(0, HERE)

import bpy  # noqa: E402

import sfurniture as F  # noqa: E402

INKS = ("chalk", "chalk_yellow", "chalk_pink", "chalk_blue")
MAX_TITLE = 1.0       # back-board title: the patch is 1.1 m wide (m)
TITLE_CAP = 0.17


def lf(path):
    with open(path, "rb") as f:
        return f.read().replace(b"\r\n", b"\n")


def line(text, bold, ref):
    """(vertices [x, y, ...], triangle indices, width) of one line in character units."""
    tris = F.text_tris(text, bold)
    if not tris:
        raise ValueError(f"no outline for {text!r}")
    y0, h = ref
    x0 = min(x for t in tris for (x, _) in t)
    x1 = max(x for t in tris for (x, _) in t)
    index, verts, out = {}, [], []
    for t in tris:
        for (x, y) in t:
            key = (round((x - x0) / h, 4), round((y - y0) / h, 4))
            i = index.get(key)
            if i is None:
                i = index[key] = len(verts) // 2
                verts.extend(key)
            out.append(i)
    return verts, out, round((x1 - x0) / h, 4)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    level = argv[0] if argv else "Level_C4_School"
    src = os.path.join(HERE, "boards", level + ".json")
    out = os.path.join(ROOT, "Assets/_Project/Art/CompiledSchool", level, "_Boards", "Boards.json")
    data = json.loads(lf(src).decode("utf-8"))
    bpy.ops.wm.read_factory_settings(use_empty=True)
    refs = {}
    for bold in (False, True):
        tris = F.text_tris("国", bold)
        ys = [y for t in tris for (_, y) in t]
        refs[bold] = (min(ys), max(ys) - min(ys))
    cache = {}

    def get(text, bold):
        if (text, bold) not in cache:
            cache[(text, bold)] = line(text, bold, refs[bold])
        return cache[(text, bold)]

    rooms, seen, total = [], set(), 0
    for r in data["rooms"]:
        rid = r["roomId"]
        if rid in seen:
            raise ValueError(f"{level}: room {rid} listed twice")
        seen.add(rid)
        front = []
        for ln in r.get("front", []):
            ink = ln.get("ink", "chalk")
            if ink not in INKS:
                raise ValueError(f"{level}/{rid}: ink {ink!r} (one of {', '.join(INKS)})")
            v2, tri, w = get(ln["t"], False)
            total += len(tri) // 3
            front.append(dict(t=ln["t"], cap=ln["cap"], u=ln["u"], v=ln["v"], ink=ink, w=w, v2=v2, tri=tri))
        entry = dict(roomId=rid, front=front)
        title = r.get("backTitle")
        if title:
            v2, tri, w = get(title, True)
            if w * TITLE_CAP > MAX_TITLE:
                raise ValueError(f"{level}/{rid}: back title {title!r} is {w * TITLE_CAP:.2f} m wide (max {MAX_TITLE} m)")
            total += len(tri) // 3
            entry["back"] = dict(t=title, cap=TITLE_CAP, ink="chalk_yellow", w=w, v2=v2, tri=tri)
        rooms.append(entry)
    os.makedirs(os.path.dirname(out), exist_ok=True)
    with open(out, "w", encoding="utf-8") as f:
        json.dump(dict(levelId=level, source=hashlib.sha256(lf(src)).hexdigest(), rooms=rooms), f,
                  ensure_ascii=False, separators=(",", ":"))
    print(f"BOARDS {out} rooms {len(rooms)} lines {len(cache)} triangles {total}")


if __name__ == "__main__":
    main()
