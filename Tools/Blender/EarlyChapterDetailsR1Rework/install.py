"""Copy the rework's FBX + colour maps into Assets/_Project/Art/Models/Parts/EarlyDetailsR1/ and merge its recipes.

  python3 Tools/Blender/EarlyChapterDetailsR1Rework/install.py

New files get a .meta cloned from the pack's existing ones (FBX: no colliders, imported normals, baked axis conversion;
PNG: sRGB colour map) with a fresh GUID; existing .meta files are kept, so GUIDs stay stable on reinstall.
"""
import json
import re
import shutil
import uuid
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
PACK = ROOT / "Assets/_Project/Art/Models/Parts/EarlyDetailsR1"
FBX_META = PACK / "SM_Early_C3_ComicPricklyPear.fbx.meta"
PNG_META = PACK / "Textures/T_EarlyR1_SchoolEnamel_Color.png.meta"


def meta_from(template, dest):
    meta = Path(str(dest) + ".meta")
    if meta.exists():
        return
    text = re.sub(r"^guid: [0-9a-f]{32}$", f"guid: {uuid.uuid4().hex}", template.read_text(), count=1, flags=re.M)
    meta.write_text(text)


def main():
    for fbx in sorted((HERE / "export").glob("SM_EarlyR1R_*.fbx")):
        dest = PACK / fbx.name
        shutil.copyfile(fbx, dest)
        meta_from(FBX_META, dest)
        print("fbx", dest.relative_to(ROOT))
    for png in sorted((HERE / "Textures").glob("T_EarlyR1R_*_Color.png")):
        dest = PACK / "Textures" / png.name
        shutil.copyfile(png, dest)
        meta_from(PNG_META, dest)
        print("png", dest.relative_to(ROOT))
    mats = PACK / "Materials.json"
    data = json.loads(mats.read_text())
    ours = json.loads((HERE / "Materials.json").read_text())["materialRecipes"]
    rec = {k: v for k, v in data["materialRecipes"].items() if not k.startswith("M_EarlyR1R_")}
    rec.update(ours)
    data["materialRecipes"] = rec
    mats.write_text(json.dumps(data, indent=2) + "\n")
    print("recipes", len(ours), "->", mats.relative_to(ROOT))


if __name__ == "__main__":
    main()
