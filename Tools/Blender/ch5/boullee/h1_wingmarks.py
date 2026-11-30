"""c5-look3 r3 helper (NOT a compile input): H1's wing marks (west lattice, east nested frames, crypt slits and the
crescent's stone field, north arcs) and H1@Night's soft washes.

The ONLY source of truth is Assets/_Project/Data/Styles/BoulleeRooms.json (Room_H1 / Room_H1@Night look2 + look2Lights);
the compiler and BoulleeHallWingMarksTests read only that. This script just regenerates those entries:

  python3 Tools/Blender/ch5/boullee/h1_wingmarks.py            # print the part count
  python3 Tools/Blender/ch5/boullee/h1_wingmarks.py --apply    # rewrite the two entries (run from the repo root)

then recompile those two rooms (compile_level.sh Level_C5_Monument Room_H1 Room_H1@Night). It is not in
bhash.ROOM_SCRIPTS / BoulleeLevelStyle.RoomScripts, so editing it never makes a room stale. Coordinates: H1 room local
(floor y 0, door sills y 9, walls at +-16); u along a wall from its centre.
"""
import json, math, re, sys
SILL, HALF = 9.0, 16.0
TABLET_KEY = "loggia"
NIGHT_POWER = 40.0
F0, F1 = 1.95, 3.35          # flank zone |u - c| (door surround ends at 1.52)
V0, V1 = 9.5, 14.5
def wallbox(wall, u0, u1, v0, v1, d0, d1, key, pid):
    # wall-local (u along offset axis, v up, d into room from the inner face) -> room-local box
    if wall == "South": lo, hi = [u0, v0, -HALF + d0], [u1, v1, -HALF + d1]
    elif wall == "North": lo, hi = [u0, v0, HALF - d1], [u1, v1, HALF - d0]
    elif wall == "East": lo, hi = [HALF - d1, v0, u0], [HALF - d0, v1, u1]
    else: lo, hi = [-HALF + d0, v0, u0], [-HALF + d1, v1, u1]
    r = lambda a: [round(x, 4) for x in a]
    return {"type": "box", "id": pid, "key": key, "lo": r(lo), "hi": r(hi)}
parts = []
# West: the library's oak grille, both flanks + a band over the cornice (= W1's own west door)
for s, (a, b) in (("L", (-F1, -F0)), ("R", (F0, F1))):
    parts.append({"type": "lattice", "id": f"H1Wing_W_{s}", "wall": "West", "u": [a, b], "v": [V0, V1], "cells": [3, 12]})
parts.append({"type": "lattice", "id": "H1Wing_W_Top", "wall": "West", "u": [-1.45, 1.45], "v": [12.75, V1], "cells": [8, 4]})
# East: three stone frames, one inside the other, round the real door (its surround reaches |u| 1.52, its cornice
# v 12.37 at |u| <= 0.60); legs down to the landing, stepped back outward
EAST_FRAMES = []   # (inner half-width, inner top, bar, proud)
for k, (hw, top, bar, pr) in enumerate(((1.80, 12.65, 0.20, 0.16), (2.30, 13.15, 0.20, 0.12), (2.80, 13.65, 0.20, 0.08))):
    EAST_FRAMES.append((hw, top, bar, pr))
    nm = f"H1Wing_E_F{k}"
    parts += [wallbox("East", -hw - bar, hw + bar, top, top + bar, 0.0, pr, "surround", nm + "T"),
              wallbox("East", -hw - bar, -hw, SILL, top, 0.0, pr, "surround", nm + "L"),
              wallbox("East", hw, hw + bar, SILL, top, 0.0, pr, "surround", nm + "R")]
    # a dark joint just inside each frame (the shadow line that separates the rings)
    j = 0.04
    parts += [wallbox("East", -hw, hw, top - j, top, 0.0, 0.006, "relief_field", nm + "JT"),
              wallbox("East", -hw, -hw + j, SILL, top - j, 0.0, 0.006, "relief_field", nm + "JL"),
              wallbox("East", hw - j, hw, SILL, top - j, 0.0, 0.006, "relief_field", nm + "JR")]
# Crypt (south wall, offset 11): a deep vertical slot each flank (two piers, dark back) + one over the cornice
def slot(wall, cu, v0, v1, gap, pier, d, pid):
    return [wallbox(wall, cu - gap/2 - pier, cu - gap/2, v0, v1, 0.0, d, "wall", pid + "_A"),
            wallbox(wall, cu + gap/2, cu + gap/2 + pier, v0, v1, 0.0, d, "wall", pid + "_B"),
            wallbox(wall, cu - gap/2, cu + gap/2, v0, v1, 0.0, 0.01, "case_dark_in", pid + "_K")]
DC = 11.0
# kept clear of the night-lock ticks (west of the door, 1.9-2.5 m out, v ~10.5) and the crescent over the cornice
for side, cu in (("L", DC - 3.75), ("R", DC + 2.65)):
    parts += slot("South", cu, SILL, 14.0, 0.36, 0.45, 0.16, f"H1Wing_D_{side}")
# Crypt door, crescent (NightLockMarkers: sill + 4.15 m, r 0.34): a sunk panel of darker ashlar behind it, so the moon
# glow reads against a quieter ground than the sunlit wall (r3 item 2); thin mid-tone edges, no white
MV = SILL + 4.15
MOON_FIELD = [(10.2, 12.6, 12.6, 13.2), (9.6, 12.0, 13.2, 13.8)]   # (x0, x1, v0, v1): course 21 / course 22
for i, (x0, x1, v0, v1) in enumerate(MOON_FIELD):
    assert abs(v0 / 0.6 - round(v0 / 0.6)) < 1e-6 and abs((x0 - (0.6 if round(v0 / 0.6) % 2 else 0.0)) / 1.2 - round((x0 - (0.6 if round(v0 / 0.6) % 2 else 0.0)) / 1.2)) < 1e-6
    parts.append(wallbox("South", x0, x1, v0, v1, 0.0, 0.004, TABLET_KEY, f"H1Moon_Field{i}"))
# North: two facing arcs of one great circle, "( door )", outside c5-flow's star map (x -3.00..2.65, y 10.85..15.30; its
# route's upright at x -2.95) and inside the pilasters (x -6.4 / +5.1). Butted segments + a course 3 mm behind (joints).
NR, NV, NA, NW, NN = 4.4, 12.1, math.radians(35), 0.32, 24
for sg, nm in ((1, "R"), (-1, "L")):
    for lay, (off, pr) in (("A", (0.0, 0.16)), ("B", (0.5, 0.157))):
        th = [-NA] + [t for t in (-NA + 2 * NA * (i + off) / NN for i in range(NN + 1)) if -NA + 1e-6 < t < NA - 1e-6] + [NA]
        q = [(sg * NR * math.cos(t), NV + NR * math.sin(t)) for t in th]
        x = [abs(v[0]) for v in q]
        assert min(x) - NW / 2 > 3.3 and max(x) + NW / 2 < 4.9
        parts.append({"type": "carve", "id": f"H1Wing_N_{nm}{lay}", "wall": "North", "width": NW, "proud": pr, "key": "surround",
                      "strokes": [[round(c, 4) for c in (*m, *n)] for m, n in zip(q[:-1], q[1:])]})
# night: a soft cool light over each wing mark (the hall's night bake leaves the flanks almost black)
lights = []
def wash(wall, u, power):
    k, v = 5.0, 14.0
    if wall == "South": pos, d = [u, v, -HALF + k], [0, -0.35, -1]
    elif wall == "East": pos, d = [HALF - k, v, u], [1, -0.35, 0]
    else: pos, d = [-HALF + k, v, u], [-1, -0.35, 0]
    lights.append({"pos": pos, "dir": d, "size": 4.0, "power": power, "colour": [0.62, 0.72, 1.0]})
for wall, u in (("West", 0.0), ("East", 0.0), ("South", DC - 0.5)):
    wash(wall, u, NIGHT_POWER)
if "--apply" in sys.argv:
    p = "Assets/_Project/Data/Styles/BoulleeRooms.json"
    t = open(p).read()
    for rid in ("Room_H1", "Room_H1@Night"):
        m = re.search(r'"roomId": "%s",\n' % re.escape(rid), t)
        end = t.index("\n    }", m.end())
        body = t[m.end():end]
        body = re.sub(r',\n      "look2": \[.*\]', "", body)
        body = re.sub(r',\n      "look2Lights": \[.*\]', "", body)
        body = body + ',\n      "look2": ' + json.dumps(parts)
        if rid.endswith("@Night"):
            body = body + ',\n      "look2Lights": ' + json.dumps(lights)
        t = t[:m.end()] + body + t[end:]
    open(p, "w").write(t)
    json.loads(t)
print(len(parts), "parts")
