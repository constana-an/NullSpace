"""ch5_geometry.py: the Python port of ShadowBridgeMath / ShadowGrid / RoomScaleMath, and the shared C# <-> Python
fixture (tests/fixtures/shadow_bridge_cases.json, also read by Assets/_Project/Tests/EditMode/
ShadowBridgeCrossValidationTests.cs)."""
import json
import os
import sys
import unittest

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
sys.path.insert(0, HERE)

import ch5_geometry as G  # noqa: E402
import gen_shadow_bridge_cases as fixture  # noqa: E402


class FixtureTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        with open(fixture.OUT) as f:
            cls.text = f.read()
        cls.cases = json.loads(cls.text)['cases']

    def test_fixture_is_up_to_date(self):
        self.assertEqual(json.dumps(fixture.generate(), indent=1) + '\n', self.text,
                         'rerun python3 Tools/LevelSolver/tests/gen_shadow_bridge_cases.py')

    def test_fixture_covers_both_rules_and_certain_cases(self):
        self.assertTrue(any(c['lightIsSolid'] for c in self.cases))
        self.assertTrue(any(not c['lightIsSolid'] for c in self.cases))
        self.assertTrue(any(not c['uncertain'] for c in self.cases))
        self.assertTrue(all(r['robust'] for c in self.cases for r in c['reach']))

    def test_consumer_logic_like_the_csharp_test(self):
        """Replays exactly what ShadowBridgeCrossValidationTests does, on the Python side."""
        for c in self.cases:
            plats = [(p['id'], G.Rect(p['x'], p['z'], p['width'], p['depth'])) for p in c['platforms']]
            a = c['area']
            area = G.ShadowGrid(a['xMin'], a['zMin'], a['xMax'], a['zMax'], G.CELL_SIZE, plats)
            self.assertEqual((area.nx, area.nz), (c['nx'], c['nz']))
            sun = np.array([c['sun'][k] for k in 'xyz'])
            light = G.step_light(sun, c['tilt'], c['yaw'])
            for k in 'xyz':
                self.assertAlmostEqual(light['xyz'.index(k)], c['expectedLight'][k], places=5)
            shadows = [G.box_shadow([k['center'][q] for q in 'xyz'], [k['size'][q] for q in 'xyz'], light, c['surfaceY'])
                       for k in c['casters']]
            solid = G.solid_cells(area, shadows, c['lightIsSolid'])
            expected = np.zeros(c['nx'] * c['nz'], bool)
            for r in c['rects']:
                for j in range(r['y'], r['y'] + r['h']):
                    expected[r['x'] + j * c['nx']: r['x'] + r['w'] + j * c['nx']] = True
            self.assertTrue(np.array_equal(solid, expected), c['name'])
            self.assertEqual(int(solid.sum()), c['solidCount'])
            self.assertEqual([tuple(x) for x in G.merge_rects(solid, area.nx, area.nz)],
                             [(r['x'], r['y'], r['w'], r['h']) for r in c['rects']])
            b = c['bounds']
            foot = G.ShadowGrid(b['xMin'], b['zMin'], b['xMax'], b['zMax'], G.CELL_SIZE, plats)
            reach = G.Reach(foot, G.map_cells(area, solid, foot), c['radius'])
            for r in c['reach']:
                self.assertEqual(sorted(reach.platforms((r['start']['x'], r['start']['y']))), r['platforms'], c['name'])

    def test_hall_matches_the_csharp_sandbox_test(self):
        """ShadowBridgeRuntimeTests.SandboxEachStepOpensExactlyTheIntendedCrossing (Sandbox_Shadow_01 hall)."""
        by = {c['name']: c for c in self.cases}
        near, island = 0, 1
        self.assertEqual(by['hall_step0']['reach'][near]['platforms'], ['Bank_Near'])
        self.assertEqual(by['hall_step0']['reach'][island]['platforms'], ['Bank_Far', 'Island'])
        for step in (1, 2):
            self.assertEqual(by[f'hall_step{step}']['reach'][island]['platforms'], ['Island'])
        self.assertEqual(by['hall_step3']['reach'][near]['platforms'], ['Bank_Near', 'Island'])
        self.assertEqual([by[f'hall_step{i}']['solidCount'] for i in range(4)], [8312, 9000, 9000, 8083])


class MathTests(unittest.TestCase):
    def test_step_light_reflects_about_the_mirror_normal(self):
        sun = np.array([0.0, -1.0, 0.0])
        n = G.mirror_normal(25.67, 37.5)
        light = G.step_light(sun, 25.67, 37.5)
        self.assertAlmostEqual(float(np.linalg.norm(light)), 1.0, places=6)
        self.assertTrue(np.allclose(light, sun - 2 * np.dot(sun, n) * n, atol=1e-6))
        self.assertLess(light[1], -0.2)

    def test_shadow_polygon(self):
        light = np.array([0.0, -1.0, 0.0])
        poly = G.box_shadow((0, 5, 0), (2, 2, 2), light, 0)
        self.assertEqual(len(poly), 4)
        self.assertTrue(G.inside(poly, (0.9, -0.9)))
        self.assertFalse(G.inside(poly, (1.1, 0)))
        self.assertEqual(G.box_shadow((0, -5, 0), (2, 2, 2), light, 0), [])   # entirely below the plane
        with self.assertRaises(ValueError):
            G.box_shadow((0, 5, 0), (1, 1, 1), np.array([0.0, 0.0, 1.0]), 0)

    def test_convex_hull_drops_interior_and_collinear_points(self):
        hull = G.convex_hull([(0, 0), (1, 0), (2, 0), (2, 2), (0, 2), (1, 1)])
        self.assertEqual(len(hull), 4)

    def test_grid_platforms_first_match_and_half_open(self):
        grid = G.ShadowGrid(0, 0, 2, 1, 0.5, [('A', G.Rect(0, 0, 1, 1)), ('B', G.Rect(0.5, 0, 1.5, 1))])
        self.assertEqual((grid.nx, grid.nz), (4, 2))
        self.assertEqual(grid.platform_at((0.75, 0.25)), 'A')
        self.assertEqual(grid.platform_at((1.0, 0.25)), 'B')     # A's xMax is open
        self.assertEqual(int(grid.is_chasm.sum()), 0)

    def test_scale_math(self):
        self.assertEqual([G.factor(lv) for lv in ('Half', 'One', 'Double')], [0.5, 1.0, 2.0])
        self.assertIsNone(G.parse_level('Triple'))
        self.assertEqual(G.parse_level('half'), 'Half')
        self.assertTrue(G.openings_match((1.1, 1.1), (1.14, 1.06)))
        self.assertFalse(G.openings_match((1.1, 1.1), (1.2, 1.1)))
        self.assertTrue(np.allclose(G.carry((0, 0, 0), (2, 1.9, 2), 0.5), (1, 0.95, 1)))
        lo, hi = G.scale_bounds(np.array([-4.25, -0.25, -4.25]), np.array([4.25, 4.25, 4.25]), np.zeros(3), 2.0)
        self.assertTrue(np.allclose(lo, (-8.5, -0.5, -8.5)) and np.allclose(hi, (8.5, 8.5, 8.5)))


if __name__ == '__main__':
    unittest.main()


class ThinStripTests(unittest.TestCase):
    """The solver side of PlayMode ThinShadowStripPlayTests (same strips over the Sandbox_Shadow_02 chasm, same
    answers): the support model holds the player on any shadow within SUPPORT_RADIUS of the body axis; the body model
    (a 0.35 m disc entirely on shadow) would refuse every one of these."""

    X, EDGE, END = 7.03125, -6.0, -2.0           # a cell centre: the one-cell strip is exactly one mask cell

    def reach(self, strips, support=G.SUPPORT_RADIUS):
        grid = G.ShadowGrid(-10, -16, 10, 16, G.CELL_SIZE, [('Bank_Near', G.Rect(-10, -16, 20, 10))])
        solid = np.zeros(grid.nx * grid.nz, bool)
        for x, width, z0, z1 in strips:
            for j in range(grid.nz):
                for i in range(grid.nx):
                    cx, cz = grid.center_of(i, j)
                    if abs(cx - x) < width / 2 and z0 < cz < z1 and grid.is_chasm[i + j * grid.nx]:
                        solid[i + j * grid.nx] = True
        return G.Reach(grid, solid, support=support)

    def across(self, line, strips, support=G.SUPPORT_RADIUS):
        return self.reach(strips, support).connected((line, -8.0), (line, -2.6))

    def test_support_radius_matches_the_playmode_test(self):
        self.assertEqual(G.SUPPORT_RADIUS, 0.34)   # ThinShadowStripPlayTests.SupportRadius

    def test_one_cell_strip(self):
        strip = [(self.X, G.CELL_SIZE, self.EDGE - 0.2, self.END)]
        self.assertTrue(self.across(self.X, strip))
        self.assertFalse(self.across(self.X, strip, support=None), 'body model: too narrow')

    def test_offset_from_the_strip(self):
        strip = [(self.X, G.CELL_SIZE, self.EDGE - 0.2, self.END)]
        self.assertTrue(self.across(self.X + 0.25, strip))
        self.assertFalse(self.across(self.X + 0.45, strip))

    def test_lit_gaps(self):
        """ThinShadowStripPlayTests: 0.6 / 0.8 m gaps walked across, 1.6 m jumped, 2.8 m walked into the pit."""
        self.assertTrue(self.across(self.X, [(self.X, 0.5, self.EDGE - 0.2, -4.3), (self.X, 0.5, -3.7, self.END)]))
        # walking pace carries the player over a 0.8 m lit gap; gaps up to JUMP_GAP between held centres are jumped
        self.assertTrue(self.across(self.X, [(self.X, 0.5, self.EDGE - 0.2, -4.4), (self.X, 0.5, -3.6, self.END)]))
        self.assertTrue(self.across(self.X, [(self.X, 0.5, self.EDGE - 0.2, -4.8), (self.X, 0.5, -3.2, self.END)]))
        # 2.8 m lit gap: held centres 2.12 m apart, beyond the jump the model accepts
        self.assertFalse(self.across(self.X, [(self.X, 0.5, self.EDGE - 0.2, -5.7), (self.X, 0.5, -2.9, self.END)]))
