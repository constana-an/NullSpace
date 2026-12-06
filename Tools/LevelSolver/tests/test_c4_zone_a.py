"""Level_C4_School zone A (5F): pins Documentation/GDD/c4/zones/Zone_A_v0.2.md (v0.3 content: low fold pair on the
south exterior walls, Issue #43). Every search applies the physical-door filter (= solve.py --physical-doors).

The level is built in memory by gen_c4_school.build() (zone modules included), so the test does not depend on the
committed JSON being regenerated. Aim facts come from c4_school/zone_a_proof.py (SocketAim rules on the solver's box
geometry); the room-graph search is solve.py's, with the aim rules applied.
"""
import copy
from pathlib import Path
import sys
import unittest

SOLVER = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(SOLVER))
import solve  # noqa: E402
from c4_school import zone_a_proof as Z  # noqa: E402
from physical_model import LevelModel  # noqa: E402

HIGH = ('fold', 'Socket_502_fH', 'Socket_503_fH')


def path_moves(level, moves):
    """Replay `moves` (move tuples) from the initial state; returns the final state (raises if a move is illegal)."""
    state = level.initial()
    for mv in moves:
        nxt = dict(level.moves(state))
        if mv not in nxt:
            raise AssertionError(f'illegal move {mv} in {state.room}; legal: {sorted(nxt)}')
        state = nxt[mv]
    return state


def tr(a, b):
    return ('traverse', f'Socket_{a}', f'Socket_{b}')


START = [tr('501_n', 'G5_s1'), tr('G5_s2', '502_n')]
# The master's main line: low fold into 503, cut the partition from the 503 side, back to 502 through the hole, give the
# fold to the light, back into 503, cut the floor, follow the light down.
INTENDED = START + [('fold', 'Socket_502_fL', 'Socket_503_fL'), tr('502_fL', '503_fL'), ('cut', 'Socket_503_cW'),
                    tr('503_cW', '502_cE'), HIGH, tr('502_cE', '503_cW'), ('cut', 'Socket_503_cF'),
                    tr('503_cF', '403_cC')]


class ZoneA(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.data = Z.generated_level()
        cls.table = Z.aim_table(cls.data, step=0.2)
        cls.blocked = Z.aim_rules(cls.table)
        cls.level = Z.make_level(cls.blocked, path=cls.data)
        cls.base = Z.run(cls.level, None, 10)

    def setUp(self):
        Z.configure(self.level, blocked=self.blocked, return_route=False, zone_reset=False)

    # ---------------------------------------------------------------- aim
    def test_aim_rules(self):
        self.assertEqual(self.blocked, frozenset({'Socket_503_fH'}))
        for sid in ('Socket_502_fH', 'Socket_502_fL', 'Socket_503_fL', 'Socket_502_cE', 'Socket_503_cW'):
            self.assertTrue(self.table[sid][2], sid)
        verb, room, ok, dist, _, _ = self.table['Socket_503_cF']
        self.assertTrue(ok)
        self.assertLess(dist, 3.0)

    def test_board_hides_the_high_panel_even_through_the_open_partition(self):
        ok, _, _, n = Z.hood_worst_case(self.data, step=0.2)
        self.assertFalse(ok)
        self.assertGreater(n, 3000)

    def test_without_the_board_the_high_panel_is_aimable(self):
        data = copy.deepcopy(self.data)
        r503 = next(r for r in data['rooms'] if r['roomId'] == 'Room_503')
        r503['fixtures'] = [f for f in r503['fixtures'] if not f['id'].startswith('Board_503')]
        self.assertTrue(Z.aim(LevelModel(data), 'Socket_503_fH', 'fold', 0.2)[0])

    def test_nobody_arrives_through_the_high_panel(self):
        # The board overlaps 503_fH's exit box (0.05-0.95 m in front of the wall), so a fold 502_fL - 503_fH cannot
        # drop the player into the slot behind the board.
        lvl = self.level
        st = lvl.initial()
        st = st._replace(room='Room_502', discovered=frozenset(set(st.discovered).union(
            {'Socket_502_fL', 'Socket_502_fH', 'Socket_503_fL', 'Socket_503_fH'})))
        for target, ok in (('Socket_503_fH', False), ('Socket_503_fL', True)):
            s2 = st._replace(folds=lvl.apply_fold(st.folds, 'Socket_502_fL', target))
            self.assertEqual(('traverse', 'Socket_502_fL', target) in dict(lvl.moves(s2)), ok, target)

    def test_gaze_from_the_gallery(self):
        m = LevelModel(self.data)
        g5 = m.by_id['Room_G5']
        self.assertTrue(m.visible(g5, m.doors['Socket_503_fL'], guard=False))    # the low panel: discovered
        self.assertFalse(m.visible(g5, m.doors['Socket_503_fH'], guard=True))    # the high panel: hidden (GUARD)

    def test_board_and_return_board_do_not_block_the_beam(self):
        from beam_model import BeamModel
        model = LevelModel(self.data)
        beams = BeamModel(model, lambda placements: [])
        links = frozenset({solve.pair('Socket_502_fH', 'Socket_503_fH')})
        opened = frozenset(solve.pair(c['a'], c['b']) for c in self.data['cuts'] if c.get('open'))
        cut = opened | {solve.pair('Socket_503_cF', 'Socket_403_cC')}
        poses = tuple(r.pose for r in model.rooms)
        self.assertIn('Socket_403_cC', beams.reached(poses, links | cut, cut, ()))
        self.assertNotIn('Socket_503_cF', beams.reached(poses, opened, opened, ()))

    # ---------------------------------------------------------------- portal clearance (Issue #43) and exit boxes
    def test_low_fold_pair_is_on_the_south_exterior_walls(self):
        rooms = {r['roomId']: r for r in self.data['rooms']}
        for rid, sid in (('Room_502', 'Socket_502_fL'), ('Room_503', 'Socket_503_fL')):
            d = next(d for d in rooms[rid]['doors'] if d['socketId'] == sid)
            self.assertEqual((d['wall'], d.get('offset'), d.get('elevation', 0)), ('South', 2.0, 0))
            south = [w['offset'] for w in rooms[rid]['windows'] if w['wall'] == 'South']
            self.assertEqual(south, [-2.0])                     # the east south window gave way to the panel

    def test_every_departable_teleport_door_of_zone_a_can_be_left(self):
        rows = Z.clearance_rows(self.data)
        self.assertEqual(sorted(r['socket'] for r in rows), ['Socket_502_fL', 'Socket_503_fL', 'Socket_G5_s4'])
        for r in rows:
            if r['socket'] == 'Socket_G5_s4':
                # The doorway into 504 (zone R since the sixth floor) is a fixed pair onto the room right behind the
                # wall: identity mapping, so the 0.2 m is the wall thickness, not a dead end.
                self.assertGreater(r['clearance'], 0, r['socket'])
                continue
            self.assertGreater(r['clearance'], 0.5, r['socket'])   # 0.64 m: nothing behind an exterior wall

    def test_v02_party_wall_panels_could_not_be_left(self):
        # Control: the v0.2 positions (502 West / 503 East) back onto 501 / 504; with the physical filter the first-
        # reaction line breaks at the traversal.
        data = copy.deepcopy(self.data)
        rooms = {r['roomId']: r for r in data['rooms']}
        for rid, sid, wall in (('Room_502', 'Socket_502_fL', 'West'), ('Room_503', 'Socket_503_fL', 'East')):
            d = next(d for d in rooms[rid]['doors'] if d['socketId'] == sid)
            d['wall'] = wall
            d.pop('offset', None)
        rows = {r['socket']: r for r in Z.clearance_rows(data)}
        self.assertLessEqual(rows['Socket_502_fL']['clearance'], 0)
        self.assertLessEqual(rows['Socket_503_fL']['clearance'], 0)

    def test_fold_exit_boxes(self):
        for sid in ('Socket_502_fL', 'Socket_503_fL', 'Socket_502_fH'):
            self.assertEqual(Z.exit_box_free(self.data, sid), (True, []), sid)
        self.assertEqual(Z.exit_box_free(self.data, 'Socket_503_fH'), (False, ['Fixture_Board_503_Front']))

    def test_low_fold_is_walkable_both_ways(self):
        lvl = self.level
        st = path_moves(lvl, START + [('fold', 'Socket_502_fL', 'Socket_503_fL'), tr('502_fL', '503_fL')])
        self.assertEqual(st.room, 'Room_503')
        self.assertIn(tr('503_fL', '502_fL'), dict(lvl.moves(st)))

    # ---------------------------------------------------------------- main solution
    def test_shortest_solution(self):
        r = self.base
        self.assertTrue(r['solvable'])
        self.assertEqual(r['shortest_length'], 9)
        self.assertEqual(r['shortest_solution_count'], 2)
        for sol in r['solutions']:
            self.assertIn('cut 502_cE', sol)
            self.assertIn('fold 502_fH 503_fH', sol)          # the light fold is made from 502
            self.assertNotIn('fold 503_fH 502_fH', sol)

    def test_intended_line_is_a_solution(self):
        state = path_moves(self.level, INTENDED)
        self.assertTrue(self.level.is_goal(state))
        self.assertEqual(len(INTENDED), 10)

    # ---------------------------------------------------------------- necessity
    def test_necessity(self):
        for spec in ('fold', 'cut', 'cut:502_cE', 'cut:503_cF', 'fold:502_fH', 'traverse:502_cE'):
            self.assertFalse(Z.run(self.level, spec, 0)['solvable'], spec)
        # The low fold is optional (the first-reaction route, not a requirement).
        for spec in ('fold:502_fL', 'fold:503_fL'):
            r = Z.run(self.level, spec, 0)
            self.assertTrue(r['solvable'], spec)
            self.assertEqual(r['shortest_length'], 9)

    def test_without_aim_rules_the_board_is_what_makes_the_partition_cut_necessary(self):
        Z.configure(self.level, blocked=frozenset())
        r = Z.run(self.level, 'cut:502_cE', 4)
        self.assertTrue(r['solvable'])
        self.assertEqual(r['shortest_length'], 7)
        self.assertIn('fold 503_fH 502_fH', r['solutions'][0])  # low fold in, light fold from inside 503

    # ---------------------------------------------------------------- dead ends and recovery
    def test_dead_states_are_only_drops_without_the_light(self):
        r = self.base
        self.assertEqual(r['dead_state_count'], 18)   # 36 while 504 was in zone A
        self.assertTrue(all(d['room'] == 'Room_403' for d in r['dead_states']))
        self.assertEqual({row['move'] for row in r['death_frontier']}, {'traverse 503_cF->403_cC'})

    def test_return_route_and_zone_reset_leave_no_dead_state(self):
        Z.configure(self.level, return_route=True)
        r = Z.run(self.level, None, 1)
        self.assertEqual((r['solvable'], r['shortest_length'], r['dead_state_count']), (True, 9, 0))
        Z.configure(self.level, zone_reset=True)
        r = Z.run(self.level, None, 1)
        self.assertEqual((r['dead_state_count'], r['dead_without_zone_reset_count']), (0, 0))

    def test_order_variants(self):
        Z.configure(self.level, return_route=True)
        lvl = self.level
        low = START + [('fold', 'Socket_502_fL', 'Socket_503_fL'), tr('502_fL', '503_fL')]
        # Cut the floor before anything else, drop without the light, walk round, come back in through the ledge.
        dropped = path_moves(lvl, low + [('cut', 'Socket_503_cF'), tr('503_cF', '403_cC'), ('return', 'Room_G5')])
        self.assertEqual(dropped.room, 'Room_G5')
        # Inside 503, give the low panel to the light (503_fL - 502_fH): the way back closes, nobody is stranded.
        inside = path_moves(lvl, low + [('fold', 'Socket_503_fL', 'Socket_502_fH')])
        self.assertEqual(inside.room, 'Room_503')
        for st in (dropped, inside):
            lvl.initial = lambda *_, st=st: st               # solve from that state (analyze binds it as a method)
            try:
                self.assertTrue(Z.run(lvl, None, 0)['solvable'], st.room)
            finally:
                del lvl.initial
        # The high fold cannot be started from inside 503.
        moves = {mv for mv, _ in lvl.moves(path_moves(lvl, low))}
        self.assertNotIn(('fold', 'Socket_503_fH', 'Socket_502_fH'), moves)
        self.assertIn(('fold', 'Socket_503_fL', 'Socket_502_fH'), moves)


if __name__ == '__main__':
    unittest.main()
