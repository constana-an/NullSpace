using System;
using System.Collections.Generic;
using NullSpace.Player;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 P2 §8.0 a moving platform: a kinematic box of its room shell (<c>InteractionPoints/Platform_&lt;id&gt;</c>, a
    /// child of the shell, so ROTATE turns it with the room) that moves along one room axis between authored stops
    /// (<see cref="PlatformMotion"/>: cruise speed, eased start and stop). Driven from outside: <see cref="SetTarget"/>
    /// (<see cref="PlatformSystem"/> for <c>drivenBy</c> plates / sensors, <c>SnowSystem</c> for snow buckets).
    ///
    /// Riders (the player, boxes whose ground collider is this platform) are carried through <see cref="IMovingSurface"/>:
    /// they read <see cref="Travel"/> on their own step. Anti-crush (§8.0.5): before every step it checks the step against
    /// the world and waits (no motion, no push) when a rider would be pressed into anything, or when the player or a box
    /// that is not riding stands in the box's way. It runs before the motor (−100) so riders follow in the same frame.
    /// While its room shell turns or scales it holds still. Log: <c>[Playtest] platform level= id= event=…</c>.
    /// </summary>
    [RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
    [DefaultExecutionOrder(-100)]
    public sealed class MovingPlatform : MonoBehaviour, IMovingSurface
    {
        const float MaxFrameDelta = 0.1f;
        /// <summary>
        /// Anti-crush checks a step at most this long at a time (review 2026-12-01, finding 2): a long frame is checked
        /// along its whole path, so a thin box cannot be stepped over. Under half the thinnest platform (0.1 m) and box.
        /// </summary>
        public const float SweepStep = 0.04f;
        /// <summary>Overlap tolerance of the anti-crush checks (m): resting contacts (≥ 5 mm apart) never count.</summary>
        public const float CrushTolerance = 0.002f;

        static readonly List<MovingPlatform> s_All = new List<MovingPlatform>();
        public static IReadOnlyList<MovingPlatform> All => s_All;

        [SerializeField] string id;
        [SerializeField] string roomId;
        [SerializeField] Vector3 zeroLocal;
        [SerializeField] Vector3 axisLocal = Vector3.up;
        [SerializeField] List<float> stops = new List<float>();
        [SerializeField] int initialStop;
        [SerializeField] float speed = LevelLayout.DefaultPlatformSpeed;
        [SerializeField] string drivenBy;

        PlatformMotion m_Motion;
        Vector3 m_Travel;
        BoxCollider m_Box;
        RoomShell m_Shell;
        PlayerMotor m_Player;
        CapsuleCollider m_PlayerCapsule;
        readonly Collider[] m_Overlaps = new Collider[32];
        readonly List<MovableBody> m_Riders = new List<MovableBody>();

        public string Id => id;
        public string RoomId => roomId;
        /// <summary>Plate / light sensor id that drives it (empty = driven by something else).</summary>
        public string DrivenBy => drivenBy;
        public PlatformMotion Motion { get { EnsureMotion(); return m_Motion; } }
        public int StopCount => stops.Count;
        public int InitialStop => initialStop;
        int m_AuthoredStop = -1;

        /// <summary>
        /// Ch7 stage machinery §5 (act start): the initial stop = <paramref name="stop"/>, or the generated one when null.
        /// Only the initial stop changes: callers then <see cref="Snap"/> (<see cref="PlatformSystem.ResetAll"/>).
        /// </summary>
        public void SetActInitialStop(int? stop)
        {
            if (m_AuthoredStop < 0) m_AuthoredStop = initialStop;
            initialStop = stop.HasValue ? Mathf.Clamp(stop.Value, 0, Mathf.Max(0, stops.Count - 1)) : m_AuthoredStop;
        }
        /// <summary>Not standing on its target stop (moving, or waiting halfway).</summary>
        public bool IsMoving => Motion.IsMoving;
        public bool IsBlocked => Motion.IsBlocked;
        /// <summary>What it waits for (log form: <c>player</c>, <c>box:&lt;id&gt;</c>, <c>rider:player</c>, <c>rider:box:&lt;id&gt;</c>); null = not waiting.</summary>
        public string BlockedBy { get; private set; }
        public int BlockCount { get; private set; }
        /// <summary>The level id for the log (set by <see cref="PlatformSystem"/>).</summary>
        public string LevelId { get; set; }
        public BoxCollider Box => m_Box != null ? m_Box : m_Box = GetComponent<BoxCollider>();

        public Vector3 Travel => m_Travel;
        public Vector3 Velocity => m_Motion == null ? Vector3.zero : WorldAxis * m_Motion.Velocity;
        public Vector3 WorldAxis => transform.parent != null ? transform.parent.TransformDirection(axisLocal).normalized : axisLocal;

        /// <summary>It started toward a new stop.</summary>
        public event Action<MovingPlatform> Started;
        /// <summary>It came to rest on a stop.</summary>
        public event Action<MovingPlatform, int> Arrived;
        /// <summary>It began (true) or stopped (false) waiting for something in its way.</summary>
        public event Action<MovingPlatform, bool> BlockedChanged;

        /// <summary>Generator (edit mode): identity and path. <paramref name="zero"/> is the local position (in the parent) at offset 0.</summary>
        public void Configure(string platformId, string room, Vector3 zero, Vector3 axis, IList<float> stopOffsets, int initial,
            float cruiseSpeed, string driver)
        {
            id = platformId;
            roomId = room;
            zeroLocal = zero;
            axisLocal = axis;
            stops = new List<float>(stopOffsets);
            initialStop = initial;
            speed = cruiseSpeed;
            drivenBy = driver;
            m_Motion = null;
            transform.localPosition = zero + axis * stops[initial];
        }

        void Awake()
        {
            var body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None;
            EnsureMotion();
        }

        void OnEnable()
        {
            if (!s_All.Contains(this)) s_All.Add(this);
            MovingSurfaces.Register(this);
        }

        void OnDisable()
        {
            s_All.Remove(this);
            MovingSurfaces.Unregister(this);
        }

        void EnsureMotion()
        {
            if (m_Motion != null) return;
            m_Motion = new PlatformMotion(stops, Mathf.Clamp(initialStop, 0, Mathf.Max(0, stops.Count - 1)), Mathf.Max(0.01f, speed));
        }

        RoomShell Shell => m_Shell != null ? m_Shell : m_Shell = GetComponentInParent<RoomShell>();

        void Update()
        {
            if (Shell != null && Shell.IsBusy) return; // ROTATE / SCALE in progress: hold still (§8.0.6)
            Step(Mathf.Min(Time.deltaTime, MaxFrameDelta));
        }

        /// <summary>One motion step (public for tests): plan, check against the world, then move (carrying riders) or wait.</summary>
        public void Step(float dt)
        {
            EnsureMotion();
            if (m_Motion.AtTarget)
            {
                ClearBlocked("at its stop");
                return;
            }
            if (!(dt > 0f)) return; // paused (timeScale 0): nothing changes, a wait stays a wait (review finding 3)
            (float delta, float velocity) = m_Motion.Plan(dt);
            if (delta == 0f && velocity == 0f && m_Motion.Offset == m_Motion.StopOffset(m_Motion.Target))
            {
                m_Motion.Commit(0f, 0f);
                OnArrived();
                return;
            }
            Vector3 worldDelta = WorldAxis * delta;
            string by = delta != 0f ? CrushSweep(worldDelta) : null;
            if (by != null)
            {
                m_Motion.Block();
                if (BlockedBy == null)
                {
                    BlockedBy = by;
                    BlockCount++;
                    Log($"event=blocked by={by} offset={m_Motion.Offset:F2} target={m_Motion.Target}");
                    BlockedChanged?.Invoke(this, true);
                }
                return;
            }
            if (BlockedBy != null)
            {
                Log($"event=resume after={BlockedBy}");
                BlockedBy = null;
                BlockedChanged?.Invoke(this, false);
            }
            m_Motion.Commit(delta, velocity);
            ApplyOffset();
            m_Travel += worldDelta;
            Physics.SyncTransforms(); // autoSyncTransforms is off: riders and queries this frame see the new pose
            if (m_Motion.AtTarget) OnArrived();
        }

        void OnArrived()
        {
            Log($"event=arrive stop={m_Motion.Target}");
            Arrived?.Invoke(this, m_Motion.Target);
        }

        /// <summary>Heads for <paramref name="stop"/> (no-op when already heading there).</summary>
        public void SetTarget(int stop)
        {
            EnsureMotion();
            stop = Mathf.Clamp(stop, 0, m_Motion.StopCount - 1);
            if (stop == m_Motion.Target) return;
            m_Motion.SetTarget(stop);
            if (m_Motion.AtTarget)
            {
                // Sent back to the stop it stands on (it never left: blocked on its first step): no wait is left behind.
                m_Motion.Commit(0f, 0f);
                ClearBlocked($"back on stop {stop}");
                return;
            }
            Log($"event=start to={stop} from={m_Motion.Offset:F2}");
            Started?.Invoke(this);
        }

        void ClearBlocked(string why)
        {
            if (BlockedBy == null) return;
            Log($"event=unblocked after={BlockedBy} reason={why}");
            BlockedBy = null;
            BlockedChanged?.Invoke(this, false);
        }

        /// <summary>
        /// Undo (P2 §8.0.7): back at the offset the restore point had, at rest, heading for its target again. Riders come
        /// back from the same point; <see cref="Travel"/> does not change (this is no motion to carry).
        /// </summary>
        public void Restore(float offset, int target)
        {
            EnsureMotion();
            m_Motion.Restore(offset, Mathf.Clamp(target, 0, m_Motion.StopCount - 1));
            if (BlockedBy != null)
            {
                BlockedBy = null;
                BlockedChanged?.Invoke(this, false);
            }
            ApplyOffset();
            Physics.SyncTransforms();
            Log($"event=restore offset={m_Motion.Offset:F2} target={m_Motion.Target}");
            if (!m_Motion.AtTarget) Started?.Invoke(this);
        }

        /// <summary>On <paramref name="stop"/> at once, at rest (Reset, Undo, checkpoint load). Riders are not carried.</summary>
        public void Snap(int stop)
        {
            EnsureMotion();
            m_Motion.Snap(Mathf.Clamp(stop, 0, m_Motion.StopCount - 1));
            if (BlockedBy != null)
            {
                BlockedBy = null;
                BlockedChanged?.Invoke(this, false);
            }
            ApplyOffset();
            Physics.SyncTransforms();
        }

        void ApplyOffset() => transform.localPosition = zeroLocal + axisLocal * m_Motion.Offset;

        // ---------------------------------------------------------------- anti-crush (§8.0.5)

        /// <summary>The first thing the path to <paramref name="d"/> would crush, checked every <see cref="SweepStep"/> (null = clear).</summary>
        public string CrushSweep(Vector3 d)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(d.magnitude / SweepStep));
            for (int k = 1; k <= n; k++)
            {
                string by = CrushCheck(d * ((float)k / n));
                if (by != null) return by;
            }
            return null;
        }

        /// <summary>
        /// What a step by <paramref name="d"/> (world) would crush, or null when it is clear: a rider (player / box) carried
        /// into any collider other than this platform and the other riders, or a non-rider (player capsule / box) inside
        /// the moved platform box. Static geometry in the platform's own path is the level's job (validation).
        /// </summary>
        public string CrushCheck(Vector3 d)
        {
            if (m_Player == null)
            {
                m_Player = FindAnyObjectByType<PlayerMotor>();
                if (m_Player != null) m_PlayerCapsule = m_Player.GetComponent<CapsuleCollider>();
            }
            bool playerRides = m_Player != null && !m_Player.InStasis && ReferenceEquals(m_Player.GroundSurface, this);
            m_Riders.Clear();
            foreach (MovableBody body in MovableBody.All)
                if (body != null && !body.InStasis && ReferenceEquals(body.GroundSurface, this)) m_Riders.Add(body);

            if (playerRides && m_PlayerCapsule != null)
            {
                Transform t = m_Player.transform;
                float half = Mathf.Max(0f, m_PlayerCapsule.height * 0.5f - m_PlayerCapsule.radius);
                Vector3 c = t.position + d;
                int n = Physics.OverlapCapsuleNonAlloc(c + t.up * half, c - t.up * half, m_PlayerCapsule.radius - CrushTolerance,
                    m_Overlaps, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                    if (!IsRiderOrSelf(m_Overlaps[i], playerRides)) return "rider:player";
            }
            foreach (MovableBody body in m_Riders)
            {
                Vector3 halfExtents = Vector3.one * Mathf.Max(0.01f, body.Size * 0.5f - CrushTolerance);
                int n = Physics.OverlapBoxNonAlloc(body.transform.position + d, halfExtents, m_Overlaps, body.transform.rotation,
                    ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                    if (!IsRiderOrSelf(m_Overlaps[i], playerRides)) return "rider:box:" + body.Id;
            }
            {
                Vector3 halfExtents = Vector3.Max(Vector3.one * 0.005f,
                    Vector3.Scale(Box.size, transform.lossyScale) * 0.5f - Vector3.one * CrushTolerance);
                int n = Physics.OverlapBoxNonAlloc(transform.TransformPoint(Box.center) + d, halfExtents, m_Overlaps, transform.rotation,
                    ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    Collider other = m_Overlaps[i];
                    if (IsRiderOrSelf(other, playerRides)) continue;
                    if (m_PlayerCapsule != null && other == m_PlayerCapsule) return "player";
                    MovableBody body = other.GetComponentInParent<MovableBody>();
                    if (body != null) return "box:" + body.Id;
                }
            }
            return null;
        }

        bool IsRiderOrSelf(Collider other, bool playerRides)
        {
            if (other == null || other == Box) return true;
            if (playerRides && other == m_PlayerCapsule) return true;
            foreach (MovableBody rider in m_Riders)
                if (other.transform.IsChildOf(rider.transform)) return true;
            return false;
        }

        void Log(string what) =>
            Debug.Log($"{PlaytestLog.Prefix} platform level={LevelId ?? "-"} id={id} {what}");
    }
}
