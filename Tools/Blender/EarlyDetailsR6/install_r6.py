"""Install the R6 chapter-4 final (Room_304 marking desk) into Assets + ArtParts.json. Run from the repo root.
Idempotent: removes earlier EarlyDetailsR6 / EarlyR6Proxy rows of the marking desk first, deterministic .meta guids.

  python3 Tools/Blender/EarlyDetailsR6/install_r6.py            # final C4 only (what is committed)
  python3 Tools/Blender/EarlyDetailsR6/install_r6.py --proxy    # also the C3 packing-corner graybox proxy row + FBX
                                                                # (EarlyR6Proxy/, NOT committed: graybox for approval)
"""
from pathlib import Path
import json, re, shutil, sys, uuid

D = Path(__file__).resolve().parent / 'Production'
P = Path('Assets/_Project/Art/Models/Parts/EarlyDetailsR6')
PX = Path('Assets/_Project/Art/Models/Parts/EarlyR6Proxy')
R4 = Path('Assets/_Project/Art/Models/Parts/EarlyDetailsR4')
A = Path('Assets/_Project/Data/Styles/ArtParts.json')
NAME, TEXN = 'SM_EarlyR6_C4_MarkingDesk', 'T_EarlyR6_MarkingDesk_Color.png'
PROXY = 'SM_EarlyR6Proxy_C3_PackingCorner'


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
if '--proxy' in sys.argv:
    PX.mkdir(exist_ok=True)
    meta(Path(str(PX) + '.meta'), Path(str(R4) + '.meta'), 'EarlyR6Proxy')
    shutil.copy2(D / (PROXY + '.fbx'), PX / (PROXY + '.fbx'))
    meta(PX / (PROXY + '.fbx.meta'), R4 / 'SM_EarlyR4_C3_ClothRabbit.fbx.meta', 'EarlyR6Proxy')
    rows.append({"levelId": "Level_C3_T2_SelfFold", "roomId": "Room_X", "model": "EarlyR6Proxy/" + PROXY, "name": "ArtPart_" + PROXY,
                 "position": {"x": 2.43, "y": 0.0, "z": -1.66}, "euler": {"x": 0, "y": 0, "z": 0},
                 "colors": [{"slot": "M_EarlyR6P_Navy", "hex": "#27406F"}, {"slot": "M_EarlyR6P_Kraft", "hex": "#D99A4E"},
                            {"slot": "M_EarlyR6P_Cream", "hex": "#F3E6C4"}],
                 "note": "R6 灰盒 v2（不提交）：打包角，柜北侧贴墙，叠好的藏蓝棉被 + 两个牛皮纸捆扎包，全部平放。"})
text = A.read_text()
pat = re.compile(r'(?m)^    \{[^\n]*"model": "(?:EarlyR6Proxy|EarlyDetailsR6)/[^\n]*\n')
first = pat.search(text)
at = first.start() if first else text.index('  "parts": [\n') + len('  "parts": [\n')
text = pat.sub('', text)
text = text[:at] + ''.join('    ' + json.dumps(r, ensure_ascii=False) + ',\n' for r in rows) + text[at:]
json.loads(text); A.write_text(text)
print('[install r6]', [r['model'] for r in rows])
