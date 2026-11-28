"""Chapter 6 solver (ch6_model.py via solve.py): steam melt sandbox and edge cases."""
import json
import os
import sys
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
SOLVER = os.path.dirname(HERE)
ROOT = os.path.dirname(os.path.dirname(SOLVER))
sys.path.insert(0, SOLVER)

from solve import Level, analyze, parse_forbid  # noqa: E402

LEVELS = os.path.join(ROOT, 'Assets', '_Project', 'Data', 'Levels')


def load(name):
    with open(os.path.join(LEVELS, name + '.json')) as f:
        return json.load(f)


class Ch6SolverTests(unittest.TestCase):
    def test_sandbox_melt_01_solvable_and_shortest_3(self):
        level = Level(load('Sandbox_SnowInn_Melt_01'))
        result = analyze(level)
        self.assertTrue(result['solvable'])
        self.assertEqual(3, result['shortest_length'])
        self.assertIn(
            ['traverse P_02->R_04', 'connect R_01 P_01', 'traverse R_02->L_01'],
            result['solutions'],
        )

    def test_forbid_connect_r01_unsolvable(self):
        level = Level(load('Sandbox_SnowInn_Melt_01'))
        result = analyze(level, forbid='connect:R_01')
        self.assertFalse(result['solvable'])
        self.assertTrue(parse_forbid('connect:R_01', level)(('connect', 'Socket_R_01', 'Socket_P_01')))

    def test_decoy_connect_does_not_melt_and_unconnected_never_offers_r02(self):
        level = Level(load('Sandbox_SnowInn_Melt_01'))
        s0 = level.initial()
        self.assertEqual(frozenset(), s0.melted)

        s1 = next(ns for mv, ns in level.moves(s0) if mv == ('traverse', 'Socket_P_02', 'Socket_R_04'))
        self.assertFalse(any(mv[0] == 'traverse' and mv[1] == 'Socket_R_02' for mv, _ in level.moves(s1)))

        decoy = next(ns for mv, ns in level.moves(s1) if mv == ('connect', 'Socket_R_03', 'Socket_P_01'))
        self.assertNotIn('Ice_R_1', decoy.melted)
        self.assertFalse(any(mv[0] == 'traverse' and mv[1] == 'Socket_R_02' for mv, _ in level.moves(decoy)))

        melt = next(ns for mv, ns in level.moves(s1) if mv == ('connect', 'Socket_R_01', 'Socket_P_01'))
        self.assertIn('Ice_R_1', melt.melted)
        self.assertTrue(any(mv == ('traverse', 'Socket_R_02', 'Socket_L_01') for mv, _ in level.moves(melt)))

    def test_ch6_cannot_combine_with_ch5_or_ch2(self):
        raw = load('Sandbox_SnowInn_Melt_01')
        raw_ch5 = json.loads(json.dumps(raw))
        raw_ch5['pits'] = [{'id': 'Pit_1', 'roomId': 'Room_P', 'center': {'x': 0, 'y': 0, 'z': 0},
                            'size': {'x': 1, 'y': 1, 'z': 1}, 'returnTo': {'x': 0, 'y': 0, 'z': 0}}]
        with self.assertRaises(ValueError):
            Level(raw_ch5)


if __name__ == '__main__':
    unittest.main()
