from collections import namedtuple
import contextlib
import io
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import export_pars

State = namedtuple('State', 'room')


class Graph:
    goal = 'exit'

    def __init__(self, edges):
        self.edges = edges

    def initial(self):
        return State('start')

    def moves(self, state):
        for verb, room in self.edges.get(state.room, []):
            yield (verb,), State(room)


class ExportParsTests(unittest.TestCase):
    def test_minimum_counts_verbs_instead_of_shortest_abstract_path(self):
        level = Graph({'start': [('rotate', 'exit'), ('traverse', 'hall')],
                       'hall': [('box', 'plate')], 'plate': [('traverse', 'exit')]})
        self.assertEqual(0, export_pars.minimum_moves(level))

    def test_all_four_verbs_count_but_traversal_pushing_and_walking_do_not(self):
        verbs = ['rotate', 'connect', 'fold', 'cut', 'box', 'box-via', 'walk', 'traverse']
        rooms = ['start'] + [str(i) for i in range(len(verbs) - 1)] + ['exit']
        level = Graph({a: [(verb, b)] for a, verb, b in zip(rooms, verbs, rooms[1:])})
        self.assertEqual(4, export_pars.minimum_moves(level))

    def test_zero_cost_cycles_terminate_and_unsolvable_or_capped_is_not_a_par(self):
        level = Graph({'start': [('walk', 'hall')], 'hall': [('traverse', 'start')]})
        with self.assertRaisesRegex(ValueError, 'no solution'):
            export_pars.minimum_moves(level)
        with self.assertRaisesRegex(ValueError, 'minimum unknown'):
            export_pars.minimum_moves(level, cap=1)

    def test_check_rejects_missing_and_stale_files_without_rewriting(self):
        with tempfile.TemporaryDirectory() as directory:
            output = Path(directory) / 'LevelPars.json'
            with patch.object(export_pars, 'OUTPUT', output), patch.object(export_pars, 'generate', return_value='{}\n'), \
                    patch.object(sys, 'argv', ['export_pars.py', '--check']), contextlib.redirect_stderr(io.StringIO()):
                self.assertEqual(1, export_pars.main())
                output.write_text('stale')
                self.assertEqual(1, export_pars.main())
                self.assertEqual('stale', output.read_text())
                output.write_text('{}\n')
                self.assertEqual(0, export_pars.main())


if __name__ == '__main__':
    unittest.main()
