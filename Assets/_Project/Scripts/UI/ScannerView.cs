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

        /// <summary>
        /// Ch4 §3.2: rows shown at most in a level with zones; the last one then reads "… N more". Over the cap the
        /// current room's block and the LINKS / FOLDS block stay whole (they are what CONNECT needs); the
        /// discovered-elsewhere block between them is cut first.
        /// </summary>
        public const int MaxRows = 24;

        /// <summary>Toggled by the Scan action.</summary>
        public bool Open { get; set; }
        PuzzleDirector m_Puzzle;
        /// <summary>Ch4 §5.2: list or floor-plan page (only levels with zones have the plan).</summary>
        public ScannerPage Page { get; set; }
        /// <summary>The level has zones: location line, zone-grouped lists, row cap, floor plan (Ch4 §3.2 / §5.2).</summary>
        public bool Zoned => m_Names != null;
        /// <summary>The floor plan is on screen (map page, scanner visible, no CONNECT / FOLD selection).</summary>
        public bool ShowingMap => Zoned && Page == ScannerPage.Map && IsVisible && !VerbActive;
        /// <summary>Rows of the last render (gaps included).</summary>
        public int RowCount { get; private set; }
        /// <summary>Plain text of the last floor plan (<see cref="FloorPlanModel.Plan.Text"/>); empty when not shown.</summary>
        public string MapText { get; private set; } = "";
        /// <summary>The last floor plan painted (tests).</summary>
        public FloorPlanModel.Plan Plan { get; private set; }
        /// <summary>Chapter 5: the last section painted under the plan (tests); null in every other level.</summary>
        public MonumentPlan.Section Section { get; private set; }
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
        readonly List<Row> m_RenderedRows = new List<Row>();

        // Ch4: zoned levels only.
        LevelNames m_Names;
        LevelLayout m_Layout;
        ZoneProgress m_Progress;
        RoomVisitLog m_Visits;
        CheckpointDirector m_Checkpoints;
        FloorPlanView m_Map;
        MonumentPlanView m_Monument; // chapter 5 only (user 2026-11-29)
        LightBeamSystem m_Beams;
        int m_SelectedStorey = -1;
        int m_LastPlayerStorey = -1;

        bool VerbActive => (connect != null && connect.Mode != ConnectMode.Idle) || (m_Fold != null && m_Fold.Mode != FoldMode.Idle);

        void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            m_Panel = root.Q("scanner");
            m_Body = root.Q("scanner-body");
            m_RenderedRows.Clear();
            VisualElement mapHost = root.Q("scanner-map");
            if (mapHost != null && m_Map == null) m_Map = new FloorPlanView(mapHost);
            UiText.LanguageChanged += OnLanguageChanged;
        }

        void Start()
        {
            if (graph == null) graph = FindAnyObjectByType<RoomGraphManager>();
            if (connect == null) connect = FindAnyObjectByType<ConnectController>();
            m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
            m_Fold = FindAnyObjectByType<FoldController>();
            if (input == null) input = FindAnyObjectByType<PlayerInputController>();
            if (input != null) input.ScanToggled += Toggle;
            if (graph != null && graph.LevelJson != null)
            {
                LevelLayout layout = graph.Layout ?? LevelLayout.FromJson(graph.LevelJson.text);
                if (layout.HasZones)
                {
                    m_Layout = layout;
                    m_Names = new LevelNames(layout);
                    m_Progress = FindAnyObjectByType<ZoneProgress>();
                    m_Visits = FindAnyObjectByType<RoomVisitLog>();
                    m_Checkpoints = FindAnyObjectByType<CheckpointDirector>();
                    m_Beams = FindAnyObjectByType<LightBeamSystem>();
                    if (input != null) input.ScanCycled += OnCycle;
                    VisualElement host = GetComponent<UIDocument>().rootVisualElement?.Q("scanner-map");
                    if (MonumentPlan.IsFor(layout.levelId) && host != null) m_Monument = new MonumentPlanView(host);
                }
            }
        }

        void OnDestroy()
        {
            if (input != null) input.ScanToggled -= Toggle;
            if (input != null) input.ScanCycled -= OnCycle;
            UiText.LanguageChanged -= OnLanguageChanged;
        }

        /// <summary>The 0.15 s throttle would keep stale copy on screen after a language switch: re-render at once.</summary>
        void OnLanguageChanged() => m_NextRefresh = 0f;

        /// <summary>
        /// Scan pressed. Without zones: open / close as always. With zones (Ch4 §5.2, "Tab again for the next page"):
        /// closed → list → floor plan → closed; while a CONNECT / FOLD selection holds the list, it just opens / closes.
        /// </summary>
        public void Toggle()
        {
            if (!Zoned) { Open = !Open; return; }
            if (!Open) { Open = true; Page = ScannerPage.List; }
            else if (Page == ScannerPage.List && !VerbActive) { Page = ScannerPage.Map; m_SelectedStorey = -1; }
            else { Open = false; Page = ScannerPage.List; }
            m_NextRefresh = 0f;
        }

        /// <summary>RotateCycle on the floor plan: +1 = one storey up.</summary>
        public void OnCycle(int step)
        {
            if (!ShowingMap || Plan == null || Plan.Storeys.Count == 0) return;
            int current = m_SelectedStorey >= 0 ? m_SelectedStorey : Plan.Storey;
            m_SelectedStorey = Mathf.Clamp(current + step, 0, Plan.Storeys.Count - 1);
            m_NextRefresh = 0f;
        }

        void Update()
        {
            // Closed when play stops (completion, outro, reset, ending): it never sits over the completion band, and is
            // not left open behind the player's back when they return to the hall (2026-11-29).
            if (Open && m_Puzzle != null && m_Puzzle.State is PuzzleState.Completing or PuzzleState.Complete or PuzzleState.Ending) { Open = false; Page = ScannerPage.List; }
            bool visible = IsVisible;
            m_Panel?.EnableInClassList(VisibleClass, visible);
            bool map = ShowingMap;
            m_Map?.SetVisible(map);
            if (!map) MapText = "";
            if (map) m_Map?.Tick();
            if (!visible || NullSpace.Core.GameClock.UnscaledTime < m_NextRefresh) return;
            m_NextRefresh = NullSpace.Core.GameClock.UnscaledTime + RefreshInterval;
            if (Zoned) BuildZonedRows(map);
            else BuildRows();
            RowCount = m_Rows.Count;
            // Keep the map and data live, but avoid rebuilding the UI hierarchy every 150 ms at rest.
            if (SameTable()) return;
            Text = RenderText();
            if (m_Body != null) RenderTable();
            m_RenderedRows.Clear();
            m_RenderedRows.AddRange(m_Rows);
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
                    if (g.IsConcealed(door.socketId)) continue; // Ch5 §2.3: a concealed doorway is wall, not listed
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
                    foreach (DoorSocketInfo s in elsewhere) SocketRow(g, s.SocketId, graph.RoomOf(s.SocketId), false, SourceNote(s.SocketId));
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

        // ---------------- Ch4 §3.2 / §5.2: levels with zones ----------------

        string CurrentZone(RoomShell room) =>
            room != null ? graph.ZoneOfRoom(room.RoomId) : m_Checkpoints != null ? m_Checkpoints.CurrentZone : null;

        /// <summary>"Zone name · room name" (the scanner's location line and its title).</summary>
        public string LocationText()
        {
            if (!Zoned || graph == null) return "";
            RoomShell room = graph.PlayerRoom;
            string zone = CurrentZone(room);
            return UiText.Get("scanner.location", zone != null ? m_Names.ZoneName(zone) : "--",
                room != null ? m_Names.RoomName(room.RoomId) : "--");
        }

        /// <summary>"Sunlight: reaches …" (spoiler-free: zone names only); null when the level has no light beams.</summary>
        public string SunText()
        {
            if (m_Progress == null || !m_Progress.HasBeams) return null;
            List<string> reached = m_Progress.ReachedZones();
            if (reached.Count == 0) return UiText.Get("scanner.sunNone");
            return UiText.Get("scanner.sun", string.Join(UiText.Get("scanner.separator"), reached.Select(m_Names.ZoneName)));
        }

        void BuildZonedRows(bool map)
        {
            m_Rows.Clear();
            RoomGraph g = graph.Graph;
            RoomShell room = graph.PlayerRoom;
            string zone = CurrentZone(room);
            Line(LocationText(), "scanner-cell--title");
            string sun = SunText();
            if (sun != null) Line(sun, "scanner-cell--note");

            if (map)
            {
                BuildPlan(room);
                if (m_Monument != null)
                {
                    Line(UiText.Get("monument.youAreOn", MonumentLevel(Plan.PlayerStorey)), "scanner-cell--section");
                    if (Plan.Storey != Plan.PlayerStorey)
                        Line(UiText.Get("monument.showing", MonumentLevel(Plan.Storey)), "scanner-cell--note");
                }
                else Line(UiText.Get("scanner.map.storey", Plan.Storey + 1, Plan.BuildingStoreys), "scanner-cell--section");
                Line(UiText.Get("scanner.map.hint", Key("Scan"), Key("RotateCycle")), "scanner-cell--note");
                return;
            }
            Plan = null;

            if (connect != null && connect.Mode == ConnectMode.SelectSource)
                Line(UiText.Get("scanner.aimSource", Key("RotateExecute")), "scanner-cell--note");
            else if (connect != null && connect.Mode == ConnectMode.SelectTarget)
                Line(UiText.Get("scanner.chooseTarget", Short(connect.Source), Key("RotateCycle"),
                    Key("RotateExecute"), Key("Cancel")), "scanner-cell--note");
            if (m_Fold != null && m_Fold.Mode == FoldMode.SelectSource)
                Line(UiText.Get("scanner.foldSource", Key("RotateExecute")), "scanner-cell--note");
            else if (m_Fold != null && m_Fold.Mode == FoldMode.SelectTarget)
                Line(UiText.Get("scanner.foldTarget", Short(m_Fold.Source), Key("RotateCycle"), Key("RotateExecute"), Key("Cancel")), "scanner-cell--note");
            if (!VerbActive) Line(UiText.Get("scanner.mapHintList", Key("Scan")), "scanner-cell--note");

            if (room != null)
            {
                Gap();
                Line(UiText.Get("scanner.thisRoom"), "scanner-cell--section");
                foreach (DoorOpening door in room.Doors)
                {
                    if (g.IsConcealed(door.socketId)) continue; // Ch5 §2.3: a concealed doorway is wall, not listed
                    bool marked = door.socketId == connect?.AimedSocket || door.socketId == connect?.Source
                        || door.socketId == m_Fold?.AimedPanel || door.socketId == m_Fold?.Source;
                    SocketRow(g, door.socketId, room, marked, null);
                }
                foreach (LightSensor sensor in room.GetComponentsInChildren<LightSensor>())
                    Line(UiText.Get(sensor.IsActive ? "scanner.lightOn" : "scanner.lightOff", sensor.Id,
                        string.Join(", ", sensor.Powers.Select(Short))), "scanner-cell--note");
            }

            int middleStart = m_Rows.Count; // CapRows: the discovered-elsewhere block is cut first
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
                // This zone's discovered sockets elsewhere, grouped by room (level order); other zones: one count line.
                // A snowed-in (enabled: false) door is wall this act (Ch6 acts): it is not listed, and not counted.
                var elsewhere = g.Sockets.Where(s => s.IsDiscovered && s.IsEnabled && (room == null || s.RoomId != room.RoomId)).ToList();
                var mine = elsewhere.Where(s => g.ZoneOf(s.SocketId) == zone).ToList();
                var others = m_Names.Zones.Where(z => z != zone)
                    .Select(z => (zone: z, count: elsewhere.Count(s => g.ZoneOf(s.SocketId) == z))).Where(z => z.count > 0).ToList();
                if (mine.Count > 0 || others.Count > 0)
                {
                    Gap();
                    Line(UiText.Get("scanner.discovered"), "scanner-cell--section");
                    foreach (RoomLayout layoutRoom in m_Layout.rooms)
                    {
                        var sockets = mine.Where(s => s.RoomId == layoutRoom.roomId).OrderBy(s => s.SocketId, System.StringComparer.Ordinal).ToList();
                        if (sockets.Count == 0) continue;
                        Line(m_Names.RoomName(layoutRoom.roomId), "scanner-cell--room");
                        foreach (DoorSocketInfo s in sockets) SocketRow(g, s.SocketId, graph.RoomOf(s.SocketId), false, SourceNote(s.SocketId));
                    }
                    foreach (var other in others)
                        Line(UiText.Get("scanner.zoneSummary", m_Names.ZoneName(other.zone), other.count), "scanner-cell--note");
                }
            }

            // choosing a CONNECT / FOLD target: the middle block is the TARGETS list, which stays whole like the current room
            if (connect != null && connect.Mode == ConnectMode.SelectTarget || m_Fold != null && m_Fold.Mode == FoldMode.SelectTarget)
                middleStart = m_Rows.Count;
            int tailStart = m_Rows.Count; // CapRows: LINKS / FOLDS stay whole before the middle gets rows
            bool InZone(string socketId) => g.ZoneOf(socketId) == zone;
            var links = g.Connections.Where(c => g.Socket(c.SourceSocketId).Kind != SocketKind.Fold && g.Socket(c.SourceSocketId).Kind != SocketKind.Cut
                && g.Socket(c.SourceSocketId).IsDiscovered && g.Socket(c.TargetSocketId).IsDiscovered
                && (InZone(c.SourceSocketId) || InZone(c.TargetSocketId)))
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
            var folds = g.ActiveFolds.Where(c => g.Socket(c.SourceSocketId).IsDiscovered && g.Socket(c.TargetSocketId).IsDiscovered
                && (InZone(c.SourceSocketId) || InZone(c.TargetSocketId))).ToList();
            if (folds.Count > 0)
            {
                Gap();
                Line(UiText.Get("scanner.folds"), "scanner-cell--section");
                foreach (DoorConnection edge in folds)
                    Line(UiText.Get("scanner.foldPair", Short(edge.SourceSocketId), Short(edge.TargetSocketId)), "scanner-cell--note");
            }
            CapRows(middleStart, tailStart);
        }

        /// <summary>
        /// At most <see cref="MaxRows"/> rows: the current room's block (before <paramref name="middleStart"/>) is kept,
        /// then the LINKS / FOLDS block (from <paramref name="tailStart"/>), and the discovered-elsewhere block between
        /// them gets the rows left; the last row says how many non-empty rows were cut.
        /// </summary>
        void CapRows(int middleStart, int tailStart)
        {
            if (m_Rows.Count <= MaxRows) return;
            int total = m_Rows.Count;
            int head = Mathf.Min(middleStart, MaxRows - 1);
            int avail = MaxRows - 1 - head; // the last row is the "more" line
            int tail = Mathf.Min(total - tailStart, avail);
            int middle = Mathf.Min(tailStart - middleStart, Mathf.Max(0, avail - tail));
            int hidden = 0;
            for (int i = head; i < total; i++)
            {
                bool kept = i >= middleStart && i < middleStart + middle || i >= tailStart && i < tailStart + tail;
                if (!kept && m_Rows[i].Cells.Length > 0) hidden++;
            }
            var keptRows = new List<Row>(m_Rows.GetRange(0, head));
            if (middle > 0) keptRows.AddRange(m_Rows.GetRange(middleStart, middle));
            if (tail > 0) keptRows.AddRange(m_Rows.GetRange(tailStart, tail));
            m_Rows.Clear();
            m_Rows.AddRange(keptRows);
            Line(UiText.Get("scanner.more", hidden), "scanner-cell--note");
        }

        void BuildPlan(RoomShell current)
        {
            RoomGraph g = graph.Graph;
            var rooms = new List<FloorPlanModel.RoomInput>();
            foreach (RoomLayout r in m_Layout.rooms)
                rooms.Add(FloorPlanModel.Relocate(new FloorPlanModel.RoomInput
                {
                    RoomId = r.roomId, Label = LevelNames.ShortRoomId(r.roomId), ZoneId = m_Names.ZoneOf(r.roomId),
                    MinX = r.position.x - r.size.x * 0.5f, MaxX = r.position.x + r.size.x * 0.5f,
                    MinZ = r.position.z - r.size.z * 0.5f, MaxZ = r.position.z + r.size.z * 0.5f,
                    FloorY = r.position.y, Height = r.size.y
                }, r.planOffset));
            var discoveredRooms = new HashSet<string>(g.Sockets.Where(s => s.IsDiscovered).Select(s => s.RoomId));
            var visited = m_Visits != null ? new HashSet<string>(m_Visits.Visited) : new HashSet<string>();
            if (current != null) visited.Add(current.RoomId);
            var doors = new List<FloorPlanModel.DoorInput>();
            if (current != null)
                foreach (DoorOpening door in current.Doors)
                {
                    string partner = g.PartnerOf(door.socketId);
                    if (partner == null || g.IsConcealed(door.socketId) || g.IsConcealed(partner)) continue;
                    DoorFrame frame = current.GetDoorFrame(door.socketId);
                    RoomShell partnerRoom = graph.RoomOf(partner);
                    Vector3 here = PlanOffsetOf(current.RoomId);
                    doors.Add(new FloorPlanModel.DoorInput
                    {
                        Label = Short(door.socketId), RoomId = current.RoomId, Position = frame.Center + here, Outward = frame.Normal,
                        PartnerLabel = g.Socket(partner).IsDiscovered ? Short(partner) : "?",
                        PartnerRoomId = partnerRoom != null ? partnerRoom.RoomId : null,
                        PartnerPosition = partnerRoom != null
                            ? partnerRoom.GetDoorFrame(partner).Center + PlanOffsetOf(partnerRoom.RoomId) : Vector3.zero,
                        LevelY = frame.LowestPoint.y + here.y
                    });
                }
            PlayerMotor player = graph.Player;
            if (m_Monument != null)
            {
                // Chapter 5 maps rooms onto named levels (not world storeys): door heights do not apply there.
                for (int i = 0; i < doors.Count; i++) { FloorPlanModel.DoorInput d = doors[i]; d.LevelY = null; doors[i] = d; }
                BuildMonument(rooms, visited, discoveredRooms, current, player, doors);
                return;
            }
            // Impossible spaces #8: in a room drawn elsewhere (planOffset) the player is drawn there too.
            Vector3 drawnAt = PlanOffsetOf(current?.RoomId);
            float feet = (player != null ? player.FeetPosition.y : 0f) + drawnAt.y;
            int playerStorey = FloorPlanModel.StoreyAt(FloorPlanModel.Storeys(rooms), feet);
            if (playerStorey != m_LastPlayerStorey) { m_LastPlayerStorey = playerStorey; m_SelectedStorey = -1; }
            Plan = FloorPlanModel.Build(rooms, m_Names.Zones, visited, discoveredRooms, current?.RoomId, feet, m_SelectedStorey, doors);
            if (SchoolSectionPlan.IsFor(m_Layout.levelId))
            {
                var beams = new List<(Vector3, Vector3)>();
                if (m_Beams != null)
                    foreach (BeamTrace trace in m_Beams.Traces)
                        foreach (BeamSegment seg in trace.Segments)
                            if (PlanOffsetOf(seg.RoomId) == Vector3.zero)   // the sixth floor's own suns are not on the section
                                beams.Add((seg.From, seg.To));
                Vector3? playerPos = player != null ? player.FeetPosition + drawnAt : (Vector3?)null;
                SchoolSectionPlan.Section section = SchoolSectionPlan.Build(rooms, m_Names.Zones, visited, discoveredRooms,
                    current?.RoomId, playerPos, beams);
                var marks = PlanDoorMarks(current, rooms);
                DoorMarks = marks;
                MapText = Plan.Text + "\n" + section.Text;
                m_Map?.Show(Plan, section, player != null && Plan.Storey == Plan.PlayerStorey ? FloorPlanModel.ToMap(player.FeetPosition + drawnAt) : (Vector2?)null, marks);
                return;
            }
            MapText = Plan.Text;
            m_Map?.Show(Plan);
        }

        /// <summary>The door marks of the last chapter 4 plan painted (tests; empty when none).</summary>
        public IReadOnlyList<FloorPlanView.DoorMark> DoorMarks { get; private set; } = new List<FloorPlanView.DoorMark>();

        /// <summary>
        /// Door marks of the current room on the storey the plan shows: none when the room is not drawn there (the plan
        /// was switched to another storey), and in a room spanning storeys (the shaft) only the doors at the shown storey.
        /// Before 2026-12-02 every door of the current room was marked on every storey, so switching storeys left the
        /// marks floating where no room was drawn (and showed all five shaft doors on each storey).
        /// </summary>
        List<FloorPlanView.DoorMark> PlanDoorMarks(RoomShell current, List<FloorPlanModel.RoomInput> rooms)
        {
            var marks = new List<FloorPlanView.DoorMark>();
            if (current == null || Plan == null || Plan.Storey < 0) return marks;
            if (!Plan.Rooms.Exists(r => r.RoomId == current.RoomId)) return marks;
            int at = rooms.FindIndex(r => r.RoomId == current.RoomId);
            if (at < 0) return marks;
            RoomGraph g = graph.Graph;
            foreach (DoorOpening door in current.Doors)
            {
                if (g.IsConcealed(door.socketId)) continue;
                DoorFrame frame = current.GetDoorFrame(door.socketId);
                Vector3 drawnAt = PlanOffsetOf(current.RoomId);
                if (FloorPlanModel.DoorStorey(Plan.Storeys, rooms[at], frame.LowestPoint.y + drawnAt.y) != Plan.Storey) continue;
                marks.Add(new FloorPlanView.DoorMark
                {
                    SocketId = door.socketId, At = FloorPlanModel.ToMap(frame.Center + drawnAt), Open = g.IsTraversable(door.socketId)
                });
            }
            return marks;
        }

        /// <summary>Where the plan draws a room relative to where it is (room <c>planOffset</c>; zero for almost all).</summary>
        Vector3 PlanOffsetOf(string roomId)
        {
            if (roomId == null || m_Layout == null) return Vector3.zero;
            RoomLayout room = m_Layout.rooms.Find(r => r.roomId == roomId);
            return room != null ? room.planOffset : Vector3.zero;
        }

        static string MonumentLevel(int level) => UiText.Get("monument.level." + level);

        /// <summary>Chapter 5: three named levels, and the section that places them under / over each other.</summary>
        void BuildMonument(List<FloorPlanModel.RoomInput> rooms, HashSet<string> visited, HashSet<string> discoveredRooms,
            RoomShell current, PlayerMotor player, List<FloorPlanModel.DoorInput> doors)
        {
            RoomGraph g = graph.Graph;
            Vector3 feet = player != null ? player.FeetPosition : Vector3.zero;
            int at = rooms.FindIndex(r => current != null && r.RoomId == current.RoomId);
            int level = at >= 0 ? MonumentPlan.LevelAt(rooms[at], feet.y)
                : m_LastPlayerStorey >= 0 ? m_LastPlayerStorey : MonumentPlan.Main; // between rooms: the last one
            if (level != m_LastPlayerStorey) { m_LastPlayerStorey = level; m_SelectedStorey = -1; }
            Plan = FloorPlanModel.Build(MonumentPlan.OnLevels(rooms), m_Names.Zones, visited, discoveredRooms,
                current?.RoomId, level * MonumentPlan.Step, m_SelectedStorey, doors);

            var links = new List<MonumentPlan.LinkInput>();
            foreach (DoorConnection c in g.Connections)
            {
                string a = c.SourceSocketId, b = c.TargetSocketId;
                if (!g.Socket(a).IsDiscovered || !g.Socket(b).IsDiscovered || g.IsConcealed(a) || g.IsConcealed(b)) continue;
                links.Add(new MonumentPlan.LinkInput
                {
                    RoomA = graph.RoomOf(a)?.RoomId, RoomB = graph.RoomOf(b)?.RoomId,
                    A = graph.FrameOf(a).Center, B = graph.FrameOf(b).Center
                });
            }
            Section = MonumentPlan.BuildSection(rooms, visited, discoveredRooms, current?.RoomId,
                player != null ? feet : (Vector3?)null, links);

            var marks = new List<MonumentPlanView.Door>();
            if (current != null && Plan.Rooms.Exists(r => r.RoomId == current.RoomId)) // not on another level's plan
                foreach (DoorOpening door in current.Doors)
                    if (!g.IsConcealed(door.socketId))
                        marks.Add(new MonumentPlanView.Door
                        {
                            At = FloorPlanModel.ToMap(current.GetDoorFrame(door.socketId).Center),
                            Open = g.IsTraversable(door.socketId)
                        });
            MapText = Plan.Text + "\n" + Section.Text;
            m_Monument.Show(Plan, Section, player != null && Plan.Storey == Plan.PlayerStorey ? FloorPlanModel.ToMap(feet) : (Vector2?)null, marks);
        }

        /// <summary>
        /// Ch6 P2 §7.8: "(shoji)" after a door discovered on a lit shoji; null for Visit / Window, so every older level
        /// lists exactly as before. New discovery sources add their note here.
        /// </summary>
        string SourceNote(string socketId)
        {
            switch (graph != null ? graph.SourceOf(socketId) : null)
            {
                case DiscoverySource.Shoji: return "(" + UiText.Get("scanner.source.shoji") + ")";
                case DiscoverySource.Reflection: return "(" + UiText.Get("scanner.source.reflection") + ")"; // Ch6 P2 §9.5
                default: return null;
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
                : info.Kind == SocketKind.Fold ? "scanner.fold" : info.Kind == SocketKind.Stage ? "scanner.stage"
                : info.IsReconfigurable ? "scanner.red" : "scanner.fixed");
            if (g.IsOpenDoorway(socketId)) // Ch4 X1: a plain opening, never a verb target
            {
                kind = UiText.Get("scanner.opening");
                link = UiText.Get("scanner.openWay");
            }
            string cls = room != null ? ClassLabel(room.GetDoorFrame(socketId)) : "";
            string plain = $"{(marked ? ">" : " ")} {Short(socketId),-5} {kind,-5} {cls,-15} {link}" + (note != null ? $"  {note}" : "");

            // SYS-14/17: an unpowered socket reads OFFLINE; a plate-controlled one names its source.
            string offline = info.IsPowered ? null : UiText.Get("scanner.offline");
            // Playtest 2026-12-07: a door any of several plates can power names them all (403 ← plate 401 or 404).
            IReadOnlyList<string> sources = graph.PowerSources(socketId);
            string SourceName(string id)
            {
                bool sensor = graph.Rooms.Any(r => r.Sensors.Any(s => s.Id == id));
                string prefix = sensor ? "Sensor_" : "Plate_";
                if (m_Layout != null && SchoolSectionPlan.IsFor(m_Layout.levelId) && id.StartsWith(prefix, System.StringComparison.Ordinal))
                    id = id.Substring(prefix.Length);
                return UiText.Get(sensor ? "scanner.sensorSource" : "scanner.plate", id);
            }
            string source = sources.Count == 0 ? null : string.Join(" / ", sources.Select(SourceName));
            if (offline != null) plain += $"  {offline}";
            if (source != null) plain += $"  ({source})";
            // Ch2 §3: the door's own pass rule (BOX ONLY / PLAYER ONLY / MAX 0.5 m).
            string rule = PassLabel(info);
            if (rule != null) plain += $"  {rule}";
            // Ch5 §1.4: doors of scalable rooms (and their partners) show their world size; a size lock says so.
            string size = SizeLabel(g, info, partner, out bool mismatch);
            if (size != null) plain += $"  {size}";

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
            if (size != null) cells.Add(new Cell(size, null, mismatch ? "scanner-cell--blocked" : "scanner-cell--note"));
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

        bool SameTable()
        {
            if (m_RenderedRows.Count != m_Rows.Count) return false;
            for (int i = 0; i < m_Rows.Count; i++)
            {
                Row old = m_RenderedRows[i], next = m_Rows[i];
                if (old.Plain != next.Plain || old.Style != next.Style || old.Cells.Length != next.Cells.Length)
                    return false;
                for (int j = 0; j < old.Cells.Length; j++)
                {
                    Cell a = old.Cells[j], b = next.Cells[j];
                    if (a.Text != b.Text || a.Column != b.Column || a.Style != b.Style) return false;
                }
            }
            return true;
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

        /// <summary>
        /// Ch5 §1.4: "2.2 m" (the opening's world width) for a socket in or linked to a scalable room, "SIZE MISMATCH
        /// 1.1/2.2 m" when its link is size locked (not while the room is still scaling); null for everything else.
        /// </summary>
        public static string SizeLabel(RoomGraph g, DoorSocketInfo info, string partner, out bool mismatch)
        {
            mismatch = false;
            if (g == null || info == null) return null;
            DoorSocketInfo other = partner != null ? g.Socket(partner) : null;
            if (!g.IsScalable(info.RoomId) && (other == null || !g.IsScalable(other.RoomId))) return null;
            float self = g.WorldOpeningSize(info.SocketId).x;
            if (other != null && g.IsSizeLocked(info.SocketId) && !g.IsScaling(info.RoomId) && !g.IsScaling(other.RoomId))
            {
                mismatch = true;
                return UiText.Get("scanner.sizeMismatch", RoomScalePreview.Metres(self), RoomScalePreview.Metres(g.WorldOpeningSize(partner).x));
            }
            return UiText.Get("scanner.size", RoomScalePreview.Metres(self));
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

    /// <summary>Ch4 §5.2 scanner pages.</summary>
    public enum ScannerPage
    {
        List,
        Map
    }
}
