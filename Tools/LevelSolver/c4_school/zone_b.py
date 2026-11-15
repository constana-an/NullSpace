"""Zone B · 四楼实验室 / 4th Floor Labs (rooms 401-404, G4, T4). Design: master §2.2, §3 row B.

Interface: 403 ceiling cut (A's), 403 floor red hatch Socket_403_rF, 404 ceiling red hatch Socket_404_rC, Gap_404B
(no other hole in 404's floor), G4 west door (from Q4). Free: 402 red door, sensor, plate, the 401 door (powered by
sensor + plate), boxes, B's initial connections — **the initial state must not link 403_rF to 404_rC**.
Stub B2: rooms 401-404 keep the generic classroom doorways (change them here, e.g. z.lock / z.remove_door).

Exit condition (solve.py): --zone B --assume-beam @<B entry point> --zone-goal-light Gap_404B
                           (entry points: trace_c4_school.py; or --assume-cut 503_cF:403_cC --assume-link 502_fH:503_fH)
Initial-state rule (tracer): with zone A solved, the beam stops in a zone-B room.
"""
from .common import S

ZONE = 'B'
STUBBED = True          # B1: the trunk link 403_rF <-> 404_rC is pre-connected

SOLVED = {'links': [(S('403', 'rF'), S('404', 'rC'))]}
PREVIEW = {'unlinks': [S('403', 'rF')]}


def apply(z):
    z.link(S('403', 'rF'), S('404', 'rC'))            # stub B1: the trunk link, pre-connected
