using System.Collections.Generic;
using System.Linq;
using System.Text;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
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
        FoldController m_Fold;
        [SerializeField] PlayerInputController input;

        /// <summary>Toggled by the Scan action.</summary>
        public bool Open { get; set; }
        public bool IsVisible => (Open || (connect != null && connect.Mode != ConnectMode.Idle) || (m_Fold != null && m_Fold.Mode != FoldMode.Idle)) && graph != null;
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
            public readonly string Style;

            public Row(string plain, params Cell[] cells) : this(plain, null, cells) { }

            public Row(string plain, string style, params Cell[] cells)
            {
                Plain = plain;
                Style = style;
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
            UiText.LanguageChanged += OnLanguageChanged;
        }

        void Start()
        {
            if (graph == null) graph = FindAnyObjectByType<RoomGraphManager>();
            if (connect == null) connect = FindAnyObjectByType<ConnectController>();
            m_Fold = FindAnyObjectByType<FoldController>();
            if (input == null) input = FindAnyObjectByType<PlayerInputController>();
            if (input != null) input.ScanToggled += Toggle;
        }

        void OnDestroy()
        {
            if (input != null) input.ScanToggled -= Toggle;
            UiText.LanguageChanged -= OnLanguageChanged;
        }

        /// <summary>The 0.15 s throttle would keep stale copy on screen after a language switch: re-render at once.</summary>
        void OnLanguageChanged() => m_NextRefresh = 0f;

        void Toggle() => Open = !Open;

        void Update()
        {
            bool visible = IsVisible;
            m_Panel?.EnableInClassList(VisibleClass, visible);
            if (!visible || NullSpace.Core.GameClock.UnscaledTime < m_NextRefresh) return;
            m_NextRefresh = NullSpace.Core.GameClock.UnscaledTime + RefreshInterval;
            BuildRows();
            Text = RenderText();
            if (m_Body != null) RenderTable();
        }

        void BuildRows()
        {
            m_Rows.Clear();
            RoomGraph g = graph.Graph;
            RoomShell room = graph.PlayerRoom;
            Line(UiText.Get("scanner.title", room != null ? room.RoomId.ToUpperInvariant() : "--"), "scanner-cell--title");

            if (connect != null && connect.Mode == ConnectMode.SelectSource)
                Line(UiText.Get("scanner.aimSource", Key("RotateExecute")), "scanner-cell--note");
            else if (connect != null && connect.Mode == ConnectMode.SelectTarget)
                Line(UiText.Get("scanner.chooseTarget", Short(connect.Source), Key("RotateCycle"),
                    Key("RotateExecute"), Key("Cancel")), "scanner-cell--note");

            if (m_Fold != null && m_Fold.Mode == FoldMode.SelectSource)
                Line(UiText.Get("scanner.foldSource", Key("RotateExecute")), "scanner-cell--note");
            else if (m_Fold != null && m_Fold.Mode == FoldMode.SelectTarget)
                Line(UiText.Get("scanner.foldTarget", Short(m_Fold.Source), Key("RotateCycle"), Key("RotateExecute"), Key("Cancel")), "scanner-cell--note");

            if (room != null)
            {
                Gap();
                Line(UiText.Get("scanner.thisRoom"), "scanner-cell--section");
                foreach (DoorOpening door in room.Doors)
                {
                    bool marked = door.socketId == connect?.AimedSocket || door.socketId == connect?.Source
                        || door.socketId == m_Fold?.AimedPanel || door.socketId == m_Fold?.Source;
                    SocketRow(g, door.socketId, room, marked, null);
                }
                foreach (LightSensor sensor in room.GetComponentsInChildren<LightSensor>())
                    Line(UiText.Get(sensor.IsActive ? "scanner.lightOn" : "scanner.lightOff", sensor.Id,
                        string.Join(", ", sensor.Powers.Select(Short))), "scanner-cell--note");
            }

            if (connect != null && connect.Mode == ConnectMode.SelectTarget)
            {
                Gap();
                Line(UiText.Get("scanner.targets"), "scanner-cell--section");
                for (int i = 0; i < connect.Targets.Count; i++)
                {
                    string id = connect.Targets[i];
                    ConnectRejection check = g.CheckConnect(connect.Source, id);
                    string note = check == ConnectRejection.None ? null : $"({ConnectController.RejectionText(check)})";
                    SocketRow(g, id, graph.RoomOf(id), i == connect.TargetIndex, note);
                }
            }
            else if (m_Fold != null && m_Fold.Mode == FoldMode.SelectTarget)
            {
                Gap();
                Line(UiText.Get("scanner.targets"), "scanner-cell--section");
                for (int i = 0; i < m_Fold.Targets.Count; i++)
                {
                    string id = m_Fold.Targets[i];
                    FoldRejection check = g.CheckFold(m_Fold.Source, id, m_Fold.IsOccupied);
                    string note = check == FoldRejection.None ? null : "(" + UiText.Get(FoldController.RejectionKey(check)) + ")";
                    SocketRow(g, id, graph.RoomOf(id), i == m_Fold.TargetIndex, note);
                }
            }
            else
            {
                var elsewhere = g.Sockets.Where(s => s.IsDiscovered && (room == null || s.RoomId != room.RoomId))
                    .OrderBy(s => s.SocketId).ToList();
                if (elsewhere.Count > 0)
                {
                    Gap();
                    Line(UiText.Get("scanner.discovered"), "scanner-cell--section");
                    foreach (DoorSocketInfo s in elsewhere) SocketRow(g, s.SocketId, graph.RoomOf(s.SocketId), false, null);
                }
            }

            var links = g.Connections.Where(c => g.Socket(c.SourceSocketId).Kind != SocketKind.Fold && g.Socket(c.SourceSocketId).Kind != SocketKind.Cut
                && g.Socket(c.SourceSocketId).IsDiscovered && g.Socket(c.TargetSocketId).IsDiscovered)
                .Select(c => (a: Short(c.SourceSocketId), b: Short(c.TargetSocketId))).OrderBy(l => l.a).ToList();
            if (links.Count > 0)
            {
                Gap();
                Line(UiText.Get("scanner.links"), "scanner-cell--section");
                foreach (var link in links)
                    m_Rows.Add(new Row($"  {link.a} <-> {link.b}", new Cell("", "scanner-col-marker"),
                        new Cell(link.a, "scanner-col-link-a"), new Cell("<->", "scanner-col-link-arrow"),
                        new Cell(link.b, "scanner-col-link-a")));
            }
            var folds = g.ActiveFolds.Where(c => g.Socket(c.SourceSocketId).IsDiscovered && g.Socket(c.TargetSocketId).IsDiscovered);
            if (folds.Any())
            {
                Gap();
                Line(UiText.Get("scanner.folds"), "scanner-cell--section");
                foreach (DoorConnection edge in folds)
                    Line(UiText.Get("scanner.foldPair", Short(edge.SourceSocketId), Short(edge.TargetSocketId)), "scanner-cell--note");
            }
        }

        void SocketRow(RoomGraph g, string socketId, RoomShell room, bool marked, string note)
        {
            DoorSocketInfo info = g.Socket(socketId);
            string partner = g.PartnerOf(socketId);
            string link = partner == null
                ? UiText.Get("scanner.sealed")
                : g.Socket(partner).IsDiscovered ? UiText.Get("scanner.linked", Short(partner)) : "-> ?";
            if (info.Kind == SocketKind.Fold)
                link = partner == null ? UiText.Get("scanner.flat") : UiText.Get("scanner.foldedTo",
                    g.Socket(partner).IsDiscovered ? Short(partner) : "?");
            if (info.Kind == SocketKind.Cut) link = g.IsCut(socketId)
                ? UiText.Get("scanner.cutOpen") : UiText.Get("scanner.cutSealed");
            string kind = UiText.Get(info.Kind == SocketKind.Cut ? (g.IsCut(socketId) ? "scanner.cutDone" : "scanner.cut")
                : info.Kind == SocketKind.Fold ? "scanner.fold" : info.IsReconfigurable ? "scanner.red" : "scanner.fixed");
            string cls = room != null ? ClassLabel(room.GetDoorFrame(socketId)) : "";
            string plain = $"{(marked ? ">" : " ")} {Short(socketId),-5} {kind,-5} {cls,-15} {link}" + (note != null ? $"  {note}" : "");

            // SYS-14/17: an unpowered socket reads OFFLINE; a plate-controlled one names its source.
            string offline = info.IsPowered ? null : UiText.Get("scanner.offline");
            string source = graph.PoweredBy(socketId);
            if (source != null) source = UiText.Get(graph.Rooms.Any(r => r.Sensors.Any(s => s.Id == source))
                ? "scanner.sensorSource" : "scanner.plate", source);
            if (offline != null) plain += $"  {offline}";
            if (source != null) plain += $"  ({source})";
            // Ch2 §3: the door's own pass rule (BOX ONLY / PLAYER ONLY / MAX 0.5 m).
            string rule = PassLabel(info);
            if (rule != null) plain += $"  {rule}";

            var cells = new List<Cell>
            {
                new Cell(marked ? ">" : "", "scanner-col-marker", "scanner-cell--selected"),
                new Cell(Short(socketId), "scanner-col-id", marked ? "scanner-cell--selected" : null),
                new Cell(kind, "scanner-col-kind", info.IsReconfigurable ? "scanner-cell--red" : null),
                new Cell(cls, "scanner-col-class"),
                new Cell(link, "scanner-col-link"),
            };
            if (note != null) cells.Add(new Cell(note, null, "scanner-cell--blocked"));
            if (offline != null) cells.Add(new Cell(offline, null, "scanner-cell--offline"));
            if (source != null) cells.Add(new Cell($"({source})", null, "scanner-cell--note"));
            if (rule != null) cells.Add(new Cell(rule, null, "scanner-cell--note"));
            m_Rows.Add(new Row(plain, offline != null ? "scanner-row--offline" : null, cells.ToArray()));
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
                if (row.Style != null) line.AddToClassList(row.Style);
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

        /// <summary>Ch2 §3: "BOX ONLY" / "PLAYER ONLY" and "MAX 0.5 m" for this socket's own data; null for a plain door.</summary>
        public static string PassLabel(DoorSocketInfo info)
        {
            if (info == null) return null;
            string type = info.Passes == DoorPasses.ObjectOnly ? UiText.Get("scanner.boxOnly")
                : info.Passes == DoorPasses.PlayerOnly ? UiText.Get("scanner.playerOnly") : null;
            string size = info.MaxObjectSize > 0f ? UiText.Get("scanner.maxSize", info.MaxObjectSize) : null;
            if (type != null && size != null) return $"{type}  {size}";
            return type ?? size;
        }

        static string ClassLabel(DoorFrame frame)
        {
            switch (frame.Class)
            {
                case DoorClass.LowWall: return UiText.Get("scanner.class.wall");
                case DoorClass.HighWall: return UiText.Get("scanner.class.wallUp", frame.Threshold);
                case DoorClass.FloorHatch: return UiText.Get("scanner.class.floorHatch");
                default: return UiText.Get("scanner.class.ceilingHatch");
            }
        }

        static string Short(string socketId) => RoomGraphManager.ShortName(socketId);

        string Key(string action) => input != null ? input.BindingLabel(action) : "?";
    }
}
