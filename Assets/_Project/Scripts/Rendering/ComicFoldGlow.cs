using System.Collections.Generic;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 3 comic fold panel (Comic_v2, Editor/ComicDoorDecor.cs FoldSheet): the panel's edge reacts when the
    /// gameplay light beam reaches it (2026-11-19 playtest, finale F3: the player had the light on the crease under
    /// their feet for two and a half minutes without noticing). When a beam starts touching this panel (a trace ends on
    /// the sealed sheet, or passes through the folded opening), a sun-yellow rim round the opening flashes once
    /// (<see cref="FlashSeconds"/>) while the red folded corner lifts off the sheet and settles; while the light stays,
    /// a soft rim remains. Light already there when the level starts shows the soft rim without the flash.
    /// Presentation only: listens to <see cref="LightBeamSystem.Recomputed"/>, never changes power or the graph.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class ComicFoldGlow : MonoBehaviour
    {
        public const float FlashSeconds = 0.9f, SteadyAlpha = 0.45f, CornerLift = 0.12f, RimGrow = 0.06f;
        static readonly int ColorId = Shader.PropertyToID("_Color");

        public string socketId;
        /// <summary>The rim (enabled only while it shows; colour from its material, alpha animated).</summary>
        public Renderer rim;
        /// <summary>The sealed sheet's folded corner (lifts toward the room during the flash), optional.</summary>
        public Transform corner;
        public Color tint = new Color(1f, 0.79f, 0.24f, 1f);

        LightBeamSystem m_System;
        RoomGraphManager m_Graph;
        MaterialPropertyBlock m_Block;
        Vector3 m_CornerRest, m_RimScale = Vector3.one;
        float m_FlashAge = float.PositiveInfinity;
        bool m_Started, m_HaveRest;

        /// <summary>A beam touches this panel now.</summary>
        public bool IsLit { get; private set; }
        /// <summary>How many times the light arrived (rising edges after level start).</summary>
        public int FlashCount { get; private set; }
        /// <summary>The rim's current alpha (0 = not drawn).</summary>
        public float RimAlpha { get; private set; }

        void Start()
        {
            m_Graph = FindAnyObjectByType<RoomGraphManager>();
            m_System = FindAnyObjectByType<LightBeamSystem>();
            Rest();
            if (m_System != null) m_System.Recomputed += OnRecomputed;
            IsLit = Touched();   // level start: no flash for light that is already there
            m_Started = true;
            Pose(IsLit ? SteadyAlpha : 0f, 0f);
        }

        void OnDestroy()
        {
            if (m_System != null) m_System.Recomputed -= OnRecomputed;
        }

        void OnRecomputed()
        {
            if (!m_Started) return;
            bool lit = Touched();
            if (lit && !IsLit)
            {
                m_FlashAge = 0f;
                FlashCount++;
            }
            IsLit = lit;
        }

        void Update()
        {
            if (!m_Started) return;
            float flash = 0f;
            if (m_FlashAge < FlashSeconds)
            {
                m_FlashAge += Time.deltaTime;
                float k = Mathf.Clamp01(m_FlashAge / FlashSeconds);
                // fast rise (first 15%), then a slow fall: one clear flash
                flash = k < 0.15f ? k / 0.15f : 1f - (k - 0.15f) / 0.85f;
            }
            float steady = IsLit ? SteadyAlpha : 0f;
            Pose(Mathf.Max(steady, flash), flash);
        }

        /// <summary>Poses the rim and the corner (alpha 0..1, flash 0..1); also used by the editor capture tool.</summary>
        public void Pose(float alpha, float flash)
        {
            Rest();
            RimAlpha = alpha;
            if (rim != null)
            {
                rim.enabled = alpha > 0.01f;
                if (m_Block == null) m_Block = new MaterialPropertyBlock();
                m_Block.SetColor(ColorId, new Color(tint.r, tint.g, tint.b, alpha));
                rim.SetPropertyBlock(m_Block);
                rim.transform.localScale = m_RimScale * (1f + RimGrow * flash);
            }
            if (corner != null)
            {
                // the corner's local −z points into the room (socket frame)
                float lift = CornerLift * Mathf.Sin(Mathf.Clamp01(flash) * Mathf.PI * 0.5f);
                corner.localPosition = m_CornerRest + corner.localRotation * Vector3.back * lift;
            }
        }

        void Rest()
        {
            if (m_HaveRest) return;
            m_HaveRest = true;
            if (corner != null) m_CornerRest = corner.localPosition;
            if (rim != null) m_RimScale = rim.transform.localScale;
        }

        bool Touched()
        {
            if (m_System == null || m_Graph == null || string.IsNullOrEmpty(socketId) || m_Graph.RoomOf(socketId) == null) return false;
            DoorFrame frame = m_Graph.FrameOf(socketId);
            return Touches(frame, m_System.Traces);
        }

        /// <summary>Does any segment end of these traces lie on the panel (the opening rectangle, a little margin, the
        /// wall's depth)? A beam stopped by a sealed panel ends on it; one crossing a folded opening ends at its plane.</summary>
        public static bool Touches(DoorFrame frame, IReadOnlyList<BeamTrace> traces)
        {
            if (traces == null) return false;
            Quaternion inv = Quaternion.Inverse(frame.Rotation);
            bool On(Vector3 p)
            {
                Vector3 l = inv * (p - frame.Center);
                return Mathf.Abs(l.x) <= frame.Width * 0.5f + 0.05f && Mathf.Abs(l.y) <= frame.Height * 0.5f + 0.05f
                    && Mathf.Abs(l.z) <= frame.Thickness * 0.5f + 0.1f;
            }
            foreach (BeamTrace trace in traces)
                foreach (BeamSegment s in trace.Segments)
                    if (On(s.From) || On(s.To)) return true;
            return false;
        }
    }
}
