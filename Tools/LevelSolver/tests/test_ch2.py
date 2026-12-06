"""Finite Ch2 motion and source-backed seven-box replay (no Unity)."""
import itertools
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
import numpy as np

SOLVER = Path(__file__).resolve().parents[1]
ROOT = SOLVER.parents[1]
sys.path.insert(0, str(SOLVER))
from solve import Level, analyze, pair, parse_forbid, state_json
from physical_model import object_exit_position, opening_fits, distance_to_opening
from pose24 import turn
from test_solver import room, door, layout


def spot(rid, center, **extra):
    return dict(room=rid, center=center, **extra)


def wall_case(size=1, passes='Both', limit=0):
    raw = layout([room('A', [door('a', passes=passes, maxObjectSize=limit)]),
                  room('B', [door('b', 'South')], x=20)], [('a', 'b')], objectTraversal=True,
                 objects=[dict(id='box', roomId='A', position=[0, 0, 2], size=size)])
    side = dict(model='ch2', boxSpots={'box': dict(start='start', spots={
        'start': spot('A', [0, size / 2, 2]),
        'exit': spot('B', [0, size / 2, -4 + size / 2 + .01]),
        'clear': spot('B', [0, size / 2, -4 + size / 2 + 1.01])},
        pushes=[{'from': 'start', 'via': 'a'}])})
    return raw, side


def floor_case(**source):
    raw, side = wall_case()
    raw['rooms'][0]['doors'] = [door('a', 'Floor', up='North', **source)]
    entry = side['boxSpots']['box']
    entry['spots']['start'] = spot('A', [2, .5, 0])
    entry['spots']['over'] = spot('A', [0, .5, 0])
    entry['pushes'] = [{'from': 'start', 'to': 'over'}]
    return raw, side


def rotation_case():
    raw, side = wall_case()
    raw['rooms'][0]['size'] = [8, 8, 8]
    raw['rooms'][0]['rotation'] = {'allowedAxes': ['X']}
    raw['rooms'][0]['doors'] = [door('a', elevation=2.9)]
    entry = side['boxSpots']['box']
    entry['spots']['start'] = spot('A', [0, .5, 0])
    entry['pushes'] = []
    return raw, side


def nudge_case(size=1):
    raw, side = wall_case(size)
    raw['objects'][0]['roomId'] = 'B'
    entry = side['boxSpots']['box']
    entry['start'] = 'exit'
    entry['pushes'] = []
    return raw, side


class Ch2TransferTests(unittest.TestCase):
    def test_snow_wall_splits_player_region_but_not_door_discovery(self):
        a = room('A', [door('north', kind='Reconfigurable'), door('goal', 'East', offset=2)],
                 standingDoors=[dict(id='panel', center=[0, 0, -2], facing='South',
                                     front={'socketId': 'front', 'kind': 'Reconfigurable'},
                                     back={'socketId': 'back'})],
                 fixtures=[dict(id='wall', type='Block', center=[0, 1.3, 0], size=[8, 2.6, 1])])
        raw = layout([a, room('B', [door('b', 'West')], x=20)], [('goal', 'b')])
        raw['playerSpawn']['position'] = [0, 0, -3]
        side = dict(model='ch2', boxSpots={})
        level = Level(raw, side)
        self.assertIn('north', level.initial().discovered)
        self.assertFalse(analyze(level, forbid='connect:front:north')['solvable'])
        self.assertEqual(analyze(level)['shortest_length'], 3)
        for width, height in ((6, 2.6), (8, 1.0)):
            with self.subTest(width=width, height=height):
                a['fixtures'][0].update(center=[0, height / 2, 0], size=[width, height, 1])
                self.assertEqual(analyze(Level(raw, side), forbid='connect')['shortest_length'], 1)

    def test_high_wall_door_requires_reachable_surface_at_opening(self):
        raw = layout([room('A', [door('a', elevation=2.5)], fixtures=[
            dict(type='Block', id='first', center=[0, .625, 0], size=[2, 1.25, 2]),
            dict(type='Block', id='landing', center=[0, 1.15, 3], size=[3, 2.3, 2]),
        ]), room('B', [door('b', 'South')], x=20)], [('a', 'b')])
        side = dict(model='ch2', boxSpots={})
        self.assertFalse(analyze(Level(raw, side))['solvable'])
        self.assertTrue(analyze(Level(raw, side), forbid='connect')['solvable'])
        raw['rooms'][0]['fixtures'][0].update(center=[0, .5, 0], size=[2, 1, 2])
        raw['rooms'][0]['fixtures'].insert(1, dict(type='Block', id='middle', center=[0, .9, 1.5], size=[2, 1.8, 1]))
        self.assertTrue(analyze(Level(raw, side))['solvable'])
        raw['rooms'][0]['fixtures'][-1]['center'][2] = 2.9
        self.assertFalse(analyze(Level(raw, side), forbid='connect')['solvable'])

    def test_objectonly_independent_player_stays(self):
        l = Level(*wall_case(passes='ObjectOnly'))
        s = l.initial()
        r = l.replay(s, ('box-via', 'box', 'a', 'b'))
        self.assertTrue(r.accepted)
        self.assertEqual(r.state.room, 'A')
        self.assertEqual(r.state.boxes, ('exit',))
        self.assertEqual(r.state.links, s.links)
        self.assertEqual(r.state.disarmed, (frozenset({'b'}),))
        self.assertEqual(l.replay(s, ('traverse', 'a', 'b')).reason, 'TypeBlocked')

    def test_both_end_pass_matrix_and_type_priority(self):
        for a, b in itertools.product(('Both', 'ObjectOnly', 'PlayerOnly'), repeat=2):
            raw, side = wall_case(passes=a, limit=.1)
            raw['rooms'][1]['doors'][0]['passes'] = b
            l = Level(raw, side)
            with self.subTest(a=a, b=b):
                why = l.replay(l.initial(), ('box-via', 'box', 'a', 'b')).reason
                self.assertEqual(why, 'TypeBlocked' if 'PlayerOnly' in (a, b) else 'TooLarge')
                player = l.ch2.pass_reason(l.initial(), 'a', 'b', 'player')
                self.assertEqual(player, 'TypeBlocked' if 'ObjectOnly' in (a, b) else None)

    def test_size_limits_both_ends_and_tolerance(self):
        for size, limit_a, limit_b, accepted in ((.5, .5, 0, True), (.5001, .5, 0, True),
                (.50011, .5, 0, False), (1, 0, .5, False), (.5, 1, .5, True), (1, 0, 0, True)):
            raw, side = wall_case(size, limit=limit_a)
            raw['rooms'][1]['doors'][0]['maxObjectSize'] = limit_b
            l = Level(raw, side)
            with self.subTest(size=size, a=limit_a, b=limit_b):
                r = l.replay(l.initial(), ('box-via', 'box', 'a', 'b'))
                self.assertEqual(r.accepted, accepted)
                if not accepted:
                    self.assertEqual(r.reason, 'TooLarge')

    def test_fit_tolerance_separate_from_size_rule(self):
        l = Level(*wall_case())
        fr = l.frame(l.initial(), 'a')
        self.assertTrue(opening_fits(fr, fr['center'] + fr['right'] * .601, 1))
        self.assertFalse(opening_fits(fr, fr['center'] + fr['right'] * .6011, 1))
        for endpoint in (0, 1):
            raw, side = wall_case()
            raw['rooms'][endpoint]['doors'][0]['width'] = .8
            l = Level(raw, side)
            self.assertEqual(l.replay(l.initial(), ('box-via', 'box', 'a', 'b')).reason, 'DoesNotFit')

    def test_connection_and_both_end_power_required(self):
        for endpoint in (0, 1):
            raw, side = wall_case()
            raw['rooms'][endpoint]['doors'][0]['powered'] = False
            l = Level(raw, side)
            self.assertEqual(l.replay(l.initial(), ('box-via', 'box', 'a', 'b')).reason, 'Unpowered')
        raw, side = wall_case()
        raw['connections'] = []
        l = Level(raw, side)
        self.assertEqual(l.replay(l.initial(), ('box-via', 'box', 'a', None)).reason, 'NotConnected')
        self.assertFalse(any(m[0] == 'box-via' for m, _ in l.moves(l.initial())))

    def test_explicit_graph_and_push_side_pose_conditions(self):
        raw, side = wall_case()
        entry = side['boxSpots']['box']
        entry['spots']['other'] = spot('A', [1, .5, 0])
        l = Level(raw, side)
        self.assertEqual(l.replay(l.initial(), ('box', 'box', 'start', 'other')).reason, 'Unavailable')
        entry['pushes'].append({'from': 'start', 'to': 'other', 'poses': {'A': [1]}})
        self.assertNotIn(('box', 'box', 'start', 'other'), dict(Level(raw, side).moves(Level(raw, side).initial())))
        entry['pushes'][-1]['poses'] = {'A': [0]}
        side.update(playerSpots={'near': spot('A', [0, .9, 0]), 'far': spot('A', [2, .9, 0])}, playerStart='far')
        entry['pushes'][-1]['playerSpots'] = ['near']
        l = Level(raw, side)
        self.assertEqual(l.replay(l.initial(), ('box', 'box', 'start', 'other')).reason, 'Unavailable')
        r = l.replay(l.initial()._replace(player='near'), ('box', 'box', 'start', 'other'))
        self.assertTrue(r.accepted)

    def test_local_destination_occupied(self):
        raw, side = wall_case()
        raw['rooms'][0]['fixtures'] = [dict(id='block', type='Block', center=[2, .5, 0], size=[1, 1, 1])]
        entry = side['boxSpots']['box']
        entry['spots']['occupied'] = spot('A', [2, .5, 0])
        entry['pushes'].append({'from': 'start', 'to': 'occupied'})
        l = Level(raw, side)
        self.assertEqual(l.replay(l.initial(), ('box', 'box', 'start', 'occupied')).reason, 'ExitBlocked')

    def test_push_away_from_wall_has_no_standing_room(self):
        raw, side = wall_case()
        entry = side['boxSpots']['box']
        entry['spots']['inward'] = spot('A', [-2.25, .5, 2])
        entry['pushes'] = [{'from': 'start', 'to': 'inward'}]
        move = ('box', 'box', 'start', 'inward')
        for x, reason in ((-3.49, 'NoStandingRoom'), (-2.75, None)):
            with self.subTest(x=x):
                entry['spots']['start']['center'][0] = x
                l = Level(raw, side)
                s = l.initial()
                result = l.replay(s, move)
                self.assertEqual(result.reason, reason)
                if reason:
                    self.assertEqual(result.state, s)
                    self.assertNotIn(move, dict(l.moves(s)))

    def test_push_through_door_requires_standing_room(self):
        raw, side = wall_case()
        raw['rooms'][0]['fixtures'] = [dict(id='screen', type='Block', center=[0, 1, 1], size=[2, 2, .4])]
        l = Level(raw, side)
        self.assertEqual(l.replay(l.initial(), ('box-via', 'box', 'a', 'b')).reason, 'NoStandingRoom')

    def test_exit_occupied_by_box_or_fixed_geometry(self):
        for blocker in ('box', 'fixture'):
            raw, side = wall_case()
            if blocker == 'box':
                raw['objects'].append(dict(id='plug', roomId='B', position=[0, 0, -3], size=1))
                side['boxSpots']['plug'] = dict(start='s', spots={'s': spot('B', [0, .5, -3])})
            else:
                raw['rooms'][1]['fixtures'] = [dict(id='plug', type='Block', center=[0, .5, -3.5], size=[1, 1, 1])]
            l = Level(raw, side)
            s = l.initial()
            r = l.replay(s, ('box-via', 'box', 'a', 'b'))
            self.assertEqual(r.reason, 'ExitBlocked')
            self.assertEqual(r.state, s)

    def test_finite_player_exit_occupancy_and_walk_clear(self):
        raw, side = wall_case()
        raw['rooms'] = [raw['rooms'][0], room('G', x=40)]
        raw['goal']['roomId'] = 'G'
        raw['rooms'][0]['doors'] = [door('a', 'East'), door('b', 'West')]
        side['boxSpots']['box']['spots']['start'] = spot('A', [2, .5, 0])
        side['boxSpots']['box']['spots']['exit'] = spot('A', [-3.49, .5, 0])
        del side['boxSpots']['box']['spots']['clear']
        side.update(playerSpots={'exit': spot('A', [-3.5, .9, 0]), 'clear': spot('A', [-1, .9, 0])},
                    playerStart='exit', playerMoves=[{'from': 'exit', 'to': 'clear'}])
        l = Level(raw, side)
        s = l.initial()
        self.assertEqual(l.replay(s, ('box-via', 'box', 'a', 'b')).reason, 'ExitBlocked')
        self.assertFalse(l.traversable(s, 'a', 'b', 'object', 1))
        s = l.replay(s, ('walk', 'exit', 'clear')).state
        self.assertTrue(l.replay(s, ('box-via', 'box', 'a', 'b')).accepted)

    def test_wall_mapping_preserves_offcenter_then_clamps(self):
        raw, side = wall_case(.5)
        entry = side['boxSpots']['box']
        entry['spots']['start'] = spot('A', [.4, .25, 2])
        entry['spots']['exit'] = spot('B', [.4, .25, -3.74])
        l = Level(raw, side)
        r = l.replay(l.initial(), ('box-via', 'box', 'a', 'b'))
        self.assertTrue(r.accepted)
        np.testing.assert_allclose(r.events[0]['arrival'], [20.4, .25, -3.74])
        a, b = l.frame(l.initial(), 'a'), l.frame(l.initial(), 'b')
        c = object_exit_position(a, b, a['center'] + a['right'] * 10 + a['up'] * 10, .5)
        np.testing.assert_allclose(c, [20.85, 1.95, -3.74])

    def test_floor_hatch_to_wall_landing_no_extra_step(self):
        l = Level(*floor_case())
        r = l.replay(l.initial(), ('box', 'box', 'start', 'over'))
        self.assertTrue(r.accepted)
        self.assertEqual(r.state.room, 'A')
        self.assertEqual(r.state.boxes, ('exit',))
        np.testing.assert_allclose(r.events[0]['arrival'], [20, 1.1, -3.49])
        np.testing.assert_allclose(l.ch2.position('box', 'exit'), [20, .5, -3.49])

    def test_wall_to_ceiling_and_floor_landing(self):
        for face, arrival_y in (('Ceiling', 3.49), ('Floor', .51)):
            raw, side = wall_case()
            raw['rooms'][1]['doors'] = [door('b', face, up='North')]
            side['boxSpots']['box']['spots']['exit'] = spot('B', [0, .5, -.6])
            l = Level(raw, side)
            r = l.replay(l.initial(), ('box-via', 'box', 'a', 'b'))
            self.assertTrue(r.accepted)
            np.testing.assert_allclose(r.events[0]['arrival'], [20, arrival_y, -.6])
            self.assertEqual(r.state.boxes, ('exit',))

    def test_closed_unpowered_type_size_hatches_support_box(self):
        for change in ('sealed', 'unpowered', 'type', 'size', 'disabled'):
            raw, side = floor_case()
            if change == 'sealed':
                raw['connections'] = []
            elif change == 'unpowered':
                raw['rooms'][1]['doors'][0]['powered'] = False
            elif change == 'type':
                raw['rooms'][0]['doors'][0]['passes'] = 'PlayerOnly'
            elif change == 'size':
                raw['rooms'][0]['doors'][0]['maxObjectSize'] = .5
            else:
                raw['objectTraversal'] = False
            l = Level(raw, side)
            r = l.replay(l.initial(), ('box', 'box', 'start', 'over'))
            with self.subTest(change=change):
                self.assertTrue(r.accepted)
                self.assertEqual(r.state.boxes, ('over',))
                self.assertFalse(r.events)

    def test_blocked_hatch_supports_and_reports_refusal(self):
        raw, side = floor_case()
        raw['rooms'][1]['fixtures'] = [dict(id='plug', type='Block', center=[0, .5, -3.5], size=[1, 1, 1])]
        l = Level(raw, side)
        r = l.replay(l.initial(), ('box', 'box', 'start', 'over'))
        self.assertTrue(r.accepted)
        self.assertEqual(r.state.boxes, ('over',))
        self.assertEqual(r.events[0]['reason'], 'ExitBlocked')

    def test_missing_landing_spot_is_input_error(self):
        raw, side = wall_case()
        del side['boxSpots']['box']['spots']['exit']
        l = Level(raw, side)
        with self.assertRaisesRegex(ValueError, 'undeclared settled spot'):
            l.replay(l.initial(), ('box-via', 'box', 'a', 'b'))

    def test_ceiling_arrival_falls_to_first_support(self):
        raw, side = wall_case()
        raw['rooms'][1]['doors'] = [door('b', 'Ceiling', up='North')]
        raw['rooms'][1]['fixtures'] = [dict(id='support', type='Block', center=[0, .5, -.6], size=[2, 1, 2])]
        side['boxSpots']['box']['spots']['exit'] = spot('B', [0, 1.5, -.6])
        l = Level(raw, side)
        r = l.replay(l.initial(), ('box-via', 'box', 'a', 'b'))
        self.assertTrue(r.accepted)
        self.assertEqual(r.state.boxes, ('exit',))

    def test_connect_opening_hatch_triggers_free_settlement(self):
        raw, side = floor_case()
        raw['connections'] = []
        for r in raw['rooms']:
            r['doors'][0].update(kind='Reconfigurable', discovered=True)
        l = Level(raw, side)
        s = l.replay(l.initial(), ('box', 'box', 'start', 'over')).state
        self.assertEqual(s.boxes, ('over',))
        r = l.replay(s, ('connect', 'a', 'b'))
        self.assertTrue(r.accepted)
        self.assertEqual(r.state.room, 'A')
        self.assertEqual(r.state.boxes, ('exit',))
        self.assertTrue(r.events[0]['automatic'])


class Ch2RotationArmingTests(unittest.TestCase):
    def test_rotation_rearms_stationary_delivered_box(self):
        # Levels_C2_F_v0.2.md §3.2: enter by another door, then rotate B.
        raw, side = wall_case()
        b = raw['rooms'][1]
        b.update(size=[8, 8, 8], rotation={'allowedAxes': ['X']}, ceiling=True)
        raw['rooms'][0]['doors'].append(door('aw', 'East'))
        b['doors'].append(door('bw', 'East'))
        raw['connections'].append(dict(a='aw', b='bw'))
        l = Level(raw, side)
        s = l.initial()
        for move in (('box-via', 'box', 'a', 'b'), ('traverse', 'aw', 'bw')):
            r = l.replay(s, move)
            self.assertTrue(r.accepted, r.reason)
            s = r.state
        self.assertEqual(s.disarmed, (frozenset({'b'}),))
        center = l.ch2.position('box', s.boxes[0])
        self.assertLessEqual(distance_to_opening(l.frame(s, 'b'), center) - .5, .5)
        r = l.replay(s, ('rotate', 'B', 'X+'))
        self.assertTrue(r.accepted, r.reason)
        self.assertEqual(r.state.boxes, s.boxes)
        np.testing.assert_array_equal(l.ch2.position('box', r.state.boxes[0]), center)
        self.assertFalse(r.events)
        self.assertAlmostEqual(distance_to_opening(l.frame(r.state, 'b'), center) - .5, 7.125)
        self.assertEqual(r.state.disarmed, (frozenset(),))
        # Returning the opening near the box must not disarm it again.
        back = l.replay(r.state, ('rotate', 'B', 'X-'))
        self.assertTrue(back.accepted, back.reason)
        self.assertEqual(back.state.disarmed, (frozenset(),))

    def test_rotation_auto_drop_player_stays_and_world_fixed(self):
        l = Level(*rotation_case())
        r = l.replay(l.initial(), ('rotate', 'A', 'X+'))
        self.assertTrue(r.accepted)
        self.assertEqual(r.state.room, 'A')
        self.assertEqual(r.state.boxes, ('exit',))
        self.assertTrue(r.events[0]['automatic'])
        raw, side = rotation_case()
        side['boxSpots']['box']['spots']['start'] = spot('A', [2, .5, 2])
        l = Level(raw, side)
        s = l.initial()
        r = l.replay(s, ('rotate', 'A', 'X+'))
        self.assertTrue(r.accepted)
        self.assertEqual(r.state.boxes, s.boxes)
        np.testing.assert_allclose(l.ch2.position('box', r.state.boxes[0]), [2, .5, 2])

    def test_target_pose_objectblocked_rollback(self):
        raw, side = rotation_case()
        raw['rooms'][0]['fixtures'] = [dict(id='crusher', type='Block', center=[0, 4, 3.5], size=[1, 1, 1])]
        l = Level(raw, side)
        s = l.initial()
        r = l.replay(s, ('rotate', 'A', 'X+'))
        self.assertEqual(r.reason, 'ObjectBlocked')
        self.assertEqual(r.state, s)
        self.assertNotIn(('rotate', 'A', 'X+'), dict(l.moves(s)))

    def test_plate_only_upward_under_current_gravity(self):
        raw, side = rotation_case()
        side['boxSpots']['box']['spots']['start'] = spot('A', [2, .5, 2], plates=['p'])
        side['plates'] = {'p': dict(room='A', normal=[0, 1, 0], powers=['b'])}
        l = Level(raw, side)
        s = l.initial()
        self.assertIn('b', l.powered(s))
        s = l.replay(s, ('rotate', 'A', 'X+')).state
        self.assertNotIn('b', l.powered(s))
        s = l.replay(s, ('rotate', 'A', 'X-')).state
        self.assertIn('b', l.powered(s))
        side['plates']['p']['normal'] = [.6, .8, 0]
        l = Level(raw, side)
        self.assertNotIn('b', l.powered(l.initial()))

    def test_fixture_plate_face_is_used_without_sidecar_normal(self):
        raw, side = rotation_case()
        raw['rooms'][0]['fixtures'] = [dict(id='tray', type='Tray', face='Floor', center=[2, 0, 2],
                                          plate=dict(id='p', powers=['b']))]
        side['boxSpots']['box']['spots']['start'] = spot('A', [2, .5, 2], plates=['p'])
        l = Level(raw, side)
        s = l.initial()
        self.assertIn('b', l.powered(s))
        r = l.replay(s, ('rotate', 'A', 'X+'))
        self.assertTrue(r.accepted)
        self.assertNotIn('b', l.powered(r.state))

    def test_selfloop_once_rearm_and_other_box_independent(self):
        l = Level(str(ROOT / 'Assets/_Project/Data/Levels/Sandbox_ObjectDoors_01.json'))
        s = l.initial()._replace(room='Room_E')
        r = l.replay(s, ('box-via', 'Box_Loop', 'Socket_E_02', 'Socket_E_03'))
        self.assertTrue(r.accepted)
        s = r.state
        i = l.box_ids.index('Box_Loop')
        self.assertEqual(s.disarmed[i], frozenset({'Socket_E_03'}))
        self.assertEqual(l.replay(s, ('box-via', 'Box_Loop', 'Socket_E_03', 'Socket_E_02')).reason, 'Disarmed')
        self.assertTrue(l.ch2.open_for_box(s, 'Box_Big', 'Socket_E_03'))
        # E_exit sits against the west wall: nobody can stand behind it to push it east (#87), so move it directly.
        self.assertEqual(l.replay(s, ('box', 'Box_Loop', 'E_exit', 'E_clear')).reason, 'NoStandingRoom')
        s = l.ch2.place(s, 'Box_Loop', 'E_clear')
        self.assertFalse(s.disarmed[i])
        s = l.ch2.place(s, 'Box_Loop', 'E_exit')
        r = l.replay(s, ('box-via', 'Box_Loop', 'Socket_E_03', 'Socket_E_02'))
        self.assertTrue(r.accepted)
        self.assertEqual(r.state.boxes[i], 'E_return')
        # With no connection there is no teleport to the opposite side.
        s = l.initial()._replace(room='Room_E', links=frozenset())
        self.assertFalse(any(m[0] == 'box' for m, _ in l.moves(s)))
        self.assertFalse(any(m[0] == 'box-via' for m, _ in l.moves(s)))

    def test_rearm_distance_rectangle_normal_lateral_strict_boundary(self):
        l = Level(*wall_case())
        s = l.initial()
        fr = l.frame(s, 'a')
        for direction in (fr['normal'], fr['right']):
            base = fr['center'] if np.array_equal(direction, fr['normal']) else fr['center'] + fr['right'] * fr['w'] / 2
            exact = base + direction * 1.
            self.assertAlmostEqual(distance_to_opening(fr, exact), 1.)
            self.assertEqual(l.ch2.rearm(s, 'box', exact, {'a'}), frozenset({'a'}))
            self.assertFalse(l.ch2.rearm(s, 'box', exact + direction * .00001, {'a'}))

    def test_connect_leaves_delivered_box_plate_and_reset(self):
        raw, side = wall_case()
        raw['rooms'].append(room('G', [door('g', kind='Reconfigurable', discovered=True)], x=40))
        raw['goal']['roomId'] = 'G'
        for r in raw['rooms'][:2]:
            r['doors'][0]['kind'] = 'Reconfigurable'
        side['boxSpots']['box']['spots']['exit']['plates'] = ['p']
        side['plates'] = {'p': dict(room='B', normal=[0, 1, 0], powers=['g'])}
        l = Level(raw, side)
        s0 = l.initial()
        s = l.replay(s0, ('box-via', 'box', 'a', 'b')).state
        s = l.replay(s, ('connect', 'a', 'g')).state
        self.assertEqual(s.boxes, ('exit',))
        self.assertIn('g', l.powered(s))
        self.assertIn(pair('a', 'g'), s.links)
        self.assertNotIn(pair('a', 'b'), s.links)
        self.assertEqual(l.replay(s, ('reset',)).state, s0)
        self.assertFalse(any(m[0] == 'reset' for m, _ in l.moves(s)))

    def test_forbids_direct_automatic_and_legacy_carry(self):
        l = Level(*wall_case())
        direct = ('box-via', 'box', 'a', 'b')
        for spec in ('box', 'box:box', 'box-via:a', 'box-via:b', 'box-via:box:a', 'box-via:box:b'):
            predicate = parse_forbid(spec, l)
            self.assertTrue(predicate(direct))
            self.assertTrue(predicate(('box', 'box', 'old', 'new', 'a', 'b')))
            self.assertEqual(l.ch2.transitions(l.initial(), predicate)[0], [(m, s) for m, s in l.moves(l.initial()) if m[0] != 'box-via'])
        l = Level(*rotation_case())
        for spec in ('box', 'box:box', 'box-via:a', 'box-via:b', 'box-via:box:b'):
            moves, _ = l.ch2.transitions(l.initial(), parse_forbid(spec, l))
            self.assertNotIn(('rotate', 'A', 'X+'), dict(moves))
        for spec in ('box-via', 'box-via:unknown', 'box-via:no:a', 'box-via:box:a:b'):
            with self.assertRaises(ValueError):
                parse_forbid(spec, l)

    def test_box_forbid_covers_settling_without_door_crossing(self):
        raw, side = rotation_case()
        raw['rooms'][0]['fixtures'] = [dict(id='support', type='Block', center=[2, .5, 0], size=[1, 1, 1])]
        entry = side['boxSpots']['box']
        entry['spots']['start'] = spot('A', [2, 1.5, 0])
        entry['spots']['down'] = spot('A', [2, .5, 0])
        l = Level(raw, side)
        s = l.initial()
        result = l.replay(s, ('rotate', 'A', 'X+'))
        self.assertTrue(result.accepted)
        self.assertEqual(result.state.boxes, ('down',))
        self.assertFalse(result.events)
        moves, _ = l.ch2.transitions(s, parse_forbid('box:box', l))
        self.assertNotIn(('rotate', 'A', 'X+'), dict(moves))


class Ch2NudgeTests(unittest.TestCase):
    def test_wall_nudge_grid_minimum_and_arming(self):
        l = Level(*nudge_case())
        s = l.initial()._replace(disarmed=(frozenset({'b'}),))
        r = l.replay(s, ('traverse', 'a', 'b'))
        self.assertTrue(r.accepted)
        self.assertEqual(r.state.room, 'B')
        self.assertEqual(r.state.boxes, ('clear',))
        self.assertFalse(r.state.disarmed[0])
        self.assertEqual(r.events[0]['nudge'], ['exit', 'clear'])
        self.assertFalse(parse_forbid('box-via:a', l)(('traverse', 'a', 'b')))
        self.assertNotIn(('traverse', 'a', 'b'), dict(l.ch2.transitions(s, parse_forbid('box:box', l))[0]))

    def test_missing_nudge_spot_rejects_with_detail(self):
        raw, side = nudge_case()
        del side['boxSpots']['box']['spots']['clear']
        l = Level(raw, side)
        s = l.initial()
        r = l.replay(s, ('traverse', 'a', 'b'))
        self.assertEqual(r.reason, 'ExitBlocked')
        self.assertIn('nudge target missing', r.detail)
        self.assertEqual(r.state, s)

    def test_nudge_not_enabled_without_object_traversal(self):
        raw, side = nudge_case()
        raw['objectTraversal'] = False
        l = Level(raw, side)
        self.assertEqual(l.replay(l.initial(), ('traverse', 'a', 'b')).reason, 'ExitBlocked')
        raw, side = nudge_case()
        side.pop('model')
        l = Level(raw, side)
        self.assertFalse(l.traversable(l.initial(), 'a', 'b'))

    def test_box_arrival_never_nudges_even_when_player_can(self):
        raw, side = nudge_case()
        raw['objects'].append(dict(id='incoming', roomId='A', position=[0, 0, 2], size=1))
        side['boxSpots']['incoming'] = dict(start='s', spots={'s': spot('A', [0, .5, 2])},
                                           pushes=[{'from': 's', 'via': 'a'}])
        l = Level(raw, side)
        s = l.initial()
        r = l.replay(s, ('box-via', 'incoming', 'a', 'b'))
        self.assertEqual(r.reason, 'ExitBlocked')
        self.assertEqual(r.state, s)
        self.assertTrue(l.replay(s, ('traverse', 'a', 'b')).accepted)

    def test_nudge_sweep_obstacle_and_max_shift(self):
        for blocker in ('obstacle', 'too_far'):
            raw, side = nudge_case()
            if blocker == 'obstacle':
                raw['rooms'][1]['fixtures'] = [dict(id='block', type='Block', center=[0, .5, -2], size=[1, 1, 1])]
            else:
                side['boxSpots']['box']['spots']['exit']['center'][2] = -4.1
            l = Level(raw, side)
            r = l.replay(l.initial(), ('traverse', 'a', 'b'))
            self.assertEqual(r.reason, 'ExitBlocked')

    def test_nudge_requires_support_and_inside_room(self):
        raw, side = nudge_case()
        raw['rooms'][1]['doors'].append(door('h', 'Floor', up='North', offsetZ=-2.49))
        raw['rooms'].append(room('G', [door('g', 'Ceiling', up='North')], x=40))
        raw['goal']['roomId'] = 'G'
        raw['connections'].append(dict(a='h', b='g'))
        l = Level(raw, side)
        r = l.replay(l.initial(), ('traverse', 'a', 'b'))
        self.assertEqual(r.reason, 'ExitBlocked')
        # All allowed candidate shifts remain over the open hatch.
        self.assertIn('supported nudge', r.detail)
        raw, side = nudge_case()
        raw['rooms'][1]['size'][2] = 1.5
        raw['rooms'][1]['doors'][0]['wall'] = 'South'
        side['boxSpots']['box']['spots']['exit']['center'][2] = -.24
        l = Level(raw, side)
        self.assertEqual(l.replay(l.initial(), ('traverse', 'a', 'b')).reason, 'ExitBlocked')

    def test_hatch_direction_order_and_fallback(self):
        raw, side = nudge_case(.5)
        raw['rooms'][0]['doors'][0]['passes'] = 'PlayerOnly'  # hatch supports the box
        raw['rooms'][1]['doors'] = [door('b', 'Floor', up='North')]
        entry = side['boxSpots']['box']
        entry['spots']['exit'] = spot('B', [0, .25, .4])
        entry['spots']['clear'] = spot('B', [0, .25, 1.4])
        l = Level(raw, side)
        self.assertEqual(l.replay(l.initial(), ('traverse', 'a', 'b')).state.boxes, ('clear',))
        entry['spots']['exit'] = spot('B', [.7, .25, 0])
        entry['spots']['clear'] = spot('B', [1.45, .25, 0])
        raw['rooms'][1]['fixtures'] = [dict(id=str(sign), type='Block', center=[.7, .25, sign * 1.4], size=[.4, .5, .2]) for sign in (-1, 1)]
        l = Level(raw, side)
        r = l.replay(l.initial(), ('traverse', 'a', 'b'))
        self.assertTrue(r.accepted, r.detail)
        self.assertEqual(r.state.boxes, ('clear',))

    def test_multiple_boxes_late_failure_rolls_back_all(self):
        raw, side = nudge_case(.5)
        raw['objects'][0]['id'] = 'a_box'
        entry = side['boxSpots'].pop('box')
        entry['spots']['exit'] = spot('B', [-.6, .25, -3.74])
        entry['spots']['clear'] = spot('B', [-.6, .25, -2.74])
        side['boxSpots']['a_box'] = entry
        raw['objects'].append(dict(id='z_box', roomId='B', position=[.6, 0, -3.74], size=.5))
        side['boxSpots']['z_box'] = dict(start='s', spots={'s': spot('B', [.6, .25, -3.74])})
        raw['rooms'][1]['fixtures'] = [dict(id='block', type='Block', center=[.6, .25, -2.75], size=[.5, .5, .4])]
        l = Level(raw, side)
        s = l.initial()
        r = l.replay(s, ('traverse', 'a', 'b'))
        self.assertEqual(r.reason, 'ExitBlocked')
        self.assertEqual(r.state, s)
        self.assertEqual(r.events[0]['box'], 'a_box')


class Ch2ValidationSearchTests(unittest.TestCase):
    def test_data_validation_limits_unknown_pass_disabled_switch(self):
        for bad in (-.1, 2.20001, float('nan'), float('inf')):
            raw, side = wall_case(limit=bad)
            with self.subTest(limit=bad), self.assertRaisesRegex(ValueError, 'maxObjectSize'):
                Level(raw, side)
        for good in (0, .00001, 2.2):
            Level(*wall_case(limit=good))
        raw, side = wall_case(passes='not-a-rule')
        with self.assertRaisesRegex(ValueError, 'unknown pass'):
            Level(raw, side)
        for field, value in (('passes', 'ObjectOnly'), ('maxObjectSize', .5)):
            raw, side = wall_case()
            raw['objectTraversal'] = False
            raw['rooms'][0]['doors'][0][field] = value
            with self.assertRaisesRegex(ValueError, 'objectTraversal'):
                Level(raw, side)

    def test_schema_errors_crossroom_push_and_missing_box(self):
        raw, side = wall_case()
        side['boxSpots']['box']['pushes'] = [{'from': 'start', 'to': 'exit'}]
        with self.assertRaisesRegex(ValueError, 'cross via a door'):
            Level(raw, side)
        with self.assertRaisesRegex(ValueError, 'explicit boxSpots'):
            Level(raw, {'model': 'ch2'})
        raw, side = wall_case()
        side['boxSpots']['box']['pushes'][0]['poses'] = {'no': [24]}
        with self.assertRaisesRegex(ValueError, 'poses'):
            Level(raw, side)

    def test_legacy_sidecar_and_no_sidecar_unchanged(self):
        raw, side = wall_case()
        side.pop('model')
        a = Level(raw, side)
        self.assertIsNone(a.ch2)
        carry = next((m, s) for m, s in a.moves(a.initial()) if len(m) == 6)
        self.assertEqual(carry[1].room, 'B')
        self.assertNotIn('disarmed', state_json(carry[1]))
        self.assertNotIn('rejections', analyze(a))
        no = Level(raw, {})
        self.assertEqual(list(no.moves(no.initial()))[0][0], ('traverse', 'a', 'b'))
        self.assertFalse(any(m[0].startswith('box') for m, _ in no.moves(no.initial())))
        self.assertIn('frozen at authored position', no.warnings[0])

    def test_json_rejections_and_state_fields(self):
        l = Level(*wall_case(passes='PlayerOnly'))
        r = analyze(l)
        self.assertIn('disarmed', r['initial_state'])
        self.assertTrue(any(row['reason'] == 'TypeBlocked' and row['move'] == 'box-via box a->b' for row in r['rejections']))
        r = analyze(Level(*wall_case(limit=.5)))
        self.assertTrue(any(row['reason'] == 'TooLarge' for row in r['rejections']))
        raw, side = nudge_case()
        del side['boxSpots']['box']['spots']['clear']
        r = analyze(Level(raw, side))
        self.assertTrue(any(row['reason'] == 'ExitBlocked' and 'nudge target missing' in row['detail'] for row in r['rejections']))
        json.dumps(r)

    def test_dead_count_zero_and_real_trap_without_reset_edges(self):
        raw, side = wall_case(passes='ObjectOnly')
        raw['rooms'][0]['doors'].append(door('out', 'East'))
        raw['rooms'].append(room('G', [door('g', 'West')], x=40))
        raw['connections'].append(dict(a='out', b='g'))
        raw['goal']['roomId'] = 'G'
        side['boxSpots']['box']['spots']['exit']['plates'] = ['p']
        side['plates'] = {'p': dict(room='B', normal=[0, 1, 0], powers=['out'])}
        l = Level(raw, side)
        r = analyze(l)
        self.assertEqual(r['shortest_length'], 2)
        self.assertEqual(r['dead_state_count'], 0)
        self.assertTrue(any('pushing path' in f['reason'] for f in r['manual_review'][0]['flags']))
        self.assertTrue(any('landing/nudge' in f['reason'] for f in r['manual_review'][0]['flags']))
        self.assertFalse(analyze(l, forbid='box-via:b')['solvable'])
        self.assertFalse(analyze(l, forbid='box:box')['solvable'])
        raw['rooms'][0]['doors'].append(door('bad', 'South', passes='ObjectOnly'))
        raw['rooms'].insert(2, room('D', [door('d')], x=60))
        raw['connections'].append(dict(a='bad', b='d'))
        side['boxSpots']['box']['pushes'].append({'from': 'start', 'via': 'bad'})
        side['boxSpots']['box']['spots']['trap'] = spot('D', [0, .5, 3.49])
        l = Level(raw, side)
        r = analyze(l)
        self.assertGreater(r['dead_state_count'], 0)
        self.assertTrue(any('bad->d' in f['move'] for f in r['death_frontier']))
        self.assertTrue(all(m[0] != 'reset' for m, _ in l.moves(l.initial())))


class SandboxObjectDoorsReplayTests(unittest.TestCase):
    def test_cli_json_rejections_forbid_and_cap(self):
        path = ROOT / 'Assets/_Project/Data/Levels/Sandbox_ObjectDoors_01.json'
        with tempfile.TemporaryDirectory() as temp:
            out = Path(temp) / 'result.json'
            command = [sys.executable, str(SOLVER / 'solve.py'), str(path), '--json', str(out)]
            p = subprocess.run(command + ['--forbid', 'box-via:Box_Big:A_01'], capture_output=True, text=True)
            self.assertEqual(p.returncode, 0, p.stderr)
            result = json.loads(out.read_text())
            self.assertEqual(result['model'], 'ch2')
            reasons = {r['reason'] for r in result['rejections']}
            self.assertTrue({'TypeBlocked', 'ExitBlocked'} <= reasons)
            self.assertLess(result['forbid_results']['box-via:Box_Big:A_01']['states'], result['states'])
            p = subprocess.run(command + ['--cap', '1'], capture_output=True, text=True)
            self.assertEqual(p.returncode, 2, p.stderr)
            result = json.loads(out.read_text())
            self.assertFalse(result['complete'])
            self.assertIsNone(result['solvable'])
            self.assertNotIn('dead_state_count', result)

    def test_seven_box_autoplay_scene_replay(self):
        l = Level(str(ROOT / 'Assets/_Project/Data/Levels/Sandbox_ObjectDoors_01.json'))
        s0 = s = l.initial()
        def run(move, reason=None):
            nonlocal s
            before = s
            r = l.replay(s, move)
            self.assertEqual(r.reason, reason, (move, r.detail))
            if reason:
                self.assertEqual(r.state, before)
            s = r.state
            return r
        run(('traverse', 'Socket_A_04', 'Socket_R_01'))
        r = run(('rotate', 'Room_R', 'X+'))
        self.assertEqual(s.room, 'Room_R')
        self.assertEqual(r.events[0]['source'], 'Socket_R_02')
        self.assertEqual(r.events[0]['target'], 'Socket_C_02')
        self.assertEqual(s.boxes[l.box_ids.index('Box_Rot')], 'C_exit')
        np.testing.assert_allclose(r.events[0]['arrival'], [20, 1.1, 3.49])
        run(('rotate', 'Room_R', 'X-'))
        run(('traverse', 'Socket_R_01', 'Socket_A_04'))
        run(('box-via', 'Box_Small', 'Socket_A_02', 'Socket_C_01'))
        self.assertEqual(s.boxes[l.box_ids.index('Box_Small')], 'C_exit')
        run(('box-via', 'Box_Large', 'Socket_A_06', 'Socket_C_03'), 'ExitBlocked')
        self.assertEqual(s.boxes[l.box_ids.index('Box_Large')], 'start')
        self.assertEqual(s.boxes[l.box_ids.index('Box_Plug')], 'start')
        run(('box-via', 'Box_Gate', 'Socket_A_03', 'Socket_D_01'))
        self.assertEqual(s.room, 'Room_A')
        run(('traverse', 'Socket_A_03', 'Socket_D_01'), 'TypeBlocked')
        run(('box-via', 'Box_Big', 'Socket_A_01', 'Socket_B_01'))
        self.assertEqual(s.room, 'Room_A')
        self.assertEqual(s.boxes[l.box_ids.index('Box_Big')], 'B_exit')
        r = run(('traverse', 'Socket_A_01', 'Socket_B_01'))
        self.assertEqual(r.events[0]['nudge'], ['B_exit', 'B_clear'])
        run(('traverse', 'Socket_B_02', 'Socket_E_01'))
        self.assertEqual(s.room, l.goal)
        # Replay deliberately continues after the normal BFS terminal room.
        r = run(('box-via', 'Box_Loop', 'Socket_E_02', 'Socket_E_03'))
        self.assertEqual(len(r.events), 1)
        self.assertEqual(s.boxes[l.box_ids.index('Box_Loop')], 'E_exit')
        run(('box-via', 'Box_Loop', 'Socket_E_03', 'Socket_E_02'), 'Disarmed')
        self.assertEqual(l.ch2.settle(s, []), s)
        self.assertEqual(run(('reset',)).state, s0)


if __name__ == '__main__':
    unittest.main()
