using NullSpace.Puzzles;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 5 look pass (E5): the warm light under the pale panel behind the plate. Follows the plate as the puzzle
    /// sees it (pressed, or latched in <see cref="PowerLatch"/>); reads state only. Presentation only, no collider.
    /// </summary>
    public sealed class BoulleePlateGlow : MonoBehaviour
    {
        public const float FadeSeconds = 0.45f, PulseSeconds = 0.9f, PulseGain = 0.8f;
        static readonly int LevelId = Shader.PropertyToID("_Level");

        [SerializeField] PressurePlate plate;
        [SerializeField] RoomGraphManager graph;
        [SerializeField] Renderer[] glows = System.Array.Empty<Renderer>();

        MaterialPropertyBlock m_Block;
        float m_Level = -1f;
        float m_Pulse = -1f;
        RoomShell m_Room;
        MembraneThroughView m_View;

        /// <summary>0 = dark, 1 = fully lit.</summary>
        public float Level => Mathf.Max(0f, m_Level);

        public void Configure(PressurePlate source, RoomGraphManager manager, Renderer[] renderers)
        {
            plate = source;
            graph = manager;
            glows = renderers;
        }

        public bool IsOn => plate != null
            && (plate.IsActive || (graph != null && graph.Latch != null && graph.Latch.IsLatched(plate.Id)));

        void Update()
        {
            float target = IsOn ? 1f : 0f;
            bool first = m_Level < 0f;
            // the first frame (a loaded checkpoint) shows the state at once
            float next = m_Level < 0f ? target : Mathf.MoveTowards(m_Level, target, Time.deltaTime / FadeSeconds);
            bool moved = !Mathf.Approximately(next, m_Level), pulsing = m_Pulse >= 0f;
            if (!moved && !pulsing) return;
            m_Level = next;
            if (moved && !first && next >= 1f) m_Pulse = 0f;
            else if (pulsing) m_Pulse = target < 1f || m_Pulse + Time.deltaTime > PulseSeconds ? -1f : m_Pulse + Time.deltaTime;
            m_Block ??= new MaterialPropertyBlock();
            m_Block.SetFloat(LevelId, Mathf.SmoothStep(0f, 1f, m_Level) * PulseAt(m_Pulse));
            foreach (Renderer r in glows)
                if (r != null) r.SetPropertyBlock(m_Block);
            // the player watches from E4: that film is a captured cube, so it is taken again at the peak and at rest
            if ((moved && Mathf.Approximately(next, target)) || (pulsing && m_Pulse < 0f)) RefreshFilms();
        }

        /// <summary>The box landing is answered once: brightest when the light arrives, then it settles at 1.</summary>
        public static float PulseAt(float t) =>
            t < 0f ? 1f : 1f + PulseGain * (1f - Mathf.SmoothStep(0f, 1f, t / PulseSeconds));

        void RefreshFilms()
        {
            if (m_Room == null) m_Room = GetComponentInParent<RoomShell>();
            if (m_View == null) m_View = FindAnyObjectByType<MembraneThroughView>();
            if (m_View != null && m_Room != null) m_View.MarkRoomStale(m_Room);
        }
    }
}
