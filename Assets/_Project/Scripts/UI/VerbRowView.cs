using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rooms;
using UnityEngine;
using UnityEngine.UIElements;

namespace NullSpace.UI
{
    /// <summary>
    /// HUD verb row (playtest 2026-12-02): one chip per room verb the level uses ("[Q] ROTATE"), lit where the player
    /// stands when the verb works in this room, dim otherwise. Verbs the level turns off, or that nothing in the level
    /// supports, get no chip; with no chips the row is hidden. Lives in HUD.uxml's <c>verb-row</c>; the rules are
    /// <see cref="VerbAvailability"/>.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class VerbRowView : MonoBehaviour
    {
        public const string LitClass = "verb-chip--lit";

        VisualElement m_Row;
        readonly Dictionary<PlayerVerb, Label> m_Chips = new Dictionary<PlayerVerb, Label>();
        RoomGraphManager m_Graph;
        PlayerInputController m_Input;
        LevelInfo m_Info;
        VerbFacts m_LevelFacts;
        bool m_LevelScanned;
        string m_Signature;

        /// <summary>Plain text of the row for tests: "Rotate:Lit Connect:Dim" ("" when hidden).</summary>
        public string Text { get; private set; } = "";

        void OnEnable()
        {
            m_Row = GetComponent<UIDocument>().rootVisualElement.Q<VisualElement>("verb-row");
            UiText.LanguageChanged += Invalidate;
        }

        void OnDisable() => UiText.LanguageChanged -= Invalidate;

        void Invalidate() => m_Signature = null;

        void Update()
        {
            if (m_Row == null) return;
            if (m_Graph == null) m_Graph = FindAnyObjectByType<RoomGraphManager>();
            if (m_Input == null) m_Input = FindAnyObjectByType<PlayerInputController>();
            if (m_Info == null) m_Info = LevelInfo.Find();
            if (m_Graph == null || m_Graph.Graph == null) { Show(null); return; }
            if (!m_LevelScanned) { m_LevelFacts = ScanLevel(); m_LevelScanned = true; }

            VerbFacts facts = m_LevelFacts;
            RoomShell room = m_Graph.PlayerRoom;
            if (room != null)
            {
                facts.RoomRotatable = room.IsRotatable;
                facts.RoomScalable = room.IsScalable;
                RoomHasKinds(m_Graph.Graph, room.RoomId, out facts.RoomHasRedDoor, out facts.RoomHasFold);
            }
            Show(VerbAvailability.Row(m_Info != null ? m_Info.Abilities : null, facts));
        }

        VerbFacts ScanLevel()
        {
            var f = new VerbFacts();
            foreach (RoomShell shell in FindObjectsByType<RoomShell>(FindObjectsSortMode.None))
            {
                f.LevelHasRotatable |= shell.IsRotatable;
                f.LevelHasScalable |= shell.IsScalable;
            }
            foreach (DoorSocketInfo s in m_Graph.Graph.Sockets)
            {
                if (!s.IsEnabled) continue;
                f.LevelHasRedDoor |= s.Kind == SocketKind.Reconfigurable;
                f.LevelHasFold |= s.Kind == SocketKind.Fold;
            }
            return f;
        }

        static void RoomHasKinds(RoomGraph graph, string roomId, out bool red, out bool fold)
        {
            red = fold = false;
            RoomNode node = graph.Room(roomId);
            if (node == null) return;
            foreach (string id in node.SocketIds)
            {
                DoorSocketInfo s = graph.Socket(id);
                if (s == null || !s.IsEnabled) continue;
                red |= s.Kind == SocketKind.Reconfigurable;
                fold |= s.Kind == SocketKind.Fold;
            }
        }

        static string KeyOf(PlayerVerb verb)
        {
            switch (verb)
            {
                case PlayerVerb.Rotate: return "Rotate";
                case PlayerVerb.Connect: return "Connect";
                case PlayerVerb.Scale: return "Scale";
                default: return "Fold";
            }
        }

        void Show(List<(PlayerVerb verb, VerbChipState state)> row)
        {
            string scheme = m_Input != null ? m_Input.ActiveScheme : "";
            var sig = new System.Text.StringBuilder(scheme);
            if (row != null) foreach (var (v, s) in row) sig.Append('|').Append(v).Append(':').Append(s);
            string signature = sig.ToString();
            if (signature == m_Signature) return;
            m_Signature = signature;

            foreach (Label chip in m_Chips.Values) chip.style.display = DisplayStyle.None;
            var text = new System.Text.StringBuilder();
            if (row != null)
                foreach (var (verb, state) in row)
                {
                    if (!m_Chips.TryGetValue(verb, out Label chip))
                    {
                        chip = new Label { pickingMode = PickingMode.Ignore };
                        chip.AddToClassList("verb-chip");
                        m_Row.Add(chip);
                        m_Chips[verb] = chip;
                    }
                    string key = KeyOf(verb);
                    string label = m_Input != null ? m_Input.BindingLabel(key + "Mode") : "";
                    chip.text = UiText.Get("hud.verb." + key.ToLowerInvariant(), label);
                    chip.EnableInClassList(LitClass, state == VerbChipState.Lit);
                    chip.style.display = DisplayStyle.Flex;
                    if (text.Length > 0) text.Append(' ');
                    text.Append(verb).Append(':').Append(state);
                }
            Text = text.ToString();
            m_Row.style.display = Text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
