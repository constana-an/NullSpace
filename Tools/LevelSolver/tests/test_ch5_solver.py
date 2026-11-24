"""Chapter 5 solver (ch5_model.py via solve.py): the three P2 sandboxes are solvable, every mechanic is necessary
(--forbid), lethal routes show up on the death frontier, zone reset / --zone carry the new state, size lock and
concealment behave like RoomGraph."""
import copy
import json
import os
import sys
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
SOLVER = os.path.dirname(HERE)
ROOT = os.path.dirname(os.path.dirname(SOLVER))
sys.path.insert(0, SOLVER)

import solve  # noqa: E402
from solve import Level, analyze, parse_forbid  # noqa: E402

LEVELS = os.path.join(ROOT, 'Assets', '_Project', 'Data', 'Levels')


def load(name):
    with open(os.path.join(LEVELS, name + '.json')) as f:
        return json.load(f)


def v(x, y, z):
    return dict(x=x, y=y, z=z)


def trap_level():
    """Room_A: a near and a far platform (2.5 m) over a pit; the exit door is on the near side; a *timed* bridge figure
    lets the player run to the far platform, from where nothing leads back (the pit returns them to the far platform)."""
    return {
        'levelId': 'Ch5_Trap', 'playerSpawn': {'position': v(0, 2.5, -7)},
        'abilities': {'rotate': False, 'connect': False},
        'rooms': [
            {'roomId': 'Room_A', 'position': v(0, 0, 0), 'size': v(6, 6, 20), 'ceiling': True,
             'doors': [{'socketId': 'A_01', 'wall': 'South', 'offset': 0, 'elevation': 2.5}],
             'fixtures': [{'id': 'NEAR', 'type': 'Block', 'center': v(0, 1.25, -6), 'size': v(6, 2.5, 8)},
                          {'id': 'FAR', 'type': 'Block', 'center': v(0, 1.25, 7), 'size': v(6, 2.5, 6)}]},
            {'roomId': 'Room_G', 'position': v(0, 0, -20), 'size': v(6, 4, 6), 'ceiling': True,
             'doors': [{'socketId': 'G_01', 'wall': 'North', 'offset': 0}]},
        ],
        'connections': [{'a': 'A_01', 'b': 'G_01'}],
        'pits': [{'id': 'Pit_A', 'roomId': 'Room_A', 'center': v(0, 1, 1), 'size': v(6, 2, 6), 'returnTo': v(0, 2.5, -4)}],
        'figures': [{'id': 'F_T', 'shape': 'Bridge', 'timed': True, 'eye': v(0, 4.15, -3), 'lookAt': v(0, 2.5, 1),
                     'from': v(0, 2.5, -2), 'to': v(0, 2.5, 4), 'width': 1.6, 'pit': 'Pit_A'}],
        'goal': {'roomId': 'Room_G', 'center': v(0, 0, 0), 'size': v(2, 2, 2)},
    }


def zoned_scale_level():
    level = load('Sandbox_Scale_02')
    level['zones'] = [{'id': 'Z', 'rooms': [r['roomId'] for r in level['rooms']],
                       'checkpoints': [{'id': 'cp_Z', 'roomId': 'Room_A', 'center': v(0, 0, 0), 'size': v(2, 2, 2),
                                        'spawn': v(0, 0, -1)}]}]
    return level


class SandboxTests(unittest.TestCase):
    def solve(self, name, forbid=None):
        return analyze(Level(load(name)), forbid=forbid)

    def assert_unsolvable(self, name, *specs):
        level = Level(load(name))
        for spec in specs:
            self.assertFalse(analyze(level, forbid=spec)['solvable'], spec)

    def test_shadow_01(self):
        r = self.solve('Sandbox_Shadow_01')
        self.assertTrue(r['solvable'])
        # Support model (user 2026-11-24, thin strips walkable): at step 2 a sliver of P1's shadow already reaches the
        # island, so the third turn can also be made there; both orders are 5 moves.
        self.assertEqual(sorted(r['solutions']), [
            ['mirror M_1 0->1 @Crank_Near', 'mirror M_1 1->2 @Crank_Near', 'mirror M_1 2->3 @Crank_Island',
             'mirror M_1 3->0 @Crank_Island', 'traverse H_01->E_01'],
            ['mirror M_1 0->1 @Crank_Near', 'mirror M_1 1->2 @Crank_Near', 'mirror M_1 2->3 @Crank_Near',
             'mirror M_1 3->0 @Crank_Island', 'traverse H_01->E_01']])
        self.assertEqual(r['dead_state_count'], 0)
        self.assert_unsolvable('Sandbox_Shadow_01', 'mirror', 'mirror:M_1')
        self.assertTrue(self.solve('Sandbox_Shadow_01', 'box')['solvable'], 'the box is only a caster here')

    def test_anamorph_02(self):
        r = self.solve('Sandbox_Anamorph_02')
        self.assertTrue(r['solvable'])
        self.assertEqual(r['solutions'], [['reveal F_DOOR', 'traverse H_02->D_01', 'traverse D_02->G_01', 'reveal F_BRIDGE',
                                           'reveal-cross F_TIMED ->FAR', 'traverse G_02->R_01', 'rotate ROT X+ @Wall_North',
                                           'reveal F_ROT', 'traverse R_02->X_01', 'reveal F_RED', 'connect X_02 E_01',
                                           'traverse X_02->E_01']])
        self.assertEqual(r['dead_state_count'], 0)
        self.assertNotIn('Socket_H_02', r['initial_state']['discovered'], 'a concealed socket is never discovered')
        self.assert_unsolvable('Sandbox_Anamorph_02', 'reveal', 'reveal:F_DOOR', 'reveal:F_BRIDGE', 'reveal:F_TIMED',
                               'reveal:F_ROT', 'reveal:F_RED', 'rotate', 'connect')

    def test_scale_02(self):
        r = self.solve('Sandbox_Scale_02')
        self.assertTrue(r['solvable'])
        self.assertEqual(r['solutions'], [['traverse A_01->S_01', 'scale S ->Half @floor', 'box-via Box_S S_03->B_01',
                                           'scale S ->One @Ledge_S', 'traverse S_02->G_01', 'traverse G_02->B_02',
                                           'box Box_S B_in->B_plate', 'traverse B_02->G_02', 'traverse G_03->X_01']])
        self.assertEqual(r['dead_state_count'], 0)
        self.assert_unsolvable('Sandbox_Scale_02', 'scale', 'scale:Room_S', 'scale:S:Half', 'box', 'box-via:S_03')
        self.assertTrue(self.solve('Sandbox_Scale_02', 'scale:S:Double')['solvable'], 'Double is a distraction')

    def test_existing_level_unchanged(self):
        r = analyze(Level(load('Prototype_01')))
        self.assertTrue(r['solvable'])
        self.assertIsNone(Level(load('Prototype_01')).ch5)


class DeathFrontierTests(unittest.TestCase):
    def test_timed_bridge_to_a_dead_end_is_lethal(self):
        r = analyze(Level(trap_level(), sidecar={}))
        self.assertTrue(r['solvable'])
        self.assertEqual(r['solutions'], [['traverse A_01->G_01']])
        self.assertEqual(r['dead_state_count'], 1)
        self.assertEqual([row['move'] for row in r['death_frontier']], ['reveal-cross F_T ->FAR'])
        self.assertEqual(r['dead_states'][0]['anchor'], 'FAR')

    def test_permanent_bridge_is_not_lethal(self):
        level = trap_level()
        level['figures'][0]['timed'] = False
        r = analyze(Level(level, sidecar={}))
        self.assertEqual(r['dead_state_count'], 0)

    def test_timed_bridge_beyond_the_run_budget_is_not_offered(self):
        level = trap_level()
        level['figures'][0]['eye'] = v(0, 4.15, -9.5)   # 7.5 m to the plank + 6 m across > 10 m (4 m/s x 2.5 s)
        lv = Level(level, sidecar={})
        r = analyze(lv)
        self.assertEqual(r['dead_state_count'], 0)
        self.assertTrue(any('linger budget' in w for w in r['warnings']))


class ZoneTests(unittest.TestCase):
    def test_zone_reset_restores_scale_and_lands_on_the_checkpoint(self):
        lv = Level(zoned_scale_level(), zone_reset=True)
        r = analyze(lv)
        self.assertTrue(r['solvable'])
        state = lv.initial()
        state = next(ns for mv, ns in lv.moves(state) if mv[0] == 'traverse')
        half = next(ns for mv, ns in lv.moves(state) if mv[:3] == ('scale', 'Room_S', 'Half'))
        reset = next(ns for mv, ns in lv.moves(half) if mv[0] == 'zone-reset')
        self.assertEqual(reset.scales, ('One',))
        self.assertEqual((reset.room, reset.anchor), ('Room_A', 'floor'))

    def test_zone_scope(self):
        lv = Level(zoned_scale_level(), zone_scope=dict(zone='Z', goal=None, exits=[], powered=[], unpowered=[],
                                                       assume_links=[], assume_cuts=[], assume_beams=[], goal_poses=[],
                                                       goal_light=[]))
        self.assertTrue(analyze(lv)['solvable'])


class MechanicTests(unittest.TestCase):
    def test_size_lock_blocks_traversal_and_light(self):
        lv = Level(load('Sandbox_Scale_02'))
        m = lv.ch5
        state = lv.initial()
        half = state._replace(room='Room_S', scales=('Half',))
        self.assertTrue(m.size_locked(half, 'Socket_S_01', 'Socket_A_01'))
        self.assertFalse(m.size_locked(half, 'Socket_S_03', 'Socket_B_01'))
        self.assertTrue(m.size_locked(state, 'Socket_S_03', 'Socket_B_01'))
        self.assertNotIn(('Socket_A_01', 'Socket_S_01'), lv.light_edges(half))
        self.assertIn(('Socket_B_01', 'Socket_S_03'), lv.light_edges(half))
        # x1/2 opening (1.1 m) passes the 0.8 m box but never the player
        self.assertFalse(m.player_fits(half, 'Socket_S_03'))
        self.assertTrue(m.object_fits(half, 'Socket_S_03', 0.8))

    def test_ledge_is_climbable_only_at_half(self):
        lv = Level(load('Sandbox_Scale_02'))
        m = lv.ch5
        s = lv.initial()._replace(room='Room_S')
        for level_, climbable in (('Half', True), ('One', False), ('Double', False)):
            st = m.locate(s._replace(scales=(level_,)), 'Room_S', lv.rooms['Room_S'].pos)
            gr, reach = m.reachable(st)
            self.assertEqual(gr[2].index('Ledge_S') in reach, climbable, level_)

    def test_scale_and_rotation_do_not_combine(self):
        level = load('Sandbox_Scale_02')
        s = next(r for r in level['rooms'] if r['roomId'] == 'Room_S')
        s['size'] = v(8, 8, 8)
        s['rotation'] = {'allowedAxes': ['X']}
        with self.assertRaises(ValueError):
            Level(level)

    def test_reveal_discovers_the_socket(self):
        lv = Level(load('Sandbox_Anamorph_02'))
        state = lv.initial()
        self.assertIn('Socket_H_02', lv.ch5.concealed(state))
        mv, ns = next((mv, ns) for mv, ns in lv.moves(state) if mv == ('reveal', 'F_DOOR'))
        self.assertIn('Socket_H_02', ns.discovered)
        self.assertNotIn('Socket_H_02', lv.ch5.concealed(ns))

    def test_mirror_turn_needs_a_reachable_crank(self):
        lv = Level(load('Sandbox_Shadow_01'))
        moves = [mv for mv, _ in lv.moves(lv.initial())]
        self.assertIn(('mirror', 'M_1', 0, 1, 'Crank_Near'), moves)
        self.assertFalse(any(mv[0] == 'mirror' and mv[4] == 'Crank_Island' for mv in moves), 'island crank out of reach')

    def test_continuous_mirror_windows(self):
        """Ch5_Mirror_Continuous_Amendment §4: a yawRange mirror is scanned every 0.25 degrees and merged into windows;
        a grab turns to any other window; the solution names the windows' middle yaws."""
        level = load('Sandbox_Shadow_01')
        m = level['mirrors'][0]
        del m['yawSteps'], m['initial']
        m['yawRange'], m['initialYaw'] = [-45, 45], -40
        lv = Level(level)
        ws = lv.ch5.mirror_windows('M_1')
        self.assertEqual([(w.lo, w.hi) for w in ws], [(-45.0, -10.75), (-10.5, 0.25), (0.5, 45.0)])   # support model + gap jumps
        self.assertEqual([w.body for w in ws], [(-45.0, -24.75), (-10.5, 0.25), (14.0, 45.0)])        # body model holds too
        joins = [{tuple(sorted((a, b))) for _, a, b in w.links[0]} for w in ws]
        self.assertEqual(joins, [{('Bank_Far', 'Island')}, set(), {('Bank_Near', 'Island')}])
        for w in ws:                       # the middle sample carries the window's signature
            self.assertTrue(w.lo <= w.yaw <= w.hi)
        state = lv.initial()
        self.assertEqual(state.mirrors, (0,))
        moves = [mv for mv, _ in lv.moves(state) if mv[0] == 'mirror']
        self.assertEqual(sorted((mv[2], mv[3]) for mv in moves if mv[4] == 'Crank_Near'),
                         [(-35.0, -5.25), (-35.0, 29.5)])
        r = analyze(lv)
        self.assertTrue(r['solvable'])
        self.assertEqual(r['solutions'][0], ['mirror M_1 -35.00->29.50 @Crank_Near',
                                             'mirror M_1 29.50->-35.00 @Crank_Island', 'traverse H_01->E_01'])
        self.assertFalse(analyze(lv, forbid='mirror')['solvable'])
        self.assertIn('M_1 w2 [0.50, 45.00] width 44.50 mid 29.50 body [14.00, 45.00]: Bank_Near~Island', lv.ch5.window_report('M_1'))

    def test_continuous_mirror_box_placements(self):
        """Box spots in the mirror's room are part of the window signature (one set per placement, [0] = no box)."""
        level = load('Sandbox_Shadow_01')
        m = level['mirrors'][0]
        del m['yawSteps'], m['initial']
        m['yawRange'], m['initialYaw'] = [-45, 45], -40
        lv = Level(level)
        configs = lv.ch5.mirror_box_configs('M_1')
        self.assertEqual(configs[0], ())
        self.assertTrue(all(len(w.links) == len(configs) for w in lv.ch5.mirror_windows('M_1')))

    def test_narrow_window_is_refused(self):
        """A yawRange whose only useful window is a sliver fails the width rule when the level is loaded."""
        import check_ch5
        level = load('Sandbox_Shadow_01')
        m = level['mirrors'][0]
        del m['yawSteps'], m['initial']
        m['yawRange'], m['initialYaw'] = [-11.5, 12], -11.5    # the far bridge only in [-11.5, -10.75] (support model + jumps)
        with self.assertRaises(check_ch5.Ch5Error) as ctx:
            Level(level)
        self.assertIn("mirror 'M_1': window [-11.5", str(ctx.exception))

    def test_forbid_specs(self):
        lv = Level(load('Sandbox_Scale_02'))
        self.assertTrue(parse_forbid('scale:S:half', lv)(('scale', 'Room_S', 'Half', 'floor')))
        self.assertFalse(parse_forbid('scale:S:Double', lv)(('scale', 'Room_S', 'Half', 'floor')))
        for bad in ('scale:Room_A', 'scale:S:Triple', 'reveal:F_X', 'mirror:M_9'):
            with self.assertRaises(ValueError):
                parse_forbid(bad, lv)
        an = Level(load('Sandbox_Anamorph_02'))
        self.assertTrue(parse_forbid('reveal:F_TIMED', an)(('reveal-cross', 'F_TIMED', 'FAR')))

    def test_cli_exit_code(self):
        path = os.path.join(LEVELS, 'Sandbox_Scale_02.json')
        import contextlib
        import io
        with contextlib.redirect_stdout(io.StringIO()):
            self.assertEqual(solve.main([path]), 0)
            self.assertEqual(solve.main([path, '--forbid', 'scale']), 3)


if __name__ == '__main__':
    unittest.main()
