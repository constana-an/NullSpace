"""Zone D night task "only night light" (design Documentation/GDD/c5/Level_C5_Night_v0.1.md §3.5; contract
Documentation/Architecture/Ch5_Night_Amendment.md; proofs tests/test_c5_night_zone_d.py).

At night the moon never reaches M_D (every yaw of [130, 230] puts the moon on the mirror's back or reflects it
upwards), so the light-rule surface S_D is all fog and the day's light strip is gone. What is left are night pieces
painted on the screen piers and the chasm walls beside the 0.8 m slit: from the eye on the near bank, at the end where
the day's strip lands, they assemble into a narrow glowing bridge F_D_N that runs along the slit's centre line, through
the 4.75 m slit passage, to the far bank. The plank fills the slit exactly (contract §10 T1: 0.8 m, as the day strip).

North bank -> D3: the moon also comes in through D3's skylight Sky_D3 (facing 0.407 > 0.2) and lands as a moon patch
on D3's north wall about 2.5 m up; standing under it lights the night star Star_D (a trigger, so no sensor and no lock:
the third lock source D3_Sensor stays dark at night and is held only by its latch).

Nothing is added to the rooms (no fixture, no aperture): only the figure and the star. Day geometry and the day
solution are untouched.
"""

BRIDGE_ID = 'F_D_N'
STAR_ID = 'Star_D'
BANK_Y = -16.0                                  # crypt bank top (world): D2 floor -20 + gen_c5_monument.D_BANK
SLIT = (-5.0, -4.2)                             # gen_c5_monument.D_SLIT (the plank fills it)
NEAR_EDGE, FAR_EDGE = -7.0, 7.0                 # chasm edges (z, world): near bank z -10..-7, far bank z 7..15
# The plank stops 0.2 m short of the far edge: a stone left on the slit head (centre z 8.0, 1.4 m) is then
# 1.2 m from the bridge's centre line end, clear of the §10 B "no box on a time-gated surface" test
# (width / 2 + size / 2 = 1.1 m). The Unity plank adds PlankOverhang / 2 = 0.3 m at each end, so it still
# overlaps both banks (z -7.3 .. 7.1).
BRIDGE_TO_Z = 6.8
EYE_Z = -8.75                                   # stand point on the near bank (z -10..-7), on the slit's centre line
EYE_HEIGHT = 1.65                               # PlayerTuning.eyeHeight
# Star_D trigger, D3-local bottom centre / size (like `goal`): the floor under the moon patch on the north wall.
STAR_CENTER = (0.4, 0.0, 2.3)                   # x -0.2 .. 1.0 (clear of the niche block x >= 1.0), z 1.6 .. 3.0
STAR_SIZE = (1.2, 2.0, 1.4)


def bridge_rect():
    """The night plank as authored: (xMin, xMax, zMin, zMax, top y), world."""
    return SLIT[0], SLIT[1], NEAR_EDGE, BRIDGE_TO_Z, BANK_Y


def _v(x, y, z):
    return {'x': float(x), 'y': float(y), 'z': float(z)}


def apply(rooms, extra, night):
    if 'Room_D2' not in rooms or 'Room_D3' not in rooms:
        return
    cx = round((SLIT[0] + SLIT[1]) / 2, 6)
    extra['figures'].append({
        'id': BRIDGE_ID, 'shape': 'Bridge', 'time': 'night',
        'from': _v(cx, BANK_Y, NEAR_EDGE), 'to': _v(cx, BANK_Y, BRIDGE_TO_Z),
        'width': round(SLIT[1] - SLIT[0], 6), 'pit': 'Pit_D',
        'eye': _v(cx, BANK_Y + EYE_HEIGHT, EYE_Z), 'lookAt': _v(cx, BANK_Y, 0.0),
    })
    night['nightStars'].append({
        'id': STAR_ID, 'zone': 'D',
        'trigger': {'roomId': 'Room_D3', 'center': _v(*STAR_CENTER), 'size': _v(*STAR_SIZE)},
    })
