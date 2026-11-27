"""Chapter 5 night, zone E (eclipse, 月食; Documentation/GDD/c5/Level_C5_Night_v0.1.md §3, contract
Documentation/Architecture/Ch5_Night_Amendment.md): solver proof of c5_night/zone_e.py.

Content: a 0.6 m moon hole `Moon_E1` low in E1's east wall (offset -3.6, centre 0.8 m, `occlusion: true`) throws a
moonlit disc on E1's floor at the traced point (9.23, 0, -2.05) where the sensor `Sensor_E1_Moon` lies. Night star
`Star_E` = that sensor going dark (`when: "dark"`): at nightfall it is lit; scaling the pavilion E4 to x2 puts E4's
envelope across the inverse moon ray (per-aperture occlusion in E4's x1 frame, §4.5) and the disc goes dark.

Night solution (zone start in E1 at night, `--zone E --zone-goal Room_E1 --time night --zone-goal-star Star_E`), the
single shortest one, 6 steps, no dead states:
  1. traverse E1_E->E2_W
  2. traverse E2_S->E4_N
  3. scale E4 ->Double @floor      (eclipse: the disc in E1 goes dark, Star_E lights)
  4. scale E4 ->One @floor         (the way back: E4_N matches E2_S again; the disc relights, the star stays)
  5. traverse E4_N->E2_S
  6. traverse E2_W->E1_E

Margins (contract T3, measured on the inverse moon ray from the hole centre, signed distance to each room's outer
envelope, test_eclipse_margins): E4 x1 clears by 4.99 m, E4 x1/2 by 8.76 m, E4 x2 is entered 1.77 m deep (1.27 m into
the interior box); nearest other room E2 x2 clears by 5.67 m (E2 x1 11.47 m), E5 22.1 m, E3 >= 21 m, every other room
> 15 m. Hole facing: night dot(-moon, +X) = 0.457, day dot(-sun, +X) = 0.049 (both outside 0.2 +- 0.05).

Run as a script for the full report:
  /opt/miniconda3/bin/python3 Tools/LevelSolver/tests/test_c5_night_zone_e.py [--zone-reset] [--forbid SPEC ...]
"""
import argparse
import copy
import itertools
import json
import os
import sys
import unittest

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
SOLVER = os.path.dirname(HERE)
ROOT = os.path.dirname(os.path.dirname(SOLVER))
sys.path.insert(0, SOLVER)

import beam_model  # noqa: E402
import check_ch5  # noqa: E402
import solve  # noqa: E402
from physical_model import LevelModel  # noqa: E402
from solve import Level, analyze  # noqa: E402

LEVEL = os.path.join(ROOT, 'Assets', '_Project', 'Data', 'Levels', 'Level_C5_Monument.json')
SIDECAR = os.path.join(SOLVER, 'levels', 'Level_C5_Monument.solver.json')
STAR, SENSOR, HOLE = 'Star_E', 'Sensor_E1_Moon', 'Moon_E1'
SOLUTION = ['traverse E1_E->E2_W', 'traverse E2_S->E4_N', 'scale E4 ->Double @floor', 'scale E4 ->One @floor',
            'traverse E4_N->E2_S', 'traverse E2_W->E1_E']
DAY_UNSOLVABLE = ('scale', 'connect', 'box', 'scale:E2', 'scale:E3:Double', 'scale:E4:Half', 'box-via:E3_R')
DAY_SOLVABLE = ('scale:E2:Double', 'scale:E4:Double', 'scale:E3:Half')
FACTOR = {'Half': .5, 'One': 1., 'Double': 2.}
TRIGGER_DEPTH = 0.8       # GreyboxRoomSolver.DoorTriggerZone
SENSOR_RADIUS = 0.4       # beam_model.Sensor disc


def load():
    with open(LEVEL, encoding='utf-8') as f:
        return json.load(f)


def without_zone_e_night(raw):
    """The level as it was before this task: no moon hole, no sensor, no Star_E."""
    raw = copy.deepcopy(raw)
    for r in raw['rooms']:
        if r['roomId'] == 'Room_E1':
            r['apertures'] = [a for a in r.get('apertures', []) if a['id'] != HOLE]
            if not r['apertures']:
                del r['apertures']
            r['fixtures'] = [f for f in r.get('fixtures', []) if f['id'] != SENSOR]
            if not r['fixtures']:
                del r['fixtures']
    raw['nightStars'] = [s for s in raw.get('nightStars', []) if s['id'] != STAR]
    if not raw['nightStars']:
        del raw['nightStars']
    return raw


def day_level(raw, zone_reset=False):
    """Same scope as tests/test_c5_zone_e.py."""
    scope = dict(zone='E', goal='Room_E1', exits=[], powered=[], unpowered=[], assume_links=[], assume_cuts=[],
                 assume_beams=[], goal_poses=[], goal_light=[], goal_plates=['Plate_E5'])
    return Level(raw, sidecar=SIDECAR, zone_scope=scope, zone_reset=zone_reset)


def night_level(raw, zone_reset=False):
    """Night start of the zone: arrived in E1 from H1_E at night (the zone's first checkpoint is in E1)."""
    scope = dict(zone='E', goal='Room_E1', exits=[], powered=[], unpowered=[], assume_links=[], assume_cuts=[],
                 assume_beams=[], goal_poses=[], goal_light=[], goal_plates=[], time='Night', goal_stars=[STAR])
    return Level(raw, sidecar=SIDECAR, zone_scope=scope, zone_reset=zone_reset)


def replay(level, labels):
    states = [level.initial()]
    for label in labels:
        nxt = [ns for mv, ns in level.moves(states[-1]) if solve.format_move(mv) == label]
        assert nxt, f'move {label!r} not available'
        states.append(nxt[0])
    return states


def summary(result):
    return (result['solvable'], result['states'], result['shortest_length'], result['shortest_solution_count'],
            result['solutions'], result['dead_state_count'])


class NightZoneETests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.raw = load()
        cls.level = night_level(cls.raw)
        cls.base = analyze(cls.level, max_solutions=20)

    # 1 + 5
    def test_star_solvable_single_solution_no_dead_states(self):
        r = self.base
        self.assertTrue(r['solvable'])
        self.assertEqual(r['solutions'], [SOLUTION])
        self.assertEqual(r['dead_state_count'], 0, r['death_frontier'])

    def test_with_zone_reset_still_no_dead_states(self):
        r = analyze(night_level(self.raw, zone_reset=True), max_solutions=0)
        self.assertTrue(r['solvable'])
        self.assertEqual(r['dead_state_count'], 0, r['death_frontier'])

    # 2
    def test_needs_scale_and_e4_double(self):
        for spec in ('scale', 'scale:E4:Double'):
            with self.subTest(spec=spec):
                self.assertFalse(analyze(self.level, max_solutions=0, forbid=spec)['solvable'])

    def test_e4_half_is_not_needed(self):
        self.assertTrue(analyze(self.level, max_solutions=0, forbid='scale:E4:Half')['solvable'])

    # 4: the eclipse step lights the star; the way back needs E4 shrunk again
    def test_star_lights_on_the_eclipse_and_return_path_exists(self):
        lv = self.level
        states = replay(lv, SOLUTION)
        start, at_e4, doubled, restored = states[0], states[2], states[3], states[4]
        self.assertEqual((start.time, start.stars), ('Night', frozenset()))
        self.assertIn(SENSOR, lv.lit_sensors(start), 'moonlit at nightfall')
        self.assertIn(SENSOR, lv.lit_sensors(at_e4))
        self.assertEqual(at_e4.stars, frozenset())
        self.assertNotIn(SENSOR, lv.lit_sensors(doubled), 'E4 x2 eclipses the moon hole')
        self.assertEqual(doubled.stars, {STAR})
        self.assertNotIn('traverse E4_N->E2_S', {solve.format_move(m) for m, _ in lv.moves(doubled)},
                         'at x2 the way back is closed: shrink E4 first')
        self.assertIn(SENSOR, lv.lit_sensors(restored), 'the disc relights at x1')
        self.assertEqual(restored.stars, {STAR}, 'and the star stays lit')
        self.assertEqual((states[-1].room, states[-1].stars), ('Room_E1', {STAR}))

    # 3 + T3 margins
    def test_only_e4_double_eclipses(self):
        model = LevelModel(self.raw)
        beams = beam_model.BeamModel(model, lambda placements: [])
        rooms = model.rooms
        poses = tuple(r.pose for r in rooms)
        scalable = [r.rid for r in rooms if r.raw.get('scale')]
        e1 = model.by_id['Room_E1']
        hole = next(a for a in e1.raw['apertures'] if a['id'] == HOLE)
        origin = e1.world_point(e1.aperture_center(hole))
        self.assertFalse(SENSOR in beams.lit(poses, [], [], (), 'Day', None), 'no moon disc by day')
        for combo in itertools.product(FACTOR, repeat=len(scalable)):
            levels = dict(zip(scalable, combo))
            factors = tuple(FACTOR[levels[r.rid]] if r.rid in levels else 1. for r in rooms)
            with self.subTest(**levels):
                lit = SENSOR in beams.lit(poses, [], [], (), 'Night', factors)
                occluder = beams.occluded(poses, {}, set(), 'Room_E1', origin, 'Night', factors)
                eclipse = levels['Room_E4'] == 'Double'
                self.assertEqual(lit, not eclipse)
                self.assertEqual(occluder, 'Room_E4' if eclipse else None)

    def test_eclipse_margins(self):
        model = LevelModel(self.raw)
        beams = beam_model.BeamModel(model, lambda placements: [])
        e1 = model.by_id['Room_E1']
        hole = next(a for a in e1.raw['apertures'] if a['id'] == HOLE)
        origin = e1.world_point(e1.aperture_center(hole))
        toward = -beams.moon
        ts = np.linspace(0, 400, 200001)
        pts = origin[None, :] + ts[:, None] * toward[None, :]

        def sdf(lo, hi):
            q = np.maximum(lo - pts, pts - hi)
            return (np.linalg.norm(np.maximum(q, 0), axis=1) + np.minimum(q.max(axis=1), 0)).min()

        def envelope(r, f):
            t = r.t
            lo = r.pos + f * np.array([-r.size[0] / 2 - t, -t, -r.size[2] / 2 - t])
            hi = r.pos + f * np.array([r.size[0] / 2 + t, r.size[1] + (t if r.ceiling else 0), r.size[2] / 2 + t])
            return lo, hi
        e4 = model.by_id['Room_E4']
        self.assertGreaterEqual(sdf(*envelope(e4, 1.)), 1.0, 'E4 x1 must not eclipse (>= 1 m clear)')
        self.assertGreaterEqual(sdf(*envelope(e4, .5)), 1.0)
        self.assertLessEqual(sdf(*envelope(e4, 2.)), -1.0, 'the ray runs >= 1 m inside E4 x2')
        for r in model.rooms:
            if r.exterior or r.rid in ('Room_E1', 'Room_E4'):
                continue
            for lvl in ([k for k in FACTOR] if r.raw.get('scale') else ['One']):
                with self.subTest(room=r.rid, scale=lvl):
                    self.assertGreaterEqual(sdf(*envelope(r, FACTOR[lvl])), 5.0)
        # facing: well away from the 0.2 admit threshold both by day and by night
        n = np.array([1., 0., 0.])
        self.assertGreater(float(np.dot(n, -beams.moon)), 0.4)
        self.assertLess(float(np.dot(n, -beams.sun)), 0.1)

    def test_sensor_sits_on_the_traced_spot_clear_of_doors_and_walls(self):
        model = LevelModel(self.raw)
        beams = beam_model.BeamModel(model, lambda placements: [])
        e1 = model.by_id['Room_E1']
        hole = next(a for a in e1.raw['apertures'] if a['id'] == HOLE)
        origin = e1.world_point(e1.aperture_center(hole))
        land = origin + beams.moon * (-origin[1] / beams.moon[1])
        sensor = next(f for f in e1.raw['fixtures'] if f['id'] == SENSOR)
        c = np.array([sensor['center'][k] for k in 'xyz'])
        self.assertLess(np.linalg.norm((land - e1.pos) - c), 0.05, 'sensor centred on the moon landing')
        hx, hz, t = e1.size[0] / 2, e1.size[2] / 2, e1.t
        self.assertGreaterEqual(min(hx - abs(c[0]), hz - abs(c[2])) - SENSOR_RADIUS, 0.3, 'disc inside the floor')
        for d in e1.raw['doors']:
            lo, hi = check_ch5.door_trigger_zone(e1.raw, d)
            with self.subTest(door=d['socketId']):
                gap = max(lo[0] - c[0], c[0] - hi[0], lo[2] - c[2], c[2] - hi[2]) - SENSOR_RADIUS
                self.assertGreaterEqual(gap, 0.3, f'{d["socketId"]} trigger zone {lo}..{hi}')
        self.assertEqual(TRIGGER_DEPTH, 0.8)

    def test_level_checks_pass(self):
        warnings = check_ch5.check(self.raw)
        self.assertEqual(warnings, [])
        check_ch5.check_aperture_margins(self.raw)

    # 6 + 7: the day zone is unchanged
    def test_day_zone_solve_unchanged(self):
        now = analyze(day_level(self.raw), max_solutions=20)
        before = analyze(day_level(without_zone_e_night(self.raw)), max_solutions=20)
        self.assertTrue(now['solvable'])
        self.assertEqual(summary(now), summary(before))

    def test_day_forbid_results_unchanged(self):
        now, before = day_level(self.raw), day_level(without_zone_e_night(self.raw))
        for spec in DAY_UNSOLVABLE + DAY_SOLVABLE:
            with self.subTest(spec=spec):
                a = analyze(now, max_solutions=0, forbid=spec)
                b = analyze(before, max_solutions=0, forbid=spec)
                self.assertEqual(a['solvable'], spec in DAY_SOLVABLE)
                self.assertEqual((a['solvable'], a['states'], a['shortest_length'], a['dead_state_count']),
                                 (b['solvable'], b['states'], b['shortest_length'], b['dead_state_count']))

    # 8: the second lock's latch
    def test_plate_e5_latch_holds(self):
        lv = day_level(self.raw)
        sol = analyze(lv, max_solutions=1)['solutions'][0]
        end = replay(lv, sol)[-1]
        # A zone scope powers every door outside the zone (Socket_N2_N is in N), so check the source side of
        # Level.powered: powered targets = sources of (active sources | latched).
        self.assertIn('Socket_N2_N', lv.sources['Plate_E5'])
        self.assertIn('Plate_E5', end.latched)
        self.assertIn('Plate_E5', lv.active_sources(end))
        moved = end._replace(boxes=lv.initial().boxes)     # Box_E back in E3, off the plate
        self.assertNotIn('Plate_E5', lv.active_sources(moved), 'control: the plate is up')
        self.assertIn('Plate_E5', set(lv.active_sources(moved)) | moved.latched, 'latched: the lock stays powered')
        nl = night_level(self.raw)
        night_start = nl.initial()._replace(latched=frozenset({'Plate_E5'}))
        self.assertNotIn('Plate_E5', nl.active_sources(night_start))
        for label in SOLUTION:
            night_start = next(ns for mv, ns in nl.moves(night_start) if solve.format_move(mv) == label)
            self.assertIn('Plate_E5', night_start.latched, label)


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('--zone-reset', action='store_true')
    parser.add_argument('--forbid', action='append', default=[])
    parser.add_argument('--max-solutions', type=int, default=5)
    args = parser.parse_args(argv)
    level = night_level(load(), args.zone_reset)
    result = analyze(level, args.max_solutions)
    solve.report(result)
    for spec in args.forbid:
        print(f'--forbid {spec}:')
        solve.report(analyze(level, args.max_solutions, None, spec))
    return 0 if result['solvable'] else 3


if __name__ == '__main__':
    sys.exit(main())
