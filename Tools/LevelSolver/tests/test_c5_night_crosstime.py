"""Whole-level cross-time proofs of Level_C5_Monument's night line (Ch5_Night_Amendment §5.5 ① ④, rule C, T5).

Method (T5: no whole-level product search). Time only changes on arrival in Room_H1, so every zone outside H keeps a
constant time and the level is proved by chaining zone solves through explicit interface states:
  * per-zone day scopes (the scopes of tests/test_c5_zone_*.py, plus S and H) are solved on the level as generated,
    night content included;
  * the interfaces (arriving in H1 from each wing, the D1 -> H1_D night door, S4 -> H1_S) are checked with the
    whole-level model (`Level(raw)` without a scope): `time_after_arrival` for every H1 door and every latch subset,
    and small whole-level searches restricted to the rooms involved (H1 + S4: the HS detour; H1 + D1 + S4: rule C).
① the day line is still solvable: S (from the level spawn) -> H1 by day; H by day to each of W / E / D / N; each wing's
  day solve ends with its lock latched and its exit arrives in H1 by day, except D1 -> H1_D once all three locks are
  latched (D done last), which arrives at night; from there the HS detour (out of Socket_H1_S into S4 and back in) is
  a 2-move whole-level path back to day in H1, whatever yaw M_H was left at, and H by day then reaches Socket_H1_N
  from every M_H window; N by day is solvable with its three locks powered, which the latched sources provide.
④ for every zone scope above and every --forbid spec the zone tests use, solvable / shortest length / the solutions
  (mirror targets normalised to the mirror's day window: the night content only moves the split points of the
  combined day x night windows, test_c5_night_zone_h pins the day windows) are identical to the level generated without
  any night content (every c5_night zone hook off; sun.night, timeSwitch with requires.latched and the latches kept,
  so the mirror model is the same). Slow: separate class CrossTimeForbidTests, skipped unless NULLSPACE_TEST_EXHAUSTIVE
  is set (Tools/verify.sh full, the release gate).
rule C: in the restricted whole-level searches no state is at night unless all three locks are latched, for every one
  of the 8 latch subsets; zone scopes (whose out-of-zone locks are never latched) never reach night at all.
Runtimes (M3, load ~25): CrossTimeQuickTests 8 min (7.6 min CPU); CrossTimeForbidTests 28 min wall / 14 min CPU (two
levels x 9 scopes x 54 forbid specs; the first run also scans the stripped level's M_H windows, cached on disk after)."""
from pathlib import Path
import copy
import itertools
import json
import os
import re
import sys
import unittest

SOLVER = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(SOLVER))
import c5_night  # noqa: E402
import gen_c5_monument as GEN  # noqa: E402
from solve import Level, analyze, format_move  # noqa: E402
from solver_analysis import explore  # noqa: E402

SIDECAR = json.loads((SOLVER / 'levels' / 'Level_C5_Monument.solver.json').read_text())
LOCKS = frozenset({'Sensor_W4', 'Plate_E5', 'D3_Sensor'})
LOCK_DOORS = ['Socket_N1_N', 'Socket_N2_N', 'Socket_N3_N']
H1_DOORS = ('Socket_H1_S', 'Socket_H1_W', 'Socket_H1_E', 'Socket_H1_N', 'Socket_H1_D')
S_ROOMS = {'Room_S1', 'Room_S2', 'Room_S3', 'Room_S4'}


def scope(zone, **kw):
    s = dict(zone=zone, goal=None, exits=[], powered=[], unpowered=[], assume_links=[], assume_cuts=[], assume_beams=[],
             goal_poses=[], goal_light=[], goal_plates=[])
    s.update(kw)
    return s


# (name, scope, uses the box sidecar, --forbid specs). Scopes / specs as in tests/test_c5_zone_{w,e,d,n}.py; S and H have
# no day zone test of their own (H's day exits as in Zone_H_v0.1.md §3, S's exit into H1).
ZONE_RUNS = [
    ('S', scope('S', exits=['Socket_S4_2']), False, ('reveal', 'reveal:F_S1', 'reveal:F_S2')),
    ('H>W', scope('H', exits=['Socket_H1_W']), False, ('mirror', 'mirror:M_H', 'reveal', 'star')),
    ('H>N', scope('H', exits=['Socket_H1_N']), False, ('mirror', 'mirror:M_H', 'reveal', 'star')),
    ('H>E', scope('H', exits=['Socket_H1_E']), False, ('mirror', 'mirror:M_H', 'reveal', 'star')),
    ('H>D', scope('H', exits=['Socket_H1_D']), False, ('mirror', 'reveal', 'star')),
    ('W', scope('W', exits=['Socket_W1_E'], goal_light=['Sensor_W4']), False,
     ('reveal', 'rotate', 'reveal:F_W1', 'reveal:F_W2', 'reveal:F_W3', 'reveal:F_W4', 'reveal:F_W5', 'traverse:W3_S')),
    ('E', scope('E', goal='Room_E1', goal_plates=['Plate_E5']), True,
     ('scale', 'connect', 'box', 'scale:E2', 'scale:E3:Double', 'scale:E4:Half', 'box-via:E3_R', 'scale:E2:Double',
      'scale:E4:Double', 'scale:E3:Half')),
    ('D', scope('D', exits=['Socket_D1_N'], goal_light=['D3_Sensor']), True,
     ('mirror', 'mirror:M_D', 'box', 'box:Box_D', 'box-via:Socket_D2_H')),
    ('N', scope('N', powered=LOCK_DOORS), False,
     ('mirror', 'mirror:M_N', 'scale', 'scale:N4', 'scale:N4:Half', 'scale:N4:Double', 'scale:N4:One', 'reveal',
      'reveal:F_N')),
]
WING_LOCK = {'W': 'Sensor_W4', 'E': 'Plate_E5', 'D': 'D3_Sensor'}


def build(night_content=True):
    """The generated level; night_content=False = every c5_night zone hook off (base night model kept)."""
    if night_content:
        return GEN.build()
    saved = [m.apply for m in c5_night.ZONE_MODULES]
    try:
        for m in c5_night.ZONE_MODULES:
            m.apply = lambda rooms, extra, night: None
        return GEN.build()
    finally:
        for m, f in zip(c5_night.ZONE_MODULES, saved):
            m.apply = f


def zone_level(raw, run, night_width_check=True):
    """night_width_check=False: the stripped level's night windows are not checked (without zone H's night surfaces M_H
    keeps the 1.75 degree T4 night sliver; night windows cannot matter to a day zone scope, which never reaches night -
    CrossTimeQuickTests.test_zone_day_solves_and_wing_locks)."""
    _, sc, side, _ = run
    import check_ch5
    saved = check_ch5.check_windows
    if not night_width_check:
        check_ch5.check_windows = lambda *a, time='Day', **k: None if time == 'Night' else saved(*a, time=time, **k)
    try:
        return Level(copy.deepcopy(raw), sidecar=copy.deepcopy(SIDECAR) if side else None, zone_scope=copy.deepcopy(sc))
    finally:
        check_ch5.check_windows = saved


class Restricted:
    """solve.explore over the whole-level model from a chosen state, keeping only moves that stay in `rooms`."""
    def __init__(self, level, start, rooms, goal=None):
        self.level, self.start, self.rooms, self.goal = level, start, rooms, goal

    def initial(self):
        return self.start

    def is_goal(self, state):
        return bool(self.goal and self.goal(state))

    def moves(self, state):
        return [(m, n) for m, n in self.level.moves(state) if n.room in self.rooms]


def path_to_goal(start, succ, back):
    st, out = start, []
    while back.get(st, 0) > 0:
        mv, st = next((m, ns) for m, ns in succ[st] if back.get(ns) == back[st] - 1)
        out.append(format_move(mv))
    return out, st


def goal_states(level):
    _, order, _, _, back = explore(level)
    return [st for st in order if level.is_goal(st)], order


MIRROR = re.compile(r'^mirror (\S+) (\S+)->(\S+)( .*)?$')


def normalise(level, solutions):
    """Mirror moves name the day window of the target yaw instead of the yaw (combined-window midpoints move)."""
    def day_window(mid, yaw):
        for k, (lo, hi, _) in enumerate(level.ch5.time_windows(mid, 'Day')):
            if lo - 1e-6 <= yaw <= hi + 1e-6:
                return k
        raise AssertionError((mid, yaw))

    out = set()
    for sol in solutions:
        moves = []
        for mv in sol:
            m = MIRROR.match(mv)
            moves.append(f'mirror {m.group(1)} day-window {day_window(m.group(1), float(m.group(3)))}{m.group(4) or ""}'
                         if m else mv)
        out.add(tuple(moves))
    return out


class CrossTimeQuickTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.raw = build()
        cls.full = Level(copy.deepcopy(cls.raw))
        s0 = cls.full.initial()
        cls.cp_h = cls.full.ch5.settle(cls.full.ch5.at_checkpoint(s0, cls.full.zone_checkpoints['H'][0]))

    # ---------------------------------------------------------------- rule C at the interfaces

    def test_time_after_arrival_in_h1_for_every_door_and_latch_subset(self):
        ch5 = self.full.ch5
        for k in range(3):
            for sub in itertools.combinations(sorted(LOCKS), k):
                for door in H1_DOORS:
                    st = self.cp_h._replace(latched=frozenset(sub), time='Day')
                    self.assertEqual(ch5.time_after_arrival(st, door), 'Day', (door, sub))
        for door in H1_DOORS:
            st = self.cp_h._replace(latched=LOCKS)
            self.assertEqual(ch5.time_after_arrival(st, door), 'Night' if door == 'Socket_H1_D' else 'Day', door)
        # c5-p0 P0-1 (user 2026-11-30): at night the west / east wing doors keep the night; south and north give Day
        keep = {'Socket_H1_W', 'Socket_H1_E'}
        self.assertEqual(ch5.keep_doors, frozenset(keep))
        for k in range(4):
            for sub in itertools.combinations(sorted(LOCKS), k):
                for door in H1_DOORS:
                    st = self.cp_h._replace(latched=frozenset(sub), time='Night')
                    want = 'Night' if door in keep or (door == 'Socket_H1_D' and frozenset(sub) == LOCKS) else 'Day'
                    self.assertEqual(ch5.time_after_arrival(st, door), want, (door, sub))

    def test_night_wings_come_home_at_night_and_the_hall_is_no_night_trap(self):
        """c5-p0 P0-1: from the hall at night (all locks), into W1 / E1 and back through the wing door = still night
        (no crypt dip); and every reachable night state in H1 + W1 + E1 + S4 can still reach H1 by day (out the south
        door and back), so keeping the night never strands the player away from the day line."""
        rooms = {'Room_H1', 'Room_W1', 'Room_E1', 'Room_S4'}
        start = self.cp_h._replace(time='Night', latched=LOCKS)
        _, order, succ, _, back = explore(Restricted(self.full, start, rooms,
                                                     lambda st: st.room == 'Room_H1' and st.time == 'Day'))
        for wing, door in (('Room_W1', 'Socket_H1_W'), ('Room_E1', 'Socket_H1_E')):
            with self.subTest(wing=wing):
                self.assertTrue(any(st.room == wing and st.time == 'Night' for st in order), wing)
                home = [(m, ns) for st in order if st.room == wing for m, ns in succ.get(st, ())
                        if ns.room == 'Room_H1' and door.replace('Socket_', '') in format_move(m)]
                self.assertTrue(home, f'{wing}: home through {door}')
                self.assertTrue(all(ns.time == 'Night' for _, ns in home), f'{wing}: home at night')
        night_h1 = [st for st in order if st.room == 'Room_H1' and st.time == 'Night']
        self.assertTrue(night_h1)
        stuck = [st for st in night_h1 if st not in back]
        self.assertEqual(stuck, [], f'{len(stuck)} night hall states cannot get back to day')

    def test_rule_c_in_the_whole_level_model(self):
        """H1 + D1 + S4 searched with the whole-level model from cp_h by day, for every latch subset: night appears
        (through the crypt door D1_N -> H1_D) only with all three locks latched, and never without them."""
        rooms = {'Room_H1', 'Room_D1', 'Room_S4'}
        for k in range(4):
            for sub in itertools.combinations(sorted(LOCKS), k):
                _, order, _, _, _ = explore(Restricted(self.full, self.cp_h._replace(latched=frozenset(sub)), rooms))
                nights = [st for st in order if st.time == 'Night']
                with self.subTest(latched=sub):
                    if frozenset(sub) == LOCKS:
                        self.assertTrue(nights)
                        self.assertTrue(all(st.latched >= LOCKS for st in nights))
                    else:
                        self.assertEqual(nights, [])

    def test_hs_detour_returns_to_day(self):
        """At night in H1 (all locks latched, any M_H window): out of Socket_H1_S into S4 and back in = Day."""
        rooms = {'Room_H1', 'Room_S4'}
        for k in range(self.full.ch5.mirror_count('M_H')):
            start = self.cp_h._replace(time='Night', latched=LOCKS,
                                       mirrors=self._mirrors(M_H=k))
            _, _, succ, _, back = explore(Restricted(self.full, start, rooms,
                                                     lambda st: st.room == 'Room_H1' and st.time == 'Day'))
            self.assertIn(start, back, k)
            path, end = path_to_goal(start, succ, back)
            self.assertEqual(path, ['traverse H1_S->S4_2', 'traverse S4_2->H1_S'], k)
            self.assertEqual((end.room, end.time, end.latched), ('Room_H1', 'Day', LOCKS))

    def _mirrors(self, **idx):
        ch5 = self.full.ch5
        out = list(self.cp_h.mirrors)
        for mid, k in idx.items():
            out[ch5.mirror_index[mid]] = k
        return tuple(out)

    # ---------------------------------------------------------------- ① the day line, chained

    def test_s_by_day_from_the_level_spawn_into_h1(self):
        start = self.full.initial()
        _, order, succ, _, back = explore(Restricted(self.full, start, S_ROOMS | {'Room_H1'},
                                                     lambda st: st.room == 'Room_H1'))
        self.assertIn(start, back)
        path, end = path_to_goal(start, succ, back)
        self.assertEqual(path[-1], 'traverse S4_2->H1_S')
        self.assertEqual(end.time, 'Day')
        self.assertFalse(any(st.time == 'Night' for st in order))

    def test_zone_day_solves_and_wing_locks(self):
        for run in ZONE_RUNS:
            name = run[0]
            with self.subTest(zone=name):
                lv = zone_level(self.raw, run)
                goals, order = goal_states(lv)
                self.assertTrue(goals, name)
                self.assertFalse(any(getattr(st, 'time', 'Day') == 'Night' for st in order), name)   # rule C in scopes
                if name in WING_LOCK:                       # every way of finishing the wing latches its lock
                    self.assertTrue(all(WING_LOCK[name] in st.latched for st in goals), name)

    def test_wing_exits_arrive_by_day_until_the_last_lock(self):
        ch5 = self.full.ch5
        for door, partner in (('Socket_W1_E', 'Socket_H1_W'), ('Socket_E1_W', 'Socket_H1_E'),
                              ('Socket_D1_N', 'Socket_H1_D'), ('Socket_S4_2', 'Socket_H1_S'),
                              ('Socket_N1_S', 'Socket_H1_N')):
            self.assertEqual(self.full.partners(self.cp_h).get(door), partner)
            for k in range(3):
                for sub in itertools.combinations(sorted(LOCKS), k):
                    self.assertEqual(ch5.time_after_arrival(self.cp_h._replace(latched=frozenset(sub)), partner), 'Day')
            self.assertEqual(ch5.time_after_arrival(self.cp_h._replace(latched=LOCKS), partner),
                             'Night' if partner == 'Socket_H1_D' else 'Day')

    def test_h_by_day_reaches_the_north_door_from_every_mirror_window(self):
        """After the HS detour M_H is wherever the night left it: H by day still reaches Socket_H1_N."""
        lv = Level(copy.deepcopy(self.raw), zone_scope=scope('H', exits=['Socket_H1_N']))
        s0 = lv.initial()
        for k in range(lv.ch5.mirror_count('M_H')):
            start = s0._replace(mirrors=tuple(k if i == lv.ch5.mirror_index['M_H'] else m for i, m in enumerate(s0.mirrors)),
                                latched=LOCKS)
            _, _, _, _, back = explore(Restricted(lv, start, {'Room_H1', 'Room_N1'}, lv.is_goal))
            self.assertIn(start, back, k)

    def test_latched_locks_power_the_north_doors(self):
        powered = self.full.powered(self.cp_h._replace(latched=LOCKS))
        self.assertTrue(set(LOCK_DOORS) <= set(powered), sorted(powered))
        for lock in LOCKS:
            self.assertFalse(set(LOCK_DOORS) <= set(self.full.powered(self.cp_h._replace(latched=LOCKS - {lock}))), lock)


@unittest.skipUnless(os.environ.get('NULLSPACE_TEST_EXHAUSTIVE'),
                     'slow (~28 min under load): set NULLSPACE_TEST_EXHAUSTIVE (Tools/verify.sh full exports it)')
class CrossTimeForbidTests(unittest.TestCase):
    """④ (slow, only with NULLSPACE_TEST_EXHAUSTIVE set): day zone results with the night content == without it."""

    @classmethod
    def setUpClass(cls):
        cls.with_night, cls.without = build(True), build(False)

    def test_forbid_results_identical_without_night_content(self):
        for run in ZONE_RUNS:
            name, _, _, specs = run
            a, b = zone_level(self.with_night, run), zone_level(self.without, run, night_width_check=False)
            for spec in (None,) + specs:
                with self.subTest(zone=name, forbid=spec):
                    ra, rb = analyze(a, 50, None, spec), analyze(b, 50, None, spec)
                    self.assertEqual(ra['solvable'], rb['solvable'])
                    self.assertEqual(ra['shortest_length'], rb['shortest_length'])
                    if not (ra['solutions_truncated'] or rb['solutions_truncated']):
                        self.assertEqual(normalise(a, ra['solutions']), normalise(b, rb['solutions']))


if __name__ == '__main__':
    unittest.main()
