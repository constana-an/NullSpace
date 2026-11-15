#!/usr/bin/env python3
"""Zone D diagram (Documentation/GDD/c4/img/Zone_D_shaft.png), read from Level_C4_School.json.

(a) the shaft as the player experiences it (gravity -X: the floor is the west wall; the horizontal axis is world y,
    so walking from the 1F end to the 5F end is level); (b) world elevation x-y; (c) 2F plan x-z with the links.
Usage: python3 Tools/LevelSolver/c4_school/draw_zone_d.py
"""
import json
import sys
from pathlib import Path

import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt  # noqa: E402
from matplotlib import font_manager  # noqa: E402
from matplotlib.patches import Rectangle, FancyArrowPatch  # noqa: E402

ROOT = Path(__file__).resolve().parents[3]
LEVEL = ROOT / 'Assets/_Project/Data/Levels/Level_C4_School.json'
OUT = ROOT / 'Documentation/GDD/c4/img/Zone_D_shaft.png'
FONT = '/System/Library/Fonts/STHeiti Medium.ttc'
font_manager.fontManager.addfont(FONT)
plt.rcParams['font.family'] = font_manager.FontProperties(fname=FONT).get_name()
plt.rcParams['axes.unicode_minus'] = False

RED, NAVY, GLASS, FLOOR = '#d0342c', '#1f3a5f', '#9fc9e8', '#8a6d3b'


def rooms():
    d = json.loads(LEVEL.read_text(encoding='utf-8'))
    return {r['roomId'][5:]: r for r in d['rooms']}, d['connections']


def main():
    R, links = rooms()
    sh = R['SHAFT']
    px, pz = sh['position']['x'], sh['position']['z']
    fig = plt.figure(figsize=(15, 9.5))
    ax = fig.add_axes([0.04, 0.55, 0.92, 0.40])
    ax2 = fig.add_axes([0.04, 0.05, 0.40, 0.42])
    ax3 = fig.add_axes([0.52, 0.05, 0.44, 0.42])

    # ---------------- (a) player's view: horizontal = world y, vertical = height above the shaft floor = local x + 2
    ax.add_patch(Rectangle((0, 0), 20.5, 4.0, fill=False, lw=1.5, color='k'))
    ax.plot([0, 20.5], [0, 0], color=FLOOR, lw=5, solid_capstyle='butt')
    ax.text(10.25, -0.55, '地面 = 竖井西墙（世界 x = −8.5）；沿这条线走是平地', ha='center', fontsize=9, color=FLOOR)
    ax.text(10.25, 4.25, '"天花板" = 竖井东墙（世界 x = −4.5，离地 4 m，跳跃顶点 1.1 m 够不着）', ha='center', fontsize=9)
    for w in sh['windows']:
        if w['wall'] == 'North':
            lo = w['offset'] - w['width'] / 2 + 2
            ax.add_patch(Rectangle((w['elevation'], lo), w['height'], w['width'], color=GLASS, alpha=0.6, lw=0))
            ax.text(w['elevation'] + w['height'] / 2, 2.6, '北墙大玻璃：看进一楼 / 二楼前室', ha='center', fontsize=8,
                    color='#245')
    for dd in sh['doors']:
        sid = dd['socketId'][len('Socket_SHAFT_'):]
        red = dd['kind'] == 'Reconfigurable'
        if dd['wall'] in ('North', 'South'):
            sill = dd['offset'] - 1.1 + 2
            ax.add_patch(Rectangle((dd['elevation'], sill), 2.2, 2.2, fill=False, lw=2 if dd['wall'] == 'North' else 1.6,
                                   ls='-' if dd['wall'] == 'North' else '--', color=RED if red else NAVY))
            ax.text(dd['elevation'] + 1.1, sill + 1.1, f"{sid}\n({'北' if dd['wall'] == 'North' else '南'}墙)",
                    ha='center', va='center', fontsize=8, color=RED if red else NAVY)
        elif dd['wall'] == 'East':
            ax.plot([dd['elevation'], dd['elevation'] + 2.2], [4, 4], color=RED, lw=6, solid_capstyle='butt')
            ax.text(dd['elevation'] + 1.1, 3.7, f'{sid}（天花板）', ha='center', va='top', fontsize=8, color=RED)
    for k in range(1, 6):
        y0 = 4 * (k - 1) + (1.5 if k == 5 else 0)
        ax.axvline(y0, color='#bbb', lw=0.6, ls=':')
        ax.text(y0 + 0.1, -1.05, f'{k}F 前室地面 y = {y0:g}', fontsize=8, color='#555')
    # the player at the 4F door, standing on the west wall
    ax.add_patch(Rectangle((11.2, 0.0), 0.7, 1.8, color='#444', alpha=0.85))
    ax.text(11.55, 2.0, '玩家\n(从 Q4 进来)', ha='center', fontsize=8)
    ax.add_patch(FancyArrowPatch((19.0, 3.3), (19.0, 2.3), arrowstyle='-|>', mutation_scale=14, color='k'))
    ax.text(19.15, 2.8, '重力 −X', fontsize=9)
    ax.set_xlim(-0.6, 21.1)
    ax.set_ylim(-1.3, 4.6)
    ax.set_aspect('equal')
    ax.set_xlabel('世界 y（m）—— 玩家眼里的"前后"')
    ax.set_ylabel('离竖井地面（m）')
    ax.set_title('(a) 竖井在玩家眼里：20.5 m 长、4 m 高、4 m 宽的走廊；实线框 = 北墙的门（通前室），虚线框 = 南墙的门（外墙）', fontsize=10)

    # ---------------- (b) world elevation x-y (looking north)
    ax2.add_patch(Rectangle((-8.5, 0), 4.0, 20.5, fill=False, lw=1.5))
    ax2.plot([-8.5, -8.5], [0, 20.5], color=FLOOR, lw=5)
    for k in range(1, 6):
        q = R[f'Q{k}']
        y = q['position']['y']
        ax2.add_patch(Rectangle((-4.25, y), 0.0, 3.5))
        ax2.text(-9.0, y + 1.75, f'{k}F', fontsize=8, va='center', ha='right')
        ax2.add_patch(Rectangle((-4.25, y - 0.25), 8.5, 4.0, fill=False, lw=0.6, ls=':', color='#999'))
        ax2.text(0.0, y + 1.75, f'{k}01（东墙背后）', fontsize=7.5, va='center', ha='center', color='#888')
    for dd in sh['doors']:
        sid = dd['socketId'][len('Socket_SHAFT_'):]
        red = dd['kind'] == 'Reconfigurable'
        if dd['wall'] in ('North', 'South'):
            x0 = px + dd['offset'] - 1.1
            ax2.add_patch(Rectangle((x0, dd['elevation']), 2.2, 2.2, fill=False, color=RED if red else NAVY,
                                    ls='-' if dd['wall'] == 'North' else '--', lw=1.5))
            ax2.text(x0 + 1.1, dd['elevation'] + 1.1, sid, ha='center', va='center', fontsize=7.5)
        elif dd['wall'] == 'East':
            ax2.plot([-4.5, -4.5], [dd['elevation'], dd['elevation'] + 2.2], color=RED, lw=5)
    ax2.annotate('', (-8.4, 16.5), (-5.0, 16.5), arrowprops=dict(arrowstyle='-|>', color='k'))
    ax2.text(-6.7, 16.8, '重力 −X', ha='center', fontsize=8)
    ax2.set_xlim(-10.0, 4.6)
    ax2.set_ylim(-0.5, 21.5)
    ax2.set_aspect('equal')
    ax2.set_xlabel('世界 x（m）')
    ax2.set_ylabel('世界 y（m）')
    ax2.set_title('(b) 世界纵剖面（朝北看）：竖井的"走廊"是竖着的', fontsize=10)

    # ---------------- (c) 2F plan, x-z
    def box(r, **kw):
        p, s, t = r['position'], r['size'], r.get('wallThickness', 0.25)
        ax3.add_patch(Rectangle((p['x'] - s['x'] / 2 - t, p['z'] - s['z'] / 2 - t), s['x'] + 2 * t, s['z'] + 2 * t,
                                fill=False, lw=0.8, color='#666'))
        ax3.add_patch(Rectangle((p['x'] - s['x'] / 2, p['z'] - s['z'] / 2), s['x'], s['z'], **kw))
    box(sh, color='#f3ead8', lw=0)
    box(R['Q2'], color='#eef3f8', lw=0)
    ax3.text(px, pz, '竖井 SHAFT\n（地面在西墙，\n人横着站）', ha='center', va='center', fontsize=8)
    ax3.text(px, 6.6, 'Q2 二楼前室', ha='center', fontsize=8)
    ax3.add_patch(Rectangle((-4.25, 4.25), 6.0, 3.5, fill=False, ls=':', color='#999'))
    ax3.text(-1.2, 6.0, '→ G2 二楼外廊（C 区）', fontsize=8, va='center')
    ax3.add_patch(Rectangle((-4.25, -0.25), 5.0, 4.5, fill=False, ls=':', color='#999'))
    ax3.text(-1.6, 2.0, '201（C 区）', fontsize=8, va='center', color='#888')
    ax3.plot([-8.2, -4.8], [4.25, 4.25], color=GLASS, lw=7)
    ax3.text(-6.5, 4.45, '玻璃（两层墙各一块）', ha='center', fontsize=7, color='#245')
    pos = {'r2': (-7.2, -0.125), 'c2': (-4.375, 2.0), 'Q2_r': (-6.5, 7.625), 'Q2_e': (-4.375, 6.0)}
    ax3.plot([-8.3, -6.1], [-0.125, -0.125], color=RED, lw=5)
    ax3.plot([-4.375, -4.375], [0.9, 3.1], color=RED, lw=5)
    ax3.plot([-7.6, -5.4], [7.625, 7.625], color=RED, lw=5)
    ax3.plot([-4.375, -4.375], [4.9, 7.1], color=NAVY, lw=5)
    for k, (x, z) in pos.items():
        ax3.text(x + (0.45 if k in ('c2', 'Q2_e') else 0), z + (-0.45 if k == 'r2' else 0.3), k, ha='left' if k in ('c2', 'Q2_e') else 'center', fontsize=8,
                 color=NAVY if k == 'Q2_e' else RED)
    ax3.annotate('', pos['Q2_r'], pos['c2'], arrowprops=dict(arrowstyle='<->', color=RED, ls='--', lw=1.2,
                                                             connectionstyle='arc3,rad=-0.3'))
    ax3.text(-3.2, 4.0, '开局：c2 ↔ Q2_r\n（前室挂在天花板上）', fontsize=8, color=RED)
    ax3.annotate('', pos['Q2_r'], pos['r2'], arrowprops=dict(arrowstyle='<->', color='#2a8a3a', lw=1.6,
                                                             connectionstyle='arc3,rad=0.45'))
    ax3.text(-11.3, 3.2, '解：CONNECT r2 → Q2_r\n（c2 被换下、变灰）', fontsize=8, color='#2a8a3a')
    ax3.set_xlim(-11.5, 2.5)
    ax3.set_ylim(-1.2, 8.6)
    ax3.set_aspect('equal')
    ax3.set_xlabel('世界 x（m）')
    ax3.set_ylabel('世界 z（m，北）')
    ax3.set_title('(c) 二楼平面（一楼相同：r1、c1、Q1_r）', fontsize=10)
    fig.savefig(OUT, dpi=130)
    print(f'wrote {OUT.relative_to(ROOT)}')


if __name__ == '__main__':
    sys.exit(main())
