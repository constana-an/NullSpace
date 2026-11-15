"""Zone B · 四楼实验室 / 4th Floor Labs (rooms 401-404, G4, T4). Design: Documentation/GDD/c4/zones/Zone_B_v0.2.md
(v0.3 content; master §2.2, §3 row B).

Interface (main generator, not re-created here): 403 ceiling cut (A's), 403 floor red hatch Socket_403_rF, 404 ceiling
red hatch Socket_404_rC, Gap_404B (no other hole in 404's floor), G4 west door (from Q4).

Design "让箱子接班" (one circuit, two sources):
  * The labs come in two suites, as in a real school: 401 准备室 opens only into 402 化学实验室; 404 仪器室 opens only
    into 403 (the landing room, i.e. the physics lab). The corridor doors of 401 and 404 are locked; 402's is open.
  * Circuit doors (powered: false, both ends listed by both sources): Socket_401_e <-> Socket_402_w (prep-room door) and
    Socket_403_n <-> Socket_G4_s3 (403's corridor door). Sources: Sensor_402 (floor of 402, lit when 403_rF is linked to
    402's red ceiling hatch Socket_402_rC) OR Plate_401 (floor tray at the back of a cabinet alcove in 401).
  * Box_B401 (1.4 m: too tall to climb onto (jump apex 1.1 m), too wide to squeeze past) starts in the mouth of the alcove
    (1.7 m wide, cabinets 2.2 m tall); it can only be pushed deeper, onto the plate. No box position is a dead end.
  * A partition window 403 West / 402 East lets the player see 402's red hatch from the landing spot.
  * v0.3 (Issue #43: 403_rF sits on 303's ceiling slab, nobody can drop through it; it is light-only now). The way out of
    a dark 403 is a second box: Box_B404 (1.4 m) on a short floor track in 404 (tall instrument cabinet on the south,
    0.25 m rail / end curbs the player steps over), pushed east onto Plate_404, which powers 403's corridor door only
    (not the prep-room door). Plate_404 sits in the beam column above Gap_404B: every track position that presses the
    plate also blocks the beam to Gap_404B (box top 1.4 m), so this box can open the way out but cannot take over from
    the light. The track keeps the box reversible (both ends reachable, no corner): no box position is a dead end.

Exit condition (solve.py, sidecar = c4_school.sidecar.merged()):
  --zone B --assume-beam @14.3316,15.4619,-0.7934 --zone-goal-light Gap_404B --zone-goal Room_G4 --physical-doors
Initial-state rule (tracer): with zone A solved, the beam stops on 403's red hatch membrane.
"""
from .common import S, RID, V, window

ZONE = 'B'
STUBBED = False

BOX = 'Box_B401'
BOX_SIZE = 1.4
SENSOR = 'Sensor_402'
PLATE = 'Plate_401'
CIRCUIT = [S('401', 'e'), S('402', 'w'), S('403', 'n'), S('G4', 's3')]
EXIT_DOOR = [S('403', 'n'), S('G4', 's3')]           # P2 alone: all that Plate_404 powers

# 402's red ceiling hatch (402-local x, z). The trunk beam crosses 403_rF 0.6 m south of its centre and the two hatches
# share 'up' North (identity map), so the beam leaves 402_rC at (x, z - 0.6) and drops 3.625 m: +1.8125 in x and z.
HATCH402 = (1.5, -1.0)
SENSOR402 = (HATCH402[0] + 1.8125, HATCH402[1] - 0.6 + 1.8125)
# 401 alcove (401-local): interior z in [ALC_Z - ALC_HW, ALC_Z + ALC_HW], x from the west wall (-4) to ALC_X1.
ALC_Z, ALC_HW, ALC_X1, CAB_D, CAB_H = -1.5, 0.85, -0.6, 0.6, 2.2
BOX_START = (-1.5, ALC_Z)           # bottom centre, 401-local: fully inside the alcove mouth
BOX_MID = (-2.5, ALC_Z)
BOX_PLATE = (-3.3, ALC_Z)           # against the west wall, on the plate
TRAY_INNER, TRAY_RIM = 1.5, 0.05

# v0.3: the 404 track (404-local). The beam enters 404 through 404_rC and drops to Gap_404B (0.4375, -0.625): at height h
# above the floor it is at (0.4375 - 0.5172 h, -0.625 - 0.5172 h). Box_B404 (1.4) slides along x, centre z = TRK_Z (box
# z in [-2.55, -1.15]). It blocks the beam iff its centre x is in [-0.987, 0.613] (the beam meets its top or side below
# 1.4 m); it overlaps Plate_404's sense square (inner 0.8, centre x 0.25) iff its centre x > -0.85. Its centre x is held
# in [BOX2_WEST, BOX2_PLATE] by the end curbs, so pressing => blocking (margin 0.137 m), and on the plate the beam meets
# the box top 0.163 m inside its west edge.
BOX2 = 'Box_B404'
PLATE2 = 'Plate_404'
TRK_Z = -1.85
BOX2_WEST, BOX2_EDGE, BOX2_PLATE = -1.6, -0.8, 0.25   # start / first pressing position (0.05 overlap) / on the plate
TRAY2_INNER = 0.8
RAIL_H, CURB_W, RAIL_W = 0.25, 0.6, 0.12
TRK_HW = 0.75                       # track inner half-width (box 1.4 + 0.05 each side)
TRK_X0 = BOX2_WEST - BOX_SIZE / 2 - CURB_W          # -2.9 (west curb's west face)
TRK_X1 = BOX2_PLATE + BOX_SIZE / 2 + CURB_W         # 1.55 (east curb's east face)

SOLVED = {'links': [(S('403', 'rF'), S('404', 'rC'))],
          'boxes': {BOX: (RID('401'), (BOX_PLATE[0], 0.0, BOX_PLATE[1]))}}      # Box_B404 stays at the west end

# Solver sidecar (merged with the other zones' by c4_school.sidecar): box centres relative to the room position.
SIDECAR = {
    'boxSpots': {BOX: {'start': 'mouth', 'spots': {
        'mouth': {'room': RID('401'), 'center': [BOX_START[0], BOX_SIZE / 2, BOX_START[1]]},
        'mid': {'room': RID('401'), 'center': [BOX_MID[0], BOX_SIZE / 2, BOX_MID[1]]},
        'plate': {'room': RID('401'), 'center': [BOX_PLATE[0], BOX_SIZE / 2, BOX_PLATE[1]], 'plates': [PLATE]},
    }},
        BOX2: {'start': 'west', 'spots': {
            'west': {'room': RID('404'), 'center': [BOX2_WEST, BOX_SIZE / 2, TRK_Z]},
            'edge': {'room': RID('404'), 'center': [BOX2_EDGE, BOX_SIZE / 2, TRK_Z], 'plates': [PLATE2]},
            'plate': {'room': RID('404'), 'center': [BOX2_PLATE, BOX_SIZE / 2, TRK_Z], 'plates': [PLATE2]},
        }}},
    'notes_B': 'Box_B401 moves only along -x inside the 401 alcove (pushes mouth->mid->plate, never back: the player '
               'cannot get behind (or onto) a 1.4 m box in a 1.7 m alcove between 2.2 m cabinets). The legacy model lets a box jump '
               'between any two spots of its room; the extra reverse moves only add states, never remove dead ones. '
               'Box_B404 slides both ways along x on its 404 track (end curbs and a rail the player steps over), so the '
               'free-move model is exact for it; "edge" = the first position that presses Plate_404.',
}


def apply(z):
    # ---- corridor doors: 401 and 404 locked, 403's becomes a circuit door, 402's stays an open doorway
    z.lock('401')
    z.lock('404')
    z.lock('403')
    z.link(S('403', 'n'), S('G4', 's3'))
    for sid in (S('403', 'n'), S('G4', 's3')):
        z.door_of(sid)['powered'] = False
    # ---- suites: 401 <-> 402 circuit door (prep-room door), 403 <-> 404 open doorway
    z.fixed_pair('401', 'East', 1.5, '402', 'West', 1.5, 'e', 'w',
                 extra_a={'powered': False}, extra_b={'powered': False})
    z.doorway('403', 'East', 2.0, '404', 'West', 2.0, tag_a='e', tag_b='w')
    # ---- 402: red ceiling hatch (light-only door), sensor under its beam
    z.add_door('402', {'socketId': S('402', 'rC'), 'wall': 'Ceiling', 'offset': HATCH402[0],
                       'kind': 'Reconfigurable', 'offsetZ': HATCH402[1], 'up': 'North'})
    z.fixture('402', {'id': SENSOR, 'type': 'Sensor', 'face': 'Floor', 'center': V(SENSOR402[0], 0.0, SENSOR402[1]),
                      'powers': list(CIRCUIT)})
    # ---- partition window 403 West / 402 East (same offset / height on both faces of the touching walls)
    for short, wall in (('403', 'West'), ('402', 'East')):
        z.room(short)['windows'].append(window(wall, -1.0, 1.0, 2.0, 1.6))
    # ---- 401: cabinet alcove against the west wall, plate at its back, the box in its mouth
    length = ALC_X1 + 4.0
    for side in (-1, 1):
        zc = ALC_Z + side * (ALC_HW + CAB_D / 2)
        z.fixture('401', {'id': f'Cabinet_401_{"N" if side > 0 else "S"}', 'type': 'Block', 'look': 'shelf',
                          'center': V(-4.0 + length / 2, CAB_H / 2, zc), 'size': V(length, CAB_H, CAB_D)})
    z.fixture('401', {'id': 'Tray_401', 'type': 'Tray', 'face': 'Floor',
                      'center': V(-4.0 + TRAY_RIM + TRAY_INNER / 2 + 0.05, 0.0, ALC_Z),
                      'inner': TRAY_INNER, 'rim': TRAY_RIM, 'depth': 0.02,
                      'plate': {'id': PLATE, 'powers': list(CIRCUIT)}})
    z.box(BOX, '401', (BOX_START[0], 0.0, BOX_START[1]), BOX_SIZE)
    # ---- 404 (v0.3): the box track under the beam; its plate powers 403's corridor door only
    xm, xl = (TRK_X0 + TRK_X1) / 2, TRK_X1 - TRK_X0
    zn, zs = TRK_Z + TRK_HW, TRK_Z - TRK_HW
    z.fixture('404', {'id': 'Cabinet_404_S', 'type': 'Block', 'look': 'shelf',
                      'center': V(xm, CAB_H / 2, zs - CAB_D / 2), 'size': V(xl, CAB_H, CAB_D)})
    z.fixture('404', {'id': 'Rail_404_N', 'type': 'Block', 'center': V(xm, RAIL_H / 2, zn + RAIL_W / 2),
                      'size': V(xl, RAIL_H, RAIL_W)})
    for tag, x0 in (('W', TRK_X0), ('E', TRK_X1 - CURB_W)):
        z.fixture('404', {'id': f'Curb_404_{tag}', 'type': 'Block', 'center': V(x0 + CURB_W / 2, RAIL_H / 2, TRK_Z),
                          'size': V(CURB_W, RAIL_H, 2 * TRK_HW)})
    z.fixture('404', {'id': 'Tray_404', 'type': 'Tray', 'face': 'Floor', 'center': V(BOX2_PLATE, 0.0, TRK_Z),
                      'inner': TRAY2_INNER, 'rim': TRAY_RIM, 'depth': 0.02,
                      'plate': {'id': PLATE2, 'powers': list(EXIT_DOOR)}})
    z.box(BOX2, '404', (BOX2_WEST, 0.0, TRK_Z), BOX_SIZE)
