import unittest
from unittest.mock import patch
from pathlib import Path

import prepare
import run
import measure as m

V21 = m.ROOT / 'Builds/Visual21/Evidence/tutorial-fb8b2cd2/retry-1'


class Check(unittest.TestCase):
    def test_guard(self):
        with self.assertRaises(ValueError):
            prepare.apply(prepare.REPO)

    def test_scoped(self):
        src = prepare.REPO
        lines=(src / prepare.LINES).read_text()
        hud=(src / prepare.HUD).read_text()
        study=prepare.lines(lines)
        self.assertIn('go.SetActive(false);',study)
        self.assertIn(lines[lines.index('        void Line('):],study)
        self.assertIn(lines[:lines.index('        void Line(')],study)
        self.assertIn('m_Hint.MeasureTextSize(', prepare.hud(hud))
        self.assertNotIn('RoomRotationTransaction.', prepare.MEMBERS)
        self.assertNotIn('m_Hint.text =', prepare.MEMBERS)

    def test_switches(self):
        for name in m.ORDER:
            folder = Path('/tmp/test25') / name
            args = run.args_for('p',folder,folder.parent.parent)
            self.assertEqual('-v21Trace' in args, name.startswith('time/'))
            self.assertEqual('-v22Trace' in args, name.startswith('time/'))
            self.assertIn('-v21Study',args)
            self.assertEqual('-v25School' in args,folder.name.startswith('study'))
            self.assertNotIn('-record',args)

    def test_routes(self):
        self.assertEqual([s[5:] for s in m.route('shots') if s.startswith('shot ')],m.SHOTS)
        self.assertFalse(any(s.startswith('shot ') for s in m.route('time')))
        self.assertEqual(sum(cmd.startswith('probe hud') for cmd in m.route('shots')),8)
        self.assertEqual(sum(cmd.startswith('look 270 -52') for cmd in m.route('shots')),4)
        self.assertEqual(next(m.steps())[0], 'school')
        for kind in ('shots','time'):
            self.assertEqual(''.join(s[-1] for s in m.route(kind) if s.startswith('tap ')),'QQQVARQR')
            self.assertEqual(sum(s.startswith('feet ') for s in m.route(kind)),1)

    @unittest.skipUnless(V21.is_dir(),'no local V21 archive')
    def test_historical_parser(self):
        # Use only V21's actual LT rows. Mock the new markers to test validation only.
        original = m.route('time')
        for i in range(1,4):
            d=V21/'time'/('study'+str(i))
            log=m.validate(d,'time')
            old=m.table(d/'events22.csv')
            stop=next(e for e in old if e['detail'].startswith('feet -2'))
            trace=m.table(d/'trace22.csv')
            def readtable(p):
                if p.name=='trace22.csv':
                    return trace
                return [*old[:old.index(stop)],{**stop,'detail':'expect nofall'}]
            first=next(e for e in old if e['event']=='step')
            stage=int(first['frame'])+1
            q=int(next(e for e in old if e['detail']=='tap Q')['frame'])+1
            meta=(d/'meta.txt').read_text()
            for study in [True,False]:
                frames=[(5,q)]
                if study:
                    frames=[(j,stage+j) for j in range(5)]+frames
                log25=log+'\n'+'\n'.join(f"[V25School] stage={j} frame={n} ms=0" for j,n in frames)
                path=d if study else d.with_name('control'+str(i))
                with patch.object(m,'validate',return_value=log25),patch.object(m,'table',side_effect=readtable), \
                        patch.object(m,'route',return_value=original),patch.object(Path,'read_text',return_value=meta+(' -v25School' if study else '')):
                    a,b,c=m.check(path)
                    self.assertEqual((len(a),len(b),len(c)), (10,5,len(frames)))
                    self.assertEqual(a[0]['onset'],q-1)
                    with patch.object(m,'validate',return_value=log), self.assertRaises(AssertionError):
                        m.check(path)


if __name__=='__main__':
    unittest.main()
