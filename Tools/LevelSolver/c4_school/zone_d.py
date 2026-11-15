"""Zone D · 竖井 / Shaft (SHAFT with gravity -X, Q1-Q5). Design: master §2.6, §3 row D.

Interface: SHAFT / Q boxes, the five anteroom <-> gallery Fixed pairs (Socket_Q<k>_e / Socket_G<k>_w), cp_d in Q4.
Stub D1 = the main generator's defaults: five linked Fixed shaft doors Socket_SHAFT_q<k> <-> Socket_Q<k>_s. Change
them here (z.door_of(sid).update(...), z.unlink, z.remove_door, new red doors on the shaft 'ceiling'); the generator
asserts afterwards that Q3, Q4, Q5 each keep a linked Fixed door to the shaft. D carries no light.

Exit condition (solve.py): --zone D --zone-goal Room_Q1   (or --zone-exit Socket_Q1_e / Socket_Q2_e)
"""

ZONE = 'D'
STUBBED = True           # D1 (the tracer ignores D: it carries no light)

SOLVED = {}


def apply(z):
    pass                                              # stub D1 lives in the generator's defaults (see docstring)
