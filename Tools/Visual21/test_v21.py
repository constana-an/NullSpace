import json
from pathlib import Path
import re
import unittest

import analyze
import prepare
import routes
import retry


class Delivery(unittest.TestCase):
    def test_reject_source_checkout(self):
        with self.assertRaises(ValueError):
            prepare.copy_changes(prepare.BASE)

    def test_no_behavioral_rewrite(self):
        for path,patcher in [(prepare.CONTROLLER,prepare.controller),(prepare.SHADER,prepare.shader)]:
            initial=(prepare.BASE/path).read_text()
            result=patcher(initial)
            self.assertEqual(result.count('{'),result.count('}'))
            if path==prepare.CONTROLLER:
                restored='\n'.join(row for row in result.split('\n') if 'V21Trace.' not in row)
            else:
                restored=result.replace((prepare.HERE/'Gallery.hlsl').read_text()+'\n','')
                restored=restored.replace('            float _NS21Gallery;\n\n','')
            self.assertEqual(restored,initial)

    def test_arity_and_separation(self):
        source=(prepare.BASE/'Assets/_Project/Scripts/Puzzles/BuildTourShots.cs').read_text()
        arities={k:(int(a),int(b)) for k,a,b in re.findall(r'\["(\w+)"\] = \((\d+), (\d+)\)',source)}
        arities.update({'pan22':(3,3),'start22':(0,0)})
        for name,path in routes.steps():
            for step in path:
                parts=step.split()
                a,b=arities[parts[0]]
                self.assertTrue(a<=len(parts)-1<=b,step)
                if name in ('rotation','school'):
                    self.assertNotIn(parts[0],['shot','roompose'])
            shots=[step for step in path if step.startswith('shot ')]
            self.assertEqual(len(shots),len(set(shots)))

    def test_east_reference_preserved(self):
        original=json.loads((routes.TOURS/'hall-motion.json').read_text())['steps']
        n=original.index('shot finish')+1
        motion=dict(routes.steps())['hall']
        self.assertEqual(motion[:n],original[:n])
        self.assertEqual(motion.index('shot westFinish')-motion.index('shot westStart'),53)

    def test_geometry(self):
        level=json.loads((prepare.BASE/'Assets/_Project/Data/Levels/Level_C4_School.json').read_text())
        gallery=next(room for room in level['rooms'] if room['roomId']=='Room_G4')
        self.assertEqual(gallery['position'],{'x':12.75,'y':12.0,'z':6.0})
        self.assertEqual(gallery['size'],{'x':33.5,'y':3.5,'z':3.0})
        centres=[w['offset']+12.75 for w in gallery['windows'] if w['wall']=='North']
        self.assertEqual(centres,[0,8.5,17,25.5])

    def test_replacement_inputs(self):
        base=Path('/sample')
        self.assertEqual(len(set(retry.TASKS)),17)
        for key in retry.TASKS:
            d=base/'retry-1/attempt1'/key
            args=retry.args_for(Path('player'),d,base)
            self.assertEqual('-record' in args,key.startswith(('film/','solve/')))
            self.assertEqual('-v21Trace' in args,key.startswith('time/'))
            self.assertEqual('-v21Study' in args,'study' in key)
            if key.startswith('solve/'):
                self.assertEqual(args[args.index('-operaCandidateProfile')+1],str(d/'profile'))
                self.assertEqual(args[args.index('-record')+1],str(d/'raw'))
            else:
                self.assertIn(args[args.index('-tourShots')+1],[str(base/'routes'/(name+'.json')) for name,_ in routes.steps()])
            if key.startswith('film/'):
                self.assertEqual(args[args.index('-record')+1],str(d/'movie'))

    def test_stats(self):
        record=analyze.stats([16.67]*95+[26,27,33.3,34,50])
        self.assertEqual((record['p95'],record['p99'],record['over25'],record['over33']),(26,50,5,2))


if __name__=='__main__':
    unittest.main()
