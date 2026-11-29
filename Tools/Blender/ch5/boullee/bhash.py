"""Input hash of a compiled Boullee room (pure Python, no bpy; = BoulleeCompiledRoom.HashOf in Unity).

hash = sha256(level JSON (CRLF -> LF) + "\\n" + roomId + "\\n" + STYLE_VERSION + "\\n" + script version + "\\n" +
data version); script version = sha256 over ROOM_SCRIPTS (file name + "\\n" + text (LF) + "\\n"); data version =
sha256 of THIS room's entry in Data/Styles/BoulleeRooms.json (its text from "{" to the matching "}", LF; empty when
the room has no entry), so editing one room's entry leaves the other rooms fresh (2026-11-26; the compiler reads only
the room's own entry). The entry is found by scanning the "rooms" array's objects (string-aware brace matching) and
reading the first "levelId" / "roomId" string in each. Textures are not hashed (shared, regenerated separately).

CLI (the EditMode parity test calls it):  python3 Tools/Blender/ch5/boullee/bhash.py <level.json> <roomId>
"""
import hashlib
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "../../../.."))
STYLE_VERSION = "boullee-compiled-1"     # = BoulleeLevelStyle.StyleVersion
ROOM_SCRIPTS = ["bgeom.py", "bhash.py", "blook2.py", "bpal.py", "bshapes.py", "compile_boullee_room.py"]
ROOMS_DATA = "Assets/_Project/Data/Styles/BoulleeRooms.json"


def lf(path):
    with open(path, "rb") as f:
        return f.read().replace(b"\r\n", b"\n")


def script_version():
    h = hashlib.sha256()
    for rel in ROOM_SCRIPTS:
        h.update(rel.encode() + b"\n" + lf(os.path.join(HERE, rel)) + b"\n")
    return h.hexdigest()


_ID = {k: re.compile(r'"%s"\s*:\s*"([^"]*)"' % k) for k in ("levelId", "roomId")}


def entry_objects(text):
    """The text of each object at depth 2 (root object > "rooms" array > entry), string-aware."""
    out, depth, start, in_str, esc = [], 0, -1, False, False
    for i, ch in enumerate(text):
        if in_str:
            if esc:
                esc = False
            elif ch == "\\":
                esc = True
            elif ch == '"':
                in_str = False
            continue
        if ch == '"':
            in_str = True
        elif ch in "{[":
            if ch == "{" and depth == 2:
                start = i
            depth += 1
        elif ch in "}]":
            depth -= 1
            if ch == "}" and depth == 2 and start >= 0:
                out.append(text[start:i + 1])
                start = -1
    return out


def entry_text(level_id, room_id):
    path = os.path.join(ROOT, ROOMS_DATA)
    if not os.path.exists(path):
        return ""
    for obj in entry_objects(lf(path).decode("utf-8")):
        lv, rm = _ID["levelId"].search(obj), _ID["roomId"].search(obj)
        if lv and rm and lv.group(1) == level_id and rm.group(1) == room_id:
            return obj
    return ""


def data_version(level_id, room_id):
    return hashlib.sha256(entry_text(level_id, room_id).encode("utf-8")).hexdigest()


def level_id_of(level_json):
    return os.path.splitext(os.path.basename(level_json))[0]


def input_hash(level_json, room_id):
    h = hashlib.sha256()
    h.update(lf(level_json) + b"\n" + room_id.encode() + b"\n" + STYLE_VERSION.encode() + b"\n" +
             script_version().encode() + b"\n" + data_version(level_id_of(level_json), room_id).encode())
    return h.hexdigest()


if __name__ == "__main__":
    print(input_hash(sys.argv[1], sys.argv[2]))
