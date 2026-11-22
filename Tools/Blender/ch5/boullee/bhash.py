"""Input hash of a compiled Boullee room (pure Python, no bpy; = BoulleeCompiledRoom.HashOf in Unity).

hash = sha256(level JSON (CRLF -> LF) + "\\n" + roomId + "\\n" + STYLE_VERSION + "\\n" + script version + "\\n" +
data version); script version = sha256 over ROOM_SCRIPTS (file name + "\\n" + text (LF) + "\\n"); data version =
sha256 of Data/Styles/BoulleeRooms.json (LF). Textures are not hashed (they are shared, regenerated separately).

CLI (the EditMode parity test calls it):  python3 Tools/Blender/ch5/boullee/bhash.py <level.json> <roomId>
"""
import hashlib
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "../../../.."))
STYLE_VERSION = "boullee-compiled-1"     # = BoulleeLevelStyle.StyleVersion
ROOM_SCRIPTS = ["bgeom.py", "bhash.py", "bpal.py", "bshapes.py", "compile_boullee_room.py"]
ROOMS_DATA = "Assets/_Project/Data/Styles/BoulleeRooms.json"


def lf(path):
    with open(path, "rb") as f:
        return f.read().replace(b"\r\n", b"\n")


def script_version():
    h = hashlib.sha256()
    for rel in ROOM_SCRIPTS:
        h.update(rel.encode() + b"\n" + lf(os.path.join(HERE, rel)) + b"\n")
    return h.hexdigest()


def data_version():
    path = os.path.join(ROOT, ROOMS_DATA)
    return hashlib.sha256(lf(path) if os.path.exists(path) else b"").hexdigest()


def input_hash(level_json, room_id):
    h = hashlib.sha256()
    h.update(lf(level_json) + b"\n" + room_id.encode() + b"\n" + STYLE_VERSION.encode() + b"\n" +
             script_version().encode() + b"\n" + data_version().encode())
    return h.hexdigest()


if __name__ == "__main__":
    print(input_hash(sys.argv[1], sys.argv[2]))
