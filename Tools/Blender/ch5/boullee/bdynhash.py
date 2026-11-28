"""Input hash of a compiled Boullee room whose form changes at run time (pure Python, no bpy;
= BoulleeCompiledRoom.HashOf in Unity for those rooms).

A room whose BoulleeRooms.json entry has a form starting with "rt" (bdynamic.FORMS: rtScaleRoom, rtTurnCube) is
compiled by compile_dynamic_room.py; its hash = sha256(bhash.input_hash + "\\n" + dynamic version), dynamic version =
sha256 over DYN_SCRIPTS (file name + "\\n" + text (LF) + "\\n"). Every other room's hash is bhash.input_hash unchanged,
so editing the dynamic scripts stales only the rt rooms (and editing bshapes / the shared scripts stales them too).

CLI (the EditMode parity test calls it):  python3 Tools/Blender/ch5/boullee/bdynhash.py <level.json> <roomId>
"""
import hashlib
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bhash as BH  # noqa: E402

DYN_SCRIPTS = ["bdynamic.py", "bdynhash.py", "compile_dynamic_room.py"]
FORM_RX = re.compile(r'"form"\s*:\s*"(rt[A-Za-z0-9]*)"')


def dynamic_form(level_id, room_id):
    m = FORM_RX.search(BH.entry_text(level_id, room_id))
    return m.group(1) if m else None


def dyn_version():
    h = hashlib.sha256()
    for rel in DYN_SCRIPTS:
        h.update(rel.encode() + b"\n" + BH.lf(os.path.join(BH.HERE, rel)) + b"\n")
    return h.hexdigest()


def input_hash(level_json, room_id):
    base = BH.input_hash(level_json, room_id)
    if dynamic_form(BH.level_id_of(level_json), room_id) is None:
        return base
    return hashlib.sha256((base + "\n" + dyn_version()).encode()).hexdigest()


if __name__ == "__main__":
    print(input_hash(sys.argv[1], sys.argv[2]))
