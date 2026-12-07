"""Copy the two chapter-3 finals into Assets and write their ArtParts rows (idempotent: replaces its own rows).
Run from the repo root: python3 Tools/Blender/EarlyDetailsR235Ch3/install_r235_ch3.py"""
from pathlib import Path
import json, re, shutil, uuid

D = Path(__file__).resolve().parent
P = Path('Assets/_Project/Art/Models/Parts/EarlyDetailsR235Ch3')
R4 = Path('Assets/_Project/Art/Models/Parts/EarlyDetailsR4')
A = Path('Assets/_Project/Data/Styles/ArtParts.json')


def metacopy(dst, template):
    g = uuid.uuid5(uuid.NAMESPACE_URL, 'NULL SPACE EarlyDetailsR235Ch3/' + dst.as_posix()).hex
    dst.write_text(re.sub(r'(?m)^guid: .*', 'guid: ' + g, template.read_text()))


P.mkdir(exist_ok=True)
metacopy(Path(str(P) + '.meta'), Path(str(R4) + '.meta'))
C = 'M_EarlyR235_'
ROWS = [
    ('SM_EarlyR235_C3_GlassesCase', 'Level_C3_T3_TwoTickets', 'Room_V', (0.30, 0.8, -4.05), 8,
     [('Navy', '#27406F'), ('Cream', '#F3E6C4'), ('Ink', '#1D1B20')],
     '南窗窗台内侧：有人在窗边看过书，眼镜收回盒里没扣上。藏蓝硬壳、奶白内衬、墨色圆框，盖子朝屋里半开；整盒在玻璃（z≈−4.125）的屋内一侧。'),
    ('SM_EarlyR235_C3_Cap', 'Level_C3_T3_TwoTickets', 'Room_X', (-3.35, 1.6, -3.4), 140,
     [('Ochre', '#E3A94B'), ('Navy', '#27406F')],
     '柜顶（1.6 m）：进门随手扔上去的六片帽，赭黄帽身、藏蓝帽檐和顶扣；整帽放大 1.2 倍、帽檐 12 cm 并下垂，朝东南侧向伸出（与两个机位视线约成 85–95°），从屋里平视读侧影，不是圆面包。'),
]
rows = []
for model, level, room, xyz, yaw, colors, note in ROWS:
    fn = model + '.fbx'
    shutil.copy2(D / 'Production' / fn, P / fn)
    metacopy(P / (fn + '.meta'), R4 / 'SM_EarlyR4_C3_ClothRabbit.fbx.meta')
    rows.append({"levelId": level, "roomId": room, "model": "EarlyDetailsR235Ch3/" + model, "name": "ArtPart_" + model,
                 "position": dict(zip('xyz', xyz)), "euler": {"x": 0, "y": yaw, "z": 0},
                 "colors": [{"slot": C + s, "hex": h} for s, h in colors], "note": note})
text = A.read_text()
# drop graybox proxy rows for these two items and any earlier rows of ours
text = re.sub(r'(?m)^    \{[^\n]*"model": "(?:EarlyR2Proxy/SM_EarlyR2Proxy_Glasses|EarlyR3Proxy/SM_EarlyR3Proxy_Cap|EarlyDetailsR235Ch3/[^"]*)"[^\n]*\n', '', text)
head = '  "parts": [\n'
assert text.count(head) == 1
text = text.replace(head, head + ''.join('    ' + json.dumps(r, ensure_ascii=False) + ',\n' for r in rows))
json.loads(text)
A.write_text(text)
print('installed', [r['model'] for r in rows])
