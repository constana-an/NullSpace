"""Textures for the chapter 4 interior dressing (Editor/SchoolDressing.cs): student work in 503, the atlas in 301, the G3
hoarding notice, washroom tiles, desk wear, the anti-slip frit on 403's glass hatch and the lecture theatre's tier
section (Room_LT). Plain PIL, no Blender; NOT one of the compiled-room scripts (shash.py ROOM_SCRIPTS), so editing it
never makes a compiled room stale.

  python3 Tools/Blender/school/dressing/gen_dressing_textures.py            (writes Assets/_Project/Art/Textures/SchoolDressing)

Needs LocalFonts/NotoSansSC/instances/NotoSansSC-{Regular,Bold}.ttf (local only, OFL; the PNGs are committed, so the
game and the generator in Unity never need the fonts). No real names: work is credited to a class and a group.
"""
import json
import math
import os
import random

from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "../../../.."))
OUT = os.path.join(ROOT, "Assets/_Project/Art/Textures/SchoolDressing")
FONTS = os.path.join(ROOT, "LocalFonts/NotoSansSC/instances")
LEVEL = os.path.join(ROOT, "Assets/_Project/Data/Levels/Level_C4_School.json")

# Room_LT tier section (keep in step with SchoolDressing.cs LtTiers*): front flat from +X wall to TIER_X0, then TIER_ROWS
# rows rising toward -X, each TIER_RISE high.
LT_HALF = 3.85
TIER_X0 = 1.6
TIER_ROWS = 7
TIER_RISE = 0.5857


def font(size, bold=False):
    return ImageFont.truetype(os.path.join(FONTS, "NotoSansSC-Bold.ttf" if bold else "NotoSansSC-Regular.ttf"), size)


def save(img, name):
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, name)
    img.save(path, optimize=True)
    print("TEX", name, img.size)


def paper(w, h, tint=(246, 243, 233), seed=0):
    rnd = random.Random(seed)
    img = Image.new("RGB", (w, h), tint)
    px = img.load()
    for _ in range(w * h // 6):
        x, y = rnd.randrange(w), rnd.randrange(h)
        d = rnd.randint(-6, 4)
        r, g, b = px[x, y]
        px[x, y] = (max(0, min(255, r + d)), max(0, min(255, g + d)), max(0, min(255, b + d)))
    return img


def centred(d, x, y, text, f, fill):
    w = d.textlength(text, font=f)
    d.text((x - w / 2, y), text, font=f, fill=fill)


def wrap(d, x, y, width, text, f, fill, lead):
    line = ""
    for ch in text:
        if d.textlength(line + ch, font=f) > width:
            d.text((x, y), line, font=f, fill=fill)
            y += lead
            line = ""
        line += ch
    if line:
        d.text((x, y), line, font=f, fill=fill)
        y += lead
    return y


def credit(d, w, h, text, ribbon=None):
    f = font(22)
    d.rectangle((24, h - 70, w - 24, h - 26), fill=(255, 255, 255), outline=(150, 150, 150), width=2)
    centred(d, w / 2, h - 66, text, f, (60, 60, 60))
    if ribbon:
        d.polygon([(w - 120, 0), (w - 60, 0), (w - 60, 120), (w - 90, 100), (w - 120, 120)], fill=(196, 53, 43))
        fr = font(24, True)
        for i, ch in enumerate(ribbon):
            centred(d, w - 90, 8 + i * 28, ch, fr, (255, 236, 160))


# ------------------------------------------------------------------------------------------------ 503: student work

def poster_water():
    w, h = 512, 1024
    img = paper(w, h, (226, 240, 247), 1)
    d = ImageDraw.Draw(img)
    # crayon-ish water drop with a face
    cx, cy = w / 2, 430
    pts = []
    for i in range(80):
        t = i / 80 * 2 * math.pi
        r = 150
        x = cx + r * math.sin(t) * (1 if math.cos(t) < 0 else 1 - 0.7 * math.cos(t) ** 3 * 0)
        y = cy - r * math.cos(t) * (1.6 if math.cos(t) > 0 else 1.0)
        if math.cos(t) > 0:
            x = cx + r * math.sin(t) * (1 - math.cos(t)) ** 0.9
        pts.append((x, y))
    d.polygon(pts, fill=(84, 160, 214), outline=(30, 90, 150))
    d.ellipse((cx - 80, cy - 40, cx - 40, cy + 0), fill=(255, 255, 255))
    d.ellipse((cx - 68, cy - 26, cx - 52, cy - 10), fill=(20, 40, 60))
    d.ellipse((cx + 30, cy - 40, cx + 70, cy + 0), fill=(255, 255, 255))
    d.ellipse((cx + 42, cy - 26, cx + 58, cy - 10), fill=(20, 40, 60))
    d.arc((cx - 50, cy + 10, cx + 50, cy + 80), 20, 160, fill=(20, 40, 60), width=6)
    d.ellipse((cx - 110, cy - 120, cx - 80, cy - 70), fill=(180, 220, 245))
    # a dripping tap at the top
    d.rectangle((cx - 90, 120, cx + 40, 150), fill=(150, 160, 170), outline=(80, 90, 100), width=3)
    d.rectangle((cx + 10, 150, cx + 40, 200), fill=(150, 160, 170), outline=(80, 90, 100), width=3)
    d.ellipse((cx + 15, 215, cx + 35, 245), fill=(84, 160, 214))
    ft = font(72, True)
    centred(d, w / 2, 640, "节约用水", ft, (30, 90, 150))
    centred(d, w / 2, 730, "从我做起", font(56, True), (214, 90, 60))
    centred(d, w / 2, 820, "一滴水 · 一份心", font(30), (60, 90, 110))
    credit(d, w, h, "高一（2）班 第三小组")
    save(img, "TEX_Dress_Exhibit_Poster.png")


def essay_noise():
    w, h = 512, 1024
    img = paper(w, h, (248, 246, 238), 2)
    d = ImageDraw.Draw(img)
    d.rectangle((0, 0, w, 130), fill=(52, 98, 140))
    centred(d, w / 2, 16, "研究性学习", font(28), (220, 235, 245))
    centred(d, w / 2, 56, "校园噪声的测量与分析", font(40, True), (255, 255, 255))
    f = font(19)
    y = 150
    d.text((30, y), "一、研究背景", font=font(22, True), fill=(40, 40, 40))
    y += 34
    y = wrap(d, 30, y, w - 60, "课间走廊里很吵，午休时却很安静。我们想知道校园里不同地点、不同时间的噪声到底有多大，"
             "以及教室门窗开关对室内声音的影响。", f, (50, 50, 50), 28)
    y += 10
    d.text((30, y), "二、测量方法", font=font(22, True), fill=(40, 40, 40))
    y += 34
    y = wrap(d, 30, y, w - 60, "用声级计在操场、走廊、教室、图书馆各测三次，每次一分钟，取平均值，单位为分贝。", f, (50, 50, 50), 28)
    y += 14
    # bar chart
    d.text((30, y), "三、测量结果（分贝）", font=font(22, True), fill=(40, 40, 40))
    y += 40
    base = y + 220
    d.line((60, y, 60, base), fill=(60, 60, 60), width=3)
    d.line((60, base, w - 30, base), fill=(60, 60, 60), width=3)
    bars = (("操场", 72, (214, 120, 70)), ("走廊", 68, (230, 170, 60)), ("教室", 55, (90, 160, 110)), ("图书馆", 38, (80, 130, 190)))
    for i, (name, v, c) in enumerate(bars):
        x0 = 85 + i * 100
        top = base - v * 2.8
        d.rectangle((x0, top, x0 + 60, base), fill=c, outline=(50, 50, 50), width=2)
        centred(d, x0 + 30, top - 28, str(v), font(20, True), (40, 40, 40))
        centred(d, x0 + 30, base + 6, name, font(18), (40, 40, 40))
    y = base + 44
    d.text((30, y), "四、结论", font=font(22, True), fill=(40, 40, 40))
    y += 34
    wrap(d, 30, y, w - 60, "关上门窗能让教室里的噪声降低约十五分贝。建议课间轻声慢步，给楼上楼下的同学留一份安静。", f, (50, 50, 50), 28)
    # award stamp over the empty top-right of the chart
    stamp = Image.new("RGBA", (150, 64), (0, 0, 0, 0))
    sd = ImageDraw.Draw(stamp)
    sd.rounded_rectangle((2, 2, 147, 61), 8, outline=(200, 40, 36, 230), width=5)
    centred(sd, 75, 6, "一等奖", font(36, True), (200, 40, 36, 230))
    stamp = stamp.rotate(12, expand=True, resample=Image.BICUBIC)
    img.paste(stamp, (w - 190, base - 230), stamp)
    credit(d, w, h, "高二（3）班 第二小组")
    save(img, "TEX_Dress_Exhibit_Essay.png")


def circuit():
    w, h = 512, 1024
    img = paper(w, h, (240, 244, 248), 3)
    d = ImageDraw.Draw(img)
    for x in range(0, w, 24):
        d.line((x, 0, x, h), fill=(214, 226, 238), width=1)
    for y in range(0, h, 24):
        d.line((0, y, w, y), fill=(214, 226, 238), width=1)
    centred(d, w / 2, 40, "简易光控路灯", font(44, True), (30, 50, 90))
    centred(d, w / 2, 104, "电路设计图", font(30), (30, 50, 90))
    ink, red = (25, 40, 80), (200, 50, 40)
    L = dict(width=4, fill=ink)
    # loop: battery left, LDR + R top, transistor right, LED bottom
    x0, x1, y0, y1 = 80, 430, 230, 640
    d.line((x0, y0, x1, y0), **L)
    d.line((x0, y1, x1, y1), **L)
    d.line((x0, y0, x0, 400), **L)
    d.line((x0, 450, x0, y1), **L)
    # battery
    d.line((x0 - 34, 400, x0 + 34, 400), width=5, fill=ink)
    d.line((x0 - 18, 420, x0 + 18, 420), width=8, fill=ink)
    d.line((x0 - 34, 440, x0 + 34, 440), width=5, fill=ink)
    d.line((x0 - 18, 460, x0 + 18, 460), width=8, fill=ink)
    d.text((x0 + 40, 410), "6V", font=font(24, True), fill=red)
    # LDR on the top wire
    d.rectangle((170, y0 - 22, 250, y0 + 22), fill=(240, 244, 248), outline=ink, width=4)
    for k in range(2):
        d.line((180 + k * 22, y0 - 70, 200 + k * 22, y0 - 34), width=3, fill=(220, 150, 30))
        d.polygon([(200 + k * 22, y0 - 34), (190 + k * 22, y0 - 44), (204 + k * 22, y0 - 46)], fill=(220, 150, 30))
    d.text((176, y0 + 28), "光敏电阻", font=font(18), fill=ink)
    # resistor
    d.rectangle((300, y0 - 16, 370, y0 + 16), fill=(240, 244, 248), outline=ink, width=4)
    d.text((316, y0 + 22), "R1 10k", font=font(18), fill=ink)
    # transistor on the right
    d.ellipse((x1 - 60, 380, x1 + 30, 470), outline=ink, width=4)
    d.line((x1 - 40, 395, x1 - 40, 455), width=5, fill=ink)
    d.line((x1 - 40, 410, x1, y0 + 160), width=4, fill=ink)
    d.line((x1 - 40, 440, x1, 480), width=4, fill=ink)
    d.line((x1, y0, x1, y0 + 160), **L)
    d.line((x1, 480, x1, y1), **L)
    d.line((x1 - 90, 425, x1 - 40, 425), **L)
    d.line((x1 - 90, 425, x1 - 90, y0), **L)
    d.text((x1 - 50, 480), "VT 9013", font=font(18), fill=ink)
    # LED at the bottom
    cx = 260
    d.polygon([(cx - 26, y1 - 26), (cx - 26, y1 + 26), (cx + 20, y1)], outline=ink, fill=(250, 220, 90))
    d.line((cx + 22, y1 - 26, cx + 22, y1 + 26), width=5, fill=ink)
    for k in range(2):
        d.line((cx + k * 18, y1 - 34, cx + 18 + k * 18, y1 - 62), width=3, fill=red)
    d.text((cx - 40, y1 + 34), "LED 路灯", font=font(18), fill=ink)
    f = font(20)
    y = 730
    for line in ("原理：天黑时光敏电阻阻值变大，", "三极管导通，路灯自动点亮；", "天亮后自动熄灭。", "材料费：12.5 元"):
        d.text((40, y), line, font=f, fill=(40, 50, 70))
        y += 34
    credit(d, w, h, "高二（1）班 物理兴趣组")
    save(img, "TEX_Dress_Exhibit_Circuit.png")


def ginkgo():
    w, h = 512, 1024
    img = paper(w, h, (250, 247, 236), 4)
    d = ImageDraw.Draw(img, "RGBA")
    rnd = random.Random(7)
    # watercolour leaves: fans on stems
    def leaf(cx, cy, r, ang, col):
        pts = [(cx, cy)]
        for i in range(31):
            a = ang - 0.75 + 1.5 * i / 30
            rr = r * (0.9 + 0.12 * math.sin(i * 0.9)) * (0.82 if abs(i - 15) < 2 else 1)
            pts.append((cx + rr * math.sin(a), cy - rr * math.cos(a)))
        d.polygon(pts, fill=col + (200,), outline=(150, 120, 40, 255))
        for i in range(9):
            a = ang - 0.7 + 1.4 * i / 8
            d.line((cx, cy, cx + r * 0.95 * math.sin(a), cy - r * 0.95 * math.cos(a)), fill=(170, 140, 50, 140), width=1)
        d.line((cx, cy, cx - 50 * math.sin(ang), cy + 50 * math.cos(ang)), fill=(120, 100, 40, 255), width=4)
    d.line((120, 760, 260, 230), fill=(120, 95, 60, 255), width=9)
    d.line((200, 470, 380, 360), fill=(120, 95, 60, 255), width=6)
    cols = [(232, 196, 60), (214, 180, 50), (160, 190, 80), (240, 210, 90)]
    for (x, y, r, a) in ((260, 240, 70, 0.3), (330, 330, 60, 0.9), (390, 370, 55, 1.4), (200, 360, 64, -0.6),
                         (170, 520, 70, -0.9), (300, 450, 58, 0.5), (130, 650, 60, -1.2), (240, 600, 62, 0.2)):
        leaf(x, y, r, a, rnd.choice(cols))
    centred(d, w / 2, 40, "校园植物写生", font(40, True), (90, 110, 50))
    centred(d, w / 2, 100, "银杏 Ginkgo biloba", font(24), (110, 110, 80))
    f = font(19)
    y = 790
    for line in ("银杏叶呈扇形，叶脉二叉分枝。", "秋天叶片由绿转黄，", "教学楼前那两棵已有四十多年。"):
        d.text((40, y), line, font=f, fill=(70, 70, 50))
        y += 32
    credit(d, w, h, "高一（4）班 美术社")
    save(img, "TEX_Dress_Exhibit_Ginkgo.png")


def sun_record():
    w, h = 512, 1024
    img = paper(w, h, (247, 244, 236), 5)
    d = ImageDraw.Draw(img)
    centred(d, w / 2, 36, "太阳高度角观测记录", font(38, True), (150, 70, 30))
    centred(d, w / 2, 94, "立杆测影 · 十一月", font(24), (110, 80, 60))
    # gnomon + shadows
    gx, gy = 256, 470
    d.line((40, gy, w - 40, gy), fill=(80, 70, 60), width=3)
    d.line((gx, gy, gx, gy - 160), fill=(60, 50, 40), width=6)
    for i, (L, c) in enumerate(((260, (90, 120, 190)), (200, (120, 150, 200)), (160, (230, 150, 60)), (210, (200, 110, 70)))):
        a = math.radians(-60 + i * 40)
        d.line((gx, gy, gx + L * math.sin(a) * 0.9, gy + 30 + i * 6), fill=c, width=4)
    d.arc((gx - 200, gy - 330, gx + 200, gy + 70), 200, 340, fill=(230, 160, 40), width=4)
    for k in range(5):
        a = math.radians(205 + k * 32)
        x, y = gx + 200 * math.cos(a), gy - 130 + 200 * math.sin(a)
        d.ellipse((x - 14, y - 14, x + 14, y + 14), fill=(250, 200, 60), outline=(200, 130, 30), width=2)
    # table
    rows = (("时间", "影长", "高度角"), ("9:00", "1.62 m", "31.7°"), ("11:00", "1.05 m", "43.6°"),
            ("12:00", "0.98 m", "45.6°"), ("14:00", "1.21 m", "39.6°"), ("16:00", "2.35 m", "23.0°"))
    y = 560
    for i, r in enumerate(rows):
        f = font(21, i == 0)
        d.rectangle((40, y, w - 40, y + 38), outline=(120, 110, 100), width=2, fill=(236, 228, 210) if i == 0 else None)
        for j, cell in enumerate(r):
            centred(d, 40 + (w - 80) * (j + 0.5) / 3, y + 6, cell, f, (50, 45, 40))
        y += 38
    d.text((40, y + 18), "杆高 1.00 m。正午前后影子最短。", font=font(19), fill=(70, 60, 50))
    credit(d, w, h, "高二（3）班 地理小组")
    save(img, "TEX_Dress_Exhibit_Sun.png")


# ------------------------------------------------------------------------------------------------ 301: atlas

def atlas():
    w, h = 1024, 704
    img = Image.new("RGB", (w, h), (244, 240, 228))
    d = ImageDraw.Draw(img)
    # left page: graticule globe
    cx, cy, r = 256, 330, 210
    d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=(170, 210, 236), outline=(60, 90, 130), width=3)
    rnd = random.Random(11)
    for _ in range(5):        # land blobs
        bx, by = cx + rnd.randint(-140, 140), cy + rnd.randint(-140, 140)
        pts = []
        for i in range(24):
            a = i / 24 * 2 * math.pi
            rr = rnd.randint(35, 75)
            x, y = bx + rr * math.cos(a), by + rr * 0.8 * math.sin(a)
            if (x - cx) ** 2 + (y - cy) ** 2 < (r - 6) ** 2:
                pts.append((x, y))
        if len(pts) > 3:
            d.polygon(pts, fill=(196, 214, 150), outline=(120, 140, 90))
    for k in range(-2, 3):
        if k == 0:
            d.line((cx, cy - r, cx, cy + r), fill=(80, 110, 150), width=2)
        else:
            rx = r * (1 - abs(k) * 0.4)
            d.ellipse((cx - rx, cy - r, cx + rx, cy + r), outline=(80, 110, 150), width=1)
        y = cy + k * r * 0.38
        hw = math.sqrt(max(0, r * r - (y - cy) ** 2))
        d.line((cx - hw, y, cx + hw, y), fill=(80, 110, 150), width=2 if k == 0 else 1)
    centred(d, 256, 40, "地球的经纬网", font(34, True), (40, 60, 90))
    d.text((60, 580), "赤道  0°", font=font(22), fill=(60, 70, 90))
    d.text((60, 616), "本初子午线  0°", font=font(22), fill=(60, 70, 90))
    d.text((240, 660), "12", font=font(20), fill=(90, 90, 90))
    # right page: contour map with hypsometric tints
    ox = 512
    d.rectangle((ox + 30, 90, w - 30, 600), fill=(150, 196, 228))
    cols = [(150, 196, 228), (140, 190, 120), (188, 210, 130), (228, 214, 140), (214, 170, 110), (180, 130, 90), (150, 100, 80)]
    hx, hy = ox + 260, 330
    for lvl in range(1, 7):
        pts = []
        for i in range(60):
            a = i / 60 * 2 * math.pi
            rr = (220 - lvl * 32) * (1 + 0.18 * math.sin(3 * a + lvl) + 0.1 * math.cos(5 * a))
            pts.append((hx + rr * math.cos(a) * 1.05, hy + rr * math.sin(a) * 0.9))
        d.polygon(pts, fill=cols[lvl], outline=(110, 80, 60))
    d.text((hx - 18, hy - 14), "▲", font=font(24), fill=(80, 40, 30))
    d.text((hx + 12, hy - 12), "1520", font=font(18), fill=(60, 40, 30))
    d.line((ox + 380, 580, ox + 480, 580), fill=(40, 40, 40), width=3)
    d.text((ox + 382, 548), "0  5 km", font=font(18), fill=(40, 40, 40))
    centred(d, ox + 256, 40, "等高线地形图", font(34, True), (40, 60, 90))
    d.rectangle((ox + 40, 616, ox + 470, 680), outline=(120, 110, 100), width=1)
    for i, c in enumerate(cols[1:]):
        d.rectangle((ox + 50 + i * 68, 628, ox + 104 + i * 68, 648), fill=c, outline=(90, 90, 90))
        d.text((ox + 56 + i * 68, 650), str((i + 1) * 200), font=font(16), fill=(60, 60, 60))
    d.text((w - 70, 660), "13", font=font(20), fill=(90, 90, 90))
    # gutter shadow
    for k in range(30):
        c = 244 - int((30 - k) * 2.2)
        d.line((512 - 30 + k, 0, 512 - 30 + k, h), fill=(c, c - 4, c - 14))
        d.line((512 + 30 - k, 0, 512 + 30 - k, h), fill=(c, c - 4, c - 14))
    save(img, "TEX_Dress_Atlas.png")


# ------------------------------------------------------------------------------------------------ G3: hoarding

def hoarding_sign():
    w, h = 512, 704
    img = Image.new("RGB", (w, h), (250, 250, 246))
    d = ImageDraw.Draw(img)
    d.rectangle((0, 0, w, 150), fill=(205, 40, 36))
    centred(d, w / 2, 22, "施工中", font(90, True), (255, 255, 255))
    # warning triangle
    cx, cy = w / 2, 330
    d.polygon([(cx, cy - 150), (cx - 170, cy + 140), (cx + 170, cy + 140)], fill=(250, 204, 30), outline=(20, 20, 20))
    d.polygon([(cx, cy - 110), (cx - 130, cy + 115), (cx + 130, cy + 115)], fill=None, outline=(20, 20, 20))
    d.line((cx - 5, cy - 110, cx + 5, cy - 110), fill=(20, 20, 20), width=14)
    d.rectangle((cx - 12, cy - 60, cx + 12, cy + 50), fill=(20, 20, 20))
    d.ellipse((cx - 15, cy + 68, cx + 15, cy + 98), fill=(20, 20, 20))
    centred(d, w / 2, 500, "注意安全", font(84, True), (20, 20, 20))
    centred(d, w / 2, 616, "前方施工  请绕行", font(40), (60, 60, 60))
    d.rectangle((6, 6, w - 7, h - 7), outline=(30, 30, 30), width=6)
    save(img, "TEX_Dress_HoardingSign.png")


def hoarding_banner():
    w, h = 1024, 128
    img = Image.new("RGB", (w, h), (246, 246, 242))
    d = ImageDraw.Draw(img)
    centred(d, w / 2, 14, "安全生产  文明施工", font(80, True), (32, 92, 160))
    save(img, "TEX_Dress_HoardingBanner.png")


def hazard():
    w, h = 256, 64
    img = Image.new("RGB", (w, h), (250, 200, 30))
    d = ImageDraw.Draw(img)
    for k in range(-2, 8):
        x = k * 64
        d.polygon([(x, h), (x + 32, h), (x + 32 + h, 0), (x + h, 0)], fill=(25, 25, 25))
    save(img, "TEX_Dress_Hazard.png")


# ------------------------------------------------------------------------------------------------ T5: tiles

def wall_tiles():
    # one texture = 2 x 3 tiles of 200 x 300 mm (0.4 x 0.9 m tile repeat handled by the material tiling)
    w, h = 512, 768
    img = Image.new("RGB", (w, h), (238, 240, 238))
    d = ImageDraw.Draw(img)
    rnd = random.Random(21)
    for i in range(2):
        for j in range(3):
            v = 240 + rnd.randint(-4, 3)
            x0, y0 = i * 256, j * 256
            d.rectangle((x0 + 3, y0 + 3, x0 + 252, y0 + 252), fill=(v, v + 1, v))
            d.line((x0 + 10, y0 + 12, x0 + 120, y0 + 12), fill=(250, 251, 250), width=3)
    for i in range(3):
        d.line((i * 256, 0, i * 256, h), fill=(176, 180, 176), width=6)
    for j in range(4):
        d.line((0, j * 256, w, j * 256), fill=(176, 180, 176), width=6)
    save(img, "TEX_Dress_WallTiles.png")


def floor_tiles():
    w, h = 512, 512
    img = Image.new("RGB", (w, h), (176, 178, 174))
    d = ImageDraw.Draw(img)
    rnd = random.Random(22)
    for i in range(2):
        for j in range(2):
            v = 182 + rnd.randint(-6, 6)
            d.rectangle((i * 256 + 3, j * 256 + 3, i * 256 + 252, j * 256 + 252), fill=(v, v + 2, v - 2))
            for _ in range(500):
                x, y = i * 256 + rnd.randint(6, 250), j * 256 + rnd.randint(6, 250)
                g = v + rnd.randint(-22, 10)
                d.point((x, y), fill=(g, g, g))
    for k in range(3):
        d.line((k * 256, 0, k * 256, h), fill=(120, 122, 118), width=6)
        d.line((0, k * 256, w, k * 256), fill=(120, 122, 118), width=6)
    save(img, "TEX_Dress_FloorTiles.png")


def water_sign():
    w, h = 512, 256
    img = Image.new("RGB", (w, h), (246, 248, 246))
    d = ImageDraw.Draw(img)
    d.rectangle((0, 0, w, 70), fill=(40, 120, 180))
    centred(d, w / 2, 6, "节约用水", font(46, True), (255, 255, 255))
    centred(d, w / 2, 96, "洗手后请随手关闭水龙头", font(30), (40, 60, 80))
    d.ellipse((w / 2 - 22, 160, w / 2 + 22, 222), fill=(84, 160, 214))
    d.polygon([(w / 2 - 20, 182), (w / 2, 140), (w / 2 + 20, 182)], fill=(84, 160, 214))
    d.rectangle((4, 4, w - 5, h - 5), outline=(40, 120, 180), width=6)
    save(img, "TEX_Dress_WaterSign.png")


# ------------------------------------------------------------------------------------------------ wear, paper, frit

def wear_blob():
    """Desk top where forearms rest: the varnish worn through to bare wood (lighter, warmer, an irregular core that
    fades slowly), fine rubbing streaks along the desk, and a darker grime ring where the rubbing stops."""
    w, h = 512, 256
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    px = img.load()
    rnd = random.Random(31)
    streak = [0.82 + 0.18 * rnd.random() for _ in range(h)]
    harm = [(k, rnd.uniform(0.05, 0.11) / k ** 0.5, rnd.uniform(0, 2 * math.pi)) for k in (2, 3, 5, 7)]
    for y in range(h):
        for x in range(w):
            u, v = (x - w / 2) / (w / 2), (y - h / 2) / (h / 2)
            r = math.sqrt(u * u + v * v)
            ang = math.atan2(v, u)
            r /= 1.0 + sum(a * math.sin(k * ang + ph) for k, a, ph in harm)
            core = 1.0 - smooth(0.35, 0.78, r)
            ring = math.exp(-((r - 0.80) / 0.075) ** 2)
            ac = core * 0.9 * streak[y]
            ar = ring * 0.6
            if ac >= ar:
                c, a = (252, 222, 168), ac      # bare wood: lighter and warmer than the varnished top
            else:
                c, a = (92, 70, 46), ar         # grime
            a *= 0.92 + 0.08 * rnd.random()
            px[x, y] = (*c, int(255 * max(0.0, min(1.0, a))))
    img = img.filter(ImageFilter.GaussianBlur(2.5))
    save(img, "TEX_Dress_Wear.png")


def smooth(e0, e1, x):
    t = max(0.0, min(1.0, (x - e0) / (e1 - e0)))
    return t * t * (3 - 2 * t)


def wear_strip():
    """Podium step, the whole length: v = 0 is the front edge (nosing). A pale worn band along the edge, widest and
    palest in the middle third where the teacher steps up, chipped bare-wood flakes along the edge and clustered at
    both front corners, short dark heel scuffs on the boards behind."""
    w, h = 1024, 128
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    px = img.load()
    rnd = random.Random(32)
    pale = (250, 226, 180)
    for y in range(h):
        for x in range(w):
            u = (x - w / 2) / (w / 2)
            v = y / (h - 1)
            middle = 1.0 - smooth(0.2, 0.75, abs(u))
            e0, e1 = 0.16 + 0.34 * middle, 0.26 + 0.40 * middle                  # deeper in the middle
            band = 1.0 - smooth(e0, e1, v)
            grime = math.exp(-((v - e1 - 0.03) / 0.05) ** 2) * (0.25 + 0.2 * middle)
            a = band * (0.82 + 0.16 * middle) * (0.88 + 0.12 * rnd.random())
            if a >= grime:
                px[x, y] = (*pale, int(255 * max(0.0, min(1.0, a))))
            else:
                px[x, y] = (88, 66, 44, int(255 * grime))
    # chips: irregular bare-wood flakes on the edge, dense at the corners
    for k in range(140):
        if k < 70:
            x = rnd.choice((rnd.uniform(0, 70), rnd.uniform(w - 70, w)))
        else:
            x = rnd.uniform(0, w)
        y = abs(rnd.gauss(0, 7))
        rx, ry = rnd.uniform(5, 16), rnd.uniform(3, 9)
        pts = [(x + rx * math.cos(t) * rnd.uniform(0.6, 1.2), y + ry * math.sin(t) * rnd.uniform(0.6, 1.2))
               for t in [i * math.pi / 4 for i in range(8)]]
        d.polygon(pts, fill=(*pale, 245))
    for _ in range(40):
        x = rnd.gauss(w / 2, w * 0.15)
        y = rnd.uniform(h * 0.35, h * 0.9)
        L = rnd.uniform(12, 36)
        ang = rnd.uniform(-0.25, 0.25)
        d.line((x, y, x + L * math.cos(ang), y + L * math.sin(ang)), fill=(62, 48, 36, rnd.randint(110, 190)), width=rnd.choice((2, 3)))
    img = img.filter(ImageFilter.GaussianBlur(0.9))
    save(img, "TEX_Dress_PodiumWear.png")


def exam_paper():
    w, h = 256, 256
    img = paper(w, h, (246, 244, 236), 41)
    d = ImageDraw.Draw(img)
    for k in range(14):
        y = 16 + k * 17
        d.line((14, y, 14 + random.Random(k).randint(120, 228), y), fill=(110, 110, 110), width=3)
    d.text((170, 110), "92", font=font(52, True), fill=(205, 40, 36))
    d.line((160, 172, 236, 168), fill=(205, 40, 36), width=4)
    save(img, "TEX_Dress_ExamPaper.png")


def frit():
    w = 256
    img = Image.new("RGBA", (w, w), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    step = 32
    for i in range(w // step):
        for j in range(w // step):
            x = i * step + (step / 2 if j % 2 else 0)
            y = j * step + step / 2
            for dx in (0, -w, w):
                d.ellipse((x + dx - 6, y - 6, x + dx + 6, y + 6), fill=(236, 244, 240, 200))
    img = img.filter(ImageFilter.GaussianBlur(0.8))
    save(img, "TEX_Dress_Frit.png")


# ------------------------------------------------------------------------------------------------ Room_LT: tier section

def lt_doors():
    with open(LEVEL, encoding="utf-8") as f:
        level = json.load(f)
    room = next(r for r in level["rooms"] if r["roomId"] == "Room_LT")
    return [d for d in room["doors"]]


def lt_tiers(name, holes):
    """The lecture theatre's raked seating as a section painted on a side wall: x (local) runs left to right, y up.
    holes = [(x0, x1, y0, y1)] cut out (door openings + frame)."""
    S = 1024
    E = 2 * LT_HALF
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    def P(x, y):
        return ((x + LT_HALF) / E * S, (1 - y / E) * S)

    depth = (TIER_X0 + LT_HALF) / TIER_ROWS
    concrete, hatch = (176, 168, 156, 255), (150, 142, 130, 255)
    wood, nose, riser = (196, 146, 88, 255), (120, 82, 48, 255), (142, 108, 74, 255)
    seat, seat_dark, steel = (156, 58, 48, 255), (118, 40, 34, 255), (90, 92, 96, 255)
    desk = (184, 132, 76, 255)
    # stepped concrete body under the treads
    for k in range(1, TIER_ROWS + 1):
        xa, xb = TIER_X0 - k * depth, TIER_X0 - (k - 1) * depth
        top = k * TIER_RISE
        d.polygon([P(xa, 0), P(xb, 0), P(xb, top), P(xa, top)], fill=concrete)
    # section hatch (45 deg) clipped to the body
    mask = img.split()[3].copy()
    hl = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    hd = ImageDraw.Draw(hl)
    for t in range(-S, S, 22):
        hd.line((t, S, t + S, 0), fill=hatch, width=3)
    img.paste(hl, (0, 0), Image.composite(hl.split()[3], Image.new("L", (S, S), 0), mask))
    d = ImageDraw.Draw(img)
    for k in range(1, TIER_ROWS + 1):
        xa, xb = TIER_X0 - k * depth, TIER_X0 - (k - 1) * depth
        top = k * TIER_RISE
        # tread board, riser face, nosing
        d.polygon([P(xa, top - 0.05), P(xb, top - 0.05), P(xb, top), P(xa, top)], fill=wood)
        d.polygon([P(xb - 0.03, top - TIER_RISE), P(xb, top - TIER_RISE), P(xb, top), P(xb - 0.03, top)], fill=riser)
        d.polygon([P(xb - 0.06, top - 0.035), P(xb + 0.01, top - 0.035), P(xb + 0.01, top + 0.01), P(xb - 0.06, top + 0.01)], fill=nose)
        # writing desk at the front of the row (seen from the side): modesty panel + sloped top
        fx = xb - 0.06
        d.polygon([P(fx - 0.03, top), P(fx, top), P(fx, top + 0.72), P(fx - 0.03, top + 0.72)], fill=desk)
        d.polygon([P(fx - 0.40, top + 0.70), P(fx + 0.02, top + 0.76), P(fx + 0.02, top + 0.79), P(fx - 0.40, top + 0.73)], fill=desk)
        d.line([P(fx - 0.40, top + 0.73), P(fx + 0.02, top + 0.79)], fill=nose, width=2)
        # fold-down seat facing the front (+x): standard, pan, back
        sx = xa + 0.30
        d.polygon([P(sx - 0.02, top), P(sx + 0.02, top), P(sx + 0.02, top + 0.43), P(sx - 0.02, top + 0.43)], fill=steel)
        d.polygon([P(sx - 0.05, top + 0.40), P(sx + 0.40, top + 0.42), P(sx + 0.40, top + 0.48), P(sx - 0.05, top + 0.47)], fill=seat)
        d.polygon([P(sx - 0.10, top + 0.44), P(sx - 0.03, top + 0.44), P(sx + 0.03, top + 0.92), P(sx - 0.04, top + 0.92)], fill=seat_dark)
    # front flat: the lecturer's step
    d.polygon([P(TIER_X0, 0), P(LT_HALF, 0), P(LT_HALF, 0.04), P(TIER_X0, 0.04)], fill=wood)
    # handrail along the rake
    d.line([P(TIER_X0, 1.15), P(-LT_HALF, TIER_ROWS * TIER_RISE + 1.0)], fill=(70, 74, 80, 255), width=6)
    for k in range(0, TIER_ROWS + 1, 2):
        x = TIER_X0 - k * depth
        d.line([P(x - 0.02, k * TIER_RISE), P(x - 0.02, k * TIER_RISE + 1.0 + 0.0)], fill=(70, 74, 80, 255), width=4)
    for (x0, x1, y0, y1) in holes:
        a, b = P(x0, y1), P(x1, y0)
        d.rectangle((a[0], a[1], b[0], b[1]), fill=(0, 0, 0, 0))
    save(img, name)


def main():
    poster_water()
    essay_noise()
    circuit()
    ginkgo()
    sun_record()
    atlas()
    hoarding_sign()
    hoarding_banner()
    hazard()
    wall_tiles()
    floor_tiles()
    water_sign()
    wear_blob()
    wear_strip()
    exam_paper()
    frit()
    holes = []
    for door in lt_doors():
        if door["wall"] != "North":
            continue
        w, h = door.get("width", 2.2), door.get("height", 2.2)
        e = door.get("elevation", 0.0)
        holes.append((door["offset"] - w / 2 - 0.12, door["offset"] + w / 2 + 0.12, e - 0.12, e + h + 0.12))
    lt_tiers("TEX_Dress_LtTiers_S.png", [])
    lt_tiers("TEX_Dress_LtTiers_N.png", holes)


if __name__ == "__main__":
    main()
