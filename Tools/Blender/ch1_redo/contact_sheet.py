"""Contact sheet: each direction's two renders next to two chapter-5 engine screenshots (the quality bar).
Usage: python3 Tools/Blender/ch1_redo/contact_sheet.py  ->  Screenshots/ch1_redo/compare_with_ch5.jpg"""
import os
from PIL import Image, ImageDraw, ImageFont

R = "Screenshots/ch1_redo"
rows = [("A 光匣 清水混凝土", ["A_concrete_hero.png", "A_concrete_cube.png"]),
        ("B 展亭 石材自由平面", ["B_pavilion_hero.png", "B_pavilion_cube.png"]),
        ("C 校准所 仪器馆", ["C_calibration_hero.png", "C_calibration_cube.png"]),
        ("基准：第 5 章（引擎内）", ["../c5_playtest/D06_H1_enter.jpg", "../c5_playtest/Y11_H1_night.jpg"])]
W, H, PAD, LAB = 640, 360, 8, 34
sheet = Image.new("RGB", (2 * W + 3 * PAD, len(rows) * (H + LAB + PAD) + PAD), (24, 24, 28))
d = ImageDraw.Draw(sheet)
font = None
for f in ("/System/Library/Fonts/PingFang.ttc", "/System/Library/Fonts/STHeiti Medium.ttc", "/System/Library/Fonts/Hiragino Sans GB.ttc"):
    if os.path.exists(f):
        font = ImageFont.truetype(f, 22)
        break
for i, (label, files) in enumerate(rows):
    y = PAD + i * (H + LAB + PAD)
    d.text((PAD, y + 4), label, fill=(235, 230, 220), font=font)
    for j, fn in enumerate(files):
        im = Image.open(os.path.join(R, fn)).convert("RGB")
        im = im.resize((W, int(im.height * W / im.width)))
        im = im.crop((0, 0, W, min(H, im.height)))
        sheet.paste(im, (PAD + j * (W + PAD), y + LAB))
sheet.save(os.path.join(R, "compare_with_ch5.jpg"), quality=90)
print("ok")
