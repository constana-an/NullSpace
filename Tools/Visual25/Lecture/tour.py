"""Run one standalone LT route. Every launch has its own save, log and output."""
import json
from pathlib import Path
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[3]


def route(mode):
    if mode=='recovery':
        # Enter from G2 and solve both rotations. Return from G1, reset on row D, enter again.
        steps = route('time')
        return steps + ['walkdoor 27.75 0 3.85 5','settle','expect room Room_LT','probe back',
                        'walkto 25.75 0 0 5','walkto 22.36 1.1 0 5','settle','probe returned',
                        'press Backspace','wait .95','release Backspace','wait 1.5','settle','probe reset',
                        'expect room Room_G2','shot reset','walkto 23.25 4.05 6.2 6','settle','look 180 0',
                        'press W','wait .53','release W','wait .75','settle','expect room Room_LT',
                        'probe reentered','shot reentered','expect nofall']
    if mode=='film':
        # Begin on the gallery side of the cube. Use solid ground and held keys for movement.
        return ['feet 23.2 .01 -1.28 88 4','settle','expect room Room_LT','pan22 59 -12 1.6',
                'walkto 25.75 0 0 5','settle','pan22 275 7 3.2','tap Q','wait .8','tap V','wait .55',
                'tap A','wait .6','tap R','wait 3.2','pan22 248 7 1.35','tap Q','wait .8',
                'tap R','wait 3.2','pan22 270 0 1.7','walkto 22.32 1.1 0 7','settle','probe rear',
                'pan22 180 -9 2.2','pan22 90 -10 2.2','wait 1.1','walkto 25.84 0 0 7','settle',
                'pan22 40 0 1.2','walkto 27.75 0 2.36 5','pan22 300 2 2.5','wait 1.5','expect nofall']
    if mode=='offset':
        return ['feet 25.75 .02 0 270','settle','expect room Room_LT','tap Q','wait .5',
                'tap V','wait .35','tap A','wait .5','tap R','wait 2.6','probe afterZ',
                'walkto 24.62 0 -1.32 5','settle','look 80 -30','tap Q','wait .55','probe offset',
                'shot offset','tap A','wait .4','probe blocked','tap Q','wait .6','walkto 25.75 0 0 5','settle','tap Q','wait .6',
                'tap R','wait 2.6','probe recover','expect room Room_LT','expect nofall']
    if mode=='edge':
        return ['feet 25.75 .02 0 270','settle','roompose Room_LT identity','settle',
                'walkto 22.37 1.1 0 6','probe top','look 0 0','press W','wait .44','release W',
                'probe seatStop','tap Space','press W','wait .77','release W','settle','probe bank',
                'press W','tap Space','wait .36','probe apex','wait .65','release W','settle','probe jump','expect room Room_LT','expect nofall',
                'tap Q','wait .5','probe edgePreview','shot edge','tap Q','wait .5','walkto 22.41 1.10 0 6','settle','probe returned','expect room Room_LT']
    shots = mode in ('shots', 'stairs')
    steps = []

    def add(*parts):
        steps.extend(parts)

    def shot(name):
        if shots:
            add('wait .22', 'shot '+name)

    add('feet 23.25 4.06 6.2 180', 'settle', 'expect room Room_G2')
    shot('gallery')
    add('press W','wait .53','release W','wait .75','settle', 'expect room Room_LT')
    shot('entry')
    add('walkto 25.75 0 0 5', 'settle', 'look 270 15', 'wait .35')
    shot('turned')
    add('tap Q', 'wait .65', 'tap V', 'wait .4', 'tap A', 'wait .55')
    shot('preview')
    add('tap R', 'wait 2.6', 'probe afterZ')
    shot('half')
    add('tap Q', 'wait .6', 'tap R', 'wait 2.6', 'probe afterX', 'expect room Room_LT')
    shot('centre')
    add('walkto 27.55 0 -2.92 4', 'lookat 24.15 1.6 .58', 'wait .35')
    shot('across')
    add('walkto 27.75 0 .48 4', 'lookat 22.98 1.67 0', 'wait .35')
    shot('rake')
    add('pan22 265 8 1.8', 'walkto 25.84 0 0 4', 'settle')
    if mode in ('stairs','climb'):
        add('walkto 22.36 1.1 0 5','settle','lookat 29.3 1.58 .1','probe rear')
        shot('rear')
        add('pan22 112 12 1.3', 'walkto 25.83 0 0 5','settle','probe down')
        shot('down')
    add('walkto 27.75 0 2.36 5', 'lookat 24.2 1.35 -.62', 'wait .35')
    shot('reverse')
    add('walkdoor 27.75 0 3.85 4','settle','expect room Room_G1','expect nofall')
    return steps


def launch(player, output, mode):
    assert mode in ('shots','stairs','climb','time','film','edge','offset','recovery')
    output = Path(output).resolve()
    output.parent.mkdir(exist_ok=True, parents=True)
    assert not output.exists()
    src = output.with_suffix('.json')
    with src.open('x') as f:
        json.dump({'steps':route(mode)}, f, indent=2)
    args = ['zsh','Tools/Visual12/ns12_tour.sh',str(Path(player).resolve()),str(output),
            'Level_C4_School','shots','-monitor','1','-aa','smaa-high','-tourShots',str(src),'-v21Study']
    if mode in ('time','climb'):
        args.extend(['-v21Trace','-v22Trace'])
    if mode=='film':
        args.extend(['-record',str(output/'movie'),'-recordFps','30','-recordQuality','94'])
    subprocess.run(args, cwd=ROOT, check=True)


if __name__ == '__main__':
    launch(*sys.argv[1:])
