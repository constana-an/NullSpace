"""Zone D · 竖井 / Shaft (SHAFT with gravity -X, Q1-Q5). Design: Documentation/GDD/c4/zones/Zone_D_v0.2.md
(master §2.6, §3 row D).

Interface: SHAFT / Q boxes, the five anteroom <-> gallery Fixed pairs (Socket_Q<k>_e / Socket_G<k>_w), cp_d in Q4.
The generator asserts afterwards that Q3, Q4, Q5 each keep a linked Fixed door to the shaft. D carries no light.

The authored zone (v0.2, "the ceiling's far end"):
  * 3F / 4F / 5F: the generic side-lying Fixed doors SHAFT_q<k> <-> Q<k>_s stay (sill 0.2 m above the shaft floor).
  * 2F / 1F: the generic pair is replaced. The landings Q2 / Q1 hang on the shaft's "ceiling" (its east wall): red
    door SHAFT_c<k> (a ceiling hatch for a player in the shaft: arrival only, out of reach) is linked to the landing's
    red door Q<k>_r on its north wall. On the shaft's south wall, at the same storey, a red side-lying door SHAFT_r<k>
    (sill 0.2 m above the shaft floor, departable) starts sealed. On the shaft's north wall a window pair (shaft north
    wall + landing south wall) looks into the landing, so Q<k>_r is discovered by gaze from the shaft.
  * Solution per landing: CONNECT SHAFT_r<k> -> Q<k>_r (replacement: SHAFT_c<k> becomes sealed), walk through.
    The honest wrong first idea: SHAFT_r<k> -> SHAFT_c<k> (a shaft-to-shaft loop: you come out of the ceiling).
  * Every shaft door on a wall that touches a landing is paired with an opening at the same spot on the landing's side
    (q3-q5 with Q3_s-Q5_s; the 2F / 1F windows with the landing windows); the red doors that link elsewhere sit on
    exterior walls (shaft south wall, landing north walls) or on the ceiling, which nobody walks through.
  * Wayfinding: storey signs above each landing's gallery door and on its north wall (upright, for gravity -Y).
    The shaft's own numerals need a roll the `signs` model does not have (yaw only): art stage (see the zone doc).

Exit condition (solve.py): --zone D --zone-goal Room_Q1   (and --zone-goal Room_Q2)
"""
from .common import S, Y, door, window

ZONE = 'D'
STUBBED = False

SOLVED = {}             # D carries no light; the tracer ignores it

# Shaft-local geometry (origin = floor-top centre of the shaft's world box (-6.5, 0, 2); world gravity -X, so the
# player's floor is local x = -2 and the "ceiling" local x = +2; walking along local y is level).
SIDE_DOOR_X = -0.7       # centre (local x) of a side-lying door: sill at x = -1.8 = 0.2 m above the shaft floor
SILL = 0.15              # lower y edge of a side-lying door above the storey's floor level
CEIL_Z = 0.0             # ceiling doors: centre along local z
CEIL_DY = 0.65           # ceiling doors: lower y edge above the storey's floor level
WIN = dict(offset=0.0, width=3.4, height=2.6, sill=0.4)   # interior window shaft <-> landing (world-aligned in both)

RED = 'Reconfigurable'

STOREY_SIGN = {
    1: '1F 一楼\n101-103 · 大厅 / 出口',
    2: '2F 二楼\n201-203 · 阶梯教室',
    3: '3F 三楼\n301-304 · 连廊 / 北楼',
    4: '4F 四楼\n401-404 · 实验室',
    5: '5F 五楼\n501-504',
}


def landing_y(k):
    return Y(k) + (1.5 if k == 5 else 0.0)


def apply(z):
    # ---------------- 2F / 1F: the landings hang on the shaft's ceiling
    for k in (2, 1):
        q = f'Q{k}'
        y = Y(k)
        z.remove_door(S('SHAFT', f'q{k}'))
        z.remove_door(S(q, 's'))
        z.add_door('SHAFT', door(S('SHAFT', f'r{k}'), 'South', SIDE_DOOR_X, RED, elevation=y + SILL, up='East'))
        c = z.add_door('SHAFT', door(S('SHAFT', f'c{k}'), 'East', CEIL_Z, RED, elevation=y + CEIL_DY))
        qr = z.add_door(q, door(S(q, 'r'), 'North', 0.0, RED))
        z.link(c, qr)
        # the landing's half of the window pair (its south wall; the shaft's half is one tall pane, below)
        z.window(q, 'South', WIN['offset'], WIN['sill'], WIN['width'], WIN['height'])
    # One tall pane in the shaft's north wall covers both landings (two windows on one wall may not overlap along it):
    # world x [-8.2, -4.8], y [0.4, 7.0]; between y 3.0 and 4.4 it shows the landings' wall / slab edge.
    z.window('SHAFT', 'North', WIN['offset'], Y(1) + WIN['sill'], WIN['width'], Y(2) + WIN['height'])

    # ---------------- every landing: west window lowered so the progress-lamp row (centre y 2.6, 0.3 m lamps) clears it
    for k in range(1, 6):
        q = z.room(f'Q{k}')
        for w in q['windows']:
            if w['wall'] == 'West':
                w['height'] = 1.2

    # ---------------- storey signs (landings: gravity -Y, so upright text reads correctly)
    for k in range(1, 6):
        qy = landing_y(k)
        # above the gallery door (east wall, door top 2.2): read looking east
        z.sign({'roomId': f'Room_Q{k}', 'text': STOREY_SIGN[k], 'position': {'x': -4.55, 'y': round(qy + 2.85, 3), 'z': 6.0},
                'yawDegrees': 90.0, 'letterHeight': 0.16})
