using System;
using System.Collections.Generic;
using System.Globalization;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// "You're stuck, reset" (2026-11-14): decides whether the player is provably trapped (<see cref="StuckSolver"/>) and,
    /// after <see cref="PromptDelaySeconds"/> of being stuck, raises <see cref="PromptVisible"/> for the HUD.
    ///
    /// Only state-changing events trigger an evaluation: level start, traversal, CONNECT / FOLD / cut (any graph link
    /// change), power changes, a committed rotation, a box crossing a door, Reset / Undo and the player's room changing
    /// (a fall through a cut). Each event schedules one evaluation <see cref="SettleSeconds"/> later, when the player is
    /// standing and nothing is mid-transition, so beams and sensor debounce have caught up. The prompt re-checks once
    /// before it appears. Added at runtime by <see cref="PuzzleDirector"/> (no scene or level data change).
    /// </summary>
    [DefaultExecutionOrder(70)]
    public class StuckDetector : MonoBehaviour
    {
        public const float SettleSeconds = 0.3f;
        public const float PromptDelaySeconds = 3f;
        /// <summary>Highest wall-door sill (above the standing surface) treated as reachable: jump apex 1.1 m + margin.</summary>
        public const float WallReach = 1.3f;
        /// <summary>A ceiling opening counts as departable when it is this close above the standing surface.</summary>
        public const float CeilingReach = 3.4f;
        const float SampleStep = 0.25f;

        /// <summary>The detector of the loaded level (null in menus).</summary>
        public static StuckDetector Active { get; private set; }
        /// <summary>Raised when a settled evaluation first finds the player stuck (robot guards listen to this).</summary>
        public static event Action<StuckDetector> StuckBegan;
        /// <summary>Raised when the HUD prompt appears: detector, room id, puzzle seconds.</summary>
        public static event Action<StuckDetector, string, float> PromptShown;
        /// <summary>Stuck episodes since <see cref="ResetRecord"/> (test guard).</summary>
        public static int EpisodeCount { get; private set; }
        public static string LastEpisode { get; private set; } = "";
        public static void ResetRecord()
        {
            EpisodeCount = 0;
            LastEpisode = "";
        }

        public bool IsStuck { get; private set; }
        public bool PromptVisible { get; private set; }
        public string StuckRoom { get; private set; }
        public StuckVerdict LastVerdict { get; private set; }
        public int EvaluationCount { get; private set; }
        public int PromptCount { get; private set; }
        /// <summary>An evaluation is scheduled.</summary>
        public bool Pending => m_Dirty;

        RoomGraphManager m_Graph;
        PlayerMotor m_Player;
        PlayerGravity m_Gravity;
        DoorTraversalController m_Traversal;
        RoomRotationController m_Rotation;
        PuzzleDirector m_Puzzle;
        LightBeamSystem m_Beams;
        SocketGazeDiscovery m_Gaze;
        string m_Goal;
        string m_NightGoal;
        bool m_HasNight;
        string m_LevelId;
        readonly Dictionary<string, float> m_Stand = new Dictionary<string, float>();
        readonly HashSet<string> m_Unjudgeable = new HashSet<string>();
        /// <summary>Issue #73: the level's box traps, and room positions to make box centres room-local.</summary>
        readonly List<BoxTrapLayout> m_BoxTraps = new List<BoxTrapLayout>();
        readonly Dictionary<string, Vector3> m_RoomOrigins = new Dictionary<string, Vector3>();
        long m_LastTrapped;
        /// <summary>Ch5 §2.3: rooms where an anamorph bridge figure lies (see <see cref="StuckRoom.HasFigureBridge"/>).</summary>
        readonly HashSet<string> m_FigureBridgeRooms = new HashSet<string>();
        readonly Dictionary<string, int> m_Openings = new Dictionary<string, int>();
        readonly HashSet<string> m_WindowRooms = new HashSet<string>();
        readonly HashSet<string> m_Controlled = new HashSet<string>();
        readonly HashSet<string> m_LatchSources = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<string> m_LightOnlySockets = new HashSet<string>(StringComparer.Ordinal);
        PressurePlate[] m_Plates = new PressurePlate[0];
        LightSensor[] m_Sensors = new LightSensor[0];
        bool m_HasFollowSpots; // Ch7 stage machinery §3
        ItemSlot[] m_Slots = new ItemSlot[0]; // Ch7 carry
        bool m_Ready, m_Dirty;
        float m_DueTime, m_StuckSince;
        RoomShell m_LastRoom;
        MirrorSystem m_Mirrors;
        SteamSystem m_Steam;
        /// <summary>Ch5 §3.3: rooms with shadow surfaces → union-of-steps walk regions.</summary>
        readonly Dictionary<string, ShadowStuckMap> m_ShadowMaps = new Dictionary<string, ShadowStuckMap>();
        /// <summary>Rooms with a shadow surface; their maps are built off the main thread (continuous mirrors scan the
        /// whole yaw range: seconds), and until they are ready every door of these rooms counts as departable.</summary>
        readonly HashSet<string> m_ShadowRooms = new HashSet<string>(StringComparer.Ordinal);
        System.Threading.Tasks.Task<Dictionary<string, ShadowStuckMap>> m_ShadowMapTask;
        /// <summary>True once the shadow maps are ready (or the level has none); tests wait for it.</summary>
        public bool ShadowMapsReady => m_ShadowMapTask == null || PollShadowMaps();

        void OnEnable() => Active = this;

        void OnDisable()
        {
            if (Active == this) Active = null;
        }

        void Start()
        {
            m_Graph = FindAnyObjectByType<RoomGraphManager>();
            m_Puzzle = GetComponent<PuzzleDirector>();
            if (m_Puzzle == null) m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
            m_Player = m_Graph != null && m_Graph.Player != null ? m_Graph.Player : FindAnyObjectByType<PlayerMotor>();
            if (m_Graph == null || m_Player == null || m_Graph.LevelJson == null) { enabled = false; return; }
            m_Gravity = m_Player.GetComponent<PlayerGravity>();
            m_Traversal = FindAnyObjectByType<DoorTraversalController>();
            m_Rotation = FindAnyObjectByType<RoomRotationController>();
            m_Beams = FindAnyObjectByType<LightBeamSystem>();
            m_Gaze = FindAnyObjectByType<SocketGazeDiscovery>();
            LevelInfo info = LevelInfo.Find();
            m_LevelId = info != null && !string.IsNullOrEmpty(info.LevelId) ? info.LevelId : gameObject.scene.name;

            // The shadow worker needs a private copy. Other levels only read the
            // layout here and can reuse the scene's validated data.
            LevelLayout layout = m_Graph.Layout;
            if (layout == null || layout.shadowSurfaces?.Count > 0)
                layout = LevelLayout.FromJson(m_Graph.LevelJson.text);
            m_Goal = layout.HasGoal ? layout.goal.roomId : null;
            m_HasNight = layout.HasNight;
            if (m_HasNight)
            {
                m_NightGoal = layout.HasNightGoal ? layout.nightGoal.roomId : null;
                m_LatchSources.UnionWith(layout.LatchSourceIds());
            }
            foreach (RoomLayout room in layout.rooms)
            {
                bool sideways = (room.GravityAxisDirection - Vector3.down).sqrMagnitude > 1e-4f;
                if (room.IsExterior || !room.ceiling || sideways) m_Unjudgeable.Add(room.roomId);
                m_Openings[room.roomId] = (room.windows?.Count ?? 0) + (room.apertures?.Count ?? 0);
                if (room.windows?.Count > 0) m_WindowRooms.Add(room.roomId);
                m_Stand[room.roomId] = StandHeight(room, sideways);
            }
            if (layout.HasBoxTraps)
            {
                m_BoxTraps.AddRange(layout.boxTraps);
                foreach (RoomLayout room in layout.rooms) m_RoomOrigins[room.roomId] = room.position;
            }
            foreach ((RoomLayout _, DoorLayout door) in LightOnlyHatch.Find(layout))
                m_LightOnlySockets.Add(door.socketId);
            BuildShadowMaps(layout);
            // Ch5 §2.3 and night §4.7: every authored bridge counts, regardless of time, reveal, or star requirements.
            foreach (FigureLayout figure in layout.figures)
                if (figure.IsBridge && layout.RoomContaining((figure.from + figure.to) * 0.5f) is RoomLayout bridgeRoom)
                    m_FigureBridgeRooms.Add(bridgeRoom.roomId);
            m_Plates = FindObjectsByType<PressurePlate>(FindObjectsSortMode.None);
            m_Sensors = FindObjectsByType<LightSensor>(FindObjectsSortMode.None);
            m_HasFollowSpots = FindObjectsByType<FollowSpot>(FindObjectsSortMode.None).Length > 0;
            foreach (PressurePlate plate in m_Plates) m_Controlled.UnionWith(plate.Powers);
            foreach (LightSensor sensor in m_Sensors) m_Controlled.UnionWith(sensor.Powers);
            m_Slots = FindObjectsByType<ItemSlot>(FindObjectsSortMode.None);
            foreach (ItemSlot slot in m_Slots) m_Controlled.UnionWith(slot.Powers);

            m_Graph.Graph.ConnectionsChanged += OnConnections;
            m_Graph.Graph.PoweredChanged += OnPowered;
            foreach (RoomShell room in m_Graph.Rooms) if (room != null) room.Rotated += OnRotated;
            if (m_Traversal != null) m_Traversal.Traversed += OnTraversed;
            if (m_Puzzle != null)
            {
                m_Puzzle.PuzzleReset += OnReset;
                m_Puzzle.ZoneReset += OnZoneReset;
                m_Puzzle.ReturnedToExplore += OnZoneReset; // post-game return: the player jumped
                m_Puzzle.Undone += OnUndone;
            }
            ObjectTraversal.Traversed += OnObjectTraversed;
            m_Mirrors = MirrorSystem.Find();
            if (m_Mirrors != null) m_Mirrors.TurnCommitted += OnMirrorTurned;
            m_Steam = SteamSystem.Find(); // Ch6 §1: a melt is an event like a connect
            if (m_Steam != null) { m_Steam.IceMelted += OnIceMelted; m_Steam.Refrozen += MarkDirty; }
            m_Graph.Graph.ConcealedChanged += OnConcealed; // Ch5 §2.3: a reveal / re-conceal is an event like a connect
            m_Graph.Graph.SizeLocksChanged += OnSizeLocks; // Ch5 §1: a SCALE commit (or its start) changes which doors open
            m_Ready = true;
            MarkDirty(); // level start
        }

        void OnDestroy()
        {
            if (!m_Ready) return;
            if (m_Graph != null && m_Graph.Graph != null)
            {
                m_Graph.Graph.ConnectionsChanged -= OnConnections;
                m_Graph.Graph.PoweredChanged -= OnPowered;
                m_Graph.Graph.ConcealedChanged -= OnConcealed;
                m_Graph.Graph.SizeLocksChanged -= OnSizeLocks;
                foreach (RoomShell room in m_Graph.Rooms) if (room != null) room.Rotated -= OnRotated;
            }
            if (m_Traversal != null) m_Traversal.Traversed -= OnTraversed;
            if (m_Puzzle != null)
            {
                m_Puzzle.PuzzleReset -= OnReset;
                m_Puzzle.ZoneReset -= OnZoneReset;
                m_Puzzle.ReturnedToExplore -= OnZoneReset; // post-game return: the player jumped
                m_Puzzle.Undone -= OnUndone;
            }
            ObjectTraversal.Traversed -= OnObjectTraversed;
            if (m_Mirrors != null) m_Mirrors.TurnCommitted -= OnMirrorTurned;
            if (m_Steam != null) { m_Steam.IceMelted -= OnIceMelted; m_Steam.Refrozen -= MarkDirty; }
        }

        void OnIceMelted(string _) => MarkDirty();

        void OnMirrorTurned(MirrorController _) => MarkDirty();
        void OnConcealed(string socketId, bool concealed) => MarkDirty();
        void OnSizeLocks(string roomId) => MarkDirty();

        /// <summary>
        /// Ch5 §3.3 upper estimate: for each room with shadow surfaces, the regions a player can walk between when every
        /// chasm cell that is solid in any mirror step is floor (authored casters; boxes are the solver's box rule).
        /// </summary>
        void BuildShadowMaps(LevelLayout layout)
        {
            if (layout.shadowSurfaces == null || layout.shadowSurfaces.Count == 0) return;
            var byRoom = new Dictionary<string, List<ShadowSurfaceModel>>();
            foreach (ShadowSurfaceLayout surface in layout.shadowSurfaces)
            {
                if (!byRoom.TryGetValue(surface.roomId, out List<ShadowSurfaceModel> list)) byRoom[surface.roomId] = list = new List<ShadowSurfaceModel>();
                list.Add(new ShadowSurfaceModel(layout, surface));
            }
            var interiors = new Dictionary<string, Rect>();
            foreach (var pair in byRoom)
            {
                RoomLayout room = layout.Room(pair.Key);
                interiors[pair.Key] = new Rect(room.position.x - room.size.x * 0.5f, room.position.z - room.size.z * 0.5f, room.size.x, room.size.z);
                m_ShadowRooms.Add(pair.Key);
            }
            string level = m_LevelId;
            // Pure math (no engine objects): the 0.25 degree union of a continuous mirror's range costs seconds.
            m_ShadowMapTask = System.Threading.Tasks.Task.Run(() =>
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var maps = new Dictionary<string, ShadowStuckMap>();
                foreach (var pair in byRoom) maps[pair.Key] = new ShadowStuckMap(interiors[pair.Key], pair.Value, layout);
                Debug.Log($"[Stuck] level={level} shadow maps for {maps.Count} room(s) built in {clock.ElapsedMilliseconds} ms (worker thread)");
                return maps;
            });
        }

        /// <summary>Takes the worker's maps once it is done; false while it still runs.</summary>
        bool PollShadowMaps()
        {
            if (m_ShadowMapTask == null) return true;
            if (!m_ShadowMapTask.IsCompleted) return false;
            if (m_ShadowMapTask.IsFaulted)
                Debug.LogException(m_ShadowMapTask.Exception?.GetBaseException() ?? new Exception("shadow map build failed"));
            else
                foreach (var pair in m_ShadowMapTask.Result) m_ShadowMaps[pair.Key] = pair.Value;
            m_ShadowMapTask = null;
            return true;
        }

        /// <summary>
        /// Where a door of a shadow room meets its walkable plane: the sill centre, a little inside the room. Null when
        /// the room has no shadow map.
        /// </summary>
        static Vector3 PlaneAnchor(DoorFrame frame)
        {
            Vector3 inward = Vector3.ProjectOnPlane(-frame.Normal, Vector3.up);
            if (inward.sqrMagnitude > 1e-4f) inward.Normalize();
            return frame.LowestPoint + inward * 0.6f;
        }

        /// <summary>
        /// Highest surface the player can climb onto from the floor: blocks and wall trays, each within one jump of
        /// the last. Unknown frames (sideways gravity) with any fixture count as unbounded.
        /// </summary>
        static float StandHeight(RoomLayout room, bool sideways)
        {
            var tops = new List<float>();
            if (room.fixtures != null)
                foreach (FixtureLayout f in room.fixtures)
                {
                    if (f.IsBlock) tops.Add(f.center.y + f.size.y * 0.5f);
                    else if (f.IsTray) tops.Add(f.IsHorizontalTray ? 0.5f : f.center.y + f.inner * 0.5f + f.rim);
                }
            if (tops.Count == 0) return 0f;
            if (sideways) return float.PositiveInfinity;
            tops.Sort();
            float stand = 0f;
            foreach (float top in tops)
                if (top <= stand + WallReach) stand = Mathf.Max(stand, top);
            return stand;
        }

        void OnConnections(ConnectResult _) => MarkDirty();
        void OnPowered(string socketId, bool powered) => MarkDirty();
        void OnRotated(RoomShell _) => MarkDirty();
        void OnTraversed(string a, string b, TraversalResult r) => MarkDirty();
        void OnObjectTraversed(MovableBody body, string a, string b) => MarkDirty();
        void OnUndone() => Clear();
        void OnReset() => Clear();
        void OnZoneReset(string _) => Clear();

        /// <summary>Reset / Undo: the prompt goes away at once; the new state is judged after it settles.</summary>
        void Clear()
        {
            IsStuck = false;
            PromptVisible = false;
            StuckRoom = null;
            MarkDirty();
        }

        void MarkDirty()
        {
            m_Dirty = true;
            m_DueTime = Time.time + SettleSeconds;
        }

        /// <summary>Not a moment to judge: transition, rotation, airborne, paused, puzzle not playing.</summary>
        bool Busy =>
            (m_Puzzle != null && (m_Puzzle.State != PuzzleState.Playing || m_Puzzle.ResetPending))
            || (m_Traversal != null && m_Traversal.IsTransitioning)
            || (m_Rotation != null && m_Rotation.Mode == RotateMode.Rotating)
            || m_Player.InStasis || !m_Player.IsGrounded || GamePause.IsPaused
            || MovableBody.AnySlidingOffLoop // Ch6 §2.4 / Issue #74: an off-loop slide is not settled; a looping box is
            || FootprintSystem.AnyActive // Ch6 P2 §6.5: recording / replaying footprints
            || PlatformSystem.AnyMoving // Ch6 P2 §8.0.8: a platform off its stop is not a settled state
            || WaterSystem.AnyBusy; // Ch6 P2 §9.6: water moving, or the player being set back on dry ground

        void Update()
        {
            if (!m_Ready) return;
            if (m_Puzzle != null && m_Puzzle.State != PuzzleState.Playing)
            {
                // Resetting / completing / ending: nothing to say.
                if (IsStuck || PromptVisible) { IsStuck = false; PromptVisible = false; StuckRoom = null; }
                if (m_Puzzle.State == PuzzleState.Resetting) MarkDirty();
                return;
            }
            RoomShell room = m_Graph.PlayerRoom;
            if (room != m_LastRoom)
            {
                m_LastRoom = room;
                MarkDirty();
            }
            // Issue #73: a box coming to rest in (or leaving) a box trap is an event, even without a door crossing; so is a
            // box moving from one trap into another (2026-12-11: pushed along a wall strip into its corner, the reason and
            // the prompt must follow it), so the event key stands for the set of "box in trap" pairs, not their count.
            if (m_BoxTraps.Count > 0)
            {
                long trapped = TrappedKey();
                if (trapped != m_LastTrapped) { m_LastTrapped = trapped; MarkDirty(); }
            }
            if (Busy) return;
            if (m_Dirty && Time.time >= m_DueTime) Evaluate();
            if (IsStuck && !PromptVisible && Time.time - m_StuckSince >= PromptDelaySeconds)
            {
                Evaluate(); // confirm on the current state before telling the player
                if (IsStuck)
                {
                    PromptVisible = true;
                    PromptCount++;
                    float after = m_Puzzle != null ? m_Puzzle.ElapsedSeconds : Time.timeSinceLevelLoad;
                    Debug.Log($"{PlaytestLog.Prefix} stuck level={m_LevelId} room={StuckRoom} " +
                              $"after={after.ToString("F2", CultureInfo.InvariantCulture)} " +
                              $"held={(Time.time - m_StuckSince).ToString("F2", CultureInfo.InvariantCulture)}");
                    PromptShown?.Invoke(this, StuckRoom, after);
                }
            }
        }

        /// <summary>Runs the check now on the current state (tests and the prompt confirmation call this).</summary>
        public StuckVerdict Evaluate()
        {
            m_Dirty = false;
            EvaluationCount++;
            StuckVerdict verdict = StuckSolver.Evaluate(BuildWorld());
            LastVerdict = verdict;
            if (verdict.Stuck)
            {
                StuckRoom = m_Graph.PlayerRoom != null ? m_Graph.PlayerRoom.RoomId : null; // follows the player
                if (!IsStuck)
                {
                    IsStuck = true;
                    m_StuckSince = Time.time;
                    EpisodeCount++;
                    LastEpisode = $"{m_LevelId} room={StuckRoom} t={Time.time:F1} ({verdict.Reason})";
                    Debug.Log($"[Stuck] {LastEpisode}");
                    StuckBegan?.Invoke(this);
                }
            }
            else
            {
                IsStuck = false;
                PromptVisible = false;
                StuckRoom = null;
            }
            return verdict;
        }

        /// <summary>
        /// Ch6 phase 2 §1.4: before the last act the player's target is the next act (arriving through its startVia
        /// changes the doors, so the level goal of a later act is not judged on this act's graph). Null otherwise.
        /// </summary>
        string ActGoalRoom()
        {
            ActDirector acts = ActDirector.Active;
            if (acts == null || acts.Current + 1 >= acts.Count) return null;
            RoomShell room = m_Graph.RoomOf(acts.Layout.acts[acts.Current + 1].startVia);
            return room != null ? room.RoomId : null;
        }

        /// <summary>Snapshot of the live level for <see cref="StuckSolver"/>.</summary>
        public StuckWorld BuildWorld()
        {
            var world = new StuckWorld
            {
                PlayerRoom = m_Graph.PlayerRoom != null ? m_Graph.PlayerRoom.RoomId : null,
                GoalRoom = ActGoalRoom() ?? m_Goal,
                NightGoalRoom = m_NightGoal,
                HasNight = m_HasNight,
                DiscoveryUnbounded = ShojiSystem.Find() != null || FindAnyObjectByType<WaterSystem>() != null
            };
            if (m_Graph.PlayerRoom != null && m_Gravity != null
                && Vector3.Dot(m_Gravity.Down, m_Graph.PlayerRoom.CellGravity.normalized) < 0.99f)
                world.Unjudgeable = "player gravity differs from the room's";

            var frozenIce = m_Steam != null ? new HashSet<string>(m_Steam.RoomsWithFrozenIce()) : null;
            foreach (RoomShell room in m_Graph.Rooms)
            {
                if (room == null) continue;
                world.Rooms[room.RoomId] = new StuckRoom
                {
                    Id = room.RoomId,
                    Rotatable = room.IsRotatable,
                    Unjudgeable = m_Unjudgeable.Contains(room.RoomId) || room.IsExterior,
                    HasApertures = room.Apertures.Count > 0,
                    ExteriorOpenings = m_Openings.TryGetValue(room.RoomId, out int n) ? n : 1,
                    Scalable = m_Graph.Graph.IsScalable(room.RoomId),
                    HasFigureBridge = m_FigureBridgeRooms.Contains(room.RoomId),
                    HasFrozenIce = frozenIce != null && frozenIce.Contains(room.RoomId)
                };
            }

            RoomGraph g = m_Graph.Graph;
            Dictionary<string, bool> shadowDeparts = ShadowDepartures();
            foreach (DoorSocketInfo info in g.Sockets)
            {
                RoomShell room = m_Graph.RoomOf(info.SocketId);
                bool lightOnly = m_LightOnlySockets.Contains(info.SocketId);
                var socket = new StuckSocket
                {
                    Id = info.SocketId,
                    RoomId = room != null ? room.RoomId : info.RoomId,
                    Kind = info.Kind,
                    Type = info.SocketType,
                    Enabled = info.IsEnabled,
                    Discovered = info.IsDiscovered,
                    Partner = g.PartnerOf(info.SocketId),
                    CutPartner = g.CutPartnerOf(info.SocketId),
                    IsCut = g.IsCut(info.SocketId),
                    Powered = info.IsPowered,
                    PowerControlled = m_Controlled.Contains(info.SocketId),
                    SizeLocked = g.IsSizeLocked(info.SocketId),
                    Concealed = info.IsConcealed,
                    LightOnly = lightOnly,
                    Departable = !lightOnly && (room == null || (shadowDeparts.TryGetValue(info.SocketId, out bool viaShadow)
                        ? viaShadow : Departable(room, room.GetDoorFrame(info.SocketId), g.IsCut(info.SocketId))))
                };
                if (!info.IsDiscovered && !info.IsConcealed)
                    socket.DiscoveryRooms.UnionWith(WindowDiscoveryRooms(info.SocketId));
                world.Sockets[info.SocketId] = socket;
            }

            var beamLit = new HashSet<string>();
            if (m_Beams != null)
                foreach (BeamTrace trace in m_Beams.Traces)
                {
                    if (trace.LitSensor != null) beamLit.Add(trace.LitSensor);
                    world.Traces.Add(TraceRooms(trace));
                }
            foreach (PressurePlate plate in m_Plates)
            {
                if (plate == null) continue;
                RoomShell room = plate.GetComponentInParent<RoomShell>();
                world.PowerSources.Add(new StuckPowerSource
                {
                    Id = plate.Id, RoomId = room != null ? room.RoomId : null, IsPlate = true,
                    Active = plate.IsActive || room == null, AssumeLatched = m_LatchSources.Contains(plate.Id), Powers = plate.Powers
                });
            }
            foreach (LightSensor sensor in m_Sensors)
            {
                if (sensor == null) continue;
                world.PowerSources.Add(new StuckPowerSource
                {
                    Id = sensor.Id, RoomId = sensor.Room != null ? sensor.Room.RoomId : null,
                    // Ch7 (P2b act 1, 2026-12-09): a follow spot can be turned to another aim at any time, so with spots
                    // in the level every sensor may light (an upper bound, like the item slots below; the level solver
                    // proves the real routes). Only the current beams were counted before: the gallery spot at rest
                    // made the pit unreachable and the act-1 robot saw a stuck hint.
                    Active = sensor.IsActive || beamLit.Contains(sensor.Id) || sensor.Room == null || m_HasFollowSpots,
                    AssumeLatched = m_LatchSources.Contains(sensor.Id), Powers = sensor.Powers
                });
            }
            // Ch7 carry §6: an upper bound, like everything here: any slot may get the item it takes (the level solver
            // proves the real routes), so an item slot never makes the detector call a level stuck.
            foreach (ItemSlot slot in m_Slots)
            {
                if (slot == null) continue;
                world.PowerSources.Add(new StuckPowerSource
                {
                    Id = slot.Id, RoomId = slot.RoomId, Active = true, AssumeLatched = true, Powers = slot.Powers
                });
            }
            foreach (MovableBody body in MovableBody.All)
            {
                if (body == null) continue;
                RoomShell room = m_Graph.FindRoomContaining(body.transform.position, 0.6f);
                world.BoxRooms.Add(room != null ? room.RoomId : null);
                // Issue #74: a box circling an ice loop can be re-routed out of it (CONNECT on a loop door).
                if (body.OnLoop && room != null) world.LoopBoxRooms.Add(room.RoomId);
            }
            world.LostBoxes.AddRange(LostBoxes());
            return world;
        }

        /// <summary>
        /// Order-independent key of the same "box in trap" pairs as <see cref="LostBoxes"/>, without allocating (every
        /// frame): 0 = none; the count is folded in so that one pair and its "absence" never coincide.
        /// </summary>
        long TrappedKey()
        {
            long key = 0;
            int count = 0;
            foreach (MovableBody body in MovableBody.All)
            {
                if (body == null || body.IsSliding || !body.IsGrounded) continue;
                foreach (BoxTrapLayout trap in m_BoxTraps)
                    if (m_RoomOrigins.TryGetValue(trap.roomId, out Vector3 origin)
                        && trap.Contains(body.transform.position - origin))
                    {
                        unchecked { key += (long)(uint)StringComparer.Ordinal.GetHashCode(body.Id ?? "") * 1000003L
                                           ^ (uint)StringComparer.Ordinal.GetHashCode(trap.id ?? ""); }
                        count++;
                        break;
                    }
            }
            return count == 0 ? 0 : unchecked(key * 31 + count);
        }

        /// <summary>
        /// Issue #73: boxes at rest (not sliding, grounded, not being pushed onward) whose centre is inside one of the
        /// level's box traps. Box traps are in fixed rooms (validated), so room-local = world − room position.
        /// </summary>
        List<string> LostBoxes()
        {
            var lost = new List<string>();
            if (m_BoxTraps.Count == 0) return lost;
            foreach (MovableBody body in MovableBody.All)
            {
                if (body == null || body.IsSliding || !body.IsGrounded) continue;
                foreach (BoxTrapLayout trap in m_BoxTraps)
                    if (m_RoomOrigins.TryGetValue(trap.roomId, out Vector3 origin)
                        && trap.Contains(body.transform.position - origin))
                    {
                        lost.Add($"{body.Id} in {trap.id}");
                        break;
                    }
            }
            return lost;
        }

        /// <summary>
        /// Ch5 §3.3: departability of the doors of shadow rooms that sit on the walkable plane (by socket id). A door in
        /// the player's room is departable when its region is the player's, or holds another plane door; in other rooms
        /// every plane door is (entering and leaving there is the room graph's business). Doors off the plane are absent.
        /// </summary>
        Dictionary<string, bool> ShadowDepartures()
        {
            var result = new Dictionary<string, bool>();
            bool ready = PollShadowMaps();
            if (!ready || m_HasNight)
            {
                // Pending maps (or a failed night map) leave every door of the affected room available.
                foreach (RoomShell room in m_Graph.Rooms)
                    if (room != null && m_ShadowRooms.Contains(room.RoomId) && (!ready || !m_ShadowMaps.ContainsKey(room.RoomId)))
                        foreach (DoorOpening door in room.Doors) result[door.socketId] = true;
                if (!ready) return result;
            }
            if (m_ShadowMaps.Count == 0) return result;
            foreach (RoomShell room in m_Graph.Rooms)
            {
                if (room == null || !m_ShadowMaps.TryGetValue(room.RoomId, out ShadowStuckMap map)) continue;
                var anchors = new List<(string id, Vector3 anchor)>();
                foreach (DoorOpening door in room.Doors)
                {
                    Vector3 anchor = PlaneAnchor(room.GetDoorFrame(door.socketId));
                    if (map.AtSurfaceHeight(anchor.y) && map.RegionsNear(anchor).Count > 0) anchors.Add((door.socketId, anchor));
                }
                Vector3? feet = m_Graph.PlayerRoom == room ? m_Player.FeetPosition : (Vector3?)null;
                foreach (var (id, anchor) in anchors)
                {
                    var others = new List<Vector3>();
                    foreach (var (otherId, otherAnchor) in anchors) if (otherId != id) others.Add(otherAnchor);
                    bool? departs = map.Departable(anchor, feet, others);
                    if (departs.HasValue) result[id] = departs.Value;
                }
            }
            return result;
        }

        HashSet<string> WindowDiscoveryRooms(string socketId)
        {
            var result = new HashSet<string>(StringComparer.Ordinal);
            bool movingSightlines = false;
            foreach (RoomShell room in m_Graph.Rooms)
                if (room != null && room.IsRotatable) movingSightlines = true;
            if (m_Gaze == null || movingSightlines)
            {
                result.UnionWith(m_WindowRooms);
                return result;
            }
            DoorFrame target = m_Graph.FrameOf(socketId);
            foreach (RoomShell source in m_Graph.Rooms)
            {
                if (source == null || !m_WindowRooms.Contains(source.RoomId)) continue;
                var eyes = new List<Vector3> { source.PivotWorld };
                if (source == m_Graph.PlayerRoom)
                {
                    PlayerCamera camera = m_Player.GetComponentInChildren<PlayerCamera>();
                    if (camera != null) eyes.Add(camera.transform.position);
                }
                foreach (WindowGlass glass in source.GetComponentsInChildren<WindowGlass>())
                {
                    Collider pane = glass.GetComponent<Collider>();
                    if (pane == null) continue;
                    Bounds bounds = pane.bounds;
                    int normal = bounds.size.x < bounds.size.y
                        ? (bounds.size.x < bounds.size.z ? 0 : 2) : (bounds.size.y < bounds.size.z ? 1 : 2);
                    int horizontal = normal == 0 ? 1 : 0;
                    int vertical = normal == 2 ? 1 : 2;
                    for (int u = -2; u <= 2; u++)
                    for (int v = -2; v <= 2; v++)
                    {
                        Vector3 crossing = bounds.center;
                        crossing[horizontal] += u * bounds.size[horizontal] * 0.2f;
                        crossing[vertical] += v * bounds.size[vertical] * 0.2f;
                        Vector3 away = crossing - target.Center;
                        if (away.sqrMagnitude > 1e-4f) eyes.Add(crossing + away.normalized * 0.2f);
                    }
                }
                bool visible = false;
                foreach (Vector3 eye in eyes)
                {
                    for (int x = -1; x <= 1 && !visible; x++)
                    for (int y = -1; y <= 1 && !visible; y++)
                    {
                        Vector3 point = target.Center + target.Right * (x * target.Width * 0.4f)
                            + target.Up * (y * target.Height * 0.4f);
                        Vector3 ray = point - eye;
                        if (ray.sqrMagnitude > 1e-4f && m_Gaze.FindGazedSocket(eye, ray.normalized) == socketId)
                            visible = true;
                    }
                    if (visible) break;
                }
                if (visible) result.Add(source.RoomId);
            }
            return result;
        }

        bool Departable(RoomShell room, DoorFrame frame, bool isCut)
        {
            if (room.IsRotatable) return true;
            float stand = m_Stand.TryGetValue(room.RoomId, out float s) ? s : float.PositiveInfinity;
            switch (frame.Class)
            {
                case DoorClass.LowWall:
                case DoorClass.FloorHatch:
                    return true;
                case DoorClass.HighWall:
                    return frame.Threshold <= SelfLoopStand(stand, SelfJoinedWallPairs(room)) + WallReach;
                default:
                    float reach = isCut ? WallReach : CeilingReach;
                    return frame.Threshold <= SelfLoopStand(stand, SelfJoinedWallPairs(room)) + reach;
            }
        }

        /// <summary>
        /// Issue #83 (Impossible_Spaces_v0.1 #2, Penrose stairs): a wall door joined to another wall door of the same
        /// room. Leaving through an end within reach (<c>From</c> ≤ stand + <see cref="WallReach"/>) puts the player on
        /// the other end's sill (<c>To</c>) inside the same room, so that sill becomes a standing height. Iterated: one
        /// loop can lift the player within reach of the next. No pairs = <paramref name="stand"/> unchanged.
        /// </summary>
        public static float SelfLoopStand(float stand, IReadOnlyList<(float From, float To)> pairs)
        {
            if (pairs == null) return stand;
            for (bool raised = true; raised;)
            {
                raised = false;
                foreach ((float from, float to) in pairs)
                    if (from <= stand + WallReach && to > stand) { stand = to; raised = true; }
            }
            return stand;
        }

        /// <summary>Directed (entry sill, exit sill) pairs of wall doors joined to a wall door of the same room.</summary>
        List<(float From, float To)> SelfJoinedWallPairs(RoomShell room)
        {
            List<(float, float)> pairs = null;
            foreach (DoorOpening door in room.Doors)
            {
                string partner = m_Graph.Graph.PartnerOf(door.socketId);
                if (partner == null || !IsWallDoorOf(room, partner, out DoorFrame there)) continue;
                if (!IsWallDoorOf(room, door.socketId, out DoorFrame here)) continue;
                (pairs ??= new List<(float, float)>()).Add((here.Threshold, there.Threshold));
            }
            return pairs;
        }

        static bool IsWallDoorOf(RoomShell room, string socketId, out DoorFrame frame)
        {
            frame = default;
            bool mine = false;
            foreach (DoorOpening d in room.Doors) if (d.socketId == socketId) { mine = true; break; }
            if (!mine) return false;
            frame = room.GetDoorFrame(socketId);
            return frame.Class == DoorClass.LowWall || frame.Class == DoorClass.HighWall;
        }

        /// <summary>Rooms a beam passes through, in order, sampled along each segment (cuts are real openings).</summary>
        List<string> TraceRooms(BeamTrace trace)
        {
            var rooms = new List<string>();
            foreach (BeamSegment segment in trace.Segments)
            {
                float length = Vector3.Distance(segment.From, segment.To);
                int steps = Mathf.Max(1, Mathf.CeilToInt(length / SampleStep));
                for (int i = 0; i <= steps; i++)
                {
                    Vector3 p = Vector3.Lerp(segment.From, segment.To, i / (float)steps);
                    string id = null;
                    foreach (RoomShell room in m_Graph.Rooms)
                        if (room != null && room.Contains(p, room.WallThickness * 0.5f + 0.002f)) { id = room.RoomId; break; }
                    if (rooms.Count == 0 || rooms[rooms.Count - 1] != id) rooms.Add(id);
                }
            }
            return rooms;
        }
    }
}
