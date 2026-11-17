"""Zone L of Level_C4_School (Documentation/GDD/c4/zones/Zone_L_v0.2.md): no puzzle. Pins that the hall's furniture
keeps clear of the beam, the solved trunk still lights Sensor_LOBBY, the goal (the playground, 2026-11-17) is two moves
with the beam and impossible without it, nothing in L can strand the player, and the playground is reached only
through the porch and fenced too high to climb."""
import json
from pathlib import Path
import sys
import tempfile
import unittest

import numpy as np

SOLVER = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(SOLVER))
import c4_school  # noqa: E402
from c4_school import furniture as F  # noqa: E402
import gen_c4_school as GEN  # noqa: E402
import trace_c4_school as TR  # noqa: E402
from solve import Level, analyze  # noqa: E402

L_ROOMS = ('Room_LOBBY', 'Room_101', 'Room_102', 'Room_103', 'Room_G1', 'Room_GATE')


def seg_box_distance(p0, p1, lo, hi, n=400):
    ts = np.linspace(0, 1, n)[:, None]
    pts = p0 + (p1 - p0) * ts
    d = np.maximum(np.maximum(lo - pts, pts - hi), 0)
    return float(np.linalg.norm(d, axis=1).min())


class ZoneLTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.level, _ = GEN.build()
        cls.tmp = tempfile.NamedTemporaryFile('w', suffix='.json', delete=False)
        json.dump(cls.level, cls.tmp)
        cls.tmp.close()
        tk = TR.Trunk(cls.tmp.name)
        st = tk.solved_state(c4_school.load_all())
        _, cls.traces, _ = tk.run(*st)
        seg = cls.traces['Sky_502'].segments[-1]
        cls.beam_end = np.asarray(seg[1], float)
        cls.entry = np.asarray(tk.entry_points(cls.traces['Sky_502'].segments, st[0])['L'], float)
        cls.rooms = {r['roomId']: r for r in cls.level['rooms']}

    @classmethod
    def tearDownClass(cls):
        Path(cls.tmp.name).unlink()

    def test_solved_trunk_still_lights_the_sensor(self):
        tr = self.traces['Sky_502']
        self.assertEqual(tr.lit_sensor, 'Sensor_LOBBY')

    def test_furniture_keeps_two_metres_from_the_beam(self):
        blocks = 0
        for rid in L_ROOMS:
            r = self.rooms[rid]
            pos = np.array([r['position'][k] for k in 'xyz'])
            for f in r.get('fixtures', []):
                if f['type'] != 'Block':
                    continue
                if not F.is_furniture(f['id']):         # school furniture (c4_school/furniture.py) is checked, not counted
                    blocks += 1
                c = pos + np.array([f['center'][k] for k in 'xyz'])
                h = np.array([f['size'][k] for k in 'xyz']) / 2
                self.assertGreaterEqual(seg_box_distance(self.entry, self.beam_end, c - h, c + h), 2.0, f['id'])
        self.assertEqual(blocks, 7)

    def test_signs_are_inside_their_rooms(self):
        for s in self.level['signs']:
            if s['roomId'] not in L_ROOMS:
                continue
            r = self.rooms[s['roomId']]
            p = np.array([s['position'][k] for k in 'xyz'])
            pos = np.array([r['position'][k] for k in 'xyz'])
            half = np.array([r['size']['x'] / 2, 0, r['size']['z'] / 2])
            lo, hi = pos - half + [0, 0, 0], pos + half + [0, r['size']['y'], 0]
            self.assertTrue(np.all(p > lo) and np.all(p < hi), s['text'])

    def test_one_move_with_the_beam_none_without_and_no_dead_states(self):
        base = dict(zone='L', goal=None, exits=[], powered=[], unpowered=[], assume_links=[], assume_cuts=[],
                    assume_beams=[], goal_poses=[], goal_light=[])
        with_beam = dict(base, assume_beams=['@' + ','.join(f'{c:.4f}' for c in self.entry)])
        r = analyze(Level(self.level, zone_scope=with_beam, zone_reset=True))
        self.assertEqual(r['shortest_length'], 2)
        self.assertEqual(r['solutions'], [['traverse LOBBY_x->GATE_n', 'traverse GATE_s->YARD_n']])
        self.assertEqual(r['dead_state_count'], 0)
        self.assertEqual(r['dead_without_zone_reset_count'], 0)
        self.assertFalse(analyze(Level(self.level, zone_scope=base), 0)['solvable'])

    def test_playground_is_reached_only_through_the_porch(self):
        yard = self.rooms['Room_YARD']
        self.assertEqual(yard.get('type'), 'Exterior')
        self.assertEqual([d['socketId'] for d in yard['doors']], ['Socket_YARD_n'])
        self.assertIn({'a': 'Socket_GATE_s', 'b': 'Socket_YARD_n', 'open': True}, self.level['cuts'])
        self.assertEqual(self.level['goal']['roomId'], 'Room_YARD')
        # the porch is behind the exit pair, which only the lobby sensor powers
        gate = self.rooms['Room_GATE']
        self.assertEqual(sorted(d['socketId'] for d in gate['doors']), ['Socket_GATE_n', 'Socket_GATE_s'])

    def test_playground_edges_are_too_high_to_climb(self):
        """Jump apex 1.1 m + 0.3 m step: anything at the edge must stand >= 1.5 m. A gap only in front of the porch."""
        yard = self.rooms['Room_YARD']
        sx, sz = yard['size']['x'], yard['size']['z']
        edges = {f['id']: f for f in yard['fixtures'] if f['id'].startswith(('Yard_Wall_', 'Yard_Fence_'))}
        self.assertEqual(sorted(edges), ['Yard_Fence_E', 'Yard_Fence_W', 'Yard_Wall_E', 'Yard_Wall_S', 'Yard_Wall_W'])
        for f in edges.values():
            self.assertGreaterEqual(f['size']['y'], 1.5, f['id'])
        north = sorted((f['center']['x'] - f['size']['x'] / 2, f['center']['x'] + f['size']['x'] / 2)
                       for f in edges.values() if f['id'].startswith('Yard_Fence_'))
        door_x = yard['doors'][0]['offset']
        self.assertLess(north[0][1], door_x - 1.1)          # the gap spans the doorway ...
        self.assertGreater(north[1][0], door_x + 1.1)
        self.assertLess(north[1][0] - north[0][1], 4.0)     # ... and not much more
        self.assertLessEqual(north[0][0], -sx / 2 + 0.31)   # fence runs wall to wall
        self.assertGreaterEqual(north[1][1], sx / 2 - 0.31)


if __name__ == '__main__':
    unittest.main()
