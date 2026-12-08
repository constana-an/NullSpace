using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>Ch6 P2 §8.0.7 the moving-platform look and sound (the art line replaces the greybox one through <see cref="PlatformSystem.Presenter"/>).</summary>
    public interface IPlatformPresenter
    {
        /// <summary>Called once per platform when the system starts.</summary>
        void Attach(MovingPlatform platform);
        /// <summary>It started (true) or came to rest on a stop (false).</summary>
        void SetMoving(string platformId, bool moving);
        /// <summary>It began (true) or stopped (false) waiting for something in its way (anti-crush).</summary>
        void SetBlocked(string platformId, bool blocked);
    }

    /// <summary>
    /// Ch6 P2 §8.0 moving platforms (scene object <c>Platforms</c>, only in levels with <c>platforms</c>): finds every
    /// <see cref="MovingPlatform"/>, drives the ones with <c>drivenBy</c> from their plate / light sensor every frame
    /// (active = last stop, inactive = stop 0; level-triggered, so a Reset or Undo never leaves them out of step), feeds
    /// the <see cref="IPlatformPresenter"/>, and is the four state exits (<see cref="ResetAll"/>, <see cref="ResetZone"/>,
    /// <see cref="CaptureState"/> / <see cref="RestoreState"/>, <see cref="CaptureSaved"/> / <see cref="ApplySaved"/>).
    /// Platforms driven by snow buckets get their targets from <see cref="SnowSystem"/>.
    /// </summary>
    [DefaultExecutionOrder(-110)] // before the platforms (−100): targets are set before they step
    public sealed class PlatformSystem : MonoBehaviour
    {
        public const string ObjectName = "Platforms";

        public RoomGraphManager Graph;

        readonly Dictionary<string, MovingPlatform> m_Platforms = new Dictionary<string, MovingPlatform>(StringComparer.Ordinal);
        readonly Dictionary<MovingPlatform, IPowerSource> m_Drivers = new Dictionary<MovingPlatform, IPowerSource>();
        bool m_Ready;
        static PlatformSystem s_Active;

        public IPlatformPresenter Presenter { get; set; }

        public static PlatformSystem Find() => s_Active != null ? s_Active : FindAnyObjectByType<PlatformSystem>();

        /// <summary>Some platform is off its stop (moving or waiting): no checkpoint save, no stuck check.</summary>
        public static bool AnyMoving
        {
            get
            {
                foreach (MovingPlatform p in MovingPlatform.All)
                    if (p != null && p.IsMoving) return true;
                return false;
            }
        }

        public IEnumerable<string> PlatformIds { get { EnsureReady(); return m_Platforms.Keys; } }
        public MovingPlatform Platform(string id) { EnsureReady(); return m_Platforms.TryGetValue(id ?? "", out MovingPlatform p) ? p : null; }

        void Awake() => s_Active = this;

        void OnDestroy()
        {
            if (s_Active == this) s_Active = null;
        }

        void Start() => EnsureReady();

        void EnsureReady()
        {
            if (m_Ready) return;
            m_Ready = true;
            if (s_Active == null) s_Active = this;
            if (Graph == null) Graph = FindAnyObjectByType<RoomGraphManager>();
            string levelId = Graph != null && Graph.Layout != null ? Graph.Layout.levelId : null;
            var plates = FindObjectsByType<PressurePlate>(FindObjectsSortMode.None);
            var sensors = FindObjectsByType<LightSensor>(FindObjectsSortMode.None);
            var slots = FindObjectsByType<ItemSlot>(FindObjectsSortMode.None); // Ch7 carry §2.6
            if (Presenter == null)
            {
                var presenter = GetComponent<GreyboxPlatformPresenter>();
                if (presenter == null) presenter = gameObject.AddComponent<GreyboxPlatformPresenter>();
                Presenter = presenter;
            }
            foreach (MovingPlatform p in FindObjectsByType<MovingPlatform>(FindObjectsSortMode.None).OrderBy(p => p.Id, StringComparer.Ordinal))
            {
                if (p == null || string.IsNullOrEmpty(p.Id)) continue;
                m_Platforms[p.Id] = p;
                p.LevelId = levelId;
                if (!string.IsNullOrEmpty(p.DrivenBy))
                {
                    IPowerSource source = (IPowerSource)plates.FirstOrDefault(s => s != null && s.Id == p.DrivenBy)
                                          ?? (IPowerSource)sensors.FirstOrDefault(s => s != null && s.Id == p.DrivenBy)
                                          ?? slots.FirstOrDefault(s => s != null && s.Id == p.DrivenBy);
                    if (source != null) m_Drivers[p] = source;
                    else Debug.LogWarning($"[Platforms] '{p.Id}': drivenBy '{p.DrivenBy}' is not in the scene.");
                }
                p.Started += OnStarted;
                p.Arrived += OnArrived;
                p.BlockedChanged += OnBlocked;
                Presenter?.Attach(p);
            }
        }

        void OnStarted(MovingPlatform p) => Presenter?.SetMoving(p.Id, true);
        void OnArrived(MovingPlatform p, int stop) => Presenter?.SetMoving(p.Id, false);
        void OnBlocked(MovingPlatform p, bool blocked) => Presenter?.SetBlocked(p.Id, blocked);

        void Update()
        {
            if (!m_Ready) EnsureReady();
            foreach (KeyValuePair<MovingPlatform, IPowerSource> pair in m_Drivers)
                if (pair.Key != null) pair.Key.SetTarget(pair.Value.IsActive ? pair.Key.StopCount - 1 : 0);
        }

        // ---------------------------------------------------------------- Reset / Undo / checkpoints

        /// <summary>
        /// Ch7 stage machinery §5 (act start): every platform's initial stop = the act's <c>platforms</c> entry, or its
        /// generated <c>initialStop</c> (null act = the level itself). Callers then <see cref="ResetAll"/>.
        /// </summary>
        public void ApplyAct(ActLayout act)
        {
            EnsureReady();
            foreach (MovingPlatform p in m_Platforms.Values)
                if (p != null) p.SetActInitialStop(act?.Platform(p.Id)?.stop);
        }

        /// <summary>Reset Puzzle: every platform on its initial stop, at once.</summary>
        public void ResetAll() => ResetZone(null);

        /// <summary>Ch4 zone reset: only the platforms in rooms matching <paramref name="roomInZone"/>.</summary>
        public void ResetZone(Func<string, bool> roomInZone)
        {
            EnsureReady();
            foreach (MovingPlatform p in m_Platforms.Values)
                if (p != null && (roomInZone == null || roomInZone(p.RoomId))) p.Snap(p.InitialStop);
        }

        /// <summary>Where a platform is and where it heads (an Undo restore point, P2 §8.0.7).</summary>
        public readonly struct Pose
        {
            public readonly float Offset;
            public readonly int Target;
            public Pose(float offset, int target) { Offset = offset; Target = target; }
        }

        /// <summary>
        /// Every platform's offset and target (an Undo restore point). Taken at the same moment as the riders, so a
        /// platform caught halfway comes back halfway with them (review 2026-12-01, finding 1).
        /// </summary>
        public Dictionary<string, Pose> CaptureState()
        {
            EnsureReady();
            return m_Platforms.ToDictionary(p => p.Key, p => new Pose(p.Value.Motion.Offset, p.Value.Motion.Target), StringComparer.Ordinal);
        }

        /// <summary>Undo: each platform back at the point's offset, at rest, heading for its target (missing / null = initial stop).</summary>
        public void RestoreState(Dictionary<string, Pose> state)
        {
            EnsureReady();
            foreach (KeyValuePair<string, MovingPlatform> pair in m_Platforms)
            {
                if (state != null && state.TryGetValue(pair.Key, out Pose pose)) pair.Value.Restore(pose.Offset, pose.Target);
                else pair.Value.Snap(pair.Value.InitialStop);
            }
        }

        /// <summary>Each platform on the given stop at once (checkpoint load, tests; missing / null = its initial stop).</summary>
        public void RestoreState(Dictionary<string, int> state)
        {
            EnsureReady();
            foreach (KeyValuePair<string, MovingPlatform> pair in m_Platforms)
                pair.Value.Snap(state != null && state.TryGetValue(pair.Key, out int stop) ? stop : pair.Value.InitialStop);
        }

        /// <summary>Checkpoint save (never while one moves: <see cref="AnyMoving"/> makes the director Busy): every platform's stop.</summary>
        public List<WorldSnapshot.PlatformData> CaptureSaved()
        {
            EnsureReady();
            return m_Platforms.OrderBy(p => p.Key, StringComparer.Ordinal)
                .Select(p => new WorldSnapshot.PlatformData { id = p.Key, roomId = p.Value.RoomId, stop = p.Value.Motion.Target })
                .ToList();
        }

        /// <summary>Checkpoint load: platforms on their saved stops; platforms not listed (older files) on their initial stop.</summary>
        public void ApplySaved(IEnumerable<WorldSnapshot.PlatformData> saved)
        {
            var byId = new Dictionary<string, int>(StringComparer.Ordinal);
            if (saved != null) foreach (WorldSnapshot.PlatformData d in saved) if (d?.id != null) byId[d.id] = d.stop;
            RestoreState(byId);
        }
    }
}
