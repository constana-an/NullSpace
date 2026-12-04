"""Chapter 6 P2 §7 warm-lit shoji: solver (ch6_model.py lamp moves + lit-paper discovery) and validation mirror
(check_ch6_shoji.py)."""
import copy
import json
import os
import sys
import unittest

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
SOLVER = os.path.dirname(HERE)
ROOT = os.path.dirname(os.path.dirname(SOLVER))
sys.path.insert(0, SOLVER)

from solve import Level, analyze, parse_forbid  # noqa: E402
from ch6_model import project_outline  # noqa: E402
import check_level_json  # noqa: E402

LEVELS = os.path.join(ROOT, 'Assets', '_Project', 'Data', 'Levels')
NAME = 'Sandbox_SnowInn_Shoji_01'


def load():
    with open(os.path.join(LEVELS, NAME + '.json')) as f:
        return json.load(f)


def check(level):
    return check_level_json.check(level, json.dumps(level))


def room(level, rid='Room_A'):
    return next(r for r in level['rooms'] if r['roomId'] == rid)


def shoji(level, sid='Shoji_A_E'):
    return next(s for s in room(level)['shoji'] if s['id'] == sid)


class ShojiSolverTests(unittest.TestCase):
    def test_sandbox_main_solution(self):
        result = analyze(Level(load()))
        self.assertTrue(result['solvable'])
        self.assertEqual(4, result['shortest_length'])
        self.assertIn(['lamp-take Lamp_1', 'lamp-set Lamp_1 LS_A_E', 'connect A_01 B_01', 'traverse A_01->B_01'],
                      result['solutions'])

    def test_without_the_lamp_the_target_is_never_discovered(self):
        level = Level(load())
        self.assertFalse(analyze(level, forbid='lamp')['solvable'])
        self.assertFalse(analyze(level, forbid='lamp:LS_A_E')['solvable'], 'only the east stand shows B_01')
        self.assertFalse(analyze(level, forbid='lamp:Lamp_1')['solvable'])
        self.assertTrue(analyze(level, forbid='lamp:LS_A_N')['solvable'], 'the north stand is the wrong one')
        self.assertTrue(parse_forbid('lamp', level)(('lamp-drop', 'Lamp_1', 'Room_A')))
        with self.assertRaises(ValueError):
            parse_forbid('lamp:LS_nope', level)

    def test_discovery_only_from_the_lit_east_paper(self):
        level = Level(load())
        s0 = level.initial()
        self.assertEqual(('floor:Room_A',), s0.lamps)
        self.assertNotIn('Socket_B_01', s0.discovered)
        take = [ns for mv, ns in level.moves(s0) if mv[0] == 'lamp-take']
        self.assertEqual(1, len(take))
        held = take[0]
        self.assertEqual(('hand',), held.lamps)
        sets = {mv[2]: ns for mv, ns in level.moves(held) if mv[0] == 'lamp-set'}
        self.assertEqual({'LS_A_E', 'LS_A_N'}, set(sets))
        self.assertIn('Socket_B_01', sets['LS_A_E'].discovered)
        self.assertNotIn('Socket_B_01', sets['LS_A_N'].discovered, 'the north paper shows only a box')
        self.assertTrue(any(mv[0] == 'lamp-drop' for mv, _ in level.moves(held)))
        self.assertFalse(any(mv[0] == 'lamp-take' for mv, _ in level.moves(held)), 'one lantern in hand at most')

    def test_no_floor_drop_in_a_rotatable_room_and_carry_through_doors(self):
        level = Level(load())
        s = level.initial()
        s = next(ns for mv, ns in level.moves(s) if mv[0] == 'lamp-take')
        s = next(ns for mv, ns in level.moves(s) if mv[0] == 'traverse')
        self.assertEqual('Room_R', s.room)
        self.assertEqual(('hand',), s.lamps, 'carried through the door')
        moves = [mv for mv, _ in level.moves(s)]
        self.assertNotIn('lamp-drop', [mv[0] for mv in moves])
        self.assertIn(('lamp-set', 'Lamp_1', 'LS_R_1'), moves)
        s = next(ns for mv, ns in level.moves(s) if mv[0] == 'rotate')
        self.assertEqual(('hand',), s.lamps, 'ROTATE keeps it in hand')

    def test_project_outline_mirrors_csharp(self):
        c, n = np.array([4.0, 1.3, 0.0]), np.array([1.0, 0.0, 0.0])
        up = np.array([0.0, 1.0, 0.0])
        right = np.cross(up, n)
        door = [np.array([5.25, 1.1, 0.0]) + np.array([0, 0, 1.0]) * (sx * 1.1) + up * (sy * 1.1) for sx in (-1, 1) for sy in (-1, 1)]
        r = project_outline(c, n, right, up, 3, 2.6, 4, door)
        self.assertAlmostEqual(2.2, r[2] - r[0], 4)
        self.assertAlmostEqual(1.25, r[4], 4)
        far = [p + np.array([3.0, 0, 0]) for p in door]
        self.assertIsNone(project_outline(c, n, right, up, 3, 2.6, 4, far))
        edge = [np.array([6.0, 1.1, 0.5]) + n * (sx * 1.1) + up * (sy * 1.1) for sx in (-1, 1) for sy in (-1, 1)]
        r = project_outline(c, n, right, up, 3, 2.6, 4, edge)
        self.assertAlmostEqual(0.08, r[2] - r[0], 4)

    def test_older_ch6_sandboxes_unchanged(self):
        for name in ('Sandbox_SnowInn_Melt_01', 'Sandbox_SnowInn_Footprints_01'):
            with open(os.path.join(LEVELS, name + '.json')) as f:
                level = Level(json.load(f))
            self.assertEqual((), level.initial().lamps, name)
            self.assertTrue(analyze(level)['solvable'], name)


class ShojiCheckTests(unittest.TestCase):
    def assertRejects(self, level, fragment):
        with self.assertRaises(check_level_json.Err) as e:
            check(level)
        msg = str(e.exception)
        self.assertIn(fragment, msg)
        return msg

    def test_sandbox_passes(self):
        check(load())

    def test_unknown_keys_name_level_room_item(self):
        level = load()
        shoji(level)['reach'] = 3
        self.assertRejects(level, f"Level '{NAME}': room 'Room_A' shoji 'Shoji_A_E' has unknown key 'reach'")
        level = load()
        room(level)['lamps'][0]['colour'] = 1
        self.assertRejects(level, "lamp 'Lamp_1' has unknown key 'colour'")
        level = load()
        room(level)['lampSockets'][0]['panels'] = []
        self.assertRejects(level, "lamp socket 'LS_A_E' has unknown key 'panels'")

    def test_panel_rules(self):
        cases = [
            (lambda lv: shoji(lv).update(wall='Floor'), "shoji 'Shoji_A_E': wall 'Floor' must be North, South, East or West"),
            (lambda lv: shoji(lv).update(width=0.3), 'width and height must be at least 0.5 m'),
            (lambda lv: shoji(lv).update(offset=3), "the paper must lie inside the East wall of room 'Room_A'"),
            (lambda lv: shoji(lv).update(depth=20), 'depth 20 must be in [0.5, 12]'),
            (lambda lv: shoji(lv).update(wall='South'), "overlaps door 'Socket_A_01' on the South wall"),
            (lambda lv: shoji(lv).pop('behind'), "is missing 'behind'"),
            (lambda lv: shoji(lv).update(behind='Room_Q'), "behind 'Room_Q' is not a room of this level"),
            (lambda lv: shoji(lv).update(behind='Room_A'), 'behind must be another room'),
            (lambda lv: shoji(lv).update(behind='Room_R'), "behind room 'Room_R' is not within the lit depth"),
            (lambda lv: shoji(lv).update(depth=0.5), "behind room 'Room_B' is not within the lit depth"),
            (lambda lv: shoji(lv, 'Shoji_A_N').update(wall='East'), "overlaps shoji 'Shoji_A_E' on the East wall"),
        ]
        for mutate, fragment in cases:
            level = load()
            mutate(level)
            msg = self.assertRejects(level, fragment)
            self.assertTrue(msg.startswith(f"Level '{NAME}' room 'Room_A' "), msg)

    def test_socket_and_lamp_rules(self):
        def stand(lv, i=0):
            return room(lv)['lampSockets'][i]
        cases = [
            (lambda lv: stand(lv).update(position={'x': 2.9, 'y': 1, 'z': -2.4}), "lamp socket 'LS_A_E': position must be on the floor"),
            (lambda lv: stand(lv).update(position={'x': 3.8, 'y': 0, 'z': -2.4}), "lamp socket 'LS_A_E': at (3.80, 0.00, -2.40)"),
            (lambda lv: stand(lv).update(position={'x': 0, 'y': 0, 'z': -3.5}), "overlaps door 'Socket_A_01' or its trigger zone"),
            (lambda lv: stand(lv).update(shoji=['Shoji_X']), "shoji 'Shoji_X' is not a shoji of room 'Room_A'"),
            (lambda lv: stand(lv).update(shoji=['Shoji_A_E', 'Shoji_A_E']), "lists shoji 'Shoji_A_E' twice"),
            (lambda lv: stand(lv, 1).update(position={'x': 2.9, 'y': 0, 'z': -2.2}), "lamp socket 'LS_A_N': overlaps lamp socket 'LS_A_E'"),
            (lambda lv: stand(lv, 1).update(id='Shoji_A_N'), "duplicate id 'Shoji_A_N'"),
            (lambda lv: room(lv)['lamps'][0].pop('position'), "lamp 'Lamp_1': needs exactly one of 'socket' or 'position'"),
            (lambda lv: room(lv)['lamps'][0].update(socket='LS_A_E'), "needs exactly one of 'socket' or 'position'"),
            (lambda lv: room(lv)['lamps'][0].update(position={'x': 2.9, 'y': 0, 'z': -2.2}), "lamp 'Lamp_1': overlaps lamp socket 'LS_A_E'"),
            (lambda lv: room(lv)['lamps'].__setitem__(0, {'id': 'Lamp_1', 'socket': 'LS_X'}), "socket 'LS_X' is not a lamp socket of this level"),
            (lambda lv: room(lv)['lamps'].__setitem__(slice(0, 1), [{'id': 'Lamp_1', 'socket': 'LS_A_E'}, {'id': 'Lamp_2', 'socket': 'LS_A_E'}]),
             "lamp 'Lamp_2': socket 'LS_A_E' already holds lamp 'Lamp_1'"),
        ]
        for mutate, fragment in cases:
            level = load()
            mutate(level)
            self.assertRejects(level, fragment)

    def test_rotatable_room_rules(self):
        level = load()
        room(level, 'Room_R')['lamps'] = [{'id': 'Lamp_R', 'position': {'x': 1, 'y': 0, 'z': 1}}]
        self.assertRejects(level, "room 'Room_R' lamp 'Lamp_R': a lamp on the floor needs a room that cannot rotate")
        level = load()
        room(level, 'Room_R')['shoji'] = [{'id': 'Shoji_R', 'wall': 'North', 'behind': 'Room_A'}]
        self.assertRejects(level, "room 'Room_R' shoji 'Shoji_R': shoji need a room that cannot rotate")
        level = load()
        room(level)['lamps'][0] = {'id': 'Lamp_1', 'socket': 'LS_R_1'}
        check(level)   # a lantern on a stand of a rotatable room is fine

    def test_other_levels_have_no_shoji(self):
        import check_ch6_shoji
        for name in sorted(os.listdir(LEVELS)):
            if name.endswith('.json') and name != NAME + '.json' and not name.startswith('Level_C6_'):
                with open(os.path.join(LEVELS, name)) as f:
                    self.assertFalse(check_ch6_shoji.has_shoji(json.load(f)), name)


if __name__ == '__main__':
    unittest.main()
