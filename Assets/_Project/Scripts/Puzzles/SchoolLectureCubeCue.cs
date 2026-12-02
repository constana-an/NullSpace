using System;
using NullSpace.Core;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NullSpace.UI;
using UnityEngine;

namespace NullSpace.Puzzles
{
    public enum LectureCubeAlignment
    {
        Turned = 0,
        TopMisaligned = 1,
        EastAligned = 2,
        Aligned = 3,
    }

    /// <summary>
    /// Chapter 4 Lecture Theatre (<c>Room_LT</c>) dual-axis optical feedback (Zone C): mounts rotating brass-light index
    /// frames around <c>Hole_LTT</c> and <c>Hole_LTE</c> so the player reads aperture alignment in real time as the cube
    /// turns:
    /// <list type="bullet">
    /// <item><b>EastAligned</b> (after <c>Z−</c>, Pose 11): the east aperture catches warm lobby light and chimes,
    /// confirming one turn remains.</item>
    /// <item><b>TopMisaligned</b> (Pose 17 decoy: top hole faces up in the wrong quadrant while <c>Socket_LT_f</c> lands
    /// on 1F): cool-amber shimmer, and stepping out into <c>G1</c>/<c>LOBBY</c> unlit gently explains the mismatch.</item>
    /// <item><b>Aligned</b> (Pose 0): both apertures flare sunlit gold with an optical lock chord.</item>
    /// </list>
    /// Runtime only, zero colliders.
    /// </summary>
    public sealed class SchoolLectureCubeCue : MonoBehaviour
    {
        static readonly Color RestColor = new Color(0.32f, 0.30f, 0.28f, 1f);
        static readonly Color DecoyColor = new Color(0.85f, 0.45f, 0.16f, 1f);
        static readonly Color HalfwayColor = new Color(1.28f, 0.88f, 0.32f, 1f);
        static readonly Color AlignedColor = new Color(1.65f, 1.38f, 0.72f, 1f);

        RoomGraphManager m_Graph;
        ZoneProgress m_Progress;
        PuzzleDirector m_Puzzle;
        HUDController m_Hud;
        RoomShell m_Cube;
        RoomAperture m_TopAperture, m_EastAperture;
        bool m_HasApertures;
        GameObject m_Rig;
        Material m_Mat;
        MaterialPropertyBlock m_Block;
        MeshRenderer[] m_TopRing, m_EastRing;
        AudioSource m_TopAudio, m_EastAudio;
        AudioClip m_HalfClip, m_LockClip;
        LectureCubeAlignment m_State = LectureCubeAlignment.Turned;
        string m_LastRoom;
        bool m_DecoyToastShown;
        int m_ShownPose = -1; // pose the rings show; zone reset / Undo / checkpoint load restore the pose without Rotated

        public LectureCubeAlignment CurrentAlignment => m_State;
        public bool DecoyToastShown => m_DecoyToastShown;

        public static LectureCubeAlignment ClassifyPose(RoomPose pose, Vector3 topOutwardLocal, Vector3 eastOutwardLocal)
        {
            Quaternion rot = pose.Rotation;
            bool topUp = Vector3.Dot(rot * topOutwardLocal.normalized, Vector3.up) > 0.9f;
            bool eastRight = Vector3.Dot(rot * eastOutwardLocal.normalized, Vector3.right) > 0.9f;
            if (topUp && eastRight) return LectureCubeAlignment.Aligned;
            if (eastRight) return LectureCubeAlignment.EastAligned;
            if (topUp) return LectureCubeAlignment.TopMisaligned;
            return LectureCubeAlignment.Turned;
        }

        void Start()
        {
            m_Graph = FindAnyObjectByType<RoomGraphManager>();
            m_Progress = FindAnyObjectByType<ZoneProgress>();
            m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
            m_Hud = FindAnyObjectByType<HUDController>();
            if (m_Graph == null) return;
            foreach (RoomShell r in m_Graph.Rooms)
                if (r != null && r.RoomId == "Room_LT") { m_Cube = r; break; }
            if (m_Cube == null) return;

            bool hasTop = false, hasEast = false;
            foreach (RoomAperture a in m_Cube.Apertures)
            {
                if (a.Id == "Hole_LTT") { m_TopAperture = a; hasTop = true; }
                else if (a.Id == "Hole_LTE") { m_EastAperture = a; hasEast = true; }
            }
            if (!hasTop || !hasEast) return;
            m_HasApertures = true;

            m_Mat = SchoolRuntimeMesh.CreateUnlitMaterial(RestColor);
            m_Rig = new GameObject("SchoolLectureCubeOpticalCue");
            m_Rig.transform.SetParent(m_Cube.transform, false);

            m_TopRing = BuildApertureRing(m_TopAperture, "TopRing", out m_TopAudio);
            m_EastRing = BuildApertureRing(m_EastAperture, "EastRing", out m_EastAudio);
            m_HalfClip = SynthMechanicalClick();
            m_LockClip = SchoolRuntimeMesh.SynthBellTone(587.33f, 880.00f, 1.55f);

            m_Cube.Rotated += OnCubeRotated;
            if (m_Puzzle != null) m_Puzzle.PuzzleReset += OnReset;
            UpdateAlignment(playSound: false);
        }

        void OnDestroy()
        {
            if (m_Cube != null) m_Cube.Rotated -= OnCubeRotated;
            if (m_Puzzle != null) m_Puzzle.PuzzleReset -= OnReset;
            if (m_TopAudio != null) NullSpace.Audio.AudioBus.Unregister(m_TopAudio);
            if (m_EastAudio != null) NullSpace.Audio.AudioBus.Unregister(m_EastAudio);
            if (m_HalfClip != null) Destroy(m_HalfClip);
            if (m_LockClip != null) Destroy(m_LockClip);
            if (m_Rig != null) Destroy(m_Rig);
            if (m_Mat != null) Destroy(m_Mat);
        }

        MeshRenderer[] BuildApertureRing(RoomAperture aperture, string prefix, out AudioSource src)
        {
            Vector3 outward = aperture.LocalOutwardNormal.normalized;
            Vector3 inward = -outward;
            Vector3 up = Mathf.Abs(Vector3.Dot(inward, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up;
            Vector3 right = Vector3.Cross(up, inward).normalized;
            Vector3 center = aperture.LocalCenter + inward * (m_Cube.WallThickness * 0.5f + 0.02f);

            var anchor = new GameObject(prefix + "_Anchor");
            anchor.transform.SetParent(m_Rig.transform, false);
            anchor.transform.localPosition = center;
            src = SchoolRuntimeMesh.AddChimeSource(anchor.transform, 0.42f, 3f, 18f);

            return SchoolRuntimeMesh.AddFrame(m_Rig.transform, prefix, center, right, up, inward,
                aperture.Size + 0.22f, aperture.Size + 0.22f, 0.06f, 0.025f, m_Mat);
        }

        void OnReset()
        {
            m_DecoyToastShown = false;
            m_LastRoom = null;
            UpdateAlignment(playSound: false);
        }

        void OnCubeRotated(RoomShell _) => UpdateAlignment(playSound: true);

        void Update()
        {
            if (m_Cube != null && m_HasApertures && m_Cube.Pose.Index != m_ShownPose) UpdateAlignment(playSound: false);
            if (m_Graph == null || m_Graph.PlayerRoom == null || m_Cube == null) return;
            string current = m_Graph.PlayerRoom.RoomId;
            if (current != m_LastRoom)
            {
                bool enteringGround = (current == "Room_G1" || current == "Room_LOBBY") && m_LastRoom == "Room_LT";
                if (enteringGround && m_State == LectureCubeAlignment.TopMisaligned && !m_DecoyToastShown
                    && (m_Progress == null || !m_Progress.LightReached("L")))
                {
                    m_DecoyToastShown = true;
                    m_Hud?.ShowInfoToast(() => UiText.Get("school.cube.decoy"), 4.5f);
                }
                m_LastRoom = current;
            }
        }

        void UpdateAlignment(bool playSound)
        {
            if (m_Cube == null || !m_HasApertures) return;
            LectureCubeAlignment next = ClassifyPose(m_Cube.Pose, m_TopAperture.LocalOutwardNormal, m_EastAperture.LocalOutwardNormal);
            bool changed = next != m_State;
            m_State = next;
            m_ShownPose = m_Cube.Pose.Index;

            Color topCol = RestColor, eastCol = RestColor;
            switch (m_State)
            {
                case LectureCubeAlignment.TopMisaligned:
                    topCol = DecoyColor;
                    break;
                case LectureCubeAlignment.EastAligned:
                    eastCol = HalfwayColor;
                    break;
                case LectureCubeAlignment.Aligned:
                    topCol = AlignedColor;
                    eastCol = AlignedColor;
                    break;
            }
            SchoolRuntimeMesh.SetColor(m_TopRing, topCol, ref m_Block);
            SchoolRuntimeMesh.SetColor(m_EastRing, eastCol, ref m_Block);

            if (!playSound || !changed) return;
            if (m_State == LectureCubeAlignment.EastAligned && m_EastAudio != null)
            {
                if (m_HalfClip != null) m_EastAudio.PlayOneShot(m_HalfClip, 0.85f);
            }
            else if (m_State == LectureCubeAlignment.Aligned && m_TopAudio != null && m_LockClip != null)
                m_TopAudio.PlayOneShot(m_LockClip, 1f);
        }

        /// <summary>Short wooden/metal detent pulse distinguishing Pose 11 mechanical progress from full optical lock.</summary>
        static AudioClip SynthMechanicalClick()
        {
            const int rate = 44100;
            const float seconds = 0.24f;
            int n = Mathf.CeilToInt(seconds * rate);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Min(1f, t / 0.004f) * Mathf.Exp(-18f * t);
                data[i] = env * (0.60f * Mathf.Sin(2f * Mathf.PI * 260f * t) + 0.40f * Mathf.Sin(2f * Mathf.PI * 690f * t));
            }
            var clip = AudioClip.Create("CubeHalfClick", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
