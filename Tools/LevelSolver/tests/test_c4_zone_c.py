"""Zone C (Level_C4_School, lecture theatre cube, "穿针"): main solution, necessity, dead ends (abstract and with the
capsule-vs-neighbour-wall rule), per-pose door table, tracer rows. Design: Documentation/GDD/c4/zones/Zone_C_v0.2.md.
Built in memory from gen_c4_school.build(). The front door's G1 half is an interface request (zone_c.G1_DOOR /
CROSS_LINK): if the generator does not add it yet, the test adds it exactly as specified."""
import collections
import sys
import unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(HERE))

import gen_c4_school as GEN  # noqa: E402
import physical_model as pm  # noqa: E402
from c4_school import zone_c as C  # noqa: E402
from c4_school.common import door  # noqa: E402
from pose24 import turn, initial  # noqa: E402
from solve import Level, analyze  # noqa: E402

ENTRY_C = '@27.9874,7.7752,1.4249'       # trace_c4_school.py "zone entry points" (unchanged trunk)
U, F = 'Socket_LT_u', 'Socket_LT_f'


def build_level():
    level, _ = GEN.build()
    rooms = {r['roomId']: r for r in level['rooms']}
    sockets = {d['socketId'] for r in level['rooms'] for d in r['doors']}
    g = dict(C.G1_DOOR)
    if g['socketId'] not in sockets:                       # interface request not merged into the generator yet
        room = 'Room_' + g.pop('room')
        rooms[room]['doors'].append(door(g.pop('socketId'), g.pop('wall'), g.pop('offset'), g.pop('kind'), **g))
        level['connections'].append({'a': C.CROSS_LINK[0], 'b': C.CROSS_LINK[1]})
    return level


LEVEL = build_level()

# Faces a departing capsule can actually leave through (zone doc §4): the cube's west face (0.5 m gap to 103 / 203)
# and its floor (ground below). The north face is 0.25 m from G1 / G2 (only an aligned gallery door opens it: F in
# pose 0), the south face touches LT1 / LT2, the east face touches the lobby, the top touches 304.
CLEAR_FACES = {(-1, 0, 0), (0, -1, 0)}


def face(frame):
    return tuple(int(round(v)) for v in frame['normal'])


def physically_clear(d, pose):
    if d.door_class(pose) not in ('LowWall', 'FloorHatch'):
        return False
    return face(d.frame(pose)) in CLEAR_FACES or (d.sid == F and pose == 0)


def zone_level(physical=False, **goal):
    scope = dict(zone='C', exits=[], powered=[], unpowered=[], assume_beams=[ENTRY_C])
    scope.update(goal)
    lv = Level(LEVEL, zone_scope=scope, zone_reset=True)
    if physical:
        plain = lv.traversable
        cube = lv.room_index['Room_LT']

        def traversable(state, a, b, *args, **kw):
            d = lv.doors[a]
            if d.room.rid == 'Room_LT' and not physically_clear(d, state.poses[cube]):
                return False
            return plain(state, a, b, *args, **kw)
        lv.traversable = traversable
    return lv


GOAL = dict(goal_poses=['LT:0'], exits=[F])


class ZoneCSolverTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.lv = zone_level(**GOAL)

    def test_start_pose_needs_both_axes(self):
        pose = initial({'allowedAxes': ['X', 'Z'], 'initialTurns': C.INITIAL_TURNS})
        self.assertEqual(pose, 20)
        orbit = {0}
        for axis in 'XZ':
            p = 0
            for _ in range(4):
                p = turn(p, axis, 1)
                orbit.add(p)
        self.assertNotIn(pose, orbit)

    def test_main_solution(self):
        r = analyze(self.lv, max_solutions=5)
        self.assertTrue(r['solvable'])
        self.assertEqual(r['shortest_length'], 4)
        self.assertEqual(r['shortest_solution_count'], 1)
        self.assertEqual(' | '.join(r['solutions'][0]),
                         'traverse G2_lt->LT_u | rotate LT Z- | rotate LT X+ | traverse LT_f->G1_lt')

    def test_zero_dead_states(self):
        # Until 2026-11-15 zone mode also offered zone L's reset while the player stood in G1 (outside the scope, after
        # leaving through F without the goal pose): it landed in the lobby, outside the model, and counted 88 artefact
        # dead states, all in Room_LOBBY (820 states, 0 dead without it). solve.py now offers only the scoped zone's
        # reset; the 820 states below are the same set, and `zone-reset:L` is no longer a move at all.
        for physical in (False, True):
            with self.subTest(physical=physical):
                r = analyze(zone_level(physical, **GOAL), max_solutions=0)
                self.assertTrue(r['solvable'])
                if not physical:
                    self.assertEqual(r['states'], 820)
                self.assertEqual(r['shortest_length'], 4)
                self.assertEqual(r['dead_state_count'], 0)
                self.assertEqual(r['dead_without_zone_reset_count'], 0)

    def test_light_goal_equivalent(self):
        r = analyze(zone_level(goal_light=['Sensor_LOBBY'], exits=[F]), max_solutions=0)
        self.assertEqual(r['shortest_length'], 4)
        r = analyze(zone_level(goal_light=['Sensor_LOBBY']), max_solutions=0)
        self.assertEqual(r['shortest_length'], 3)          # light threads already from inside the cube

    def test_necessity(self):
        for spec in ('rotate', 'rotate:LT:X', 'rotate:LT:Z', 'traverse:LT_f'):
            with self.subTest(spec):
                self.assertFalse(analyze(self.lv, max_solutions=0, forbid=spec)['solvable'], spec)

    def test_rear_door_cannot_finish(self):
        # pose 0 and back in G2 inside the zone: impossible (U is 4.1 m up the north wall in pose 0)
        r = analyze(zone_level(goal='Room_G2', goal_poses=['LT:0']), max_solutions=0)
        self.assertFalse(r['solvable'])


class ZoneCPoseTableTests(unittest.TestCase):
    """Per-pose usability of the two doors (zone doc §4 table)."""

    @classmethod
    def setUpClass(cls):
        m = pm.LevelModel(LEVEL)
        cls.doors = {d.sid: d for d in m.by_id['Room_LT'].doors}

    def usable(self, sid):
        return {p for p in range(24) if physically_clear(self.doors[sid], p)}

    def test_table(self):
        self.assertEqual(self.usable(F), {0, 1, 5, 9, 14, 17, 23})
        self.assertEqual(self.usable(U), {1, 5, 9, 14, 20})
        self.assertEqual(self.doors[U].door_class(0), 'HighWall')
        self.assertEqual(self.doors[F].door_class(0), 'LowWall')

    def test_every_pose_reaches_a_usable_door(self):
        # from any pose, a rotation sequence of at most 2 turns makes U usable (way back to G2) and F usable
        for sid in (U, F):
            good = self.usable(sid)
            for p in range(24):
                dist = {p: 0}
                q = collections.deque([p])
                while q:
                    x = q.popleft()
                    for axis in 'XZ':
                        for s in (1, -1):
                            n = turn(x, axis, s)
                            if n not in dist:
                                dist[n] = dist[x] + 1
                                q.append(n)
                self.assertLessEqual(min(dist[g] for g in good), 2, (sid, p))


class ZoneCTracerTests(unittest.TestCase):
    def test_threading_unique_and_start_dark(self):
        import json
        import tempfile
        import trace_c4_school as TR
        with tempfile.NamedTemporaryFile('w', suffix='.json', delete=False) as fh:
            json.dump(LEVEL, fh)
        t = TR.Trunk(fh.name)
        mods = TR.c4_school.load_all()
        poses, links, cuts, boxes = t.solved_state(mods)
        i = t.index['Room_LT']
        lit = []
        for p in range(24):
            ps = list(poses)
            ps[i] = p
            emitting, traces, _ = t.run(tuple(ps), links, cuts, boxes)
            self.assertEqual(sorted(emitting), ['Sky_502'], p)
            if traces['Sky_502'].lit_sensor:
                lit.append(p)
        self.assertEqual(lit, [0])
        row = t.zone_row(mods, 'C')          # zone C as authored (pose 20), A / B / E solved: light stays out
        self.assertTrue(row['ok'])
        self.assertIsNone(row['lit'])

if __name__ == '__main__':
    unittest.main()
