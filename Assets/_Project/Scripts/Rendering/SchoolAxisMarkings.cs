using System;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 4's dual-axis lecture theatre (Room_LT, School_v1): tells its two rotation axes apart. The axes are world
    /// axes (RoomRotationMath), the paint rides on the shell, so after every quarter turn the strips that now run along
    /// world X take the X colour, those along world Z the Z colour, and those along world Y (never an axis: it is the
    /// gravity) fade to neutral. Each of the six faces has an axis disc in both variants (colour + a small X or Z letter);
    /// the one whose face normal now lies on world X / Z shows that axis's variant, turned so its letter stands upright;
    /// discs on the floor and ceiling hide. Updated only in a snapped pose, so nothing swaps colour half way through a
    /// turn. Presentation only (renderers and materials; the band flash still works through its property block).
    /// </summary>
    [DisallowMultipleComponent]
    public class SchoolAxisMarkings : MonoBehaviour
    {
        /// <summary>Band paint / line renderers and the room-local axis (0 X, 1 Y, 2 Z) each strip runs along.</summary>
        [SerializeField] Renderer[] strips = Array.Empty<Renderer>();
        [SerializeField] int[] stripAxis = Array.Empty<int>();
        [SerializeField] bool[] stripIsLine = Array.Empty<bool>();
        /// <summary>Indexed by world axis 0 X, 1 Y (neutral), 2 Z.</summary>
        [SerializeField] Material[] fill = new Material[3];
        [SerializeField] Material[] line = new Material[3];
        /// <summary>Per room-local face (+X, −X, +Y, −Y, +Z, −Z): the disc root at the face centre (null = no disc on that
        /// face) and its two variants' renderers.</summary>
        [SerializeField] Transform[] discs = new Transform[6];
        [SerializeField] Renderer[] discX = Array.Empty<Renderer>();
        [SerializeField] Renderer[] discZ = Array.Empty<Renderer>();
        [SerializeField] int[] discXFace = Array.Empty<int>();
        [SerializeField] int[] discZFace = Array.Empty<int>();
        /// <summary>World axes the room may turn about (bit 0 X, bit 2 Z).</summary>
        [SerializeField] int allowedMask = 0b101;

        static readonly Vector3[] FaceNormals =
            { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };

        readonly int[] m_Map = { -1, -1, -1 };
        Quaternion m_Applied = new Quaternion(0f, 0f, 0f, 0f);

        public void Configure(Renderer[] stripRenderers, int[] axes, bool[] isLine, Material[] fills, Material[] lines,
            Transform[] faceDiscs, Renderer[] xRenderers, int[] xFaces, Renderer[] zRenderers, int[] zFaces, int mask)
        {
            strips = stripRenderers;
            stripAxis = axes;
            stripIsLine = isLine;
            fill = fills;
            line = lines;
            discs = faceDiscs;
            discX = xRenderers;
            discXFace = xFaces;
            discZ = zRenderers;
            discZFace = zFaces;
            allowedMask = mask;
            m_Applied = new Quaternion(0f, 0f, 0f, 0f);
            m_DiscScale = RestDiscScale;
            ApplyDiscScale();
        }

        /// <summary>World axis (0 X, 1 Y, 2 Z) a room-local axis lies on under <paramref name="rotation"/>, or −1 when the
        /// rotation is not a whole number of quarter turns (within about 1°).</summary>
        public static int WorldAxisOf(Quaternion rotation, int localAxis)
        {
            Vector3 local = Vector3.zero;
            local[localAxis] = 1f;
            Vector3 w = rotation * local;
            for (int j = 0; j < 3; j++)
                if (Mathf.Abs(w[j]) > 0.9998f) return j;
            return -1;
        }

        /// <summary>The world axis each band strip shows now (for tests): strip index → 0 X, 1 Y, 2 Z.</summary>
        public int ShownAxisOf(int strip) => strip >= 0 && strip < stripAxis.Length && stripAxis[strip] >= 0 ? m_Map[stripAxis[strip]] : -1;
        public int StripCount => strips.Length;
        public Renderer StripAt(int i) => strips[i];

        void OnEnable() => m_Applied = new Quaternion(0f, 0f, 0f, 0f);

        /// <summary>Review 2026-12-08: the axis discs were the room's main visual; the blackboard wall, the seating and the
        /// lamps should tell the player which way is which first. At rest these are small waymarks; in preview or motion they step back further so the
        /// landing cue and the architecture stay readable. The HUD still names the selected world axis.</summary>
        public const float RestDiscScale = 0.45f;
        const float PreviewDiscScale = 0.30f;
        const float DiscScalePerSecond = 4f;

        NullSpace.Rooms.RoomRotationController m_Controller;
        NullSpace.Rooms.RoomShell m_Shell;
        float m_DiscScale = RestDiscScale;

        /// <summary>Current disc scale (1 = full size), for tests.</summary>
        public float DiscScale => m_DiscScale;

        static readonly int LectureMatrix = Shader.PropertyToID("_LTWorldToRoom");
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

    void LateUpdate()
        {
            Refresh();
            if (m_Shell == null) m_Shell = GetComponent<NullSpace.Rooms.RoomShell>();
            if (m_Controller == null) m_Controller = FindAnyObjectByType<NullSpace.Rooms.RoomRotationController>();
            bool active = m_Controller != null && m_Controller.Mode != NullSpace.Rooms.RotateMode.Idle && m_Controller.Room == m_Shell;
            ClipNeighbours(active && m_Shell != null && m_Controller.Mode == NullSpace.Rooms.RotateMode.Rotating);
        float goal = active ? PreviewDiscScale : RestDiscScale;
            if (Mathf.Approximately(m_DiscScale, goal) && discs != null && discs.Length > 0 && discs[0] != null
                && Mathf.Approximately(discs[0].localScale.x, goal)) return;
            m_DiscScale = Application.isPlaying ? Mathf.MoveTowards(m_DiscScale, goal, DiscScalePerSecond * Time.unscaledDeltaTime) : goal;
            ApplyDiscScale();
        }

        void ApplyDiscScale()
        {
            if (discs == null) return;
            foreach (Transform d in discs)
                if (d != null) d.localScale = Vector3.one * m_DiscScale;
        }

        /// <summary>Re-colour for the current pose (no-op mid-turn or when nothing changed).</summary>
        public void Refresh()
        {
            Quaternion q = transform.rotation;
            if (m_Applied.w != 0f || m_Applied.x != 0f || m_Applied.y != 0f || m_Applied.z != 0f)
                if (Quaternion.Angle(q, m_Applied) < 0.01f) return;
            for (int i = 0; i < 3; i++)
            {
                int j = WorldAxisOf(q, i);
                if (j < 0) return;          // mid-turn: keep the colours of the last pose
                m_Map[i] = j;
            }
            m_Applied = q;
            for (int i = 0; i < strips.Length; i++)
            {
                if (strips[i] == null || i >= stripAxis.Length || stripAxis[i] < 0) continue;
                int world = m_Map[stripAxis[i]];
                if ((allowedMask & (1 << world)) == 0) world = 1;
                Material m = i < stripIsLine.Length && stripIsLine[i] ? line[world] : fill[world];
                if (m != null && strips[i].sharedMaterial != m) strips[i].sharedMaterial = m;
            }
            var show = new int[6];          // per face: 0 none, 1 X, 3 Z
            for (int f = 0; f < 6; f++)
            {
                if (discs == null || f >= discs.Length || discs[f] == null) continue;
                Vector3 n = q * FaceNormals[f];
                int axis = Mathf.Abs(n.x) > 0.5f ? 0 : Mathf.Abs(n.z) > 0.5f ? 2 : 1;
                if (axis == 1 || (allowedMask & (1 << axis)) == 0) continue;
                show[f] = axis + 1;
                discs[f].rotation = Quaternion.LookRotation(n, Vector3.up);
            }
            for (int i = 0; i < discX.Length; i++) if (discX[i] != null) discX[i].enabled = show[discXFace[i]] == 1;
            for (int i = 0; i < discZ.Length; i++) if (discZ[i] != null) discZ[i].enabled = show[discZFace[i]] == 3;
        }
    }
}
