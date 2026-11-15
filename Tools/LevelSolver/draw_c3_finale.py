#!/usr/bin/env python3
"""Top-down diagrams for the chapter-3 finale drafts (Levels_C3_F_v0.2.md). Usage: python3 Tools/LevelSolver/draw_c3_finale.py"""
import sys, json
sys.path.insert(0, str(__import__('pathlib').Path(__file__).resolve().parent))
import numpy as np
import matplotlib; matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib import font_manager
from matplotlib.patches import Rectangle, Circle, FancyArrowPatch
from solve import Level
from beam_model import trace, BeamWorld
FP = font_manager.FontProperties(fname='/System/Library/Fonts/STHeiti Medium.ttc')
plt.rcParams['font.family'] = FP.get_name()
font_manager.fontManager.addfont('/System/Library/Fonts/STHeiti Medium.ttc')
plt.rcParams['font.sans-serif'] = [FP.get_name()]
plt.rcParams['axes.unicode_minus'] = False
COL = dict(fixed='#27406F', reconfigurable='#D0352C', fold='#E8892B', cut='#1D1B20')
SUNC = '#E8B400'

def door_seg(L, sid, pose):
    fr = L.doors[sid].frame(pose)
    c, r, u, n = fr['center'], fr['right'], fr['up'], fr['normal']
    corners = [c + r * a * 1.1 + u * b * 1.1 for a in (-1, 1) for b in (-1, 1)]
    xs = [p[0] for p in corners]; zs = [p[2] for p in corners]
    return min(xs), max(xs), min(zs), max(zs), abs(n[1]) > 0.5

def draw(path, out, title, route, light_state, panels, notes=(), sun_xy=(0.05, 0.92), figsize=(13, 9), label_off=None, lower=()):
    """route: list of (roomId, label); light_state: dict(poses=..., edges=..., cuts=..., boxes=...); panels: list of (title, room filter fn)"""
    L = Level(json.load(open(path)))
    label_off = label_off or {}
    poses = list(L.initial().poses)
    for rid, p in light_state.get('poses', {}).items(): poses[L.room_index[rid]] = p
    poses = tuple(poses)
    boxes = light_state.get('boxes', L.initial().boxes)
    edges = list(light_state.get('edges', [])) + list(L.initial().links)
    cuts = list(light_state.get('cuts', []))
    b_, doors, sens, aps = L.beams.geometry(poses)
    partners = {a: b for e in edges + cuts for a, b in (e, e[::-1])}
    w = BeamWorld(b_ + L.box_geometry(boxes), doors, partners, sens, {s for e in cuts for s in e})
    traces = [trace(o, L.beams.sun, w) for _, _, o in aps]
    fig, axes = plt.subplots(1, len(panels), figsize=figsize, squeeze=False, gridspec_kw={'width_ratios': [p[2] if len(p) > 2 else 1 for p in panels]})
    for ax, panel in zip(axes[0], panels):
        ptitle, keep = panel[0], panel[1]
        ax.set_title(ptitle, fontproperties=FP, fontsize=13)
        ax.set_aspect('equal'); ax.grid(alpha=0.15)
        ax.set_xlabel('x（东 →）', fontproperties=FP); ax.set_ylabel('z（北 ↑）', fontproperties=FP)
        for rid, R in L.rooms.items():
            if not keep(R): continue
            pose = poses[L.room_index[rid]] if R.axes else 0
            sx, sy, sz = R.size; x, y, z = R.pos
            dashed = rid in lower
            ax.add_patch(Rectangle((x - sx / 2, z - sz / 2), sx, sz, fill=True, fc='#FBF5E4' if not R.axes else '#E9F3F8',
                                   ec='#1D1B20', lw=2.2 if R.axes else 1.4, ls='--' if dashed else '-', zorder=1))
            name = rid.replace('Room_', '')
            tag = '双轴立方体' if len(R.axes) == 2 else ('单轴立方体' if R.axes else '')
            dx, dz = label_off.get(rid, (0, 0))
            ax.text(x - sx / 2 + dx, z + sz / 2 + 0.35 + dz, f"{name}  ·  y={y:g}  ·  {sx:g}×{sy:g}×{sz:g}" + (f"  ·  {tag}" if tag else ''),
                    fontproperties=FP, fontsize=8.5, va='bottom', ha='left', zorder=6, fontweight='bold')
            for d in R.doors:
                x0, x1, z0, z1, hatch = door_seg(L, d.sid, pose)
                k = d.kind.lower(); c = COL.get(k, '#27406F')
                ls = '--' if k in ('fold', 'cut') else '-'
                if hatch:
                    ax.add_patch(Rectangle((x0, z0), x1 - x0, z1 - z0, fill=False, ec=c, lw=2, ls=ls, zorder=4))
                else:
                    ax.plot([x0, x1], [z0, z1], color=c, lw=5 if k not in ('fold', 'cut') else 3.5, ls=ls, solid_capstyle='butt', zorder=4)
                cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
                fr = L.doors[d.sid].frame(pose)
                el = fr['center'][1] - R.pos[1]
                lab = d.sid.replace('Socket_', '')
                if not hatch: lab += f"\n洞心高{el:.1f}"
                else: lab += ('\n顶' if fr['normal'][1] > 0 else '\n地')
                nx, nz = fr['normal'][0], fr['normal'][2]
                ax.text(cx - nx * 1.0, cz - nz * 1.0, lab, fontproperties=FP, fontsize=7, color=c, ha='center', va='center', zorder=7,
                        bbox=dict(fc='white', ec='none', alpha=0.75, pad=0.5))
            for wdw in R.raw.get('windows', []):
                n = {'North': (0, 1), 'South': (0, -1), 'East': (1, 0), 'West': (-1, 0)}[wdw['wall']]
                o = wdw.get('offset', 0); hw = wdw['width'] / 2
                if n[0]: xs = [x + n[0] * sx / 2] * 2; zs = [z + o - hw, z + o + hw]
                else: xs = [x + o - hw, x + o + hw]; zs = [z + n[1] * sz / 2] * 2
                ax.plot(xs, zs, color='#7FC8E8', lw=6, alpha=0.9, zorder=3)
                ax.text(np.mean(xs) + n[0] * 0.9, np.mean(zs) + n[1] * 0.9, '窗', fontproperties=FP, fontsize=7, color='#3A8DB5', ha='center', va='center', zorder=7)
            for a in R.raw.get('apertures', []):
                c = R.world_point(R.aperture_center(a), pose)
                ax.add_patch(Rectangle((c[0] - 0.35, c[2] - 0.35), 0.7, 0.7, fc=SUNC, ec='#8a6d00', lw=1, zorder=5))
                ax.text(c[0], c[2] - 0.75, a['id'].replace('Sky_', '天窗 '), fontproperties=FP, fontsize=6.5, ha='center', va='top', color='#8a6d00', zorder=7)
            for f in R.raw.get('fixtures', []):
                if f['type'] == 'Sensor':
                    s = next(s for s in sens if s.id == f['id'])
                    lit = any(t.lit_sensor == f['id'] for t in traces)
                    ax.add_patch(Circle((s.center[0], s.center[2]), 0.4, fc='#FFF3B8' if lit else 'white', ec='#F2C53D', lw=2.5, zorder=5))
                    ax.text(s.center[0], s.center[2] + 0.6, '感光板 ' + f['id'].replace('Sensor_', '') + (' ●' if lit else ' ○'), fontproperties=FP, fontsize=7, ha='center', color='#9a7a00', zorder=7)
                elif f['type'] == 'Block':
                    c = np.array([f['center'][k] for k in 'xyz']); s = np.array([f['size'][k] for k in 'xyz'])
                    ax.add_patch(Rectangle((x + c[0] - s[0] / 2, z + c[2] - s[2] / 2), s[0], s[2], fc='#d9d2c0', ec='#8e8a7e', lw=0.6, zorder=2))
            for o in L.raw.get('objects', []):
                if o['roomId'] == rid:
                    spot = L.spots[o['id']][boxes[L.box_ids.index(o['id'])]]
                    c = L.rooms[spot['room']].pos + np.array(spot['center'])
                    ax.add_patch(Rectangle((c[0] - 0.5, c[2] - 0.5), 1, 1, fc='#D99A4E', ec='#8E5A2E', lw=1.5, zorder=5))
                    ax.text(c[0], c[2], '箱', fontproperties=FP, fontsize=7, ha='center', va='center', zorder=8)
        kept = [R for R in L.rooms.values() if keep(R)]
        def inpanel(p):
            for R in kept:
                lo = R.pos + np.array([-R.size[0] / 2 - 0.3, -0.3, -R.size[2] / 2 - 0.3]); hi = R.pos + np.array([R.size[0] / 2 + 0.3, R.size[1] + 0.3, R.size[2] / 2 + 0.3])
                if np.all(p >= lo) and np.all(p <= hi): return True
            return False
        for t in traces:
            for i, (a, b) in enumerate(t.segments):
                if not inpanel((a + b) / 2): continue
                ax.plot([a[0], b[0]], [a[2], b[2]], color=SUNC, lw=3.2, alpha=0.95, zorder=8, solid_capstyle='round')
                if i + 1 < len(t.segments):
                    nxt = t.segments[i + 1][0]
                    if np.linalg.norm(nxt - b) > 0.5 and inpanel((t.segments[i + 1][0] + t.segments[i + 1][1]) / 2):
                        ax.add_patch(FancyArrowPatch((b[0], b[2]), (nxt[0], nxt[2]), arrowstyle='->', mutation_scale=10, color=SUNC, lw=1.3, ls=':', zorder=8, connectionstyle='arc3,rad=0.25'))
            if t.lit_sensor and inpanel(t.segments[-1][1]):
                e = t.segments[-1][1]; ax.plot(e[0], e[2], marker='*', ms=16, color='#E8B400', mec='#1D1B20', zorder=9)
        ax.autoscale_view(); ax.margins(0.06)
    # route numbers (on first panel containing each room)
    for i, (rid, lab) in enumerate(route):
        R = L.rooms[rid]
        for ax, panel in zip(axes[0], panels):
            if panel[1](R):
                ax.text(R.pos[0] - R.size[0] / 2, R.pos[2] - R.size[2] / 2 - 0.35, f"{lab}", fontproperties=FP, fontsize=9, ha='left', va='top',
                        color='white', zorder=10, bbox=dict(fc='#2F8F83', ec='none', boxstyle='round,pad=0.3'))
                break
    ax0 = axes[0][0]
    sun = L.beams.sun
    ax0.annotate('', xy=(sun_xy[0] + 0.06 * sun[0] / np.hypot(sun[0], sun[2]), sun_xy[1] + 0.06 * sun[2] / np.hypot(sun[0], sun[2])), xytext=sun_xy,
                 xycoords='axes fraction', arrowprops=dict(arrowstyle='-|>', color=SUNC, lw=3))
    ax0.text(sun_xy[0], sun_xy[1] - 0.03, '太阳 (0.5,−1,0.5)\n水平投影', transform=ax0.transAxes, fontproperties=FP, fontsize=8, va='top', color='#8a6d00')
    legend = ('图例：深蓝实线 = 固定门；红实线 = 红框门（CONNECT）；橙虚线 = 折痕板；黑虚线 = 剪口；方框 = 顶/地舱口；'
              '黄方块 = 天窗；黄圈 = 感光板（● 亮）；黄线 = 主解完成时的光路（点线 = 穿门 / 折痕跳转）；★ = 点亮的感光板；绿色编号 = 主解到达顺序')
    fig.suptitle(title, fontproperties=FP, fontsize=15, y=0.995)
    fig.text(0.01, 0.005, legend + ('\n' + '\n'.join(notes) if notes else ''), fontproperties=FP, fontsize=8.5, va='bottom', wrap=True)
    fig.tight_layout(rect=(0, 0.06 + 0.02 * len(notes), 1, 0.97))
    fig.savefig(out, dpi=130)
    print('wrote', out)

if __name__ == '__main__':
    D = str(__import__('pathlib').Path(__file__).resolve().parents[2] / 'Documentation/GDD/c3') + '/'
    I = D + 'img/'
    draw(D + 'Level_C3_F1_SunTumbler.json', I + 'C3_F1_SunTumbler_topdown.png', 'F-1 SUN TUMBLER（日晷翻转）俯视图 · 主解完成时（T 姿态 21 = Z− 再 X−，T_red↔D_red 已连）',
         [('Room_H', '1 出生'), ('Room_IA', '2 双轴引入：Z−'), ('Room_IB', '3 光束引入：X−'), ('Room_D', '4 暗房（中枢）'), ('Room_T', '5 主立方体：Z− X− + CONNECT'), ('Room_X', '6 EXIT')],
         dict(poses={'Room_IA': 19, 'Room_IB': 11, 'Room_T': 21}, edges=[('Socket_T_red', 'Socket_D_red')]),
         [('同层（y = 0）', lambda R: True)],
         notes=['立方体按"主解完成时"的姿态画（IA = 19，IB = 11，T = 21）；初始姿态下 IA_02、T_red 都在东墙正中，T_01 在南墙底部。'], figsize=(14, 10.5))
    draw(D + 'Level_C3_F2_LightCut.json', I + 'C3_F2_LightCut_topdown.png', 'F-2 LIGHT CUT（光剪）俯视图 · 主解完成时（箱子推开，B_f↔G_f 已折，A_w、B_c 已剪）',
         [('Room_H', '1 出生：剪墙'), ('Room_G', '2 日光厅：推箱 + CONNECT'), ('Room_A', '3 A：剪墙'), ('Room_B', '4 B：FOLD + 剪地'), ('Room_B2', '5 跳下'), ('Room_X', '6 EXIT')],
         dict(edges=[('Socket_B_f', 'Socket_G_f')], cuts=[('Socket_H_c', 'Socket_G_c'), ('Socket_A_w', 'Socket_B_w'), ('Socket_B_c', 'Socket_B2_c')], boxes=('aside',)),
         [('上层（y = 0）', lambda R: R.pos[1] >= 0, 1.35), ('下层（y = −4，A、B 正下方）', lambda R: R.pos[1] < 0, 1)],
         notes=['A2（坑）在 A 正下方，B2（感光板 + 出口）在 B 正下方；两间下层房都无法回到上层。'], figsize=(16, 9.5))
    draw(D + 'Level_C3_F3_Origami.json', I + 'C3_F3_Origami_topdown.png', 'F-3 ORIGAMI（折纸 → 连环画）俯视图 · 主解完成时（T 姿态 12，T_f↔R_f 已折，R_r↔Q_r 已连，Q_c 已剪）',
         [('Room_E', '1 瞭望台 y=20'), ('Room_S', '2 侦察房：看 R 的屋顶'), ('Room_T', '3 立方体：3 转'), ('Room_R', '4 R：CONNECT'), ('Room_Q', '5 Q：剪东墙'), ('Room_X', '6 大厅：跳下'), ('Room_Z', '7 EXIT')],
         dict(poses={'Room_T': 12}, edges=[('Socket_T_f', 'Socket_R_f'), ('Socket_R_r', 'Socket_Q_r')], cuts=[('Socket_Q_c', 'Socket_X_c')]),
         [('主视图（K 在 Q 正下方，另见右图）', lambda R: R.rid != 'Room_K', 1.6), ('Q 下方的坑 K（y = 4）', lambda R: R.rid in ('Room_K',), 0.5)],
         notes=['高度：E 地板 y=20（俯瞰其他房顶）；S 地板 y=12（窗看 R 的屋顶）；T 地板 y=8，顶面 16.25；R 地板 y=0（躲在 T 身后，E 看不到）；Q 地板 y=8；X 大厅地板 y=4、高 8 m（Q 的东墙剪口通向 X 西墙离地 4 m 处）；K 在 Q 正下方 y=4。'],
         figsize=(17, 10))
