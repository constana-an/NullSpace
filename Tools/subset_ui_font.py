"""Build the UI font from a local upstream Noto Sans SC variable TTF (fonttools required).

S7C: the subset covers everything the bilingual UI can render — every Chinese character in
Assets/_Project/Resources/UiStrings.json plus printable ASCII (dynamic room IDs, counters, device
binding labels) and the key/symbol extras. Documentation/ThirdPartyLicenses/UI_Font_Corpus.txt is
regenerated from the same character set so the record always matches the shipped font.
"""

import argparse
import json
from pathlib import Path

from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont

ROOT = Path(__file__).resolve().parents[1]
STRINGS = ROOT / "Assets/_Project/Resources/UiStrings.json"
CORPUS = ROOT / "Documentation/ThirdPartyLicenses/UI_Font_Corpus.txt"
OUTPUT = ROOT / "Assets/ThirdParty/NotoSansSC/NullSpaceSansSC-Regular.ttf"

# Printable ASCII covers dynamic room IDs, counters and device binding labels; the extras cover
# degree/sign/arrows/minus used by HUD copy and binding labels.
SYMBOLS = {0xA0, 0xB0, 0xD7, 0x2190, 0x2191, 0x2192, 0x2193, 0x2212,
           0x25D0, 0x2229, 0x2261, 0x266B, 0x2600, 0x2605}  # Ch7 item marks (ItemMarks.cs)


def ui_characters():
    table = json.loads(STRINGS.read_text(encoding="utf-8"))
    characters = set(range(0x20, 0x7F)) | SYMBOLS
    for entry in table["entries"]:
        characters |= {ord(c) for c in entry["zh"] if not c.isspace()}
    return characters


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    args = parser.parse_args()
    characters = ui_characters()
    font = TTFont(args.source)
    missing = characters - set(font.getBestCmap())
    if missing:
        raise ValueError(f"Upstream font is missing: {sorted(missing)}")
    if "fvar" in font:
        font = instantiateVariableFont(font, {"wght": 400}, inplace=True)
    options = subset.Options()
    options.name_IDs = [0, 1, 2, 3, 4, 5, 6, 13, 14, 16, 17]
    options.recalc_timestamp = False
    subsetter = subset.Subsetter(options=options)
    subsetter.populate(unicodes=characters)
    subsetter.subset(font)
    for name_id, value in {
        1: "Null Space Sans SC", 2: "Regular", 3: "NullSpaceSansSC-Regular",
        4: "Null Space Sans SC Regular", 6: "NullSpaceSansSC-Regular",
        16: "Null Space Sans SC", 17: "Regular",
    }.items():
        font["name"].setName(value, name_id, 3, 1, 0x409)
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    font.save(OUTPUT)
    saved = TTFont(OUTPUT)
    assert characters <= set(saved.getBestCmap()), "Subset lost required characters"
    assert "fvar" not in saved, "Unity receives a static Regular font"
    assert OUTPUT.stat().st_size < 256 * 1024, "Unexpected font size"
    CORPUS.write_text("".join(sorted(chr(c) for c in characters)) + "\n", encoding="utf-8")
    print(f"PASS: {len(characters)} codepoints, {OUTPUT.stat().st_size:,} bytes -> {OUTPUT}")


if __name__ == "__main__":
    main()
