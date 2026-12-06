"""Opt-in far vista replacement for the Snow Inn. Never writes the active ArtParts catalog."""
from pathlib import Path
import argparse
import json
import math
from stage_local_pine_swaps import HERE,REPO,CATALOG,LEVEL,vec

# World anchors deliberately beyond the last playable room, with a valley at the camera center.
PEAKS=(
 ("Room_GATE", "GateWest","SM_SIN_Massif_Ridge",(-70,-10,242),-13,(.99,.99,.73)),
 ("Room_YARD", "YardEast","SM_SIN_Massif_Double",(52,-9,256),24,(.96,1.16,.72)),
 ("Room_DESCENT","DescentWest","SM_SIN_Massif_Double",(-104,-19,273),-22,(.82,1.02,.78)),
 ("Room_DESCENT","DescentEast","SM_SIN_Massif_Ridge",(19,-16,255),17,(.88,1.18,.81)),
)
def main():
 ap=argparse.ArgumentParser(description=__doc__)
 ap.add_argument("output",type=Path)
 ap.add_argument("--base",type=Path,default=CATALOG)
 args=ap.parse_args()
 if args.output.exists() or args.output.resolve()==CATALOG.resolve(): ap.error("Use a new review file")
 data=json.loads(args.base.read_text())
 if any(e.get("name","").startswith("ArtPart_NaturePeak_") for e in data["parts"]):
     raise ValueError("Base already contains these replacements; use the original backup for a fresh preview.")
 level=json.loads((REPO/"Assets/_Project/Data/Levels"/(LEVEL+".json")).read_text())
 scene={r['roomId']:r for r in level['rooms']}
 bank=json.loads((HERE/"NatureQA.json").read_text())
 zmax=max(r["position"]["z"]+.5*r["size"]["z"]+r.get("wallThickness",0)
          for r in scene.values())
 for room,key,name,(x,y,z),yaw,(sx,sy,sz) in PEAKS:
  lo,hi=bank[name]["bounds_m"]
  angle=math.radians(yaw)
  # A conservative, rotation-aware footprint must be fully beyond every room plus a 30 m buffer.
  min_z=min(z-math.sin(angle)*sx*a+math.cos(angle)*sz*b for a in (lo[0],hi[0]) for b in (lo[1],hi[1]))
  if min_z<zmax+30.:raise ValueError(f"{key} too close to playable rooms ({min_z:.2f} <= {zmax+30:.2f})")
  p=scene[room]["position"]
  data["parts"].append(dict(levelId=LEVEL,roomId=room,name="ArtPart_NaturePeak_"+key,
   model="SnowInnNatureProduction/"+name,position=vec(x-p["x"],y-p["y"],z-p["z"]),
   euler=vec(0,yaw,0),scale=vec(sx,sy,sz),castShadows=False,
   note=f"Far-only candidate. Near edge at Z {min_z:.1f}; no room overlap.",
   colors=[dict(slot="M_SIN_mountain",hex="#594569",unlit=True),
           dict(slot="M_SIN_snow",hex="#927796",unlit=True),
           dict(slot="M_SIN_snow_shade",hex="#736288",unlit=True)]))
 # Replace just the authored north shoulder silhouette; retain existing lower terrain and room-bound props.
 old=[p for p in data["parts"] if p.get("levelId")==LEVEL and p.get("roomId")=="Room_DESCENT"
      and p.get("model","").endswith("/SM_SD_DescentVista")]
 if len(old)!=1:raise ValueError("Unexpected number of authored descent vistas")
 old[0]["drop"]=list(dict.fromkeys([*old[0].get("drop",[]),"DESCENT_Skyline_NorthShoulder"]))
 with args.output.open("x",encoding="utf-8") as f:json.dump(data,f,ensure_ascii=False,indent=2)
 print(f"Staged {len(PEAKS)} room-bound vistas more than 30 m beyond playable bounds: {args.output}")
if __name__=="__main__":main()
