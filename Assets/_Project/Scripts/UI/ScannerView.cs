using System.Collections.Generic;
using System.Linq;
using System.Text;
using NullSpace.Player;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;
using UnityEngine.UIElements;

namespace NullSpace.UI
{
    /// <summary>
    /// Simple spatial scanner (GDD 7.3 ScannerView, v1.1 B5 partial graph): the current room, its sockets with kind,
    /// live door class (changes with ROTATE) and link state; the discovered sockets elsewhere; and the links whose
    /// both ends are discovered. Toggled by Scan (Tab); always open while CONNECT is active, where it doubles as the
    /// target list. Read-only: never changes spatial state (GDD 7.4).
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class ScannerView : MonoBehaviour
    {
        const string VisibleClass = "scanner--visible";
        const float RefreshInterval = 0.15f;

        [SerializeField] RoomGraphManager graph;
        [SerializeField] ConnectController connect;
        [SerializeField] PlayerInputController input;

        /// <summary>Toggled by the Scan action.</summary>
        public bool Open { get; set; }
        public bool IsVisible => (Open || (connect != null && connect.Mode != ConnectMode.Idle)) && graph != null;
        /// <summary>Plain text of the last render (for tests and logs).</summary>
        public string Text { get; private set; } = "";

        VisualElement m_Panel;
        Label m_Body;
        float m_NextRefresh;

        void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            m_Panel = root.Q("scanner");
            m_Body = root.Q<Label>("scanner-body");
        }

        void Start()
        {
            if (graph == null) graph = FindAnyObjectByType<RoomGraphManager>();
            if (connect == null) connect = FindAnyObjectByType<ConnectController>();
            if (input == null) input = FindAnyObjectByType<PlayerInputController>();
            if (input != null) input.ScanToggled += Toggle;
        }

        void OnDestroy()
        {
            if (input != null) input.ScanToggled -= Toggle;
        }

        void Toggle() => Open = !Open;

        void Update()
        {
            bool visible = IsVisible;
            m_Panel?.EnableInClassList(VisibleClass, visible);
            if (!visible || Time.unscaledTime < m_NextRefresh) return;
            m_NextRefresh = Time.unscaledTime + RefreshInterval;
            Text = Render();
            if (m_Body != null) m_Body.text = Text;
        }

        string Render()
        {
            RoomGraph g = graph.Graph;
            RoomShell room = graph.PlayerRoom;
            var sb = new StringBuilder();
            sb.AppendLine($"SCANNER   {(room != null ? room.RoomId.ToUpperInvariant() : "--")}");

            if (connect != null && connect.Mode == ConnectMode.SelectSource)
                sb.AppendLine($"CONNECT: aim at a red door, [{Key("RotateExecute")}] select");
            else if (connect != null && connect.Mode == ConnectMode.SelectTarget)
                sb.AppendLine($"CONNECT {Short(connect.Source)} to ...   [{Key("RotateCycle")}] choose  [{Key("RotateExecute")}] link  [{Key("Cancel")}] back");

            if (room != null)
            {
                sb.AppendLine();
                sb.AppendLine("THIS ROOM");
                foreach (DoorOpening door in room.Doors)
                {
                    string marker = door.socketId == connect?.AimedSocket || door.socketId == connect?.Source ? ">" : " ";
                    sb.AppendLine($"{marker} {SocketLine(g, door.socketId, room)}");
                }
            }

            if (connect != null && connect.Mode == ConnectMode.SelectTarget)
            {
                sb.AppendLine();
                sb.AppendLine("TARGETS");
                for (int i = 0; i < connect.Targets.Count; i++)
                {
                    string id = connect.Targets[i];
                    ConnectRejection check = g.CheckConnect(connect.Source, id);
                    string note = check == ConnectRejection.None ? "" : $"  ({ConnectController.RejectionText(check)})";
                    sb.AppendLine($"{(i == connect.TargetIndex ? ">" : " ")} {SocketLine(g, id, graph.RoomOf(id))}{note}");
                }
            }
            else
            {
                var elsewhere = g.Sockets.Where(s => s.IsDiscovered && (room == null || s.RoomId != room.RoomId))
                    .OrderBy(s => s.SocketId).ToList();
                if (elsewhere.Count > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine("DISCOVERED");
                    foreach (DoorSocketInfo s in elsewhere) sb.AppendLine($"  {SocketLine(g, s.SocketId, graph.RoomOf(s.SocketId))}");
                }
            }

            var links = g.Connections.Where(c => g.Socket(c.SourceSocketId).IsDiscovered && g.Socket(c.TargetSocketId).IsDiscovered)
                .Select(c => $"  {Short(c.SourceSocketId)} <-> {Short(c.TargetSocketId)}").OrderBy(s => s).ToList();
            if (links.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("LINKS");
                foreach (string link in links) sb.AppendLine(link);
            }
            return sb.ToString().TrimEnd();
        }

        static string SocketLine(RoomGraph g, string socketId, RoomShell room)
        {
            DoorSocketInfo info = g.Socket(socketId);
            string kind = info.IsReconfigurable ? "RED  " : "FIXED";
            string cls = room != null ? ClassLabel(room.GetDoorFrame(socketId)) : "";
            string partner = g.PartnerOf(socketId);
            string link = partner == null ? "SEALED"
                : g.Socket(partner).IsDiscovered ? $"-> {Short(partner)}" : "-> ?";
            return $"{Short(socketId),-5} {kind} {cls,-15} {link}";
        }

        static string ClassLabel(DoorFrame frame)
        {
            switch (frame.Class)
            {
                case DoorClass.LowWall: return "WALL";
                case DoorClass.HighWall: return $"WALL {frame.Threshold:0.0}m UP";
                case DoorClass.FloorHatch: return "FLOOR HATCH";
                default: return "CEILING HATCH";
            }
        }

        static string Short(string socketId) => RoomGraphManager.ShortName(socketId);

        string Key(string action) => input != null ? input.BindingLabel(action) : "?";
    }
}
