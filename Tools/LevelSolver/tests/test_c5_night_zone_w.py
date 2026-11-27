"""W night route from Socket_W1_E:

traverse W1_W->W2_E, reveal F_W1, reveal F_W2, reveal F_W3,
reveal-cross F_W4 ->W2_LandingW, traverse W2_W->W3_E,
rotate W3 X- @Wall_South, rotate W3 X- @Ceiling (Moon_W3 lights Star_W).
Two X+ turns also work. The CLI starts at the W2 checkpoint, one step later.
"""
import unittest
from unittest.mock import patch

import numpy as np

from test_c5_zone_w import FIGURES, GEN, scope

import check_ch5 as C
from beam_model import BeamWorld, trace
from pose24 import ALL24, turn
from solve import Level, analyze, format_move


STAR = 'Star_W'
MOON = 'Moon_W3'
DAY_SENSOR = 'Sensor_W4'
LOCK = 'Socket_N1_N'
X_MINUS = turn(0, 'X', -1)
UPSIDE_DOWN = turn(X_MINUS, 'X', -1)
DAY_ROUTE = [
    'reveal F_W1', 'reveal F_W2', 'reveal F_W3', 'reveal-cross F_W4 ->W2_LandingW',
    'traverse W2_W->W3_E', 'rotate W3 X- @Wall_South', 'reveal F_W5',
    'traverse W3_S->W4_N', 'traverse W4_E->W1_S', 'traverse W1_E->H1_W',
]


def step(level, state, label):
    return next(target for move, target in level.moves(state) if format_move(move) == label)


class ZoneWNightTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.raw = GEN.build()
        cls.room = next(r for r in cls.raw['rooms'] if r['roomId'] == 'Room_W3')
        cls.day = Level(cls.raw, zone_scope=scope())
        cls.night = Level(cls.raw, zone_scope=scope(time='Night', exits=[], goal_light=[], goal_stars=[STAR]))

    def test_night_solve_from_checkpoint_and_entry(self):
        level = self.night
        checkpoint = level.initial()
        self.assertEqual((checkpoint.room, checkpoint.time), ('Room_W2', 'Night'))
        result = analyze(level)
        self.assertTrue(result['solvable'])
        self.assertEqual(result['shortest_length'], 7)
        self.assertEqual(result['dead_states'], [])

        arrival = level.ch5.arrive(checkpoint, 'Socket_W1_E')
        self.assertEqual((arrival.room, arrival.time, arrival.stars), ('Room_W1', 'Night', set()))
        with patch.object(level, 'initial', return_value=arrival):
            result = analyze(level)
            self.assertEqual(result['shortest_length'], 8)
            self.assertEqual(result['dead_states'], [])
            self.assertFalse(analyze(level, 0, forbid='rotate:W3:X')['solvable'])

        self.assertIn(['traverse W1_W->W2_E', *DAY_ROUTE[:6], 'rotate W3 X- @Ceiling'], result['solutions'])
        state = arrival
        for label in result['solutions'][0][:-1]:
            state = step(level, state, label)
            self.assertNotIn(MOON, level.lit_sensors(state))
            self.assertFalse(state.stars)
        final = step(level, state, result['solutions'][0][-1])
        self.assertEqual(final.poses[level.room_index['Room_W3']], UPSIDE_DOWN)
        self.assertIn(MOON, level.lit_sensors(final))
        self.assertEqual(final.stars, {STAR})
        self.assertEqual(level.ch5.sensor_stars(state._replace(time='Day'), final), set())

    def test_day_solve_and_forbids(self):
        result = analyze(self.day)
        self.assertEqual(result['solutions'], [DAY_ROUTE])
        self.assertEqual(result['dead_states'], [])
        for spec in ('reveal', 'rotate', 'traverse:W3_S', *(f'reveal:{f}' for f in FIGURES)):
            with self.subTest(forbid=spec):
                self.assertFalse(analyze(self.day, 0, forbid=spec)['solvable'])

    def test_moon_sensor_optics(self):
        lv = self.day
        state = lv.initial()._replace(revealed=frozenset({'F_W5'}))
        idx = lv.room_index['Room_W3']
        reachable_poses = C.reachable_poses(self.room)
        lit_at_night = []
        for pose in range(len(ALL24)):
            cfg = state._replace(poses=state.poses[:idx] + (pose,) + state.poses[idx + 1:])
            self.assertNotIn(MOON, lv.lit_sensors(cfg), pose)
            if pose in reachable_poses:
                lit = lv.lit_sensors(cfg._replace(time='Night'))
                self.assertNotIn(DAY_SENSOR, lit, pose)
                if MOON in lit:
                    lit_at_night.append(pose)
        self.assertEqual(lit_at_night, [UPSIDE_DOWN])

        # Contract §10 T2: launch a solar ray even if the pose-4 aperture admits it.
        poses = state.poses[:idx] + (UPSIDE_DOWN,) + state.poses[idx + 1:]
        boxes, doors, sensors, _ = lv.beams.geometry(poses)
        origin = next(p for aid, p, *_ in lv.beams.aperture_planes(poses) if aid == 'Sky_W3')
        ray = trace(origin, lv.beams.sun, BeamWorld(boxes, doors, sensors=sensors))
        self.assertIsNone(ray.lit_sensor)

    def test_moon_sensor_clear_of_door_triggers(self):
        fixture = next(f for f in self.room['fixtures'] if f['id'] == MOON)
        center = C.v3(fixture['center'])
        half = np.array([0, .4, .4])
        np.testing.assert_array_less(center[1:] + half[1:], [8, 4])
        np.testing.assert_array_less([0, -4], center[1:] - half[1:])
        self.assertEqual(center[0], -4)
        for door in self.room['doors']:
            lo, hi = C.door_trigger_zone(self.room, door)
            self.assertTrue(np.any(center + half < lo) or np.any(center - half > hi), door['socketId'])

    def test_north_lock_stays_powered_when_w3_turns_back(self):
        # A full level leaves N1_N under actual power control. Zone W would force it powered.
        full = Level(self.raw)
        day = self.day
        state = day.initial()
        for label in DAY_ROUTE[:7]:
            state = step(day, state, label)
        self.assertIn(DAY_SENSOR, full.lit_sensors(state))
        self.assertIn(DAY_SENSOR, state.latched)
        self.assertIn(LOCK, full.powered(state))
        idx = day.room_index['Room_W3']
        restored = next(target for move, target in day.moves(state)
                        if move[0] == 'rotate' and target.poses[idx] == 0)
        for time in ('Day', 'Night'):
            dark = restored._replace(time=time)
            self.assertNotIn(DAY_SENSOR, full.lit_sensors(dark))
            self.assertIn(LOCK, full.powered(dark))
            self.assertNotIn(LOCK, full.powered(dark._replace(latched=frozenset())))


if __name__ == '__main__':
    unittest.main()
