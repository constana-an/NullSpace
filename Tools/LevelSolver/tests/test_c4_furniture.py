"""Level_C4_School furniture (c4_school/furniture.py, Documentation/GDD/c4/Furniture_v0.1.md): placement rules, floor
walking, beam clearance in every traced light state, and the "stand on a desk" reach rules of the puzzle rooms."""
import json
from pathlib import Path
import sys
import unittest

import numpy as np

SOLVER = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(SOLVER))
import c4_school  # noqa: E402
import gen_c4_school as GEN  # noqa: E402
import trace_c4_school as TR  # noqa: E402
from c4_school import furniture as F  # noqa: E402
from c4_school.common import S, T  # noqa: E402

LEVEL = json.loads(GEN.LEVEL_PATH.read_text(encoding='utf-8'))
ROOMS = {r['roomId'][len('Room_'):]: r for r in LEVEL['rooms']}
JUMP, REACH, JUMP_RANGE = 1.1, 1.0, 3.5     # jump apex, highest top stood on from a surface, horizontal jump reach


def items(short):
    return [f for f in ROOMS[short].get('fixtures', []) if F.is_furniture(f['id'])]


def world_aabb(short, f):
    p = ROOMS[short]['position']
    (x0, x1), (y0, y1), (z0, z1) = F._aabb(f)
    return np.array([x0 + p['x'], y0 + p['y'], z0 + p['z']]), np.array([x1 + p['x'], y1 + p['y'], z1 + p['z']])


def seg_box_distance(a, b, lo, hi, step=0.02):
    n = max(2, int(np.linalg.norm(b - a) / step) + 1)
    pts = a + (b - a) * np.linspace(0, 1, n)[:, None]
    d = np.maximum(np.maximum(lo - pts, pts - hi), 0.0)
    return float(np.sqrt((d * d).sum(axis=1)).min())


def standable(short):
    """Furniture / block / box tops a player can stand on in the room (closure from the floor: a top <= reach of a
    surface already stood on, within JUMP_RANGE horizontally). Returns [(name, top, (x-range, z-range))]."""
    solids = [(n, b) for n, b in F.solid_aabbs(LEVEL, ROOMS[short])]
    stood = []
    changed = True
    while changed:
        changed = False
        for name, (bx, by, bz) in solids:
            if any(name == s[0] for s in stood):
                continue
            ok = by[1] <= REACH + 1e-9
            for _, top, (sx, sz) in stood:
                gap = np.hypot(max(sx[0] - bx[1], bx[0] - sx[1], 0), max(sz[0] - bz[1], bz[0] - sz[1], 0))
                ok = ok or (by[1] <= top + REACH + 1e-9 and gap <= JUMP_RANGE)
            if ok:
                stood.append((name, by[1], (bx, bz)))
                changed = True
    return stood


def opening_rect(room, d):
    """Room-local (x-range, z-range, height of the plane / sill) of a door, for the reach rules."""
    w = d.get('width', 2.2) / 2
    if d['wall'] == 'Ceiling':
        cx, cz = d.get('offset', 0.0), d.get('offsetZ', 0.0)
        return (cx - w, cx + w), (cz - w, cz + w), room['size']['y'] + T / 2
    x, z = F.frame(room, d['wall'], 0.0, 0.01, d.get('offset', 0.0) - w, d.get('offset', 0.0) + w)
    return x, z, d.get('elevation', 0.0)


class FurniturePlacementTests(unittest.TestCase):
    def test_generator_output_is_the_committed_json(self):
        level, _ = GEN.build()
        self.assertEqual(json.dumps(level, indent=2, ensure_ascii=False) + '\n',
                         GEN.LEVEL_PATH.read_text(encoding='utf-8'))

    def test_manifest_is_the_generator_output(self):
        self.assertEqual(json.dumps(F.manifest(LEVEL), indent=2, ensure_ascii=False) + '\n',
                         F.MANIFEST.read_text(encoding='utf-8'))

    def test_check_passes(self):
        self.assertEqual(F.check(LEVEL), [])

    def test_only_planned_rooms_have_furniture_and_never_rotatable_galleries_or_shaft(self):
        for short, r in ROOMS.items():
            if items(short):
                self.assertIn(short, F.PLANS, short)
                self.assertFalse(r.get('rotation'), short)
                self.assertFalse(short.startswith(('G', 'Q', 'T', 'SHAFT', 'LT', 'BR', 'N3G', 'LOBBY', 'GATE')), short)

    def test_furniture_has_no_look_and_known_prefixes(self):
        for short in ROOMS:
            for f in items(short):
                self.assertNotIn('look', f, f['id'])      # FixtureLayout.Looks is closed: the id prefix is the look
                look, room, tail = f['id'].split('_', 2)
                self.assertIn(look, F.LOOKS)
                self.assertEqual(room, short)
                self.assertIn(tail[0], 'NESW')
                along, h, _ = F.LOOKS[look]
                self.assertAlmostEqual(f['size']['y'], h, places=6)

    def test_counts(self):
        counts = {s: len(items(s)) for s in F.PLANS}
        for s in ('102', '103', '201', '202', '203', '301', '302', '303'):
            self.assertEqual(counts[s], 16, s)          # podium + lectern + 14 desks (the one by the door dropped)
        self.assertEqual(counts['501'], 12)              # spawn checkpoint keeps the front-south corner empty
        self.assertGreaterEqual(sum(counts.values()), 180)

    def test_mutated_room_drops_items_on_a_new_door(self):
        """Keep-outs follow the data: a door added where desks stand removes those desks (deterministically)."""
        room = json.loads(json.dumps(ROOMS['302']))
        room['fixtures'] = []
        room['doors'].append({'socketId': 'Socket_302_x', 'wall': 'East', 'kind': 'Fixed'})
        kept, dropped = F.place('302', room, [], None)
        self.assertTrue(any(d[3] == 'Socket_302_x' for d in dropped))
        self.assertTrue(all(f['center']['x'] + f['size']['x'] / 2 <= 4.0 - F.DOOR_DEPTH or
                            abs(f['center']['z']) - f['size']['z'] / 2 >= 1.1 + F.DOOR_SIDE for f in kept))


class FurnitureBeamTests(unittest.TestCase):
    """Every traced light state: no beam segment comes within BEAM_CLEARANCE of a furniture box."""

    @classmethod
    def setUpClass(cls):
        cls.tk = TR.Trunk(GEN.LEVEL_PATH)
        mods = c4_school.load_all()
        tk = cls.tk
        states = {'authored': tk.authored(), 'solved': tk.solved_state(mods)}
        for z in TR.LIGHT_ZONES:
            states[f'{z} authored'] = tk.solved_state(mods, z)
        # zone B's light-only branch: 403's red floor hatch on 402's red ceiling hatch (Sensor_402), others solved
        states['B 402 branch'] = tk.apply(tk.solved_state(mods), {'links': [(S('403', 'rF'), S('402', 'rC'))]})
        states['B 402 branch, B box home'] = tk.apply(tk.solved_state(mods, 'B'),
                                                      {'links': [(S('403', 'rF'), S('402', 'rC'))]})
        solved = tk.solved_state(mods)
        cube = tk.index['Room_LT']
        for p in range(24):
            poses = list(solved[0])
            poses[cube] = p
            states[f'cube pose {p}'] = (tuple(poses),) + solved[1:]
        cls.segments = {}
        for name, st in states.items():
            _, traces, _ = tk.run(*st)
            cls.segments[name] = [(a, b) for t in traces.values() for a, b in t.segments]
        cls.boxes = [(s, f['id'], *world_aabb(s, f)) for s in ROOMS for f in items(s)]

    def test_states_were_traced(self):
        self.assertTrue(all(self.segments.values()))
        self.assertGreaterEqual(len(self.segments), 30)

    def test_beam_clearance(self):
        worst = (9.0, None)
        for name, segs in self.segments.items():
            for a, b in segs:
                for short, fid, lo, hi in self.boxes:
                    if np.any(np.maximum(a, b) < lo - 2.0) or np.any(np.minimum(a, b) > hi + 2.0):
                        continue
                    d = seg_box_distance(a, b, lo, hi)
                    worst = min(worst, (d, (name, fid)))
                    self.assertGreaterEqual(d, F.BEAM_CLEARANCE, f'{name}: beam within {d:.3f} m of {fid}')
        print(f'\n  furniture: worst beam clearance {worst[0]:.3f} m ({worst[1]})')


class FurnitureReachTests(unittest.TestCase):
    """'What if the player stands on a desk': no standable surface turns an out-of-reach opening into a step."""

    def test_out_of_reach_openings_stay_out_of_reach(self):
        for short in F.PLANS:
            room = ROOMS[short]
            stood = standable(short)
            for d in room['doors']:
                if d['wall'] == 'Floor':
                    continue
                x, z, h = opening_rect(room, d)
                if d['wall'] == 'Ceiling':
                    need = h - 0.9 - JUMP           # capsule centre must reach the hatch plane at the jump apex
                elif h > REACH:
                    need = h - REACH                # a sill above 1.0 m must stay above every reachable top + 1.0
                else:
                    continue                        # reachable from the floor by design
                for name, top, (bx, bz) in stood:
                    gap = np.hypot(max(x[0] - bx[1], bx[0] - x[1], 0), max(z[0] - bz[1], bz[0] - z[1], 0))
                    if top >= need - 1e-9 and gap <= JUMP_RANGE:
                        self.fail(f'{short}: standing on {name} (top {top:.2f}) reaches {d["socketId"]}')

    def test_box_tops_in_the_b_labs_stay_unreachable(self):
        """Box_B401 / Box_B404 are 1.4 m: standing on one would let the player get behind it (401) or onto the 404
        instrument cabinet under the 404 ceiling hatch. No surface 0.4 m or higher may be standable there."""
        for short in ('401', '404'):
            stood = [s for s in standable(short) if not s[0].startswith('Box_')]
            self.assertTrue(all(top < 0.4 for _, top, _ in stood), (short, stood))
            self.assertFalse(any(s[0].startswith('Box_') for s in standable(short)), short)

    def test_puzzle_room_zones(self):
        def xs(short):
            return [(f['center']['x'] - f['size']['x'] / 2, f['center']['x'] + f['size']['x'] / 2) for f in items(short)]
        self.assertTrue(all(x1 <= 1.9 + 1e-9 for _, x1 in xs('502')))            # 2.1 m clear of the east wall
        self.assertEqual(len(items('502')), 8)
        self.assertTrue(all(x0 >= 2.8 - 1e-9 for x0, _ in xs('503')))            # east strip only
        self.assertTrue(all(x1 <= -0.6 + 1e-9 for _, x1 in xs('304')))           # west of every box push / beam
        for short in ('401', '404'):
            self.assertTrue(all(f['id'].startswith('SchoolCabinet_') and f['size']['y'] >= 2.0 for f in items(short)))
            self.assertTrue(all(x0 >= 3.5 - 1e-9 for x0, _ in xs(short)))         # east wall, off the box tracks


if __name__ == '__main__':
    unittest.main()
