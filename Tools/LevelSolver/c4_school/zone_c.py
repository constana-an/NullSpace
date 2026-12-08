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
from .common import BLOCK_W, BLOCK_E, GAL_X, V, door

ZONE = 'C'
STUBBED = False

CUBE_X = 25.75
INITIAL_TURNS = ['X-', 'Z+']          # pose 20 (see the zone doc §2)

SOLVED = {'poses': {'Room_LT': 0}}

U_OFFSET, U_SILL = -2.5, 4.1          # rear door (north wall), sill = 2F floor in pose 0
F_OFFSET = 2.0                        # front door (north wall), floor level

# Real raked seating (review 2026-12-08, user: collision + a rail on the top row): three rows against the north wall,
# clear of the front door's trigger zone, so no row puts the rear door's sill (4.1) in reach in pose 0 (top row 1.35 + desk 0.78; a
# jump from it ends below 3.3). Each row's block is tread + desk / bench volume (the seating is furniture, not a
# stair: the lowest block, 1.23, is above a jump from the floor). The rail stands on the top row's back edge. All of it
# clears both doors and both holes in every pose of the solution (start: a shelf 2.16 m up beside the entry; after
# Z-: on the ceiling; upright: north of the walk to the front door). Art: Tools/Blender/school/lt_rework.
SEAT_Z = (2.15, 3.85)                 # band off the north wall (1.7 deep)
SEAT_ROWS = [('A', -0.48, 0.37, 0.45), ('B', -1.33, -0.48, 0.90), ('C', -2.18, -1.33, 1.35)]   # (row, x0, x1, tread top)
SEAT_DESK = 0.78                      # desk / backrest height above the tread
RAIL = (-2.21, -2.15, 1.0)            # x0, x1, height above the top row's tread
LECTERN = ((2.75, 3.30), (-1.45, -0.25), 1.05)


def seating_blocks():
    z0, z1 = SEAT_Z
    zc, zs = round((z0 + z1) / 2, 4), round(z1 - z0, 4)
    out = []
    for row, x0, x1, top in SEAT_ROWS:
        h = round(top + SEAT_DESK, 4)
        out.append({'id': f'LT_Seats_{row}', 'type': 'Block', 'center': V(round((x0 + x1) / 2, 4), round(h / 2, 4), zc),
                    'size': V(round(x1 - x0, 4), h, zs)})
    x0, x1, rh = RAIL
    top = SEAT_ROWS[-1][3] + rh
    out.append({'id': 'LT_SeatRail', 'type': 'Block', 'center': V(round((x0 + x1) / 2, 4), round(top / 2, 4), zc),
                'size': V(round(x1 - x0, 4), round(top, 4), zs)})
    (lx0, lx1), (lz0, lz1), lh = LECTERN
    out.append({'id': 'LT_Lectern', 'type': 'Block', 'center': V((lx0 + lx1) / 2, lh / 2, (lz0 + lz1) / 2),
                'size': V(round(lx1 - lx0, 4), lh, round(lz1 - lz0, 4))})
    return out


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
    for f in seating_blocks():
        z.fixture('LT', f)
