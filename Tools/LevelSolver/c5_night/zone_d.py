"""Zone D night task "moon in the mirror" (镜中月; design Documentation/GDD/c5/zones/Zone_D_Night_MoonRelay_v0.1.md,
user 2026-12-02: scheme B moon well, all recommended answers; contract Documentation/Architecture/Ch5_Night_Amendment.md;
proofs tests/test_c5_night_zone_d.py). Replaces the v0.1 night task (painted bridge F_D_N + Star_D under D3's moon
patch), which a playtest found too direct and left M_D without any night feedback.

At night the moon never reaches M_D (every yaw of [130, 230] puts it on the plate's back or reflects it upwards). The
hall mirror M_H catches the moon in two runs of its range; while it does and the obelisk's shadow (on H1's light plane
y = 0) leaves the frosted grate in the north-west moat pocket of H1 uncovered, the grate is lit. A slanted well under
the grate passes light only along its own axis, so its lower mouth in D2's ceiling throws one fixed steep beam onto
M_D, which then has light: turned to a yaw the day never uses ([206.25, 221]) it lays a cold strip through the 0.8 m
slit over the light-rule surface S_D, and on the far bank at M_D's foot is the night star Star_D.

Nothing is added to the rooms (no fixture, no aperture): the well, and the star on D2's far bank. Day geometry and the
day solution are untouched (the well is night-only).
"""

WELL_ID = 'Well_HD'
STAR_ID = 'Star_D'
UPPER_MIRROR, LOWER_MIRROR = 'M_H', 'M_D'
# Grate_H1: in H1's north-west moat pocket (x -10..-4, z 11..16, floor y -9), above D2's far bank. Moved 0.4 m west of
# the first draft (-6.2): there the stone at the slit head left a 0.75 degree window, against the 5 degree rule.
GRATE_CENTER = (-6.6, 14.6)
GRATE_SIZE = 1.0
GRATE_Y = -9.0                                  # H1 floor top (the grate's own height; the light is judged on PLANE_Y)
PLANE_Y = 0.0                                   # H1's light plane (the shadow surfaces' plane)
MD_CENTER = (-4.6, -12.6, 13.5)                 # M_D's plate centre (gen_c5_monument zone_d)


def well_direction():
    """Unit travel direction of the well's light: from the grate's centre to M_D's plate centre, 6 decimals."""
    d = (MD_CENTER[0] - GRATE_CENTER[0], MD_CENTER[1] - GRATE_Y, MD_CENTER[2] - GRATE_CENTER[1])
    n = sum(c * c for c in d) ** 0.5
    return tuple(round(c / n, 6) for c in d)


# Star_D trigger, D2-local bottom centre / size (like `goal`): the far bank just south of M_D's post, on the slit's
# centre line (world x -5.2..-4.0, z 10.4..11.6, floor -16), seen through the slit from the near bank.
STAR_CENTER = (-4.6, 4.0, 11.0)
STAR_SIZE = (1.2, 2.0, 1.2)


def _v(x, y, z):
    return {'x': float(x), 'y': float(y), 'z': float(z)}


def apply(rooms, extra, night):
    if 'Room_D2' not in rooms or 'Room_H1' not in rooms:
        return
    extra['moonWells'].append({
        'id': WELL_ID, 'time': 'night',
        'catch': {'mirror': UPPER_MIRROR, 'roomId': 'Room_H1', 'center': {'x': GRATE_CENTER[0], 'z': GRATE_CENTER[1]},
                  'size': GRATE_SIZE, 'planeY': PLANE_Y},
        'feeds': LOWER_MIRROR,
        'direction': _v(*well_direction()),
    })
    night['nightStars'].append({
        'id': STAR_ID, 'zone': 'D',
        'trigger': {'roomId': 'Room_D2', 'center': _v(*STAR_CENTER), 'size': _v(*STAR_SIZE)},
    })
