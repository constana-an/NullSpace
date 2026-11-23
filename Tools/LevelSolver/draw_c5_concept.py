#!/usr/bin/env python3
"""Concept diagrams for chapter 5 (Documentation/GDD/c5/Level_C5_Concept_v0.1.md): monument plan + zone flow.
Schematic only: positions follow the planned layout, room sizes and door positions are not final (stage 3).
Usage: /opt/miniconda3/bin/python3 Tools/LevelSolver/draw_c5_concept.py"""
from pathlib import Path
import matplotlib; matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib import font_manager
from matplotlib.patches import Rectangle, Circle, FancyArrowPatch, Polygon

FONT = '/System/Library/Fonts/STHeiti Medium.ttc'
font_manager.fontManager.addfont(FONT)
plt.rcParams['font.family'] = font_manager.FontProperties(fname=FONT).get_name()
plt.rcParams['axes.unicode_minus'] = False
OUT = Path(__file__).resolve().parents[2] / 'Documentation/GDD/c5/img'

# zone colours: S entrance, H dome hub, W library, E pyramid court, D crypt, N cenotaph, G galleries
Z = dict(S='#E9E2D2', H='#F3E7A0', W='#BCD6F2', E='#F6CFA0', D='#D9C6EC', N='#BFE3C0', G='#E3DED4')
INK = '#1b1b1b'


def rect(ax, cx, cy, w, h, zone, label='', fs=9, ls='-', lw=1.2, alpha=1.0):
    ax.add_patch(Rectangle((cx - w / 2, cy - h / 2), w, h, fc=Z[zone] if zone else 'none', ec=INK,
                           lw=lw, ls=ls, alpha=alpha))
    if label:
        ax.text(cx, cy, label, ha='center', va='center', fontsize=fs, color=INK)


def flag(ax, x, y, n):
    ax.add_patch(Polygon([(x, y), (x, y + 6), (x + 5, y + 4.5), (x, y + 3)], fc='#2E8B57', ec='none'))
    ax.plot([x, x], [y - 1, y + 6], color='#2E8B57', lw=1.2)
    ax.text(x + 2.0, y + 4.4, str(n), fontsize=6.5, color='white', ha='center', va='center')


def arrow(ax, a, b, color='#B03A2E', style='-|>', lw=1.6, ls='-'):
    ax.add_patch(FancyArrowPatch(a, b, arrowstyle=style, mutation_scale=12, color=color, lw=lw, ls=ls))


def plan():
    fig, ax = plt.subplots(figsize=(13, 13))
    ax.set_aspect('equal'); ax.axis('off')
    ax.set_xlim(-175, 175); ax.set_ylim(-150, 160)

    # galleries (cross)
    rect(ax, 0, -47, 10, 44, 'G'); rect(ax, 0, 42, 10, 34, 'G')
    rect(ax, -45, 0, 40, 10, 'G'); rect(ax, 45, 0, 40, 10, 'G')
    ax.text(7, -47, '南廊', fontsize=8, rotation=90, va='center')
    ax.text(-45, 7, '西廊', fontsize=8, ha='center'); ax.text(45, 7, '东廊', fontsize=8, ha='center')

    # H dome hub
    ax.add_patch(Circle((0, 0), 25, fc=Z['H'], ec=INK, lw=1.5))
    for r in (19, 13): ax.add_patch(Circle((0, 0), r, fc='none', ec='#9a8f6a', lw=0.6, ls=':'))
    ax.add_patch(Circle((0, 0), 2.5, fc='white', ec='#b08a2e', lw=1))
    ax.text(0, -8, 'H 穹顶厅（中枢）\n影子桥 + 镜子 教学\n三圈星环 = 进度', ha='center', va='center', fontsize=9)
    rect(ax, 0, 0, 30, 30, 'D', '', ls='--', lw=1.0, alpha=0.0)
    ax.text(30, 22, 'D 地下墓室\n（穹顶厅正下方，−12 m）', ha='left', fontsize=7.5, color='#5b3f86')

    # S entrance
    rect(ax, 0, -95, 70, 30, 'S', '')
    ax.text(-33, -86, 'S 入口：大门洞 + 前厅 + 窄梯\n对齐 教学（第一扇门是"看"出来的）', fontsize=9, va='center')
    rect(ax, 0, -128, 26, 24, 'S', '前庭 / 甬道（室外）', fs=7.5, ls=':')

    # W library
    rect(ax, -110, 0, 90, 34, 'W', 'W 图书馆长厅（退台 3 m 一级）\n对齐 × ROTATE\n计时桥 1 处', fs=9)
    rect(ax, -162, 0, 12, 12, 'W', '阅览\n立方体\n(旋转)', fs=6.5)

    # E pyramid court with scalable pavilions + x2 envelopes
    rect(ax, 108, 0, 86, 80, 'E', '', alpha=0.55)
    ax.text(108, 33, 'E 金字塔庭院：缩放\n（亭子四周空地 = ×2 包络）', ha='center', fontsize=9)
    for (px, py, s) in ((88, 8, 8), (128, 8, 8), (108, -22, 10)):
        rect(ax, px, py, 2 * s, 2 * s, None, '', ls='--', lw=0.8)
        rect(ax, px, py, s, s, 'E', '亭', fs=7)
    rect(ax, 150, -30, 14, 14, 'E', '阶梯\n金字塔\n内室', fs=6.5)

    # N cenotaph sphere (finale)
    ax.add_patch(Circle((0, 105), 45, fc=Z['N'], ec=INK, lw=1.5))
    ax.add_patch(Circle((0, 105), 7, fc='#cfc7b6', ec=INK, lw=0.8))
    ax.text(0, 105, '石棺', ha='center', va='center', fontsize=7.5)
    ax.text(0, 128, 'N 牛顿衣冠冢（终章）\n光桥（光才是实体）+ 星孔对齐 + 缩放', ha='center', fontsize=9)
    for i, y in enumerate((32, 42, 52)):
        ax.plot([-5, 5], [y, y], color='#B03A2E', lw=2.4)
    ax.text(8, 42, '三道锁门\n（各由一翼供电）', fontsize=7.5, va='center')

    # checkpoints
    for (x, y, n) in ((20, -108, 1), (-20, -14, 2), (-150, -14, 3), (70, -14, 4), (14, 18, 5), (-22, 72, 6)):
        flag(ax, x, y, n)

    # main flow
    arrow(ax, (0, -116), (0, -110)); arrow(ax, (0, -70), (0, -26))
    arrow(ax, (-26, 0), (-64, 0), color='#2F5D8A'); arrow(ax, (26, 0), (64, 0), color='#B35C00')
    arrow(ax, (-6, 18), (-6, 9), color='#5b3f86', ls='--')
    arrow(ax, (0, 26), (0, 58), color='#2E6B3C')
    ax.text(-172, -146, '示意：位置按计划布局，房间尺寸 / 门位未定（阶段 3）。绿旗 = 存档点。'
            '红箭头 = 开局路线；蓝 / 橙 / 紫 = 三条翼（顺序自由）；绿 = 三翼完成后去终章。',
            fontsize=8, color='#555')
    ax.text(160, 150, 'N ↑', fontsize=12, ha='center')
    OUT.mkdir(parents=True, exist_ok=True)
    fig.savefig(OUT / 'C5_concept_plan.png', dpi=130, bbox_inches='tight')
    plt.close(fig)


def flow():
    fig, ax = plt.subplots(figsize=(13, 4.2))
    ax.axis('off'); ax.set_xlim(-3, 130); ax.set_ylim(0, 40)
    boxes = [
        (8, 20, 'S', 'S 入口\n对齐（教学）\n2–3 分钟'),
        (30, 20, 'H', 'H 穹顶厅\n影子桥 + 镜子（教学）\n4–5 分钟'),
        (62, 34, 'W', 'W 图书馆\n对齐 × ROTATE\n5–6 分钟'),
        (62, 20, 'E', 'E 金字塔庭院\n缩放 × 箱子 × CONNECT\n6–7 分钟'),
        (62, 6, 'D', 'D 地下墓室\n光桥 × 箱子影子\n4–5 分钟'),
        (100, 20, 'N', 'N 衣冠冢（终章）\n三机制串联\n5–6 分钟'),
    ]
    for x, y, z, t in boxes:
        ax.add_patch(Rectangle((x - 9.5, y - 5.5), 19, 11, fc=Z[z], ec=INK, lw=1.2))
        ax.text(x, y, t, ha='center', va='center', fontsize=8.5)
    arrow(ax, (17.5, 20), (20.5, 20))
    for y in (34, 20, 6):
        arrow(ax, (39.5, 20), (52.5, y), color='#555'); arrow(ax, (71.5, y), (90.5, 20), color='#2E6B3C')
    ax.text(81, 37, '每翼终点点亮一圈星环\n+ 给北廊一道锁门供电', fontsize=7.5, ha='center')
    ax.text(118, 20, '出口 →\n章末镜头', fontsize=8.5, va='center')
    fig.savefig(OUT / 'C5_concept_flow.png', dpi=130, bbox_inches='tight')
    plt.close(fig)


if __name__ == '__main__':
    plan(); flow()
    print('wrote', OUT)
