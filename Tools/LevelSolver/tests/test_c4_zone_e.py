"""Zone E (Level_C4_School, 3F + north wing, "回头看"): main solution, necessity, dead ends, gaze geometry, tracer rows.
Design: Documentation/GDD/c4/zones/Zone_E_v0.2.md. Built in memory from gen_c4_school.build() (no dependency on the
committed JSON being regenerated); the solver sidecar is the zone module's SIDECAR merged with any other zone's."""
import sys
import unittest
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(HERE))

import c4_school  # noqa: E402
import gen_c4_school as GEN  # noqa: E402
import physical_model as pm  # noqa: E402
from c4_school import zone_e as E  # noqa: E402
from solve import Level, analyze  # noqa: E402

ENTRY_E = '@26.1274,11.4953,-0.4351'      # trace_c4_school.py "zone entry points" (unchanged trunk)


def merged_sidecar():
    out = {'boxSpots': {}, 'plates': {}}
    for m in c4_school.load_all().values():
        sc = getattr(m, 'SIDECAR', None) or {}
        for k in ('boxSpots', 'plates'):
            out[k].update(sc.get(k, {}))
    return out


LEVEL, _ = GEN.build()


def zone_level(goal):
    scope = dict(zone='E', goal=goal, exits=[], powered=[], unpowered=[], goal_light=['Gap_304B'],
                 assume_beams=[ENTRY_E])
    return Level(LEVEL, sidecar=merged_sidecar(), zone_scope=scope, zone_reset=True)


class ZoneESolverTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.home = zone_level('Room_G3')       # light through Gap_304B and the player back in the south block

    def test_exit_condition_master_row_e(self):
        r = analyze(zone_level('Room_304'), max_solutions=5)
        self.assertTrue(r['solvable'])
        self.assertEqual(r['shortest_length'], 5)
        self.assertIn('connect N3G_rS 304_r', ' | '.join(r['solutions'][0]))
        self.assertEqual(r['dead_state_count'], 0)

    def test_main_solution_and_zero_dead_states(self):
        r = analyze(self.home, max_solutions=0)
        self.assertTrue(r['solvable'])
        self.assertEqual(r['shortest_length'], 8)
        self.assertEqual(r['shortest_solution_count'], 15)
        self.assertEqual(r['dead_state_count'], 0)
        self.assertEqual(r['dead_without_zone_reset_count'], 0)
        self.assertTrue(r['solvable_without_zone_reset'])

    def test_necessity(self):
        for spec in ('connect', 'box', 'traverse:BR3_rN', 'connect:BR3_rN'):
            with self.subTest(spec):
                self.assertFalse(analyze(self.home, max_solutions=0, forbid=spec)['solvable'], spec)
        # Both ends of the bridge work as the door into 304 (the choice is real, neither is a trap).
        for spec, n in (('connect:N3G_rS', 8), ('traverse:BR3_rN:304_r', 9)):
            with self.subTest(spec):
                r = analyze(self.home, max_solutions=0, forbid=spec)
                self.assertTrue(r['solvable'])
                self.assertEqual(r['shortest_length'], n)
                self.assertEqual(r['dead_state_count'], 0)


class ZoneEGazeTests(unittest.TestCase):
    """Socket_304_r is discoverable from the north gallery (CLAIM) and from nowhere west of the G3 hoarding, even at the
    jump apex and with every membrane open (GUARD)."""

    @classmethod
    def setUpClass(cls):
        cls.m = pm.LevelModel(LEVEL)
        cls.door = cls.m.doors[E.R304]

    def eyes_seeing(self, rid, heights, guard, xmax=None, step=0.5):
        r = self.m.by_id[rid]
        hx, hz = r.size[0] / 2 - 0.36, r.size[2] / 2 - 0.36
        tgts, fr = self.m.target_points(self.door, guard)
        n, out = fr['normal'], []
        for x in np.arange(-hx, hx + 1e-6, step):
            if xmax is not None and r.pos[0] + x > xmax:
                continue
            for z in np.arange(-hz, hz + 1e-6, step):
                for h in heights:
                    e = r.pos + np.array([x, h, z])
                    E_ = np.repeat(e[None], len(tgts), 0)
                    D = (tgts - E_) / np.linalg.norm(tgts - E_, axis=1)[:, None]
                    t = ((fr['center'] - E_) @ n) / (D @ n)
                    stop = t - fr['thickness'] - 0.05
                    ok = (t > 0) & (stop > 0)
                    if not ok.any():
                        continue
                    solid, mem, glass = self.m.ray_hits(E_[ok], D[ok], stop[ok])
                    good = glass & ~solid & (True if guard else ~mem)
                    if good.any():
                        out.append((r.pos[0] + x, r.pos[2] + z, h))
        return out

    def test_north_gallery_sees_the_red_door(self):
        self.assertTrue(self.m.visible(self.m.by_id['Room_N3G'], self.door, guard=False))
        xs = [e[0] for e in self.eyes_seeing('Room_N3G', [1.65], False, step=0.25)]
        self.assertLess(min(xs), 23.0)                  # a ~7 m strip in front of N302
        self.assertGreater(max(xs), 29.0)

    def test_south_block_gallery_cannot_see_it_even_jumping(self):
        west = E.HOARD_X0 - 0.35                        # capsule centre stops at the hoarding's west face
        # G3 has no high doors: the highest eye is the jump apex 1.65 + 1.1 = 2.75 (3.3 kept as a margin).
        self.assertEqual(self.eyes_seeing('Room_G3', [1.65, 2.2, 2.75, 3.3], True, xmax=west, step=0.5), [])

    def test_other_rooms_cannot_see_it(self):
        # South block, other storeys' galleries and the bridge: no sight line at all (GUARD, every membrane open).
        for rid in ('Room_303', 'Room_BR3', 'Room_G4', 'Room_404'):
            with self.subTest(rid):
                self.assertFalse(self.m.visible(self.m.by_id[rid], self.door, guard=True), rid)


class ZoneETracerTests(unittest.TestCase):
    def test_authored_stops_on_the_box_and_solved_passes(self):
        import trace_c4_school as TR
        tk = TR.Trunk(TR.LEVEL)
        mods = c4_school.load_all()
        row = tk.zone_row(mods, 'E')
        self.assertTrue(row['ok'])
        self.assertEqual(row['stop_room'], 'Room_304')
        _, traces, _ = tk.run(*tk.solved_state(mods))
        self.assertEqual(traces['Sky_502'].lit_sensor, TR.SENSOR)


if __name__ == '__main__':
    unittest.main()
