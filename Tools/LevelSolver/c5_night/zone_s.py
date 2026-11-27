"""Zone S night task: look south from inside S1 to reveal the ramp to the moon ledge."""


def apply(rooms, extra, night):
    from gen_c5_monument import V, block

    yard = rooms['Room_S1']
    yard['fixtures'].append(block('S1_MoonLedge', -5, 3, -10, 2, 6, 3))
    origin = yard['position']

    def world(x, y, z):
        return V(origin['x'] + x, origin['y'] + y, origin['z'] + z)

    extra['figures'].append({
        'id': 'F_S3', 'shape': 'Bridge', 'time': 'night',
        # Run across the view so upper strokes project onto the south wall beyond the ramp.
        'eye': world(0.6, 1.65, 12.6), 'lookAt': world(-0.5, 3, -10),
        'from': world(3, 0, -10), 'to': world(-4, 6, -10), 'width': 1.6,
    })
    night['nightStars'].append({
        'id': 'Star_S', 'zone': 'S',
        'trigger': {'roomId': 'Room_S1', 'center': V(-5, 6, -10), 'size': V(1.5, 1, 1.5)},
    })
