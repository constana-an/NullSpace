"""School-only Q experiment, applied AFTER V21 to a closed throw-away player source."""
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[3]
SCRIPTS = Path('Assets/_Project/Scripts')
HUD = SCRIPTS / 'UI/HUDController.cs'
LINES = SCRIPTS / 'Rooms/RoomRotationPreview.cs'
TRACE = SCRIPTS / 'Rooms/V21Trace.cs'


def once(text, old, new):
    if text.count(old) != 1:
        raise ValueError('Unexpected source: ' + old[:90])
    return text.replace(old, new)


def lines(text):
    start = text.index('                var go = new GameObject($"PreviewLine_')
    stop = text.index('                m_Pool.Add(line);', start)+len('                m_Pool.Add(line);')
    block = text[start:stop]
    # Do not call Show, predict a turn, or set m_Used. Only inactive spares.
    body = '\n'.join(row[4:] for row in block.splitlines())
    body = once(body, '            go.transform.SetParent', '            go.SetActive(false);\n            go.transform.SetParent')
    helper = """        void AddPreviewLine25()
        {
""" + body + """
        }

        internal void ReserveSchoolLine25()
        {
            if (m_Used == 0 && m_Pool.Count < 4) AddPreviewLine25();
        }

"""
    marker = '        void Line(Vector3[] points, Color color, float width)'
    return once(text, marker, helper+marker)


def trace(text):
    marker = '            study = Array.IndexOf(args, "-v21Study") >= 0;'
    text = once(text, marker, marker + """
            School25 = Array.IndexOf(args, "-v25School") >= 0;""")
    marker = '        static bool study;'
    return once(text, marker, marker + """
        internal static bool School25 { get; private set; }
        internal static bool Timing25 => active != null;""")


MEMBERS = """        // Never change the live Label's text or visibility before Preview.
        // Measure the current locale and controls offscreen, once. Reveal uses fresh inputs.
        int schoolStage25;
        bool seenPreview25;
        readonly int[] schoolFrame25 = new int[6];
        readonly double[] schoolDuration25 = new double[6];

        void NoteSchool25(int i, double start)
        {
            schoolDuration25[i] = Time.realtimeSinceStartupAsDouble * 1000d - start;
            schoolFrame25[i] = Time.frameCount;
        }

        void ReportSchool25()
        {
            if (!V21Trace.Timing25 || schoolFrame25[5] == 0) return;
            for (int i = 0; i < 6; i++)
                if (schoolFrame25[i] > 0)
                    Debug.Log(FormattableString.Invariant($"[V25School] stage={i} frame={schoolFrame25[i]} ms={schoolDuration25[i]:F4}"));
            schoolFrame25[5] = 0;
        }

        string SchoolLabel25(RotationAxis axis, int sign)
        {
            string strafe = input != null ? input.StrafeLabel : "";
            string cycle = Key("RotateCycle") + (strafe.Length > 0 ? $" / {strafe}" : "");
            string detail = UiText.Get("rotate.hint", sign > 0 ? "+90" : "-90", cycle,
                Key("RotateExecute"), Key("Cancel"), UiText.Get("settings.comfort." + ComfortSettings.Rotation), Key("CycleComfort"));
            string caption = axis.ToString();
            if (rotation.Preview != null && rotation.Preview.TryGetAxisColour(axis, out Color c))
                caption = $"<b><color=#{ColorUtility.ToHtmlStringRGB(c)}>{caption}</color></b>";
            return UiText.Get("rotate.axis", caption, Key("RotateAxis")) + "\\n" + detail;
        }

        void PrepareSchool25()
        {
            if (!V21Trace.School25 || seenPreview25 || schoolStage25 >= 5 || rotation == null ||
                rotation.Player == null || rotation.Preview == null || input == null || GamePause.IsPaused ||
                m_Hint.panel == null || m_Hint.ClassListContains(HintVisibleClass)) return;
            var current = rotation.FindPlayerRoom();
            if (current == null || current.RoomId != "Room_LT" || current.Axes.Count != 2 ||
                !rotation.Preview.UsesLandingPreview(current)) return;
            double start = Time.realtimeSinceStartupAsDouble * 1000d;
            if (schoolStage25 == 0)
                m_Hint.MeasureTextSize(SchoolLabel25(current.Axes[0], 1), 1240f, VisualElement.MeasureMode.AtMost,
                    0f, VisualElement.MeasureMode.Undefined);
            else rotation.Preview.ReserveSchoolLine25();
            if (V21Trace.Timing25) NoteSchool25(schoolStage25, start);
            schoolStage25++;
        }

"""


def hud(text):
    marker = '        bool PaperLesson =>'
    text = once(text, marker, MEMBERS + marker)
    first = '                else if (previewing)\n                {'
    begin = text.index(first)
    end = text.index('\n                }\n            }', begin)
    block = text[begin:end]
    original = '\n'.join('    '+s for s in block[len(first)+1:].splitlines())
    replacement = first + """
                    bool lt = rotation.Room != null && rotation.Room.RoomId == "Room_LT" &&
                        rotation.Room.Axes.Count == 2 && level != null && level.LevelId == "Level_C4_School";
                    bool measure = lt && V21Trace.Timing25 && !seenPreview25;
                    double start25 = measure ? Time.realtimeSinceStartupAsDouble * 1000d : 0d;
                    if (lt && V21Trace.School25)
                        m_Hint.text = SchoolLabel25(rotation.SelectedAxis, rotation.Direction);
                    else
                    {
""" + original + """
                    }
                    if (measure) NoteSchool25(5, start25);
                    if (lt) seenPreview25 = true;"""
    text = once(text, block, replacement)
    marker = '            if (m_Toast != null) m_Toast.EnableInClassList'
    return once(text, marker, """            if (m_Hint != null && mode == RotateMode.Idle && level != null && level.LevelId == "Level_C4_School")
            {
                if (!seenPreview25) PrepareSchool25();
                else if (schoolFrame25[5] > 0 && Time.frameCount - schoolFrame25[5] > 12) ReportSchool25();
            }
""" + marker)


def apply(root):
    if (root != REPO / 'Builds/Visual25/StudyProject' or (root/'.git').exists()
            or (root/'Temp/UnityLockfile').exists()):
        raise ValueError('Need the closed Visual25/StudyProject disposable copy')
    outputs = {}
    for path, fn in [(HUD, hud), (LINES, lines), (TRACE, trace)]:
        dst = root/path
        if not dst.resolve().is_relative_to(root) or dst.stat().st_nlink != 1:
            raise ValueError(dst)
        old = dst.read_text()
        if 'School25' in old or 'AddPreviewLine25' in old:
            raise ValueError('Already patched: '+str(dst))
        new = fn(old)
        assert new.count('{') == new.count('}')
        outputs[dst] = new
    for dst, data in outputs.items():
        dst.write_text(data)
        print('School25', dst.relative_to(root))


if __name__ == '__main__':
    apply(Path(sys.argv[1]).resolve())
