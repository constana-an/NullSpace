"""Chapter 5 zone N (Documentation/GDD/c5/zones/Zone_N_v0.1.md): the finale.

N4: shrink, jump on the ledge, grow straight to x2 -- the small north door becomes 2.2 m (the sphere's size).
N5: one mirror, three hours; the light-rule south moat (screen with one slit) crosses at N and NE, the sarcophagus'
shadow crosses the north moat to the gallery only at NE; no crank on the cenotaph, so the player must find the hour
both bridges share. The star-hole figure F_N on the cenotaph top reveals the exit N5_N.
The three locks are powered by the wings; the zone is solved with them assumed powered. Runs in a few seconds."""
import json
import math
import os
import sys
import unittest

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
SOLVER = os.path.dirname(HERE)
ROOT = os.path.dirname(os.path.dirname(SOLVER))
sys.path.insert(0, SOLVER)

from solve import Level, analyze  # noqa: E402

LEVEL = os.path.join(ROOT, 'Assets', '_Project', 'Data', 'Levels', 'Level_C5_Monument.json')
LOCKS = ['Socket_N1_N', 'Socket_N2_N', 'Socket_N3_N']
N5 = np.array([0.0, -12.0, 100.0])
GALLERY_X0 = 4.0                         # N5-local west edge of the north-east gallery (z 14 .. 20)
_CACHE = {}


def level_json():
    with open(LEVEL) as f:
        return json.load(f)


def zone_n(powered=True):
    if powered not in _CACHE:
        scope = dict(zone='N', goal=None, exits=[], powered=LOCKS if powered else [], unpowered=[], assume_links=[],
                     assume_cuts=[], assume_beams=[], goal_poses=[], goal_light=[])
        _CACHE[powered] = Level(level_json(), zone_scope=scope)
    return _CACHE[powered]


def surface(level, sid):
    return next(s for s in level.raw['shadowSurfaces'] if s['id'] == sid)


def solid_cells(level, sid, step):
    """Solid cells of a surface at a mirror step, as N5-local (x, z) centres."""
    area, _, _, solid = level.ch5.surface_solid(surface(level, sid), step)
    g = solid.reshape(area.nz, area.nx)
    xs = area.x0 + (np.arange(area.nx) + .5) * area.cell - N5[0]
    zs = area.z0 + (np.arange(area.nz) + .5) * area.cell - N5[2]
    Z, X = np.meshgrid(zs, xs, indexing='ij')
    return g, X, Z


class ZoneNSolutionTests(unittest.TestCase):
    def test_main_solution(self):
        r = analyze(zone_n())
        self.assertTrue(r['solvable'])
        self.assertEqual(r['shortest_length'], 10)
        self.assertEqual(r['dead_state_count'], 0, r['death_frontier'])
        for sol in r['solutions']:
            self.assertEqual(sol[3:6], ['scale N4 ->Half @floor', 'scale N4 ->Double @N4_Ledge',
                                        'traverse N4_N->N5_S'])
            self.assertIn('mirror M_N 1->2 @Crank_N_S', sol)     # the NE hour: both bridges
            self.assertIn('reveal F_N', sol)
            self.assertEqual(sol[-1], 'traverse N5_N->N6_S')

    def test_each_mechanic_is_necessary(self):
        level = zone_n()
        for spec in ('mirror', 'mirror:M_N', 'scale', 'scale:N4', 'scale:N4:Half', 'scale:N4:Double', 'reveal',
                     'reveal:F_N'):
            with self.subTest(forbid=spec):
                self.assertFalse(analyze(level, max_solutions=0, forbid=spec)['solvable'])
        self.assertTrue(analyze(level, max_solutions=0, forbid='scale:N4:One')['solvable'])   # x1/2 -> x2 directly

    def test_the_locks_need_the_wings(self):
        r = analyze(zone_n(powered=False), max_solutions=0)
        self.assertFalse(r['solvable'])
        lvl = level_json()
        doors = {d['socketId']: d for r in lvl['rooms'] for d in r['doors']}
        for sid in LOCKS:
            self.assertIs(doors[sid]['powered'], False, sid)


class ZoneNGeometryTests(unittest.TestCase):
    def test_hours(self):
        level = zone_n()
        expected = {0: (-0.911, -0.249, 0.329), 1: (-0.009, -0.342, 0.940), 2: (0.624, -0.246, 0.742)}
        for sid in ('S_NL', 'S_NN'):
            for step, want in expected.items():
                light = level.ch5.light(surface(level, sid), step)
                np.testing.assert_allclose(light, want, atol=2e-3)
                self.assertLess(light[1], -0.2)                  # check_ch5: the light falls onto the surface

    def test_which_hour_joins_what(self):
        level = zone_n()
        reach = level.ch5.shadow_platform_reach
        for step, south, north in ((0, False, False), (1, True, False), (2, True, True)):
            with self.subTest(step=step):
                self.assertEqual('N5_Base' in reach('S_NL', step, 'N5_LandingS'), south)
                self.assertEqual('N5_Gallery' in reach('S_NN', step, 'N5_Top'), north)

    def test_strip_widths(self):
        """N: the straight 2.6 m strip; NE: the slanted one is narrower but walkable (> 1.25 m across the light)."""
        level = zone_n()
        for step, lo, hi in ((1, 2.45, 2.65), (2, 1.25, 1.45)):
            g, X, Z = solid_cells(level, 'S_NL', step)
            row = g[(np.abs(Z - (-10.5)) < 0.04)].reshape(-1)       # a row across the moat's middle
            xs = X[np.abs(Z - (-10.5)) < 0.04][row]
            width = (xs.max() - xs.min() + 0.0625) * (math.cos(math.atan(0.84)) if step == 2 else 1.0)
            self.assertTrue(lo <= width <= hi, (step, width))

    def test_n_hour_shadow_misses_the_gallery_by_more_than_a_jump(self):
        level = zone_n()
        g, X, Z = solid_cells(level, 'S_NN', 1)
        tip = g & (Z > 13.5)
        self.assertTrue(tip.any())
        self.assertGreater(GALLERY_X0 - X[tip].max(), 4.5)

    def test_n4_small_door_matches_the_sphere_only_at_x2(self):
        lvl = level_json()
        doors = {d['socketId']: d for r in lvl['rooms'] for d in r['doors']}
        small, sphere = doors['Socket_N4_N'], doors['Socket_N5_S']
        self.assertEqual((small['width'], small['height'], small['elevation']), (1.1, 1.1, 1.9))
        self.assertEqual(sphere.get('width', 2.2) / small['width'], 2.0)
        self.assertTrue(doors['Socket_N5_N']['concealed'])


if __name__ == '__main__':
    unittest.main()
