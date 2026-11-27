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
WNW, N, NE = -80.0, 3.0, 50.0     # the stepped design's hours, now yaws of the continuous mirror (yawRange [-80, 64])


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


def solid_cells(level, sid, yaw):
    """Solid cells of a surface at a mirror yaw, as N5-local (x, z) centres."""
    area, _, _, solid = level.ch5.surface_solid_at(surface(level, sid), yaw)
    g = solid.reshape(area.nz, area.nx)
    xs = area.x0 + (np.arange(area.nx) + .5) * area.cell - N5[0]
    zs = area.z0 + (np.arange(area.nz) + .5) * area.cell - N5[2]
    Z, X = np.meshgrid(zs, xs, indexing='ij')
    return g, X, Z


class ZoneNSolutionTests(unittest.TestCase):
    def test_main_solution(self):
        r = analyze(zone_n())
        self.assertTrue(r['solvable'])
        self.assertEqual(r['shortest_length'], 9)
        self.assertEqual(r['dead_state_count'], 0, r['death_frontier'])
        for sol in r['solutions']:
            self.assertEqual(sol[3:6], ['scale N4 ->Half @floor', 'scale N4 ->Double @N4_Ledge',
                                        'traverse N4_N->N5_S'])
            # one grab into the NE window (both bridges). Since the night line the windows are split by the combined
            # day/night signature, so the move lands in one of the sub-windows of the day window [22, 64].
            grabs = [m for m in sol if m.startswith('mirror M_N -74.00->') and m.endswith(' @Crank_N_S')]
            self.assertEqual(len(grabs), 1, sol)
            self.assertTrue(22.0 <= float(grabs[0].split('->')[1].split()[0]) <= 64.0, grabs)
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
        expected = {WNW: (-0.911, -0.249, 0.329), N: (-0.009, -0.342, 0.940), NE: (0.624, -0.246, 0.742)}
        for sid in ('S_NL', 'S_NN'):
            for yaw, want in expected.items():
                light = level.ch5.light_at(surface(level, sid), yaw)
                np.testing.assert_allclose(light, want, atol=2e-3)
                self.assertLess(light[1], -0.2)                  # check_ch5: the light falls onto the surface

    def test_which_hour_joins_what(self):
        level = zone_n()
        reach = level.ch5.shadow_platform_reach_at
        for yaw, south, north in ((WNW, False, False), (N, True, False), (NE, True, True), (64.0, True, True)):   # support model: a sliver holds to the stop
            with self.subTest(yaw=yaw):
                self.assertEqual('N5_Base' in reach('S_NL', yaw, 'N5_LandingS'), south)
                self.assertEqual('N5_Gallery' in reach('S_NN', yaw, 'N5_Top'), north)

    def test_windows(self):
        """Continuous (0.25 deg scan, support model): one window of >= 5 deg where both bridges hold. With thin strips
        walkable (user 2026-11-24) the south strip's last sliver lasts to the 64 deg stop, so the window ends there; the
        body model alone (a 0.35 m disc on light) holds both in [41.5, 62.25], where the robots aim (middle 51.75)."""
        level = zone_n()
        # Day projection of the combined day/night windows (night line, contract §5.2): unchanged by the night line.
        day = level.ch5.time_windows('M_N', 'Day')
        self.assertEqual([(lo, hi) for lo, hi, _ in day], [(-80.0, -67.75), (-67.5, 21.75), (22.0, 64.0)])
        ne = [w for w in level.ch5.mirror_windows('M_N') if 22.0 <= w.lo and w.hi <= 64.0]
        self.assertEqual((min(w.body[0] for w in ne if w.body), max(w.body[1] for w in ne if w.body)), (41.5, 62.25))
        both = [k for k, (lo, hi, links) in enumerate(day)
                if {('S_NL', 'N5_Base', 'N5_LandingS'), ('S_NN', 'N5_Gallery', 'N5_Top')} <= set(links[0])]
        self.assertEqual(both, [2])
        self.assertEqual(level.ch5.dominated_windows('M_N'), frozenset())

    def test_strip_widths(self):
        """N: the straight 2.6 m strip; NE: the slanted one is narrower but walkable (> 1.25 m across the light)."""
        level = zone_n()
        for yaw, lo, hi in ((N, 2.45, 2.65), (NE, 1.25, 1.45)):
            g, X, Z = solid_cells(level, 'S_NL', yaw)
            row = g[(np.abs(Z - (-10.5)) < 0.04)].reshape(-1)       # a row across the moat's middle
            xs = X[np.abs(Z - (-10.5)) < 0.04][row]
            width = (xs.max() - xs.min() + 0.0625) * (math.cos(math.atan(0.84)) if yaw == NE else 1.0)
            self.assertTrue(lo <= width <= hi, (yaw, width))

    def test_n_hour_shadow_misses_the_gallery_by_more_than_a_jump(self):
        level = zone_n()
        g, X, Z = solid_cells(level, 'S_NN', N)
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
