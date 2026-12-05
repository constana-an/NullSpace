"""Chapter 6 §2.1 / §2.6 box sliding on ice solver tests (ch6_slide.py + Sandbox_SnowInn_Ice_01)."""
import json
from pathlib import Path
import sys
import unittest
import numpy as np

HERE = Path(__file__).resolve().parent
SOLVER = HERE.parent
ROOT = SOLVER.parents[1]
DATA = ROOT / 'Assets/_Project/Data/Levels'
sys.path.insert(0, str(SOLVER))
sys.path.insert(0, str(HERE))

from solve import Level, analyze  # noqa: E402
from test_solver import door, layout, room  # noqa: E402


def spot(rid, center, **extra):
    return dict(room=rid, center=center, **extra)


class Ch6SlideUnitTests(unittest.TestCase):
    def test_floor_thresholds_skip_standing_door_faces(self):
        from ch6_slide import _thresholds_for_floor
        from physical_model import Room

        raw = room('A', [door('east', 'East')], standingDoors=[
            dict(id='panel', center=[0, 0, 0], facing='East', front={'socketId': 'front'},
                 back={'socketId': 'back'}),
        ])
        patches = _thresholds_for_floor(Room(raw), [2, 0, 0], [4, 0, 2])
        self.assertEqual(len(patches), 1)
        self.assertGreater(patches[0][0][0], 4)

    def test_box_on_ice_uses_only_its_standing_door_face(self):
        ra = room('A', standingDoors=[dict(
            id='panel', center=[0, 0, 0], facing='East',
            front={'socketId': 'front', 'passes': 'PlayerOnly'}, back={'socketId': 'back'},
        )], iceFloors=[dict(id='ice', center=[-1, 0, 0], size=[4, 0, 2])])
        rb = room('B', [door('b', 'West')], x=20)
        raw = layout([ra, rb], [('back', 'b')], objectTraversal=True,
                     objects=[dict(id='box', roomId='A', size=1, position=[-2.5, 0, 0])])
        # 1 m between the box and the west wall: room for the player to push it east (#87).
        side = dict(model='ch2', boxSpots={'box': dict(start='start', spots={
            'start': spot('A', [-2.5, .5, 0]), 'push': spot('A', [-1.5, .5, 0]),
            'exit': spot('B', [-3.49, .5, 0]),
        }, pushes=[{'from': 'start', 'to': 'push'}])})
        lvl = Level(raw, side)
        result = lvl.replay(lvl.initial(), ('box', 'box', 'start', 'push'))
        self.assertTrue(result.accepted)
        self.assertEqual(result.state.boxes, ('exit',))

    def test_rotated_hatch_box_step_over_and_frame_validation(self):
        from check_level_json import Err, check_door

        for offset, frame, expected in ((2.85, .05, 'exit'), (2.75, .15, 'at_wall')):
            with self.subTest(offset=offset):
                hatch = door('a', 'Ceiling', up='South', offsetZ=offset, frameThickness=frame)
                ra = room('A', [hatch], rotation=dict(allowedAxes=['X'], initialQuarterTurns=1),
                          iceFloors=[dict(id='ice', face='North', center=[0, 4, 4], size=[1.2, 8, 0])])
                ra['size'] = dict(x=8, y=8, z=8)
                check_door(ra, hatch)
                with self.assertRaisesRegex(Err, 'does not fit'):
                    check_door(ra, dict(hatch, offsetZ=2.9, frameThickness=.15))
                raw = layout([ra, room('B', [door('b', 'South')], x=20)], [('a', 'b')],
                             objectTraversal=True, objects=[dict(id='box', roomId='A', size=1, position=[0, 0, 0])])
                side = dict(model='ch2', boxSpots={'box': dict(start='start', spots={
                    'start': spot('A', [0, .5, 0]), 'push': spot('A', [0, .5, 1]),
                    'at_wall': spot('A', [0, .5, 3.5]), 'exit': spot('B', [0, .5, -3.49]),
                }, pushes=[{'from': 'start', 'to': 'push'}])})
                lvl = Level(raw, side)
                result = lvl.replay(lvl.initial(), ('box', 'box', 'start', 'push'))
                self.assertTrue(result.accepted)
                self.assertEqual(result.state.boxes, (expected,))

    def test_connect_changed_loop_door_resumes_box_slide(self):
        ra = room('A', [door('east', 'East', 'Reconfigurable'), door('west', 'West', 'Reconfigurable')],
                  iceFloors=[dict(id='loop', center=[0, 0, 0], size=[8, 0, 2])])
        rb = room('B', [door('b', 'West', 'Reconfigurable', discovered=True)], x=20,
                  iceFloors=[dict(id='delivery', center=[-2, 0, 0], size=[4, 0, 2])])
        raw = layout([ra, rb], [('east', 'west')], objectTraversal=True,
                     objects=[dict(id='box', roomId='A', size=1, position=[-2, 0, 0])])
        side = dict(model='ch2', boxSpots={'box': dict(start='start', spots={
            'start': spot('A', [-2, .5, 0]), 'push': spot('A', [-1, .5, 0]),
            'held': spot('A', [3.5, .5, 0]), 'delivery': spot('B', [.5, .5, 0]),
        }, pushes=[{'from': 'start', 'to': 'push'}])})
        lvl = Level(raw, side)
        pushed = lvl.replay(lvl.initial(), ('box', 'box', 'start', 'push'))
        self.assertTrue(pushed.accepted)
        self.assertEqual(lvl.box_geometry(pushed.state.boxes), [])
        self.assertIn('iceLoop', pushed.events[-1])
        self.assertEqual(lvl.replay(pushed.state, ('connect', 'east', 'b')).state.boxes, ('delivery',))
        self.assertEqual(lvl.replay(pushed.state, ('connect', 'west', 'b')).state.boxes, ('held',))




    def test_stop_equals_ice_edge_plus_box_length(self):
        # Ice spans x in [-1, 2], z in [-0.6, 0.6]; box size 1.0 pushed from (-2, 0.5, 0) to (-0.5, 0.5, 0)
        # has trailing edge reach x=2 when centre is x = 2 + 0.5 = 2.5 (1 m past leading edge at x=2).
        r = room('A', [door('a', 'East')], x=0)
        r['size'] = [10, 4, 6]
        r['iceFloors'] = [{'id': 'Ice_1', 'face': 'Floor', 'center': [0.5, 0, 0], 'size': [3.0, 0, 1.2]}]
        raw = layout([r, room('G', [door('g', 'West')], x=20)],
                     objects=[dict(id='box', roomId='A', position=[-2.0, 0, 0], size=1.0)])
        side = {
            'model': 'ch2',
            'boxSpots': {
                'box': {
                    'start': 'start',
                    'spots': {
                        'start': spot('A', [-2.0, 0.5, 0.0]),
                        'push': spot('A', [-0.5, 0.5, 0.0]),
                        'stop': spot('A', [2.5, 0.5, 0.0]),
                    },
                    'pushes': [{'from': 'start', 'to': 'push'}],
                }
            },
        }
        lvl = Level(raw, side)
        res = lvl.replay(lvl.initial(), ('box', 'box', 'start', 'push'))
        self.assertTrue(res.accepted)
        self.assertEqual(('stop',), res.state.boxes)
        slide_ev = [e for e in res.events if 'slide' in e]
        self.assertEqual(1, len(slide_ev))
        np.testing.assert_allclose(slide_ev[0]['slide']['from'], [-0.5, 0.5, 0.0])
        np.testing.assert_allclose(slide_ev[0]['slide']['to'], [2.5, 0.5, 0.0])
        self.assertEqual([], slide_ev[0]['slide']['doors'])

    def test_open_door_continues_on_far_side_ice(self):
        # A East door (offset 0) with ice touching East wall -> B West door (offset 0) with ice from West wall to x=0
        # -> box stops at x = 0 + 0.5 = 0.5 in Room B (passing over a 0.05 m tray rim along the way).
        ra = room('A', [door('a', 'East')], x=0)
        ra['size'] = [8, 4, 6]
        ra['iceFloors'] = [{'id': 'Ice_A', 'face': 'Floor', 'center': [2.0, 0, 0], 'size': [4.0, 0, 1.2]}]
        rb = room('B', [door('b', 'West')], x=20)
        rb['size'] = [8, 4, 6]
        rb['iceFloors'] = [{'id': 'Ice_B', 'face': 'Floor', 'center': [-2.0, 0, 0], 'size': [4.0, 0, 1.2]}]
        rb['fixtures'] = [dict(id='tray', type='Tray', face='Floor', center=[0.5, 0, 0], inner=1.6, rim=0.1, depth=0.05)]
        raw = layout([ra, rb], [('a', 'b')], objectTraversal=True,
                     objects=[dict(id='box', roomId='A', position=[-1.0, 0, 0], size=1.0)])
        side = {
            'model': 'ch2',
            'boxSpots': {
                'box': {
                    'start': 'start',
                    'spots': {
                        'start': spot('A', [-1.0, 0.5, 0.0]),
                        'push': spot('A', [0.5, 0.5, 0.0]),
                        'b_stop': spot('B', [0.5, 0.5, 0.0]),
                    },
                    'pushes': [{'from': 'start', 'to': 'push'}],
                }
            },
        }
        lvl = Level(raw, side)
        res = lvl.replay(lvl.initial(), ('box', 'box', 'start', 'push'))
        self.assertTrue(res.accepted)
        self.assertEqual(('b_stop',), res.state.boxes)
        slide_ev = [e for e in res.events if 'slide' in e]
        self.assertEqual(1, len(slide_ev))
        self.assertEqual([['a', 'b']], slide_ev[0]['slide']['doors'])

    def test_closed_door_stops_at_membrane(self):
        ra = room('A', [door('a', 'East')], x=0)
        ra['size'] = [8, 4, 6]
        ra['iceFloors'] = [{'id': 'Ice_A', 'face': 'Floor', 'center': [2.0, 0, 0], 'size': [4.0, 0, 1.2]}]
        raw = layout([ra, room('B', [door('b', 'West')], x=20)], [], objectTraversal=True,
                     objects=[dict(id='box', roomId='A', position=[-1.0, 0, 0], size=1.0)])
        # The room clamp (ObjectTraversal.Clamp), not the membrane in the wall, stops it: 4.0 - 0.5 = 3.5.
        side = {
            'model': 'ch2',
            'boxSpots': {
                'box': {
                    'start': 'start',
                    'spots': {
                        'start': spot('A', [-1.0, 0.5, 0.0]),
                        'push': spot('A', [0.5, 0.5, 0.0]),
                        'membrane': spot('A', [3.5, 0.5, 0.0]),
                    },
                    'pushes': [{'from': 'start', 'to': 'push'}],
                }
            },
        }
        lvl = Level(raw, side)
        res = lvl.replay(lvl.initial(), ('box', 'box', 'start', 'push'))
        self.assertTrue(res.accepted)
        self.assertEqual(('membrane',), res.state.boxes)
        slide_ev = [e for e in res.events if 'slide' in e]
        self.assertEqual([], slide_ev[0]['slide']['doors'])
        np.testing.assert_allclose(slide_ev[0]['slide']['to'], [3.5, 0.5, 0.0])

    def test_exit_blocked_stops_in_front_of_door(self):
        ra = room('A', [door('a', 'East')], x=0)
        ra['size'] = [8, 4, 6]
        ra['iceFloors'] = [{'id': 'Ice_A', 'face': 'Floor', 'center': [2.0, 0, 0], 'size': [4.0, 0, 1.2]}]
        rb = room('B', [door('b', 'West')], x=20)
        rb['size'] = [8, 4, 6]
        rb['fixtures'] = [dict(id='plug', type='Block', center=[-3.5, 0.5, 0], size=[1, 1, 1])]
        raw = layout([ra, rb], [('a', 'b')], objectTraversal=True,
                     objects=[dict(id='box', roomId='A', position=[-1.0, 0, 0], size=1.0)])
        side = {
            'model': 'ch2',
            'boxSpots': {
                'box': {
                    'start': 'start',
                    'spots': {
                        'start': spot('A', [-1.0, 0.5, 0.0]),
                        'push': spot('A', [0.5, 0.5, 0.0]),
                        'front': spot('A', [4.125, 0.5, 0.0]),
                    },
                    'pushes': [{'from': 'start', 'to': 'push'}],
                }
            },
        }
        lvl = Level(raw, side)
        res = lvl.replay(lvl.initial(), ('box', 'box', 'start', 'push'))
        self.assertTrue(res.accepted)
        self.assertEqual(('front',), res.state.boxes)
        self.assertTrue(any(e.get('reason') == 'ExitBlocked' for e in res.events))

    def test_slide_into_open_hatch_falls_and_stops(self):
        ra = room('A', [door('a', 'Floor', up='North', offset=2.0, offsetZ=0.0, frameThickness=0.0)], x=0)
        ra['size'] = [10, 4, 6]
        # Ice touches hatch edge (x = 2.0 - 1.1 = 0.90): x in [-2.90, 0.90].
        ra['iceFloors'] = [{'id': 'Ice_A', 'face': 'Floor', 'center': [-1.0, 0, 0], 'size': [3.8, 0, 1.2]}]
        rb = room('B', [door('b', 'Ceiling', up='North')], x=0)
        rb['position'] = [0, -5.0, 0]
        rb['size'] = [10, 4, 6]
        raw = layout([ra, rb], [('a', 'b')], objectTraversal=True,
                     objects=[dict(id='box', roomId='A', position=[-3.0, 0, 0], size=1.0)])
        side = {
            'model': 'ch2',
            'boxSpots': {
                'box': {
                    'start': 'start',
                    'spots': {
                        'start': spot('A', [-3.0, 0.5, 0.0]),
                        'push': spot('A', [-2.0, 0.5, 0.0]),
                        # At x = 0.90 + 0.5 = 1.40 (-0.60 from hatch 'a' offset 2.0), box leaves ice/slab and falls
                        # through hatch 'a' -> lands on B floor at (-0.60, 0.5, 0.0) preserving lateral offset.
                        'b_land': spot('B', [-0.6, 0.5, 0.0]),
                    },
                    'pushes': [{'from': 'start', 'to': 'push'}],
                }
            },
        }
        lvl = Level(raw, side)
        res = lvl.replay(lvl.initial(), ('box', 'box', 'start', 'push'))
        self.assertTrue(res.accepted)
        self.assertEqual(('b_land',), res.state.boxes)

    def test_level_without_ice_floors_unchanged(self):
        lvl = Level(str(DATA / 'Level_C2_A1_BoxOnly.json'))
        self.assertIsNone(lvl.ch2.slide)
        res = analyze(lvl)
        self.assertTrue(res['solvable'])
        self.assertEqual(5, res['shortest_length'])
        self.assertEqual(3, res['shortest_solution_count'])
        self.assertEqual(2, res['dead_state_count'])


class SandboxSnowInnIceTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.level = Level(str(DATA / 'Sandbox_SnowInn_Ice_01.json'))
        cls.result = analyze(cls.level)

    def test_sandbox_solves_and_has_zero_dead_states(self):
        self.assertTrue(self.result['solvable'])
        self.assertEqual(3, self.result['shortest_length'])
        self.assertEqual(1, self.result['shortest_solution_count'])
        self.assertEqual(
            [['connect A_01 B_01', 'box Box_A start->A_on_ice', 'traverse A_02->E_01']],
            self.result['solutions'],
        )
        self.assertEqual(0, self.result['dead_state_count'])

    def test_every_declared_push_has_standing_room_for_the_player(self):
        l, state = self.level, self.level.initial()
        for bid, rows in l.ch2.pushes.items():
            half = l.objects[bid].get('size', 1) / 2
            for row in rows:
                rid = l.spots[bid][row['from']]['room']
                room, c = l.rooms[rid], l.ch2.position(bid, row['from'])
                d = (l.ch2.position(bid, row['to']) - c if 'to' in row else l.frame(state, row['via'])['normal'])
                d = d / np.linalg.norm(d)
                body = np.array([.35, .85, .35])
                stand = c - d * (half + .36)
                stand[1] = room.pos[1] + .9  # feet 5 cm up: clear of the floor itself
                with self.subTest(box=bid, row=row):
                    local = np.abs(stand - room.pos - room.pivot)[[0, 2]]
                    self.assertTrue(np.all(local + .35 <= (room.size / 2)[[0, 2]] + 1e-6), f'no room behind the box: {stand}')
                    for _, name, lo, hi, _ in l.ch2.shell(state, rid):
                        self.assertFalse(np.all(stand - body < hi - 1e-6) and np.all(stand + body > lo + 1e-6), name)

    def test_closed_a01_stops_at_the_room_clamp_then_goes_on_when_connected(self):
        l = self.level
        s = l.replay(l.initial(), ('box', 'Box_A', 'start', 'A_on_ice')).state
        self.assertEqual('A_east_stop', s.boxes[0])
        s = l.replay(s, ('connect', 'Socket_A_01', 'Socket_B_01')).state
        r = l.replay(s, ('box-via', 'Box_A', 'Socket_A_01', 'Socket_B_01'))
        self.assertTrue(r.accepted, r.reason)
        self.assertEqual('B_plate', r.state.boxes[0], 'a push through a door onto ice slides on')

    def test_wrong_route_c_slides_along_the_slot_and_back_out(self):
        l = self.level
        s = l.replay(l.initial(), ('connect', 'Socket_A_01', 'Socket_C_01')).state
        s = l.replay(s, ('box', 'Box_A', 'start', 'A_on_ice')).state
        self.assertEqual('C_slot_stop', s.boxes[0], 'slid in along the slot to the end of C\'s ice')
        s = l.replay(s, ('traverse', 'Socket_A_03', 'Socket_C_02')).state
        r = l.replay(s, ('box', 'Box_A', 'C_slot_stop', 'C_push_west'))
        self.assertTrue(r.accepted, r.reason)
        self.assertEqual('C_pocket', r.state.boxes[0], 'slides back to the end of the ice, in front of C_01')
        r = l.replay(r.state, ('box-via', 'Box_A', 'Socket_C_01', 'Socket_A_01'))
        self.assertTrue(r.accepted, r.reason)
        self.assertEqual('A_west_stop', r.state.boxes[0], 'pushed out through C_01, it slides on along A\'s strip')

    def test_c_closed_door_holds_the_box_in_the_pocket_then_it_goes_out(self):
        l = self.level
        s = l.replay(l.initial(), ('connect', 'Socket_A_01', 'Socket_C_01')).state
        s = l.replay(s, ('box', 'Box_A', 'start', 'A_on_ice')).state
        s = l.replay(s, ('connect', 'Socket_A_01', 'Socket_B_01')).state
        s = l.replay(s, ('traverse', 'Socket_A_03', 'Socket_C_02')).state
        r = l.replay(s, ('box', 'Box_A', 'C_slot_stop', 'C_push_west'))
        self.assertTrue(r.accepted, r.reason)
        self.assertEqual('C_pocket', r.state.boxes[0], 'C_01 sealed: the room clamp holds it')
        s = l.replay(r.state, ('connect', 'Socket_C_01', 'Socket_A_01')).state
        r = l.replay(s, ('box-via', 'Box_A', 'Socket_C_01', 'Socket_A_01'))
        self.assertTrue(r.accepted, r.reason)
        self.assertEqual('A_west_stop', r.state.boxes[0])

    def test_room_c_every_push_recoverable(self):
        import ch6_room_pushes
        with open(DATA / 'Sandbox_SnowInn_Ice_01.json') as f:
            level = json.load(f)
        r = ch6_room_pushes.check(level, 'Room_C', 'Socket_C_01')
        self.assertGreater(r['reachable'], 100)
        self.assertEqual([], r['dead'])

    def test_room_pushes_finds_the_corner_in_a_plain_room(self):
        import ch6_room_pushes
        level = {'rooms': [{'roomId': 'Room_P', 'size': {'x': 4, 'y': 4, 'z': 4},
                            'doors': [{'socketId': 'P_W', 'wall': 'West', 'offset': 0}]}]}
        r = ch6_room_pushes.check(level, 'Room_P', 'P_W')
        self.assertTrue(any(abs(c[0]) > 1.45 and abs(c[1]) > 1.45 for c, _ in r['dead']), 'a box in a corner is dead')

    def test_rotatable_room_ice_only_active_when_facing_up(self):
        l = self.level
        s = l.replay(l.initial(), ('traverse', 'Socket_A_05', 'Socket_D_01')).state
        s = l.replay(s, ('traverse', 'Socket_D_02', 'Socket_R_01')).state
        # In pose 0, IceF_R_1 is on Floor: pushing Box_R north slides it to R_north_stop (1.5, 0.5, 2.5).
        r = l.replay(s, ('box', 'Box_R', 'start', 'R_push_north'))
        self.assertTrue(r.accepted)
        self.assertEqual('R_north_stop', r.state.boxes[1])
        # Rotate X+: IceF_R_1 rotates off the floor, so it is no longer underfoot.
        s = l.replay(s, ('rotate', 'Room_R', 'X+')).state
        self.assertFalse(l.ch2.slide.is_on_ice(s, 'Room_R', l.ch2.position('Box_R', 'start'), 0.5))


if __name__ == '__main__':
    unittest.main()
