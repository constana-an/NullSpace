"""Audit V24 real-player pairs. Usage: python3 -B measure.py OUTPUT ice|clips|interior|timing"""
import csv
import json
import math
from pathlib import Path
import re
import statistics
import subprocess
import sys

from routes import routes

from PIL import Image
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
CAL = ROOT/'Tools/Visual12/ice_calibrate.py'


def require(valid, reason):
    if not valid:
        raise ValueError(reason)


def read(path):
    with path.open() as f:
        return list(csv.DictReader(f))


def write(path, rows):
    with path.open('x', newline='') as f:
        out = csv.DictWriter(f, list(rows[0]))
        out.writeheader()
        out.writerows(rows)


def check(d, kind, movie=False):
    log = (d/'run.log').read_text()
    meta = (d/'meta.txt').read_text()
    require((d/'profile').is_dir() and meta.startswith('rc=0 ') and 'invalid' not in meta, d)
    desired = f"[V24] interior={kind=='study'} ice={kind=='ice'}"
    for s in ('[Tour] PASS','[Tour] start 1920x1080 vSync=1',' fov=75 ','Metal device caps: Apple M3',
              'aa override smaa-high -> SubpixelMorphologicalAntiAliasing/High', desired):
        require(s in log, (d,s))
    require(not re.search(r'TIMEOUT|Exception:|focus=False|focus=lost|reason=paused|\[Tour\] FAIL|Shader error',log),d)
    require(('[Record]' in log) == movie,d)
    for switch,state in [('-v24Ice','ice'),('-v24Study','study')]:
        require(meta.split().count(switch)==int(kind==state), d)
    require('-iceDiag' not in meta and '-tourDimRailFrost' not in meta, d)
    require(log.count('[V24] frost=ArtPart_MechRail_IceF_HALL_1 slot=1 shader=NullSpace/V24Frost') == int(kind=='ice'), d)
    return log


def extract(path, name, mode):
    def filtered(filename):
        return [r for r in read(path/(filename+'.csv')) if r['run']==name and r['mode']==mode]
    totals = filtered('summary')
    peaks = filtered('frames')
    positions = filtered('positions')
    require(len(totals)==9 and len(positions)==180 and len(peaks)==9*88,(name,mode,'incomplete'))
    result = dict(run=name,mode=mode)
    for r in totals:
        k = r['region']
        rows = [f for f in peaks if f['region']==k]
        require([int(f['offset']) for f in rows]==list(range(1,89)), (name,k))
        require(int(r['triples'])==88 and int(r['peaks'])==sum(int(f['peaks']) for f in rows), (name,k))
        rate = 100*int(r['peaks'])/(88*int(r['pixels']))
        require(abs(rate-float(r['percent']))<.00000051, (name,k,'bad percent'))
        result[k] = float(r['percent'])
    trace = {}
    for edge,filename in [('near','near'),('far','rim')]:
        report = filtered(filename)
        require(len(report)==89 and report[0]['offset']=='all', (name,edge))
        vals = [r for r in positions if r['edge']==edge]
        require([int(v['offset']) for v in vals]==list(range(90)), (name,edge,'length'))
        contrast = min(float(v['min_contrast']) for v in vals)
        require(abs(contrast-float(report[0]['min_contrast'])) < 1e-7, name)
        result[edge+'Min'] = round(contrast,5)
        result[edge+'P95'] = float(report[0]['p95_px']) if contrast>=60 else None
        trace[edge] = [float(v['median_y_error_px']) for v in vals] if contrast>=60 else None
    return result,trace


def differences(base,trial):
    return {edge+'Shift':statistics.median(b-a for a,b in zip(base[edge],trial[edge]))
            if base[edge] and trial[edge] else None for edge in ('near','far')}


def gate(a,b):
    # Numerical screen only. Native-speed playback and extra resolutions
    # remain separate checks even when every metric passes.
    motion = ('pan','strafe','still')
    return dict(
        panRight30=a['pan']['ice_right']>0 and b['pan']['ice_right']<=.70*a['pan']['ice_right'],
        panAll=b['pan']['all']<=a['pan']['all'],
        panLeft=b['pan']['ice_left']<=a['pan']['ice_left'],
        panNear=all(r['pan']['nearP95'] is not None for r in (a,b)) and b['pan']['nearP95']<a['pan']['nearP95'],
        nearContrast=all(r[m]['nearMin']>=60 for r in (a,b) for m in motion),
        tracesComplete=all(b[m][k+'Shift'] is not None for k in ('near','far') for m in motion),
        noStillJumps=b['still']['all']<=a['still']['all'],
        strafeAll=b['strafe']['all']<=a['strafe']['all'])


def ice(root):
    paths = [root/'ice'/run/'glaze' for run in ('pan-base','pan-ice','control-ice','control-base')]
    for d in paths:
        check(d,d.parent.name.split('-')[1],True)
    for a,b in [(paths[0],paths[1]),(paths[2],paths[3])]:
        require((a.parent/'glaze.json').read_bytes()==(b.parent/'glaze.json').read_bytes(),'route mismatch')
    directory = root/'calibration'
    subprocess.run([sys.executable,'-B',str(CAL),str(directory),*map(str,paths)],check=True)
    table = {'base':{},'ice':{}}
    rows = []
    for mode in ('pan','still','strafe','frozen_pan'):
        prefix = 'pan' if mode=='pan' else 'control'
        old,base = extract(directory,prefix+'-base',mode)
        new,study = extract(directory,prefix+'-ice',mode)
        old.update(differences(base,base))
        new.update(differences(base,study))
        table['base'][mode] = old
        table['ice'][mode] = new
        rows.extend((old,new))
    write(root/'ice.csv', rows)
    verdict = gate(table['base'],table['ice'])
    print('Screen only:',verdict)
    write(root/'gate.csv',[verdict])


def clips(root):
    rows=read(root/'ice.csv')
    table={key:{r['mode']:r for r in rows if r['run'].endswith('-'+key)} for key in ('base','ice')}
    directory=root/'calibration'
    # Review clips, independent of frame measurements. Preserve all source JPGs.
    for mode in ('pan','still','strafe'):
        cmd = ['ffmpeg','-loglevel','error','-xerror','-n']
        for kind in ('base','ice'):
            run = table[kind][mode]['run']
            first = next(r['first'] for r in read(directory/'summary.csv') if r['mode']==mode and r['run']==run)
            cmd.extend(['-framerate','30','-start_number',first,'-i',str(root/'ice'/run/'glaze/movie/frame_%06d.jpg')])
        # One-to-one native crop of the two rail edges. Top is control.
        target = root/(mode+'.mp4')
        cmd.extend(['-filter_complex',
                    '[0:v]crop=1728:354:96:408[a];[1:v]crop=1728:354:96:408[b];[a][b]vstack=inputs=2,format=yuv420p',
                    '-frames:v','90','-c:v','libx264','-crf','11','-preset','veryfast','-movflags','+faststart',str(target)])
        subprocess.run(cmd,check=True)
        count = subprocess.check_output(['ffprobe','-loglevel','error','-count_frames','-select_streams','v:0',
                                         '-show_entries','stream=nb_read_frames','-of','csv=p=0',str(target)])
        require(int(count)==90,target)


def interior(root):
    source = root/'interior'
    require(json.loads((source/'route.json').read_text())['steps']==routes['interior'],'incorrect route')
    logs = [check(source/key,key) for key in ('base','study')]
    names = [s.split()[1] for s in routes['interior'] if s.startswith('shot ')]
    for run in logs:
        for state in ('night','dawn'):
            require('[V24] act='+state in run,state)
        for tag in names:
            require(f'[Tour] probe {tag} room=' in run,tag)
    controls = ['dusk','night','dawn','upper','back','closed']
    rows = []
    for tag in controls:
        shots = []
        reference = None
        for key,log in zip(('base','study'),logs):
            position = re.search(r'\[Tour\] probe '+tag+r' room=(\([^)]+\)) grounded=True',log)
            require(position,tag)
            shots.append(position.group(1))
            image = np.asarray(Image.open(source/key/(tag+'.png')).convert('RGB'))
            require(image.shape==(1080,1920,3),tag)
            # Same 150 x 64 native pixels in each pair, centred approximately
            # one metre inside the threshold. Coordinate origin is top left.
            y = {'upper':784,'closed':784,'back':838}.get(tag,736)
            crop = image[y-32:y+32,885:1035].astype(float)
            if reference is None:
                reference = crop
            delta = np.abs(reference - crop)
            rows.append(dict(tag=tag,run=key,meanAbsRGB=round(float(delta.mean()),4),
                             maxAbsRGB=int(delta.max()),motorPosition=position.group(1),x=885,y=y-32,
                             luma=round((crop @ [.2126,.7152,.0722]).mean(),3),
                             red=round(crop[:,:,0].mean(),3),blue=round(crop[:,:,2].mean(),3)))
        require(shots[0]==shots[1], (tag,shots))
    write(root/'interior.csv',rows)
    for filename,tags in [('sill',controls),('side',['duskSide','nightSide','dawnSide','paper','side','return'])]:
        sheet = Image.new('RGB',(1282,362*len(tags)),(45,42,39))
        for i,tag in enumerate(tags):
            for j,key in enumerate(('base','study')):
                with Image.open(source/key/(tag+'.png')) as src:
                    sheet.paste(src.resize((640,360),Image.Resampling.LANCZOS),(642*j,362*i))
        with (root/(filename+'.jpg')).open('xb') as stream:
            sheet.save(stream,'JPEG',quality=95)


def timing(root):
    source = root/'timing'
    require(json.loads((source/'route.json').read_text())['steps']==routes['timing'],'incorrect timing route')
    rows = []
    for name in ('base1','study1','study2','base2','base3','study3'):
        log = check(source/name,name[:-1])
        require('[Tour] shot' not in log and '[V24] act=night' in log,name)
        for phase in ('hall','guest'):
            found = re.findall(r'^\[Tour\] frames phase='+phase+r' (.*)$',log,re.M)
            require(len(found)==1,(phase,name))
            data = dict(t.split('=',1) for t in found[0].split() if '=' in t)
            require(int(data['n'])>=360 and all(math.isfinite(float(data[k])) for k in ('p95Ms','p99Ms','maxMs')),name)
            rows.append(dict(run=name,phase=phase,**{k:data[k] for k in ['n','avgMs','medMs','p95Ms','p99Ms','maxMs','over33']}))
    write(root/'timing.csv',rows)


if __name__=='__main__':
    {'ice':ice,'clips':clips,'interior':interior,'timing':timing}[sys.argv[2]](Path(sys.argv[1]))
