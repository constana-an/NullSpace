#!/usr/bin/env python3
"""Zone A (5F) diagram from the generated level (gen_c4_school.build(), zone modules included):
Documentation/GDD/c4/img/C4_zone_a.png = plan of 5F (x-z) + section through 502 / 503 at z = -2.25 (x-y), with the
solved beam (trace_c4_school). Usage: /opt/miniconda3/bin/python3 Tools/LevelSolver/c4_school/draw_zone_a.py"""
import sys
from pathlib import Path

import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt  # noqa: E402
from matplotlib import font_manager  # noqa: E402
from matplotlib.patches import Rectangle  # noqa: E402

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))
import gen_c4_school as G  # noqa: E402

FONT = '/System/Library/Fonts/STHeiti Medium.ttc'
font_manager.fontManager.addfont(FONT)
plt.rcParams['font.family'] = font_manager.FontProperties(fname=FONT).get_name()
plt.rcParams['axes.unicode_minus'] = False
OUT = G.ROOT / 'Documentation/GDD/c4/img/C4_zone_a.png'
EDGE, SUN, FOLD, CUT, WIN, OPEN, BOARD = '#2B2B33', '#E8A800', '#E8892B', '#1D1B20', '#3C8DD8', '#8A8A8A', '#9C6B3C'
ROOMS = ('501', '502', '503', '504', 'G5', 'T5')


def v(d):
    return d['x'], d['y'], d['z']


def main():
    level, tr = G.build()
    rooms = {r['roomId'][5:]: r for r in level['rooms']}
    fig, (ax, bx) = plt.subplots(2, 1, figsize=(13, 10.5), gridspec_kw=dict(height_ratios=[1.25, 1]))

    # ---------------- plan
    for short in ROOMS:
        r = rooms[short]
        x, y, z = v(r['position'])
        sx, _, sz = v(r['size'])
        t = r['wallThickness']
        ax.add_patch(Rectangle((x - sx / 2 - t, z - sz / 2 - t), sx + 2 * t, sz + 2 * t, fc='#D8D8DC', ec='none'))
        ax.add_patch(Rectangle((x - sx / 2, z - sz / 2), sx, sz, fc='#EEF6EE', ec=EDGE, lw=0.6))
        name = {'501': '501 高三(1)班\n起点 cp_a', '502': '502 高三(2)班\n天窗 + 光', '503': '503 高三(3)班\n门锁着',
                '504': '504 杂物间', 'G5': 'G5 五楼外廊', 'T5': 'T5'}[short]
        ax.text(x + (1.2 if short == '503' else 0), z + (2.6 if short in ('501', '502', '503', '504') else 0.9), name,
                ha='center', va='center', fontsize=9)
        for w in r.get('windows', []):
            seg_wall(ax, r, w['wall'], w['offset'], w['width'], WIN, 2.0, ':')
        for d in r['doors']:
            if d['wall'] in ('Floor', 'Ceiling'):
                cx, cz = x + d['offset'], z + d['offsetZ']
                ax.add_patch(Rectangle((cx - 1.1, cz - 1.1), 2.2, 2.2, fc='none', ec=CUT, lw=1.4, ls='--'))
                ax.text(cx + 1.3, cz + 0.2, '地面剪口 503_cF\n（下面是 403）', ha='left', va='center', fontsize=7.5)
                continue
            sid = d['socketId'][7:]
            kind = d['kind']
            open_pair = any(c.get('open') and d['socketId'] in (c['a'], c['b']) for c in level['cuts'])
            if kind == 'Fold':
                high = d.get('elevation', 0) > 1.0
                seg_wall(ax, r, d['wall'], d.get('offset', 0), 2.2, FOLD, 4.5 if not high else 2.5, '-' if not high else (0, (2, 1)))
                if not high:
                    lab(ax, r, d, f'{sid}\n低（人）', FOLD)
            elif kind == 'Cut' and not open_pair:
                seg_wall(ax, r, d['wall'], d.get('offset', 0), 2.2, CUT, 3.0, (0, (3, 2)))
                if short == '503':
                    lab(ax, r, d, '隔墙剪口\n502_cE / 503_cW', CUT)
            elif open_pair:
                seg_wall(ax, r, d['wall'], d.get('offset', 0), 2.2, 'white', 3.5, '-')
            elif kind == 'Fixed':
                col = '#555' if d['socketId'] in ('Socket_503_n', 'Socket_G5_s3') else EDGE
                seg_wall(ax, r, d['wall'], d.get('offset', 0), 2.2, col, 4.0, '-')
        for f in r.get('fixtures', []):
            c, s = v(f['center']), v(f['size'])
            ax.add_patch(Rectangle((x + c[0] - s[0] / 2, z + c[2] - s[2] / 2), s[0], s[2],
                                   fc=BOARD if f['id'].startswith('Board') else '#C8B79A', ec=EDGE, lw=0.5, alpha=0.9))
        for ap in r.get('apertures', []):
            ax.add_patch(Rectangle((x + ap['offset'] - 0.3, z + ap['offsetZ'] - 0.3), 0.6, 0.6, fc=SUN, ec=EDGE, lw=0.6))
    ax.annotate('展板（底边离地 1.0 m，到顶）\n挡住 503 里看 503_fH 的所有视线，光从它下面过',
                (14.0, -3.6), (17.5, -6.6), fontsize=8, color=BOARD, arrowprops=dict(arrowstyle='-', color=BOARD, lw=0.8))
    ax.annotate('高折痕 502_fH | 503_fH\n（门槛 1.5 m：光够得着，人上不去）', (12.75, -2.6), (8.6, -6.4), fontsize=8,
                color=FOLD, ha='center', arrowprops=dict(arrowstyle='-', color=FOLD, lw=0.8))
    ax.annotate('门锁着（灰膜）', (14.5, 4.1), (14.5, 8.6), fontsize=8, ha='center',
                arrowprops=dict(arrowstyle='-', color='#555', lw=0.7))
    ax.annotate('外廊一侧的窗（窗台 1.0）\n从 G5 看得见 503 的低折痕板', (19.0, 4.15), (23.5, 8.6), fontsize=8,
                arrowprops=dict(arrowstyle='-', color=WIN, lw=0.7))
    ax.annotate('v0.3：低折痕对在南外墙（替换东侧南窗）\n背后是室外，人能走出去（#43）', (19.0, -4.3), (27.5, -6.3),
                fontsize=8, color=FOLD, ha='center', arrowprops=dict(arrowstyle='-', color=FOLD, lw=0.8))
    ax.annotate('', (10.5, -4.3), (24.0, -6.0), arrowprops=dict(arrowstyle='-', color=FOLD, lw=0.6, ls=':'))
    ax.annotate('从 Q5 进来：1.5 m 高台，只下不上', (-4.35, 6.0), (-4.2, 8.9), fontsize=8,
                arrowprops=dict(arrowstyle='->', color=EDGE, lw=0.8))
    # beam (plan projection)
    sky, hit, out, cut = tr['sky'], tr['fold_hit'], tr['fold_out'], tr['cut503']
    ax.plot([sky[0], hit[0]], [sky[2], hit[2]], color=SUN, lw=2.2)
    ax.plot([out[0], cut[0]], [out[2], cut[2]], color=SUN, lw=2.2)
    ax.plot(cut[0], cut[2], 'o', color=SUN, ms=6, mec=EDGE)
    ax.text(sky[0] - 0.3, sky[2] + 0.5, '天窗 Sky_502', fontsize=7.5, ha='right')
    ax.plot(0, -2, marker='^', color='#2E8B57', ms=10)
    ax.set_xlim(-5.5, 35)
    ax.set_ylim(-7.2, 9.6)
    ax.set_aspect('equal')
    ax.set_title('A 区（五楼）平面（x 向东，z 向北）。橙 = 折痕板（实线低 / 虚线高），黑虚线 = 剪口，蓝点线 = 窗，黄 = 光（解开后）',
                 fontsize=10)
    ax.tick_params(labelsize=7)

    # ---------------- section z = -2.25 through 502 / 503 (+ 403 below)
    for short, col in (('502', '#EEF6EE'), ('503', '#EEF6EE'), ('402', '#EEF0F6'), ('403', '#EEF0F6')):
        r = rooms[short] if short in rooms else None
        if r is None:
            continue
        x, y, z = v(r['position'])
        sx, sy, _ = v(r['size'])
        t = r['wallThickness']
        bx.add_patch(Rectangle((x - sx / 2 - t, y - t), sx + 2 * t, sy + 2 * t, fc='#D8D8DC', ec='none'))
        bx.add_patch(Rectangle((x - sx / 2, y), sx, sy, fc=col, ec=EDGE, lw=0.6))
        bx.text(x, y + sy - 0.35, short, ha='center', fontsize=9)
    # high panels (sill 1.5, 2.2 tall) on the shared wall, the skylight, the board, the floor cut
    for xx in (12.5, 12.75):
        bx.add_patch(Rectangle((xx, 17.5), 0.25, 2.2, fc=FOLD, ec='none', alpha=0.85))
    bx.text(11.4, 18.4, '高折痕（门槛 1.5）\n502_fH | 503_fH', ha='right', fontsize=8, color=FOLD)
    r503 = rooms['503']
    for f in r503['fixtures']:
        if f['id'] == 'Board_503_Front':
            c, s = v(f['center']), v(f['size'])
            bx.add_patch(Rectangle((17 + c[0] - s[0] / 2, 16 + c[1] - s[1] / 2), s[0], s[1], fc=BOARD, ec=EDGE, lw=0.5))
            bx.text(17 + c[0] + 0.25, 17.2, '展板\n离地 1.0', fontsize=8, color=BOARD, va='center')
    bx.plot([13.15, 15.35], [15.875, 15.875], color=CUT, lw=3, ls=(0, (3, 2)))
    bx.text(15.6, 16.45, '地面剪口：剪开后光和人\n都从这里下到 403（单向）', ha='left', va='center', fontsize=8)
    bx.add_patch(Rectangle((sky[0] - 0.3, 20.0), 0.6, 0.25, fc=SUN, ec=EDGE, lw=0.6))
    bx.plot([sky[0], hit[0]], [sky[1], hit[1]], color=SUN, lw=2.2)
    bx.plot([out[0], cut[0]], [out[1], cut[1]], color=SUN, lw=2.2)
    end = tr['hatch403']
    bx.plot([cut[0], end[0]], [cut[1], end[1]], color=SUN, lw=2.2, ls='--')
    # one sight line from a standing eye in 503 to the panel, stopped by the board
    bx.plot([16.6, 14.05], [17.65, 18.6], color='#C0392B', lw=1.0)
    bx.plot([14.05], [18.6], 'x', color='#C0392B', ms=7)
    bx.text(16.7, 17.6, '503 里站着 / 跳起来的视线\n都被展板挡住（瞄不到 503_fH）', fontsize=8, color='#C0392B', va='top')
    bx.text(9.0, 17.0, '在 502 里瞄 502_fH：没有遮挡\n→ 给光的折痕只能在 502 发起', fontsize=8, ha='center')
    bx.set_xlim(4.0, 21.5)
    bx.set_ylim(11.5, 20.6)
    bx.set_aspect('equal')
    bx.set_title('剖面 z = −2.25（x–y），502 / 503 与下面的 402 / 403。黄线 = 解开后的光（虚线段进入 B 区）', fontsize=10)
    bx.tick_params(labelsize=7)
    fig.tight_layout()
    fig.savefig(OUT, dpi=130)
    print(f'wrote {OUT.relative_to(G.ROOT)}')


def seg_wall(ax, r, wall, offset, width, color, lw, ls):
    x, _, z = v(r['position'])
    sx, _, sz = v(r['size'])
    t = r['wallThickness']
    if wall in ('North', 'South'):
        zz = z + (sz / 2 + t / 2) * (1 if wall == 'North' else -1)
        ax.plot([x + offset - width / 2, x + offset + width / 2], [zz, zz], color=color, lw=lw, ls=ls,
                solid_capstyle='butt')
    else:
        xx = x + (sx / 2 + t / 2) * (1 if wall == 'East' else -1)
        ax.plot([xx, xx], [z + offset - width / 2, z + offset + width / 2], color=color, lw=lw, ls=ls,
                solid_capstyle='butt')


def lab(ax, r, d, text, color):
    x, _, z = v(r['position'])
    sx, _, sz = v(r['size'])
    o = d.get('offset', 0)
    pos = {'West': (x - sx / 2 + 0.3, z + o, 'left'), 'East': (x + sx / 2 - 0.3, z + o, 'right'),
           'North': (x + o, z + sz / 2 - 0.5, 'center'), 'South': (x + o, z - sz / 2 + 0.5, 'center')}[d['wall']]
    ax.text(pos[0], pos[1], text, fontsize=7, color=color, ha=pos[2], va='center')


if __name__ == '__main__':
    main()
