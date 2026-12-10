"""Install the R6 finals (C4 Room_304 marking desk, C3 Room_X packing corner) into Assets + ArtParts.json. Run from the repo root.
Idempotent: removes earlier EarlyDetailsR6 / EarlyR6Proxy rows of the marking desk first, deterministic .meta guids.

  python3 Tools/Blender/EarlyDetailsR6/install_r6.py    # C4 marking desk + C3 packing corner finals (both committed)
The C3 graybox proxy (EarlyR6Proxy/, build_c3_packing_proxy.py) is retired: its row is removed, the FBX is not installed.
"""
from pathlib import Path
import json, re, shutil, sys, uuid

D = Path(__file__).resolve().parent / 'Production'
P = Path('Assets/_Project/Art/Models/Parts/EarlyDetailsR6')
R4 = Path('Assets/_Project/Art/Models/Parts/EarlyDetailsR4')
A = Path('Assets/_Project/Data/Styles/ArtParts.json')
NAME, TEXN = 'SM_EarlyR6_C4_MarkingDesk', 'T_EarlyR6_MarkingDesk_Color.png'


def meta(dst: Path, template: Path, ns='EarlyDetailsR6'):
    g = uuid.uuid5(uuid.NAMESPACE_URL, f'NULL SPACE {ns}/' + dst.as_posix()).hex
    dst.write_text(re.sub(r'(?m)^guid: .*', 'guid: ' + g, template.read_text()))


P.mkdir(exist_ok=True); (P / 'Textures').mkdir(exist_ok=True)
meta(Path(str(P) + '.meta'), Path(str(R4) + '.meta'))
meta(P / 'Textures.meta', R4 / 'Textures.meta')
if (D / (NAME + '.fbx')).exists(): shutil.copy2(D / (NAME + '.fbx'), P / (NAME + '.fbx'))
meta(P / (NAME + '.fbx.meta'), R4 / 'SM_EarlyR4_C4_MeasuringSet.fbx.meta')
if (D / 'Textures' / TEXN).exists(): shutil.copy2(D / 'Textures' / TEXN, P / 'Textures' / TEXN)
meta(P / 'Textures' / (TEXN + '.meta'), R4 / 'Textures' / 'T_EarlyR4_MeasuringWood_Color.png.meta')
recipes = {"materialRecipes": {
    "M_EarlyR6_Paper": {"baseColorSRGB": "#FFFFFF", "smoothness": .12, "metallic": 0, "baseMap": "Textures/" + TEXN},
    "M_EarlyR6_Pencil": {"baseColorSRGB": "#FFFFFF", "smoothness": .42, "metallic": 0, "baseMap": "Textures/" + TEXN}}}
(P / 'Materials.json').write_text(json.dumps(recipes, indent=2) + '\n')
meta(P / 'Materials.json.meta', R4 / 'Materials.json.meta')

rows = [{"levelId": "Level_C4_School", "roomId": "Room_304", "model": "EarlyDetailsR6/" + NAME, "name": "ArtPart_" + NAME,
         "position": {"x": -3.2, "y": 1.055, "z": -0.25}, "euler": {"x": 0, "y": 0, "z": 0},
         "recipes": (P / 'Materials.json').as_posix(),
         "note": "讲桌（SchoolLectern_304_E01）南端，老师批改到一半：五本错开的练习本（26 x 18.5 cm，五种旧封皮色，最上一本封皮角翻起）是没改的，"
                 "老师面前摊开一本在改（红勾、圈分），红蓝铅笔横在右页上；中间课桌凳上的书包就是交本子上来的那个学生的。避开粉笔盒和板擦。"}]
C3 = 'SM_EarlyR6_C3_PackingCorner'
shutil.copy2(D / (C3 + '.fbx'), P / (C3 + '.fbx'))
meta(P / (C3 + '.fbx.meta'), R4 / 'SM_EarlyR4_C3_ClothRabbit.fbx.meta')
rows.append({"levelId": "Level_C3_T2_SelfFold", "roomId": "Room_X", "model": "EarlyDetailsR6/" + C3, "name": "ArtPart_" + C3,
             "position": {"x": 2.43, "y": 0.0, "z": -1.66}, "euler": {"x": 0, "y": 0, "z": 0},
             "colors": [{"slot": "M_EarlyR6_Navy", "hex": "#27406F"}, {"slot": "M_EarlyR6_Ivory", "hex": "#FBF5E4"},
                        {"slot": "M_EarlyR6_Cream", "hex": "#F3E6C4"}, {"slot": "M_EarlyR6_Teal", "hex": "#3E9E9A"}],
             "note": "打包角（R6 正式件，用户 2026-12-07 批准灰盒 v2）：柜子北面、靠东墙，有人把被褥和东西打好包等搬走。"
                     "地上一床叠好的藏蓝棉被（56 x 42 x 15 cm，三层圆折边朝屋里），上面一个奶白纸包（38 x 27 x 12 cm，青绿绳十字捆，"
                     "两头折角压在绳下），最上一个小的米黄纸包（26 x 19 x 8 cm，藏蓝绳 + 扁蝴蝶结）。全部平放，没有竖杆 / 把手 / 圆钮；近景件。"})
text = A.read_text()
pat = re.compile(r'(?m)^    \{[^\n]*"model": "(?:EarlyR6Proxy|EarlyDetailsR6)/[^\n]*\n')
first = pat.search(text)
at = first.start() if first else text.index('  "parts": [\n') + len('  "parts": [\n')
text = pat.sub('', text)
text = text[:at] + ''.join('    ' + json.dumps(r, ensure_ascii=False) + ',\n' for r in rows) + text[at:]
json.loads(text); A.write_text(text)
print('[install r6]', [r['model'] for r in rows])
