#!/usr/bin/env python3
"""Solver sidecar of Level_C4_School, merged from the zone modules (each may export SIDECAR = {'boxSpots': {...},
'plates': {...}, 'notes_<Z>': '...'}), so no zone owns the single file levels/Level_C4_School.solver.json.

  merged()  -> dict for solve.Level(path, sidecar=merged(), ...)
  /opt/miniconda3/bin/python3 Tools/LevelSolver/c4_school/sidecar.py   # writes levels/Level_C4_School.solver.json
                                                                       # (solve.py then loads it by default)
"""
import json
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
OUT = HERE.parent / 'levels' / 'Level_C4_School.solver.json'


def merged():
    sys.path.insert(0, str(HERE.parent))
    from c4_school import load_all
    out = {'boxSpots': {}, 'plates': {}}
    for zone, mod in load_all().items():
        side = getattr(mod, 'SIDECAR', None) or {}
        for key, value in side.items():
            if key in ('boxSpots', 'plates'):
                clash = set(value) & set(out[key])
                if clash:
                    raise ValueError(f'zone {zone}: sidecar {key} {sorted(clash)} already declared by another zone')
                out[key].update(value)
            else:
                out[key] = value
    return {k: v for k, v in out.items() if v}


def write():
    OUT.write_text(json.dumps(merged(), indent=2, ensure_ascii=False) + '\n', encoding='utf-8')
    return OUT


if __name__ == '__main__':
    print(f'wrote {write()}')
