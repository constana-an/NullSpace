#!/usr/bin/env python3
"""Zone E diagram (Documentation/GDD/c4/img/C4_zone_e.png), drawn from the level JSON and the gaze model:
  left:  3F plan of zone E — rooms, doors (red = Reconfigurable), windows, the G3 hoarding, the box, the beam spot, and
         the north-gallery eye positions that discover Socket_304_r (physical_model CLAIM, eye 1.65 m) with sample
         sight lines;
  right: cross section x = 27.5 (z-y) — the sight line from the north gallery through three panes onto the top half of
         the red door; a G3 eye at jump apex (2.75 m) is drawn for comparison (G3 east of the hoarding is unreachable).
Usage: /opt/miniconda3/bin/python3 Tools/LevelSolver/draw_c4_zone_e.py"""
import json
import sys
from pathlib import Path

import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt  # noqa: E402
import numpy as np  # noqa: E402
from matplotlib import font_manager  # noqa: E402
from matplotlib.patches import Rectangle  # noqa: E402

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
sys.path.insert(0, str(HERE))
import physical_model as pm  # noqa: E402

LEVEL = ROOT / 'Assets/_Project/Data/Levels/Level_C4_School.json'
OUT = ROOT / 'Documentation/GDD/c4/img/C4_zone_e.png'
FONT = '/System/Library/Fonts/STHeiti Medium.ttc'
font_manager.fontManager.addfont(FONT)
plt.rcParams['font.family'] = font_manager.FontProperties(fname=FONT).get_name()
plt.rcParams['axes.unicode_minus'] = False
RED, WIN, OPEN, EDGE, SUN, EYE = '#D0352C', '#3C8DD8', '#8A8A8A', '#2B2B33', '#E8A800', '#2E8B57'
E_ROOMS = ['301', '302', '303', '304', 'G3', 'T3', 'BR3', 'N3G', 'N301', 'N302']
NAMES = {'301': '高二(1)班', '302': '高二(2)班', '303': '高二(3)班', '304': '304 锁着的教室', 'G3': 'G3 三楼外廊',
         'T3': 'T3 卫生间\n(维修)', 'BR3': 'BR3\n连廊', 'N3G': 'N3G 北楼外廊', 'N301': 'N301 生物实验室',
         'N302': 'N302 标本室'}
TARGET = 'Socket_304_r'


def v(d):
    return np.array([d['x'], d['y'], d['z']], float)


def seen_targets(m, door, eye):
    tgts, fr = m.target_points(door, False)
    n = fr['normal']
    E = np.repeat(eye[None], len(tgts), 0)
    V = tgts - E
    D = V / np.linalg.norm(V, axis=1)[:, None]
    t = ((fr['center'] - E) @ n) / (D @ n)
    stop = t - fr['thickness'] - 0.05
    ok = (t > 0) & (stop > 0)
    out = np.zeros(len(tgts), bool)
    if ok.any():
        solid, mem, glass = m.ray_hits(E[ok], D[ok], stop[ok])
        out[ok] = glass & ~solid & ~mem
    return tgts[out]


def main():
    d = json.loads(LEVEL.read_text())
    rooms = {r['roomId'][5:]: r for r in d['rooms']}
    links = {c['a'] for c in d['connections']} | {c['b'] for c in d['connections']}
    m = pm.LevelModel(str(LEVEL))
    door = m.doors[TARGET]
    fig, (ax, bx) = plt.subplots(1, 2, figsize=(17, 9), gridspec_kw={'width_ratios': [1.25, 1]})

    # ---------------- plan
    for short in E_ROOMS:
        r = rooms[short]
        p, s, t = v(r['position']), v(r['size']), r['wallThickness']
        ax.add_patch(Rectangle((p[0] - s[0] / 2 - t, p[2] - s[2] / 2 - t), s[0] + 2 * t, s[2] + 2 * t, fc='#F2C9D9',
                               ec=EDGE, lw=1.0, zorder=1))
        ax.add_patch(Rectangle((p[0] - s[0] / 2, p[2] - s[2] / 2), s[0], s[2], fc='#FBEFF4', ec='none', zorder=1))
        ax.text(p[0] - (2.6 if short == '304' else 0), p[2], NAMES[short], ha='center', va='center', fontsize=8, zorder=6)
        half = {'North': (0, 1), 'South': (0, -1), 'East': (1, 0), 'West': (-1, 0)}
        for w in r.get('windows', []):
            nx, nz = half[w['wall']]
            if nx == 0:
                zc = p[2] + nz * (s[2] / 2 + t / 2)
                ax.plot([p[0] + w['offset'] - w['width'] / 2, p[0] + w['offset'] + w['width'] / 2], [zc, zc], color=WIN,
                        lw=2.2, zorder=3)
            else:
                xc = p[0] + nx * (s[0] / 2 + t / 2)
                ax.plot([xc, xc], [p[2] + w['offset'] - w['width'] / 2, p[2] + w['offset'] + w['width'] / 2], color=WIN,
                        lw=2.2, zorder=3)
        for dr in r['doors']:
            if dr['wall'] not in half:
                continue
            nx, nz = half[dr['wall']]
            off, wdt = dr.get('offset', 0), 2.2
            red = dr['kind'] == 'Reconfigurable'
            col = RED if red else (OPEN if dr['kind'] == 'Cut' else EDGE)
            lw = 5 if red else 4
            if nx == 0:
                zc = p[2] + nz * (s[2] / 2 + t / 2)
                ax.plot([p[0] + off - wdt / 2, p[0] + off + wdt / 2], [zc, zc], color=col, lw=lw, zorder=4,
                        solid_capstyle='butt')
            else:
                xc = p[0] + nx * (s[0] / 2 + t / 2)
                ax.plot([xc, xc], [p[2] + off - wdt / 2, p[2] + off + wdt / 2], color=col, lw=lw, zorder=4,
                        solid_capstyle='butt')
            if red:
                lab = dr['socketId'][7:] + ('  (sill %.1f)' % dr['elevation'] if dr.get('elevation') else '')
                ax.annotate(lab, ((p[0] + off) if nx == 0 else xc, zc if nx == 0 else p[2] + off), fontsize=8,
                            color=RED, xytext={'Socket_BR3_rN': (-58, -10), 'Socket_N3G_rS': (36, 7)}.get(
                                dr['socketId'], (4, -12 if nz < 0 else 6)), textcoords='offset points', zorder=7)
        for f in r.get('fixtures', []):
            if f['type'] == 'Block':
                c, sz = v(f['center']) + p, v(f['size'])
                ax.add_patch(Rectangle((c[0] - sz[0] / 2, c[2] - sz[2] / 2), sz[0], sz[2], fc='#555', ec='k', zorder=5))
                ax.annotate('施工围挡 Hoarding_G3\n(到顶、满宽)', (c[0], c[2] + 1.5), xytext=(-70, 22),
                            textcoords='offset points', fontsize=8, arrowprops=dict(arrowstyle='->', lw=0.8))
        for a in r.get('apertures', []):
            ax.add_patch(Rectangle((p[0] + a['offset'] - 0.3, p[2] + a['offsetZ'] - 0.3), 0.6, 0.6, fc=SUN, ec='k',
                                   lw=0.6, zorder=5))
    for o in d['objects']:
        if o['roomId'][5:] in E_ROOMS:
            c = v(rooms[o['roomId'][5:]]['position']) + v(o['position'])
            ax.add_patch(Rectangle((c[0] - 0.5, c[2] - 0.5), 1, 1, fc='#B5793A', ec='k', alpha=0.85, zorder=6))
            ax.annotate('箱子 Box_E304\n(压在 Gap_304B 上)', (c[0], c[2]), xytext=(8, 18), textcoords='offset points',
                        fontsize=8, zorder=7)
    # gaze: CLAIM eye positions in N3G that see the red door, and sample sight lines
    n3g = m.by_id['Room_N3G']
    hx, hz = n3g.size[0] / 2 - 0.36, n3g.size[2] / 2 - 0.36
    good = []
    for x in np.arange(-hx, hx + 1e-6, 0.25):
        for z in np.arange(-hz, hz + 1e-6, 0.25):
            e = n3g.pos + np.array([x, 1.65, z])
            tg = seen_targets(m, door, e)
            if len(tg):
                good.append((e, tg))
    for e, _ in good:
        ax.plot(e[0], e[2], 's', color=EYE, ms=3.2, zorder=6)
    for e, tg in good[::23]:
        tt = tg[len(tg) // 2]
        ax.plot([e[0], tt[0]], [e[2], tt[2]], color=EYE, lw=0.6, alpha=0.7, zorder=5)
    xs = [e[0] for e, _ in good]
    ax.text(np.mean(xs), n3g.pos[2] + 2.3, f'绿点：站在这里（眼高 1.65）看得见 304 的红门\nx = {min(xs):.1f} … {max(xs):.1f}',
            ha='center', fontsize=8.5, color=EYE)
    ax.set_xlim(-5.5, 35.5)
    ax.set_ylim(-5.5, 33)
    ax.set_aspect('equal')
    ax.set_title('E 区 三楼平面（y = 8，x 向东、z 向北）', fontsize=11)
    ax.grid(alpha=0.2)

    # ---------------- section at x = 27.5 (z horizontal, y vertical)
    X = door.frame()['center'][0]
    for short in ('304', 'G3', 'N3G'):
        r = rooms[short]
        p, s, t = v(r['position']), v(r['size']), r['wallThickness']
        bx.add_patch(Rectangle((p[2] - s[2] / 2 - t, p[1] - t), s[2] + 2 * t, s[1] + 2 * t, fc='#555', ec='none', zorder=1))
        bx.add_patch(Rectangle((p[2] - s[2] / 2, p[1]), s[2], s[1], fc='#FBEFF4', ec='none', zorder=2))
        bx.text(p[2], p[1] + s[1] - 0.25, short, ha='center', fontsize=9, zorder=6)
        half = {'North': 1, 'South': -1}
        for w in r.get('windows', []):
            if w['wall'] in half and abs(p[0] + w['offset'] - X) <= w['width'] / 2:
                zc = p[2] + half[w['wall']] * (s[2] / 2 + t / 2)
                bx.add_patch(Rectangle((zc - t / 2 - 0.01, p[1] + w['elevation']), t + 0.02, w['height'], fc=WIN, ec='none',
                                       zorder=3))
        for dr in r['doors']:
            if dr['wall'] in half and abs(p[0] + dr.get('offset', 0) - X) <= 1.1:
                zc = p[2] + half[dr['wall']] * (s[2] / 2 + t / 2)
                el = dr.get('elevation', 0)
                bx.add_patch(Rectangle((zc - t / 2 - 0.02, p[1] + el), t + 0.04, 2.2, fc=RED, ec='none', zorder=3))
                bx.annotate(f"{dr['socketId'][7:]}  门槛 {el:.1f} m", (zc, p[1] + el + 1.1), xytext=(6, -62),
                            textcoords='offset points', fontsize=8, color=RED, zorder=7)
    for o in d['objects']:
        c = v(rooms[o['roomId'][5:]]['position']) + v(o['position'])
        bx.add_patch(Rectangle((c[2] - 0.5, c[1]), 1, 1, fc='#B5793A', ec='k', zorder=4))
    # sight lines in the plane x = X: eyes along N3G z, standing; draw those that see the door
    for z in np.arange(20.4, 22.7, 0.75):
        e = np.array([X, 9.65, z])
        tg = seen_targets(m, door, e)
        if len(tg):
            for tt in (tg[np.argmin(tg[:, 1])], tg[np.argmax(tg[:, 1])]):
                bx.plot([e[2], tt[2]], [e[1], tt[1]], color=EYE, lw=0.8, zorder=5)
            bx.plot(e[2], e[1], 'o', color=EYE, ms=4, zorder=6)
    bx.text(21.3, 8.6, '北楼外廊\n眼高 1.65', color=EYE, fontsize=8, ha='center')
    for (z, h, lab) in ((7.2, 10.75, 'G3 跳到最高（2.75）\n—— 但围挡挡住，到不了这里'),):
        bx.plot(z, h, 'x', color='k', ms=7, zorder=6)
        bx.annotate(lab, (z, h), xytext=(30, -70), textcoords='offset points', fontsize=8,
                    arrowprops=dict(arrowstyle='->', lw=0.7))
    bx.set_xlim(-5, 23.5)
    bx.set_ylim(7.4, 12.2)
    bx.set_aspect(2.5)
    bx.set_title(f'剖面 x = {X:.1f}（z 向北 →，y 向上；竖向放大 2.5 倍）\n视线穿过三层玻璃（四道窗口），上扬落在红门上半部', fontsize=11)
    bx.grid(alpha=0.2)
    fig.tight_layout()
    fig.savefig(OUT, dpi=110)
    print('wrote', OUT.relative_to(ROOT))


if __name__ == '__main__':
    main()
