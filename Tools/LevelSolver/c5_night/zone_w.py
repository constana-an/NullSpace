"""Zone W night task (Level_C5_Night_v0.1.md §3.3)."""


def apply(rooms, extra, night):
    # In pose 4, the central moon ray through Sky_W3 hits the west wall here.
    rooms['Room_W3']['fixtures'].append({
        'id': 'Moon_W3', 'type': 'Sensor', 'face': 'West',
        'center': {'x': -4, 'y': 7.04, 'z': -3.30},
    })
    night['nightStars'].append({'id': 'Star_W', 'zone': 'W', 'sensor': 'Moon_W3', 'when': 'lit'})
