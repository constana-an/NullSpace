"""Preview audio only. Rebuild the mix against game events in film.csv."""
import csv, sys, wave
from pathlib import Path
import numpy as np
inbox,assets=map(Path,sys.argv[1:3])
rows=list(csv.DictReader((inbox/'film.csv').open()))
hz=24000
duration=32
t=np.arange(hz*duration)/hz
def samples(what):
    with wave.open(str(assets/(what+'.wav')),'rb') as f:
        assert f.getnchannels()==1 and f.getframerate()==hz
        return np.frombuffer(f.readframes(f.getnframes()),dtype='<i2')/32768
def bed(name):
    return np.resize(samples(name),len(t))
def cue(name,where,gain):
    s=samples(name)
    i=int(hz*where)
    track[i:i+len(s)]+=gain*s
track=.18*bed('Breeze')+(.23-.12*t/duration)*bed('Quay')
cue('Horn',0,.69)
cue('Latch',12,.47)
cue('Drop',21,.44)
track*=np.minimum(1,(duration-t)*1.9)
with wave.open(str(inbox/'Film.wav'),'wb') as f:
    f.setparams((1,2,hz,len(t),'NONE','NONE'))
    f.writeframes((np.clip(track,-1,1)*32000).astype('<i2').tobytes())
print('preview soundtrack',len(track)/hz)

