"""check_ch5.py / check_level_json.py chapter 5 validation, mirroring Assets/_Project/Tests/EditMode/Ch5LayoutTests.cs
(same base level as Ch5TestLevels.Base, same mutations, same expected message fragments)."""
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

import check_ch5  # noqa: E402
import check_level_json  # noqa: E402

LEVELS = os.path.join(ROOT, 'Assets', '_Project', 'Data', 'Levels')

BASE = """{
  "levelId": "Ch5_T",
  "abilities": { "scale": true },
  "rooms": [
    { "roomId": "Room_S", "position": { "x": 0, "y": 0, "z": 0 }, "size": { "x": 8, "y": 4, "z": 8 }, "ceiling": true,
      "scale": { "levels": ["Half", "One", "Double"], "initial": "One" },
      "doors": [ { "socketId": "S_1", "wall": "North", "offset": 0, "kind": "Reconfigurable" } ] },
    { "roomId": "Room_H", "position": { "x": 40, "y": 0, "z": 0 }, "size": { "x": 20, "y": 10, "z": 32 }, "ceiling": true,
      "doors": [ { "socketId": "H_1", "wall": "South", "offset": 0, "kind": "Reconfigurable" },
                 { "socketId": "H_2", "wall": "East", "offset": 0, "concealed": true } ] }
  ],
  "connections": [ { "a": "S_1", "b": "H_1" } ],
  "figures": [
    { "id": "F_1", "shape": "Door", "socket": "H_2",
      "eye": { "x": 40, "y": 1.65, "z": -8 }, "lookAt": { "x": 50, "y": 1.65, "z": 0 } },
    { "id": "F_2", "shape": "Bridge", "eye": { "x": 40, "y": 1.65, "z": 0 }, "lookAt": { "x": 40, "y": 0, "z": 10 },
      "from": { "x": 35, "y": 4, "z": 6 }, "to": { "x": 45, "y": 4, "z": 6 }, "width": 1.6, "pit": "Pit_B" }
  ],
  "pits": [ { "id": "Pit_B", "roomId": "Room_H", "center": { "x": 40, "y": 0, "z": 8 },
             "size": { "x": 20, "y": 1, "z": 4 }, "returnTo": { "x": 40, "y": 0, "z": 4 } } ],
  "mirrors": [ { "id": "M_1", "roomId": "Room_H", "position": { "x": 40, "y": 8, "z": -14 }, "tilt": 25.67,
                "yawRange": [-37.5, 37.5], "initialYaw": -37.5,
                "cranks": [ { "id": "C_1", "position": { "x": 42, "y": 0.5, "z": -12 } } ] } ],
  "shadowSurfaces": [ { "id": "SS_1", "roomId": "Room_H", "rule": "Shadow", "y": 4,
                       "area": { "xMin": 31, "xMax": 49, "zMin": -6, "zMax": 10 } } ],
  "casters": [ { "id": "P1", "roomId": "Room_H", "center": { "x": 37, "y": 7, "z": -2 }, "size": { "x": 1.6, "y": 6, "z": 1.6 } } ]
}"""


def read(path):
    with open(path) as f:
        return f.read()


def base():
    return json.loads(BASE)


def room(level, rid):
    return next(r for r in level['rooms'] if r['roomId'] == rid)


def door(level, sid):
    return next(d for r in level['rooms'] for d in r.get('doors', []) if d['socketId'] == sid)


def vec(x, y, z):
    return dict(x=x, y=y, z=z)


class Ch5CheckTests(unittest.TestCase):
    def invalid(self, level, *parts):
        with self.assertRaises(check_ch5.Ch5Error) as ctx:
            check_ch5.check(level)
        for part in parts:
            self.assertIn(part, str(ctx.exception))
        return str(ctx.exception)

    def test_base_is_valid(self):
        warnings = check_ch5.check(base())
        self.assertIsInstance(warnings, list)

    # ---- §1.2 scale
    def test_scale_levels(self):
        for levels, initial, expected in ((['One'], 'One', 'at least two'), (['One', 'One'], 'One', 'twice'),
                                          (['One', 'Triple'], 'One', 'Triple'), (['Half', 'One'], 'Double', 'not one of')):
            level = base()
            room(level, 'Room_S')['scale'] = dict(levels=levels, initial=initial)
            msg = self.invalid(level, 'Ch5_T', 'Room_S', expected)
            self.assertTrue(msg.startswith("Level 'Ch5_T': Room 'Room_S': "), msg)

    def test_initial_needs_levels(self):
        level = base()
        room(level, 'Room_S')['scale'] = dict(initial='Half')
        self.invalid(level, 'Room_S', 'needs scale.levels')

    def test_scale_excludes_rotation_windows_cut_exterior(self):
        level = base()
        s = room(level, 'Room_S')
        s['size'] = vec(8, 8, 8)
        s['rotation'] = dict(allowedAxes=['X'])
        self.invalid(level, 'Room_S', 'rotation')
        level = base()
        room(level, 'Room_S')['windows'] = [dict(wall='South', width=2, height=1)]
        self.invalid(level, 'Room_S', 'windows')
        level = base()
        room(level, 'Room_S')['doors'].append(dict(socketId='S_cut', wall='East', kind='Cut'))
        self.invalid(level, 'Room_S', 'Cut')
        level = base()
        room(level, 'Room_S')['type'] = 'Exterior'
        self.invalid(level, 'Room_S', 'exterior')

    def test_double_envelope_must_be_clear(self):
        level = base()
        level['rooms'].append(dict(roomId='Room_N', position=vec(8, 0, 0), size=vec(4, 4, 4)))
        self.invalid(level, 'Room_S', 'envelope', 'Room_N')
        room(level, 'Room_S')['scale']['levels'] = ['Half', 'One']
        check_ch5.check(level)  # without Double the envelope is the x1 shell
        room(level, 'Room_N')['position'] = vec(8.5 + 2.25, 0, 0)
        room(level, 'Room_S')['scale']['levels'] = ['Half', 'One', 'Double']
        check_ch5.check(level)  # touching the x2 envelope is fine

    def test_envelope_treats_other_scalable_rooms_at_their_largest(self):
        level = base()
        room(level, 'Room_S')['scale']['levels'] = ['Half', 'One']
        level['rooms'].append(dict(roomId='Room_T', position=vec(10, 0, 0), size=vec(8, 4, 8),
                                   scale=dict(levels=['One', 'Double'])))
        self.invalid(level, 'Room_T', 'envelope', 'Room_S')

    def test_floor_hatch_needs_exit_clearance_at_every_level(self):
        level = base()
        room(level, 'Room_S')['doors'].append(dict(socketId='S_hatch', wall='Floor', up='North'))
        level['rooms'].append(dict(roomId='Room_U', position=vec(0, -4.75, 0), size=vec(8, 4, 8), ceiling=True,
                                   doors=[dict(socketId='U_hatch', wall='Ceiling', up='North')]))
        self.invalid(level, 'Room_S', 'S_hatch', 'exit clearance', 'Room_U')
        level['connections'].append(dict(a='S_hatch', b='U_hatch'))
        check_ch5.check(level)  # a permanent Fixed <-> Fixed partner is the door's own other side

    def test_clearance_box_scales_with_the_room(self):
        level = base()
        s = room(level, 'Room_S')
        d = s['doors'][0]
        lo1, hi1 = check_ch5.door_clearance_box(s, d, 1.0)
        lo2, hi2 = check_ch5.door_clearance_box(s, d, 2.0)
        self.assertAlmostEqual(lo1[2], 4.25, places=4)
        self.assertAlmostEqual(hi1[2] - lo1[2], 0.225 + 0.01, places=4)
        self.assertAlmostEqual(hi1[0] - lo1[0], 2.2, places=4)
        self.assertAlmostEqual(lo2[2], 8.5, places=4)
        self.assertAlmostEqual(hi2[0] - lo2[0], 4.4, places=4)
        self.assertAlmostEqual((lo1[1] + hi1[1]) / 2, 1.1, places=4)

    # ---- §2.2 figures, pits, concealed sockets
    def test_figure_socket_must_be_concealed_and_every_concealed_socket_needs_a_figure(self):
        level = base()
        door(level, 'H_2')['concealed'] = False
        self.invalid(level, "figure 'F_1'", 'H_2', 'concealed')
        level = base()
        del level['figures'][0]
        self.invalid(level, "concealed socket 'H_2'", 'no door figure')
        level = base()
        level['figures'][0]['socket'] = 'Nope'
        self.invalid(level, "figure 'F_1'", "unknown socket 'Nope'")
        level = base()
        f = level['figures'][0]
        level['figures'].append(dict(id='F_3', shape='Door', socket='H_2', eye=f['eye'], lookAt=f['lookAt']))
        self.invalid(level, "figure 'F_3'", "already revealed by figure 'F_1'")

    def test_concealed_only_on_fixed_or_red_doors(self):
        level = base()
        door(level, 'H_2')['kind'] = 'Fold'
        msg = self.invalid(level, 'H_2', 'Fixed / Reconfigurable')
        self.assertEqual(msg, "Level 'Ch5_T': Room 'Room_H': Door 'H_2': only Fixed / Reconfigurable doors can be concealed.")

    def test_tolerances_are_ranged(self):
        for field, value in (('posTolerance', 0.1), ('posTolerance', 0.7), ('angleTolerance', 3), ('angleTolerance', 21),
                             ('hold', 0)):
            level = base()
            level['figures'][0][field] = value
            self.invalid(level, "figure 'F_1'", field)
        level = base()
        level['figures'][0]['posTolerance'] = 0.7
        self.assertEqual(self.invalid(level), "Level 'Ch5_T': figure 'F_1': posTolerance 0.7 must be in [0.15, 0.6].")

    def test_shape_standpoint_and_bridge(self):
        level = base()
        level['figures'][0]['shape'] = 'Arch'
        self.invalid(level, "figure 'F_1'", "unknown shape 'Arch'")
        level = base()
        level['figures'][0]['eye'] = vec(20, 1.65, 0)
        msg = self.invalid(level, "figure 'F_1'", 'not inside any room')
        self.assertIn('(20.00, 1.65, 0.00)', msg)
        level = base()
        level['figures'][0]['eye'] = vec(40, 1.65, -15.6)
        self.invalid(level, "figure 'F_1'", 'doorway zone', 'H_1')
        level = base()
        level['figures'][1]['pit'] = 'Nope'
        self.invalid(level, "figure 'F_2'", "unknown pit 'Nope'")
        level = base()
        level['figures'][1]['to'] = level['figures'][1]['from']
        self.invalid(level, "figure 'F_2'", 'apart')
        level = base()
        level['figures'][1]['socket'] = 'H_2'
        self.invalid(level, "figure 'F_2'", 'cannot name a socket')

    def test_pose_must_be_a_reachable_pose_of_a_rotatable_room(self):
        from pose24 import turn
        level = base()
        level['figures'][1]['pose'] = dict(roomId='Room_H', pose=0)
        self.invalid(level, "figure 'F_2'", 'not rotatable')
        level = base()
        level['rooms'].append(dict(roomId='Room_R', position=vec(80, 0, 0), size=vec(8, 8, 8), ceiling=True,
                                   rotation=dict(allowedAxes=['X'])))
        level['figures'][1]['pose'] = dict(roomId='Room_R', pose=turn(0, 'X', 1))
        check_ch5.check(level)
        level['figures'][1]['pose']['pose'] = turn(0, 'Y', 1)
        self.invalid(level, "figure 'F_2'", 'cannot be reached', 'Room_R')
        level['figures'][1]['pose']['pose'] = 24
        self.invalid(level, "figure 'F_2'", 'out of range')
        room(level, 'Room_R')['rotation']['allowedAxes'].append('Z')
        level['figures'][1]['pose']['pose'] = turn(0, 'Y', 1)
        check_ch5.check(level)  # two axes reach all 24 poses

    def test_figures_do_not_combine_with_scale(self):
        level = base()
        level['figures'][1]['eye'] = vec(0, 1.65, -2)
        level['figures'][1]['lookAt'] = vec(0, 1.65, 3)
        self.invalid(level, "figure 'F_2'", "scalable room 'Room_S'")

    def test_pits(self):
        level = base()
        level['pits'][0]['roomId'] = 'Room_S'
        self.invalid(level, "pit 'Pit_B'", 'neither rotatable nor scalable')
        level = base()
        level['pits'][0]['returnTo'] = vec(0, 0, 0)
        self.invalid(level, "pit 'Pit_B'", 'returnTo')
        level = base()
        level['pits'].append(dict(id='Pit_B', roomId='Room_H', center=vec(40, 0, 0), size=vec(1, 1, 1), returnTo=vec(40, 0, 0)))
        self.invalid(level, "duplicate pit id 'Pit_B'")

    # ---- §3.2 mirrors, surfaces, casters
    def test_mirrors(self):
        level = base()
        level['mirrors'][0]['yawRange'] = [10]
        self.invalid(level, "mirror 'M_1'", 'yawRange must be [min, max]')
        level = base()
        level['mirrors'][0]['initialYaw'] = 50
        self.invalid(level, "mirror 'M_1'", 'initialYaw 50', 'outside yawRange')
        level = base()
        level['mirrors'][0]['cranks'] = []
        self.invalid(level, "mirror 'M_1'", 'crank')
        level = base()
        level['mirrors'][0]['cranks'].append(dict(id='C_1', position=vec(41, 0.5, -12)))
        self.invalid(level, "mirror 'M_1'", "duplicate crank id 'C_1'")
        level = base()
        level['mirrors'][0]['roomId'] = 'Room_S'
        level['mirrors'][0]['position'] = vec(0, 2, 0)
        self.invalid(level, "mirror 'M_1'", 'neither rotatable nor scalable')

    def test_yaw_steps_is_rejected(self):
        level = base()
        level['mirrors'][0]['yawSteps'] = [-37.5, -12.5, 12.5, 37.5]
        msg = self.invalid(level, "mirror 'M_1'", 'yawSteps is no longer supported; use yawRange + initialYaw.')
        self.assertEqual(msg, "Level 'Ch5_T': mirror 'M_1': yawSteps is no longer supported; use yawRange + initialYaw.")
        raw = BASE.replace('"yawRange": [-37.5, 37.5], "initialYaw": -37.5,',
                           '"yawSteps": [-37.5, -12.5, 12.5, 37.5], "initial": 0,')
        with self.assertRaises(check_ch5.Ch5Error) as ctx:
            check_ch5.check_keys(raw)
        self.assertEqual(str(ctx.exception),
                         "Level 'Ch5_T': mirror 'M_1': yawSteps is no longer supported; use yawRange + initialYaw.")

    def test_continuous_mirrors(self):
        """Ch5_Mirror_Continuous_Amendment §2: yawRange [min, max] + initialYaw is required for every mirror."""
        def continuous(lo=-40.0, hi=40.0, y0=-40.0):
            level = base()
            m = level['mirrors'][0]
            m['yawRange'] = [lo, hi]
            m['initialYaw'] = y0
            return level
        check_ch5.check(continuous())
        level = continuous()
        del level['mirrors'][0]['initialYaw']
        check_ch5.check(level)                       # initialYaw defaults to 0 (JsonUtility), which must be in range
        self.assertEqual(check_ch5.initial_yaw(level['mirrors'][0]), 0.0)
        level = continuous(10, 40, 20)
        del level['mirrors'][0]['initialYaw']
        self.invalid(level, "mirror 'M_1'", 'initialYaw 0 is outside yawRange [10, 40]')
        self.invalid(continuous(10, 10, 10), "mirror 'M_1'", 'min < max')
        self.invalid(continuous(-100, 90, 0), "mirror 'M_1'", 'more than 180 degrees (set wideRange for up to 360).')
        level = continuous(-180, 90, -180)               # user 2026-11-24 (zone H): wideRange allows up to 360
        level['mirrors'][0]['wideRange'] = True
        check_ch5.check(level)
        level = continuous(-200, 200, 0)
        level['mirrors'][0]['wideRange'] = True
        self.invalid(level, "mirror 'M_1'", 'more than 360 degrees.')
        self.invalid(continuous(-40, 40, 41), "mirror 'M_1'", 'initialYaw 41', 'outside yawRange')
        level = base()
        del level['mirrors'][0]['yawRange']
        self.invalid(level, "mirror 'M_1'", 'yawRange must be [min, max]')
        level = continuous()
        level['mirrors'][0]['yawRange'] = [10]
        self.invalid(level, "mirror 'M_1'", 'yawRange must be [min, max]')
        level = continuous(-40, 40, 0)
        level['sun'] = dict(direction=vec(1, -0.3, 0))       # low sun: the west half of the range sends the light upward
        self.invalid(level, "shadow surface 'SS_1'", "mirror 'M_1' yaw -40", 'upward')
        level = continuous(20, 40, 20)
        level['sun'] = dict(direction=vec(1, -0.3, 0))
        check_ch5.check(level)

    def test_yaw_samples_cover_the_range_every_quarter_degree(self):
        m = dict(yawRange=[-10.0, 10.0])
        ys = check_ch5.yaw_samples(m)
        self.assertEqual(len(ys), 81)
        self.assertEqual((ys[0], ys[1], ys[-1]), (-10.0, -9.75, 10.0))
        ys = check_ch5.yaw_samples(dict(yawRange=[0.1, 1.0]))   # an end off the grid is its own sample
        self.assertEqual(ys, [0.1, 0.35, 0.6, 0.85, 1.0])

    def test_window_width_rule(self):
        """§3: a window under 5 degrees may only offer what a neighbour offers (per box placement)."""
        A, B, AB = {('S', 'a', 'b')}, {('S', 'c', 'd')}, {('S', 'a', 'b'), ('S', 'c', 'd')}
        ok = [(-40, -10, (A,)), (-9.75, -8, (set(),)), (-7.75, 20, (B,))]
        check_ch5.check_windows('L', 'M', ok)                               # a narrow gap that offers nothing
        check_ch5.check_windows('L', 'M', [(-40, -10, (A,)), (-9.75, -9.75, (A,)), (-9.5, 0, (AB,))])
        with self.assertRaises(check_ch5.Ch5Error) as ctx:                  # 1.5 degrees where both bridges hold
            check_ch5.check_windows('L', 'M', [(-40, -10, (A,)), (-9.75, -8.25, (AB,)), (-8, 20, (B,))])
        self.assertIn("mirror 'M': window [-9.75, -8.25] is 1.5 degrees wide (< 5)", str(ctx.exception))
        self.assertIn('a new combination', str(ctx.exception))
        with self.assertRaises(check_ch5.Ch5Error) as ctx:                  # a shortcut only in a sliver
            check_ch5.check_windows('L', 'M', [(-40, -10, (A,)), (-9.75, -9.5, (A | {('S', 'x', 'y')},)), (-9.25, 20, (A,))])
        self.assertIn("('S', 'x', 'y')", str(ctx.exception))
        check_ch5.check_windows('L', 'M', [(-40, -10, (A,)), (-9.75, -4.75, (AB,)), (-4.5, 20, (B,))])   # exactly 5
        # per placement: the sliver matches the neighbour without the box but adds a link with it
        with self.assertRaises(check_ch5.Ch5Error):
            check_ch5.check_windows('L', 'M', [(-40, -10, (A, A)), (-9.75, -9.5, (A, AB)), (-9.25, 20, (A, A))])

    def test_shadow_surfaces(self):
        level = base()
        level['shadowSurfaces'][0]['rule'] = 'Dark'
        self.invalid(level, "shadow surface 'SS_1'", "unknown rule 'Dark'")
        level = base()
        level['shadowSurfaces'][0]['area']['xMax'] = 48.03
        self.assertEqual(self.invalid(level, "shadow surface 'SS_1'", 'grid'),
                         "Level 'Ch5_T': shadow surface 'SS_1': area edge 48.03 is not on the 0.0625 m grid.")
        level = base()
        level['shadowSurfaces'][0]['area']['xMax'] = 51
        self.invalid(level, "shadow surface 'SS_1'", "inside room 'Room_H'")
        level = base()
        level['shadowSurfaces'][0]['y'] = 12
        self.invalid(level, "shadow surface 'SS_1'", 'between the floor and the top')
        level = base()
        level['shadowSurfaces'][0]['pitReturn'] = 'Nope'
        self.invalid(level, "shadow surface 'SS_1'", "unknown pit 'Nope'")
        level = base()
        level['shadowSurfaces'][0]['mirror'] = 'M_9'
        self.invalid(level, "shadow surface 'SS_1'", "unknown mirror 'M_9'")
        level = base()
        level['mirrors'].append(dict(id='M_2', roomId='Room_H', position=vec(45, 8, -14), yawRange=[0, 10], initialYaw=0,
                                     cranks=[dict(id='C_2', position=vec(44, 0.5, -12))]))
        self.invalid(level, "shadow surface 'SS_1'", 'exactly one mirror')
        level['shadowSurfaces'][0]['mirror'] = 'M_2'
        check_ch5.check(level)
        level = base()
        level['sun'] = dict(direction=vec(0, 1, 0.2))
        self.invalid(level, "shadow surface 'SS_1'", 'upward')
        level = base()
        level['shadowSurfaces'][0]['roomId'] = 'Room_S'
        self.invalid(level, "shadow surface 'SS_1'", 'neither rotatable nor scalable')

    def test_casters(self):
        level = base()
        level['casters'][0]['roomId'] = 'Room_S'
        level['casters'][0]['center'] = vec(0, 1, 0)
        self.invalid(level, "caster 'P1'", 'no shadow surface')
        level = base()
        level['casters'][0]['size'] = vec(1, 0, 1)
        self.assertEqual(self.invalid(level, "caster 'P1'", 'non-positive size'),
                         "Level 'Ch5_T': caster 'P1' has non-positive size (1.00, 0.00, 1.00).")
        level = base()
        level['casters'][0]['center'] = vec(37, 9, -2)
        self.invalid(level, "caster 'P1'", "inside room 'Room_H'")

    # ---- unknown / duplicate keys (LevelJsonKeys)
    def test_unknown_keys_name_the_level_and_the_item(self):
        cases = [('"id": "F_1", "shape"', '"id": "F_1", "widht": 2, "shape"', "figure 'F_1'", 'widht'),
                 ('"eye": { "x": 40, "y": 1.65, "z": -8 }', '"eye": { "w": 1, "x": 40, "y": 1.65, "z": -8 }', "figure 'F_1' 'eye'", "'w'"),
                 ('"id": "Pit_B",', '"id": "Pit_B", "depth": 3,', "pit 'Pit_B'", 'depth'),
                 ('"id": "M_1",', '"id": "M_1", "tiltDegrees": 3,', "mirror 'M_1'", 'tiltDegrees'),
                 ('{ "id": "C_1",', '{ "id": "C_1", "kind": "Mirror",', "crank 'C_1'", 'kind'),
                 ('"id": "SS_1",', '"id": "SS_1", "cellSize": 0.1,', "shadow surface 'SS_1'", 'cellSize'),
                 ('"xMin": 31,', '"xMin": 31, "xMin": 32,', "shadow surface 'SS_1' area", "duplicate key 'xMin'"),
                 ('"id": "P1",', '"id": "P1", "half": 1,', "caster 'P1'", 'half'),
                 ('"initial": "One" }', '"initial": "One", "anchor": "Center" }', "room 'Room_S' scale", 'anchor')]
        for find, replace, where, key in cases:
            self.assertEqual(BASE.count(find), 1, find)
            with self.assertRaises(check_ch5.Ch5Error) as ctx:
                check_ch5.check_keys(BASE.replace(find, replace))
            for part in ("Level 'Ch5_T'", where, key):
                self.assertIn(part, str(ctx.exception))
        self.assertEqual(
            str(self._keys_error('"id": "P1",', '"id": "P1", "half": 1,')),
            "Level 'Ch5_T': caster 'P1' has unknown key 'half' (allowed: id, roomId, center, size).")

    def _keys_error(self, find, replace):
        try:
            check_ch5.check_keys(BASE.replace(find, replace))
        except check_ch5.Ch5Error as e:
            return e
        self.fail('no error')

    def test_keys_check_skips_levels_without_chapter5_keys(self):
        check_ch5.check_keys('{"levelId": "Old", "rooms": [{"roomId": "A", "anything": 1}]}')

    # ---- hints / abilities through check_level_json
    def test_scale_hint_needs_the_scale_ability(self):
        path = os.path.join(LEVELS, 'Sandbox_Scale_02.json')
        level = json.loads(read(path))
        check_level_json.check(copy.deepcopy(level))
        level['abilities']['scale'] = False
        with self.assertRaises(check_level_json.Err) as ctx:
            check_level_json.check(level)
        self.assertEqual(str(ctx.exception), "Level 'Sandbox_Scale_02' hints Scale, which its abilities disable.")
        del level['abilities']['scale']   # default false
        with self.assertRaises(check_level_json.Err):
            check_level_json.check(level)

    def test_chapter5_sandboxes_pass_and_older_levels_do_not_change(self):
        for name in ('Sandbox_Shadow_01', 'Sandbox_Shadow_02', 'Sandbox_Anamorph_02', 'Sandbox_Scale_02', 'Sandbox_Boullee_02'):
            path = os.path.join(LEVELS, name + '.json')
            text = read(path)
            check_level_json.check(json.loads(text), text)
        # Every level without chapter 5 data skips the chapter 5 checks entirely.
        for path in sorted(glob.glob(os.path.join(LEVELS, '*.json'))):
            level = json.loads(read(path))
            # ch7: a cue reveals the painted door (mirrors Ch5LayoutTests' Sandbox_Opera_ skip)
            if not check_ch5.has_ch5_data(level) and not os.path.basename(path).startswith('Sandbox_Opera_'):
                self.assertFalse(any(d.get('concealed') for r in level.get('rooms', []) for d in r.get('doors', [])), path)

    def test_formatting_matches_unity(self):
        self.assertEqual(check_ch5.fnum(0.35), '0.35')
        self.assertEqual(check_ch5.fnum(12.0), '12')
        self.assertEqual(check_ch5.fnum(-37.5), '-37.5')
        self.assertEqual(check_ch5.fnum(48.03), '48.03')
        self.assertEqual(check_ch5.fvec((1, 0, -2.345)), '(1.00, 0.00, -2.35)')
        self.assertEqual(check_ch5.f02(2.0), '2')


if __name__ == '__main__':
    unittest.main()
