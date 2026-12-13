"""Snow Inn dusk hall, night guest-room round trip and dawn hall control."""
from pathlib import Path
import sys
import json
import math

def pan(start, end, n):
    for k in range(1, n + 1):
        f = .5 - .5*math.cos(math.pi*k/n)
        yield 'look %.4f %.4f' % tuple(a+(b-a)*f for a,b in zip(start,end))

def shot(tag):
    return ['probe '+tag,'shot '+tag]

def hall(tag):
    return ['feet 39 .03 0 270 -13','settle','expect room Room_HALL',*shot(tag),
            'feet 38.2 .03 .89 254 -20','settle','expect room Room_HALL',*shot(tag+'Side')]

# Enter via the two doors as in V17. Never imply the guest branch is
# connected directly to the hall: UP_03 exists as an open link only at night.
entry = ['face Socket_GATE_01 2','walkdoor 0 0 -32 4','wait .9','expect room Room_YARD',
         'face Socket_YARD_TFF 2','walkdoor -1.7 0 2 4','wait .9','expect room Room_HALL']
guest = ['act24 1','expect room Room_UP',
         'feet 1.5 2.54 60 90 -14','settle','expect room Room_UP',*shot('upper'),
         'walkdoor 6 2.5 60 6','wait .65','expect room Room_GUESTC',*shot('paper'),
         'feet -41 2.54 60 270 -16','settle','expect room Room_GUESTC',*shot('back'),
         'feet -40.8 2.54 61.2 250 -15','settle','expect room Room_GUESTC',*shot('side'),
         'face Socket_GUESTC_02 2','walkdoor -45 2.5 60 6','wait .65','expect room Room_UP',
         'look 90 -14','wait .3',*shot('return')]
# UP_03 is disabled at dawn. The matching view is a negative control.
dawn = ['act24 2','feet 1.5 2.54 60 90 -14','settle','expect room Room_UP',*shot('closed'),
        *hall('dawn')]
timing = [*entry,'walkto 39 0 0','wait .5','look 90 -8','wait .3','meter hall',
          *pan((90,-8),(270,-13),180),'walkto 36.8 0 0','walkto 39.2 0 0',
          *pan((90,0),(-90,-21),180),'endmeter','expect room Room_HALL','act24 1',
          'expect room Room_UP','feet 1.5 2.54 60 90 -14','settle',
          'meter guest','walkdoor 6 2.5 60 6','wait .6','expect room Room_GUESTC',
          *pan((90,0),(270,-16),180),'walkdoor -45 2.5 60 6','wait .6','expect room Room_UP',
          *pan((270,0),(90,-12),180),'endmeter','expect nofall']
routes = {'interior':entry+hall('dusk')+guest+hall('night')+dawn+['expect nofall'],
          'timing':timing,
          'guest':['act24 1','expect room Room_UP',*guest[2:],'expect nofall'],
          'dawn':dawn+['expect nofall']}

if __name__ == '__main__':
    print(json.dumps(dict(steps=routes[sys.argv[1]]),indent=2))
