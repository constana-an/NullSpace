"""Build the chapter 6 door-plaque font from a local upstream Noto Serif SC variable TTF (fonttools required).

Review 2026-12-08: the snow inn's door plaques name places ("二楼回廊 / UPPER GALLERY") instead of door codes. The
plaques are TextMesh lettering, so they need a font that has those characters; this subset covers every zh / en
character in Assets/_Project/Data/Styles/SnowInnPlaces.json plus printable ASCII, instanced at weight 600 (SemiBold,
reads at distance on a dark cedar board). The upstream font stays in LocalFonts/ (not in git, not in the build).

  python3 Tools/subset_place_font.py LocalFonts/NotoSerifSC/NotoSerifSC-var.ttf
"""

import argparse
import json
from pathlib import Path

from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont

ROOT = Path(__file__).resolve().parents[1]
PLACES = ROOT / "Assets/_Project/Data/Styles/SnowInnPlaces.json"
OUTPUT = ROOT / "Assets/ThirdParty/NotoSerifSC/NullSpaceSerifSC-Places.ttf"
WEIGHT = 600


def characters():
    data = json.loads(PLACES.read_text(encoding="utf-8"))
    chars = set(range(0x20, 0x7F)) | {0xB7, 0x2192, ord("闭")}   # PlacePlaque.ClosedName
    for level in data["levels"]:
        for place in level["places"]:
            chars |= {ord(c) for c in place["zh"] + place["en"] if not c.isspace()}
    return chars


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    args = parser.parse_args()
    wanted = characters()
    font = TTFont(args.source)
    if "fvar" in font:
        font = instantiateVariableFont(font, {"wght": WEIGHT})
    cmap = font.getBestCmap()
    missing = sorted(c for c in wanted if c not in cmap)
    if missing:
        raise SystemExit("missing glyphs: " + "".join(map(chr, missing)))
    options = subset.Options()
    options.name_IDs = ["*"]
    options.name_languages = ["*"]
    options.notdef_outline = True
    options.layout_features = ["*"]
    sub = subset.Subsetter(options)
    sub.populate(unicodes=wanted)
    sub.subset(font)
    # rename so it never shadows a system Noto Serif SC
    for rec in font["name"].names:
        if rec.nameID in (1, 3, 4, 6, 16):
            text = rec.toUnicode().replace("Noto Serif SC", "Null Space Serif SC").replace("NotoSerifSC", "NullSpaceSerifSC")
            rec.string = text
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    font.save(OUTPUT)
    print(f"{OUTPUT.relative_to(ROOT)}: {len(wanted)} code points, {OUTPUT.stat().st_size} bytes")


if __name__ == "__main__":
    main()
