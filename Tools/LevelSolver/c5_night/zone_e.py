"""Zone E night task (design Documentation/GDD/c5/Level_C5_Night_v0.1.md §3; contract Ch5_Night_Amendment.md).
Eclipse: a low moon hole in E1's east wall throws a moonlit disc on E1's floor at nightfall. Scaling E4 to x2 puts
its envelope across the inverse moon ray (aperture occlusion, §4.5) and the disc goes dark: Star_E (when dark)."""


def V(x, y, z):
    return {'x': float(x), 'y': float(y), 'z': float(z)}

HOLE = dict(offset=-3.6, elevation=0.8, size=0.6)   # E1-local, east wall (offset along +Z), centre height
SENSOR = 'Sensor_E1_Moon'
SENSOR_AT = (9.23, -2.05)                           # E1-local floor point the moon lands on (traced, see the test)


def apply(rooms, extra, night):
    e1 = rooms['Room_E1']
    e1.setdefault('apertures', []).append({'id': 'Moon_E1', 'wall': 'East', **HOLE, 'occlusion': True})
    e1.setdefault('fixtures', []).append(
        {'id': SENSOR, 'type': 'Sensor', 'face': 'Floor', 'center': V(SENSOR_AT[0], 0, SENSOR_AT[1])})
    night['nightStars'].append({'id': 'Star_E', 'zone': 'E', 'sensor': SENSOR, 'when': 'dark'})
