"""A/B inputs use the same positions, keys and waits. Recording never supplies timings."""
import json
from pathlib import Path
import sys

HERE = Path(__file__).resolve().parent
TOURS = HERE.parent / 'BuildTour'


def capture_turn(yaw0, yaw1, pitch0, pitch1, frames):
    for j in range(1, frames+1):
        f = j/frames
        f *= f*(3-2*f)
        yield f'look {yaw0 + (yaw1-yaw0)*f:.4f} {pitch0 + (pitch1-pitch0)*f:.4f}'


def steps():
    # Chapter 4 starts tilted. Don't use roompose in a timing run.
    yield 'school', [
        'feet 25.75 .08 0 0','settle','expect room Room_LT','pan22 270 15 3',
        'tap Q','wait .65','tap Q','wait 1','tap Q','wait .45','tap V','wait .4',
        'tap A','wait .55','tap R','wait 2.6','probe afterZ','tap Q','wait .6',
        'tap R','wait 2.6','probe afterX','expect room Room_LT',
        'feet -2.5 12.05 6 90','settle','expect room Room_G4','start22',
        'walkto 14.5 12 6 8','pan22 184 7 1.7','pan22 90 0 1.4',
        'walkto 23 12 6 5','pan22 265 1 2.2','wait .35','expect room Room_G4',
        'probe galleryEnd','expect nofall']
    yield 'rotation', [
        'settle','walkdoor 0 0 8','expect room Room_R','walkto 0 0 16','look 0 10',
        'wait .8','tap Q','wait .65','tap Q','wait 1','tap Q','wait .55','tap R',
        'wait 2.6','probe afterX','expect room Room_R','walkdoor 0 0 23','expect room Room_X',
        'look 180 0','wait .6','expect nofall']
    # Start and end of each filmed stretch are explicit. No camera teleports inside G4.
    yield 'gallery', [
        'feet -2.5 12.05 6 90','settle','expect room Room_G4','wait .25','probe start4','shot start4',
        'walkto 14.5 12 6 9', *capture_turn(90,184,0,7,55),
        'wait .45','probe gate','shot gate',*capture_turn(184,90,7,0,45),
        'walkto 23 12 6 6',*capture_turn(90,265,0,1,82),'wait .45','probe back4','shot back4',
        'expect room Room_G4','expect nofall']
    # Fixed, reproducible bookends for pixel comparisons, plus a real door crossing in both directions.
    yield 'plates', [
        'feet 34.1 .05 2 90','settle','expect room Room_LOBBY','lookat 41.8 3.75 3','wait .4','probe lobby','shot lobby',
        'feet 13.5 12.05 6.8 90','settle','expect room Room_G4','lookat 23.5 12.3 5.8','wait .4',
        'probe passage','shot passage','lookat 14.5 13.7 4.48','wait .4','probe plaque','shot plaque',
        'feet 1.6 12.05 0.35 0','settle','expect room Room_401',
        'walkto 0.1 12 -1.5 5','lookat -1.6 12.85 -1.5','wait .6','look 270 0','press W',
        'wait 2.8','release W','wait .4','walkto .2 12 -1.5 5','walkto .2 12 1.5 5',
        'walkdoor 4.3 12 1.5 5','expect room Room_402','lookat 4 13.6 1.5',
        'wait .35','shot from402','walkdoor 4.2 12 1.5 5','expect room Room_401',
        'walkto .3 12 1.5 4','feet .3 12.05 1.5 90','settle','lookat 4 13.6 1.5',
        'wait .4','probe corridor','shot corridor','lookat 3.7 12.35 -.2','wait .4','shot cabinet',
        *json.loads((TOURS/'v14_school.json').read_text())['steps']]
    # Preserve the east alignment and final W interval from the V14 seam tool.
    hall = json.loads((TOURS/'hall-motion.json').read_text())['steps']
    hall = hall[:hall.index('shot finish')+1]
    hall += ['wait .45','look -25 0','wait .65','shot westStart']
    hall += [f'look {-25-.04*i:.2f} 0' for i in range(1,53)]
    hall += ['shot westFinish','wait .45']
    for label, sign in [('east',1),('west',-1)]:
        hall += [f'feet {4.8*sign} -29.93 -6.1 0','settle',f'lookat {8*sign} -29.4 -10',
                 'wait .45',f'probe {label}Foot',f'shot {label}Foot']
    hall += ['expect room Room_HALL','expect nofall']
    yield 'hall', hall
    yield 'wayback', [
        'settle','probe entry','shot entry','walkto 1.75 0 -1','wait .4','shot near',
        'walkdoor 1.75 0 2','expect room Room_K','wait .4','probe result','shot result',
        'look 0 -5','wait .7','probe back','shot back','look 180 -5','wait .45',
        'shot opposite','expect nofall']


def export(out):
    out.mkdir(parents=True)
    for label, route in steps():
        with (out/(label+'.json')).open('x') as fp:
            json.dump(dict(steps=route), fp, indent=2)
            fp.write('\n')


if __name__ == '__main__':
    export(Path(sys.argv[1]))
