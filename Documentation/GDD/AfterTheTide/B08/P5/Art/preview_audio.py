"""Video preview only. Reconstruct the mono cues against Input.csv, independent of Unity's 3D mixer."""
import sys, csv, math, random, wave
from array import array
from pathlib import Path
rows=list(csv.DictReader(Path(sys.argv[1]).open()))
rate=24000
mix=array('f',[0.])*int(len(rows)*rate/30)
def tone(t,f):
    return math.sin(math.tau*t*f)
def render(name,start,duration,volume,osc):
    low=band=0.
    rng=random.Random(727+len(name))
    for j in range(int(duration*rate)):
        i=j+round(start*rate)
        if i>=len(mix):break
        t=j/rate
        noise=2*rng.random()-1
        low+=(noise-low)*.051
        band+=(noise-band)*.286
        n=low*1.8+band*.19 if duration>4 else band
        gate=min(1,t*(4 if duration>4 else 350),(duration-t)*(4 if duration>4 else 75))
        mix[i]+=max(-.95,min(.95,gate*osc(t,n)))*volume
def hit(name,frame,f,decay,volume):
    render(name,frame/30,1.44,volume,lambda t,n:math.exp(-decay*t)*(.29*tone(t,f)+.138*tone(t,2.724*f)+.084*tone(t,4.19*f))+.75*n*math.exp(-47*t))
def sea(t,n):
    r=rows[min(len(rows)-1,int(t*30))]
    x=float(r['x'])
    moving=0<float(r['angle'])<90
    vol=(.48 if moving else .32 if float(r['angle'])==90 else .211)*min(1,max(.12,1-(abs(x+197.32)-1)/13))
    return n*vol*(.58+.29*tone(t,.333)+.16*tone(t,.782))
render('Offshore',0,13,.154,lambda t,n:n*(.58+.21*tone(t,.154)+.14*tone(t,.41)))
render('Backwash',0,13,1,sea)
hit('Porcelain',0,1460,4.8,.13)
last=0
for i,row in enumerate(rows):
    tooth=round(float(row['angle'])/10)
    if tooth!=last:
        hit('Pawl',i,223,27,.317)
        last=tooth
    if float(row['angle'])==90:
        hit('Planks',i,127,14,.69)
        hit('Planks',i+4,127,14,.49)
        hit('Detent',i+4,569,7.3,.35)
        break
samples=array('h',(int(30300*max(-1,min(1,1.3*v*min(1,(len(mix)-j)/3200)))) for j,v in enumerate(mix)))
with wave.open(sys.argv[2],'wb') as out:
    out.setparams((1,2,rate,len(samples),'NONE','NONE'))
    out.writeframes(samples.tobytes())
