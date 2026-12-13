"""Add a recording-only route to the disposable copy after prepare.py."""
from pathlib import Path
import sys

root = Path(sys.argv[1]).resolve()
if root != Path(__file__).resolve().parents[2]/'Builds/Visual20/StudyProject':
    raise ValueError(root)
if (root/'.git').exists() or (root/'Temp/UnityLockfile').exists():
    raise ValueError('Need a closed study project')
p = root/'Assets/_Project/Scripts/Puzzles/BuildTourOpera.cs'
s = p.read_text()
if 'FilmTurn(' in s:
    raise ValueError('Already installed')


def once(original, replacement):
    global s
    if s.count(original) != 1:
        raise ValueError(original)
    s = s.replace(original, replacement)


once('        IEnumerator OperaPassage()', '''        // Match the fixed capture step even if writing a frame stalls the player.
        IEnumerator FilmTurn(float yaw, float pitch, int frames)
        {
            var from = m_Motor.transform.rotation;
            var to = Quaternion.Euler(0f, yaw, 0f);
            float oldPitch = m_Camera.Pitch;
            for (int n = 1; n <= frames; ++n)
            {
                float q = Mathf.SmoothStep(0f, 1f, (float)n / frames);
                m_Motor.transform.rotation = Quaternion.Slerp(from, to, q);
                m_Camera.SetPitch(Mathf.Lerp(oldPitch, pitch, q));
                yield return null;
            }
        }

        IEnumerator OperaPassage()''')
once('            yield return WaitForLevel();', '''            bool film = trailer && Array.IndexOf(Environment.GetCommandLineArgs(), "-v20WalkBack") >= 0;
            yield return WaitForLevel();''')
once('point - f.Normal*1.47f', 'point - f.Normal*(film && m_Phase=="crossing" ? 3.85f : 1.47f)')
once('                yield return Wait(.55f);', '''                if (film && m_Phase=="crossing")
                {
                    yield return FilmTurn(0, -18, 48);
                    yield return FilmTurn(0, 10, 60);
                }
                yield return Wait(.55f);''')
once('                yield return Walk(path.main[i],false,12);', '''                if (film && i == 4)
                {
                    yield return FilmTurn(206, -8, 58);
                    yield return FilmTurn(269, 0, 76);
                }
                yield return Walk(path.main[i],false,12);''')
once('                if (photos) yield return Shot("return");', '''                if (photos) yield return Shot("return");
                if (film)
                {
                    m_Phase = "returnUp";
                    yield return FilmTurn(90, 0, 52);
                    yield return Walk(path.main[5], false, 10);
                    if (m_Failed) yield break;
                    yield return FilmTurn(90, -13, 48);
                    yield return FilmTurn(90, 0, 43);
                    yield return Walk(path.main[4], false, 12);
                    if (m_Failed) yield break;
                    yield return Walk(path.main[3], false, 10);
                    if (m_Failed) yield break;
                    yield return FilmTurn(180, -4, 94);
                    yield return FilmTurn(270, 12, 95);
                    yield return new WaitForSeconds(1.3f);
                    Probe("returnUp");
                    m_Phase = null;
                }''')
p.write_text(s)
