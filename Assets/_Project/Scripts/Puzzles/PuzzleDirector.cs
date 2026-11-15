using System;
using System.Collections.Generic;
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
        [SerializeField] ConnectController connect;
        FoldController m_Fold;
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
        public int Traversals { get; private set; }

        public int UndoDepth => m_Undo.Count;
        /// <summary>Successful undos in this level, including attempts before Reset Puzzle.</summary>
        public int UndoCount { get; private set; }
        public bool CanUndo => State == PuzzleState.Playing && !ResetPending && UndoDepth > 0 && CanResetNow()
            && (rotation == null || rotation.Mode == RotateMode.Idle)
            && (connect == null || connect.Mode == ConnectMode.Idle)
            && (m_Fold == null || m_Fold.Mode == FoldMode.Idle);
        public event Action Undone;
        internal event Action UndoRejected;
        internal string LastUndoKind { get; private set; }

        public event Action<PuzzleState> StateChanged;
        public event Action<GoalZone> Completed;
        /// <summary>Raised on the black frame once everything is back at the start.</summary>
        public event Action PuzzleReset;

        readonly List<GoalZone> m_Goals = new List<GoalZone>();
        RoomGraph.Snapshot m_Initial;
        PlayerRespawn m_Respawn;
        PlayerCamera m_Camera;
        bool m_ResetPending;
        bool m_ResetApplied;
        float m_Elapsed;
        float m_FadeInDuration, m_FadeInLeft;
        readonly UndoHistory m_Undo = new UndoHistory();
        UndoHistory.RestorePoint m_RotationPoint, m_UndoPoint;
        RoomShell m_RotationRoom;
        bool m_UndoPending;

        /// <summary>
        /// Level arrived from black (level-to-level flow, SYS-01): start fully faded and fade in over
        /// <paramref name="seconds"/>. The player can already move while it clears.
        /// </summary>
        public void FadeIn(float seconds)
        {
            m_FadeInDuration = m_FadeInLeft = Mathf.Max(0.01f, seconds);
            FadeAlpha = 1f;
        }

        public bool FadingIn => m_FadeInLeft > 0f;

        void Start()
        {
            if (graph == null) graph = FindAnyObjectByType<RoomGraphManager>();
            if (player == null) player = FindAnyObjectByType<PlayerMotor>();
            if (rotation == null) rotation = FindAnyObjectByType<RoomRotationController>();
            if (connect == null) connect = FindAnyObjectByType<ConnectController>();
            m_Fold = FindAnyObjectByType<FoldController>();
            m_Cut = FindAnyObjectByType<CutInteraction>();
            if (traversal == null) traversal = FindAnyObjectByType<DoorTraversalController>();
            if (ending == null) ending = FindAnyObjectByType<EndingDirector>();
            m_Respawn = player.GetComponent<PlayerRespawn>();
            m_Camera = player.GetComponentInChildren<PlayerCamera>();
            m_Goals.AddRange(FindObjectsByType<GoalZone>(FindObjectsSortMode.None));
            // Stuck hint (2026-11-14): judged at runtime from the live level, no scene data.
            if (GetComponent<StuckDetector>() == null) gameObject.AddComponent<StuckDetector>();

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
            }
            if (rotation != null) rotation.RotationCompleted += OnRotated;
            if (traversal != null) traversal.Traversed += OnTraversed;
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
                    }
            }
            if (rotation != null) rotation.RotationCompleted -= OnRotated;
            if (traversal != null) traversal.Traversed -= OnTraversed;
        }

        void OnConnected(ConnectResult _) => Connects++;
        void OnFolded(FoldResult _) => Folds++;
        void OnCut(string a, string b) => Cuts++;
        void OnRotated(RoomShell _) => Rotations++;
        void OnTraversed(string a, string b, TraversalResult r) => Traversals++;

        UndoHistory.RestorePoint Capture(string kind) => UndoHistory.RestorePoint.Capture(kind, graph, player, m_Camera,
            new UndoHistory.ActionCounters(Rotations, Connects, Folds, Cuts, Traversals));

        void RecordAction(string kind)
        {
            if (State == PuzzleState.Playing && !m_ResetPending) m_Undo.Push(Capture(kind));
        }

        void RecordRotation(RoomShell room)
        {
            if (State != PuzzleState.Playing || m_ResetPending) return;
            m_RotationRoom = room;
            m_RotationPoint = Capture("rotate");
        }

        void CommitRotationPoint(RoomShell room)
        {
            if (room != m_RotationRoom || m_RotationPoint == null) return;
            if (State == PuzzleState.Playing && !m_ResetPending) m_Undo.Push(m_RotationPoint);
            m_RotationPoint = null;
            m_RotationRoom = null;
        }

        /// <summary>Restores the newest committed action. A running rotation/traversal finishes before the fade.</summary>
        public void RequestUndo()
        {
            if (State != PuzzleState.Playing || ResetPending) return;
            if (UndoDepth == 0 && !(m_RotationRoom != null && m_RotationRoom.ActiveTransaction != null))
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
        /// </summary>
        public void RequestReset()
        {
            if (State == PuzzleState.Resetting || State == PuzzleState.Completing || State == PuzzleState.Ending) return;
            m_Cut?.CancelHold();
            m_Undo.Clear();
            m_RotationPoint = m_UndoPoint = null;
            m_RotationRoom = null;
            m_UndoPending = false;
            m_ResetPending = true;
        }

        /// <summary>A reset or undo is queued; held interactions must not start before it is applied.</summary>
        public bool ResetPending => m_ResetPending || m_UndoPending;

        void Update()
        {
            switch (State)
            {
                case PuzzleState.Playing:
                    if (m_FadeInLeft > 0f)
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
                    if (m_ResetPending) BeginReset(fromBlack: true);
                    break;
                case PuzzleState.Resetting:
                    if (m_UndoPoint != null) ElapsedSeconds += Time.deltaTime;
                    AdvanceReset();
                    break;
                case PuzzleState.Completing:
                    m_Elapsed += Time.deltaTime;
                    FadeAlpha = Mathf.Clamp01(m_Elapsed / completeFadeDuration);
                    if (m_Elapsed >= completeFadeDuration) SetState(PuzzleState.Complete);
                    break;
            }
        }

        bool CanResetNow()
        {
            bool rotating = rotation != null && rotation.Mode == RotateMode.Rotating;
            bool transitioning = traversal != null && traversal.IsTransitioning;
            if (rotating || transitioning) return false;
            foreach (RoomShell room in graph.Rooms)
                if (room != null && room.ActiveTransaction != null && room.ActiveTransaction.IsOpen) return false;
            return true;
        }

        void CheckGoals()
        {
            if (player == null || player.InStasis || (traversal != null && traversal.IsTransitioning)) return;
            Vector3 feet = player.FeetPosition + player.Up * 0.05f;
            foreach (GoalZone goal in m_Goals)
            {
                if (goal == null || !goal.Contains(feet)) continue;
                BeginComplete(goal);
                return;
            }
        }

        void BeginComplete(GoalZone goal)
        {
            m_FadeInLeft = 0f;
            CompletionSeconds = ElapsedSeconds;
            CompletionCount++;
            m_Undo.Clear();
            m_RotationPoint = null;
            m_UndoPending = false;
            CancelModes();
            m_Elapsed = 0f;
            if (feedbackAudio != null) feedbackAudio.Play(SpatialCue.Complete);
            Debug.Log($"[PuzzleDirector] PuzzleComplete goal={goal.GoalId} time={CompletionSeconds:F1}s " +
                      $"rotations={Rotations} connects={Connects} traversals={Traversals} resets={ResetCount}");
            SetState(PuzzleState.Completing);
            Completed?.Invoke(goal);
            if (goal.IsEnding && ending != null)
            {
                // S10B: no fade to the completion screen; the ending sequence takes the camera from here.
                m_ResetPending = false;
                FadeAlpha = 0f;
                SetState(PuzzleState.Ending);
                ending.Begin();
            }
        }

        void BeginReset(bool fromBlack)
        {
            m_FadeInLeft = 0f;
            m_ResetPending = false;
            CancelModes();
            player.EnterStasis();
            if (feedbackAudio != null) feedbackAudio.Play(SpatialCue.Reset);
            m_ResetApplied = false;
            // From the completion screen it is already black: restore at once and fade in.
            m_Elapsed = fromBlack ? resetFadeDuration : 0f;
            SetState(PuzzleState.Resetting);
            AdvanceReset(0f);
        }

        void AdvanceReset() => AdvanceReset(Time.deltaTime);

        void AdvanceReset(float dt)
        {
            m_Elapsed += dt;
            if (!m_ResetApplied)
            {
                FadeAlpha = Mathf.Max(FadeAlpha, Mathf.Clamp01(m_Elapsed / resetFadeDuration));
                if (m_Elapsed >= resetFadeDuration) ApplyReset();
                return;
            }
            FadeAlpha = 1f - Mathf.Clamp01((m_Elapsed - resetFadeDuration) / resetFadeDuration);
            if (m_Elapsed >= 2f * resetFadeDuration)
            {
                FadeAlpha = 0f;
                m_UndoPoint = null;
                SetState(PuzzleState.Playing);
            }
        }

        /// <summary>On the black frame: shells, graph, door state and player back to the level start in one update.</summary>
        void ApplyReset()
        {
            FadeAlpha = 1f;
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
            if (m_UndoPoint != null)
            {
                foreach (var pair in m_UndoPoint.Bodies)
                    if (pair.Key != null) pair.Key.RestoreSnapshot(pair.Value);
            }
            else
                foreach (MovableBody body in MovableBody.All)
                    if (body != null) body.ResetToInitial();
            if (traversal != null) traversal.ResetState();
            player.ExitStasis();
            if (m_UndoPoint != null)
            {
                player.GetComponent<PlayerGravity>().SetDown(m_UndoPoint.GravityDown);
                player.Place(m_UndoPoint.PlayerPosition, m_UndoPoint.PlayerRotation, Vector3.zero);
                player.ClearInput();
                if (m_Camera != null) m_Camera.SetPitch(m_UndoPoint.Pitch);
            }
            else
            {
                m_Respawn.Respawn();
                if (m_Camera != null) m_Camera.SetPitch(0f);
            }
            Physics.SyncTransforms();

            FindAnyObjectByType<LightBeamSystem>()?.Recompute(immediate: true);

            m_ResetApplied = true;
            if (m_UndoPoint != null)
            {
                RestoreCounters(m_UndoPoint.Counters);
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

        void RestoreCounters(UndoHistory.ActionCounters counters)
        {
            Rotations = counters.Rotations; Connects = counters.Connects; Folds = counters.Folds;
            Cuts = counters.Cuts; Traversals = counters.Traversals;
        }

        void CancelModes()
        {
            if (rotation != null && rotation.Mode == RotateMode.Preview) rotation.Cancel();
            if (connect != null && connect.Mode != ConnectMode.Idle) connect.Exit();
            if (m_Fold != null) m_Fold.ResetState();
            m_Cut?.CancelHold();
        }

        void SetState(PuzzleState state)
        {
            if (State == state) return;
            State = state;
            StateChanged?.Invoke(state);
        }
    }
}
