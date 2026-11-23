"""Chapter 5 zone E (pyramid court; Documentation/GDD/c5/zones/Zone_E_v0.1.md): solver proof.

Goal of the zone (no CLI flag exists for "a plate is pressed", see the zone doc): Box_E rests on Plate_E5 in the
pyramid chamber (which powers the north lock Socket_N2_N) **and** the player is back in the gallery E1. The search is
`--zone E` with goal room E1 and this extra predicate. The box needs spot data the level JSON does not carry; it lives
in E_SIDECAR below (Ch5 sidecar format, see levels/Sandbox_Scale_02.solver.json) until the lead decides where the
chapter-5 sidecar goes.

Run as a script for the full report (same output format as solve.py):
  /opt/miniconda3/bin/python3 Tools/LevelSolver/tests/test_c5_zone_e.py [--zone-reset] [--forbid SPEC ...]
"""
import argparse
import os
import sys
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
SOLVER = os.path.dirname(HERE)
ROOT = os.path.dirname(os.path.dirname(SOLVER))
sys.path.insert(0, SOLVER)

import solve  # noqa: E402
from solve import Level, analyze  # noqa: E402

LEVEL = os.path.join(ROOT, 'Assets', '_Project', 'Data', 'Levels', 'Level_C5_Monument.json')
H = 0.3  # half of Box_E (0.6 m)

# Spot centres are room-relative in the authored (x1) frame; `via` pins an arrival spot to the door it comes through.
# The runtime clamps an arriving box into the door's 0.05 .. 0.95 m exit box; when the player follows, the ch2 auto-nudge
# (DoorTraversalController, up to 1.5 m) moves it clear. The solver has no nudge (a box in the exit box blocks the player
# for good), so arrival spots are written where the box rests *after* the nudge: 1.3 m inside the inner face, just
# clear of the exit box. Only E5_plate (nobody follows the box into the chamber) is at the un-nudged 0.6 m.
E_SIDECAR = {
    'boxSpots': {
        'Box_E': {
            'start': 'E3_start',
            'spots': {
                'E3_start': {'room': 'Room_E3', 'center': [-1.5, H, 0.5]},
                'E3_in': {'room': 'Room_E3', 'center': [0.0, H, 2.7], 'via': ['Socket_E3_R']},
                'E4_inR': {'room': 'Room_E4', 'center': [-2.7, H, -1.5], 'via': ['Socket_E4_R']},
                'E4_inN': {'room': 'Room_E4', 'center': [0.0, H, 2.7], 'via': ['Socket_E4_N']},
                'E4_mid': {'room': 'Room_E4', 'center': [0.0, H, -1.5]},
                'E2_inS': {'room': 'Room_E2', 'center': [0.0, H, -2.7], 'via': ['Socket_E2_S']},
                'E2_inW': {'room': 'Room_E2', 'center': [-2.7, H, 0.0], 'via': ['Socket_E2_W']},
                'E1_in': {'room': 'Room_E1', 'center': [8.7, H, 0.0], 'via': ['Socket_E1_E']},
                'E5_plate': {'room': 'Room_E5', 'center': [-4.4, H, 0.0], 'via': ['Socket_E5_W'], 'plates': ['Plate_E5']},
            },
        },
    },
}


def zone_level(zone_reset=False):
    scope = dict(zone='E', goal='Room_E1', exits=[], powered=[], unpowered=[], assume_links=[], assume_cuts=[],
                 assume_beams=[], goal_poses=[], goal_light=[])
    level = Level(LEVEL, sidecar=E_SIDECAR, zone_scope=scope, zone_reset=zone_reset)
    in_room = level.is_goal
    i = level.box_ids.index('Box_E')
    level.is_goal = lambda s: s.boxes[i] == 'E5_plate' and in_room(s)
    return level


class ZoneETests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.level = zone_level()
        cls.base = analyze(cls.level, max_solutions=20)

    def test_solvable_without_dead_states(self):
        r = self.base
        self.assertTrue(r['solvable'])
        self.assertEqual(r['dead_state_count'], 0, r['death_frontier'])

    def test_main_solution_uses_every_mechanic(self):
        verbs = {m.split()[0] for sol in self.base['solutions'] for m in sol}
        self.assertTrue({'scale', 'connect', 'box-via'} <= verbs, verbs)
        moves = ' '.join(self.base['solutions'][0])
        self.assertIn('scale E2 ->Half', moves)      # the ride-up in pavilion 1
        self.assertIn('scale E3 ->Double', moves)    # enlarge pavilion 2 so its small door is yours
        self.assertIn('scale E4 ->Half', moves)      # shrink pavilion 3 so its door matches the chamber's

    def test_power_target(self):
        plates = {f['plate']['id']: f['plate']['powers'] for r in self.level.raw['rooms'] for f in r.get('fixtures', [])
                  if f.get('plate')}
        self.assertEqual(plates, {'Plate_E5': ['Socket_N2_N']})

    def assert_unsolvable(self, spec):
        r = analyze(self.level, max_solutions=0, forbid=spec)
        self.assertFalse(r['solvable'], f'--forbid {spec} still solvable')

    def test_every_mechanic_is_needed(self):
        for spec in ('scale', 'connect', 'box', 'scale:E2', 'scale:E3:Double', 'scale:E4:Half', 'box-via:E3_R'):
            with self.subTest(spec=spec):
                self.assert_unsolvable(spec)

    def test_double_in_e2_and_e4_is_a_distractor(self):
        for spec in ('scale:E2:Double', 'scale:E4:Double', 'scale:E3:Half'):
            with self.subTest(spec=spec):
                self.assertTrue(analyze(self.level, max_solutions=0, forbid=spec)['solvable'])


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('--zone-reset', action='store_true')
    parser.add_argument('--forbid', action='append', default=[])
    parser.add_argument('--max-solutions', type=int, default=5)
    args = parser.parse_args(argv)
    level = zone_level(args.zone_reset)
    result = analyze(level, args.max_solutions)
    solve.report(result)
    ok = result['solvable']
    for spec in args.forbid:
        other = analyze(level, args.max_solutions, None, spec)
        print(f'--forbid {spec}:')
        solve.report(other)
    return 0 if ok else 3


if __name__ == '__main__':
    sys.exit(main())
