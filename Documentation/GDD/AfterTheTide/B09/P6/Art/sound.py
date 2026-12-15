"""Original synthesized maritime cues. Run with numpy and scipy. Output PCM is also used by the video preview."""
import sys,wave
import numpy as np
from scipy.signal import butter,sosfilt
from pathlib import Path
folder=Path(sys.argv[1]);folder.mkdir(parents=True,exist_ok=True)
rng=np.random.default_rng(1905)
hz=24000
def timeline(d):
 return np.arange(round(hz*d))/hz
def tone(f,t):return np.sin(np.pi*2*f*t)
def band(t,a,b):
 signal=sosfilt(butter(3,[a,b],btype='bandpass',fs=hz,output='sos'),rng.normal(size=len(t)))
 return signal/np.std(signal)
def save(name,y,loop=True):
 if loop:
  n=hz
  y=y.copy()
  w=np.linspace(0,1,n);y[:n]=y[-n:]*np.cos(np.pi*.5*w)+y[:n]*np.sin(np.pi*.5*w)
  y=y[:-n]
 y=np.tanh(y);y=.82*y/np.max(np.abs(y))
 with wave.open(str(folder/(name+'.wav')),'wb') as f:
  f.setparams((1,2,hz,len(y),'NONE','NONE'));f.writeframes((32767*y).astype('<i2').tobytes())
 print(name,len(y)/hz,round(np.sqrt((y*y).mean()),4))
def room(y):
 result=y.copy()
 for ms,gain in [(47,.31),(118,.25),(237,.19),(418,.1),(613,.058)]:
  i=round(ms*.001*hz);result[i:]+=y[:-i]*gain
 return result
t=timeline(13)
swell=.48+.15*tone(.147,t)+.186*tone(.21,t+.88)+.068*tone(.45,t)
save('Breeze',swell*(.17*band(t,89,283)+.084*band(t,518,917))+.035*tone(411+.06*tone(.16,t),t))
y=.014*band(t,620,2100)
for at in [1,1.17,2.61,2.8,3.18,6.61,7,8.22,8.49,11.2,11.6]:
 a=t-at
 pulse=np.exp(-abs(a)*19)
 y+=pulse*(.113*band(t,310,2700)+.135*tone(187+79*a,a))
save('Linen',y)
save('Vault',room((.22*band(t,54,157)+.065*band(t,191,386)+.1*tone(76,t))*(.716+.21*tone(.53,t))))
save('Quay',room((band(t,260,1050)*.071+band(t,920,3021)*.043+band(t,54,247)*.154)*swell))
t=timeline(2.8)
save('Drop',room(.42*tone(732-278*np.exp(-40*t),t)*np.exp(-16*t)+.24*tone(1327-350*np.exp(-70*t),t)*np.exp(-36*t))*np.minimum(t*900,1),False)
save('Spoon',room(sum(.18*tone(f,t)*np.exp(-d*t) for f,d in [(1466,4.9),(2715,8),(3247,9.6),(780,31)])+.078*band(t,1300,4000)*np.exp(-68*t))*np.minimum(700*t,1),False)
save('Latch',room((.23*tone(138,t)+.125*tone(511,t)+.14*band(t,205,1034))*np.exp(-9*t))*np.minimum(t*340,1),False)
t=timeline(6.5)
env=np.minimum(t*4,1)*np.minimum(1,np.maximum(0,(5.23-t)*.46))*(.8+.055*tone(1.16,t))
save('Horn',room(env*sum(a*tone(f,t+.0026*np.exp(-6*t)) for f,a in [(91,.34),(182.47,.21),(274,.113),(363,.06),(455,.04)])),False)
