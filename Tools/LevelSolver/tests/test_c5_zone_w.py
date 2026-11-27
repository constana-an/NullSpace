"""Zone W of Level_C5_Monument (Documentation/GDD/c5/zones/Zone_W_v0.1.md): anamorph x ROTATE in the library.
Pins the geometry the design relies on (3 m terraces nobody can climb, a timed bridge over a > 4.5 m well within the
10 m run budget, the cube's skylight lighting Sensor_W4 only in pose X- through the revealed hatch), the zone solve
(exit home through the shortcut with the sensor lit, no dead states) and that every figure and the rotation are needed.
Runtime about one minute (the zone search is ~300 states; each forbid re-explores)."""
from pathlib import Path
import sys
import unittest

import numpy as np

SOLVER = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(SOLVER))
import gen_c5_monument as GEN  # noqa: E402
from beam_model import BeamModel, BeamWorld, trace  # noqa: E402
from physical_model import LevelModel  # noqa: E402
from pose24 import turn  # noqa: E402
from solve import Level, analyze  # noqa: E402

FIGURES = ('F_W1', 'F_W2', 'F_W3', 'F_W4', 'F_W5')


def scope(**kw):
    s = dict(zone='W', goal=None, exits=['Socket_W1_E'], powered=[], unpowered=[], assume_links=[], assume_cuts=[],
             assume_beams=[], goal_poses=[], goal_light=['Sensor_W4'])
    s.update(kw)
    return s


class ZoneWTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.level = GEN.build()
        cls.rooms = {r['roomId']: r for r in cls.level['rooms']}
        cls.figures = {f['id']: f for f in cls.level['figures']}
        cls.solver = Level(cls.level, zone_scope=scope())
        cls.result = analyze(cls.solver)

    # ---------------------------------------------------------------- data

    def test_generator_self_check_and_json_in_sync(self):
        self.assertEqual(GEN.self_check(self.level), [])
        self.assertFalse(any(k.startswith('W2_Stub') for k in GEN.STUBS))

    def test_interface_rooms_unchanged(self):
        expect = {'Room_W1': ((-28, 0, 0), (20, 7, 9)), 'Room_W2': ((-80, 0, 0), (80, 16, 30)),
                  'Room_W3': ((-126, 12, 0), (8, 8, 8)), 'Room_W4': ((-126, 12, -9), (6, 4, 6))}
        for rid, (pos, size) in expect.items():
            r = self.rooms[rid]
            self.assertEqual(tuple(r['position'][k] for k in 'xyz'), pos, rid)
            self.assertEqual(tuple(r['size'][k] for k in 'xyz'), size, rid)
        w2w = next(d for d in self.rooms['Room_W2']['doors'] if d['socketId'] == 'Socket_W2_W')
        self.assertEqual(w2w.get('elevation'), 12.0)

    def test_terraces_are_three_metre_steps(self):
        tops = {f['id']: f['center']['y'] + f['size']['y'] / 2 for f in self.rooms['Room_W2']['fixtures']}
        self.assertEqual(tops['W2_TerraceS1'], 3)
        self.assertEqual(tops['W2_TerraceN2'], 6)
        self.assertEqual(tops['W2_TerraceS3'], 9)
        self.assertEqual(tops['W2_TerraceN4'], 12)
        self.assertEqual(tops['W2_LandingW'], 12)

    def test_timed_bridge_spans_an_unjumpable_well_within_the_run_budget(self):
        f = self.figures['F_W4']
        self.assertTrue(f['timed'])
        a, b, eye = (np.array([f[k][c] for c in 'xyz']) for k in ('from', 'to', 'eye'))
        self.assertGreater(np.linalg.norm((b - a)[[0, 2]]), 4.5)                 # not jumpable even with a run-up
        rise = b[1] - a[1]
        self.assertLess(np.degrees(np.arctan2(rise, np.linalg.norm((b - a)[[0, 2]]))), 45)  # maxSlopeAngle
        run = np.linalg.norm((a - eye)[[0, 2]]) + np.linalg.norm((b - a)[[0, 2]])
        self.assertLessEqual(run, 4.0 * 2.5 - 1.0)                                # >= 1 m of slack in the 10 m budget
        pit = next(p for p in self.level['pits'] if p['id'] == f['pit'])
        self.assertEqual(pit['roomId'], 'Room_W2')
        for fid in ('F_W1', 'F_W2', 'F_W3', 'F_W5'):
            self.assertFalse(self.figures[fid].get('timed', False), fid)

    def test_pose_figure_and_concealed_hatch(self):
        f = self.figures['F_W5']
        self.assertEqual(f['pose'], {'roomId': 'Room_W3', 'pose': turn(0, 'X', -1)})
        w3s = next(d for d in self.rooms['Room_W3']['doors'] if d['socketId'] == 'Socket_W3_S')
        self.assertTrue(w3s['concealed'])

    def test_sensor_powers_the_north_lock(self):
        sensor = next(f for f in self.rooms['Room_W4']['fixtures'] if f['type'] == 'Sensor')
        self.assertIn('Socket_N1_N', sensor['powers'])

    def test_skylight_lights_the_sensor_only_in_pose_x_minus_through_the_hatch(self):
        m = LevelModel(self.level)
        beams = BeamModel(m, lambda placements: [])
        idx = {r.rid: i for i, r in enumerate(m.rooms)}
        edges = {tuple(sorted((c['a'], c['b']))) for c in self.level['connections']}
        partners = {a: b for e in edges for a, b in (e, e[::-1])}
        lit_poses = []
        for pose in range(24):
            poses = [r.pose for r in m.rooms]
            poses[idx['Room_W3']] = pose
            geo, doors, sensors, apertures = beams.geometry(tuple(poses))
            world = BeamWorld(geo, doors, partners, sensors, set())
            for rid, aid, origin in apertures:
                t = trace(origin, beams.sun, world)
                if t.lit_sensor == 'Sensor_W4':
                    lit_poses.append(pose)
                    self.assertEqual(t.passed, ('Socket_W3_S', 'Socket_W4_N'))
        self.assertEqual(lit_poses, [turn(0, 'X', -1)])

    # ---------------------------------------------------------------- solver

    def test_zone_solve(self):
        r = self.result
        self.assertTrue(r['solvable'])
        self.assertEqual(r['shortest_length'], 10)
        self.assertEqual(r['dead_state_count'], 0)
        self.assertEqual(r['solutions'], [[
            'reveal F_W1', 'reveal F_W2', 'reveal F_W3', 'reveal-cross F_W4 ->W2_LandingW', 'traverse W2_W->W3_E',
            'rotate W3 X- @Wall_South', 'reveal F_W5', 'traverse W3_S->W4_N', 'traverse W4_E->W1_S',
            'traverse W1_E->H1_W']])

    def test_every_figure_and_the_rotation_are_needed(self):
        for spec in ('reveal', 'rotate') + tuple(f'reveal:{f}' for f in FIGURES):
            self.assertFalse(analyze(self.solver, 0, forbid=spec)['solvable'], spec)

    def test_latch_makes_the_hatch_drop_optional(self):
        """Night line (contract §4.4, Q2): Sensor_W4 latches, so after lighting it in pose X- the player may turn the
        cube back and leave through W3_E instead of dropping through W3_S (the loosening the contract names). The
        shortest day solution is unchanged (test_zone_solve)."""
        self.assertTrue(analyze(self.solver, 0, forbid='traverse:W3_S')['solvable'])


if __name__ == '__main__':
    unittest.main()
