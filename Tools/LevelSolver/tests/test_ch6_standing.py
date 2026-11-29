"""Chapter 6 standing (two-faced) door solver & portal clearance tests."""
import copy
import json
from pathlib import Path
import sys
import unittest
import numpy as np

SOLVER = Path(__file__).resolve().parents[1]
ROOT = SOLVER.parents[1]
SANDBOX_PATH = ROOT / 'Assets' / '_Project' / 'Data' / 'Levels' / 'Sandbox_SnowInn_TwoFace_01.json'
sys.path.insert(0, str(SOLVER))

from physical_model import LevelModel  # noqa: E402
import portal_clearance as PC  # noqa: E402
from solve import Level, analyze  # noqa: E402


class StandingDoorSolverTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.raw = json.loads(SANDBOX_PATH.read_text())
        cls.level = Level(str(SANDBOX_PATH))
        cls.model = LevelModel(str(SANDBOX_PATH))

    def test_sandbox_solves_with_expected_shortest_solution(self):
        res = analyze(self.level)
        self.assertTrue(res['solvable'])
        self.assertEqual(res['start'], 'Room_Y')
        self.assertEqual(res['goal'], 'Room_G')
        self.assertEqual(res['shortest_length'], 2)
        self.assertEqual(res['shortest_solution_count'], 1)
        self.assertEqual(res['solutions'], [['connect Y_02 G_01', 'traverse Y_02->G_01']])
        self.assertEqual(res['dead_state_count'], 0)

    def test_forbid_connect_is_unsolvable(self):
        res = analyze(self.level, forbid='connect')
        self.assertFalse(res['solvable'])

    def test_faces_are_distinct_room_y_sockets_with_opposite_normals(self):
        room_y = self.model.by_id['Room_Y']
        sids = [d.sid for d in room_y.doors]
        self.assertEqual(sorted(sids), ['Socket_Y_01', 'Socket_Y_02'])
        self.assertEqual(len(set(sids)), 2)

        front = self.model.doors['Socket_Y_01']
        back = self.model.doors['Socket_Y_02']
        self.assertIs(front.room, room_y)
        self.assertIs(back.room, room_y)
        self.assertEqual(front.door_class(), 'LowWall')
        self.assertEqual(back.door_class(), 'LowWall')
        self.assertAlmostEqual(front.threshold(), 0.0)
        self.assertAlmostEqual(back.threshold(), 0.0)
        self.assertTrue(front.departable())
        self.assertTrue(back.departable())

        fr_f = front.frame()
        fr_b = back.frame()
        np.testing.assert_allclose(fr_f['center'], [0.0, 1.1, 0.0])
        np.testing.assert_allclose(fr_b['center'], [0.0, 1.1, 0.0])
        np.testing.assert_allclose(fr_f['normal'], [0.0, 0.0, -1.0])
        np.testing.assert_allclose(fr_b['normal'], [0.0, 0.0, 1.0])
        np.testing.assert_allclose(fr_f['normal'], -fr_b['normal'])

        # Panel boxes (two jambs + head + two face membranes) are added to Room_Y.boxes().
        boxes = room_y.boxes()
        self.assertEqual(sum(1 for b in boxes if b[1] == 'jamb'), 2)
        self.assertEqual(sum(1 for b in boxes if b[1] == 'head'), 1)
        self.assertEqual({b[4] for b in boxes if b[0] == 'membrane'}, {'Socket_Y_01', 'Socket_Y_02'})

    def test_portal_clearance_sandbox_and_far_side_blockers(self):
        self.assertEqual(PC.violations(self.raw), [])
        rows = {r['socket']: r for r in PC.table(self.raw)}
        self.assertIn('Socket_Y_01', rows)
        self.assertIn('Socket_Y_02', rows)
        self.assertGreater(rows['Socket_Y_01']['clearance'], 0.0)
        self.assertGreater(rows['Socket_Y_02']['clearance'], 0.0)

        # Blocker behind the front face (-F side): blocks Socket_Y_01 only.
        lv_front_blocked = copy.deepcopy(self.raw)
        lv_front_blocked['rooms'][0]['fixtures'].append({
            'id': 'Close_South', 'type': 'Block',
            'center': {'x': 0.0, 'y': 1.0, 'z': -0.6}, 'size': {'x': 1.0, 'y': 2.0, 'z': 0.8},
        })
        self.assertEqual([r['socket'] for r in PC.violations(lv_front_blocked)], ['Socket_Y_01'])

        # Blocker behind the back face (+F side): blocks Socket_Y_02 only.
        lv_back_blocked = copy.deepcopy(self.raw)
        lv_back_blocked['rooms'][0]['fixtures'].append({
            'id': 'Close_North', 'type': 'Block',
            'center': {'x': 0.0, 'y': 1.0, 'z': 0.6}, 'size': {'x': 1.0, 'y': 2.0, 'z': 0.8},
        })
        self.assertEqual([r['socket'] for r in PC.violations(lv_back_blocked)], ['Socket_Y_02'])


if __name__ == '__main__':
    unittest.main()
