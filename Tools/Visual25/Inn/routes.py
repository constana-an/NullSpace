"""Keep the whole V24 lead-in. A short start at the guest door loses the old t=27s test."""
import json
import runpy
import sys
from pathlib import Path

v24 = runpy.run_path(str(Path(__file__).resolve().parents[2]/'Visual24/routes.py'))
timing = v24['timing']
shots = [*v24['entry'],*v24['hall']('dusk'),*v24['guest'][:5],
         'walkdoor 6 2.5 60 6','wait .65','expect room Room_GUESTC',
         'feet -42.75 2.54 60 90 0','settle','expect room Room_GUESTC']
for yaw,pitch in [(90,0),(142,-4.62),(149,-5.24),(180,-8),(270,-16)]:
    shots.extend([f'look {yaw} {pitch}','wait .3', *v24['shot'](f'turn{yaw}')])
shots += ['walkdoor -45 2.5 60 6','wait .65','expect room Room_UP','expect nofall']
if __name__ == '__main__':
    print(json.dumps(dict(steps={'timing':timing, 'shots':shots}[sys.argv[1]]),indent=2))
