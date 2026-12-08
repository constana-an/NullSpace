"""Install the four R2/R3/R5 final props (chapters 1 and 4) into Assets + ArtParts.json. Run from the repo root.
Idempotent: removes earlier EarlyDetailsR235 / proxy rows first, rewrites files and deterministic .meta guids."""
from pathlib import Path
import json, re, shutil, uuid

D = Path(__file__).resolve().parent / 'Production'
P = Path('Assets/_Project/Art/Models/Parts/EarlyDetailsR235')
R4 = Path('Assets/_Project/Art/Models/Parts/EarlyDetailsR4')
A = Path('Assets/_Project/Data/Styles/ArtParts.json')
CUP_YAW = 0     # cup handle direction; set from the in-engine near shot
CAN_BODY = '#F0B5A4'   # NullSpacePalette Salmon; Navy '#20243A' if it does not separate from the bed


def meta(dst: Path, template: Path):
    g = uuid.uuid5(uuid.NAMESPACE_URL, 'NULL SPACE EarlyDetailsR235/' + dst.as_posix()).hex
    dst.write_text(re.sub(r'(?m)^guid: .*', 'guid: ' + g, template.read_text()))


P.mkdir(exist_ok=True); (P / 'Textures').mkdir(exist_ok=True)
meta(Path(str(P) + '.meta'), Path(str(R4) + '.meta'))
meta(P / 'Textures.meta', R4 / 'Textures.meta')
for name in ['SM_EarlyR235_C1_WorkGloves', 'SM_EarlyR235_C1_WateringCan', 'SM_EarlyR235_C4_Abacus', 'SM_EarlyR235_C4_PencilCup']:
    if (D / (name + '.fbx')).exists():   # only what was rebuilt (Production FBX are not kept in git)
        shutil.copy2(D / (name + '.fbx'), P / (name + '.fbx'))
    meta(P / (name + '.fbx.meta'), R4 / 'SM_EarlyR4_C4_MeasuringSet.fbx.meta')
for t in ['T_EarlyR235_Abacus_Color.png', 'T_EarlyR235_PencilCup_Color.png']:
    if (D / 'Textures' / t).exists(): shutil.copy2(D / 'Textures' / t, P / 'Textures' / t)
    meta(P / 'Textures' / (t + '.meta'), R4 / 'Textures' / 'T_EarlyR4_MeasuringWood_Color.png.meta')
recipes = {"materialRecipes": {
    "M_EarlyR235_AbacusWood": {"baseColorSRGB": "#FFFFFF", "smoothness": .30, "metallic": 0, "baseMap": "Textures/T_EarlyR235_Abacus_Color.png"},
    "M_EarlyR235_AbacusBeads": {"baseColorSRGB": "#FFFFFF", "smoothness": .50, "metallic": 0, "baseMap": "Textures/T_EarlyR235_Abacus_Color.png"},
    "M_EarlyR235_Enamel": {"baseColorSRGB": "#FFFFFF", "smoothness": .62, "metallic": 0, "baseMap": "Textures/T_EarlyR235_PencilCup_Color.png"},
    "M_EarlyR235_Pencils": {"baseColorSRGB": "#FFFFFF", "smoothness": .30, "metallic": 0, "baseMap": "Textures/T_EarlyR235_PencilCup_Color.png"}}}
(P / 'Materials.json').write_text(json.dumps(recipes, indent=2) + '\n')
meta(P / 'Materials.json.meta', R4 / 'Materials.json.meta')

# Chapter 1 (Art_v2): flat palette recipes, no maps. Used only so the rows can set the style's shadow amount per slot
# (artDetail path): with the default 0.9 the ivory gloves on the shaded bench read as violet-dark (first engine pass).
c1 = {"materialRecipes": {k: {"baseColorSRGB": v, "smoothness": 0} for k, v in [
    ("M_EarlyR235_Ivory", "#F5F0E7"), ("M_EarlyR235_Peach", "#E9A08E"), ("M_EarlyR235_Salmon", CAN_BODY), ("M_EarlyR235_Navy", "#20243A")]}}
(P / 'MaterialsC1.json').write_text(json.dumps(c1, indent=2) + '\n')
meta(P / 'MaterialsC1.json.meta', R4 / 'Materials.json.meta')
rec1 = (P / 'MaterialsC1.json').as_posix()
GLOVE_SHADE, PATCH_SHADE, CAN_SHADE = .75, .62, .72
rec = (P / 'Materials.json').as_posix()
rows = [
    {"levelId": "Level_C1M_07_WayBack", "roomId": "Room_C", "model": "EarlyDetailsR235/SM_EarlyR235_C1_WorkGloves",
     "name": "ArtPart_SM_EarlyR235_C1_WorkGloves", "position": {"x": -2.44, "y": 0.501, "z": -6.5}, "euler": {"x": 0, "y": 18, "z": 0},
     "recipes": rec1, "artDetail": True,
     "colors": [{"slot": "M_EarlyR235_Ivory", "hex": "#F5F0E7", "shade": GLOVE_SHADE}, {"slot": "M_EarlyR235_Peach", "hex": "#E9A08E", "shade": PATCH_SHADE}],
     "note": "Bench_C 东端，干完活摘下的一副象牙色布手套，下面一只掌心朝上露出桃色皮补片，上面一只搭在它小指上；约 25 x 28 cm。"},
    {"levelId": "Level_C1M_02_ShedHall", "roomId": "Room_Y", "model": "EarlyDetailsR235/SM_EarlyR235_C1_WateringCan",
     "name": "ArtPart_SM_EarlyR235_C1_WateringCan", "position": {"x": 4.53, "y": 0.002, "z": 3.6}, "euler": {"x": 0, "y": -90, "z": 0},
     "recipes": rec1, "artDetail": True,
     "colors": [{"slot": "M_EarlyR235_Salmon", "hex": CAN_BODY, "shade": CAN_SHADE}, {"slot": "M_EarlyR235_Ivory", "hex": "#F5F0E7", "shade": CAN_SHADE},
                {"slot": "M_EarlyR235_Navy", "hex": "#20243A"}],
     "note": "栅栏边种植床，浇完花放在床边的约 7 L 长嘴洒水壶（壶身 19 cm 径，带莲蓬头和顶提梁）。"},
    {"levelId": "Level_C4_School", "roomId": "Room_302", "model": "EarlyDetailsR235/SM_EarlyR235_C4_Abacus",
     "name": "ArtPart_SM_EarlyR235_C4_Abacus", "position": {"x": 1.6, "y": 0.752, "z": -0.34}, "euler": {"x": 0, "y": 90, "z": 0},
     "recipes": rec,
     "note": "后排中间课桌 W10，和搪瓷笔筒同一座位：数学课后没收好的 13 档学生算盘（32 x 14.5 x 2.5 cm），梁上拨着 1997。"},
    {"levelId": "Level_C4_School", "roomId": "Room_302", "model": "EarlyDetailsR235/SM_EarlyR235_C4_PencilCup",
     "name": "ArtPart_SM_EarlyR235_C4_PencilCup", "position": {"x": 1.55, "y": 0.752, "z": -0.07}, "euler": {"x": 0, "y": CUP_YAW, "z": 0},
     "recipes": rec,
     "note": "同一座位：当笔筒用的旧搪瓷杯（8 cm 径 x 10 cm），杯口和磕碰处掉瓷，插三支铅笔一支毛笔。"},
]
text = A.read_text()
pat = re.compile(r'(?m)^    \{[^\n]*"model": "(?:EarlyR[235]Proxy|EarlyDetailsR235)/[^\n]*\n')
first = pat.search(text)
at = first.start() if first else text.index('  "parts": [\n') + len('  "parts": [\n')
text = pat.sub('', text)   # rows go back where the first old one was (other rows keep their place)
text = text[:at] + ''.join('    ' + json.dumps(r, ensure_ascii=False) + ',\n' for r in rows) + text[at:]
json.loads(text); A.write_text(text)
print('[install] 4 props, ArtParts rows rewritten')
