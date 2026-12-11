using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Player;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>Ch6 P2 §9.7 the water look (the art line replaces the greybox one through <see cref="WaterSystem.Presenter"/>).</summary>
    public interface IWaterPresenter
    {
        /// <summary>Every frame per pool: depth and full depth (m), whether the surface moves, and whether it is a mirror
        /// (<paramref name="calm"/>; neither = still, but the ripples are dying down or the pool is empty).</summary>
        void SetPool(string poolId, float level, float fullLevel, bool rippling, bool calm);
        /// <summary>Every frame per inlet: water pours out of its spout, down to the surface at depth <paramref name="level"/>.</summary>
        void SetInlet(string inletId, bool open, float level);
        /// <summary>Every frame per valve: 0 = the water is in its first pool, 1 = in its second.</summary>
        void SetValve(string valveId, float progress);
    }

    /// <summary>
    /// Ch6 P2 §9 water levels and reflections (scene object <c>Water</c>, only in levels with pools). The rules are
    /// <see cref="WaterRules"/>; this component moves the solid part of deep water (<see cref="PoolWater"/>), drives the
    /// floats (<see cref="MovingPlatform.SetTarget"/>), marks drowned hatches (<see cref="RoomGraphManager.SetSubmerged"/>),
    /// sets the player and boxes that land on water back on dry ground, and discovers doors seen in calm water.
    /// Reset / zone reset / Undo / checkpoint: <see cref="ResetAll"/>, <see cref="ResetZone"/>, <see cref="CaptureState"/> /
    /// <see cref="RestoreState"/>, <see cref="CaptureSavedValves"/> / <see cref="CaptureSavedInlets"/> / <see cref="ApplySaved"/>.
    /// Log: <c>[Playtest] water level= event=…</c>.
    /// </summary>
    [DefaultExecutionOrder(-110)] // before the platforms (−100) and the motor: levels and targets are set before they step
    public sealed class WaterSystem : MonoBehaviour
    {
        public const string ObjectName = "Water";
        /// <summary><see cref="PlayerInputController.Hold"/> reason while the player is set back on dry ground.</summary>
        public const string HoldReason = "deep_water";
        /// <summary>How long the slide back to dry ground takes (s).</summary>
        public const float ReturnSeconds = 0.4f;
        const float MaxFrameDelta = 0.1f;
        const float OverlapTolerance = 0.002f;
        /// <summary>Feet this close above the solid top count as having touched it (one jump step is under 0.09 m).</summary>
        const float TouchHeight = 0.1f;

        public RoomGraphManager Graph;
        [SerializeField] Material gardenIceLook;

        public Material GardenIceLook { get => gardenIceLook; set => gardenIceLook = value; }

        /// <summary>A UI string key to show (HUD toast).</summary>
        public static event Action<string> Notice;
        /// <summary>A door was discovered by its reflection.</summary>
        public static event Action<string> DoorSpotted;
        /// <summary>Review v2 §2-3: a longer explanatory line (UiText key) after a transfer that is easy to get wrong.</summary>
        public static event Action<string> Hint;
        /// <summary>UiText key of <see cref="Hint"/>: the water went into a pool whose inlet is open (it keeps rippling, no
        /// reflection) and the other pool's float sank with it (the gallery it lifted the player to is out of reach).</summary>
        public const string FedPoolHintKey = "toast.waterFedFloatSank";
        /// <summary><see cref="FedPoolHintKey"/> raised so far (tests).</summary>
        public int FedPoolHintCount { get; private set; }

        /// <summary>Water moves, or the player is being set back: not a settled state.</summary>
        public static bool AnyBusy =>
            s_Active != null && ((s_Active.m_Rules != null && s_Active.m_Rules.AnyMoving) || s_Active.IsReturning);

        static WaterSystem s_Active;

        sealed class PoolRuntime
        {
            public PoolLayout Layout;
            public string RoomId;
            public RoomShell Shell;
            public PoolWater Solid;
            public List<string> Hatches;
            public readonly List<MovingPlatform> Floats = new List<MovingPlatform>();
        }

        /// <summary>A dry place to go back to: a world point, or one that rides a moving surface.</summary>
        struct Footing
        {
            public bool Valid;
            public Vector3 Point;
            public IMovingSurface Surface;
            public Vector3 Mark;
            public Vector3 Now => Surface != null ? Point + (Surface.Travel - Mark) : Point;
        }

        WaterRules m_Rules;
        readonly Dictionary<string, PoolRuntime> m_Pools = new Dictionary<string, PoolRuntime>(StringComparer.Ordinal);
        readonly Dictionary<string, string> m_ValveRoom = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly Dictionary<string, List<string>> m_ValvePools = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        readonly Dictionary<string, string> m_InletRoom = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly Dictionary<string, string> m_InletPool = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly Dictionary<string, string> m_Waiting = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly Dictionary<MovableBody, MovableBody.Snapshot> m_DryBoxes = new Dictionary<MovableBody, MovableBody.Snapshot>();
        readonly Collider[] m_Overlaps = new Collider[32];
        PuzzleDirector m_Puzzle;
        PlayerMotor m_Player;
        CapsuleCollider m_Capsule;
        PlayerInputController m_Input;
        PlayerCamera m_Camera;
        SocketGazeDiscovery m_Gaze;
        string m_LevelId;
        bool m_Ready, m_Touched;
        Footing m_Dry;
        Vector3 m_SpawnFeet, m_ReturnFrom;
        float m_ReturnTime = -1f, m_GazeTime;

        public IWaterPresenter Presenter { get; set; }

        /// <summary>A transfer finished (valve id).</summary>
        public event Action<string> Arrived;

        public static WaterSystem Find() => s_Active != null ? s_Active : FindAnyObjectByType<WaterSystem>();

        public WaterRules Rules { get { EnsureReady(); return m_Rules; } }
        public IEnumerable<string> PoolIds { get { EnsureReady(); return m_Pools.Keys; } }
        public PoolWater SolidOf(string poolId) => m_Pools.TryGetValue(poolId ?? "", out PoolRuntime p) ? p.Solid : null;
        /// <summary>The player is sliding back to dry ground.</summary>
        public bool IsReturning => m_ReturnTime >= 0f;
        /// <summary>Times the player / a box was set back.</summary>
        public int ReturnCount { get; private set; }
        public int BoxReturnCount { get; private set; }
        /// <summary>The undiscovered door whose reflection is under the crosshair, or null.</summary>
        public string Reflected { get; private set; }

        void Awake() => s_Active = this;
        void Start() => EnsureReady();

        void OnDisable()
        {
            CancelReturn();
            if (m_Player != null)
            {
                m_Player.Landed -= OnLanded;
                m_Player.Jumped -= OnJumped;
            }
        }

        void OnEnable() => Subscribe();

        void OnDestroy()
        {
            if (s_Active == this) s_Active = null;
        }

        void Subscribe()
        {
            if (m_Player == null) return;
            m_Player.Landed -= OnLanded;
            m_Player.Jumped -= OnJumped;
            m_Player.Landed += OnLanded;
            m_Player.Jumped += OnJumped;
        }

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
            m_SpawnFeet = layout.playerSpawn.position;
            m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
            m_Player = FindAnyObjectByType<PlayerMotor>();
            m_Capsule = m_Player != null ? m_Player.GetComponent<CapsuleCollider>() : null;
            m_Input = FindAnyObjectByType<PlayerInputController>();
            m_Camera = FindAnyObjectByType<PlayerCamera>();
            m_Gaze = FindAnyObjectByType<SocketGazeDiscovery>();

            var pools = new List<PoolLayout>();
            var valves = new List<PoolValveLayout>();
            var inlets = new List<PoolInletLayout>();
            PoolWater[] solids = FindObjectsByType<PoolWater>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            MovingPlatform[] platforms = FindObjectsByType<MovingPlatform>(FindObjectsSortMode.None);
            foreach (RoomLayout room in layout.rooms)
            {
                RoomShell shell = Graph.Rooms.FirstOrDefault(r => r != null && r.RoomId == room.roomId);
                foreach (PoolLayout p in room.pools)
                {
                    pools.Add(p);
                    var runtime = new PoolRuntime
                    {
                        Layout = p, RoomId = room.roomId, Shell = shell,
                        Solid = solids.FirstOrDefault(s => s != null && s.PoolId == p.id),
                        Hatches = LevelLayout.PoolHatches(room, p),
                    };
                    if (runtime.Solid == null) Debug.LogWarning($"[Water] pool '{p.id}': no solid water in the scene.");
                    foreach (string id in p.floats)
                    {
                        MovingPlatform platform = platforms.FirstOrDefault(x => x != null && x.Id == id);
                        if (platform != null)
                        {
                            runtime.Floats.Add(platform);
                            // Playtest 2026-12-07: show that the valve step worked (the float glows once it is up).
                            if (platform.GetComponent<FloatArrivalCue>() == null) platform.gameObject.AddComponent<FloatArrivalCue>();
                        }
                        else Debug.LogWarning($"[Water] pool '{p.id}': float '{id}' not in the scene.");
                    }
                    m_Pools[p.id] = runtime;
                }
                foreach (PoolValveLayout v in room.poolValves)
                {
                    valves.Add(v);
                    m_ValveRoom[v.id] = room.roomId;
                    m_ValvePools[v.id] = v.pools;
                }
                foreach (PoolInletLayout n in room.poolInlets)
                {
                    inlets.Add(n);
                    m_InletRoom[n.id] = room.roomId;
                    m_InletPool[n.id] = n.pool;
                }
            }
            m_Rules = new WaterRules(pools, valves, inlets);
            if (Presenter == null)
            {
                var presenter = GetComponent<GreyboxWaterPresenter>();
                if (presenter == null) presenter = gameObject.AddComponent<GreyboxWaterPresenter>();
                Presenter = presenter;
            }
            Subscribe();
            Sync(snap: true);
        }

        /// <summary>Water moves and gazes count only while playing and while no room turns (as steam and snow).</summary>
        bool Paused =>
            (m_Puzzle != null && (m_Puzzle.State != PuzzleState.Playing || m_Puzzle.ResetPending))
            || Graph.Rooms.Any(r => r != null && r.IsBusy);

        void Update()
        {
            if (!m_Ready) { EnsureReady(); if (!m_Ready) return; }
            if (m_Rules == null) return;
            float dt = Mathf.Min(Time.deltaTime, MaxFrameDelta);
            if (IsReturning) StepReturn(dt);
            else if (!Paused) CheckPlayer();
            if (!Paused)
            {
                CheckBoxes();
                foreach (string valve in m_Rules.Tick(dt, BlockedBy))
                {
                    Log($"event=arrive valve={valve} full={m_Rules.FullPool(valve)}");
                    Arrived?.Invoke(valve);
                    CheckFedPool(valve);
                }
                LogWaiting();
            }
            Sync(snap: false);
            UpdateReflection();
        }

        /// <summary>Solid water, floats, drowned hatches and the look follow the rules.</summary>
        void Sync(bool snap)
        {
            bool moved = false;
            foreach (PoolRuntime pool in m_Pools.Values)
            {
                string id = pool.Layout.id;
                float level = m_Rules.Level(id);
                bool frozen = m_Frozen.Contains(id);
                if (pool.Solid != null)
                {
                    pool.Solid.IsFrozen = frozen && level > 0f;
                    moved |= pool.Solid.SetHeight(frozen ? level : SolidHeight(level), snap);
                }
                int target = m_Rules.IsFilling(id) ? 1 : 0;
                // Ch6 phase 2: a settled pool's floats are where the water holds them (an act may start a pool full
                // whose float is authored at the bottom stop); moving water still carries them along.
                foreach (MovingPlatform platform in pool.Floats)
                {
                    if (snap && m_Rules.IsSettled(id)) platform.Snap(target);
                    else platform.SetTarget(target);
                }
                foreach (string hatch in pool.Hatches) Graph.SetSubmerged(hatch, WaterRules.Submerges(level));
                bool rippling = !frozen && level > 0f && (m_Rules.IsFed(id) || !m_Rules.IsFull(id));
                Presenter?.SetPool(id, level, pool.Layout.fullLevel, rippling, !frozen && m_Rules.IsCalm(id));
                SyncFrozen(pool, frozen ? level : -1f);
            }
            foreach (string id in m_ValveRoom.Keys) Presenter?.SetValve(id, m_Rules.Progress(id));
            foreach (KeyValuePair<string, string> pair in m_InletPool)
                Presenter?.SetInlet(pair.Key, m_Rules.IsOpen(pair.Key), m_Rules.Level(pair.Value));
            if (moved) Physics.SyncTransforms(); // autoSyncTransforms is off
        }

        /// <summary>Height of the solid part above the bottom (0 = none: shallow water is waded through).</summary>
        public static float SolidHeight(float level) => WaterRules.IsDeep(level) ? level - LevelLayout.WaterSolidInset : 0f;

        // ---------------------------------------------------------------- rising water never buries anyone (§9.1)

        /// <summary>
        /// What the solid water would swallow at depth <paramref name="level"/>: the player or a box that is in the pool but
        /// not on the water (log form as <see cref="MovingPlatform.BlockedBy"/>); null = clear.
        /// </summary>
        string BlockedBy(string poolId, float level)
        {
            float height = SolidHeight(level);
            if (height <= 0f || !m_Pools.TryGetValue(poolId, out PoolRuntime pool) || pool.Solid == null) return null;
            Transform t = pool.Solid.transform;
            Vector3 half = new Vector3(pool.Layout.size.x, height, pool.Layout.size.z) * 0.5f - Vector3.one * OverlapTolerance;
            int n = Physics.OverlapBoxNonAlloc(t.position + t.up * (height * 0.5f), half, m_Overlaps, t.rotation, ~0,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = m_Overlaps[i];
                if (m_Capsule != null && c == m_Capsule)
                {
                    if (!m_Player.InStasis && !ReferenceEquals(m_Player.GroundSurface, pool.Solid)) return "player";
                    continue;
                }
                MovableBody body = c.GetComponentInParent<MovableBody>();
                if (body != null && !body.InStasis && !ReferenceEquals(body.GroundSurface, pool.Solid)) return "box:" + body.Id;
            }
            return null;
        }

        void LogWaiting()
        {
            foreach (string valve in m_ValveRoom.Keys)
            {
                string by = m_Rules.BlockedBy(valve);
                m_Waiting.TryGetValue(valve, out string was);
                if (by == was) continue;
                if (by != null) m_Waiting[valve] = by; else m_Waiting.Remove(valve);
                Log(by != null ? $"event=wait valve={valve} by={by}" : $"event=resume valve={valve} after={was}");
            }
        }

        // ---------------------------------------------------------------- nobody stands on water (§9.1)

        void OnLanded(float _)
        {
            if (m_Player.GroundSurface is PoolWater w && !w.IsFrozen) m_Touched = true;
        }

        /// <summary>Landing and jumping again within one frame must not skip across the water.</summary>
        void OnJumped()
        {
            if (!m_Player.InStasis && OnSolid(m_Player.FeetPosition)) m_Touched = true;
        }

        bool OnSolid(Vector3 feet)
        {
            foreach (PoolRuntime pool in m_Pools.Values)
                if (pool.Solid != null && !pool.Solid.IsFrozen && pool.Solid.gameObject.activeInHierarchy && Over(pool, feet)
                    && Mathf.Abs(feet.y - pool.Solid.Top) <= TouchHeight) return true;
            return false;
        }

        static bool Over(PoolRuntime pool, Vector3 world) =>
            pool.Shell != null && pool.Layout.Contains(pool.Shell.transform.InverseTransformPoint(world));

        /// <summary>Outside every pool, or above the water it can hold (a float's deck): never under water later.</summary>
        bool IsDry(Vector3 feet)
        {
            foreach (PoolRuntime pool in m_Pools.Values)
                if (!m_Frozen.Contains(pool.Layout.id) && Over(pool, feet)
                    && pool.Shell.transform.InverseTransformPoint(feet).y < pool.Layout.SurfaceY(pool.Layout.fullLevel)) return false;
            return true;
        }

        void CheckPlayer()
        {
            if (m_Player == null || m_Player.InStasis) { m_Touched = false; return; }
            bool onWater = m_Player.GroundSurface is PoolWater w && !w.IsFrozen; // Ch6 phase 2 §2: ice holds
            if (m_Touched || onWater)
            {
                m_Touched = false;
                BeginReturn();
                return;
            }
            Vector3 feet = m_Player.FeetPosition;
            if (!m_Player.IsGrounded || !IsDry(feet) || !IsFirm(feet)) return;
            IMovingSurface surface = m_Player.GroundSurface;
            m_Dry = new Footing { Valid = true, Point = feet, Surface = surface, Mark = surface != null ? surface.Travel : Vector3.zero };
        }

        /// <summary>
        /// Something solid right under the middle of the feet. A capsule that hangs on the rim by its round bottom is
        /// grounded too, but over the water: being set back there would leave the player on the edge.
        /// </summary>
        static bool IsFirm(Vector3 feet) =>
            PoolWater.Raycast(feet + Vector3.up * 0.1f, Vector3.down, out _, 0.15f);

        Vector3 DryFeet => m_Dry.Valid ? m_Dry.Now : m_SpawnFeet;

        void BeginReturn()
        {
            m_ReturnFrom = m_Player.FeetPosition;
            m_ReturnTime = 0f;
            ReturnCount++;
            m_Player.EnterStasis();
            if (m_Input != null) m_Input.Hold(HoldReason);
            Log(FormattableString.Invariant($"event=deep who=player from={m_ReturnFrom} to={DryFeet}"));
            Notice?.Invoke("toast.waterTooDeep");
        }

        void StepReturn(float dt)
        {
            m_ReturnTime += dt;
            float t = Mathf.Clamp01(m_ReturnTime / ReturnSeconds);
            Vector3 feet = Vector3.Lerp(m_ReturnFrom, DryFeet, Mathf.SmoothStep(0f, 1f, t));
            feet += Vector3.up * (0.25f * Mathf.Sin(t * Mathf.PI)); // over the rim, not through it
            m_Player.Teleport(feet, m_Player.transform.rotation);
            if (t >= 1f) CancelReturn();
        }

        /// <summary>Ends the slide where it is (its end, or Reset / Undo / disabling taking over) and gives control back.</summary>
        void CancelReturn()
        {
            m_Touched = false;
            if (!IsReturning) return;
            m_ReturnTime = -1f;
            if (m_Player != null) m_Player.ExitStasis();
            if (m_Input != null) m_Input.Release(HoldReason);
        }

        void CheckBoxes()
        {
            foreach (MovableBody body in MovableBody.All)
            {
                if (body == null || body.InStasis || !body.IsGrounded) continue;
                if (body.GroundSurface is PoolWater water && !water.IsFrozen)
                {
                    if (m_DryBoxes.TryGetValue(body, out MovableBody.Snapshot dry)) body.RestoreSnapshot(dry);
                    else body.ResetToInitial();
                    Physics.SyncTransforms();
                    BoxReturnCount++;
                    Log($"event=deep who=box:{body.Id} pool={water.PoolId}");
                    Notice?.Invoke("toast.waterTooDeep");
                }
                else if (body.GroundSurface == null && !body.IsSliding
                         && IsDry(body.transform.position - Vector3.up * (body.Size * 0.5f)) && IsSupported(body))
                    m_DryBoxes[body] = body.TakeSnapshot();
            }
        }

        /// <summary>
        /// Something other than water holds the box at least 2 cm in from its edge. <c>IsGrounded</c> alone can be a frame
        /// old (the push that carried the box past the rim), and a box put back there would fall in again for ever.
        /// </summary>
        bool IsSupported(MovableBody body)
        {
            Vector3 half = new Vector3(body.Size * 0.5f - 0.02f, 0.03f, body.Size * 0.5f - 0.02f);
            int n = Physics.OverlapBoxNonAlloc(body.transform.position - Vector3.up * (body.Size * 0.5f), half, m_Overlaps,
                body.transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (m_Overlaps[i] != m_Capsule && !PoolWater.Is(m_Overlaps[i])
                    && !m_Overlaps[i].transform.IsChildOf(body.transform)) return true;
            return false;
        }

        /// <summary>Reset / Undo / a checkpoint moved everyone: earlier footings mean nothing now.</summary>
        void ForgetFooting()
        {
            CancelReturn();
            m_Dry = default;
            m_DryBoxes.Clear();
            m_Waiting.Clear();
            Reflected = null;
            m_GazeTime = 0f;
        }

        /// <summary>
        /// Review v2 §2-3 (third act, D1): turning the valve before closing the inlet fills a pool that never calms (no
        /// reflection) and empties the one whose float lifted the player to the inlet; nothing said what to do. Say it
        /// once per such arrival: the inlet is open, and the valve sends the water (and the float) back.
        /// </summary>
        void CheckFedPool(string valve)
        {
            string full = m_Rules.FullPool(valve);
            if (full == null || !m_Rules.IsFed(full) || !m_ValvePools.TryGetValue(valve, out List<string> pools)) return;
            bool sank = pools.Any(id => id != full && m_Pools.TryGetValue(id, out PoolRuntime p) && p.Floats.Count > 0
                                        && !m_Frozen.Contains(id));
            if (!sank) return;
            FedPoolHintCount++;
            Log($"event=hint valve={valve} full={full} key={FedPoolHintKey}");
            Hint?.Invoke(FedPoolHintKey);
        }

        // ---------------------------------------------------------------- valve and inlet

        bool Playing => m_Puzzle == null || (m_Puzzle.State == PuzzleState.Playing && !m_Puzzle.ResetPending);

        public bool CanUse { get { EnsureReady(); return m_Rules != null && Playing && !IsReturning; } }

        /// <summary>The valve: an Undo point ("valve", not a counted move), then the water moves; refused (toast) while it does.</summary>
        public bool Turn(string valveId)
        {
            if (!CanUse || !m_ValveRoom.ContainsKey(valveId ?? "")) return false;
            if (m_Locked.Contains(valveId))
            {
                Log($"event=valve valve={valveId} rejected=locked");
                Notice?.Invoke("toast.valveFrozen");
                return false;
            }
            if (!m_Rules.CanTurn(valveId))
            {
                Log($"event=valve valve={valveId} rejected=busy");
                Notice?.Invoke("toast.valveBusy");
                return false;
            }
            if (m_Puzzle != null) m_Puzzle.PushRestorePoint("valve");
            m_Rules.Turn(valveId);
            Log($"event=valve valve={valveId} to={m_Rules.FullPool(valveId)}");
            Sync(snap: false);
            return true;
        }

        /// <summary>The inlet switch: an Undo point ("inlet", not a counted move), then it opens / closes.</summary>
        public bool Toggle(string inletId)
        {
            if (!CanUse || !m_InletRoom.ContainsKey(inletId ?? "")) return false;
            if (m_Puzzle != null) m_Puzzle.PushRestorePoint("inlet");
            m_Rules.Toggle(inletId);
            Log($"event=inlet inlet={inletId} open={(m_Rules.IsOpen(inletId) ? 1 : 0)}");
            Sync(snap: false);
            return true;
        }

        // ---------------------------------------------------------------- reflections (§9.5)

        void UpdateReflection()
        {
            string seen = !Paused && m_Camera != null
                ? FindReflected(m_Camera.transform.position, m_Camera.transform.forward) : null;
            if (seen != Reflected)
            {
                Reflected = seen;
                m_GazeTime = 0f;
            }
            if (seen == null) return;
            m_GazeTime += Time.deltaTime;
            if (m_GazeTime < m_Gaze.DwellSeconds) return;
            if (Graph.DiscoverFrom(seen, DiscoverySource.Reflection)) DoorSpotted?.Invoke(seen);
            Reflected = null;
        }

        /// <summary>The undiscovered door seen in a calm pool of the player's room along this view ray, or null.</summary>
        public string FindReflected(Vector3 eye, Vector3 direction)
        {
            EnsureReady();
            if (m_Rules == null || m_Gaze == null || Graph.PlayerRoom == null) return null;
            PoolRuntime nearest = null;
            float best = float.PositiveInfinity;
            Vector3 bounce = default;
            foreach (PoolRuntime pool in m_Pools.Values)
            {
                if (pool.Shell != Graph.PlayerRoom || m_Rules.Level(pool.Layout.id) <= 0f || m_Frozen.Contains(pool.Layout.id)) continue;
                Transform t = pool.Shell.transform;
                if (!WaterReflection.TryHit(t.InverseTransformPoint(eye), t.InverseTransformDirection(direction),
                        pool.Layout.SurfaceY(m_Rules.Level(pool.Layout.id)), pool.Layout.center,
                        pool.Layout.size.x * 0.5f, pool.Layout.size.z * 0.5f, out Vector3 local, out float distance)
                    || distance >= best) continue;
                nearest = pool;
                best = distance;
                bounce = t.TransformPoint(local);
            }
            if (nearest == null || !m_Rules.IsCalm(nearest.Layout.id)) return null;
            return m_Gaze.FindReflectedSocket(eye, bounce, WaterReflection.Reflect(direction));
        }

        // ---------------------------------------------------------------- Reset / Undo / checkpoints

        /// <summary>Reset Puzzle: valves and inlets as the level starts (the floats were snapped by <see cref="PlatformSystem"/>).</summary>
        public void ResetAll() => ResetZone(null);

        /// <summary>Ch4 zone reset: only valves and inlets in rooms matching <paramref name="roomInZone"/>.</summary>
        public void ResetZone(Func<string, bool> roomInZone)
        {
            EnsureReady();
            if (m_Rules == null) return;
            ForgetFooting();
            m_Rules.Reset(id => roomInZone == null || roomInZone(m_ValveRoom[id]),
                id => roomInZone == null || roomInZone(m_InletRoom[id]));
            Sync(snap: true);
        }

        public WaterRules.State CaptureState() { EnsureReady(); return m_Rules?.Snapshot(); }

        /// <summary>Undo: the point's valves (an unfinished transfer goes on from where it was) and inlets; null = level start.</summary>
        public void RestoreState(WaterRules.State state)
        {
            EnsureReady();
            if (m_Rules == null) return;
            ForgetFooting();
            m_Rules.Restore(state);
            Sync(snap: true);
        }

        public List<WorldSnapshot.PoolValveData> CaptureSavedValves()
        {
            EnsureReady();
            return m_ValveRoom.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => new WorldSnapshot.PoolValveData
            {
                id = p.Key, roomId = p.Value, full = m_Rules.FullPool(p.Key), moving = m_Rules.IsMoving(p.Key),
                progress = m_Rules.Progress(p.Key),
            }).ToList();
        }

        public List<WorldSnapshot.PoolInletData> CaptureSavedInlets()
        {
            EnsureReady();
            return m_InletRoom.OrderBy(p => p.Key, StringComparer.Ordinal)
                .Select(p => new WorldSnapshot.PoolInletData { id = p.Key, roomId = p.Value, open = m_Rules.IsOpen(p.Key) }).ToList();
        }

        /// <summary>Checkpoint load: the saved valves and inlets, the rest as the level starts.</summary>
        public void ApplySaved(IEnumerable<WorldSnapshot.PoolValveData> valves, IEnumerable<WorldSnapshot.PoolInletData> inlets)
        {
            var state = new WaterRules.State();
            foreach (WorldSnapshot.PoolValveData v in valves ?? Array.Empty<WorldSnapshot.PoolValveData>())
                if (v?.id != null) state.Valves[v.id] = (v.full, v.progress);
            foreach (WorldSnapshot.PoolInletData n in inlets ?? Array.Empty<WorldSnapshot.PoolInletData>())
                if (n?.id != null) state.Inlets[n.id] = n.open;
            RestoreState(state);
        }

        // ---------------------------------------------------------------- acts (Ch6 phase 2 §1.3.1, §2)

        readonly HashSet<string> m_Frozen = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<string> m_Locked = new HashSet<string>(StringComparer.Ordinal);
        readonly Dictionary<string, (GameObject ice, Transform look)> m_FrozenParts = new Dictionary<string, (GameObject, Transform)>();

        /// <summary>§2: the pool is frozen in the current act (a standable ice face at its level).</summary>
        public bool IsFrozen(string poolId) => poolId != null && m_Frozen.Contains(poolId);
        /// <summary>§1.1: the valve cannot be turned in the current act.</summary>
        public bool IsLocked(string valveId) => valveId != null && m_Locked.Contains(valveId);
        public IReadOnlyCollection<string> FrozenPools => m_Frozen;

        /// <summary>
        /// §1.3.1 step 3: the water an act starts with (null = the level itself): each valve's full pool and lock, each
        /// inlet's state, the frozen pools; then every valve and inlet is reset to it (floats snap with the water).
        /// </summary>
        public void ApplyAct(ActLayout act)
        {
            EnsureReady();
            if (m_Rules == null) return;
            m_Locked.Clear();
            foreach (string valve in m_ValveRoom.Keys)
            {
                ActValveLayout over = act?.Valve(valve);
                m_Rules.SetInitialFull(valve, string.IsNullOrEmpty(over?.full) ? null : over.full);
                if (over != null && over.locked) m_Locked.Add(valve);
            }
            foreach (string inlet in m_InletRoom.Keys)
                m_Rules.SetInitialOpen(inlet, act?.Inlet(inlet)?.open);
            m_Frozen.Clear();
            if (act?.frozen != null)
                foreach (string pool in act.frozen)
                    if (m_Pools.ContainsKey(pool)) m_Frozen.Add(pool);
            ResetAll();
        }

        /// <summary>The frozen face as an <see cref="IceSurface"/> (the player slides) and a pale slab (greybox look).</summary>
        void SyncFrozen(PoolRuntime pool, float level)
        {
            string id = pool.Layout.id;
            bool on = level > 0f && pool.Shell != null;
            if (!m_FrozenParts.TryGetValue(id, out var parts))
            {
                if (!on) return;
                parts = CreateFrozenParts(pool);
                m_FrozenParts[id] = parts;
            }
            if (parts.ice.activeSelf != on) parts.ice.SetActive(on);
            if (!on) return;
            Vector3 top = pool.Layout.center + Vector3.up * level;
            parts.ice.transform.localPosition = top;
            if (parts.look != null)
            {
                parts.look.localScale = new Vector3(pool.Layout.size.x, Mathf.Max(0.02f, Mathf.Min(0.12f, level)), pool.Layout.size.z);
                parts.look.localPosition = Vector3.down * (parts.look.localScale.y * 0.5f - 0.003f);
            }
        }

        (GameObject, Transform) CreateFrozenParts(PoolRuntime pool)
        {
            string id = pool.Layout.id;
            var go = new GameObject(IceSurface.ObjectPrefix + "Frozen_" + id);
            go.SetActive(false);
            go.transform.SetParent(pool.Shell.transform, false);
            go.transform.localRotation = Quaternion.identity;
            go.AddComponent<IceSurface>().Configure("Frozen_" + id, new Vector2(pool.Layout.size.x, pool.Layout.size.z));
            Transform look = null;
            Renderer source = pool.Shell.GetComponentsInChildren<Renderer>(true)
                .FirstOrDefault(r => r != null && r.name == "Pool_" + id + "_Surface");
            if (source != null)
            {
                GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
                slab.name = "FrozenLook_" + id;
                Destroy(slab.GetComponent<Collider>()); // looks only: the pool's solid water is the ice
                slab.transform.SetParent(go.transform, false);
                Material material = pool.RoomId == "Room_POND" ? gardenIceLook : null;
                if (material == null)
                {
                    material = new Material(source.sharedMaterial);
                    Color ice = new Color(0.86f, 0.93f, 0.97f, 1f);
                    if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", ice);
                    if (material.HasProperty("_Color")) material.SetColor("_Color", ice);
                }
                slab.GetComponent<Renderer>().sharedMaterial = material;
                look = slab.transform;
            }
            return (go, look);
        }

        void Log(string what) => Debug.Log($"{PlaytestLog.Prefix} water level={m_LevelId} {what}");
    }
}
