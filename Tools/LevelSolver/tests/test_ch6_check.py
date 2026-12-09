"""check_ch6.py / check_level_json.py chapter 6 validation tests."""
import copy
import glob
import json
import os
import sys
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
SOLVER = os.path.dirname(HERE)
ROOT = os.path.dirname(os.path.dirname(SOLVER))
sys.path.insert(0, SOLVER)

import check_ch6  # noqa: E402
import check_level_json  # noqa: E402

LEVELS = os.path.join(ROOT, 'Assets', '_Project', 'Data', 'Levels')

BASE = """{
  "levelId": "Ch6_T",
  "playerSpawn": { "position": { "x": 0, "y": 0, "z": 0 } },
  "meltSeconds": 2.0,
  "slideSpeed": 3.5,
  "rooms": [
    { "roomId": "Room_P", "position": { "x": 0, "y": 0, "z": 0 }, "size": { "x": 6, "y": 4, "z": 6 },
      "doors": [ { "socketId": "P_1", "wall": "North", "offset": 0, "kind": "Reconfigurable", "steam": true } ],
      "iceFloors": [ { "id": "IceF_P_1", "face": "Floor", "center": { "x": 0, "y": 0, "z": -1.5 }, "size": { "x": 4, "y": 0, "z": 1.2 } } ] },
    { "roomId": "Room_R", "position": { "x": 0, "y": 0, "z": 20 }, "size": { "x": 6, "y": 4, "z": 6 },
      "doors": [ { "socketId": "R_1", "wall": "South", "offset": 0, "kind": "Reconfigurable" },
                 { "socketId": "R_2", "wall": "Floor", "offset": -1.5, "offsetZ": 1.5, "up": "North" } ],
      "ice": [ { "id": "Ice_R_1", "seal": "R_2", "meltFrom": ["R_1"] },
               { "id": "Ice_R_2", "center": { "x": 1.5, "y": 0, "z": 1.5 }, "size": { "x": 1.2, "y": 0.6, "z": 1.2 }, "meltFrom": ["R_1"] } ],
      "standingDoors": [ { "id": "TF_R_1", "center": { "x": -1.3, "y": 0, "z": 0 }, "facing": "East",
                           "front": { "socketId": "R_3", "kind": "Fixed" },
                           "back": { "socketId": "R_4", "kind": "Reconfigurable", "type": "Standard" } } ] }
  ]
}"""


def run(text):
    return check_level_json.check(json.loads(text), text)


class Ch6P0KeysTest(unittest.TestCase):
    def test_new_keys_are_accepted(self):
        home, _ = run(BASE)
        self.assertEqual('Room_P', home)
        self.assertTrue(check_ch6.has_ch6_data(json.loads(BASE)))

    def test_steam_alone_counts_as_ch6_data(self):
        level = json.loads(BASE)
        for room in level['rooms']:
            for k in ('ice', 'iceFloors', 'standingDoors'):
                room.pop(k, None)
        self.assertTrue(check_ch6.has_ch6_data(level))
        level['rooms'][0]['doors'][0].pop('steam')
        self.assertFalse(check_ch6.has_ch6_data(level))

    def expect(self, text, *fragments):
        with self.assertRaises(check_level_json.Err) as caught:
            run(text)
        for f in fragments:
            self.assertIn(f, str(caught.exception))

    def test_unknown_ice_key(self):
        self.expect(BASE.replace('"seal": "R_2"', '"seal": "R_2", "melt": 1'),
                    "Level 'Ch6_T': room 'Room_R' ice 'Ice_R_1' has unknown key 'melt'")

    def test_duplicate_ice_floor_key(self):
        self.expect(BASE.replace('"face": "Floor"', '"face": "Floor", "face": "Floor"'),
                    "Level 'Ch6_T': room 'Room_P' ice floor 'IceF_P_1' has duplicate key 'face'")

    def test_unknown_vector_key(self):
        self.expect(BASE.replace('"x": 1.5, "y": 0, "z": 1.5', '"x": 1.5, "y": 0, "w": 1.5'),
                    "ice 'Ice_R_2' 'center' has unknown key 'w'")

    def test_unknown_standing_door_face_key(self):
        self.expect(BASE.replace('"socketId": "R_3", "kind": "Fixed"', '"socketId": "R_3", "kind": "Fixed", "wall": "North"'),
                    "Level 'Ch6_T': room 'Room_R' standing door 'TF_R_1' front has unknown key 'wall'")

    def test_unknown_standing_door_key(self):
        self.expect(BASE.replace('"facing": "East"', '"facing": "East", "offset": 0'),
                    "standing door 'TF_R_1' has unknown key 'offset'")

    def test_unnamed_item_is_numbered(self):
        self.expect(BASE.replace('"id": "IceF_P_1", ', '"bad": 1, '), "ice floor '#0' has unknown key 'bad'")

    def test_existing_levels_pass_the_ch6_key_check(self):
        paths = sorted(glob.glob(os.path.join(LEVELS, '*.json')))
        self.assertTrue(paths)
        for path in paths:
            with open(path) as f:
                text = f.read()
            check_ch6.check_keys(text)
            name = os.path.basename(path)
            # ch6 sandboxes and levels; standing doors in the impossible-space sandboxes (mirrors Ch6P0Tests)
            if name in ('Sandbox_Impossible_01.json', 'Sandbox_Impossible_05.json', 'Sandbox_Impossible_06.json',
                        'Level_C1M_02_ShedHall.json', 'Level_C1M_07_WayBack.json', 'Level_C1M_09_Penrose.json',
                        'Level_06_Outside.json'):
                continue
            # ch7 sandboxes use platforms as fly bars (mirrors Ch6P0Tests' Sandbox_Opera_ skip)
            if not name.startswith(('Sandbox_SnowInn_', 'Sandbox_Platform_', 'Level_C6_', 'Sandbox_Opera_', 'Level_C7_')):
                self.assertFalse(check_ch6.has_ch6_data(json.loads(text)), path)


ICE_VAL_BASE = """{
  "levelId": "Ch6_IceVal",
  "playerSpawn": { "position": { "x": 0, "y": 0, "z": -1.5 } },
  "meltSeconds": 1.5,
  "objects": [
    { "id": "Box_R", "type": "Box", "roomId": "Room_R", "position": { "x": -1.8, "y": 0.6, "z": 1.8 }, "size": 1.0 }
  ],
  "rooms": [
    { "roomId": "Room_P", "position": { "x": 0, "y": 0, "z": 0 }, "size": { "x": 6, "y": 4, "z": 6 }, "ceiling": true,
      "doors": [
        { "socketId": "P_1", "wall": "West", "offset": 0, "kind": "Reconfigurable", "steam": true },
        { "socketId": "P_2", "wall": "North", "offset": -1.6, "kind": "Fixed" }
      ]
    },
    { "roomId": "Room_R", "position": { "x": 0, "y": 0, "z": 10 }, "size": { "x": 6, "y": 4, "z": 6 }, "ceiling": true,
      "windows": [ { "wall": "South", "offset": 1.4, "elevation": 1.0, "width": 1.8, "height": 1.4 } ],
      "doors": [
        { "socketId": "R_1", "wall": "East", "offset": 0, "kind": "Reconfigurable" },
        { "socketId": "R_2", "wall": "Floor", "offset": 0, "offsetZ": 1.0, "up": "North", "kind": "Fixed" },
        { "socketId": "R_4", "wall": "South", "offset": -1.6, "kind": "Fixed" }
      ],
      "ice": [
        { "id": "Ice_R_1", "seal": "R_2", "meltFrom": ["R_1"] },
        { "id": "Ice_R_2", "center": { "x": -1.8, "y": 0, "z": 1.8 }, "size": { "x": 1.2, "y": 0.6, "z": 1.2 }, "meltFrom": ["R_1"] }
      ]
    },
    { "roomId": "Room_L", "position": { "x": 0, "y": -4, "z": 10 }, "size": { "x": 6, "y": 3.5, "z": 6 }, "ceiling": true,
      "doors": [ { "socketId": "L_1", "wall": "Ceiling", "offset": 0, "offsetZ": 1.0, "up": "North", "kind": "Fixed" } ]
    }
  ],
  "connections": [
    { "a": "P_2", "b": "R_4" },
    { "a": "R_2", "b": "L_1" }
  ]
}"""


class Ch6SteamAndIceTests(unittest.TestCase):
    def expect_err(self, text, *fragments):
        with self.assertRaises(check_level_json.Err) as caught:
            run(text)
        for f in fragments:
            self.assertIn(f, str(caught.exception))

    def test_sandbox_snow_inn_melt_01_validates(self):
        path = os.path.join(LEVELS, 'Sandbox_SnowInn_Melt_01.json')
        with open(path) as f:
            text = f.read()
        home, _ = run(text)
        self.assertEqual('Room_P', home)

    def test_base_and_melt_seconds(self):
        run(ICE_VAL_BASE)
        run(ICE_VAL_BASE.replace('"meltSeconds": 1.5', '"meltSeconds": 0.25'))
        run(ICE_VAL_BASE.replace('"meltSeconds": 1.5', '"meltSeconds": 5.0'))
        self.expect_err(ICE_VAL_BASE.replace('"meltSeconds": 1.5', '"meltSeconds": 0.2'), 'Ch6_IceVal', 'meltSeconds')
        self.expect_err(ICE_VAL_BASE.replace('"meltSeconds": 1.5', '"meltSeconds": 5.5'), 'Ch6_IceVal', 'meltSeconds')

    def test_steam_door_rules(self):
        fixed = (ICE_VAL_BASE
                 .replace('"socketId": "P_1", "wall": "West", "offset": 0, "kind": "Reconfigurable", "steam": true',
                          '"socketId": "P_1", "wall": "West", "offset": 0, "kind": "Fixed", "steam": true')
                 .replace('"socketId": "R_1", "wall": "East", "offset": 0, "kind": "Reconfigurable"',
                          '"socketId": "R_1", "wall": "East", "offset": 0, "kind": "Fixed"')
                 .replace('{ "a": "R_2", "b": "L_1" }',
                          '{ "a": "R_2", "b": "L_1" }, { "a": "P_1", "b": "R_1" }'))
        run(fixed)
        self.expect_err(
            ICE_VAL_BASE.replace('"socketId": "P_1", "wall": "West", "offset": 0, "kind": "Reconfigurable", "steam": true',
                                 '"socketId": "P_1", "wall": "West", "offset": 0, "kind": "Fold", "steam": true'),
            'Ch6_IceVal', 'Room_P', 'P_1')
        self.expect_err(
            ICE_VAL_BASE.replace('"socketId": "P_1", "wall": "West", "offset": 0, "kind": "Reconfigurable", "steam": true',
                                 '"socketId": "P_1", "wall": "West", "offset": 0, "kind": "Reconfigurable", "steam": true, "concealed": true'),
            'Ch6_IceVal', 'Room_P', 'P_1')

    def test_ice_id_and_shape(self):
        self.expect_err(ICE_VAL_BASE.replace('"id": "Ice_R_1", ', ''), 'Ch6_IceVal', 'Room_R', '#0')
        self.expect_err(ICE_VAL_BASE.replace('"id": "Ice_R_2"', '"id": "Ice_R_1"'), 'Ch6_IceVal', 'Room_R', 'Ice_R_1')
        self.expect_err(ICE_VAL_BASE.replace('"seal": "R_2"', '"seal": "R_2", "size": { "x": 1, "y": 1, "z": 1 }'),
                        'Ch6_IceVal', 'Room_R', 'Ice_R_1')
        self.expect_err(ICE_VAL_BASE.replace('"seal": "R_2", ', ''), 'Ch6_IceVal', 'Room_R', 'Ice_R_1')

    def test_seal_rules(self):
        self.expect_err(ICE_VAL_BASE.replace('"seal": "R_2"', '"seal": "P_2"'), 'Ch6_IceVal', 'Room_R', 'Ice_R_1')
        self.expect_err(
            ICE_VAL_BASE.replace('"seal": "R_2"', '"seal": "R_1"')
            .replace('"R_1", "wall": "East", "offset": 0, "kind": "Reconfigurable"',
                     '"R_1", "wall": "East", "offset": 0, "kind": "Reconfigurable", "steam": true'),
            'Ch6_IceVal', 'Room_R', 'Ice_R_1')
        self.expect_err(
            ICE_VAL_BASE.replace(
                '"socketId": "R_2", "wall": "Floor", "offset": 0, "offsetZ": 1.0, "up": "North", "kind": "Fixed"',
                '"socketId": "R_2", "wall": "Floor", "offset": 0, "offsetZ": 1.0, "up": "North", "kind": "Fold"')
            .replace(',\n    { "a": "R_2", "b": "L_1" }', ''),
            'Ch6_IceVal', 'Room_R', 'Ice_R_1')
        self.expect_err(
            ICE_VAL_BASE.replace(
                '{ "id": "Ice_R_2", "center": { "x": -1.8, "y": 0, "z": 1.8 }, "size": { "x": 1.2, "y": 0.6, "z": 1.2 }, "meltFrom": ["R_1"] }',
                '{ "id": "Ice_R_2", "seal": "R_2", "meltFrom": ["R_1"] }'),
            'Ch6_IceVal', 'Room_R', 'Ice_R_2')

    def test_box_ice_size_interior_and_overlaps(self):
        self.expect_err(ICE_VAL_BASE.replace('"size": { "x": 1.2, "y": 0.6, "z": 1.2 }', '"size": { "x": 0.15, "y": 0.6, "z": 1.2 }'),
                        'Ch6_IceVal', 'Room_R', 'Ice_R_2')
        self.expect_err(ICE_VAL_BASE.replace('"size": { "x": 1.2, "y": 0.6, "z": 1.2 }', '"size": { "x": 6.5, "y": 0.6, "z": 1.2 }'),
                        'Ch6_IceVal', 'Room_R', 'Ice_R_2')
        self.expect_err(ICE_VAL_BASE.replace('"center": { "x": -1.8, "y": 0, "z": 1.8 }', '"center": { "x": -2.6, "y": 0, "z": 1.8 }'),
                        'Ch6_IceVal', 'Room_R', 'Ice_R_2')
        # Touching door extrusion is ok; overlapping is rejected
        run(ICE_VAL_BASE.replace('"x": -1.8, "y": 0, "z": 1.8', '"x": 1.9, "y": 0, "z": 0'))
        self.expect_err(ICE_VAL_BASE.replace('"x": -1.8, "y": 0, "z": 1.8', '"x": 2.0, "y": 0, "z": 0'),
                        'Ch6_IceVal', 'Room_R', 'Ice_R_2')
        # Window overlap
        self.expect_err(ICE_VAL_BASE.replace('"x": -1.8, "y": 0, "z": 1.8', '"x": 1.4, "y": 0.8, "z": -2.2'),
                        'Ch6_IceVal', 'Room_R', 'Ice_R_2')
        # Aperture overlap
        with_ap = ICE_VAL_BASE.replace('"ice": [',
                                       '"apertures": [ { "id": "Ap_1", "wall": "Ceiling", "offset": 2.0, "offsetZ": 2.0, "size": 1.2 } ], "ice": [')
        run(with_ap)
        self.expect_err(with_ap.replace('"x": -1.8, "y": 0, "z": 1.8', '"x": 2.0, "y": 3.0, "z": 2.0'),
                        'Ch6_IceVal', 'Room_R', 'Ice_R_2')
        # Fixture overlap
        with_fix = ICE_VAL_BASE.replace('"ice": [',
                                        '"fixtures": [ { "id": "Blk_1", "type": "Block", "center": { "x": 2.0, "y": 0.5, "z": 2.0 }, "size": { "x": 1, "y": 1, "z": 1 } } ], "ice": [')
        run(with_fix)
        self.expect_err(with_fix.replace('"x": -1.8, "y": 0, "z": 1.8', '"x": 2.0, "y": 0, "z": 2.0'),
                        'Ch6_IceVal', 'Room_R', 'Ice_R_2')
        # Box object overlap (sitting on top is valid in ICE_VAL_BASE; sinking into ice fails)
        self.expect_err(ICE_VAL_BASE.replace('"x": -1.8, "y": 0.6, "z": 1.8', '"x": -1.8, "y": 0.4, "z": 1.8'),
                        'Ch6_IceVal', 'Room_R', 'Ice_R_2')

    def test_melt_from_rules(self):
        self.expect_err(ICE_VAL_BASE.replace('"meltFrom": ["R_1"]', '"meltFrom": []'), 'Ch6_IceVal', 'Room_R', 'Ice_R_1')
        self.expect_err(ICE_VAL_BASE.replace('"meltFrom": ["R_1"]', '"meltFrom": ["P_1"]'), 'Ch6_IceVal', 'Room_R', 'Ice_R_1')
        self.expect_err(
            ICE_VAL_BASE.replace('"R_1", "wall": "East", "offset": 0, "kind": "Reconfigurable"',
                                 '"R_1", "wall": "East", "offset": 0, "kind": "Fold"'),
            'Ch6_IceVal', 'Room_R', 'Ice_R_1')
        self.expect_err(
            ICE_VAL_BASE.replace('"R_1", "wall": "East", "offset": 0, "kind": "Reconfigurable"',
                                 '"R_1", "wall": "East", "offset": 0, "kind": "Reconfigurable", "type": "Alt"'),
            'Ch6_IceVal', 'Room_R', 'Ice_R_1')
        self.expect_err(ICE_VAL_BASE.replace('"meltFrom": ["R_1"]', '"meltFrom": ["R_4"]'), 'Ch6_IceVal', 'Room_R', 'Ice_R_1')
        zoned = ICE_VAL_BASE.replace('"connections": [',
            '"zones": [\n'
            '  { "id": "Z1", "rooms": ["Room_P"], "checkpoints": [{ "id": "CP1", "roomId": "Room_P", "center": {"x":0,"y":0,"z":0}, "size": {"x":2,"y":2,"z":2}, "spawn": {"x":0,"y":0,"z":0} }] },\n'
            '  { "id": "Z2", "rooms": ["Room_R", "Room_L"], "checkpoints": [{ "id": "CP2", "roomId": "Room_R", "center": {"x":0,"y":0,"z":0}, "size": {"x":2,"y":2,"z":2}, "spawn": {"x":0,"y":0,"z":-2} }] }\n'
            '],\n"connections": [')
        self.expect_err(zoned, 'Ch6_IceVal', 'Room_R', 'Ice_R_1')


ICE_FLOOR_VAL_BASE = """{
  "levelId": "Ch6_IceFVal",
  "playerSpawn": { "position": { "x": 0, "y": 0, "z": 0 } },
  "slideSpeed": 3.0,
  "rooms": [
    { "roomId": "Room_V", "position": { "x": 0, "y": 0, "z": 0 }, "size": { "x": 6, "y": 4, "z": 6 },
      "doors": [ { "socketId": "D_E", "wall": "East", "offset": 0, "kind": "Fixed" } ],
      "iceFloors": [
        { "id": "IceF_1", "face": "Floor", "center": { "x": 1.5, "y": 0, "z": 0 }, "size": { "x": 3.0, "y": 0, "z": 1.2 } }
      ] }
  ]
}"""


class Ch6IceFloorValidationTests(unittest.TestCase):
    def expect_err(self, text, *fragments):
        with self.assertRaises(check_level_json.Err) as caught:
            run(text)
        for f in fragments:
            self.assertIn(f, str(caught.exception))

    def test_sandbox_snow_inn_ice_01_validates(self):
        path = os.path.join(LEVELS, 'Sandbox_SnowInn_Ice_01.json')
        with open(path) as f:
            text = f.read()
        home, _ = run(text)
        self.assertEqual('Room_A', home)

    def test_valid_touching_sill_and_slide_speed_bounds(self):
        run(ICE_FLOOR_VAL_BASE)
        run(ICE_FLOOR_VAL_BASE.replace('"slideSpeed": 3.0', '"slideSpeed": 1.0'))
        run(ICE_FLOOR_VAL_BASE.replace('"slideSpeed": 3.0', '"slideSpeed": 6.0'))
        self.expect_err(ICE_FLOOR_VAL_BASE.replace('"slideSpeed": 3.0', '"slideSpeed": 0.5'), 'Ch6_IceFVal', 'slideSpeed')
        self.expect_err(ICE_FLOOR_VAL_BASE.replace('"slideSpeed": 3.0', '"slideSpeed": 7'), 'Ch6_IceFVal', 'slideSpeed')

    def test_ice_floor_rules_negative(self):
        self.expect_err(ICE_FLOOR_VAL_BASE.replace('"id": "IceF_1", ', ''), 'Ch6_IceFVal', 'Room_V', '#0')
        dup = ICE_FLOOR_VAL_BASE.replace(
            '{ "id": "IceF_1", "face": "Floor", "center": { "x": 1.5, "y": 0, "z": 0 }, "size": { "x": 3.0, "y": 0, "z": 1.2 } }',
            '{ "id": "IceF_1", "face": "Floor", "center": { "x": 1.5, "y": 0, "z": 0 }, "size": { "x": 3.0, "y": 0, "z": 1.2 } },\n'
            '{ "id": "IceF_1", "face": "Floor", "center": { "x": -1.5, "y": 0, "z": 0 }, "size": { "x": 1.0, "y": 0, "z": 1.0 } }'
        )
        self.expect_err(dup, 'Ch6_IceFVal', 'Room_V', 'IceF_1', 'duplicate')
        self.expect_err(ICE_FLOOR_VAL_BASE.replace('"x": 1.5', '"x": 2.0'), 'Ch6_IceFVal', 'Room_V', 'IceF_1', 'inside the Floor face')
        self.expect_err(
            ICE_FLOOR_VAL_BASE.replace('"face": "Floor", "center": { "x": 1.5, "y": 0, "z": 0 }, "size": { "x": 3.0, "y": 0, "z": 1.2 }',
                                       '"face": "North", "center": { "x": 0, "y": 2.0, "z": 0 }, "size": { "x": 2.0, "y": 1.0, "z": 0 }'),
            'Ch6_IceFVal', 'Room_V', 'IceF_1', 'cannot rotate'
        )
        with_hatch = (ICE_FLOOR_VAL_BASE
                      .replace('"wall": "East", "offset": 0, "kind": "Fixed"',
                               '"wall": "Floor", "offset": 0, "offsetZ": 0, "up": "North", "kind": "Fixed"')
                      .replace('"x": 1.5', '"x": 0.0'))
        self.expect_err(with_hatch, 'Ch6_IceFVal', 'Room_V', 'IceF_1', 'overlaps the opening of door')
        overlap = ICE_FLOOR_VAL_BASE.replace(
            '{ "id": "IceF_1", "face": "Floor", "center": { "x": 1.5, "y": 0, "z": 0 }, "size": { "x": 3.0, "y": 0, "z": 1.2 } }',
            '{ "id": "IceF_1", "face": "Floor", "center": { "x": 1.5, "y": 0, "z": 0 }, "size": { "x": 3.0, "y": 0, "z": 1.2 } },\n'
            '{ "id": "IceF_2", "face": "Floor", "center": { "x": 0.5, "y": 0, "z": 0 }, "size": { "x": 1.0, "y": 0, "z": 1.0 } }'
        )
        self.expect_err(overlap, 'Ch6_IceFVal', 'Room_V', 'IceF_2', 'overlaps ice floor')


class Ch6StandingDoorsCheckTest(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        path = os.path.join(LEVELS, 'Sandbox_SnowInn_TwoFace_01.json')
        with open(path) as f:
            cls.sandbox_text = f.read()
        cls.sandbox = json.loads(cls.sandbox_text)

    def _mut(self):
        return copy.deepcopy(self.sandbox)

    def _expect_fail(self, level, *fragments, prefix="Level 'Sandbox_SnowInn_TwoFace_01': room 'Room_Y' standing door 'TF_Y_1': "):
        with self.assertRaises(check_level_json.Err) as ctx:
            check_level_json.check(level)
        msg = str(ctx.exception)
        if prefix:
            self.assertTrue(msg.startswith(prefix), msg)
        for frag in fragments:
            self.assertIn(frag, msg)
        return msg

    def test_sandbox_passes_check_level_json(self):
        home, _ = check_level_json.check(self._mut(), self.sandbox_text)
        self.assertEqual(home, 'Room_Y')

    def test_rule1_id_required_and_unique(self):
        lv = self._mut()
        lv['rooms'][0]['standingDoors'][0]['id'] = ''
        self._expect_fail(lv, 'id', prefix="Level 'Sandbox_SnowInn_TwoFace_01': room 'Room_Y' standing door '#0': ")

        lv = self._mut()
        lv['rooms'][0]['standingDoors'].append({
            'id': 'TF_Y_1',
            'center': {'x': 4.0, 'y': 0.0, 'z': 0.0},
            'facing': 'North',
            'front': {'socketId': 'Socket_Y_03', 'kind': 'Fixed'},
            'back': {'socketId': 'Socket_Y_04', 'kind': 'Fixed'},
        })
        self._expect_fail(lv, 'duplicate')

    def test_rule2_room_not_rotatable_not_scalable_gravity_minus_y(self):
        lv = self._mut()
        lv['rooms'][0]['rotation'] = {'allowedAxes': ['X']}
        self._expect_fail(lv, 'rotatable')

        lv = self._mut()
        lv['rooms'][0]['scale'] = {'levels': ['Half', 'One'], 'initial': 'One'}
        self._expect_fail(lv, 'scalable')

        lv = self._mut()
        lv['rooms'][0]['gravity'] = {'x': 1.0, 'y': 0.0, 'z': 0.0}
        self._expect_fail(lv, 'gravity')

    def test_rule3_facing_cardinal_case_insensitive(self):
        lv = self._mut()
        lv['rooms'][0]['standingDoors'][0]['facing'] = 'east'
        check_level_json.check(lv)

        lv = self._mut()
        lv['rooms'][0]['standingDoors'][0]['facing'] = 'Ceiling'
        self._expect_fail(lv, 'facing')

    def test_rule4_center_y_must_be_zero(self):
        lv = self._mut()
        lv['rooms'][0]['standingDoors'][0]['center']['y'] = 0.5
        self._expect_fail(lv, 'center.y')

    def test_rule5_interior_and_overlap_checks(self):
        # Outside room interior
        lv = self._mut()
        lv['rooms'][0]['standingDoors'][0]['center']['z'] = 6.5
        self._expect_fail(lv, 'interior')

        # Overlaps fixture (Block)
        lv = self._mut()
        lv['rooms'][0]['fixtures'].append({
            'id': 'Crate_Block', 'type': 'Block',
            'center': {'x': 0.0, 'y': 0.5, 'z': 1.5}, 'size': {'x': 1.0, 'y': 1.0, 'z': 1.0}
        })
        self._expect_fail(lv, 'Crate_Block')

        # Touching clearance box is fine (z=1.6 + 0.5 = 2.1)
        lv = self._mut()
        lv['rooms'][0]['fixtures'].append({
            'id': 'Crate_Touch', 'type': 'Block',
            'center': {'x': 0.0, 'y': 0.5, 'z': 2.1}, 'size': {'x': 1.0, 'y': 1.0, 'z': 1.0}
        })
        check_level_json.check(lv)

        # Overlaps another standing door
        lv = self._mut()
        lv['rooms'][0]['standingDoors'].append({
            'id': 'TF_Y_2',
            'center': {'x': 0.0, 'y': 0.0, 'z': 2.5},
            'facing': 'North',
            'front': {'socketId': 'Socket_Y_03', 'kind': 'Fixed'},
            'back': {'socketId': 'Socket_Y_04', 'kind': 'Fixed'},
        })
        self._expect_fail(lv, 'TF_Y_1', prefix="Level 'Sandbox_SnowInn_TwoFace_01': room 'Room_Y' standing door 'TF_Y_2': ")

        # Overlaps level object in same room
        lv = self._mut()
        lv['objects'] = [{'id': 'Box_1', 'type': 'Box', 'roomId': 'Room_Y',
                          'position': {'x': 0.0, 'y': 0.0, 'z': 1.5}, 'size': 1.0}]
        self._expect_fail(lv, 'Box_1')

    def test_rule6_socket_ids_required_different_and_unique(self):
        lv = self._mut()
        lv['rooms'][0]['standingDoors'][0]['front']['socketId'] = ''
        self._expect_fail(lv, 'socketId')

        lv = self._mut()
        lv['rooms'][0]['standingDoors'][0]['back']['socketId'] = 'Socket_Y_01'
        self._expect_fail(lv, 'different')

        lv = self._mut()
        lv['rooms'][0]['standingDoors'][0]['back']['socketId'] = 'Socket_K_01'
        self._expect_fail(lv, 'Socket_K_01')

    def test_rule7_kind_fixed_or_reconfigurable_only(self):
        for bad_kind in ('Fold', 'Cut', 'Portal'):
            lv = self._mut()
            lv['rooms'][0]['standingDoors'][0]['back']['kind'] = bad_kind
            self._expect_fail(lv, bad_kind)

    def test_rule8_passes_and_max_object_size_need_object_traversal(self):
        lv = self._mut()
        lv['rooms'][0]['standingDoors'][0]['back']['passes'] = 'PlayerOnly'
        self._expect_fail(lv, 'objectTraversal')

        lv = self._mut()
        lv['rooms'][0]['standingDoors'][0]['back']['maxObjectSize'] = 1.0
        self._expect_fail(lv, 'objectTraversal')

        lv['objectTraversal'] = True
        check_level_json.check(lv)

    def test_rule9_same_standing_door_connection_rejected(self):
        lv = self._mut()
        lv['connections'] = [{'a': 'Socket_Y_01', 'b': 'Socket_Y_02'}]
        self._expect_fail(lv, 'front and back of the same standing door cannot be connected')

    def test_rule10_no_sun_apertures_or_sensor_in_p1(self):
        lv = self._mut()
        lv['sun'] = {'direction': {'x': 0.0, 'y': -1.0, 'z': 0.0}}
        self._expect_fail(lv, 'sun', 'P1', prefix="Level 'Sandbox_SnowInn_TwoFace_01': ")

        lv = self._mut()
        lv['rooms'][1]['apertures'] = [{'id': 'Ap_1', 'wall': 'North', 'offset': 0.0, 'elevation': 1.0}]
        self._expect_fail(lv, 'sun', 'P1', prefix="Level 'Sandbox_SnowInn_TwoFace_01': ")

        lv = self._mut()
        lv['rooms'][1].setdefault('fixtures', []).append({
            'id': 'Sen_1', 'type': 'Sensor', 'face': 'North', 'center': {'x': 0.0, 'y': 1.0, 'z': 0.0}
        })
        self._expect_fail(lv, 'sun', 'P1', prefix="Level 'Sandbox_SnowInn_TwoFace_01': ")


if __name__ == '__main__':
    unittest.main()
