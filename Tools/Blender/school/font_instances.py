"""Static Regular / Bold instances of the local Noto Sans SC variable font for Blender (which loads a variable font at
its default instance, Thin). Writes LocalFonts/NotoSansSC/instances/NotoSansSC-{Regular,Bold}.ttf (local only,
gitignored like the source; never copied into Assets). Needs fontTools (system python3).
  python3 Tools/Blender/school/font_instances.py"""
import os
import sys

from fontTools.ttLib import TTFont
from fontTools.varLib import instancer

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../.."))
SRC = os.path.join(ROOT, "LocalFonts/NotoSansSC/NotoSansSC-wght.ttf")
OUT = os.path.join(ROOT, "LocalFonts/NotoSansSC/instances")
if not os.path.exists(SRC):
    sys.exit(f"missing {SRC} (lettering source, see Documentation/ThirdPartyLicenses/README.md)")
os.makedirs(OUT, exist_ok=True)
for name, wght in (("Regular", 400), ("Bold", 700)):
    path = os.path.join(OUT, f"NotoSansSC-{name}.ttf")
    if os.path.exists(path) and os.path.getmtime(path) >= os.path.getmtime(SRC):
        continue
    inst = instancer.instantiateVariableFont(TTFont(SRC), {"wght": wght})
    inst.save(path)
    print("wrote", path)
