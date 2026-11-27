"""Zone S night task: look south from inside S1 to reveal the ramp to the moon ledge."""


def apply(rooms, extra, night):
    from gen_c5_monument import V, block

    yard = rooms['Room_S1']
    yard['fixtures'].append(block('S1_MoonLedge', 5, 3, -13, 4, 6, 2))
    origin = yard['position']

    def world(x, y, z):
        return V(origin['x'] + x, origin['y'] + y, origin['z'] + z)

    extra['figures'].append({
        'id': 'F_S3', 'shape': 'Bridge', 'time': 'night',
        'eye': world(0.6, 1.65, 12.6), 'lookAt': world(5, 2.5, -8),
        'from': world(5, 0, -4), 'to': world(5, 6, -12), 'width': 1.6,
    })
    night['nightStars'].append({
        'id': 'Star_S', 'zone': 'S',
        'trigger': {'roomId': 'Room_S1', 'center': V(5, 6, -13), 'size': V(1.5, 1, 1.5)},
    })
