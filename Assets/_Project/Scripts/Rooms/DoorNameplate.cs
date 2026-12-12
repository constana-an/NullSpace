using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>Polls the graph so every kind of graph restore also refreshes the visible link.</summary>
    [DefaultExecutionOrder(100)]
    public class DoorNameplate : MonoBehaviour
    {
        [SerializeField] string socketId;
        [SerializeField] TextMesh linkText;
        /// <summary>Impossible_Spaces_v0.1 Q5: no "→ target" line (level <c>hideFixedDoorLinks</c>, fixed doors only).</summary>
        [SerializeField] bool hideLink;
        RoomGraphManager m_Graph;
        RoomShell m_Room;
        Quaternion m_BaseLocalRotation;
        Camera m_Camera;
        string m_LastPartner, m_LastSizeLine;
        bool m_Refreshed;

        public const string Unlinked = "—";

        public static string LinkText(string partnerDisplayName) => partnerDisplayName == null ? Unlinked : "→ " + partnerDisplayName;

        /// <summary>Generation time: show each socket's initial partner (from the level's connections) before Play.</summary>
        public static void SeedLinks(Transform levelRoot, LevelLayout level)
        {
            var names = DoorLabels.DisplayNames(level);
            RoomGraph initial = RoomGraph.FromLayout(level);
            var hidden = HiddenLinkSockets(level);
            foreach (DoorNameplate plate in levelRoot.GetComponentsInChildren<DoorNameplate>(true))
            {
                plate.hideLink = hidden.Contains(plate.socketId);
                if (plate.hideLink) { plate.linkText.text = ""; continue; }
                string partner = initial.PartnerOf(plate.socketId);
                if (partner != null && initial.IsConcealed(partner)) partner = null; // Ch5 §2.3
                plate.linkText.text = LinkText(partner != null && names.TryGetValue(partner, out string n) ? n : null);
            }
        }

        public bool HideLink => hideLink;

        /// <summary>Sockets whose nameplate shows no link line: the fixed doors of a level with <c>hideFixedDoorLinks</c>.</summary>
        public static System.Collections.Generic.HashSet<string> HiddenLinkSockets(LevelLayout level)
        {
            var set = new System.Collections.Generic.HashSet<string>();
            if (level == null || !level.hideFixedDoorLinks) return set;
            foreach (RoomLayout room in level.rooms)
                if (room.doors != null)
                    foreach (DoorLayout door in room.doors)
                        if (door.IsFixed) set.Add(door.socketId);
            foreach (RoomLayout room in level.rooms)
                if (room.standingDoors != null)
                    foreach (StandingDoorLayout sd in room.standingDoors)
                        foreach (StandingDoorFaceLayout face in new[] { sd.front, sd.back })
                            if (face != null && !string.IsNullOrEmpty(face.socketId)
                                && (string.IsNullOrEmpty(face.kind) || string.Equals(face.kind, DoorKinds.Fixed, System.StringComparison.OrdinalIgnoreCase)))
                                set.Add(face.socketId);
            return set;
        }

        /// <summary>"1.1 \u2260 2.2 m" when the link is size locked (not mid-scale); null otherwise.</summary>
        public static string SizeLockLine(RoomGraph graph, string socketId, string partner)
        {
            if (graph == null || partner == null || !graph.IsSizeLocked(socketId)) return null;
            if (graph.IsScaling(graph.Socket(socketId).RoomId) || graph.IsScaling(graph.Socket(partner).RoomId)) return null;
            return $"{Metres(graph.WorldOpeningSize(socketId).x)} \u2260 {Metres(graph.WorldOpeningSize(partner).x)} m";
        }

        static string Metres(float value) => value.ToString(Mathf.Abs(value - Mathf.Round(value)) < 0.01f ? "0" : "0.0#",
            System.Globalization.CultureInfo.InvariantCulture);

        public void Configure(string id, TextMesh link)
        {
            socketId = id;
            linkText = link;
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
            KeepUprightWhenRotated();
            if (m_Graph == null || m_Graph.Graph == null) return; // keep the JSON-authored text in editor builds
            // PartnerOf includes active FOLD edges as well as CONNECT edges.
            string partner = m_Graph.Graph.PartnerOf(socketId);
            if (partner != null && m_Graph.Graph.IsConcealed(partner)) partner = null; // Ch5 §2.3: don't name a door that is still wall
            // Ch5 §1.4 greybox size-lock marker: a second line "1.1 ≠ 2.2 m" while the link is closed by size.
            string sizeLine = SizeLockLine(m_Graph.Graph, socketId, partner);
            if (m_Refreshed && partner == m_LastPartner && sizeLine == m_LastSizeLine) return;
            m_Refreshed = true;
            m_LastPartner = partner;
            m_LastSizeLine = sizeLine;
            string text = hideLink ? "" : LinkText(partner == null ? null : RoomGraphManager.ShortName(partner));
            if (sizeLine != null) text += (text.Length > 0 ? "\n" : "") + sizeLine;
            if (linkText.text != text) linkText.text = text;
        }

        /// <summary>Ch5 P3: keep rotated plaques/nameplates (e.g. W3-2) right-side up when a wall turns upside down or
        /// becomes the floor/ceiling, rotating 180° around local Z so the plaque stone stays aligned with its bed.</summary>
        void KeepUprightWhenRotated()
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
                    if (flat.sqrMagnitude > 1e-4f && Vector3.Dot(flat.normalized, baseUp) < -0.15f)
                        flip = true;
                }
            }
            Quaternion want = flip ? m_BaseLocalRotation * Quaternion.Euler(0f, 0f, 180f) : m_BaseLocalRotation;
            if (transform.localRotation != want) transform.localRotation = want;
        }
    }
}
