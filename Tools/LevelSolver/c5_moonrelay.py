"""DRAFT - chapter 5 zone D night task "moon in the mirror" (镜中月), design
Documentation/GDD/c5/zones/Zone_D_Night_MoonRelay_v0.1.md. Not wired into gen_c5_monument / solve.py / the test suite:
it reads the current level JSON, builds the redesigned variant in memory and patches one Ch5Model instance.

The task: at night M_H (hall) throws the moon onto a frosted grate in the H1 moat floor (Grate_H1, above the crypt's
far bank). A slanted light well below the grate passes light only along its own axis (WELL_DIR), so whatever lights the
grate leaves the well's lower mouth in the D2 ceiling as one fixed, steep beam that falls on M_D. M_D reflects that beam
(instead of the moon, which never reaches it) and lays a cold light strip over the light-rule surface S_D through the
0.8 m slit; across it, on the far bank in front of M_D, is the new Star_D trigger, seen through the slit from the near
bank. F_D_N (painted night bridge) and the old Star_D trigger in D3 are removed.

Rules the patch adds (both for the runtime proposal "scheme B" of the design doc):
  well lit(state)  = time Night and M_H catches the moon at its yaw (check_ch5.light_at) and none of the grate's four
                     corners is in a shadow of an H1 caster (the obelisk) on the light plane y = 0
  M_D light(Night) = no light unless the well is lit; then check_ch5-style TryLight of WELL_DIR on M_D (dot >= 0 or
                     L.y > -0.2 = no light)
Day is untouched (M_D keeps the sun).

Run:  /opt/miniconda3/bin/python3 Tools/LevelSolver/c5_moonrelay.py [--quick]
  prints the M_H / M_D windows, then the proofs: (1) zones H+D merged at night, start on the hall's south platform
  just after night fell (three locks latched, M_H at each day window, M_D at the day bridge, stone aside): Star_D
  solvable, dead states 0; (2) --forbid mirror:M_H and mirror:M_D: no Star_D; stone at slit_head / aside_w / back in
  the niche: still solvable, dead 0; (3) day zone D: same solution / state count as the shipped level; (4) without the
  well (today's rule minus F_D_N): no Star_D. Star_H: H data is unchanged; the only H-side change is that M_H's windows
  are split by the grate's state (same links), checked by the 5 degree rule above.
"""
import copy
import json
import math
import os
import sys
import time

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, 'tests'))

import ch5_geometry as G  # noqa: E402
import check_ch5 as C  # noqa: E402
from ch5_model import MirrorWindow  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(HERE))
LEVEL = os.path.join(ROOT, 'Assets', '_Project', 'Data', 'Levels', 'Level_C5_Monument.json')
SIDECAR = os.path.join(HERE, 'levels', 'Level_C5_Monument.solver.json')

# ---------------------------------------------------------------- the design's numbers (world coordinates)
UPPER_MIRROR, LOWER_MIRROR = 'M_H', 'M_D'
LOWER_SURFACE = 'S_D'
GRATE_CENTER = (-6.6, 14.6)          # x / z of the grate in H1's moat floor (y -9); H1 pocket x -10..-4, z 11..16
GRATE_HALF = 0.5                     # 1.0 m grate; lit = all four corners out of the obelisk's shadow
LIGHT_PLANE_Y = 0.0                  # the plane H1's light is judged on (the shadow surfaces' plane)
MD_CENTER = (-4.6, -12.6, 13.5)      # M_D's plate centre (unchanged)
GRATE_Y = -9.0                       # H1 floor top
WELL_DIR = tuple(np.round(np.array([MD_CENTER[0] - GRATE_CENTER[0], MD_CENTER[1] - GRATE_Y, MD_CENTER[2] - GRATE_CENTER[1]])
                          / np.linalg.norm([MD_CENTER[0] - GRATE_CENTER[0], MD_CENTER[1] - GRATE_Y,
                                            MD_CENTER[2] - GRATE_CENTER[1]]), 6))   # (0.469, -0.845, -0.258)
STAR_ID = 'Star_D'
STAR_TRIGGER = {'roomId': 'Room_D2', 'center': {'x': -4.6, 'y': 4.0, 'z': 11.0},     # D2-local bottom centre
                'size': {'x': 1.2, 'y': 2.0, 'z': 1.2}}                               # world x -5.2..-4.0, z 10.4..11.6
OLD_FIGURE = 'F_D_N'
LOCKS = ('Sensor_W4', 'Plate_E5', 'D3_Sensor')


def well_dir():
    return np.array(WELL_DIR, dtype=float)


def level_json():
    with open(LEVEL) as f:
        return json.load(f)


def sidecar():
    with open(SIDECAR) as f:
        return json.load(f)


def variant(raw, merge_hd=True):
    """The redesigned level in memory: F_D_N gone, Star_D on D2's far bank, optionally zones H and D merged into one
    zone 'HD' (first checkpoint cp_h) so one solve covers the hall mirror and the crypt."""
    lv = copy.deepcopy(raw)
    lv['figures'] = [f for f in lv['figures'] if f['id'] != OLD_FIGURE]
    for st in lv['nightStars']:
        if st['id'] == STAR_ID:
            st.pop('sensor', None)
            st.pop('when', None)
            st['trigger'] = copy.deepcopy(STAR_TRIGGER)
    if merge_hd:
        zh = next(z for z in lv['zones'] if z['id'] == 'H')
        zd = next(z for z in lv['zones'] if z['id'] == 'D')
        merged = {'id': 'HD', 'rooms': list(zh['rooms']) + list(zd['rooms']),
                  'checkpoints': list(zh.get('checkpoints') or []) + list(zd.get('checkpoints') or [])}
        lv['zones'] = [z for z in lv['zones'] if z['id'] not in ('H', 'D')] + [merged]
    return lv


# ---------------------------------------------------------------- the rules

def obelisk_casters(raw, room='Room_H1'):
    return [c for c in raw.get('casters') or [] if c.get('roomId') == room]


def grate_lit(raw, yaw_h):
    """Night: M_H catches the moon at yaw_h and the whole grate is out of every H1 caster's shadow on y = 0."""
    mh = next(m for m in raw['mirrors'] if m['id'] == UPPER_MIRROR)
    light = C.light_at(raw, mh, yaw_h, 'Night')
    if light is None:
        return False
    polys = [G.box_shadow(C.v3(c['center']), C.v3(c['size']), light, LIGHT_PLANE_Y) for c in obelisk_casters(raw)]
    gx, gz = GRATE_CENTER
    corners = [np.array([gx + sx * GRATE_HALF, gz + sz * GRATE_HALF]) for sx in (-1, 1) for sz in (-1, 1)]
    return not any(G.inside(p, c) for p in polys for c in corners)


def well_light(raw, yaw_d):
    """The light M_D throws at yaw_d when the well is lit (None = flat / rising / plate's back, as the night rule)."""
    md = next(m for m in raw['mirrors'] if m['id'] == LOWER_MIRROR)
    w = well_dir()
    n = G.mirror_normal(g_tilt(md), yaw_d)
    if float(np.dot(w, n)) >= 0.0:
        return None
    light = G.reflect(w, n)
    return None if light[1] > C.NO_LIGHT_Y else light


def g_tilt(mirror):
    return float(mirror.get('tilt', 25.0))


def relay_segments(raw):
    """[(lo, hi)] of M_H yaw samples (0.25 deg) where the grate is lit."""
    mh = next(m for m in raw['mirrors'] if m['id'] == UPPER_MIRROR)
    out, cur = [], None
    for y in C.yaw_samples(mh):
        if grate_lit(raw, y):
            cur = [y, y] if cur is None else [cur[0], y]
        elif cur:
            out.append(tuple(cur))
            cur = None
    if cur:
        out.append(tuple(cur))
    return out


def install(level, with_well=True):
    """Patch level.ch5 (one instance) with the well. with_well=False = today's night rule (M_D never lit)."""
    m = level.ch5
    raw = level.raw
    if LOWER_MIRROR not in m.mirror_index or UPPER_MIRROR not in m.mirror_index:
        raise ValueError('the scope must hold both M_H and M_D (use variant(merge_hd=True) and zone HD)')
    lower_surfaces = {s['id'] for ss in m.surfaces.values() for s in ss if m._mirror_of(s) == LOWER_MIRROR}

    # 1. M_D's night light is the well's (the window scan then gives "night" links = links with the well lit)
    orig_light_at = m.light_at

    def light_at(surface, yaw, time='Day'):
        if time == 'Night' and surface['id'] in lower_surfaces:
            return well_light(raw, yaw) if with_well else None
        return orig_light_at(surface, yaw, time)
    m.light_at = light_at

    # 2. window caches on disk are keyed by their inputs: add the well so the scan is not mixed with the shipped one
    orig_inputs = m._window_inputs

    def window_inputs(mid):
        d = orig_inputs(mid)
        if mid == LOWER_MIRROR:     # M_H's own windows do not change (the grate split is done below, in memory)
            d['moon_relay'] = dict(dir=list(WELL_DIR), on=with_well, v=1)
        return d
    m._window_inputs = window_inputs
    # Ch5Model.__init__ already scanned every mirror (check_windows) with the shipped rule: drop what depends on M_D
    for key in (LOWER_MIRROR, ('dominated', LOWER_MIRROR)):
        m.mirror_windows_cache.pop(key, None)
    m.shadow_cache.clear()
    m.graph_cache.clear()
    C.check_windows(raw.get('levelId'), LOWER_MIRROR, m.time_windows(LOWER_MIRROR, 'Night'), time='Night')

    # 3. M_H windows split where the grate's state changes (same links; a split part is never "dominated" by a
    #    neighbour whose grate state differs)
    base = m.mirror_windows(UPPER_MIRROR)
    mh = m.mirror_raw[UPPER_MIRROR]
    samples = C.yaw_samples(mh)
    split, flags = [], []
    for w in base:
        ys = [y for y in samples if w.lo - 1e-6 <= y <= w.hi + 1e-6]
        runs, cur = [], None
        for y in ys:
            f = with_well and grate_lit(raw, y)
            if cur is None or cur[2] != f:
                cur = [y, y, f]
                runs.append(cur)
            else:
                cur[1] = y
        for lo, hi, f in runs:
            inside = [y for y in ys if lo - 1e-6 <= y <= hi + 1e-6]
            yaw = inside[len(inside) // 2]
            body = w.body
            if body:
                b0, b1 = max(body[0], lo), min(body[1], hi)
                body = (b0, b1) if b0 <= b1 else None
                if body:
                    yaw = min(inside, key=lambda v: abs(v - (b0 + b1) / 2))
            split.append(MirrorWindow(lo, hi, yaw, w.links, body, w.night))
            flags.append(f)
    m.mirror_windows_cache[UPPER_MIRROR] = split
    m._relay_flags = flags

    orig_dominated = m.dominated_windows

    def dominated_windows(mid):
        if mid != UPPER_MIRROR:
            return orig_dominated(mid)
        key = ('dominated-relay', mid)
        if key not in m.mirror_windows_cache:
            ws, out = split, set()
            for k, w in enumerate(ws):
                if w.hi - w.lo >= C.MIN_WINDOW - 1e-6:
                    continue
                for j in (k - 1, k + 1):
                    if 0 <= j < len(ws) and flags[j] == flags[k] \
                            and all(set(a) <= set(b) for a, b in zip(w.links, ws[j].links)) \
                            and (w.night is None or all(set(a) <= set(b) for a, b in zip(w.night, ws[j].night))):
                        out.add(k)
            m.mirror_windows_cache[key] = frozenset(out)
        return m.mirror_windows_cache[key]
    m.dominated_windows = dominated_windows

    ih = m.mirror_index[UPPER_MIRROR]

    def relay(state):
        return getattr(state, 'time', 'Day') == 'Night' and flags[state.mirrors[ih]]
    m.relay_on = relay

    # 4. the lower surfaces join nothing at night while the well is dark
    orig_links = m.shadow_links

    def shadow_links(state, surface, boxes):
        if surface['id'] in lower_surfaces and getattr(state, 'time', 'Day') == 'Night' and not relay(state):
            return ()
        return orig_links(state, surface, boxes)
    m.shadow_links = shadow_links

    # 5. the in-room graph of the lower mirror's room depends on the well too: one graph cache per well state
    lower_room = m.mirror_raw[LOWER_MIRROR]['roomId']
    orig_graph = m.graph
    caches = {True: {}, False: {}}

    def graph(state, rid):
        if rid != lower_room or getattr(state, 'time', 'Day') != 'Night':
            return orig_graph(state, rid)
        saved = m.graph_cache
        m.graph_cache = caches[relay(state)]
        try:
            return orig_graph(state, rid)
        finally:
            m.graph_cache = saved
    m.graph = graph
    return m


def check_relay_windows(level):
    """The §3 width rule for the split: every grate run of M_H is >= 5 degrees or offers nothing new (dominated)."""
    m = level.ch5
    ws = m.mirror_windows(UPPER_MIRROR)
    bad = []
    for k, w in enumerate(ws):
        if m._relay_flags[k] and w.hi - w.lo < C.MIN_WINDOW - 1e-6 and k not in m.dominated_windows(UPPER_MIRROR):
            # narrow lit run: fine only if a neighbour with the grate lit offers the same links
            ok = any(0 <= j < len(ws) and m._relay_flags[j] and set(ws[j].night[0] if ws[j].night else ())
                     >= set(w.night[0] if w.night else ()) for j in (k - 1, k + 1))
            if not ok:
                bad.append((w.lo, w.hi))
    return bad


# ---------------------------------------------------------------- solver plumbing

def hd_level(raw=None, side=None, with_well=True, goal_stars=(STAR_ID,), exits=()):
    from solve import Level
    scope = dict(zone='HD', goal=None, exits=list(exits), powered=[], unpowered=[], assume_links=[], assume_cuts=[],
                 assume_beams=[], goal_poses=[], goal_light=[], goal_plates=[], time='Night', stars=[],
                 goal_stars=list(goal_stars), night_goal=False, latched=list(LOCKS))
    lv = Level(variant(raw or level_json()), sidecar=side or sidecar(), zone_scope=scope)
    install(lv, with_well=with_well)
    return lv


def night_start(lv, mh_yaw, md_yaw=177.5, stone='aside_e'):
    """Night just fell: on the hall's south platform (cp_h), three locks latched, the mirrors where the day left them."""
    m = lv.ch5
    s0 = lv.initial()
    mirrors = list(s0.mirrors)
    mirrors[m.mirror_index[UPPER_MIRROR]] = m.window_at(UPPER_MIRROR, mh_yaw)
    mirrors[m.mirror_index[LOWER_MIRROR]] = m.window_at(LOWER_MIRROR, md_yaw)
    boxes = list(s0.boxes)
    if stone is not None:
        boxes[lv.box_ids.index('Box_D')] = stone
    st = s0._replace(mirrors=tuple(mirrors), boxes=tuple(boxes), time='Night', latched=frozenset(LOCKS))
    return m.settle(st) if hasattr(m, 'settle') else st


def analyze_from(level, start, **kw):
    from solve import analyze
    saved = level.initial
    level.initial = lambda *_: start
    try:
        return analyze(level, **kw)
    finally:
        level.initial = saved


def report_windows(lv):
    m = lv.ch5
    print('M_H windows (night links | grate lit):')
    for k, w in enumerate(m.mirror_windows(UPPER_MIRROR)):
        night = sorted({p for _, a, b in (w.night[0] if w.night else ()) for p in (a, b)} - {'H1_BridgeS', 'H1_Island', 'H1_PlatformS'})
        print(f'  w{k} [{w.lo:.2f}, {w.hi:.2f}] {w.hi - w.lo:.2f} mid {w.yaw:.2f} night {night or "-"} grate {"LIT" if m._relay_flags[k] else "-"}')
    print('M_D windows (day links | night links with the well lit):')
    for line in m.window_report(LOWER_MIRROR):
        print('  ' + line)


def main(quick=False):
    t0 = time.time()
    raw = level_json()
    print('well direction', WELL_DIR, 'elevation %.1f deg, azimuth %.1f deg' % (
        math.degrees(math.asin(-WELL_DIR[1])), math.degrees(math.atan2(WELL_DIR[0], WELL_DIR[2])) % 360))
    print('grate lit (M_H samples):', relay_segments(raw))
    lv = hd_level(raw)
    report_windows(lv)
    print('narrow lit runs breaking the 5 degree rule:', check_relay_windows(lv) or 'none')
    results = {}
    day_yaws = [-156.75, -101.5, 3.75, 84.75] if not quick else [3.75]
    for y in day_yaws:
        st = night_start(lv, y)
        r = analyze_from(lv, st, max_solutions=3)
        results[('main', y)] = r
        print(f'[HD night, M_H day yaw {y}] solvable={r["solvable"]} steps={r["shortest_length"]} '
              f'states={r["states"]} dead={r["dead_state_count"]} solutions={r["shortest_solution_count"]}')
        for sol in r['solutions'][:2]:
            print('    ' + ' | '.join(sol))
    st = night_start(lv, 3.75)
    for spec in ('mirror:M_H', 'mirror:M_D'):
        r = analyze_from(lv, st, forbid=spec)
        results[('forbid', spec)] = r
        print(f'[HD night --forbid {spec}] solvable={r["solvable"]} states={r["states"]}')
    for stone in (('slit_head', 'aside_w', 'niche') if not quick else ()):
        r = analyze_from(lv, night_start(lv, 3.75, stone=stone))
        results[('stone', stone)] = r
        print(f'[HD night, stone {stone}] solvable={r["solvable"]} steps={r["shortest_length"]} '
              f'states={r["states"]} dead={r["dead_state_count"]}')
    # (4) day zone D: the variant (night-only edits) gives the shipped result; the well is night-only by rule
    from solve import Level, analyze
    for name, lv_raw in (('shipped', raw), ('variant', variant(raw, merge_hd=False))):
        scope = dict(zone='D', goal=None, exits=['Socket_D1_N'], powered=[], unpowered=[], assume_links=[],
                     assume_cuts=[], assume_beams=[], goal_poses=[], goal_light=['D3_Sensor'])
        day = Level(lv_raw, sidecar=sidecar(), zone_scope=scope)
        r = analyze(day, max_solutions=1)
        results[('day', name)] = r
        print(f'[day zone D, {name}] solvable={r["solvable"]} steps={r["shortest_length"]} states={r["states"]} '
              f'dead={r["dead_state_count"]} forbid mirror={analyze(day, forbid="mirror")["solvable"]} '
              f'forbid box={analyze(day, forbid="box")["solvable"]}')
    nowell = hd_level(raw, with_well=False)
    r = analyze_from(nowell, night_start(nowell, 3.75))
    results['no-well'] = r
    print(f'[HD night, no well (today minus F_D_N)] solvable={r["solvable"]} states={r["states"]}')
    print('done in %.0f s' % (time.time() - t0))
    return results


if __name__ == '__main__':
    main(quick='--quick' in sys.argv)
