"""Writes the C6-MECH block of Assets/_Project/Data/Styles/ArtParts.json from the level JSONs: every entry's note starts
with "[C6-MECH]"; old [C6-MECH] entries are removed and the new ones appended as one contiguous block (lead merges the
three art lines' blocks). Run after build_mech.py:  python3 Tools/Blender/ch6/mech/make_artparts.py"""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", "..", ".."))
MANIFEST = os.path.join(ROOT, "Assets", "_Project", "Data", "Styles", "ArtParts.json")
LEVELS = os.path.join(ROOT, "Assets", "_Project", "Data", "Levels")
RECIPES = "Assets/_Project/Art/Models/Parts/SnowInnMech/Materials.json"
TAG = "[C6-MECH]"
SNOWINN = ["Level_C6_SnowInn", "Sandbox_SnowInn_Ice_01", "Sandbox_SnowInn_Melt_01", "Sandbox_SnowInn_Shoji_01",
           "Sandbox_SnowInn_Footprints_01", "Sandbox_SnowInn_TwoFace_01", "Sandbox_SnowInn_Art_01"]
ZERO = {"x": 0, "y": 0, "z": 0}


def level(lid):
    return json.load(open(os.path.join(LEVELS, lid + ".json")))


def entry(lid, room, model, name, note, **kw):
    e = {"levelId": lid, "roomId": room, "model": "SnowInnMech/" + model, "name": name, "note": f"{TAG} {note}",
         "recipes": RECIPES, "position": dict(ZERO), "euler": dict(ZERO)}
    e.update(kw)
    return e


def main():
    report = json.load(open(os.path.join(HERE, "BuildReport.json")))
    out = []
    for lid in SNOWINN:
        L = level(lid)
        # crates: the movable keeps its renderer, collider and rigidbody; only the mesh / materials change
        for o in L.get("objects", []) or []:
            if o.get("type") == "Box" and abs(o.get("size", 1.0) - 1.0) < 1e-6:
                out.append(entry(lid, o["roomId"], "SM_SnowInnMech_Crate_100", f"ArtPart_MechCrate_{o['id']}",
                                 "push crate: honey cedar planks, iron corner caps, rope grips; mesh swap on the "
                                 "movable (bounds exactly 1 m, collider / physics untouched); MovableBodyVisuals still "
                                 "tints it (blocked flash, rotation phase)", objectId=o["id"]))
        for r in L["rooms"]:
            rid = r["roomId"]
            # shoji: frame + kumiko + cue bead in the panel's frame (paper renderer stays: it draws silhouettes)
            for s in r.get("shoji", []) or []:
                node = "Shoji_" + s["id"]
                model = f"SM_SnowInnMech_Shoji_{int(round(s['width'] * 100))}x{int(round(s['height'] * 100))}"
                if model not in report["parts"]:
                    raise SystemExit(f"no shoji model for {lid}/{s['id']} ({model})")
                out.append(entry(lid, rid, model, f"ArtPart_MechShoji_{s['id']}",
                                 "shoji: kamachi frame, leaf stiles, kumiko on the paper shader's lattice lines; "
                                 "ShojiCueRim (unlit) is warmed by SnowInnShojiPresenter when a carried lantern nears "
                                 "this unlit panel (review 2-6)", parent=node,
                                 hide=[f"{node}_Frame_L", f"{node}_Frame_R", f"{node}_Frame_T", f"{node}_Frame_B"],
                                 colors=[{"slot": "M_SnowInnMech_ShojiCue", "hex": "#3A2A24", "unlit": True}]))
            # standing doors: kabuki-mon gate in the door's frame
            for sd in r.get("standingDoors", []) or []:
                front, back = sd["front"], sd["back"]
                red_front = front.get("kind") == "Reconfigurable"
                red_back = back.get("kind") == "Reconfigurable"
                hide, drop, euler = [], [], dict(ZERO)
                if red_front and red_back:
                    raise SystemExit(f"{lid}/{sd['id']}: both faces reconfigurable, no gate variant")
                if red_front or red_back:
                    fixed = back if red_front else front
                    hide = [f"DoorFrame_{fixed['socketId']}_{p}" for p in ("JambL", "JambR", "Head")]
                    drop = ["Gate_PostFront"]
                    if red_back:
                        euler = {"x": 0, "y": 180, "z": 0}
                    why = ("one face reconfigurable: its red frame half stays (CONNECT flash), wood behind its outer "
                           "face (review 2-12: seen edge-on from COURT's entrance it was a red/navy post), the fixed "
                           "half's navy frame replaced by the post")
                else:
                    hide = [f"DoorFrame_{d['socketId']}_{p}" for d in (front, back) for p in ("JambL", "JambR", "Head")]
                    drop = ["Gate_Backing"]
                    why = "both faces fixed: full posts replace both frame halves"
                if lid == "Level_C6_SnowInn" and rid == "Room_YARD":
                    hide = ["YARD_TF_HipSnow", "YARD_TF_WoodAndIndigo"]   # SM_YD_YardDoor (frames already hidden)
                    why += "; replaces the SnowInnC6 SM_YD_YardDoor look (its two renderers hidden, entry kept)"
                out.append(entry(lid, rid, "SM_SnowInnMech_Gate", f"ArtPart_MechGate_{sd['id']}",
                                 "kabuki-mon gate (posts on stone footings, head rail, kabuki beam, snowed gable "
                                 "roof); the 2.2 m opening is clear (posts from |x| 1.10, head rail from 2.20); the "
                                 "two door tags become the gate's plaques between head rail and beam "
                                 "(SnowInnLevelStyle.Mech); " + why,
                                 parent="StandingDoor_" + sd["id"], hide=hide, drop=drop, euler=euler))
    for rail in report.get("rails", []):
        out.append(entry(rail["level"], rail["room"], rail["model"], f"ArtPart_MechRail_{rail['ice']}",
                         "ice slot rails (review 0/2: the ice read as a flat slab / tiles): dark cedar rails with a frost "
                         "lip and iron staples on the slot's long edges, room-local at the room origin, 5.5 cm high (ice sheet "
                         "2.2 cm), outside the 1.2 m slot (box 1 m), cut short at tray frames; visual only",
                         castShadows=False))
    # textual insert: the manifest's hand formatting stays byte-identical outside this block (one entry per line)
    lines = open(MANIFEST).read().split("\n")
    lines = [l for l in lines if f'"note": "{TAG}' not in l]
    end = next(i for i, l in enumerate(lines) if l.strip() == "]," and '"swaps"' in lines[i + 1])   # closes "parts" (before "swaps")
    last = end - 1
    lines[last] = lines[last].rstrip().rstrip(",")
    block = ["    " + json.dumps(e, ensure_ascii=False) for e in out]
    lines[last] += ","
    block = [b + "," for b in block[:-1]] + block[-1:]
    lines[end:end] = block
    text = "\n".join(lines)
    json.loads(text)
    open(MANIFEST, "w").write(text)
    print(f"[make_artparts] {len(out)} {TAG} entries")

main()
