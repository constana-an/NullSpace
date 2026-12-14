"""Compare doors and room data before building. Run with the solver's Python."""
import json
from pathlib import Path
import sys
from layout import LEVEL, VARIANT, STUDY

sys.path.insert(0,str(STUDY/'Tools/LevelSolver'))
import gen_c4_school as school
import portal_clearance as pc

original = json.loads((STUDY/LEVEL).read_text())
path = STUDY/VARIANT
assert path == school.LEVEL_PATH
current = json.loads(path.read_text())
assert json.dumps(school.build()[0],indent=2,ensure_ascii=False)+'\n' == path.read_text()
print('Variant matches the C4 generator byte for byte.')


def table(level):
    names = {'Socket_LT_f','Socket_LT_u','Socket_G2_lt','Socket_G1_lt'}
    return {(r['socket'],r['pose'],tuple(sorted((r.get('neighbour_pose') or {}).items()))):round(r['clearance'],5)
            for r in pc.table(level) if r['socket'] in names}


old, new = table(original), table(current)
print('differences',[(k,old.get(k),new.get(k)) for k in set(old)|set(new) if old.get(k)!=new.get(k)])
assert old==new and len(old)==68
print('Same clearances for all', len(new), 'door and pose pairs.')
for sid in sorted(set(s for s,p,n in old)):
    print(sid, sorted((n[0][1] if n else p) for (s,p,n),gap in new.items() if s==sid and gap>0))


def without_seats(level):
    room = next(r for r in level['rooms'] if r['roomId']=='Room_LT')
    room['fixtures']=[f for f in room['fixtures'] if not f['id'].startswith('LT_Seat')]
    return level


assert without_seats(original)==without_seats(current)
print('Only LT seating differs.')
