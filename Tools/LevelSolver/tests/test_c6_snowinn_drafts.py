"""Replay the act-2 design's ice-loop route without auto-created box spots."""
from pathlib import Path
import sys
import unittest

SOLVER = Path(__file__).resolve().parents[1]
sys.path[:0] = [str(SOLVER), str(SOLVER / 'c6_snowinn')]

import act1_dusk as act1
import act2_night as act2
import act3_dawn as act3
from ch6_slide import IceLoop
from solve import Level, analyze


class SnowInnDraftTests(unittest.TestCase):
    def test_act1_water_opens_route_through_high_exit(self):
        level = Level(act1.level('water'))
        result = analyze(level, max_solutions=1)
        self.assertEqual(result['shortest_length'], 4)
        self.assertEqual(result['solutions'][0][-2:], ['valve Valve_POND', 'traverse POND_UP->UP_01'])
        self.assertFalse(analyze(level, forbid='valve')['solvable'])

    def test_act3_optional_box_step_pushes_east_into_the_gallery(self):
        # Issue #87: POND_R drops the box against the north wall, so the only push is east, into the gallery's west face.
        def solve(forbid=None):
            lv = act3._strip_passes(act3.clone(act3.box_level()))
            return act1._level_with_auto_spots(lv, act3.clone(act3.BOX_SIDECAR), forbid)
        result = solve()
        self.assertEqual(result['shortest_length'], 12)
        self.assertIn('box Box_1 POND_arr->POND_step', result['solutions'][0])
        self.assertFalse(solve('connect')['solvable'])

    def test_act2_courtyard_needs_the_fold_back(self):
        level = Level(act2.main_level(), act2.clone(act2.SIDECAR))
        self.assertNotIn('Room_COURTN', level.rooms)
        self.assertFalse(analyze(level, forbid='connect:COURT_TFF:COURT_N')['solvable'])

    def test_act2_ice_loop_route(self):
        level = Level(act2.main_level(), act2.clone(act2.SIDECAR))
        state = level.initial()
        seen = {state}
        moves = (
            ('traverse', 'UP_01', 'POND_UP'), ('traverse', 'POND_S', 'YARD_N'),
            ('traverse', 'YARD_TFB', 'LANE_01'), ('box', 'LANE_plate', 'LANE_e1'),
            ('box', 'LANE_e1', 'LANE_door'), ('box-via', 'LANE_02', 'FLIP_01'),
            ('traverse', 'LANE_01', 'YARD_TFB'), ('traverse', 'YARD_N', 'POND_S'),
            ('traverse', 'POND_UP', 'UP_01'), ('traverse', 'UP_02', 'COURT_S'),
            ('connect', 'COURT_TFF', 'COURT_N'), ('traverse', 'COURT_TFF', 'COURT_N'),
            ('traverse', 'COURT_FL', 'FLIP_02'), ('rotate', 'Room_FLIP', 'X+'),
            ('box', 'FLIP_mid', 'FLIP_mid_n'), ('rotate', 'Room_FLIP', 'X-'),
            ('traverse', 'FLIP_02', 'COURT_FL'), ('traverse', 'COURT_N', 'COURT_TFF'),
            ('connect', 'COURT_TFF', 'COURT_W'), ('box', 'COURT_lane', 'COURT_lane_e'),
            ('traverse', 'COURT_S', 'UP_02'), ('traverse', 'UP_01', 'POND_UP'),
            ('traverse', 'POND_E', 'BATHG_02'), ('connect', 'BATHG_01', 'COURT_TFF'),
            ('traverse', 'BATHG_X', 'BATH_01'),
        )
        for step, (verb, *args) in enumerate(moves, 1):
            if verb in ('traverse', 'connect', 'box-via'):
                args = ['Socket_' + sid for sid in args]
            if verb in ('box', 'box-via'):
                args.insert(0, 'Box_1')
            move = (verb, *args)
            result = level.replay(state, move)
            self.assertTrue(result.accepted, (step, move, result.reason, result.detail))
            state = result.state
            seen.add(state)
            if step == 20:
                self.assertNotIn('Socket_BATHG_01', state.discovered)
                loop = state.boxes[0]
                self.assertIsInstance(loop, IceLoop)
                self.assertEqual(loop.doors(), [['Socket_COURT_TFF', 'Socket_COURT_W']])
            elif 20 < step < 24:
                self.assertEqual(state.boxes, (loop,))
            elif step == 24:
                self.assertEqual(state.boxes, ('BATHG_plate',))
                self.assertIn('Plate_BATHG', level.pressed_plates(state))
        self.assertTrue(level.is_goal(state))
        self.assertEqual(len(seen), 26)
