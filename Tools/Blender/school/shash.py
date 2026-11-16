"""Input hashes of compiled school rooms / the exterior (pure Python, no bpy; = SchoolCompiledRoom.HashOf in Unity).

hash = sha256(level JSON (CRLF -> LF) + "\\n" + roomId + "\\n" + STYLE_VERSION + "\\n" + script version), script version =
sha256 over the listed scripts (file name + "\\n" + text (LF) + "\\n"). The exterior uses roomId "Exterior".

CLI (the EditMode parity test calls it):  python3 Tools/Blender/school/shash.py <level.json> <roomId | Exterior>
"""
import hashlib
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
STYLE_VERSION = "school-compiled-1"     # = SchoolLevelStyle.StyleVersion
ROOM_SCRIPTS = ["school/compile_school_room.py", "school/sfurniture.py", "school/sgeom.py", "school/shash.py",
                "school/slayout.py", "school/smodels.py", "school/spalette.py"]
# data the compiled rooms read besides the level JSON (facings, board walls, slogans); hashed like a script.
# The lettering SOURCES (LocalFonts/) are not hashed: the texts are (in the scripts and this manifest), so machines
# without LocalFonts can still validate committed assets.
FURNITURE_MANIFEST = "Documentation/GDD/c4/Furniture_v0.1.json"
EXTERIOR_SCRIPTS = ["school/compile_school_exterior.py"] + ROOM_SCRIPTS


def lf(path):
    with open(path, "rb") as f:
        return f.read().replace(b"\r\n", b"\n")


def script_version(scripts):
    h = hashlib.sha256()
    for rel in scripts:
        h.update(os.path.basename(rel).encode() + b"\n" + lf(os.path.join(HERE, "..", rel)) + b"\n")
    return h.hexdigest()


def data_version():
    """sha256 of the furniture manifest (LF), or of the empty string when it does not exist."""
    path = os.path.join(HERE, "../../..", FURNITURE_MANIFEST)
    return hashlib.sha256(lf(path) if os.path.exists(path) else b"").hexdigest()


def input_hash(level_json, room_id):
    scripts = EXTERIOR_SCRIPTS if room_id == "Exterior" else ROOM_SCRIPTS
    h = hashlib.sha256()
    h.update(lf(level_json) + b"\n" + room_id.encode() + b"\n" + STYLE_VERSION.encode() + b"\n" +
             script_version(scripts).encode() + b"\n" + data_version().encode())
    return h.hexdigest()


if __name__ == "__main__":
    print(input_hash(sys.argv[1], sys.argv[2]))
