"""Per-zone content of Level_C4_School (one module per zone; see context.py for the API and the SOLVED format).

Zone order = gen_c4_school.ZONES = progress-lamp order: A, B, E, C, L, D, R, S.
"""
from importlib import import_module

ZONE_MODULES = {z: f'c4_school.zone_{z.lower()}' for z in ('A', 'B', 'E', 'C', 'L', 'D', 'R', 'S')}


def load(zone):
    return import_module(ZONE_MODULES[zone])


def load_all():
    return {z: load(z) for z in ZONE_MODULES}
