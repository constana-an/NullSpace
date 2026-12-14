"""NULL SPACE V25 offline device suite. Python 3.9+, no packages. Use a matching standalone development candidate."""
from pathlib import Path
import argparse,csv,datetime as dt,hashlib,json,math,os,platform,re,shutil,statistics,subprocess,sys,time
from contextlib import contextmanager

HERE=Path(__file__).resolve().parent
ROUTES=json.loads((HERE/'routes.json').read_text(encoding='utf8'))
PROFILES={'default':(1920,1080),'performance':(1920,1080),'qhd':(2560,1440)}
def ensure(ok,why):
    if not ok:raise ValueError(str(why))

def rows(path):
    with path.open(encoding='utf-8-sig',newline='') as f:return list(csv.DictReader(f))

def write(path,obj):
    with path.open('x',encoding='utf8') as f:json.dump(obj,f,indent=2,ensure_ascii=False)

def table(path,data):
    with path.open('x',encoding='utf8',newline='') as f:
        w=csv.DictWriter(f,fieldnames=list(data[0]))
        w.writeheader()
        w.writerows(data)

def env(out,player):
    data={'os':platform.platform(),'arch':platform.machine(),'python':platform.python_version(),
          'player':str(player),'sha256':hashlib.sha256(player.read_bytes()).hexdigest(),
          'routes':hashlib.sha256((HERE/'routes.json').read_bytes()).hexdigest()}
    for key,cmd in [('displays',['system_profiler','SPDisplaysDataType']),('bytes',['sysctl','-n','hw.memsize'])] if sys.platform=='darwin' else [('gpu',['powershell.exe','-NoProfile','-Command',
        'Get-CimInstance Win32_VideoController | Select Name,DriverVersion,CurrentHorizontalResolution,CurrentVerticalResolution,CurrentRefreshRate | ConvertTo-Json'])] if sys.platform=='win32' else []:
        try:data[key]=subprocess.check_output(cmd,timeout=30).decode(errors='replace').strip()
        except (OSError,subprocess.SubprocessError) as exc:data[key]=str(exc)
    write(out/'device.json',data)
    return data

@contextmanager
def reserve():
    # Only the shared Mac development checkout has an editor queue.
    project=Path.cwd()
    locking=(project/'Tools/verify.sh').exists() and (project/'Logs').is_dir()
    lock=project/'Logs/.verify.lock'
    busy=[project/'Temp/UnityLockfile']
    if locking:busy += [p/'Temp/UnityLockfile' for p in project.parent.glob('NullSpace-*') if p.is_dir()]
    if locking:
        until=time.monotonic()+3600
        while True:
            if time.monotonic()>=until:raise TimeoutError('editor queue busy for an hour')
            if not any(p.exists() for p in busy):
                try:lock.mkdir();break
                except FileExistsError:pass
            time.sleep(4)
    try:yield busy if locking else []
    finally:
        if locking:lock.rmdir()

def start(d,args):
    code=0
    with reserve() as locks:
        def head():
            if not locks:return None
            return subprocess.check_output(['git','rev-parse','HEAD']).decode().strip()
        before=head()
        overlap=False
        t=time.monotonic()
        with (d/'console.txt').open('xb') as f:
            with subprocess.Popen(args,stdout=f,stderr=f,stdin=subprocess.DEVNULL) as p:
                try:
                    while p.poll() is None:
                        if any(x.exists() for x in locks):overlap=True
                        if time.monotonic()-t>235:
                            p.terminate()
                            try:p.wait(timeout=10)
                            except subprocess.TimeoutExpired:p.kill()
                            code=124
                            break
                        time.sleep(.7)
                except BaseException:
                    p.kill()
                    raise
            code=code or p.returncode
        overlap=overlap or before!=head()
        write(d/'result.json',dict(rc=code,overlap=overlap,head=before,seconds=round(time.monotonic()-t,3)))
    ensure(not code and not overlap,(code,overlap))

def info(d,mode):
    log=(d/'run.log').read_text(encoding='utf8',errors='replace')
    result=json.loads((d/'result.json').read_text())
    ensure(not result['rc'] and not result['overlap'],'interrupted')
    if mode!='ui':ensure(not re.search(r'focus=False|focus=lost|reason=paused',log),'unfocused or paused')
    ensure('[Tour] PASS' in log and not re.search(r'\[Tour\] FAIL|^Shader error|^ERROR:|^[\w.]+Exception:',log,re.M),'lost focus, pause, error or no PASS')
    ensure('aa override smaa-high -> SubpixelMorphologicalAntiAliasing/High' in log,'AA not confirmed')
    ensure(re.search(r'\[Tour\] start \d+x\d+ vSync=1',log),'sync')
    run=json.loads((d/'setup.json').read_text())
    w,h=run['requested']
    startDim=re.search(r'\[Tour\] start (\d+x\d+)',log)[1]
    ensure(startDim==f'{w}x{h}','requested size not achieved: '+startDim)
    marks=re.findall(r'^\[Scale25\] (.*)$',log,re.M)
    scale=[dict(re.findall(r'(\w+)=([^ ]+)',x)) for x in marks if 'screen='+startDim+' ' in x]
    ensure(scale,'missing actual URP target')
    cfg=scale[-1]
    if mode=='time':
        ensure(len(scale)==len(marks) and len({m['target'] for m in scale})==1,'resolution changed during timing')
        ensure([e['detail'] for e in rows(d/'events22.csv') if e['event']=='step']==run['steps'],'incomplete route')
    detail='Performance' if run['profile']=='performance' else 'Default'
    ensure(cfg['detail']==detail,cfg)
    size=list(map(int,cfg['target'].split('x')))
    fraction=.85 if run['profile']=='scaled' else 1
    ensure(all(abs(a-b*fraction)<1.5 for a,b in zip(size,(w,h))),cfg)
    base=dict(run=d.name,route=run['route'],profile=run['profile'],screen=startDim,target=cfg['target'],
              scale=cfg['scale'],detail=detail,hz=cfg['hz'],aa=cfg['aa'],mode=cfg['mode'],api=cfg['api'])
    if mode in ('image','film','ui'):
        for x in run['steps']:
            if x.startswith('shot '):ensure((d/(x.split()[1]+'.png')).stat().st_size>3000,x)
        if mode=='film':
            n=int(re.search(r'\[Record\] (\d+) frame',log)[1])
            jpgs=sorted((d/'raw').glob('frame_*.jpg'))
            ensure(n==len(jpgs) and n>180 and all(p.name==f'frame_{i:06d}.jpg' for i,p in enumerate(jpgs)),n)
            base['frames']=n
        if mode=='ui':base['checks']=' | '.join(re.findall(r'^\[V25\] (.*)$',log,re.M))
        return base
    ensure('[Record]' not in log and '[Tour] shot' not in log,'recorded timing')
    frames=rows(d/'trace22.csv')
    events=rows(d/'events22.csv')
    ensure(all(f['focus']=='True' for f in frames),'unfocused')
    ensure(all(int(a['frame'])+1==int(b['frame']) and float(a['t'])<=float(b['t']) for a,b in zip(frames,frames[1:])),'gap')
    origins=[int(e['frame']) for e in events if e['event']=='window']
    ensure(len(origins)==1,origins)
    begin=origins[0]
    ensure(any(int(f['frame'])==begin for f in frames),'no origin frame')
    ensure(not any(e['event']=='step' and int(e['frame'])>=begin and e['detail'].split()[0] in ('shot','feet','face','roompose') for e in events),'camera placement')
    take=[];total=0
    for f in frames:
        if int(f['frame'])<=begin:continue
        take.append(f)
        total+=float(f['ms'])
        if total>=run['duration']:break
    ensure(total>=run['duration'],'short window')
    origin=next(f for f in frames if int(f['frame'])==begin)
    wall=float(take[-1]['t'])-float(origin['t'])
    ensure(abs(wall-total)<=max(100.,total*.01),f'clock mismatch: {wall:.3f} vs {total:.3f}')
    ms=[float(f['ms']) for f in take]
    ensure(all(math.isfinite(x) and x>0 for x in ms),'invalid delta')
    ordered=sorted(ms)
    base.update(frames=len(ms),window=run['duration'],elapsed=round(total,3),p50=round(statistics.median(ms),4),
                p95=ordered[int(len(ms)*.95)],p99=ordered[int(len(ms)*.99)],peak=max(ms),
                peakFrame=take[ms.index(max(ms))]['frame'],over33=sum(x>33.3 for x in ms),over50=sum(x>50 for x in ms),
                first5=max(float(f['ms']) for f in take if float(f['t'])-float(take[0]['t'])<5000),
                rooms=' '.join(dict.fromkeys(f['room'] for f in take)),end=' '.join(take[-1][k] for k in ['x','y','z']))
    return base

def make(player,out,route,profile,mode,label,native,flags,attempts):
    w,h=PROFILES.get(profile,native)
    spec=ROUTES[route]
    steps=spec['steps']
    d=out/label
    ensure(not d.exists(),d)
    for attempt in range(attempts):
        ensure(shutil.disk_usage(out).free>5*1024**3,'less than 5 GiB available')
        (d/'profile').mkdir(parents=True)
        write(d/'steps.json',dict(steps=steps))
        args=[str(player),'-operaCandidateProfile',str(d/'profile'),'-level',spec['level'],'-aa','smaa-high',
            '-screen-width',str(w),'-screen-height',str(h),'-screen-fullscreen','1' if profile in ('native','scaled') else '0',
            '-monitor','1','-frametimes','-tour',spec.get('tour','shots'),'-tourInput','straight',
            '-tourOut',str(d),'-tourShots',str(d/'steps.json'),'-logFile',str(d/'run.log'),'-v22Trace','-v25Probe',
            '-v25Performance' if profile=='performance' else '-v25Default','-v22Sight','-v21Study','-v24Study']
        if profile=='scaled':args+=['-v25Scale']
        if mode=='film':args+=['-record',str(d/'raw'),'-recordFps','30','-recordQuality','95']
        args+=flags
        write(d/'setup.json',dict(requested=[w,h],profile=profile,mode=mode,route=route,args=args,steps=steps,duration=spec.get('duration',90000)))
        print(time.ctime(),label,'attempt',attempt+1,flush=True)
        try:
            start(d,args)
            result=info(d,mode)
            write(d/'validated.json',result)
            print(result,flush=True)
            return result
        except (ValueError,IndexError,TypeError,KeyError,OSError,AttributeError) as exc:
            print('rejected',exc,flush=True)
            write(d/'failure.json',dict(why=str(exc)))
            d.rename(out/'rejected'/f'{label}-{time.time_ns()}')
            if 'requested size' in str(exc) or 'actual URP' in str(exc):break
            time.sleep(2)
    raise RuntimeError(label)

def jobs(phase):
    defaults=['default','performance','qhd','native','scaled']
    if phase=='base':
        for n in (1,2,3):
            for chapter in [1,3,4,5,6,7]:
                yield f'ch{chapter}','default','time',f'ch{chapter}-{n}',[]
    elif phase=='action':
        for n in range(1,4):
            for profile in (defaults if n!=2 else defaults[::-1]):
                yield 'passage',profile,'time',f'{profile}-{n}',[]
    elif phase in ('lines','lines-v1'):
        for profile in defaults:
            yield ('paper' if phase=='lines-v1' else 'paperWalk'),profile,'film',profile,[]
    elif phase=='probe':
        for profile in defaults:yield 'hatch',profile,'image',profile,[]
    elif phase=='controls':
        yield 'bind','default','ui','bind-zh',['-tourLanguage','zh']
        yield 'bind','default','ui','bind-en',['-tourLanguage','en','-tourContrast','-tourReduced']
        yield 'pause','default','ui','pause',['-tourLanguage','zh']
        yield 'resize','default','ui','resize',['-tourLanguage','en']
    elif phase in ['ch1','ch3','ch4','ch5','ch6','ch7','passage']:
        yield phase,'default','time',phase,[]
    else:raise ValueError(phase)

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('player',type=Path)
    p.add_argument('out',type=Path)
    p.add_argument('phase',nargs='+')
    p.add_argument('--native',default='2880x1864',help='actual hardware pixel dimensions WxH')
    p.add_argument('--attempts',type=int,default=3,choices=[1,2,3,4])
    p.add_argument('--profiles',nargs='+',choices=['default','performance','qhd','native','scaled'])
    a=p.parse_args()
    native=list(map(int,a.native.lower().split('x')))
    ensure(len(native)==2 and min(native)>0,native)
    exe=a.player.resolve(strict=True)
    ensure(exe.is_file(),exe)
    out=a.out.resolve()
    out.mkdir(parents=True)
    env(out,exe)
    failed=[]
    for phase in a.phase:
        dest=out/phase
        (dest/'rejected').mkdir(parents=True)
        allruns=[]
        for job in jobs(phase):
            if phase=='passage' and a.profiles:
                ensure(len(a.profiles)==1,'single passage takes one profile')
                job=(job[0],a.profiles[0],*job[2:])
            if phase in ('lines','probe','action') and a.profiles and job[1] not in a.profiles:continue
            try:allruns.append(make(exe,dest,*job[:4],native,job[4],a.attempts))
            except RuntimeError as exc:
                failed.append(str(exc))
                if phase=='base' and len(failed)>=2:raise
        if allruns:table(dest/'results.csv',allruns)
    ensure(not failed,failed)

if __name__=='__main__':main()
