"""Prints the palette a Boullee room compiles with (bpal.KEYS after its BoulleeRooms.json "palette" overrides), one
"key #RRGGBB" line per requested key; exit 1 naming the room on an unknown key / bad colour. No Blender needed
(BoulleePaletteTests runs it).

  python3 palette_check.py <rooms.json> <levelId> <roomId> <key> [<key> ...]
  python3 palette_check.py <rooms.json> --all          # validates every entry's palette
"""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bhash  # noqa: E402
import bpal  # noqa: E402


def entries(text):
    for o in bhash.entry_objects(text):
        e = json.loads(o)
        if "roomId" in e:
            yield e


def main(argv):
    path = argv[0]
    with open(path, encoding="utf-8") as f:
        text = f.read()
    if argv[1] == "--all":
        n = 0
        for e in entries(text):
            if "palette" in e:
                bpal.palette_overrides(e, f"{path}: {e.get('levelId')}/{e['roomId']}")
                n += 1
        print(f"ok {n}")
        return
    level, room, keys = argv[1], argv[2], argv[3:]
    entry = next((e for e in entries(text) if e.get("levelId") == level and e["roomId"] == room), {})
    bpal.apply_palette(entry, f"{path}: {level}/{room}")
    for k in keys:
        print(k, bpal.KEYS[k][1])


if __name__ == "__main__":
    try:
        main(sys.argv[1:])
    except ValueError as ex:
        print(ex, file=sys.stderr)
        sys.exit(1)
