#!/usr/bin/env python3
"""Generate Documentation/ArtBible/Ch5_Night_Gameplay_Objects.md from Level_C5_Monument.json.

Extracts every chapter-5 NIGHT gameplay object (plus shared/day-only shadow surfaces and
time-switch latch sources) with room-local and WORLD coordinates for the art line.
Deterministic output so the lead can re-run after P3 merges.

Usage (repo root):
  /opt/miniconda3/bin/python3 Tools/LevelSolver/c5_night/dump_art_sheet.py          # write markdown file
  /opt/miniconda3/bin/python3 Tools/LevelSolver/c5_night/dump_art_sheet.py --stdout # print markdown to stdout
  /opt/miniconda3/bin/python3 Tools/LevelSolver/c5_night/dump_art_sheet.py --check  # exit 1 if file differs
"""
import argparse
import json
import math
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent.parent
LEVEL_PATH = ROOT / 'Assets/_Project/Data/Levels/Level_C5_Monument.json'
OUT_PATH = ROOT / 'Documentation/ArtBible/Ch5_Night_Gameplay_Objects.md'

# Runtime constants from Assets/_Project/Scripts/Rooms/LevelLayout.cs & AnamorphGameplayBuilder.cs
SENSOR_DIAMETER = 0.8
PLANK_THICKNESS = 0.25
PLANK_OVERHANG = 0.6

# Substrings matching night-addition fixtures requested by the art sheet contract
FIXTURE_KEYWORDS = ('moon', 'night', 'landingnw', 'ledge', 'star', 'disc')
NIGHT_ONLY_APERTURE_PREFIXES = ('moon', 'night')

ZONE_TITLES = {
    'S': 'S 区（入口庭院 / 阶梯）',
    'H': 'H 区（穹顶大厅）',
    'W': 'W 区（图书馆）',
    'E': 'E 区（金字塔庭院）',
    'D': 'D 区（地下墓室）',
    'N': 'N 区（衣冠冢终章）',
}


def fmt(v, digits=4):
    if abs(v) < 1e-9:
        v = 0.0
    s = f'{v:.{digits}f}'.rstrip('0').rstrip('.')
    return s if s != '-0' else '0'


def fmt_vec(v, digits=4):
    return f'({fmt(v["x"], digits)}, {fmt(v["y"], digits)}, {fmt(v["z"], digits)})'


def fmt_xyz(x, y, z):
    return f'({fmt(x)}, {fmt(y)}, {fmt(z)})'


def fmt_range(lo, hi):
    return f'[{fmt(lo)}, {fmt(hi)}]'


def add_vec(a, b):
    return {'x': a['x'] + b['x'], 'y': a['y'] + b['y'], 'z': a['z'] + b['z']}


def git_info(branch_override=None, commit_override=None):
    def run_git(*args):
        try:
            r = subprocess.run(['git', *args], cwd=ROOT, capture_output=True, text=True, check=True)
            return r.stdout.strip()
        except Exception:
            return ''

    commit = commit_override or run_git('rev-parse', '--short', 'HEAD') or 'unknown'
    if branch_override:
        branch = branch_override
    else:
        head_full = run_git('rev-parse', 'HEAD')
        p3_full = run_git('rev-parse', '--verify', 'c5-night-p3')
        cur_branch = run_git('rev-parse', '--abbrev-ref', 'HEAD')
        if head_full and p3_full and head_full == p3_full:
            branch = 'c5-night-p3'
        elif cur_branch and cur_branch != 'HEAD':
            branch = cur_branch
        else:
            branch = 'c5-night-p3'
    return branch, commit


def is_rotatable(room):
    rot = room.get('rotation') or {}
    return bool(rot.get('allowedAxes'))


def is_scalable(room):
    sc = room.get('scale') or {}
    return bool(sc.get('levels'))


def room_tag(room):
    tags = []
    if is_rotatable(room):
        rot = room['rotation']
        axes = '/'.join(rot.get('allowedAxes', []))
        q = rot.get('initialQuarterTurns', 0)
        tags.append(f'可旋转轴 {axes}，初始 pose {q}（下表局部/世界按 pose 0）')
    if is_scalable(room):
        sc = room['scale']
        tags.append(f'可缩放（当前按初始倍率 {sc.get("initial", "One")}）')
    return '；'.join(tags) if tags else '固定房'


def aperture_local_center(room, ap):
    """Exact mirror of GreyboxRoomSolver.ApertureCenter (room-local, pose 0)."""
    s = room['size']
    t = room.get('wallThickness', 0.25)
    wall = ap['wall']
    off = ap.get('offset', 0.0)
    off_z = ap.get('offsetZ', 0.0)
    elev = ap.get('elevation', 0.0)
    if wall == 'North':
        return {'x': off, 'y': elev, 'z': s['z'] * 0.5 + t * 0.5}
    if wall == 'South':
        return {'x': off, 'y': elev, 'z': -s['z'] * 0.5 - t * 0.5}
    if wall == 'East':
        return {'x': s['x'] * 0.5 + t * 0.5, 'y': elev, 'z': off}
    if wall == 'West':
        return {'x': -s['x'] * 0.5 - t * 0.5, 'y': elev, 'z': off}
    if wall == 'Ceiling':
        return {'x': off, 'y': s['y'] + t * 0.5, 'z': off_z}
    if wall == 'Floor':
        return {'x': off, 'y': -t * 0.5, 'z': off_z}
    raise ValueError(f'Unknown aperture wall: {wall}')


def door_world_rect(room, door):
    """Door opening box in world space (pose 0)."""
    p = room['position']
    s = room['size']
    w = door.get('width', 2.2)
    h = door.get('height', 2.2)
    wall = door['wall']
    off = door.get('offset', 0.0)
    off_z = door.get('offsetZ', 0.0)
    elev = door.get('elevation', 0.0)
    if wall in ('North', 'South'):
        z = p['z'] + (s['z'] * 0.5 if wall == 'North' else -s['z'] * 0.5)
        x0, x1 = p['x'] + off - w * 0.5, p['x'] + off + w * 0.5
        y0, y1 = p['y'] + elev, p['y'] + elev + h
        return f'x {fmt_range(x0, x1)}, y {fmt_range(y0, y1)}, z = {fmt(z)} ({wall})'
    if wall in ('East', 'West'):
        x = p['x'] + (s['x'] * 0.5 if wall == 'East' else -s['x'] * 0.5)
        z0, z1 = p['z'] + off - w * 0.5, p['z'] + off + w * 0.5
        y0, y1 = p['y'] + elev, p['y'] + elev + h
        return f'x = {fmt(x)}, y {fmt_range(y0, y1)}, z {fmt_range(z0, z1)} ({wall})'
    y = p['y'] + (s['y'] if wall == 'Ceiling' else 0.0)
    x0, x1 = p['x'] + off - w * 0.5, p['x'] + off + w * 0.5
    z0, z1 = p['z'] + off_z - h * 0.5, p['z'] + off_z + h * 0.5
    return f'x {fmt_range(x0, x1)}, y = {fmt(y)}, z {fmt_range(z0, z1)} ({wall})'


def bridge_rect_desc(fig):
    """Describe authored bridge span and Unity plank bounds (world coords)."""
    fr, to = fig['from'], fig['to']
    w = fig.get('width', 1.6)
    dx, dy, dz = to['x'] - fr['x'], to['y'] - fr['y'], to['z'] - fr['z']
    horiz = math.hypot(dx, dz)
    length = math.sqrt(dx * dx + dy * dy + dz * dz)
    if abs(dx) < 1e-6 and horiz > 1e-6:
        # Axis-aligned along Z
        x0, x1 = fr['x'] - w * 0.5, fr['x'] + w * 0.5
        z0, z1 = min(fr['z'], to['z']), max(fr['z'], to['z'])
        y0, y1 = min(fr['y'], to['y']), max(fr['y'], to['y'])
        y_str = f'y = {fmt(y0)}' if abs(dy) < 1e-6 else f'y {fmt_range(y0, y1)}'
        span = f'x {fmt_range(x0, x1)}, {y_str}, z {fmt_range(z0, z1)}'
        if abs(dy) < 1e-6:
            plank = (
                f'Unity 桥板含悬伸（±{fmt(PLANK_OVERHANG / 2)} m）：'
                f'x {fmt_range(x0, x1)}, y {fmt_range(y0 - PLANK_THICKNESS, y0)}, '
                f'z {fmt_range(z0 - PLANK_OVERHANG / 2, z1 + PLANK_OVERHANG / 2)}'
            )
        else:
            plank = f'Unity 桥板宽 {fmt(w)}、长 {fmt(length + PLANK_OVERHANG)}、厚 {fmt(PLANK_THICKNESS)}'
        return f'{span}（{plank}）'
    if abs(dz) < 1e-6 and horiz > 1e-6:
        z0, z1 = fr['z'] - w * 0.5, fr['z'] + w * 0.5
        x0, x1 = min(fr['x'], to['x']), max(fr['x'], to['x'])
        y0, y1 = min(fr['y'], to['y']), max(fr['y'], to['y'])
        y_str = f'y = {fmt(y0)}' if abs(dy) < 1e-6 else f'y {fmt_range(y0, y1)}'
        return f'x {fmt_range(x0, x1)}, {y_str}, z {fmt_range(z0, z1)}（宽 {fmt(w)}，长 {fmt(length)}，Unity 悬伸 +{fmt(PLANK_OVERHANG)}）'
    return f'{fmt_vec(fr)} → {fmt_vec(to)}，宽 {fmt(w)}（斜向长 {fmt(length)}，Unity 悬伸 +{fmt(PLANK_OVERHANG)}）'


def infer_figure_room(fig, rooms, socket_room):
    if fig.get('roomId'):
        return fig['roomId']
    if fig.get('socket') and fig['socket'] in socket_room:
        return socket_room[fig['socket']]
    if fig.get('from') and fig.get('to'):
        mid = {k: 0.5 * (fig['from'][k] + fig['to'][k]) for k in ('x', 'y', 'z')}
        for r in rooms:
            p, s = r['position'], r['size']
            if (p['x'] - s['x'] * 0.5 - 1e-4 <= mid['x'] <= p['x'] + s['x'] * 0.5 + 1e-4
                    and p['y'] - 1e-4 <= mid['y'] <= p['y'] + s['y'] + 1e-4
                    and p['z'] - s['z'] * 0.5 - 1e-4 <= mid['z'] <= p['z'] + s['z'] * 0.5 + 1e-4):
                return r['roomId']
    return '—'


def fixture_world_box(room, fx):
    """Return (local_desc, world_desc) for Block / Sensor / Tray fixtures at pose 0 / scale 1."""
    p = room['position']
    c = fx['center']
    wc = add_vec(p, c)
    ftype = fx['type']
    rot_note = '（pose 0）' if is_rotatable(room) else ''
    scale_note = '（×1）' if is_scalable(room) else ''
    suffix = rot_note or scale_note
    if ftype == 'Block':
        s = fx['size']
        lo_l = (c['x'] - s['x'] * 0.5, c['y'] - s['y'] * 0.5, c['z'] - s['z'] * 0.5)
        hi_l = (c['x'] + s['x'] * 0.5, c['y'] + s['y'] * 0.5, c['z'] + s['z'] * 0.5)
        lo_w = (wc['x'] - s['x'] * 0.5, wc['y'] - s['y'] * 0.5, wc['z'] - s['z'] * 0.5)
        hi_w = (wc['x'] + s['x'] * 0.5, wc['y'] + s['y'] * 0.5, wc['z'] + s['z'] * 0.5)
        local_desc = f'center {fmt_vec(c)}, size {fmt_vec(s)}{suffix}'
        world_desc = (f'center {fmt_vec(wc)}；x {fmt_range(lo_w[0], hi_w[0])}, '
                      f'y {fmt_range(lo_w[1], hi_w[1])}, z {fmt_range(lo_w[2], hi_w[2])}{suffix}')
        return local_desc, world_desc
    if ftype == 'Sensor':
        face = fx.get('face', '?')
        local_desc = f'{face} 面，center {fmt_vec(c)}（直径 {fmt(SENSOR_DIAMETER)} m）{suffix}'
        world_desc = f'center {fmt_vec(wc)}（直径 {fmt(SENSOR_DIAMETER)} m）{suffix}'
        return local_desc, world_desc
    if ftype == 'Tray':
        face = fx.get('face', '?')
        inner = fx.get('inner', 1.6)
        rim = fx.get('rim', 0.1)
        depth = fx.get('depth', 0.02)
        hi = inner * 0.5
        local_desc = f'{face} 面，center {fmt_vec(c)}（内框 {fmt(inner)}×{fmt(inner)}，框宽 {fmt(rim)}，深 {fmt(depth)}）{suffix}'
        if face in ('Floor', 'Ceiling'):
            world_desc = (f'center {fmt_vec(wc)}；压板 x {fmt_range(wc["x"] - hi, wc["x"] + hi)}, '
                          f'y = {fmt(wc["y"])}, z {fmt_range(wc["z"] - hi, wc["z"] + hi)}{suffix}')
        else:
            world_desc = f'center {fmt_vec(wc)}（内框 {fmt(inner)}×{fmt(inner)}）{suffix}'
        return local_desc, world_desc
    return f'center {fmt_vec(c)}{suffix}', f'center {fmt_vec(wc)}{suffix}'


def box_world_desc(room, box):
    """Trigger / goal box (center = bottom centre, size = full extents)."""
    p = room['position']
    c = box['center']
    s = box['size']
    wc = add_vec(p, c)
    x0, x1 = wc['x'] - s['x'] * 0.5, wc['x'] + s['x'] * 0.5
    y0, y1 = wc['y'], wc['y'] + s['y']
    z0, z1 = wc['z'] - s['z'] * 0.5, wc['z'] + s['z'] * 0.5
    local_str = f'底心 {fmt_vec(c)}, size {fmt_vec(s)}'
    world_str = (f'底心 {fmt_vec(wc)}；x {fmt_range(x0, x1)}, y {fmt_range(y0, y1)}, z {fmt_range(z0, z1)}')
    return local_str, world_str


def matches_fixture_keyword(item_id):
    norm = item_id.lower().replace(' ', '').replace('_', '')
    return any(k in norm for k in FIXTURE_KEYWORDS)


def shadow_local_desc(surf, room):
    p = room['position']
    a = surf['area']
    ly = surf['y'] - p['y']
    lx0, lx1 = a['xMin'] - p['x'], a['xMax'] - p['x']
    lz0, lz1 = a['zMin'] - p['z'], a['zMax'] - p['z']
    return f'y = {fmt(ly)}, x {fmt_range(lx0, lx1)}, z {fmt_range(lz0, lz1)}'


def shadow_world_desc(surf):
    a = surf['area']
    return f'y = {fmt(surf["y"])}, x {fmt_range(a["xMin"], a["xMax"])}, z {fmt_range(a["zMin"], a["zMax"])}'


def generate_markdown(data, branch, commit):
    rooms = data.get('rooms', [])
    room_by_id = {r['roomId']: r for r in rooms}
    socket_room = {}
    door_by_id = {}
    for r in rooms:
        for d in r.get('doors', []):
            socket_room[d['socketId']] = r['roomId']
            door_by_id[d['socketId']] = (r, d)

    zones = data.get('zones', [])
    zone_of_room = {rid: z['id'] for z in zones for rid in z['rooms']}

    sun = data.get('sun') or {}
    sun_day = sun.get('direction')
    sun_night = (sun.get('night') or {}).get('direction')
    ts = data.get('timeSwitch') or {}
    latches = ((ts.get('requires') or {}).get('latched')) or []
    latch_set = set(latches)
    night_goal = data.get('nightGoal')
    night_stars = data.get('nightStars') or []
    figures = data.get('figures') or []
    shadow_surfaces = data.get('shadowSurfaces') or []

    # Index night figures by zone
    night_figures_by_zone = {z['id']: [] for z in zones}
    for fig in figures:
        if fig.get('time') == 'night':
            rid = infer_figure_room(fig, rooms, socket_room)
            zid = zone_of_room.get(rid, '?')
            night_figures_by_zone.setdefault(zid, []).append((fig, rid))

    # Index shadow surfaces by zone
    shadows_by_zone = {z['id']: [] for z in zones}
    for surf in shadow_surfaces:
        zid = zone_of_room.get(surf['roomId'], '?')
        shadows_by_zone.setdefault(zid, []).append(surf)

    # Index stars by zone
    stars_by_zone = {z['id']: [] for z in zones}
    sensor_to_star = {}
    for st in night_stars:
        stars_by_zone.setdefault(st['zone'], []).append(st)
        if st.get('sensor'):
            sensor_to_star[st['sensor']] = st

    # Index relevant fixtures & apertures by zone
    # Includes: star sensors, latch sources, keyword matches (Moon/Night/Landing NW/Ledge/Star/Disc), all apertures
    fixtures_by_zone = {z['id']: [] for z in zones}
    apertures_by_zone = {z['id']: [] for z in zones}
    for r in rooms:
        rid = r['roomId']
        zid = zone_of_room.get(rid, '?')
        for fx in r.get('fixtures', []):
            fid = fx.get('id', '')
            plate = fx.get('plate') or {}
            pid = plate.get('id', '')
            is_star_sensor = fid in sensor_to_star
            is_latch = (fid in latch_set) or (pid in latch_set) or bool(fx.get('latch')) or bool(plate.get('latch'))
            is_kw = matches_fixture_keyword(fid) or (pid and matches_fixture_keyword(pid))
            if not (is_star_sensor or is_latch or is_kw):
                continue
            if is_star_sensor and is_latch:
                cat = '夜星传感器 + 锁存源'
            elif is_star_sensor:
                cat = '夜星传感器（夜线新增）'
            elif is_latch:
                cat = '昼锁存源（`latch: true`）'
            elif fid in ('E2_Ledge', 'N4_Ledge'):
                cat = '昼已有挑台（名称含 Ledge）'
            else:
                cat = '夜线新增固定物'
            fixtures_by_zone.setdefault(zid, []).append((r, fx, cat))
        for ap in r.get('apertures', []):
            aid = ap.get('id', '')
            is_night_ap = aid.lower().startswith(NIGHT_ONLY_APERTURE_PREFIXES) or bool(ap.get('occlusion'))
            cat = '夜线新增月光孔' if is_night_ap else '昼已有天窗/孔（夜线复用）'
            apertures_by_zone.setdefault(zid, []).append((r, ap, cat))

    lines = []
    lines.append('# 第 5 章「致牛顿」夜线玩法对象参考表（美术线用）')
    lines.append('')
    lines.append(
        f'> 由 `Tools/LevelSolver/c5_night/dump_art_sheet.py` 从 `{branch}`（commit `{commit}`）的 '
        f'`Assets/_Project/Data/Levels/Level_C5_Monument.json` 自动生成。'
        '在 P3 各区几何合并完成前，本表中的数值与对象清单可能继续调整。'
    )
    lines.append('')
    lines.append('## 坐标与规则约定')
    lines.append('')
    lines.append('- **世界坐标换算**：房间 `position` 为**地板顶面中心**（Room 局部 `(0, 0, 0)`）；非旋转/初始倍率房间满足 `world = room.position + local`。房间尺寸 `size = (x 宽, y 高, z 深)`，North=+Z、South=-Z、East=+X、West=-X、Up=+Y。')
    lines.append('- **可旋转房间**（仅 `Room_W3`：`allowedAxes: ["X"]`，`initialQuarterTurns: 0`）：表中给出 **pose 0 局部坐标** 与对应的 **pose 0 世界坐标**，并明确标注。')
    lines.append('- **JSON 内自带世界坐标的字段**：`figures`（`eye`、`lookAt`、`from`、`to`）与 `shadowSurfaces`（`y`、`area`）在关卡 JSON 中本身即为世界坐标。')
    lines.append('- **契约与设计参考**：`Documentation/Architecture/Ch5_Night_Amendment.md` §7；`Documentation/GDD/c5/Level_C5_Night_v0.1.md` §3、§6。')
    lines.append('')

    # ---- Global section
    lines.append('## 全局（Global）')
    lines.append('')
    lines.append('### 光源、时间切换与夜结局')
    lines.append('')
    lines.append('| 项 | JSON 字段 | 值 / 位置（世界坐标） | 美术说明 |')
    lines.append('|---|---|---|---|')
    if sun_day:
        lines.append(f'| 白天太阳方向 | `sun.direction` | `{fmt_vec(sun_day, 10)}` | 昼光源（未归一化；运行时归一化） |')
    if sun_night:
        lines.append(
            f'| 夜间月亮方向 | `sun.night.direction` | `{fmt_vec(sun_night, 10)}` | '
            '单位向量；南偏东约 30°、仰角约 24°，光向北偏西下行；H1 等房间夜版烘焙与月光柱对齐此方向 |'
        )
    if ts:
        sw_room = ts.get('roomId', '—')
        ndoors = ts.get('nightDoors') or []
        door_desc_parts = []
        for sid in ndoors:
            if sid in door_by_id:
                r, d = door_by_id[sid]
                door_desc_parts.append(f'`{sid}`（`{r["roomId"]}` {door_world_rect(r, d)}）')
            else:
                door_desc_parts.append(f'`{sid}`')
        latch_desc = '、'.join(f'`{s}`' for s in latches) if latches else '无'
        lines.append(
            f'| 时间切换房 / 入夜门 | `timeSwitch` | 房间 `{sw_room}`；入夜门 {", ".join(door_desc_parts)} | '
            '仅穿门落地在 `Room_H1` 时切换：从 `nightDoors` 进入且满足锁存条件 → 夜；从 H1 其他门进入 → 昼 |'
        )
        lines.append(
            f'| 入夜前置锁存 | `timeSwitch.requires.latched` | {latch_desc} | '
            '规则 C：三道锁源头全部锁存（`latch: true`）后，经 `Socket_H1_D` 回 H1 才入夜；此前一律为昼 |'
        )
    if night_goal:
        gr = room_by_id.get(night_goal['roomId'])
        if gr:
            loc_s, wld_s = box_world_desc(gr, night_goal)
            ng_desc = f'`{night_goal["roomId"]}` 局部 {loc_s} / 世界 {wld_s}'
        else:
            ng_desc = f'`{night_goal.get("roomId", "?")}`'
        lines.append(f'| 夜结局终点 | `nightGoal` | {ng_desc} | 仅夜里生效；踩入触发星盘与夜结局镜头 |')
    else:
        lines.append('| 夜结局终点 | `nightGoal` | **待定（P3 进行中，当前 JSON 未写入）** | 预计位于 N5 球心下方星盘台（`Level_C5_Night_v0.1.md` §3.6） |')

    night_hints = [h for h in (data.get('hints') or []) if h.get('on') == 'NightFall' or h.get('show') == 'Night']
    if night_hints:
        hint_str = '；'.join(f'`on={h.get("on")}` → `show={h.get("show")}`' for h in night_hints)
        lines.append(f'| 首次入夜提示 | `hints` | {hint_str} | 首次切换至夜时弹出 `UiText` 提示 |')
    lines.append('')

    # ---- Cross-zone summary of shadow surfaces (day / night / both)
    lines.append('### 影子面与光规则面总览（`shadowSurfaces`）')
    lines.append('')
    lines.append(
        '> 规则（契约 §2.3、§4.2）：`time = "day"` 仅昼存在，夜里完全消失（无碰撞、不渲染）；'
        '`time = "night"` 仅夜存在；`time = "both"`（缺省）昼夜均有，但夜里当对应镜子接不到月光时，**整片转为雾面**（无碰撞、淡冷雾、不画网格）。'
        '当前 JSON 共 6 片，均为缺省 `both`（尚无 `day` 专用面或 `night` 专用面）。'
    )
    lines.append('')
    lines.append('| ID | 所属区 | 房间 | `time` | 规则 | 镜子 | 世界坐标（`y` 与 `area`） | 房间局部（相对地板中心） | 夜间说明 |')
    lines.append('|---|---|---|---|---|---|---|---|---|')
    for surf in shadow_surfaces:
        rid = surf['roomId']
        zid = zone_of_room.get(rid, '?')
        t_val = surf.get('time', 'both（缺省）')
        r_obj = room_by_id[rid]
        loc_s = shadow_local_desc(surf, r_obj)
        wld_s = shadow_world_desc(surf)
        if t_val == 'day':
            note = '仅白天存在，夜里消失'
        elif surf['id'] == 'S_D':
            note = '`M_D` 在 `[130°, 230°]` 全角背光/平光，夜里恒为全雾面'
        elif t_val == 'night':
            note = '夜间专用；有月光按规则切面，无光为雾'
        else:
            note = '有月光时按规则切面；无光整片为雾'
        lines.append(
            f'| `{surf["id"]}` | {zid} | `{rid}` | `{t_val}` | {surf["rule"]} | `{surf["mirror"]}` | '
            f'{wld_s} | {loc_s} | {note} |'
        )
    lines.append('')

    # ---- Per-zone sections
    for z in zones:
        zid = z['id']
        title = ZONE_TITLES.get(zid, f'{zid} 区')
        z_rooms = ', '.join(f'`{r}`' for r in z['rooms'])
        z_figs = night_figures_by_zone.get(zid, [])
        z_stars = stars_by_zone.get(zid, [])
        z_surfs = shadows_by_zone.get(zid, [])
        z_fxs = fixtures_by_zone.get(zid, [])
        z_aps = apertures_by_zone.get(zid, [])
        has_night_goal_here = bool(night_goal and zone_of_room.get(night_goal.get('roomId')) == zid)
        has_night_content = bool(
            z_figs
            or z_stars
            or has_night_goal_here
            or any(s.get('time') in ('night', 'day') for s in z_surfs)
            or any('夜线新增' in cat or '夜星' in cat for _, _, cat in z_fxs)
            or any('夜线新增' in cat for _, _, cat in z_aps)
        )

        lines.append(f'## {title}')
        lines.append('')
        status_str = '已实现（已写入 JSON）' if has_night_content else '**待定（P3 进行中）**'
        lines.append(f'- **夜线数据状态**：{status_str}')
        lines.append(f'- **包含房间**：{z_rooms}')
        for rname in z['rooms']:
            r = room_by_id[rname]
            lines.append(f'  - `{rname}`：position `{fmt_vec(r["position"])}`，size `{fmt_vec(r["size"])}`，{room_tag(r)}')
        lines.append('')

        if not has_night_content:
            lines.append('> 本区夜线专属几何与机关：**待定（P3 进行中）**（仍在对应分区分支制作，合入后重跑脚本自动填入）。')
            lines.append('')

        # Night figures in this zone
        if z_figs:
            lines.append('### 夜间对齐图形（`figures` 中 `"time": "night"`）')
            lines.append('')
            lines.append('| ID | 形状 | 房间 | `eye`（世界） | `lookAt`（世界） | 桥板 / 门洞矩形（世界） | `requires` | 备注 |')
            lines.append('|---|---|---|---|---|---|---|---|')
            for fig, rid in z_figs:
                req = (fig.get('requires') or {}).get('nightStars')
                req_s = ', '.join(f'`{x}`' for x in req) if req else '无'
                if fig['shape'] == 'Bridge':
                    rect_s = bridge_rect_desc(fig)
                elif fig['shape'] == 'Door':
                    sid = fig.get('socket', '')
                    if sid in door_by_id:
                        dr, dd = door_by_id[sid]
                        rect_s = f'`{sid}`: {door_world_rect(dr, dd)}'
                    else:
                        rect_s = f'`{sid}`'
                else:
                    rect_s = '—'
                notes = []
                if fig.get('pit'):
                    notes.append(f'pit `{fig["pit"]}`')
                if fig.get('timed'):
                    notes.append('timed')
                if fig.get('pose'):
                    notes.append(f'pose {fig["pose"]}')
                note_s = '，'.join(notes) if notes else '—'
                lines.append(
                    f'| `{fig["id"]}` | {fig["shape"]} | `{rid}` | `{fmt_vec(fig["eye"])}` | '
                    f'`{fmt_vec(fig["lookAt"])}` | {rect_s} | {req_s} | {note_s} |'
                )
            lines.append('')

        # Night stars in this zone
        if z_stars:
            lines.append('### 夜星（`nightStars`）')
            lines.append('')
            lines.append('| ID | 判定方式 | 房间 / 机关 | 局部坐标 | 世界坐标 / 世界触发盒 |')
            lines.append('|---|---|---|---|---|')
            for st in z_stars:
                if st.get('trigger'):
                    tr = st['trigger']
                    tr_room = room_by_id[tr['roomId']]
                    loc_s, wld_s = box_world_desc(tr_room, tr)
                    lines.append(
                        f'| `{st["id"]}` | 触发区（`trigger`） | `{tr["roomId"]}` | {loc_s} | {wld_s} |'
                    )
                else:
                    sid = st['sensor']
                    when = st['when']
                    found = None
                    for r in rooms:
                        for fx in r.get('fixtures', []):
                            if fx.get('id') == sid:
                                found = (r, fx)
                                break
                        if found:
                            break
                    if found:
                        sr, sfx = found
                        loc_s, wld_s = fixture_world_box(sr, sfx)
                        lines.append(
                            f'| `{st["id"]}` | 感光板边沿（`sensor={sid}`, `when={when}`） | `{sr["roomId"]}` | {loc_s} | {wld_s} |'
                        )
                    else:
                        lines.append(
                            f'| `{st["id"]}` | 感光板边沿（`sensor={sid}`, `when={when}`） | 未找到 | — | — |'
                        )
            lines.append('')

        # Zone shadow surfaces (if any, including day/both/night)
        if z_surfs:
            lines.append('### 影子面 / 光规则面（本区）')
            lines.append('')
            lines.append('| ID | 房间 | `time` | 规则 | 镜子 | 世界坐标（`y` 与 `area`） | 局部坐标 | 说明 |')
            lines.append('|---|---|---|---|---|---|---|---|')
            for surf in z_surfs:
                rid = surf['roomId']
                t_val = surf.get('time', 'both（缺省）')
                loc_s = shadow_local_desc(surf, room_by_id[rid])
                wld_s = shadow_world_desc(surf)
                note = '夜里恒为全雾面（`M_D` 无月光）' if surf['id'] == 'S_D' else ('仅白天，夜里消失' if t_val == 'day' else '无月光时整片为雾')
                lines.append(
                    f'| `{surf["id"]}` | `{rid}` | `{t_val}` | {surf["rule"]} | `{surf["mirror"]}` | {wld_s} | {loc_s} | {note} |'
                )
            lines.append('')

        # Fixtures & apertures in this zone
        if z_fxs or z_aps:
            lines.append('### 固定物（夜线新增 / 锁存源 / 关键词匹配）与孔洞（`apertures`）')
            lines.append('')
            lines.append('| ID | 类型 / 类别 | 房间 | 局部坐标（含姿态说明） | 世界坐标 | 补充属性 |')
            lines.append('|---|---|---|---|---|---|')
            for r, fx, cat in z_fxs:
                loc_s, wld_s = fixture_world_box(r, fx)
                extras = []
                if fx.get('powers'):
                    extras.append('powers: ' + ', '.join(f'`{x}`' for x in fx['powers']))
                if fx.get('latch'):
                    extras.append('`latch: true`')
                plate = fx.get('plate') or {}
                if plate:
                    extras.append(f'plate `{plate.get("id")}`')
                    if plate.get('powers'):
                        extras.append('powers: ' + ', '.join(f'`{x}`' for x in plate['powers']))
                    if plate.get('latch'):
                        extras.append('`latch: true`')
                if fx['id'] in sensor_to_star:
                    st = sensor_to_star[fx['id']]
                    extras.append(f'点亮 `{st["id"]}`（`when: {st["when"]}`）')
                ext_s = '；'.join(extras) if extras else '—'
                id_col = f'`{fx["id"]}` / `{plate["id"]}`' if plate.get('id') else f'`{fx["id"]}`'
                lines.append(f'| {id_col} | {fx["type"]} / {cat} | `{r["roomId"]}` | {loc_s} | {wld_s} | {ext_s} |')
            for r, ap, cat in z_aps:
                lc = aperture_local_center(r, ap)
                wc = add_vec(r['position'], lc)
                rot_note = '（pose 0）' if is_rotatable(r) else ''
                wall = ap['wall']
                sz = ap.get('size', 1.0)
                if wall in ('Ceiling', 'Floor'):
                    param = f'{wall} 墙/板中心，offset={fmt(ap.get("offset", 0))}, offsetZ={fmt(ap.get("offsetZ", 0))}, size={fmt(sz)}'
                else:
                    param = f'{wall} 墙中心，offset={fmt(ap.get("offset", 0))}, elevation={fmt(ap.get("elevation", 0))}, size={fmt(sz)}'
                extras = []
                if ap.get('occlusion'):
                    extras.append('`occlusion: true`（按孔做遮挡查询，含缩放房实时包围盒）')
                if ap['id'] == 'Sky_W3':
                    extras.append('pose 4（翻转 180°）时进月光照射 `Moon_W3`')
                elif ap['id'] == 'Sky_D3':
                    extras.append('夜里斜月光漏入 D3 北墙约 y=2.5 m 处（`Star_D` 位置标记）')
                elif ap['id'] == 'Moon_E1':
                    extras.append('夜里月光穿孔照 `Sensor_E1_Moon`；E4 放大至 ×2 时遮挡变暗触发 `Star_E`')
                ext_s = '；'.join(extras) if extras else '—'
                lines.append(
                    f'| `{ap["id"]}` | Aperture / {cat} | `{r["roomId"]}` | '
                    f'{param}；center `{fmt_vec(lc)}`{rot_note} | center `{fmt_vec(wc)}`{rot_note} | {ext_s} |'
                )
            lines.append('')

        if zid == 'H' and ts.get('roomId') == 'Room_H1':
            lines.append('### H1 昼夜切换门（`timeSwitch`）')
            lines.append('')
            lines.append(
                '- 入夜门：`Socket_H1_D`（South 墙 `offset = 11, elevation = 9`，世界门洞 '
                f'{door_world_rect(*door_by_id["Socket_H1_D"])}），需先锁存 `Sensor_W4`、`Plate_E5`、`D3_Sensor`。'
            )
            lines.append('- 切回白天：`Socket_H1_S` / `Socket_H1_W` / `Socket_H1_E` / `Socket_H1_N` 任意一扇进 H1 即切回 Day。')
            lines.append('')

    return '\n'.join(lines).rstrip() + '\n'


def main():
    parser = argparse.ArgumentParser(description='Dump Ch5 night art reference sheet from Level_C5_Monument.json.')
    parser.add_argument('--level', type=Path, default=LEVEL_PATH)
    parser.add_argument('--out', type=Path, default=OUT_PATH)
    parser.add_argument('--stdout', action='store_true', help='Print markdown to stdout instead of writing file')
    parser.add_argument('--check', action='store_true', help='Exit 1 if output file differs from generated markdown')
    parser.add_argument('--branch', default=None, help='Override branch label in header')
    parser.add_argument('--commit', default=None, help='Override commit hash in header')
    args = parser.parse_args()

    data = json.loads(args.level.read_text(encoding='utf-8'))
    branch, commit = git_info(args.branch, args.commit)
    md = generate_markdown(data, branch, commit)

    if args.stdout:
        sys.stdout.write(md)
        return 0
    if args.check:
        same = args.out.exists() and args.out.read_text(encoding='utf-8') == md
        print('OK' if same else f'DIFF {args.out}')
        return 0 if same else 1
    args.out.parent.mkdir(parents=True, exist_ok=True)
    args.out.write_text(md, encoding='utf-8')
    print(f'wrote {args.out.relative_to(ROOT)} ({len(md.splitlines())} lines)')
    return 0


if __name__ == '__main__':
    sys.exit(main())
