"""Chapter 7 solver (ch7_model.py via solve.py): the three opera sandboxes (carry, slice, acts), --forbid proofs, the
CueRules port and the follow-spot beams (cross-checked against SandboxOperaSlicePlayTests.SpotAims_EachLandsOnItsMark)."""
import json
import os
import sys
import unittest

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
SOLVER = os.path.dirname(HERE)
ROOT = os.path.dirname(os.path.dirname(SOLVER))
sys.path.insert(0, SOLVER)

from solve import Level, analyze, parse_forbid, main  # noqa: E402

LEVELS = os.path.join(ROOT, 'Assets', '_Project', 'Data', 'Levels')


def load(name):
    with open(os.path.join(LEVELS, name + '.json')) as f:
        return json.load(f)


def step(level, state, move):
    """The state after `move` (a tuple), which must be offered."""
    for mv, ns in level.moves(state):
        if mv == move:
            return ns
    raise AssertionError(f'{move} not offered; offered: {[mv for mv, _ in level.moves(state)]}')


def put(level, state, item, slot):
    m = level.ch7
    items = list(state.items)
    items[m.item_ids.index(item)] = slot
    return state._replace(items=tuple(items))


class CarrySandboxTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.level = Level(load('Sandbox_Opera_Carry_01'))

    def test_main_solution_tag_into_locker_03(self):
        r = analyze(self.level)
        self.assertTrue(r['solvable'])
        self.assertEqual(3, r['shortest_length'])
        self.assertEqual([['take Tag_03 from Counter_A', 'place Tag_03 in Locker_03', 'traverse A_02->B_01']], r['solutions'])

    def test_slot_power_gates_the_east_door(self):
        L = self.level
        s = L.initial()
        self.assertNotIn('Socket_A_02', L.powered(s))
        self.assertIn('Socket_A_02', L.powered(put(L, s, 'Tag_03', 'Locker_03')))
        self.assertNotIn('Socket_A_02', L.powered(put(L, s, 'Tag_03', 'hand')))

    def test_forbid_items_unsolvable_ticket_is_a_decoy(self):
        for spec in ('item', 'item:Tag_03', 'item:Locker_03'):
            self.assertFalse(analyze(self.level, max_solutions=0, forbid=spec)['solvable'], spec)
        self.assertTrue(analyze(self.level, max_solutions=0, forbid='item:Ticket_1')['solvable'])

    def test_code_and_kind_rules(self):
        L = self.level
        s = step(L, L.initial(), ('item-take', 'Tag_03', 'Counter_A'))
        places = sorted(mv[2] for mv, _ in L.moves(s) if mv[0] == 'item-place')
        self.assertEqual(['Counter_A', 'Locker_03'], places)   # not Locker_01 (code 01), not Gate_A (ticket)
        # one hand: holding the tag, nothing else can be taken
        self.assertFalse([mv for mv, _ in L.moves(s) if mv[0] == 'item-take'])

    def test_lock_keeps_the_ticket(self):
        L = self.level
        s = put(L, L.initial(), 'Ticket_1', 'Gate_A')
        self.assertFalse([mv for mv, _ in L.moves(s) if mv[0] == 'item-take' and mv[1] == 'Ticket_1'])
        self.assertTrue([mv for mv, _ in L.moves(s) if mv == ('item-take', 'Tag_03', 'Counter_A')])

    def test_swap_on_an_occupied_slot(self):
        L = self.level
        s = put(L, put(L, L.initial(), 'Ticket_1', 'Counter_A'), 'Tag_03', 'hand')
        swaps = [mv for mv, _ in L.moves(s) if mv[0] == 'item-swap']
        self.assertEqual([('item-swap', 'Tag_03', 'Counter_A', 'Ticket_1')], swaps)
        nxt = step(L, s, swaps[0])
        self.assertEqual(('Counter_A', 'hand'), nxt.items)   # (Tag_03, Ticket_1)

    def test_rotation_carries_the_shelf_out_of_reach(self):
        L, m = self.level, self.level.ch7
        s = L.initial()
        i = L.room_index['Room_R']
        shelf = m.slots['Shelf_R']
        self.assertTrue(m.reachable(s, 'Room_R', shelf.box))
        from pose24 import turn
        half = s._replace(poses=tuple(turn(turn(p, 'X', 1), 'X', 1) if k == i else p for k, p in enumerate(s.poses)))
        self.assertFalse(m.reachable(half, 'Room_R', shelf.box))   # turned 180: the shelf is on the ceiling


class SliceSandboxTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.level = Level(load('Sandbox_Opera_Slice_01'))
        cls.main = analyze(cls.level, max_solutions=1)

    def test_main_solution_17_steps(self):
        r = self.main
        self.assertTrue(r['solvable'])
        self.assertEqual(17, r['shortest_length'])
        sol = r['solutions'][0]
        for needed in ('place Gel_Moon in GelPort_13', 'aim Spot_13 -> moon', 'place Page_Moon in CueSlot_1',
                       'place Page_Door in CueSlot_2', 'GO Go_Desk [moon,door]', 'connect L13_R STAGE_R'):
            self.assertIn(needed, sol)
        self.assertEqual('traverse STAGE_Paint->FOY_Main', sol[-1])
        self.assertLess(sol.index('place Gel_Moon in GelPort_13'), sol.index('aim Spot_13 -> moon'))

    def test_forbid_proofs(self):
        for spec in ('item:Gel_Moon', 'item:Page_Moon', 'item:Page_Door', 'cue:moon', 'cue:door', 'spot:Spot_13:moon',
                     'item:GelPort_13', 'go'):
            self.assertFalse(analyze(self.level, max_solutions=0, forbid=spec)['solvable'], spec)
        # the spot only cycles rest -> badge -> floor -> moon, so the badge and floor aims are passed on the way
        self.assertFalse(analyze(self.level, max_solutions=0, forbid='spot:Spot_13:badge')['solvable'])
        # the amber gel is not needed; turning back to rest never is
        for spec in ('item:Gel_Amber', 'spot:Spot_13:rest'):
            self.assertTrue(analyze(self.level, max_solutions=0, forbid=spec)['solvable'], spec)

    def test_amber_gel_does_not_light_the_moon(self):
        L, m = self.level, self.level.ch7
        s = L.initial()
        moon = m.spots['Spot_13'].aim_ids.index('moon')
        badge = m.spots['Spot_13'].aim_ids.index('badge')
        amber = put(L, put(L, s, 'Gel_Amber', 'GelPort_13'), 'Gel_Moon', 'GelRack_2')
        self.assertNotIn('Sensor_Moon', L.active_sources(amber._replace(aims=(moon,))))
        self.assertNotIn('Socket_STAGE_Paint', L.powered(amber._replace(aims=(moon,))))
        self.assertIn('Sensor_Badge', L.active_sources(amber._replace(aims=(badge,))))   # amber badge takes amber
        blue = put(L, s, 'Gel_Moon', 'GelPort_13')
        self.assertIn('Socket_STAGE_Paint', L.powered(blue._replace(aims=(moon,))))
        self.assertNotIn('Sensor_Badge', L.active_sources(blue._replace(aims=(badge,))))
        self.assertNotIn('Socket_STAGE_Paint', L.powered(s._replace(aims=(moon,))))   # white light: dark moon

    def test_spot_aims_land_on_their_marks(self):
        """SandboxOperaSlicePlayTests.SpotAims_EachLandsOnItsMark / SandboxOperaSliceAutoplay points and tolerances."""
        L, m = self.level, self.level.ch7
        s = L.initial()
        expected = {'rest': (None, (8.1, 5.9, 3.5), False, .5), 'badge': ('Sensor_Badge', (0, 6.5, -5), True, .45),
                    'floor': (None, (0, 0, 0), True, .3), 'moon': ('Sensor_Moon', (3.5, 6.5, 5), True, .45)}
        for aim, (sensor, end, on_stage, tol) in expected.items():
            st = s._replace(aims=(m.spots['Spot_13'].aim_ids.index(aim),))
            lit, _colour, point, segments = m.spot_lit_raw(st)['Spot_13']
            self.assertEqual(sensor, lit, aim)
            self.assertLess(float(np.linalg.norm(point - np.array(end))), tol, f'{aim}: ends at {point}')
            self.assertEqual(1, segments, aim)
            self.assertEqual(on_stage, point[0] < 7, aim)

    def test_cue_resolve_order_and_requires(self):
        L, m = self.level, self.level.ch7
        lit = put(L, L.initial(), 'Gel_Moon', 'GelPort_13')._replace(aims=(m.spots['Spot_13'].aim_ids.index('moon'),))
        # the door page alone: its painted door is not revealed (batch 1 `revealed` requirement)
        door_only = put(L, lit, 'Page_Door', 'CueSlot_1')
        self.assertEqual(('Blocked', 'Empty'), m.resolve(door_only)[1])
        self.assertIsNone(m.go(door_only))
        # door before moon: the reveal comes from a later slot, so the door page is still blocked
        wrong_order = put(L, door_only, 'Page_Moon', 'CueSlot_2')
        self.assertEqual(('Blocked', 'Active'), m.resolve(wrong_order)[1])
        right = put(L, put(L, lit, 'Page_Moon', 'CueSlot_1'), 'Page_Door', 'CueSlot_2')
        self.assertEqual(('Active', 'Active'), m.resolve(right)[1])
        after = m.go(right)
        self.assertIn(('Socket_FOY_Main', 'Socket_STAGE_Paint'), after.links)
        self.assertEqual(frozenset(), after.concealed)
        self.assertIn('Socket_STAGE_Paint', after.discovered)   # RoomGraph.Reveal discovers
        self.assertEqual((0, 0), after.stops)                   # both flies down
        self.assertIsNone(m.go(after))                          # NoChange
        # pull both pages and GO: the defaults come back (concealed, unlinked, flies up)
        empty = put(L, put(L, after, 'Page_Moon', 'Seat_13'), 'Page_Door', 'PageClip')
        back = m.go(empty)
        self.assertEqual(frozenset({'Socket_STAGE_Paint'}), back.concealed)
        self.assertNotIn(('Socket_FOY_Main', 'Socket_STAGE_Paint'), back.links)
        self.assertNotIn('Socket_STAGE_Paint', back.discovered)
        self.assertEqual((1, 1), back.stops)
        self.assertIsNone(m.go(empty._replace(**{f: getattr(lit, f) for f in ('links', 'concealed', 'stops')})))  # Empty

    def test_moon_without_the_lit_sensor_still_runs_but_door_is_refused(self):
        L, m = self.level, self.level.ch7
        s = put(L, put(L, L.initial(), 'Page_Moon', 'CueSlot_1'), 'Page_Door', 'CueSlot_2')
        self.assertEqual(('Active', 'Blocked'), m.resolve(s)[1])   # powered: the painted door has no power yet
        self.assertIsNone(m.go(s))                                 # GO is atomic: the moon page does not run alone

    def test_hands_full_blocks_spot_and_go(self):
        L = self.level
        s = step(L, step(L, step(L, L.initial(), ('traverse', 'Socket_LC_N', 'Socket_LX_S')),
                         ('traverse', 'Socket_LX_13', 'Socket_L13_S')), ('item-take', 'Gel_Moon', 'GelRack_1'))
        self.assertFalse([mv for mv, _ in L.moves(s) if mv[0] in ('spot-aim', 'cue-go')])

    def test_forbid_spec_errors(self):
        for spec in ('item:Nope', 'cue:nope', 'spot:Spot_13:sky', 'spot:Nope', 'go:x'):
            with self.assertRaises(ValueError, msg=spec):
                parse_forbid(spec, self.level)


class ActsSandboxTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.raw = load('Sandbox_Opera_Acts_01')

    def test_solvable_and_act_two_starts_on_arrival(self):
        L = Level(self.raw)
        r = analyze(L)
        self.assertTrue(r['solvable'])
        self.assertEqual([['traverse A_X->B_01']], r['solutions'])
        s0 = L.initial()
        self.assertEqual((('Shelf_1',), (0,), (0,), frozenset({'B_Paint'}), 0),
                         (s0.items, s0.aims, s0.stops, s0.concealed, s0.act))
        s1 = step(L, s0, ('traverse', 'A_X', 'B_01'))
        self.assertEqual((('Shelf_2',), (1,), (1,), frozenset(), 1), (s1.items, s1.aims, s1.stops, s1.concealed, s1.act))

    def test_act_start_table(self):
        L = Level(self.raw)
        L.ch7.set_start_act('two')
        s = L.initial()
        self.assertEqual('Room_B', s.room)
        self.assertEqual((('Shelf_2',), (1,), (1,), frozenset(), 1), (s.items, s.aims, s.stops, s.concealed, s.act))
        # the act's default stage: GO with an empty book changes nothing (Lift_B already at 1, B_Paint revealed)
        self.assertEqual(({'Lift_B': 1}, {'A_X': True, 'B_01': True, 'B_Paint': True}, {'B_Paint': False},
                          {'B_Paint': None}), L.ch7.defaults(1))
        with self.assertRaises(ValueError):
            L.ch7.set_start_act('three')

    def test_cli_act_and_forbid(self):
        path = os.path.join(LEVELS, 'Sandbox_Opera_Acts_01.json')
        import contextlib
        import io
        with contextlib.redirect_stdout(io.StringIO()):
            self.assertEqual(0, main([path, '--act', 'two']))
            self.assertEqual(3, main([os.path.join(LEVELS, 'Sandbox_Opera_Carry_01.json'), '--forbid', 'item:Tag_03']))


class SidesSandboxTests(unittest.TestCase):
    """C7_SideQuests_Plan Q0 on Sandbox_Opera_Sides_01: a kept side item (Tag_13, spare Clip_S) and --forbid side."""
    @classmethod
    def setUpClass(cls):
        cls.raw = load('Sandbox_Opera_Sides_01')

    def tag(self, L, s):
        return s.items[L.ch7.item_ids.index('Tag_13')]

    def test_kept_item_stays_in_its_slot_across_the_act_start(self):
        L = Level(self.raw)
        s = L.initial()
        self.assertEqual('Shelf_3', self.tag(L, s))
        self.assertEqual('Shelf_3', self.tag(L, step(L, s, ('traverse', 'A_X', 'B_01'))), 'untouched: stays')
        s = step(L, s, ('item-take', 'Tag_13', 'Shelf_3'))
        self.assertEqual('Clip_S', self.tag(L, step(L, s, ('traverse', 'A_X', 'B_01'))), 'in hand: to its spare')
        s = step(L, s, ('item-place', 'Tag_13', 'Locker_S'))
        s1 = step(L, s, ('traverse', 'A_X', 'B_01'))
        self.assertEqual(1, s1.act)
        self.assertEqual('Locker_S', self.tag(L, s1), 'placed: stays')
        self.assertEqual('Shelf_2', s1.items[L.ch7.item_ids.index('Gel_Amber')], 'the act table still places the rest')

    def test_kept_item_displaced_by_the_act_table_goes_to_its_spare(self):
        L = Level(self.raw)
        m = L.ch7
        start = ('Shelf_2', 'Shelf_3') if m.item_ids == ('Gel_Amber', 'Tag_13') else None
        self.assertIsNotNone(start, m.item_ids)
        self.assertEqual(('Shelf_2', 'Clip_S'), m.kept_items(('Shelf_1', 'Shelf_2'), start))
        self.assertEqual(('Shelf_2', 'Locker_S'), m.kept_items(('Shelf_1', 'Locker_S'), start))

    def test_forbid_side_keeps_the_main_line_and_blocks_side_moves(self):
        L = Level(self.raw)
        self.assertEqual(frozenset({'Tag_13'}), L.ch7.side_items)
        self.assertEqual(frozenset({'Locker_S'}), L.ch7.side_slots)
        self.assertEqual(frozenset({'show'}), L.ch7.side_cues)
        self.assertTrue(analyze(L, max_solutions=0, forbid='side')['solvable'])
        forbid = parse_forbid('side', L)
        self.assertTrue(forbid(('item-take', 'Tag_13', 'Shelf_3')))
        self.assertTrue(forbid(('item-place', 'Gel_Amber', 'Locker_S')))
        self.assertFalse(forbid(('item-take', 'Gel_Amber', 'Shelf_1')))
        self.assertTrue(forbid(('cue-go', 'Go_A', ('show',))))
        self.assertFalse(forbid(('cue-go', 'Go_A', (None,))))
        self.assertFalse(forbid(('traverse', 'A_X', 'B_01')))
        with self.assertRaises(ValueError):
            parse_forbid('side:x', L)


if __name__ == '__main__':
    unittest.main()
