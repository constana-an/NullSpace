"""V16 r2 coordinates and actual doorway crossings. Teleports between test sections."""
import json
from math import pi, cos
from pathlib import Path
import sys

before = ['monumentlocks','feet 10 .02 -21 0','settle','expect room Room_D1','wait .4']
night = before + ['meter nightEntry','press W','wait 1.04','release W','wait .75','endmeter',
                   'expect room Room_H1']
day = ['feet 0 .02 -19.35 0','settle','expect room Room_S4','wait .35','meter dayEntry',
       'press W','wait 1','release W','wait .8','endmeter','expect room Room_H1']
arrive = ['feet 0 .02 -6 0 5','settle']
skip = arrive + ['wait .65','tap Space','wait 1.1']
poses = {'entrance':'0 .02 -13.2 0 5','vault':'0 .02 -12 0 59','bridge':'0 .02 -11.8 0 -18',
         'return':'0 .02 -5.8 180 -10','island':'-3.2 .02 -2 167 -6','crypt':'9.5 .02 -12.5 150 -8',
         'south':'1 .02 -12.5 103 -3','globe':'11.4 .02 -11.4 -44 27','mirror':'2.5 .02 -4.3 -72 42'}

def views(prefix):
    return [cmd for tag,p in poses.items() for cmd in
            ('feet '+p,'settle','expect room Room_H1','probe '+prefix+tag,'shot '+prefix+tag)]

def routes():
    bench = (night + ['meter dome'] + arrive + ['wait 10.6','endmeter','feet 0 .02 -12 0 16',
             'settle','frames idle 2','meter mirror'] +
             ['look %.3f 15'%(14*cos(pi*i/125)) for i in range(126)] +
             ['wait .65','endmeter','feet 2.5 .02 -4.3 0','settle','lookat 2.5 .55 -3',
              'wait .45','tap E','wait .4','meter turn','press D','wait 1.35','release D',
              'wait .32','tap E','wait .4','endmeter','feet 0 .02 -5.8 180 -10','settle',
              'frames back 2','expect nofall','feet 54 .02 25 0','settle','expect room Room_E3',
              'tap X','wait .45','probe scale','wait .35','tap R','wait 2','probe scaled',
              'face Socket_E3_R 3.2','settle','expect room Room_E3','meter link',
              'connect Socket_E3_R Socket_E4_R','wait 2','endmeter'] + day)
    shots = (night + skip + ['wait 15'] + views('') +
             ['feet 0 .02 -9.2 180 -29','settle','probe foot','shot foot','expect nofall'] +
             day + skip + ['wait 2'] + views('day-') + ['expect nofall'])
    pans = ['look %.3f %.3f'%(180*k,9-21*k)
            for k in (.5-.5*cos(pi*i/126) for i in range(1,127))]
    film = (night + ['feet 0 .02 -9.4 0 9','settle','wait .65','press W','wait 1.65',
                    'release W','wait 15.0','look 0 9','wait .45'] + pans +
            ['wait 1.4','press W','wait 1.18','release W','wait .55','expect room Room_H1','expect nofall'])
    return dict(bench=bench,views=shots,film=film)

if __name__ == '__main__':
    output = Path(sys.argv[1])
    output.mkdir(parents=True,exist_ok=True)
    for name,steps in routes().items():
        p=output/(name+'.json')
        if p.exists():
            assert json.loads(p.read_text())==dict(steps=steps),p
        else:
            with p.open('x') as stream:
                json.dump(dict(steps=steps),stream,indent=2)
