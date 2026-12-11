#!/usr/bin/env python3
"""按 Opera_v1 冻结契约计算每间房的编译输入指纹。"""
import argparse
import hashlib
import json
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[3]
BASE = HERE.relative_to(ROOT)
SOURCE = ROOT / "Tools/Blender/ch7/OperaReference/C7_OperaReference.blend"
SCENE_DATA = "Assets/_Project/Art/Chapter7/OperaReference/SceneData.json"
TEXTURES = "Assets/_Project/Art/Chapter7/OperaReference/Textures"
SCRIPTS = ("ohash.py", "compile_level.sh", "compile_opera_room.py", "geometry.py", "interiors.py", "uv_atlas.py")


def read(path):
    return json.loads(Path(path).read_text(encoding="utf-8-sig"))


def digest(path):
    h = hashlib.sha256()   # chunked: Unity calls this with macOS's /usr/bin/python3 (3.9, no hashlib.file_digest)
    with path.open("rb") as file:
        for block in iter(lambda: file.read(1 << 20), b""):
            h.update(block)
    return h.hexdigest()


def config_path(room_id):
    return HERE / "rooms" / f"{room_id}.json"


def hashes(level, room_id=None):
    scripts = [f"script={BASE / script}:{digest(HERE / script)}" for script in SCRIPTS]
    source = f"source={digest(SOURCE)}"
    extra_digests = {}
    rooms = read(level)["rooms"]
    if room_id is not None:
        rooms = [room for room in rooms if room["roomId"] == room_id]
        if not rooms:
            raise ValueError(f"未知房间 {room_id}")
    for room in rooms:
        name = room["roomId"]
        path = config_path(name)
        config = read(path) if path.is_file() else {}
        canonical = json.dumps(room, sort_keys=True, separators=(",", ":"), ensure_ascii=True)
        lines = ["style=opera-compiled-1", f"room={canonical}",
                 f"config={digest(path) if path.is_file() else 'none'}", *scripts, source]
        sets = [f"{BASE}/sets/{name}.py" for name in config.get("sets", [])]
        for rel in sorted(set(config.get("extraSources", [])) | set(sets)):
            if rel not in extra_digests:
                extra_digests[rel] = digest(ROOT / rel)
            lines.append(f"extra={rel}:{extra_digests[rel]}")
        yield name, hashlib.sha256("\n".join(lines).encode("utf-8")).hexdigest()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("level")
    target = parser.add_mutually_exclusive_group(required=True)
    target.add_argument("room", nargs="?")
    target.add_argument("--all", action="store_true")
    args = parser.parse_args()
    for name, value in hashes(args.level, args.room):
        print(f"{name} {value}" if args.all else value)


if __name__ == "__main__":
    main()
