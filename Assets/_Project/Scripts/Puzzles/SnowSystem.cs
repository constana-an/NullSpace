using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>Ch6 P2 §8.5 the snow look (the art line replaces the greybox one through <see cref="SnowSystem.Presenter"/>).</summary>
    public interface ISnowPresenter
    {
        /// <summary>Snow starts (true) / stops (false) falling out of <paramref name="exitSocketId"/> into its room.</summary>
        void SetFalling(string exitSocketId, bool on);
        /// <summary>
        /// Every frame per bucket: <paramref name="fill"/> 0–1 (1 = the snow reaches the mark), <paramref name="full"/>,
        /// and <paramref name="sink"/> 0–1 = how far the bucket hangs down (follows its platform's position along the rope).
        /// </summary>
        void SetBucket(string bucketId, float fill, bool full, float sink);
        /// <summary>The pull handle emptied the bucket.</summary>
        void Dumped(string bucketId);
    }

    /// <summary>
    /// Ch6 P2 §8 snow counterweights (scene object <c>Snow</c>, only in levels with <c>snowSources</c> / <c>snowBuckets</c>).
    /// The rules are <see cref="SnowRules"/>; this component feeds them the live graph every frame (a snow door's open
    /// link, admitted by <see cref="ConnectionFlow.SnowFalls"/> on the live door categories), fills the buckets while the
    /// puzzle plays and no room turns, drives each bucket's platform (full = top stop, otherwise stop 0; level-triggered),
    /// and runs the pull handles (<see cref="Dump"/>). Reset / zone reset / Undo / checkpoint: <see cref="ResetAll"/>,
    /// <see cref="ResetZone"/>, <see cref="CaptureState"/> / <see cref="RestoreState"/>, <see cref="CaptureSaved"/> /
    /// <see cref="ApplySaved"/>. Log: <c>[Playtest] snow level= event=…</c>.
    /// </summary>
    [DefaultExecutionOrder(-110)] // before the platforms (−100): their targets are set before they step
    public sealed class SnowSystem : MonoBehaviour
    {
        public const string ObjectName = "Snow";

        public RoomGraphManager Graph;
        /// <summary>Particle material for the greybox presenter (generated, <c>MAT_Greybox_Ch6_Snow</c>).</summary>
        public Material SnowMaterial;

        sealed class BucketRuntime
        {
            public SnowBucketLayout Layout;
            public string RoomId;
            public MovingPlatform Platform;
            public SnowLever Lever;
        }

        SnowRules m_Rules;
        readonly Dictionary<string, BucketRuntime> m_Buckets = new Dictionary<string, BucketRuntime>(StringComparer.Ordinal);
        readonly Dictionary<string, string> m_SourceOf = new Dictionary<string, string>(StringComparer.Ordinal); // socket → source id
        readonly HashSet<string> m_Falling = new HashSet<string>(StringComparer.Ordinal);
        PuzzleDirector m_Puzzle;
        string m_LevelId;
        bool m_Ready;
        static SnowSystem s_Active;

        public ISnowPresenter Presenter { get; set; }

        /// <summary>A bucket reached the mark (it sinks, its platform goes up).</summary>
        public event Action<string> BucketFull;
        /// <summary>A bucket was dumped with the pull handle.</summary>
        public event Action<string> BucketDumped;

        public static SnowSystem Find() => s_Active != null ? s_Active : FindAnyObjectByType<SnowSystem>();

        public SnowRules Rules { get { EnsureReady(); return m_Rules; } }
        public IReadOnlyCollection<string> FallingExits => m_Falling;
        public HashSet<string> FallingExitsSet => m_Falling;
        public IEnumerable<string> BucketIds { get { EnsureReady(); return m_Buckets.Keys; } }
        public int DumpCount { get; private set; }
        public float Fill(string bucketId) { EnsureReady(); return m_Rules?.Fill(bucketId) ?? 0f; }
        public bool IsFull(string bucketId) { EnsureReady(); return m_Rules != null && m_Rules.IsFull(bucketId); }
        public MovingPlatform PlatformOf(string bucketId) { EnsureReady(); return m_Buckets.TryGetValue(bucketId ?? "", out BucketRuntime b) ? b.Platform : null; }
        public SnowLever LeverOf(string bucketId) { EnsureReady(); return m_Buckets.TryGetValue(bucketId ?? "", out BucketRuntime b) ? b.Lever : null; }
        public string RoomOf(string bucketId) { EnsureReady(); return m_Buckets.TryGetValue(bucketId ?? "", out BucketRuntime b) ? b.RoomId : null; }
        public SnowBucketLayout LayoutOf(string bucketId) { EnsureReady(); return m_Buckets.TryGetValue(bucketId ?? "", out BucketRuntime b) ? b.Layout : null; }

        void Awake() => s_Active = this;

        void OnDestroy()
        {
            if (s_Active == this) s_Active = null;
        }

        void Start() => EnsureReady();

        void EnsureReady()
        {
            if (m_Ready) return;
            if (Graph == null) Graph = FindAnyObjectByType<RoomGraphManager>();
            if (Graph == null || Graph.Graph == null) return;
            LevelLayout layout = Graph.Layout ?? (Graph.LevelJson != null ? LevelLayout.FromJson(Graph.LevelJson.text) : null);
            if (layout == null) return;
            m_Ready = true;
            if (s_Active == null) s_Active = this;
            m_LevelId = layout.levelId;
            m_Puzzle = FindAnyObjectByType<PuzzleDirector>();

            var sources = new List<string>();
            var buckets = new List<(string, IEnumerable<string>, float)>();
            MovingPlatform[] platforms = FindObjectsByType<MovingPlatform>(FindObjectsSortMode.None);
            SnowLever[] levers = FindObjectsByType<SnowLever>(FindObjectsSortMode.None);
            foreach (RoomLayout room in layout.rooms)
            {
                if (room.snowSources != null)
                    foreach (SnowSourceLayout s in room.snowSources)
                    {
                        sources.Add(s.socket);
                        m_SourceOf[s.socket] = s.id;
                    }
                if (room.snowBuckets == null) continue;
                foreach (SnowBucketLayout b in room.snowBuckets)
                {
                    buckets.Add((b.id, b.from ?? new List<string>(), b.fillSeconds));
                    var runtime = new BucketRuntime
                    {
                        Layout = b, RoomId = room.roomId,
                        Platform = platforms.FirstOrDefault(p => p != null && p.Id == b.platform),
                        Lever = levers.FirstOrDefault(l => l != null && l.Id == b.id),
                    };
                    if (runtime.Platform == null) Debug.LogWarning($"[Snow] bucket '{b.id}': platform '{b.platform}' not in the scene.");
                    m_Buckets[b.id] = runtime;
                }
            }
            m_Rules = new SnowRules(sources, buckets);
            if (Presenter == null)
            {
                var presenter = GetComponent<GreyboxSnowPresenter>();
                if (presenter == null) presenter = gameObject.AddComponent<GreyboxSnowPresenter>();
                presenter.Init(this, Graph, SnowMaterial, sources);
                Presenter = presenter;
            }
            Refresh();
        }

        /// <summary>The partner of a snow door when its link is open right now (linked, enabled, powered both ends).</summary>
        string OpenPartnerOf(string socketId)
        {
            RoomGraph graph = Graph.Graph;
            string partner = graph.PartnerOf(socketId);
            if (partner == null) return null;
            DoorSocketInfo a = graph.Socket(socketId), b = graph.Socket(partner);
            return a != null && b != null && a.IsEnabled && b.IsEnabled && graph.IsTraversable(socketId) ? partner : null;
        }

        /// <summary>§8.2 on the live frames: wall → wall or floor hatch → ceiling hatch.</summary>
        bool Falls(string source, string exit)
        {
            if (Graph.RoomOf(source) == null || Graph.RoomOf(exit) == null) return false;
            return ConnectionFlow.SnowFalls(Graph.FrameOf(source).Category, Graph.FrameOf(exit).Category);
        }

        /// <summary>Re-reads the graph (links, power, room poses): where snow falls now. Fill is kept.</summary>
        public void Refresh()
        {
            EnsureReady();
            if (m_Rules == null) return;
            m_Rules.Refresh(OpenPartnerOf, Falls);
            var now = new HashSet<string>(m_Rules.FallingExits, StringComparer.Ordinal);
            foreach (string exit in m_Falling.Where(e => !now.Contains(e)).OrderBy(e => e, StringComparer.Ordinal).ToList())
            {
                m_Falling.Remove(exit);
                Presenter?.SetFalling(exit, false);
                Log($"event=flow from={SourceSocketOf(exit)} to={exit} on=0");
            }
            foreach (string exit in now.Where(e => !m_Falling.Contains(e)).OrderBy(e => e, StringComparer.Ordinal).ToList())
            {
                m_Falling.Add(exit);
                Presenter?.SetFalling(exit, true);
                Log($"event=flow from={SourceSocketOf(exit)} to={exit} on=1");
            }
        }

        string SourceSocketOf(string exit)
        {
            string partner = Graph.Graph.PartnerOf(exit);
            return partner != null && m_SourceOf.ContainsKey(partner) ? partner : "-";
        }

        /// <summary>Buckets fill only while playing and while no room is turning (as steam, P1 §1.5).</summary>
        bool Paused =>
            (m_Puzzle != null && (m_Puzzle.State != PuzzleState.Playing || m_Puzzle.ResetPending))
            || Graph.Rooms.Any(r => r != null && r.IsBusy);

        void Update()
        {
            if (!m_Ready) { EnsureReady(); if (!m_Ready) return; }
            if (m_Rules == null) return;
            Refresh();
            if (!Paused)
                foreach (string id in m_Rules.Tick(Time.deltaTime))
                {
                    Log($"event=full bucket={id}");
                    BucketFull?.Invoke(id);
                }
            SyncBuckets();
        }

        /// <summary>Platforms follow their buckets (full = top stop); the presenter gets fill and sink.</summary>
        void SyncBuckets()
        {
            foreach (KeyValuePair<string, BucketRuntime> pair in m_Buckets)
            {
                bool full = m_Rules.IsFull(pair.Key);
                MovingPlatform platform = pair.Value.Platform;
                float sink = 0f;
                if (platform != null)
                {
                    platform.SetTarget(full ? platform.StopCount - 1 : 0);
                    PlatformMotion m = platform.Motion;
                    float span = m.StopOffset(m.StopCount - 1) - m.StopOffset(0);
                    sink = span > 0f ? Mathf.Clamp01((m.Offset - m.StopOffset(0)) / span) : 0f;
                }
                Presenter?.SetBucket(pair.Key, m_Rules.Fill(pair.Key), full, sink);
            }
        }

        // ---------------------------------------------------------------- pull handle

        /// <summary>The bucket holds snow (the pull handle is offered).</summary>
        public bool CanDump(string bucketId)
        {
            EnsureReady();
            return m_Rules != null && m_Rules.Fill(bucketId) > 0f && (m_Puzzle == null || m_Puzzle.State == PuzzleState.Playing);
        }

        /// <summary>
        /// The pull handle: pushes an Undo restore point ("dump", not a counted move), empties the bucket; its platform
        /// goes back down (with anyone on it; anti-crush applies). Returns whether anything was dumped.
        /// </summary>
        public bool Dump(string bucketId)
        {
            EnsureReady();
            if (!CanDump(bucketId)) return false;
            float fill = m_Rules.Fill(bucketId);
            if (m_Puzzle != null) m_Puzzle.PushRestorePoint("dump");
            m_Rules.Dump(bucketId);
            DumpCount++;
            Presenter?.Dumped(bucketId);
            Log($"event=dump bucket={bucketId} fill={fill:F2}");
            BucketDumped?.Invoke(bucketId);
            SyncBuckets();
            return true;
        }

        // ---------------------------------------------------------------- Reset / Undo / checkpoints

        /// <summary>Reset Puzzle: every bucket empty (its platform was snapped to stop 0 by <see cref="PlatformSystem"/>).</summary>
        public void ResetAll() => ResetZone(null);

        /// <summary>Ch4 zone reset: only the buckets in rooms matching <paramref name="roomInZone"/>.</summary>
        public void ResetZone(Func<string, bool> roomInZone)
        {
            EnsureReady();
            if (m_Rules == null) return;
            m_Rules.Empty(id => roomInZone == null || (m_Buckets.TryGetValue(id, out BucketRuntime b) && roomInZone(b.RoomId)));
            SyncBuckets();
        }

        /// <summary>Bucket fills, for an Undo restore point.</summary>
        public SnowRules.State CaptureState() { EnsureReady(); return m_Rules?.Snapshot(); }

        /// <summary>Undo: the fills of the restore point (null = all empty).</summary>
        public void RestoreState(SnowRules.State state)
        {
            EnsureReady();
            if (m_Rules == null) return;
            m_Rules.Restore(state);
            SyncBuckets();
        }

        /// <summary>Checkpoint save: buckets holding snow, sorted.</summary>
        public List<WorldSnapshot.SnowBucketData> CaptureSaved()
        {
            EnsureReady();
            var list = new List<WorldSnapshot.SnowBucketData>();
            if (m_Rules == null) return list;
            foreach (KeyValuePair<string, BucketRuntime> pair in m_Buckets.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                float fill = m_Rules.Fill(pair.Key);
                if (fill > 0f) list.Add(new WorldSnapshot.SnowBucketData { id = pair.Key, roomId = pair.Value.RoomId, fill = fill });
            }
            return list;
        }

        /// <summary>Checkpoint load: exactly these fills, the rest empty.</summary>
        public void ApplySaved(IEnumerable<WorldSnapshot.SnowBucketData> saved)
        {
            var fill = new Dictionary<string, float>(StringComparer.Ordinal);
            if (saved != null) foreach (WorldSnapshot.SnowBucketData d in saved) if (d?.id != null) fill[d.id] = d.fill;
            RestoreState(new SnowRules.State(fill));
        }

        void Log(string what) => Debug.Log($"{PlaytestLog.Prefix} snow level={m_LevelId} {what}");
    }
}
