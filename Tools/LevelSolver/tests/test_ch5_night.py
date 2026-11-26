"""P1 night behavior through the level solver and its CLI."""
import contextlib
import io
import os
import unittest

from tests.test_ch5_solver import LEVELS, load, v

import check_ch5
import solve
from solve import Level, analyze

SANDBOX = os.path.join(LEVELS, 'Sandbox_Night_01.json')
MIRROR = 'M_1'
STAR = 'Star_H'
BRIDGE = 'F_Night_Bridge'
ENTER_DAY = ('traverse', 'Socket_A_S', 'Socket_H_S')
ENTER_NIGHT = ('traverse', 'Socket_A_D', 'Socket_H_D')
LEAVE_NIGHT = ('traverse', 'Socket_H_D', 'Socket_A_D')
TAKE_STAR = ('star', STAR)
REVEAL_BRIDGE = ('reveal', BRIDGE)
RESET = ('zone-reset', 'H')


def sensor_level():
    # Room_A's west wall clears both ceiling rays at One and covers both at Double.
    # Only Sky_Gated tests that shell, so Sensor_Free is a control for per-aperture occlusion.
    return {
        'levelId': 'Night_Sensor',
        'sun': {'direction': v(.6, -.8, 0), 'night': {'direction': v(0, -1, 0)}},
        'timeSwitch': {'roomId': 'Room_H', 'nightDoors': ['Socket_H_D']},
        'playerSpawn': {'position': v(5.75, 5, 0)},
        'abilities': {'scale': True, 'connect': False, 'rotate': False},
        'rooms': [
            dict(roomId='Room_A', position=v(5.75, 5, 0), size=v(8, 4, 8), ceiling=True,
                 scale={'levels': ['One', 'Double']},
                 doors=[dict(socketId='Socket_A_D', wall='North'), dict(socketId='Socket_A_S', wall='North', offset=2.5)]),
            dict(roomId='Room_H', position=v(0, 0, 0), size=v(8, 4, 8), ceiling=True,
                 doors=[dict(socketId='Socket_H_D', wall='South'), dict(socketId='Socket_H_P', wall='North'),
                        dict(socketId='Socket_H_S', wall='South', offset=2.5)],
                 apertures=[dict(id='Sky_Gated', wall='Ceiling', occlusion=True),
                            dict(id='Sky_Free', wall='Ceiling', offset=-2, offsetZ=-2)],
                 fixtures=[dict(id='Sensor_Gated', type='Sensor', face='Floor', center=v(0, 0, 0),
                                powers=['Socket_H_P'], latch=True),
                           dict(id='Sensor_Free', type='Sensor', face='Floor', center=v(-2, 0, -2))]),
        ],
        'connections': [dict(a='Socket_A_D', b='Socket_H_D'), dict(a='Socket_A_S', b='Socket_H_S')],
        'zones': [dict(id='H', rooms=['Room_A', 'Room_H'], checkpoints=[
            dict(id='cp_H', roomId='Room_A', center=v(0, 0, 0), size=v(2, 2, 2), spawn=v(0, 0, 0))])],
        'nightStars': [dict(id=STAR, zone='H', sensor='Sensor_Gated', when='lit')],
        'goal': dict(roomId='Room_H', center=v(0, 0, 0), size=v(2, 1, 2)),
    }


def turn_to_moon(level, state):
    (yaw,) = (w.yaw for w in level.ch5.mirror_windows(MIRROR) if any(w.night))
    return next(ns for move, ns in level.moves(state) if move[:2] == ('mirror', MIRROR) and move[3] == yaw)


def reachable_patches(level, state):
    graph, reach = level.ch5.reachable(state)
    return {graph[2][i] for i in reach}


class NightSandboxTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.level = Level(SANDBOX, zone_reset=True)

    def test_time_switch_and_nonswitch_moves(self):
        lv = self.level
        initial = lv.initial()
        self.assertEqual(initial.time, 'Day')
        night = dict(lv.moves(initial))[ENTER_NIGHT]
        self.assertEqual((night.room, night.anchor, night.time), ('Room_H', 'Bank_Near', 'Night'))
        outside = dict(lv.moves(night))[LEAVE_NIGHT]
        self.assertEqual((outside.room, outside.time), ('Room_A', 'Night'))
        day = dict(lv.moves(outside))[ENTER_DAY]
        self.assertEqual((day.room, day.anchor, day.time), ('Room_H', 'Bank_Near', 'Day'))
        for state in (day, night):
            for move, target in lv.moves(state):
                self.assertEqual(target.time, state.time, move)

    def test_day_windows_and_solution_match_shadow(self):
        lv = self.level
        shadow = Level(load('Sandbox_Shadow_01'))
        # Compare the shared configurations (no box and its authored start). Shadow_01 also has a push spot.
        configs = lv.ch5.mirror_box_configs(MIRROR)
        shadow_configs = shadow.ch5.mirror_box_configs(MIRROR)
        indices = [shadow_configs.index(config) for config in configs]
        self.assertEqual(lv.ch5.time_windows(MIRROR, 'Day'), [
            (lo, hi, tuple(links[i] for i in indices)) for lo, hi, links in shadow.ch5.time_windows(MIRROR, 'Day')
        ])
        result = analyze(lv)
        self.assertTrue(result['solvable'])
        self.assertEqual(result['solutions'], [
            ['traverse A_S->H_S', *analyze(shadow)['solutions'][0]]
        ])

    def test_no_moonlight_joins_nothing(self):
        lv = self.level
        night = dict(lv.moves(lv.initial()))[ENTER_NIGHT]
        step = night.mirrors[0]
        surface = lv.ch5.surfaces['Room_H'][1]
        self.assertEqual(surface['id'], 'S_Moonwalk')
        self.assertIsNone(lv.ch5.light(surface, step, 'Night'))
        self.assertFalse(any(lv.ch5.mirror_windows(MIRROR)[step].night))
        self.assertEqual(lv.ch5.shadow_links(night, surface, lv.ch5.box_spots_in(night, 'Room_H')), ())
        self.assertFalse(lv.ch5.surface_solid(surface, step, time='Night')[-1].any())
        self.assertNotIn('Star_Platform', reachable_patches(lv, night))

    def test_night_windows_merge_and_reject_a_sliver(self):
        model = self.level.ch5
        combined = model.mirror_windows(MIRROR)
        windows = model.time_windows(MIRROR, 'Night')
        self.assertLess(len(windows), len(combined))
        self.assertEqual([(lo, hi) for lo, hi, _ in windows],
                         [(-37.5, -9.75), (-9.5, -1.25), (-1.0, 37.5)])
        lo, hi, links = windows[1]
        self.assertGreaterEqual(hi - lo, 5)
        self.assertIn(('S_Moonwalk', 'Moonwalk_Step', 'Star_Platform'), links[0])
        raw = load('Sandbox_Night_01')
        raw['mirrors'][0].update(yawRange=[-16, -7], initialYaw=-16)
        with self.assertRaisesRegex(check_ch5.Ch5Error, 'at night'):
            Level(raw)

    def test_trigger_and_gated_bridge(self):
        lv = self.level
        night = dict(lv.moves(lv.initial()))[ENTER_NIGHT]
        self.assertNotIn(TAKE_STAR, dict(lv.moves(night)))
        night = turn_to_moon(lv, night)
        self.assertIn('Star_Platform', reachable_patches(lv, night))
        self.assertNotIn(REVEAL_BRIDGE, dict(lv.moves(night)))
        star = dict(lv.moves(night))[TAKE_STAR]
        self.assertEqual((star.time, star.stars), ('Night', {STAR}))
        self.assertNotIn(TAKE_STAR, dict(lv.moves(star)))
        self.assertNotIn('Night_Landing', reachable_patches(lv, star))
        bridge = dict(lv.moves(star))[REVEAL_BRIDGE]
        self.assertEqual((bridge.time, bridge.revealed), ('Night', {BRIDGE}))
        self.assertIn('Night_Landing', reachable_patches(lv, bridge))

        # Use the same patch on both graphs to isolate the figure's effect from moonwalk reachability.
        on_star = bridge._replace(anchor='Star_Platform')
        self.assertNotIn('Night_Landing', reachable_patches(lv, on_star._replace(time='Day')))
        self.assertNotIn(REVEAL_BRIDGE, dict(lv.moves(on_star._replace(time='Day', revealed=frozenset()))))
        self.assertNotIn(TAKE_STAR, dict(lv.moves(on_star._replace(time='Day', stars=frozenset()))))
        day = dict(lv.moves(lv.initial()))[ENTER_DAY]
        for step, _ in enumerate(lv.ch5.mirror_windows(MIRROR)):
            self.assertNotIn('Star_Platform', reachable_patches(lv, day._replace(mirrors=(step,))))

    def test_night_goal_needs_star_bridge_and_moonwalk(self):
        lv = Level(SANDBOX, zone_scope={'zone': 'H', 'night_goal': True})
        result = analyze(lv)
        self.assertTrue(result['solvable'])
        for forbid in ('star', 'star:Star_H', 'reveal:F_Night_Bridge', 'mirror:M_1'):
            with self.subTest(forbid=forbid):
                self.assertFalse(analyze(lv, forbid=forbid)['solvable'])

    def test_box_spots_on_time_gated_surfaces_are_rejected(self):
        for name, bottom in (
            ('S_Chasm', v(0, 12, -3)),
            ('S_Moonwalk', v(9, 13, -3)),
            (BRIDGE, v(8.75, 13, 6)),
        ):
            with self.subTest(surface=name):
                raw = load('Sandbox_Night_01')
                raw['mirrors'][0].update(yawRange=[20, 25.5], initialYaw=20)
                # Check an inactive sidecar destination as well as the authored start.
                sidecar = {'boxSpots': {'Box_Near': {'start': 'initial', 'spots': {
                    'initial': {'room': 'Room_H', 'center': v(-7, 12.5, -12)},
                    'over_gap': {'room': 'Room_H', 'center': v(bottom['x'], bottom['y'] + .5, bottom['z'])},
                }}}}
                with self.assertRaisesRegex(ValueError, f'Box_Near:over_gap.*{name}.*time-gated surface'):
                    Level(raw, sidecar=sidecar)

    def test_cli_zone_star_goal_and_time_requires_zone(self):
        output = io.StringIO()
        with contextlib.redirect_stdout(output):
            self.assertEqual(solve.main([SANDBOX, '--zone', 'H', '--time', 'night', '--zone-goal-star', STAR]), 0)
        self.assertIn(f'star {STAR}', output.getvalue())
        error = io.StringIO()
        with contextlib.redirect_stderr(error):
            self.assertEqual(solve.main([SANDBOX, '--time', 'night']), 2)
        self.assertIn('need --zone', error.getvalue())


class NightSensorTests(unittest.TestCase):
    def setUp(self):
        self.level = Level(sensor_level(), zone_reset=True)
        self.day = self.level.initial()
        self.night = dict(self.level.moves(self.day))[ENTER_NIGHT]
        self.outside = dict(self.level.moves(self.night))[LEAVE_NIGHT]
        self.doubled = dict(self.level.moves(self.outside))['scale', 'Room_A', 'Double', 'floor']

    def test_sensor_star_requires_night_edge_and_ignores_reset_edge(self):
        lv = self.level
        self.assertNotIn('Sensor_Gated', lv.lit_sensors(self.day))
        self.assertIn('Sensor_Gated', lv.lit_sensors(self.night))
        self.assertEqual(self.night.stars, set())
        self.assertEqual(self.outside.stars, set())
        self.assertNotIn('Sensor_Gated', lv.lit_sensors(self.doubled))
        self.assertEqual(self.doubled.stars, set())
        moves = dict(lv.moves(self.doubled))
        restored = moves['scale', 'Room_A', 'One', 'floor']
        self.assertIn('Sensor_Gated', lv.lit_sensors(restored))
        self.assertEqual(restored.stars, {STAR})
        self.assertIn('Sensor_Gated', lv.lit_sensors(moves[RESET]))
        self.assertEqual(moves[RESET].stars, set())

    def test_zone_reset_keeps_time_stars_and_latches(self):
        raw = sensor_level()
        raw['rooms'][0]['scale']['initial'] = 'Double'
        lv = Level(raw, zone_scope={'zone': 'H', 'time': 'Night'}, zone_reset=True)
        start = lv.initial()
        self.assertEqual((start.stars, start.latched), (set(), set()))
        lit_star = dict(lv.moves(start))['scale', 'Room_A', 'One', 'floor']
        reset = dict(lv.moves(lit_star))[RESET]
        self.assertEqual((reset.room, reset.scales), ('Room_A', ('Double',)))
        self.assertNotIn('Sensor_Gated', lv.lit_sensors(reset))
        self.assertEqual((reset.time, reset.stars, reset.latched), ('Night', {STAR}, {'Sensor_Gated'}))

    def test_per_aperture_occlusion_uses_current_scale(self):
        lv = self.level
        self.assertEqual(lv.lit_sensors(self.outside), {'Sensor_Gated', 'Sensor_Free'})
        self.assertEqual(lv.lit_sensors(self.doubled), {'Sensor_Free'})
        self.assertEqual(lv.lit_sensors(self.outside), {'Sensor_Gated', 'Sensor_Free'})

    def test_latched_sensor_powers_door_after_dark(self):
        lv = self.level
        door = 'Socket_H_P'
        self.assertNotIn(door, lv.powered(self.day))
        self.assertIn(door, lv.powered(self.night))
        self.assertNotIn('Sensor_Gated', lv.lit_sensors(self.doubled))
        self.assertIn('Sensor_Gated', self.doubled.latched)
        self.assertNotIn(door, lv.powered(self.doubled._replace(latched=frozenset())))
        self.assertIn(door, lv.powered(self.doubled))

    def test_night_door_reconceals_after_day_returns(self):
        raw = sensor_level()
        raw['rooms'][1]['doors'][1]['concealed'] = True
        raw['figures'] = [dict(id='F_Night_Door', shape='Door', socket='Socket_H_P', time='night',
                               eye=v(0, 1.65, 0), lookAt=v(0, 1, 4))]
        lv = Level(raw)
        night = dict(lv.moves(lv.initial()))[ENTER_NIGHT]
        door, reveal = 'Socket_H_P', ('reveal', 'F_Night_Door')
        self.assertIn(door, lv.ch5.concealed(night))
        revealed = dict(lv.moves(night))[reveal]
        self.assertNotIn(door, lv.ch5.concealed(revealed))
        outside = dict(lv.moves(revealed))[LEAVE_NIGHT]
        day = dict(lv.moves(outside))[ENTER_DAY]
        self.assertEqual(day.time, 'Day')
        self.assertIn(door, lv.ch5.concealed(day))
        self.assertEqual(day.revealed, {'F_Night_Door'})
        self.assertNotIn(reveal, dict(lv.moves(day._replace(revealed=frozenset()))))


if __name__ == '__main__':
    unittest.main()
