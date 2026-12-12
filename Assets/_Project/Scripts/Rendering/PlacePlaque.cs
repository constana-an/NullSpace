using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Review 2026-12-08 (chapter 6): a door's wall plaque names the place the door leads to ("二楼回廊 / UPPER GALLERY")
    /// instead of the door codes ("POND-2 → UP-1", which stay in the scanner). Polls the room graph like
    /// <see cref="DoorNameplate"/>, so a CONNECT, a fold or a reset re-labels the plaque; a sealed door reads "闭 / CLOSED".
    /// In a rotatable room it keeps itself right-side up the same way the nameplate does. Presentation only.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class PlacePlaque : MonoBehaviour
    {
        [SerializeField] string socketId;
        [SerializeField] TextMesh nameLine;
        [SerializeField] TextMesh subLine;
        [SerializeField] string[] roomIds = System.Array.Empty<string>();
        [SerializeField] string[] names = System.Array.Empty<string>();
        [SerializeField] string[] subNames = System.Array.Empty<string>();

        public const string ClosedName = "闭", ClosedSub = "CLOSED";

        RoomGraphManager m_Graph;
        RoomShell m_Room;
        Quaternion m_BaseLocalRotation;
        Camera m_Camera;
        string m_LastRoom = "\0";

        public string SocketId => socketId;
        public string Text => nameLine != null ? nameLine.text : null;
        public string SubText => subLine != null ? subLine.text : null;

        public void Configure(string socket, TextMesh name, TextMesh sub, string[] rooms, string[] placeNames, string[] placeSubs)
        {
            socketId = socket;
            nameLine = name;
            subLine = sub;
            roomIds = rooms;
            names = placeNames;
            subNames = placeSubs;
        }

        /// <summary>Shows the place of <paramref name="roomId"/> (null = sealed). Used at generation and on graph changes.</summary>
        public void Show(string roomId)
        {
            int i = roomId == null ? -1 : System.Array.IndexOf(roomIds, roomId);
            string n = i >= 0 ? names[i] : ClosedName, s = i >= 0 ? subNames[i] : ClosedSub;
            if (nameLine != null && nameLine.text != n) nameLine.text = n;
            if (subLine != null && subLine.text != s) subLine.text = s;
        }

        void Start()
        {
            m_Room = GetComponentInParent<RoomShell>();
            m_Graph = m_Room != null ? m_Room.GraphOwner : null;
            if (m_Graph == null) m_Graph = FindAnyObjectByType<RoomGraphManager>();
            m_BaseLocalRotation = transform.localRotation;
        }

        void Update()
        {
            KeepUpright();
            if (m_Graph == null || m_Graph.Graph == null) return;
            RoomGraph g = m_Graph.Graph;
            string partner = g.PartnerOf(socketId);
            if (partner != null && g.IsConcealed(partner)) partner = null;
            string room = partner != null ? g.Socket(partner)?.RoomId : null;
            if (room == m_LastRoom) return;
            m_LastRoom = room;
            Show(room);
        }

        /// <summary>As <see cref="DoorNameplate"/>: flip 180° about the plaque's normal when its wall turns upside down.</summary>
        void KeepUpright()
        {
            if (m_Room == null || !m_Room.IsRotatable || transform.parent == null) return;
            Quaternion baseWorldRot = transform.parent.rotation * m_BaseLocalRotation;
            Vector3 baseUp = baseWorldRot * Vector3.up;
            Vector3 baseForward = baseWorldRot * Vector3.forward;
            bool flip = baseUp.y < -0.35f;
            if (!flip && Mathf.Abs(baseForward.y) > 0.7f)
            {
                if (m_Camera == null) m_Camera = Camera.main;
                if (m_Camera != null)
                {
                    Vector3 flat = Vector3.ProjectOnPlane(m_Camera.transform.forward, baseForward);
                    if (flat.sqrMagnitude > 1e-4f && Vector3.Dot(flat.normalized, baseUp) < -0.15f) flip = true;
                }
            }
            Quaternion want = flip ? m_BaseLocalRotation * Quaternion.Euler(0f, 0f, 180f) : m_BaseLocalRotation;
            if (transform.localRotation != want) transform.localRotation = want;
        }
    }
}
