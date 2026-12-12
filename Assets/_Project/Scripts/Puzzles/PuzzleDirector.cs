using System;
using System.Collections.Generic;
using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    public enum PuzzleState
    {
        Playing,
        /// <summary>Reset Puzzle: fading out, restoring on the black frame, fading in. Input frozen.</summary>
        Resetting,
        /// <summary>Goal reached: completion cue and fade to black. Input frozen.</summary>
        Completing,
        /// <summary>"PROTOTYPE COMPLETE" is showing; Reset Puzzle replays.</summary>
        Complete,
        /// <summary>
        /// S10B: an ending goal (<see cref="GoalZone.IsEnding"/>) was reached. Entered right after
        /// <see cref="Completing"/> (so the level flow still records the completion); the <see cref="EndingDirector"/>
        /// owns the camera, audio, title and the return to the main menu. No fade, no completion screen, no Reset.
        /// </summary>
        Ending
    }

    /// <summary>
    /// Puzzle state for a level (GDD 7.4 PuzzleDirector, 7.11): detects the goal, and owns Reset Puzzle.
    ///
    ///  - Completion only checks the <b>goal state</b> — the player's feet inside a <see cref="GoalZone"/> — never the
    ///    order of operations (GDD 3.7): any combination of CONNECT / ROTATE / doors that gets you there counts.
    ///  - Reset Puzzle restores every shell to its initial pose, the RoomGraph to the snapshot taken at level start
    ///    (connections and discovery) and the player to the spawn, behind a short fade (fast and predictable, 3.7).
    ///    A rotation or a door transition in progress is allowed to finish first, so nothing is left half-applied.
    /// Never edits the graph directly: the snapshot goes back through <see cref="RoomGraphManager.RestoreSnapshot"/>.
    /// </summary>
    [DefaultExecutionOrder(60)] // after the motor (0) and door traversal (50) have moved the player this frame
    public class PuzzleDirector : MonoBehaviour
    {
        [SerializeField] RoomGraphManager graph;
        [SerializeField] PlayerMotor player;
        [SerializeField] RoomRotationController rotation;
        RoomScaleController m_Scale;
        [SerializeField] ConnectController connect;
        FoldController m_Fold;
        MirrorSystem m_Mirrors;
        SteamSystem m_Steam;
        FootprintSystem m_Footprints;
        ShojiSystem m_Shoji;
        CarrySystem m_Carry; // Ch7 carry
        PlatformSystem m_Platforms;
        SnowSystem m_Snow;
        WaterSystem m_Water;
        AnamorphSystem m_Anamorph;
        CutInteraction m_Cut;
        [SerializeField] DoorTraversalController traversal;
        [SerializeField] SpatialFeedbackAudio feedbackAudio;
        [SerializeField] EndingDirector ending;
        [Tooltip("Reset: fade out, restore, fade in — each this long.")]
        [SerializeField, Min(0.01f)] float resetFadeDuration = 0.2f;
        [SerializeField, Min(0.01f)] float completeFadeDuration = 1.5f;

        public RoomGraphManager Graph { get => graph; set => graph = value; }
        public PlayerMotor Player { get => player; set => player = value; }
        public SpatialFeedbackAudio FeedbackAudio { get => feedbackAudio; set => feedbackAudio = value; }
        /// <summary>Plays the ending when an ending goal is reached (S10B, SYS-33). Every generated level has one.</summary>
        public EndingDirector Ending { get => ending; set => ending = value; }
        /// <summary>The ending sequence has taken over (an ending goal was reached).</summary>
        public bool IsEnding => State == PuzzleState.Ending;

        public PuzzleState State { get; private set; }
        public bool IsComplete => State == PuzzleState.Complete;
        /// <summary>Player input is frozen while resetting or completing.</summary>
        public bool BlocksInput => State != PuzzleState.Playing;
        /// <summary>0 = clear, 1 = black. The HUD draws it.</summary>
        public float FadeAlpha { get; private set; }
        public IReadOnlyList<GoalZone> Goals => m_Goals;

        /// <summary>Game time since the level started or was last reset (pause excluded).</summary>
        public float ElapsedSeconds { get; private set; }
        /// <summary>Time from start / last reset to reaching the goal.</summary>
        public float CompletionSeconds { get; private set; }
        public int ResetCount { get; private set; }
        public int CompletionCount { get; private set; }
        /// <summary>Per attempt (cleared by Reset): committed rotations, successful connects, door traversals.</summary>
        public int Rotations { get; private set; }
        public int Connects { get; private set; }
        public int Folds { get; private set; }
        public int Cuts { get; private set; }
        /// <summary>Ch5: committed SCALEs and mirror turns (M4: both count as moves; alignments do not).</summary>
        public int Scales { get; private set; }
        public int MirrorTurns { get; private set; }
        public int Traversals { get; private set; }
        /// <summary>Counted moves (par, best moves): rotate, connect, fold, cut, scale, mirror turn.</summary>
        public int Moves => Rotations + Connects + Folds + Cuts + Scales + MirrorTurns;

        public int UndoDepth => m_Undo.Count;
        /// <summary>Successful undos in this level, including attempts before Reset Puzzle.</summary>
        public int UndoCount { get; private set; }
        public bool CanUndo => State == PuzzleState.Playing && !ResetPending && UndoDepth > 0 && CanResetNow()
            && (rotation == null || rotation.Mode == RotateMode.Idle)
            && (m_Scale == null || m_Scale.Mode == RoomScaleMode.Idle)
            && (connect == null || connect.Mode == ConnectMode.Idle)
            && (m_Fold == null || m_Fold.Mode == FoldMode.Idle);
        public event Action Undone;
        internal event Action UndoRejected;
        public string LastUndoKind { get; private set; }

        public event Action<PuzzleState> StateChanged;
        public event Action<GoalZone> Completed;
        /// <summary>Raised on the black frame once everything is back at the start (whole-level reset only).</summary>
        public event Action PuzzleReset;

        /// <summary>
        /// Ch4 §2: raised on the black frame once a zone reset has been applied (zone id). A zone reset does NOT raise
        /// <see cref="PuzzleReset"/>: that event means "the whole level is back at its start" (ResetCount, the playtest
        /// <c>reset</c> line, completion statistics), which a zone reset is not. Listeners that only need "the world
        /// jumped, drop transient state" subscribe to both (StuckDetector, SpatialFeedbackAudio, ExteriorBounds).
        /// </summary>
        public event Action<string> ZoneReset;
        /// <summary>
        /// Post-game (user 2026-11-29): the player left the chapter-complete screen with "return to the hall": the world
        /// kept as it was, the player on this checkpoint (id).
        /// </summary>
        public event Action<string> ReturnedToExplore;
        /// <summary>
        /// Ch6: raised after the player was put on a checkpoint without a door (act switch, checkpoint load at level start,
        /// zone reset, post-game return). Listeners that track "the player arrived in this room through a door" drop that
        /// state here (ExteriorBounds: otherwise the act switch out of the gate steps snapped the player back to them).
        /// </summary>
        public event Action PlayerPlaced;

        /// <summary>Ch4: the level has zones (reset key and pause menu reset the current zone; restart is separate).</summary>
        public bool HasZones => graph != null && graph.Graph != null && graph.Graph.HasZones;
        /// <summary>Ch4: zone resets applied in this level (not counted in <see cref="ResetCount"/>).</summary>
        public int ZoneResetCount { get; private set; }
        /// <summary>Ch4: the zone of the last applied zone reset (tests).</summary>
        public string LastZoneReset { get; private set; }
        /// <summary>Ch4: the zone a queued zone reset will restore; null for a whole-level reset or nothing queued.</summary>
        public string PendingZone => m_ResetPending ? m_ResetZone : null;

        readonly List<GoalZone> m_Goals = new List<GoalZone>();
        RoomGraph.Snapshot m_Initial;
        /// <summary>Ch6 phase 2 §1.3.1: the level-start graph (m_Initial becomes the current act's start).</summary>
        RoomGraph.Snapshot m_LevelInitial;
        ActDirector m_Acts;
        int m_ActSwitchTo = -1;
        string m_ActSwitchVia;
        bool m_LongFade;

        /// <summary>Ch6 phase 2 §1: the level's act director (null without acts).</summary>
        public ActDirector Acts => m_Acts;
        /// <summary>Ch6 phase 2 §1.3: act switches applied so far (tests).</summary>
        public int ActSwitchCount { get; private set; }

        /// <summary>The black fade of the reset now running (an act switch fades longer, §1.3).</summary>
        float ResetFade => m_LongFade
            ? (ComfortSettings.Rotation == RotationComfort.ReducedMotion ? ActDirector.ReducedFadeSeconds : ActDirector.FadeSeconds)
            : resetFadeDuration;
        PlayerRespawn m_Respawn;
        PlayerCamera m_Camera;
        bool m_ResetPending;
        bool m_ResetApplied;
        float m_Elapsed;
        float m_FadeInDuration, m_FadeInLeft;
        float m_FadeOutDuration, m_FadeOutLeft, m_FadeThroughIn;
        readonly UndoHistory m_Undo = new UndoHistory();
        UndoHistory.RestorePoint m_RotationPoint, m_UndoPoint;
        RoomShell m_RotationRoom;
        bool m_UndoPending;
        bool m_ResetUndoable;

        /// <summary>The last applied Reset (whole or zone) pushed a restore point: one Undo brings the world back.</summary>
        public bool LastResetUndoable { get; private set; }
        /// <summary>The newest Undo step is a Reset (HUD / pause menu wording).</summary>
        public bool UndoWouldRevertReset => m_Undo.Count > 0 && m_Undo.PeekKind() is "reset" or "resetZone";
        // Ch4: zone data (only parsed for levels with zones) and the queued zone reset (null = whole level).
        LevelLayout m_Layout;
        CheckpointDirector m_Checkpoints;
        ChapterOutroDirector m_Outro;

        /// <summary>The chapter outro (camera move before the chapter-complete screen); null before Start.</summary>
        public ChapterOutroDirector Outro => m_Outro;
        string m_ResetZone;

        /// <summary>
        /// Level arrived from black (level-to-level flow, SYS-01): start fully faded and fade in over
        /// <paramref name="seconds"/>. The player can already move while it clears.
        /// </summary>
        public void FadeIn(float seconds)
        {
            m_FadeInDuration = m_FadeInLeft = Mathf.Max(0.01f, seconds);
            FadeAlpha = 1f;
        }

        /// <summary>
        /// Fade to black over <paramref name="outSeconds"/>, then back in over <paramref name="inSeconds"/> (a
        /// comfort-safe scene change with no one-frame cut; used by the chapter 5 dome reveal in reduced motion).
        /// </summary>
        public void FadeThrough(float outSeconds, float inSeconds)
        {
            m_FadeOutDuration = m_FadeOutLeft = Mathf.Max(0.01f, outSeconds);
            m_FadeThroughIn = inSeconds;
            m_FadeInLeft = 0f;
        }

        public bool FadingIn => m_FadeInLeft > 0f;

        /// <summary>The first half of <see cref="FadeThrough"/> (the screen is not black yet).</summary>
        public bool FadingOut => m_FadeOutLeft > 0f;

        void Start()
        {
            NightFinaleShow.Clear(); // a new level: no show from the last one holds
            if (graph == null) graph = FindAnyObjectByType<RoomGraphManager>();
            if (player == null) player = FindAnyObjectByType<PlayerMotor>();
            if (rotation == null) rotation = FindAnyObjectByType<RoomRotationController>();
            m_Scale = FindAnyObjectByType<RoomScaleController>();
            if (connect == null) connect = FindAnyObjectByType<ConnectController>();
            m_Fold = FindAnyObjectByType<FoldController>();
            m_Cut = FindAnyObjectByType<CutInteraction>();
            m_Mirrors = MirrorSystem.Find();
            m_Steam = SteamSystem.Find(); // Ch6 §1 (levels with ice only)
            m_Footprints = FootprintSystem.Find(); // Ch6 P2 §6 (levels with footprints only)
            m_Shoji = ShojiSystem.Find(); // Ch6 P2 §7 (levels with lamps / shoji only)
            m_Carry = CarrySystem.Find(); // Ch7 carry (levels with items / item slots only)
            m_Platforms = PlatformSystem.Find(); // Ch6 P2 §8.0 (levels with platforms only)
            m_Snow = SnowSystem.Find(); // Ch6 P2 §8 (levels with snow only)
            m_Water = WaterSystem.Find(); // Ch6 P2 §9 (levels with pools only)
            m_Anamorph = AnamorphSystem.Find();
            if (traversal == null) traversal = FindAnyObjectByType<DoorTraversalController>();
            if (ending == null) ending = FindAnyObjectByType<EndingDirector>();
            m_Respawn = player.GetComponent<PlayerRespawn>();
            m_Camera = player.GetComponentInChildren<PlayerCamera>();
            // Ch5 night (P2): the level time, stars and night goal, runtime only and only in levels with sun.night.
            if (graph.Layout != null && graph.Layout.HasNight)
            {
                m_Night = GetComponent<NightDirector>();
                if (m_Night == null) m_Night = gameObject.AddComponent<NightDirector>();
                m_Night.Init(this, graph, player, traversal);
                // Ch5 flow hints (user 2026-11-29): the hall's lock ticks + crypt-door crescent, the east wing's eclipse glyphs.
                if (GetComponent<NightLockMarkers>() == null) NightLockMarkers.Attach(gameObject, this, graph, player);
                if (GetComponent<EclipseGlyphs>() == null) EclipseGlyphs.Attach(gameObject, graph, graph.Layout.levelId);
                if (GetComponent<ReturnCue>() == null) ReturnCue.Attach(gameObject, this, graph); // E1 window, on the way back from the wing
                if (GetComponent<NightStarMap>() == null) NightStarMap.Attach(gameObject, graph); // hall: what the night stars open
                if (GetComponent<TimeDoorGlyphs>() == null) TimeDoorGlyphs.Attach(gameObject, graph); // playtest 2026-12-02: sun / moon beside the doors into the hall
            }
            if (graph.Layout != null && graph.Layout.levelId == "Level_C5_Monument"
                && GetComponent<MonumentMusicDirector>() == null)
                gameObject.AddComponent<MonumentMusicDirector>();
            if (graph.Layout != null && (graph.Layout.levelId == "Level_C6_SnowInn"
                || graph.Layout.levelId.StartsWith("Sandbox_SnowInn_", StringComparison.Ordinal))
                && GetComponent<SnowInnMusicDirector>() == null)
                gameObject.AddComponent<SnowInnMusicDirector>();
            if (graph.Layout != null && graph.Layout.levelId == "Level_C4_School")
            {
                if (GetComponent<SchoolMusicDirector>() == null) gameObject.AddComponent<SchoolMusicDirector>();
                if (GetComponent<SchoolBridgeCue>() == null) gameObject.AddComponent<SchoolBridgeCue>();
                if (GetComponent<SchoolMemoryTracker>() == null) gameObject.AddComponent<SchoolMemoryTracker>();
                if (GetComponent<SchoolShaftHubDirector>() == null) gameObject.AddComponent<SchoolShaftHubDirector>();
                if (GetComponent<SchoolLectureCubeCue>() == null) gameObject.AddComponent<SchoolLectureCubeCue>();
                if (GetComponent<SchoolCampusStarsDirector>() == null) gameObject.AddComponent<SchoolCampusStarsDirector>();
                SchoolDismissalBell.Attach(graph);
            }
            m_Goals.AddRange(FindObjectsByType<GoalZone>(FindObjectsSortMode.None));
            // Stuck hint (2026-11-14): judged at runtime from the live level, no scene data.
            if (GetComponent<StuckDetector>() == null) gameObject.AddComponent<StuckDetector>();
            // Mirror crank framing (c5-look3 r3): a one-off guided look when a crank with a guide row is grabbed.
            if (graph.Layout != null) MirrorCrankGuide.AttachAll(graph.Layout.levelId);
            // Chapter outro (2026-11-18): the camera move at a chapter's last goal, runtime only.
            m_Outro = GetComponent<ChapterOutroDirector>();
            if (m_Outro == null) m_Outro = gameObject.AddComponent<ChapterOutroDirector>();
            if (graph.Layout?.levelId == "Level_C5_Monument") m_Outro.PrepareMonumentPads();
            // Remote glimpse (ch6 review v1 §2-2): opt-in per level.
            if (graph.Layout != null && graph.Layout.remoteGlimpse && GetComponent<RemoteGlimpse>() == null)
                gameObject.AddComponent<RemoteGlimpse>();

            // Start runs before any Update, so this is the authored state: initial links, initial discovery only.
            m_Initial = graph.Graph.TakeSnapshot();
            graph.Connected += OnConnected;
            graph.Graph.FoldsChanged += OnFolded;
            graph.Graph.CutsChanged += OnCut;
            graph.Graph.ActionApplying += RecordAction;
            foreach (RoomShell room in graph.Rooms)
            {
                room.RotationStarting += RecordRotation;
                room.Rotated += CommitRotationPoint;
                // Ch5 §1.1.9: one SCALE = one undo step (the point is taken before the room changes size).
                room.ScaleStarting += RecordScale;
                room.ScaleCommitted += CommitRotationPoint;
                room.ScaleCommitted += OnScaled;
            }
            if (rotation != null) rotation.RotationCompleted += OnRotated;
            if (traversal != null) traversal.Traversed += OnTraversed;
            // Ch5 §1.1.9 / §3: one mirror turn = one undo step, recorded on the commit frame before the step changes.
            if (m_Mirrors != null)
            {
                m_Mirrors.TurnCommitting += OnMirrorCommitting;
                m_Mirrors.TurnCommitted += OnMirrorTurned;
            }
            if (graph.Graph.HasZones)
            {
                m_Layout = graph.Layout ?? LevelLayout.FromJson(graph.LevelJson.text);
                m_Checkpoints = FindAnyObjectByType<CheckpointDirector>();
            }
            // Ch6 phase 2 §1 / §3: acts and side quests, runtime only and only in levels that write them.
            if (m_Layout != null && m_Layout.HasActs)
            {
                m_LevelInitial = m_Initial;
                m_Acts = GetComponent<ActDirector>();
                if (m_Acts == null) m_Acts = gameObject.AddComponent<ActDirector>();
                m_Acts.Init(this, graph, player, traversal, m_Layout);
                m_Acts.EnterAct(0, null, 0f);
            }
            if (graph.Layout != null && graph.Layout.HasSideQuests && GetComponent<SideQuestDirector>() == null)
                gameObject.AddComponent<SideQuestDirector>().Init(this, graph, player, m_Layout ?? graph.Layout);
        }

        /// <summary>
        /// Ch6 phase 2 §1.3: start act <paramref name="index"/> (arrived through <paramref name="via"/>): the same flow as
        /// Reset (waits for a running rotation / transition), a longer black fade, and on the black frame the act start
        /// (<see cref="ApplyActStart"/>), the player on the act's start checkpoint, the history cleared and the checkpoint
        /// written. False (nothing queued) unless playing.
        /// </summary>
        public bool RequestActSwitch(int index, string via)
        {
            if (m_Acts == null || index <= 0 || index >= m_Layout.acts.Count) return false;
            if (State != PuzzleState.Playing) return false;
            RequestReset();
            m_ResetZone = null;
            m_ActSwitchTo = index;
            m_ActSwitchVia = via;
            return true;
        }

        /// <summary>
        /// Ch6 phase 2 §1.3.1: the start state of act <paramref name="index"/> (0 = the level itself): every shell in its
        /// initial pose, steam / footprints / lanterns / platforms / snow / figures / mirrors as the level starts, the act's
        /// doors (links, enabled, power pins, undiscovered, revealed), water (valves, locks, inlets, frozen pools), box
        /// poses and (Ch7 §5) item slots, platform stops and spot aims.
        /// That state becomes the one Reset, zone reset and checkpoints restore to. The player is not moved.
        /// </summary>
        internal void ApplyActStart(int index)
        {
            ActLayout act = index > 0 ? m_Layout.acts[index] : null;
            foreach (RoomShell room in graph.Rooms)
                if (room != null && !room.ResetPose())
                    Debug.LogWarning($"[PuzzleDirector] {room.RoomId} was mid-rotation and kept its pose.");
            m_Steam?.ResetAll();
            m_Footprints?.ResetAll();
            m_Shoji?.ResetAll();
            // Ch7 stage machinery §5: the act's item slots, platform stops and spot aims become the initial ones first,
            // so this reset (an item in hand included), Reset, zone reset, Undo and checkpoint loads all start from them.
            m_Carry?.ApplyAct(act);
            m_Carry?.ResetAll();
            foreach (FollowSpot spot in FollowSpot.All)
            {
                ActSpotLayout aim = act?.Spot(spot.Id);
                spot.SetActInitialAim(aim != null ? m_Layout.ActSpotAimIndex(aim) : (int?)null);
            }
            FollowSpot.RestoreAll(null); // Ch7 stage machinery §3: every spot at its initial aim
            m_Platforms?.ApplyAct(act);
            m_Platforms?.ResetAll();
            m_Snow?.ResetAll();
            graph.ApplyActDoors(act, m_Layout.ActConnections(index), m_LevelInitial);
            CueSystem.Find()?.ApplyAct(act, act != null && act.HasConnections ? act.connections : null);
            m_Water?.ApplyAct(act);
            m_Anamorph?.ResetAll();
            foreach (MovableBody body in MovableBody.All)
            {
                if (body == null) continue;
                ActBodyLayout pose = act?.Body(body.Id);
                RoomLayout room = pose != null ? m_Layout.Room(pose.roomId) : null;
                Vector3 position = room != null ? room.position + pose.position + Vector3.up * (body.Size * 0.5f) : Vector3.zero;
                body.SetActInitialPose(room == null, position, Quaternion.Euler(0f, pose?.yaw ?? 0f, 0f));
                body.ResetToInitial();
            }
            if (m_Mirrors != null) m_Mirrors.ApplyYaws(null);
            if (traversal != null) traversal.ResetState();
            Physics.SyncTransforms();
            graph.RecomputePowered();
            FindAnyObjectByType<LightBeamSystem>()?.Recompute(immediate: true);
            // Ch7 §8 (2026-12-09): an act starts like a full restart for latches (a night level has no acts): released,
            // then whatever is active in this act's start world latches again (the intermission's spot on the pit lintel).
            if (m_Night == null) ReleaseLatches();
            m_Initial = graph.Graph.TakeSnapshot();
        }

        /// <summary>
        /// Ch7 §8: a level that latches without a night (no <see cref="NightDirector"/>) releases its latches on a full
        /// restart and an act start, as <see cref="NightDirector.FinishRestart"/>: plates read now (not after their
        /// debounce), then every latch released; a source re-latches only if it is active in the start world.
        /// </summary>
        void ReleaseLatches()
        {
            if (graph.Latch == null) return;
            foreach (PressurePlate plate in FindObjectsByType<PressurePlate>(FindObjectsSortMode.None))
                if (plate != null) plate.ResyncImmediate();
            graph.ClearLatches();
        }

        /// <summary>The act switch on its black frame (§1.3).</summary>
        void ApplyActSwitch(int index, string via)
        {
            ApplyActStart(index);
            player.ExitStasis();
            CheckpointLayout start = m_Layout.ActStartCheckpoint(m_Layout.acts[index].id);
            PlaceAtCheckpoint(start);
            Physics.SyncTransforms();
            m_Undo.Clear();
            m_RotationPoint = m_UndoPoint = null;
            m_RotationRoom = null;
            LastResetUndoable = false;
            ActSwitchCount++;
            Debug.Log($"[PuzzleDirector] Act switch to {m_Layout.acts[index].id} via {via}");
            m_Acts.EnterAct(index, via, ElapsedSeconds);
            if (m_Checkpoints != null) m_Checkpoints.SaveActStart(start);
        }

        void OnDestroy()
        {
            if (graph != null)
            {
                graph.Connected -= OnConnected;
                graph.Graph.FoldsChanged -= OnFolded;
                graph.Graph.CutsChanged -= OnCut;
                graph.Graph.ActionApplying -= RecordAction;
                foreach (RoomShell room in graph.Rooms)
                    if (room != null)
                    {
                        room.RotationStarting -= RecordRotation;
                        room.Rotated -= CommitRotationPoint;
                        room.ScaleStarting -= RecordScale;
                        room.ScaleCommitted -= CommitRotationPoint;
                        room.ScaleCommitted -= OnScaled;
                    }
            }
            if (rotation != null) rotation.RotationCompleted -= OnRotated;
            if (traversal != null) traversal.Traversed -= OnTraversed;
            if (m_Mirrors != null)
            {
                m_Mirrors.TurnCommitting -= OnMirrorCommitting;
                m_Mirrors.TurnCommitted -= OnMirrorTurned;
            }
        }

        void OnMirrorCommitting(MirrorController _) => RecordAction("mirror");

        void OnConnected(ConnectResult _) => Connects++;
        void OnFolded(FoldResult _) => Folds++;
        void OnCut(string a, string b) => Cuts++;
        void OnRotated(RoomShell _) => Rotations++;
        void OnScaled(RoomShell _) => Scales++;
        void OnMirrorTurned(MirrorController _) => MirrorTurns++;
        void OnTraversed(string a, string b, TraversalResult r) => Traversals++;

        UndoHistory.RestorePoint Capture(string kind) => UndoHistory.RestorePoint.Capture(kind, graph, player, m_Camera,
            Counters);

        void RecordAction(string kind)
        {
            if (State == PuzzleState.Playing && !m_ResetPending) m_Undo.Push(Capture(kind));
        }

        /// <summary>
        /// Ch6 P2 §6.5: an Undo restore point for a world change that is not a counted move (ringing the footprint bell).
        /// Call it right before the change; ignored outside play.
        /// </summary>
        public void PushRestorePoint(string kind) => RecordAction(kind);

        void RecordRotation(RoomShell room)
        {
            if (State != PuzzleState.Playing || m_ResetPending) return;
            m_RotationRoom = room;
            m_RotationPoint = Capture("rotate");
        }

        void RecordScale(RoomShell room)
        {
            if (State != PuzzleState.Playing || m_ResetPending) return;
            m_RotationRoom = room;
            m_RotationPoint = Capture("scale");
        }

        void CommitRotationPoint(RoomShell room)
        {
            if (room != m_RotationRoom || m_RotationPoint == null) return;
            // A Reset queued during the rotation keeps the history (Reset is undoable), so the rotation enters it too.
            if (State == PuzzleState.Playing) m_Undo.Push(m_RotationPoint);
            m_RotationPoint = null;
            m_RotationRoom = null;
        }

        /// <summary>Restores the newest committed action. A running rotation/traversal finishes before the fade.</summary>
        public void RequestUndo()
        {
            if (State != PuzzleState.Playing || ResetPending) return;
            if (UndoDepth == 0 && !(m_RotationRoom != null && m_RotationRoom.IsBusy))
            {
                feedbackAudio?.Play(SpatialCue.Reject);
                UndoRejected?.Invoke();
                return;
            }
            m_Cut?.CancelHold();
            m_UndoPending = true;
        }

        /// <summary>
        /// Reset Puzzle (key, pause menu, "play again"). Starts as soon as no rotation or door transition is running.
        /// Ignored while already resetting or fading out to the completion screen.
        /// During play a Reset is itself an Undo step: the history is kept and, on the black frame, a restore point of
        /// the whole pre-reset world is pushed (<see cref="UndoHistory.RestorePoint.CaptureReset"/>), so a mistaken
        /// Reset is one Undo away. "Play again" from the completion screen starts a fresh run (no history).
        /// </summary>
        public void RequestReset()
        {
            if (State == PuzzleState.Resetting || State == PuzzleState.Completing || State == PuzzleState.Ending) return;
            m_ReturnTo = null;
            m_Cut?.CancelHold();
            if (State != PuzzleState.Playing)
            {
                m_Undo.Clear();
                m_RotationPoint = null;
                m_RotationRoom = null;
            }
            m_UndoPoint = null;
            m_UndoPending = false;
            m_ResetPending = true;
            m_ResetZone = null;
        }

        /// <summary>
        /// Ch4 §2.1: reset only the player's current zone (<see cref="CheckpointDirector.CurrentZone"/>: the zone of the
        /// player's room, or the last one while in no room) to its level-start state; the player lands on the zone's
        /// first checkpoint. Same fade and wait-for-rotation/traversal flow as <see cref="RequestReset"/>. Discovery and
        /// puzzle time are kept. Without zones (or with no known zone) this is <see cref="RequestReset"/>; on the
        /// completion screen too ("play again"). Never downgrades a queued whole-level reset.
        /// </summary>
        public void RequestZoneReset()
        {
            string zone = m_Checkpoints != null ? m_Checkpoints.CurrentZone : null;
            if (!HasZones || zone == null || State == PuzzleState.Complete) { RequestReset(); return; }
            if (State == PuzzleState.Resetting || State == PuzzleState.Completing || State == PuzzleState.Ending) return;
            if (m_ResetPending && m_ResetZone == null) return;
            RequestReset();
            m_ResetZone = zone;
        }

        /// <summary>Ch4: the reset key / pause-menu reset: the current zone in levels with zones, else the whole level.</summary>
        public void RequestPlayerReset()
        {
            if (HasZones) RequestZoneReset();
            else RequestReset();
        }

        /// <summary>Ch4 §2.1 "restart level": today's whole-level reset plus clearing the checkpoint file.</summary>
        public void RequestRestart()
        {
            if (State == PuzzleState.Resetting || State == PuzzleState.Completing || State == PuzzleState.Ending) return;
            CheckpointStore.Clear(); // the CheckpointDirector forgets its last save on PuzzleReset
            Debug.Log("[PuzzleDirector] Restart level (checkpoint cleared)");
            RequestReset();
        }

        /// <summary>
        /// Post-game return point of this level (<see cref="PostGameReturn"/>): the checkpoint the chapter-complete screen's
        /// "return to the hall" puts the player on; null when the level has none.
        /// </summary>
        public CheckpointLayout ReturnCheckpoint
        {
            get
            {
                if (m_Layout == null) return null;
                string id = PostGameReturn.CheckpointFor(m_Layout.levelId);
                if (id == null) return null;
                foreach (ZoneLayout zone in m_Layout.zones)
                    foreach (CheckpointLayout checkpoint in zone.checkpoints)
                        if (checkpoint.id == id) return checkpoint;
                return null;
            }
        }

        /// <summary>
        /// The chapter-complete screen may offer "return to the hall": the level has a return point. Both endings offer it
        /// (user 2026-11-29: the night one too; the player comes back still at night, stars and latches kept).
        /// </summary>
        public bool CanReturnToExplore => State == PuzzleState.Complete && !m_ResetPending
                                          && ReturnCheckpoint != null;

        /// <summary>Returns to the hall so far (tests).</summary>
        public int ReturnCount { get; private set; }

        CheckpointLayout m_ReturnTo;

        /// <summary>
        /// Post-game (user 2026-11-29): leave the chapter-complete screen and keep exploring. Same fade as Reset, but on
        /// the black frame nothing in the world changes (rooms, links, figures, mirrors, boxes, time, stars, latches all
        /// stay); the outro gives the camera back and the player stands on <see cref="ReturnCheckpoint"/>. Ignored unless
        /// <see cref="CanReturnToExplore"/>.
        /// </summary>
        public void RequestReturnToExplore()
        {
            if (!CanReturnToExplore) return;
            CheckpointLayout checkpoint = ReturnCheckpoint;
            RequestReset();
            m_ReturnTo = checkpoint;
        }

        /// <summary>A reset or undo is queued; held interactions must not start before it is applied.</summary>
        public bool ResetPending => m_ResetPending || m_UndoPending;

        /// <summary>Ch5 night §4.6: the last completion was the night goal (cleared by the full restart).</summary>
        public bool NightEnding { get; private set; }
        /// <summary>The level's night director (null without a night).</summary>
        public NightDirector Night => m_Night;
        NightDirector m_Night;

        void Update()
        {
            switch (State)
            {
                case PuzzleState.Playing:
                    if (m_FadeOutLeft > 0f)
                    {
                        m_FadeOutLeft = Mathf.Max(0f, m_FadeOutLeft - Time.deltaTime);
                        FadeAlpha = Mathf.Max(FadeAlpha, 1f - m_FadeOutLeft / m_FadeOutDuration);
                        if (m_FadeOutLeft <= 0f) FadeIn(m_FadeThroughIn);
                    }
                    else if (m_FadeInLeft > 0f)
                    {
                        m_FadeInLeft = Mathf.Max(0f, m_FadeInLeft - Time.deltaTime);
                        FadeAlpha = m_FadeInLeft / m_FadeInDuration;
                    }
                    ElapsedSeconds += Time.deltaTime;
                    if (m_ResetPending && CanResetNow()) BeginReset(fromBlack: false);
                    else if (m_UndoPending && CanResetNow())
                    {
                        m_UndoPending = false;
                        if (m_Undo.TryPop(out m_UndoPoint)) BeginReset(fromBlack: false);
                    }
                    else CheckGoals();
                    break;
                case PuzzleState.Complete:
                    // c5-p0 P1-1: a staged outro with a coda dips to black again under the result band
                    if (m_Outro != null && m_Outro.IsPlaying && m_Outro.Shot != null) FadeAlpha = m_Outro.FadeAlpha;
                    if (m_ResetPending) BeginReset(fromBlack: true);
                    break;
                case PuzzleState.Resetting:
                    if (m_UndoPoint != null) ElapsedSeconds += Time.deltaTime;
                    AdvanceReset();
                    break;
                case PuzzleState.Completing:
                    if (FinaleWatch)
                    {
                        // Ch5 night finale: the show plays where the player solved it, seen through their own eyes
                        // (look free, movement frozen by PlayerInputController); then the outro / fade as usual.
                        FadeAlpha = 0f;
                        if (WaitingForFinaleShow()) break;
                        FinaleWatch = false;
                        m_Elapsed = 0f;
                        if (m_PendingOutro && m_Outro != null && player != null)
                        {
                            player.ClearInput();
                            m_Outro.Begin(player, m_PendingShot);
                        }
                        m_PendingOutro = false;
                        m_PendingShot = null;
                        break;
                    }
                    if (m_Outro != null && m_Outro.IsPlaying)
                    {
                        // Chapter outro: no black fade (a staged shot dips to black around its cut); the
                        // chapter-complete band comes up over the circling overview or the staged shot.
                        FadeAlpha = m_Outro.FadeAlpha;
                        if (m_Outro.MoveDone) SetState(PuzzleState.Complete);
                        break;
                    }
                    m_Elapsed += Time.deltaTime;
                    FadeAlpha = Mathf.Clamp01(m_Elapsed / CompleteFade);
                    if (m_Elapsed >= CompleteFade) SetState(PuzzleState.Complete);
                    break;
            }
        }

        /// <summary>Ch5 night finale: time spent waiting for <see cref="NightFinaleShow"/> in this completion.</summary>
        public float FinaleWaitSeconds { get; private set; }

        /// <summary>
        /// Ch5 night finale (lead 2026-11-30): the night goal was reached and a show holds <see cref="NightFinaleShow"/>:
        /// the player keeps their own camera (look free, no movement), the HUD stays hidden, and neither the chapter
        /// outro nor the black fade has started. Cleared on <see cref="NightFinaleShow.Release"/> or the time-out.
        /// </summary>
        public bool FinaleWatch { get; private set; }

        bool m_PendingOutro;
        StagedOutroShot m_PendingShot;

        /// <summary>Ch6 phase 2 §4: seconds of the walk-down ending's fade to the chapter-complete screen.</summary>
        public const float WalkOutroFadeSeconds = 2.5f;
        /// <summary>Ch6 phase 2 §4: the last completion went through a goal with <c>outro: "walk"</c>.</summary>
        public bool WalkOutro { get; private set; }
        /// <summary>
        /// Seconds of the black fade when the goal hands over to another scene (<c>goal.nextScene</c>, ch7 painted
        /// door 113 → night street): a short dip straight into the next scene's first-person landing.
        /// </summary>
        public const float SceneHandoffFadeSeconds = 0.45f;
        /// <summary>
        /// The last completion went through a goal with <c>nextScene</c>: the level is a doorway into another scene,
        /// not the chapter's end, so no chapter outro (the overview showed the opera's greybox shell, c7 playtest
        /// 2026-12-10) and only <see cref="SceneHandoffFadeSeconds"/> of black.
        /// </summary>
        public bool SceneHandoff { get; private set; }
        float CompleteFade => SceneHandoff ? SceneHandoffFadeSeconds : WalkOutro ? WalkOutroFadeSeconds : completeFadeDuration;

        /// <summary>
        /// The night ending's completion waits while a show holds <see cref="NightFinaleShow"/>, at most
        /// <see cref="NightFinaleShow.MaxSeconds"/>; other completions never wait.
        /// </summary>
        bool WaitingForFinaleShow()
        {
            if (!NightEnding || !NightFinaleShow.Busy) return false;
            FinaleWaitSeconds += Time.deltaTime;
            if (FinaleWaitSeconds < NightFinaleShow.MaxSeconds) return true;
            Debug.LogWarning($"[PuzzleDirector] Night finale show still holding after {NightFinaleShow.MaxSeconds:F0} s; showing the result");
            NightFinaleShow.Clear();
            return false;
        }

        bool CanResetNow()
        {
            bool rotating = (rotation != null && rotation.Mode == RotateMode.Rotating)
                || (m_Scale != null && m_Scale.Mode == RoomScaleMode.Scaling);
            bool transitioning = traversal != null && traversal.IsTransitioning;
            if (rotating || transitioning) return false;
            foreach (RoomShell room in graph.Rooms)
                if (room != null && room.IsBusy) return false;
            return true;
        }

        void CheckGoals()
        {
            if (player == null || player.InStasis || (traversal != null && traversal.IsTransitioning)) return;
            Vector3 feet = player.FeetPosition + player.Up * 0.05f;
            foreach (GoalZone goal in m_Goals)
            {
                if (goal == null || !goal.Contains(feet)) continue;
                if (m_Night != null && goal == m_Night.NightGoal && !m_Night.IsNight) continue; // §4.6: night only
                BeginComplete(goal);
                return;
            }
        }

        void BeginComplete(GoalZone goal)
        {
            m_FadeInLeft = 0f;
            m_FadeOutLeft = 0f;
            CompletionSeconds = ElapsedSeconds;
            CompletionCount++;
            WalkOutro = false;
            SceneHandoff = false;
            NightEnding = m_Night != null && goal == m_Night.NightGoal;
            if (NightEnding) GameProgress.Current.MarkC5NightEnding(); // §4.6 save flag
            m_Undo.Clear();
            m_RotationPoint = null;
            m_UndoPending = false;
            CancelModes();
            m_Elapsed = 0f;
            FinaleWaitSeconds = 0f;
            if (feedbackAudio != null) feedbackAudio.Play(SpatialCue.Complete);
            Debug.Log($"[PuzzleDirector] PuzzleComplete goal={goal.GoalId} time={CompletionSeconds:F1}s " +
                      $"rotations={Rotations} connects={Connects} folds={Folds} cuts={Cuts} scales={Scales} mirrors={MirrorTurns} " +
                      $"moves={Moves} traversals={Traversals} resets={ResetCount}");
            SetState(PuzzleState.Completing);
            m_PendingOutro = false;
            m_PendingShot = null;
            Completed?.Invoke(goal); // a night finale show holds NightFinaleShow from here
            FinaleWatch = NightEnding && NightFinaleShow.Busy;
            if (goal.IsEnding && ending != null)
            {
                // S10B: no fade to the completion screen; the ending sequence takes the camera from here.
                m_ResetPending = false;
                FadeAlpha = 0f;
                SetState(PuzzleState.Ending);
                ending.Begin();
            }
            else if (m_Outro != null && player != null)
            {
                LevelInfo info = LevelInfo.Find();
                // The level has one ordinary goal (the scene object's GoalId is its generated name, not goal.id);
                // the chapter 5 night goal is the only other one.
                WalkOutro = graph.Layout != null && graph.Layout.HasGoal && graph.Layout.goal.IsWalkOutro
                            && (m_Night == null || goal != m_Night.NightGoal);
                SceneHandoff = !WalkOutro && graph.Layout != null && graph.Layout.HasGoal
                               && !string.IsNullOrEmpty(graph.Layout.goal.nextScene)
                               && (m_Night == null || goal != m_Night.NightGoal);
                if (WalkOutro) Debug.Log("[PuzzleDirector] Walk-down outro: no overview, slow fade"); // Ch6 phase 2 §4
                else if (SceneHandoff)
                    Debug.Log($"[PuzzleDirector] Scene handoff to {graph.Layout.goal.nextScene}: no overview, short fade");
                else if (info != null && ChapterOutroDirector.ShouldPlay(info.LevelId, goal.IsEnding))
                {
                    player.ClearInput();
                    StagedOutroShot shot = StagedOutroShot.For(info.LevelId, m_Night != null && m_Night.IsNight);
                    if (FinaleWatch) { m_PendingOutro = true; m_PendingShot = shot; } // after the night finale show
                    else m_Outro.Begin(player, shot);
                }
            }
        }

        void BeginReset(bool fromBlack)
        {
            NightFinaleShow.Clear(); // leaving the completion (reset / return to explore): a show cannot hold any more
            FinaleWatch = false;
            m_PendingOutro = false;
            m_PendingShot = null;
            m_FadeInLeft = 0f;
            m_FadeOutLeft = 0f;
            m_ResetPending = false;
            m_ResetUndoable = State == PuzzleState.Playing && m_UndoPoint == null && m_ReturnTo == null;
            CancelModes();
            player.EnterStasis();
            if (feedbackAudio != null) feedbackAudio.Play(SpatialCue.Reset);
            m_ResetApplied = false;
            if (m_Outro != null && m_Outro.IsPlaying)
            {
                // From the outro's overview (not black): fade out first; ApplyReset gives the camera back.
                fromBlack = false;
            }
            // From the completion screen it is already black: restore at once and fade in.
            m_LongFade = m_ActSwitchTo >= 0;
            m_Elapsed = fromBlack ? ResetFade : 0f;
            SetState(PuzzleState.Resetting);
            AdvanceReset(0f);
        }

        void AdvanceReset() => AdvanceReset(Time.deltaTime);

        void AdvanceReset(float dt)
        {
            m_Elapsed += dt;
            if (!m_ResetApplied)
            {
                FadeAlpha = Mathf.Max(FadeAlpha, Mathf.Clamp01(m_Elapsed / ResetFade));
                if (m_Elapsed >= ResetFade) ApplyReset();
                return;
            }
            FadeAlpha = 1f - Mathf.Clamp01((m_Elapsed - ResetFade) / ResetFade);
            if (m_Elapsed >= 2f * ResetFade)
            {
                FadeAlpha = 0f;
                m_LongFade = false;
                m_UndoPoint = null;
                SetState(PuzzleState.Playing);
            }
        }

        /// <summary>On the black frame: shells, graph, door state and player back to the level start in one update.</summary>
        void ApplyReset()
        {
            FadeAlpha = 1f;
            if (m_Outro != null) m_Outro.Stop();
            if (m_ReturnTo != null)
            {
                CheckpointLayout checkpoint = m_ReturnTo;
                m_ReturnTo = null;
                ApplyReturn(checkpoint);
                m_ResetApplied = true;
                return;
            }
            if (m_ActSwitchTo >= 0)
            {
                int to = m_ActSwitchTo;
                m_ActSwitchTo = -1;
                m_ResetUndoable = false;
                ApplyActSwitch(to, m_ActSwitchVia);
                m_ResetApplied = true;
                return;
            }
            // Reset is undoable (during play): the pre-reset world goes onto the history before anything changes.
            LastResetUndoable = m_UndoPoint == null && m_ResetUndoable;
            if (LastResetUndoable)
                m_Undo.Push(UndoHistory.RestorePoint.CaptureReset(m_ResetZone == null, ElapsedSeconds, graph, player,
                    m_Camera, Counters));
            m_ResetUndoable = false;
            if (m_UndoPoint == null && m_ResetZone != null)
            {
                string zone = m_ResetZone;
                m_ResetZone = null;
                ApplyZoneReset(zone);
                m_ResetApplied = true;
                return;
            }
            if (m_UndoPoint != null)
            {
                foreach (var pair in m_UndoPoint.Rooms)
                    if (pair.Key != null) pair.Key.RestoreSnapshot(pair.Value);
            }
            else
                foreach (RoomShell room in graph.Rooms)
                    if (room != null && !room.ResetPose())
                        Debug.LogWarning($"[PuzzleDirector] {room.RoomId} was mid-rotation and kept its pose.");
            graph.RestoreSnapshot(m_UndoPoint != null ? m_UndoPoint.Graph : m_Initial);
            // Ch6 §1.5: Reset refreezes every block; Undo restores the melted set of its point (before the boxes, so a box
            // that sat on a block lands back on solid ice).
            if (m_Steam != null)
            {
                if (m_UndoPoint != null) m_Steam.RestoreState(m_UndoPoint.Steam);
                else m_Steam.ResetAll();
            }
            // Ch6 P2 §6.5: Reset clears every trail (the ghost lets go); Undo puts back the trails of its point.
            if (m_Footprints != null)
            {
                if (m_UndoPoint != null) m_Footprints.RestoreState(m_UndoPoint.Footprints);
                else m_Footprints.ResetAll();
            }
            // Ch6 P2 §7.5: Reset puts every lantern back where the level starts it; Undo where the point had it.
            if (m_Shoji != null)
            {
                if (m_UndoPoint != null) m_Shoji.RestoreState(m_UndoPoint.Lamps);
                else m_Shoji.ResetAll();
            }
            // Ch7 carry §6: Reset puts every item back in its level-start slot (locks released); Undo where the point had it.
            if (m_Carry != null)
            {
                if (m_UndoPoint != null) m_Carry.RestoreState(m_UndoPoint.Items);
                else m_Carry.ResetAll();
            }
            if (FollowSpot.All.Count > 0) FollowSpot.RestoreAll(m_UndoPoint?.Spots); // Ch7 §3: Reset = initial aims
            // Ch6 P2 §8.0.8 / §8.6: platforms snap to the stop of the point (Reset: their initial stop), buckets to its snow
            // (Reset: empty); before the boxes, so a box restored onto a platform lands on it.
            if (m_Platforms != null)
            {
                if (m_UndoPoint != null) m_Platforms.RestoreState(m_UndoPoint.Platforms);
                else m_Platforms.ResetAll();
            }
            if (m_Snow != null)
            {
                if (m_UndoPoint != null) m_Snow.RestoreState(m_UndoPoint.Snow);
                else m_Snow.ResetAll();
            }
            // Ch6 P2 §9.6: the water (and the films it drowns) before the boxes, so a restored box meets the restored level.
            if (m_Water != null)
            {
                if (m_UndoPoint != null) m_Water.RestoreState(m_UndoPoint.Water);
                else m_Water.ResetAll();
            }
            // Ch5 §2.1.3: Reset makes every figure unreal again; an Undo keeps them (revealing is not an undoable step) and
            // only re-reveals their sockets in the restored graph.
            if (m_Anamorph != null)
            {
                if (m_UndoPoint != null && m_UndoPoint.RealFigures != null) m_Anamorph.ApplyRealFigures(m_UndoPoint.RealFigures); // undoing a Reset
                else if (m_UndoPoint != null) m_Anamorph.SyncGraph();
                else m_Anamorph.ResetAll();
            }
            // Ch5 night §1.4: the whole-level reset ("restart the level") is Day with no stars and no latches; Undo keeps
            // the time (§1.3).
            if (m_Night != null && m_UndoPoint == null)
            {
                m_Night.BeginRestart();
                NightEnding = false;
            }
            if (m_UndoPoint != null)
            {
                foreach (var pair in m_UndoPoint.Bodies)
                    if (pair.Key != null) pair.Key.RestoreSnapshot(pair.Value);
            }
            else
                foreach (MovableBody body in MovableBody.All)
                    if (body != null) body.ResetToInitial();
            // Ch5 §3: mirror steps after the boxes (box shadows are recomputed with the new step).
            if (m_Mirrors != null) m_Mirrors.ApplyYaws(m_UndoPoint?.MirrorYaws);
            if (m_UndoPoint != null && m_UndoPoint.IsReset) RestoreResetOnlyState(m_UndoPoint);
            if (traversal != null) traversal.ResetState();
            player.ExitStasis();
            if (m_UndoPoint != null)
            {
                player.GetComponent<PlayerGravity>().SetDown(m_UndoPoint.GravityDown);
                player.Place(m_UndoPoint.PlayerPosition, m_UndoPoint.PlayerRotation, Vector3.zero);
                player.ClearInput();
                if (m_Camera != null) m_Camera.SetPitch(m_UndoPoint.Pitch);
            }
            else if (m_Acts != null && m_Acts.Current > 0)
                PlaceAtCheckpoint(m_Layout.ActStartCheckpoint(m_Acts.CurrentId)); // Ch6 phase 2 §1.3: restart = this act's start
            else
            {
                m_Respawn.Respawn();
                if (m_Camera != null) m_Camera.SetPitch(0f);
            }
            Physics.SyncTransforms();

            // Ch5 night §1.4 / §10 rule C: a full restart of a night level reads the plates now (not after their debounce), so a plate
            // whose box went home is up before the latches are released below.
            if (m_Night != null && m_UndoPoint == null)
                foreach (PressurePlate plate in FindObjectsByType<PressurePlate>(FindObjectsSortMode.None))
                    if (plate != null) plate.ResyncImmediate();
            FindAnyObjectByType<LightBeamSystem>()?.Recompute(immediate: true);
            if (m_Night != null && m_UndoPoint == null) m_Night.FinishRestart();
            else if (m_UndoPoint == null) ReleaseLatches(); // Ch7 §8: a full restart releases latches without a night too

            m_ResetApplied = true;
            if (m_UndoPoint != null)
            {
                RestoreCounters(m_UndoPoint.Counters);
                // Undoing a whole reset: the time played before it comes back on top of the time since.
                if (m_UndoPoint.FullReset) ElapsedSeconds += m_UndoPoint.ElapsedSeconds;
                LastUndoKind = m_UndoPoint.Kind;
                UndoCount++;
                Undone?.Invoke();
                return;
            }
            ResetCount++;
            ElapsedSeconds = 0f;
            RestoreCounters(default);
            Debug.Log($"[PuzzleDirector] Reset Puzzle #{ResetCount}");
            PuzzleReset?.Invoke();
        }

        /// <summary>
        /// Undoing a Reset: the state a reset changes that ordinary Undo points do not carry — night time / stars /
        /// latches, and (whole reset) campus stars and visited rooms. Figures are restored with the graph above.
        /// </summary>
        void RestoreResetOnlyState(UndoHistory.RestorePoint point)
        {
            if (m_Night != null && point.Night != null) m_Night.Apply(point.Night);
            else if (m_Night == null && point.Latched != null) graph.RestoreLatches(point.Latched); // Ch7 §8
            if (point.SchoolBellRung.HasValue) FindAnyObjectByType<SchoolDismissalBell>()?.ApplySaved(point.SchoolBellRung.Value);
            if (point.SchoolStars != null) FindAnyObjectByType<SchoolCampusStarsDirector>()?.ApplySaved(point.SchoolStars);
            if (point.VisitedRooms != null) FindAnyObjectByType<RoomVisitLog>()?.Restore(point.VisitedRooms);
        }

        /// <summary>
        /// Ch4 §2.1 on the black frame, in Reset's order: the zone's rotatable rooms to their initial pose, the zone's
        /// sockets to the level-start links / folds / cuts / power, boxes whose home is the zone to their authored pose
        /// (wherever they are), traversal state cleared, the player on the zone's first checkpoint, physics synced, power
        /// and beams recomputed. Discovery, puzzle time and counters are kept; Undo was cleared by the request.
        /// </summary>
        void ApplyZoneReset(string zone)
        {
            foreach (RoomShell room in graph.Rooms)
                if (room != null && graph.ZoneOfRoom(room.RoomId) == zone && !room.ResetPose())
                    Debug.LogWarning($"[PuzzleDirector] {room.RoomId} was mid-rotation and kept its pose.");
            graph.ResetSockets(graph.Graph.SocketsInZone(zone), m_Initial);
            if (m_Anamorph != null) m_Anamorph.ResetZone(zone); // Ch5 §2.1.3: the zone's figures unreal again
            if (m_Steam != null) m_Steam.ResetZone(roomId => graph.ZoneOfRoom(roomId) == zone); // Ch6 §1.4: the zone's ice
            if (m_Footprints != null) m_Footprints.ResetZone(roomId => graph.ZoneOfRoom(roomId) == zone); // Ch6 P2 §6.5
            if (m_Shoji != null) m_Shoji.ResetZone(roomId => graph.ZoneOfRoom(roomId) == zone); // Ch6 P2 §7.5: lanterns whose home is here
            if (m_Carry != null) m_Carry.ResetZone(roomId => graph.ZoneOfRoom(roomId) == zone); // Ch7 carry §6: items whose home slot is here
            FollowSpot.RestoreAll(null, s => s.GetComponentInParent<RoomShell>() is RoomShell r && graph.ZoneOfRoom(r.RoomId) == zone);
            if (m_Platforms != null) m_Platforms.ResetZone(roomId => graph.ZoneOfRoom(roomId) == zone); // Ch6 P2 §8.0.8
            if (m_Snow != null) m_Snow.ResetZone(roomId => graph.ZoneOfRoom(roomId) == zone); // Ch6 P2 §8.6
            if (m_Water != null) m_Water.ResetZone(roomId => graph.ZoneOfRoom(roomId) == zone); // Ch6 P2 §9.6
            foreach (MovableBody body in MovableBody.All)
                if (body != null && body.HomeRoom != null && graph.ZoneOfRoom(body.HomeRoom.RoomId) == zone)
                    body.ResetToInitial();
            if (m_Mirrors != null) m_Mirrors.ApplyYaws(null, roomId => graph.ZoneOfRoom(roomId) == zone);
            if (traversal != null) traversal.ResetState();
            player.ExitStasis();
            PlaceAtCheckpoint(ZoneLanding(zone));
            Physics.SyncTransforms();
            graph.RecomputePowered();
            FindAnyObjectByType<LightBeamSystem>()?.Recompute(immediate: true);

            ZoneResetCount++;
            LastZoneReset = zone;
            Debug.Log($"[PuzzleDirector] Zone reset {zone} #{ZoneResetCount}");
            ZoneReset?.Invoke(zone);
        }

        /// <summary>
        /// The zone-reset landing spot: the zone's first checkpoint (Ch6 phase 2 §1.4: its first one valid in the current
        /// act), or null (level spawn).
        /// </summary>
        internal CheckpointLayout ZoneLanding(string zone)
        {
            ZoneLayout layout = m_Layout?.Zone(zone);
            if (layout?.checkpoints == null || layout.checkpoints.Count == 0) return null;
            if (m_Acts == null) return layout.checkpoints[0];
            return m_Layout.FirstCheckpoint(zone, m_Acts.CurrentId) ?? layout.checkpoints[0];
        }

        /// <summary>
        /// Post-game return on the black frame: only the player moves (onto <paramref name="checkpoint"/>); traversal
        /// state cleared, physics synced, power and beams recomputed. Puzzle time, counters and the world are kept, except
        /// a scalable room the player could no longer get back into (Issue #78, <see cref="RelaxStrandedScales"/>).
        /// </summary>
        void ApplyReturn(CheckpointLayout checkpoint)
        {
            if (traversal != null) traversal.ResetState();
            player.ExitStasis();
            PlaceAtCheckpoint(checkpoint);
            Physics.SyncTransforms();
            graph.RecomputePowered();
            RelaxStrandedScales(checkpoint);
            FindAnyObjectByType<LightBeamSystem>()?.Recompute(immediate: true);
            ReturnCount++;
            Debug.Log($"[PuzzleDirector] Return to explore #{ReturnCount} checkpoint={checkpoint.id}");
            PlaytestLog.Emit($"{PlaytestLog.Prefix} return_to_explore level={m_Layout?.levelId} checkpoint={checkpoint.id}");
            ReturnedToExplore?.Invoke(checkpoint.id);
        }

        /// <summary>Scalable rooms put back to their initial level by the last checkpoint placement (tests).</summary>
        public int LastRelaxedScales { get; private set; }

        /// <summary>
        /// Issue #78 (playtest 2026-12-02): the player was just put on <paramref name="checkpoint"/> (post-game return,
        /// checkpoint load) while the world kept its scales. A scalable room the player can no longer get into and cannot
        /// fix from outside (<see cref="RoomGraph.IsStrandedByScale"/>: ch5 N4 left at ×2 behind the fixed-size N3) goes
        /// back to its initial level, unless the player or a box is inside it. Rooms the player can still reach or match
        /// from a scalable neighbour (E3 behind E2) keep their level. Repeats until nothing changes; power recomputed after.
        /// </summary>
        int RelaxStrandedScales(CheckpointLayout checkpoint)
        {
            LastRelaxedScales = 0;
            if (checkpoint == null || graph == null || graph.Graph == null) return 0;
            for (bool again = true; again;)
            {
                again = false;
                HashSet<string> reachable = graph.Graph.ReachableRooms(checkpoint.roomId);
                foreach (RoomShell room in graph.Rooms)
                {
                    if (room == null || !room.IsScalable || room.IsBusy || room.CurrentScale == room.InitialScale) continue;
                    if (!graph.Graph.IsStrandedByScale(room.RoomId, reachable, RoomScaleMath.Factor(room.InitialScale)))
                        continue;
                    if (HoldsPlayerOrBody(room)) continue;
                    ScaleLevel from = room.CurrentScale;
                    room.PlaceSavedScale(room.InitialScale);
                    LastRelaxedScales++;
                    again = true;
                    Debug.Log($"[PuzzleDirector] {room.RoomId} stranded at {from}: back to {room.InitialScale} (Issue #78)");
                    PlaytestLog.Emit($"{PlaytestLog.Prefix} scale_relax level={m_Layout?.levelId} room={room.RoomId} " +
                                     $"from={from} to={room.InitialScale} checkpoint={checkpoint.id}");
                    break;
                }
            }
            if (LastRelaxedScales > 0)
            {
                Physics.SyncTransforms();
                graph.RecomputePowered();
            }
            return LastRelaxedScales;
        }

        bool HoldsPlayerOrBody(RoomShell room)
        {
            if (player != null && room.Contains(player.transform.position, 0.5f)) return true;
            foreach (MovableBody body in MovableBody.All)
                if (body != null && (body.Room == room || room.Contains(body.transform.position, 0.5f))) return true;
            return false;
        }

        /// <summary>Feet on a checkpoint's spawn (room-local → world; checkpoint rooms never rotate), gravity −Y, pitch 0.</summary>
        internal void PlaceAtCheckpoint(CheckpointLayout checkpoint)
        {
            if (checkpoint == null) { m_Respawn.Respawn(); if (m_Camera != null) m_Camera.SetPitch(0f); return; }
            RoomLayout room = m_Layout.rooms.Find(r => r.roomId == checkpoint.roomId);
            Vector3 feet = room.position + checkpoint.spawn;
            player.GetComponent<PlayerGravity>().SetDown(Vector3.down);
            player.Teleport(feet, Quaternion.Euler(0f, checkpoint.yaw, 0f));
            player.ClearInput();
            if (m_Camera != null) m_Camera.SetPitch(0f);
            PlayerPlaced?.Invoke();
        }

        /// <summary>
        /// Ch4 §1.1 checkpoint load at level start (called by <see cref="CheckpointDirector"/> after this director's
        /// Start took the initial snapshot): in Reset's order — shells → graph → boxes (<see cref="WorldSnapshot.Apply"/>)
        /// → traversal state → player on <paramref name="checkpoint"/> → <see cref="Physics.SyncTransforms"/> → power
        /// and beams recomputed at once. Undo history cleared; puzzle time and counters restored from the snapshot.
        /// Throws (and changes nothing) when the snapshot does not fit this level.
        /// </summary>
        internal void RestoreCheckpoint(WorldSnapshot snapshot, CheckpointLayout checkpoint)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            if (checkpoint == null) throw new ArgumentNullException(nameof(checkpoint));
            if (m_Layout != null) snapshot.ValidateMechanics(m_Layout); // Ch5 v2 lists: throws before anything changes
            // Ch6 phase 2 §1.3: the saved act's start first (it is the base every saved state is relative to).
            if (m_Acts != null)
            {
                int act = m_Layout.ActIndex(snapshot.act);
                if (act < 0) throw new FormatException($"unknown act '{snapshot.act}'");
                if (!LevelLayout.CheckpointInAct(checkpoint, m_Layout.acts[act].id))
                    throw new FormatException($"checkpoint '{checkpoint.id}' is not valid in act '{snapshot.act}'");
                ApplyActStart(act);
                m_Acts.EnterAct(act, null, snapshot.elapsedSeconds);
            }
            else if (!string.IsNullOrEmpty(snapshot.act))
                throw new FormatException($"the save names act '{snapshot.act}' but the level has no acts");
            snapshot.Apply(graph, MovableBody.All, m_Initial);
            if (m_Steam != null) m_Steam.ApplyMelted(snapshot.melted); // Ch6 §1.4 (v4); boxes keep their saved poses
            if (m_Footprints != null) m_Footprints.ApplySaved(snapshot.footprints); // Ch6 P2 §6.5
            if (m_Shoji != null) m_Shoji.ApplySaved(snapshot.lamps); // Ch6 P2 §7.5 (older files: level start)
            if (m_Carry != null) m_Carry.ApplySaved(snapshot.items); // Ch7 carry §4 (older files: level start)
            if (FollowSpot.All.Count > 0) FollowSpot.RestoreAll(snapshot.SpotAims()); // Ch7 §3 (older files: initial aims)
            if (m_Platforms != null) m_Platforms.ApplySaved(snapshot.platforms); // Ch6 P2 §8.0.8 (older files: initial stops)
            if (m_Snow != null) m_Snow.ApplySaved(snapshot.snowBuckets); // Ch6 P2 §8.6 (older files: empty)
            if (m_Water != null) m_Water.ApplySaved(snapshot.poolValves, snapshot.poolInlets); // Ch6 P2 §9.6 (older files: level start)
            if (m_Mirrors != null) m_Mirrors.ApplyYaws(snapshot.MirrorYaws(m_Layout));
            if (m_Anamorph != null) m_Anamorph.ApplyRealFigures(snapshot.figures); // Ch5 §2.3 (v2): graph follows the figures
            if (m_Night != null) m_Night.Apply(snapshot); // Ch5 night §4.8: time, stars, latches restored (not a switch)
            FindAnyObjectByType<SchoolCampusStarsDirector>()?.ApplySaved(snapshot.schoolStars);
            FindAnyObjectByType<SchoolDismissalBell>()?.ApplySaved(snapshot.schoolBellRung);
            if (traversal != null) traversal.ResetState();
            player.ExitStasis();
            PlaceAtCheckpoint(checkpoint);
            Physics.SyncTransforms();
            graph.RecomputePowered();
            RelaxStrandedScales(checkpoint);
            FindAnyObjectByType<LightBeamSystem>()?.Recompute(immediate: true);
            // Ch7 §8: latches without a night, after the beams (sources read the saved world): the saved ones plus
            // whatever is active now; older saves without the list latch only what is active now
            if (m_Night == null) graph.RestoreLatches(snapshot.latched);
            m_Undo.Clear();
            m_RotationPoint = m_UndoPoint = null;
            m_RotationRoom = null;
            ElapsedSeconds = Mathf.Max(0f, snapshot.elapsedSeconds);
            RestoreCounters(new UndoHistory.ActionCounters(snapshot.rotations, snapshot.connects, snapshot.folds,
                snapshot.cuts, snapshot.traversals, snapshot.scaleMoves, snapshot.mirrorTurns));
        }

        /// <summary>Puzzle time and counters, for a checkpoint save.</summary>
        internal UndoHistory.ActionCounters Counters =>
            new UndoHistory.ActionCounters(Rotations, Connects, Folds, Cuts, Traversals, Scales, MirrorTurns);

        void RestoreCounters(UndoHistory.ActionCounters counters)
        {
            Rotations = counters.Rotations; Connects = counters.Connects; Folds = counters.Folds;
            Cuts = counters.Cuts; Traversals = counters.Traversals;
            Scales = counters.Scales; MirrorTurns = counters.MirrorTurns;
        }

        void CancelModes()
        {
            if (rotation != null && rotation.Mode == RotateMode.Preview) rotation.Cancel();
            if (m_Scale != null && m_Scale.Mode == RoomScaleMode.Preview) m_Scale.Cancel();
            if (connect != null && connect.Mode != ConnectMode.Idle) connect.Exit();
            if (m_Fold != null) m_Fold.ResetState();
            m_Cut?.CancelHold();
            if (m_Mirrors != null) m_Mirrors.CancelTurns();
        }

        void SetState(PuzzleState state)
        {
            if (State == state) return;
            State = state;
            StateChanged?.Invoke(state);
        }
    }
}
