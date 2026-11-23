"""Chapter 5 zone E (pyramid court; Documentation/GDD/c5/zones/Zone_E_v0.1.md): solver proof.

Goal of the zone: Box_E rests on Plate_E5 in the pyramid chamber (which powers the north lock Socket_N2_N) **and** the
player is back in the gallery E1, i.e. `solve.py ... --zone E --zone-goal Room_E1 --zone-goal-plate Plate_E5`. The box
spots live in the chapter sidecar levels/Level_C5_Monument.solver.json (Box_E).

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
SIDECAR = os.path.join(SOLVER, 'levels', 'Level_C5_Monument.solver.json')


def zone_level(zone_reset=False):
    scope = dict(zone='E', goal='Room_E1', exits=[], powered=[], unpowered=[], assume_links=[], assume_cuts=[],
                 assume_beams=[], goal_poses=[], goal_light=[], goal_plates=['Plate_E5'])
    return Level(LEVEL, sidecar=SIDECAR, zone_scope=scope, zone_reset=zone_reset)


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
