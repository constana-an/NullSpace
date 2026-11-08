"""Runtime mirrors and source-backed fixtures; run with unittest discovery."""
import json
from pathlib import Path
import pickle
import subprocess
import sys
import tempfile
import unittest
import numpy as np

SOLVER = Path(__file__).resolve().parents[1]
ROOT = SOLVER.parents[1]
DATA = ROOT / 'Assets/_Project/Data/Levels'
sys.path.insert(0, str(SOLVER))
from pose24 import ALL24, initial, turn
from physical_model import Room, LevelModel, NORMAL
from beam_model import BeamWorld, Sensor, aperture_admits, trace, gravity_compatible, rigid_rotation
from solve import Level, analyze, pair, parse_forbid
from solver_analysis import TooManyStates, analyze as old_analyze


def door(sid, wall='North', kind='Fixed', **extra):
    return dict(socketId=sid, wall=wall, kind=kind, **extra)


def room(rid, doors=(), x=0, **extra):
    return dict(roomId=rid, position=[x, 0, 0], size=[8, 4, 8], ceiling=True, doors=list(doors), **extra)


def layout(rooms, connections=(), **extra):
    return dict(levelId='test', playerSpawn={'position': [0, 0, 0]}, rooms=rooms,
                goal={'roomId': rooms[-1]['roomId']}, connections=[dict(a=a, b=b) for a, b in connections], **extra)


def frame(x, normal):
    n = np.array(normal, float)
    u = np.array([0., 1., 0.])
    return dict(center=np.array([x, 0., 0.]), normal=n, up=u, right=np.cross(u, n), w=2.2, h=2.2, thickness=.25)


def step(level, state, move):
    return next(ns for mv, ns in level.moves(state) if mv == move)


class PoseTests(unittest.TestCase):
    def test_runtime_numbering(self):
        self.assertEqual(len(ALL24), 24)
        self.assertEqual(len({tuple(m.flat) for m in ALL24}), 24)
        np.testing.assert_array_equal(ALL24[0], np.eye(3))
        self.assertEqual(turn(0, 'X'), 1)
        self.assertEqual(turn(turn(0, 'X'), 'Z'), 6)
        np.testing.assert_array_equal(ALL24[1] @ [0, 1, 0], [0, 0, 1])

    def test_group_action(self):
        for pose, matrix in enumerate(ALL24):
            self.assertEqual(round(np.linalg.det(matrix)), 1)
            for axis in 'XYZ':
                q = pose
                for _ in range(4):
                    q = turn(q, axis)
                self.assertEqual(q, pose)
                self.assertEqual(turn(turn(pose, axis, 1), axis, -1), pose)

    def test_initial_turns(self):
        self.assertEqual(initial({'allowedAxes': ['X', 'Z'], 'initialTurns': ['X+', 'Z+']}), 6)
        self.assertEqual(initial({'allowedAxes': ['X'], 'initialQuarterTurns': -1}), turn(0, 'X', -1))
        with self.assertRaises(ValueError):
            initial({'allowedAxes': ['X'], 'initialQuarterTurns': 1, 'initialTurns': ['X+']})

    def test_dual_axis_door_table(self):
        model = LevelModel(str(DATA / 'Sandbox_DualAxis_01.json'))
        d = model.doors['Socket_B_02']
        for pose, category, center in ((0, 'HighWall', [-2.75, 4, 4.125]),
                                       (1, 'FloorHatch', [-2.75, -.125, 0]),
                                       (6, 'LowWall', [4.125, 1.25, 0])):
            self.assertEqual(d.door_class(pose), category)
            np.testing.assert_allclose(d.frame(pose)['center'], center, atol=1e-10)

    def test_all_pose_classes_and_gravity(self):
        r = Room(dict(room('R', [door('d', elevation=2.9, offset=-2.75)], rotation={'allowedAxes': ['X', 'Z']}), size=[8, 8, 8]))
        d = r.doors[0]
        classes = set()
        for pose in range(24):
            fr = d.frame(pose)
            n = ALL24[pose] @ np.array(NORMAL['North'])
            if n[1] < 0:
                expected = 'FloorHatch'
            elif n[1] > 0:
                expected = 'CeilingHatch'
            else:
                sill = fr['center'][1] - 1.1
                expected = 'LowWall' if sill <= 1 else 'HighWall'
            self.assertEqual(d.door_class(pose), expected)
            classes.add(expected)
        self.assertEqual(len(classes), 4)
        side = Room(room('S', [door('d', 'East')], gravity=[1, 0, 0]))
        self.assertEqual(side.doors[0].door_class(), 'FloorHatch')
        self.assertAlmostEqual(side.floor_point()[0], 4)


class GeometryTests(unittest.TestCase):
    def test_rotated_collision_uses_pivot(self):
        r = Room(dict(room('R', [door('d')], rotation={'allowedAxes': ['X']}), size=[8, 8, 8]))
        base, rotated = r.boxes(0), r.boxes(1)
        self.assertEqual(len(base), len(rotated))
        for old, new in zip(base, rotated):
            c, h = (old[2] + old[3]) / 2, (old[3] - old[2]) / 2
            expected = r.pos + r.pivot + ALL24[1] @ (c - r.pos - r.pivot)
            np.testing.assert_allclose((new[2] + new[3]) / 2, expected)
            np.testing.assert_allclose((new[3] - new[2]) / 2, np.abs(ALL24[1]) @ h)
        for _, name, lo, hi, _ in base:
            if name in ('jamb', 'head'):
                self.assertAlmostEqual(hi[2] - lo[2], r.t)

    def test_cut_and_fold_collision(self):
        for kind, thickness in (('Cut', .25), ('Fold', .05)):
            r = Room(room('A', [door('d', kind=kind)]))
            panel = next(b for b in r.boxes() if b[4] == 'd')
            self.assertAlmostEqual(panel[3][0] - panel[2][0], 2.2)
            self.assertAlmostEqual(panel[3][2] - panel[2][2], thickness)
            self.assertFalse(any(b[1] in ('jamb', 'head') for b in r.boxes()))

    def test_block_and_tray_colliders(self):
        r = Room(room('R', fixtures=[dict(id='b', type='Block', center=[0, 1, 0], size=[1, 2, 3]),
                                    dict(id='t', type='Tray', face='North', center=[1.5, 2, 0])]))
        boxes = r.fixture_boxes()
        self.assertEqual(len(boxes), 5)
        np.testing.assert_allclose(boxes[0][2], [-.5, 0, -1.5])
        for b in boxes[1:]:
            self.assertAlmostEqual(b[2][2], 3.4)
            self.assertAlmostEqual(b[3][2], 4)


class BeamTests(unittest.TestCase):
    def test_blocker_glass_and_player_filter(self):
        sensor = Sensor('s', np.array([3., 0, 0]), np.array([-1., 0, 0]))
        box = ('solid', 'crate', np.array([1., -.5, -.5]), np.array([2., .5, .5]), None)
        self.assertIsNone(trace([0, 0, 0], [1, 0, 0], BeamWorld([box], sensors=[sensor])).lit_sensor)
        for kind in ('glass', 'player'):
            filtered = (kind, *box[1:])
            self.assertEqual(trace([0, 0, 0], [1, 0, 0], BeamWorld([filtered], sensors=[sensor])).lit_sensor, 's')

    def test_connected_hops_and_fifth_refused(self):
        for count, expected in ((1, 's'), (4, 's'), (5, None)):
            frames, partners, membranes = {}, {}, []
            for i in range(count):
                a, b = f'a{i}', f'b{i}'
                frames[a], frames[b] = frame(i * 10 + 1, [1, 0, 0]), frame((i + 1) * 10, [-1, 0, 0])
                partners.update({a: b, b: a})
                for sid in (a, b):
                    c = frames[sid]['center']
                    membranes.append(('membrane', sid, c - [.025, 1.1, 1.1], c + [.025, 1.1, 1.1], sid))
            sensor = Sensor('s', np.array([count * 10 + 1., 0, 0]), np.array([-1., 0, 0]))
            world = BeamWorld(membranes, frames, partners, [sensor])
            result = trace([0, 0, 0], [1, 0, 0], world)
            self.assertEqual(result.lit_sensor, expected)
            self.assertEqual(result.hops, min(count, 4))
            self.assertEqual(len(result.segments), min(count, 4) + 1)
        self.assertIsNone(trace([0, 0, 0], [1, 0, 0], BeamWorld(membranes, frames, {}, [sensor])).lit_sensor)

    def test_physical_cut_keeps_ray_direction(self):
        frames = {'a': frame(1, [1, 0, 0]), 'b': frame(1.25, [-1, 0, 0])}
        world = BeamWorld(doors=frames, partners={'a': 'b', 'b': 'a'}, physical=['a', 'b'])
        p, d = world.pass_door('a', np.array([1., 0, 0]), np.array([1., 0, 0]))
        np.testing.assert_allclose(p, [1.001, 0, 0])
        np.testing.assert_array_equal(d, [1, 0, 0])

    def test_sensor_facing_length_and_sun_threshold(self):
        sensor = Sensor('s', np.array([3., 0, 0]), np.array([1., 0, 0]))
        self.assertIsNone(trace([0, 0, 0], [1, 0, 0], BeamWorld(sensors=[sensor])).lit_sensor)
        sensor = Sensor('far', np.array([61., 0, 0]), np.array([-1., 0, 0]))
        self.assertIsNone(trace([0, 0, 0], [1, 0, 0], BeamWorld(sensors=[sensor])).lit_sensor)
        self.assertTrue(aperture_admits([0, 1, 0], [.35, -1, .2]))
        self.assertFalse(aperture_admits([0, -1, 0], [0, -1, 0]))
        self.assertFalse(aperture_admits([1, 0, 0], [0, -1, 0]))

    def test_door_rigid_map_and_gravity(self):
        a, b = frame(1, [1, 0, 0]), frame(10, [-1, 0, 0])
        np.testing.assert_allclose(rigid_rotation(a, b), np.eye(3))
        self.assertTrue(gravity_compatible(a, b, [0, -1, 0], [0, -1, 0]))
        self.assertFalse(gravity_compatible(a, b, [0, -1, 0], [0, 0, -1]))


class RulesTests(unittest.TestCase):
    def test_fold_same_room_replace_before_fifo_and_limit(self):
        ds = [door(f'A{i}', kind='Fold', discovered=True) for i in range(6)]
        l = Level(layout([room('A', ds), room('G', x=20)], [('A0', 'A1'), ('A2', 'A3')], maxActiveFolds=2, abilities={'fold': True}))
        s = l.initial()
        replaced = step(l, s, ('fold', 'A0', 'A2'))
        self.assertEqual(replaced.folds, (pair('A0', 'A2'),))
        added = step(l, s, ('fold', 'A4', 'A5'))
        self.assertEqual(added.folds, (pair('A2', 'A3'), pair('A4', 'A5')))
        self.assertFalse(any(m[0] == 'fold' and m[1] == m[2] for m, _ in l.moves(s)))
        self.assertFalse(any(m[0] == 'connect' for m, _ in l.moves(s)))

    def test_connect_type_enabled_fixed_partner_and_discovery(self):
        l = Level(layout([room('A', [door('a', kind='Reconfigurable'), door('f')]),
                          room('G', [door('b', kind='Reconfigurable', discovered=True),
                                     door('c', kind='Reconfigurable', discovered=True, type='Other'),
                                     door('d', kind='Reconfigurable', discovered=True, enabled=False),
                                     door('e', kind='Reconfigurable')], x=20)], [('a', 'f')]))
        s = l.initial()
        self.assertFalse(any(m[0] == 'connect' for m, _ in l.moves(s)))
        s = s._replace(links=frozenset())
        self.assertEqual([m for m, _ in l.moves(s) if m[0] == 'connect'], [('connect', 'a', 'b')])

    def test_power_overrides_authored_true_and_sources_or(self):
        a = room('A', [door('a')], fixtures=[dict(id='sensor', type='Sensor', face='Floor', center=[0, 0, 0], powers=['a']),
                                           dict(id='tray', type='Tray', face='Floor', center=[2, 0, 0], plate=dict(id='p', powers=['a']))])
        raw = layout([a, room('G', [door('g', 'South')], x=20)], [('a', 'g')], objects=[dict(id='b', roomId='A', position=[0, 0, 0], size=1)])
        sidecar = {'boxSpots': {'b': {'start': 'off', 'spots': {'off': {'room': 'A', 'center': [0, .5, 0]},
                                                                  'on': {'room': 'A', 'center': [2, .5, 0], 'plates': ['p']}}}}}
        l = Level(raw, sidecar)
        s = l.initial()
        self.assertNotIn('a', l.powered(s))
        self.assertIn('a', l.powered(s._replace(boxes=('on',))))
        self.assertIn('g', l.powered(s))
        l.has_beams = True
        l.beams.lit = lambda *args: frozenset(['sensor'])
        l.power_cache.clear()
        self.assertIn('a', l.powered(s))  # Sensor alone, with the plate off.

    def test_both_ends_power_pass_rules_and_fixture_exit_block(self):
        raw = layout([room('A', [door('a')]), room('G', [door('g', 'South', powered=False)], x=20)], [('a', 'g')])
        l = Level(raw)
        self.assertFalse(l.traversable(l.initial(), 'a', 'g'))
        raw['rooms'][1]['doors'][0]['powered'] = True
        raw['rooms'][1]['doors'][0]['passes'] = 'ObjectOnly'
        l = Level(raw)
        self.assertFalse(l.traversable(l.initial(), 'a', 'g'))
        self.assertTrue(l.traversable(l.initial(), 'a', 'g', 'object', 1))
        raw['rooms'][1]['doors'][0]['passes'] = 'Both'
        raw['rooms'][1]['fixtures'] = [dict(id='block', type='Block', center=[0, 1, -3.5], size=[2, 2, 1])]
        l = Level(raw)
        self.assertFalse(l.traversable(l.initial(), 'a', 'g'))

    def test_box_local_and_carry(self):
        raw = layout([room('A', [door('a')]), room('G', [door('g', 'South')], x=20)], [('a', 'g')],
                     objectTraversal=True, objects=[dict(id='b', roomId='A', position=[0, 0, 0], size=1)])
        sidecar = {'boxSpots': {'b': {'start': 's0', 'spots': {'s0': {'room': 'A', 'center': [0, .5, 0]},
                        's1': {'room': 'A', 'center': [1, .5, 0]}, 's2': {'room': 'G', 'center': [0, .5, 0]}}}}}
        l = Level(raw, sidecar)
        s = l.initial()
        moves = dict(l.moves(s))
        self.assertIn(('box', 'b', 's0', 's1'), moves)
        carry = moves[('box', 'b', 's0', 's2', 'a', 'g')]
        self.assertEqual(carry.room, 'G')
        self.assertEqual(carry.boxes, ('s2',))
        raw['rooms'][0]['doors'][0]['maxObjectSize'] = .5
        l = Level(raw, sidecar)
        self.assertFalse(any(len(m) == 6 and m[0] == 'box' for m, _ in l.moves(l.initial())))
        raw['objectTraversal'] = False
        l = Level(raw, sidecar)
        self.assertFalse(any(len(m) == 6 and m[0] == 'box' for m, _ in l.moves(l.initial())))

    def test_death_frontier_and_all_shortest(self):
        # Arrival-only trap burns the only source; its room has no departable door.
        raw = layout([room('A', [door('a', kind='Reconfigurable')]),
                      room('T', [door('t', kind='Reconfigurable', elevation=1.6, discovered=True)], x=20),
                      room('G', [door('g', 'South', kind='Reconfigurable', discovered=True)], x=40)])
        l = Level(raw)
        r = analyze(l)
        self.assertEqual(r['shortest_length'], 2)
        self.assertGreater(r['dead_state_count'], 0)
        self.assertTrue(any(row['move'] == 'traverse a->t' for row in r['death_frontier']))
        self.assertEqual(r['dead_state_count'], len(r['dead_states']))
        with self.assertRaises(TooManyStates):
            analyze(l, cap=1)

    def test_forbid_both_endpoints(self):
        l = Level(layout([room('A', [door('a', kind='Fold')]), room('G', [door('g', kind='Fold', discovered=True)], x=20)], abilities={'fold': True}))
        for spec in ('fold', 'fold:a', 'fold:g', 'fold:a:g'):
            self.assertTrue(parse_forbid(spec, l)(('fold', 'a', 'g')))
        with self.assertRaises(ValueError):
            parse_forbid('fold:missing', l)


class SandboxTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.levels = {name: Level(str(DATA / f'Sandbox_{name}_01.json')) for name in ('Fold', 'DualAxis', 'Beam', 'Cut')}
        cls.results = {name: analyze(level) for name, level in cls.levels.items()}

    def test_sandbox_shortest_lengths(self):
        for name, length in (('Fold', 4), ('DualAxis', 3), ('Beam', 4), ('Cut', 4)):
            with self.subTest(name=name):
                r = self.results[name]
                self.assertTrue(r['solvable'])
                self.assertEqual(r['shortest_length'], length)
                self.assertEqual(r['dead_state_count'], 0)
                self.assertFalse(r['solutions_truncated'])

    def test_dual_axis_shortcuts_and_limit(self):
        l = self.levels['DualAxis']
        self.assertEqual(self.results['DualAxis']['shortest_solution_count'], 2)
        self.assertEqual(analyze(l, forbid='rotate:B:Z')['shortest_length'], 3)
        limited = analyze(l, max_solutions=1)
        self.assertEqual(limited['shortest_solution_count'], 2)
        self.assertEqual(len(limited['solutions']), 1)
        self.assertTrue(limited['solutions_truncated'])

    def test_fold_flags_last_arrival_panel(self):
        r = self.results['Fold']
        self.assertTrue(any('last arrival panel' in f['reason'] for s in r['manual_review'] for f in s['flags']))
        self.assertTrue(any('fold B_02 C_01' in sol for sol in r['solutions']))

    def test_beam_pose_table_box_and_cache(self):
        l = self.levels['Beam']
        s = l.initial()
        for count in range(4):
            pose = initial({'allowedAxes': ['X'], 'initialQuarterTurns': count})
            poses = list(s.poses)
            poses[1] = pose
            lit = l.beams.lit(tuple(poses), l.edges(s), s.cuts, s.boxes)
            self.assertEqual(lit, frozenset(['A_Floor', 'D_Far'] + (['B_Pose'] if count == 1 else [])))
            self.assertEqual('Socket_B_02' in l.powered(s._replace(poses=tuple(poses))), count == 1)
        blocked = s._replace(boxes=('s1',))
        self.assertNotIn('A_Floor', l.beams.lit(blocked.poses, l.edges(blocked), blocked.cuts, blocked.boxes))
        self.assertNotIn('Socket_A_01', l.powered(blocked))
        self.assertIn('Socket_A_01', l.powered(s._replace(boxes=('s2',))))
        count = len(l.beams.cache)
        l.beams.lit(s.poses, l.edges(s), s.cuts, s.boxes)
        self.assertEqual(len(l.beams.cache), count)
        self.assertEqual(self.results['Beam']['solutions'][0], ['traverse A_01->B_01', 'rotate B X+', 'traverse B_02->C_01', 'traverse C_02->D_01'])

    def test_cut_irreversible_detour_and_forbid(self):
        l = self.levels['Cut']
        s = l.initial()
        s = step(l, s, ('cut', 'Socket_A_02'))
        edge = pair('Socket_A_02', 'Socket_D_01')
        s = step(l, s, ('traverse', 'Socket_A_02', 'Socket_D_01'))
        s = step(l, s, ('traverse', 'Socket_D_01', 'Socket_A_02'))
        self.assertIn(edge, s.cuts)
        self.assertFalse(any(m == ('cut', 'Socket_A_02') for m, _ in l.moves(s)))
        self.assertFalse(analyze(l, forbid='cut')['solvable'])
        self.assertFalse(analyze(l, forbid='cut:B_01')['solvable'])


class RegressionTests(unittest.TestCase):
    def test_existing_supported_levels(self):
        for prefix, expected in (('Level_01_', 1), ('Level_02_', 3), ('Level_03_', 4),
                                  ('Level_C1_B1_', 7), ('Level_C1_B2_', 8)):
            with self.subTest(level=prefix):
                path = next(DATA.glob(prefix + '*.json'))
                l = Level(str(path))
                result = analyze(l, max_solutions=1, cap=100000)
                self.assertEqual(result['shortest_length'], expected)
                if prefix != 'Level_02_':
                    table = {(rid, sid): ('visible' if sid in l.visible(rid, l.initial().poses) else 'hidden', None)
                             for rid in l.rooms for sid, d in l.doors.items() if d.room.rid != rid}
                    old, _ = l.physical.solver_level(l.start, l.goal, table, 'hidden')
                    self.assertEqual(old_analyze(old, show=False, max_solutions=1)['optimal'], expected)
                    if prefix == 'Level_C1_B1_':
                        with tempfile.TemporaryDirectory() as temp:
                            cache = Path(temp) / 'table.pickle'
                            cache.write_bytes(pickle.dumps(table))
                            p = subprocess.run([sys.executable, str(SOLVER / 'physical_model.py'), str(path), '--solve', '--table-cache', str(cache)], capture_output=True, text=True)
                            self.assertEqual(p.returncode, 0, p.stderr)
                            self.assertIn('shortest = 7 actions', p.stdout)

    @unittest.skip('Level_04 requires pose-dependent pushing paths, box settling and tray capture; no authored sidecar movement graph exists. Static box spots cannot preserve its three-rotation proof.')
    def test_level_04_physical_solution(self):
        pass

    @unittest.skip('Level_05 goal is a raised platform in the spawn-accessible room; reaching it needs recursive-fall speed and ballistic landing. Room-only state cannot represent it.')
    def test_level_05_physical_solution(self):
        pass

    def test_old_module_entrypoints(self):
        for module in ('connect_solver.py', 'solver_analysis.py'):
            p = subprocess.run([sys.executable, str(SOLVER / module)], capture_output=True, text=True)
            self.assertEqual(p.returncode, 0, p.stderr)

    def test_new_cli_exit_json_and_cap(self):
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp) / 'level.json'
            out = Path(temp) / 'out.json'
            raw = layout([room('A', [door('a', kind='Reconfigurable')]), room('G', [door('g', 'South', kind='Reconfigurable', discovered=True)], x=20)])
            path.write_text(json.dumps(raw))
            command = [sys.executable, str(SOLVER / 'solve.py'), str(path), '--json', str(out)]
            p = subprocess.run(command, capture_output=True, text=True)
            self.assertEqual(p.returncode, 0, p.stderr)
            result = json.loads(out.read_text())
            self.assertEqual(result['shortest_length'], 2)
            p = subprocess.run(command + ['--forbid', 'connect'], capture_output=True, text=True)
            self.assertEqual(p.returncode, 3, p.stderr)
            self.assertFalse(json.loads(out.read_text())['forbid_results']['connect']['solvable'])
            p = subprocess.run(command + ['--cap', '1'], capture_output=True, text=True)
            self.assertEqual(p.returncode, 2)
            result = json.loads(out.read_text())
            self.assertFalse(result['complete'])
            self.assertIsNone(result['solvable'])
            self.assertNotIn('dead_state_count', result)


if __name__ == '__main__':
    unittest.main()
