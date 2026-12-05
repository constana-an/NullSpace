"""Offline Chapter 6-only art review build; keeps the original compiler and shipped scene unchanged.

Blender -b --python-exit-code 1 -P compile_review_exterior.py -- Level_C6_SnowInn.json --out NEW_DIR
"""
import ast
import json
import random
import sys
from pathlib import Path

sys.path.insert(0,str(Path(__file__).resolve().parent))

from build_nature import HERE, pine, rock, massif


def main():
    args=sys.argv[sys.argv.index("--")+1:]
    source=HERE.parent/"inn"/"compile_inn_exterior.py"
    if "--out" not in args or Path(args[0]).stem!="Level_C6_SnowInn":
        raise ValueError("Specify Level_C6_SnowInn.json and a new output directory")
    out=Path(args[args.index("--out")+1]).resolve()
    if out.exists() and any(out.iterdir()):
        raise FileExistsError(out)
    compile_source=source.read_text()
    needles={
        'Pt.rock(B["near"], base, (s.x, s.y, s.z), rng)':
            'rock(B["near"], base, (s.x, s.y, s.z), random.Random(str(tuple(base))))',
        'Pt.pine(B["mid"] if r < 45 else B["far"], (x, y, 0), rng.uniform(6, 13), rng)':
            'pine(B["mid"] if r < 45 else B["far"], (x,y,0), rng.uniform(6,13), random.Random(i+placed), coarse=True)',
        'Pt.pine(B["near"], (x, y, 0), rng.uniform(4, 7), rng)':
            'pine(B["near"], (x,y,0), rng.uniform(4,7), random.Random(i+412), variant=i%2, coarse=True)',
        'G.cone(B["far"], (x, y, -2), rad, h, "mountain", segs=6, rot=rng.uniform(0, 1))\n'
        '        G.cone(B["far"], (x, y, -2 + h * 0.62), rad * 0.385, h * 0.385, "snow", segs=6, rot=rng.uniform(0, 1))':
            'massif(B["far"], (x,y,-2), rad, h, random.Random(i+3456), variant=i%3)',
        'yard_pine(B["near"], base, s, rng)':
            'pine(B["near"], base, 5.6, random.Random(str(tuple(base))), clearance=2.55, trunk_w=min(s.x,s.y)*.26)',
    }
    for before,after in needles.items():
        if compile_source.count(before)!=1:
            raise RuntimeError("Original compiler drifted; re-audit review adapter: "+before)
        compile_source=compile_source.replace(before,after,1)
    code=ast.parse(compile_source,filename=str(source))
    # The source file's if __name__ block is inactive; invoke only after source setup.
    ns={"__name__":"snow_inn_nature_review","__file__":str(source),
        "pine":pine,"rock":rock,"massif":massif,"random":random}
    exec(compile(code,str(source),"exec"),ns)
    ns["main"]()
    manifest=out/"manifest.json"
    data=json.loads(manifest.read_text())
    data["workingPreview"]="SnowInnNatureProduction opt-in review; retain original playable scene"
    manifest.write_text(json.dumps(data,indent=2))


if __name__=="__main__":
    sys.path.insert(0,str(Path(__file__).resolve().parent))
    main()
