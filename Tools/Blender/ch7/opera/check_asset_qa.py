"""按 Opera_v1 的部件用途检查重导入的 FBX，保留插件的原始结果。"""
import argparse
import json
import sys
from pathlib import Path

import bpy

sys.path.insert(0, str(Path(__file__).resolve().parent))

from check_walkable import import_room
from geometry import xyz
from ohash import read


def check(folder, room, qa):
    import_room((folder / "Room.fbx").resolve())
    meshes = {o.name:o for o in bpy.context.scene.objects if o.type == "MESH"}
    cap = 600000 if folder.name in {"Room_FOYER", "Room_STALLS", "Room_STAGE"} else 250000
    raw = qa.run(objects=list(meshes), profile="game", eps=.001, max_tris=cap)
    tris = sum(item["tris"] for item in raw["objects"].values())
    allowed = set()
    errors = []
    for name in ("Axis_X", "Axis_Z"):
        obj = meshes[name]
        if all(abs(length-.02)<.002 for length in obj.dimensions) and raw["objects"][name]["tris"] == 12:
            allowed.add(name)
        else:
            errors.append(f"{name} 不是契约规定的 0.02 m 立方体")
    vista = meshes.get("Vista")
    if vista is not None:
        half = xyz(room["size"]) / 2
        positions = (vista.matrix_world @ v.co for v in vista.data.vertices)
        if all(abs(p.x)>=half.x-.002 or abs(p.y)>=half.y-.002 or p.z<=.002 or p.z>=2*half.z-.002
               for p in positions):
            allowed.add("Vista")
        else:
            errors.append("Vista 有顶点进入房间内部")
    expected = []
    for error in raw["errors"]:
        if any(error.startswith(f"floating/detached part in {name} (") for name in allowed):
            expected.append(error)
        else:
            errors.append(error)
    if tris > cap:
        errors.append(f"{tris} 三角面超过预算 {cap}")
    return dict(room=folder.name, pass_=not errors, errors=errors, expectedDetached=expected,
                triangles=tris, budget=cap, raw=raw)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("level", type=Path)
    parser.add_argument("folders", nargs="+", type=Path)
    parser.add_argument("--plugin-dir", required=True, type=Path)
    parser.add_argument("--out", required=True, type=Path)
    args = parser.parse_args(sys.argv[sys.argv.index("--")+1:])
    sys.path.insert(0,str(args.plugin_dir.resolve()))
    import qa_check

    rooms = {room["roomId"]:room for room in read(args.level)["rooms"]}
    results = [check(folder,rooms[folder.name],qa_check) for folder in args.folders]
    args.out.write_text(json.dumps(results,ensure_ascii=False,indent=2)+"\n")
    return all(result["pass_"] for result in results)


if __name__ == "__main__" and not main():
    sys.exit(1)
