"""Portal-door clearance (portal_clearance.py + check_level_json.check_portal_clearance; chapter 4 stage 3 audit).
A departable teleport door whose wall / slab backs onto another room's shell cannot be left: the capsule is stopped
before its trigger point reaches the door's centre plane. Design notes: Documentation/GDD/c4/Level_C4_School_v0.3.md
§6.1, Documentation/Issues.md #43."""
import copy
import json
import sys
import unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(HERE))

import check_level_json as CJ  # noqa: E402
import portal_clearance as PC  # noqa: E402

LEVELS = HERE.parent.parent / 'Assets' / '_Project' / 'Data' / 'Levels'
SCHOOL = json.loads((LEVELS / 'Level_C4_School.json').read_text())


def by_socket(rows):
    out = {}
    for r in rows:
        out.setdefault(r['socket'], []).append(r)
    return out


class SchoolAuditTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.rows = by_socket(PC.table(SCHOOL))

    def blocked(self, sid):
        return sorted({r['pose'] for r in self.rows[sid] if r['clearance'] <= 0})

    def test_static_violations_are_exactly_the_pending_list(self):
        rot = {r['roomId'] for r in SCHOOL['rooms'] if (r.get('rotation') or {}).get('allowedAxes')}
        found = {r['socket'] for r in PC.violations(SCHOOL) if r['room'] not in rot}
        pending = {s for (lid, s) in CJ.PORTAL_CLEARANCE_PENDING if lid == 'Level_C4_School'}
        self.assertEqual(found, pending)

    def test_named_blockers(self):
        cases = {'Socket_502_fL': 'Room_501', 'Socket_503_fL': 'Room_504', 'Socket_403_rF': 'Room_303'}
        for sid, room in cases.items():
            with self.subTest(sid=sid):
                (r,) = self.rows[sid]
                self.assertLessEqual(r['clearance'], 0)
                self.assertEqual(r['blocker'][0], room)

    def test_cube_pose_table_matches_zone_c(self):
        # Zone_C_v0.2.md §4: F usable {0,1,5,9,14,17,23}, U usable {1,5,9,14,20}; the other departable poses hit a wall
        usable = {sid: sorted({r['pose'] for r in self.rows[sid] if r['clearance'] > 0}) for sid in ('Socket_LT_f', 'Socket_LT_u')}
        self.assertEqual(usable['Socket_LT_f'], [0, 1, 5, 9, 14, 17, 23])
        self.assertEqual(usable['Socket_LT_u'], [1, 5, 9, 14, 20])
        self.assertEqual(self.blocked('Socket_LT_f'), [2, 7, 18, 19, 22])
        self.assertEqual(self.blocked('Socket_LT_u'), [3, 6, 13])

    def test_gallery_doors_clear_the_cube_in_every_pose(self):
        for sid in ('Socket_G1_lt', 'Socket_G2_lt'):
            with self.subTest(sid=sid):
                rows = self.rows[sid]
                self.assertEqual(len(rows), 24)
                self.assertAlmostEqual(min(r['clearance'] for r in rows), 0.015, places=3)  # 0.25 gap - 0.225 - skin

    def test_aligned_fixed_pairs_are_clear(self):
        for sid in ('Socket_SHAFT_q4', 'Socket_Q4_s', 'Socket_Q3_e', 'Socket_G4_w', 'Socket_403_n', 'Socket_401_e',
                    'Socket_LOBBY_x', 'Socket_GATE_n'):
            with self.subTest(sid=sid):
                self.assertGreater(min(r['clearance'] for r in self.rows[sid]), 0.15)


class RuleTests(unittest.TestCase):
    def test_new_violation_is_an_error_naming_level_socket_neighbour(self):
        probe = copy.deepcopy(SCHOOL)
        probe['levelId'] = 'Level_C4_Probe'          # not on the pending list
        with self.assertRaises(CJ.Err) as ctx:
            CJ.check(probe)
        msg = str(ctx.exception)
        self.assertIn("Level 'Level_C4_Probe'", msg)
        self.assertRegex(msg, r"door 'Socket_\w+' in room 'Room_\w+'")
        self.assertIn('blocked by Room_', msg)
        self.assertIn('clearance', msg)

    def test_school_passes_with_pending_warnings(self):
        home, warnings = CJ.check(copy.deepcopy(SCHOOL))
        self.assertEqual(home, 'Room_501')
        self.assertEqual(sum('portal clearance (pending' in w for w in warnings), len(CJ.PORTAL_CLEARANCE_PENDING))

    def test_unzoned_and_sandbox_levels_are_out_of_scope(self):
        for name in ('Sandbox_Scale_01', 'Level_03_Connection'):
            with self.subTest(level=name):
                level = json.loads((LEVELS / f'{name}.json').read_text())
                CJ.check(level)

    def test_skybridge_red_pair_is_clear_in_any_link_state(self):
        """Zone E fix (2026-11-15): BR3 ends 0.5 m short of N3G; neither red door backs onto the other's film."""
        rows = by_socket(PC.table(SCHOOL))
        for sid in ('Socket_BR3_rN', 'Socket_N3G_rS'):
            with self.subTest(sid=sid):
                (r,) = rows[sid]
                self.assertGreater(r['clearance'], 0.3)          # membrane of the other door counted as solid

    def test_proposed_zone_a_fix_clears_the_rule(self):
        """v0.3 §6.3 #3 (assigned to the zone A fix designer): the low fold pair on the exterior south walls."""
        fixed = copy.deepcopy(SCHOOL)
        rooms = {r['roomId']: r for r in fixed['rooms']}
        for rid, sid in (('Room_502', 'Socket_502_fL'), ('Room_503', 'Socket_503_fL')):
            r = rooms[rid]
            d = next((d for d in r['doors'] if d['socketId'] == sid), None)
            if d is None:
                self.skipTest('zone A fix already merged')
            d['wall'], d['offset'] = 'South', 2.0
            r['windows'] = [w for w in r['windows'] if not (w['wall'] == 'South' and w['offset'] == 2.0)]
        left = {r['socket'] for r in PC.violations(fixed) if r['room'] != 'Room_LT'}
        self.assertNotIn('Socket_502_fL', left)
        self.assertNotIn('Socket_503_fL', left)

    # End state: the A and B fixes (separate worktrees) empty the known list. Until both are merged this is an expected
    # failure; once the list is empty it passes as an "unexpected success", which fails the run: then delete the
    # decorator (and the list entries' tests above keep the list honest in the meantime).
    @unittest.expectedFailure
    def test_known_list_is_empty(self):
        self.assertEqual(CJ.PORTAL_CLEARANCE_PENDING, {})

    def test_floor_hatch_over_a_gap_is_clear(self):
        """Control: the cube's floor-hatch poses (nothing below the cube) are departable."""
        rows = [r for r in PC.table(SCHOOL) if r['socket'] == 'Socket_LT_f' and r['cls'] == 'FloorHatch']
        self.assertEqual(sorted(r['pose'] for r in rows), [1, 5, 9, 14])
        self.assertTrue(all(r['clearance'] > 0 for r in rows))


if __name__ == '__main__':
    unittest.main()
