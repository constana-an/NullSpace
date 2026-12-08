"""Chapter 5 zone D (Documentation/GDD/c5/zones/Zone_D_v0.1.md): the crypt's light-rule bridge x the crypt stone.

Main solution (2 mirror turns, the stone through the chute, the stone pushed aside), every mechanic necessary, the
stone's shadow really cuts the only bridge, no dead state, and the per-hour geometry the doc quotes (light directions,
lit strip, jump gaps) stays true. Runs in well under a minute."""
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
SIDECAR = os.path.join(SOLVER, 'levels', 'Level_C5_Monument.solver.json')
SLIT = (-5.0, -4.2)                              # 0.8 m wide, 4.75 m deep (user 2026-11-24)
STONE_AT_SLIT = (((-4.6, -15.3, 8.0), 1.4),)     # world centre / size of Box_D on 'slit_head'
# The three hours of the stepped design, now yaws of the continuous mirror (yawRange [130, 230], initial SE)
SE, SW, S = 135.0, 225.0, 177.5

_CACHE = {}


def level_json():
    with open(LEVEL) as f:
        return json.load(f)


def sidecar():
    with open(SIDECAR) as f:
        return json.load(f)


def zone_d(side=None, light_goal=True):
    key = json.dumps(side, sort_keys=True) if side else None, light_goal
    if key not in _CACHE:
        scope = dict(zone='D', goal=None, exits=['Socket_D1_N'], powered=[], unpowered=[], assume_links=[],
                     assume_cuts=[], assume_beams=[], goal_poses=[], goal_light=['D3_Sensor'] if light_goal else [])
        _CACHE[key] = Level(level_json(), sidecar=side or sidecar(), zone_scope=scope)
    return _CACHE[key]


def surface(level):
    return next(s for s in level.raw['shadowSurfaces'] if s['id'] == 'S_D')


def components(level, yaw, boxes=()):
    """(lit cells reachable from the near bank edge, lit cells joined to the slit head, cell centres X, Z)."""
    from scipy import ndimage
    area, _, _, solid = level.ch5.surface_solid_at(surface(level), yaw, boxes)
    g = solid.reshape(area.nz, area.nx)
    xs = area.x0 + (np.arange(area.nx) + .5) * area.cell
    zs = area.z0 + (np.arange(area.nz) + .5) * area.cell
    lab, _ = ndimage.label(g)
    near = set(np.unique(lab[0, :])) - {0}                                  # row at zMin touches the near bank
    far = set(np.unique(lab[-1, (xs > SLIT[0]) & (xs < SLIT[1])])) - {0}    # row at zMax inside the slit
    Z, X = np.meshgrid(zs, xs, indexing='ij')
    return np.isin(lab, list(near)), np.isin(lab, list(far)), X, Z


class ZoneDSolutionTests(unittest.TestCase):
    def test_main_solution(self):
        r = analyze(zone_d())
        self.assertTrue(r['solvable'])
        self.assertEqual(r['shortest_length'], 7)
        self.assertEqual(r['shortest_solution_count'], 2)      # push the stone west or east of the slit
        self.assertEqual(r['dead_state_count'], 0)
        for sol in r['solutions']:
            # one grab from the SE window (middle 150) to the slit window (middle 177.5)
            self.assertEqual(sol[:4], ['mirror M_D 150.00->177.50 @Crank_D_Near',
                                       'traverse D2_N->D3_S', 'box-via Box_D D3_E->D2_H', 'traverse D3_S->D2_N'])
            self.assertIn(sol[4], ('box Box_D slit_head->aside_w', 'box Box_D slit_head->aside_e'))
            self.assertEqual(sol[-1], 'traverse D1_N->H1_D')

    def test_each_mechanic_is_necessary(self):
        level = zone_d()
        for spec in ('mirror', 'mirror:M_D', 'box', 'box:Box_D', 'box-via:Socket_D2_H'):
            with self.subTest(forbid=spec):
                self.assertFalse(analyze(level, max_solutions=0, forbid=spec)['solvable'])

    def test_the_stone_must_be_moved_off_the_strip(self):
        """Without a spot beside the slit the stone stays on the strip's head and the way back is cut."""
        side = sidecar()
        for spot in ('aside_w', 'aside_e'):
            side['boxSpots']['Box_D']['spots'].pop(spot)
        r = analyze(zone_d(side), max_solutions=0)
        self.assertFalse(r['solvable'])
        # ... while lighting the sensor alone is still possible (the player is stranded on the far bank)
        r = analyze(zone_d(side, light_goal=False), max_solutions=0)
        self.assertTrue(r['solvable'])

    def test_sensor_powers_the_north_lock(self):
        lvl = level_json()
        d3 = next(r for r in lvl['rooms'] if r['roomId'] == 'Room_D3')
        sensor = next(f for f in d3['fixtures'] if f['id'] == 'D3_Sensor')
        # + the well's shortcut (playtest 2026-12-07): both ends unpowered until the sensor is lit, then latched
        self.assertEqual(sensor['powers'], ['Socket_N3_N', 'Socket_D1_LiftB', 'Socket_D1_LiftT'])
        self.assertTrue(sensor.get('latch'))
        d1 = next(r for r in lvl['rooms'] if r['roomId'] == 'Room_D1')
        lifts = {d['socketId']: d for d in d1['doors'] if d['socketId'].startswith('Socket_D1_Lift')}
        self.assertEqual(sorted(lifts), ['Socket_D1_LiftB', 'Socket_D1_LiftT'])
        for d in lifts.values():
            self.assertIs(d.get('powered'), False)
            self.assertEqual(d.get('passes'), 'PlayerOnly')
        level = zone_d()
        st = level.initial()
        self.assertFalse(level.goal_light <= level.light_reached(st))     # the stone shades it at the start


class ZoneDGeometryTests(unittest.TestCase):
    def test_light_per_hour(self):
        level = zone_d()
        expected = {SE: (0.748, -0.237, -0.620), SW: (-0.778, -0.301, -0.552), S: (0.001, -0.219, -0.976)}
        for yaw, want in expected.items():
            light = level.ch5.light_at(surface(level), yaw)
            np.testing.assert_allclose(light, want, atol=2e-3)
            self.assertLess(light[1], -0.2)                     # check_ch5: the light must fall onto the surface

    def test_only_the_slit_hour_crosses(self):
        level = zone_d()
        for yaw in (SE, SW, S):
            near, far, X, Z = components(level, yaw)
            self.assertEqual(bool((near & far).any()), yaw == S, yaw)

    def test_windows(self):
        """Continuous (0.25 deg scan, support model): the far bank is joined in one window around S, 14.5 degrees wide
        (user 2026-11-24: 10-15, the 0.8 m slit is a 4.75 m passage); the stone on the slit head cuts it there."""
        level = zone_d()
        ws = level.ch5.mirror_windows('M_D')
        far = [w for w in ws if any('D2_FarBank' in (a, b) for _, a, b in w.links[0])]
        self.assertEqual([(w.lo, w.hi) for w in far], [(170.25, 184.75)])
        configs = level.ch5.mirror_box_configs('M_D')
        slit = configs.index(STONE_AT_SLIT)
        self.assertFalse(any('D2_FarBank' in (a, b) for _, a, b in far[0].links[slit]), 'the stone on the slit head cuts it')
        # 2026-12-07 moon well: the night bridge window [206.25, 221] leaves a 2.75 degree remnant [221.25, 224] (index 4)
        # whose day and night links are within its neighbour's, so the solver never offers it
        ws = level.ch5.mirror_windows('M_D')
        self.assertEqual(level.ch5.dominated_windows('M_D'), frozenset({4}))
        self.assertEqual((ws[4].lo, ws[4].hi), (221.25, 224.0))

    def test_wrong_hours_leave_an_unjumpable_gap(self):
        """Hours 0 / 1 light a lot of the near half; nothing near-connected comes within 4.5 m of the slit head."""
        level = zone_d()
        for yaw in (SE, SW):
            near, far, X, Z = components(level, yaw)
            fx = np.concatenate([X[far], np.linspace(SLIT[0] + .35, SLIT[1] - .35, 5)])
            fz = np.concatenate([Z[far], np.full(5, 7.0)])
            nx, nz = X[near], Z[near]
            gap = math.sqrt(min(((nx - x) ** 2 + (nz - z) ** 2).min() for x, z in zip(fx, fz)))
            self.assertGreater(gap, 6.0, yaw)

    def test_stone_shadow_cuts_the_strip_by_more_than_a_jump(self):
        level = zone_d()
        near, far, X, Z = components(level, S, STONE_AT_SLIT)
        self.assertFalse(far.any())
        self.assertLess(Z[near].max(), 7.0 - 4.5 - 1.0)        # the lit strip stops > 5.5 m short of the far bank
        near, far, X, Z = components(level, S)
        strip = X[near]
        width = strip.max() - strip.min() + 0.0625     # whole cells only: the 0.8 m slit lights a ~0.7 m strip
        self.assertTrue(0.6 <= width <= 0.8, width)

    def test_stone_blocks_the_d3_ray_and_leaves_with_its_centre_first(self):
        """The ray lands under the stone; pushed east, the stone's centre crosses the chute plane (x 3.125) before its
        west face clears the ray, so it cannot rest in D3 with the sensor lit."""
        lvl = level_json()
        d3 = next(r for r in lvl['rooms'] if r['roomId'] == 'Room_D3')
        box = next(o for o in lvl['objects'] if o['id'] == 'Box_D')
        ap = d3['apertures'][0]
        sun = np.array([lvl['sun']['direction'][k] for k in 'xyz'])
        sun /= np.linalg.norm(sun)
        origin = np.array([ap['offset'], 4.125, ap['offsetZ']])
        hit = origin + sun * (origin[1] / -sun[1])
        sensor = next(f for f in d3['fixtures'] if f['id'] == 'D3_Sensor')['center']
        self.assertAlmostEqual(hit[0], sensor['x'], places=3)
        self.assertAlmostEqual(hit[2], sensor['z'], places=3)
        size, x_c = box['size'], box['position']['x']
        top = origin + sun * ((origin[1] - size) / -sun[1])     # ray at the stone's top face
        self.assertTrue(x_c - size / 2 < top[0] < x_c + size / 2)
        transfer = 3.125 - x_c
        clears = max(hit[0], top[0]) - (x_c - size / 2)
        self.assertLess(transfer, clears)


if __name__ == '__main__':
    unittest.main()
