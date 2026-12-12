"""Measure a single seam in NULL SPACE's hall-motion.json capture. Needs OpenCV + NumPy.
Usage: python3 measure-seam.py [--check] /path/to/tourOut [more_tourOut_dirs ...] > samples.csv
Add --walk to emit walk geometry instead of the 50-frame pan. For each frame
the brightest-column measure is the maximum count of bright pixels in any one
column, not necessarily contiguous. A long horizontal rail can light many columns
but only a few rows per column. Keep the original raw brightness test too.
A 1080p window, 75° vertical FOV, and frame_%06d.jpg in tourOut/movie/ are expected.
Do not interpret these fixed-step captures as performance measurements.
"""
import csv
import re
import sys
from pathlib import Path
from statistics import median

import cv2
import numpy as np

def gray(path):
    frame = cv2.imread(str(path), cv2.IMREAD_GRAYSCALE)
    if frame is None or frame.shape != (1080,1920):
        raise ValueError(f"Missing frame or wrong resolution: {path}")
    return frame

def align(frame):
    # Match the column on the left of the measured wall rather than the seam itself.
    return frame[58:326,1050:1240]

def measure(folder, writer, walk=False):
    shots = [align(gray(folder / (label+'.png'))) for label in ('start','finish')]
    frames = sorted((folder/'movie').glob('frame_*.jpg'))
    if not frames or any(f.name != f'frame_{i:06}.jpg' for i,f in enumerate(frames)):
        raise ValueError(f"{folder}: expected a complete capture beginning at frame 0")
    matches = [[],[]]
    values, walking = [], []
    for i, f in enumerate(frames):
        frame = gray(f)
        for m, ref in zip(matches, shots):
            if cv2.mean(cv2.absdiff(align(frame),ref))[0] < 2:
                m.append(i)
        roi = frame[478:560,1370:1470]
        bright = frame[478:560,1676:] > 120
        walking.append((int(bright.any(axis=1).sum()), int(bright.any(axis=0).sum()),
                        int(bright.sum(axis=0).max()), int(bright.sum(axis=1).max())))
        values.append(float(np.median(roi.max(axis=1))))
    if min(map(len,matches)) < 3:
        raise ValueError(f"{folder}: verify start and finish shots and player FOV")
    a, b = max(matches[0])+1, min(matches[1])
    if b-a != 50:
        raise ValueError(f"{folder}: found {b-a} intermediate frames instead of 50. Check alignment manually.")
    seq = values[a:b]
    delta = [abs(x-y) for x,y in zip(seq,seq[1:])]
    # The walk starts at a different frame on cold and warm launches. Match
    # the end of the final W press in game time, which advances at recordFps.
    log = next((f for f in (folder/'run.log',folder/'tour.log') if f.is_file()), None)
    wrote_walk = False
    if log:
        text = log.read_text(errors='replace')
        fps = re.search(r' at (\d+) fps \(fixed step\)', text)
        events = re.findall(r'input key=W (press|release) pos=.*? t=([0-9.]+)', text)
        if fps and [action for action,_ in events[-2:]] == ['press','release']:
            rate = int(fps[1])
            start,end = [round(float(t)*rate) for _,t in events[-2:]]
            start = max(start,end-round(rate*22/24))
            if 0 <= start < end < a:
                window = walking[start:end]
                rows = [v[0] for v in window]
                if walk:
                    for i, sample in enumerate(window, start):
                        writer.writerow([folder.parent.name, folder.name, rate, i, *sample])
                    wrote_walk = True
                print(f"  approach {start}..{end-1}: {sum(v>0 for v in rows)}/{len(rows)} frames "
                      f"with a pixel >120, max affected rows: {max(rows)}/82", file=sys.stderr)
    if walk and not wrote_walk:
        raise ValueError(f"{folder}: missing log or approach events")
    if not walk:
        for j, value in enumerate(seq):
            writer.writerow([folder.name,j+1,a+j,value,'' if not j else delta[j-1],'' if not j else int(delta[j-1]>60)])
    print(f"{folder.name}  {a}..{b-1}  jumps>60: {sum(d>60 for d in delta)}/49  "
          f"range: {min(seq):g}..{max(seq):g}  mean |delta|: {np.mean(delta):.2f}  "
          f"initial hold median: {median(values[i] for i in matches[0]):g}", file=sys.stderr)

    return sum(d>60 for d in delta) <= 2 and np.mean(delta) < 10

if __name__ == '__main__':
    check = '--check' in sys.argv[1:]
    walk = '--walk' in sys.argv[1:]
    paths = [arg for arg in sys.argv[1:] if arg not in ('--check','--walk')]
    if not paths:
        raise SystemExit(__doc__)
    output = csv.writer(sys.stdout)
    if walk:
        output.writerow(["group","capture","fps","frame_zero_based","affected_rows","affected_columns",
                         "max_bright_in_one_column","max_bright_in_one_row"])
    else:
        output.writerow(["capture","sample","frame_zero_based","median_row_peak_8bit","abs_delta","over_60"])
    passed = [measure(Path(path).resolve(),output,walk) for path in paths]
    if check and not all(passed):
        raise SystemExit("Hall seam regressed. Expected at most two jumps and mean delta under 10.")
