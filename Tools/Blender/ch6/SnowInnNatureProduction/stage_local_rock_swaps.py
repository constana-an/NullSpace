"""Draft a local, art-only rock replacement catalog from the authored Blender anchors.
Writes a separate review file and never changes the live Unity catalog.
"""
from pathlib import Path
import argparse
import ast
import json
import math

from stage_local_pine_swaps import HERE, CATALOG, LEVEL, vec

PACK = "SnowInnNatureProduction/"
GATE = "GATE_Cliff_"
DESCENT = "DESCENT_BendCliff"

def find_rockset(path, group, mesh):
    tree = ast.parse(path.read_text(encoding="utf-8"))
    def matches(c):
        if not isinstance(c,ast.Call) or not isinstance(c.func,ast.Name) or c.func.id!="rockset" or len(c.args)!=3:
            return False
        name=c.args[1]
        return (isinstance(c.args[0],ast.Constant) and c.args[0].value==group and
            (isinstance(name,ast.Constant) and name.value==mesh or
              isinstance(name,ast.JoinedStr) and isinstance(name.values[0],ast.Constant) and name.values[0].value==mesh))
    calls=[c for c in ast.walk(tree) if matches(c)]
    if len(calls)!=1 or not isinstance(calls[0].args[2],ast.List):
        raise ValueError("Ambiguous authored rock list "+mesh)
    return calls[0].args[2].elts

def scalar(node, side):
    # Read only fixed numeric coordinates and the one authored mirroring expression.
    if isinstance(node,ast.Constant) and type(node.value) in (int,float):
        return float(node.value)
    if isinstance(node,ast.UnaryOp) and isinstance(node.op,ast.USub):
        return -scalar(node.operand,side)
    if isinstance(node,ast.BinOp) and isinstance(node.op,ast.Mult) and isinstance(node.left,ast.Name) and node.left.id=="side":
        return side*scalar(node.right,side)
    raise ValueError("Unexpected authored coordinate: "+ast.dump(node))

def main():
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument("output",type=Path)
    ap.add_argument("--base",type=Path,default=CATALOG,help="Optional staged pine-review catalog.")
    args=ap.parse_args()
    if args.output.exists() or args.output.resolve()==CATALOG.resolve(): ap.error("Use a new review file")
    data=json.loads(args.base.read_text(encoding="utf-8"))
    if any(e.get("name","").startswith("ArtPart_NatureRock_") for e in data["parts"]):
        raise ValueError("Base already contains these replacements; use the original backup for a fresh preview.")
    bank=json.loads((HERE/"NatureQA.json").read_text(encoding="utf-8"))
    staged=[]
    for room, pack, group, mesh, old_suffix, side, count, y_add in (
        ("Room_GATE","SnowInnOpening/build_yard.py","GateApproach",GATE,"SM_YD_GateApproach",-1,6,0.),
        ("Room_GATE","SnowInnOpening/build_yard.py","GateApproach",GATE,"SM_YD_GateApproach",1,6,0.),
        ("Room_DESCENT","MountainGateDescent/build_descent.py","DescentBanks",DESCENT,"SM_SD_DescentBanks",1,8,3.06),
    ):
        [old]=[e for e in data["parts"] if e.get("levelId")==LEVEL and e.get("roomId")==room and e.get("model","").endswith("/"+old_suffix)]
        rocks=find_rockset(HERE.parent/pack,group,mesh)
        drop=mesh+str(side) if mesh==GATE else mesh
        old["drop"]=list(dict.fromkeys([*old.get("drop",[]),drop]))
        assert len(rocks)==count
        for i,node in enumerate(rocks):
            x,by,bz,sx,sy,sz=(scalar(v,side) for v in node.elts)
            assert min(sx,sy,sz)>0
            name=("SM_SIN_Rock_Layered","SM_SIN_Rock_Talus","SM_SIN_Rock_Bath_Rim")[(i+(1 if side>0 else 0))%3]
            bot,top=bank[name]["bounds_m"]
            # Original blob scale is radius, not width. Size in each horizontal axis
            # stays inside the two authored radii with 5% edge allowance.
            sw=1.9*sx/(top[0]-bot[0]); sd=1.9*sy/(top[1]-bot[1]); sh=1.96*sz/(top[2]-bot[2])
            staged.append({"levelId":LEVEL,"roomId":room,"model":PACK+name,
                "name":f"ArtPart_NatureRock_{room[5:]}_{'W' if side<0 else 'E'}_{i+1:02d}",
                "note":f"Opt-in review: replaces one original {drop} rock; conservative fit, no collision changes.",
                "position":vec(x,bz-.77*sz+y_add,by),
                "scale":vec(sw,sh,sd),"euler":vec(0,0,0),"castShadows":False})
    assert len(staged)==20
    data["parts"].extend(staged)
    with args.output.open("x",encoding="utf-8") as f:json.dump(data,f,ensure_ascii=False,indent=2)
    print("Staged 20 rocks. No production catalog modified.")
if __name__=="__main__":main()
