"""C5M (W2 round 3): the boxes where the anamorph paint lands on a room's vertical faces, for BoulleeRooms.json
"paintKeep" (bshapes.library_round3: cases there keep their round-1 geometry, nothing is added there).

  python3 Tools/Blender/ch5/boullee/paint_keep.py <paint quads> <level.json> <roomId> [--margin 0.45]

<paint quads>: lines "<renderer name> ax ay az bx by bz cx cy cz dx dy dz" (world, Unity axes), dumped from a generated
scene in the Editor (every AnamorphPaint_* mesh, 4 corners per quad; the W2 round-3 dump was AgentScripts/PaintDump.cs,
§21.10). Quads on vertical faces of the room (floors and treads are never changed by round 3) are grouped by figure, by
facing and by plane (0.5 m), split where they are more than 1 m apart, and each group's box (room-local, Blender axes:
x east, y north, z up) grown by --margin along the face and 0.5 m across it is printed as JSON.
"""
import json
import sys


def main():
    a = sys.argv[1:]
    quads_path, level_path, room_id = a[0], a[1], a[2]
    margin = float(a[a.index("--margin") + 1]) if "--margin" in a else 0.45
    level = json.load(open(level_path))
    room = next(r for r in level["rooms"] if r["roomId"] == room_id)
    p, s = room["position"], room["size"]
    hx, hy, H = s["x"] / 2, s["z"] / 2, s["y"]
    groups = {}
    for line in open(quads_path):
        f = line.split()
        if len(f) != 13 or not f[0].startswith("AnamorphPaint_"):
            continue
        fig = f[0][len("AnamorphPaint_"):].split("_")[0] + "_" + f[0][len("AnamorphPaint_"):].split("_")[1]
        v = [float(x) for x in f[1:]]
        # world (Unity) -> room-local Blender
        pts = [(v[i] - p["x"], v[i + 2] - p["z"], v[i + 1] - p["y"]) for i in (0, 3, 6, 9)]
        if not all(-hx - 1 <= q[0] <= hx + 1 and -hy - 1 <= q[1] <= hy + 1 and -0.5 <= q[2] <= H + 0.5 for q in pts):
            continue
        ux, uy, uz = (pts[1][k] - pts[0][k] for k in range(3))
        vx_, vy, vz = (pts[3][k] - pts[0][k] for k in range(3))
        n = (uy * vz - uz * vy, uz * vx_ - ux * vz, ux * vy - uy * vx_)
        ln = sum(c * c for c in n) ** 0.5
        if ln < 1e-9 or abs(n[2]) / ln > 0.5:
            continue                                    # floors, treads (not changed)
        axis = 0 if abs(n[0]) > abs(n[1]) else 1
        coord = sum(q[axis] for q in pts) / 4
        key = (fig, axis, round(coord / 0.5))
        groups.setdefault(key, []).append(pts)
    boxes = []
    for (fig, axis, _), qs in sorted(groups.items()):
        # split along the face where quads are > 1 m apart (single linkage on the quads' boxes)
        items = [([min(q[k] for q in Q) for k in range(3)], [max(q[k] for q in Q) for k in range(3)]) for Q in qs]
        comps = []
        for lo, hi in items:
            hit = [c for c in comps if all(lo[k] <= c[1][k] + 1.0 and hi[k] >= c[0][k] - 1.0 for k in range(3))]
            nl, nh = lo[:], hi[:]
            for c in hit:
                nl = [min(nl[k], c[0][k]) for k in range(3)]
                nh = [max(nh[k], c[1][k]) for k in range(3)]
                comps.remove(c)
            comps.append((nl, nh))
        for lo, hi in comps:
            m = [margin, margin, margin]
            m[axis] = 0.5
            box = [round(lo[k] - m[k], 2) for k in range(3)] + [round(hi[k] + m[k], 2) for k in range(3)]
            boxes.append(box)
            print(f"# {fig} {'xy'[axis]}-face: {box}", file=sys.stderr)
    print(json.dumps(boxes))


if __name__ == "__main__":
    main()
