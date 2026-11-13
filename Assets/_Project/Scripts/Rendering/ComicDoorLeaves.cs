using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 3 comic doors (Comic_v2, Editor/ComicDoorDecor.cs): the wooden leaves of one Fixed / Reconfigurable door
    /// or hatch follow the door's state. Closed while the socket is sealed (no partner) or not traversable (connected
    /// but unpowered, held closed); swung outward, beyond the wall plane, while it is passable, so open leaves never
    /// stand in the room. Presentation only: no collider, never changes gameplay. The membrane stays the gameplay
    /// surface inside the opening (an open leaf disappears behind the bright film).
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class ComicDoorLeaves : MonoBehaviour
    {
        public string socketId;
        /// <summary>Hinge pivots (children of this object); each turns about its local up axis.</summary>
        public Transform[] hinges = new Transform[0];
        /// <summary>Open angle per hinge, degrees (signed so the leaf swings outward).</summary>
        public float[] openDegrees = new float[0];
        public float seconds = 0.5f;

        RoomGraphManager m_Graph;
        float m_Open;
        bool m_Ready;

        /// <summary>0 = closed, 1 = open.</summary>
        public float Openness => m_Open;

        void Start()
        {
            m_Graph = FindAnyObjectByType<RoomGraphManager>();
            SetOpen(Wanted() ? 1f : 0f);
            m_Ready = true;
        }

        bool Wanted()
        {
            if (m_Graph == null || m_Graph.Graph == null || string.IsNullOrEmpty(socketId)) return false;
            return !m_Graph.Graph.IsSealed(socketId) && m_Graph.IsTraversable(socketId);
        }

        void Update()
        {
            if (!m_Ready) return;
            float target = Wanted() ? 1f : 0f;
            if (Mathf.Approximately(m_Open, target)) return;
            float step = seconds <= 0f ? 1f : Time.deltaTime / seconds;
            SetOpen(Mathf.MoveTowards(m_Open, target, step));
        }

        /// <summary>Poses the leaves (0 closed .. 1 open), eased; also used by the editor capture tool.</summary>
        public void SetOpen(float k)
        {
            m_Open = Mathf.Clamp01(k);
            float e = m_Open * m_Open * (3f - 2f * m_Open);
            for (int i = 0; i < hinges.Length && i < openDegrees.Length; i++)
                if (hinges[i] != null) hinges[i].localRotation = Quaternion.AngleAxis(e * openDegrees[i], Vector3.up);
        }
    }
}
