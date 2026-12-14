"""Apply after the V22–24 study patches. --check only validates anchors on main."""
from pathlib import Path
import sys

HERE = Path(__file__).resolve().parent
BASE = HERE.parents[2]
SRC = Path('Assets/_Project/Scripts')

def plan(root, check=False):
    files = {}
    def swap(name, old, new):
        p = root / SRC / (name + '.cs')
        if not p.resolve().is_relative_to(root) or p.stat().st_nlink != 1 and not check:
            raise ValueError('expected a private copy of ' + str(p))
        s = files[p] if p in files else p.read_text()
        if s.count(old) != 1:
            raise ValueError((p, old, s.count(old)))
        files[p] = s.replace(old, new)

    tour = 'Puzzles/BuildTour'
    anchor = 'yield return run;' if check else 'Trace22.Save(m_Out);'
    swap(tour, anchor, anchor + '\n            Inn25.Save(m_Out);')
    swap(tour,'tour.m_Mode = args[i + 1];','tour.m_Mode = args[i + 1];\n            Inn25.Install();')
    files[root / SRC / (tour + '.cs')] += '\n' + (HERE / 'Inn25.cs.txt').read_text()
    gpu = 'LatestGpuMs = gpu * 1000f;'
    swap('Rendering/FrameTimeProbe', gpu, gpu + '\n                Inn25.Gpu(m_Timing[0]);')
    for name, tag in [
        ('Rooms/DoorTraversalController', 'Door'),
        ('Rendering/MembraneThroughView', 'Films'),
        ('Rendering/RoomVisibility','Rooms'),
        ('Rendering/SnowInnSteamPresenter','Vapour'),
        ('Rendering/SnowInnContactShadow','Shadow'),
        ('Rendering/SnowInnShojiPresenter','Paper'),
        ('Rendering/SnowInnActLook','Act'),
        ('Puzzles/ShojiSystem','Shoji'),
        ('Puzzles/SnowSystem','Snow'),
        ('Puzzles/SteamSystem','Steam'),
        ('Puzzles/FootprintSystem','Feet'),
        ('Audio/SnowInnMusicDirector','Music'),
    ]:
        method = 'LateUpdate' if tag in ('Films','Rooms','Vapour','Shadow') else 'Update'
        anchor = 'void ' + method + '()\n        {'
        swap(name, anchor, anchor + '\n            using var scopeInn25 = new Inn25.Scope(Inn25.Part.' + tag + ');')

    # Preserve visibility tests and the downward ray every frame. Only skip writes
    # to the privately owned quad when the exact world pose, parent, local scale
    # and material strength still match. Do not use Unity's fuzzy == operators.
    shadow = 'Rendering/SnowInnContactShadow'
    swap(shadow, 'Transform m_Blob;', '''Transform m_Blob;
        bool m_HasShadow25;
        Vector3 m_Point25, m_Normal25;
        Matrix4x4 m_Parent25;
        float m_Size25, m_Fade25;''')
    swap(shadow, 'm_BlobRenderer.enabled = show;', '''if (!Inn25.Study || m_BlobRenderer.enabled != show) m_BlobRenderer.enabled = show;
            if (!show) m_HasShadow25 = false;''')
    pose = 'm_Blob.SetPositionAndRotation(hit.point + hit.normal * 0.006f, Quaternion.LookRotation(-hit.normal));'
    size = 'float size = Mathf.Max(b.size.x, b.size.z) * (1.35f + height * 0.4f);'
    swap(shadow, pose + '\n            ' + size, size + '''
            if (Inn25.Study)
            {
                Transform parent = m_Blob.parent;
                Matrix4x4 world = parent ? parent.localToWorldMatrix : Matrix4x4.identity;
                if (m_HasShadow25 && m_Point25.Equals(hit.point) && m_Normal25.Equals(hit.normal) &&
                    world.Equals(m_Parent25) && size == m_Size25 && fade == m_Fade25)
                {
                    Inn25.Skipped();
                    return;
                }
                m_HasShadow25 = true;
                m_Point25 = hit.point;
                m_Normal25 = hit.normal;
                m_Parent25 = world;
                m_Size25 = size;
                m_Fade25 = fade;
            }
            ''' + pose)
    return files

if __name__ == '__main__':
    check = sys.argv[1:] == ['--check']
    root = BASE if check else Path(sys.argv[1]).resolve()
    if not check and (root != BASE / 'Builds/Visual25/StudyProject' or (root/'.git').exists()):
        sys.exit('V25 isolated project only')
    files = plan(root, check)
    if not check:
        for path, text in files.items():
            path.write_text(text)
    print('Inn25', 'checked' if check else 'prepared', len(files), 'scripts')
