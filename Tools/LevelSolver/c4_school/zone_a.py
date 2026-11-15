"""Zone A · 五楼 / 5th Floor (rooms 501-504, G5, T5). Design: Level_C4_School_v0.2_Master.md §2.1, §3 row A.

Interface (main generator, do not re-create): Sky_502; high fold panels Socket_502_fH / Socket_503_fH (East / West
wall, offset -2.25, sill 1.5); 503 floor cut Socket_503_cF (cross-zone pair with 403's ceiling, zone A); G5 west door
(sill 1.5, from Q5). Free: low fold pair, the 502/503 partition cut (must not cover z in [-3.5, -1.0]), cabinets, the 503
door, 504 / T5; zone maxActiveFolds stays 1.

Exit condition (solve.py): --zone A --zone-exit Socket_503_cF --zone-goal-light Socket_503_cF
Initial-state rule (tracer): the beam stops in Room_502.
"""
from .common import S

ZONE = 'A'
STUBBED = True          # A1: the trunk fold is pre-folded in the authored initial state

SOLVED = {
    'links': [(S('502', 'fH'), S('503', 'fH'))],      # the trunk fold
    'cuts': [(S('503', 'cF'), 'Socket_403_cC')],      # the 503 floor cut (cross-zone; never pre-cut)
}
PREVIEW = {'unlinks': [S('502', 'fH')]}               # intended start: trunk fold not folded


def apply(z):
    z.lock('503')                                     # stub A3: the 503 corridor door is a sealed Fixed pair
    z.link(S('502', 'fH'), S('503', 'fH'))            # stub A1: the trunk fold, pre-folded (A's cap = 1)
