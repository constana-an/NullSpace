import unittest

from measure import handoff, route, stats, window


def interval(start, count, ms=16.67):
    return [dict(frame=i, ms=ms, room='HALL', x='0', y='0', z='0')
            for i in range(start, start+count)]


class Measures(unittest.TestCase):
    def test_boundary(self):
        frames = interval(10, 8)
        frames[3]['ms'] = 80
        self.assertEqual(window(frames, 10, 50), frames[1:4])
        self.assertEqual(stats(window(frames, 10, 50))['peakFrame'], 13)

    def test_short(self):
        with self.assertRaises(ValueError):
            window(interval(0, 60), 0, 1000)

    def test_missing_origin(self):
        with self.assertRaises(ValueError):
            window(interval(1, 100), 0, 1000)

    def test_late_spike(self):
        frames = interval(1, 350)
        frames[234]['ms'] = 120
        log = '[InnGraph] ready=True warmed=60/60 handoff scene=Level_C6_SnowInn movementReadyMs=580'
        events = [dict(frame=2, t=t, event=name, detail=detail)
                  for t, (name, detail) in enumerate([
                      ('click', ''), ('sourcesBegin', ''), ('sourcesEnd', ''),
                      ('enqueueBegin', ''), ('enqueueEnd', ''),
                      *[(name, 'Socket_YARD_S') for name in
                        ('captureBegin', 'renderBegin', 'renderEnd', 'captureEnd')],
                      ('camera', ''), ('firstEnd', ''),
                      *[(name, 'SnowInnPalette_DuskMajor') for name in
                        ('workerStart', 'workerDone', 'uploadBegin', 'uploadEnd')],
                      ('playing', ''), ('bed', '')])]
        result = handoff(log, frames, events)
        self.assertEqual((result['slow1'], result['slow5'], result['peakFrame']), (0, 1, 235))

    def test_thresholds(self):
        frames = interval(1, 100)
        frames[45]['ms'] = 33.3
        frames[60]['ms'] = 50
        frames[75]['ms'] = 50.01
        s = stats(frames)
        self.assertEqual((s['over33'],s['over50']), (2,1))

    def test_route(self):
        events = [dict(frame=100,event='window')]
        frames = interval(50,6000)
        self.assertEqual(route('', frames, events)['n'], 5399)
        for action in ('feet','face','roompose','shot'):
            with self.assertRaises(ValueError):
                route('', frames, events+[dict(frame=101,event='step',detail=action)])

    def test_other_monitor(self):
        with self.assertRaises(ValueError):
            stats(interval(1,180,5.55))


if __name__=='__main__':
    unittest.main()
