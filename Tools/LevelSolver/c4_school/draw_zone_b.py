#!/usr/bin/env python3
"""Plan of zone B (4F) of Level_C4_School, read from the level JSON: Documentation/GDD/c4/img/C4_zone_B_plan.png.
Usage: /opt/miniconda3/bin/python3 Tools/LevelSolver/c4_school/draw_zone_b.py"""
import json
from pathlib import Path

import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt  # noqa: E402
from matplotlib.patches import Rectangle, Circle  # noqa: E402

ROOT = Path(__file__).resolve().parents[3]
LEVEL = ROOT / 'Assets/_Project/Data/Levels/Level_C4_School.json'
OUT = ROOT / 'Documentation/GDD/c4/img/C4_zone_B_plan.png'
plt.rcParams['font.sans-serif'] = ['PingFang SC', 'Heiti SC', 'Arial Unicode MS', 'DejaVu Sans']

NAMES = {'401': '401 准备室', '402': '402 化学实验室', '403': '403 物理实验室', '404': '404 仪器室', 'G4': 'G4 四楼外廊',
         'T4': 'T4', 'Q4': 'Q4 前室'}


def main():
    d = json.loads(LEVEL.read_text())
    rooms = {r['roomId'][5:]: r for r in d['rooms']}
    open_s = {s for c in d['cuts'] if c.get('open') for s in (c['a'], c['b'])}
    linked = {s for c in d['connections'] for s in (c['a'], c['b'])}
    fig, ax = plt.subplots(figsize=(15, 6.2))
    for short in ('401', '402', '403', '404', 'G4', 'T4', 'Q4'):
        r = rooms[short]
        p, s = r['position'], r['size']
        x0, z0 = p['x'] - s['x'] / 2, p['z'] - s['z'] / 2
        ax.add_patch(Rectangle((x0, z0), s['x'], s['z'], fill=True, fc='#f4f1ea' if short != 'Q4' else '#e4e4e4',
                               ec='#223', lw=2))
        ax.text(p['x'], p['z'] + (s['z'] / 2 - 0.6 if short.startswith('4') else 0.9), NAMES[short], ha='center',
                fontsize=10, weight='bold')
        for w in r.get('windows', []):
            seg(ax, p, s, w['wall'], w['offset'], w['width'], '#6ab', 4)
        for dr in r['doors']:
            sid, wall = dr['socketId'], dr['wall']
            if wall in ('Floor', 'Ceiling'):
                cx, cz = p['x'] + dr.get('offset', 0), p['z'] + dr.get('offsetZ', 0)
                red = dr['kind'] == 'Reconfigurable'
                ax.add_patch(Rectangle((cx - 1.1, cz - 1.1), 2.2, 2.2, fill=False, ec='#d22' if red else '#888',
                                       lw=2, ls='-' if wall == 'Floor' else '--'))
                lx = cx + (2.3 if sid == 'Socket_403_cC' else 0)   # 403_cC: beside the hatch, clear of the cp_b star
                ax.text(lx, cz - 0.15, sid[7:] + ('\n(地面，人下不去)' if wall == 'Floor' else '\n(天花板)'), ha='center',
                        fontsize=7, color='#d22' if red else '#666')
                continue
            if sid in open_s:
                col, lw = '#f4f1ea', 6
            elif dr.get('powered') is False:
                col, lw = '#e90', 6
            elif dr['kind'] == 'Fixed' and sid not in linked:
                col, lw = '#555', 6
            else:
                col, lw = '#36c', 6
            seg(ax, p, s, wall, dr.get('offset', 0), 2.2, col, lw)
        for f in r.get('fixtures', []):
            c = f['center']
            if f['type'] == 'Block':
                low = f['size']['y'] <= 0.3          # rails / curbs the player steps over
                ax.add_patch(Rectangle((p['x'] + c['x'] - f['size']['x'] / 2, p['z'] + c['z'] - f['size']['z'] / 2),
                                       f['size']['x'], f['size']['z'], fc='#d8cdb5' if low else '#9a8a70',
                                       ec='#998' if low else '#554'))
            elif f['type'] == 'Tray':
                h = f['inner'] / 2 + f['rim']
                ax.add_patch(Rectangle((p['x'] + c['x'] - h, p['z'] + c['z'] - h), 2 * h, 2 * h, fc='#fc6', ec='#a70'))
                ax.text(p['x'] + c['x'], p['z'] + c['z'] + h + 0.1, f['plate']['id'], ha='center', fontsize=7)
            elif f['type'] == 'Sensor':
                ax.add_patch(Circle((p['x'] + c['x'], p['z'] + c['z']), 0.4, fc='#ffe14d', ec='#a80'))
                ax.text(p['x'] + c['x'], p['z'] + c['z'] - 0.85, '感光板', ha='center', fontsize=8)
        for a in r.get('apertures', []):
            ax.add_patch(Rectangle((p['x'] + a['offset'] - .3, p['z'] + a['offsetZ'] - .3), .6, .6, fc='#222'))
            ax.text(p['x'] + a['offset'] + .45, p['z'] + a['offsetZ'] - .2, a['id'], fontsize=7)
    # push directions (room-local x from -> to; the 404 track is two-way)
    pushes = {'Box_B401': (-1.0, -3.1, '->'), 'Box_B404': (-1.0, 0.45, '<->')}
    for o in d['objects']:
        if o['id'] in pushes:
            r = rooms[o['roomId'][5:]]['position']
            h = o['size'] / 2
            ox, oz = r['x'] + o['position']['x'], r['z'] + o['position']['z']
            ax.add_patch(Rectangle((ox - h, oz - h), 2 * h, 2 * h, fc='#c84', ec='#520', lw=1.5, alpha=0.85))
            a, b, style = pushes[o['id']]
            ax.annotate('', xy=(r['x'] + b, oz), xytext=(r['x'] + a, oz),
                        arrowprops=dict(arrowstyle=style, color='#520', lw=1.5))
            ax.text(ox, oz - 1.15 - (0.35 if o['id'] == 'Box_B404' else 0), f"{o['id']} {o['size']} m",
                    ha='center', fontsize=8)
    # beam marks
    ax.plot([14.125, 16.125], [-1.0, 1.0], color='#fb0', lw=3)
    ax.plot([10.0, 11.81], [-1.6, 0.21], color='#fb0', lw=3, ls=':')
    ax.plot([24.06, 25.94], [-2.5, -0.62], color='#fb0', lw=3, ls='--')
    for cp in next(z for z in d['zones'] if z['id'] == 'B')['checkpoints']:
        r = rooms[cp['roomId'][5:]]['position']
        ax.plot(r['x'] + cp['center']['x'], r['z'] + cp['center']['z'], marker='*', ms=16, color='#2a2')
        ax.text(r['x'] + cp['center']['x'] - 0.4, r['z'] + cp['center']['z'] - 0.9, 'cp_b', fontsize=8, color='#2a2')
    leg = [('#f4f1ea', '常开门洞'), ('#e90', '电路门（P1: 感光板 或 401 压板；P2 另加 404 压板）'), ('#555', '锁着的门'),
           ('#36c', '固定门（通）'), ('#6ab', '窗'), ('#d8cdb5', '0.25 m 导轨 / 端挡（人可跨过）'),
           ('#fb0', '光（实线 403；点线 连 402 时；虚线 连 404 时）')]
    for i, (c, t) in enumerate(leg):
        ax.plot([], [], color=c, lw=6 if i < 6 else 3, label=t)
    ax.legend(loc='lower center', bbox_to_anchor=(0.5, -0.2), ncol=3, fontsize=9, frameon=False)
    ax.set_xlim(-9.5, 35)
    ax.set_ylim(-4.8, 8.2)
    ax.set_aspect('equal')
    ax.set_title('B 区 四楼实验室 平面（x 向东、z 向北，单位 m）', fontsize=12)
    ax.grid(alpha=.15)
    fig.tight_layout()
    fig.savefig(OUT, dpi=110)
    print(f'wrote {OUT}')


def seg(ax, p, s, wall, offset, width, col, lw):
    x, z = p['x'], p['z']
    hx, hz = s['x'] / 2, s['z'] / 2
    if wall in ('North', 'South'):
        zz = z + (hz if wall == 'North' else -hz)
        ax.plot([x + offset - width / 2, x + offset + width / 2], [zz, zz], color=col, lw=lw, solid_capstyle='butt')
    else:
        xx = x + (hx if wall == 'East' else -hx)
        ax.plot([xx, xx], [z + offset - width / 2, z + offset + width / 2], color=col, lw=lw, solid_capstyle='butt')


if __name__ == '__main__':
    main()
