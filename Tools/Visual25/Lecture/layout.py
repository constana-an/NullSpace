"""One fixture list for the solver, the generated scene and its embedded runtime TextAsset."""
from pathlib import Path
import json
import sys

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
STUDY = ROOT/'Builds/Visual25/StudyProject'
LEVEL = Path("Assets/_Project/Data/Levels/Level_C4_School.json")
VARIANT = Path("Assets/_Project/Data/Lecture/Level_C4_School.json")


def block(name, x0, x1, z0, z1, h):
    def point(x, y, z):
        return dict(x=round(x, 6), y=round(y, 6), z=round(z, 6))
    return dict(id="LT_Seats_"+name, type="Block",
                center=point((x0+x1)/2, h/2, (z0+z1)/2), size=point(x1-x0, h, z1-z0))


def fixtures():
    result = []
    # Desk / seat pairs have only 14 cm between them, too narrow for a capsule.
    # Keep the visible writing surface and backrest at different heights.
    for row in range(4):
        front = -.55-row*.825
        h = .30*(row+1)
        for bank, z0, z1 in [('N', .80, 3.849), ('S', -3.849, -.80)]:
            tag = bank+str(row+1)
            result.append(block(tag+'Desk', front-.437, front, z0, z1, h+.75))
            result.append(block(tag+'Back', max(-3.849,front-.825), front-.437, z0, z1, h+.90))
    x = -.90
    for i in range(8):
        end = x-2.05/7 if i != 7 else -3.849
        result.append(block('Step'+str(i+1),end,x,-.80,.80,.15*(i+1)))
        x = end
    return result


def install():
    if not (STUDY/'Library').is_dir() or (STUDY/'.git').exists() or (STUDY/'Temp/UnityLockfile').exists():
        raise RuntimeError(STUDY)
    src = json.loads((STUDY/LEVEL).read_text())
    lt = next(r for r in src['rooms'] if r['roomId']=='Room_LT')
    assert [f['id'] for f in lt['fixtures']] == ['LT_Seats_A','LT_Seats_B','LT_Seats_C','LT_SeatRail','LT_Lectern']
    lt['fixtures'] = fixtures() + lt['fixtures'][-1:]
    dst = STUDY/VARIANT
    dst.parent.mkdir(exist_ok=False)
    dst.write_text(json.dumps(src, ensure_ascii=False, indent=2)+'\n')
    # The compiled school shell does not include the independently authored seats.
    # Keep its input immutable. Use the same alternate level file for generation & play.
    script = STUDY/'Tools/LevelSolver/c4_school/zone_c.py'
    text = script.read_text()
    a = text.index('# Real raked seating')
    b = text.index('# Interface request',a)
    script.write_text(text[:a]+'def seating_blocks():\n    return '+repr(lt['fixtures'])+'\n\n\n'+text[b:])
    generator_path(STUDY)
    print(dst, len(lt['fixtures']))


def generator_path(root):
    # Never let gen_c4_school --write replace the source for the shared compiled shell.
    gen = root/'Tools/LevelSolver/gen_c4_school.py'
    target = 'Assets/_Project/Data/Levels/{LEVEL_ID}.json'
    text = gen.read_text()
    assert root == STUDY and text.count(target)==1
    gen.write_text(text.replace(target, 'Assets/_Project/Data/Lecture/{LEVEL_ID}.json'))


if __name__ == '__main__':
    install()
