#!/usr/bin/env python3
"""Copy dot's accepted ch7 Blender deliverables into Unity and write the dressing table.

Sources (Blender only, written by dot):
  Tools/Blender/ch7/modules/   C7-03 repeated modules (LOD0 / LOD1) + placements.json
  Tools/Blender/ch7/props2/    C7-02 machinery / clue pieces + the C7-01 patina remakes

Output:
  Assets/_Project/Art/Chapter7/Dressing/{Modules,Props2}/   FBX + atlases (copied, not edited)
  Assets/_Project/Data/Styles/C7OperaDressing.json          what Editor/C7OperaDressing.cs places and hides

Positions are the opera's Blender world (metres, Z up, yaw about Z in radians; the asset faces its local -Y).
The builder maps them with the same lateral sign as the opera FBX. `hide` entries are renderer-name fragments of
the opera FBX (`SM_<area>_<part>_<finish>`); every fragment must match at least one renderer.

Pieces that need the opera map itself changed (a hole in the stage deck, a wider court gate, the third cloak bay,
the pit desk) are left out here and listed in SKIPPED: the map belongs to the OperaReference line.
Re-run after dot re-exports:  python3 Tools/Blender/ch7/sync_dressing.py
"""
import json
import re
import math
import shutil
from pathlib import Path

from OperaReference.opera_rake import placed_seat

ROOT = Path(__file__).resolve().parents[3]
CH7 = ROOT / "Tools/Blender/ch7"
DST = ROOT / "Assets/_Project/Art/Chapter7/Dressing"
TABLE = ROOT / "Assets/_Project/Data/Styles/C7OperaDressing.json"

# C7-02 placements, copied from props2/review.py (the poses dot reviewed) and HANDOFF_c7_02.md.
PROPS2 = [
    ("FoyerClock", (0, 12.72, 7.32), 0, ["_ClockHanger_", "_Clock_", "_ClockGold_", "_ClockDial_", "_ClockMarkers_",
                                         "_ClockHands_", "_ClockPivot_"]),
    ("ServiceBell", (-12.65, 7.313, 1.079), 0, ["_CloakroomServiceBell_", "_CloakroomBellButton_"]),
    ("Chandelier", (0, 28.50, 8.45), 0, ["_ChandelierStem_", "_ChandelierBowlBoss_", "_ChandelierFinial_",
                                         "_ChandelierMounts_", "_ChandelierBasket", "_ChandelierCrown",
                                         "_ChandelierCandle", "_ChandelierTeardrops_"]),
    ("LightCabinet", (4.72, 46.83, .867), 0, ["_StageCabinet"]),
    ("MainCurtain", (0, 42.88, .867), 0, ["_MainCurtain_", "_CurtainTwistedTie_", "_CurtainTieKnot_",
                                          "_CurtainTasselCords_", "_CurtainTasselCaps_", "_CurtainTasselSkirts_",
                                          "_CurtainTasselThreads_", "_CurtainGoldHem_", "_CurtainHemButtons_"]),
    ("WindMachine", (8.95, 59.35, .85), 0, []),
    ("ThunderSheet", (10.60, 59.70, .85), 0, []),
    ("StageManagerDesk_Patina", (11.24, 52.58, .852), math.pi, []),
    ("SceneryWagon_Patina", (-6.55, 58.60, .85), .28 + math.pi, []),
    ("Item_Tag_Patina", (-13.18, 7.15, 1.087), .08, []),
    ("CloakroomCheckTray", (-13.06, 7.35, 1.076), 0, ["_CloakroomCheckTray_", "_CloakroomCheckTrayRim_"]),
]

# Focal lengths (mm, 36 mm sensor) of the props2 review cameras (review.py pair calls).
PROPS2_LENS = {"c7p2_foyer": 34, "c7p2_bell": 35, "c7p2_chandelier": 27, "c7p2_cabinet": 38, "c7p2_vanity": 28,
               "c7p2_curtain": 30, "c7p2_backstage": 25, "c7p2_pit": 29}

C7_03C_SHOTS = {"c7m_landing_rail": ((8.65, 11.89, 4.97), (5.20, 10.65, 4.13), 30),
                "c7m_court_steps": ((-25.26, 3.30, 1.50), (-23.80, 2.24, .90), 25)}

SKIPPED = {
    "CourtGate": "court wall opening must widen to 2.2 m in the opera map first",
    "StageTrap": "needs a 2.2 m hole in BowedStageDeck and its collision",
    "PromptBox": "needs the apron guard / footlights cut at the centre",
    "LockerWall_RackBay": "replaces only the third cloak bay (a sub-mesh of shared renderers)",
    "BoxFascia_*": "the OperaReference line is rebuilding the box fronts (ContinuousBoxFascia -> BoxFascia*); "
                   "re-fit dot's fascia modules to the new fronts once that lands",
    "Balustrade_*": "superseded by the whole curve-fitted runs of C7-03c (栏杆整段, placed below); the scaled "
                     "straight segments left wedge gaps",
    "Metronome": "sits on the C7-01 ConductorDesk, which replaces part of the pit desk meshes",
}


def copy_tree(src: Path, dst: Path):
    dst.mkdir(parents=True, exist_ok=True)
    copied = 0
    for f in sorted(list((src / "export").glob("*.fbx")) + list((src / "Textures").glob("*.png"))):
        target = dst / f.name
        if not target.exists() or target.read_bytes() != f.read_bytes():
            shutil.copyfile(f, target)
            copied += 1
    return copied


def main():
    n = copy_tree(CH7 / "modules", DST / "Modules") + copy_tree(CH7 / "props2", DST / "Props2")
    exported = {p.stem for p in (DST / "Props2").glob("*.fbx")}
    placements = json.loads((CH7 / "modules/placements.json").read_text())["放置"]

    instances, hide = [], []
    for kind, entries in placements.items():
        if kind.startswith(("BoxFascia_", "Balustrade_")):
            continue  # see SKIPPED
        for e in entries:
            model = e.get("模块", kind)
            position = placed_seat(e) if model == "StallSeat" and e["区域"] == "03" else e["位置"]
            instances.append({"model": "Modules/SM_C7_" + model, "lods": True, "position": position,
                              "yaw": e["绕Z弧度"], "tilt": e.get("绕Y弧度", 0), "scale": e.get("缩放", [1, 1, 1]),
                              "tintSlot": e.get("材质槽", ""), "tint": e.get("sRGB", "")})
            hide += [f"SM_{e['区域']}_{part}_" for part in e.get("原部件", [])]
    # C7-03c whole balustrade runs: Blender world coordinates, ROOT at the origin. Hide fragments drop the
    # LandingEast_/LandingWest_ infix like Editor/C7OperaDressing.LandingFree does to renderer names.
    for name, run in json.loads((CH7 / "modules/placements.json").read_text())["栏杆整段"].items():
        files = [l["文件"] for l in run["LOD"]]
        if files != [name + "_LOD0.fbx", name + "_LOD1.fbx"]:
            raise SystemExit(f"unexpected LOD files for {name}: {files}")
        instances.append({"model": "Modules/" + name, "lods": True, "position": run["ROOT位置米"],
                          "yaw": run["ROOT绕Z弧度"], "scale": run["ROOT缩放"]})
        hide += [re.sub(r"^(SM_\d\d_)Landing(?:East|West)_", r"\1", r) for r in run["旧渲染器"]]
    for kind, pos, yaw, tags in PROPS2:
        if "SM_C7_" + kind not in exported:
            raise SystemExit("props2 export missing SM_C7_" + kind)
        instances.append({"model": "Props2/SM_C7_" + kind, "lods": False, "position": list(pos), "yaw": yaw,
                          "scale": [1, 1, 1]})
        hide += tags
    shots = [{"name": k, "eye": v[0], "at": v[1], "lens": v[2]}
             for k, v in json.loads((CH7 / "modules/placements.json").read_text())["审图机位"].items()]
    # C7-03c review cameras for the landing and side-court balustrade runs (review_c7_03c.py render calls).
    for k, (eye, at, lens) in C7_03C_SHOTS.items():
        shots.append({"name": k, "eye": list(eye), "at": list(at), "lens": lens})
    for k, v in json.loads((CH7 / "props2/review/Cameras.json").read_text()).items():
        if k.startswith("c7p2_") and "眼位" in v:
            shots.append({"name": k, "eye": v["眼位"], "at": v["看向"], "lens": PROPS2_LENS.get(k, 30)})
    materials = []
    for pack, folder in (("Modules", "modules"), ("Props2", "props2")):
        mj = json.loads((CH7 / folder / "Materials.json").read_text())
        for slot, v in mj["材质"].items():
            tex = [t.removesuffix(".png") for t in v.get("贴图", [])]
            if tex and not tex[0].startswith("T_Opera_") and len(tex) >= 2:
                materials.append({"pack": pack, "model": "", "slot": slot, "baseMap": tex[0], "roughMap": tex[1]})
        for model, slots in mj.get("单件材质覆盖", {}).items():
            for slot, tex in slots.items():
                materials.append({"pack": pack, "model": model, "slot": slot, "baseMap": tex[0], "roughMap": tex[1]})
    for m in materials:
        for t in (m["baseMap"], m["roughMap"]):
            if not (DST / m["pack"] / (t + ".png")).exists():
                raise SystemExit(f"texture {t} for {m['slot']} not delivered")
    table = {"note": "Generated by Tools/Blender/ch7/sync_dressing.py; do not edit by hand.",
             "materials": materials, "instances": instances, "hide": sorted(set(hide)), "shots": shots,
             "skipped": [f"{k}: {v}" for k, v in SKIPPED.items()]}
    TABLE.write_text(json.dumps(table, ensure_ascii=False, indent=1) + "\n")
    print(f"copied {n} files; {len(instances)} instances; {len(table['hide'])} hide fragments -> {TABLE.relative_to(ROOT)}")


if __name__ == "__main__":
    main()
