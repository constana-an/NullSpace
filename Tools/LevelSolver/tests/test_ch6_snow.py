"""Chapter 6 P2 §8 snow counterweights + §8.0 platforms: solver (ch6_model.py buckets / dump / raised goal) and the
validation mirror (check_ch6_snow.py)."""
import copy
import json
import os
import sys
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
SOLVER = os.path.dirname(HERE)
ROOT = os.path.dirname(os.path.dirname(SOLVER))
sys.path.insert(0, SOLVER)

from solve import Level, analyze, parse_forbid  # noqa: E402
import check_level_json  # noqa: E402

LEVELS = os.path.join(ROOT, 'Assets', '_Project', 'Data', 'Levels')
SNOW = 'Sandbox_SnowInn_Snow_01'
PLATFORM = 'Sandbox_Platform_01'


def load(name=SNOW):
    with open(os.path.join(LEVELS, name + '.json')) as f:
        return json.load(f)


def check(level):
    return check_level_json.check(level, json.dumps(level))


def room(level, rid):
    return next(r for r in level['rooms'] if r['roomId'] == rid)


def bucket(level):
    return room(level, 'Room_A')['snowBuckets'][0]


def platform(level):
    return room(level, 'Room_A')['platforms'][0]


class SnowSolverTests(unittest.TestCase):
    def test_sandbox_solvable_through_the_snow_link(self):
        result = analyze(Level(load()))
        self.assertTrue(result['solvable'])
        for solution in result['solutions']:
            self.assertTrue(any(m.startswith('connect') and 'A_01' in m and 'E_01' in m for m in solution), solution)

    def test_forbid_key_connection_unsolvable(self):
        level = Level(load())
        self.assertFalse(analyze(level, forbid='connect:Socket_A_01:Socket_E_01')['solvable'])
        self.assertFalse(analyze(level, forbid='connect:Socket_E_01')['solvable'])

    def test_old_ledge_is_no_proof_new_one_is(self):
        """Issue #69: with the old 1.6 m ledge (1.4 m above the lowered lift) the wide bound must not claim the snow
        link is needed (a player climbed it); with the 2.0 m ledge (1.8 m) it must. The main solution is the same."""
        old = load()
        a = room(old, 'Room_A')
        a['fixtures'][0]['center']['y'], a['fixtures'][0]['size']['y'] = 0.8, 1.6
        platform(old)['stops'] = [0, 1.4]
        old['goal']['center']['y'] = 1.6
        for level, needed in ((Level(old), False), (Level(load()), True)):
            self.assertTrue(analyze(level)['solvable'])
            for forbid in ('connect:Socket_A_01:Socket_E_01', 'connect:Socket_E_01'):
                self.assertEqual(not needed, analyze(level, forbid=forbid)['solvable'], forbid)
            self.assertFalse(level.ch6.wide, 'analyze puts the sure bound back')

    def test_two_bounds(self):
        level = Level(load())
        start = level.initial()
        self.assertEqual(level.ch6.reach(start, 'Room_A'), 0.2, 'sure: floor, then the lowered lift')
        raised = start._replace(buckets=frozenset({'Bucket_A_1'}))
        self.assertTrue(level.is_goal(raised._replace(room='Room_A')))
        level.ch6.set_bound(True)
        try:
            self.assertEqual(level.ch6.reach(start, 'Room_A'), 0.2, 'wide: 1.8 m from the lowered lift is out of reach')
            self.assertEqual(level.ch6.reach(raised, 'Room_A'), 2.0, 'wide: ridden up from its reachable lowest stop')
        finally:
            level.ch6.set_bound(False)

    def test_wrong_link_fills_nothing(self):
        """Without the A_01 <-> E_01 link nothing ever fills, although E_01 <-> D_01 (snow into the store) is legal."""
        level = Level(load())
        start = level.initial()
        self.assertEqual(start.buckets, frozenset())
        self.assertFalse(level.is_goal(start), 'the ledge is out of reach at the start')
        key = {'Socket_A_01', 'Socket_E_01'}
        seen, frontier, decoy = {start}, [start], False
        while frontier:
            nxt = []
            for s in frontier:
                for m, n in level.moves(s):
                    if m[0] == 'connect' and set(m[1:3]) == key:
                        continue
                    decoy |= m[0] == 'connect' and set(m[1:3]) == {'Socket_E_01', 'Socket_D_01'}
                    if n not in seen:
                        self.assertEqual(n.buckets, frozenset(), m)
                        self.assertFalse(level.is_goal(n), m)
                        seen.add(n)
                        nxt.append(n)
            frontier = nxt
        self.assertTrue(decoy, 'E_01 <-> D_01 is a legal link')

    def test_full_bucket_raises_platform_and_dump_lowers(self):
        level = Level(load())
        full = [s for m, s in level_moves_deep(level, level.initial(), 3)
                if m[0] == 'connect' and set(m[1:3]) == {'Socket_A_01', 'Socket_E_01'}]
        self.assertTrue(full)
        s = full[0]
        self.assertEqual(s.buckets, frozenset({'Bucket_A_1'}))
        self.assertEqual(level.ch6.platform_stop(s, 'Plat_A_1'), 1)
        if s.room == 'Room_A':
            self.assertTrue(level.is_goal(s))
        dumps = [(m, n) for m, n in level.moves(s) if m[0] == 'dump']
        if s.room == 'Room_A':
            self.assertEqual(len(dumps), 1)
            # snow still falls: the bucket refills on the same settle (the 3 s fill is not modelled)
            self.assertEqual(dumps[0][1].buckets, frozenset({'Bucket_A_1'}))
        self.assertTrue(parse_forbid('dump', level)(('dump', 'Bucket_A_1')))
        self.assertTrue(parse_forbid('dump:Bucket_A_1', level)(('dump', 'Bucket_A_1')))
        with self.assertRaises(ValueError):
            parse_forbid('dump:Nope', level)

    def test_full_bucket_stays_when_snow_stops(self):
        level = Level(load())
        start = level.initial()
        s = start._replace(buckets=frozenset({'Bucket_A_1'}))
        self.assertEqual(level.ch6.settle(s).buckets, frozenset({'Bucket_A_1'}), 'no snow falls, the bucket stays full')

    def test_rule_table(self):
        level = Level(load())
        falls = level.ch6.snow_falls
        self.assertTrue(falls('Socket_E_01', 'Socket_A_01'))    # floor hatch -> ceiling hatch
        self.assertTrue(falls('Socket_A_02', 'Socket_E_02'))    # wall -> wall
        self.assertFalse(falls('Socket_E_01', 'Socket_A_02'))   # floor hatch -> wall
        self.assertFalse(falls('Socket_A_02', 'Socket_D_01'))   # wall -> ceiling hatch
        self.assertFalse(falls('Socket_A_01', 'Socket_E_01'))   # ceiling hatch -> floor hatch: would rise


def level_moves_deep(level, start, depth):
    """Every (move, state) reachable within depth moves (BFS)."""
    seen, frontier, out = {start}, [start], []
    for _ in range(depth):
        nxt = []
        for s in frontier:
            for m, n in level.moves(s):
                out.append((m, n))
                if n not in seen:
                    seen.add(n)
                    nxt.append(n)
        frontier = nxt
    return out


class SnowCheckTests(unittest.TestCase):
    def assertRejects(self, level, fragment):
        with self.assertRaises(check_level_json.Err) as e:
            check(level)
        msg = str(e.exception)
        self.assertIn(fragment, msg)
        return msg

    def test_sandboxes_pass(self):
        for name in (SNOW, PLATFORM):
            check(load(name))

    def test_unknown_key_names_level(self):
        level = load()
        bucket(level)['colour'] = 'red'
        self.assertRejects(level, f"Level '{SNOW}'")
        level = load()
        platform(level)['height'] = 2
        self.assertRejects(level, 'height')
        level = load()
        room(level, 'Room_E')['snowSources'][0]['rate'] = 1
        self.assertRejects(level, 'rate')

    def test_source_rules(self):
        level = load()
        room(level, 'Room_E')['snowSources'][0]['socket'] = 'Socket_Nope'
        self.assertRejects(level, "is not a door of room 'Room_E'")
        level = load()
        e = room(level, 'Room_E')
        e['snowSources'].append({'id': 'Snow_E_2', 'socket': 'Socket_E_01'})
        self.assertRejects(level, 'already has a snow source')
        level = load()
        d = room(level, 'Room_D')
        d['snowSources'] = [{'id': 'Snow_D_1', 'socket': 'Socket_D_01'}]
        self.assertRejects(level, 'snow only falls down')

    def test_bucket_rules(self):
        level = load()
        bucket(level)['position']['y'] = 2.5
        self.assertRejects(level, 'above the floor')
        level = load()
        bucket(level)['fillSeconds'] = 0.1
        self.assertRejects(level, 'fillSeconds')
        level = load()
        bucket(level)['platform'] = 'Plat_Nope'
        self.assertRejects(level, 'is not a platform of room')
        level = load()
        bucket(level)['from'] = ['Socket_A_02']   # wall door: only a floor hatch source exists → wall can never get snow
        self.assertRejects(level, 'can never get snow')
        level = load()
        bucket(level)['lever'] = {'x': -2.5, 'y': 2.9, 'z': 2.75}   # right over the platform
        self.assertRejects(level, 'hangs over the path of platform')
        level = load()
        bucket(level)['lever']['y'] = 1.5
        self.assertRejects(level, 'never a foothold')

    def test_platform_rules(self):
        level = load()
        platform(level)['stops'] = [0, 0.02]
        self.assertRejects(level, 'stops must increase')
        level = load()
        platform(level)['stops'] = [0, 1.8, 2.2]
        self.assertRejects(level, 'needs exactly 2 stops')
        level = load()
        platform(level)['center']['z'] = 3.5   # into the ledge
        self.assertRejects(level, "its path overlaps fixture 'Ledge_A'")
        level = load()
        platform(level)['speed'] = 9
        self.assertRejects(level, 'speed')
        level = load(PLATFORM)
        level['objects'][0]['position'] = {'x': 3, 'y': 0.1, 'z': 2}   # Box_P_1 sunk into Plat_P_1
        self.assertRejects(level, "overlaps box 'Box_P_1'")
        level = load(PLATFORM)
        room(level, 'Room_P')['platforms'][0]['drivenBy'] = 'Plate_Nope'
        self.assertRejects(level, 'is not a plate, light sensor or item slot')

    def test_older_levels_unchanged(self):
        """Levels without platforms / snow never get the new state field's effect: is_goal unchanged."""
        with open(os.path.join(LEVELS, 'Sandbox_SnowInn_Footprints_01.json')) as f:
            self.assertTrue(analyze(Level(json.load(f)))['solvable'])


if __name__ == '__main__':
    unittest.main()
