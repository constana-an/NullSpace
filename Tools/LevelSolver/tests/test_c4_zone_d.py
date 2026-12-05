"""Zone D of Level_C4_School (Documentation/GDD/c4/zones/Zone_D_v0.2.md): the shaft's 2F / 1F landings hang on its
ceiling; CONNECT the reachable red side door to the landing's door, seen through the shaft's north window.

Pins the layout, the physical pairing rule (every shaft door on a wall shared with a landing has a matching opening),
gaze (with gravity-aware eye points, c4_school/gravity_gaze.py), the main solution, necessity, the wrong first idea,
zero dead states (also after re-entering from any landing) and seamless main traversals."""
import copy
from collections import deque
from pathlib import Path
import sys
import unittest

import numpy as np

SOLVER = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(SOLVER))
import gen_c4_school as GEN  # noqa: E402
import physical_model as PM  # noqa: E402
from beam_model import gravity_compatible  # noqa: E402
from c4_school import gravity_gaze  # noqa: E402
from solve import Level, analyze  # noqa: E402

SHAFT_DOORS = {'Socket_SHAFT_q3': ('North', 'Fixed'), 'Socket_SHAFT_q4': ('North', 'Fixed'),
               'Socket_SHAFT_q5': ('North', 'Fixed'), 'Socket_SHAFT_r1': ('South', 'Reconfigurable'),
               'Socket_SHAFT_r2': ('South', 'Reconfigurable'), 'Socket_SHAFT_c1': ('East', 'Reconfigurable'),
               'Socket_SHAFT_c2': ('East', 'Reconfigurable'),
               'Socket_SHAFT_6': ('Ceiling', 'Fixed')}     # the far end: onto the sixth floor (zone R, impossible spaces #12)


def scope(goal):
    return dict(zone='D', goal=goal, exits=[], powered=[], unpowered=[], assume_links=[], assume_cuts=[],
                assume_beams=[], goal_poses=[], goal_light=[])


def without_landing_windows(level):
    d = copy.deepcopy(level)
    for r in d['rooms']:
        if r['roomId'] in ('Room_SHAFT', 'Room_Q1', 'Room_Q2'):
            r['windows'] = [w for w in r.get('windows', []) if w['wall'] not in ('North', 'South')]
    return d


class ZoneDTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.level, _ = GEN.build()
        gravity_gaze.patch()
        cls.model = PM.LevelModel(cls.level)
        cls.results = {g: analyze(Level(cls.level, zone_scope=scope(g), zone_reset=True), max_solutions=None)
                       for g in ('Room_Q1', 'Room_Q2')}

    @classmethod
    def tearDownClass(cls):
        gravity_gaze.unpatch()

    # ---------------- layout
    def test_doors_kinds_and_initial_links(self):
        rooms = {r['roomId']: r for r in self.level['rooms']}
        shaft = {d['socketId']: (d['wall'], d['kind']) for d in rooms['Room_SHAFT']['doors']}
        self.assertEqual(shaft, SHAFT_DOORS)
        for k in (1, 2):
            q = {d['socketId']: (d['wall'], d['kind']) for d in rooms[f'Room_Q{k}']['doors']}
            self.assertEqual(q, {f'Socket_Q{k}_r': ('North', 'Reconfigurable'), f'Socket_Q{k}_e': ('East', 'Fixed')})
        links = {frozenset((c['a'], c['b'])) for c in self.level['connections']}
        for k in (1, 2):
            self.assertIn(frozenset((f'Socket_SHAFT_c{k}', f'Socket_Q{k}_r')), links)
            self.assertFalse(any(f'Socket_SHAFT_r{k}' in c for c in links), 'the side doors start sealed')
        for k in (3, 4, 5):
            self.assertIn(frozenset((f'Socket_SHAFT_q{k}', f'Socket_Q{k}_s')), links)

    def test_door_classes_in_the_sideways_shaft(self):
        cls = {sid: (self.model.doors[sid].door_class(), self.model.doors[sid].departable())
               for sid in SHAFT_DOORS}
        for sid, (c, dep) in cls.items():
            if '_c' in sid:
                self.assertEqual((c, dep), ('CeilingHatch', False), sid)
            else:
                self.assertEqual((c, dep), ('LowWall', True), sid)
        for k in (1, 2):
            self.assertEqual(self.model.doors[f'Socket_Q{k}_r'].door_class(), 'LowWall')

    def test_side_doors_have_a_0_2_m_sill_and_walking_along_the_shaft_is_level(self):
        sh = self.model.by_id['Room_SHAFT']
        floor_x = sh.pos[0] - sh.size[0] / 2
        for sid in ('Socket_SHAFT_q3', 'Socket_SHAFT_q4', 'Socket_SHAFT_q5', 'Socket_SHAFT_r1', 'Socket_SHAFT_r2'):
            fr = self.model.doors[sid].frame()
            self.assertTrue(np.allclose(fr['up'], [1, 0, 0]), sid)
            self.assertAlmostEqual(fr['center'][0] - 1.1 - floor_x, 0.2, places=6, msg=sid)
        self.assertTrue(np.allclose(sh.gravity, [-1, 0, 0]))        # long axis y is perpendicular to gravity

    def test_physical_pairing_of_doors_on_shared_walls(self):
        """A portal door in a wall that touches another room needs a matching opening on the other side (else the
        player's capsule hits the neighbour's wall before crossing the door plane). Red doors that link elsewhere must
        sit on exterior walls or on the ceiling (never walked through)."""
        boxes = {r.rid: r.outer_bounds() for r in self.model.rooms}

        def neighbour(sid):
            fr = self.model.doors[sid].frame()
            c, n = fr['center'], fr['normal']
            probe = c + n * 0.25                                   # just behind the wall, in the neighbour's wall
            return [rid for rid, (lo, hi) in boxes.items() if rid != self.model.doors[sid].room.rid
                    and np.all(probe > lo - 1e-6) and np.all(probe < hi + 1e-6)]
        for k in (3, 4, 5):
            self.assertEqual(neighbour(f'Socket_SHAFT_q{k}'), [f'Room_Q{k}'])
            a, b = self.model.doors[f'Socket_SHAFT_q{k}'].frame(), self.model.doors[f'Socket_Q{k}_s'].frame()
            # clear overlap of the two openings, projected on the wall plane (x, y): at least 2.0 x 2.0
            ax0, ax1 = a['center'][0] - 1.1, a['center'][0] + 1.1
            bx0, bx1 = b['center'][0] - 1.1, b['center'][0] + 1.1
            ay0, ay1 = a['center'][1] - 1.1, a['center'][1] + 1.1
            by0, by1 = b['center'][1] - 1.1, b['center'][1] + 1.1
            self.assertGreaterEqual(min(ax1, bx1) - max(ax0, bx0), 2.0)
            self.assertGreaterEqual(min(ay1, by1) - max(ay0, by0), 2.0)
        for k in (1, 2):
            self.assertEqual(neighbour(f'Socket_SHAFT_r{k}'), [], 'shaft south wall is an exterior wall')
            self.assertEqual(neighbour(f'Socket_Q{k}_r'), [], 'landing north wall is an exterior wall')

    # ---------------- gaze
    def test_landing_doors_are_seen_through_the_shaft_window_from_their_storey(self):
        sh = self.model.by_id['Room_SHAFT']
        eyes = sh.eye_points(False)
        self.assertTrue(np.allclose(eyes[:, 0], -8.5 + PM.EYE), 'eyes stand on the west wall')
        for k, (lo, hi) in ((1, (0.0, 3.5)), (2, (4.0, 7.5))):
            door = self.model.doors[f'Socket_Q{k}_r']
            tg, fr = self.model.target_points(door, False)
            band = [e for e in eyes if lo <= e[1] <= hi]
            seen = 0
            for e in band:
                v = tg - e
                dvec = v / np.linalg.norm(v, axis=1)[:, None]
                t = ((fr['center'] - e) @ fr['normal']) / (dvec @ fr['normal'])
                s, m, g = self.model.ray_hits(np.repeat(e[None], len(tg), 0), dvec, t - fr['thickness'] - 0.05)
                seen += bool((g & ~s & ~m).any())
            self.assertGreaterEqual(seen / len(band), 0.9, f'Q{k}_r from the {k}F stretch of the shaft')
        for rid in ('Room_Q3', 'Room_Q4', 'Room_Q5'):
            for k in (1, 2):
                self.assertFalse(self.model.visible(self.model.by_id[rid], self.model.doors[f'Socket_Q{k}_r'], True))

    # ---------------- solver
    def test_main_solution_and_zero_dead_states(self):
        for goal, r in self.results.items():
            with self.subTest(goal):
                k = goal[-1]
                self.assertTrue(r['solvable'])
                self.assertEqual(r['shortest_length'], 3)
                self.assertEqual(sorted(' | '.join(s) for s in r['solutions']),
                                 [f'traverse Q4_s->SHAFT_q4 | connect SHAFT_r{j} Q{k}_r | traverse SHAFT_r{j}->Q{k}_r'
                                  for j in (1, 2)])
                self.assertEqual(r['dead_state_count'], 0)
                self.assertEqual(r['dead_without_zone_reset_count'], 0)
                self.assertEqual([f['flags'] for f in r['manual_review']], [[], []], 'seamless: no gravity-first')
                # the 1F / 2F landing doors and Q5's north door are powered by zone S (the sixth floor's sunny twin)
                self.assertEqual(r['warnings'], ["zone D: sockets powered from outside the zone and not named by --assume "
                                                 "are treated as unpowered: ['Socket_Q1_e', 'Socket_Q2_e', 'Socket_Q5_n']"])

    def test_necessity(self):
        for goal in ('Room_Q1', 'Room_Q2'):
            k = goal[-1]
            lvl = Level(self.level, zone_scope=scope(goal), zone_reset=True)
            for spec in ('connect', f'connect:Q{k}_r'):
                with self.subTest(goal=goal, forbid=spec):
                    self.assertFalse(analyze(lvl, 0, forbid=spec)['solvable'])
            with self.subTest(goal=goal, forbid='the windows'):
                lvl2 = Level(without_landing_windows(self.level), zone_scope=scope(goal), zone_reset=True)
                self.assertFalse(analyze(lvl2, 0)['solvable'])
            with self.subTest(goal=goal, forbid='the ceiling doors'):     # decor + wrong idea, not part of a solution
                self.assertTrue(analyze(lvl, 0, forbid=f'traverse:SHAFT_c{k}')['solvable'])

    def test_wrong_first_idea_loops_back_into_the_shaft(self):
        lvl = Level(self.level, zone_scope=scope('Room_Q2'))
        s = next(ns for mv, ns in lvl.moves(lvl.initial()) if mv[0] == 'traverse')
        w = next(ns for mv, ns in lvl.moves(s) if mv[0] == 'connect' and set(mv[1:]) == {'Socket_SHAFT_r2',
                                                                                          'Socket_SHAFT_c2'})
        back = dict(lvl.moves(w))[('traverse', 'Socket_SHAFT_r2', 'Socket_SHAFT_c2')]
        self.assertEqual(back.room, 'Room_SHAFT')
        self.assertIn(('connect', 'Socket_SHAFT_r2', 'Socket_Q2_r'), dict(lvl.moves(back)))

    def test_which_traversals_are_seamless(self):
        """Gravity-compatible (seamless) vs gravity-first (veil) for every pair that can ever be linked and walked."""
        doors = self.model.doors

        def compat(a, b):
            return gravity_compatible(doors[a].frame(), doors[b].frame(), doors[a].room.gravity, doors[b].room.gravity)
        seamless = [('Socket_SHAFT_q3', 'Socket_Q3_s'), ('Socket_SHAFT_q4', 'Socket_Q4_s'),
                    ('Socket_SHAFT_q5', 'Socket_Q5_s'), ('Socket_SHAFT_r1', 'Socket_Q1_r'),
                    ('Socket_SHAFT_r2', 'Socket_Q2_r'), ('Socket_SHAFT_r1', 'Socket_Q2_r'),
                    ('Socket_SHAFT_r1', 'Socket_SHAFT_r2'), ('Socket_Q1_r', 'Socket_Q2_r')]
        veil = [('Socket_SHAFT_r2', 'Socket_SHAFT_c2'), ('Socket_Q2_r', 'Socket_SHAFT_c2'),
                ('Socket_Q1_r', 'Socket_SHAFT_c1')]
        for a, b in seamless:
            self.assertTrue(compat(a, b) and compat(b, a), (a, b))
        for a, b in veil:
            self.assertFalse(compat(a, b), (a, b))

    def test_reentry_from_any_landing_never_strands(self):
        """Leaving zone D and coming back through any landing (Q1-Q5) with whatever zone-D links were left: Q1 and Q2
        stay reachable (multi-source search over every reachable state with the player moved to each landing)."""
        for goal in ('Room_Q1', 'Room_Q2'):
            lvl = Level(self.level, zone_scope=scope(goal))
            seen, q = {lvl.initial()}, deque([lvl.initial()])
            while q:
                s = q.popleft()
                if s.room != goal:
                    for _, ns in lvl.moves(s):
                        if ns not in seen:
                            seen.add(ns), q.append(ns)
            starts = {lvl.enter(s._replace(room=f'Room_Q{k}')) for s in seen for k in range(1, 6)}
            allst, q = seen | starts, deque(starts - seen)
            while q:
                s = q.popleft()
                if s.room != goal:
                    for _, ns in lvl.moves(s):
                        if ns not in allst:
                            allst.add(ns), q.append(ns)
            succ = {s: [ns for _, ns in lvl.moves(s)] for s in allst if s.room != goal}
            good = {s for s in allst if s.room == goal}
            grew = True
            while grew:
                before = len(good)
                good |= {s for s, ns in succ.items() if any(n in good for n in ns)}
                grew = len(good) > before
            self.assertEqual(len(allst - good), 0, goal)


if __name__ == '__main__':
    unittest.main()
