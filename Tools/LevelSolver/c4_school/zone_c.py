"""Zone C · 阶梯教室 / Lecture Theatre (LT cube, LT1, LT2, 201-203, G2). Design: Documentation/GDD/c4/zones/Zone_C_v0.2.md
(master §2.4, §3 row C).

Interface: LT box (7.7 cube, shell 0.15, allowedAxes X and Z), Hole_LTT / Hole_LTE, LT1 / LT2 (north walls solid),
G2 west door (from Q2). Free: LT's initialTurns (one of the 17 poses that need both axes), the cube's doors (cross-zone
only Fixed), 201-203. New holes in the cube need a tracer re-run (threading unique, no stray light).

The authored zone (v0.2, "穿针"): a two-entrance lecture theatre.
  * Rear door U (Socket_LT_u): cube north wall, offset -2.5, sill 4.1 (= the 2F floor in pose 0) <-> G2 south wall
    (Socket_G2_lt, right in front of cp_c). In pose 0 it is 4.1 m up the north wall: the door you came in by is out of
    reach once the light is right.
  * Front door F (Socket_LT_f): cube north wall, offset +2.0, floor level <-> a Fixed door in G1's south wall
    (Socket_G1_lt, zone L). Cross-zone, so the G1 half and the link belong to the generator's interface: this module
    adds only the cube's half and exports the rest as G1_DOOR / CROSS_LINK for the lead (see the zone doc §8).
  * Start pose INITIAL_TURNS (two axes from pose 0); the shortest solution is enter, two turns, leave by F.
  * Rooms touching the cube keep solid walls on the cube side (LT1 / LT2 north walls: interface; LOBBY: zone L).
    201-203 stay plain classrooms; LT1 (器材室) and LT2 (放映室) stay closed rooms with their south windows
    (their walls toward the cube must stay solid, and nothing in them serves the puzzle).

Exit condition (solve.py): --zone C --assume-beam @27.9874,7.7752,1.4249 --zone-goal-pose LT:0 --zone-exit Socket_LT_f
  (pose 0 and the player out of the theatre through the front door, into G1; nothing else leaves the cube in pose 0)
Initial-state rule (tracer): with A, B, E solved, the beam does not leave the cube (Sensor_LOBBY unlit).
"""
from .common import BLOCK_W, BLOCK_E, GAL_X, door

ZONE = 'C'
STUBBED = False

CUBE_X = 25.75
INITIAL_TURNS = ['X-', 'Z+']          # pose 20 (see the zone doc §2)

SOLVED = {'poses': {'Room_LT': 0}}

U_OFFSET, U_SILL = -2.5, 4.1          # rear door (north wall), sill = 2F floor in pose 0
F_OFFSET = 2.0                        # front door (north wall), floor level

# Interface request (lead adds it in gen_c4_school.py, after apply_zones): the G1 half of the front door and the link.
G1_DOOR = {'room': 'G1', 'socketId': 'Socket_G1_lt', 'wall': 'South', 'offset': CUBE_X + F_OFFSET - GAL_X,
           'kind': 'Fixed'}
CROSS_LINK = ('Socket_LT_f', 'Socket_G1_lt')


def apply(z):
    z.initial_turns('LT', INITIAL_TURNS)
    # rear door U <-> G2 (replaces the skeleton's stub C2 door, which was linked)
    z.fixed_pair('LT', 'North', U_OFFSET, 'G2', 'South', CUBE_X + U_OFFSET - (BLOCK_W + BLOCK_E) / 2, 'u', 'lt',
                 extra_a={'elevation': U_SILL})
    # front door F (cube half only; unlinked until the generator adds the G1 half and the cross-zone link)
    z.add_door('LT', door('Socket_LT_f', 'North', F_OFFSET, 'Fixed'))
