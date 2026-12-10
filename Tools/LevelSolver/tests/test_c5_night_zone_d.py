"""Chapter 5 night, zone D "moon in the mirror" (镜中月; Zone_D_Night_MoonRelay_v0.1.md, user 2026-12-02 scheme B;
generator c5_night/zone_d.py). Replaces the v0.1 painted night bridge F_D_N.

The hall mirror M_H is outside zone D, so the zone solve fixes it with --assume-mirror (Issue #81):
    M_H = -114 or 57 (grate lit)  ->  mirror M_D -> the night window around 213.75, star Star_D   (2 steps, dead 0)
    M_H = -156.75 (no moon)        ->  unsolvable
    M_H = 50 (obelisk shadow on the grate) -> unsolvable

Proved here: those solves (also with the way home and from every stone spot); M_D never catches the moon itself; the
grate is lit exactly in M_H's two runs and dark under the obelisk's shadow; with the well lit M_D's night bridge
window is a yaw range the day never needs; the third lock stays latched at night; the day solve is unchanged; the
validation of moonWells raises the C# messages.
"""
import copy
import os
import sys
import unittest

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
SOLVER = os.path.dirname(HERE)
sys.path.insert(0, SOLVER)
sys.path.insert(0, HERE)

from solve import Level, analyze  # noqa: E402
import check_ch5 as C  # noqa: E402
import gen_c5_monument as GEN  # noqa: E402
from c5_night import zone_d as night_d  # noqa: E402
import test_c5_zone_d as day_d  # noqa: E402

STAR, MIRROR, UPPER, WELL = 'Star_D', 'M_D', 'M_H', 'Well_HD'
LOCKS = frozenset({'Sensor_W4', 'Plate_E5', 'D3_Sensor'})   # rule C: night only after all three locks latched
LIT_YAWS = (-114.0, 57.0)                                   # M_H window mids with the grate lit (w2, w10)
DARK_YAWS = (-180.0, -156.75, 3.75, 50.0, 84.75)            # no moon / moon but the obelisk shades the grate

_CACHE = {}


def night_level(upper_yaw, exits=()):
    key = upper_yaw, tuple(exits)
    if key not in _CACHE:
        scope = dict(zone='D', goal=None, exits=list(exits), powered=[], unpowered=[], assume_links=[],
                     assume_cuts=[], assume_beams=[], goal_poses=[], goal_light=[], time='Night',
                     goal_stars=[STAR], assume_mirrors=[f'{UPPER}={upper_yaw}'])
        lv = Level(day_d.level_json(), sidecar=day_d.sidecar(), zone_scope=scope)
        base = lv.initial()
        boxes = list(base.boxes)
        boxes[lv.box_ids.index('Box_D')] = 'aside_e'
        start = base._replace(latched=LOCKS, boxes=tuple(boxes))
        lv.initial = lambda *_: start
        _CACHE[key] = lv
    return _CACHE[key]


def analyze_from(level, start, **kw):
    saved = level.initial
    level.initial = lambda *_: start
    try:
        return analyze(level, **kw)
    finally:
        level.initial = saved


def with_stone(level, spot):
    st = level.initial()
    boxes = list(st.boxes)
    boxes[level.box_ids.index('Box_D')] = spot
    return st._replace(boxes=tuple(boxes))


def raw_mirror(raw, mid):
    return next(m for m in raw['mirrors'] if m['id'] == mid)


def raw_well(raw):
    return next(w for w in raw['moonWells'] if w['id'] == WELL)


class NightSolveTests(unittest.TestCase):
    def test_lit_well_solves_in_two_steps(self):
        for yaw in LIT_YAWS:
            with self.subTest(m_h=yaw):
                lv = night_level(yaw)
                self.assertTrue(lv.ch5.well_lit(lv.initial(), WELL))
                r = analyze(lv)
                self.assertTrue(r['solvable'])
                self.assertEqual(r['shortest_length'], 2)
                self.assertEqual(r['dead_state_count'], 0)
                for sol in r['solutions']:
                    self.assertTrue(sol[0].startswith(f'mirror {MIRROR}'), sol)
                    self.assertEqual(sol[-1], f'star {STAR}')

    def test_dark_well_is_unsolvable(self):
        for yaw in DARK_YAWS:
            with self.subTest(m_h=yaw):
                lv = night_level(yaw)
                self.assertFalse(lv.ch5.well_lit(lv.initial(), WELL))
                self.assertFalse(analyze(lv, max_solutions=0)['solvable'])

    def test_mirror_is_necessary(self):
        lv = night_level(LIT_YAWS[0])
        for spec in ('mirror', f'mirror:{MIRROR}'):
            with self.subTest(forbid=spec):
                self.assertFalse(analyze(lv, max_solutions=0, forbid=spec)['solvable'])

    def test_and_back_to_the_hub(self):
        r = analyze(night_level(LIT_YAWS[0], exits=['Socket_D1_N']), max_solutions=4)
        self.assertTrue(r['solvable'])
        self.assertEqual(r['dead_state_count'], 0)
        for sol in r['solutions']:
            self.assertIn(f'star {STAR}', sol)
            self.assertEqual(sol[-1], 'traverse D1_N->H1_D')

    def test_from_the_d1_n_arrival(self):
        lv = night_level(LIT_YAWS[0])
        start = lv.ch5.arrive(lv.initial(), 'Socket_D1_N')
        self.assertEqual((start.room, start.time), ('Room_D1', 'Night'))
        r = analyze_from(lv, start, max_solutions=1)
        self.assertTrue(r['solvable'])
        self.assertEqual(r['dead_state_count'], 0)

    def test_from_every_stone_spot(self):
        """The stone wherever it can be at night (niche after a zone reset, aside_w / aside_e, slit_head), with the
        player where they can be at that moment. The stone reaches slit_head only down the object chute D3_E -> D2_H,
        pushed by a player in D3, so the player is on the far side; the only way back south is the slit, whose mouth
        the stone covers. "Stone on slit_head, player on the near landing" is not reachable (the niche / aside starts
        below explore every state the player can make, dead 0), and with the moon strip ending at the far bank it
        would be dead: the old painted plank let a player push the stone north out of the slit (removed with F_D_N)."""
        lv = night_level(LIT_YAWS[0], exits=['Socket_D1_N'])
        for spot in ('niche', 'aside_w', 'aside_e', 'slit_head'):
            with self.subTest(stone=spot):
                st = with_stone(lv, spot)
                if spot == 'slit_head':
                    st = st._replace(anchor='D2_FarBank')
                r = analyze_from(lv, st, max_solutions=1)
                self.assertTrue(r['solvable'])
                self.assertEqual(r['dead_state_count'], 0)


class WellLightTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.raw = day_d.level_json()
        cls.well = raw_well(cls.raw)
        cls.upper = raw_mirror(cls.raw, UPPER)
        cls.lower = raw_mirror(cls.raw, MIRROR)

    def test_json_is_the_generator(self):
        self.assertEqual(self.well['catch']['center'], {'x': night_d.GRATE_CENTER[0], 'z': night_d.GRATE_CENTER[1]})
        d = np.array([self.well['direction'][k] for k in 'xyz'])
        self.assertAlmostEqual(float(np.linalg.norm(d)), 1.0, places=5)
        self.assertEqual(tuple(self.well['direction'][k] for k in 'xyz'), night_d.well_direction())

    def test_moon_never_reaches_the_fed_mirror(self):
        """Without the well M_D has no light at any yaw (the reason the well exists)."""
        lo, hi = self.lower['yawRange']
        for yaw in np.arange(lo, hi + 1e-9, 0.25):
            self.assertIsNone(C.light_at(self.raw, self.lower, float(yaw), 'Night'), yaw)

    def test_grate_lit_and_dark(self):
        for yaw in LIT_YAWS:
            self.assertTrue(C.grate_lit(self.raw, self.well, yaw), yaw)
        for yaw in DARK_YAWS:
            self.assertFalse(C.grate_lit(self.raw, self.well, yaw), yaw)

    def test_grate_lit_runs(self):
        """Lit in two runs of M_H's range, each at least 5 degrees wide (the window rule), holding -114 and 57."""
        lo, hi = self.upper['yawRange']
        runs, cur = [], None
        for yaw in np.arange(lo, hi + 1e-9, 0.25):
            if C.grate_lit(self.raw, self.well, float(yaw)):
                cur = [cur[0], float(yaw)] if cur else [float(yaw), float(yaw)]
            elif cur:
                runs.append(cur)
                cur = None
        if cur:
            runs.append(cur)
        self.assertEqual(len(runs), 2, runs)
        for a, b in runs:
            self.assertGreaterEqual(b - a, 5.0, runs)
        self.assertTrue(runs[0][0] <= -114 <= runs[0][1] and runs[1][0] <= 57 <= runs[1][1], runs)

    def test_lit_well_lights_the_fed_mirror(self):
        self.assertIsNotNone(C.light_at(self.raw, self.lower, 213.75, 'Night', well_lit=True))
        self.assertIsNone(C.light_at(self.raw, self.lower, 213.75, 'Night', well_lit=False))

    def test_night_bridge_window_is_not_a_day_yaw(self):
        """With the well lit M_D's only far-bank window at night is [206.25, 221] (mid 213.75), not the day's 177.5."""
        lv = night_level(LIT_YAWS[0])
        bridged = [(lo, hi) for lo, hi, links in lv.ch5.time_windows(MIRROR, 'Night')
                   if links and any('D2_FarBank' in str(link) for link in links[0])]
        self.assertEqual(len(bridged), 1, bridged)
        lo, hi = bridged[0]
        self.assertTrue(lo <= 213.75 <= hi, bridged)
        self.assertGreaterEqual(hi - lo, 5.0)
        self.assertFalse(lo <= 177.5 <= hi)


class LockTests(unittest.TestCase):
    def test_third_lock_dark_at_night_held_by_latch(self):
        lv = night_level(LIT_YAWS[0])
        for spot in ('niche', 'aside_w', 'aside_e', 'slit_head'):
            st = with_stone(lv, spot)
            self.assertNotIn('D3_Sensor', lv.active_sources(st), spot)
            self.assertIn('D3_Sensor', st.latched, spot)


class DayUnchangedTests(unittest.TestCase):
    def test_day_solution_and_forbids_unchanged(self):
        level = day_d.zone_d()
        r = analyze(level)
        self.assertEqual((r['solvable'], r['shortest_length'], r['shortest_solution_count'], r['dead_state_count']),
                         (True, 7, 2, 0))
        self.assertFalse(any('star' in m or 'day-via' in m for sol in r['solutions'] for m in sol))
        for spec in ('mirror', 'mirror:M_D', 'box', 'box:Box_D', 'box-via:Socket_D2_H'):
            with self.subTest(forbid=spec):
                self.assertFalse(analyze(level, max_solutions=0, forbid=spec)['solvable'])

    def test_crypt_door_is_day_until_every_lock_latched(self):
        level = day_d.zone_d()
        st = level.initial()
        ch5 = level.ch5
        self.assertEqual(ch5.time_after_arrival(st._replace(latched=frozenset({'D3_Sensor'})), 'Socket_H1_D'), 'Day')
        self.assertEqual(ch5.time_after_arrival(st._replace(latched=LOCKS), 'Socket_H1_D'), 'Night')

    def test_well_is_dark_by_day(self):
        level = day_d.zone_d()
        st = level.initial()
        self.assertEqual(st.time, 'Day')
        self.assertFalse(level.ch5.well_lit(st, WELL))


class WellValidationTests(unittest.TestCase):
    """check_ch5._validate_wells raises the same messages as C# LevelLayout.ValidateWells."""

    @classmethod
    def setUpClass(cls):
        cls.built = GEN.build()

    def check(self, mutate, validate=lambda level: C._validate_wells(C._Ctx(level))):
        """The well rules alone (C.check runs every chapter 5 rule, ~30 s; test_built_level_passes runs it once)."""
        level = copy.deepcopy(self.built)
        mutate(next(w for w in level['moonWells'] if w['id'] == WELL), level)
        with self.assertRaises(C.Ch5Error) as e:
            validate(level)
        self.assertIn("Level 'Level_C5_Monument'", str(e.exception))
        return str(e.exception)

    def test_built_level_passes(self):
        C.check(copy.deepcopy(self.built))
        C.check_keys(copy.deepcopy(self.built))

    def test_time(self):
        self.assertIn("time must be 'night'", self.check(lambda w, _: w.update(time='day')))

    def test_unknown_catch_mirror(self):
        self.assertIn("catch names unknown mirror 'Nope'", self.check(lambda w, _: w['catch'].update(mirror='Nope')))

    def test_catch_mirror_in_another_room(self):
        self.assertIn("is not in room 'Room_D2'", self.check(lambda w, _: w['catch'].update(roomId='Room_D2')))

    def test_size(self):
        self.assertIn('must be in [0.6, 2.2]', self.check(lambda w, _: w['catch'].update(size=3.0)))

    def test_grate_outside_room(self):
        self.assertIn('is not inside room', self.check(lambda w, _: w['catch'].update(center={'x': 100.0, 'z': 0.0})))

    def test_unknown_fed_mirror(self):
        self.assertIn("feeds unknown mirror 'Nope'", self.check(lambda w, _: w.update(feeds='Nope')))

    def test_fed_in_catch_room(self):
        self.assertIn("is in the catch mirror's room", self.check(lambda w, _: w.update(feeds='M_H')))

    def test_duplicate_feed(self):
        def dup(w, level):
            w2 = copy.deepcopy(w)
            w2['id'] = 'Well_X'
            level['moonWells'].append(w2)
        self.assertIn('is already fed by moon well', self.check(dup))

    def test_direction(self):
        self.assertIn('must be a unit vector',
                      self.check(lambda w, _: w.update(direction={'x': 1.0, 'y': 0.0, 'z': 0.0})))

    def test_unknown_key(self):
        self.assertIn('colour', self.check(lambda w, _: w.update(colour='blue'), validate=C.check_keys))


if __name__ == '__main__':
    unittest.main()
