"""Input hash of a compiled SnowInn_v1 room / exterior (pure Python; = SnowInnCompiledRoom.HashOf in Unity).

hash = sha256(level JSON (CRLF -> LF) + "\\n" + roomId + "\\n" + STYLE_VERSION + "\\n" + script version), script version
= sha256 over the scripts (file name + "\\n" + text (LF) + "\\n"). The exterior uses roomId "Exterior".

CLI:  python3 Tools/Blender/ch6/inn/ihash.py <level.json> <roomId>
"""
import hashlib
import json
from decimal import Decimal
import os
import sys
from pathlib import Path
import re

HERE = os.path.dirname(os.path.abspath(__file__))
STYLE_VERSION = "snowinn-compiled-1"     # = SnowInnLevelStyle.StyleVersion
DRESSING_FILE = "../../../../Assets/_Project/Data/Styles/SnowInnDressing.json"
ROOM_SCRIPTS = ["igeom.py", "ihash.py", "ipal.py", "iparts.py", "compile_inn_room.py"]          # = SnowInnLevelStyle.RoomScripts
EXTERIOR_SCRIPTS = ["igeom.py", "ihash.py", "ipal.py", "iparts.py", "compile_inn_exterior.py"]  # = SnowInnLevelStyle.ExteriorScripts


def lf(path):
    with open(path, "rb") as f:
        return f.read().replace(b"\r\n", b"\n")


def script_version(scripts):
    h = hashlib.sha256()
    for rel in scripts:
        h.update(os.path.basename(rel).encode() + b"\n" + lf(os.path.join(HERE, rel)) + b"\n")
    return h.hexdigest()


def dressing_for_room(level_id, room_id):
    path = os.path.join(HERE, DRESSING_FILE)
    if not os.path.isfile(path):
        return {}
    with open(path, encoding="utf-8-sig") as f:
        return json.load(f, parse_float=Decimal).get("levels", {}).get(level_id, {}).get(room_id, {})


def canonical_json(value):
    """Compact, ordinally keyed JSON with stable decimal notation and ASCII escapes."""
    if isinstance(value, dict):
        return "{" + ",".join(canonical_json(k) + ":" + canonical_json(value[k])
                              for k in sorted(value, key=lambda k: k.encode("utf-16-be"))) + "}"
    if isinstance(value, list):
        return "[" + ",".join(map(canonical_json, value)) + "]"
    if isinstance(value, Decimal):
        if not value:
            return "0"
        text = format(value, "f")
        return text.rstrip("0").rstrip(".") if "." in text else text
    return json.dumps(value, ensure_ascii=True, separators=(",", ":"), allow_nan=False)


def prop_path(rel):
    if not isinstance(rel, str) or re.fullmatch(r"props/[A-Za-z0-9_-]+\.blend", rel) is None:
        raise ValueError(f"Invalid room prop source: {rel!r}")
    return Path(HERE) / rel


def prop_hashes(dressing):
    paths = {entry["source"] for entry in (dressing or {}).get("props", []) if "source" in entry}
    for rel in sorted(paths):
        path = prop_path(rel)
        with path.open("rb") as f:
            digest = hashlib.sha256()
            for block in iter(lambda: f.read(256*1024), b""):
                digest.update(block)
        yield rel, digest.hexdigest()


def input_hash(level_json, room_id):
    scripts = EXTERIOR_SCRIPTS if room_id == "Exterior" else ROOM_SCRIPTS
    h = hashlib.sha256()
    h.update(lf(level_json) + b"\n" + room_id.encode() + b"\n" + STYLE_VERSION.encode() + b"\n" +
             script_version(scripts).encode())
    if room_id != "Exterior":
        level_id = json.loads(lf(level_json))["levelId"]
        dressing = dressing_for_room(level_id, room_id)
        h.update(b"\n" + canonical_json(dressing).encode("ascii"))
        for prop, digest in prop_hashes(dressing):
            h.update(b"\n" + prop.encode("ascii") + b"\t" + digest.encode("ascii"))
    return h.hexdigest()


if __name__ == "__main__":
    print(input_hash(sys.argv[1], sys.argv[2]))
