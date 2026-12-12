using System.Globalization;
using System.Linq;
using NullSpace.Core;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// SYS-03 playtest log: one <c>[Playtest]</c> line in Player.log per spatial action, for counting what testers
    /// tried. Format: <c>[Playtest] &lt;event&gt; level=&lt;id&gt; key=value …</c> (values without spaces, so the lines
    /// split on whitespace). Events: level_start, rotate (ok / rejected), connect (ok / rejected), traverse
    /// (ok / blocked), object_traverse (Ch2: ok / rejected), reset, level_complete. Locked verbs are logged by PlayerInputController.
    /// Only listens; never changes game state.
    /// </summary>
    public class PlaytestLog : MonoBehaviour
    {
        public const string Prefix = "[Playtest]";

        [SerializeField] PuzzleDirector puzzle;
        [SerializeField] RoomGraphManager graph;
        [SerializeField] RoomRotationController rotation;
        [SerializeField] ConnectController connect;
        FoldController m_Fold;
        LightSensor[] m_Sensors;
        [SerializeField] DoorTraversalController traversal;

        public PuzzleDirector Puzzle { get => puzzle; set => puzzle = value; }

        OpeningTrace m_Opening;
        string m_Level;
        float m_SceneStart;
        float m_ElapsedBeforeReset;

        /// <summary>Last line written (tests).</summary>
        public string LastLine { get; private set; } = "";
        public int LineCount { get; private set; }

        void Start()
        {
            if (puzzle == null) puzzle = FindAnyObjectByType<PuzzleDirector>();
            if (graph == null) graph = FindAnyObjectByType<RoomGraphManager>();
            if (rotation == null) rotation = FindAnyObjectByType<RoomRotationController>();
            if (connect == null) connect = FindAnyObjectByType<ConnectController>();
            m_Fold = FindAnyObjectByType<FoldController>();
            if (m_Fold != null)
            {
                m_Fold.Folded += OnFolded;
                m_Fold.Rejected += OnFoldRejected;
            }
            if (traversal == null) traversal = FindAnyObjectByType<DoorTraversalController>();
            LevelInfo info = LevelInfo.Find();
            m_Level = info != null && !string.IsNullOrEmpty(info.LevelId) ? info.LevelId : gameObject.scene.name;
            m_SceneStart = Time.time;
            m_Opening = OpeningTrace.Create(graph, m_Level);

            m_Scale = RoomScaleController.Find();
            if (m_Scale != null)
            {
                m_Scale.ScaleCompleted += OnScaled;
                m_Scale.Rejected += OnScaleRejected;
            }
            if (rotation != null)
            {
                rotation.RotationCompleted += OnRotated;
                rotation.Rejected += OnRotationRejected;
            }
            if (connect != null)
            {
                connect.Connected += OnConnected;
                connect.Rejected += OnConnectRejected;
            }
            if (traversal != null)
            {
                traversal.Traversed += OnTraversed;
                traversal.Blocked += OnBlocked;
            }
            if (puzzle != null)
            {
                puzzle.PuzzleReset += OnReset;
                puzzle.ZoneReset += OnZoneReset;
                puzzle.Completed += OnCompleted;
                puzzle.Undone += OnUndone;
                puzzle.UndoRejected += OnUndoRejected;
            }
            if (graph != null) graph.Graph.CutsChanged += OnCut;
            ObjectTraversal.Traversed += OnObjectTraversed;
            ObjectTraversal.Rejected += OnObjectRejected;
            m_Sensors = FindObjectsByType<LightSensor>(FindObjectsSortMode.None);
            foreach (LightSensor sensor in m_Sensors) sensor.ActiveChanged += OnBeam;
            Write("level_start", $"comfort={ComfortSettings.Rotation}");
        }

        void OnDestroy()
        {
            if (m_Sensors != null)
                foreach (LightSensor sensor in m_Sensors) if (sensor != null) sensor.ActiveChanged -= OnBeam;
            if (m_Fold != null)
            {
                m_Fold.Folded -= OnFolded;
                m_Fold.Rejected -= OnFoldRejected;
            }
            if (graph != null) graph.Graph.CutsChanged -= OnCut;
            ObjectTraversal.Traversed -= OnObjectTraversed;
            ObjectTraversal.Rejected -= OnObjectRejected;
            if (m_Scale != null)
            {
                m_Scale.ScaleCompleted -= OnScaled;
                m_Scale.Rejected -= OnScaleRejected;
            }
            if (rotation != null)
            {
                rotation.RotationCompleted -= OnRotated;
                rotation.Rejected -= OnRotationRejected;
            }
            if (connect != null)
            {
                connect.Connected -= OnConnected;
                connect.Rejected -= OnConnectRejected;
            }
            if (traversal != null)
            {
                traversal.Traversed -= OnTraversed;
                traversal.Blocked -= OnBlocked;
            }
            if (puzzle != null)
            {
                puzzle.PuzzleReset -= OnReset;
                puzzle.ZoneReset -= OnZoneReset;
                puzzle.Completed -= OnCompleted;
                puzzle.Undone -= OnUndone;
                puzzle.UndoRejected -= OnUndoRejected;
            }
        }

        void Update()
        {
            bool playing = puzzle != null && puzzle.State == PuzzleState.Playing;
            if (playing) m_ElapsedBeforeReset = puzzle.ElapsedSeconds;
            m_Opening?.Tick(playing && (!rotation || rotation.Mode == RotateMode.Idle) &&
                            (!connect || connect.Mode == ConnectMode.Idle));
        }

        static string Dir(int direction) => direction > 0 ? "+90" : "-90";
        static string F(float v) => v.ToString("F2", CultureInfo.InvariantCulture);
        static string Short(string socketId) => string.IsNullOrEmpty(socketId) ? "-"
            : socketId.StartsWith("Socket_", System.StringComparison.Ordinal) ? socketId.Substring("Socket_".Length) : socketId;
        static string Token(string text) => string.IsNullOrEmpty(text) ? "-" : text.Replace(' ', '_');

        void OnRotated(RoomShell room) =>
            Write("rotate", $"room={room.RoomId} dir={Dir(rotation.Direction)} comfort={rotation.ActiveComfort} " +
                            $"turns={room.QuarterTurns} result=ok axis={rotation.SelectedAxis} pose={room.Pose.Index}");

        RoomScaleController m_Scale;

        void OnScaled(RoomShell room, ScaleLevel from, ScaleLevel to) =>
            Write("scale", $"room={room.RoomId} from={from} to={to} comfort={m_Scale.ActiveComfort} result=ok " +
                           $"ride={(m_Scale.Transaction != null && m_Scale.Transaction.PlayerRides ? 1 : 0)}");

        void OnScaleRejected(ScaleRejection rejection)
        {
            RoomShell shell = m_Scale.LastRejectedRoom != null ? m_Scale.LastRejectedRoom : m_Scale.FindPlayerRoom();
            string to = m_Scale.Mode == RoomScaleMode.Preview ? m_Scale.Target.ToString() : "-";
            Write("scale", $"room={(shell != null ? shell.RoomId : "-")} from={(shell != null ? shell.CurrentScale.ToString() : "-")} " +
                           $"to={to} comfort={ComfortSettings.Rotation} result=rejected reason={rejection}" +
                           (m_Scale.LastBlocker is MovableBody box ? $" box={box.Id}" : ""));
        }

        void OnRotationRejected(RotationRejection rejection)
        {
            m_Opening?.Rejected(rejection.ToString());
            RoomShell shell = rotation.Room != null ? rotation.Room : rotation.FindPlayerRoom();
            string room = shell != null ? shell.RoomId : "-";
            string dir = rotation.Mode == RotateMode.Preview ? Dir(rotation.Direction) : "-";
            Write("rotate", $"room={room} dir={dir} comfort={ComfortSettings.Rotation} result=rejected reason={rejection} " +
                $"axis={rotation.SelectedAxis} pose={(shell != null ? shell.Pose.Index : -1)}");
        }

        void OnFolded(FoldResult result)
        {
            string unfolded = result.Unfolded.Count > 0 ? string.Join(",", result.Unfolded.Select(e =>
                e.SourceSocketId + "-" + e.TargetSocketId)) : "-";
            Write("fold", $"a={result.Added.SourceSocketId} b={result.Added.TargetSocketId} result=ok unfolded={unfolded}");
        }

        void OnFoldRejected(FoldRejection reason) => Write("fold",
            $"a={m_Fold.Source ?? m_Fold.AimedPanel ?? "-"} b={m_Fold.Target ?? "-"} result=rejected reason={reason}");

        void OnConnected(ConnectResult result)
        {
            string sealedList = result.NewlySealed.Count > 0 ? string.Join(",", result.NewlySealed.Select(Short)) : "-";
            Write("connect", $"source={Short(result.Added.SourceSocketId)} target={Short(result.Added.TargetSocketId)} " +
                             $"result=ok sealed={sealedList}");
        }

        void OnConnectRejected(string key)
        {
            m_Opening?.Rejected(key);
            bool choosingTarget = connect.Mode == ConnectMode.SelectTarget;
            string source = choosingTarget ? connect.Source : connect.AimedSocket;
            string target = choosingTarget ? connect.Target : null;
            // The payload is a UiText key (S7C); resolve it so the log line keeps human-readable copy.
            Write("connect", $"source={Short(source)} target={Short(target)} result=rejected reason={Token(UiText.Get(key))}");
        }

        void OnTraversed(string source, string target, TraversalResult result)
        {
            string sourceClass = "-";
            if (graph != null && graph.RoomOf(source) != null) sourceClass = graph.FrameOf(source).Class.ToString();
            Write("traverse", $"source={Short(source)} target={Short(target)} entry={sourceClass} " +
                              $"exit={result.ExitCategory} compatible={(result.Compatible ? "true" : "false")} " +
                              $"seamless={(traversal != null && traversal.LastTraversalSeamless ? "true" : "false")} " +
                              $"exitSpeed={F(result.Velocity.magnitude)} result=ok");
        }

        void OnBlocked(string socketId)
        {
            m_Opening?.Rejected("blocked_" + Short(socketId));
            Write("traverse", $"target={Short(socketId)} result=blocked");
        }

        // Ch2 §2: object_traverse id=<box> from=<sock> to=<sock> result=ok | result=rejected reason=blocked|toolarge|type
        void OnObjectTraversed(MovableBody body, string source, string target) =>
            Write("object_traverse", $"id={body.Id} from={Short(source)} to={Short(target)} result=ok");

        void OnObjectRejected(MovableBody body, string source, string target, ObjectTraversalRejection reason)
        {
            string token = reason == ObjectTraversalRejection.ExitBlocked ? "blocked"
                : reason == ObjectTraversalRejection.TooLarge ? "toolarge"
                : reason == ObjectTraversalRejection.Misaligned ? "misaligned" : "type";
            Write("object_traverse", $"id={body.Id} from={Short(source)} to={Short(target)} result=rejected reason={token}");
        }

        void OnReset() =>
            Write("reset", $"n={puzzle.ResetCount} attemptTime={F(m_ElapsedBeforeReset)} total={F(Time.time - m_SceneStart)}");

        void OnZoneReset(string zone) =>
            Write("zone_reset", $"zone={zone} n={puzzle.ZoneResetCount} time={F(puzzle.ElapsedSeconds)} total={F(Time.time - m_SceneStart)}");

        void OnUndone() => Write("undo", $"depth={puzzle.UndoDepth} kind={puzzle.LastUndoKind}");
        void OnUndoRejected() => WriteLine($"{Prefix} undo rejected reason=empty");

        void OnCut(string a, string b) => Write("cut", $"a={a} b={b}");

        void OnBeam(IPowerSource sensor, bool active) => Write("beam", $"sensor={sensor.Id} lit={(active ? 1 : 0)}");

        void OnCompleted(GoalZone goal) =>
            Write("level_complete", $"time={F(puzzle.CompletionSeconds)} total={F(Time.time - m_SceneStart)} " +
                                    $"rotations={puzzle.Rotations} connects={puzzle.Connects} folds={puzzle.Folds} cuts={puzzle.Cuts} " +
                                    $"scales={puzzle.Scales} mirrors={puzzle.MirrorTurns} moves={puzzle.Moves} " +
                                    $"traversals={puzzle.Traversals} resets={puzzle.ResetCount}" +
                                    // Ch5 night §4.6: which ending, and how many night stars (levels with a night only)
                                    (puzzle.Night != null ? $" ending={(puzzle.NightEnding ? "night" : "day")} stars={puzzle.Night.Stars.Count}" : ""));

        void Write(string evt, string fields)
        {
            WriteLine($"{Prefix} {evt} level={m_Level} {fields}");
        }

        /// <summary>
        /// Writes a full <c>[Playtest]</c> line through the scene's log (so <see cref="LastLine"/> sees it), or straight to
        /// the console when the scene has none. For systems that format their own line (Ch5 mirror / pit).
        /// </summary>
        public static void Emit(string line)
        {
            PlaytestLog log = FindAnyObjectByType<PlaytestLog>();
            if (log != null) log.WriteLine(line);
            else Debug.Log(line);
        }

        void WriteLine(string line)
        {
            LastLine = line;
            LineCount++;
            Debug.Log(LastLine);
        }
    }
}
