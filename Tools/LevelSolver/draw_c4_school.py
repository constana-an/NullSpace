#!/usr/bin/env python3
"""Diagrams of Level_C4_School drawn from the level JSON itself (so they cannot drift from the data):
  img/C4_school_section.png  long section (x-y) through the classroom band + cross section (z-y) through the east end,
                             with the solved light trunk from trace_c4_school.py;
  img/C4_school_plans.png    one plan (x-z) per storey, rooms coloured by zone, doors, windows, holes, checkpoints, and the
                             part of the beam inside that storey.
Usage: /opt/miniconda3/bin/python3 Tools/LevelSolver/draw_c4_school.py"""
import json
import sys
from pathlib import Path

import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt  # noqa: E402
import numpy as np  # noqa: E402
from matplotlib import font_manager  # noqa: E402
from matplotlib.lines import Line2D  # noqa: E402
from matplotlib.patches import Patch, Polygon, Rectangle  # noqa: E402

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
sys.path.insert(0, str(HERE))
import gen_c4_school as G  # noqa: E402
from trace_c4_school import Trunk, LEVEL  # noqa: E402

FONT = '/System/Library/Fonts/STHeiti Medium.ttc'
font_manager.fontManager.addfont(FONT)
plt.rcParams['font.family'] = font_manager.FontProperties(fname=FONT).get_name()
plt.rcParams['axes.unicode_minus'] = False
OUT = ROOT / 'Documentation/GDD/c4/img'
ZC = dict(A='#BFE3C0', B='#BCD6F2', E='#F2C9D9', C='#F6CFA0', L='#F3E7A0', D='#D9C6EC')
EDGE, SUN, RED, FOLD, CUT, WIN, OPEN = '#2B2B33', '#E8A800', '#D0352C', '#E8892B', '#1D1B20', '#3C8DD8', '#6B6B6B'


def v(d):
    return np.array([d['x'], d['y'], d['z']], float)


class Data:
    def __init__(self):
        self.d = json.loads(LEVEL.read_text())
        self.rooms = {r['roomId'][5:]: r for r in self.d['rooms']}
        self.zone = {rid[5:]: z['id'] for z in self.d['zones'] for rid in z['rooms']}
        tk = Trunk(LEVEL)
        import c4_school
        _, traces, _ = tk.run(*tk.solved_state(c4_school.load_all()))
        self.beam = traces['Sky_502'].segments
        self.links = {c['a']: c['b'] for c in self.d['connections']} | {c['b']: c['a'] for c in self.d['connections']}
        self.cps = [(z['id'], c) for z in self.d['zones'] for c in z['checkpoints']]

    def outer(self, r):
        p, s, t = v(r['position']), v(r['size']), r.get('wallThickness', .25)
        return p + np.array([-s[0] / 2 - t, -t, -s[2] / 2 - t]), p + np.array([s[0] / 2 + t, s[1] + t, s[2] / 2 + t])

    def storey(self, r):
        y = r['position']['y']
        return int(round(y / 4.0 - 0.25)) + 1 if r['roomId'] != 'Room_SHAFT' else 0


def label(short, D):
    zh = G.DISPLAY.get(short, (short, ''))[0]
    return f'{short}\n{zh}'


def section(ax, data):
    """x-y: rooms whose outer box contains z = 0 (classroom band, shaft, cube, lobby), galleries faint behind."""
    for short, r in data.rooms.items():
        lo, hi = data.outer(r)
        band = lo[2] <= 0.0 <= hi[2]
        gal = short.startswith('G') and short[1:].isdigit()
        if not (band or gal):
            continue
        z = data.zone[short]
        ax.add_patch(Rectangle((lo[0], lo[1]), hi[0] - lo[0], hi[1] - lo[1], facecolor=ZC[z] if band else 'none',
                               edgecolor=EDGE if band else '#9a9a9a', lw=1.3 if band else 0.6, ls='-' if band else ':',
                               zorder=1 if band else 0))
        if band:
            txt = label(short, data) if short != 'SHAFT' else 'SHAFT\n竖井\n（重力 −X）'
            ax.text((lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2 + (1.2 if short == 'LT' else 0), txt, ha='center',
                    va='center', fontsize=7.5, zorder=4)
    # trunk openings (x-y projection) and the beam
    for a, b in data.beam:
        ax.plot([a[0], b[0]], [a[1], b[1]], color=SUN, lw=3.2, solid_capstyle='round', zorder=6)
    for i in range(len(data.beam) - 1):
        a, b = data.beam[i][1], data.beam[i + 1][0]
        ax.plot([a[0], b[0]], [a[1], b[1]], color=SUN, lw=1.0, ls=(0, (2, 2)), zorder=6)
    notes = [((11.75, 20.125), 'Sky_502 天窗', (0.0, 23.6)), ((12.62, 18.37), '高处折痕 502↔503（FOLD）', (-3.0, 22.1)),
             ((14.12, 15.87), '503 地面剪口 → 403', (19.5, 21.6)), ((16.12, 11.87), '403 红框地面舱口 → 404 顶舱口', (21.0, 23.4)),
             ((25.0, 11.87), '404 地面格栅 0.6', (31.0, 14.6)), ((27.0, 7.87), '304 格栅（箱子挡着）', (31.0, 11.0)),
             ((28.0, 7.67), '立方体顶孔', (34.2, 9.4)), ((29.68, 4.40), '立方体东孔 → 大厅内窗', (33.0, 6.0)),
             ((31.87, 0.0), 'Sensor_LOBBY', (36.5, 1.4))]
    for (x, y), t, (tx, ty) in notes:
        ax.annotate(t, (x, y), (tx, ty), fontsize=7.5, arrowprops=dict(arrowstyle='-', color='#555', lw=0.7), zorder=7,
                    bbox=dict(boxstyle='round,pad=0.2', fc='white', ec='none', alpha=0.85))
    for k in range(1, 6):
        ax.text(-12.4, G.Y(k) + 1.6, f'{k}F', fontsize=11, fontweight='bold', ha='center', va='center')
    ax.set_xlim(-14, 44)
    ax.set_ylim(-1.5, 24.5)
    ax.set_aspect('equal')
    ax.set_title('纵剖面（x–y，取 z = 0 的教室带；虚线框 = 背后的外廊）与光路主干', fontsize=11)
    ax.set_xlabel('x（东）m')
    ax.set_ylabel('y m')
    ax.grid(alpha=.15)


def cross_section(ax, data):
    """z-y at x = 26 (east bay: 404 / 304 / cube) plus the bridge and north block at x = 6.5 drawn faint."""
    for short, r in data.rooms.items():
        lo, hi = data.outer(r)
        at = lo[0] <= 26.0 <= hi[0]
        far = lo[0] <= 6.5 <= hi[0] and not at and (short in ('BR3', 'N3G') or short.startswith('N3'))
        if not (at or far):
            continue
        z = data.zone[short]
        ax.add_patch(Rectangle((lo[2], lo[1]), hi[2] - lo[2], hi[1] - lo[1], facecolor=ZC[z] if at else 'none',
                               edgecolor=EDGE if at else '#888', lw=1.2 if at else 0.8, ls='-' if at else '--'))
        ax.text((lo[2] + hi[2]) / 2, (lo[1] + hi[1]) / 2, short, ha='center', va='center', fontsize=7)
    for a, b in data.beam[-1:]:
        ax.plot([a[2], b[2]], [a[1], b[1]], color=SUN, lw=3.2, zorder=6)
    ax.text(13.5, 2.0, '天井（室外）', ha='center', fontsize=8, color='#555')
    ax.text(-8.5, 2.0, '操场\n（室外）', ha='center', fontsize=8, color='#555')
    ax.set_xlim(-12, 34)
    ax.set_ylim(-1.5, 24.5)
    ax.set_aspect('equal')
    ax.set_title('横剖面（z–y，x = 26 东端；虚线 = 连廊与北楼，x ≈ 6.5）', fontsize=10)
    ax.set_xlabel('z（北）m')
    ax.grid(alpha=.15)


# room labels moved off the beam / flags / hatches (plan only; room-centre otherwise)
LABEL_AT = {'501': (0.0, 1.6), '403': (19.2, -3.0), '404': (27.6, 2.4), '304': (22.9, -2.6), '402': (8.5, 2.2), '401': (1.0, 2.2)}
# key objects of the zone designs (fixture / object id -> short tag); other Block fixtures are drawn untagged
KEY_TAGS = {'Board_503_Front': '展板', 'Hoarding_G3': '围挡', 'Box_B401': '箱', 'Tray_401': '压板',
            'Box_E304': '箱', 'Cabinet_401_N': '', 'Cabinet_401_S': ''}


def plan(ax, data, k):
    y0, y1 = G.Y(k) - 0.25, G.Y(k) + 3.75 + (0.5 if k == 5 else 0)
    for short, r in data.rooms.items():
        lo, hi = data.outer(r)
        if short == 'SHAFT':
            pass
        elif not (lo[1] < y1 - 0.3 and hi[1] > y0 + 0.3):
            continue
        z = data.zone[short]
        ax.add_patch(Rectangle((lo[0], lo[2]), hi[0] - lo[0], hi[2] - lo[2], facecolor=ZC[z], edgecolor=EDGE, lw=1.1,
                               alpha=0.55 if short == 'SHAFT' else 1.0))
        cx, cz = (lo[0] + hi[0]) / 2, (lo[2] + hi[2]) / 2
        if short.startswith('G') and short[1:].isdigit():
            ax.text(cx - 6, cz, label(short, data).replace('\n', ' '), ha='center', va='center', fontsize=6.5)
        elif short == 'N3G':
            ax.text(cx + 4, cz, label(short, data).replace('\n', ' '), ha='center', va='center', fontsize=6.5)
        elif short == 'SHAFT':
            ax.text(cx, cz, 'SHAFT', ha='center', va='center', fontsize=5.5)
        else:
            lx, lz = LABEL_AT.get(short, (cx, cz))
            ax.text(lx, lz, label(short, data), ha='center', va='center', fontsize=6.5)
        p, s, t = v(r['position']), v(r['size']), r.get('wallThickness', .25)
        # windows
        for w in r.get('windows', []):
            n = {'North': (0, 1), 'South': (0, -1), 'East': (1, 0), 'West': (-1, 0)}[w['wall']]
            if n[1]:
                zz = p[2] + n[1] * (s[2] / 2 + t / 2)
                xs = p[0] + w['offset'] + np.array([-1, 1]) * w['width'] / 2
                ax.plot(xs, [zz, zz], color=WIN, lw=2.2, solid_capstyle='butt')
            else:
                xx = p[0] + n[0] * (s[0] / 2 + t / 2)
                zs = p[2] + w['offset'] + np.array([-1, 1]) * w['width'] / 2
                ax.plot([xx, xx], zs, color=WIN, lw=2.2, solid_capstyle='butt')
        # doors
        for dd in r['doors']:
            kind = dd['kind']
            col = RED if kind == 'Reconfigurable' else FOLD if kind == 'Fold' else CUT if kind == 'Cut' else EDGE
            if any(c.get('open') and dd['socketId'] in (c['a'], c['b']) for c in data.d['cuts']):
                col = OPEN
            wall = dd['wall']
            if wall in ('Floor', 'Ceiling'):
                cx2, cz2 = p[0] + dd.get('offset', 0), p[2] + dd.get('offsetZ', 0)
                ax.add_patch(Rectangle((cx2 - 1.1, cz2 - 1.1), 2.2, 2.2, facecolor='none', edgecolor=col, lw=1.6,
                                       ls='--' if wall == 'Ceiling' else '-'))
                continue
            if short == 'SHAFT' and abs(dd.get('elevation', 0) - (G.Y(k) + (1.5 if k == 5 else 0) + 0.15)) > 0.01:
                continue
            n = {'North': (0, 1), 'South': (0, -1), 'East': (1, 0), 'West': (-1, 0)}[wall]
            if n[1]:
                zz = p[2] + n[1] * (s[2] / 2 + t / 2)
                xs = p[0] + dd.get('offset', 0) + np.array([-1.1, 1.1])
                ax.plot(xs, [zz, zz], color=col, lw=4.0, solid_capstyle='butt')
            else:
                xx = p[0] + n[0] * (s[0] / 2 + t / 2)
                zs = p[2] + dd.get('offset', 0) + np.array([-1.1, 1.1])
                ax.plot([xx, xx], zs, color=col, lw=4.0, solid_capstyle='butt')
        for a in r.get('apertures', []):
            if a['wall'] in ('Floor', 'Ceiling'):
                ax.add_patch(Rectangle((p[0] + a['offset'] - .3, p[2] + a.get('offsetZ', 0) - .3), .6, .6, color=SUN,
                                       ec='#7a5a00', lw=0.8, zorder=5))
        for f in r.get('fixtures', []):
            if f['type'] == 'Block':
                c, sz = v(f['center']), v(f['size'])
                ax.add_patch(Rectangle((p[0] + c[0] - sz[0] / 2, p[2] + c[2] - sz[2] / 2), sz[0], sz[2], facecolor='#8a8a8a',
                                       edgecolor='#333', lw=0.6, zorder=6))
            elif f['type'] == 'Tray':
                w = f.get('inner', 1.6)
                ax.add_patch(Rectangle((p[0] + f['center']['x'] - w / 2, p[2] + f['center']['z'] - w / 2), w, w,
                                       facecolor='none', edgecolor='#7a3d00', lw=1.0, ls=':', zorder=6))
            tag = KEY_TAGS.get(f['id'])
            if tag:
                ax.text(p[0] + f['center']['x'], p[2] + f['center']['z'] - (1.6 if f['id'] == 'Tray_401' else 0) + (2.2 if f['id'] == 'Hoarding_G3' else 0),
                        tag, ha='center', va='center', fontsize=6, color='#222', zorder=11,
                        bbox=dict(boxstyle='round,pad=0.15', fc='white', ec='none', alpha=0.8))
            if f['type'] == 'Sensor':
                ax.add_patch(plt.Circle((p[0] + f['center']['x'], p[2] + f['center']['z']), 0.4, color='#ff8a00',
                                        ec='#7a3d00', zorder=6))
    for o in data.d.get('objects') or []:
        r = data.rooms[o['roomId'][5:]]
        if data.storey(r) != k:
            continue
        q, h = v(r['position']) + v(o['position']), o.get('size', 1.0) / 2
        ax.add_patch(Rectangle((q[0] - h, q[2] - h), 2 * h, 2 * h, facecolor='#b07a3a', edgecolor='#4a2f10', lw=0.8,
                               zorder=7))
        ax.text(q[0] + h + 0.9, q[2] - h - 0.6, KEY_TAGS.get(o['id'], ''), fontsize=6, zorder=11,
                bbox=dict(boxstyle='round,pad=0.15', fc='white', ec='none', alpha=0.8))
    # beam inside this storey
    for a, b in data.beam:
        lo_y, hi_y = min(a[1], b[1]), max(a[1], b[1])
        if hi_y < y0 or lo_y > y1:
            continue
        ta = (np.clip(a[1], y0, y1) - a[1]) / (b[1] - a[1]) if b[1] != a[1] else 0
        tb = (np.clip(b[1], y0, y1) - a[1]) / (b[1] - a[1]) if b[1] != a[1] else 1
        pa, pb = a + (b - a) * ta, a + (b - a) * tb
        ax.annotate('', (pb[0], pb[2]), (pa[0], pa[2]),
                    arrowprops=dict(arrowstyle='-|>', color=SUN, lw=2.6, mutation_scale=12), zorder=8)
    for zid, c in data.cps:
        r = data.rooms[c['roomId'][5:]]
        if data.storey(r) != k:
            continue
        p = v(r['position']) + v(c['spawn'])
        ax.plot([p[0], p[0]], [p[2], p[2] + 1.6], color='#0A6B3B', lw=1.8, zorder=9)
        ax.add_patch(Polygon([(p[0], p[2] + 1.6), (p[0] + 1.2, p[2] + 1.2), (p[0], p[2] + 0.8)], color='#18A058',
                             zorder=9))
    if k == 5:
        sp = v(data.d['playerSpawn']['position'])
        ax.plot(sp[0], sp[2], marker='*', ms=12, color='#0A6B3B', zorder=10)
    ax.set_xlim(-10, 43)
    ax.set_ylim(-9.5, 32.5 if k == 3 else 11.5)
    ax.set_aspect('equal')
    ax.set_title(f'{k}F（y = {G.Y(k):.0f}）', fontsize=11, loc='left')
    ax.grid(alpha=.12)
    ax.tick_params(labelsize=7)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    data = Data()
    fig = plt.figure(figsize=(18, 6.6))
    gs = fig.add_gridspec(1, 2, width_ratios=[58, 46])
    section(fig.add_subplot(gs[0]), data)
    cross_section(fig.add_subplot(gs[1]), data)
    handles = [Patch(facecolor=ZC[z], edgecolor=EDGE, label=f'{z} 区 · {G.ZONE_NAMES[z][0]}') for z in ZC]
    handles.append(Line2D([0], [0], color=SUN, lw=3, label='光（主解状态，beam_model 追踪）'))
    fig.legend(handles=handles, loc='lower center', ncol=7, fontsize=8.5, frameon=False)
    fig.tight_layout(rect=(0, 0.05, 1, 1))
    fig.savefig(OUT / 'C4_school_section.png', dpi=130)
    plt.close(fig)

    fig = plt.figure(figsize=(13, 24))
    gs = fig.add_gridspec(5, 1, height_ratios=[21, 21, 42, 21, 21])
    for row, k in enumerate((5, 4, 3, 2, 1)):
        plan(fig.add_subplot(gs[row]), data, k)
    handles = [Patch(facecolor=ZC[z], edgecolor=EDGE, label=f'{z} 区 · {G.ZONE_NAMES[z][0]}') for z in ZC]
    handles += [Line2D([0], [0], color=OPEN, lw=4, label='常开门洞（X1）'), Line2D([0], [0], color=EDGE, lw=4, label='固定门'),
                Line2D([0], [0], color=RED, lw=4, label='红框门'), Line2D([0], [0], color=FOLD, lw=4, label='折痕板'),
                Line2D([0], [0], color=CUT, lw=1.6, label='剪口（实线 = 地面，虚线 = 天花板）'),
                Line2D([0], [0], color=WIN, lw=2.2, label='窗 / 外廊开口'),
                Patch(facecolor=SUN, edgecolor='#7a5a00', label='天窗 / 格栅 / 小孔'),
                Line2D([0], [0], color=SUN, lw=2.6, label='光（本层内的一段）'),
                Patch(facecolor='#18A058', label='存档点'), Patch(facecolor='#8a8a8a', edgecolor='#333', label='家具 / 展板 / 围挡（挡人）'),
                Patch(facecolor='#b07a3a', edgecolor='#4a2f10', label='箱子（开局位置）')]
    fig.legend(handles=handles, loc='lower center', ncol=5, fontsize=9, frameon=False)
    fig.suptitle('Level_C4_School 各层平面（x 向东，z 向北；由关卡 JSON 生成）', fontsize=13)
    fig.tight_layout(rect=(0, 0.04, 1, 0.985))
    fig.savefig(OUT / 'C4_school_plans.png', dpi=110)
    plt.close(fig)
    print('wrote', OUT / 'C4_school_section.png', 'and', OUT / 'C4_school_plans.png')


if __name__ == '__main__':
    main()
