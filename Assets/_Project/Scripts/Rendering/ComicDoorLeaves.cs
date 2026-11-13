using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 3 comic doors (Comic_v2, Editor/ComicDoorDecor.cs): the wooden leaves of one Fixed / Reconfigurable door
    /// or hatch follow the door's state. Closed while the socket is sealed (no partner) or not traversable (connected
    /// but unpowered, held closed); swung outward, beyond the wall plane, while it is passable, so open leaves never
    /// stand in the room.
    /// Comic_v4 (user 2026-11-13: "show the doors opening"): while the leaves swing (<see cref="seconds"/>, 0.4 s) the
    /// bright membrane is not drawn and a dark vestibule behind the opening is, so the two leaves are seen swinging
    /// open into it; the film appears when they are fully open. Closing mirrors it: the film goes at once, the leaves
    /// swing shut in front of the vestibule. Presentation only: no collider; the membrane's material, its collider and
    /// every gameplay state (traversal, arming) change exactly when RoomGraphManager says, this only delays drawing.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class ComicDoorLeaves : MonoBehaviour
    {
        public string socketId;
        /// <summary>Hinge pivots (children of this object); each turns about its local up axis.</summary>
        public Transform[] hinges = new Transform[0];
        /// <summary>Open angle per hinge, degrees (signed so the leaf swings outward).</summary>
        public float[] openDegrees = new float[0];
        public float seconds = 0.4f;
        /// <summary>The socket's membrane renderer (Geometry/Membrane_&lt;socket&gt;): not drawn while the leaves move.</summary>
        public Renderer membrane;
        /// <summary>Dark passage behind the opening: drawn only while the leaves move.</summary>
        public Renderer vestibule;

        RoomGraphManager m_Graph;
        [SerializeField, HideInInspector] float m_Open;
        bool m_Ready;

        /// <summary>0 = closed, 1 = open.</summary>
        public float Openness => m_Open;

        /// <summary>Is the leaves' swing hiding the membrane right now (for tests and captures)?</summary>
        public bool MembraneHidden => membrane != null && membrane.forceRenderingOff;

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
            bool moving = m_Open > 1e-4f && m_Open < 1f - 1e-4f;
            if (membrane != null) membrane.forceRenderingOff = moving;
            if (vestibule != null) vestibule.forceRenderingOff = !moving;
        }
    }
}
