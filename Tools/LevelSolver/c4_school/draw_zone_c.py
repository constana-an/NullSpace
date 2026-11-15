#!/usr/bin/env python3
"""Zone C (lecture theatre) of Level_C4_School in pose 0, read from the level JSON: Documentation/GDD/c4/img/C4_zone_c.png.
Left: section looking east through the cube (z-y). Right: the cube's north wall seen from G1 / G2 (x-y).
Usage: /opt/miniconda3/bin/python3 Tools/LevelSolver/c4_school/draw_zone_c.py"""
import json
from pathlib import Path

import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt  # noqa: E402
from matplotlib.patches import Rectangle  # noqa: E402

ROOT = Path(__file__).resolve().parents[3]
LEVEL = ROOT / 'Assets/_Project/Data/Levels/Level_C4_School.json'
OUT = ROOT / 'Documentation/GDD/c4/img/C4_zone_c.png'
plt.rcParams['font.sans-serif'] = ['PingFang SC', 'Heiti SC', 'Arial Unicode MS', 'DejaVu Sans']
NAMES = {'LT': '阶梯教室 LT（立方体，姿态 0）', 'LT1': 'LT1 器材室', 'LT2': 'LT2 放映室', 'G1': 'G1 一楼外廊',
         'G2': 'G2 二楼外廊', '304': '304', 'G3': 'G3', '203': '203', '103': '103', 'LOBBY': '大厅'}


def box(ax, r, axes, fc, label, dx=0.0):
    p, s, t = r['position'], r['size'], r.get('wallThickness', 0.25)
    a, b = axes
    lo_a, w_a = p[a] - s[a] / 2 - t, s[a] + 2 * t
    lo_y, h = p['y'] - t, s['y'] + 2 * t
    ax.add_patch(Rectangle((lo_a, lo_y), w_a, h, fc='#8a8f99', ec='#223', lw=1))
    ax.add_patch(Rectangle((p[a] - s[a] / 2, p['y']), s[a], s['y'], fc=fc, ec='none'))
    ax.text(p[a] + dx, p['y'] + s['y'] - 0.5, label, ha='center', va='top', fontsize=9)


def main():
    d = json.loads(LEVEL.read_text())
    rooms = {r['roomId'][5:]: r for r in d['rooms']}
    fig, (ax1, ax2) = plt.subplots(1, 2, figsize=(16, 7.5), gridspec_kw={'width_ratios': [1.1, 1]})
    # --- section looking east (horizontal axis = z, south left)
    for short in ('LT1', 'LT2', 'LT', 'G1', 'G2', '304', 'G3'):
        box(ax1, rooms[short], ('z', 'y'), '#fbf7ee' if short != 'LT' else '#fff3d6', NAMES[short],
            dx=-1.7 if short == 'LT' else 0.0)   # cube title left of the beam
    lt = rooms['LT']
    for dr in lt['doors']:
        e = dr.get('elevation', 0.0)
        y0 = lt['position']['y'] + e
        ax1.add_patch(Rectangle((3.85, y0), 0.15, 2.2, fc='#c33' if dr['socketId'].endswith('_f') else '#246', ec='none'))
        ax1.text(4.1, y0 + 1.1, {'Socket_LT_f': 'F 前门 → G1', 'Socket_LT_u': 'U 后门 → G2（姿态 0：离地 4.1 m）'}
                 [dr['socketId']], fontsize=9, va='center')
    # beam: top hole -> east hole (z, y), and above / below
    ax1.plot([-0.5, 1.475, 3.1125], [11.5, 7.6, 4.4], color='#e8a400', lw=3, label='光（太阳 0.5,-1,0.5）')
    ax1.plot([3.1125, 5.3], [4.4, 0.0], color='#e8a400', lw=3, ls='--')
    ax1.text(1.6, 7.2, 'Hole_LTT 顶孔', fontsize=9)
    ax1.text(3.0, 4.75, 'Hole_LTE 东孔（在东墙，投影）', fontsize=9, ha='right')
    ax1.text(4.3, -0.8, '虚线 = 投影：光实际向东出东孔，\n经大厅内窗落到感光板（不进 G1）', fontsize=9)
    ax1.set_xlim(-7.5, 9.5)
    ax1.set_ylim(-2, 12.5)
    ax1.set_aspect('equal')
    ax1.set_title('剖面（向东看，左 = 南）：LT1 / LT2 挡南面，G1 / G2 在北面隔 0.25 m 缝')
    ax1.set_xlabel('z (m)')
    ax1.set_ylabel('y (m)')
    ax1.legend(loc='upper left', fontsize=8)
    # --- north wall seen from the galleries (horizontal axis = x)
    for short in ('103', '203', 'LT', 'LOBBY'):
        box(ax2, rooms[short], ('x', 'y'), '#fbf7ee' if short != 'LT' else '#fff3d6', NAMES.get(short, short))
    for dr in lt['doors']:
        x0 = lt['position']['x'] + dr.get('offset', 0) - 1.1
        y0 = lt['position']['y'] + dr.get('elevation', 0.0)
        f = dr['socketId'].endswith('_f')
        ax2.add_patch(Rectangle((x0, y0), 2.2, 2.2, fc='none', ec='#c33' if f else '#246', lw=3))
        ax2.text(x0 + 1.1, y0 + 1.1, 'F' if f else 'U', ha='center', va='center', fontsize=14, weight='bold')
    ax2.axhline(4.0, color='#999', lw=0.8, ls=':')
    ax2.text(14.0, 4.1, '2F 楼面 y = 4.0', fontsize=8, color='#666')
    ax2.set_xlim(12, 43)
    ax2.set_ylim(-1, 8.5)
    ax2.set_aspect('equal')
    ax2.set_title('立方体北墙（从外廊看，姿态 0）：U 对 G2 门，F 对 G1 门')
    ax2.set_xlabel('x (m)')
    fig.text(0.5, 0.02, '开局姿态 20（initialTurns X-, Z+）：东孔在顶上、顶孔在南墙、两扇门在西墙（U 落地可走回 G2）。'
             '主解：G2 → U → 绕 Z 转 -90° → 绕 X 转 +90° → 姿态 0 → F → G1。',
             ha='center', fontsize=10)
    fig.tight_layout(rect=(0, 0.05, 1, 1))
    fig.savefig(OUT, dpi=110)
    print(f'wrote {OUT.relative_to(ROOT)}')


if __name__ == '__main__':
    main()
