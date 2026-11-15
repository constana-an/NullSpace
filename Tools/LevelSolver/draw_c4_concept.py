#!/usr/bin/env python3
"""Concept diagrams for chapter 4 (Documentation/GDD/c4/Level_C4_Concept_v0.1.md): schematic section + floor plans.
Schematic only: sizes follow the planned grid (8 m rooms, 4 m storey pitch) but door / panel positions are not final.
Usage: /opt/miniconda3/bin/python3 Tools/LevelSolver/draw_c4_concept.py"""
from pathlib import Path
import matplotlib; matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib import font_manager
from matplotlib.patches import Rectangle, FancyArrowPatch, Polygon

FONT = '/System/Library/Fonts/STHeiti Medium.ttc'
font_manager.fontManager.addfont(FONT)
plt.rcParams['font.family'] = font_manager.FontProperties(fname=FONT).get_name()
plt.rcParams['axes.unicode_minus'] = False
OUT = Path(__file__).resolve().parents[2] / 'Documentation/GDD/c4/img'
Z = dict(A='#BFE3C0', B='#BCD6F2', C='#F6CFA0', D='#D9C6EC', L='#F3E7A0', N='#E9E9E6')
EDGE, SUN, RED, FOLD, CUT = '#2B2B33', '#E8A800', '#D0352C', '#E8892B', '#1D1B20'
ZNAME = dict(A='A 区 · 四楼教室（折 × 剪）', B='B 区 · 三楼实验室（箱子 × 供电 × 连接）', D='D 区 · 竖井（重力 × 连接）',
             C='C 区 · 阶梯教室（双轴旋转）', L='L 区 · 大厅与安全出口', N='通路房间（阶段 3 定用途）')
COLS = [(0, 8), (8.5, 16.5), (17, 25), (25.5, 33.5)]
FLOOR_Y = {4: 12, 3: 8, 2: 4, 1: 0}
NAMES = {4: ['401 四(1)班\n起点', '402 四(2)班\n屋顶天窗', '403 四(3)班\n地面剪口', '404 杂物间'],
         3: ['301 准备室\n（箱子）', '302 实验室\n感光板 + 压板', '303 落点间\n红框地面舱口', '304 仪器室\n红框顶舱口\n地面格栅'],
         2: ['201 前室', '202 教室', '203 教室', None], 1: ['101 传达室', '102 教室', '103 教室', None]}
ZONE = {4: 'AAAA', 3: 'BBBB', 2: 'DNC ', 1: 'DNL '}


def box(ax, x0, y0, w, h, zone, text=None, fs=8.5, lw=1.4, at='c', **kw):
    ax.add_patch(Rectangle((x0, y0), w, h, facecolor=Z[zone], edgecolor=EDGE, lw=lw, **kw))
    if not text: return
    if at == 'c': ax.text(x0 + w / 2, y0 + h / 2, text, ha='center', va='center', fontsize=fs, color='#1b1b1b')
    elif at == 'tl': ax.text(x0 + 0.3, y0 + h - 0.3, text, ha='left', va='top', fontsize=fs, color='#1b1b1b')
    elif at == 'tr': ax.text(x0 + w - 0.3, y0 + h - 0.3, text, ha='right', va='top', fontsize=fs, color='#1b1b1b')
    elif at == 'bl': ax.text(x0 + 0.3, y0 + 0.3, text, ha='left', va='bottom', fontsize=fs, color='#1b1b1b')


def flag(ax, x, y, n):
    ax.plot([x, x], [y, y + 1.5], color='#0A6B3B', lw=2)
    ax.add_patch(Polygon([(x, y + 1.5), (x + 1.3, y + 1.1), (x, y + 0.7)], color='#18A058'))
    ax.text(x + 0.45, y + 1.1, str(n), fontsize=7.5, color='white', ha='center', va='center')


def section():
    fig, ax = plt.subplots(figsize=(16, 7.6))
    for f, y in FLOOR_Y.items():
        ax.text(-9.2, y + 1.75, f'{f}F', fontsize=15, color='#666', ha='center', va='center')
        for (x0, x1), name, z in zip(COLS, NAMES[f], ZONE[f]):
            if name: box(ax, x0, y, x1 - x0, 3.5, z, name, at={'402': 'tl', '403': 'tr', '303': 'bl', '304': 'bl'}.get(name[:3], 'c'))
    box(ax, -6.5, 0, 4, 15.5, 'D', '竖井\n（侧向重力）\n\n站在墙上走\n= 换楼层\n\n每层一扇门', fs=9, at='tl')
    box(ax, 25.5, 0, 8, 7.5, 'C', '阶梯教室 T\n7.5 m 双轴立方体\n（占两层）', fs=9, at='tl')
    box(ax, 34, 0, 12, 7.5, 'L', '大厅（两层通高）', fs=10)
    box(ax, 46.5, 0, 6, 3.5, 'L', '安全出口\nEXIT', fs=9)
    ax.plot([-2.5, 0], [12, 12], color=EDGE, lw=1); ax.text(-1.25, 12.6, '高台\n只下不上', fontsize=7, ha='center', color='#555')
    # the light: roof skylight -> fold -> floor cut -> red hatch -> red ceiling hatch -> grate -> cube pinholes -> lobby sensor
    seg = [((13.5, 16.6), (16.5, 13.2)), ((19.0, 14.6), (20.3, 12.0)), ((20.3, 12.0), (22.0, 8.05)),
           ((29.3, 11.45), (31.0, 8.0)), ((31.0, 8.0), (33.5, 3.0)), ((34.0, 3.0), (35.5, 0.05))]
    for a, b in seg: ax.plot([a[0], b[0]], [a[1], b[1]], color=SUN, lw=4.2, solid_capstyle='round', zorder=5)
    for a, b, c, t in [((16.5, 13.2), (19.0, 14.6), FOLD, '折'), ((22.0, 8.05), (29.3, 11.45), RED, '连')]:
        ax.add_patch(FancyArrowPatch(a, b, connectionstyle='arc3,rad=-0.45', arrowstyle='-|>', mutation_scale=14, color=c, lw=1.8, ls='--', zorder=6))
        ax.text(*((17.9, 15.9) if t == '折' else (25.25, 9.7)), t, color=c, fontsize=11, ha='center', zorder=7,
                bbox=dict(boxstyle='circle,pad=0.2', fc='white', ec=c))
    ax.text(12.4, 17.3, '下午的太阳', color=SUN, fontsize=11, ha='right')
    marks = [(13.9, 15.5, SUN, '屋顶天窗', 16.9, 'left'), (20.3, 12.0, CUT, '剪口（打穿四楼地板）', 12.25, 'left'), (31.0, 8.0, '#555', '地面格栅', 7.75, 'left'),
             (33.5, 3.0, '#555', '针孔 × 2', 2.0, 'right'), (35.5, 0.0, SUN, '感光板 → 出口通电', -1.0, 'left')]
    for x, y, c, t, ty, ha in marks:
        ax.plot([x], [y], marker='s', ms=8, color=c, zorder=8)
        ax.text(x + (0.5 if ha == 'left' else -0.5), ty, t, fontsize=8, color=c, ha=ha, va='center', zorder=8, bbox=dict(fc='white', ec='none', pad=1.2, alpha=0.9))
    for n, (x, y) in enumerate([(1.0, 12.1), (23.4, 8.1), (-5.9, 4.4), (26.2, 0.1), (38.5, 0.1)], 1): flag(ax, x, y, n)
    handles = [Rectangle((0, 0), 1, 1, fc=Z[k], ec=EDGE) for k in 'ABDCLN']
    ax.legend(handles, [ZNAME[k] for k in 'ABDCLN'], loc='upper right', fontsize=8.5, frameon=False, bbox_to_anchor=(1.0, 1.0))
    ax.text(36.0, 11.3, '绿旗 1–5 = 存档点（到达即存）\n黄线 = 贯穿全楼的一束阳光\n虚线箭头 = 光走折痕 / 红门', fontsize=8.5, color='#333', va='top')
    ax.text(-9.5, -3.2, '示意剖面（朝北看；走廊在教室北侧，未画出）。房间位置按 8 m 房间、4 m 层高的网格；门、折痕板、剪口的具体位置在阶段 3 用求解器和 beam_model 定。',
            fontsize=8.5, color='#555')
    ax.set_xlim(-10.5, 54); ax.set_ylim(-3.8, 18.2); ax.set_aspect('equal'); ax.axis('off')
    ax.set_title('第 4 章「放学后」：一束阳光贯穿教学楼（概念 v0.1）', fontsize=14, loc='left')
    fig.savefig(OUT / 'C4_concept_section.png', dpi=140, bbox_inches='tight', facecolor='white'); plt.close(fig)


def plans():
    fig, axes = plt.subplots(2, 2, figsize=(16, 5.6))
    track = {4: [((13.2, 2.2), (15.9, 4.9)), ((18.6, 2.6), (20.3, 4.3))], 3: [((20.3, 4.3), (22.3, 6.3)), ((29.2, 2.3), (31.0, 4.0))],
             2: [((31.0, 4.0), (33.5, 6.5)), ((34.0, 6.5), (35.3, 7.8))], 1: [((34.0, 6.5), (35.5, 8.0))]}
    for ax, f in zip(axes.flat, (4, 3, 2, 1)):
        for (x0, x1), name, z in zip(COLS, NAMES[f], ZONE[f]):
            if name: box(ax, x0, 0, x1 - x0, 8, z, name.split('\n')[0].replace(' ', '\n', 1), fs=8, at='tl')
        zc = {4: 'A', 3: 'B', 2: 'C', 1: 'L'}[f]
        box(ax, 0, 8.5, 33.5, 3, zc, f'{f}F 北走廊', fs=8.5)
        box(ax, -6.5, 8.0, 4, 4, 'D', '竖井', fs=8.5)
        box(ax, -2.25, 8.5, 2, 3, 'D', '前\n室', fs=7.5)
        if f <= 2:
            box(ax, 25.5, 0, 8, 8, 'C', '阶梯教室 T\n（立方体' + ('上半' if f == 2 else '下半') + '）', fs=8, at='tl')
            box(ax, 34, 0, 12, 11.5, 'L', '大厅' + ('上空' if f == 2 else ''), fs=10)
            if f == 1: box(ax, 46.5, 3, 6, 6, 'L', '安全出口', fs=8.5)
        if f == 4:
            ax.plot([-0.25, -0.25], [8.5, 11.5], color=RED, lw=3); ax.text(1.2, 12.1, '锁着的伸缩门 / 高台：从竖井能下来，从教室区上不去', fontsize=7.5, color='#555')
        for a, b in track[f]:
            ax.add_patch(FancyArrowPatch(a, b, arrowstyle='-|>', mutation_scale=13, color=SUN, lw=3.2, zorder=6))
        for x0 in (c[0] for c in COLS[:3] if True):
            for wx in (x0 + 1.2, x0 + 4.6): ax.plot([wx, wx + 2.2], [0, 0], color='#3A8FB7', lw=3.2, zorder=7)
        ax.text(-9.0, 4.0, f'{f}F', fontsize=20, color='#777', ha='center', va='center')
        ax.set_xlim(-10.5, 53.5); ax.set_ylim(-2.2, 13.6); ax.set_aspect('equal'); ax.axis('off')
    ax = axes[0, 0]
    ax.add_patch(FancyArrowPatch((-9.6, -1.6), (-7.2, 0.8), arrowstyle='-|>', mutation_scale=16, color=SUN, lw=3))
    ax.text(-6.6, -1.5, '阳光的水平走向（从西南照向东北）', fontsize=8.5, color=SUN)
    ax.text(40, 12.3, '北 ↑', fontsize=11, color='#555')
    axes[1, 1].text(0, -1.9, '蓝色粗线 = 朝南的钢窗（外面是操场和对面教学楼）。黄箭头 = 光柱在该层的水平投影。', fontsize=8.5, color='#555')
    fig.suptitle('第 4 章各层平面示意（概念 v0.1；同一颜色 = 同一区域）', fontsize=14, x=0.02, ha='left')
    fig.tight_layout(rect=(0, 0, 1, 0.94))
    fig.savefig(OUT / 'C4_concept_floors.png', dpi=130, bbox_inches='tight', facecolor='white'); plt.close(fig)


section(); plans(); print('wrote', OUT)
