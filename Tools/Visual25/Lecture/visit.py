"""Exercise the delivered double-click launcher in a new save. Stop only the process we spawned."""
from pathlib import Path
import subprocess
import sys
import time


def test(player, directory):
    dest = Path(directory).resolve()
    dest.mkdir(parents=True,exist_ok=False)
    movie = dest / 'frames'
    with (dest/'launch.log').open('x') as log:
        p = subprocess.Popen([str(Path(player).resolve()), '-record', str(movie), '-recordFps', '30',
                              '-recordQuality','90'], stdout=log, stderr=subprocess.STDOUT)
        try:
            start = time.monotonic()
            while time.monotonic()-start < 120 and p.poll() is None:
                if (movie/'frame_000195.jpg').is_file():
                    break
                time.sleep(.5)
            assert p.poll() is None and (movie/'frame_000195.jpg').is_file()
        finally:
            if p.poll() is None:
                p.terminate()
                p.wait(timeout=15)
    profile = Path((dest/'launch.log').read_text().splitlines()[0].split(' ',1)[1])
    path=profile/'player.log'
    print(path)
    lines = path.read_text()
    assert '[LectureVisit] G2 gallery' in lines and '[Tour] start' not in lines
    assert not any(k in lines for k in ['Exception:', 'Shader error', 'ERROR:'])
    print('PASS: independent start in G2')


if __name__=='__main__':
    test(*sys.argv[1:])
