"""Keep static school walls outside the lecture cube during animated turns."""
from layout import STUDY

SHADER = 'Assets/_Project/Art/Shaders/SHD_School_Compiled.shader'
MARKS = 'Assets/_Project/Scripts/Rendering/SchoolAxisMarkings.cs'


def apply():
    if (STUDY/'.git').exists() or (STUDY/'Temp/UnityLockfile').exists() or not (STUDY/'Library').is_dir():
        raise RuntimeError(STUDY)

    def edit(path, substitutions):
        source = (STUDY/path).read_text()
        if "_LTBox" in source:
            raise ValueError(path)
        for old, new, count in substitutions:
            assert source.count(old)==count, old
            source = source.replace(old,new)
        (STUDY/path).write_text(source)

    # Retain the pre-sweep V21 gallery material for the matched old classroom.
    with (STUDY/'Library/Lecture-before.shader').open('xb') as backup:
        backup.write((STUDY/SHADER).read_bytes())
    edit(SHADER, [
        ('        _ClipMin (','        [HideInInspector] _LTKeep ("Lecture shell", Float) = 0\n        _ClipMin (',1),
        ('            half _Exposure;', '            half _LTKeep;\n            half _Exposure;',1),
        ('        CBUFFER_END','''        CBUFFER_END

        // Static neighbouring masonry can enter the cube's corners mid-turn.
        // Leave the rotating shell, its openings and the rest of the campus intact.
        float4x4 _LTWorldToRoom;
        float4 _LTBox;
        void ClipLecture(float3 positionWS)
        {
            UNITY_BRANCH if (_LTBox.w > 0 && _LTKeep < 0.5)
            {
                float3 local = mul(_LTWorldToRoom, float4(positionWS,1)).xyz - _LTBox.xyz;
                if (all(abs(local) < _LTBox.w)) discard;
            }
        }''',1),
        ('                SCHOOL_CLIPBOX(input.positionWS);',
         '                SCHOOL_CLIPBOX(input.positionWS);\n                ClipLecture(input.positionWS);',3)
    ])
    edit(MARKS, [
        ('        void LateUpdate()', '''        static readonly int LectureMatrix = Shader.PropertyToID("_LTWorldToRoom");
        static readonly int LectureBox = Shader.PropertyToID("_LTBox");
        bool m_Clipping;

        void OnDisable() => ClipNeighbours(false);

        void ClipNeighbours(bool turning)
        {
            if (!turning && !m_Clipping) return;
            m_Clipping = turning;
            if (turning)
            {
                var center = m_Shell.LocalPivot;
                Shader.SetGlobalMatrix(LectureMatrix, transform.worldToLocalMatrix);
                // Include the reveal and portal surface beyond the inner wall.
                Shader.SetGlobalVector(LectureBox, new Vector4(center.x, center.y, center.z, center.y + m_Shell.WallThickness + .12f));
            }
            else Shader.SetGlobalVector(LectureBox, Vector4.zero);
        }

        void LateUpdate()''',1),
        ('            float goal = active ?', '''            ClipNeighbours(active && m_Shell != null && m_Controller.Mode == NullSpace.Rooms.RotateMode.Rotating);
            float goal = active ?''',1)
    ])


if __name__ == '__main__':
    apply()
