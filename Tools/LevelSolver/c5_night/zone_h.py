"""Zone H night task "catch the moon" (design Documentation/GDD/c5/Level_C5_Night_v0.1.md §3.2; contract
Ch5_Night_Amendment.md §2, §5.5 ②, T4). Proofs: Tools/LevelSolver/tests/test_c5_night_zone_h.py.

At night M_H catches the moon in only two yaw ranges; everywhere else the moat strips are fog.
- NW range: the obelisk's shadow is thrown into the north-west moat corner, onto the night surface S_HNW, and joins
  the island to the new corner platform H1_LandingNW, where the night star Star_H waits (no crank there: the player
  comes back over the same shadow).
- North range: the shadow joins the island to the north platform over S_HN_N (the night copy of S_HN, narrowed).
- The west / east wings are reached at night over two painted night bridges F_HW_N / F_HE_N (emblems on the island).

T4 (1.75 degree night window [-107, -105.25]): at the end of the NW range the moon's shadow grazed S_HN's west edge and
a 2 m jump reached the north platform there. By day S_HN is unchanged (now `time: day`); at night its copy S_HN_N
starts 0.5 m further east, which removes that sliver and keeps the whole north range.

Day: nothing here exists by day except H1_LandingNW, a fixed platform 6 m from the west (z <= 4) and north (x >= -4)
platforms; no day shadow reaches it (the proofs pin the day windows), so it cannot be reached by day."""

# H1 sits at world (0, -9, 0): fixture centres are room-local (y = world y + 9); x / z equal world x / z.
LANDING_NW = (-13.0, 13.0)                 # centre x / z: x -16..-10, z 10..16, top = ring level (world y 0)
S_HNW = (-9.0, -6.0, 6.0, 9.0)             # night shadow surface in the NW moat corner (xMin, xMax, zMin, zMax)
S_HN_NIGHT_XMIN = -3.5                     # S_HN_N = S_HN's rectangle (x -4..4, z 5..11) from x -3.5
BRIDGE_W = {'from': (-5, 0, -2), 'to': (-11, 0, -2), 'eye': (-4.5, 1.65, 2.5), 'lookAt': (-8, 0, -2)}
BRIDGE_E = {'from': (5, 0, -2), 'to': (11, 0, -2), 'eye': (4.5, 1.65, 2.5), 'lookAt': (8, 0, -2)}


def _v(x, y, z):
    return {'x': float(x), 'y': float(y), 'z': float(z)}


def _surface(sid, x0, x1, z0, z1, time):
    return {'id': sid, 'roomId': 'Room_H1', 'rule': 'Shadow', 'y': 0.0,
            'area': {'xMin': float(x0), 'xMax': float(x1), 'zMin': float(z0), 'zMax': float(z1)},
            'pitReturn': 'Pit_H', 'mirror': 'M_H', 'time': time}


def _bridge(fid, b):
    return {'id': fid, 'shape': 'Bridge', 'time': 'night', 'from': _v(*b['from']), 'to': _v(*b['to']), 'width': 1.6,
            'pit': 'Pit_H', 'eye': _v(*b['eye']), 'lookAt': _v(*b['lookAt'])}


def apply(rooms, extra, night):
    rooms['Room_H1']['fixtures'].append({'id': 'H1_LandingNW', 'type': 'Block', 'center': _v(LANDING_NW[0], 4.5, LANDING_NW[1]),
                                         'size': _v(6, 9, 6)})
    hn = next(s for s in extra['shadowSurfaces'] if s['id'] == 'S_HN')
    hn['time'] = 'day'                                   # same rectangle by day; at night S_HN_N below
    a = hn['area']
    extra['shadowSurfaces'] += [
        _surface('S_HN_N', S_HN_NIGHT_XMIN, a['xMax'], a['zMin'], a['zMax'], 'night'),
        _surface('S_HNW', *S_HNW, 'night'),
    ]
    extra['figures'] += [_bridge('F_HW_N', BRIDGE_W), _bridge('F_HE_N', BRIDGE_E)]
    night['nightStars'].append({'id': 'Star_H', 'zone': 'H', 'trigger': {
        'roomId': 'Room_H1', 'center': _v(LANDING_NW[0], 9, LANDING_NW[1]), 'size': _v(3, 1, 3)}})
