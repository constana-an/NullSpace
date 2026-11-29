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
        public const float FadeSeconds = 0.45f;
        static readonly int LevelId = Shader.PropertyToID("_Level");

        [SerializeField] PressurePlate plate;
        [SerializeField] RoomGraphManager graph;
        [SerializeField] Renderer[] glows = System.Array.Empty<Renderer>();

        MaterialPropertyBlock m_Block;
        float m_Level = -1f;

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
            // the first frame (a loaded checkpoint) shows the state at once
            float next = m_Level < 0f ? target : Mathf.MoveTowards(m_Level, target, Time.deltaTime / FadeSeconds);
            if (Mathf.Approximately(next, m_Level)) return;
            m_Level = next;
            m_Block ??= new MaterialPropertyBlock();
            m_Block.SetFloat(LevelId, Mathf.SmoothStep(0f, 1f, m_Level));
            foreach (Renderer r in glows)
                if (r != null) r.SetPropertyBlock(m_Block);
        }
    }
}
