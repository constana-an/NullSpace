"""Inject the V21 A/B controls and observation points into a disposable copy."""
from pathlib import Path
import sys

HERE = Path(__file__).resolve().parent
BASE = HERE.parents[1]
CONTROLLER = Path('Assets/_Project/Scripts/Rooms/RoomRotationController.cs')
SHADER = Path('Assets/_Project/Art/Shaders/SHD_School_Compiled.shader')


def once(text, old, new):
    if text.count(old) != 1:
        raise ValueError(f'Expected exactly one insertion site for {old!r}')
    return text.replace(old, new)


def controller(text):
    for key, marker in [('Open', '            SelectedAxis = room.Axes[0];'),
                        ('Axis', '            SelectedAxis = SelectedAxis == Room.Axes[0]'),
                        ('Direction', '            Direction = other;'),
                        ('Confirm', '            var transaction = RoomRotationTransaction.Begin('),
                        ('Cancel', '            preview.Hide();\n            Room = null;')]:
        text = once(text, marker, f'            V21Trace.StartAction("{key}");\n' + marker)
    for key, marker in [('Open', '            RefreshPreview();\n            return true;'),
                        ('Axis', '            RefreshPreview();\n            if (!m_AllowPlus'),
                        ('Direction', '            Direction = other;\n            RefreshPreview();'),
                        ('Confirm', '            SetMode(RotateMode.Rotating);'),
                        ('Cancel', '            V21Trace.StartAction("Cancel");\n            preview.Hide();')]:
        site = 'RefreshPreview();' if key in ['Open', 'Axis', 'Direction'] else ('preview.Hide();' if key == 'Cancel' else 'SetMode(RotateMode.Rotating);')
        text = once(text, marker, marker.replace(site, site+'\n            V21Trace.Done(this, Room);'))
    for site, before, after in [
        ('            m_RejectPlus = RoomRotationTransaction.Check(', '            V21Trace.StartCheck();\n', ''),
        ('            m_AllowMinus = m_RejectMinus == RotationRejection.None;', '', '\n            V21Trace.EndCheck(m_AllowPlus, m_AllowMinus);'),
        ('                preview.SetAxes(Room.Axes, SelectedAxis);', '                V21Trace.StartBuild();\n', ''),
        ('                preview.Show(Room, Direction, m_AllowPlus, m_AllowMinus, PlayerOccupant(), player.transform.forward);', '', '\n                V21Trace.EndBuild();'),
        ('            if (committed) RotationCompleted?.Invoke(room);', '            V21Trace.StartAction("Landed");\n            V21Trace.Done(this, room);\n', '')]:
        text = once(text, site, before + site + after)
    return text


def shader(text):
    site = '            half3 Albedo(float id, float2 uv)'
    text = once(text, site, '            float _NS21Gallery;\n\n' + site)
    site = '                half3 c = Filmic(lit * _Exposure);'
    return once(text, site, (HERE/'Gallery.hlsl').read_text() + '\n' + site)


def copy_changes(root):
    if root not in (BASE/'Builds/Visual22/StudyProject',BASE/'Builds/Visual25/StudyProject') or (root/'.git').exists() or (root/'Temp/UnityLockfile').exists():
        raise ValueError('Need the closed joint study copy under Builds/Visual22 or Builds/Visual25')
    trace = root/CONTROLLER.with_name('V21Trace.cs')
    outputs = {root/CONTROLLER:controller((root/CONTROLLER).read_text()),
               root/SHADER:shader((root/SHADER).read_text()),
               trace:(HERE/'V21Trace.cs').read_text()}
    for p in outputs:
        if not p.resolve().is_relative_to(root) or (p == trace and p.exists()):
            raise ValueError(p)
    for p, text in outputs.items():
        p.write_text(text)
        print('V21',p.relative_to(root))


if __name__ == '__main__':
    copy_changes(Path(sys.argv[1]).resolve())
