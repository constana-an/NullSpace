"""Copy the study and patch only the disposable Unity project, never the checkout."""
from pathlib import Path
import sys, shutil
src=Path(__file__).resolve().parent
root=Path(sys.argv[1]).resolve()
expected=src.parents[1]/'Builds/Visual20/StudyProject'
if root!=expected or (root/'.git').exists() or (root/'Temp/UnityLockfile').exists():
    raise RuntimeError('Need a closed, disposable study copy under Builds/Visual20')
a=root/'Assets/_Project'
for shader in ('StudySky.shader','StudyStone.shader'):
    shutil.copyfile(src/shader,a/'Resources'/shader)
shutil.copyfile(src/'SanctuaryStudy.cs',a/'Scripts/Playtests/SanctuaryStudy.cs')
p=a/'Scripts/Puzzles/BuildTour.cs'
s=p.read_text()
if 'm_StudyFrames' not in s:
    s=s.replace('        void Update()','''        readonly List<(int frame,string phase,float dt,bool focus,Vector3 feet,float yaw,float pitch)> m_StudyFrames = new(18000);

        void ExportStudyFrames()
        {
            if (m_Mode != "shots" && m_Mode != "opera") return;
            using var f = new StreamWriter(Path.Combine(m_Out,"frames.csv"));
            f.WriteLine("frame,phase,ms,focus,x,y,z,yaw,pitch");
            foreach (var r in m_StudyFrames)
                f.WriteLine(FormattableString.Invariant($"{r.frame},{r.phase},{r.dt:F5},{r.focus},{r.feet.x:F4},{r.feet.y:F4},{r.feet.z:F4},{r.yaw:F3},{r.pitch:F3}"));
        }

        void Update()''').replace('            Report();','            ExportStudyFrames();\n            Report();').replace('            if (m_Phase == null) return;', '''            if (m_Phase == null) return;
            if (m_Motor && m_Camera)
                m_StudyFrames.Add((Time.frameCount,m_Phase,Time.unscaledDeltaTime*1000f,Application.isFocused,m_Motor.FeetPosition,m_Motor.transform.eulerAngles.y,m_Camera.Pitch));''')
    p.write_text(s)
p=a/'Scripts/Puzzles/BuildTourShots.cs'
s=p.read_text()
if 'case "pan20"' not in s:
    s=s.replace('["feet"] = (4, 5)', '["pan20"] = (3,3), ["feet"] = (4, 5)').replace('case "feet":','''case "pan20":
                {
                    Quaternion from=m_Motor.transform.rotation;
                    Quaternion to=Quaternion.Euler(0, Num(w[1]), 0);
                    float pitch=m_Camera.Pitch;
                    float duration=Num(w[3]);
                    for (float t=0; t<duration; t+=Time.unscaledDeltaTime)
                    {
                        float u=Mathf.SmoothStep(0f,1f,t/duration);
                        m_Motor.transform.rotation=Quaternion.Slerp(from,to,u);
                        m_Camera.SetPitch(Mathf.Lerp(pitch,-Num(w[2]),u));
                        yield return null;
                    }
                    m_Motor.transform.rotation=to;
                    m_Camera.SetPitch(-Num(w[2]));
                    break;
                }
                case "feet":''')
    p.write_text(s)

# Fail closed if the checkout no longer matches the instrumentation sites.
for name, needles in [
    ('BuildTour.cs', ('void ExportStudyFrames()', 'ExportStudyFrames();', 'm_StudyFrames.Add(')),
    ('BuildTourShots.cs', ('["pan20"]', 'case "pan20":'))
]:
    content=(a/'Scripts/Puzzles'/name).read_text()
    for needle in needles:
        if content.count(needle)!=1:
            raise RuntimeError(f'{name}: expected one match for {needle}')

# The optional timing experiment is confined to the isolated study player.
p=a/'Scripts/Puzzles/LevelFlowDirector.cs'
s=p.read_text()
hook='NullSpace.Playtests.SanctuaryStudy.PreparePassage(this);'
site='m_StreetLoad = LevelFlow.PrepareHandoff(GoalScene);'
if s.count(site)!=1:raise RuntimeError('Unexpected opera handoff')
if hook not in s:
    p.write_text(s.replace(site,site+'\n                    '+hook))
