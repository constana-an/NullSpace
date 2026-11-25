"""Collision for a dome hall's round plinth wall, expressed as level-JSON Block fixtures (pure Python, no bpy).

The level JSON only has axis-aligned Block fixtures, so the circle r = floorRadius is approximated from inside: strips
(along x near the north / south axis, along z near east / west) each run from the circle to the room wall, and each
strip starts where the circle is nearest the centre over its width. The walkable region is therefore a staircase
polygon inscribed in the circle (every corner on it): the player can never stand inside the drawn stone, at worst he
stops up to `--dev` metres short of it. The north bay (|x| < bayWidth / 2) is left open; its side faces are exact.

  python3 Tools/Blender/ch5/boullee/plinth_blocks.py <level.json> <roomId> [--radius 10] [--bay 10] [--dev 0.25]
rewrites that room's fixtures whose id starts with "Plinth_" (other fixtures are kept).
"""
import json
import math
import sys


def strips(r, dev):
    """Breakpoints 0 = x0 < ... < r/sqrt2 so that the circle drops at most dev over each strip."""
    end = r / math.sqrt(2)
    xs = [0.0]
    while xs[-1] < end - 1e-9:
        x0 = xs[-1]
        z0 = math.sqrt(r * r - x0 * x0)
        # largest x1 with z(x0) - z(x1) <= dev
        z1 = z0 - dev
        x1 = math.sqrt(max(0.0, r * r - z1 * z1))
        xs.append(min(end, max(x1, x0 + 0.05)))
    return xs


def blocks(r, half_x, half_z, height, bay_half, dev):
    zc = lambda x: math.sqrt(max(0.0, r * r - x * x))
    xs = strips(r, dev)
    if bay_half > 0:
        xs = sorted(set([x for x in xs if abs(x - bay_half) > 0.08] + [bay_half]))
    out = []

    def add(x0, x1, z0, z1):
        out.append(dict(center=((x0 + x1) / 2, height / 2, (z0 + z1) / 2), size=(x1 - x0, height, z1 - z0)))

    for i in range(len(xs) - 1):
        a, b = xs[i], xs[i + 1]
        zin = zc(b)
        for sx in (-1, 1):
            # north (+z) strips, skipped inside the bay; south (-z) strips
            if not (b <= bay_half + 1e-6):
                add(*sorted((sx * a, sx * b)), zin, half_z)
            add(*sorted((sx * a, sx * b)), -half_z, -zin)
        # east / west: the same strips with x and z swapped
        for sz in (-1, 1):
            add(zin, half_x, *sorted((sz * a, sz * b)))
            add(-half_x, -zin, *sorted((sz * a, sz * b)))
    d = xs[-1]       # = r / sqrt 2: the four corner squares beyond both strip families
    for sx in (-1, 1):
        for sz in (-1, 1):
            add(*sorted((sx * d, sx * half_x)), *sorted((sz * d, sz * half_z)))
    return out


def main():
    argv = sys.argv[1:]
    path, room_id = argv[0], argv[1]
    opt = lambda k, d: float(argv[argv.index(k) + 1]) if k in argv else d
    r, bay, dev = opt("--radius", 10.0), opt("--bay", 10.0), opt("--dev", 0.25)
    with open(path, encoding="utf-8") as f:
        level = json.load(f)
    room = next(x for x in level["rooms"] if x["roomId"] == room_id)
    # 1 mm inside the walls / under the top: rounded centres and sizes must stay inside the room (validation)
    hx, hz, h = room["size"]["x"] / 2 - 0.001, room["size"]["z"] / 2 - 0.001, room["size"]["y"] - 0.002
    bl = blocks(r, hx, hz, h, bay / 2, dev)
    fixtures = [f for f in room.get("fixtures", []) if not f["id"].startswith("Plinth_")]
    for i, b in enumerate(bl):
        c, s = b["center"], b["size"]
        fixtures.append({"id": f"Plinth_{i:03d}", "type": "Block",
                         "center": {"x": round(c[0], 4), "y": round(c[1] + 0.001, 4), "z": round(c[2], 4)},
                         "size": {"x": math.floor(s[0] * 1e4) / 1e4, "y": math.floor(s[1] * 1e4) / 1e4, "z": math.floor(s[2] * 1e4) / 1e4}})
    room["fixtures"] = fixtures
    with open(path, "w", encoding="utf-8") as f:
        json.dump(level, f, indent=2)
        f.write("\n")
    # self-check: every block corner nearest the centre lies on or inside the circle (inscribed walkable region)
    worst = 0.0
    for b in bl:
        c, s = b["center"], b["size"]
        nx = max(abs(c[0]) - s[0] / 2, 0.0) if abs(c[0]) > s[0] / 2 else 0.0
        nz = max(abs(c[2]) - s[2] / 2, 0.0) if abs(c[2]) > s[2] / 2 else 0.0
        worst = max(worst, math.hypot(nx, nz) - r)
    print(f"{room_id}: {len(bl)} plinth blocks, nearest corner beyond the circle by {worst:.4f} m (<= 0 means inscribed)")


if __name__ == "__main__":
    main()
