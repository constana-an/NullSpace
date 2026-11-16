using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// School_v1 doors (chapter 4): the two leaves of a door or hatch follow the door's state. Closed while the socket
    /// is sealed or not traversable; while it is passable they slide sideways into the wall (pocket doors) and are
    /// then not drawn. School rooms stand wall to wall, so a leaf swinging outward would stand in the next room, and
    /// one swinging inward would stand in this one without collision. Presentation only: no collider, and nothing here
    /// changes when the membrane, its collider or any gameplay state change.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class SchoolDoorLeaves : MonoBehaviour
    {
        public string socketId;
        public Transform[] leaves = new Transform[0];
        /// <summary>Local offset of each leaf when fully open (along the wall, away from the opening).</summary>
        public Vector3[] slide = new Vector3[0];
        public float seconds = 0.4f;

        RoomGraphManager m_Graph;
        Vector3[] m_Closed;
        Renderer[][] m_Renderers;
        [SerializeField, HideInInspector] float m_Open;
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
            SetOpen(Mathf.MoveTowards(m_Open, target, seconds <= 0f ? 1f : Time.deltaTime / seconds));
        }

        /// <summary>Poses the leaves (0 closed .. 1 open), eased; also used at generation time.</summary>
        public void SetOpen(float k)
        {
            if (m_Closed == null || m_Closed.Length != leaves.Length)
            {
                // leaves are authored closed; an already-open pose (generation) is undone through the stored openness
                float e0 = m_Open * m_Open * (3f - 2f * m_Open);
                m_Closed = new Vector3[leaves.Length];
                m_Renderers = new Renderer[leaves.Length][];
                for (int i = 0; i < leaves.Length; i++)
                {
                    if (leaves[i] == null) continue;
                    m_Closed[i] = leaves[i].localPosition - (i < slide.Length ? slide[i] * e0 : Vector3.zero);
                    m_Renderers[i] = leaves[i].GetComponentsInChildren<Renderer>(true);
                }
            }
            m_Open = Mathf.Clamp01(k);
            float e = m_Open * m_Open * (3f - 2f * m_Open);
            bool hidden = m_Open >= 1f - 1e-4f;
            for (int i = 0; i < leaves.Length; i++)
            {
                if (leaves[i] == null) continue;
                leaves[i].localPosition = m_Closed[i] + (i < slide.Length ? slide[i] * e : Vector3.zero);
                foreach (Renderer r in m_Renderers[i]) if (r != null) r.enabled = !hidden;
            }
        }
    }
}
