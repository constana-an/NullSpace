using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 5 door membranes (A7, ArtBible/Ch5_A7_Plan.md P2.2): an open membrane shows the light of the room it leads
    /// to (SHD_Boullee_Membrane <c>_Far</c>): warm white daylight through a door into the shadow hall, cool night through
    /// a door into the dome. The colours per room are written by the style (Editor/BoulleeDoorStyle); the partner is read
    /// from the live RoomGraph a few times a second, so a CONNECT changes the tint too. Presentation only: a property block
    /// on the membrane renderers, no gameplay state.
    /// </summary>
    public sealed class BoulleeMembraneTint : MonoBehaviour
    {
        static readonly int FarId = Shader.PropertyToID("_Far");

        [SerializeField] string[] sockets = new string[0];
        [SerializeField] Renderer[] membranes = new Renderer[0];
        [SerializeField] string[] rooms = new string[0];
        [SerializeField] Color[] roomColours = new Color[0];

        RoomGraphManager m_Graph;
        MaterialPropertyBlock m_Block;
        float m_Next;

        public void Configure(string[] socketIds, Renderer[] renderers, string[] roomIds, Color[] colours)
        {
            sockets = socketIds;
            membranes = renderers;
            rooms = roomIds;
            roomColours = colours;
        }

        void Update()
        {
            if (Time.unscaledTime < m_Next) return;
            m_Next = Time.unscaledTime + 0.25f;
            if (m_Graph == null) m_Graph = FindAnyObjectByType<RoomGraphManager>();
            if (m_Graph == null || m_Graph.Graph == null) return;
            m_Block ??= new MaterialPropertyBlock();
            for (int i = 0; i < sockets.Length && i < membranes.Length; i++)
            {
                Renderer r = membranes[i];
                if (r == null) continue;
                string partner = m_Graph.Graph.PartnerOf(sockets[i]);
                DoorSocketInfo info = partner != null ? m_Graph.Graph.Socket(partner) : null;
                int k = info != null ? System.Array.IndexOf(rooms, info.RoomId) : -1;
                r.GetPropertyBlock(m_Block);
                if (k >= 0) m_Block.SetColor(FarId, roomColours[k]);
                else m_Block.Clear();
                r.SetPropertyBlock(m_Block);
            }
        }
    }
}
