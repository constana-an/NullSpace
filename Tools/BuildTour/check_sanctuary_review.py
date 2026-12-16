"""Check matching Sanctuary BuildTour evidence. Does not grade art or frame time."""
import argparse
import json
from pathlib import Path
import re
import struct


def require(ok, message):
    if not ok:
        raise ValueError(message)


def read_run(path):
    log = path.read_text()
    require(log.count('[Tour] PASS') == 1 and '[Tour] FAIL' not in log,
            f'{path}: expected one successful tour')
    start = re.findall(r'^\[Tour\] start (.+)$', log, re.M)
    require(len(start) == 1 and 'scene=Level_ParadoxSanctuary' in start[0],
            f'{path}: missing or unexpected scene')
    steps = re.findall(r'^\[Tour\] step (.+)$', log, re.M)
    require(steps, f'{path}: no steps')
    require(steps.count('expect nofall') == log.count('[Tour] expect nofall ok'),
            f'{path}: missing nofall result')
    return start[0], steps, re.findall(r'\b(?:fov|detail)=[\w.]+', log)


def check(root):
    checks = root / 'checks'
    runs = {p.name[6:] for p in checks.glob('before*.log')}
    require(runs and runs == {p.name[5:] for p in checks.glob('after*.log')},
            f'{checks}: missing or unmatched logs')
    shots = {}
    walks = 0
    for suffix in sorted(runs):
        before = read_run(checks / ('before' + suffix))
        after = read_run(checks / ('after' + suffix))
        require(before == after, f'{suffix}: settings or tour steps differ')
        start, steps, _ = after
        script = checks / (suffix[1:-4] + '.json')
        if script.is_file():
            require(json.loads(script.read_text()).get('steps') == steps,
                    f'{script}: saved tour differs from actual steps')
        width, height = map(int, start.split()[0].split('x'))
        walks += sum(step.startswith('walkto ') for step in steps)
        for step in steps:
            if step.startswith('shot '):
                name = step[5:] + '.png'
                require(name not in shots, f'{suffix}: repeated shot name {name}')
                shots[name] = (width, height)
    require(shots, 'no screenshots requested')
    for side in ('before', 'after'):
        files = {p.name for p in (root / side).glob('*.png')}
        require(files == shots.keys(), f'{side}: unmatched frames {files ^ shots.keys()}')
        for name, size in shots.items():
            path = root / side / name
            with path.open('rb') as f:
                header = f.read(24)
                require(header.startswith(b'\x89PNG\r\n\x1a\n\x00\x00\x00\rIHDR')
                        and header[16:] == struct.pack('>II', *size), f'{path}: wrong PNG header')
                f.seek(-12, 2)
                require(f.read() == b'\0\0\0\0IEND\xaeB\x60\x82', f'{path}: missing PNG end')
    if any((checks / name).exists() for name in ('before.txt', 'after.txt')):
        fingerprint = (checks / 'before.txt').read_bytes()
        require(fingerprint and fingerprint == (checks / 'after.txt').read_bytes(),
                'scene fingerprints differ')
    print(f'{root}: {len(shots)} matching frame pairs, {walks} walkto steps per version')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('archive', type=Path, help='folder with checks/, before/, after/')
    try:
        check(parser.parse_args().archive)
    except (OSError, ValueError) as error:
        parser.error(str(error))
