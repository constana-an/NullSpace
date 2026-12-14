"""Compute per-run nearest-rank metrics from the M3 standalone logs. Never mix in capture."""
from pathlib import Path
import json
import csv
import math
import re
import statistics
import sys


def stats(samples):
    values = sorted(samples)
    assert len(values)>3
    def p(f):
        return round(values[math.ceil(f*len(values))-1],3)
    return dict(frames=len(values),mean=round(statistics.mean(values),3),p95=p(.95),p99=p(.99),
                peak=p(1),over25=sum(n>25 for n in values),over33=sum(n>100/3 for n in values))


def run(path):
    def csv_rows(file):
        with (path/file).open() as f:
            return list(csv.DictReader(f))
    log=(path/'run.log').read_text()
    assert '[Tour] PASS' in log and 'focus=False' not in log and 'focus=lost' not in log
    assert '[Tour] start 1920x1080 vSync=1' in log and 'gpu=Apple M3' in log
    assert 'smaa-high' in log.lower() and not any(path.glob('*.png')) and '[Record]' not in log
    assert re.findall(r'room=Room_LT dir=.*?result=ok axis=(\w) pose=(\d+)',log)==[('Z','11'),('X','0')]
    assert 'source=G2_lt target=LT_u' in log and 'source=LT_f target=G1_lt' in log
    steps = [row for row in csv_rows('events22.csv') if row['event']=='step']
    plan = json.loads(path.with_suffix('.json').read_text())['steps']
    assert [r['detail'] for r in steps]==plan
    trace = csv_rows('trace22.csv')
    rows=[r for r in trace if r['room'] in ('Room_LT','Rotating')]
    assert all(r['focus']=='True' for r in rows)
    assert all(int(b['frame'])==int(a['frame'])+1 for a,b in zip(rows,rows[1:]))
    def frame(text):
        return int(next(r['frame'] for r in steps if r['detail'].startswith(text)))
    rot=[(int(a),int(b)) for a,b in zip(re.findall(r'action=Confirm frame=(\d+)',log),
                                         re.findall(r'action=Landed frame=(\d+)',log))]
    assert len(rot)==2
    def segment(a,b):
        return [r for r in rows if a<=int(r['frame'])<b]
    sections=dict(room=rows,entry=segment(0,frame('tap Q')),turns=sum([segment(a,b+1) for a,b in rot],[]),
                  walk=segment(frame('walkto 27.55'),frame('walkdoor')))
    presses=[int(row['frame']) for row in steps if row['detail']=='tap Q']
    assert len(presses)==2
    for key,q in zip(('firstQ','secondQ'),presses):
        window=segment(q,q+9)
        assert len(window)==9 and int(window[2]['frame'])==q+2
        sections[key]=window
    if 'probe rear' in plan:
        up=segment(frame('walkto 22.36'),frame('probe rear'))
        down=segment(frame('walkto 25.83'),frame('probe down'))
        assert abs(float(up[-1]['y'])-1.11)<.035 and abs(float(down[-1]['y'])+.09)<.035
        sections.update(up=up,down=down)
    result={name:stats(float(r['ms']) for r in data) for name,data in sections.items()}
    for key in ('firstQ','secondQ'):
        result[key]['plus2']=round(float(sections[key][2]['ms']),3)
    result['clock']=stats(float(b['t'])-float(a['t']) for a,b in zip(rows,rows[1:]))
    return plan,result


if __name__=='__main__':
    report={}
    reference=None
    for group in sys.argv[1:]:
        label, *paths=group.split(':')
        assert len(paths)==3
        records=[run(Path(p)) for p in paths]
        if label!='stairs':
            if reference is None:
                reference=records[0][0]
            assert all(r[0]==reference for r in records)
        assert all(r[0]==records[0][0] for r in records)
        tests=[r[1] for r in records]
        med={s:{key:statistics.median(r[s][key] for r in tests) for key in tests[0][s]} for s in tests[0]}
        report[label]=dict(paths=paths,runs=tests,median=med)
    print(json.dumps(report,indent=2))
