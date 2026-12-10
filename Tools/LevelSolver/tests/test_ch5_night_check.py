"""Chapter 5 night-line validation tests (Ch5_Night_Amendment §1-3, §10) for check_ch5.py."""
import copy
import json
import math
import os
import sys
import unittest

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
SOLVER = os.path.dirname(HERE)
ROOT = os.path.dirname(os.path.dirname(SOLVER))
sys.path.insert(0, SOLVER)

import check_ch5  # noqa: E402

SANDBOX_PATH = os.path.join(ROOT, 'Assets', '_Project', 'Data', 'Levels', 'Sandbox_Shadow_01.json')
with open(SANDBOX_PATH) as _f:
    SANDBOX_SHADOW_01 = json.load(_f)


def vec(x, y, z):
    return {'x': x, 'y': y, 'z': z}


def base_day():
    return copy.deepcopy(SANDBOX_SHADOW_01)


def base_night():
    level = base_day()
    level['sun']['night'] = {'direction': vec(0.0, -1.0, 0.0)}
    level['timeSwitch'] = {'roomId': 'Room_H', 'nightDoors': ['Socket_H_01']}
    return level


def add_sensor(level, sid='Sens_1', room_id='Room_H'):
    room = next(r for r in level['rooms'] if r['roomId'] == room_id)
    room.setdefault('fixtures', []).append({
        'id': sid,
        'type': 'Sensor',
        'center': vec(0, 13, 0),
        'powers': ['Socket_H_01'],
    })


def add_plate(level, pid='Plate_1', room_id='Room_H'):
    room = next(r for r in level['rooms'] if r['roomId'] == room_id)
    room.setdefault('fixtures', []).append({
        'id': 'Tray_1',
        'type': 'Tray',
        'center': vec(0, 12.1, -10),
        'size': vec(2, 0.2, 2),
        'plate': {'id': pid, 'powers': ['Socket_H_01']},
    })


def add_figure(level, fid='F_1', time='night', requires=None):
    fig = {
        'id': fid,
        'shape': 'Bridge',
        'eye': vec(0, 13.65, -12),
        'lookAt': vec(0, 12, 0),
        'from': vec(0, 12, -6),
        'to': vec(0, 12, 8),
    }
    if time is not None:
        fig['time'] = time
    if requires is not None:
        fig['requires'] = requires
    level.setdefault('figures', []).append(fig)
    return fig


def add_zones(level):
    level['zones'] = [
        {'id': 'H', 'rooms': ['Room_H']},
        {'id': 'E', 'rooms': ['Room_E']},
    ]


def add_trigger_star(level, sid='Star_1', zone=None, room_id='Room_H'):
    st = {
        'id': sid,
        'trigger': {'roomId': room_id, 'center': vec(0, 12, -10), 'size': vec(2, 2, 2)},
    }
    if zone is not None:
        st['zone'] = zone
    level.setdefault('nightStars', []).append(st)
    return st


def add_sensor_star(level, sid='Star_1', sensor='Sens_1', when='lit', zone=None):
    st = {'id': sid, 'sensor': sensor, 'when': when}
    if zone is not None:
        st['zone'] = zone
    level.setdefault('nightStars', []).append(st)
    return st


def add_rotatable_room(level, rid='Room_R', sid='Socket_R_01'):
    level['rooms'].append({
        'roomId': rid,
        'position': vec(80, 0, 0),
        'size': vec(8, 8, 8),
        'ceiling': True,
        'rotation': {'allowedAxes': ['X']},
        'doors': [{'socketId': sid, 'wall': 'South', 'offset': 0}],
    })


def add_scalable_room(level, rid='Room_S', sid='Socket_S_01'):
    level['rooms'].append({
        'roomId': rid,
        'position': vec(80, 0, 0),
        'size': vec(8, 8, 8),
        'ceiling': True,
        'scale': {'levels': ['Half', 'One'], 'initial': 'One'},
        'doors': [{'socketId': sid, 'wall': 'South', 'offset': 0}],
    })


class Ch5NightCheckTests(unittest.TestCase):
    def invalid(self, level, *parts):
        with self.assertRaises(check_ch5.Ch5Error) as ctx:
            check_ch5.check(level)
        msg = str(ctx.exception)
        for part in parts:
            self.assertIn(part, msg)
        return msg

    def invalid_keys(self, text_or_level, *parts):
        with self.assertRaises(check_ch5.Ch5Error) as ctx:
            check_ch5.check_keys(text_or_level)
        msg = str(ctx.exception)
        for part in parts:
            self.assertIn(part, msg)
        return msg

    def test_minimal_valid_night_level_passes(self):
        level = base_night()
        warnings = check_ch5.check(level)
        self.assertIsInstance(warnings, list)
        check_ch5.check_keys(level)

    # ---- aperture occlusion vs sun.occlusion
    def test_aperture_occlusion_cannot_combine_with_sun_occlusion(self):
        level = base_night()
        level['sun']['occlusion'] = True
        level['rooms'][1]['apertures'] = [{'id': 'Ap_1', 'wall': 'Ceiling', 'occlusion': True}]
        self.invalid(level, "aperture 'Ap_1'", 'sun.occlusion')

    # ---- night fields without sun.night (each kind)
    def test_no_night_forbids_time_switch(self):
        level = base_day()
        level['timeSwitch'] = {'roomId': 'Room_H', 'nightDoors': ['Socket_H_01']}
        self.invalid(level, 'timeSwitch', 'needs sun.night')

    def test_no_night_forbids_night_stars(self):
        level = base_day()
        add_trigger_star(level)
        self.invalid(level, 'nightStars', 'needs sun.night')

    def test_no_night_forbids_night_goal(self):
        level = base_day()
        level['nightGoal'] = {'roomId': 'Room_E', 'center': vec(0, 0, 0), 'size': vec(2, 1, 2)}
        self.invalid(level, 'nightGoal', 'needs sun.night')

    def test_no_night_forbids_figure_time_night(self):
        level = base_day()
        add_figure(level, time='night')
        self.invalid(level, "figure 'F_1' time night", 'needs sun.night')

    def test_no_night_forbids_figure_requires(self):
        level = base_day()
        add_figure(level, time='day', requires={'nightStars': ['Star_1']})
        self.invalid(level, "figure 'F_1' requires", 'needs sun.night')

    def test_no_night_forbids_surface_time(self):
        level = base_day()
        level['shadowSurfaces'][0]['time'] = 'night'
        self.invalid(level, "shadow surface 'S_Chasm' time night", 'needs sun.night')

    def test_ch7_level_may_latch_without_night(self):
        # Ch7_Stage_Machinery_Contract §8 (2026-12-09): C# LevelLayout.IsCh7Level mirror (check_ch7.has_ch7_data)
        import check_ch7
        with open(os.path.join(ROOT, 'Assets', '_Project', 'Data', 'Levels', 'Level_C7_Opera.json')) as f:
            opera = json.load(f)
        self.assertTrue(check_ch7.has_ch7_data(opera))
        self.assertTrue(any(fx.get('latch') for r in opera['rooms'] for fx in r.get('fixtures') or []))
        self.assertFalse((opera.get('sun') or {}).get('night'))

    def test_no_night_forbids_source_latch(self):
        level = base_day()
        add_sensor(level)
        level['rooms'][0]['fixtures'][-1]['latch'] = True
        self.invalid(level, "source 'Sens_1' latch", 'needs sun.night')

    def test_no_night_forbids_night_hints(self):
        level = base_day()
        level['hints'].append({'on': 'NightFall', 'show': 'Night'})
        self.invalid(level, 'hint on NightFall', 'needs sun.night')

        level = base_day()
        level['hints'].append({'on': 'LevelStart', 'show': 'Night'})
        self.invalid(level, 'hint on LevelStart', 'needs sun.night')

    # ---- sun.night.direction
    def test_night_direction_must_be_unit_vector(self):
        level = base_night()
        level['sun']['night']['direction'] = vec(0.0, -2.0, 0.0)
        self.invalid(level, 'sun.night.direction', 'unit vector')

    def test_night_direction_must_point_downward(self):
        level = base_night()
        level['sun']['night']['direction'] = vec(0.0, 1.0, 0.0)
        self.invalid(level, 'sun.night.direction', 'y < 0')

        level = base_night()
        level['sun']['night']['direction'] = vec(1.0, 0.0, 0.0)
        self.invalid(level, 'sun.night.direction', 'y < 0')

    # ---- timeSwitch
    def test_missing_time_switch(self):
        level = base_night()
        del level['timeSwitch']
        self.invalid(level, 'needs timeSwitch')

    def test_time_switch_unknown_room(self):
        level = base_night()
        level['timeSwitch']['roomId'] = 'Room_Missing'
        self.invalid(level, "unknown room 'Room_Missing'")

    def test_time_switch_rotatable_or_scalable_room(self):
        level = base_night()
        add_rotatable_room(level)
        level['timeSwitch'] = {'roomId': 'Room_R', 'nightDoors': ['Socket_R_01']}
        self.invalid(level, "timeSwitch room 'Room_R'", 'neither rotatable nor scalable')

        level = base_night()
        add_scalable_room(level)
        level['timeSwitch'] = {'roomId': 'Room_S', 'nightDoors': ['Socket_S_01']}
        self.invalid(level, "timeSwitch room 'Room_S'", 'neither rotatable nor scalable')

    def test_time_switch_empty_night_doors(self):
        level = base_night()
        level['timeSwitch']['nightDoors'] = []
        self.invalid(level, 'timeSwitch.nightDoors must name at least one door')

    def test_time_switch_foreign_night_door(self):
        level = base_night()
        level['timeSwitch']['nightDoors'] = ['Socket_E_01']
        self.invalid(level, "night door 'Socket_E_01' is not a door of room 'Room_H'")

    def test_time_switch_duplicate_night_doors(self):
        level = base_night()
        level['timeSwitch']['nightDoors'] = ['Socket_H_01', 'Socket_H_01']
        self.invalid(level, 'lists a door twice')

    # ---- nightStars
    def test_star_missing_id(self):
        level = base_night()
        level['nightStars'] = [{'trigger': {'roomId': 'Room_H', 'center': vec(0, 12, -10), 'size': vec(2, 2, 2)}}]
        self.invalid(level, "night star #0 is missing 'id'")

    def test_star_duplicate_id(self):
        level = base_night()
        add_trigger_star(level, sid='Star_1')
        add_trigger_star(level, sid='Star_1')
        self.invalid(level, "duplicate night star id 'Star_1'")

    def test_star_unknown_zone(self):
        level = base_night()
        add_zones(level)
        add_trigger_star(level, sid='Star_1', zone='Z_Missing')
        self.invalid(level, "night star 'Star_1' names unknown zone 'Z_Missing'")

    def test_star_two_in_one_zone(self):
        level = base_night()
        add_zones(level)
        add_trigger_star(level, sid='Star_1', zone='H')
        add_trigger_star(level, sid='Star_2', zone='H')
        self.invalid(level, "zone 'H' already has night star 'Star_1'", 'at most one per zone')

    def test_star_trigger_and_sensor_both_or_neither(self):
        level = base_night()
        add_sensor(level)
        level['nightStars'] = [{
            'id': 'Star_1',
            'trigger': {'roomId': 'Room_H', 'center': vec(0, 12, -10), 'size': vec(2, 2, 2)},
            'sensor': 'Sens_1',
            'when': 'lit',
        }]
        self.invalid(level, "night star 'Star_1' needs exactly one of 'trigger' and 'sensor'")

        level = base_night()
        level['nightStars'] = [{'id': 'Star_1'}]
        self.invalid(level, "night star 'Star_1' needs exactly one of 'trigger' and 'sensor'")

    def test_star_trigger_unknown_room(self):
        level = base_night()
        add_trigger_star(level, room_id='Room_Nope')
        self.invalid(level, "night star 'Star_1': trigger names unknown room 'Room_Nope'")

    def test_star_trigger_non_positive_size(self):
        level = base_night()
        add_trigger_star(level)
        level['nightStars'][0]['trigger']['size'] = vec(2, 0, 2)
        self.invalid(level, "night star 'Star_1': trigger size must be positive")

    def test_star_trigger_wrong_zone(self):
        level = base_night()
        add_zones(level)
        add_trigger_star(level, sid='Star_1', zone='E', room_id='Room_H')
        self.invalid(level, "trigger room 'Room_H' is not in zone 'E'")

    def test_star_trigger_with_when(self):
        level = base_night()
        st = add_trigger_star(level)
        st['when'] = 'lit'
        self.invalid(level, "night star 'Star_1': 'when' is only for sensor stars")

    def test_star_unknown_sensor(self):
        level = base_night()
        add_sensor_star(level, sensor='Sens_Missing')
        self.invalid(level, "night star 'Star_1' names unknown sensor 'Sens_Missing'")

        level = base_night()
        add_plate(level, pid='Plate_1')
        add_sensor_star(level, sensor='Plate_1')
        self.invalid(level, "night star 'Star_1' names unknown sensor 'Plate_1'")

    def test_star_bad_when(self):
        level = base_night()
        add_sensor(level)
        add_sensor_star(level, sensor='Sens_1', when='always')
        self.invalid(level, "night star 'Star_1': when must be 'lit' or 'dark'")

    def test_star_sensor_wrong_zone(self):
        level = base_night()
        add_zones(level)
        add_sensor(level, sid='Sens_1', room_id='Room_H')
        add_sensor_star(level, sid='Star_1', sensor='Sens_1', when='lit', zone='E')
        self.invalid(level, "sensor 'Sens_1' is not in zone 'E'")

    # ---- figures, surfaces, latch, nightGoal
    def test_figure_bad_time(self):
        level = base_night()
        add_figure(level, time='dawn')
        self.invalid(level, "figure 'F_1' has unknown time 'dawn'")

    def test_figure_requires_on_day_figure(self):
        level = base_night()
        add_trigger_star(level, sid='Star_1')
        add_figure(level, time='day', requires={'nightStars': ['Star_1']})
        self.invalid(level, "figure 'F_1': requires is only for night figures")

    def test_figure_requires_unknown_star(self):
        level = base_night()
        add_figure(level, time='night', requires={'nightStars': ['Star_Missing']})
        self.invalid(level, "figure 'F_1' requires unknown night star 'Star_Missing'")

    def test_surface_bad_time(self):
        level = base_night()
        level['shadowSurfaces'][0]['time'] = 'dusk'
        self.invalid(level, "shadow surface 'S_Chasm' has unknown time 'dusk'")

    def test_source_non_bool_latch(self):
        level = base_night()
        add_sensor(level)
        level['rooms'][0]['fixtures'][-1]['latch'] = 'yes'
        self.invalid(level, "source 'Sens_1' latch must be true or false")

    def test_night_goal_unknown_room(self):
        level = base_night()
        level['nightGoal'] = {'roomId': 'Room_Missing', 'center': vec(0, 0, 0), 'size': vec(2, 1, 2)}
        self.invalid(level, "nightGoal names unknown room 'Room_Missing'")

    def test_night_goal_rotatable_room(self):
        level = base_night()
        add_rotatable_room(level)
        level['nightGoal'] = {'roomId': 'Room_R', 'center': vec(0, 0, 0), 'size': vec(2, 1, 2)}
        self.invalid(level, "nightGoal room 'Room_R' must not be rotatable")

    def test_night_goal_non_positive_size(self):
        level = base_night()
        level['nightGoal'] = {'roomId': 'Room_E', 'center': vec(0, 0, 0), 'size': vec(2, 0, 2)}
        self.invalid(level, 'nightGoal size must be positive')

    # ---- check_aperture_margins
    def test_aperture_margin_within_threshold(self):
        level = base_night()
        # North wall normal is (0, 0, 1); dot(-moon, normal) = 0.18, within 0.05 of 0.2.
        level['sun']['night']['direction'] = vec(0.0, -math.sqrt(1.0 - 0.18 ** 2), -0.18)
        level['rooms'][1]['apertures'] = [{'id': 'Ap_N', 'wall': 'North'}]
        self.invalid(level, "aperture 'Ap_N'", "room 'Room_E'", 'faces the moon at 0.180', '0.2 threshold')

    # ---- check_keys (unknown & duplicate keys on every new key list)
    def test_keys_sun_night_unknown_and_duplicate(self):
        level = base_night()
        level['sun']['night']['intensity'] = 1.0
        self.invalid_keys(level, 'sun night', "unknown key 'intensity'")

        raw = json.dumps(base_night()).replace(
            '"direction": {',
            '"direction": {"x": 0.0, "y": -1.0, "z": 0.0}, "direction": {',
        )
        self.invalid_keys(raw, 'sun night', "duplicate key 'direction'")

    def test_keys_time_switch_unknown_and_duplicate(self):
        level = base_night()
        level['timeSwitch']['extra'] = True
        self.invalid_keys(level, 'timeSwitch', "unknown key 'extra'")

        raw = json.dumps(base_night())
        find = '"timeSwitch": {"roomId": "Room_H"'
        self.assertEqual(raw.count(find), 1)
        raw = raw.replace(find, '"timeSwitch": {"roomId": "Room_H", "roomId": "Room_H"')
        self.invalid_keys(raw, 'timeSwitch', "duplicate key 'roomId'")

    def test_keys_night_stars_unknown_and_duplicate(self):
        level = base_night()
        add_trigger_star(level, sid='Star_1')
        level['nightStars'][0]['bogus'] = 1
        self.invalid_keys(level, "night star 'Star_1'", "unknown key 'bogus'")

        good = base_night()
        add_trigger_star(good, sid='Star_1')
        raw = json.dumps(good).replace(
            '"id": "Star_1"',
            '"id": "Star_1", "id": "Star_1"',
        )
        self.invalid_keys(raw, "night star 'Star_1'", "duplicate key 'id'")

    def test_keys_star_trigger_unknown_and_duplicate(self):
        level = base_night()
        add_trigger_star(level, sid='Star_1')
        level['nightStars'][0]['trigger']['radius'] = 1.0
        self.invalid_keys(level, "night star 'Star_1' trigger", "unknown key 'radius'")

        good = base_night()
        add_trigger_star(good, sid='Star_1')
        raw = json.dumps(good).replace(
            '"size": {"x": 2, "y": 2, "z": 2}',
            '"size": {"x": 2, "y": 2, "z": 2}, "size": {"x": 2, "y": 2, "z": 2}',
        )
        self.invalid_keys(raw, "night star 'Star_1' trigger", "duplicate key 'size'")

    def test_keys_night_goal_unknown_and_duplicate(self):
        level = base_night()
        level['nightGoal'] = {'roomId': 'Room_E', 'center': vec(0, 0, 0), 'size': vec(2, 1, 2), 'extra': 1}
        self.invalid_keys(level, 'nightGoal', "unknown key 'extra'")

        good = base_night()
        good['nightGoal'] = {'roomId': 'Room_E', 'center': vec(0, 0, 0), 'size': vec(2, 1, 2)}
        raw = json.dumps(good).replace(
            '"roomId": "Room_E", "center"',
            '"roomId": "Room_E", "roomId": "Room_E", "center"',
        )
        self.invalid_keys(raw, 'nightGoal', "duplicate key 'roomId'")

    def test_keys_figure_requires_unknown_and_duplicate(self):
        level = base_night()
        add_trigger_star(level, sid='Star_1')
        add_figure(level, fid='F_1', time='night', requires={'nightStars': ['Star_1'], 'extra': 1})
        self.invalid_keys(level, "figure 'F_1' requires", "unknown key 'extra'")

        good = base_night()
        add_trigger_star(good, sid='Star_1')
        add_figure(good, fid='F_1', time='night', requires={'nightStars': ['Star_1']})
        raw = json.dumps(good).replace(
            '"nightStars": ["Star_1"]',
            '"nightStars": ["Star_1"], "nightStars": ["Star_1"]',
        )
        self.invalid_keys(raw, "figure 'F_1' requires", "duplicate key 'nightStars'")

    # ---- light_at(level, mirror, yaw, 'Night')
    def test_light_at_night_back_flat_and_valid(self):
        level = base_night()
        mirror = level['mirrors'][0]  # tilt = 25.67, at yaw = 0 normal = (0, sin(25.67), cos(25.67))

        # 1. Moon hits the mirror back: dot(moon, normal) >= 0 -> None
        mz = math.sqrt(1.0 - 0.1 ** 2)
        level['sun']['night']['direction'] = vec(0.0, -0.1, mz)
        self.assertIsNone(check_ch5.light_at(level, mirror, 0.0, 'Night'))

        # 2. Moon hits the front, but reflection has y > -0.2 -> None
        level['sun']['night']['direction'] = vec(0.0, -0.8, -0.6)
        self.assertIsNone(check_ch5.light_at(level, mirror, 0.0, 'Night'))

        # 3. Moon hits the front and reflection has y <= -0.2 -> unit vector
        level['sun']['night']['direction'] = vec(0.0, -1.0, 0.0)
        light = check_ch5.light_at(level, mirror, 0.0, 'Night')
        self.assertIsNotNone(light)
        self.assertAlmostEqual(float(np.linalg.norm(light)), 1.0, places=6)
        self.assertLessEqual(float(light[1]), -0.2)

    # ---- figure_present & surface_present
    def test_figure_and_surface_present(self):
        self.assertTrue(check_ch5.figure_present({}, 'Day'))
        self.assertTrue(check_ch5.figure_present({'time': 'day'}, 'Night'))
        self.assertFalse(check_ch5.figure_present({'time': 'night'}, 'Day'))
        self.assertTrue(check_ch5.figure_present({'time': 'night'}, 'Night'))

        self.assertTrue(check_ch5.surface_present({}, 'Day'))
        self.assertTrue(check_ch5.surface_present({'time': 'both'}, 'Night'))
        self.assertTrue(check_ch5.surface_present({'time': 'day'}, 'Day'))
        self.assertFalse(check_ch5.surface_present({'time': 'day'}, 'Night'))
        self.assertFalse(check_ch5.surface_present({'time': 'night'}, 'Day'))
        self.assertTrue(check_ch5.surface_present({'time': 'night'}, 'Night'))


class NightParityTests(unittest.TestCase):
    """C# / Python parity (night_validation_parity.md §3.2, rule_c_review.md §1.3 / §1.4 / §1.6)."""

    def invalid(self, level, *parts):
        with self.assertRaises(check_ch5.Ch5Error) as ctx:
            check_ch5.check(level)
        msg = str(ctx.exception)
        for part in parts:
            self.assertIn(part, msg)
        return msg

    # §3.2 item 2: a zero sun.night.direction is no night (C# HasNight: direction != zero)
    def test_zero_night_direction_is_no_night(self):
        level = base_day()
        level['sun']['night'] = {'direction': vec(0.0, 0.0, 0.0)}
        self.assertFalse(check_ch5.has_night(level))
        check_ch5.check(level)  # alone: accepted, as the C#
        level['timeSwitch'] = {'roomId': 'Room_H', 'nightDoors': ['Socket_H_01']}
        self.invalid(level, 'timeSwitch needs sun.night')

    # §3.2 item 3: night-only data runs check_ch5 from check_level_json
    def test_night_only_data_is_ch5_data(self):
        import check_level_json as CJ
        for mutate in (lambda l: l['sun'].update(night={'direction': vec(0.0, -1.0, 0.0)}),
                       lambda l: l.update(nightGoal={'roomId': 'Room_E', 'center': vec(0, 0, 0), 'size': vec(2, 1, 2)}),
                       lambda l: l['hints'].append({'on': 'nightfall', 'show': 'Move'})):
            level = base_day()
            for k in ('figures', 'pits', 'mirrors', 'shadowSurfaces', 'casters'):
                level.pop(k, None)
            level['rooms'] = [r for r in level['rooms'] if not (r.get('scale') or {}).get('levels')]
            self.assertFalse(check_ch5.has_ch5_data(level))
            mutate(level)
            self.assertTrue(check_ch5.has_ch5_data(level))
        level = base_day()
        add_sensor(level)
        level['rooms'][0]['fixtures'][-1]['latch'] = True
        with self.assertRaisesRegex(CJ.Err, "source 'Sens_1' latch needs sun.night"):
            CJ.check(level)

    # §3.2 item 4: an empty figure requires is no requires (C# HasRequires)
    def test_empty_figure_requires_is_none(self):
        level = base_day()
        add_figure(level, time='day', requires={'nightStars': []})
        check_ch5.check(level)

    # §3.2 item 5: night hints ignore case (C# Enum.TryParse ignoreCase)
    def test_night_hint_ignores_case(self):
        level = base_day()
        level['hints'].append({'on': 'nightFALL', 'show': 'Move'})
        self.invalid(level, 'hint on nightFALL', 'needs sun.night')

    # §3.2 item 6: an unknown figure time is an error on a day level too
    def test_unknown_figure_time_on_day_level(self):
        level = base_day()
        add_figure(level, time='dusk')
        self.invalid(level, "Level 'Sandbox_Shadow_01': figure 'F_1' has unknown time 'dusk' (day | night).")

    # §3.2 item 8: hint errors as LevelHint.Parse (level named, case ignored)
    def test_hint_errors_name_the_level(self):
        import check_level_json as CJ
        level = base_day()
        level['hints'].append({'on': 'Sunrise', 'show': 'Move'})
        with self.assertRaises(CJ.Err) as e:
            CJ.check(level)
        self.assertEqual(str(e.exception), "Level 'Sandbox_Shadow_01': Hint has unknown 'on' value 'Sunrise' "
                         "(LevelStart | DoorSpotted | RedDoorSpotted | FirstTraversal | EnterRotatableRoom | "
                         "FoldPanelSpotted | CutLineSpotted | EnterScalableRoom | FigureSpotted | MirrorSpotted | NightFall).")
        level = base_day()
        level['hints'].append({'on': 'levelstart', 'show': 'move'})
        CJ.check(level)  # case ignored, as Enum.TryParse(value, true)

    # rule C review §1.3: a written "requires" without sources reports the earlier error first
    def test_requires_order_day_level_needs_night_first(self):
        level = base_day()
        level['timeSwitch'] = {'roomId': 'Room_H', 'nightDoors': ['Socket_H_01'], 'requires': {}}
        self.invalid(level, 'timeSwitch needs sun.night')
        level = base_night()
        level['timeSwitch'] = {'roomId': 'Room_X', 'nightDoors': ['Socket_H_01'], 'requires': {}}
        self.invalid(level, "timeSwitch names unknown room 'Room_X'")

    # rule C review §1.4: non-string sources read as '' (JsonUtility), no TypeError
    def test_requires_non_string_sources(self):
        for bad in ([None], [{}]):
            level = base_night()
            level['timeSwitch']['requires'] = {'latched': bad}
            self.invalid(level, "timeSwitch requires unknown source ''.")
        level = base_night()
        level['timeSwitch']['requires'] = {'latched': [None, {}]}
        self.invalid(level, 'lists a source twice')

    # rule C review §1.6: the solver model refuses a bad "requires" instead of proving it ungated / never night
    def test_solver_model_refuses_bad_requires(self):
        from solve import Level
        level = base_night()
        level['timeSwitch']['requires'] = {'latched': []}
        with self.assertRaisesRegex(check_ch5.Ch5Error, 'at least one latch source'):
            Level(level)
        level = base_night()
        add_sensor(level)
        level['timeSwitch']['requires'] = {'latched': ['Sens_1']}
        with self.assertRaisesRegex(check_ch5.Ch5Error, "'Sens_1', which is unknown or does not latch"):
            Level(level)
        level['rooms'][0]['fixtures'][-1]['latch'] = True
        Level(level)


if __name__ == '__main__':
    unittest.main()
