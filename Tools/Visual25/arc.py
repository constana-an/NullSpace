"""r2 only. Keep both r1 and the original selectable in the same player."""
from pathlib import Path
import sys
root=Path(sys.argv[1]).resolve()
assert root==Path(__file__).resolve().parents[2]/'Builds/Visual25/StudyProject'
assert not (root/'.git').exists() and not (root/'Temp/UnityLockfile').exists()
src=root/'Assets/_Project/Scripts/Puzzles/ChapterOutroDirector.cs'
assert not src.is_symlink()
s=src.read_text()
def replace(old,new):
    global s
    assert s.count(old)==1,old
    s=s.replace(old,new)
replace('        Renderer exitShell25;', '        bool highArc25;\n        Renderer exitShell25;')
replace('            StartPaper25();','''            StartPaper25();
            highArc25 = paper25 && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-v25Arc") >= 0;
            if (highArc25) Debug.Log("[V25Paper] raised");''')
replace('(Seconds-.55f)/.56f','(Seconds-(highArc25 ? .16f : .55f))/.56f')
replace('m_Heading, Seconds, out float fovBlend);','m_Heading, Seconds, out float fovBlend, highArc25 ? 22f : RiseHeight);')
replace('Vector3 heading, float t, out float fovBlend)','Vector3 heading, float t, out float fovBlend, float riseHeight = RiseHeight)')
replace('Vector3 rise = start + Vector3.up * RiseHeight;', 'Vector3 rise = start + Vector3.up * riseHeight;')
src.write_text(s)
