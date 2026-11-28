"""check_ch6.py / check_level_json.py chapter 6 P0 entry: the new keys are accepted, unknown / duplicate keys inside
chapter 6 objects are reported with the level and room (mirrors Assets/_Project/Tests/EditMode/Ch6P0Tests.cs), and
every existing level still passes the key check."""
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
                 { "socketId": "R_2", "wall": "Floor", "offset": 0, "offsetZ": 0, "up": "North" } ],
      "ice": [ { "id": "Ice_R_1", "seal": "R_2", "meltFrom": ["R_1"] },
               { "id": "Ice_R_2", "center": { "x": 1.5, "y": 0, "z": 1.5 }, "size": { "x": 1.2, "y": 0.6, "z": 1.2 }, "meltFrom": ["R_1"] } ],
      "standingDoors": [ { "id": "TF_R_1", "center": { "x": -1.5, "y": 0, "z": 0 }, "facing": "East",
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
            self.assertFalse(check_ch6.has_ch6_data(json.loads(text)), path)


if __name__ == '__main__':
    unittest.main()
