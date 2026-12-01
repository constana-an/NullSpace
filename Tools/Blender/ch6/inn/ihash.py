"""Input hash of a compiled SnowInn_v1 room / exterior (pure Python; = SnowInnCompiledRoom.HashOf in Unity).

hash = sha256(level JSON (CRLF -> LF) + "\\n" + roomId + "\\n" + STYLE_VERSION + "\\n" + script version), script version
= sha256 over the scripts (file name + "\\n" + text (LF) + "\\n"). The exterior uses roomId "Exterior".

CLI:  python3 Tools/Blender/ch6/inn/ihash.py <level.json> <roomId>
"""
import hashlib
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
STYLE_VERSION = "snowinn-compiled-1"     # = SnowInnLevelStyle.StyleVersion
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


def input_hash(level_json, room_id):
    scripts = EXTERIOR_SCRIPTS if room_id == "Exterior" else ROOM_SCRIPTS
    h = hashlib.sha256()
    h.update(lf(level_json) + b"\n" + room_id.encode() + b"\n" + STYLE_VERSION.encode() + b"\n" +
             script_version(scripts).encode())
    return h.hexdigest()


if __name__ == "__main__":
    print(input_hash(sys.argv[1], sys.argv[2]))
