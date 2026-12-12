using System;
using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Rooms
{
    public enum FoldMode { Idle, SelectSource, SelectTarget, Folding }

    public interface IFoldAnimator
    {
        void Play(string socketId, bool opening, float seconds);
    }

    public sealed class InstantFoldAnimator : IFoldAnimator
    {
        public void Play(string socketId, bool opening, float seconds) { }
    }

    /// <summary>FOLD selection and feedback. The graph commits atomically; new doorways stay held until the animation ends.</summary>
    [DefaultExecutionOrder(-40)]
    public class FoldController : MonoBehaviour
    {
        public const float FoldSeconds = 0.5f;
        public const float TargetStart = .19f; // share the 95 ms offset with the paper edge and audio
        const float AimRange = 20f;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] RoomGraphManager graph;
        [SerializeField] PlayerCamera playerCamera;
        [SerializeField] PlayerMotor player;
        [SerializeField] SpatialFeedbackAudio feedbackAudio;

        public RoomGraphManager Graph { get => graph; set => graph = value; }
        public PlayerCamera PlayerCamera { get => playerCamera; set => playerCamera = value; }
        public PlayerMotor Player { get => player; set => player = value; }
        public SpatialFeedbackAudio FeedbackAudio { get => feedbackAudio; set => feedbackAudio = value; }
        public IFoldAnimator Animator { get; set; } = new InstantFoldAnimator();
        public FoldMode Mode { get; private set; }
        // Presentation samples the existing hold, including pauses and early cancellation.
        public float FoldProgress => Mode == FoldMode.Folding ? Mathf.Clamp01(1f - m_FoldLeft / FoldSeconds) : 0f;
        public string AimedPanel { get; private set; }
        public string Source { get; private set; }
        public IReadOnlyList<string> Targets => m_Targets;
        public int TargetIndex { get; private set; }
        public string Target => m_Targets.Count > 0 ? m_Targets[TargetIndex] : null;
        public FoldResult LastResult { get; private set; }
        public event Action<FoldMode> ModeChanged;
        public event Action<FoldRejection> Rejected;
        public event Action<FoldResult> Folded;

        readonly List<string> m_Targets = new List<string>();
        readonly List<string> m_Flash = new List<string>();
        readonly HashSet<Renderer> m_Lit = new HashSet<Renderer>();
        readonly HashSet<Renderer> m_WantLit = new HashSet<Renderer>();
        MaterialPropertyBlock m_Block;
        float m_FlashUntil, m_FoldLeft;
        string m_HeldA, m_HeldB;
        RoomRotationController m_Rotation;
        DoorTraversalController m_Traversal;
        PuzzleDirector m_Puzzle;
        ConnectController m_Connect;

        void Start()
        {
            if (graph == null) graph = FindAnyObjectByType<RoomGraphManager>();
            if (playerCamera == null) playerCamera = FindAnyObjectByType<PlayerCamera>();
            if (player == null) player = FindAnyObjectByType<PlayerMotor>();
            m_Rotation = FindAnyObjectByType<RoomRotationController>();
            m_Traversal = FindAnyObjectByType<DoorTraversalController>();
            m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
            m_Connect = FindAnyObjectByType<ConnectController>();
        }

        public RoomShell CurrentRoom => graph == null ? null : graph.PlayerRoom != null ? graph.PlayerRoom
            : playerCamera != null ? graph.FindRoomContaining(playerCamera.transform.position, 0.3f) : null;

        bool Busy => (m_Rotation != null && m_Rotation.Mode != RotateMode.Idle)
            || (m_Traversal != null && m_Traversal.IsTransitioning)
            || (m_Puzzle != null && m_Puzzle.BlocksInput) || GamePause.IsPaused;

        public bool Enter()
        {
            if (Mode != FoldMode.Idle || Busy || !LevelInfo.IsAllowed(LevelInfo.Find(), PlayerVerb.Fold)) return false;
            if (CurrentRoom == null) { Reject(FoldRejection.UnknownSocket); return false; }
            if (m_Connect != null) m_Connect.Exit();
            Source = null;
            m_Targets.Clear();
            SetMode(FoldMode.SelectSource);
            UpdateAim();
            return true;
        }

        public void Exit()
        {
            if (Mode == FoldMode.Folding) return; // committing cannot be cancelled; ResetState is the reset/disable path
            Source = AimedPanel = null;
            m_Targets.Clear();
            SetMode(FoldMode.Idle);
        }

        public void Back()
        {
            if (Mode == FoldMode.Folding) return;
            if (Mode != FoldMode.SelectTarget) { Exit(); return; }
            Source = null;
            m_Targets.Clear();
            SetMode(FoldMode.SelectSource);
        }

        public void Cycle(int step)
        {
            if (Mode != FoldMode.SelectTarget || m_Targets.Count == 0) return;
            TargetIndex = (TargetIndex + Math.Sign(step) + m_Targets.Count) % m_Targets.Count;
            if (feedbackAudio != null) feedbackAudio.Play(SpatialCue.Select);
        }

        public bool SelectTarget(string socketId)
        {
            if (Mode != FoldMode.SelectTarget) return false;
            int index = m_Targets.IndexOf(socketId);
            if (index < 0) return false;
            TargetIndex = index;
            return true;
        }

        public void Confirm()
        {
            if (Busy) return;
            if (Mode == FoldMode.SelectSource)
            {
                UpdateAim();
                if (AimedPanel == null) { Reject(FoldRejection.NotFoldPanel); return; }
                m_Targets.Clear();
                // Ch4 §3.2: with zones only the source's own zone is listed (the graph would reject the others anyway).
                string zone = graph.Graph.HasZones ? graph.Graph.ZoneOf(AimedPanel) : null;
                foreach (DoorSocketInfo s in graph.Graph.Sockets)
                    if (s.Kind == SocketKind.Fold && s.IsDiscovered && s.SocketId != AimedPanel
                        && (zone == null || graph.Graph.ZoneOf(s.SocketId) == zone)) m_Targets.Add(s.SocketId);
                m_Targets.Sort(StringComparer.Ordinal);
                if (m_Targets.Count == 0) { Reject(FoldRejection.NotDiscovered, AimedPanel); return; }
                Source = AimedPanel;
                TargetIndex = Math.Max(0, m_Targets.FindIndex(t => graph.Graph.CheckFold(Source, t, IsOccupied) == FoldRejection.None));
                if (feedbackAudio != null) feedbackAudio.Play(SpatialCue.Select);
                SetMode(FoldMode.SelectTarget);
            }
            else if (Mode == FoldMode.SelectTarget) Commit();
        }

        void Commit()
        {
            // Install the holds before Graph.Fold notifies observers. Old doorways close in that same callback.
            graph.SetHeldClosed(Source, true);
            graph.SetHeldClosed(Target, true);
            LastResult = graph.Graph.Fold(Source, Target, IsOccupied);
            if (!LastResult.Succeeded)
            {
                graph.SetHeldClosed(Source, false);
                graph.SetHeldClosed(Target, false);
                m_Flash.Clear();
                if (LastResult.Rejection == FoldRejection.Occupied)
                    foreach (DoorConnection edge in graph.Graph.PlanFold(Source, Target))
                        foreach (string id in new[] { edge.SourceSocketId, edge.TargetSocketId })
                            if (id != Source && id != Target && IsOccupied(id)) m_Flash.Add(id);
                if (m_Flash.Count == 0) { m_Flash.Add(Source); m_Flash.Add(Target); }
                Reject(LastResult.Rejection);
                return;
            }
            m_HeldA = Source; m_HeldB = Target;
            float seconds = ComfortSettings.Rotation == RotationComfort.ReducedMotion ? 0f : FoldSeconds;
            m_FoldLeft = seconds;
            SetMode(FoldMode.Folding);
            foreach (DoorConnection edge in LastResult.Unfolded)
                foreach (string id in new[] { edge.SourceSocketId, edge.TargetSocketId })
                    if (graph.Graph.IsSealed(id)) Animator?.Play(id, false, seconds);
            Animator?.Play(Source, true, seconds);
            Animator?.Play(Target, true, seconds);
            if (feedbackAudio != null)
            {
                if (LastResult.Unfolded.Count > 0) feedbackAudio.PlayUnfold();
                feedbackAudio.PlayFold();
                if (seconds == 0f) SoundTarget();
            }
            Folded?.Invoke(LastResult);
            if (seconds == 0f) FinishFold();
        }

        /// <summary>Opening × full wall thickness, expanded by 5 cm on every side; ignore walls and other scenery.</summary>
        public bool IsOccupied(string socketId)
        {
            if (graph == null || graph.RoomOf(socketId) == null) return false;
            DoorFrame frame = graph.FrameOf(socketId);
            Physics.SyncTransforms();
            foreach (Collider c in Physics.OverlapBox(frame.Center,
                         new Vector3(frame.Width, frame.Height, frame.Thickness) * 0.5f + Vector3.one * 0.05f,
                         frame.Rotation, ~0, QueryTriggerInteraction.Ignore))
                if ((player != null && c == player.GetComponent<CapsuleCollider>())
                    || c.GetComponentInParent<MovableBody>() != null) return true;
            return false;
        }

        void Update()
        {
            if (Mode == FoldMode.Folding)
            {
                float previous = FoldProgress;
                m_FoldLeft -= Time.deltaTime;
                if (previous < TargetStart && FoldProgress >= TargetStart) SoundTarget();
                if (m_FoldLeft <= 0f) FinishFold();
            }
            else UpdateAim();
            UpdateHighlights();
        }

        void UpdateAim()
        {
            string previous = AimedPanel;
            AimedPanel = Mode == FoldMode.SelectSource || Mode == FoldMode.SelectTarget
                ? SocketAim.FindAimed(playerCamera != null ? playerCamera.GetComponent<Camera>() : null, CurrentRoom,
                    id => graph.Graph.Socket(id).Kind == SocketKind.Fold, AimRange) : null;
            // A stationary gaze must not override wheel/keyboard cycling.
            if (Mode == FoldMode.SelectTarget && AimedPanel != previous && AimedPanel != Source) SelectTarget(AimedPanel);
        }

        void SoundTarget()
        {
            if (feedbackAudio == null || graph == null || playerCamera == null) return;
            var eye = playerCamera.transform;
            Vector3 direction = graph.FrameOf(m_HeldB).Center - eye.position;
            feedbackAudio.PlayFoldTarget(Vector3.Dot(eye.right, direction.normalized));
        }

        void FinishFold()
        {
            ReleaseHolds();
            SetMode(FoldMode.Idle);
            Source = AimedPanel = null;
            m_Targets.Clear();
        }

        void ReleaseHolds()
        {
            if (graph != null) { graph.SetHeldClosed(m_HeldA, false); graph.SetHeldClosed(m_HeldB, false); }
            m_HeldA = m_HeldB = null;
        }

        public void ResetState()
        {
            ReleaseHolds();
            Source = AimedPanel = null;
            m_Targets.Clear(); m_Flash.Clear();
            m_FlashUntil = m_FoldLeft = 0f;
            LastResult = null;
            SetMode(FoldMode.Idle);
            foreach (Renderer r in m_Lit) if (r != null) r.SetPropertyBlock(null);
            m_Lit.Clear();
        }

        void OnDisable() => ResetState();

        void UpdateHighlights()
        {
            m_WantLit.Clear();
            bool rejecting = Time.time < m_FlashUntil;
            if (Mathf.Repeat(Time.time * 3f, 1f) < 0.5f)
            {
                if (rejecting) foreach (string id in m_Flash) AddPanel(id);
                else if (Mode == FoldMode.SelectSource) AddPanel(AimedPanel);
                else if (Mode == FoldMode.SelectTarget) { AddPanel(Source); AddPanel(Target); }
            }
            foreach (Renderer r in m_Lit) if (r != null && !m_WantLit.Contains(r)) r.SetPropertyBlock(null);
            if (m_Block == null) m_Block = new MaterialPropertyBlock();
            m_Block.SetColor(BaseColorId, rejecting ? NullSpacePalette.SignalRed : NullSpacePalette.Navy);
            foreach (Renderer r in m_WantLit) if (r != null) r.SetPropertyBlock(m_Block);
            m_Lit.Clear(); m_Lit.UnionWith(m_WantLit);
        }

        // A closed illustrated panel carries its own order marks. Keep rejection
        // flashes, ordinary greybox panels and already open frames unchanged.
        internal readonly HashSet<string> MarkedPanels = new HashSet<string>();

        void AddPanel(string id)
        {
            if (graph == null || id == null) return;
            if (Time.time >= m_FlashUntil && MarkedPanels.Contains(id) && graph.Graph.IsSealed(id)) return;
            foreach (Renderer r in graph.FoldRenderers(id)) if (r != null) m_WantLit.Add(r);
        }

        void SetMode(FoldMode mode)
        {
            if (Mode == mode) return;
            Mode = mode;
            ModeChanged?.Invoke(mode);
        }

        void Reject(FoldRejection reason, string panel = null)
        {
            if (panel != null) { m_Flash.Clear(); m_Flash.Add(panel); }
            m_FlashUntil = Time.time + 1f;
            if (feedbackAudio != null) feedbackAudio.Play(SpatialCue.Reject);
            Rejected?.Invoke(reason);
        }

        public static string RejectionKey(FoldRejection reason) => "fold.reject." + reason;
    }
}
