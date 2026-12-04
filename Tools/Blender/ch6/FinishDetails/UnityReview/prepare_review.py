import argparse
import copy
import json
from pathlib import Path
import shutil
import sys

parser = argparse.ArgumentParser(description="Prepare an isolated Unity project for chapter 6 art review.")
parser.add_argument("source", type=Path)
parser.add_argument("project", type=Path)
args = parser.parse_args()
source, project = args.source.resolve(), args.project.resolve()
if source == project or (project / ".git").exists():
    parser.error("Use a separate project copy without Git metadata.")
if not (project / "Assets/_Project/Data/Levels").is_dir():
    parser.error("The project must contain a copy of the NullSpace Unity project.")
sys.path.insert(0, str(source / "Tools/LevelSolver/c6_snowinn"))
import act3_dawn as dawn

draft = dawn.water_level()
draft["levelId"] = "Sandbox_SnowInn_LandmarkReview"
draft["objectTraversal"] = True

draft["playerSpawn"] = {"position": dawn.V(-.92, 0, -44.31), "yawDegrees": 0}
for original in (dawn.a1.GATE, dawn.a1.YARD, dawn.a1.HALL, dawn.a1.LANE):
    room = copy.deepcopy(original)
    if room["roomId"] == "Room_LANE":
        room["fixtures"][0].pop("plate")
    draft["rooms"].append(room)
    draft["zones"][0]["rooms"].append(room["roomId"])
for room in draft["rooms"]:
    if room["roomId"] in ("Room_POND", "Room_GATE", "Room_YARD"):
        room.pop("type", None)
    if room["roomId"] == "Room_POND":
        room["poolValves"][0]["full"] = "Pool_A"
        room["doors"] = [door for door in room["doors"] if door["socketId"] != "Socket_POND_E"]

draft["zones"][0]["checkpoints"] = [{"id": "cp_review", "roomId": "Room_GATE", "center": dawn.V(-.92, 0, -4.31), "spawn": dawn.V(-.92, 0, -4.31), "size": dawn.V(2, 2, 2)}]

draft["connections"] += [{"a": a, "b": b} for a, b in (
    ("Socket_GATE_01", "Socket_YARD_S"),
    ("Socket_YARD_TFF", "Socket_HALL_01"),
    ("Socket_YARD_TFB", "Socket_LANE_01"),
    ("Socket_YARD_N", "Socket_POND_S"),
)]

asset_root = project / "Assets/Ch6LandmarkReview"
asset_root.mkdir(exist_ok=True)
manifest = {"parts": []}
draft["sideQuests"] = []
for pack in ("SnowInnOpening", "PondToMountainGate", "MountainGateDescent", "FinishDetails"):
    src = source / "Tools/Blender/ch6" / pack
    if pack == "FinishDetails":
        src = Path(__file__).resolve().parent.parent
        if not (src / "UnityHandoff.json").is_file():
            src = Path(__file__).resolve().parent / pack
    target = asset_root / pack
    target.mkdir(exist_ok=True)
    data = json.loads((src / "UnityHandoff.json").read_text())
    if (src / "Textures").exists():
        shutil.copytree(src / "Textures", target / "Textures", dirs_exist_ok=True)
    for name, part in data["parts"].items():
        if name == "FloatB":
            continue
        file = Path(part["file"]).name
        shutil.copy2(src / part["file"], target / file)
        entry = {"room": part.get("roomId", part.get("room")), "file": f"{pack}/{file}",
                 "materials": data["materialRecipes"]}
        if "eggId" in part:
            egg_id = part["eggId"]
            index = len(draft["sideQuests"])
            pick_room, zone = f"Room_ReviewEgg{index}", f"ReviewEgg{index}"
            spawn = dawn.V(0, 0, -1.5)
            draft["rooms"].append({"roomId": pick_room, "position": dawn.V(110+12*index, 0, -150),
                                   "size": dawn.V(6, 4, 6), "ceiling": True})
            draft["zones"].append({"id": zone, "rooms": [pick_room], "checkpoints": [
                {"id": f"cp_egg{index}", "roomId": pick_room, "center": spawn, "spawn": spawn, "size": dawn.V(1, 2, 1)}]})
            display = part["ledgePositionUnityLocal"]
            draft["sideQuests"].append({"id": egg_id, "nameKey": egg_id, "zone": zone,
                "egg": {"roomId": pick_room, "center": dawn.V(0, 0, 0), "size": dawn.V(1, 1.5, 1)},
                "display": {"roomId": "Room_LEDGE", "center": dawn.V(*display)}})
            entry.update({"eggLook": part["eggLook"], "displayLook": part["displayLook"],
                          "pickupRoom": pick_room, "displayPosition": display})
        manifest["parts"].append(entry)
(asset_root / "Review.json").write_text(json.dumps(manifest))

levels = project / "Assets/_Project/Data/Levels"
(levels / (draft["levelId"] + ".json")).write_text(json.dumps(draft, indent=2))
save_hook = Path(__file__).resolve().with_name("ReviewSave.cs")
shutil.copy2(save_hook, asset_root / save_hook.name)
