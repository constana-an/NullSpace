"""Chapter 7 big level Level_C7_Opera (P2b, concept v0.2 §4.0), act 0 序曲: the generator is in sync, the act is
solvable (P1 tag 07 -> locker 07 -> ticket -> foyer gate -> stalls; P2 mezzanine red door -> box-level corridor), and the
--forbid proofs: tag 07, the ticket, the gate, the stalls (where the target red door is spotted) and CONNECT are each
necessary; the rope-sealed passage from the mezzanine to the box level is not a bypass.

One Level instance for the whole module: gaze visibility (the solver's slowest part here, about 40 s for the big foyer
and stalls) is cached on it."""
import copy
import json
import os
import subprocess
import sys
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
SOLVER = os.path.dirname(HERE)
ROOT = os.path.dirname(os.path.dirname(SOLVER))
sys.path.insert(0, SOLVER)

from solve import Level, analyze  # noqa: E402

PATH = os.path.join(ROOT, 'Assets', '_Project', 'Data', 'Levels', 'Level_C7_Opera.json')


def load():
    with open(PATH) as f:
        return json.load(f)


def put(level, state, item, slot):
    items = list(state.items)
    items[level.ch7.item_ids.index(item)] = slot
    return state._replace(items=tuple(items))


class OperaAct0Tests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.raw = load()
        cls.level = Level(cls.raw)
        cls.main = analyze(cls.level, max_solutions=1)

    def test_generator_in_sync(self):
        r = subprocess.run([sys.executable, os.path.join(SOLVER, 'gen_c7_opera.py'), '--check'], capture_output=True, text=True)
        self.assertEqual(0, r.returncode, r.stdout + r.stderr)

    def test_main_solution_13_steps(self):
        r = self.main
        self.assertTrue(r['solvable'])
        self.assertEqual(13, r['shortest_length'])
        sol = r['solutions'][0]
        order = ['take Tag_07 from Counter_C', 'place Tag_07 in Locker_07', 'take Ticket_07 from Locker07_Niche',
                 'place Ticket_07 in Gate_Foyer', 'traverse FOY_N->STALLS_S', 'connect MEZZ_R LC1_R',
                 'traverse MEZZ_R->LC1_R']
        for a, b in zip(order, order[1:]):
            self.assertLess(sol.index(a), sol.index(b), f'{a} before {b}: {sol}')
        self.assertEqual('traverse MEZZ_R->LC1_R', sol[-1])

    def test_forbid_each_step_is_necessary(self):
        for spec in ('item:Tag_07', 'item:Ticket_07', 'item:Locker_07', 'item:Gate_Foyer', 'traverse:FOY_N', 'connect'):
            self.assertFalse(analyze(self.level, max_solutions=0, forbid=spec)['solvable'], spec)

    def test_ticket_hidden_until_tag_07_is_on_its_holder(self):
        L, m = self.level, self.level.ch7
        s = L.initial()
        niche = m.slots['Locker07_Niche']
        self.assertTrue(m.covering)
        self.assertTrue(m.covered(s, niche), 'the locker door closes the niche')
        self.assertFalse(m.covered(put(L, s, 'Tag_07', 'Locker_07'), niche), 'tag 07 on its holder: the door is up')
        self.assertTrue(m.covered(put(L, s, 'Tag_07', 'hand'), niche), 'tag taken back: the door closes again')
        self.assertFalse(m.covered(s, m.slots['Locker_07']), 'the tag holders are in front of the door, never covered')

    def test_stalls_door_needs_the_gate_and_latches(self):
        L = self.level
        s = L.initial()
        self.assertNotIn('Socket_FOY_N', L.powered(s))
        gate = put(L, s, 'Ticket_07', 'Gate_Foyer')
        self.assertIn('Socket_FOY_N', L.powered(gate))
        self.assertTrue(L.ch7.slots['Gate_Foyer'].lock, 'the gate keeps the ticket (latched)')

    def test_target_red_door_is_spotted_only_from_the_stalls(self):
        L = self.level
        s = L.initial()
        for rid in L.rooms:
            seen = L.visible(rid, s.poses)
            if rid == 'Room_STALLS':
                self.assertIn('Socket_LC1_R', seen)
            elif rid != 'Room_LCORR1':
                self.assertNotIn('Socket_LC1_R', seen, rid)

    def test_rope_sealed_passage_is_not_a_bypass(self):
        # in the level as built the sealed doorway never opens
        r = analyze(self.level, max_solutions=0, forbid='connect')
        self.assertFalse(r['solvable'])
        # control: with the rope gone (both ends enabled) the box level is reached without CONNECT, through the stairs
        raw = copy.deepcopy(self.raw)
        for room in raw['rooms']:
            for d in room.get('doors') or []:
                if d['socketId'] in ('Socket_MEZZ_NW', 'Socket_LC1_S'):
                    d.pop('enabled', None)
        open_level = Level(raw)
        open_level.visibility_cache = self.level.visibility_cache   # same geometry
        self.assertTrue(analyze(open_level, max_solutions=0, forbid='connect')['solvable'])

    def test_single_act_zone_and_checkpoint(self):
        self.assertEqual(['overture'], [a['id'] for a in self.raw['acts']])
        self.assertEqual(['MAIN'], [z['id'] for z in self.raw['zones']])
        cps = self.raw['zones'][0]['checkpoints']
        self.assertEqual([('cp_overture', 'Room_FOYER', 'overture')], [(c['id'], c['roomId'], c['act']) for c in cps])


if __name__ == '__main__':
    unittest.main()
