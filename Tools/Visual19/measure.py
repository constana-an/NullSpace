"""Read the V19 probe CSVs offline. Refuse partial or contaminated runs."""
import argparse
import csv
import math
import re
from pathlib import Path
from statistics import median


def require(ok, message):
    if not ok:
        raise ValueError(message)


def rows(path):
    with path.open(newline='') as src:
        return list(csv.DictReader(src))


def window(frames, origin, duration):
    # dt is reported at the END of the interval. Include the first frame
    # crossing the deadline, including its full time even if it is a spike.
    i = next((i for i, f in enumerate(frames) if int(f['frame']) == origin), None)
    require(i is not None, 'missing window origin')
    i += 1
    elapsed = 0
    for j in range(i, len(frames)):
        elapsed += float(frames[j]['ms'])
        if elapsed >= duration:
            return frames[i:j+1]
    raise ValueError(f'incomplete window: {elapsed:.2f} / {duration} ms')


def stats(frames):
    times = [float(f['ms']) for f in frames]
    require(len(times) > 0 and all(math.isfinite(t) and t > 0 for t in times), 'invalid dt')
    ordered = sorted(times)
    require(15.0 < median(times) < 18.0, 'unexpected cadence')
    return dict(n=len(times), ms=round(sum(times), 3), p95=ordered[int(len(times)*.95)],
                p99=ordered[int(len(times)*.99)], peak=max(times),
                peakFrame=int(frames[times.index(max(times))]['frame']),
                over33=sum(t > 33.3 for t in times), over50=sum(t > 50 for t in times))


def load(d):
    log = (d/'run.log').read_text()
    require((d/'meta.txt').read_text().startswith('rc=0 '), 'exit code')
    require('[Tour] PASS' in log and '[Tour] start 1920x1080 vSync=1' in log
            and 'aa override smaa-high -> SubpixelMorphologicalAntiAliasing/High' in log
            and 'Metal device caps: Apple M3' in log, 'environment or result')
    require(not re.search(r'focus=False|focus=lost|reason=paused|\[Tour\] FAIL|\[Record\]|'
                          r'^Shader error|^ERROR:|^[\w.]+Exception:', log, re.M), 'invalid log')
    frames, events = rows(d/'frames.csv'), rows(d/'events.csv')
    require(all(f['focus'] == 'True' for f in frames), 'unfocused')
    require(all(int(b['frame']) == int(a['frame'])+1 and float(b['t']) >= float(a['t'])
                for a,b in zip(frames, frames[1:])), 'missing or reordered frames')
    return log, frames, events


def route(log, frames, events):
    starts = [e for e in events if e['event']=='window']
    require(len(starts)==1, 'need exactly one route start')
    start = int(starts[0]['frame'])
    take = window(frames, start, 90000)
    require(not any(e['event']=='step' and int(e['frame'])>=start and
                    e['detail'].split()[0] in ('face','feet','roompose','shot') for e in events),
            'camera setup or capture in timing')
    result = stats(take)
    result.update(start=start, last=int(take[-1]['frame']), rooms=' / '.join(dict.fromkeys(
        f['room'] for f in take)), endXYZ=' '.join(take[-1][k] for k in 'xyz'))
    return result


def handoff(log, frames, events):
    require('[InnGraph] ready=True' in log and 'warmed=60/60' in log, 'unexpected warmup')
    def event(name, detail=None):
        hits=[e for e in events if e['event']==name and (detail is None or e['detail']==detail)]
        require(len(hits)==1, (name,detail,len(hits)))
        return hits[0]

    def delta(a,b,detail=None):
        return round(float(event(b,detail)['t']) - float(event(a,detail)['t']),4)

    gate=int(event('firstEnd')['frame'])
    require(int(event('captureBegin','Socket_YARD_S')['frame']) == gate, 'missing gate view')
    first=next(e for e in events if e['event']=='uploadBegin' and e['detail'].startswith('SnowInn'))
    name=first['detail']
    lead=[f for f in frames if int(f['frame'])==gate]
    second=window(frames,gate,1000)
    five=window(frames,gate,5000)
    total=stats(lead+five)
    after=[f for f in five if int(f['frame'])>total['peakFrame']]
    # A change may move the worst frame later. Keep it in the comparison.
    later = [float(f['ms']) for f in after]
    move=re.findall(r'handoff scene=Level_C6_SnowInn movementReadyMs=([\d.]+)',log)
    require(len(move)==1, 'missing input marker')
    require(int(event('camera')['frame']) == gate, 'missing first camera')
    return dict(first=delta('click','firstEnd'), move=float(move[0]),
                sources=delta('sourcesBegin','sourcesEnd'), queue=delta('enqueueBegin','enqueueEnd'),
                firstClip=name, upload=delta('uploadBegin','uploadEnd',name),
                duskWorker=delta('workerStart','workerDone','SnowInnPalette_DuskMajor'),
                duskUpload=delta('uploadBegin','uploadEnd','SnowInnPalette_DuskMajor'),
                capture=delta('captureBegin','captureEnd','Socket_YARD_S'),
                render=delta('renderBegin','renderEnd','Socket_YARD_S'),
                playing=delta('firstEnd','playing'), bed=delta('firstEnd','bed'),
                gate=gate, peakFrame=total['peakFrame'], peak=total['peak'],
                p95s=stats(second)['p95'], slow1=stats(second)['over33'],
                slow5=stats(five)['over33'], over50=stats(five)['over50'],
                laterPeak=max(later, default=None), late33=sum(t > 33.3 for t in later))


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('mode',choices=['route','handoff'])
    parser.add_argument('output',type=Path)
    parser.add_argument('runs',nargs='+',type=Path)
    args=parser.parse_args()
    require(len(set(d.resolve() for d in args.runs))==len(args.runs), 'duplicate runs')
    calc=route if args.mode=='route' else handoff
    table=[]
    for d in args.runs:
        try:
            table.append(dict(run=d.name,**calc(*load(d))))
        except Exception as exc:
            raise ValueError(f'{d}: {exc}') from exc
    with args.output.open('x',newline='') as dest:
        writer=csv.DictWriter(dest,fieldnames=list(table[0]))
        writer.writeheader()
        writer.writerows(table)


if __name__=='__main__':
    main()
