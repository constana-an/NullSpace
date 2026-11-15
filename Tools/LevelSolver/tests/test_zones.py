"""Chapter 4 zones in the offline solver: same-zone rules, per-zone fold caps, zone-reset, --zone isolation, the level
checker's zone validation, and Sandbox_Zones_01 end to end. The C# runtime (RoomGraph / LevelLayout) is the reference."""
import copy
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

SOLVER = Path(__file__).resolve().parents[1]
ROOT = SOLVER.parents[1]
DATA = ROOT / 'Assets/_Project/Data/Levels'
sys.path.insert(0, str(SOLVER))
import check_level_json as CJ
import gen_c4_scale_sandbox as GEN
import solve
from solve import Level, analyze, pair, parse_forbid


def door(sid, wall='North', kind='Fixed', **extra):
    return dict(socketId=sid, wall=wall, kind=kind, **extra)


def room(rid, doors=(), x=0, size=(8, 4, 8), **extra):
    return dict(roomId=rid, position=dict(x=x, y=0, z=0), size=dict(x=size[0], y=size[1], z=size[2]), ceiling=True,
                doors=list(doors), **extra)


def zone(zid, rooms, cap=1, checkpoint_room=None, checkpoints=True):
    z = dict(id=zid, rooms=list(rooms), maxActiveFolds=cap)
    if checkpoints:
        z['checkpoints'] = [dict(id='cp_' + zid, roomId=checkpoint_room or rooms[0], center=dict(x=0, y=0, z=0),
                                 size=dict(x=2, y=2, z=2), spawn=dict(x=0, y=0, z=0), yaw=0)]
    return z


def layout(rooms, zones=None, connections=(), goal=None, **extra):
    d = dict(levelId='test', playerSpawn={'position': dict(x=0, y=0, z=0)}, rooms=rooms,
             goal={'roomId': goal or rooms[-1]['roomId']}, connections=[dict(a=a, b=b) for a, b in connections], **extra)
    if zones is not None:
        d['zones'] = zones
    return d


def step(level, state, move):
    return next(ns for mv, ns in level.moves(state) if mv == move)


def move_names(level, state):
    return [m for m, _ in level.moves(state)]


class ZoneRuleTests(unittest.TestCase):
    def test_connect_only_inside_a_zone(self):
        rooms = [room('A', [door('a', kind='Reconfigurable'), door('a2', kind='Reconfigurable')]),
                 room('B', [door('b', kind='Reconfigurable', discovered=True)], x=20),
                 room('C', [door('c', kind='Reconfigurable', discovered=True)], x=40)]
        zoned = Level(layout(rooms, [zone('Z1', ['A', 'B']), zone('Z2', ['C'])]))
        connects = [m for m in move_names(zoned, zoned.initial()) if m[0] == 'connect']
        self.assertIn(('connect', 'a', 'b'), connects)
        self.assertNotIn(('connect', 'a', 'c'), connects)
        self.assertNotIn(('connect', 'a2', 'c'), connects)
        plain = Level(layout(rooms))
        self.assertIn(('connect', 'a', 'c'), [m for m in move_names(plain, plain.initial()) if m[0] == 'connect'])

    def test_fold_only_inside_a_zone(self):
        rooms = [room('A', [door('a', kind='Fold'), door('a2', kind='Fold')]),
                 room('B', [door('b', kind='Fold', discovered=True)], x=20),
                 room('C', [door('c', kind='Fold', discovered=True)], x=40)]
        l = Level(layout(rooms, [zone('Z1', ['A', 'B']), zone('Z2', ['C'])], abilities={'fold': True}))
        folds = [m for m in move_names(l, l.initial()) if m[0] == 'fold']
        self.assertIn(('fold', 'a', 'b'), folds)
        self.assertFalse(any('c' in m[1:] for m in folds))

    def test_fold_cap_and_eviction_are_per_zone_and_level_cap_is_ignored(self):
        ds = [door(f'A{i}', kind='Fold', discovered=True) for i in range(6)]
        ds2 = [door(f'B{i}', kind='Fold', discovered=True) for i in range(6)]
        rooms = [room('A', ds), room('B', ds2, x=20), room('G', x=40)]
        zones = [zone('Z1', ['A'], cap=2), zone('Z2', ['B'], cap=1), zone('Z3', ['G'])]
        raw = layout(rooms, zones, [('A0', 'A1'), ('A2', 'A3'), ('B0', 'B1')], maxActiveFolds=1, abilities={'fold': True})
        l = Level(raw)  # level-wide cap 1 would reject two initial folds; the zone caps decide
        s = l.initial()
        self.assertEqual(sorted(s.folds), [pair('A0', 'A1'), pair('A2', 'A3'), pair('B0', 'B1')])
        # A zone-1 fold at its cap evicts only the oldest zone-1 fold; the zone-2 fold survives.
        after = step(l, s, ('fold', 'A4', 'A5'))
        self.assertEqual(sorted(after.folds), [pair('A2', 'A3'), pair('A4', 'A5'), pair('B0', 'B1')])
        # Zone 2 (cap 1): replacing evicts only zone-2's fold.
        in_b = s._replace(room='B')
        after = step(l, in_b, ('fold', 'B2', 'B3'))
        self.assertEqual(sorted(after.folds), [pair('A0', 'A1'), pair('A2', 'A3'), pair('B2', 'B3')])
        # An endpoint conflict is removed before the cap evicts anyone else (like the legacy rule).
        after = step(l, s, ('fold', 'A0', 'A4'))
        self.assertEqual(sorted(after.folds), [pair('A0', 'A4'), pair('A2', 'A3'), pair('B0', 'B1')])
        # Initial folds beyond a zone's own cap are refused.
        with self.assertRaises(ValueError):
            Level(layout(rooms, zones, [('B0', 'B1'), ('B2', 'B3')], abilities={'fold': True}))

    def test_cut_pair_zone_explicit_else_room_of_a(self):
        rooms = [room('A', [door('ac', 'East', 'Cut')]), room('B', [door('bc', 'West', 'Cut')], x=8.5)]
        zones = [zone('Z1', ['A']), zone('Z2', ['B'])]
        implicit = Level(layout(rooms, zones, cuts=[dict(a='ac', b='bc')]))
        self.assertEqual((implicit.socket_zone['ac'], implicit.socket_zone['bc']), ('Z1', 'Z1'))
        reversed_pair = Level(layout(rooms, zones, cuts=[dict(a='bc', b='ac')]))
        self.assertEqual((reversed_pair.socket_zone['ac'], reversed_pair.socket_zone['bc']), ('Z2', 'Z2'))
        explicit = Level(layout(rooms, zones, cuts=[dict(a='ac', b='bc', zone='Z2')]))
        self.assertEqual((explicit.socket_zone['ac'], explicit.socket_zone['bc']), ('Z2', 'Z2'))
        self.assertEqual(explicit.socket_zone['ac'], 'Z2')

    def test_every_room_in_one_zone(self):
        rooms = [room('A'), room('B', x=20)]
        with self.assertRaises(ValueError):
            Level(layout(rooms, [zone('Z1', ['A'])]))
        with self.assertRaises(ValueError):
            Level(layout(rooms, [zone('Z1', ['A', 'B']), zone('Z2', ['B'])]))

    def test_levels_without_zones_are_unchanged(self):
        # One zone holding every room with the level's own cap behaves exactly like no zones at all.
        for name in ('Sandbox_Fold_01', 'Sandbox_Cut_01'):
            raw = json.loads((DATA / f'{name}.json').read_text())
            zoned = copy.deepcopy(raw)
            zoned['zones'] = [zone('ALL', [r['roomId'] for r in raw['rooms']], cap=raw.get('maxActiveFolds', 1))]
            a, b = analyze(Level(raw)), analyze(Level(zoned))
            for key in ('states', 'shortest_length', 'shortest_solution_count', 'dead_state_count', 'solutions'):
                self.assertEqual(a[key], b[key], f'{name}: {key}')
            self.assertNotIn('zone_reset', a)
            self.assertNotIn('zone_scope', a)

    def test_zone_flags_need_zones(self):
        raw = layout([room('A'), room('G', x=20)])
        with self.assertRaises(ValueError):
            Level(raw, zone_reset=True)
        with self.assertRaises(ValueError):
            Level(raw, zone_scope=dict(zone='Z1'))


def trap_level(**extra):
    """A -> T is a one-way burn (T's only door is a HighWall: arrival only); A -> G solves. All one zone."""
    rooms = [room('A', [door('a', kind='Reconfigurable')]),
             room('T', [door('t', kind='Reconfigurable', elevation=1.6, discovered=True)], x=20),
             room('G', [door('g', 'South', kind='Reconfigurable', discovered=True)], x=40)]
    return layout(rooms, [zone('Z1', ['A', 'T', 'G'])], **extra)


class ZoneResetTests(unittest.TestCase):
    def test_dead_without_reset_alive_with_it(self):
        base = analyze(Level(trap_level()))
        self.assertEqual(base['shortest_length'], 2)
        self.assertGreater(base['dead_state_count'], 0)
        self.assertNotIn('zone_reset', base)
        with_reset = analyze(Level(trap_level(), zone_reset=True))
        self.assertTrue(with_reset['zone_reset'])
        self.assertEqual(with_reset['shortest_length'], 2)  # resets never shorten this route
        self.assertEqual(with_reset['dead_state_count'], 0)
        self.assertEqual(with_reset['dead_without_zone_reset_count'], base['dead_state_count'])
        self.assertEqual(with_reset['recoverable_by_zone_reset_count'], base['dead_state_count'])
        self.assertEqual(with_reset['states_without_zone_reset'], base['states'])
        self.assertTrue(with_reset['solvable_without_zone_reset'])
        # Forbidding the verb brings the dead states back.
        l = Level(trap_level(), zone_reset=True)
        forbidden = analyze(l, forbid='zone-reset')
        self.assertEqual(forbidden['dead_state_count'], base['dead_state_count'])

    def test_reset_only_in_a_room_of_that_zone_and_lands_at_the_first_checkpoint(self):
        rooms = [room('A', [door('a', kind='Reconfigurable'), door('a2', kind='Reconfigurable')]), room('B', x=20), room('G', x=40),
                 room('H', x=60)]
        zones = [zone('Z1', ['A', 'B'], checkpoint_room='B'), zone('Z2', ['G', 'H'], checkpoint_room='H')]
        l = Level(layout(rooms, zones, goal='G'), zone_reset=True)
        s = l.initial()
        self.assertEqual(s.room, 'A')
        self.assertIn(('zone-reset', 'Z1'), move_names(l, s._replace(links=frozenset({pair('a', 'a2')}))))
        self.assertEqual(step(l, s._replace(links=frozenset({pair('a', 'a2')})), ('zone-reset', 'Z1')).room, 'B')
        in_z2 = s._replace(room='G', links=frozenset({pair('a', 'a2')}))
        self.assertEqual([m for m in move_names(l, in_z2) if m[0] == 'zone-reset'], [('zone-reset', 'Z2')])
        self.assertEqual(step(l, in_z2, ('zone-reset', 'Z2')).room, 'H')

    def test_reset_restores_the_zone_only(self):
        cube = dict(room('Q', [door('q', 'South', 'Reconfigurable')], x=60, size=(4, 4, 4), rotation={'allowedAxes': ['X']}))
        cube2 = dict(room('R', [door('r', 'South', 'Reconfigurable')], x=80, size=(4, 4, 4), rotation={'allowedAxes': ['X']}))
        rooms = [room('A', [door('a', kind='Reconfigurable'), door('a2', kind='Reconfigurable'), door('f1', kind='Fold'),
                            door('f2', kind='Fold'), door('ac', 'East', 'Cut')]),
                 room('B', [door('b', kind='Reconfigurable'), door('b2', kind='Reconfigurable'), door('f3', kind='Fold'),
                            door('f4', kind='Fold')], x=20),
                 room('C', [door('bc', 'West', 'Cut')], x=8.5), cube, cube2]
        # C touches A's east wall; it is in zone Z2 together with B, but the pair belongs to zone Z1 (explicit).
        zones = [zone('Z1', ['A', 'Q']), zone('Z2', ['B', 'C', 'R'])]
        raw = layout(rooms, zones, connections=[('a', 'a2'), ('f1', 'f2')], goal='B', objects=[
            dict(id='b1', roomId='A', position=dict(x=0, y=0, z=0), size=1), dict(id='b2', roomId='B', position=dict(x=0, y=0, z=0), size=1)],
            abilities={'fold': True, 'cut': True}, cuts=[dict(a='ac', b='bc', zone='Z1')])
        sidecar = {'boxSpots': {
            'b1': {'start': 'home', 'spots': {'home': {'room': 'A', 'center': [0, .5, 0]}, 'away': {'room': 'B', 'center': [1, .5, 0]}}},
            'b2': {'start': 'home', 'spots': {'home': {'room': 'B', 'center': [0, .5, 0]}, 'away': {'room': 'A', 'center': [1, .5, 0]}}}}}
        l = Level(raw, sidecar, zone_reset=True)
        init = l.initial()
        qi, ri = l.room_index['Q'], l.room_index['R']
        poses = list(init.poses)
        poses[qi], poses[ri] = 1, 2
        messy = init._replace(
            room='B', poses=tuple(poses),
            links=frozenset({pair('a', 'b'), pair('b2', 'a2')}),
            folds=(pair('f3', 'f4'), pair('f1', 'f3')[::1]),
            cuts=frozenset({pair('ac', 'bc')}), boxes=('away', 'away'),
            discovered=init.discovered | {'b', 'q'})
        messy = messy._replace(folds=(pair('f3', 'f4'),))  # zone-2 fold; zone-1's initial fold f1-f2 is gone
        out = l.zone_reset_state(messy, 'Z1')
        # Zone 1 sockets: A's, Q's and the cut pair (explicit zone) -- back to the initial links, folds, cut state.
        self.assertEqual(out.room, 'A')
        self.assertEqual(out.poses[qi], 0)   # zone-1 cube back to its initial pose
        self.assertEqual(out.poses[ri], 2)   # zone-2 cube untouched
        self.assertIn(pair('a', 'a2'), out.links)
        self.assertNotIn(pair('a', 'b'), out.links)
        self.assertEqual(pair('f1', 'f2'), out.folds[0])
        self.assertIn(pair('f3', 'f4'), out.folds)    # zone-2 fold untouched
        self.assertEqual(out.cuts, frozenset())       # the explicit-zone cut pair is closed again
        self.assertEqual(out.boxes, ('home', 'away'))  # b1 (home in Z1) returns; b2 (home in Z2) stays
        self.assertTrue({'b', 'q'} <= out.discovered)  # discovery is kept
        self.assertTrue(set(l.by_room['A']) <= out.discovered)  # and the landing room is discovered
        # b2 <-> a2 belonged to a zone-1 socket (a2): its link goes away with the reset; b2's dangling end is simply free.
        self.assertFalse(any('a2' in e and 'b2' in e for e in out.links))
        # Resetting zone 2 leaves zone 1's current state alone.
        out2 = l.zone_reset_state(messy._replace(room='B'), 'Z2')
        self.assertEqual(out2.room, 'B')
        self.assertEqual(out2.poses[qi], 1)
        self.assertEqual(out2.poses[ri], 0)
        self.assertEqual(out2.cuts, frozenset({pair('ac', 'bc')}))  # pair belongs to Z1, so Z2's reset keeps it
        self.assertEqual(out2.boxes, ('away', 'home'))

    def test_reset_is_not_a_noop_edge(self):
        l = Level(trap_level(), zone_reset=True)
        s = l.initial()
        self.assertEqual([m for m in move_names(l, s) if m[0] == 'zone-reset'], [])  # already initial

    def test_ch2_sidecar_is_refused(self):
        raw = trap_level(objectTraversal=True, objects=[dict(id='bx', roomId='A', position=dict(x=0, y=0, z=0), size=1)])
        sidecar = {'model': 'ch2', 'boxSpots': {'bx': {'start': 's', 'spots': {'s': {'room': 'A', 'center': [0, .5, 0]}}}}}
        with self.assertRaises(ValueError):
            Level(raw, sidecar, zone_reset=True)


def isolation_level(**extra):
    """Z1 = {A, B}; Z2 = {C, G}. A-b1 fixed to B; B-x1 fixed to C (cross-zone). A plate in C powers b1."""
    rooms = [room('A', [door('a1', 'East'), door('ar', kind='Reconfigurable')]),
             room('B', [door('b1', 'West', powered=False), door('x1', 'East'), door('br', kind='Reconfigurable', discovered=True)], x=20),
             room('C', [door('c1', 'West'), door('cr', kind='Reconfigurable', discovered=True)], x=40,
                  fixtures=[dict(id='tray', type='Tray', face='Floor', center=[0, 0, 0], plate=dict(id='plate', powers=['b1']))]),
             room('G', [door('g1')], x=60)]
    zones = [zone('Z1', ['A', 'B'], checkpoint_room='B'), zone('Z2', ['C', 'G'])]
    return layout(rooms, zones, connections=[('a1', 'b1'), ('x1', 'c1')], goal='G', **extra)


class ZoneIsolationTests(unittest.TestCase):
    def test_start_goal_and_errors(self):
        raw = isolation_level()
        l = Level(raw, zone_scope=dict(zone='Z1', goal='A', exits=[], powered=['b1'], unpowered=[]))
        self.assertEqual((l.start, l.goal), ('B', 'A'))  # first checkpoint room, not the spawn room
        with self.assertRaises(ValueError):  # level goal G is outside Z1
            Level(raw, zone_scope=dict(zone='Z1'))
        with self.assertRaises(ValueError):
            Level(raw, zone_scope=dict(zone='Z1', goal='G'))
        with self.assertRaises(ValueError):
            Level(raw, zone_scope=dict(zone='Nope', goal='A'))
        with self.assertRaises(ValueError):  # not a cross-zone door
            Level(raw, zone_scope=dict(zone='Z1', goal='A', exits=['a1']))
        with self.assertRaises(ValueError):
            Level(raw, zone_scope=dict(zone='Z1', goal='A', powered=['b1'], unpowered=['b1']))
        # Ids may drop their Room_ / Socket_ prefix (like --forbid).
        prefixed = layout([room('Room_A', [door('Socket_a', 'East')]), room('Room_B', [door('Socket_b', 'West')], x=20)],
                          [zone('Z1', ['Room_A']), zone('Z2', ['Room_B'])], [('Socket_a', 'Socket_b')])
        short = Level(prefixed, zone_scope=dict(zone='Z1', goal='A', exits=['a']))
        self.assertEqual((short.goal, short.exit_sockets), ('Room_A', frozenset({'Socket_a'})))

    def test_assumed_power_controls_outside_sockets(self):
        raw = isolation_level()
        for assumption, expected in ((dict(powered=['b1']), True), (dict(unpowered=['b1']), False), (dict(), False)):
            scope = dict(zone='Z1', goal='A', exits=[], powered=[], unpowered=[])
            scope.update(assumption)
            l = Level(raw, zone_scope=scope)
            s = l.initial()
            self.assertEqual('b1' in l.powered(s), expected, assumption)
            self.assertEqual(l.traversable(s, 'b1', 'a1'), expected, assumption)
        l = Level(raw, zone_scope=dict(zone='Z1', goal='A', exits=[], powered=[], unpowered=[]))
        self.assertTrue(any('b1' in w and 'unpowered' in w for w in l.warnings))
        # Unscoped: the plate in C is off at the start too, so b1 is dark there as well.
        self.assertNotIn('b1', Level(raw).powered(Level(raw).initial()))

    def test_exit_door_ends_the_search_successfully(self):
        raw = isolation_level()
        with_exit = Level(raw, zone_scope=dict(zone='Z1', goal='A', exits=['x1'], powered=['b1'], unpowered=[]))
        s = with_exit.initial()
        moves = dict(with_exit.moves(s))
        self.assertIn(('traverse', 'x1', 'c1'), moves)
        out = moves[('traverse', 'x1', 'c1')]
        self.assertEqual(out.room, 'C')
        self.assertTrue(with_exit.is_goal(out))
        self.assertFalse(with_exit.is_goal(s))
        without = Level(raw, zone_scope=dict(zone='Z1', goal='A', exits=[], powered=['b1'], unpowered=[]))
        self.assertNotIn(('traverse', 'x1', 'c1'), move_names(without, without.initial()))
        # A zone with the exit goal at the far end: shortest solution is the single exit crossing.
        r = analyze(Level(raw, zone_scope=dict(zone='Z1', goal='A', exits=['x1'], powered=['b1'], unpowered=[])))
        self.assertTrue(r['solvable'])
        self.assertEqual(r['zone_scope']['exits'], ['x1'])
        self.assertEqual(r['shortest_length'], 1)

    def test_only_zone_rooms_boxes_and_cuts_are_simulated(self):
        rooms = [room('A', [door('a1', 'East'), door('ac', 'East', 'Cut', offset=3)]),
                 room('B', [door('bc', 'West', 'Cut', offset=3), door('b1', 'East')], x=8.5),
                 room('C', [door('c1', 'West')], x=40), room('G', [door('g1')], x=60)]
        zones = [zone('Z1', ['A', 'B']), zone('Z2', ['C', 'G'])]
        raw = layout(rooms, zones, connections=[('b1', 'c1')], goal='B', abilities={'cut': True}, objectTraversal=True,
                     cuts=[dict(a='ac', b='bc', zone='Z1')],
                     objects=[dict(id='mine', roomId='A', position=dict(x=0, y=0, z=0), size=1),
                              dict(id='theirs', roomId='C', position=dict(x=0, y=0, z=0), size=1)])
        sidecar = {'boxSpots': {
            'mine': {'start': 's0', 'spots': {'s0': {'room': 'A', 'center': [0, .5, 0]}, 's1': {'room': 'A', 'center': [1, .5, 0]}}},
            'theirs': {'start': 't0', 'spots': {'t0': {'room': 'C', 'center': [0, .5, 0]}, 't1': {'room': 'C', 'center': [1, .5, 0]}}}}}
        l = Level(raw, sidecar, zone_scope=dict(zone='Z1', goal='B'))
        self.assertEqual(l.frozen_boxes, frozenset({1}))
        names = move_names(l, l.initial())
        self.assertIn(('box', 'mine', 's0', 's1'), names)
        self.assertFalse(any(m[0] == 'box' and m[1] == 'theirs' for m in names))
        self.assertIn(('cut', 'ac'), names)
        # A cut pair owned by the other zone is not this zone's to cut.
        other = Level(raw, sidecar, zone_scope=dict(zone='Z2', goal='G'))
        in_a = other.initial()._replace(room='A')
        self.assertFalse(any(m[0] == 'cut' for m in move_names(other, in_a)))
        # The same level run whole still offers the cut.
        whole = Level(raw, sidecar)
        self.assertIn(('cut', 'ac'), move_names(whole, whole.initial()))

    def test_scope_with_zone_reset(self):
        raw = isolation_level()
        raw['rooms'][0]['doors'][1]['discovered'] = True
        r = analyze(Level(raw, zone_scope=dict(zone='Z1', goal='A', exits=[], powered=['b1'], unpowered=[]), zone_reset=True))
        self.assertTrue(r['solvable'])
        self.assertTrue(r['zone_reset'])
        self.assertEqual(r['dead_state_count'], 0)


SANDBOX = DATA / 'Sandbox_Zones_01.json'
# Gaze sampling takes 3 min (Hub) + 1.5 min (Lab) on this level and does not depend on the cube's pose, so the tests
# pin the sampler's own output for poses all identity (Level.visible, measured 2026-11-14) instead of resampling.
SANDBOX_GAZE = {'Room_HUB': frozenset({'Socket_Annex_f', 'Socket_Gate_p', 'Socket_Lab_f', 'Socket_Lab_r1', 'Socket_Pit_out'}),
                'Room_LAB': frozenset({'Socket_Entry_f', 'Socket_Entry_in'})}


def stubbed_level(raw, **kw):
    level = Level(raw, **kw)
    level.visible = lambda rid, poses: SANDBOX_GAZE.get(rid, frozenset())
    return level


class SandboxZonesTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.raw = json.loads(SANDBOX.read_text())

    def test_checker_accepts_the_sandbox_as_is(self):
        home, warnings = CJ.check(self.raw)
        self.assertEqual(home, 'Room_HUB')
        self.assertEqual(GEN.self_check(self.raw, 'Sandbox_Zones_01', quiet=True), [])

    def test_baseline_whole_level_solvable_and_zones_are_applied(self):
        raw = copy.deepcopy(self.raw)
        # Whole-level search over 24 cube poses x fold x cut states is too large for a unit test:
        # keep CONNECT (the zone rule under test) and the traversal graph, drop the rest.
        raw['abilities'] = {'scan': True, 'rotate': False, 'connect': True, 'fold': False, 'cut': False}
        l = stubbed_level(raw)
        self.assertEqual(l.socket_zone['Socket_Annex_fc'], 'Z2')
        self.assertEqual(l.socket_zone['Socket_Pit_cc'], 'Z2')   # Pit is a Z3 room; the pair's explicit zone wins
        self.assertEqual(l.socket_zone['Socket_Lab_c'], 'Z2')
        r = analyze(l)
        self.assertTrue(r['solvable'])
        self.assertEqual(r['shortest_length'], 3)
        self.assertEqual(r['dead_state_count'], 0)
        self.assertEqual(r['shortest_solution_count'], 1)
        # Zone rule: Entry_r (Z3) never connects to the Z2 red doors.
        connects = {m for st in [l.initial()] for m, _ in l.moves(st) if m[0] == 'connect'}
        self.assertFalse(any({'Socket_Entry_r', 'Socket_Annex_r1'} <= set(m[1:]) for m in connects))

    def test_zone_mode_each_zone(self):
        results = {}
        for zid, goal, exits in (('Z1', 'Room_HUB', []), ('Z2', 'Room_CUBE', []), ('Z3', None, [])):
            scope = dict(zone=zid, goal=goal, exits=exits, powered=[], unpowered=[])
            results[zid] = analyze(stubbed_level(self.raw, zone_scope=scope))
        self.assertEqual((results['Z3']['start'], results['Z3']['goal']), ('Room_E3', 'Room_X3'))
        self.assertEqual(results['Z3']['shortest_length'], 2)
        self.assertEqual(results['Z3']['dead_state_count'], 0)
        self.assertEqual(results['Z2']['start'], 'Room_GATE')
        self.assertEqual(results['Z2']['shortest_length'], 2)
        # Z1's only room is the goal and the start: solved with 0 actions.
        self.assertEqual(results['Z1']['shortest_length'], 0)
        for r in results.values():
            self.assertTrue(r['solvable'])

    def test_zone_exit_through_a_cross_zone_door(self):
        scope = dict(zone='Z1', goal='Room_HUB', exits=['Socket_Hub_z3'], powered=[], unpowered=[])
        l = stubbed_level(self.raw, zone_scope=scope)
        self.assertEqual(l.exit_sockets, frozenset({'Socket_Hub_z3'}))
        self.assertIn(('traverse', 'Socket_Hub_z3', 'Socket_Entry_in'), move_names(l, l.initial()))
        # Z3's red doors need an in-zone partner: Hub's other door is not a valid exit.
        with self.assertRaises(ValueError):
            Level(self.raw, zone_scope=dict(zone='Z1', goal='Room_HUB', exits=['Socket_Gate_in']))

    def test_sandbox_state_dead_without_zone_reset_alive_with_it(self):
        # Aim Z2 at Room_CUBE. Rewiring Lab_r1 to Annex_r1 (replacement semantics) seals Cube_r1: the Cube can no
        # longer be reached, and nothing in the zone undoes it. A zone reset does.
        scope = dict(zone='Z2', goal='Room_CUBE', exits=[], powered=[], unpowered=[])
        base = analyze(stubbed_level(self.raw, zone_scope=scope))
        self.assertTrue(base['solvable'])
        self.assertEqual(base['shortest_length'], 2)
        self.assertGreater(base['dead_state_count'], 0)
        self.assertTrue(any(row['move'].startswith('connect') for row in base['death_frontier']))
        both = analyze(stubbed_level(self.raw, zone_scope=scope, zone_reset=True), max_solutions=1)
        self.assertEqual(both['dead_state_count'], 0)
        self.assertEqual(both['dead_without_zone_reset_count'], base['dead_state_count'])
        self.assertEqual(both['recoverable_by_zone_reset_count'], base['dead_state_count'])
        self.assertEqual(both['states_without_zone_reset'], base['states'])
        self.assertEqual(both['shortest_length'], 2)


class CliTests(unittest.TestCase):
    def run_cli(self, *args):
        return subprocess.run([sys.executable, str(SOLVER / 'solve.py'), *args], capture_output=True, text=True)

    def test_cli_zone_flags(self):
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / 'trap.json'
            path.write_text(json.dumps(trap_level()))
            out = Path(tmp) / 'out.json'
            r = self.run_cli(str(path), '--zone-reset', '--json', str(out))
            self.assertEqual(r.returncode, 0, r.stderr)
            self.assertIn('recoverable-by-zone-reset=', r.stdout)
            data = json.loads(out.read_text())
            self.assertGreater(data['recoverable_by_zone_reset_count'], 0)
            r = self.run_cli(str(path), '--zone', 'Z1', '--zone-goal', 'G')
            self.assertEqual(r.returncode, 0, r.stderr)
            self.assertIn('zone-scope: Z1', r.stdout)
            self.assertEqual(self.run_cli(str(path), '--assume', 'powered=a').returncode, 2)
            self.assertEqual(self.run_cli(str(path), '--zone', 'Z1', '--assume', 'bogus=a').returncode, 2)
            self.assertEqual(self.run_cli(str(path), '--zone', 'Nope', '--zone-goal', 'G').returncode, 2)
            r = self.run_cli(str(path), '--zone-reset', '--forbid', 'zone-reset')
            self.assertEqual(r.returncode, 0)  # baseline solvable; forbid run still solvable (the A->G route needs no reset)


def checked(level):
    return CJ.check(level)


def base_zoned():
    """Two rooms in two zones; one fixed cross-zone link; objects off."""
    return layout([room('A', [door('a', 'East'), door('ar', kind='Reconfigurable')]),
                   room('B', [door('b', 'West'), door('br', kind='Reconfigurable')], x=8.5)],
                  [zone('Z1', ['A']), zone('Z2', ['B'])], connections=[('a', 'b')])


class CheckerZoneTests(unittest.TestCase):
    def fails(self, level, text):
        with self.assertRaises(CJ.Err) as ctx:
            checked(level)
        self.assertIn(text, str(ctx.exception))
        self.assertIn("'test'", str(ctx.exception))  # names the level

    def test_valid_level_and_culling_flag(self):
        level = base_zoned()
        level['culling'] = True
        checked(level)
        level['culling'] = 'yes'
        self.fails(level, 'culling')

    def test_zone_membership(self):
        level = base_zoned()
        level['zones'][1]['rooms'] = []
        self.fails(level, "Room 'B' is in no zone")
        level = base_zoned()
        level['zones'][1]['rooms'] = ['A', 'B']
        self.fails(level, "Room 'A' is in zone 'Z1' and zone 'Z2'")
        level = base_zoned()
        level['zones'][1]['rooms'] = ['B', 'ZZ']
        self.fails(level, "unknown room 'ZZ'")
        level = base_zoned()
        level['zones'][1]['id'] = 'Z1'
        self.fails(level, "Duplicate zone id 'Z1'")

    def test_checkpoint_rules(self):
        level = base_zoned()
        del level['zones'][0]['checkpoints']
        self.fails(level, "Zone 'Z1' has no checkpoint")
        level = base_zoned()
        level['zones'][0]['checkpoints'][0]['roomId'] = 'B'
        self.fails(level, "belongs to zone 'Z2'")
        level = base_zoned()
        level['zones'][0]['checkpoints'][0]['spawn']['x'] = 5
        self.fails(level, 'spawn')
        level = base_zoned()
        level['zones'][0]['checkpoints'][0]['size']['x'] = 9
        self.fails(level, 'volume')
        level = base_zoned()
        level['zones'][0]['checkpoints'][0]['size']['y'] = 0
        self.fails(level, 'non-positive size')
        level = base_zoned()
        level['zones'][1]['checkpoints'][0]['id'] = 'cp_Z1'
        self.fails(level, 'Duplicate checkpoint id')
        level = base_zoned()
        level['rooms'][0]['size'] = dict(x=8, y=8, z=8)
        level['rooms'][0]['rotation'] = {'allowedAxes': ['X']}
        self.fails(level, 'rotatable')

    def test_link_rules(self):
        level = base_zoned()
        level['connections'] = [dict(a='ar', b='br')]
        self.fails(level, 'Reconfigurable sockets can only link within one zone')
        level = base_zoned()
        level['zones'] = [zone('Z1', ['A', 'B'])]
        level['connections'] = [dict(a='ar', b='br')]
        checked(level)  # same zone: fine
        level = base_zoned()
        level['objectTraversal'] = True
        self.fails(level, 'PlayerOnly')
        level['rooms'][0]['doors'][0]['passes'] = 'PlayerOnly'
        level['rooms'][1]['doors'][0]['passes'] = 'PlayerOnly'
        checked(level)
        level = base_zoned()
        level['connections'][0]['zone'] = 'Z1'
        self.fails(level, "sets 'zone'")

    def test_fold_rules(self):
        level = base_zoned()
        level['rooms'][0]['doors'] += [door('fa', 'South', 'Fold'), door('fa2', 'West', 'Fold')]
        level['rooms'][1]['doors'] += [door('fb', 'South', 'Fold')]
        level['connections'] = [dict(a='fa', b='fb')]
        self.fails(level, 'Fold sockets can only fold within one zone')
        level['connections'] = [dict(a='fa', b='fa2')]
        checked(level)
        level['rooms'][0]['doors'] += [door('fa3', 'West', 'Fold', offset=2.7), door('fa4', 'East', 'Fold', offset=2.7)]
        level['connections'] = [dict(a='fa', b='fa2'), dict(a='fa3', b='fa4')]
        self.fails(level, "initial folds in zone 'Z1' exceed its maxActiveFolds 1")
        level['zones'][0]['maxActiveFolds'] = 2
        checked(level)
        level['maxActiveFolds'] = 9
        self.fails(level, 'maxActiveFolds 9')

    def test_cut_pair_zone_rules(self):
        level = base_zoned()
        level['rooms'][0]['doors'].append(door('ac', 'South', 'Cut'))
        level['rooms'][1]['doors'].append(door('bc', 'South', 'Cut'))
        level['cuts'] = [dict(a='ac', b='bc')]
        self.fails(level, 'crosses zones and must set "zone"')
        level['cuts'][0]['zone'] = 'Z9'
        self.fails(level, "which must be 'Z1' or 'Z2'")
        level['cuts'][0]['zone'] = 'Z2'
        checked(level)
        level['zones'] = [zone('Z1', ['A', 'B'])]
        level['cuts'][0]['zone'] = 'Z2'
        level['connections'] = []
        self.fails(level, "but both rooms are in zone 'Z1'")

    def test_zone_keys_without_zones(self):
        level = base_zoned()
        del level['zones']
        level['cuts'] = [dict(a='ac', b='bc', zone='Z1')]
        level['rooms'][0]['doors'].append(door('ac', 'South', 'Cut'))
        level['rooms'][1]['doors'].append(door('bc', 'South', 'Cut'))
        self.fails(level, 'the level has no zones')
        level['cuts'] = []
        level['connections'][0]['zone'] = 'Z1'
        self.fails(level, "sets 'zone'")

    def test_power_cycle_between_zones(self):
        level = base_zoned()
        level['rooms'][0]['fixtures'] = [dict(id='pa', type='Sensor', face='Ceiling', center=dict(x=0, y=4, z=0), powers=['br'])]
        level['rooms'][1]['fixtures'] = [dict(id='pb', type='Sensor', face='Ceiling', center=dict(x=0, y=4, z=0), powers=['ar'])]
        self.fails(level, 'Power between zones forms a cycle: Z1 -> Z2 -> Z1')
        level['rooms'][1]['fixtures'] = []
        checked(level)  # one direction is fine

    def test_room_outer_boxes_may_touch_not_overlap(self):
        level = base_zoned()
        checked(level)  # A and B touch (walls 0.25, rooms 8.5 apart)
        level['rooms'][1]['position'] = dict(x=8.0, y=0, z=0)
        self.fails(level, 'overlap')
        level = base_zoned()
        level['rooms'][1]['position'] = dict(x=8.4995, y=0, z=0)  # 0.5 mm overlap: within the 1 mm tolerance
        checked(level)

    def test_fold_and_cut_kinds_need_no_projection(self):
        for name in ('Sandbox_Fold_01', 'Sandbox_Cut_01', 'Level_C3_F3_Origami'):
            checked(json.loads((DATA / f'{name}.json').read_text()))


if __name__ == '__main__':
    unittest.main()
