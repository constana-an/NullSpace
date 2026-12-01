"""Chapter 6 P2 §6 footprints: solver (ch6_model.py ring move) and validation mirror (check_ch6_footprints.py)."""
import copy
import json
import os
import sys
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
SOLVER = os.path.dirname(HERE)
ROOT = os.path.dirname(os.path.dirname(SOLVER))
sys.path.insert(0, SOLVER)

from solve import Level, analyze, parse_forbid  # noqa: E402
import check_level_json  # noqa: E402

LEVELS = os.path.join(ROOT, 'Assets', '_Project', 'Data', 'Levels')
NAME = 'Sandbox_SnowInn_Footprints_01'


def load():
    with open(os.path.join(LEVELS, NAME + '.json')) as f:
        return json.load(f)


def check(level):
    return check_level_json.check(level, json.dumps(level))


def court(level):
    return next(r for r in level['rooms'] if r['roomId'] == 'Room_Y')


def trail(level):
    return court(level)['footprints'][0]


class FootprintSolverTests(unittest.TestCase):
    def test_sandbox_solvable_ring_then_gate(self):
        result = analyze(Level(load()))
        self.assertTrue(result['solvable'])
        self.assertEqual(2, result['shortest_length'])
        self.assertIn(['ring FP_Y_1', 'traverse Y_02->E_01'], result['solutions'])

    def test_forbid_ring_unsolvable(self):
        level = Level(load())
        self.assertFalse(analyze(level, forbid='ring')['solvable'])
        self.assertFalse(analyze(level, forbid='ring:FP_Y_1')['solvable'])
        self.assertTrue(parse_forbid('ring', level)(('ring', 'FP_Y_1')))
        with self.assertRaises(ValueError):
            parse_forbid('ring:FP_nope', level)

    def test_ring_powers_gate_and_is_offered_once(self):
        level = Level(load())
        s0 = level.initial()
        self.assertEqual(frozenset(), s0.held)
        self.assertNotIn('Socket_Y_02', level.powered(s0))
        rings = [(mv, ns) for mv, ns in level.moves(s0) if mv[0] == 'ring']
        self.assertEqual(1, len(rings))
        s1 = rings[0][1]
        self.assertEqual(frozenset({'FP_Y_1'}), s1.held)
        self.assertIn('Socket_Y_02', level.powered(s1))
        self.assertIn('Socket_E_01', level.powered(s1))
        self.assertFalse(any(mv[0] == 'ring' for mv, _ in level.moves(s1)), 'a held trail is not rung again')

    def test_ring_needs_the_trail_room(self):
        raw = load()
        # start in E instead (behind the shut gate): no ring there, so nothing powers the gate
        raw['playerSpawn']['position'] = {'x': 4, 'y': 0, 'z': -14}
        level = Level(raw)
        self.assertFalse(any(mv[0] == 'ring' for mv, _ in level.moves(level.initial())))

    def test_melt_sandbox_still_has_held_field(self):
        with open(os.path.join(LEVELS, 'Sandbox_SnowInn_Melt_01.json')) as f:
            level = Level(json.load(f))
        self.assertEqual(frozenset(), level.initial().held)
        self.assertTrue(analyze(level)['solvable'])


class FootprintCheckTests(unittest.TestCase):
    def assertRejects(self, level, fragment):
        with self.assertRaises(check_level_json.Err) as e:
            check(level)
        msg = str(e.exception)
        self.assertIn(fragment, msg)
        return msg

    def test_sandbox_passes(self):
        check(load())

    def test_message_names_level_room_trail(self):
        level = load()
        trail(level)['plate'] = 'Plate_nope'
        msg = self.assertRejects(level, "is not a pressure plate of room 'Room_Y'")
        self.assertTrue(msg.startswith(f"Level '{NAME}' room 'Room_Y' footprints 'FP_Y_1': "), msg)

    def test_unknown_key(self):
        level = load()
        trail(level)['speed'] = 2
        self.assertRejects(level, "footprints 'FP_Y_1' has unknown key 'speed'")
        level = load()
        trail(level)['snow']['width'] = 2
        self.assertRejects(level, "footprints 'FP_Y_1' snow has unknown key 'width'")

    def test_missing_id_and_duplicate(self):
        level = load()
        del trail(level)['id']
        self.assertRejects(level, "footprints '#0': is missing 'id'")
        level = load()
        second = copy.deepcopy(trail(level))
        second['lantern'] = {'x': 0, 'y': 0, 'z': -3}
        court(level)['footprints'].append(second)
        self.assertRejects(level, "duplicate footprints id 'FP_Y_1'")

    def test_speed_range(self):
        level = load()
        level['footprintSpeed'] = 9
        self.assertRejects(level, 'footprintSpeed 9 must be in [1.5, 6].')

    def test_room_rules(self):
        # the generic checker stops sideways gravity first; the footprint rule itself (C# reaches it):
        import check_ch6_footprints
        level = load()
        court(level)['gravity'] = {'x': 1, 'y': 0, 'z': 0}
        with self.assertRaises(check_ch6_footprints.FootprintsError) as e:
            check_ch6_footprints.check(level, [])
        self.assertIn("room 'Room_Y' footprints 'FP_Y_1': footprints need gravity -Y (room gravity (1.00, 0.00, 0.00))", str(e.exception))
        level = load()
        court(level)['rotation'] = {'allowedAxes': ['X']}
        with self.assertRaises(check_ch6_footprints.FootprintsError) as e:
            check_ch6_footprints.check(level, [])
        self.assertIn('footprints need a room that cannot rotate', str(e.exception))

    def test_lantern_rules(self):
        level = load()
        trail(level)['lantern'] = {'x': -5, 'y': 0.5, 'z': -4}
        self.assertRejects(level, 'lantern must stand on the floor (y 0, got 0.5)')
        level = load()
        trail(level)['lantern'] = {'x': -6.8, 'y': 0, 'z': -4}
        self.assertRejects(level, 'lantern at (-6.80, 0.00, -4.00) must be at least 0.3 m from the walls')
        level = load()
        trail(level)['lantern'] = {'x': -5, 'y': 0, 'z': 5}   # on the veranda: outside the snow
        self.assertRejects(level, 'lantern must stand in the snow rectangle')
        level = load()
        trail(level)['snow'] = {'center': {'x': 0, 'y': 0, 'z': 0}, 'size': {'x': 0, 'y': 0, 'z': 0}}   # whole floor
        trail(level)['lantern'] = {'x': -5, 'y': 0, 'z': 4.5}
        self.assertRejects(level, "lantern overlaps fixture 'Veranda_Y'")
        level = load()
        trail(level)['lantern'] = {'x': 4, 'y': 0, 'z': -5.2}
        trail(level)['plate'] = 'Plate_Y_1'
        self.assertRejects(level, "lantern overlaps door 'Socket_Y_02' or its trigger zone")

    def test_snow_rules(self):
        level = load()
        trail(level)['snow']['size'] = {'x': 14, 'y': 0, 'z': 13}
        self.assertRejects(level, "snow rectangle must lie on the floor of room 'Room_Y'")
        level = load()
        trail(level)['snow']['size'] = {'x': -1, 'y': 0, 'z': 4}
        self.assertRejects(level, 'snow size (-1.00, 0.00, 4.00) must be positive in x and z')

    def test_plate_rules(self):
        level = load()
        tray = next(f for f in court(level)['fixtures'] if f['id'] == 'Tray_Y_1')
        tray['center'] = {'x': 5, 'y': 0, 'z': 3.8}   # pokes onto the veranda strip
        self.assertRejects(level, "plate 'Plate_Y_1' must lie inside the snow rectangle")
        level = load()
        trail(level)['lantern'] = {'x': 3, 'y': 0, 'z': 1}
        self.assertRejects(level, "plate 'Plate_Y_1' is too close to the lantern (centre at least 2.8 m away)")
        level = load()
        tray = next(f for f in court(level)['fixtures'] if f['id'] == 'Tray_Y_1')
        tray['face'] = 'North'
        tray['center'] = {'x': 5, 'y': 2, 'z': 0}
        self.assertRejects(level, "plate 'Plate_Y_1' must be on the floor (tray 'Tray_Y_1' is on the North)")
        level = load()
        second = copy.deepcopy(trail(level))
        second['id'] = 'FP_Y_2'
        second['lantern'] = {'x': 0, 'y': 0, 'z': -4}
        court(level)['footprints'].append(second)
        self.assertRejects(level, "plate 'Plate_Y_1' already ends footprints 'FP_Y_1'")

    def test_start_circles_apart(self):
        level = load()
        tray = copy.deepcopy(next(f for f in court(level)['fixtures'] if f['id'] == 'Tray_Y_1'))
        tray['id'] = 'Tray_Y_2'
        tray['center'] = {'x': -3, 'y': 0, 'z': 2.8}
        tray['plate'] = {'id': 'Plate_Y_2', 'powers': []}
        court(level)['fixtures'].append(tray)
        second = {'id': 'FP_Y_2', 'lantern': {'x': -3, 'y': 0, 'z': -3}, 'plate': 'Plate_Y_2'}
        court(level)['footprints'].append(second)
        self.assertRejects(level, "footprints 'FP_Y_2': its start circle overlaps the one of 'FP_Y_1' (lanterns must be at least 3 m apart)")


if __name__ == '__main__':
    unittest.main()
