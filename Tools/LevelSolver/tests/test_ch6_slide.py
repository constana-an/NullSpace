"""Chapter 6 §2.1 / §2.6 box sliding on ice solver tests (ch6_slide.py + Sandbox_SnowInn_Ice_01)."""
import json
from pathlib import Path
import sys
import unittest
import numpy as np

SOLVER = Path(__file__).resolve().parents[1]
ROOT = SOLVER.parents[1]
DATA = ROOT / 'Assets/_Project/Data/Levels'
sys.path.insert(0, str(SOLVER))

from solve import Level, analyze  # noqa: E402
from test_solver import door, layout, room  # noqa: E402


def spot(rid, center, **extra):
    return dict(room=rid, center=center, **extra)


class Ch6SlideUnitTests(unittest.TestCase):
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
        # East wall is at x=4.0, wallThickness=0.25 -> membrane x in [4.10, 4.15] -> box centre stops at 4.10 - 0.5 = 3.60.
        side = {
            'model': 'ch2',
            'boxSpots': {
                'box': {
                    'start': 'start',
                    'spots': {
                        'start': spot('A', [-1.0, 0.5, 0.0]),
                        'push': spot('A', [0.5, 0.5, 0.0]),
                        'membrane': spot('A', [3.6, 0.5, 0.0]),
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
        np.testing.assert_allclose(slide_ev[0]['slide']['to'], [3.6, 0.5, 0.0])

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
                        'front': spot('A', [3.6, 0.5, 0.0]),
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

    def test_closed_a01_stops_at_membrane(self):
        s0 = self.level.initial()
        res = self.level.replay(s0, ('box', 'Box_A', 'start', 'A_on_ice'))
        self.assertTrue(res.accepted)
        self.assertEqual('A_east_membrane', res.state.boxes[0])
        np.testing.assert_allclose(self.level.ch2.position('Box_A', 'A_east_membrane'), [5.6, 0.5, 2.5])

    def test_wrong_route_c01_stops_at_c_arrival_and_recovers_to_a(self):
        l = self.level
        s = l.initial()
        s = l.replay(s, ('connect', 'Socket_A_01', 'Socket_C_01')).state
        r = l.replay(s, ('box', 'Box_A', 'start', 'A_on_ice'))
        self.assertTrue(r.accepted)
        self.assertEqual('C_arrival', r.state.boxes[0])
        # Come back from C via C_02->A_03, rearm C_01, send back to A_arrival, traverse and push west onto ice.
        s = r.state
        s = l.replay(s, ('traverse', 'Socket_A_03', 'Socket_C_02')).state
        s = l.replay(s, ('box', 'Box_A', 'C_arrival', 'C_clear')).state
        s = l.replay(s, ('box-via', 'Box_A', 'Socket_C_01', 'Socket_A_01')).state
        self.assertEqual('A_arrival', s.boxes[0])
        s = l.replay(s, ('traverse', 'Socket_C_02', 'Socket_A_03')).state
        r_back = l.replay(s, ('box', 'Box_A', 'A_arrival', 'A_push_west'))
        self.assertTrue(r_back.accepted)
        self.assertEqual('A_west_stop', r_back.state.boxes[0])
        # From A_west_stop, still solvable to goal.
        s = r_back.state
        s = l.replay(s, ('connect', 'Socket_A_01', 'Socket_B_01')).state
        s = l.replay(s, ('box', 'Box_A', 'A_west_stop', 'A_on_ice')).state
        self.assertEqual('B_plate', s.boxes[0])
        s = l.replay(s, ('traverse', 'Socket_A_02', 'Socket_E_01')).state
        self.assertTrue(l.is_goal(s))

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
