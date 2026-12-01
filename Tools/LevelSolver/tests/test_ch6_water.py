"""Chapter 6 P2 §9 water levels and reflections: solver (ch6_water.py) and the validation mirror (check_ch6_water.py)."""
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
import ch6_water  # noqa: E402

WATER = os.path.join(ROOT, 'Assets', '_Project', 'Data', 'Levels', 'Sandbox_SnowInn_Water_01.json')
VALVE, INLET, A, B = 'Valve_H', 'Inlet_A', 'Pool_A', 'Pool_B'
HATCH, HIDDEN, FLOAT = 'Socket_H_01', 'Socket_U_01', 'Float_B'


def load():
    with open(WATER) as f:
        return json.load(f)


def check(level):
    return check_level_json.check(level, json.dumps(level))


def room(level):
    return level['rooms'][0]


def pool(level, i=0):
    return room(level)['pools'][i]


class WaterSolverTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.level = Level(load())
        cls.start = cls.level.initial()

    def names(self, state):
        return [m for m, _ in self.level.moves(state)]

    def step(self, state, move):
        return next(n for m, n in self.level.moves(state) if tuple(m[:len(move)]) == move)

    def test_sandbox_needs_the_valve_the_inlet_and_the_hatch(self):
        result = analyze(self.level)
        self.assertTrue(result['solvable'])
        for solution in result['solutions']:
            text = ' / '.join(solution)
            self.assertIn('inlet', text)
            self.assertGreaterEqual(text.count('valve'), 2, text)
        for forbid in ('valve', 'valve:' + VALVE, 'inlet', 'inlet:' + INLET, 'connect:' + HATCH):
            self.assertFalse(analyze(self.level, forbid=forbid)['solvable'], forbid)

    def test_forbid_names_must_exist(self):
        self.assertTrue(parse_forbid('valve:' + VALVE, self.level)(('valve', VALVE)))
        self.assertFalse(parse_forbid('valve', self.level)(('inlet', INLET)))
        for bad in ('valve:Nope', 'inlet:Nope'):
            with self.assertRaises(ValueError):
                parse_forbid(bad, self.level)

    def test_start_only_the_valve_is_in_reach(self):
        for wide in (False, True):
            self.level.ch6.set_bound(wide)
            try:
                moves = self.names(self.level.initial())
                self.assertIn(('valve', VALVE), moves, wide)
                self.assertNotIn(('inlet', INLET), moves, wide)
                self.assertNotIn(HIDDEN, self.level.initial().discovered, wide)
            finally:
                self.level.ch6.set_bound(False)

    def test_without_screen_the_low_switch_was_a_bypass(self):
        """The first layout: the switch at 3.4 m and no screen. A jump brought it within reach without the float
        (on today's deck and gallery heights)."""
        raw = load()
        room(raw)['fixtures'] = [f for f in room(raw)['fixtures'] if f['id'] != 'Screen']
        room(raw)['poolInlets'][0]['position'] = {'x': 7.4, 'y': 3.4, 'z': 6.6}
        level = Level(raw)
        self.assertNotIn(('inlet', INLET), [m for m, _ in level.moves(level.initial())], 'not a sure move')
        level.ch6.set_bound(True)
        self.assertIn(('inlet', INLET), [m for m, _ in level.moves(level.initial())], 'but the wide bound finds it')

    def test_float_follows_its_pool(self):
        water, ch6 = self.level.ch6.water, self.level.ch6
        self.assertEqual(ch6.platform_stop(self.start, FLOAT), 0)
        self.assertLess(water.top_reach(self.start, 'Room_H'), 2.5, 'the gallery is out of reach')
        turned = self.step(self.start, ('valve', VALVE))
        self.assertEqual(ch6.platform_stop(turned, FLOAT), 1)
        self.assertGreaterEqual(water.top_reach(turned, 'Room_H'), 2.5 - 1e-6)
        self.assertIn(('inlet', INLET), self.names(turned))
        back = self.step(turned, ('valve', VALVE))
        self.assertEqual(ch6.platform_stop(back, FLOAT), 0)

    def test_the_lowered_float_is_no_step_at_the_measured_climb_limit(self):
        """Geometry, not the model: every surface below the gallery except the raised float is further than CLIMB."""
        raw = room(load())
        floats = raw['platforms'][0]
        low = floats['center']['y'] + floats['size']['y']
        deck = max(f['center']['y'] + f['size']['y'] / 2 for f in raw['fixtures'] if f['id'].startswith('Deck'))
        self.assertGreater(2.5 - max(low, deck), ch6_water.CLIMB)
        self.assertLessEqual(2.5 - (low + floats['stops'][1]), 1.0, 'the raised float is a guaranteed jump')

    def test_drowned_hatch(self):
        water, ch6 = self.level.ch6.water, self.level.ch6
        self.assertEqual(water.hatch_pool, {HATCH: A})
        self.assertTrue(ch6.is_sealed(self.start, HATCH))
        self.assertFalse(ch6.is_sealed(self.start, HIDDEN))
        self.assertFalse(ch6.is_sealed(self.step(self.start, ('valve', VALVE)), HATCH))

    def test_connecting_under_water_is_allowed_but_not_passing(self):
        state = self.step(self.step(self.start, ('valve', VALVE)), ('inlet', INLET))
        self.assertNotIn(HIDDEN, state.discovered, 'pool A is empty: nothing to see in it')
        full = self.step(state, ('valve', VALVE))
        self.assertIn(HIDDEN, full.discovered)
        linked = next(n for m, n in self.level.moves(full) if m[0] == 'connect' and {HATCH, HIDDEN} <= set(m[1:3]))
        self.assertFalse(any(m[0] == 'traverse' for m in self.names(linked)), self.names(linked))
        drained = self.step(linked, ('valve', VALVE))
        self.assertTrue(any(m[0] == 'traverse' for m in self.names(drained)), self.names(drained))

    def test_reflection_needs_calm_water_and_the_window(self):
        water = self.level.ch6.water
        self.assertFalse(water.is_calm(self.start, A), 'the inlet runs')
        calm = self.start._replace(inlets=frozenset({INLET}))
        self.assertEqual(water.reflected(calm, 'Room_H'), {HIDDEN})
        self.assertEqual(water.reflected(calm, 'Room_U'), set())
        raw = load()
        room(raw)['windows'] = []
        blind = Level(raw)
        self.assertEqual(blind.ch6.water.reflected(blind.initial()._replace(inlets=frozenset({INLET})), 'Room_H'), set())

    def test_levels_without_pools_have_no_water_moves(self):
        with open(os.path.join(os.path.dirname(WATER), 'Sandbox_SnowInn_Snow_01.json')) as f:
            level = Level(json.load(f))
        self.assertEqual(level.ch6.water.pools, {})
        self.assertEqual(level.initial().valves, frozenset())
        self.assertFalse([m for m, _ in level.moves(level.initial()) if m[0] in ('valve', 'inlet')])


class WaterCheckTests(unittest.TestCase):
    def fails(self, mutate, *parts):
        level = load()
        mutate(level)
        with self.assertRaises(Exception) as ctx:
            check(level)
        for part in ('Sandbox_SnowInn_Water_01',) + parts:
            self.assertIn(part, str(ctx.exception))

    def test_sandbox_is_valid(self):
        check(load())

    def test_unknown_keys_name_the_level(self):
        self.fails(lambda d: pool(d).update(depth=1), 'depth')
        self.fails(lambda d: room(d)['poolValves'][0].update(speed=1), 'speed')
        self.fails(lambda d: room(d)['poolInlets'][0].update(on=True), 'on')

    def test_pool_rules(self):
        self.fails(lambda d: pool(d).update(fullLevel=0.6), A, 'must be deeper than 0.6')
        self.fails(lambda d: pool(d).update(fullLevel=1.0), A, 'at most the')
        self.fails(lambda d: pool(d)['center'].update(x=-4), A, 'overlaps')
        self.fails(lambda d: pool(d, 1).update(id=A), 'duplicate water id')
        self.fails(lambda d: pool(d)['size'].update(z=2), A, 'must lie completely inside')

    def test_valve_rules(self):
        valve = lambda d: room(d)['poolValves'][0]  # noqa: E731
        self.fails(lambda d: valve(d).update(pools=[A, A]), VALVE, 'exactly 2 different pools')
        self.fails(lambda d: valve(d).update(pools=[A, 'Pool_X']), VALVE, "'Pool_X' is not a pool")
        self.fails(lambda d: valve(d).update(full='Pool_X'), VALVE, 'must be one of its two pools')
        self.fails(lambda d: valve(d).update(seconds=0.5), VALVE, 'seconds')

    def test_float_rules(self):
        lift = lambda d: room(d)['platforms'][0]  # noqa: E731
        self.fails(lambda d: pool(d, 1).update(floats=['Nope']), B, "float 'Nope' is not a platform")
        self.fails(lambda d: lift(d).update(initialStop=1), B, 'must start at stop 0')
        self.fails(lambda d: lift(d).update(stops=[0, 1.2]), B, 'must touch the full pool')
        self.fails(lambda d: room(d)['poolValves'][0].update(seconds=1), B, 'at least as fast as the water')

    def test_inlet_rules(self):
        inlet = lambda d: room(d)['poolInlets'][0]  # noqa: E731
        self.fails(lambda d: inlet(d).update(pool='Pool_X'), INLET, "'Pool_X' is not a pool")
        self.fails(lambda d: inlet(d)['spout'].update(x=0), INLET, 'must be over pool')
        self.fails(lambda d: inlet(d)['position'].update(y=1.0), INLET, 'the handle overlaps fixture')


if __name__ == '__main__':
    unittest.main()
