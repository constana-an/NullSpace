"""Level_C4_School tooling: the generator / zone-module split (gen_c4_school.py + c4_school/), the zone guard
(context.check_zone) and the trunk tracer's per-zone states (trace_c4_school.py)."""
import contextlib
import io
import json
from pathlib import Path
import sys
import types
import unittest

SOLVER = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(SOLVER))
import c4_school  # noqa: E402
import gen_c4_school as GEN  # noqa: E402
import trace_c4_school as TR  # noqa: E402
from c4_school.common import S  # noqa: E402


def build_with(zone, apply=None, **more):
    """Build the level with zone modules' apply() replaced (build_with('A', f) or build_with(None, A=f, B=g));
    violations print and raise SystemExit."""
    real = c4_school.load_all
    swaps = dict(more)
    if zone:
        swaps[zone] = apply

    def fake():
        mods = real()
        for z, fn in swaps.items():
            m = types.ModuleType(mods[z].__name__)
            m.__dict__.update({k: v for k, v in vars(mods[z]).items() if not k.startswith('__')})
            m.apply = fn
            mods[z] = m
        return mods
    GEN.load_all = fake
    try:
        level, _ = GEN.build()
        return level, None
    finally:
        GEN.load_all = real


class GeneratorSplitTests(unittest.TestCase):
    def test_output_matches_the_committed_json(self):
        level, _ = GEN.build()
        text = json.dumps(level, indent=2, ensure_ascii=False) + '\n'
        self.assertEqual(GEN.LEVEL_PATH.read_text(encoding='utf-8'), text)

    def test_every_zone_has_a_module_with_the_api(self):
        mods = c4_school.load_all()
        self.assertEqual([z for z, _ in GEN.ZONES], list(mods))
        for z, m in mods.items():
            self.assertEqual(m.ZONE, z)
            self.assertIsInstance(m.STUBBED, bool)
            self.assertIsInstance(m.SOLVED, dict)
            self.assertTrue(callable(m.apply))

    def test_guard_rejects_changes_outside_the_zone(self):
        def touch_other(z):
            z.L.rooms['401']['windows'].append({'wall': 'East', 'offset': 0, 'elevation': 1, 'width': 1, 'height': 1})
        out = io.StringIO()
        with contextlib.redirect_stdout(out), self.assertRaises(SystemExit):
            build_with('A', touch_other)
        self.assertIn('changed room 401, which is not in zone A', out.getvalue())

    def test_guard_rejects_interface_changes(self):
        cases = {
            'position': lambda z: z.room('502')['position'].update(x=1.0),
            'trunk door': lambda z: z.door_of(S('502', 'fH')).update(elevation=1.0),
            'cross-zone door': lambda z: z.door_of('Socket_G5_w').update(offset=1.0),
            'aperture': lambda z: z.room('502')['apertures'].clear(),
            'cross-zone link': lambda z: z.L.connections.remove({'a': 'Socket_Q5_e', 'b': 'Socket_G5_w'}),
        }
        expect = {'position': '502.position', 'trunk door': 'Socket_502_fH', 'cross-zone door': 'Socket_G5_w',
                  'aperture': '502.apertures', 'cross-zone link': 'Socket_Q5_e / Socket_G5_w'}
        for name, apply in cases.items():
            out = io.StringIO()
            with self.subTest(name), contextlib.redirect_stdout(out), self.assertRaises(SystemExit):
                build_with('A', apply)
            self.assertIn(expect[name], out.getvalue(), name)

    def test_api_refuses_other_zones_and_d_guarantee(self):
        out = io.StringIO()
        with contextlib.redirect_stdout(out), self.assertRaises(Exception):
            build_with('A', lambda z: z.link(S('403', 'rF'), S('404', 'rC')))
        out = io.StringIO()
        with contextlib.redirect_stdout(out), self.assertRaises(SystemExit):
            build_with('D', lambda z: z.unlink('Socket_SHAFT_q4'))
        self.assertIn('Q4 has no linked Fixed door to the shaft', out.getvalue())

    def test_free_content_is_accepted(self):
        def content(z):
            z.door_of(S('503', 'n'))                       # lookup of an own door works
            z.add_door('502', GEN.door(S('502', 'fL'), 'East', 2.5, 'Fold'))
            z.add_door('503', GEN.door(S('503', 'fL'), 'West', 2.5, 'Fold'))
            z.box('Box_A1', '504', (0.0, 0.0, 0.0))
            z.initial_turns  # exists
        level, _ = build_with('A', content)
        r502 = next(r for r in level['rooms'] if r['roomId'] == 'Room_502')
        self.assertIn(S('502', 'fL'), [d['socketId'] for d in r502['doors']])
        self.assertEqual(level['objects'][0]['id'], 'Box_A1')

    def test_lock_turns_a_doorway_into_a_sealed_fixed_pair(self):
        level, _ = GEN.build()
        cut_ids = {(c['a'], c['b']) for c in level['cuts']}
        self.assertNotIn((S('503', 'n'), S('G5', 's3')), cut_ids)
        self.assertIn((S('502', 'n'), S('G5', 's2')), cut_ids)
        r503 = next(r for r in level['rooms'] if r['roomId'] == 'Room_503')
        self.assertEqual(r503['doors'][0]['kind'], 'Fixed')


class TracerStateTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.tk = TR.Trunk(TR.LEVEL)
        cls.mods = c4_school.load_all()

    def test_declared_solved_state_lights_the_sensor(self):
        st = self.tk.solved_state(self.mods)
        _, traces, _ = self.tk.run(*st)
        self.assertEqual(traces['Sky_502'].lit_sensor, TR.SENSOR)

    def test_previews_stop_where_master_5_3_says(self):
        rows = {z: self.tk.zone_row(self.mods, z, preview=True) for z in ('A', 'B', 'E', 'C')}
        self.assertEqual(rows['A']['stop_room'], 'Room_502')
        self.assertEqual(rows['B']['stop_room'], 'Room_403')
        self.assertEqual(rows['E']['stop_room'], 'Room_304')
        self.assertIsNone(rows['C']['lit'])
        for z, row in rows.items():
            self.assertTrue(row['ok'], z)

    def test_authored_initial_state_holds_the_light_in_502(self):
        res = self.tk.initial_check(self.mods)
        self.assertTrue(res['beam_ok'])                 # zone A is authored: the light stops on 502's east wall
        self.assertEqual(res['pending'], [z for z in TR.LIGHT_ZONES if self.mods[z].STUBBED])
        self.assertFalse(res['hard_fail'])

    def test_unstubbed_zone_that_leaks_light_is_a_hard_failure(self):
        tk = TR.Trunk(TR.LEVEL)                         # B authored with the trunk hatch pre-linked to 404: light leaks to E
        tk.links = tk.links | {TR.pair('Socket_403_rF', 'Socket_404_rC')}
        self.assertFalse(self.mods['B'].STUBBED)
        row = tk.zone_row(self.mods, 'B')
        self.assertFalse(row['ok'])
        res = tk.initial_check(self.mods)
        self.assertTrue(res['hard_fail'])
        self.assertIn('B', res['failed_zones'])



def lock_503(z):
    z.lock('503')


class ZoneSolverTests(unittest.TestCase):
    """solve.py --assume-* / --zone-goal-pose / --zone-goal-light on Level_C4_School variants with stubs removed."""

    @classmethod
    def setUpClass(cls):
        tk = TR.Trunk(TR.LEVEL)
        st = tk.solved_state(c4_school.load_all())
        _, traces, _ = tk.run(*st)
        cls.entry = {z: '@' + ','.join(f'{c:.4f}' for c in p)
                     for z, p in tk.entry_points(traces['Sky_502'].segments, st[0]).items()}

    @staticmethod
    def solve(level, zone, **scope):
        from solve import Level, analyze
        base = dict(zone=zone, goal=None, exits=[], powered=[], unpowered=[])
        base.update(scope)
        return analyze(Level(level, zone_scope=base), max_solutions=1)

    def test_zone_b_light_enters_through_the_503_cut(self):
        no_b1, _ = build_with('B', lambda z: None)                       # B starts with the trunk hatch unlinked
        goal = dict(goal_light=['Gap_404B'])
        self.assertFalse(self.solve(no_b1, 'B', **goal)['solvable'], 'without an assumption no light reaches 403')
        for assume in (dict(assume_cuts=['503_cF:403_cC'], assume_links=['502_fH:503_fH']), dict(assume_beams=[self.entry['B']]),
                       dict(assume_beams=['403_cC' + self.entry['B']])):
            with self.subTest(assume):
                r = self.solve(no_b1, 'B', **goal, **assume)
                self.assertTrue(r['solvable'])
                self.assertIn('connect 404_rC 403_rF', ' '.join(r['solutions'][0]))
        # The opening-centre form starts at the cut's centre, 0.6 m off the trunk: it misses the red hatch (by design of
        # the trunk), which is why the tracer prints exact entry points.
        self.assertFalse(self.solve(no_b1, 'B', assume_beams=['403_cC'], **goal)['solvable'])
        # The same light, named by the next opening downstream (304's ceiling grille; E's box stops it below that)
        r = self.solve(no_b1, 'B', goal_light=['Gap_304T'], assume_cuts=['503_cF'], assume_links=['502_fH:503_fH'])
        self.assertTrue(r['solvable'])

    def test_upstream_stubs_need_matching_assumptions(self):
        lvl, _ = build_with(None, A=lock_503, B=lambda z: None)          # A's trunk fold not folded, B unlinked
        goal = dict(goal_light=['Gap_404B'])
        self.assertFalse(self.solve(lvl, 'B', assume_cuts=['503_cF'], **goal)['solvable'])
        self.assertTrue(self.solve(lvl, 'B', assume_cuts=['503_cF'], assume_links=['502_fH:503_fH'], **goal)['solvable'])
        self.assertTrue(self.solve(lvl, 'B', assume_beams=[self.entry['B']], **goal)['solvable'])

    def test_zone_goal_pose_needs_both_axes_from_a_two_axis_start(self):
        def c(z):
            z.initial_turns('LT', ['X+', 'Z+'])
            z.fixed_pair('LT', 'North', 0.0, 'G2', 'South', 25.75 - GEN.GAL_X, 'n', 'lt', extra_a={'elevation': 4.1})
        lvl, _ = build_with('C', c)
        r = self.solve(lvl, 'C', goal_poses=['LT:0'])
        self.assertTrue(r['solvable'])
        moves = ' '.join(r['solutions'][0])
        self.assertIn('rotate LT X', moves)
        self.assertIn('rotate LT Z', moves)
        # Stub C2's only door is high in pose 0: threading strands the player inside (master §2.4: C must add a door).
        both = self.solve(lvl, 'C', goal_poses=['LT:0'], goal='Room_G2')
        self.assertFalse(both['solvable'])
        light = self.solve(lvl, 'C', goal_light=['Hole_LTE'], assume_beams=[self.entry['C']])
        self.assertTrue(light['solvable'])
        self.assertEqual(light['shortest_length'], r['shortest_length'])
        lobby = self.solve(lvl, 'C', goal_light=['Sensor_LOBBY'], assume_beams=[self.entry['C']])
        self.assertEqual(lobby['shortest_length'], r['shortest_length'])

    def test_zone_l_needs_the_upstream_beam(self):
        lvl, _ = build_with(None)
        self.assertFalse(self.solve(lvl, 'L')['solvable'])
        r = self.solve(lvl, 'L', assume_beams=[self.entry['L']])
        self.assertEqual(r['shortest_length'], 2)       # lobby -> porch -> playground (goal since 2026-11-17)

    def test_bad_assumptions_are_rejected(self):
        from solve import Level
        lvl, _ = build_with(None)
        base = dict(zone='B', goal=None, exits=[], powered=[], unpowered=[], goal_light=['Gap_404B'])
        for bad in (dict(assume_links=['403_rF:404_rC']),          # inside the zone
                    dict(assume_cuts=['403_rF']),                    # not a cut
                    dict(assume_beams=['@1,2']),                     # bad point
                    dict(goal_poses=['403:0']),                      # not rotatable
                    dict(goal_light=['Nope'])):
            with self.subTest(bad), self.assertRaises(ValueError):
                Level(lvl, zone_scope={**base, **bad})


if __name__ == '__main__':
    unittest.main()
