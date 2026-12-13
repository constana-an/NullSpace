"""Offline checks, no Unity launch. Run from the repository root."""
import copy
import json
import unittest

from measure import ROOT, differences, extract, gate
from prepare import prepare, sub
from routes import routes


class StudyTests(unittest.TestCase):
    def test_project_guard(self):
        with self.assertRaises(ValueError):
            prepare(ROOT)
        with self.assertRaises(ValueError):
            sub("x x", "x", "too many")
        with self.assertRaises(ValueError):
            sub("abc", "d", "none")

    def test_layout(self):
        data = json.loads((ROOT/'Assets/_Project/Data/Levels/Level_C6_SnowInn.json').read_text())
        rooms={r['roomId']:r for r in data['rooms']}
        for key,x,y,z in [('Room_HALL',40,0,0),('Room_UP',0,2.5,60),('Room_GUESTC',-40,2.5,60)]:
            self.assertEqual(rooms[key]['position'],dict(x=x,y=y,z=z))
        strip=rooms['Room_HALL']['iceFloors'][0]
        self.assertEqual((strip['id'],strip['center']['z'],strip['size']['z']),('IceF_HALL_1',-2,1.2))
        self.assertEqual([a['id'] for a in data['acts']],['dusk','night','dawn'])
        self.assertIn(dict(a='Socket_UP_03',b='Socket_GUESTC_02'),data['acts'][1]['connections'])
        self.assertIn(dict(id='Socket_UP_03',enabled=False),data['acts'][2]['sockets'])

    def test_separate_samples(self):
        self.assertFalse(any(s.startswith('shot') for s in routes['timing']))
        self.assertFalse(any(s.startswith('meter') for s in routes['interior']))
        self.assertEqual([s for s in routes['interior'] if s.startswith('act24')],['act24 1','act24 2'])
        self.assertEqual(sum(s.startswith('shot ') for s in routes['interior']),12)

    def test_gate_rejects_missing_metrics(self):
        ideal=dict(all=0,ice_right=0,ice_left=0,nearP95=.1,nearMin=90,nearShift=0,farShift=0)
        good={mode:ideal.copy() for mode in ('still','strafe','pan')}
        baseline=copy.deepcopy(good)
        baseline['pan'].update(all=2,ice_right=4,ice_left=2,nearP95=.2)
        self.assertTrue(all(gate(baseline,good).values()))
        for mode,key,value in [('pan','nearP95',None),('pan','nearMin',59),('still','all',.001),
                               ('pan','ice_right',2.81),('pan','ice_left',2.1),('strafe','farShift',None)]:
            trial=copy.deepcopy(good)
            trial[mode][key]=value
            self.assertFalse(all(gate(baseline,trial).values()))

    def test_paired_sign(self):
        a={'near':[0,-1,1],'far':[0,2,4]}
        b={'near':[1,0,2],'far':[-1,1,3]}
        self.assertEqual(differences(a,b),{'nearShift':1,'farShift':-1})

    def test_local_history_if_present(self):
        ice=ROOT/'Builds/Visual12/Evidence/03-ice/r10b-67340c4f'
        last=ROOT/'Builds/Visual17/Evidence/inn-080fcb2e/ice/r2data'
        if not ice.exists() or not last.exists():
            self.skipTest('requires original measurement tables')
        base,positions=extract(ice/'measure-A-01','pan-A-01','pan')
        rerun,points=extract(last,'r2-A-01','pan')
        self.assertEqual(positions,points)
        self.assertEqual(base['ice_right'],.376013)
        self.assertEqual(base['nearP95'],rerun['nearP95'])
        self.assertAlmostEqual(base['nearP95'],.298642,places=6)
        prior,trial=extract(ice/'measure-65536-01','pan-65536-01','pan')
        self.assertLess(prior['ice_right'],.7*base['ice_right'])
        self.assertGreaterEqual(prior['nearP95'],base['nearP95'])
        for mode in ('still','strafe','frozen_pan'):
            reference,_=extract(ice/'measure-control-A-01','control-A-01',mode)
            self.assertGreater(reference['nearMin'],60)


if __name__=='__main__':
    unittest.main()
