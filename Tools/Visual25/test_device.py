"""Offline runner validation with a tiny artificial timeline. Never treated as player results."""
from pathlib import Path
from tempfile import TemporaryDirectory
from unittest import TestCase, main
import device as m

class Validate(TestCase):
    def setUp(self):
        tmp=TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        d=self.d=Path(tmp.name)
        m.write(d/'result.json',dict(rc=0,overlap=False))
        m.write(d/'setup.json',dict(route='ch1',requested=[1920,1080],profile='default',steps=['start22'],duration=38))
        (d/'events22.csv').write_text('frame,t,event,detail\n4,0,step,start22\n4,0,window,\n')
        (d/'trace22.csv').write_text('frame,t,ms,focus,x,y,z,room\n'+''.join(f'{i},{i*19},{v},True,0,0,0,r\n' for i,v in enumerate([87,18,19,22,86],4)))
        (d/'run.log').write_text('[Tour] start 1920x1080 vSync=1\naa override smaa-high -> SubpixelMorphologicalAntiAliasing/High\n[Scale25] screen=1920x1080 target=1920x1080 detail=Default mode=Windowed hz=60 scale=1.000 aa=SubpixelMorphologicalAntiAliasing/High samples=1 gpu=test api=test\n[Tour] PASS\n')

    def test_deadline(self):
        r=m.info(self.d,'time')
        self.assertEqual((r['frames'],r['peak'],r['elapsed']),(3,22,59))

    def test_exclusions(self):
        for file,a,b in [('run.log','PASS','PASS\n[Record]'),('run.log','target=1920','target=1600'),
                         ('trace22.csv','True','False'),('trace22.csv','7,133,','7,400,'),('trace22.csv','6,','9,'),('events22.csv','start22','shot x'),
                         ('run.log','PASS','PASS\nfocus=lost'),('run.log','Default','Performance')]:
            p=self.d/file
            orig=p.read_text()
            with self.subTest(item=a):
                p.write_text(orig.replace(a,b))
                with self.assertRaises(ValueError):m.info(self.d,'time')
            p.write_text(orig)

    def test_plan(self):
        self.assertEqual(len(list(m.jobs('base'))),18)
        self.assertEqual(len(list(m.jobs('action'))),15)
        for route,profile,mode,name,flags in m.jobs('base'):
            self.assertEqual(profile,'default')
            steps=m.ROUTES[route]['steps']
            self.assertEqual(steps.count('start22'),int(route!='ch7'))
            self.assertFalse(any(s.startswith('shot ') for s in steps))
if __name__=='__main__':main()
