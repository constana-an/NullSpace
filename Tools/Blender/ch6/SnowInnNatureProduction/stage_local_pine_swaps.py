"""Stage (not activate) fitted pine replacements by extracting the actual authored anchors.

Usage: python3 stage_local_pine_swaps.py /path/to/new/ArtParts.pine-review.json
Only saves a complete candidate catalog for a disposable Unity project copy.
"""
import argparse
import ast
import copy
import json
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[3]
LEVEL = "Level_C6_SnowInn"
CATALOG = REPO / "Assets/_Project/Data/Styles/ArtParts.json"
GROUPS = (
    ("SnowInnOpening/build_yard.py", "Room_GATE", "SM_YD_GateVista", "GATE_ScatteredSlopePines", 0., 5),
    ("SnowInnOpening/build_yard.py", "Room_YARD", "SM_YD_YardInn", "YARD_INN_Pines", 0., 3),
    ("MountainGateDescent/build_descent.py", "Room_DESCENT", "SM_SD_DescentBanks", "DESCENT_RidgePines", 3.06, 9),
)
VARIANTS = ("Pine_Courtyard", "Pine_Windward", "Pine_Backline", "Pine_Windward")

def anchors(path, mesh_name, count):
    tree = ast.parse(path.read_text(encoding="utf-8"))
    calls = [c for c in ast.walk(tree) if isinstance(c, ast.Call)
             and isinstance(c.func, ast.Name) and c.func.id=="pines" and len(c.args)==3
             and isinstance(c.args[1], ast.Constant) and c.args[1].value==mesh_name]
    if len(calls) != 1:
        raise ValueError(f"Missing or ambiguous authored anchors: {mesh_name}")
    points = ast.literal_eval(calls[0].args[2])
    if len(points)!=count or any(len(p)!=4 or p[3]<=0 for p in points):
        raise ValueError(f"Authored shape drift: {mesh_name}")
    return points

def vec(x,y,z):
    return {"x": round(x,5), "y": round(y,5), "z": round(z,5)}

def main():
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument("output",type=Path)
    args=ap.parse_args()
    if args.output.resolve()==CATALOG.resolve() or args.output.exists():
        ap.error("Output must be a new file, never the active ArtParts catalog.")
    data=json.loads(CATALOG.read_text(encoding="utf-8"))
    if any(e.get("name","").startswith("ArtPart_NaturePine_") for e in data["parts"]):
        raise ValueError("Base already contains these replacements; use the original backup for a fresh preview.")
    nature=json.loads((HERE/"NatureQA.json").read_text(encoding="utf-8"))
    entries=[]
    for source,room,model,mesh,y_add,count in GROUPS:
        incl=[a for a in data["parts"] if a.get("levelId")==LEVEL and a.get("roomId")==room
              and a.get("model","").endswith("/"+model)]
        if len(incl)!=1:
            raise ValueError(f"Missing or ambiguous source art: {room}/{model}")
        old=incl[0]
        old["drop"]=list(dict.fromkeys([*old.get("drop",[]),mesh]))
        base_note=old.get("note","")
        old["note"]=f"{base_note} Pine candidate only: replace {mesh}; keep architecture and other dressing.".strip()
        for i,(x,b_y,b_z,height) in enumerate(anchors(HERE.parent/source,mesh,count)):
            variant=VARIANTS[(i+(1 if room=="Room_DESCENT" else 0))%len(VARIANTS)]
            name="SM_SIN_"+variant
            qa=nature[name]
            authored_h=qa["bounds_m"][1][2]-qa["bounds_m"][0][2]
            scale=height/authored_h
            # Original cones used a 0.255 x height radius. Keep the replacement's xy envelope within it.
            horizontal_radius=max((u[0]**2+u[1]**2)**0.5 for u in
                [(qa["bounds_m"][i][0],qa["bounds_m"][j][1]) for i in range(2) for j in range(2)])
            horizontal=min(scale,.255*height/horizontal_radius)
            entries.append({
                "levelId": LEVEL, "roomId": room, "name":f"ArtPart_NaturePine_{room[5:]}_{i+1:02d}",
                "model": "SnowInnNatureProduction/"+name,
                "note": f"From {mesh} original local anchor #{i+1}; renders only.",
                "position":vec(x,b_z+y_add,b_y), "euler":vec(0,(i*71+17)%360,0),
                "scale":vec(horizontal,scale,horizontal), "castShadows":False,
            })
    data["parts"].extend(entries)
    with args.output.open("x",encoding="utf-8") as f:json.dump(data,f,ensure_ascii=False,indent=2)
    print(f"Staged {len(entries)} fitted trees to {args.output}. No production catalog touched.")
if __name__=="__main__":
    main()
