"""Chapter 5 night, zone D "only night light" (Level_C5_Night_v0.1.md §3.5, Ch5_Night_Amendment.md §5.4).

Night solution (--zone D --time night --zone-goal-star Star_D, from cp_d; start latched = the three locks (rule C,
4efb2ab), the stone pushed aside east (D done by day)):
    reveal F_D_N                  (on the near bank at the eye, where the day strip lands: the night pieces on the
                                   piers / chasm walls assemble into the 0.8 m bridge through the slit)
    traverse D2_N->D3_S           (over the bridge, through the slit, across the far bank into D3)
    star Star_D                   (stand under the moon patch Sky_D3 throws on D3's north wall)
With --zone-exit Socket_D1_N the way back is the same bridge (no mirror, no stone): ... traverse D3_S->D2_N,
traverse D2_S->D1_C, traverse D1_N->H1_D.

Proved here: the solve above (also from the D1_N arrival and from every stone spot, with dead states 0); forbidding
F_D_N leaves no Star_D; the mirror catches no moonlight at any yaw (S_D all fog) so it cannot help; the stone on the
slit head blocks the slit mouth yet can be pushed north out of it and then aside (rule B holds for every spot); the
third lock source D3_Sensor is dark at night and only its latch keeps Socket_N3_N powered; the day solve, the day
--forbid results and the day graph are unchanged by the night content; an approximation of Unity's accidental
alignment check (AnamorphAlignmentCheck) for F_D_N finds no spot.
"""
import copy
import json
import os
import sys
import unittest

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
SOLVER = os.path.dirname(HERE)
sys.path.insert(0, SOLVER)
sys.path.insert(0, HERE)

from solve import Level, analyze  # noqa: E402
import check_ch5 as C  # noqa: E402
from c5_night import zone_d as night_d  # noqa: E402
import test_c5_zone_d as day_d  # noqa: E402

BRIDGE, STAR, MIRROR = 'F_D_N', 'Star_D', 'M_D'
LOCKS = frozenset({'Sensor_W4', 'Plate_E5', 'D3_Sensor'})   # rule C: night only after all three locks latched
NIGHT_SOLUTION = ['reveal F_D_N', 'traverse D2_N->D3_S', 'star Star_D']

_CACHE = {}


def night_level(exits=(), side=None):
    key = tuple(exits), json.dumps(side, sort_keys=True) if side else None
    if key not in _CACHE:
        scope = dict(zone='D', goal=None, exits=list(exits), powered=[], unpowered=[], assume_links=[],
                     assume_cuts=[], assume_beams=[], goal_poses=[], goal_light=[], time='Night',
                     goal_stars=[STAR])
        lv = Level(day_d.level_json(), sidecar=side or day_d.sidecar(), zone_scope=scope)
        base = lv.initial()
        boxes = list(base.boxes)
        boxes[lv.box_ids.index('Box_D')] = 'aside_e'
        start = base._replace(latched=LOCKS, boxes=tuple(boxes))
        lv.initial = lambda *_: start
        _CACHE[key] = lv
    return _CACHE[key]


def analyze_from(level, start, **kw):
    """analyze() from a given start state (analyze reads level.initial)."""
    saved = level.initial
    level.initial = lambda *_: start
    try:
        return analyze(level, **kw)
    finally:
        level.initial = saved


def with_stone(level, spot):
    st = level.initial()
    boxes = list(st.boxes)
    boxes[level.box_ids.index('Box_D')] = spot
    return st._replace(boxes=tuple(boxes))


def figure(level_raw, fid=BRIDGE):
    return next(f for f in level_raw['figures'] if f['id'] == fid)


class NightSolveTests(unittest.TestCase):
    def test_night_solution(self):
        r = analyze(night_level())
        self.assertTrue(r['solvable'])
        self.assertEqual(r['solutions'], [NIGHT_SOLUTION])
        self.assertEqual(r['dead_state_count'], 0)

    def test_night_solution_and_back_to_the_hub(self):
        r = analyze(night_level(exits=['Socket_D1_N']))
        self.assertTrue(r['solvable'])
        self.assertEqual(r['dead_state_count'], 0)
        for sol in r['solutions']:
            self.assertIn('reveal F_D_N', sol)
            self.assertFalse(any(m.startswith(('mirror', 'box')) for m in sol), sol)
            self.assertEqual(sol[-1], 'traverse D1_N->H1_D')

    def test_from_the_d1_n_arrival(self):
        """Coming down from the hub at night (arrive in D1 through Socket_D1_N), not from cp_d."""
        lv = night_level()
        start = lv.ch5.arrive(lv.initial(), 'Socket_D1_N')
        self.assertEqual((start.room, start.time), ('Room_D1', 'Night'))
        r = analyze_from(lv, start)
        self.assertTrue(r['solvable'])
        self.assertEqual(r['dead_state_count'], 0)
        self.assertEqual(r['solutions'][0][-3:], NIGHT_SOLUTION)

    def test_from_every_stone_spot(self):
        """The stone wherever it can be at night (all locks latched, rule C): aside_w / aside_e (D done), niche (D done,
        then a zone reset: latches survive it), slit_head (pushed down the chute at night): the night task and the
        way home stay open, no dead state."""
        lv = night_level(exits=['Socket_D1_N'])
        for spot in ('niche', 'aside_w', 'aside_e', 'slit_head'):
            with self.subTest(stone=spot):
                r = analyze_from(lv, with_stone(lv, spot), max_solutions=1)
                self.assertTrue(r['solvable'])
                self.assertEqual(r['dead_state_count'], 0)

    def test_night_figure_is_necessary(self):
        lv = night_level()
        for spec in ('reveal', f'reveal:{BRIDGE}'):
            with self.subTest(forbid=spec):
                self.assertFalse(analyze(lv, max_solutions=0, forbid=spec)['solvable'])
        # the mirror and the stone are not part of the night task (forbidding them changes nothing)
        for spec in ('mirror', f'mirror:{MIRROR}', 'box', 'box-via:Socket_D2_H'):
            with self.subTest(forbid=spec):
                r = analyze(lv, forbid=spec)
                self.assertEqual(r['solutions'], [NIGHT_SOLUTION])


class NightLightTests(unittest.TestCase):
    def test_mirror_catches_no_moon_at_any_yaw(self):
        """§2.2 / §2.3: over the whole yawRange the moon hits M_D's back or reflects upwards -> S_D is all fog."""
        lv = night_level()
        raw = day_d.level_json()
        m = next(x for x in raw['mirrors'] if x['id'] == MIRROR)
        moon = C.night_direction(raw)
        lo, hi = m['yawRange']
        worst = -1.0
        for yaw in np.arange(lo, hi + 1e-9, 0.25):
            self.assertIsNone(C.light_at(raw, m, float(yaw), 'Night'), yaw)
            n = C.G.mirror_normal(m['tilt'], float(yaw))
            if float(np.dot(moon, n)) < 0:              # front side: the reflection must rise above L.y -0.2
                worst = max(worst, -C.G.reflect(moon, n)[1])
        self.assertLess(worst, 0.2)                     # margin reported: max downward reflection
        for lo_, hi_, links in lv.ch5.time_windows(MIRROR, 'Night'):
            self.assertTrue(all(not cfg for cfg in links), (lo_, hi_))
        surf = day_d.surface(lv)
        for yaw in (130.0, 150.0, 177.5, 207.5, 230.0):
            self.assertFalse(lv.ch5.surface_solid_at(surf, yaw, (), 'Night')[-1].any())

    def test_third_lock_dark_at_night_held_by_latch(self):
        """By day, with the stone out of D3, D3_Sensor is active and latches (settle); at night the moon misses the
        floor sensor wherever the stone is, so only the latch keeps its output (Socket_N3_N, outside the zone)."""
        day = day_d.zone_d()
        self.assertIn('Socket_N3_N', day.sources['D3_Sensor'])
        st = day.initial()
        i = day.box_ids.index('Box_D')
        for spot in ('aside_w', 'aside_e', 'slit_head'):
            boxes = list(st.boxes)
            boxes[i] = spot
            lit = day.ch5.settle(st._replace(boxes=tuple(boxes)))
            self.assertIn('D3_Sensor', day.active_sources(lit), spot)            # by day it is lit
            self.assertIn('D3_Sensor', lit.latched, spot)
            dark = lit._replace(time='Night')
            self.assertNotIn('D3_Sensor', day.lit_sensors(dark), spot)          # at night it is not
            self.assertNotIn('D3_Sensor', day.active_sources(dark), spot)
            self.assertIn('D3_Sensor', day.ch5.settle(dark).latched, spot)      # ... but the latch holds
        lv = night_level()
        for spot in ('niche', 'aside_w', 'aside_e', 'slit_head'):
            st = with_stone(lv, spot)
            self.assertNotIn('D3_Sensor', lv.active_sources(st), spot)
            self.assertIn('D3_Sensor', st.latched, spot)                      # rule C: latched before night
            self.assertEqual(lv.ch5.settle(st._replace(latched=frozenset())).latched, frozenset(), spot)

    def test_moon_patch_marks_the_star(self):
        """Sky_D3 takes the moon (facing 0.407, margin 0.207 from 0.2) onto D3's north wall ~2.5 m up, above the
        Star_D trigger; the ray clears the niche blocks."""
        raw = day_d.level_json()
        d3 = next(r for r in raw['rooms'] if r['roomId'] == 'Room_D3')
        ap = d3['apertures'][0]
        moon = C.night_direction(raw)
        self.assertGreater(-moon[1] - 0.2, 0.2)
        o = np.array([ap['offset'], 4.125, ap['offsetZ']])
        hit = o + moon * ((d3['size']['z'] / 2 - o[2]) / moon[2])
        self.assertTrue(2.0 < hit[1] < 3.0, hit)
        star = next(s for s in raw['nightStars'] if s['id'] == STAR)
        c, s = star['trigger']['center'], star['trigger']['size']
        self.assertLessEqual(abs(hit[0] - c['x']), s['x'] / 2)
        self.assertAlmostEqual(c['z'] + s['z'] / 2, d3['size']['z'] / 2)       # the box reaches the north wall
        for fx in d3['fixtures']:
            if fx['type'] != 'Block':
                continue
            lo = np.array([fx['center'][k] - fx['size'][k] / 2 for k in 'xyz'])
            hi = lo + np.array([fx['size'][k] for k in 'xyz'])
            for t in np.linspace(0, 1, 200):
                p = o + (hit - o) * t
                self.assertFalse(np.all(p > lo) and np.all(p < hi), fx['id'])
            self.assertLessEqual(c['x'] + s['x'] / 2, lo[0] + 1e-9)          # the trigger stays west of the niche


class StoneTests(unittest.TestCase):
    """Rule B and the 'out of the slit at night, stone on the slit head' case (box-position appendix)."""

    def test_rule_b_every_spot(self):
        """Level construction runs ch5_model._check_boxes_off_timed_surfaces on every sidecar spot; margins here."""
        raw = day_d.level_json()
        f = figure(raw)
        to = np.array([f['to'][k] for k in 'xyz'])
        a = np.array([f['from'][k] for k in 'xyz'])
        for spot, d in day_d.sidecar()['boxSpots']['Box_D']['spots'].items():
            room = next(r for r in raw['rooms'] if r['roomId'] == d['room'])
            c = np.array([room['position'][k] for k in 'xyz']) + np.array(d['center'])
            seg = to - a
            t = np.clip(np.dot(c - a, seg) / np.dot(seg, seg), 0, 1)
            side = np.linalg.norm((c - (a + seg * t))[[0, 2]])
            if abs(c[1] - 0.7 - f['to']['y']) <= 0.3:
                self.assertGreaterEqual(side - (f['width'] / 2 + 0.7), 0.1 - 1e-9, spot)   # slit_head: 1.2 - 1.1

    def test_slit_head_blocks_the_mouth_but_pushes_north_then_aside(self):
        """Stone (1.4 m) on the slit head: south face z 7.3, 0.3 m from the pier ends (z 7) -> a 0.7 m body cannot
        step out of the 0.8 m slit; it covers the slit (x -5.3..-3.9 over -5.0..-4.2). Pushed along +z from inside
        the slit (box pushes are along room axes) it has 4.5 m before the mirror post (z 13.2): after 0.65 m the gap
        is 0.95 m, the player steps out and pushes it east / west from its side. Modelled with an extra spot
        `slit_north` (z 8.65); the solver then reaches Star_D and the hub from slit_head with dead states 0."""
        raw = day_d.level_json()
        s0, s1 = night_d.SLIT
        x0, x1, *_ = night_d.bridge_rect()
        self.assertEqual((x0, x1), (s0, s1))
        head = day_d.sidecar()['boxSpots']['Box_D']['spots']['slit_head']['center']
        self.assertLess(head[2] - 0.7 - night_d.FAR_EDGE, 0.7)                 # mouth blocked
        self.assertTrue(head[0] - 0.7 < s0 and head[0] + 0.7 > s1)
        d2 = next(r for r in raw['rooms'] if r['roomId'] == 'Room_D2')
        post = next(fx for fx in d2['fixtures'] if fx['id'] == 'D2_MirrorPost')
        room_north = post['center']['z'] - post['size']['z'] / 2
        north = 8.65
        self.assertGreaterEqual(north - 0.7 - night_d.FAR_EDGE, 0.9)          # body fits out of the slit
        self.assertGreater(room_north - (north + 0.7), 3.0)
        side = day_d.sidecar()
        side['boxSpots']['Box_D']['spots']['slit_north'] = {'room': 'Room_D2', 'center': [head[0], head[1], north]}
        lv = night_level(exits=['Socket_D1_N'], side=side)       # constructing it re-runs rule B on slit_north
        r = analyze_from(lv, with_stone(lv, 'slit_head'), max_solutions=1)
        self.assertTrue(r['solvable'])
        self.assertEqual(r['dead_state_count'], 0)


class DayUnchangedTests(unittest.TestCase):
    """§5.5: the day zone solve and its --forbid results are what test_c5_zone_d.py proves; night content adds no
    day move and no day link."""

    def test_day_solution_and_forbids_unchanged(self):
        """The day solve is exactly test_c5_zone_d's (7 steps, 2 solutions, no dead state, no night move) and every
        --forbid result stands, F_D_N included: rule C (night only after all three locks latched) keeps the zone's day
        solve from reaching night, which before 4efb2ab let F_D_N replace the mirror (route in the report)."""
        level = day_d.zone_d()
        r = analyze(level)
        self.assertEqual((r['solvable'], r['shortest_length'], r['shortest_solution_count'], r['dead_state_count']),
                         (True, 7, 2, 0))
        self.assertFalse(any(BRIDGE in m or 'star' in m or 'day-via' in m for sol in r['solutions'] for m in sol))
        self.assertEqual(analyze(level, forbid=f'reveal:{BRIDGE}')['solutions'], r['solutions'])
        for spec in ('mirror', 'mirror:M_D', 'box', 'box:Box_D', 'box-via:Socket_D2_H'):
            with self.subTest(forbid=spec):
                self.assertFalse(analyze(level, max_solutions=0, forbid=spec)['solvable'])

    def test_crypt_door_is_day_until_every_lock_latched(self):
        level = day_d.zone_d()
        st = level.initial()
        ch5 = level.ch5
        self.assertEqual(ch5.time_after_arrival(st._replace(latched=frozenset({'D3_Sensor'})), 'Socket_H1_D'), 'Day')
        self.assertEqual(ch5.time_after_arrival(st._replace(latched=LOCKS), 'Socket_H1_D'), 'Night')

    def test_revealed_night_bridge_is_not_solid_by_day(self):
        level = day_d.zone_d()
        st = level.initial()
        self.assertEqual(st.time, 'Day')
        self.assertNotIn(('reveal', BRIDGE), dict(level.moves(st)))
        g0 = level.ch5.graph(st, 'Room_D2')
        g1 = level.ch5.graph(st._replace(revealed=st.revealed | {BRIDGE}), 'Room_D2')
        self.assertEqual(g0[1], g1[1])
        n = night_level()
        sn = n.initial()
        ends = n.ch5.bridge_ends('Room_D2', 0, BRIDGE)
        self.assertIsNotNone(ends)
        names = n.ch5.graph(sn, 'Room_D2')[2]
        near, far = (names[e] for e in ends)
        self.assertIn(near, ('D2_NearBank', 'D2_NearLanding'))   # the near bank and the stair landing form one patch
        self.assertEqual(far, 'D2_FarBank')


class AlignmentTests(unittest.TestCase):
    """Python approximation of AnamorphGameplayBuilder.CheckAlignment for F_D_N: paint = BridgeStrokes cells cast
    from the eye onto D2's opaque boxes (fixtures + room shell; S_D is Transparent-20 and the plank is inactive, so
    neither takes paint); stand eyes on a 0.25 m grid over every upward top outside Pit_D; flag coverage >= 0.8
    outside the 1.5 m ring (and any eye within posTolerance)."""

    BAR, PLANK_STEP, MARGIN = 0.22, 1.0, 0.06

    def strokes(self, f):
        a = np.array([f['from'][k] for k in 'xyz'])
        b = np.array([f['to'][k] for k in 'xyz'])
        along = b - a
        side = np.cross([0, 1, 0], along)
        side /= np.linalg.norm(side)
        half, bar = f['width'] / 2, self.BAR
        out = [(a - side * half, along, side * bar), (a + side * (half - bar), along, side * bar)]
        n = max(1, round(np.linalg.norm(along) / self.PLANK_STEP))
        u = along / np.linalg.norm(along)
        for i in range(n + 1):
            c = a + along * (i / n) - u * (bar * 0.5 * (2 if i == n else 0 if i == 0 else 1))
            out.append((c - side * half, side * f['width'], u * bar))
        return out

    def boxes(self, raw, rid='Room_D2'):
        d2 = next(r for r in raw['rooms'] if r['roomId'] == rid)
        p = np.array([d2['position'][k] for k in 'xyz'])
        s = np.array([d2['size'][k] for k in 'xyz'])
        out = [(p + np.array([-s[0] / 2 - 1, -1, -s[2] / 2 - 1]), p + np.array([s[0] / 2 + 1, 0, s[2] / 2 + 1]))]  # floor
        out += [(p + np.array([-s[0] / 2 - 1, -1, -s[2] / 2 - 1]), p + np.array([-s[0] / 2, s[1] + 1, s[2] / 2 + 1])),
                (p + np.array([s[0] / 2, -1, -s[2] / 2 - 1]), p + np.array([s[0] / 2 + 1, s[1] + 1, s[2] / 2 + 1])),
                (p + np.array([-s[0] / 2 - 1, -1, -s[2] / 2 - 1]), p + np.array([s[0] / 2 + 1, s[1] + 1, -s[2] / 2])),
                (p + np.array([-s[0] / 2 - 1, -1, s[2] / 2]), p + np.array([s[0] / 2 + 1, s[1] + 1, s[2] / 2 + 1])),
                (p + np.array([-s[0] / 2 - 1, s[1], -s[2] / 2 - 1]), p + np.array([s[0] / 2 + 1, s[1] + 1, s[2] / 2 + 1]))]
        for fx in d2['fixtures']:
            c = p + np.array([fx['center'][k] for k in 'xyz'])
            h = np.array([fx['size'][k] for k in 'xyz']) / 2
            out.append((c - h, c + h))
        return np.array([b[0] for b in out]), np.array([b[1] for b in out])

    @staticmethod
    def cast(lo, hi, o, d):
        """Nearest entry (t, normal) of ray o + t d into any box (slab test)."""
        with np.errstate(divide='ignore', invalid='ignore'):
            t1, t2 = (lo - o) / d, (hi - o) / d
        tn, tf = np.minimum(t1, t2), np.maximum(t1, t2)
        tn = np.where(np.isnan(tn), -np.inf, tn)
        tf = np.where(np.isnan(tf), np.inf, tf)
        enter, leave = tn.max(axis=1), tf.min(axis=1)
        ok = (enter <= leave) & (enter > 1e-4)
        if not ok.any():
            return None, None
        i = np.where(ok, enter, np.inf).argmin()
        return enter[i], int(tn[i].argmax())

    @staticmethod
    def projects(eye, pts, stroke, margin):
        o, al, ac = stroke
        n = np.cross(al, ac)
        d = pts - eye
        den = d @ n
        la, lc = np.linalg.norm(al), np.linalg.norm(ac)
        with np.errstate(divide='ignore', invalid='ignore'):
            t = ((o - eye) @ n) / den
            rel = eye + d * t[:, None] - o
            s, r = rel @ al / la, rel @ ac / lc
        return (np.abs(den) > 1e-9) & (t > 0) & (s >= -margin) & (s <= la + margin) & (r >= -margin) & (r <= lc + margin)

    def check(self, raw, f, rid):
        """(paint points, findings [(eye, coverage, distance from the eye point)], worst coverage outside the ring)."""
        eye = np.array([f['eye'][k] for k in 'xyz'])
        strokes = self.strokes(f)
        lo, hi = self.boxes(raw, rid)
        pts, wts, cell = [], [], 0.1
        for o, al, ac in strokes:
            na, nc = max(1, int(np.ceil(np.linalg.norm(al) / cell))), max(1, int(np.ceil(np.linalg.norm(ac) / cell)))
            area = np.linalg.norm(al) * np.linalg.norm(ac) / (na * nc)
            for i in range(na):
                for j in range(nc):
                    q = o + al * (i + .5) / na + ac * (j + .5) / nc
                    t, _ = self.cast(lo, hi, eye, q - eye)
                    if t is not None and t > 1:                 # paint lands behind the stroke
                        pts.append(eye + (q - eye) * t)
                        wts.append(area)
        pts, wts = np.array(pts), np.array(wts)
        pits = [(np.array([q['center'][k] for k in 'xyz']), np.array([q['size'][k] for k in 'xyz']) / 2)
                for q in raw.get('pits') or [] if q['roomId'] == rid]
        room = next(r for r in raw['rooms'] if r['roomId'] == rid)
        p, s = np.array([room['position'][k] for k in 'xyz']), np.array([room['size'][k] for k in 'xyz'])
        ground = np.array([eye[0], eye[1] - 1.65, eye[2]])
        tol = f.get('posTolerance', C.DEFAULT_POS)
        ring = max(1.5, tol)
        worst, findings = 0.0, []
        for x in np.arange(-s[0] / 2 + .4, s[0] / 2 - .4 + 1e-4, 0.25):
            for z in np.arange(-s[2] / 2 + .4, s[2] / 2 - .4 + 1e-4, 0.25):
                top = p + np.array([x, s[1] - 0.05, z])
                t, axis = self.cast(lo, hi, top, np.array([0., -1., 0.]))
                if t is None or axis != 1:
                    continue
                g = top + np.array([0, -t, 0])
                if any(np.all(np.abs(g + [0, .05, 0] - pc) <= ph) for pc, ph in pits):
                    continue
                e = g + [0, 1.65, 0]
                if np.linalg.norm((e - ground)[[0, 2]]) <= ring:
                    continue
                dist = float(np.linalg.norm(e - eye))
                if dist <= tol:
                    findings.append((tuple(np.round(e, 2)), 1.0, dist))
                    continue
                hit = np.zeros(len(pts), bool)
                for st in strokes:
                    hit |= self.projects(e, pts, st, self.MARGIN)
                cov = float(wts[hit].sum() / wts.sum())
                worst = max(worst, cov)
                if cov >= 0.8:
                    findings.append((tuple(np.round(e, 2)), cov, dist))
        return pts, findings, worst

    def test_no_accidental_alignment(self):
        """No gameplay finding (no other eye within posTolerance). Visual findings (coverage >= 0.8) only on the
        view axis just outside the 1.5 m ring (<= 3.5 m from the eye point, the drawing degrading gradually as one
        steps along the line of sight); nothing farther. Calibration with the same code on the day bridges (2026-11-26):
        F_W2 / F_W3 / F_W4 have axis findings out to 3.2 / 3.7 / 2.4 m, F_W1 to 14 m, F_S2 none; F_D_N: 10 spots,
        out to 3.1 m. Unity's check only warns; the lead's generator log has the authoritative list."""
        raw = day_d.level_json()
        f = figure(raw)
        pts, findings, worst = self.check(raw, f, 'Room_D2')
        self.assertGreater(len(pts), 100)
        on_piers = np.mean((pts[:, 2] > 2.2) & (pts[:, 2] < 7.05))
        self.assertGreater(on_piers, 0.2)                       # a good share sits on the slit's piers / chasm wall
        self.assertFalse([x for x in findings if x[2] <= f.get('posTolerance', C.DEFAULT_POS)])
        far = [x for x in findings if x[2] > 3.5]
        self.assertEqual(far, [])
        print(f'\n[F_D_N alignment] paint {len(pts)} cells (on the slit piers / wall {on_piers:.0%}); visual findings '
              f'{len(findings)}, farthest {max([x[2] for x in findings], default=0):.2f} m; worst coverage {worst:.2f}')


if __name__ == '__main__':
    unittest.main()
