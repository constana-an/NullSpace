"""Zone S · 六楼走廊 / 6th Floor Corridor (Room_H6, Room_602 / 603 / 604). Impossible spaces #17 影子不会骗人
(Documentation/GDD/Impossible_Spaces_v0.1.md §9.1, §11; geometry: sixth_floor.py).

Interface (main generator): room boxes in copy space (stacked 30 m apart), each twin's low vent (aperture 0.6, centre
1.0 m up its window wall), H6's north windows, plan offsets (twins drawn over 501-503, the corridor over G5);
Socket_504_e <-> Socket_H6_w (powered by zone R), Socket_H6_x <-> Socket_Q5_n (powered here).

Zone content (this module): three look-alike classrooms off the corridor's south side. Seen from its doorway each is
the same room: blackboard on the left, desks, two high windows on the far wall and a low vent between them, plugged by
a 1.4 m box that stands on a sun sensor. The doors turn you: 602 by 90 degrees, 603 by 180, 604 not at all. Only a
window wall that faces the real south (or west) lets the afternoon sun in: 604. The boxes hide the vents, so the only
tell is the sun itself: 604 has warm patches of sunlight on its floor (and the vent's beam once the box moves), the
other two none. Push 604's box sideways (either way): the sun lands on its sensor, which powers the corridor's east
door (back to the shaft at Q5) and the 1F / 2F landing doors (on to zones C and L). The other two sensors are wired
the same way and can never be lit.

Exit condition (solve.py): --zone S --zone-goal-light Sensor_604.
"""
from .common import S, RID, V, door, window
from . import sixth_floor as SIX

ZONE = 'S'
STUBBED = False

POWERS = [S('H6', 'x'), S('Q5', 'n'), S('Q1', 'e'), S('G1', 'w'), S('Q2', 'e'), S('G2', 'w')]


def box_id(short):
    return f'Box_S{short}'


def sensor_id(short):
    return f'Sensor_{short}'


_SX, _SZ = SIX.twin_point(SIX.SUNNY, *SIX.T_BOX_EAST)
SOLVED = {'boxes': {box_id(SIX.SUNNY): (RID(SIX.SUNNY), (_SX, 0.0, _SZ))}}


def _spot(short, xz, plates=None):
    x, z = SIX.twin_point(short, *xz)
    return {'room': RID(short), 'center': [x, SIX.BOX / 2, z]}


SIDECAR = {
    'boxSpots': {box_id(s): {'start': 'vent', 'spots': {
        'vent': _spot(s, SIX.T_BOX), 'east': _spot(s, SIX.T_BOX_EAST), 'west': _spot(s, SIX.T_BOX_WEST)}}
        for s in SIX.TWINS},
    'notes_S': 'Each twin box slides along its window wall (canonical x): from the vent either way; the free-move model '
               'is exact (open floor in front of the wall).',
}


def apply(z):
    for i, short in enumerate(SIX.TWINS):
        # corridor door i -> the twin's entry (canonical north wall, offset T_DOOR)
        z.fixed_pair('H6', 'South', SIX.H6_DOORS[i], short, SIX.twin_wall(short, 'North'),
                     SIX.twin_offset(short, 'North', SIX.T_DOOR), f's{i + 1}', 'd')
        for off, w in SIX.T_WINDOWS:
            z.window(short, SIX.twin_wall(short, 'South'), SIX.twin_offset(short, 'South', off), SIX.T_SILL, w,
                     SIX.T_WIN_H)
        x, zz = SIX.twin_point(short, *SIX.T_SENSOR)
        z.fixture(short, {'id': sensor_id(short), 'type': 'Sensor', 'face': 'Floor', 'center': V(x, 0.0, zz),
                          'powers': list(POWERS)})
        bx, bz = SIX.twin_point(short, *SIX.T_BOX)
        z.box(box_id(short), short, (bx, 0.0, bz), SIX.BOX)
    # signs: the corridor's room numbers over the doors (H6 south wall, inner face z = PH6.z - 1.5), read looking south
    hx, hy, hz = SIX.PH6
    for i, short in enumerate(SIX.TWINS):
        z.sign({'roomId': RID('H6'), 'text': short, 'position': V(hx + SIX.H6_DOORS[i], hy + 2.75, hz - 1.45),
                'yawDegrees': 180.0, 'letterHeight': 0.2})
    z.sign({'roomId': RID('H6'), 'text': '六楼  6F', 'position': V(hx - 10.95, hy + 2.75, hz + 0.9),
            'yawDegrees': -90.0, 'letterHeight': 0.2})
