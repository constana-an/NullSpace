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


def build_with(zone, apply):
    """Build the level with one zone module's apply() replaced; violations print and raise SystemExit."""
    real = c4_school.load_all

    def fake():
        mods = real()
        m = types.ModuleType(mods[zone].__name__)
        m.__dict__.update({k: v for k, v in vars(mods[zone]).items() if not k.startswith('__')})
        m.apply = apply
        mods[zone] = m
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

    def test_authored_initial_state_is_pending_while_stubbed(self):
        res = self.tk.initial_check(self.mods)
        self.assertFalse(res['beam_ok'])                # the stubs let the light through to 503's floor
        self.assertEqual(res['pending'], ['A', 'B', 'E', 'C'])
        self.assertFalse(res['hard_fail'])

    def test_unstubbed_zone_that_leaks_light_is_a_hard_failure(self):
        mods = dict(self.mods)
        fake = types.SimpleNamespace(**{k: v for k, v in vars(self.mods['B']).items() if not k.startswith('__')})
        fake.STUBBED = False                            # B claims to be done but still pre-connects the trunk link
        mods['B'] = fake
        row = self.tk.zone_row(mods, 'B')
        self.assertFalse(row['ok'])
        res = self.tk.initial_check(mods)
        self.assertTrue(res['hard_fail'])
        self.assertIn('B', res['failed_zones'])


if __name__ == '__main__':
    unittest.main()
