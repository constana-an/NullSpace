"""Zone E · 三楼与北楼 / 3rd Floor & North Wing (301-304, G3, T3, BR3, N3G, N301, N302). Design: master §2.3, §3 row E.

Interface: Gap_304T / Gap_304B (0.6 grilles), 304's position / ceiling / floor, G3 west door (from Q3). Free: 304's red
door, the north-block / bridge red doors, the box (must start on Gap_304B), whether 304's door is locked, 3F classroom
doors and windows (no low window in 304's north wall). The gallery parapet openings (G3 north, N3G south) are cut
around doors by the main generator after this module runs.

Exit condition (solve.py): --zone E --assume-beam @<E entry point> --zone-goal Room_304 --zone-goal-light Gap_304B
Initial-state rule (tracer): with zones A and B solved, the beam stops in a zone-E room (on the box in 304).
"""
from .common import RID

ZONE = 'E'
STUBBED = True          # E1: no box on Gap_304B yet; E2: no red doors yet

SOLVED = {}             # once the box exists: 'boxes': {'Box_E1': None} (or its pushed-off position)
# Intended start: a 1 m box on Gap_304B (304-local bottom centre (2.4375, 0, 1.375)).
PREVIEW = {'boxes': {'Box_E_stub': (RID('304'), (2.4375, 0.0, 1.375))}}


def apply(z):
    z.lock('304')                                     # stub E2: 304's corridor door is a sealed Fixed pair
