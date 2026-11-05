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
    ///
    /// Laid out as a table of fixed-width cells (HUD.uss <c>scanner-col-*</c>) so the columns line up with the
    /// proportional runtime font. <see cref="Text"/> mirrors the table as plain text for tests and logs.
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

        // A table cell: text, width class (column) and style class.
        readonly struct Cell
        {
            public readonly string Text;
            public readonly string Column;
            public readonly string Style;

            public Cell(string text, string column = null, string style = null)
            {
                Text = text;
                Column = column;
                Style = style;
            }
        }

        // A row of cells plus its plain-text form. No cells = a gap.
        readonly struct Row
        {
            public readonly Cell[] Cells;
            public readonly string Plain;

            public Row(string plain, params Cell[] cells)
            {
                Plain = plain;
                Cells = cells;
            }
        }

        VisualElement m_Panel;
        VisualElement m_Body;
        float m_NextRefresh;
        readonly List<Row> m_Rows = new List<Row>();

        void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            m_Panel = root.Q("scanner");
            m_Body = root.Q("scanner-body");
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
            BuildRows();
            Text = RenderText();
            if (m_Body != null) RenderTable();
        }

        void BuildRows()
        {
            m_Rows.Clear();
            RoomGraph g = graph.Graph;
            RoomShell room = graph.PlayerRoom;
            Line($"SCANNER   {(room != null ? room.RoomId.ToUpperInvariant() : "--")}", "scanner-cell--title");

            if (connect != null && connect.Mode == ConnectMode.SelectSource)
                Line($"CONNECT: aim at a red door, [{Key("RotateExecute")}] select", "scanner-cell--note");
            else if (connect != null && connect.Mode == ConnectMode.SelectTarget)
                Line($"CONNECT {Short(connect.Source)} to ...   [{Key("RotateCycle")}] choose  " +
                     $"[{Key("RotateExecute")}] link  [{Key("Cancel")}] back", "scanner-cell--note");

            if (room != null)
            {
                Gap();
                Line("THIS ROOM", "scanner-cell--section");
                foreach (DoorOpening door in room.Doors)
                {
                    bool marked = door.socketId == connect?.AimedSocket || door.socketId == connect?.Source;
                    SocketRow(g, door.socketId, room, marked, null);
                }
            }

            if (connect != null && connect.Mode == ConnectMode.SelectTarget)
            {
                Gap();
                Line("TARGETS", "scanner-cell--section");
                for (int i = 0; i < connect.Targets.Count; i++)
                {
                    string id = connect.Targets[i];
                    ConnectRejection check = g.CheckConnect(connect.Source, id);
                    string note = check == ConnectRejection.None ? null : $"({ConnectController.RejectionText(check)})";
                    SocketRow(g, id, graph.RoomOf(id), i == connect.TargetIndex, note);
                }
            }
            else
            {
                var elsewhere = g.Sockets.Where(s => s.IsDiscovered && (room == null || s.RoomId != room.RoomId))
                    .OrderBy(s => s.SocketId).ToList();
                if (elsewhere.Count > 0)
                {
                    Gap();
                    Line("DISCOVERED", "scanner-cell--section");
                    foreach (DoorSocketInfo s in elsewhere) SocketRow(g, s.SocketId, graph.RoomOf(s.SocketId), false, null);
                }
            }

            var links = g.Connections.Where(c => g.Socket(c.SourceSocketId).IsDiscovered && g.Socket(c.TargetSocketId).IsDiscovered)
                .Select(c => (a: Short(c.SourceSocketId), b: Short(c.TargetSocketId))).OrderBy(l => l.a).ToList();
            if (links.Count > 0)
            {
                Gap();
                Line("LINKS", "scanner-cell--section");
                foreach (var link in links)
                    m_Rows.Add(new Row($"  {link.a} <-> {link.b}", new Cell("", "scanner-col-marker"),
                        new Cell(link.a, "scanner-col-link-a"), new Cell("<->", "scanner-col-link-arrow"),
                        new Cell(link.b, "scanner-col-link-a")));
            }
        }

        void SocketRow(RoomGraph g, string socketId, RoomShell room, bool marked, string note)
        {
            DoorSocketInfo info = g.Socket(socketId);
            string partner = g.PartnerOf(socketId);
            string link = partner == null ? "SEALED" : g.Socket(partner).IsDiscovered ? $"-> {Short(partner)}" : "-> ?";
            string kind = info.IsReconfigurable ? "RED" : "FIXED";
            string cls = room != null ? ClassLabel(room.GetDoorFrame(socketId)) : "";
            string plain = $"{(marked ? ">" : " ")} {Short(socketId),-5} {kind,-5} {cls,-15} {link}" + (note != null ? $"  {note}" : "");

            // SYS-14/17: an unpowered socket reads OFFLINE; a plate-controlled one names its source.
            string offline = info.IsPowered ? null : "OFFLINE";
            string source = graph.PoweredBy(socketId);
            if (source != null) source = $"PLATE {source}";
            if (offline != null) plain += $"  {offline}";
            if (source != null) plain += $"  ({source})";

            var cells = new List<Cell>
            {
                new Cell(marked ? ">" : "", "scanner-col-marker", "scanner-cell--selected"),
                new Cell(Short(socketId), "scanner-col-id", marked ? "scanner-cell--selected" : null),
                new Cell(kind, "scanner-col-kind", info.IsReconfigurable ? "scanner-cell--red" : null),
                new Cell(cls, "scanner-col-class"),
                new Cell(link, "scanner-col-link"),
            };
            if (note != null) cells.Add(new Cell(note, null, "scanner-cell--note"));
            if (offline != null) cells.Add(new Cell(offline, null, "scanner-cell--note"));
            if (source != null) cells.Add(new Cell($"({source})", null, "scanner-cell--note"));
            m_Rows.Add(new Row(plain, cells.ToArray()));
        }

        /// <summary>A single full-width cell.</summary>
        void Line(string text, string style) => m_Rows.Add(new Row(text, new Cell(text, null, style)));
        void Gap() => m_Rows.Add(new Row(""));

        string RenderText()
        {
            var sb = new StringBuilder();
            foreach (Row row in m_Rows) sb.AppendLine(row.Plain);
            return sb.ToString().TrimEnd();
        }

        void RenderTable()
        {
            m_Body.Clear();
            foreach (Row row in m_Rows)
            {
                var line = new VisualElement { pickingMode = PickingMode.Ignore };
                line.AddToClassList("scanner-row");
                if (row.Cells.Length == 0) line.AddToClassList("scanner-row--gap");
                foreach (Cell cell in row.Cells)
                {
                    var label = new Label(cell.Text) { pickingMode = PickingMode.Ignore };
                    label.AddToClassList("scanner-cell");
                    if (cell.Column != null) label.AddToClassList(cell.Column);
                    if (cell.Style != null) label.AddToClassList(cell.Style);
                    line.Add(label);
                }
                m_Body.Add(line);
            }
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
