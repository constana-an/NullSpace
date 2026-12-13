"""Physical walk segments use normal input. Place cameras only between segments."""
from pathlib import Path
import sys,json
out=Path(sys.argv[1])
paths={
    'court':('3.23 1.525 8.24 180 4',[
        'pan20 208 9 2.9','pan20 233 -6 2.3','pan20 270 0 2.4','walkto -2.04 1.5 8.24 6',
        'walkto -13.36 -4.5 8.24 7','pan20 299 6 2.4','pan20 331 -5 3.5','pan20 354 -17 2.5',
        'pan20 399 2 3.3','pan20 439 12 3.6','pan20 461 6 1.6','pan20 450 0 1.3',
        'walkto -2.04 1.5 8.24 7','walkto 3.23 1.5 8.24 5','pan20 180 5 4.2']),
    'gallery':('-58.42 7.52 -8.24 65 1',[
        'pan20 95 -2 2.3','pan20 34 -10 4.7','pan20 0 0 2.5','walkto -58.42 7.5 -4.17 5',
        'pan20 86 0 3','walkto -54.6 7.5 -4.6 5','walkto -53.62 7.5 -5.22 5',
        'pan20 78 -13 3.1','pan20 33 2 3.9','pan20 -15 4 3.0']),
    'tower':('-9.6 16.52 -32.15 280 -4',[
        'pan20 250 -12 3','pan20 307 5 4','pan20 360 0 3','pan20 270 -4 3'])
}
if '--west' in sys.argv[2:]:
    # Follow UnityRoute waypoints 21 to 23. Look back across the spillway,
    # then turn into the nave without cutting through the corner.
    paths['west']=('-58.42 7.52 -8.24 270 0',[
        'walkto -75.75 7.5 -8.24 12','pan20 311 3 3.1','pan20 351 5 5.4',
        'pan20 266 0 4','pan20 180.6 0 3.3','walkto -75.75 7.5 -22.88 10',
        'pan20 268 4 4.8','pan20 302 0 3.5'])
allsteps=[]
for name,(start,path) in paths.items():
    steps=['settle','feet '+start,'settle','wait .8','probe '+name,'meter '+name,*path,'wait .6','endmeter','probe end'+name,'expect nofall']
    allsteps+=steps
    (out/(name+'.json')).open('x').write(json.dumps(dict(steps=steps),indent=2))
(out/'walk.json').open('x').write(json.dumps(dict(steps=allsteps),indent=2))

# Only filming: align to the next waypoint before W, avoiding the automatic
# heading snap at the two corners of the gallery. Timings retain the quick turns.
filmsteps=[]
for step in allsteps:
    if step.startswith('walkto -53.62'):filmsteps.append('pan20 119 0 1.15')
    filmsteps.append('pan20 94.3 0 3' if step=='pan20 86 0 3' else step)
(out/'filming.json').open('x').write(json.dumps(dict(steps=filmsteps),indent=2))

# In this player captureFramerate fixes gameplay steps but unscaledDeltaTime
# still includes the time spent writing the JPG. Drive one look per output frame.
capture=[]
for step in filmsteps:
    words=step.split()
    if words[0]=='feet':
        yaw,pitch=map(float,words[-2:])
    if words[0]=='walkto':
        x=words[1]
        yaw={'-2.04':(90 if yaw%360==90 else 270),'-13.36':270,'3.23':90,
             '-58.42':0,'-54.6':94.3,'-53.62':119,'-75.75':(270 if words[3]=='-8.24' else 180.6)}[x]
        pitch=0
    if words[0]!='pan20':
        capture.append(step)
        continue
    target,tilt,duration=map(float,words[1:])
    turn=(target-yaw+180)%360-180
    count=round(30*duration)
    for frame in range(1,count+1):
        q=frame/count
        ease=q*q*(3-2*q)
        capture.append(f'look {yaw+turn*ease:.5f} {pitch+(tilt-pitch)*ease:.5f}')
    yaw,pitch=target,tilt
(out/'fixed.json').open('x').write(json.dumps(dict(steps=capture),indent=2))
