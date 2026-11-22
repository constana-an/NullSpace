using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>Polls the graph so every kind of graph restore also refreshes the visible link.</summary>
    [DefaultExecutionOrder(100)]
    public class DoorNameplate : MonoBehaviour
    {
        [SerializeField] string socketId;
        [SerializeField] TextMesh linkText;
        RoomGraphManager m_Graph;
        string m_LastPartner;
        bool m_Refreshed;

        public const string Unlinked = "—";

        public static string LinkText(string partnerDisplayName) => partnerDisplayName == null ? Unlinked : "→ " + partnerDisplayName;

        /// <summary>Generation time: show each socket's initial partner (from the level's connections) before Play.</summary>
        public static void SeedLinks(Transform levelRoot, LevelLayout level)
        {
            var names = DoorLabels.DisplayNames(level);
            RoomGraph initial = RoomGraph.FromLayout(level);
            foreach (DoorNameplate plate in levelRoot.GetComponentsInChildren<DoorNameplate>(true))
            {
                string partner = initial.PartnerOf(plate.socketId);
                if (partner != null && initial.IsConcealed(partner)) partner = null; // Ch5 §2.3
                plate.linkText.text = LinkText(partner != null && names.TryGetValue(partner, out string n) ? n : null);
            }
        }

        public void Configure(string id, TextMesh link)
        {
            socketId = id;
            linkText = link;
        }

        void Start() => m_Graph = FindAnyObjectByType<RoomGraphManager>();

        void Update()
        {
            if (m_Graph == null || m_Graph.Graph == null) return; // keep the JSON-authored text in editor builds
            // PartnerOf includes active FOLD edges as well as CONNECT edges.
            string partner = m_Graph.Graph.PartnerOf(socketId);
            if (partner != null && m_Graph.Graph.IsConcealed(partner)) partner = null; // Ch5 §2.3: don't name a door that is still wall
            if (m_Refreshed && partner == m_LastPartner) return;
            m_Refreshed = true;
            m_LastPartner = partner;
            string text = LinkText(partner == null ? null : RoomGraphManager.ShortName(partner));
            if (linkText.text != text) linkText.text = text;
        }
    }
}
