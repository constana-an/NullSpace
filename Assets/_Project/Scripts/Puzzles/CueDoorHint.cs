using NullSpace.Core;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch7 batch 1 (slice playtest 2026-12-08, "the north wall gives nothing away"): the faint outline of a concealed door
    /// a cue reveals, drawn on the wall (<c>CueDoorHint_&lt;socket&gt;</c> under the socket, renderers only), and a wire
    /// from the sensor that powers it up to the outline's top. Dark while the door has no power, bright once it has;
    /// the outline hides once the door is revealed (its real frame is there then), the wire stays as the power cue.
    /// Never red (red is the reconfigurable door's). Polls the graph, so every restore (Undo, Reset, load) is covered.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class CueDoorHint : MonoBehaviour
    {
        [SerializeField] string socketId;
        [SerializeField] Renderer[] outline = new Renderer[0];
        [SerializeField] Renderer[] wire = new Renderer[0];

        public static readonly Color Dark = Color.Lerp(NullSpacePalette.Navy, NullSpacePalette.Ivory, 0.25f);
        public static readonly Color Lit = new Color(1f, 0.86f, 0.55f) * 1.6f;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        RoomGraphManager m_Graph;
        MaterialPropertyBlock m_Block;
        bool m_Applied, m_LastPowered, m_LastConcealed;

        public string SocketId => socketId;
        public bool Powered => m_LastPowered;
        public bool OutlineVisible => outline.Length > 0 && outline[0] != null && outline[0].enabled;

        /// <summary>Called by the level generator (edit mode).</summary>
        public void Configure(string id, Renderer[] outlineParts, Renderer[] wireParts)
        {
            socketId = id;
            outline = outlineParts ?? new Renderer[0];
            wire = wireParts ?? new Renderer[0];
        }

        void Update()
        {
            if (m_Graph == null) m_Graph = FindAnyObjectByType<RoomGraphManager>();
            if (m_Graph == null || m_Graph.Graph == null) return;
            bool powered = m_Graph.Graph.Socket(socketId)?.IsPowered == true;
            bool concealed = m_Graph.Graph.IsConcealed(socketId);
            if (m_Applied && powered == m_LastPowered && concealed == m_LastConcealed) return;
            m_Applied = true;
            m_LastPowered = powered;
            m_LastConcealed = concealed;
            m_Block ??= new MaterialPropertyBlock();
            m_Block.SetColor(BaseColorId, powered ? Lit : Dark);
            foreach (Renderer r in outline)
                if (r != null)
                {
                    r.enabled = concealed;
                    r.SetPropertyBlock(m_Block);
                }
            foreach (Renderer r in wire)
                if (r != null) r.SetPropertyBlock(m_Block);
        }
    }
}
