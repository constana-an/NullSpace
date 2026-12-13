"""Apply the V24 opt-in study only to a disposable player project."""
from pathlib import Path
import shutil
import sys

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]


def sub(text, old, new):
    if text.count(old) != 1:
        raise ValueError('unexpected V24 anchor: ' + old)
    return text.replace(old, new)


def prepare(work):
    work = work.resolve(strict=True)
    if work == ROOT or (work/'.git').exists() or (work/'Temp/UnityLockfile').exists():
        raise ValueError('Only use an idle, isolated study project')
    a = work/'Assets/_Project'
    look = a/'Scripts/Rendering/SnowInnActLook.cs'
    shots = a/'Scripts/Puzzles/BuildTourShots.cs'
    walls = a/'Art/Shaders/SHD_SnowInn_Compiled.shader'
    lip = a/'Resources/V24Frost.shader'
    for p in (look, shots, walls, lip):
        if work not in p.resolve().parents or p.resolve() == (ROOT / p.relative_to(work)).resolve():
            raise ValueError('Refusing a linked project path')
    if lip.exists():
        raise FileExistsError(lip)
    src = sub(look.read_text(), '            Active = this;', '''            Active = this;
            BeginV24();''')
    src = sub(src, '            ActDirector.Changed -= OnChanged;', '''            EndV24();
            ActDirector.Changed -= OnChanged;''')
    src = sub(src, '        void Start()', (HERE/'Look.cs.inc').read_text()+'\n        void Start()')
    src = sub(src, '            AppliedAct = a;', '''            AppliedAct = a;
            Shader.SetGlobalFloat("_V24Guest", a == Night ? 1f : 0f);''')
    shader = sub(walls.read_text(), '            half4 Frag(Varyings input) : SV_Target',
                 (HERE/'Sill.hlsl').read_text()+'\n            half4 Frag(Varyings input) : SV_Target')
    shader = sub(shader, '                c = MixFog(c, input.fog);',
                 '''                [branch] if (_V24Sill > 0.5)
                    c = SillBounce(c, input.bath + _BathOrigin.xyz, albedo);
                c = MixFog(c, input.fog);''')
    tour = sub(shots.read_text(), '["roompose"] = (2, 9)', '["act24"] = (1, 1), ["roompose"] = (2, 9)')
    tour = sub(tour, '                case "roompose":', '''                case "act24":
                {
                    var inn = FindAnyObjectByType<PuzzleDirector>();
                    if (!inn || inn.gameObject.scene.name != "Level_C6_SnowInn" || !inn.Acts ||
                        !int.TryParse(w[1], out int next24) || next24 < 1 || next24 >= inn.Acts.Count ||
                        !inn.RequestActSwitch(next24, inn.Acts.Layout.acts[next24].startVia))
                    { yield return Fail("invalid V24 act"); yield break; }
                    float limit24 = Time.realtimeSinceStartup + 12f;
                    while (inn.Acts.Current != next24 || inn.State != PuzzleState.Playing ||
                           inn.ResetPending || inn.FadeAlpha > 0f)
                    {
                        if (Time.realtimeSinceStartup >= limit24) { yield return Fail("V24 act timeout"); yield break; }
                        yield return null;
                    }
                    yield return Wait(3.2f);
                    Debug.Log($"[V24] act={inn.Acts.CurrentId}");
                    break;
                }
                case "roompose":''')
    lip.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(HERE/'V24Frost.shader', lip)
    for path, data in [(look, src), (walls, shader), (shots, tour)]:
        # Replace, don't truncate. Also safe for a hard-linked study clone.
        temp = path.with_name(path.name+'.v24')
        with temp.open('x') as f:
            f.write(data)
        temp.replace(path)
    print('V24 opt-in -v24Study / -v24Ice prepared in', work)


if __name__ == '__main__':
    prepare(Path(sys.argv[1]))
