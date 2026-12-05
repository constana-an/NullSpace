"""Impossible spaces in Level_C4_School (Documentation/GDD/Impossible_Spaces_v0.1.md §8.4 / §8.10 / §9.1, ch4 placement
§11): the sixth floor of a five-storey building.

  zone R 「六楼」 (#12 不存在的六楼 + #8 地图说漏嘴): Room_601, plus the 5F storeroom Room_504 (moved out of zone A).
  zone S 「六楼走廊」 (#17 影子不会骗人): Room_H6 (corridor) and three look-alike classrooms Room_602 / 603 / 604.

Copy space. None of these rooms can stand where the player believes them to be (above 504 there is the roof), so they
stand far east, in a copy of the school: physical = perceived + COPY. The style (SchoolSets.json) clones the compiled
exterior and the real rooms' shells by COPY, so 601's windows look down on the school's own roof and yard from one
storey higher. The scanner plan draws every one of them on a sixth storey over the fifth (room planOffset; storeys of
relocated rooms are counted only after the player has been in them, so the plan says "storey 6 / 5" only in 601).

Room geometry shared by the main generator (room boxes, apertures, cross-zone doors: interface) and the zone modules
zone_r.py / zone_s.py (red hatches, sensors, boxes, signs).
"""
from .common import BAYS, GAL_X, GAL_Z, H, SUN

COPY = (1000.0, 0.0, 0.0)

# ---------------- zone R: 601 over 504
Y6 = 20.5                                   # 504's ceiling slab top is 20.25: 601's floor top sits on it
P601 = (BAYS[3] + COPY[0], Y6, 0.0)         # physical; perceived = (25.5, 20.5, 0) right over 504
SIZE601 = (8.0, H, 8.0)
DOOR601 = 2.5                               # 601_n: north wall, east of centre (front door by the east blackboard)
# Sky_601 (ceiling aperture, 0.6) -> its column crosses the floor-hatch plane (slab centre, y -0.125) at
# SKY601 + 0.5 * (3.625 + 0.125) = SKY601 + 1.875, i.e. at (-0.9375, -0.9375): inside 601_rF (centre (-1, -1)).
SKY601 = (-2.8125, -2.8125)
HATCH601 = (-1.0, -1.0)                     # 601_rF (Floor, red, up North)
HATCH504 = (-1.5, -0.5)                     # 504_rC (Ceiling, red, up North): same 'up' -> identity map
# Leaving 504_rC at its centre + (0.0625, 0.0625) (ceiling slab centre y 4.125), the column drops 4.125 m: + 2.0625.
SENSOR504 = (HATCH504[0] + 0.0625 + 2.0625, HATCH504[1] + 0.0625 + 2.0625)   # (0.625, 1.625)
DOOR504E = 2.0                              # 504_e: east wall (exterior), z +2.0

# ---------------- zone S: corridor H6 + three twins (same physical x / z, stacked 30 m apart: no window sees another)
PH6 = (1100.0, 150.0, 40.0)
SIZEH6 = (22.0, H, 3.0)
H6_DOORS = (-3.0, 3.0, 9.0)                 # south wall: s1 -> 602, s2 -> 603, s3 -> 604
TWIN_SIZE = (8.0, H, 8.0)
# Window wall (the twin's "south" in its own canonical frame) in world terms. The sun (SUN, from the south-west) shines
# into a room only through a south or west wall: of the three only 604 faces it. Entered from H6's south doors: 604
# without a turn, 602 turned 90 degrees, 603 turned 180 degrees; from the doorway they look the same.
TWINS = {'602': ('East', 180.0), '603': ('North', 210.0), '604': ('South', 240.0)}
TWIN_X, TWIN_Z = 1100.0, 0.0
SUNNY = '604'

# Canonical twin (window wall = local South, entry = local North). Room-local x, z.
T_DOOR = -2.5                               # entry door offset on the canonical north wall
T_WINDOWS = ((-2.25, 2.5), (2.25, 2.5))     # canonical south wall high windows: (offset, width), sill 2.0, h 1.2
T_SILL, T_WIN_H = 2.0, 1.2
T_VENT = (0.0, 1.0)                         # canonical south wall vent (aperture 0.6): offset, centre height
VENT = 0.6
# The vent's column enters at the inner face (z -4) at height 1.0 and lands 0.5 m east / north: (0.5, -3.5).
T_SENSOR = (0.5, -3.45)
BOX = 1.4
T_BOX = (0.5, -3.29)                        # bottom centre: on the sensor, 0.01 m off the window wall, plugs the vent
T_BOX_EAST, T_BOX_WEST = (2.0, -3.29), (-1.2, -3.29)    # pushed clear of the column (its x span is -0.3 .. 0.8)

# Plan: where each room is drawn (perceived floor-top centre). The twins over 501 / 502 / 503, the corridor over G5.
DRAWN = {'601': (BAYS[3], Y6, 0.0), 'H6': (GAL_X, Y6, GAL_Z),
         '602': (BAYS[0], Y6, 0.0), '603': (BAYS[1], Y6, 0.0), '604': (BAYS[2], Y6, 0.0)}


def physical(short):
    if short == '601':
        return P601
    if short == 'H6':
        return PH6
    return (TWIN_X, TWINS[short][1], TWIN_Z)


def plan_offset(short):
    p, d = physical(short), DRAWN[short]
    return tuple(d[i] - p[i] for i in range(3))


# canonical -> world wall / room-local point, per window-wall direction
_ROT = {'South': lambda x, z: (x, z), 'East': lambda x, z: (-z, x), 'North': lambda x, z: (-x, -z),
        'West': lambda x, z: (z, -x)}
_WALL_DIR = {'North': (0, 1), 'South': (0, -1), 'East': (1, 0), 'West': (-1, 0)}
_DIR_WALL = {v: k for k, v in _WALL_DIR.items()}


def twin_point(short, x, z):
    return _ROT[TWINS[short][0]](x, z)


def twin_wall(short, canonical_wall):
    dx, dz = _WALL_DIR[canonical_wall]
    return _DIR_WALL[tuple(int(round(c)) for c in _ROT[TWINS[short][0]](dx, dz))]


def twin_offset(short, canonical_wall, offset):
    """Offset along the rotated wall of a point at `offset` along the canonical wall (N/S along +x, E/W along +z)."""
    dx, dz = _WALL_DIR[canonical_wall]
    if canonical_wall in ('North', 'South'):
        px, pz = offset, dz * 4.0
    else:
        px, pz = dx * 4.0, offset
    wx, wz = twin_point(short, px, pz)
    return wx if twin_wall(short, canonical_wall) in ('North', 'South') else wz


def sun_faces(wall):
    """True if the sun shines in through a wall facing this way (light travels along SUN)."""
    dx, dz = _WALL_DIR[wall]
    return dx * SUN[0] + dz * SUN[2] < 0
