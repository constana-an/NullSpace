"""Chapter 5 night, zone N (hidden ending "午夜的太阳"; Documentation/GDD/c5/Level_C5_Night_v0.1.md §3.6, contract
Documentation/Architecture/Ch5_Night_Amendment.md §4.6): solver proof of c5_night/zone_n.py.

Content: the star-disc platform N5_StarDisc (N5-local top centre (0, 19.3, -0.5), 3 x 0.3 x 3, 0.7 m under the sphere
centre (0, 20, 0)); the night figure F_N_N (Bridge, time night, requires the five night stars) from the cenotaph top's
north-east part (4.0, 16, 6.6) up to the disc's south edge (1.3, 19.3, 1.0): 6.22 m horizontal, 3.3 m rise, slope
28.0 deg, width 1.6, eye at the top's north-east corner (4.4, 17.65, 7.4) behind the bridge's foot, looking up along it
(the r 0.35 capsule clears the generator's chasm kerbs: north kerb z 7.85 by 0.10 m, east kerb x 4.85 by 0.10 m);
nightGoal = the disc (room-local bottom centre (0, 19.3, -0.5), 3 x 1 x 3). N has no night star.

Night start (contract rule C): arrive in N1 from H1_N at night after the day wings, i.e. time Night, the three lock
sources latched (Sensor_W4, Plate_E5, D3_Sensor) and the locks N1_N / N2_N / N3_N assumed powered (out of zone, as the
day scope), stars given by the scope. Goal = --night-goal: at night, the feet inside the nightGoal box (solve.Level.
is_goal -> feet_in_box: a reachable patch with a standing point in the box; entering N5 alone is not enough).
Single shortest solution, 8 steps, 0 dead states (with or without zone reset):
  1. traverse N1_N->N2_S
  2. traverse N2_N->N3_S
  3. traverse N3_N->N4_S
  4. scale N4 ->Half @floor
  5. scale N4 ->Double @N4_Ledge
  6. traverse N4_N->N5_S
  7. mirror M_N -74.00->46.50 @Crank_N_S     (the only night window that catches the moon: [38.25, 51.5], 13.25 deg)
  8. reveal F_N_N                            (from the cenotaph top; the bridge joins the top to the disc)

Run as a script for the full report:
  /opt/miniconda3/bin/python3 Tools/LevelSolver/tests/test_c5_night_zone_n.py [--zone-reset] [--forbid SPEC ...]
"""
import argparse
import copy
import functools
import json
import math
import os
import sys
import unittest
from collections import deque

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
SOLVER = os.path.dirname(HERE)
ROOT = os.path.dirname(os.path.dirname(SOLVER))
sys.path.insert(0, SOLVER)

import check_ch5  # noqa: E402
import solve  # noqa: E402
from solve import Level, analyze  # noqa: E402

LEVEL = os.path.join(ROOT, 'Assets', '_Project', 'Data', 'Levels', 'Level_C5_Monument.json')
LOCKS = ['Socket_N1_N', 'Socket_N2_N', 'Socket_N3_N']
LATCHES = frozenset(['Sensor_W4', 'Plate_E5', 'D3_Sensor'])
STARS = ['Star_S', 'Star_H', 'Star_W', 'Star_E', 'Star_D']
N5 = np.array([0.0, -12.0, 100.0])
DISC, BRIDGE, MIRROR = 'N5_StarDisc', 'F_N_N', 'M_N'
SOLUTION = ['traverse N1_N->N2_S', 'traverse N2_N->N3_S', 'traverse N3_N->N4_S', 'scale N4 ->Half @floor',
            'scale N4 ->Double @N4_Ledge', 'traverse N4_N->N5_S', 'mirror M_N -74.00->46.50 @Crank_N_S',
            'reveal F_N_N']
DAY_UNSOLVABLE = ('mirror', 'mirror:M_N', 'scale', 'scale:N4', 'scale:N4:Half', 'scale:N4:Double', 'reveal',
                  'reveal:F_N')
DAY_SOLVABLE = ('scale:N4:One',)
# Stars not in the JSON yet (Star_S: zone S merges before N). Only for these proofs a copy of the level gets trigger
# stubs for the missing ids, so check_ch5 accepts F_N_N's requires list; the generator does not. No-op once all exist.
STUB_ROOMS = {'Star_S': ('S', 'Room_S1'), 'Star_H': ('H', 'Room_H1'), 'Star_D': ('D', 'Room_D1')}


def load():
    with open(LEVEL, encoding='utf-8') as f:
        return json.load(f)


def with_star_stubs(raw):
    raw = copy.deepcopy(raw)
    have = {s['id'] for s in raw.get('nightStars', [])}
    for sid, (zone, rid) in STUB_ROOMS.items():
        if sid not in have:
            raw.setdefault('nightStars', []).append(
                {'id': sid, 'zone': zone, 'trigger': {'roomId': rid, 'center': {'x': 0, 'y': 0, 'z': 0},
                                                      'size': {'x': 1, 'y': 1, 'z': 1}}})
    return raw


def without_zone_n_night(raw):
    """The level as it was before this task: no disc, no F_N_N, no nightGoal."""
    raw = copy.deepcopy(raw)
    for r in raw['rooms']:
        if r['roomId'] == 'Room_N5':
            r['fixtures'] = [f for f in r['fixtures'] if f['id'] != DISC]
    raw['figures'] = [f for f in raw['figures'] if f['id'] != BRIDGE]
    raw.pop('nightGoal', None)
    return raw


def day_level(raw):
    """Same scope as tests/test_c5_zone_n.py (locks assumed powered)."""
    scope = dict(zone='N', goal=None, exits=[], powered=LOCKS, unpowered=[], assume_links=[], assume_cuts=[],
                 assume_beams=[], goal_poses=[], goal_light=[])
    return Level(raw, zone_scope=scope)


def night_level(raw, stars=STARS, zone_reset=False):
    scope = dict(zone='N', goal=None, exits=[], powered=LOCKS, unpowered=[], assume_links=[], assume_cuts=[],
                 assume_beams=[], goal_poses=[], goal_light=[], time='Night', stars=list(stars), night_goal=True)
    lv = Level(raw, zone_scope=scope, zone_reset=zone_reset)
    start = lv.initial
    # contract rule C: the night line starts after the day wings, so the three lock sources are latched
    lv.initial = functools.partial(lambda: start()._replace(latched=LATCHES))
    return lv


def all_states(level):
    """Every state reachable from the start (no goal cut-off), with successors."""
    s0 = level.initial()
    succ, dq = {s0: []}, deque([s0])
    while dq:
        st = dq.popleft()
        out = [ns for _, ns in level.moves(st)]
        succ[st] = out
        for ns in out:
            if ns not in succ:
                succ[ns] = []
                dq.append(ns)
    return succ


def can_reach(succ, start, pred):
    seen, dq = {start}, deque([start])
    while dq:
        st = dq.popleft()
        if pred(st):
            return True
        for ns in succ[st]:
            if ns not in seen:
                seen.add(ns)
                dq.append(ns)
    return False


def patches_reached(level, state, block):
    gr, reach = level.ch5.reachable(state)
    if gr is None:
        return False
    return bool(set(level.ch5.platform_patches(gr[0], block)) & set(reach))


class NightZoneNTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.raw = with_star_stubs(load())
        cls.level = night_level(cls.raw)
        cls.base = analyze(cls.level, max_solutions=20)
        cls.states = all_states(cls.level)

    def test_level_checks_pass_with_the_five_stars(self):
        self.assertEqual(check_ch5.check(self.raw), [])
        check_ch5.check_aperture_margins(self.raw)
        start = self.level.initial()
        self.assertEqual((start.room, start.time, start.latched), ('Room_N1', 'Night', LATCHES))

    # 1 + 3
    def test_all_five_stars_reach_the_disc(self):
        r = self.base
        self.assertTrue(r['solvable'])
        self.assertEqual(r['solutions'], [SOLUTION])
        self.assertEqual(r['dead_state_count'], 0, r['death_frontier'])

    def test_with_zone_reset_no_dead_states(self):
        r = analyze(night_level(self.raw, zone_reset=True), max_solutions=0)
        self.assertTrue(r['solvable'])
        self.assertEqual(r['dead_state_count'], 0, r['death_frontier'])

    def test_any_star_missing_no_bridge(self):
        for miss in STARS:
            with self.subTest(missing=miss):
                lv = night_level(self.raw, stars=[s for s in STARS if s != miss])
                self.assertFalse(analyze(lv, max_solutions=0)['solvable'])

    # 2
    def test_bridge_mirror_and_scale_are_needed(self):
        for spec in ('reveal:F_N_N', 'reveal', 'mirror', 'mirror:M_N', 'scale', 'scale:N4:Double'):
            with self.subTest(forbid=spec):
                self.assertFalse(analyze(self.level, max_solutions=0, forbid=spec)['solvable'])

    def test_night_mirror_window(self):
        """The moon reaches M_N's surfaces only in [38.25, 51.5] (13.25 deg >= 5); there the light strip joins the
        landing and the base, and the sarcophagus' moon shadow joins the top only to its own stair, never the
        gallery."""
        windows = self.level.ch5.time_windows(MIRROR, 'Night')
        lit = [(lo, hi, links[0]) for lo, hi, links in windows if links[0]]
        self.assertEqual([(lo, hi) for lo, hi, _ in lit], [(38.25, 51.5)])
        lo, hi, links = lit[0]
        self.assertGreaterEqual(hi - lo, 5.0)
        self.assertIn(('S_NL', 'N5_LandingS', 'N5_Base'), links)
        self.assertFalse(any('N5_Gallery' in l for l in links), links)

    def test_day_exit_unreachable_at_night(self):
        for st in self.states:
            if st.time != 'Night':
                continue
            self.assertNotEqual(st.room, 'Room_N6')
            if st.room == 'Room_N5':
                for block in ('N5_Gallery', 'N5_DoorLanding'):
                    self.assertFalse(patches_reached(self.level, st, block), (block, st))

    def test_entering_n5_is_not_the_night_goal(self):
        """--night-goal needs the feet in the nightGoal box: in N5 at night but not on the disc does not count."""
        lv = self.level
        self.assertEqual((lv.goal, lv.goal_time, lv.night_goal_box['roomId']), ('Room_N5', 'Night', 'Room_N5'))
        states = [lv.initial()]
        for label in SOLUTION:
            states.append(next(ns for mv, ns in lv.moves(states[-1]) if solve.format_move(mv) == label))
        arrived, turned, revealed = states[6], states[7], states[8]
        for st in (arrived, turned):
            self.assertEqual((st.room, st.time), ('Room_N5', 'Night'))
            self.assertFalse(lv.is_goal(st), 'in N5 but the disc is out of reach')
            self.assertFalse(lv.feet_in_box(st, lv.night_goal_box))
        self.assertTrue(lv.is_goal(revealed))
        n5 = [st for st in self.states if st.room == 'Room_N5' and st.time == 'Night']
        self.assertTrue(any(not lv.is_goal(st) for st in n5))
        # with a star missing N5 is still entered at night, but never the disc
        short = night_level(self.raw, stars=STARS[:-1])
        n5 = [st for st in all_states(short) if st.room == 'Room_N5' and st.time == 'Night']
        self.assertTrue(n5)
        self.assertFalse(any(short.is_goal(st) for st in n5))

    # contract §5.5 (3)
    def test_from_n5_back_to_n1_at_night(self):
        n5 = [st for st in self.states if st.time == 'Night' and st.room == 'Room_N5']
        self.assertTrue(any(self.level.is_goal(st) for st in n5))
        for st in n5:
            self.assertTrue(can_reach(self.states, st, lambda s: s.time == 'Night' and s.room == 'Room_N1'), st)

    def test_geometry(self):
        fig = next(f for f in self.raw['figures'] if f['id'] == BRIDGE)
        self.assertEqual((fig['time'], fig['requires']), ('night', {'nightStars': STARS}))
        a, b = (np.array([fig[k][c] for c in 'xyz']) - N5 for k in ('from', 'to'))
        run, rise = float(np.linalg.norm((b - a)[[0, 2]])), b[1] - a[1]
        self.assertLess(math.degrees(math.atan2(rise, run)), 45.0)
        self.assertAlmostEqual(a[1], 16.0)                         # cenotaph top
        self.assertTrue(-5 < a[0] < 5 and 1.4 < a[2] < 8)
        disc = next(f for f in next(r for r in self.raw['rooms'] if r['roomId'] == 'Room_N5')['fixtures']
                    if f['id'] == DISC)
        c, s = (np.array([disc[k][q] for q in 'xyz']) for k in ('center', 'size'))
        self.assertAlmostEqual(c[1] + s[1] / 2, 19.3)
        self.assertTrue(np.all(np.abs((b - c)[[0, 2]]) <= s[[0, 2]] / 2 + 1e-6), 'bridge ends on the disc')
        self.assertAlmostEqual(b[2], c[2] + s[2] / 2, msg='on the disc edge: no step up at the end of the walk')
        self.assertLess(math.degrees(math.atan2(rise, run)), 35.0)
        eye = np.array([fig['eye'][q] for q in 'xyz']) - N5
        self.assertLessEqual(eye[2] + 0.35, 7.85 - 0.01, 'capsule clears the north chasm kerb')
        self.assertLessEqual(eye[0] + 0.35, 4.85 - 0.01, 'capsule clears the east chasm kerb')
        g = self.raw['nightGoal']
        self.assertTrue(all(abs(b[i] - g['center'][q]) <= g['size'][q] / 2 + 1e-6 for i, q in ((0, 'x'), (2, 'z'))))
        self.assertGreaterEqual(c[1] - s[1] / 2 - 16.0, 3.0, 'disc >= 3 m above the top: no jump onto it')
        goal = self.raw['nightGoal']
        self.assertEqual(goal['roomId'], 'Room_N5')
        self.assertAlmostEqual(goal['center']['y'], 19.3)
        # the sarcophagus (x -3..-1, z 3..6) stays clear of the 1.6 m wide bridge
        self.assertGreater(min(a[0], b[0]) - 0.8, -1.0)

    def test_figure_stand_spots_are_apart(self):
        """Gameplay accidental alignment: F_N_N's eye is outside every other figure's position tolerance and vice
        versa, and its standpoint is reachable at night (the reveal move exists only there)."""
        figs = {f['id']: f for f in self.raw['figures']}
        me = np.array([figs[BRIDGE]['eye'][c] for c in 'xyz'])
        for fid, f in figs.items():
            if fid == BRIDGE:
                continue
            eye = np.array([f['eye'][c] for c in 'xyz'])
            tol = max(f.get('posTolerance', 0.35), figs[BRIDGE].get('posTolerance', 0.35))
            with self.subTest(figure=fid):
                self.assertGreater(float(np.linalg.norm(me - eye)), tol + 2.0)
        self.assertIn('reveal F_N_N', self.base['solutions'][0])

    def test_bridge_has_no_far_accidental_alignment(self):
        """Visual accidental alignment, Python port of AnamorphAlignmentCheck as in zones H / S (same stand grid,
        1.5 m ring, 80 % coverage): paint of F_N_N cast onto N5's blocks and shell from its eye. Measured: 834 paint
        samples, 9417 off-ring spots, 3 findings (on the bridge's own line, up to 3.95 m), worst coverage beyond 5 m
        46.4 %."""
        from test_c5_night_zone_h import COVER, RING, boxes_of, bridge_strokes, coverage, paint, stand_eyes
        n5 = next(r for r in self.raw['rooms'] if r['roomId'] == 'Room_N5')
        fig = next(f for f in self.raw['figures'] if f['id'] == BRIDGE)
        pits = [(np.array([p['center'][k] - p['size'][k] / 2 for k in 'xyz']),
                 np.array([p['center'][k] + p['size'][k] / 2 for k in 'xyz'])) for p in self.raw['pits']
                if p['roomId'] == 'Room_N5']
        eye, a, b = (np.array([fig[k][c] for c in 'xyz']) for k in ('eye', 'from', 'to'))
        boxes = boxes_of(n5, n5['fixtures'])
        ramp = bridge_strokes(a, b, fig['width'])
        samples = paint(eye, ramp, boxes)
        self.assertGreater(coverage(eye[None], ramp, samples)[0], .99)
        stand = stand_eyes(n5, boxes, pits)
        off = stand[np.linalg.norm((stand - eye)[:, [0, 2]], axis=1) > RING]
        cov = coverage(off, ramp, samples)
        dist = np.linalg.norm(off - eye, axis=1)
        flags = dist[cov >= COVER]
        report = (f'F_N_N alignment: {len(samples)} samples, {len(off)} spots, {len(flags)} findings, farthest '
                  f'{flags.max(initial=0):.2f} m, worst coverage beyond 5 m {cov[dist > 5].max(initial=0):.1%}')
        print(report)
        self.assertLessEqual(len(flags), 50, report)
        self.assertLessEqual(flags.max(initial=0), 4.5, report)
        self.assertLess(cov[dist > 5].max(initial=0), COVER, report)

    # 4 + 5: the day zone is unchanged and cannot use the night content
    def test_day_disc_unreachable(self):
        lv = day_level(load())
        for st in all_states(lv):
            if st.room == 'Room_N5':
                self.assertFalse(patches_reached(lv, st, DISC), st)

    def test_day_zone_solve_and_forbids_unchanged(self):
        now, before = day_level(load()), day_level(without_zone_n_night(load()))
        a, b = analyze(now, max_solutions=20), analyze(before, max_solutions=20)
        self.assertTrue(a['solvable'])
        keys = ('solvable', 'states', 'shortest_length', 'shortest_solution_count', 'solutions', 'dead_state_count')
        self.assertEqual([a[k] for k in keys], [b[k] for k in keys])
        for spec in DAY_UNSOLVABLE + DAY_SOLVABLE:
            with self.subTest(spec=spec):
                x, y = analyze(now, max_solutions=0, forbid=spec), analyze(before, max_solutions=0, forbid=spec)
                self.assertEqual(x['solvable'], spec in DAY_SOLVABLE)
                self.assertEqual([x[k] for k in keys[:4] + keys[5:]], [y[k] for k in keys[:4] + keys[5:]])


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('--zone-reset', action='store_true')
    parser.add_argument('--forbid', action='append', default=[])
    parser.add_argument('--max-solutions', type=int, default=5)
    args = parser.parse_args(argv)
    level = night_level(with_star_stubs(load()), zone_reset=args.zone_reset)
    result = analyze(level, args.max_solutions)
    solve.report(result)
    for spec in args.forbid:
        print(f'--forbid {spec}:')
        solve.report(analyze(level, args.max_solutions, None, spec))
    return 0 if result['solvable'] else 3


if __name__ == '__main__':
    sys.exit(main())
