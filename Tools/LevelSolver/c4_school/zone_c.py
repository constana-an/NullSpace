"""Zone C · 阶梯教室 / Lecture Theatre (LT cube, LT1, LT2, 201-203, G2). Design: master §2.4, §3 row C.

Interface: LT box (7.7 cube, shell 0.15, allowedAxes X and Z), Hole_LTT / Hole_LTE, LT1 / LT2 (north walls solid),
G2 west door (from Q2). Free: LT's initialTurns (one of the 17 poses that need both axes), the cube's doors (cross-zone
only Fixed), 201-203. New holes in the cube need a tracer re-run (threading unique, no stray light).

Exit condition (solve.py): --zone C --assume-beam @<C entry point> --zone-goal-pose LT:0 --zone-goal Room_G2
                           (or --zone-goal-light Hole_LTE instead of the pose)
Initial-state rule (tracer): with A, B, E solved, the beam does not leave the cube (Sensor_LOBBY unlit).
"""
from .common import BLOCK_E, BLOCK_W

ZONE = 'C'
STUBBED = True          # C1: the cube starts in the threading pose 0; C2: only one door

SOLVED = {'poses': {'Room_LT': 0}}
PREVIEW = {'poses': {'Room_LT': ['X+', 'Z+']}}

CUBE_X = 25.75


def apply(z):
    # stub C2: north wall at the 2F level, to the 2F gallery (a high door in pose 0; C designs the real set)
    z.fixed_pair('LT', 'North', 0.0, 'G2', 'South', CUBE_X - (BLOCK_W + BLOCK_E) / 2, 'n', 'lt',
                 extra_a={'elevation': 4.1})
